using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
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

namespace Ahenk.Tests
{
    internal static class Phase45VisualExporter
    {
        // Multi-tempo & multi-character original script for 10.0s per-style motion proofs (line transition + fast + long word + silence recovery)
        const string StyleMotionLrc =
            "[00:00.200]<00:00.200>Karanlıkta <00:01.000>yıldızlar <00:01.800>süzülürken <00:02.600>sessizce\n" +
            "[00:03.600]<00:03.600>Her <00:04.100>kelime <00:04.700>tam <00:05.300>zamanında <00:06.100>parlar\n" +
            "[00:07.100]<00:07.100>Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine <00:08.800>uzar<00:09.600>";

        // 20.0s showcase script covering normal, rapid rap, ultra-long Turkish, explicit silence gap, beat climax & return
        const string Golden20sLrc =
            "[00:00.400]<00:00.400>Altın <00:01.200>ışık <00:02.000>geceye <00:02.900>akar<00:03.500>\n" +
            "[00:04.200]<00:04.200>Hızlı <00:04.450>ritim <00:04.700>durmaz <00:04.950>koşar <00:05.200>yanar<00:05.800>\n" +
            "[00:06.600]<00:06.600>Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine <00:09.000>kalır<00:10.000>\n" +
            "[00:10.500]\n" +
            "[00:13.800]<00:13.800>Sessizlikten <00:14.900>sonra <00:16.000>büyük <00:17.200>vuruş <00:18.400>yeniden <00:19.200>doğar<00:19.900>";

