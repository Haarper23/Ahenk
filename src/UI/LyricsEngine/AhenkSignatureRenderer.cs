using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;

namespace Ahenk.UI.LyricsEngine
{
    // Style 1 (Default Flagship): AHENK Signature
    // Editorial spotlight using unified Dynamic Lyric Layout Engine & MotionProfile curves:
    // collision-free vertical stack, crisp active cue highlight decoupled from release fade, subtle sustain progress trace.
    internal sealed class AhenkSignatureRenderer : ILyricStyleRenderer
    {
        static readonly MotionProfile Profile = MotionProfile.ForStyle(LyricStyleId.AhenkSignature);

        List<RenderCue> cues = new List<RenderCue>();
        Color primaryCol = Color.FromRgb(100, 230, 203);
        Color secondaryCol = Color.FromRgb(176, 133, 255);
        Color accentCol = Color.FromRgb(165, 240, 224);

        public LyricStyleId StyleId { get { return LyricStyleId.AhenkSignature; } }
        public string DisplayName { get { return "AHENK Signature"; } }

        public void SetLyrics(List<Line> lines, LyricTimingKind kind)
        {
            cues = LyricCueBuilder.BuildWordCues(lines);
        }

        public void SetPalette(Color primary, Color secondary, Color accent)
        {
            primaryCol = primary;
            secondaryCol = secondary;
            accentCol = accent;
        }

        public void InvalidateLayout() { }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (cues.Count == 0) return;

            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            double time = ctx.MediaTime;

            int visualIdx, actual;
            double releaseProg;
            LyricCueBuilder.ResolveVisualFocus(cues, time, out visualIdx, out actual, out releaseProg);
            int focusIdx = Math.Max(0, visualIdx);

            var cueInfo = LyricCueBuilder.ToCueInfo(cues[focusIdx], focusIdx, cues);
            double globalVis = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
            if (globalVis <= 0.015) return;

            Color highlight, secondary, ink;
            LyricCueBuilder.ResolveColors(ctx, out highlight, out secondary, out ink);

            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 1.04);
            double minReadable = Math.Max(13.0, baseSize * 0.48);
            var activeFace = LyricTypographyEngine.GetTypeface(typo);
            var regularFace = LyricTypographyEngine.GetTypeface(typo, FontWeights.Normal);
            TextAlignment align = LyricTypographyEngine.ParseAlignment(typo);
            double maxW = Math.Min(safeArea.MaxContentWidth * 0.94, Math.Max(140.0, width * (ctx.IsDesktopOverlay ? 0.88 : 0.78)));

            double spd = LyricMotionMath.Clamp(typo.MotionSpeed, 0.45, 2.0);
            double depth = typo.DepthIntensity;
            double camScale = ctx.ReducedMotion ? 0 : typo.CameraMovement * depth;
            double cameraYShift = 0;

            if (actual < 0 && time < cues[0].At)
            {
                double arr = LyricTimingPolicy.ComputeArrivalProgress(time, cues[0].At, double.NaN, ctx.ReducedMotion, typo.TransitionSoftness / spd);
                cameraYShift = (height * 0.05) * (1.0 - arr);
            }
            else if (focusIdx + 1 < cues.Count && time >= cues[focusIdx].At)
            {
                double arr = LyricTimingPolicy.FocusTravel(time, cues[focusIdx + 1].At, cues[focusIdx].At, ctx.ReducedMotion, typo.TransitionSoftness / spd);
                double stepH = Math.Min(height * 0.11, baseSize * 1.42 * typo.LineSpacing);
                cameraYShift = -stepH * arr * 0.80;
            }

            double bassBreath = (!typo.AudioReactivity || ctx.ReducedMotion) ? 0 : (ctx.Bass * 0.035 + ctx.BeatStrength * 0.018) * typo.MotionIntensity;
            double camDriftY = ctx.ReducedMotion ? 0 : Math.Sin(time * 0.42 * spd) * 2.8 * camScale;
            double camDriftX = ctx.ReducedMotion ? 0 : Math.Cos(time * 0.31 * spd) * 3.8 * camScale;

