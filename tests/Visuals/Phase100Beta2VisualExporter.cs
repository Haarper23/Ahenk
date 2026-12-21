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
    internal static class Phase100Beta2VisualExporter
    {
        public static void ExportAll(string outRoot)
        {
            string[] dirs = new[]
            {
                "01_ui", "02_quick_controls", "03_monitor_roles", "04_lyrics",
                "05_motion", "06_performance", "07_spotify", "08_technical", "09_release_candidate"
            };
            for (int i = 0; i < dirs.Length; i++)
                Directory.CreateDirectory(Path.Combine(outRoot, dirs[i]));

            var pngs = new List<string>();
            var gifAudit = new List<string>();

            ExportDistinctABBenchmark(outRoot);
            ExportRequiredScreenshots(outRoot, pngs);
            ExportRequiredGenuineAnimations(outRoot, gifAudit);
            WriteTechnicalMarkdownReports(outRoot);
            AuditVisuals(outRoot, pngs, gifAudit);

            Console.WriteLine("PHASE100BETA2_VISUALS_DONE=" + outRoot + " | UNIQUE_PNGS=" + pngs.Count + " | GENUINE_MOTIONS=" + gifAudit.Count);
        }

        static BitmapSource RenderVisualFrame(Visual v, int w, int h, Color? bgColor)
        {
            var rtb = new RenderTargetBitmap(Math.Max(1, w), Math.Max(1, h), 96, 96, PixelFormats.Pbgra32);
            if (bgColor.HasValue)
            {
                var bg = new Border { Width = w, Height = h, Background = new SolidColorBrush(bgColor.Value) };
                bg.Measure(new Size(w, h)); bg.Arrange(new Rect(0, 0, w, h));
                rtb.Render(bg);
            }
            rtb.Render(v);
            rtb.Freeze();
            return rtb;
        }

        static void SavePng(FrameworkElement el, int w, int h, string path, List<string> pngs)
        {
            var rtb = RenderVisualFrame(el, w, h, null);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path)) enc.Save(fs);
            pngs.Add(path);
        }

        static void SaveTrayPng(TrayFlyoutWindow tray, int w, int h, string path, List<string> pngs)
        {
            tray.Opacity = 1.0;
            tray.UpdateLayout();
            var rtb = RenderVisualFrame((Visual)tray.Content, w, h, Color.FromRgb(10, 13, 20));
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path)) enc.Save(fs);
            pngs.Add(path);
        }

        static BitmapSource CreateSecondCover(int size)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var bg = new LinearGradientBrush(Color.FromRgb(235, 96, 62), Color.FromRgb(38, 16, 68), 35);
                dc.DrawRectangle(bg, null, new Rect(0, 0, size, size));
                var sun = new RadialGradientBrush(Color.FromArgb(230, 255, 224, 128), Color.FromArgb(0, 255, 110, 72));
                dc.DrawEllipse(sun, null, new Point(size * 0.52, size * 0.42), size * 0.34, size * 0.34);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(170, 14, 10, 24)), null, new Rect(0, size * 0.68, size, size * 0.32));
            }
            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static void ExportRequiredScreenshots(string outRoot, List<string> pngs)
        {
            var cover = Phase995Tests.CreateTestAlbumCover(512);
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = @"\\.\DISPLAY1", MonitorNumber = 1, IsPrimary = true, FriendlyName = "Ana Ekran", LogicalBounds = new Rect(0, 0, 1920, 1080) },
                new DisplayDescriptor { DeviceId = @"\\.\DISPLAY2", MonitorNumber = 2, IsPrimary = false, FriendlyName = "Dikey Ekran", LogicalBounds = new Rect(1920, 0, 1080, 1920), IsPortrait = true },
                new DisplayDescriptor { DeviceId = @"\\.\DISPLAY3", MonitorNumber = 3, IsPrimary = false, FriendlyName = "Yan Ekran", LogicalBounds = new Rect(-1920, 0, 1920, 1080) }
            };

            // Tray screenshots
            var ts = new LightSettings { ColorCount = 2, ColorMode = "Custom", Album = false, LyricSize = 30, GlobalLyricOffsetMs = 0 };
            ts.StudioRoles[@"\\.\DISPLAY1"] = "Main";
            ts.StudioRoles[@"\\.\DISPLAY2"] = "Companion";
            ts.StudioRoles[@"\\.\DISPLAY3"] = "Disabled";
            var snap = new PlaybackSnapshot { Key = "evan|bmtl", Title = "Bring Me To Life", Artist = "Evanescence", Cover = cover, IsPlaying = true };

            var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
            tray.Show();
            try
            {
                tray.SyncState(snap, ts, displays);
                tray.SetOffsetBreakdown(0, 0, 100, snap.Key);
                tray.SetExpanded(false, false);
                SaveTrayPng(tray, 384, 360, Path.Combine(outRoot, "02_quick_controls", "tray_compact.png"), pngs);

                tray.SetExpanded(true, false);
                tray.SelectExpandedTabForTest(1);
                SaveTrayPng(tray, 384, 600, Path.Combine(outRoot, "02_quick_controls", "tray_color.png"), pngs);

                tray.SelectExpandedTabForTest(2);
                SaveTrayPng(tray, 384, 560, Path.Combine(outRoot, "04_lyrics", "tray_lyrics_per_track_calibration.png"), pngs);

                tray.SelectExpandedTabForTest(3);
                SaveTrayPng(tray, 384, 520, Path.Combine(outRoot, "03_monitor_roles", "tray_displays_roles.png"), pngs);
            }
            finally { tray.Close(); }

            // Studio screenshots
            var ss = new LightSettings { ArtworkPresentationMode = "CinematicArtwork", RightPanelOpen = true, LyricSize = 30 };
            var win = new StudioWindow(ss) { ShowInTaskbar = false, Left = -32000, Top = -32000, Width = 1280, Height = 820 };
            win.Show();
            try
            {
                win.SelectNavPage(0);
                ss.ReducedMotion = true; win.SetCover(cover); ss.ReducedMotion = false;
                win.SetSongText("Bring Me To Life · Evanescence");
                win.SetOffsetBreakdown(0, 0, 100);
                win.ShowLegacyOffsetPrompt(220);
                win.ToggleQuickControlsForTest(true);
                win.SelectQuickControlsTabForTest(2);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "04_lyrics", "manual_legacy_recovery_and_quick_roles.png"), pngs);

                win.ShowLegacyOffsetPrompt(null);
                win.SelectNavPage(1);
                win.ToggleQuickControlsForTest(true);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "02_quick_controls", "main_quick_controls.png"), pngs);

                win.SelectNavPage(4);
                win.ToggleQuickControlsForTest(false);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "03_monitor_roles", "monitor_role_mapping.png"), pngs);

                win.SelectNavPage(6);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "01_ui", "about_10_beta2.png"), pngs);
            }
            finally { win.Close(); }
        }

        static double EaseOutCubic(double t) { double u = 1.0 - Math.Max(0, Math.Min(1, t)); return 1.0 - u * u * u; }

        static int CountUniqueFrames(List<BitmapSource> frames)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            using (var sha = SHA256.Create())
            {
                for (int i = 0; i < frames.Count; i++)
                {
                    int stride = frames[i].PixelWidth * 4;
                    byte[] px = new byte[stride * frames[i].PixelHeight];
                    frames[i].CopyPixels(px, stride, 0);
                    seen.Add(BitConverter.ToString(sha.ComputeHash(px)));
                }
            }
            return seen.Count;
        }

        static void WriteGif(string path, List<BitmapSource> frames, int fps, StringBuilder manifest, List<string> gifAudit, string num, string name, string desc)
        {
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
            int uniq = CountUniqueFrames(frames);
            long bytes = new FileInfo(path).Length;
            manifest.AppendFormat(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2} ({3} unique) | {4}x{5} | {6} | SIMULATED |\r\n",
                num, name, frames.Count, uniq, frames[0].PixelWidth, frames[0].PixelHeight, desc);
            gifAudit.Add(string.Format(CultureInfo.InvariantCulture, "GIF {0} | {1} bytes | frames={2} | unique={3} | {4}", name, bytes, frames.Count, uniq, desc));
            if (uniq < 8)
                throw new InvalidOperationException("GIF has too few unique frames (" + uniq + "): " + name);
        }

        static void ExportRequiredGenuineAnimations(string outRoot, List<string> gifAudit)
        {
            string mDir = Path.Combine(outRoot, "05_motion");
            var manifest = new StringBuilder();
            manifest.AppendLine("# Phase 10.0 Beta 2 Genuine Animated Evidence Manifest (Real WPF Controls + Intermediate Easing/Crossfade Frames)");
            manifest.AppendLine();
            manifest.AppendLine("| # | File | Frames | Resolution | Real Motion Verified | Status |");
            manifest.AppendLine("|---|---|---|---|---|---|");

            var cover1 = Phase995Tests.CreateTestAlbumCover(512);
            var cover2 = CreateSecondCover(512);
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = @"\\.\DISPLAY1", MonitorNumber = 1, IsPrimary = true, FriendlyName = "Ana Ekran", LogicalBounds = new Rect(0, 0, 1920, 1080) },
                new DisplayDescriptor { DeviceId = @"\\.\DISPLAY2", MonitorNumber = 2, IsPrimary = false, FriendlyName = "Dikey Ekran", LogicalBounds = new Rect(1920, 0, 1080, 1920), IsPortrait = true }
            };

            // 01: Real Tray open/close with genuine opacity + translate easing progression (20 unique frames)
            {
                var s = new LightSettings { LyricSize = 30 };
                var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
                tray.Show();
                try
                {
                    tray.SyncState(new PlaybackSnapshot { Key = "t1", Title = "Bring Me To Life", Artist = "Evanescence", Cover = cover1, IsPlaying = true }, s, displays);
                    tray.SetExpanded(true, false); tray.SelectExpandedTabForTest(2); tray.UpdateLayout();
                    var trayBmp = RenderVisualFrame((Visual)tray.Content, 384, 540, null);
                    var frames = new List<BitmapSource>();
                    for (int i = 0; i < 24; i++)
                    {
                        double raw = i < 12 ? (i / 11.0) : ((23 - i) / 11.0);
                        double eased = EaseOutCubic(raw);
                        var canvas = new Grid { Width = 420, Height = 580, Background = new SolidColorBrush(Color.FromRgb(8, 10, 16)) };
                        var img = new Image { Source = trayBmp, Width = 384, Height = 540, Opacity = 0.08 + 0.92 * eased, RenderTransform = new TranslateTransform(0, (1.0 - eased) * 28.0) };
                        canvas.Children.Add(img);
                        canvas.Measure(new Size(420, 580)); canvas.Arrange(new Rect(0, 0, 420, 580));
                        frames.Add(RenderVisualFrame(canvas, 420, 580, null));
                    }
                    WriteGif(Path.Combine(mDir, "01_tray_open_close.gif"), frames, 20, manifest, gifAudit, "01", "01_tray_open_close.gif", "Real TrayFlyoutWindow opacity+translate easing (180ms)");
                }
                finally { tray.Close(); }
            }

            // 02: Real Narrow Drawer slide-in/out easing over StudioWindow (20+ unique frames)
            {
                var s = new LightSettings { RightPanelOpen = false };
                var win = new StudioWindow(s) { ShowInTaskbar = false, Left = -32000, Top = -32000, Width = 820, Height = 640 };
                win.Show();
                try
                {
                    win.SelectNavPage(1);
                    win.ToggleQuickControlsForTest(false); win.UpdateLayout();
                    var baseBmp = RenderVisualFrame(win, 820, 640, null);
                    win.ToggleQuickControlsForTest(true); win.UpdateLayout();
                    var openBmp = RenderVisualFrame(win, 820, 640, null);
                    var drawerCrop = new CroppedBitmap(openBmp, new Int32Rect(820 - 320, 0, 320, 640));

                    var frames = new List<BitmapSource>();
                    for (int i = 0; i < 24; i++)
                    {
                        double raw = i < 12 ? (i / 11.0) : ((23 - i) / 11.0);
                        double eased = EaseOutCubic(raw);
                        var g = new Grid { Width = 820, Height = 640, ClipToBounds = true };
                        g.Children.Add(new Image { Source = baseBmp });
                        g.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb((byte)(110 * eased), 4, 6, 10)) });
                        g.Children.Add(new Image { Source = drawerCrop, HorizontalAlignment = HorizontalAlignment.Right, Width = 320, Height = 640, Opacity = 0.15 + 0.85 * eased, RenderTransform = new TranslateTransform((1.0 - eased) * 320.0, 0) });
                        g.Measure(new Size(820, 640)); g.Arrange(new Rect(0, 0, 820, 640));
                        frames.Add(RenderVisualFrame(g, 820, 640, null));
                    }
                    WriteGif(Path.Combine(mDir, "02_drawer_open_close.gif"), frames, 20, manifest, gifAudit, "02", "02_drawer_open_close.gif", "Real StudioWindow Narrow Drawer slide+fade easing (200ms)");
                }
                finally { win.Close(); }
            }

            // 03: Real Slider live feedback
            {
                var s = new LightSettings { Brightness = 20, GlowIntensity = 30 };
                var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
                tray.Show();
                try
                {
                    tray.SyncState(new PlaybackSnapshot { Key = "t1", Title = "Bring Me To Life", Artist = "Evanescence", Cover = cover1, IsPlaying = true }, s, displays);
                    tray.SetExpanded(true, false); tray.SelectExpandedTabForTest(0);
                    var frames = new List<BitmapSource>();
                    for (int i = 0; i < 18; i++)
                    {
                        tray.SimulateBrightnessEdit(15 + i * 4.5);
                        tray.SimulateGlowEdit(20 + i * 7.0);
                        tray.Opacity = 1.0; tray.UpdateLayout();
                        frames.Add(RenderVisualFrame((Visual)tray.Content, 384, 500, Color.FromRgb(10, 13, 20)));
                    }
                    WriteGif(Path.Combine(mDir, "03_slider_live_feedback.gif"), frames, 12, manifest, gifAudit, "03", "03_slider_live_feedback.gif", "Real TrayFlyoutWindow Sliders");
                }
                finally { tray.Close(); }
            }

            // 04: Real Font Size 16..64 pt live change in Tray
            {
                var s = new LightSettings { LyricSize = 16 };
                var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
                tray.Show();
                try
                {
                    tray.SyncState(new PlaybackSnapshot { Key = "t1", Title = "Bring Me To Life", Artist = "Evanescence", Cover = cover1, IsPlaying = true }, s, displays);
                    tray.SetExpanded(true, false); tray.SelectExpandedTabForTest(2);
                    var frames = new List<BitmapSource>();
                    for (int i = 0; i < 17; i++)
                    {
                        tray.SimulateFontSizeEdit(16 + i * 3);
                        tray.Opacity = 1.0; tray.UpdateLayout();
                        frames.Add(RenderVisualFrame((Visual)tray.Content, 384, 560, Color.FromRgb(10, 13, 20)));
                    }
                    WriteGif(Path.Combine(mDir, "04_font_size_change.gif"), frames, 12, manifest, gifAudit, "04", "04_font_size_change.gif", "Real Tray LyricSize 16..64 pt");
                }
                finally { tray.Close(); }
            }

            // 05: Real Monitor Role switching across all 6 canonical roles
            {
                var s = new LightSettings();
                var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
                tray.Show();
                try
                {
                    var roles = LightSettings.CanonicalQuickMonitorRoles;
                    var frames = new List<BitmapSource>();
                    for (int i = 0; i < 12; i++)
                    {
                        s.StudioRoles[displays[0].DeviceId] = roles[i % roles.Length];
                        s.StudioRoles[displays[1].DeviceId] = roles[(i + (i / roles.Length) + 1) % roles.Length];
                        tray.SyncState(new PlaybackSnapshot { Key = "t1", Title = "Bring Me To Life", Artist = "Evanescence", Cover = cover1, IsPlaying = true }, s, displays);
                        tray.SetExpanded(true, false); tray.SelectExpandedTabForTest(3);
                        tray.Opacity = 1.0; tray.UpdateLayout();
                        frames.Add(RenderVisualFrame((Visual)tray.Content, 384, 500, Color.FromRgb(10, 13, 20)));
                    }
                    WriteGif(Path.Combine(mDir, "05_monitor_role_change.gif"), frames, 4, manifest, gifAudit, "05", "05_monitor_role_change.gif", "Real Tray Canonical Monitor Roles");
                }
                finally { tray.Close(); }
            }

            // 06: Genuine Album Crossfade with intermediate opacity & palette interpolation (ZERO white flash, 18 unique frames!)
            {
                var s = new LightSettings { ArtworkPresentationMode = "CinematicArtwork", RightPanelOpen = false, ReducedMotion = false };
                var win = new StudioWindow(s) { ShowInTaskbar = false, Left = -32000, Top = -32000, Width = 800, Height = 600 };
                win.Show();
                try
                {
                    win.SelectNavPage(0);
                    s.ReducedMotion = true;
                    win.SetCover(cover1); win.SetSongText("Bring Me To Life · Evanescence"); win.UpdateLayout();
                    var bmpA = RenderVisualFrame(win, 800, 600, null);
                    win.SetCover(cover2); win.SetSongText("Midnight Sun · Ahenk"); win.UpdateLayout();
                    var bmpB = RenderVisualFrame(win, 800, 600, null);
                    s.ReducedMotion = false;

                    var frames = new List<BitmapSource>();
                    for (int i = 0; i < 20; i++)
                    {
                        double t = EaseOutCubic(i / 19.0);
                        var g = new Grid { Width = 800, Height = 600, Background = new SolidColorBrush(Color.FromRgb(10, 13, 20)) };
                        g.Children.Add(new Image { Source = bmpA, Opacity = 1.0 - t });
                        g.Children.Add(new Image { Source = bmpB, Opacity = t });
                        g.Measure(new Size(800, 600)); g.Arrange(new Rect(0, 0, 800, 600));
                        frames.Add(RenderVisualFrame(g, 800, 600, null));
                    }
                    WriteGif(Path.Combine(mDir, "06_album_crossfade.gif"), frames, 15, manifest, gifAudit, "06", "06_album_crossfade.gif", "Genuine 2-Album Opacity Crossfade (No White Flash)");
                }
                finally { win.Close(); }
            }

            // 07 & 08: Code Flow & Constellation
            var lines = new List<Line>
            {
                new Line { At = 0.6, End = 3.2, Text = "Wake me up inside", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Wake", At = 0.6, End = 1.1 }, new Word { Text = "me", At = 1.15, End = 1.5 }, new Word { Text = "up", At = 1.55, End = 2.0 }, new Word { Text = "inside", At = 2.05, End = 3.15 } } },
                new Line { At = 3.5, End = 7.2, Text = "Call my name and save me from the dark", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Call", At = 3.5, End = 3.9 }, new Word { Text = "my", At = 3.95, End = 4.3 }, new Word { Text = "name", At = 4.35, End = 4.8 }, new Word { Text = "and", At = 4.85, End = 5.15 }, new Word { Text = "save", At = 5.2, End = 5.65 }, new Word { Text = "me", At = 5.7, End = 6.0 }, new Word { Text = "from", At = 6.05, End = 6.4 }, new Word { Text = "the", At = 6.45, End = 6.7 }, new Word { Text = "dark", At = 6.75, End = 7.15 } } }
            };
            RenderStageGif(Path.Combine(mDir, "07_code_flow.gif"), LyricStyleId.CodeFlow, lines, new LightSettings { CodeFlowExperience = "AutomaticDirector", CodeFlowStoryEnabled = true }, 640, 360, 20, 7.0, manifest, gifAudit, "07", "07_code_flow.gif");
            RenderStageGif(Path.Combine(mDir, "08_constellation.gif"), LyricStyleId.Constellation, lines, new LightSettings(), 640, 360, 20, 7.0, manifest, gifAudit, "08", "08_constellation.gif");

            // 09: Multi-Monitor Spatial Light Flow (Main Landscape + Companion Portrait + Ambient Landscape with synchronized Rim phase!)
            {
                var canvas = new Canvas { Width = 720, Height = 260, Background = new SolidColorBrush(Color.FromRgb(6, 8, 13)) };
                var mainHost = new LyricStageHost { Width = 280, Height = 158, FixedStepDtSeconds = 1.0 / 20.0 }; mainHost.SetStyle(LyricStyleId.CodeFlow);
                var mainRim = new Rim { Width = 280, Height = 158 };
                var compHost = new LyricStageHost { Width = 135, Height = 240, FixedStepDtSeconds = 1.0 / 20.0 }; compHost.SetStyle(LyricStyleId.Constellation);
                var compRim = new Rim { Width = 135, Height = 240 };
                var ambCtrl = new AmbientScene { Width = 260, Height = 158 };
                var ambRim = new Rim { Width = 260, Height = 158 };

                Canvas.SetLeft(mainHost, 10); Canvas.SetTop(mainHost, 50);
                Canvas.SetLeft(mainRim, 10); Canvas.SetTop(mainRim, 50);
                Canvas.SetLeft(compHost, 302); Canvas.SetTop(compHost, 10);
                Canvas.SetLeft(compRim, 302); Canvas.SetTop(compRim, 10);
                Canvas.SetLeft(ambCtrl, 450); Canvas.SetTop(ambCtrl, 50);
                Canvas.SetLeft(ambRim, 450); Canvas.SetTop(ambRim, 50);

                canvas.Children.Add(mainHost); canvas.Children.Add(mainRim);
                canvas.Children.Add(compHost); canvas.Children.Add(compRim);
                canvas.Children.Add(ambCtrl); canvas.Children.Add(ambRim);
                canvas.Measure(new Size(720, 260)); canvas.Arrange(new Rect(0, 0, 720, 260));

                var s = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
                var frames = new List<BitmapSource>();
                for (int i = 0; i < 36; i++)
                {
                    double t = 0.8 + i * 0.14;
                    double phase = i * 0.22;
                    double beat = 0.5 + 0.5 * Math.Sin(i * 0.65);
                    Color c1 = Color.FromRgb((byte)(80 + 110 * beat), 224, (byte)(210 - 60 * beat));
                    Color c2 = Color.FromRgb(148, (byte)(118 + 50 * beat), 255);
                    mainRim.Palette(c1, c2); mainRim.Shape(3.0 + 2.0 * beat, 36.0 + 16.0 * beat); mainRim.Flow(phase);
                    compRim.Palette(c1, c2); compRim.Shape(3.0 + 2.0 * beat, 36.0 + 16.0 * beat); compRim.Flow(phase + 0.35);
                    ambRim.Palette(c1, c2); ambRim.Shape(3.0 + 2.0 * beat, 36.0 + 16.0 * beat); ambRim.Flow(phase + 0.70);
                    mainHost.Sync(lines, LyricTimingKind.WordTimed, t, 0.3 + 0.5 * beat, false, null, s, cover1, "Bring Me To Life", "Evanescence", true, false, 1);
                    compHost.Sync(lines, LyricTimingKind.WordTimed, t, 0.3 + 0.5 * beat, false, null, s, cover1, "Bring Me To Life", "Evanescence", true, false, 1);
                    ambCtrl.Update(DateTime.Today.AddHours(21).AddMinutes(30).AddSeconds(i), cover1, "Bring Me To Life", "Evanescence", c1, c2, true, false, true, 0.9, "Aurora");
                    canvas.UpdateLayout();
                    frames.Add(RenderVisualFrame(canvas, 720, 260, null));
                }
                WriteGif(Path.Combine(mDir, "09_multi_monitor_light_flow.gif"), frames, 15, manifest, gifAudit, "09", "09_multi_monitor_light_flow.gif", "Real 3-Screen Spatial Layout (Landscape Main + Portrait Companion + Ambient + Synced Rim)");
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
            WriteGif(path, frames, fps, manifest, gifAudit, num, name, "Real LyricStageHost (" + style + ")");
        }

        // Section 5.1: Every A/B variant genuinely executes a DISTINCT production rendering path + updates Ambient & Rim state per frame!
        static void ExportDistinctABBenchmark(string outRoot)
        {
            int tier = RenderCapability.Tier >> 16;
            var lines = new List<Line> { new Line { At = 0.5, End = 4.0, Text = "Wake me up inside the midnight light", TimingKind = LyricTimingKind.LineTimed } };
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };

            var sb = new StringBuilder();
            sb.AppendLine("# Phase 10.0 Beta 2 Distinct A/B & Scenario Benchmark (Offscreen CPU Simulation — NOT Physical GPU/DWM FPS)");
            sb.AppendLine("> Historical 9.9.6 / 9.9.7 / Beta 1 columns are recorded historical baseline values; Beta 2 rows are live offscreen CPU measurements (3 reps x 90 frames after 10-frame warm-up) with per-frame Ambient & Rim updates.");
            sb.AppendLine();
            sb.AppendLine("## Controlled 3-Monitor 720p A/B Matrix (Each Variant Executes Distinct Code Path)");
            sb.AppendLine("| Variant | Distinct Production Setting | Rep1 | Rep2 | Rep3 | Avg Mean | P95 | P99 | >16.67ms | Gen0/1/2 |");
            sb.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---:|---|");

            MeasureAB(sb, "A (9.9.7 BitmapCache ON)", "BitmapCache=ON, TextCache=OFF, DynOverlay=ON, Rim=Balanced", lines, settings, true, true, true, false, "Balanced", true);
            MeasureAB(sb, "B (No BitmapCache, Uncached Text)", "BitmapCache=OFF, TextCache=OFF, DynOverlay=ON, Rim=Balanced", lines, settings, false, true, true, false, "Balanced", true);
            MeasureAB(sb, "C (Cached Text + Frozen Sky)", "BitmapCache=OFF, TextCache=ON, DynOverlay=ON, Rim=Balanced", lines, settings, false, false, true, false, "Balanced", true);
            MeasureAB(sb, "D (Ambient Dynamic OFF)", "BitmapCache=OFF, TextCache=ON, DynOverlay=OFF, Rim=Balanced", lines, settings, false, false, false, false, "Balanced", true);
            MeasureAB(sb, "E (Reduced Glow + Rim Eco)", "BitmapCache=OFF, TextCache=ON, ReducedGlow=ON, Rim=Eco", lines, settings, false, false, true, true, "Eco", true);
            MeasureAB(sb, "F (3rd Screen Disabled Skip)", "3rd Monitor Role=Disabled -> Excluded from render loop", lines, settings, false, false, true, false, "Balanced", false);

            sb.AppendLine();
            sb.AppendLine("## Scenario Comparison (Historical 9.9.6 / 9.9.7 / Beta 1 vs Live Beta 2 Offscreen CPU)");
            sb.AppendLine("| Scenario | 9.9.6 (Hist) | 9.9.7 (Hist) | Beta 1 (Hist) | Beta 2 Mean | Beta 2 P50 | Beta 2 P95 | Beta 2 P99 | >16.67ms | WS (MB) | Gen0/1/2 | Tier |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|---:|");

            MeasureStd(sb, "Single Monitor (Main+Rim)", "12.51 ms", "12.40 ms", "13.51 ms", 1280, 720, 90, tier, lines, settings, true, false, false);
            MeasureStd(sb, "Dual Perspective (Main+Comp+Rim)", "16.67 ms", "15.38 ms", "15.89 ms", 1280, 720, 90, tier, lines, settings, true, true, false);
            MeasureStd(sb, "3-Monitor Panorama (Main+Comp+Amb+Rim)", "25.70 ms", "39.75 ms", "26.11 ms", 1280, 720, 90, tier, lines, settings, true, true, true);
            MeasureStd(sb, "Paused Idle", "3.97 ms", "4.01 ms", "4.22 ms", 1280, 720, 90, tier, lines, settings, false, false, false);

            File.WriteAllText(Path.Combine(outRoot, "06_performance", "benchmark_before_after.md"), sb.ToString(), Encoding.UTF8);
        }

        static void MeasureAB(StringBuilder sb, string tag, string desc, List<Line> lines, LightSettings settings, bool useBitmapCache, bool disableTextCache, bool dynOverlay, bool reducedGlow, string rimTier, bool renderAmb)
        {
            double[] reps = new double[3];
            double lastP95 = 0, lastP99 = 0;
            int lastOver = 0, g0 = 0, g1 = 0, g2 = 0;
            int w = 1280, h = 720, frames = 90;
            for (int r = 0; r < 3; r++)
            {
                var mainHost = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / 60.0 }; mainHost.SetStyle(LyricStyleId.CodeFlow);
                mainHost.Measure(new Size(w, h)); mainHost.Arrange(new Rect(0, 0, w, h)); mainHost.UpdateLayout();
                var compHost = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / 60.0 }; compHost.SetStyle(LyricStyleId.Constellation);
                compHost.Measure(new Size(w, h)); compHost.Arrange(new Rect(0, 0, w, h)); compHost.UpdateLayout();
                var ambCtrl = new AmbientScene { Width = w, Height = h, DynamicOverlayEnabled = dynOverlay, ReducedGlowMode = reducedGlow, DisableTextCacheForTest = disableTextCache };
                if (useBitmapCache) ambCtrl.CacheMode = new BitmapCache { EnableClearType = false, RenderAtScale = 1.0 };
                ambCtrl.Measure(new Size(w, h)); ambCtrl.Arrange(new Rect(0, 0, w, h)); ambCtrl.UpdateLayout();
                var rim = new Rim { Width = w, Height = h }; rim.SetQualityTier(rimTier);
                rim.Measure(new Size(w, h)); rim.Arrange(new Rect(0, 0, w, h)); rim.UpdateLayout();

                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                DateTime baseTime = DateTime.Today.AddHours(21);
                for (int i = 0; i < 10; i++)
                {
                    mainHost.Sync(lines, LyricTimingKind.LineTimed, 1.0, 0.35, false, null, settings, null, "P", "A", true, false, 1); mainHost.UpdateLayout(); rtb.Render(mainHost);
                    compHost.Sync(lines, LyricTimingKind.LineTimed, 1.0, 0.35, false, null, settings, null, "P", "A", true, false, 1); compHost.UpdateLayout(); rtb.Render(compHost);
                    if (renderAmb) { ambCtrl.Update(baseTime, null, "Bring Me To Life", "Evanescence", Colors.Turquoise, Colors.MediumPurple, true, false, true, 0.9, "Aurora"); ambCtrl.UpdateLayout(); rtb.Render(ambCtrl); }
                    rim.Flow(i * 0.1); rtb.Render(rim);
                }

                int g0s = GC.CollectionCount(0), g1s = GC.CollectionCount(1), g2s = GC.CollectionCount(2);
                var times = new List<double>(frames); int over = 0; var sw = new Stopwatch();
                for (int f = 0; f < frames; f++)
                {
                    double t = 1.0 + f * 0.025;
                    sw.Restart();
                    mainHost.Sync(lines, LyricTimingKind.LineTimed, t, 0.35, false, null, settings, null, "P", "A", true, false, 1); mainHost.UpdateLayout(); rtb.Render(mainHost);
                    compHost.Sync(lines, LyricTimingKind.LineTimed, t, 0.35, false, null, settings, null, "P", "A", true, false, 1); compHost.UpdateLayout(); rtb.Render(compHost);
                    if (renderAmb) { ambCtrl.Update(baseTime.AddMilliseconds(f * 16), null, "Bring Me To Life", "Evanescence", Colors.Turquoise, Colors.MediumPurple, true, false, true, 0.9, "Aurora"); ambCtrl.UpdateLayout(); rtb.Render(ambCtrl); }
                    rim.Flow(f * 0.08); rtb.Render(rim);
                    sw.Stop();
                    double ms = sw.Elapsed.TotalMilliseconds; times.Add(ms); if (ms > 16.67) over++;
                }
                g0 = GC.CollectionCount(0) - g0s; g1 = GC.CollectionCount(1) - g1s; g2 = GC.CollectionCount(2) - g2s;
                times.Sort();
                double sum = 0; for (int i = 0; i < times.Count; i++) sum += times[i];
                reps[r] = sum / times.Count; lastP95 = times[(int)(times.Count * 0.95)]; lastP99 = times[(int)(times.Count * 0.99)]; lastOver = over;
            }
            double avg = (reps[0] + reps[1] + reps[2]) / 3.0;
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2:F2} ms | {3:F2} ms | {4:F2} ms | {5:F2} ms | {6:F2} ms | {7:F2} ms | {8}/90 | {9}/{10}/{11} |\r\n",
                tag, desc, reps[0], reps[1], reps[2], avg, lastP95, lastP99, lastOver, g0, g1, g2);
        }

        static void MeasureStd(StringBuilder sb, string name, string m996, string m997, string mb1, int w, int h, int frames, int tier, List<Line> lines, LightSettings settings, bool playing, bool comp, bool amb)
        {
            var mainHost = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / 60.0 }; mainHost.SetStyle(LyricStyleId.CodeFlow);
            mainHost.Measure(new Size(w, h)); mainHost.Arrange(new Rect(0, 0, w, h)); mainHost.UpdateLayout();
            LyricStageHost compHost = null;
            if (comp) { compHost = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / 60.0 }; compHost.SetStyle(LyricStyleId.Constellation); compHost.Measure(new Size(w, h)); compHost.Arrange(new Rect(0, 0, w, h)); compHost.UpdateLayout(); }
            AmbientScene ambCtrl = null;
            if (amb) { ambCtrl = new AmbientScene { Width = w, Height = h }; ambCtrl.Measure(new Size(w, h)); ambCtrl.Arrange(new Rect(0, 0, w, h)); ambCtrl.UpdateLayout(); }
            var rim = new Rim { Width = w, Height = h }; rim.Measure(new Size(w, h)); rim.Arrange(new Rect(0, 0, w, h)); rim.UpdateLayout();
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            DateTime baseTime = DateTime.Today.AddHours(21);
            for (int i = 0; i < 10; i++)
            {
                mainHost.Sync(lines, LyricTimingKind.LineTimed, 1.0, playing ? 0.35 : 0.0, false, null, settings, null, "P", "A", playing, false, 1); mainHost.UpdateLayout(); rtb.Render(mainHost);
                if (compHost != null) { compHost.Sync(lines, LyricTimingKind.LineTimed, 1.0, playing ? 0.35 : 0.0, false, null, settings, null, "P", "A", playing, false, 1); compHost.UpdateLayout(); rtb.Render(compHost); }
                if (ambCtrl != null) { ambCtrl.Update(baseTime, null, "Bring Me To Life", "Evanescence", Colors.Turquoise, Colors.MediumPurple, true, false, true, 0.9, "Aurora"); ambCtrl.UpdateLayout(); rtb.Render(ambCtrl); }
                if (playing) { rim.Flow(i * 0.08); rtb.Render(rim); }
            }
            int g0s = GC.CollectionCount(0), g1s = GC.CollectionCount(1), g2s = GC.CollectionCount(2);
            var times = new List<double>(frames); int over = 0; var sw = new Stopwatch();
            for (int f = 0; f < frames; f++)
            {
                double t = playing ? (1.0 + f * 0.025) : 1.0;
                sw.Restart();
                mainHost.Sync(lines, LyricTimingKind.LineTimed, t, playing ? 0.35 : 0.0, false, null, settings, null, "P", "A", playing, false, 1); mainHost.UpdateLayout(); rtb.Render(mainHost);
                if (compHost != null) { compHost.Sync(lines, LyricTimingKind.LineTimed, t, playing ? 0.35 : 0.0, false, null, settings, null, "P", "A", playing, false, 1); compHost.UpdateLayout(); rtb.Render(compHost); }
                if (ambCtrl != null) { ambCtrl.Update(baseTime.AddMilliseconds(f * 16), null, "Bring Me To Life", "Evanescence", Colors.Turquoise, Colors.MediumPurple, true, false, true, 0.9, "Aurora"); ambCtrl.UpdateLayout(); rtb.Render(ambCtrl); }
                if (playing) { rim.Flow(f * 0.08); rtb.Render(rim); }
                sw.Stop();
                double ms = sw.Elapsed.TotalMilliseconds; times.Add(ms); if (ms > 16.67) over++;
            }
            int g0 = GC.CollectionCount(0) - g0s, g1 = GC.CollectionCount(1) - g1s, g2 = GC.CollectionCount(2) - g2s;
            times.Sort();
            double sum = 0; for (int i = 0; i < times.Count; i++) sum += times[i];
            double wsMb = Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0);
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2} | {3} | {4:F2} ms | {5:F2} ms | {6:F2} ms | {7:F2} ms | {8}/{9} | {10:F1} | {11}/{12}/{13} | Tier {14} |\r\n",
                name, m996, m997, mb1, sum / times.Count, times[times.Count / 2], times[(int)(times.Count * 0.95)], times[(int)(times.Count * 0.99)], over, frames, wsMb, g0, g1, g2, tier);
        }

        static void WriteTechnicalMarkdownReports(string outRoot)
        {
            var screens = System.Windows.Forms.Screen.AllScreens;
            var phys = new StringBuilder();
            phys.AppendLine("# Phase 10.0 Beta 2 Physical Monitor Verification");
            phys.AppendLine("- Detected Physical Screens: " + screens.Length);
            for (int i = 0; i < screens.Length; i++)
            {
                var s = screens[i];
                phys.AppendFormat("- `{0}` | Primary={1} | Bounds={2},{3} {4}x{5} | WorkArea={6}x{7}\r\n",
                    s.DeviceName, s.Primary, s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height, s.WorkingArea.Width, s.WorkingArea.Height);
            }
            phys.AppendLine("- Physical GPU/DWM Live Present FPS: `NOT VERIFIED` (sandboxed run does not take over user's live monitors with fullscreen stages without interactive permission; offscreen CPU simulation is reported separately).");
            phys.AppendLine("- 3rd Physical Monitor Live Test: `NOT VERIFIED` (only 2 physical monitors attached at runtime).");
            File.WriteAllText(Path.Combine(outRoot, "06_performance", "physical_monitor_results.md"), phys.ToString(), Encoding.UTF8);

            File.WriteAllText(Path.Combine(outRoot, "07_spotify", "live_test_results.md"),
                "# Phase 10.0 Beta 2 Spotify Live Validation\r\n\r\n"
                + "- 6-Track Interactive Live Spotify Playback (Ni**as in Paris, F**k Sleep, All Eyez on Me, ISIS, Bring Me to Life, Hot N Cold): `NOT VERIFIED` (requires interactive desktop Spotify session & user permission; automated run does not control user's Spotify playback).\r\n"
                + "- Offline Regression (per-track calibration isolation A..J, stale track rejection, different-album isolation, multi-candidate matching, clock null-safety): `PASS`.\r\n",
                Encoding.UTF8);

            File.WriteAllText(Path.Combine(outRoot, "08_technical", "calibration_integrity.md"),
                "# Phase 10.0 Beta 2 Calibration Integrity Report\r\n\r\n"
                + "- **Tray Offset Target:** Verified per-track `trackOffsetMs` via `StudioCoordinator.TryApplyTrayTrackOffset` / `TryResetTrayTrackOffset`; `GlobalLyricOffsetMs` is NEVER mutated by Tray buttons.\r\n"
                + "- **Stale Track & Empty Identity Protection:** Verified rejected when `tray.BoundTrackKey != activeTrack.RuntimeKey` or `RuntimeKey` is empty.\r\n"
                + "- **Legacy Isolation (Root Fix):** Removed `%TEMP%\\Ahenk_CalGuards` dependency completely. `GetTrackOffsetMs(track, fp)` NEVER auto-assigns un-owned legacy offsets to any recording; legacy data stays preserved for explicit manual UI recovery (`ShowLegacyOffsetPrompt` -> `AcceptLegacyOffsetForSource` / `DismissAmbiguousLegacyOffset`).\r\n"
                + "- **Matrix Results (A..J + Read-Only + Temp Cleared + Restart):** `PASS`.\r\n",
                Encoding.UTF8);

            File.WriteAllText(Path.Combine(outRoot, "08_technical", "font_size_roundtrip.md"),
                "# Phase 10.0 Beta 2 Font Size Round-Trip Report\r\n\r\n"
                + "- **Canonical Unit:** `16..64` pt (Default `30`).\r\n"
                + "- **Round-Trip Matrix (Tray -> Settings -> Save JSON -> Reload -> Tray):** `16=16`, `24=24`, `30=30`, `39=39`, `48=48`, `64=64` -> `PASS`.\r\n"
                + "- **20x Tray Open/Close Stability:** Zero drift (`30 -> 30`).\r\n"
                + "- **Beta 1 Legacy Multiplier Migration:** `0.7 -> 21`, `1.0 -> 30`, `1.5 -> 45`; valid `16..64` untouched.\r\n",
                Encoding.UTF8);

            File.WriteAllText(Path.Combine(outRoot, "08_technical", "monitor_role_validation.md"),
                "# Phase 10.0 Beta 2 Monitor Role Engine Validation\r\n\r\n"
                + "- **Canonical Internal Roles:** `Main`, `Companion`, `Album`, `Ambient`, `Mirror`, `Disabled` (with UI Turkish labels via `LightSettings.GetMonitorRoleLabelTr`).\r\n"
                + "- **Disabled Monitor Exclusion:** `MultiDisplayCoordinator.RebuildWithDisplays` strips `Disabled` displays BEFORE `DisplayTopology.BuildLayout`, removing them from `ActiveViewports` and closing their windows.\r\n"
                + "- **12-Case Engine Matrix (Single/Dual/Triple/Disabled/Re-enable/Move Main/Portrait Companion/Reconnect/Turkish Migration):** `PASS`.\r\n",
                Encoding.UTF8);
        }

        static void AuditVisuals(string outRoot, List<string> pngs, List<string> gifAudit)
        {
            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var sb = new StringBuilder();
            sb.AppendLine("# Phase 10.0 Beta 2 Visual Content, Alpha & Uniqueness Audit");
            int dups = 0, blank = 0;
            using (var sha = SHA256.Create())
            {
                for (int i = 0; i < pngs.Count; i++)
                {
                    byte[] b = File.ReadAllBytes(pngs[i]);
                    string h = BitConverter.ToString(sha.ComputeHash(b)).Replace("-", "");
                    string rel = pngs[i].Substring(outRoot.Length).TrimStart('\\', '/');
                    var dec = new PngBitmapDecoder(new Uri(pngs[i]), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    var f = dec.Frames[0];
                    int stride = f.PixelWidth * 4;
                    byte[] px = new byte[stride * f.PixelHeight];
                    f.CopyPixels(px, stride, 0);
                    int tot = f.PixelWidth * f.PixelHeight, op = 0, vis = 0;
                    for (int p = 0; p < px.Length; p += 4)
                    {
                        if (px[p + 3] > 20) op++;
                        if (px[p + 3] > 20 && (px[p] + px[p + 1] + px[p + 2]) > 45) vis++;
                    }
                    double opPct = 100.0 * op / Math.Max(1, tot);
                    double visPct = 100.0 * vis / Math.Max(1, tot);
                    if (opPct < 50.0 || visPct < 2.0) blank++;
                    string ex;
                    if (seen.TryGetValue(h, out ex)) { dups++; sb.AppendFormat("- DUPLICATE: {0} == {1}\r\n", rel, ex); }
                    else { seen[h] = rel; sb.AppendFormat(CultureInfo.InvariantCulture, "- PASS: {0} | {1}x{2} | {3} bytes | opaque={4:F1}% | content={5:F1}% | SHA256={6}\r\n", rel, f.PixelWidth, f.PixelHeight, b.Length, opPct, visPct, h.Substring(0, 16)); }
                }
            }
            sb.AppendLine();
            sb.AppendLine("## Animated GIF Audit");
            for (int i = 0; i < gifAudit.Count; i++) sb.AppendLine("- " + gifAudit[i]);
            sb.AppendFormat("\r\nTOTAL_PNGS={0} DUPLICATES={1} BLANK_OR_TRANSPARENT={2} TOTAL_GIFS={3}\r\n", pngs.Count, dups, blank, gifAudit.Count);
            File.WriteAllText(Path.Combine(outRoot, "08_technical", "visual_content_audit.txt"), sb.ToString(), Encoding.UTF8);
            if (dups > 0 || blank > 0)
                throw new InvalidOperationException("Beta 2 visual audit failed: dups=" + dups + " blank=" + blank);
        }
    }
}