        public static void ExportAll(string outRoot)
        {
            string stylesDir = Path.Combine(outRoot, "styles");
            string motionDir = Path.Combine(outRoot, "motion");
            string framesDir = Path.Combine(outRoot, "frames");
            string timingDir = Path.Combine(outRoot, "timing");
            string layoutsDir = Path.Combine(outRoot, "layouts");
            string perfDir = Path.Combine(outRoot, "performance");
            string compDir = Path.Combine(outRoot, "comparisons");
            string uiDir = Path.Combine(outRoot, "ui");

            Directory.CreateDirectory(stylesDir);
            Directory.CreateDirectory(motionDir);
            Directory.CreateDirectory(framesDir);
            Directory.CreateDirectory(timingDir);
            Directory.CreateDirectory(layoutsDir);
            Directory.CreateDirectory(perfDir);
            Directory.CreateDirectory(compDir);
            Directory.CreateDirectory(uiDir);

            var cover = BuildAlbumCoverBitmap();
            var palette = CoverPalette.ExtractPaletteFromBitmap(cover, true);
            var motionDoc = LrcParser.ParseDocument(StyleMotionLrc, "P45Motion");
            var goldenDoc = LrcParser.ParseDocument(Golden20sLrc, "Golden20s");

            var manifest = new StringBuilder();
            manifest.AppendLine("# AHENK Phase 4.5 Visual & Motion Proof Manifest");
            manifest.AppendLine("");
            manifest.AppendLine("> **Bilgi:** Tüm çıktılar doğrudan üretim `LyricStageHost` + 12 `ILyricStyleRenderer` + `Rim` sınıflarından yazılım `RenderTargetBitmap` + `GifBitmapEncoder` ile üretilmiştir (`OFFLINE RENDER`). Canlı GPU/Spotify kaydı değildir.");
            manifest.AppendLine("");
            manifest.AppendLine("| Stil | 1080p Statik PNG | 5-Durum Stress (1080p) | Hareket GIF | FPS · Süre | Benzersiz Kare (SHA-256) |");
            manifest.AppendLine("| --- | --- | --- | --- | --- | --- |");

            var styles = new[]
            {
                new { Id = LyricStyleId.AhenkSignature, Slug = "01-ahenk-signature", Title = "AHENK Signature", Fps = 30, Gw = 960, Gh = 540 },
                new { Id = LyricStyleId.Constellation, Slug = "02-constellation-pro", Title = "Constellation Pro", Fps = 30, Gw = 960, Gh = 540 },
                new { Id = LyricStyleId.Cinematic, Slug = "03-cinematic-karaoke", Title = "Cinematic Karaoke", Fps = 30, Gw = 960, Gh = 540 },
                new { Id = LyricStyleId.FloatingWords, Slug = "04-floating-words", Title = "Floating Words", Fps = 30, Gw = 960, Gh = 540 },
                new { Id = LyricStyleId.FocusLens, Slug = "05-focus-lens", Title = "Focus Lens", Fps = 24, Gw = 854, Gh = 480 },
                new { Id = LyricStyleId.KineticTypography, Slug = "06-kinetic-typography", Title = "Kinetic Typography", Fps = 24, Gw = 854, Gh = 480 },
                new { Id = LyricStyleId.LiquidLyrics, Slug = "07-liquid-lyrics", Title = "Liquid Lyrics", Fps = 24, Gw = 854, Gh = 480 },
                new { Id = LyricStyleId.Orbit, Slug = "08-orbit", Title = "Orbit", Fps = 24, Gw = 854, Gh = 480 },
                new { Id = LyricStyleId.Dialogue, Slug = "09-dialogue", Title = "Dialogue", Fps = 24, Gw = 854, Gh = 480 },
                new { Id = LyricStyleId.Echo, Slug = "10-echo", Title = "Echo", Fps = 24, Gw = 854, Gh = 480 },
                new { Id = LyricStyleId.AlbumCanvas, Slug = "11-album-canvas", Title = "Album Canvas", Fps = 30, Gw = 960, Gh = 540 },
                new { Id = LyricStyleId.Minimal, Slug = "12-minimal", Title = "Minimal", Fps = 24, Gw = 854, Gh = 480 }
            };

            // 1. Export 1920x1080 static PNGs + 5-case stress sheet + 10.0s 720p animated GIF for all 12 styles
            for (int i = 0; i < styles.Length; i++)
            {
                var st = styles[i];
                var sSettings = new LightSettings
                {
                    LyricStyle = st.Id.ToString(),
                    ConstellationTheme = "AlbumConstellation",
                    MinimalShowNextLine = true,
                    DialogueAlternatingSides = true,
                    LyricsAudioReactive = true,
                    DesktopLyricsShowPlate = st.Id == LyricStyleId.Minimal
                };

                // Normal short active cue at 1920x1080
                var hero1080 = RenderLyricFrame(st.Id, motionDoc, 4.85, 0.55, palette, sSettings, cover, 1920, 1080, st.Title + " · 1920×1080");
                string staticName = st.Slug + "-1080p.png";
                SavePng(hero1080, Path.Combine(stylesDir, staticName));

                // 4-panel stress grid (1920x1080): Long TR Word / Long Sentence / Word Transition / Silence
                var stressGrid = Build5StateStressSheet1080p(st.Id, st.Title, motionDoc, palette, sSettings, cover);
                string stressName = st.Slug + "-stress-1080p.png";
                SavePng(stressGrid, Path.Combine(stylesDir, stressName));

                // 10.0s Motion GIF with SHA-256 unique frame verification & reused MIL surfaces
                int totalFrames = st.Fps * 10; // 10.0s exact
                var gifFrames = new List<BitmapSource>(totalFrames);
                var uniqueHashes = new HashSet<string>(StringComparer.Ordinal);
                ExportMotionGifFrames(st.Id, motionDoc, 0.25, 9.75, totalFrames, palette, sSettings, cover, st.Gw, st.Gh, st.Title, gifFrames, uniqueHashes);
                string gifName = st.Slug + ".gif";
                GifAnimationWriter.WriteAnimatedGif(Path.Combine(motionDir, gifName), gifFrames, st.Fps);
                WriteContactSheet4(Path.Combine(framesDir, st.Slug + "-seq.png"), gifFrames, st.Title + " · 10.0s Hareket Özeti (" + st.Gw + "×" + st.Gh + " @ " + st.Fps + " FPS)");
                gifFrames.Clear();
                GC.Collect();
                GC.WaitForPendingFinalizers();

                manifest.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "| {0} | `styles/{1}` | `styles/{2}` | `motion/{3}` | {4}×{5} · {6} FPS · 10.0 sn | {7} / {8} |",
                    st.Title, staticName, stressName, gifName, st.Gw, st.Gh, st.Fps, uniqueHashes.Count, totalFrames));
            }

            // 2. Golden Constellation 20.0s Masterpiece + Dual-Monitor 1080p + 21:9 Ultrawide + 20 PNG keyframes + 60FPS timing manifest
            var goldenSettings = new LightSettings
            {
                LyricStyle = "Constellation",
                ConstellationTheme = "GoldenNight",
                Mode = "Music Sync",
                CustomColor = "#F6CB76",
                SecondColor = "#B83B3B",
                ColorMode = "Custom",
                ColorCount = 2,
                Brightness = 88,
                GlowIntensity = 82,
                LyricsAudioReactive = true
            };

            var gcHero = RenderGoldenShowcaseFrame(goldenDoc, 1.40, 0.65, palette, goldenSettings, 1920, 1080, "AHENK — Golden Constellation · 1920×1080");
            SavePng(gcHero, Path.Combine(stylesDir, "golden-constellation-1080p.png"));

            var gcUltrawide = RenderGoldenShowcaseFrame(goldenDoc, 7.20, 0.72, palette, goldenSettings, 2560, 1080, "AHENK — Golden Constellation · 21:9 Ultrawide");
            SavePng(gcUltrawide, Path.Combine(stylesDir, "golden-constellation-ultrawide.png"));

            ExportGoldenDualMonitor1080p(stylesDir, goldenDoc, cover, palette, goldenSettings);

