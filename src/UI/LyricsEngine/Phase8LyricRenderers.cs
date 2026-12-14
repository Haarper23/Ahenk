using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;

namespace Ahenk.UI.LyricsEngine
{
    // 13. VELVET FLOW: Silk-like curved horizontal stream carrying upcoming phrases into a radiant focal crest.
    internal sealed class VelvetFlowRenderer : ILyricStyleRenderer
    {
        public LyricStyleId StyleId { get { return LyricStyleId.VelvetFlow; } }
        public string DisplayName { get { return "Velvet Flow"; } }
        Color primary = Color.FromRgb(100, 230, 203), secondary = Color.FromRgb(235, 178, 122), accent = Colors.White;
        List<Line> cachedLines;

        public void SetLyrics(List<Line> lines, LyricTimingKind kind) { cachedLines = lines; }
        public void SetPalette(Color p, Color s, Color a) { primary = p; secondary = s; accent = a; }
        public void InvalidateLayout() { }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (width < 8 || height < 8) return;
            var safe = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var face = LyricTypographyEngine.GetTypeface(typo);
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;

            if (ctx.IsInstrumental || ctx.PlaybackPhase == LyricPlaybackPhase.InstrumentalBreak)
            {
                double breath = ctx.ReducedMotion ? 0.55 : (0.45 + 0.35 * Math.Sin(ctx.MediaTime * 1.4));
                var hintBrush = LyricTypographyEngine.GetFrozenBrush(secondary, breath);
                var hintBlk = LyricLayoutEngine.MeasureAndFitBlock("Enstrümantal akış", face, Math.Max(15, height * 0.032), 11.0, hintBrush, safe.Bounds.Width * 0.7, safe.Bounds.Height * 0.3, TextAlignment.Center, dpi, safe, true);
                Point hp = LyricLayoutEngine.ClampOriginInsideSafeArea(new Point((safe.Bounds.Left + safe.Bounds.Width * 0.5) - hintBlk.Formatted.MaxTextWidth * 0.5, (safe.Bounds.Top + safe.Bounds.Height * 0.5) - hintBlk.MeasuredHeight * 0.5), hintBlk.Formatted, TextAlignment.Center, safe);
                dc.DrawText(hintBlk.Formatted, hp);
                LyricLayoutEngine.RecordBlock(ctx, "Enstrümantal akış", hintBlk.Formatted, new Rect(hp.X + (hintBlk.Formatted.MaxTextWidth - hintBlk.MeasuredWidth) * 0.5, hp.Y, hintBlk.MeasuredWidth, hintBlk.MeasuredHeight), hintBlk.FontSize, 11.0, 1.0, 10, false, true, safe);
                return;
            }

            var lines = (ctx.Lines != null && ctx.Lines.Count > 0) ? ctx.Lines : cachedLines;
            if (lines == null || lines.Count == 0 || ctx.PlaybackPhase == LyricPlaybackPhase.Completed) return;

            var cues = LyricCueBuilder.BuildWordCues(lines);
            if (cues.Count == 0) return;

            double time = ctx.MediaTime;
            int focus, actual;
            double releaseProg;
            LyricCueBuilder.ResolveVisualFocus(cues, time, out focus, out actual, out releaseProg);
            if (actual < 0 && time < cues[0].At && (cues[0].At - time) > 1.2) return;
            if (focus < 0) return;

            ctx.Diagnostics.VisualFocusIndex = focus;
            ctx.Diagnostics.SemanticWordIndex = actual;
            ctx.Diagnostics.ReleaseProgress = releaseProg;

            double spd = LyricMotionMath.Clamp(typo.MotionSpeed, 0.45, 2.0);
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 0.90);
            double minRead = Math.Max(11.5, Math.Min(baseSize * 0.44, safe.Bounds.Height * 0.055));

            double xOffset = 0;
            if (!ctx.ReducedMotion && actual >= 0 && focus + 1 < cues.Count)
            {
                double arr = LyricMotionMath.SmoothStep(LyricTimingPolicy.ComputeArrivalProgress(time, cues[focus + 1].At, cues[focus].At, false, typo.TransitionSoftness / spd));
                xOffset = -width * 0.10 * arr;
            }

