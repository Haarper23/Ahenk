using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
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
    internal static class Phase997Tests
    {
        public static void RunAll()
        {
            Assert.That(!string.IsNullOrWhiteSpace(AppVersionInfo.Version), "P997.Version: AppVersionInfo non-empty");
            TestAmbiguousLegacyMigrationRestartOpensBFirst();
            TestO1ListVersionSwapAcrossAllSizesIncluding257And3000();
            TestTray4TabControlCenterAndDirectColorCountSelector();
            TestQuickControlsDrawerAccessibleOnLightStudio();
            TestLiveAnimatedEffectPreviewsActuallyAnimate();
            TestAtomicFileReplaceAndRollback();
        }

        static string MakeTempDir(string tag)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ahenk_p997_" + tag + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        static void CleanupDir(string dir)
        {
            try
            {
                if (Directory.Exists(dir))
                {
                    foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                        try { File.SetAttributes(f, FileAttributes.Normal); } catch { }
                    Directory.Delete(dir, true);
                }
            }
            catch { }
        }

        // 5.1 Mandatory 10-step regression: Legacy +220ms -> write fails on A -> restart -> writable -> B opens FIRST -> B gets 0ms, legacy preserved!
        static void TestAmbiguousLegacyMigrationRestartOpensBFirst()
        {
            string dir = MakeTempDir("amb997");
            try
            {
                var store = new LyricsCacheStore(dir);
                var track = new TrackIdentity { Artist = "Artist", Title = "AmbigSong", Album = "Alb", DurationSeconds = 215, RuntimeKey = "a|amb" };
                var docA = LrcParser.ParseDocument("[00:10.00]Line one\n[00:14.00]Line two\n", "LRCLIB A", LyricCacheKind.Online);
                var docB = LrcParser.ParseDocument("[00:10.80]Line one\n[00:14.80]Line two\n", "LRCLIB B", LyricCacheKind.Online);
                string fpA = LyricsCacheStore.ComputeSourceFingerprint(docA);
                string fpB = LyricsCacheStore.ComputeSourceFingerprint(docB);

                // 1. Seed legacy +220ms
                Assert.That(store.SetTrackOffsetMs(track, 220), "P997.Amb.Seed220");

                // 2-3. Simulate offsets.json write failure when A opens
                string offsetsFile = Path.Combine(dir, "offsets.json");
                File.SetAttributes(offsetsFile, FileAttributes.ReadOnly);
                try
                {
                    var storeRo = new LyricsCacheStore(dir);
                    Assert.That(storeRo.GetTrackOffsetMs(track, fpA) == 0, "P997.Amb.WriteFailReturnsZeroForA");
                    Assert.That(!storeRo.AcceptLegacyOffsetForSource(track, fpA) && storeRo.LastMigrationWriteFailed, "P997.Amb.WriteFailFlagSet");
                }
                finally
                {
                    File.SetAttributes(offsetsFile, FileAttributes.Normal);
                }

                // 4-8. Brand-new store instance (all in-memory state reset), disk writable again, open B FIRST -> B MUST NOT steal +220ms!
                var freshStore = new LyricsCacheStore(dir);
                Assert.That(freshStore.GetTrackOffsetMs(track, fpB) == 0, "P997.Amb.BOpensFirstGetsZeroNot220");

                // 9. Legacy data MUST NOT be lost (available for explicit restore)
                int pendingLegacy;
                Assert.That(freshStore.HasAmbiguousLegacyOffset(track, out pendingLegacy) && pendingLegacy == 220, "P997.Amb.Legacy220PreservedForManualRestore");

                // 10. User explicitly accepts legacy for A -> A gets +220ms, B stays 0ms!
                Assert.That(freshStore.AcceptLegacyOffsetForSource(track, fpA), "P997.Amb.AcceptLegacyForA");
                Assert.That(freshStore.GetTrackOffsetMs(track, fpA) == 220, "P997.Amb.AGetsVerified220");
                Assert.That(freshStore.GetTrackOffsetMs(track, fpB) == 0, "P997.Amb.BRemainsZero");
            }
            finally { CleanupDir(dir); }
        }

        // 5.2 True O(1) List<Line>._version swap detection across 10, 255, 256, 257, 500, 1000, 3000 lines!
        static void TestO1ListVersionSwapAcrossAllSizesIncluding257And3000()
        {
            int[] sizes = new[] { 10, 255, 256, 257, 500, 1000, 3000 };
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
            for (int s = 0; s < sizes.Length; s++)
            {
                int n = sizes[s];
                var lines = new List<Line>(n);
                for (int i = 0; i < n; i++)
                    lines.Add(new Line { At = i * 1.5 + 0.5, End = i * 1.5 + 1.8, Text = "Line " + i + " text", TimingKind = LyricTimingKind.LineTimed });

                var host = new LyricStageHost { Width = 640, Height = 360 };
                host.SetStyle(LyricStyleId.CodeFlow);
                host.Sync(lines, LyricTimingKind.LineTimed, 1.0, 0.2, false, null, settings, null, "Sz" + n, "Artist", true, false, 1);
                long rev0 = host.CurrentLyricsRevision;

                // 100 steady frames -> O(1) check, revision MUST stay constant
                var sw = Stopwatch.StartNew();
                for (int f = 0; f < 100; f++)
                    host.Sync(lines, LyricTimingKind.LineTimed, 1.0 + f * 0.01, 0.2, false, null, settings, null, "Sz" + n, "Artist", true, false, 1);
                sw.Stop();
                Assert.That(host.CurrentLyricsRevision == rev0, "P997.RevO1.SteadyConstant_" + n);
                Assert.That(sw.Elapsed.TotalMilliseconds < 80.0, "P997.RevO1.FastSteady100f_" + n);

                // Swap indices 1 and 2 (works identically for 257 and 3000 lines!)
                var tmp = lines[1];
                lines[1] = lines[2];
                lines[2] = tmp;

                host.Sync(lines, LyricTimingKind.LineTimed, 2.0, 0.2, false, null, settings, null, "Sz" + n, "Artist", true, false, 1);
                Assert.That(host.CurrentLyricsRevision > rev0, "P997.RevO1.Swap1And2Detected_" + n);
            }
        }

        // 7.0 Tray 4-Tab Control Center & Direct 2/3/4/5 Color Count Selector
        static void TestTray4TabControlCenterAndDirectColorCountSelector()
        {
            var settings = new LightSettings { ColorCount = 2, ColorMode = "Custom", Album = false };
            var tray = new TrayFlyoutWindow();
            tray.ShowInTaskbar = false;
            tray.Left = -32000;
            tray.Top = -32000;
            tray.Show();
            try
            {
                tray.SyncState(new PlaybackSnapshot { Title = "Track", Artist = "Artist", IsPlaying = true }, settings, null);
                tray.SetExpanded(true, false);
                for (int t = 0; t < 4; t++)
                {
                    tray.SelectExpandedTabForTest(t);
                    Assert.That(tray.ActiveExpandedTabForTest == t, "P997.Tray.ExpandedTab_" + t);
                }

                // Direct color count transitions: 2 -> 5 -> 3 -> 2 -> 4 -> 5
                int[] seq = new[] { 5, 3, 2, 4, 5 };
                for (int i = 0; i < seq.Length; i++)
                {
                    tray.SelectColorCountForTest(seq[i]);
                    Assert.That(settings.ColorCount == seq[i], "P997.Tray.ColorCountSet_" + seq[i]);
                    Assert.That(tray.ActiveColorIndexForTest >= 0 && tray.ActiveColorIndexForTest < seq[i], "P997.Tray.ActiveIndexValid_" + seq[i]);
                }
            }
            finally { tray.Close(); }
        }

        // 8.4 Quick Controls Drawer Accessible on Light Studio Page
        static void TestQuickControlsDrawerAccessibleOnLightStudio()
        {
            var settings = new LightSettings();
            var win = new StudioWindow(settings);
            win.ShowInTaskbar = false;
            win.Left = -32000;
            win.Top = -32000;
            win.Width = 820;
            win.Height = 700;
            win.Show();
            try
            {
                win.SelectNavPage(1); // Light Studio
                win.UpdateLayout();
                Assert.That(win.IsQuickControlsButtonVisibleForTest, "P997.Drawer.VisibleOnLightStudio");
                win.ToggleQuickControlsForTest(true);
                win.UpdateLayout();
                Assert.That(win.IsQuickControlsOverlayDrawerForTest, "P997.Drawer.OpensOnLightStudio");

                // Also verify Color Studio is section 2 (NOT Temalar section 1!)
                win.SelectLightingSectionForVisualTest(2);
                Assert.That(win.ActiveLightSectionTitleForTest == "Renk Stüdyosu", "P997.UI.ColorStudioIsSection2");
            }
            finally { win.Close(); }
        }

        // 10.0 Live Animated Effect Previews genuinely render different frames across phase changes
        static void TestLiveAnimatedEffectPreviewsActuallyAnimate()
        {
            string[] animated = new[] { "Music Sync", "Aurora", "Spectrum", "Eclipse", "Photon" };
            for (int i = 0; i < animated.Length; i++)
            {
                var ctrl = new AnimatedEffectPreview(animated[i]) { Width = 120, Height = 36 };
                ctrl.Measure(new Size(120, 36));
                ctrl.Arrange(new Rect(0, 0, 120, 36));

                ctrl.SetPhaseForTest(0.0);
                ctrl.UpdateLayout();
                var f0 = new RenderTargetBitmap(120, 36, 96, 96, PixelFormats.Pbgra32);
                f0.Render(ctrl);

                ctrl.SetPhaseForTest(1.35);
                ctrl.UpdateLayout();
                var f1 = new RenderTargetBitmap(120, 36, 96, 96, PixelFormats.Pbgra32);
                f1.Render(ctrl);

                Assert.That(BitmapsDiffer(f0, f1), "P997.LiveFx.Animates_" + animated[i]);
            }
        }

        // 15.0 Atomic File.Replace & Rollback verification
        static void TestAtomicFileReplaceAndRollback()
        {
            string dir = MakeTempDir("atomic997");
            try
            {
                string target = Path.Combine(dir, "Ahenk.exe");
                string staged = Path.Combine(dir, "staged.exe");
                string backup = Path.Combine(dir, "backup.exe");
                File.WriteAllText(target, "OLD_V1");
                File.WriteAllText(staged, "NEW_V2");

                File.Replace(staged, target, backup, true);
                Assert.That(File.ReadAllText(target) == "NEW_V2", "P997.Atomic.TargetReplaced");
                Assert.That(File.ReadAllText(backup) == "OLD_V1", "P997.Atomic.BackupPreserved");

                // Rollback
                File.Replace(backup, target, null, true);
                Assert.That(File.ReadAllText(target) == "OLD_V1", "P997.Atomic.RollbackRestoredOld");
            }
            finally { CleanupDir(dir); }
        }

        static bool BitmapsDiffer(BitmapSource a, BitmapSource b)
        {
            int stride = a.PixelWidth * 4;
            byte[] pa = new byte[stride * a.PixelHeight];
            byte[] pb = new byte[stride * b.PixelHeight];
            a.CopyPixels(pa, stride, 0);
            b.CopyPixels(pb, stride, 0);
            int diff = 0;
            for (int i = 0; i < pa.Length; i += 8)
                if (Math.Abs(pa[i] - pb[i]) > 6) diff++;
            return diff > 12;
        }
    }
}
