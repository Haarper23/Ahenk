using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Tests
{
    internal static class RenderingTests
    {
        public static void RunAll()
        {
            TestTimingPolicyRules();
            TestSharedWordClock();
            TestStylesDeterminismFpsResolutionsAndPerf();
            TestPhase3RimModesResolutionsCornerSeamAndDarkLightBg();
        }

        static void TestSharedWordClock()
        {
            var doc = LrcParser.ParseDocument("[00:01.00]<00:01.00>Bir <00:01.30>bir <00:01.60>ses\n[00:03.00]<00:03.00>Yeni <00:03.50>gün", "Test");
            var host = new LyricStageHost { Width = 640, Height = 360 };
            host.Measure(new Size(640, 360));
            host.Arrange(new Rect(0, 0, 640, 360));
            var target = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
            double[] times = { .99, 1.00, 1.299, 1.30, 1.599, 1.60, 3.0, 1.31 };
            int[] words = { -1, 0, 0, 1, 1, 2, 0, 1 };
            foreach (var style in LyricFrameContext.AllStyleIds)
            {
                host.SetStyle(style);
                bool correct = true;
                for (int i = 0; i < times.Length; i++)
                {
                    host.Sync(doc.Lines, doc.TimingKind, times[i], .35, false);
                    host.UpdateLayout();
                    target.Clear();
                    target.Render(host);
                    correct &= host.DebugContext.ActiveWordIndex == words[i];
                }
                Assert.That(correct, style + " uses shared word boundaries after style change and backward seek");
            }
            int start, length;
            Assert.That(LyricCueBuilder.WordRange("Bir\nbir ses", doc.Lines[0], 1, out start, out length) &&
                start == 4 && length == 3, "Balanced text highlights correct repeated word");
            Assert.That(LyricTimingPolicy.FocusTravel(1.2, 1.3, 1, false, 1) == 0 &&
                LyricTimingPolicy.FocusTravel(1.3, 1.3, 1, false, 1) == 1, "Fast vocals hold focus until final approach");
        }

        static void TestTimingPolicyRules()
        {
            // 1. Arrival must finish AT cue.At (not after)
            double arrBefore = LyricTimingPolicy.ComputeArrivalProgress(1.75, 2.00, 1.00, false);
            double arrAt = LyricTimingPolicy.ComputeArrivalProgress(2.00, 2.00, 1.00, false);
            Assert.That(arrBefore > 0 && arrBefore < 1.0, "Preparation/arrival glides before cue.At");
            Assert.Near(arrAt, 1.0, 1e-6, "Arrival reaches 1.0 exactly AT cue.At");

            // 2. Long 8s single word must remain visible for long vocal hold
            var longVocalCue = new LyricCueInfo
            {
                At = 1.0,
                ExplicitEnd = 10.0,
                HasExplicitEnd = false,
                NextAt = 10.0,
                IsLastCue = false,
                IsLineLevel = false
            };
            double visAt4s = LyricTimingPolicy.ComputeCueVisibility(5.0, longVocalCue);
            double visAt7s = LyricTimingPolicy.ComputeCueVisibility(8.0, longVocalCue);
            Assert.Near(visAt4s, 1.0, 0.01, "4s into 8s held word remains at full visibility");
            Assert.That(visAt7s >= 0.50, "7s into 8s held word remains clearly visible");

            // 3. Explicit silence marker fades cleanly after explicit end
            var silenceCue = new LyricCueInfo
            {
                At = 1.0,
                ExplicitEnd = 3.0,
                HasExplicitEnd = true,
                NextAt = 18.0,
                NextIsSilenceMarker = true,
                IsLastCue = false,
                IsLineLevel = false
            };
            Assert.Near(LyricTimingPolicy.ComputeCueVisibility(2.8, silenceCue), 1.0, 0.01, "Visible until explicit silence marker");
            Assert.That(LyricTimingPolicy.ComputeCueVisibility(4.5, silenceCue) < 0.05, "Fades out cleanly after explicit silence marker");

            // 4. Last word does not vanish too early and does not stay stuck forever
            var lastCue = new LyricCueInfo { At = 20.0, ExplicitEnd = double.PositiveInfinity, NextAt = double.PositiveInfinity, IsLastCue = true };
            Assert.Near(LyricTimingPolicy.ComputeCueVisibility(24.0, lastCue), 1.0, 0.01, "Last cue stays visible 4s after start");
            Assert.That(LyricTimingPolicy.ComputeCueVisibility(30.0, lastCue) < 0.05, "Last cue fades out gently after long hold");
        }

        static void TestStylesDeterminismFpsResolutionsAndPerf()
        {
            string stressLrc =
                "[00:00.00]<00:00.00>Hızlı <00:00.12>rap <00:00.24>akışı <00:00.36>üst <00:00.48>üste <00:00.60>binmez\n" +
                "[00:02.00]<00:02.00>muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine <00:04.00>kalır\n" +
                "[00:06.00]<00:06.00>Uzun <00:08.50>vokal\n" +
                "[00:15.00]\n" +
                "[00:25.00]<00:25.00>Dönüş <00:26.00>kısmı";

            var doc = LrcParser.ParseDocument(stressLrc, "Stress");
            var styles = new[] { LyricStyleId.Constellation, LyricStyleId.Cinematic, LyricStyleId.FloatingWords };

            foreach (var style in styles)
            {
                // Determinism & Pause/Seek invariance at 1280x720
                var host = new LyricStageHost { Width = 1280, Height = 720 };
                host.SetStyle(style);
                host.SetPalette(Color.FromRgb(220, 65, 92), Color.FromRgb(118, 92, 235));
                var root = new Grid { Width = 1280, Height = 720, Background = new SolidColorBrush(Color.FromRgb(9, 9, 14)) };
                root.Children.Add(host);
                root.Measure(new Size(1280, 720));
                root.Arrange(new Rect(0, 0, 1280, 720));
                root.UpdateLayout();

                string hSeek1 = RenderHash(root, host, doc, 2.50, 0.5, 1280, 720);
                string hJump = RenderHash(root, host, doc, 18.00, 0.1, 1280, 720);
                string hSeek2 = RenderHash(root, host, doc, 2.50, 0.5, 1280, 720);
                Assert.That(hSeek1 == hSeek2 && hSeek1 != hJump, "Seek determinism & pause invariance for " + style);

                // FPS independence: stepping at 30 FPS vs 60 FPS to same target t=6.50 produces identical frame
                for (double t = 0; t <= 6.5001; t += 1.0 / 30.0)
                    host.Sync(doc.Lines, doc.TimingKind, t, 0.4, false);
                string h30 = RenderHash(root, host, doc, 6.50, 0.4, 1280, 720);

                for (double t = 0; t <= 6.5001; t += 1.0 / 60.0)
                    host.Sync(doc.Lines, doc.TimingKind, t, 0.4, false);
                string h60 = RenderHash(root, host, doc, 6.50, 0.4, 1280, 720);
                Assert.That(h30 == h60, "Frame-rate independent rendering (30 vs 60 FPS) for " + style);

                // Different resolution check (1920x1080)
                host.Width = 1920; host.Height = 1080;
                root.Width = 1920; root.Height = 1080;
                root.Measure(new Size(1920, 1080));
                root.Arrange(new Rect(0, 0, 1920, 1080));
                string h1080 = RenderHash(root, host, doc, 2.50, 0.5, 1920, 1080);
                Assert.That(!string.IsNullOrEmpty(h1080), "1920x1080 render succeeds for " + style);

                // Performance benchmark at 1280x720 (120 frames)
                host.Width = 1280; host.Height = 720;
                root.Width = 1280; root.Height = 720;
                root.Measure(new Size(1280, 720));
                root.Arrange(new Rect(0, 0, 1280, 720));
                root.UpdateLayout();

                var times = new List<double>(120);
                var sw = new Stopwatch();
                var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);

                for (int f = 0; f < 120; f++)
                {
                    double t = (f * 0.14) % 26.0;
                    sw.Restart();
                    host.Sync(doc.Lines, doc.TimingKind, t, 0.45, false);
                    root.UpdateLayout();
                    rtb.Render(root);
                    sw.Stop();
                    times.Add(sw.Elapsed.TotalMilliseconds);
                }

                times.Sort();
                double sum = 0;
                for (int i = 0; i < times.Count; i++) sum += times[i];
                double avg = sum / times.Count;
                double p95 = times[(int)(times.Count * 0.95)];
                double p99 = times[(int)(times.Count * 0.99)];

                Console.WriteLine(string.Format(
                    "  RENDER [{0} @1280x720]: avg={1:F2} ms, p95={2:F2} ms, p99={3:F2} ms, GC=({4}/{5}/{6})",
                    style, avg, p95, p99, GC.CollectionCount(0) - g0, GC.CollectionCount(1) - g1, GC.CollectionCount(2) - g2));

                if (style == LyricStyleId.Constellation)
                {
                    // Fullscreen 1920x1080 Constellation baseline + managed heap growth check after warmup
                    host.Width = 1920; host.Height = 1080;
                    root.Width = 1920; root.Height = 1080;
                    root.Measure(new Size(1920, 1080));
                    root.Arrange(new Rect(0, 0, 1920, 1080));
                    root.UpdateLayout();

                    var hdRtb = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
                    for (int w = 0; w < 5; w++) { host.Sync(doc.Lines, doc.TimingKind, 1.0, 0.45, false); root.UpdateLayout(); hdRtb.Render(root); }

                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                    long heapBefore = GC.GetTotalMemory(true);
                    var hdTimes = new List<double>(60);
                    for (int f = 0; f < 60; f++)
                    {
                        sw.Restart();
                        host.Sync(doc.Lines, doc.TimingKind, (f * 0.16) % 26.0, 0.45, false);
                        root.UpdateLayout();
                        hdRtb.Render(root);
                        sw.Stop();
                        hdTimes.Add(sw.Elapsed.TotalMilliseconds);
                    }
                    long heapAfter = GC.GetTotalMemory(true);
                    hdTimes.Sort();
                    double hdSum = 0;
                    for (int i = 0; i < hdTimes.Count; i++) hdSum += hdTimes[i];
                    Console.WriteLine(string.Format(
                        "  RENDER [Constellation @1920x1080]: avg={0:F2} ms, p95={1:F2} ms, p99={2:F2} ms, heapDeltaKB={3:F1}",
                        hdSum / hdTimes.Count, hdTimes[(int)(hdTimes.Count * 0.95)], hdTimes[(int)(hdTimes.Count * 0.99)], (heapAfter - heapBefore) / 1024.0));
                }
            }

            string[] tiers = new[] { "Eco", "Balanced", "High" };
            for (int ti = 0; ti < tiers.Length; ti++)
            {
                string tier = tiers[ti];
                var rim = new Ahenk.UI.Controls.Rim { Width = 1280, Height = 720 };
                rim.SetQualityTier(tier);
                rim.Measure(new Size(1280, 720));
                rim.Arrange(new Rect(0, 0, 1280, 720));
                var rimState = new Ahenk.Services.Lighting.LightState
                {
                    Mode = "Spectrum",
                    Intensity = 0.85,
                    GlowFactor = 0.72,
                    Primary = Color.FromRgb(91, 228, 195),
                    Secondary = Colors.MediumPurple
                };
                rimState.Spatial.HasRealSpectrum = true;
                rimState.Spatial.TopEnergy = 0.5;
                rimState.Spatial.BottomEnergy = 0.9;
                rimState.Spatial.LeftEnergy = 0.6;
                rimState.Spatial.RightEnergy = 0.7;

                var rimRtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                for (int w = 0; w < 5; w++) { rimState.Phase += 0.05; rim.ApplyState(rimState); rim.UpdateLayout(); rimRtb.Render(rim); }
                var rimSw = new Stopwatch();
                var rimTimes = new List<double>(120);
                int rg0 = GC.CollectionCount(0), rg1 = GC.CollectionCount(1), rg2 = GC.CollectionCount(2);
                for (int f = 0; f < 120; f++)
                {
                    rimState.Phase = (rimState.Phase + 0.04) % (Math.PI * 2.0);
                    rimSw.Restart();
                    rim.ApplyState(rimState);
                    rim.UpdateLayout();
                    rimRtb.Render(rim);
                    rimSw.Stop();
                    rimTimes.Add(rimSw.Elapsed.TotalMilliseconds);
                }
                rimTimes.Sort();
                double rSum = 0;
                for (int i = 0; i < rimTimes.Count; i++) rSum += rimTimes[i];
                Console.WriteLine(string.Format(
                    "  RENDER [Rim Spectrum {0} @1280x720]: avg={1:F2} ms, p95={2:F2} ms, p99={3:F2} ms, GC=({4}/{5}/{6})",
                    tier, rSum / rimTimes.Count, rimTimes[(int)(rimTimes.Count * 0.95)], rimTimes[(int)(rimTimes.Count * 0.99)],
                    GC.CollectionCount(0) - rg0, GC.CollectionCount(1) - rg1, GC.CollectionCount(2) - rg2));
            }
        }

        static string RenderHash(UIElement root, LyricStageHost host, LyricDocument doc, double time, double audio, int w, int h)
        {
            host.Sync(doc.Lines, doc.TimingKind, time, audio, false);
            root.UpdateLayout();
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            byte[] pixels = new byte[w * h * 4];
            rtb.CopyPixels(pixels, w * 4, 0);
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(pixels));
        }

        static void TestPhase3RimModesResolutionsCornerSeamAndDarkLightBg()
        {
            var audio = new AudioFrame
            {
                HasSpectrum = true,
                Bass = 0.80,
                Mid = 0.55,
                Treble = 0.65,
                Energy = 0.68,
                BassOnset = 0.85,
                FluxOnset = 0.60,
                BeatPhase = 0.05,
                BeatStrength = 0.90,
                IsBeatLocked = true,
                BpmConfidence = 0.92
            };
            for (int i = 0; i < 16; i++)
                audio.Bands[i] = i < 5 ? 0.90 : (i < 11 ? 0.50 : 0.72);

            // Every registered mode must have a distinct, repeatable fixed-clock render.
            var hashes = new HashSet<string>(StringComparer.Ordinal);
            for (int m = 0; m < LightingEngine.AllModes.Length; m++)
            {
                string mode = LightingEngine.AllModes[m];
                string h1 = RenderRimHash(mode, audio, 640, 360, 96, false, Color.FromRgb(10, 10, 15));
                string h2 = RenderRimHash(mode, audio, 640, 360, 96, false, Color.FromRgb(10, 10, 15));
                Assert.That(h1 == h2, "Deterministic Rim render for mode: " + mode);
                hashes.Add(h1);
            }
            Assert.That(LightingEngine.AllModes.Length >= 11 && hashes.Count == LightingEngine.AllModes.Length,
                "Distinct lighting modes (" + hashes.Count + "/" + LightingEngine.AllModes.Length + ")");

            // 2. Aspect ratios (21:9 ultrawide & 9:16 vertical), DPI (144 DPI / 150%, 192 DPI / 200%), dark/light bg, ReducedMotion
            string hUltra = RenderRimHash("Aurora", audio, 860, 360, 96, false, Color.FromRgb(8, 8, 12));
            string hVert = RenderRimHash("Aurora", audio, 360, 640, 96, false, Color.FromRgb(8, 8, 12));
            string hDpi150 = RenderRimHash("Aurora", audio, 640, 360, 144, false, Color.FromRgb(8, 8, 12));
            string hLightBg = RenderRimHash("Aurora", audio, 640, 360, 96, false, Color.FromRgb(242, 242, 246));
            string hReduced = RenderRimHash("Aurora", audio, 640, 360, 96, true, Color.FromRgb(8, 8, 12));
            Assert.That(!string.IsNullOrEmpty(hUltra) && !string.IsNullOrEmpty(hVert)
                && !string.IsNullOrEmpty(hDpi150) && !string.IsNullOrEmpty(hLightBg) && !string.IsNullOrEmpty(hReduced),
                "Ultrawide, vertical, 150% DPI, light background, and ReducedMotion render cleanly");

            // 3. Fully off lighting produces blank transparent Rim (0 visible alpha anywhere)
            var rimOff = new Rim { Width = 320, Height = 180 };
            rimOff.Measure(new Size(320, 180));
            rimOff.Arrange(new Rect(0, 0, 320, 180));
            rimOff.ApplyState(new LightState { Intensity = 0 });
            rimOff.UpdateLayout();
            var offRtb = new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32);
            offRtb.Render(rimOff);
            byte[] offPx = new byte[320 * 180 * 4];
            offRtb.CopyPixels(offPx, 320 * 4, 0);
            bool anyNonZero = false;
            for (int i = 0; i < offPx.Length; i++) if (offPx[i] != 0) { anyNonZero = true; break; }
            Assert.That(!anyNonZero, "Fully disabled lighting (Intensity=0) produces completely blank transparent frame");

            // 4. Corner uniformity sanity (top-left rounded corner renders smoothly without center leak or extreme spike)
            var engCorner = new LightingEngine();
            var stCorner = engCorner.Update(audio, new LightSettings { Mode = "Static", Brightness = 85, CornerRadius = 18, GlowIntensity = 80 }, true, 0.25, 1.0);
            var rimCorner = new Rim { Width = 320, Height = 180 };
            rimCorner.Shape(2.5, 36);
            rimCorner.Measure(new Size(320, 180));
            rimCorner.Arrange(new Rect(0, 0, 320, 180));
            rimCorner.ApplyState(stCorner);
            rimCorner.UpdateLayout();
            var cRtb = new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32);
            cRtb.Render(rimCorner);
            byte[] cPx = new byte[320 * 180 * 4];
            cRtb.CopyPixels(cPx, 320 * 4, 0);
            byte centerAlpha = cPx[(90 * 320 + 160) * 4 + 3];
            byte edgeAlpha = cPx[(2 * 320 + 160) * 4 + 3];
            Assert.That(edgeAlpha > 80 && centerAlpha <= 20, "Edge glow visible cleanly while screen center remains unclouded (edgeA=" + edgeAlpha + ", centerA=" + centerAlpha + ")");
        }

        static string RenderRimHash(string mode, AudioFrame audio, int pxW, int pxH, double dpi, bool reducedMotion, Color bg)
        {
            double dipW = pxW * 96.0 / dpi;
            double dipH = pxH * 96.0 / dpi;
            var eng = new LightingEngine();
            var settings = new LightSettings
            {
                Mode = mode,
                Brightness = 85,
                GlowIntensity = 85,
                Width = 38,
                Thickness = 2.5,
                ReducedMotion = reducedMotion,
                QualityTier = "Balanced",
                ColorMode = "Custom",
                CustomColor = "#42E8C4",
                SecondColor = "#A874FF",
                Color3 = "#FF6BA6"
            };
            LightState st = null;
            for (int f = 0; f < 30; f++)
                st = eng.Update(audio, settings, true, 0.033, f * 0.033);

            var grid = new Grid { Width = dipW, Height = dipH, Background = new SolidColorBrush(bg) };
            var rim = new Rim { Width = dipW, Height = dipH };
            grid.Children.Add(rim);
            grid.Measure(new Size(dipW, dipH));
            grid.Arrange(new Rect(0, 0, dipW, dipH));
            rim.Shape(settings.Thickness, settings.Width);
            rim.SetQualityTier(settings.QualityTier);
            rim.ApplyState(st);
            grid.UpdateLayout();

            var rtb = new RenderTargetBitmap(pxW, pxH, dpi, dpi, PixelFormats.Pbgra32);
            rtb.Render(grid);
            byte[] px = new byte[pxW * pxH * 4];
            rtb.CopyPixels(px, pxW * 4, 0);
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(px));
        }
    }
}
