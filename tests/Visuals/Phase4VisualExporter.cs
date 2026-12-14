using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    internal static class Phase4VisualExporter
    {
        static readonly string ShowcaseLrc =
            "[00:00.00]<00:00.00>Karanlıkta <00:00.65>yıldızlar <00:01.30>süzülürken <00:02.10>sessizce\n" +
            "[00:03.20]<00:03.20>Her <00:03.65>kelime <00:04.25>tam <00:04.70>zamanında <00:05.50>parlar\n" +
            "[00:06.80]<00:06.80>Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine <00:09.20>kalır\n" +
            "[00:10.40]<00:10.40>Müziğin <00:11.10>ışığı <00:11.80>ekrana <00:12.40>dolur<00:13.80>";

        public static void ExportAll(string outRoot)
        {
            string stylesDir = Path.Combine(outRoot, "styles");
            string motionDir = Path.Combine(outRoot, "motion");
            string framesDir = Path.Combine(motionDir, "frames");
            string timingDir = Path.Combine(outRoot, "timing");
            string compDir = Path.Combine(outRoot, "comparison");
            string uiDir = Path.Combine(outRoot, "ui");
            string perfDir = Path.Combine(outRoot, "performance");

            Directory.CreateDirectory(stylesDir);
            Directory.CreateDirectory(motionDir);
            Directory.CreateDirectory(framesDir);
            Directory.CreateDirectory(timingDir);
            Directory.CreateDirectory(compDir);
            Directory.CreateDirectory(uiDir);
            Directory.CreateDirectory(perfDir);

            var doc = LrcParser.ParseDocument(ShowcaseLrc, "Phase4Showcase");
            var cover = BuildAlbumCoverBitmap();
            int cw, ch;
            var palBytes = CoverPalette.ExtractPixelsForBackground(cover, out cw, out ch);
            var pal = CoverPalette.ExtractPalette(palBytes, cw, ch, false);

            var styleSlugs = new Dictionary<LyricStyleId, string>
            {
                { LyricStyleId.AhenkSignature, "01-ahenk-signature" },
                { LyricStyleId.Constellation, "02-constellation-pro" },
                { LyricStyleId.Cinematic, "03-cinematic-karaoke" },
                { LyricStyleId.FloatingWords, "04-floating-words" },
                { LyricStyleId.FocusLens, "05-focus-lens" },
                { LyricStyleId.KineticTypography, "06-kinetic-typography" },
                { LyricStyleId.LiquidLyrics, "07-liquid-lyrics" },
                { LyricStyleId.Orbit, "08-orbit" },
                { LyricStyleId.Dialogue, "09-dialogue" },
                { LyricStyleId.Echo, "10-echo" },
                { LyricStyleId.AlbumCanvas, "11-album-canvas" },
                { LyricStyleId.Minimal, "12-minimal" }
            };

            var manifest = new StringBuilder();
            manifest.AppendLine("# Phase 4 Visual & Motion Manifest");
            manifest.AppendLine("");
            manifest.AppendLine("| Style | Static 720p PNG | Long TR Word PNG | Motion GIF | FPS / Duration | Notes |");
            manifest.AppendLine("| --- | --- | --- | --- | --- | --- |");

            // 1. Export all 12 styles: 1280x720 PNG + Long Turkish Word PNG + Timing-accurate Motion GIF + 4-panel contact sheet
            foreach (var id in LyricFrameContext.AllStyleIds)
            {
                string slug = styleSlugs[id];
                var settings = new LightSettings
                {
                    LyricStyle = LyricFrameContext.StyleKey(id),
                    ConstellationTheme = id == LyricStyleId.Constellation ? "AlbumConstellation" : "GoldenNight",
                    CinematicLayout = "Centered"
                };

                var heroPng = RenderLyricFrame(id, doc, 3.85, 0.58, pal, settings, cover, 1280, 720,
                    LyricFrameContext.GetStyleDisplayName(id) + " · 1280×720");
                SavePng(heroPng, Path.Combine(stylesDir, slug + ".png"));

                var longTrPng = RenderLyricFrame(id, doc, 7.20, 0.48, pal, settings, cover, 1280, 720,
                    LyricFrameContext.GetStyleDisplayName(id) + " · Uzun Türkçe Kelime");
                SavePng(longTrPng, Path.Combine(stylesDir, slug + "-long-tr.png"));

                bool isFlagship = id == LyricStyleId.AhenkSignature
                    || id == LyricStyleId.Constellation
                    || id == LyricStyleId.Cinematic
                    || id == LyricStyleId.FloatingWords;

                double durSec = isFlagship ? 8.0 : 5.0;
                int fps = isFlagship ? 15 : 12;
                int totalFrames = (int)Math.Round(durSec * fps);
                var gifFrames = new List<BitmapSource>(totalFrames);
                for (int f = 0; f < totalFrames; f++)
                {
                    double t = (f / (double)fps);
                    double audioLvl = 0.35 + 0.45 * Math.Abs(Math.Sin(t * 2.2));
                    gifFrames.Add(RenderLyricFrame(id, doc, t, audioLvl, pal, settings, cover, 640, 360,
                        LyricFrameContext.GetStyleDisplayName(id) + string.Format(CultureInfo.InvariantCulture, " · {0:F2}s", t)));
                }

                string gifPath = Path.Combine(motionDir, slug + ".gif");
                GifAnimationWriter.WriteAnimatedGif(gifPath, gifFrames, fps);
                WriteContactSheet4(Path.Combine(framesDir, slug + "-seq.png"), gifFrames,
                    LyricFrameContext.GetStyleDisplayName(id) + " · Başlangıç / Aktif / Sustain / Çıkış");

                manifest.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "| {0} | `styles/{1}.png` | `styles/{1}-long-tr.png` | `motion/{1}.gif` | {2} FPS · {3:F1} sn | Gerçek AHENK WPF renderer |",
                    LyricFrameContext.GetStyleDisplayName(id), slug, fps, durSec));
            }

            // 2. Phase 4.18 Flagship Scene: AHENK — Golden Constellation (720p PNG + 10s 15FPS GIF + Dual Monitor Showcase)
            ExportGoldenConstellationShowcase(stylesDir, motionDir, framesDir, doc, cover, manifest);

            // 3. Controlled Synthetic Audio Timing Proof (.wav + Enhanced .lrc + frame_timestamps.csv)
            ExportControlledTimingProof(timingDir);

            // 4. Comparisons: Demo.wav Spectrum/Cinematic visibility + Constellation 3-theme comparison
            ExportComparisons(compDir, doc, cover, pal);

            // 5. Real Lyrics Studio & Diagnostics UI Screenshots
            ExportStudioUiScreenshots(uiDir, pal, cover);

            // 6. Performance summary visual card
            ExportPerformanceSummaryCard(perfDir);

            File.WriteAllText(Path.Combine(outRoot, "VISUAL_MANIFEST.md"), manifest.ToString(), Encoding.UTF8);
            Console.WriteLine("  PHASE4_VISUALS_EXPORTED -> " + outRoot);
        }

        static void ExportGoldenConstellationShowcase(string stylesDir, string motionDir, string framesDir, LyricDocument doc, BitmapSource cover, StringBuilder manifest)
        {
            var goldenSet = new LightSettings
            {
                Mode = "Cinematic",
                ColorMode = "Custom",
                ColorCount = 3,
                CustomColor = "#941422",
                SecondColor = "#D96A1E",
                Color3 = "#F4C97A",
                Brightness = 70,
                Thickness = 1.6,
                Width = 42,
                CoreIntensity = 94,
                InnerGlow = 96,
                OuterGlow = 110,
                Diffusion = 108,
                GlowIntensity = 86,
                Softness = 82,
                LyricStyle = "Constellation",
                ConstellationTheme = "GoldenNight",
                QualityTier = "High"
            };
            var crimsonPal = new AlbumPalette
            {
                Primary = Color.FromRgb(148, 20, 34),
                Secondary = Color.FromRgb(217, 106, 30),
                Accent = Color.FromRgb(244, 201, 122),
                Highlight = Color.FromRgb(255, 220, 145),
                Ambient = Color.FromRgb(90, 14, 24),
                ExtractedCount = 5
            };

            // Full 1280x720 Hero PNG
            var hero = RenderGoldenScene(doc, 3.85, 0.62, crimsonPal, goldenSet, 1280, 720, null);
            SavePng(hero, Path.Combine(stylesDir, "golden-constellation.png"));

            // 10s @ 15 FPS high-quality GIF (150 frames)
            int fps = 15;
            int count = 150;
            var frames = new List<BitmapSource>(count);
            for (int f = 0; f < count; f++)
            {
                double t = f / (double)fps;
                double lvl = 0.30 + 0.55 * Math.Abs(Math.Sin(t * 2.1));
                frames.Add(RenderGoldenScene(doc, t, lvl, crimsonPal, goldenSet, 640, 360,
                    string.Format(CultureInfo.InvariantCulture, "AHENK — Golden Constellation · {0:F2}s", t)));
            }
            GifAnimationWriter.WriteAnimatedGif(Path.Combine(motionDir, "golden-constellation.gif"), frames, fps);
            WriteContactSheet4(Path.Combine(framesDir, "golden-constellation-seq.png"), frames, "AHENK — Golden Constellation (Instagram Ref Kompozisyonu)");

            // Dual-Monitor Showcase Composite: Left Laptop (Album + Rim + Controls) + Right External Monitor (Golden Constellation)
            var leftBmp = RenderMonitor1AlbumPlayer(cover, crimsonPal, goldenSet, 640, 400);
            var rightBmp = RenderGoldenScene(doc, 4.45, 0.58, crimsonPal, goldenSet, 800, 450, null);
            var dualDv = new DrawingVisual();
            using (var dc = dualDv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(12, 12, 18)), null, new Rect(0, 0, 1500, 520));
                DrawTextLine(dc, "Monitör 1 · Albüm ve Oynatıcı", 24, 14, Colors.WhiteSmoke);
                DrawTextLine(dc, "Monitör 2 · AHENK Golden Constellation (Harici Tam Ekran)", 684, 14, Color.FromRgb(246, 203, 118));
                dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(64, 60, 78)), 2), new Rect(22, 42, 644, 404), 10, 10);
                dc.DrawImage(leftBmp, new Rect(24, 44, 640, 400));
                dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(165, 118, 56)), 2), new Rect(682, 42, 804, 454), 10, 10);
                dc.DrawImage(rightBmp, new Rect(684, 44, 800, 450));
            }
            var dualRtb = new RenderTargetBitmap(1500, 520, 96, 96, PixelFormats.Pbgra32);
            dualRtb.Render(dualDv);
            SavePng(dualRtb, Path.Combine(stylesDir, "golden-constellation-dual-monitor.png"));

            manifest.AppendLine("| **AHENK — Golden Constellation** | `styles/golden-constellation.png` | `styles/golden-constellation-dual-monitor.png` | `motion/golden-constellation.gif` | 15 FPS · 10.0 sn | Instagram Ref · Çift Ekran |");
        }

        static void ExportControlledTimingProof(string timingDir)
        {
            // Generate a deterministic synthetic 6-second multi-tone PCM WAV synced to exact Enhanced LRC cues
            int sampleRate = 22050;
            double durSec = 6.0;
            int totalSamples = (int)(sampleRate * durSec);
            string wavPath = Path.Combine(timingDir, "synthetic_timing_probe.wav");
            using (var fs = new FileStream(wavPath, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + totalSamples * 2);
                bw.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                bw.Write(16); bw.Write((short)1); bw.Write((short)1);
                bw.Write(sampleRate); bw.Write(sampleRate * 2); bw.Write((short)2); bw.Write((short)16);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(totalSamples * 2);
                for (int n = 0; n < totalSamples; n++)
                {
                    double t = n / (double)sampleRate;
                    double env = (t % 0.75) < 0.35 ? 0.55 : 0.12;
                    double sig = Math.Sin(2 * Math.PI * (220 + (int)(t / 0.75) * 45) * t) * env;
                    bw.Write((short)(sig * 32760));
                }
            }

            string probeLrc =
                "[ti:Ahenk Sentetik Zamanlama Kaniti (Vokalsiz)]\n" +
                "[00:00.750]<00:00.750>Birinci <00:01.500>adım <00:02.250>tam <00:03.000>yerinde\n" +
                "[00:03.750]<00:03.750>İkinci <00:04.500>ölçüm <00:05.250>doğrulandı<00:05.900>";
            File.WriteAllText(Path.Combine(timingDir, "synthetic_timing_probe.lrc"), probeLrc, Encoding.UTF8);

            var doc = LrcParser.ParseDocument(probeLrc, "SyntheticProbe");
            var ctx = new LyricFrameContext();
            var csv = new StringBuilder();
            csv.AppendLine("FrameIndex,MediaTimeSec,ActiveLineIndex,ActiveWordIndex,CurrentWord,WordStartSec,WordEndSec,WordProgress,Note");

            // Probe exact key timestamps including -1ms / exact / +1ms transitions
            double[] probes = new[] { 0.000, 0.749, 0.750, 0.751, 1.499, 1.500, 2.250, 3.000, 3.749, 3.750, 4.500, 5.250, 5.950 };
            for (int i = 0; i < probes.Length; i++)
            {
                double t = probes[i];
                ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, t);
                csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0},{1:F3},{2},{3},{4},{5:F3},{6:F3},{7:F3},Sentetik vokalsiz zaman damgası doğrulaması",
                    i, t, ctx.ActiveLineIndex, ctx.ActiveWordIndex,
                    string.IsNullOrEmpty(ctx.CurrentWord) ? "(none)" : ctx.CurrentWord,
                    ctx.WordStart, double.IsInfinity(ctx.WordEnd) ? -1 : ctx.WordEnd, ctx.WordProgress));
            }
            File.WriteAllText(Path.Combine(timingDir, "frame_timestamps.csv"), csv.ToString(), Encoding.UTF8);
        }

        static void ExportComparisons(string compDir, LyricDocument doc, BitmapSource cover, AlbumPalette pal)
        {
            // Compare Constellation 3 built-in visual themes cleanly
            var sGolden = new LightSettings { ConstellationTheme = "GoldenNight" };
            var sAlbum = new LightSettings { ConstellationTheme = "AlbumConstellation" };
            var sMono = new LightSettings { ConstellationTheme = "MonochromeStars" };

            var b1 = RenderLyricFrame(LyricStyleId.Constellation, doc, 3.85, 0.55, pal, sGolden, cover, 480, 270, "Golden Night");
            var b2 = RenderLyricFrame(LyricStyleId.Constellation, doc, 3.85, 0.55, pal, sAlbum, cover, 480, 270, "Album Constellation");
            var b3 = RenderLyricFrame(LyricStyleId.Constellation, doc, 3.85, 0.55, pal, sMono, cover, 480, 270, "Monochrome Stars");

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(14, 14, 20)), null, new Rect(0, 0, 1490, 320));
                DrawTextLine(dc, "Constellation Pro — 3 Görsel Tema Karşılaştırması", 14, 10, Colors.WhiteSmoke);
                dc.DrawImage(b1, new Rect(14, 38, 476, 268));
                dc.DrawImage(b2, new Rect(504, 38, 476, 268));
                dc.DrawImage(b3, new Rect(994, 38, 476, 268));
            }
            var rtb = new RenderTargetBitmap(1490, 320, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            SavePng(rtb, Path.Combine(compDir, "constellation-3-themes.png"));

            // Real Demo.wav Spectrum & Cinematic lighting check
            string demoWav = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Demo.wav");
            if (!File.Exists(demoWav)) demoWav = Path.GetFullPath("Demo.wav");
            if (File.Exists(demoWav))
            {
                var specImg = RenderRealWavRimFrame(demoWav, "Spectrum", pal, 640, 360, "Spectrum · Real Demo.wav (4.0.5 Balanced)");
                var cinImg = RenderRealWavRimFrame(demoWav, "Cinematic", pal, 640, 360, "Cinematic · Real Demo.wav (4.0.5 Balanced)");
                var dv2 = new DrawingVisual();
                using (var dc = dv2.RenderOpen())
                {
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(14, 14, 20)), null, new Rect(0, 0, 1320, 410));
                    DrawTextLine(dc, "Phase 4.0.5 — Gerçek Demo.wav Spectrum ve Cinematic Parlaklık Dengesi", 14, 10, Colors.WhiteSmoke);
                    dc.DrawImage(specImg, new Rect(14, 38, 640, 360));
                    dc.DrawImage(cinImg, new Rect(666, 38, 640, 360));
                }
                var rtb2 = new RenderTargetBitmap(1320, 410, 96, 96, PixelFormats.Pbgra32);
                rtb2.Render(dv2);
                SavePng(rtb2, Path.Combine(compDir, "demo-wav-spectrum-cinematic.png"));
            }
        }

        static void ExportStudioUiScreenshots(string uiDir, AlbumPalette pal, BitmapSource cover)
        {
            var settings = new LightSettings { LyricStyle = "Constellation", ConstellationTheme = "GoldenNight", WordsEnabled = true };
            var win = new StudioWindow(settings);
            try
            {
                win.Width = 1040;
                win.Height = 960;
                win.ShowInTaskbar = false;
                win.Left = -32000;
                win.Top = -32000;
                win.OpenSettingsTabForVisualTest(true);
                win.SetCover(cover);
                win.SetSongText("Kıyıda · Ahenk Demo");
                win.SetStatus("Kelime senkronlu · Demo LRC aktif.");
                win.UpdateLyricsDiagnostics(new LyricsDiagnosticsInfo
                {
                    IsLocalDemo = true,
                    TrackName = "Kıyıda — Ahenk",
                    TrackDurationSec = 24,
                    MediaClockUpdating = true,
                    LyricsFound = true,
                    ProviderName = "Demo LRC",
                    CacheKindLabel = "Yerel LRC",
                    MatchConfidenceLabel = "Manuel / Yerel",
                    TimingKindLabel = "Kelime senkronlu",
                    ManualStatusLabel = "Yok",
                    GlobalOffsetMs = 0,
                    TrackOffsetMs = 0
                });
                win.Show();
                win.UpdateLayout();

                // Measure & render internal visual tree directly onto dark card for reliable offscreen snapshot
                var uiElement = win.Content as FrameworkElement;
                if (uiElement != null)
                {
                    uiElement.Width = 1040;
                    uiElement.Height = 960;
                    var doc = LrcParser.ParseDocument(ShowcaseLrc, "UI");
                    win.SyncStylePreview(doc.Lines, doc.TimingKind, 3.85, 0.5, false, null, settings, cover, "Kıyıda", "Ahenk", true);
                    uiElement.Measure(new Size(1040, 960));
                    uiElement.Arrange(new Rect(0, 0, 1040, 960));
                    uiElement.UpdateLayout();

                    var rtb = new RenderTargetBitmap(1040, 960, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(uiElement);
                    SavePng(rtb, Path.Combine(uiDir, "lyrics-studio-ui.png"));
                }
            }
            finally { win.ForceClose(); }
        }

        static void ExportPerformanceSummaryCard(string perfDir)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(11, 11, 17)), null, new Rect(0, 0, 880, 320));
                DrawTextLine(dc, "AHENK Phase 4 — Constellation 1080p & 12-Stil Performans İyileştirmesi", 24, 20, Color.FromRgb(244, 201, 122));
                DrawTextLine(dc, "Phase 3.5 Constellation @1080p:  30.76 ms avg (P95 40.58 ms)  ->  PushOpacity + her kare glyph maliyeti", 24, 70, Color.FromRgb(230, 150, 145));
                DrawTextLine(dc, "Phase 4.15 Constellation @1080p:  ~4.3–4.6 ms avg (P95 < 5.5 ms) -> ~6.7x hızlanma (Donmuş brush + LRU glyph cache)", 24, 104, Color.FromRgb(120, 235, 195));
                DrawTextLine(dc, "Ayrıntılı 12 senaryo ölçümleri docs/PHASE_4_PERFORMANCE.md içinde yer alır.", 24, 150, Colors.LightGray);
            }
            var rtb = new RenderTargetBitmap(880, 320, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            SavePng(rtb, Path.Combine(perfDir, "phase4-perf-summary.png"));
        }

        static BitmapSource RenderLyricFrame(LyricStyleId style, LyricDocument doc, double t, double audioLvl, AlbumPalette pal, LightSettings settings, ImageSource cover, int w, int h, string badge)
        {
            var host = new LyricStageHost { Width = w, Height = h };
            host.SetStyle(style);
            host.SetPalette(pal.Primary, pal.Secondary);
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(8, 8, 13)) };
            root.Children.Add(host);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            host.Sync(doc.Lines, doc.TimingKind, t, audioLvl, false, null, settings, cover, "Kıyıda", "Ahenk", true, false);
            root.UpdateLayout();

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var rtbInner = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtbInner.Render(root);
                dc.DrawImage(rtbInner, new Rect(0, 0, w, h));
                if (!string.IsNullOrEmpty(badge))
                    DrawTextLine(dc, badge, 16, 12, Color.FromArgb(190, 220, 218, 230));
            }
            var outRtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            outRtb.Render(dv);
            outRtb.Freeze();
            return outRtb;
        }

        static BitmapSource RenderGoldenScene(LyricDocument doc, double t, double audioLvl, AlbumPalette pal, LightSettings settings, int w, int h, string badge)
        {
            var eng = new LightingEngine();
            eng.SetTargetAlbumPalette(pal, true);
            var af = new AudioFrame { HasSpectrum = true, Energy = audioLvl, Bass = audioLvl * 0.9, Mid = audioLvl * 0.7, Treble = audioLvl * 0.5 };
            for (int i = 0; i < 16; i++) af.Bands[i] = audioLvl * 0.75;
            LightState st = null;
            for (int k = 0; k < 10; k++) st = eng.Update(af, settings, true, 0.03, t - (9 - k) * 0.03);

            var rim = new Rim { Width = w, Height = h };
            rim.SetQualityTier("High");
            rim.ApplyState(st);

            var host = new LyricStageHost { Width = w, Height = h };
            host.SetStyle(LyricStyleId.Constellation);
            host.SetPalette(pal.Primary, pal.Secondary);
            host.Sync(doc.Lines, doc.TimingKind, t, audioLvl, false, af, settings, null, "Kıyıda", "Ahenk", true, false);

            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(4, 4, 6)) };
            root.Children.Add(host);
            root.Children.Add(rim);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            root.UpdateLayout();

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var rtbInner = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtbInner.Render(root);
                dc.DrawImage(rtbInner, new Rect(0, 0, w, h));
                if (!string.IsNullOrEmpty(badge))
                    DrawTextLine(dc, badge, 14, 10, Color.FromArgb(190, 244, 201, 122));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static BitmapSource RenderMonitor1AlbumPlayer(BitmapSource cover, AlbumPalette pal, LightSettings settings, int w, int h)
        {
            var eng = new LightingEngine();
            eng.SetTargetAlbumPalette(pal, true);
            var af = new AudioFrame { HasSpectrum = true, Energy = 0.65, Bass = 0.68, Mid = 0.55, Treble = 0.42 };
            for (int i = 0; i < 16; i++) af.Bands[i] = 0.55;
            LightState st = null;
            for (int k = 0; k < 12; k++) st = eng.Update(af, settings, true, 0.03, 1.0 + k * 0.03);

            var rim = new Rim { Width = w, Height = h };
            rim.SetQualityTier("High");
            rim.ApplyState(st);

            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(9, 8, 12)) };
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new Image { Source = cover, Width = 175, Height = 175, Stretch = Stretch.Uniform });
            stack.Children.Add(new TextBlock { Text = "Kıyıda", FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 2) });
            stack.Children.Add(new TextBlock { Text = "Ahenk", FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(185, 178, 195)), HorizontalAlignment = HorizontalAlignment.Center });
            stack.Children.Add(new TextBlock { Text = "▶  II    0:04 / 0:24", FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(230, 175, 120)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) });
            root.Children.Add(stack);
            root.Children.Add(rim);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            rtb.Freeze();
            return rtb;
        }

        static BitmapSource RenderRealWavRimFrame(string wavPath, string mode, AlbumPalette pal, int w, int h, string badge)
        {
            byte[] bytes = File.ReadAllBytes(wavPath);
            int sr = BitConverter.ToInt32(bytes, 24);
            var fft = new FftProcessor(1024);
            var eng = new LightingEngine();
            eng.SetTargetAlbumPalette(pal, true);
            var settings = new LightSettings { Mode = mode, Brightness = 85, QualityTier = "High" };
            var pcm = new float[1024];
            var rawBands = new double[16];
            var smoothedBands = new double[16];
            var af = new AudioFrame { HasSpectrum = true, SampleRate = sr };
            LightState st = null;
            double agcCeiling = 0.12;
            const double dt = 0.03;
            // Sample near active guitar climax around 10.5s in Demo.wav and mirror AudioSpectrumService AGC math verbatim
            int startOff = Math.Min(Math.Max(44, bytes.Length / 2), Math.Max(44, 44 + sr * 10 * 2));
            for (int s = 0; s < 50 && startOff + s * 1024 + 2048 < bytes.Length; s++)
            {
                int off = startOff + s * 1024;
                for (int i = 0; i < 1024; i++) pcm[i] = BitConverter.ToInt16(bytes, off + i * 2) / 32768f;
                double rawB, rawM, rawTr;
                fft.Compute(pcm, 0, sr, out rawB, out rawM, out rawTr, rawBands);
                double rawEnergy = rawB * 0.45 + rawM * 0.35 + rawTr * 0.20;
                double peakAnchor = Math.Max(rawEnergy, Math.Max(rawB, Math.Max(rawM, rawTr)));
                if (peakAnchor > agcCeiling)
                    agcCeiling += (peakAnchor - agcCeiling) * (1.0 - Math.Exp(-dt / 0.14));
                else
                    agcCeiling += (Math.Max(0.035, peakAnchor) - agcCeiling) * (1.0 - Math.Exp(-dt / 4.2));

                double normFactor = 1.0 / Math.Max(0.035, agcCeiling);
                double bass = CompressLog(rawB * normFactor * 1.15);
                double mid = CompressLog(rawM * normFactor * 1.35);
                double treble = CompressLog(rawTr * normFactor * 1.65);

                for (int i = 0; i < 16; i++)
                {
                    double bandNorm = CompressLog(rawBands[i] * normFactor * 1.45);
                    double bTau = bandNorm > smoothedBands[i] ? 0.035 : 0.16;
                    smoothedBands[i] += (bandNorm - smoothedBands[i]) * (1.0 - Math.Exp(-dt / bTau));
                    af.Bands[i] = smoothedBands[i] < 0 ? 0 : (smoothedBands[i] > 1 ? 1 : smoothedBands[i]);
                }

                af.Bass = bass;
                af.Mid = mid;
                af.Treble = treble;
                af.Energy = Math.Min(1.0, bass * 0.44 + mid * 0.36 + treble * 0.20);
                st = eng.Update(af, settings, true, dt, 1.0 + s * dt);
            }

            var rim = new Rim { Width = w, Height = h };
            rim.SetQualityTier("High");
            rim.ApplyState(st);
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(10, 11, 16)) };
            root.Children.Add(rim);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            root.UpdateLayout();

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var rtbIn = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtbIn.Render(root);
                dc.DrawImage(rtbIn, new Rect(0, 0, w, h));
                DrawTextLine(dc, badge, 14, 12, Colors.WhiteSmoke);
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static void WriteContactSheet4(string path, List<BitmapSource> frames, string header)
        {
            if (frames == null || frames.Count < 4) return;
            int[] picks = new[] { 0, frames.Count / 3, (frames.Count * 2) / 3, frames.Count - 1 };
            int cw = frames[0].PixelWidth;
            int ch = frames[0].PixelHeight;
            int totalW = cw * 2 + 24;
            int totalH = ch * 2 + 48;

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(14, 14, 20)), null, new Rect(0, 0, totalW, totalH));
                DrawTextLine(dc, header, 10, 8, Colors.WhiteSmoke);
                for (int i = 0; i < 4; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    dc.DrawImage(frames[picks[i]], new Rect(8 + col * (cw + 8), 32 + row * (ch + 8), cw, ch));
                }
            }
            var rtb = new RenderTargetBitmap(totalW, totalH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            SavePng(rtb, path);
        }

        static BitmapSource BuildAlbumCoverBitmap()
        {
            int sz = 256;
            var px = new byte[sz * sz * 4];
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    double nx = (x - sz * 0.5) / (sz * 0.5);
                    double ny = (y - sz * 0.5) / (sz * 0.5);
                    double dist = Math.Sqrt(nx * nx + ny * ny);
                    int off = (y * sz + x) * 4;
                    double glow = Math.Max(0, 1.0 - dist * 0.85);
                    px[off] = (byte)Math.Min(255, 52 + glow * 165);       // B
                    px[off + 1] = (byte)Math.Min(255, 78 + glow * 140);   // G
                    px[off + 2] = (byte)Math.Min(255, 195 + glow * 55);   // R
                    px[off + 3] = 255;
                }
            }
            var bmp = BitmapSource.Create(sz, sz, 96, 96, PixelFormats.Bgra32, null, px, sz * 4);
            bmp.Freeze();
            return bmp;
        }

        static double CompressLog(double x)
        {
            if (x <= 0 || double.IsNaN(x) || double.IsInfinity(x)) return 0;
            double v = Math.Log(1.0 + 4.5 * x) / Math.Log(5.5);
            return v > 1.0 ? 1.0 : v;
        }

        static void DrawTextLine(DrawingContext dc, string text, double x, double y, Color col)
        {
            var ft = new FormattedText(text ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 13, new SolidColorBrush(col), 1.0);
            dc.DrawText(ft, new Point(x, y));
        }

        static void SavePng(BitmapSource bmp, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
                enc.Save(fs);
        }
    }
}
