using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;

namespace Ahenk.UI.LyricsEngine.CodeFlow
{
    // Cinematic IDE Editor Renderer for Code Flow Studio (Phase 9.7.7).
    // Supports responsive 1080p/1440p/4K/portrait typography, full-stage frameless & framed modes,
    // Camera Director 2.0 screen-space widget projection, 6-layer Rose/Pink cursor with typed-char glow,
    // album artwork crossfade card, rim light cue synchronization, and rich multi-display companion views.
    internal sealed class CodeFlowEditorRenderer
    {
        readonly CodeFlowPerformanceCache perfCache = new CodeFlowPerformanceCache(256);
        readonly CodeFlowTypingEngine typingEngine = new CodeFlowTypingEngine();
        readonly CodeFlowCameraDirector cameraDirector = new CodeFlowCameraDirector();

        double lastMediaTime = double.NaN;
        Rect cachedClipRect = Rect.Empty;
        RectangleGeometry cachedClipGeo;
        Rect cachedWidgetClipRect = Rect.Empty;
        RectangleGeometry cachedWidgetClipGeo;

        uint cachedOuterHaloKey;
        RadialGradientBrush cachedOuterHaloBrush;
        uint cachedInnerBloomKey;
        RadialGradientBrush cachedInnerBloomBrush;
        uint cachedAuraKey;
        RadialGradientBrush cachedAuraBrush;
        uint cachedCardGlowKey;
        RadialGradientBrush cachedCardGlowBrush;

        // Cursor motion trail state (kept local to renderer)
        string prevCursorDocKey = "";
        int prevCursorLine = -1;
        double prevCursorWorldX = double.NaN;
        double prevCursorWorldY = double.NaN;
        double trailTailX = double.NaN;
        double trailAlpha;

        // Album cover 0.35s crossfade state
        ImageSource activeCoverRef;
        ImageSource previousCoverRef;
        double coverFadeStartTime = -10.0;
        double lastCoverClockTime = 0.0;

        // Smoothed vocal/rim energy state
        double smoothedVocalEnergy;

        public CodeFlowFrameTelemetry LastFrameTelemetry { get; private set; }
        public LyricStoryDocument CustomStory { get; set; }

        public CodeFlowEditorRenderer()
        {
            LastFrameTelemetry = new CodeFlowFrameTelemetry();
        }

        public void Invalidate()
        {
            perfCache.Clear();
            typingEngine.Reset();
            cameraDirector.Reset();
            lastMediaTime = double.NaN;
            prevCursorDocKey = "";
            prevCursorLine = -1;
            prevCursorWorldX = double.NaN;
            prevCursorWorldY = double.NaN;
            trailTailX = double.NaN;
            trailAlpha = 0.0;
            smoothedVocalEnergy = 0.0;
        }

        public CodeFlowPerformanceCache Cache { get { return perfCache; } }

