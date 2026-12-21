using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Tests
{
    internal static class Phase961Tests
    {
        static readonly string RichTurkishLrc =
            "[00:01.00]<00:01.00>Kıyıda<00:01.60> <00:01.80>ışıldayan<00:02.60> <00:02.80>sabah<00:03.50>\n" +
            "[00:04.00]<00:04.00>Şehir<00:04.60> <00:04.80>sessizliğe<00:05.80> <00:06.00>bürünürken<00:07.10>\n" +
            "[00:07.60]<00:07.60>Hızlı<00:07.70> <00:07.72>akış<00:07.80> <00:07.82>burada<00:08.50>\n" +
            "[00:11.80]<00:11.80>Uzak<00:12.60> <00:12.90>yıldızların<00:14.40> <00:14.60>altında<00:15.80>\n" +
            "[00:16.20]<00:16.20>Şimdi<00:16.80> <00:17.00>birlikte<00:17.90> <00:18.10>parlar<00:19.00>";

        public static void RunAll()
        {
            CheckRelayOwnershipAndExclusions();
            CheckPrimarySelectionAndDisplayMatrix();
            CheckWordJourneyAndFocusTransferRendering();
            CheckStoryValidationAndImportFlow();
            CheckStyleLifecycleAndLightingContinuity();
            RunPerformanceBenchmark();
        }

        static DisplayDescriptor MakeDisplay(string id, int num, bool primary, double x, double y, double w, double h, double dpi = 1.0, int hz = 60, bool portrait = false)
        {
            return new DisplayDescriptor
            {
                DeviceId = id,
                FriendlyName = id,
                MonitorNumber = num,
                IsPrimary = primary,
                IsConnected = true,
                PhysicalBounds = new Rect(x, y, w * dpi, h * dpi),
                LogicalBounds = new Rect(x / dpi, y / dpi, w, h),
                WorkingArea = new Rect(x / dpi, y / dpi, w, h - 40),
                DpiScale = dpi,
                IsPortrait = portrait || h > w,
                RefreshRateHz = hz
            };
        }

        // P0 Section 3: Relay participant separation & zero-invisible timeline guarantee
        static void CheckRelayOwnershipAndExclusions()
        {
            var lines = LrcParser.Parse(RichTurkishLrc);
            var d3 = new List<DisplayDescriptor>
            {
                MakeDisplay("D1", 1, true, 0, 0, 1920, 1080),
                MakeDisplay("D2", 2, false, 1920, 0, 1920, 1080),
                MakeDisplay("D3", 3, false, 3840, 0, 1920, 1080)
            };
            var ids3 = new List<string> { "D1", "D2", "D3" };

            // Case 1: AlbumCanvas + Relay + Relay -> RelayCount=2, RelayIndex=-1, 0, 1
            var s1 = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney" };
            var topo1 = DisplayTopology.BuildLayout(d3, ids3, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo1, s1);
            Assert.That(topo1.ActiveViewports[0].AssignedRole == "AlbumCanvas"
                && topo1.ActiveViewports[0].RelayIndex == -1
                && topo1.ActiveViewports[1].RelayIndex == 0
                && topo1.ActiveViewports[2].RelayIndex == 1
                && topo1.ActiveViewports[1].RelayCount == 2,
                "9.6.1 Case1 AlbumCanvas+Relay+Relay produces RelayCount=2 and RelayIndex=-1,0,1");

            // Case 2: Two monitors AlbumCanvas + Relay -> RelayIndex=-1, 0, RelayCount=1, never disappears
            var s2 = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "FocusTransfer" };
            s2.DualRoles["D1"] = "AlbumCanvas";
            s2.DualRoles["D2"] = "Relay";
            var topo2 = DisplayTopology.BuildLayout(d3.GetRange(0, 2), new[] { "D1", "D2" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo2, s2);
            Assert.That(topo2.ActiveViewports[0].RelayIndex == -1 && topo2.ActiveViewports[1].RelayIndex == 0 && topo2.ActiveViewports[1].RelayCount == 1,
                "9.6.1 Case2 AlbumCanvas+Relay sets RelayCount=1");
            for (double t = 1.1; t <= 18.8; t += 0.25)
            {
                double samp;
                var st = DualPerspective.EvaluateChoreography(topo2.ActiveViewports[1], topo2, s2, lines, LyricTimingKind.WordTimed, t, 0.5, false, out samp);
                Assert.That(st.StageOpacity >= 0.99 && st.IsOwnerDisplay, "9.6.1 Case2 solo lyric participant stays continuously visible at t=" + t);
            }

            // Case 3: Clock + Relay + Ambient -> single lyric screen always 1.0 visible
            var s3 = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney" };
            s3.DualRoles["D1"] = "Clock";
            s3.DualRoles["D2"] = "Relay";
            s3.DualRoles["D3"] = "Ambient";
            var topo3 = DisplayTopology.BuildLayout(d3, ids3, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo3, s3);
            Assert.That(topo3.ActiveViewports[0].RelayIndex == -1 && topo3.ActiveViewports[1].RelayIndex == 0 && topo3.ActiveViewports[2].RelayIndex == -1
                && topo3.ActiveViewports[1].RelayCount == 1,
                "9.6.1 Case3 Clock+Relay+Ambient excludes Clock and Ambient from RelayCount");

            // Case 4 & 5: Relay + Relay + Relay -> sequential 0,1,2 and NEVER all invisible on any active word frame
            var s4 = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney" };
            s4.DualRoles["D1"] = "Relay";
            s4.DualRoles["D2"] = "Relay";
            s4.DualRoles["D3"] = "Relay";
            var topo4 = DisplayTopology.BuildLayout(d3, ids3, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo4, s4);
            Assert.That(topo4.ActiveViewports[0].RelayIndex == 0 && topo4.ActiveViewports[1].RelayIndex == 1 && topo4.ActiveViewports[2].RelayIndex == 2
                && topo4.ActiveViewports[0].RelayCount == 3,
                "9.6.1 Case4 Relay+Relay+Relay produces RelayCount=3 and RelayIndex=0,1,2");

            double[] sampleTimes = { 1.2, 2.0, 3.0, 4.2, 5.2, 6.4, 7.65, 8.1, 12.1, 13.5, 15.1, 16.5, 17.4, 18.4 };
            foreach (string mode in new[] { "Relay", "WordJourney", "FocusTransfer" })
            {
                s4.DualChoreographyMode = mode;
                DualPerspective.Assign(topo4, s4);
                foreach (double t in sampleTimes)
                {
                    double maxOp = 0;
                    int ownerCount = 0;
                    for (int vi = 0; vi < 3; vi++)
                    {
                        double samp;
                        var st = DualPerspective.EvaluateChoreography(topo4.ActiveViewports[vi], topo4, s4, lines, LyricTimingKind.WordTimed, t, 0.6, false, out samp);
                        maxOp = Math.Max(maxOp, st.StageOpacity);
                        if (st.IsOwnerDisplay) ownerCount++;
                    }
                    Assert.That(maxOp >= 0.70 && ownerCount == 1,
                        string.Format("9.6.1 Mode={0} t={1:F2}: maxOpacity={2:F2} owners={3} (never all invisible)", mode, t, maxOp, ownerCount));
                }
            }
        }

        // P0 Section 4 & Section 11: Unique Primary Selection & Multi-Display Topology Matrix
        static void CheckPrimarySelectionAndDisplayMatrix()
        {
            // Right monitor is Windows Primary while index 0 is left secondary
            var rightPrimary = new List<DisplayDescriptor>
            {
                MakeDisplay("L", 1, false, 0, 0, 1920, 1080),
                MakeDisplay("R", 2, true, 1920, 0, 2560, 1440, 1.25, 144)
            };
            foreach (string mode in new[] { "CompanionDisplay", "AdaptiveArrangement" })
            {
                var s = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = mode };
                var topo = DisplayTopology.BuildLayout(rightPrimary, new[] { "L", "R" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
                DualPerspective.Assign(topo, s);
                int albumCount = 0;
                int lyricCount = 0;
                for (int i = 0; i < topo.ActiveViewports.Count; i++)
                {
                    if (topo.ActiveViewports[i].AssignedRole == "AlbumCanvas") albumCount++;
                    if (DualPerspective.IsLyricCapableRole(topo.ActiveViewports[i].AssignedRole)) lyricCount++;
                }
                Assert.That(albumCount == 1 && lyricCount >= 1 && topo.ActiveViewports[1].AssignedRole == "AlbumCanvas",
                    "9.6.1 Unique primary on RIGHT screen in " + mode + " (AlbumCanvas count=" + albumCount + ")");
            }

            // Middle primary in 3 monitors, Portrait primary, Unselected primary fallback, Dynamic switch, Stacked, Negative coords
            var matrix = new List<List<DisplayDescriptor>>
            {
                // Single matrices
                new List<DisplayDescriptor> { MakeDisplay("S1", 1, true, 0, 0, 1920, 1080) },
                new List<DisplayDescriptor> { MakeDisplay("S2", 1, true, 0, 0, 2560, 1440) },
                new List<DisplayDescriptor> { MakeDisplay("S3", 1, true, 0, 0, 3840, 2160, 1.5) },
                new List<DisplayDescriptor> { MakeDisplay("S4", 1, true, 0, 0, 1080, 1920, 1.0, 144, true) },
                new List<DisplayDescriptor> { MakeDisplay("S5", 1, true, 0, 0, 1440, 2560, 1.25, 144, true) },
                new List<DisplayDescriptor> { MakeDisplay("S6", 1, true, 0, 0, 3440, 1440, 1.0, 120) },
                new List<DisplayDescriptor> { MakeDisplay("S7", 1, true, 0, 0, 5120, 1440, 1.0, 120) },
                // Dual matrices (primary left, primary right, stacked, dual portrait, mixed DPI)
                new List<DisplayDescriptor> { MakeDisplay("D1", 1, true, 0, 0, 1920, 1080, 1.0, 60), MakeDisplay("D2", 2, false, 1920, 0, 1080, 1920, 1.25, 144, true) },
                new List<DisplayDescriptor> { MakeDisplay("D1", 1, false, -1920, 0, 1920, 1080, 1.0, 75), MakeDisplay("D2", 2, true, 0, 0, 2560, 1440, 1.5, 165) },
                new List<DisplayDescriptor> { MakeDisplay("D1", 1, true, 0, -1080, 1920, 1080, 1.0), MakeDisplay("D2", 2, false, 0, 0, 2560, 1440, 1.75) },
                new List<DisplayDescriptor> { MakeDisplay("D1", 1, false, 0, 0, 1080, 1920, 1.0, 60, true), MakeDisplay("D2", 2, false, 1080, 0, 1080, 1920, 2.0, 120, true) }, // NO primary flag!
                // Triple matrices (center primary, right primary, portrait+landscape+portrait, 4K+4K+4K)
                new List<DisplayDescriptor> { MakeDisplay("T1", 1, false, -1080, 0, 1080, 1920, 1.0, 144, true), MakeDisplay("T2", 2, true, 0, 0, 1920, 1080, 1.0, 180), MakeDisplay("T3", 3, false, 1920, 140, 1080, 1920, 1.5, 120, true) },
                new List<DisplayDescriptor> { MakeDisplay("T1", 1, false, 0, 0, 1920, 1080, 1.0), MakeDisplay("T2", 2, false, 1920, 0, 3840, 2160, 2.0), MakeDisplay("T3", 3, true, 5760, 0, 2560, 1440, 1.25) },
                new List<DisplayDescriptor> { MakeDisplay("T1", 1, true, 0, 0, 3840, 2160, 1.5), MakeDisplay("T2", 2, false, 3840, 0, 3840, 2160, 1.5), MakeDisplay("T3", 3, false, 7680, 0, 3840, 2160, 1.5) }
            };

            var testLines = LrcParser.Parse(RichTurkishLrc);
            for (int c = 0; c < matrix.Count; c++)
            {
                var disps = matrix[c];
                var ids = new List<string>();
                foreach (var d in disps) ids.Add(d.DeviceId);
                foreach (string mode in new[] { "WordJourney", "FocusTransfer", "CompanionDisplay", "AdaptiveArrangement" })
                {
                    var s = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = mode };
                    var topo = DisplayTopology.BuildLayout(disps, ids, "Compact", "Center", 24, "HideBehindBezel", "OuterPerimeter");
                    DualPerspective.Assign(topo, s);

                    int albums = 0, lyrics = 0;
                    for (int vi = 0; vi < topo.ActiveViewports.Count; vi++)
                    {
                        var vp = topo.ActiveViewports[vi];
                        if (vp.AssignedRole == "AlbumCanvas") albums++;
                        if (DualPerspective.IsLyricCapableRole(vp.AssignedRole)) lyrics++;

                        // Verify actual renderer executes inside safe area for every viewport
                        double samp;
                        var ch = DualPerspective.EvaluateChoreography(vp, topo, s, testLines, LyricTimingKind.WordTimed, 5.2, 0.65, false, out samp);
                        var host = new LyricStageHost { Width = Math.Min(1280, vp.Display.LogicalBounds.Width), Height = Math.Min(720, vp.Display.LogicalBounds.Height) };
                        LyricStyleId stId = vp.AssignedRole == "AlbumCanvas" ? LyricStyleId.AlbumCanvas
                            : vp.AssignedRole == "Editorial" ? LyricStyleId.Editorial
                            : vp.AssignedRole == "Constellation" ? LyricStyleId.Constellation
                            : LyricStyleId.KineticType;
                        host.SetStyle(stId);
                        host.SetChoreographyState(ch);
                        host.Sync(testLines, LyricTimingKind.WordTimed, samp, 0.65, false, null, s, null, "Kıyıda", "Ahenk", true, false, 1);
                        RenderPixels(host, 480, 270);
                        Assert.That(host.LastDiagnostics.DrawOperationExecuted || vp.AssignedRole == "AlbumCanvas",
                            "9.6.1 Matrix config #" + c + " mode=" + mode + " view=" + vi + " draws cleanly");
                    }
                    Assert.That(albums <= 1 && lyrics >= 1,
                        "9.6.1 Matrix config #" + c + " mode=" + mode + " unique album (" + albums + ") and >=1 lyric (" + lyrics + ")");
                }
            }

            // Dynamic Disconnect / Reconnect / Primary change (3 -> 2 -> 1 -> 2 -> 3)
            var dSeq = matrix[12];
            var coord = new MultiDisplayCoordinator();
            var sDyn = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "AdaptiveArrangement", SelectedDisplayIds = new List<string> { "T1", "T2", "T3" } };
            coord.RebuildWithDisplays(dSeq, sDyn);
            Assert.That(coord.CurrentTopology.ActiveViewports.Count == 3, "9.6.1 Dynamic 3 monitors attached");
            coord.RebuildWithDisplays(dSeq.GetRange(0, 2), sDyn);
            Assert.That(coord.CurrentTopology.ActiveViewports.Count == 2, "9.6.1 Dynamic 3->2 disconnect");
            coord.RebuildWithDisplays(dSeq.GetRange(2, 1), sDyn);
            Assert.That(coord.CurrentTopology.ActiveViewports.Count == 1 && DualPerspective.IsLyricCapableRole(coord.CurrentTopology.ActiveViewports[0].AssignedRole),
                "9.6.1 Dynamic 2->1 disconnect leaves lyric-capable window");
            coord.RebuildWithDisplays(dSeq, sDyn);
            Assert.That(coord.CurrentTopology.ActiveViewports.Count == 3, "9.6.1 Dynamic 1->3 reconnect");
            coord.Dispose();
        }

        // P0 Sections 5 & 6: Real WordJourney Word Ownership, FocusTransfer Pixel Verification & Distinct Modes
        static void CheckWordJourneyAndFocusTransferRendering()
        {
            var lines = LrcParser.Parse(RichTurkishLrc);
            var d3 = new List<DisplayDescriptor>
            {
                MakeDisplay("M1", 1, true, 0, 0, 1280, 720),
                MakeDisplay("M2", 2, false, 1280, 0, 1280, 720),
                MakeDisplay("M3", 3, false, 2560, 0, 1280, 720)
            };
            var sWj = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney" };
            sWj.DualRoles["M1"] = "Relay"; sWj.DualRoles["M2"] = "Relay"; sWj.DualRoles["M3"] = "Relay";
            var topo = DisplayTopology.BuildLayout(d3, new[] { "M1", "M2", "M3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo, sWj);

            // Sample across consecutive words on line 0: "Kıyıda" (1.1), "ışıldayan" (2.0), "sabah" (3.0)
            double[] wordTimes = { 1.15, 2.05, 3.05 };
            int[] owners = new int[3];
            for (int w = 0; w < 3; w++)
            {
                double samp;
                for (int m = 0; m < 3; m++)
                {
                    var st = DualPerspective.EvaluateChoreography(topo.ActiveViewports[m], topo, sWj, lines, LyricTimingKind.WordTimed, wordTimes[w], 0.6, false, out samp);
                    if (st.IsOwnerDisplay) owners[w] = m;
                }
            }
            Assert.That(owners[0] == 0 && owners[1] == 1 && owners[2] == 2,
                string.Format("9.6.1 WordJourney distributes consecutive words sequentially ({0},{1},{2})", owners[0], owners[1], owners[2]));

            // Rapid <0.14s word stabilization check ("Hızlı" 7.60, "akış" 7.72 -> keeps stable turn without flicker!)
            double sHold;
            var cA = DualPerspective.EvaluateChoreography(topo.ActiveViewports[0], topo, sWj, lines, LyricTimingKind.WordTimed, 7.62, 0.5, false, out sHold);
            var cB = DualPerspective.EvaluateChoreography(topo.ActiveViewports[0], topo, sWj, lines, LyricTimingKind.WordTimed, 7.73, 0.5, false, out sHold);
            Assert.That(cA.ActiveOwnerParticipant == cB.ActiveOwnerParticipant, "9.6.1 WordJourney groups <0.14s rapid micro-words to prevent monitor strobing");

            // FocusTransfer MUST produce genuinely different rendered pixels across Active (1.0), Neighbor (0.62) and Distant (0.42)!
            var sFt = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "FocusTransfer" };
            sFt.DualRoles["M1"] = "Relay"; sFt.DualRoles["M2"] = "Relay"; sFt.DualRoles["M3"] = "Relay";
            DualPerspective.Assign(topo, sFt);

            double fSamp0, fSamp1, fSamp2;
            var chT0_Active = DualPerspective.EvaluateChoreography(topo.ActiveViewports[0], topo, sFt, lines, LyricTimingKind.WordTimed, 1.5, 0.6, false, out fSamp0);
            var chT0_Neighbor = DualPerspective.EvaluateChoreography(topo.ActiveViewports[1], topo, sFt, lines, LyricTimingKind.WordTimed, 1.5, 0.6, false, out fSamp1);
            var chT0_Distant = DualPerspective.EvaluateChoreography(topo.ActiveViewports[2], topo, sFt, lines, LyricTimingKind.WordTimed, 1.5, 0.6, false, out fSamp2);
            Assert.That(chT0_Active.IsOwnerDisplay && chT0_Active.FocusBalance > chT0_Neighbor.FocusBalance + 0.20 && chT0_Neighbor.FocusBalance > chT0_Distant.FocusBalance + 0.10,
                string.Format("9.6.1 FocusTransfer separates active ({0:F2}) > neighbor ({1:F2}) > distant ({2:F2})", chT0_Active.FocusBalance, chT0_Neighbor.FocusBalance, chT0_Distant.FocusBalance));

            var hostAct = new LyricStageHost { Width = 640, Height = 360 };
            hostAct.SetStyle(LyricStyleId.KineticType);
            hostAct.SetChoreographyState(chT0_Active);
            hostAct.Sync(lines, LyricTimingKind.WordTimed, fSamp0, 0.6, false, null, sFt, null, "Kıyıda", "Ahenk", true, false, 1);
            byte[] pxActive = RenderPixels(hostAct, 640, 360);

            var hostDist = new LyricStageHost { Width = 640, Height = 360 };
            hostDist.SetStyle(LyricStyleId.KineticType);
            hostDist.SetChoreographyState(chT0_Distant);
            hostDist.Sync(lines, LyricTimingKind.WordTimed, fSamp2, 0.6, false, null, sFt, null, "Kıyıda", "Ahenk", true, false, 1);
            byte[] pxDist = RenderPixels(hostDist, 640, 360);

            int maxPxDiff = MaxDiff(pxActive, pxDist);
            double avgLumAct = AvgBrightSum(pxActive), avgLumDist = AvgBrightSum(pxDist);
            Assert.That(maxPxDiff > 20 && avgLumAct > avgLumDist,
                string.Format("9.6.1 FocusTransfer changes real rendered output (maxDiff={0}, lumAct={1:F1}, lumDist={2:F1})", maxPxDiff, avgLumAct, avgLumDist));

            // Timing fallbacks (PlainText & Instrumental)
            double ptSamp;
            var chPlain = DualPerspective.EvaluateChoreography(topo.ActiveViewports[1], topo, sWj, lines, LyricTimingKind.PlainText, 2.0, 0.3, false, out ptSamp);
            Assert.That(chPlain.StageOpacity >= 0.75 && chPlain.ActiveOwnerParticipant == 0, "9.6.1 PlainText keeps safe readable non-flickering fallback");
        }

        // P1 Sections 7 & 8: Strict Story JSON Validation & Local Store Lifecycle
        static void CheckStoryValidationAndImportFlow()
        {
            LyricStoryDocument doc;
            string err;

            string valid = "{\"schemaVersion\":1,\"trackKey\":\"sp:123\",\"cues\":[{\"time\":2.0,\"end\":4.5,\"eventType\":\"Annotation\",\"title\":\"Giriş Işığı\",\"subtitle\":\"Türkçe çğşüöıİ\"}]}";
            Assert.That(LyricStoryParser.TryParseJson(valid, out doc, out err) && doc.Cues.Count == 1 && doc.Cues[0].Subtitle.Contains("çğşüöıİ"),
                "9.6.1 Valid Story JSON + Unicode accepted");

            string[] badPayloads = new[]
            {
                "",
                "{not json",
                "{\"schemaVersion\":2,\"cues\":[]}",
                "{\"schemaVersion\":1.4,\"cues\":[]}",
                "{\"schemaVersion\":1}",
                "{\"schemaVersion\":1,\"cues\":\"bozuk\"}",
                "{\"schemaVersion\":1,\"cues\":null}",
                "{\"schemaVersion\":1,\"cues\":[{\"time\":\"abc\",\"eventType\":\"Annotation\"}]}",
                "{\"schemaVersion\":1,\"cues\":[{\"time\":-1.0,\"eventType\":\"Annotation\"}]}",
                "{\"schemaVersion\":1,\"cues\":[{\"time\":5.0,\"end\":2.0,\"eventType\":\"Annotation\"}]}",
                "{\"schemaVersion\":1,\"cues\":[{\"time\":1.0,\"eventType\":\"Annotation\",\"title\":{\"nested\":true}}]}",
                "{\"schemaVersion\":1,\"cues\":[{\"time\":1.0,\"eventType\":\"Annotation\",\"script\":\"calc.exe\"}]}"
            };
            for (int i = 0; i < badPayloads.Length; i++)
                Assert.That(!LyricStoryParser.TryParseJson(badPayloads[i], out doc, out err),
                    "9.6.1 Story rejects invalid payload #" + i + " (" + err + ")");

            string big = "{\"schemaVersion\":1,\"cues\":[{\"time\":1,\"eventType\":\"Annotation\",\"title\":\"" + new string('a', 70000) + "\"}]}";
            Assert.That(!LyricStoryParser.TryParseJson(big, out doc, out err), "9.6.1 Story rejects oversized >64KB JSON");

            // TrackKey mismatch + file cache + invalid extension check
            string tmpJson = Path.Combine(Path.GetTempPath(), "ahenk_story_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(tmpJson, valid, System.Text.Encoding.UTF8);
                var store = new LyricStoryStore();
                var ok = store.LoadFromFile(tmpJson, "sp:123");
                var cached = store.LoadFromFile(tmpJson, "sp:123");
                var wrongTrack = store.LoadFromFile(tmpJson, "sp:999");
                Assert.That(ok.Success && !ok.FromCache && cached.Success && cached.FromCache && !wrongTrack.Success,
                    "9.6.1 LyricStoryStore loads, caches by mtime, and blocks TrackKey mismatch");
            }
            finally { try { File.Delete(tmpJson); } catch (Exception) { } }
        }

        // P1 Sections 9 & 10: Messenger Lifecycle, CodeFlow Progressive Cursor & Multi-Monitor Light Continuity
        static void CheckStyleLifecycleAndLightingContinuity()
        {
            var lines = LrcParser.Parse(RichTurkishLrc);
            var sMsg = new LightSettings { MessengerLayout = "Left", MessengerTypingAnticipation = true };
            var msgHost = new LyricStageHost { Width = 800, Height = 450 };
            msgHost.SetStyle(LyricStyleId.Messenger);

            // Waiting (t=0.20) -> Typing (t=2.90, next line at 4.00 => gap=1.10 in [0.35..2.6]) -> Instrumental gap (t=9.50, gap=2.3 -> active line already ended wait no typing when not isFocusedLine!)
            msgHost.Sync(lines, LyricTimingKind.WordTimed, 0.20, 0.2, false, null, sMsg, null, "Kıyıda", "Ahenk", true, false, 1);
            byte[] waitPx = RenderPixels(msgHost, 800, 450);
            msgHost.Sync(lines, LyricTimingKind.WordTimed, 2.95, 0.5, false, null, sMsg, null, "Kıyıda", "Ahenk", true, false, 1);
            byte[] typePx = RenderPixels(msgHost, 800, 450);
            msgHost.Sync(lines, LyricTimingKind.WordTimed, 4.30, 0.5, false, null, sMsg, null, "Kıyıda", "Ahenk", true, false, 1);
            byte[] arrivePx = RenderPixels(msgHost, 800, 450);
            Assert.That(AvgBrightSum(typePx) > AvgBrightSum(waitPx) && MaxDiff(typePx, arrivePx) > 40,
                "9.6.1 Messenger progresses distinctly through Waiting -> Typing -> Arrival lifecycle");

            // Code Flow progressive typing edge verification: t=4.20 ("Şehir") vs t=6.50 ("bürünürken") cursor pixels move rightward!
            var cfHost = new LyricStageHost { Width = 800, Height = 450 };
            cfHost.SetStyle(LyricStyleId.CodeFlow);
            cfHost.Sync(lines, LyricTimingKind.WordTimed, 4.25, 0.5, false, null, new LightSettings(), null, "Kıyıda", "Ahenk", true, false, 1);
            byte[] cfLeft = RenderPixels(cfHost, 800, 450);
            cfHost.Sync(lines, LyricTimingKind.WordTimed, 6.60, 0.5, false, null, new LightSettings(), null, "Kıyıda", "Ahenk", true, false, 1);
            byte[] cfRight = RenderPixels(cfHost, 800, 450);
            Assert.That(MaxDiff(cfLeft, cfRight) > 35, "9.6.1 CodeFlow active-word cursor & underline progress visibly across line");

            // Lighting multi-monitor continuity across Pause -> Resume -> Track change
            var eng = new LightingEngine();
            var ls = new LightSettings { Mode = "Silk Current", Brightness = 85, ReducedMotion = true };
            var af = new AudioFrame { Energy = 0.85, Bass = 0.80, HasSpectrum = true };
            var stPlay = eng.Update(af, ls, true, 0.016, 1.0, null);
            double playInt = stPlay.Intensity;
            var stPause = eng.Update(new AudioFrame(), ls, false, 0.5, 1.5, null);
            double pauseInt = stPause.Intensity;
            var stResume = eng.Update(af, ls, true, 0.016, 1.516, null);
            Assert.That(pauseInt <= playInt && Math.Abs(stResume.Intensity - pauseInt) < 0.05,
                "9.6.1 Lighting calms on pause and avoids flash burst on resume under ReducedMotion");
        }

        // P1 Section 12: Separated Performance Measurement (Playback/Choreography/Sync vs Full Render)
        public static void RunPerformanceBenchmark()
        {
            var lines = LrcParser.Parse(RichTurkishLrc);
            var s = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = "WordJourney" };
            var d3 = new List<DisplayDescriptor>
            {
                MakeDisplay("B1", 1, true, 0, 0, 1280, 720),
                MakeDisplay("B2", 2, false, 1280, 0, 1280, 720),
                MakeDisplay("B3", 3, false, 2560, 0, 1280, 720)
            };
            s.DualRoles["B1"] = "AlbumCanvas"; s.DualRoles["B2"] = "Relay"; s.DualRoles["B3"] = "Relay";
            var topo = DisplayTopology.BuildLayout(d3, new[] { "B1", "B2", "B3" }, "Compact", "Center", 0, "HideBehindBezel", "OuterPerimeter");
            DualPerspective.Assign(topo, s);

            var host = new LyricStageHost { Width = 1280, Height = 720 };
            host.SetStyle(LyricStyleId.KineticType);
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);

            // Warmup
            for (int w = 0; w < 5; w++)
            {
                double samp;
                var ch = DualPerspective.EvaluateChoreography(topo.ActiveViewports[1], topo, s, lines, LyricTimingKind.WordTimed, 1.5 + w * 0.2, 0.6, false, out samp);
                host.SetChoreographyState(ch);
                host.Sync(lines, LyricTimingKind.WordTimed, samp, 0.6, false, null, s, null, "Kıyıda", "Ahenk", true, false, 1);
                host.Measure(new Size(1280, 720)); host.Arrange(new Rect(0, 0, 1280, 720)); host.UpdateLayout();
                rtb.Clear(); rtb.Render(host);
            }

            GC.Collect(); GC.WaitForPendingFinalizers();
            long memBefore = GC.GetTotalMemory(false);
            int g0Before = GC.CollectionCount(0), g1Before = GC.CollectionCount(1);

            const int N = 60;
            var choreoMs = new List<double>(N);
            var syncMs = new List<double>(N);
            var renderMs = new List<double>(N);
            var sw = new Stopwatch();

            for (int i = 0; i < N; i++)
            {
                double t = 1.2 + i * 0.08;
                sw.Restart();
                double samp;
                var ch = DualPerspective.EvaluateChoreography(topo.ActiveViewports[1], topo, s, lines, LyricTimingKind.WordTimed, t, 0.65, false, out samp);
                sw.Stop();
                choreoMs.Add(sw.Elapsed.TotalMilliseconds);

                sw.Restart();
                host.SetChoreographyState(ch);
                host.Sync(lines, LyricTimingKind.WordTimed, samp, 0.65, false, null, s, null, "Kıyıda", "Ahenk", true, false, 1);
                host.InvalidateArrange(); host.Measure(new Size(1280, 720)); host.Arrange(new Rect(0, 0, 1280, 720)); host.UpdateLayout();
                sw.Stop();
                syncMs.Add(sw.Elapsed.TotalMilliseconds);

                sw.Restart();
                rtb.Clear(); rtb.Render(host);
                sw.Stop();
                renderMs.Add(sw.Elapsed.TotalMilliseconds);
            }

            long memAfter = GC.GetTotalMemory(false);
            int g0Delta = GC.CollectionCount(0) - g0Before, g1Delta = GC.CollectionCount(1) - g1Before;
            double wsMb = Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0);

            choreoMs.Sort(); syncMs.Sort(); renderMs.Sort();
            double p50C = choreoMs[N / 2], p95C = choreoMs[(int)(N * 0.95)];
            double p50S = syncMs[N / 2], p95S = syncMs[(int)(N * 0.95)];
            double p50R = renderMs[N / 2], p95R = renderMs[(int)(N * 0.95)], p99R = renderMs[Math.Min(N - 1, (int)(N * 0.99))];

            Console.WriteLine(string.Format("  PHASE961_BENCH|choreo_p50={0:F3}ms|choreo_p95={1:F3}ms|sync_p50={2:F3}ms|sync_p95={3:F3}ms|rtbRender_p50={4:F2}ms|rtbRender_p95={5:F2}ms|rtbRender_p99={6:F2}ms|heapDeltaKB={7:F1}|gc0={8}|gc1={9}|wsMB={10:F1}",
                p50C, p95C, p50S, p95S, p50R, p95R, p99R, (memAfter - memBefore) / 1024.0, g0Delta, g1Delta, wsMb));
            Assert.That(p95C < 1.5 && p95S < 6.0, "9.6.1 Choreography and Sync stay lightweight within budget");
        }

        static byte[] RenderPixels(LyricStageHost host, int w, int h)
        {
            host.InvalidateArrange();
            host.Measure(new Size(w, h));
            host.Arrange(new Rect(0, 0, w, h));
            host.UpdateLayout();
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            byte[] px = new byte[w * h * 4];
            rtb.CopyPixels(px, w * 4, 0);
            return px;
        }

        static int MaxDiff(byte[] a, byte[] b)
        {
            int m = 0;
            for (int i = 0; i < a.Length && i < b.Length; i++)
            {
                int d = Math.Abs(a[i] - b[i]);
                if (d > m) m = d;
            }
            return m;
        }

        static double AvgBrightSum(byte[] px)
        {
            long sum = 0;
            for (int i = 0; i < px.Length; i += 4)
                sum += px[i] + px[i + 1] + px[i + 2];
            return (double)sum / Math.Max(1, px.Length / 4);
        }
    }
}
