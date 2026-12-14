using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;

namespace Ahenk.UI.LyricsEngine
{
    // Style 3 (Flagship): Cinematic Karaoke
    // Centered / LeftAligned / AlbumSplit / MinimalKaraoke layouts.
    // Preserves zero character-position jitter during word sweep via SetForegroundBrush,
    // strictly enforces half-open [At, End) explicit endings, and prevents multi-line wrapping overlap.
    internal sealed class CinematicRenderer : ILyricStyleRenderer
    {
        sealed class WordSpan
        {
            public double At;
            public double End;
            public bool HasExplicitEnd;
            public bool IsEstimated;
            public int StartChar;
            public int Length;
        }

        sealed class LineEntry
        {
            public Line Source;
            public string Text;
            public string DisplayText;
            public bool NextIsSilenceMarker;
            public WordSpan[] Spans;
            public WordSpan[] DisplaySpans;
            public FormattedText CachedGlyph;
            public Color CachedColor;
            public double CachedSize;
            public double CachedMaxW;
            public TextAlignment CachedAlign;
            public double CachedDpi;
            public string CachedFont;
            public FontWeight CachedWeight;
            public double MeasuredHeight;
        }

        static readonly MotionProfile Profile = MotionProfile.ForStyle(LyricStyleId.Cinematic);

        readonly List<LineEntry> entries = new List<LineEntry>();
        readonly LinearGradientBrush wordSweep = new LinearGradientBrush();
        readonly GradientStop sweepFront = new GradientStop();
        readonly GradientStop sweepTail = new GradientStop();

        Color accentCol = Color.FromRgb(118, 232, 206);
        Color secondaryCol = Colors.MediumPurple;

        public LyricStyleId StyleId { get { return LyricStyleId.Cinematic; } }
        public string DisplayName { get { return "Cinematic Karaoke"; } }

        public CinematicRenderer()
        {
            wordSweep.StartPoint = new Point(0, 0.5);
            wordSweep.EndPoint = new Point(1, 0.5);
            sweepFront.Color = Color.FromRgb(118, 232, 206);
            sweepTail.Color = Color.FromRgb(186, 182, 198);
            wordSweep.GradientStops.Add(sweepFront);
            wordSweep.GradientStops.Add(sweepTail);
        }

        public void SetPalette(Color primary, Color secondary, Color accent)
        {
            accentCol = accent;
            secondaryCol = secondary;
        }

        public void InvalidateLayout()
        {
            for (int i = 0; i < entries.Count; i++)
                entries[i].CachedGlyph = null;
        }

        public void SetLyrics(List<Line> lines, LyricTimingKind kind)
        {
            entries.Clear();
            if (lines == null) return;

            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line == null) continue;
                if (line.IsSilenceMarker || string.IsNullOrWhiteSpace(line.Text))
                {
                    if (entries.Count > 0)
                        entries[entries.Count - 1].NextIsSilenceMarker = true;
                    continue;
                }

