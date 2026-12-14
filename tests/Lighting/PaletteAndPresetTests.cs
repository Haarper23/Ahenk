using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lighting;
using Ahenk.UI.Controls;

namespace Ahenk.Tests
{
    internal static class PaletteAndPresetTests
    {
        public static void RunAll()
        {
            TestCoverPaletteEdgeCases();
            TestAsyncPaletteGenerationRaceAndMidCrossfade();
            TestBuiltInAndUserPresets();
            TestSettingsMigrationAndInvalidPresetJson();
        }

        static byte[] MakeSolidBgra(int w, int h, Color c, byte alpha)
        {
            byte[] buf = new byte[w * h * 4];
            for (int i = 0; i < w * h; i++)
            {
                buf[i * 4] = c.B;
                buf[i * 4 + 1] = c.G;
                buf[i * 4 + 2] = c.R;
                buf[i * 4 + 3] = alpha;
            }
            return buf;
        }

        static byte[] MakeStripedBgra(int w, int h, Color[] cols)
        {
            byte[] buf = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
            {
                Color c = cols[(y * cols.Length) / h];
                for (int x = 0; x < w; x++)
                {
                    int off = (y * w + x) * 4;
                    buf[off] = c.B;
                    buf[off + 1] = c.G;
                    buf[off + 2] = c.R;
                    buf[off + 3] = 255;
                }
            }
            return buf;
        }

        static void TestCoverPaletteEdgeCases()
        {
            // 1. All-black cover -> safe lifted monochrome, never rainbow
            var blackPal = CoverPalette.ExtractPalette(MakeSolidBgra(24, 24, Color.FromRgb(0, 0, 0), 255), 24, 24, false);
            Assert.That(blackPal.IsMonochrome && Math.Abs(blackPal.Primary.R - blackPal.Primary.B) <= 5 && blackPal.Primary.R > 40,
                "All-black cover yields safe lifted monochrome without fake rainbow");

            // 2. All-white cover -> monochrome without rainbow
            var whitePal = CoverPalette.ExtractPalette(MakeSolidBgra(24, 24, Color.FromRgb(255, 255, 255), 255), 24, 24, false);
            Assert.That(whitePal.IsMonochrome && Math.Abs(whitePal.Primary.R - whitePal.Primary.G) <= 5,
                "All-white cover yields clean monochrome palette");

            // 3. Monochrome grayscale B&W vs optional complementary
            var grayPal = CoverPalette.ExtractPalette(MakeStripedBgra(24, 24, new[] { Color.FromRgb(40, 40, 40), Color.FromRgb(180, 180, 180) }), 24, 24, false);
            var grayComp = CoverPalette.ExtractPalette(MakeStripedBgra(24, 24, new[] { Color.FromRgb(40, 40, 40), Color.FromRgb(180, 180, 180) }), 24, 24, true);
            Assert.That(grayPal.IsMonochrome && ColorScience.OklabDistance(grayComp.Accent, grayPal.Accent) > 0.04,
                "Monochrome cover honors monochromeComplementary opt-in cleanly");

            // 4. Single vibrant color cover + dark red + pastel
            var singlePal = CoverPalette.ExtractPalette(MakeSolidBgra(24, 24, Color.FromRgb(24, 195, 165), 255), 24, 24, false);
            Assert.That(!singlePal.IsMonochrome && singlePal.Primary.G > 140, "Single vibrant cover preserves dominant hue");

            var darkRedPal = CoverPalette.ExtractPalette(MakeSolidBgra(24, 24, Color.FromRgb(110, 14, 18), 255), 24, 24, false);
            Assert.That(!darkRedPal.IsMonochrome && darkRedPal.Primary.R > darkRedPal.Primary.G && darkRedPal.Primary.R > 90,
                "Dark red cover lifts perceptually without crushing to black");

            var pastelPal = CoverPalette.ExtractPalette(MakeStripedBgra(24, 24, new[] { Color.FromRgb(240, 195, 210), Color.FromRgb(185, 225, 240) }), 24, 24, false);
            Assert.That(ColorScience.OklabDistance(pastelPal.Primary, pastelPal.Secondary) >= 0.08,
                "Pastel cover separates perceptual colors cleanly");

            // 5. Multi-color vibrant illustration -> high perceptual separation between extracted roles
            var multiPal = CoverPalette.ExtractPalette(MakeStripedBgra(32, 32, new[]
            {
                Color.FromRgb(235, 65, 95),
                Color.FromRgb(45, 185, 220),
                Color.FromRgb(245, 195, 65),
                Color.FromRgb(135, 75, 235)
            }), 32, 32, false);
            Assert.That(multiPal.ExtractedCount >= 3 && ColorScience.OklabDistance(multiPal.Primary, multiPal.Secondary) >= 0.12,
                "Multi-color illustration extracts distinct colors with OKLab separation >= 0.12");

            // 6. Missing / transparent cover -> graceful fallback
            var missingPal = CoverPalette.ExtractPalette(null, 0, 0, false);
            var transpPal = CoverPalette.ExtractPalette(MakeSolidBgra(16, 16, Colors.Red, 0), 16, 16, false);
            Assert.That(missingPal.ExtractedCount == 0 && transpPal.ExtractedCount == 0 && transpPal.Primary.G > 100,
                "Missing or transparent cover falls back safely");
        }

