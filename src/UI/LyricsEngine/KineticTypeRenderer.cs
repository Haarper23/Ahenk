using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;

namespace Ahenk.UI.LyricsEngine
{
    // Kinetic Type 2.0 (Phase 9.6.4): Spring overshoot choreography, depth-retreated past cues,
    // music-section dynamic punch, and strict safe-area containment for Turkish lyrics.
    internal sealed class KineticTypeRenderer : ILyricStyleRenderer
    {
        public LyricStyleId StyleId { get { return LyricStyleId.KineticType; } }
        public string DisplayName { get { return "Kinetic Type"; } }

        Color primary = Color.FromRgb(255, 200, 124);
        Color secondary = Color.FromRgb(176, 168, 214);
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
                double pulse = ctx.ReducedMotion ? 0.5 : (0.35 + 0.40 * Math.Abs(Math.Sin(ctx.EffectiveLyricTime * 1.5)));
                var ringPen = LyricTypographyEngine.GetFrozenPen(cHi, pulse, 2.0);
                Point cp = new Point(safe.Bounds.Left + safe.Bounds.Width * 0.5, safe.Bounds.Top + safe.Bounds.Height * 0.5);
                dc.DrawEllipse(null, ringPen, cp, 24 + 14 * ctx.Energy, 24 + 14 * ctx.Energy);
                return;
            }

            var lines = (ctx.Lines != null && ctx.Lines.Count > 0) ? ctx.Lines : cachedLines;
            if (lines == null || lines.Count == 0 || ctx.PlaybackPhase == LyricPlaybackPhase.Completed) return;

            var cues = LyricCueBuilder.BuildWordCues(lines);
            if (cues.Count == 0) return;

            double time = ctx.EffectiveLyricTime;
            int focus, actual;
            double releaseProg;
            LyricCueBuilder.ResolveVisualFocus(cues, time, out focus, out actual, out releaseProg);
            if (actual < 0 && time < cues[0].At && (cues[0].At - time) > 1.2) return;
            if (focus < 0) return;

            ctx.Diagnostics.VisualFocusIndex = focus;
            ctx.Diagnostics.SemanticWordIndex = actual;
            ctx.Diagnostics.ReleaseProgress = releaseProg;

