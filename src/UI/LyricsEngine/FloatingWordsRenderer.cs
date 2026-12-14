using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;

namespace Ahenk.UI.LyricsEngine
{
    // Style 4 (Flagship): Floating Words
    // Depth-plane perspective choreography using Dynamic Lyric Layout Engine:
    // enforces collision-free separation between approaching/receding satellites and long wrapped center cues.
    internal sealed class FloatingWordsRenderer : ILyricStyleRenderer
    {
        static readonly MotionProfile Profile = MotionProfile.ForStyle(LyricStyleId.FloatingWords);

        List<RenderCue> cues = new List<RenderCue>();
        Color primaryCol = Color.FromRgb(91, 228, 195);
        Color secondaryCol = Colors.MediumPurple;
        Color accentCol = Color.FromRgb(165, 240, 224);

        public LyricStyleId StyleId { get { return LyricStyleId.FloatingWords; } }
        public string DisplayName { get { return "Floating Words"; } }

        public void SetPalette(Color primary, Color secondary, Color accent)
        {
            primaryCol = primary;
            secondaryCol = secondary;
            accentCol = accent;
        }

        public void InvalidateLayout() { }

        public void SetLyrics(List<Line> lines, LyricTimingKind kind)
        {
            cues = LyricCueBuilder.BuildWordCues(lines);
        }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (cues.Count == 0) return;

            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            double time = ctx.MediaTime;
            int visualIdx, actual;
            double releaseProg;
            LyricCueBuilder.ResolveVisualFocus(cues, time, out visualIdx, out actual, out releaseProg);
            int center = Math.Max(0, visualIdx);
            ctx.Diagnostics.VisualFocusIndex = center;
            ctx.Diagnostics.SemanticWordIndex = actual;
            ctx.Diagnostics.ReleaseProgress = releaseProg;
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;

            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 1.06);
            double minReadable = Math.Max(13.0, baseSize * 0.46);
            var face = LyricTypographyEngine.GetTypeface(typo);

            Color highlight, secCol, ink;
            LyricCueBuilder.ResolveColors(ctx, out highlight, out secCol, out ink);

            int start = Math.Max(0, center - 3);
            int last = Math.Min(cues.Count - 1, center + 4);

            var placedRects = new List<Rect>(8);
            Rect activeRect = Rect.Empty;

            // Measure and draw active word FIRST into placedRects (still painted last so it renders on top!)
            MeasuredLyricBlock activeBlock = null;
            double activeCx = width * 0.5;
            double activeCy = height * 0.5;
            double activeScale = 1.0;
            double activeFadeOut = 0;

            bool activeSemHot = actual >= start && actual <= last
                && LyricTimingPolicy.IsCueSemanticallyActive(time, cues[actual].At, cues[actual].End, cues[actual].HasExplicitEnd);

            if (activeSemHot)
            {
                var activeCue = cues[actual];
                var cueInfo = LyricCueBuilder.ToCueInfo(activeCue, actual, cues);
                activeFadeOut = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
                if (activeFadeOut > 0.015)
                {
                    double audioLift = (typo.AudioReactivity && !ctx.ReducedMotion) ? ctx.AudioLevel * 0.038 * typo.MotionIntensity : 0;
                    activeScale = Math.Max(Profile.Envelope.ActiveScale * (typo.ActiveWordScale / 1.12), typo.ActiveWordScale) * (1.0 + audioLift);
                    double spd = LyricMotionMath.Clamp(typo.MotionSpeed, 0.45, 2.0);
                    double yDrift = ctx.ReducedMotion ? 0 : Math.Sin(time * 0.65 * spd) * 2.5 * typo.CameraMovement * typo.DepthIntensity;
                    activeCy = height * 0.5 + yDrift;

                    double maxW = Math.Min(safeArea.Bounds.Width * 0.94 / activeScale, Math.Max(140.0, width * (LyricTypographyEngine.GraphemeLength(activeCue.Text) > 20 ? 0.78 : 0.60)));
                    double reqSize = ComputeCueFontSize(activeCue.Text, baseSize, minReadable);
                    activeBlock = LyricLayoutEngine.MeasureAndFitBlock(
                        activeCue.Text, face, reqSize, minReadable,
                        LyricTypographyEngine.GetFrozenBrush(highlight, activeFadeOut),
                        maxW, (safeArea.Bounds.Height * 0.48) / activeScale, TextAlignment.Center, dpi, safeArea, true);

                    activeRect = LyricLayoutEngine.ComputeCenteredVisualRect(activeBlock.Formatted, activeCx, activeCy, activeScale);
                    placedRects.Add(activeRect);
                }
            }