            int winStart = Math.Max(0, focusIdx - 2);
            int winEnd = Math.Min(cues.Count - 1, focusIdx + 2);
            double verticalGap = Math.Max(12.0, Math.Min(height * 0.06, baseSize * 0.58 * typo.LineSpacing));

            if (typo.GlowStrength > 0.05 && !ctx.ReducedMotion)
            {
                double glowX = align == TextAlignment.Left ? safeArea.Bounds.Left + maxW * 0.28 : (align == TextAlignment.Right ? safeArea.Bounds.Right - maxW * 0.28 : width * 0.5);
                double glowR = Math.Min(width, height) * (0.23 + bassBreath * 1.6);
                dc.DrawEllipse(
                    LyricTypographyEngine.GetRadialGlowBrush(highlight, 0.16 * globalVis * typo.GlowStrength),
                    null, new Point(glowX + camDriftX, height * 0.5 + camDriftY), glowR * 1.55, glowR * 0.85);
            }

            // Build & fit blocks through Dynamic Lyric Layout Engine so ZERO overlap or overflow can occur
            var blocks = new List<MeasuredLyricBlock>(5);
            var cueIndices = new List<int>(5);
            int activeBlockSlot = -1;

            double activeFontSize = Math.Max(minReadable, baseSize * (cues[focusIdx].IsLineLevel ? 1.0 : typo.ActiveWordScale));
            double anchorXBase = align == TextAlignment.Left ? safeArea.Bounds.Left : (align == TextAlignment.Right ? safeArea.Bounds.Right - maxW : (width - maxW) * 0.5);

            for (int i = winStart; i <= winEnd; i++)
            {
                var cue = cues[i];
                bool isCurrent = (i == actual) && LyricTimingPolicy.IsCueSemanticallyActive(time, cue.At, cue.End, cue.HasExplicitEnd);
                int rel = i - focusIdx;
                int absRel = Math.Abs(rel);

                double op;
                double reqSize;
                Color col;
                Typeface fce;
                string txt = isCurrent ? LyricTypographyEngine.ApplyLetterSpacing(cue.Text, typo.LetterSpacing) : cue.Text;

                if (i == focusIdx && isCurrent)
                {
                    op = globalVis;
                    reqSize = activeFontSize;
                    col = highlight;
                    fce = activeFace;
                }
                else
                {
                    double baseOp = typo.SecondaryOpacity * (absRel == 0 ? 0.65 : (absRel == 1 ? 0.92 : 0.42));
                    if (rel < 0) baseOp *= 0.72;
                    op = baseOp * (actual < 0 ? globalVis : Math.Max(0.25, globalVis));
                    if (op <= 0.02) continue;
                    reqSize = Math.Max(minReadable, baseSize * (rel >= 0 ? 0.80 : 0.74) * (absRel == 2 ? 0.88 : 1.0));
                    col = rel < 0 ? secondary : ink;
                    fce = regularFace;
                }

                var blk = LyricLayoutEngine.MeasureAndFitBlock(
                    txt, fce, reqSize, minReadable,
                    LyricTypographyEngine.GetFrozenBrush(col, op),
                    maxW, safeArea.Bounds.Height * (i == focusIdx ? 0.52 : 0.30),
                    align, dpi, safeArea, true);

                blk.Priority = i == focusIdx ? 1 : (absRel == 1 ? 2 : 3);
                blk.IsActive = isCurrent;
                blk.SourceIndex = i;
                blk.Scale = isCurrent ? (1.0 + bassBreath * 0.55) : 1.0;

                double drawW = blk.Formatted.MaxTextWidth;
                double bx = align == TextAlignment.Left
                    ? safeArea.Bounds.Left
                    : (align == TextAlignment.Right ? safeArea.Bounds.Right - drawW : (width - drawW) * 0.5);
                blk.RenderedBounds = new Rect(bx, height * 0.5 - blk.MeasuredHeight * 0.5, drawW, blk.MeasuredHeight);

                if (i == focusIdx) activeBlockSlot = blocks.Count;
                blocks.Add(blk);
                cueIndices.Add(i);
            }

