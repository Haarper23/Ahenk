using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Forms = System.Windows.Forms;
using Line = Ahenk.Domain.Line;

namespace Ahenk.UI.Windows
{
    internal sealed class DisplaysManager
    {
        readonly Dictionary<string, OverlayWindow> windows = new Dictionary<string, OverlayWindow>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, LightingEngine> monitorEngines = new Dictionary<string, LightingEngine>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, LightSettings> cachedMonitorSettings = new Dictionary<string, LightSettings>(StringComparer.OrdinalIgnoreCase);
        bool visible;
        double thickness = 2, spread = 36, font = 30, phase;
        Color first = Colors.Turquoise, second = Colors.MediumPurple;
        AlbumPalette latestAlbumPalette;
        LyricStoryDocument activeCustomStory;
        string activeQualityTier = "Balanced";

        readonly List<string> cachedDeviceKeys = new List<string>();
        double accumulatedRasterMs;

        public int ActiveOverlayCount { get { return windows.Count; } }
        public event Action<double, double> CustomPositionChanged;

        public double ConsumeRenderCpuMs()
        {
            double val = accumulatedRasterMs;
            accumulatedRasterMs = 0;
            return val;
        }

        public List<string> GetActiveDeviceKeys()
        {
            cachedDeviceKeys.Clear();
            foreach (var key in windows.Keys)
                cachedDeviceKeys.Add(key);
            return cachedDeviceKeys;
        }

        public static Forms.Screen ResolveStageScreen(string stageSelection)
        {
            var screens = Forms.Screen.AllScreens;
            if (screens.Length == 0) return null;

            if (stageSelection == "auto")
                return screens.FirstOrDefault(s => !s.Primary) ?? screens.FirstOrDefault(s => s.Primary) ?? screens[0];

            if (stageSelection == "primary")
                return screens.FirstOrDefault(s => s.Primary) ?? screens[0];

            return screens.FirstOrDefault(s => s.DeviceName == stageSelection)
                ?? screens.FirstOrDefault(s => s.Primary)
                ?? screens[0];
        }

        public static MonitorLightProfile FindOrCreateProfile(LightSettings settings, string deviceName)
        {
            if (settings == null || string.IsNullOrEmpty(deviceName)) return null;
            if (settings.MonitorProfiles == null) settings.MonitorProfiles = new List<MonitorLightProfile>();
            for (int i = 0; i < settings.MonitorProfiles.Count; i++)
            {
                if (string.Equals(settings.MonitorProfiles[i].DeviceKey, deviceName, StringComparison.OrdinalIgnoreCase))
                    return settings.MonitorProfiles[i];
            }
            var created = new MonitorLightProfile { DeviceKey = deviceName };
            settings.MonitorProfiles.Add(created);
            return created;
        }

        public void Configure(string selection, string excludedDeviceName = null)
        {
            var screens = Forms.Screen.AllScreens;
            var wanted = selection == "*" ? screens : screens.Where(s => s.DeviceName == selection).ToArray();
            if (wanted.Length == 0) wanted = screens.Where(s => s.Primary).ToArray();
            if (!string.IsNullOrEmpty(excludedDeviceName))
                wanted = wanted.Where(s => !string.Equals(s.DeviceName, excludedDeviceName, StringComparison.OrdinalIgnoreCase)).ToArray();

            ReconcileScreens(wanted);
        }

        public void Configure(LightSettings settings, string excludedDeviceName = null)
        {
            if (settings == null || !settings.PerMonitorProfilesEnabled)
            {
                Configure(settings != null ? settings.Display : "primary", excludedDeviceName);
                return;
            }

            var screens = Forms.Screen.AllScreens;
            var wantedList = new List<Forms.Screen>();
            for (int i = 0; i < screens.Length; i++)
            {
                var sc = screens[i];
                if (!string.IsNullOrEmpty(excludedDeviceName) && string.Equals(sc.DeviceName, excludedDeviceName, StringComparison.OrdinalIgnoreCase))
                    continue;

                var prof = FindOrCreateProfile(settings, sc.DeviceName);
                if (prof != null && !prof.Enabled)
                    continue;

                wantedList.Add(sc);
            }

            ReconcileScreens(wantedList.ToArray());
            SetQualityTier(activeQualityTier, settings);
        }

