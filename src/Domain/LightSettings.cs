using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace Ahenk.Domain
{
    public sealed class MonitorLightProfile
    {
        public string DeviceKey { get; set; }
        public bool Enabled { get; set; }
        public bool UseGlobalSettings { get; set; }
        public string Mode { get; set; }
        public double Brightness { get; set; }
        public string ColorMode { get; set; }
        public string CustomColor { get; set; }
        public string SecondColor { get; set; }
        public string QualityTier { get; set; }
        public bool EdgeTopEnabled { get; set; }
        public bool EdgeBottomEnabled { get; set; }
        public bool EdgeLeftEnabled { get; set; }
        public bool EdgeRightEnabled { get; set; }

        public MonitorLightProfile()
        {
            DeviceKey = "";
            Enabled = true;
            UseGlobalSettings = true;
            Mode = "Music Sync";
            Brightness = 80;
            ColorMode = "AlbumAuto";
            CustomColor = "#64E6CB";
            SecondColor = "#B085FF";
            QualityTier = "Balanced";
            EdgeTopEnabled = EdgeBottomEnabled = EdgeLeftEnabled = EdgeRightEnabled = true;
        }
    }

    public sealed class DisplayLayoutProfile
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public List<string> SelectedDisplayIds { get; set; }
        public bool PanoramaSelectionCleared { get; set; }
        public string MultiDisplayMode { get; set; }
        public string PanoramaLayoutMode { get; set; }
        public string PanoramaAlignment { get; set; }
        public string PanoramaAnchor { get; set; }
        public string PanoramaFlowDirection { get; set; }
        public string PanoramaFocusMode { get; set; }
        public string PanoramaBezelMode { get; set; }
        public int PanoramaBezelPx { get; set; }
        public string SurroundBorderMode { get; set; }
        public string SurroundLightPattern { get; set; }
        public Dictionary<string, string> StudioRoles { get; set; }

        public DisplayLayoutProfile()
        {
            Id = "";
            Name = "Düzen";
            SelectedDisplayIds = new List<string>();
            StudioRoles = new Dictionary<string, string>();
        }
    }

    public sealed class LightSettings
    {
        public string Display { get; set; }
        public string StageDisplay { get; set; }
        public bool LightsEnabled { get; set; }
        public bool WordsEnabled { get; set; }
        public string Mode { get; set; }
        public bool Album { get; set; }
        public string CustomColor { get; set; }
        public bool TwoColors { get; set; }
        public string SecondColor { get; set; }
        public string Color3 { get; set; }
        public string Color4 { get; set; }
        public string Color5 { get; set; }
        public string ColorMode { get; set; }
        public int ColorCount { get; set; }
        public double Color1Brightness { get; set; }
        public double Color2Brightness { get; set; }
        public double Color3Brightness { get; set; }
        public double Color4Brightness { get; set; }
        public double Color5Brightness { get; set; }
        public double Color1Weight { get; set; }
        public double Color2Weight { get; set; }
        public double Color3Weight { get; set; }
        public double Color4Weight { get; set; }
        public double Color5Weight { get; set; }
        public double Color1Position { get; set; }
        public double Color2Position { get; set; }
        public double Color3Position { get; set; }
        public double Color4Position { get; set; }
        public double Color5Position { get; set; }
        public bool CustomStopPositions { get; set; }
        public List<string> RecentColors { get; set; }
        public List<string> FavoriteColors { get; set; }
        public double GradientDirection { get; set; }
        public double GradientSmoothness { get; set; }
        public bool MonochromeComplementary { get; set; }
        public int LockedColorMask { get; set; }

        public double LyricSize { get; set; }
        public string LyricStyle { get; set; }
        public bool SpotifyAutoScene { get; set; }
        public bool PinSpotifyStyle { get; set; }
        internal void SetStylePin(bool enabled)
        {
            if (enabled)
            {
                LyricStyle = EffectiveStyle;
                SpotifyStyle = null;
            }
            PinSpotifyStyle = enabled;
        }
        internal string SpotifyMode;
        internal string SpotifyStyle;
        internal string EffectiveMode { get { return SpotifyMode ?? Mode; } }
        internal string EffectiveStyle { get { return SpotifyStyle ?? LyricStyle; } }

        internal string ResolveEffectiveLightingMode(MonitorLightProfile monitorProfile = null)
        {
            if (PerMonitorProfilesEnabled && monitorProfile != null && !monitorProfile.UseGlobalSettings)
                return NormalizeMode(monitorProfile.Mode);
            return NormalizeMode(EffectiveMode);
        }

        internal string ResolveEffectiveLyricStyle()
        {
            return EffectiveStyle;
        }

        public List<string> FavoriteLightingModes { get; set; }
        public List<string> RecentLightingModes { get; set; }

        internal void RecordRecentLightingMode(string mode)
        {
            string norm = NormalizeMode(mode);
            if (RecentLightingModes == null) RecentLightingModes = new List<string>();
            RecentLightingModes.RemoveAll(m => string.Equals(m, norm, StringComparison.OrdinalIgnoreCase));
            RecentLightingModes.Insert(0, norm);
            while (RecentLightingModes.Count > 6)
                RecentLightingModes.RemoveAt(RecentLightingModes.Count - 1);
        }

        internal void ToggleFavoriteLightingMode(string mode)
        {
            string norm = NormalizeMode(mode);
            if (FavoriteLightingModes == null) FavoriteLightingModes = new List<string>();
            int idx = FavoriteLightingModes.FindIndex(m => string.Equals(m, norm, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) FavoriteLightingModes.RemoveAt(idx);
            else FavoriteLightingModes.Add(norm);
        }

        internal bool IsFavoriteLightingMode(string mode)
        {
            if (FavoriteLightingModes == null) return false;
            string norm = NormalizeMode(mode);
            for (int i = 0; i < FavoriteLightingModes.Count; i++)
                if (string.Equals(FavoriteLightingModes[i], norm, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        internal void SelectSpotifyScene(string key)
        {
            if (!SpotifyAutoScene || string.IsNullOrEmpty(key))
            {
                SpotifyMode = SpotifyStyle = null;
                return;
            }
            string[] modes = { "Aurora", "Twin Comets", "Liquid Flow", "Prism Tide", "Silk Current" };
            string[] styles = { "Constellation", "Cinematic", "LiquidLyrics", "AhenkSignature", "FocusLens" };
            uint hash = 2166136261u;
            foreach (char c in key) hash = unchecked((hash ^ c) * 16777619u);
            int i = (int)(hash % modes.Length);
            while (modes[i] == EffectiveMode || styles[i] == EffectiveStyle)
                i = (i + 1) % modes.Length;
            SpotifyMode = modes[i];
            SpotifyStyle = PinSpotifyStyle ? null : styles[i];
        }

        public bool OnlineLyricsEnabled { get; set; }
        public bool SpotifyWordFlow { get; set; }
        public bool ExperimentalWordEstimate { get; set; }
        public bool ReducedMotion { get; set; }
        public bool PanoramaSoftwareRim { get; set; }
        public double Thickness { get; set; }
        public double Width { get; set; }
        public double Brightness { get; set; }
        public double CoreIntensity { get; set; }
        public double InnerGlow { get; set; }
        public double OuterGlow { get; set; }
        public double Diffusion { get; set; }
        public double GlowIntensity { get; set; }
        public double Softness { get; set; }
        public double Saturation { get; set; }
        public double CornerRadius { get; set; }
        public double AmbientBleed { get; set; }
        public double ColorTemperature { get; set; }

        public double Sensitivity { get; set; }
        public double BassSensitivity { get; set; }
        public double MidSensitivity { get; set; }
        public double TrebleSensitivity { get; set; }
        public double BeatStrength { get; set; }
        public bool BeatPredictionEnabled { get; set; }
        public int LightingOffsetMs { get; set; }
        public double AttackMs { get; set; }
        public double ReleaseMs { get; set; }

        public double AnimationSpeed { get; set; }
        public int FlowDirection { get; set; }
        public double WaveWidth { get; set; }
        public double MotionIntensity { get; set; }
        public int TransitionDurationMs { get; set; }
        public string BassOrigin { get; set; }
        public double BassSpreadSpeed { get; set; }
        public string SpectrumLayout { get; set; }
        public double BreathingCycleSec { get; set; }
        public bool AmbientAudioReactive { get; set; }

        public bool EdgeTopEnabled { get; set; }
        public bool EdgeBottomEnabled { get; set; }
        public bool EdgeLeftEnabled { get; set; }
        public bool EdgeRightEnabled { get; set; }
        public double EdgeTopIntensity { get; set; }
        public double EdgeBottomIntensity { get; set; }
        public double EdgeLeftIntensity { get; set; }
        public double EdgeRightIntensity { get; set; }
        public bool PerMonitorProfilesEnabled { get; set; }
        public List<MonitorLightProfile> MonitorProfiles { get; set; }

        public string QualityTier { get; set; }
        public int FpsLimit { get; set; }
        public string PausedLightBehavior { get; set; }
        public string ActivePresetId { get; set; }

        public int GlobalLyricOffsetMs { get; set; }
        public bool LyricsAudioReactive { get; set; }
        public double LyricsMotionIntensity { get; set; }

        // Phase 4: Typography, Lyrics Studio, Desktop Lyrics & Choreography Settings
        public string LyricFontFamily { get; set; }
        public string LyricFontWeight { get; set; }
        public double LyricLineSpacing { get; set; }
        public double LyricWordSpacing { get; set; }
        public double LyricLetterSpacing { get; set; }
        public double LyricActiveScale { get; set; }
        public double LyricSecondaryOpacity { get; set; }
        public bool LyricUseAlbumColors { get; set; }
        public string LyricHighlightColor { get; set; }
        public string LyricSecondaryColor { get; set; }
        public string LyricAlignment { get; set; }
        public double LyricShadowStrength { get; set; }
        public double LyricGlowStrength { get; set; }
        public double LyricBackgroundDimming { get; set; }
        public double LyricTransitionSoftness { get; set; }
        public double LyricCameraMovement { get; set; }
        public string ConstellationTheme { get; set; }
        public string CinematicLayout { get; set; }
        public bool DialogueLightTheme { get; set; }
        public bool DialogueAlternatingSides { get; set; }
        public string DesktopLyricsPosition { get; set; }
        public double DesktopLyricsCustomX { get; set; }
        public double DesktopLyricsCustomY { get; set; }
        public bool DesktopLyricsShowPlate { get; set; }
        public bool DesktopLyricsUseActiveStyle { get; set; }
        public List<string> FavoriteLyricStyles { get; set; }
        public bool LightingFollowsLyrics { get; set; }

        // Phase 4.5 Studio Motion, Constellation, Screensaver & Minimal Style Controls
        public double LyricMotionSpeed { get; set; }
        public double LyricDepthIntensity { get; set; }
        public double ConstellationStarDensity { get; set; }
        public double ConstellationStarBrightness { get; set; }
        public double ConstellationConnectionOpacity { get; set; }
        public double ConstellationConnectionThickness { get; set; }
        public double ConstellationNodeGlow { get; set; }
        public bool ConstellationCameraTracking { get; set; }
        public bool MinimalShowNextLine { get; set; }
        public bool ShowStageMetadata { get; set; }

        // Phase 5: Design System, Aurora Background, Scenes & AHENK Panorama Settings
        public string BackgroundMode { get; set; }
        public double BackgroundIntensity { get; set; }
        public double BackgroundMotionSpeed { get; set; }
        public bool BackgroundAudioReactive { get; set; }
        public double BackgroundDarkness { get; set; }
        public double BackgroundSaturation { get; set; }
        public string BackgroundCustomColor { get; set; }
        public bool UseDynamicAccent { get; set; }
        public bool RightPanelOpen { get; set; }
        public bool NavCollapsed { get; set; }
        public bool OnboardingCompleted { get; set; }
        public string ActiveSceneId { get; set; }

        public bool PanoramaSelectionCleared { get; set; }
        public List<string> SelectedDisplayIds { get; set; }
        public Dictionary<string, string> StudioRoles { get; set; }
        public List<DisplayLayoutProfile> SavedDisplayProfiles { get; set; }
        public string MultiDisplayMode { get; set; }
        public string PanoramaLayoutMode { get; set; }
        public string PanoramaAnchor { get; set; }
        public string PanoramaFlowDirection { get; set; }
        public string PanoramaFocusMode { get; set; }
        public string PanoramaBezelMode { get; set; }
        public int PanoramaBezelPx { get; set; }
        public string PanoramaFlowPriority { get; set; }
        public string PanoramaAlignment { get; set; }
        public string SurroundBorderMode { get; set; }
        public string SurroundLightPattern { get; set; }
        public string MiniPlayerLayout { get; set; }
        public bool MiniPlayerTopmost { get; set; }

        // Phase 8: Fullscreen 5-mode Experience, Transitions, Constellation Density & Lighting 2.0 Director
        public bool ShowVinylPlatter { get; set; }
        public string FullscreenMode { get; set; }
        public bool CinemaAlbumOnRight { get; set; }
        public bool ScreensaverShowClock { get; set; }
        public bool ScreensaverOledShift { get; set; }
        public double ScreensaverDimPercent { get; set; }
        public string TrackTransitionStyle { get; set; }
        public string LightingDirectorMode { get; set; }
        public string ConstellationDensity { get; set; }
        public bool ShowInstrumentalCountdown { get; set; }

        public LightSettings()
        {
            LightsEnabled = WordsEnabled = true;
            Display = "primary";
            StageDisplay = "auto";
            Mode = "Music Sync";
            Album = true;
            CustomColor = "#64E6CB";
            TwoColors = true;
            SecondColor = "#B085FF";
            Color3 = "#FF8FB1";
            Color4 = "#7CC7FF";
            Color5 = "#FFD39B";
            ColorMode = "AlbumAuto";
            ColorCount = 3;
            Color1Brightness = Color2Brightness = Color3Brightness = Color4Brightness = Color5Brightness = 100;
            Color1Weight = Color2Weight = Color3Weight = Color4Weight = Color5Weight = 100;
            Color1Position = 0;
            Color2Position = 25;
            Color3Position = 50;
            Color4Position = 75;
            Color5Position = 100;
            CustomStopPositions = false;
            RecentColors = new List<string>();
            FavoriteColors = new List<string>();
            FavoriteLightingModes = new List<string> { "Silk Current", "Nebula", "Aurora" };
            RecentLightingModes = new List<string>();
            GradientDirection = 0;
            GradientSmoothness = 70;
            MonochromeComplementary = false;
            LockedColorMask = 0;

            LyricSize = 30;
            LyricStyle = "AhenkSignature";
            SpotifyAutoScene = true;
            OnlineLyricsEnabled = true;
            SpotifyWordFlow = true;
            ExperimentalWordEstimate = false;
            ReducedMotion = false;

            Thickness = 2;
            Width = 36;
            Brightness = 80;
            CoreIntensity = 100;
            InnerGlow = 100;
            OuterGlow = 100;
            Diffusion = 100;
            GlowIntensity = 75;
            Softness = 65;
            Saturation = 100;
            CornerRadius = 16;
            AmbientBleed = 22;
            ColorTemperature = 0;

            Sensitivity = 65;
            BassSensitivity = 100;
            MidSensitivity = 100;
            TrebleSensitivity = 100;
            BeatStrength = 75;
            BeatPredictionEnabled = true;
            LightingOffsetMs = 0;
            AttackMs = 35;
            ReleaseMs = 240;

            AnimationSpeed = 100;
            FlowDirection = 1;
            WaveWidth = 100;
            MotionIntensity = 100;
            TransitionDurationMs = 1100;
            BassOrigin = "BottomCenter";
            BassSpreadSpeed = 100;
            SpectrumLayout = "Balanced";
            BreathingCycleSec = 6.0;
            AmbientAudioReactive = true;

            EdgeTopEnabled = EdgeBottomEnabled = EdgeLeftEnabled = EdgeRightEnabled = true;
            EdgeTopIntensity = EdgeBottomIntensity = EdgeLeftIntensity = EdgeRightIntensity = 100;
            PerMonitorProfilesEnabled = false;
            MonitorProfiles = new List<MonitorLightProfile>();

            QualityTier = "Balanced";
            FpsLimit = 60;
            PausedLightBehavior = "FadeOff";
            ActivePresetId = "ahenk-signature";

            GlobalLyricOffsetMs = 0;
            LyricsAudioReactive = true;
            LyricsMotionIntensity = 100;

            LyricFontFamily = "Segoe UI";
            LyricFontWeight = "SemiBold";
            LyricLineSpacing = 1.25;
            LyricWordSpacing = 1.0;
            LyricLetterSpacing = 0.0;
            LyricActiveScale = 1.12;
            LyricSecondaryOpacity = 0.45;
            LyricUseAlbumColors = true;
            LyricHighlightColor = "#F4C97A";
            LyricSecondaryColor = "#A8A3B8";
            LyricAlignment = "Center";
            LyricShadowStrength = 45;
            LyricGlowStrength = 55;
            LyricBackgroundDimming = 40;
            LyricTransitionSoftness = 65;
            LyricCameraMovement = 75;
            ConstellationTheme = "AlbumConstellation";
            CinematicLayout = "Centered";
            DialogueLightTheme = false;
            DialogueAlternatingSides = true;
            DesktopLyricsPosition = "BottomCenter";
            DesktopLyricsCustomX = 0.50;
            DesktopLyricsCustomY = 0.85;
            DesktopLyricsShowPlate = true;
            DesktopLyricsUseActiveStyle = true;
            FavoriteLyricStyles = new List<string> { "AhenkSignature", "Constellation", "Cinematic", "FloatingWords" };
            LightingFollowsLyrics = true;

            LyricMotionSpeed = 100;
            LyricDepthIntensity = 100;
            ConstellationStarDensity = 100;
            ConstellationStarBrightness = 100;
            ConstellationConnectionOpacity = 100;
            ConstellationConnectionThickness = 100;
            ConstellationNodeGlow = 100;
            ConstellationCameraTracking = true;
            MinimalShowNextLine = true;
            ShowStageMetadata = true;

            BackgroundMode = "Aurora";
            BackgroundIntensity = 70;
            BackgroundMotionSpeed = 60;
            BackgroundAudioReactive = true;
            BackgroundDarkness = 72;
            BackgroundSaturation = 90;
            BackgroundCustomColor = "#090B10";
            UseDynamicAccent = true;
            RightPanelOpen = true;
            NavCollapsed = false;
            OnboardingCompleted = false;
            ActiveSceneId = "golden-constellation";

            StudioRoles = new Dictionary<string, string>();
            SavedDisplayProfiles = new List<DisplayLayoutProfile>();
            SelectedDisplayIds = new List<string>();
            MultiDisplayMode = "Panorama";
            PanoramaLayoutMode = "Compact";
            PanoramaAnchor = "Center";
            PanoramaFlowDirection = "Auto";
            PanoramaFocusMode = "LyricsOnly";
            PanoramaBezelMode = "Automatic";
            PanoramaBezelPx = 32;
            PanoramaFlowPriority = "ContinuousFlow";
            PanoramaAlignment = "Center";
            SurroundBorderMode = "OuterPerimeter";
            SurroundLightPattern = "MovingGradient";
            MiniPlayerLayout = "Compact";
            MiniPlayerTopmost = true;
            ShowVinylPlatter = true;
            FullscreenMode = "AhenkCinema";
            CinemaAlbumOnRight = false;
            ScreensaverShowClock = true;
            ScreensaverOledShift = true;
            ScreensaverDimPercent = 75;
            TrackTransitionStyle = "Automatic";
            LightingDirectorMode = "Manual";
            ConstellationDensity = "Standard";
            ShowInstrumentalCountdown = true;
        }

        public void ResetLyricsToDefaults()
        {
            var d = new LightSettings();
            LyricStyle = d.LyricStyle;
            LyricSize = d.LyricSize;
            LyricFontFamily = d.LyricFontFamily;
            LyricFontWeight = d.LyricFontWeight;
            LyricLineSpacing = d.LyricLineSpacing;
            LyricWordSpacing = d.LyricWordSpacing;
            LyricLetterSpacing = d.LyricLetterSpacing;
            LyricActiveScale = d.LyricActiveScale;
            LyricSecondaryOpacity = d.LyricSecondaryOpacity;
            LyricUseAlbumColors = d.LyricUseAlbumColors;
            LyricHighlightColor = d.LyricHighlightColor;
            LyricSecondaryColor = d.LyricSecondaryColor;
            LyricAlignment = d.LyricAlignment;
            LyricShadowStrength = d.LyricShadowStrength;
            LyricGlowStrength = d.LyricGlowStrength;
            LyricBackgroundDimming = d.LyricBackgroundDimming;
            LyricTransitionSoftness = d.LyricTransitionSoftness;
            LyricCameraMovement = d.LyricCameraMovement;
            LyricsMotionIntensity = d.LyricsMotionIntensity;
            LyricMotionSpeed = d.LyricMotionSpeed;
            LyricDepthIntensity = d.LyricDepthIntensity;
            LyricsAudioReactive = d.LyricsAudioReactive;
            ReducedMotion = d.ReducedMotion;
            ConstellationTheme = d.ConstellationTheme;
            ConstellationStarDensity = d.ConstellationStarDensity;
            ConstellationStarBrightness = d.ConstellationStarBrightness;
            ConstellationConnectionOpacity = d.ConstellationConnectionOpacity;
            ConstellationConnectionThickness = d.ConstellationConnectionThickness;
            ConstellationNodeGlow = d.ConstellationNodeGlow;
            ConstellationCameraTracking = d.ConstellationCameraTracking;
            CinematicLayout = d.CinematicLayout;
            DialogueLightTheme = d.DialogueLightTheme;
            DialogueAlternatingSides = d.DialogueAlternatingSides;
            MinimalShowNextLine = d.MinimalShowNextLine;
            ShowStageMetadata = d.ShowStageMetadata;
            DesktopLyricsPosition = d.DesktopLyricsPosition;
            DesktopLyricsCustomX = d.DesktopLyricsCustomX;
            DesktopLyricsCustomY = d.DesktopLyricsCustomY;
            DesktopLyricsShowPlate = d.DesktopLyricsShowPlate;
            DesktopLyricsUseActiveStyle = d.DesktopLyricsUseActiveStyle;
        }

        public static string NormalizeConstellationTheme(string v)
        {
            if (v == "GoldenNight" || v == "AlbumConstellation" || v == "MonochromeStars") return v;
            return "AlbumConstellation";
        }

        public static string NormalizeCinematicLayout(string v)
        {
            if (v == "Centered" || v == "LeftAligned" || v == "AlbumSplit" || v == "MinimalKaraoke") return v;
            return "Centered";
        }

        public static string NormalizeDesktopLyricsPosition(string v)
        {
            if (v == "TopCenter" || v == "Center" || v == "BottomCenter" || v == "BottomLeft" || v == "BottomRight" || v == "Custom")
                return v;
            return "BottomCenter";
        }

        public static string NormalizeLyricFontWeight(string v)
        {
            if (v == "Normal" || v == "Medium" || v == "SemiBold" || v == "Bold") return v;
            return "SemiBold";
        }

        public static string NormalizeLyricAlignment(string v)
        {
            if (v == "Left" || v == "Center" || v == "Right") return v;
            return "Center";
        }

        public static string NormalizeMode(string mode)
        {
            if (mode == "Ritim" || mode == "Music Sync") return "Music Sync";
            if (mode == "Akış" || mode == "Ambient") return "Ambient";
            if (mode == "Ses seviyesi" || mode == "Bass Pulse") return "Bass Pulse";
            if (mode == "Sabit" || mode == "Static") return "Static";
            if (mode == "Twin Comets" || mode == "Prism Tide" || mode == "Silk Current") return mode;
            if (mode == "Nebula" || mode == "Eclipse" || mode == "Photon" || mode == "Solar Flare" || mode == "Velvet" || mode == "Horizon" || mode == "Chromatic Tide") return mode;
            if (mode == "Polar Silk" || mode == "Gravity Waves" || mode == "Liquid Metal" || mode == "Supernova" || mode == "Velvet Night") return mode;
            if (mode == "Aurora" || mode == "Liquid Flow" || mode == "Spectrum" || mode == "Breathing" || mode == "Cinematic")
                return mode;
            return "Music Sync";
        }

        public static string NormalizeColorMode(string raw, bool legacyAlbum)
        {
            if (raw == "AlbumAuto" || raw == "Custom" || raw == "Hybrid" || raw == "Monochrome" || raw == "Adaptive")
                return raw;
            return legacyAlbum ? "AlbumAuto" : "Custom";
        }

        public static string NormalizeQualityTier(string tier)
        {
            if (string.Equals(tier, "Automatic", StringComparison.OrdinalIgnoreCase)) return "Auto";
            if (tier == "Auto" || tier == "Eco" || tier == "Performance" || tier == "Balanced" || tier == "High" || tier == "Ultra")
                return tier;
            return "Balanced";
        }

        public static string NormalizeFullscreenMode(string mode)
        {
            if (mode == "AhenkCinema" || mode == "LyricDream" || mode == "AlbumGallery" || mode == "PanoramaImmersion" || mode == "AmbientScreensaver")
                return mode;
            return "AhenkCinema";
        }

        public static string NormalizeDirectorMode(string mode)
        {
            if (string.Equals(mode, "Auto", StringComparison.OrdinalIgnoreCase) || string.Equals(mode, "Automatic", StringComparison.OrdinalIgnoreCase))
                return "Automatic";
            if (string.Equals(mode, "AlbumColorsOnly", StringComparison.OrdinalIgnoreCase))
                return "AlbumColorsOnly";
            if (string.Equals(mode, "MusicReactiveOnly", StringComparison.OrdinalIgnoreCase))
                return "MusicReactiveOnly";
            return "Manual";
        }

        public static string NormalizeConstellationDensity(string density)
        {
            if (density == "Minimal" || density == "Standard" || density == "Cinematic")
                return density;
            return "Standard";
        }

        public static string NormalizeBassOrigin(string origin)
        {
            if (origin == "BottomCenter" || origin == "BottomCorners" || origin == "OppositeEdges" || origin == "FullPerimeter")
                return origin;
            return "BottomCenter";
        }

        public static string NormalizeSpectrumLayout(string layout)
        {
            if (layout == "Balanced" || layout == "Mirrored" || layout == "Circular" || layout == "BottomUp")
                return layout;
            return "Balanced";
        }

        public static string NormalizePausedBehavior(string val)
        {
            if (val == "FadeOff" || val == "DimStatic" || val == "AmbientIdle")
                return val;
            return "FadeOff";
        }

        static readonly string PathName = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Ahenk",
            "lighting.json");

        public static LightSettings Load()
        {
            return LoadFromPath(PathName);
        }

        internal static LightSettings LoadFromPath(string path)
        {
            try
            {
                string raw = File.ReadAllText(path);
                return DeserializeAndMigrate(raw);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            return new LightSettings();
        }

        internal static LightSettings DeserializeAndMigrate(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return new LightSettings();
            var d = new LightSettings();
            var loaded = new JavaScriptSerializer().Deserialize<LightSettings>(raw) ?? new LightSettings();

            if (string.IsNullOrEmpty(loaded.Display)) loaded.Display = d.Display;
            if (string.IsNullOrEmpty(loaded.StageDisplay)) loaded.StageDisplay = d.StageDisplay;
            if (string.IsNullOrEmpty(loaded.LyricStyle)) loaded.LyricStyle = d.LyricStyle;
            loaded.Mode = NormalizeMode(loaded.Mode);
            loaded.ColorMode = raw.IndexOf("\"ColorMode\"", StringComparison.Ordinal) >= 0
                ? NormalizeColorMode(loaded.ColorMode, loaded.Album)
                : (loaded.Album ? "AlbumAuto" : "Custom");

            // Preserve defaults for any field absent from pre-Phase-3 lighting.json files.
            if (raw.IndexOf("\"GlowIntensity\"", StringComparison.Ordinal) < 0) loaded.GlowIntensity = d.GlowIntensity;
            if (raw.IndexOf("\"Softness\"", StringComparison.Ordinal) < 0) loaded.Softness = d.Softness;
            if (raw.IndexOf("\"Saturation\"", StringComparison.Ordinal) < 0) loaded.Saturation = d.Saturation;
            if (raw.IndexOf("\"CornerRadius\"", StringComparison.Ordinal) < 0) loaded.CornerRadius = d.CornerRadius;
            if (raw.IndexOf("\"AmbientBleed\"", StringComparison.Ordinal) < 0) loaded.AmbientBleed = d.AmbientBleed;
            if (raw.IndexOf("\"ColorCount\"", StringComparison.Ordinal) < 0) loaded.ColorCount = loaded.TwoColors ? 3 : 1;
            if (raw.IndexOf("\"Color3\"", StringComparison.Ordinal) < 0) loaded.Color3 = d.Color3;
            if (raw.IndexOf("\"Color4\"", StringComparison.Ordinal) < 0) loaded.Color4 = d.Color4;
            if (raw.IndexOf("\"Color5\"", StringComparison.Ordinal) < 0) loaded.Color5 = d.Color5;
            if (raw.IndexOf("\"Color1Brightness\"", StringComparison.Ordinal) < 0) loaded.Color1Brightness = 100;
            if (raw.IndexOf("\"Color2Brightness\"", StringComparison.Ordinal) < 0) loaded.Color2Brightness = 100;
            if (raw.IndexOf("\"Color3Brightness\"", StringComparison.Ordinal) < 0) loaded.Color3Brightness = 100;
            if (raw.IndexOf("\"Color4Brightness\"", StringComparison.Ordinal) < 0) loaded.Color4Brightness = 100;
            if (raw.IndexOf("\"Color5Brightness\"", StringComparison.Ordinal) < 0) loaded.Color5Brightness = 100;
            if (raw.IndexOf("\"Color1Weight\"", StringComparison.Ordinal) < 0) loaded.Color1Weight = 100;
            if (raw.IndexOf("\"Color2Weight\"", StringComparison.Ordinal) < 0) loaded.Color2Weight = 100;
            if (raw.IndexOf("\"Color3Weight\"", StringComparison.Ordinal) < 0) loaded.Color3Weight = 100;
            if (raw.IndexOf("\"Color4Weight\"", StringComparison.Ordinal) < 0) loaded.Color4Weight = 100;
            if (raw.IndexOf("\"Color5Weight\"", StringComparison.Ordinal) < 0) loaded.Color5Weight = 100;
            if (raw.IndexOf("\"Color1Position\"", StringComparison.Ordinal) < 0) loaded.Color1Position = d.Color1Position;
            if (raw.IndexOf("\"Color2Position\"", StringComparison.Ordinal) < 0) loaded.Color2Position = d.Color2Position;
            if (raw.IndexOf("\"Color3Position\"", StringComparison.Ordinal) < 0) loaded.Color3Position = d.Color3Position;
            if (raw.IndexOf("\"Color4Position\"", StringComparison.Ordinal) < 0) loaded.Color4Position = d.Color4Position;
            if (raw.IndexOf("\"Color5Position\"", StringComparison.Ordinal) < 0) loaded.Color5Position = d.Color5Position;
            if (raw.IndexOf("\"CoreIntensity\"", StringComparison.Ordinal) < 0) loaded.CoreIntensity = d.CoreIntensity;
            if (raw.IndexOf("\"InnerGlow\"", StringComparison.Ordinal) < 0) loaded.InnerGlow = d.InnerGlow;
            if (raw.IndexOf("\"OuterGlow\"", StringComparison.Ordinal) < 0) loaded.OuterGlow = d.OuterGlow;
            if (raw.IndexOf("\"Diffusion\"", StringComparison.Ordinal) < 0) loaded.Diffusion = d.Diffusion;
            if (raw.IndexOf("\"BassSpreadSpeed\"", StringComparison.Ordinal) < 0) loaded.BassSpreadSpeed = d.BassSpreadSpeed;
            if (loaded.RecentColors == null) loaded.RecentColors = new List<string>();
            if (loaded.FavoriteColors == null) loaded.FavoriteColors = new List<string>();
            if (raw.IndexOf("\"GradientSmoothness\"", StringComparison.Ordinal) < 0) loaded.GradientSmoothness = d.GradientSmoothness;
            if (raw.IndexOf("\"BassSensitivity\"", StringComparison.Ordinal) < 0) loaded.BassSensitivity = d.BassSensitivity;
            if (raw.IndexOf("\"MidSensitivity\"", StringComparison.Ordinal) < 0) loaded.MidSensitivity = d.MidSensitivity;
            if (raw.IndexOf("\"TrebleSensitivity\"", StringComparison.Ordinal) < 0) loaded.TrebleSensitivity = d.TrebleSensitivity;
            if (raw.IndexOf("\"BeatStrength\"", StringComparison.Ordinal) < 0) loaded.BeatStrength = d.BeatStrength;
            if (raw.IndexOf("\"BeatPredictionEnabled\"", StringComparison.Ordinal) < 0) loaded.BeatPredictionEnabled = d.BeatPredictionEnabled;
            if (raw.IndexOf("\"AnimationSpeed\"", StringComparison.Ordinal) < 0) loaded.AnimationSpeed = d.AnimationSpeed;
            if (raw.IndexOf("\"FlowDirection\"", StringComparison.Ordinal) < 0) loaded.FlowDirection = d.FlowDirection;
            if (raw.IndexOf("\"WaveWidth\"", StringComparison.Ordinal) < 0) loaded.WaveWidth = d.WaveWidth;
            if (raw.IndexOf("\"MotionIntensity\"", StringComparison.Ordinal) < 0) loaded.MotionIntensity = d.MotionIntensity;
            if (raw.IndexOf("\"TransitionDurationMs\"", StringComparison.Ordinal) < 0) loaded.TransitionDurationMs = d.TransitionDurationMs;
            if (raw.IndexOf("\"BreathingCycleSec\"", StringComparison.Ordinal) < 0) loaded.BreathingCycleSec = d.BreathingCycleSec;
            if (raw.IndexOf("\"AmbientAudioReactive\"", StringComparison.Ordinal) < 0) loaded.AmbientAudioReactive = d.AmbientAudioReactive;
            if (raw.IndexOf("\"EdgeTopEnabled\"", StringComparison.Ordinal) < 0) loaded.EdgeTopEnabled = true;
            if (raw.IndexOf("\"EdgeBottomEnabled\"", StringComparison.Ordinal) < 0) loaded.EdgeBottomEnabled = true;
            if (raw.IndexOf("\"EdgeLeftEnabled\"", StringComparison.Ordinal) < 0) loaded.EdgeLeftEnabled = true;
            if (raw.IndexOf("\"EdgeRightEnabled\"", StringComparison.Ordinal) < 0) loaded.EdgeRightEnabled = true;
            if (raw.IndexOf("\"EdgeTopIntensity\"", StringComparison.Ordinal) < 0) loaded.EdgeTopIntensity = 100;
            if (raw.IndexOf("\"EdgeBottomIntensity\"", StringComparison.Ordinal) < 0) loaded.EdgeBottomIntensity = 100;
            if (raw.IndexOf("\"EdgeLeftIntensity\"", StringComparison.Ordinal) < 0) loaded.EdgeLeftIntensity = 100;
            if (raw.IndexOf("\"EdgeRightIntensity\"", StringComparison.Ordinal) < 0) loaded.EdgeRightIntensity = 100;
            if (raw.IndexOf("\"QualityTier\"", StringComparison.Ordinal) < 0) loaded.QualityTier = d.QualityTier;
            if (raw.IndexOf("\"FpsLimit\"", StringComparison.Ordinal) < 0) loaded.FpsLimit = d.FpsLimit;
            if (raw.IndexOf("\"PausedLightBehavior\"", StringComparison.Ordinal) < 0) loaded.PausedLightBehavior = d.PausedLightBehavior;
            if (raw.IndexOf("\"ActivePresetId\"", StringComparison.Ordinal) < 0) loaded.ActivePresetId = d.ActivePresetId;
            if (raw.IndexOf("\"LyricsAudioReactive\"", StringComparison.Ordinal) < 0) loaded.LyricsAudioReactive = true;
            if (raw.IndexOf("\"LyricsMotionIntensity\"", StringComparison.Ordinal) < 0) loaded.LyricsMotionIntensity = 100;

            if (string.IsNullOrWhiteSpace(loaded.LyricFontFamily)) loaded.LyricFontFamily = d.LyricFontFamily;
            if (raw.IndexOf("\"LyricFontWeight\"", StringComparison.Ordinal) < 0) loaded.LyricFontWeight = d.LyricFontWeight;
            if (raw.IndexOf("\"LyricLineSpacing\"", StringComparison.Ordinal) < 0) loaded.LyricLineSpacing = d.LyricLineSpacing;
            if (raw.IndexOf("\"LyricWordSpacing\"", StringComparison.Ordinal) < 0) loaded.LyricWordSpacing = d.LyricWordSpacing;
            if (raw.IndexOf("\"LyricLetterSpacing\"", StringComparison.Ordinal) < 0) loaded.LyricLetterSpacing = d.LyricLetterSpacing;
            if (raw.IndexOf("\"LyricActiveScale\"", StringComparison.Ordinal) < 0) loaded.LyricActiveScale = d.LyricActiveScale;
            if (raw.IndexOf("\"LyricSecondaryOpacity\"", StringComparison.Ordinal) < 0) loaded.LyricSecondaryOpacity = d.LyricSecondaryOpacity;
            if (raw.IndexOf("\"LyricUseAlbumColors\"", StringComparison.Ordinal) < 0) loaded.LyricUseAlbumColors = d.LyricUseAlbumColors;
            if (string.IsNullOrWhiteSpace(loaded.LyricHighlightColor)) loaded.LyricHighlightColor = d.LyricHighlightColor;
            if (string.IsNullOrWhiteSpace(loaded.LyricSecondaryColor)) loaded.LyricSecondaryColor = d.LyricSecondaryColor;
            if (raw.IndexOf("\"LyricAlignment\"", StringComparison.Ordinal) < 0) loaded.LyricAlignment = d.LyricAlignment;
            if (raw.IndexOf("\"LyricShadowStrength\"", StringComparison.Ordinal) < 0) loaded.LyricShadowStrength = d.LyricShadowStrength;
            if (raw.IndexOf("\"LyricGlowStrength\"", StringComparison.Ordinal) < 0) loaded.LyricGlowStrength = d.LyricGlowStrength;
            if (raw.IndexOf("\"LyricBackgroundDimming\"", StringComparison.Ordinal) < 0) loaded.LyricBackgroundDimming = d.LyricBackgroundDimming;
            if (raw.IndexOf("\"LyricTransitionSoftness\"", StringComparison.Ordinal) < 0) loaded.LyricTransitionSoftness = d.LyricTransitionSoftness;
            if (raw.IndexOf("\"LyricCameraMovement\"", StringComparison.Ordinal) < 0) loaded.LyricCameraMovement = d.LyricCameraMovement;
            if (raw.IndexOf("\"ConstellationTheme\"", StringComparison.Ordinal) < 0) loaded.ConstellationTheme = d.ConstellationTheme;
            if (raw.IndexOf("\"CinematicLayout\"", StringComparison.Ordinal) < 0) loaded.CinematicLayout = d.CinematicLayout;
            if (raw.IndexOf("\"DialogueAlternatingSides\"", StringComparison.Ordinal) < 0) loaded.DialogueAlternatingSides = d.DialogueAlternatingSides;
            if (raw.IndexOf("\"DesktopLyricsPosition\"", StringComparison.Ordinal) < 0) loaded.DesktopLyricsPosition = d.DesktopLyricsPosition;
            if (raw.IndexOf("\"DesktopLyricsCustomX\"", StringComparison.Ordinal) < 0) loaded.DesktopLyricsCustomX = d.DesktopLyricsCustomX;
            if (raw.IndexOf("\"DesktopLyricsCustomY\"", StringComparison.Ordinal) < 0) loaded.DesktopLyricsCustomY = d.DesktopLyricsCustomY;
            if (raw.IndexOf("\"DesktopLyricsShowPlate\"", StringComparison.Ordinal) < 0) loaded.DesktopLyricsShowPlate = d.DesktopLyricsShowPlate;
            if (raw.IndexOf("\"DesktopLyricsUseActiveStyle\"", StringComparison.Ordinal) < 0) loaded.DesktopLyricsUseActiveStyle = d.DesktopLyricsUseActiveStyle;
            if (loaded.FavoriteLyricStyles == null) loaded.FavoriteLyricStyles = new List<string>(d.FavoriteLyricStyles);
            if (loaded.FavoriteLightingModes == null) loaded.FavoriteLightingModes = new List<string>(new[] { "Silk Current", "Nebula", "Aurora" });
            if (loaded.RecentLightingModes == null) loaded.RecentLightingModes = new List<string>();
            if (raw.IndexOf("\"LightingFollowsLyrics\"", StringComparison.Ordinal) < 0) loaded.LightingFollowsLyrics = d.LightingFollowsLyrics;
            if (raw.IndexOf("\"LyricMotionSpeed\"", StringComparison.Ordinal) < 0) loaded.LyricMotionSpeed = d.LyricMotionSpeed;
            if (raw.IndexOf("\"LyricDepthIntensity\"", StringComparison.Ordinal) < 0) loaded.LyricDepthIntensity = d.LyricDepthIntensity;
            if (raw.IndexOf("\"ConstellationStarDensity\"", StringComparison.Ordinal) < 0) loaded.ConstellationStarDensity = d.ConstellationStarDensity;
            if (raw.IndexOf("\"ConstellationStarBrightness\"", StringComparison.Ordinal) < 0) loaded.ConstellationStarBrightness = d.ConstellationStarBrightness;
            if (raw.IndexOf("\"ConstellationConnectionOpacity\"", StringComparison.Ordinal) < 0) loaded.ConstellationConnectionOpacity = d.ConstellationConnectionOpacity;
            if (raw.IndexOf("\"ConstellationConnectionThickness\"", StringComparison.Ordinal) < 0) loaded.ConstellationConnectionThickness = d.ConstellationConnectionThickness;
            if (raw.IndexOf("\"ConstellationNodeGlow\"", StringComparison.Ordinal) < 0) loaded.ConstellationNodeGlow = d.ConstellationNodeGlow;
            if (raw.IndexOf("\"ConstellationCameraTracking\"", StringComparison.Ordinal) < 0) loaded.ConstellationCameraTracking = d.ConstellationCameraTracking;
            if (raw.IndexOf("\"MinimalShowNextLine\"", StringComparison.Ordinal) < 0) loaded.MinimalShowNextLine = d.MinimalShowNextLine;
            if (raw.IndexOf("\"ShowStageMetadata\"", StringComparison.Ordinal) < 0) loaded.ShowStageMetadata = d.ShowStageMetadata;
            if (raw.IndexOf("\"OnlineLyricsEnabled\"", StringComparison.Ordinal) < 0) loaded.OnlineLyricsEnabled = true;

            // Phase 5 migrations (preserve existing users' settings; skip forced onboarding for upgraded configs)
            if (raw.IndexOf("\"BackgroundMode\"", StringComparison.Ordinal) < 0) loaded.BackgroundMode = d.BackgroundMode;
            if (raw.IndexOf("\"BackgroundIntensity\"", StringComparison.Ordinal) < 0) loaded.BackgroundIntensity = d.BackgroundIntensity;
            if (raw.IndexOf("\"BackgroundMotionSpeed\"", StringComparison.Ordinal) < 0) loaded.BackgroundMotionSpeed = d.BackgroundMotionSpeed;
            if (raw.IndexOf("\"BackgroundAudioReactive\"", StringComparison.Ordinal) < 0) loaded.BackgroundAudioReactive = d.BackgroundAudioReactive;
            if (raw.IndexOf("\"BackgroundDarkness\"", StringComparison.Ordinal) < 0) loaded.BackgroundDarkness = d.BackgroundDarkness;
            if (raw.IndexOf("\"BackgroundSaturation\"", StringComparison.Ordinal) < 0) loaded.BackgroundSaturation = d.BackgroundSaturation;
            if (string.IsNullOrWhiteSpace(loaded.BackgroundCustomColor)) loaded.BackgroundCustomColor = d.BackgroundCustomColor;
            if (raw.IndexOf("\"UseDynamicAccent\"", StringComparison.Ordinal) < 0) loaded.UseDynamicAccent = d.UseDynamicAccent;
            if (raw.IndexOf("\"RightPanelOpen\"", StringComparison.Ordinal) < 0) loaded.RightPanelOpen = d.RightPanelOpen;
            if (raw.IndexOf("\"NavCollapsed\"", StringComparison.Ordinal) < 0) loaded.NavCollapsed = d.NavCollapsed;
            if (raw.IndexOf("\"OnboardingCompleted\"", StringComparison.Ordinal) < 0) loaded.OnboardingCompleted = !string.IsNullOrWhiteSpace(raw);
            if (string.IsNullOrWhiteSpace(loaded.ActiveSceneId)) loaded.ActiveSceneId = d.ActiveSceneId;
            if (loaded.SelectedDisplayIds == null) loaded.SelectedDisplayIds = new List<string>();
            if (loaded.SavedDisplayProfiles == null) loaded.SavedDisplayProfiles = new List<DisplayLayoutProfile>();
            if (loaded.StudioRoles == null) loaded.StudioRoles = new Dictionary<string, string>();
            if (raw.IndexOf("\"MultiDisplayMode\"", StringComparison.Ordinal) < 0) loaded.MultiDisplayMode = d.MultiDisplayMode;
            if (raw.IndexOf("\"PanoramaLayoutMode\"", StringComparison.Ordinal) < 0) loaded.PanoramaLayoutMode = d.PanoramaLayoutMode;
            if (raw.IndexOf("\"PanoramaFlowDirection\"", StringComparison.Ordinal) < 0) loaded.PanoramaFlowDirection = d.PanoramaFlowDirection;
            if (raw.IndexOf("\"PanoramaFocusMode\"", StringComparison.Ordinal) < 0) loaded.PanoramaFocusMode = d.PanoramaFocusMode;
            if (raw.IndexOf("\"PanoramaBezelMode\"", StringComparison.Ordinal) < 0) loaded.PanoramaBezelMode = d.PanoramaBezelMode;
            if (raw.IndexOf("\"PanoramaBezelPx\"", StringComparison.Ordinal) < 0) loaded.PanoramaBezelPx = d.PanoramaBezelPx;
            if (raw.IndexOf("\"PanoramaFlowPriority\"", StringComparison.Ordinal) < 0) loaded.PanoramaFlowPriority = d.PanoramaFlowPriority;
            if (raw.IndexOf("\"PanoramaAlignment\"", StringComparison.Ordinal) < 0) loaded.PanoramaAlignment = d.PanoramaAlignment;
            if (raw.IndexOf("\"SurroundBorderMode\"", StringComparison.Ordinal) < 0) loaded.SurroundBorderMode = d.SurroundBorderMode;
            if (raw.IndexOf("\"SurroundLightPattern\"", StringComparison.Ordinal) < 0) loaded.SurroundLightPattern = d.SurroundLightPattern;
            if (raw.IndexOf("\"MiniPlayerLayout\"", StringComparison.Ordinal) < 0) loaded.MiniPlayerLayout = d.MiniPlayerLayout;
            if (raw.IndexOf("\"ShowVinylPlatter\"", StringComparison.Ordinal) < 0) loaded.ShowVinylPlatter = d.ShowVinylPlatter;
            if (raw.IndexOf("\"FullscreenMode\"", StringComparison.Ordinal) < 0) loaded.FullscreenMode = d.FullscreenMode;
            if (raw.IndexOf("\"ScreensaverShowClock\"", StringComparison.Ordinal) < 0) loaded.ScreensaverShowClock = d.ScreensaverShowClock;
            if (raw.IndexOf("\"ScreensaverOledShift\"", StringComparison.Ordinal) < 0) loaded.ScreensaverOledShift = d.ScreensaverOledShift;
            if (raw.IndexOf("\"ScreensaverDimPercent\"", StringComparison.Ordinal) < 0) loaded.ScreensaverDimPercent = d.ScreensaverDimPercent;
            if (raw.IndexOf("\"TrackTransitionStyle\"", StringComparison.Ordinal) < 0) loaded.TrackTransitionStyle = d.TrackTransitionStyle;
            if (raw.IndexOf("\"LightingDirectorMode\"", StringComparison.Ordinal) < 0) loaded.LightingDirectorMode = d.LightingDirectorMode;
            if (raw.IndexOf("\"ConstellationDensity\"", StringComparison.Ordinal) < 0) loaded.ConstellationDensity = d.ConstellationDensity;
            if (raw.IndexOf("\"ShowInstrumentalCountdown\"", StringComparison.Ordinal) < 0) loaded.ShowInstrumentalCountdown = d.ShowInstrumentalCountdown;
            if (raw.IndexOf("\"MiniPlayerTopmost\"", StringComparison.Ordinal) < 0) loaded.MiniPlayerTopmost = d.MiniPlayerTopmost;

            loaded.SanitizeBounds();
            return loaded;
        }

        public DisplayLayoutProfile SaveCurrentDisplayProfile(string name)
        {
            if (SavedDisplayProfiles == null) SavedDisplayProfiles = new List<DisplayLayoutProfile>();
            string clean = string.IsNullOrWhiteSpace(name) ? "Ekran Düzeni " + (SavedDisplayProfiles.Count + 1) : name.Trim();
            var prof = new DisplayLayoutProfile
            {
                Id = "disp-" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Name = clean,
                SelectedDisplayIds = SelectedDisplayIds != null ? new List<string>(SelectedDisplayIds) : new List<string>(),
                PanoramaSelectionCleared = PanoramaSelectionCleared,
                MultiDisplayMode = MultiDisplayMode,
                PanoramaLayoutMode = PanoramaLayoutMode,
                PanoramaAlignment = PanoramaAlignment,
                PanoramaAnchor = PanoramaAnchor,
                PanoramaFlowDirection = PanoramaFlowDirection,
                PanoramaFocusMode = PanoramaFocusMode,
                PanoramaBezelMode = PanoramaBezelMode,
                PanoramaBezelPx = PanoramaBezelPx,
                SurroundBorderMode = SurroundBorderMode,
                SurroundLightPattern = SurroundLightPattern,
                StudioRoles = StudioRoles != null ? new Dictionary<string, string>(StudioRoles) : new Dictionary<string, string>()
            };
            SavedDisplayProfiles.Add(prof);
            return prof;
        }

        public bool ApplyDisplayProfile(string id)
        {
            if (SavedDisplayProfiles == null || string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < SavedDisplayProfiles.Count; i++)
            {
                var p = SavedDisplayProfiles[i];
                if (p == null || !string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) continue;
                SelectedDisplayIds = p.SelectedDisplayIds != null ? new List<string>(p.SelectedDisplayIds) : new List<string>();
                PanoramaSelectionCleared = p.PanoramaSelectionCleared;
                MultiDisplayMode = string.IsNullOrEmpty(p.MultiDisplayMode) ? MultiDisplayMode : p.MultiDisplayMode;
                PanoramaLayoutMode = string.IsNullOrEmpty(p.PanoramaLayoutMode) ? PanoramaLayoutMode : p.PanoramaLayoutMode;
                PanoramaAlignment = string.IsNullOrEmpty(p.PanoramaAlignment) ? PanoramaAlignment : p.PanoramaAlignment;
                PanoramaAnchor = string.IsNullOrEmpty(p.PanoramaAnchor) ? PanoramaAnchor : p.PanoramaAnchor;
                PanoramaFlowDirection = string.IsNullOrEmpty(p.PanoramaFlowDirection) ? PanoramaFlowDirection : p.PanoramaFlowDirection;
                PanoramaFocusMode = string.IsNullOrEmpty(p.PanoramaFocusMode) ? PanoramaFocusMode : p.PanoramaFocusMode;
                PanoramaBezelMode = string.IsNullOrEmpty(p.PanoramaBezelMode) ? PanoramaBezelMode : p.PanoramaBezelMode;
                PanoramaBezelPx = p.PanoramaBezelPx;
                SurroundBorderMode = string.IsNullOrEmpty(p.SurroundBorderMode) ? SurroundBorderMode : p.SurroundBorderMode;
                SurroundLightPattern = string.IsNullOrEmpty(p.SurroundLightPattern) ? SurroundLightPattern : p.SurroundLightPattern;
                StudioRoles = p.StudioRoles != null ? new Dictionary<string, string>(p.StudioRoles) : new Dictionary<string, string>();
                SanitizeBounds();
                return true;
            }
            return false;
        }

        public bool DeleteDisplayProfile(string id)
        {
            if (SavedDisplayProfiles == null || string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < SavedDisplayProfiles.Count; i++)
            {
                if (SavedDisplayProfiles[i] != null && string.Equals(SavedDisplayProfiles[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    SavedDisplayProfiles.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public void SanitizeBounds()
        {
            Mode = NormalizeMode(Mode);
            ColorMode = NormalizeColorMode(ColorMode, Album);
            QualityTier = NormalizeQualityTier(QualityTier);
            BassOrigin = NormalizeBassOrigin(BassOrigin);
            SpectrumLayout = NormalizeSpectrumLayout(SpectrumLayout);
            PausedLightBehavior = NormalizePausedBehavior(PausedLightBehavior);

            Thickness = Clamp(Thickness, 0.5, 12, 2);
            Width = Clamp(Width, 0, 100, 36);
            Brightness = Clamp(Brightness, 0, 100, 80);
            CoreIntensity = Clamp(CoreIntensity, 0, 150, 100);
            InnerGlow = Clamp(InnerGlow, 0, 150, 100);
            OuterGlow = Clamp(OuterGlow, 0, 150, 100);
            Diffusion = Clamp(Diffusion, 0, 150, 100);
            GlowIntensity = Clamp(GlowIntensity, 0, 150, 75);
            Softness = Clamp(Softness, 5, 100, 65);
            Saturation = Clamp(Saturation, 0, 180, 100);
            CornerRadius = Clamp(CornerRadius, 0, 48, 16);
            AmbientBleed = Clamp(AmbientBleed, 0, 100, 22);
            ColorTemperature = Clamp(ColorTemperature, -100, 100, 0);

            if (ColorCount < 1 || ColorCount > 5) ColorCount = 3;
            Color1Brightness = Clamp(Color1Brightness, 15, 150, 100);
            Color2Brightness = Clamp(Color2Brightness, 15, 150, 100);
            Color3Brightness = Clamp(Color3Brightness, 15, 150, 100);
            Color4Brightness = Clamp(Color4Brightness, 15, 150, 100);
            Color5Brightness = Clamp(Color5Brightness, 15, 150, 100);
            Color1Weight = Clamp(Color1Weight, 0, 100, 100);
            Color2Weight = Clamp(Color2Weight, 0, 100, 100);
            Color3Weight = Clamp(Color3Weight, 0, 100, 100);
            Color4Weight = Clamp(Color4Weight, 0, 100, 100);
            Color5Weight = Clamp(Color5Weight, 0, 100, 100);
            Color1Position = Clamp(Color1Position, 0, 100, 0);
            Color2Position = Clamp(Color2Position, 0, 100, 25);
            Color3Position = Clamp(Color3Position, 0, 100, 50);
            Color4Position = Clamp(Color4Position, 0, 100, 75);
            Color5Position = Clamp(Color5Position, 0, 100, 100);
            if (RecentColors == null) RecentColors = new List<string>();
            if (FavoriteColors == null) FavoriteColors = new List<string>();
            GradientDirection = Clamp(GradientDirection, 0, 360, 0);
            GradientSmoothness = Clamp(GradientSmoothness, 0, 100, 70);

            Sensitivity = Clamp(Sensitivity, 0, 100, 65);
            BassSensitivity = Clamp(BassSensitivity, 0, 200, 100);
            MidSensitivity = Clamp(MidSensitivity, 0, 200, 100);
            TrebleSensitivity = Clamp(TrebleSensitivity, 0, 200, 100);
            BeatStrength = Clamp(BeatStrength, 0, 150, 75);
            LightingOffsetMs = Math.Max(-500, Math.Min(500, LightingOffsetMs));
            AttackMs = Clamp(AttackMs, 10, 150, 35);
            ReleaseMs = Clamp(ReleaseMs, 80, 600, 240);

            AnimationSpeed = Clamp(AnimationSpeed, 10, 250, 100);
            FlowDirection = FlowDirection < 0 ? -1 : 1;
            WaveWidth = Clamp(WaveWidth, 20, 200, 100);
            MotionIntensity = Clamp(MotionIntensity, 0, 150, 100);
            TransitionDurationMs = Math.Max(200, Math.Min(3000, TransitionDurationMs));
            BassSpreadSpeed = Clamp(BassSpreadSpeed, 30, 220, 100);
            BreathingCycleSec = Clamp(BreathingCycleSec, 2.5, 12.0, 6.0);

            EdgeTopIntensity = Clamp(EdgeTopIntensity, 0, 100, 100);
            EdgeBottomIntensity = Clamp(EdgeBottomIntensity, 0, 100, 100);
            EdgeLeftIntensity = Clamp(EdgeLeftIntensity, 0, 100, 100);
            EdgeRightIntensity = Clamp(EdgeRightIntensity, 0, 100, 100);
            if (MonitorProfiles == null) MonitorProfiles = new List<MonitorLightProfile>();

            if (FpsLimit != 30 && FpsLimit != 60 && FpsLimit != 90 && FpsLimit != 120 && FpsLimit != 144) FpsLimit = 60;
            GlobalLyricOffsetMs = Math.Max(-5000, Math.Min(5000, GlobalLyricOffsetMs));
            LyricsMotionIntensity = Clamp(LyricsMotionIntensity, 0, 100, 100);

            LyricFontWeight = NormalizeLyricFontWeight(LyricFontWeight);
            LyricAlignment = NormalizeLyricAlignment(LyricAlignment);
            ConstellationTheme = NormalizeConstellationTheme(ConstellationTheme);
            CinematicLayout = NormalizeCinematicLayout(CinematicLayout);
            DesktopLyricsPosition = NormalizeDesktopLyricsPosition(DesktopLyricsPosition);
            LyricSize = Clamp(LyricSize, 16, 64, 30);
            LyricLineSpacing = Clamp(LyricLineSpacing, 0.85, 2.2, 1.25);
            LyricWordSpacing = Clamp(LyricWordSpacing, 0.65, 2.0, 1.0);
            LyricLetterSpacing = Clamp(LyricLetterSpacing, -1.0, 8.0, 0.0);
            LyricActiveScale = Clamp(LyricActiveScale, 1.0, 1.45, 1.12);
            LyricSecondaryOpacity = Clamp(LyricSecondaryOpacity, 0.1, 0.9, 0.45);
            LyricShadowStrength = Clamp(LyricShadowStrength, 0, 100, 45);
            LyricGlowStrength = Clamp(LyricGlowStrength, 0, 100, 55);
            LyricBackgroundDimming = Clamp(LyricBackgroundDimming, 0, 100, 40);
            LyricTransitionSoftness = Clamp(LyricTransitionSoftness, 0, 100, 65);
            LyricCameraMovement = Clamp(LyricCameraMovement, 0, 100, 75);
            DesktopLyricsCustomX = Clamp(DesktopLyricsCustomX, 0.05, 0.95, 0.50);
            DesktopLyricsCustomY = Clamp(DesktopLyricsCustomY, 0.05, 0.95, 0.85);
            if (FavoriteLyricStyles == null) FavoriteLyricStyles = new List<string>();
            LyricMotionSpeed = Clamp(LyricMotionSpeed, 40, 200, 100);
            LyricDepthIntensity = Clamp(LyricDepthIntensity, 0, 150, 100);
            ConstellationStarDensity = Clamp(ConstellationStarDensity, 0, 150, 100);
            ConstellationStarBrightness = Clamp(ConstellationStarBrightness, 0, 150, 100);
            ConstellationConnectionOpacity = Clamp(ConstellationConnectionOpacity, 0, 150, 100);
            ConstellationConnectionThickness = Clamp(ConstellationConnectionThickness, 40, 200, 100);
            ConstellationNodeGlow = Clamp(ConstellationNodeGlow, 0, 150, 100);

            if (string.IsNullOrWhiteSpace(BackgroundMode)) BackgroundMode = "Aurora";
            BackgroundIntensity = Clamp(BackgroundIntensity, 0, 100, 70);
            BackgroundMotionSpeed = Clamp(BackgroundMotionSpeed, 0, 150, 60);
            BackgroundDarkness = Clamp(BackgroundDarkness, 10, 100, 72);
            BackgroundSaturation = Clamp(BackgroundSaturation, 0, 150, 90);
            if (string.IsNullOrWhiteSpace(BackgroundCustomColor)) BackgroundCustomColor = "#090B10";
            if (string.IsNullOrWhiteSpace(ActiveSceneId)) ActiveSceneId = "golden-constellation";
            if (StudioRoles == null) StudioRoles = new Dictionary<string, string>();
            if (SelectedDisplayIds == null) SelectedDisplayIds = new List<string>();
            if (string.IsNullOrWhiteSpace(MultiDisplayMode)) MultiDisplayMode = "Panorama";
            if (string.IsNullOrWhiteSpace(PanoramaLayoutMode)) PanoramaLayoutMode = "Compact";
            if (string.IsNullOrWhiteSpace(PanoramaFlowDirection)) PanoramaFlowDirection = "Auto";
            if (PanoramaFocusMode != "AlbumHero" && PanoramaFocusMode != "LyricsAndCover") PanoramaFocusMode = "LyricsOnly";
            if (string.IsNullOrWhiteSpace(PanoramaBezelMode)) PanoramaBezelMode = "Automatic";
            PanoramaBezelPx = Math.Max(0, Math.Min(200, PanoramaBezelPx));
            if (string.IsNullOrWhiteSpace(PanoramaFlowPriority)) PanoramaFlowPriority = "ContinuousFlow";
            if (string.IsNullOrWhiteSpace(PanoramaAlignment)) PanoramaAlignment = "Center";
            if (string.IsNullOrWhiteSpace(SurroundBorderMode)) SurroundBorderMode = "OuterPerimeter";
            if (string.IsNullOrWhiteSpace(SurroundLightPattern)) SurroundLightPattern = "MovingGradient";
            if (string.IsNullOrWhiteSpace(MiniPlayerLayout)) MiniPlayerLayout = "Compact";
            FullscreenMode = NormalizeFullscreenMode(FullscreenMode);
            ScreensaverDimPercent = Clamp(ScreensaverDimPercent, 20, 95, 75);
            TrackTransitionStyle = string.IsNullOrWhiteSpace(TrackTransitionStyle) ? "Automatic" : TrackTransitionStyle;
            LightingDirectorMode = NormalizeDirectorMode(LightingDirectorMode);
            ConstellationDensity = NormalizeConstellationDensity(ConstellationDensity);
        }

        public LightSettings Clone()
        {
            string json = new JavaScriptSerializer().Serialize(this);
            return DeserializeAndMigrate(json);
        }

        static double Clamp(double v, double min, double max, double fallback)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return fallback;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        public void Save()
        {
            SaveToPath(PathName);
        }

        internal void SaveToPath(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temp, new JavaScriptSerializer().Serialize(this));
            try
            {
                if (File.Exists(path))
                    File.Replace(temp, path, null);
                else
                    File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }
    }
}