        public void Render(DrawingContext dc, double width, double height, LyricFrameContext ctx, Color palPrimary, Color palSecondary, Color palAccent)
        {
            if (width < 16 || height < 16) return;

            var typo = ctx.Typography ?? new LyricTypographyOptions();
            var profile = CodeFlowExperienceProfile.Resolve(typo.CodeFlowExperience);
            var safe = LyricLayoutEngine.ComputeSafeArea(width, height, ctx.IsDesktopOverlay);
            double dpi = ctx.PixelsPerDip > 0 ? ctx.PixelsPerDip : 1.0;

            Color cHi, cSec, ink;
            LyricCueBuilder.ResolveColors(ctx, out cHi, out cSec, out ink);
            if (!typo.UseAlbumColors)
            {
                cHi = palPrimary;
                cSec = palSecondary;
            }

            var theme = CodeFlowThemes.Resolve(
                typo.CodeFlowTheme,
                cHi,
                cSec,
                ink,
                typo.CodeFlowHighContrast,
                typo.CodeFlowReducedGlow || ctx.ReducedMotion,
                typo.CodeFlowCursorTheme,
                typo.HighlightColor);

            var monoFace = perfCache.GetMonospaceTypeface(typo.FontWeight);
            var uiFace = LyricTypographyEngine.GetTypeface(new LyricTypographyOptions { FontFamily = "Segoe UI", FontWeight = "SemiBold" });

            var compileOpt = new CodeFlowCompileOptions
            {
                TrackTitle = ctx.TrackTitle ?? "",
                TrackArtist = ctx.TrackArtist ?? "",
                TimingKind = ctx.TimingKind,
                CodeLanguage = typo.CodeFlowLanguage,
                Experience = profile.ExperienceName,
                ChorusIntelligence = typo.CodeFlowChorusIntelligence,
                StoryEnabled = typo.CodeFlowStoryEnabled,
                StoryFrequency = typo.CodeFlowStoryFrequency,
                CustomStory = CustomStory,
                LyricsRevision = ctx.LyricsRevision
            };

            var doc = CodeFlowCompiler.GetOrCompile(ctx.Lines, compileOpt);

            // Multi-display companion views (Triple Left / Triple Right / Dual Companion) share the compiled doc
            if (ctx.Choreography != null
                && !ctx.Choreography.IsPrimaryStage
                && string.Equals(ctx.Choreography.Mode, "CompanionDisplay", StringComparison.OrdinalIgnoreCase))
            {
                int dispCount = ctx.Choreography.TotalDisplays > 1 ? ctx.Choreography.TotalDisplays : ctx.Choreography.ParticipantCount;
                int compIdx = ctx.Choreography.CompanionIndex >= 0
                    ? ctx.Choreography.CompanionIndex
                    : (ctx.Choreography.TotalDisplays > 1 ? ctx.Choreography.DisplayIndex : ctx.Choreography.ParticipantIndex);
                if (dispCount >= 2)
                {
                    double compMediaTime = ctx.EffectiveLyricTime;
                    UpdateCoverCrossfade(ctx.CoverArt, compMediaTime, ctx.IsSeeking);
                    if (dispCount >= 3 && compIdx == 0)
                        RenderCompanionHistoryDisplay(dc, width, height, safe, doc, ctx, theme, monoFace, uiFace, dpi);
                    else
                        RenderCompanionShowcaseDisplay(dc, width, height, safe, doc, ctx, theme, monoFace, uiFace, dpi);
                    return;
                }
            }

            double mediaTime = ctx.EffectiveLyricTime;
            bool jumped = ctx.IsSeeking || double.IsNaN(lastMediaTime) || mediaTime < lastMediaTime - 0.02 || (mediaTime - lastMediaTime) > 0.25;
            double dt = 0.016;
            if (!jumped && (mediaTime - lastMediaTime) > 0.001)
                dt = Math.Min(0.10, mediaTime - lastMediaTime);
            lastMediaTime = mediaTime;

            UpdateCoverCrossfade(ctx.CoverArt, mediaTime, jumped);

            bool isPortrait = height > width * 1.05;
            bool isUltrawide = width > height * 2.15;
            bool isMinimal = string.Equals(profile.ExperienceName, "MinimalCode", StringComparison.OrdinalIgnoreCase);
            bool isCinematic = string.Equals(profile.ExperienceName, "CinematicIDE", StringComparison.OrdinalIgnoreCase);
            bool isClassicIde = string.Equals(profile.ExperienceName, "ClassicIDE", StringComparison.OrdinalIgnoreCase);
            bool isFrameless = profile.FramelessStage;

            // Smooth vocal/energy signal for rim light sync and active row presence
            double targetVocal = ctx.Direction != null
                ? Math.Max(ctx.AudioLevel * 0.65, ctx.Direction.VocalActivity * 0.85)
                : ctx.AudioLevel;
            if (jumped || !ctx.IsPlaying)
                smoothedVocalEnergy = targetVocal;
            else
                smoothedVocalEnergy += (targetVocal - smoothedVocalEnergy) * (1.0 - Math.Exp(-dt / 0.14));

            // Full-stage background fill
            if (!ctx.IsDesktopOverlay && !ctx.HasStageAtmosphere)
            {
                Color stageBg = isMinimal ? Color.FromRgb(4, 5, 8) : theme.Background;
                dc.DrawRectangle(CodeFlowThemes.GetBrush(stageBg, 1.0), null, new Rect(0, 0, width, height));
            }
            else if (isMinimal && !ctx.IsDesktopOverlay)
            {
                dc.DrawRectangle(CodeFlowThemes.GetBrush(Color.FromRgb(4, 5, 8), 0.92), null, new Rect(0, 0, width, height));
            }

            // Full-stage IDE surface geometry driven by experience profile width fraction
            double wFrac = profile.EditorWidthFraction;
            if (isUltrawide)
                wFrac = Math.Min(wFrac, 0.72);
            double ideMaxW = safe.Bounds.Width * wFrac;
            if (ctx.IsPanorama && width > height * 2.15)
                ideMaxW = Math.Min(safe.Bounds.Width * 0.56, Math.Max(640.0, height * 1.65));
            double ideW = Math.Max(260.0, Math.Min(safe.Bounds.Width - (isFrameless ? 8.0 : 14.0), ideMaxW));
            double ideH = Math.Max(180.0, safe.Bounds.Height - (ctx.IsDesktopOverlay ? 6.0 : (isFrameless ? 8.0 : 18.0)));
            double ideLeft = safe.Bounds.Left + (safe.Bounds.Width - ideW) * 0.5;
            if (ctx.IsPanorama && ctx.SceneAnchor.HasValue)
            {
                double anchored = ctx.SceneAnchor.Value.X - ideW * 0.5;
                ideLeft = Math.Max(safe.Bounds.Left, Math.Min(safe.Bounds.Right - ideW, anchored));
            }
            double ideTop = safe.Bounds.Top + (safe.Bounds.Height - ideH) * 0.5;
            var ideRect = new Rect(ideLeft, ideTop, ideW, ideH);

            double panelScale = ComputePanelScale(width, height, isPortrait);
            double chromeOp = profile.ChromeOpacity;

            // Compute chrome visibility flags
            bool showTabs = !isMinimal && !isFrameless && profile.ShowTabs && typo.CodeFlowShowTabs && ideH >= 220;
            bool showCinematicPill = isCinematic && !isMinimal && ideH >= 180;
            bool showBread = !isMinimal && !isFrameless && profile.ShowBreadcrumb && typo.CodeFlowShowBreadcrumbs && ideH >= 260;
            bool showStatusBar = !isMinimal && !isFrameless && profile.ShowStatusBar && ideH >= 260;
            bool showOrigFooter = !isMinimal && typo.CodeFlowShowOriginalLyrics && ideH >= 200;
            bool showLineNums = !isMinimal && profile.ShowLineNumbers && typo.CodeFlowShowLineNumbers;
            bool showIndent = !isMinimal && profile.ShowIndentGuides && typo.CodeFlowShowIndentGuides;
            bool wantAlbumCard = !isMinimal && profile.AllowAlbumCard && typo.CodeFlowShowAlbumCard && ctx.CoverArt != null && ideW >= 460 && ideH >= 240;

            double topChromeH = 0;
            if (showTabs) topChromeH += 34;
            if (showCinematicPill) topChromeH += 32;
            if (showBread) topChromeH += 24;

            double bottomChromeH = 8.0;
            if (showOrigFooter) bottomChromeH += 28.0;
            if (showStatusBar) bottomChromeH += 26.0;

            var codeViewport = new Rect(
                ideRect.Left + (isFrameless ? 6.0 : 8.0),
                ideRect.Top + topChromeH + 6.0,
                Math.Max(140, ideRect.Width - (isFrameless ? 12.0 : 16.0)),
                Math.Max(90, ideRect.Bottom - (ideRect.Top + topChromeH) - bottomChromeH - 6.0));

            // Responsive typography (NO hard 30.0 DIP cap!)
            double viewportScale = ComputeViewportScale(width, height, isPortrait);
            double userScale = typo.BaseFontSize > 1.0 ? Math.Max(0.75, Math.Min(1.35, typo.BaseFontSize / 30.0)) : 1.0;

            // Peek at active line text length before building typing frame so short hero lines boost cleanly
            int peekIdx = FindPeekActiveLineIndex(doc, mediaTime);
            string peekText = (peekIdx >= 0 && peekIdx < doc.Lines.Count) ? (doc.Lines[peekIdx].FullText ?? "").Trim() : "";
            bool peekChorus = peekIdx >= 0 && peekIdx < doc.Lines.Count && (doc.Lines[peekIdx].IsChorusHeader || doc.Lines[peekIdx].IsChorusCall);
            bool isHeroShortLine = peekText.Length > 0 && peekText.Length <= 18 && (peekChorus || isCinematic || string.Equals(profile.ExperienceName, "AutomaticDirector", StringComparison.OrdinalIgnoreCase));

            double targetNom = profile.NominalFontDip1080 * viewportScale * userScale;
            if (isHeroShortLine)
            {
                double heroBoost = profile.HeroFontDip1080 * viewportScale * userScale;
                double t = peekChorus ? 0.85 : 0.45;
                targetNom = targetNom + (heroBoost - targetNom) * t;
            }
            double maxAllowedFont = profile.HeroFontDip1080 * viewportScale * 1.12;
            double minAllowedFont = width >= 480.0 ? Math.Max(15.0, profile.MinFontDip1080 * viewportScale * 0.72) : Math.Max(11.0, profile.MinFontDip1080 * viewportScale * 0.55);
            double codeFontSize = Math.Max(minAllowedFont, Math.Min(maxAllowedFont, targetNom));

            // Preliminary gutter & album reserve for horizontal fit test
            double preGutterW = showLineNums ? Math.Max(38.0, codeFontSize * 2.15) : (isMinimal ? 8.0 : 14.0);
            double albumReserve = (wantAlbumCard && !isPortrait && ideW > 620) ? (ComputeAlbumCardSize(ideW, ideH, isPortrait) + 22.0) : 16.0;
            double availCodeW = Math.Max(110.0, codeViewport.Width - preGutterW - albumReserve);

            // Shrink smoothly ONLY if active line length + expected zoom would clip horizontally (never below 15 DIP on normal viewports)
            if (peekText.Length > 0)
            {
                double expectedZoom = profile.CameraFollowStrength > 0.01 ? Math.Min(1.22, profile.BaseZoomMin + 0.06) : 1.0;
                double estLineW = peekText.Length * (codeFontSize * 0.61) * expectedZoom;
                if (estLineW > availCodeW)
                {
                    double shrinkFloor = width >= 480.0 ? 15.0 : 11.0;
                    double fittedSize = (availCodeW / Math.Max(1.0, peekText.Length * 0.61 * expectedZoom));
                    codeFontSize = Math.Max(shrinkFloor, Math.Min(codeFontSize, fittedSize));
                }
            }

            double lineStepRatio = isCinematic ? 1.48 : Math.Max(1.34, Math.Min(1.62, typo.LineSpacing > 1.2 ? typo.LineSpacing + 0.14 : 1.44));
            double lineHeight = codeFontSize * lineStepRatio;
            int fittedMax = Math.Max(3, (int)Math.Floor(codeViewport.Height / Math.Max(18.0, lineHeight)));
            int maxLinesFit = Math.Max(3, Math.Min(isPortrait ? Math.Max(profile.TargetVisibleLines + 4, 10) : (profile.TargetVisibleLines + 2), fittedMax));

            var typingFrame = typingEngine.Evaluate(doc, mediaTime, ctx.IsPlaying, jumped, ctx.ReducedMotion, typo, maxLinesFit, mediaTime);

            // Filter visible lines to eliminate blank numbered future rows and match profile history/future budget
            var filteredLines = FilterVisibleLines(typingFrame.VisibleLines, profile);
            double gutterW = showLineNums ? Math.Max(38.0, codeFontSize * 2.15) : (isMinimal ? 8.0 : 14.0);
            double codeTextW = Math.Max(100.0, codeViewport.Width - gutterW - albumReserve);

            // Measure active line & cursor position cleanly inside local code coordinates BEFORE camera push
            int activeVisIndex = -1;
            for (int i = 0; i < filteredLines.Count; i++)
            {
                if (filteredLines[i].IsActiveLine)
                {
                    activeVisIndex = i;
                    break;
                }
            }

            var formattedEntries = new List<CodeFlowFormattedEntry>(filteredLines.Count);
            var lineRectsLocal = new List<Rect>(filteredLines.Count);
            double totalStackH = 0;

            for (int i = 0; i < filteredLines.Count; i++)
            {
                var vs = filteredLines[i];
                double alpha = ComputeLineDepthAlpha(i, activeVisIndex, vs, isCinematic, profile.DepthFalloffStrength, typo.SecondaryOpacity);
                var entry = perfCache.GetOrBuildLine(
                    doc.DocumentKey,
                    vs.Line,
                    vs.VisibleCharCount,
                    codeFontSize,
                    codeTextW,
                    lineHeight,
                    alpha,
                    theme,
                    monoFace,
                    dpi);
                formattedEntries.Add(entry);
                double rowH = Math.Ceiling(entry.MeasuredHeight) + 2.0;
                lineRectsLocal.Add(new Rect(gutterW, totalStackH, codeTextW, rowH));
                totalStackH += rowH;
            }

            double rx0 = codeViewport.Left;
            double ry0 = codeViewport.Top;
            Point cursorInViewport = new Point(gutterW, 0);
            Rect activeLocalRect = activeVisIndex >= 0 ? lineRectsLocal[activeVisIndex] : new Rect(gutterW, 0, codeTextW * 0.5, lineHeight);
            if (activeVisIndex >= 0)
            {
                var actEntry = formattedEntries[activeVisIndex];
                var actState = filteredLines[activeVisIndex];
                Point measured = CodeFlowPerformanceCache.MeasureCursorPosition(actEntry, actState.Line, actState.VisibleCharCount, codeFontSize);
                cursorInViewport = new Point(activeLocalRect.Left + measured.X, activeLocalRect.Top + measured.Y);
            }

            double desiredActiveYFrac = profile.ActiveLineOpticalY;
            double yCenterOffset = Math.Max(0.0, (codeViewport.Height - totalStackH) * desiredActiveYFrac);
            if (activeVisIndex >= 0 && totalStackH > codeViewport.Height)
            {
                double desiredActiveY = codeViewport.Height * desiredActiveYFrac;
                yCenterOffset = Math.Max(codeViewport.Height - totalStackH, Math.Min(0.0, desiredActiveY - activeLocalRect.Top));
            }
            else if (activeVisIndex >= 0)
            {
                double desiredActiveY = codeViewport.Height * desiredActiveYFrac - activeLocalRect.Height * 0.5;
                yCenterOffset = Math.Max(0.0, Math.Min(Math.Max(0.0, codeViewport.Height - totalStackH), desiredActiveY - activeLocalRect.Top));
            }

            cursorInViewport = new Point(cursorInViewport.X, yCenterOffset + cursorInViewport.Y);

            // Detect active story event (respecting experience popup preferences)
            var rawStory = (!isMinimal && typo.CodeFlowStoryEnabled)
                ? CodeFlowStoryDirector.FindActiveEvent(doc, mediaTime, typo)
                : null;
            CodeFlowStoryEvent activeStory = FilterStoryForProfile(rawStory, profile);

            bool isChorusActive = activeVisIndex >= 0 && (filteredLines[activeVisIndex].Line.IsChorusHeader || filteredLines[activeVisIndex].Line.IsChorusCall);
            bool isOutro = ctx.Lines != null && ctx.Lines.Count > 0 && ctx.ActiveLineIndex >= ctx.Lines.Count - 2 && ctx.LineProgress > 0.45;
            bool isLongWord = !string.IsNullOrEmpty(typingFrame.ActiveWordText) && typingFrame.ActiveWordText.Trim().Length >= 8;
            bool disableCamera = ctx.ReducedMotion || isClassicIde || isMinimal || !typo.CodeFlowCameraEnabled || profile.CameraFollowStrength <= 0.001;

            var cam = cameraDirector.Update(
                typingFrame,
                codeViewport,
                cursorInViewport,
                ctx.Bass,
                isChorusActive,
                jumped,
                disableCamera,
                dt,
                typo,
                profile,
                activeStory,
                ctx.Direction,
                isOutro,
                isLongWord);

            // Draw surface frame / atmospheric parallax aura BEHIND code
            if (isCinematic && !isMinimal)
            {
                DrawParallaxAlbumAura(dc, ideRect, cam, theme, ctx.ReducedMotion || typo.CodeFlowReducedGlow);
            }
            else if (!isMinimal && !isFrameless)
            {
                DrawFramedIdeSurface(dc, ideRect, theme, ctx, chromeOp);
            }

            // Draw top chrome (outside camera transform)
            double curTop = ideRect.Top;
            if (showTabs)
            {
                var tabRect = new Rect(ideRect.Left, curTop, ideRect.Width, 34);
                DrawTabsBar(dc, tabRect, doc, theme, monoFace, uiFace, ctx.IsPlaying, chromeOp, dpi);
                curTop += 34;
            }
            if (showCinematicPill)
            {
                DrawCinematicFilePill(dc, new Point(ideRect.Left + 14, curTop + 6), doc, profile, theme, monoFace, ctx.IsPlaying, chromeOp, dpi);
                curTop += 32;
            }
            if (showBread)
            {
                var breadRect = new Rect(ideRect.Left, curTop, ideRect.Width, 24);
                DrawSmallLabel(dc, doc.Breadcrumb, new Point(breadRect.Left + 16, breadRect.Top + 4),
                    11.5, monoFace, theme.Comment, 0.88 * chromeOp, breadRect.Width - 32, dpi);
                dc.DrawLine(CodeFlowThemes.GetPen(theme.IndentGuide, 0.42 * chromeOp, 1.0),
                    new Point(ideRect.Left + 12, breadRect.Bottom), new Point(ideRect.Right - 12, breadRect.Bottom));
                curTop += 24;
            }

            // Build exact camera transform Matrix (identical to ScaleAt then Translate)
            Matrix camMatrix = Matrix.Identity;
            if (Math.Abs(cam.Zoom - 1.0) > 0.001)
                camMatrix.ScaleAt(cam.Zoom, cam.Zoom, cam.PivotX, cam.PivotY);
            if (Math.Abs(cam.OffsetX) > 0.05 || Math.Abs(cam.OffsetY) > 0.05)
                camMatrix.Translate(cam.OffsetX, cam.OffsetY);

            if (cachedClipGeo == null || cachedClipRect != codeViewport)
            {
                cachedClipRect = codeViewport;
                cachedClipGeo = new RectangleGeometry(codeViewport);
                cachedClipGeo.Freeze();
            }
            dc.PushClip(cachedClipGeo);
            if (!camMatrix.IsIdentity)
            {
                var matXform = new MatrixTransform(camMatrix);
                matXform.Freeze();
                dc.PushTransform(matXform);
            }
            else
            {
                dc.PushTransform(Transform.Identity);
            }

            double indentUnitPx = codeFontSize * 0.60 * 4.0;
            Rect activeDrawnBounds = Rect.Empty;
            Point activeCursorWorld = new Point(0, 0);
            var drawnLineEntries = new List<CodeFlowFormattedEntry>(filteredLines.Count);
            var drawnLineRects = new List<Rect>(filteredLines.Count);
            string lastRevealedGrapheme = "";
            double cursorFlashApplied = 0.0;

            for (int i = 0; i < filteredLines.Count; i++)
            {
                var vs = filteredLines[i];
                var entry = formattedEntries[i];
                double rx = rx0 + gutterW;
                double ry = ry0 + yCenterOffset + lineRectsLocal[i].Top;
                double visH = entry.Formatted != null ? Math.Max(1.0, Math.Min(entry.MeasuredHeight, entry.Formatted.Height)) : entry.MeasuredHeight;
                var drawRect = new Rect(rx, ry, Math.Max(1.0, Math.Min(codeTextW, entry.MeasuredWidth)), visH);
                drawnLineEntries.Add(entry);
                drawnLineRects.Add(drawRect);

                if (vs.IsActiveLine)
                {
                    activeDrawnBounds = new Rect(rx, ry, Math.Max(12.0, entry.MeasuredWidth), entry.MeasuredHeight);
                    double rowFocusAlpha = 0.80 + 0.20 * Math.Min(1.0, smoothedVocalEnergy * 1.4);
                    if (isMinimal)
                    {
                        dc.DrawRoundedRectangle(
                            CodeFlowThemes.GetBrush(Color.FromRgb(255, 255, 255), 0.035 * rowFocusAlpha),
                            null,
                            new Rect(codeViewport.Left + 2, ry - 2, codeViewport.Width - 4, entry.MeasuredHeight + 4), 6, 6);
                    }
                    else
                    {
                        double plateOpacity = isCinematic ? 0.56 : 0.72;
                        dc.DrawRoundedRectangle(
                            CodeFlowThemes.GetBrush(theme.ActiveLine, plateOpacity * rowFocusAlpha),
                            CodeFlowThemes.GetPen(theme.BorderAccent, isCinematic ? 0.22 : 0.16, 0.85),
                            new Rect(codeViewport.Left + 2, ry - 2, codeViewport.Width - 4, entry.MeasuredHeight + 4), 6, 6);
                        // Crisp left accent pill highlighting the active line
                        dc.DrawRoundedRectangle(
                            CodeFlowThemes.GetBrush(theme.Cursor, 0.92),
                            null,
                            new Rect(codeViewport.Left + 2, ry + 2, 3.5, Math.Max(10.0, entry.MeasuredHeight - 4)), 1.8, 1.8);
                    }

                    // Layer 6 of cursor: recently typed character accent glow (60-140ms fade, never accumulates)
                    if (typingFrame.LastRevealedCharLength > 0 && vs.VisibleCharCount > 0)
                    {
                        int repStart = Math.Max(0, typingFrame.LastRevealedCharStart);
                        int repLen = Math.Max(1, typingFrame.LastRevealedCharLength);
                        string lineTxtAll = vs.Line.FullText ?? "";
                        if (repStart < lineTxtAll.Length)
                        {
                            int safeRepLen = Math.Min(repLen, lineTxtAll.Length - repStart);
                            if (safeRepLen > 0)
                                lastRevealedGrapheme = lineTxtAll.Substring(repStart, safeRepLen);
                        }
                    }
                    double rawFlash = typo.CodeFlowDisableFlashing ? 0.0 : typingFrame.RecentCharFlashAlpha;
                    if (rawFlash > 0.02 && typingFrame.LastRevealedCharLength > 0 && vs.VisibleCharCount > 0)
                    {
                        int flashStart = Math.Max(0, typingFrame.LastRevealedCharStart);
                        int flashLen = Math.Max(1, typingFrame.LastRevealedCharLength);
                        if (flashStart < vs.VisibleCharCount)
                        {
                            Rect charBounds = CodeFlowPerformanceCache.MeasureSpanBounds(entry, flashStart, flashLen);
                            if (!charBounds.IsEmpty && charBounds.Width > 0.5)
                            {
                                cursorFlashApplied = Math.Max(0.0, Math.Min(1.0, rawFlash));
                                var glowRect = new Rect(rx + charBounds.Left - 2.0, ry + charBounds.Top, charBounds.Width + 4.0, Math.Max(codeFontSize * 1.15, charBounds.Height));
                                dc.DrawRoundedRectangle(
                                    CodeFlowThemes.GetBrush(theme.Cursor, 0.18 * cursorFlashApplied),
                                    null,
                                    glowRect, 4.0, 4.0);
                            }
                        }
                    }
                }

                // Gutter line number & optional chorus/story breakpoint
                if (showLineNums)
                {
                    string numStr = vs.Line.LineNumber.ToString("00");
                    Color numCol = vs.IsActiveLine ? theme.LineNumberActive : theme.LineNumber;
                    double numAlpha = vs.IsActiveLine ? 0.96 : (vs.IsFutureLine ? 0.24 : Math.Max(0.28, 0.72 * chromeOp));
                    DrawSmallLabel(dc, numStr, new Point(codeViewport.Left + 11, ry + Math.Max(0, (lineHeight - codeFontSize * 0.72) * 0.35)),
                        Math.Max(10.5, Math.Min(18.0, codeFontSize * 0.54)), monoFace, numCol, numAlpha, gutterW - 12, dpi);

                    if (vs.Line.HasBreakpoint || vs.Line.IsChorusHeader)
                    {
                        dc.DrawEllipse(CodeFlowThemes.GetBrush(theme.Cursor, 0.92), null,
                            new Point(codeViewport.Left + 7, ry + lineHeight * 0.46), 3.2, 3.2);
                    }
                }

                // Subtle vertical indentation guides
                if (showIndent && vs.Line.IndentLevel > 0)
                {
                    for (int g = 1; g <= vs.Line.IndentLevel; g++)
                    {
                        double gx = rx + (g - 1) * indentUnitPx + 3;
                        dc.DrawLine(CodeFlowThemes.GetPen(theme.IndentGuide, vs.IsActiveLine ? 0.52 * chromeOp : 0.24 * chromeOp, 1.0),
                            new Point(gx, ry + 1), new Point(gx, ry + entry.MeasuredHeight - 1));
                    }
                }

                if (!vs.IsFutureLine && vs.VisibleCharCount > 0)
                {
                    dc.DrawText(entry.Formatted, new Point(rx, ry));
                }
                else if (vs.IsFutureLine && vs.Line.FullText == "}")
                {
                    // Subtle closing brace anchor (not a blank numbered row)
                    DrawSmallLabel(dc, "}", new Point(rx, ry), codeFontSize, monoFace, theme.Bracket, 0.32, codeTextW, dpi);
                }

                if (vs.IsActiveLine)
                {
                    // Strictly AFTER last visible grapheme, never covering typed characters
                    Point relCursor = CodeFlowPerformanceCache.MeasureCursorPosition(entry, vs.Line, vs.VisibleCharCount, codeFontSize);
                    double cx = rx + relCursor.X + (vs.VisibleCharCount > 0 ? 3.5 : 0.0);
                    double cy = ry + relCursor.Y;
                    activeCursorWorld = new Point(cx, cy);

                    // Ghost text / Auto-close suffix following live cursor
                    string suffix = !string.IsNullOrEmpty(vs.GhostSuffix) ? vs.GhostSuffix : vs.AutoCloseSuffix;
                    if (!string.IsNullOrEmpty(suffix) && !isMinimal)
                    {
                        double charW = Math.Max(6.0, codeFontSize * 0.60);
                        double ghostOffset = typo.CodeFlowCursorStyle == "Block" ? charW * 0.96 : 6.0;
                        DrawSmallLabel(dc, suffix, new Point(cx + ghostOffset, cy),
                            codeFontSize, monoFace, theme.GhostText, 0.50, Math.Max(20.0, codeTextW - (cx - rx) - ghostOffset), dpi);
                    }

                    // 6-Layer Premium Cursor
                    DrawSixLayerCursor(dc, doc.DocumentKey, vs.Line.LineNumber, cx, cy, codeFontSize, lineHeight, dt, jumped, typingFrame, theme, profile, typo, ctx, isMinimal);
                }
            }

            dc.Pop(); // camera transform
            dc.Pop(); // codeViewport clip

            // Transform active line bounds & cursor world position through the exact camera Matrix into screen coords
            Rect activeLineScreenRect = TransformRect(activeDrawnBounds, camMatrix);
            Point cursorScreenPos = !activeDrawnBounds.IsEmpty ? camMatrix.Transform(activeCursorWorld) : new Point(codeViewport.Left, codeViewport.Top);

            // Upgraded Album Artwork Card (screen space, smart non-overlapping placement, 0.35s crossfade)
            Rect albumCardScreenRect = Rect.Empty;
            if (wantAlbumCard)
            {
                albumCardScreenRect = DrawAlbumCardOverlay(dc, ideRect, activeLineScreenRect, ctx, theme, uiFace, isPortrait, chromeOp, dpi);
            }

            // Story Widgets rendered in SCREEN SPACE AFTER dc.Pop() of camera transform!
            Rect activeWidgetScreenRect = Rect.Empty;
            CodeFlowWidgetKind renderedWidgetKind = CodeFlowWidgetKind.None;
            if (!isMinimal && activeStory != null && !activeLineScreenRect.IsEmpty)
            {
                var widgetHostRect = new Rect(ideRect.Left + 8, codeViewport.Top, Math.Max(140, ideRect.Width - 16), Math.Max(90, ideRect.Bottom - codeViewport.Top - bottomChromeH));
                if (cachedWidgetClipGeo == null || cachedWidgetClipRect != widgetHostRect)
                {
                    cachedWidgetClipRect = widgetHostRect;
                    cachedWidgetClipGeo = new RectangleGeometry(widgetHostRect);
                    cachedWidgetClipGeo.Freeze();
                }
                dc.PushClip(cachedWidgetClipGeo);
                activeWidgetScreenRect = CodeFlowWidgetRenderer.RenderActiveWidget(
                    dc,
                    widgetHostRect,
                    activeLineScreenRect,
                    cursorScreenPos,
                    albumCardScreenRect,
                    activeStory,
                    mediaTime,
                    codeFontSize,
                    monoFace,
                    theme,
                    perfCache,
                    dpi,
                    isMinimal,
                    panelScale);
                dc.Pop();
                if (!activeWidgetScreenRect.IsEmpty)
                    renderedWidgetKind = activeStory.Kind;
            }

            // Optional Original Lyric footer line (never reveal upcoming lyric before vocal line StartTime)
            if (showOrigFooter && activeVisIndex >= 0 && mediaTime >= filteredLines[activeVisIndex].Line.StartTime)
            {
                string origLyric = (filteredLines[activeVisIndex].Line.OriginalLyricText ?? "").Trim();
                if (!string.IsNullOrEmpty(origLyric))
                {
                    double origY = ideRect.Bottom - (showStatusBar ? 50.0 : 28.0);
                    DrawSmallLabel(dc, origLyric, new Point(ideRect.Left + 18, origY),
                        Math.Max(11.5, Math.Min(16.0, 12.5 * panelScale)), uiFace, theme.Comment, 0.90, ideRect.Width - 36, dpi);
                }
            }

            // Optional Status Bar (ClassicIDE / StoryMode)
            if (showStatusBar)
            {
                DrawStatusBar(dc, new Rect(ideRect.Left, ideRect.Bottom - 26.0, ideRect.Width, 26.0),
                    doc, profile, typingFrame, ctx, theme, monoFace, chromeOp, dpi);
            }

            // Populate ctx.OutLightCue so ambient rim lighting shares the exact visual world
            double anchorT = codeTextW > 1.0 ? Math.Max(0.10, Math.Min(0.90, 0.10 + 0.80 * ((cursorScreenPos.X - codeViewport.Left) / codeViewport.Width))) : 0.50;
            Color rimColor = ColorScience.LerpOklab(theme.BorderAccent, theme.Cursor, isChorusActive ? 0.55 : 0.28);
            ctx.OutLightCue.Active = !isMinimal && !typingFrame.IsInstrumentalOrBeforeFirst;
            ctx.OutLightCue.AccentColor = rimColor;
            ctx.OutLightCue.PulseStrength = Math.Max(0.0, Math.Min(1.0, smoothedVocalEnergy * 0.65 + ctx.Bass * 0.35 + cursorFlashApplied * 0.18));
            ctx.OutLightCue.BreathAmount = Math.Max(0.0, Math.Min(1.0, smoothedVocalEnergy));
            ctx.OutLightCue.AnchorPerimeterT = anchorT;

            // Update Frame Telemetry every frame
            LastFrameTelemetry = new CodeFlowFrameTelemetry
            {
                ActiveExperience = profile.ExperienceName,
                EffectiveFontSizeDip = codeFontSize,
                CameraMode = cam.Mode,
                CameraZoom = cam.Zoom,
                CameraOffsetX = cam.OffsetX,
                CameraOffsetY = cam.OffsetY,
                VisibleLineCount = filteredLines.Count,
                CodeViewportRect = codeViewport,
                ActiveLineScreenRect = activeLineScreenRect,
                CursorScreenPoint = cursorScreenPos,
                ActiveWidgetKind = renderedWidgetKind,
                ActiveWidgetScreenRect = activeWidgetScreenRect,
                AlbumCardScreenRect = albumCardScreenRect,
                ActiveLoopIteration = typingFrame.ActiveLoopIteration,
                ActiveLoopTotal = typingFrame.ActiveLoopTotal,
                TabsVisible = showTabs || showCinematicPill,
                BreadcrumbVisible = showBread,
                StatusBarVisible = showStatusBar,
                LineNumbersVisible = showLineNums,
                FramingWasClamped = cam.FramingWasClamped,
                CursorFlashAlpha = cursorFlashApplied,
                LastRevealedGraphemeText = lastRevealedGrapheme
            };

            // Record diagnostic state & visible block bounds for framework & regression suites
            RecordDiagnosticsAndLayout(ctx, doc, typingFrame, filteredLines, drawnLineEntries, drawnLineRects, activeLineScreenRect, activeDrawnBounds, codeViewport, codeFontSize, theme, safe, camMatrix);
        }