        void ReconcileScreens(Forms.Screen[] wanted)
        {
            foreach (var key in windows.Keys.Where(k => !wanted.Any(s => string.Equals(s.DeviceName, k, StringComparison.OrdinalIgnoreCase))).ToArray())
            {
                windows[key].Close();
                windows.Remove(key);
                monitorEngines.Remove(key);
                cachedMonitorSettings.Remove(key);
            }

            foreach (var screen in wanted)
            {
                OverlayWindow view;
                if (!windows.TryGetValue(screen.DeviceName, out view))
                {
                    view = new OverlayWindow();
                    view.RenderCpuMeasured += ms => { accumulatedRasterMs += ms; };
                    view.CustomPositionChanged += (x, y) => { if (CustomPositionChanged != null) CustomPositionChanged(x, y); };
                    windows.Add(screen.DeviceName, view);
                    view.Shape(thickness, spread);
                    view.Palette(first, second);
                    view.SetCaptionSize(font);
                    view.SetQualityTier(activeQualityTier);
                    view.SetCustomStory(activeCustomStory);
                    view.Flow(phase);
                    if (!string.IsNullOrWhiteSpace(studioForegroundDevice))
                    {
                        bool sameMonitor = string.Equals(screen.DeviceName, studioForegroundDevice, StringComparison.OrdinalIgnoreCase);
                        view.SetStudioSelfAvoidance(sameMonitor);
                    }
                    if (visible) view.Show();
                }
                view.Place(screen.Bounds);
            }
        }

        public void SetQualityTier(string tier, LightSettings settings)
        {
            string norm = LightSettings.NormalizeQualityTier(tier);
            activeQualityTier = norm == "Auto" ? "Balanced" : norm;
            foreach (var kv in windows)
            {
                string effective = activeQualityTier;
                if (settings != null && settings.PerMonitorProfilesEnabled)
                {
                    var prof = FindOrCreateProfile(settings, kv.Key);
                    if (prof != null && !prof.UseGlobalSettings)
                        effective = LightSettings.NormalizeQualityTier(prof.QualityTier);
                }
                kv.Value.SetQualityTier(effective);
            }
        }

        public void SetTargetAlbumPalette(AlbumPalette palette, bool immediate)
        {
            latestAlbumPalette = palette;
            foreach (var eng in monitorEngines.Values)
                eng.SetTargetAlbumPalette(palette, immediate);
        }

        public void SetCustomStory(LyricStoryDocument doc)
        {
            activeCustomStory = doc;
            foreach (var win in windows.Values)
                win.SetCustomStory(doc);
        }

        public void ResetMonitorEngines()
        {
            foreach (var eng in monitorEngines.Values)
                eng.Reset();
            foreach (var win in windows.Values)
                win.ResetLyricsEnvelope();
        }

        public bool AnyOverlayTransitioningOrFading()
        {
            foreach (var eng in monitorEngines.Values)
            {
                if (eng.IsColorTransitioning || eng.IsFadingOut)
                    return true;
            }
            return false;
        }

