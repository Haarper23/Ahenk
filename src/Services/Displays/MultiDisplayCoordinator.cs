using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Services.Displays
{
    // Phase 5.7 — Multi-Display Coordinator driving Panorama, Mirror, Studio, Focus, and SideDisplays modes
    // from one single shared timeline, audio analyzer frame, and album palette without duplicating work per monitor.
    internal sealed class MultiDisplayCoordinator : IDisposable
    {
        readonly Dictionary<string, PanoramaStageWindow> openWindows = new Dictionary<string, PanoramaStageWindow>(StringComparer.OrdinalIgnoreCase);
        DisplayTopology currentTopology = new DisplayTopology();
        readonly LightState panoramaBuffer = new LightState();
        readonly SurroundClock surroundClock = new SurroundClock();

        // Advance once per frame, never once per monitor. Keep phase on pause and slider changes.
        internal sealed class SurroundClock
        {
            double previous = double.NaN, travel, beatPhase, beatTarget;
            double lastHit = double.NegativeInfinity, previousBeat;
            bool onset, locked;

            internal double Advance(double now, bool playing, bool reduced, LightSettings s, AudioFrame audio, string pattern)
            {
                double dt = double.IsNaN(previous) ? 0 : Math.Max(0, Math.Min(0.25, now - previous));
                previous = now;
                double speed = s == null ? 1 : Math.Min(1.5, Math.Max(0, s.MotionIntensity / 100.0))
                    * Math.Min(2.5, Math.Max(0.1, s.AnimationSpeed / 100.0));
                int direction = s != null && s.FlowDirection < 0 ? -1 : 1;
                bool moving = playing && !reduced && speed > 0;
                bool currentOnset = audio != null && audio.IsOnset;
                bool currentLock = audio != null && audio.IsBeatLocked && audio.BpmConfidence >= 0.58;
                double phase = currentLock ? audio.BeatPhase : 0;
                bool hit = currentLock && locked ? phase < previousBeat - 0.5 : currentOnset && !onset;
                previousBeat = phase;
                locked = currentLock;
                onset = currentOnset;
                if (moving)
                {
                    travel += dt * speed * direction;
                    if (pattern == "AlternatingBeat" && hit && now - lastHit >= 0.15)
                    {
                        beatTarget += 0.5 * direction;
                        lastHit = now;
                    }
                    beatPhase += (beatTarget - beatPhase) * (1 - Math.Exp(-dt * speed / 0.065));
                }
                return pattern == "AlternatingBeat" ? beatPhase : travel;
            }
        }
        string effectiveTier = "Balanced";
        double pendingRenderMs;
        void OnRenderMeasured(double milliseconds) { pendingRenderMs += milliseconds; }
        public double ConsumeRenderCpuMs()
        {
            double value = pendingRenderMs;
            pendingRenderMs = 0;
            return value;
        }
        public void SetQualityTier(string tier)
        {
            effectiveTier = tier;
            foreach (var window in openWindows.Values) window.RimControl.SetQualityTier(tier);
        }

        LyricStoryDocument currentCustomStory;
        public void SetCustomStory(LyricStoryDocument doc)
        {
            currentCustomStory = doc;
            foreach (var window in openWindows.Values)
                window.Host.SetCustomStory(doc);
        }
        bool isActive;

        public bool IsActive { get { return isActive && openWindows.Count > 0; } }
        public DisplayTopology CurrentTopology { get { return currentTopology; } }
        public bool NeedsTransitionFrame
        {
            get
            {
                foreach (var win in openWindows.Values)
                    if (win.NeedsTransitionFrame) return true;
                return false;
            }
        }
        public int OpenWindowCount { get { return openWindows.Count; } }
        internal int TotalWindowsCreated { get; private set; }
        internal int TotalWindowsClosed { get; private set; }
        readonly Dictionary<string, int> perDisplaySyncCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        internal int GetDisplaySyncCount(string deviceId)
        {
            int c;
            return !string.IsNullOrEmpty(deviceId) && perDisplaySyncCount.TryGetValue(deviceId, out c) ? c : 0;
        }
        internal void ResetSyncCountsForTest() { perDisplaySyncCount.Clear(); }

        public static string PreviewEffectiveRoleForDisplay(IList<DisplayDescriptor> displays, LightSettings settings, string deviceId, out bool isAuto)
        {
            isAuto = false;
            if (string.IsNullOrWhiteSpace(deviceId)) return "";
            var s = settings ?? new LightSettings();
            string explicitRole = s.GetActiveModeMonitorRole(deviceId);
            isAuto = string.IsNullOrWhiteSpace(explicitRole);
            if (IsDisplayDisabledByRole(deviceId, s)) return "Disabled";

            var enabled = new List<DisplayDescriptor>();
            if (displays != null)
            {
                for (int i = 0; i < displays.Count; i++)
                {
                    var d = displays[i];
                    if (d != null && !IsDisplayDisabledByRole(d.DeviceId, s)) enabled.Add(d);
                }
            }
            var selIds = (s.SelectedDisplayIds != null && s.SelectedDisplayIds.Count > 0)
                ? s.SelectedDisplayIds
                : null;
            if (selIds == null && enabled.Count > 1)
            {
                selIds = new List<string>(enabled.Count);
                for (int i = 0; i < enabled.Count; i++) selIds.Add(enabled[i].DeviceId);
            }
            var topo = DisplayTopology.BuildLayout(enabled, selIds, s.PanoramaLayoutMode, s.PanoramaAlignment, s.PanoramaBezelPx, s.PanoramaBezelMode, s.SurroundBorderMode);
            AssignViewportRoles(topo, s);
            for (int i = 0; i < topo.ActiveViewports.Count; i++)
            {
                var vp = topo.ActiveViewports[i];
                if (vp.Display != null && string.Equals(vp.Display.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase))
                    return vp.AssignedRole ?? "";
            }
            return "Disabled";
        }
        public int CompositorCount
        {
            get
            {
                int count = 0;
                foreach (var window in openWindows.Values)
                    if (window.RimControl.UsedCompositor) count++;
                return count;
            }
        }

        public event Action StageClosed;
        public event Action AmbientToggleRequested;

        public void RebuildTopology(LightSettings settings)
        {
            var live = DisplayTopology.EnumerateLive();
            RebuildWithDisplays(live, settings);
        }

        internal static bool IsDisplayDisabledByRole(string deviceId, LightSettings s)
        {
            if (string.IsNullOrWhiteSpace(deviceId) || s == null) return false;
            string activeRole = s.GetActiveModeMonitorRole(deviceId);
            return LightSettings.IsDisabledMonitorRole(activeRole);
        }

        internal static string ResolveCanonicalAssignedRole(string rawRole, LightSettings settings)
        {
            string norm = LightSettings.NormalizeMonitorRole(rawRole);
            if (string.IsNullOrEmpty(norm) || norm == "Disabled") return "";
            if (norm == "Main")
            {
                string eff = settings != null ? settings.ResolveEffectiveLyricStyle() : "AhenkSignature";
                return string.IsNullOrWhiteSpace(eff) ? "AhenkSignature" : eff;
            }
            if (norm == "Companion")
            {
                string eff = settings != null ? settings.ResolveEffectiveLyricStyle() : "AhenkSignature";
                return string.Equals(eff, "Constellation", StringComparison.OrdinalIgnoreCase) ? "KineticType" : "Constellation";
            }
            if (norm == "Album") return "AlbumCanvas";
            if (norm == "Ambient") return "Ambient";
            if (norm == "Mirror") return "Mirror";
            if (norm == "Clock" || norm == "Relay") return norm;
            if (Enum.IsDefined(typeof(LyricStyleId), norm)) return norm;
            return "";
        }

        internal void RebuildWithDisplays(IList<DisplayDescriptor> displays, LightSettings settings)
        {
            var s = settings ?? new LightSettings();
            var enabledDisplays = new List<DisplayDescriptor>();
            if (displays != null)
            {
                for (int i = 0; i < displays.Count; i++)
                {
                    var d = displays[i];
                    if (d == null) continue;
                    if (IsDisplayDisabledByRole(d.DeviceId, s)) continue;
                    enabledDisplays.Add(d);
                }
            }

            currentTopology = DisplayTopology.BuildLayout(
                enabledDisplays,
                s.PanoramaSelectionCleared || (s.SelectedDisplayIds != null && s.SelectedDisplayIds.Count > 0) ? s.SelectedDisplayIds : null,
                s.PanoramaLayoutMode,
                s.PanoramaAlignment,
                s.PanoramaBezelPx,
                s.PanoramaBezelMode,
                s.SurroundBorderMode);

            AssignViewportRoles(currentTopology, s);

            if (!isActive) return;
            if (currentTopology.ActiveViewports.Count == 0)
            {
                Stop();
                if (StageClosed != null) StageClosed();
                return;
            }
            SyncOpenWindowsWithTopology();
        }

        public static void AssignViewportRoles(DisplayTopology topo, LightSettings settings)
        {
            if (topo == null || topo.ActiveViewports.Count == 0) return;
            string mode = settings != null ? (settings.MultiDisplayMode ?? "Panorama") : "Panorama";
            // A live topology can be reused across mode changes and preset edits.
            foreach (var view in topo.ActiveViewports)
            {
                if (!view.DualLight) continue;
                view.LightWorld = view.OriginalLightWorld;
                view.DualLight = false;
            }
            if (string.Equals(mode, "DualPerspective", StringComparison.OrdinalIgnoreCase))
            {
                DualPerspective.Assign(topo, settings);
                return;
            }

            Point? anchor = null;
            string target = settings == null ? null : settings.PanoramaAnchor;
            if (target == "Primary" || target == "Middle" || target == "First" || target == "Last")
            {
                var selected = topo.ActiveViewports;
                var focus = selected[target == "First" ? 0 : target == "Last" ? selected.Count - 1 : selected.Count / 2];
                if (target == "Primary") focus = selected.Find(v => v.Display.IsPrimary) ?? focus;
                Rect area = focus.ViewportRect;
                double padX = Math.Min(120, area.Width * 0.16);
                double padY = Math.Min(90, area.Height * 0.18);
                double ax = Math.Max(area.Left + padX, Math.Min(area.Right - padX, area.X + area.Width * 0.5));
                double ay = Math.Max(area.Top + padY, Math.Min(area.Bottom - padY, area.Y + area.Height * 0.56));
                anchor = new Point(ax, ay);
            }
            for (int i = 0; i < topo.ActiveViewports.Count; i++)
            {
                var vp = topo.ActiveViewports[i];
                vp.SceneAnchor = anchor;
                if (string.Equals(mode, "Mirror", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mode, "Single", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(mode, "Solo", StringComparison.OrdinalIgnoreCase))
                {
                    vp.AssignedRole = "Mirror";
                }
                else if (string.Equals(mode, "Hybrid", StringComparison.OrdinalIgnoreCase))
                {
                    if (topo.ActiveViewports.Count >= 2 && i == 0) vp.AssignedRole = "AlbumCanvas";
                    else if (i == topo.ActiveViewports.Count / 2 || vp.Display.IsPrimary) vp.AssignedRole = "Mirror";
                    else vp.AssignedRole = "Ambient";
                }
                else if (string.Equals(mode, "Studio", StringComparison.OrdinalIgnoreCase))
                {
                    string rawRole = settings != null ? settings.GetActiveModeMonitorRole(vp.Display.DeviceId) : "";
                    string resolved = ResolveCanonicalAssignedRole(rawRole, settings);
                    if (!string.IsNullOrEmpty(resolved))
                        vp.AssignedRole = resolved;
                    else if (topo.ActiveViewports.Count >= 2 && i == 0) vp.AssignedRole = "AlbumCanvas";
                    else if (topo.ActiveViewports.Count >= 3 && i == topo.ActiveViewports.Count - 1) vp.AssignedRole = "Ambient";
                    else vp.AssignedRole = "Mirror";
                }
                else if (string.Equals(mode, "Focus", StringComparison.OrdinalIgnoreCase))
                {
                    int centerIdx = topo.ActiveViewports.Count / 2;
                    vp.AssignedRole = (i == centerIdx) ? "Mirror" : "Ambient";
                }
                else if (string.Equals(mode, "SideDisplays", StringComparison.OrdinalIgnoreCase))
                {
                    string rawRole = settings != null ? settings.GetActiveModeMonitorRole(vp.Display.DeviceId) : "";
                    string resolved = ResolveCanonicalAssignedRole(rawRole, settings);
                    vp.AssignedRole = !string.IsNullOrEmpty(resolved) ? resolved : "Panorama";
                }
                else
                {
                    // Panorama mode: preserve seamless unified "Panorama" by default, but genuinely honor explicit user role overrides!
                    string rawRole = settings != null ? settings.GetActiveModeMonitorRole(vp.Display.DeviceId) : "";
                    string resolved = ResolveCanonicalAssignedRole(rawRole, settings);
                    vp.AssignedRole = !string.IsNullOrEmpty(resolved) ? resolved : "Panorama";
                }
            }
        }

        public bool IsAmbient { get { return IsActive && ambientMode; } }
        bool ambientMode;
        public void Start(LightSettings settings, bool ambient = false)
        {
            ambientMode = ambient;
            isActive = true;
            RebuildTopology(settings);
            if (IsAmbient)
            {
                foreach (var window in openWindows.Values) { window.Activate(); break; }
            }
        }

        public void Stop()
        {
            isActive = false;
            CloseAllWindows();
        }

        public void HandleDisplaySettingsChanged(LightSettings settings)
        {
            RebuildTopology(settings);
        }

        public void IdentifyAllDisplays()
        {
            foreach (var display in DisplayTopology.EnumerateLive())
            {
                PanoramaStageWindow win;
                if (openWindows.TryGetValue(display.DeviceId, out win))
                    win.FlashIdentifyBadge(display.MonitorNumber);
                else
                    PanoramaStageWindow.ShowDisplayNumber(display);
            }
        }

        public void SyncAll(
            List<Line> lines,
            LyricTimingKind timingKind,
            double lyricTime,
            double audioLevel,
            bool reducedMotion,
            AudioFrame audioFrame,
            LightSettings settings,
            ImageSource coverArt,
            string trackTitle,
            string trackArtist,
            bool isPlaying,
            long seekGeneration,
            LyricStyleId globalStyle,
            LightState baseLightState,
            double sharedClockSec, bool fetchingLyrics = false)
        {
            if (!isActive || openWindows.Count == 0) return;

            string pattern = settings != null ? (settings.SurroundLightPattern ?? "MovingGradient") : "MovingGradient";
            double patternTime = surroundClock.Advance(sharedClockSec, isPlaying, reducedMotion, settings, audioFrame, pattern);
            bool dual = settings != null && string.Equals(settings.MultiDisplayMode, "DualPerspective", StringComparison.OrdinalIgnoreCase);
            LightState shared = null;
            for (int i = 0; i < currentTopology.ActiveViewports.Count; i++)
            {
                var vp = currentTopology.ActiveViewports[i];
                if (vp.Display == null) continue;
                PanoramaStageWindow win;
                if (!openWindows.TryGetValue(vp.Display.DeviceId, out win)) continue;

                win.AmbientMode = ambientMode;
                LightState surround;
                if ((dual || vp.AssignedRole == "Panorama") && vp.LightWorld.Width > 0)
                {
                    if (shared == null)
                        shared = ComputePanoramaLight(baseLightState, vp.LightWorld, pattern, patternTime, reducedMotion, panoramaBuffer);
                    surround = shared;
                }
                else surround = reducedMotion ? baseLightState : ComputeSurroundLightState(baseLightState, vp, pattern, patternTime);
                int prevC;
                perDisplaySyncCount.TryGetValue(vp.Display.DeviceId, out prevC);
                perDisplaySyncCount[vp.Display.DeviceId] = prevC + 1;
                win.SyncFrame(lines, timingKind, lyricTime, audioLevel, reducedMotion, audioFrame, settings, coverArt, trackTitle, trackArtist, isPlaying, seekGeneration, globalStyle, surround, fetchingLyrics, i == currentTopology.ActiveViewports.Count / 2, currentTopology);
            }
        }

        internal static LightState ComputePanoramaLight(LightState source, Size scene, string pattern, double seconds, bool reduced, LightState buffer = null)
        {
            if (source == null || source.IsStaticSettled || reduced || pattern == "Uniform" ||
                !(scene.Width > 0 && scene.Height > 0)) return source;
            var result = buffer ?? new LightState();
            result.CopyFrom(source);
            var profile = result.Spatial;
            double perimeter = 2 * (scene.Width + scene.Height);
            bool silk = pattern == "SilkRelay";
            double drift = silk ? .052 * Math.Sin(seconds * .81) : 0;
            for (int i = 0; i < profile.ActivePointCount; i++)
            {
                // Top runs left to right, bottom right to left. Both share one wave.
                double distance = perimeter * i / profile.ActivePointCount;
                double x = distance < scene.Width ? distance / scene.Width :
                    Math.Max(0, Math.Min(1, (2 * scene.Width + scene.Height - distance) / scene.Width));
                double phase;
                switch (pattern)
                {
                    case "SilkRelay": phase = seconds * .215 + drift - x * .91; break;
                    case "LeftToRight": phase = seconds * .32 - x; break;
                    case "RightToLeft": phase = seconds * .32 + x; break;
                    case "CenterOutward":
                    case "CenterBassWave": phase = seconds * .42 - Math.Abs(x - .5) * 1.7; break;
                    case "OutsideInward": phase = seconds * .42 + Math.Abs(x - .5) * 1.7; break;
                    case "CircularPerimeter": phase = seconds * .30 - (distance / Math.Max(1.0, perimeter)); break;
                    case "MirroredWaves": phase = Math.Abs(x - .5) * 2.0 * Math.Cos(seconds * 1.6) * .5 + seconds * .22; break;
                    case "AlternatingBeat": phase = (x >= .5 ? 0.5 : 0.0) + seconds; break;
                    case "DistributedPalette": phase = x * .5; break;
                    default: phase = seconds * .18 - x * .82; break;
                }
                double blend = .5 + .5 * Math.Cos(phase * Math.PI * 2);
                var point = profile.Points[i];
                // A narrower crest follows the broad colour swell. Both use the
                // same world coordinate on the top and bottom of every display.
                if (silk)
                {
                    double crest = blend * blend * blend;
                    double wake = .5 + .5 * Math.Cos((phase - .18) * Math.PI * 2);
                    var ribbon = ColorScience.LerpOklab(source.Secondary, source.Primary, blend);
                    ribbon = ColorScience.LerpOklab(ribbon, source.Tertiary, .34 * wake * wake);
                    point.Color = ColorScience.LerpOklab(point.Color, ribbon, .54 + .22 * crest);
                    point.Intensity *= .72 + .18 * blend + .10 * crest;
                    profile.Points[i] = point;
                    continue;
                }
                var tint = ColorScience.LerpOklab(source.Secondary, source.Primary, blend);
                point.Color = ColorScience.LerpOklab(point.Color, tint, .42);
                if (pattern != "DistributedPalette")
                    point.Intensity *= .76 + .24 * blend;
                profile.Points[i] = point;
            }
            profile.SyncEdgeSummaries();
            return result;
        }

        public static LightState ComputeSurroundLightState(LightState baseState, DisplayViewport vp, string pattern, double sharedClockSec)
        {
            if (baseState == null) return null;
            double offset = vp != null ? vp.AmbientPhaseOffset : 0.5;
            double shift = 0;
            if (pattern == "SilkRelay")
                shift = .25 + sharedClockSec * .215 + .052 * Math.Sin(sharedClockSec * .81) - offset * .91;
            else if (string.Equals(pattern, "LeftToRight", StringComparison.OrdinalIgnoreCase))
                shift = sharedClockSec * 0.45 - offset;
            else if (string.Equals(pattern, "RightToLeft", StringComparison.OrdinalIgnoreCase))
                shift = sharedClockSec * 0.45 + offset;
            else if (string.Equals(pattern, "CenterOutward", StringComparison.OrdinalIgnoreCase)
                || string.Equals(pattern, "CenterBassWave", StringComparison.OrdinalIgnoreCase))
                shift = sharedClockSec * 0.30 - Math.Abs(offset - 0.5) * 1.4;
            else if (string.Equals(pattern, "OutsideInward", StringComparison.OrdinalIgnoreCase))
                shift = sharedClockSec * 0.30 + Math.Abs(offset - 0.5) * 1.4;
            else if (string.Equals(pattern, "CircularPerimeter", StringComparison.OrdinalIgnoreCase))
                shift = sharedClockSec * 0.28 - offset;
            else if (string.Equals(pattern, "MirroredWaves", StringComparison.OrdinalIgnoreCase))
                shift = Math.Abs(offset - 0.5) * 1.8 + sharedClockSec * 0.25;
            else if (string.Equals(pattern, "AlternatingBeat", StringComparison.OrdinalIgnoreCase))
                shift = (offset >= 0.5 ? 0.75 : 0.25) + sharedClockSec;
            else if (string.Equals(pattern, "MovingGradient", StringComparison.OrdinalIgnoreCase))
                shift = sharedClockSec * 0.25 + offset * 0.85;
            else if (string.Equals(pattern, "DistributedPalette", StringComparison.OrdinalIgnoreCase))
                shift = offset;

            var dst = new LightState();
            dst.CopyFrom(baseState);
            if (!string.Equals(pattern, "Uniform", StringComparison.OrdinalIgnoreCase))
            {
                double wave = 0.5 + 0.5 * Math.Sin(shift * Math.PI * 2.0);
                dst.Primary = ColorScience.LerpOklab(baseState.Primary, baseState.Secondary, wave * 0.65);
                dst.Secondary = ColorScience.LerpOklab(baseState.Secondary, baseState.Tertiary, wave * 0.65);
                dst.Phase = baseState.Phase + offset;
                dst.RenderRevision = unchecked(baseState.RenderRevision + (ulong)(Math.Round(offset * 100.0) + 17));
            }
            return dst;
        }

        void SyncOpenWindowsWithTopology()
        {
            var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < currentTopology.ActiveViewports.Count; i++)
            {
                var d = currentTopology.ActiveViewports[i].Display;
                if (d != null && d.IsConnected) wanted.Add(d.DeviceId);
            }

            var toClose = new List<string>();
            foreach (var k in openWindows.Keys)
                if (!wanted.Contains(k)) toClose.Add(k);
            for (int i = 0; i < toClose.Count; i++)
            {
                var closingWin = openWindows[toClose[i]];
                closingWin.RimControl.RenderCpuMeasured -= OnRenderMeasured;
                closingWin.Host.RenderCpuMeasured -= OnRenderMeasured;
                closingWin.EscapePressed -= HandleWindowEscape;
                closingWin.Close();
                openWindows.Remove(toClose[i]);
                TotalWindowsClosed++;
            }

            for (int i = 0; i < currentTopology.ActiveViewports.Count; i++)
            {
                var vp = currentTopology.ActiveViewports[i];
                if (vp.Display == null || !vp.Display.IsConnected) continue;
                PanoramaStageWindow win;
                if (!openWindows.TryGetValue(vp.Display.DeviceId, out win))
                {
                    win = new PanoramaStageWindow(vp);
                    win.RimControl.SetQualityTier(effectiveTier);
                    win.RimControl.RenderCpuMeasured += OnRenderMeasured;
                    win.Host.RenderCpuMeasured += OnRenderMeasured;
                    win.EscapePressed += HandleWindowEscape;
                    win.AmbientToggleRequested += delegate { if (AmbientToggleRequested != null) AmbientToggleRequested(); };
                    openWindows[vp.Display.DeviceId] = win;
                    TotalWindowsCreated++;
                    win.Host.SetCustomStory(currentCustomStory);
                    win.AmbientMode = ambientMode;
                    win.Show();
                }
                win.ApplyViewport(vp, currentTopology.VirtualSceneSize);
            }
        }

        void HandleWindowEscape()
        {
            Stop();
            if (StageClosed != null) StageClosed();
        }

        void CloseAllWindows()
        {
            foreach (var kv in openWindows)
                kv.Value.Close();
            openWindows.Clear();
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
