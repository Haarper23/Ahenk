using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Media;
using Ahenk.Domain;

namespace Ahenk.Services.Lighting
{
    public sealed class LightingPreset
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool IsBuiltIn { get; set; }
        public bool IsFavorite { get; set; }
        public int SchemaVersion { get; set; }

        public string Mode { get; set; }
        public string ColorMode { get; set; }
        public int ColorCount { get; set; }
        public string CustomColor { get; set; }
        public string SecondColor { get; set; }
        public string Color3 { get; set; }
        public string Color4 { get; set; }
        public string Color5 { get; set; }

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
        public double GradientDirection { get; set; }
        public double GradientSmoothness { get; set; }
        public double ColorTemperature { get; set; }
        public int LockedColorMask { get; set; }
        public bool MonochromeComplementary { get; set; }

        public double Brightness { get; set; }
        public double CoreIntensity { get; set; }
        public double InnerGlow { get; set; }
        public double OuterGlow { get; set; }
        public double Diffusion { get; set; }
        public double Thickness { get; set; }
        public double Width { get; set; }
        public double GlowIntensity { get; set; }
        public double Softness { get; set; }
        public double Saturation { get; set; }
        public double CornerRadius { get; set; }
        public double AmbientBleed { get; set; }

        public double AnimationSpeed { get; set; }
        public int FlowDirection { get; set; }
        public double MotionIntensity { get; set; }
        public double WaveWidth { get; set; }
        public int TransitionDurationMs { get; set; }
        public string BassOrigin { get; set; }
        public double BassSpreadSpeed { get; set; }
        public string SpectrumLayout { get; set; }
        public double BreathingCycleSec { get; set; }
        public bool AmbientAudioReactive { get; set; }
        public bool BeatPredictionEnabled { get; set; }
        public bool ReducedMotion { get; set; }
        public double Sensitivity { get; set; }
        public double BassSensitivity { get; set; }
        public double MidSensitivity { get; set; }
        public double TrebleSensitivity { get; set; }
        public double BeatStrength { get; set; }
        public double AttackMs { get; set; }
        public double ReleaseMs { get; set; }

