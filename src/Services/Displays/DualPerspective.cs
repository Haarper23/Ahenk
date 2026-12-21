using System;
using System.Collections.Generic;
using System.Windows;
using Ahenk.Domain;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Services.Displays
{
    // Phase 9.5 + 9.6.1 Cross-Display Lyric Choreography:
    // Separates physical monitors from relay-participating lyric monitors, selects a strictly
    // unique primary monitor, and drives WordJourney / FocusTransfer / CompanionDisplay from one
    // shared monotonic media clock without losing active lyrics on any transition frame.
    internal static class DualPerspective
    {
        internal static string DefaultRole(int index, int count)
        {
            if (count <= 1) return "KineticType";
            if (count == 2) return index == 0 ? "KineticType" : "Editorial";
            if (index == 0) return "AlbumCanvas";
            if (index == 1) return "KineticType";
            return "Messenger";
        }

        // Selects at most ONE primary viewport deterministically across all active viewports.
        // Never allows both i==0 and a right-hand IsPrimary monitor to claim primary role simultaneously.
        internal static int SelectPrimaryViewportIndex(IList<DisplayViewport> views)
        {
            if (views == null || views.Count == 0) return -1;
            for (int i = 0; i < views.Count; i++)
            {
                if (views[i] != null && views[i].Display != null && views[i].Display.IsPrimary)
                    return i;
            }
            int bestIdx = 0;
            double bestDistSq = double.PositiveInfinity;
            for (int i = 0; i < views.Count; i++)
            {
                var vp = views[i];
                if (vp == null || vp.Display == null) continue;
                var b = vp.Display.PhysicalBounds;
                double cx = b.X + b.Width * 0.5;
                double cy = b.Y + b.Height * 0.5;
                double distSq = cx * cx + cy * cy;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        internal static bool IsExcludedFromLyricRelay(string role)
        {
            if (string.IsNullOrWhiteSpace(role)) return false;
            return string.Equals(role, "AlbumCanvas", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Clock", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Ambient", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Mirror", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Panorama", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsLyricCapableRole(string role)
        {
            if (string.IsNullOrWhiteSpace(role)) return false;
            return !string.Equals(role, "AlbumCanvas", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(role, "Ambient", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(role, "Clock", StringComparison.OrdinalIgnoreCase);
        }

        internal static void Assign(DisplayTopology topology, LightSettings settings)
        {
            if (topology == null || topology.ActiveViewports.Count == 0) return;
            var views = topology.ActiveViewports;
            string choreo = LightSettings.NormalizeDualChoreographyMode(settings != null ? settings.DualChoreographyMode : null);
            int primaryIdx = SelectPrimaryViewportIndex(views);

            string preferredStyle = settings != null ? settings.EffectiveStyle : null;
            bool[] hasManual = new bool[views.Count];
            for (int i = 0; i < views.Count; i++)
            {
                var view = views[i];
                view.SceneAnchor = null;
                view.RelayIndex = -1;
                string role = (settings != null && view.Display != null)
                    ? settings.GetActiveModeMonitorRole(view.Display.DeviceId)
                    : "";
                string resolvedRole = !string.IsNullOrWhiteSpace(role)
                    ? MultiDisplayCoordinator.ResolveCanonicalAssignedRole(role, settings)
                    : "";
                if (!string.IsNullOrEmpty(resolvedRole))
                {
                    view.AssignedRole = resolvedRole;
                    hasManual[i] = true;
                }
                else
                {
                    view.AssignedRole = ResolveChoreographedRole(view, i, primaryIdx, views.Count, choreo, preferredStyle);
                }
            }

            // Guarantee automatic multi-display layouts never leave zero lyric-capable screens
            bool anyAuto = Array.IndexOf(hasManual, false) >= 0;
            if (anyAuto)
            {
                bool hasLyricScreen = false;
                for (int i = 0; i < views.Count; i++)
                {
                    if (IsLyricCapableRole(views[i].AssignedRole))
                    {
                        hasLyricScreen = true;
                        break;
                    }
                }
                if (!hasLyricScreen)
                {
                    for (int i = 0; i < views.Count; i++)
                    {
                        if (!hasManual[i])
                        {
                            views[i].AssignedRole = (choreo == "WordJourney" || choreo == "FocusTransfer") ? "Relay" : "KineticType";
                            break;
                        }
                    }
                }
            }

            // Build ordered relay participant list excluding AlbumCanvas, Clock, Ambient, Mirror, Panorama
            int count = 0;
            bool multiWordOrFocus = (choreo == "WordJourney" || choreo == "FocusTransfer");
            for (int i = 0; i < views.Count; i++)
            {
                var view = views[i];
                bool participates = !IsExcludedFromLyricRelay(view.AssignedRole)
                    && (string.Equals(view.AssignedRole, "Relay", StringComparison.OrdinalIgnoreCase) || multiWordOrFocus);
                view.RelayIndex = participates ? count++ : -1;
            }

            for (int i = 0; i < views.Count; i++)
            {
                var view = views[i];
                view.RelayCount = count;
                view.OriginalLightWorld = view.LightWorld;
                view.DualLight = true;
                if (topology.VirtualSceneSize.Width > 0 && topology.VirtualSceneSize.Height > 0)
                    view.LightWorld = topology.VirtualSceneSize;
            }
        }

        static string ResolveChoreographedRole(DisplayViewport view, int index, int primaryIdx, int totalCount, string choreo, string preferredStyle)
        {
            if (choreo == "Relay")
                return DefaultRole(index, totalCount);

            bool isPortrait = view != null && view.Display != null && view.Display.IsPortrait;
            bool isPrimary = index == primaryIdx;

            if (totalCount <= 1)
            {
                if (string.Equals(preferredStyle, "CodeFlow", StringComparison.OrdinalIgnoreCase))
                    return "CodeFlow";
                return isPortrait ? "Editorial" : "KineticType";
            }

            if (choreo == "CompanionDisplay")
            {
                if (string.Equals(preferredStyle, "CodeFlow", StringComparison.OrdinalIgnoreCase))
                    return "CodeFlow";
                return isPrimary ? "AlbumCanvas" : (isPortrait ? "Editorial" : "Constellation");
            }

            if (choreo == "CinematicPanorama")
                return "Panorama";

            if (choreo == "AdaptiveArrangement")
            {
                if (string.Equals(preferredStyle, "CodeFlow", StringComparison.OrdinalIgnoreCase))
                    return isPrimary ? "AlbumCanvas" : ((totalCount == 2 || isPortrait) ? "CodeFlow" : "Relay");
                if (totalCount == 2)
                    return isPrimary ? "AlbumCanvas" : (isPortrait ? "Editorial" : "KineticType");
                return isPrimary ? "AlbumCanvas" : (isPortrait ? "Editorial" : "Relay");
            }

            if (choreo == "WordJourney" || choreo == "FocusTransfer")
                return (totalCount >= 3 && isPrimary) ? "AlbumCanvas" : "Relay";

            return DefaultRole(index, totalCount);
        }

        static int Owner(List<Line> lines, int index, int count, out int previous)
        {
            previous = -1;
            int turn = -1;
            for (int i = 0; i <= index && i < lines.Count; i++)
                if (lines[i] != null && !lines[i].IsSilenceMarker && !string.IsNullOrWhiteSpace(lines[i].Text))
                {
                    previous = turn;
                    turn++;
                }
            if (previous >= 0) previous %= count;
            return turn < 0 ? 0 : turn % count;
        }

        internal static double Blend(DisplayViewport view, List<Line> lines, double time, bool reduced, out double sample)
        {
            sample = time;
            if (view == null || view.RelayIndex < 0 || view.RelayCount <= 1) return 1;
            if (lines == null || lines.Count == 0) return view.RelayIndex == 0 ? 1 : 0;
            int index = LrcParser.IndexAt(lines, time);
            if (index < 0) return view.RelayIndex == 0 ? 1 : 0;
            int priorOwner;
            int owner = Owner(lines, index, view.RelayCount, out priorOwner);
            var line = lines[index];
            double fadeOut = .18;
            double fadeIn = .10;
            double mixOut = reduced ? 1 : Math.Min(1, Math.Max(0, (time - line.At) / fadeOut));
            mixOut = mixOut * mixOut * (3 - 2 * mixOut);
            double mixIn = reduced ? 1 : Math.Min(1, Math.Max(0, (time - line.At) / fadeIn));
            mixIn = mixIn * mixIn * (3 - 2 * mixIn);
            double mine = owner == view.RelayIndex ? mixIn : priorOwner == view.RelayIndex ? 1 - mixOut : 0;
            if (owner != view.RelayIndex)
                for (int i = index - 1; i >= 0; i--)
                {
                    var old = lines[i];
                    if (old == null || old.IsSilenceMarker || string.IsNullOrWhiteSpace(old.Text)) continue;
                    int prev;
                    if (Owner(lines, i, view.RelayCount, out prev) != view.RelayIndex) continue;
                    sample = old.End > old.At && !double.IsInfinity(old.End) ? Math.Min(time, old.End - .02) : old.At + .05;
                    break;
                }
            return mine;
        }

        internal static double Opacity(DisplayViewport view, List<Line> lines, double time, bool reduced)
        {
            double sample;
            return Blend(view, lines, time, reduced, out sample);
        }

        internal static double SampleTime(DisplayViewport view, List<Line> lines, double time, bool reduced)
        {
            double sample;
            Blend(view, lines, time, reduced, out sample);
            return sample;
        }

        // Groups micro-short (<0.14s) syllables into stable visual turns so ultra-fast vocals don't flicker monitors
        static void ComputeCueTurns(List<RenderCue> cues, int focusIdx, out int turn, out int prevCueIdxForTurn)
        {
            turn = 0;
            prevCueIdxForTurn = -1;
            if (cues == null || cues.Count == 0 || focusIdx < 0) return;

            double lastTurnAt = cues[0].At;
            for (int i = 1; i <= focusIdx && i < cues.Count; i++)
            {
                double dt = cues[i].At - lastTurnAt;
                if (dt >= 0.14 || cues[i].IsLineStart)
                {
                    prevCueIdxForTurn = i - 1;
                    turn++;
                    lastTurnAt = cues[i].At;
                }
            }
        }

        static double Clamp01(double v) { return v <= 0 ? 0 : (v >= 1 ? 1 : v); }
        static double SmoothStep(double t) { double x = Clamp01(t); return x * x * (3.0 - 2.0 * x); }

        internal static CrossDisplayChoreographyState EvaluateChoreography(
            DisplayViewport view,
            DisplayTopology topology,
            LightSettings settings,
            List<Line> lines,
            LyricTimingKind timingKind,
            double mediaTime,
            double audioEnergy,
            bool reducedMotion,
            out double sampleTime)
        {
            sampleTime = mediaTime;
            var state = new CrossDisplayChoreographyState();
            string mode = LightSettings.NormalizeDualChoreographyMode(settings != null ? settings.DualChoreographyMode : null);
            int total = topology != null && topology.ActiveViewports != null ? Math.Max(1, topology.ActiveViewports.Count) : 1;
            int idx = view != null ? Math.Max(0, view.AssignedIndex) : 0;
            int primaryIdx = topology != null ? SelectPrimaryViewportIndex(topology.ActiveViewports) : 0;
            bool portrait = view != null && view.Display != null && view.Display.IsPortrait;

            int pIdx = view != null ? view.RelayIndex : -1;
            int pCount = view != null ? Math.Max(1, view.RelayCount) : 1;

            int companionIdx = -1;
            if (idx != primaryIdx)
            {
                if (topology != null && topology.ActiveViewports != null)
                {
                    int order = 0;
                    for (int i = 0; i < topology.ActiveViewports.Count; i++)
                    {
                        var vp = topology.ActiveViewports[i];
                        if (vp == null) continue;
                        int vpIdx = Math.Max(0, vp.AssignedIndex);
                        if (vpIdx == primaryIdx) continue;
                        if (vpIdx == idx) { companionIdx = order; break; }
                        order++;
                    }
                }
                if (companionIdx < 0)
                    companionIdx = idx < primaryIdx ? idx : idx - 1;
            }

            state.Mode = mode;
            state.DisplayIndex = idx;
            state.CompanionIndex = companionIdx;
            state.TotalDisplays = total;
            state.ParticipantIndex = pIdx;
            state.ParticipantCount = view != null && view.RelayCount > 0 ? view.RelayCount : 0;
            state.AssignedRole = view != null && !string.IsNullOrEmpty(view.AssignedRole) ? view.AssignedRole : "Primary";
            state.IsPortrait = portrait;
            state.IsPrimaryStage = idx == primaryIdx;
            state.FocusBalance = 1.0;
            state.FocusScale = 1.0;
            state.StageOpacity = 1.0;
            state.StageShiftX = 0.0;

            if (pIdx < 0 || lines == null || lines.Count == 0 || timingKind == LyricTimingKind.Instrumental || timingKind == LyricTimingKind.None)
            {
                bool isAlbum = string.Equals(state.AssignedRole, "AlbumCanvas", StringComparison.OrdinalIgnoreCase);
                state.CompanionDetail = isAlbum ? "Eşlikçi Kapak Ekranı" : (portrait ? "Dikey Sahne" : "Ana Sahne");
                return state;
            }

            if (pCount <= 1)
            {
                state.IsOwnerDisplay = true;
                state.ActiveOwnerParticipant = 0;
                state.CompanionDetail = "Tek Söz Katılımcısı";
                return state;
            }

            if (timingKind == LyricTimingKind.PlainText)
            {
                state.IsOwnerDisplay = pIdx == 0;
                state.ActiveOwnerParticipant = 0;
                state.FocusBalance = pIdx == 0 ? 1.0 : 0.72;
                state.StageOpacity = pIdx == 0 ? 1.0 : 0.80;
                state.CompanionDetail = "Zaman Damgasız Okuma";
                return state;
            }

            if (mode == "WordJourney")
            {
                var timeline = LyricCueBuilder.GetOrBuildTimeline(lines);
                var cues = timeline.Cues;
                if (cues.Count == 0) return state;

                int focusIdx, activeIdx;
                double relProg;
                LyricCueBuilder.ResolveVisualFocus(cues, mediaTime, out focusIdx, out activeIdx, out relProg);
                if (focusIdx < 0) focusIdx = 0;

                var focusCue = cues[focusIdx];
                state.IsEstimatedWordTiming = focusCue.IsEstimated;
                state.ActiveCueText = focusCue.Text ?? "";

                int turn = timeline.CueTurns[focusIdx];
                int prevCueIdx = timeline.PrevCueIdxForTurn[focusIdx];
                double groupStartTime = timeline.GroupStartTimes[focusIdx];
                int owner = turn % pCount;
                int prevOwner = turn > 0 ? (turn - 1) % pCount : owner;

                state.ActiveOwnerParticipant = owner;
                state.IsOwnerDisplay = pIdx == owner;
                state.RelayWordOffset = pIdx;

                double cueDur = (!double.IsInfinity(focusCue.End) && focusCue.End > focusCue.At) ? (focusCue.End - focusCue.At) : 0.65;
                state.TransferProgress = Clamp01((mediaTime - focusCue.At) / Math.Max(0.08, cueDur));

                // Anchor visual transition to group start so consecutive <0.14s micro-words on the same monitor never re-dip opacity/shift
                double ease = reducedMotion ? 1.0 : SmoothStep((mediaTime - groupStartTime) / 0.16);
                if (pIdx == owner)
                {
                    state.StageOpacity = 0.42 + 0.58 * ease;
                    state.FocusBalance = 0.78 + 0.22 * ease;
                    state.FocusScale = reducedMotion ? 1.0 : (1.0 + 0.032 * ease);
                    state.StageShiftX = reducedMotion ? 0.0 : ((1.0 - ease) * 18.0);
                }
                else
                {
                    bool isPrev = pIdx == prevOwner && turn > 0;
                    state.StageOpacity = isPrev ? (0.86 - 0.52 * ease) : 0.36;
                    state.FocusBalance = isPrev ? (0.72 - 0.24 * ease) : 0.42;
                    state.FocusScale = reducedMotion ? 1.0 : (isPrev ? (1.0 - 0.025 * ease) : 0.97);
                    state.StageShiftX = reducedMotion ? 0.0 : (isPrev ? (-ease * 12.0) : 0.0);

                    // Hold prior context cue timestamp so neighboring screen shows previous word smoothly rather than blinking out
                    if (prevCueIdx >= 0)
                    {
                        for (int k = prevCueIdx; k >= 0; k--)
                        {
                            if (timeline.CueTurns[k] % pCount == pIdx)
                            {
                                var held = cues[k];
                                sampleTime = (!double.IsInfinity(held.End) && held.End > held.At)
                                    ? held.At + Math.Min(0.85, (held.End - held.At) * 0.5)
                                    : held.At + 0.05;
                                break;
                            }
                        }
                    }
                }
                state.CompanionDetail = string.Format("Kelime Yolculuğu · {0}/{1}", owner + 1, pCount);
                return state;
            }

            if (mode == "FocusTransfer")
            {
                var timeline = LyricCueBuilder.GetOrBuildTimeline(lines);
                int firstVocalIdx = timeline.FirstVocalLineIndex;
                if (firstVocalIdx < 0)
                {
                    state.ActiveOwnerParticipant = 0;
                    state.IsOwnerDisplay = pIdx == 0;
                    state.FocusBalance = pIdx == 0 ? 1.0 : 0.72;
                    state.StageOpacity = 1.0;
                    state.CompanionDetail = "Enstrümantal / Giriş";
                    return state;
                }

                int lineIdx = LrcParser.IndexAt(lines, mediaTime);
                if (lineIdx < firstVocalIdx) lineIdx = firstVocalIdx;

                // Anchor focus transfer on the first real vocal line, skipping leading silence/metadata markers
                int stableTurn = 0;
                double lastSwitchAt = lines[firstVocalIdx].At;
                double switchAt = lastSwitchAt;
                for (int li = firstVocalIdx + 1; li <= lineIdx && li < lines.Count; li++)
                {
                    if (lines[li] == null || lines[li].IsSilenceMarker || string.IsNullOrWhiteSpace(lines[li].Text)) continue;
                    if (lines[li].At - lastSwitchAt >= 1.8)
                    {
                        stableTurn++;
                        lastSwitchAt = lines[li].At;
                        switchAt = lines[li].At;
                    }
                }

                int owner = stableTurn % pCount;
                int dist = Math.Abs(pIdx - owner);
                double ease = reducedMotion ? 1.0 : SmoothStep((mediaTime - switchAt) / 0.28);

                state.ActiveOwnerParticipant = owner;
                state.IsOwnerDisplay = pIdx == owner;
                state.TransferProgress = ease;
                if (dist == 0)
                {
                    state.FocusBalance = 0.72 + 0.28 * ease;
                    state.FocusScale = reducedMotion ? 1.0 : (1.0 + 0.030 * ease);
                    state.StageOpacity = 0.85 + 0.15 * ease;
                }
                else if (dist == 1)
                {
                    state.FocusBalance = reducedMotion ? 0.84 : 0.62;
                    state.FocusScale = reducedMotion ? 1.0 : 0.982;
                    state.StageOpacity = 0.74;
                }
                else
                {
                    state.FocusBalance = reducedMotion ? 0.76 : 0.42;
                    state.FocusScale = reducedMotion ? 1.0 : 0.964;
                    state.StageOpacity = 0.56;
                }
                state.CompanionDetail = string.Format("Odak Aktarımı · {0}/{1}", owner + 1, pCount);
                return state;
            }

            if (mode == "CinematicPanorama")
            {
                double bezelPx = settings != null ? settings.PanoramaBezelPx : 0;
                state.FocusBalance = bezelPx > 80 ? 0.92 : 1.0;
                state.CompanionDetail = string.Format("Sinema Panoraması ({0} ekran)", total);
                return state;
            }

            if (mode == "CompanionDisplay" || mode == "AdaptiveArrangement")
            {
                int lIdx = Math.Max(0, LrcParser.IndexAt(lines, mediaTime));
                state.SecondaryCueText = (lIdx + 1 < lines.Count && lines[lIdx + 1] != null) ? (lines[lIdx + 1].Text ?? "").Trim() : "";
                state.CompanionDetail = portrait ? "Dikey Editoryal Kolon" : "Ana Söz Sahnesi";
                return state;
            }

            // Classic Relay mode
            state.RelayLineOffset = pIdx;
            state.StageOpacity = Blend(view, lines, mediaTime, reducedMotion, out sampleTime);
            int curIdx = LrcParser.IndexAt(lines, mediaTime);
            int prior;
            int relayOwner = curIdx >= 0 ? Owner(lines, curIdx, pCount, out prior) : 0;
            state.ActiveOwnerParticipant = relayOwner;
            state.IsOwnerDisplay = pIdx == relayOwner;
            state.FocusBalance = pIdx == relayOwner ? 1.0 : 0.60;
            state.CompanionDetail = "Söz Rölesi";
            return state;
        }

        internal static CrossDisplayChoreographyState BuildChoreographyState(
            DisplayViewport view,
            DisplayTopology topology,
            LightSettings settings,
            List<Line> lines,
            double mediaTime,
            double audioEnergy)
        {
            double ignored;
            return EvaluateChoreography(view, topology, settings, lines, LyricTimingKind.WordTimed, mediaTime, audioEnergy, false, out ignored);
        }
    }
}
