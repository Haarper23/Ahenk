using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;

namespace Ahenk.UI.LyricsEngine
{
    // Messenger 2.0 (Phase 9.6.2): Smooth chat bubble stream with 4 layouts, direct alpha brushes,
    // top glass highlight, deterministic spring entry, and guarded typing anticipation.
    internal sealed class MessengerRenderer : ILyricStyleRenderer
    {
        public LyricStyleId StyleId { get { return LyricStyleId.Messenger; } }
        public string DisplayName { get { return "Messenger"; } }

        Color primary = Color.FromRgb(108, 174, 255);
        Color secondary = Color.FromRgb(164, 148, 255);
        Color accent = Colors.White;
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

            Color cHi, cSec, ink;
            LyricCueBuilder.ResolveColors(ctx, out cHi, out cSec, out ink);

            if (ctx.IsInstrumental || ctx.PlaybackPhase == LyricPlaybackPhase.InstrumentalBreak)
            {
                double b = ctx.ReducedMotion ? 0.55 : (0.45 + 0.30 * Math.Sin(ctx.EffectiveLyricTime * 1.6));
                var waitBlk = LyricLayoutEngine.MeasureAndFitBlock("...", face, Math.Max(18, height * 0.042), 12.0,
                    LyricTypographyEngine.GetFrozenBrush(cSec, b), safe.Bounds.Width * 0.4, safe.Bounds.Height * 0.2, TextAlignment.Center, dpi, safe, true);
                Point wp = LyricLayoutEngine.ClampOriginInsideSafeArea(
                    new Point(safe.Bounds.Left + (safe.Bounds.Width - waitBlk.Formatted.MaxTextWidth) * 0.5, safe.Bounds.Top + (safe.Bounds.Height - waitBlk.MeasuredHeight) * 0.5),
                    waitBlk.Formatted, TextAlignment.Center, safe);
                dc.DrawText(waitBlk.Formatted, wp);
                LyricLayoutEngine.RecordBlock(ctx, "...", waitBlk.Formatted, new Rect(wp.X + (waitBlk.Formatted.MaxTextWidth - waitBlk.MeasuredWidth) * 0.5, wp.Y, waitBlk.MeasuredWidth, waitBlk.MeasuredHeight),
                    waitBlk.FontSize, 12.0, 1.0, 10, false, true, safe);
                return;
            }

            var lines = (ctx.Lines != null && ctx.Lines.Count > 0) ? ctx.Lines : cachedLines;
            if (lines == null || lines.Count == 0 || ctx.PlaybackPhase == LyricPlaybackPhase.Completed) return;

            int activeLine = ctx.ActiveLineIndex;
            double time = ctx.EffectiveLyricTime;
            if (activeLine < 0)
            {
                int raw = LrcParser.IndexAt(lines, time);
                if (raw >= 0) activeLine = raw;
                else if (lines.Count > 0 && (lines[0].At - time) <= 0.45) activeLine = 0;
                else return;
            }

            bool isFocusedLine = (ctx.ActiveLineIndex == activeLine) && activeLine >= 0;
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 0.84);
            if (ctx.Direction != null) baseSize *= Math.Max(0.92, Math.Min(1.08, 0.96 + ctx.Direction.IntensityMultiplier * 0.04));
            double minRead = Math.Max(11.5, Math.Min(baseSize * 0.45, safe.Bounds.Height * 0.055));

            double colW = Math.Min(safe.MaxContentWidth, safe.IsPortrait ? safe.Bounds.Width * 0.92 : safe.Bounds.Width * 0.82);
            double colLeft = safe.Bounds.Left + (safe.Bounds.Width - colW) * 0.5;
            double bubbleMaxW = Math.Max(140.0, colW * 0.74);

            string layout = LightSettings.NormalizeMessengerLayout(typo.MessengerLayout);
            if (layout == "Auto")
            {
                string lineTxt = (lines[activeLine].Text ?? "").Trim();
                bool explicitDuet = lineTxt.Contains(":") && lineTxt.IndexOf(':') <= 18;
                layout = explicitDuet ? "Dialogue" : "Left";
            }

            var indices = new List<int>(4);
            int startIdx = Math.Max(0, activeLine - 2);
            for (int i = startIdx; i <= activeLine; i++)
            {
                if (lines[i] != null && !lines[i].IsSilenceMarker && !string.IsNullOrWhiteSpace(lines[i].Text))
                    indices.Add(i);
            }
            if (indices.Count == 0) return;

            var blocks = new List<MeasuredLyricBlock>(indices.Count);
            var textAligns = new List<TextAlignment>(indices.Count);
            var isRightList = new List<bool>(indices.Count);
            var isActiveList = new List<bool>(indices.Count);

