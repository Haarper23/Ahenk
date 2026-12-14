using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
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
    internal static class Phase35VisualExporter
    {
        sealed class DemoWavAudioFeeder
        {
            readonly float[] monoSamples;
            readonly int sampleRate;
            readonly FftProcessor fft = new FftProcessor(FftProcessor.DefaultFftSize);
            readonly BeatTracker beat = new BeatTracker();
            readonly double[] bands = new double[16];
            readonly double[] bandNoiseFloor = new double[16];
            double agcGain = 6.5;
            double prevBass, prevFluxSum;

            public int SampleRate { get { return sampleRate; } }
            public double DurationSeconds { get { return monoSamples.Length / (double)Math.Max(1, sampleRate); } }
            public bool LoadedRealWav { get; private set; }

            public DemoWavAudioFeeder(string wavPath)
            {
                int sr;
                monoSamples = LoadWavMono(wavPath, out sr);
                sampleRate = sr;
                LoadedRealWav = monoSamples != null && monoSamples.Length > 4096;
                if (!LoadedRealWav)
                {
                    sampleRate = 22050;
                    monoSamples = new float[sampleRate * 10];
                    for (int i = 0; i < monoSamples.Length; i++)
                    {
                        double t = i / (double)sampleRate;
                        monoSamples[i] = (float)(0.45 * Math.Sin(2.0 * Math.PI * 68.0 * t) + 0.25 * Math.Sin(2.0 * Math.PI * 520.0 * t));
                    }
                }
            }

            public void Reset()
            {
                beat.Reset();
                Array.Clear(bands, 0, bands.Length);
                agcGain = 6.5;
                prevBass = 0;
                prevFluxSum = 0;
            }

            public AudioFrame SampleAt(double timeSec, double dtSec)
            {
                int offset = (int)(timeSec * sampleRate) % Math.Max(1, monoSamples.Length - FftProcessor.DefaultFftSize);
                if (offset < 0) offset = 0;

                double rawBass, rawMid, rawTreble;
                fft.Compute(monoSamples, offset, sampleRate, out rawBass, out rawMid, out rawTreble, bands);

                double rawE = rawBass * 0.48 + rawMid * 0.34 + rawTreble * 0.18;
                double desiredGain = rawE > 0.004 ? Math.Max(1.8, Math.Min(18.0, 0.55 / rawE)) : agcGain;
                agcGain += (desiredGain - agcGain) * (1.0 - Math.Exp(-dtSec / 0.85));

                double bass = Math.Min(1.0, rawBass * agcGain * 1.15);
                double mid = Math.Min(1.0, rawMid * agcGain * 1.15);
                double treble = Math.Min(1.0, rawTreble * agcGain * 1.35);
                double energy = Math.Min(1.0, bass * 0.44 + mid * 0.36 + treble * 0.20);

                double bassDelta = Math.Max(0.0, bass - prevBass);
                prevBass = bass;

                double flux = 0;
                var frame = new AudioFrame
                {
                    HasSpectrum = true,
                    SourceType = AudioSourceType.LocalFft,
                    AnalysisState = AudioAnalysisState.LocalFft,
                    Bass = bass,
                    Mid = mid,
                    Treble = treble,
                    Energy = energy
                };

                for (int i = 0; i < 16; i++)
                {
                    double scaled = Math.Min(1.0, bands[i] * agcGain * (1.0 + i * 0.05));
                    frame.Bands[i] = scaled;
                    flux += Math.Max(0.0, scaled - bandNoiseFloor[i]);
                    bandNoiseFloor[i] = scaled;
                }

                double fluxDiff = Math.Max(0.0, flux - prevFluxSum * 0.5);
                prevFluxSum = flux;

                double bassOnset = Math.Min(1.0, bassDelta * 3.8);
                double fluxOnset = Math.Min(1.0, fluxDiff * 0.8);
                bool onsetEv = bassOnset > 0.52;
                beat.Update(dtSec, bassOnset, fluxOnset, energy, onsetEv);

                frame.BassOnset = bassOnset;
                frame.FluxOnset = fluxOnset;
                frame.IsOnset = onsetEv;
                frame.EstimatedBpm = beat.EstimatedBpm > 0 ? beat.EstimatedBpm : 118;
                frame.BpmConfidence = beat.BpmConfidence;
                frame.BeatPhase = beat.BeatPhase;
                frame.BeatStrength = beat.BeatStrength;
                frame.IsBeatLocked = beat.IsBeatLocked;
                return frame;
            }

            static float[] LoadWavMono(string path, out int sampleRate)
            {
                sampleRate = 22050;
                if (!File.Exists(path)) return null;
                try
                {
                    using (var fs = File.OpenRead(path))
                    using (var br = new BinaryReader(fs))
                    {
                        if (new string(br.ReadChars(4)) != "RIFF") return null;
                        br.ReadInt32();
                        if (new string(br.ReadChars(4)) != "WAVE") return null;

                        short channels = 1;
                        short bitsPerSample = 16;
                        byte[] dataBytes = null;

                        while (fs.Position + 8 <= fs.Length)
                        {
                            string id = new string(br.ReadChars(4));
                            int sz = br.ReadInt32();
                            if (sz < 0 || fs.Position + sz > fs.Length) break;

                            if (id == "fmt " && sz >= 16)
                            {
                                short fmtTag = br.ReadInt16();
                                channels = br.ReadInt16();
                                sampleRate = br.ReadInt32();
                                br.ReadInt32();
                                br.ReadInt16();
                                bitsPerSample = br.ReadInt16();
                                int extra = sz - 16;
                                if (extra > 0) fs.Position += extra;
                                if (fmtTag != 1) return null;
                            }
                            else if (id == "data")
                            {
                                dataBytes = br.ReadBytes(sz);
                                break;
                            }
                            else
                            {
                                fs.Position += sz;
                            }
                            if ((sz & 1) == 1 && fs.Position < fs.Length) fs.Position++;
                        }

                        if (dataBytes == null || bitsPerSample != 16 || channels <= 0) return null;
                        int frameBytes = channels * 2;
                        int frames = dataBytes.Length / frameBytes;
                        float[] samples = new float[frames];
                        for (int i = 0; i < frames; i++)
                        {
                            double sum = 0;
                            for (int c = 0; c < channels; c++)
                            {
                                short s = BitConverter.ToInt16(dataBytes, i * frameBytes + c * 2);
                                sum += s / 32768.0;
                            }
                            samples[i] = (float)(sum / channels);
                        }
                        return samples;
                    }
                }
                catch (IOException) { return null; }
            }
        }

        public static void ExportAll(string phase3Dir, string outDir)
        {
            string compDir = Path.Combine(outDir, "comparison");
            string motionDir = Path.Combine(outDir, "motion");
            string framesDir = Path.Combine(motionDir, "frames");
            string detailDir = Path.Combine(outDir, "details");

            Directory.CreateDirectory(outDir);
            Directory.CreateDirectory(compDir);
            Directory.CreateDirectory(motionDir);
            Directory.CreateDirectory(framesDir);
            Directory.CreateDirectory(detailDir);

            var richAudio = BuildRichAudio(0.76, 0.58, 0.64, 0.85, 0.75);
            var lightRhythm = BuildRichAudio(0.42, 0.36, 0.30, 0.35, 0.25);
            var bassHit = BuildRichAudio(0.95, 0.45, 0.35, 1.00, 0.40);
            var quietAudio = new AudioFrame { HasSpectrum = true };

            // 01..09: Core 9 Modes at matched Phase 3 resolution/inputs for honest comparison
            ExportRimScene(Path.Combine(outDir, "01-music-sync.png"), "Music Sync", richAudio, 30, 0.033, "#3EF0C2", "#9D7BFF", "#FF6FA8");
            ExportRimScene(Path.Combine(outDir, "02-ambient.png"), "Ambient", lightRhythm, 40, 0.05, "#6AE0C8", "#5E7DE6", "#A48FFF");
            ExportRimScene(Path.Combine(outDir, "03-aurora.png"), "Aurora", richAudio, 60, 0.05, "#3CF29D", "#25B8C8", "#9B6CFF");
            ExportBassPulseTransientScene(Path.Combine(outDir, "04-bass-pulse.png"), bassHit, lightRhythm);
            ExportRimScene(Path.Combine(outDir, "05-liquid-flow.png"), "Liquid Flow", richAudio, 45, 0.04, "#FF8A47", "#FFC05C", "#E95377");
            ExportRimScene(Path.Combine(outDir, "06-spectrum.png"), "Spectrum", bassHit, 30, 0.025, "#4AE8B8", "#58A6FF", "#FF6FA2");
            ExportRimScene(Path.Combine(outDir, "07-breathing.png"), "Breathing", lightRhythm, 36, 0.05, "#72E2FF", "#3A7BD5", "#D6F4FF");
            ExportRimScene(Path.Combine(outDir, "08-cinematic.png"), "Cinematic", richAudio, 45, 0.04, "#E6A566", "#5B4A8E", "#C95272");
            ExportRimScene(Path.Combine(outDir, "09-static.png"), "Static", quietAudio, 30, 0.04, "#64E6CB", "#B085FF", "#FF8FB1");

            // 10..12: Real StudioWindow UI panels (0=Quick Lighting, 2=Color Studio, 1=Visual Preset Gallery)
            ExportStudioPanel(Path.Combine(outDir, "10-lighting-settings.png"), 0);
            ExportStudioPanel(Path.Combine(outDir, "11-color-studio.png"), 2);
            ExportStudioPanel(Path.Combine(outDir, "12-preset-gallery.png"), 1, "northern-lights");

            // 13..17: Optical details + Dark & Light backgrounds
            ExportCoreDetail(Path.Combine(outDir, "13-core-detail.png"), Path.Combine(detailDir, "core-straight-200.png"), Path.Combine(detailDir, "core-straight-400.png"));
            ExportCornerDetail(Path.Combine(outDir, "14-corner-detail.png"), Path.Combine(detailDir, "corner-200.png"), Path.Combine(detailDir, "corner-400.png"), richAudio);
            ExportGlowDetail(Path.Combine(outDir, "15-glow-detail.png"), richAudio);
            ExportBackgroundContrast(Path.Combine(outDir, "16-dark-background.png"), Color.FromRgb(5, 5, 8), "Dark Background Contrast · Dithering & Deep Pools", richAudio);
            ExportBackgroundContrast(Path.Combine(outDir, "17-light-background.png"), Color.FromRgb(242, 244, 248), "Light Background Check · Clean Optical Premultiplied Blend", richAudio, true);

            // Controlled Bass-only & Treble-only Spectrum optical proofs
            ExportControlledSpectrum(Path.Combine(detailDir, "spectrum-bass-only.png"), true);
            ExportControlledSpectrum(Path.Combine(detailDir, "spectrum-treble-only.png"), false);

            // Side-by-side Phase 3 vs Phase 3.5 comparisons (preserving Phase 3 originals!)
            CreateComparison(phase3Dir, outDir, compDir, "09-static.png", "09-static.png", "cmp-static.png", "Phase 3 Static (Segmented Core)", "Phase 3.5 Static (Per-Pixel Continuous Core)");
            CreateComparison(phase3Dir, outDir, compDir, "03-aurora.png", "03-aurora.png", "cmp-aurora.png", "Phase 3 Aurora", "Phase 3.5 Aurora (5 Counter-Drifting Curtains)");
            CreateComparison(phase3Dir, outDir, compDir, "06-spectrum.png", "06-spectrum.png", "cmp-spectrum.png", "Phase 3 Spectrum", "Phase 3.5 Spectrum (Dark Floor + Spatial Register)");
            CreateComparison(phase3Dir, outDir, compDir, "01-music-sync.png", "01-music-sync.png", "cmp-music-sync.png", "Phase 3 Music Sync", "Phase 3.5 Music Sync (LightCenter Blooms)");
            CreateComparison(phase3Dir, outDir, compDir, "10-lighting-settings.png", "10-lighting-settings.png", "cmp-settings-panel.png", "Phase 3 Ayar Paneli", "Phase 3.5 Hızlı Kontroller + 3×3 Grid");
            CreateComparison(phase3Dir, outDir, compDir, "11-color-editor.png", "11-color-studio.png", "cmp-color-studio.png", "Phase 3 Renk Editörü", "Phase 3.5 Color Studio");

            // 12 Real Motion Proofs (Real Demo.wav PCM -> FFT + BeatTracker -> Renderer -> Looping Animated GIFs + Sequential Frames)
            string wavPath = Path.GetFullPath(Path.Combine(phase3Dir, @"..\..\..\Demo.wav"));
            var wavFeeder = new DemoWavAudioFeeder(wavPath);
            var manifest = new StringBuilder();
            manifest.AppendLine("# AHENK Phase 3.5 Hareket ve Animasyon Çıktıları (MANIFEST)");
            manifest.AppendLine();
            manifest.AppendLine(string.Format("- **Demo.wav PCM Yükleme Durumu:** {0} ({1} Hz, {2:F2} sn)", wavFeeder.LoadedRealWav ? "Gerçek Demo.wav PCM" : "Fallback Sentetik", wavFeeder.SampleRate, wavFeeder.DurationSeconds));
            manifest.AppendLine("- **Render Yöntemi:** Offline WPF `RenderTargetBitmap` (AHENK gerçek `LightingEngine` + `Rim` renderer) → yerleşik `GifBitmapEncoder` + GIF89a `NETSCAPE2.0` sonsuz döngü + zaman damgalı sekans PNG'leri.");
            manifest.AppendLine();
            manifest.AppendLine("| Dosya | Mod / Senaryo | Ses Kaynağı | Tür | Çözünürlük | FPS | Süre | Kalite | Ayarlar |");
            manifest.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- |");

            ExportWavMotionGif(motionDir, framesDir, "01-music-sync.gif", "seq-music-sync.png", wavFeeder, "Music Sync", 8.0, 10, "#3EF0C2", "#9D7BFF", "#FF6FA8", manifest);
            ExportWavMotionGif(motionDir, framesDir, "02-aurora.gif", "seq-aurora.png", wavFeeder, "Aurora", 10.0, 10, "#3CF29D", "#25B8C8", "#9B6CFF", manifest);
            ExportWavMotionGif(motionDir, framesDir, "03-bass-pulse.gif", "seq-bass-pulse.png", wavFeeder, "Bass Pulse", 8.0, 10, "#FF428E", "#00E5FF", "#9C4DFF", manifest);
            ExportSyntheticBassPulseGif(motionDir, framesDir, "03b-bass-pulse-synthetic.gif", "seq-bass-pulse-synthetic.png", manifest);
            ExportWavMotionGif(motionDir, framesDir, "04-liquid-flow.gif", "seq-liquid-flow.png", wavFeeder, "Liquid Flow", 10.0, 10, "#FF8A47", "#FFC05C", "#E95377", manifest);
            ExportWavMotionGif(motionDir, framesDir, "05-spectrum.gif", "seq-spectrum.png", wavFeeder, "Spectrum", 8.0, 10, "#4AE8B8", "#58A6FF", "#FF6FA2", manifest);
            ExportSyntheticSpectrumSweepGif(motionDir, framesDir, "05b-spectrum-sweep-synthetic.gif", "seq-spectrum-sweep-synthetic.png", manifest);
            ExportWavMotionGif(motionDir, framesDir, "06-cinematic.gif", "seq-cinematic.png", wavFeeder, "Cinematic", 10.0, 10, "#E6A566", "#5B4A8E", "#C95272", manifest);
            ExportWavMotionGif(motionDir, framesDir, "07-breathing.gif", "seq-breathing.png", wavFeeder, "Breathing", 6.5, 10, "#72E2FF", "#3A7BD5", "#D6F4FF", manifest);
            ExportWavMotionGif(motionDir, framesDir, "08-ambient.gif", "seq-ambient.png", wavFeeder, "Ambient", 8.0, 8, "#6AE0C8", "#5E7DE6", "#A48FFF", manifest);
            ExportStaticEditGif(motionDir, framesDir, "09-static-gradient-edit.gif", "seq-static-edit.png", manifest);
            ExportPresetSwitchingGif(motionDir, framesDir, "10-preset-switching.gif", "seq-preset-switch.png", manifest);
            ExportColorStudioEditGif(motionDir, framesDir, "11-color-studio-live.gif", "seq-color-studio-live.png", manifest);
            ExportAlbumTransitionGif(motionDir, framesDir, "12-album-transition.gif", "seq-album-transition.png", wavFeeder, manifest);

            File.WriteAllText(Path.Combine(motionDir, "MANIFEST.md"), manifest.ToString(), Encoding.UTF8);
            Console.WriteLine("PHASE35_VISUALS_EXPORTED=" + outDir);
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

        static LightSettings MakeSceneSettings(string mode, string c1, string c2, string c3)
        {
            return new LightSettings
            {
                Mode = mode,
                Brightness = 88,
                Thickness = 2.6,
                Width = 42,
                CoreIntensity = 100,
                InnerGlow = 105,
                OuterGlow = 100,
                Diffusion = 100,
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
        }

        static void ExportBassPulseTransientScene(string path, AudioFrame hit, AudioFrame sustain)
        {
            var eng = new LightingEngine();
            var s = MakeSceneSettings("Bass Pulse", "#FF428E", "#00E5FF", "#9C4DFF");
            s.TransitionDurationMs = 200;
            var quiet = new AudioFrame { HasSpectrum = true };
            LightState st = null;
            for (int i = 0; i < 12; i++)
                st = eng.Update(quiet, s, true, 0.05, i * 0.05);
            for (int i = 0; i < 3; i++)
                st = eng.Update(hit, s, true, 0.02, 0.60 + i * 0.02);
            for (int i = 0; i < 8; i++)
                st = eng.Update(sustain, s, true, 0.02, 0.66 + i * 0.02);

            var bmp = RenderRimBitmap(s, st, 960, 540, Color.FromRgb(10, 11, 16), "Bass Pulse  ·  ahēnk Phase 3.5", false);
            SaveBitmap(bmp, path);
        }

        static void ExportRimScene(string path, string mode, AudioFrame audio, int steps, double dt, string c1, string c2, string c3)
        {
            var eng = new LightingEngine();
            var s = MakeSceneSettings(mode, c1, c2, c3);
            LightState st = null;
            for (int i = 0; i < steps; i++)
                st = eng.Update(audio, s, true, dt, i * dt);

            var bmp = RenderRimBitmap(s, st, 960, 540, Color.FromRgb(10, 11, 16), mode + "  ·  ahēnk Phase 3.5", false);
            SaveBitmap(bmp, path);
        }

        static void ExportBackgroundContrast(string path, Color bg, string title, AudioFrame audio, bool lightText = false)
        {
            var eng = new LightingEngine();
            var s = MakeSceneSettings("Aurora", "#2CE8B5", "#6E7BFF", "#FF6FA8");
            LightState st = null;
            for (int i = 0; i < 45; i++)
                st = eng.Update(audio, s, true, 0.05, i * 0.05);

            var bmp = RenderRimBitmap(s, st, 960, 540, bg, title, lightText);
            SaveBitmap(bmp, path);
        }

        static void ExportControlledSpectrum(string path, bool bassOnly)
        {
            var eng = new LightingEngine();
            var s = MakeSceneSettings("Spectrum", "#FF5085", "#5BA8FF", "#50F2B8");
            var f = new AudioFrame
            {
                HasSpectrum = true,
                Bass = bassOnly ? 0.95 : 0.0,
                Mid = 0.0,
                Treble = bassOnly ? 0.0 : 0.95,
                Energy = 0.45
            };
            for (int i = 0; i < 16; i++)
                f.Bands[i] = bassOnly ? (i <= 2 ? 0.95 : 0.0) : (i >= 13 ? 0.95 : 0.0);

            LightState st = null;
            for (int i = 0; i < 28; i++)
                st = eng.Update(f, s, true, 0.03, i * 0.03);

            string title = bassOnly ? "Spectrum (Sadece Bas 80 Hz → Alt Kenar Baskın)" : "Spectrum (Sadece Tiz 6 kHz → Üst Kenar Baskın)";
            var bmp = RenderRimBitmap(s, st, 960, 540, Color.FromRgb(10, 11, 16), title, false);
            SaveBitmap(bmp, path);
        }

        static void ExportCoreDetail(string path, string zoom200Path, string zoom400Path)
        {
            var eng = new LightingEngine();
            var s = new LightSettings
            {
                Mode = "Static",
                Brightness = 95,
                Thickness = 3.2,
                Width = 38,
                GlowIntensity = 85,
                Softness = 68,
                AmbientBleed = 20,
                CornerRadius = 18,
                QualityTier = "High",
                ColorMode = "Custom",
                ColorCount = 3,
                CustomColor = "#3DF0C5",
                SecondColor = "#7B7DFF",
                Color3 = "#FF6EA9"
            };
            LightState st = null;
            for (int i = 0; i < 12; i++) st = eng.Update(new AudioFrame(), s, true, 0.03, i * 0.03);

            var full = RenderRimBitmap(s, st, 960, 540, Color.FromRgb(10, 11, 16), "Core Detail · Per-Pixel Linear-Light Continuity", false);
            var crop = new CroppedBitmap(full, new Int32Rect(80, 0, 420, 160));
            SaveBitmap(crop, path);

            var stripCrop = new CroppedBitmap(full, new Int32Rect(220, 0, 220, 65));
            SaveBitmap(ScaleNearest(stripCrop, 2), zoom200Path);
            SaveBitmap(ScaleNearest(stripCrop, 4), zoom400Path);
        }

        static void ExportCornerDetail(string path, string zoom200Path, string zoom400Path, AudioFrame audio)
        {
            var eng = new LightingEngine();
            var s = MakeSceneSettings("Static", "#3CF29D", "#25B8C8", "#9B6CFF");
            s.CornerRadius = 22;
            s.Thickness = 3.2;
            s.Width = 48;
            s.Brightness = 92;
            LightState st = null;
            for (int i = 0; i < 12; i++) st = eng.Update(audio, s, true, 0.05, i * 0.05);

            var full = RenderRimBitmap(s, st, 720, 540, Color.FromRgb(10, 11, 16), "", false);
            var crop = new CroppedBitmap(full, new Int32Rect(0, 0, 320, 260));
            SaveBitmap(crop, path);

            var cTiny = new CroppedBitmap(full, new Int32Rect(0, 0, 130, 110));
            SaveBitmap(ScaleNearest(cTiny, 2), zoom200Path);
            SaveBitmap(ScaleNearest(cTiny, 4), zoom400Path);
        }

        static void ExportGlowDetail(string path, AudioFrame audio)
        {
            var eng = new LightingEngine();
            var s = MakeSceneSettings("Bass Pulse", "#FF428E", "#00E5FF", "#9C4DFF");
            s.Brightness = 94;
            s.Thickness = 3.0;
            s.Width = 56;
            s.GlowIntensity = 105;
            s.Softness = 75;
            s.AmbientBleed = 32;
            LightState st = null;
            for (int i = 0; i < 14; i++) st = eng.Update(audio, s, true, 0.025, i * 0.025);
            var bmp = RenderRimBitmap(s, st, 960, 540, Color.FromRgb(10, 11, 16), "4-Layer Optical Glow (Core + Inner Bloom + Soft Diffusion + Ambient Bleed)", false);
            SaveBitmap(bmp, path);
        }

        static void ExportStudioPanel(string path, int lightingSectionIdx, string applyPresetId = null)
        {
            var s = new LightSettings();
            var presets = new PresetStore(Path.Combine(Path.GetTempPath(), "AhenkVis35Presets_" + Guid.NewGuid().ToString("N")));
            if (!string.IsNullOrEmpty(applyPresetId))
            {
                var p = presets.FindById(applyPresetId);
                if (p != null) PresetStore.ApplyTo(p, s);
            }

            var win = new StudioWindow(s) { Width = 1140, Height = 840 };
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
                    Width = 1140,
                    Height = 840,
                    Background = win.Background
                };
                System.Windows.Documents.TextElement.SetForeground(host, win.Foreground);
                if (rootElement != null) host.Children.Add(rootElement);
                host.Resources = win.Resources;
                host.Measure(new Size(1140, 840));
                host.Arrange(new Rect(0, 0, 1140, 840));
                host.UpdateLayout();

                var rtb = new RenderTargetBitmap(1140, 840, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(host);
                SaveBitmap(rtb, path);
            }
            finally
            {
                win.ForceClose();
            }
        }

        static void CreateComparison(string oldDir, string newDir, string compDir, string oldName, string newName, string outName, string leftLabel, string rightLabel)
        {
            string pOld = Path.Combine(oldDir, oldName);
            string pNew = Path.Combine(newDir, newName);
            if (!File.Exists(pOld) || !File.Exists(pNew)) return;

            var bmpOld = LoadPng(pOld);
            var bmpNew = LoadPng(pNew);

            int cellW = 720;
            int cellH = (int)Math.Round(cellW * (bmpNew.PixelHeight / (double)Math.Max(1, bmpNew.PixelWidth)));
            int totalW = cellW * 2 + 24;
            int totalH = cellH + 44;

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(14, 14, 20)), null, new Rect(0, 0, totalW, totalH));
                dc.DrawImage(bmpOld, new Rect(8, 34, cellW, cellH));
                dc.DrawImage(bmpNew, new Rect(16 + cellW, 34, cellW, cellH));
                DrawLabel(dc, leftLabel, 12, 8, Colors.Silver);
                DrawLabel(dc, rightLabel, 20 + cellW, 8, Color.FromRgb(245, 195, 148));
            }
            var rtb = new RenderTargetBitmap(totalW, totalH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            SaveBitmap(rtb, Path.Combine(compDir, outName));
        }

        static void ExportWavMotionGif(string motionDir, string framesDir, string gifName, string seqName, DemoWavAudioFeeder feeder, string mode, double durationSec, int fps, string c1, string c2, string c3, StringBuilder manifest)
        {
            feeder.Reset();
            var eng = new LightingEngine();
            var s = MakeSceneSettings(mode, c1, c2, c3);
            int totalFrames = Math.Max(8, (int)Math.Round(durationSec * fps));
            double dt = 1.0 / fps;
            var frames = new List<BitmapSource>(totalFrames);

            for (int i = 0; i < totalFrames; i++)
            {
                double t = i * dt;
                AudioFrame af = feeder.SampleAt(t, dt);
                LightState st = eng.Update(af, s, true, dt, t);
                frames.Add(RenderRimBitmap(s, st, 480, 270, Color.FromRgb(10, 11, 16), string.Format("{0}  {1:F1}s  (Demo.wav)", mode, t), false));
            }

            WriteAnimatedGif(Path.Combine(motionDir, gifName), frames, fps);
            WriteContactSheet4(Path.Combine(framesDir, seqName), frames, mode + " · Demo.wav (" + durationSec.ToString("0.0") + "s)");
            manifest.AppendLine(string.Format("| `{0}` | {1} | Demo.wav PCM | Gerçek FFT+Beat | 480×270 | {2} | {3:F1} sn | High | Custom 3 renk |", gifName, mode, fps, durationSec));
        }

        static void ExportSyntheticBassPulseGif(string motionDir, string framesDir, string gifName, string seqName, StringBuilder manifest)
        {
            var eng = new LightingEngine();
            var s = MakeSceneSettings("Bass Pulse", "#FF3B8D", "#00E5FF", "#9C4DFF");
            s.BassOrigin = "BottomCenter";
            int fps = 12;
            double durationSec = 4.0;
            int total = (int)(durationSec * fps);
            double dt = 1.0 / fps;
            var frames = new List<BitmapSource>(total);

            for (int i = 0; i < total; i++)
            {
                double t = i * dt;
                bool isKick = (i % 14) == 1 || (i % 14) == 2;
                var af = BuildRichAudio(isKick ? 0.98 : 0.12, 0.15, 0.10, isKick ? 1.0 : 0.05, 0.1);
                LightState st = eng.Update(af, s, true, dt, t);
                frames.Add(RenderRimBitmap(s, st, 480, 270, Color.FromRgb(10, 11, 16), string.Format("Bass Pulse (Sentetik Kick)  {0:F2}s", t), false));
            }

            WriteAnimatedGif(Path.Combine(motionDir, gifName), frames, fps);
            WriteContactSheet4(Path.Combine(framesDir, seqName), frames, "Bass Pulse · Sentetik Kick Yayılım Kanıtı");
            manifest.AppendLine(string.Format("| `{0}` | Bass Pulse (Yayılım Kanıtı) | Sentetik darbe | Sentetik | 480×270 | {1} | {2:F1} sn | High | BottomCenter, Speed 100% |", gifName, fps, durationSec));
        }

        static void ExportSyntheticSpectrumSweepGif(string motionDir, string framesDir, string gifName, string seqName, StringBuilder manifest)
        {
            var eng = new LightingEngine();
            var s = MakeSceneSettings("Spectrum", "#4AE8B8", "#58A6FF", "#FF6FA2");
            int fps = 10;
            double durationSec = 4.5;
            int total = (int)(durationSec * fps);
            double dt = 1.0 / fps;
            var frames = new List<BitmapSource>(total);

            for (int i = 0; i < total; i++)
            {
                double t = i * dt;
                double bandCenter = (i / (double)Math.Max(1, total - 1)) * 15.0;
                var af = new AudioFrame { HasSpectrum = true, Energy = 0.65 };
                for (int b = 0; b < 16; b++)
                {
                    double d = Math.Abs(b - bandCenter);
                    af.Bands[b] = Math.Exp(-0.5 * d * d / 2.2);
                }
                af.Bass = af.Bands[1];
                af.Mid = af.Bands[7];
                af.Treble = af.Bands[14];

                LightState st = eng.Update(af, s, true, dt, t);
                frames.Add(RenderRimBitmap(s, st, 480, 270, Color.FromRgb(10, 11, 16), string.Format("Spectrum Sweep (Band ~{0:F0})  {1:F1}s", bandCenter, t), false));
            }

            WriteAnimatedGif(Path.Combine(motionDir, gifName), frames, fps);
            WriteContactSheet4(Path.Combine(framesDir, seqName), frames, "Spectrum · Sentetik Bas → Tiz Frekans Taraması");
            manifest.AppendLine(string.Format("| `{0}` | Spectrum (Bas→Tiz Tarama) | Sentetik FFT bant | Sentetik | 480×270 | {1} | {2:F1} sn | High | Balanced Layout |", gifName, fps, durationSec));
        }

        static void ExportStaticEditGif(string motionDir, string framesDir, string gifName, string seqName, StringBuilder manifest)
        {
            var eng = new LightingEngine();
            var s = MakeSceneSettings("Static", "#64E6CB", "#B085FF", "#FF8FB1");
            s.TransitionDurationMs = 500;
            int fps = 8;
            int total = 32;
            var frames = new List<BitmapSource>(total);
            var af = new AudioFrame();

            for (int i = 0; i < total; i++)
            {
                if (i == 10) { s.GradientDirection = 90; s.Color3 = "#FFAE64"; }
                if (i == 20) { s.GradientDirection = 210; s.Color2Weight = 45; s.CustomColor = "#4CC9FF"; }
                LightState st = eng.Update(af, s, true, 0.125, i * 0.125);
                frames.Add(RenderRimBitmap(s, st, 480, 270, Color.FromRgb(10, 11, 16), string.Format("Static · Gradyan & Renk Düzenleme ({0}°)", (int)s.GradientDirection), false));
            }

            WriteAnimatedGif(Path.Combine(motionDir, gifName), frames, fps);
            WriteContactSheet4(Path.Combine(framesDir, seqName), frames, "Static · Canlı Gradyan/Renk Değişimi");
            manifest.AppendLine("| `09-static-gradient-edit.gif` | Static + Gradyan düzenleme | Yok | Sentetik | 480×270 | 8 | 4.0 sn | High | Custom 3 renk |");
        }

        static void ExportPresetSwitchingGif(string motionDir, string framesDir, string gifName, string seqName, StringBuilder manifest)
        {
            var store = new PresetStore(Path.Combine(Path.GetTempPath(), "AhenkVis35PresetSwitch_" + Guid.NewGuid().ToString("N")));
            string[] ids = new[] { "ahenk-signature", "northern-lights", "neon-pulse", "sunset" };
            var eng = new LightingEngine();
            var s = new LightSettings();
            var af = BuildRichAudio(0.75, 0.60, 0.55, 0.80, 0.60);
            int fps = 10;
            int total = 60;
            var frames = new List<BitmapSource>(total);
            string activeName = "";

            for (int i = 0; i < total; i++)
            {
                int slot = (i / 15) % ids.Length;
                if (i % 15 == 0)
                {
                    var p = store.FindById(ids[slot]);
                    PresetStore.ApplyTo(p, s);
                    s.ColorMode = "Custom";
                    s.QualityTier = "High";
                    activeName = p.Name;
                }
                LightState st = eng.Update(af, s, true, 0.1, i * 0.1);
                frames.Add(RenderRimBitmap(s, st, 480, 270, Color.FromRgb(10, 11, 16), "Preset · " + activeName, false));
            }

            WriteAnimatedGif(Path.Combine(motionDir, gifName), frames, fps);
            WriteContactSheet4(Path.Combine(framesDir, seqName), frames, "Preset Geçişleri (Signature → Northern Lights → Neon Pulse → Sunset)");
            manifest.AppendLine("| `10-preset-switching.gif` | Preset geçişi | Zengin örnek ses | Sentetik | 480×270 | 10 | 6.0 sn | High | 4 yerleşik tema |");
        }

        static void ExportColorStudioEditGif(string motionDir, string framesDir, string gifName, string seqName, StringBuilder manifest)
        {
            var eng = new LightingEngine();
            var s = MakeSceneSettings("Liquid Flow", "#FF4E88", "#6C63FF", "#3EE8C4");
            s.TransitionDurationMs = 350;
            var af = BuildRichAudio(0.65, 0.55, 0.50, 0.40, 0.50);
            int fps = 10;
            int total = 40;
            var frames = new List<BitmapSource>(total);

            for (int i = 0; i < total; i++)
            {
                double hue = (i / (double)total) * 320.0;
                Color c = ColorScience.HsvToRgb(hue, 0.85, 0.95);
                s.CustomColor = ColorScience.ToHex(c);
                LightState st = eng.Update(af, s, true, 0.1, i * 0.1);
                frames.Add(RenderRimBitmap(s, st, 480, 270, Color.FromRgb(10, 11, 16), "Color Studio · Canlı HSV: " + s.CustomColor, false));
            }

            WriteAnimatedGif(Path.Combine(motionDir, gifName), frames, fps);
            WriteContactSheet4(Path.Combine(framesDir, seqName), frames, "Color Studio · Canlı Renk Çarkı Uygulaması");
            manifest.AppendLine("| `11-color-studio-live.gif` | Color Studio canlı renk | Zengin örnek ses | Sentetik | 480×270 | 10 | 4.0 sn | High | HSV tarama |");
        }

        static void ExportAlbumTransitionGif(string motionDir, string framesDir, string gifName, string seqName, DemoWavAudioFeeder feeder, StringBuilder manifest)
        {
            feeder.Reset();
            var eng = new LightingEngine();
            var s = MakeSceneSettings("Music Sync", "#5BE4C3", "#8E6FFF", "#FF7FB0");
            s.ColorMode = "AlbumAuto";
            s.TransitionDurationMs = 900;
            int fps = 10;
            int total = 50;
            var frames = new List<BitmapSource>(total);

            var palA = new AlbumPalette { Primary = Color.FromRgb(45, 226, 200), Secondary = Color.FromRgb(74, 118, 255), Accent = Color.FromRgb(190, 128, 255), Highlight = Color.FromRgb(110, 240, 220), Ambient = Color.FromRgb(45, 90, 180), ExtractedCount = 5 };
            var palB = new AlbumPalette { Primary = Color.FromRgb(255, 92, 68), Secondary = Color.FromRgb(255, 194, 72), Accent = Color.FromRgb(226, 52, 124), Highlight = Color.FromRgb(255, 145, 92), Ambient = Color.FromRgb(140, 38, 86), ExtractedCount = 5 };
            var palC = new AlbumPalette { Primary = Color.FromRgb(124, 244, 150), Secondary = Color.FromRgb(32, 178, 198), Accent = Color.FromRgb(164, 118, 255), Highlight = Color.FromRgb(198, 255, 180), Ambient = Color.FromRgb(48, 92, 148), ExtractedCount = 5 };

            eng.SetTargetAlbumPalette(palA, true);
            for (int i = 0; i < total; i++)
            {
                if (i == 16) eng.SetTargetAlbumPalette(palB, false);
                if (i == 33) eng.SetTargetAlbumPalette(palC, false);
                AudioFrame af = feeder.SampleAt(i * 0.1, 0.1);
                LightState st = eng.Update(af, s, true, 0.1, i * 0.1);
                string albumLbl = i < 16 ? "Albüm 1 (Cool Teal)" : (i < 33 ? "Albüm 2 (Warm Sunset)" : "Albüm 3 (Emerald Aurora)");
                frames.Add(RenderRimBitmap(s, st, 480, 270, Color.FromRgb(10, 11, 16), albumLbl, false));
            }

            WriteAnimatedGif(Path.Combine(motionDir, gifName), frames, fps);
            WriteContactSheet4(Path.Combine(framesDir, seqName), frames, "Albüm Paleti OKLab Geçişi + Demo.wav");
            manifest.AppendLine("| `12-album-transition.gif` | Albüm geçişi (OKLab) | Demo.wav PCM | Gerçek FFT+Beat | 480×270 | 10 | 5.0 sn | High | 3 albüm paleti |");
        }

        static BitmapSource RenderRimBitmap(LightSettings s, LightState st, int w, int h, Color bgColor, string labelText, bool darkText)
        {
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(bgColor) };
            var rim = new Rim { Width = w, Height = h };
            root.Children.Add(rim);

            if (!string.IsNullOrEmpty(labelText))
            {
                var lbl = new TextBlock
                {
                    Text = labelText,
                    Foreground = darkText
                        ? new SolidColorBrush(Color.FromArgb(190, 42, 46, 58))
                        : new SolidColorBrush(Color.FromArgb(175, 232, 226, 238)),
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = w >= 720 ? 15 : 11,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                root.Children.Add(lbl);
            }

            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            rim.Shape(s.Thickness, s.Width);
            rim.SetQualityTier(s.QualityTier);
            rim.ApplyState(st);
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            rtb.Freeze();
            return rtb;
        }

        static void WriteContactSheet4(string path, List<BitmapSource> frames, string headerText)
        {
            if (frames == null || frames.Count < 4) return;
            int[] picks = new[] { 0, frames.Count / 3, (frames.Count * 2) / 3, frames.Count - 1 };
            int cw = 360;
            int ch = 202;
            int totalW = cw * 2 + 24;
            int totalH = ch * 2 + 48;

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(14, 14, 20)), null, new Rect(0, 0, totalW, totalH));
                DrawLabel(dc, headerText, 10, 6, Colors.WhiteSmoke);
                for (int i = 0; i < 4; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    dc.DrawImage(frames[picks[i]], new Rect(8 + col * (cw + 8), 32 + row * (ch + 8), cw, ch));
                }
            }
            var rtb = new RenderTargetBitmap(totalW, totalH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            SaveBitmap(rtb, path);
        }

        // Uses shared GifAnimationWriter with cumulative centisecond error diffusion (0 third-party tools).
        static void WriteAnimatedGif(string path, List<BitmapSource> frames, int fps)
        {
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
        }

        static BitmapSource ScaleNearest(BitmapSource src, int factor)
        {
            int w = src.PixelWidth * factor;
            int h = src.PixelHeight * factor;
            var dv = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.NearestNeighbor);
            using (var dc = dv.RenderOpen())
                dc.DrawImage(src, new Rect(0, 0, w, h));
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            return rtb;
        }

        static BitmapSource LoadPng(string path)
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = new Uri(path, UriKind.Absolute);
            bi.EndInit();
            bi.Freeze();
            return bi;
        }

        static void DrawLabel(DrawingContext dc, string text, double x, double y, Color col)
        {
            var ft = new FormattedText(
                text,
                System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                13,
                new SolidColorBrush(col),
                1.0);
            dc.DrawText(ft, new Point(x, y));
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
