using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Ahenk.UI.LyricsEngine
{
    internal sealed class LyricSafeArea
    {
        public Rect Bounds { get; set; }
        public double HorizontalMargin { get; set; }
        public double VerticalMargin { get; set; }
        public double MaxContentWidth { get; set; }
        public double MaxContentHeight { get; set; }
        public bool IsUltrawide { get; set; }
        public bool IsPortrait { get; set; }
    }

    internal sealed class MeasuredLyricBlock
    {
        public string Text { get; set; }
        public string BalancedText { get; set; }
        public double MeasuredWidth { get; set; }
        public double MeasuredHeight { get; set; }
        public Rect RenderedBounds { get; set; }
        public double Baseline { get; set; }
        public double Scale { get; set; }
        public int LineCount { get; set; }
        public double Padding { get; set; }
        public Rect SafeBounds { get; set; }
        public int Priority { get; set; }
        public bool IsActive { get; set; }
        public bool IsDecorative { get; set; }
        public double FontSize { get; set; }
        public double MinReadableSize { get; set; }
        public bool Visible { get; set; }
        public FormattedText Formatted { get; set; }
        public int SourceIndex { get; set; }
    }

    internal sealed class LyricLayoutRequest
    {
        public double ViewportWidth { get; set; }
        public double ViewportHeight { get; set; }
        public double PixelsPerDip { get; set; }
        public bool IsDesktopOverlay { get; set; }
        public LyricTypographyOptions Typography { get; set; }
        public List<MeasuredLyricBlock> CandidateBlocks { get; set; }
        public int ActiveBlockIndex { get; set; }
        public double MinVerticalGap { get; set; }
    }

    internal sealed class LyricLayoutResult
    {
        public LyricSafeArea SafeArea { get; set; }
        public List<MeasuredLyricBlock> Blocks { get; set; }
        public bool HadCollisionAdjusted { get; set; }
    }

    internal static class LyricCollisionResolver
    {
        public static bool Intersects(Rect a, Rect b, double padding)
        {
            if (a.Width <= 0 || a.Height <= 0 || b.Width <= 0 || b.Height <= 0) return false;
            return a.Left - padding < b.Right &&
                   a.Right + padding > b.Left &&
                   a.Top - padding < b.Bottom &&
                   a.Bottom + padding > b.Top;
        }

        public static bool CheckAnyNonDecorativeCollision(List<MeasuredLyricBlock> blocks, double minPadding, out string detail)
        {
            detail = "";
            if (blocks == null) return false;
            for (int i = 0; i < blocks.Count; i++)
            {
                var a = blocks[i];
                if (a == null || !a.Visible || a.IsDecorative) continue;
                for (int j = i + 1; j < blocks.Count; j++)
                {
                    var b = blocks[j];
                    if (b == null || !b.Visible || b.IsDecorative) continue;
                    if (Intersects(a.RenderedBounds, b.RenderedBounds, minPadding))
                    {
                        detail = string.Format("Overlap between '{0}' ({1:F0},{2:F0},{3:F0}x{4:F0}) and '{5}' ({6:F0},{7:F0},{8:F0}x{9:F0})",
                            a.Text, a.RenderedBounds.X, a.RenderedBounds.Y, a.RenderedBounds.Width, a.RenderedBounds.Height,
                            b.Text, b.RenderedBounds.X, b.RenderedBounds.Y, b.RenderedBounds.Width, b.RenderedBounds.Height);
                        return true;
                    }
                }
            }
            return false;
        }

        // Priority-first vertical placement: anchor active block inside safe area first,
        // push previous cues upward with zero overlap, push upcoming cues downward with zero overlap,
        // and hide edge low-priority neighbors that cannot fit inside vertical safe bounds.
        public static bool ResolveVerticalStack(
            List<MeasuredLyricBlock> blocks,
            int activeIdx,
            double centerY,
            LyricSafeArea safeArea,
            double minGap)
        {
            if (blocks == null || blocks.Count == 0 || safeArea == null) return false;
            int pivot = Math.Max(0, Math.Min(blocks.Count - 1, activeIdx >= 0 ? activeIdx : blocks.Count / 2));
            bool adjusted = false;

            var active = blocks[pivot];
            double actH = active.RenderedBounds.Height;
            double actTop = centerY - actH * 0.5;
            if (actTop < safeArea.Bounds.Top)
            {
                actTop = safeArea.Bounds.Top;
                adjusted = true;
            }
            if (actTop + actH > safeArea.Bounds.Bottom)
            {
                actTop = Math.Max(safeArea.Bounds.Top, safeArea.Bounds.Bottom - actH);
                adjusted = true;
            }
            active.RenderedBounds = new Rect(active.RenderedBounds.X, actTop, active.RenderedBounds.Width, actH);
            active.Visible = true;

            double upEdge = actTop - minGap;
            for (int i = pivot - 1; i >= 0; i--)
            {
                var blk = blocks[i];
                if (!blk.Visible) continue;
                double bh = blk.RenderedBounds.Height;
                double curBottom = blk.RenderedBounds.Bottom;
                double y = curBottom > upEdge ? (upEdge - bh) : blk.RenderedBounds.Top;
                if (Math.Abs(y - blk.RenderedBounds.Top) > 0.25) adjusted = true;
                if (y < safeArea.Bounds.Top)
                {
                    blk.Visible = false;
                    adjusted = true;
                    continue;
                }
                blk.RenderedBounds = new Rect(blk.RenderedBounds.X, y, blk.RenderedBounds.Width, bh);
                upEdge = y - minGap;
            }

            double downEdge = actTop + actH + minGap;
            for (int i = pivot + 1; i < blocks.Count; i++)
            {
                var blk = blocks[i];
                if (!blk.Visible) continue;
                double bh = blk.RenderedBounds.Height;
                double curTop = blk.RenderedBounds.Top;
                double y = curTop < downEdge ? downEdge : curTop;
                if (Math.Abs(y - curTop) > 0.25) adjusted = true;
                if (y + bh > safeArea.Bounds.Bottom)
                {
                    blk.Visible = false;
                    adjusted = true;
                    continue;
                }
                blk.RenderedBounds = new Rect(blk.RenderedBounds.X, y, blk.RenderedBounds.Width, bh);
                downEdge = y + bh + minGap;
            }

            return adjusted;
        }
    }

    // Shared Dynamic Lyric Layout Engine: computes aspect/DPI-aware safe areas, fits multi-line / long Turkish
    // words dynamically without ever dropping below readable font limits, prevents neighbor overlap, and feeds
    // exact RenderedBounds telemetry to Phase 4.5 automated layout tests when CaptureLayoutDiagnostics is true.
    internal static class LyricLayoutEngine
    {
        public static LyricSafeArea ComputeSafeArea(double width, double height, bool isOverlay)
        {
            double w = Math.Max(160.0, width);
            double h = Math.Max(80.0, height);
            double aspect = w / h;
            bool isUltrawide = aspect >= 2.05;
            bool isPortrait = aspect <= 0.85;

            double hPadRatio = isOverlay ? 0.045 : (isUltrawide ? 0.10 : (isPortrait ? 0.065 : 0.06));
            double vPadRatio = isOverlay ? 0.04 : (isPortrait ? 0.07 : 0.055);
            double padX = Math.Max(isOverlay ? 12.0 : 20.0, w * hPadRatio);
            double padY = Math.Max(isOverlay ? 6.0 : 16.0, h * vPadRatio);

            double safeW = Math.Max(100.0, w - padX * 2.0);
            double safeH = Math.Max(48.0, h - padY * 2.0);
            // For extreme 32:9 or 21:9 cinema screens, constrain ideal reading column to comfortable optical span while staying well inside bounds
            double maxContentW = isUltrawide ? Math.Min(safeW, h * 2.05) : safeW;

            return new LyricSafeArea
            {
                Bounds = new Rect(padX, padY, safeW, safeH),
                HorizontalMargin = padX,
                VerticalMargin = padY,
                MaxContentWidth = maxContentW,
                MaxContentHeight = safeH,
                IsUltrawide = isUltrawide,
                IsPortrait = isPortrait
            };
        }

        public static MeasuredLyricBlock MeasureAndFitBlock(
            string text,
            Typeface typeface,
            double requestedSize,
            double minReadableSize,
            Brush brush,
            double maxWidth,
            double maxHeight,
            TextAlignment alignment,
            double dpi,
            LyricSafeArea safeArea,
            bool useCache)
        {
            string safeText = text ?? "";
            double minSize = Math.Max(11.0, Math.Min(requestedSize, minReadableSize));
            double availW = Math.Max(80.0, maxWidth);
            double safeWLimit = safeArea != null ? Math.Max(availW, safeArea.Bounds.Width * 0.96) : availW;
            double curSize = Math.Max(minSize, requestedSize);

            FormattedText ft = BuildFt(safeText, typeface, curSize, brush, availW, alignment, dpi, useCache);

            // Step 1: If text wrapped excessively or overflowed width, widen within safe area first before shrinking font
            if ((ft.Width > availW * 0.98 || ft.Height > maxHeight) && safeWLimit > availW)
            {
                availW = safeWLimit;
                ft = BuildFt(safeText, typeface, curSize, brush, availW, alignment, dpi, useCache);
            }

            // Step 2: Controlled dynamic font-size adaptation clamped above minReadableSize
            int guard = 0;
            while ((ft.Width > availW + 0.5 || (maxHeight > 0 && ft.Height > maxHeight)) && curSize > minSize + 0.25 && guard++ < 10)
            {
                curSize = Math.Max(minSize, curSize * 0.88);
                ft = BuildFt(safeText, typeface, curSize, brush, availW, alignment, dpi, useCache);
            }

            // Step 3 (4.5.1.5): Balanced grapheme wrapping for oversized tokens so long Turkish words
            // never leave a 1-2 character orphan tail on the final line while preserving every character.
            string balancedText = safeText;
            if (ft.Height > curSize * 1.65 && safeText.IndexOf('\n') < 0)
            {
                string candidate = BalanceTextWrapping(safeText, typeface, curSize, availW, dpi);
                if (!string.Equals(candidate, safeText, StringComparison.Ordinal))
                {
                    var candFt = BuildFt(candidate, typeface, curSize, brush, availW, alignment, dpi, useCache);
                    while ((maxHeight > 0 && candFt.Height > maxHeight) && curSize > minSize + 0.25 && guard++ < 14)
                    {
                        curSize = Math.Max(minSize, curSize * 0.90);
                        candidate = BalanceTextWrapping(safeText, typeface, curSize, availW, dpi);
                        candFt = BuildFt(candidate, typeface, curSize, brush, availW, alignment, dpi, useCache);
                    }
                    balancedText = candidate;
                    ft = candFt;
                }
            }

            double mw = Math.Min(availW, Math.Max(1.0, ft.WidthIncludingTrailingWhitespace));
            double mh = Math.Max(curSize * 1.15, ft.Height);
            int estLines = Math.Max(1, (int)Math.Round(mh / Math.Max(10.0, curSize * 1.24)));

            return new MeasuredLyricBlock
            {
                Text = safeText,
                BalancedText = balancedText,
                MeasuredWidth = mw,
                MeasuredHeight = mh,
                Baseline = ft.Baseline,
                Scale = 1.0,
                LineCount = estLines,
                Padding = 4.0,
                SafeBounds = safeArea != null ? safeArea.Bounds : new Rect(0, 0, availW, mh * 2.0),
                Priority = 2,
                Visible = true,
                FontSize = curSize,
                MinReadableSize = minSize,
                Formatted = ft
            };
        }

        public static Rect ComputeVisualRect(
            FormattedText ft,
            Point drawOrigin,
            double scale,
            Point transformPivot,
            TextAlignment alignment)
        {
            if (ft == null) return Rect.Empty;
            double w = Math.Max(1.0, ft.WidthIncludingTrailingWhitespace);
            double h = Math.Max(1.0, ft.Height);
            double left;
            if (alignment == TextAlignment.Center)
                left = drawOrigin.X + (ft.MaxTextWidth - w) * 0.5;
            else if (alignment == TextAlignment.Right)
                left = drawOrigin.X + (ft.MaxTextWidth - w);
            else
                left = drawOrigin.X;

            var r = new Rect(left, drawOrigin.Y, w, h);
            if (Math.Abs(scale - 1.0) > 1e-4)
            {
                double nx = transformPivot.X + (r.X - transformPivot.X) * scale;
                double ny = transformPivot.Y + (r.Y - transformPivot.Y) * scale;
                r = new Rect(nx, ny, r.Width * scale, r.Height * scale);
            }
            return r;
        }

        public static Rect ComputeCenteredVisualRect(FormattedText ft, double centerX, double centerY, double scale)
        {
            if (ft == null) return Rect.Empty;
            double w = Math.Max(1.0, ft.WidthIncludingTrailingWhitespace) * scale;
            double h = Math.Max(1.0, ft.Height) * scale;
            return new Rect(centerX - w * 0.5, centerY - h * 0.5, w, h);
        }

        public static void RecordBlock(
            LyricFrameContext ctx,
            string text,
            FormattedText ft,
            Rect renderedBounds,
            double fontSize,
            double minReadableSize,
            double scale,
            int priority,
            bool isActive,
            bool isDecorative,
            LyricSafeArea safeArea)
        {
            if (ctx == null || !ctx.CaptureLayoutDiagnostics || ft == null) return;
            double mw = Math.Max(1.0, ft.WidthIncludingTrailingWhitespace);
            double mh = Math.Max(1.0, ft.Height);
            ctx.RecordMeasuredBlock(new MeasuredLyricBlock
            {
                Text = text ?? "",
                MeasuredWidth = mw,
                MeasuredHeight = mh,
                RenderedBounds = renderedBounds,
                Baseline = ft.Baseline,
                Scale = scale,
                LineCount = Math.Max(1, (int)Math.Round(mh / Math.Max(10.0, fontSize * 1.24))),
                Padding = 4.0,
                SafeBounds = safeArea != null ? safeArea.Bounds : Rect.Empty,
                Priority = priority,
                IsActive = isActive,
                IsDecorative = isDecorative,
                FontSize = fontSize,
                MinReadableSize = minReadableSize,
                Visible = renderedBounds.Width > 0 && renderedBounds.Height > 0
            });
        }

        public static Point ClampOriginInsideSafeArea(Point topLeftOrigin, FormattedText ft, TextAlignment alignment, LyricSafeArea safeArea)
        {
            if (ft == null || safeArea == null) return topLeftOrigin;
            double w = Math.Max(1.0, ft.WidthIncludingTrailingWhitespace);
            double visualLeft;
            if (alignment == TextAlignment.Center) visualLeft = topLeftOrigin.X + (ft.MaxTextWidth - w) * 0.5;
            else if (alignment == TextAlignment.Right) visualLeft = topLeftOrigin.X + (ft.MaxTextWidth - w);
            else visualLeft = topLeftOrigin.X;

            double dx = 0;
            if (visualLeft < safeArea.Bounds.Left) dx = safeArea.Bounds.Left - visualLeft;
            else if (visualLeft + w > safeArea.Bounds.Right) dx = safeArea.Bounds.Right - (visualLeft + w);

            double dy = 0;
            if (topLeftOrigin.Y < safeArea.Bounds.Top) dy = safeArea.Bounds.Top - topLeftOrigin.Y;
            else if (topLeftOrigin.Y + ft.Height > safeArea.Bounds.Bottom) dy = safeArea.Bounds.Bottom - (topLeftOrigin.Y + ft.Height);

            return new Point(topLeftOrigin.X + dx, topLeftOrigin.Y + dy);
        }

        static FormattedText BuildFt(
            string text,
            Typeface typeface,
            double fontSize,
            Brush brush,
            double maxWidth,
            TextAlignment alignment,
            double dpi,
            bool useCache)
        {
            var sb = brush as SolidColorBrush;
            if (useCache && sb != null)
                return LyricTypographyEngine.GetOrCreateFormattedText(text, typeface, fontSize, sb, maxWidth, alignment, dpi);
            return LyricTypographyEngine.BuildMutableFormattedText(text, typeface, fontSize, brush, maxWidth, alignment, dpi);
        }

        public static string BalanceTextWrapping(string text, Typeface typeface, double fontSize, double maxWidth, double dpi)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('\n') >= 0 || maxWidth <= 20.0)
                return text;

            var parts = text.Split(new[] { ' ' }, StringSplitOptions.None);
            bool anyModified = false;
            for (int pi = 0; pi < parts.Length; pi++)
            {
                string tok = parts[pi];
                if (string.IsNullOrEmpty(tok)) continue;

                var rawFt = LyricTypographyEngine.GetOrCreateFormattedText(
                    tok, typeface, fontSize, Brushes.White, maxWidth * 8.0, TextAlignment.Left, dpi);
                double tokW = rawFt.WidthIncludingTrailingWhitespace;
                if (tokW <= maxWidth * 0.94) continue;

                var graphemes = new List<string>();
                var en = System.Globalization.StringInfo.GetTextElementEnumerator(tok);
                while (en.MoveNext())
                    graphemes.Add(en.GetTextElement());

                int n = graphemes.Count;
                if (n < 6) continue;

                double targetLineW = Math.Max(48.0, maxWidth * 0.86);
                int linesNeeded = Math.Max(2, (int)Math.Ceiling(tokW / targetLineW));
                // Ensure every balanced line (especially the final line) keeps >= 4 graphemes whenever possible
                while (linesNeeded > 2 && (n / linesNeeded) < 4)
                    linesNeeded--;
                if (linesNeeded == 2 && n < 8)
                {
                    int firstHalf = n - Math.Max(3, n / 2);
                    if (firstHalf < 3) continue;
                }

                int baseLen = n / linesNeeded;
                int rem = n % linesNeeded;
                var sb = new System.Text.StringBuilder(tok.Length + linesNeeded);
                int pos = 0;
                for (int li = 0; li < linesNeeded; li++)
                {
                    int take = baseLen + (li < rem ? 1 : 0);
                    for (int k = 0; k < take && pos < n; k++)
                        sb.Append(graphemes[pos++]);
                    if (li < linesNeeded - 1 && pos < n)
                        sb.Append('\n');
                }
                parts[pi] = sb.ToString();
                anyModified = true;
            }

            return anyModified ? string.Join(" ", parts) : text;
        }
    }
}