                string text = (line.Text ?? "").Trim();
                var spans = BuildWordSpans(line, text);
                entries.Add(new LineEntry
                {
                    Source = line,
                    Text = text,
                    DisplayText = text,
                    Spans = spans,
                    DisplaySpans = spans
                });
            }
        }

        static WordSpan[] BuildWordSpans(Line line, string fullText)
        {
            if (!line.HasWordTiming) return new WordSpan[0];
            var list = new List<WordSpan>();
            int cursor = 0;
            for (int i = 0; i < line.Words.Length; i++)
            {
                string raw = line.Words[i].Text ?? "";
                string trimmed = raw.Trim();
                if (trimmed.Length == 0) continue;

                int found = fullText.IndexOf(trimmed, cursor, StringComparison.Ordinal);
                if (found < 0) found = cursor;
                int len = Math.Min(trimmed.Length, Math.Max(0, fullText.Length - found));
                double end = i + 1 < line.Words.Length ? line.Words[i + 1].At : line.End;
                bool hasExp = i + 1 < line.Words.Length ? true : (line.Words[i].HasPlaybackEnd || line.Words[i].HasExplicitEnd || line.HasExplicitEnd);
                if ((line.Words[i].HasPlaybackEnd || line.Words[i].HasExplicitEnd) && !double.IsInfinity(line.Words[i].End))
                    end = Math.Min(end, line.Words[i].End);

                list.Add(new WordSpan
                {
                    At = line.Words[i].At,
                    End = end,
                    HasExplicitEnd = hasExp,
                    IsEstimated = line.Words[i].IsEstimated,
                    StartChar = found,
                    Length = len
                });
                cursor = Math.Min(fullText.Length, found + len);
            }
            return list.ToArray();
        }

        int IndexAt(double time)
        {
            int lo = 0, hi = entries.Count;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (entries[mid].Source.At <= time) lo = mid + 1;
                else hi = mid;
            }
            return lo - 1;
        }

        FormattedText GetMutableActiveGlyph(LineEntry entry, Typeface face, double baseSize, double minReadable, double maxW, double maxH, TextAlignment align, double dpi, Color baseWaitingCol)
        {
            int len = LyricTypographyEngine.GraphemeLength(entry.Text);
            double cf = len <= 30 ? 1.0 : Math.Max(0.56, 1.0 - (len - 30) * 0.009);
            double fontSize = Math.Max(minReadable, baseSize * cf);
            string fam = face.FontFamily.Source;
            FontWeight wt = face.Weight;

            bool needsRebuild = entry.CachedGlyph == null
                || Math.Abs(entry.CachedSize - fontSize) > 0.2
                || Math.Abs(entry.CachedMaxW - maxW) > 1.0
                || entry.CachedAlign != align
                || Math.Abs(entry.CachedDpi - dpi) > 0.01
                || entry.CachedColor != baseWaitingCol
                || entry.CachedFont != fam
                || entry.CachedWeight != wt;

            if (needsRebuild)
            {
                var brush = LyricTypographyEngine.GetFrozenBrush(baseWaitingCol, 1.0);
                string renderText = entry.Text;
                var ft = LyricTypographyEngine.BuildMutableFormattedText(renderText, face, fontSize, brush, maxW, align, dpi);
                int g = 0;
                while ((ft.Width > maxW + 0.5 || (maxH > 0 && ft.Height > maxH)) && fontSize > minReadable + 0.25 && g++ < 8)
                {
                    fontSize = Math.Max(minReadable, fontSize * 0.88);
                    ft = LyricTypographyEngine.BuildMutableFormattedText(renderText, face, fontSize, brush, maxW, align, dpi);
                }
                if (ft.Height > fontSize * 1.65 && entry.Text.IndexOf('\n') < 0)
                {
                    string balanced = LyricLayoutEngine.BalanceTextWrapping(entry.Text, face, fontSize, maxW, dpi);
                    if (!string.Equals(balanced, entry.Text, StringComparison.Ordinal))
                    {
                        renderText = balanced;
                        ft = LyricTypographyEngine.BuildMutableFormattedText(renderText, face, fontSize, brush, maxW, align, dpi);
                    }
                }
                entry.DisplayText = renderText;
                entry.DisplaySpans = RemapWordSpans(entry.Text, renderText, entry.Spans);
                entry.CachedGlyph = ft;
                entry.CachedSize = fontSize;
                entry.CachedMaxW = maxW;
                entry.CachedAlign = align;
                entry.CachedDpi = dpi;
                entry.CachedColor = baseWaitingCol;
                entry.CachedFont = fam;
                entry.CachedWeight = wt;
                entry.MeasuredHeight = ft.Height;
            }
            return entry.CachedGlyph;
        }

        static WordSpan[] RemapWordSpans(string orig, string balanced, WordSpan[] srcSpans)
        {
            if (srcSpans == null || srcSpans.Length == 0 || string.Equals(orig, balanced, StringComparison.Ordinal))
                return srcSpans;
            int[] map = new int[orig.Length + 1];
            int oi = 0, bi = 0;
            while (oi < orig.Length && bi < balanced.Length)
            {
                if (balanced[bi] == '\n' && orig[oi] != '\n')
                {
                    bi++;
                    continue;
                }
                map[oi++] = bi++;
            }
            while (oi <= orig.Length)
            {
                map[oi++] = bi;
            }

            var mapped = new WordSpan[srcSpans.Length];
            for (int i = 0; i < srcSpans.Length; i++)
            {
                var s = srcSpans[i];
                int sOrig = Math.Max(0, Math.Min(orig.Length, s.StartChar));
                int eOrig = Math.Max(sOrig, Math.Min(orig.Length, s.StartChar + s.Length));
                int sBal = map[sOrig];
                int eBal = map[eOrig];
                mapped[i] = new WordSpan
                {
                    At = s.At,
                    End = s.End,
                    HasExplicitEnd = s.HasExplicitEnd,
                    IsEstimated = s.IsEstimated,
                    StartChar = sBal,
                    Length = Math.Max(0, eBal - sBal)
                };
            }
            return mapped;
        }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx)
        {
            if (entries.Count == 0) return;

            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var safeArea = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            string layoutMode = typo.CinematicLayout ?? "Centered";
            bool minimalMode = string.Equals(layoutMode, "MinimalKaraoke", StringComparison.OrdinalIgnoreCase);
            bool splitMode = string.Equals(layoutMode, "AlbumSplit", StringComparison.OrdinalIgnoreCase) && !ctx.IsDesktopOverlay;
            bool leftMode = string.Equals(layoutMode, "LeftAligned", StringComparison.OrdinalIgnoreCase);

            TextAlignment align = leftMode || splitMode ? TextAlignment.Left : LyricTypographyEngine.ParseAlignment(typo);
            double contentLeft = safeArea.Bounds.Left;
            double contentW = safeArea.Bounds.Width;

            if (splitMode && ctx.CoverArt != null && width > height * 1.15)
            {
                double side = Math.Min(safeArea.Bounds.Height * 0.55, safeArea.Bounds.Width * 0.30);
                double coverX = safeArea.Bounds.Left;
                double coverY = (height - side) * 0.5;
                dc.DrawImage(ctx.CoverArt, new Rect(coverX, coverY, side, side));
                contentLeft = coverX + side + width * 0.04;
                contentW = Math.Max(140.0, safeArea.Bounds.Right - contentLeft);
            }

            double maxW = Math.Min(contentW, safeArea.IsUltrawide ? Math.Min(contentW, height * 1.9) : contentW * (ctx.IsDesktopOverlay ? 0.96 : 0.92));

            Color highlight, secCol, ink;
            LyricCueBuilder.ResolveColors(ctx, out highlight, out secCol, out ink);

            double time = ctx.MediaTime;
            int actual = IndexAt(time);
            int focusIdx = Math.Max(0, actual);
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;
            double baseSize = LyricTypographyEngine.ComputeResponsiveBaseSize(contentW, height, typo, 0.94);
            double minReadable = Math.Max(13.0, baseSize * 0.48);
            double lineSpacing = Math.Max(14.0, Math.Min(height * 0.06, baseSize * 0.45 * typo.LineSpacing));
            var face = LyricTypographyEngine.GetTypeface(typo);

            int range = minimalMode ? 1 : 2;
            int start = Math.Max(0, focusIdx - range);
            int last = Math.Min(entries.Count - 1, focusIdx + range);

            Color waitColor = Color.FromRgb(186, 182, 200);
            for (int i = start; i <= last; i++)
                GetMutableActiveGlyph(entries[i], face, baseSize, minReadable, maxW, safeArea.Bounds.Height * 0.46, align, dpi, waitColor);

            int policyIdx = actual >= 0 ? actual : 0;
            var cueInfo = new LyricCueInfo
            {
                At = entries[policyIdx].Source.At,
                ExplicitEnd = entries[policyIdx].Source.End,
                HasExplicitEnd = entries[policyIdx].Source.HasExplicitEnd,
                NextAt = policyIdx + 1 < entries.Count ? entries[policyIdx + 1].Source.At : double.PositiveInfinity,
                NextIsSilenceMarker = entries[policyIdx].NextIsSilenceMarker,
                IsLastCue = policyIdx == entries.Count - 1,
                IsLineLevel = true
            };
            double instrumentalFade = LyricTimingPolicy.ComputeCueVisibility(time, cueInfo);
            if (instrumentalFade <= 0.015) return;

            double spd = LyricMotionMath.Clamp(typo.MotionSpeed, 0.45, 2.0);
            double cameraShift = 0;
            double handoff = 0;
            if (!ctx.ReducedMotion && actual < 0)
            {
                double firstArrival = LyricTimingPolicy.ComputeArrivalProgress(time, entries[0].Source.At, double.NaN, ctx.ReducedMotion, typo.TransitionSoftness / spd);
                cameraShift = Math.Min(height * 0.10, (entries[0].MeasuredHeight + lineSpacing) * 0.55) * (1.0 - firstArrival);
            }
            else if (!ctx.ReducedMotion && actual >= 0 && actual + 1 < entries.Count)
            {
                double nextArrival = LyricTimingPolicy.FocusTravel(time, entries[actual + 1].Source.At, entries[actual].Source.At, ctx.ReducedMotion, typo.TransitionSoftness / spd);
                handoff = LyricMotionMath.SmoothStep(nextArrival);
                cameraShift = -HandoffDistance(entries[actual].MeasuredHeight, entries[actual + 1].MeasuredHeight, lineSpacing, handoff);
            }

            double breathDrift = ctx.ReducedMotion ? 0 : Math.Sin(time * 0.45 * spd) * 2.5 * typo.CameraMovement * typo.DepthIntensity;

            var layoutBlocks = new List<MeasuredLyricBlock>(5);
            var activeFlags = new List<bool>(5);
            var opacities = new List<double>(5);
            int focusBlockSlot = -1;

            double drawXBase = align == TextAlignment.Left
                ? contentLeft
                : (align == TextAlignment.Right ? contentLeft + contentW - maxW : contentLeft + (contentW - maxW) * 0.5);

            for (int i = start; i <= last; i++)
            {
                var entry = entries[i];
                int rel = i - focusIdx;
                bool isCurrent = i == actual && LyricTimingPolicy.IsCueSemanticallyActive(time, entry.Source.At, entry.Source.End, entry.Source.HasExplicitEnd);
                int absRel = Math.Abs(rel);
                double opacity = isCurrent
                    ? instrumentalFade
                    : (absRel == 0 ? Math.Max(0.28, instrumentalFade * 0.65)
                        : (absRel == 1 ? typo.SecondaryOpacity : typo.SecondaryOpacity * 0.42) * (actual < 0 ? instrumentalFade : Math.Max(0.25, instrumentalFade)));
                if (opacity <= 0.02) continue;

                double scale = isCurrent
                    ? (1.0 + (typo.AudioReactivity && !ctx.ReducedMotion ? ctx.AudioLevel * 0.02 * typo.MotionIntensity : 0))
                    : (absRel == 1 ? 0.88 : 0.74);
                if (handoff > 0)
                {
                    int nextDistance = Math.Abs(rel - 1);
                    scale = LyricMotionMath.Lerp(scale, nextDistance == 0 ? 1 : nextDistance == 1 ? .88 : .74, handoff);
                    // The next line comes into focus, but its karaoke fill still starts at the cue.
                    double target = nextDistance == 0 ? .82 : nextDistance == 1 ? typo.SecondaryOpacity : typo.SecondaryOpacity * .42;
                    if (!isCurrent)
                        opacity = LyricMotionMath.Lerp(opacity, Math.Min(.62, target) * instrumentalFade, handoff);
                }

                var ft = entry.CachedGlyph;
                double wVis = Math.Max(1.0, ft.WidthIncludingTrailingWhitespace) * scale;
                double hVis = Math.Max(1.0, ft.Height) * scale;

                var blk = new MeasuredLyricBlock
                {
                    Text = entry.Text,
                    MeasuredWidth = wVis,
                    MeasuredHeight = hVis,
                    RenderedBounds = new Rect(drawXBase, height * 0.5 - hVis * 0.5, maxW, hVis),
                    Baseline = ft.Baseline,
                    Scale = scale,
                    LineCount = Math.Max(1, (int)Math.Round(ft.Height / Math.Max(10.0, entry.CachedSize * 1.24))),
                    Padding = 4.0,
                    SafeBounds = safeArea.Bounds,
                    Priority = i == focusIdx ? 1 : (absRel == 1 ? 2 : 3),
                    IsActive = isCurrent,
                    FontSize = entry.CachedSize,
                    MinReadableSize = minReadable,
                    Visible = true,
                    Formatted = ft,
                    SourceIndex = i
                };
                if (i == focusIdx) focusBlockSlot = layoutBlocks.Count;
                layoutBlocks.Add(blk);
                activeFlags.Add(isCurrent);
                opacities.Add(opacity);
            }

            if (layoutBlocks.Count == 0) return;
            if (focusBlockSlot < 0) focusBlockSlot = 0;

            double pivotY = LyricMotionMath.Clamp(height * 0.5 + cameraShift + breathDrift,
                safeArea.Bounds.Top + layoutBlocks[focusBlockSlot].MeasuredHeight * 0.5,
                safeArea.Bounds.Bottom - layoutBlocks[focusBlockSlot].MeasuredHeight * 0.5);

            LyricCollisionResolver.ResolveVerticalStack(layoutBlocks, focusBlockSlot, pivotY, safeArea, lineSpacing);

            ctx.Diagnostics.VisualFocusIndex = focusIdx;
            ctx.Diagnostics.SemanticWordIndex = (ctx.ActiveLineIndex >= 0 && ctx.ActiveWordIndex >= 0)
                ? LyricCueBuilder.ComputeGlobalCueIndex(ctx.Lines, ctx.ActiveLineIndex, ctx.ActiveWordIndex) : -1;
            ctx.Diagnostics.ReleaseProgress = ctx.ReleaseProgress;

            for (int bi = 0; bi < layoutBlocks.Count; bi++)
            {
                var blk = layoutBlocks[bi];
                if (!blk.Visible) continue;
                var entry = entries[blk.SourceIndex];
                bool isCurrent = activeFlags[bi];
                double opacity = opacities[bi];
                double yCenter = blk.RenderedBounds.Top + blk.RenderedBounds.Height * 0.5;
                double scale = blk.Scale;

                double pivX = align == TextAlignment.Left ? contentLeft : (align == TextAlignment.Right ? contentLeft + contentW : contentLeft + contentW * 0.5);

                int hlWord = -1, hlStart = -1, hlLen = 0;
                double hlFrac = 0, hlStartAt = entry.Source.At, hlEndAt = entry.Source.End;
                bool hlActive = false;
                if (isCurrent)
                {
                    hlActive = ApplyWordHighlight(entry, time, highlight, waitColor, ink, opacity, out hlWord, out hlStart, out hlLen, out hlFrac, out hlStartAt, out hlEndAt);

                    if (typo.GlowStrength > 0.05 && !ctx.ReducedMotion)
                    {
                        var glowFt = LyricTypographyEngine.GetOrCreateFormattedText(
                            entry.DisplayText ?? entry.Text, face, entry.CachedSize,
                            LyricTypographyEngine.GetFrozenBrush(highlight, 0.22 * typo.GlowStrength * opacity),
                            maxW, align, dpi);
                        PushScaledAt(dc, glowFt, drawXBase, yCenter - entry.MeasuredHeight * 0.5 + 1.5, pivX, yCenter, scale * 1.008);
                    }

                    PushScaledAt(dc, entry.CachedGlyph, drawXBase, yCenter - entry.MeasuredHeight * 0.5, pivX, yCenter, scale);
                }
                else
                {
                    var dimFt = LyricTypographyEngine.GetOrCreateFormattedText(
                        entry.DisplayText ?? entry.Text, face, entry.CachedSize,
                        LyricTypographyEngine.GetFrozenBrush(ink, opacity),
                        maxW, align, dpi);
                    PushScaledAt(dc, dimFt, drawXBase, yCenter - dimFt.Height * 0.5, pivX, yCenter, scale);
                }

                var visualBounds = LyricLayoutEngine.ComputeVisualRect(entry.CachedGlyph, new Point(drawXBase, yCenter - entry.MeasuredHeight * 0.5), scale, new Point(pivX, yCenter), align);
                LyricLayoutEngine.RecordBlock(ctx, entry.Text, entry.CachedGlyph, visualBounds, entry.CachedSize, minReadable, scale, blk.Priority, isCurrent, false, safeArea);
                if (isCurrent && hlActive)
                {
                    int srcLineIdx = ctx.Lines != null ? ctx.Lines.IndexOf(entry.Source) : blk.SourceIndex;
                    if (srcLineIdx < 0) srcLineIdx = blk.SourceIndex;
                    string drawnWord = hlLen > 0 && hlStart >= 0 && hlStart + hlLen <= (entry.DisplayText ?? entry.Text ?? "").Length
                        ? (entry.DisplayText ?? entry.Text).Substring(hlStart, hlLen).Trim()
                        : (entry.Source.HasWordTiming && hlWord >= 0 && hlWord < entry.Source.Words.Length ? (entry.Source.Words[hlWord].Text ?? "").Trim() : entry.Text);
                    ctx.Diagnostics.HasVisualActiveHighlight = true;
                    ctx.Diagnostics.DrawOperationExecuted = true;
                    ctx.Diagnostics.ActiveVisualLineIndex = srcLineIdx;
                    ctx.Diagnostics.ActiveVisualWordIndex = hlWord;
                    ctx.Diagnostics.ActiveVisualWordInLineIndex = hlWord;
                    ctx.Diagnostics.ActiveVisualGlobalCueIndex = LyricCueBuilder.ComputeGlobalCueIndex(ctx.Lines, srcLineIdx, hlWord);
                    ctx.Diagnostics.ActiveVisualWordText = drawnWord ?? "";
                    ctx.Diagnostics.HighlightedGlyphStart = hlStart;
                    ctx.Diagnostics.HighlightedGlyphLength = hlLen;
                    ctx.Diagnostics.CueStartTime = hlStartAt;
                    ctx.Diagnostics.CueEndTime = hlEndAt;
                    ctx.Diagnostics.HighlightProgress = hlFrac;
                    ctx.Diagnostics.ActiveVisualScale = scale;
                    ctx.Diagnostics.ActiveVisualOpacity = opacity;
                    ctx.Diagnostics.ActiveVisualColor = highlight;
                    ctx.Diagnostics.RenderedBounds = visualBounds;
                }
            }

            ctx.OutLightCue = new LyricLightCue
            {
                Active = actual >= 0 && instrumentalFade > 0.15,
                AnchorPerimeterT = 0.656,
                PulseStrength = actual >= 0 ? Math.Max(0.05, 0.30 * (1.0 - ctx.LineProgress)) : 0,
                BreathAmount = 0.25 * instrumentalFade,
                AccentColor = highlight
            };
        }

        internal static double HandoffDistance(double currentHeight, double nextHeight, double gap, double progress)
        {
            return progress * (.5 * (currentHeight * (1 - .12 * progress) + nextHeight * (.88 + .12 * progress)) + gap);
        }

        static void PushScaledAt(DrawingContext dc, FormattedText ft, double drawX, double drawY, double pivotX, double pivotY, double scale)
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

        bool ApplyWordHighlight(LineEntry entry, double time, Color highlight, Color waiting, Color activeLineInk, double op,
            out int activeWordOut, out int startOut, out int lenOut, out double fracOut, out double startAtOut, out double endAtOut)
        {
            activeWordOut = -1;
            startOut = -1;
            lenOut = 0;
            fracOut = 0;
            startAtOut = entry.Source.At;
            endAtOut = entry.Source.End;

            string body = entry.DisplayText ?? entry.Text ?? "";
            int len = body.Length;
            if (len == 0) return false;

            var sungBrush = LyricTypographyEngine.GetFrozenBrush(highlight, op);
            var waitBrush = LyricTypographyEngine.GetFrozenBrush(waiting, op * 0.92);
            var spans = entry.DisplaySpans ?? entry.Spans;

            if (spans == null || spans.Length == 0)
            {
                entry.CachedGlyph.SetForegroundBrush(LyricTypographyEngine.GetFrozenBrush(activeLineInk, op), 0, len);
                activeWordOut = 0;
                startOut = 0;
                lenOut = len;
                fracOut = 1.0;
                return true;
            }

            entry.CachedGlyph.SetForegroundBrush(waitBrush, 0, len);

            int activeWord = -1;
            for (int i = spans.Length - 1; i >= 0; i--)
            {
                if (spans[i].At <= time)
                {
                    activeWord = i;
                    break;
                }
            }

            if (activeWord < 0) return false;

            if (activeWord > 0)
            {
                int sungEnd = spans[activeWord - 1].StartChar + spans[activeWord - 1].Length;
                if (sungEnd > 0)
                    entry.CachedGlyph.SetForegroundBrush(sungBrush, 0, Math.Min(len, sungEnd));
            }

            var current = spans[activeWord];
            bool curSemActive = LyricTimingPolicy.IsCueSemanticallyActive(time, current.At, current.End, current.HasExplicitEnd);
            if (!curSemActive)
            {
                // Explicit end elapsed before next word: show already-sung words softly without sweeping current gap as active!
                int upTo = Math.Min(len, current.StartChar + current.Length);
                if (upTo > 0)
                    entry.CachedGlyph.SetForegroundBrush(sungBrush, 0, upTo);
                return false;
            }

            double end = double.IsInfinity(current.End) ? current.At + 0.45 : current.End;
            double fraction = LyricMotionMath.Clamp01((time - current.At) / Math.Max(0.04, end - current.At));

            sweepFront.Color = Color.FromArgb((byte)Math.Round(255 * op), highlight.R, highlight.G, highlight.B);
            sweepTail.Color = Color.FromArgb((byte)Math.Round(235 * op), waiting.R, waiting.G, waiting.B);
            sweepFront.Offset = Math.Max(0, fraction - 0.08);
            sweepTail.Offset = Math.Min(1, fraction + 0.08);

            if (current.Length > 0)
                entry.CachedGlyph.SetForegroundBrush(wordSweep, current.StartChar, current.Length);

            activeWordOut = activeWord;
            startOut = current.StartChar;
            lenOut = current.Length;
            fracOut = fraction;
            startAtOut = current.At;
            endAtOut = end;
            return true;
        }
    }
}
