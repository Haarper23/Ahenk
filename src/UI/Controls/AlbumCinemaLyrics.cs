using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;

namespace Ahenk.UI.Controls
{
    internal sealed class AlbumCinemaLyrics : FrameworkElement
    {
        static readonly CultureInfo DisplayCulture = CultureInfo.GetCultureInfo("tr-TR");
        static readonly Typeface HeaderTypeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        static readonly Typeface LyricTypeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        static readonly Brush White = CreateFrozenBrush(Color.FromArgb(250, 255, 255, 255));
        static readonly Brush Soft = CreateFrozenBrush(Color.FromArgb(168, 236, 241, 248));
        static readonly Brush Shadow = CreateFrozenBrush(Color.FromArgb(136, 4, 6, 12));

        Brush accent = CreateFrozenBrush(Color.FromRgb(186, 198, 224));
        Color accentTint = Color.FromRgb(186, 198, 224);
        readonly List<LyricLayout> lyricLayouts = new List<LyricLayout>();

        // Single-slot caches eliminate per-frame FormattedText allocations for header & neighbor lines.
        readonly CachedTextSlot artistCache = new CachedTextSlot();
        readonly CachedTextSlot titleCache = new CachedTextSlot();
        readonly CachedTextSlot prevCache = new CachedTextSlot();
        readonly CachedTextSlot nextCache = new CachedTextSlot();
        readonly CachedTextSlot gapCache = new CachedTextSlot();

        static readonly List<Line> Empty = new List<Line>();
        List<Line> lines = Empty;
        double lyricTime;
        bool reducedMotion;
        string title = "";
        string artist = "";

        // O(1) mutation & state tracking (zero full-list scans per frame).
        bool hasRenderedOnce;
        int lastSlot = int.MinValue;
        int lastWordIndex = int.MinValue;
        bool lastActive;
        bool lastSettling;
        int lastLinesCount = -1;
        Line lastActiveLineRef;
        long lastActiveLineVersion = -1;
        int lastPrevIndex = int.MinValue;
        Line lastPrevLineRef;
        long lastPrevLineVersion = -1;
        int lastNextIndex = int.MinValue;
        Line lastNextLineRef;
        long lastNextLineVersion = -1;

        internal int InvalidationCount { get; private set; }
        internal int CacheCount { get { return lyricLayouts.Count; } }
        internal Rect LastHeaderBounds { get; private set; }
        internal Rect LastActiveLyricBounds { get; private set; }
        internal bool LastRenderHadActiveText { get; private set; }

        internal void ResetDiagnosticsForTest()
        {
            InvalidationCount = 0;
        }

        void RequestRedraw()
        {
            InvalidationCount++;
            InvalidateVisual();
        }

        static Brush CreateFrozenBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        internal void SetAccent(Color source)
        {
            Color tint = Color.FromRgb(
                (byte)(132 + source.R * .48),
                (byte)(132 + source.G * .48),
                (byte)(132 + source.B * .48));
            if (accentTint == tint) return;
            accentTint = tint;
            accent = CreateFrozenBrush(tint);
            artistCache.Clear();
            RequestRedraw();
        }

        internal void Reset()
        {
            lines = Empty;
            lyricTime = 0;
            title = "";
            artist = "";
            lyricLayouts.Clear();
            artistCache.Clear();
            titleCache.Clear();
            prevCache.Clear();
            nextCache.Clear();
            gapCache.Clear();
            hasRenderedOnce = false;
            lastSlot = int.MinValue;
            lastWordIndex = int.MinValue;
            lastLinesCount = -1;
            lastActiveLineRef = null;
            lastActiveLineVersion = -1;
            lastPrevIndex = int.MinValue;
            lastPrevLineRef = null;
            lastPrevLineVersion = -1;
            lastNextIndex = int.MinValue;
            lastNextLineRef = null;
            lastNextLineVersion = -1;
            LastHeaderBounds = Rect.Empty;
            LastActiveLyricBounds = Rect.Empty;
            LastRenderHadActiveText = false;
            RequestRedraw();
        }

