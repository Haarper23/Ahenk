using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;

namespace Ahenk.UI.LyricsEngine
{
    internal enum CoverTransitionState
    {
        Empty,
        Stable,
        Transitioning,
        Completed,
        Cancelled
    }

    // Style 11 (Showcase): ALBUM CANVAS
    // Premium showcase pairing aspect-preserved uncropped album artwork + metadata (toggleable)
    // with high-contrast collision-free lyrics flow, monotonic-clock cover crossfade with strict prevCover release,
    // and stylized monogram fallback.
    internal sealed class AlbumCanvasRenderer : ILyricStyleRenderer
    {
        readonly Stopwatch wallClock = Stopwatch.StartNew();
        List<Line> lines = new List<Line>();
        Color primaryCol = Color.FromRgb(100, 230, 203);
        Color secondaryCol = Color.FromRgb(176, 133, 255);

        ImageSource prevCover;
        ImageSource currentCover;
        string currentCoverKey = "";
        double transitionStartSec;
        bool hasRendered;
        string transitionStyle;
        double transitionSeconds;
        CoverTransitionState transitionState = CoverTransitionState.Empty;

        internal Func<double> ClockSecondsProvider { get; set; }
        internal CoverTransitionState DebugTransitionState { get { return transitionState; } }
        internal bool DebugHasPrevCover { get { return prevCover != null; } }
        internal bool IsTransitioning { get { return transitionState == CoverTransitionState.Transitioning; } }

        public LyricStyleId StyleId { get { return LyricStyleId.AlbumCanvas; } }
        public string DisplayName { get { return "Album Canvas"; } }

        public void SetLyrics(List<Line> linesInput, LyricTimingKind kind)
        {
            lines = linesInput ?? new List<Line>();
        }

        public void SetPalette(Color primary, Color secondary, Color accent)
        {
            primaryCol = primary;
            secondaryCol = secondary;
        }

        // One entry per stage. Never retain the source of a replaced cover.
        BitmapSource jacket;
        int pixelWidth, pixelHeight;
        internal int JacketBuilds { get; private set; }
        public void InvalidateLayout() { jacket = null; }

        bool DrawStableJacket(DrawingContext dc, Rect box, double dpi)
        {
            var source = currentCover as BitmapSource;
            if (source == null || !source.IsFrozen || transitionState == CoverTransitionState.Transitioning) return false;
            int w = (int)Math.Round(box.Width * dpi), h = (int)Math.Round(box.Height * dpi);
            if (w < 8 || h < 8 || (long)w * h > 2100000) return false;
            if (w != pixelWidth || h != pixelHeight)
            {
                pixelWidth = w;
                pixelHeight = h;
                jacket = null;
                // Use the same pixel grid on first paint and after a seek.
            }
            if (jacket == null)
            {
                var layer = new DrawingVisual();
                RenderOptions.SetBitmapScalingMode(layer, BitmapScalingMode.HighQuality);
                using (var content = layer.RenderOpen())
                {
                    var rect = new Rect(0, 0, w, h);
                    content.PushClip(new RectangleGeometry(rect, 9 * dpi, 9 * dpi));
                    content.DrawImage(source, rect);
                    content.Pop();
                }
                var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(layer);
                bitmap.Freeze();
                jacket = bitmap;
                JacketBuilds++;
            }
            dc.DrawImage(jacket, new Rect(Math.Round(box.X * dpi) / dpi, Math.Round(box.Y * dpi) / dpi, w / dpi, h / dpi));
            return true;
        }

        sealed class Caption
        {
            FormattedText text;
            Typeface face;
            string label;
            double size, width, scale;

            internal FormattedText Fit(string value, Typeface typeface, double fontSize, double maxWidth, double dpi, Brush brush)
            {
                if (text == null || value != label || face != typeface || size != fontSize || width != maxWidth || scale != dpi)
                {
                    label = value;
                    face = typeface;
                    size = fontSize;
                    width = maxWidth;
                    scale = dpi;
                    text = new FormattedText(value.Replace('\n', ' ').Replace('\r', ' '),
                        System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, dpi);
                    text.TextAlignment = TextAlignment.Center;
                    text.MaxTextWidth = width;
                    text.MaxLineCount = 1;
                    text.Trimming = TextTrimming.CharacterEllipsis;
                }
                else text.SetForegroundBrush(brush);
                return text;
            }
        }
        readonly Caption songCaption = new Caption(), artistCaption = new Caption();

