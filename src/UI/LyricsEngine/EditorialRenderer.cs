using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;

namespace Ahenk.UI.LyricsEngine
{
    // Editorial 2.0 (Phase 9.6.5): Publication-grade serif/clean reading column,
    // folio masthead, hairline progress rule, and whispered motion choreography.
    internal sealed class EditorialRenderer : ILyricStyleRenderer
    {
        public LyricStyleId StyleId { get { return LyricStyleId.Editorial; } }
        public string DisplayName { get { return "Editorial"; } }

        Color primary = Color.FromRgb(242, 210, 146);
        Color secondary = Color.FromRgb(176, 172, 186);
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
            var face = LyricTypographyEngine.GetTypeface(new LyricTypographyOptions
            {
                FontFamily = string.IsNullOrWhiteSpace(typo.FontFamily) ? "Georgia" : typo.FontFamily,
                FontWeight = typo.FontWeight
            });
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;

            Color cHi, cSec, ink;
            LyricCueBuilder.ResolveColors(ctx, out cHi, out cSec, out ink);

            double columnW = Math.Min(safe.MaxContentWidth, safe.IsPortrait ? safe.Bounds.Width * 0.90 : safe.Bounds.Width * 0.78);
            double columnLeft = safe.Bounds.Left + (safe.Bounds.Width - columnW) * 0.5;

            // Clean top folio rule & minimal masthead (skipped on tiny desktop overlay pills)
            if (!ctx.IsDesktopOverlay && safe.Bounds.Height >= 220)
            {
                var trCulture = CultureInfo.GetCultureInfo("tr-TR");
                string folio = string.IsNullOrWhiteSpace(ctx.TrackTitle)
                    ? "AHENK  /  EDİTORYAL"
                    : string.IsNullOrWhiteSpace(ctx.TrackArtist)
                        ? ctx.TrackTitle.ToUpper(trCulture)
                        : string.Format("{0}  —  {1}", ctx.TrackArtist.ToUpper(trCulture), ctx.TrackTitle.ToUpper(trCulture));
                if (ctx.Direction != null && ctx.Typography != null && ctx.Typography.ShowStageMetadata)
                    folio = folio + "   ·   " + ctx.Direction.LabelTr.ToUpper(trCulture);

                var metaBlk = LyricLayoutEngine.MeasureAndFitBlock(folio, face, 10.5, 9.5,
                    LyricTypographyEngine.GetFrozenBrush(cSec, 0.72), columnW, 20, TextAlignment.Left, dpi, safe, true);
                double headY = safe.Bounds.Top + 4;
                dc.DrawText(metaBlk.Formatted, new Point(columnLeft, headY));
                dc.DrawRectangle(LyricTypographyEngine.GetFrozenBrush(cSec, 0.22), null,
                    new Rect(columnLeft, headY + 19, columnW, 1.0));
                LyricLayoutEngine.RecordBlock(ctx, folio, metaBlk.Formatted, new Rect(columnLeft, headY, metaBlk.MeasuredWidth, metaBlk.MeasuredHeight), metaBlk.FontSize, 9.5, 1.0, 5, false, true, safe);
            }

            if (ctx.IsInstrumental || ctx.PlaybackPhase == LyricPlaybackPhase.InstrumentalBreak)
            {
                var instBlk = LyricLayoutEngine.MeasureAndFitBlock("Enstrümantal Ara", face, Math.Max(16, height * 0.036), 11.5,
                    LyricTypographyEngine.GetFrozenBrush(cSec, 0.65), columnW, safe.Bounds.Height * 0.25, TextAlignment.Center, dpi, safe, true);
                Point ip = LyricLayoutEngine.ClampOriginInsideSafeArea(
                    new Point(columnLeft + (columnW - instBlk.Formatted.MaxTextWidth) * 0.5, safe.Bounds.Top + (safe.Bounds.Height - instBlk.MeasuredHeight) * 0.5),
                    instBlk.Formatted, TextAlignment.Center, safe);
                dc.DrawText(instBlk.Formatted, ip);
                LyricLayoutEngine.RecordBlock(ctx, "Enstrümantal Ara", instBlk.Formatted, new Rect(ip.X + (instBlk.Formatted.MaxTextWidth - instBlk.MeasuredWidth) * 0.5, ip.Y, instBlk.MeasuredWidth, instBlk.MeasuredHeight), instBlk.FontSize, 11.5, 1.0, 10, false, true, safe);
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
            double focusBal = ctx.Choreography != null ? Math.Max(0.35, Math.Min(1.0, ctx.Choreography.FocusBalance)) : 1.0;
            var line = lines[activeLine];
            string activeText = (line.Text ?? "").Trim();
            if (string.IsNullOrEmpty(activeText)) return;

            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 0.94);
            double minRead = Math.Max(12.0, Math.Min(baseSize * 0.45, safe.Bounds.Height * 0.055));
            var tr = LyricMotionDirector.EvaluateLineTransition(ctx, line.At, line.End, 0, DirectorMotionProfile.Editorial());