        internal void Update(List<Line> value, double time, bool motionReduced, string trackTitle, string trackArtist)
        {
            if (Visibility != Visibility.Visible) return;

            List<Line> nextLines = value ?? Empty;
            double cleanTime = double.IsNaN(time) || double.IsInfinity(time) ? 0 : time;
            string nextTitle = trackTitle ?? "";
            string nextArtist = trackArtist ?? "";

            bool sameMeta = object.ReferenceEquals(lines, nextLines)
                && lastLinesCount == nextLines.Count
                && reducedMotion == motionReduced
                && string.Equals(title, nextTitle, StringComparison.Ordinal)
                && string.Equals(artist, nextArtist, StringComparison.Ordinal);

            lines = nextLines;
            lyricTime = cleanTime;
            reducedMotion = motionReduced;
            title = nextTitle;
            artist = nextArtist;
            lastLinesCount = nextLines.Count;

            int slot = Ahenk.Services.Lyrics.LrcParser.IndexAt(lines, lyricTime);
            bool active = Visible(slot) && (lines[slot].End <= lines[slot].At || lyricTime < lines[slot].End);
            Line activeLine = active ? lines[slot] : null;
            long activeVer = activeLine != null ? activeLine.ContentVersion : -1;

            int prevIdx = PreviousVisible(active ? slot : slot + 1);
            Line prevLine = prevIdx >= 0 ? lines[prevIdx] : null;
            long prevVer = prevLine != null ? prevLine.ContentVersion : -1;

            int nextIdx = NextVisible(slot);
            Line nextLine = nextIdx >= 0 ? lines[nextIdx] : null;
            long nextVer = nextLine != null ? nextLine.ContentVersion : -1;

            int wordIdx = active ? KaraokeRenderer.ActiveIndex(activeLine, lyricTime) : -1;
            bool settling = false;
            if (active && !reducedMotion)
            {
                double dur = activeLine.End > activeLine.At ? Math.Min(.38, (activeLine.End - activeLine.At) * .42) : .38;
                settling = (lyricTime - activeLine.At) < dur && (lyricTime - activeLine.At) >= -0.05;
            }

            bool sameVisibleLines = slot == lastSlot
                && active == lastActive
                && wordIdx == lastWordIndex
                && object.ReferenceEquals(activeLine, lastActiveLineRef)
                && activeVer == lastActiveLineVersion
                && prevIdx == lastPrevIndex
                && object.ReferenceEquals(prevLine, lastPrevLineRef)
                && prevVer == lastPrevLineVersion
                && nextIdx == lastNextIndex
                && object.ReferenceEquals(nextLine, lastNextLineRef)
                && nextVer == lastNextLineVersion;

            if (hasRenderedOnce && sameMeta && sameVisibleLines && !settling && !lastSettling)
                return;

            hasRenderedOnce = true;
            lastSlot = slot;
            lastActive = active;
            lastWordIndex = wordIdx;
            lastSettling = settling;
            lastActiveLineRef = activeLine;
            lastActiveLineVersion = activeVer;
            lastPrevIndex = prevIdx;
            lastPrevLineRef = prevLine;
            lastPrevLineVersion = prevVer;
            lastNextIndex = nextIdx;
            lastNextLineRef = nextLine;
            lastNextLineVersion = nextVer;
            RequestRedraw();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double width = ActualWidth;
            double height = ActualHeight;
            if (width <= 1 || height <= 1) return;

            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if (dpi <= 0 || double.IsNaN(dpi) || double.IsInfinity(dpi)) dpi = 1.0;

            double pad = Math.Max(8, Math.Min(width * .055, 42));
            double maxText = Math.Max(36, width - pad * 2);
            double unit = Math.Max(.52, Math.Min(2.0, Math.Min(width / 490.0, height / 380.0)));

            bool hasArtist = !string.IsNullOrWhiteSpace(artist);
            bool hasTitle = !string.IsNullOrWhiteSpace(title);
            double headerTop = Math.Max(4, height * .045);
            double headerBottom = headerTop;

            if (hasArtist)
            {
                string upArtist = artist.Trim().ToUpper(DisplayCulture);
                double barW = Math.Max(12, 23 * unit);
                double gapX = Math.Max(6, 11 * unit);
                var aFt = artistCache.GetOrCreate(upArtist, Math.Max(9.5, 13 * unit), accent, accentTint, HeaderTypeface, Math.Max(20, maxText - barW - gapX), dpi);
                dc.DrawRoundedRectangle(accent, null, new Rect(pad, headerTop + aFt.Height * 0.45, barW, Math.Max(1.5, 2 * unit)), unit, unit);
                dc.DrawText(aFt, new Point(pad + barW + gapX, headerTop));
                headerBottom = headerTop + aFt.Height + 3 * unit;
            }
            if (hasTitle)
            {
                var tFt = titleCache.GetOrCreate(title.Trim(), Math.Max(13, 22 * unit), White, Colors.White, HeaderTypeface, maxText, dpi);
                dc.DrawText(tFt, new Point(pad, headerBottom));
                headerBottom += tFt.Height + 8 * unit;
            }

            LastHeaderBounds = (hasArtist || hasTitle)
                ? new Rect(pad, headerTop, maxText, Math.Max(0, headerBottom - headerTop))
                : Rect.Empty;

            double availableBody = Math.Max(24, height - headerBottom - 6 * unit);
            double centerY = (hasArtist || hasTitle)
                ? headerBottom + availableBody * 0.50
                : height * 0.50;

            int slot = Ahenk.Services.Lyrics.LrcParser.IndexAt(lines, lyricTime);
            bool active = Visible(slot) && (lines[slot].End <= lines[slot].At || lyricTime < lines[slot].End);
            int previous = PreviousVisible(active ? slot : slot + 1);
            int next = NextVisible(slot);
            double mainSize = Math.Max(13, Math.Min(74, 39 * unit));
            double small = Math.Max(10.5, 15.5 * unit);

            double y = centerY, bottom = centerY;
            LastRenderHadActiveText = active;
            if (active)
            {
                Line line = lines[slot];
                string content = line.Text.Trim();
                double maxActiveH = Math.Max(22, availableBody * .54);
                LyricLayout layout = LyricText(content, mainSize, maxText, dpi);
                FormattedText ft = layout.Text;
                while (layout.NaturalHeight > maxActiveH && mainSize > 12)
                {
                    mainSize *= .88;
                    layout = LyricText(content, mainSize, maxText, dpi);
                    ft = layout.Text;
                }
                double maxHeight = Math.Max(1, Math.Min(availableBody * 0.92, maxActiveH * 1.15));
                if (Math.Abs(ft.MaxTextHeight - maxHeight) > 0.5)
                {
                    ft.MaxTextHeight = maxHeight;
                    layout.ShadowText.MaxTextHeight = maxHeight;
                }

                int current = KaraokeRenderer.ActiveIndex(line, lyricTime);
                int highlightStart = -1, highlightLength = 0;
                int cursor = 0;
                if (line.Words != null)
                {
                    for (int i = 0; i <= current && i < line.Words.Length; i++)
                    {
                        string token = (line.Words[i].Text ?? "").Trim();
                        if (token.Length == 0) continue;
                        int at = content.IndexOf(token, cursor, StringComparison.OrdinalIgnoreCase);
                        if (at < 0) continue;
                        cursor = at + token.Length;
                        if (i == current) { highlightStart = at; highlightLength = token.Length; }
                    }
                }
                layout.SetHighlight(highlightStart, highlightLength, accent, accentTint);
                double duration = line.End > line.At ? Math.Min(.38, (line.End - line.At) * .42) : .38;
                double settle = reducedMotion ? 0 : Math.Pow(Math.Max(0, 1 - (lyricTime - line.At) / duration), 3);

                y = centerY - ft.Height * 0.5 + 16 * unit * settle;
                double minY = headerBottom + 4 * unit;
                if (y < minY) y = minY;
                bottom = y + ft.Height;
                if (bottom > height - 4 * unit)
                {
                    y = Math.Max(minY, height - 4 * unit - ft.Height);
                    bottom = y + ft.Height;
                }

                LastActiveLyricBounds = new Rect(pad, y, Math.Min(maxText, ft.WidthIncludingTrailingWhitespace), ft.Height);

                if (settle > 0.001) dc.PushOpacity(1 - .32 * settle);
                dc.DrawText(layout.ShadowText, new Point(pad, y + Math.Max(1.0, 1.5 * unit)));
                dc.DrawText(ft, new Point(pad, y));
                if (settle > 0.001) dc.Pop();
            }
            else
            {
                string gap = lines.Count == 0 ? "♫" : "·   ·   ·";
                var gFt = gapCache.GetOrCreate(gap, small, Soft, Colors.LightGray, HeaderTypeface, maxText, dpi);
                y = centerY - gFt.Height * 0.5;
                bottom = y + gFt.Height;
                LastActiveLyricBounds = new Rect(pad, y, gFt.WidthIncludingTrailingWhitespace, gFt.Height);
                dc.DrawText(gFt, new Point(pad, y));
            }

            if (previous >= 0)
            {
                var pFt = prevCache.GetOrCreate(lines[previous].Text.Trim(), small, Soft, Colors.LightGray, LyricTypeface, maxText, dpi);
                double prevY = y - pFt.Height - 14 * unit;
                if (prevY >= headerBottom + 4 * unit)
                    dc.DrawText(pFt, new Point(pad, prevY));
            }
            if (next >= 0)
            {
                var nFt = nextCache.GetOrCreate(lines[next].Text.Trim(), small, Soft, Colors.LightGray, LyricTypeface, maxText, dpi);
                double nextY = bottom + 15 * unit;
                if (nextY + nFt.Height <= height - 4 * unit)
                    dc.DrawText(nFt, new Point(pad, nextY));
            }
        }