        double NowSec()
        {
            return ClockSecondsProvider != null ? ClockSecondsProvider() : wallClock.Elapsed.TotalSeconds;
        }

        static string ComputeCoverFingerprint(ImageSource img)
        {
            if (img == null) return "";
            var bs = img as BitmapSource;
            if (bs == null || bs.PixelWidth <= 0 || bs.PixelHeight <= 0)
                return "img:" + RuntimeHelpers.GetHashCode(img);

            try
            {
                int w = bs.PixelWidth;
                int h = bs.PixelHeight;
                unchecked
                {
                    int hash = (w * 397) ^ h;
                    int[,] pts = new int[,]
                    {
                        { w / 2, h / 2 },
                        { w / 4, h / 4 },
                        { (w * 3) / 4, h / 4 },
                        { w / 4, (h * 3) / 4 },
                        { (w * 3) / 4, (h * 3) / 4 }
                    };
                    byte[] px = new byte[4];
                    for (int i = 0; i < 5; i++)
                    {
                        int x = Math.Max(0, Math.Min(w - 1, pts[i, 0]));
                        int y = Math.Max(0, Math.Min(h - 1, pts[i, 1]));
                        var crop = new CroppedBitmap(bs, new Int32Rect(x, y, 1, 1));
                        var bgra = crop.Format == PixelFormats.Bgra32 ? (BitmapSource)crop : new FormatConvertedBitmap(crop, PixelFormats.Bgra32, null, 0);
                        bgra.CopyPixels(px, 4, 0);
                        hash = (hash * 397) ^ (px[0] | (px[1] << 8) | (px[2] << 16) | (px[3] << 24));
                    }
                    return w + "x" + h + ":" + hash;
                }
            }
            catch (Exception)
            {
                return "img:" + RuntimeHelpers.GetHashCode(img);
            }
        }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            Color highlight, sec, ink;
            LyricCueBuilder.ResolveColors(ctx, out highlight, out sec, out ink);

            // Explicit monotonic cover transition lifecycle (Empty / Stable / Transitioning / Completed / Cancelled).
            // Never uses MediaTime so backward seeks NEVER replay an already-completed cover crossfade, and releases
            // prevCover immediately on completion/cancel/seek/no-cover.
            if (!ReferenceEquals(currentCover, ctx.CoverArt)) jacket = null;
            if (ctx.CoverArt == null)
            {
                prevCover = null;
                currentCover = null;
                currentCoverKey = "";
                transitionState = CoverTransitionState.Empty;
            }
            else if (!ReferenceEquals(ctx.CoverArt, currentCover))
            {
                string nextKey = ComputeCoverFingerprint(ctx.CoverArt);
                if (currentCover == null && !hasRendered)
                {
                    currentCover = ctx.CoverArt;
                    currentCoverKey = nextKey;
                    prevCover = null;
                    transitionState = CoverTransitionState.Stable;
                }
                else if (!string.IsNullOrEmpty(nextKey) && string.Equals(nextKey, currentCoverKey, StringComparison.Ordinal))
                {
                    // Identical album artwork re-wrapped in a new BitmapSource -> swap cleanly without starting a fade
                    currentCover = ctx.CoverArt;
                }
                else if (ctx.ReducedMotion || ctx.IsSeeking)
                {
                    prevCover = null;
                    currentCover = ctx.CoverArt;
                    currentCoverKey = nextKey;
                    transitionState = CoverTransitionState.Completed;
                }
                else
                {
                    prevCover = currentCover;
                    currentCover = ctx.CoverArt;
                    currentCoverKey = nextKey;
                    transitionStyle = Ahenk.App.TrackTransitionController.ResolveEffectiveStyle(ctx.TrackTransitionStyle, false);
                    transitionSeconds = Ahenk.App.TrackTransitionController.ResolveDurationMs(transitionStyle, false) / 1000.0;
                    transitionStartSec = NowSec();
                    transitionState = CoverTransitionState.Transitioning;
                }
            }

