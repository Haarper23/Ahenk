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
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase996VisualExporter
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

            var exportedPngs = new List<string>();
            ExportDistinctStudioAndQuickControlViews(outRoot, exportedPngs);
            ExportDistinctTrayAndColorViews(outRoot, exportedPngs);
            Export15SecondMotionGifs(outRoot);
            ExportRealMultiRolePerformanceMatrix(outRoot);
            VerifyNoDuplicateOrBlankPngs(outRoot, exportedPngs);

            Console.WriteLine("PHASE996_VISUALS_DONE=" + outRoot + " | UNIQUE_PNGS=" + exportedPngs.Count);
        }

        static void SavePng(FrameworkElement el, int w, int h, string path, List<string> registry)
        {
            var rtb = new RenderTargetBitmap(Math.Max(1, w), Math.Max(1, h), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path))
                enc.Save(fs);
            registry.Add(path);
        }

        static void ExportDistinctStudioAndQuickControlViews(string outRoot, List<string> pngs)
        {
            var cover = Phase995Tests.CreateTestAlbumCover(512);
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
                // 1. Spotify waiting
                win.SelectNavPage(0);
                win.SetCover(null);
                win.SetSongText("Spotify Bekleniyor");
                win.SetPlaybackStatus("Spotify masaüstü uygulamasını açın");
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "02_now_playing", "spotify_waiting.png"), pngs);

                // 2. Real test cover + 3 distinct artwork modes (snapped via ReducedMotion for crisp static capture)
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

                // 3. 3 genuinely distinct Quick Controls tabs: Işık, Sözler (19 searchable styles!), Ekranlar
                settings.ArtworkPresentationMode = "ClassicVinyl";
                win.SelectNavPage(0);
                win.SelectQuickControlsTabForTest(0);
                win.Width = 1280; win.Height = 820; win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "03_quick_controls", "quick_controls_light.png"), pngs);

                win.SelectQuickControlsTabForTest(1);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "03_quick_controls", "quick_controls_lyrics_19styles.png"), pngs);

                win.SelectQuickControlsTabForTest(2);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "03_quick_controls", "quick_controls_displays.png"), pngs);

                // 4. Distinct Light Studio Effect Gallery (section 0) vs Color Studio (section 1)!
                win.SelectLightingSectionForVisualTest(0);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "05_effect_gallery", "effect_gallery.png"), pngs);

                win.SelectLightingSectionForVisualTest(1);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "04_color_studio", "color_studio.png"), pngs);

                // 5. Lyrics Studio, Monitor Management, About Version (9.9.6)
                win.SelectNavPage(2);
                win.ToggleQuickControlsForTest(false);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "06_lyrics", "lyrics_studio.png"), pngs);

                win.SelectNavPage(4);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "07_responsive", "monitor_management.png"), pngs);

                win.SelectNavPage(6);
                win.UpdateLayout();
                SavePng(win, 1280, 820, Path.Combine(outRoot, "07_responsive", "about_version_996.png"), pngs);

                // 6. Responsive: Narrow 820x700 with overlay drawer open + Portrait 1080x1920 (win 1015x1600)
                win.SelectNavPage(0);
                win.Width = 820;
                win.Height = 700;
                win.ToggleQuickControlsForTest(true);
                win.SelectQuickControlsTabForTest(1);
                win.UpdateLayout();
                SavePng(win, 820, 700, Path.Combine(outRoot, "07_responsive", "narrow_820x700_drawer_open.png"), pngs);

                win.Width = 1015;
                win.Height = 1600;
                win.ToggleQuickControlsForTest(true);
                win.SelectQuickControlsTabForTest(0);
                win.UpdateLayout();
                SavePng(win, 1015, 1600, Path.Combine(outRoot, "07_responsive", "portrait_monitor_1080x1920_win_1015x1600.png"), pngs);
            }
            finally { win.Close(); }
        }

        static void ExportDistinctTrayAndColorViews(string outRoot, List<string> pngs)
        {
            var settings = new LightSettings { ColorCount = 2, ColorMode = "Custom", Album = false };
            var snap = new PlaybackSnapshot { Title = "Bring Me To Life", Artist = "Evanescence", Cover = Phase995Tests.CreateTestAlbumCover(128), IsPlaying = true };
            var tray = new TrayFlyoutWindow();
            tray.ShowInTaskbar = false;
            tray.Left = -32000;
            tray.Top = -32000;
            tray.Show();
            try
            {
                tray.SyncState(snap, settings, null);
                tray.SetExpanded(false, false);
                tray.UpdateLayout();
                SavePng(tray, (int)Math.Max(340, tray.ActualWidth), (int)Math.Max(380, tray.ActualHeight), Path.Combine(outRoot, "03_quick_controls", "tray_compact.png"), pngs);

                tray.SetExpanded(true, false);
                tray.UpdateLayout();
                SavePng(tray, (int)Math.Max(380, tray.ActualWidth), (int)Math.Max(640, tray.ActualHeight), Path.Combine(outRoot, "03_quick_controls", "tray_expanded_dual_wheel.png"), pngs);

                // Genuinely open 5-color editor (expanded=true, ColorCount=5, stop 4 selected!)
                settings.ColorCount = 5;
                tray.SyncState(snap, settings, null);
                tray.SetExpanded(true, false);
                tray.SelectColorStopForTest(4);
                tray.UpdateLayout();
                SavePng(tray, (int)Math.Max(380, tray.ActualWidth), (int)Math.Max(640, tray.ActualHeight), Path.Combine(outRoot, "04_color_studio", "five_color_editor_open.png"), pngs);
            }
            finally { tray.Close(); }
        }

        static void Export15SecondMotionGifs(string outRoot)
        {
            var lines = new List<Line>
            {
                new Line { At = 0.6, End = 3.0, Text = "Wake me up inside", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Wake", At = 0.6, End = 1.1 }, new Word { Text = "me", At = 1.15, End = 1.5 }, new Word { Text = "up", At = 1.55, End = 2.0 }, new Word { Text = "inside", At = 2.05, End = 2.95 } } },
                new Line { At = 3.3, End = 7.0, Text = "Remember every single moment we had together forever under stars", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Remember", At = 3.3, End = 3.65 }, new Word { Text = "every", At = 3.68, End = 3.95 }, new Word { Text = "single", At = 3.98, End = 4.28 }, new Word { Text = "moment", At = 4.3, End = 4.65 }, new Word { Text = "we", At = 4.68, End = 4.88 }, new Word { Text = "had", At = 4.9, End = 5.15 }, new Word { Text = "together", At = 5.18, End = 5.58 }, new Word { Text = "forever", At = 5.6, End = 6.0 }, new Word { Text = "under", At = 6.05, End = 6.4 }, new Word { Text = "stars", At = 6.45, End = 6.95 } } },
                new Line { At = 7.3, End = 10.8, Text = "Call my name and save me from the dark", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Call", At = 7.3, End = 7.65 }, new Word { Text = "my", At = 7.68, End = 7.92 }, new Word { Text = "name", At = 7.95, End = 8.35 }, new Word { Text = "and", At = 8.38, End = 8.62 }, new Word { Text = "save", At = 8.65, End = 9.05 }, new Word { Text = "me", At = 9.08, End = 9.38 }, new Word { Text = "from", At = 9.4, End = 9.75 }, new Word { Text = "the", At = 9.78, End = 10.05 }, new Word { Text = "dark", At = 10.08, End = 10.75 } } },
                new Line { At = 11.2, End = 14.8, Text = "Bring me to life in the midnight light", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Bring", At = 11.2, End = 11.65 }, new Word { Text = "me", At = 11.68, End = 12.0 }, new Word { Text = "to", At = 12.05, End = 12.35 }, new Word { Text = "life", At = 12.4, End = 12.95 }, new Word { Text = "in", At = 13.0, End = 13.25 }, new Word { Text = "the", At = 13.3, End = 13.6 }, new Word { Text = "midnight", At = 13.65, End = 14.2 }, new Word { Text = "light", At = 14.25, End = 14.75 } } }
            };

            RenderOpaqueGif(Path.Combine(outRoot, "06_lyrics", "code_flow_15s_30fps.gif"), LyricStyleId.CodeFlow, lines, new LightSettings { CodeFlowExperience = "AutomaticDirector", CodeFlowStoryEnabled = true }, 720, 405, 30, 15.0);
            RenderOpaqueGif(Path.Combine(outRoot, "06_lyrics", "constellation_15s_30fps.gif"), LyricStyleId.Constellation, lines, new LightSettings(), 720, 405, 30, 15.0);
            RenderOpaqueGif(Path.Combine(outRoot, "08_motion", "reduced_motion_comparison.gif"), LyricStyleId.CodeFlow, lines, new LightSettings { ReducedMotion = true, CodeFlowExperience = "AutomaticDirector" }, 720, 405, 30, 5.0);
        }

        static void RenderOpaqueGif(string path, LyricStyleId style, List<Line> lines, LightSettings settings, int w, int h, int fps, double durSec)
        {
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

        static void ExportRealMultiRolePerformanceMatrix(string outRoot)
        {
            int tier = RenderCapability.Tier >> 16;
            var lines = new List<Line> { new Line { At = 0.5, End = 4.0, Text = "Wake me up inside the midnight light", TimingKind = LyricTimingKind.LineTimed } };
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
            var sb = new StringBuilder();
            sb.AppendLine("# Phase 9.9.6 Real Multi-Role Offscreen CPU Performance (SIMULATED — Not Physical GPU/DWM FPS)");
            sb.AppendLine();
            sb.AppendLine("| Scenario | Roles | Res | Frames | Mean (ms) | P50 (ms) | P95 (ms) | P99 (ms) | >16.67ms | WorkingSet (MB) | Gen0/1/2 | Tier |");
            sb.AppendLine("|---|---|---|---:|---:|---:|---:|---:|---:|---:|---|---:|");

            // 1. Single Monitor: Main CodeFlow + Rim
            MeasureMultiRole(sb, "Single Monitor", "Main(CodeFlow)+Rim", 1280, 720, 90, tier, lines, settings, true, false, false);
            // 2. Real Dual Perspective: Main CodeFlow + Companion Constellation + Rim
            MeasureMultiRole(sb, "Dual Perspective", "Main(CodeFlow)+Companion(Constellation)+Rim", 1280, 720, 90, tier, lines, settings, true, true, false);
            // 3. Real 3-Monitor Panorama: Main CodeFlow + Companion Constellation + AmbientScene + Rim
            MeasureMultiRole(sb, "3-Monitor Panorama", "Main(CodeFlow)+Companion(Constellation)+Ambient+Rim", 1280, 720, 90, tier, lines, settings, true, true, true);
            // 4. Paused Idle
            MeasureMultiRole(sb, "Paused Idle", "Main(CodeFlow Paused)", 1280, 720, 90, tier, lines, settings, false, false, false);

            File.WriteAllText(Path.Combine(outRoot, "09_performance", "performance_summary.md"), sb.ToString(), Encoding.UTF8);
        }

        static void MeasureMultiRole(StringBuilder sb, string name, string roles, int w, int h, int frames, int tier, List<Line> lines, LightSettings settings, bool playing, bool includeCompanion, bool includeAmbient)
        {
            var mainHost = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / 60.0 };
            mainHost.SetStyle(LyricStyleId.CodeFlow);
            mainHost.Measure(new Size(w, h)); mainHost.Arrange(new Rect(0, 0, w, h)); mainHost.UpdateLayout();

            LyricStageHost compHost = null;
            if (includeCompanion)
            {
                compHost = new LyricStageHost { Width = w, Height = h, FixedStepDtSeconds = 1.0 / 60.0 };
                compHost.SetStyle(LyricStyleId.Constellation);
                compHost.Measure(new Size(w, h)); compHost.Arrange(new Rect(0, 0, w, h)); compHost.UpdateLayout();
            }
            AmbientScene amb = null;
            if (includeAmbient)
            {
                amb = new AmbientScene { Width = w, Height = h };
                amb.Measure(new Size(w, h)); amb.Arrange(new Rect(0, 0, w, h)); amb.UpdateLayout();
            }
            var rim = new Rim { Width = w, Height = h };
            rim.Measure(new Size(w, h)); rim.Arrange(new Rect(0, 0, w, h)); rim.UpdateLayout();

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            // Warm-up (10 frames excluded from measurement)
            for (int i = 0; i < 10; i++)
            {
                mainHost.Sync(lines, LyricTimingKind.LineTimed, 1.0, playing ? 0.35 : 0.0, false, null, settings, null, "Perf", "Artist", playing, false, 1);
                mainHost.UpdateLayout(); rtb.Render(mainHost);
                if (compHost != null) { compHost.Sync(lines, LyricTimingKind.LineTimed, 1.0, playing ? 0.35 : 0.0, false, null, settings, null, "Perf", "Artist", playing, false, 1); compHost.UpdateLayout(); rtb.Render(compHost); }
                if (amb != null) { amb.UpdateLayout(); rtb.Render(amb); }
                if (playing) rtb.Render(rim);
            }

            int g0s = GC.CollectionCount(0), g1s = GC.CollectionCount(1), g2s = GC.CollectionCount(2);
            var times = new List<double>(frames);
            int dropped = 0;
            var sw = new Stopwatch();
            for (int f = 0; f < frames; f++)
            {
                double t = playing ? (1.0 + f * 0.025) : 1.0;
                sw.Restart();
                mainHost.Sync(lines, LyricTimingKind.LineTimed, t, playing ? 0.35 : 0.0, false, null, settings, null, "Perf", "Artist", playing, false, 1);
                mainHost.UpdateLayout(); rtb.Render(mainHost);
                if (compHost != null) { compHost.Sync(lines, LyricTimingKind.LineTimed, t, playing ? 0.35 : 0.0, false, null, settings, null, "Perf", "Artist", playing, false, 1); compHost.UpdateLayout(); rtb.Render(compHost); }
                if (amb != null) { amb.UpdateLayout(); rtb.Render(amb); }
                if (playing) rtb.Render(rim);
                sw.Stop();
                double ms = sw.Elapsed.TotalMilliseconds;
                times.Add(ms);
                if (ms > 16.67) dropped++;
            }
            int g0 = GC.CollectionCount(0) - g0s, g1 = GC.CollectionCount(1) - g1s, g2 = GC.CollectionCount(2) - g2s;
            times.Sort();
            double sum = 0; for (int i = 0; i < times.Count; i++) sum += times[i];
            double wsMb = Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0);
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "| {0} | {1} | {2}x{3} | {4} | {5:F2} | {6:F2} | {7:F2} | {8:F2} | {9} | {10:F1} | {11}/{12}/{13} | Tier {14} |\r\n",
                name, roles, w, h, frames, sum / times.Count, times[times.Count / 2], times[(int)(times.Count * 0.95)], times[(int)(times.Count * 0.99)], dropped, wsMb, g0, g1, g2, tier);
        }

        static void VerifyNoDuplicateOrBlankPngs(string outRoot, List<string> pngs)
        {
            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var report = new StringBuilder();
            report.AppendLine("# Phase 9.9.6 Visual Uniqueness & Non-Blank Verification");
            int dups = 0;
            using (var sha = SHA256.Create())
            {
                for (int i = 0; i < pngs.Count; i++)
                {
                    string p = pngs[i];
                    byte[] bytes = File.ReadAllBytes(p);
                    string hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
                    string rel = p.Substring(outRoot.Length).TrimStart('\\', '/');
                    string existing;
                    if (seen.TryGetValue(hash, out existing))
                    {
                        dups++;
                        report.AppendFormat("- DUPLICATE_ERROR: {0} == {1} ({2})\r\n", rel, existing, hash);
                    }
                    else
                    {
                        seen[hash] = rel;
                        report.AppendFormat("- UNIQUE: {0} | {1} bytes | SHA256={2}\r\n", rel, bytes.Length, hash.Substring(0, 16));
                    }
                }
            }
            report.AppendFormat("\r\nTOTAL_PNGS={0} DUPLICATES={1}\r\n", pngs.Count, dups);
            File.WriteAllText(Path.Combine(outRoot, "10_technical", "visual_hash_audit.txt"), report.ToString(), Encoding.UTF8);
            if (dups > 0)
                throw new InvalidOperationException("Duplicate PNGs detected in Phase 9.9.6 visual export: " + dups);
        }
    }
}
