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
        HorizonStories
    }

    internal enum FullscreenPresentationMode
    {
        AhenkCinema,
        LyricDream,
        AlbumGallery,
        PanoramaImmersion,
        AmbientScreensaver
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
        Rejected,
        Low,
        Medium,
        High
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
        public double At { get; set; }
        public double End { get; set; }
        public bool HasExplicitEnd { get; set; }
        public bool IsEstimated { get; set; }
        public string Text { get; set; }

        // Estimated release bounds drive rendering without claiming a source timestamp.
        public bool HasPlaybackEnd
        {
            get { return (HasExplicitEnd || IsEstimated) && End > At && !double.IsInfinity(End); }
        }

        public Word()
        {
            End = double.PositiveInfinity;
        }
    }

    internal sealed class Line
    {
        public double At { get; set; }
        public string Text { get; set; }
        public double End { get; set; }
        public bool HasExplicitEnd { get; set; }
        public bool IsSilenceMarker { get; set; }
        public LyricTimingKind TimingKind { get; set; }
        public Word[] Words { get; set; }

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

        public TrackIdentity()
        {
            SpotifyTrackId = "";
            Artist = "";
            Title = "";
            Album = "";
            LocalFilePath = "";
            VersionTag = "";
            RuntimeKey = "";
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
        public double Duration { get; set; }
        public bool IsPlaying { get; set; }
        public bool IsDemo { get; set; }
        public bool IsLocalFile { get; set; }
        public bool CanToggle { get; set; }
        public bool CanSeek { get; set; }
        public bool CanSkipPrevious { get; set; }
        public bool CanSkipNext { get; set; }
        public ImageSource Cover { get; set; }

        public PlaybackSnapshot()
        {
            Key = "";
            Title = "Spotify bekleniyor";
            Artist = "";
            Album = "";
            SourceLabel = "SPOTIFY  /  BEKLEMEDE";
            ProviderBadge = "SPOTIFY";
        }
    }
}
