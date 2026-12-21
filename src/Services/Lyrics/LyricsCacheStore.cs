using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Ahenk.Domain;

namespace Ahenk.Services.Lyrics
{
    internal sealed class UserSelectedLyricsRecord
    {
        public string TrackKey { get; set; }
        public string Provider { get; set; }
        public string CandidateId { get; set; }
        public string SourceFingerprint { get; set; }
        public string TimingFingerprint { get; set; }
        public string SelectionOrigin { get; set; }
        public bool UserSelected { get; set; }
        public string SelectionTimestampUtc { get; set; }
        public string TrackName { get; set; }
        public string ArtistName { get; set; }
        public string AlbumName { get; set; }

        public UserSelectedLyricsRecord()
        {
            TrackKey = "";
            Provider = "";
            CandidateId = "";
            SourceFingerprint = "";
            TimingFingerprint = "";
            SelectionOrigin = "ManualAlternative";
            UserSelected = true;
            SelectionTimestampUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            TrackName = "";
            ArtistName = "";
            AlbumName = "";
        }
    }

    internal enum UserSelectionClearStatus
    {
        Cleared,
        NotPresent,
        PartialFailure,
        Failed
    }

    internal sealed class CacheLookupResult
    {
        public bool Found { get; set; }
        public LyricDocument Document { get; set; }
        public ManualCacheStatus ManualStatus { get; set; }
        public bool UsedFallbackAfterManualIssue { get; set; }

        public CacheLookupResult()
        {
            Document = new LyricDocument();
            ManualStatus = ManualCacheStatus.Missing;
        }
    }

    internal sealed class LyricsCacheStore
    {
        readonly string rootFolder;
        readonly string manualFolder;
        readonly string selectedFolder;
        readonly string onlineFolder;
        sealed class L1Entry
        {
            public string Key;
            public LyricDocument Doc;
            public string DiskPath;
            public long LastWriteTicksUtc;
            public long Length;
        }

        readonly string offsetsPath;
        readonly object ioLock = new object();
        const int MaxMemoryCacheEntries = 64;
        readonly List<L1Entry> l1Order = new List<L1Entry>();
        readonly Dictionary<string, DateTime> negativeNoMatchUtc = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        readonly Dictionary<string, string> legacyMigratedOwnerInMemory = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly TimeSpan negativeCacheTtl = TimeSpan.FromMinutes(15);

        public void RecordVerifiedNoMatch(TrackIdentity track)
        {
            if (track == null) return;
            lock (ioLock)
                negativeNoMatchUtc[track.StableCacheKey()] = DateTime.UtcNow.Add(negativeCacheTtl);
        }

        public bool IsNegativeCached(TrackIdentity track)
        {
            if (track == null) return false;
            string key = track.StableCacheKey();
            lock (ioLock)
            {
                DateTime exp;
                if (negativeNoMatchUtc.TryGetValue(key, out exp))
                {
                    if (DateTime.UtcNow < exp) return true;
                    negativeNoMatchUtc.Remove(key);
                }
                return false;
            }
        }

        public void ClearNegativeCache(TrackIdentity track)
        {
            if (track == null) return;
            lock (ioLock)
                negativeNoMatchUtc.Remove(track.StableCacheKey());
        }

        public void ClearMemoryCache()
        {
            lock (ioLock)
            {
                l1Order.Clear();
                negativeNoMatchUtc.Clear();
            }
        }

