using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lighting;

namespace Ahenk.UI.LyricsEngine
{
    // Style 2 (Flagship Masterpiece): Constellation Pro / AHENK Golden Constellation
    // Disciplined 6-layer celestial architecture:
    //  1. Deep Space dark canvas (#050507 + whisper of album aura)
    //  2. Deterministic multi-depth Distant Stars (density & brightness controllable, DPI crisp, zero per-frame RNG)
    //  3. Graceful Bezier Constellation Connections (progressive arrival trace + past/future density differentiation)
    //  4. Luminous Word Nodes (node glow & energy transfer without obscuring glyphs)
    //  5. High-legibility Typography strictly obeying [At, End) half-open semantic state + dynamic layout fit
    //  6. Ambient Rim cue + toggleable smooth CameraTracking anchored cleanly inside LyricSafeArea
    internal sealed class ConstellationRenderer : ILyricStyleRenderer
    {
        // Deterministic multi-depth star field: {xNorm, yNorm, baseRadius, phaseOffset, depthWeight}
        static readonly double[,] StarField = new double[,]
        {
            {0.06, 0.14, 1.3, 0.9, 1.0}, {0.15, 0.27, 1.0, 1.4, 0.7}, {0.23, 0.11, 1.4, 2.1, 1.0},
            {0.31, 0.79, 1.2, 0.5, 0.8}, {0.40, 0.19, 0.9, 1.7, 0.6}, {0.50, 0.85, 1.4, 2.8, 1.0},
            {0.61, 0.13, 1.1, 1.1, 0.75}, {0.70, 0.77, 1.5, 0.3, 1.0}, {0.80, 0.23, 1.0, 2.4, 0.7},
            {0.89, 0.69, 1.3, 1.9, 0.9}, {0.12, 0.67, 1.1, 2.9, 0.8}, {0.28, 0.41, 0.8, 0.8, 0.5},
            {0.46, 0.29, 1.2, 1.5, 0.85}, {0.65, 0.38, 0.9, 2.6, 0.65}, {0.76, 0.87, 1.4, 1.2, 0.95},
            {0.93, 0.33, 1.1, 0.7, 0.75}, {0.04, 0.48, 1.0, 1.8, 0.6}, {0.55, 0.10, 1.2, 2.2, 0.85},
            {0.19, 0.84, 0.9, 0.4, 0.55}, {0.36, 0.64, 1.1, 2.0, 0.75}, {0.58, 0.72, 1.0, 1.3, 0.7},
            {0.84, 0.82, 1.2, 2.5, 0.85}, {0.95, 0.16, 1.0, 0.6, 0.65}, {0.44, 0.88, 0.85, 1.6, 0.5},
            {0.73, 0.18, 1.15, 2.9, 0.8}, {0.11, 0.34, 0.95, 0.2, 0.6}, {0.87, 0.49, 1.25, 1.1, 0.9},
            {0.26, 0.21, 0.85, 2.7, 0.55}, {0.64, 0.63, 1.1, 0.9, 0.75}, {0.52, 0.24, 0.95, 2.3, 0.6}
        };

        static readonly MotionProfile Profile = MotionProfile.ForStyle(LyricStyleId.Constellation);

        List<RenderCue> cues = new List<RenderCue>();
        readonly double[] cachedWidths = new double[16];
        readonly double[] cachedHeights = new double[16];
        readonly double[] cachedFontSizes = new double[16];
        readonly string[] cachedBalancedTexts = new string[16];
        readonly Point[] cachedStarPts = new Point[16];

        Color primaryCol = Color.FromRgb(91, 228, 195);
        Color secondaryCol = Colors.MediumPurple;
        Color accentCol = Color.FromRgb(165, 240, 224);

        public LyricStyleId StyleId { get { return LyricStyleId.Constellation; } }
        public string DisplayName { get { return "Constellation Pro"; } }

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

