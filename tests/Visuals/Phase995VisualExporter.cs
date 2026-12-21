using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase995VisualExporter
    {
        public static void ExportAll(string outRoot)
        {
            string[] dirs = new[]
            {
                "01_before_after", "02_now_playing", "03_quick_controls", "04_color_studio",
                "05_effect_gallery", "06_lyrics", "07_responsive", "08_motion", "09_performance", "10_technical"
            };
            for (int i = 0; i < dirs.Length; i++)
                Directory.CreateDirectory(Path.Combine(outRoot, dirs[i]));

            ExportStudioAndArtworkModes(outRoot);
            ExportTrayCompactAndExpanded(outRoot);
            ExportClean12SecondGifs(outRoot);
            ExportMeasuredPerformanceMatrix(outRoot);

            Console.WriteLine("PHASE995_VISUALS_DONE=" + outRoot);
        }

        static void SavePng(FrameworkElement el, int w, int h, string path)
        {
            var rtb = new RenderTargetBitmap(Math.Max(1, w), Math.Max(1, h), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path))
                enc.Save(fs);
        }

        static void ExportStudioAndArtworkModes(string outRoot)
        {
            var testCover = Phase995Tests.CreateTestAlbumCover(512);
            var settings = new LightSettings
            {
                ArtworkPresentationMode = "ClassicVinyl",
                ShowVinylPlatter = true,
                RightPanelOpen = true,
                CodeFlowExperience = "AutomaticDirector",
                CodeFlowStoryEnabled = true
            };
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
                // 1. Spotify waiting screen (no cover)
                win.SelectNavPage(0);
                win.SetCover(null);
                win.SetSongText("Spotify Bekleniyor");
                win.SetPlaybackStatus("Spotify masaüstü uygulamasını açın");
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "02_now_playing", "spotify_waiting.png"));

                // 2. Real test album cover in all 3 genuinely distinct modes!
                settings.ReducedMotion = true; // Snap cover fade immediately for static mode comparison PNGs
                win.SetCover(testCover);
                settings.ReducedMotion = false;
                win.SetSongText("Bring Me To Life · Evanescence");
                win.SetPlaybackStatus("Spotify bağlı · 01:12 / 03:56");

                settings.ArtworkPresentationMode = "ClassicVinyl";
                win.Width = 1281; win.Width = 1280; win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "02_now_playing", "classic_vinyl.png"));
                SavePng(win, 1280, 820, Path.Combine(outRoot, "01_before_after", "now_playing_after.png"));

                settings.ArtworkPresentationMode = "CleanArtwork";
                win.Width = 1281; win.Width = 1280; win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "02_now_playing", "clean_artwork.png"));

                settings.ArtworkPresentationMode = "CinematicArtwork";
                win.Width = 1281; win.Width = 1280; win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "02_now_playing", "cinematic_artwork.png"));

                // 3. Distinct Quick Controls (Now Playing + Right Rail open), Light Studio / Color Studio, Lyrics Studio, Displays
                settings.ArtworkPresentationMode = "ClassicVinyl";
                win.SelectNavPage(0);
                win.ToggleQuickControlsForTest(true);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "03_quick_controls", "main_quick_controls.png"));

                win.SelectNavPage(1);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "05_effect_gallery", "effect_gallery.png"));
                SavePng(win, 1280, 820, Path.Combine(outRoot, "04_color_studio", "color_studio.png"));

                win.SelectNavPage(2);
                win.ToggleQuickControlsForTest(false);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "06_lyrics", "lyrics_studio.png"));

                win.SelectNavPage(4);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "07_responsive", "monitor_management.png"));

                // 4. Narrow window (820x700) with Quick Controls Overlay Drawer OPEN!
                win.SelectNavPage(0);
                win.Width = 820;
                win.Height = 700;
                win.ToggleQuickControlsForTest(true);
                win.UpdateLayout();
                SavePng(win, 820, 700, Path.Combine(outRoot, "07_responsive", "narrow_window_820x700_drawer_open.png"));
                SavePng(win, 820, 700, Path.Combine(outRoot, "03_quick_controls", "narrow_overlay_drawer.png"));

                // 5. Portrait 1080x1920 monitor (window 1015x1600 DIP)
                win.Width = 1015;
                win.Height = 1600;
                win.ToggleQuickControlsForTest(true);
                win.UpdateLayout();
                SavePng(win, 1015, 1600, Path.Combine(outRoot, "07_responsive", "portrait_monitor_1080x1920_win_1015x1600.png"));
            }
            finally { win.Close(); }
        }

        static void ExportTrayCompactAndExpanded(string outRoot)
        {
            var settings = new LightSettings { ColorCount = 2, ColorMode = "Custom", Album = false };
            var tray = new TrayFlyoutWindow();
            tray.ShowInTaskbar = false;
            tray.Left = -32000;
            tray.Top = -32000;
            tray.Show();
            try
            {
                tray.SyncState(new PlaybackSnapshot { Title = "Bring Me To Life", Artist = "Evanescence", Cover = Phase995Tests.CreateTestAlbumCover(128), IsPlaying = true }, settings, null);
                tray.SetExpanded(false, false);
                tray.UpdateLayout();
                SavePng(tray, (int)Math.Max(340, tray.ActualWidth), (int)Math.Max(380, tray.ActualHeight), Path.Combine(outRoot, "03_quick_controls", "tray_compact.png"));

                tray.SetExpanded(true, false);
                tray.UpdateLayout();
                SavePng(tray, (int)Math.Max(380, tray.ActualWidth), (int)Math.Max(620, tray.ActualHeight), Path.Combine(outRoot, "03_quick_controls", "tray_expanded_dual_wheel.png"));

                settings.ColorCount = 5;
                tray.SyncState(new PlaybackSnapshot { Title = "Bring Me To Life", Artist = "Evanescence", Cover = Phase995Tests.CreateTestAlbumCover(128), IsPlaying = true }, settings, null);
                tray.UpdateLayout();
                SavePng(tray, (int)Math.Max(380, tray.ActualWidth), (int)Math.Max(620, tray.ActualHeight), Path.Combine(outRoot, "04_color_studio", "five_color_editor.png"));
            }
            finally { tray.Close(); }
        }

        static void ExportClean12SecondGifs(string outRoot)
        {
            var lines = new List<Line>
            {
                new Line { At = 0.6, End = 2.8, Text = "Wake me up inside", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Wake", At = 0.6, End = 1.0 }, new Word { Text = "me", At = 1.05, End = 1.4 }, new Word { Text = "up", At = 1.45, End = 1.85 }, new Word { Text = "inside", At = 1.9, End = 2.75 } } },
                new Line { At = 3.0, End = 6.2, Text = "Remember every single moment we had together forever under stars", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Remember", At = 3.0, End = 3.3 }, new Word { Text = "every", At = 3.32, End = 3.55 }, new Word { Text = "single", At = 3.58, End = 3.85 }, new Word { Text = "moment", At = 3.88, End = 4.18 }, new Word { Text = "we", At = 4.2, End = 4.38 }, new Word { Text = "had", At = 4.4, End = 4.6 }, new Word { Text = "together", At = 4.62, End = 4.98 }, new Word { Text = "forever", At = 5.0, End = 5.35 }, new Word { Text = "under", At = 5.38, End = 5.7 }, new Word { Text = "stars", At = 5.72, End = 6.15 } } },
                new Line { At = 6.5, End = 9.0, Text = "Call my name and save me from the dark", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Call", At = 6.5, End = 6.8 }, new Word { Text = "my", At = 6.82, End = 7.02 }, new Word { Text = "name", At = 7.05, End = 7.38 }, new Word { Text = "and", At = 7.4, End = 7.6 }, new Word { Text = "save", At = 7.62, End = 7.95 }, new Word { Text = "me", At = 7.98, End = 8.2 }, new Word { Text = "from", At = 8.22, End = 8.45 }, new Word { Text = "the", At = 8.48, End = 8.65 }, new Word { Text = "dark", At = 8.68, End = 8.98 } } },
                new Line { At = 9.3, End = 12.2, Text = "Bring me to life in the midnight light", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Bring", At = 9.3, End = 9.65 }, new Word { Text = "me", At = 9.68, End = 9.92 }, new Word { Text = "to", At = 9.95, End = 10.18 }, new Word { Text = "life", At = 10.2, End = 10.65 }, new Word { Text = "in", At = 10.68, End = 10.88 }, new Word { Text = "the", At = 10.9, End = 11.1 }, new Word { Text = "midnight", At = 11.12, End = 11.65 }, new Word { Text = "light", At = 11.68, End = 12.15 } } }
            };

            RenderOpaqueStyleGif(Path.Combine(outRoot, "06_lyrics", "code_flow_12s_30fps.gif"), LyricStyleId.CodeFlow, lines, new LightSettings { CodeFlowExperience = "AutomaticDirector", CodeFlowStoryEnabled = true }, 720, 405, 30, 12.0);
            RenderOpaqueStyleGif(Path.Combine(outRoot, "06_lyrics", "constellation_12s_30fps.gif"), LyricStyleId.Constellation, lines, new LightSettings(), 720, 405, 30, 12.0);
            RenderOpaqueStyleGif(Path.Combine(outRoot, "08_motion", "reduced_motion_codeflow.gif"), LyricStyleId.CodeFlow, lines, new LightSettings { ReducedMotion = true, CodeFlowExperience = "AutomaticDirector" }, 720, 405, 30, 5.0);
        }

        static void RenderOpaqueStyleGif(string path, LyricStyleId style, List<Line> lines, LightSettings settings, int w, int h, int fps, double durSec)
        {
            // Composite over an opaque #090B10 stage backdrop so transparent styles (Constellation) never ghost across GIF frames!
            var stageBg = new Border { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(9, 11, 16)) };
            var host = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / fps };
            host.SetStyle(style);
            stageBg.Child = host;
            stageBg.Measure(new Size(w, h));
            stageBg.Arrange(new Rect(0, 0, w, h));
            stageBg.UpdateLayout();

            int n = (int)Math.Round(durSec * fps);
            var frames = new List<BitmapSource>(n);
            for (int i = 0; i < n; i++)
            {
                double t = 0.5 + i * (durSec / Math.Max(1, n));
                host.Sync(lines, LyricTimingKind.WordTimed, t, 0.45, settings.ReducedMotion, null, settings, null, "Bring Me To Life", "Evanescence", true, false, 1);
                stageBg.UpdateLayout();
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(stageBg);
                rtb.Freeze();
                frames.Add(rtb);
            }
            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
        }

        static void ExportMeasuredPerformanceMatrix(string outRoot)
        {
            int tier = RenderCapability.Tier >> 16;
            var sb = new StringBuilder();
            sb.AppendLine("# Phase 9.9.5 Offscreen CPU Performance Matrix (SIMULATED — Not Physical GPU/DWM FPS)");
            sb.AppendLine();
            sb.AppendLine("| Scenario | Displays | Mean (ms) | P50 (ms) | P95 (ms) | P99 (ms) | Gen0/1/2 | RenderTier |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---|---:|");

            var lines = new List<Line> { new Line { At = 0.5, End = 4.0, Text = "Wake me up inside the midnight light", TimingKind = LyricTimingKind.LineTimed } };
            MeasureScenario(sb, "Code Flow 1-Display (720p)", LyricStyleId.CodeFlow, lines, 1, 1280, 720, true, tier);
            MeasureScenario(sb, "Constellation 1-Display (720p)", LyricStyleId.Constellation, lines, 1, 1280, 720, true, tier);
            MeasureScenario(sb, "Dual Perspective 2-Display (720p)", LyricStyleId.CodeFlow, lines, 2, 1280, 720, true, tier);
            MeasureScenario(sb, "Panorama 3-Display (720p)", LyricStyleId.CodeFlow, lines, 3, 1280, 720, true, tier);
            MeasureScenario(sb, "Paused Idle 1-Display (720p)", LyricStyleId.CodeFlow, lines, 1, 1280, 720, false, tier);

            File.WriteAllText(Path.Combine(outRoot, "09_performance", "performance_summary.md"), sb.ToString(), Encoding.UTF8);
        }

        static void MeasureScenario(StringBuilder sb, string name, LyricStyleId style, List<Line> lines, int displays, int w, int h, bool playing, int tier)
        {
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
            var hosts = new LyricStageHost[displays];
            for (int i = 0; i < displays; i++)
            {
                hosts[i] = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / 60.0 };
                hosts[i].SetStyle(style);
                hosts[i].Measure(new Size(w, h));
                hosts[i].Arrange(new Rect(0, 0, w, h));
                hosts[i].UpdateLayout();
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int i = 0; i < displays; i++)
            {
                hosts[i].Sync(lines, LyricTimingKind.LineTimed, 1.0, playing ? 0.35 : 0.0, false, null, settings, null, "Perf", "Artist", playing, false, 1);
                hosts[i].UpdateLayout();
                rtb.Render(hosts[i]);
            }

            int g0s = GC.CollectionCount(0), g1s = GC.CollectionCount(1), g2s = GC.CollectionCount(2);
            var times = new List<double>(45);
            var sw = new Stopwatch();
            for (int f = 0; f < 45; f++)
            {
                double t = playing ? (1.0 + f * 0.03) : 1.0;
                sw.Restart();
                for (int i = 0; i < displays; i++)
                {
                    hosts[i].Sync(lines, LyricTimingKind.LineTimed, t, playing ? 0.35 : 0.0, false, null, settings, null, "Perf", "Artist", playing, false, 1);
                    hosts[i].UpdateLayout();
                    rtb.Render(hosts[i]);
                }
                sw.Stop();
                times.Add(sw.Elapsed.TotalMilliseconds);
            }
            int g0 = GC.CollectionCount(0) - g0s, g1 = GC.CollectionCount(1) - g1s, g2 = GC.CollectionCount(2) - g2s;
            times.Sort();
            double sum = 0; for (int i = 0; i < times.Count; i++) sum += times[i];
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2:F2} | {3:F2} | {4:F2} | {5:F2} | {6}/{7}/{8} | Tier {9} |\r\n",
                name, displays, sum / times.Count, times[times.Count / 2], times[(int)(times.Count * 0.95)], times[(int)(times.Count * 0.99)], g0, g1, g2, tier);
        }
    }
}
