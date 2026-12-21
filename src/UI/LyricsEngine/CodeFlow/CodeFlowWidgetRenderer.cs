using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Ahenk.UI.LyricsEngine.CodeFlow
{
    // Renders premium interactive IDE storytelling overlays (SearchPanel, Autocomplete,
    // InlineDiagnostic, FindAndReplace, MemoryInspector, TerminalOutput) deterministically
    // at mediaTime using cached labels, responsive 1080p-grade typography, and collision-free
    // placement against both the active lyric line and album card.
    internal static class CodeFlowWidgetRenderer
    {
        const double EdgeMargin = 14.0;

        public static Rect RenderActiveWidget(
            DrawingContext dc,
            Rect ideContentRect,
            Rect activeLineScreenRect,
            Point cursorScreenPos,
            Rect albumCardScreenRect,
            CodeFlowStoryEvent ev,
            double mediaTime,
            double fontSize,
            Typeface monoFace,
            CodeFlowThemePalette theme,
            CodeFlowPerformanceCache perfCache,
            double dpi,
            bool isMinimalExperience,
            double panelScale)
        {
            if (dc == null || ev == null || isMinimalExperience || theme == null
                || ideContentRect.Width < 180 || ideContentRect.Height < 140)
            {
                return Rect.Empty;
            }

            double openDelay = Math.Max(0.0, ev.OpenDelaySec);
            double elapsed = mediaTime - (ev.StartTime + openDelay);
            if (elapsed < 0.0)
                return Rect.Empty;

            double activeDur = Math.Max(0.25, ev.EndTime - (ev.StartTime + openDelay));
            double progress = Clamp01(elapsed / activeDur);
            double enterT = Clamp01(elapsed / 0.22);
            double exitT = Clamp01((ev.EndTime - mediaTime) / 0.24);
            double alpha = Math.Min(EaseOutCubic(enterT), exitT);
            if (alpha <= 0.02)
                return Rect.Empty;

            double settleY = (1.0 - EaseOutCubic(enterT)) * 8.0;
            double vpFactor = Clamp(ideContentRect.Width / 1450.0, 0.66, 1.12);
            double pScale = panelScale > 0.05 ? panelScale : 1.0;
            double scale = Clamp(pScale * vpFactor, 0.60, 1.45);
            if (monoFace == null)
            {
                monoFace = perfCache != null
                    ? perfCache.GetMonospaceTypeface("Medium")
                    : new Typeface(new FontFamily("Cascadia Code, Consolas, Courier New"), FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
            }

            switch (ev.Kind)
            {
                case CodeFlowWidgetKind.SearchPanel:
                    return DrawSearchPanelCore(dc, ideContentRect, activeLineScreenRect, albumCardScreenRect, ev, progress, alpha, settleY, scale, fontSize, monoFace, theme, perfCache, dpi);
                case CodeFlowWidgetKind.Autocomplete:
                    return DrawAutocompleteCore(dc, ideContentRect, activeLineScreenRect, cursorScreenPos, albumCardScreenRect, ev, progress, alpha, settleY, scale, fontSize, monoFace, theme, perfCache, dpi);
                case CodeFlowWidgetKind.InlineDiagnostic:
                    return DrawInlineDiagnosticCore(dc, ideContentRect, activeLineScreenRect, albumCardScreenRect, ev, alpha, settleY, scale, fontSize, monoFace, theme, perfCache, dpi);
                case CodeFlowWidgetKind.FindAndReplace:
                    return DrawFindAndReplaceCore(dc, ideContentRect, activeLineScreenRect, albumCardScreenRect, ev, progress, alpha, settleY, scale, fontSize, monoFace, theme, perfCache, dpi);
                case CodeFlowWidgetKind.MemoryInspector:
                    return DrawMemoryInspectorCore(dc, ideContentRect, activeLineScreenRect, albumCardScreenRect, ev, mediaTime, alpha, settleY, scale, fontSize, monoFace, theme, perfCache, dpi);
                case CodeFlowWidgetKind.TerminalOutput:
                    return DrawTerminalBarCore(dc, ideContentRect, activeLineScreenRect, albumCardScreenRect, ev, mediaTime, progress, alpha, settleY, scale, fontSize, monoFace, theme, perfCache, dpi);
                default:
                    return Rect.Empty;
            }
        }

        // Preserved public static helper for companion views / tests.
        public static void DrawMemoryInspector(
            DrawingContext dc, Rect editorRect, Rect activeLineRect, CodeFlowStoryEvent ev,
            double mediaTime, double alpha, double fontSize, Typeface monoFace, CodeFlowThemePalette theme, double dpi)
        {
            if (dc == null || ev == null || theme == null || alpha <= 0.02) return;
            double scale = Clamp(editorRect.Width / 1450.0, 0.66, 1.12);
            DrawMemoryInspectorCore(dc, editorRect, activeLineRect, Rect.Empty, ev, mediaTime, alpha, 0.0, scale, fontSize, monoFace, theme, null, dpi);
        }

        // Preserved public static helper for companion views / tests.
        public static void DrawTerminalBar(
            DrawingContext dc, Rect editorRect, CodeFlowStoryEvent ev,
            double progress, double alpha, double fontSize, Typeface monoFace, CodeFlowThemePalette theme, double dpi)
        {
            if (dc == null || ev == null || theme == null || alpha <= 0.02) return;
            double scale = Clamp(editorRect.Width / 1450.0, 0.66, 1.12);
            DrawTerminalBarCore(dc, editorRect, Rect.Empty, Rect.Empty, ev, 0.0, progress, alpha, 0.0, scale, fontSize, monoFace, theme, null, dpi);
        }

        static Rect DrawSearchPanelCore(
            DrawingContext dc, Rect ideRect, Rect activeLineRect, Rect albumCardRect, CodeFlowStoryEvent ev,
            double progress, double alpha, double settleY, double scale, double fontSize, Typeface monoFace,
            CodeFlowThemePalette theme, CodeFlowPerformanceCache perfCache, double dpi)
        {
            double maxW = Math.Max(180, ideRect.Width - EdgeMargin * 2.0);
            double maxH = Math.Max(120, ideRect.Height - EdgeMargin * 2.0);
            double w = Math.Min(maxW, Clamp(442.0 * scale, 260.0, 490.0));
            double h = Math.Min(maxH, Clamp(176.0 * scale, 128.0, 192.0));

            double prefX = activeLineRect.IsEmpty ? (ideRect.Left + EdgeMargin) : (activeLineRect.Left + 8.0);
            Rect box = SolveWidgetRect(ideRect, activeLineRect, albumCardRect, w, h, prefX, true, false, false);
            box = ClampVerticalOffset(box, ideRect, settleY);

            double padX = Math.Round(16.0 * scale);
            double radius = Clamp(12.0 * scale, 8.0, 14.0);
            bool isFound = progress >= 0.52;
            Color accent = isFound ? theme.Object : theme.String;
            Color borderAccent = isFound ? theme.BorderAccent : theme.String;

            DrawGlassCard(dc, box, radius, borderAccent, alpha, theme);

            double titleSize = Clamp(14.0 * scale, 11.5, 16.0);
            double inputSize = Clamp(14.5 * scale, 12.0, 16.5);
            double metaSize = Clamp(12.8 * scale, 10.5, 14.8);
            double pillSize = Clamp(10.2 * scale, 8.5, 12.0);

            // Header row: magnifying glyph + title + live status pill
            double headerY = box.Top + Math.Round(13.0 * scale);
            string titleText = string.IsNullOrWhiteSpace(ev.Title) ? "Search memories" : ev.Title;
            DrawLabel(dc, perfCache, "⌕  " + titleText, new Point(box.Left + padX, headerY), titleSize, monoFace, theme.PrimaryText, alpha * 0.96, box.Width - padX * 2.0 - 94.0 * scale, dpi);

            string pillText = isFound
                ? (string.IsNullOrWhiteSpace(ev.StatusLabel) ? "FOUND" : ev.StatusLabel.ToUpperInvariant())
                : "SEARCHING";
            double pulse = isFound ? 1.0 : (0.76 + 0.24 * Math.Sin(progress * 18.0));
            DrawStatusPill(dc, perfCache, pillText, box.Right - padX, headerY - 1.0, pillSize, monoFace, accent, alpha * pulse, scale, dpi);

            // Elevated search input field with typed query + blinking block caret
            double inputTop = headerY + Math.Round(26.0 * scale);
            double inputH = Math.Round(34.0 * scale);
            var inputRect = new Rect(box.Left + padX, inputTop, box.Width - padX * 2.0, inputH);
            dc.DrawRoundedRectangle(
                CodeFlowThemes.GetBrush(theme.ChromeSurface, 0.92 * alpha),
                CodeFlowThemes.GetPen(accent, (isFound ? 0.36 : 0.50) * alpha, 1.0),
                inputRect, 6.0 * scale, 6.0 * scale);

            string qFull = string.IsNullOrWhiteSpace(ev.QueryText) ? "memory" : ev.QueryText;
            double typeT = Clamp01((progress - 0.04) / 0.38);
            int visQ = Math.Max(1, Math.Min(qFull.Length, (int)Math.Ceiling(qFull.Length * typeT)));
            string typed = qFull.Substring(0, visQ);
            double queryTextY = inputRect.Top + Math.Max(3.0, (inputRect.Height - inputSize * 1.25) * 0.5);
            double queryTextX = inputRect.Left + Math.Round(11.0 * scale);

            FormattedText qFt = DrawLabel(dc, perfCache, "\"" + typed + (isFound ? "\"" : ""),
                new Point(queryTextX, queryTextY), inputSize, monoFace, theme.PrimaryText, alpha, inputRect.Width - 28.0 * scale, dpi);

            bool caretVisible = !isFound || (Math.Floor(progress * 8.0) % 2 == 0);
            if (caretVisible && qFt != null)
            {
                double caretX = Math.Min(inputRect.Right - 10.0 * scale, queryTextX + qFt.WidthIncludingTrailingWhitespace + 2.0);
                double caretH = Math.Min(inputRect.Height - 10.0, inputSize * 1.15);
                var caretRect = new Rect(caretX, inputRect.Top + (inputRect.Height - caretH) * 0.5, Math.Max(2.5, 6.5 * scale), caretH);
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(isFound ? theme.BorderAccent : theme.Cursor, 0.92 * alpha), null, caretRect, 1.2, 1.2);
            }

            // Crisp hairline separator
            double sepY = inputRect.Bottom + Math.Round(10.0 * scale);
            dc.DrawLine(CodeFlowThemes.GetPen(theme.IndentGuide, 0.72 * alpha, 1.0),
                new Point(box.Left + padX, sepY), new Point(box.Right - padX, sepY));

            // Segmented rounded progress bar (████████████░░░ aesthetic)
            double barY = sepY + Math.Round(9.0 * scale);
            double barW = box.Width - padX * 2.0;
            double barH = Math.Round(6.5 * scale);
            int segments = 18;
            double gap = Math.Max(2.0, 3.0 * scale);
            double segW = (barW - gap * (segments - 1)) / segments;
            double fillProg = isFound ? 1.0 : EaseOutCubic(Clamp01(progress / 0.54));
            int litCount = Math.Max(1, Math.Min(segments, (int)Math.Ceiling(fillProg * segments)));

            for (int s = 0; s < segments; s++)
            {
                double sx = box.Left + padX + s * (segW + gap);
                var sr = new Rect(sx, barY, segW, barH);
                if (s < litCount)
                {
                    bool isLead = (!isFound && s == litCount - 1);
                    if (isLead)
                    {
                        var halo = new Rect(sr.Left - 2.0, sr.Top - 2.0, sr.Width + 4.0, sr.Height + 4.0);
                        dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(accent, 0.28 * alpha), null, halo, 3.0, 3.0);
                    }
                    dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(accent, (isLead ? 1.0 : 0.88) * alpha), null, sr, 2.2, 2.2);
                }
                else
                {
                    dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.ActiveLine, 0.92 * alpha), null, sr, 2.2, 2.2);
                }
            }

            // 3-row structured metadata table (Matches / Source / Status)
            double rowStartY = barY + barH + Math.Round(11.0 * scale);
            double rowStep = Math.Max(16.0, Math.Round(20.5 * scale));
            double valX = box.Left + padX + Math.Round(96.0 * scale);
            double valW = Math.Max(40.0, box.Right - padX - valX);
            double metaReveal = isFound ? Clamp01((progress - 0.50) / 0.14) * 0.28 + 0.72 : 0.72;

            string matchVal = isFound
                ? string.Format(CultureInfo.InvariantCulture, "{0}", Math.Max(1, ev.MatchCount))
                : "scanning...";
            string sourceVal = string.IsNullOrWhiteSpace(ev.SourceLabel) ? "Current track" : ev.SourceLabel;
            string statusVal = pillText;

            DrawMetaRow(dc, perfCache, "Matches", matchVal, box.Left + padX, valX, rowStartY, valW, metaSize, monoFace, theme.Comment, isFound ? theme.Number : theme.Comment, alpha * metaReveal, dpi);
            DrawMetaRow(dc, perfCache, "Source", sourceVal, box.Left + padX, valX, rowStartY + rowStep, valW, metaSize, monoFace, theme.Comment, theme.Property, alpha * metaReveal, dpi);
            DrawMetaRow(dc, perfCache, "Status", statusVal, box.Left + padX, valX, rowStartY + rowStep * 2.0, valW, metaSize, monoFace, theme.Comment, accent, alpha * metaReveal, dpi);

            return box;
        }

        static Rect DrawAutocompleteCore(
            DrawingContext dc, Rect ideRect, Rect activeLineRect, Point cursorPos, Rect albumCardRect,
            CodeFlowStoryEvent ev, double progress, double alpha, double settleY, double scale,
            double fontSize, Typeface monoFace, CodeFlowThemePalette theme, CodeFlowPerformanceCache perfCache, double dpi)
        {
            string[] items = ev.Suggestions != null && ev.Suggestions.Length > 0
                ? ev.Suggestions
                : new[] { "remember()", "replay()", "returnTo()", "resolve()" };
            int count = Math.Min(4, items.Length);

            double maxW = Math.Max(170, ideRect.Width - EdgeMargin * 2.0);
            double w = Math.Min(maxW, Clamp(348.0 * scale, 220.0, 390.0));
            double headerH = Math.Round(22.0 * scale);
            double rowH = Math.Round(30.0 * scale);
            double h = Math.Min(Math.Max(90, ideRect.Height - EdgeMargin * 2.0), headerH + count * rowH + Math.Round(10.0 * scale));

            double prefX = cursorPos.X > ideRect.Left + 8.0 ? cursorPos.X - 18.0 * scale : (activeLineRect.IsEmpty ? ideRect.Left + 46.0 : activeLineRect.Left + 16.0);
            Rect box = SolveWidgetRect(ideRect, activeLineRect, albumCardRect, w, h, prefX, true, false, false);
            box = ClampVerticalOffset(box, ideRect, settleY);

            DrawGlassCard(dc, box, Clamp(10.0 * scale, 7.0, 12.0), theme.Function, alpha, theme);

            double headerSize = Clamp(10.0 * scale, 8.5, 11.5);
            double itemSize = Clamp(13.2 * scale, 11.0, 15.0);
            double hintSize = Clamp(10.5 * scale, 9.0, 12.0);
            double padX = Math.Round(12.0 * scale);

            DrawLabel(dc, perfCache, "IntelliSense", new Point(box.Left + padX, box.Top + Math.Round(6.0 * scale)), headerSize, monoFace, theme.Comment, alpha * 0.85, w - padX * 2.0, dpi);
            dc.DrawLine(CodeFlowThemes.GetPen(theme.IndentGuide, 0.55 * alpha, 1.0),
                new Point(box.Left + 8.0, box.Top + headerH), new Point(box.Right - 8.0, box.Top + headerH));

            int selected = (count > 1 && progress < 0.34) ? 1 : 0;
            string prefix = ev.MatchedPrefix ?? "";
            string[] typeHints = { "Memory", "Promise", "State", "void" };

            for (int i = 0; i < count; i++)
            {
                double ry = box.Top + headerH + Math.Round(4.0 * scale) + i * rowH;
                bool isSel = (i == selected);
                if (isSel)
                {
                    var selRect = new Rect(box.Left + 5.0, ry + 1.0, box.Width - 10.0, rowH - 2.0);
                    dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.Selection, 0.82 * alpha), null, selRect, 5.0 * scale, 5.0 * scale);
                    dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.Function, 0.96 * alpha), null,
                        new Rect(selRect.Left + 1.5, selRect.Top + 4.0, 3.0, selRect.Height - 8.0), 1.5, 1.5);
                }

                // ƒ badge chip
                double chipSize = Math.Round(18.0 * scale);
                double chipX = box.Left + padX + 2.0;
                double chipY = ry + (rowH - chipSize) * 0.5;
                dc.DrawRoundedRectangle(
                    CodeFlowThemes.GetBrush(theme.Function, (isSel ? 0.24 : 0.12) * alpha),
                    null, new Rect(chipX, chipY, chipSize, chipSize), 4.0, 4.0);
                DrawLabel(dc, perfCache, "ƒ", new Point(chipX + Math.Round(4.8 * scale), chipY + Math.Max(0.5, (chipSize - itemSize * 1.15) * 0.5)), itemSize * 0.88, monoFace, theme.Function, alpha * (isSel ? 1.0 : 0.82), chipSize, dpi);

                string item = items[i] ?? "";
                double textX = chipX + chipSize + Math.Round(9.0 * scale);
                double textY = ry + Math.Max(2.0, (rowH - itemSize * 1.25) * 0.5);
                double hintReserve = 72.0 * scale;
                double availW = Math.Max(40.0, box.Right - padX - hintReserve - textX);

                int matchLen = 0;
                if (!string.IsNullOrEmpty(prefix) && item.Length >= prefix.Length
                    && string.Equals(item.Substring(0, prefix.Length), prefix, StringComparison.OrdinalIgnoreCase))
                {
                    matchLen = prefix.Length;
                }

                if (matchLen > 0)
                {
                    string head = item.Substring(0, matchLen);
                    string tail = item.Substring(matchLen);
                    FormattedText headFt = DrawLabel(dc, perfCache, head, new Point(textX, textY), itemSize, monoFace, theme.BorderAccent, alpha, availW, dpi);
                    double tailX = textX + (headFt != null ? headFt.WidthIncludingTrailingWhitespace : 0.0);
                    double tailW = Math.Max(20.0, availW - (tailX - textX));
                    DrawLabel(dc, perfCache, tail, new Point(tailX, textY), itemSize, monoFace, isSel ? theme.PrimaryText : theme.Comment, alpha * (isSel ? 0.96 : 0.88), tailW, dpi);
                }
                else
                {
                    DrawLabel(dc, perfCache, item, new Point(textX, textY), itemSize, monoFace, isSel ? theme.PrimaryText : theme.Comment, alpha, availW, dpi);
                }

                string hint = i < typeHints.Length ? typeHints[i] : "void";
                FormattedText hintFt = GetLabel(perfCache, hint, hintSize, monoFace, isSel ? theme.Property : theme.Comment, alpha * (isSel ? 0.92 : 0.65), hintReserve, dpi);
                if (hintFt != null)
                {
                    double hx = box.Right - padX - hintFt.WidthIncludingTrailingWhitespace;
                    double hy = ry + Math.Max(2.0, (rowH - hintSize * 1.25) * 0.5);
                    dc.DrawText(hintFt, new Point(hx, hy));
                }
            }

            return box;
        }

        static Rect DrawInlineDiagnosticCore(
            DrawingContext dc, Rect ideRect, Rect activeLineRect, Rect albumCardRect, CodeFlowStoryEvent ev,
            double alpha, double settleY, double scale, double fontSize, Typeface monoFace,
            CodeFlowThemePalette theme, CodeFlowPerformanceCache perfCache, double dpi)
        {
            Color diagCol = ev.IsWarning ? theme.String : theme.Diagnostic;

            // Smooth squiggly underline strictly under the active code line text
            if (!activeLineRect.IsEmpty && activeLineRect.Width > 16.0)
            {
                double startX = Math.Max(ideRect.Left + 8.0, activeLineRect.Left);
                double endX = Math.Min(ideRect.Right - EdgeMargin, activeLineRect.Right);
                if (endX > startX + 10.0)
                {
                    double baseY = activeLineRect.Bottom + 2.0;
                    double step = 5.0;
                    double amp = 2.3;
                    var geo = new StreamGeometry();
                    using (var ctx = geo.Open())
                    {
                        ctx.BeginFigure(new Point(startX, baseY), false, false);
                        bool up = true;
                        for (double x = startX + step; x <= endX; x += step)
                        {
                            double prevX = x - step;
                            double midX = (prevX + x) * 0.5;
                            double cy = baseY + (up ? -amp * 1.65 : amp * 1.65);
                            ctx.QuadraticBezierTo(new Point(midX, cy), new Point(x, baseY), true, true);
                            up = !up;
                        }
                    }
                    geo.Freeze();
                    dc.DrawGeometry(null, CodeFlowThemes.GetPen(diagCol, 0.90 * alpha, 1.55), geo);
                }
            }

            string msg = string.IsNullOrWhiteSpace(ev.DiagnosticMessage) ? "reference: memory not found" : ev.DiagnosticMessage;
            string sevLabel = string.IsNullOrWhiteSpace(ev.Title) ? (ev.IsWarning ? "SIGNAL TRACE" : "MEMORY TRACE") : ev.Title.ToUpperInvariant();

            double maxW = Math.Max(180, ideRect.Width - EdgeMargin * 2.0);
            double w = Math.Min(maxW, Clamp(412.0 * scale, 240.0, 468.0));
            double h = Math.Min(Math.Max(54, ideRect.Height - EdgeMargin * 2.0), Clamp(64.0 * scale, 50.0, 74.0));
            double prefX = activeLineRect.IsEmpty ? (ideRect.Left + EdgeMargin) : activeLineRect.Left;

            Rect card = SolveWidgetRect(ideRect, activeLineRect, albumCardRect, w, h, prefX, true, false, false);
            card = ClampVerticalOffset(card, ideRect, settleY);

            DrawGlassCard(dc, card, Clamp(9.0 * scale, 7.0, 11.0), diagCol, alpha, theme);

            // Left accent bar
            dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(diagCol, 0.95 * alpha), null,
                new Rect(card.Left + 6.0, card.Top + 10.0, 3.5, card.Height - 20.0), 1.8, 1.8);

            // Icon badge (! / ×)
            double badgeSize = Math.Round(22.0 * scale);
            double badgeX = card.Left + Math.Round(18.0 * scale);
            double badgeY = card.Top + (card.Height - badgeSize) * 0.5;
            dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(diagCol, 0.20 * alpha), CodeFlowThemes.GetPen(diagCol, 0.55 * alpha, 1.0),
                new Rect(badgeX, badgeY, badgeSize, badgeSize), badgeSize * 0.5, badgeSize * 0.5);

            double iconSize = Clamp(13.0 * scale, 11.0, 15.0);
            string iconGlyph = ev.IsWarning ? "!" : "×";
            DrawLabel(dc, perfCache, iconGlyph, new Point(badgeX + Math.Round(badgeSize * 0.31), badgeY + Math.Max(0.5, (badgeSize - iconSize * 1.2) * 0.5)), iconSize, monoFace, diagCol, alpha, badgeSize, dpi);

            double textX = badgeX + badgeSize + Math.Round(11.0 * scale);
            double availW = Math.Max(40.0, card.Right - 14.0 * scale - textX);
            double sevSize = Clamp(10.0 * scale, 8.5, 11.5);
            double msgSize = Clamp(13.0 * scale, 11.0, 15.0);

            DrawLabel(dc, perfCache, sevLabel, new Point(textX, card.Top + Math.Round(11.0 * scale)), sevSize, monoFace, diagCol, alpha * 0.92, availW, dpi);
            DrawLabel(dc, perfCache, msg, new Point(textX, card.Top + Math.Round(28.0 * scale)), msgSize, monoFace, theme.PrimaryText, alpha, availW, dpi);

            return card;
        }

        static Rect DrawFindAndReplaceCore(
            DrawingContext dc, Rect ideRect, Rect activeLineRect, Rect albumCardRect, CodeFlowStoryEvent ev,
            double progress, double alpha, double settleY, double scale, double fontSize, Typeface monoFace,
            CodeFlowThemePalette theme, CodeFlowPerformanceCache perfCache, double dpi)
        {
            bool hasDiff = !string.IsNullOrEmpty(ev.ReplaceFrom) && !string.IsNullOrEmpty(ev.ReplaceTo);
            double maxW = Math.Max(180, ideRect.Width - EdgeMargin * 2.0);
            double w = Math.Min(maxW, Clamp(hasDiff ? 368.0 * scale : 318.0 * scale, 220.0, 412.0));
            double h = Math.Min(Math.Max(68, ideRect.Height - EdgeMargin * 2.0), Clamp(hasDiff ? 112.0 * scale : 86.0 * scale, 68.0, 126.0));

            Rect box = SolveWidgetRect(ideRect, activeLineRect, albumCardRect, w, h, ideRect.Right - w - EdgeMargin, false, true, false);
            box = ClampVerticalOffset(box, ideRect, settleY);

            Color accent = hasDiff ? theme.Object : theme.Keyword;
            DrawGlassCard(dc, box, Clamp(10.0 * scale, 7.0, 12.0), accent, alpha, theme);

            double padX = Math.Round(14.0 * scale);
            double headerY = box.Top + Math.Round(11.0 * scale);
            double titleSize = Clamp(12.2 * scale, 10.0, 14.0);
            double bodySize = Clamp(13.0 * scale, 10.8, 15.0);
            double pillSize = Clamp(9.8 * scale, 8.2, 11.2);

            if (hasDiff)
            {
                bool replaced = progress >= 0.45;
                DrawLabel(dc, perfCache, "⇄  Find & Replace", new Point(box.Left + padX, headerY), titleSize, monoFace, theme.PrimaryText, alpha, w - padX * 2.0 - 82.0 * scale, dpi);
                DrawStatusPill(dc, perfCache, replaced ? "REPLACED" : "DIFF", box.Right - padX, headerY - 1.0, pillSize, monoFace, replaced ? theme.Object : theme.Keyword, alpha, scale, dpi);

                double rowH = Math.Round(27.0 * scale);
                double row1Y = box.Top + Math.Round(39.0 * scale);
                double row2Y = row1Y + rowH + Math.Round(5.0 * scale);
                double rowW = box.Width - padX * 2.0;

                Color delTint = Color.FromRgb(255, 83, 112);
                Color addTint = theme.Object;

                var r1 = new Rect(box.Left + padX, row1Y, rowW, rowH);
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(delTint, 0.14 * alpha), null, r1, 5.0, 5.0);
                DrawLabel(dc, perfCache, "-  " + ev.ReplaceFrom, new Point(r1.Left + 10.0, r1.Top + Math.Max(2.0, (rowH - bodySize * 1.25) * 0.5)), bodySize, monoFace, delTint, alpha * (replaced ? 0.72 : 0.96), r1.Width - 18.0, dpi);

                if (replaced)
                {
                    double strikeT = EaseOutCubic(Clamp01((progress - 0.45) / 0.20));
                    double strikeLen = (r1.Width - 28.0) * strikeT * 0.55;
                    double sy = r1.Top + r1.Height * 0.52;
                    dc.DrawLine(CodeFlowThemes.GetPen(delTint, 0.65 * alpha, 1.1),
                        new Point(r1.Left + 24.0, sy), new Point(r1.Left + 24.0 + strikeLen, sy));
                }

                var r2 = new Rect(box.Left + padX, row2Y, rowW, rowH);
                double addAlpha = replaced ? 1.0 : 0.55;
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(addTint, 0.15 * alpha * addAlpha), null, r2, 5.0, 5.0);
                DrawLabel(dc, perfCache, "+  " + ev.ReplaceTo, new Point(r2.Left + 10.0, r2.Top + Math.Max(2.0, (rowH - bodySize * 1.25) * 0.5)), bodySize, monoFace, addTint, alpha * addAlpha, r2.Width - 18.0, dpi);
            }
            else
            {
                string title = string.IsNullOrWhiteSpace(ev.Title) ? "Repeat Loop" : ev.Title;
                string badge = ev.MatchCount > 1
                    ? string.Format(CultureInfo.InvariantCulture, "PASS {0}/{1}", progress < 0.5 ? 1 : ev.MatchCount, ev.MatchCount)
                    : (progress < 0.5 ? "STEP 1" : "MATCHED");

                DrawLabel(dc, perfCache, "↻  " + title, new Point(box.Left + padX, headerY), titleSize, monoFace, theme.Keyword, alpha, w - padX * 2.0 - 84.0 * scale, dpi);
                DrawStatusPill(dc, perfCache, badge, box.Right - padX, headerY - 1.0, pillSize, monoFace, theme.Keyword, alpha, scale, dpi);

                string target = string.IsNullOrWhiteSpace(ev.QueryText) ? "chorus loop" : ev.QueryText;
                DrawLabel(dc, perfCache, target, new Point(box.Left + padX, box.Top + Math.Round(39.0 * scale)), bodySize, monoFace, theme.PrimaryText, alpha, w - padX * 2.0, dpi);

                double trackY = box.Bottom - Math.Round(15.0 * scale);
                var trackRect = new Rect(box.Left + padX, trackY, box.Width - padX * 2.0, 4.5);
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.ActiveLine, 0.92 * alpha), null, trackRect, 2.2, 2.2);
                double fw = Math.Max(8.0, trackRect.Width * Clamp01(progress * 1.25));
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.Keyword, 0.90 * alpha), null, new Rect(trackRect.Left, trackRect.Top, fw, 4.5), 2.2, 2.2);
            }

            return box;
        }

        static Rect DrawMemoryInspectorCore(
            DrawingContext dc, Rect ideRect, Rect activeLineRect, Rect albumCardRect, CodeFlowStoryEvent ev,
            double mediaTime, double alpha, double settleY, double scale, double fontSize, Typeface monoFace,
            CodeFlowThemePalette theme, CodeFlowPerformanceCache perfCache, double dpi)
        {
            double maxW = Math.Max(180, ideRect.Width - EdgeMargin * 2.0);
            double w = Math.Min(maxW, Clamp(368.0 * scale, 225.0, 418.0));
            double h = Math.Min(Math.Max(110, ideRect.Height - EdgeMargin * 2.0), Clamp(144.0 * scale, 108.0, 162.0));

            Rect box = SolveWidgetRect(ideRect, activeLineRect, albumCardRect, w, h, ideRect.Right - w - EdgeMargin, false, true, false);
            box = ClampVerticalOffset(box, ideRect, settleY);

            DrawGlassCard(dc, box, Clamp(11.0 * scale, 8.0, 13.0), theme.Object, alpha, theme);

            double padX = Math.Round(15.0 * scale);
            double headerY = box.Top + Math.Round(12.0 * scale);
            double titleSize = Clamp(12.8 * scale, 10.5, 14.5);
            double metaSize = Clamp(12.5 * scale, 10.2, 14.2);
            double pillSize = Clamp(9.8 * scale, 8.2, 11.2);

            DrawLabel(dc, perfCache, "◈  Memory Inspector", new Point(box.Left + padX, headerY), titleSize, monoFace, theme.Object, alpha, w - padX * 2.0 - 76.0 * scale, dpi);
            DrawStatusPill(dc, perfCache, string.IsNullOrWhiteSpace(ev.StatusLabel) ? "PINNED" : ev.StatusLabel, box.Right - padX, headerY - 1.0, pillSize, monoFace, theme.Object, alpha, scale, dpi);

            double sepY = headerY + Math.Round(24.0 * scale);
            dc.DrawLine(CodeFlowThemes.GetPen(theme.IndentGuide, 0.65 * alpha, 1.0),
                new Point(box.Left + padX, sepY), new Point(box.Right - padX, sepY));

            string track = string.IsNullOrWhiteSpace(ev.QueryText) ? "track" : ev.QueryText;
            if (track.Length > 24) track = track.Substring(0, 23) + "…";
            int mins = (int)(Math.Max(0, mediaTime) / 60.0);
            int secs = (int)(Math.Max(0, mediaTime) % 60.0);
            string posStr = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", mins, secs);
            string src = string.IsNullOrWhiteSpace(ev.SourceLabel) ? "Current track" : ev.SourceLabel;
            string state = string.IsNullOrWhiteSpace(ev.ResultText) ? "state: remembering" : ev.ResultText;

            double rowY = sepY + Math.Round(9.0 * scale);
            double stepY = Math.Max(16.0, Math.Round(21.0 * scale));
            double valX = box.Left + padX + Math.Round(92.0 * scale);
            double valW = Math.Max(40.0, box.Right - padX - valX);

            DrawMetaRow(dc, perfCache, "track", "\"" + track + "\"", box.Left + padX, valX, rowY, valW, metaSize, monoFace, theme.Comment, theme.String, alpha, dpi);
            DrawMetaRow(dc, perfCache, "position", posStr, box.Left + padX, valX, rowY + stepY, valW, metaSize, monoFace, theme.Comment, theme.Number, alpha, dpi);
            DrawMetaRow(dc, perfCache, "source", src, box.Left + padX, valX, rowY + stepY * 2.0, valW, metaSize, monoFace, theme.Comment, theme.Property, alpha, dpi);
            DrawMetaRow(dc, perfCache, "state", state.Replace("state: ", ""), box.Left + padX, valX, rowY + stepY * 3.0, valW, metaSize, monoFace, theme.Comment, theme.Object, alpha, dpi);

            return box;
        }

        static Rect DrawTerminalBarCore(
            DrawingContext dc, Rect ideRect, Rect activeLineRect, Rect albumCardRect, CodeFlowStoryEvent ev,
            double mediaTime, double progress, double alpha, double settleY, double scale, double fontSize,
            Typeface monoFace, CodeFlowThemePalette theme, CodeFlowPerformanceCache perfCache, double dpi)
        {
            double maxW = Math.Max(180, ideRect.Width - EdgeMargin * 2.0);
            double w = Math.Min(maxW, Clamp(418.0 * scale, 240.0, 468.0));
            double h = Math.Min(Math.Max(68, ideRect.Height - EdgeMargin * 2.0), Clamp(90.0 * scale, 68.0, 102.0));

            Rect box = SolveWidgetRect(ideRect, activeLineRect, albumCardRect, w, h, ideRect.Left + EdgeMargin, false, false, true);
            box = ClampVerticalOffset(box, ideRect, settleY);

            DrawGlassCard(dc, box, Clamp(10.0 * scale, 7.0, 12.0), theme.BorderAccent, alpha, theme);

            double padX = Math.Round(15.0 * scale);
            double headerY = box.Top + Math.Round(10.0 * scale);
            double hdrSize = Clamp(10.0 * scale, 8.5, 11.5);
            double cmdSize = Clamp(13.0 * scale, 11.0, 14.8);
            double pillSize = Clamp(9.5 * scale, 8.0, 11.0);

            // Terminal status dot + title
            dc.DrawEllipse(CodeFlowThemes.GetBrush(theme.Object, 0.90 * alpha), null,
                new Point(box.Left + padX + 4.0, headerY + hdrSize * 0.62), 3.6, 3.6);
            string title = string.IsNullOrWhiteSpace(ev.Title) ? "AHENK TERMINAL" : ev.Title;
            DrawLabel(dc, perfCache, title, new Point(box.Left + padX + 14.0, headerY), hdrSize, monoFace, theme.Comment, alpha * 0.92, w - padX * 2.0 - 84.0 * scale, dpi);
            DrawStatusPill(dc, perfCache, progress > 0.32 ? (string.IsNullOrWhiteSpace(ev.StatusLabel) ? "SYNCED" : ev.StatusLabel) : "EXEC", box.Right - padX, headerY - 1.5, pillSize, monoFace, progress > 0.32 ? theme.Object : theme.Function, alpha, scale, dpi);

            double sepY = headerY + Math.Round(20.0 * scale);
            dc.DrawLine(CodeFlowThemes.GetPen(theme.IndentGuide, 0.55 * alpha, 1.0),
                new Point(box.Left + padX, sepY), new Point(box.Right - padX, sepY));

            string cmd = string.IsNullOrWhiteSpace(ev.QueryText) ? "> await vocal.cue()" : ev.QueryText;
            double typeT = Clamp01(progress / 0.32);
            int visLen = Math.Max(1, Math.Min(cmd.Length, (int)Math.Ceiling(cmd.Length * typeT)));
            string cmdVis = cmd.Substring(0, visLen);
            double cmdY = sepY + Math.Round(8.0 * scale);
            FormattedText cmdFt = DrawLabel(dc, perfCache, cmdVis, new Point(box.Left + padX, cmdY), cmdSize, monoFace, theme.Function, alpha, w - padX * 2.0 - 16.0, dpi);

            // Blinking terminal caret
            double blinkPhase = mediaTime > 0 ? Math.Floor(mediaTime * 2.4) : Math.Floor(progress * 8.0);
            if (((int)blinkPhase % 2 == 0) && cmdFt != null)
            {
                double cx = Math.Min(box.Right - padX - 6.0, box.Left + padX + cmdFt.WidthIncludingTrailingWhitespace + 3.0);
                double ch = Math.Min(16.0 * scale, cmdSize * 1.15);
                dc.DrawRectangle(CodeFlowThemes.GetBrush(theme.BorderAccent, 0.90 * alpha), null, new Rect(cx, cmdY + 1.5, Math.Max(2.5, 6.0 * scale), ch));
            }

            if (progress > 0.30 && !string.IsNullOrEmpty(ev.ResultText))
            {
                double outAlpha = alpha * Clamp01((progress - 0.30) / 0.18);
                DrawLabel(dc, perfCache, "✓  " + ev.ResultText, new Point(box.Left + padX, cmdY + Math.Round(22.0 * scale)), cmdSize * 0.92, monoFace, theme.Object, outAlpha, w - padX * 2.0, dpi);
            }

            return box;
        }

        static void DrawGlassCard(DrawingContext dc, Rect box, double radius, Color accent, double alpha, CodeFlowThemePalette theme)
        {
            // Soft layered ambient shadow (no GPU BitmapEffect overhead)
            for (int i = 3; i >= 1; i--)
            {
                double expand = i * 3.0;
                var shadowRect = new Rect(box.Left - expand * 0.55, box.Top - expand * 0.25 + i * 2.5, box.Width + expand * 1.1, box.Height + expand * 0.9);
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(Color.FromRgb(0, 0, 0), (0.09 / i) * alpha), null, shadowRect, radius + expand * 0.35, radius + expand * 0.35);
            }

            // Glass body
            dc.DrawRoundedRectangle(
                CodeFlowThemes.GetBrush(theme.WidgetSurface, 0.95 * alpha),
                CodeFlowThemes.GetPen(accent, 0.44 * alpha, 1.15),
                box, radius, radius);

            // Subtle top specular hairline
            double inset = Math.Max(6.0, radius * 0.75);
            dc.DrawLine(
                CodeFlowThemes.GetPen(Color.FromRgb(255, 255, 255), 0.10 * alpha, 1.0),
                new Point(box.Left + inset, box.Top + 1.0),
                new Point(box.Right - inset, box.Top + 1.0));
        }

        static void DrawStatusPill(
            DrawingContext dc, CodeFlowPerformanceCache perfCache, string text,
            double rightX, double topY, double fontSize, Typeface monoFace,
            Color accent, double alpha, double scale, double dpi)
        {
            if (string.IsNullOrEmpty(text)) return;
            FormattedText ft = GetLabel(perfCache, text, fontSize, monoFace, accent, alpha, 140.0, dpi);
            if (ft == null) return;
            double ph = Math.Round(fontSize + 7.0 * scale);
            double pw = ft.WidthIncludingTrailingWhitespace + Math.Round(14.0 * scale);
            var pill = new Rect(rightX - pw, topY, pw, ph);
            dc.DrawRoundedRectangle(
                CodeFlowThemes.GetBrush(accent, 0.16 * alpha),
                CodeFlowThemes.GetPen(accent, 0.48 * alpha, 0.9),
                pill, ph * 0.5, ph * 0.5);
            dc.DrawText(ft, new Point(pill.Left + Math.Round(7.0 * scale), pill.Top + Math.Max(1.0, (ph - ft.Height) * 0.5)));
        }

        static void DrawMetaRow(
            DrawingContext dc, CodeFlowPerformanceCache perfCache,
            string key, string value, double keyX, double valX, double y, double valMaxW,
            double fontSize, Typeface monoFace, Color keyCol, Color valCol, double alpha, double dpi)
        {
            DrawLabel(dc, perfCache, key, new Point(keyX, y), fontSize, monoFace, keyCol, alpha * 0.88, Math.Max(30.0, valX - keyX - 6.0), dpi);
            DrawLabel(dc, perfCache, value, new Point(valX, y), fontSize, monoFace, valCol, alpha, valMaxW, dpi);
        }

        // Collision-free placement solver strictly inside ideContentRect with 14 DIP margin,
        // avoiding activeLineScreenRect (inflated 10 DIP vertically) and albumCardScreenRect.
        static Rect SolveWidgetRect(
            Rect ideRect, Rect activeLineRect, Rect albumCardRect,
            double w, double h, double preferredX,
            bool preferBelowActive, bool preferTopRight, bool preferBottomLeft)
        {
            double minX = ideRect.Left + EdgeMargin;
            double minY = ideRect.Top + EdgeMargin;
            double maxX = Math.Max(minX, ideRect.Right - EdgeMargin - w);
            double maxY = Math.Max(minY, ideRect.Bottom - EdgeMargin - h);

            Rect activeGuard = Rect.Empty;
            if (!activeLineRect.IsEmpty && activeLineRect.Width > 0 && activeLineRect.Height > 0)
            {
                activeGuard = new Rect(
                    activeLineRect.Left - 4.0,
                    activeLineRect.Top - 10.0,
                    activeLineRect.Width + 8.0,
                    activeLineRect.Height + 20.0);
            }

            Rect albumGuard = Rect.Empty;
            if (!albumCardRect.IsEmpty && albumCardRect.Width > 0 && albumCardRect.Height > 0)
            {
                albumGuard = new Rect(
                    albumCardRect.Left - 10.0,
                    albumCardRect.Top - 10.0,
                    albumCardRect.Width + 20.0,
                    albumCardRect.Height + 20.0);
            }

            double px = Clamp(preferredX, minX, maxX);
            double belowY = !activeGuard.IsEmpty ? (activeGuard.Bottom + 4.0) : maxY;
            double aboveY = !activeGuard.IsEmpty ? (activeGuard.Top - h - 4.0) : minY;

            Point[] candidates;
            if (preferBelowActive)
            {
                candidates = new[]
                {
                    new Point(px, belowY),
                    new Point(px, aboveY),
                    new Point(maxX, belowY),
                    new Point(maxX, aboveY),
                    new Point(minX, belowY),
                    new Point(minX, aboveY),
                    new Point(maxX, minY),
                    new Point(maxX, maxY),
                    new Point(minX, minY),
                    new Point(minX, maxY)
                };
            }
            else if (preferTopRight)
            {
                candidates = new[]
                {
                    new Point(maxX, minY),
                    new Point(minX, minY),
                    new Point(maxX, maxY),
                    new Point(minX, maxY),
                    new Point(px, belowY),
                    new Point(px, aboveY)
                };
            }
            else if (preferBottomLeft)
            {
                candidates = new[]
                {
                    new Point(minX, maxY),
                    new Point(maxX, maxY),
                    new Point(minX, minY),
                    new Point(maxX, minY),
                    new Point(px, belowY),
                    new Point(px, aboveY)
                };
            }
            else
            {
                candidates = new[]
                {
                    new Point(px, belowY),
                    new Point(maxX, minY),
                    new Point(minX, maxY),
                    new Point(px, aboveY)
                };
            }

            // Pass 1: exact non-overlapping fit strictly inside safe bounds
            for (int i = 0; i < candidates.Length; i++)
            {
                Point c = candidates[i];
                if (c.X < minX - 0.5 || c.X > maxX + 0.5 || c.Y < minY - 0.5 || c.Y > maxY + 0.5)
                    continue;
                var r = new Rect(Clamp(c.X, minX, maxX), Clamp(c.Y, minY, maxY), w, h);
                bool hitActive = !activeGuard.IsEmpty && r.IntersectsWith(activeGuard);
                bool hitAlbum = !albumGuard.IsEmpty && r.IntersectsWith(albumGuard);
                if (!hitActive && !hitAlbum)
                    return r;
            }

            // Pass 2: best clamped fallback minimizing overlap (active line weighted 2x)
            Rect best = new Rect(px, Clamp(belowY, minY, maxY), w, h);
            double bestScore = double.MaxValue;
            for (int i = 0; i < candidates.Length; i++)
            {
                var r = new Rect(Clamp(candidates[i].X, minX, maxX), Clamp(candidates[i].Y, minY, maxY), w, h);
                double score = 0.0;
                if (!activeGuard.IsEmpty) score += OverlapArea(r, activeGuard) * 2.0;
                if (!albumGuard.IsEmpty) score += OverlapArea(r, albumGuard);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = r;
                }
            }
            return best;
        }

        static Rect ClampVerticalOffset(Rect r, Rect ideRect, double offsetY)
        {
            double minY = ideRect.Top + EdgeMargin;
            double maxY = Math.Max(minY, ideRect.Bottom - EdgeMargin - r.Height);
            return new Rect(r.X, Clamp(r.Y + offsetY, minY, maxY), r.Width, r.Height);
        }

        static double OverlapArea(Rect a, Rect b)
        {
            double ix1 = Math.Max(a.Left, b.Left);
            double iy1 = Math.Max(a.Top, b.Top);
            double ix2 = Math.Min(a.Right, b.Right);
            double iy2 = Math.Min(a.Bottom, b.Bottom);
            if (ix2 <= ix1 || iy2 <= iy1) return 0.0;
            return (ix2 - ix1) * (iy2 - iy1);
        }

        static FormattedText GetLabel(
            CodeFlowPerformanceCache perfCache, string text, double size, Typeface tf,
            Color col, double alpha, double maxW, double dpi)
        {
            if (string.IsNullOrEmpty(text)) return null;
            double safeMaxW = Math.Max(20.0, maxW);
            if (perfCache != null)
                return perfCache.GetCachedLabel(text, size, tf, col, alpha, safeMaxW, dpi);

            var ft = new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                tf,
                size,
                CodeFlowThemes.GetBrush(col, alpha),
                null,
                TextFormattingMode.Display,
                dpi);
            ft.MaxTextWidth = safeMaxW;
            ft.Trimming = TextTrimming.CharacterEllipsis;
            ft.MaxLineCount = 1;
            return ft;
        }

        static FormattedText DrawLabel(
            DrawingContext dc, CodeFlowPerformanceCache perfCache, string text, Point origin,
            double size, Typeface tf, Color col, double alpha, double maxW, double dpi)
        {
            FormattedText ft = GetLabel(perfCache, text, size, tf, col, alpha, maxW, dpi);
            if (ft != null) dc.DrawText(ft, origin);
            return ft;
        }

        static double Clamp(double v, double min, double max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        static double Clamp01(double v)
        {
            if (v < 0.0) return 0.0;
            if (v > 1.0) return 1.0;
            return v;
        }

        static double EaseOutCubic(double t)
        {
            double inv = 1.0 - Clamp01(t);
            return 1.0 - inv * inv * inv;
        }
    }
}
