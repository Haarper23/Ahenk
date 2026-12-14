using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;

namespace Ahenk.UI.LyricsEngine
{
    // Style 5: FOCUS LENS — Soft optical spotlight fade (no harsh rectangle band) + dynamic collision-free stack.
    internal sealed class FocusLensRenderer : ILyricStyleRenderer
    {
        List<RenderCue> cues = new List<RenderCue>();
        Color accentCol = Color.FromRgb(118, 232, 206);

        public LyricStyleId StyleId { get { return LyricStyleId.FocusLens; } }
        public string DisplayName { get { return "Focus Lens"; } }
        public void SetLyrics(List<Line> lines, LyricTimingKind kind) { cues = LyricCueBuilder.BuildWordCues(lines); }
        public void SetPalette(Color primary, Color secondary, Color accent) { accentCol = accent; }
        public void InvalidateLayout() { }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (cues.Count == 0) return;
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            double time = ctx.MediaTime;

            int visualIdx, actual;
            double relProg;
            LyricCueBuilder.ResolveVisualFocus(cues, time, out visualIdx, out actual, out relProg);
            int focusIdx = Math.Max(0, visualIdx);
            var cueInfo = LyricCueBuilder.ToCueInfo(cues[focusIdx], focusIdx, cues);
            double vis = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
            if (vis <= 0.02) return;

            Color highlight, sec, ink;
            LyricCueBuilder.ResolveColors(ctx, out highlight, out sec, out ink);
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 1.0);
            double minReadable = Math.Max(13.0, baseSize * 0.46);
            double maxW = Math.Min(safeArea.MaxContentWidth * 0.94, Math.Max(140, width * 0.78));
            var face = LyricTypographyEngine.GetTypeface(typo);

            double scrollOffset = 0;
            if (focusIdx + 1 < cues.Count && time >= cues[focusIdx].At)
            {
                double arr = LyricTimingPolicy.FocusTravel(time, cues[focusIdx + 1].At, cues[focusIdx].At, ctx.ReducedMotion, typo.TransitionSoftness / Math.Max(0.45, typo.MotionSpeed));
                scrollOffset = -arr;
            }

            // Smooth vertical optical gradient glow across focal plane (replaces harsh sharp edge band)
            if (!ctx.IsDesktopOverlay && typo.GlowStrength > 0.05)
            {
                double bandH = Math.Min(height * 0.44, baseSize * 3.4);
                var lensBrush = new LinearGradientBrush
                {
                    StartPoint = new Point(0.5, 0.0),
                    EndPoint = new Point(0.5, 1.0)
                };
                Color cEdge = Color.FromArgb(0, highlight.R, highlight.G, highlight.B);
                Color cMid = Color.FromArgb((byte)Math.Round(255 * 0.075 * vis * typo.GlowStrength), highlight.R, highlight.G, highlight.B);
                lensBrush.GradientStops.Add(new GradientStop(cEdge, 0.0));
                lensBrush.GradientStops.Add(new GradientStop(cMid, 0.5));
                lensBrush.GradientStops.Add(new GradientStop(cEdge, 1.0));
                lensBrush.Freeze();
                dc.DrawRectangle(lensBrush, null, new Rect(0, height * 0.5 - bandH * 0.5, width, bandH));
            }

            int start = Math.Max(0, focusIdx - 2);
            int end = Math.Min(cues.Count - 1, focusIdx + 2);
            double stepGap = Math.Max(12.0, Math.Min(height * 0.055, baseSize * 0.55 * typo.LineSpacing));

            var blocks = new List<MeasuredLyricBlock>(5);
            int focusSlot = -1;

            for (int i = start; i <= end; i++)
            {
                double distSlots = (i - focusIdx) + scrollOffset;
                double absD = Math.Abs(distSlots);
                double lensWeight = Math.Exp(-absD * absD * 0.85 * Math.Max(0.4, typo.DepthIntensity));
                double scale = 0.62 + 0.48 * lensWeight * (typo.ActiveWordScale / 1.12);
                double opacity = (0.16 + 0.84 * lensWeight) * vis * (absD < 0.4 ? 1.0 : Math.Max(0.35, typo.SecondaryOpacity * 1.3));
                if (opacity <= 0.02) continue;

                bool semHot = (i == actual) && LyricTimingPolicy.IsCueSemanticallyActive(time, cues[i].At, cues[i].End, cues[i].HasExplicitEnd);
                if (semHot) { opacity = vis; scale = Math.Max(scale, typo.ActiveWordScale); }
                else { opacity = Math.Min(opacity, vis * .54); scale = Math.Min(scale, 0.94); }
                Color col = semHot ? highlight : (distSlots < 0 ? sec : ink);
                var blk = LyricLayoutEngine.MeasureAndFitBlock(
                    cues[i].Text, face, baseSize, minReadable,
                    LyricTypographyEngine.GetFrozenBrush(col, opacity),
                    maxW / Math.Max(1.0, scale), safeArea.Bounds.Height * 0.36 / Math.Max(1.0, scale),
                    TextAlignment.Center, dpi, safeArea, true);

                blk.Scale = scale;
                blk.IsActive = semHot;
                blk.SourceIndex = i;
                blk.Priority = i == focusIdx ? 1 : (absD < 1.3 ? 2 : 3);
                blk.MeasuredWidth = Math.Max(1.0, blk.Formatted.WidthIncludingTrailingWhitespace) * scale;
                blk.MeasuredHeight = Math.Max(1.0, blk.Formatted.Height) * scale;
                blk.RenderedBounds = new Rect((width - blk.MeasuredWidth) * 0.5, height * 0.5 + distSlots * stepGap - blk.MeasuredHeight * 0.5, blk.MeasuredWidth, blk.MeasuredHeight);
                if (i == focusIdx) focusSlot = blocks.Count;
                blocks.Add(blk);
            }

            if (blocks.Count == 0) return;
            if (focusSlot < 0) focusSlot = 0;

            double centerY = height * 0.5 + scrollOffset * stepGap * 0.35;
            LyricCollisionResolver.ResolveVerticalStack(blocks, focusSlot, centerY, safeArea, stepGap);
            ctx.Diagnostics.VisualFocusIndex = focusIdx;
            ctx.Diagnostics.SemanticWordIndex = actual;
            ctx.Diagnostics.ReleaseProgress = relProg;

