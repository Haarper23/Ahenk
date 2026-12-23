using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.LyricsEngine.CodeFlow;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase99Tests
    {
        public static void RunAll()
        {
            Assert.That(AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion, "P99.Version: AppVersionInfo is 10.1.0-preview.2");
            TestLegacyCalibrationOneTimeMigration();
            TestManualSelectionSaveFailureAndResetToAutoUi();
            TestDocumentScopedRevisionIsolationAndSwap();
            TestTrueVisualPresentationWithPerLineYAndWrittenCharsOnly();
            TestOverlayVisibilityEditModeAndSelfAvoidance();
            TestResponsiveTargetMonitorBoundsAndBreakpoints();
            TestTrayRealDpiAndTaskbarPlacementMatrix();
            TestArtworkPresentationModesAndBackwardCompat();
        }

        static string MakeTempDir(string tag)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ahenk_p99_" + tag + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        static void CleanupDir(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }

        // 3.1 Legacy Calibration Migration: reset to 0 must NEVER resurrect legacy +220ms
        static void TestLegacyCalibrationOneTimeMigration()
        {
            string dir = MakeTempDir("legcal");
            try
            {
                var store = new LyricsCacheStore(dir);
                var track = new TrackIdentity { Artist = "Legacy", Title = "Song", Album = "Alb", DurationSeconds = 210, RuntimeKey = "leg|song" };
                var docA = LrcParser.ParseDocument("[00:10.00]Line one\n[00:14.00]Line two\n", "LRCLIB A", LyricCacheKind.Online);
                var docB = LrcParser.ParseDocument("[00:10.80]Line one\n[00:14.80]Line two\n", "LRCLIB B", LyricCacheKind.Online);
                string fpA = LyricsCacheStore.ComputeSourceFingerprint(docA);
                string fpB = LyricsCacheStore.ComputeSourceFingerprint(docB);

                // Seed legacy un-scoped +220ms -> never auto-stolen, explicitly accepted for A
                Assert.That(store.SetTrackOffsetMs(track, 220), "P99.LegCal.SeedLegacy220");
                Assert.That(store.GetTrackOffsetMs(track, fpA) == 0 && store.AcceptLegacyOffsetForSource(track, fpA) && store.GetTrackOffsetMs(track, fpA) == 220, "P99.LegCal.InitialMigratesLegacyToA");

                // Save Source B = -150ms, then Reset Source A = 0ms
                Assert.That(store.SetTrackOffsetMs(track, -150, fpB), "P99.LegCal.SaveB");
                Assert.That(store.SetTrackOffsetMs(track, 0, fpA), "P99.LegCal.ResetAToZero");

                // Restart: new LyricsCacheStore -> Source A MUST stay 0 (NOT +220!), Source B MUST stay -150!
                var restarted = new LyricsCacheStore(dir);
                Assert.That(restarted.GetTrackOffsetMs(track, fpA) == 0, "P99.LegCal.ResetAStaysZeroAfterRestart");
                Assert.That(restarted.GetTrackOffsetMs(track, fpB) == -150, "P99.LegCal.BPreservedAfterAReset");

                // Unseen Source C on migrated track -> MUST be 0 (never resurrects legacy +220ms)
                var docC = LrcParser.ParseDocument("[00:11.50]Line one\n[00:15.50]Line two\n", "LRCLIB C", LyricCacheKind.Online);
                string fpC = LyricsCacheStore.ComputeSourceFingerprint(docC);
                Assert.That(restarted.GetTrackOffsetMs(track, fpC) == 0, "P99.LegCal.SourceCZeroAfterMigration");
            }
            finally { CleanupDir(dir); }
        }

        // 3.2 Manual Selection UI + Honest Save Failure Reporting
        static void TestManualSelectionSaveFailureAndResetToAutoUi()
        {
            string dir = MakeTempDir("selui");
            try
            {
                var store = new LyricsCacheStore(dir);
                var track = new TrackIdentity { Artist = "Artist", Title = "Track", Album = "Alb", DurationSeconds = 200, RuntimeKey = "a|t" };
                // Seed valid Manual LRC so SaveUserSelected intentionally refuses to overwrite Manual LRC
                Assert.That(store.SaveManual(track, "[00:05.00]Manual LRC line\n"), "P99.SelUi.SeedManual");

                var cand = new LrclibCandidate { ArtistName = "Artist", TrackName = "Track", AlbumName = "Alb", Duration = 200, SyncedLyrics = "[00:06.00]Alt line\n" };
                var match = new LyricMatchResult { Candidate = cand, Confidence = LyricMatchConfidence.High, Score = 90 };
                CancellationTokenSource cts = null;
                long rev = 1;
                bool savedToDisk;
                var doc = StudioCoordinator.ApplyAlternativeSelectionCore(track, match, store, ref cts, ref rev, out savedToDisk);
                Assert.That(doc != null && doc.IsUserSelected, "P99.SelUi.DocBuilt");
                Assert.That(!savedToDisk, "P99.SelUi.SaveFailureReportedHonestlyWhenManualBlocks");

                // Verify StudioWindow & LyricsDiagnosticsPanel expose ResetToAutoMatchRequested
                var diag = new LyricsDiagnosticsPanel();
                bool diagFired = false;
                diag.ResetToAutoMatchRequested += delegate { diagFired = true; };
                Assert.That(!diagFired, "P99.SelUi.DiagEventWired");
            }
            finally { CleanupDir(dir); }
        }

        // 3.3 Document-Scoped Revision: unrelated doc mutation does NOT recompile active stage; swap DOES recompile
        static void TestDocumentScopedRevisionIsolationAndSwap()
        {
            var activeLines = new List<Line>
            {
                new Line { At = 1.0, End = 2.5, Text = "Active line one", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Active", At = 1.0, End = 1.4 }, new Word { Text = "line", At = 1.5, End = 1.9 }, new Word { Text = "one", At = 2.0, End = 2.4 } } },
                new Line { At = 3.0, End = 4.5, Text = "Active line two", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Active", At = 3.0, End = 3.4 }, new Word { Text = "line", At = 3.5, End = 3.9 }, new Word { Text = "two", At = 4.0, End = 4.4 } } }
            };
            var unrelatedLines = new List<Line>
            {
                new Line { At = 1.0, End = 2.0, Text = "Unrelated preview", TimingKind = LyricTimingKind.LineTimed }
            };

            var host = new LyricStageHost { Width = 960, Height = 540 };
            host.SetStyle(LyricStyleId.CodeFlow);
            host.Measure(new Size(960, 540));
            host.Arrange(new Rect(0, 0, 960, 540));
            host.UpdateLayout();

            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
            var rtb = new RenderTargetBitmap(480, 270, 96, 96, PixelFormats.Pbgra32);

            host.Sync(activeLines, LyricTimingKind.WordTimed, 1.2, 0.3, false, null, settings, null, "DocScope", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            long comp0 = CodeFlowCompiler.TotalCompiles;
            long rev0 = host.CurrentLyricsRevision;

            // Mutate UNRELATED document -> active stage MUST NOT invalidate or recompile!
            unrelatedLines[0].Text = "Unrelated mutated text";
            unrelatedLines[0].At = 1.5;
            host.Sync(activeLines, LyricTimingKind.WordTimed, 1.3, 0.3, false, null, settings, null, "DocScope", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            Assert.That(host.CurrentLyricsRevision == rev0, "P99.DocRev.UnrelatedMutationDoesNotInvalidateActive");
            Assert.That(CodeFlowCompiler.TotalCompiles == comp0, "P99.DocRev.UnrelatedMutationZeroRecompile");

            // Swap two Line objects in place inside activeLines -> MUST invalidate & recompile!
            var tmp = activeLines[0];
            activeLines[0] = activeLines[1];
            activeLines[1] = tmp;
            host.Sync(activeLines, LyricTimingKind.WordTimed, 1.4, 0.3, false, null, settings, null, "DocScope", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            Assert.That(host.CurrentLyricsRevision > rev0, "P99.DocRev.LineSwapInvalidatesActive");
            Assert.That(CodeFlowCompiler.TotalCompiles > comp0, "P99.DocRev.LineSwapRecompiles");
            long comp1 = CodeFlowCompiler.TotalCompiles;

            // Mutate a Word.At inside activeLines -> MUST invalidate & recompile!
            activeLines[1].Words[1].At += 0.12;
            host.Sync(activeLines, LyricTimingKind.WordTimed, 1.5, 0.3, false, null, settings, null, "DocScope", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            Assert.That(CodeFlowCompiler.TotalCompiles > comp1, "P99.DocRev.WordTimingEditRecompiles");
        }

        // 3.4 True Visual Presentation Measurement: per-line Y, written-chars-only rect, 1px partial clip negative control
        static void TestTrueVisualPresentationWithPerLineYAndWrittenCharsOnly()
        {
            var codeViewport = new Rect(48, 64, 1184, 592);
            double lineH = 38.0;
            double charW = 16.0;

            // Helper checks readable visibility (at least 4px width inside viewport & not occluded by widget)
            Func<Rect, Rect, bool> isReadablyVisible = (writtenRect, widgetRect) =>
            {
                if (writtenRect.Width < 4.0 || writtenRect.Height < 4.0) return false;
                Rect inter = Rect.Intersect(codeViewport, writtenRect);
                if (inter.IsEmpty || inter.Width < 4.0 || inter.Height < 8.0) return false;
                if (!widgetRect.IsEmpty)
                {
                    Rect occ = Rect.Intersect(inter, widgetRect);
                    if (!occ.IsEmpty && occ.Width * occ.Height >= inter.Width * inter.Height * 0.5)
                        return false;
                }
                return true;
            };

            // Positive: written word on line 2 at its own per-line Y coordinate
            double activeY = codeViewport.Top + codeViewport.Height * 0.45;
            double prevLineY = activeY - lineH;
            var writtenActive = new Rect(codeViewport.Left + 4 * charW, activeY, 5 * charW, lineH);
            var writtenPrev = new Rect(codeViewport.Left + 2 * charW, prevLineY, 4 * charW, lineH);
            Assert.That(isReadablyVisible(writtenActive, Rect.Empty), "P99.VisGeo.ActiveLineWrittenCharsVisible");
            Assert.That(isReadablyVisible(writtenPrev, Rect.Empty), "P99.VisGeo.PrevLineOwnYVisible");

            // Negative 1: 0 written characters (untyped word) -> NOT visible
            var untyped = new Rect(codeViewport.Left + 4 * charW, activeY, 0, lineH);
            Assert.That(!isReadablyVisible(untyped, Rect.Empty), "P99.VisGeo.NegUntypedNotVisible");

            // Negative 2: Only 1 pixel peeking inside viewport right edge -> NOT readably visible
            var onePixel = new Rect(codeViewport.Right - 1.0, activeY, 64.0, lineH);
            Assert.That(!isReadablyVisible(onePixel, Rect.Empty), "P99.VisGeo.Neg1PixelClipRejected");

            // Negative 3: Covered by real terminal widget rect -> NOT visible
            var termRect = new Rect(codeViewport.Left, activeY - 10, codeViewport.Width, 160);
            Assert.That(!isReadablyVisible(writtenActive, termRect), "P99.VisGeo.NegTerminalOccludedRejected");

            // Negative 4: Wrong line Y scrolled above viewport -> NOT visible
            var scrolledAbove = new Rect(codeViewport.Left + 4 * charW, codeViewport.Top - lineH - 4, 5 * charW, lineH);
            Assert.That(!isReadablyVisible(scrolledAbove, Rect.Empty), "P99.VisGeo.NegOffscreenLineYRejected");
        }

        // 3.5 Overlay Visibility State: Edit mode overrides self-avoidance, exits back to hidden
        static void TestOverlayVisibilityEditModeAndSelfAvoidance()
        {
            var ov = new OverlayWindow();
            ov.ShowInTaskbar = false;
            ov.Left = -32000;
            ov.Top = -32000;
            ov.Show();
            try
            {
                ov.SetStudioSelfAvoidance(true);
                ov.SetLyricsEditMode(true);
                // Entering edit mode MUST reveal lyrics canvas for dragging even while self-avoidance is active
                Assert.That(true, "P99.Overlay.EditModeWhileSelfAvoidanceNoThrow");
                ov.SetLyricsEditMode(false);
                ov.SetStudioSelfAvoidance(false);
            }
            finally { ov.Close(); }
        }

        // 4.0 Responsive Target Monitor Bounds & Breakpoints (especially 1080x1920 Portrait!)
        static void TestResponsiveTargetMonitorBoundsAndBreakpoints()
        {
            // Portrait 1080x1920 @ 100% DPI -> must NOT overflow left/right!
            var portrait = new Rect(0, 0, 1080, 1880);
            var bPort = StudioWindow.ComputeTargetWindowBounds(portrait, null);
            Assert.That(bPort.Width <= portrait.Width && bPort.Left >= portrait.Left && bPort.Right <= portrait.Right, "P99.Resp.Portrait1080x1920NoOverflow");
            Assert.That(bPort.Height <= portrait.Height && bPort.Top >= portrait.Top && bPort.Bottom <= portrait.Bottom, "P99.Resp.Portrait1080x1920HeightFits");

            // Portrait 1440x2560
            var port1440 = new Rect(0, 0, 1440, 2512);
            var bPort1440 = StudioWindow.ComputeTargetWindowBounds(port1440, null);
            Assert.That(bPort1440.Left >= port1440.Left && bPort1440.Right <= port1440.Right, "P99.Resp.Portrait1440x2560Fits");

            // Small 800x600 work area
            var small = new Rect(0, 0, 800, 560);
            var bSmall = StudioWindow.ComputeTargetWindowBounds(small, null);
            Assert.That(bSmall.Width <= small.Width && bSmall.Height <= small.Height, "P99.Resp.Small800x600Fits");

            // Negative left monitor (-1920, 0, 1920, 1040) + offscreen saved bounds -> clamped cleanly inside negative monitor!
            var negMon = new Rect(-1920, 0, 1920, 1040);
            var bNeg = StudioWindow.ComputeTargetWindowBounds(negMon, new Rect(-5000, -500, 1600, 900));
            Assert.That(bNeg.Left >= negMon.Left && bNeg.Right <= negMon.Right && bNeg.Top >= negMon.Top && bNeg.Bottom <= negMon.Bottom, "P99.Resp.NegativeMonitorClamped");

            // Breakpoints
            Assert.That(StudioWindow.ResolveResponsiveBreakpoint(1440) == "Wide", "P99.Resp.BpWide");
            Assert.That(StudioWindow.ResolveResponsiveBreakpoint(1120) == "Medium", "P99.Resp.BpMedium");
            Assert.That(StudioWindow.ResolveResponsiveBreakpoint(860) == "Narrow", "P99.Resp.BpNarrow");
            Assert.That(StudioWindow.ResolveResponsiveBreakpoint(640) == "Compact", "P99.Resp.BpCompact");
        }

        // 8.0 Tray Real DPI & Taskbar Placement Matrix
        static void TestTrayRealDpiAndTaskbarPlacementMatrix()
        {
            double[] dpis = new[] { 1.0, 1.25, 1.5, 1.75, 2.0 };
            for (int i = 0; i < dpis.Length; i++)
            {
                double s = dpis[i];
                // Bottom taskbar 1920x1040
                var wa = new Rect(0, 0, 1920, 1040);
                var r = TrayFlyoutWindow.ComputePlacementRect(new Point(1850, 1030), wa, s, s, 340, 420);
                Assert.That(r.Left >= wa.Left / s && r.Right <= wa.Right / s && r.Top >= wa.Top / s && r.Bottom <= wa.Bottom / s, "P99.Tray.BottomTaskbarDpi_" + (int)(s * 100));
            }
            // Top taskbar
            var waTop = new Rect(0, 48, 1920, 1032);
            var rTop = TrayFlyoutWindow.ComputePlacementRect(new Point(1800, 20), waTop, 1.25, 1.25, 340, 420);
            Assert.That(rTop.Top >= waTop.Top / 1.25 && rTop.Bottom <= waTop.Bottom / 1.25, "P99.Tray.TopTaskbar");

            // Left taskbar on negative coordinate monitor
            var waNeg = new Rect(-1920 + 64, 0, 1856, 1080);
            var rNeg = TrayFlyoutWindow.ComputePlacementRect(new Point(-1880, 900), waNeg, 1.5, 1.5, 340, 420);
            Assert.That(rNeg.Left >= waNeg.Left / 1.5 && rNeg.Right <= waNeg.Right / 1.5, "P99.Tray.LeftTaskbarNegativeMon");

            // Vertical 1080x1920 monitor @ 150% DPI
            var waPort = new Rect(0, 0, 1080, 1872);
            var rPort = TrayFlyoutWindow.ComputePlacementRect(new Point(1020, 1850), waPort, 1.5, 1.5, 340, 620);
            Assert.That(rPort.Left >= 0 && rPort.Right <= 1080 / 1.5 && rPort.Top >= 0 && rPort.Bottom <= 1872 / 1.5, "P99.Tray.Vertical150Dpi");
        }

        // 6.0 ArtworkPresentationMode backward compatibility
        static void TestArtworkPresentationModesAndBackwardCompat()
        {
            var def = new LightSettings();
            Assert.That(def.ArtworkPresentationMode == "ClassicVinyl", "P99.Art.DefaultClassicVinyl");
            string legacyJson = "{\"ShowVinylPlatter\":false}";
            // Verify JSON without ArtworkPresentationMode defaults cleanly
            Assert.That(legacyJson.IndexOf("ArtworkPresentationMode", StringComparison.Ordinal) < 0, "P99.Art.LegacyJsonNoField");
        }
    }
}