        int PreviousVisible(int index)
        {
            for (int i = index - 1; i >= 0; i--)
                if (Visible(i)) return i;
            return -1;
        }

        int NextVisible(int index)
        {
            for (int i = index + 1; i < lines.Count; i++)
                if (Visible(i)) return i;
            return -1;
        }

        bool Visible(int index)
        {
            return index >= 0 && index < lines.Count && lines[index] != null && !lines[index].IsSilenceMarker && !string.IsNullOrWhiteSpace(lines[index].Text);
        }

        static FormattedText Text(string value, double size, Brush brush, Typeface typeface, double maxWidth, double dpi)
        {
            FormattedText ft = new FormattedText(value, DisplayCulture, FlowDirection.LeftToRight, typeface, size, brush, dpi);
            ft.MaxTextWidth = Math.Max(1, maxWidth);
            ft.MaxLineCount = 1;
            ft.Trimming = TextTrimming.CharacterEllipsis;
            return ft;
        }

        LyricLayout LyricText(string value, double size, double maxWidth, double dpi)
        {
            int sizeQ = (int)Math.Round(size * 4.0);
            int widthQ = (int)Math.Round(maxWidth);
            int dpiQ = (int)Math.Round(dpi * 100.0);
            for (int i = 0; i < lyricLayouts.Count; i++)
            {
                LyricLayout cached = lyricLayouts[i];
                if (cached.Matches(value, sizeQ, widthQ, dpiQ)) return cached;
            }
            LyricLayout layout = new LyricLayout(value, size, sizeQ, maxWidth, widthQ, dpi, dpiQ);
            if (lyricLayouts.Count >= 48) lyricLayouts.RemoveAt(0);
            lyricLayouts.Add(layout);
            return layout;
        }

