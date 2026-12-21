using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lighting;

namespace Ahenk.UI.LyricsEngine
{
    internal sealed class RenderCue
    {
        public double At;
        public double End;
        public bool HasExplicitEnd;
        public bool HasWordExplicitEnd;
        public bool NextIsSilenceMarker;
        public bool IsLineLevel;
        public bool IsEstimated;
        public bool IsLineStart;
        public int LineIndex;
        public int WordIndexInLine;
        public string Text;
        public string LineText;
    }

    internal sealed class CachedLyricTimeline
    {
        public List<RenderCue> Cues;
        public int[] CueTurns;
        public double[] GroupStartTimes;
        public int[] PrevCueIdxForTurn;
        public int FirstVocalLineIndex;
        public double FirstVocalAt;
        public int SourceLineCount;
        public long RevisionSignature;
    }

    internal static class LyricCueBuilder
    {
        const int MaxTimelineCacheEntries = 16;
        static readonly object TimelineCacheLock = new object();
        static readonly List<KeyValuePair<WeakReference, CachedLyricTimeline>> TimelineCache =
            new List<KeyValuePair<WeakReference, CachedLyricTimeline>>(MaxTimelineCacheEntries);

        internal static long ComputeLinesRevisionSignature(List<Line> lines)
        {
            if (lines == null || lines.Count == 0) return 0;
            unchecked
            {
                long h = 17L * 31L + lines.Count;
                int n = lines.Count;
                int[] probeIdx = { 0, n / 2, n - 1 };
                for (int p = 0; p < probeIdx.Length; p++)
                {
                    var ln = lines[probeIdx[p]];
                    if (ln == null) continue;
                    h = h * 31L + BitConverter.DoubleToInt64Bits(ln.At);
                    h = h * 31L + BitConverter.DoubleToInt64Bits(ln.End);
                    h = h * 31L + (ln.HasWordTiming && ln.Words != null ? ln.Words.Length : 0);
                    h = h * 31L + (ln.Text != null ? ln.Text.GetHashCode() : 0);
                }
                return h;
            }
        }

        public static CachedLyricTimeline GetOrBuildTimeline(List<Line> lines)
        {
            if (lines == null || lines.Count == 0)
            {
                return new CachedLyricTimeline
                {
                    Cues = new List<RenderCue>(),
                    CueTurns = new int[0],
                    GroupStartTimes = new double[0],
                    PrevCueIdxForTurn = new int[0],
                    FirstVocalLineIndex = -1,
                    FirstVocalAt = 0,
                    SourceLineCount = 0,
                    RevisionSignature = 0
                };
            }

            long sig = ComputeLinesRevisionSignature(lines);
            lock (TimelineCacheLock)
            {
                for (int i = TimelineCache.Count - 1; i >= 0; i--)
                {
                    var entry = TimelineCache[i];
                    var target = entry.Key.Target as List<Line>;
                    if (target == null)
                    {
                        TimelineCache.RemoveAt(i);
                        continue;
                    }
                    if (ReferenceEquals(target, lines) && entry.Value.RevisionSignature == sig && entry.Value.SourceLineCount == lines.Count)
                    {
                        if (i != TimelineCache.Count - 1)
                        {
                            TimelineCache.RemoveAt(i);
                            TimelineCache.Add(entry);
                        }
                        return entry.Value;
                    }
                }
            }

            var cues = BuildWordCues(lines);
            int cCount = cues.Count;
            var turns = new int[cCount];
            var groupStarts = new double[cCount];
            var prevForTurn = new int[cCount];

            if (cCount > 0)
            {
                int t = 0;
                double grpStart = cues[0].At;
                double lastTurnAt = cues[0].At;
                int prevLastIdx = -1;
                turns[0] = 0;
                groupStarts[0] = grpStart;
                prevForTurn[0] = -1;

                for (int i = 1; i < cCount; i++)
                {
                    double dt = cues[i].At - lastTurnAt;
                    if (dt >= 0.14 || cues[i].IsLineStart)
                    {
                        prevLastIdx = i - 1;
                        t++;
                        grpStart = cues[i].At;
                        lastTurnAt = cues[i].At;
                    }
                    turns[i] = t;
                    groupStarts[i] = grpStart;
                    prevForTurn[i] = prevLastIdx;
                }
            }

            int firstVocalIdx = -1;
            double firstVocalAt = 0;
            for (int li = 0; li < lines.Count; li++)
            {
                var ln = lines[li];
                if (ln != null && !ln.IsSilenceMarker && !string.IsNullOrWhiteSpace(ln.Text))
                {
                    firstVocalIdx = li;
                    firstVocalAt = ln.At;
                    break;
                }
            }

            var built = new CachedLyricTimeline
            {
                Cues = cues,
                CueTurns = turns,
                GroupStartTimes = groupStarts,
                PrevCueIdxForTurn = prevForTurn,
                FirstVocalLineIndex = firstVocalIdx,
                FirstVocalAt = firstVocalAt,
                SourceLineCount = lines.Count,
                RevisionSignature = sig
            };

            lock (TimelineCacheLock)
            {
                for (int i = TimelineCache.Count - 1; i >= 0; i--)
                {
                    var target = TimelineCache[i].Key.Target as List<Line>;
                    if (target == null || ReferenceEquals(target, lines))
                        TimelineCache.RemoveAt(i);
                }
                while (TimelineCache.Count >= MaxTimelineCacheEntries)
                    TimelineCache.RemoveAt(0);
                TimelineCache.Add(new KeyValuePair<WeakReference, CachedLyricTimeline>(new WeakReference(lines), built));
            }
            return built;
        }