            int start = Math.Max(0, focus - 2);
            int end = Math.Min(cues.Count - 1, focus + 2);
            double centerX = (ctx.SceneAnchor.HasValue ? ctx.SceneAnchor.Value.X : (safe.Bounds.Left + safe.Bounds.Width * 0.5)) + xOffset;
            double centerY = ctx.SceneAnchor.HasValue ? ctx.SceneAnchor.Value.Y : (safe.Bounds.Top + safe.Bounds.Height * 0.5);
            centerX = LyricMotionMath.Clamp(centerX, safe.Bounds.Left + safe.Bounds.Width * 0.25, safe.Bounds.Right - safe.Bounds.Width * 0.25);
            centerY = LyricMotionMath.Clamp(centerY, safe.Bounds.Top + safe.Bounds.Height * 0.28, safe.Bounds.Bottom - safe.Bounds.Height * 0.28);

            double spacing = Math.Max(95, safe.Bounds.Width * 0.21 * typo.WordSpacing);
            var placedRects = new List<Rect>(8);
            var anchorPts = new List<Point>(8);

            // Render & lock focal cue first
            var fCue = cues[focus];
            bool focusHot = (focus == actual);
            Color fCol = focusHot ? primary : ColorScience.LerpOklab(secondary, Colors.WhiteSmoke, 0.35);
            var fBrush = LyricTypographyEngine.GetFrozenBrush(fCol, focusHot ? 1.0 : Math.Max(0.45, typo.SecondaryOpacity));
            double fReq = focusHot ? baseSize * 1.14 : Math.Max(minRead, baseSize * 0.84);
            var fBlk = LyricLayoutEngine.MeasureAndFitBlock(fCue.Text, face, fReq, minRead, fBrush,
                safe.Bounds.Width * 0.88, safe.Bounds.Height * 0.46, TextAlignment.Center, dpi, safe, true);
            double fRawY = centerY - fBlk.MeasuredHeight * 0.5;
            Point fOrigin = LyricLayoutEngine.ClampOriginInsideSafeArea(
                new Point(centerX - fBlk.Formatted.MaxTextWidth * 0.5, fRawY), fBlk.Formatted, TextAlignment.Center, safe);
            double fVisLeft = fOrigin.X + (fBlk.Formatted.MaxTextWidth - fBlk.MeasuredWidth) * 0.5;
            var fRect = new Rect(fVisLeft, fOrigin.Y, fBlk.MeasuredWidth, fBlk.MeasuredHeight);
            Point fCenter = new Point(fVisLeft + fBlk.MeasuredWidth * 0.5, fOrigin.Y + fBlk.MeasuredHeight * 0.5);
            placedRects.Add(fRect);

