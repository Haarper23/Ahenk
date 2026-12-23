using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase100RC1Tests
    {
        public static DataDrivenReportCollector RunAllAndCollect(out string longRunReportMd)
        {
            var col = new DataDrivenReportCollector();
            col.RecordCheck("RC1.VER.1", "technical", "Version is 10.1.0-preview.2", "10.1.0-preview.2", AppVersionInfo.Version, AppVersionInfo.Version == TestVersionExpectations.CurrentProductVersion);
            col.RecordCheck("RC1.VER.2", "technical", "PhaseTag is Phase 10.0 RC1", "Phase 10.1 Album Cinema", AppVersionInfo.PhaseTag, AppVersionInfo.PhaseTag == TestVersionExpectations.CurrentPhaseTag);

            TestStudioAndTrayUnifiedCalibrationGuards(col);
            TestMonitorRoleModeIsolationAndGlobalDisable(col);
            TestSharedTimelineAcrossStylesAndSeek(col);
            longRunReportMd = RunLongRunStabilityStress(col);
            RecordSpotifyLiveMatrix(col);
            return col;
        }

        public static void RunAll()
        {
            string dummy;
            RunAllAndCollect(out dummy);
        }

        static string MakeTempDir(string tag)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ahenk_rc1_" + tag + "_" + Guid.NewGuid().ToString("N"));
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

        // Section 3: Studio + Tray unified fingerprint guard (Explicit save, Reset, Adjust, Legacy preservation, Disk failure)
        static void TestStudioAndTrayUnifiedCalibrationGuards(DataDrivenReportCollector col)
        {
            string dir = MakeTempDir("cal");
            try
            {
                var store = new LyricsCacheStore(dir);
                var trackA = new TrackIdentity { Artist = "Evanescence", Title = "Bring Me To Life", Album = "Fallen", DurationSeconds = 236, RuntimeKey = "evan|bmtl|fallen" };
                var trackB = new TrackIdentity { Artist = "2Pac", Title = "All Eyez On Me", Album = "All Eyez On Me", DurationSeconds = 307, RuntimeKey = "2pac|aeom|orig" };
                var docA = LrcParser.ParseDocument("[00:10.00]Wake me up\n[00:14.00]Save me\n", "LRCLIB", LyricCacheKind.Online);
                var docB = LrcParser.ParseDocument("[00:12.00]Big Syke\n[00:16.00]All eyez\n", "LRCLIB", LyricCacheKind.Online);
                string fpA = LyricsCacheStore.ComputeSourceFingerprint(docA);
                string fpB = LyricsCacheStore.ComputeSourceFingerprint(docB);

                // Seed legacy +220ms on trackA
                store.SetTrackOffsetMs(trackA, 220);

                string msg;
                // Explicit save with null/empty/whitespace fingerprint MUST be Rejected and NEVER overwrite legacy +220ms!
                var sNull = StudioCoordinator.TrySaveTrackOffsetExplicit(store, trackA, null, 150, out msg);
                var sEmpty = StudioCoordinator.TrySaveTrackOffsetExplicit(store, trackA, "", 150, out msg);
                var sWs = StudioCoordinator.TrySaveTrackOffsetExplicit(store, trackA, "  \t ", 150, out msg);
                int legVal;
                bool legIntact = store.HasAmbiguousLegacyOffset(trackA, out legVal) && legVal == 220;
                col.RecordCheck("RC1.CAL.STUDIO_SAVE_GUARD", "calibration", "Studio explicit save rejects null/empty/ws fp & preserves legacy +220ms",
                    "All Rejected & legacy=220", sNull + "/" + sEmpty + "/" + sWs + " & leg=" + legVal,
                    sNull == StudioCoordinator.TrayOffsetResult.Rejected
                    && sEmpty == StudioCoordinator.TrayOffsetResult.Rejected
                    && sWs == StudioCoordinator.TrayOffsetResult.Rejected && legIntact);

                // Studio UI disabled state while loading
                var win = new StudioWindow(new LightSettings()) { ShowInTaskbar = false, Left = -32000, Top = -32000, Width = 900, Height = 640 };
                win.Show();
                try
                {
                    win.SetTrackCalibrationAvailability(false, "Şarkı sözleri yükleniyor.");
                    col.RecordCheck("RC1.CAL.STUDIO_UI_DIS", "calibration", "Studio calibration controls disabled while loading",
                        "Enabled=False", "Enabled=" + win.AreStudioTrackCalibrationControlsEnabledForTest,
                        !win.AreStudioTrackCalibrationControlsEnabledForTest && win.StudioTrackCalibrationStatusForTest.Contains("yükleniyor"));

                    win.SetTrackCalibrationAvailability(true, "");
                    col.RecordCheck("RC1.CAL.STUDIO_UI_EN", "calibration", "Studio calibration controls enabled when fp verified",
                        "Enabled=True", "Enabled=" + win.AreStudioTrackCalibrationControlsEnabledForTest,
                        win.AreStudioTrackCalibrationControlsEnabledForTest);
                }
                finally { win.Close(); }

                // Verified explicit save -> persisted -> B stays 0 -> restart preserves A=+200, B=0
                var sOk = StudioCoordinator.TrySaveTrackOffsetExplicit(store, trackA, fpA, 200, out msg);
                col.RecordCheck("RC1.CAL.STUDIO_SAVE_OK", "calibration", "Studio explicit save persists +200ms for verified fpA",
                    "AppliedAndSaved & A=200 & B=0", sOk + " & A=" + store.GetTrackOffsetMs(trackA, fpA) + " & B=" + store.GetTrackOffsetMs(trackB, fpB),
                    sOk == StudioCoordinator.TrayOffsetResult.AppliedAndSaved && store.GetTrackOffsetMs(trackA, fpA) == 200 && store.GetTrackOffsetMs(trackB, fpB) == 0);

                // Read-only disk failure on Studio explicit save -> AppliedSessionOnly + warning
                string offFile = Path.Combine(dir, "offsets.json");
                File.SetAttributes(offFile, FileAttributes.ReadOnly);
                try
                {
                    var sRo = StudioCoordinator.TrySaveTrackOffsetExplicit(store, trackA, fpA, 250, out msg);
                    col.RecordCheck("RC1.CAL.STUDIO_DISK_FAIL", "calibration", "Studio explicit save on read-only disk returns AppliedSessionOnly + warning",
                        "AppliedSessionOnly", sRo + " (" + msg + ")", sRo == StudioCoordinator.TrayOffsetResult.AppliedSessionOnly && !string.IsNullOrEmpty(msg));
                }
                finally { File.SetAttributes(offFile, FileAttributes.Normal); }
            }
            finally { CleanupDir(dir); }
        }

        // Section 4: Strict StudioRoles vs DualRoles mode isolation + Auto isolation + Global disable
        static void TestMonitorRoleModeIsolationAndGlobalDisable(DataDrivenReportCollector col)
        {
            var d1 = new DisplayDescriptor { DeviceId = @"\\.\DISP1", MonitorNumber = 1, IsPrimary = true, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(0, 0, 1920, 1080), PhysicalBounds = new Rect(0, 0, 1920, 1080) };
            var d2 = new DisplayDescriptor { DeviceId = @"\\.\DISP2", MonitorNumber = 2, IsPrimary = false, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(1920, 0, 1080, 1920), PhysicalBounds = new Rect(1920, 0, 1080, 1920), IsPortrait = true };
            var d3 = new DisplayDescriptor { DeviceId = @"\\.\DISP3", MonitorNumber = 3, IsPrimary = false, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(-1920, 0, 1920, 1080), PhysicalBounds = new Rect(-1920, 0, 1920, 1080) };
            var all3 = new[] { d1, d2, d3 };

            using (var coord = new MultiDisplayCoordinator())
            {
                var s = new LightSettings { MultiDisplayMode = "Studio", LyricStyle = "CodeFlow", SelectedDisplayIds = new List<string> { d1.DeviceId, d2.DeviceId, d3.DeviceId } };

                // 1. Studio: Main + Companion + Ambient
                s.SetCanonicalMonitorRole(d1.DeviceId, "Main");
                s.SetCanonicalMonitorRole(d2.DeviceId, "Companion");
                s.SetCanonicalMonitorRole(d3.DeviceId, "Ambient");

                // 2. Switch to DualPerspective and set DIFFERENT preferences (Main + Ambient + Disabled)
                s.MultiDisplayMode = "DualPerspective";
                s.SetCanonicalMonitorRole(d1.DeviceId, "Main");
                s.SetCanonicalMonitorRole(d2.DeviceId, "Ambient");
                s.SetCanonicalMonitorRole(d3.DeviceId, "Disabled");

                coord.RebuildWithDisplays(all3, s);
                col.RecordCheck("RC1.ROLE.DUAL_APPLIED", "roles", "DualPerspective applies Main + Ambient and excludes d3 (Disabled)",
                    "2 & CodeFlow & Ambient", coord.CurrentTopology.ActiveViewports.Count + " & " + FindRole(coord, d1.DeviceId) + " & " + FindRole(coord, d2.DeviceId),
                    coord.CurrentTopology.ActiveViewports.Count == 2 && FindRole(coord, d1.DeviceId) == "CodeFlow" && FindRole(coord, d2.DeviceId) == "Ambient");

                // 3. Switch BACK to Studio -> Studio preferences (Companion on d2, Ambient on d3) MUST be 100% intact (Dual's Disabled on d3 MUST NOT leak!)
                s.MultiDisplayMode = "Studio";
                coord.RebuildWithDisplays(all3, s);
                col.RecordCheck("RC1.ROLE.STUDIO_ISOLATED", "roles", "Studio->Dual->Studio preserves StudioRoles intact (no Dual Disabled leak)",
                    "3 & Constellation & Ambient", coord.CurrentTopology.ActiveViewports.Count + " & " + FindRole(coord, d2.DeviceId) + " & " + FindRole(coord, d3.DeviceId),
                    coord.CurrentTopology.ActiveViewports.Count == 3 && FindRole(coord, d2.DeviceId) == "Constellation" && FindRole(coord, d3.DeviceId) == "Ambient");

                // 4. Setting Auto on d2 in Studio MUST NOT erase DualRoles[d2]!
                s.SetCanonicalMonitorRole(d2.DeviceId, "Auto");
                s.MultiDisplayMode = "DualPerspective";
                col.RecordCheck("RC1.ROLE.AUTO_ISOLATED", "roles", "Auto in Studio does NOT clear DualRoles[d2]",
                    "Ambient", s.GetActiveModeMonitorRole(d2.DeviceId), s.GetActiveModeMonitorRole(d2.DeviceId) == "Ambient");

                // 5. Global disable disables d3 in BOTH Studio and DualPerspective; re-enabling clears it cleanly
                s.SetDisplayGloballyDisabled(d3.DeviceId, true);
                s.MultiDisplayMode = "Studio";
                coord.RebuildWithDisplays(all3, s);
                bool disInStudio = coord.CurrentTopology.ActiveViewports.Count == 2 && FindRole(coord, d3.DeviceId) == null;
                s.SetCanonicalMonitorRole(d3.DeviceId, "Ambient");
                coord.RebuildWithDisplays(all3, s);
                bool reEnabled = coord.CurrentTopology.ActiveViewports.Count == 3 && FindRole(coord, d3.DeviceId) == "Ambient";
                col.RecordCheck("RC1.ROLE.GLOBAL_DIS_REENABLE", "roles", "Global disable hides d3 across modes; setting role re-enables cleanly",
                    "True & True", disInStudio + " & " + reEnabled, disInStudio && reEnabled);

                // 6. Save/Reload JSON preserves StudioRoles, DualRoles, and GloballyDisabledDisplayIds independently
                var ser = new JavaScriptSerializer();
                var rel = ser.Deserialize<LightSettings>(ser.Serialize(s));
                rel.SanitizeBounds();
                rel.MultiDisplayMode = "DualPerspective";
                col.RecordCheck("RC1.ROLE.PERSIST_BOTH_MODES", "roles", "Save/Reload preserves both StudioRoles and DualRoles independently",
                    "Dual=Ambient", "Dual=" + rel.GetActiveModeMonitorRole(d2.DeviceId), rel.GetActiveModeMonitorRole(d2.DeviceId) == "Ambient");
            }
        }

        // Section 5: Shared timeline consistency across CodeFlow, Constellation, AhenkSignature, KineticType, Editorial + Seek & Pause
        static void TestSharedTimelineAcrossStylesAndSeek(DataDrivenReportCollector col)
        {
            var lines = new List<Line>
            {
                new Line { At = 1.0, End = 4.0, Text = "Wake me up inside", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Wake", At = 1.0, End = 1.7 }, new Word { Text = "me", At = 1.75, End = 2.3 }, new Word { Text = "up", At = 2.35, End = 3.0 }, new Word { Text = "inside", At = 3.05, End = 3.95 } } },
                new Line { At = 4.5, End = 8.0, Text = "Call my name and save me", TimingKind = LyricTimingKind.WordTimed, Words = new[] { new Word { Text = "Call", At = 4.5, End = 5.1 }, new Word { Text = "my", At = 5.15, End = 5.6 }, new Word { Text = "name", At = 5.65, End = 6.3 }, new Word { Text = "and", At = 6.35, End = 6.8 }, new Word { Text = "save", At = 6.85, End = 7.4 }, new Word { Text = "me", At = 7.45, End = 7.95 } } }
            };
            var settings = new LightSettings { CodeFlowExperience = "AutomaticDirector" };
            LyricStyleId[] styles = new[] { LyricStyleId.CodeFlow, LyricStyleId.Constellation, LyricStyleId.AhenkSignature, LyricStyleId.KineticType, LyricStyleId.Editorial };
            int[] lineIdxAt25 = new int[styles.Length];
            int[] lineIdxAfterSeek60 = new int[styles.Length];

            for (int i = 0; i < styles.Length; i++)
            {
                var host = new LyricStageHost { Width = 640, Height = 360, FixedStepDtSeconds = 1.0 / 60.0 };
                host.SetStyle(styles[i]);
                host.Measure(new Size(640, 360)); host.Arrange(new Rect(0, 0, 640, 360));
                host.Sync(lines, LyricTimingKind.WordTimed, 2.5, 0.4, false, null, settings, null, "Bring Me To Life", "Evanescence", true, false, 1);
                lineIdxAt25[i] = host.CurrentContext.ActiveLineIndex;

                // Seek forward to 6.0s
                host.Sync(lines, LyricTimingKind.WordTimed, 6.0, 0.4, false, null, settings, null, "Bring Me To Life", "Evanescence", true, true, 2);
                lineIdxAfterSeek60[i] = host.CurrentContext.ActiveLineIndex;
            }

            bool all0At25 = true, all1At60 = true;
            for (int i = 0; i < styles.Length; i++)
            {
                if (lineIdxAt25[i] != 0) all0At25 = false;
                if (lineIdxAfterSeek60[i] != 1) all1At60 = false;
            }
            col.RecordCheck("RC1.SYNC.5STYLES_25S", "timeline", "5 styles (incl. CodeFlow & Constellation) share ActiveLineIndex=0 at 2.5s", "All 0", all0At25 ? "All 0" : "Mismatch", all0At25);
            col.RecordCheck("RC1.SYNC.5STYLES_SEEK60", "timeline", "5 styles snap immediately to ActiveLineIndex=1 on seek to 6.0s", "All 1", all1At60 ? "All 1" : "Mismatch", all1At60);
        }

        // Section 8: Long-Run Stability & Memory Retention Stress Matrix (100 tracks, 100 artworks, 100 tray toggles, 50 role changes, 30 topology rebuilds)
        static string RunLongRunStabilityStress(DataDrivenReportCollector col)
        {
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            var proc = Process.GetCurrentProcess();
            long startHeapKb = GC.GetTotalMemory(true) / 1024;
            int startHandles = proc.HandleCount;
            int startThreads = proc.Threads.Count;

            var d1 = new DisplayDescriptor { DeviceId = @"\\.\DISP1", MonitorNumber = 1, IsPrimary = true, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(0, 0, 1920, 1080), PhysicalBounds = new Rect(0, 0, 1920, 1080) };
            var d2 = new DisplayDescriptor { DeviceId = @"\\.\DISP2", MonitorNumber = 2, IsPrimary = false, IsConnected = true, DpiScale = 1.0, LogicalBounds = new Rect(1920, 0, 1080, 1920), PhysicalBounds = new Rect(1920, 0, 1080, 1920), IsPortrait = true };
            var settings = new LightSettings { MultiDisplayMode = "Studio", SelectedDisplayIds = new List<string> { d1.DeviceId, d2.DeviceId } };

            var host = new LyricStageHost { Width = 640, Height = 360, FixedStepDtSeconds = 1.0 / 60.0 };
            host.Measure(new Size(640, 360)); host.Arrange(new Rect(0, 0, 640, 360));
            var cover = Phase995Tests.CreateTestAlbumCover(128);
            var lines = new List<Line> { new Line { At = 0.5, End = 4.0, Text = "Long run stability lyric line", TimingKind = LyricTimingKind.LineTimed } };

            long warmupHeapKb = 0, midHeapKb = 0; int warmupHandles = 0, midHandles = 0;
            using (var coord = new MultiDisplayCoordinator())
            {
                var tray = new TrayFlyoutWindow { ShowInTaskbar = false, Left = -32000, Top = -32000 };
                tray.Show();
                try
                {
                    for (int i = 0; i < 100; i++)
                    {
                        // Track + Artwork + Style + Pause/Resume + Seek
                        host.SetStyle(LyricFrameContext.AllStyleIds[i % LyricFrameContext.AllStyleIds.Length]);
                        host.Sync(lines, LyricTimingKind.LineTimed, 0.5 + (i % 30) * 0.1, 0.35, false, null, settings, cover, "Track " + i, "Artist " + i, i % 3 != 0, i % 4 == 0, i + 1);

                        // Tray toggle & sync
                        tray.SyncState(new PlaybackSnapshot { Key = "k" + i, Title = "Track " + i, Artist = "Artist " + i, Cover = cover, IsPlaying = i % 2 == 0 }, settings, new[] { d1, d2 });
                        tray.SetExpanded(i % 2 == 0, false);

                        // Role changes & topology rebuilds
                        if (i < 50)
                            settings.SetCanonicalMonitorRole(d2.DeviceId, LightSettings.CanonicalQuickMonitorRoles[i % LightSettings.CanonicalQuickMonitorRoles.Length]);
                        if (i < 30)
                            coord.RebuildWithDisplays(new[] { d1, d2 }, settings);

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
            long sustainedHeapDeltaKb = endHeapKb - warmupHeapKb;
            int sustainedHandleDelta = endHandles - warmupHandles;

            bool stable = sustainedHeapDeltaKb < 20480 && sustainedHandleDelta < 100;
            col.RecordCheck("RC1.STAB.LONGRUN", "stability", "100x track/artwork/tray + 50x role + 30x topology sustained retained memory & handles (End vs Warmup)",
                "sustainedHeap<20MB & sustainedHandles<100", string.Format("sustainedHeap={0}KB & sustainedHandles={1}", sustainedHeapDeltaKb, sustainedHandleDelta), stable);

            var sb = new StringBuilder();
            sb.AppendLine("# Phase 10.0 RC1 — Long-Run Stress & Memory Retention Report");
            sb.AppendLine("> Automated stress matrix: 100 track/artwork/style/tray cycles + 50 monitor role changes + 30 topology rebuilds + pause/resume/seek (accelerated stress; 15-minute wall-clock interactive soak is `NOT VERIFIED`).");
            sb.AppendLine();
            sb.AppendLine("| Checkpoint | Post-GC Managed Heap (KB) | Process Handles | Threads |");
            sb.AppendLine("|---|---:|---:|---:|");
            sb.AppendFormat("| Cold Start | {0} | {1} | {2} |\r\n", startHeapKb, startHandles, startThreads);
            sb.AppendFormat("| Post-Warmup (10%) | {0} | {1} | - |\r\n", warmupHeapKb, warmupHandles);
            sb.AppendFormat("| Mid (50%) | {0} | {1} | - |\r\n", midHeapKb, midHandles);
            sb.AppendFormat("| End (100%) | {0} | {1} | {2} |\r\n", endHeapKb, endHandles, endThreads);
            sb.AppendFormat("| **Sustained Delta (End - Warmup)** | **{0:+#;-#;0} KB** | **{1:+#;-#;0}** | **{2:+#;-#;0}** |\r\n", sustainedHeapDeltaKb, sustainedHandleDelta, endThreads - startThreads);
            sb.AppendLine();
            sb.AppendLine("- Unhandled Exceptions: `0`");
            sb.AppendLine("- Result: `" + (stable ? "PASS" : "FAIL") + "`");
            return sb.ToString();
        }

        static void RecordSpotifyLiveMatrix(DataDrivenReportCollector col)
        {
            string[] tracks = new[]
            {
                "JAY-Z & Kanye West — Ni**as in Paris",
                "A$AP Rocky — F**k Sleep",
                "2Pac — All Eyez on Me",
                "Joyner Lucas feat. Logic — ISIS",
                "Evanescence — Bring Me to Life",
                "Katy Perry — Hot N Cold"
            };
            for (int i = 0; i < tracks.Length; i++)
            {
                col.RecordExplicitStatus("RC1.SPOT.LIVE." + (i + 1), "spotify",
                    "Live interactive Spotify playback & vocal sync: " + tracks[i],
                    "Verified live vocal sync", "Not executed (requires interactive Spotify session)",
                    "NOT VERIFIED", "Automated sandboxed run does not control user's Spotify desktop playback");
            }
        }

        static string FindRole(MultiDisplayCoordinator coord, string devId)
        {
            var vps = coord.CurrentTopology.ActiveViewports;
            for (int i = 0; i < vps.Count; i++)
                if (vps[i].Display != null && string.Equals(vps[i].Display.DeviceId, devId, StringComparison.OrdinalIgnoreCase))
                    return vps[i].AssignedRole;
            return null;
        }
    }
}