        void ResolveThemePalette(LyricFrameContext ctx, out Color hotColor, out Color threadLit, out Color threadDim, out Color textNormal, out Color starTint, out Color deepWash)
        {
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            string theme = typo.ConstellationTheme ?? "AlbumConstellation";
            if (!typo.UseAlbumColors && string.Equals(theme, "AlbumConstellation", StringComparison.OrdinalIgnoreCase))
            {
                hotColor = ColorScience.LiftMinimumLuma(typo.HighlightColor, 0.72);
                threadLit = ColorScience.LerpOklab(hotColor, Color.FromRgb(255, 225, 170), 0.22);
                threadDim = Color.FromRgb(145, 140, 162);
                textNormal = ColorScience.LiftMinimumLuma(typo.SecondaryColor, 0.62);
                starTint = ColorScience.LerpOklab(hotColor, Colors.White, 0.45);
                deepWash = hotColor;
                return;
            }
            if (string.Equals(theme, "GoldenNight", StringComparison.OrdinalIgnoreCase))
            {
                hotColor = Color.FromRgb(246, 203, 118);      // Luminous warm gold
                threadLit = Color.FromRgb(226, 170, 78);      // Molten amber thread
                threadDim = Color.FromRgb(138, 112, 82);      // Antique dim filament
                textNormal = Color.FromRgb(228, 216, 194);    // Warm ivory cream
                starTint = Color.FromRgb(244, 214, 158);
                deepWash = Color.FromRgb(176, 86, 46);        // Crimson-amber abyssal hint
                return;
            }
            if (string.Equals(theme, "MonochromeStars", StringComparison.OrdinalIgnoreCase))
            {
                hotColor = Colors.White;
                threadLit = Color.FromRgb(235, 238, 246);
                threadDim = Color.FromRgb(136, 140, 156);
                textNormal = Color.FromRgb(212, 216, 226);
                starTint = Colors.WhiteSmoke;
                deepWash = Color.FromRgb(180, 186, 204);
                return;
            }

            // AlbumConstellation
            Color h, s, ink;
            LyricCueBuilder.ResolveColors(ctx, out h, out s, out ink);
            hotColor = h;
            threadLit = ColorScience.LiftMinimumLuma(primaryCol, 0.72);
            threadDim = Color.FromRgb(172, 168, 192);
            textNormal = ink;
            starTint = ColorScience.LerpOklab(h, Colors.White, 0.35);
            deepWash = primaryCol;
        }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);

            Color hotColor, threadLit, threadDim, textNormal, starTint, deepWash;
            ResolveThemePalette(ctx, out hotColor, out threadLit, out threadDim, out textNormal, out starTint, out deepWash);

            bool isGolden = string.Equals(typo.ConstellationTheme, "GoldenNight", StringComparison.OrdinalIgnoreCase);