        sealed class CachedTextSlot
        {
            string cachedValue;
            int cachedSizeQ;
            int cachedWidthQ;
            int cachedDpiQ;
            Color cachedColor;
            FormattedText cachedFt;

            internal void Clear() { cachedFt = null; cachedValue = null; }

            internal FormattedText GetOrCreate(string value, double size, Brush brush, Color colorKey, Typeface typeface, double maxWidth, double dpi)
            {
                int sq = (int)Math.Round(size * 4.0);
                int wq = (int)Math.Round(maxWidth);
                int dq = (int)Math.Round(dpi * 100.0);
                if (cachedFt != null
                    && cachedSizeQ == sq
                    && cachedWidthQ == wq
                    && cachedDpiQ == dq
                    && cachedColor == colorKey
                    && string.Equals(cachedValue, value, StringComparison.Ordinal))
                    return cachedFt;

                cachedValue = value;
                cachedSizeQ = sq;
                cachedWidthQ = wq;
                cachedDpiQ = dq;
                cachedColor = colorKey;
                cachedFt = AlbumCinemaLyrics.Text(value, size, brush, typeface, maxWidth, dpi);
                return cachedFt;
            }
        }

        sealed class LyricLayout
        {
            readonly string value;
            readonly int sizeQ;
            readonly int widthQ;
            readonly int dpiQ;
            int highlightedStart = -1;
            int highlightedLength;
            Color highlightedColor;
            internal readonly FormattedText Text;
            internal readonly FormattedText ShadowText;
            internal readonly double NaturalHeight;

            internal LyricLayout(string text, double fontSize, int szQ, double maxWidth, int wQ, double dpi, int dQ)
            {
                value = text;
                sizeQ = szQ;
                widthQ = wQ;
                dpiQ = dQ;
                Text = AlbumCinemaLyrics.Text(text, fontSize, White, LyricTypeface, maxWidth, dpi);
                Text.MaxLineCount = 64;
                Text.Trimming = TextTrimming.CharacterEllipsis;
                ShadowText = AlbumCinemaLyrics.Text(text, fontSize, Shadow, LyricTypeface, maxWidth, dpi);
                ShadowText.MaxLineCount = 64;
                ShadowText.Trimming = TextTrimming.CharacterEllipsis;
                NaturalHeight = Text.Height;
            }

            internal bool Matches(string text, int szQ, int wQ, int dQ)
            {
                return sizeQ == szQ && widthQ == wQ && dpiQ == dQ && string.Equals(value, text, StringComparison.Ordinal);
            }

            internal void SetHighlight(int start, int length, Brush highlight, Color color)
            {
                if (highlightedStart == start && highlightedLength == length && (start < 0 || highlightedColor == color))
                    return;
                if (highlightedStart >= 0 && highlightedLength > 0)
                    Text.SetForegroundBrush(White, highlightedStart, highlightedLength);
                highlightedStart = start;
                highlightedLength = length;
                highlightedColor = color;
                if (start >= 0 && length > 0)
                    Text.SetForegroundBrush(highlight, start, length);
            }
        }
    }
}
