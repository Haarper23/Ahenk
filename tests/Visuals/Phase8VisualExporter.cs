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
    internal static class Phase8VisualExporter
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
            var lines = LrcParser.Parse(DemoLrc);
            var mixed3 = BuildMixed3Displays();

            // 1. Main Desktop App States (after_* & pages 1..5)
            ExportWindowSnapshot(Path.Combine(outDir, "after_player_1280x800.png"), 1280, 800, 0, true, "Aurora", "Polar Silk", "VelvetFlow", "midnight-silk", cover, lines, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "after_player_1920x1080.png"), 1920, 1080, 0, true, "Aurora", "Silk Current", "Constellation", "golden-constellation", cover, lines, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "lighting_studio.png"), 1440, 900, 1, true, "Aurora", "Polar Silk", "VelvetFlow", "midnight-silk", cover, lines, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "lyrics_studio.png"), 1440, 900, 2, true, "Aurora", "Velvet Night", "PrismFocus", "prism-gallery", cover, lines, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "scene_gallery.png"), 1440, 900, 3, true, "Aurora", "Polar Silk", "VelvetFlow", "midnight-silk", cover, lines, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "display_editor.png"), 1440, 900, 4, true, "Aurora", "Silk Current", "HorizonStories", "panorama-symphony", cover, lines, mixed3);
            ExportWindowSnapshot(Path.Combine(outDir, "settings_diagnostics.png"), 1440, 900, 5, true, "Aurora", "Gravity Waves", "Constellation", "deep-ocean", cover, lines, mixed3);

            // 2. All 5 Fullscreen Modes
            ExportFullscreenMode(Path.Combine(outDir, "ahenk_cinema.png"), FullscreenPresentationMode.AhenkCinema, "Constellation", "Silk Current", cover, lines);
            ExportFullscreenMode(Path.Combine(outDir, "lyric_dream.png"), FullscreenPresentationMode.LyricDream, "VelvetFlow", "Polar Silk", cover, lines);
            ExportFullscreenMode(Path.Combine(outDir, "album_gallery.png"), FullscreenPresentationMode.AlbumGallery, "AlbumCanvas", "Velvet Night", cover, lines);
            ExportFullscreenMode(Path.Combine(outDir, "panorama_immersion.png"), FullscreenPresentationMode.PanoramaImmersion, "HorizonStories", "Gravity Waves", cover, lines);
            ExportFullscreenMode(Path.Combine(outDir, "ambient_screensaver.png"), FullscreenPresentationMode.AmbientScreensaver, "Minimal", "Velvet Night", cover, lines);

            // 3. Lyric Renderers (15 grid + 3 new Phase 8 highlights + edge cases)
            ExportLyricsGrid(Path.Combine(outDir, "lyrics_grid.png"), lines, cover);
            ExportSingleStyleShowcase(Path.Combine(outDir, "velvet_flow.png"), LyricStyleId.VelvetFlow, "Velvet Flow", lines, cover);
            ExportSingleStyleShowcase(Path.Combine(outDir, "prism_focus.png"), LyricStyleId.PrismFocus, "Prism Focus", lines, cover);
            ExportSingleStyleShowcase(Path.Combine(outDir, "horizon_stories.png"), LyricStyleId.HorizonStories, "Horizon Stories", lines, cover);
            ExportEdgeCasesStrip(Path.Combine(outDir, "lyrics_edge_cases_tr_rap_inst.png"), cover);

            // 4. Lighting 2.0 Showcase (5 new effects + 24 overview + director states)
            ExportNew5LightingPng(Path.Combine(outDir, "lighting_new5_effects.png"));
            Export24LightingOverviewPng(Path.Combine(outDir, "lighting_24modes_overview.png"));
            ExportDirectorComparisonPng(Path.Combine(outDir, "lighting_director_comparison.png"));

            // 5. Multi-display Hybrid & Patterns
            ExportMultiDisplayHybridPng(Path.Combine(outDir, "multidisplay_hybrid_3screen.png"), mixed3, lines, cover);
            ExportPanoramaPatternsPng(Path.Combine(outDir, "multidisplay_panorama_patterns.png"), mixed3);

            // 6. 1.0x Animated GIFs (start/mid/end programmatic delta verification)
            foreach (var style in new[] { LyricStyleId.Messenger, LyricStyleId.KineticType, LyricStyleId.CodeFlow, LyricStyleId.Editorial })
            {
                var name = style.ToString() + ".gif";
                ExportStyleGif1x(name, Path.Combine(outDir, name), style, lines, cover);
            }
            ExportStyleGif1x("velvet_flow_1x.gif", Path.Combine(outDir, "velvet_flow_1x.gif"), LyricStyleId.VelvetFlow, lines, cover);
            ExportStyleGif1x("constellation_pro_1x.gif", Path.Combine(outDir, "constellation_pro_1x.gif"), LyricStyleId.Constellation, lines, cover);
            ExportLightingGif1x("polar_silk_1x.gif", Path.Combine(outDir, "polar_silk_1x.gif"), "Polar Silk");
            ExportLightingGif1x("supernova_1x.gif", Path.Combine(outDir, "supernova_1x.gif"), "Supernova");
            ExportLightingGif1x("transition.gif", Path.Combine(outDir, "transition.gif"), "Aurora", true);

            Console.WriteLine("EXPORT_P8_DONE: Studio previews + 1.0x GIFs written to " + outDir);
        }

        static List<DisplayDescriptor> BuildMixed3Displays()
        {
            return new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "DISPLAY1", FriendlyName = "Portrait 144Hz", MonitorNumber = 1, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(-1080, -336, 1080, 1920), LogicalBounds = new Rect(-1080, -336, 1080, 1920), WorkingArea = new Rect(-1080, -336, 1080, 1880), DpiScale = 1.0, IsPortrait = true, RefreshRateHz = 144 },
                new DisplayDescriptor { DeviceId = "DISPLAY2", FriendlyName = "Main 180Hz", MonitorNumber = 2, IsPrimary = true, IsConnected = true, PhysicalBounds = new Rect(0, 0, 1920, 1080), LogicalBounds = new Rect(0, 0, 1920, 1080), WorkingArea = new Rect(0, 0, 1920, 1040), DpiScale = 1.0, RefreshRateHz = 180 },
                new DisplayDescriptor { DeviceId = "DISPLAY3", FriendlyName = "Compact 60Hz", MonitorNumber = 3, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(1920, 146, 1097, 617), LogicalBounds = new Rect(1920, 146, 1097, 617), WorkingArea = new Rect(1920, 146, 1097, 580), DpiScale = 1.0, RefreshRateHz = 60 }
            };
        }

        static void ExportWindowSnapshot(string path, int w, int h, int pageIdx, bool rightOpen, string bgMode, string lightMode, string lyricStyle, string activeSceneId, BitmapSource cover, List<Line> lines, IList<DisplayDescriptor> displays)
        {
            var s = new LightSettings { RightPanelOpen = rightOpen, BackgroundMode = bgMode, Mode = lightMode, LyricStyle = lyricStyle, ActiveSceneId = activeSceneId, Brightness = 88, GlowIntensity = 86, Thickness = 5, OnboardingCompleted = true, MultiDisplayMode = "Hybrid", SurroundLightPattern = "CenterOutward" };
            s.SelectedDisplayIds.Add("DISPLAY1"); s.SelectedDisplayIds.Add("DISPLAY2"); s.SelectedDisplayIds.Add("DISPLAY3");
            string pDir = Path.Combine(Path.GetTempPath(), "AhenkP8VisP_" + Guid.NewGuid().ToString("N"));
            string sDir = Path.Combine(Path.GetTempPath(), "AhenkP8VisS_" + Guid.NewGuid().ToString("N"));
            var presets = new PresetStore(pDir);
            var scenes = new SceneStore(sDir);
            var win = new StudioWindow(s) { Width = w, Height = h, Left = -32000, Top = -32000, ShowInTaskbar = false };
            try
            {
                win.Show();
                win.RefreshLightingUi(s, presets.GetAll());
                win.RefreshScenes(scenes.GetAll(), activeSceneId);
                win.SetCover(cover);
                win.SetSongText("Kıyıda (Phase 8 Önizleme)");
                win.SetLyricsStatus(LyricsStatusKind.Ready, "Kelime senkronlu sözler aktif · LRCLIB", RecoveryAction.None, "");
                var topo = DisplayTopology.BuildLayout(displays, s.SelectedDisplayIds, "Compact", "Center", 32, "HideBehindBezel", "OuterPerimeter");
                MultiDisplayCoordinator.AssignViewportRoles(topo, s);
                win.RefreshDisplayTopology(topo, true, s);
                win.UpdatePerformanceTelemetry(displays.Count, "Auto", "Balanced", 144, 2.45, 3.80, 4.40, 6.94, 7.20);
                var snap = new PlaybackSnapshot { Key = "preview:kiyida", Title = "Kıyıda", Artist = "Ahenk", SourceLabel = "SPOTIFY  /  ÇALIYOR", Position = 4.6, Duration = 24.0, IsPlaying = true, Cover = cover, CanToggle = true, CanSeek = true, CanSkipNext = true, CanSkipPrevious = true };
                win.RenderFrame(snap, lines.Count > 1 ? lines[1] : null, 4.6, 0.78, 0);
                win.SelectNavPageForVisualTest(pageIdx);
                win.UpdateLayout();
                win.SyncStylePreview(lines, LyricTimingKind.WordTimed, 4.6, 0.55, false, new AudioFrame { Energy = 0.70, Bass = 0.75, HasSpectrum = true }, s, cover, "Kıyıda", "Ahenk", true, 1);
                var eng = new LightingEngine();
                var sampleAudio = new AudioFrame { Energy = 0.72, Bass = 0.74, HasSpectrum = true };
                for (int step = 0; step < 44; step++) eng.Update(sampleAudio,s,true,.04,step*.04,null);
                var ls = eng.Update(sampleAudio,s,true,.04,1.8,null);
                win.ApplyLightState(ls);

                win.UpdateLayout();
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(win);
                SavePng(rtb, path);
            }
            finally
            {
                win.ForceClose();
                try { Directory.Delete(pDir, true); } catch { }
                try { Directory.Delete(sDir, true); } catch { }
            }
        }

        static void ExportFullscreenMode(string path, FullscreenPresentationMode mode, string lyricStyle, string lightMode, BitmapSource cover, List<Line> lines)
        {
            var settings = new LightSettings { Mode = lightMode, LyricStyle = lyricStyle, FullscreenMode = mode.ToString(), ScreensaverShowClock = true, ScreensaverOledShift = false, ScreensaverDimPercent = 50, ShowStageMetadata = true, Brightness = 92, GlowIntensity = 90 };
            var studio = new StudioWindow(settings) { ShowInTaskbar = false, Left = -32000, Top = -32000 };
            var stage = new SessionStageWindow(studio, delegate { }, true) { Width = 1280, Height = 720, ShowInTaskbar = false, Left = -32000, Top = -32000 };
            try
            {
                stage.Place(new System.Drawing.Rectangle(-32000, -32000, 1280, 720));
                stage.SetPresentationMode(mode);
                stage.ForceStyleForTest(LyricFrameContext.ParseStyle(lyricStyle), true);
                stage.Show();
                stage.UpdateLayout();
                stage.Update("Kıyıda", "Ahenk", "SPOTIFY", cover, lines, LyricTimingKind.WordTimed, 4.6, true, true, 0.80, 0.60, false, "00:05 / 00:24", new AudioFrame { Energy = 0.72, Bass = 0.76, HasSpectrum = true }, settings, 1);
                var eng = new LightingEngine();
                stage.ApplyLightState(eng.Update(new AudioFrame { Energy = 0.72, Bass = 0.76, HasSpectrum = true }, settings, true, 0.04, 1.5, null));
                var rootVisual = (FrameworkElement)stage.Content;
                rootVisual.Measure(new Size(1280, 720));
                rootVisual.Arrange(new Rect(0, 0, 1280, 720));
                rootVisual.UpdateLayout();
                var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(rootVisual);
                SavePng(rtb, path);
            }
            finally
            {
                stage.Close();
                studio.ForceClose();
            }
        }

        static void ExportLyricsGrid(string path, List<Line> lines, BitmapSource cover)
        {
            var all = LyricFrameContext.AllStyleIds;
            int rows = (all.Length + 4) / 5, gridHeight = rows * 270;
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Rows = rows, Width = 1500, Height = gridHeight, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            var s = new LightSettings { ShowStageMetadata = false, BackgroundMode = "Obsidian" };
            for (int i = 0; i < all.Length; i++)
            {
                var cell = new Border { Margin = new Thickness(5), Background = new SolidColorBrush(Color.FromRgb(10, 12, 18)), BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), ClipToBounds = true };
                var g = new Grid();
                var h = new LyricStageHost { Width = 290, Height = 260, StageAtmosphere = true };
                h.SetStyle(all[i]);
                h.Sync(lines, LyricTimingKind.WordTimed, 4.6, 0.65, false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                g.Children.Add(h);
                g.Children.Add(new TextBlock { Text = (i + 1) + ". " + LyricFrameContext.GetStyleDisplayName(all[i]), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, Margin = new Thickness(8, 6, 8, 0) });
                cell.Child = g;
                grid.Children.Add(cell);
            }
            grid.Measure(new Size(1500, gridHeight)); grid.Arrange(new Rect(0, 0, 1500, gridHeight)); grid.UpdateLayout();
            var rtb = new RenderTargetBitmap(1500, gridHeight, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(grid);
            SavePng(rtb, path);
        }

        static void ExportSingleStyleShowcase(string path, LyricStyleId id, string title, List<Line> lines, BitmapSource cover)
        {
            var root = new Grid { Width = 1280, Height = 720, Background = new SolidColorBrush(Color.FromRgb(7, 9, 14)) };
            var h = new LyricStageHost { Width = 1280, Height = 720, StageAtmosphere = true };
            h.SetStyle(id);
            h.Sync(lines, LyricTimingKind.WordTimed, 4.6, 0.72, false, null, new LightSettings { ShowStageMetadata = true }, cover, "Kıyıda", "Ahenk", true, false, 1);
            root.Children.Add(h);
            root.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, Margin = new Thickness(24, 18, 0, 0) });
            root.Measure(new Size(1280, 720)); root.Arrange(new Rect(0, 0, 1280, 720)); root.UpdateLayout();
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            SavePng(rtb, path);
        }

        static void ExportEdgeCasesStrip(string path, BitmapSource cover)
        {
            var trLines = LrcParser.Parse("[00:01.00]<00:01.00>Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine <00:02.60>yıldızlar");
            var rapLines = LrcParser.Parse("[00:01.00]<00:01.00>Hızlı <00:01.18>ritim <00:01.36>akışı <00:01.54>gece <00:01.72>sözü");
            var instLines = LrcParser.Parse("[00:01.00]");
            var strip = new StackPanel { Orientation = Orientation.Horizontal, Width = 1440, Height = 340, Background = new SolidColorBrush(Color.FromRgb(6, 8, 12)) };
            var s = new LightSettings { ShowStageMetadata = false, ShowInstrumentalCountdown = true };
            AddEdgeCard(strip, "1. Uzun Türkçe Kelime", LyricStyleId.VelvetFlow, trLines, LyricTimingKind.WordTimed, 1.5, s, cover);
            AddEdgeCard(strip, "2. Hızlı Rap Kelimeleri", LyricStyleId.PrismFocus, rapLines, LyricTimingKind.WordTimed, 1.4, s, cover);
            AddEdgeCard(strip, "3. Enstrümantal Ara", LyricStyleId.Constellation, instLines, LyricTimingKind.Instrumental, 2.0, s, cover);
            strip.Measure(new Size(1440, 340)); strip.Arrange(new Rect(0, 0, 1440, 340)); strip.UpdateLayout();
            var rtb = new RenderTargetBitmap(1440, 340, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(strip);
            SavePng(rtb, path);
        }

        static void AddEdgeCard(StackPanel parent, string label, LyricStyleId style, List<Line> lines, LyricTimingKind kind, double t, LightSettings s, BitmapSource cover)
        {
            var b = new Border { Width = 468, Height = 320, Margin = new Thickness(6, 10, 6, 10), Background = new SolidColorBrush(Color.FromRgb(10, 13, 20)), BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), ClipToBounds = true };
            var g = new Grid();
            var h = new LyricStageHost { Width = 466, Height = 318, StageAtmosphere = true };
            h.SetStyle(style);
            h.Sync(lines, kind, t, 0.65, false, null, s, cover, "Test", "Ahenk", true, false, 1);
            g.Children.Add(h);
            g.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Brushes.LightCyan, Margin = new Thickness(12, 10, 0, 0) });
            b.Child = g;
            parent.Children.Add(b);
        }

        static void ExportNew5LightingPng(string path)
        {
            string[] new5 = new[] { "Polar Silk", "Gravity Waves", "Liquid Metal", "Supernova", "Velvet Night" };
            var strip = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5, Rows = 1, Width = 1500, Height = 320, Background = new SolidColorBrush(Color.FromRgb(6, 8, 12)) };
            var af = new AudioFrame { HasSpectrum = true, Energy = 0.84, Bass = 0.88, Mid = 0.66, Treble = 0.60, IsBeatLocked = true, BeatStrength = 0.86, BpmConfidence = 0.90 };
            for (int i = 0; i < new5.Length; i++)
            {
                var rim = new Rim { Width = 290, Height = 304 }; rim.Shape(7, 52);
                var eng = new LightingEngine();
                var desc = LightingEffectVisuals.GetDescriptor(new5[i]);
                var s = new LightSettings { Mode = new5[i], Brightness = 95, GlowIntensity = 94, MotionIntensity = 100, ColorMode = "Custom", CustomColor = ColorScience.ToHex(desc.PrimaryTint), SecondColor = ColorScience.ToHex(desc.SecondaryTint), ColorCount = 2 };
                LightState st = null;
                for (int k = 0; k < 40; k++) st = eng.Update(af, s, true, 0.04, k * 0.04, null);
                rim.ApplyState(st);
                var box = new Border { Margin = new Thickness(5), Background = new SolidColorBrush(Color.FromRgb(9, 11, 17)), BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) };
                var g = new Grid(); g.Children.Add(rim);
                g.Children.Add(new TextBlock { Text = new5[i], FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                box.Child = g; strip.Children.Add(box);
            }
            strip.Measure(new Size(1500, 320)); strip.Arrange(new Rect(0, 0, 1500, 320)); strip.UpdateLayout();
            var rtb = new RenderTargetBitmap(1500, 320, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(strip);
            SavePng(rtb, path);
        }

        static void Export24LightingOverviewPng(string path)
        {
            string[] modes = LightingEngine.AllModes;
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 6, Rows = 4, Width = 1440, Height = 840, Background = new SolidColorBrush(Color.FromRgb(6, 8, 12)) };
            var af = new AudioFrame { HasSpectrum = true, Energy = 0.78, Bass = 0.80, Mid = 0.62, Treble = 0.50 };
            for (int i = 0; i < modes.Length; i++)
            {
                var rim = new Rim { Width = 230, Height = 200 }; rim.Shape(5, 44);
                var eng = new LightingEngine();
                var desc = LightingEffectVisuals.GetDescriptor(modes[i]);
                var s = new LightSettings { Mode = modes[i], Brightness = 92, GlowIntensity = 90, MotionIntensity = 100, ColorMode = "Custom", CustomColor = ColorScience.ToHex(desc.PrimaryTint), SecondColor = ColorScience.ToHex(desc.SecondaryTint), ColorCount = 2 };
                LightState st = null;
                for (int k = 0; k < 28; k++) st = eng.Update(af, s, true, 0.04, k * 0.04, null);
                rim.ApplyState(st);
                var g = new Grid { Margin = new Thickness(4), Background = new SolidColorBrush(Color.FromRgb(9, 11, 17)) };
                g.Children.Add(rim);
                g.Children.Add(new TextBlock { Text = (i + 1) + ". " + modes[i], FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                grid.Children.Add(g);
            }
            grid.Measure(new Size(1440, 840)); grid.Arrange(new Rect(0, 0, 1440, 840)); grid.UpdateLayout();
            var rtb = new RenderTargetBitmap(1440, 840, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(grid);
            SavePng(rtb, path);
        }

        static void ExportDirectorComparisonPng(string path)
        {
            string[] mods = new[] { "Manual", "Auto", "AlbumColorsOnly", "MusicReactiveOnly" };
            var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Rows = 1, Width = 1400, Height = 300, Background = new SolidColorBrush(Color.FromRgb(7, 9, 14)) };
            var af = new AudioFrame { HasSpectrum = true, Energy = 0.85, Bass = 0.88, BpmConfidence = 0.90 };
            for (int i = 0; i < mods.Length; i++)
            {
                var rim = new Rim { Width = 338, Height = 284 }; rim.Shape(6, 48);
                var eng = new LightingEngine();
                var s = new LightSettings { Mode = "Music Sync", LightingDirectorMode = mods[i], Brightness = 92, GlowIntensity = 90 };
                var st = eng.Update(af, s, true, 0.04, 1.5, null);
                rim.ApplyState(st);
                var g = new Grid { Margin = new Thickness(6), Background = new SolidColorBrush(Color.FromRgb(10, 13, 20)) };
                g.Children.Add(rim);
                g.Children.Add(new TextBlock { Text = "Direktör: " + mods[i] + "\nSeçilen: " + st.Mode, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(g);
            }
            row.Measure(new Size(1400, 300)); row.Arrange(new Rect(0, 0, 1400, 300)); row.UpdateLayout();
            var rtb = new RenderTargetBitmap(1400, 300, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(row);
            SavePng(rtb, path);
        }

        static void ExportMultiDisplayHybridPng(string path, IList<DisplayDescriptor> displays, List<Line> lines, BitmapSource cover)
        {
            var s = new LightSettings { MultiDisplayMode = "Hybrid", Mode = "Polar Silk", LyricStyle = "HorizonStories", Brightness = 92, GlowIntensity = 90, PanoramaAnchor = "Primary" };
            var topo = DisplayTopology.BuildLayout(displays, new[] { "DISPLAY1", "DISPLAY2", "DISPLAY3" }, "Compact", "Center", 32, "HideBehindBezel", "OuterPerimeter");
            MultiDisplayCoordinator.AssignViewportRoles(topo, s);

            var root = new StackPanel { Orientation = Orientation.Horizontal, Width = 1440, Height = 460, Background = new SolidColorBrush(Color.FromRgb(5, 7, 11)) };
            var eng = new LightingEngine();
            var baseLs = eng.Update(new AudioFrame { Energy = 0.78, Bass = 0.76, HasSpectrum = true }, s, true, 0.04, 2.0, null);
            int[] ws = new[] { 340, 680, 380 };
            int[] hs = new[] { 430, 390, 240 };
            for (int i = 0; i < 3; i++)
            {
                var g = new Grid { Width = ws[i], Height = hs[i], Margin = new Thickness(6), VerticalAlignment = VerticalAlignment.Center, Background = new SolidColorBrush(Color.FromRgb(10, 12, 18)) };
                var h = new LyricStageHost { Width = ws[i], Height = hs[i], StageAtmosphere = true };
                h.SetStyle(topo.ActiveViewports[i].AssignedRole == "AlbumCanvas" ? LyricStyleId.AlbumCanvas : LyricStyleId.HorizonStories);
                h.Sync(lines, LyricTimingKind.WordTimed, 4.6, 0.65, false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                var rim = new Rim { Width = ws[i], Height = hs[i] }; rim.Shape(5, 42);
                rim.ApplyState(MultiDisplayCoordinator.ComputePanoramaLight(baseLs, topo.VirtualSceneSize, "CenterOutward", 2.0, false));
                g.Children.Add(h); g.Children.Add(rim);
                g.Children.Add(new TextBlock { Text = "Ekran " + (i + 1) + " · Rol: " + topo.ActiveViewports[i].AssignedRole, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.LightCyan, Margin = new Thickness(10, 8, 0, 0) });
                root.Children.Add(g);
            }
            root.Measure(new Size(1440, 460)); root.Arrange(new Rect(0, 0, 1440, 460)); root.UpdateLayout();
            var rtb = new RenderTargetBitmap(1440, 460, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            SavePng(rtb, path);
        }

        static void ExportPanoramaPatternsPng(string path, IList<DisplayDescriptor> displays)
        {
            string[] pats = new[] { "LeftToRight", "RightToLeft", "CenterOutward", "OutsideInward", "CircularPerimeter", "MirroredWaves", "AlternatingBeat" };
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Rows = 2, Width = 1440, Height = 540, Background = new SolidColorBrush(Color.FromRgb(6, 8, 12)) };
            var eng = new LightingEngine();
            var s = new LightSettings { Mode = "Silk Current", Brightness = 92, GlowIntensity = 90 };
            var baseLs = eng.Update(new AudioFrame { Energy = 0.80, Bass = 0.78, HasSpectrum = true }, s, true, 0.04, 1.8, null);
            for (int i = 0; i < pats.Length; i++)
            {
                var rim = new Rim { Width = 344, Height = 250 }; rim.Shape(5, 44);
                rim.ApplyState(MultiDisplayCoordinator.ComputePanoramaLight(baseLs, new Size(4280, 1920), pats[i], 1.8, false));
                var g = new Grid { Margin = new Thickness(6), Background = new SolidColorBrush(Color.FromRgb(10, 13, 19)) };
                g.Children.Add(rim);
                g.Children.Add(new TextBlock { Text = pats[i], FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                grid.Children.Add(g);
            }
            grid.Measure(new Size(1440, 540)); grid.Arrange(new Rect(0, 0, 1440, 540)); grid.UpdateLayout();
            var rtb = new RenderTargetBitmap(1440, 540, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(grid);
            SavePng(rtb, path);
        }

        static void ExportStyleGif1x(string label, string path, LyricStyleId style, List<Line> lines, BitmapSource cover)
        {
            const int w = 520, h = 290; const double fps = 20.0; const int total = 40;
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(style);
            root.Children.Add(host);
            root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h));
            var s = new LightSettings { ShowStageMetadata = false };
            var frames = new List<BitmapSource>(total);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int f = 0; f < total; f++)
            {
                double t = 2.75 + f / fps;
                host.Sync(lines, LyricTimingKind.WordTimed, t, 0.55 + 0.2 * Math.Sin(t * 3.0), false, null, s, cover, "Kıyıda", "Ahenk", true, false, 1);
                host.InvalidateArrange(); root.UpdateLayout();
                rtb.Clear(); rtb.Render(root);
                frames.Add(Quantize(rtb));
            }
            WriteAndLogGif(label, path, frames, fps);
        }

        static void ExportLightingGif1x(string label, string path, string mode, bool transition = false)
        {
            const int w = 480, h = 260; const double fps = 20.0; const int total = 40;
            var rim = new Rim { Width = w, Height = h }; rim.Shape(6, 50);
            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(6, 8, 12)) };
            root.Children.Add(rim);
            root.Children.Add(new TextBlock { Text = transition ? "Aurora   →   Twin Comets   →   Silk Current" : mode, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Brushes.WhiteSmoke, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h));
            var eng = new LightingEngine();
            var desc = LightingEffectVisuals.GetDescriptor(mode);
            var s = new LightSettings { Mode = mode, Brightness = 94, GlowIntensity = 94, MotionIntensity = 100, ColorMode = "Custom", CustomColor = ColorScience.ToHex(desc.PrimaryTint), SecondColor = ColorScience.ToHex(desc.SecondaryTint), ColorCount = 2 };
            var frames = new List<BitmapSource>(total);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int f = 0; f < total; f++)
            {
                double t = f / fps;
                if (transition && (f == 10 || f == 23))
                {
                    s.Mode = f == 10 ? "Twin Comets" : "Silk Current";
                    s.CustomColor = f == 10 ? "#FF8462" : "#62E7BE";
                    s.SecondColor = f == 10 ? "#DE57BE" : "#748CF1";
                }
                var af = new AudioFrame { HasSpectrum = true, Bass = 0.45 + 0.45 * Math.Abs(Math.Sin(t * 3.2)), Energy = 0.68, Mid = 0.55, Treble = 0.45, BassOnset = (f % 8 == 0) ? 0.90 : 0.20, IsBeatLocked = true, BeatStrength = 0.85, BpmConfidence = 0.90 };
                rim.ApplyState(eng.Update(af, s, true, 1.0 / fps, t, null));
                root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
                frames.Add(Quantize(rtb));
            }
            WriteAndLogGif(label, path, frames, fps);
        }

        static void WriteAndLogGif(string label, string path, IList<BitmapSource> frames, double fps)
        {
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
            int changingPairs = 0;
            for (int i = 1; i < frames.Count; i++)
                if (HasFrameDelta(frames[i - 1], frames[i])) changingPairs++;
            long bytes = File.Exists(path) ? new FileInfo(path).Length : 0;
            bool startMidEndDiff = frames.Count >= 3 && HasFrameDelta(frames[0], frames[frames.Count / 2]) && HasFrameDelta(frames[frames.Count / 2], frames[frames.Count - 1]);
            Console.WriteLine(string.Format("  GIF_VERIFY|{0}|frames={1}|fps={2:F1}|dur={3:F2}s|changingPairs={4}/{5}|startMidEndDiff={6}|bytes={7}",
                label, frames.Count, fps, frames.Count / fps, changingPairs, Math.Max(1, frames.Count - 1), startMidEndDiff, bytes));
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
                dc.DrawRoundedRectangle(new LinearGradientBrush(c1, c2, 42), null, new Rect(0, 0, 240, 240), 14, 14);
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

        static void SavePng(BitmapSource bmp, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(path)) enc.Save(fs);
        }
    }
}