        internal static void ClearTimelineCacheForTests()
        {
            lock (TimelineCacheLock) TimelineCache.Clear();
        }

        public static List<RenderCue> BuildWordCues(List<Line> lines)
        {
            var cues = new List<RenderCue>();
            if (lines == null) return cues;

            for (int li = 0; li < lines.Count; li++)
            {
                var line = lines[li];
                if (line == null) continue;
                if (line.IsSilenceMarker || string.IsNullOrWhiteSpace(line.Text))
                {
                    if (cues.Count > 0)
                    {
                        var prev = cues[cues.Count - 1];
                        prev.End = line.At;
                        prev.HasExplicitEnd = true;
                        prev.NextIsSilenceMarker = true;
                    }
                    continue;
                }

                if (!line.HasWordTiming)
                {
                    string trimmed = (line.Text ?? "").Trim();
                    if (trimmed.Length > 0)
                    {
                        cues.Add(new RenderCue
                        {
                            At = line.At,
                            End = line.End,
                            HasExplicitEnd = line.HasExplicitEnd,
                            IsLineLevel = true,
                            IsEstimated = false,
                            IsLineStart = true,
                            LineIndex = li,
                            WordIndexInLine = 0,
                            Text = trimmed,
                            LineText = trimmed
                        });
                    }
                }
                else
                {
                    bool firstWordInLine = true;
                    string cleanLineText = (line.Text ?? "").Trim();
                    for (int wi = 0; wi < line.Words.Length; wi++)
                    {
                        var w = line.Words[wi];
                        if (w == null) continue;
                        string wText = (w.Text ?? "").Trim();
                        if (wText.Length == 0) continue;

                        double wEnd = wi + 1 < line.Words.Length ? line.Words[wi + 1].At : line.End;
                        if (w.HasPlaybackEnd || (w.HasExplicitEnd && w.End == w.At))
                            wEnd = Math.Min(wEnd, w.End);
                        bool hasExp = wi + 1 < line.Words.Length ? true : (w.HasPlaybackEnd || w.HasExplicitEnd || line.HasExplicitEnd);

                        cues.Add(new RenderCue
                        {
                            At = w.At,
                            End = wEnd,
                            HasExplicitEnd = hasExp,
                            HasWordExplicitEnd = w.HasPlaybackEnd || w.HasExplicitEnd || line.HasExplicitEnd || wi + 1 < line.Words.Length,
                            IsLineLevel = false,
                            IsEstimated = w.IsEstimated,
                            IsLineStart = firstWordInLine,
                            LineIndex = li,
                            WordIndexInLine = wi,
                            Text = wText,
                            LineText = cleanLineText
                        });
                        firstWordInLine = false;
                    }
                }
            }

            cues.Sort((a, b) => a.At.CompareTo(b.At));
            for (int i = 0; i + 1 < cues.Count; i++)
            {
                if (cues[i].End > cues[i + 1].At)
                    cues[i].End = Math.Max(cues[i].At, cues[i + 1].At);
            }
            return cues;
        }

        public static int IndexAt(List<RenderCue> cues, double time)
        {
            if (cues == null || cues.Count == 0) return -1;
            int lo = 0, hi = cues.Count;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (cues[mid].At <= time) lo = mid + 1;
                else hi = mid;
            }
            return lo - 1;
        }

        // Strict half-open [At, End) semantic active cue lookup.
        // Returns -1 during inter-word / inter-line silence after an explicit end timestamp.
        public static int ActiveIndexAt(List<RenderCue> cues, double time)
        {
            int idx = IndexAt(cues, time);
            if (idx < 0 || idx >= cues.Count) return -1;
            var c = cues[idx];
            return LyricTimingPolicy.IsCueSemanticallyActive(time, c.At, c.End, c.HasExplicitEnd) ? idx : -1;
        }

