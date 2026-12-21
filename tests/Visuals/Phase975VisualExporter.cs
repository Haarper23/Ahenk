using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Tests
{
    internal static class Phase975VisualExporter
    {
        static readonly string EnRichLrc =
            "[00:00.80]<00:00.80>I<00:01.20> <00:01.30>remember<00:02.10> <00:02.20>you<00:02.90>\n" +
            "[00:03.20]<00:03.20>I<00:03.50> <00:03.60>wait<00:04.10> <00:04.20>for<00:04.50> <00:04.60>you<00:05.30>\n" +
            "[00:05.60]<00:05.60>My<00:05.90> <00:06.00>heart<00:06.50> <00:06.60>keeps<00:07.10> <00:07.20>calling<00:08.00>\n" +
            "[00:08.30]<00:08.30>We<00:08.60> <00:08.70>fall<00:09.10> <00:09.20>into<00:09.60> <00:09.70>the<00:10.00> <00:10.10>night<00:10.80>";

        static readonly string TrRichLrc =
            "[00:00.80]<00:00.80>Seni<00:01.40> <00:01.50>arıyorum<00:02.45>\n" +
            "[00:02.75]<00:02.75>Kalbim<00:03.35> <00:03.45>seni<00:03.95> <00:04.05>bekliyor<00:04.90>\n" +
            "[00:05.20]<00:05.20>Sokaklarda<00:06.10> <00:06.25>kayboldum<00:07.10>\n" +
            "[00:07.40]<00:07.40>Yine<00:07.80> <00:07.90>yine<00:08.30> <00:08.40>yine<00:08.90>\n" +
            "[00:09.20]<00:09.20>Yavaş<00:09.90> <00:10.05>yavaş<00:10.75> <00:10.90>uzaklaşıyorum<00:12.10>";

        static readonly string DirectorShowcaseLrc =
            "[00:00.00]\n" +
            "[00:03.50]<00:03.50>Gece<00:04.30> <00:04.45>yine<00:05.10> <00:05.25>yalnızım<00:06.50>\n" +
            "[00:07.00]<00:07.00>Seni<00:07.70> <00:07.85>arıyorum<00:09.20>\n" +
            "[00:10.00]<00:10.00>Kalbim<00:10.80> <00:10.95>seni<00:11.65> <00:11.80>bekliyor<00:13.20>\n" +
            "[00:14.00]<00:14.00>Yavaş<00:14.90> <00:15.10>yavaş<00:16.00> <00:16.20>uzaklaşıyorum<00:18.00>\n" +
            "[00:19.00]<00:19.00>I<00:19.40> <00:19.50>remember<00:20.60> <00:20.75>you<00:21.80>\n" +
            "[00:22.40]<00:22.40>Bir<00:22.55> <00:22.60>an<00:22.75> <00:22.80>hızla<00:23.10> <00:23.15>akıp<00:23.45> <00:23.50>gider<00:24.00>\n" +
            "[00:24.50]<00:24.50>Yine<00:25.10> <00:25.25>yine<00:25.85> <00:26.00>yine<00:26.80>\n" +
            "[00:27.50]<00:27.50>Sokaklarda<00:28.70> <00:28.90>kayboldum<00:30.40>\n" +
            "[00:31.50]\n" +
            "[00:36.00]<00:36.00>Kalbim<00:36.80> <00:36.95>seni<00:37.65> <00:37.80>bekliyor<00:39.20>\n" +
            "[00:40.00]<00:40.00>Bir<00:40.90> <00:41.05>gün<00:41.95> <00:42.10>geri<00:43.20> <00:43.35>dön<00:45.20>\n" +
            "[00:45.60]<00:45.60>Unutamadım<00:47.00> <00:47.20>seni<00:48.50>";

        static readonly string FastRapLrc =
            "[00:00.60]<00:00.60>Bir<00:00.72> <00:00.75>an<00:00.88> <00:00.91>için<00:01.08> <00:01.11>her<00:01.24> <00:01.27>ses<00:01.40> <00:01.43>hızla<00:01.62> <00:01.65>akar<00:01.90>\n" +
            "[00:02.10]<00:02.10>Ritim<00:02.28> <00:02.31>durmaz<00:02.50> <00:02.53>kalp<00:02.70> <00:02.73>atar<00:02.92> <00:02.95>gece<00:03.16> <00:03.19>parlar<00:03.50>";

        static readonly string SlowBalladLrc =
            "[00:01.00]<00:01.00>Sakin<00:02.80> <00:03.10>rüzgar<00:04.90> <00:05.20>eserken<00:07.60>\n" +
            "[00:08.00]<00:08.00>Zaman<00:09.80> <00:10.10>yavaş<00:11.90> <00:12.20>akar<00:14.40>";

        public static void ExportAll(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var enLines = LrcParser.Parse(EnRichLrc);
            var trLines = LrcParser.Parse(TrRichLrc);
            var showLines = LrcParser.Parse(DirectorShowcaseLrc);
            var rapLines = LrcParser.Parse(FastRapLrc);
            var slowLines = LrcParser.Parse(SlowBalladLrc);
            var coverA = MakeCover(Color.FromRgb(18, 42, 76), Color.FromRgb(94, 232, 206), Color.FromRgb(255, 78, 128));
            var coverB = MakeCover(Color.FromRgb(64, 18, 38), Color.FromRgb(255, 168, 76), Color.FromRgb(236, 72, 153));

            ExportCodeFlowScene(outDir, "01_cinematic_code_typing", enLines, LyricTimingKind.WordTimed, coverA, "Midnight Echo", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "Midnight" }, 1920, 1080, 7.5);
            ExportCodeFlowScene(outDir, "02_semantic_english", enLines, LyricTimingKind.WordTimed, coverA, "Remember", "Nova",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "Midnight", CodeFlowShowOriginalLyrics = true }, 1280, 720, 7.5);
            ExportCodeFlowScene(outDir, "03_semantic_turkish", trLines, LyricTimingKind.WordTimed, coverA, "Kalbim", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "AlbumAdaptive", CodeFlowShowOriginalLyrics = true }, 1920, 1080, 9.0);
            ExportCharRevealProof(outDir, "04_real_character_reveal", enLines, coverA);
            ExportCodeFlowScene(outDir, "05_glowing_cursor", enLines, LyricTimingKind.WordTimed, coverA, "Cursor Light", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowCursorStyle = "Block", CodeFlowCursorGlow = 100, CodeFlowTheme = "Midnight" }, 1280, 720, 6.0);
            ExportCodeFlowScene(outDir, "06_syntax_highlighting", trLines, LyricTimingKind.WordTimed, coverA, "Syntax Prism", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "Midnight", CodeFlowHighContrast = true }, 1280, 720, 6.0);
            ExportCodeFlowScene(outDir, "07_smooth_editor_scroll", trLines, LyricTimingKind.WordTimed, coverA, "Scroll", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "Midnight" }, 1280, 720, 9.5, 2.0);
            ExportCodeFlowScene(outDir, "08_camera_tracking", enLines, LyricTimingKind.WordTimed, coverA, "Camera Focus", "Nova",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowCameraStrength = 95, CodeFlowZoomIntensity = 95, CodeFlowTheme = "Midnight" }, 1280, 720, 7.0);
            ExportCodeFlowScene(outDir, "09_autocomplete", enLines, LyricTimingKind.WordTimed, coverA, "IntelliSense", "Nova",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowStoryEnabled = true, CodeFlowStoryFrequency = "High", CodeFlowAutocomplete = true }, 1280, 720, 7.5, 5.2);
            ExportCodeFlowScene(outDir, "10_ghost_text", enLines, LyricTimingKind.WordTimed, coverA, "Ghost Text", "Nova",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowGhostText = true, CodeFlowAutoCloseBrackets = true }, 1280, 720, 6.0);
            ExportCodeFlowScene(outDir, "11_memory_search", trLines, LyricTimingKind.WordTimed, coverA, "Arıyorum", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowStoryEnabled = true, CodeFlowSearchOverlays = true, CodeFlowStoryFrequency = "High" }, 1920, 1080, 5.0);
            ExportCodeFlowScene(outDir, "12_find_and_replace", trLines, LyricTimingKind.WordTimed, coverA, "Repeat", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowStoryEnabled = true, CodeFlowStoryFrequency = "High" }, 1280, 720, 6.0, 6.2);
            ExportCodeFlowScene(outDir, "13_inline_diagnostics", trLines, LyricTimingKind.WordTimed, coverA, "Lost", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowStoryEnabled = true, CodeFlowDiagnosticsWidgets = true, CodeFlowStoryFrequency = "High" }, 1280, 720, 5.0, 4.8);
            ExportCodeFlowScene(outDir, "14_terminal_story", enLines, LyricTimingKind.WordTimed, coverA, "Terminal", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowStoryEnabled = true, CodeFlowTerminalEvents = true, CodeFlowStoryFrequency = "High" }, 1280, 720, 5.0, 2.8);
            ExportCodeFlowScene(outDir, "15_loop_and_chorus", trLines, LyricTimingKind.WordTimed, coverA, "Nakarat", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowChorusIntelligence = true }, 1280, 720, 6.0, 5.5);
            ExportCodeFlowScene(outDir, "16_fast_rap", rapLines, LyricTimingKind.WordTimed, coverA, "Hızlı Akış", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowTypingStyle = "Adaptive", CodeFlowTheme = "NeonCircuit" }, 1280, 720, 4.0);
            ExportCodeFlowScene(outDir, "17_slow_ballad", slowLines, LyricTimingKind.WordTimed, coverA, "Sakin Rüzgar", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowTypingStyle = "CharacterByCharacter", CodeFlowTheme = "Nordic" }, 1280, 720, 8.0);
            ExportCodeFlowScene(outDir, "18_instrumental_intro", showLines, LyricTimingKind.WordTimed, coverA, "Intro", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "Midnight" }, 1280, 720, 5.5, 0.2);
            ExportTrackTransitionScene(outDir, "19_track_transition", enLines, trLines, coverA, coverB);
            ExportPauseSeekScene(outDir, "20_pause_seek_resume", enLines, coverA);
            ExportCodeFlowScene(outDir, "21_album_adaptive_theme", enLines, LyricTimingKind.WordTimed, coverB, "Warm Dusk", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "AlbumAdaptive" }, 1280, 720, 5.5);
            ExportCodeFlowScene(outDir, "22_midnight_theme", enLines, LyricTimingKind.WordTimed, coverA, "Midnight", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "Midnight" }, 1280, 720, 5.5);
            ExportCodeFlowScene(outDir, "23_cherry_byte_theme", trLines, LyricTimingKind.WordTimed, coverB, "Cherry Byte", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "CherryByte" }, 1280, 720, 5.5);
            ExportCodeFlowScene(outDir, "24_neon_circuit_theme", rapLines, LyricTimingKind.WordTimed, coverA, "Neon Circuit", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "NeonCircuit" }, 1280, 720, 4.0);
            ExportCodeFlowScene(outDir, "25_portrait_layout", trLines, LyricTimingKind.WordTimed, coverA, "Portrait", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "Midnight" }, 720, 1280, 5.5);
            ExportCodeFlowScene(outDir, "26_ultrawide_layout", enLines, LyricTimingKind.WordTimed, coverA, "Ultrawide", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "Midnight" }, 1920, 810, 5.5);
            ExportMultiDisplayScene(outDir, "27_dual_display", trLines, coverA, 2);
            ExportMultiDisplayScene(outDir, "28_triple_display", trLines, coverA, 3);
            ExportCodeFlowScene(outDir, "29_reduced_motion", enLines, LyricTimingKind.WordTimed, coverA, "Reduced Motion", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", ReducedMotion = true, CodeFlowDisableFlashing = true, CodeFlowReducedGlow = true }, 1280, 720, 5.5);
            ExportBeforeAfterScene(outDir, "30_old_vs_new_code_flow", enLines, coverA);
            ExportCodeFlowScene(outDir, "31_full_director_experience", showLines, LyricTimingKind.WordTimed, coverA, "Gece ve Kod", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "AlbumAdaptive", CodeFlowStoryFrequency = "High", CodeFlowShowOriginalLyrics = true }, 1920, 1080, 48.0);
        }

        static void ExportCodeFlowScene(string root, string name, List<Line> lines, LyricTimingKind kind, ImageSource cover, string title, string artist,
            LightSettings cfg, int w, int h, double durationSec, double startOffset = 0.0)
        {
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.CodeFlow);
            var rootGrid = new Grid { Width = w, Height = h, Background = Brushes.Black };
            rootGrid.Children.Add(host);

            int gw = Math.Min(640, w > h ? 640 : 360);
            int gh = Math.Max(180, (int)Math.Round(gw * (h / (double)w)));
            double fps = 30.0;
            int frames = Math.Max(60, (int)Math.Round(durationSec * fps));

            ExportGifAndKeys(Path.Combine(root, name), rootGrid, w, h, gw, gh, fps, frames, delegate(int f, double t)
            {
                double st = startOffset + t;
                var af = MakeAudio(st);
                host.Sync(lines, kind, st, af.Energy, cfg.ReducedMotion, af, cfg, cover, title, artist, true, false, 1);
            });
        }

        static void ExportCharRevealProof(string root, string name, List<Line> lines, ImageSource cover)
        {
            const int w = 1920, h = 1080;
            var host = new LyricStageHost { Width = w, Height = h };
            host.SetStyle(LyricStyleId.CodeFlow);
            var rootGrid = new Grid { Width = w, Height = h, Background = Brushes.Black };
            rootGrid.Children.Add(host);
            var cfg = new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "Midnight", CodeFlowStoryEnabled = false };

            string dir = Path.Combine(root, name);
            Directory.CreateDirectory(dir);
            rootGrid.Measure(new Size(w, h)); rootGrid.Arrange(new Rect(0, 0, w, h));
            double[] pctTimes = { 1.44, 2.10, 2.98 };
            string[] pctNames = { "pct20.png", "pct50.png", "pct90.png" };
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            for (int i = 0; i < 3; i++)
            {
                var af = MakeAudio(pctTimes[i]);
                host.Sync(lines, LyricTimingKind.WordTimed, pctTimes[i], af.Energy, false, af, cfg, cover, "Reveal", "Ahenk", true, false, 1);
                rootGrid.UpdateLayout(); rtb.Clear(); rtb.Render(rootGrid);
                SavePng(rtb, Path.Combine(dir, pctNames[i]));
            }
            ExportCodeFlowScene(root, name, lines, LyricTimingKind.WordTimed, cover, "Reveal", "Ahenk", cfg, w, h, 4.5, 0.8);
        }

        static void ExportTrackTransitionScene(string root, string name, List<Line> linesA, List<Line> linesB, ImageSource coverA, ImageSource coverB)
        {
            const int w = 1280, h = 720;
            var host = new LyricStageHost { Width = w, Height = h };
            host.SetStyle(LyricStyleId.CodeFlow);
            var rootGrid = new Grid { Width = w, Height = h, Background = Brushes.Black };
            rootGrid.Children.Add(host);
            var cfg = new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "AlbumAdaptive" };
            ExportGifAndKeys(Path.Combine(root, name), rootGrid, w, h, 640, 360, 30.0, 180, delegate(int f, double t)
            {
                bool track2 = t >= 3.0;
                double st = track2 ? (t - 2.4) : (t + 1.0);
                var af = MakeAudio(st);
                host.Sync(track2 ? linesB : linesA, LyricTimingKind.WordTimed, st, af.Energy, false, af, cfg,
                    track2 ? coverB : coverA, track2 ? "Yeni Şarkı" : "Eski Şarkı", "Ahenk", true, track2 && f == 90, track2 ? 2 : 1);
            });
        }

        static void ExportPauseSeekScene(string root, string name, List<Line> lines, ImageSource cover)
        {
            const int w = 1280, h = 720;
            var host = new LyricStageHost { Width = w, Height = h };
            host.SetStyle(LyricStyleId.CodeFlow);
            var rootGrid = new Grid { Width = w, Height = h, Background = Brushes.Black };
            rootGrid.Children.Add(host);
            var cfg = new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "Midnight" };
            ExportGifAndKeys(Path.Combine(root, name), rootGrid, w, h, 640, 360, 30.0, 180, delegate(int f, double t)
            {
                bool paused = t >= 2.0 && t < 3.5;
                bool seeking = f == 105;
                double st = paused ? 2.8 : (t >= 3.5 ? 6.2 + (t - 3.5) : 0.8 + t);
                var af = MakeAudio(st);
                host.Sync(lines, LyricTimingKind.WordTimed, st, paused ? 0 : af.Energy, false, af, cfg, cover, "Seek & Pause", "Ahenk", !paused, seeking, seeking ? 2 : 1);
            });
        }

        static void ExportMultiDisplayScene(string root, string name, List<Line> lines, ImageSource cover, int displays)
        {
            const int w = 1280, h = 420;
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = displays, Rows = 1, Width = w, Height = h, Background = Brushes.Black };
            var hosts = new LyricStageHost[displays];
            var cfg = new LightSettings { LyricStyle = "CodeFlow", CodeFlowTheme = "Midnight" };
            for (int i = 0; i < displays; i++)
            {
                hosts[i] = new LyricStageHost { Width = w / (double)displays, Height = h };
                hosts[i].SetStyle(LyricStyleId.CodeFlow);
                bool primary = displays == 3 ? (i == 1) : (i == 0);
                hosts[i].SetChoreographyState(new CrossDisplayChoreographyState { Mode = "CompanionDisplay", ParticipantCount = displays, ParticipantIndex = i, IsPrimaryStage = primary });
                grid.Children.Add(hosts[i]);
            }
            var wrap = new Grid { Width = w, Height = h };
            wrap.Children.Add(grid);
            ExportGifAndKeys(Path.Combine(root, name), wrap, w, h, 640, 210, 30.0, 150, delegate(int f, double t)
            {
                double st = 1.0 + t;
                var af = MakeAudio(st);
                for (int i = 0; i < displays; i++)
                    hosts[i].Sync(lines, LyricTimingKind.WordTimed, st, af.Energy, false, af, cfg, cover, "Panorama IDE", "Ahenk", true, false, 1);
            });
        }

        static void ExportBeforeAfterScene(string root, string name, List<Line> lines, ImageSource cover)
        {
            const int w = 1920, h = 1080;
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 1, Width = w, Height = h, Background = Brushes.Black };
            var hOld = new LyricStageHost { Width = 950, Height = 1060 }; hOld.SetStyle(LyricStyleId.CodeFlow);
            var hNew = new LyricStageHost { Width = 950, Height = 1060 }; hNew.SetStyle(LyricStyleId.CodeFlow);
            var g1 = new Grid(); g1.Children.Add(hOld); g1.Children.Add(new TextBlock { Text = "Önceki 9.7 Code Flow", Margin = new Thickness(18, 12, 0, 0), Foreground = Brushes.LightGray, FontSize = 15, FontWeight = FontWeights.SemiBold });
            var g2 = new Grid(); g2.Children.Add(hNew); g2.Children.Add(new TextBlock { Text = "Yeni 9.7.5 Code Flow Studio", Margin = new Thickness(18, 12, 0, 0), Foreground = Brushes.PaleTurquoise, FontSize = 15, FontWeight = FontWeights.SemiBold });
            grid.Children.Add(g1); grid.Children.Add(g2);
            var wrap = new Grid { Width = w, Height = h }; wrap.Children.Add(grid);
            var cfgOld = new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "ClassicCodeFlow" };
            var cfgNew = new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "Midnight", CodeFlowShowOriginalLyrics = true };
            ExportGifAndKeys(Path.Combine(root, name), wrap, w, h, 640, 360, 30.0, 180, delegate(int f, double t)
            {
                double st = 0.9 + t;
                var af = MakeAudio(st);
                hOld.Sync(lines, LyricTimingKind.WordTimed, st, af.Energy, false, af, cfgOld, cover, "Midnight", "Ahenk", true, false, 1);
                hNew.Sync(lines, LyricTimingKind.WordTimed, st, af.Energy, false, af, cfgNew, cover, "Midnight", "Ahenk", true, false, 1);
            });
        }

        static void ExportGifAndKeys(string dir, Grid root, int w, int h, int gw, int gh, double fps, int totalFrames, Action<int, double> step)
        {
            Directory.CreateDirectory(dir);
            var hiRes = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            var gifRtb = new RenderTargetBitmap(gw, gh, 96, 96, PixelFormats.Pbgra32);
            var downDv = new DrawingVisual();
            var brush = new VisualBrush(root) { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(downDv, BitmapScalingMode.HighQuality);
            var frames = new List<BitmapSource>(totalFrames);

            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));

            int fStart = Math.Min(totalFrames - 1, (int)(totalFrames * 0.08));
            int fMid = Math.Min(totalFrames - 1, (int)(totalFrames * 0.45));
            int fEnd = Math.Min(totalFrames - 1, (int)(totalFrames * 0.85));

            for (int f = 0; f < totalFrames; f++)
            {
                step(f, f / fps);
                root.UpdateLayout();

                if (f == fStart || f == fMid || f == fEnd)
                {
                    hiRes.Clear(); hiRes.Render(root);
                    SavePng(hiRes, Path.Combine(dir, f == fStart ? "start.png" : (f == fMid ? "mid.png" : "end.png")));
                }

                // Sample every 2nd frame into GIF for >30s director clips to bound disk size cleanly while preserving smooth 30/15 fps playback
                bool captureGif = totalFrames <= 480 || (f % 2 == 0);
                if (captureGif)
                {
                    using (var dc = downDv.RenderOpen()) dc.DrawRectangle(brush, null, new Rect(0, 0, gw, gh));
                    gifRtb.Clear(); gifRtb.Render(downDv);
                    frames.Add(Quantize(gifRtb));
                }
            }

            double gifFps = totalFrames <= 480 ? fps : (fps * 0.5);
            string gifPath = Path.Combine(dir, "preview.gif");
            GifAnimationWriter.WriteAnimatedGif(gifPath, frames, gifFps);
            frames.Clear();
            Console.WriteLine(string.Format("  SCENE_P975|{0}|res={1}x{2}|totalFrames={3}|gifBytes={4}",
                Path.GetFileName(dir), w, h, totalFrames, new FileInfo(gifPath).Length));
        }

        static AudioFrame MakeAudio(double t)
        {
            double beat = Math.Max(0, Math.Sin(t * 6.4));
            return new AudioFrame
            {
                Energy = 0.42 + 0.35 * beat,
                Bass = 0.35 + 0.48 * beat,
                Mid = 0.40 + 0.25 * Math.Abs(Math.Cos(t * 3.1)),
                Treble = 0.30 + 0.20 * Math.Abs(Math.Sin(t * 4.7)),
                BeatStrength = beat > 0.72 ? 0.85 : 0.20,
                HasSpectrum = true
            };
        }

        static ImageSource MakeCover(Color bg, Color a, Color b)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(bg, a, 45), null, new Rect(0, 0, 256, 256));
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(140, b.R, b.G, b.B)), null, new Point(150, 110), 76, 76);
            }
            var rtb = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static BitmapSource Quantize(RenderTargetBitmap rtb)
        {
            int w = rtb.PixelWidth, h = rtb.PixelHeight, stride = w * 4;
            byte[] px = new byte[stride * h];
            rtb.CopyPixels(px, stride, 0);
            var snap = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, stride);
            snap.Freeze();
            var fc = new FormatConvertedBitmap();
            fc.BeginInit(); fc.Source = snap; fc.DestinationFormat = PixelFormats.Indexed8; fc.DestinationPalette = BitmapPalettes.Halftone256; fc.EndInit();
            return fc;
        }

        static void SavePng(BitmapSource bmp, string path)
        {
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(path)) enc.Save(fs);
        }
    }
}
