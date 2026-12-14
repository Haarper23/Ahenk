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
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase75VisualExporter
    {
        static readonly string DemoLrc =
            "[00:00.80]<00:00.80>Karanlıkta <00:01.70>yıldızlar <00:02.70>parlar\n" +
            "[00:03.40]<00:03.40>Ritmin <00:04.30>akışı <00:05.40>ekranları <00:06.70>sarmalar\n" +
            "[00:07.60]<00:07.60>Ahenk <00:08.70>Panorama <00:10.10>geceye <00:11.60>ışık <00:13.10>saçar";

        public static void ExportAll(string outDir)
        {
            Directory.CreateDirectory(outDir);

            BitmapSource cover = File.Exists("Kiyida.jpg")
                ? LoadCover("Kiyida.jpg")
                : MakeCover(Color.FromRgb(220, 86, 98), Color.FromRgb(42, 78, 152));
            BitmapSource coverAlt = MakeCover(Color.FromRgb(44, 198, 168), Color.FromRgb(32, 46, 98));
            var lines = LrcParser.Parse(DemoLrc);
            var mixed3 = BuildMixed3Displays();

            // 1. Desktop App Windows across resolutions + states
            ExportWindowSnapshot(Path.Combine(outDir, "after_player_1280x800.png"), 1280, 800, 0, true, "Aurora", "Silk Current", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır · Spotify", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "after_player_1440x900.png"), 1440, 900, 0, true, "Aurora", "Silk Current", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır · Spotify", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "after_player_1920x1080.png"), 1920, 1080, 0, true, "Aurora", "Nebula", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır · Spotify", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "compact_player.png"), 820, 640, 0, false, "Aurora", "Velvet", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);

            // 2. Studios, Galleries & Display Profiles
            ExportWindowSnapshot(Path.Combine(outDir, "lighting_studio.png"), 1280, 800, 1, true, "Aurora", "Chromatic Tide", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "lighting_gallery.png"), 1440, 900, 1, true, "Aurora", "Nebula", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "lyrics_studio.png"), 1440, 900, 2, true, "Aurora", "Silk Current", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "scenes_gallery.png"), 1440, 900, 3, true, "Aurora", "Nebula", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "display_profiles.png"), 1440, 900, 4, true, "Aurora", "Horizon", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);

            // 3. Spotify States: Loading, Error (recovery banner + notification), Idle
            ExportWindowSnapshot(Path.Combine(outDir, "spotify_loading.png"), 1280, 800, 0, true, "Aurora", "Music Sync", cover, new List<Line>(), LyricsStatusKind.Loading, "Şarkı sözleri aranıyor…", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "spotify_error.png"), 1280, 800, 0, true, "Aurora", "Eclipse", cover, new List<Line>(), LyricsStatusKind.NetworkError, "Söz alınamadı. Yeniden deneyebilir veya LRC seçebilirsin.", RecoveryAction.RetryLookup | RecoveryAction.SelectLrc, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "spotify_idle.png"), 1280, 800, 0, true, "Obsidian", "Static", null, new List<Line>(), LyricsStatusKind.Idle, "Spotify bekleniyor…", RecoveryAction.None, false, mixed3);

            // 4. Mixed 3-Monitor Panorama Snapshot (1080x1920 vertical + 1920x1080 + 1097x617)
            ExportMixedPanoramaPng(Path.Combine(outDir, "mixed_monitor_panorama.png"), mixed3, lines, cover);

            // 5. Required Animated GIFs
            ExportAlbumTransitionGif(Path.Combine(outDir, "album_transition.gif"), cover, coverAlt);
            ExportLyricsTransitionGif(Path.Combine(outDir, "lyrics_transition.gif"), lines, cover);
            ExportMixedPanoramaGif(Path.Combine(outDir, "panorama_transition.gif"), mixed3, lines, cover);
            ExportAllLightingEffectsGif(Path.Combine(outDir, "lighting_effects.gif"));
            ExportStyleTimingGif(Path.Combine(outDir, "constellation_timing.gif"), LyricStyleId.Constellation, lines);
            ExportStyleTimingGif(Path.Combine(outDir, "cinematic_timing.gif"), LyricStyleId.Cinematic, lines);

            Console.WriteLine("Exported Phase 7.5 visuals and GIFs to " + outDir);
        }

        static List<DisplayDescriptor> BuildMixed3Displays()
        {
            return new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "DISPLAY1", FriendlyName = "Vertical 144Hz", MonitorNumber = 1, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(-1350, -420, 1350, 2400), LogicalBounds = new Rect(-1080, -336, 1080, 1920), WorkingArea = new Rect(-1080, -336, 1080, 1880), DpiScale = 1.25, RefreshRateHz = 144 },
                new DisplayDescriptor { DeviceId = "DISPLAY2", FriendlyName = "Main 180Hz", MonitorNumber = 2, IsPrimary = true, IsConnected = true, PhysicalBounds = new Rect(0, 0, 1920, 1080), LogicalBounds = new Rect(0, 0, 1920, 1080), WorkingArea = new Rect(0, 0, 1920, 1040), DpiScale = 1.0, RefreshRateHz = 180 },
                new DisplayDescriptor { DeviceId = "DISPLAY3", FriendlyName = "Side Small 60Hz", MonitorNumber = 3, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(1920, 220, 1645, 926), LogicalBounds = new Rect(1920, 146, 1097, 617), WorkingArea = new Rect(1920, 146, 1097, 580), DpiScale = 1.50, RefreshRateHz = 60 }
            };
        }

        static void ExportWindowSnapshot(
            string path,
            int width,
            int height,
            int pageIdx,
            bool rightOpen,
            string bgMode,
            string lightMode,
            BitmapSource cover,
            List<Line> lines,
            LyricsStatusKind statusKind,
            string statusMsg,
            RecoveryAction actions,
            bool activePlayback,
            IList<DisplayDescriptor> displays)
        {
            var s = new LightSettings
            {
                RightPanelOpen = rightOpen,
                BackgroundMode = bgMode,
                Mode = lightMode,
                OnboardingCompleted = true,
                LyricStyle = "Constellation"
            };
            s.SelectedDisplayIds.Add("DISPLAY1");
            s.SelectedDisplayIds.Add("DISPLAY2");
            s.SelectedDisplayIds.Add("DISPLAY3");
            s.SaveCurrentDisplayProfile("Karma 3 Ekran");

            var presets = new PresetStore(Path.Combine(Path.GetTempPath(), "AhenkP75Presets_" + Guid.NewGuid().ToString("N")));
            var scenes = new SceneStore(Path.Combine(Path.GetTempPath(), "AhenkP75Scenes_" + Guid.NewGuid().ToString("N")));

            var win = new StudioWindow(s) { Width = width, Height = height, Left = -32000, Top = -32000, ShowInTaskbar = false };
            try
            {
                win.Show();
                win.RefreshLightingUi(s, presets.GetAll());
                win.RefreshScenes(scenes.GetAll(), "silk-current");
                win.SetCover(cover);
                win.SetSongText(activePlayback ? "Kıyıda" : "Spotify bekleniyor");
                win.SetLyricsStatus(statusKind, statusMsg, actions, statusKind == LyricsStatusKind.NetworkError ? "LRCLIB HTTP zaman aşımı (örnek hata ayrıntısı)" : null);
                if (statusKind == LyricsStatusKind.NetworkError)
                    win.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = "Çevrimiçi söz araması başarısız; LRC dosyası seçebilirsin." });

                win.SetAudioAnalysisStatus("Ses analizi: Local FFT (Simüle spektrum · 124 BPM)");
                win.SetPalette(Color.FromRgb(130, 232, 192), Color.FromRgb(234, 193, 129));
                win.SetSettingsOpenForVisualTest(rightOpen);
                win.SelectNavPageForVisualTest(pageIdx);

                var topo = DisplayTopology.BuildLayout(displays, s.SelectedDisplayIds, s.PanoramaLayoutMode, s.PanoramaAlignment, s.PanoramaBezelPx, s.PanoramaBezelMode, s.SurroundBorderMode);
                MultiDisplayCoordinator.AssignViewportRoles(topo, s);
                win.RefreshDisplayTopology(topo, false, s);

                var eng = new LightingEngine();
                var ls = eng.Update(new AudioFrame { Energy = activePlayback ? 0.74 : 0.0, Bass = activePlayback ? 0.68 : 0.0, Mid = 0.52, Treble = 0.44, BassOnset = 0.60 }, s, activePlayback, 0.032, 4.4, null);
                var snap = activePlayback
                    ? new PlaybackSnapshot { Key = "spotify:track:phase75demo", Title = "Kıyıda", Artist = "Ahenk", SourceLabel = "SPOTIFY  /  ÇALIYOR", Position = 42, Duration = 210, IsPlaying = true, CanToggle = true, CanSeek = true, Cover = cover }
                    : new PlaybackSnapshot { Key = "", Title = "Spotify bekleniyor", Artist = "", SourceLabel = "SPOTIFY  /  BEKLEMEDE", Position = 0, Duration = 0, IsPlaying = false };

                win.ApplyLightState(ls);
                win.RenderFrame(snap, lines.Count > 1 ? lines[1] : null, 4.6, activePlayback ? 0.82 : 0.0);
                win.UpdateAuroraBackground(activePlayback ? 0.65 : 0.15, 0.30, false);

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

        static void ExportMixedPanoramaPng(string path, IList<DisplayDescriptor> displays, List<Line> lines, BitmapSource cover)
        {
            var settings = new LightSettings { Mode = "Horizon", MultiDisplayMode = "Panorama", LyricStyle = "Constellation", BackgroundMode = "Aurora", BackgroundIntensity = 68, ShowStageMetadata = true };
            settings.SelectedDisplayIds.Add("DISPLAY1");
            settings.SelectedDisplayIds.Add("DISPLAY2");
            settings.SelectedDisplayIds.Add("DISPLAY3");

            var topo = DisplayTopology.BuildLayout(displays, settings.SelectedDisplayIds, "Compact", "Center", 24, "HideBehindBezel", "OuterPerimeter");
            MultiDisplayCoordinator.AssignViewportRoles(topo, settings);

            int canvasW = 1280, canvasH = 720;
            var root = new Grid { Width = canvasW, Height = canvasH, Background = new SolidColorBrush(Color.FromRgb(6, 7, 11)) };
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new TextBlock { Text = "SIMULATED 3-DISPLAY MIXED PANORAMA (1080x1920 Portrait + 1920x1080 + 1097x617)", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.DefaultAccent), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 14) });

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            double scale = 0.25;
            var eng = new LightingEngine();
            var ls = eng.Update(new AudioFrame { Energy = 0.78, Bass = 0.72, Mid = 0.62 }, settings, true, 0.032, 4.6, null);
            var panLight = MultiDisplayCoordinator.ComputePanoramaLight(ls, topo.VirtualSceneSize, "MovingGradient", 4.6, false);

            for (int i = 0; i < topo.ActiveViewports.Count; i++)
            {
                var vp = topo.ActiveViewports[i];
                double pw = Math.Max(140, vp.Display.LogicalBounds.Width * scale);
                double ph = Math.Max(120, vp.Display.LogicalBounds.Height * scale);
                var host = new LyricStageHost { Width = pw, Height = ph, StageAtmosphere = true, PanoramaViewport = vp.ViewportRect, PanoramaVirtualSize = topo.VirtualSceneSize };
                host.SetStyle(LyricStyleId.Constellation);
                host.SetPalette(Color.FromRgb(118, 232, 206), Color.FromRgb(236, 178, 108));
                host.Sync(lines, LyricTimingKind.WordTimed, 4.5, 0.7, false, null, settings, cover, "Kıyıda", "Ahenk", true, false, 1);
                host.InvalidateArrange();
                host.Measure(new Size(pw, ph));
                host.Arrange(new Rect(0, 0, pw, ph));

                var rim = new Rim { Width = pw, Height = ph };
                rim.SetEdgeViewport(vp);
                rim.Shape(5, 40);
                rim.ApplyState(panLight);

                var card = new Border { Width = pw, Height = ph, Margin = new Thickness(6), Background = new SolidColorBrush(Color.FromRgb(10, 12, 18)), BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle), BorderThickness = new Thickness(1) };
                var g = new Grid();
                g.Children.Add(host);
                g.Children.Add(rim);
                g.Children.Add(new TextBlock { Text = vp.Display.MonitorNumber + " · " + (int)vp.Display.LogicalBounds.Width + "×" + (int)vp.Display.LogicalBounds.Height, FontSize = 10, Foreground = Brushes.LightSlateGray, Margin = new Thickness(6, 4, 0, 0) });
                card.Child = g;
                row.Children.Add(card);
            }
            stack.Children.Add(row);
            root.Children.Add(stack);
            root.Measure(new Size(canvasW, canvasH));
            root.Arrange(new Rect(0, 0, canvasW, canvasH));
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap(canvasW, canvasH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            SavePng(rtb, path);
        }

        static void ExportAlbumTransitionGif(string path, BitmapSource c1, BitmapSource c2)
        {
            const int w = 480, h = 280;
            const double fps = 24.0;
            const int total = 48;
            var aurora = new AuroraAmbientBackground { Width = w, Height = h };
            var imgPrev = new Image { Width = 156, Height = 156, Source = c1, Stretch = Stretch.Uniform };
            var imgNext = new Image { Width = 156, Height = 156, Source = c2, Stretch = Stretch.Uniform };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(8, 10, 15)) };
            root.Children.Add(aurora);
            root.Children.Add(imgPrev);
            root.Children.Add(imgNext);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));

            var frames = new List<BitmapSource>(total);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int f = 0; f < total; f++)
            {
                double u = Math.Max(0.0, Math.Min(1.0, (f - 8) / 24.0));
                imgPrev.Opacity = 1.0 - u;
                imgNext.Opacity = u;
                double s = 0.94 + 0.06 * u;
                imgNext.RenderTransformOrigin = new Point(0.5, 0.5);
                imgNext.RenderTransform = new ScaleTransform(s, s);
                aurora.ApplyState("Aurora", 68, 50, true, 65, 80, "#64E6CB", false, 0.65, 1.0 / fps);
                root.UpdateLayout();
                rtb.Clear();
                rtb.Render(root);
                frames.Add(Quantize(rtb));
            }
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
        }

        static void ExportLyricsTransitionGif(string path, List<Line> lines, BitmapSource cover)
        {
            const int w = 520, h = 280;
            const double fps = 20.0;
            const int total = 60;
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            var s = new LightSettings { BackgroundMode = "Aurora", BackgroundIntensity = 60 };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(7, 9, 14)) };
            root.Children.Add(host);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));

            var frames = new List<BitmapSource>(total);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int f = 0; f < total; f++)
            {
                host.SetStyle(f < total / 2 ? LyricStyleId.Constellation : LyricStyleId.AhenkSignature);
                double t = 0.8 + f * 0.14;
                host.Sync(lines, LyricTimingKind.WordTimed, t, 0.55, false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                host.InvalidateArrange();
                root.InvalidateArrange();
                root.Measure(new Size(w, h));
                root.Arrange(new Rect(0, 0, w, h));
                root.UpdateLayout();
                rtb.Clear();
                rtb.Render(root);
                frames.Add(Quantize(rtb));
            }
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
        }

        static void ExportMixedPanoramaGif(string path, IList<DisplayDescriptor> displays, List<Line> lines, BitmapSource cover)
        {
            const int w = 640, h = 300;
            const double fps = 20.0;
            const int total = 60;
            var s = new LightSettings { Mode = "Silk Current", LyricStyle = "Constellation", BackgroundMode = "Aurora", BackgroundIntensity = 60 };
            var topo = DisplayTopology.BuildLayout(displays, new List<string> { "DISPLAY1", "DISPLAY2", "DISPLAY3" }, "Compact", "Center", 16, "HideBehindBezel", "OuterPerimeter");
            var eng = new LightingEngine();
            var h1 = new LyricStageHost { Width = 140, Height = 240, PanoramaViewport = topo.ActiveViewports[0].ViewportRect, PanoramaVirtualSize = topo.VirtualSceneSize, StageAtmosphere = true };
            var h2 = new LyricStageHost { Width = 260, Height = 150, PanoramaViewport = topo.ActiveViewports[1].ViewportRect, PanoramaVirtualSize = topo.VirtualSceneSize, StageAtmosphere = true };
            var h3 = new LyricStageHost { Width = 150, Height = 90, PanoramaViewport = topo.ActiveViewports[2].ViewportRect, PanoramaVirtualSize = topo.VirtualSceneSize, StageAtmosphere = true };
            h1.SetStyle(LyricStyleId.Constellation); h2.SetStyle(LyricStyleId.Constellation); h3.SetStyle(LyricStyleId.Constellation);

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(new Border { Child = h1, Margin = new Thickness(4), Background = new SolidColorBrush(Color.FromRgb(8, 10, 15)) });
            row.Children.Add(new Border { Child = h2, Margin = new Thickness(4), Background = new SolidColorBrush(Color.FromRgb(8, 10, 15)) });
            row.Children.Add(new Border { Child = h3, Margin = new Thickness(4), Background = new SolidColorBrush(Color.FromRgb(8, 10, 15)) });
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(5, 6, 9)) };
            root.Children.Add(row);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));

            var frames = new List<BitmapSource>(total);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int f = 0; f < total; f++)
            {
                double t = 0.8 + f * 0.16;
                var ls = eng.Update(new AudioFrame { Energy = 0.7, Bass = 0.65, Mid = 0.5 }, s, true, 1.0 / fps, t, null);
                h1.Sync(lines, LyricTimingKind.WordTimed, t, 0.6, false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                h2.Sync(lines, LyricTimingKind.WordTimed, t, 0.6, false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                h3.Sync(lines, LyricTimingKind.WordTimed, t, 0.6, false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                h1.InvalidateArrange(); h2.InvalidateArrange(); h3.InvalidateArrange();
                root.InvalidateArrange();
                root.Measure(new Size(w, h));
                root.Arrange(new Rect(0, 0, w, h));
                root.UpdateLayout();
                rtb.Clear();
                rtb.Render(root);
                frames.Add(Quantize(rtb));
            }
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
        }

        static void ExportAllLightingEffectsGif(string path)
        {
            const int w = 480, h = 260;
            const double fps = 20.0;
            string[] modes = new[] { "Music Sync", "Aurora", "Silk Current", "Nebula", "Eclipse", "Photon", "Solar Flare", "Velvet", "Horizon", "Chromatic Tide" };
            var rim = new Rim { Width = w, Height = h };
            rim.Shape(6, 48);
            var title = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(7, 9, 14)) };
            root.Children.Add(rim);
            root.Children.Add(title);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));

            var eng = new LightingEngine();
            var s = new LightSettings { Brightness = 92, GlowIntensity = 95, ColorMode = "Custom", CustomColor = "#64E6CB", SecondColor = "#F09B6A", Color3 = "#9C84FF", ColorCount = 3 };
            var frames = new List<BitmapSource>(modes.Length * 12);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);

            for (int m = 0; m < modes.Length; m++)
            {
                s.Mode = modes[m];
                title.Text = modes[m];
                for (int f = 0; f < 12; f++)
                {
                    double t = m * 0.6 + f * (1.0 / fps);
                    var af = new AudioFrame { Bass = 0.65, Mid = 0.55, Treble = 0.45, Energy = 0.68, BassOnset = f < 3 ? 0.85 : 0.25, FluxOnset = 0.6 };
                    rim.ApplyState(eng.Update(af, s, true, 1.0 / fps, t, null));
                    root.UpdateLayout();
                    rtb.Clear();
                    rtb.Render(root);
                    frames.Add(Quantize(rtb));
                }
            }
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
        }

        static void ExportStyleTimingGif(string path, LyricStyleId styleId, List<Line> lines)
        {
            const int w = 520, h = 280;
            const double fps = 20.0;
            const int total = 70;
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(styleId);
            var s = new LightSettings { BackgroundMode = "Aurora", BackgroundIntensity = 48, ShowStageMetadata = false };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 7, 11)) };
            root.Children.Add(host);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));

            var frames = new List<BitmapSource>(total);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int f = 0; f < total; f++)
            {
                double t = 0.6 + f * 0.12;
                host.Sync(lines, LyricTimingKind.WordTimed, t, 0.55, false, null, s, null, "Kıyıda", "Ahenk", true, false, 1);
                host.InvalidateArrange();
                root.InvalidateArrange();
                root.Measure(new Size(w, h));
                root.Arrange(new Rect(0, 0, w, h));
                root.UpdateLayout();
                rtb.Clear();
                rtb.Render(root);
                frames.Add(Quantize(rtb));
            }
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
        }

        static BitmapSource LoadCover(string filePath)
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.UriSource = new Uri(Path.GetFullPath(filePath));
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }

        static BitmapSource MakeCover(Color c1, Color c2)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var g = new LinearGradientBrush(c1, c2, 42);
                dc.DrawRoundedRectangle(g, null, new Rect(0, 0, 240, 240), 14, 14);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(140, 255, 224, 150)), null, new Point(155, 75), 32, 32);
            }
            var rtb = new RenderTargetBitmap(240, 240, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static BitmapSource Quantize(RenderTargetBitmap rtb)
        {
            int w = rtb.PixelWidth;
            int h = rtb.PixelHeight;
            int stride = w * 4;
            byte[] pixels = new byte[stride * h];
            rtb.CopyPixels(pixels, stride, 0);
            var snap = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
            snap.Freeze();
            var fc = new FormatConvertedBitmap();
            fc.BeginInit();
            fc.Source = snap;
            fc.DestinationFormat = PixelFormats.Indexed8;
            fc.DestinationPalette = BitmapPalettes.Halftone256;
            fc.EndInit();
            return fc;
        }

        static void SavePng(BitmapSource src, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(src));
            using (var fs = File.Create(path))
                enc.Save(fs);
        }
    }
}