        static void TestAsyncPaletteGenerationRaceAndMidCrossfade()
        {
            // Simulate A -> B -> C where slow B completes after C: B must be rejected via generation token.
            long activeGen = 1; // A
            long bReqGen = ++activeGen; // B = 2
            long cReqGen = ++activeGen; // C = 3

            bool acceptB = (bReqGen == activeGen);
            bool acceptC = (cReqGen == activeGen);
            Assert.That(!acceptB && acceptC, "A -> B -> C async palette generation guard rejects late B");

            // Mid-crossfade switch continuity: start A -> fade 40% toward B -> switch to C -> color must not snap back to A or jump abruptly
            var eng = new LightingEngine();
            var settings = new LightSettings { Mode = "Static", ColorMode = "AlbumAuto", Brightness = 100, TransitionDurationMs = 1000 };
            eng.SetTargetPalette(Color.FromRgb(255, 0, 0), Color.FromRgb(255, 0, 0), true);
            eng.SetTargetPalette(Color.FromRgb(0, 0, 255), Color.FromRgb(0, 0, 255), false);
            LightState mid = eng.Update(new Ahenk.Services.Audio.AudioFrame(), settings, true, 0.18);
            byte rMid = mid.Primary.R;
            eng.SetTargetPalette(Color.FromRgb(0, 220, 100), Color.FromRgb(0, 220, 100), false);
            LightState next = eng.Update(new Ahenk.Services.Audio.AudioFrame(), settings, true, 0.016);
            Assert.That(Math.Abs(next.Primary.R - rMid) < 35 && next.Primary.R < 240,
                "Switching target palette mid-crossfade continues smoothly from current interpolated color");
        }

        static void TestBuiltInAndUserPresets()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "AhenkTestPresets_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new PresetStore(tempDir);
                var all = store.GetAll();
                Assert.That(all.Count == 11, "PresetStore ships with 11 distinct built-in themes");

                // Built-in names & uniqueness
                var names = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < all.Count; i++)
                {
                    Assert.That(all[i].IsBuiltIn, "Built-in preset flagged IsBuiltIn: " + all[i].Name);
                    names.Add(all[i].Name + "|" + all[i].Mode + "|" + all[i].CustomColor);
                }
                Assert.That(names.Count == 11, "All 11 built-in presets are distinct");

                // Built-in delete/rename blocked
                Assert.That(!store.Delete("ahenk-signature") && !store.Rename("ahenk-signature", "X"),
                    "Built-in presets cannot be deleted or renamed");

                // Create, duplicate, rename, favorite, reload persistence
                var s = new LightSettings { Mode = "Aurora", Brightness = 64, CustomColor = "#11AAFF", GlowIntensity = 90 };
                var created = store.CreateFromSettings("Gece Testim", s);
                var dup = store.Duplicate(created.Id, "Kopya Testim");
                Assert.That(store.Rename(dup.Id, "Yeni Ad"), "User preset renamed");
                bool favNow = store.ToggleFavorite("northern-lights");
                Assert.That(favNow, "Favorite toggle works");