            // LAYER 1 — Deep Space
            if (!ctx.IsDesktopOverlay)
            {
                // Golden stages already use the dark host backdrop. Dim only an active atmosphere.
                if (isGolden && ctx.HasStageAtmosphere)
                    dc.DrawRectangle(LyricTypographyEngine.GetFrozenBrush(Color.FromRgb(5, 5, 7), 0.78), null, new Rect(0, 0, width, height));

                double washOp = (isGolden ? 0.09 : 0.055) * (0.35 + 0.65 * typo.BackgroundDimming);
                if (washOp > 0.01)
                {
                    dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(deepWash, washOp),
                        null, new Point(width * .50, height * .58), width * .22, height * .16);
                }
            }

            // LAYER 2 — Distant Stars
            DrawBackgroundStars(dc, width, height, ctx, typo, starTint);
            if (ctx.IsInstrumental && typo.ShowInstrumentalCountdown && !ctx.IsDesktopOverlay)
            {
                double pulse = ctx.ReducedMotion ? 0.55 : (0.45 + 0.35 * Math.Sin(ctx.MediaTime * 1.4));
                var hintFt = LyricTypographyEngine.GetOrCreateFormattedText("✦  Enstrümantal  ✦", LyricTypographyEngine.GetTypeface(typo),
                    Math.Max(14, height * 0.028), LyricTypographyEngine.GetFrozenBrush(threadLit, pulse),
                    safeArea.Bounds.Width * 0.6, TextAlignment.Center, ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0);
                dc.DrawText(hintFt, new Point(width * 0.5 - hintFt.MaxTextWidth * 0.5, height * 0.54 - hintFt.Height * 0.5));
            }
            if (cues.Count == 0) return;

            double time = ctx.MediaTime;
            int visualIdx, actual;
            double releaseProg;
            LyricCueBuilder.ResolveVisualFocus(cues, time, out visualIdx, out actual, out releaseProg);
            int focusIdx = Math.Max(0, visualIdx);
            ctx.Diagnostics.VisualFocusIndex = focusIdx;
            ctx.Diagnostics.SemanticWordIndex = actual;
            ctx.Diagnostics.ReleaseProgress = releaseProg;

            var cueInfo = LyricCueBuilder.ToCueInfo(cues[focusIdx], focusIdx, cues);
            double cueVisibility = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
            if (cueVisibility <= 0.015) return;

            // Keep configurable neighbor span while clamping cleanly inside 16-slot cache
            int defaultSpan = safeArea.IsUltrawide ? 5 : 4;
            int spanCount = string.Equals(typo.ConstellationDensity, "Minimal", StringComparison.OrdinalIgnoreCase) ? 3
                : string.Equals(typo.ConstellationDensity, "Cinematic", StringComparison.OrdinalIgnoreCase) ? 6
                : defaultSpan;
            int start = Math.Max(0, focusIdx - spanCount);
            int last = Math.Min(cues.Count - 1, focusIdx + spanCount);
            if (last - start >= 16) last = start + 15;

            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 0.94);
            var face = LyricTypographyEngine.GetTypeface(typo);
            double minReadable = Math.Max(14.0, baseSize * 0.48);

            // Long Turkish word safety zoom so center & neighboring stars never collide or clip
            int focusLen = LyricTypographyEngine.GraphemeLength(cues[focusIdx].Text);
            double longWordZoom = focusLen <= 14 ? 1.0 : Math.Max(0.72, 1.0 - (focusLen - 14) * 0.010);

            double gap = LyricMotionMath.Clamp(width * 0.068 * typo.WordSpacing * longWordZoom, 28, 120);
            double lineGapBonus = Math.Max(14, gap * 0.32);
            double maxCueW = Math.Min(safeArea.Bounds.Width * 0.88, Math.Max(120.0, width * (focusLen > 20 ? 0.72 : 0.52)));

            // Pre-measure every visible cue cleanly via LyricLayoutEngine
            var probeBrush = LyricTypographyEngine.GetFrozenBrush(textNormal, 1.0);
            for (int i = start; i <= last; i++)
            {
                int slot = i - start;
                int len = LyricTypographyEngine.GraphemeLength(cues[i].Text);
                double cf = len <= 14 ? 1.0 : Math.Max(0.54, 1.0 - (len - 14) * 0.012);
                double reqSize = Math.Max(minReadable, baseSize * cf * longWordZoom);
                var blk = LyricLayoutEngine.MeasureAndFitBlock(
                    cues[i].Text, face, reqSize, minReadable, probeBrush,
                    maxCueW, safeArea.Bounds.Height * 0.42, TextAlignment.Center, dpi, safeArea, true);
                cachedWidths[slot] = Math.Max(28.0, blk.MeasuredWidth * 1.04);
                cachedHeights[slot] = blk.MeasuredHeight;
                cachedFontSizes[slot] = blk.FontSize;
                cachedBalancedTexts[slot] = string.IsNullOrEmpty(blk.BalancedText) ? cues[i].Text : blk.BalancedText;
            }

            // Camera tracking & tempo-adaptive eased glide (cohesive across seeks & transitions)
            double spd = LyricMotionMath.Clamp(typo.MotionSpeed, 0.45, 2.0);
            bool vertical = ctx.PanoramaDirection == "Up" || ctx.PanoramaDirection == "Down"
                || (ctx.PanoramaDirection == "Auto" && width < height && ctx.IsPanorama);
            double pitch = Math.Max(baseSize * 1.65, height * 0.145);
            double xCenterOffset = 0;
            if (typo.CameraTracking && !ctx.ReducedMotion)
            {
                if (actual < 0 && time < cues[0].At)
                {
                    double untilFirst = cues[0].At - time;
                    if (untilFirst > 1.2) return;
                    double firstArrival = LyricMotionMath.EaseOutQuint(LyricTimingPolicy.ComputeArrivalProgress(time, cues[0].At, double.NaN, ctx.ReducedMotion, typo.TransitionSoftness / spd));
                    xCenterOffset = (vertical ? height : width) * 0.14 * (1.0 - firstArrival);
                }
                else if (focusIdx + 1 < cues.Count && time >= cues[focusIdx].At)
                {
                    double arrival = LyricMotionMath.SmoothStep(LyricTimingPolicy.ComputeArrivalProgress(time, cues[focusIdx + 1].At, cues[focusIdx].At, ctx.ReducedMotion, typo.TransitionSoftness / spd));
                    double nextStep = vertical ? pitch : ComputeStep(focusIdx - start, cues[focusIdx + 1].IsLineStart, gap, lineGapBonus);
                    xCenterOffset = -nextStep * arrival;
                }
            }

            // Guarantee focus node stays inside central horizontal safe zone
            double focusX = LyricMotionMath.Clamp(width * 0.5 + xCenterOffset, safeArea.Bounds.Left + width * 0.12, safeArea.Bounds.Right - width * 0.12);
            var center = ctx.SceneAnchor ?? new Point(width * 0.5, height * 0.56);
            double x = focusX;
            for (int k = focusIdx - 1; k >= start; k--)
                x -= ComputeStep(k - start, cues[k + 1].IsLineStart, gap, lineGapBonus);

            double depth = typo.DepthIntensity;
            double camScale = ctx.ReducedMotion ? 0 : typo.CameraMovement * depth;
            double waveScale = (ctx.ReducedMotion ? 0.025 : 0.072) * Math.Max(0.25, camScale);
            double waveSpeed = (ctx.ReducedMotion ? 0.05 : 0.22) * spd;
            double camTiltY = ctx.ReducedMotion ? 0 : Math.Sin(time * 0.35 * spd) * height * 0.011 * camScale;

            for (int i = start; i <= last; i++)
            {
                int slot = i - start;
                double baseLineY = Math.Max(safeArea.Bounds.Top + cachedHeights[slot] + 28.0, Math.Min(safeArea.Bounds.Bottom - 24.0, height * 0.56 + camTiltY + height * waveScale * Math.Sin(i * 1.62 + waveSpeed * time)));
                cachedStarPts[slot] = ProjectNode(ctx.PanoramaDirection, vertical, width, height, x, baseLineY,
                    (i - focusIdx) * pitch + xCenterOffset);
                if (vertical)
                    cachedStarPts[slot].X = width * 0.5 - Math.Min(width * 0.23, height * 0.25)
                        + (cachedStarPts[slot].X - width * 0.5) * 0.32;
                if (ctx.SceneAnchor.HasValue)
                    cachedStarPts[slot].Offset(center.X - width * 0.5, center.Y - height * 0.56);
                if (i < last)
                    x += ComputeStep(slot, cues[i + 1].IsLineStart, gap, lineGapBonus);
            }

            // LAYER 3 — Constellation Connections
            DrawConnections(dc, start, last, actual, focusIdx, cues, time, cueVisibility, typo, threadLit, threadDim, vertical, ctx.ReducedMotion, spd);

            // LAYER 4 & 5 — Word Nodes + Active Typography (strictly zero PushOpacity, active-first collision-free)
            double audioLift = (!typo.AudioReactivity || ctx.ReducedMotion) ? 0 : (ctx.AudioLevel * 0.045 + ctx.Bass * 0.03) * typo.MotionIntensity;
            double highSparkle = (!typo.AudioReactivity || ctx.ReducedMotion) ? 0 : ctx.Treble * 0.12;
            var placedRects = new List<Rect>(12);

            // Place focus/active cue FIRST so neighbors never claim its space or collide with wide lines
            int[] drawOrder = new int[last - start + 1];
            drawOrder[0] = focusIdx;
            int writePos = 1;
            for (int i = start; i <= last; i++)
            {
                if (i != focusIdx) drawOrder[writePos++] = i;
            }

            for (int ord = 0; ord < drawOrder.Length; ord++)
            {
                int i = drawOrder[ord];
                int slot = i - start;
                var point = cachedStarPts[slot];
                double distNorm = vertical ? Math.Abs(point.Y - center.Y) / Math.Max(1.0, height * 0.5)
                    : Math.Abs(point.X - center.X) / Math.Max(1.0, width * 0.5);
                if (distNorm >= 1.38) continue;

                // Strict semantic check [At, End): if explicit end passed, active highlight dims off smoothly!
                bool hot = (i == actual) && LyricTimingPolicy.IsCueSemanticallyActive(time, cues[i].At, cues[i].End, cues[i].HasExplicitEnd);
                bool isFocusSlot = (i == focusIdx);
                double focus = Math.Max(0, 1.0 - distNorm * 1.55);
                double activeScale = Profile.Envelope.ActiveScale * (typo.ActiveWordScale / 1.12);
                double neighborScale = 0.66 + 0.24 * LyricMotionMath.SmoothStep(focus);
                double cueAge = hot ? Math.Max(0.0, time - cues[i].At) : 0.0;
                double duration = i + 1 < cues.Count ? cues[i + 1].At - cues[i].At : 1;
                if (cues[i].HasExplicitEnd) duration = Math.Min(duration, cues[i].End - cues[i].At);
                double attackDuration = Math.Max(.045, Math.Min(.22 / spd, duration * .52));
                double attackBlend = ctx.ReducedMotion ? 1.0 : LyricMotionMath.EaseOutQuint(Math.Min(1.0, cueAge / attackDuration));
                double releaseFade = (isFocusSlot && !hot && releaseProg > 0) ? (1.0 - LyricMotionMath.SmoothStep(releaseProg)) : 1.0;

                double targetHotScale = (1.0 + audioLift) * Math.Max(1.02, activeScale);
                double scale = hot
                    ? LyricMotionMath.Lerp(neighborScale, targetHotScale, attackBlend)
                    : (isFocusSlot && releaseProg > 0 ? LyricMotionMath.Lerp(targetHotScale, neighborScale, LyricMotionMath.SmoothStep(releaseProg)) : neighborScale);

                double neighborOp = Math.Max(0.16, (typo.SecondaryOpacity + 0.32) - 0.42 * distNorm);
                double baseOp = hot ? LyricMotionMath.Lerp(neighborOp, 1.0, attackBlend) : neighborOp * (isFocusSlot && releaseProg > 0 ? Math.Max(0.45, releaseFade) : 1.0);
                // Let the outgoing word settle without extending its semantic highlight.
                if (!ctx.ReducedMotion && i + 1 == actual && !isFocusSlot &&
                    (!cues[i].HasExplicitEnd || cues[i].End >= cues[actual].At - .01))
                {
                    double tail = 1 - LyricMotionMath.SmoothStep(LyricMotionMath.Clamp(
                        (time - cues[actual].At) / Math.Max(.06, Math.Min(.24 / spd, duration * .48)), 0, 1));
                    scale = LyricMotionMath.Lerp(scale, targetHotScale, tail);
                    baseOp = LyricMotionMath.Lerp(baseOp, 1, tail);
                }
                double opacity = baseOp * cueVisibility;
                if (opacity <= 0.02) continue;

                double fs = cachedFontSizes[slot];
                double cueMaxW = isFocusSlot ? Math.Max(maxCueW, safeArea.Bounds.Width * 0.94 / Math.Max(1.0, scale)) : maxCueW;
                Color pastNormal = i < focusIdx ? ColorScience.LerpOklab(textNormal, threadDim, 0.28) : textNormal;
                Color drawCol = hot ? ColorScience.LerpOklab(pastNormal, hotColor, attackBlend) : pastNormal;
                var glyphBrush = LyricTypographyEngine.GetFrozenBrush(drawCol, opacity);
                string balancedText = string.IsNullOrEmpty(cachedBalancedTexts[slot]) ? cues[i].Text : cachedBalancedTexts[slot];
                var glyph = LyricTypographyEngine.GetOrCreateFormattedText(balancedText, face, fs, glyphBrush, cueMaxW, TextAlignment.Center, dpi);

                // Keep the vertical connection beside the words, never running through the glyphs.
                double textAnchorY = vertical ? point.Y + glyph.Height * scale * 0.5 : point.Y - 20.0;
                double wVis = Math.Max(1.0, glyph.WidthIncludingTrailingWhitespace) * scale;
                double hVis = Math.Max(1.0, glyph.Height) * scale;

                double textX = vertical ? Math.Max(center.X, point.X + wVis * 0.5 + 22) : point.X;
                double clampedX;
                if (isFocusSlot)
                {
                    clampedX = LyricMotionMath.Clamp(textX, safeArea.Bounds.Left + wVis * 0.5, safeArea.Bounds.Right - wVis * 0.5);
                }
                else
                {
                    // Cull offscreen neighbor stars naturally instead of clamping them onto the screen edge
                    if (vertical && (textAnchorY - hVis < safeArea.Bounds.Top || textAnchorY > safeArea.Bounds.Bottom)) continue;
                    if (textX - wVis * 0.5 < safeArea.Bounds.Left || textX + wVis * 0.5 > safeArea.Bounds.Right)
                        continue;
                    clampedX = textX;
                }
                double clampedAnchorY = LyricMotionMath.Clamp(textAnchorY, safeArea.Bounds.Top + hVis, safeArea.Bounds.Bottom - 8.0);

                var candidateBounds = new Rect(clampedX - wVis * 0.5, clampedAnchorY - hVis, wVis, hVis);
                if (!isFocusSlot)
                {
                    bool collides = false;
                    for (int p = 0; p < placedRects.Count; p++)
                    {
                        if (LyricCollisionResolver.Intersects(candidateBounds, placedRects[p], 8.0))
                        {
                            collides = true;
                            break;
                        }
                    }
                    if (collides) continue;
                }
                placedRects.Add(candidateBounds);

                // Word star halo & luminous anchor dot (radial gradient focused on active star; lightweight frozen ring on neighbors)
                if (hot && typo.GlowStrength > 0.04 && typo.NodeGlow > 0.04)
                {
                    double haloR = (18.0 + (ctx.ReducedMotion ? 0 : ctx.AudioLevel * 10.0)) * typo.NodeGlow;
                    dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(hotColor, 0.36 * opacity * typo.GlowStrength * Math.Min(1.2, typo.NodeGlow)), null, point, haloR * 1.65, haloR * 1.55);
                }
                else if (!hot && typo.NodeGlow > 0.15)
                {
                    double subtleStarR = (5.2 + highSparkle * 5.0) * Math.Min(1.2, typo.NodeGlow);
                    dc.DrawEllipse(LyricTypographyEngine.GetFrozenBrush(starTint, 0.14 * opacity * typo.NodeGlow), null, point, subtleStarR, subtleStarR);
                }
                var nodeBrush = LyricTypographyEngine.GetFrozenBrush(hot ? hotColor : textNormal, opacity);
                dc.DrawEllipse(nodeBrush, null, point, hot ? 4.8 : 2.6, hot ? 4.8 : 2.6);

                var mat = new Matrix(scale, 0, 0, scale, clampedX, clampedAnchorY);
                var xf = new MatrixTransform(mat);
                xf.Freeze();
                dc.PushTransform(xf);
                dc.DrawText(glyph, new Point(-glyph.MaxTextWidth * 0.5, -glyph.Height));
                dc.Pop();

                LyricLayoutEngine.RecordBlock(ctx, cues[i].Text, glyph, candidateBounds, fs, minReadable, scale, isFocusSlot ? 1 : 2, hot, false, safeArea);
                if (hot)
                {
                    ctx.Diagnostics.HasVisualActiveHighlight = true;
                    ctx.Diagnostics.DrawOperationExecuted = true;
                    ctx.Diagnostics.ActiveVisualWordIndex = cues[i].WordIndexInLine;
                    ctx.Diagnostics.ActiveVisualWordInLineIndex = cues[i].WordIndexInLine;
                    ctx.Diagnostics.ActiveVisualGlobalCueIndex = i;
                    ctx.Diagnostics.ActiveVisualLineIndex = cues[i].LineIndex;
                    ctx.Diagnostics.ActiveVisualWordText = cues[i].Text ?? "";
                    ctx.Diagnostics.HighlightedGlyphStart = 0;
                    ctx.Diagnostics.HighlightedGlyphLength = cues[i].Text != null ? cues[i].Text.Length : 0;
                    ctx.Diagnostics.CueStartTime = cues[i].At;
                    ctx.Diagnostics.CueEndTime = cues[i].End;
                    ctx.Diagnostics.HighlightProgress = attackBlend;
                    ctx.Diagnostics.ActiveVisualScale = scale;
                    ctx.Diagnostics.ActiveVisualOpacity = opacity;
                    ctx.Diagnostics.ActiveVisualColor = drawCol;
                    ctx.Diagnostics.RenderedBounds = candidateBounds;
                }
            }

            // LAYER 6 — Synchronized Ambient Rim light cue
            double normAnchorX = actual >= 0 ? LyricMotionMath.Clamp01(cachedStarPts[focusIdx - start].X / Math.Max(1.0, width)) : 0.5;
            double perimBottomT = 0.50 + normAnchorX * 0.312;
            ctx.OutLightCue = new LyricLightCue
            {
                Active = actual >= 0 && cueVisibility > 0.15,
                AnchorPerimeterT = perimBottomT,
                PulseStrength = actual >= 0 ? Math.Max(0.08, 0.42 * (1.0 - LyricMotionMath.Clamp01((time - cues[focusIdx].At) / 0.45))) : 0,
                BreathAmount = 0.25 * cueVisibility + smoothBassLift(ctx, typo),
                AccentColor = hotColor
            };
        }

        static double smoothBassLift(LyricFrameContext ctx, LyricTypographyOptions typo)
        {
            return (typo.AudioReactivity && !ctx.ReducedMotion) ? ctx.Bass * 0.18 : 0;
        }

        // De Casteljau subdivision keeps the moving pulse exactly on the unlit path.
        internal static Point TraceCurve(Point start, Point c1, Point c2, Point end, double t, out Point a, out Point b)
        {
            a = start + (c1 - start) * t;
            Point middle = c1 + (c2 - c1) * t;
            Point last = c2 + (end - c2) * t;
            b = a + (middle - a) * t;
            Point right = middle + (last - middle) * t;
            return b + (right - b) * t;
        }

        void DrawConnections(
            DrawingContext dc,
            int start,
            int last,
            int actual,
            int focusIdx,
            List<RenderCue> cueList,
            double time,
            double cueVisibility,
            LyricTypographyOptions typo,
            Color threadLit,
            Color threadDim, bool vertical, bool reducedMotion, double speed)
        {
            double conOpScale = LyricMotionMath.Clamp(typo.ConnectionOpacity, 0, 1.5);
            if (conOpScale <= 0.02) return;
            double conThick = LyricMotionMath.Clamp(typo.ConnectionThickness, 0.4, 2.2);

            var litPath = new StreamGeometry();
            var dimPath = new StreamGeometry();
            bool hasLit = false, hasDim = false;
            Point? travelPulsePt = null;
            using (var litCtx = litPath.Open())
            using (var dimCtx = dimPath.Open())
            {
                for (int i = start + 1; i <= last; i++)
                {
                    int slot = i - start;
                    var p0 = cachedStarPts[slot - 1];
                    var p1 = cachedStarPts[slot];
                    double mid = (p0.X + p1.X) * 0.5;
                    double midY = (p0.Y + p1.Y) * .5;
                    Point first = vertical ? new Point(p0.X, midY) : new Point(mid, p0.Y);
                    Point second = vertical ? new Point(p1.X, midY) : new Point(mid, p1.Y);
                    bool isLitSeg = (actual >= 0) ? (i <= actual) : (i <= focusIdx && time >= cueList[i].At);

                    if (!reducedMotion && focusIdx >= 0 && i == focusIdx + 1 && time >= cueList[focusIdx].At)
                    {
                        double prog = LyricMotionMath.SmoothStep(LyricTimingPolicy.ComputeArrivalProgress(time, cueList[i].At, cueList[i - 1].At, false, typo.TransitionSoftness / speed));
                        if (prog > 0.04)
                        {
                            Point a, b;
                            Point pReach = TraceCurve(p0, first, second, p1, prog, out a, out b);
                            litCtx.BeginFigure(p0, false, false);
                            litCtx.BezierTo(a, b, pReach, true, false);
                            hasLit = true;
                            if (prog < 0.96)
                                travelPulsePt = pReach;
                        }
                        dimCtx.BeginFigure(p0, false, false);
                        dimCtx.BezierTo(first, second, p1, true, false);
                        hasDim = true;
                        continue;
                    }

                    var targetCtx = isLitSeg ? litCtx : dimCtx;
                    targetCtx.BeginFigure(p0, false, false);
                    targetCtx.BezierTo(first, second, p1, true, false);
                    if (isLitSeg) hasLit = true; else hasDim = true;
                }
            }

            if (hasDim)
            {
                dimPath.Freeze();
                dc.DrawGeometry(null, LyricTypographyEngine.GetFrozenPen(threadDim, Math.Min(1.0, 0.30 * cueVisibility * conOpScale), 1.05 * conThick), dimPath);
            }
            if (hasLit)
            {
                litPath.Freeze();
                if (typo.GlowStrength > 0.05)
                    dc.DrawGeometry(null, LyricTypographyEngine.GetFrozenPen(threadLit, Math.Min(1.0, 0.18 * cueVisibility * typo.GlowStrength * conOpScale), 3.8 * conThick), litPath);
                dc.DrawGeometry(null, LyricTypographyEngine.GetFrozenPen(threadLit, Math.Min(1.0, 0.85 * cueVisibility * conOpScale), 1.65 * conThick), litPath);
            }
            if (travelPulsePt.HasValue && typo.NodeGlow > 0.05)
            {
                dc.DrawEllipse(
                    LyricTypographyEngine.GetRadialGlowBrush(threadLit, Math.Min(0.55, 0.38 * cueVisibility * typo.NodeGlow)),
                    null, travelPulsePt.Value, 9.0, 9.0);
                dc.DrawEllipse(
                    LyricTypographyEngine.GetFrozenBrush(Colors.White, Math.Min(0.85, 0.70 * cueVisibility)),
                    null, travelPulsePt.Value, 2.2, 2.2);
            }
        }

        // Move anchors and connection endpoints together. Glyphs stay upright in every direction.
        internal static Point ProjectNode(string direction, bool vertical, double width, double height,
            double x, double y, double along)
        {
            if (!vertical) return new Point(direction == "Right" ? width - x : x, y);
            double wave = (y / height - 0.56) * Math.Min(width, height);
            return new Point(width * 0.5 + wave, height * 0.56 + (direction == "Down" ? -along : along));
        }

        double ComputeStep(int slotIndex, bool nextIsLineStart, double gap, double lineGapBonus)
        {
            double bonus = nextIsLineStart ? lineGapBonus : 0;
            return gap + (cachedWidths[slotIndex] + cachedWidths[slotIndex + 1]) * 0.5 + bonus;
        }

        void DrawBackgroundStars(DrawingContext dc, double width, double height, LyricFrameContext ctx, LyricTypographyOptions typo, Color starTint)
        {
            double density = LyricMotionMath.Clamp(typo.StarDensity, 0.0, 1.5);
            double bright = LyricMotionMath.Clamp(typo.StarBrightness, 0.0, 1.5);
            if (density <= 0.01 || bright <= 0.01) return;

            int total = StarField.GetLength(0);
            int drawCount = Math.Max(0, Math.Min(total, (int)Math.Round(total * Math.Min(1.0, density))));
            double trebleSparkle = (typo.AudioReactivity && !ctx.ReducedMotion) ? ctx.Treble * 0.10 : 0.0;

            for (int i = 0; i < drawCount; i++)
            {
                double sx = StarField[i, 0] * width;
                double sy = StarField[i, 1] * height;
                double depthWeight = StarField[i, 4];
                double r = StarField[i, 2] * (0.85 + 0.15 * depthWeight);
                double phaseOffset = StarField[i, 3];
                double twinkle = ctx.ReducedMotion ? 0.5 : 0.5 + 0.5 * Math.Sin(ctx.MediaTime * (0.85 * typo.MotionSpeed) + phaseOffset * 2.1);
                double op = Math.Min(0.75, (0.04 + (0.14 + trebleSparkle) * twinkle) * bright * (0.65 + 0.35 * depthWeight));
                if (op > 0.01)
                    dc.DrawEllipse(LyricTypographyEngine.GetFrozenBrush(starTint, op), null, new Point(sx, sy), r, r);
            }
        }
    }
}
