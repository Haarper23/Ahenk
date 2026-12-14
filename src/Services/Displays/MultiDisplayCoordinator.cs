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

        public void RebuildTopology(LightSettings settings)
        {
            var live = DisplayTopology.EnumerateLive();
            RebuildWithDisplays(live, settings);
        }

        internal void RebuildWithDisplays(IList<DisplayDescriptor> displays, LightSettings settings)
        {
            var s = settings ?? new LightSettings();
            currentTopology = DisplayTopology.BuildLayout(
                displays,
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
                    string role;
                    if (settings.StudioRoles != null && settings.StudioRoles.TryGetValue(vp.Display.DeviceId, out role)
                        && (role == "Ambient" || role == "Mirror" || Enum.IsDefined(typeof(LyricStyleId), role ?? "")))
                        vp.AssignedRole = role;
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
                    vp.AssignedRole = "Panorama";
                }
                else
                {
                    vp.AssignedRole = "Panorama";
                }
            }
        }

        public void Start(LightSettings settings)
        {
            isActive = true;
            RebuildTopology(settings);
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
            LightState shared = null;
            for (int i = 0; i < currentTopology.ActiveViewports.Count; i++)
            {
                var vp = currentTopology.ActiveViewports[i];
                if (vp.Display == null) continue;
                PanoramaStageWindow win;
                if (!openWindows.TryGetValue(vp.Display.DeviceId, out win)) continue;

                LightState surround;
                if (vp.AssignedRole == "Panorama" && vp.LightWorld.Width > 0)
                {
                    if (shared == null)
                        shared = ComputePanoramaLight(baseLightState, vp.LightWorld, pattern, sharedClockSec, reducedMotion, panoramaBuffer);
                    surround = shared;
                }
                else surround = ComputeSurroundLightState(baseLightState, vp, pattern, sharedClockSec);
                win.SyncFrame(lines, timingKind, lyricTime, audioLevel, reducedMotion, audioFrame, settings, coverArt, trackTitle, trackArtist, isPlaying, seekGeneration, globalStyle, surround, fetchingLyrics, i == currentTopology.ActiveViewports.Count / 2);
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
            for (int i = 0; i < profile.ActivePointCount; i++)
            {
                // Top runs left to right, bottom right to left. Both share one wave.
                double distance = perimeter * i / profile.ActivePointCount;
                double x = distance < scene.Width ? distance / scene.Width :
                    Math.Max(0, Math.Min(1, (2 * scene.Width + scene.Height - distance) / scene.Width));
                double phase;
                switch (pattern)
                {
                    case "LeftToRight": phase = seconds * .32 - x; break;
                    case "RightToLeft": phase = seconds * .32 + x; break;
                    case "CenterOutward":
                    case "CenterBassWave": phase = seconds * .42 - Math.Abs(x - .5) * 1.7; break;
                    case "OutsideInward": phase = seconds * .42 + Math.Abs(x - .5) * 1.7; break;
                    case "CircularPerimeter": phase = seconds * .30 - (distance / Math.Max(1.0, perimeter)); break;
                    case "MirroredWaves": phase = Math.Abs(x - .5) * 2.0 * Math.Cos(seconds * 1.6) * .5 + seconds * .22; break;
                    case "AlternatingBeat": phase = (x >= .5 ? 0.5 : 0.0) + seconds * .45; break;
                    case "DistributedPalette": phase = x * .5; break;
                    default: phase = seconds * .18 - x * .82; break;
                }
                double blend = .5 + .5 * Math.Cos(phase * Math.PI * 2);
                var point = profile.Points[i];
                var tint = ColorScience.LerpOklab(source.Secondary, source.Primary, blend);
                point.Color = ColorScience.LerpOklab(point.Color, tint, .42);
                if (pattern != "DistributedPalette")
                    point.Intensity *= .76 + .24 * blend;
                profile.Points[i] = point;
            }
            return result;
        }

        public static LightState ComputeSurroundLightState(LightState baseState, DisplayViewport vp, string pattern, double sharedClockSec)
        {
            if (baseState == null) return null;
            double offset = vp != null ? vp.AmbientPhaseOffset : 0.5;
            double shift = 0;
            if (string.Equals(pattern, "LeftToRight", StringComparison.OrdinalIgnoreCase))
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
                shift = (offset >= 0.5 ? 0.5 : 0.0) + sharedClockSec * 0.45;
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
                openWindows[toClose[i]].Close();
                openWindows.Remove(toClose[i]);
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
                    openWindows[vp.Display.DeviceId] = win;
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