            // Neighbor placements (collision-free and strictly inside safe bounds)
            var items = new List<KeyValuePair<int, Rect>>();
            var origins = new List<Point>();
            var blks = new List<MeasuredLyricBlock>();
            for (int i = start; i <= end; i++)
            {
                if (i == focus)
                {
                    anchorPts.Add(fCenter);
                    continue;
                }
                int rel = i - focus;
                double distFade = Math.Max(0.24, 1.0 - Math.Abs(rel) * 0.26);
                Color nCol = ColorScience.LerpOklab(secondary, Colors.WhiteSmoke, 0.30);
                var nBrush = LyricTypographyEngine.GetFrozenBrush(nCol, distFade * typo.SecondaryOpacity);
                double nReq = Math.Max(minRead, baseSize * (0.72 - Math.Abs(rel) * 0.05));
                double nMaxW = Math.Max(60, Math.Min(spacing * 0.84, safe.Bounds.Width * 0.38));
                var nBlk = LyricLayoutEngine.MeasureAndFitBlock(cues[i].Text, face, nReq, minRead, nBrush,
                    nMaxW, safe.Bounds.Height * 0.32, TextAlignment.Center, dpi, safe, true);
                double px = centerX + rel * spacing;
                double py = centerY + Math.Sin(rel * 0.85 + (ctx.ReducedMotion ? 0 : time * 0.35)) * Math.Min(28, safe.Bounds.Height * 0.06);
                double nLeft = px - nBlk.MeasuredWidth * 0.5;
                double nTop = LyricMotionMath.Clamp(py - nBlk.MeasuredHeight * 0.5, safe.Bounds.Top + 2, safe.Bounds.Bottom - nBlk.MeasuredHeight - 2);
                if (nLeft < safe.Bounds.Left + 2 || nLeft + nBlk.MeasuredWidth > safe.Bounds.Right - 2)
                    continue;

                var cand = new Rect(nLeft, nTop, nBlk.MeasuredWidth, nBlk.MeasuredHeight);
                bool collides = false;
                for (int p = 0; p < placedRects.Count; p++)
                {
                    if (LyricCollisionResolver.Intersects(cand, placedRects[p], 8.0))
                    {
                        collides = true;
                        break;
                    }
                }
                if (collides) continue;

                placedRects.Add(cand);
                anchorPts.Add(new Point(nLeft + nBlk.MeasuredWidth * 0.5, nTop + nBlk.MeasuredHeight * 0.5));
                items.Add(new KeyValuePair<int, Rect>(i, cand));
                origins.Add(new Point(nLeft - (nBlk.Formatted.MaxTextWidth - nBlk.MeasuredWidth) * 0.5, nTop));
                blks.Add(nBlk);
            }

            if (anchorPts.Count >= 2)
            {
                anchorPts.Sort((a, b) => a.X.CompareTo(b.X));
                var sg = new StreamGeometry();
                using (var gc = sg.Open())
                {
                    gc.BeginFigure(anchorPts[0], false, false);
                    for (int k = 1; k < anchorPts.Count; k++)
                    {
                        Point prev = anchorPts[k - 1], cur = anchorPts[k];
                        gc.QuadraticBezierTo(new Point((prev.X + cur.X) * 0.5, prev.Y), cur, true, false);
                    }
                }
                sg.Freeze();
                dc.DrawGeometry(null, LyricTypographyEngine.GetFrozenPen(ColorScience.LerpOklab(primary, secondary, 0.4), 0.34, Math.Max(1.2, width * 0.0014)), sg);
            }

            // Draw neighbors first, focal on top
            for (int k = 0; k < items.Count; k++)
            {
                int idx = items[k].Key;
                Rect r = items[k].Value;
                var nb = blks[k];
                dc.DrawText(nb.Formatted, origins[k]);
                LyricLayoutEngine.RecordBlock(ctx, cues[idx].Text, nb.Formatted, r, nb.FontSize, minRead, 1.0, 20, false, false, safe);
            }

            if (focusHot)
            {
                var glowBrush = LyricTypographyEngine.GetRadialGlowBrush(primary, 0.26 + 0.14 * ctx.AudioLevel);
                dc.DrawEllipse(glowBrush, null, fCenter, fRect.Width * 0.65 + 22, fRect.Height * 0.85 + 14);
            }
            dc.DrawText(fBlk.Formatted, fOrigin);
            LyricLayoutEngine.RecordBlock(ctx, fCue.Text, fBlk.Formatted, fRect, fBlk.FontSize, minRead, 1.0, 100, focusHot, false, safe);

