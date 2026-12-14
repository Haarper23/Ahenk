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
    internal static class Phase751VisualExporter
    {
        static readonly string DemoLrc =
            "[00:00.80]<00:00.80>Karanlıkta<00:01.60> <00:01.70>yıldızlar<00:02.50> <00:02.70>parlar<00:03.30>\n" +
            "[00:03.40]<00:03.40>Ritmin<00:04.10> <00:04.30>akışı<00:05.10> <00:05.40>ekranları<00:06.50> <00:06.70>sarmalar<00:07.50>\n" +
            "[00:07.60]<00:07.60>Ahenk<00:08.50> <00:08.70>Panorama<00:09.80> <00:10.10>geceye<00:11.30> <00:11.60>ışık<00:12.80> <00:13.10>saçar<00:14.20>";

        public static void ExportAll(string outDir)
        {
            Directory.CreateDirectory(outDir);

            BitmapSource cover = File.Exists("Kiyida.jpg")
                ? LoadCover("Kiyida.jpg")
                : MakeCover(Color.FromRgb(220, 86, 98), Color.FromRgb(42, 78, 152));
            BitmapSource coverAlt = MakeCover(Color.FromRgb(44, 198, 168), Color.FromRgb(32, 46, 98));
            var lines = LrcParser.Parse(DemoLrc);
            var mixed3 = BuildMixed3Displays();

            // 1-10. Desktop App UI PNGs
            ExportWindowSnapshot(Path.Combine(outDir, "player_1280x800.png"), 1280, 800, 0, true, "Aurora", "Silk Current", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır · Spotify", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "player_1440x900.png"), 1440, 900, 0, true, "Aurora", "Silk Current", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır · Spotify", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "player_1920x1080.png"), 1920, 1080, 0, true, "Aurora", "Nebula", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır · Spotify", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "player_compact_820x640.png"), 820, 640, 0, false, "Aurora", "Velvet", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "lighting_studio.png"), 1280, 800, 1, true, "Aurora", "Chromatic Tide", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "lighting_gallery.png"), 1440, 900, 1, true, "Aurora", "Nebula", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "lyrics_studio.png"), 1440, 900, 2, true, "Aurora", "Silk Current", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "scenes_gallery.png"), 1440, 900, 3, true, "Aurora", "Nebula", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "display_profiles.png"), 1440, 900, 4, true, "Aurora", "Horizon", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, mixed3);
            ExportRightQuickPanelZoom(Path.Combine(outDir, "right_quick_panel_12modes.png"), cover, lines, mixed3);

            // 11-14. Status & Isolation State PNGs
            ExportWindowSnapshot(Path.Combine(outDir, "state_loading.png"), 1280, 800, 0, true, "Aurora", "Music Sync", cover, new List<Line>(), LyricsStatusKind.Loading, "Şarkı sözleri aranıyor…", RecoveryAction.None, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "state_error_recovery.png"), 1280, 800, 0, true, "Aurora", "Eclipse", cover, new List<Line>(), LyricsStatusKind.NetworkError, "Söz alınamadı. Yeniden deneyebilir veya LRC seçebilirsin.", RecoveryAction.RetryLookup | RecoveryAction.SelectLrc, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "state_save_error_retry.png"), 1280, 800, 0, true, "Aurora", "Silk Current", cover, lines, LyricsStatusKind.SaveError, "Sözler oturuma eklendi ancak diske kaydedilemedi.", RecoveryAction.RetrySave | RecoveryAction.SelectLrc, true, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "state_idle.png"), 1280, 800, 0, true, "Obsidian", "Static", null, new List<Line>(), LyricsStatusKind.Idle, "Spotify bekleniyor…", RecoveryAction.None, false, mixed3);

            // 15-17. Panorama / Multi-Monitor PNGs
            ExportPanoramaCompositionPng(Path.Combine(outDir, "panorama_mixed_3display.png"), mixed3, new[] { "DISPLAY1", "DISPLAY2", "DISPLAY3" }, 24, "HideBehindBezel", "OuterPerimeter", "SIMULATED 3-DISPLAY PANORAMA (1080x1920 Portrait + 1920x1080 + 1097x617)", lines, cover);
            ExportPanoramaCompositionPng(Path.Combine(outDir, "panorama_bezel_compensation.png"), mixed3, new[] { "DISPLAY1", "DISPLAY2", "DISPLAY3" }, 64, "HideBehindBezel", "OuterPerimeter", "BEZEL COMPENSATION (64px HideBehindBezel · OuterPerimeter Light Mask)", lines, cover);
            ExportPanoramaCompositionPng(Path.Combine(outDir, "panorama_subset_2display.png"), mixed3, new[] { "DISPLAY1", "DISPLAY3" }, 16, "HideBehindBezel", "OuterPerimeter", "DISPLAY SUBSET SELECTION (Display 1 + Display 3 Only · Primary Display Free)", lines, cover);

            // 18-22. Lyrics & Lighting Verification PNGs
            ExportAll12LyricsGridPng(Path.Combine(outDir, "lyrics_all12_grid.png"), lines, cover);
            ExportOnsetBoundaryStripPng(Path.Combine(outDir, "lyrics_onset_boundary_strip.png"), lines);
            ExportTurkishLongLinePng(Path.Combine(outDir, "lyrics_turkish_long_line.png"), cover);
            ExportEstimatedVsRealPng(Path.Combine(outDir, "lyrics_estimated_vs_real.png"));
            ExportLightingMotionComparisonPng(Path.Combine(outDir, "lighting_motion_zero_vs_100.png"));

            // 23-28. Exact 1.0x Real-Time Animated GIFs (with pixel progression logging)
            ExportAlbumTransitionGif1x(Path.Combine(outDir, "album_transition_1x.gif"), cover, coverAlt);
            ExportStyleTimingGif1x(Path.Combine(outDir, "lyrics_constellation_1x.gif"), LyricStyleId.Constellation, lines, cover);
            ExportStyleTimingGif1x(Path.Combine(outDir, "lyrics_cinematic_1x.gif"), LyricStyleId.Cinematic, lines, cover);
            ExportStyleTimingGif1x(Path.Combine(outDir, "lyrics_signature_1x.gif"), LyricStyleId.AhenkSignature, lines, cover);
            ExportMixedPanoramaGif1x(Path.Combine(outDir, "panorama_mixed_3display_1x.gif"), mixed3, lines, cover);
            ExportLightingShowcaseGif1x(Path.Combine(outDir, "lighting_effects_showcase_1x.gif"));

            Console.WriteLine("EXPORT_P751_DONE: 28 real artifacts generated in " + outDir);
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

        static void ExportWindowSnapshot(string path, int width, int height, int pageIdx, bool rightOpen, string bgMode, string lightMode, BitmapSource cover, List<Line> lines, LyricsStatusKind statusKind, string statusMsg, RecoveryAction actions, bool activePlayback, IList<DisplayDescriptor> displays)
        {
            var s = new LightSettings { RightPanelOpen = rightOpen, BackgroundMode = bgMode, Mode = lightMode, Brightness = 88, GlowIntensity = 84, Thickness = 5, OnboardingCompleted = true, LyricStyle = "Constellation" };
            s.SelectedDisplayIds.Add("DISPLAY1"); s.SelectedDisplayIds.Add("DISPLAY2"); s.SelectedDisplayIds.Add("DISPLAY3");
            string presetDir = Path.Combine(Path.GetTempPath(), "AhenkV751P_" + Guid.NewGuid().ToString("N"));
            string sceneDir = Path.Combine(Path.GetTempPath(), "AhenkV751S_" + Guid.NewGuid().ToString("N"));
            var presets = new PresetStore(presetDir);
            var scenes = new SceneStore(sceneDir);
            var win = new StudioWindow(s) { Width = width, Height = height, Left = -32000, Top = -32000, ShowInTaskbar = false };
            try
            {
                win.Show();
                win.RefreshLightingUi(s, presets.GetAll());
                win.RefreshScenes(scenes.GetAll(), "silk-current");
                win.SetCover(cover);
                win.SetSongText(activePlayback ? "Kıyıda" : "Spotify bekleniyor");
                win.SetPlaybackStatus(activePlayback ? "Spotify · Çalıyor" : "Masaüstü medya oturumu hazır");
                win.SetLyricsStatus(statusKind, statusMsg, actions, statusKind != LyricsStatusKind.Ready && statusKind != LyricsStatusKind.Idle && statusKind != LyricsStatusKind.Loading ? "Örnek tanısal ayrıntı (Phase 7.5.1)" : null);
                if (statusKind == LyricsStatusKind.NetworkError)
                    win.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = "Çevrimiçi söz araması zaman aşımına uğradı." });
                win.SetAudioAnalysisStatus("Ses analizi: Local FFT (Simüle · 124 BPM)");
                win.SetPalette(Color.FromRgb(130, 232, 192), Color.FromRgb(234, 193, 129));
                win.SetSettingsOpenForVisualTest(rightOpen);
                win.SelectNavPageForVisualTest(pageIdx);
                var topo = DisplayTopology.BuildLayout(displays, s.SelectedDisplayIds, "Compact", "Center", 24, "HideBehindBezel", "OuterPerimeter");
                MultiDisplayCoordinator.AssignViewportRoles(topo, s);
                win.RefreshDisplayTopology(topo, false, s);
                var eng = new LightingEngine();
                var ls = eng.Update(new AudioFrame { Energy = activePlayback ? 0.74 : 0.0, Bass = activePlayback ? 0.68 : 0.0, Mid = 0.52, Treble = 0.44, BassOnset = 0.60 }, s, activePlayback, 0.032, 4.4, null);
                var snap = activePlayback
                    ? new PlaybackSnapshot { Key = "spotify:track:p751", Title = "Kıyıda", Artist = "Ahenk", SourceLabel = "SPOTIFY  /  ÇALIYOR", Position = 42, Duration = 210, IsPlaying = true, CanToggle = true, CanSeek = true, Cover = cover }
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
                try { Directory.Delete(presetDir, true); } catch { }
                try { Directory.Delete(sceneDir, true); } catch { }
            }
        }

        static void ExportRightQuickPanelZoom(string path, BitmapSource cover, List<Line> lines, IList<DisplayDescriptor> displays)
        {
            string fullTmp = Path.Combine(Path.GetTempPath(), "p751_rqp_" + Guid.NewGuid().ToString("N") + ".png");
            ExportWindowSnapshot(fullTmp, 1280, 800, 0, true, "Aurora", "Silk Current", cover, lines, LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None, true, displays);
            try
            {
                var bi = LoadCover(fullTmp);
                var cropped = new CroppedBitmap(bi, new Int32Rect(1280 - 306, 0, 306, 800));
                SavePng(cropped, path);
            }
            finally
            {
                try { File.Delete(fullTmp); } catch { }
            }
        }

        static void ExportPanoramaCompositionPng(string path, IList<DisplayDescriptor> displays, string[] ids, int bezelPx, string bezelMode, string surroundMode, string caption, List<Line> lines, BitmapSource cover)
        {
            var settings = new LightSettings { Mode = "Horizon", MultiDisplayMode = "Panorama", LyricStyle = "Constellation", BackgroundMode = "Aurora", BackgroundIntensity = 68, ShowStageMetadata = true };
            for (int i = 0; i < ids.Length; i++) settings.SelectedDisplayIds.Add(ids[i]);
            var topo = DisplayTopology.BuildLayout(displays, settings.SelectedDisplayIds, "Compact", "Center", bezelPx, bezelMode, surroundMode);
            MultiDisplayCoordinator.AssignViewportRoles(topo, settings);

            int canvasW = 1280, canvasH = 720;
            var root = new Grid { Width = canvasW, Height = canvasH, Background = new SolidColorBrush(Color.FromRgb(6, 7, 11)) };
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new TextBlock { Text = caption, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.DefaultAccent), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 14) });

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            double scale = 0.25;
            var eng = new LightingEngine();
            var ls = eng.Update(new AudioFrame { Energy = 0.78, Bass = 0.72, Mid = 0.62 }, settings, true, 0.032, 4.6, null);
            var panLight = MultiDisplayCoordinator.ComputePanoramaLight(ls, topo.VirtualSceneSize, "MovingGradient", 4.6, false);

            for (int i = 0; i < topo.ActiveViewports.Count; i++)
            {
                var vp = topo.ActiveViewports[i];
                double pw = Math.Max(160, vp.Display.LogicalBounds.Width * scale);
                double ph = Math.Max(120, vp.Display.LogicalBounds.Height * scale);
                var host = new LyricStageHost { Width = pw, Height = ph, StageAtmosphere = true, PanoramaViewport = vp.ViewportRect, PanoramaVirtualSize = topo.VirtualSceneSize };
                host.SetStyle(LyricStyleId.Constellation);
                host.SetPalette(Color.FromRgb(118, 232, 206), Color.FromRgb(236, 178, 108));
                host.Sync(lines, LyricTimingKind.WordTimed, 4.5, 0.7, false, null, settings, cover, "Kıyıda", "Ahenk", true, false, 1);
                host.InvalidateArrange(); host.Measure(new Size(pw, ph)); host.Arrange(new Rect(0, 0, pw, ph));
                var rim = new Rim { Width = pw, Height = ph };
                rim.SetEdgeViewport(vp);
                rim.Shape(5, 42);
                rim.ApplyState(panLight);

                var card = new Border { Width = pw, Height = ph, Margin = new Thickness(bezelPx > 32 ? 16 : 6), Background = new SolidColorBrush(Color.FromRgb(10, 12, 18)), BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle), BorderThickness = new Thickness(1) };
                var g = new Grid();
                g.Children.Add(host); g.Children.Add(rim);
                g.Children.Add(new TextBlock { Text = "Ekran " + vp.Display.MonitorNumber + " · " + (int)vp.Display.LogicalBounds.Width + "×" + (int)vp.Display.LogicalBounds.Height + " (" + vp.AssignedRole + ")", FontSize = 10, Foreground = Brushes.LightSlateGray, Margin = new Thickness(6, 4, 0, 0) });
                card.Child = g;
                row.Children.Add(card);
            }
            stack.Children.Add(row); root.Children.Add(stack);
            root.Measure(new Size(canvasW, canvasH)); root.Arrange(new Rect(0, 0, canvasW, canvasH)); root.UpdateLayout();
            var rtb = new RenderTargetBitmap(canvasW, canvasH, 96, 96, PixelFormats.Pbgra32); rtb.Render(root);
            SavePng(rtb, path);
        }

        static void ExportAll12LyricsGridPng(string path, List<Line> lines, BitmapSource cover)
        {
            var all = (LyricStyleId[])Enum.GetValues(typeof(LyricStyleId));
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Width = 1440, Height = 860, Background = new SolidColorBrush(Color.FromRgb(6, 8, 12)) };
            var settings = new LightSettings { BackgroundMode = "Aurora", BackgroundIntensity = 48, ShowStageMetadata = false };
            for (int i = 0; i < all.Length; i++)
            {
                var cell = new Border { Margin = new Thickness(6), BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(10, 12, 18)) };
                var g = new Grid();
                var h = new LyricStageHost { StageAtmosphere = true };
                h.SetStyle(all[i]);
                h.Sync(lines, LyricTimingKind.WordTimed, 4.6, 0.65, false, null, settings, cover, "Kıyıda", "Ahenk", true, false, 1);
                g.Children.Add(h);
                g.Children.Add(new TextBlock { Text = all[i].ToString(), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, Margin = new Thickness(8, 5, 0, 0) });
                cell.Child = g;
                grid.Children.Add(cell);
            }
            grid.Measure(new Size(1440, 860)); grid.Arrange(new Rect(0, 0, 1440, 860)); grid.UpdateLayout();
            var rtb = new RenderTargetBitmap(1440, 860, 96, 96, PixelFormats.Pbgra32); rtb.Render(grid);
            SavePng(rtb, path);
        }

        static void ExportOnsetBoundaryStripPng(string path, List<Line> lines)
        {
            double[] ts = new[] { 1.660, 1.699, 1.700, 1.740, 1.850 };
            string[] labels = new[] { "-40 ms (1.660s GAP)", "-1 ms (1.699s GAP)", "0 ms (1.700s ONSET)", "+40 ms (1.740s ACTIVE)", "+150 ms (1.850s HOLD)" };
            var strip = new StackPanel { Orientation = Orientation.Horizontal, Width = 1400, Height = 290, Background = new SolidColorBrush(Color.FromRgb(7, 9, 13)) };
            var settings = new LightSettings { BackgroundMode = "Obsidian", ShowStageMetadata = false };
            for (int i = 0; i < ts.Length; i++)
            {
                var b = new Border { Width = 270, Height = 270, Margin = new Thickness(5, 10, 5, 10), Background = new SolidColorBrush(Color.FromRgb(11, 14, 21)), BorderBrush = AhenkDesignSystem.FrozenBrush(i >= 2 ? AhenkTokens.Success : AhenkTokens.BorderSubtle), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) };
                var g = new Grid();
                var h = new LyricStageHost { StageAtmosphere = false };
                h.SetStyle(LyricStyleId.Constellation);
                h.Sync(lines, LyricTimingKind.WordTimed, ts[i], 0.55, false, null, settings, null, "Test", "Ahenk", true, true, 1 + i);
                g.Children.Add(h);
                h.InvalidateArrange(); h.Measure(new Size(268, 268)); h.Arrange(new Rect(0, 0, 268, 268)); h.UpdateLayout();
                string lbl = labels[i] + " | Active=" + (h.LastDiagnostics.HasVisualActiveHighlight ? h.LastDiagnostics.ActiveVisualWordText : "<none>");
                g.Children.Add(new TextBlock { Text = lbl, FontSize = 10.5, Foreground = Brushes.LightCyan, Margin = new Thickness(8, 6, 8, 0), VerticalAlignment = VerticalAlignment.Top });
                b.Child = g;
                strip.Children.Add(b);
            }
            strip.Measure(new Size(1400, 290)); strip.Arrange(new Rect(0, 0, 1400, 290)); strip.UpdateLayout();
            var rtb = new RenderTargetBitmap(1400, 290, 96, 96, PixelFormats.Pbgra32); rtb.Render(strip);
            SavePng(rtb, path);
        }

        static void ExportTurkishLongLinePng(string path, BitmapSource cover)
        {
            var longTr = LrcParser.Parse("[00:01.00]<00:01.00>Şehrin <00:01.70>ıssız <00:02.40>sokaklarında <00:03.20>süzülen <00:04.00>gümüş <00:04.80>ışıkların <00:05.60>ahengi");
            var host = new LyricStageHost { Width = 1280, Height = 540, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.AhenkSignature);
            host.Sync(longTr, LyricTimingKind.WordTimed, 2.65, 0.65, false, null, new LightSettings { BackgroundMode = "Aurora" }, cover, "Türkçe Uzun Satır", "Ahenk", true, false, 1);
            var root = new Grid { Width = 1280, Height = 540, Background = new SolidColorBrush(Color.FromRgb(7, 9, 13)) };
            root.Children.Add(host);
            root.Measure(new Size(1280, 540)); root.Arrange(new Rect(0, 0, 1280, 540)); root.UpdateLayout();
            var rtb = new RenderTargetBitmap(1280, 540, 96, 96, PixelFormats.Pbgra32); rtb.Render(root);
            SavePng(rtb, path);
        }

        static void ExportEstimatedVsRealPng(string path)
        {
            var realLines = LrcParser.Parse("[00:01.00]<00:01.00>Gerçek <00:01.90>kelime <00:02.80>senkronu");
            var estLines = WordTimingEstimator.Estimate(LrcParser.Parse("[00:01.00]Tahmini kelime senkronu"), 100, 0.8);
            var g = new Grid { Width = 1200, Height = 460, Background = new SolidColorBrush(Color.FromRgb(8, 10, 15)) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var s = new LightSettings { BackgroundMode = "Obsidian", ShowStageMetadata = false };
            for (int c = 0; c < 2; c++)
            {
                var host = new LyricStageHost { StageAtmosphere = false };
                host.SetStyle(LyricStyleId.KineticTypography);
                host.Sync(c == 0 ? realLines : estLines, c == 0 ? LyricTimingKind.WordTimed : LyricTimingKind.EstimatedWord, 2.0, 0.6, false, null, s, null, "Test", "Ahenk", true, false, 1);
                var box = new Border { Margin = new Thickness(12), BorderBrush = AhenkDesignSystem.FrozenBrush(c == 0 ? AhenkTokens.Success : AhenkTokens.Warning), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) };
                var inner = new Grid();
                inner.Children.Add(host);
                inner.Children.Add(new TextBlock { Text = c == 0 ? "GERÇEK KELİME ZAMANLI (WordTimed)" : "TAHMİNİ KELİME ZAMANLI (EstimatedWord — Etiketli)", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, Margin = new Thickness(12, 10, 0, 0) });
                box.Child = inner; Grid.SetColumn(box, c); g.Children.Add(box);
            }
            g.Measure(new Size(1200, 460)); g.Arrange(new Rect(0, 0, 1200, 460)); g.UpdateLayout();
            var rtb = new RenderTargetBitmap(1200, 460, 96, 96, PixelFormats.Pbgra32); rtb.Render(g);
            SavePng(rtb, path);
        }

        static void ExportLightingMotionComparisonPng(string path)
        {
            var g = new Grid { Width = 1200, Height = 460, Background = new SolidColorBrush(Color.FromRgb(7, 9, 13)) };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition());
            int[] mis = new[] { 0, 100 };
            for (int c = 0; c < 2; c++)
            {
                var rim = new Rim { Width = 570, Height = 420 };
                rim.Shape(8, 55);
                var eng = new LightingEngine();
                var s = new LightSettings { Mode = "Photon", MotionIntensity = mis[c], Brightness = 95, GlowIntensity = 95, ColorMode = "Custom", CustomColor = "#64E6CB", SecondColor = "#F09B6A", ColorCount = 3 };
                var af = new AudioFrame { HasSpectrum = true, Energy = 0.80, Bass = 0.78, Mid = 0.65, Treble = 0.55, BassOnset = 0.85, FluxOnset = 0.72 };
                LightState st = null;
                for (int k = 0; k < 45; k++) st = eng.Update(af, s, true, 0.04, k * 0.04, null);
                rim.ApplyState(st);
                var cell = new Grid { Margin = new Thickness(12), Background = new SolidColorBrush(Color.FromRgb(10, 12, 18)) };
                cell.Children.Add(rim);
                cell.Children.Add(new TextBlock { Text = c == 0 ? "PHOTON — MotionIntensity = 0 (Sabit / Hareket Durdurulmuş)" : "PHOTON — MotionIntensity = 100 (Aktif Gezinen Parçacıklar)", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                Grid.SetColumn(cell, c); g.Children.Add(cell);
            }
            g.Measure(new Size(1200, 460)); g.Arrange(new Rect(0, 0, 1200, 460)); g.UpdateLayout();
            var rtb = new RenderTargetBitmap(1200, 460, 96, 96, PixelFormats.Pbgra32); rtb.Render(g);
            SavePng(rtb, path);
        }

        static void ExportAlbumTransitionGif1x(string path, BitmapSource c1, BitmapSource c2)
        {
            const int w = 480, h = 280; const double fps = 24.0; const int total = 48; // exact 2.00s @ 1.0x
            var aurora = new AuroraAmbientBackground { Width = w, Height = h };
            var imgPrev = new Image { Width = 156, Height = 156, Source = c1, Stretch = Stretch.Uniform };
            var imgNext = new Image { Width = 156, Height = 156, Source = c2, Stretch = Stretch.Uniform };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(8, 10, 15)) };
            root.Children.Add(aurora); root.Children.Add(imgPrev); root.Children.Add(imgNext);
            root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h));
            var frames = new List<BitmapSource>(total); var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int f = 0; f < total; f++)
            {
                double u = Math.Max(0.0, Math.Min(1.0, (f / fps - 0.35) / 1.0));
                imgPrev.Opacity = 1.0 - u; imgNext.Opacity = u;
                double s = 0.94 + 0.06 * u;
                imgNext.RenderTransformOrigin = new Point(0.5, 0.5); imgNext.RenderTransform = new ScaleTransform(s, s);
                aurora.ApplyState("Aurora", 68, 50, true, 65, 80, "#64E6CB", false, 0.65, 1.0 / fps);
                root.UpdateLayout(); rtb.Clear(); rtb.Render(root); frames.Add(Quantize(rtb));
            }
            WriteAndLogGif("album_transition_1x.gif", path, frames, fps);
        }

        static void ExportStyleTimingGif1x(string path, LyricStyleId styleId, List<Line> lines, BitmapSource cover)
        {
            const int w = 520, h = 280; const double fps = 20.0; const int total = 80; // exact 4.00s @ 1.0x
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true, FixedStepDtSeconds = 1.0 / fps };
            host.SetStyle(styleId);
            var s = new LightSettings { BackgroundMode = "Aurora", BackgroundIntensity = 48, ShowStageMetadata = false };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 7, 11)) };
            root.Children.Add(host); root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h));
            var frames = new List<BitmapSource>(total); var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int f = 0; f < total; f++)
            {
                double t = 0.8 + f / fps; // EXACT 1.0x speed!
                host.Sync(lines, LyricTimingKind.WordTimed, t, 0.58, false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                host.InvalidateArrange(); root.InvalidateArrange(); root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout();
                rtb.Clear(); rtb.Render(root); frames.Add(Quantize(rtb));
            }
            WriteAndLogGif(Path.GetFileName(path), path, frames, fps);
        }

        static void ExportMixedPanoramaGif1x(string path, IList<DisplayDescriptor> displays, List<Line> lines, BitmapSource cover)
        {
            const int w = 680, h = 320; const double fps = 20.0; const int total = 70; // exact 3.50s @ 1.0x
            var s = new LightSettings { Mode = "Silk Current", LyricStyle = "Constellation", BackgroundMode = "Aurora", BackgroundIntensity = 60, Brightness = 92, GlowIntensity = 90 };
            var topo = DisplayTopology.BuildLayout(displays, new List<string> { "DISPLAY1", "DISPLAY2", "DISPLAY3" }, "Compact", "Center", 24, "HideBehindBezel", "OuterPerimeter");
            var eng = new LightingEngine();
            var h1 = new LyricStageHost { Width = 140, Height = 240, PanoramaViewport = topo.ActiveViewports[0].ViewportRect, PanoramaVirtualSize = topo.VirtualSceneSize, StageAtmosphere = true, FixedStepDtSeconds = 1.0 / fps };
            var h2 = new LyricStageHost { Width = 260, Height = 150, PanoramaViewport = topo.ActiveViewports[1].ViewportRect, PanoramaVirtualSize = topo.VirtualSceneSize, StageAtmosphere = true, FixedStepDtSeconds = 1.0 / fps };
            var h3 = new LyricStageHost { Width = 150, Height = 90, PanoramaViewport = topo.ActiveViewports[2].ViewportRect, PanoramaVirtualSize = topo.VirtualSceneSize, StageAtmosphere = true, FixedStepDtSeconds = 1.0 / fps };
            var r1 = new Rim { Width = 140, Height = 240 }; r1.SetEdgeViewport(topo.ActiveViewports[0]); r1.Shape(5, 42);
            var r2 = new Rim { Width = 260, Height = 150 }; r2.SetEdgeViewport(topo.ActiveViewports[1]); r2.Shape(5, 42);
            var r3 = new Rim { Width = 150, Height = 90 }; r3.SetEdgeViewport(topo.ActiveViewports[2]); r3.Shape(5, 42);
            h1.SetStyle(LyricStyleId.Constellation); h2.SetStyle(LyricStyleId.Constellation); h3.SetStyle(LyricStyleId.Constellation);

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(WrapPan(h1, r1)); row.Children.Add(WrapPan(h2, r2)); row.Children.Add(WrapPan(h3, r3));
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(5, 6, 9)) };
            root.Children.Add(row); root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h));

            var frames = new List<BitmapSource>(total); var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int f = 0; f < total; f++)
            {
                double t = 3.2 + f / fps; // EXACT 1.0x speed!
                var ls = eng.Update(new AudioFrame { Energy = 0.72, Bass = 0.68, Mid = 0.56, BassOnset = (f % 10 == 0) ? 0.85 : 0.2 }, s, true, 1.0 / fps, t, null);
                var pan = MultiDisplayCoordinator.ComputePanoramaLight(ls, topo.VirtualSceneSize, "MovingGradient", t, false);
                r1.ApplyState(pan); r2.ApplyState(pan); r3.ApplyState(pan);
                h1.Sync(lines, LyricTimingKind.WordTimed, t, 0.6, false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                h2.Sync(lines, LyricTimingKind.WordTimed, t, 0.6, false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                h3.Sync(lines, LyricTimingKind.WordTimed, t, 0.6, false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                h1.InvalidateArrange(); h2.InvalidateArrange(); h3.InvalidateArrange();
                root.InvalidateArrange(); root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout();
                rtb.Clear(); rtb.Render(root); frames.Add(Quantize(rtb));
            }
            WriteAndLogGif("panorama_mixed_3display_1x.gif", path, frames, fps);
        }

        static Border WrapPan(LyricStageHost h, Rim r)
        {
            var g = new Grid(); g.Children.Add(h); g.Children.Add(r);
            return new Border { Child = g, Margin = new Thickness(5), Background = new SolidColorBrush(Color.FromRgb(8, 10, 15)), BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle), BorderThickness = new Thickness(1) };
        }

        static void ExportLightingShowcaseGif1x(string path)
        {
            const int w = 480, h = 260; const double fps = 20.0;
            string[] modes = new[] { "Music Sync", "Aurora", "Silk Current", "Nebula", "Eclipse", "Photon", "Solar Flare", "Horizon" };
            var rim = new Rim { Width = w, Height = h }; rim.Shape(6, 48);
            var title = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(7, 9, 14)) };
            root.Children.Add(rim); root.Children.Add(title);
            root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h));
            var eng = new LightingEngine();
            var s = new LightSettings { Brightness = 92, GlowIntensity = 95, MotionIntensity = 100, ColorMode = "Custom", CustomColor = "#64E6CB", SecondColor = "#F09B6A", Color3 = "#9C84FF", ColorCount = 3 };
            var frames = new List<BitmapSource>(modes.Length * 10);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            double t = 0;
            for (int m = 0; m < modes.Length; m++)
            {
                s.Mode = modes[m]; title.Text = modes[m];
                for (int f = 0; f < 10; f++)
                {
                    t += 1.0 / fps;
                    var af = new AudioFrame { HasSpectrum = true, Bass = 0.65, Mid = 0.55, Treble = 0.45, Energy = 0.68, BassOnset = f < 3 ? 0.85 : 0.25, FluxOnset = 0.6 };
                    rim.ApplyState(eng.Update(af, s, true, 1.0 / fps, t, null));
                    root.UpdateLayout(); rtb.Clear(); rtb.Render(root); frames.Add(Quantize(rtb));
                }
            }
            WriteAndLogGif("lighting_effects_showcase_1x.gif", path, frames, fps);
        }

        static void WriteAndLogGif(string label, string path, IList<BitmapSource> frames, double fps)
        {
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
            int changingPairs = 0;
            for (int i = 1; i < frames.Count; i++)
            {
                if (HasFrameDelta(frames[i - 1], frames[i])) changingPairs++;
            }
            long bytes = File.Exists(path) ? new FileInfo(path).Length : 0;
            Console.WriteLine(string.Format("  GIF_VERIFY|{0}|frames={1}|fps={2:F1}|dur={3:F2}s|changingPairs={4}/{5}|bytes={6}",
                label, frames.Count, fps, frames.Count / fps, changingPairs, Math.Max(1, frames.Count - 1), bytes));
        }

        static bool HasFrameDelta(BitmapSource a, BitmapSource b)
        {
            int w = a.PixelWidth, h = a.PixelHeight;
            byte[] ba = new byte[w * h]; byte[] bb = new byte[w * h];
            a.CopyPixels(ba, w, 0); b.CopyPixels(bb, w, 0);
            for (int i = 0; i < ba.Length; i++) if (ba[i] != bb[i]) return true;
            return false;
        }

        static BitmapSource LoadCover(string filePath)
        {
            var bi = new BitmapImage(); bi.BeginInit(); bi.UriSource = new Uri(Path.GetFullPath(filePath)); bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit(); bi.Freeze(); return bi;
        }

        static BitmapSource MakeCover(Color c1, Color c2)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new LinearGradientBrush(c1, c2, 42), null, new Rect(0, 0, 240, 240), 14, 14);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(140, 255, 224, 150)), null, new Point(155, 75), 32, 32);
            }
            var rtb = new RenderTargetBitmap(240, 240, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze(); return rtb;
        }

        static BitmapSource Quantize(RenderTargetBitmap rtb)
        {
            int w = rtb.PixelWidth, h = rtb.PixelHeight, stride = w * 4;
            byte[] pixels = new byte[stride * h];
            rtb.CopyPixels(pixels, stride, 0);
            var snap = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
            snap.Freeze();
            var fc = new FormatConvertedBitmap();
            fc.BeginInit(); fc.Source = snap; fc.DestinationFormat = PixelFormats.Indexed8; fc.DestinationPalette = BitmapPalettes.Halftone256; fc.EndInit();
            return fc;
        }

        static void SavePng(BitmapSource src, string path)
        {
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(src));
            using (var fs = File.Create(path)) enc.Save(fs);
        }
    }
}