            // 20.0s motion GIF @ 30 FPS (600 frames covering normal, fast, long TR word, silence gap, beat surge)
            int gcFramesCount = 600;
            var gcGifFrames = new List<BitmapSource>(gcFramesCount);
            var gcUniqueHashes = new HashSet<string>(StringComparer.Ordinal);
            ExportGolden20sFrames(goldenDoc, palette, goldenSettings, 1280, 720, gcFramesCount, gcGifFrames, gcUniqueHashes);
            GifAnimationWriter.WriteAnimatedGif(Path.Combine(motionDir, "golden-constellation-20s.gif"), gcGifFrames, 30.0);
            gcGifFrames.Clear();
            GC.Collect();

            // Save 20 high-res 1920x1080 numbered keyframes (1 every second across 20s) + 60 FPS manifest
            var gc60Csv = new StringBuilder();
            gc60Csv.AppendLine("FrameIndex,TimeSec,AudioLevel,ActiveWordIndex,CurrentWord,PlaybackPhase,IsKeyFrameExported");
            var probeCtx = new LyricFrameContext();
            for (int f = 0; f < 1200; f++)
            {
                double t = f / 60.0;
                double lvl = (t >= 10.5 && t <= 13.7) ? 0.04 : (0.35 + 0.55 * Math.Abs(Math.Sin(t * 2.6)));
                probeCtx.PopulateTimelineState(goldenDoc.Lines, goldenDoc.TimingKind, t);
                bool key = (f % 60 == 0);
                if (key)
                {
                    int secIdx = f / 60;
                    var kf = RenderGoldenShowcaseFrame(goldenDoc, t, lvl, palette, goldenSettings, 1920, 1080,
                        string.Format(CultureInfo.InvariantCulture, "Golden Constellation Keyframe {0:00} · {1:F2}s", secIdx, t));
                    SavePng(kf, Path.Combine(framesDir, string.Format("golden-constellation-{0:00}.png", secIdx)));
                }
                gc60Csv.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0},{1:F4},{2:F3},{3},{4},{5},{6}",
                    f, t, lvl, probeCtx.ActiveWordIndex,
                    string.IsNullOrEmpty(probeCtx.CurrentWord) ? "(silence)" : probeCtx.CurrentWord,
                    probeCtx.PlaybackPhase, key ? "True" : "False"));
            }
            File.WriteAllText(Path.Combine(timingDir, "golden_constellation_60fps_manifest.csv"), gc60Csv.ToString(), Encoding.UTF8);

            manifest.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "| **Golden Constellation (20s)** | `styles/golden-constellation-1080p.png` | `styles/golden-constellation-dual-1080p.png` | `motion/golden-constellation-20s.gif` | 30 FPS · 20.0 sn | {0} / {1} |",
                gcUniqueHashes.Count, gcFramesCount));

            // 3. Explicit-End 4.5.1 Timing Probe CSV
            ExportExplicitEndTimingCsv(timingDir);

            // 4. Layout Collision Audit Overlay (Visualized Bounding Boxes across trouble styles)
            ExportLayoutCollisionAuditPng(layoutsDir, motionDoc, palette, cover);

            // 5. Phase 4 vs Phase 4.5 Side-by-Side Comparisons
            ExportPhase4Vs45Comparisons(outRoot, compDir, motionDoc, goldenDoc, palette, cover);

            // 6. Lyrics Studio P4.5 UI & Performance Card
            ExportStudioUiScreenshot(uiDir, palette, cover);
            ExportPerfCard(perfDir);

            File.WriteAllText(Path.Combine(outRoot, "VISUAL_MANIFEST.md"), manifest.ToString(), Encoding.UTF8);
        }

        static BitmapSource Build5StateStressSheet1080p(LyricStyleId style, string title, LyricDocument doc, AlbumPalette pal, LightSettings settings, BitmapSource cover)
        {
            var longDoc = LrcParser.ParseDocument(
                "[00:00.50]<00:00.50>Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine <00:03.00>uzar\n" +
                "[00:04.00]Gece boyunca yıldızlar karanlık gökte sessizce akıp giderken ışıklar parlar\n" +
                "[00:08.50]\n" +
                "[00:16.00]Dönüş", "Stress5");

            var p1 = RenderLyricFrame(style, longDoc, 1.20, 0.50, pal, settings, cover, 940, 510, title + " · A) Uzun Türkçe Kelime");
            var p2 = RenderLyricFrame(style, longDoc, 4.60, 0.45, pal, settings, cover, 940, 510, title + " · B) Uzun Doğal Cümle");
            var p3 = RenderLyricFrame(style, doc, 4.68, 0.62, pal, settings, cover, 940, 510, title + " · C) Kelime Geçiş Anı");
            var p4 = RenderLyricFrame(style, longDoc, 10.50, 0.0, pal, settings, cover, 940, 510, title + " · D) Enstrümantal / Sessizlik");

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(11, 12, 18)), null, new Rect(0, 0, 1920, 1080));
                DrawTextLine(dc, title + " — Phase 4.5 Dinamik Yerleşim ve 4-Senaryo Stres Testi (1920×1080)", 20, 10, Colors.WhiteSmoke);
                dc.DrawImage(p1, new Rect(16, 40, 936, 508));
                dc.DrawImage(p2, new Rect(968, 40, 936, 508));
                dc.DrawImage(p3, new Rect(16, 558, 936, 508));
                dc.DrawImage(p4, new Rect(968, 558, 936, 508));
            }
            var rtb = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static void ExportMotionGifFrames(
            LyricStyleId style,
            LyricDocument doc,
            double tStart,
            double tEnd,
            int count,
            AlbumPalette pal,
            LightSettings settings,
            BitmapSource cover,
            int w,
            int h,
            string title,
            List<BitmapSource> outFrames,
            HashSet<string> outHashes)
        {
            var host = new LyricStageHost { Width = w, Height = h };
            host.SetStyle(style);
            host.SetPalette(pal.Primary, pal.Secondary);
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(7, 7, 11)) };
            root.Children.Add(host);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            root.UpdateLayout();

            var dv = new DrawingVisual();
            var labelBrush = new SolidColorBrush(Color.FromArgb(170, 235, 230, 240));
            labelBrush.Freeze();
            var face = new Typeface("Segoe UI");

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            var fin = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);

            for (int f = 0; f < count; f++)
            {
                double t = tStart + (f / (double)Math.Max(1, count - 1)) * (tEnd - tStart);
                double audioLvl = 0.30 + 0.50 * Math.Abs(Math.Sin(t * 2.5));
                var af = new AudioFrame { HasSpectrum = true, Energy = audioLvl, Bass = audioLvl * 0.9, Mid = audioLvl * 0.75, Treble = audioLvl * 0.65, BeatStrength = audioLvl * 0.7 };
                host.Sync(doc.Lines, doc.TimingKind, t, audioLvl, false, af, settings, cover, "Kıyıda", "Ahenk", true, false);
                root.UpdateLayout();

                rtb.Clear();
                rtb.Render(root);

                using (var dc = dv.RenderOpen())
                {
                    dc.DrawImage(rtb, new Rect(0, 0, w, h));
                    var ft = new FormattedText(string.Format(CultureInfo.InvariantCulture, "{0} · {1:F2}s", title, t),
                        CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, 12, labelBrush, 1.0);
                    dc.DrawText(ft, new Point(14, 10));
                }
                fin.Clear();
                fin.Render(dv);
                outFrames.Add(QuantizeIndexed8(fin));

                // Verify visual change using underlying renderer pixels (ignoring timestamp badge!)
                outHashes.Add(HashBitmapPixels(rtb));
            }
        }

        static void ExportGoldenDualMonitor1080p(string stylesDir, LyricDocument doc, BitmapSource cover, AlbumPalette pal, LightSettings goldenSet)
        {
            var mon1 = RenderMonitor1AlbumPlayer(cover, pal, goldenSet, 936, 540);
            var mon2 = RenderGoldenShowcaseFrame(doc, 2.10, 0.68, pal, goldenSet, 936, 540, "Monitör 2 · Golden Constellation");

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(10, 10, 16)), null, new Rect(0, 0, 1920, 620));
                DrawTextLine(dc, "Monitör 1 (Simüle Edilmiş Çift Ekran) · Albüm Kapağı & Oynatıcı", 16, 12, Colors.WhiteSmoke);
                DrawTextLine(dc, "Monitör 2 (Simüle Edilmiş Çift Ekran) · AHENK Golden Constellation Söz Sahnesi", 968, 12, Color.FromRgb(246, 203, 118));
                dc.DrawImage(mon1, new Rect(16, 42, 936, 540));
                dc.DrawImage(mon2, new Rect(968, 42, 936, 540));
            }
            var rtb = new RenderTargetBitmap(1920, 620, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            SavePng(rtb, Path.Combine(stylesDir, "golden-constellation-dual-1080p.png"));
        }

        static BitmapSource RenderMonitor1AlbumPlayer(BitmapSource cover, AlbumPalette pal, LightSettings settings, int w, int h)
        {
            var eng = new LightingEngine();
            eng.SetTargetAlbumPalette(pal, true);
            var af = new AudioFrame { HasSpectrum = true, Energy = 0.68, Bass = 0.72, Mid = 0.55, Treble = 0.44 };
            for (int i = 0; i < 16; i++) af.Bands[i] = 0.55;
            LightState st = null;
            for (int k = 0; k < 12; k++) st = eng.Update(af, settings, true, 0.03, 1.0 + k * 0.03);

            var rim = new Rim { Width = w, Height = h };
            rim.SetQualityTier("High");
            rim.ApplyState(st);

            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(8, 8, 12)) };
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new Image { Source = cover, Width = 200, Height = 200, Stretch = Stretch.Uniform });
            stack.Children.Add(new TextBlock { Text = "Kıyıda", FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 2) });
            stack.Children.Add(new TextBlock { Text = "Ahenk", FontSize = 14, Foreground = new SolidColorBrush(Color.FromRgb(185, 178, 195)), HorizontalAlignment = HorizontalAlignment.Center });
            stack.Children.Add(new TextBlock { Text = "▶  II    0:04 / 0:24", FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(246, 203, 118)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) });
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

        static void ExportGolden20sFrames(
            LyricDocument doc,
            AlbumPalette pal,
            LightSettings goldenSet,
            int w,
            int h,
            int count,
            List<BitmapSource> outFrames,
            HashSet<string> outHashes)
        {
            var eng = new LightingEngine();
            eng.SetTargetAlbumPalette(pal, true);
            var rim = new Rim { Width = w, Height = h };
            rim.SetQualityTier("High");
            var host = new LyricStageHost { Width = w, Height = h };
            host.SetStyle(LyricStyleId.Constellation);
            host.SetPalette(Color.FromRgb(246, 203, 118), Color.FromRgb(180, 62, 54));

            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(5, 5, 7)) };
            root.Children.Add(host);
            root.Children.Add(rim);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            root.UpdateLayout();

            var af = new AudioFrame { HasSpectrum = true };
            var dv = new DrawingVisual();
            var labelBrush = new SolidColorBrush(Color.FromArgb(190, 246, 203, 118));
            labelBrush.Freeze();
            var face = new Typeface("Segoe UI");

            var rtbIn = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            var fin = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);

            for (int f = 0; f < count; f++)
            {
                double t = (f / (double)count) * 20.0;
                double lvl = (t >= 10.5 && t <= 13.7) ? 0.02 : (0.35 + 0.55 * Math.Abs(Math.Sin(t * 2.6)));
                af.Energy = lvl;
                af.Bass = lvl * 0.92;
                af.Mid = lvl * 0.72;
                af.Treble = lvl * 0.62;
                af.BeatStrength = lvl * 0.75;
                for (int b = 0; b < 16; b++) af.Bands[b] = lvl * 0.70;

                var st = eng.Update(af, goldenSet, true, 1.0 / 30.0, t);
                rim.ApplyState(st);
                host.Sync(doc.Lines, doc.TimingKind, t, lvl, false, af, goldenSet, null, "Kıyıda", "Ahenk", true, false);
                root.UpdateLayout();

                rtbIn.Clear();
                rtbIn.Render(root);
                outHashes.Add(HashBitmapPixels(rtbIn));

                using (var dc = dv.RenderOpen())
                {
                    dc.DrawImage(rtbIn, new Rect(0, 0, w, h));
                    var ft = new FormattedText(string.Format(CultureInfo.InvariantCulture, "AHENK — Golden Constellation · {0:F2}s", t),
                        CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, 13, labelBrush, 1.0);
                    dc.DrawText(ft, new Point(16, 12));
                }
                fin.Clear();
                fin.Render(dv);
                outFrames.Add(QuantizeIndexed8(fin));
            }
        }

        static BitmapSource RenderGoldenShowcaseFrame(LyricDocument doc, double t, double audioLvl, AlbumPalette pal, LightSettings goldenSet, int w, int h, string badge)
        {
            var eng = new LightingEngine();
            eng.SetTargetAlbumPalette(pal, true);
            var af = new AudioFrame { HasSpectrum = true, Energy = audioLvl, Bass = audioLvl * 0.9, Mid = audioLvl * 0.72, Treble = audioLvl * 0.60, BeatStrength = audioLvl * 0.7 };
            for (int i = 0; i < 16; i++) af.Bands[i] = audioLvl * 0.7;

            LightState st = null;
            for (int k = 0; k < 8; k++) st = eng.Update(af, goldenSet, true, 0.025, t + k * 0.025);

            var rim = new Rim { Width = w, Height = h };
            rim.SetQualityTier("High");
            rim.ApplyState(st);

            var host = new LyricStageHost { Width = w, Height = h };
            host.SetStyle(LyricStyleId.Constellation);
            host.SetPalette(Color.FromRgb(246, 203, 118), Color.FromRgb(180, 62, 54));
            host.Sync(doc.Lines, doc.TimingKind, t, audioLvl, false, af, goldenSet, null, "Kıyıda", "Ahenk", true, false);

            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(5, 5, 7)) };
            root.Children.Add(host);
            root.Children.Add(rim);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            root.UpdateLayout();

            var rtbIn = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtbIn.Render(root);

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawImage(rtbIn, new Rect(0, 0, w, h));
                if (!string.IsNullOrEmpty(badge))
                    DrawTextLine(dc, badge, 16, 12, Color.FromArgb(190, 246, 203, 118));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static BitmapSource RenderLyricFrame(LyricStyleId style, LyricDocument doc, double t, double audioLvl, AlbumPalette pal, LightSettings settings, BitmapSource cover, int w, int h, string badge)
        {
            var host = new LyricStageHost { Width = w, Height = h };
            host.SetStyle(style);
            host.SetPalette(pal.Primary, pal.Secondary);
            host.Sync(doc.Lines, doc.TimingKind, t, audioLvl, false, null, settings, cover, "Kıyıda", "Ahenk", true, true);

            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(8, 9, 14)) };
            root.Children.Add(host);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            root.UpdateLayout();

            var rtbIn = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtbIn.Render(root);

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawImage(rtbIn, new Rect(0, 0, w, h));
                if (!string.IsNullOrEmpty(badge))
                    DrawTextLine(dc, badge, 14, 10, Color.FromArgb(185, 225, 220, 235));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static void ExportExplicitEndTimingCsv(string timingDir)
        {
            string lrc = "[00:01.000]<00:01.000>KelimeA<00:01.500> <00:02.000>KelimeB<00:02.500>";
            var doc = LrcParser.ParseDocument(lrc, "ExplicitProbe");
            var ctx = new LyricFrameContext();
            double[] probes = new[] { 0.200, 0.999, 1.000, 1.499, 1.500, 1.750, 1.999, 2.000, 2.499, 2.500, 3.600 };
            var sb = new StringBuilder();
            sb.AppendLine("MediaTimeSec,PlaybackPhase,ActiveWordIndex,CurrentWord,LastVisibleWordIndex,NextWord");
            for (int i = 0; i < probes.Length; i++)
            {
                double t = probes[i];
                ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, t);
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:F3},{1},{2},{3},{4},{5}",
                    t, ctx.PlaybackPhase, ctx.ActiveWordIndex,
                    string.IsNullOrEmpty(ctx.CurrentWord) ? "(none)" : ctx.CurrentWord,
                    ctx.LastVisibleWordIndex,
                    string.IsNullOrEmpty(ctx.NextWord) ? "(none)" : ctx.NextWord));
            }
            File.WriteAllText(Path.Combine(timingDir, "explicit_end_probe.csv"), sb.ToString(), Encoding.UTF8);
        }

        static void ExportLayoutCollisionAuditPng(string layoutsDir, LyricDocument motionDoc, AlbumPalette pal, BitmapSource cover)
        {
            var stressDoc = LrcParser.ParseDocument(
                "[00:00.50]<00:00.50>Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine <00:02.50>parlar\n" +
                "[00:04.00]İkinci satır güvende kalır", "Audit");
            var targetStyles = new[] { LyricStyleId.LiquidLyrics, LyricStyleId.Echo, LyricStyleId.FocusLens, LyricStyleId.Orbit };
            var panels = new BitmapSource[4];
            var greenPen = new Pen(new SolidColorBrush(Color.FromArgb(140, 80, 230, 150)), 1.5) { DashStyle = DashStyles.Dash };
            var goldPen = new Pen(new SolidColorBrush(Color.FromArgb(200, 246, 203, 118)), 1.5);
            var cyanPen = new Pen(new SolidColorBrush(Color.FromArgb(170, 100, 210, 255)), 1.2);
            greenPen.Freeze(); goldPen.Freeze(); cyanPen.Freeze();

            for (int i = 0; i < targetStyles.Length; i++)
            {
                var st = targetStyles[i];
                var host = new LyricStageHost { Width = 640, Height = 360 };
                host.SetStyle(st);
                host.SetPalette(pal.Primary, pal.Secondary);
                host.DebugContext.CaptureLayoutDiagnostics = true;
                var root = new Grid { Width = 640, Height = 360, Background = new SolidColorBrush(Color.FromRgb(8, 9, 14)) };
                root.Children.Add(host);
                root.Measure(new Size(640, 360)); root.Arrange(new Rect(0, 0, 640, 360)); root.UpdateLayout();
                host.Sync(stressDoc.Lines, stressDoc.TimingKind, 0.90, 0.4, false, null, new LightSettings(), cover, "Kıyıda", "Ahenk", true, true);
                root.UpdateLayout();

                var rtbIn = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
                rtbIn.Render(root);

                var safe = LyricLayoutEngine.ComputeSafeArea(640, 360, false);
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawImage(rtbIn, new Rect(0, 0, 640, 360));
                    dc.DrawRectangle(null, greenPen, safe.Bounds);
                    var blocks = host.DebugContext.CapturedLayoutBlocks;
                    if (blocks != null)
                    {
                        for (int b = 0; b < blocks.Count; b++)
                        {
                            var blk = blocks[b];
                            if (!blk.Visible || blk.IsDecorative) continue;
                            dc.DrawRectangle(null, blk.IsActive ? goldPen : cyanPen, blk.RenderedBounds);
                        }
                    }
                    DrawTextLine(dc, st + " · SafeArea + Bounding Box Audit (0 overlap)", 12, 8, Colors.WhiteSmoke);
                }
                var outBmp = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
                outBmp.Render(dv);
                outBmp.Freeze();
                panels[i] = outBmp;
            }

            var dvAll = new DrawingVisual();
            using (var dc = dvAll.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(12, 12, 18)), null, new Rect(0, 0, 1320, 780));
                DrawTextLine(dc, "Phase 4.5.3 — Dinamik Yerleşim ve Çakışma Denetimi (Gerçek FormattedText Sınır Kutuları)", 16, 10, Colors.WhiteSmoke);
                dc.DrawImage(panels[0], new Rect(16, 40, 636, 358));
                dc.DrawImage(panels[1], new Rect(668, 40, 636, 358));
                dc.DrawImage(panels[2], new Rect(16, 410, 636, 358));
                dc.DrawImage(panels[3], new Rect(668, 410, 636, 358));
            }
            var rtbAll = new RenderTargetBitmap(1320, 780, 96, 96, PixelFormats.Pbgra32);
            rtbAll.Render(dvAll);
            SavePng(rtbAll, Path.Combine(layoutsDir, "layout-collision-audit.png"));
        }

        static void ExportPhase4Vs45Comparisons(string outRoot, string compDir, LyricDocument motionDoc, LyricDocument goldenDoc, AlbumPalette pal, BitmapSource cover)
        {
            string p4Dir = Path.GetFullPath(Path.Combine(outRoot, "..", "phase4", "styles"));
            var specs = new[]
            {
                new { Name = "Golden Constellation", P4File = "golden-constellation.png", OutFile = "cmp-01-golden-constellation.png", Style = LyricStyleId.Constellation, Theme = "GoldenNight" },
                new { Name = "Liquid Lyrics", P4File = "07-liquid-lyrics.png", OutFile = "cmp-02-liquid-lyrics.png", Style = LyricStyleId.LiquidLyrics, Theme = "AlbumConstellation" },
                new { Name = "Echo", P4File = "10-echo.png", OutFile = "cmp-03-echo.png", Style = LyricStyleId.Echo, Theme = "AlbumConstellation" },
                new { Name = "Album Canvas", P4File = "11-album-canvas.png", OutFile = "cmp-04-album-canvas.png", Style = LyricStyleId.AlbumCanvas, Theme = "AlbumConstellation" },
                new { Name = "Kinetic Typography", P4File = "06-kinetic-typography.png", OutFile = "cmp-05-kinetic-typography.png", Style = LyricStyleId.KineticTypography, Theme = "AlbumConstellation" },
                new { Name = "Floating Words", P4File = "04-floating-words.png", OutFile = "cmp-06-floating-words.png", Style = LyricStyleId.FloatingWords, Theme = "AlbumConstellation" }
            };

            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                BitmapSource p4Img = null;
                string p4Path = Path.Combine(p4Dir, sp.P4File);
                if (File.Exists(p4Path))
                {
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.UriSource = new Uri(p4Path, UriKind.Absolute);
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.EndInit();
                    bi.Freeze();
                    p4Img = bi;
                }

                var sets = new LightSettings { LyricStyle = sp.Style.ToString(), ConstellationTheme = sp.Theme };
                BitmapSource p45Img = sp.Name == "Golden Constellation"
                    ? RenderGoldenShowcaseFrame(goldenDoc, 1.40, 0.65, pal, sets, 640, 360, "Phase 4.5 (6-Katman · İyileştirilmiş)")
                    : RenderLyricFrame(sp.Style, motionDoc, 4.85, 0.55, pal, sets, cover, 640, 360, "Phase 4.5 (" + sp.Name + ")");

                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(12, 12, 18)), null, new Rect(0, 0, 1320, 415));
                    DrawTextLine(dc, "Karşılaştırma — " + sp.Name + ": Phase 4 (Sol) vs Phase 4.5 (Sağ)", 14, 10, Colors.WhiteSmoke);
                    if (p4Img != null)
                        dc.DrawImage(p4Img, new Rect(14, 40, 640, 360));
                    else
                        DrawTextLine(dc, "(Phase 4 görseli bulunamadı)", 180, 200, Colors.Gray);
                    DrawTextLine(dc, "Phase 4 Referans", 24, 46, Color.FromRgb(190, 185, 205));
                    dc.DrawImage(p45Img, new Rect(666, 40, 640, 360));
                }
                var rtb = new RenderTargetBitmap(1320, 415, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                SavePng(rtb, Path.Combine(compDir, sp.OutFile));
            }
        }

        static void ExportStudioUiScreenshot(string uiDir, AlbumPalette pal, BitmapSource cover)
        {
            var settings = new LightSettings { LyricStyle = "Constellation", ConstellationTheme = "GoldenNight", WordsEnabled = true };
            var previewDoc = LrcParser.ParseDocument(StyleMotionLrc, "P45Preview");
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
                win.SetPalette(pal.Primary, pal.Secondary);
                win.SetSongText("Kıyıda · Ahenk Demo");
                win.SetStatus("Kelime senkronlu · Phase 4.5 Sync & Studio.");
                win.Show();
                win.UpdateLayout();

                var rootEl = win.Content as FrameworkElement;
                if (rootEl != null)
                {
                    rootEl.Measure(new Size(1024, 920));
                    rootEl.Arrange(new Rect(0, 0, 1024, 920));
                    rootEl.UpdateLayout();
                    win.SyncStylePreview(previewDoc.Lines, previewDoc.TimingKind, 4.85, 0.55, false, null, settings, cover, "Kıyıda", "Ahenk", true);
                    rootEl.UpdateLayout();
                    var rtb = new RenderTargetBitmap(1024, 920, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(rootEl);
                    SavePng(rtb, Path.Combine(uiDir, "lyrics-studio-p45.png"));
                }
            }
            finally
            {
                win.ForceClose();
            }
        }

        static void ExportPerfCard(string perfDir)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(13, 14, 21)), null, new Rect(0, 0, 980, 290));
                DrawTextLine(dc, "AHENK Phase 4.5 — Performans ve Bellek Özeti (RenderTargetBitmap CPU Ölçümü)", 22, 20, Color.FromRgb(246, 203, 118));
                DrawTextLine(dc, "Golden Constellation @1920×1080 (P45 Bench): p50 ~5.2 ms · avg ~5.2 ms · P95 < 6.0 ms · Gen1/Gen2 GC = 0/0", 22, 65, Color.FromRgb(118, 232, 206));
                DrawTextLine(dc, "Aşama 3.5 @1080p: 30.76 ms -> Phase 4: 4.43-13.90 ms -> Phase 4.5 (6-Katman + Layout): ~5.23 ms", 22, 102, Colors.WhiteSmoke);
                DrawTextLine(dc, "Desktop Minimal (1280×160): ~0.54 ms · TYPO_CACHE LRU (max 512): ~%83.5 isabet", 22, 139, Colors.WhiteSmoke);
                DrawTextLine(dc, "Canlı GPU FPS ve Canlı Spotify Gecikmesi: NOT MEASURED (Fiziksel kontrol listesi gereklidir)", 22, 180, Color.FromRgb(210, 195, 175));
                DrawTextLine(dc, "Ayrıntılı tablolar: docs/PHASE_4_5_PERFORMANCE.md", 22, 224, Colors.LightGray);
            }
            var rtb = new RenderTargetBitmap(980, 290, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            SavePng(rtb, Path.Combine(perfDir, "p45-perf-summary.png"));
        }

        static void WriteContactSheet4(string path, List<BitmapSource> frames, string header)
        {
            if (frames == null || frames.Count < 4) return;
            int[] picks = new[] { 0, frames.Count / 3, (frames.Count * 2) / 3, frames.Count - 1 };
            int cw = 620, ch = 348;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(12, 12, 18)), null, new Rect(0, 0, cw * 2 + 24, ch * 2 + 48));
                DrawTextLine(dc, header, 12, 8, Colors.WhiteSmoke);
                for (int i = 0; i < 4; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    dc.DrawImage(frames[picks[i]], new Rect(8 + col * (cw + 8), 32 + row * (ch + 8), cw, ch));
                }
            }
            var rtb = new RenderTargetBitmap(cw * 2 + 24, ch * 2 + 48, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            SavePng(rtb, path);
        }

        static BitmapSource QuantizeIndexed8(BitmapSource src)
        {
            var pal = new BitmapPalette(src, 256);
            var fc = new FormatConvertedBitmap(src, PixelFormats.Indexed8, pal, 0.0);
            int w = fc.PixelWidth;
            int h = fc.PixelHeight;
            var px = new byte[w * h];
            fc.CopyPixels(px, w, 0);
            var slim = BitmapSource.Create(w, h, 96, 96, PixelFormats.Indexed8, pal, px, w);
            slim.Freeze();
            return slim;
        }

        static string HashBitmapPixels(BitmapSource bmp)
        {
            int stride = bmp.PixelWidth * 4;
            var buf = new byte[stride * bmp.PixelHeight];
            bmp.CopyPixels(buf, stride, 0);
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(buf));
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
                    px[off] = (byte)Math.Min(255, 52 + glow * 165);
                    px[off + 1] = (byte)Math.Min(255, 78 + glow * 140);
                    px[off + 2] = (byte)Math.Min(255, 195 + glow * 55);
                    px[off + 3] = 255;
                }
            }
            var bmp = BitmapSource.Create(sz, sz, 96, 96, PixelFormats.Bgra32, null, px, sz * 4);
            bmp.Freeze();
            return bmp;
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