            // WPF may paint the empty control before the first track is bound.
            // Only a real track or artwork establishes a previous visual state.
            hasRendered |= currentCover != null || !string.IsNullOrWhiteSpace(ctx.TrackTitle);
            double fadeAlpha = 1.0;
            if (transitionState == CoverTransitionState.Transitioning)
            {
                if (ctx.ReducedMotion || ctx.IsSeeking)
                {
                    prevCover = null;
                    transitionState = CoverTransitionState.Cancelled;
                    fadeAlpha = 1.0;
                }
                else
                {
                    double rawProgress = (NowSec() - transitionStartSec) / transitionSeconds;
                    if (rawProgress >= 1.0)
                    {
                        prevCover = null;
                        transitionState = CoverTransitionState.Completed;
                        fadeAlpha = 1.0;
                    }
                    else
                    {
                        fadeAlpha = LyricMotionMath.SmoothStep(Math.Max(0.0, rawProgress));
                    }
                }
            }

            bool landscape = width >= height * 1.12;
            Rect coverBox;
            Rect textZone;

            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            var face = LyricTypographyEngine.GetTypeface(typo);
            var boldFace = LyricTypographyEngine.GetTypeface(typo, FontWeights.Bold);

            if (landscape)
            {
                double side = Math.Min(safeArea.Bounds.Height * 0.62, safeArea.Bounds.Width * 0.34);
                double cx = safeArea.Bounds.Left + (safeArea.IsUltrawide ? safeArea.Bounds.Width * 0.08 : 0);
                double cy = safeArea.Bounds.Top + (safeArea.Bounds.Height - side - (typo.ShowStageMetadata ? 44.0 : 0)) * 0.5;
                coverBox = ComputeAspectFitRect(ctx.CoverArt, new Rect(cx, cy, side, side));
                double tx = coverBox.Right + Math.Max(28.0, width * 0.045);
                double tw = Math.Max(140.0, safeArea.Bounds.Right - tx);
                textZone = new Rect(tx, safeArea.Bounds.Top + 12.0, tw, Math.Max(120.0, safeArea.Bounds.Height - 24.0));
            }
            else
            {
                double side = Math.Min(safeArea.Bounds.Width * 0.68, safeArea.Bounds.Height * 0.39);
                double cx = (width - side) * 0.5;
                double cy = safeArea.Bounds.Top + 8.0;
                coverBox = ComputeAspectFitRect(ctx.CoverArt, new Rect(cx, cy, side, side));
                double metaH = typo.ShowStageMetadata && !string.IsNullOrWhiteSpace(ctx.TrackTitle) ? 46.0 : 10.0;
                double ty = coverBox.Bottom + metaH + 14.0;
                textZone = new Rect(safeArea.Bounds.Left, ty, safeArea.Bounds.Width, Math.Max(100.0, safeArea.Bounds.Bottom - ty));
            }

