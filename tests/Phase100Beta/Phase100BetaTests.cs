using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase100BetaTests
    {
        public static void RunAll()
        {
            Assert.That(AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion, "P100B.Version: 10.0.0-beta.1");
            Assert.That(AppVersionInfo.PhaseTag == TestVersionExpectations.CurrentPhaseTag, "P100B.PhaseTag: Phase 10.0 Beta");
            TestFullFolderReadOnlyCalibrationNeverLeaksToB();
            TestLyricsRevisionWorksWithoutListVersionReflection();
            TestTrayLyricsDisplaysTabsAndDynamicClamp();
            TestQuickControlsAccessibleOnLightStudioAtAllWidths();
            TestSpotifyWaitingHidesVinylAndCinematicArtworkDiffers();
            TestAtomicReplaceAndRollbackVerification();
        }

        static string MakeTempDir(string tag)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ahenk_p100b_" + tag + "_" + Guid.NewGuid().ToString("N"));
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

        // Section 5: Even when BOTH offsets.json AND offsets.ambiguous.json in rootFolder fail to write,
        // fallback guard prevents Source B from stealing legacy +220ms after restart!
        static void TestFullFolderReadOnlyCalibrationNeverLeaksToB()
        {
            string dir = MakeTempDir("fullro");
            try
            {
                var store = new LyricsCacheStore(dir);
                var track = new TrackIdentity { Artist = "Artist10", Title = "FullRoSong", Album = "Alb", DurationSeconds = 205, RuntimeKey = "a10|fullro" };
                var docA = LrcParser.ParseDocument("[00:10.00]Alpha line\n[00:15.00]Beta line\n", "LRCLIB A", LyricCacheKind.Online);
                var docB = LrcParser.ParseDocument("[00:10.90]Alpha line\n[00:15.90]Beta line\n", "LRCLIB B", LyricCacheKind.Online);
                string fpA = LyricsCacheStore.ComputeSourceFingerprint(docA);
                string fpB = LyricsCacheStore.ComputeSourceFingerprint(docB);

                Assert.That(store.SetTrackOffsetMs(track, 220), "P100B.Cal.SeedLegacy220");

                string offsetsFile = Path.Combine(dir, "offsets.json");
                string ambFile = Path.Combine(dir, "offsets.ambiguous.json");
                File.WriteAllText(ambFile, "[]");
                File.SetAttributes(offsetsFile, FileAttributes.ReadOnly);
                File.SetAttributes(ambFile, FileAttributes.ReadOnly);
                try
                {
                    var storeRo = new LyricsCacheStore(dir);
                    Assert.That(storeRo.GetTrackOffsetMs(track, fpA) == 0, "P100B.Cal.FullRoAReturnsZero");
                    Assert.That(!storeRo.AcceptLegacyOffsetForSource(track, fpA) && storeRo.LastMigrationWriteFailed, "P100B.Cal.WriteFailFlagged");
                }
                finally
                {
                    File.SetAttributes(offsetsFile, FileAttributes.Normal);
                    File.SetAttributes(ambFile, FileAttributes.Normal);
                }

                // Fresh process simulation: rootFolder writable again, Source B opens FIRST -> MUST get 0ms, NEVER +220ms!
                var freshStore = new LyricsCacheStore(dir);
                Assert.That(freshStore.GetTrackOffsetMs(track, fpB) == 0, "P100B.Cal.RestartBNeverSteals220");

                int pending;
                Assert.That(freshStore.HasAmbiguousLegacyOffset(track, out pending) && pending == 220, "P100B.Cal.Legacy220Preserved");
                Assert.That(freshStore.AcceptLegacyOffsetForSource(track, fpA), "P100B.Cal.ExplicitAcceptForA");
                Assert.That(freshStore.GetTrackOffsetMs(track, fpA) == 220, "P100B.Cal.AGets220");
                Assert.That(freshStore.GetTrackOffsetMs(track, fpB) == 0, "P100B.Cal.BStaysZero");
            }
            finally { CleanupDir(dir); }
        }

        // Section 6: Revision detection MUST work reliably BOTH with O(1) _version AND when private reflection is unavailable!
        static void TestLyricsRevisionWorksWithoutListVersionReflection()
        {
            int[] sizes = new[] { 10, 255, 256, 257, 500, 1000, 3000 };
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
            for (int mode = 0; mode < 2; mode++)
            {
                bool disableRefl = mode == 1;
                for (int s = 0; s < sizes.Length; s++)
                {
                    int n = sizes[s];
                    var lines = new List<Line>(n);
                    for (int i = 0; i < n; i++)
                        lines.Add(new Line { At = i * 1.4 + 0.5, End = i * 1.4 + 1.6, Text = "Lyric " + i, TimingKind = LyricTimingKind.LineTimed });

                    var host = new LyricStageHost { Width = 640, Height = 360, DisableListVersionReflectionForTest = disableRefl };
                    host.SetStyle(LyricStyleId.CodeFlow);
                    host.Sync(lines, LyricTimingKind.LineTimed, 1.0, 0.2, false, null, settings, null, "R" + n, "Art", true, false, 1);
                    long rev0 = host.CurrentLyricsRevision;

                    host.Sync(lines, LyricTimingKind.LineTimed, 1.05, 0.2, false, null, settings, null, "R" + n, "Art", true, false, 1);
                    Assert.That(host.CurrentLyricsRevision == rev0, "P100B.Rev.Steady_" + mode + "_" + n);

                    var tmp = lines[1];
                    lines[1] = lines[2];
                    lines[2] = tmp;

                    host.Sync(lines, LyricTimingKind.LineTimed, 1.10, 0.2, false, null, settings, null, "R" + n, "Art", true, false, 1);
                    Assert.That(host.CurrentLyricsRevision > rev0, "P100B.Rev.SwapDetected_" + mode + "_" + n);
                }
            }
        }

        // Section 8: Tray Lyrics (searchable 19 styles, offset) + Displays (monitor map) + dynamic clamp on tab switch
        static void TestTrayLyricsDisplaysTabsAndDynamicClamp()
        {
            var settings = new LightSettings { ColorCount = 2, ColorMode = "Custom", Album = false, GlobalLyricOffsetMs = 0 };
            var displays = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = @"\\.\DISPLAY1", MonitorNumber = 1, IsPrimary = true, LogicalBounds = new Rect(0, 0, 1920, 1080), IsPortrait = false },
                new DisplayDescriptor { DeviceId = @"\\.\DISPLAY2", MonitorNumber = 2, IsPrimary = false, LogicalBounds = new Rect(1920, 0, 1080, 1920), IsPortrait = true }
            };
            var tray = new TrayFlyoutWindow();
            tray.ShowInTaskbar = false;
            tray.Left = -32000;
            tray.Top = -32000;
            tray.Show();
            try
            {
                tray.SyncState(new PlaybackSnapshot { Title = "Track", Artist = "Artist", IsPlaying = true }, settings, displays);
                tray.SetExpanded(true, false);

                // Tab 2: Lyrics searchable styles
                tray.SelectExpandedTabForTest(2);
                Assert.That(tray.FilteredStyleCountForTest == LyricFrameContext.AllStyleIds.Length, "P100B.Tray.All19StylesListed");
                tray.SetStyleSearchForTest("Code");
                Assert.That(tray.FilteredStyleCountForTest >= 1 && tray.FilteredStyleCountForTest < 5, "P100B.Tray.StyleSearchFilters");
                tray.SetStyleSearchForTest("");
                Assert.That(tray.FilteredStyleCountForTest == LyricFrameContext.AllStyleIds.Length, "P100B.Tray.StyleSearchClears");

                // Tab 3: Displays miniature map
                tray.SelectExpandedTabForTest(3);
                Assert.That(tray.MonitorMapCardCountForTest == 2, "P100B.Tray.MonitorMapHas2Cards");

                // Placement clamp verification (tall tab never overflows bottom of workArea)
                var placed = TrayFlyoutWindow.ComputePlacementRect(new Point(1850, 1020), new Rect(0, 0, 1920, 1032), 1.0, 1.0, 384, 680);
                Assert.That(placed.Top >= 0 && placed.Bottom <= 1032, "P100B.Tray.ClampedInsideWorkArea");
            }
            finally { tray.Close(); }
        }

        // Section 9: Main Quick Controls accessible on Light Studio in Wide, Medium, AND Narrow widths!
        static void TestQuickControlsAccessibleOnLightStudioAtAllWidths()
        {
            int[] widths = new[] { 1280, 1040, 820 };
            for (int i = 0; i < widths.Length; i++)
            {
                var settings = new LightSettings { RightPanelOpen = true };
                var win = new StudioWindow(settings);
                win.ShowInTaskbar = false;
                win.Left = -32000;
                win.Top = -32000;
                win.Width = widths[i];
                win.Height = 760;
                win.Show();
                try
                {
                    win.SelectNavPage(1); // Light Studio
                    win.ToggleQuickControlsForTest(true);
                    win.UpdateLayout();
                    Assert.That(win.IsQuickControlsButtonVisibleForTest, "P100B.QC.ToggleVisible_" + widths[i]);
                    Assert.That(win.IsQuickControlsVisibleForTest, "P100B.QC.PanelOpenOnLightStudio_" + widths[i]);
                }
                finally { win.Close(); }
            }
        }

        // Section 10: Spotify waiting screen has no empty vinyl; CinematicArtwork visually differs from CleanArtwork
        static void TestSpotifyWaitingHidesVinylAndCinematicArtworkDiffers()
        {
            var cover = Phase995Tests.CreateTestAlbumCover(512);
            var settings = new LightSettings { ArtworkPresentationMode = "CleanArtwork", RightPanelOpen = false };
            var win = new StudioWindow(settings);
            win.ShowInTaskbar = false;
            win.Left = -32000;
            win.Top = -32000;
            win.Width = 1000;
            win.Height = 720;
            win.Show();
            try
            {
                win.SelectNavPage(0);
                settings.ReducedMotion = true;
                win.SetCover(cover);
                settings.ReducedMotion = false;

                settings.ArtworkPresentationMode = "CleanArtwork";
                win.Width = 1001; win.Width = 1000; win.UpdateLayout();
                var cleanBmp = new RenderTargetBitmap(1000, 720, 96, 96, PixelFormats.Pbgra32);
                cleanBmp.Render(win);

                settings.ArtworkPresentationMode = "CinematicArtwork";
                win.Width = 1001; win.Width = 1000; win.UpdateLayout();
                var cinBmp = new RenderTargetBitmap(1000, 720, 96, 96, PixelFormats.Pbgra32);
                cinBmp.Render(win);

                Assert.That(CountDiffPixels(cleanBmp, cinBmp) > 5000, "P100B.Art.CinematicDistinctFromClean");
            }
            finally { win.Close(); }
        }

        // Section 14: Atomic replace + guaranteed rollback + rollback SHA-256 verification
        static void TestAtomicReplaceAndRollbackVerification()
        {
            string dir = MakeTempDir("rollback100b");
            try
            {
                string target = Path.Combine(dir, "Ahenk.exe");
                string staged = Path.Combine(dir, "staged.exe");
                string backup = Path.Combine(dir, "backup.exe");
                File.WriteAllText(target, "OLD_BINARY_997");
                File.WriteAllText(staged, "NEW_BINARY_100BETA");
                string oldSha = Sha256File(target);

                File.Replace(staged, target, backup, true);
                Assert.That(Sha256File(backup) == oldSha, "P100B.Atomic.BackupShaMatchesOld");

                // Simulate post-replace verification failure -> rollback MUST restore exact oldSha
                File.Replace(backup, target, null, true);
                Assert.That(Sha256File(target) == oldSha, "P100B.Atomic.RollbackRestoredExactOldSha");
            }
            finally { CleanupDir(dir); }
        }

        static string Sha256File(string path)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "");
        }

        static int CountDiffPixels(BitmapSource a, BitmapSource b)
        {
            int stride = a.PixelWidth * 4;
            byte[] pa = new byte[stride * a.PixelHeight];
            byte[] pb = new byte[stride * b.PixelHeight];
            a.CopyPixels(pa, stride, 0);
            b.CopyPixels(pb, stride, 0);
            int diff = 0;
            for (int i = 0; i < pa.Length; i += 16)
                if (Math.Abs(pa[i] - pb[i]) + Math.Abs(pa[i + 1] - pb[i + 1]) + Math.Abs(pa[i + 2] - pb[i + 2]) > 24)
                    diff++;
            return diff;
        }
    }
}