            // Draw back-to-front neighbors strictly outside activeRect & neighbor rects
            for (int i = last; i >= start; i--)
            {
                if (i == actual) continue;
                DrawNeighbor(dc, cues[i], i, i - center, width, height, safeArea, time, baseSize, minReadable, dpi, face, ink, secCol, ctx, typo, placedRects);
            }

            if (activeBlock != null && activeFadeOut > 0.015)
            {
                if (!ctx.ReducedMotion && typo.GlowStrength > 0.05)
                {
                    double haloR = Math.Min(width, height) * (0.18 + (typo.AudioReactivity ? ctx.AudioLevel * 0.06 : 0));
                    dc.DrawEllipse(
                        LyricTypographyEngine.GetRadialGlowBrush(highlight, 0.22 * activeFadeOut * typo.GlowStrength),
                        null, new Point(activeCx, activeCy), haloR * 1.6, haloR * 0.95);
                }

                var mat = new Matrix(activeScale, 0, 0, activeScale, activeCx, activeCy);
                var xf = new MatrixTransform(mat);
                xf.Freeze();
                dc.PushTransform(xf);
                dc.DrawText(activeBlock.Formatted, new Point(-activeBlock.Formatted.MaxTextWidth * 0.5, -activeBlock.Formatted.Height * 0.5));
                dc.Pop();

                LyricLayoutEngine.RecordBlock(ctx, activeBlock.Text, activeBlock.Formatted, activeRect, activeBlock.FontSize, minReadable, activeScale, 1, true, false, safeArea);
                var ac = cues[actual];
                ctx.Diagnostics.HasVisualActiveHighlight = true;
                ctx.Diagnostics.DrawOperationExecuted = true;
                ctx.Diagnostics.ActiveVisualWordIndex = ac.WordIndexInLine;
                ctx.Diagnostics.ActiveVisualWordInLineIndex = ac.WordIndexInLine;
                ctx.Diagnostics.ActiveVisualGlobalCueIndex = actual;
                ctx.Diagnostics.ActiveVisualLineIndex = ac.LineIndex;
                ctx.Diagnostics.ActiveVisualWordText = ac.Text ?? "";
                ctx.Diagnostics.HighlightedGlyphStart = 0;
                ctx.Diagnostics.HighlightedGlyphLength = ac.Text != null ? ac.Text.Length : 0;
                ctx.Diagnostics.CueStartTime = ac.At;
                ctx.Diagnostics.CueEndTime = ac.End;
                ctx.Diagnostics.HighlightProgress = double.IsInfinity(ac.End) || ac.End <= ac.At ? 1.0 : LyricMotionMath.Clamp01((time - ac.At) / (ac.End - ac.At));
                ctx.Diagnostics.ActiveVisualScale = activeScale;
                ctx.Diagnostics.ActiveVisualOpacity = activeFadeOut;
                ctx.Diagnostics.ActiveVisualColor = highlight;
                ctx.Diagnostics.RenderedBounds = activeRect;

                ctx.OutLightCue = new LyricLightCue
                {
                    Active = true,
                    AnchorPerimeterT = 0.656,
                    PulseStrength = Math.Max(0.05, 0.35 * (1.0 - LyricMotionMath.Clamp01((time - cues[actual].At) / 0.40))),
                    BreathAmount = 0.30 * activeFadeOut,
                    AccentColor = highlight
                };
            }
        }

        static void DrawNeighbor(
            DrawingContext dc,
            RenderCue cue,
            int laneSeed,
            int rel,
            double width,
            double height,
            LyricSafeArea safeArea,
            double time,
            double baseSize,
            double minReadable,
            double dpi,
            Typeface face,
            Color ink,
            Color secCol,
            LyricFrameContext ctx,
            LyricTypographyOptions typo,
            List<Rect> placedRects)
        {
            double dt = cue.At - time;
            if (dt < -2.2 || dt > 3.6) return;

            int laneSign = (laneSeed % 2 == 0) ? 1 : -1;
            int absRel = Math.Abs(rel);
            double laneAngle = (laneSeed % 5 - 2) * 0.32;
            double depthScale = LyricMotionMath.Clamp(typo.DepthIntensity, 0.25, 1.5);
            double camScale = ctx.ReducedMotion ? 0 : typo.CameraMovement * depthScale;

            double scale;
            double opacity;
            double xOffset;
            double yOffset;
            Color col = dt >= 0 ? ink : secCol;

            if (dt >= 0)
            {
                double tNorm = LyricMotionMath.Clamp01(dt / 3.4);
                double eased = LyricMotionMath.SmootherStep(1.0 - tNorm);
                scale = 0.48 + 0.34 * eased;
                opacity = (0.12 + 0.46 * eased) * (typo.SecondaryOpacity / 0.45);
                xOffset = (laneSign * width * (0.06 + 0.14 * tNorm) + Math.Sin(laneAngle) * width * 0.05 * tNorm) * camScale;
                yOffset = height * (0.17 + 0.17 * tNorm + Math.Max(0, absRel - 1) * 0.045);
            }
            else
            {
                double age = -dt;
                double tNorm = LyricMotionMath.Clamp01(age / 2.2);
                double eased = LyricMotionMath.SmoothStep(tNorm);
                scale = Math.Max(0.46, 0.78 - 0.32 * eased);
                opacity = 0.44 * (1.0 - eased) * (typo.SecondaryOpacity / 0.45);
                xOffset = (-laneSign * width * (0.06 + 0.13 * eased)) * camScale;
                yOffset = -height * (0.17 + 0.17 * eased + Math.Max(0, absRel - 1) * 0.045);
            }

            if (opacity <= 0.02) return;
            opacity = LyricMotionMath.Clamp01(opacity);

            double maxW = Math.Min(safeArea.Bounds.Width * 0.80, Math.Max(140.0, width * 0.56));
            double reqSize = ComputeCueFontSize(cue.Text, baseSize, minReadable);
            var blk = LyricLayoutEngine.MeasureAndFitBlock(
                cue.Text, face, reqSize, minReadable,
                LyricTypographyEngine.GetFrozenBrush(col, opacity),
                maxW, safeArea.Bounds.Height * 0.28, TextAlignment.Center, dpi, safeArea, true);

            double wVis = blk.MeasuredWidth * scale;
            double hVis = blk.MeasuredHeight * scale;
            double px = LyricMotionMath.Clamp(width * 0.5 + xOffset, safeArea.Bounds.Left + wVis * 0.5, safeArea.Bounds.Right - wVis * 0.5);
            double py = LyricMotionMath.Clamp(height * 0.5 + yOffset, safeArea.Bounds.Top + hVis * 0.5, safeArea.Bounds.Bottom - hVis * 0.5);

            var bounds = new Rect(px - wVis * 0.5, py - hVis * 0.5, wVis, hVis);

            // Resolve vertical escape away from active cue / other neighbors so depth planes NEVER collide
            int pushStep = 0;
            while (pushStep++ < 4)
            {
                bool hit = false;
                for (int p = 0; p < placedRects.Count; p++)
                {
                    if (LyricCollisionResolver.Intersects(bounds, placedRects[p], 8.0))
                    {
                        hit = true;
                        break;
                    }
                }
                if (!hit) break;
                double shiftDir = dt >= 0 ? 1.0 : -1.0;
                py += shiftDir * (hVis * 0.72 + 12.0);
                bounds = new Rect(px - wVis * 0.5, py - hVis * 0.5, wVis, hVis);
            }

            if (bounds.Top < safeArea.Bounds.Top || bounds.Bottom > safeArea.Bounds.Bottom)
                return;

            for (int p = 0; p < placedRects.Count; p++)
            {
                if (LyricCollisionResolver.Intersects(bounds, placedRects[p], 6.0))
                    return;
            }
            placedRects.Add(bounds);

            var mat = new Matrix(scale, 0, 0, scale, px, py);
            var xf = new MatrixTransform(mat);
            xf.Freeze();
            dc.PushTransform(xf);
            dc.DrawText(blk.Formatted, new Point(-blk.Formatted.MaxTextWidth * 0.5, -blk.Formatted.Height * 0.5));
            dc.Pop();

            LyricLayoutEngine.RecordBlock(ctx, blk.Text, blk.Formatted, bounds, blk.FontSize, minReadable, scale, absRel == 1 ? 2 : 3, false, false, safeArea);
        }

        static double ComputeCueFontSize(string text, double baseSize, double minReadable)
        {
            int len = LyricTypographyEngine.GraphemeLength(text);
            double cf = len <= 14 ? 1.0 : Math.Max(0.54, 1.0 - (len - 14) * 0.011);
            return Math.Max(minReadable, baseSize * cf);
        }
    }
}