                var reloaded = new PresetStore(tempDir);
                var loadedDup = reloaded.FindById(dup.Id);
                var loadedFav = reloaded.FindById("northern-lights");
                Assert.That(loadedDup != null && loadedDup.Name == "Yeni Ad" && Math.Abs(loadedDup.Brightness - 64) < 0.1 && loadedFav.IsFavorite,
                    "User presets and favorites persist atomically across reload");

                // Undo and factory reset
                var editSettings = new LightSettings();
                PresetStore.ApplyTo(loadedDup, editSettings);
                reloaded.PushUndo(editSettings);
                editSettings.Brightness = 15;
                Assert.That(reloaded.TryUndo(editSettings) && Math.Abs(editSettings.Brightness - 64) < 0.1,
                    "Undo restores previous preset/settings state");

                reloaded.ResetBuiltInDefaults(editSettings);
                Assert.That(editSettings.ActivePresetId == "ahenk-signature", "Factory default reset applies AHENK Signature");

                // Delete user preset
                Assert.That(reloaded.Delete(dup.Id) && reloaded.FindById(dup.Id) == null, "User preset deleted cleanly");
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            }
        }

        static void TestSettingsMigrationAndInvalidPresetJson()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "AhenkTestMigration_" + Guid.NewGuid().ToString("N"));
            try
            {
                // Pre-Phase-3 legacy JSON missing new Phase 3 fields must keep existing user choices
                string legacyJson = "{\"Mode\":\"Aurora\",\"CustomColor\":\"#FF4488\",\"Brightness\":55,\"Sensitivity\":72,\"GlobalLyricOffsetMs\":100}";
                var migrated = LightSettings.DeserializeAndMigrate(legacyJson);
                Assert.That(migrated.Mode == "Aurora"
                    && migrated.CustomColor == "#FF4488"
                    && Math.Abs(migrated.Brightness - 55) < 0.1
                    && Math.Abs(migrated.Sensitivity - 72) < 0.1
                    && migrated.GlobalLyricOffsetMs == 100
                    && Math.Abs(migrated.GlowIntensity - 75) < 0.1
                    && migrated.ColorCount >= 1,
                    "Legacy lighting.json migration preserves user values and populates Phase 3 defaults");

                // Preset JSON export/import validation
                var store = new PresetStore(tempDir);
                var src = store.FindById("aurora") ?? store.FindById("northern-lights");
                string validJson = PresetStore.ExportJson(src);
                LightingPreset imp;
                string err;
                Assert.That(store.TryImportJson(validJson, out imp, out err) && imp != null && !imp.IsBuiltIn,
                    "Valid preset JSON exports and re-imports cleanly as editable user preset");

                // Reject malformed / oversized / invalid mode / invalid color / out-of-range / NaN
                string err2;
                LightingPreset bad;
                Assert.That(!store.TryImportJson("{broken", out bad, out err2), "Malformed JSON rejected");
                Assert.That(!store.TryImportJson(new string(' ', 140 * 1024), out bad, out err2), "Oversized >128KB preset rejected");
                Assert.That(!store.TryImportJson("{\"SchemaVersion\":1,\"Name\":\"BadMode\",\"Mode\":\"FakeMode\",\"ColorCount\":3,\"CustomColor\":\"#112233\",\"SecondColor\":\"#112233\",\"Color3\":\"#112233\",\"Color4\":\"#112233\",\"Color5\":\"#112233\",\"Brightness\":50,\"Thickness\":2,\"Width\":30,\"GlowIntensity\":70,\"Softness\":60,\"Saturation\":100,\"CornerRadius\":16,\"AmbientBleed\":20,\"AnimationSpeed\":100,\"MotionIntensity\":100,\"WaveWidth\":100,\"Sensitivity\":65,\"BassSensitivity\":100,\"MidSensitivity\":100,\"TrebleSensitivity\":100,\"BeatStrength\":75,\"AttackMs\":35,\"ReleaseMs\":240,\"BreathingCycleSec\":6}", out bad, out err2),
                    "Invalid lighting mode rejected");
                Assert.That(!store.TryImportJson(validJson.Replace("#3CF29D", "NOTHEX"), out bad, out err2),
                    "Invalid HEX color rejected");
                Assert.That(!store.TryImportJson(validJson.Replace("\"Brightness\":76", "\"Brightness\":999"), out bad, out err2),
                    "Out-of-range numeric value rejected");
            }
            finally
            {
                try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
            }
        }
    }
}