        List<CodeFlowLineVisualState> FilterVisibleLines(List<CodeFlowLineVisualState> raw, CodeFlowExperienceProfile profile)
        {
            if (raw == null || raw.Count == 0)
                return new List<CodeFlowLineVisualState>();

            int activeIdx = -1;
            for (int i = 0; i < raw.Count; i++)
            {
                if (raw[i].IsActiveLine) { activeIdx = i; break; }
            }
            if (activeIdx < 0)
                return raw;

            int histStart = Math.Max(0, activeIdx - Math.Max(1, profile.MaxHistoryLines));
            int futureKeep = Math.Max(0, Math.Min(1, profile.FutureSlots));
            var result = new List<CodeFlowLineVisualState>(Math.Min(raw.Count, profile.MaxHistoryLines + futureKeep + 2));

            for (int i = histStart; i <= activeIdx; i++)
                result.Add(raw[i]);

            int keptFuture = 0;
            bool keptClosingBrace = false;
            for (int i = activeIdx + 1; i < raw.Count; i++)
            {
                var vs = raw[i];
                if (vs.Line != null && vs.Line.FullText == "}")
                {
                    if (!keptClosingBrace)
                    {
                        result.Add(vs);
                        keptClosingBrace = true;
                    }
                    continue;
                }
                if (vs.IsFutureLine)
                {
                    if (keptFuture < futureKeep)
                    {
                        result.Add(vs);
                        keptFuture++;
                    }
                }
                else
                {
                    result.Add(vs);
                }
            }
            return result;
        }