        public bool AnyOverlayAnimating(LightSettings settings, bool playbackActive)
        {
            if (windows.Count == 0 || settings == null) return false;
            if (!settings.PerMonitorProfilesEnabled) return false;

            foreach (var kv in windows)
            {
                var prof = FindOrCreateProfile(settings, kv.Key);
                if (prof == null || !prof.Enabled) continue;
                string mode = settings.ResolveEffectiveLightingMode(prof);
                if (playbackActive && mode != "Static")
                    return true;
                if (!playbackActive && string.Equals(settings.PausedLightBehavior, "AmbientIdle", StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public void SetLyricsEditMode(bool enabled)
        {
            foreach (var w in windows.Values)
                w.SetLyricsEditMode(enabled);
        }

        string studioForegroundDevice = "";

        public void SetStudioForegroundDisplay(string studioDeviceName)
        {
            studioForegroundDevice = studioDeviceName ?? "";
            bool hasStudio = !string.IsNullOrWhiteSpace(studioForegroundDevice);
            foreach (var kv in windows)
            {
                bool sameMonitor = hasStudio && string.Equals(kv.Key, studioForegroundDevice, StringComparison.OrdinalIgnoreCase);
                kv.Value.SetStudioSelfAvoidance(sameMonitor);
            }
        }

        public void ApplyFrame(
            AudioFrame audio,
            LightSettings settings,
            LightState globalState,
            bool activeAndEnabled,
            double dt,
            double sharedClockTime,
            Line line,
            double lyricTime)
        {
            ApplyFrameUnified(audio, settings, globalState, activeAndEnabled, dt, sharedClockTime, null, LyricTimingKind.None, lyricTime, 0, null, null, null, false, false, line);
        }

        public void ApplyFrameUnified(
            AudioFrame audio,
            LightSettings settings,
            LightState globalState,
            bool activeAndEnabled,
            double dt,
            double sharedClockTime,
            List<Line> renderLines,
            LyricTimingKind timingKind,
            double lyricTime,
            double lyricsAudioLevel,
            ImageSource coverArt,
            string title,
            string artist,
            bool isPlaying,
            bool showDesktopLyrics,
            Line legacyLine = null,
            long seekGeneration = 0)
        {
            if (windows.Count == 0) return;

            bool useUnified = renderLines != null;
            bool perMon = settings != null && settings.PerMonitorProfilesEnabled;
            foreach (var kv in windows)
            {
                string dev = kv.Key;
                OverlayWindow win = kv.Value;

                LightState targetState = globalState;
                if (perMon)
                {
                    var prof = FindOrCreateProfile(settings, dev);
                    if (prof != null && !prof.UseGlobalSettings)
                    {
                        LightingEngine monEngine;
                        if (!monitorEngines.TryGetValue(dev, out monEngine))
                        {
                            monEngine = new LightingEngine();
                            if (latestAlbumPalette != null)
                                monEngine.SetTargetAlbumPalette(latestAlbumPalette, true);
                            monitorEngines[dev] = monEngine;
                        }
                        var monSettings = UpdateCachedMonitorSettings(dev, settings, prof);
                        targetState = monEngine.Update(audio, monSettings, activeAndEnabled && prof.Enabled, dt, sharedClockTime);
                    }
                }

                if (useUnified)
                    win.ApplyUnifiedState(targetState, renderLines, timingKind, lyricTime, lyricsAudioLevel, audio, settings, coverArt, title, artist, isPlaying, showDesktopLyrics, seekGeneration);
                else
                    win.ApplyLightState(targetState, legacyLine, lyricTime);
            }
        }

        LightSettings UpdateCachedMonitorSettings(string dev, LightSettings global, MonitorLightProfile prof)
        {
            LightSettings dst;
            if (!cachedMonitorSettings.TryGetValue(dev, out dst))
            {
                dst = new LightSettings();
                cachedMonitorSettings[dev] = dst;
            }
            dst.Mode = global.ResolveEffectiveLightingMode(prof);
            dst.ColorMode = LightSettings.NormalizeColorMode(prof.ColorMode, global.Album);
            dst.Album = dst.ColorMode == "AlbumAuto" || dst.ColorMode == "Adaptive";
            dst.ColorCount = global.ColorCount;
            dst.TwoColors = global.TwoColors;
            dst.CustomColor = prof.CustomColor;
            dst.SecondColor = prof.SecondColor;
            dst.Color3 = global.Color3;
            dst.Color4 = global.Color4;
            dst.Color5 = global.Color5;
            dst.Color1Brightness = global.Color1Brightness;
            dst.Color2Brightness = global.Color2Brightness;
            dst.Color3Brightness = global.Color3Brightness;
            dst.Color4Brightness = global.Color4Brightness;
            dst.Color5Brightness = global.Color5Brightness;
            dst.Color1Weight = global.Color1Weight;
            dst.Color2Weight = global.Color2Weight;
            dst.Color3Weight = global.Color3Weight;
            dst.Color4Weight = global.Color4Weight;
            dst.Color5Weight = global.Color5Weight;
            dst.Color1Position = global.Color1Position;
            dst.Color2Position = global.Color2Position;
            dst.Color3Position = global.Color3Position;
            dst.Color4Position = global.Color4Position;
            dst.Color5Position = global.Color5Position;
            dst.CustomStopPositions = global.CustomStopPositions;
            dst.GradientDirection = global.GradientDirection;
            dst.GradientSmoothness = global.GradientSmoothness;
            dst.MonochromeComplementary = global.MonochromeComplementary;
            dst.LockedColorMask = global.LockedColorMask;
            dst.ReducedMotion = global.ReducedMotion;
            dst.Thickness = global.Thickness;
            dst.Width = global.Width;
            dst.Brightness = prof.Brightness;
            dst.CoreIntensity = global.CoreIntensity;
            dst.InnerGlow = global.InnerGlow;
            dst.OuterGlow = global.OuterGlow;
            dst.Diffusion = global.Diffusion;
            dst.GlowIntensity = global.GlowIntensity;
            dst.Softness = global.Softness;
            dst.Saturation = global.Saturation;
            dst.CornerRadius = global.CornerRadius;
            dst.AmbientBleed = global.AmbientBleed;
            dst.ColorTemperature = global.ColorTemperature;
            dst.Sensitivity = global.Sensitivity;
            dst.BassSensitivity = global.BassSensitivity;
            dst.MidSensitivity = global.MidSensitivity;
            dst.TrebleSensitivity = global.TrebleSensitivity;
            dst.BeatStrength = global.BeatStrength;
            dst.BeatPredictionEnabled = global.BeatPredictionEnabled;
            dst.LightingOffsetMs = global.LightingOffsetMs;
            dst.AttackMs = global.AttackMs;
            dst.ReleaseMs = global.ReleaseMs;
            dst.AnimationSpeed = global.AnimationSpeed;
            dst.FlowDirection = global.FlowDirection;
            dst.WaveWidth = global.WaveWidth;
            dst.MotionIntensity = global.MotionIntensity;
            dst.TransitionDurationMs = global.TransitionDurationMs;
            dst.BassOrigin = global.BassOrigin;
            dst.BassSpreadSpeed = global.BassSpreadSpeed;
            dst.SpectrumLayout = global.SpectrumLayout;
            dst.BreathingCycleSec = global.BreathingCycleSec;
            dst.AmbientAudioReactive = global.AmbientAudioReactive;
            dst.EdgeTopEnabled = prof.EdgeTopEnabled;
            dst.EdgeBottomEnabled = prof.EdgeBottomEnabled;
            dst.EdgeLeftEnabled = prof.EdgeLeftEnabled;
            dst.EdgeRightEnabled = prof.EdgeRightEnabled;
            dst.EdgeTopIntensity = global.EdgeTopIntensity;
            dst.EdgeBottomIntensity = global.EdgeBottomIntensity;
            dst.EdgeLeftIntensity = global.EdgeLeftIntensity;
            dst.EdgeRightIntensity = global.EdgeRightIntensity;
            dst.QualityTier = LightSettings.NormalizeQualityTier(prof.QualityTier);
            dst.PausedLightBehavior = global.PausedLightBehavior;
            return dst;
        }

        public void Show() { visible = true; foreach (var w in windows.Values) w.Show(); }
        public void Hide() { visible = false; foreach (var w in windows.Values) w.Hide(); }
        public void Close() { visible = false; foreach (var w in windows.Values) w.Close(); windows.Clear(); monitorEngines.Clear(); cachedMonitorSettings.Clear(); }
        public void Flow(double p) { phase = p; foreach (var w in windows.Values) w.Flow(p); }
        public void Shape(double t, double s) { thickness = t; spread = s; foreach (var w in windows.Values) w.Shape(t, s); }
        public void Palette(Color a, Color b) { first = a; second = b; foreach (var w in windows.Values) w.Palette(a, b); }
        public void SetCaptionSize(double x) { font = x; foreach (var w in windows.Values) w.SetCaptionSize(x); }
        public void Render(double level, Line line, double position) { foreach (var w in windows.Values) w.Render(level, line, position); }
        public void ApplyLightState(LightState state, Line line, double position) { foreach (var w in windows.Values) w.ApplyLightState(state, line, position); }
    }
}
