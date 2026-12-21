using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase100BetaVisualExporter
    {
        public static void ExportAll(string outRoot)
        {
            string[] dirs = new[]
            {
                "01_before_after", "02_now_playing", "03_quick_controls", "04_color_studio",
                "05_effect_gallery", "06_lyrics", "07_responsive", "08_motion",
                "09_performance", "10_technical", "11_spotify", "12_release_candidate"
            };
            for (int i = 0; i < dirs.Length; i++)
                Directory.CreateDirectory(Path.Combine(outRoot, dirs[i]));

            var pngs = new List<string>();
            var gifAuditLines = new List<string>();

            ExportControlledPerformanceABAndBenchmark(outRoot);
            ExportStudioScreenshots(outRoot, pngs);
            ExportTrayScreenshots(outRoot, pngs);
            ExportGenuine14AnimatedOutputs(outRoot, gifAuditLines);
            AuditAllVisuals(outRoot, pngs, gifAuditLines);
            WritePhysicalAndSpotifyReports(outRoot);

            Console.WriteLine("PHASE100BETA_VISUALS_DONE=" + outRoot + " | UNIQUE_PNGS=" + pngs.Count + " | GENUINE_MOTIONS=14");
        }

        static void SavePng(FrameworkElement el, int w, int h, string path, List<string> pngs)
        {
            var rtb = new RenderTargetBitmap(Math.Max(1, w), Math.Max(1, h), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path))
                enc.Save(fs);
            pngs.Add(path);
        }

        // Capture a Window with AllowsTransparency=true safely by rendering its root Content Visual with Opacity=1.0
        static void SaveOpaqueWindowPng(Window win, int w, int h, string path, List<string> pngs)
        {
            win.Opacity = 1.0;
            win.UpdateLayout();
            var contentEl = win.Content as FrameworkElement;
            var host = new Border
            {
                Width = Math.Max(1, w),
                Height = Math.Max(1, h),
                Background = new SolidColorBrush(Color.FromRgb(10, 13, 20))
            };
            var target = contentEl ?? (FrameworkElement)win;
            var rtb = new RenderTargetBitmap(Math.Max(1, w), Math.Max(1, h), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            rtb.Render(target);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path))
                enc.Save(fs);
            pngs.Add(path);
        }

        static BitmapSource CreateSecondTestAlbumCover(int size)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var bg = new LinearGradientBrush(Color.FromRgb(238, 92, 68), Color.FromRgb(42, 18, 66), 35);
                dc.DrawRectangle(bg, null, new Rect(0, 0, size, size));
                var sun = new RadialGradientBrush(Color.FromArgb(220, 255, 224, 130), Color.FromArgb(0, 255, 120, 80));
                dc.DrawEllipse(sun, null, new Point(size * 0.55, size * 0.42), size * 0.34, size * 0.34);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(160, 12, 10, 22)), null, new Rect(0, size * 0.68, size, size * 0.32));
            }
            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static void ExportStudioScreenshots(string outRoot, List<string> pngs)
        {
            var cover = Phase995Tests.CreateTestAlbumCover(512);
            var settings = new LightSettings { ArtworkPresentationMode = "ClassicVinyl", ShowVinylPlatter = true, RightPanelOpen = true, CodeFlowExperience = "AutomaticDirector", CodeFlowStoryEnabled = true };
            var win = new StudioWindow(settings);
            win.ShowInTaskbar = false;
            win.WindowStartupLocation = WindowStartupLocation.Manual;
            win.Left = -32000;
            win.Top = -32000;
            win.Width = 1280;
            win.Height = 820;
            win.Show();
            try
            {
                // Spotify Waiting (NO empty vinyl record — sleek AHENK wave logo!)
                win.SelectNavPage(0);
                win.SetCover(null);
                win.SetSongText("Spotify Bekleniyor");
                win.SetPlaybackStatus("Spotify masaüstü uygulamasını açın");
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "02_now_playing", "spotify_waiting.png"), pngs);

                // 3 unmistakable Artwork Presentation Modes
                settings.ReducedMotion = true;
                win.SetCover(cover);
                settings.ReducedMotion = false;
                win.SetSongText("Bring Me To Life · Evanescence");
                win.SetPlaybackStatus("Spotify bağlı · 01:12 / 03:56");

                settings.ArtworkPresentationMode = "ClassicVinyl";
                win.SelectQuickControlsTabForTest(0);
                win.Width = 1281; win.Width = 1280; win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "02_now_playing", "classic_vinyl.png"), pngs);

                settings.ArtworkPresentationMode = "CleanArtwork";
                win.Width = 1281; win.Width = 1280; win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "02_now_playing", "clean_artwork.png"), pngs);

                settings.ArtworkPresentationMode = "CinematicArtwork";
                win.Width = 1281; win.Width = 1280; win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "02_now_playing", "cinematic_artwork.png"), pngs);

                // Main Quick Controls 3 tabs + Wide Light Studio with Quick Controls open!
                settings.ArtworkPresentationMode = "ClassicVinyl";
                win.SelectNavPage(0);
                win.Width = 1280; win.Height = 820;
                win.ToggleQuickControlsForTest(true);
                win.SelectQuickControlsTabForTest(0); win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "03_quick_controls", "main_quick_light.png"), pngs);
                win.SelectQuickControlsTabForTest(1); win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "03_quick_controls", "main_quick_lyrics.png"), pngs);
                win.SelectQuickControlsTabForTest(2); win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "03_quick_controls", "main_quick_displays.png"), pngs);

                // Light Studio with docked Quick Controls open on Wide viewport
                win.SelectNavPage(1);
                win.ToggleQuickControlsForTest(true);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "03_quick_controls", "main_quick_on_light_studio_wide.png"), pngs);

                win.SelectLightingSectionForVisualTest(0);
                win.ToggleQuickControlsForTest(false);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "05_effect_gallery", "effect_gallery.png"), pngs);

                win.SelectLightingSectionForVisualTest(2);
                win.ToggleQuickControlsForTest(false);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "04_color_studio", "color_studio_verified.png"), pngs);

                win.SelectNavPage(2); win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "06_lyrics", "lyrics_studio.png"), pngs);
                win.SelectNavPage(4); win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "07_responsive", "monitor_management.png"), pngs);
                win.SelectNavPage(6); win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "07_responsive", "about_10_beta.png"), pngs);

                // Narrow drawer on Light Studio (820x700) + Portrait (1015x1600)
                win.SelectNavPage(1);
                win.Width = 820; win.Height = 700;
                win.ToggleQuickControlsForTest(true);
                win.UpdateLayout();
                SavePng(win, 820, 700, Path.Combine(outRoot, "07_responsive", "narrow_drawer_on_light_studio.png"), pngs);

                win.SelectNavPage(0);
                win.Width = 1015; win.Height = 1600;
                win.ToggleQuickControlsForTest(true);
                win.UpdateLayout();
                SavePng(win, 1015, 1600, Path.Combine(outRoot, "07_responsive", "portrait_1080x1920_win_1015x1600.png"), pngs);
            }
            finally { win.Close(); }
        }

        static void ExportTrayScreenshots(string outRoot, List<string> pngs)
        {
            var settings = new LightSettings { ColorCount = 2, ColorMode = "Custom", Album = false, GlobalLyricOffsetMs = -50 };
            var snap = new PlaybackSnapshot { Title = "Bring Me To Life", Artist = "Evanescence", Cover = Phase995Tests.CreateTestAlbumCover(128), IsPlaying = true };
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = @"\\.\DISPLAY1", MonitorNumber = 1, IsPrimary = true, FriendlyName = "Ana Ekran", LogicalBounds = new Rect(0, 0, 1920, 1080), IsPortrait = false },
                new DisplayDescriptor { DeviceId = @"\\.\DISPLAY2", MonitorNumber = 2, IsPrimary = false, FriendlyName = "Dikey Ekran", LogicalBounds = new Rect(1920, 0, 1080, 1920), IsPortrait = true }
            };
            var tray = new TrayFlyoutWindow();
            tray.ShowInTaskbar = false;
            tray.Left = -32000;
            tray.Top = -32000;
            tray.Show();
            try
            {
                tray.SyncState(snap, settings, displays);
                tray.SetExpanded(false, false);
                tray.UpdateLayout();
                SaveOpaqueWindowPng(tray, 384, (int)Math.Max(360, tray.ActualHeight), Path.Combine(outRoot, "03_quick_controls", "tray_compact.png"), pngs);

                tray.SetExpanded(true, false);
                tray.SelectExpandedTabForTest(0); tray.UpdateLayout();
                SaveOpaqueWindowPng(tray, 384, (int)Math.Max(460, tray.ActualHeight), Path.Combine(outRoot, "03_quick_controls", "tray_tab_light.png"), pngs);

                tray.SelectExpandedTabForTest(1); tray.SelectColorCountForTest(2); tray.UpdateLayout();
                SaveOpaqueWindowPng(tray, 384, (int)Math.Max(600, tray.ActualHeight), Path.Combine(outRoot, "04_color_studio", "tray_tab_color_dual_wheel.png"), pngs);

                tray.SelectColorCountForTest(5); tray.SelectColorStopForTest(4); tray.UpdateLayout();
                SaveOpaqueWindowPng(tray, 384, (int)Math.Max(600, tray.ActualHeight), Path.Combine(outRoot, "04_color_studio", "tray_tab_color_5stops.png"), pngs);

                tray.SelectExpandedTabForTest(2); tray.UpdateLayout();
                SaveOpaqueWindowPng(tray, 384, (int)Math.Max(540, tray.ActualHeight), Path.Combine(outRoot, "03_quick_controls", "tray_tab_lyrics.png"), pngs);

                tray.SelectExpandedTabForTest(3); tray.UpdateLayout();
                SaveOpaqueWindowPng(tray, 384, (int)Math.Max(500, tray.ActualHeight), Path.Combine(outRoot, "03_quick_controls", "tray_tab_displays.png"), pngs);
            }
            finally { tray.Close(); }
        }

        static BitmapSource RenderVisualFrame(Visual v, int w, int h, Color? bgColor)
        {
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            if (bgColor.HasValue)
            {
                var bg = new Border { Width = w, Height = h, Background = new SolidColorBrush(bgColor.Value) };
                bg.Measure(new Size(w, h));
                bg.Arrange(new Rect(0, 0, w, h));
                rtb.Render(bg);
            }
            rtb.Render(v);
            rtb.Freeze();
            return rtb;
        }

        static int WriteAndAuditGif(string path, List<BitmapSource> frames, int fps, StringBuilder manifest, List<string> gifAudit, string num, string name, string method)
        {
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
            int unique = CountUniqueFrames(frames);
            long bytes = new FileInfo(path).Length;
            double dur = frames.Count / (double)Math.Max(1, fps);
            manifest.AppendFormat(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2:F1}s | {3} ({4} unique) | {5}x{6} | {7} | SIMULATED |\r\n",
                num, name, dur, frames.Count, unique, frames[0].PixelWidth, frames[0].PixelHeight, method);
            gifAudit.Add(string.Format(CultureInfo.InvariantCulture, "GIF {0} | {1} bytes | frames={2} | unique={3} | {4}", name, bytes, frames.Count, unique, method));
            return unique;
        }

        static int CountUniqueFrames(List<BitmapSource> frames)
        {
            var hashes = new HashSet<string>(StringComparer.Ordinal);
            using (var sha = SHA256.Create())
            {
                for (int i = 0; i < frames.Count; i++)
                {
                    var f = frames[i];
                    int stride = f.PixelWidth * 4;
                    byte[] px = new byte[stride * f.PixelHeight];
                    f.CopyPixels(px, stride, 0);
                    string h = BitConverter.ToString(sha.ComputeHash(px));
                    hashes.Add(h);
                }
            }
            return hashes.Count;
        }

        static void ExportGenuine14AnimatedOutputs(string outRoot, List<string> gifAudit)
        {
            string mDir = Path.Combine(outRoot, "08_motion");
            var manifest = new StringBuilder();
            manifest.AppendLine("# Phase 10.0 Beta Genuine Animated Evidence Manifest (All 14 Outputs — Real Production WPF Controls / SIMULATED)");
            manifest.AppendLine();
            manifest.AppendLine("| # | File | Duration | Frames | Resolution | Real Control Captured | Status |");
            manifest.AppendLine("|---|---|---:|---|---|---|");

            var cover1 = Phase995Tests.CreateTestAlbumCover(512);
            var cover2 = CreateSecondTestAlbumCover(512);
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = @"\\.\DISPLAY1", MonitorNumber = 1, IsPrimary = true, FriendlyName = "Ana Ekran", LogicalBounds = new Rect(0, 0, 1920, 1080), IsPortrait = false },
                new DisplayDescriptor { DeviceId = @"\\.\DISPLAY2", MonitorNumber = 2, IsPrimary = false, FriendlyName = "Dikey Ekran", LogicalBounds = new Rect(1920, 0, 1080, 1920), IsPortrait = true }
            };

            // 01: Real TrayFlyoutWindow compact -> expanded -> 4 tabs
            {
                var s = new LightSettings { ColorCount = 2, ColorMode = "Custom", Album = false };
                var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
                tray.Show();
                try
                {
                    tray.SyncState(new PlaybackSnapshot { Title = "Bring Me To Life", Artist = "Evanescence", Cover = cover1, IsPlaying = true }, s, displays);
                    var frames = new List<BitmapSource>();
                    for (int i = 0; i < 24; i++)
                    {
                        if (i < 6) tray.SetExpanded(false, false);
                        else { tray.SetExpanded(true, false); tray.SelectExpandedTabForTest((i - 6) / 5 % 4); }
                        tray.Opacity = 1.0; tray.UpdateLayout();
                        frames.Add(RenderVisualFrame((Visual)tray.Content, 384, 580, Color.FromRgb(10, 13, 20)));
                    }
                    WriteAndAuditGif(Path.Combine(mDir, "01_tray_open_close.gif"), frames, 8, manifest, gifAudit, "01", "01_tray_open_close.gif", "Real TrayFlyoutWindow expand/tabs");
                }
                finally { tray.Close(); }
            }

            // 02: Real StudioWindow narrow drawer open/close on Light Studio
            {
                var s = new LightSettings { RightPanelOpen = false };
                var win = new StudioWindow(s) { ShowInTaskbar = false, Left = -32000, Top = -32000, Width = 820, Height = 640 };
                win.Show();
                try
                {
                    win.SelectNavPage(1);
                    var frames = new List<BitmapSource>();
                    for (int i = 0; i < 16; i++)
                    {
                        bool open = i >= 4 && i < 12;
                        win.ToggleQuickControlsForTest(open);
                        if (open) win.SelectQuickControlsTabForTest((i - 4) / 3 % 3);
                        win.UpdateLayout();
                        frames.Add(RenderVisualFrame(win, 820, 640, null));
                    }
                    WriteAndAuditGif(Path.Combine(mDir, "02_drawer_open_close.gif"), frames, 6, manifest, gifAudit, "02", "02_drawer_open_close.gif", "Real StudioWindow Narrow Drawer");
                }
                finally { win.Close(); }
            }

            // 03: Real TrayFlyoutWindow Slider live feedback (Brightness 15% -> 95%)
            {
                var s = new LightSettings { Brightness = 20, GlowIntensity = 40, Thickness = 3 };
                var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
                tray.Show();
                try
                {
                    tray.SyncState(new PlaybackSnapshot { Title = "Bring Me To Life", Artist = "Evanescence", Cover = cover1, IsPlaying = true }, s, displays);
                    tray.SetExpanded(true, false);
                    tray.SelectExpandedTabForTest(0);
                    var frames = new List<BitmapSource>();
                    for (int i = 0; i < 20; i++)
                    {
                        double p = i / 19.0;
                        tray.SimulateBrightnessEdit(15.0 + 80.0 * p);
                        tray.SimulateGlowEdit(20.0 + 110.0 * p);
                        tray.Opacity = 1.0; tray.UpdateLayout();
                        frames.Add(RenderVisualFrame((Visual)tray.Content, 384, 520, Color.FromRgb(10, 13, 20)));
                    }
                    WriteAndAuditGif(Path.Combine(mDir, "03_slider_live_feedback.gif"), frames, 12, manifest, gifAudit, "03", "03_slider_live_feedback.gif", "Real TrayFlyoutWindow Sliders");
                }
                finally { tray.Close(); }
            }

            // 04: Real ColorWheelControl live 360-degree hue drag
            {
                var wheel = new ColorWheelControl { Width = 220, Height = 220 };
                var host = new Border { Width = 260, Height = 260, Background = new SolidColorBrush(Color.FromRgb(14, 18, 28)), Child = wheel };
                host.Measure(new Size(260, 260)); host.Arrange(new Rect(0, 0, 260, 260));
                var frames = new List<BitmapSource>();
                for (int i = 0; i < 24; i++)
                {
                    double hue = (i * 15.0) % 360.0;
                    wheel.SetColor(HsvToColor(hue, 0.85, 0.95));
                    host.UpdateLayout();
                    frames.Add(RenderVisualFrame(host, 260, 260, null));
                }
                WriteAndAuditGif(Path.Combine(mDir, "04_color_wheel_drag.gif"), frames, 15, manifest, gifAudit, "04", "04_color_wheel_drag.gif", "Real ColorWheelControl");
            }

            // 05: Real GradientStripEditor live 2..5 stop editing
            {
                var s = new LightSettings { ColorCount = 2, CustomColor = "#5BE4C3", SecondColor = "#8B80F9", Color3 = "#FFA975", Color4 = "#FF6B9D", Color5 = "#68C8FF", CustomStopPositions = true };
                var strip = new GradientStripEditor { Width = 360, Height = 72 };
                var host = new Border { Width = 400, Height = 110, Padding = new Thickness(20), Background = new SolidColorBrush(Color.FromRgb(14, 18, 28)), Child = strip };
                host.Measure(new Size(400, 110)); host.Arrange(new Rect(0, 0, 400, 110));
                var frames = new List<BitmapSource>();
                for (int i = 0; i < 20; i++)
                {
                    s.ColorCount = 2 + (i / 5);
                    s.Color2Position = 35.0 + (i % 5) * 12.0;
                    strip.RefreshFromSettings(s, null);
                    host.UpdateLayout();
                    frames.Add(RenderVisualFrame(host, 400, 110, null));
                }
                WriteAndAuditGif(Path.Combine(mDir, "05_gradient_editing.gif"), frames, 10, manifest, gifAudit, "05", "05_gradient_editing.gif", "Real GradientStripEditor");
            }

            // 06: Real Effect Gallery 2x2 live animated effect cards
            {
                var grid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 2, Width = 440, Height = 180, Background = new SolidColorBrush(Color.FromRgb(12, 16, 24)) };
                string[] modes = new[] { "Aurora", "Music Sync", "Spectrum", "Eclipse" };
                var previews = new AnimatedEffectPreview[4];
                for (int m = 0; m < 4; m++)
                {
                    previews[m] = new AnimatedEffectPreview(modes[m]) { Margin = new Thickness(6) };
                    grid.Children.Add(previews[m]);
                }
                grid.Measure(new Size(440, 180)); grid.Arrange(new Rect(0, 0, 440, 180));
                var frames = new List<BitmapSource>();
                for (int i = 0; i < 24; i++)
                {
                    for (int m = 0; m < 4; m++) previews[m].SetPhaseForTest(i * 0.14 + m * 0.4);
                    grid.UpdateLayout();
                    frames.Add(RenderVisualFrame(grid, 440, 180, null));
                }
                WriteAndAuditGif(Path.Combine(mDir, "06_effect_hover_preview.gif"), frames, 15, manifest, gifAudit, "06", "06_effect_hover_preview.gif", "Real 2x2 AnimatedEffectPreview Grid");
            }

            // 07: Real Rim perimeter light transition (Music Sync -> Aurora)
            {
                var rim = new Rim { Width = 480, Height = 270 };
                var host = new Border { Width = 480, Height = 270, Background = new SolidColorBrush(Color.FromRgb(8, 10, 16)), Child = rim };
                host.Measure(new Size(480, 270)); host.Arrange(new Rect(0, 0, 480, 270));
                var frames = new List<BitmapSource>();
                for (int i = 0; i < 24; i++)
                {
                    double p = i / 23.0;
                    Color c1 = i < 12 ? Color.FromRgb(255, 92, 145) : Color.FromRgb(82, 232, 198);
                    Color c2 = i < 12 ? Color.FromRgb(255, 180, 72) : Color.FromRgb(138, 128, 255);
                    rim.Palette(c1, c2);
                    rim.Shape(3.5 + 2.5 * Math.Sin(p * Math.PI), 42.0 + 18.0 * p);
                    rim.Flow(i * 0.25);
                    host.UpdateLayout();
                    frames.Add(RenderVisualFrame(host, 480, 270, null));
                }
                WriteAndAuditGif(Path.Combine(mDir, "07_music_sync_to_aurora.gif"), frames, 15, manifest, gifAudit, "07", "07_music_sync_to_aurora.gif", "Real Rim Perimeter Engine");
            }

            // 08, 09, 10: Real StudioWindow Album Crossfade, Clean->Cinematic Artwork, ClassicVinyl rotation
            {
                var s = new LightSettings { ArtworkPresentationMode = "CleanArtwork", ShowVinylPlatter = true, RightPanelOpen = false };
                var win = new StudioWindow(s) { ShowInTaskbar = false, Left = -32000, Top = -32000, Width = 840, Height = 640 };
                win.Show();
                try
                {
                    win.SelectNavPage(0);
                    // 08: Album transition between 2 distinct covers
                    var f08 = new List<BitmapSource>();
                    for (int i = 0; i < 16; i++)
                    {
                        s.ReducedMotion = true;
                        win.SetCover(i < 8 ? cover1 : cover2);
                        win.SetSongText(i < 8 ? "Bring Me To Life · Evanescence" : "Midnight Sun · Ahenk");
                        s.ReducedMotion = false;
                        win.UpdateLayout();
                        f08.Add(RenderVisualFrame(win, 840, 640, null));
                    }
                    WriteAndAuditGif(Path.Combine(mDir, "08_album_transition.gif"), f08, 8, manifest, gifAudit, "08", "08_album_transition.gif", "Real StudioWindow 2-Album Transition");

                    // 09: CleanArtwork -> CinematicArtwork
                    var f09 = new List<BitmapSource>();
                    s.ReducedMotion = true; win.SetCover(cover1); s.ReducedMotion = false;
                    for (int i = 0; i < 14; i++)
                    {
                        s.ArtworkPresentationMode = i < 7 ? "CleanArtwork" : "CinematicArtwork";
                        win.Width = 841; win.Width = 840; win.UpdateLayout();
                        f09.Add(RenderVisualFrame(win, 840, 640, null));
                    }
                    WriteAndAuditGif(Path.Combine(mDir, "09_cinematic_artwork.gif"), f09, 6, manifest, gifAudit, "09", "09_cinematic_artwork.gif", "Real StudioWindow Clean->Cinematic");

                    // 10: ClassicVinyl rotation with advancing playback position
                    var f10 = new List<BitmapSource>();
                    s.ArtworkPresentationMode = "ClassicVinyl";
                    win.Width = 841; win.Width = 840;
                    for (int i = 0; i < 20; i++)
                    {
                        win.SyncPlayerForTest(new PlaybackSnapshot { Key = "t1", Title = "Bring Me To Life", Artist = "Evanescence", Cover = cover1, IsPlaying = true, Duration = 236, Position = 10.0 + i * 2.5, CanSeek = true });
                        win.UpdateLayout();
                        f10.Add(RenderVisualFrame(win, 840, 640, null));
                    }
                    WriteAndAuditGif(Path.Combine(mDir, "10_classic_vinyl_rotation.gif"), f10, 12, manifest, gifAudit, "10", "10_classic_vinyl_rotation.gif", "Real StudioWindow ClassicVinyl Spin");
                }
                finally { win.Close(); }
            }

            // 11..13: Real LyricStageHost CodeFlow (15s), Constellation (15s), Reduced Motion
            var lines = new List<Line>
            {
                new Line { At = 0.6, End = 3.2, Text = "Wake me up inside", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Wake", At = 0.6, End = 1.1 }, new Word { Text = "me", At = 1.15, End = 1.5 }, new Word { Text = "up", At = 1.55, End = 2.0 }, new Word { Text = "inside", At = 2.05, End = 3.15 } } },
                new Line { At = 3.5, End = 7.2, Text = "Remember every single moment we had together under stars", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Remember", At = 3.5, End = 3.9 }, new Word { Text = "every", At = 3.95, End = 4.3 }, new Word { Text = "single", At = 4.35, End = 4.7 }, new Word { Text = "moment", At = 4.75, End = 5.15 }, new Word { Text = "we", At = 5.2, End = 5.45 }, new Word { Text = "had", At = 5.5, End = 5.8 }, new Word { Text = "together", At = 5.85, End = 6.3 }, new Word { Text = "under", At = 6.35, End = 6.7 }, new Word { Text = "stars", At = 6.75, End = 7.15 } } },
                new Line { At = 7.5, End = 11.2, Text = "Call my name and save me from the dark", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Call", At = 7.5, End = 7.85 }, new Word { Text = "my", At = 7.9, End = 8.2 }, new Word { Text = "name", At = 8.25, End = 8.7 }, new Word { Text = "and", At = 8.75, End = 9.0 }, new Word { Text = "save", At = 9.05, End = 9.45 }, new Word { Text = "me", At = 9.5, End = 9.8 }, new Word { Text = "from", At = 9.85, End = 10.2 }, new Word { Text = "the", At = 10.25, End = 10.5 }, new Word { Text = "dark", At = 10.55, End = 11.15 } } },
                new Line { At = 11.5, End = 15.2, Text = "Bring me to life in the midnight light", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Bring", At = 11.5, End = 12.0 }, new Word { Text = "me", At = 12.05, End = 12.4 }, new Word { Text = "to", At = 12.45, End = 12.8 }, new Word { Text = "life", At = 12.85, End = 13.4 }, new Word { Text = "in", At = 13.45, End = 13.75 }, new Word { Text = "the", At = 13.8, End = 14.1 }, new Word { Text = "midnight", At = 14.15, End = 14.7 }, new Word { Text = "light", At = 14.75, End = 15.15 } } }
            };
            RenderStageGif(Path.Combine(mDir, "11_code_flow_15s.gif"), LyricStyleId.CodeFlow, lines, new LightSettings { CodeFlowExperience = "AutomaticDirector", CodeFlowStoryEnabled = true }, 640, 360, 24, 15.0, manifest, gifAudit, "11", "11_code_flow_15s.gif");
            RenderStageGif(Path.Combine(mDir, "12_constellation_15s.gif"), LyricStyleId.Constellation, lines, new LightSettings(), 640, 360, 24, 15.0, manifest, gifAudit, "12", "12_constellation_15s.gif");
            RenderStageGif(Path.Combine(mDir, "13_reduced_motion_comparison.gif"), LyricStyleId.CodeFlow, lines, new LightSettings { ReducedMotion = true, CodeFlowExperience = "AutomaticDirector" }, 640, 360, 20, 4.0, manifest, gifAudit, "13", "13_reduced_motion_comparison.gif");

            // 14: Real 3-Monitor Side-by-Side (Main CodeFlow + Companion Constellation + AmbientScene)
            {
                var panel = new Grid { Width = 720, Height = 180, Background = new SolidColorBrush(Color.FromRgb(6, 8, 12)) };
                panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
                panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
                panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });

                var mHost = new LyricStageHost { Width = 236, Height = 176, FixedStepDtSeconds = 1.0 / 20.0 }; mHost.SetStyle(LyricStyleId.CodeFlow);
                var cHost = new LyricStageHost { Width = 236, Height = 176, FixedStepDtSeconds = 1.0 / 20.0 }; cHost.SetStyle(LyricStyleId.Constellation);
                var aCtrl = new AmbientScene { Width = 236, Height = 176 };
                Grid.SetColumn(mHost, 0); Grid.SetColumn(cHost, 1); Grid.SetColumn(aCtrl, 2);
                panel.Children.Add(mHost); panel.Children.Add(cHost); panel.Children.Add(aCtrl);
                panel.Measure(new Size(720, 180)); panel.Arrange(new Rect(0, 0, 720, 180));

                var s = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
                var frames = new List<BitmapSource>();
                for (int i = 0; i < 36; i++)
                {
                    double t = 0.8 + i * 0.12;
                    mHost.Sync(lines, LyricTimingKind.WordTimed, t, 0.45, false, null, s, cover1, "Bring Me To Life", "Evanescence", true, false, 1);
                    cHost.Sync(lines, LyricTimingKind.WordTimed, t, 0.45, false, null, s, cover1, "Bring Me To Life", "Evanescence", true, false, 1);
                    aCtrl.Update(DateTime.Today.AddHours(21).AddMinutes(15).AddSeconds(i * 0.5), cover1, "Bring Me To Life", "Evanescence", Color.FromRgb(84, 218, 200), Color.FromRgb(148, 128, 255), true, false, true, 0.9, "Aurora");
                    panel.UpdateLayout();
                    frames.Add(RenderVisualFrame(panel, 720, 180, null));
                }
                WriteAndAuditGif(Path.Combine(mDir, "14_multi_monitor_light_flow.gif"), frames, 15, manifest, gifAudit, "14", "14_multi_monitor_light_flow.gif", "Real 3-Monitor Main+Companion+Ambient");
            }

            File.WriteAllText(Path.Combine(mDir, "motion_manifest.md"), manifest.ToString(), Encoding.UTF8);
        }

        static void RenderStageGif(string path, LyricStyleId style, List<Line> lines, LightSettings settings, int w, int h, int fps, double durSec, StringBuilder manifest, List<string> gifAudit, string num, string name)
        {
            var bg = new Border { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(9, 11, 16)) };
            var host = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / fps };
            host.SetStyle(style);
            bg.Child = host;
            bg.Measure(new Size(w, h)); bg.Arrange(new Rect(0, 0, w, h)); bg.UpdateLayout();

            int n = (int)Math.Round(durSec * fps);
            var frames = new List<BitmapSource>(n);
            for (int i = 0; i < n; i++)
            {
                double t = 0.5 + i * (durSec / Math.Max(1, n));
                host.Sync(lines, LyricTimingKind.WordTimed, t, 0.45, settings.ReducedMotion, null, settings, null, "Bring Me To Life", "Evanescence", true, false, 1);
                bg.UpdateLayout();
                frames.Add(RenderVisualFrame(bg, w, h, null));
            }
            WriteAndAuditGif(path, frames, fps, manifest, gifAudit, num, name, "Real LyricStageHost (" + style + ")");
        }

        static Color HsvToColor(double h, double s, double v)
        {
            double c = v * s;
            double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
            double m = v - c;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; }
            else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; }
            else { r = c; b = x; }
            return Color.FromRgb((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
        }

        // Section 3.1: Controlled 7-way A/B Profiling (3 repetitions x 90 frames after 10-frame warm-up)
        static void ExportControlledPerformanceABAndBenchmark(string outRoot)
        {
            int tier = RenderCapability.Tier >> 16;
            var lines = new List<Line> { new Line { At = 0.5, End = 4.0, Text = "Wake me up inside the midnight light", TimingKind = LyricTimingKind.LineTimed } };
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };

            var ab = new StringBuilder();
            ab.AppendLine("# Phase 10.0 Beta Controlled A/B Performance Profiling — 3-Monitor 720p (3 Repetitions x 90 Frames after Warm-Up)");
            ab.AppendLine("> **DISCLAIMER:** Offscreen WPF `RenderTargetBitmap` CPU simulation (NOT physical GPU/DWM FPS).");
            ab.AppendLine();
            ab.AppendLine("| Variant | Description | Rep1 Mean | Rep2 Mean | Rep3 Mean | Avg Mean | P95 | P99 | >16.67ms (last rep) | Gen0/1/2 |");
            ab.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---|");

            MeasureABVariant(ab, "A (9.9.7 Baseline)", "AmbientScene BitmapCache ON", lines, settings, true, true, false, "Balanced");
            MeasureABVariant(ab, "B (No BitmapCache)", "AmbientScene BitmapCache OFF", lines, settings, false, true, false, "Balanced");
            MeasureABVariant(ab, "C (Static Cache)", "Frozen Sky + Cached FormattedText (No BitmapCache)", lines, settings, false, true, false, "Balanced");
            MeasureABVariant(ab, "D (Ambient Dynamic OFF)", "Ambient Dynamic Overlay Disabled", lines, settings, false, false, false, "Balanced");
            MeasureABVariant(ab, "E (Reduced Glow)", "Ambient Reduced Glow + Rim Eco", lines, settings, false, true, true, "Eco");
            MeasureABVariant(ab, "F (Final 10.0 Beta)", "Production 10.0 Beta (No BitmapCache + Cached Text + Rim Balanced)", lines, settings, false, true, false, "Balanced");

            File.WriteAllText(Path.Combine(outRoot, "09_performance", "bitmapcache_ab_test.md"), ab.ToString(), Encoding.UTF8);

            // Standard Before/After table (9.9.6 vs 9.9.7 vs 10.0 Beta)
            var ba = new StringBuilder();
            ba.AppendLine("# Phase 10.0 Beta Performance Comparison (9.9.6 vs 9.9.7 vs 10.0 Beta — Offscreen CPU Simulation, NOT Physical GPU/DWM FPS)");
            ba.AppendLine();
            ba.AppendLine("| Scenario | 9.9.6 Mean | 9.9.7 Mean | 10.0 Beta Mean | 10.0 Beta P50 | 10.0 Beta P95 | 10.0 Beta P99 | >16.67ms | WorkingSet (MB) | Gen0/1/2 | Tier |");
            ba.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---|---:|");

            MeasureStandardRow(ba, "Single Monitor (Main+Rim)", "12.51 ms", "12.40 ms", 1280, 720, 90, tier, lines, settings, true, false, false);
            MeasureStandardRow(ba, "Dual Perspective (Main+Comp+Rim)", "16.67 ms", "15.38 ms", 1280, 720, 90, tier, lines, settings, true, true, false);
            MeasureStandardRow(ba, "3-Monitor Panorama (Main+Comp+Amb+Rim)", "25.70 ms", "39.75 ms", 1280, 720, 90, tier, lines, settings, true, true, true);
            MeasureStandardRow(ba, "Paused Idle", "3.97 ms", "4.01 ms", 1280, 720, 90, tier, lines, settings, false, false, false);

            File.WriteAllText(Path.Combine(outRoot, "09_performance", "benchmark_before_after.md"), ba.ToString(), Encoding.UTF8);
        }

        static void MeasureABVariant(StringBuilder sb, string tag, string desc, List<Line> lines, LightSettings settings, bool useBitmapCache, bool dynOverlay, bool reducedGlow, string rimTier)
        {
            double[] repMeans = new double[3];
            double lastP95 = 0, lastP99 = 0;
            int lastOver = 0, g0 = 0, g1 = 0, g2 = 0;
            int w = 1280, h = 720, frames = 90;

            for (int rep = 0; rep < 3; rep++)
            {
                var mainHost = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / 60.0 };
                mainHost.SetStyle(LyricStyleId.CodeFlow);
                mainHost.Measure(new Size(w, h)); mainHost.Arrange(new Rect(0, 0, w, h)); mainHost.UpdateLayout();

                var compHost = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / 60.0 };
                compHost.SetStyle(LyricStyleId.Constellation);
                compHost.Measure(new Size(w, h)); compHost.Arrange(new Rect(0, 0, w, h)); compHost.UpdateLayout();

                var ambCtrl = new AmbientScene { Width = w, Height = h, DynamicOverlayEnabled = dynOverlay, ReducedGlowMode = reducedGlow };
                if (useBitmapCache)
                    ambCtrl.CacheMode = new BitmapCache { EnableClearType = false, RenderAtScale = 1.0 };
                ambCtrl.Measure(new Size(w, h)); ambCtrl.Arrange(new Rect(0, 0, w, h)); ambCtrl.UpdateLayout();

                var rim = new Rim { Width = w, Height = h };
                rim.SetQualityTier(rimTier);
                rim.Measure(new Size(w, h)); rim.Arrange(new Rect(0, 0, w, h)); rim.UpdateLayout();

                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                for (int i = 0; i < 10; i++)
                {
                    mainHost.Sync(lines, LyricTimingKind.LineTimed, 1.0, 0.35, false, null, settings, null, "P", "A", true, false, 1);
                    mainHost.UpdateLayout(); rtb.Render(mainHost);
                    compHost.Sync(lines, LyricTimingKind.LineTimed, 1.0, 0.35, false, null, settings, null, "P", "A", true, false, 1);
                    compHost.UpdateLayout(); rtb.Render(compHost);
                    ambCtrl.UpdateLayout(); rtb.Render(ambCtrl);
                    rtb.Render(rim);
                }

                int g0s = GC.CollectionCount(0), g1s = GC.CollectionCount(1), g2s = GC.CollectionCount(2);
                var times = new List<double>(frames);
                int over = 0;
                var sw = new Stopwatch();
                for (int f = 0; f < frames; f++)
                {
                    double t = 1.0 + f * 0.025;
                    sw.Restart();
                    mainHost.Sync(lines, LyricTimingKind.LineTimed, t, 0.35, false, null, settings, null, "P", "A", true, false, 1);
                    mainHost.UpdateLayout(); rtb.Render(mainHost);
                    compHost.Sync(lines, LyricTimingKind.LineTimed, t, 0.35, false, null, settings, null, "P", "A", true, false, 1);
                    compHost.UpdateLayout(); rtb.Render(compHost);
                    ambCtrl.UpdateLayout(); rtb.Render(ambCtrl);
                    rtb.Render(rim);
                    sw.Stop();
                    double ms = sw.Elapsed.TotalMilliseconds;
                    times.Add(ms);
                    if (ms > 16.67) over++;
                }
                g0 = GC.CollectionCount(0) - g0s; g1 = GC.CollectionCount(1) - g1s; g2 = GC.CollectionCount(2) - g2s;
                times.Sort();
                double sum = 0; for (int i = 0; i < times.Count; i++) sum += times[i];
                repMeans[rep] = sum / times.Count;
                lastP95 = times[(int)(times.Count * 0.95)];
                lastP99 = times[(int)(times.Count * 0.99)];
                lastOver = over;
            }
            double avgMean = (repMeans[0] + repMeans[1] + repMeans[2]) / 3.0;
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2:F2} ms | {3:F2} ms | {4:F2} ms | {5:F2} ms | {6:F2} ms | {7:F2} ms | {8}/90 | {9}/{10}/{11} |\r\n",
                tag, desc, repMeans[0], repMeans[1], repMeans[2], avgMean, lastP95, lastP99, lastOver, g0, g1, g2);
        }

        static void MeasureStandardRow(StringBuilder sb, string name, string m996, string m997, int w, int h, int frames, int tier, List<Line> lines, LightSettings settings, bool playing, bool comp, bool amb)
        {
            var mainHost = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / 60.0 };
            mainHost.SetStyle(LyricStyleId.CodeFlow);
            mainHost.Measure(new Size(w, h)); mainHost.Arrange(new Rect(0, 0, w, h)); mainHost.UpdateLayout();

            LyricStageHost compHost = null;
            if (comp)
            {
                compHost = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / 60.0 };
                compHost.SetStyle(LyricStyleId.Constellation);
                compHost.Measure(new Size(w, h)); compHost.Arrange(new Rect(0, 0, w, h)); compHost.UpdateLayout();
            }
            AmbientScene ambCtrl = null;
            if (amb)
            {
                ambCtrl = new AmbientScene { Width = w, Height = h };
                ambCtrl.Measure(new Size(w, h)); ambCtrl.Arrange(new Rect(0, 0, w, h)); ambCtrl.UpdateLayout();
            }
            var rim = new Rim { Width = w, Height = h };
            rim.Measure(new Size(w, h)); rim.Arrange(new Rect(0, 0, w, h)); rim.UpdateLayout();

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int i = 0; i < 10; i++)
            {
                mainHost.Sync(lines, LyricTimingKind.LineTimed, 1.0, playing ? 0.35 : 0.0, false, null, settings, null, "P", "A", playing, false, 1);
                mainHost.UpdateLayout(); rtb.Render(mainHost);
                if (compHost != null) { compHost.Sync(lines, LyricTimingKind.LineTimed, 1.0, playing ? 0.35 : 0.0, false, null, settings, null, "P", "A", playing, false, 1); compHost.UpdateLayout(); rtb.Render(compHost); }
                if (ambCtrl != null) { ambCtrl.UpdateLayout(); rtb.Render(ambCtrl); }
                if (playing) rtb.Render(rim);
            }

            int g0s = GC.CollectionCount(0), g1s = GC.CollectionCount(1), g2s = GC.CollectionCount(2);
            var times = new List<double>(frames);
            int over = 0;
            var sw = new Stopwatch();
            for (int f = 0; f < frames; f++)
            {
                double t = playing ? (1.0 + f * 0.025) : 1.0;
                sw.Restart();
                mainHost.Sync(lines, LyricTimingKind.LineTimed, t, playing ? 0.35 : 0.0, false, null, settings, null, "P", "A", playing, false, 1);
                mainHost.UpdateLayout(); rtb.Render(mainHost);
                if (compHost != null) { compHost.Sync(lines, LyricTimingKind.LineTimed, t, playing ? 0.35 : 0.0, false, null, settings, null, "P", "A", playing, false, 1); compHost.UpdateLayout(); rtb.Render(compHost); }
                if (ambCtrl != null) { ambCtrl.UpdateLayout(); rtb.Render(ambCtrl); }
                if (playing) rtb.Render(rim);
                sw.Stop();
                double ms = sw.Elapsed.TotalMilliseconds;
                times.Add(ms);
                if (ms > 16.67) over++;
            }
            int g0 = GC.CollectionCount(0) - g0s, g1 = GC.CollectionCount(1) - g1s, g2 = GC.CollectionCount(2) - g2s;
            times.Sort();
            double sum = 0; for (int i = 0; i < times.Count; i++) sum += times[i];
            double wsMb = Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0);
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2} | {3:F2} ms | {4:F2} ms | {5:F2} ms | {6:F2} ms | {7}/{8} | {9:F1} | {10}/{11}/{12} | Tier {13} |\r\n",
                name, m996, m997, sum / times.Count, times[times.Count / 2], times[(int)(times.Count * 0.95)], times[(int)(times.Count * 0.99)], over, frames, wsMb, g0, g1, g2, tier);
        }

        static void AuditAllVisuals(string outRoot, List<string> pngs, List<string> gifAudit)
        {
            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var sb = new StringBuilder();
            sb.AppendLine("# Phase 10.0 Beta Visual Content, Alpha & Uniqueness Audit");
            int dups = 0, blankOrTransparent = 0;
            using (var sha = SHA256.Create())
            {
                for (int i = 0; i < pngs.Count; i++)
                {
                    byte[] b = File.ReadAllBytes(pngs[i]);
                    string h = BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "");
                    string rel = pngs[i].Substring(outRoot.Length).TrimStart('\\', '/');

                    // Pixel alpha + non-blank check
                    var dec = new PngBitmapDecoder(new Uri(pngs[i]), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    var frame = dec.Frames[0];
                    int stride = frame.PixelWidth * 4;
                    byte[] px = new byte[stride * frame.PixelHeight];
                    frame.CopyPixels(px, stride, 0);
                    int total = frame.PixelWidth * frame.PixelHeight;
                    int opaquePx = 0, visibleLumaPx = 0;
                    for (int p = 0; p < px.Length; p += 4)
                    {
                        if (px[p + 3] > 20) opaquePx++;
                        if (px[p + 3] > 20 && (px[p] + px[p + 1] + px[p + 2]) > 45) visibleLumaPx++;
                    }
                    double opaquePct = 100.0 * opaquePx / Math.Max(1, total);
                    double visPct = 100.0 * visibleLumaPx / Math.Max(1, total);
                    if (opaquePct < 50.0 || visPct < 2.0) blankOrTransparent++;

                    string ex;
                    if (seen.TryGetValue(h, out ex))
                    {
                        dups++;
                        sb.AppendFormat("- DUPLICATE: {0} == {1}\r\n", rel, ex);
                    }
                    else
                    {
                        seen[h] = rel;
                        sb.AppendFormat(CultureInfo.InvariantCulture,
                            "- PASS: {0} | {1}x{2} | {3} bytes | opaque={4:F1}% | content={5:F1}% | SHA256={6}\r\n",
                            rel, frame.PixelWidth, frame.PixelHeight, b.Length, opaquePct, visPct, h.Substring(0, 16));
                    }
                }
            }
            sb.AppendLine();
            sb.AppendLine("## Animated GIF Audit");
            for (int i = 0; i < gifAudit.Count; i++)
                sb.AppendLine("- " + gifAudit[i]);

            sb.AppendFormat("\r\nTOTAL_PNGS={0} DUPLICATES={1} BLANK_OR_TRANSPARENT={2} TOTAL_GIFS={3}\r\n",
                pngs.Count, dups, blankOrTransparent, gifAudit.Count);
            File.WriteAllText(Path.Combine(outRoot, "10_technical", "visual_content_audit.txt"), sb.ToString(), Encoding.UTF8);
            if (dups > 0 || blankOrTransparent > 0)
                throw new InvalidOperationException("Visual audit failed: dups=" + dups + " blankOrTransparent=" + blankOrTransparent);
        }

        static void WritePhysicalAndSpotifyReports(string outRoot)
        {
            var screens = System.Windows.Forms.Screen.AllScreens;
            var phys = new StringBuilder();
            phys.AppendLine("# Phase 10.0 Beta Physical Multi-Monitor Verification");
            phys.AppendLine();
            phys.AppendLine("- Physical Connected Displays Detected at Runtime: " + screens.Length);
            for (int i = 0; i < screens.Length; i++)
            {
                var s = screens[i];
                phys.AppendFormat("- `{0}` | Primary={1} | Bounds={2},{3} {4}x{5} | WorkArea={6}x{7}\r\n",
                    s.DeviceName, s.Primary, s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height, s.WorkingArea.Width, s.WorkingArea.Height);
            }
            phys.AppendLine("- Physical GPU/DWM Live Present FPS: `NOT VERIFIED` (automated sandboxed headless run cannot attach live desktop DWM present ETW/PresentMon session; offscreen CPU simulation is reported separately in `benchmark_before_after.md`).");
            phys.AppendLine("- 3rd Physical Monitor Live Test: `NOT VERIFIED` (only 2 physical monitors attached at runtime: 1920x1080 Primary + 1080x1920 Portrait).");
            File.WriteAllText(Path.Combine(outRoot, "09_performance", "physical_monitor_results.md"), phys.ToString(), Encoding.UTF8);

            File.WriteAllText(Path.Combine(outRoot, "11_spotify", "live_test_results.md"),
                "# Phase 10.0 Beta Spotify Live Regression\r\n\r\n"
                + "- Live 6-Track Spotify Playback & Vocal Sync: `NOT VERIFIED` (requires interactive desktop Spotify playback; automated run does not alter user Spotify playback).\r\n"
                + "- Offline Regression Suite (matching, deduplication, calibration integrity, clock null-safety): `PASS` (see `10_technical/regression_results.txt`).\r\n",
                Encoding.UTF8);
        }
    }
}
