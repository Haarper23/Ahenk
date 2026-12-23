using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;

namespace Ahenk.Domain
{
    internal enum LyricTimingKind
    {
        None,
        Instrumental,
        PlainText,
        LineTimed,
        EstimatedWord,
        WordTimed
    }

    internal enum LyricStyleId
    {
        AhenkSignature,
        Constellation,
        Cinematic,
        FloatingWords,
        FocusLens,
        KineticTypography,
        LiquidLyrics,
        Orbit,
        Dialogue,
        Echo,
        AlbumCanvas,
        Minimal,
        VelvetFlow,
        PrismFocus,
        HorizonStories,
        Messenger,
        CodeFlow,
        KineticType,
        Editorial
    }

    internal enum FullscreenPresentationMode
    {
        AhenkCinema,
        LyricDream,
        AlbumGallery,
        PanoramaImmersion,
        AmbientScreensaver,
        AlbumCinema
    }

    internal enum LyricCacheKind
    {
        None,
        Manual,
        Online,
        Local,
        Imported
    }

    internal enum LyricMatchConfidence
    {
        Rejected = 0,
        Ambiguous = 1,
        Low = 2,
        Medium = 3,
        High = 4
    }

    internal enum AudioSourceType
    {
        Unavailable,
        SessionPeak,
        SystemFft,
        LocalFft,
        SpotifyFft
    }

    internal enum CacheWriteStatus
    {
        Saved,
        InvalidContent,
        AccessDenied,
        IoError
    }

    internal enum ManualCacheStatus
    {
        Missing,
        Valid,
        Invalid,
        TemporarilyUnavailable,
        AccessDenied
    }

    internal enum AudioAnalysisState
    {
        Unavailable,
        Connecting,
        SpotifyFft,
        LocalFft,
        SystemFft,
        SessionPeak,
        Silent,
        Recovering
    }

    internal sealed class Word
    {
        double at;
        double end;
        bool hasExplicitEnd;
        bool isEstimated;
        string text;
        internal Line OwnerLine;

        void NotifyMutated()
        {
            if (OwnerLine != null) OwnerLine.BumpContentVersion();
            else Line.BumpGlobalMutationVersion();
        }

        public double At { get { return at; } set { if (at != value) { at = value; NotifyMutated(); } } }
        public double End { get { return end; } set { if (end != value) { end = value; NotifyMutated(); } } }
        public bool HasExplicitEnd { get { return hasExplicitEnd; } set { if (hasExplicitEnd != value) { hasExplicitEnd = value; NotifyMutated(); } } }
        public bool IsEstimated { get { return isEstimated; } set { if (isEstimated != value) { isEstimated = value; NotifyMutated(); } } }
        public string Text { get { return text; } set { if (!string.Equals(text, value, StringComparison.Ordinal)) { text = value; NotifyMutated(); } } }

        // Estimated release bounds drive rendering without claiming a source timestamp.
        public bool HasPlaybackEnd
        {
            get { return (HasExplicitEnd || IsEstimated) && End > At && !double.IsInfinity(End); }
        }

        public Word()
        {
            end = double.PositiveInfinity;
        }
    }

    internal sealed class Line
    {
        static long globalMutationVersion = 1;
        internal static long GlobalMutationVersion { get { return System.Threading.Interlocked.Read(ref globalMutationVersion); } }
        internal static void BumpGlobalMutationVersion() { System.Threading.Interlocked.Increment(ref globalMutationVersion); }

        long contentVersion = 1;
        internal long ContentVersion { get { return System.Threading.Interlocked.Read(ref contentVersion); } }
        internal void BumpContentVersion()
        {
            System.Threading.Interlocked.Increment(ref contentVersion);
            BumpGlobalMutationVersion();
        }

        double at;
        string text;
        double end;
        bool hasExplicitEnd;
        bool isSilenceMarker;
        LyricTimingKind timingKind;
        Word[] words;