            for (int k = 0; k < indices.Count; k++)
            {
                int li = indices[k];
                var line = lines[li];
                bool isAct = (li == activeLine);
                double age = Math.Max(0, time - line.At);
                var tr = LyricMotionDirector.EvaluateLineTransition(ctx, line.At, line.End, k, DirectorMotionProfile.Messenger());

                double alpha = isAct
                    ? (isFocusedLine ? 0.98 : Math.Max(0.45, 1.0 - ctx.ReleaseProgress * 0.7))
                    : Math.Max(0.30, (typo.SecondaryOpacity * 0.95) - (activeLine - li) * 0.16);
                alpha *= tr.StaggerOpacity;

                var textBrush = LyricTypographyEngine.GetFrozenBrush(ink, alpha);
                double reqSize = isAct ? baseSize * 0.92 : Math.Max(minRead, baseSize * 0.74);

                bool rightSide = layout == "Dialogue" && (li % 2 == 1);
                TextAlignment ta = layout == "Centered" ? TextAlignment.Center : TextAlignment.Left;
                bool useCache = !isAct || !isFocusedLine || !line.HasWordTiming || ctx.ActiveWordIndex < 0;

                var blk = LyricLayoutEngine.MeasureAndFitBlock((line.Text ?? "").Trim(), face, reqSize, minRead,
                    textBrush, bubbleMaxW - 36, safe.Bounds.Height * 0.30, ta, dpi, safe, useCache);

                if (!useCache && line.HasWordTiming && ctx.ActiveWordIndex >= 0 && ctx.ActiveWordIndex < line.Words.Length)
                {
                    int wStart, wLen;
                    if (LyricCueBuilder.AccentWord(blk, line, ctx.ActiveWordIndex, cHi, Math.Max(0.9, alpha), out wStart, out wLen))
                    {
                        ctx.Diagnostics.HighlightedGlyphStart = wStart;
                        ctx.Diagnostics.HighlightedGlyphLength = wLen;
                    }
                }

                blocks.Add(blk);
                textAligns.Add(ta);
                isRightList.Add(rightSide);
                isActiveList.Add(isAct);
            }

            // Stack bottom-up centered cleanly in safe bounds
            double padX = 18.0;
            double padY = 12.0;
            double gap = Math.Max(10.0, safe.Bounds.Height * 0.024);
            double totalH = 0;
            for (int k = 0; k < blocks.Count; k++)
                totalH += blocks[k].MeasuredHeight + padY * 2.0 + (k > 0 ? gap : 0);