        static double ComputeLineDepthAlpha(int index, int activeVisIndex, CodeFlowLineVisualState vs, bool isCinematic, double depthStrength, double secondaryOpt)
        {
            if (vs.IsActiveLine) return 1.0;
            if (vs.IsFutureLine) return vs.Line != null && vs.Line.FullText == "}" ? 0.30 : 0.0;
            if (activeVisIndex < 0) return Math.Max(0.42, secondaryOpt * 0.90);

            int dist = Math.Abs(index - activeVisIndex);
            double baseA;
            if (dist == 1) baseA = isCinematic ? 0.56 : 0.72;
            else if (dist == 2) baseA = isCinematic ? 0.34 : 0.48;
            else baseA = 0.28;

            double flatA = Math.Max(0.45, Math.Min(0.82, secondaryOpt * 1.15));
            double blend = Math.Max(0.0, Math.Min(1.0, depthStrength));
            return flatA + (baseA - flatA) * blend;
        }

        static CodeFlowStoryEvent FilterStoryForProfile(CodeFlowStoryEvent ev, CodeFlowExperienceProfile profile)
        {
            if (ev == null) return null;
            if (profile.AllowFloatingPopups) return ev;
            if (ev.Kind == CodeFlowWidgetKind.SearchPanel
                || ev.Kind == CodeFlowWidgetKind.Autocomplete
                || ev.Kind == CodeFlowWidgetKind.FindAndReplace)
                return null;
            return ev;
        }