        public double At { get { return at; } set { if (at != value) { at = value; BumpContentVersion(); } } }
        public string Text { get { return text; } set { if (!string.Equals(text, value, StringComparison.Ordinal)) { text = value; BumpContentVersion(); } } }
        public double End { get { return end; } set { if (end != value) { end = value; BumpContentVersion(); } } }
        public bool HasExplicitEnd { get { return hasExplicitEnd; } set { if (hasExplicitEnd != value) { hasExplicitEnd = value; BumpContentVersion(); } } }
        public bool IsSilenceMarker { get { return isSilenceMarker; } set { if (isSilenceMarker != value) { isSilenceMarker = value; BumpContentVersion(); } } }
        public LyricTimingKind TimingKind { get { return timingKind; } set { if (timingKind != value) { timingKind = value; BumpContentVersion(); } } }
        public Word[] Words
        {
            get { return words; }
            set
            {
                if (!ReferenceEquals(words, value))
                {
                    words = value;
                    if (words != null)
                    {
                        for (int i = 0; i < words.Length; i++)
                            if (words[i] != null) words[i].OwnerLine = this;
                    }
                    BumpContentVersion();
                }
            }
        }

        public bool HasWordTiming { get { return Words != null && Words.Length > 0; } }

        public bool HasRealWordTiming
        {
            get
            {
                if (Words == null || Words.Length == 0) return false;
                for (int i = 0; i < Words.Length; i++)
                {
                    if (Words[i] != null && !Words[i].IsEstimated)
                        return true;
                }
                return false;
            }
        }

        public Line()
        {
            End = double.PositiveInfinity;
            TimingKind = LyricTimingKind.LineTimed;
            Words = new Word[0];
        }
    }

    internal sealed class LyricDocument
    {
        public List<Line> Lines { get; set; }
        public LyricTimingKind TimingKind { get; set; }
        public LyricCacheKind CacheKind { get; set; }
        public LyricMatchConfidence MatchConfidence { get; set; }
        public bool IsEstimatedWordTiming { get; set; }
        public bool HasPartialWordTiming { get; set; }
        public int WordTimedLineCount { get; set; }
        public int SyncedLineCount { get; set; }
        public string PlainText { get; set; }
        public string SourceLabel { get; set; }
        public string ProviderName { get; set; }
        public string LastErrorDetail { get; set; }
        public bool IsFromCache { get; set; }
        public bool IsUserSelected { get; set; }
        public string SourceFingerprint { get; set; }
        public string CandidateId { get; set; }
        public long Revision { get; set; }

        public bool HasSyncedLines
        {
            get
            {
                return Lines != null
                    && Lines.Count > 0
                    && (TimingKind == LyricTimingKind.WordTimed
                        || TimingKind == LyricTimingKind.LineTimed
                        || TimingKind == LyricTimingKind.EstimatedWord);
            }
        }

        public LyricDocument()
        {
            Lines = new List<Line>();
            TimingKind = LyricTimingKind.None;
            CacheKind = LyricCacheKind.None;
            MatchConfidence = LyricMatchConfidence.Rejected;
            PlainText = "";
            SourceLabel = "";
            ProviderName = "";
            LastErrorDetail = "";
            SourceFingerprint = "";
            CandidateId = "";
        }

        public string TimingSummaryLabel(bool estimatedActive)
        {
            if (TimingKind == LyricTimingKind.WordTimed)
                return "Kelime senkronlu";
            if (TimingKind == LyricTimingKind.EstimatedWord || estimatedActive)
                return "Tahmini kelime akışı";
            if (TimingKind == LyricTimingKind.LineTimed)
                return HasPartialWordTiming ? "Kısmi kelime + satır senkronlu" : "Satır senkronlu";
            if (TimingKind == LyricTimingKind.PlainText)
                return "Zamanlamasız sözler";
            if (TimingKind == LyricTimingKind.Instrumental)
                return "Enstrümantal";
            return "Söz bulunamadı";
        }
    }

    internal sealed class TrackIdentity
    {
        static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");