            double curY = Math.Max(safe.Bounds.Top + 6, safe.Bounds.Top + (safe.Bounds.Height - totalH) * 0.5);
            for (int k = 0; k < blocks.Count; k++)
            {
                int li = indices[k];
                var line = lines[li];
                var blk = blocks[k];
                bool isAct = isActiveList[k];
                bool isRight = isRightList[k];
                var tr = LyricMotionDirector.EvaluateLineTransition(ctx, line.At, line.End, k, DirectorMotionProfile.Messenger());

                double bw = Math.Min(colW, Math.Max(110.0, blk.MeasuredWidth + padX * 2.0));
                double bh = blk.MeasuredHeight + padY * 2.0;
                if (curY + bh > safe.Bounds.Bottom) break;

                double bx;
                if (layout == "Centered") bx = colLeft + (colW - bw) * 0.5;
                else if (isRight) bx = colLeft + colW - bw;
                else bx = colLeft;

                double liftY = ctx.ReducedMotion ? 0 : tr.StaggerOffsetY;
                bx = Math.Max(safe.Bounds.Left, Math.Min(safe.Bounds.Right - bw, bx));
                double by = Math.Max(safe.Bounds.Top, Math.Min(safe.Bounds.Bottom - bh, curY + liftY));

                double focusBal = ctx.Choreography != null ? Math.Max(0.35, Math.Min(1.0, ctx.Choreography.FocusBalance)) : 1.0;
                Color fillBase = isAct
                    ? ColorScience.LerpOklab(Color.FromRgb(22, 26, 38), isRight ? cSec : cHi, 0.24)
                    : Color.FromRgb(18, 22, 32);
                double fillAlpha = (isAct ? 0.88 : Math.Max(0.45, typo.SecondaryOpacity * 0.85)) * (0.55 + 0.45 * focusBal);
                var bubbleBrush = LyricTypographyEngine.GetFrozenBrush(fillBase, fillAlpha * tr.StaggerOpacity);
                var borderPen = LyricTypographyEngine.GetFrozenPen(isAct ? (isRight ? cSec : cHi) : Colors.White, (isAct ? 0.55 : 0.14) * focusBal, isAct ? 1.4 : 0.9);
                var bubbleRect = new Rect(bx, by, bw, bh);
                dc.DrawRoundedRectangle(bubbleBrush, borderPen, bubbleRect, 16, 16);

                // Subtle top specular highlight edge
                var sheenBrush = LyricTypographyEngine.GetFrozenBrush(Colors.White, isAct ? 0.12 : 0.05);
                dc.DrawRoundedRectangle(sheenBrush, null, new Rect(bx + 8, by + 2, Math.Max(20, bw - 16), 2.0), 1, 1);

                Point textPt = new Point(
                    layout == "Centered" ? (bx + (bw - blk.Formatted.MaxTextWidth) * 0.5) : (bx + padX),
                    by + padY);
                dc.DrawText(blk.Formatted, textPt);

                var visRect = new Rect(bx + padX, by + padY, blk.MeasuredWidth, blk.MeasuredHeight);
                bool hasActiveCue = isFocusedLine && (!line.HasWordTiming || ctx.ActiveWordIndex >= 0);
                LyricLayoutEngine.RecordBlock(ctx, line.Text, blk.Formatted, visRect, blk.FontSize, minRead, tr.SettleScale, isAct ? 100 : 25, isAct && hasActiveCue, false, safe);

                if (isAct && hasActiveCue)
                {
                    int wIdx = line.HasWordTiming ? Math.Max(0, ctx.ActiveWordIndex) : 0;
                    string actWord = line.HasWordTiming && ctx.ActiveWordIndex >= 0 && ctx.ActiveWordIndex < line.Words.Length
                        ? (line.Words[ctx.ActiveWordIndex].Text ?? "").Trim()
                        : (line.Text ?? "").Trim();

                    ctx.Diagnostics.HasVisualActiveHighlight = true;
                    ctx.Diagnostics.DrawOperationExecuted = true;
                    ctx.Diagnostics.ActiveVisualLineIndex = li;
                    ctx.Diagnostics.ActiveVisualWordInLineIndex = wIdx;
                    ctx.Diagnostics.ActiveVisualWordIndex = wIdx;
                    ctx.Diagnostics.ActiveVisualGlobalCueIndex = LyricCueBuilder.ComputeGlobalCueIndex(lines, li, wIdx);
                    ctx.Diagnostics.VisualFocusIndex = ctx.Diagnostics.ActiveVisualGlobalCueIndex;
                    ctx.Diagnostics.SemanticWordIndex = ctx.Diagnostics.ActiveVisualGlobalCueIndex;
                    ctx.Diagnostics.ActiveVisualWordText = actWord;
                    ctx.Diagnostics.CueStartTime = ctx.WordStart > 0 ? ctx.WordStart : line.At;
                    ctx.Diagnostics.CueEndTime = ctx.WordEnd > 0 ? ctx.WordEnd : line.End;
                    ctx.Diagnostics.HighlightProgress = line.HasWordTiming ? ctx.WordProgress : ctx.LineProgress;
                    ctx.Diagnostics.ActiveVisualScale = tr.SettleScale;
                    ctx.Diagnostics.ActiveVisualOpacity = fillAlpha;
                    ctx.Diagnostics.ActiveVisualColor = cHi;
                    ctx.Diagnostics.RenderedBounds = visRect;
                }

                curY += bh + gap;
            }

            // Lifecycle Typing state: show ONLY when the next lyric line is imminently approaching (0.35s..2.6s remaining),
            // disappearing right before arrival and suppressed during rapid lines (<0.35s) or long breaks (>2.6s).
            if (typo.MessengerTypingAnticipation && !ctx.ReducedMotion && !ctx.IsDesktopOverlay && isFocusedLine && activeLine + 1 < lines.Count)
            {
                double nextGap = ctx.TimeUntilNextLine;
                if (!double.IsInfinity(nextGap) && nextGap >= 0.35 && nextGap <= 2.6 && curY + 26 <= safe.Bounds.Bottom)
                {
                    double bx = layout == "Centered" ? colLeft + (colW - 56) * 0.5 : (layout == "Dialogue" && (activeLine % 2 == 0) ? colLeft + colW - 56 : colLeft);
                    var pillBrush = LyricTypographyEngine.GetFrozenBrush(Color.FromRgb(22, 26, 38), 0.72);
                    dc.DrawRoundedRectangle(pillBrush, LyricTypographyEngine.GetFrozenPen(cSec, 0.35, 1.0), new Rect(bx, curY, 56, 24), 12, 12);
                    for (int d = 0; d < 3; d++)
                    {
                        double phase = Math.Sin(time * 5.2 - d * 0.85);
                        double aDot = 0.35 + 0.55 * Math.Max(0, phase);
                        dc.DrawEllipse(LyricTypographyEngine.GetFrozenBrush(cSec, aDot), null,
                            new Point(bx + 16 + d * 12, curY + 12 - Math.Max(0, phase) * 2.2), 2.4, 2.4);
                    }
                }
            }
        }
    }
}