        static int FindPeekActiveLineIndex(CodeFlowDocument doc, double mediaTime)
        {
            if (doc == null || doc.Lines == null || doc.Lines.Count == 0) return -1;
            int best = -1;
            for (int i = 0; i < doc.Lines.Count; i++)
            {
                var ln = doc.Lines[i];
                if (ln.RevealStartTime <= mediaTime + 0.05) best = i;
                else break;
            }
            return best;
        }

        static double ComputeViewportScale(double width, double height, bool isPortrait)
        {
            if (isPortrait)
                return Math.Max(0.42, Math.Min(2.2, Math.Min(width / 1080.0, height / 1920.0) * 1.05));
            return Math.Max(0.42, Math.Min(2.5, Math.Min(width / 1920.0, height / 1080.0)));
        }

        static double ComputePanelScale(double width, double height, bool isPortrait)
        {
            double s = isPortrait ? (width / 1080.0) : Math.Min(width / 1920.0, height / 1080.0);
            return Math.Max(0.75, Math.Min(1.85, s));
        }

        static double ComputeAlbumCardSize(double ideW, double ideH, bool isPortrait)
        {
            if (isPortrait) return Math.Max(46.0, Math.Min(68.0, ideH * 0.08));
            return Math.Max(118.0, Math.Min(186.0, Math.Min(ideW * 0.145, ideH * 0.25)));
        }

        static Rect TransformRect(Rect r, Matrix m)
        {
            if (r.IsEmpty) return Rect.Empty;
            if (m.IsIdentity) return r;
            Point p1 = m.Transform(r.TopLeft);
            Point p2 = m.Transform(r.BottomRight);
            return new Rect(p1, p2);
        }

        void UpdateCoverCrossfade(ImageSource cover, double mediaTime, bool jumped)
        {
            double dtClock = double.IsNaN(lastCoverClockTime) ? 0.016 : Math.Max(0.0, mediaTime - lastCoverClockTime);
            lastCoverClockTime = mediaTime;
            if (ReferenceEquals(cover, activeCoverRef)) return;
            if (jumped || activeCoverRef == null || dtClock > 2.0)
            {
                previousCoverRef = null;
                activeCoverRef = cover;
                coverFadeStartTime = -10.0;
                return;
            }
            previousCoverRef = activeCoverRef;
            activeCoverRef = cover;
            coverFadeStartTime = mediaTime;
        }

        void DrawFramedIdeSurface(DrawingContext dc, Rect ideRect, CodeFlowThemePalette theme, LyricFrameContext ctx, double chromeOp)
        {
            double borderGlow = (0.18 + 0.26 * Math.Max(ctx.Bass, ctx.Energy * 0.65)) * Math.Max(0.30, theme.GlowMultiplier) * Math.Max(0.45, chromeOp);
            if (theme.GlowMultiplier > 0.15 && borderGlow > 0.14)
            {
                dc.DrawRoundedRectangle(null,
                    CodeFlowThemes.GetPen(theme.BorderAccent, Math.Min(0.24, borderGlow * 0.42), 3.0),
                    new Rect(ideRect.Left - 1.5, ideRect.Top - 1.5, ideRect.Width + 3.0, ideRect.Height + 3.0), 13, 13);
            }
            dc.DrawRoundedRectangle(
                CodeFlowThemes.GetBrush(theme.EditorSurface, ctx.IsDesktopOverlay ? 0.90 : 1.0),
                CodeFlowThemes.GetPen(theme.BorderAccent, Math.Min(0.46, borderGlow), 1.0),
                ideRect, 12, 12);

            // Subtle top highlight sheen line
            dc.DrawLine(
                CodeFlowThemes.GetPen(theme.BorderAccent, Math.Min(0.55, 0.26 + 0.22 * chromeOp), 1.0),
                new Point(ideRect.Left + 24, ideRect.Top + 0.6),
                new Point(ideRect.Right - 24, ideRect.Top + 0.6));
        }

        void DrawParallaxAlbumAura(DrawingContext dc, Rect ideRect, CodeFlowCameraState cam, CodeFlowThemePalette theme, bool reducedGlow)
        {
            if (reducedGlow) return;
            // Compact focal aura behind active typing zone (avoids 2M+ pixel full-screen software alpha-blend cost)
            Color auraCol = ColorScience.LerpOklab(theme.BorderAccent, theme.Cursor, 0.30);
            uint auraKey = ((uint)auraCol.R << 16) | ((uint)auraCol.G << 8) | auraCol.B;
            if (cachedAuraBrush == null || cachedAuraKey != auraKey)
            {
                var g = new RadialGradientBrush(
                    Color.FromArgb(46, auraCol.R, auraCol.G, auraCol.B),
                    Color.FromArgb(0, auraCol.R, auraCol.G, auraCol.B));
                g.Center = new Point(0.5, 0.5);
                g.RadiusX = 0.5;
                g.RadiusY = 0.5;
                g.Freeze();
                cachedAuraBrush = g;
                cachedAuraKey = auraKey;
            }
            double cx = ideRect.Left + ideRect.Width * 0.44 - cam.OffsetX * 0.16;
            double cy = ideRect.Top + ideRect.Height * 0.46 - cam.OffsetY * 0.16;
            dc.DrawEllipse(cachedAuraBrush, null, new Point(cx, cy), Math.Min(300.0, ideRect.Width * 0.22), Math.Min(165.0, ideRect.Height * 0.22));
        }