        public void ClearAllCache()
        {
            ClearMemoryCache();
            lock (ioLock)
            {
                try
                {
                    if (Directory.Exists(onlineFolder))
                    {
                        string[] files = Directory.GetFiles(onlineFolder, "*.lrc");
                        for (int i = 0; i < files.Length; i++) File.Delete(files[i]);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        void PutL1(string key, LyricDocument doc, string diskPath)
        {
            if (string.IsNullOrEmpty(key) || doc == null) return;
            long stamp = 0, len = -1;
            try
            {
                if (!string.IsNullOrEmpty(diskPath))
                {
                    var fi = new FileInfo(diskPath);
                    if (fi.Exists)
                    {
                        stamp = fi.LastWriteTimeUtc.Ticks;
                        len = fi.Length;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            lock (ioLock)
            {
                for (int i = l1Order.Count - 1; i >= 0; i--)
                    if (string.Equals(l1Order[i].Key, key, StringComparison.Ordinal))
                        l1Order.RemoveAt(i);
                while (l1Order.Count >= MaxMemoryCacheEntries)
                    l1Order.RemoveAt(0);
                l1Order.Add(new L1Entry { Key = key, Doc = doc, DiskPath = diskPath ?? "", LastWriteTicksUtc = stamp, Length = len });
                negativeNoMatchUtc.Remove(key);
            }
        }

        bool TryGetL1ForPath(string key, string expectedPath, out LyricDocument doc)
        {
            doc = null;
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(expectedPath)) return false;
            lock (ioLock)
            {
                for (int i = l1Order.Count - 1; i >= 0; i--)
                {
                    var entry = l1Order[i];
                    if (!string.Equals(entry.Key, key, StringComparison.Ordinal)
                        || !string.Equals(entry.DiskPath, expectedPath, StringComparison.OrdinalIgnoreCase))
                        continue;

                    try
                    {
                        var fi = new FileInfo(expectedPath);
                        if (!fi.Exists || fi.LastWriteTimeUtc.Ticks != entry.LastWriteTicksUtc || fi.Length != entry.Length)
                        {
                            l1Order.RemoveAt(i);
                            return false;
                        }
                        // Also confirm the file is not exclusively locked by another process
                        using (var fs = new FileStream(expectedPath, FileMode.Open, FileAccess.Read, FileShare.Read)) { }
                    }
                    catch (IOException)
                    {
                        l1Order.RemoveAt(i);
                        return false;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        l1Order.RemoveAt(i);
                        return false;
                    }

                    l1Order.RemoveAt(i);
                    l1Order.Add(entry);
                    doc = entry.Doc;
                    return true;
                }
            }
            return false;
        }

        public LyricsCacheStore()
            : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ahenk", "Lyrics"))
        {
        }

        public LyricsCacheStore(string customRootFolder)
        {
            rootFolder = customRootFolder;
            manualFolder = Path.Combine(rootFolder, "Manual");
            selectedFolder = Path.Combine(rootFolder, "Selected");
            onlineFolder = Path.Combine(rootFolder, "Online");
            offsetsPath = Path.Combine(rootFolder, "offsets.json");
        }

        public bool DismissAmbiguousLegacyOffset(TrackIdentity track)
        {
            if (track == null) return false;
            lock (ioLock)
            {
                string baseKey = track.StableCacheKey();
                var map = ReadOffsetsMap();
                map[baseKey + "|migrated"] = 1;
                try
                {
                    Directory.CreateDirectory(rootFolder);
                    WriteTextAtomic(offsetsPath, new JavaScriptSerializer().Serialize(map));
                    LastMigrationWriteFailed = false;
                    return true;
                }
                catch (IOException) { LastMigrationWriteFailed = true; return false; }
                catch (UnauthorizedAccessException) { LastMigrationWriteFailed = true; return false; }
                catch (NotSupportedException) { LastMigrationWriteFailed = true; return false; }
                catch (ArgumentException) { LastMigrationWriteFailed = true; return false; }
            }
        }

        public bool HasAmbiguousLegacyOffset(TrackIdentity track, out int legacyOffsetMs)
        {
            legacyOffsetMs = 0;
            if (track == null) return false;
            lock (ioLock)
            {
                string baseKey = track.StableCacheKey();
                var map = ReadOffsetsMap();
                if (map.ContainsKey(baseKey + "|migrated")) return false;
                string srcPrefix = baseKey + "|src:";
                foreach (var k in map.Keys)
                {
                    if (k.StartsWith(srcPrefix, StringComparison.Ordinal))
                        return false;
                }
                int v;
                if (map.TryGetValue(baseKey, out v) && v != 0)
                {
                    legacyOffsetMs = Math.Max(-5000, Math.Min(5000, v));
                    return true;
                }
                return false;
            }
        }

        public bool AcceptLegacyOffsetForSource(TrackIdentity track, string sourceFingerprint)
        {
            if (track == null || string.IsNullOrWhiteSpace(sourceFingerprint)) return false;
            int legacyMs;
            if (!HasAmbiguousLegacyOffset(track, out legacyMs)) return false;
            bool ok = SetTrackOffsetMs(track, legacyMs, sourceFingerprint);
            LastMigrationWriteFailed = !ok;
            return ok;
        }

        public string GetSelectedPath(TrackIdentity track)
        {
            return Path.Combine(selectedFolder, track.StableCacheKey() + ".lrc");
        }

        public string GetSelectedMetaPath(TrackIdentity track)
        {
            return Path.Combine(selectedFolder, track.StableCacheKey() + ".meta.json");
        }

        /// <summary>
        /// Deterministic, cross-process SHA-256 fingerprint of a lyric document's source identity,
        /// normalized line text, and line/word timing signature. Never includes user calibration offset.
        /// </summary>
        public static string ComputeSourceFingerprint(LyricDocument doc)
        {
            if (doc == null || doc.Lines == null || doc.Lines.Count == 0 || !doc.HasSyncedLines)
                return "";

            var sb = new StringBuilder(doc.Lines.Count * 48);
            sb.Append("v1|");
            sb.Append((doc.ProviderName ?? "").Trim().ToLowerInvariant());
            sb.Append('|');
            sb.Append((doc.CandidateId ?? "").Trim());
            sb.Append('|');
            sb.Append((int)doc.TimingKind);
            sb.Append('|');
            sb.Append((int)doc.CacheKind);
            sb.Append('|');
            sb.Append(doc.Lines.Count.ToString(CultureInfo.InvariantCulture));

            for (int i = 0; i < doc.Lines.Count; i++)
            {
                var ln = doc.Lines[i];
                if (ln == null) { sb.Append("\n-"); continue; }
                sb.Append('\n');
                sb.Append(Math.Round(ln.At * 1000.0).ToString(CultureInfo.InvariantCulture));
                sb.Append(':');
                sb.Append(double.IsInfinity(ln.End) || double.IsNaN(ln.End) ? "-1" : Math.Round(ln.End * 1000.0).ToString(CultureInfo.InvariantCulture));
                sb.Append(':');
                sb.Append((ln.Text ?? "").Trim().ToLowerInvariant());
                if (ln.Words != null && ln.Words.Length > 0)
                {
                    sb.Append("|w=");
                    for (int w = 0; w < ln.Words.Length; w++)
                    {
                        var wd = ln.Words[w];
                        if (wd == null) continue;
                        sb.Append(Math.Round(wd.At * 1000.0).ToString(CultureInfo.InvariantCulture));
                        sb.Append(',');
                        sb.Append(double.IsInfinity(wd.End) || double.IsNaN(wd.End) ? "-1" : Math.Round(wd.End * 1000.0).ToString(CultureInfo.InvariantCulture));
                        sb.Append(',');
                        sb.Append(wd.IsEstimated ? 'e' : 'r');
                        sb.Append(',');
                        sb.Append((wd.Text ?? "").Trim().ToLowerInvariant());
                        sb.Append(';');
                    }
                }
            }

            byte[] bytes = Encoding.UTF8.GetBytes(sb.ToString());
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var hex = new StringBuilder(19);
                hex.Append("fp_");
                for (int i = 0; i < 8; i++)
                    hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        public static string ComputeTimingFingerprint(LyricDocument doc)
        {
            if (doc == null || doc.Lines == null || doc.Lines.Count == 0) return "";
            var sb = new StringBuilder(doc.Lines.Count * 24);
            sb.Append((int)doc.TimingKind);
            sb.Append('|');
            for (int i = 0; i < doc.Lines.Count; i++)
            {
                var ln = doc.Lines[i];
                if (ln == null) continue;
                sb.Append(Math.Round(ln.At * 1000.0).ToString(CultureInfo.InvariantCulture));
                sb.Append(';');
                if (ln.Words != null)
                {
                    for (int w = 0; w < ln.Words.Length; w++)
                    {
                        var wd = ln.Words[w];
                        if (wd == null) continue;
                        sb.Append(Math.Round(wd.At * 1000.0).ToString(CultureInfo.InvariantCulture));
                        sb.Append(',');
                    }
                }
            }
            byte[] bytes = Encoding.UTF8.GetBytes(sb.ToString());
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var hex = new StringBuilder(19);
                hex.Append("tf_");
                for (int i = 0; i < 8; i++)
                    hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        public bool SaveUserSelected(TrackIdentity track, string rawContent, UserSelectedLyricsRecord meta)
        {
            if (track == null || string.IsNullOrWhiteSpace(rawContent)) return false;
            lock (ioLock)
            {
                // Valid local Manual LRC always stays highest priority and is never overwritten.
                LyricDocument dummy;
                if (InspectManual(track, out dummy) == ManualCacheStatus.Valid)
                    return false;

                CacheWriteStatus status;
                string sPath = GetSelectedPath(track);
                if (!WriteAtomicValidated(sPath, rawContent, LyricCacheKind.Online, out status))
                    return false;

                LyricDocument parsed;
                if (TryReadValidDocument(sPath, "Kullanıcı Seçimi", LyricCacheKind.Online, out parsed))
                {
                    parsed.IsFromCache = true;
                    parsed.IsUserSelected = true;
                    if (meta != null)
                    {
                        if (!string.IsNullOrWhiteSpace(meta.Provider)) parsed.ProviderName = meta.Provider;
                        if (!string.IsNullOrWhiteSpace(meta.CandidateId)) parsed.CandidateId = meta.CandidateId;
                    }
                    parsed.SourceFingerprint = ComputeSourceFingerprint(parsed);
                    if (meta != null)
                    {
                        meta.TrackKey = track.StableCacheKey();
                        meta.UserSelected = true;
                        if (string.IsNullOrWhiteSpace(meta.SourceFingerprint))
                            meta.SourceFingerprint = parsed.SourceFingerprint;
                        if (string.IsNullOrWhiteSpace(meta.TimingFingerprint))
                            meta.TimingFingerprint = ComputeTimingFingerprint(parsed);
                        meta.SelectionTimestampUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                        try
                        {
                            Directory.CreateDirectory(selectedFolder);
                            string json = new JavaScriptSerializer().Serialize(meta);
                            WriteTextAtomic(GetSelectedMetaPath(track), json);
                        }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                    PutL1(track.StableCacheKey(), parsed, sPath);
                    return true;
                }
                return false;
            }
        }

        public bool TryLoadUserSelected(TrackIdentity track, out LyricDocument doc, out UserSelectedLyricsRecord meta)
        {
            doc = new LyricDocument();
            meta = null;
            if (track == null) return false;
            lock (ioLock)
            {
                string sPath = GetSelectedPath(track);
                if (!File.Exists(sPath)) return false;

                LyricDocument parsed;
                if (!TryReadValidDocument(sPath, "Kullanıcı Seçimi", LyricCacheKind.Online, out parsed))
                    return false;

                string mPath = GetSelectedMetaPath(track);
                if (File.Exists(mPath))
                {
                    try
                    {
                        string json = File.ReadAllText(mPath, Encoding.UTF8);
                        meta = new JavaScriptSerializer().Deserialize<UserSelectedLyricsRecord>(json);
                    }
                    catch (IOException) { meta = null; }
                    catch (UnauthorizedAccessException) { meta = null; }
                    catch (ArgumentException) { meta = null; }
                    catch (InvalidOperationException) { meta = null; }
                }

                parsed.IsFromCache = true;
                parsed.IsUserSelected = true;
                if (meta != null)
                {
                    if (!string.IsNullOrWhiteSpace(meta.Provider)) parsed.ProviderName = meta.Provider;
                    if (!string.IsNullOrWhiteSpace(meta.CandidateId)) parsed.CandidateId = meta.CandidateId;
                }
                parsed.SourceFingerprint = ComputeSourceFingerprint(parsed);
                doc = parsed;
                return true;
            }
        }

        public bool HasUserSelected(TrackIdentity track)
        {
            LyricDocument doc;
            UserSelectedLyricsRecord meta;
            return TryLoadUserSelected(track, out doc, out meta);
        }

        public bool ClearUserSelected(TrackIdentity track)
        {
            string err;
            return ClearUserSelectedDetailed(track, out err) == UserSelectionClearStatus.Cleared;
        }

        public bool LastMigrationWriteFailed { get; private set; }

        public UserSelectionClearStatus ClearUserSelectedDetailed(TrackIdentity track, out string errorDetail)
        {
            errorDetail = "";
            if (track == null) return UserSelectionClearStatus.NotPresent;
            lock (ioLock)
            {
                string sPath = GetSelectedPath(track);
                string mPath = GetSelectedMetaPath(track);
                bool sExists = File.Exists(sPath);
                bool mExists = File.Exists(mPath);
                if (!sExists && !mExists)
                {
                    RemoveL1ByKey(track.StableCacheKey());
                    return UserSelectionClearStatus.NotPresent;
                }

                bool sDeleted = false, mDeleted = false;
                bool failed = false;
                var errSb = new StringBuilder();
                if (sExists)
                {
                    try { File.Delete(sPath); sDeleted = !File.Exists(sPath); }
                    catch (IOException ex) { failed = true; errSb.Append(ex.Message); }
                    catch (UnauthorizedAccessException ex) { failed = true; errSb.Append(ex.Message); }
                }
                if (mExists)
                {
                    try { File.Delete(mPath); mDeleted = !File.Exists(mPath); }
                    catch (IOException ex) { failed = true; if (errSb.Length > 0) errSb.Append("; "); errSb.Append(ex.Message); }
                    catch (UnauthorizedAccessException ex) { failed = true; if (errSb.Length > 0) errSb.Append("; "); errSb.Append(ex.Message); }
                }

                // Always keep memory L1 consistent with disk when any file was removed
                if (sDeleted || mDeleted)
                    RemoveL1ByKey(track.StableCacheKey());

                bool sStillThere = File.Exists(sPath);
                bool mStillThere = File.Exists(mPath);
                if (failed || sStillThere || mStillThere)
                {
                    errorDetail = errSb.Length > 0 ? errSb.ToString() : "Seçilen söz dosyası silinemedi.";
                    return (sDeleted || mDeleted) ? UserSelectionClearStatus.PartialFailure : UserSelectionClearStatus.Failed;
                }

                RemoveL1ByKey(track.StableCacheKey());
                return UserSelectionClearStatus.Cleared;
            }
        }

        void RemoveL1ByKey(string key)
        {
            for (int i = l1Order.Count - 1; i >= 0; i--)
                if (string.Equals(l1Order[i].Key, key, StringComparison.Ordinal))
                    l1Order.RemoveAt(i);
        }

        public string GetManualPath(TrackIdentity track)
        {
            return Path.Combine(manualFolder, track.StableCacheKey() + ".lrc");
        }

        string GetLegacyManualPath(TrackIdentity track)
        {
            if (string.IsNullOrWhiteSpace(track.Artist) || string.IsNullOrWhiteSpace(track.Title))
                return null;
            return Path.Combine(rootFolder, LrcParser.SafeFileName(track.Artist, track.Title));
        }

        public string GetOnlinePath(TrackIdentity track)
        {
            return Path.Combine(onlineFolder, track.StableCacheKey() + ".lrc");
        }

        public bool HasManualFileOnDisk(TrackIdentity track)
        {
            if (track == null) return false;
            return File.Exists(GetManualPath(track));
        }

        public ManualCacheStatus InspectManual(TrackIdentity track, out LyricDocument validDoc)
        {
            validDoc = new LyricDocument();
            if (track == null) return ManualCacheStatus.Missing;

            string manualPath = GetManualPath(track);
            lock (ioLock)
            {
                try
                {
                    if (!File.Exists(manualPath))
                        return ManualCacheStatus.Missing;

                    string content;
                    using (var fs = new FileStream(manualPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        content = sr.ReadToEnd();
                    }

                    if (string.IsNullOrWhiteSpace(content))
                        return ManualCacheStatus.Invalid;

                    var parsed = LrcParser.ParseDocument(content, "Manuel LRC", LyricCacheKind.Manual);
                    if (parsed.HasSyncedLines)
                    {
                        parsed.IsFromCache = true;
                        validDoc = parsed;
                        return ManualCacheStatus.Valid;
                    }
                    return ManualCacheStatus.Invalid;
                }
                catch (UnauthorizedAccessException)
                {
                    return ManualCacheStatus.AccessDenied;
                }
                catch (IOException)
                {
                    return ManualCacheStatus.TemporarilyUnavailable;
                }
            }
        }

        // Only a VALID manual cache file blocks online overwriting/fallback.
        public bool HasManual(TrackIdentity track)
        {
            LyricDocument dummy;
            return InspectManual(track, out dummy) == ManualCacheStatus.Valid;
        }

        public CacheLookupResult LoadWithDiagnostics(TrackIdentity track)
        {
            var result = new CacheLookupResult();
            if (track == null) return result;
            string cacheKey = track.StableCacheKey();
            string manualPath = GetManualPath(track);

            LyricDocument l1Manual;
            if (TryGetL1ForPath(cacheKey, manualPath, out l1Manual) && l1Manual != null && l1Manual.HasSyncedLines)
            {
                result.Found = true;
                result.Document = l1Manual;
                result.ManualStatus = ManualCacheStatus.Valid;
                return result;
            }

            LyricDocument manualDoc;
            ManualCacheStatus manualState = InspectManual(track, out manualDoc);
            result.ManualStatus = manualState;
            if (manualState == ManualCacheStatus.Valid)
            {
                PutL1(cacheKey, manualDoc, manualPath);
                result.Found = true;
                result.Document = manualDoc;
                return result;
            }

            bool manualHadIssue = manualState != ManualCacheStatus.Missing;

            // Priority 2: User-selected persistent alternative (takes precedence over automatic online cache).
            string selectedPath = GetSelectedPath(track);
            LyricDocument l1Selected;
            if (TryGetL1ForPath(cacheKey, selectedPath, out l1Selected) && l1Selected != null && l1Selected.HasSyncedLines)
            {
                result.Found = true;
                result.Document = l1Selected;
                result.UsedFallbackAfterManualIssue = manualHadIssue;
                return result;
            }

            LyricDocument selectedDoc;
            UserSelectedLyricsRecord selectedMeta;
            if (TryLoadUserSelected(track, out selectedDoc, out selectedMeta))
            {
                PutL1(cacheKey, selectedDoc, selectedPath);
                result.Found = true;
                result.Document = selectedDoc;
                result.UsedFallbackAfterManualIssue = manualHadIssue;
                return result;
            }

            // Priority 3: Trusted online cache.
            string onlinePath = GetOnlinePath(track);
            LyricDocument l1Online;
            if (TryGetL1ForPath(cacheKey, onlinePath, out l1Online) && l1Online != null && l1Online.HasSyncedLines)
            {
                result.Found = true;
                result.Document = l1Online;
                result.UsedFallbackAfterManualIssue = manualHadIssue;
                return result;
            }

            LyricDocument onlineDoc;
            if (TryReadValidDocument(onlinePath, "LRCLIB önbellek", LyricCacheKind.Online, out onlineDoc))
            {
                onlineDoc.IsFromCache = true;
                PutL1(cacheKey, onlineDoc, onlinePath);
                result.Found = true;
                result.Document = onlineDoc;
                result.UsedFallbackAfterManualIssue = manualHadIssue;
                return result;
            }

            LyricDocument legacyDoc;
            string legacyPath = GetLegacyManualPath(track);
            if (!string.IsNullOrEmpty(legacyPath) && TryReadValidDocument(legacyPath, "Yerel önbellek", LyricCacheKind.Imported, out legacyDoc))
            {
                legacyDoc.IsFromCache = true;
                PutL1(cacheKey, legacyDoc, legacyPath);
                result.Found = true;
                result.Document = legacyDoc;
                result.UsedFallbackAfterManualIssue = manualHadIssue;
                return result;
            }

            return result;
        }

        public bool TryLoad(TrackIdentity track, out LyricDocument doc)
        {
            var res = LoadWithDiagnostics(track);
            doc = res.Document;
            return res.Found;
        }

        public CacheWriteStatus SaveManualDetailed(TrackIdentity track, string rawContent)
        {
            if (track == null || string.IsNullOrWhiteSpace(rawContent))
                return CacheWriteStatus.InvalidContent;

            CacheWriteStatus status;
            string mPath = GetManualPath(track);
            if (WriteAtomicValidated(mPath, rawContent, LyricCacheKind.Manual, out status))
            {
                LyricDocument parsed;
                if (InspectManual(track, out parsed) == ManualCacheStatus.Valid)
                {
                    PutL1(track.StableCacheKey(), parsed, mPath);
                    negativeNoMatchUtc.Remove(track.StableCacheKey());
                }
            }
            return status;
        }

        public bool SaveManual(TrackIdentity track, string rawContent)
        {
            return SaveManualDetailed(track, rawContent) == CacheWriteStatus.Saved;
        }

        public bool SaveOnline(TrackIdentity track, string rawContent)
        {
            if (track == null || string.IsNullOrWhiteSpace(rawContent)) return false;
            lock (ioLock)
            {
                // Valid manual lyrics are never overwritten or superseded by online lyrics.
                // Corrupt or unreadable manual files are preserved untouched while online lyrics save cleanly to Online/.
                LyricDocument dummy;
                if (InspectManual(track, out dummy) == ManualCacheStatus.Valid)
                    return false;

                CacheWriteStatus status;
                string oPath = GetOnlinePath(track);
                if (WriteAtomicValidated(oPath, rawContent, LyricCacheKind.Online, out status))
                {
                    LyricDocument parsed;
                    if (TryReadValidDocument(oPath, "LRCLIB önbellek", LyricCacheKind.Online, out parsed))
                    {
                        parsed.IsFromCache = true;
                        PutL1(track.StableCacheKey(), parsed, oPath);
                    }
                    return true;
                }
                return false;
            }
        }

        public int GetTrackOffsetMs(TrackIdentity track)
        {
            return GetTrackOffsetMs(track, null);
        }

        public int GetTrackOffsetMs(TrackIdentity track, string sourceFingerprint)
        {
            if (track == null) return 0;
            lock (ioLock)
            {
                var map = ReadOffsetsMap();
                string baseKey = track.StableCacheKey();
                int value;
                if (!string.IsNullOrWhiteSpace(sourceFingerprint))
                {
                    if (map.TryGetValue(baseKey + "|src:" + sourceFingerprint, out value))
                        return Math.Max(-5000, Math.Min(5000, value));

                    // P0 Beta 2 Root Fix: Un-owned legacy un-scoped calibration MUST NEVER be auto-assigned
                    // to whichever recording opens first (immune to read-only folders, temp cleanup, or restart order).
                    // Legacy data stays preserved in offsets.json for explicit manual user recovery via HasAmbiguousLegacyOffset/AcceptLegacyOffsetForSource.
                    return 0;
                }
                if (map.TryGetValue(baseKey, out value))
                    return Math.Max(-5000, Math.Min(5000, value));
                return 0;
            }
        }

        public bool SetTrackOffsetMs(TrackIdentity track, int offsetMs)
        {
            return SetTrackOffsetMs(track, offsetMs, null);
        }

        public bool SetTrackOffsetMs(TrackIdentity track, int offsetMs, string sourceFingerprint)
        {
            if (track == null) return false;
            int clamped = Math.Max(-5000, Math.Min(5000, offsetMs));
            lock (ioLock)
            {
                var map = ReadOffsetsMap();
                string baseKey = track.StableCacheKey();
                if (!string.IsNullOrWhiteSpace(sourceFingerprint))
                {
                    string key = baseKey + "|src:" + sourceFingerprint;
                    // Persist explicit 0 as a valid user choice and mark track migrated so legacy offset never resurrects.
                    map[key] = clamped;
                    map[baseKey + "|migrated"] = 1;
                }
                else
                {
                    if (clamped == 0) map.Remove(baseKey);
                    else map[baseKey] = clamped;
                }

                try
                {
                    Directory.CreateDirectory(rootFolder);
                    string json = new JavaScriptSerializer().Serialize(map);
                    WriteTextAtomic(offsetsPath, json);
                    return true;
                }
                catch (UnauthorizedAccessException) { return false; }
                catch (IOException) { return false; }
                catch (NotSupportedException) { return false; }
                catch (ArgumentException) { return false; }
            }
        }

        Dictionary<string, int> ReadOffsetsMap()
        {
            try
            {
                if (!File.Exists(offsetsPath)) return new Dictionary<string, int>(StringComparer.Ordinal);
                string json = File.ReadAllText(offsetsPath, Encoding.UTF8);
                var loaded = new JavaScriptSerializer().Deserialize<Dictionary<string, int>>(json);
                return loaded != null
                    ? new Dictionary<string, int>(loaded, StringComparer.Ordinal)
                    : new Dictionary<string, int>(StringComparer.Ordinal);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            return new Dictionary<string, int>(StringComparer.Ordinal);
        }

        static bool TryReadValidDocument(string path, string sourceLabel, LyricCacheKind kind, out LyricDocument doc)
        {
            doc = new LyricDocument();
            try
            {
                if (!File.Exists(path)) return false;
                string content;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var sr = new StreamReader(fs, Encoding.UTF8))
                {
                    content = sr.ReadToEnd();
                }
                var parsed = LrcParser.ParseDocument(content, sourceLabel, kind);
                if (parsed.HasSyncedLines)
                {
                    doc = parsed;
                    return true;
                }
                return false;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        bool WriteAtomicValidated(string targetPath, string rawContent, LyricCacheKind kind, out CacheWriteStatus status)
        {
            var probe = LrcParser.ParseDocument(rawContent, "Doğrulama", kind);
            if (!probe.HasSyncedLines)
            {
                status = CacheWriteStatus.InvalidContent;
                return false;
            }

            lock (ioLock)
            {
                string tempPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    string dir = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrEmpty(dir))
                        Directory.CreateDirectory(dir);

                    File.WriteAllText(tempPath, rawContent, Encoding.UTF8);
                    var verify = LrcParser.ParseDocument(File.ReadAllText(tempPath, Encoding.UTF8), "Doğrulama", kind);
                    if (!verify.HasSyncedLines)
                    {
                        status = CacheWriteStatus.InvalidContent;
                        return false;
                    }

                    if (File.Exists(targetPath))
                        File.Replace(tempPath, targetPath, null);
                    else
                        File.Move(tempPath, targetPath);

                    status = CacheWriteStatus.Saved;
                    return true;
                }
                catch (UnauthorizedAccessException)
                {
                    status = CacheWriteStatus.AccessDenied;
                    return false;
                }
                catch (IOException)
                {
                    status = CacheWriteStatus.IoError;
                    return false;
                }
                catch (NotSupportedException)
                {
                    status = CacheWriteStatus.IoError;
                    return false;
                }
                catch (ArgumentException)
                {
                    status = CacheWriteStatus.IoError;
                    return false;
                }
                finally
                {
                    try
                    {
                        if (File.Exists(tempPath)) File.Delete(tempPath);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }

        static void WriteTextAtomic(string targetPath, string content)
        {
            string tempPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tempPath, content, Encoding.UTF8);
                if (File.Exists(targetPath))
                    File.Replace(tempPath, targetPath, null);
                else
                    File.Move(tempPath, targetPath);
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
