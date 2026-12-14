using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.UI.Controls;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase3VisualExporter
    {
        public static void ExportAll(string outDir)
        {
            Directory.CreateDirectory(outDir);

            var richAudio = BuildRichAudio(0.76, 0.58, 0.64, 0.85, 0.75);
            var lightRhythm = BuildRichAudio(0.42, 0.36, 0.30, 0.35, 0.25);
            var bassHit = BuildRichAudio(0.95, 0.45, 0.35, 1.00, 0.40);
            var quietAudio = new AudioFrame { HasSpectrum = true };

            // 01..09: All 9 modes + temporal snapshots
            ExportRimScene(Path.Combine(outDir, "01-music-sync.png"), "Music Sync", richAudio, 30, 0.033, false, "#3EF0C2", "#9D7BFF", "#FF6FA8");
            ExportRimScene(Path.Combine(outDir, "01a-music-sync-silence.png"), "Music Sync", quietAudio, 45, 0.033, false, "#3EF0C2", "#9D7BFF", "#FF6FA8");
            ExportRimScene(Path.Combine(outDir, "01b-music-sync-light.png"), "Music Sync", lightRhythm, 25, 0.033, false, "#3EF0C2", "#9D7BFF", "#FF6FA8");
            ExportRimScene(Path.Combine(outDir, "01c-music-sync-bass-hit.png"), "Music Sync", bassHit, 18, 0.033, false, "#3EF0C2", "#9D7BFF", "#FF6FA8");
            ExportMusicSyncDecay(Path.Combine(outDir, "01d-music-sync-decay.png"), bassHit, quietAudio);

            ExportRimScene(Path.Combine(outDir, "02-ambient.png"), "Ambient", lightRhythm, 40, 0.05, false, "#6AE0C8", "#5E7DE6", "#A48FFF");
            ExportRimScene(Path.Combine(outDir, "03-aurora.png"), "Aurora", richAudio, 60, 0.05, false, "#3CF29D", "#25B8C8", "#9B6CFF");
            ExportRimScene(Path.Combine(outDir, "03a-aurora-t0.png"), "Aurora", richAudio, 1, 0.01, false, "#3CF29D", "#25B8C8", "#9B6CFF");
            ExportRimScene(Path.Combine(outDir, "03b-aurora-t1.png"), "Aurora", richAudio, 21, 0.05, false, "#3CF29D", "#25B8C8", "#9B6CFF");
            ExportRimScene(Path.Combine(outDir, "03c-aurora-t2.png"), "Aurora", richAudio, 41, 0.05, false, "#3CF29D", "#25B8C8", "#9B6CFF");
            ExportRimScene(Path.Combine(outDir, "03d-aurora-t3.png"), "Aurora", richAudio, 61, 0.05, false, "#3CF29D", "#25B8C8", "#9B6CFF");

            ExportRimScene(Path.Combine(outDir, "04-bass-pulse.png"), "Bass Pulse", bassHit, 15, 0.02, false, "#FF428E", "#00E5FF", "#9C4DFF");
            ExportRimScene(Path.Combine(outDir, "05-liquid-flow.png"), "Liquid Flow", richAudio, 45, 0.04, false, "#FF8A47", "#FFC05C", "#E95377");
            ExportRimScene(Path.Combine(outDir, "06-spectrum.png"), "Spectrum", bassHit, 30, 0.025, false, "#4AE8B8", "#58A6FF", "#FF6FA2");
            ExportRimScene(Path.Combine(outDir, "07-breathing.png"), "Breathing", lightRhythm, 36, 0.05, false, "#72E2FF", "#3A7BD5", "#D6F4FF");
            ExportRimScene(Path.Combine(outDir, "08-cinematic.png"), "Cinematic", richAudio, 45, 0.04, false, "#E6A566", "#5B4A8E", "#C95272");
            ExportRimScene(Path.Combine(outDir, "09-static.png"), "Static", quietAudio, 30, 0.04, false, "#64E6CB", "#B085FF", "#FF8FB1");

            // 10..12: Real StudioWindow UI panels (rendered cleanly offscreen via Content visual tree)
            ExportStudioPanel(Path.Combine(outDir, "10-lighting-settings.png"), 0);
            ExportStudioPanel(Path.Combine(outDir, "11-color-editor.png"), 2);
            ExportStudioPanel(Path.Combine(outDir, "12-presets.png"), 0, "northern-lights");

            // 13 & 14: High-resolution Corner & Glow optical details
            ExportCornerDetail(Path.Combine(outDir, "13-corner-detail.png"), richAudio);
            ExportGlowDetail(Path.Combine(outDir, "14-glow-detail.png"), richAudio);

            Console.WriteLine("VISUALS_EXPORTED=" + outDir);
        }

        static AudioFrame BuildRichAudio(double bass, double mid, double treble, double bassOnset, double fluxOnset)
        {
            var f = new AudioFrame
            {
                HasSpectrum = true,
                Bass = bass,
                Mid = mid,
                Treble = treble,
                Energy = bass * 0.44 + mid * 0.36 + treble * 0.20,
                BassOnset = bassOnset,
                FluxOnset = fluxOnset,
                IsOnset = bassOnset > 0.6,
                EstimatedBpm = 124,
                BpmConfidence = 0.92,
                BeatPhase = 0.03,
                BeatStrength = 0.88,
                IsBeatLocked = true
            };
            for (int i = 0; i < 16; i++)
                f.Bands[i] = i < 5 ? bass : (i < 11 ? mid : treble);
            return f;
        }

        static void ExportRimScene(string path, string mode, AudioFrame audio, int steps, double dt, bool cropCorner, string c1, string c2, string c3)
        {
            var eng = new LightingEngine();
            var s = new LightSettings
            {
                Mode = mode,
                Brightness = 88,
                Thickness = 2.6,
                Width = 42,
                GlowIntensity = 90,
                Softness = 68,
                AmbientBleed = 26,
                CornerRadius = 18,
                QualityTier = "High",
                ColorMode = "Custom",
                ColorCount = 3,
                CustomColor = c1,
                SecondColor = c2,
                Color3 = c3
            };
            LightState st = null;
            for (int i = 0; i < steps; i++)
                st = eng.Update(audio, s, true, dt, i * dt);

            RenderRimToPng(path, s, st, 960, 540, mode + "  ·  ahēnk Phase 3");
        }

        static void ExportMusicSyncDecay(string path, AudioFrame hit, AudioFrame quiet)
        {
            var eng = new LightingEngine();
            var s = new LightSettings
            {
                Mode = "Music Sync",
                Brightness = 88,
                Thickness = 2.6,
                Width = 42,
                GlowIntensity = 90,
                Softness = 68,
                AmbientBleed = 24,
                CornerRadius = 18,
                QualityTier = "High",
                ColorMode = "Custom",
                CustomColor = "#3EF0C2",
                SecondColor = "#9D7BFF",
                Color3 = "#FF6FA8"
            };
            for (int i = 0; i < 15; i++) eng.Update(hit, s, true, 0.03, i * 0.03);
            LightState st = null;
            for (int i = 0; i < 14; i++) st = eng.Update(quiet, s, true, 0.03, (15 + i) * 0.03);
            RenderRimToPng(path, s, st, 960, 540, "Music Sync  ·  Vuruş Sonrası Sönme");
        }

        static void ExportCornerDetail(string path, AudioFrame audio)
        {
            var eng = new LightingEngine();
            var s = new LightSettings
            {
                Mode = "Aurora",
                Brightness = 92,
                Thickness = 3.2,
                Width = 48,
                GlowIntensity = 96,
                Softness = 72,
                AmbientBleed = 30,
                CornerRadius = 22,
                QualityTier = "High",
                ColorMode = "Custom",
                CustomColor = "#3CF29D",
                SecondColor = "#25B8C8",
                Color3 = "#9B6CFF"
            };
            LightState st = null;
            for (int i = 0; i < 35; i++) st = eng.Update(audio, s, true, 0.05, i * 0.05);

            var root = new Grid { Width = 720, Height = 540, Background = new SolidColorBrush(Color.FromRgb(10, 11, 16)) };
            var rim = new Rim { Width = 720, Height = 540 };
            root.Children.Add(rim);
            root.Measure(new Size(720, 540));
            root.Arrange(new Rect(0, 0, 720, 540));
            rim.Shape(s.Thickness, s.Width);
            rim.SetQualityTier("High");
            rim.ApplyState(st);
            root.UpdateLayout();

            var full = new RenderTargetBitmap(720, 540, 96, 96, PixelFormats.Pbgra32);
            full.Render(root);
            var crop = new CroppedBitmap(full, new Int32Rect(0, 0, 320, 260));
            SaveBitmap(crop, path);
        }

        static void ExportGlowDetail(string path, AudioFrame audio)
        {
            var eng = new LightingEngine();
            var s = new LightSettings
            {
                Mode = "Bass Pulse",
                Brightness = 94,
                Thickness = 3.0,
                Width = 56,
                GlowIntensity = 105,
                Softness = 75,
                AmbientBleed = 32,
                CornerRadius = 18,
                QualityTier = "High",
                ColorMode = "Custom",
                CustomColor = "#FF428E",
                SecondColor = "#00E5FF",
                Color3 = "#9C4DFF",
                BassOrigin = "BottomCenter"
            };
            LightState st = null;
            for (int i = 0; i < 14; i++) st = eng.Update(audio, s, true, 0.025, i * 0.025);
            RenderRimToPng(path, s, st, 960, 540, "4 Katmanlı Işık Yayılımı (Core + Inner + Diffusion + Ambient Bleed)");
        }

        static void RenderRimToPng(string path, LightSettings s, LightState st, int w, int h, string labelText)
        {
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(10, 11, 16)) };
            var rim = new Rim { Width = w, Height = h };
            root.Children.Add(rim);
            var lbl = new TextBlock
            {
                Text = labelText,
                Foreground = new SolidColorBrush(Color.FromArgb(170, 232, 226, 238)),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 15,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            root.Children.Add(lbl);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            rim.Shape(s.Thickness, s.Width);
            rim.SetQualityTier(s.QualityTier);
            rim.ApplyState(st);
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            SaveBitmap(rtb, path);
        }

        static void ExportStudioPanel(string path, int lightingSectionIdx, string applyPresetId = null)
        {
            var s = new LightSettings();
            var presets = new PresetStore(Path.Combine(Path.GetTempPath(), "AhenkVisPresets_" + Guid.NewGuid().ToString("N")));
            if (!string.IsNullOrEmpty(applyPresetId))
            {
                var p = presets.FindById(applyPresetId);
                if (p != null) PresetStore.ApplyTo(p, s);
            }

            var win = new StudioWindow(s) { Width = 1120, Height = 820 };
            try
            {
                win.RefreshLightingUi(s, presets.GetAll());
                win.SelectLightingSectionForVisualTest(lightingSectionIdx);
                win.SetSongText("Kıyıda · Ahenk Demo");
                win.SetStatus("Görünüm ve aydınlatma kontrolleri hazır.");
                win.SetAudioAnalysisStatus("Ses analizi: Local FFT (Ahenk · Bas · Mid · Tiz)");

                var rootElement = win.Content as FrameworkElement;
                win.Content = null;
                var host = new Grid
                {
                    Width = 1120,
                    Height = 820,
                    Background = win.Background
                };
                System.Windows.Documents.TextElement.SetForeground(host, win.Foreground);
                if (rootElement != null) host.Children.Add(rootElement);
                host.Resources = win.Resources;
                host.Measure(new Size(1120, 820));
                host.Arrange(new Rect(0, 0, 1120, 820));
                host.UpdateLayout();

                var rtb = new RenderTargetBitmap(1120, 820, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(host);
                SaveBitmap(rtb, path);
            }
            finally
            {
                win.ForceClose();
            }
        }

        static void SaveBitmap(BitmapSource bmp, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
                enc.Save(fs);
        }
    }
}