            bool wordFocus = isFocusedLine && line.HasWordTiming && ctx.ActiveWordIndex >= 0 && ctx.ActiveWordIndex < line.Words.Length;
            double actOpacity = (isFocusedLine ? 0.98 : Math.Max(0.35, 1.0 - ctx.ReleaseProgress * 0.72)) * (0.52 + 0.48 * focusBal);
            var actBrush = LyricTypographyEngine.GetFrozenBrush(ink, actOpacity * tr.EnterProgress);

            var actBlk = LyricLayoutEngine.MeasureAndFitBlock(activeText, face, baseSize, minRead, actBrush,
                columnW, safe.Bounds.Height * 0.40, TextAlignment.Left, dpi, safe, !wordFocus);

            if (wordFocus)
            {
                int ws, wl;
                if (LyricCueBuilder.AccentWord(actBlk, line, ctx.ActiveWordIndex, cHi, 1.0, out ws, out wl))
                {
                    ctx.Diagnostics.HighlightedGlyphStart = ws;
                    ctx.Diagnostics.HighlightedGlyphLength = wl;
                }
            }

            double leadingPad = safe.IsPortrait ? 22.0 : 18.0;
            double centerY = safe.Bounds.Top + safe.Bounds.Height * 0.50 + (ctx.ReducedMotion ? 0 : tr.StaggerOffsetY * 0.72);
            Point actOrigin = LyricLayoutEngine.ClampOriginInsideSafeArea(new Point(columnLeft, centerY - actBlk.MeasuredHeight * 0.5), actBlk.Formatted, TextAlignment.Left, safe);
            var actRect = new Rect(actOrigin.X, actOrigin.Y, actBlk.MeasuredWidth, actBlk.MeasuredHeight);

            if (activeLine > 0 && !lines[activeLine - 1].IsSilenceMarker && !string.IsNullOrWhiteSpace(lines[activeLine - 1].Text))
            {
                string prevTxt = lines[activeLine - 1].Text.Trim();
                var prevBlk = LyricLayoutEngine.MeasureAndFitBlock(prevTxt, face, Math.Max(minRead, baseSize * 0.66), minRead,
                    LyricTypographyEngine.GetFrozenBrush(cSec, Math.Max(0.24, typo.SecondaryOpacity * 0.66 * focusBal)),
                    columnW, safe.Bounds.Height * 0.22, TextAlignment.Left, dpi, safe, true);
                double pTop = actRect.Top - prevBlk.MeasuredHeight - leadingPad;
                if (pTop >= safe.Bounds.Top + 28)
                {
                    Point pOrigin = LyricLayoutEngine.ClampOriginInsideSafeArea(new Point(columnLeft, pTop), prevBlk.Formatted, TextAlignment.Left, safe);
                    dc.DrawText(prevBlk.Formatted, pOrigin);
                    LyricLayoutEngine.RecordBlock(ctx, prevTxt, prevBlk.Formatted, new Rect(pOrigin.X, pOrigin.Y, prevBlk.MeasuredWidth, prevBlk.MeasuredHeight), prevBlk.FontSize, minRead, 1.0, 20, false, false, safe);
                }
            }

            dc.DrawText(actBlk.Formatted, actOrigin);

