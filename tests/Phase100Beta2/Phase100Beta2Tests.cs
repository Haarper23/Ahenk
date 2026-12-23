using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase100Beta2Tests
    {
        public static void RunAll()
        {
            Assert.That(AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion, "P100B2.Version: 10.0.0-beta.2");
            Assert.That(AppVersionInfo.PhaseTag == TestVersionExpectations.CurrentPhaseTag, "P100B2.PhaseTag: Phase 10.0 Beta 2");
            TestTrayPerTrackCalibrationMatrixAtoJ();
            TestFontSizeCanonical16To64RoundTripAndMigration();
            TestCanonicalMonitorRolesAndDisabledMotorExclusion12Cases();
            TestLegacyCalibrationZeroTempDependencyAndManualRecovery();
        }

        static string MakeTempDir(string tag)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ahenk_p100b2_" + tag + "_" + Guid.NewGuid().ToString("N"));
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

        // Section 1: Mandatory Tests A..J through real Tray event -> Coordinator helper -> Storage -> Reload
        static void TestTrayPerTrackCalibrationMatrixAtoJ()
        {
            string dir = MakeTempDir("traycal");
            try
            {
                var store = new LyricsCacheStore(dir);
                var trackA = new TrackIdentity { Artist = "Evanescence", Title = "Bring Me To Life", Album = "Fallen", DurationSeconds = 236, RuntimeKey = "evan|bmtl|fallen" };
                var trackB = new TrackIdentity { Artist = "2Pac", Title = "All Eyez On Me", Album = "All Eyez On Me", DurationSeconds = 307, RuntimeKey = "2pac|aeom|orig" };
                var trackA2 = new TrackIdentity { Artist = "Evanescence", Title = "Bring Me To Life", Album = "Synthesis", DurationSeconds = 258, RuntimeKey = "evan|bmtl|synth" };

                var docA = LrcParser.ParseDocument("[00:10.00]Wake me up\n[00:14.00]Save me\n", "LRCLIB", LyricCacheKind.Online);
                var docB = LrcParser.ParseDocument("[00:12.00]Big Syke\n[00:16.00]All eyez\n", "LRCLIB", LyricCacheKind.Online);
                var docA2 = LrcParser.ParseDocument("[00:11.20]Wake me up\n[00:15.20]Save me\n", "LRCLIB", LyricCacheKind.Online);
                string fpA = LyricsCacheStore.ComputeSourceFingerprint(docA);
                string fpB = LyricsCacheStore.ComputeSourceFingerprint(docB);
                string fpA2 = LyricsCacheStore.ComputeSourceFingerprint(docA2);

                var settings = new LightSettings { GlobalLyricOffsetMs = 0 };
                var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
                tray.Show();
                try
                {
                    TrackIdentity activeTrack = trackA;
                    string activeFp = fpA;
                    int activeTrackOffset = 0;
                    string lastReject = "";

                    tray.OffsetAdjustRequested += delta =>
                    {
                        StudioCoordinator.TryApplyTrayTrackOffset(store, activeTrack, activeFp, tray.BoundTrackKey, ref activeTrackOffset, delta, out lastReject);
                        tray.SetOffsetBreakdown(settings.GlobalLyricOffsetMs, 0, activeTrackOffset, activeTrack.RuntimeKey);
                    };
                    tray.OffsetResetRequested += delegate
                    {
                        StudioCoordinator.TryResetTrayTrackOffset(store, activeTrack, activeFp, tray.BoundTrackKey, ref activeTrackOffset, out lastReject);
                        tray.SetOffsetBreakdown(settings.GlobalLyricOffsetMs, 0, activeTrackOffset, activeTrack.RuntimeKey);
                    };

                    // A: Track A -> +200 ms via Tray (+100 x 2)
                    tray.SyncState(new PlaybackSnapshot { Key = trackA.RuntimeKey, Title = trackA.Title, Artist = trackA.Artist, IsPlaying = true }, settings, null);
                    tray.SetOffsetBreakdown(settings.GlobalLyricOffsetMs, 0, activeTrackOffset, trackA.RuntimeKey);
                    tray.SimulateOffsetButtonClick(100);
                    tray.SimulateOffsetButtonClick(100);
                    Assert.That(activeTrackOffset == 200, "P100B2.Cal.A_TrackA200");
                    Assert.That(settings.GlobalLyricOffsetMs == 0, "P100B2.Cal.A_GlobalUntouched");
                    Assert.That(tray.OffsetBreakdownTextForTest.Contains("Bu şarkı: +200 ms") && tray.OffsetBreakdownTextForTest.Contains("Genel: 0 ms"), "P100B2.Cal.A_TrayBreakdownText");

                    // B: Switch to Track B -> MUST be 0 ms
                    activeTrack = trackB; activeFp = fpB;
                    activeTrackOffset = store.GetTrackOffsetMs(trackB, fpB);
                    tray.SyncState(new PlaybackSnapshot { Key = trackB.RuntimeKey, Title = trackB.Title, Artist = trackB.Artist, IsPlaying = true }, settings, null);
                    tray.SetOffsetBreakdown(settings.GlobalLyricOffsetMs, 0, activeTrackOffset, trackB.RuntimeKey);
                    Assert.That(activeTrackOffset == 0, "P100B2.Cal.B_TrackBZero");

                    // C: Back to Track A -> +200 ms preserved
                    Assert.That(store.GetTrackOffsetMs(trackA, fpA) == 200, "P100B2.Cal.C_TrackAPreserved200");

                    // D: Track B -> -150 ms (-100, -50)
                    tray.SimulateOffsetButtonClick(-100);
                    tray.SimulateOffsetButtonClick(-50);
                    Assert.That(activeTrackOffset == -150, "P100B2.Cal.D_TrackBNeg150");
                    Assert.That(settings.GlobalLyricOffsetMs == 0, "P100B2.Cal.D_GlobalStillZero");

                    // E: Track A still +200 ms
                    Assert.That(store.GetTrackOffsetMs(trackA, fpA) == 200, "P100B2.Cal.E_TrackAStill200");

                    // H: Global +50 ms while A is +200 ms -> Total +250 ms
                    settings.GlobalLyricOffsetMs = 50;
                    tray.SetOffsetBreakdown(settings.GlobalLyricOffsetMs, 0, 200, trackA.RuntimeKey);
                    Assert.That(tray.OffsetBreakdownTextForTest.Contains("Toplam: +250 ms"), "P100B2.Cal.H_Total250");
                    settings.GlobalLyricOffsetMs = 0;

                    // I: Stale tray track key during track transition MUST NOT write to Track B
                    activeTrack = trackB; activeFp = fpB; activeTrackOffset = -150;
                    // Tray still bound to trackA key while coordinator moved to trackB
                    tray.SetOffsetBreakdown(0, 0, 200, trackA.RuntimeKey);
                    tray.SimulateOffsetButtonClick(100);
                    Assert.That(activeTrackOffset == -150 && store.GetTrackOffsetMs(trackB, fpB) == -150, "P100B2.Cal.I_StaleRejected");

                    // Unverified empty track identity MUST NOT write
                    int dummy = 0;
                    string rej;
                    bool appliedEmpty = StudioCoordinator.TryApplyTrayTrackOffset(store, new TrackIdentity(), fpA, "", ref dummy, 100, out rej) == StudioCoordinator.TrayOffsetResult.AppliedAndSaved;
                    Assert.That(!appliedEmpty && dummy == 0, "P100B2.Cal.UnverifiedIdentityRejected");

                    // J: Same title, different album recording MUST NOT inherit Track A's +200 ms
                    Assert.That(store.GetTrackOffsetMs(trackA2, fpA2) == 0, "P100B2.Cal.J_DifferentAlbumIsolated");

                    // F: Reset Track A -> Track B stays -150 ms
                    activeTrack = trackA; activeFp = fpA; activeTrackOffset = 200;
                    tray.SetOffsetBreakdown(0, 0, 200, trackA.RuntimeKey);
                    tray.SimulateOffsetResetClick();
                    Assert.That(activeTrackOffset == 0 && store.GetTrackOffsetMs(trackA, fpA) == 0, "P100B2.Cal.F_ResetAZero");
                    Assert.That(store.GetTrackOffsetMs(trackB, fpB) == -150, "P100B2.Cal.F_TrackBUntouched");

                    // G: Restart (new LyricsCacheStore) -> persisted values preserved
                    var reloaded = new LyricsCacheStore(dir);
                    Assert.That(reloaded.GetTrackOffsetMs(trackA, fpA) == 0, "P100B2.Cal.G_ReloadAZero");
                    Assert.That(reloaded.GetTrackOffsetMs(trackB, fpB) == -150, "P100B2.Cal.G_ReloadBNeg150");
                }
                finally { tray.Close(); }
            }
            finally { CleanupDir(dir); }
        }

        // Section 2: Canonical 16..64 Font Size round-trip + 20x Tray open/close + Beta 1 broken multiplier migration
        static void TestFontSizeCanonical16To64RoundTripAndMigration()
        {
            int[] values = new[] { 16, 24, 30, 39, 48, 64 };
            var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
            tray.Show();
            try
            {
                for (int i = 0; i < values.Length; i++)
                {
                    int target = values[i];
                    var s = new LightSettings { LyricSize = 30 };
                    tray.SyncState(new PlaybackSnapshot { Title = "T", Artist = "A", IsPlaying = true }, s, null);
                    tray.SimulateFontSizeEdit(target);
                    Assert.That(Math.Abs(s.LyricSize - target) < 0.01, "P100B2.Font.TrayWritesExact_" + target);

                    var reloaded = RoundTripJson(s);
                    Assert.That(Math.Abs(reloaded.LyricSize - target) < 0.01, "P100B2.Font.SaveReloadExact_" + target);

                    tray.SyncState(new PlaybackSnapshot { Title = "T", Artist = "A", IsPlaying = true }, reloaded, null);
                    Assert.That(Math.Abs(tray.FontSizeSliderValueForTest - target) < 0.01, "P100B2.Font.TrayReadsExact_" + target);
                }

                // 20x Tray open/close sync cycles must NEVER drift default 30
                var s30 = new LightSettings { LyricSize = 30 };
                for (int c = 0; c < 20; c++)
                {
                    tray.SyncState(new PlaybackSnapshot { Title = "T", Artist = "A" }, s30, null);
                    tray.SetExpanded(c % 2 == 0, false);
                }
                Assert.That(Math.Abs(s30.LyricSize - 30.0) < 0.01 && Math.Abs(tray.FontSizeSliderValueForTest - 30.0) < 0.01, "P100B2.Font.NoDriftAfter20Cycles");

                // Safe migration of Beta 1 broken 0.7..1.5 values without touching valid 16..64 values
                Assert.That(Math.Abs(LightSettings.NormalizeLyricSize(1.0) - 30.0) < 0.01, "P100B2.Font.Migrate1_0To30");
                Assert.That(Math.Abs(LightSettings.NormalizeLyricSize(1.5) - 45.0) < 0.01, "P100B2.Font.Migrate1_5To45");
                Assert.That(Math.Abs(LightSettings.NormalizeLyricSize(0.7) - 21.0) < 0.01, "P100B2.Font.Migrate0_7To21");
                Assert.That(Math.Abs(LightSettings.NormalizeLyricSize(10.0) - 16.0) < 0.01, "P100B2.Font.ClampMin16");
                Assert.That(Math.Abs(LightSettings.NormalizeLyricSize(99.0) - 64.0) < 0.01, "P100B2.Font.ClampMax64");
            }
            finally { tray.Close(); }
        }

        // Section 3: 12 Mandatory Monitor Role Tests verifying real MultiDisplayCoordinator ActiveViewports & AssignedRole
        static void TestCanonicalMonitorRolesAndDisabledMotorExclusion12Cases()
        {
            var d1 = new DisplayDescriptor { DeviceId = @"\\.\DISP1", MonitorNumber = 1, IsPrimary = true, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(0, 0, 1920, 1080), PhysicalBounds = new Rect(0, 0, 1920, 1080) };
            var d2 = new DisplayDescriptor { DeviceId = @"\\.\DISP2", MonitorNumber = 2, IsPrimary = false, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(1920, 0, 1080, 1920), PhysicalBounds = new Rect(1920, 0, 1080, 1920), IsPortrait = true };
            var d3 = new DisplayDescriptor { DeviceId = @"\\.\DISP3", MonitorNumber = 3, IsPrimary = false, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(-1920, 0, 1920, 1080), PhysicalBounds = new Rect(-1920, 0, 1920, 1080) };

            using (var coord = new MultiDisplayCoordinator())
            {
                // 1. Single monitor Main (preserves CodeFlow!)
                var s1 = new LightSettings { MultiDisplayMode = "Studio", LyricStyle = "CodeFlow" };
                s1.StudioRoles[d1.DeviceId] = "Main";
                coord.RebuildWithDisplays(new[] { d1 }, s1);
                Assert.That(coord.CurrentTopology.ActiveViewports.Count == 1 && coord.CurrentTopology.ActiveViewports[0].AssignedRole == "CodeFlow", "P100B2.Role.1_SingleMainPreservesCodeFlow");

                // 2. Dual monitors Main + Companion
                var s2 = new LightSettings { MultiDisplayMode = "Studio", LyricStyle = "CodeFlow", SelectedDisplayIds = new List<string> { d1.DeviceId, d2.DeviceId } };
                s2.StudioRoles[d1.DeviceId] = "Main";
                s2.StudioRoles[d2.DeviceId] = "Companion";
                coord.RebuildWithDisplays(new[] { d1, d2 }, s2);
                Assert.That(coord.CurrentTopology.ActiveViewports.Count == 2, "P100B2.Role.2_DualCount");
                Assert.That(FindRole(coord, d1.DeviceId) == "CodeFlow" && FindRole(coord, d2.DeviceId) == "Constellation", "P100B2.Role.2_DualMainAndCompanion");

                // 3. Triple monitors Main + Companion + Ambient
                var s3 = new LightSettings { MultiDisplayMode = "Studio", LyricStyle = "CodeFlow", SelectedDisplayIds = new List<string> { d1.DeviceId, d2.DeviceId, d3.DeviceId } };
                s3.StudioRoles[d1.DeviceId] = "Main";
                s3.StudioRoles[d2.DeviceId] = "Companion";
                s3.StudioRoles[d3.DeviceId] = "Ambient";
                coord.RebuildWithDisplays(new[] { d1, d2, d3 }, s3);
                Assert.That(coord.CurrentTopology.ActiveViewports.Count == 3 && FindRole(coord, d3.DeviceId) == "Ambient", "P100B2.Role.3_TripleMainCompAmb");

                // 4. 3rd display Disabled -> MUST be excluded from ActiveViewports!
                s3.StudioRoles[d3.DeviceId] = "Disabled";
                coord.RebuildWithDisplays(new[] { d1, d2, d3 }, s3);
                Assert.That(coord.CurrentTopology.ActiveViewports.Count == 2 && FindRole(coord, d3.DeviceId) == null, "P100B2.Role.4_ThirdDisabledExcluded");

                // 5. 2nd display Disabled -> only d1 active
                s3.StudioRoles[d2.DeviceId] = "Disabled";
                coord.RebuildWithDisplays(new[] { d1, d2, d3 }, s3);
                Assert.That(coord.CurrentTopology.ActiveViewports.Count == 1 && FindRole(coord, d1.DeviceId) == "CodeFlow", "P100B2.Role.5_SecondDisabledOnlyPrimaryActive");

                // 6 & 7. Re-enable 3rd display as Album -> returns as AlbumCanvas
                s3.StudioRoles[d3.DeviceId] = "Album";
                coord.RebuildWithDisplays(new[] { d1, d2, d3 }, s3);
                Assert.That(coord.CurrentTopology.ActiveViewports.Count == 2 && FindRole(coord, d3.DeviceId) == "AlbumCanvas", "P100B2.Role.7_ReEnabledAlbumCanvas");

                // 8. Move Main role to d3, Mirror on d1
                s3.StudioRoles[d1.DeviceId] = "Mirror";
                s3.StudioRoles[d3.DeviceId] = "Main";
                coord.RebuildWithDisplays(new[] { d1, d2, d3 }, s3);
                Assert.That(FindRole(coord, d3.DeviceId) == "CodeFlow" && FindRole(coord, d1.DeviceId) == "Mirror", "P100B2.Role.8_MoveMainToD3");

                // 9. Portrait monitor assigned Companion in DualPerspective
                var sDual = new LightSettings { MultiDisplayMode = "DualPerspective", LyricStyle = "CodeFlow", SelectedDisplayIds = new List<string> { d1.DeviceId, d2.DeviceId } };
                sDual.DualRoles[d1.DeviceId] = "Main";
                sDual.DualRoles[d2.DeviceId] = "Companion";
                coord.RebuildWithDisplays(new[] { d1, d2 }, sDual);
                Assert.That(FindRole(coord, d1.DeviceId) == "CodeFlow" && FindRole(coord, d2.DeviceId) == "Constellation", "P100B2.Role.9_PortraitCompanion");

                // 10. Disconnect d2 then reconnect d2 -> role preserved
                coord.RebuildWithDisplays(new[] { d1 }, sDual);
                Assert.That(coord.CurrentTopology.ActiveViewports.Count == 1, "P100B2.Role.10_DisconnectedCount1");
                coord.RebuildWithDisplays(new[] { d1, d2 }, sDual);
                Assert.That(coord.CurrentTopology.ActiveViewports.Count == 2 && FindRole(coord, d2.DeviceId) == "Constellation", "P100B2.Role.10_ReconnectedRoleRestored");

                // 11 & 12. Legacy Turkish role strings ("Ana", "Eşlikçi", "Kapalı") migrate on Save/Reload
                var sTr = new LightSettings { MultiDisplayMode = "Studio", LyricStyle = "CodeFlow", SelectedDisplayIds = new List<string> { d1.DeviceId, d2.DeviceId, d3.DeviceId } };
                sTr.StudioRoles[d1.DeviceId] = "Ana";
                sTr.StudioRoles[d2.DeviceId] = "Eşlikçi";
                sTr.StudioRoles[d3.DeviceId] = "Kapalı";
                var reloadedTr = RoundTripJson(sTr);
                Assert.That(reloadedTr.StudioRoles[d1.DeviceId] == "Main"
                    && reloadedTr.StudioRoles[d2.DeviceId] == "Companion"
                    && reloadedTr.StudioRoles[d3.DeviceId] == "Disabled", "P100B2.Role.12_TurkishLegacyMigrated");
                coord.RebuildWithDisplays(new[] { d1, d2, d3 }, reloadedTr);
                Assert.That(coord.CurrentTopology.ActiveViewports.Count == 2 && FindRole(coord, d3.DeviceId) == null, "P100B2.Role.12_MigratedDisabledExcluded");
            }
        }

        static LightSettings RoundTripJson(LightSettings s)
        {
            var ser = new JavaScriptSerializer();
            string json = ser.Serialize(s);
            var loaded = ser.Deserialize<LightSettings>(json);
            loaded.SanitizeBounds();
            return loaded;
        }

        static string FindRole(MultiDisplayCoordinator coord, string devId)
        {
            var vps = coord.CurrentTopology.ActiveViewports;
            for (int i = 0; i < vps.Count; i++)
                if (vps[i].Display != null && string.Equals(vps[i].Display.DeviceId, devId, StringComparison.OrdinalIgnoreCase))
                    return vps[i].AssignedRole;
            return null;
        }

        // Section 4: Zero temp-folder dependency; un-owned legacy offset NEVER auto-assigned even under total storage failure + restart
        static void TestLegacyCalibrationZeroTempDependencyAndManualRecovery()
        {
            string dir = MakeTempDir("legroot");
            try
            {
                var store = new LyricsCacheStore(dir);
                var track = new TrackIdentity { Artist = "ArtistLeg", Title = "SameName", Album = "Alb1", DurationSeconds = 210, RuntimeKey = "leg|same|1" };
                var docA = LrcParser.ParseDocument("[00:10.00]Line A\n[00:15.00]Line B\n", "LRCLIB A", LyricCacheKind.Online);
                var docB = LrcParser.ParseDocument("[00:11.00]Line A\n[00:16.00]Line B\n", "LRCLIB B", LyricCacheKind.Online);
                string fpA = LyricsCacheStore.ComputeSourceFingerprint(docA);
                string fpB = LyricsCacheStore.ComputeSourceFingerprint(docB);

                // Seed un-scoped legacy +220 ms
                Assert.That(store.SetTrackOffsetMs(track, 220), "P100B2.Leg.Seed220");

                // Make offsets.json read-only (simulating total write failure)
                string offsetsFile = Path.Combine(dir, "offsets.json");
                File.SetAttributes(offsetsFile, FileAttributes.ReadOnly);
                try
                {
                    var roStore = new LyricsCacheStore(dir);
                    Assert.That(roStore.GetTrackOffsetMs(track, fpA) == 0, "P100B2.Leg.NeverAutoAssignOnReadOnly");
                    Assert.That(!roStore.AcceptLegacyOffsetForSource(track, fpA), "P100B2.Leg.AcceptFailsHonestOnReadOnly");
                }
                finally { File.SetAttributes(offsetsFile, FileAttributes.Normal); }

                // Restart completely fresh (zero temp files exist), open B FIRST -> B MUST get 0ms!
                var fresh = new LyricsCacheStore(dir);
                Assert.That(fresh.GetTrackOffsetMs(track, fpB) == 0, "P100B2.Leg.RestartBNeverSteals220");
                int pending;
                Assert.That(fresh.HasAmbiguousLegacyOffset(track, out pending) && pending == 220, "P100B2.Leg.Pending220Preserved");

                // Manual accept for A -> A gets +220, B stays 0, pending clears
                Assert.That(fresh.AcceptLegacyOffsetForSource(track, fpA), "P100B2.Leg.ManualAcceptA");
                Assert.That(fresh.GetTrackOffsetMs(track, fpA) == 220, "P100B2.Leg.AGets220");
                Assert.That(fresh.GetTrackOffsetMs(track, fpB) == 0, "P100B2.Leg.BStays0");
                Assert.That(!fresh.HasAmbiguousLegacyOffset(track, out pending), "P100B2.Leg.PendingClearedAfterAccept");

                // Reset A -> restart -> legacy +220 NEVER resurrects
                Assert.That(fresh.SetTrackOffsetMs(track, 0, fpA), "P100B2.Leg.ResetA");
                var afterReset = new LyricsCacheStore(dir);
                Assert.That(afterReset.GetTrackOffsetMs(track, fpA) == 0 && !afterReset.HasAmbiguousLegacyOffset(track, out pending), "P100B2.Leg.ResetNeverResurrects");

                // Dismiss test on another track
                var track2 = new TrackIdentity { Artist = "ArtistLeg", Title = "SameName", Album = "Alb2", DurationSeconds = 215, RuntimeKey = "leg|same|2" };
                Assert.That(afterReset.SetTrackOffsetMs(track2, 180), "P100B2.Leg.SeedT2");
                Assert.That(afterReset.DismissAmbiguousLegacyOffset(track2), "P100B2.Leg.DismissT2");
                Assert.That(!afterReset.HasAmbiguousLegacyOffset(track2, out pending), "P100B2.Leg.T2Dismissed");
            }
            finally { CleanupDir(dir); }
        }
    }
}
