using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using Ahenk.Services.Lighting;

namespace Ahenk.Domain
{
    public sealed class AhenkScene
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public bool IsBuiltIn { get; set; }
        public string PresetId { get; set; }
        public string LightMode { get; set; }
        public string LightPattern { get; set; }
        public string ThirdHex { get; set; }
        public string LyricStyle { get; set; }
        public string ConstellationTheme { get; set; }
        public string BackgroundMode { get; set; }
        public double BackgroundIntensity { get; set; }
        public string ColorMode { get; set; }
        public string PrimaryHex { get; set; }
        public string SecondaryHex { get; set; }
        public string AccentHex { get; set; }
        public double MusicSensitivity { get; set; }
        public double MotionIntensity { get; set; }
        public bool ReducedMotion { get; set; }
        public string MultiDisplayMode { get; set; }
        public bool UseAlbumColors { get; set; }
        public bool ShowStageMetadata { get; set; }
    }

    internal sealed class SceneStore
    {
        static readonly string StorePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Ahenk", "scenes.json");

        readonly List<AhenkScene> scenes = new List<AhenkScene>();
        readonly string persistencePath;
        AhenkScene lastDeletedScene;

        public SceneStore() : this(StorePath) { }

        public bool CanUndoDelete { get { return lastDeletedScene != null; } }

        internal SceneStore(string customPath)
        {
            persistencePath = customPath ?? StorePath;
            SeedBuiltInScenes();
            LoadCustomScenes();
        }

        public IList<AhenkScene> GetAll() { return scenes.AsReadOnly(); }

        public AhenkScene FindById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            for (int i = 0; i < scenes.Count; i++)
                if (string.Equals(scenes[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    return scenes[i];
            return null;
        }

        public static void ApplyScene(AhenkScene scene, LightSettings settings, PresetStore presetStore)
        {
            if (scene == null || settings == null) return;
            if (!string.IsNullOrWhiteSpace(scene.PresetId) && presetStore != null)
            {
                var p = presetStore.FindById(scene.PresetId);
                if (p != null) PresetStore.ApplyTo(p, settings);
            }
            settings.ActiveSceneId = scene.Id;
            if (scene.IsBuiltIn && !string.IsNullOrEmpty(scene.LightMode) && string.IsNullOrEmpty(scene.PresetId))
                settings.ActivePresetId = "";
            if (!string.IsNullOrEmpty(scene.LightMode)) settings.Mode = LightSettings.NormalizeMode(scene.LightMode);
            if (!string.IsNullOrEmpty(scene.LightPattern)) settings.SurroundLightPattern = scene.LightPattern;
            if (!string.IsNullOrEmpty(scene.ThirdHex))
            {
                settings.Color3 = scene.ThirdHex;
                settings.ColorCount = 3;
            }
            if (!string.IsNullOrWhiteSpace(scene.LyricStyle)) settings.LyricStyle = scene.LyricStyle;
            if (!string.IsNullOrWhiteSpace(scene.ConstellationTheme)) settings.ConstellationTheme = scene.ConstellationTheme;
            if (!string.IsNullOrWhiteSpace(scene.BackgroundMode)) settings.BackgroundMode = scene.BackgroundMode;
            settings.BackgroundIntensity = scene.BackgroundIntensity;
            if (!string.IsNullOrWhiteSpace(scene.ColorMode))
            {
                settings.ColorMode = scene.ColorMode;
                settings.Album = scene.UseAlbumColors;
            }
            settings.LyricUseAlbumColors = scene.UseAlbumColors;
            if (!string.IsNullOrWhiteSpace(scene.PrimaryHex)) settings.CustomColor = scene.PrimaryHex;
            if (!string.IsNullOrWhiteSpace(scene.SecondaryHex)) settings.SecondColor = scene.SecondaryHex;
            if (!string.IsNullOrWhiteSpace(scene.AccentHex)) settings.LyricHighlightColor = scene.AccentHex;
            settings.Sensitivity = scene.MusicSensitivity;
            settings.LyricsMotionIntensity = scene.MotionIntensity;
            settings.ReducedMotion = scene.ReducedMotion;
            if (!string.IsNullOrWhiteSpace(scene.MultiDisplayMode)) settings.MultiDisplayMode = scene.MultiDisplayMode;
            settings.ShowStageMetadata = scene.ShowStageMetadata;
            settings.SanitizeBounds();
        }

        public AhenkScene SaveCustomScene(string name, string description, LightSettings settings)
        {
            if (settings == null) return null;
            string cleanName = string.IsNullOrWhiteSpace(name) ? "Özel Sahne " + (scenes.Count + 1) : name.Trim();
            var custom = new AhenkScene
            {
                Id = "custom-" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Name = cleanName,
                Description = string.IsNullOrWhiteSpace(description) ? "Kullanıcı tarafından kaydedilen özel müzik sahnesi." : description.Trim(),
                IsBuiltIn = false,
                PresetId = settings.ActivePresetId,
                LightMode = settings.Mode,
                LightPattern = settings.SurroundLightPattern,
                ThirdHex = settings.ColorCount == 3 ? settings.Color3 : null,
                LyricStyle = settings.LyricStyle,
                ConstellationTheme = settings.ConstellationTheme,
                BackgroundMode = settings.BackgroundMode,
                BackgroundIntensity = settings.BackgroundIntensity,
                ColorMode = settings.ColorMode,
                PrimaryHex = settings.CustomColor,
                SecondaryHex = settings.SecondColor,
                AccentHex = settings.LyricHighlightColor,
                MusicSensitivity = settings.Sensitivity,
                MotionIntensity = settings.LyricsMotionIntensity,
                ReducedMotion = settings.ReducedMotion,
                MultiDisplayMode = settings.MultiDisplayMode,
                UseAlbumColors = settings.LyricUseAlbumColors,
                ShowStageMetadata = settings.ShowStageMetadata
            };
            scenes.Add(custom);
            SaveCustomScenes();
            return custom;
        }

        public bool DeleteCustomScene(string id)
        {
            for (int i = 0; i < scenes.Count; i++)
            {
                if (string.Equals(scenes[i].Id, id, StringComparison.OrdinalIgnoreCase) && !scenes[i].IsBuiltIn)
                {
                    lastDeletedScene = scenes[i];
                    scenes.RemoveAt(i);
                    SaveCustomScenes();
                    return true;
                }
            }
            return false;
        }

        public AhenkScene UndoLastDelete()
        {
            if (lastDeletedScene == null) return null;
            var restored = lastDeletedScene;
            lastDeletedScene = null;
            if (FindById(restored.Id) == null)
            {
                scenes.Add(restored);
                SaveCustomScenes();
            }
            return restored;
        }

        public AhenkScene DuplicateScene(string id)
        {
            var src = FindById(id);
            if (src == null) return null;
            var copy = new AhenkScene
            {
                Id = "custom-" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Name = (src.Name ?? "Sahne") + " (Kopya)",
                Description = src.Description,
                IsBuiltIn = false,
                PresetId = src.PresetId,
                LightMode = src.LightMode,
                LightPattern = src.LightPattern,
                ThirdHex = src.ThirdHex,
                LyricStyle = src.LyricStyle,
                ConstellationTheme = src.ConstellationTheme,
                BackgroundMode = src.BackgroundMode,
                BackgroundIntensity = src.BackgroundIntensity,
                ColorMode = src.ColorMode,
                PrimaryHex = src.PrimaryHex,
                SecondaryHex = src.SecondaryHex,
                AccentHex = src.AccentHex,
                MusicSensitivity = src.MusicSensitivity,
                MotionIntensity = src.MotionIntensity,
                ReducedMotion = src.ReducedMotion,
                MultiDisplayMode = src.MultiDisplayMode,
                UseAlbumColors = src.UseAlbumColors,
                ShowStageMetadata = src.ShowStageMetadata
            };
            scenes.Add(copy);
            SaveCustomScenes();
            return copy;
        }

        public bool RenameCustomScene(string id, string newName, string newDesc)
        {
            var s = FindById(id);
            if (s == null || s.IsBuiltIn) return false;
            if (!string.IsNullOrWhiteSpace(newName)) s.Name = newName.Trim();
            if (newDesc != null) s.Description = newDesc.Trim();
            SaveCustomScenes();
            return true;
        }

        public string ExportSceneJson(string id)
        {
            var s = FindById(id);
            if (s == null) return null;
            return new JavaScriptSerializer().Serialize(s);
        }

        public AhenkScene ImportSceneJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var parsed = new JavaScriptSerializer().Deserialize<AhenkScene>(json);
                if (parsed == null) return null;
                parsed.IsBuiltIn = false;
                if (string.IsNullOrWhiteSpace(parsed.Id) || FindById(parsed.Id) != null)
                    parsed.Id = "custom-" + Guid.NewGuid().ToString("N").Substring(0, 8);
                if (string.IsNullOrWhiteSpace(parsed.Name))
                    parsed.Name = "İçe Aktarılan Sahne";
                scenes.Add(parsed);
                SaveCustomScenes();
                return parsed;
            }
            catch (Exception) { return null; }
        }

        void SeedBuiltInScenes()
        {
            scenes.Clear();
            scenes.Add(new AhenkScene {
                Id = "ember-orbit", Name = "Kızıl Yörünge", IsBuiltIn = true,
                Description = "Mercan ve kehribar ışık izleri, koyu zeminde altın yıldızlar.",
                LightMode = "Twin Comets", LightPattern = "Uniform", LyricStyle = "Constellation",
                ConstellationTheme = "GoldenNight", BackgroundMode = "Obsidian", BackgroundIntensity = 36,
                ColorMode = "Custom", PrimaryHex = "#FF5549", SecondaryHex = "#FFB85C", ThirdHex = "#DE357B",
                AccentHex = "#FFD8A2", MusicSensitivity = 92, MotionIntensity = 90, MultiDisplayMode = "Panorama", ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "silk-current", Name = "İpek Akıntısı", IsBuiltIn = true,
                Description = "Gece mavisi üzerinde turkuaz ve kayısı tonlarında ışık şeritleri.",
                LightMode = "Silk Current", LightPattern = "Uniform", LyricStyle = "Constellation",
                ConstellationTheme = "AlbumConstellation", BackgroundMode = "Aurora", BackgroundIntensity = 52,
                ColorMode = "Custom", PrimaryHex = "#36E6CB", SecondaryHex = "#646AFF", ThirdHex = "#FFA975",
                AccentHex = "#BCFFF4", MusicSensitivity = 85, MotionIntensity = 88, MultiDisplayMode = "Panorama", ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "prism-rain", Name = "Prizma Yağmuru", IsBuiltIn = true,
                Description = "Camgöbeği, leylak ve pembe ışık dalgalarıyla sinematik karaoke.",
                LightMode = "Prism Tide", LightPattern = "Uniform", LyricStyle = "Cinematic",
                ConstellationTheme = "AlbumConstellation", BackgroundMode = "Aurora", BackgroundIntensity = 72,
                ColorMode = "Custom", PrimaryHex = "#48EAD8", SecondaryHex = "#9486FF", ThirdHex = "#FF75C2",
                AccentHex = "#A8FFF0", MusicSensitivity = 78, MotionIntensity = 84, MultiDisplayMode = "Panorama", ShowStageMetadata = true });
            scenes.Add(new AhenkScene { Id = "golden-constellation", Name = "01 Golden Constellation", Description = "Siyah zemin, altın yıldız akışı ve sıcak kızıl ortam ışığı.", IsBuiltIn = true, PresetId = "ahenk-golden-constellation", LyricStyle = "Constellation", ConstellationTheme = "GoldenNight", BackgroundMode = "Obsidian", BackgroundIntensity = 42, ColorMode = "Manual", PrimaryHex = "#D83842", SecondaryHex = "#E7B873", AccentHex = "#F6CB76", MusicSensitivity = 72, MotionIntensity = 100, MultiDisplayMode = "Panorama", UseAlbumColors = false, ShowStageMetadata = true });
            scenes.Add(new AhenkScene { Id = "midnight-aurora", Name = "02 Midnight Aurora", Description = "Lacivert, mor ve turkuaz katmanlı canlı aurora atmosferi.", IsBuiltIn = true, PresetId = "neon-horizon", LyricStyle = "AhenkSignature", ConstellationTheme = "AlbumConstellation", BackgroundMode = "Aurora", BackgroundIntensity = 85, ColorMode = "AlbumAuto", PrimaryHex = "#34D8C2", SecondaryHex = "#635BFF", AccentHex = "#72F0D8", MusicSensitivity = 75, MotionIntensity = 100, MultiDisplayMode = "Panorama", UseAlbumColors = true, ShowStageMetadata = true });
            scenes.Add(new AhenkScene { Id = "obsidian", Name = "03 Obsidian", Description = "OLED derin siyah yüzeylerde minimal vurgulu söz akışı.", IsBuiltIn = true, PresetId = "obsidian-pulse", LyricStyle = "Minimal", ConstellationTheme = "MonochromeStars", BackgroundMode = "OledBlack", BackgroundIntensity = 20, ColorMode = "AlbumAuto", PrimaryHex = "#E7B873", SecondaryHex = "#242834", AccentHex = "#F5F5F7", MusicSensitivity = 55, MotionIntensity = 65, MultiDisplayMode = "Focus", UseAlbumColors = false, ShowStageMetadata = true });
            scenes.Add(new AhenkScene { Id = "sunset", Name = "04 Sunset", Description = "Amber, turuncu ve sıcak kızıl gün batımı tonları.", IsBuiltIn = true, PresetId = "sunset-ember", LyricStyle = "LiquidLyrics", ConstellationTheme = "GoldenNight", BackgroundMode = "AlbumAmbient", BackgroundIntensity = 78, ColorMode = "Manual", PrimaryHex = "#FF7A45", SecondaryHex = "#D93654", AccentHex = "#FFC172", MusicSensitivity = 70, MotionIntensity = 95, MultiDisplayMode = "Panorama", UseAlbumColors = false, ShowStageMetadata = true });
            scenes.Add(new AhenkScene { Id = "arctic", Name = "05 Arctic", Description = "Soğuk beyaz, petrol mavisi ve berrak buz yansımaları.", IsBuiltIn = true, PresetId = "arctic-drift", LyricStyle = "FloatingWords", ConstellationTheme = "AlbumConstellation", BackgroundMode = "Aurora", BackgroundIntensity = 72, ColorMode = "Manual", PrimaryHex = "#78E8FF", SecondaryHex = "#2A6B8F", AccentHex = "#D8F6FF", MusicSensitivity = 65, MotionIntensity = 90, MultiDisplayMode = "Panorama", UseAlbumColors = false, ShowStageMetadata = true });
            scenes.Add(new AhenkScene { Id = "vinyl-night", Name = "06 Vinyl Night", Description = "Albüm kapağı odaklı sıcak gece dinleme sahnesi.", IsBuiltIn = true, PresetId = "warm-vinyl", LyricStyle = "AlbumCanvas", ConstellationTheme = "GoldenNight", BackgroundMode = "AlbumAmbient", BackgroundIntensity = 68, ColorMode = "AlbumAuto", PrimaryHex = "#E7B873", SecondaryHex = "#8C4C38", AccentHex = "#F6D496", MusicSensitivity = 60, MotionIntensity = 80, MultiDisplayMode = "Studio", UseAlbumColors = true, ShowStageMetadata = true });
            scenes.Add(new AhenkScene { Id = "cinema", Name = "07 Cinema", Description = "Sinematik tipografi, kontrollü kontrast ve sakin kenar ışığı.", IsBuiltIn = true, PresetId = "cinema-amber", LyricStyle = "Cinematic", ConstellationTheme = "AlbumConstellation", BackgroundMode = "Obsidian", BackgroundIntensity = 52, ColorMode = "AlbumAuto", PrimaryHex = "#E7B873", SecondaryHex = "#5A4E6E", AccentHex = "#F4C97A", MusicSensitivity = 58, MotionIntensity = 85, MultiDisplayMode = "Focus", UseAlbumColors = true, ShowStageMetadata = false });
            scenes.Add(new AhenkScene { Id = "deep-space", Name = "08 Deep Space", Description = "Derin karanlıkta uzay yıldız alanı ve akıcı yörünge kelimeler.", IsBuiltIn = true, PresetId = "deep-space", LyricStyle = "Orbit", ConstellationTheme = "MonochromeStars", BackgroundMode = "OledBlack", BackgroundIntensity = 38, ColorMode = "Manual", PrimaryHex = "#8B9EFF", SecondaryHex = "#343E72", AccentHex = "#DCE2FF", MusicSensitivity = 68, MotionIntensity = 95, MultiDisplayMode = "Panorama", UseAlbumColors = false, ShowStageMetadata = true });
            scenes.Add(new AhenkScene { Id = "focus", Name = "09 Focus", Description = "Minimum hareket ve göz yormayan odaklı çalışma modu.", IsBuiltIn = true, PresetId = "minimal-focus", LyricStyle = "FocusLens", ConstellationTheme = "MonochromeStars", BackgroundMode = "StaticCustom", BackgroundIntensity = 30, ColorMode = "Manual", PrimaryHex = "#788296", SecondaryHex = "#242A36", AccentHex = "#E4E8F0", MusicSensitivity = 35, MotionIntensity = 40, ReducedMotion = true, MultiDisplayMode = "Focus", UseAlbumColors = false, ShowStageMetadata = false });
            scenes.Add(new AhenkScene { Id = "panorama", Name = "10 Panorama", Description = "Birden fazla fiziksel monitörü tek müzik sahnesine birleştirir.", IsBuiltIn = true, PresetId = "ahenk-signature", LyricStyle = "Constellation", ConstellationTheme = "AlbumConstellation", BackgroundMode = "Aurora", BackgroundIntensity = 80, ColorMode = "AlbumAuto", PrimaryHex = "#76E8CE", SecondaryHex = "#B085FF", AccentHex = "#F6CB76", MusicSensitivity = 76, MotionIntensity = 100, MultiDisplayMode = "Panorama", UseAlbumColors = true, ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "nebula-drift", Name = "Nebula Bulutu", IsBuiltIn = true,
                Description = "Derin uzay bulutsu katmanları ve yavaş renk geçişleri.",
                LightMode = "Nebula", LightPattern = "MovingGradient", LyricStyle = "Orbit",
                ConstellationTheme = "AlbumConstellation", BackgroundMode = "Aurora", BackgroundIntensity = 68,
                ColorMode = "AlbumAuto", PrimaryHex = "#7B78FF", SecondaryHex = "#34D8C2", ThirdHex = "#FF86B8",
                AccentHex = "#C4D4FF", MusicSensitivity = 78, MotionIntensity = 85, MultiDisplayMode = "Panorama", UseAlbumColors = true, ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "solar-eclipse", Name = "Güneş Tutulması", IsBuiltIn = true,
                Description = "Karanlık umbra çevresinde süzülen sıcak korona yayları.",
                LightMode = "Eclipse", LightPattern = "Uniform", LyricStyle = "Cinematic",
                ConstellationTheme = "GoldenNight", BackgroundMode = "Obsidian", BackgroundIntensity = 28,
                ColorMode = "Custom", PrimaryHex = "#FFB85C", SecondaryHex = "#D83842", ThirdHex = "#8C4C38",
                AccentHex = "#FFE0A8", MusicSensitivity = 82, MotionIntensity = 90, MultiDisplayMode = "Panorama", ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "photon-pulse", Name = "Foton Akışı", IsBuiltIn = true,
                Description = "Ritim vuruşlarıyla ekran kenarlarından kayan enerji paketleri.",
                LightMode = "Photon", LightPattern = "Uniform", LyricStyle = "FloatingWords",
                ConstellationTheme = "AlbumConstellation", BackgroundMode = "Obsidian", BackgroundIntensity = 42,
                ColorMode = "AlbumAuto", PrimaryHex = "#5EEAC6", SecondaryHex = "#5DA7FF", ThirdHex = "#F48FB1",
                AccentHex = "#A2F8E4", MusicSensitivity = 95, MotionIntensity = 100, MultiDisplayMode = "Panorama", UseAlbumColors = true, ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "horizon-dawn", Name = "Ufuk Hattı", IsBuiltIn = true,
                Description = "Üç ekrana yatay yayılan şafak atmosferi ve ipeksi kontrast.",
                LightMode = "Horizon", LightPattern = "LeftToRight", LyricStyle = "Constellation",
                ConstellationTheme = "GoldenNight", BackgroundMode = "AlbumAmbient", BackgroundIntensity = 60,
                ColorMode = "Custom", PrimaryHex = "#FF925E", SecondaryHex = "#5A7FFF", ThirdHex = "#3AD8BE",
                AccentHex = "#FFD49B", MusicSensitivity = 76, MotionIntensity = 85, MultiDisplayMode = "Panorama", ShowStageMetadata = true });

            // Phase 8 Curated Scenes (alongside golden-constellation)
            scenes.Add(new AhenkScene {
                Id = "midnight-silk", Name = "Midnight Silk", IsBuiltIn = true,
                Description = "Üst ve alt kenarda zıt akan polar ipek ışıklarıyla kadife söz akışı.",
                LightMode = "Polar Silk", LightPattern = "CenterOutward", LyricStyle = "VelvetFlow",
                ConstellationTheme = "AlbumConstellation", BackgroundMode = "Aurora", BackgroundIntensity = 62,
                ColorMode = "AlbumAuto", PrimaryHex = "#64E6CB", SecondaryHex = "#8B80F9", ThirdHex = "#F4B878",
                AccentHex = "#B8FFF0", MusicSensitivity = 82, MotionIntensity = 88, MultiDisplayMode = "Panorama", UseAlbumColors = true, ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "northern-lights", Name = "Northern Lights", IsBuiltIn = true,
                Description = "Kuzey ışıkları gradyanı üzerinde yumuşak süzülen şerit tipografi.",
                LightMode = "Aurora", LightPattern = "MirroredWaves", LyricStyle = "VelvetFlow",
                ConstellationTheme = "AlbumConstellation", BackgroundMode = "Aurora", BackgroundIntensity = 76,
                ColorMode = "Custom", PrimaryHex = "#48F0C4", SecondaryHex = "#6878FF", ThirdHex = "#B068FF",
                AccentHex = "#D2FFF4", MusicSensitivity = 78, MotionIntensity = 85, MultiDisplayMode = "Panorama", ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "velvet-cinema", Name = "Velvet Cinema", IsBuiltIn = true,
                Description = "Gece sineması estetiği, düşük parlama ve büyük editoryal tipografi.",
                LightMode = "Velvet Night", LightPattern = "Uniform", LyricStyle = "Cinematic",
                ConstellationTheme = "GoldenNight", BackgroundMode = "Obsidian", BackgroundIntensity = 38,
                ColorMode = "AlbumAuto", PrimaryHex = "#C084FC", SecondaryHex = "#F472B6", ThirdHex = "#E7B873",
                AccentHex = "#FDE68A", MusicSensitivity = 68, MotionIntensity = 72, MultiDisplayMode = "Focus", UseAlbumColors = true, ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "neon-rain", Name = "Neon Rain", IsBuiltIn = true,
                Description = "Sıvı metal parıltısı ve enerjik kinetik tipografi senkronizasyonu.",
                LightMode = "Liquid Metal", LightPattern = "CircularPerimeter", LyricStyle = "KineticTypography",
                ConstellationTheme = "AlbumConstellation", BackgroundMode = "Aurora", BackgroundIntensity = 74,
                ColorMode = "Custom", PrimaryHex = "#38BDF8", SecondaryHex = "#F472B6", ThirdHex = "#E2E8F0",
                AccentHex = "#FFFFFF", MusicSensitivity = 94, MotionIntensity = 96, MultiDisplayMode = "Panorama", ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "deep-ocean", Name = "Deep Ocean", IsBuiltIn = true,
                Description = "Bas dalgalarıyla genişleyen okyanus akıntıları ve akışkan sözler.",
                LightMode = "Gravity Waves", LightPattern = "OutsideInward", LyricStyle = "LiquidLyrics",
                ConstellationTheme = "AlbumConstellation", BackgroundMode = "AlbumAmbient", BackgroundIntensity = 64,
                ColorMode = "Custom", PrimaryHex = "#2DD4BF", SecondaryHex = "#3B82F6", ThirdHex = "#6366F1",
                AccentHex = "#99F6E4", MusicSensitivity = 86, MotionIntensity = 82, MultiDisplayMode = "Panorama", ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "solar-bloom", Name = "Solar Bloom", IsBuiltIn = true,
                Description = "Vuruş tepe noktalarında patlayan güneş ışını ve yüzen söz kümeleri.",
                LightMode = "Supernova", LightPattern = "AlternatingBeat", LyricStyle = "FloatingWords",
                ConstellationTheme = "GoldenNight", BackgroundMode = "AlbumAmbient", BackgroundIntensity = 72,
                ColorMode = "Custom", PrimaryHex = "#FBBF24", SecondaryHex = "#F43F5E", ThirdHex = "#FB923C",
                AccentHex = "#FEF08A", MusicSensitivity = 96, MotionIntensity = 94, MultiDisplayMode = "Panorama", ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "quiet-room", Name = "Quiet Room", IsBuiltIn = true,
                Description = "Düşük hareket, göz yormayan düşük kontrastlı gece dinleme modu.",
                LightMode = "Velvet Night", LightPattern = "Uniform", LyricStyle = "Minimal",
                ConstellationTheme = "MonochromeStars", BackgroundMode = "OledBlack", BackgroundIntensity = 22,
                ColorMode = "Custom", PrimaryHex = "#94A3B8", SecondaryHex = "#475569", AccentHex = "#E2E8F0",
                MusicSensitivity = 45, MotionIntensity = 35, ReducedMotion = true, MultiDisplayMode = "Focus", ShowStageMetadata = false });
            scenes.Add(new AhenkScene {
                Id = "prism-gallery", Name = "Prism Gallery", IsBuiltIn = true,
                Description = "Kromatik ayrışmalı merkez odak ve prizma gelgit kenar ışıkları.",
                LightMode = "Prism Tide", LightPattern = "CircularPerimeter", LyricStyle = "PrismFocus",
                ConstellationTheme = "AlbumConstellation", BackgroundMode = "Obsidian", BackgroundIntensity = 50,
                ColorMode = "AlbumAuto", PrimaryHex = "#68E8E0", SecondaryHex = "#FF82B2", ThirdHex = "#A78BFA",
                AccentHex = "#FFFFFF", MusicSensitivity = 80, MotionIntensity = 86, MultiDisplayMode = "Hybrid", UseAlbumColors = true, ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "panorama-symphony", Name = "Panorama Symphony", IsBuiltIn = true,
                Description = "Üç ekrana yayılan çerçeve-güvenli yatay hikaye sahnesi.",
                LightMode = "Silk Current", LightPattern = "LeftToRight", LyricStyle = "HorizonStories",
                ConstellationTheme = "GoldenNight", BackgroundMode = "Aurora", BackgroundIntensity = 68,
                ColorMode = "AlbumAuto", PrimaryHex = "#F0C680", SecondaryHex = "#6AE0C6", ThirdHex = "#7C8CF8",
                AccentHex = "#FFF3D6", MusicSensitivity = 84, MotionIntensity = 88, MultiDisplayMode = "Panorama", UseAlbumColors = true, ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "mono-studio", Name = "Mono Studio", IsBuiltIn = true,
                Description = "Sıfır dikkat dağıtıcı monokrom stüdyo çerçevesi ve net odak.",
                LightMode = "Static", LightPattern = "Uniform", LyricStyle = "FocusLens",
                ConstellationTheme = "MonochromeStars", BackgroundMode = "OledBlack", BackgroundIntensity = 18,
                ColorMode = "Custom", PrimaryHex = "#E2E8F0", SecondaryHex = "#64748B", AccentHex = "#FFFFFF",
                MusicSensitivity = 50, MotionIntensity = 55, MultiDisplayMode = "Studio", ShowStageMetadata = true });
            scenes.Add(new AhenkScene {
                Id = "after-hours", Name = "After Hours", IsBuiltIn = true,
                Description = "Büyük albüm tuvali ve koyu nebula parıltısı ile geç saat atmosferi.",
                LightMode = "Nebula", LightPattern = "CenterOutward", LyricStyle = "AlbumCanvas",
                ConstellationTheme = "AlbumConstellation", BackgroundMode = "AlbumAmbient", BackgroundIntensity = 60,
                ColorMode = "AlbumAuto", PrimaryHex = "#818CF8", SecondaryHex = "#2DD4BF", ThirdHex = "#F472B6",
                AccentHex = "#E0E7FF", MusicSensitivity = 76, MotionIntensity = 78, MultiDisplayMode = "Hybrid", UseAlbumColors = true, ShowStageMetadata = true });
        }

        void LoadCustomScenes()
        {
            try
            {
                if (!File.Exists(persistencePath)) return;
                var list = new JavaScriptSerializer().Deserialize<List<AhenkScene>>(File.ReadAllText(persistencePath));
                if (list == null) return;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null && !list[i].IsBuiltIn && FindById(list[i].Id) == null)
                        scenes.Add(list[i]);
                }
            }
            catch (Exception) { }
        }

        void SaveCustomScenes()
        {
            try
            {
                var customs = new List<AhenkScene>();
                for (int i = 0; i < scenes.Count; i++)
                    if (!scenes[i].IsBuiltIn) customs.Add(scenes[i]);
                Directory.CreateDirectory(Path.GetDirectoryName(persistencePath));
                string tmp = persistencePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(customs));
                if (File.Exists(persistencePath)) File.Replace(tmp, persistencePath, null);
                else File.Move(tmp, persistencePath);
            }
            catch (Exception) { }
        }
    }
}