        public LightingPreset()
        {
            SchemaVersion = 2;
            Mode = "Music Sync";
            ColorMode = "AlbumAuto";
            ColorCount = 3;
            CustomColor = "#64E6CB";
            SecondColor = "#B085FF";
            Color3 = "#FF8FB1";
            Color4 = "#7CC7FF";
            Color5 = "#FFD39B";
            Color1Brightness = Color2Brightness = Color3Brightness = Color4Brightness = Color5Brightness = 100;
            Color1Weight = Color2Weight = Color3Weight = Color4Weight = Color5Weight = 100;
            Color1Position = 0;
            Color2Position = 25;
            Color3Position = 50;
            Color4Position = 75;
            Color5Position = 100;
            CustomStopPositions = false;
            GradientDirection = 0;
            GradientSmoothness = 70;
            ColorTemperature = 0;
            LockedColorMask = 0;
            MonochromeComplementary = false;
            Brightness = 80;
            CoreIntensity = 100;
            InnerGlow = 100;
            OuterGlow = 100;
            Diffusion = 100;
            Thickness = 2;
            Width = 36;
            GlowIntensity = 75;
            Softness = 65;
            Saturation = 100;
            CornerRadius = 16;
            AmbientBleed = 22;
            AnimationSpeed = 100;
            FlowDirection = 1;
            MotionIntensity = 100;
            WaveWidth = 100;
            TransitionDurationMs = 1100;
            Sensitivity = 65;
            BassSensitivity = 100;
            MidSensitivity = 100;
            TrebleSensitivity = 100;
            BeatStrength = 75;
            AttackMs = 35;
            ReleaseMs = 240;
            BassOrigin = "BottomCenter";
            BassSpreadSpeed = 100;
            SpectrumLayout = "Balanced";
            BreathingCycleSec = 6.0;
            AmbientAudioReactive = true;
            BeatPredictionEnabled = true;
        }
    }

    internal sealed class PresetStore
    {
        const int MaxJsonBytes = 128 * 1024;
        const int MaxUndo = 16;

        readonly string presetsPath;
        readonly List<LightingPreset> builtInPresets;
        readonly List<LightingPreset> userPresets = new List<LightingPreset>();
        readonly Stack<string> undoStack = new Stack<string>();
        readonly HashSet<string> favoriteIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        sealed class UserPresetsFile
        {
            public int SchemaVersion { get; set; }
            public List<LightingPreset> Presets { get; set; }
            public List<string> Favorites { get; set; }
        }

        public PresetStore()
            : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ahenk"))
        {
        }

        public PresetStore(string customFolder)
        {
            presetsPath = Path.Combine(customFolder, "presets.json");
            builtInPresets = CreateBuiltInPresets();
            LoadUserPresets();
        }

        public List<LightingPreset> GetAll()
        {
            var all = new List<LightingPreset>(builtInPresets.Count + userPresets.Count);
            for (int i = 0; i < builtInPresets.Count; i++)
            {
                var p = ClonePreset(builtInPresets[i]);
                p.IsFavorite = favoriteIds.Contains(p.Id);
                all.Add(p);
            }
            for (int i = 0; i < userPresets.Count; i++)
            {
                var p = ClonePreset(userPresets[i]);
                p.IsFavorite = favoriteIds.Contains(p.Id);
                all.Add(p);
            }
            return all;
        }

        public LightingPreset FindById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            for (int i = 0; i < builtInPresets.Count; i++)
                if (string.Equals(builtInPresets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    var p = ClonePreset(builtInPresets[i]);
                    p.IsFavorite = favoriteIds.Contains(p.Id);
                    return p;
                }
            for (int i = 0; i < userPresets.Count; i++)
                if (string.Equals(userPresets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    var p = ClonePreset(userPresets[i]);
                    p.IsFavorite = favoriteIds.Contains(p.Id);
                    return p;
                }
            return null;
        }

        public LightingPreset CreateFromSettings(string name, LightSettings s)
        {
            string cleanName = string.IsNullOrWhiteSpace(name) ? "Özel Tema" : name.Trim();
            var p = SnapshotFromSettings(cleanName, "usr_" + Guid.NewGuid().ToString("N").Substring(0, 10), false, s);
            userPresets.Add(p);
            SaveUserPresets();
            return ClonePreset(p);
        }

        public LightingPreset Duplicate(string sourceId, string newName)
        {
            var src = FindById(sourceId);
            if (src == null) return null;
            var copy = ClonePreset(src);
            copy.Id = "usr_" + Guid.NewGuid().ToString("N").Substring(0, 10);
            copy.IsBuiltIn = false;
            copy.IsFavorite = false;
            copy.Name = string.IsNullOrWhiteSpace(newName) ? (src.Name + " (Kopya)") : newName.Trim();
            userPresets.Add(copy);
            SaveUserPresets();
            return ClonePreset(copy);
        }

        public bool Rename(string id, string newName)
        {
            if (string.IsNullOrWhiteSpace(newName)) return false;
            for (int i = 0; i < userPresets.Count; i++)
            {
                if (string.Equals(userPresets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    userPresets[i].Name = newName.Trim();
                    SaveUserPresets();
                    return true;
                }
            }
            return false; // Built-in presets cannot be renamed
        }

        public bool UpdateFromSettings(string id, LightSettings s)
        {
            for (int i = 0; i < userPresets.Count; i++)
            {
                if (string.Equals(userPresets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    userPresets[i] = SnapshotFromSettings(userPresets[i].Name, userPresets[i].Id, false, s);
                    SaveUserPresets();
                    return true;
                }
            }
            return false;
        }

        public bool Delete(string id)
        {
            for (int i = 0; i < userPresets.Count; i++)
            {
                if (string.Equals(userPresets[i].Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    userPresets.RemoveAt(i);
                    favoriteIds.Remove(id);
                    SaveUserPresets();
                    return true;
                }
            }
            return false; // Built-in presets cannot be deleted
        }

        public bool ToggleFavorite(string id)
        {
            if (FindById(id) == null) return false;
            bool nowFav;
            if (favoriteIds.Contains(id)) { favoriteIds.Remove(id); nowFav = false; }
            else { favoriteIds.Add(id); nowFav = true; }
            SaveUserPresets();
            return nowFav;
        }

        public void PushUndo(LightSettings current)
        {
            if (current == null) return;
            string snap = new JavaScriptSerializer().Serialize(current);
            if (undoStack.Count >= MaxUndo)
            {
                var arr = undoStack.ToArray();
                undoStack.Clear();
                for (int i = Math.Min(arr.Length - 1, MaxUndo - 2); i >= 0; i--)
                    undoStack.Push(arr[i]);
            }
            undoStack.Push(snap);
        }

        public bool TryUndo(LightSettings target)
        {
            if (target == null || undoStack.Count == 0) return false;
            string snap = undoStack.Pop();
            var restored = LightSettings.DeserializeAndMigrate(snap);
            CopyLightingValues(restored, target);
            return true;
        }

        public void ResetBuiltInDefaults(LightSettings target)
        {
            if (target == null) return;
            PushUndo(target);
            ApplyTo(builtInPresets[0], target);
        }

        public static void ApplyTo(LightingPreset p, LightSettings target)
        {
            if (p == null || target == null) return;
            target.ActivePresetId = p.Id;
            target.Mode = LightSettings.NormalizeMode(p.Mode);
            target.ColorMode = LightSettings.NormalizeColorMode(p.ColorMode, p.ColorMode != "Custom");
            target.Album = target.ColorMode == "AlbumAuto" || target.ColorMode == "Adaptive";
            target.ColorCount = Math.Max(1, Math.Min(5, p.ColorCount));
            target.TwoColors = target.ColorCount >= 2;
            target.CustomColor = p.CustomColor;
            target.SecondColor = p.SecondColor;
            target.Color3 = p.Color3;
            target.Color4 = p.Color4;
            target.Color5 = p.Color5;
            target.Color1Brightness = p.Color1Brightness;
            target.Color2Brightness = p.Color2Brightness;
            target.Color3Brightness = p.Color3Brightness;
            target.Color4Brightness = p.Color4Brightness;
            target.Color5Brightness = p.Color5Brightness;
            target.Color1Weight = p.Color1Weight;
            target.Color2Weight = p.Color2Weight;
            target.Color3Weight = p.Color3Weight;
            target.Color4Weight = p.Color4Weight;
            target.Color5Weight = p.Color5Weight;
            target.Color1Position = p.Color1Position;
            target.Color2Position = p.Color2Position;
            target.Color3Position = p.Color3Position;
            target.Color4Position = p.Color4Position;
            target.Color5Position = p.Color5Position;
            target.CustomStopPositions = p.CustomStopPositions;
            target.GradientDirection = p.GradientDirection;
            target.GradientSmoothness = p.GradientSmoothness;
            target.ColorTemperature = p.ColorTemperature;
            target.LockedColorMask = p.LockedColorMask;
            target.MonochromeComplementary = p.MonochromeComplementary;
            target.Brightness = p.Brightness;
            target.CoreIntensity = p.CoreIntensity;
            target.InnerGlow = p.InnerGlow;
            target.OuterGlow = p.OuterGlow;
            target.Diffusion = p.Diffusion;
            target.Thickness = p.Thickness;
            target.Width = p.Width;
            target.GlowIntensity = p.GlowIntensity;
            target.Softness = p.Softness;
            target.Saturation = p.Saturation;
            target.CornerRadius = p.CornerRadius;
            target.AmbientBleed = p.AmbientBleed;
            target.AnimationSpeed = p.AnimationSpeed;
            target.FlowDirection = p.FlowDirection < 0 ? -1 : 1;
            target.MotionIntensity = p.MotionIntensity;
            target.WaveWidth = p.WaveWidth;
            target.TransitionDurationMs = p.TransitionDurationMs;
            target.Sensitivity = p.Sensitivity;
            target.BassSensitivity = p.BassSensitivity;
            target.MidSensitivity = p.MidSensitivity;
            target.TrebleSensitivity = p.TrebleSensitivity;
            target.BeatStrength = p.BeatStrength;
            target.AttackMs = p.AttackMs;
            target.ReleaseMs = p.ReleaseMs;
            target.BassOrigin = LightSettings.NormalizeBassOrigin(p.BassOrigin);
            target.BassSpreadSpeed = p.BassSpreadSpeed;
            target.SpectrumLayout = LightSettings.NormalizeSpectrumLayout(p.SpectrumLayout);
            target.BreathingCycleSec = p.BreathingCycleSec;
            target.AmbientAudioReactive = p.AmbientAudioReactive;
            target.BeatPredictionEnabled = p.BeatPredictionEnabled;
            target.ReducedMotion = p.ReducedMotion;
            target.SanitizeBounds();
        }

        public static string ExportJson(LightingPreset p)
        {
            var copy = ClonePreset(p);
            copy.IsBuiltIn = false;
            copy.SchemaVersion = 2;
            return new JavaScriptSerializer().Serialize(copy);
        }

        public bool TryImportJson(string json, out LightingPreset imported, out string error)
        {
            imported = null;
            error = "";
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Tema verisi boş.";
                return false;
            }
            if (Encoding.UTF8.GetByteCount(json) > MaxJsonBytes)
            {
                error = "Tema dosyası boyut sınırını (128 KB) aşıyor.";
                return false;
            }

            try
            {
                var p = new JavaScriptSerializer().Deserialize<LightingPreset>(json);
                if (p == null)
                {
                    error = "Geçersiz tema JSON formatı.";
                    return false;
                }
                if (p.SchemaVersion != 1 && p.SchemaVersion != 2)
                {
                    error = "Desteklenmeyen tema sürümü.";
                    return false;
                }
                MigratePresetDefaults(p);
                if (string.IsNullOrWhiteSpace(p.Name))
                {
                    error = "Tema adı eksik.";
                    return false;
                }
                bool validMode = false;
                for (int i = 0; i < LightingEngine.AllModes.Length; i++)
                {
                    if (string.Equals(LightingEngine.AllModes[i], p.Mode, StringComparison.Ordinal))
                    {
                        validMode = true;
                        break;
                    }
                }
                if (!validMode)
                {
                    error = "Geçersiz ışık modu.";
                    return false;
                }

                if (!ValidateNumericBounds(p, out error))
                    return false;

                Color c;
                if (!ColorScience.TryParseHex(p.CustomColor, out c)
                    || !ColorScience.TryParseHex(p.SecondColor, out c)
                    || !ColorScience.TryParseHex(p.Color3, out c)
                    || !ColorScience.TryParseHex(p.Color4, out c)
                    || !ColorScience.TryParseHex(p.Color5, out c))
                {
                    error = "Geçersiz HEX renk biçimi.";
                    return false;
                }

                p.Id = "usr_" + Guid.NewGuid().ToString("N").Substring(0, 10);
                p.IsBuiltIn = false;
                p.ColorMode = LightSettings.NormalizeColorMode(p.ColorMode, false);
                p.BassOrigin = LightSettings.NormalizeBassOrigin(p.BassOrigin);
                p.SpectrumLayout = LightSettings.NormalizeSpectrumLayout(p.SpectrumLayout);
                p.FlowDirection = p.FlowDirection < 0 ? -1 : 1;

                userPresets.Add(p);
                SaveUserPresets();
                imported = ClonePreset(p);
                return true;
            }
            catch (ArgumentException) { error = "Bozuk JSON verisi."; return false; }
            catch (InvalidOperationException) { error = "Bozuk JSON verisi."; return false; }
        }

        static void MigratePresetDefaults(LightingPreset p)
        {
            if (p == null) return;
            var d = new LightingPreset();
            if (p.SchemaVersion <= 1)
            {
                if (p.CoreIntensity <= 0) p.CoreIntensity = d.CoreIntensity;
                if (p.InnerGlow <= 0) p.InnerGlow = d.InnerGlow;
                if (p.OuterGlow <= 0) p.OuterGlow = d.OuterGlow;
                if (p.Diffusion <= 0) p.Diffusion = d.Diffusion;
                if (p.BassSpreadSpeed <= 0) p.BassSpreadSpeed = d.BassSpreadSpeed;
                if (p.TransitionDurationMs <= 0) p.TransitionDurationMs = d.TransitionDurationMs;
                if (p.GradientSmoothness <= 0) p.GradientSmoothness = d.GradientSmoothness;
            }
            p.SchemaVersion = 2;
        }

        static bool ValidateNumericBounds(LightingPreset p, out string error)
        {
            error = "";
            if (!InRange(p.Brightness, 0, 100) || !InRange(p.Thickness, 0.5, 12) || !InRange(p.Width, 0, 100)
                || !InRange(p.CoreIntensity, 0, 150) || !InRange(p.InnerGlow, 0, 150)
                || !InRange(p.OuterGlow, 0, 150) || !InRange(p.Diffusion, 0, 150)
                || !InRange(p.GlowIntensity, 0, 150) || !InRange(p.Softness, 5, 100) || !InRange(p.Saturation, 0, 180)
                || !InRange(p.CornerRadius, 0, 48) || !InRange(p.AmbientBleed, 0, 100)
                || !InRange(p.ColorTemperature, -100, 100)
                || !InRange(p.GradientDirection, 0, 360) || !InRange(p.GradientSmoothness, 0, 100)
                || !InRange(p.Color1Brightness, 15, 150) || !InRange(p.Color2Brightness, 15, 150)
                || !InRange(p.Color3Brightness, 15, 150) || !InRange(p.Color4Brightness, 15, 150)
                || !InRange(p.Color5Brightness, 15, 150)
                || !InRange(p.Color1Weight, 0, 100) || !InRange(p.Color2Weight, 0, 100)
                || !InRange(p.Color3Weight, 0, 100) || !InRange(p.Color4Weight, 0, 100)
                || !InRange(p.Color5Weight, 0, 100)
                || !InRange(p.Color1Position, 0, 100) || !InRange(p.Color2Position, 0, 100)
                || !InRange(p.Color3Position, 0, 100) || !InRange(p.Color4Position, 0, 100)
                || !InRange(p.Color5Position, 0, 100)
                || !InRange(p.AnimationSpeed, 10, 250) || !InRange(p.MotionIntensity, 0, 150)
                || !InRange(p.WaveWidth, 20, 200) || !InRange(p.BassSpreadSpeed, 30, 220)
                || p.TransitionDurationMs < 200 || p.TransitionDurationMs > 3000
                || !InRange(p.Sensitivity, 0, 100)
                || !InRange(p.BassSensitivity, 0, 200) || !InRange(p.MidSensitivity, 0, 200) || !InRange(p.TrebleSensitivity, 0, 200)
                || !InRange(p.BeatStrength, 0, 150) || !InRange(p.AttackMs, 10, 150) || !InRange(p.ReleaseMs, 80, 600)
                || !InRange(p.BreathingCycleSec, 2.5, 12.0) || p.ColorCount < 1 || p.ColorCount > 5)
            {
                error = "Tema sayısal değerleri izin verilen sınırların dışında veya NaN/Infinity içeriyor.";
                return false;
            }
            return true;
        }

        static bool InRange(double v, double min, double max)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v) && v >= min && v <= max;
        }

        static void CopyLightingValues(LightSettings src, LightSettings dst)
        {
            dst.ActivePresetId = src.ActivePresetId;
            dst.Mode = src.Mode;
            dst.ColorMode = src.ColorMode;
            dst.Album = src.Album;
            dst.ColorCount = src.ColorCount;
            dst.TwoColors = src.TwoColors;
            dst.CustomColor = src.CustomColor;
            dst.SecondColor = src.SecondColor;
            dst.Color3 = src.Color3;
            dst.Color4 = src.Color4;
            dst.Color5 = src.Color5;
            dst.Color1Brightness = src.Color1Brightness;
            dst.Color2Brightness = src.Color2Brightness;
            dst.Color3Brightness = src.Color3Brightness;
            dst.Color4Brightness = src.Color4Brightness;
            dst.Color5Brightness = src.Color5Brightness;
            dst.Color1Weight = src.Color1Weight;
            dst.Color2Weight = src.Color2Weight;
            dst.Color3Weight = src.Color3Weight;
            dst.Color4Weight = src.Color4Weight;
            dst.Color5Weight = src.Color5Weight;
            dst.Color1Position = src.Color1Position;
            dst.Color2Position = src.Color2Position;
            dst.Color3Position = src.Color3Position;
            dst.Color4Position = src.Color4Position;
            dst.Color5Position = src.Color5Position;
            dst.CustomStopPositions = src.CustomStopPositions;
            dst.GradientDirection = src.GradientDirection;
            dst.GradientSmoothness = src.GradientSmoothness;
            dst.LockedColorMask = src.LockedColorMask;
            dst.MonochromeComplementary = src.MonochromeComplementary;
            dst.Brightness = src.Brightness;
            dst.CoreIntensity = src.CoreIntensity;
            dst.InnerGlow = src.InnerGlow;
            dst.OuterGlow = src.OuterGlow;
            dst.Diffusion = src.Diffusion;
            dst.Thickness = src.Thickness;
            dst.Width = src.Width;
            dst.GlowIntensity = src.GlowIntensity;
            dst.Softness = src.Softness;
            dst.Saturation = src.Saturation;
            dst.CornerRadius = src.CornerRadius;
            dst.AmbientBleed = src.AmbientBleed;
            dst.ColorTemperature = src.ColorTemperature;
            dst.AnimationSpeed = src.AnimationSpeed;
            dst.FlowDirection = src.FlowDirection;
            dst.MotionIntensity = src.MotionIntensity;
            dst.WaveWidth = src.WaveWidth;
            dst.TransitionDurationMs = src.TransitionDurationMs;
            dst.Sensitivity = src.Sensitivity;
            dst.BassSensitivity = src.BassSensitivity;
            dst.MidSensitivity = src.MidSensitivity;
            dst.TrebleSensitivity = src.TrebleSensitivity;
            dst.BeatStrength = src.BeatStrength;
            dst.BeatPredictionEnabled = src.BeatPredictionEnabled;
            dst.AttackMs = src.AttackMs;
            dst.ReleaseMs = src.ReleaseMs;
            dst.BassOrigin = src.BassOrigin;
            dst.BassSpreadSpeed = src.BassSpreadSpeed;
            dst.SpectrumLayout = src.SpectrumLayout;
            dst.BreathingCycleSec = src.BreathingCycleSec;
            dst.AmbientAudioReactive = src.AmbientAudioReactive;
            dst.ReducedMotion = src.ReducedMotion;
            dst.SanitizeBounds();
        }

        static LightingPreset SnapshotFromSettings(string name, string id, bool builtIn, LightSettings s)
        {
            return new LightingPreset
            {
                Id = id,
                Name = name,
                IsBuiltIn = builtIn,
                SchemaVersion = 2,
                Mode = s.Mode,
                ColorMode = s.ColorMode,
                ColorCount = s.ColorCount,
                CustomColor = s.CustomColor,
                SecondColor = s.SecondColor,
                Color3 = s.Color3,
                Color4 = s.Color4,
                Color5 = s.Color5,
                Color1Brightness = s.Color1Brightness,
                Color2Brightness = s.Color2Brightness,
                Color3Brightness = s.Color3Brightness,
                Color4Brightness = s.Color4Brightness,
                Color5Brightness = s.Color5Brightness,
                Color1Weight = s.Color1Weight,
                Color2Weight = s.Color2Weight,
                Color3Weight = s.Color3Weight,
                Color4Weight = s.Color4Weight,
                Color5Weight = s.Color5Weight,
                Color1Position = s.Color1Position,
                Color2Position = s.Color2Position,
                Color3Position = s.Color3Position,
                Color4Position = s.Color4Position,
                Color5Position = s.Color5Position,
                CustomStopPositions = s.CustomStopPositions,
                GradientDirection = s.GradientDirection,
                GradientSmoothness = s.GradientSmoothness,
                ColorTemperature = s.ColorTemperature,
                LockedColorMask = s.LockedColorMask,
                MonochromeComplementary = s.MonochromeComplementary,
                Brightness = s.Brightness,
                CoreIntensity = s.CoreIntensity,
                InnerGlow = s.InnerGlow,
                OuterGlow = s.OuterGlow,
                Diffusion = s.Diffusion,
                Thickness = s.Thickness,
                Width = s.Width,
                GlowIntensity = s.GlowIntensity,
                Softness = s.Softness,
                Saturation = s.Saturation,
                CornerRadius = s.CornerRadius,
                AmbientBleed = s.AmbientBleed,
                AnimationSpeed = s.AnimationSpeed,
                FlowDirection = s.FlowDirection,
                MotionIntensity = s.MotionIntensity,
                WaveWidth = s.WaveWidth,
                TransitionDurationMs = s.TransitionDurationMs,
                Sensitivity = s.Sensitivity,
                BassSensitivity = s.BassSensitivity,
                MidSensitivity = s.MidSensitivity,
                TrebleSensitivity = s.TrebleSensitivity,
                BeatStrength = s.BeatStrength,
                BeatPredictionEnabled = s.BeatPredictionEnabled,
                AttackMs = s.AttackMs,
                ReleaseMs = s.ReleaseMs,
                BassOrigin = s.BassOrigin,
                BassSpreadSpeed = s.BassSpreadSpeed,
                SpectrumLayout = s.SpectrumLayout,
                BreathingCycleSec = s.BreathingCycleSec,
                AmbientAudioReactive = s.AmbientAudioReactive,
                ReducedMotion = s.ReducedMotion
            };
        }

        static LightingPreset ClonePreset(LightingPreset p)
        {
            var json = new JavaScriptSerializer().Serialize(p);
            return new JavaScriptSerializer().Deserialize<LightingPreset>(json);
        }

        void LoadUserPresets()
        {
            userPresets.Clear();
            favoriteIds.Clear();
            try
            {
                if (!File.Exists(presetsPath)) return;
                string raw = File.ReadAllText(presetsPath, Encoding.UTF8);
                var data = new JavaScriptSerializer().Deserialize<UserPresetsFile>(raw);
                if (data == null) return;
                if (data.Favorites != null)
                {
                    for (int i = 0; i < data.Favorites.Count; i++)
                        if (!string.IsNullOrWhiteSpace(data.Favorites[i]))
                            favoriteIds.Add(data.Favorites[i]);
                }
                if (data.Presets != null)
                {
                    for (int i = 0; i < data.Presets.Count; i++)
                    {
                        var p = data.Presets[i];
                        if (p == null || string.IsNullOrWhiteSpace(p.Name)) continue;
                        p.IsBuiltIn = false;
                        MigratePresetDefaults(p);
                        string err;
                        if (ValidateNumericBounds(p, out err))
                            userPresets.Add(p);
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
        }

        public bool SaveUserPresets()
        {
            try
            {
                string dir = Path.GetDirectoryName(presetsPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var file = new UserPresetsFile
                {
                    SchemaVersion = 2,
                    Presets = userPresets,
                    Favorites = new List<string>(favoriteIds)
                };
                string json = new JavaScriptSerializer().Serialize(file);
                string temp = presetsPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(temp, json, Encoding.UTF8);
                try
                {
                    if (File.Exists(presetsPath))
                        File.Replace(temp, presetsPath, null);
                    else
                        File.Move(temp, presetsPath);
                    return true;
                }
                finally
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        static List<LightingPreset> CreateBuiltInPresets()
        {
            return new List<LightingPreset>
            {
                new LightingPreset { Id = "ahenk-signature", Name = "AHENK Signature", IsBuiltIn = true, Mode = "Music Sync", ColorMode = "AlbumAuto", ColorCount = 3, CustomColor = "#64E6CB", SecondColor = "#B085FF", Color3 = "#FF8FB1", Brightness = 80, Thickness = 2.0, Width = 36, GlowIntensity = 78, Softness = 68, AmbientBleed = 22 },
                new LightingPreset { Id = "midnight-violet", Name = "Midnight Violet", IsBuiltIn = true, Mode = "Aurora", ColorMode = "Custom", ColorCount = 3, CustomColor = "#7B4CFF", SecondColor = "#3B287C", Color3 = "#F48CC8", Brightness = 74, Thickness = 2.0, Width = 44, GlowIntensity = 82, Softness = 78, AmbientBleed = 26, AnimationSpeed = 85 },
                new LightingPreset { Id = "arctic-blue", Name = "Arctic Blue", IsBuiltIn = true, Mode = "Aurora", ColorMode = "Custom", ColorCount = 3, CustomColor = "#72E2FF", SecondColor = "#2E86DE", Color3 = "#DDF6FF", Brightness = 72, Thickness = 1.8, Width = 40, GlowIntensity = 76, Softness = 75, AmbientBleed = 20, AnimationSpeed = 75 },
                new LightingPreset { Id = "sunset", Name = "Sunset", IsBuiltIn = true, Mode = "Liquid Flow", ColorMode = "Custom", ColorCount = 3, CustomColor = "#FF8A47", SecondColor = "#FFC05C", Color3 = "#E95377", Brightness = 78, Thickness = 2.2, Width = 42, GlowIntensity = 80, Softness = 72, AmbientBleed = 24, AnimationSpeed = 80 },
                new LightingPreset { Id = "northern-lights", Name = "Northern Lights", IsBuiltIn = true, Mode = "Aurora", ColorMode = "Custom", ColorCount = 3, CustomColor = "#3CF29D", SecondColor = "#25B8C8", Color3 = "#8C6CFF", Brightness = 76, Thickness = 1.8, Width = 48, GlowIntensity = 85, Softness = 82, AmbientBleed = 28, AnimationSpeed = 90 },
                new LightingPreset { Id = "deep-ocean", Name = "Deep Ocean", IsBuiltIn = true, Mode = "Liquid Flow", ColorMode = "Custom", ColorCount = 3, CustomColor = "#1B4FFF", SecondColor = "#112468", Color3 = "#3CD6E8", Brightness = 70, Thickness = 2.0, Width = 45, GlowIntensity = 75, Softness = 80, AmbientBleed = 25, AnimationSpeed = 70 },
                new LightingPreset { Id = "neon-pulse", Name = "Neon Pulse", IsBuiltIn = true, Mode = "Bass Pulse", ColorMode = "Custom", ColorCount = 3, CustomColor = "#FF3B8D", SecondColor = "#00E5FF", Color3 = "#9C4DFF", Brightness = 85, Thickness = 3.0, Width = 40, GlowIntensity = 95, Softness = 55, AmbientBleed = 20, BeatStrength = 110, BassSensitivity = 125, BassOrigin = "BottomCorners" },
                new LightingPreset { Id = "cinema", Name = "Cinema", IsBuiltIn = true, Mode = "Cinematic", ColorMode = "Adaptive", ColorCount = 4, CustomColor = "#E6A566", SecondColor = "#5B4A8E", Color3 = "#C95272", Color4 = "#8AB8FF", Brightness = 68, Thickness = 1.5, Width = 54, GlowIntensity = 82, Softness = 85, AmbientBleed = 30, ReleaseMs = 380 },
                new LightingPreset { Id = "focus", Name = "Focus", IsBuiltIn = true, Mode = "Ambient", ColorMode = "AlbumAuto", ColorCount = 2, CustomColor = "#89D6C9", SecondColor = "#7B8FC7", Brightness = 36, Thickness = 1.2, Width = 28, GlowIntensity = 52, Softness = 82, AmbientBleed = 12, AnimationSpeed = 55, MotionIntensity = 45, AmbientAudioReactive = false },
                new LightingPreset { Id = "oled-night", Name = "OLED Night", IsBuiltIn = true, Mode = "Breathing", ColorMode = "Monochrome", ColorCount = 2, CustomColor = "#4C6A73", SecondColor = "#25343B", Brightness = 24, Thickness = 1.0, Width = 22, GlowIntensity = 42, Softness = 78, AmbientBleed = 0, AnimationSpeed = 50, MotionIntensity = 40, BreathingCycleSec = 7.5, ReducedMotion = true },
                new LightingPreset { Id = "ahenk-golden-constellation", Name = "AHENK — Golden Constellation", IsBuiltIn = true, Mode = "Cinematic", ColorMode = "Custom", ColorCount = 3, CustomColor = "#941422", SecondColor = "#D96A1E", Color3 = "#F4C97A", Brightness = 68, Thickness = 1.6, Width = 42, CoreIntensity = 92, InnerGlow = 95, OuterGlow = 108, Diffusion = 105, GlowIntensity = 84, Softness = 80, Saturation = 106, AmbientBleed = 24, ReleaseMs = 360, AnimationSpeed = 85 }
            };
        }
    }
}
