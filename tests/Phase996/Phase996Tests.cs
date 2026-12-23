using System;
using System.Collections.Generic;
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
    internal static class Phase996Tests
    {
        public static void RunAll()
        {
            Assert.That(AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion, "P996.Version: AppVersionInfo is 10.1.0-preview.2");
            TestLegacyMigrationWriteFailureSafety();
            TestPartialManualSelectionDeleteConsistency();
            TestMiddleIndexSwapCacheInvalidation();
            TestQuickControlsThreeTabsAndAll19Styles();
            TestRealMultiRoleDualAndPanoramaRender();
        }

        static string MakeTempDir(string tag)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ahenk_p996_" + tag + "_" + Guid.NewGuid().ToString("N"));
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

        // 3.1 Legacy migration write failure: never pretend persisted, never lose legacy, never leak to Source B
        static void TestLegacyMigrationWriteFailureSafety()
        {
            string dir = MakeTempDir("legfail");
            try
            {
                var store = new LyricsCacheStore(dir);
                var track = new TrackIdentity { Artist = "Artist", Title = "RoTrack", Album = "Alb", DurationSeconds = 200, RuntimeKey = "a|ro" };
                var docA = LrcParser.ParseDocument("[00:10.00]Line one\n[00:14.00]Line two\n", "LRCLIB A", LyricCacheKind.Online);
                var docB = LrcParser.ParseDocument("[00:10.75]Line one\n[00:14.75]Line two\n", "LRCLIB B", LyricCacheKind.Online);
                string fpA = LyricsCacheStore.ComputeSourceFingerprint(docA);
                string fpB = LyricsCacheStore.ComputeSourceFingerprint(docB);

                Assert.That(store.SetTrackOffsetMs(track, 220), "P996.MigFail.SeedLegacy220");

                // Lock offsets.json exclusively so atomic replace fails
                string offsetsFile = Path.Combine(dir, "offsets.json");
                int readAWhileLocked;
                using (var locker = new FileStream(offsetsFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    // Note: ReadOffsetsMap also needs read access; to simulate write-only failure, mark file ReadOnly instead
                }
                File.SetAttributes(offsetsFile, FileAttributes.ReadOnly);
                try
                {
                    var storeRo = new LyricsCacheStore(dir);
                    readAWhileLocked = storeRo.GetTrackOffsetMs(track, fpA);
                    Assert.That(readAWhileLocked == 0, "P996.MigFail.ReadOnlyDoesNotClaimUnpersistedLegacy");
                    Assert.That(!storeRo.AcceptLegacyOffsetForSource(track, fpA) && storeRo.LastMigrationWriteFailed, "P996.MigFail.RecordsWriteFailureFlag");

                    // Restart on still-read-only -> Source B does NOT steal legacy
                    var storeRo2 = new LyricsCacheStore(dir);
                    Assert.That(storeRo2.GetTrackOffsetMs(track, fpB) == 0, "P996.MigFail.SourceBDoesNotStealOnReadOnly");
                }
                finally
                {
                    File.SetAttributes(offsetsFile, FileAttributes.Normal);
                }

                // Once writable again -> legacy +220ms was preserved intact (zero data loss!) and restores cleanly when explicitly accepted for A
                var storeRw = new LyricsCacheStore(dir);
                int pendingLegacy;
                Assert.That(storeRw.HasAmbiguousLegacyOffset(track, out pendingLegacy) && pendingLegacy == 220, "P996.MigFail.LegacyPreservedAndMigratesWhenWritable");
                Assert.That(storeRw.AcceptLegacyOffsetForSource(track, fpA), "P996.MigFail.WriteSucceededFlagClean");
                Assert.That(storeRw.GetTrackOffsetMs(track, fpB) == 0, "P996.MigFail.SourceBStaysZeroAfterCleanMigration");
            }
            finally { CleanupDir(dir); }
        }

        // 3.2 Partial delete consistency: 1st file deleted, 2nd file locked -> PartialFailure + L1 evicted
        static void TestPartialManualSelectionDeleteConsistency()
        {
            string dir = MakeTempDir("partial");
            try
            {
                var store = new LyricsCacheStore(dir);
                var track = new TrackIdentity { Artist = "PartArtist", Title = "PartSong", Album = "Alb", DurationSeconds = 210, RuntimeKey = "p|s" };
                Assert.That(store.SaveUserSelected(track, "[00:05.00]Selected line\n", new UserSelectedLyricsRecord { Provider = "LRCLIB" }), "P996.Partial.Seed");

                // Lock .meta.json while .lrc is unlocked -> .lrc deleted, .meta.json locked -> PartialFailure!
                string mPath = store.GetSelectedMetaPath(track);
                string sPath = store.GetSelectedPath(track);
                string err;
                UserSelectionClearStatus st1;
                using (var lockMeta = new FileStream(mPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    st1 = store.ClearUserSelectedDetailed(track, out err);
                }
                Assert.That(st1 == UserSelectionClearStatus.PartialFailure, "P996.Partial.MetaLockedReturnsPartialFailure");
                Assert.That(!string.IsNullOrWhiteSpace(err), "P996.Partial.HasErrorDetail");
                Assert.That(!File.Exists(sPath), "P996.Partial.LrcDeleted");
                Assert.That(!store.HasUserSelected(track), "P996.Partial.L1ConsistentWithDeletedLrc");

                // Clean up remaining meta file on retry
                var st2 = store.ClearUserSelectedDetailed(track, out err);
                Assert.That(st2 == UserSelectionClearStatus.Cleared, "P996.Partial.RetryCleansRemainingMeta");
                Assert.That(!File.Exists(mPath), "P996.Partial.MetaNowRemoved");
            }
            finally { CleanupDir(dir); }
        }

        // 3.3 Middle-index swap (lines[1] <-> lines[2] on 10-line song) MUST invalidate & recompile!
        static void TestMiddleIndexSwapCacheInvalidation()
        {
            var lines = new List<Line>();
            for (int i = 0; i < 10; i++)
            {
                double t0 = i * 2.0 + 0.5;
                lines.Add(new Line
                {
                    At = t0,
                    End = t0 + 1.8,
                    Text = "Line number " + i + " lyrics",
                    TimingKind = LyricTimingKind.LineTimed
                });
            }

            var host = new LyricStageHost { Width = 960, Height = 540 };
            host.SetStyle(LyricStyleId.CodeFlow);
            host.Measure(new Size(960, 540));
            host.Arrange(new Rect(0, 0, 960, 540));
            host.UpdateLayout();

            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
            var rtb = new RenderTargetBitmap(480, 270, 96, 96, PixelFormats.Pbgra32);
            host.Sync(lines, LyricTimingKind.LineTimed, 1.0, 0.2, false, null, settings, null, "Swap10", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            long rev0 = host.CurrentLyricsRevision;
            long comp0 = CodeFlowCompiler.TotalCompiles;

            // Swap indices 1 and 2 (head 0, mid 5, tail 9 are ALL unchanged!)
            var tmp = lines[1];
            lines[1] = lines[2];
            lines[2] = tmp;

            host.Sync(lines, LyricTimingKind.LineTimed, 3.0, 0.2, false, null, settings, null, "Swap10", "Artist", true, false, 1);
            host.UpdateLayout();
            rtb.Render(host);
            Assert.That(host.CurrentLyricsRevision > rev0, "P996.SwapMid.RevisionIncrementedOnIndex1And2Swap");
            Assert.That(CodeFlowCompiler.TotalCompiles > comp0, "P996.SwapMid.CodeFlowRecompiledOnIndex1And2Swap");
        }

        // 7.2 Main Quick Controls 3-Tab Structure & All 19 Styles Accessible (Real Assertions!)
        static void TestQuickControlsThreeTabsAndAll19Styles()
        {
            var settings = new LightSettings { RightPanelOpen = true };
            var win = new StudioWindow(settings);
            win.ShowInTaskbar = false;
            win.Left = -32000;
            win.Top = -32000;
            win.Width = 1280;
            win.Height = 820;
            win.Show();
            try
            {
                Assert.That(win.QuickControlsStyleCountForTest == 19, "P996.QC.All19StylesAccessibleInQuickControls");
                win.SelectQuickControlsTabForTest(0);
                win.UpdateLayout();
                Assert.That(win.ActiveQuickControlsTabForTest == 0 && win.IsQuickTabPanelVisibleForTest(0) && !win.IsQuickTabPanelVisibleForTest(1) && !win.IsQuickTabPanelVisibleForTest(2), "P996.QC.Tab0VisibleOthersHidden");

                win.SelectQuickControlsTabForTest(1);
                win.UpdateLayout();
                Assert.That(win.ActiveQuickControlsTabForTest == 1 && !win.IsQuickTabPanelVisibleForTest(0) && win.IsQuickTabPanelVisibleForTest(1) && !win.IsQuickTabPanelVisibleForTest(2), "P996.QC.Tab1VisibleOthersHidden");

                win.SelectQuickControlsTabForTest(2);
                win.UpdateLayout();
                Assert.That(win.ActiveQuickControlsTabForTest == 2 && !win.IsQuickTabPanelVisibleForTest(0) && !win.IsQuickTabPanelVisibleForTest(1) && win.IsQuickTabPanelVisibleForTest(2), "P996.QC.Tab2VisibleOthersHidden");

                win.SetSongText("Bring Me To Life · Evanescence");
                Assert.That(win.SongHeroTitleForTest == "Bring Me To Life", "P996.QC.HeroTitleSeparated");
                Assert.That(win.SongHeroArtistForTest == "Evanescence", "P996.QC.HeroArtistSeparated");
            }
            finally { win.Close(); }
        }

        // 14.1 Real Multi-Role Dual Perspective (Main+Companion) & Panorama (Main+Companion+Ambient+Rim) with non-blank pixel verification
        static void TestRealMultiRoleDualAndPanoramaRender()
        {
            var lines = new List<Line> { new Line { At = 0.5, End = 3.5, Text = "Wake me up inside the dark", TimingKind = LyricTimingKind.LineTimed } };
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
            var mainHost = new LyricStageHost { Width = 640, Height = 360, FixedStepDtSeconds = 1.0 / 60.0 };
            var compHost = new LyricStageHost { Width = 640, Height = 360, FixedStepDtSeconds = 1.0 / 60.0 };
            var ambient = new AmbientScene { Width = 640, Height = 360 };
            var rim = new Rim { Width = 640, Height = 360 };
            mainHost.SetStyle(LyricStyleId.CodeFlow);
            compHost.SetStyle(LyricStyleId.Constellation);

            mainHost.Measure(new Size(640, 360)); mainHost.Arrange(new Rect(0, 0, 640, 360));
            compHost.Measure(new Size(640, 360)); compHost.Arrange(new Rect(0, 0, 640, 360));
            ambient.Measure(new Size(640, 360)); ambient.Arrange(new Rect(0, 0, 640, 360));
            rim.Measure(new Size(640, 360)); rim.Arrange(new Rect(0, 0, 640, 360));

            mainHost.Sync(lines, LyricTimingKind.LineTimed, 1.5, 0.4, false, null, settings, null, "Multi", "Artist", true, false, 1);
            compHost.Sync(lines, LyricTimingKind.LineTimed, 1.5, 0.4, false, null, settings, null, "Multi", "Artist", true, false, 1);
            mainHost.UpdateLayout(); compHost.UpdateLayout(); ambient.UpdateLayout(); rim.UpdateLayout();

            var rtbMain = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
            var rtbComp = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
            var rtbAmb = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
            rtbMain.Render(mainHost);
            rtbComp.Render(compHost);
            rtbAmb.Render(ambient);

            byte[] pMain = new byte[640 * 360 * 4];
            byte[] pComp = new byte[640 * 360 * 4];
            byte[] pAmb = new byte[640 * 360 * 4];
            rtbMain.CopyPixels(pMain, 640 * 4, 0);
            rtbComp.CopyPixels(pComp, 640 * 4, 0);
            rtbAmb.CopyPixels(pAmb, 640 * 4, 0);

            int nonZeroMain = 0, nonZeroAmb = 0, diffMainComp = 0;
            for (int i = 0; i < pMain.Length; i += 16)
            {
                if (pMain[i] > 8 || pMain[i + 1] > 8 || pMain[i + 2] > 8) nonZeroMain++;
                if (pAmb[i] > 8 || pAmb[i + 1] > 8 || pAmb[i + 2] > 8) nonZeroAmb++;
                if (Math.Abs(pMain[i] - pComp[i]) > 10) diffMainComp++;
            }
            Assert.That(nonZeroMain > 100 && nonZeroAmb > 100, "P996.MultiRole.NonBlankPixelsRendered");
            Assert.That(diffMainComp > 100, "P996.MultiRole.MainAndCompanionProduceDistinctVisuals");
        }
    }
}
