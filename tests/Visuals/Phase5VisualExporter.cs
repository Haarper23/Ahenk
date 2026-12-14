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
    internal static class Phase5VisualExporter
    {
        static readonly string DemoLrc =
            "[00:00.00]<00:00.00>Karanlıkta <00:00.80>parlayan <00:01.60>yıldızlar\n" +
            "[00:03.00]<00:03.00>Ritmin <00:03.65>akışı <00:04.40>ekranları <00:05.30>sarmalar\n" +
            "[00:06.80]<00:06.80>Ahenk <00:07.60>Panorama <00:08.50>geceye <00:09.40>ışık <00:10.10>saçar";

        internal static void ExportCanvas(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var image = BitmapFrame.Create(new Uri(Path.GetFullPath("Kiyida.jpg")), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            image.Freeze();
            var doc = LrcParser.ParseDocument(DemoLrc, "Demo");
            foreach (var sz in new[] { new Size(1100,620), new Size(420,740) })
            {
                var host = new LyricStageHost { Width = sz.Width, Height = sz.Height, StageAtmosphere = true };
                host.SetStyle(LyricStyleId.AlbumCanvas);
                host.SetPalette(Color.FromRgb(255,190,117), Color.FromRgb(141,118,222));
                var root = new Grid { Width = sz.Width, Height = sz.Height, Background = new SolidColorBrush(Color.FromRgb(8,9,14)) };
                root.Children.Add(host);
                root.Measure(sz);
                root.Arrange(new Rect(sz));
                var settings = new LightSettings { BackgroundMode = "Aurora", ShowStageMetadata = true };
                var bmp = new RenderTargetBitmap((int)sz.Width,(int)sz.Height,96,96,PixelFormats.Pbgra32);
                for (int i = 0; i < 3; i++)
                {
                    host.Sync(doc.Lines, doc.TimingKind, 3.9 + .1*i, .52, false, null, settings, image,
                        sz.Width > 500 ? "Kıyıda" : "Kıyıda · Gecenin Sonundaki İlk Işık (Canlı Performans)", "Ahenk", true, false, 1);
                    root.UpdateLayout();
                    bmp.Clear();
                    bmp.Render(root);
                }
                SavePng(bmp, Path.Combine(outDir, "canvas-" + sz.Width + ".png"));
            }
        }

        public static void ExportPlayer(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var cover = BitmapFrame.Create(new Uri(Path.GetFullPath("Kiyida.jpg")), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var lines = LrcParser.Parse(DemoLrc);
            ExportSimulatedPanoramaGif(Path.Combine(outDir,"silk.gif"), BuildSimulated3Displays(), lines, cover, mode: "Silk Current");
            ExportAlbum(Path.Combine(outDir,"intro.png"), cover, 960, 540, true);
            ExportStudioPage(Path.Combine(outDir,"player.png"),0,true,"Aurora",cover,lines,"Ahenk","Kıyıda","SPOTIFY  /  ÇALIYOR","Kelime senkronlu sözler hazır");
            ExportStudioPage(Path.Combine(outDir,"compact.png"),0,false,"Aurora",cover,lines,"Ahenk","Kıyıda","SPOTIFY  /  ÇALIYOR","Kelime senkronlu sözler hazır",captureWidth:520,captureHeight:700);
            ExportStudioPage(Path.Combine(outDir,"idle.png"),0,true,"Aurora",null,null,"","Spotify bekleniyor","BEKLEMEDE","Spotify masaüstünden bir şarkı başlat.");
        }

        public static void ExportAll(string outDir)
        {
            string[] subdirs = new[]
            {
                "01-now-playing",
                "02-lighting-studio",
                "03-lyrics-studio",
                "04-scenes",
                "05-displays-and-panorama",
                "06-settings",
                "07-mini-player",
                "08-tray-flyout",
                "09-onboarding",
                "10-multi-monitor-modes",
                "11-motion-gifs",
                "12-typography-audit",
                "13-spotify-validation"
            };
            Directory.CreateDirectory(outDir);
            for (int i = 0; i < subdirs.Length; i++)
                Directory.CreateDirectory(Path.Combine(outDir, subdirs[i]));

            var cover = BuildGradientCover(Color.FromRgb(226, 78, 92), Color.FromRgb(48, 86, 178), 320);
            if (File.Exists("Kiyida.jpg"))
            {
                var demo = BitmapFrame.Create(new Uri(Path.GetFullPath("Kiyida.jpg")), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                ExportAlbum(Path.Combine(outDir, "01-now-playing", "album_stage.png"), demo, 1280, 720);
                ExportAlbum(Path.Combine(outDir, "01-now-playing", "album_portrait.png"), demo, 480, 800);
                ExportStudioPage(Path.Combine(outDir, "01-now-playing", "kiyida.png"), 0, true, "Aurora", demo, LrcParser.Parse(DemoLrc), "Ahenk", "Kıyıda", "DEMO", "Kelime senkronlu sözler hazır");
                ExportStudioPage(Path.Combine(outDir, "01-now-playing", "kiyida_compact.png"), 0, true, "Aurora", demo, LrcParser.Parse(DemoLrc), "Ahenk", "Kıyıda", "DEMO", "Kelime senkronlu sözler hazır", captureWidth: 520, captureHeight: 700);
            }
            var lines = LrcParser.Parse(DemoLrc);
            var sim3 = BuildSimulated3Displays();

            // 01 Now Playing variants
            ExportStudioPage(Path.Combine(outDir, "01-now-playing", "now_playing_obsidian.png"), 0, true, "Obsidian", cover, lines, "The Weeknd", "Starboy", "SPOTIFY  /  ÇALIYOR", "Kelime senkronlu sözler hazır (LRCLIB · Yüksek güven)");
            ExportStudioPage(Path.Combine(outDir, "01-now-playing", "now_playing_aurora.png"), 0, true, "Aurora", cover, lines, "Daft Punk", "Veridis Quo", "SPOTIFY  /  ÇALIYOR", "Kelime senkronlu sözler hazır");
            ExportStudioPage(Path.Combine(outDir, "01-now-playing", "now_playing_right_panel_closed.png"), 0, false, "Aurora", cover, lines, "Mabel Matiz", "Mühür", "SPOTIFY  /  ÇALIYOR", "Satır senkronlu sözler hazır");

            // 02 Lighting Studio
            ExportStudioPage(Path.Combine(outDir, "02-lighting-studio", "lighting_studio_overview.png"), 1, true, "Aurora", cover, lines, "Ahenk Demo", "Kıyıda", "DEMO  /  KIYIDA", "Yerel ses ve 16-bant spektrum aktif", 2);

            // 03 Lyrics Studio
            ExportStudioPage(Path.Combine(outDir, "03-lyrics-studio", "lyrics_studio_overview.png"), 2, true, "Aurora", cover, lines, "Ahenk Demo", "Kıyıda", "DEMO  /  KIYIDA", "Kelime senkronlu · 12 stil önizlemesi aktif");

            // 04 Scenes
            ExportStudioPage(Path.Combine(outDir, "04-scenes", "scenes_gallery.png"), 3, true, "Aurora", cover, lines, "Ahenk Demo", "Kıyıda", "DEMO  /  KIYIDA", "Sahne koleksiyonu hazır");

            // 05 Displays & Panorama
            ExportStudioPage(Path.Combine(outDir, "05-displays-and-panorama", "displays_panorama_center.png"), 4, true, "Aurora", cover, lines, "Ahenk Demo", "Kıyıda", "DEMO  /  KIYIDA", "AHENK Panorama topoloji editörü", 0, sim3);
            ExportSimulatedPanoramaComposite(Path.Combine(outDir, "05-displays-and-panorama", "SIMULATED_panorama_3_monitors_5760x1080.png"), sim3, new List<string> { "SIM1", "SIM2", "SIM3" }, "Compact", "Panorama", "OuterPerimeter", lines, cover, "SIMULATED · 3 MONITOR CONTINUOUS PANORAMA (5760x1080 Logical)");
            ExportSimulatedPanoramaComposite(Path.Combine(outDir, "05-displays-and-panorama", "SIMULATED_panorama_1_plus_3_compact.png"), sim3, new List<string> { "SIM1", "SIM3" }, "Compact", "Panorama", "OuterPerimeter", lines, cover, "SIMULATED · NON-ADJACENT 1+3 COMPACT STITCH (3840x1080)");

            // 06 Settings & About
            ExportStudioPage(Path.Combine(outDir, "06-settings", "settings_aurora_controls.png"), 5, true, "Aurora", cover, lines, "Ahenk Demo", "Kıyıda", "DEMO  /  KIYIDA", "Arka plan ve deneyim ayarları");
            ExportStudioPage(Path.Combine(outDir, "06-settings", "about_page.png"), 6, false, "Obsidian", cover, lines, "Ahenk Demo", "Kıyıda", "DEMO  /  KIYIDA", "Ahenk 0.5.0 · Phase 5");

            // 07 Mini Player
            ExportMiniPlayer(Path.Combine(outDir, "07-mini-player", "mini_player_compact.png"), "Compact", cover);
            ExportMiniPlayer(Path.Combine(outDir, "07-mini-player", "mini_player_horizontal.png"), "Horizontal", cover);
            ExportMiniPlayer(Path.Combine(outDir, "07-mini-player", "mini_player_cover_focus.png"), "CoverFocus", cover);

            // 08 Tray Flyout
            ExportTrayFlyout(Path.Combine(outDir, "08-tray-flyout", "tray_flyout_dark.png"), cover, sim3);

            // 09 Onboarding
            ExportOnboardingState(Path.Combine(outDir, "09-onboarding", "onboarding_step_welcome.png"), 0, sim3, cover);
            ExportOnboardingState(Path.Combine(outDir, "09-onboarding", "onboarding_step_displays.png"), 3, sim3, cover);
            ExportOnboardingState(Path.Combine(outDir, "09-onboarding", "onboarding_step_finish.png"), 5, sim3, cover);

            // 10 Multi-monitor modes
            ExportSimulatedPanoramaComposite(Path.Combine(outDir, "10-multi-monitor-modes", "SIMULATED_mode_mirror.png"), sim3, new List<string> { "SIM1", "SIM2" }, "Compact", "Mirror", "AllScreens", lines, cover, "SIMULATED · MULTI-DISPLAY MIRROR MODE (2 MONITORS)");
            ExportSimulatedPanoramaComposite(Path.Combine(outDir, "10-multi-monitor-modes", "SIMULATED_mode_studio.png"), sim3, new List<string> { "SIM1", "SIM2", "SIM3" }, "Compact", "Studio", "OuterPerimeter", lines, cover, "SIMULATED · MULTI-DISPLAY STUDIO MODE (COVER + LYRICS + AMBIENT)");

            // 11 Motion GIFs (reusable single RTB + QuantizeIndexed8)
            ExportDirections(Path.Combine(outDir,"05-displays-and-panorama","SIMULATED_directions.png"), lines);
            ExportAuroraMotionGif(Path.Combine(outDir, "11-motion-gifs", "aurora_now_playing_transition.gif"), cover);
            var flow = LrcParser.ParseDocument(DemoLrc + "\n[00:11.00]<00:11.00>Bir <00:11.75>dalga <00:12.30>gibi <00:13.10>geçer <00:14.00>zaman", "Panorama").Lines;
            ExportSimulatedPanoramaGif(Path.Combine(outDir, "11-motion-gifs", "SIMULATED_fullscreen.gif"), sim3, flow, cover, 1);
            ExportSimulatedPanoramaGif(Path.Combine(outDir, "11-motion-gifs", "SIMULATED_karaoke.gif"), sim3, flow, cover, 1, LyricStyleId.Cinematic);
            ExportSimulatedPanoramaGif(Path.Combine(outDir, "11-motion-gifs", "SIMULATED_panorama_3mon_scroll.gif"), sim3, flow, cover);
            ExportSimulatedPanoramaGif(Path.Combine(outDir, "11-motion-gifs", "twin-comets.gif"), sim3, flow, cover, mode: "Twin Comets");
            ExportSimulatedPanoramaGif(Path.Combine(outDir, "11-motion-gifs", "prism-tide.gif"), sim3, flow, cover, mode: "Prism Tide");
            ExportSimulatedPanoramaGif(Path.Combine(outDir, "11-motion-gifs", "SIMULATED_panorama_2mon_scroll.gif"), sim3, flow, cover, 2);

            // 12 Typography & Accent contrast audit
            ExportAccentContrastAudit(Path.Combine(outDir, "12-typography-audit", "accent_contrast_palette_audit.png"));

            // 13 Spotify Lyrics States validation
            ExportStudioPage(Path.Combine(outDir, "13-spotify-validation", "spotify_state_loading.png"), 0, true, "Aurora", cover, new List<Line>(), "Mabel Matiz", "Mühür", "SPOTIFY  /  ÇALIYOR", "Şarkı sözleri aranıyor (LRCLIB)…");
            ExportStudioPage(Path.Combine(outDir, "13-spotify-validation", "spotify_state_ready.png"), 0, true, "Aurora", cover, lines, "The Weeknd", "Starboy", "SPOTIFY  /  ÇALIYOR", "Kelime senkronlu sözler hazır (LRCLIB · Yüksek güven)");
            ExportStudioPage(Path.Combine(outDir, "13-spotify-validation", "spotify_state_not_found.png"), 0, true, "Obsidian", cover, new List<Line>(), "Bilinmeyen Kayıt", "Canlı Konser", "SPOTIFY  /  ÇALIYOR", "Bu parça için senkronlu söz bulunamadı. 'Sözleri Yeniden Ara' veya 'LRC Dosyası Seç' kullanabilirsiniz.");
            ExportStudioPage(Path.Combine(outDir, "13-spotify-validation", "spotify_state_waiting.png"), 0, true, "Obsidian", null, new List<Line>(), "Spotify Bekleniyor", "Parça başlatın", "SPOTIFY  /  BEKLEMEDE", "Spotify masaüstünden bir şarkı başlatın veya 'Demoyu aç' ile test edin.");

            Console.WriteLine("Exported Phase 5 visuals to " + outDir);
        }

        static List<DisplayDescriptor> BuildSimulated3Displays()
        {
            return new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "SIM1", FriendlyName = "SIMULATED Sol", MonitorNumber = 1, IsPrimary = true, IsConnected = true, IsSimulated = true, DpiScale = 1.0, LogicalBounds = new Rect(0, 0, 1920, 1080), PhysicalBounds = new Rect(0, 0, 1920, 1080) },
                new DisplayDescriptor { DeviceId = "SIM2", FriendlyName = "SIMULATED Orta", MonitorNumber = 2, IsPrimary = false, IsConnected = true, IsSimulated = true, DpiScale = 1.0, LogicalBounds = new Rect(1920, 0, 1920, 1080), PhysicalBounds = new Rect(1920, 0, 1920, 1080) },
                new DisplayDescriptor { DeviceId = "SIM3", FriendlyName = "SIMULATED Sağ", MonitorNumber = 3, IsPrimary = false, IsConnected = true, IsSimulated = true, DpiScale = 1.0, LogicalBounds = new Rect(3840, 0, 1920, 1080), PhysicalBounds = new Rect(3840, 0, 1920, 1080) }
            };
        }

        static void ExportStudioPage(string path, int pageIdx, bool rightOpen, string bgMode, BitmapSource cover, List<Line> lines, string artist, string title, string sourceLabel, string statusMsg, int lightingSection = 0, IList<DisplayDescriptor> simDisplays = null, int captureWidth = 1280, int captureHeight = 800)
        {
            var s = new LightSettings
            {
                RightPanelOpen = rightOpen,
                BackgroundMode = bgMode,
                OnboardingCompleted = true,
                Mode = "Aurora",
                LyricStyle = "Constellation"
            };
            var scenes = new SceneStore(Path.Combine(Path.GetTempPath(), "AhenkVis5Scenes_" + Guid.NewGuid().ToString("N")));
            var presets = new PresetStore(Path.Combine(Path.GetTempPath(), "AhenkVis5Presets_" + Guid.NewGuid().ToString("N")));

            var win = new StudioWindow(s) { Width = captureWidth, Height = captureHeight, Left = -32000, Top = -32000, ShowInTaskbar = false };
            try
            {
                win.Show();
                win.RefreshLightingUi(s, presets.GetAll());
                win.RefreshScenes(scenes.GetAll(), s.ActiveSceneId);
                // Capture the settled cover independently of the compositor clock.
                bool reduced = s.ReducedMotion;
                s.ReducedMotion = true;
                win.SetCover(cover);
                s.ReducedMotion = reduced;
                win.SetSongText(title + " · " + artist);
                win.SetStatus(statusMsg);
                win.SetAudioAnalysisStatus("Ses analizi: Local FFT (Simüle spektrum · 128 BPM)");
                win.SetPalette(Color.FromRgb(236, 94, 114), Color.FromRgb(76, 134, 245));
                win.SetSettingsOpenForVisualTest(rightOpen);
                win.SelectNavPageForVisualTest(pageIdx);
                if (pageIdx == 1) win.SelectLightingSectionForVisualTest(lightingSection);
                if (simDisplays != null)
                {
                    var ids = new List<string>();
                    for (int d = 0; d < simDisplays.Count; d++) ids.Add(simDisplays[d].DeviceId);
                    s.SelectedDisplayIds = ids;
                    var topo = DisplayTopology.BuildLayout(simDisplays, ids, s.PanoramaLayoutMode, s.PanoramaAlignment, s.PanoramaBezelPx, s.PanoramaBezelMode, s.SurroundBorderMode);
                    MultiDisplayCoordinator.AssignViewportRoles(topo, s);
                    win.RefreshDisplayTopology(topo, false, s);
                }

                var eng = new LightingEngine();
                var ls = eng.Update(new AudioFrame { Energy = 0.72, Bass = 0.65, Mid = 0.55, Treble = 0.48 }, s, true, 0.032, 3.8, null);
                var snap = new PlaybackSnapshot
                {
                    Key = "controlled-playback",
                    CanSkipPrevious = true,
                    CanSkipNext = true,
                    Title = title,
                    Artist = artist,
                    SourceLabel = sourceLabel,
                    Position = 42,
                    Duration = 210,
                    IsPlaying = true,
                    CanToggle = true,
                    CanSeek = true,
                    Cover = cover
                };
                if (pageIdx == 0 && cover == null)
                    snap = new PlaybackSnapshot { Title = title, SourceLabel = sourceLabel };
                win.ApplyLightState(ls);
                win.SetTimelineLyrics(lines, 0);
                win.RenderFrame(snap, lines != null && lines.Count > 1 ? lines[1] : null, 3.8, 0.78);
                win.UpdateAuroraBackground(0.68, 0.35, false);
                if (pageIdx == 2)
                    win.SyncStylePreview(lines, LyricTimingKind.WordTimed, 3.8, 0.65, false, null, s, cover, title, artist, true, 1);

                // Render cleanly via detached root element inside requested viewport
                var rootElement = win.Content as FrameworkElement;
                win.Content = null;
                var host = new Grid { Width = captureWidth, Height = captureHeight, Background = win.Background };
                System.Windows.Documents.TextElement.SetForeground(host, win.Foreground);
                host.Resources = win.Resources;
                if (rootElement != null) host.Children.Add(rootElement);
                host.Measure(new Size(captureWidth, captureHeight));
                host.Arrange(new Rect(0, 0, captureWidth, captureHeight));
                host.UpdateLayout();

                var rtb = new RenderTargetBitmap(captureWidth, captureHeight, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(host);
                SavePng(rtb, path);
            }
            finally
            {
                win.ForceClose();
            }
        }

        static void ExportSimulatedPanoramaComposite(string path, IList<DisplayDescriptor> allDisplays, List<string> selectedIds, string layoutMode, string multiMode, string surroundMode, List<Line> lines, BitmapSource cover, string bannerText)
        {
            var s = new LightSettings
            {
                MultiDisplayMode = multiMode,
                PanoramaLayoutMode = layoutMode,
                SurroundBorderMode = surroundMode,
                LyricStyle = "Constellation",
                Mode = "Music Sync",
                Brightness = 90
            };
            var topo = DisplayTopology.BuildLayout(allDisplays, selectedIds, layoutMode, "Center", 0, "HideBehindBezel", surroundMode);
            MultiDisplayCoordinator.AssignViewportRoles(topo, s);

            int vpCount = topo.ActiveViewports.Count;
            int panelW = 520;
            int panelH = 292;
            int gap = 14;
            int bannerH = 44;
            int totalW = vpCount * panelW + (vpCount + 1) * gap;
            int totalH = panelH + bannerH + gap * 2;

            var root = new Grid
            {
                Width = totalW,
                Height = totalH,
                Background = new SolidColorBrush(Color.FromRgb(8, 10, 14))
            };
            var stack = new StackPanel();
            root.Children.Add(stack);

            stack.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(20, 24, 34)),
                Padding = new Thickness(16, 10, 16, 10),
                Child = new TextBlock
                {
                    Text = bannerText,
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(231, 184, 115))
                }
            });

            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(gap) };
            stack.Children.Add(row);

            Color c1 = Color.FromRgb(235, 92, 116);
            Color c2 = Color.FromRgb(82, 146, 248);
            var eng = new LightingEngine();
            var ls = eng.Update(new AudioFrame { Energy = 0.72, Bass = 0.65, Mid = 0.55, Treble = 0.45 }, s, true, 0.016, 2.4, null);

            for (int i = 0; i < vpCount; i++)
            {
                var vp = topo.ActiveViewports[i];
                var monitorBox = new Grid
                {
                    Width = panelW,
                    Height = panelH,
                    Margin = new Thickness(i == 0 ? 0 : gap, 0, 0, 0),
                    Background = new SolidColorBrush(Color.FromRgb(6, 7, 10)),
                    ClipToBounds = true
                };

                var stage = new LyricStageHost
                {
                    Width = panelW,
                    Height = panelH
                };
                if (vp.AssignedRole == "Panorama")
                {
                    stage.PanoramaVirtualSize = topo.VirtualSceneSize;
                    stage.PanoramaViewport = vp.ViewportRect;
                }
                stage.SetStyle(vp.AssignedRole == "AlbumCanvas" ? LyricStyleId.AlbumCanvas : LyricStyleId.Constellation);
                stage.SetPalette(c1, c2);
                stage.Measure(new Size(panelW, panelH));
                stage.Arrange(new Rect(0, 0, panelW, panelH));
                stage.Sync(lines, LyricTimingKind.WordTimed, 3.8, 0.65, false, null, s, cover, "Starboy", "The Weeknd", true, false, 1);

                var rim = new Rim { Width = panelW, Height = panelH };
                rim.SetEdgeViewport(vp);
                stage.StageAtmosphere = true;
                var vpLs = new LightState();
                vpLs.CopyFrom(ls);
                vpLs.EdgeTopMask = vp.EdgeTop ? 1.0 : 0.0;
                vpLs.EdgeBottomMask = vp.EdgeBottom ? 1.0 : 0.0;
                vpLs.EdgeLeftMask = vp.EdgeLeft ? 1.0 : 0.0;
                vpLs.EdgeRightMask = vp.EdgeRight ? 1.0 : 0.0;
                rim.ApplyState(vpLs);

                monitorBox.Children.Add(stage);
                monitorBox.Children.Add(rim);
                monitorBox.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(175, 10, 12, 18)),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 3, 8, 3),
                    Margin = new Thickness(8),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Child = new TextBlock
                    {
                        Text = string.Format("SIMULATED #{0} · {1} · Edges T={2} B={3} L={4} R={5}",
                            vp.Display.MonitorNumber, vp.AssignedRole,
                            vp.EdgeTop ? 1 : 0, vp.EdgeBottom ? 1 : 0, vp.EdgeLeft ? 1 : 0, vp.EdgeRight ? 1 : 0),
                        FontSize = 10,
                        Foreground = Brushes.WhiteSmoke
                    }
                });
                row.Children.Add(monitorBox);
            }

            root.Measure(new Size(totalW, totalH));
            root.Arrange(new Rect(0, 0, totalW, totalH));
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap(totalW, totalH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            SavePng(rtb, path);
        }

        static void ExportMiniPlayer(string path, string layout, BitmapSource cover)
        {
            var mini = new MiniPlayerWindow();
            try
            {
                mini.SetLayout(layout);
                mini.UpdateState(new PlaybackSnapshot { Title = "Starboy (feat. Daft Punk)", Artist = "The Weeknd", IsPlaying = true, Cover = cover }, new LightSettings { LightsEnabled = true }, Color.FromRgb(235, 92, 116));
                var el = mini.Content as FrameworkElement;
                mini.Content = null;
                var host = new Grid { Width = mini.Width + 24, Height = mini.Height + 24, Background = new SolidColorBrush(Color.FromRgb(8, 10, 14)) };
                if (el != null) { el.HorizontalAlignment = HorizontalAlignment.Center; el.VerticalAlignment = VerticalAlignment.Center; host.Children.Add(el); }
                host.Measure(new Size(host.Width, host.Height));
                host.Arrange(new Rect(0, 0, host.Width, host.Height));
                host.UpdateLayout();
                var rtb = new RenderTargetBitmap((int)host.Width, (int)host.Height, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(host);
                SavePng(rtb, path);
            }
            finally { mini.Close(); }
        }

        static void ExportTrayFlyout(string path, BitmapSource cover, IList<DisplayDescriptor> displays)
        {
            var tray = new TrayFlyoutWindow();
            try
            {
                tray.SyncState(new PlaybackSnapshot { Title = "Kıyıda", Artist = "Ahenk Demo", IsPlaying = true, Cover = cover }, new LightSettings(), displays);
                var el = tray.Content as FrameworkElement;
                tray.Content = null;
                var host = new Grid { Width = 380, Height = 540, Background = new SolidColorBrush(Color.FromRgb(8, 10, 14)) };
                if (el != null) { el.Margin = new Thickness(12); host.Children.Add(el); }
                host.Measure(new Size(380, 540));
                host.Arrange(new Rect(0, 0, 380, 540));
                host.UpdateLayout();
                var rtb = new RenderTargetBitmap(380, 540, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(host);
                SavePng(rtb, path);
            }
            finally { tray.Close(); }
        }

        static void ExportOnboardingState(string path, int step, IList<DisplayDescriptor> displays, BitmapSource cover)
        {
            var s = new LightSettings { OnboardingCompleted = false, BackgroundMode = "Aurora" };
            var win = new StudioWindow(s) { Width = 1280, Height = 800 };
            try
            {
                win.SetCover(cover);
                win.SetSongText("Kıyıda · Ahenk Demo");
                win.OpenOnboarding(displays, step);
                var el = win.Content as FrameworkElement;
                win.Content = null;
                var host = new Grid { Width = 1280, Height = 800, Background = win.Background };
                host.Resources = win.Resources;
                if (el != null) host.Children.Add(el);
                host.Measure(new Size(1280, 800));
                host.Arrange(new Rect(0, 0, 1280, 800));
                host.UpdateLayout();
                var rtb = new RenderTargetBitmap(1280, 800, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(host);
                SavePng(rtb, path);
            }
            finally { win.ForceClose(); }
        }

        static void ExportAuroraMotionGif(string path, BitmapSource cover)
        {
            var bg = new AuroraAmbientBackground { Width = 640, Height = 360 };
            bg.SetTargetPalette(Color.FromRgb(235, 86, 102), Color.FromRgb(68, 134, 245), true);
            bg.Measure(new Size(640, 360));
            bg.Arrange(new Rect(0, 0, 640, 360));

            var frames = new List<BitmapSource>();
            var rtb = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
            for (int f = 0; f < 300; f++)
            {
                double energy = 0.35 + 0.5 * Math.Abs(Math.Sin(f * 0.10));
                bg.ApplyState("Aurora", 75, 80, true, 55, 80, "#102030", false, energy, 1.0 / 30.0);
                bg.UpdateLayout();
                rtb.Clear();
                rtb.Render(bg);
                frames.Add(QuantizeIndexed8(rtb));
            }
            GifAnimationWriter.WriteAnimatedGif(path, frames, 30.0);
        }

        static void ExportAlbum(string path, BitmapSource image, int w, int h, bool intro = false)
        {
            var win = new SessionStageWindow(null, delegate {}, intro);
            try
            {
                var canvas = (Grid)win.Content;
                win.Content = null;
                canvas.Children[canvas.Children.Count-1].Visibility = Visibility.Collapsed;
                var settings = new LightSettings { BackgroundMode = "Aurora", ShowStageMetadata = true };
                win.SetPalette(Color.FromRgb(242,119,98), Color.FromRgb(115,116,245));
                win.Update("Kıyıda", "Ahenk", "Demo", image, intro ? LrcParser.Parse("[00:32.61]Kıyıda") : null, intro ? LyricTimingKind.LineTimed : LyricTimingKind.None, 24.6, true, true, .74, .6, false, "", null, settings);
                canvas.Measure(new Size(w,h));
                canvas.Arrange(new Rect(0,0,w,h));
                canvas.UpdateLayout();
                var bmp = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
                bmp.Render(canvas);
                SavePng(bmp,path);
            }
            finally { win.Close(); }
        }

        static void ExportSimulatedPanoramaGif(string path, IList<DisplayDescriptor> simDisplays, List<Line> lines, BitmapSource cover, int count = 3, LyricStyleId style = LyricStyleId.Constellation, string mode = "Aurora")
        {
            var s = new LightSettings { LyricStyle = "Constellation", Brightness = 85, Mode = mode, BackgroundMode = "Aurora" };
            if (mode == "Twin Comets" || mode == "Prism Tide" || mode == "Silk Current")
            {
                var store = new SceneStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json"));
                SceneStore.ApplyScene(store.FindById(mode == "Silk Current" ? "silk-current" : mode == "Twin Comets" ? "ember-orbit" : "prism-rain"), s, null);
                style = LyricFrameContext.ParseStyle(s.LyricStyle);
            }
            var engine = new LightingEngine();
            var rims = new Rim[count];
            var ids = new List<string> { "SIM1" };
            if (count >= 2) ids.Add("SIM2");
            if (count == 3) ids.Add("SIM3");
            var topo = DisplayTopology.BuildLayout(simDisplays, ids, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            var hosts = new LyricStageHost[count];
            int w = count == 1 ? 640 : 320, h = count == 1 ? 360 : 180;
            int canvasWidth = (w + 4) * count + 4;
            var root = new StackPanel { Orientation = Orientation.Horizontal, Background = new SolidColorBrush(Color.FromRgb(8, 10, 14)), Width = canvasWidth, Height = h + 16 };
            for (int i = 0; i < count; i++)
            {
                hosts[i] = new LyricStageHost { Width = w, Height = h, PanoramaVirtualSize = topo.VirtualSceneSize, PanoramaViewport = topo.ActiveViewports[i].ViewportRect };
                if (count == 1) { hosts[i].PanoramaViewport = null; hosts[i].PanoramaVirtualSize = null; }
                hosts[i].SetStyle(style);
                hosts[i].SetPalette(Color.FromRgb(236, 94, 114), Color.FromRgb(76, 134, 245));
                hosts[i].StageAtmosphere = true;
                var tile = new Grid { Width = w, Height = h, Margin = new Thickness(4,8,0,8), ClipToBounds = true };
                rims[i] = new Rim { Width = w, Height = h };
                rims[i].PreviewVector = count > 1;
                rims[i].Shape(s.Thickness, s.Width);
                rims[i].SetEdgeViewport(topo.ActiveViewports[i]);
                tile.Children.Add(hosts[i]);
                tile.Children.Add(rims[i]);
                root.Children.Add(tile);
            }
            root.Measure(new Size(canvasWidth, h + 16));
            root.Arrange(new Rect(0, 0, canvasWidth, h + 16));

            var frames = new List<BitmapSource>();
            var rtb = new RenderTargetBitmap(canvasWidth, h + 16, 96, 96, PixelFormats.Pbgra32);
            for (int f = 0; f < (mode == "Silk Current" ? 210 : 450); f++)
            {
                double t = f / 30.0;
                double energy = .32 + .55 * Math.Pow(.5 + .5 * Math.Cos(t * Math.PI * 4), 4);
                var audio = new AudioFrame { Energy = energy, Bass = energy, Mid = .42 + .28 * Math.Sin(t * 2.5), Treble = .37 + .25 * Math.Cos(t * 4.1) };
                var frame = engine.Update(audio, s, true, 1.0 / 30, t, null);
                if (count > 1) frame = MultiDisplayCoordinator.ComputePanoramaLight(frame, topo.VirtualSceneSize, s.SurroundLightPattern, t, false);
                for (int i = 0; i < count; i++)
                {
                    var vp = topo.ActiveViewports[i];
                    var scoped = new LightState();
                    scoped.CopyFrom(frame);
                    if (!vp.EdgeLeft) scoped.EdgeLeftMask = 0;
                    if (!vp.EdgeRight) scoped.EdgeRightMask = 0;
                    rims[i].ApplyState(scoped);
                    hosts[i].SetPalette(frame.Primary, frame.Secondary);
                    hosts[i].Sync(lines, LyricTimingKind.WordTimed, t, energy, false, audio, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                }
                root.UpdateLayout();
                rtb.Clear();
                rtb.Render(root);
                frames.Add(QuantizeIndexed8(rtb));
            }
            GifAnimationWriter.WriteAnimatedGif(path, frames, 30.0);
        }

        static void ExportDirections(string path, List<Line> lines)
        {
            var board = new Grid { Width = 1440, Height = 810, Background = Brushes.Black };
            var names = new[] { "Sağdan sola", "Soldan sağa", "Aşağıdan yukarı", "Yukarıdan aşağı" };
            var directions = new[] { "Left", "Right", "Up", "Down" };
            var panel = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 2 };
            board.Children.Add(panel);
            for (int i = 0; i < directions.Length; i++)
            {
                var tile = new Grid { Background = new SolidColorBrush(Color.FromRgb(10,13,19)), Margin = new Thickness(2) };
                var host = new LyricStageHost { PanoramaViewport = new Rect(0,0,1280,720), PanoramaVirtualSize = new Size(1280,720) };
                host.SetStyle(LyricStyleId.Constellation);
                host.SetPalette(Colors.Gold, Colors.Coral);
                host.Sync(lines, LyricTimingKind.WordTimed, 3.95, 0.3, false, null,
                    new LightSettings { PanoramaFlowDirection = directions[i], ConstellationTheme = "GoldenNight" },
                    null, "Örnek", "AHENK", true, false, 1);
                tile.Children.Add(host);
                tile.Children.Add(new TextBlock { Text = names[i], Margin = new Thickness(18), FontSize = 16,
                    Foreground = Brushes.LightGray, VerticalAlignment = VerticalAlignment.Top });
                panel.Children.Add(tile);
            }
            board.Measure(new Size(1440,810)); board.Arrange(new Rect(0,0,1440,810)); board.UpdateLayout();
            var frame = new RenderTargetBitmap(1440,810,96,96,PixelFormats.Pbgra32);
            frame.Render(board);
            SavePng(frame,path);
        }

        static void ExportAccentContrastAudit(string path)
        {
            Color[] raw = new[]
            {
                Color.FromRgb(12, 16, 28),
                Color.FromRgb(95, 18, 32),
                Color.FromRgb(22, 68, 56),
                Color.FromRgb(231, 184, 115),
                Color.FromRgb(110, 62, 215)
            };
            var stack = new StackPanel { Width = 640, Background = new SolidColorBrush(Color.FromRgb(9, 11, 16)) };
            var pad = new StackPanel { Margin = new Thickness(20) };
            stack.Children.Add(pad);
            pad.Children.Add(new TextBlock { Text = "AHENK Dynamic Accent Accessibility Audit (Minimum Luma Lift)", FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.WhiteSmoke, Margin = new Thickness(0, 0, 0, 12) });

            for (int i = 0; i < raw.Length; i++)
            {
                Color lifted = AhenkDesignSystem.ComputeAccessibleAccent(raw[i]);
                double lumaAfter = (0.2126 * lifted.R + 0.7152 * lifted.G + 0.0722 * lifted.B) / 255.0;
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
                row.Children.Add(new Border { Width = 44, Height = 26, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(raw[i]), Margin = new Thickness(0, 0, 10, 0) });
                row.Children.Add(new TextBlock { Text = "->", Foreground = Brushes.Gray, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
                row.Children.Add(new Border { Width = 44, Height = 26, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(lifted), Margin = new Thickness(0, 0, 12, 0) });
                row.Children.Add(new TextBlock { Text = string.Format("Okunabilir Vurgu Rengi (Luma={0:0.00})", lumaAfter), Foreground = new SolidColorBrush(lifted), FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
                pad.Children.Add(row);
            }

            stack.Measure(new Size(640, 320));
            stack.Arrange(new Rect(0, 0, 640, 320));
            stack.UpdateLayout();
            var rtb = new RenderTargetBitmap(640, (int)Math.Ceiling(stack.DesiredSize.Height), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(stack);
            SavePng(rtb, path);
        }

        static BitmapSource QuantizeIndexed8(BitmapSource src)
        {
            int w = src.PixelWidth;
            int h = src.PixelHeight;
            int stride = w * 4;
            byte[] pixels = new byte[stride * h];
            src.CopyPixels(pixels, stride, 0);
            var snapshot = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
            snapshot.Freeze();

            var fc = new FormatConvertedBitmap();
            fc.BeginInit();
            fc.Source = snapshot;
            fc.DestinationFormat = PixelFormats.Indexed8;
            fc.DestinationPalette = new BitmapPalette(snapshot, 256);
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

        static BitmapSource BuildGradientCover(Color top, Color bottom, int size)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var lg = new LinearGradientBrush(top, bottom, 45);
                dc.DrawRoundedRectangle(lg, null, new Rect(0, 0, size, size), 18, 18);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), null, new Point(size * 0.65, size * 0.35), size * 0.25, size * 0.25);
            }
            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }
    }
}
