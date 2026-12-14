using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Ahenk.Domain;

namespace Ahenk.Services.Lyrics
{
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
        readonly string onlineFolder;
        readonly string offsetsPath;
        readonly object ioLock = new object();

        public LyricsCacheStore()
            : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ahenk", "Lyrics"))
        {
        }

        public LyricsCacheStore(string customRootFolder)
        {
            rootFolder = customRootFolder;
            manualFolder = Path.Combine(rootFolder, "Manual");
            onlineFolder = Path.Combine(rootFolder, "Online");
            offsetsPath = Path.Combine(rootFolder, "offsets.json");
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

            LyricDocument manualDoc;
            ManualCacheStatus manualState = InspectManual(track, out manualDoc);
            result.ManualStatus = manualState;
            if (manualState == ManualCacheStatus.Valid)
            {
                result.Found = true;
                result.Document = manualDoc;
                return result;
            }

            bool manualHadIssue = manualState != ManualCacheStatus.Missing;

            LyricDocument onlineDoc;
            string onlinePath = GetOnlinePath(track);
            if (TryReadValidDocument(onlinePath, "LRCLIB önbellek", LyricCacheKind.Online, out onlineDoc))
            {
                onlineDoc.IsFromCache = true;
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
            WriteAtomicValidated(GetManualPath(track), rawContent, LyricCacheKind.Manual, out status);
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
                return WriteAtomicValidated(GetOnlinePath(track), rawContent, LyricCacheKind.Online, out status);
            }
        }

        public int GetTrackOffsetMs(TrackIdentity track)
        {
            if (track == null) return 0;
            lock (ioLock)
            {
                var map = ReadOffsetsMap();
                int value;
                if (map.TryGetValue(track.StableCacheKey(), out value))
                    return Math.Max(-5000, Math.Min(5000, value));
                return 0;
            }
        }

        public bool SetTrackOffsetMs(TrackIdentity track, int offsetMs)
        {
            if (track == null) return false;
            int clamped = Math.Max(-5000, Math.Min(5000, offsetMs));
            lock (ioLock)
            {
                var map = ReadOffsetsMap();
                string key = track.StableCacheKey();
                if (clamped == 0) map.Remove(key);
                else map[key] = clamped;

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