            // Delicate hairline progress rule underneath active editorial stanza
            double ruleY = actRect.Bottom + 10.0;
            dc.DrawRectangle(LyricTypographyEngine.GetFrozenBrush(cSec, 0.22), null, new Rect(columnLeft, ruleY, columnW, 1.0));
            double ruleFillW = Math.Max(8, columnW * LyricMotionDirector.Clamp01(isFocusedLine ? ctx.LineProgress : 1.0));
            dc.DrawRectangle(LyricTypographyEngine.GetFrozenBrush(cHi, 0.88), null, new Rect(columnLeft, ruleY, ruleFillW, 1.6));

            if (activeLine + 1 < lines.Count && !lines[activeLine + 1].IsSilenceMarker && !string.IsNullOrWhiteSpace(lines[activeLine + 1].Text))
            {
                string nextTxt = lines[activeLine + 1].Text.Trim();
                var nextBlk = LyricLayoutEngine.MeasureAndFitBlock(nextTxt, face, Math.Max(minRead, baseSize * 0.72), minRead,
                    LyricTypographyEngine.GetFrozenBrush(cSec, Math.Max(0.36, typo.SecondaryOpacity * 0.86)),
                    columnW, safe.Bounds.Height * 0.22, TextAlignment.Left, dpi, safe, true);
                double nTop = ruleY + 14.0;
                if (nTop + nextBlk.MeasuredHeight <= safe.Bounds.Bottom)
                {
                    Point nOrigin = LyricLayoutEngine.ClampOriginInsideSafeArea(new Point(columnLeft, nTop), nextBlk.Formatted, TextAlignment.Left, safe);
                    dc.DrawText(nextBlk.Formatted, nOrigin);
                    LyricLayoutEngine.RecordBlock(ctx, nextTxt, nextBlk.Formatted, new Rect(nOrigin.X, nOrigin.Y, nextBlk.MeasuredWidth, nextBlk.MeasuredHeight), nextBlk.FontSize, minRead, 1.0, 15, false, false, safe);
                }
            }

            bool hasActiveCue = isFocusedLine && (!line.HasWordTiming || ctx.ActiveWordIndex >= 0);
            LyricLayoutEngine.RecordBlock(ctx, activeText, actBlk.Formatted, actRect, actBlk.FontSize, minRead, 1.0, 100, hasActiveCue, false, safe);

            if (hasActiveCue)
            {
                int wIdx = line.HasWordTiming ? Math.Max(0, ctx.ActiveWordIndex) : 0;
                string actWord = wordFocus ? (line.Words[ctx.ActiveWordIndex].Text ?? "").Trim() : activeText;
                ctx.Diagnostics.HasVisualActiveHighlight = true;
                ctx.Diagnostics.DrawOperationExecuted = true;
                ctx.Diagnostics.ActiveVisualLineIndex = activeLine;
                ctx.Diagnostics.ActiveVisualWordInLineIndex = wIdx;
                ctx.Diagnostics.ActiveVisualWordIndex = wIdx;
                ctx.Diagnostics.ActiveVisualGlobalCueIndex = LyricCueBuilder.ComputeGlobalCueIndex(lines, activeLine, wIdx);
                ctx.Diagnostics.VisualFocusIndex = ctx.Diagnostics.ActiveVisualGlobalCueIndex;
                ctx.Diagnostics.SemanticWordIndex = ctx.Diagnostics.ActiveVisualGlobalCueIndex;
                ctx.Diagnostics.ActiveVisualWordText = actWord;
                ctx.Diagnostics.CueStartTime = ctx.WordStart > 0 ? ctx.WordStart : line.At;
                ctx.Diagnostics.CueEndTime = ctx.WordEnd > 0 ? ctx.WordEnd : line.End;
                ctx.Diagnostics.HighlightProgress = line.HasWordTiming ? ctx.WordProgress : ctx.LineProgress;
                ctx.Diagnostics.ActiveVisualScale = 1.0;
                ctx.Diagnostics.ActiveVisualOpacity = actOpacity;
                ctx.Diagnostics.ActiveVisualColor = cHi;
                ctx.Diagnostics.RenderedBounds = actRect;
            }
        }
    }
}