            // Leave the shared stage backdrop visible. Keep the audio-reactive wash
            // close to the jacket, without another full-viewport blending pass.
            if (!ctx.IsDesktopOverlay)
            {
                double lift = typo.AudioReactivity && !ctx.ReducedMotion ? ctx.Bass * .12 : 0;
                dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(primaryCol, .33 + lift), null,
                    new Point(coverBox.Left, coverBox.Top + coverBox.Height * .34), coverBox.Width * .38, coverBox.Height * .64);
                dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(secondaryCol, .30 + lift), null,
                    new Point(coverBox.Right, coverBox.Top + coverBox.Height * .68), coverBox.Width * .38, coverBox.Height * .58);
            }
            // Soft backdrop glow & subtle border around cover art
            dc.DrawRoundedRectangle(
                LyricTypographyEngine.GetFrozenBrush(Color.FromRgb(14, 15, 22), 0.88),
                LyricTypographyEngine.GetFrozenPen(highlight, 0.36, 1.25),
                new Rect(coverBox.X - 3, coverBox.Y - 3, coverBox.Width + 6, coverBox.Height + 6), 12, 12);

            if (currentCover != null && !DrawStableJacket(dc, coverBox, dpi))
            {
                var clip = new RectangleGeometry(coverBox, 9, 9);
                clip.Freeze();
                dc.PushClip(clip);
                if (transitionState == CoverTransitionState.Transitioning && fadeAlpha < 0.999)
                {
                    bool depth = transitionStyle == "DepthShift";
                    bool velvet = transitionStyle == "VelvetFade";
                    double midX = coverBox.X + coverBox.Width * .5;
                    double midY = coverBox.Y + coverBox.Height * .5;
                    if (prevCover != null)
                    {
                        double retreat = 1 - fadeAlpha * (depth ? .14 : .03);
                        if (depth || velvet) dc.PushTransform(new ScaleTransform(retreat, retreat, midX, midY));
                        dc.PushOpacity(velvet ? Math.Max(0, 1 - fadeAlpha * 1.3) : 1 - fadeAlpha);
                        dc.DrawImage(prevCover, ComputeAspectFitRect(prevCover, coverBox));
                        dc.Pop();
                        if (depth || velvet) dc.Pop();
                    }
                    if (transitionStyle == "LightSweep")
                    {
                        double edge = fadeAlpha * 1.7 - .5;
                        dc.PushOpacityMask(new LinearGradientBrush(Colors.White, Colors.Transparent,
                            new Point(edge, 0), new Point(edge + .23, .045)));
                    }
                    else dc.PushOpacity(velvet ? Math.Max(0, (fadeAlpha - .18) / .82) : fadeAlpha);
                    double scale = 1 - (1 - fadeAlpha) * (depth ? .19 : .035);
                    if (depth || velvet) dc.PushTransform(new ScaleTransform(scale, scale, midX, midY));
                    dc.DrawImage(currentCover, coverBox);
                    if (depth || velvet) dc.Pop();
                    dc.Pop();
                }
                else
                {
                    dc.DrawImage(currentCover, coverBox);
                }
                dc.Pop();
            }
            else if (currentCover == null)
            {
                DrawFallbackCoverArt(dc, coverBox, primaryCol, secondaryCol, highlight, ctx.TrackTitle, boldFace, dpi);
            }

            // Keep the title and artist within the artwork column even for long metadata.
            if (typo.ShowStageMetadata && !string.IsNullOrWhiteSpace(ctx.TrackTitle))
            {
                double metaMaxW = Math.Max(80, Math.Min(coverBox.Width + 32, safeArea.Bounds.Width));
                double font = landscape ? Math.Max(18, Math.Min(30, height * .027)) : 16;
                var tFt = songCaption.Fit(ctx.TrackTitle, boldFace, font, metaMaxW, dpi,
                    LyricTypographyEngine.GetFrozenBrush(Colors.WhiteSmoke, .96));
                double mx = coverBox.Left + (coverBox.Width - metaMaxW) * .5;
                double my = coverBox.Bottom + Math.Max(9, font * .62);
                dc.DrawText(tFt, new Point(mx, my));
                if (!string.IsNullOrWhiteSpace(ctx.TrackArtist))
                {
                    var aFt = artistCaption.Fit(ctx.TrackArtist, face, Math.Max(12, font * .72), metaMaxW, dpi,
                        LyricTypographyEngine.GetFrozenBrush(ColorScience.LiftMinimumLuma(ink, .72), .82));
                    dc.DrawText(aFt, new Point(mx, my + tFt.Height + 3));
                }
            }

            if (lines.Count == 0) return;

            double time = ctx.MediaTime;
            int rawIdx = LrcParser.IndexAt(lines, time);
            int focusIdx = Math.Max(0, rawIdx);
            var activeLine = lines[focusIdx];
            if (activeLine.IsSilenceMarker && focusIdx + 1 < lines.Count)
            {
                focusIdx++;
                activeLine = lines[focusIdx];
            }
            if (string.IsNullOrWhiteSpace(activeLine.Text)) return;

            var cueInfo = new LyricCueInfo
            {
                At = activeLine.At,
                ExplicitEnd = activeLine.End,
                HasExplicitEnd = activeLine.HasExplicitEnd,
                NextAt = focusIdx + 1 < lines.Count ? lines[focusIdx + 1].At : double.PositiveInfinity,
                IsLastCue = focusIdx == lines.Count - 1,
                IsLineLevel = true
            };
            double vis = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
            if (vis <= 0.02) return;

            var zoneSafe = new LyricSafeArea { Bounds = textZone, HorizontalMargin = 0, VerticalMargin = 0, MaxContentWidth = textZone.Width, MaxContentHeight = textZone.Height };
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(textZone.Width, textZone.Height, typo, 0.88);
            double minReadable = Math.Max(12.5, baseSize * 0.48);
            TextAlignment align = landscape ? TextAlignment.Left : TextAlignment.Center;
            double gapY = Math.Max(12.0, Math.Min(26.0, baseSize * 0.55 * typo.LineSpacing));

            var blocks = new List<MeasuredLyricBlock>(4);
            var isHotList = new List<bool>(4);
            int focusSlot = -1;

            int start = Math.Max(0, focusIdx - 1);
            int end = Math.Min(lines.Count - 1, focusIdx + 2);
            ctx.Diagnostics.VisualFocusIndex = focusIdx;
            ctx.Diagnostics.SemanticWordIndex = (ctx.ActiveLineIndex >= 0 && ctx.ActiveWordIndex >= 0)
                ? LyricCueBuilder.ComputeGlobalCueIndex(lines, ctx.ActiveLineIndex, ctx.ActiveWordIndex) : -1;
            ctx.Diagnostics.ReleaseProgress = ctx.ReleaseProgress;
            int accentedStart = -1, accentedLen = 0;
            bool accentedHot = false;
            int accentedBlockIdx = -1;
            for (int i = start; i <= end; i++)
            {
                var ln = lines[i];
                if (ln.IsSilenceMarker || string.IsNullOrWhiteSpace(ln.Text)) continue;
                bool isHot = (i == ctx.ActiveLineIndex) && LyricTimingPolicy.IsCueSemanticallyActive(time, ln.At, ln.End, ln.HasExplicitEnd);
                int rel = i - focusIdx;
                double op = isHot ? vis : Math.Max(0.18, typo.SecondaryOpacity * vis * (Math.Abs(rel) <= 1 ? 0.90 : 0.45));
                if (op <= 0.02) continue;

                Color c = isHot && !ln.HasWordTiming ? highlight : ink;
                double reqSize = isHot ? baseSize * 1.04 : baseSize * 0.80;
                var blk = LyricLayoutEngine.MeasureAndFitBlock(
                    ln.Text.Trim(), isHot ? boldFace : face, reqSize, minReadable,
                    LyricTypographyEngine.GetFrozenBrush(c, op),
                    textZone.Width, textZone.Height * (isHot ? 0.46 : 0.28),
                    align, dpi, zoneSafe, !isHot || !ln.HasWordTiming);
                int gStart = -1, gLen = 0;
                if (isHot && ln.HasWordTiming)
                    accentedHot = LyricCueBuilder.AccentWord(blk, ln, ctx.ActiveWordIndex, highlight, op, out gStart, out gLen);
                else if (isHot)
                {
                    accentedHot = true;
                    gStart = 0;
                    gLen = (blk.Text ?? "").Length;
                }

                blk.Priority = isHot ? 1 : (Math.Abs(rel) == 1 ? 2 : 3);
                blk.IsActive = isHot;
                blk.SourceIndex = i;
                blk.RenderedBounds = new Rect(textZone.X, textZone.Y + textZone.Height * 0.5 - blk.MeasuredHeight * 0.5, blk.Formatted.MaxTextWidth, blk.MeasuredHeight);
                if (isHot) { accentedStart = gStart; accentedLen = gLen; accentedBlockIdx = blocks.Count; }
                if (i == focusIdx) focusSlot = blocks.Count;
                blocks.Add(blk);
                isHotList.Add(isHot);
            }

            if (blocks.Count == 0) return;
            if (focusSlot < 0) focusSlot = 0;

            LyricCollisionResolver.ResolveVerticalStack(blocks, focusSlot, textZone.Y + textZone.Height * 0.5, zoneSafe, gapY);

            for (int bi = 0; bi < blocks.Count; bi++)
            {
                var blk = blocks[bi];
                if (!blk.Visible) continue;
                dc.DrawText(blk.Formatted, new Point(blk.RenderedBounds.X, blk.RenderedBounds.Top));

                var visualRect = LyricLayoutEngine.ComputeVisualRect(blk.Formatted, new Point(blk.RenderedBounds.X, blk.RenderedBounds.Top), 1.0, new Point(blk.RenderedBounds.X, blk.RenderedBounds.Top), align);
                LyricLayoutEngine.RecordBlock(ctx, blk.Text, blk.Formatted, visualRect, blk.FontSize, minReadable, 1.0, blk.Priority, blk.IsActive, false, zoneSafe);
                if (bi == accentedBlockIdx && blk.IsActive && accentedHot)
                {
                    var srcLn = lines[blk.SourceIndex];
                    int winIdx = srcLn.HasWordTiming ? ctx.ActiveWordIndex : 0;
                    string drawnWord = srcLn.HasWordTiming && winIdx >= 0 && winIdx < srcLn.Words.Length
                        ? (srcLn.Words[winIdx].Text ?? "").Trim()
                        : (srcLn.Text ?? "").Trim();
                    ctx.Diagnostics.HasVisualActiveHighlight = true;
                    ctx.Diagnostics.DrawOperationExecuted = true;
                    ctx.Diagnostics.ActiveVisualLineIndex = blk.SourceIndex;
                    ctx.Diagnostics.ActiveVisualWordIndex = winIdx;
                    ctx.Diagnostics.ActiveVisualWordInLineIndex = winIdx;
                    ctx.Diagnostics.ActiveVisualGlobalCueIndex = LyricCueBuilder.ComputeGlobalCueIndex(lines, blk.SourceIndex, winIdx);
                    ctx.Diagnostics.ActiveVisualWordText = drawnWord;
                    ctx.Diagnostics.HighlightedGlyphStart = accentedStart;
                    ctx.Diagnostics.HighlightedGlyphLength = accentedLen;
                    ctx.Diagnostics.CueStartTime = srcLn.HasWordTiming && ctx.ActiveWordIndex >= 0 && ctx.ActiveWordIndex < srcLn.Words.Length ? srcLn.Words[ctx.ActiveWordIndex].At : srcLn.At;
                    ctx.Diagnostics.CueEndTime = srcLn.HasWordTiming && ctx.ActiveWordIndex >= 0 && ctx.ActiveWordIndex < srcLn.Words.Length ? srcLn.Words[ctx.ActiveWordIndex].End : srcLn.End;
                    ctx.Diagnostics.HighlightProgress = ctx.WordProgress > 0 ? ctx.WordProgress : ctx.LineProgress;
                    ctx.Diagnostics.ActiveVisualScale = 1.0;
                    ctx.Diagnostics.ActiveVisualOpacity = vis;
                    ctx.Diagnostics.ActiveVisualColor = highlight;
                    ctx.Diagnostics.RenderedBounds = visualRect;
                }
            }
        }

        static void DrawFallbackCoverArt(DrawingContext dc, Rect coverBox, Color primary, Color secondary, Color highlight, string title, Typeface face, double dpi)
        {
            var bgGrad = new LinearGradientBrush(
                ColorScience.LerpOklab(Color.FromRgb(18, 20, 30), primary, 0.35),
                ColorScience.LerpOklab(Color.FromRgb(12, 12, 20), secondary, 0.35), 45.0);
            bgGrad.Freeze();
            dc.DrawRoundedRectangle(bgGrad, null, coverBox, 9, 9);

            Point center = new Point(coverBox.X + coverBox.Width * 0.5, coverBox.Y + coverBox.Height * 0.5);
            double rOuter = Math.Min(coverBox.Width, coverBox.Height) * 0.34;
            dc.DrawEllipse(null, LyricTypographyEngine.GetFrozenPen(highlight, 0.28, 1.2), center, rOuter, rOuter);
            dc.DrawEllipse(null, LyricTypographyEngine.GetFrozenPen(highlight, 0.16, 1.0), center, rOuter * 0.65, rOuter * 0.65);

            string monogram = string.IsNullOrWhiteSpace(title) ? "♫" : title.Trim().Substring(0, 1).ToUpperInvariant();
            var mFt = LyricTypographyEngine.GetOrCreateFormattedText(
                monogram, face, Math.Max(20.0, rOuter * 0.68),
                LyricTypographyEngine.GetFrozenBrush(Colors.WhiteSmoke, 0.78),
                coverBox.Width * 0.6, TextAlignment.Center, dpi);
            dc.DrawText(mFt, new Point(center.X - mFt.MaxTextWidth * 0.5, center.Y - mFt.Height * 0.5));
        }

        static Rect ComputeAspectFitRect(ImageSource img, Rect box)
        {
            if (img == null || img.Width <= 0 || img.Height <= 0)
                return box;
            double imgAspect = img.Width / img.Height;
            double boxAspect = box.Width / Math.Max(1.0, box.Height);
            double w, h;
            if (imgAspect >= boxAspect)
            {
                w = box.Width;
                h = w / imgAspect;
            }
            else
            {
                h = box.Height;
                w = h * imgAspect;
            }
            return new Rect(box.X + (box.Width - w) * 0.5, box.Y + (box.Height - h) * 0.5, w, h);
        }
    }
}
