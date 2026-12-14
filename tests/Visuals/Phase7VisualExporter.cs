using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase7VisualExporter
    {
        static readonly string DemoLrc =
            "[00:00.80]<00:00.80>Karanlıkta <00:01.70>yıldızlar <00:02.70>parlar\n" +
            "[00:03.40]<00:03.40>Ritmin <00:04.30>akışı <00:05.40>ekranları <00:06.70>sarmalar\n" +
            "[00:07.60]<00:07.60>Ahenk <00:08.70>Panorama <00:10.10>geceye <00:11.60>ışık <00:13.10>saçar";

        public static void ExportAll(string outDir)
        {
            Directory.CreateDirectory(outDir);
            string effectsDir = Path.Combine(outDir, "lighting-effects");
            string motionDir = Path.Combine(outDir, "motion");
            Directory.CreateDirectory(effectsDir);
            Directory.CreateDirectory(motionDir);

            BitmapSource cover = File.Exists("Kiyida.jpg")
                ? LoadCover("Kiyida.jpg")
                : MakeCover(Color.FromRgb(220, 86, 98), Color.FromRgb(42, 78, 152));
            BitmapSource cover2 = MakeCover(Color.FromRgb(44, 198, 168), Color.FromRgb(32, 46, 98));
            BitmapSource cover3 = MakeCover(Color.FromRgb(244, 178, 86), Color.FromRgb(140, 48, 72));
            var lines = LrcParser.Parse(DemoLrc);
            var sim3 = BuildSimulated3Displays();

            // Static screenshots
            ExportWindowSnapshot(Path.Combine(outDir, "after_player_1440x900.png"), 1440, 900, 0, true, "Aurora", "Silk Current", cover, lines, "Kelime senkronlu sözler hazır · Spotify", sim3);
            ExportWindowSnapshot(Path.Combine(outDir, "after_player_1280x800.png"), 1280, 800, 0, true, "Obsidian", "Nebula", cover, lines, "Kelime senkronlu sözler hazır · Spotify", sim3);
            ExportWindowSnapshot(Path.Combine(outDir, "after_player_error_state.png"), 1280, 800, 0, true, "Aurora", "Eclipse", cover, new List<Line>(), "Söz bulunamadı. LRC dosyası seçebilirsin.", sim3);
            ExportWindowSnapshot(Path.Combine(outDir, "after_lighting_studio.png"), 1280, 800, 1, true, "Aurora", "Chromatic Tide", cover, lines, "Kelime senkronlu sözler hazır · Spotify", sim3);
            ExportWindowSnapshot(Path.Combine(outDir, "after_scenes_gallery.png"), 1280, 800, 3, true, "Aurora", "Nebula", cover, lines, "Kelime senkronlu sözler hazır · Spotify", sim3);
            ExportWindowSnapshot(Path.Combine(outDir, "after_displays_profiles.png"), 1280, 800, 4, true, "Aurora", "Horizon", cover, lines, "Kelime senkronlu sözler hazır · Spotify", sim3);

            // 7 New Phase 7.2 Cinematic Lighting effects comparison sheet + animated GIFs (with exact centisecond delay metadata)
            string[] phase7Modes = new[] { "Nebula", "Eclipse", "Photon", "Solar Flare", "Velvet", "Horizon", "Chromatic Tide" };
            ExportLightingComparisonSheet(Path.Combine(outDir, "phase7_lighting_comparison.png"), phase7Modes);
            for (int i = 0; i < phase7Modes.Length; i++)
            {
                string slug = phase7Modes[i].ToLowerInvariant().Replace(' ', '_');
                ExportLightingModeGif(Path.Combine(effectsDir, slug + ".gif"), phase7Modes[i], 360, 200, 120, 24.0);
            }

            // Required motion proofs: 10s+ @ 30fps Aurora full-app motion + 15s @ 30fps 3-monitor Panorama
            ExportAuroraExperienceGif(Path.Combine(motionDir, "after_aurora_experience_10s.gif"), cover, cover2, cover3);
            ExportPanorama15sGif(Path.Combine(motionDir, "SIMULATED_panorama_3mon_15s.gif"), sim3, lines, cover);

            Console.WriteLine("Exported Phase 7 visuals and GIFs to " + outDir);
        }

        static void ExportWindowSnapshot(string path, int width, int height, int pageIdx, bool rightOpen, string bgMode, string lightMode, BitmapSource cover, List<Line> lines, string statusMsg, IList<DisplayDescriptor> simDisplays)
        {
            var s = new LightSettings
            {
                RightPanelOpen = rightOpen,
                BackgroundMode = bgMode,
                Mode = lightMode,
                OnboardingCompleted = true,
                LyricStyle = "Constellation"
            };
            s.SelectedDisplayIds.Add("SIM1");
            s.SelectedDisplayIds.Add("SIM2");
            s.SelectedDisplayIds.Add("SIM3");
            s.SaveCurrentDisplayProfile("Stüdyo 3 Ekran");

            var presets = new PresetStore(Path.Combine(Path.GetTempPath(), "AhenkP7Presets_" + Guid.NewGuid().ToString("N")));
            var scenes = new SceneStore(Path.Combine(Path.GetTempPath(), "AhenkP7Scenes_" + Guid.NewGuid().ToString("N")));

            var win = new StudioWindow(s) { Width = width, Height = height, Left = -32000, Top = -32000, ShowInTaskbar = false };
            try
            {
                win.Show();
                win.RefreshLightingUi(s, presets.GetAll());
                win.RefreshScenes(scenes.GetAll(), "silk-current");
                win.SetCover(cover);
                win.SetSongText("Kıyıda");
                win.SetStatus(statusMsg);
                win.SetAudioAnalysisStatus("Ses analizi: Local FFT (Simüle spektrum · 124 BPM)");
                win.SetPalette(Color.FromRgb(130, 232, 192), Color.FromRgb(234, 193, 129));
                win.SetSettingsOpenForVisualTest(rightOpen);
                win.SelectNavPageForVisualTest(pageIdx);

                var topo = DisplayTopology.BuildLayout(simDisplays, s.SelectedDisplayIds, s.PanoramaLayoutMode, s.PanoramaAlignment, s.PanoramaBezelPx, s.PanoramaBezelMode, s.SurroundBorderMode);
                MultiDisplayCoordinator.AssignViewportRoles(topo, s);
                win.RefreshDisplayTopology(topo, false, s);

                var eng = new LightingEngine();
                var ls = eng.Update(new AudioFrame { Energy = 0.72, Bass = 0.68, Mid = 0.56, Treble = 0.45, BassOnset = 0.60 }, s, true, 0.032, 4.4, null);
                var snap = new PlaybackSnapshot
                {
                    Key = "spotify:track:phase7demo",
                    Title = "Kıyıda",
                    Artist = "Ahenk",
                    SourceLabel = "SPOTIFY  /  ÇALIYOR",
                    Position = 42,
                    Duration = 210,
                    IsPlaying = true,
                    CanToggle = true,
                    CanSeek = true,
                    Cover = cover
                };
                win.ApplyLightState(ls);
                win.RenderFrame(snap, lines.Count > 1 ? lines[1] : null, 4.6, 0.80);
                win.UpdateAuroraBackground(0.65, 0.30, false);

                var rootEl = win.Content as FrameworkElement;
                win.Content = null;
                var host = new Grid { Width = width, Height = height, Background = win.Background };
                System.Windows.Documents.TextElement.SetForeground(host, win.Foreground);
                host.Resources = win.Resources;
                if (rootEl != null) host.Children.Add(rootEl);
                host.Measure(new Size(width, height));
                host.Arrange(new Rect(0, 0, width, height));
                host.UpdateLayout();

                var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(host);
                SavePng(rtb, path);
            }
            finally
            {
                win.ForceClose();
            }
        }

        static void ExportLightingComparisonSheet(string path, string[] modes)
        {
            int cols = 2;
            int rows = (int)Math.Ceiling(modes.Length / (double)cols);
            int cardW = 460, cardH = 260, pad = 16;
            int totalW = cols * cardW + (cols + 1) * pad;
            int totalH = rows * cardH + (rows + 1) * pad + 44;

            var grid = new Grid { Width = totalW, Height = totalH, Background = new SolidColorBrush(Color.FromRgb(7, 9, 13)) };
            var stack = new StackPanel();
            grid.Children.Add(stack);
            stack.Children.Add(new TextBlock
            {
                Text = "AHENK Phase 7.2 — 7 Yeni Sinematik Işık Modu (Aynı Müzik Karesi Karşılaştırması · PRODUCTION RENDERER)",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.WhiteSmoke,
                Margin = new Thickness(pad, 14, pad, 6)
            });

            var wrap = new WrapPanel { Margin = new Thickness(pad, 4, 0, 0) };
            stack.Children.Add(wrap);

            for (int i = 0; i < modes.Length; i++)
            {
                string mode = modes[i];
                var s = new LightSettings { Mode = mode, Brightness = 92, GlowIntensity = 95, ColorMode = "Custom", CustomColor = "#FF5E52", SecondColor = "#3AD8BE", Color3 = "#8C7EFF", ColorCount = 3 };
                var eng = new LightingEngine();
                var af = new AudioFrame { Bass = 0.85, Mid = 0.62, Treble = 0.54, Energy = 0.78, BassOnset = 0.75, FluxOnset = 0.68 };
                LightState st = null;
                for (int f = 0; f < 30; f++)
                    st = eng.Update(af, s, true, 0.032, 1.2 + f * 0.032, null);

                var rim = new Rim { Width = cardW, Height = cardH };
                rim.Shape(6, 52);
                rim.ApplyState(st);

                var card = new Grid { Width = cardW, Height = cardH, Margin = new Thickness(0, 0, pad, pad), Background = new SolidColorBrush(Color.FromRgb(10, 12, 18)) };
                card.Children.Add(rim);
                card.Children.Add(new TextBlock
                {
                    Text = mode,
                    FontSize = 16,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.WhiteSmoke,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                });
                wrap.Children.Add(card);
            }

            grid.Measure(new Size(totalW, totalH));
            grid.Arrange(new Rect(0, 0, totalW, totalH));
            grid.UpdateLayout();
            var rtb = new RenderTargetBitmap(totalW, totalH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(grid);
            SavePng(rtb, path);
        }

        static void ExportLightingModeGif(string path, string mode, int width, int height, int frameCount, double fps)
        {
            var s = new LightSettings { Mode = mode, Brightness = 92, GlowIntensity = 95, ColorMode = "Custom", CustomColor = "#FF5E52", SecondColor = "#3AD8BE", Color3 = "#8C7EFF", ColorCount = 3 };
            var eng = new LightingEngine();
            var rim = new Rim { Width = width, Height = height };
            rim.Shape(6, 48);
            var box = new Grid { Width = width, Height = height, Background = new SolidColorBrush(Color.FromRgb(7, 9, 13)) };
            box.Children.Add(rim);
            box.Children.Add(new TextBlock { Text = mode, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            box.Measure(new Size(width, height));
            box.Arrange(new Rect(0, 0, width, height));

            var frames = new List<BitmapSource>(frameCount);
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            double dt = 1.0 / fps;
            for (int f = 0; f < frameCount; f++)
            {
                double t = f * dt;
                double beat = (f % 15 == 0) ? 0.90 : Math.Max(0.1, 0.90 * Math.Exp(-(f % 15) * 0.25));
                var af = new AudioFrame { Bass = 0.28 + 0.62 * beat, Mid = 0.35 + 0.30 * Math.Sin(t * 2.1), Treble = 0.25 + 0.40 * Math.Abs(Math.Cos(t * 4.5)), Energy = 0.42 + 0.45 * beat, BassOnset = beat, FluxOnset = beat * 0.8 };
                rim.ApplyState(eng.Update(af, s, true, dt, t, null));
                box.UpdateLayout();
                rtb.Clear();
                rtb.Render(box);
                frames.Add(Quantize(rtb));
            }
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
        }

        static void ExportAuroraExperienceGif(string path, BitmapSource c1, BitmapSource c2, BitmapSource c3)
        {
            const int w = 640, h = 360;
            const double fps = 30.0;
            const int totalFrames = 300; // 10.0 seconds @ 30fps

            var aurora = new AuroraAmbientBackground { Width = w, Height = h };
            var rim = new Rim { Width = w, Height = h };
            rim.Shape(5, 42);
            var art = new Image { Width = 148, Height = 148, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Source = c1 };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(7, 9, 13)) };
            root.Children.Add(aurora);
            root.Children.Add(art);
            root.Children.Add(rim);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));

            var eng = new LightingEngine();
            var settings = new LightSettings { Mode = "Aurora", Brightness = 85, GlowIntensity = 80 };
            var frames = new List<BitmapSource>(totalFrames);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);

            double dt = 1.0 / fps;
            for (int f = 0; f < totalFrames; f++)
            {
                double t = f * dt;
                if (f == 100) { art.Source = c2; aurora.SetTargetPalette(Color.FromRgb(44, 198, 168), Color.FromRgb(32, 46, 98), false); }
                else if (f == 200) { art.Source = c3; aurora.SetTargetPalette(Color.FromRgb(244, 178, 86), Color.FromRgb(140, 48, 72), false); }

                double energy = 0.35 + 0.50 * Math.Abs(Math.Sin(t * 2.4));
                aurora.ApplyState("Aurora", 78, 55, true, 56, 86, "#090B10", false, energy, dt);
                rim.ApplyState(eng.Update(new AudioFrame { Bass = energy, Mid = 0.45, Treble = 0.35, Energy = energy }, settings, true, dt, t, null));
                root.UpdateLayout();
                rtb.Clear();
                rtb.Render(root);
                frames.Add(Quantize(rtb));
            }
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
        }

        static void ExportPanorama15sGif(string path, IList<DisplayDescriptor> simDisplays, List<Line> lines, BitmapSource cover)
        {
            const int vpW = 420, vpH = 236, gap = 8;
            const int totalW = vpW * 3 + gap * 4;
            const int totalH = vpH + gap * 2;
            const double fps = 30.0;
            const int totalFrames = 450; // 15.0 seconds @ 30fps

            var s = new LightSettings { LyricStyle = "Constellation", Brightness = 88, PanoramaFlowDirection = "Left" };
            var ids = new List<string> { "SIM1", "SIM2", "SIM3" };
            var topo = DisplayTopology.BuildLayout(simDisplays, ids, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");

            var hosts = new LyricStageHost[3];
            var root = new StackPanel { Orientation = Orientation.Horizontal, Width = totalW, Height = totalH, Background = new SolidColorBrush(Color.FromRgb(6, 7, 10)) };
            for (int i = 0; i < 3; i++)
            {
                hosts[i] = new LyricStageHost { Width = vpW, Height = vpH, PanoramaVirtualSize = topo.VirtualSceneSize, PanoramaViewport = topo.ActiveViewports[i].ViewportRect, Margin = new Thickness(gap, gap, 0, gap) };
                hosts[i].SetStyle(LyricStyleId.Constellation);
                hosts[i].SetPalette(Color.FromRgb(130, 232, 192), Color.FromRgb(234, 193, 129));
                root.Children.Add(hosts[i]);
            }
            root.Measure(new Size(totalW, totalH));
            root.Arrange(new Rect(0, 0, totalW, totalH));

            var frames = new List<BitmapSource>(totalFrames);
            var rtb = new RenderTargetBitmap(totalW, totalH, 96, 96, PixelFormats.Pbgra32);
            double dt = 1.0 / fps;
            for (int f = 0; f < totalFrames; f++)
            {
                double t = f * dt;
                for (int i = 0; i < 3; i++)
                    hosts[i].Sync(lines, LyricTimingKind.WordTimed, t, 0.45, false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                root.UpdateLayout();
                rtb.Clear();
                rtb.Render(root);
                frames.Add(Quantize(rtb));
            }
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
        }

        static List<DisplayDescriptor> BuildSimulated3Displays()
        {
            return new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "SIM1", FriendlyName = "SIMULATED Sol", MonitorNumber = 1, IsPrimary = true, IsConnected = true, IsSimulated = true, DpiScale = 1.0, RefreshRateHz = 180, LogicalBounds = new Rect(0, 0, 1920, 1080), PhysicalBounds = new Rect(0, 0, 1920, 1080) },
                new DisplayDescriptor { DeviceId = "SIM2", FriendlyName = "SIMULATED Orta", MonitorNumber = 2, IsPrimary = false, IsConnected = true, IsSimulated = true, DpiScale = 1.0, RefreshRateHz = 144, LogicalBounds = new Rect(1920, 0, 1920, 1080), PhysicalBounds = new Rect(1920, 0, 1920, 1080) },
                new DisplayDescriptor { DeviceId = "SIM3", FriendlyName = "SIMULATED Sağ", MonitorNumber = 3, IsPrimary = false, IsConnected = true, IsSimulated = true, DpiScale = 1.0, RefreshRateHz = 60, LogicalBounds = new Rect(3840, 0, 1920, 1080), PhysicalBounds = new Rect(3840, 0, 1920, 1080) }
            };
        }

        static BitmapSource Quantize(BitmapSource src)
        {
            int w = src.PixelWidth, h = src.PixelHeight, stride = w * 4;
            byte[] px = new byte[stride * h];
            src.CopyPixels(px, stride, 0);
            var snap = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, stride);
            snap.Freeze();
            var fc = new FormatConvertedBitmap();
            fc.BeginInit();
            fc.Source = snap;
            fc.DestinationFormat = PixelFormats.Indexed8;
            fc.DestinationPalette = BitmapPalettes.Halftone256;
            fc.EndInit();
            return fc;
        }

        static void SavePng(BitmapSource bmp, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
                enc.Save(fs);
        }

        static BitmapSource LoadCover(string file)
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.UriSource = new Uri(Path.GetFullPath(file));
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }

        static BitmapSource MakeCover(Color a, Color b)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new LinearGradientBrush(a, b, 45), null, new Rect(0, 0, 320, 320), 16, 16);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)), null, new Point(210, 100), 60, 60);
            }
            var rtb = new RenderTargetBitmap(320, 320, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }
    }
}
