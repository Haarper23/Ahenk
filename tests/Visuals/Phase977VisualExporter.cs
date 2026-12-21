using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Tests
{
    internal static class Phase977VisualExporter
    {
        static readonly string EnRichLrc =
            "[00:00.60]<00:00.60>I<00:00.95> <00:01.05>remember<00:01.95> <00:02.05>you<00:02.75>\n" +
            "[00:03.00]<00:03.00>I<00:03.25> <00:03.35>wait<00:03.85> <00:03.95>for<00:04.20> <00:04.30>you<00:04.95>\n" +
            "[00:05.20]<00:05.20>My<00:05.50> <00:05.60>heart<00:06.10> <00:06.20>keeps<00:06.70> <00:06.80>waiting<00:07.60>\n" +
            "[00:07.90]<00:07.90>We<00:08.15> <00:08.25>run<00:08.65> <00:08.75>into<00:09.15> <00:09.25>the<00:09.50> <00:09.60>night<00:10.40>\n" +
            "[00:10.70]<00:10.70>If<00:11.05> <00:11.15>you<00:11.55> <00:11.65>stay<00:12.40>";

        static readonly string TrRichLrc =
            "[00:00.60]<00:00.60>Seni<00:01.20> <00:01.30>arıyorum<00:02.35>\n" +
            "[00:02.65]<00:02.65>Kalbim<00:03.25> <00:03.35>seni<00:03.85> <00:03.95>bekliyor<00:04.85>\n" +
            "[00:05.15]<00:05.15>Gece<00:05.65> <00:05.75>yine<00:06.20> <00:06.30>yalnızım<00:07.25>\n" +
            "[00:07.55]<00:07.55>Sokaklarda<00:08.50> <00:08.65>kayboldum<00:09.60>\n" +
            "[00:09.90]<00:09.90>Unutamadım<00:10.85> <00:10.95>seni<00:11.75>\n" +
            "[00:12.05]<00:12.05>Yavaş<00:12.70> <00:12.85>yavaş<00:13.50> <00:13.65>uzaklaşıyorum<00:14.90>\n" +
            "[00:15.20]<00:15.20>Yine<00:15.70> <00:15.80>yine<00:16.30> <00:16.40>yine<00:17.10>";

        static readonly string FastRapLrc =
            "[00:00.50]<00:00.50>Bir<00:00.62> <00:00.65>an<00:00.78> <00:00.81>için<00:00.98> <00:01.01>her<00:01.14> <00:01.17>ses<00:01.30> <00:01.33>hızla<00:01.52> <00:01.55>akar<00:01.82>\n" +
            "[00:02.00]<00:02.00>Ritim<00:02.18> <00:02.21>durmaz<00:02.42> <00:02.45>kalp<00:02.62> <00:02.65>atar<00:02.82> <00:02.85>gece<00:03.05> <00:03.08>parlar<00:03.40>\n" +
            "[00:03.60]<00:03.60>Adımlar<00:03.82> <00:03.85>hızlanır<00:04.10> <00:04.13>ışık<00:04.30> <00:04.33>yanar<00:04.58>";

        static readonly string SlowBalladLrc =
            "[00:00.80]<00:00.80>Sakin<00:02.40> <00:02.70>rüzgar<00:04.30> <00:04.60>eserken<00:06.80>\n" +
            "[00:07.20]<00:07.20>Zaman<00:08.90> <00:09.20>yavaş<00:10.90> <00:11.20>akar<00:13.40>";

        static readonly string Showcase62Lrc =
            "[00:00.00]\n" +
            "[00:05.20]<00:05.20>Gece<00:06.10> <00:06.25>yine<00:07.00> <00:07.15>yalnızım<00:08.50>\n" +
            "[00:09.10]<00:09.10>Kalbim<00:09.90> <00:10.05>seni<00:10.80> <00:10.95>bekliyor<00:12.40>\n" +
            "[00:13.00]<00:13.00>I<00:13.40> <00:13.50>remember<00:14.40> <00:14.55>you<00:15.20>\n" +
            "[00:15.60]<00:15.60>Yavaş<00:16.50> <00:16.70>yavaş<00:17.60> <00:17.80>uzaklaşıyorum<00:19.80>\n" +
            "[00:20.20]<00:20.20>My<00:20.60> <00:20.70>heart<00:21.20> <00:21.30>keeps<00:21.85> <00:21.95>waiting<00:22.40>\n" +
            "[00:22.60]<00:22.60>Seni<00:23.40> <00:23.55>arıyorum<00:25.10>\n" +
            "[00:25.60]<00:25.60>Sokaklarda<00:27.00> <00:27.20>kayboldum<00:29.00>\n" +
            "[00:30.20]<00:30.20>Yine<00:31.00> <00:31.15>yine<00:31.95> <00:32.10>yine<00:33.10>\n" +
            "[00:33.60]<00:33.60>Kalbim<00:34.40> <00:34.55>seni<00:35.30> <00:35.45>bekliyor<00:36.80>\n" +
            "[00:37.30]<00:37.30>Yine<00:38.00> <00:38.15>yine<00:38.85> <00:39.00>yine<00:39.80>\n" +
            "[00:40.20]<00:40.20>We<00:40.45> <00:40.50>run<00:40.80> <00:40.85>into<00:41.15> <00:41.20>the<00:41.40> <00:41.45>night<00:42.10>\n" +
            "[00:42.40]<00:42.40>Bir<00:42.58> <00:42.62>an<00:42.80> <00:42.84>hızla<00:43.15> <00:43.20>akıp<00:43.52> <00:43.56>gider<00:44.20>\n" +
            "[00:44.50]<00:44.50>Unutamadım<00:45.90> <00:46.10>seni<00:47.50>\n" +
            "[00:48.00]\n" +
            "[00:54.20]<00:54.20>If<00:54.80> <00:54.95>you<00:55.55> <00:55.70>stay<00:57.00>\n" +
            "[00:57.50]<00:57.50>Seni<00:58.50> <00:58.65>arıyorum<01:00.80>\n" +
            "[01:01.00]";

        public static void ExportAll(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var enLines = LrcParser.Parse(EnRichLrc);
            var trLines = LrcParser.Parse(TrRichLrc);
            var rapLines = LrcParser.Parse(FastRapLrc);
            var slowLines = LrcParser.Parse(SlowBalladLrc);
            var showLines = LrcParser.Parse(Showcase62Lrc);

            var coverA = MakeCover(Color.FromRgb(18, 42, 76), Color.FromRgb(94, 232, 206), Color.FromRgb(255, 78, 128));
            var coverB = MakeCover(Color.FromRgb(64, 18, 38), Color.FromRgb(255, 168, 76), Color.FromRgb(236, 72, 153));

            // 01 [PRIORITY + seq_00..seq_07]
            ExportScene(outDir, "01_cinematic_hero_typing", enLines, LyricTimingKind.WordTimed, coverA, "Midnight Echo", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "Midnight", CodeFlowCursorTheme = "RosePink", CodeFlowCursorGlow = 100, CodeFlowShowOriginalLyrics = true },
                1920, 1080, 1280, 720, 30.0, 4.5, 0.7, true);

            // 02 [PRIORITY + seq_00..seq_07]
            ExportScene(outDir, "02_camera_closeup", trLines, LyricTimingKind.WordTimed, coverA, "Close Up", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "Midnight", CodeFlowCameraEnabled = true, CodeFlowCameraStrength = 100, CodeFlowZoomIntensity = 100 },
                1920, 1080, 1280, 720, 30.0, 4.5, 10.2, true);

            // 03 [SECONDARY]
            ExportScene(outDir, "03_dynamic_typography", enLines, LyricTimingKind.WordTimed, coverA, "Typography", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "Midnight", CodeFlowShowOriginalLyrics = true },
                1920, 1080, 960, 540, 30.0, 4.0, 3.0, false);

            // 04 [SECONDARY]
            ExportScene(outDir, "04_cursor_glow", enLines, LyricTimingKind.WordTimed, coverA, "Rose Cursor", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "Midnight", CodeFlowCursorStyle = "Block", CodeFlowCursorTheme = "RosePink", CodeFlowCursorGlow = 100 },
                1920, 1080, 960, 540, 30.0, 3.5, 0.9, false);

            // 05 [PRIORITY + seq_00..seq_07]
            ExportScene(outDir, "05_realistic_typing", enLines, LyricTimingKind.WordTimed, coverA, "Keystroke", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "Obsidian", CodeFlowTypingStyle = "CharacterByCharacter", CodeFlowCursorTheme = "RosePink", CodeFlowCursorGlow = 95 },
                1920, 1080, 1280, 720, 30.0, 4.5, 0.7, true);

            // 06 [SECONDARY]
            ExportScene(outDir, "06_turkish_semantic_code", trLines, LyricTimingKind.WordTimed, coverA, "Kalbim", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "AlbumAdaptive", CodeFlowShowOriginalLyrics = true },
                1920, 1080, 960, 540, 30.0, 4.5, 2.5, false);

            // 07 [SECONDARY]
            ExportScene(outDir, "07_english_semantic_code", enLines, LyricTimingKind.WordTimed, coverA, "Remember", "Nova",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "Midnight", CodeFlowShowOriginalLyrics = true },
                1920, 1080, 960, 540, 30.0, 4.5, 5.2, false);

            // 08 [PRIORITY + seq_00..seq_07]
            ExportScene(outDir, "08_memory_search_story", trLines, LyricTimingKind.WordTimed, coverA, "Arıyorum", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "StoryMode", CodeFlowTheme = "Midnight", CodeFlowStoryEnabled = true, CodeFlowSearchOverlays = true, CodeFlowStoryFrequency = "High", CodeFlowShowOriginalLyrics = true },
                1920, 1080, 1280, 720, 30.0, 4.0, 0.5, true);

            // 09 [SECONDARY]
            ExportScene(outDir, "09_autocomplete", enLines, LyricTimingKind.WordTimed, coverA, "IntelliSense", "Nova",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "StoryMode", CodeFlowTheme = "Midnight", CodeFlowStoryEnabled = true, CodeFlowAutocomplete = true, CodeFlowStoryFrequency = "High" },
                1920, 1080, 960, 540, 30.0, 4.0, 5.1, false);

            // 10 [SECONDARY]
            ExportScene(outDir, "10_inline_diagnostics", trLines, LyricTimingKind.WordTimed, coverA, "Kayboldum", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "StoryMode", CodeFlowTheme = "Midnight", CodeFlowStoryEnabled = true, CodeFlowDiagnosticsWidgets = true, CodeFlowStoryFrequency = "High" },
                1920, 1080, 960, 540, 30.0, 3.8, 7.2, false);

            // 11 [SECONDARY]
            ExportScene(outDir, "11_find_and_replace", trLines, LyricTimingKind.WordTimed, coverA, "Replace", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "StoryMode", CodeFlowTheme = "Midnight", CodeFlowStoryEnabled = true, CodeFlowStoryFrequency = "High" },
                1920, 1080, 960, 540, 30.0, 3.8, 13.8, false);

            // 12 [SECONDARY]
            ExportScene(outDir, "12_chorus_loop", trLines, LyricTimingKind.WordTimed, coverA, "Nakarat Döngüsü", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "CherryByte", CodeFlowChorusIntelligence = true },
                1920, 1080, 960, 540, 30.0, 3.5, 14.4, false);

            // 13 [SECONDARY]
            ExportScene(outDir, "13_fast_rap", rapLines, LyricTimingKind.WordTimed, coverA, "Hızlı Akış", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "NeonCircuit", CodeFlowTypingStyle = "Adaptive" },
                1920, 1080, 960, 540, 30.0, 3.8, 0.5, false);

            // 14 [SECONDARY]
            ExportScene(outDir, "14_slow_ballad", slowLines, LyricTimingKind.WordTimed, coverA, "Sakin Rüzgar", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "Nordic", CodeFlowTypingStyle = "CharacterByCharacter" },
                1920, 1080, 960, 540, 30.0, 4.5, 1.0, false);

            // 15 [SECONDARY]
            ExportScene(outDir, "15_album_adaptive", enLines, LyricTimingKind.WordTimed, coverB, "Warm Dusk", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "AlbumAdaptive", CodeFlowCursorTheme = "AlbumAdaptive" },
                1920, 1080, 960, 540, 30.0, 4.0, 1.8, false);

            // 16 [SECONDARY]
            ExportTrackTransitionScene(outDir, "16_track_transition", enLines, trLines, coverA, coverB);

            // 17 [PRIORITY]
            ExportScene(outDir, "17_automatic_director", trLines, LyricTimingKind.WordTimed, coverA, "Automatic Director", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "Midnight", CodeFlowShowOriginalLyrics = true },
                1920, 1080, 1280, 720, 30.0, 4.5, 2.0, false);

            // 18 [PRIORITY]
            ExportScene(outDir, "18_cinematic_ide", trLines, LyricTimingKind.WordTimed, coverA, "Cinematic IDE", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "Midnight", CodeFlowShowOriginalLyrics = true },
                1920, 1080, 1280, 720, 30.0, 4.5, 2.0, false);

            // 19 [PRIORITY]
            ExportScene(outDir, "19_story_mode", trLines, LyricTimingKind.WordTimed, coverA, "Story Mode", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "StoryMode", CodeFlowTheme = "Midnight", CodeFlowStoryEnabled = true, CodeFlowStoryFrequency = "High", CodeFlowShowOriginalLyrics = true },
                1920, 1080, 1280, 720, 30.0, 4.5, 0.6, false);

            // 20 [SECONDARY]
            ExportScene(outDir, "20_classic_ide", trLines, LyricTimingKind.WordTimed, coverA, "Classic IDE", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "ClassicIDE", CodeFlowTheme = "Midnight", CodeFlowShowOriginalLyrics = true },
                1920, 1080, 960, 540, 30.0, 4.0, 4.0, false);

            // 21 [SECONDARY]
            ExportScene(outDir, "21_minimal_code", trLines, LyricTimingKind.WordTimed, coverA, "Minimal Code", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "MinimalCode", CodeFlowTheme = "Midnight" },
                1920, 1080, 960, 540, 30.0, 4.0, 4.0, false);

            // 22 [SECONDARY - Portrait 1080x1920]
            ExportScene(outDir, "22_portrait_display", trLines, LyricTimingKind.WordTimed, coverA, "Portrait", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "Midnight" },
                1080, 1920, 540, 960, 30.0, 3.8, 2.5, false);

            // 23 [SECONDARY - Ultrawide 2560x1080]
            ExportScene(outDir, "23_ultrawide_display", enLines, LyricTimingKind.WordTimed, coverA, "Ultrawide", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "Midnight" },
                2560, 1080, 1080, 456, 30.0, 3.8, 2.0, false);

            // 24 [SECONDARY - Real DisplayTopology Dual Primary-Left]
            ExportMultiDisplayScene(outDir, "24_dual_display", trLines, coverA, 2, 0, 2560, 720, 1280, 360, 4.0);

            // 25 [PRIORITY - Real DisplayTopology Triple Primary-Center]
            ExportMultiDisplayScene(outDir, "25_triple_display", trLines, coverA, 3, 1, 3840, 720, 1440, 270, 4.2);

            // 26 [SECONDARY]
            ExportPauseSeekScene(outDir, "26_pause_seek_resume", enLines, coverA);

            // 27 [SECONDARY]
            ExportScene(outDir, "27_reduced_motion", enLines, LyricTimingKind.WordTimed, coverA, "Reduced Motion", "Ahenk",
                new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "Midnight", ReducedMotion = true, CodeFlowDisableFlashing = true, CodeFlowReducedGlow = true },
                1920, 1080, 960, 540, 30.0, 3.5, 1.5, false);

            // 28 [PRIORITY - 2x3 Live Comparison Grid]
            ExportExperienceComparisonGrid(outDir, "28_experience_comparison", trLines, coverA);

            // 29 [PRIORITY - Real 0.9.7.6 Baseline vs 0.9.7.7]
            ExportRealBeforeAfter(outDir, "29_real_before_after", coverA);

            // 30 [62s Continuous Automatic Production Experience]
            ExportFullCinematic62s(outDir, "30_full_cinematic_experience", showLines, coverA);
        }

        static void ExportScene(
            string root,
            string name,
            List<Line> lines,
            LyricTimingKind kind,
            ImageSource cover,
            string title,
            string artist,
            LightSettings cfg,
            int w,
            int h,
            int gw,
            int gh,
            double fps,
            double durationSec,
            double startOffset,
            bool exportSeq8)
        {
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.CodeFlow);
            var grid = new Grid { Width = w, Height = h, Background = Brushes.Black };
            grid.Children.Add(host);

            int totalFrames = Math.Max(30, (int)Math.Round(durationSec * fps));
            ExportWithAdaptivePalette(
                Path.Combine(root, name),
                grid,
                w, h, gw, gh,
                fps, totalFrames,
                exportSeq8,
                delegate(int f, double t)
                {
                    double st = startOffset + t;
                    var af = Phase976BaselineCapture.MakeBaselineAudio(st);
                    host.Sync(lines, kind, st, af.Energy, cfg.ReducedMotion, af, cfg, cover, title, artist, true, false, 1);
                });
        }

        static void ExportTrackTransitionScene(string root, string name, List<Line> linesA, List<Line> linesB, ImageSource coverA, ImageSource coverB)
        {
            const int w = 1920, h = 1080;
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.CodeFlow);
            var grid = new Grid { Width = w, Height = h, Background = Brushes.Black };
            grid.Children.Add(host);
            var cfg = new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "AutomaticDirector", CodeFlowTheme = "AlbumAdaptive", CodeFlowCursorTheme = "AlbumAdaptive" };

            ExportWithAdaptivePalette(Path.Combine(root, name), grid, w, h, 960, 540, 30.0, 135, false, delegate(int f, double t)
            {
                bool track2 = t >= 2.25;
                double st = track2 ? (t - 1.5) : (t + 1.0);
                var af = Phase976BaselineCapture.MakeBaselineAudio(st);
                host.Sync(track2 ? linesB : linesA, LyricTimingKind.WordTimed, st, af.Energy, false, af, cfg,
                    track2 ? coverB : coverA, track2 ? "Yeni Şarkı" : "Eski Şarkı", "Ahenk", true, track2 && f == 68, track2 ? 2 : 1);
            });
        }

        static void ExportPauseSeekScene(string root, string name, List<Line> lines, ImageSource cover)
        {
            const int w = 1920, h = 1080;
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.CodeFlow);
            var grid = new Grid { Width = w, Height = h, Background = Brushes.Black };
            grid.Children.Add(host);
            var cfg = new LightSettings { LyricStyle = "CodeFlow", CodeFlowExperience = "CinematicIDE", CodeFlowTheme = "Midnight" };

            ExportWithAdaptivePalette(Path.Combine(root, name), grid, w, h, 960, 540, 30.0, 135, false, delegate(int f, double t)
            {
                bool paused = t >= 1.5 && t < 2.7;
                bool seeking = f == 81;
                double st = paused ? 2.1 : (t >= 2.7 ? 5.8 + (t - 2.7) : 0.8 + t);
                var af = Phase976BaselineCapture.MakeBaselineAudio(st);
                host.Sync(lines, LyricTimingKind.WordTimed, st, paused ? 0.0 : af.Energy, false, af, cfg, cover, "Pause & Seek", "Ahenk", !paused, seeking, seeking ? 2 : 1);
            });
        }

        static void ExportMultiDisplayScene(
            string root,
            string name,
            List<Line> lines,
            ImageSource cover,
            int displayCount,
            int primaryIndex,
            int w,
            int h,
            int gw,
            int gh,
            double durationSec)
        {
            var grid = new UniformGrid { Columns = displayCount, Rows = 1, Width = w, Height = h, Background = Brushes.Black };
            var hosts = new LyricStageHost[displayCount];
            var displays = new List<DisplayDescriptor>();
            var ids = new string[displayCount];
            double monitorW = w / (double)displayCount;

            for (int i = 0; i < displayCount; i++)
            {
                hosts[i] = new LyricStageHost { Width = monitorW, Height = h, StageAtmosphere = true };
                hosts[i].SetStyle(LyricStyleId.CodeFlow);
                grid.Children.Add(hosts[i]);
                ids[i] = "M" + (i + 1);
                displays.Add(new DisplayDescriptor
                {
                    DeviceId = ids[i],
                    MonitorNumber = i + 1,
                    IsPrimary = (i == primaryIndex),
                    IsConnected = true,
                    PhysicalBounds = new Rect(i * monitorW, 0, monitorW, h),
                    LogicalBounds = new Rect(i * monitorW, 0, monitorW, h),
                    WorkingArea = new Rect(i * monitorW, 0, monitorW, h - 40),
                    DpiScale = 1.0
                });
            }

            var cfg = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowExperience = "AutomaticDirector",
                CodeFlowTheme = "Midnight",
                MultiDisplayMode = "DualPerspective",
                DualChoreographyMode = "CompanionDisplay",
                CodeFlowShowOriginalLyrics = true
            };

            var topo = DisplayTopology.BuildLayout(displays, ids, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo, cfg);

            var wrap = new Grid { Width = w, Height = h, Background = Brushes.Black };
            wrap.Children.Add(grid);

            int totalFrames = (int)Math.Round(durationSec * 30.0);
            ExportWithAdaptivePalette(Path.Combine(root, name), wrap, w, h, gw, gh, 30.0, totalFrames, false, delegate(int f, double t)
            {
                double st = 1.2 + t;
                var af = Phase976BaselineCapture.MakeBaselineAudio(st);
                for (int i = 0; i < displayCount; i++)
                {
                    double effT;
                    var choreo = DualPerspective.EvaluateChoreography(topo.ActiveViewports[i], topo, cfg, lines, LyricTimingKind.WordTimed, st, af.Energy, false, out effT);
                    hosts[i].SetChoreographyState(choreo);
                    hosts[i].Sync(lines, LyricTimingKind.WordTimed, effT, af.Energy, false, af, cfg, cover, "Panorama IDE", "Ahenk", true, false, 1);
                }
            });
        }

        static void ExportExperienceComparisonGrid(string root, string name, List<Line> lines, ImageSource cover)
        {
            const int w = 1920, h = 1080;
            string[] exps = { "AutomaticDirector", "CinematicIDE", "StoryMode", "ClassicIDE", "MinimalCode", "ClassicCodeFlow" };
            var uGrid = new UniformGrid { Columns = 3, Rows = 2, Width = w, Height = h, Background = ColorBrush(8, 10, 16) };
            var hosts = new LyricStageHost[6];
            var cfgs = new LightSettings[6];

            for (int i = 0; i < 6; i++)
            {
                var cell = new Grid { Margin = new Thickness(3) };
                hosts[i] = new LyricStageHost { Width = 634, Height = 534, StageAtmosphere = true };
                hosts[i].SetStyle(LyricStyleId.CodeFlow);
                cfgs[i] = new LightSettings
                {
                    LyricStyle = "CodeFlow",
                    CodeFlowExperience = exps[i],
                    CodeFlowTheme = "Midnight",
                    CodeFlowShowOriginalLyrics = true,
                    CodeFlowStoryEnabled = true,
                    CodeFlowStoryFrequency = "High"
                };
                cell.Children.Add(hosts[i]);
                cell.Children.Add(MakeLabelPill(exps[i], Color.FromRgb(180, 220, 255), HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(12, 10, 0, 0)));
                uGrid.Children.Add(cell);
            }

            var wrap = new Grid { Width = w, Height = h, Background = Brushes.Black };
            wrap.Children.Add(uGrid);

            ExportWithAdaptivePalette(Path.Combine(root, name), wrap, w, h, 1280, 720, 30.0, 135, false, delegate(int f, double t)
            {
                double st = 0.8 + t;
                var af = Phase976BaselineCapture.MakeBaselineAudio(st);
                for (int i = 0; i < 6; i++)
                    hosts[i].Sync(lines, LyricTimingKind.WordTimed, st, af.Energy, false, af, cfgs[i], cover, "Compare", "Ahenk", true, false, 1);
            });
        }

        static void ExportRealBeforeAfter(string root, string name, ImageSource cover)
        {
            const int w = 1920, h = 1080;
            const double startOffset = 0.8;
            const double durationSec = 8.0;
            const double fps = 30.0;
            int totalFrames = (int)Math.Round(durationSec * fps); // 240 frames matching _baseline976/cine_frames

            string baselineDir = Path.Combine(root, "_baseline976", "cine_frames");
            bool hasBaseline = Directory.Exists(baselineDir) && File.Exists(Path.Combine(baselineDir, "frame_000.png"));
            if (!hasBaseline)
                Console.WriteLine("  [WARN] Missing real 0.9.7.6 baseline frames at " + baselineDir);

            var lines = LrcParser.Parse(Phase976BaselineCapture.BaselineLrc);
            var baseCover = Phase976BaselineCapture.MakeBaselineCover();
            var cfgNew = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowExperience = "CinematicIDE",
                CodeFlowTheme = "Midnight",
                CodeFlowShowOriginalLyrics = true
            };

            var hostNew = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            hostNew.SetStyle(LyricStyleId.CodeFlow);
            var newOffscreen = new Grid { Width = w, Height = h, Background = Brushes.Black };
            newOffscreen.Children.Add(hostNew);
            newOffscreen.Measure(new Size(w, h));
            newOffscreen.Arrange(new Rect(0, 0, w, h));

            var leftImg = new Image { Width = w, Height = h * 0.5 - 1, Stretch = Stretch.Uniform };
            var leftWrap = new Grid { Width = w, Height = h * 0.5 - 1, Background = ColorBrush(10, 12, 18) };
            leftWrap.Children.Add(leftImg);
            if (!hasBaseline)
                leftWrap.Children.Add(new TextBlock { Text = "Missing _baseline976/cine_frames", Foreground = Brushes.OrangeRed, FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            leftWrap.Children.Add(MakeLabelPill("0.9.7.6 Baseline", Color.FromRgb(220, 224, 232), HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(24, 14, 0, 0)));

            var rightBrush = new VisualBrush(newOffscreen)
            {
                Stretch = Stretch.Uniform,
                AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center
            };
            var rightRect = new Border { Width = w, Height = h * 0.5 - 1, Background = rightBrush };
            var rightWrap = new Grid { Width = w, Height = h * 0.5 - 1, Background = Brushes.Black };
            rightWrap.Children.Add(rightRect);
            rightWrap.Children.Add(MakeLabelPill("0.9.7.7 Cinematic", Color.FromRgb(255, 118, 168), HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(24, 14, 0, 0)));

            var divider = new Border { Width = w, Height = 2, Background = ColorBrush(255, 255, 255, 70), VerticalAlignment = VerticalAlignment.Center };

            var rootGrid = new Grid { Width = w, Height = h, Background = Brushes.Black };
            var rows = new StackPanel { Orientation = Orientation.Vertical, Width = w, Height = h };
            rows.Children.Add(leftWrap);
            rows.Children.Add(rightWrap);
            rootGrid.Children.Add(rows);
            rootGrid.Children.Add(divider);

            string baseRoot = Path.Combine(root, "_baseline976");
            ExportWithAdaptivePalette(Path.Combine(root, name), rootGrid, w, h, 1280, 720, fps, totalFrames, false, delegate(int f, double t)
            {
                double st = startOffset + (f / fps);
                var af = Phase976BaselineCapture.MakeBaselineAudio(st);
                hostNew.Sync(lines, LyricTimingKind.WordTimed, st, af.Energy, false, af, cfgNew, baseCover, "Midnight Echo", "Ahenk", true, false, 1);
                newOffscreen.UpdateLayout();

                if (hasBaseline)
                {
                    string bp = Path.Combine(baselineDir, string.Format("frame_{0:000}.png", Math.Min(f, 239)));
                    if (f == (int)(totalFrames * 0.12) && File.Exists(Path.Combine(baseRoot, "baseline976_cine_start.png")))
                        bp = Path.Combine(baseRoot, "baseline976_cine_start.png");
                    else if (f == (int)(totalFrames * 0.50) && File.Exists(Path.Combine(baseRoot, "baseline976_cine_mid.png")))
                        bp = Path.Combine(baseRoot, "baseline976_cine_mid.png");
                    else if (f == (int)(totalFrames * 0.88) && File.Exists(Path.Combine(baseRoot, "baseline976_cine_end.png")))
                        bp = Path.Combine(baseRoot, "baseline976_cine_end.png");

                    if (File.Exists(bp))
                    {
                        var bi = new BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.UriSource = new Uri(bp, UriKind.Absolute);
                        bi.EndInit();
                        bi.Freeze();
                        leftImg.Source = bi;
                    }
                }
            });
        }

        public static void ExportHotfixPreviews(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var cover = MakeCover(Color.FromRgb(18, 42, 76), Color.FromRgb(94, 232, 206), Color.FromRgb(255, 78, 128));

            // 1. 01_chorus_timing_fix — A-B-A-B multi-chorus, spoiler-free recall, 1280x720 @ 30 FPS (9.0s)
            string chorusLrc =
                "[00:00.80]<00:00.80>Seni<00:01.30> <00:01.40>arıyorum<00:02.20>\n" +
                "[00:02.60]<00:02.60>I<00:02.95> <00:03.05>remember<00:03.85> <00:03.95>you<00:04.60>\n" +
                "[00:05.10]<00:05.10>Seni<00:05.70> <00:05.80>arıyorum<00:06.80>\n" +
                "[00:07.30]<00:07.30>I<00:07.65> <00:07.75>remember<00:08.60> <00:08.70>you<00:09.50>";
            var chorusLines = LrcParser.Parse(chorusLrc);
            var chorusCfg = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowExperience = "AutomaticDirector",
                CodeFlowTheme = "Midnight",
                CodeFlowChorusIntelligence = true,
                CodeFlowShowOriginalLyrics = true
            };
            ExportHotfixClip(
                Path.Combine(outDir, "01_chorus_timing_fix"),
                chorusLines,
                cover,
                "Chorus Fix",
                "Ahenk",
                chorusCfg,
                0.7,
                9.0,
                30.0,
                new double[] { 1.3, 3.4, 5.15, 7.8 },
                new string[] { "k1_chorusA_def.png", "k2_chorusB_def.png", "k3_chorusA_recall_onset.png", "k4_chorusB_recall.png" });

            // 2. 02_cinematic_camera_30fps — CinematicIDE active camera tracking & glow, 1280x720 @ 30 FPS (10.0s)
            var trLines = LrcParser.Parse(TrRichLrc);
            var camCfg = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowExperience = "CinematicIDE",
                CodeFlowTheme = "Midnight",
                CodeFlowCursorTheme = "RosePink",
                CodeFlowCameraStrength = 100,
                CodeFlowZoomIntensity = 95,
                CodeFlowShowOriginalLyrics = true
            };
            ExportHotfixClip(
                Path.Combine(outDir, "02_cinematic_camera_30fps"),
                trLines,
                cover,
                "Cinematic 30fps",
                "Ahenk",
                camCfg,
                0.8,
                10.0,
                30.0,
                new double[] { 1.6, 4.0, 6.8, 9.6 },
                new string[] { "k1_open.png", "k2_closeup.png", "k3_loop.png", "k4_glide.png" });

            // 3. 03_mixed_display_codeflow — Portrait 100% + Primary 1440p 125% + 1080p 150%, 1280x720 @ 30 FPS (8.5s)
            ExportMixedDisplayHotfix(Path.Combine(outDir, "03_mixed_display_codeflow"), trLines, cover);
        }

        static void ExportHotfixClip(
            string dir,
            List<Line> lines,
            ImageSource cover,
            string title,
            string artist,
            LightSettings cfg,
            double startOffset,
            double durationSec,
            double fps,
            double[] keyTimes,
            string[] keyNames)
        {
            Directory.CreateDirectory(dir);
            const int w = 1920, h = 1080;
            const int gw = 1280, gh = 720;
            int totalFrames = (int)Math.Round(durationSec * fps);

            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.CodeFlow);
            var grid = new Grid { Width = w, Height = h, Background = Brushes.Black };
            grid.Children.Add(host);
            grid.Measure(new Size(w, h));
            grid.Arrange(new Rect(0, 0, w, h));

            var hiRes = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            var gifRtb = new RenderTargetBitmap(gw, gh, 96, 96, PixelFormats.Pbgra32);
            var downDv = new DrawingVisual();
            var brush = new VisualBrush(grid) { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(downDv, BitmapScalingMode.HighQuality);

            double midT = startOffset + durationSec * 0.5;
            var midAf = Phase976BaselineCapture.MakeBaselineAudio(midT);
            host.Sync(lines, LyricTimingKind.WordTimed, midT, midAf.Energy, false, midAf, cfg, cover, title, artist, true, false, 1);
            grid.UpdateLayout();
            using (var dc = downDv.RenderOpen()) dc.DrawRectangle(brush, null, new Rect(0, 0, gw, gh));
            gifRtb.Clear(); gifRtb.Render(downDv);
            BitmapPalette palette;
            byte[] lut32k;
            BuildAdaptivePaletteAndLut(gifRtb, out palette, out lut32k);

            // Save 1920x1080 PNG keyframes
            for (int k = 0; k < keyTimes.Length; k++)
            {
                var af = Phase976BaselineCapture.MakeBaselineAudio(keyTimes[k]);
                host.Sync(lines, LyricTimingKind.WordTimed, keyTimes[k], af.Energy, false, af, cfg, cover, title, artist, true, k == 0, 1);
                grid.UpdateLayout();
                hiRes.Clear(); hiRes.Render(grid);
                SavePng(hiRes, Path.Combine(dir, keyNames[k]));
            }

            // Encode 1280x720 @ 30 FPS GIF
            var frames = new List<BitmapSource>(totalFrames);
            for (int f = 0; f < totalFrames; f++)
            {
                double t = startOffset + (f / fps);
                var af = Phase976BaselineCapture.MakeBaselineAudio(t);
                host.Sync(lines, LyricTimingKind.WordTimed, t, af.Energy, false, af, cfg, cover, title, artist, true, f == 0, 1);
                grid.UpdateLayout();
                using (var dc = downDv.RenderOpen()) dc.DrawRectangle(brush, null, new Rect(0, 0, gw, gh));
                gifRtb.Clear(); gifRtb.Render(downDv);
                frames.Add(Quantize(gifRtb, palette, lut32k));
            }
            string gifPath = Path.Combine(dir, "preview.gif");
            GifAnimationWriter.WriteAnimatedGif(gifPath, frames, fps);
            frames.Clear();
            Console.WriteLine(string.Format("  HOTFIX_P977|{0}|gif={1}x{2}@{3:F0}fps|frames={4}|gifBytes={5}",
                Path.GetFileName(dir), gw, gh, fps, totalFrames, new FileInfo(gifPath).Length));
        }

        static void ExportMixedDisplayHotfix(string dir, List<Line> lines, ImageSource cover)
        {
            Directory.CreateDirectory(dir);
            const int w = 1920, h = 1080;
            const int gw = 1280, gh = 720;
            const double startOffset = 0.8;
            const double durationSec = 8.5;
            const double fps = 30.0;
            int totalFrames = (int)Math.Round(durationSec * fps);

            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "P1", MonitorNumber = 1, IsPrimary = false, IsConnected = true, IsPortrait = true, PhysicalBounds = new Rect(0, 0, 1080, 1920), LogicalBounds = new Rect(0, 0, 1080, 1920), WorkingArea = new Rect(0, 0, 1080, 1880), DpiScale = 1.0 },
                new DisplayDescriptor { DeviceId = "P2", MonitorNumber = 2, IsPrimary = true, IsConnected = true, IsPortrait = false, PhysicalBounds = new Rect(1080, 0, 3200, 1800), LogicalBounds = new Rect(1080, 0, 2560, 1440), WorkingArea = new Rect(1080, 0, 2560, 1400), DpiScale = 1.25 },
                new DisplayDescriptor { DeviceId = "P3", MonitorNumber = 3, IsPrimary = false, IsConnected = true, IsPortrait = false, PhysicalBounds = new Rect(4280, 0, 2880, 1620), LogicalBounds = new Rect(4280, 0, 1920, 1080), WorkingArea = new Rect(4280, 0, 1920, 1040), DpiScale = 1.50 }
            };
            var cfg = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowTheme = "Midnight",
                MultiDisplayMode = "DualPerspective",
                DualChoreographyMode = "CompanionDisplay"
            };
            var topo = DisplayTopology.BuildLayout(displays, new[] { "P1", "P2", "P3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo, cfg);

            double[] paneW = { 380, 910, 590 };
            double[] paneH = { 676, 512, 332 };
            string[] tags = { "Portrait 1080x1920 · 100%", "Primary 2560x1440 · 125%", "Side 1920x1080 · 150%" };

            var root = new Grid { Width = w, Height = h, Background = ColorBrush(6, 7, 11) };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var hosts = new LyricStageHost[3];
            for (int i = 0; i < 3; i++)
            {
                hosts[i] = new LyricStageHost { Width = paneW[i], Height = paneH[i], StageAtmosphere = true, PixelsPerDipOverride = displays[i].DpiScale };
                hosts[i].SetStyle(LyricStyleId.CodeFlow);
                var wrap = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(i == 0 ? 0 : 14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                var frame = new Border { BorderBrush = ColorBrush(94, 234, 212, 95), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = hosts[i] };
                wrap.Children.Add(frame);
                wrap.Children.Add(new TextBlock { Text = tags[i], Foreground = ColorBrush(190, 200, 220), FontSize = 13, Margin = new Thickness(2, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Center });
                row.Children.Add(wrap);
            }
            root.Children.Add(row);
            root.Children.Add(MakeLabelPill("Mixed Display Topology · CompanionDisplay (CodeFlow)", Color.FromRgb(120, 240, 220), HorizontalAlignment.Left, VerticalAlignment.Top, new Thickness(28, 24, 0, 0)));
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));

            var hiRes = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            var gifRtb = new RenderTargetBitmap(gw, gh, 96, 96, PixelFormats.Pbgra32);
            var downDv = new DrawingVisual();
            var brush = new VisualBrush(root) { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(downDv, BitmapScalingMode.HighQuality);

            Action<double, bool> renderAt = delegate(double t, bool seek)
            {
                var af = Phase976BaselineCapture.MakeBaselineAudio(t);
                for (int i = 0; i < 3; i++)
                {
                    double effT;
                    hosts[i].SetChoreographyState(DualPerspective.EvaluateChoreography(topo.ActiveViewports[i], topo, cfg, lines, LyricTimingKind.WordTimed, t, af.Energy, false, out effT));
                    hosts[i].Sync(lines, LyricTimingKind.WordTimed, effT, af.Energy, false, af, cfg, cover, "Mixed IDE", "Ahenk", true, seek, 1);
                }
                root.UpdateLayout();
            };

            renderAt(startOffset + durationSec * 0.5, true);
            using (var dc = downDv.RenderOpen()) dc.DrawRectangle(brush, null, new Rect(0, 0, gw, gh));
            gifRtb.Clear(); gifRtb.Render(downDv);
            BitmapPalette palette;
            byte[] lut32k;
            BuildAdaptivePaletteAndLut(gifRtb, out palette, out lut32k);

            int fStart = (int)(totalFrames * 0.12);
            int fMid = (int)(totalFrames * 0.50);
            int fEnd = (int)(totalFrames * 0.88);
            var frames = new List<BitmapSource>(totalFrames);
            for (int f = 0; f < totalFrames; f++)
            {
                renderAt(startOffset + (f / fps), f == 0);
                if (f == fStart || f == fMid || f == fEnd)
                {
                    hiRes.Clear(); hiRes.Render(root);
                    SavePng(hiRes, Path.Combine(dir, f == fStart ? "start.png" : (f == fMid ? "mid.png" : "end.png")));
                }
                using (var dc = downDv.RenderOpen()) dc.DrawRectangle(brush, null, new Rect(0, 0, gw, gh));
                gifRtb.Clear(); gifRtb.Render(downDv);
                frames.Add(Quantize(gifRtb, palette, lut32k));
            }
            string gifPath = Path.Combine(dir, "preview.gif");
            GifAnimationWriter.WriteAnimatedGif(gifPath, frames, fps);
            frames.Clear();
            Console.WriteLine(string.Format("  HOTFIX_P977|{0}|gif={1}x{2}@{3:F0}fps|frames={4}|gifBytes={5}",
                Path.GetFileName(dir), gw, gh, fps, totalFrames, new FileInfo(gifPath).Length));
        }

        static void ExportFullCinematic62s(string root, string name, List<Line> lines, ImageSource cover)
        {
            string dir = Path.Combine(root, name);
            Directory.CreateDirectory(dir);

            const int w = 1920, h = 1080;
            const int gw = 960, gh = 540;
            const double totalSec = 62.0;

            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.CodeFlow);
            var grid = new Grid { Width = w, Height = h, Background = Brushes.Black };
            grid.Children.Add(host);
            grid.Measure(new Size(w, h));
            grid.Arrange(new Rect(0, 0, w, h));

            var cfg = new LightSettings
            {
                LyricStyle = "CodeFlow",
                CodeFlowExperience = "AutomaticDirector",
                CodeFlowTheme = "AlbumAdaptive",
                CodeFlowCursorTheme = "RosePink",
                CodeFlowStoryEnabled = true,
                CodeFlowStoryFrequency = "High",
                CodeFlowChorusIntelligence = true,
                CodeFlowShowOriginalLyrics = true
            };

            var hiRes = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            var gifRtb = new RenderTargetBitmap(gw, gh, 96, 96, PixelFormats.Pbgra32);
            var downDv = new DrawingVisual();
            var brush = new VisualBrush(grid) { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(downDv, BitmapScalingMode.HighQuality);

            // Build adaptive palette from representative mid-track frame
            double palTime = 23.8;
            var palAf = Phase976BaselineCapture.MakeBaselineAudio(palTime);
            host.Sync(lines, LyricTimingKind.WordTimed, palTime, palAf.Energy, false, palAf, cfg, cover, "Gece ve Kod", "Ahenk", true, false, 1);
            grid.UpdateLayout();
            using (var dc = downDv.RenderOpen()) dc.DrawRectangle(brush, null, new Rect(0, 0, gw, gh));
            gifRtb.Clear(); gifRtb.Render(downDv);
            BitmapPalette palette;
            byte[] lut32k;
            BuildAdaptivePaletteAndLut(gifRtb, out palette, out lut32k);

            // 8 chapter keyframes @ 1920x1080
            double[] chTimes = { 2.5, 10.2, 18.0, 24.0, 32.2, 43.2, 50.5, 58.2 };
            string[] chNames =
            {
                "ch01_00_05s.png",
                "ch02_05_15s.png",
                "ch03_15_22s.png",
                "ch04_22_30s.png",
                "ch05_30_40s.png",
                "ch06_40_48s.png",
                "ch07_48_54s.png",
                "ch08_54_62s.png"
            };
            for (int c = 0; c < chTimes.Length; c++)
            {
                var af = Phase976BaselineCapture.MakeBaselineAudio(chTimes[c]);
                host.Sync(lines, LyricTimingKind.WordTimed, chTimes[c], af.Energy, false, af, cfg, cover, "Gece ve Kod", "Ahenk", true, false, 1);
                grid.UpdateLayout();
                hiRes.Clear(); hiRes.Render(grid);
                SavePng(hiRes, Path.Combine(dir, chNames[c]));
            }

            // 3 chapter GIFs @ 960x540 15fps
            double[] chStart = { 0.0, 20.0, 40.0 };
            double[] chEnd = { 20.0, 40.0, 62.0 };
            string[] chGifs = { "chapter1_00_20s.gif", "chapter2_20_40s.gif", "chapter3_40_62s.gif" };
            for (int ci = 0; ci < 3; ci++)
            {
                double fps = 15.0;
                int count = (int)Math.Round((chEnd[ci] - chStart[ci]) * fps);
                var frames = new List<BitmapSource>(count);
                for (int f = 0; f < count; f++)
                {
                    double t = chStart[ci] + (f / fps);
                    var af = Phase976BaselineCapture.MakeBaselineAudio(t);
                    host.Sync(lines, LyricTimingKind.WordTimed, t, af.Energy, false, af, cfg, cover, "Gece ve Kod", "Ahenk", true, false, 1);
                    grid.UpdateLayout();
                    using (var dc = downDv.RenderOpen()) dc.DrawRectangle(brush, null, new Rect(0, 0, gw, gh));
                    gifRtb.Clear(); gifRtb.Render(downDv);
                    frames.Add(Quantize(gifRtb, palette, lut32k));
                }
                GifAnimationWriter.WriteAnimatedGif(Path.Combine(dir, chGifs[ci]), frames, fps);
                frames.Clear();
            }

            // Full 62s continuous preview.gif @ 960x540 10fps
            double fullFps = 10.0;
            int fullCount = (int)Math.Round(totalSec * fullFps);
            var fullFrames = new List<BitmapSource>(fullCount);
            for (int f = 0; f < fullCount; f++)
            {
                double t = f / fullFps;
                var af = Phase976BaselineCapture.MakeBaselineAudio(t);
                host.Sync(lines, LyricTimingKind.WordTimed, t, af.Energy, false, af, cfg, cover, "Gece ve Kod", "Ahenk", true, false, 1);
                grid.UpdateLayout();
                using (var dc = downDv.RenderOpen()) dc.DrawRectangle(brush, null, new Rect(0, 0, gw, gh));
                gifRtb.Clear(); gifRtb.Render(downDv);
                fullFrames.Add(Quantize(gifRtb, palette, lut32k));
            }
            string fullGifPath = Path.Combine(dir, "preview.gif");
            GifAnimationWriter.WriteAnimatedGif(fullGifPath, fullFrames, fullFps);
            fullFrames.Clear();

            Console.WriteLine(string.Format("  SCENE_P977|{0}|res={1}x{2}|duration=62s|chapters=8+3gifs|previewBytes={3}",
                name, w, h, new FileInfo(fullGifPath).Length));
        }

        static void ExportWithAdaptivePalette(
            string dir,
            Grid root,
            int w,
            int h,
            int gw,
            int gh,
            double fps,
            int totalFrames,
            bool exportSeq8,
            Action<int, double> step)
        {
            Directory.CreateDirectory(dir);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));

            var hiRes = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            var gifRtb = new RenderTargetBitmap(gw, gh, 96, 96, PixelFormats.Pbgra32);
            var downDv = new DrawingVisual();
            var brush = new VisualBrush(root) { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(downDv, BitmapScalingMode.HighQuality);

            int fStart = Math.Min(totalFrames - 1, (int)(totalFrames * 0.12));
            int fMid = Math.Min(totalFrames - 1, (int)(totalFrames * 0.50));
            int fEnd = Math.Min(totalFrames - 1, (int)(totalFrames * 0.88));

            // Compute per-scene adaptive 256-color palette once from representative mid frame
            step(fMid, fMid / fps);
            root.UpdateLayout();
            using (var dc = downDv.RenderOpen()) dc.DrawRectangle(brush, null, new Rect(0, 0, gw, gh));
            gifRtb.Clear(); gifRtb.Render(downDv);
            BitmapPalette palette;
            byte[] lut32k;
            BuildAdaptivePaletteAndLut(gifRtb, out palette, out lut32k);

            var seqIndices = new int[8];
            if (exportSeq8)
            {
                for (int si = 0; si < 8; si++)
                    seqIndices[si] = Math.Min(totalFrames - 1, (int)Math.Round((totalFrames - 1) * (si / 7.0)));
            }

            var frames = new List<BitmapSource>(totalFrames);
            for (int f = 0; f < totalFrames; f++)
            {
                step(f, f / fps);
                root.UpdateLayout();

                bool isKey = (f == fStart || f == fMid || f == fEnd);
                bool isSeq = false;
                int seqNum = -1;
                if (exportSeq8)
                {
                    for (int si = 0; si < 8; si++)
                    {
                        if (seqIndices[si] == f)
                        {
                            isSeq = true;
                            seqNum = si;
                            break;
                        }
                    }
                }

                if (isKey || isSeq)
                {
                    hiRes.Clear();
                    hiRes.Render(root);
                    if (f == fStart) SavePng(hiRes, Path.Combine(dir, "start.png"));
                    if (f == fMid) SavePng(hiRes, Path.Combine(dir, "mid.png"));
                    if (f == fEnd) SavePng(hiRes, Path.Combine(dir, "end.png"));
                    if (isSeq) SavePng(hiRes, Path.Combine(dir, string.Format("seq_{0:00}.png", seqNum)));
                }

                using (var dc = downDv.RenderOpen()) dc.DrawRectangle(brush, null, new Rect(0, 0, gw, gh));
                gifRtb.Clear();
                gifRtb.Render(downDv);
                frames.Add(Quantize(gifRtb, palette, lut32k));
            }

            string gifPath = Path.Combine(dir, "preview.gif");
            GifAnimationWriter.WriteAnimatedGif(gifPath, frames, fps);
            frames.Clear();

            Console.WriteLine(string.Format("  SCENE_P977|{0}|res={1}x{2}|gif={3}x{4}@{5:F0}fps|frames={6}|gifBytes={7}",
                Path.GetFileName(dir), w, h, gw, gh, fps, totalFrames, new FileInfo(gifPath).Length));
        }

        static void BuildAdaptivePaletteAndLut(RenderTargetBitmap rtb, out BitmapPalette palette, out byte[] lut32k)
        {
            int w = rtb.PixelWidth;
            int h = rtb.PixelHeight;
            int stride = w * 4;
            byte[] px = new byte[stride * h];
            rtb.CopyPixels(px, stride, 0);
            var snap = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, stride);
            snap.Freeze();
            palette = new BitmapPalette(snap, 256);

            var colors = palette.Colors;
            int count = colors.Count;
            byte[] pr = new byte[count];
            byte[] pg = new byte[count];
            byte[] pb = new byte[count];
            for (int i = 0; i < count; i++)
            {
                pr[i] = colors[i].R;
                pg[i] = colors[i].G;
                pb[i] = colors[i].B;
            }

            lut32k = new byte[32768];
            for (int r5 = 0; r5 < 32; r5++)
            {
                int r = (r5 << 3) | (r5 >> 2);
                int rOff = r5 << 10;
                for (int g5 = 0; g5 < 32; g5++)
                {
                    int g = (g5 << 3) | (g5 >> 2);
                    int gOff = rOff | (g5 << 5);
                    for (int b5 = 0; b5 < 32; b5++)
                    {
                        int b = (b5 << 3) | (b5 >> 2);
                        int bestIdx = 0;
                        int bestDist = int.MaxValue;
                        for (int ci = 0; ci < count; ci++)
                        {
                            int dr = r - pr[ci];
                            int dg = g - pg[ci];
                            int db = b - pb[ci];
                            int d = dr * dr + dg * dg + db * db;
                            if (d < bestDist)
                            {
                                bestDist = d;
                                bestIdx = ci;
                                if (d == 0) break;
                            }
                        }
                        lut32k[gOff | b5] = (byte)bestIdx;
                    }
                }
            }
        }

        static BitmapSource Quantize(RenderTargetBitmap rtb, BitmapPalette palette, byte[] lut32k)
        {
            int w = rtb.PixelWidth;
            int h = rtb.PixelHeight;
            int stride = w * 4;
            byte[] px = new byte[stride * h];
            rtb.CopyPixels(px, stride, 0);
            byte[] indexed = new byte[w * h];
            int p = 0;
            for (int i = 0; i < px.Length; i += 4)
            {
                int b5 = px[i] >> 3;
                int g5 = px[i + 1] >> 3;
                int r5 = px[i + 2] >> 3;
                indexed[p++] = lut32k[(r5 << 10) | (g5 << 5) | b5];
            }
            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Indexed8, palette, indexed, w);
            bmp.Freeze();
            return bmp;
        }

        static Border MakeLabelPill(string text, Color fg, HorizontalAlignment hAlign, VerticalAlignment vAlign, Thickness margin)
        {
            var b = new Border
            {
                Background = ColorBrush(10, 12, 18, 200),
                BorderBrush = ColorBrush(fg.R, fg.G, fg.B, 110),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = margin,
                HorizontalAlignment = hAlign,
                VerticalAlignment = vAlign
            };
            b.Child = new TextBlock
            {
                Text = text,
                Foreground = ColorBrush(fg.R, fg.G, fg.B, 240),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold
            };
            return b;
        }

        static SolidColorBrush ColorBrush(byte r, byte g, byte b, byte a = 255)
        {
            var br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            br.Freeze();
            return br;
        }

        static ImageSource MakeCover(Color bg, Color a, Color b)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(bg, a, 45), null, new Rect(0, 0, 256, 256));
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(145, b.R, b.G, b.B)), null, new Point(150, 110), 76, 76);
            }
            var rtb = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static void SavePng(BitmapSource bmp, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(path)) enc.Save(fs);
        }
    }
}
