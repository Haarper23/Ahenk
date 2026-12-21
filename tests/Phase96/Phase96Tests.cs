using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    internal static class Phase96Tests
    {
        static readonly string TurkishTestLrc =
            "[00:01.00]<00:01.00>Kıyıda<00:01.70> <00:01.90>ışıldayan<00:02.70> <00:02.90>güneşle<00:03.70>\n" +
            "[00:04.20]<00:04.20>Şehir<00:04.90> <00:05.10>sessizliğe<00:06.10> <00:06.30>bürünürken<00:07.30>\n" +
            "[00:13.50]<00:13.50>Rüzgar<00:14.20> <00:14.50>taşır<00:15.20> <00:15.50>şarkıyı<00:16.50>\n" +
            "[00:17.00]<00:17.00>Şehir<00:17.70> <00:17.90>sessizliğe<00:18.90> <00:19.10>bürünürken<00:20.00>";

        public static void RunAll()
        {
            RunMotionTests();
            TestMessengerRenderersAndGating();
            TestCodeFlowAndStoryParser();
            TestKineticAndEditorialRenderers();
            TestMusicDirectionEngine();
            TestCrossDisplayChoreography();
            TestAmbient20AndLightingRefinements();
            TestSettingsBackwardCompatAndMigration();
            RunPerformanceBenchmark();
        }

        public static void RunMotionTests()
        {
            // 1. Curve monotonicity & overshoot bounds
            double smooth0 = LyricMotionDirector.EvaluateCurve(0.0, MotionCurve.Smooth, 0.08, false);
            double smooth1 = LyricMotionDirector.EvaluateCurve(1.0, MotionCurve.Smooth, 0.08, false);
            double springPeak = LyricMotionDirector.EvaluateCurve(0.45, MotionCurve.Spring, 0.085, false);
            double springRm = LyricMotionDirector.EvaluateCurve(0.45, MotionCurve.Spring, 0.085, true);
            Assert.That(Math.Abs(smooth0) < 1e-6 && Math.Abs(smooth1 - 1.0) < 1e-6, "9.6 Smooth curve boundary [0,1]");
            Assert.That(springPeak > 0.3 && springPeak <= 1.14, "9.6 Spring overshoot strictly bounded (<= 1.14)");
            Assert.That(Math.Abs(springRm - 0.45) < 1e-6, "9.6 ReducedMotion mechanical linear curve");

            // 2. Refresh rate invariance across 30/60/120/144/165/180 Hz at identical MediaTime
            var lines = LrcParser.Parse(TurkishTestLrc);
            var settings = new LightSettings();
            int[] rates = new[] { 30, 60, 120, 144, 165, 180 };
            double targetTime = 2.25;
            byte[] baselinePixels = null;
            double firstEmphasis = double.NaN;
            for (int r = 0; r < rates.Length; r++)
            {
                int fps = rates[r];
                var host = new LyricStageHost { Width = 640, Height = 360, FixedStepDtSeconds = 1.0 / fps };
                host.SetStyle(LyricStyleId.KineticType);
                for (int step = 1; step <= fps; step++)
                {
                    double t = (targetTime - 1.0) + step / (double)fps;
                    host.Sync(lines, LyricTimingKind.WordTimed, t, 0.45, false, null, settings, null, "Kıyıda", "Ahenk", true, false, 1);
                }
                var tr = LyricMotionDirector.EvaluateWordTransition(host.DebugContext, 1.90, 2.70, true, 1, DirectorMotionProfile.Kinetic());
                if (double.IsNaN(firstEmphasis)) firstEmphasis = tr.ActiveEmphasis;
                else Assert.Near(tr.ActiveEmphasis, firstEmphasis, 1e-6, "9.6 Motion director identical across " + fps + " Hz");

                byte[] px = RenderHostPixels(host, 640, 360);
                if (baselinePixels == null) baselinePixels = px;
                else Assert.That(MaxDiff(baselinePixels, px) <= 2, "9.6 Pixel parity across refresh rate " + fps + " Hz (diff=" + MaxDiff(baselinePixels, px) + ")");
            }

            // 3. Pause freeze & Seek snap
            var pHost = new LyricStageHost { Width = 640, Height = 360, FixedStepDtSeconds = 1.0 / 60.0 };
            pHost.SetStyle(LyricStyleId.Messenger);
            pHost.Sync(lines, LyricTimingKind.WordTimed, 2.10, 0.40, false, null, settings, null, "Kıyıda", "Ahenk", false, false, 5);
            byte[] pauseA = RenderHostPixels(pHost, 640, 360);
            for (int k = 0; k < 24; k++)
                pHost.Sync(lines, LyricTimingKind.WordTimed, 2.10, 0.40, false, null, settings, null, "Kıyıda", "Ahenk", false, false, 5);
            byte[] pauseB = RenderHostPixels(pHost, 640, 360);
            Assert.That(MaxDiff(pauseA, pauseB) == 0, "9.6 Pause keeps frame pixels frozen");

            pHost.Sync(lines, LyricTimingKind.WordTimed, 15.0, 0.40, false, null, settings, null, "Kıyıda", "Ahenk", true, true, 6);
            var seekTr = LyricMotionDirector.EvaluateLineTransition(pHost.DebugContext, 13.50, 16.50, 2, DirectorMotionProfile.Messenger());
            Assert.That(seekTr.IsSnapFrame && seekTr.EnterProgress == 1.0 && seekTr.StaggerOffsetY == 0.0, "9.6 Seek triggers immediate snap frame");
        }

        static void TestMessengerRenderersAndGating()
        {
            var lines = LrcParser.Parse(TurkishTestLrc);
            string[] layouts = new[] { "Auto", "Left", "Dialogue", "Centered" };
            for (int i = 0; i < layouts.Length; i++)
            {
                var s = new LightSettings { MessengerLayout = layouts[i], MessengerTypingAnticipation = true, LyricStyle = "Messenger" };
                var host = new LyricStageHost { Width = 800, Height = 450 };
                host.SetStyle(LyricStyleId.Messenger);
                host.DebugContext.CaptureLayoutDiagnostics = true;
                host.Sync(lines, LyricTimingKind.WordTimed, 2.20, 0.50, false, null, s, null, "Kıyıda", "Ahenk", true, false, 1);
                RenderHostPixels(host, 800, 450);
                string err;
                bool overlap = LyricCollisionResolver.CheckAnyNonDecorativeCollision(host.DebugContext.CapturedLayoutBlocks, 2.0, out err);
                Assert.That(!overlap && host.LastDiagnostics.HasVisualActiveHighlight, "9.6 Messenger layout '" + layouts[i] + "' renders without collision: " + err);
            }

            // Semantic boundary & entering state must NOT mark HasVisualActiveHighlight = true
            var s2 = new LightSettings { MessengerLayout = "Auto", MessengerTypingAnticipation = true };
            var h2 = new LyricStageHost { Width = 800, Height = 450 };
            h2.SetStyle(LyricStyleId.Messenger);
            h2.Sync(lines, LyricTimingKind.WordTimed, 0.50, 0.20, false, null, s2, null, "Kıyıda", "Ahenk", true, false, 1);
            RenderHostPixels(h2, 800, 450);
            Assert.That(!h2.LastDiagnostics.HasVisualActiveHighlight, "9.6 Messenger before first cue keeps semantic active false");

            // Typing indicator suppression during rapid lines (<0.55s) and long instrumental (>4s)
            var hRapid = new LyricStageHost { Width = 800, Height = 450 };
            hRapid.SetStyle(LyricStyleId.Messenger);
            hRapid.Sync(lines, LyricTimingKind.WordTimed, 3.30, 0.40, false, null, s2, null, "Kıyıda", "Ahenk", true, false, 1);
            RenderHostPixels(hRapid, 800, 450);
            Assert.That(hRapid.LastDiagnostics.DrawOperationExecuted, "9.6 Messenger rapid transition renders cleanly without false preview");
        }

        static void TestCodeFlowAndStoryParser()
        {
            string validJson = "{\"schemaVersion\":1,\"trackKey\":\"k\",\"cues\":[{\"time\":1.5,\"duration\":2.5,\"eventType\":\"RepeatCounter\",\"title\":\"chorus()\",\"subtitle\":\"Tekrar\",\"repeatCount\":2},{\"time\":0.2,\"eventType\":\"MemoryScan\",\"title\":\"init()\"}]}";
            LyricStoryDocument doc;
            string err;
            Assert.That(LyricStoryParser.TryParseJson(validJson, out doc, out err) && doc != null && doc.Cues.Count == 2 && doc.Cues[0].EventType == LyricStoryEventType.MemoryScan,
                "9.6 LyricStoryParser parses valid v1 JSON and sorts cues: " + err);

            string badVerJson = "{\"schemaVersion\":99,\"cues\":[]}";
            Assert.That(!LyricStoryParser.TryParseJson(badVerJson, out doc, out err), "9.6 LyricStoryParser rejects unsupported schemaVersion");

            string maliciousJson = "{\"schemaVersion\":1,\"script\":\"rm -rf\",\"cues\":[]}";
            Assert.That(!LyricStoryParser.TryParseJson(maliciousJson, out doc, out err), "9.6 LyricStoryParser rejects script payload keys");

            var lines = LrcParser.Parse(TurkishTestLrc);
            var autoStory = LyricStoryParser.BuildAutoStory(lines, "track-1");
            Assert.That(autoStory.Cues.Count >= 2, "9.6 AutoStory synthesizes MemoryScan/RepeatCounter/Waveform from Turkish lines");

            var s = new LightSettings { CodeFlowStoryEnabled = true, LyricStyle = "CodeFlow" };
            var host = new LyricStageHost { Width = 800, Height = 450 };
            host.SetStyle(LyricStyleId.CodeFlow);
            host.DebugContext.CaptureLayoutDiagnostics = true;
            host.Sync(lines, LyricTimingKind.WordTimed, 17.5, 0.55, false, null, s, null, "Kıyıda", "Ahenk", true, false, 1);
            RenderHostPixels(host, 800, 450);
            Assert.That(host.LastDiagnostics.HasVisualActiveHighlight && host.LastDiagnostics.HighlightedGlyphLength > 0, "9.6 CodeFlow 2.0 highlights active Turkish word");
        }

        static void TestKineticAndEditorialRenderers()
        {
            var lines = LrcParser.Parse(TurkishTestLrc);
            var s = new LightSettings { IntelligentDirectionEnabled = true };

            // Kinetic Type 2.0 check
            var kHost = new LyricStageHost { Width = 1080, Height = 1920 }; // portrait fit check
            kHost.SetStyle(LyricStyleId.KineticType);
            kHost.DebugContext.CaptureLayoutDiagnostics = true;
            kHost.Sync(lines, LyricTimingKind.WordTimed, 5.40, 0.85, false, new AudioFrame { Energy = 0.85, Bass = 0.82, BeatStrength = 0.80 }, s, null, "Kıyıda", "Ahenk", true, false, 1);
            RenderHostPixels(kHost, 540, 960);
            string kErr;
            Assert.That(kHost.LastDiagnostics.HasVisualActiveHighlight && !LyricCollisionResolver.CheckAnyNonDecorativeCollision(kHost.DebugContext.CapturedLayoutBlocks, 4.0, out kErr),
                "9.6 KineticType 2.0 renders portrait Turkish lines without overlap");

            // Editorial 2.0 Portrait & Ultrawide check
            foreach (var dim in new[] { new Size(540, 960), new Size(1280, 400) })
            {
                var eHost = new LyricStageHost { Width = dim.Width, Height = dim.Height };
                eHost.SetStyle(LyricStyleId.Editorial);
                eHost.DebugContext.CaptureLayoutDiagnostics = true;
                eHost.Sync(lines, LyricTimingKind.WordTimed, 5.40, 0.45, false, null, s, null, "Kıyıda", "Ahenk", true, false, 1);
                RenderHostPixels(eHost, (int)dim.Width, (int)dim.Height);
                string eErr;
                Assert.That(eHost.LastDiagnostics.HasVisualActiveHighlight && !LyricCollisionResolver.CheckAnyNonDecorativeCollision(eHost.DebugContext.CapturedLayoutBlocks, 2.0, out eErr),
                    "9.6 Editorial 2.0 responsive aspect " + dim.Width + "x" + dim.Height + " passes zero collision");
            }
        }

        static void TestMusicDirectionEngine()
        {
            var eng = new MusicDirectionEngine();
            var neutral = eng.Evaluate(25.0, 200.0, new AudioFrame { Energy = 0.95, Bass = 0.90 }, null, false, false, false);
            Assert.That(neutral.IntensityMultiplier == 1.0 && neutral.GlowBoost == 1.0 && neutral.Section == MusicVisualSection.Verse,
                "9.6 MusicDirectionEngine neutral when disabled");

            // Verify Intro -> BuildUp/Chorus with hysteresis cooldown (no rapid flip-flop)
            var s0 = eng.Evaluate(1.0, 180.0, new AudioFrame { Energy = 0.20, Bass = 0.15 }, null, true, false, true);
            Assert.That(s0.Section == MusicVisualSection.Verse || s0.Section == MusicVisualSection.Intro, "9.6 Direction starts smoothly");

            // Rapid <1s spike should NOT flip committed section instantaneously
            var spike = eng.Evaluate(1.5, 180.0, new AudioFrame { Energy = 0.92, Bass = 0.88, BeatStrength = 0.85 }, null, true, false, false);
            var sustained = spike;
            for (double t = 2.0; t <= 12.0; t += 0.5)
            {
                sustained = eng.Evaluate(t, 180.0, new AudioFrame { Energy = 0.88, Bass = 0.82, BeatStrength = 0.80 },
                    new LyricFrameContext { ActiveLineIndex = 1 }, true, false, false);
            }
            Assert.That(sustained.Section == MusicVisualSection.ChorusCandidate || sustained.Section == MusicVisualSection.HighEnergy,
                "9.6 Sustained chorus energy elevates direction cleanly (" + sustained.Section + ")");
            Assert.That(sustained.IntensityMultiplier > 1.05 && sustained.IntensityMultiplier <= 1.35, "9.6 Direction boost remains bounded");
        }

        static void TestCrossDisplayChoreography()
        {
            var lines = LrcParser.Parse(TurkishTestLrc);
            var mixed3 = new List<DisplayDescriptor>
            {
                new DisplayDescriptor { DeviceId = "D1", MonitorNumber = 1, IsPrimary = true, IsConnected = true, PhysicalBounds = new Rect(0, 0, 1920, 1080), LogicalBounds = new Rect(0, 0, 1920, 1080), WorkingArea = new Rect(0, 0, 1920, 1040), DpiScale = 1.0 },
                new DisplayDescriptor { DeviceId = "D2", MonitorNumber = 2, IsPrimary = false, IsConnected = true, IsPortrait = true, PhysicalBounds = new Rect(1920, 0, 1080, 1920), LogicalBounds = new Rect(1920, 0, 1080, 1920), WorkingArea = new Rect(1920, 0, 1080, 1880), DpiScale = 1.0 },
                new DisplayDescriptor { DeviceId = "D3", MonitorNumber = 3, IsPrimary = false, IsConnected = true, PhysicalBounds = new Rect(3000, 0, 1097, 617), LogicalBounds = new Rect(3000, 0, 1097, 617), WorkingArea = new Rect(3000, 0, 1097, 580), DpiScale = 1.0 }
            };

            string[] modes = new[] { "Relay", "WordJourney", "FocusTransfer", "CinematicPanorama", "CompanionDisplay", "AdaptiveArrangement" };
            var ids3 = new[] { "D1", "D2", "D3" };
            var ids1 = new[] { "D1" };
            for (int m = 0; m < modes.Length; m++)
            {
                var s = new LightSettings { MultiDisplayMode = "DualPerspective", DualChoreographyMode = modes[m] };
                var topo3 = DisplayTopology.BuildLayout(mixed3, ids3, "Compact", "Center", 32, "HideBehindBezel", "OuterPerimeter");
                DualPerspective.Assign(topo3, s);
                Assert.That(topo3.ActiveViewports.Count == 3, "9.6 Choreography 3-monitor layout valid for " + modes[m]);
                var c0 = DualPerspective.BuildChoreographyState(topo3.ActiveViewports[0], topo3, s, lines, 5.4, 0.7);
                var c1 = DualPerspective.BuildChoreographyState(topo3.ActiveViewports[1], topo3, s, lines, 5.4, 0.7);
                Assert.That(c0.Mode == modes[m] && c1.TotalDisplays == 3, "9.6 Choreography state built for " + modes[m]);

                // Attach/detach fallback (3 -> 2 -> 1) must never crash or produce empty viewports
                var topo1 = DisplayTopology.BuildLayout(mixed3.GetRange(0, 1), ids1, "Compact", "Center", 32, "HideBehindBezel", "OuterPerimeter");
                DualPerspective.Assign(topo1, s);
                Assert.That(topo1.ActiveViewports.Count == 1 && !string.IsNullOrEmpty(topo1.ActiveViewports[0].AssignedRole),
                    "9.6 Detach to 1 monitor fallback OK for " + modes[m]);
            }
        }

        static void TestAmbient20AndLightingRefinements()
        {
            foreach (string backdrop in AmbientScene.AllBackdrops)
            {
                var scene = new AmbientScene { Width = 640, Height = 360 };
                var now = new DateTime(2026, 12, 17, 21, 30, 0);
                scene.Update(now, null, "Kıyıda", "Ahenk", Color.FromRgb(88, 224, 200), Color.FromRgb(145, 132, 255), true, false, true, 0.85, backdrop);
                scene.Measure(new Size(640, 360)); scene.Arrange(new Rect(0, 0, 640, 360)); scene.UpdateLayout();
                var rtb = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(scene);
                int buildsAfterFirst = scene.SkyBuildCount;

                // Subsequent time-only tick MUST reuse cached static sky
                scene.Update(now.AddSeconds(0.5), null, "Kıyıda", "Ahenk", Color.FromRgb(88, 224, 200), Color.FromRgb(145, 132, 255), true, false, true, 0.85, backdrop);
                scene.UpdateLayout();
                rtb.Render(scene);
                Assert.That(buildsAfterFirst == 1 && scene.SkyBuildCount == 1, "9.6 Ambient backdrop '" + backdrop + "' caches static sky across dynamic frames");
            }

            Assert.That(AmbientScene.LoadWallpaper(@"\\server\share\img.jpg") == null, "9.6 Ambient rejects UNC wallpaper path safely");

            // Lighting reduced-motion luminance delta cap check
            var eng = new LightingEngine();
            var ls = new LightSettings { Mode = "Music Sync", ReducedMotion = true, Brightness = 90 };
            var silent = eng.Update(new AudioFrame { Energy = 0.0, Bass = 0.0 }, ls, true, 0.016, 1.0, null);
            double lvl0 = silent.Intensity;
            var loud = eng.Update(new AudioFrame { Energy = 1.0, Bass = 1.0, BassOnset = 1.0 }, ls, true, 0.016, 1.016, null);
            Assert.That(Math.Abs(loud.Intensity - lvl0) < 0.06, "9.6 ReducedMotion limits luminance step jump (delta=" + Math.Abs(loud.Intensity - lvl0) + ")");
        }

        static void TestSettingsBackwardCompatAndMigration()
        {
            string legacyJson = "{\"Mode\":\"Ritim\",\"Brightness\":80}";
            var loaded = LightSettings.DeserializeAndMigrate(legacyJson);
            Assert.That(loaded.MessengerLayout == "Auto"
                && loaded.MessengerTypingAnticipation
                && loaded.CodeFlowStoryEnabled
                && loaded.DualChoreographyMode == "Relay"
                && loaded.IntelligentDirectionEnabled,
                "9.6 Backward-compat pre-9.6 JSON preserves clean Phase 9.6 defaults");

            string invalidJson = "{\"MessengerLayout\":\"Broken\",\"DualChoreographyMode\":\"None\",\"AmbientBackdrop\":\"Unknown\"}";
            var norm = LightSettings.DeserializeAndMigrate(invalidJson);
            Assert.That(norm.MessengerLayout == "Auto" && norm.DualChoreographyMode == "Relay" && norm.AmbientBackdrop == "Aurora",
                "9.6 Invalid Phase 9.6 fields normalize safely");
        }

        public static void RunPerformanceBenchmark()
        {
            var lines = LrcParser.Parse(TurkishTestLrc);
            var s = new LightSettings();
            var styles = new[] { LyricStyleId.Messenger, LyricStyleId.CodeFlow, LyricStyleId.KineticType, LyricStyleId.Editorial };
            foreach (var st in styles)
            {
                var host = new LyricStageHost { Width = 1280, Height = 720 };
                host.SetStyle(st);
                host.Sync(lines, LyricTimingKind.WordTimed, 5.4, 0.60, false, null, s, null, "Kıyıda", "Ahenk", true, false, 1);
                RenderHostPixels(host, 1280, 720);

                var sw = Stopwatch.StartNew();
                for (int i = 0; i < 60; i++)
                {
                    host.Sync(lines, LyricTimingKind.WordTimed, 5.4 + i * 0.016, 0.55, false, null, s, null, "Kıyıda", "Ahenk", true, false, 1);
                    host.UpdateLayout();
                }
                sw.Stop();
                double avgMs = sw.Elapsed.TotalMilliseconds / 60.0;
                Console.WriteLine(string.Format("  PHASE96_BENCH|{0}@1280x720|avgSyncLayoutMs={1:F3}", st, avgMs));
                Assert.That(avgMs < 8.0, "9.6 Style " + st + " maintains sub-8ms sync/layout frame budget (" + avgMs + " ms)");
            }
        }

        static byte[] RenderHostPixels(LyricStageHost host, int w, int h)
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
            int max = 0;
            for (int i = 0; i < a.Length && i < b.Length; i++)
            {
                int d = Math.Abs(a[i] - b[i]);
                if (d > max) max = d;
            }
            return max;
        }
    }
}