        internal static int ComputeGlobalCueIndex(List<Line> lines, int lineIndex, int wordInLineIndex)
        {
            if (lines == null || lineIndex < 0 || lineIndex >= lines.Count) return -1;
            int cueIdx = 0;
            for (int li = 0; li <= lineIndex; li++)
            {
                var line = lines[li];
                if (line == null || line.IsSilenceMarker || string.IsNullOrWhiteSpace(line.Text)) continue;
                if (!line.HasWordTiming)
                {
                    if (li == lineIndex) return cueIdx;
                    cueIdx++;
                }
                else
                {
                    for (int wi = 0; wi < line.Words.Length; wi++)
                    {
                        var w = line.Words[wi];
                        if (w == null || string.IsNullOrWhiteSpace(w.Text)) continue;
                        if (li == lineIndex && wi == wordInLineIndex) return cueIdx;
                        cueIdx++;
                    }
                    if (li == lineIndex) return -1;
                }
            }
            return -1;
        }

        public static void ResolveVisualFocus(
            List<RenderCue> cues,
            double time,
            out int visualIdx,
            out int activeIdx,
            out double releaseProgress)
        {
            visualIdx = -1;
            activeIdx = -1;
            releaseProgress = 0;
            if (cues == null || cues.Count == 0) return;

            int raw = IndexAt(cues, time);
            if (raw < 0)
            {
                visualIdx = 0;
                return;
            }

            var c = cues[raw];
            if (LyricTimingPolicy.IsCueSemanticallyActive(time, c.At, c.End, c.HasExplicitEnd))
            {
                activeIdx = raw;
                visualIdx = raw;
                return;
            }

            releaseProgress = LyricTimingPolicy.EvaluateReleaseProgress(time, c.End, 0.55);
            if (raw + 1 < cues.Count && (cues[raw + 1].At - time) < (time - c.End))
                visualIdx = raw + 1;
            else
                visualIdx = raw;
        }

        public static LyricCueInfo ToCueInfo(RenderCue c, int index, List<RenderCue> all)
        {
            return new LyricCueInfo
            {
                At = c.At,
                ExplicitEnd = c.End,
                HasExplicitEnd = c.HasExplicitEnd,
                NextAt = index + 1 < all.Count ? all[index + 1].At : double.PositiveInfinity,
                NextIsSilenceMarker = c.NextIsSilenceMarker,
                IsLastCue = index == all.Count - 1,
                IsLineLevel = c.IsLineLevel
            };
        }

        internal static bool WordRange(string text, Line line, int index, out int start, out int length)
        {
            start = length = 0;
            if (line == null || !line.HasWordTiming || index < 0 || index >= line.Words.Length || string.IsNullOrEmpty(text)) return false;
            int cursor = 0;
            for (int i = 0; i <= index; i++)
            {
                var token = (line.Words[i].Text ?? "").Trim();
                if (token.Length == 0)
                {
                    if (i == index) return false;
                    continue;
                }
                start = text.IndexOf(token, cursor, StringComparison.Ordinal);
                if (start < 0) return false;
                length = token.Length;
                cursor = start + length;
            }
            return length > 0;
        }

        // Call only on an uncached active block. Other styles share immutable glyphs.
        internal static void AccentWord(MeasuredLyricBlock block, Line line, int index, Color color, double opacity)
        {
            int start, length;
            AccentWord(block, line, index, color, opacity, out start, out length);
        }

        internal static bool AccentWord(MeasuredLyricBlock block, Line line, int index, Color color, double opacity, out int start, out int length)
        {
            start = length = 0;
            if (WordRange(block.BalancedText, line, index, out start, out length))
            {
                block.Formatted.SetForegroundBrush(LyricTypographyEngine.GetFrozenBrush(color, opacity), start, length);
                return true;
            }
            return false;
        }

        public static void ResolveColors(LyricFrameContext ctx, out Color highlight, out Color secondary, out Color ink)
        {
            var typo = ctx != null ? ctx.Typography : null;
            bool useAlbum = typo == null || typo.UseAlbumColors;

            Color rawAccent = useAlbum
                ? (ctx != null ? ctx.AccentColor : Color.FromRgb(118, 232, 206))
                : (typo != null ? typo.HighlightColor : Color.FromRgb(244, 201, 122));

            Color rawSecondary = useAlbum
                ? (ctx != null ? ctx.SecondaryColor : Color.FromRgb(176, 133, 255))
                : (typo != null ? typo.SecondaryColor : Color.FromRgb(168, 163, 184));

            highlight = ColorScience.LiftMinimumLuma(rawAccent, 0.72);
            secondary = ColorScience.LiftMinimumLuma(rawSecondary, 0.56);
            ink = Color.FromRgb(236, 233, 244);
        }

        public static void DrawFullscreenBackdropDim(DrawingContext dc, double width, double height, LyricFrameContext ctx, Color bgOverride)
        {
            if (ctx != null && ctx.IsDesktopOverlay) return;
            double dim = ctx != null && ctx.Typography != null ? LyricMotionMath.Clamp01(ctx.Typography.BackgroundDimming) : 0.35;
            if (dim <= 0.01) return;
            var b = LyricTypographyEngine.GetFrozenBrush(bgOverride, dim * 0.45);
            dc.DrawRectangle(b, null, new Rect(0, 0, width, height));
        }
    }
}