            var fCue = cues[focus];
            bool isHot = (focus == actual);
            var tr = LyricMotionDirector.EvaluateWordTransition(ctx, fCue.At, fCue.End, fCue.HasExplicitEnd, focus, DirectorMotionProfile.Kinetic());
            double wordDur = (!double.IsInfinity(fCue.End) && fCue.End > fCue.At) ? (fCue.End - fCue.At) : 0.6;
            bool rapidWord = wordDur < 0.35;
            double focusBal = ctx.Choreography != null ? Math.Max(0.35, Math.Min(1.0, ctx.Choreography.FocusBalance)) : 1.0;

            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 1.05);
            double minRead = Math.Max(12.0, Math.Min(baseSize * 0.46, safe.Bounds.Height * 0.06));
            double sectionBoost = ctx.Direction != null ? Math.Max(0.90, Math.Min(1.16, 0.96 + (ctx.Direction.IntensityMultiplier - 1.0) * 0.55)) : 1.0;
            double audioKick = (!ctx.ReducedMotion && typo.AudioReactivity && isHot && !rapidWord) ? (1.0 + ctx.BeatStrength * 0.045) : 1.0;

            double activeEm = Math.Min(safe.Bounds.Height * 0.24, baseSize * 1.18 * sectionBoost);
            Color focalColor = isHot ? ColorScience.LerpOklab(cHi, ink, wordDur >= 1.2 ? 0.15 + 0.18 * ctx.WordProgress : 0.25) : ColorScience.LerpOklab(cSec, ink, 0.22);
            double focalOpacity = (isHot ? 0.98 : Math.Max(0.32, 1.0 - releaseProg * 0.75)) * (0.52 + 0.48 * focusBal);
            var fBrush = LyricTypographyEngine.GetFrozenBrush(focalColor, focalOpacity);

            var fBlk = LyricLayoutEngine.MeasureAndFitBlock((fCue.Text ?? "").Trim(), face, activeEm, minRead, fBrush,
                safe.MaxContentWidth * 0.92, safe.Bounds.Height * 0.42, TextAlignment.Center, dpi, safe, true);

            double centerX = (ctx.SceneAnchor.HasValue ? ctx.SceneAnchor.Value.X : safe.Bounds.Left + safe.Bounds.Width * 0.5)
                + (ctx.ReducedMotion ? 0 : tr.CameraDriftX * 0.65);
            double centerY = (ctx.SceneAnchor.HasValue ? ctx.SceneAnchor.Value.Y : safe.Bounds.Top + safe.Bounds.Height * 0.5)
                + (ctx.ReducedMotion ? 0 : tr.CameraDriftY * 0.65);
            centerX = LyricMotionMath.Clamp(centerX, safe.Bounds.Left + safe.Bounds.Width * 0.26, safe.Bounds.Right - safe.Bounds.Width * 0.26);
            centerY = LyricMotionMath.Clamp(centerY, safe.Bounds.Top + safe.Bounds.Height * 0.28, safe.Bounds.Bottom - safe.Bounds.Height * 0.28);

            Point fOrigin = LyricLayoutEngine.ClampOriginInsideSafeArea(
                new Point(centerX - fBlk.Formatted.MaxTextWidth * 0.5, centerY - fBlk.MeasuredHeight * 0.5),
                fBlk.Formatted, TextAlignment.Center, safe);
            var fRect = new Rect(fOrigin.X + (fBlk.Formatted.MaxTextWidth - fBlk.MeasuredWidth) * 0.5, fOrigin.Y, fBlk.MeasuredWidth, fBlk.MeasuredHeight);
            Point fCenter = new Point(fRect.Left + fRect.Width * 0.5, fRect.Top + fRect.Height * 0.5);

            if (isHot)
            {
                double gAlpha = 0.24 + 0.16 * ctx.AudioLevel * (ctx.Direction != null ? ctx.Direction.GlowBoost : 1.0);
                dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(cHi, gAlpha), null,
                    fCenter, fRect.Width * 0.65 + 28, fRect.Height * 0.90 + 18);
            }

            // Depth-retreated previous cue cleanly placed above without colliding with focal rect
            if (focus > 0)
            {
                var pCue = cues[focus - 1];
                var pBlk = LyricLayoutEngine.MeasureAndFitBlock((pCue.Text ?? "").Trim(), face, Math.Max(minRead, activeEm * 0.56), minRead,
                    LyricTypographyEngine.GetFrozenBrush(cSec, Math.Max(0.24, typo.SecondaryOpacity * 0.72)),
                    safe.MaxContentWidth * 0.78, safe.Bounds.Height * 0.22, TextAlignment.Center, dpi, safe, true);
                double py = fRect.Top - pBlk.MeasuredHeight - Math.Max(14, safe.Bounds.Height * 0.032);
                if (py >= safe.Bounds.Top)
                {
                    Point pOrigin = LyricLayoutEngine.ClampOriginInsideSafeArea(
                        new Point(centerX - pBlk.Formatted.MaxTextWidth * 0.5, py), pBlk.Formatted, TextAlignment.Center, safe);
                    var pRect = new Rect(pOrigin.X + (pBlk.Formatted.MaxTextWidth - pBlk.MeasuredWidth) * 0.5, pOrigin.Y, pBlk.MeasuredWidth, pBlk.MeasuredHeight);
                    if (!LyricCollisionResolver.Intersects(pRect, fRect, 8.0))
                    {
                        dc.DrawText(pBlk.Formatted, pOrigin);
                        LyricLayoutEngine.RecordBlock(ctx, pCue.Text, pBlk.Formatted, pRect, pBlk.FontSize, minRead, 1.0, 20, false, false, safe);
                    }
                }
            }

            // Upcoming cue anticipating gently below
            if (focus + 1 < cues.Count)
            {
                var nCue = cues[focus + 1];
                var nBlk = LyricLayoutEngine.MeasureAndFitBlock((nCue.Text ?? "").Trim(), face, Math.Max(minRead, activeEm * 0.58), minRead,
                    LyricTypographyEngine.GetFrozenBrush(cSec, Math.Max(0.32, typo.SecondaryOpacity * 0.85)),
                    safe.MaxContentWidth * 0.78, safe.Bounds.Height * 0.22, TextAlignment.Center, dpi, safe, true);
                double ny = fRect.Bottom + Math.Max(14, safe.Bounds.Height * 0.032);
                if (ny + nBlk.MeasuredHeight <= safe.Bounds.Bottom)
                {
                    Point nOrigin = LyricLayoutEngine.ClampOriginInsideSafeArea(
                        new Point(centerX - nBlk.Formatted.MaxTextWidth * 0.5, ny), nBlk.Formatted, TextAlignment.Center, safe);
                    var nRect = new Rect(nOrigin.X + (nBlk.Formatted.MaxTextWidth - nBlk.MeasuredWidth) * 0.5, nOrigin.Y, nBlk.MeasuredWidth, nBlk.MeasuredHeight);
                    if (!LyricCollisionResolver.Intersects(nRect, fRect, 8.0))
                    {
                        dc.DrawText(nBlk.Formatted, nOrigin);
                        LyricLayoutEngine.RecordBlock(ctx, nCue.Text, nBlk.Formatted, nRect, nBlk.FontSize, minRead, 1.0, 20, false, false, safe);
                    }
                }
            }

            double dampenedScale = rapidWord ? (1.0 + (tr.SettleScale - 1.0) * 0.35) : tr.SettleScale;
            double renderScale = Math.Max(0.95, Math.Min(1.14, dampenedScale * audioKick));
            if (Math.Abs(renderScale - 1.0) > 0.002 && !ctx.ReducedMotion
                && !double.IsNaN(fCenter.X) && !double.IsNaN(fCenter.Y))
            {
                var st = new ScaleTransform(renderScale, renderScale, fCenter.X, fCenter.Y);
                st.Freeze();
                dc.PushTransform(st);
                dc.DrawText(fBlk.Formatted, fOrigin);
                dc.Pop();
            }
            else
            {
                dc.DrawText(fBlk.Formatted, fOrigin);
            }

            LyricLayoutEngine.RecordBlock(ctx, fCue.Text, fBlk.Formatted, fRect, fBlk.FontSize, minRead, renderScale, 100, isHot, false, safe);

            if (isHot)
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
                ctx.Diagnostics.ActiveVisualScale = renderScale;
                ctx.Diagnostics.ActiveVisualOpacity = focalOpacity;
                ctx.Diagnostics.ActiveVisualColor = focalColor;
                ctx.Diagnostics.RenderedBounds = fRect;
            }
        }
    }
}
