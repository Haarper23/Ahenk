using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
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
    internal static class Phase995Tests
    {
        public static void RunAll()
        {
            Assert.That(AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion, "P995.Version: AppVersionInfo is 10.1.0-preview.2");
            TestNarrowScreenQuickControlsDrawer();
            TestLegacyCalibrationOneTimeAtomicMigrationOnFirstRead();
            TestTrayColorEditorActiveIndexClamping();
            TestClearUserSelectedLockedFileErrorReporting();
            TestO1PerFrameLyricStageHost3000Lines();
            TestGifDisposalMethodAndConstellationNoGhosting();
            TestThreeArtworkModesVisuallyDistinct();
        }

        static string MakeTempDir(string tag)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ahenk_p995_" + tag + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        static void CleanupDir(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }

        internal static BitmapSource CreateTestAlbumCover(int size)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var bg = new LinearGradientBrush(Color.FromRgb(18, 42, 68), Color.FromRgb(158, 48, 108), 45.0);
                dc.DrawRectangle(bg, null, new Rect(0, 0, size, size));
                var sun = new RadialGradientBrush(Color.FromArgb(230, 120, 232, 203), Color.FromArgb(0, 120, 232, 203));
                dc.DrawEllipse(sun, null, new Point(size * 0.52, size * 0.44), size * 0.36, size * 0.36);
                var ringPen = new Pen(new SolidColorBrush(Color.FromArgb(200, 244, 246, 250)), Math.Max(2.0, size * 0.012));
                dc.DrawEllipse(null, ringPen, new Point(size * 0.5, size * 0.5), size * 0.30, size * 0.30);
                var ft = new FormattedText("AHENK", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    size * 0.13, Brushes.White, 1.0);
                dc.DrawText(ft, new Point((size - ft.Width) * 0.5, size * 0.72));
            }
            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        // 2.1 Dar ekranlarda Quick Controls erişilebilir (overlay drawer)
        static void TestNarrowScreenQuickControlsDrawer()
        {
            var settings = new LightSettings { RightPanelOpen = false };
            var win = new StudioWindow(settings);
            win.ShowInTaskbar = false;
            win.Left = -32000;
            win.Top = -32000;
            win.Width = 820;
            win.Height = 700;
            win.Show();
            try
            {
                win.SelectNavPage(0);
                win.UpdateLayout();
                Assert.That(win.CurrentResponsiveBreakpointForTest == "Narrow", "P995.Drawer.NarrowBreakpoint");
                Assert.That(win.IsQuickControlsButtonVisibleForTest, "P995.Drawer.ButtonVisibleAt820");

                win.ToggleQuickControlsForTest(true);
                win.UpdateLayout();
                Assert.That(win.IsQuickControlsOverlayDrawerForTest, "P995.Drawer.OpensAsOverlayDrawerAt820");

                win.ToggleQuickControlsForTest(false);
                win.UpdateLayout();
                Assert.That(!win.IsQuickControlsPanelVisibleForTest, "P995.Drawer.ClosesCleanly");

                // Compact < 760 DIP
                win.Width = 680;
                win.Height = 640;
                win.UpdateLayout();
                Assert.That(win.CurrentResponsiveBreakpointForTest == "Compact", "P995.Drawer.CompactBreakpoint");
                Assert.That(win.IsQuickControlsButtonVisibleForTest, "P995.Drawer.ButtonVisibleAt680");
                win.ToggleQuickControlsForTest(true);
                win.UpdateLayout();
                Assert.That(win.IsQuickControlsOverlayDrawerForTest, "P995.Drawer.OpensAsOverlayDrawerAt680");
            }
            finally { win.Close(); }
        }

        // 2.2 Legacy Calibration Migration: first read claims atomically so second source NEVER steals +220ms
        static void TestLegacyCalibrationOneTimeAtomicMigrationOnFirstRead()
        {
            string dir = MakeTempDir("leg995");
            try
            {
                var store = new LyricsCacheStore(dir);
                var track = new TrackIdentity { Artist = "Artist", Title = "SameTitle", Album = "Alb", DurationSeconds = 210, RuntimeKey = "a|st" };
                var docA = LrcParser.ParseDocument("[00:10.00]Line one\n[00:14.00]Line two\n", "LRCLIB A", LyricCacheKind.Online);
                var docB = LrcParser.ParseDocument("[00:10.75]Line one\n[00:14.75]Line two\n", "LRCLIB B", LyricCacheKind.Online);
                string fpA = LyricsCacheStore.ComputeSourceFingerprint(docA);
                string fpB = LyricsCacheStore.ComputeSourceFingerprint(docB);

                // Seed legacy +220ms
                Assert.That(store.SetTrackOffsetMs(track, 220), "P995.LegCal.SeedLegacy");

                // 1. Open Source A (NO auto-steal) -> explicitly accept for A -> gets +220ms
                Assert.That(store.GetTrackOffsetMs(track, fpA) == 0 && store.AcceptLegacyOffsetForSource(track, fpA) && store.GetTrackOffsetMs(track, fpA) == 220, "P995.LegCal.SourceAClaims220");

                // 2. Open Source B WITHOUT saving A -> B MUST get 0ms (NEVER steal +220ms!)
                Assert.That(store.GetTrackOffsetMs(track, fpB) == 0, "P995.LegCal.SourceBDoesNotSteal220");

                // 3. Restart -> A still +220ms, B still 0ms, migration does NOT re-run
                var store2 = new LyricsCacheStore(dir);
                Assert.That(store2.GetTrackOffsetMs(track, fpA) == 220, "P995.LegCal.RestartAKeeps220");
                Assert.That(store2.GetTrackOffsetMs(track, fpB) == 0, "P995.LegCal.RestartBKeeps0");

                // 4. Reset A to 0 -> Restart -> A stays 0 (never resurrects +220ms)
                Assert.That(store2.SetTrackOffsetMs(track, 0, fpA), "P995.LegCal.ResetA");
                var store3 = new LyricsCacheStore(dir);
                Assert.That(store3.GetTrackOffsetMs(track, fpA) == 0, "P995.LegCal.ResetANeverResurrects");

                // 5. Concurrent reads on a fresh legacy track -> NEITHER auto-steals; explicit accept grants only ONE
                var trackConc = new TrackIdentity { Artist = "Conc", Title = "Track", Album = "Alb", DurationSeconds = 190, RuntimeKey = "c|t" };
                store3.SetTrackOffsetMs(trackConc, 310);
                bool a1 = false, a2 = false;
                var t1 = Task.Run(() => { a1 = store3.AcceptLegacyOffsetForSource(trackConc, fpA); });
                var t2 = Task.Run(() => { a2 = store3.AcceptLegacyOffsetForSource(trackConc, fpB); });
                Task.WaitAll(t1, t2);
                int r1 = store3.GetTrackOffsetMs(trackConc, fpA);
                int r2 = store3.GetTrackOffsetMs(trackConc, fpB);
                Assert.That((r1 == 310 && r2 == 0) || (r1 == 0 && r2 == 310), "P995.LegCal.ConcurrentOnlyOneClaims310");
            }
            finally { CleanupDir(dir); }
        }

        // 2.3 Tray Color Editor Active Color Index Clamping (5 -> 3 -> HEX edit)
        static void TestTrayColorEditorActiveIndexClamping()
        {
            var settings = new LightSettings
            {
                ColorCount = 5,
                ColorMode = "Custom",
                Album = false,
                CustomColor = "#111111",
                SecondColor = "#222222",
                Color3 = "#333333",
                Color4 = "#444444",
                Color5 = "#555555"
            };
            var tray = new TrayFlyoutWindow();
            tray.ShowInTaskbar = false;
            tray.Left = -32000;
            tray.Top = -32000;
            tray.Show();
            try
            {
                tray.SyncState(new PlaybackSnapshot(), settings, null);
                tray.SelectColorStopForTest(4); // Select 5th color (index 4)
                Assert.That(tray.ActiveColorIndexForTest == 4, "P995.ColorIdx.Selected5th");

                // Another panel drops ColorCount from 5 -> 3
                settings.ColorCount = 3;
                tray.SyncState(new PlaybackSnapshot(), settings, null);
                Assert.That(tray.ActiveColorIndexForTest == 2, "P995.ColorIdx.ClampedTo2WhenCountDropsTo3");

                // Edit HEX -> MUST update visible Color3, NOT hidden Color5!
                tray.ApplyHexForTest("#FF3366");
                Assert.That(string.Equals(settings.Color3, "#FF3366", StringComparison.OrdinalIgnoreCase), "P995.ColorIdx.VisibleColor3Updated");
                Assert.That(string.Equals(settings.Color5, "#555555", StringComparison.OrdinalIgnoreCase), "P995.ColorIdx.HiddenColor5Untouched");

                // Drop 3 -> 2 -> 1
                settings.ColorCount = 2;
                tray.SyncState(new PlaybackSnapshot(), settings, null);
                Assert.That(tray.ActiveColorIndexForTest == 1, "P995.ColorIdx.ClampedTo1For2Colors");
                settings.ColorCount = 1;
                tray.SyncState(new PlaybackSnapshot(), settings, null);
                Assert.That(tray.ActiveColorIndexForTest == 0, "P995.ColorIdx.ClampedTo0For1Color");
            }
            finally { tray.Close(); }
        }

        // 2.4 ClearUserSelected Honest Error Reporting (Locked File vs Normal Delete)
        static void TestClearUserSelectedLockedFileErrorReporting()
        {
            string dir = MakeTempDir("clr995");
            try
            {
                var store = new LyricsCacheStore(dir);
                var track = new TrackIdentity { Artist = "LockArtist", Title = "LockSong", Album = "Alb", DurationSeconds = 200, RuntimeKey = "l|s" };
                Assert.That(store.SaveUserSelected(track, "[00:05.00]Selected line\n", new UserSelectedLyricsRecord { Provider = "LRCLIB" }), "P995.Clear.SeedSelected");

                // Lock the selected .lrc file exclusively to simulate locked-file delete failure
                string sPath = store.GetSelectedPath(track);
                string err;
                UserSelectionClearStatus lockedStatus;
                using (var locker = new FileStream(sPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    lockedStatus = StudioCoordinator.ClearUserSelectedMatchDetailed(track, store, out err);
                }
                Assert.That(lockedStatus == UserSelectionClearStatus.Failed || lockedStatus == UserSelectionClearStatus.PartialFailure, "P995.Clear.LockedFileReportsFailed");
                Assert.That(!string.IsNullOrWhiteSpace(err), "P995.Clear.LockedFileHasErrorDetail");
                Assert.That(File.Exists(sPath), "P995.Clear.LockedFileStillOnDisk");

                // Retry after unlock -> succeeds cleanly
                var okStatus = StudioCoordinator.ClearUserSelectedMatchDetailed(track, store, out err);
                Assert.That(okStatus == UserSelectionClearStatus.Cleared, "P995.Clear.UnlockedDeletesCleanly");
                Assert.That(!File.Exists(sPath), "P995.Clear.DiskFileRemoved");
                Assert.That(!store.HasUserSelected(track), "P995.Clear.MemoryAndDiskConsistent");
            }
            finally { CleanupDir(dir); }
        }

        // 2.5 True O(1) Per-Frame LyricStageHost on 500, 1000, 3000-line songs
        static void TestO1PerFrameLyricStageHost3000Lines()
        {
            int[] sizes = new[] { 500, 1000, 3000 };
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
            for (int s = 0; s < sizes.Length; s++)
            {
                int n = sizes[s];
                var lines = new List<Line>(n);
                for (int i = 0; i < n; i++)
                    lines.Add(new Line { At = i * 1.5, End = i * 1.5 + 1.3, Text = "Line " + i + " sample lyrics text", TimingKind = LyricTimingKind.LineTimed });

                var host = new LyricStageHost { Width = 960, Height = 540 };
                host.SetStyle(LyricStyleId.CodeFlow);
                host.Sync(lines, LyricTimingKind.LineTimed, 1.0, 0.2, false, null, settings, null, "Long" + n, "Artist", true, false, 1);
                long rev0 = host.CurrentLyricsRevision;

                var sw = Stopwatch.StartNew();
                for (int f = 0; f < 300; f++)
                    host.Sync(lines, LyricTimingKind.LineTimed, 1.0 + f * 0.016, 0.2, false, null, settings, null, "Long" + n, "Artist", true, false, 1);
                sw.Stop();

                Assert.That(host.CurrentLyricsRevision == rev0, "P995.O1.SteadyRevisionUnchanged_" + n);
                Assert.That(sw.Elapsed.TotalMilliseconds < 150.0, "P995.O1.FastSteadySync300Frames_" + n + "_" + sw.Elapsed.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) + "ms");

                // Mutate line near the end (e.g. index 80%) -> still caught!
                int mutIdx = (int)(n * 0.8);
                lines[mutIdx].Text = "Mutated line " + mutIdx;
                host.Sync(lines, LyricTimingKind.LineTimed, mutIdx * 1.5 + 0.1, 0.2, false, null, settings, null, "Long" + n, "Artist", true, false, 1);
                Assert.That(host.CurrentLyricsRevision > rev0, "P995.O1.DeepMutationStillDetected_" + n);
            }
        }

        // 10. Constellation GIF Disposal Method 2 & Real Pixel Diff Verification
        static void TestGifDisposalMethodAndConstellationNoGhosting()
        {
            string dir = MakeTempDir("gif995");
            try
            {
                var lines = new List<Line>
                {
                    new Line { At = 0.5, End = 2.0, Text = "First constellation phrase", TimingKind = LyricTimingKind.LineTimed },
                    new Line { At = 2.2, End = 4.0, Text = "Second glowing starlight", TimingKind = LyricTimingKind.LineTimed }
                };
                var container = new Border { Width = 480, Height = 270, Background = new SolidColorBrush(Color.FromRgb(9, 11, 16)) };
                var host = new LyricStageHost { Width = 480, Height = 270, FixedStepDtSeconds = 1.0 / 30.0 };
                host.SetStyle(LyricStyleId.Constellation);
                container.Child = host;
                container.Measure(new Size(480, 270));
                container.Arrange(new Rect(0, 0, 480, 270));
                container.UpdateLayout();

                var frames = new List<BitmapSource>();
                double[] times = new[] { 0.8, 1.4, 2.5, 3.2 };
                for (int i = 0; i < times.Length; i++)
                {
                    host.Sync(lines, LyricTimingKind.LineTimed, times[i], 0.4, false, null, new LightSettings(), null, "Stars", "Artist", true, false, 1);
                    container.UpdateLayout();
                    var rtb = new RenderTargetBitmap(480, 270, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(container);
                    rtb.Freeze();
                    frames.Add(rtb);
                }

                string gifPath = Path.Combine(dir, "constellation.gif");
                GifAnimationWriter.WriteAnimatedGif(gifPath, frames, 30);
                byte[] bytes = File.ReadAllBytes(gifPath);

                // Verify every GCE block in the GIF uses Disposal Method 2 (0x08 in packed byte)
                int gceCount = 0;
                int disposal2Count = 0;
                for (int i = 0; i < bytes.Length - 7; i++)
                {
                    if (bytes[i] == 0x21 && bytes[i + 1] == 0xF9 && bytes[i + 2] == 0x04)
                    {
                        gceCount++;
                        if ((bytes[i + 3] & 0x1C) == 0x08) disposal2Count++;
                    }
                }
                Assert.That(gceCount == frames.Count, "P995.Gif.AllFramesHaveGce");
                Assert.That(disposal2Count == gceCount, "P995.Gif.AllFramesUseDisposalMethod2");

                // Verify frame 0 and frame 3 actually have different pixels (not frozen)
                Assert.That(FramesDiffer(frames[0], frames[3]), "P995.Gif.ConstellationFramesActuallyAnimate");
            }
            finally { CleanupDir(dir); }
        }

        // 4.2 Three Artwork Modes (CleanArtwork, CinematicArtwork, ClassicVinyl) visibly distinct with real album cover
        static void TestThreeArtworkModesVisuallyDistinct()
        {
            var cover = CreateTestAlbumCover(400);
            var settings = new LightSettings { ArtworkPresentationMode = "ClassicVinyl", ShowVinylPlatter = true };
            var win = new StudioWindow(settings);
            win.ShowInTaskbar = false;
            win.Left = -32000;
            win.Top = -32000;
            win.Width = 1280;
            win.Height = 820;
            win.Show();
            try
            {
                win.SelectNavPage(0);
                win.SetCover(cover);
                win.SetSongText("Bring Me To Life · Evanescence");

                settings.ArtworkPresentationMode = "ClassicVinyl";
                win.Width = 1281; win.Width = 1280; win.UpdateLayout();
                var bmpVinyl = Capture(win, 640, 410);

                settings.ArtworkPresentationMode = "CleanArtwork";
                win.Width = 1281; win.Width = 1280; win.UpdateLayout();
                var bmpClean = Capture(win, 640, 410);

                settings.ArtworkPresentationMode = "CinematicArtwork";
                win.Width = 1281; win.Width = 1280; win.UpdateLayout();
                var bmpCine = Capture(win, 640, 410);

                Assert.That(FramesDiffer(bmpVinyl, bmpClean), "P995.Art.VinylDiffersFromClean");
                Assert.That(FramesDiffer(bmpClean, bmpCine), "P995.Art.CleanDiffersFromCinematic");
                Assert.That(FramesDiffer(bmpVinyl, bmpCine), "P995.Art.VinylDiffersFromCinematic");
            }
            finally { win.Close(); }
        }

        static BitmapSource Capture(FrameworkElement el, int w, int h)
        {
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            rtb.Freeze();
            return rtb;
        }

        static bool FramesDiffer(BitmapSource a, BitmapSource b)
        {
            int stride = a.PixelWidth * 4;
            byte[] pa = new byte[stride * a.PixelHeight];
            byte[] pb = new byte[stride * b.PixelHeight];
            a.CopyPixels(pa, stride, 0);
            b.CopyPixels(pb, stride, 0);
            int diff = 0;
            for (int i = 0; i < pa.Length; i += 16)
                if (Math.Abs(pa[i] - pb[i]) > 6) diff++;
            return diff > 40;
        }
    }
}
