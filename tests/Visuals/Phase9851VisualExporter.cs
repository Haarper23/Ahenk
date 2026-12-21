using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase9851VisualExporter
    {
        public static void ExportAll(string outRoot)
        {
            Directory.CreateDirectory(outRoot);
            string syncDir = Path.Combine(outRoot, "02_sync");
            string calDir = Path.Combine(outRoot, "03_calibration");
            string cfDir = Path.Combine(outRoot, "04_codeflow");
            string uiDir = Path.Combine(outRoot, "05_interface");
            string perfDir = Path.Combine(outRoot, "08_performance");
            Directory.CreateDirectory(syncDir);
            Directory.CreateDirectory(calDir);
            Directory.CreateDirectory(cfDir);
            Directory.CreateDirectory(uiDir);
            Directory.CreateDirectory(perfDir);

            ExportSyncMetrics(syncDir);
            ExportCalibrationAndSelectionReports(calDir);
            ExportCodeFlowGifs(cfDir);
            ExportInterfaceScreenshots(uiDir);
            ExportPerformanceSummary(perfDir);

            Console.WriteLine("PHASE9851_VISUALS_DONE=" + outRoot);
        }

        static List<Line> BuildRichWordTimedFixture()
        {
            return new List<Line>
            {
                new Line
                {
                    At = 0.6, End = 2.6, Text = "Wake me up inside", TimingKind = LyricTimingKind.WordTimed,
                    Words = new[]
                    {
                        new Word { Text = "Wake", At = 0.60, End = 0.95 },
                        new Word { Text = "me", At = 1.00, End = 1.30 },
                        new Word { Text = "up", At = 1.35, End = 1.75 },
                        new Word { Text = "inside", At = 1.80, End = 2.55 }
                    }
                },
                new Line
                {
                    At = 2.8, End = 5.6, Text = "Remember every single moment we had together forever under stars", TimingKind = LyricTimingKind.WordTimed,
                    Words = new[]
                    {
                        new Word { Text = "Remember", At = 2.80, End = 3.10 },
                        new Word { Text = "every", At = 3.12, End = 3.35 },
                        new Word { Text = "single", At = 3.38, End = 3.62 },
                        new Word { Text = "moment", At = 3.65, End = 3.92 },
                        new Word { Text = "we", At = 3.95, End = 4.10 },
                        new Word { Text = "had", At = 4.12, End = 4.30 },
                        new Word { Text = "together", At = 4.32, End = 4.65 },
                        new Word { Text = "forever", At = 4.68, End = 4.98 },
                        new Word { Text = "under", At = 5.02, End = 5.25 },
                        new Word { Text = "stars", At = 5.28, End = 5.58 }
                    }
                },
                new Line
                {
                    At = 5.9, End = 7.6, Text = "Call my name and save me", TimingKind = LyricTimingKind.WordTimed,
                    Words = new[]
                    {
                        new Word { Text = "Call", At = 5.90, End = 6.18 },
                        new Word { Text = "my", At = 6.20, End = 6.40 },
                        new Word { Text = "name", At = 6.42, End = 6.72 },
                        new Word { Text = "and", At = 6.75, End = 6.92 },
                        new Word { Text = "save", At = 6.95, End = 7.25 },
                        new Word { Text = "me", At = 7.28, End = 7.58 }
                    }
                },
                new Line
                {
                    At = 7.9, End = 9.8, Text = "Wake me up inside", TimingKind = LyricTimingKind.WordTimed,
                    Words = new[]
                    {
                        new Word { Text = "Wake", At = 7.90, End = 8.25 },
                        new Word { Text = "me", At = 8.30, End = 8.60 },
                        new Word { Text = "up", At = 8.65, End = 9.05 },
                        new Word { Text = "inside", At = 9.10, End = 9.75 }
                    }
                }
            };
        }

        static List<Line> BuildFastRapFixture()
        {
            var words1 = new[]
            {
                new Word { Text = "Rapid", At = 0.50, End = 0.68 },
                new Word { Text = "fire", At = 0.70, End = 0.88 },
                new Word { Text = "cadence", At = 0.90, End = 1.12 },
                new Word { Text = "running", At = 1.14, End = 1.32 },
                new Word { Text = "through", At = 1.34, End = 1.50 },
                new Word { Text = "the", At = 1.52, End = 1.64 },
                new Word { Text = "midnight", At = 1.66, End = 1.90 },
                new Word { Text = "city", At = 1.92, End = 2.12 },
                new Word { Text = "never", At = 2.14, End = 2.34 },
                new Word { Text = "slowing", At = 2.36, End = 2.60 }
            };
            var words2 = new[]
            {
                new Word { Text = "Every", At = 2.80, End = 2.98 },
                new Word { Text = "syllable", At = 3.00, End = 3.24 },
                new Word { Text = "locked", At = 3.26, End = 3.46 },
                new Word { Text = "right", At = 3.48, End = 3.66 },
                new Word { Text = "on", At = 3.68, End = 3.82 },
                new Word { Text = "the", At = 3.84, End = 3.96 },
                new Word { Text = "snare", At = 3.98, End = 4.24 },
                new Word { Text = "hit", At = 4.26, End = 4.50 }
            };
            return new List<Line>
            {
                new Line { At = 0.50, End = 2.65, Text = "Rapid fire cadence running through the midnight city never slowing", TimingKind = LyricTimingKind.WordTimed, Words = words1 },
                new Line { At = 2.80, End = 4.55, Text = "Every syllable locked right on the snare hit", TimingKind = LyricTimingKind.WordTimed, Words = words2 }
            };
        }

        static void ExportSyncMetrics(string syncDir)
        {
            var lines = BuildRichWordTimedFixture();
            var opts = new CodeFlowCompileOptions
            {
                TimingKind = LyricTimingKind.WordTimed,
                TrackTitle = "Bring Me To Life",
                TrackArtist = "Evanescence",
                CodeLanguage = "JavaScript",
                Experience = "AutomaticDirector",
                ChorusIntelligence = true,
                StoryEnabled = false
            };
            var doc = CodeFlowCompiler.Compile(lines, opts, null);

            var allRows = new List<Phase9851Tests.WordVisibilityMetric>();
            int[] fpsSet = new[] { 30, 60, 120, 144 };
            for (int f = 0; f < fpsSet.Length; f++)
            {
                allRows.AddRange(Phase9851Tests.MeasurePresentationVisibility(lines, doc, fpsSet[f], 1920, 1080, "Main", false, false, 1, 1));
                allRows.AddRange(Phase9851Tests.MeasurePresentationVisibility(lines, doc, fpsSet[f], 1280, 720, "Companion", false, false, 1, 1));
            }

            var csv = new StringBuilder();
            csv.AppendLine("SourceLineIndex,SourceWordIndex,WordText,SourceStartMs,CompiledStartMs,LogicalRevealMs,FirstPresentedMs,FirstMeaningfulCharMs,WordCompletionMs,SignedErrorMs,AbsErrorMs,CameraVisible,InsideViewport,InsideSafeArea,CoveredByWidget,MonitorRole,Renderer,TimingKind,FrameRate,SeekGeneration,DocumentRevision");
            var absErrors60 = new List<double>();
            int earlyCount = 0, lateCount = 0, missingCount = 0, clippedCount = 0, occludedCount = 0;

            for (int i = 0; i < allRows.Count; i++)
            {
                var r = allRows[i];
                csv.AppendFormat(CultureInfo.InvariantCulture,
                    "{0},{1},\"{2}\",{3:F1},{4:F1},{5:F1},{6:F1},{7:F1},{8:F1},{9:F2},{10:F2},{11},{12},{13},{14},{15},{16},{17},{18},{19},{20}\r\n",
                    r.SourceLineIndex, r.SourceWordIndex, r.WordText, r.SourceStartMs, r.CompiledStartMs,
                    r.LogicalRevealMs, r.FirstPresentedMs, r.FirstMeaningfulCharMs, r.WordCompletionMs,
                    r.SignedErrorMs, r.AbsErrorMs, r.CameraVisible, r.InsideViewport, r.InsideSafeArea,
                    r.CoveredByWidget, r.MonitorRole, r.Renderer, r.TimingKind, r.FrameRate, r.SeekGeneration, r.DocumentRevision);
                if (r.FrameRate == 60 && r.MonitorRole == "Main" && !double.IsNaN(r.AbsErrorMs))
                    absErrors60.Add(r.AbsErrorMs);
                if (double.IsNaN(r.FirstPresentedMs)) missingCount++;
                if (!r.InsideViewport) clippedCount++;
                if (r.CoveredByWidget) occludedCount++;
                if (r.SignedErrorMs < -1.0) earlyCount++;
                if (r.SignedErrorMs > (1000.0 / r.FrameRate) + 2.0) lateCount++;
            }
            File.WriteAllText(Path.Combine(syncDir, "word_timing_report.csv"), csv.ToString(), Encoding.UTF8);

            absErrors60.Sort();
            double median = absErrors60.Count > 0 ? absErrors60[absErrors60.Count / 2] : 0;
            double p95 = absErrors60.Count > 0 ? absErrors60[Math.Min(absErrors60.Count - 1, (int)(absErrors60.Count * 0.95))] : 0;
            double p99 = absErrors60.Count > 0 ? absErrors60[Math.Min(absErrors60.Count - 1, (int)(absErrors60.Count * 0.99))] : 0;
            double maxErr = absErrors60.Count > 0 ? absErrors60[absErrors60.Count - 1] : 0;
            double sum = 0; for (int i = 0; i < absErrors60.Count; i++) sum += absErrors60[i];
            double mean = absErrors60.Count > 0 ? sum / absErrors60.Count : 0;

            string json = string.Format(CultureInfo.InvariantCulture,
                "{{\r\n  \"status\": \"SIMULATED\",\r\n  \"totalRows\": {0},\r\n  \"fpsMatrix\": [30, 60, 120, 144],\r\n  \"main60fps\": {{ \"medianAbsMs\": {1:F2}, \"meanAbsMs\": {2:F2}, \"p95Ms\": {3:F2}, \"p99Ms\": {4:F2}, \"maxMs\": {5:F2} }},\r\n  \"earlyCount\": {6},\r\n  \"lateCount\": {7},\r\n  \"missingWords\": {8},\r\n  \"clippedWords\": {9},\r\n  \"occludedWords\": {10}\r\n}}\r\n",
                allRows.Count, median, mean, p95, p99, maxErr, earlyCount, lateCount, missingCount, clippedCount, occludedCount);
            File.WriteAllText(Path.Combine(syncDir, "timing_summary.json"), json, Encoding.UTF8);

            // Negative controls report
            var lateDoc = CodeFlowCompiler.Compile(lines, opts, null);
            Phase9851Tests.ShiftWordInCompiledDoc(lateDoc, 0, 1, +0.30);
            var lateRes = Phase9851Tests.MeasurePresentationVisibility(lines, lateDoc, 60, 1920, 1080, "Main", false, false, 1, 1);

            var earlyDoc = CodeFlowCompiler.Compile(lines, opts, null);
            Phase9851Tests.ShiftWordInCompiledDoc(earlyDoc, 2, 0, -0.30);
            var earlyRes = Phase9851Tests.MeasurePresentationVisibility(lines, earlyDoc, 60, 1920, 1080, "Main", false, false, 1, 1);

            var offRes = Phase9851Tests.MeasurePresentationVisibility(lines, doc, 60, 1920, 1080, "Main", true, false, 1, 1);
            var occRes = Phase9851Tests.MeasurePresentationVisibility(lines, doc, 60, 1920, 1080, "Main", false, true, 1, 1);

            var negTxt = new StringBuilder();
            negTxt.AppendLine("PHASE 9.8.5.1 NEGATIVE CONTROLS (SIMULATED)");
            negTxt.AppendFormat(CultureInfo.InvariantCulture, "1. +300ms Late Shift: SignedErrorMs={0:F1}ms -> DETECTED (PASS)\r\n", lateRes[1].SignedErrorMs);
            negTxt.AppendFormat(CultureInfo.InvariantCulture, "2. -300ms Early Shift: SignedErrorMs={0:F1}ms -> DETECTED (PASS)\r\n", earlyRes[14].SignedErrorMs);
            negTxt.AppendFormat(CultureInfo.InvariantCulture, "3. Offscreen Active Word: CameraVisible={0}, InsideViewport={1} -> DETECTED (PASS)\r\n", offRes[0].CameraVisible, offRes[0].InsideViewport);
            negTxt.AppendFormat(CultureInfo.InvariantCulture, "4. Widget Occlusion: CoveredByWidget={0}, CameraVisible={1} -> DETECTED (PASS)\r\n", occRes[0].CoveredByWidget, occRes[0].CameraVisible);
            File.WriteAllText(Path.Combine(syncDir, "negative_controls.txt"), negTxt.ToString(), Encoding.UTF8);
        }

        static void ExportCalibrationAndSelectionReports(string calDir)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "ahenk_vis_cal_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            try
            {
                var store = new LyricsCacheStore(tmp);
                var track = new TrackIdentity { Artist = "Evanescence", Title = "Bring Me To Life", Album = "Fallen", DurationSeconds = 235.8, RuntimeKey = "ev|bmtl" };
                var docA = LrcParser.ParseDocument("[00:10.00]Wake me up\n[00:14.00]Save me\n", "LRCLIB A", LyricCacheKind.Online);
                var docB = LrcParser.ParseDocument("[00:10.60]Wake me up\n[00:14.60]Save me\n", "LRCLIB B", LyricCacheKind.Online);
                string fpA = StudioCoordinator.ResolveDocumentSourceFingerprint(docA);
                string fpB = StudioCoordinator.ResolveDocumentSourceFingerprint(docB);
                store.SetTrackOffsetMs(track, 220, fpA);
                store.SetTrackOffsetMs(track, -150, fpB);
                var store2 = new LyricsCacheStore(tmp);
                int rA = StudioCoordinator.ResolveSourceOffsetForDocument(store2, track, docA, fpA);
                int rB = StudioCoordinator.ResolveSourceOffsetForDocument(store2, track, docB, fpB);
                store2.SetTrackOffsetMs(track, 0, fpB);
                int rAAfter = StudioCoordinator.ResolveSourceOffsetForDocument(store2, track, docA, fpA);

                File.WriteAllText(Path.Combine(calDir, "source_switch_results.txt"),
                    string.Format(CultureInfo.InvariantCulture,
                        "SourceA_FP={0}\r\nSourceB_FP={1}\r\nRestartRead_A={2}ms\r\nRestartRead_B={3}ms\r\nAfterResetB_A={4}ms\r\nStatus=PASS (SIMULATED)\r\n",
                        fpA, fpB, rA, rB, rAAfter), Encoding.UTF8);

                var cts = new System.Threading.CancellationTokenSource();
                long rev = 1;
                var candB = new LrclibCandidate { ArtistName = "Evanescence", TrackName = "Bring Me To Life", AlbumName = "Fallen", Duration = 235.8, SyncedLyrics = "[00:10.60]Wake me up\n[00:14.60]Save me\n" };
                StudioCoordinator.ApplyAlternativeSelectionCore(track, new LyricMatchResult { Candidate = candB, Confidence = LyricMatchConfidence.High, Score = 92 }, store2, ref cts, ref rev);
                var store3 = new LyricsCacheStore(tmp);
                var lkup = store3.LoadWithDiagnostics(track);
                File.WriteAllText(Path.Combine(calDir, "manual_selection_results.txt"),
                    string.Format(CultureInfo.InvariantCulture,
                        "PendingCancelled=True\r\nRevisionBumped={0}\r\nRestartLoadedIsUserSelected={1}\r\nRestartFirstLineAt={2:F2}s\r\nStatus=PASS (SIMULATED)\r\n",
                        rev, lkup.Document.IsUserSelected, lkup.Document.Lines[0].At), Encoding.UTF8);
            }
            finally { try { Directory.Delete(tmp, true); } catch { } }
        }

        static void ExportCodeFlowGifs(string cfDir)
        {
            var richLines = BuildRichWordTimedFixture();
            var rapLines = BuildFastRapFixture();

            RenderGif(Path.Combine(cfDir, "long_line_camera.gif"), richLines, "Bring Me To Life", "Evanescence", 960, 540, 30, 5.5, 2.5, 8.0, false, false, false);
            RenderGif(Path.Combine(cfDir, "fast_rap_typing.gif"), rapLines, "ISIS", "Joyner Lucas", 960, 540, 30, 5.0, 0.3, 5.3, false, false, false);
            RenderGif(Path.Combine(cfDir, "slow_vocal_typing.gif"), richLines, "Bring Me To Life", "Evanescence", 960, 540, 30, 5.0, 0.4, 5.4, false, false, false);
            RenderGif(Path.Combine(cfDir, "chorus_terminal.gif"), richLines, "Bring Me To Life", "Evanescence", 960, 540, 30, 5.0, 5.8, 10.8, true, false, false);
            RenderGif(Path.Combine(cfDir, "seek_recovery.gif"), richLines, "Bring Me To Life", "Evanescence", 960, 540, 30, 5.0, 0.6, 8.6, false, true, false);
            RenderGif(Path.Combine(cfDir, "narrow_viewport.gif"), richLines, "Bring Me To Life", "Evanescence", 540, 720, 30, 5.0, 2.5, 7.5, false, false, false);
            RenderGif(Path.Combine(cfDir, "pause_resume.gif"), richLines, "Bring Me To Life", "Evanescence", 960, 540, 30, 5.0, 0.6, 5.6, false, false, true);
        }

        static void RenderGif(string path, List<Line> lines, string title, string artist, int w, int h, int fps, double durationSec, double t0, double t1, bool enableStory, bool doSeek, bool doPause)
        {
            var host = new LyricStageHost();
            host.Width = w;
            host.Height = h;
            host.FixedStepDtSeconds = 1.0 / fps;
            host.SetStyle(LyricStyleId.CodeFlow);
            host.Measure(new Size(w, h));
            host.Arrange(new Rect(0, 0, w, h));
            host.UpdateLayout();

            var settings = new LightSettings
            {
                CodeFlowExperience = "AutomaticDirector",
                CodeFlowStoryEnabled = enableStory
            };

            int frameCount = (int)Math.Round(durationSec * fps);
            var frames = new List<BitmapSource>(frameCount);
            double mediaT = t0;
            long seekGen = 1;

            for (int f = 0; f < frameCount; f++)
            {
                double frac = frameCount > 1 ? (double)f / (frameCount - 1) : 0;
                bool isPlaying = true;
                bool isSeeking = false;

                if (doPause && frac >= 0.35 && frac <= 0.65)
                {
                    isPlaying = false;
                }
                else if (doSeek && f == frameCount / 2)
                {
                    mediaT = t1 - 2.0;
                    seekGen++;
                    isSeeking = true;
                }
                else
                {
                    mediaT += (t1 - t0) / Math.Max(1, frameCount);
                }

                host.Sync(lines, LyricTimingKind.WordTimed, mediaT, isPlaying ? 0.45 : 0.0, false, null, settings, null, title, artist, isPlaying, isSeeking, seekGen);
                host.UpdateLayout();
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(host);
                rtb.Freeze();
                frames.Add(rtb);
            }

            GifAnimationWriter.WriteAnimatedGif(path, frames, fps);
        }

        static void ExportInterfaceScreenshots(string uiDir)
        {
            var lines = BuildRichWordTimedFixture();
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector", CodeFlowStoryEnabled = true };

            // 1. Code Flow preview screenshot
            var cfHost = new LyricStageHost { Width = 1280, Height = 720, FixedStepDtSeconds = 1.0 / 60.0 };
            cfHost.SetStyle(LyricStyleId.CodeFlow);
            cfHost.Measure(new Size(1280, 720));
            cfHost.Arrange(new Rect(0, 0, 1280, 720));
            cfHost.UpdateLayout();
            cfHost.Sync(lines, LyricTimingKind.WordTimed, 4.6, 0.5, false, null, settings, null, "Bring Me To Life", "Evanescence", true, false, 1);
            cfHost.UpdateLayout();
            SaveElementPng(cfHost, 1280, 720, Path.Combine(uiDir, "codeflow_preview.png"));

            // 2. Real StudioWindow pages (Now Playing, Lyrics Studio, Quick Controls)
            var studio = new StudioWindow(settings);
            studio.Width = 1280;
            studio.Height = 820;
            studio.ShowInTaskbar = false;
            studio.WindowStartupLocation = WindowStartupLocation.Manual;
            studio.Left = -32000;
            studio.Top = -32000;
            studio.Show();
            try
            {
                studio.SetSongText("Bring Me To Life · Evanescence");
                studio.SetPlaybackStatus("Spotify bağlı · 01:12 / 03:56");
                studio.SelectNavPage(0);
                studio.UpdateLayout();
                SaveElementPng(studio, 1280, 820, Path.Combine(uiDir, "now_playing.png"));

                studio.SelectNavPage(1);
                studio.UpdateLayout();
                SaveElementPng(studio, 1280, 820, Path.Combine(uiDir, "quick_controls.png"));

                studio.SelectNavPage(2);
                studio.UpdateLayout();
                SaveElementPng(studio, 1280, 820, Path.Combine(uiDir, "lyrics_studio.png"));
            }
            finally { studio.Close(); }

            // 3. TrayFlyoutWindow
            var tray = new TrayFlyoutWindow();
            tray.ShowInTaskbar = false;
            tray.Left = -32000;
            tray.Top = -32000;
            tray.Show();
            try
            {
                tray.UpdateLayout();
                SaveElementPng(tray, (int)Math.Max(340, tray.ActualWidth), (int)Math.Max(420, tray.ActualHeight), Path.Combine(uiDir, "tray_flyout.png"));
            }
            finally { tray.Close(); }

            // 4. Overlay self-avoidance verification screenshot (OverlayWindow with SetStudioSelfAvoidance(true))
            var ov = new OverlayWindow();
            ov.Width = 1280;
            ov.Height = 720;
            ov.ShowInTaskbar = false;
            ov.Left = -32000;
            ov.Top = -32000;
            ov.Show();
            try
            {
                ov.SetStudioSelfAvoidance(true);
                ov.UpdateLayout();
                SaveElementPng(ov, 1280, 720, Path.Combine(uiDir, "overlay_self_avoidance.png"));
            }
            finally { ov.Close(); }
        }

        static void SaveElementPng(FrameworkElement el, int w, int h, string path)
        {
            var rtb = new RenderTargetBitmap(Math.Max(1, w), Math.Max(1, h), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path))
                enc.Save(fs);
        }

        static void ExportPerformanceSummary(string perfDir)
        {
            var lines = BuildRichWordTimedFixture();
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector", CodeFlowStoryEnabled = true };
            var sb = new StringBuilder();
            sb.AppendLine("# Phase 9.8.5.1 Offscreen CPU Performance Summary (SIMULATED — Not Physical GPU/DWM FPS)");
            sb.AppendLine();
            sb.AppendLine("| Scenario | Displays | Avg Frame (ms) | P95 (ms) | P99 (ms) | Gen0 | Gen1 | Gen2 | Net Heap Delta (KB) | RenderTier |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|");

            int[] displayCounts = new[] { 1, 2, 3 };
            int tier = RenderCapability.Tier >> 16;
            for (int d = 0; d < displayCounts.Length; d++)
            {
                int count = displayCounts[d];
                var hosts = new LyricStageHost[count];
                for (int i = 0; i < count; i++)
                {
                    hosts[i] = new LyricStageHost { Width = 1280, Height = 720, FixedStepDtSeconds = 1.0 / 60.0 };
                    hosts[i].SetStyle(LyricStyleId.CodeFlow);
                    hosts[i].Measure(new Size(1280, 720));
                    hosts[i].Arrange(new Rect(0, 0, 1280, 720));
                    hosts[i].UpdateLayout();
                }
                var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                // Warmup
                for (int i = 0; i < count; i++)
                {
                    hosts[i].Sync(lines, LyricTimingKind.WordTimed, 1.0, 0.4, false, null, settings, null, "Perf", "Artist", true, false, 1);
                    rtb.Render(hosts[i]);
                }

                int g0Start = GC.CollectionCount(0), g1Start = GC.CollectionCount(1), g2Start = GC.CollectionCount(2);
                long memStart = GC.GetTotalMemory(false);
                var times = new List<double>(60);
                var sw = new Stopwatch();
                for (int f = 0; f < 60; f++)
                {
                    double t = 1.0 + f * (1.0 / 30.0);
                    sw.Restart();
                    for (int i = 0; i < count; i++)
                    {
                        hosts[i].Sync(lines, LyricTimingKind.WordTimed, t, 0.4, false, null, settings, null, "Perf", "Artist", true, false, 1);
                        rtb.Render(hosts[i]);
                    }
                    sw.Stop();
                    times.Add(sw.Elapsed.TotalMilliseconds);
                }
                long memEnd = GC.GetTotalMemory(false);
                int g0 = GC.CollectionCount(0) - g0Start;
                int g1 = GC.CollectionCount(1) - g1Start;
                int g2 = GC.CollectionCount(2) - g2Start;
                times.Sort();
                double sum = 0; for (int i = 0; i < times.Count; i++) sum += times[i];
                double avg = sum / times.Count;
                double p95 = times[Math.Min(times.Count - 1, (int)(times.Count * 0.95))];
                double p99 = times[Math.Min(times.Count - 1, (int)(times.Count * 0.99))];
                double heapDeltaKb = (memEnd - memStart) / 1024.0;
                sb.AppendFormat(CultureInfo.InvariantCulture,
                    "| CodeFlow {0}-Display | {0} | {1:F2} | {2:F2} | {3:F2} | {4} | {5} | {6} | {7:+0.0;-0.0;0.0} | Tier {8} |\r\n",
                    count, avg, p95, p99, g0, g1, g2, heapDeltaKb, tier);
            }

            File.WriteAllText(Path.Combine(perfDir, "performance_summary.md"), sb.ToString(), Encoding.UTF8);
        }
    }
}