        void DrawCinematicFilePill(DrawingContext dc, Point origin, CodeFlowDocument doc, CodeFlowExperienceProfile profile, CodeFlowThemePalette theme, Typeface monoFace, bool isPlaying, double chromeOp, double dpi)
        {
            double alpha = Math.Max(0.32, Math.Min(0.85, chromeOp + 0.18));
            string label = doc.FileName;
            double pillW = Math.Min(280, Math.Max(130, label.Length * 7.6 + 44));
            var pill = new Rect(origin.X, origin.Y, pillW, 24);
            dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.ChromeSurface, 0.55 * alpha),
                CodeFlowThemes.GetPen(theme.BorderAccent, 0.28 * alpha, 0.9), pill, 12, 12);
            dc.DrawEllipse(CodeFlowThemes.GetBrush(isPlaying ? theme.Cursor : theme.Comment, 0.92 * alpha), null,
                new Point(pill.Left + 12, pill.Top + 12), 3.2, 3.2);
            DrawSmallLabel(dc, label, new Point(pill.Left + 22, pill.Top + 4), 11.2, monoFace, theme.PrimaryText, 0.90 * alpha, pillW - 30, dpi);
        }

        void DrawSixLayerCursor(
            DrawingContext dc,
            string docKey,
            int lineNumber,
            double cx,
            double cy,
            double codeFontSize,
            double lineHeight,
            double dt,
            bool jumped,
            CodeFlowTypingFrame typingFrame,
            CodeFlowThemePalette theme,
            CodeFlowExperienceProfile profile,
            LyricTypographyOptions typo,
            LyricFrameContext ctx,
            bool isMinimal)
        {
            double cSize = typo != null ? Math.Max(0.7, Math.Min(1.5, typo.CodeFlowCursorSize)) : 1.0;
            double glowBase = (typo != null ? typo.CodeFlowCursorGlow : 0.75) * theme.GlowMultiplier * profile.CursorGlowMultiplier;
            if (isMinimal) glowBase *= 0.55;
            string style = typo != null ? typo.CodeFlowCursorStyle : "Block";
            Color cursorColor = theme.Cursor;

            double cellW = Math.Max(7.0, codeFontSize * 0.58 * cSize);
            double cellH = Math.Max(14.0, codeFontSize * 1.16 * cSize);
            double cyTop = cy + Math.Max(0, (lineHeight - cellH) * 0.14);
            double alpha = typingFrame.CursorBlinkAlpha;

            // Update Layer 1 motion trail state (never stretches across lines or wraps)
            bool sameLine = !jumped && string.Equals(prevCursorDocKey, docKey ?? "", StringComparison.Ordinal)
                && prevCursorLine == lineNumber
                && !double.IsNaN(prevCursorWorldX)
                && Math.Abs(cy - prevCursorWorldY) < lineHeight * 0.45;
            if (sameLine && !typingFrame.IsPausedIdle && !ctx.ReducedMotion && !typo.CodeFlowDisableFlashing)
            {
                double dxMove = cx - prevCursorWorldX;
                if (dxMove > 1.5 && dxMove < codeFontSize * 6.0)
                {
                    if (double.IsNaN(trailTailX) || trailTailX < cx - codeFontSize * 3.4)
                        trailTailX = prevCursorWorldX;
                    trailAlpha = Math.Min(0.42, trailAlpha + 0.24);
                }
                else
                {
                    trailAlpha *= Math.Exp(-dt / 0.085);
                    if (!double.IsNaN(trailTailX))
                        trailTailX += (cx - trailTailX) * (1.0 - Math.Exp(-dt / 0.075));
                }
            }
            else
            {
                trailTailX = cx;
                trailAlpha = 0.0;
            }
            prevCursorDocKey = docKey ?? "";
            prevCursorLine = lineNumber;
            prevCursorWorldX = cx;
            prevCursorWorldY = cy;

            // Layer 1: Short restrained horizontal motion trail behind moving cursor
            if (trailAlpha > 0.03 && !double.IsNaN(trailTailX) && cx - trailTailX > 2.0)
            {
                double tLen = Math.Min(codeFontSize * 1.35, cx - trailTailX);
                var trailRect = new Rect(cx - tLen, cyTop + cellH * 0.28, tLen, cellH * 0.44);
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(cursorColor, trailAlpha * 0.24), null, trailRect, 3.0, 3.0);
            }

            double flashBoost = typo.CodeFlowDisableFlashing ? 0.0 : typingFrame.RecentCharFlashAlpha * 0.30;
            double pulseBoost = typingFrame.HasNewCharacterFlash ? 0.20 : 0.0;
            double audioBoost = Math.Min(0.24, ctx.Bass * 0.24);
            double totalGlow = Math.Min(1.0, glowBase * (0.52 + pulseBoost + flashBoost + audioBoost));

            // Layer 2: Outer radial halo
            if (totalGlow > 0.05)
            {
                byte outerA = (byte)Math.Min(175, (int)Math.Round(totalGlow * 12.0) * 10);
                uint outerKey = ((uint)outerA << 24) | ((uint)cursorColor.R << 16) | ((uint)cursorColor.G << 8) | cursorColor.B;
                if (cachedOuterHaloBrush == null || cachedOuterHaloKey != outerKey)
                {
                    var halo = new RadialGradientBrush(
                        Color.FromArgb(outerA, cursorColor.R, cursorColor.G, cursorColor.B),
                        Color.FromArgb(0, cursorColor.R, cursorColor.G, cursorColor.B));
                    halo.Center = new Point(0.5, 0.5);
                    halo.RadiusX = 0.5;
                    halo.RadiusY = 0.5;
                    halo.Freeze();
                    cachedOuterHaloBrush = halo;
                    cachedOuterHaloKey = outerKey;
                }
                double rOuter = cellW * (2.0 + 0.65 * totalGlow);
                dc.DrawEllipse(cachedOuterHaloBrush, null, new Point(cx + cellW * 0.42, cyTop + cellH * 0.50), rOuter, cellH * 0.96);

                // Layer 3: Tighter inner bloom
                byte innerA = (byte)Math.Min(215, (int)Math.Round(totalGlow * 16.0) * 10);
                uint innerKey = ((uint)innerA << 24) | ((uint)cursorColor.R << 16) | ((uint)cursorColor.G << 8) | cursorColor.B;
                if (cachedInnerBloomBrush == null || cachedInnerBloomKey != innerKey)
                {
                    var bloom = new RadialGradientBrush(
                        Color.FromArgb(innerA, cursorColor.R, cursorColor.G, cursorColor.B),
                        Color.FromArgb(0, cursorColor.R, cursorColor.G, cursorColor.B));
                    bloom.Center = new Point(0.5, 0.5);
                    bloom.RadiusX = 0.5;
                    bloom.RadiusY = 0.5;
                    bloom.Freeze();
                    cachedInnerBloomBrush = bloom;
                    cachedInnerBloomKey = innerKey;
                }
                dc.DrawEllipse(cachedInnerBloomBrush, null, new Point(cx + cellW * 0.42, cyTop + cellH * 0.50), cellW * 1.15, cellH * 0.64);
            }

            // Layer 4 & Layer 5: Colored Block/Bar/Underline cursor + crisp white inner core highlight
            if (style == "Bar")
            {
                double barW = Math.Max(3.0, 3.6 * cSize);
                var barRect = new Rect(cx, cyTop, barW, cellH);
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(cursorColor, alpha), null, barRect, 1.8, 1.8);
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(Colors.White, 0.72 * alpha), null,
                    new Rect(cx + barW * 0.28, cyTop + 2.0, Math.Max(1.0, barW * 0.44), Math.Max(6.0, cellH - 4.0)), 1.0, 1.0);
            }
            else if (style == "Underline")
            {
                double ulH = Math.Max(3.2, 3.8 * cSize);
                var ulRect = new Rect(cx, cyTop + cellH - ulH, cellW * 1.08, ulH);
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(cursorColor, alpha), null, ulRect, 1.6, 1.6);
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(Colors.White, 0.75 * alpha), null,
                    new Rect(cx + 2.0, cyTop + cellH - ulH + 0.8, Math.Max(4.0, cellW * 1.08 - 4.0), Math.Max(1.0, ulH * 0.36)), 0.8, 0.8);
            }
            else
            {
                var blkRect = new Rect(cx + 0.5, cyTop, cellW * 0.86, cellH);
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(cursorColor, 0.90 * alpha),
                    CodeFlowThemes.GetPen(Colors.White, 0.38 * alpha, 0.9), blkRect, 2.8, 2.8);
                // Crisp vertical white inner core stripe
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(Colors.White, 0.55 * alpha), null,
                    new Rect(blkRect.Left + 2.0, blkRect.Top + 3.0, Math.Max(1.4, blkRect.Width * 0.22), Math.Max(6.0, blkRect.Height - 6.0)), 1.0, 1.0);
            }
        }

        void DrawTabsBar(DrawingContext dc, Rect tabRect, CodeFlowDocument doc, CodeFlowThemePalette theme, Typeface monoFace, Typeface uiFace, bool isPlaying, double chromeOp, double dpi)
        {
            double alpha = Math.Max(0.45, chromeOp);
            dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.ChromeSurface, 0.96 * alpha), null,
                new Rect(tabRect.Left + 1, tabRect.Top + 1, tabRect.Width - 2, tabRect.Height), 11, 11);

            double x = tabRect.Left + 14;
            DrawSmallLabel(dc, "♫ AHENK", new Point(x, tabRect.Top + 9), 11.5, uiFace, theme.BorderAccent, 0.92 * alpha, 90, dpi);
            x += 82;

            double tab1W = Math.Min(220, Math.Max(110, doc.FileName.Length * 7.8 + 42));
            var t1 = new Rect(x, tabRect.Top + 4, tab1W, tabRect.Height - 4);
            dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.EditorSurface, alpha), null, t1, 6, 6);
            dc.DrawRectangle(CodeFlowThemes.GetBrush(theme.BorderAccent, 0.95 * alpha), null, new Rect(t1.Left + 8, t1.Top, t1.Width - 16, 2));
            DrawSmallLabel(dc, doc.FileName, new Point(t1.Left + 12, t1.Top + 7), 11.5, monoFace, theme.PrimaryText, 0.96 * alpha, tab1W - 34, dpi);
            dc.DrawEllipse(CodeFlowThemes.GetBrush(isPlaying ? theme.Cursor : theme.Comment, 0.95), null, new Point(t1.Right - 13, t1.Top + 15), 3.4, 3.4);

            double t2Left = t1.Right + 10;
            if (t2Left + 100 < tabRect.Right - 28)
            {
                DrawSmallLabel(dc, doc.CompanionTabName, new Point(t2Left + 6, tabRect.Top + 10), 11.0, monoFace, theme.Comment, 0.68 * alpha, 110, dpi);
            }
        }

        void DrawStatusBar(DrawingContext dc, Rect barRect, CodeFlowDocument doc, CodeFlowExperienceProfile profile, CodeFlowTypingFrame typingFrame, LyricFrameContext ctx, CodeFlowThemePalette theme, Typeface monoFace, double chromeOp, double dpi)
        {
            double alpha = Math.Max(0.50, chromeOp);
            dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.ChromeSurface, 0.96 * alpha), null,
                new Rect(barRect.Left + 1, barRect.Top, barRect.Width - 2, barRect.Height - 1), 10, 10);
            dc.DrawLine(CodeFlowThemes.GetPen(theme.IndentGuide, 0.45 * alpha, 1.0),
                new Point(barRect.Left + 10, barRect.Top), new Point(barRect.Right - 10, barRect.Top));

            int ln = typingFrame.ActiveDocLineIndex >= 0 && typingFrame.ActiveDocLineIndex < doc.Lines.Count
                ? doc.Lines[typingFrame.ActiveDocLineIndex].LineNumber : 1;
            int col = Math.Max(1, typingFrame.ActiveCharColumn + 1);
            string leftTxt = string.Format("{0}   ·   Ln {1}, Col {2}", doc.CodeLanguage, ln, col);
            if (typingFrame.ActiveLoopTotal > 1)
                leftTxt += string.Format("   ·   Loop {0}/{1}", Math.Max(1, typingFrame.ActiveLoopIteration), typingFrame.ActiveLoopTotal);

            DrawSmallLabel(dc, leftTxt, new Point(barRect.Left + 16, barRect.Top + 5), 11.0, monoFace, theme.PrimaryText, 0.80 * alpha, barRect.Width * 0.58, dpi);

            string timingLabel = string.IsNullOrEmpty(ctx.TimingSourceLabel) ? "Sync" : ctx.TimingSourceLabel;
            string rightTxt = string.Format("{0}   ·   {1}", profile.ExperienceName, timingLabel);
            double rw = Math.Min(barRect.Width * 0.40, rightTxt.Length * 6.8 + 16);
            DrawSmallLabel(dc, rightTxt, new Point(barRect.Right - rw - 14, barRect.Top + 5), 11.0, monoFace, theme.BorderAccent, 0.82 * alpha, rw, dpi);
        }

        Rect DrawAlbumCardOverlay(DrawingContext dc, Rect ideRect, Rect activeLineScreenRect, LyricFrameContext ctx, CodeFlowThemePalette theme, Typeface uiFace, bool isPortrait, double chromeOp, double dpi)
        {
            double cardW = isPortrait ? Math.Min(230, ideRect.Width - 28) : ComputeAlbumCardSize(ideRect.Width, ideRect.Height, false);
            double cardH = isPortrait ? 60 : (cardW + 38);
            double cx = ideRect.Right - cardW - 14;
            double cy = ideRect.Bottom - cardH - (ideRect.Height >= 300 ? 34 : 14);
            var card = new Rect(cx, cy, cardW, cardH);

            // Smart non-overlapping nudge to top-right if bottom-right intersects active line
            if (!activeLineScreenRect.IsEmpty && card.IntersectsWith(activeLineScreenRect))
            {
                double altY = ideRect.Top + 44;
                if (altY + cardH < ideRect.Bottom - 20)
                    card = new Rect(cx, altY, cardW, cardH);
            }

            // Soft album-colored back glow (zero BlurEffect, frozen radial gradient)
            Color glowCol = theme.BorderAccent;
            uint glowKey = ((uint)glowCol.R << 16) | ((uint)glowCol.G << 8) | glowCol.B;
            if (cachedCardGlowBrush == null || cachedCardGlowKey != glowKey)
            {
                var g = new RadialGradientBrush(
                    Color.FromArgb(62, glowCol.R, glowCol.G, glowCol.B),
                    Color.FromArgb(0, glowCol.R, glowCol.G, glowCol.B));
                g.Center = new Point(0.5, 0.5);
                g.RadiusX = 0.5;
                g.RadiusY = 0.5;
                g.Freeze();
                cachedCardGlowBrush = g;
                cachedCardGlowKey = glowKey;
            }
            dc.DrawEllipse(cachedCardGlowBrush, null,
                new Point(card.Left + card.Width * 0.5, card.Top + card.Height * 0.45),
                card.Width * 0.72, card.Height * 0.65);

            dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.ChromeSurface, 0.90),
                CodeFlowThemes.GetPen(theme.BorderAccent, 0.34, 1.0), card, 12, 12);

            double fadeT = previousCoverRef != null
                ? Math.Max(0.0, Math.Min(1.0, (ctx.EffectiveLyricTime - coverFadeStartTime) / 0.35))
                : 1.0;

            if (isPortrait)
            {
                double artS = cardH - 12;
                var artR = new Rect(card.Left + 6, card.Top + 6, artS, artS);
                DrawCrossfadeCoverArt(dc, artR, 8, fadeT);
                DrawSmallLabel(dc, ctx.TrackTitle, new Point(artR.Right + 8, card.Top + 10), 11.5, uiFace, theme.PrimaryText, 0.95, cardW - artS - 20, dpi);
                DrawSmallLabel(dc, ctx.TrackArtist, new Point(artR.Right + 8, card.Top + 28), 10.5, uiFace, theme.Comment, 0.85, cardW - artS - 20, dpi);
            }
            else
            {
                double artS = cardW - 14;
                var artR = new Rect(card.Left + 7, card.Top + 7, artS, artS);
                DrawCrossfadeCoverArt(dc, artR, 9, fadeT);
                DrawSmallLabel(dc, string.IsNullOrWhiteSpace(ctx.TrackTitle) ? "AHENK" : ctx.TrackTitle,
                    new Point(card.Left + 10, artR.Bottom + 5), 11.4, uiFace, theme.PrimaryText, 0.95, cardW - 20, dpi);
                DrawSmallLabel(dc, string.IsNullOrWhiteSpace(ctx.TrackArtist) ? "" : ctx.TrackArtist,
                    new Point(card.Left + 10, artR.Bottom + 20), 10.2, uiFace, theme.Comment, 0.85, cardW - 20, dpi);
            }

            return card;
        }

        void DrawCrossfadeCoverArt(DrawingContext dc, Rect artRect, double radius, double fadeT)
        {
            var clip = new RectangleGeometry(artRect, radius, radius);
            clip.Freeze();
            dc.PushClip(clip);
            if (previousCoverRef != null && fadeT < 0.99)
            {
                dc.DrawImage(previousCoverRef, artRect);
                dc.PushOpacity(fadeT);
                if (activeCoverRef != null) dc.DrawImage(activeCoverRef, artRect);
                dc.Pop();
            }
            else if (activeCoverRef != null)
            {
                dc.DrawImage(activeCoverRef, artRect);
            }
            dc.Pop();
        }

        void RenderCompanionHistoryDisplay(
            DrawingContext dc, double width, double height, LyricSafeArea safe, CodeFlowDocument doc,
            LyricFrameContext ctx, CodeFlowThemePalette theme, Typeface monoFace, Typeface uiFace, double dpi)
        {
            dc.DrawRectangle(CodeFlowThemes.GetBrush(theme.Background, 0.98), null, new Rect(0, 0, width, height));
            var panel = new Rect(safe.Bounds.Left + 18, safe.Bounds.Top + 18, safe.Bounds.Width - 36, safe.Bounds.Height - 36);
            dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.EditorSurface, 0.96),
                CodeFlowThemes.GetPen(theme.BorderAccent, 0.30, 1.0), panel, 14, 14);

            double headerFont = Math.Max(14.0, Math.Min(20.0, panel.Width * 0.015));
            DrawSmallLabel(dc, "MEMORY EXPLORER  ·  " + doc.FileName, new Point(panel.Left + 22, panel.Top + 18),
                headerFont, uiFace, theme.BorderAccent, 0.95, panel.Width - 44, dpi);
            dc.DrawLine(CodeFlowThemes.GetPen(theme.IndentGuide, 0.45, 1.0),
                new Point(panel.Left + 18, panel.Top + 50), new Point(panel.Right - 18, panel.Top + 50));

            double fontSize = Math.Max(18.0, Math.Min(26.0, Math.Min(panel.Width / 48.0, panel.Height / 34.0)));
            double lineH = fontSize * 1.48;
            double maxCodeW = Math.Max(180.0, panel.Width - 130.0);

            int lastShown = -1;
            for (int i = 0; i < doc.Lines.Count; i++)
            {
                if (doc.Lines[i].RevealStartTime <= ctx.EffectiveLyricTime) lastShown = i;
                else break;
            }
            int maxRows = Math.Max(4, (int)Math.Floor((panel.Height - 74) / lineH));
            int startIdx = lastShown >= 0 ? Math.Max(0, lastShown - maxRows + 1) : 0;

            double y = panel.Top + 62;
            for (int i = startIdx; i <= lastShown && y < panel.Bottom - 26; i++)
            {
                var ln = doc.Lines[i];
                int visChars = CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(ln, ctx.EffectiveLyricTime, ctx.Typography);
                if (visChars <= 0) continue;

                bool isNewest = i == lastShown;
                double alpha = isNewest ? 1.0 : Math.Max(0.45, 0.88 - (lastShown - i) * 0.06);

                if (isNewest)
                {
                    dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.ActiveLine, 0.72),
                        CodeFlowThemes.GetPen(theme.BorderAccent, 0.25, 0.9),
                        new Rect(panel.Left + 12, y - 3, panel.Width - 24, lineH + 2), 6, 6);
                }

                DrawSmallLabel(dc, ln.LineNumber.ToString("00"), new Point(panel.Left + 22, y + fontSize * 0.16),
                    Math.Max(13.0, fontSize * 0.65), monoFace, isNewest ? theme.LineNumberActive : theme.LineNumber, 0.90, 44, dpi);

                var entry = perfCache.GetOrBuildLine(doc.DocumentKey, ln, visChars, fontSize, maxCodeW, lineH, alpha, theme, monoFace, dpi);
                dc.DrawText(entry.Formatted, new Point(panel.Left + 68, y));

                if (ln.IsChorusHeader || ln.IsChorusCall)
                {
                    DrawBadge(dc, "CHORUS", new Point(panel.Right - 92, y + 3), theme.Cursor, theme, uiFace, dpi);
                }
                else if (ln.IsLoopHeader)
                {
                    DrawBadge(dc, "LOOP", new Point(panel.Right - 76, y + 3), theme.Keyword, theme, uiFace, dpi);
                }
                else if (ln.SemanticKind == "FunctionHeader")
                {
                    DrawBadge(dc, "FN", new Point(panel.Right - 60, y + 3), theme.Function, theme, uiFace, dpi);
                }

                y += Math.Max(lineH, entry.MeasuredHeight);
            }

            ctx.Diagnostics.DrawOperationExecuted = true;
            ctx.Diagnostics.RenderedBounds = panel;
        }

        void DrawBadge(DrawingContext dc, string text, Point origin, Color accentCol, CodeFlowThemePalette theme, Typeface uiFace, double dpi)
        {
            double w = Math.Max(36, text.Length * 7.8 + 16);
            var r = new Rect(origin.X, origin.Y, w, 20);
            dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(accentCol, 0.20),
                CodeFlowThemes.GetPen(accentCol, 0.62, 0.9), r, 6, 6);
            DrawSmallLabel(dc, text, new Point(r.Left + 8, r.Top + 3), 10.5, uiFace, accentCol, 0.96, w - 12, dpi);
        }

        void RenderCompanionShowcaseDisplay(
            DrawingContext dc, double width, double height, LyricSafeArea safe, CodeFlowDocument doc,
            LyricFrameContext ctx, CodeFlowThemePalette theme, Typeface monoFace, Typeface uiFace, double dpi)
        {
            dc.DrawRectangle(CodeFlowThemes.GetBrush(theme.Background, 0.98), null, new Rect(0, 0, width, height));
            var panel = new Rect(safe.Bounds.Left + 18, safe.Bounds.Top + 18, safe.Bounds.Width - 36, safe.Bounds.Height - 36);
            dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.EditorSurface, 0.96),
                CodeFlowThemes.GetPen(theme.BorderAccent, 0.30, 1.0), panel, 14, 14);

            // Glowing large square album art
            double artSize = Math.Max(110.0, Math.Min(panel.Width * 0.44, panel.Height * 0.44));
            var artRect = new Rect(panel.Left + (panel.Width - artSize) * 0.5, panel.Top + 28, artSize, artSize);
            Color glowCol = theme.BorderAccent;
            uint glowKey = ((uint)glowCol.R << 16) | ((uint)glowCol.G << 8) | glowCol.B;
            if (cachedCardGlowBrush == null || cachedCardGlowKey != glowKey)
            {
                var g = new RadialGradientBrush(
                    Color.FromArgb(62, glowCol.R, glowCol.G, glowCol.B),
                    Color.FromArgb(0, glowCol.R, glowCol.G, glowCol.B));
                g.Center = new Point(0.5, 0.5);
                g.RadiusX = 0.5;
                g.RadiusY = 0.5;
                g.Freeze();
                cachedCardGlowBrush = g;
                cachedCardGlowKey = glowKey;
            }
            dc.DrawEllipse(cachedCardGlowBrush, null, new Point(artRect.Left + artSize * 0.5, artRect.Top + artSize * 0.5), artSize * 0.78, artSize * 0.78);
            if (ctx.CoverArt != null)
            {
                double fadeT = previousCoverRef != null ? Math.Max(0.0, Math.Min(1.0, (ctx.EffectiveLyricTime - coverFadeStartTime) / 0.35)) : 1.0;
                DrawCrossfadeCoverArt(dc, artRect, 14, fadeT);
            }
            else
            {
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.WidgetSurface, 0.92),
                    CodeFlowThemes.GetPen(theme.BorderAccent, 0.35, 1.2), artRect, 14, 14);
                DrawSmallLabel(dc, "♫", new Point(artRect.Left + artSize * 0.40, artRect.Top + artSize * 0.32), artSize * 0.28, uiFace, theme.BorderAccent, 0.85, artSize, dpi);
            }

            double curY = artRect.Bottom + 18;
            // Live MemoryInspector card
            double cardW = Math.Min(panel.Width - 48, 460);
            var memRect = new Rect(panel.Left + (panel.Width - cardW) * 0.5, curY, cardW, 92);
            if (memRect.Bottom < panel.Bottom - 96)
            {
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.WidgetSurface, 0.94),
                    CodeFlowThemes.GetPen(theme.BorderAccent, 0.35, 1.0), memRect, 10, 10);
                DrawSmallLabel(dc, "MEMORY INSPECTOR", new Point(memRect.Left + 14, memRect.Top + 10), 11.0, uiFace, theme.BorderAccent, 0.92, cardW - 28, dpi);
                string section = ctx.Direction != null ? ctx.Direction.LabelTr : "Active";
                DrawSmallLabel(dc, string.Format("track: \"{0}\"   section: {1}", string.IsNullOrEmpty(ctx.TrackTitle) ? "AHENK" : ctx.TrackTitle, section),
                    new Point(memRect.Left + 14, memRect.Top + 34), 12.0, monoFace, theme.PrimaryText, 0.92, cardW - 28, dpi);
                DrawSmallLabel(dc, string.Format("lang: {0}   words: {1}/{2}   energy: {3:0}%", doc.CodeLanguage, doc.MappedSourceWords, doc.TotalSourceWords, ctx.Energy * 100.0),
                    new Point(memRect.Left + 14, memRect.Top + 58), 11.5, monoFace, theme.Object, 0.88, cardW - 28, dpi);
                curY = memRect.Bottom + 14;
            }

            // Subtle Audio Level Bars
            var barsRect = new Rect(panel.Left + (panel.Width - cardW) * 0.5, curY, cardW, 24);
            if (barsRect.Bottom < panel.Bottom - 56)
            {
                double[] levels = new double[] { ctx.Bass, ctx.Mid, ctx.Treble, ctx.Energy };
                string[] labels = new string[] { "BASS", "MID", "HIGH", "ENG" };
                Color[] cols = new Color[] { theme.Cursor, theme.BorderAccent, theme.Function, theme.String };
                double gap = 12.0;
                double bw = (cardW - gap * 3) / 4.0;
                for (int i = 0; i < 4; i++)
                {
                    double bx = barsRect.Left + i * (bw + gap);
                    DrawSmallLabel(dc, labels[i], new Point(bx, barsRect.Top), 9.5, monoFace, theme.Comment, 0.85, bw, dpi);
                    dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.ActiveLine, 0.9), null, new Rect(bx, barsRect.Top + 14, bw, 6), 3, 3);
                    double fill = Math.Max(4.0, bw * Math.Max(0.0, Math.Min(1.0, levels[i])));
                    dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(cols[i], 0.92), null, new Rect(bx, barsRect.Top + 14, fill, 6), 3, 3);
                }
                curY = barsRect.Bottom + 14;
            }

            // Live AHENK Terminal stream
            double termH = Math.Max(56.0, panel.Bottom - curY - 18.0);
            if (termH >= 56.0)
            {
                var termRect = new Rect(panel.Left + (panel.Width - cardW) * 0.5, curY, cardW, termH);
                dc.DrawRoundedRectangle(CodeFlowThemes.GetBrush(theme.ChromeSurface, 0.92),
                    CodeFlowThemes.GetPen(theme.IndentGuide, 0.55, 1.0), termRect, 9, 9);
                DrawSmallLabel(dc, "> ahenk-stream --live", new Point(termRect.Left + 12, termRect.Top + 8), 11.0, monoFace, theme.BorderAccent, 0.90, cardW - 24, dpi);
                double ty = termRect.Top + 28;
                int shown = 0;
                for (int i = doc.Lines.Count - 1; i >= 0 && shown < 3 && ty < termRect.Bottom - 16; i--)
                {
                    var ln = doc.Lines[i];
                    if (ln.RevealStartTime > ctx.EffectiveLyricTime || ln.FullText == "}") continue;
                    int visChars = CodeFlowTypingEngine.ComputeCompanionLineVisibleChars(ln, ctx.EffectiveLyricTime, ctx.Typography);
                    if (visChars <= 0) continue;
                    string full = ln.FullText ?? "";
                    string txt = (visChars >= full.Length ? full : full.Substring(0, visChars)).Trim();
                    if (txt.Length == 0) continue;
                    DrawSmallLabel(dc, "$ " + txt, new Point(termRect.Left + 12, ty), 11.2, monoFace, shown == 0 ? theme.PrimaryText : theme.Comment, shown == 0 ? 0.92 : 0.70, cardW - 24, dpi);
                    ty += 19;
                    shown++;
                }
            }

            ctx.Diagnostics.DrawOperationExecuted = true;
            ctx.Diagnostics.RenderedBounds = panel;
        }

        void RecordDiagnosticsAndLayout(
            LyricFrameContext ctx,
            CodeFlowDocument doc,
            CodeFlowTypingFrame typingFrame,
            List<CodeFlowLineVisualState> drawnStates,
            List<CodeFlowFormattedEntry> drawnEntries,
            List<Rect> drawnRects,
            Rect activeLineScreenRect,
            Rect activeDrawnBounds,
            Rect codeViewport,
            double fontSize,
            CodeFlowThemePalette theme,
            LyricSafeArea safe,
            Matrix camMatrix)
        {
            ctx.Diagnostics.DrawOperationExecuted = true;
            bool ctxActiveLineValid = ctx.ActiveLineIndex >= 0 && ctx.Lines != null && ctx.ActiveLineIndex < ctx.Lines.Count;
            bool hasWordTiming = ctxActiveLineValid && ctx.Lines[ctx.ActiveLineIndex].HasWordTiming;
            bool semanticActive = ctxActiveLineValid
                && !ctx.IsInstrumental
                && !ctx.IsInVocalGap
                && ctx.PlaybackPhase != LyricPlaybackPhase.BeforeFirstCue
                && ctx.PlaybackPhase != LyricPlaybackPhase.InterLineSilence
                && ctx.PlaybackPhase != LyricPlaybackPhase.InterWordSilence
                && ctx.PlaybackPhase != LyricPlaybackPhase.InstrumentalBreak
                && ctx.PlaybackPhase != LyricPlaybackPhase.Releasing
                && ctx.PlaybackPhase != LyricPlaybackPhase.Completed
                && (!hasWordTiming || ctx.ActiveWordIndex >= 0);

            ctx.Diagnostics.HasVisualActiveHighlight = semanticActive;
            if (semanticActive)
            {
                int wIdx = hasWordTiming ? Math.Max(0, ctx.ActiveWordIndex) : 0;
                string wTxt = !string.IsNullOrEmpty(ctx.CurrentWord) ? ctx.CurrentWord : (typingFrame.ActiveWordText ?? "");
                ctx.Diagnostics.ActiveVisualLineIndex = ctx.ActiveLineIndex;
                ctx.Diagnostics.ActiveVisualWordInLineIndex = wIdx;
                ctx.Diagnostics.ActiveVisualWordIndex = wIdx;
                ctx.Diagnostics.ActiveVisualGlobalCueIndex = LyricCueBuilder.ComputeGlobalCueIndex(ctx.Lines, ctx.ActiveLineIndex, wIdx);
                ctx.Diagnostics.VisualFocusIndex = ctx.Diagnostics.ActiveVisualGlobalCueIndex;
                ctx.Diagnostics.SemanticWordIndex = ctx.Diagnostics.ActiveVisualGlobalCueIndex;
                ctx.Diagnostics.ActiveVisualWordText = wTxt;
                ctx.Diagnostics.HighlightedGlyphStart = 0;
                ctx.Diagnostics.HighlightedGlyphLength = Math.Max(1, wTxt.Length);
            }
            else
            {
                ctx.Diagnostics.ActiveVisualLineIndex = -1;
                ctx.Diagnostics.ActiveVisualWordInLineIndex = -1;
                ctx.Diagnostics.ActiveVisualWordIndex = -1;
                ctx.Diagnostics.ActiveVisualGlobalCueIndex = -1;
                ctx.Diagnostics.VisualFocusIndex = -1;
                ctx.Diagnostics.SemanticWordIndex = -1;
                ctx.Diagnostics.ActiveVisualWordText = "";
                ctx.Diagnostics.HighlightedGlyphStart = -1;
                ctx.Diagnostics.HighlightedGlyphLength = 0;
            }
            ctx.Diagnostics.CueStartTime = ctx.WordStart > 0 ? ctx.WordStart : ctx.EffectiveLyricTime;
            ctx.Diagnostics.CueEndTime = ctx.WordEnd > 0 ? ctx.WordEnd : ctx.EffectiveLyricTime + 0.5;
            ctx.Diagnostics.HighlightProgress = typingFrame.LineRevealProgress;
            ctx.Diagnostics.ActiveVisualScale = 1.0;
            ctx.Diagnostics.ActiveVisualOpacity = 1.0;
            ctx.Diagnostics.ActiveVisualColor = theme.Cursor;
            ctx.Diagnostics.RenderedBounds = !activeLineScreenRect.IsEmpty
                ? activeLineScreenRect
                : (!activeDrawnBounds.IsEmpty ? activeDrawnBounds : codeViewport);

            for (int i = 0; i < drawnStates.Count; i++)
            {
                var vs = drawnStates[i];
                if (vs.IsFutureLine || vs.VisibleCharCount <= 0) continue;
                var entry = i < drawnEntries.Count ? drawnEntries[i] : null;
                if (entry == null || entry.Formatted == null) continue;
                Rect r = i < drawnRects.Count ? TransformRect(drawnRects[i], camMatrix) : codeViewport;
                Rect clipped = Rect.Intersect(r, codeViewport);
                if (clipped.IsEmpty || clipped.Width < 1.0 || clipped.Height < 1.0)
                    continue;
                LyricLayoutEngine.RecordBlock(ctx, vs.Line.FullText, entry.Formatted, clipped, fontSize, 11.0, 1.0, vs.IsActiveLine ? 100 : 20, vs.IsActiveLine, false, safe);
            }
        }

        void DrawSmallLabel(DrawingContext dc, string text, Point origin, double size, Typeface tf, Color col, double alpha, double maxW, double dpi)
        {
            var ft = perfCache.GetCachedLabel(text, size, tf, col, alpha, maxW, dpi);
            if (ft != null) dc.DrawText(ft, origin);
        }
    }
}