        public string SpotifyTrackId { get; set; }
        public string Artist { get; set; }
        public string Title { get; set; }
        public string Album { get; set; }
        public double DurationSeconds { get; set; }
        public string LocalFilePath { get; set; }
        public long LocalFileLength { get; set; }
        public long LocalFileLastWriteTicks { get; set; }
        public string VersionTag { get; set; }
        public string RuntimeKey { get; set; }
        public string SourceId { get; set; }
        public string NormalizedTitle { get; set; }
        public string PrimaryArtist { get; set; }
        public string VersionTags { get; set; }
        public long Revision { get; set; }

        public TrackIdentity()
        {
            SpotifyTrackId = "";
            Artist = "";
            Title = "";
            Album = "";
            LocalFilePath = "";
            VersionTag = "";
            RuntimeKey = "";
            SourceId = "";
            NormalizedTitle = "";
            PrimaryArtist = "";
            VersionTags = "";
        }

        public string StableCacheKey()
        {
            if (!string.IsNullOrWhiteSpace(SpotifyTrackId))
                return "sp_" + SanitizeId(SpotifyTrackId.Trim());

            if (!string.IsNullOrWhiteSpace(LocalFilePath))
            {
                string rawLocal = (LocalFilePath ?? "").Trim().ToLowerInvariant()
                    + "|" + LocalFileLength.ToString(CultureInfo.InvariantCulture)
                    + "|" + LocalFileLastWriteTicks.ToString(CultureInfo.InvariantCulture);
                return "loc_" + ShortSha256(rawLocal);
            }

            string a = (Artist ?? "").Trim().ToLower(TrCulture);
            string t = (Title ?? "").Trim().ToLower(TrCulture);
            string al = (Album ?? "").Trim().ToLower(TrCulture);
            long durBucket = DurationSeconds > 0 ? (long)Math.Round(DurationSeconds / 2.0) : 0;
            string v = (VersionTag ?? "").Trim().ToLowerInvariant();
            string composite = a + "|" + t + "|" + al + "|" + durBucket.ToString(CultureInfo.InvariantCulture) + "|" + v;
            return "trk_" + ShortSha256(composite);
        }

        static string SanitizeId(string id)
        {
            var sb = new StringBuilder(id.Length);
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                    sb.Append(c);
                else
                    sb.Append('_');
            }
            return sb.ToString();
        }

        static string ShortSha256(string input)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input ?? ""));
                var sb = new StringBuilder(24);
                for (int i = 0; i < 12; i++)
                    sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }
    }

    internal sealed class PlaybackSnapshot
    {
        public string Key { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }
        public string SourceLabel { get; set; }
        public string ProviderBadge { get; set; }
        public double Position { get; set; }
        public double ReportedPosition { get; set; }
        public double Duration { get; set; }
        public bool IsPlaying { get; set; }
        public bool IsDemo { get; set; }
        public bool IsLocalFile { get; set; }
        public bool CanToggle { get; set; }
        public bool CanSeek { get; set; }
        public bool CanSkipPrevious { get; set; }
        public bool CanSkipNext { get; set; }
        public ImageSource Cover { get; set; }
        public long FrameId { get; set; }
        public double EffectiveLyricTime { get; set; }
        public double AnimationTime { get; set; }
        public double PlaybackRate { get; set; }
        public long TrackGeneration { get; set; }
        public long SeekGeneration { get; set; }
        public double TimingConfidence { get; set; }
        public double ObservationAgeMs { get; set; }
        public double ClockDriftMs { get; set; }
        public double AppliedCorrectionMs { get; set; }

        public PlaybackSnapshot()
        {
            Key = "";
            Title = "Spotify bekleniyor";
            Artist = "";
            Album = "";
            SourceLabel = "SPOTIFY  /  BEKLEMEDE";
            ProviderBadge = "SPOTIFY";
            PlaybackRate = 1.0;
            TimingConfidence = 1.0;
        }
    }
}