            if (blocks.Count == 0) return;
            if (activeBlockSlot < 0) activeBlockSlot = 0;

            double centerY = LyricMotionMath.Clamp(height * 0.5 + cameraYShift + camDriftY,
                safeArea.Bounds.Top + blocks[activeBlockSlot].MeasuredHeight * 0.5,
                safeArea.Bounds.Bottom - blocks[activeBlockSlot].MeasuredHeight * 0.5);

            LyricCollisionResolver.ResolveVerticalStack(blocks, activeBlockSlot, centerY, safeArea, verticalGap);

            ctx.Diagnostics.VisualFocusIndex = focusIdx;
            ctx.Diagnostics.SemanticWordIndex = actual;
            ctx.Diagnostics.ReleaseProgress = releaseProg;

            // Render strictly non-overlapping stack
            for (int bi = 0; bi < blocks.Count; bi++)
            {
                var blk = blocks[bi];
                if (!blk.Visible) continue;
                var cue = cues[blk.SourceIndex];
                double yCenter = blk.RenderedBounds.Top + blk.RenderedBounds.Height * 0.5;
                double driftX = camDriftX * (blk.IsActive ? 1.0 : 0.45);
                double drawX = blk.RenderedBounds.X + driftX;

                // Keep horizontally inside safe bounds
                double visualRectOffset = align == TextAlignment.Left ? 0 : (align == TextAlignment.Right ? (blk.Formatted.MaxTextWidth - blk.MeasuredWidth) : (blk.Formatted.MaxTextWidth - blk.MeasuredWidth) * 0.5);
                if (drawX + visualRectOffset < safeArea.Bounds.Left)
                    drawX = safeArea.Bounds.Left - visualRectOffset;
                else if (drawX + visualRectOffset + blk.MeasuredWidth > safeArea.Bounds.Right)
                    drawX = safeArea.Bounds.Right - visualRectOffset - blk.MeasuredWidth;

                double pivX = drawX + visualRectOffset + blk.MeasuredWidth * 0.5;

                if (blk.IsActive)
                {
                    string balancedBody = string.IsNullOrEmpty(blk.BalancedText) ? blk.Text : blk.BalancedText;
                    if (typo.ShadowStrength > 0.05)
                    {
                        var shFt = LyricTypographyEngine.GetOrCreateFormattedText(
                            balancedBody, activeFace, blk.FontSize,
                            LyricTypographyEngine.GetFrozenBrush(Colors.Black, 0.52 * typo.ShadowStrength * globalVis),
                            blk.Formatted.MaxTextWidth, align, dpi);
                        PushCenteredOrScaled(dc, shFt, drawX + 1.5, blk.RenderedBounds.Top + 2.0, pivX, yCenter, blk.Scale);
                    }

                    if (typo.GlowStrength > 0.05)
                    {
                        var glFt = LyricTypographyEngine.GetOrCreateFormattedText(
                            balancedBody, activeFace, blk.FontSize,
                            LyricTypographyEngine.GetFrozenBrush(highlight, 0.22 * typo.GlowStrength * globalVis),
                            blk.Formatted.MaxTextWidth, align, dpi);
                        PushCenteredOrScaled(dc, glFt, drawX, blk.RenderedBounds.Top, pivX, yCenter, blk.Scale * 1.015);
                    }

                    PushCenteredOrScaled(dc, blk.Formatted, drawX, blk.RenderedBounds.Top, pivX, yCenter, blk.Scale);

                    if (!cue.IsLineLevel && !double.IsInfinity(cue.End) && cue.End > cue.At + 0.35 && typo.GlowStrength > 0.1)
                    {
                        double prog = LyricMotionMath.Clamp01((time - cue.At) / Math.Max(0.1, cue.End - cue.At));
                        double barW = Math.Min(blk.MeasuredWidth * 0.55, 180.0);
                        double bx = drawX + visualRectOffset + (align == TextAlignment.Left ? 0 : (align == TextAlignment.Right ? blk.MeasuredWidth - barW : (blk.MeasuredWidth - barW) * 0.5));
                        double by = Math.Min(safeArea.Bounds.Bottom - 4.0, blk.RenderedBounds.Bottom + 6.0);
                        dc.DrawRoundedRectangle(LyricTypographyEngine.GetFrozenBrush(highlight, 0.22 * globalVis), null, new Rect(bx, by, barW, 2.0), 1.0, 1.0);
                        dc.DrawRoundedRectangle(LyricTypographyEngine.GetFrozenBrush(highlight, 0.72 * globalVis), null, new Rect(bx, by, Math.Max(4.0, barW * prog), 2.0), 1.0, 1.0);
                    }
                }
                else
                {
                    dc.DrawText(blk.Formatted, new Point(drawX, blk.RenderedBounds.Top));
                }

                var visualBounds = LyricLayoutEngine.ComputeVisualRect(blk.Formatted, new Point(drawX, blk.RenderedBounds.Top), blk.Scale, new Point(pivX, yCenter), align);
                LyricLayoutEngine.RecordBlock(ctx, blk.Text, blk.Formatted, visualBounds, blk.FontSize, minReadable, blk.Scale, blk.Priority, blk.IsActive, false, safeArea);
                if (blk.IsActive)
                {
                    ctx.Diagnostics.HasVisualActiveHighlight = true;
                    ctx.Diagnostics.DrawOperationExecuted = true;
                    ctx.Diagnostics.ActiveVisualWordIndex = cue.WordIndexInLine;
                    ctx.Diagnostics.ActiveVisualWordInLineIndex = cue.WordIndexInLine;
                    ctx.Diagnostics.ActiveVisualGlobalCueIndex = blk.SourceIndex;
                    ctx.Diagnostics.ActiveVisualLineIndex = cue.LineIndex;
                    ctx.Diagnostics.ActiveVisualWordText = cue.Text ?? "";
                    ctx.Diagnostics.HighlightedGlyphStart = 0;
                    ctx.Diagnostics.HighlightedGlyphLength = blk.Text != null ? blk.Text.Length : 0;
                    ctx.Diagnostics.CueStartTime = cue.At;
                    ctx.Diagnostics.CueEndTime = cue.End;
                    ctx.Diagnostics.HighlightProgress = double.IsInfinity(cue.End) || cue.End <= cue.At ? 1.0 : LyricMotionMath.Clamp01((time - cue.At) / (cue.End - cue.At));
                    ctx.Diagnostics.ActiveVisualScale = blk.Scale;
                    ctx.Diagnostics.ActiveVisualOpacity = globalVis;
                    ctx.Diagnostics.ActiveVisualColor = highlight;
                    ctx.Diagnostics.RenderedBounds = visualBounds;
                }
            }

            ctx.OutLightCue = new LyricLightCue
            {
                Active = actual >= 0 && globalVis > 0.15,
                AnchorPerimeterT = 0.656,
                PulseStrength = actual >= 0 ? Math.Max(0.1, 0.45 * (1.0 - LyricMotionMath.Clamp01((time - cues[focusIdx].At) / 0.45))) : 0,
                BreathAmount = 0.22 * globalVis + (typo.AudioReactivity && !ctx.ReducedMotion ? ctx.Bass * 0.28 : 0),
                AccentColor = highlight
            };
        }

        static void PushCenteredOrScaled(DrawingContext dc, FormattedText ft, double drawX, double drawY, double pivotX, double pivotY, double scale)
        {
            if (Math.Abs(scale - 1.0) > 0.002)
            {
                var st = new ScaleTransform(scale, scale, pivotX, pivotY);
                st.Freeze();
                dc.PushTransform(st);
                dc.DrawText(ft, new Point(drawX, drawY));
                dc.Pop();
            }
            else
            {
                dc.DrawText(ft, new Point(drawX, drawY));
            }
        }
    }
}
