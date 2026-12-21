using System;
using System.Windows;
using Ahenk.Services.Lighting;

namespace Ahenk.UI.LyricsEngine.CodeFlow
{
    internal sealed class CodeFlowCameraState
    {
        public CodeFlowCameraMode Mode { get; set; }
        public double PivotX { get; set; }
        public double PivotY { get; set; }
        public double OffsetX { get; set; }
        public double OffsetY { get; set; }
        public double Zoom { get; set; }
        public double FocusDepth { get; set; }
        public bool FramingWasClamped { get; set; }

        public CodeFlowCameraState()
        {
            Mode = CodeFlowCameraMode.Wide;
            Zoom = 1.0;
        }
    }

    // Camera Director 2.0 (Phase 9.7.7):
    // 11 deterministic cinematic camera modes with dead-zone horizontal tracking,
    // strict safe-area clamping, pause freeze, instant seek reset, and zero artificial zoom wobble.
    internal sealed class CodeFlowCameraDirector
    {
        double curOffsetX;
        double curOffsetY;
        double curZoom = 1.0;
        double curPivotX;
        double curPivotY;
        double curFocusDepth;
        bool hasPivot;
        int lastActiveLine = -1;
        string lastDocKey = "";
        double lineTransitionRemaining;
        double phraseHoldAccum;
        int lastCharCol = -1;
        double elapsedActiveSec;
        CodeFlowCameraMode curMode = CodeFlowCameraMode.Wide;

        public void Reset()
        {
            curOffsetX = 0;
            curOffsetY = 0;
            curZoom = 1.0;
            curPivotX = 0;
            curPivotY = 0;
            curFocusDepth = 0;
            hasPivot = false;
            lastActiveLine = -1;
            lineTransitionRemaining = 0;
            phraseHoldAccum = 0;
            lastCharCol = -1;
            elapsedActiveSec = 0;
            curMode = CodeFlowCameraMode.Wide;
        }

        public CodeFlowCameraState Update(
            CodeFlowTypingFrame frame,
            Rect codeViewport,
            Point cursorInViewport,
            double bassEnergy,
            bool isChorus,
            bool isSeeking,
            bool reducedMotion,
            double dt,
            LyricTypographyOptions opt)
        {
            string exp = opt != null ? opt.CodeFlowExperience : "AutomaticDirector";
            var profile = CodeFlowExperienceProfile.Resolve(exp);
            return Update(
                frame,
                codeViewport,
                cursorInViewport,
                bassEnergy,
                isChorus,
                isSeeking,
                reducedMotion,
                dt,
                opt,
                profile,
                null,
                null,
                false,
                false);
        }

