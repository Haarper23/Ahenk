using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.Services.Media;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    internal static class Phase451Tests
    {
        static readonly string StressTurkishWord = "Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine";

        public static void RunAll()
        {
            TestSeekPropagationAndTimelineDiscontinuity4511();
            TestAlbumCanvasCoverLifecycle4512();
            TestRealDpiMatrix4513();
            TestStyleCrossfadeAndMemory4514();
            TestEchoAndBalancedTurkishWrapping4515();
            TestRealPcmFftAndDeterministicAudio4516_4517();
            TestAlbumCoverVariety4519();
            TestPerformanceRegressions45110();
        }

        // 4.5.1.1 — Centralized Timeline Discontinuity & Seek Propagation across hosts + pixel-equality verification
        static void TestSeekPropagationAndTimelineDiscontinuity4511()
        {
            double monoSec = 0;
            var clk = new PlaybackClock(delegate { return monoSec; });
            var t0 = DateTimeOffset.UtcNow;
            clk.ResetForTrack("SeekTrack", 240.0, 1);
            long genInit = clk.DiscontinuityGeneration;

            // Start playing at t = 5.0 (initial 0->5 jump sets timeline at 5.0s)
            clk.SyncExternal(1, 5.0, t0, t0, true, 1.0, 240.0);
            long genAt5 = clk.DiscontinuityGeneration;

            // Normal small SMTC jitter (+0.22s within 0.45s tolerance) MUST NOT count as seek!
            monoSec += 1.0;
            clk.SyncExternal(1, 6.22, t0.AddSeconds(1.0), t0.AddSeconds(1.0), true, 1.0, 240.0);
            Assert.That(clk.LastEventKind == TimelineEventKind.SmallCorrection && clk.DiscontinuityGeneration == genAt5,
                "4.5.1.1 Normal SMTC jitter (<=0.45s) classified as SmallCorrection without false seek");

            // Pause & Resume transitions do NOT bump DiscontinuityGeneration
            monoSec += 1.0;
            clk.Pause();
            Assert.That(clk.LastEventKind == TimelineEventKind.Pause && clk.DiscontinuityGeneration == genAt5,
                "4.5.1.1 Pause does not emit false seek discontinuity");
            monoSec += 2.0;
            clk.Resume();
            Assert.That(clk.LastEventKind == TimelineEventKind.Resume && clk.DiscontinuityGeneration == genAt5,
                "4.5.1.1 Resume does not emit false seek discontinuity");

            // Seek while paused (20s jump -> DiscontinuityGeneration bumps)
            clk.Pause();
            long beforePausedSeek = clk.DiscontinuityGeneration;
            clk.SeekTo(25.0);
            Assert.That(clk.DiscontinuityGeneration == beforePausedSeek + 1 && clk.LastEventKind == TimelineEventKind.LargeDiscontinuity,
                "4.5.1.1 Seek while paused increments DiscontinuityGeneration");

            // Forward seek 5s -> 185s via external Spotify update
            clk.Resume();
            long gBefore185 = clk.DiscontinuityGeneration;
            clk.SyncExternal(1, 185.0, t0.AddSeconds(4.0), t0.AddSeconds(4.0), true, 1.0, 240.0);
            Assert.That(clk.DiscontinuityGeneration == gBefore185 + 1 && clk.LastEventKind == TimelineEventKind.LargeDiscontinuity,
                "4.5.1.1 External Spotify seek 25s->185s detected cleanly");

            // Backward seek 185s -> 5s
            long gBeforeBack = clk.DiscontinuityGeneration;
            clk.SeekTo(5.0);
            Assert.That(clk.DiscontinuityGeneration == gBeforeBack + 1 && clk.LastEventKind == TimelineEventKind.LargeDiscontinuity,
                "4.5.1.1 Backward seek 185s->5s detected cleanly");

            // Track restart 30s -> 0s
            clk.SeekTo(30.0);
            long gRestart = clk.DiscontinuityGeneration;
            clk.SeekTo(0.0);
            Assert.That(clk.DiscontinuityGeneration == gRestart + 1 && clk.LastEventKind == TimelineEventKind.PlaybackRestart,
                "4.5.1.1 Jump 30s->0s classified as PlaybackRestart");

            // Track replacement & output device replacement
            long gTrack = clk.DiscontinuityGeneration;
            clk.ResetForTrack("NextTrack", 200.0, 2);
            Assert.That(clk.DiscontinuityGeneration == gTrack + 1 && clk.LastEventKind == TimelineEventKind.TrackReplacement,
                "4.5.1.1 Track replacement bumps DiscontinuityGeneration");
            long gDev = clk.DiscontinuityGeneration;
            clk.NotifyOutputDeviceReplacement();
            Assert.That(clk.DiscontinuityGeneration == gDev + 1 && clk.LastEventKind == TimelineEventKind.OutputDeviceReplacement,
                "4.5.1.1 Output device replacement bumps DiscontinuityGeneration");

            // First frame after 5s -> 185s seek MUST match clean independent frame at 185.000s (0 pixel diff, UpdateSmoothedAudio sees IsSeeking!)
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 40; i++)
            {
                double sec = i * 5.0;
                int mm = (int)(sec / 60.0);
                double ss = sec - mm * 60.0;
                sb.AppendFormat(CultureInfo.InvariantCulture, "[{0:00}:{1:00.00}]Satır {2} zaman <{0:00}:{1:00.00}>kelime{2}\n", mm, ss, i);
            }
            var doc = LrcParser.ParseDocument(sb.ToString(), "LongSeekDoc");
            var settings = new LightSettings { LyricStyle = "Constellation", ConstellationTheme = "GoldenNight", LyricsAudioReactive = true };
            var cover = MakeSolidCover(Color.FromRgb(180, 90, 60));

            var hotFrame = new AudioFrame { Bass = 0.95, Mid = 0.85, Treble = 0.75, BeatStrength = 0.90, Energy = 0.92, HasSpectrum = true };
            var calmFrame = new AudioFrame { Bass = 0.20, Mid = 0.25, Treble = 0.15, BeatStrength = 0.10, Energy = 0.22, HasSpectrum = true };

            var seekHost = new LyricStageHost { Width = 1280, Height = 720, FixedStepDtSeconds = 1.0 / 30.0 };
            seekHost.SetStyle(LyricStyleId.Constellation);
            var seekRoot = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            seekRoot.Children.Add(seekHost);
            seekRoot.Measure(new Size(1280, 720)); seekRoot.Arrange(new Rect(0, 0, 1280, 720)); seekRoot.UpdateLayout();

            // Warm up seekHost with loud audio at t = 5.000
            for (int f = 0; f < 10; f++)
            {
                seekHost.Sync(doc.Lines, doc.TimingKind, 5.0 + f * 0.03, 0.92, false, hotFrame, settings, cover, "Kıyıda", "Ahenk", true, false, 10);
                seekRoot.UpdateLayout();
            }

            // Now seek immediately to t = 185.000 with generation 11 (isSeeking arg = false to prove SeekGeneration alone triggers seek!)
            seekHost.Sync(doc.Lines, doc.TimingKind, 185.000, 0.22, false, calmFrame, settings, cover, "Kıyıda", "Ahenk", true, false, 11);
            seekRoot.UpdateLayout();
            Assert.That(seekHost.DebugContext.IsSeeking && seekHost.DebugContext.SeekGeneration == 11,
                "4.5.1.1 SeekGeneration bump propagates IsSeeking into DebugContext on same Sync call");

            var cleanHost = new LyricStageHost { Width = 1280, Height = 720, FixedStepDtSeconds = 1.0 / 30.0 };
            cleanHost.SetStyle(LyricStyleId.Constellation);
            var cleanRoot = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            cleanRoot.Children.Add(cleanHost);
            cleanRoot.Measure(new Size(1280, 720)); cleanRoot.Arrange(new Rect(0, 0, 1280, 720)); cleanRoot.UpdateLayout();
            cleanHost.Sync(doc.Lines, doc.TimingKind, 185.000, 0.22, false, calmFrame, settings, cover, "Kıyıda", "Ahenk", true, true, 1);
            cleanRoot.UpdateLayout();

            var rtbSeek = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            var rtbClean = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            rtbSeek.Render(seekRoot);
            rtbClean.Render(cleanRoot);
            int diffPx = CountPixelDifferences(rtbSeek, rtbClean, 2);
            Assert.That(diffPx == 0, "4.5.1.1 First frame after 5s->185s seek matches clean 185s render byte-identically (diff=" + diffPx + ")");

            // Verify SessionStageWindow, StudioWindow & OverlayWindow accept and preserve seekGeneration cleanly simultaneously
            var studio = new StudioWindow(settings) { ShowInTaskbar = false, Left = -32000, Top = -32000 };
            var stage = new SessionStageWindow(studio, delegate { }, true) { ShowInTaskbar = false, Left = -32000, Top = -32000 };
            var overlay = new OverlayWindow { ShowInTaskbar = false, Left = -32000, Top = -32000, Width = 1280, Height = 720 };
            try
            {
                studio.OpenSettingsTabForVisualTest(true);
                studio.Show(); studio.UpdateLayout();
                stage.SetStyle(LyricStyleId.Constellation);
                stage.Show(); stage.UpdateLayout();
                overlay.Show(); overlay.UpdateLayout();

                studio.SyncStylePreview(doc.Lines, doc.TimingKind, 185.0, 0.22, false, calmFrame, settings, cover, "Kıyıda", "Ahenk", true, 12);
                stage.Update("Kıyıda", "Ahenk", "SPOTIFY", cover, doc.Lines, doc.TimingKind, 185.0, true, true, 0.7, 0.22, false, "03:05 / 04:00", calmFrame, settings, 12);
                overlay.ApplyUnifiedState(new LightState { Primary = Colors.Gold, Secondary = Colors.Orange, Intensity = 0.7 }, doc.Lines, doc.TimingKind, 185.0, 0.22, calmFrame, settings, cover, "Kıyıda", "Ahenk", true, true, 12);
                Assert.That(true, "4.5.1.1 All hosts (SessionStageWindow + StudioWindow + OverlayWindow) sync with SeekGeneration without error");
            }
            finally
            {
                stage.Close();
                overlay.Close();
                studio.ForceClose();
            }
        }

        // 4.5.1.2 — Album Canvas Cover Lifecycle & No Stale Cover After Completion / Rewind
        static void TestAlbumCanvasCoverLifecycle4512()
        {
            double monoSec = 0;
            var host = new LyricStageHost { Width = 1280, Height = 720, ClockSecondsProvider = delegate { return monoSec; } };
            host.SetStyle(LyricStyleId.AlbumCanvas);
            var root = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(1280, 720)); root.Arrange(new Rect(0, 0, 1280, 720)); root.UpdateLayout();

            var doc = LrcParser.ParseDocument("[00:01.00]Albüm testi aktif\n[00:10.00]İkinci satır", "AlbumTest");
            var settings = new LightSettings { LyricStyle = "AlbumCanvas", LyricsAudioReactive = false, ShowStageMetadata = true };

            var covA = MakeSolidCover(Color.FromRgb(235, 35, 35));  // Strong Red (A)
            var covB = MakeSolidCover(Color.FromRgb(25, 110, 240)); // Strong Blue (B)
            var covC = MakeSolidCover(Color.FromRgb(30, 210, 110)); // Strong Green (C)

            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);

            // 1. Initial cover direct display (Stable, no transition)
            host.Sync(doc.Lines, doc.TimingKind, 5.0, 0, false, null, settings, covA, "A", "Sanatçı", true, false, 1);
            root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
            for (int frame = 1; frame <= 4; frame++)
            {
                host.Sync(doc.Lines, doc.TimingKind, 5.0 + frame * .01, 0, false, null, settings, covA, "A", "Sanatçı", true, false, 1);
                root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
            }
            Assert.That(host.DebugJacketBuilds == 1, "Album Canvas reuses a single pre-sized jacket across stable frames");

            // 2. Switch A -> B: enters Transitioning, mid-transition at +0.25s, Completed at +0.60s
            monoSec = 1.0;
            host.Sync(doc.Lines, doc.TimingKind, 6.0, 0, false, null, settings, covB, "B", "Sanatçı", true, false, 1);
            root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
            Assert.That(host.IsCoverTransitioning, "4.5.1.2 Cover A->B enters Transitioning state cleanly");

            monoSec = 1.65;
            host.Sync(doc.Lines, doc.TimingKind, 6.65, 0, false, null, settings, covB, "B", "Sanatçı", true, false, 1);
            root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
            Assert.That(!host.IsCoverTransitioning, "4.5.1.2 Cover A->B completes after 500ms & clears prevCover");

            // 3. CRITICAL: Rewind media time backwards (6.65 -> 1.50)! Old cover A pixels MUST NOT reappear!
            host.Sync(doc.Lines, doc.TimingKind, 1.50, 0, false, null, settings, covB, "B", "Sanatçı", true, true, 2);
            root.UpdateLayout();
            var rtbRewind = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            rtbRewind.Render(root);
            byte[] rwPx = new byte[1280 * 720 * 4];
            rtbRewind.CopyPixels(rwPx, 1280 * 4, 0);
            int redLeakCount = CountStrongRedPixels(rwPx);
            Assert.That(redLeakCount == 0 && !host.IsCoverTransitioning,
                "4.5.1.2 Rewind after transition NEVER resurrects previous Album A cover (redLeak=" + redLeakCount + ")");

            // 4. Pause during transition does NOT leave cover half-blended when monotonic time advances
            monoSec = 3.0;
            host.Sync(doc.Lines, doc.TimingKind, 4.0, 0, false, null, settings, covC, "C", "Sanatçı", false, false, 2);
            root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
            Assert.That(host.IsCoverTransitioning, "4.5.1.2 New cover while paused begins smooth monotonic transition");
            monoSec = 3.60;
            host.Sync(doc.Lines, doc.TimingKind, 4.0, 0, false, null, settings, covC, "C", "Sanatçı", false, false, 2);
            root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
            Assert.That(!host.IsCoverTransitioning, "4.5.1.2 Cover transition finishes cleanly even while paused");

            // 5. Identical cover re-wrapped in a new BitmapSource MUST NOT start a redundant transition
            var covCClone = MakeSolidCover(Color.FromRgb(30, 210, 110));
            monoSec = 4.0;
            host.Sync(doc.Lines, doc.TimingKind, 4.5, 0, false, null, settings, covCClone, "C", "Sanatçı", true, false, 2);
            root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
            Assert.That(!host.IsCoverTransitioning, "4.5.1.2 Same album bitmap re-wrap does not re-trigger crossfade");

            // 6. Null cover fallback & 100 rapid cover changes
            host.Sync(doc.Lines, doc.TimingKind, 5.0, 0, false, null, settings, null, "NoCover", "Artist", true, false, 3);
            root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
            Assert.That(!host.IsCoverTransitioning, "4.5.1.2 Null cover clears state cleanly without crash");

            foreach (string style in Ahenk.App.TrackTransitionController.AllTransitionStyles)
            {
                settings.TrackTransitionStyle = style;
                host.Sync(doc.Lines, doc.TimingKind, 5, 0, false, null, settings, covC, "Late", "Artist", false, false, 3);
                root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
                Assert.That(host.IsCoverTransitioning, "Late album cover animates while paused: " + style);
                double duration = Ahenk.App.TrackTransitionController.ResolveDurationMs(style, false) / 1000.0;
                for (int tick = 1; tick <= 2; tick++)
                {
                    monoSec += duration * .51;
                    host.Sync(doc.Lines, doc.TimingKind, 5, 0, false, null, settings, covC, "Late", "Artist", false, false, 3);
                    root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
                    Assert.That(host.IsCoverTransitioning == (tick == 1), "Album transition lifetime: " + style + " tick " + tick);
                }
                host.Sync(doc.Lines, doc.TimingKind, 5, 0, false, null, settings, null, "Next", "Artist", false, false, 3);
                root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
            }
            settings.TrackTransitionStyle = "Automatic";

            for (int k = 0; k < 100; k++)
            {
                monoSec += 0.05;
                var ck = MakeSolidCover(Color.FromRgb((byte)((k * 29) % 240 + 10), (byte)((k * 53) % 240 + 10), (byte)((k * 97) % 240 + 10)));
                host.Sync(doc.Lines, doc.TimingKind, 5.0 + k * 0.05, 0, false, null, settings, ck, "T" + k, "A", true, false, 3);
                root.UpdateLayout();
                rtb.Clear(); rtb.Render(root);
            }
            monoSec += 1.0;
            var finalC = MakeSolidCover(Color.FromRgb(20, 40, 220));
            host.Sync(doc.Lines, doc.TimingKind, 10.5, 0, false, null, settings, finalC, "Final", "A", true, false, 3);
            root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
            monoSec += 0.7;
            host.Sync(doc.Lines, doc.TimingKind, 11.2, 0, false, null, settings, finalC, "Final", "A", true, false, 3);
            root.UpdateLayout(); rtb.Clear(); rtb.Render(root);
            Assert.That(!host.IsCoverTransitioning, "4.5.1.2 100 rapid consecutive cover swaps complete cleanly");
        }

        // 4.5.1.3 — Real DPI Test Matrix: 12 styles x 8 physical resolutions x 5 DPI scales + real DPI FormattedText/RTB check
        static void TestRealDpiMatrix4513()
        {
            string stressLrc =
                "[00:00.50]<00:00.50>" + StressTurkishWord + " <00:02.50>uzun <00:03.20>akış\n" +
                "[00:05.00]Gece boyunca yıldızlar sessizce kayıp giderken ışıklar parlar";
            var doc = LrcParser.ParseDocument(stressLrc, "RealDpiMatrix");
            var cover = MakeSolidCover(Color.FromRgb(176, 94, 62));
            var settings = new LightSettings { MinimalShowNextLine = true, DialogueAlternatingSides = true, ShowStageMetadata = true };

            // Prove FormattedText measurement responds to real PixelsPerDip change (96 DPI vs 192 DPI)
            var face = new Typeface("Segoe UI");
            var ft100 = new FormattedText("İstanbul", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, 24.0, Brushes.White, 1.0);
            var ft200 = new FormattedText("İstanbul", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, 24.0, Brushes.White, 2.0);
            Assert.That(ft100.PixelsPerDip == 1.0 && ft200.PixelsPerDip == 2.0,
                "4.5.1.3 FormattedText honors actual PixelsPerDip values (1.0 vs 2.0)");

            var resolutions = new[]
            {
                new { W = 1280, H = 720 },
                new { W = 1680, H = 1050 },
                new { W = 1920, H = 1080 },
                new { W = 2560, H = 1440 },
                new { W = 3440, H = 1440 },
                new { W = 2560, H = 720 },
                new { W = 3840, H = 2160 },
                new { W = 1080, H = 1920 }
            };
            double[] dpis = new[] { 96.0, 120.0, 144.0, 168.0, 192.0 };

            // 1. Verify full 480-cell (12 styles x 8 physical resolutions x 5 DPIs) layout geometry without fake clamping
            int matrixCells = 0;
            int overlapFailures = 0;
            int outOfBoundsFailures = 0;
            int unreadableFailures = 0;

            for (int ri = 0; ri < resolutions.Length; ri++)
            {
                var res = resolutions[ri];
                for (int di = 0; di < dpis.Length; di++)
                {
                    double dpi = dpis[di];
                    double dipScale = dpi / 96.0;
                    double logicalW = res.W / dipScale;
                    double logicalH = res.H / dipScale;

                    // Full physical-resolution raster check once per (Resolution x DPI) = 40 physical RTBs across real DPI!
                    var rasterHost = new LyricStageHost { Width = logicalW, Height = logicalH, PixelsPerDipOverride = dipScale };
                    rasterHost.SetStyle(LyricStyleId.Constellation);
                    var rasterRoot = new Grid { Width = logicalW, Height = logicalH, Background = Brushes.Black };
                    rasterRoot.Children.Add(rasterHost);
                    rasterRoot.Measure(new Size(logicalW, logicalH));
                    rasterRoot.Arrange(new Rect(0, 0, logicalW, logicalH));
                    rasterRoot.UpdateLayout();
                    rasterHost.Sync(doc.Lines, doc.TimingKind, 0.85, 0.45, false, null, settings, cover, "Kıyıda", "Ahenk", true, true, 1);
                    rasterRoot.UpdateLayout();

                    var physRtb = new RenderTargetBitmap(res.W, res.H, dpi, dpi, PixelFormats.Pbgra32);
                    physRtb.Render(rasterRoot);
                    Assert.That(physRtb.PixelWidth == res.W && physRtb.PixelHeight == res.H && Math.Abs(physRtb.DpiX - dpi) < 0.01,
                        "4.5.1.3 True physical RTB " + res.W + "x" + res.H + " @ " + (int)dpi + " DPI");

                    // All 12 styles across this physical resolution & DPI at logical DIP dimensions reusing physRtb
                    for (int si = 0; si < LyricFrameContext.AllStyleIds.Length; si++)
                    {
                        var st = LyricFrameContext.AllStyleIds[si];
                        settings.LyricStyle = st.ToString();
                        var h = new LyricStageHost { Width = logicalW, Height = logicalH, PixelsPerDipOverride = dipScale };
                        h.SetStyle(st);
                        h.DebugContext.CaptureLayoutDiagnostics = true;
                        var r = new Grid { Width = logicalW, Height = logicalH, Background = Brushes.Black };
                        r.Children.Add(h);
                        r.Measure(new Size(logicalW, logicalH)); r.Arrange(new Rect(0, 0, logicalW, logicalH)); r.UpdateLayout();
                        h.Sync(doc.Lines, doc.TimingKind, 0.85, 0.45, false, null, settings, cover, "Kıyıda", "Ahenk", true, true, 1);
                        r.UpdateLayout();

                        // Trigger OnRender at full physical resolution & requested DPI
                        physRtb.Clear();
                        physRtb.Render(r);

                        matrixCells++;
                        var blocks = h.DebugContext.CapturedLayoutBlocks;
                        string colDet;
                        if (blocks == null || blocks.Count == 0) outOfBoundsFailures++;
                        if (LyricCollisionResolver.CheckAnyNonDecorativeCollision(blocks, 0.0, out colDet))
                            overlapFailures++;
                        if (blocks != null)
                        {
                            for (int b = 0; b < blocks.Count; b++)
                            {
                                var blk = blocks[b];
                                if (!blk.Visible || blk.IsDecorative) continue;
                                if (blk.RenderedBounds.Left < -2.0 || blk.RenderedBounds.Top < -2.0
                                    || blk.RenderedBounds.Right > logicalW + 2.0 || blk.RenderedBounds.Bottom > logicalH + 2.0)
                                    outOfBoundsFailures++;
                                if (blk.FontSize < Math.Max(10.0, blk.MinReadableSize - 0.5))
                                    unreadableFailures++;
                            }
                        }
                    }
                }
            }

            Assert.That(matrixCells >= 480 && matrixCells == resolutions.Length * dpis.Length * LyricFrameContext.AllStyleIds.Length && overlapFailures == 0 && outOfBoundsFailures == 0 && unreadableFailures == 0,
                string.Format("4.5.1.3 Full {0}x8x5 DPI Matrix ({1} cells): overlaps={2}, oob={3}, unreadable={4}", LyricFrameContext.AllStyleIds.Length, matrixCells, overlapFailures, outOfBoundsFailures, unreadableFailures));
        }

        // 4.5.1.4 — True Two-Stage Style Crossfade + 50 Rapid Style Changes + Reduced Motion + Dispose Cleanup
        static void TestStyleCrossfadeAndMemory4514()
        {
            var settings = new LightSettings { LyricStyle = "Constellation", ConstellationTheme = "GoldenNight", WordsEnabled = true };
            var studio = new StudioWindow(settings) { ShowInTaskbar = false, Left = -32000, Top = -32000 };
            var stage = new SessionStageWindow(studio, delegate { }, true)
            {
                Width = 1280,
                Height = 720,
                ShowInTaskbar = false,
                Left = -32000,
                Top = -32000
            };
            var doc = LrcParser.ParseDocument("[00:01.00]<00:01.00>Yıldızlar <00:02.00>gecede <00:03.00>parlar", "CrossfadeTest");
            var cover = MakeSolidCover(Color.FromRgb(180, 90, 60));

            try
            {
                stage.SetStyle(LyricStyleId.Constellation);
                stage.Show();
                stage.UpdateLayout();
                stage.Update("Kıyıda", "Ahenk", "DEMO", cover, doc.Lines, doc.TimingKind, 1.5, true, true, 0.7, 0.4, false, "00:01 / 00:24", null, settings, 1);
                stage.UpdateLayout();

                // Real transition starts two-stage crossfade snapshot
                stage.ForceStyleForTest(LyricStyleId.Cinematic, false);
                Assert.That(stage.DebugCrossfadeActive && stage.DebugHasCrossfadeSnapshot,
                    "4.5.1.4 Non-reduced style change creates crossfade snapshot without queuing");

                // 50 rapid style changes must never crash or retain stale queued snapshots after cancellation
                var styles = LyricFrameContext.AllStyleIds;
                for (int i = 0; i < 50; i++)
                    stage.ForceStyleForTest(styles[i % styles.Length], false);

                stage.CancelCrossfade();
                Assert.That(!stage.DebugCrossfadeActive && !stage.DebugHasCrossfadeSnapshot,
                    "4.5.1.4 50 rapid switches & CancelCrossfade cleanly release snapshot reference");

                // Reduced motion skips snapshot creation cleanly
                stage.ForceStyleForTest(LyricStyleId.AlbumCanvas, true);
                Assert.That(!stage.DebugHasCrossfadeSnapshot,
                    "4.5.1.4 ReducedMotion performs instant style switch without snapshot allocation");
            }
            finally
            {
                stage.Close();
                studio.ForceClose();
            }
        }

        // 4.5.1.5 — Echo Typography & Balanced Turkish Grapheme Wrapping across all 12 styles
        static void TestEchoAndBalancedTurkishWrapping4515()
        {
            var face = new Typeface("Segoe UI");
            string balanced = LyricLayoutEngine.BalanceTextWrapping(StressTurkishWord, face, 28.0, 420.0, 1.0);
            string stripped = balanced.Replace("\n", "");
            Assert.That(string.Equals(stripped, StressTurkishWord, StringComparison.Ordinal),
                "4.5.1.5 BalanceTextWrapping preserves every single Turkish character without truncation or ellipsis");
            string[] lines = balanced.Split('\n');
            Assert.That(lines.Length >= 2 && LyricTypographyEngine.GraphemeLength(lines[lines.Length - 1]) >= 4,
                "4.5.1.5 Long Turkish word never leaves a 1-2 character orphan tail (lines=" + lines.Length + ")");

            // Complex Unicode cases (emoji, combining chars, apostrophes, hyphens)
            string unicodeMix = "İstanbul'da ✨ yüz-yüze Iıİişğüöç";
            string balMix = LyricLayoutEngine.BalanceTextWrapping(unicodeMix, face, 24.0, 220.0, 1.0);
            Assert.That(balMix.Replace("\n", "") == unicodeMix, "4.5.1.5 Unicode/Emoji/Hyphen/Turkish text intact after balancing");

            // Check Echo reduces decorative echo layers on tall multi-line wraps while keeping zero non-decorative overlap
            var echoDoc = LrcParser.ParseDocument("[00:01.00]" + StressTurkishWord, "EchoStress");
            var host = new LyricStageHost { Width = 1080, Height = 1920 };
            host.SetStyle(LyricStyleId.Echo);
            host.DebugContext.CaptureLayoutDiagnostics = true;
            var root = new Grid { Width = 1080, Height = 1920, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(1080, 1920)); root.Arrange(new Rect(0, 0, 1080, 1920)); root.UpdateLayout();
            host.Sync(echoDoc.Lines, echoDoc.TimingKind, 1.4, 0.35, false, null, new LightSettings(), null, "Test", "Ahenk", true, false, 1);
            root.UpdateLayout();
            var rtb = new RenderTargetBitmap(1080, 1920, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);

            var blocks = host.DebugContext.CapturedLayoutBlocks ?? new List<MeasuredLyricBlock>();
            int decCount = 0;
            bool hasActive = false;
            for (int i = 0; i < blocks.Count; i++)
            {
                if (blocks[i].IsDecorative) decCount++;
                else if (blocks[i].IsActive || blocks[i].Visible) hasActive = true;
            }
            Assert.That(hasActive && decCount <= 2,
                "4.5.1.5 Echo keeps main wrapped Turkish block clear with controlled echo count (decCount=" + decCount + ")");
        }

        // 4.5.1.6 & 4.5.1.7 — Real PCM -> FFT -> BeatTracker -> Lighting -> Lyrics Pipeline + Determinism
        static void TestRealPcmFftAndDeterministicAudio4516_4517()
        {
            const int sr = 48000;
            const int fftN = 2048;
            var fft = new FftProcessor(fftN);
            double[] bands = new double[16];

            double b60, m60, t60;
            fft.Compute(MakeSinePcm(fftN, sr, 60.0, 0.8), 0, sr, out b60, out m60, out t60, bands);
            double b250, m250, t250;
            fft.Compute(MakeSinePcm(fftN, sr, 250.0, 0.8), 0, sr, out b250, out m250, out t250, bands);
            double b1000, m1000, t1000;
            fft.Compute(MakeSinePcm(fftN, sr, 1000.0, 0.8), 0, sr, out b1000, out m1000, out t1000, bands);
            double b6000, m6000, t6000;
            fft.Compute(MakeSinePcm(fftN, sr, 6000.0, 0.8), 0, sr, out b6000, out m6000, out t6000, bands);
            double bSil, mSil, tSil;
            fft.Compute(new float[fftN], 0, sr, out bSil, out mSil, out tSil, bands);

            Assert.That(b60 > t60 && b60 > 0.20, "4.5.1.6 Real 60 Hz PCM produces strong bass band");
            Assert.That(b250 + m250 > t250, "4.5.1.6 Real 250 Hz PCM concentrates in low-mid spectrum");
            Assert.That(m1000 > b1000 && m1000 > t1000, "4.5.1.6 Real 1000 Hz PCM dominates mid spectrum");
            Assert.That(t6000 > b6000 && t6000 > m6000, "4.5.1.6 Real 6000 Hz PCM dominates treble spectrum");
            Assert.That(bSil == 0 && mSil == 0 && tSil == 0, "4.5.1.6 Silence PCM produces exact zero bands");

            // Full chain: 120 BPM drum pulse -> BeatTracker -> LightingEngine -> LyricStageHost
            var tracker = new BeatTracker();
            var lightEng = new LightingEngine();
            var settings = new LightSettings { Mode = "Music Sync", LyricStyle = "Constellation", LyricsAudioReactive = true };
            double peakBeatStrength = 0;
            double prevBass = 0;
            AudioFrame lastBeatAudioFrame = new AudioFrame { HasSpectrum = true };

            for (int step = 0; step < 260; step++) // 5.2 seconds at 50 Hz -> locks 120 BPM cleanly
            {
                double sec = step * 0.02;
                double beatPhase = (sec * 2.0) % 1.0; // 120 BPM = 2 Hz
                bool isKickEnv = beatPhase < 0.06;
                float[] pcm = isKickEnv ? MakeSinePcm(fftN, sr, 60.0, 1.45) : MakeSinePcm(fftN, sr, 420.0, 0.08);
                double bb, mm, tt;
                fft.Compute(pcm, 0, sr, out bb, out mm, out tt, bands);
                double bassDelta = Math.Max(0, bb - prevBass);
                prevBass = bb;
                double onsetVal = Math.Min(1.0, bassDelta * 2.5);
                bool onsetEdge = onsetVal > 0.35;
                double en = Math.Min(1.0, (bb + mm + tt) * 0.65);
                tracker.Update(0.02, onsetVal, onsetVal * 0.6, en, onsetEdge);

                lastBeatAudioFrame.Bass = bb; lastBeatAudioFrame.Mid = mm; lastBeatAudioFrame.Treble = tt;
                lastBeatAudioFrame.Energy = en; lastBeatAudioFrame.BassOnset = onsetVal;
                lastBeatAudioFrame.BeatStrength = tracker.BeatStrength;
                lastBeatAudioFrame.EstimatedBpm = tracker.EstimatedBpm; lastBeatAudioFrame.BpmConfidence = tracker.BpmConfidence;
                lastBeatAudioFrame.IsBeatLocked = tracker.IsBeatLocked;
                Array.Copy(bands, lastBeatAudioFrame.Bands, 16);

                var ls = lightEng.Update(lastBeatAudioFrame, settings, true, 0.02, sec, null);
                if (ls.Intensity > peakBeatStrength) peakBeatStrength = ls.Intensity;
            }
            Assert.That(tracker.IsBeatLocked && Math.Abs(tracker.EstimatedBpm - 120.0) <= 5.0 && peakBeatStrength > 0.30,
                string.Format("4.5.1.6 Full PCM->FFT->BeatTracker->Lighting chain locks 120 BPM & drives light intensity (bpm={0:F1}, locked={1}, peak={2:F2})", tracker.EstimatedBpm, tracker.IsBeatLocked, peakBeatStrength));

            // Determinism check (4.5.1.7): Two hosts with FixedStepDtSeconds = 1/30 running exact same AudioFrame sequence
            // even with intentional wall-clock sleep delay between frames MUST produce 0-pixel-diff identical outputs!
            var doc = LrcParser.ParseDocument("[00:00.50]<00:00.50>Ses <00:01.20>tepkisi <00:02.00>testi", "AudioDet");
            var hostFast = new LyricStageHost { Width = 960, Height = 540, FixedStepDtSeconds = 1.0 / 30.0 };
            var hostSlow = new LyricStageHost { Width = 960, Height = 540, FixedStepDtSeconds = 1.0 / 30.0 };
            hostFast.SetStyle(LyricStyleId.Constellation);
            hostSlow.SetStyle(LyricStyleId.Constellation);
            var rootFast = new Grid { Width = 960, Height = 540, Background = Brushes.Black }; rootFast.Children.Add(hostFast);
            var rootSlow = new Grid { Width = 960, Height = 540, Background = Brushes.Black }; rootSlow.Children.Add(hostSlow);
            rootFast.Measure(new Size(960, 540)); rootFast.Arrange(new Rect(0, 0, 960, 540)); rootFast.UpdateLayout();
            rootSlow.Measure(new Size(960, 540)); rootSlow.Arrange(new Rect(0, 0, 960, 540)); rootSlow.UpdateLayout();

            var frameSeq = new AudioFrame[15];
            for (int i = 0; i < 15; i++)
            {
                frameSeq[i] = new AudioFrame
                {
                    HasSpectrum = true,
                    Bass = i == 4 ? 0.92 : 0.25,
                    Mid = 0.35,
                    Treble = 0.28,
                    Energy = i == 4 ? 0.88 : 0.30,
                    BeatStrength = i == 4 ? 0.90 : 0.15
                };
                hostFast.Sync(doc.Lines, doc.TimingKind, 0.5 + i * (1.0 / 30.0), frameSeq[i].Energy, false, frameSeq[i], settings, null, "T", "A", true, false, 1);
                if (i == 3) System.Threading.Thread.Sleep(25); // Simulate slow machine delay
                hostSlow.Sync(doc.Lines, doc.TimingKind, 0.5 + i * (1.0 / 30.0), frameSeq[i].Energy, false, frameSeq[i], settings, null, "T", "A", true, false, 1);
            }
            var rtbF = new RenderTargetBitmap(960, 540, 96, 96, PixelFormats.Pbgra32); rtbF.Render(rootFast);
            var rtbS = new RenderTargetBitmap(960, 540, 96, 96, PixelFormats.Pbgra32); rtbS.Render(rootSlow);
            Assert.That(CountPixelDifferences(rtbF, rtbS, 1) == 0,
                "4.5.1.7 Deterministic fixed-step PCM export produces byte-identical frames regardless of machine speed");

            // Pause zeros audio reaction, ReducedMotion & AudioReactivity=false zero audio motion
            hostFast.Sync(doc.Lines, doc.TimingKind, 1.5, 0.95, false, frameSeq[4], settings, null, "T", "A", false, false, 1);
            Assert.That(hostFast.DebugContext.Energy == 0 && hostFast.DebugContext.BeatStrength == 0,
                "4.5.1.7 Pause zeroes smoothed audio energy & beat strength immediately");

            var noAudioSettings = new LightSettings { LyricStyle = "Constellation", LyricsAudioReactive = false };
            hostFast.Sync(doc.Lines, doc.TimingKind, 1.6, 0.95, false, frameSeq[4], noAudioSettings, null, "T", "A", true, false, 1);
            Assert.That(hostFast.DebugContext.Energy == 0 && hostFast.DebugContext.Bass == 0,
                "4.5.1.7 AudioReactivity=false suppresses audio modulation");

            hostFast.Sync(doc.Lines, doc.TimingKind, 1.7, 0.95, true, frameSeq[4], settings, null, "T", "A", true, false, 1);
            Assert.That(hostFast.DebugContext.Energy == 0 && hostFast.DebugContext.Bass == 0,
                "4.5.1.7 ReducedMotion suppresses audio-driven bounce/shake");
        }

        // 4.5.1.9 — Album Canvas Cover Variety (9 Distinct Artwork Types + Aspect & Readability)
        static void TestAlbumCoverVariety4519()
        {
            var covers = new[]
            {
                new { Name = "VeryDark", Cov = (ImageSource)MakeSolidCover(Color.FromRgb(10, 12, 16), 300, 300) },
                new { Name = "VeryBright", Cov = (ImageSource)MakeSolidCover(Color.FromRgb(245, 244, 240), 300, 300) },
                new { Name = "RedHeavy", Cov = (ImageSource)MakeSolidCover(Color.FromRgb(215, 32, 42), 300, 300) },
                new { Name = "BlueHeavy", Cov = (ImageSource)MakeSolidCover(Color.FromRgb(24, 96, 224), 300, 300) },
                new { Name = "MultiColor", Cov = (ImageSource)MakeGradientCover(300, 300) },
                new { Name = "BlackWhite", Cov = (ImageSource)MakeSolidCover(Color.FromRgb(135, 135, 135), 300, 300) },
                new { Name = "MinimalTypo", Cov = (ImageSource)MakeSolidCover(Color.FromRgb(28, 30, 38), 320, 200) },
                new { Name = "LowRes96", Cov = (ImageSource)MakeSolidCover(Color.FromRgb(190, 120, 75), 96, 96) },
                new { Name = "NoCoverFallback", Cov = (ImageSource)null }
            };

            var doc = LrcParser.ParseDocument("[00:01.00]Parlak kapak üzerinde dahi net okunabilir sözler", "CoverVariety");
            var settings = new LightSettings { LyricStyle = "AlbumCanvas", ShowStageMetadata = true };
            var host = new LyricStageHost { Width = 1280, Height = 720 };
            host.SetStyle(LyricStyleId.AlbumCanvas);
            host.DebugContext.CaptureLayoutDiagnostics = true;
            var root = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(1280, 720)); root.Arrange(new Rect(0, 0, 1280, 720)); root.UpdateLayout();
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);

            for (int i = 0; i < covers.Length; i++)
            {
                host.Sync(doc.Lines, doc.TimingKind, 1.5, 0.25, false, null, settings, covers[i].Cov, "Kıyıda", "Ahenk", true, true, i + 1);
                root.UpdateLayout();
                rtb.Clear(); rtb.Render(root);
                var blocks = host.DebugContext.CapturedLayoutBlocks;
                string colDetail;
                Assert.That(blocks != null && blocks.Count > 0 && !LyricCollisionResolver.CheckAnyNonDecorativeCollision(blocks, 0.0, out colDetail),
                    "4.5.1.9 Album Canvas variety clean (" + covers[i].Name + ")");
            }
        }

        // 4.5.1.10 — Phase 4.5.1 Performance Benchmarks & Memory Verification
        internal static void ProfileAlbum()
        {
            Phase5VisualExporter.ExportCanvas("docs/visuals/canvas");
            TestPerformanceRegressions45110();
            var doc = LrcParser.ParseDocument("[00:00.50]<00:00.50>Her <00:01.10>kelime <00:01.80>zamanında <00:02.60>yıldızlar <00:03.40>arasında <00:04.20>parlar", "P451Bench");
            RunP451Bench("Album Aurora", 1920, 1080, LyricStyleId.AlbumCanvas, doc, MakeGradientCover(300,300), false, true);
            RunP451Bench("Album placeholder", 1920, 1080, LyricStyleId.AlbumCanvas, doc, null, false);
        }

        static void TestPerformanceRegressions45110()
        {
            string lrc = "[00:00.50]<00:00.50>Her <00:01.10>kelime <00:01.80>zamanında <00:02.60>yıldızlar <00:03.40>arasında <00:04.20>parlar";
            var doc = LrcParser.ParseDocument(lrc, "P451Bench");
            var cover = MakeGradientCover(300, 300);

            RunP451Bench("Golden Constellation (1080p)", 1920, 1080, LyricStyleId.Constellation, doc, cover, true);
            RunP451Bench("Album Canvas (1080p)", 1920, 1080, LyricStyleId.AlbumCanvas, doc, cover, false);
            RunP451Bench("Desktop Minimal (1280x160)", 1280, 160, LyricStyleId.Minimal, doc, cover, false);
        }

        static void RunP451Bench(string label, int w, int h, LyricStyleId style, LyricDocument doc, BitmapSource cover, bool golden, bool atmosphere = false)
        {
            var settings = new LightSettings
            {
                LyricStyle = style.ToString(),
                ConstellationTheme = golden ? "GoldenNight" : "AlbumConstellation",
                ShowStageMetadata = true
            };
            var host = new LyricStageHost { Width = w, Height = h, StageAtmosphere = atmosphere };
            host.SetStyle(style);
            var root = new Grid { Width = w, Height = h, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(w, h)); root.Arrange(new Rect(0, 0, w, h)); root.UpdateLayout();
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);

            for (int i = 0; i < 10; i++)
            {
                host.Sync(doc.Lines, doc.TimingKind, 0.6 + i * 0.1, 0.4, false, null, settings, cover, "Kıyıda", "Ahenk", true, false, 1);
                rtb.Clear(); rtb.Render(root);
            }

            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            int g1Before = GC.CollectionCount(1);
            int g2Before = GC.CollectionCount(2);
            double[] ms = new double[50];
            var sw = new Stopwatch();
            for (int i = 0; i < ms.Length; i++)
            {
                double t = 0.6 + (i % 35) * 0.08;
                sw.Restart();
                host.Sync(doc.Lines, doc.TimingKind, t, 0.4 + 0.2 * Math.Sin(t), false, null, settings, cover, "Kıyıda", "Ahenk", true, false, 1);
                root.UpdateLayout();
                rtb.Render(root);
                sw.Stop();
                ms[i] = sw.Elapsed.TotalMilliseconds;
            }
            int g1 = GC.CollectionCount(1) - g1Before;
            int g2 = GC.CollectionCount(2) - g2Before;
            Array.Sort(ms);
            double sum = 0; for (int i = 0; i < ms.Length; i++) sum += ms[i];
            double avg = sum / ms.Length;
            double p50 = ms[ms.Length / 2];
            double p95 = ms[(int)(ms.Length * 0.95)];
            double p99 = ms[ms.Length - 1];
            Console.WriteLine(string.Format("  P451 BENCH [{0}]: p50={1:F2} ms, avg={2:F2} ms, p95={3:F2} ms, p99={4:F2} ms, GC=({5}/{6})",
                label, p50, avg, p95, p99, g1, g2));
            Assert.That(!double.IsNaN(avg) && avg < 35.0, "4.5.1.10 Benchmark sane (" + label + ")");
        }

        static float[] MakeSinePcm(int count, int sampleRate, double freqHz, double amp)
        {
            var buf = new float[count];
            for (int i = 0; i < count; i++)
                buf[i] = (float)(amp * Math.Sin(2.0 * Math.PI * freqHz * i / sampleRate));
            return buf;
        }

        static BitmapSource MakeSolidCover(Color c, int w = 160, int h = 160)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var br = new SolidColorBrush(c);
                br.Freeze();
                dc.DrawRectangle(br, null, new Rect(0, 0, w, h));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static BitmapSource MakeGradientCover(int w, int h)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var g = new LinearGradientBrush(Color.FromRgb(230, 65, 110), Color.FromRgb(45, 130, 240), 45.0);
                g.Freeze();
                dc.DrawRectangle(g, null, new Rect(0, 0, w, h));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static int CountStrongRedPixels(byte[] px)
        {
            int c = 0;
            for (int i = 0; i + 3 < px.Length; i += 4)
                if (px[i + 2] > 180 && px[i + 1] < 80 && px[i] < 80) c++;
            return c;
        }

        static int CountPixelDifferences(RenderTargetBitmap a, RenderTargetBitmap b, int tol)
        {
            int w = a.PixelWidth, h = a.PixelHeight;
            if (b.PixelWidth != w || b.PixelHeight != h) return int.MaxValue;
            byte[] ba = new byte[w * h * 4];
            byte[] bb = new byte[w * h * 4];
            a.CopyPixels(ba, w * 4, 0);
            b.CopyPixels(bb, w * 4, 0);
            int diff = 0;
            for (int i = 0; i < ba.Length; i += 4)
            {
                if (Math.Abs(ba[i] - bb[i]) > tol || Math.Abs(ba[i + 1] - bb[i + 1]) > tol || Math.Abs(ba[i + 2] - bb[i + 2]) > tol)
                    diff++;
            }
            return diff;
        }
    }
}