            for (int bi = 0; bi < blocks.Count; bi++)
            {
                var blk = blocks[bi];
                if (!blk.Visible) continue;
                double yc = blk.RenderedBounds.Top + blk.RenderedBounds.Height * 0.5;
                var mat = new Matrix(blk.Scale, 0, 0, blk.Scale, width * 0.5, yc);
                var xf = new MatrixTransform(mat);
                xf.Freeze();
                dc.PushTransform(xf);
                dc.DrawText(blk.Formatted, new Point(-blk.Formatted.MaxTextWidth * 0.5, -blk.Formatted.Height * 0.5));
                dc.Pop();

                var bounds = LyricLayoutEngine.ComputeCenteredVisualRect(blk.Formatted, width * 0.5, yc, blk.Scale);
                LyricLayoutEngine.RecordBlock(ctx, blk.Text, blk.Formatted, bounds, blk.FontSize, minReadable, blk.Scale, blk.Priority, blk.IsActive, false, safeArea);
                if (blk.IsActive)
                {
                    var cue = cues[blk.SourceIndex];
                    ctx.Diagnostics.HasVisualActiveHighlight = true;
                    ctx.Diagnostics.DrawOperationExecuted = true;
                    ctx.Diagnostics.ActiveVisualWordIndex = cue.WordIndexInLine;
                    ctx.Diagnostics.ActiveVisualWordInLineIndex = cue.WordIndexInLine;
                    ctx.Diagnostics.ActiveVisualGlobalCueIndex = blk.SourceIndex;
                    ctx.Diagnostics.ActiveVisualLineIndex = cue.LineIndex;
                    ctx.Diagnostics.ActiveVisualWordText = cue.Text ?? "";
                    ctx.Diagnostics.HighlightedGlyphStart = 0;
                    ctx.Diagnostics.HighlightedGlyphLength = cue.Text != null ? cue.Text.Length : 0;
                    ctx.Diagnostics.CueStartTime = cue.At;
                    ctx.Diagnostics.CueEndTime = cue.End;
                    ctx.Diagnostics.HighlightProgress = double.IsInfinity(cue.End) || cue.End <= cue.At ? 1.0 : LyricMotionMath.Clamp01((time - cue.At) / (cue.End - cue.At));
                    ctx.Diagnostics.ActiveVisualScale = blk.Scale;
                    ctx.Diagnostics.ActiveVisualOpacity = vis;
                    ctx.Diagnostics.ActiveVisualColor = highlight;
                    ctx.Diagnostics.RenderedBounds = bounds;
                }
            }
        }
    }

    // Style 6: KINETIC TYPOGRAPHY (4.5.2 Corrected)
    // Never highlights before line.At; maps visual groups directly to Line.Words timing objects
    // (safe with multi-word timestamps, punctuation, apostrophes, hyphens, Turkish chars, emojis, partial timing).
    internal sealed class KineticTypographyRenderer : ILyricStyleRenderer
    {
        sealed class KineticRow
        {
            public string Text;
            public int FirstWordIndex;
            public int LastWordIndex;
            public double RowStartAt;
            public double RowEndAt;
            public bool HasWordTiming;
            public bool HasExplicitEnd;
        }

        List<Line> sourceLines = new List<Line>();
        Color primaryCol = Color.FromRgb(100, 230, 203);
        Color accentCol = Color.FromRgb(244, 201, 122);

        public LyricStyleId StyleId { get { return LyricStyleId.KineticTypography; } }
        public string DisplayName { get { return "Kinetic Typography"; } }
        public void SetLyrics(List<Line> lines, LyricTimingKind kind) { sourceLines = lines ?? new List<Line>(); }
        public void SetPalette(Color primary, Color secondary, Color accent) { primaryCol = primary; accentCol = accent; }
        public void InvalidateLayout() { }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (sourceLines.Count == 0) return;
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            double time = ctx.MediaTime;
            int rawLineIdx = LrcParser.IndexAt(sourceLines, time);
            int lineIdx = Math.Max(0, rawLineIdx);
            var activeLine = sourceLines[lineIdx];
            if (activeLine.IsSilenceMarker && lineIdx + 1 < sourceLines.Count)
            {
                lineIdx++;
                activeLine = sourceLines[lineIdx];
            }
            if (string.IsNullOrWhiteSpace(activeLine.Text)) return;

            var cueInfo = new LyricCueInfo
            {
                At = activeLine.At,
                ExplicitEnd = activeLine.End,
                HasExplicitEnd = activeLine.HasExplicitEnd,
                NextAt = lineIdx + 1 < sourceLines.Count ? sourceLines[lineIdx + 1].At : double.PositiveInfinity,
                IsLastCue = lineIdx == sourceLines.Count - 1,
                IsLineLevel = true
            };
            double vis = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
            if (vis <= 0.02) return;

            bool lineSemanticallyActive = rawLineIdx >= 0
                && rawLineIdx == lineIdx
                && LyricTimingPolicy.IsCueSemanticallyActive(time, activeLine.At, activeLine.End, activeLine.HasExplicitEnd);

            Color highlight, sec, ink;
            LyricCueBuilder.ResolveColors(ctx, out highlight, out sec, out ink);
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 1.02);
            double minReadable = Math.Max(13.5, baseSize * 0.48);
            var boldFace = LyricTypographyEngine.GetTypeface(typo, FontWeights.Bold);
            var normFace = LyricTypographyEngine.GetTypeface(typo, FontWeights.Normal);

            int alignMod = lineIdx % 3;
            TextAlignment lineAlign = alignMod == 0 ? TextAlignment.Left : (alignMod == 1 ? TextAlignment.Center : TextAlignment.Right);
            double maxW = Math.Min(safeArea.MaxContentWidth * 0.94, Math.Max(140.0, safeArea.Bounds.Width));
            double anchorX = lineAlign == TextAlignment.Left ? safeArea.Bounds.Left : (lineAlign == TextAlignment.Right ? safeArea.Bounds.Right : width * 0.5);

            var rows = BuildKineticRows(activeLine);
            if (rows.Count == 0) return;

            double beatLift = (!typo.AudioReactivity || ctx.ReducedMotion || !lineSemanticallyActive) ? 0 : ctx.Bass * 0.04 * typo.MotionIntensity;
            int activeWordIdx = ctx.ActiveWordIndex;
            double rowGap = Math.Max(10.0, baseSize * 0.34 * typo.LineSpacing);

            var blocks = new List<MeasuredLyricBlock>(rows.Count);
            var rowActives = new List<bool>(rows.Count);
            var rowAnchorsX = new List<double>(rows.Count);
            int focusSlot = -1;

            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                bool rowIsActive = false;
                bool rowPassed = false;

                if (lineSemanticallyActive)
                {
                    if (row.HasWordTiming && activeLine.HasWordTiming)
                    {
                        if (activeWordIdx >= row.FirstWordIndex && activeWordIdx <= row.LastWordIndex)
                            rowIsActive = true;
                        else if (ctx.LastVisibleWordIndex > row.LastWordIndex)
                            rowPassed = true;
                        else if (row.HasExplicitEnd && time >= row.RowEndAt && activeWordIdx < 0)
                            rowPassed = true;
                    }
                    else
                    {
                        // Line-timed or fallback row: ONLY highlight while the line is semantically active (NEVER during anticipation!)
                        rowIsActive = true;
                    }
                }

                double rScale = rowIsActive ? (1.0 + beatLift) : 0.96;
                double reqSize = rowIsActive ? baseSize * Math.Min(1.16, typo.ActiveWordScale) : baseSize * 0.88;
                double rOp = (rowIsActive ? 1.0 : (rowPassed ? 0.54 : typo.SecondaryOpacity + 0.16)) * vis;
                Color rCol = rowIsActive ? highlight : (rowPassed ? sec : ink);

                var blk = LyricLayoutEngine.MeasureAndFitBlock(
                    row.Text, rowIsActive ? boldFace : normFace, reqSize, minReadable,
                    LyricTypographyEngine.GetFrozenBrush(rCol, rOp),
                    maxW / rScale, safeArea.Bounds.Height * 0.42 / rScale,
                    lineAlign, dpi, safeArea, true);

                blk.Scale = rScale;
                blk.IsActive = rowIsActive;
                blk.SourceIndex = r;
                blk.Priority = rowIsActive ? 1 : 2;
                blk.MeasuredWidth = Math.Max(1.0, blk.Formatted.WidthIncludingTrailingWhitespace) * rScale;
                blk.MeasuredHeight = Math.Max(1.0, blk.Formatted.Height) * rScale;

                double nudgeX = (!ctx.ReducedMotion && rowIsActive)
                    ? ((lineAlign == TextAlignment.Left ? 1 : (lineAlign == TextAlignment.Right ? -1 : 0)) * 7.0 * ctx.BeatStrength * typo.MotionIntensity)
                    : 0;
                double clampedAnchor = LyricMotionMath.Clamp(anchorX + nudgeX,
                    lineAlign == TextAlignment.Left ? safeArea.Bounds.Left : (lineAlign == TextAlignment.Right ? safeArea.Bounds.Left + blk.MeasuredWidth : safeArea.Bounds.Left + blk.MeasuredWidth * 0.5),
                    lineAlign == TextAlignment.Right ? safeArea.Bounds.Right : (lineAlign == TextAlignment.Left ? safeArea.Bounds.Right - blk.MeasuredWidth : safeArea.Bounds.Right - blk.MeasuredWidth * 0.5));

                double drawLeft = lineAlign == TextAlignment.Left ? clampedAnchor : (lineAlign == TextAlignment.Right ? clampedAnchor - blk.MeasuredWidth : clampedAnchor - blk.MeasuredWidth * 0.5);
                blk.RenderedBounds = new Rect(drawLeft, height * 0.5 - blk.MeasuredHeight * 0.5, blk.MeasuredWidth, blk.MeasuredHeight);

                if (rowIsActive && focusSlot < 0) focusSlot = blocks.Count;
                blocks.Add(blk);
                rowActives.Add(rowIsActive);
                rowAnchorsX.Add(clampedAnchor);
            }

            if (focusSlot < 0) focusSlot = blocks.Count / 2;
            LyricCollisionResolver.ResolveVerticalStack(blocks, focusSlot, height * 0.5, safeArea, rowGap);
            ctx.Diagnostics.VisualFocusIndex = lineIdx;
            ctx.Diagnostics.SemanticWordIndex = (ctx.ActiveLineIndex >= 0 && activeWordIdx >= 0)
                ? LyricCueBuilder.ComputeGlobalCueIndex(sourceLines, ctx.ActiveLineIndex, activeWordIdx) : -1;
            ctx.Diagnostics.ReleaseProgress = ctx.ReleaseProgress;

            for (int r = 0; r < blocks.Count; r++)
            {
                var blk = blocks[r];
                if (!blk.Visible) continue;
                double cy = blk.RenderedBounds.Top + blk.RenderedBounds.Height * 0.5;
                double ax = rowAnchorsX[r];
                double offsetX = lineAlign == TextAlignment.Left ? 0 : (lineAlign == TextAlignment.Right ? -blk.Formatted.MaxTextWidth : -blk.Formatted.MaxTextWidth * 0.5);

                var mat = new Matrix(blk.Scale, 0, 0, blk.Scale, ax, cy);
                var xf = new MatrixTransform(mat);
                xf.Freeze();
                dc.PushTransform(xf);
                dc.DrawText(blk.Formatted, new Point(offsetX, -blk.Formatted.Height * 0.5));
                dc.Pop();

                var bounds = LyricLayoutEngine.ComputeVisualRect(blk.Formatted, new Point(offsetX, -blk.Formatted.Height * 0.5), blk.Scale, new Point(0, 0), lineAlign);
                bounds.Offset(ax, cy);
                LyricLayoutEngine.RecordBlock(ctx, blk.Text, blk.Formatted, bounds, blk.FontSize, minReadable, blk.Scale, blk.Priority, blk.IsActive, false, safeArea);
                if (blk.IsActive)
                {
                    var rowInfo = rows[blk.SourceIndex];
                    int winIdx = activeLine.HasWordTiming ? activeWordIdx : 0;
                    string drawnWord = activeLine.HasWordTiming && winIdx >= 0 && winIdx < activeLine.Words.Length
                        ? (activeLine.Words[winIdx].Text ?? "").Trim()
                        : (blk.Text ?? "");
                    ctx.Diagnostics.HasVisualActiveHighlight = true;
                    ctx.Diagnostics.DrawOperationExecuted = true;
                    ctx.Diagnostics.ActiveVisualLineIndex = lineIdx;
                    ctx.Diagnostics.ActiveVisualWordIndex = winIdx;
                    ctx.Diagnostics.ActiveVisualWordInLineIndex = winIdx;
                    ctx.Diagnostics.ActiveVisualGlobalCueIndex = LyricCueBuilder.ComputeGlobalCueIndex(sourceLines, lineIdx, winIdx);
                    ctx.Diagnostics.ActiveVisualWordText = drawnWord;
                    ctx.Diagnostics.HighlightedGlyphStart = 0;
                    ctx.Diagnostics.HighlightedGlyphLength = blk.Text != null ? blk.Text.Length : 0;
                    ctx.Diagnostics.CueStartTime = rowInfo.RowStartAt;
                    ctx.Diagnostics.CueEndTime = rowInfo.RowEndAt;
                    ctx.Diagnostics.HighlightProgress = activeLine.HasWordTiming ? ctx.WordProgress : ctx.LineProgress;
                    ctx.Diagnostics.ActiveVisualScale = blk.Scale;
                    ctx.Diagnostics.ActiveVisualOpacity = vis;
                    ctx.Diagnostics.ActiveVisualColor = highlight;
                    ctx.Diagnostics.RenderedBounds = bounds;
                }
            }
        }

        // Maps visual rows strictly to real Word timing objects when present (handles multi-word Word.Text,
        // punctuation, apostrophes, hyphens, Turkish graphemes, emojis, repeated words, and partial timing cleanly).
        static List<KineticRow> BuildKineticRows(Line line)
        {
            var result = new List<KineticRow>(3);
            if (line.HasWordTiming && line.Words != null && line.Words.Length > 0)
            {
                var valid = new List<int>(line.Words.Length);
                for (int i = 0; i < line.Words.Length; i++)
                {
                    if (!string.IsNullOrWhiteSpace(line.Words[i].Text))
                        valid.Add(i);
                }

                if (valid.Count > 0)
                {
                    int targetRows = valid.Count <= 3 ? 1 : (valid.Count <= 8 ? 2 : 3);
                    int perRow = (int)Math.Ceiling(valid.Count / (double)targetRows);
                    for (int r = 0; r < targetRows; r++)
                    {
                        int s = r * perRow;
                        if (s >= valid.Count) break;
                        int e = Math.Min(valid.Count - 1, s + perRow - 1);
                        var pieces = new List<string>(e - s + 1);
                        for (int k = s; k <= e; k++)
                            pieces.Add((line.Words[valid[k]].Text ?? "").Trim());
                        var firstW = line.Words[valid[s]];
                        var lastW = line.Words[valid[e]];
                        result.Add(new KineticRow
                        {
                            Text = string.Join(" ", pieces),
                            FirstWordIndex = valid[s],
                            LastWordIndex = valid[e],
                            RowStartAt = firstW.At,
                            RowEndAt = lastW.End,
                            HasWordTiming = true,
                            HasExplicitEnd = lastW.HasExplicitEnd
                        });
                    }
                    return result;
                }
            }

            string clean = (line.Text ?? "").Trim();
            if (clean.Length == 0) return result;
            if (clean.Length <= 36)
            {
                result.Add(new KineticRow
                {
                    Text = clean,
                    FirstWordIndex = 0,
                    LastWordIndex = 0,
                    RowStartAt = line.At,
                    RowEndAt = line.End,
                    HasWordTiming = false,
                    HasExplicitEnd = line.HasExplicitEnd
                });
                return result;
            }

            // Balanced sentence break at whitespace near midpoint for line-timed lyrics (never tied to WordIndex!)
            int mid = clean.Length / 2;
            int split = -1;
            int bestDist = int.MaxValue;
            for (int i = 0; i < clean.Length; i++)
            {
                if (char.IsWhiteSpace(clean[i]))
                {
                    int d = Math.Abs(i - mid);
                    if (d < bestDist) { bestDist = d; split = i; }
                }
            }
            if (split > 0 && split < clean.Length - 1)
            {
                result.Add(new KineticRow { Text = clean.Substring(0, split).Trim(), RowStartAt = line.At, RowEndAt = line.End, HasWordTiming = false, HasExplicitEnd = line.HasExplicitEnd });
                result.Add(new KineticRow { Text = clean.Substring(split + 1).Trim(), RowStartAt = line.At, RowEndAt = line.End, HasWordTiming = false, HasExplicitEnd = line.HasExplicitEnd });
            }
            else
            {
                result.Add(new KineticRow { Text = clean, RowStartAt = line.At, RowEndAt = line.End, HasWordTiming = false, HasExplicitEnd = line.HasExplicitEnd });
            }
            return result;
        }
    }

    // Style 7: LIQUID LYRICS — Fluid OKLab color energy sweep + non-overlapping dynamic vertical stack.
    internal sealed class LiquidLyricsRenderer : ILyricStyleRenderer
    {
        List<RenderCue> cues = new List<RenderCue>();
        Color primaryCol = Color.FromRgb(100, 230, 203);
        Color secondaryCol = Color.FromRgb(176, 133, 255);

        public LyricStyleId StyleId { get { return LyricStyleId.LiquidLyrics; } }
        public string DisplayName { get { return "Liquid Lyrics"; } }
        public void SetLyrics(List<Line> lines, LyricTimingKind kind) { cues = LyricCueBuilder.BuildWordCues(lines); }
        public void SetPalette(Color primary, Color secondary, Color accent) { primaryCol = primary; secondaryCol = secondary; }
        public void InvalidateLayout() { }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (cues.Count == 0) return;
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            double time = ctx.MediaTime;

            int visualIdx, actual;
            double relProg;
            LyricCueBuilder.ResolveVisualFocus(cues, time, out visualIdx, out actual, out relProg);
            int focusIdx = Math.Max(0, visualIdx);
            var cueInfo = LyricCueBuilder.ToCueInfo(cues[focusIdx], focusIdx, cues);
            double vis = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
            if (vis <= 0.02) return;

            Color highlight, sec, ink;
            LyricCueBuilder.ResolveColors(ctx, out highlight, out sec, out ink);
            double spd = LyricMotionMath.Clamp(typo.MotionSpeed, 0.45, 2.0);
            Color midWave = ColorScience.LerpOklab(highlight, sec, 0.5 + 0.5 * Math.Sin(time * 1.4 * spd));

            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 1.04);
            double minReadable = Math.Max(13.0, baseSize * 0.48);
            double maxW = Math.Min(safeArea.MaxContentWidth * 0.94, Math.Max(140, width * 0.80));
            var face = LyricTypographyEngine.GetTypeface(typo);

            if (!ctx.ReducedMotion && typo.GlowStrength > 0.05)
            {
                double rx = width * (0.28 + 0.44 * (0.5 + 0.5 * Math.Sin(time * 0.9 * spd)));
                double ry = height * 0.5;
                dc.DrawEllipse(
                    LyricTypographyEngine.GetRadialGlowBrush(midWave, 0.22 * vis * typo.GlowStrength),
                    null, new Point(rx, ry), width * 0.30, height * 0.20);
            }

            int start = Math.Max(0, focusIdx - 1);
            int end = Math.Min(cues.Count - 1, focusIdx + 1);
            double minGap = Math.Max(14.0, Math.Min(height * 0.06, baseSize * 0.58 * typo.LineSpacing));

            var blocks = new List<MeasuredLyricBlock>(3);
            var hotFlags = new List<bool>(3);
            var opsList = new List<double>(3);
            int focusSlot = -1;

            for (int i = start; i <= end; i++)
            {
                int rel = i - focusIdx;
                bool isHot = (i == actual) && LyricTimingPolicy.IsCueSemanticallyActive(time, cues[i].At, cues[i].End, cues[i].HasExplicitEnd);
                double op = isHot ? vis : typo.SecondaryOpacity * vis * 0.85;
                if (op <= 0.02) continue;

                double reqFs = isHot ? baseSize * typo.ActiveWordScale : baseSize * 0.80;
                Brush textBrush;
                bool isMutable = isHot;

                if (isHot)
                {
                    Color cA = Color.FromArgb((byte)Math.Round(255 * op), highlight.R, highlight.G, highlight.B);
                    Color cB = Color.FromArgb((byte)Math.Round(255 * op), midWave.R, midWave.G, midWave.B);
                    Color cC = Color.FromArgb((byte)Math.Round(255 * op), sec.R, sec.G, sec.B);
                    double shift = ctx.ReducedMotion ? 0.5 : (0.5 + 0.45 * Math.Sin(time * 2.0 * spd));
                    var lgb = new LinearGradientBrush { StartPoint = new Point(0, 0.3), EndPoint = new Point(1, 0.7) };
                    lgb.GradientStops.Add(new GradientStop(cA, 0.0));
                    lgb.GradientStops.Add(new GradientStop(cB, shift));
                    lgb.GradientStops.Add(new GradientStop(cC, 1.0));
                    lgb.Freeze();
                    textBrush = lgb;
                }
                else
                {
                    textBrush = LyricTypographyEngine.GetFrozenBrush(rel < 0 ? sec : ink, op);
                }

                var blk = LyricLayoutEngine.MeasureAndFitBlock(
                    cues[i].Text, face, reqFs, minReadable, textBrush,
                    maxW, safeArea.Bounds.Height * (isHot ? 0.50 : 0.28),
                    TextAlignment.Center, dpi, safeArea, !isMutable);

                blk.Priority = i == focusIdx ? 1 : 2;
                blk.IsActive = isHot;
                blk.SourceIndex = i;
                blk.RenderedBounds = new Rect((width - blk.MeasuredWidth) * 0.5, height * 0.5 + rel * minGap - blk.MeasuredHeight * 0.5, blk.MeasuredWidth, blk.MeasuredHeight);
                if (i == focusIdx) focusSlot = blocks.Count;
                blocks.Add(blk);
                hotFlags.Add(isHot);
                opsList.Add(op);
            }

            if (blocks.Count == 0) return;
            if (focusSlot < 0) focusSlot = 0;

            LyricCollisionResolver.ResolveVerticalStack(blocks, focusSlot, height * 0.5, safeArea, minGap);
            ctx.Diagnostics.VisualFocusIndex = focusIdx;
            ctx.Diagnostics.SemanticWordIndex = actual;
            ctx.Diagnostics.ReleaseProgress = relProg;

            for (int bi = 0; bi < blocks.Count; bi++)
            {
                var blk = blocks[bi];
                if (!blk.Visible) continue;
                bool isHot = hotFlags[bi];
                double flowX = (!ctx.ReducedMotion && isHot) ? Math.Sin(time * 2.2 * spd) * 4.5 * typo.MotionIntensity : 0;
                double drawLeft = LyricMotionMath.Clamp(width * 0.5 + flowX - blk.Formatted.MaxTextWidth * 0.5, safeArea.Bounds.Left - (blk.Formatted.MaxTextWidth - blk.MeasuredWidth) * 0.5, safeArea.Bounds.Right - blk.MeasuredWidth - (blk.Formatted.MaxTextWidth - blk.MeasuredWidth) * 0.5);

                if (isHot && typo.GlowStrength > 0.1)
                {
                    string balancedBody = string.IsNullOrEmpty(blk.BalancedText) ? blk.Text : blk.BalancedText;
                    var wakeFt = LyricTypographyEngine.GetOrCreateFormattedText(
                        balancedBody, face, blk.FontSize,
                        LyricTypographyEngine.GetFrozenBrush(midWave, 0.20 * opsList[bi] * typo.GlowStrength),
                        blk.Formatted.MaxTextWidth, TextAlignment.Center, dpi);
                    dc.DrawText(wakeFt, new Point(drawLeft + flowX * 0.35, blk.RenderedBounds.Top + 2.5));
                }

                dc.DrawText(blk.Formatted, new Point(drawLeft, blk.RenderedBounds.Top));

                var visualBounds = LyricLayoutEngine.ComputeVisualRect(blk.Formatted, new Point(drawLeft, blk.RenderedBounds.Top), 1.0, new Point(0, 0), TextAlignment.Center);
                LyricLayoutEngine.RecordBlock(ctx, blk.Text, blk.Formatted, visualBounds, blk.FontSize, minReadable, 1.0, blk.Priority, isHot, false, safeArea);
                if (isHot)
                {
                    var cue = cues[blk.SourceIndex];
                    ctx.Diagnostics.HasVisualActiveHighlight = true;
                    ctx.Diagnostics.DrawOperationExecuted = true;
                    ctx.Diagnostics.ActiveVisualWordIndex = cue.WordIndexInLine;
                    ctx.Diagnostics.ActiveVisualWordInLineIndex = cue.WordIndexInLine;
                    ctx.Diagnostics.ActiveVisualGlobalCueIndex = blk.SourceIndex;
                    ctx.Diagnostics.ActiveVisualLineIndex = cue.LineIndex;
                    ctx.Diagnostics.ActiveVisualWordText = cue.Text ?? "";
                    ctx.Diagnostics.HighlightedGlyphStart = 0;
                    ctx.Diagnostics.HighlightedGlyphLength = cue.Text != null ? cue.Text.Length : 0;
                    ctx.Diagnostics.CueStartTime = cue.At;
                    ctx.Diagnostics.CueEndTime = cue.End;
                    ctx.Diagnostics.HighlightProgress = double.IsInfinity(cue.End) || cue.End <= cue.At ? 1.0 : LyricMotionMath.Clamp01((time - cue.At) / (cue.End - cue.At));
                    ctx.Diagnostics.ActiveVisualScale = 1.0;
                    ctx.Diagnostics.ActiveVisualOpacity = opsList[bi];
                    ctx.Diagnostics.ActiveVisualColor = midWave;
                    ctx.Diagnostics.RenderedBounds = visualBounds;
                }
            }
        }
    }

    // Style 8: ORBIT — Active center word framed by non-overlapping orbiting words cleanly inside safe ellipse.
    internal sealed class OrbitRenderer : ILyricStyleRenderer
    {
        List<RenderCue> cues = new List<RenderCue>();
        Color accentCol = Color.FromRgb(118, 232, 206);

        public LyricStyleId StyleId { get { return LyricStyleId.Orbit; } }
        public string DisplayName { get { return "Orbit"; } }
        public void SetLyrics(List<Line> lines, LyricTimingKind kind) { cues = LyricCueBuilder.BuildWordCues(lines); }
        public void SetPalette(Color primary, Color secondary, Color accent) { accentCol = accent; }
        public void InvalidateLayout() { }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (cues.Count == 0) return;
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            double time = ctx.MediaTime;

            int visualIdx, actual;
            double relProg;
            LyricCueBuilder.ResolveVisualFocus(cues, time, out visualIdx, out actual, out relProg);
            int centerIdx = Math.Max(0, visualIdx);
            var cueInfo = LyricCueBuilder.ToCueInfo(cues[centerIdx], centerIdx, cues);
            double vis = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
            if (vis <= 0.02) return;

            Color highlight, sec, ink;
            LyricCueBuilder.ResolveColors(ctx, out highlight, out sec, out ink);
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 0.98);
            double minReadable = Math.Max(12.0, baseSize * 0.44);
            var face = LyricTypographyEngine.GetTypeface(typo);

            double rx = Math.Min(safeArea.Bounds.Width * 0.36, 420.0);
            double ry = Math.Min(safeArea.Bounds.Height * 0.32, 215.0);
            double cx = width * 0.5;
            double cy = height * 0.5;

            if (!ctx.IsDesktopOverlay)
                dc.DrawEllipse(null, LyricTypographyEngine.GetFrozenPen(sec, 0.16 * vis, 1.0), new Point(cx, cy), rx, ry);

            var placedRects = new List<Rect>(9);

            // Place active center block first with highest priority
            bool activeSemHot = (actual >= 0) && LyricTimingPolicy.IsCueSemanticallyActive(time, cues[actual].At, cues[actual].End, cues[actual].HasExplicitEnd);
            int hotSlot = activeSemHot ? actual : centerIdx;
            double maxHotW = Math.Max(140.0, rx * 1.46);
            double maxHotH = Math.Max(64.0, ry * 1.12);
            double hotScale = activeSemHot ? typo.ActiveWordScale : 0.86;
            double hotOpacity = activeSemHot ? vis : Math.Min(vis * 0.56, typo.SecondaryOpacity + 0.16);
            Color hotDrawCol = activeSemHot ? highlight : (actual < 0 && time < cues[0].At ? ink : sec);
            var activeBlk = LyricLayoutEngine.MeasureAndFitBlock(
                cues[hotSlot].Text, face, baseSize * hotScale, minReadable,
                LyricTypographyEngine.GetFrozenBrush(hotDrawCol, hotOpacity),
                maxHotW, maxHotH, TextAlignment.Center, dpi, safeArea, true);
            var activeRect = LyricLayoutEngine.ComputeCenteredVisualRect(activeBlk.Formatted, cx, cy, 1.0);
            placedRects.Add(activeRect);

            double phaseShift = 0;
            if (centerIdx + 1 < cues.Count && time >= cues[centerIdx].At)
            {
                double arr = LyricTimingPolicy.FocusTravel(time, cues[centerIdx + 1].At, cues[centerIdx].At, ctx.ReducedMotion, typo.TransitionSoftness / Math.Max(0.45, typo.MotionSpeed));
                phaseShift = -arr;
            }

            int start = Math.Max(0, centerIdx - 3);
            int end = Math.Min(cues.Count - 1, centerIdx + 4);
            double maxOrbitW = Math.Max(85.0, Math.Min(safeArea.Bounds.Width * 0.22, rx * 0.58));

            for (int i = start; i <= end; i++)
            {
                if (i == hotSlot) continue;
                double relSlot = (i - centerIdx) + phaseShift;
                double angle = -Math.PI * 0.5 + relSlot * 0.72;
                double ox = cx + Math.Cos(angle) * rx;
                double oy = cy + Math.Sin(angle) * ry;
                double depth = 0.5 + 0.5 * Math.Sin(angle);
                double scale = 0.54 + 0.28 * depth;
                double op = Math.Max(0.14, (0.28 + 0.42 * depth) * (typo.SecondaryOpacity / 0.45) * vis);
                if (op <= 0.02) continue;

                double orbitMinReadable = Math.Max(11.0, minReadable * 0.88);
                var blk = LyricLayoutEngine.MeasureAndFitBlock(
                    cues[i].Text, face, baseSize * scale, orbitMinReadable,
                    LyricTypographyEngine.GetFrozenBrush(relSlot < 0 ? sec : ink, op),
                    maxOrbitW, Math.Max(24.0, baseSize * scale * 2.2), TextAlignment.Center, dpi, safeArea, true);

                double px = LyricMotionMath.Clamp(ox, safeArea.Bounds.Left + blk.MeasuredWidth * 0.5, safeArea.Bounds.Right - blk.MeasuredWidth * 0.5);
                double py = LyricMotionMath.Clamp(oy, safeArea.Bounds.Top + blk.MeasuredHeight * 0.5, safeArea.Bounds.Bottom - blk.MeasuredHeight * 0.5);
                var candBounds = LyricLayoutEngine.ComputeCenteredVisualRect(blk.Formatted, px, py, 1.0);

                bool collides = false;
                for (int p = 0; p < placedRects.Count; p++)
                {
                    if (LyricCollisionResolver.Intersects(candBounds, placedRects[p], 6.0))
                    {
                        collides = true;
                        break;
                    }
                }
                if (collides) continue;
                placedRects.Add(candBounds);

                dc.DrawText(blk.Formatted, new Point(px - blk.Formatted.MaxTextWidth * 0.5, py - blk.Formatted.Height * 0.5));
                LyricLayoutEngine.RecordBlock(ctx, blk.Text, blk.Formatted, candBounds, blk.FontSize, orbitMinReadable, 1.0, 2, false, false, safeArea);
            }

            dc.DrawText(activeBlk.Formatted, new Point(cx - activeBlk.Formatted.MaxTextWidth * 0.5, cy - activeBlk.Formatted.Height * 0.5));
            LyricLayoutEngine.RecordBlock(ctx, activeBlk.Text, activeBlk.Formatted, activeRect, activeBlk.FontSize, minReadable, 1.0, 1, activeSemHot, false, safeArea);
            ctx.Diagnostics.VisualFocusIndex = centerIdx;
            ctx.Diagnostics.SemanticWordIndex = actual;
            ctx.Diagnostics.ReleaseProgress = relProg;
            if (activeSemHot)
            {
                var cue = cues[hotSlot];
                ctx.Diagnostics.HasVisualActiveHighlight = true;
                ctx.Diagnostics.DrawOperationExecuted = true;
                ctx.Diagnostics.ActiveVisualWordIndex = cue.WordIndexInLine;
                ctx.Diagnostics.ActiveVisualWordInLineIndex = cue.WordIndexInLine;
                ctx.Diagnostics.ActiveVisualGlobalCueIndex = hotSlot;
                ctx.Diagnostics.ActiveVisualLineIndex = cue.LineIndex;
                ctx.Diagnostics.ActiveVisualWordText = cue.Text ?? "";
                ctx.Diagnostics.HighlightedGlyphStart = 0;
                ctx.Diagnostics.HighlightedGlyphLength = cue.Text != null ? cue.Text.Length : 0;
                ctx.Diagnostics.CueStartTime = cue.At;
                ctx.Diagnostics.CueEndTime = cue.End;
                ctx.Diagnostics.HighlightProgress = double.IsInfinity(cue.End) || cue.End <= cue.At ? 1.0 : LyricMotionMath.Clamp01((time - cue.At) / (cue.End - cue.At));
                ctx.Diagnostics.ActiveVisualScale = hotScale;
                ctx.Diagnostics.ActiveVisualOpacity = hotOpacity;
                ctx.Diagnostics.ActiveVisualColor = hotDrawCol;
                ctx.Diagnostics.RenderedBounds = activeRect;
            }
        }
    }

    // Style 9: DIALOGUE — Cinematic dual-sided line cards with dynamic card sizing inside safe bounds.
    // Alternating sides is explicitly a visual layout preference (never fakes speaker detection).
    internal sealed class DialogueRenderer : ILyricStyleRenderer
    {
        List<Line> lines = new List<Line>();
        Color primaryCol = Color.FromRgb(100, 230, 203);
        Color secondaryCol = Color.FromRgb(176, 133, 255);

        public LyricStyleId StyleId { get { return LyricStyleId.Dialogue; } }
        public string DisplayName { get { return "Dialogue"; } }
        public void SetLyrics(List<Line> linesInput, LyricTimingKind kind) { lines = linesInput ?? new List<Line>(); }
        public void SetPalette(Color primary, Color secondary, Color accent) { primaryCol = primary; secondaryCol = secondary; }
        public void InvalidateLayout() { }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (lines.Count == 0) return;
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            double time = ctx.MediaTime;
            int rawIdx = LrcParser.IndexAt(lines, time);
            int activeIdx = Math.Max(0, rawIdx);
            var activeLine = lines[activeIdx];
            if (activeLine.IsSilenceMarker && activeIdx + 1 < lines.Count)
            {
                activeIdx++;
                activeLine = lines[activeIdx];
            }
            if (string.IsNullOrWhiteSpace(activeLine.Text)) return;

            var cueInfo = new LyricCueInfo
            {
                At = activeLine.At,
                ExplicitEnd = activeLine.End,
                HasExplicitEnd = activeLine.HasExplicitEnd,
                NextAt = activeIdx + 1 < lines.Count ? lines[activeIdx + 1].At : double.PositiveInfinity,
                IsLastCue = activeIdx == lines.Count - 1,
                IsLineLevel = true
            };
            double vis = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
            if (vis <= 0.02) return;

            Color highlight, sec, ink;
            LyricCueBuilder.ResolveColors(ctx, out highlight, out sec, out ink);
            bool lightTheme = typo.DialogueLightTheme;

            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 0.86);
            double minReadable = Math.Max(12.5, baseSize * 0.48);
            double cardMaxW = Math.Min(safeArea.Bounds.Width * 0.78, Math.Max(220.0, Math.Min(width * 0.68, 680.0)));
            var face = LyricTypographyEngine.GetTypeface(typo);

            double arrShift = 0;
            if (rawIdx >= 0 && rawIdx + 1 < lines.Count)
            {
                double arr = LyricTimingPolicy.FocusTravel(time, lines[rawIdx + 1].At, lines[rawIdx].At, ctx.ReducedMotion, typo.TransitionSoftness / Math.Max(0.45, typo.MotionSpeed));
                arrShift = -arr;
            }

            int start = Math.Max(0, activeIdx - 2);
            int end = Math.Min(lines.Count - 1, activeIdx + 1);
            var blocks = new List<MeasuredLyricBlock>(4);
            var ops = new List<double>(4);
            var boxWidths = new List<double>(4);
            int activePosInList = -1;
            int diagStart = -1, diagLen = 0, diagSlot = -1;
            bool diagHotWord = false;

            for (int i = start; i <= end; i++)
            {
                var ln = lines[i];
                if (ln.IsSilenceMarker || string.IsNullOrWhiteSpace(ln.Text)) continue;

                double rel = (i - activeIdx) + arrShift;
                bool isActive = (i == ctx.ActiveLineIndex) && LyricTimingPolicy.IsCueSemanticallyActive(time, ln.At, ln.End, ln.HasExplicitEnd);
                double op = isActive ? vis : Math.Max(0.24, (rel < 0 ? 0.46 : 0.40) * vis);
                if (op <= 0.02) continue;

                Color textCol = isActive
                    ? (lightTheme ? Color.FromRgb(22, 24, 32) : Colors.White)
                    : (lightTheme ? Color.FromRgb(54, 58, 72) : ink);

                var cardSafe = new LyricSafeArea
                {
                    Bounds = new Rect(safeArea.Bounds.X, safeArea.Bounds.Y, Math.Max(140.0, cardMaxW - 38.0), safeArea.Bounds.Height),
                    MaxContentWidth = Math.Max(140.0, cardMaxW - 38.0),
                    MaxContentHeight = safeArea.Bounds.Height
                };
                var blk = LyricLayoutEngine.MeasureAndFitBlock(
                    ln.Text.Trim(), face, baseSize, minReadable,
                    LyricTypographyEngine.GetFrozenBrush(textCol, op),
                    cardSafe.MaxContentWidth, safeArea.Bounds.Height * 0.34, TextAlignment.Left, dpi, cardSafe, !isActive || !ln.HasWordTiming);
                int gStart = -1, gLen = 0;
                if (isActive && ln.HasWordTiming)
                    diagHotWord = LyricCueBuilder.AccentWord(blk, ln, ctx.ActiveWordIndex, lightTheme ? Color.FromRgb(16, 76, 108) : highlight, op, out gStart, out gLen);
                else if (isActive)
                {
                    diagHotWord = true;
                    gStart = 0;
                    gLen = (blk.Text ?? "").Length;
                }

                double bw = Math.Min(safeArea.Bounds.Width, Math.Max(140.0, blk.MeasuredWidth + 40.0));
                double bh = blk.MeasuredHeight + 22;
                blk.Priority = i == activeIdx ? 1 : 2;
                blk.IsActive = isActive;
                blk.SourceIndex = i;
                blk.RenderedBounds = new Rect(safeArea.Bounds.Left, height * 0.5 - bh * 0.5, bw, bh);
                if (isActive) { diagStart = gStart; diagLen = gLen; diagSlot = blocks.Count; }
                if (i == activeIdx) activePosInList = blocks.Count;
                blocks.Add(blk);
                ops.Add(op);
                boxWidths.Add(bw);
            }

            if (blocks.Count == 0) return;
            if (activePosInList < 0) activePosInList = 0;

            double cardGap = 14.0;
            double shiftPx = arrShift * (blocks[activePosInList].RenderedBounds.Height + cardGap) * 0.45;
            LyricCollisionResolver.ResolveVerticalStack(blocks, activePosInList, height * 0.5 + shiftPx, safeArea, cardGap);
            ctx.Diagnostics.VisualFocusIndex = activeIdx;
            ctx.Diagnostics.SemanticWordIndex = (ctx.ActiveLineIndex >= 0 && ctx.ActiveWordIndex >= 0)
                ? LyricCueBuilder.ComputeGlobalCueIndex(lines, ctx.ActiveLineIndex, ctx.ActiveWordIndex) : -1;
            ctx.Diagnostics.ReleaseProgress = ctx.ReleaseProgress;

            for (int k = 0; k < blocks.Count; k++)
            {
                var blk = blocks[k];
                if (!blk.Visible) continue;
                int i = blk.SourceIndex;
                bool isActive = blk.IsActive;
                double op = ops[k];
                double boxW = boxWidths[k];
                double boxH = blk.RenderedBounds.Height;
                double boxTop = blk.RenderedBounds.Top;

                bool rightSide = typo.DialogueAlternatingSides && (i % 2 == 1);
                double leftEdge = Math.Max(safeArea.Bounds.Left, width * 0.14);
                double rightEdge = Math.Min(safeArea.Bounds.Right - boxW, width * 0.86 - boxW);
                double x = typo.DialogueAlternatingSides ? (rightSide ? rightEdge : leftEdge) : (width - boxW) * 0.5;
                x = LyricMotionMath.Clamp(x, safeArea.Bounds.Left, safeArea.Bounds.Right - boxW);

                Color cardBg = lightTheme
                    ? (isActive ? ColorScience.LerpOklab(Colors.White, highlight, 0.22) : Color.FromRgb(236, 238, 244))
                    : (isActive ? ColorScience.LerpOklab(Color.FromRgb(22, 22, 32), highlight, 0.16) : Color.FromRgb(18, 18, 26));
                Color borderCol = isActive ? highlight : sec;

                dc.DrawRoundedRectangle(
                    LyricTypographyEngine.GetFrozenBrush(cardBg, 0.88 * op),
                    LyricTypographyEngine.GetFrozenPen(borderCol, isActive ? 0.62 * op : 0.20 * op, isActive ? 1.35 : 0.9),
                    new Rect(x, boxTop, boxW, boxH), 14, 14);

                Point textPos = new Point(x + 19, boxTop + 11);
                dc.DrawText(blk.Formatted, textPos);
                var cardBounds = new Rect(x, boxTop, boxW, boxH);
                LyricLayoutEngine.RecordBlock(ctx, blk.Text, blk.Formatted, cardBounds, blk.FontSize, minReadable, 1.0, blk.Priority, isActive, false, safeArea);
                if (k == diagSlot && isActive && diagHotWord)
                {
                    var srcLn = lines[i];
                    int winIdx = srcLn.HasWordTiming ? ctx.ActiveWordIndex : 0;
                    string drawnWord = srcLn.HasWordTiming && winIdx >= 0 && winIdx < srcLn.Words.Length
                        ? (srcLn.Words[winIdx].Text ?? "").Trim()
                        : (srcLn.Text ?? "").Trim();
                    ctx.Diagnostics.HasVisualActiveHighlight = true;
                    ctx.Diagnostics.DrawOperationExecuted = true;
                    ctx.Diagnostics.ActiveVisualLineIndex = i;
                    ctx.Diagnostics.ActiveVisualWordIndex = winIdx;
                    ctx.Diagnostics.ActiveVisualWordInLineIndex = winIdx;
                    ctx.Diagnostics.ActiveVisualGlobalCueIndex = LyricCueBuilder.ComputeGlobalCueIndex(lines, i, winIdx);
                    ctx.Diagnostics.ActiveVisualWordText = drawnWord;
                    ctx.Diagnostics.HighlightedGlyphStart = diagStart;
                    ctx.Diagnostics.HighlightedGlyphLength = diagLen;
                    ctx.Diagnostics.CueStartTime = srcLn.HasWordTiming && ctx.ActiveWordIndex >= 0 && ctx.ActiveWordIndex < srcLn.Words.Length ? srcLn.Words[ctx.ActiveWordIndex].At : srcLn.At;
                    ctx.Diagnostics.CueEndTime = srcLn.HasWordTiming && ctx.ActiveWordIndex >= 0 && ctx.ActiveWordIndex < srcLn.Words.Length ? srcLn.Words[ctx.ActiveWordIndex].End : srcLn.End;
                    ctx.Diagnostics.HighlightProgress = ctx.WordProgress > 0 ? ctx.WordProgress : ctx.LineProgress;
                    ctx.Diagnostics.ActiveVisualScale = 1.0;
                    ctx.Diagnostics.ActiveVisualOpacity = op;
                    ctx.Diagnostics.ActiveVisualColor = borderCol;
                    ctx.Diagnostics.RenderedBounds = cardBounds;
                }
            }

            ctx.OutLightCue = new LyricLightCue
            {
                Active = ctx.ActiveLineIndex >= 0 && vis > 0.15,
                AnchorPerimeterT = (typo.DialogueAlternatingSides && (activeIdx % 2 == 1)) ? 0.42 : 0.88,
                PulseStrength = 0.22 * (1.0 - ctx.LineProgress),
                BreathAmount = 0.2 * vis,
                AccentColor = highlight
            };
        }
    }

    // Style 10: ECHO — Crisp high-contrast active text with adaptive low-alpha decorative echoes
    // that step softly away and automatically reduce count/offset on long multi-line words.
    internal sealed class EchoRenderer : ILyricStyleRenderer
    {
        List<RenderCue> cues = new List<RenderCue>();
        Color accentCol = Color.FromRgb(118, 232, 206);

        public LyricStyleId StyleId { get { return LyricStyleId.Echo; } }
        public string DisplayName { get { return "Echo"; } }
        public void SetLyrics(List<Line> lines, LyricTimingKind kind) { cues = LyricCueBuilder.BuildWordCues(lines); }
        public void SetPalette(Color primary, Color secondary, Color accent) { accentCol = accent; }
        public void InvalidateLayout() { }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (cues.Count == 0) return;
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            double time = ctx.MediaTime;

            int visualIdx, actual;
            double relProg;
            LyricCueBuilder.ResolveVisualFocus(cues, time, out visualIdx, out actual, out relProg);
            int focusIdx = Math.Max(0, visualIdx);
            if (actual < 0 && time < cues[0].At) return;

            var cue = cues[focusIdx];
            var cueInfo = LyricCueBuilder.ToCueInfo(cue, focusIdx, cues);
            double vis = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
            if (vis <= 0.02) return;

            Color highlight, sec, ink;
            LyricCueBuilder.ResolveColors(ctx, out highlight, out sec, out ink);
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 1.08);
            double minReadable = Math.Max(13.5, baseSize * 0.46);
            double maxW = Math.Min(safeArea.MaxContentWidth * 0.94, Math.Max(140, width * 0.80));
            var face = LyricTypographyEngine.GetTypeface(typo);

            bool semHot = (actual == focusIdx) && LyricTimingPolicy.IsCueSemanticallyActive(time, cue.At, cue.End, cue.HasExplicitEnd);
            double reqHotSize = baseSize * (semHot ? typo.ActiveWordScale : 0.88);
            double mainOp = semHot ? vis : Math.Min(vis * 0.58, typo.SecondaryOpacity + 0.16);

            var mainBlk = LyricLayoutEngine.MeasureAndFitBlock(
                cue.Text, face, reqHotSize, minReadable,
                LyricTypographyEngine.GetFrozenBrush(semHot ? Colors.White : ink, mainOp),
                maxW, safeArea.Bounds.Height * 0.56, TextAlignment.Center, dpi, safeArea, true);

            double age = Math.Max(0, time - cue.At);
            double ripple = (!semHot || ctx.ReducedMotion) ? 0 : Math.Min(1.0, age * 1.35 * typo.MotionSpeed) * typo.MotionIntensity;
            double bassBoost = (!semHot || !typo.AudioReactivity || ctx.ReducedMotion) ? 0 : ctx.Bass * 8.0;

            // Echo count strictly scales down with wrapped line count so long multi-line words never muddle glyphs
            int echoCount = mainBlk.LineCount >= 3 ? (ctx.ReducedMotion ? 0 : 1) : (mainBlk.LineCount == 2 ? (ctx.ReducedMotion ? 1 : 2) : (ctx.ReducedMotion ? 1 : 3));

            double maxBottomRoom = Math.Max(6.0, safeArea.Bounds.Bottom - (height * 0.5 + mainBlk.MeasuredHeight * 0.5));
            double dyStep = Math.Min(maxBottomRoom / Math.Max(1, echoCount) * 0.85, (mainBlk.LineCount >= 2 ? 12.0 : 10.0) + ripple * 9.0 + bassBoost * 0.35);

            string balancedBody = string.IsNullOrEmpty(mainBlk.BalancedText) ? cue.Text : mainBlk.BalancedText;
            for (int e = echoCount; e >= 1; e--)
            {
                double lineDampen = Math.Min(1.0, 1.5 / Math.Max(1, mainBlk.LineCount));
                double eScale = 1.0 + e * (0.022 + 0.020 * ripple) * lineDampen;
                double baseEchoOp = mainBlk.LineCount >= 3 ? 0.075 : (mainBlk.LineCount == 2 ? (0.14 - e * 0.04) : (0.19 - e * 0.045));
                double eOp = vis * baseEchoOp * (1.0 - 0.30 * ripple) * (semHot ? 1.0 : 0.42);
                if (eOp <= 0.02) continue;

                double dy = e * dyStep;
                Color echoCol = semHot ? ColorScience.LerpOklab(highlight, sec, e / 3.5) : ColorScience.LerpOklab(sec, ink, 0.35);
                var echoFt = LyricTypographyEngine.GetOrCreateFormattedText(
                    balancedBody, face, mainBlk.FontSize,
                    LyricTypographyEngine.GetFrozenBrush(echoCol, eOp),
                    mainBlk.Formatted.MaxTextWidth, TextAlignment.Center, dpi);

                var mat = new Matrix(eScale, 0, 0, eScale, width * 0.5, height * 0.5 + dy);
                var xf = new MatrixTransform(mat);
                xf.Freeze();
                dc.PushTransform(xf);
                dc.DrawText(echoFt, new Point(-echoFt.MaxTextWidth * 0.5, -echoFt.Height * 0.5));
                dc.Pop();

                var decBounds = LyricLayoutEngine.ComputeCenteredVisualRect(echoFt, width * 0.5, height * 0.5 + dy, eScale);
                LyricLayoutEngine.RecordBlock(ctx, cue.Text, echoFt, decBounds, mainBlk.FontSize, minReadable, eScale, 5, false, true, safeArea);
            }

            // Soft dark contrast core behind primary block so echoes never create distracting second glyphs over main text
            if (echoCount > 0)
            {
                dc.DrawEllipse(
                    LyricTypographyEngine.GetRadialGlowBrush(Color.FromRgb(4, 4, 7), 0.72 * vis),
                    null, new Point(width * 0.5, height * 0.5),
                    Math.Min(width * 0.48, mainBlk.MeasuredWidth * 0.62),
                    Math.Min(height * 0.42, mainBlk.MeasuredHeight * 0.74));
            }

            dc.DrawText(mainBlk.Formatted, new Point(width * 0.5 - mainBlk.Formatted.MaxTextWidth * 0.5, height * 0.5 - mainBlk.MeasuredHeight * 0.5));
            var mainBounds = LyricLayoutEngine.ComputeCenteredVisualRect(mainBlk.Formatted, width * 0.5, height * 0.5, 1.0);
            LyricLayoutEngine.RecordBlock(ctx, mainBlk.Text, mainBlk.Formatted, mainBounds, mainBlk.FontSize, minReadable, 1.0, 1, semHot, false, safeArea);
            ctx.Diagnostics.VisualFocusIndex = focusIdx;
            ctx.Diagnostics.SemanticWordIndex = actual;
            ctx.Diagnostics.ReleaseProgress = relProg;
            if (semHot)
            {
                ctx.Diagnostics.HasVisualActiveHighlight = true;
                ctx.Diagnostics.DrawOperationExecuted = true;
                ctx.Diagnostics.ActiveVisualWordIndex = cue.WordIndexInLine;
                ctx.Diagnostics.ActiveVisualWordInLineIndex = cue.WordIndexInLine;
                ctx.Diagnostics.ActiveVisualGlobalCueIndex = focusIdx;
                ctx.Diagnostics.ActiveVisualLineIndex = cue.LineIndex;
                ctx.Diagnostics.ActiveVisualWordText = cue.Text ?? "";
                ctx.Diagnostics.HighlightedGlyphStart = 0;
                ctx.Diagnostics.HighlightedGlyphLength = cue.Text != null ? cue.Text.Length : 0;
                ctx.Diagnostics.CueStartTime = cue.At;
                ctx.Diagnostics.CueEndTime = cue.End;
                ctx.Diagnostics.HighlightProgress = double.IsInfinity(cue.End) || cue.End <= cue.At ? 1.0 : LyricMotionMath.Clamp01((time - cue.At) / (cue.End - cue.At));
                ctx.Diagnostics.ActiveVisualScale = 1.0;
                ctx.Diagnostics.ActiveVisualOpacity = mainOp;
                ctx.Diagnostics.ActiveVisualColor = Colors.White;
                ctx.Diagnostics.RenderedBounds = mainBounds;
            }
        }
    }

    // Style 12: MINIMAL — Pure typography focus: borderless by default, single-line or active+next toggle,
    // strict non-overlapping stack, OLED-clean dark contrast.
    internal sealed class MinimalRenderer : ILyricStyleRenderer
    {
        List<Line> lines = new List<Line>();
        Color accentCol = Color.FromRgb(118, 232, 206);

        public LyricStyleId StyleId { get { return LyricStyleId.Minimal; } }
        public string DisplayName { get { return "Minimal"; } }
        public void SetLyrics(List<Line> linesInput, LyricTimingKind kind) { lines = linesInput ?? new List<Line>(); }
        public void SetPalette(Color primary, Color secondary, Color accent) { accentCol = accent; }
        public void InvalidateLayout() { }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (lines.Count == 0) return;
            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            double time = ctx.MediaTime;
            int idx = ctx.ActiveLineIndex;
            if (idx < 0 || idx >= lines.Count) return;

            var line = lines[idx];
            if (line.IsSilenceMarker || string.IsNullOrWhiteSpace(line.Text)) return;

            var cueInfo = new LyricCueInfo
            {
                At = line.At,
                ExplicitEnd = line.End,
                HasExplicitEnd = line.HasExplicitEnd,
                NextAt = idx + 1 < lines.Count ? lines[idx + 1].At : double.PositiveInfinity,
                IsLastCue = idx == lines.Count - 1,
                IsLineLevel = true
            };
            double vis = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
            if (vis <= 0.02) return;

            bool semActive = LyricTimingPolicy.IsCueSemanticallyActive(time, line.At, line.End, line.HasExplicitEnd);

            Color highlight, sec, ink;
            LyricCueBuilder.ResolveColors(ctx, out highlight, out sec, out ink);
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(width, height, typo, 0.90);
            double minReadable = Math.Max(12.5, baseSize * 0.50);
            var face = LyricTypographyEngine.GetTypeface(typo);
            TextAlignment align = LyricTypographyEngine.ParseAlignment(typo);
            double maxW = Math.Min(safeArea.MaxContentWidth * 0.95, safeArea.Bounds.Width);

            var mainBlk = LyricLayoutEngine.MeasureAndFitBlock(
                line.Text.Trim(), face, baseSize, minReadable,
                LyricTypographyEngine.GetFrozenBrush(semActive ? Colors.White : ink, vis),
                maxW, safeArea.Bounds.Height * 0.55, align, dpi, safeArea, !semActive || !line.HasWordTiming);
            int gStart = -1, gLen = 0;
            bool minHot = false;
            if (semActive && line.HasWordTiming)
                minHot = LyricCueBuilder.AccentWord(mainBlk, line, ctx.ActiveWordIndex, highlight, vis, out gStart, out gLen);
            else if (semActive)
            {
                minHot = true;
                gStart = 0;
                gLen = (mainBlk.Text ?? "").Length;
            }

            MeasuredLyricBlock nextBlk = null;
            if (typo.MinimalShowNextLine && idx + 1 < lines.Count && !lines[idx + 1].IsSilenceMarker && !string.IsNullOrWhiteSpace(lines[idx + 1].Text))
            {
                nextBlk = LyricLayoutEngine.MeasureAndFitBlock(
                    lines[idx + 1].Text.Trim(), face, baseSize * 0.72, Math.Max(11.5, minReadable * 0.85),
                    LyricTypographyEngine.GetFrozenBrush(ink, vis * typo.SecondaryOpacity),
                    maxW, safeArea.Bounds.Height * 0.34, align, dpi, safeArea, true);
            }

            var blocks = new List<MeasuredLyricBlock>(2);
            double gap = 10.0;
            double drawW = mainBlk.Formatted.MaxTextWidth;
            double drawLeft = align == TextAlignment.Left ? safeArea.Bounds.Left : (align == TextAlignment.Right ? safeArea.Bounds.Right - drawW : (width - drawW) * 0.5);
            mainBlk.Priority = 1;
            mainBlk.IsActive = semActive;
            mainBlk.RenderedBounds = new Rect(drawLeft, height * 0.5 - mainBlk.MeasuredHeight * 0.5, drawW, mainBlk.MeasuredHeight);
            blocks.Add(mainBlk);

            if (nextBlk != null)
            {
                double nw = nextBlk.Formatted.MaxTextWidth;
                double nLeft = align == TextAlignment.Left ? safeArea.Bounds.Left : (align == TextAlignment.Right ? safeArea.Bounds.Right - nw : (width - nw) * 0.5);
                nextBlk.Priority = 2;
                nextBlk.IsActive = false;
                nextBlk.RenderedBounds = new Rect(nLeft, mainBlk.RenderedBounds.Bottom + gap, nw, nextBlk.MeasuredHeight);
                blocks.Add(nextBlk);
            }

            LyricCollisionResolver.ResolveVerticalStack(blocks, 0, height * 0.5, safeArea, gap);

            // Show subtle container plate ONLY in desktop overlay when user explicitly enables ShowPlate
            if (ctx.IsDesktopOverlay && typo.ShowPlate)
            {
                double maxBlockW = Math.Max(mainBlk.MeasuredWidth, nextBlk != null && nextBlk.Visible ? nextBlk.MeasuredWidth : 0);
                double blockBottom = (nextBlk != null && nextBlk.Visible) ? nextBlk.RenderedBounds.Bottom : mainBlk.RenderedBounds.Bottom;
                double blockH = blockBottom - mainBlk.RenderedBounds.Top;
                double padX = 22.0;
                double padY = 10.0;
                double anchorX = align == TextAlignment.Left ? safeArea.Bounds.Left : (align == TextAlignment.Right ? safeArea.Bounds.Right : width * 0.5);
                double plateLeft = align == TextAlignment.Left ? anchorX - padX
                    : (align == TextAlignment.Right ? anchorX - maxBlockW - padX : anchorX - maxBlockW * 0.5 - padX);
                plateLeft = Math.Max(4.0, plateLeft);
                double plateW = Math.Min(width - plateLeft - 4.0, maxBlockW + padX * 2.0);
                dc.DrawRoundedRectangle(
                    LyricTypographyEngine.GetFrozenBrush(Color.FromRgb(12, 14, 22), 0.78 * vis),
                    LyricTypographyEngine.GetFrozenPen(highlight, 0.24 * vis, 1.0),
                    new Rect(plateLeft, Math.Max(2.0, mainBlk.RenderedBounds.Top - padY), plateW, blockH + padY * 2.0),
                    14, 14);
            }

            ctx.Diagnostics.VisualFocusIndex = idx;
            ctx.Diagnostics.SemanticWordIndex = (ctx.ActiveLineIndex >= 0 && ctx.ActiveWordIndex >= 0)
                ? LyricCueBuilder.ComputeGlobalCueIndex(lines, ctx.ActiveLineIndex, ctx.ActiveWordIndex) : -1;
            ctx.Diagnostics.ReleaseProgress = ctx.ReleaseProgress;

            for (int bi = 0; bi < blocks.Count; bi++)
            {
                var blk = blocks[bi];
                if (!blk.Visible) continue;
                dc.DrawText(blk.Formatted, new Point(blk.RenderedBounds.X, blk.RenderedBounds.Top));
                var vb = LyricLayoutEngine.ComputeVisualRect(blk.Formatted, new Point(blk.RenderedBounds.X, blk.RenderedBounds.Top), 1.0, new Point(0, 0), align);
                LyricLayoutEngine.RecordBlock(ctx, blk.Text, blk.Formatted, vb, blk.FontSize, minReadable, 1.0, blk.Priority, blk.IsActive, false, safeArea);
                if (blk.IsActive && minHot)
                {
                    int winIdx = line.HasWordTiming ? ctx.ActiveWordIndex : 0;
                    string drawnWord = line.HasWordTiming && winIdx >= 0 && winIdx < line.Words.Length
                        ? (line.Words[winIdx].Text ?? "").Trim()
                        : (line.Text ?? "").Trim();
                    ctx.Diagnostics.HasVisualActiveHighlight = true;
                    ctx.Diagnostics.DrawOperationExecuted = true;
                    ctx.Diagnostics.ActiveVisualLineIndex = idx;
                    ctx.Diagnostics.ActiveVisualWordIndex = winIdx;
                    ctx.Diagnostics.ActiveVisualWordInLineIndex = winIdx;
                    ctx.Diagnostics.ActiveVisualGlobalCueIndex = LyricCueBuilder.ComputeGlobalCueIndex(lines, idx, winIdx);
                    ctx.Diagnostics.ActiveVisualWordText = drawnWord;
                    ctx.Diagnostics.HighlightedGlyphStart = gStart;
                    ctx.Diagnostics.HighlightedGlyphLength = gLen;
                    ctx.Diagnostics.CueStartTime = line.HasWordTiming && ctx.ActiveWordIndex >= 0 && ctx.ActiveWordIndex < line.Words.Length ? line.Words[ctx.ActiveWordIndex].At : line.At;
                    ctx.Diagnostics.CueEndTime = line.HasWordTiming && ctx.ActiveWordIndex >= 0 && ctx.ActiveWordIndex < line.Words.Length ? line.Words[ctx.ActiveWordIndex].End : line.End;
                    ctx.Diagnostics.HighlightProgress = ctx.WordProgress > 0 ? ctx.WordProgress : ctx.LineProgress;
                    ctx.Diagnostics.ActiveVisualScale = 1.0;
                    ctx.Diagnostics.ActiveVisualOpacity = vis;
                    ctx.Diagnostics.ActiveVisualColor = highlight;
                    ctx.Diagnostics.RenderedBounds = vb;
                }
            }
        }
    }
}