        public CodeFlowCameraState Update(
            CodeFlowTypingFrame frame,
            Rect codeViewport,
            Point cursorInViewport,
            double bassEnergy,
            bool isChorus,
            bool isSeeking,
            bool reducedMotion,
            double dt,
            LyricTypographyOptions opt,
            CodeFlowExperienceProfile profile,
            CodeFlowStoryEvent activeStory,
            MusicDirectionFrame direction,
            bool isOutro,
            bool isLongWord)
        {
            if (profile == null)
            {
                string exp = opt != null ? opt.CodeFlowExperience : "AutomaticDirector";
                profile = CodeFlowExperienceProfile.Resolve(exp);
            }

            double defaultPivotX = codeViewport.Left;
            double defaultPivotY = codeViewport.Top + codeViewport.Height * profile.ActiveLineOpticalY;

            if (reducedMotion
                || (opt != null && !opt.CodeFlowCameraEnabled)
                || profile.CameraFollowStrength <= 0.001
                || codeViewport.Width < 16
                || codeViewport.Height < 16)
            {
                Reset();
                return new CodeFlowCameraState
                {
                    Mode = CodeFlowCameraMode.Wide,
                    PivotX = defaultPivotX,
                    PivotY = defaultPivotY,
                    OffsetX = 0,
                    OffsetY = 0,
                    Zoom = 1.0,
                    FocusDepth = 0,
                    FramingWasClamped = false
                };
            }

            string docKey = frame != null && frame.Document != null ? (frame.Document.DocumentKey ?? "") : "";
            bool docChanged = !string.Equals(lastDocKey, docKey, StringComparison.Ordinal);
            if (isSeeking || docChanged)
            {
                Reset();
                lastDocKey = docKey;
            }

            // Pause freeze: keep camera completely motionless (zero drift) when playback is paused.
            if (frame != null && frame.IsPausedIdle && !isSeeking && hasPivot)
            {
                return new CodeFlowCameraState
                {
                    Mode = curMode,
                    PivotX = curPivotX,
                    PivotY = curPivotY,
                    OffsetX = curOffsetX,
                    OffsetY = curOffsetY,
                    Zoom = curZoom,
                    FocusDepth = curFocusDepth,
                    FramingWasClamped = false
                };
            }

            double safeDt = Math.Max(0.004, Math.Min(0.10, dt));
            double camStrength = opt != null ? Math.Max(0.0, Math.Min(1.0, opt.CodeFlowCameraStrength)) : 0.70;
            double zoomStrength = opt != null ? Math.Max(0.0, Math.Min(1.0, opt.CodeFlowZoomIntensity)) : 0.65;
            double follow = Math.Max(0.0, Math.Min(1.0, camStrength * profile.CameraFollowStrength));
            bool trackX = opt == null || opt.CodeFlowHorizontalTracking;
            bool trackY = opt == null || opt.CodeFlowVerticalTracking;
            double focusDepthTarget = (opt != null ? Math.Max(0.0, Math.Min(1.0, opt.CodeFlowFocusDepth)) : 0.65)
                * Math.Max(0.35, Math.Min(1.25, profile.DepthFalloffStrength));

            int activeLine = frame != null ? frame.ActiveDocLineIndex : -1;
            int activeCharCol = frame != null ? frame.ActiveCharColumn : -1;
            bool isInstrumental = frame != null && frame.IsInstrumentalOrBeforeFirst;
            bool isEstablishing = isInstrumental && frame != null && frame.MediaTime < 2.2;
            bool sectionOutro = isOutro || (direction != null && direction.Section == MusicVisualSection.Outro);
            bool sectionChorus = isChorus
                || (direction != null && (direction.Section == MusicVisualSection.ChorusCandidate || direction.Section == MusicVisualSection.HighEnergy));
            bool isHeroLine = false;
            int activeLineLen = 0;

            if (frame != null && frame.Document != null && frame.Document.Lines != null
                && activeLine >= 0 && activeLine < frame.Document.Lines.Count)
            {
                var docLine = frame.Document.Lines[activeLine];
                if (docLine != null)
                {
                    activeLineLen = docLine.FullText != null ? docLine.FullText.Trim().Length : 0;
                    isHeroLine = activeLineLen > 0 && activeLineLen <= 18 && (isChorus || docLine.IsChorusHeader || docLine.IsChorusCall);
                }
            }

            if (activeLine != lastActiveLine)
            {
                if (lastActiveLine >= 0 && !isSeeking && !isInstrumental)
                    lineTransitionRemaining = 0.45;
                lastActiveLine = activeLine;
                phraseHoldAccum = 0;
            }
            else if (lineTransitionRemaining > 0)
            {
                lineTransitionRemaining = Math.Max(0.0, lineTransitionRemaining - safeDt);
            }

            if (!isInstrumental)
                elapsedActiveSec += safeDt;

            if (activeCharCol == lastCharCol && !isInstrumental)
                phraseHoldAccum += safeDt;
            else
                phraseHoldAccum = 0;
            lastCharCol = activeCharCol;

            bool hasActiveStory = activeStory != null && activeStory.Kind != CodeFlowWidgetKind.None;
            bool isAnchoredWidget = hasActiveStory
                && (activeStory.Kind == CodeFlowWidgetKind.SearchPanel
                    || activeStory.Kind == CodeFlowWidgetKind.Autocomplete
                    || activeStory.Kind == CodeFlowWidgetKind.InlineDiagnostic
                    || activeStory.Kind == CodeFlowWidgetKind.FindAndReplace);

            // Resolve camera mode across all 11 semantic states.
            CodeFlowCameraMode mode;
            if (sectionOutro && !hasActiveStory)
            {
                mode = CodeFlowCameraMode.TrackExit;
            }
            else if (isEstablishing)
            {
                mode = CodeFlowCameraMode.Establishing;
            }
            else if (isInstrumental)
            {
                mode = CodeFlowCameraMode.InstrumentalDrift;
            }
            else if (hasActiveStory && profile.FocusCameraOnWidgets && isAnchoredWidget)
            {
                mode = CodeFlowCameraMode.WidgetFocus;
            }
            else if (hasActiveStory && (profile.FocusCameraOnWidgets || activeStory.Kind == CodeFlowWidgetKind.MemoryInspector || activeStory.Kind == CodeFlowWidgetKind.TerminalOutput))
            {
                mode = CodeFlowCameraMode.StoryReveal;
            }
            else if (lineTransitionRemaining > 0.02)
            {
                mode = CodeFlowCameraMode.LineTransition;
            }
            else if (sectionChorus)
            {
                mode = CodeFlowCameraMode.ChorusImpact;
            }
            else if (isLongWord)
            {
                mode = CodeFlowCameraMode.WordFocus;
            }
            else if (phraseHoldAccum > 0.36 && activeLineLen > 0)
            {
                mode = CodeFlowCameraMode.PhraseFocus;
            }
            else if (activeLine >= 0)
            {
                mode = CodeFlowCameraMode.TypingFollow;
            }
            else
            {
                mode = CodeFlowCameraMode.Wide;
            }

            // Compute target zoom strictly from mode, profile, and musical state (no artificial sine wobble).
            double baseMin = profile.BaseZoomMin;
            double baseMax = Math.Max(baseMin, profile.BaseZoomMax);
            double baseTypingZoom = baseMin + (baseMax - baseMin) * zoomStrength;
            double bassLift = Math.Max(0.0, Math.Min(0.035, bassEnergy * 0.035)) * follow;
            double targetZoom = 1.0;

            bool isCine = string.Equals(profile.ExperienceName, "CinematicIDE", StringComparison.OrdinalIgnoreCase);

            switch (mode)
            {
                case CodeFlowCameraMode.Wide:
                    targetZoom = 1.0;
                    break;
                case CodeFlowCameraMode.Establishing:
                    targetZoom = 1.0 + Math.Min(0.04, 0.04 * zoomStrength * Math.Min(1.0, Math.Max(0.0, (frame != null ? frame.MediaTime : 0.0) / 2.0)));
                    break;
                case CodeFlowCameraMode.InstrumentalDrift:
                    targetZoom = 1.0 + Math.Min(0.05, 0.04 * zoomStrength);
                    break;
                case CodeFlowCameraMode.TrackExit:
                    targetZoom = 1.0 + Math.Min(0.03, 0.02 * zoomStrength);
                    break;
                case CodeFlowCameraMode.TypingFollow:
                    targetZoom = baseTypingZoom + bassLift * 0.45;
                    break;
                case CodeFlowCameraMode.LineTransition:
                    targetZoom = Math.Max(1.04, baseTypingZoom - 0.04);
                    break;
                case CodeFlowCameraMode.WordFocus:
                case CodeFlowCameraMode.PhraseFocus:
                {
                    double focusCap = isCine ? 1.48 : 1.35;
                    double bonus = (mode == CodeFlowCameraMode.WordFocus ? 0.14 : 0.10) * zoomStrength;
                    targetZoom = Math.Min(focusCap, Math.Min(profile.ChorusZoomMax, baseTypingZoom + bonus) + bassLift * 0.3);
                    break;
                }
                case CodeFlowCameraMode.ChorusImpact:
                {
                    double chorusCap = isCine ? 1.58 : 1.45;
                    double maxTarget = Math.Min(chorusCap, profile.ChorusZoomMax);
                    targetZoom = baseTypingZoom + (maxTarget - baseTypingZoom) * (0.60 + 0.40 * zoomStrength) + bassLift;
                    if (isHeroLine)
                    {
                        double heroCap = Math.Min(1.70, profile.HeroZoomMax);
                        targetZoom = Math.Min(heroCap, Math.Max(targetZoom, heroCap * (0.90 + 0.10 * zoomStrength)));
                    }
                    else
                    {
                        targetZoom = Math.Min(maxTarget, targetZoom);
                    }
                    break;
                }
                case CodeFlowCameraMode.WidgetFocus:
                {
                    targetZoom = 1.06 + 0.12 * zoomStrength;
                    targetZoom = Math.Max(1.06, Math.Min(1.18, targetZoom));
                    break;
                }
                case CodeFlowCameraMode.StoryReveal:
                {
                    targetZoom = 1.06 + 0.10 * zoomStrength;
                    targetZoom = Math.Max(1.06, Math.Min(1.16, targetZoom));
                    break;
                }
            }

            // Hard safety ceiling across all modes.
            targetZoom = Math.Max(1.0, Math.Min(1.70, targetZoom));

            // Keep pivot stably anchored at left viewport edge so zooming expands rightwards without clipping line numbers.
            double targetPivotX = codeViewport.Left;
            double targetPivotY = codeViewport.Top + Math.Max(20.0, Math.Min(codeViewport.Height - 20.0, cursorInViewport.Y));
            if (mode == CodeFlowCameraMode.Wide || mode == CodeFlowCameraMode.Establishing || mode == CodeFlowCameraMode.TrackExit)
            {
                targetPivotX = defaultPivotX;
                targetPivotY = defaultPivotY;
            }
            else if (mode == CodeFlowCameraMode.WidgetFocus || mode == CodeFlowCameraMode.StoryReveal)
            {
                targetPivotX = codeViewport.Left;
                targetPivotY = codeViewport.Top + codeViewport.Height * Math.Max(0.28, profile.ActiveLineOpticalY - 0.08);
            }

            // Dead-zone horizontal tracking around optical center (40% width, +-11% dead-zone)
            // leaving ~22% right look-ahead margin for incoming characters and ghost text.
            double opticalX = codeViewport.Width * 0.40;
            double deadX = codeViewport.Width * 0.11;
            double opticalY = codeViewport.Height * profile.ActiveLineOpticalY;
            if (mode == CodeFlowCameraMode.WidgetFocus)
                opticalY = codeViewport.Height * Math.Max(0.26, profile.ActiveLineOpticalY - 0.11);
            else if (mode == CodeFlowCameraMode.StoryReveal)
                opticalY = codeViewport.Height * Math.Max(0.30, profile.ActiveLineOpticalY - 0.07);
            double deadY = codeViewport.Height * 0.09;

            double rawDx = cursorInViewport.X - opticalX;
            double rawDy = cursorInViewport.Y - opticalY;
            double targetOx = 0;
            double targetOy = 0;

            if (mode == CodeFlowCameraMode.Wide || mode == CodeFlowCameraMode.Establishing || mode == CodeFlowCameraMode.TrackExit)
            {
                targetOx = 0;
                targetOy = 0;
            }
            else if (mode == CodeFlowCameraMode.InstrumentalDrift)
            {
                // Gentle calm horizontal settle (monotonic slow drift without sine wobble).
                targetOx = 0;
                targetOy = 0;
            }
            else
            {
                if (trackX && rawDx > deadX)
                {
                    double excess = rawDx - deadX;
                    targetOx = -excess * (0.62 + 0.28 * follow);
                }
                if (trackY && Math.Abs(rawDy) > deadY)
                {
                    double excess = rawDy - Math.Sign(rawDy) * deadY;
                    targetOy = -excess * (0.50 + 0.25 * follow);
                }
                if (mode == CodeFlowCameraMode.WidgetFocus)
                    targetOy -= codeViewport.Height * 0.04;
            }

            // Strict safe-area clamping so the cursor + right look-ahead margin stay inside codeViewport.
            bool clamped = false;
            double cursorWorldX = codeViewport.Left + cursorInViewport.X;
            double cursorWorldY = codeViewport.Top + cursorInViewport.Y;
            double projCursorX = targetPivotX + (cursorWorldX - targetPivotX) * targetZoom + targetOx;
            double projCursorY = targetPivotY + (cursorWorldY - targetPivotY) * targetZoom + targetOy;

            double leftPad = Math.Max(18.0, codeViewport.Width * 0.04);
            double rightLookAhead = Math.Max(42.0, codeViewport.Width * 0.18);
            double minCursorScreenX = codeViewport.Left + leftPad;
            double maxCursorScreenX = codeViewport.Right - rightLookAhead;
            // Only pan left when cursor actually exceeds right safe area; never clip the left margin on short lines or compact previews.
            if (maxCursorScreenX > minCursorScreenX)
            {
                if (projCursorX > maxCursorScreenX)
                {
                    targetOx -= (projCursorX - maxCursorScreenX);
                    clamped = true;
                }
                else if (projCursorX < minCursorScreenX && targetOx < 0.0)
                {
                    targetOx = Math.Min(0.0, targetOx + (minCursorScreenX - projCursorX));
                    clamped = true;
                }
            }

            double maxPanLeft = codeViewport.Width < 720.0 ? -codeViewport.Width * 0.55 : -codeViewport.Width * 0.65;
            double maxPanRight = 0.0;
            if (targetOx < maxPanLeft) { targetOx = maxPanLeft; clamped = true; }
            else if (targetOx > maxPanRight) { targetOx = maxPanRight; clamped = true; }

            double topPad = Math.Max(16.0, codeViewport.Height * 0.12);
            double bottomPad = mode == CodeFlowCameraMode.WidgetFocus
                ? Math.Max(44.0, codeViewport.Height * 0.32)
                : Math.Max(22.0, codeViewport.Height * 0.16);
            double minCursorScreenY = codeViewport.Top + topPad;
            double maxCursorScreenY = codeViewport.Bottom - bottomPad;
            if (maxCursorScreenY > minCursorScreenY)
            {
                if (projCursorY > maxCursorScreenY)
                {
                    targetOy -= (projCursorY - maxCursorScreenY);
                    clamped = true;
                }
                else if (projCursorY < minCursorScreenY)
                {
                    targetOy += (minCursorScreenY - projCursorY);
                    clamped = true;
                }
            }

            double maxPanY = codeViewport.Height * 0.22;
            if (targetOy < -maxPanY) { targetOy = -maxPanY; clamped = true; }
            else if (targetOy > maxPanY) { targetOy = maxPanY; clamped = true; }

            if (isSeeking || !hasPivot)
            {
                curOffsetX = targetOx;
                curOffsetY = targetOy;
                curZoom = targetZoom;
                curPivotX = targetPivotX;
                curPivotY = targetPivotY;
                curFocusDepth = focusDepthTarget;
                hasPivot = true;
            }
            else
            {
                bool returningLeft = targetOx > curOffsetX && curOffsetX < -10.0;
                double panTau = returningLeft ? 0.16 : (mode == CodeFlowCameraMode.LineTransition ? 0.28 : 0.20);
                double zoomTau = mode == CodeFlowCameraMode.ChorusImpact ? 0.24 : 0.36;
                double pivotTau = 0.28;
                double panAlpha = 1.0 - Math.Exp(-safeDt / panTau);
                double zoomAlpha = 1.0 - Math.Exp(-safeDt / zoomTau);
                double pivotAlpha = 1.0 - Math.Exp(-safeDt / pivotTau);

                curOffsetX += (targetOx - curOffsetX) * panAlpha;
                curOffsetY += (targetOy - curOffsetY) * panAlpha;
                curZoom += (targetZoom - curZoom) * zoomAlpha;
                curPivotX += (targetPivotX - curPivotX) * pivotAlpha;
                curPivotY += (targetPivotY - curPivotY) * pivotAlpha;
                curFocusDepth += (focusDepthTarget - curFocusDepth) * zoomAlpha;
            }

            curMode = mode;

            return new CodeFlowCameraState
            {
                Mode = curMode,
                PivotX = curPivotX,
                PivotY = curPivotY,
                OffsetX = curOffsetX,
                OffsetY = curOffsetY,
                Zoom = Math.Max(1.0, Math.Min(1.70, curZoom)),
                FocusDepth = curFocusDepth,
                FramingWasClamped = clamped
            };
        }
    }
}