            if (focusHot)
            {
                ctx.Diagnostics.HasVisualActiveHighlight = true;
                ctx.Diagnostics.DrawOperationExecuted = true;
                ctx.Diagnostics.ActiveVisualWordInLineIndex = fCue.WordIndexInLine;
                ctx.Diagnostics.ActiveVisualWordIndex = fCue.WordIndexInLine;
                ctx.Diagnostics.ActiveVisualGlobalCueIndex = focus;
                ctx.Diagnostics.ActiveVisualLineIndex = fCue.LineIndex;
                ctx.Diagnostics.ActiveVisualWordText = (fCue.Text ?? "").Trim();
                ctx.Diagnostics.CueStartTime = fCue.At;
                ctx.Diagnostics.CueEndTime = fCue.End;
                ctx.Diagnostics.ActiveVisualScale = 1.14;
                ctx.Diagnostics.ActiveVisualOpacity = 1.0;
                ctx.Diagnostics.ActiveVisualColor = primary;
            }
        }
    }

    // 14. PRISM FOCUS: Razor-sharp central lyric framing subtle optical chromatic split layers behind emphasis.
    internal sealed class PrismFocusRenderer : ILyricStyleRenderer
    {
        public LyricStyleId StyleId { get { return LyricStyleId.PrismFocus; } }
        public string DisplayName { get { return "Prism Focus"; } }
        Color primary = Color.FromRgb(104, 232, 224), secondary = Color.FromRgb(255, 130, 178), accent = Colors.White;
        List<Line> cachedLines;

        public void SetLyrics(List<Line> lines, LyricTimingKind kind) { cachedLines = lines; }
        public void SetPalette(Color p, Color s, Color a) { primary = p; secondary = s; accent = a; }
        public void InvalidateLayout() { }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            var lines = (ctx.Lines != null && ctx.Lines.Count > 0) ? ctx.Lines : cachedLines;
            if (width < 8 || height < 8 || lines == null || lines.Count == 0 || ctx.PlaybackPhase == LyricPlaybackPhase.Completed) return;
            var safe = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var face = LyricTypographyEngine.GetTypeface(typo);
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;

            var cues = LyricCueBuilder.BuildWordCues(lines);
            if (cues.Count == 0) return;

            double time = ctx.MediaTime;
            int focus, actual;
            double releaseProg;
            LyricCueBuilder.ResolveVisualFocus(cues, time, out focus, out actual, out releaseProg);
            if (actual < 0 && time < cues[0].At && (cues[0].At - time) > 1.2) return;
            if (focus < 0) return;

            ctx.Diagnostics.VisualFocusIndex = focus;
            ctx.Diagnostics.SemanticWordIndex = actual;
            ctx.Diagnostics.ReleaseProgress = releaseProg;

            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 1.0);
            double minRead = Math.Max(11.5, Math.Min(baseSize * 0.45, safe.Bounds.Height * 0.055));
            double cx = ctx.SceneAnchor.HasValue ? ctx.SceneAnchor.Value.X : (safe.Bounds.Left + safe.Bounds.Width * 0.5);
            double cy = ctx.SceneAnchor.HasValue ? ctx.SceneAnchor.Value.Y : (safe.Bounds.Top + safe.Bounds.Height * 0.5);

            var cur = cues[focus];
            bool isHot = actual >= 0;
            double refractionShift = (ctx.ReducedMotion ? 1.5 : 2.5 + 3.5 * ctx.Bass) * (isHot ? 1.0 : 0.35);

            var mainBrush = LyricTypographyEngine.GetFrozenBrush(isHot ? Colors.White : Color.FromRgb(180, 188, 204), isHot ? 1.0 : 0.42);
            var mainBlk = LyricLayoutEngine.MeasureAndFitBlock(cur.Text, face, baseSize * (isHot ? 1.20 : 0.94), minRead, mainBrush,
                safe.Bounds.Width * 0.88, safe.Bounds.Height * 0.54, TextAlignment.Center, dpi, safe, true);
            Point pMain = LyricLayoutEngine.ClampOriginInsideSafeArea(
                new Point(cx - mainBlk.Formatted.MaxTextWidth * 0.5, cy - mainBlk.MeasuredHeight * 0.52), mainBlk.Formatted, TextAlignment.Center, safe);
            var mainRect = new Rect(pMain.X + (mainBlk.Formatted.MaxTextWidth - mainBlk.MeasuredWidth) * 0.5, pMain.Y, mainBlk.MeasuredWidth, mainBlk.MeasuredHeight);

            if (isHot)
            {
                var ftLeft = LyricTypographyEngine.GetOrCreateFormattedText(string.IsNullOrEmpty(mainBlk.BalancedText) ? cur.Text : mainBlk.BalancedText, face, mainBlk.FontSize,
                    LyricTypographyEngine.GetFrozenBrush(primary, 0.26), mainBlk.Formatted.MaxTextWidth, TextAlignment.Center, dpi);
                var ftRight = LyricTypographyEngine.GetOrCreateFormattedText(string.IsNullOrEmpty(mainBlk.BalancedText) ? cur.Text : mainBlk.BalancedText, face, mainBlk.FontSize,
                    LyricTypographyEngine.GetFrozenBrush(secondary, 0.24), mainBlk.Formatted.MaxTextWidth, TextAlignment.Center, dpi);
                dc.DrawText(ftLeft, new Point(pMain.X - refractionShift, pMain.Y - 1));
                dc.DrawText(ftRight, new Point(pMain.X + refractionShift, pMain.Y + 1));
                dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(ColorScience.LerpOklab(primary, secondary, 0.5), 0.22),
                    null, new Point(cx, mainRect.Top + mainRect.Height * 0.5), Math.Max(90, mainRect.Width * 0.72), Math.Max(36, mainRect.Height * 0.80));
            }
            dc.DrawText(mainBlk.Formatted, pMain);
            LyricLayoutEngine.RecordBlock(ctx, cur.Text, mainBlk.Formatted, mainRect, mainBlk.FontSize, minRead, 1.0, 100, isHot, false, safe);

            if (focus + 1 < cues.Count)
            {
                double remainH = safe.Bounds.Bottom - (mainRect.Bottom + 10.0);
                if (remainH >= minRead + 6.0)
                {
                    var nextBrush = LyricTypographyEngine.GetFrozenBrush(Color.FromRgb(175, 185, 200), typo.SecondaryOpacity * 0.72);
                    var nextBlk = LyricLayoutEngine.MeasureAndFitBlock(cues[focus + 1].Text, face, Math.Max(minRead, baseSize * 0.58), minRead,
                        nextBrush, safe.Bounds.Width * 0.76, remainH, TextAlignment.Center, dpi, safe, true);
                    double nextY = mainRect.Bottom + 10.0;
                    if (nextY + nextBlk.MeasuredHeight <= safe.Bounds.Bottom)
                    {
                        Point pNext = LyricLayoutEngine.ClampOriginInsideSafeArea(
                            new Point(cx - nextBlk.Formatted.MaxTextWidth * 0.5, nextY), nextBlk.Formatted, TextAlignment.Center, safe);
                        var nextRect = new Rect(pNext.X + (nextBlk.Formatted.MaxTextWidth - nextBlk.MeasuredWidth) * 0.5, pNext.Y, nextBlk.MeasuredWidth, nextBlk.MeasuredHeight);
                        if (!LyricCollisionResolver.Intersects(nextRect, mainRect, 4.0))
                        {
                            dc.DrawText(nextBlk.Formatted, pNext);
                            LyricLayoutEngine.RecordBlock(ctx, cues[focus + 1].Text, nextBlk.Formatted, nextRect, nextBlk.FontSize, minRead, 1.0, 40, false, false, safe);
                        }
                    }
                }
            }

            if (isHot)
            {
                ctx.Diagnostics.HasVisualActiveHighlight = true;
                ctx.Diagnostics.DrawOperationExecuted = true;
                ctx.Diagnostics.ActiveVisualWordInLineIndex = cur.WordIndexInLine;
                ctx.Diagnostics.ActiveVisualWordIndex = cur.WordIndexInLine;
                ctx.Diagnostics.ActiveVisualGlobalCueIndex = focus;
                ctx.Diagnostics.ActiveVisualLineIndex = cur.LineIndex;
                ctx.Diagnostics.ActiveVisualWordText = (cur.Text ?? "").Trim();
                ctx.Diagnostics.CueStartTime = cur.At;
                ctx.Diagnostics.CueEndTime = cur.End;
                ctx.Diagnostics.ActiveVisualScale = 1.20;
                ctx.Diagnostics.ActiveVisualOpacity = 1.0;
                ctx.Diagnostics.ActiveVisualColor = primary;
            }
        }
    }

    // 15. HORIZON STORIES: Ultra-wide / Panorama timeline keeping active words bezel-safe with horizontal story staging.
    internal sealed class HorizonStoriesRenderer : ILyricStyleRenderer
    {
        public LyricStyleId StyleId { get { return LyricStyleId.HorizonStories; } }
        public string DisplayName { get { return "Horizon Stories"; } }
        Color primary = Color.FromRgb(240, 198, 128), secondary = Color.FromRgb(106, 224, 198), accent = Colors.White;
        List<Line> cachedLines;

        public void SetLyrics(List<Line> lines, LyricTimingKind kind) { cachedLines = lines; }
        public void SetPalette(Color p, Color s, Color a) { primary = p; secondary = s; accent = a; }
        public void InvalidateLayout() { }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            var lines = (ctx.Lines != null && ctx.Lines.Count > 0) ? ctx.Lines : cachedLines;
            if (width < 8 || height < 8 || lines == null || lines.Count == 0 || ctx.PlaybackPhase == LyricPlaybackPhase.Completed) return;
            var safe = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var face = LyricTypographyEngine.GetTypeface(typo);
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;

            var cues = LyricCueBuilder.BuildWordCues(lines);
            if (cues.Count == 0) return;

            double time = ctx.MediaTime;
            int focus, actual;
            double releaseProg;
            LyricCueBuilder.ResolveVisualFocus(cues, time, out focus, out actual, out releaseProg);
            if (actual < 0 && time < cues[0].At && (cues[0].At - time) > 1.2) return;
            if (focus < 0) return;

            ctx.Diagnostics.VisualFocusIndex = focus;
            ctx.Diagnostics.SemanticWordIndex = actual;
            ctx.Diagnostics.ReleaseProgress = releaseProg;

            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 0.88);
            double minRead = Math.Max(11.5, Math.Min(baseSize * 0.45, safe.Bounds.Height * 0.055));
            double rawAnchorX = ctx.SceneAnchor.HasValue ? ctx.SceneAnchor.Value.X : (safe.Bounds.Left + safe.Bounds.Width * 0.5);
            double focusX = LyricMotionMath.Clamp(rawAnchorX, safe.Bounds.Left + safe.Bounds.Width * 0.25, safe.Bounds.Right - safe.Bounds.Width * 0.25);
            double baseY = safe.Bounds.Top + safe.Bounds.Height * 0.48;

            double railY = Math.Min(safe.Bounds.Bottom - 10.0, baseY + baseSize * 0.92);
            dc.DrawRoundedRectangle(LyricTypographyEngine.GetFrozenBrush(secondary, 0.22), null,
                new Rect(safe.Bounds.Left + 16, railY, Math.Max(20, safe.Bounds.Width - 32), 2), 1, 1);

            var placedRects = new List<Rect>(8);
            bool focusHot = (focus == actual);
            var fBrush = LyricTypographyEngine.GetFrozenBrush(focusHot ? primary : ColorScience.LerpOklab(secondary, Colors.WhiteSmoke, 0.45), focusHot ? 1.0 : typo.SecondaryOpacity);
            var fBlk = LyricLayoutEngine.MeasureAndFitBlock(cues[focus].Text, face,
                focusHot ? baseSize * 1.12 : Math.Max(minRead, baseSize * 0.82), minRead, fBrush,
                safe.Bounds.Width * 0.86, Math.Max(28, railY - safe.Bounds.Top - 8), TextAlignment.Center, dpi, safe, true);
            Point fOrig = LyricLayoutEngine.ClampOriginInsideSafeArea(
                new Point(focusX - fBlk.Formatted.MaxTextWidth * 0.5, baseY - fBlk.MeasuredHeight * 0.5), fBlk.Formatted, TextAlignment.Center, safe);
            var fRect = new Rect(fOrig.X + (fBlk.Formatted.MaxTextWidth - fBlk.MeasuredWidth) * 0.5, fOrig.Y, fBlk.MeasuredWidth, fBlk.MeasuredHeight);
            placedRects.Add(fRect);
            dc.DrawText(fBlk.Formatted, fOrig);
            LyricLayoutEngine.RecordBlock(ctx, cues[focus].Text, fBlk.Formatted, fRect, fBlk.FontSize, minRead, 1.0, 100, focusHot, false, safe);

            if (focusHot)
                dc.DrawEllipse(LyricTypographyEngine.GetFrozenBrush(primary, 0.90), null, new Point(fRect.Left + fRect.Width * 0.5, railY + 1), 4.5, 4.5);

            double laneStep = Math.Max(105, Math.Min(safe.Bounds.Width * 0.28, width * 0.24));
            int start = Math.Max(0, focus - 2);
            int end = Math.Min(cues.Count - 1, focus + 2);
            for (int i = start; i <= end; i++)
            {
                if (i == focus) continue;
                int rel = i - focus;
                double op = Math.Max(0.24, typo.SecondaryOpacity * (1.0 - Math.Abs(rel) * 0.24));
                var fg = ColorScience.LerpOklab(secondary, Colors.WhiteSmoke, 0.45);
                var nBlk = LyricLayoutEngine.MeasureAndFitBlock(cues[i].Text, face, Math.Max(minRead, baseSize * 0.72), minRead,
                    LyricTypographyEngine.GetFrozenBrush(fg, op), Math.Max(60, Math.Min(laneStep * 0.86, safe.Bounds.Width * 0.36)),
                    Math.Max(26, railY - safe.Bounds.Top - 8), TextAlignment.Center, dpi, safe, true);
                double nx = focusX + rel * laneStep;
                double nLeft = nx - nBlk.MeasuredWidth * 0.5;
                double nTop = LyricMotionMath.Clamp(baseY - nBlk.MeasuredHeight * 0.5, safe.Bounds.Top + 2, safe.Bounds.Bottom - nBlk.MeasuredHeight - 2);
                if (nLeft < safe.Bounds.Left + 2 || nLeft + nBlk.MeasuredWidth > safe.Bounds.Right - 2) continue;

                var cand = new Rect(nLeft, nTop, nBlk.MeasuredWidth, nBlk.MeasuredHeight);
                bool overlap = false;
                for (int p = 0; p < placedRects.Count; p++)
                {
                    if (LyricCollisionResolver.Intersects(cand, placedRects[p], 8.0)) { overlap = true; break; }
                }
                if (overlap) continue;
                placedRects.Add(cand);
                Point nOrig = new Point(nLeft - (nBlk.Formatted.MaxTextWidth - nBlk.MeasuredWidth) * 0.5, nTop);
                dc.DrawText(nBlk.Formatted, nOrig);
                LyricLayoutEngine.RecordBlock(ctx, cues[i].Text, nBlk.Formatted, cand, nBlk.FontSize, minRead, 1.0, 30, false, false, safe);
            }

            if (focusHot)
            {
                ctx.Diagnostics.HasVisualActiveHighlight = true;
                ctx.Diagnostics.DrawOperationExecuted = true;
                ctx.Diagnostics.ActiveVisualWordInLineIndex = cues[focus].WordIndexInLine;
                ctx.Diagnostics.ActiveVisualWordIndex = cues[focus].WordIndexInLine;
                ctx.Diagnostics.ActiveVisualGlobalCueIndex = focus;
                ctx.Diagnostics.ActiveVisualLineIndex = cues[focus].LineIndex;
                ctx.Diagnostics.ActiveVisualWordText = (cues[focus].Text ?? "").Trim();
                ctx.Diagnostics.CueStartTime = cues[focus].At;
                ctx.Diagnostics.CueEndTime = cues[focus].End;
                ctx.Diagnostics.ActiveVisualScale = 1.12;
                ctx.Diagnostics.ActiveVisualOpacity = 1.0;
                ctx.Diagnostics.ActiveVisualColor = primary;
            }
        }
    }
}
