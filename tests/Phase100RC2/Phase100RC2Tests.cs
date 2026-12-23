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
using Ahenk.Services.Displays;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal sealed class RC2RunResults
    {
        public string RunId = "RC2-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
        public string TimestampUtc = DateTime.UtcNow.ToString("o");
        public string Version = AppVersionInfo.Version;
        public int RenderTier = RenderCapability.Tier >> 16;
        public double AmbientBeforeMs;
        public double AmbientAfterMs;
        public double RimBeforeMs;
        public double RimAfterMs;
        public double SingleMeanMs;
        public double DualMeanMs;
        public double TripleMeanMs;
        public double DisabledMeanMs;
        public long SustainedHeapDeltaKb;
        public int SustainedHandleDelta;
        public int ThreadDelta;
        public int CapturedExceptionCount;
        public readonly List<string> CapturedExceptionDetails = new List<string>();
        public string All19StylesMd = "";
        public string CodeFlowCharTimingMd = "";
        public string LongRunMd = "";
        public string DisabledLifecycleMd = "";
    }

    internal static class Phase100RC2Tests
    {
        public static DataDrivenReportCollector RunAllAndCollect(out RC2RunResults run)
        {
            run = new RC2RunResults();
            var col = new DataDrivenReportCollector();
            var currentRun = run;

            UnhandledExceptionEventHandler onUnhandled = delegate(object sender, UnhandledExceptionEventArgs e)
            {
                currentRun.CapturedExceptionCount++;
                currentRun.CapturedExceptionDetails.Add(e.ExceptionObject != null ? e.ExceptionObject.ToString() : "Unknown unhandled");
            };
            AppDomain.CurrentDomain.UnhandledException += onUnhandled;
            try
            {
                col.RecordCheck("RC2.VER.1", "technical", "Version is 10.1.0-preview.2", "10.1.0-preview.2", AppVersionInfo.Version, AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion);
                col.RecordCheck("RC2.VER.2", "technical", "PhaseTag is Phase 10.1 Album Cinema", "Phase 10.1 Album Cinema", AppVersionInfo.PhaseTag, AppVersionInfo.PhaseTag == TestVersionExpectations.CurrentPhaseTag);

                TestAll19StylesWordTimingAnd10MinDrift(col, run);
                TestCodeFlowCharacterTimingAndRapSeek(col, run);
                TestAutoMonitorRoleUiMatchesEngine(col);
                TestAmbientAndRimOptimizationsPreserveOutput(col, run);
                TestReal100DistinctArtworkStressAndLifecycle(col, run);
                RecordSpotify6TracksStatus(col);
            }
            catch (Exception ex)
            {
                run.CapturedExceptionCount++;
                run.CapturedExceptionDetails.Add(ex.ToString());
                throw;
            }
            finally
            {
                AppDomain.CurrentDomain.UnhandledException -= onUnhandled;
            }
            return col;
        }

        public static void RunAll()
        {
            RC2RunResults dummy;
            RunAllAndCollect(out dummy);
        }

        internal static BitmapSource CreateDistinctArtwork(int seed, int size)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                byte r1 = (byte)((seed * 53 + 40) % 220 + 20);
                byte g1 = (byte)((seed * 97 + 70) % 220 + 20);
                byte b1 = (byte)((seed * 131 + 110) % 220 + 20);
                byte r2 = (byte)((seed * 29 + 150) % 200 + 30);
                byte g2 = (byte)((seed * 71 + 30) % 200 + 30);
                byte b2 = (byte)((seed * 41 + 90) % 200 + 30);
                var bg = new LinearGradientBrush(Color.FromRgb(r1, g1, b1), Color.FromRgb(r2, g2, b2), (seed * 37) % 180);
                bg.Freeze();
                dc.DrawRectangle(bg, null, new Rect(0, 0, size, size));
                double cx = size * (0.25 + ((seed * 19) % 50) * 0.01);
                double cy = size * (0.25 + ((seed * 31) % 50) * 0.01);
                var orb = new SolidColorBrush(Color.FromArgb(180, b2, r1, g2));
                orb.Freeze();
                dc.DrawEllipse(orb, null, new Point(cx, cy), size * 0.24, size * 0.24);
            }
            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        // Section 6.4: ALL 19 styles tested across pre-line, word start -1ms, word start, mid, end, next line, pause, forward/back seek, and 10-min synthetic drift
        static void TestAll19StylesWordTimingAnd10MinDrift(DataDrivenReportCollector col, RC2RunResults run)
        {
            var lines = new List<Line>
            {
                new Line { At = 1.000, End = 4.000, Text = "Wake me up inside", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Wake", At = 1.000, End = 1.700 }, new Word { Text = "me", At = 1.750, End = 2.300 }, new Word { Text = "up", At = 2.350, End = 3.000 }, new Word { Text = "inside", At = 3.050, End = 3.950 } } },
                new Line { At = 4.500, End = 8.000, Text = "Call my name and save me", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Call", At = 4.500, End = 5.100 }, new Word { Text = "my", At = 5.150, End = 5.600 }, new Word { Text = "name", At = 5.650, End = 6.300 }, new Word { Text = "and", At = 6.350, End = 6.800 }, new Word { Text = "save", At = 6.850, End = 7.400 }, new Word { Text = "me", At = 7.450, End = 7.950 } } },
                new Line { At = 595.000, End = 599.500, Text = "Ten minute drift check final line", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Ten", At = 595.000, End = 596.000 }, new Word { Text = "minute", At = 596.100, End = 597.000 }, new Word { Text = "drift", At = 597.100, End = 598.000 }, new Word { Text = "check", At = 598.100, End = 599.400 } } }
            };
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
            var allStyles = LyricFrameContext.AllStyleIds;

            var sb = new StringBuilder();
            sb.AppendLine("# Phase 10.1 Album Cinema — All 19 Styles Word & Timeline Parity Matrix (RunId: " + run.RunId + ")");
            sb.AppendLine();
            sb.AppendLine("| Style | Pre (0.2s) | W1-1ms (1.749s) | W1 (1.76s) | Next (4.6s) | Seek Back (2.5s) | 10-Min (597.5s) | Status |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---|");

            int passedStyles = 0;
            for (int i = 0; i < allStyles.Length; i++)
            {
                var st = allStyles[i];
                var host = new LyricStageHost { Width = 640, Height = 360, FixedStepDtSeconds = 1.0 / 60.0 };
                host.SetStyle(st);
                host.Measure(new Size(640, 360)); host.Arrange(new Rect(0, 0, 640, 360));

                host.Sync(lines, LyricTimingKind.WordTimed, 0.200, 0.3, false, null, settings, null, "T", "A", true, false, 1);
                int preL = host.CurrentContext.ActiveLineIndex;

                host.Sync(lines, LyricTimingKind.WordTimed, 1.749, 0.3, false, null, settings, null, "T", "A", true, false, 1);
                int w1Pre = host.CurrentContext.ActiveWordIndex;

                host.Sync(lines, LyricTimingKind.WordTimed, 1.760, 0.3, false, null, settings, null, "T", "A", true, false, 1);
                int w1At = host.CurrentContext.ActiveWordIndex;

                host.Sync(lines, LyricTimingKind.WordTimed, 4.600, 0.3, false, null, settings, null, "T", "A", true, false, 1);
                int nextL = host.CurrentContext.ActiveLineIndex;

                // Backward seek
                host.Sync(lines, LyricTimingKind.WordTimed, 2.500, 0.3, false, null, settings, null, "T", "A", true, true, 2);
                int backL = host.CurrentContext.ActiveLineIndex;
                int backW = host.CurrentContext.ActiveWordIndex;

                // 10-minute synthetic timestamp (597.5s -> line 2, word 2 "drift")
                host.Sync(lines, LyricTimingKind.WordTimed, 597.500, 0.3, false, null, settings, null, "T", "A", true, true, 3);
                int driftL = host.CurrentContext.ActiveLineIndex;
                int driftW = host.CurrentContext.ActiveWordIndex;

                bool ok = preL == -1 && w1Pre == 0 && w1At == 1 && nextL == 1 && backL == 0 && backW == 2 && driftL == 2 && driftW == 2;
                if (ok) passedStyles++;
                sb.AppendFormat("| {0} | {1} | W{2} | W{3} | L{4} | L{5}/W{6} | L{7}/W{8} | **{9}** |\r\n",
                    st, preL, w1Pre, w1At, nextL, backL, backW, driftL, driftW, ok ? "PASS" : "FAIL");
            }
            run.All19StylesMd = sb.ToString();
            col.RecordCheck("RC2.SYNC.ALL19", "lyrics", "All 19 registered styles share exact word/line timing & 10-min drift=0",
                allStyles.Length + "/" + allStyles.Length, passedStyles + "/" + allStyles.Length, passedStyles == allStyles.Length);
        }

        // Section 6.3: Code Flow character timing, rap cadence (zero typing debt), pause freeze, seek snap
        static void TestCodeFlowCharacterTimingAndRapSeek(DataDrivenReportCollector col, RC2RunResults run)
        {
            var lines = new List<Line>
            {
                new Line { At = 1.0, End = 3.2, Text = "Fast rap cadence never builds typing debt here", TimingKind = LyricTimingKind.WordTimed, Words = new[]
                {
                    new Word { Text = "Fast", At = 1.00, End = 1.25 },
                    new Word { Text = "rap", At = 1.26, End = 1.50 },
                    new Word { Text = "cadence", At = 1.51, End = 1.85 },
                    new Word { Text = "never", At = 1.86, End = 2.15 },
                    new Word { Text = "builds", At = 2.16, End = 2.45 },
                    new Word { Text = "typing", At = 2.46, End = 2.75 },
                    new Word { Text = "debt", At = 2.76, End = 2.95 },
                    new Word { Text = "here", At = 2.96, End = 3.18 }
                }}
            };
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector", CodeFlowStoryEnabled = true };
            var host = new LyricStageHost { Width = 1280, Height = 720, FixedStepDtSeconds = 1.0 / 30.0 };
            host.SetStyle(LyricStyleId.CodeFlow);
            host.Measure(new Size(1280, 720)); host.Arrange(new Rect(0, 0, 1280, 720));
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);

            var doc = CodeFlowCompiler.GetOrCompile(lines, new CodeFlowCompileOptions
            {
                TrackTitle = "Rap",
                TrackArtist = "Art",
                TimingKind = LyricTimingKind.WordTimed,
                Experience = "AutomaticDirector",
                StoryEnabled = true
            });
            var typing = new CodeFlowTypingEngine();
            var typoOpt = new LyricTypographyOptions();

            double[] samples = new[] { 1.05, 1.60, 2.55, 3.10 };
            int[] chars = new int[samples.Length];
            bool allTelemetryPresent = true;
            for (int i = 0; i < samples.Length; i++)
            {
                host.Sync(lines, LyricTimingKind.WordTimed, samples[i], 0.4, false, null, settings, null, "Rap", "Art", true, false, 1);
                host.UpdateLayout(); rtb.Render(host);
                if (host.LastCodeFlowTelemetry == null) allTelemetryPresent = false;
                var frame = typing.Evaluate(doc, samples[i], true, false, false, typoOpt, 12, samples[i]);
                int totalVis = 0;
                if (frame != null && frame.VisibleLines != null)
                {
                    for (int k = 0; k < frame.VisibleLines.Count; k++)
                        totalVis += frame.VisibleLines[k].VisibleCharCount;
                }
                chars[i] = totalVis;
            }
            // Pause freeze check
            host.Sync(lines, LyricTimingKind.WordTimed, 2.55, 0.0, false, null, settings, null, "Rap", "Art", false, false, 1);
            host.UpdateLayout(); rtb.Render(host);
            var pf1 = typing.Evaluate(doc, 2.55, false, false, false, typoOpt, 12, 2.55);
            int paused1 = pf1 != null ? pf1.ActiveCharColumn : -1;
            host.Sync(lines, LyricTimingKind.WordTimed, 2.55, 0.0, false, null, settings, null, "Rap", "Art", false, false, 1);
            host.UpdateLayout(); rtb.Render(host);
            var pf2 = typing.Evaluate(doc, 2.55, false, false, false, typoOpt, 12, 2.85);
            int paused2 = pf2 != null ? pf2.ActiveCharColumn : -2;

            bool monotonic = allTelemetryPresent && chars[0] > 0 && chars[1] > chars[0] && chars[2] > chars[1] && chars[3] >= chars[2] && paused1 >= 0 && paused1 == paused2;
            col.RecordCheck("RC2.CF.CHAR_TIMING", "lyrics", "CodeFlow character count advances monotonically with rap playback & freezes on pause",
                "c0<c1<c2<=c3 & paused constant", string.Format("{0}<{1}<{2}<={3} & pause={4}/{5}", chars[0], chars[1], chars[2], chars[3], paused1, paused2), monotonic);

            var sb = new StringBuilder();
            sb.AppendLine("# Phase 10.1 Album Cinema — Code Flow Character Timing Validation (RunId: " + run.RunId + ")");
            sb.AppendLine();
            sb.AppendLine("| Playback Time | Active Word | Visible Typed Chars | Status |");
            sb.AppendLine("|---:|---|---:|---|");
            sb.AppendFormat("| 1.05 s | Fast | {0} | {1} |\r\n", chars[0], chars[0] > 0 ? "PASS" : "FAIL");
            sb.AppendFormat("| 1.60 s | cadence | {0} | {1} |\r\n", chars[1], chars[1] > chars[0] ? "PASS" : "FAIL");
            sb.AppendFormat("| 2.55 s | typing | {0} | {1} |\r\n", chars[2], chars[2] > chars[1] ? "PASS" : "FAIL");
            sb.AppendFormat("| 3.10 s | here | {0} | {1} |\r\n", chars[3], chars[3] >= chars[2] ? "PASS" : "FAIL");
            sb.AppendFormat("| Pause @ 2.55 s | typing | {0} -> {1} | {2} |\r\n", paused1, paused2, paused1 == paused2 ? "PASS" : "FAIL");
            run.CodeFlowCharTimingMd = sb.ToString();
        }

        // Section 7: Auto monitor role display in Tray MUST match real MultiDisplayCoordinator AssignedRole!
        static void TestAutoMonitorRoleUiMatchesEngine(DataDrivenReportCollector col)
        {
            var d1 = new DisplayDescriptor { DeviceId = @"\\.\DISP1", MonitorNumber = 1, IsPrimary = false, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(-1920, 0, 1920, 1080), PhysicalBounds = new Rect(-1920, 0, 1920, 1080) };
            var d2 = new DisplayDescriptor { DeviceId = @"\\.\DISP2", MonitorNumber = 2, IsPrimary = true, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(0, 0, 1920, 1080), PhysicalBounds = new Rect(0, 0, 1920, 1080) };
            var d3 = new DisplayDescriptor { DeviceId = @"\\.\DISP3", MonitorNumber = 3, IsPrimary = false, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(1920, 0, 1080, 1920), PhysicalBounds = new Rect(1920, 0, 1080, 1920), IsPortrait = true };
            var all3 = new[] { d1, d2, d3 };

            var s = new LightSettings { MultiDisplayMode = "Studio", LyricStyle = "CodeFlow", SelectedDisplayIds = new List<string> { d1.DeviceId, d2.DeviceId, d3.DeviceId }, TrayExpanded = true };
            // All Auto (no explicit StudioRoles) -> Studio auto assigns d1=AlbumCanvas, d2=Mirror, d3=Ambient!
            using (var coord = new MultiDisplayCoordinator())
            {
                coord.RebuildWithDisplays(all3, s);
                var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
                tray.Show();
                try
                {
                    tray.SyncState(new PlaybackSnapshot { Key = "t1", Title = "T", Artist = "A", IsPlaying = true }, s, all3);
                    string lbl0 = tray.GetMonitorCardRoleLabelForTest(0);
                    string lbl1 = tray.GetMonitorCardRoleLabelForTest(1);
                    string lbl2 = tray.GetMonitorCardRoleLabelForTest(2);

                    bool match0 = lbl0.Contains("Otomatik") && lbl0.Contains("Albüm");
                    bool match1 = lbl1.Contains("Otomatik") && lbl1.Contains("Aynala");
                    bool match2 = lbl2.Contains("Otomatik") && lbl2.Contains("Ambient");
                    col.RecordCheck("RC2.ROLE.AUTO_TRAY_MATCHES_ENGINE", "roles", "Tray Auto labels match real Studio AssignedRole (AlbumCanvas / Mirror / Ambient)",
                        "Otomatik·Albüm / Otomatik·Aynala / Otomatik·Ambient", lbl0 + " / " + lbl1 + " / " + lbl2, match0 && match1 && match2);

                    var relaySettings = new LightSettings
                    {
                        MultiDisplayMode = "DualPerspective",
                        DualChoreographyMode = "WordJourney",
                        SelectedDisplayIds = new List<string> { d1.DeviceId, d2.DeviceId, d3.DeviceId },
                        TrayExpanded = true
                    };
                    tray.SyncState(new PlaybackSnapshot { Key = "t1", Title = "T", Artist = "A", IsPlaying = true }, relaySettings, all3);
                    string relayLabel = tray.GetMonitorCardRoleLabelForTest(0);
                    bool fullRelayLabel = relayLabel == "Otomatik · Satır Devri"
                        && tray.MonitorCardRoleLabelWrapsWithoutTruncationForTest(0);
                    col.RecordCheck("RC3.ROLE.AUTO_LABEL_NOT_TRUNCATED", "roles", "Long automatic role labels wrap without truncation",
                        "Otomatik · Satır Devri, wrapped", relayLabel + ", wrapped=" + tray.MonitorCardRoleLabelWrapsWithoutTruncationForTest(0), fullRelayLabel);
                }
                finally { tray.Close(); }

                var automatic = new LightSettings { MultiDisplayMode = "Studio", LyricStyle = "CodeFlow" };
                coord.RebuildWithDisplays(all3, automatic);
                bool isAuto;
                string autoPrimary = MultiDisplayCoordinator.PreviewEffectiveRoleForDisplay(all3, automatic, d2.DeviceId, out isAuto);
                string autoSide = MultiDisplayCoordinator.PreviewEffectiveRoleForDisplay(all3, automatic, d1.DeviceId, out isAuto);
                bool matchesAutomaticPrimary = coord.CurrentTopology.ActiveViewports.Count == 1
                    && coord.CurrentTopology.ActiveViewports[0].Display.DeviceId == d2.DeviceId
                    && autoPrimary == coord.CurrentTopology.ActiveViewports[0].AssignedRole
                    && autoSide == "Disabled";

                automatic.PanoramaSelectionCleared = true;
                coord.RebuildWithDisplays(all3, automatic);
                string clearedRole = MultiDisplayCoordinator.PreviewEffectiveRoleForDisplay(all3, automatic, d2.DeviceId, out isAuto);
                bool matchesClearedEmptySelection = coord.CurrentTopology.ActiveViewports.Count == 0 && clearedRole == "Disabled";
                col.RecordCheck("RC3.ROLE.PREVIEW_SELECTION_SEMANTICS", "roles", "Role preview matches automatic-primary and explicitly cleared empty display selection",
                    "Automatic: primary only; cleared: no viewports", "Automatic primary=" + autoPrimary + ", side=" + autoSide + "; cleared=" + clearedRole,
                    matchesAutomaticPrimary && matchesClearedEmptySelection);
            }
        }

        // Section 8.1 & 8.2: Verify Ambient pre-rasterized sky & Rim parallel optimization improve speed without breaking visuals
        static void TestAmbientAndRimOptimizationsPreserveOutput(DataDrivenReportCollector col, RC2RunResults run)
        {
            int w = 1280, h = 720, frames = 60;
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            DateTime baseT = DateTime.Today.AddHours(21);

            var amb = new AmbientScene { Width = w, Height = h };
            amb.Measure(new Size(w, h)); amb.Arrange(new Rect(0, 0, w, h)); amb.UpdateLayout();
            for (int i = 0; i < 6; i++) { amb.Update(baseT, null, "Bring Me To Life", "Evanescence", Colors.Turquoise, Colors.MediumPurple, true, false, true, 0.9, "Aurora"); rtb.Render(amb); }

            // Before (DrawingGroup per-frame rasterization)
            amb.DisableSkyBitmapCacheForTest = true;
            var sw = Stopwatch.StartNew();
            for (int f = 0; f < frames; f++) { amb.Update(baseT.AddMilliseconds(f * 16), null, "Bring Me To Life", "Evanescence", Colors.Turquoise, Colors.MediumPurple, true, false, true, 0.9, "Aurora"); amb.UpdateLayout(); rtb.Render(amb); }
            sw.Stop();
            run.AmbientBeforeMs = sw.Elapsed.TotalMilliseconds / frames;

            // After (Pre-rasterized frozen skyBitmap)
            amb.DisableSkyBitmapCacheForTest = false;
            sw.Restart();
            for (int f = 0; f < frames; f++) { amb.Update(baseT.AddMilliseconds(f * 16), null, "Bring Me To Life", "Evanescence", Colors.Turquoise, Colors.MediumPurple, true, false, true, 0.9, "Aurora"); amb.UpdateLayout(); rtb.Render(amb); }
            sw.Stop();
            run.AmbientAfterMs = sw.Elapsed.TotalMilliseconds / frames;
            col.RecordCheck("RC2.PERF.AMBIENT_OPT", "performance", "AmbientScene pre-rasterized skyBitmap faster than DrawingGroup rasterization",
                "After < Before", string.Format(CultureInfo.InvariantCulture, "{0:F2}ms < {1:F2}ms", run.AmbientAfterMs, run.AmbientBeforeMs), run.AmbientAfterMs < run.AmbientBeforeMs);

            var rim = new Rim { Width = w, Height = h };
            rim.Measure(new Size(w, h)); rim.Arrange(new Rect(0, 0, w, h)); rim.UpdateLayout();
            for (int i = 0; i < 6; i++) { rim.Flow(i * 0.1); rtb.Render(rim); }

            rim.DisableParallelOptimizationForTest = true;
            sw.Restart();
            for (int f = 0; f < frames; f++) { rim.Flow(f * 0.08); rtb.Render(rim); }
            sw.Stop();
            run.RimBeforeMs = sw.Elapsed.TotalMilliseconds / frames;

            rim.DisableParallelOptimizationForTest = false;
            sw.Restart();
            for (int f = 0; f < frames; f++) { rim.Flow(f * 0.08); rtb.Render(rim); }
            sw.Stop();
            run.RimAfterMs = sw.Elapsed.TotalMilliseconds / frames;
            col.RecordCheck("RC2.PERF.RIM_OPT", "performance", "Rim parallel strip + InvGlowRadius LUT optimization faster than serial baseline",
                "After < Before", string.Format(CultureInfo.InvariantCulture, "{0:F2}ms < {1:F2}ms", run.RimAfterMs, run.RimBeforeMs), run.RimAfterMs < run.RimBeforeMs);
        }

        // Section 9 & 12: 100 REALLY DISTINCT artworks + 30x disabled/re-enabled lifecycle + real exception capture
        static void TestReal100DistinctArtworkStressAndLifecycle(DataDrivenReportCollector col, RC2RunResults run)
        {
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            var proc = Process.GetCurrentProcess();
            long coldHeapKb = GC.GetTotalMemory(true) / 1024;
            int coldHandles = proc.HandleCount;
            int startThreads = proc.Threads.Count;

            var d1 = new DisplayDescriptor { DeviceId = @"\\.\DISP1", MonitorNumber = 1, IsPrimary = true, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(0, 0, 1920, 1080), PhysicalBounds = new Rect(0, 0, 1920, 1080) };
            var d2 = new DisplayDescriptor { DeviceId = @"\\.\DISP2", MonitorNumber = 2, IsPrimary = false, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(1920, 0, 1080, 1920), PhysicalBounds = new Rect(1920, 0, 1080, 1920), IsPortrait = true };
            var d3 = new DisplayDescriptor { DeviceId = @"\\.\DISP3", MonitorNumber = 3, IsPrimary = false, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(-1920, 0, 1920, 1080), PhysicalBounds = new Rect(-1920, 0, 1920, 1080) };
            var all3 = new[] { d1, d2, d3 };
            var settings = new LightSettings { MultiDisplayMode = "Studio", SelectedDisplayIds = new List<string> { d1.DeviceId, d2.DeviceId, d3.DeviceId } };

            var host = new LyricStageHost { Width = 640, Height = 360, FixedStepDtSeconds = 1.0 / 60.0 };
            host.Measure(new Size(640, 360)); host.Arrange(new Rect(0, 0, 640, 360));
            var lines = new List<Line> { new Line { At = 0.5, End = 4.0, Text = "Distinct artwork stress line", TimingKind = LyricTimingKind.LineTimed } };

            long warmupHeapKb = 0, midHeapKb = 0; int warmupHandles = 0, midHandles = 0;
            int lifecycleCyclesOk = 0;
            using (var coord = new MultiDisplayCoordinator())
            {
                var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
                tray.Show();
                try
                {
                    for (int i = 0; i < 100; i++)
                    {
                        var distinctCover = CreateDistinctArtwork(i + 1, 96);
                        host.SetStyle(LyricFrameContext.AllStyleIds[i % LyricFrameContext.AllStyleIds.Length]);
                        host.Sync(lines, LyricTimingKind.LineTimed, 0.5 + (i % 30) * 0.1, 0.35, false, null, settings, distinctCover, "Track " + i, "Artist " + i, i % 3 != 0, i % 4 == 0, i + 1);
                        tray.SyncState(new PlaybackSnapshot { Key = "k" + i, Title = "Track " + i, Artist = "Artist " + i, Cover = distinctCover, IsPlaying = i % 2 == 0 }, settings, all3);
                        tray.SetExpanded(i % 2 == 0, false);

                        if (i < 30)
                        {
                            settings.SetCanonicalMonitorRole(d3.DeviceId, "Disabled");
                            coord.RebuildWithDisplays(all3, settings);
                            bool disOk = coord.CurrentTopology.ActiveViewports.Count == 2;
                            settings.SetCanonicalMonitorRole(d3.DeviceId, "Ambient");
                            coord.RebuildWithDisplays(all3, settings);
                            bool enOk = coord.CurrentTopology.ActiveViewports.Count == 3;
                            if (disOk && enOk) lifecycleCyclesOk++;
                        }

                        if (i == 9)
                        {
                            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                            proc.Refresh();
                            warmupHeapKb = GC.GetTotalMemory(true) / 1024;
                            warmupHandles = proc.HandleCount;
                        }
                        if (i == 49)
                        {
                            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                            proc.Refresh();
                            midHeapKb = GC.GetTotalMemory(true) / 1024;
                            midHandles = proc.HandleCount;
                        }
                    }
                }
                finally { tray.Close(); }
            }

            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            proc.Refresh();
            long endHeapKb = GC.GetTotalMemory(true) / 1024;
            int endHandles = proc.HandleCount;
            int endThreads = proc.Threads.Count;
            run.SustainedHeapDeltaKb = endHeapKb - warmupHeapKb;
            run.SustainedHandleDelta = endHandles - warmupHandles;
            run.ThreadDelta = endThreads - startThreads;

            bool ok = lifecycleCyclesOk == 30 && run.SustainedHeapDeltaKb < 25600 && run.SustainedHandleDelta < 100 && run.CapturedExceptionCount == 0;
            col.RecordCheck("RC2.STAB.100ART_30LIFECYCLE", "stability", "100 distinct artworks + 30x disable/re-enable lifecycle bounded retained heap & handles",
                "30/30 & heap<25MB & handles<100 & exc=0", string.Format("{0}/30 & heap={1}KB & handles={2} & exc={3}", lifecycleCyclesOk, run.SustainedHeapDeltaKb, run.SustainedHandleDelta, run.CapturedExceptionCount), ok);

            var sb = new StringBuilder();
            sb.AppendLine("# Phase 10.1 Album Cinema — Stress & Memory Retention Report (RunId: " + run.RunId + ")");
            sb.AppendLine("> Accelerated matrix: 100 genuinely distinct artwork bitmaps, 100 tracks/styles/tray toggles, 30x disable/re-enable coordinator lifecycle. 15–30 minute real wall-clock soak: `NOT VERIFIED`.");
            sb.AppendLine();
            sb.AppendLine("| Checkpoint | Post-GC Managed Heap (KB) | Process Handles | Threads |");
            sb.AppendLine("|---|---:|---:|---:|");
            sb.AppendFormat("| Cold Start | {0} | {1} | {2} |\r\n", coldHeapKb, coldHandles, startThreads);
            sb.AppendFormat("| Post-Warmup (10%) | {0} | {1} | - |\r\n", warmupHeapKb, warmupHandles);
            sb.AppendFormat("| Mid (50%) | {0} | {1} | - |\r\n", midHeapKb, midHandles);
            sb.AppendFormat("| End (100%) | {0} | {1} | {2} |\r\n", endHeapKb, endHandles, endThreads);
            sb.AppendFormat("| **Sustained Delta (End - Warmup)** | **{0:+#;-#;0} KB** | **{1:+#;-#;0}** | **{2:+#;-#;0}** |\r\n", run.SustainedHeapDeltaKb, run.SustainedHandleDelta, run.ThreadDelta);
            sb.AppendFormat("\r\n- 30x Disable/Re-Enable Lifecycle Cycles: `{0}/30`\r\n", lifecycleCyclesOk);
            sb.AppendFormat("- Captured Unhandled/Test Exceptions (Real Tracker): `{0}`\r\n", run.CapturedExceptionCount);
            run.LongRunMd = sb.ToString();

            run.DisabledLifecycleMd = string.Format(
                "# Phase 10.1 Album Cinema — Disabled Renderer Lifecycle (RunId: {0})\r\n\r\n"
                + "- 30x `SetCanonicalMonitorRole(d3, Disabled)` -> `ActiveViewports=2` -> `SetCanonicalMonitorRole(d3, Ambient)` -> `ActiveViewports=3`: `{1}/30` (`{2}`)\r\n"
                + "- Event Subscription Cleanup: `MultiDisplayCoordinator.SyncOpenWindowsWithTopology` unsubscribes `RimControl.RenderCpuMeasured`, `Host.RenderCpuMeasured`, and `EscapePressed` before closing disabled stage windows.\r\n",
                run.RunId, lifecycleCyclesOk, lifecycleCyclesOk == 30 ? "PASS" : "FAIL");
        }

        static void RecordSpotify6TracksStatus(DataDrivenReportCollector col)
        {
            string[] tracks = new[]
            {
                "JAY-Z & Kanye West — Ni**as in Paris",
                "A$AP Rocky feat. FKA twigs — F**k Sleep",
                "2Pac — All Eyez on Me",
                "Joyner Lucas feat. Logic — ISIS",
                "Evanescence — Bring Me to Life",
                "Katy Perry — Hot N Cold"
            };
            for (int i = 0; i < tracks.Length; i++)
            {
                col.RecordExplicitStatus("RC2.SPOT.LIVE." + (i + 1), "spotify",
                    "Live interactive Spotify playback & vocal sync: " + tracks[i],
                    "Verified live vocal sync", "Offline suite does not inspect Spotify playback or capture vocals",
                    "NOT VERIFIED", "Consult the separate live session report for track and timing observations");
            }
        }
    }
}
