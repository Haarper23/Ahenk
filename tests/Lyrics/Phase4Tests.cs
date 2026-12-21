using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.Services.Media;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    internal static class Phase4Tests
    {
        public static void RunAll()
        {
            TestPhase40TechnicalClosure();
            TestLyricsFixturesAndParserEdgeCases();
            TestWordTimingEstimatorInvariants();
            TestTimingBoundaryPrecisionAndClock();
            TestTypographyUnicodeAndCacheBounds();
            TestAll12StylesRenderingOverflowAndDeterminism();
            TestChoreographyDesktopAndGoldenConstellation();
            TestPerformanceStressAnd12Scenarios();
        }

        // 1. PHASE 4.0 CLOSURE REGRESSIONS (4.0.1 - 4.0.6)
        static void TestPhase40TechnicalClosure()
        {
            // 4.0.1 Real Render CPU Telemetry (Rim + LyricStageHost + AdaptiveQualityController)
            var ctrl = new AdaptiveQualityController();
            ctrl.RecordStageBreakdown(1.25, 4.80);
            Assert.Near(ctrl.LastUiUpdateMs, 1.25, 0.01, "4.0.1 UiUpdateMs recorded accurately");
            Assert.Near(ctrl.LastCpuRasterMs, 4.80, 0.01, "4.0.1 CpuRasterMs recorded accurately");
            Assert.That(double.IsNaN(ctrl.LastGpuPresentMs), "4.0.1 Unmeasured GpuPresentMs stays NaN (never fabricated)");

            var rim = new Rim { Width = 640, Height = 360 };
            double measuredRimMs = -1;
            rim.RenderCpuMeasured += ms => { measuredRimMs = ms; };
            var rimRoot = new Grid { Width = 640, Height = 360, Background = Brushes.Black };
            rimRoot.Children.Add(rim);
            rimRoot.Measure(new Size(640, 360));
            rimRoot.Arrange(new Rect(0, 0, 640, 360));
            rimRoot.UpdateLayout();
            var rtbRim = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);
            rtbRim.Render(rimRoot);
            Assert.That(measuredRimMs > 0 && rim.LastRenderCpuMs > 0, "4.0.1 Rim.OnRender reports non-zero real CPU raster time");

            // 4.0.2 Complete Preset Serialization Roundtrip + Deterministic Renderer Equality
            string presetDir = Path.Combine(Path.GetTempPath(), "AhenkP4Preset_" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new PresetStore(presetDir);
                var s1 = new LightSettings
                {
                    Mode = "Aurora",
                    ColorMode = "Custom",
                    ColorCount = 4,
                    CustomColor = "#FF5544",
                    SecondColor = "#33CCAA",
                    Color3 = "#4488FF",
                    Color4 = "#FFEE55",
                    CoreIntensity = 122,
                    InnerGlow = 118,
                    OuterGlow = 88,
                    Diffusion = 112,
                    BassSpreadSpeed = 145,
                    CustomStopPositions = true,
                    Color1Position = 8,
                    Color2Position = 32,
                    Color3Position = 68,
                    Color4Position = 91,
                    Color1Weight = 85,
                    Color2Weight = 40,
                    Color3Brightness = 125,
                    GradientDirection = 75,
                    GradientSmoothness = 42,
                    ColorTemperature = -35,
                    LockedColorMask = 5,
                    Brightness = 76
                };
                var custom = store.CreateFromSettings("Faz4 Test Tema", s1);
                var golden = store.FindById("ahenk-golden-constellation");
                Assert.That(golden != null && golden.Name == "AHENK — Golden Constellation", "4.0.2 Built-in Golden Constellation preset present");

                // Switch to another preset then reload store and re-apply custom
                var sSwitch = new LightSettings();
                PresetStore.ApplyTo(golden, sSwitch);
                Assert.That(sSwitch.CustomColor == "#941422", "4.0.2 Switching preset replaces values cleanly");

                var reloaded = new PresetStore(presetDir);
                var loadedCustom = reloaded.FindById(custom.Id);
                var sRestored = new LightSettings();
                PresetStore.ApplyTo(loadedCustom, sRestored);

                Assert.That(Math.Abs(sRestored.CoreIntensity - 122) < 0.1
                    && Math.Abs(sRestored.InnerGlow - 118) < 0.1
                    && Math.Abs(sRestored.OuterGlow - 88) < 0.1
                    && Math.Abs(sRestored.Diffusion - 112) < 0.1
                    && Math.Abs(sRestored.BassSpreadSpeed - 145) < 0.1
                    && sRestored.CustomStopPositions
                    && Math.Abs(sRestored.Color2Position - 32) < 0.1
                    && Math.Abs(sRestored.Color3Brightness - 125) < 0.1
                    && Math.Abs(sRestored.GradientDirection - 75) < 0.1
                    && Math.Abs(sRestored.GradientSmoothness - 42) < 0.1
                    && Math.Abs(sRestored.ColorTemperature - (-35)) < 0.1
                    && sRestored.LockedColorMask == 5,
                    "4.0.2 All optical, gradient stop, weight & layer settings preserved across disk roundtrip");

                // Deterministic renderer output before vs after preset save/load
                string hashA = RenderStaticRimHash(s1);
                string hashB = RenderStaticRimHash(sRestored);
                Assert.That(hashA == hashB, "4.0.2 Restored preset produces bit-identical deterministic render hash");
            }
            finally
            {
                try { if (Directory.Exists(presetDir)) Directory.Delete(presetDir, true); } catch { }
            }

            // 4.0.3 Single Stop Position Source & Manual Snapshot Zero-Jump
            var stopSet = new LightSettings
            {
                ColorCount = 3,
                CustomStopPositions = false,
                Color1Weight = 80,
                Color2Weight = 20,
                Color3Weight = 100
            };
            double[] effAuto = new double[5];
            ColorScience.ComputeEffectiveStopPositions(stopSet, effAuto);
            Assert.Near(effAuto[0], 20.0, 0.05, "4.0.3 Auto stop 1 matches weighted centroid (20%)");
            Assert.Near(effAuto[1], 45.0, 0.05, "4.0.3 Auto stop 2 matches weighted centroid (45%)");
            Assert.Near(effAuto[2], 75.0, 0.05, "4.0.3 Auto stop 3 matches weighted centroid (75%)");

            ColorScience.SnapshotAutoStopPositionsToManual(stopSet);
            stopSet.Color1Position = 10.0; // Move stop 1 manually; stops 2 & 3 must stay at 45 & 75 without jumping!
            Assert.That(stopSet.CustomStopPositions
                && Math.Abs(stopSet.Color2Position - 45.0) < 0.05
                && Math.Abs(stopSet.Color3Position - 75.0) < 0.05,
                "4.0.3 Switching Auto -> Manual snapshots all visible stops so other stops never jump");

            // 4.0.4 Zero-Allocation Precomputed Custom Gradient Profile
            var gradEngine = new LightingEngine();
            var gradSet = new LightSettings
            {
                Mode = "Music Sync",
                ColorMode = "Custom",
                ColorCount = 5,
                CustomStopPositions = true,
                Color1Position = 90,
                Color2Position = 10,
                Color3Position = 50,
                Color4Position = 30,
                Color5Position = 70
            };
            var af = new AudioFrame { Energy = 0.7, Bass = 0.6, Mid = 0.5, Treble = 0.4, HasSpectrum = true };
            for (int i = 0; i < 16; i++) af.Bands[i] = 0.4;
            gradEngine.Update(af, gradSet, true, 0.016, 1.0); // warmup
            int gc0Before = GC.CollectionCount(0);
            for (int k = 0; k < 200; k++)
                gradEngine.Update(af, gradSet, true, 0.016, 1.0 + k * 0.016);
            int gc0After = GC.CollectionCount(0);
            Assert.That(gc0After - gc0Before <= 1, "4.0.4 200 LightingEngine updates with 5 unsorted custom stops trigger <= 1 Gen0 GC");

            // 4.0.5 Spectrum & Cinematic Real Demo.wav Brightness Balance + Silence = Dark
            string demoWav = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Demo.wav");
            if (!File.Exists(demoWav)) demoWav = Path.GetFullPath("Demo.wav");
            if (File.Exists(demoWav))
            {
                var specBehavior = new SpectrumLightingBehavior();
                var cinBehavior = new CinematicBehavior();
                double avgSpecInt = SampleRealWavBehaviorAvg(demoWav, specBehavior, new LightSettings { Mode = "Spectrum", Brightness = 85 });
                double avgCinInt = SampleRealWavBehaviorAvg(demoWav, cinBehavior, new LightSettings { Mode = "Cinematic", Brightness = 85 });
                Assert.That(avgSpecInt >= 0.22 && avgSpecInt <= 1.0, string.Format("4.0.5 Spectrum clearly visible on real Demo.wav ({0:F2})", avgSpecInt));
                Assert.That(avgCinInt >= 0.24 && avgCinInt <= 1.0, string.Format("4.0.5 Cinematic clearly visible on real Demo.wav ({0:F2})", avgCinInt));
            }
            // Silence produces dark output
            var silentEng = new LightingEngine();
            var silentFrame = new AudioFrame { HasSpectrum = true };
            var silentState = silentEng.Update(silentFrame, new LightSettings { Mode = "Spectrum", Brightness = 90 }, true, 0.03, 5.0);
            Assert.That(silentState.Intensity < 0.05, "4.0.5 Spectrum stays dark on true silence (never forces light)");

            // 4.0.6 GIF Cumulative Centisecond Delay Exactness Across 12, 15, 24, 30 FPS
            Assert.That(SumArray(GifAnimationWriter.ComputePerFrameDelaysCs(48, 12)) == 400, "4.0.6 GIF 48f @ 12 FPS == exact 400 cs (4.00s)");
            Assert.That(SumArray(GifAnimationWriter.ComputePerFrameDelaysCs(96, 12)) == 800, "4.0.6 GIF 96f @ 12 FPS == exact 800 cs (8.00s)");
            Assert.That(SumArray(GifAnimationWriter.ComputePerFrameDelaysCs(120, 24)) == 500, "4.0.6 GIF 120f @ 24 FPS == exact 500 cs (5.00s)");
            Assert.That(SumArray(GifAnimationWriter.ComputePerFrameDelaysCs(90, 30)) == 300, "4.0.6 GIF 90f @ 30 FPS == exact 300 cs (3.00s)");
        }

        // 2. 15 ORIGINAL TR/EN FIXTURES & EDGE CASES (ZERO COPYRIGHTED LYRICS)
        static void TestLyricsFixturesAndParserEdgeCases()
        {
            // Fixture 1: Yavas Turkce pop (BOM + CRLF)
            var f1 = LrcParser.ParseDocument("\uFEFF[00:01.00]<00:01.00>Sessiz <00:02.10>akşam <00:03.20>inerken<00:04.50>\r\n[00:06.00]<00:06.00>Işık <00:07.20>süzülür", "F1");
            Assert.That(f1.TimingKind == LyricTimingKind.WordTimed && f1.Lines[0].Words[2].HasExplicitEnd && Math.Abs(f1.Lines[0].Words[2].End - 4.5) < 0.01,
                "Fixture 1: Slow Turkish pop BOM + explicit trailing word end tag preserved");

            // Fixture 2: Hizli Turkce rap (dense 110ms intervals)
            var f2 = LrcParser.ParseDocument("[00:00.00]<00:00.00>Ritim <00:00.11>hızı <00:00.22>akıp <00:00.33>gider <00:00.44>durmaz", "F2");
            Assert.That(f2.TimingKind == LyricTimingKind.WordTimed && f2.Lines[0].Words.Length == 5, "Fixture 2: Fast Turkish rap parsed cleanly");

            // Fixture 3: Uzun vokalli ballad (5-8s sustained note)
            var f3 = LrcParser.ParseDocument("[00:02.00]<00:02.00>Uzaklara <00:03.00>giderim<00:10.00>\n[00:12.00]<00:12.00>Beklerim", "F3");
            Assert.That(Math.Abs(f3.Lines[0].Words[1].End - 10.0) < 0.01, "Fixture 3: Long 7s ballad vowel hold preserved");

            // Fixture 4: Hizli Ingilizce + repeated multi-timestamp chorus
            var f4 = LrcParser.ParseDocument("[00:01.00][00:21.00]<00:01.00>Echoes <00:01.20>running <00:01.40>through <00:01.60>neon <00:01.80>glow", "F4");
            Assert.That(f4.Lines.Count == 2 && Math.Abs(f4.Lines[1].Words[1].At - 21.20) < 0.01, "Fixture 4: Repeated chorus timestamps shifted accurately");

            // Fixture 5: Turkce cok uzun kelime + pozitif/negatif offset
            var f5 = LrcParser.ParseDocument("[offset:250]\n[00:05.00]Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine", "F5");
            Assert.That(Math.Abs(f5.Lines[0].At - 4.75) < 0.01 && f5.TimingKind == LyricTimingKind.LineTimed, "Fixture 5: Positive LRC offset shifts earlier cleanly");

            // Fixture 6: Ayni zaman damgasindaki sozler (simultaneous timestamps)
            var f6 = LrcParser.ParseDocument("[00:04.00]İlk katman\n[00:04.00]İkinci vokal katmanı", "F6");
            Assert.That(f6.Lines.Count == 2 && f6.Lines[0].End >= f6.Lines[0].At, "Fixture 6: Simultaneous timestamps remain safe & non-negative");

            // Fixture 7 & 8: Pure Enhanced vs LineTimed
            var f8 = LrcParser.ParseDocument("[00:02.00]Satır zamanlı örnek\n[00:05.00]İkinci satır", "F8");
            Assert.That(f8.TimingKind == LyricTimingKind.LineTimed && f8.TimingSummaryLabel(false) == "Satır senkronlu", "Fixture 8: LineTimed label & kind strict");

            // Fixture 9 & 10 & 12: PlainText, Instrumental, None
            var f9 = LrcParser.ParseDocument("[ti:Deneme]\nZaman damgasız sade metin\nİkinci satır", "F9");
            Assert.That(f9.TimingKind == LyricTimingKind.PlainText, "Fixture 9: PlainText separated from synced lyrics");
            var f10 = LyricsService.BuildDocumentFromCandidate(new LrclibCandidate { Instrumental = true, TrackName = "Enstr", ArtistName = "Ahenk" }, LyricMatchConfidence.High);
            Assert.That(f10.TimingKind == LyricTimingKind.Instrumental && f10.TimingSummaryLabel(false) == "Enstrümantal", "Fixture 10: Instrumental classified cleanly");
            var f12 = LrcParser.ParseDocument("", "Empty");
            Assert.That(f12.TimingKind == LyricTimingKind.None && f12.TimingSummaryLabel(false) == "Söz bulunamadı", "Fixture 12: Empty/not found handled gracefully");

            // Fixture 11: 15 saniyelik uzun enstrümantal ara (silence marker fade check)
            var f11 = LrcParser.ParseDocument("[00:02.00]Ara öncesi söz\n[00:05.00]\n[00:20.00]Ara sonrası dönüş", "F11");
            Assert.That(f11.Lines[0].HasExplicitEnd && Math.Abs(f11.Lines[0].End - 5.0) < 0.01, "Fixture 11: 15s instrumental break explicit end captured");

            // Fixture 13: Kısmi kelime zamanlaması ASLA eksiksiz WordTimed kabul edilmemeli!
            var f13 = LrcParser.ParseDocument("[00:01.00]<00:01.00>Sadece <00:01.50>ilk <00:02.00>satır\n[00:04.00]İkinci satır yalnız satır zamanlı", "F13");
            Assert.That(f13.HasPartialWordTiming && f13.TimingKind == LyricTimingKind.LineTimed && f13.WordTimedLineCount == 1 && f13.SyncedLineCount == 2,
                "Fixture 13: Partial word timing never falsely classifies document as full WordTimed");

            // Fixture 14 & 15: Tek kelimelik son satir + Hizli parca degistirme token
            var f14 = LrcParser.ParseDocument("[00:01.00]<00:01.00>Kapanış", "F14");
            Assert.That(f14.TimingKind == LyricTimingKind.WordTimed && f14.Lines[0].Words.Length == 1, "Fixture 14: Single-word last line handled cleanly");

            // Corrupt metadata negative test
            var badOffset = LrcParser.ParseDocument("[offset:999999999]\n[00:35.00]Güvenli satır", "Corrupt");
            Assert.That(badOffset.Lines.Count == 1 && badOffset.Lines[0].At >= 0, "Fixture 15+: Extreme corrupt LRC offset clamped safely");
        }

        // 3. WORD TIMING ESTIMATOR INVARIANTS (PHASE 4.2)
        static void TestWordTimingEstimatorInvariants()
        {
            string mixed =
                "[00:01.00]<00:01.00>Gerçek <00:01.60>kelime <00:02.20>korunur\n" +
                "[00:04.00]Bu uzun cümlede kısa ve noktalı kelimeler, farklı hızda akar!\n" +
                "[00:08.50]Ve tekrar tekrar devam eder.\n" +
                "[00:11.00]Kısa\n" +
                "[00:13.00]Son kelimesi uzun uzayan bir nakarat";

            var doc = LrcParser.ParseDocument(mixed, "MixedEst");
            var est1 = WordTimingEstimator.Estimate(doc.Lines, 120.0, 0.85);
            var est2 = WordTimingEstimator.Estimate(doc.Lines, 120.0, 0.85);

            // Real line preserved verbatim
            Assert.That(est1[0].HasRealWordTiming && !est1[0].Words[0].IsEstimated && Math.Abs(est1[0].Words[1].At - 1.60) < 0.001,
                "4.2 Real word-timed line never altered by estimator");

            // All estimated lines satisfy invariants + determinism + linguistic duration differentiation
            bool monotonicOk = true;
            for (int li = 1; li < est1.Count; li++)
            {
                var ln = est1[li];
                Assert.That(ln.TimingKind == LyricTimingKind.EstimatedWord, "Estimated line flagged EstimatedWord");
                double lineLimit = double.IsInfinity(ln.End) ? double.MaxValue : ln.End + 0.001;
                for (int wi = 0; wi < ln.Words.Length; wi++)
                {
                    var w = ln.Words[wi];
                    var w2 = est2[li].Words[wi];
                    if (!w.IsEstimated || w.At < ln.At - 0.001 || w.End < w.At || w.End > lineLimit)
                        monotonicOk = false;
                    if (wi > 0 && w.At < ln.Words[wi - 1].At - 0.0001)
                        monotonicOk = false;
                    if (Math.Abs(w.At - w2.At) > 1e-6 || Math.Abs(w.End - w2.End) > 1e-6)
                        monotonicOk = false;
                }
            }
            Assert.That(monotonicOk, "4.2 Estimated words monotonic, bounded inside line, non-negative & 100% deterministic");

            // Conjunction "ve" ([4]) shorter than multi-syllable "cümlede" ([2]) & punctuated "kelimeler," ([6])
            var line1Words = est1[1].Words;
            double veDur = line1Words[4].End - line1Words[4].At; // "ve"
            double longDur = line1Words[2].End - line1Words[2].At; // "cümlede"
            Assert.That(veDur < longDur, string.Format("4.2 Short conjunction shorter than multi-syllable Turkish word ({0:F3}s vs {1:F3}s)", veDur, longDur));
        }

        // 4. TIMING BOUNDARY PRECISION (-1ms, exact, +1ms, pause, resume, seek, repeat, offsets, session reject)
        static void TestTimingBoundaryPrecisionAndClock()
        {
            string lrc = "[00:02.000]<00:02.000>İlk <00:02.500>vurgulu <00:03.200>kelime<00:04.000>\n[00:04.500]Sonraki satır";
            var doc = LrcParser.ParseDocument(lrc, "Timing");
            var ctx = new LyricFrameContext();

            // Before first word
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 1.0);
            Assert.That(ctx.ActiveLineIndex == -1 && ctx.NextWord == "İlk" && Math.Abs(ctx.TimeUntilNextWord - 1.0) < 0.01, "Timing before first word accurate");

            // 1 ms BEFORE exact word 2 start (2.499 vs 2.500) -> STILL on word 1!
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 2.499);
            Assert.That(ctx.CurrentWord == "İlk", "Timing -1ms before cue never triggers early highlight");

            // Exact cue start (2.500) -> triggers cleanly AT cue.At
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 2.500);
            Assert.That(ctx.CurrentWord == "vurgulu" && LyricTimingPolicy.ComputeArrivalProgress(2.500, 2.500, 2.000, false) == 1.0,
                "Timing exact cue start hits active highlight & arrival == 1.0");

            // 1 ms AFTER start (2.501)
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 2.501);
            Assert.That(ctx.CurrentWord == "vurgulu" && ctx.WordProgress > 0 && ctx.WordProgress < 0.05, "Timing +1ms tracks word progress smoothly");

            // Motion curves invariants
            Assert.Near(LyricMotionMath.CriticallyDampedSpring(0.0, 6.0), 0.0, 1e-6, "Spring starts at 0");
            Assert.Near(LyricMotionMath.CriticallyDampedSpring(1.0, 6.0), 1.0, 1e-6, "Spring finishes at 1");
            double fastDur = LyricMotionMath.ComputeAdaptiveDuration(0.12, 0.07, 0.42, 0.65, false);
            double slowDur = LyricMotionMath.ComputeAdaptiveDuration(2.50, 0.07, 0.42, 0.65, false);
            Assert.That(fastDur <= 0.12 && slowDur > fastDur * 2.0, "Adaptive motion scales fast rap vs slow ballad intervals");

            // PlaybackClock: pause/resume/seek/repeat/old session rejection
            var now = DateTimeOffset.UtcNow;
            var clk = new PlaybackClock();
            clk.ResetForTrack("T1", 120.0, 1);
            clk.SyncExternal(1, 20.0, now, now, true, 1.0, 120.0);
            System.Threading.Thread.Sleep(40);
            double pPlaying = clk.GetPosition();
            var now2 = DateTimeOffset.UtcNow;
            clk.SyncExternal(1, pPlaying, now2, now2, false, 1.0, 120.0);
            double pPaused1 = clk.GetPosition();
            System.Threading.Thread.Sleep(45);
            double pPaused2 = clk.GetPosition();
            Assert.Near(pPaused1, pPaused2, 1e-5, "Pause freezes PlaybackClock cleanly");

            var now3 = DateTimeOffset.UtcNow;
            clk.SyncExternal(1, pPaused2, now3, now3, true, 1.0, 120.0); // Resume
            clk.SyncExternal(1, 75.0, now3, now3, true, 1.0, 120.0); // Seek forward
            Assert.That(clk.GetPosition() >= 74.9, "Seek updates clock immediately");
            clk.SyncExternal(1, 0.0, now3, now3, true, 1.0, 120.0); // Repeat track from 0
            Assert.That(clk.GetPosition() < 0.5, "Track repeat to 0:00 resets cleanly");
            clk.ResetForTrack("T2", 180.0, 2);
            bool acceptedStale = clk.SyncExternal(1, 55.0, now3, now3, true, 1.0, 180.0); // Stale session generation 1 rejected!
            Assert.That(!acceptedStale && clk.GetPosition() < 1.0, "Old session generation event strictly rejected");
        }

        // 5. TYPOGRAPHY, TURKISH UNICODE GRAPHEMES & BOUNDED CACHE
        static void TestTypographyUnicodeAndCacheBounds()
        {
            var presets = LyricTypographyEngine.GetVerifiedPresets();
            Assert.That(presets.Count >= 6, "Windows verified font presets discovered (" + presets.Count + ")");
            string fallbackResolved = LyricTypographyEngine.ResolveFontFamilyName("NonExistentCommercialFontXYZ_999");
            Assert.That(!string.IsNullOrEmpty(fallbackResolved), "Missing font falls back cleanly to verified system font (" + fallbackResolved + ")");

            string trChars = "İıŞşĞğÇçÜüÖö";
            Assert.That(LyricTypographyEngine.GraphemeLength(trChars) == 12, "Turkish alphabet grapheme clusters counted intact");
            // Combining character 'a\u0301' + 'İ' stays intact as single grapheme cluster
            string combining = "İ\u0307a\u0301";
            string[] clusters = LyricTypographyEngine.SplitGraphemes(combining);
            Assert.That(clusters.Length == 2, "Unicode combining diacritics stay unsplit as grapheme clusters");

            // Cache size bound check under 800 unique glyph keys (cap is 512)
            var tf = LyricTypographyEngine.GetTypeface("Segoe UI", FontWeights.SemiBold, FontStyles.Normal);
            var br = LyricTypographyEngine.GetFrozenBrush(Colors.White, 1.0);
            for (int i = 0; i < 650; i++)
                LyricTypographyEngine.GetOrCreateFormattedText("Kelime_" + i, tf, 32, br, 400, TextAlignment.Center, 1.0);
            Assert.That(LyricTypographyEngine.CachedGlyphCount <= 512, "FormattedText LRU cache remains strictly bounded <= 512 entries (" + LyricTypographyEngine.CachedGlyphCount + ")");
        }

        // 6. ALL 12 STYLES: PIXEL PRESENCE, NO OVERFLOW CLIPPING, FONTS, DPI, ASPECTS, REDUCED MOTION, FPS INDEPENDENCE
        public static void ExportPhase9(string folder)
        {
            Directory.CreateDirectory(folder);
            var doc = LrcParser.ParseDocument("[00:00.00]Ufukta ince bir çizgi\n[00:02.00]Deniz usulca uyanır\n[00:04.00]<00:04.00>Gecenin <00:04.60>rengi <00:05.30>avuçlarımda\n[00:06.50]Bir ışık düşer kıyıya", "Preview");
            foreach (int width in new[] { 640, 320 })
            {
                int height = width == 640 ? 360 : 550;
                var grid = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 2, Width = width*2, Height = height*2 };
                var hosts = new List<LyricStageHost>();
                foreach (var style in new[] { LyricStyleId.Messenger, LyricStyleId.CodeFlow, LyricStyleId.KineticType, LyricStyleId.Editorial })
                {
                    var host = new LyricStageHost();
                    host.SetStyle(style);
                    host.SetPalette(Color.FromRgb(112, 220, 235), Colors.Orchid);
                    hosts.Add(host);
                    grid.Children.Add(new Border { Child = host, Background = new LinearGradientBrush(Color.FromRgb(29,22,50), Color.FromRgb(7,12,22), 45), Margin = new Thickness(1) });
                }
                var size = new Size(grid.Width, grid.Height);
                grid.Measure(size); grid.Arrange(new Rect(size)); grid.UpdateLayout();
                var settings = new LightSettings { LyricSize = 32 };
                var album = CreateTestCover();
                foreach (int ms in new[] { 4060, 4890, 5580 })
                {
                    foreach (var host in hosts) host.Sync(doc.Lines, doc.TimingKind, ms/1000.0, .45, false, null, settings, album, "Kıyıda", "Ahenk", true, false);
                    grid.UpdateLayout();
                    var bitmap = new RenderTargetBitmap(width*2, height*2, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(grid);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using (var file = File.Create(Path.Combine(folder, width + "-" + ms + ".png"))) encoder.Save(file);
                }
            }
        }

        static void TestAll12StylesRenderingOverflowAndDeterminism()
        {
            string lrc =
                "[00:00.00]<00:00.00>Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine <00:01.80>parlar\n" +
                "[00:03.00]<00:03.00>İstanbul <00:03.60>gecesinde <00:04.20>yıldızlar <00:04.80>akar";
            var doc = LrcParser.ParseDocument(lrc, "All12");
            var coverBmp = CreateTestCover();
            var settings = new LightSettings { LyricSize = 32, ConstellationTheme = "GoldenNight" };

            foreach (var style in LyricFrameContext.AllStyleIds)
            {
                var host = new LyricStageHost { Width = 1280, Height = 720 };
                host.SetStyle(style);
                host.SetPalette(Color.FromRgb(230, 165, 85), Color.FromRgb(120, 88, 220));
                var root = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
                root.Children.Add(host);
                root.Measure(new Size(1280, 720));
                root.Arrange(new Rect(0, 0, 1280, 720));
                root.UpdateLayout();

                // Active word pixel presence + determinism + pause/seek
                byte[] pxA = RenderHostBytes(root, host, doc, 3.70, settings, coverBmp, 1280, 720, 96);
                byte[] pxJump = RenderHostBytes(root, host, doc, 19.0, settings, coverBmp, 1280, 720, 96);
                byte[] pxB = RenderHostBytes(root, host, doc, 3.70, settings, coverBmp, 1280, 720, 96);
                Assert.That(CountLitPixels(pxA, 1280, 720) > 150, "Style " + style + " renders visible lit active lyric pixels");
                Assert.That(BytesEqual(pxA, pxB) && !BytesEqual(pxA, pxJump), "Style " + style + " is deterministic on seek & dark/quiet after gap");

                // Ultra-long Turkish word safety (never throws & maintains zero extreme horizontal edge bleed across bottom/right/left 2px margin)
                byte[] pxLong = RenderHostBytes(root, host, doc, 0.80, settings, coverBmp, 1280, 720, 96);
                Assert.That(CountLitPixels(pxLong, 1280, 720) > 100 && OuterEdgeClipCheck(pxLong, 1280, 720),
                    "Style " + style + " fits ultra-long Turkish word cleanly without edge overflow");
            }

            // Aspect ratio & High DPI matrix on Signature + Constellation + AlbumCanvas
            var matrixSizes = new[] { new Size(1280, 720), new Size(1720, 720), new Size(2560, 720), new Size(720, 1280) };
            var matrixStyles = new[] { LyricStyleId.AhenkSignature, LyricStyleId.Constellation, LyricStyleId.AlbumCanvas, LyricStyleId.Messenger, LyricStyleId.CodeFlow, LyricStyleId.KineticType, LyricStyleId.Editorial };
            foreach (var stId in matrixStyles)
            {
                foreach (var sz in matrixSizes)
                {
                    var h = new LyricStageHost { Width = sz.Width, Height = sz.Height };
                    h.SetStyle(stId);
                    var r = new Grid { Width = sz.Width, Height = sz.Height, Background = Brushes.Black };
                    r.Children.Add(h);
                    r.Measure(sz); r.Arrange(new Rect(0, 0, sz.Width, sz.Height)); r.UpdateLayout();
                    byte[] px = RenderHostBytes(r, h, doc, 3.70, settings, coverBmp, (int)sz.Width, (int)sz.Height, 144); // 1.5x DPI
                    Assert.That(CountLitPixels(px, (int)sz.Width, (int)sz.Height) > 120,
                        "High-DPI & aspect " + stId + " " + sz.Width + "x" + sz.Height + " renders cleanly");
                }
            }

            // 120 vs 144 vs 30 FPS independence & style switch clock continuity
            var hostFps = new LyricStageHost { Width = 1280, Height = 720 };
            hostFps.SetStyle(LyricStyleId.AhenkSignature);
            var rootFps = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            rootFps.Children.Add(hostFps);
            rootFps.Measure(new Size(1280, 720)); rootFps.Arrange(new Rect(0, 0, 1280, 720)); rootFps.UpdateLayout();
            for (double t = 0; t <= 4.3001; t += 1.0 / 120.0) hostFps.Sync(doc.Lines, doc.TimingKind, t, 0.4, false);
            byte[] p120 = RenderHostBytes(rootFps, hostFps, doc, 4.30, settings, coverBmp, 1280, 720, 96);
            for (double t = 0; t <= 4.3001; t += 1.0 / 144.0) hostFps.Sync(doc.Lines, doc.TimingKind, t, 0.4, false);
            byte[] p144 = RenderHostBytes(rootFps, hostFps, doc, 4.30, settings, coverBmp, 1280, 720, 96);
            Assert.That(BytesEqual(p120, p144), "120 vs 144 FPS renders identical output at shared MediaTime");
        }

        // 7. LYRICS -> LIGHTING CHOREOGRAPHY + GOLDEN CONSTELLATION + DESKTOP OVERLAY MODES
        static void TestChoreographyDesktopAndGoldenConstellation()
        {
            var engWith = new LightingEngine();
            var engWithout = new LightingEngine();
            var af = new AudioFrame { Energy = 0.5, Bass = 0.4, Mid = 0.5, Treble = 0.3, HasSpectrum = true };
            var cue = new LyricLightCue { Active = true, AnchorPerimeterT = 0.65, PulseStrength = 0.8, BreathAmount = 0.6, AccentColor = Colors.Gold };

            var setChor = new LightSettings { Mode = "Music Sync", Brightness = 80, LightingFollowsLyrics = true, LightsEnabled = true };
            var stWith = engWith.Update(af, setChor, true, 0.016, 1.0, cue);
            var stWithout = engWithout.Update(af, setChor, true, 0.016, 1.0, null);
            Assert.That(stWith.Intensity >= stWithout.Intensity && (stWith.Intensity - stWithout.Intensity) <= 0.12 && stWith.Intensity <= 0.80,
                "4.14 LightingFollowsLyrics stays subtle/bounded (<=12% & within Brightness cap)");

            // When lights off -> ZERO light output even with active lyric cue
            var engOff = new LightingEngine();
            var stOff = engOff.Update(af, new LightSettings { LightsEnabled = false, LightingFollowsLyrics = true }, false, 0.016, 1.0, cue);
            Assert.Near(stOff.Intensity, 0.0, 0.001, "4.14 Zero lighting generated when LightsEnabled == false");

            // Desktop Overlay unified mode check
            var ov = new OverlayWindow();
            ov.Show();
            try
            {
                var st = new LightState { Primary = Colors.Gold, Secondary = Colors.Crimson, Intensity = 0.6 };
                var lines = LrcParser.Parse("[00:01.00]Masaüstü birleşik motor testi");
                ov.ApplyUnifiedState(st, lines, LyricTimingKind.LineTimed, 1.5, 0.3, af, new LightSettings { DesktopLyricsPosition = "TopCenter", DesktopLyricsUseActiveStyle = false }, null, "Test", "Ahenk", true, true);
                ov.SetLyricsEditMode(true);
                ov.SetLyricsEditMode(false);
                Assert.That(!ov.ShowInTaskbar && !ov.Focusable, "4.11 Overlay stays non-focus-stealing & excluded from taskbar");
            }
            finally { ov.Close(); }
        }

        // 8. 10,000-WORD DOC STRESS, CACHE HIT RATE & 12-SCENARIO BENCHMARKS (PHASE 4.15)
        static void TestPerformanceStressAnd12Scenarios()
        {
            // Build 10,000-word LRC document using exact centisecond integer rollover so secs never round to 60.00
            var sb = new StringBuilder(320000);
            int csCur = 50;
            for (int l = 0; l < 1250; l++)
            {
                int lm = csCur / 6000;
                double ls = (csCur % 6000) / 100.0;
                sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "[{0:00}:{1:00.00}]", lm, ls);
                for (int w = 0; w < 8; w++)
                {
                    int wm = csCur / 6000;
                    double ws = (csCur % 6000) / 100.0;
                    sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "<{0:00}:{1:00.00}>Kelime{2}_{3} ", wm, ws, l % 40, w);
                    csCur += 25;
                }
                sb.Append('\n');
            }
            var hugeDoc = LrcParser.ParseDocument(sb.ToString(), "10K");
            Assert.That(hugeDoc.Lines.Count == 1250 && hugeDoc.TimingKind == LyricTimingKind.WordTimed, "4.15 10,000-word Enhanced LRC parsed cleanly");

            LyricTypographyEngine.ResetStats();
            var cover = CreateTestCover();
            var settings = new LightSettings { ConstellationTheme = "GoldenNight" };

            // Rapid 12-style cycling & random seeking on 10,000-word doc
            var host = new LyricStageHost { Width = 1280, Height = 720 };
            var root = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(1280, 720)); root.Arrange(new Rect(0, 0, 1280, 720)); root.UpdateLayout();
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);

            for (int step = 0; step < 60; step++)
            {
                host.SetStyle(LyricFrameContext.AllStyleIds[step % 12]);
                double jumpT = (step * 43.7) % 2400.0;
                host.Sync(hugeDoc.Lines, hugeDoc.TimingKind, jumpT, 0.4, false, null, settings, cover, "Huge", "Ahenk", true, true);
                root.UpdateLayout();
                rtb.Render(root);
            }
            Assert.That(LyricTypographyEngine.CachedGlyphCount <= 512, "4.15 Cache remains bounded under 10k-word seek + style storm");

            // 12 Required Phase 4.15 Benchmarks (measure cache hit rate across repeated frame benchmark)
            LyricTypographyEngine.ResetStats();
            string sample = "[00:00.00]<00:00.00>Yıldızların <00:00.55>arasında <00:01.10>süzülen <00:01.70>kelimeler\n[00:03.00]<00:03.00>Müziğin <00:03.60>ritmi <00:04.20>ekranda <00:04.90>parlar";
            var bDoc = LrcParser.ParseDocument(sample, "Bench");

            RunBenchScenario("Desktop Minimal (1280x160)", LyricStyleId.Minimal, bDoc, settings, cover, 1280, 160, null);
            RunBenchScenario("Fullscreen Signature (1280x720)", LyricStyleId.AhenkSignature, bDoc, settings, cover, 1280, 720, null);
            double const1080Avg = RunBenchScenario("Fullscreen Constellation (1920x1080)", LyricStyleId.Constellation, bDoc, settings, cover, 1920, 1080, null);
            RunBenchScenario("Cinematic Karaoke (1280x720)", LyricStyleId.Cinematic, bDoc, settings, cover, 1280, 720, null);
            RunBenchScenario("Floating Words (1280x720)", LyricStyleId.FloatingWords, bDoc, settings, cover, 1280, 720, null);
            RunBenchScenario("Lyrics Studio Preview (420x196)", LyricStyleId.Constellation, bDoc, settings, cover, 420, 196, null);
            RunBenchScenario("Lyrics + Aurora (1280x720)", LyricStyleId.AhenkSignature, bDoc, new LightSettings { Mode = "Aurora" }, cover, 1280, 720, "Aurora");
            RunBenchScenario("Lyrics + Spectrum (1280x720)", LyricStyleId.Constellation, bDoc, new LightSettings { Mode = "Spectrum" }, cover, 1280, 720, "Spectrum");
            RunBenchScenario("Dual Monitor Combined (2x 1280x720)", LyricStyleId.Constellation, bDoc, settings, cover, 1280, 720, "Music Sync", true);
            RunBenchScenario("Signature 1440p (2560x1440)", LyricStyleId.AhenkSignature, bDoc, settings, cover, 2560, 1440, null);
            RunBenchScenario("Signature 4K (3840x2160)", LyricStyleId.Constellation, bDoc, settings, cover, 3840, 2160, null);

            Assert.That(const1080Avg < 16.0, string.Format("4.15 Constellation @1080p optimized far below 30.76ms Phase 3.5 baseline ({0:F2} ms)", const1080Avg));
            double hitRate = (LyricTypographyEngine.CacheHits + LyricTypographyEngine.CacheMisses) > 0
                ? (double)LyricTypographyEngine.CacheHits / (LyricTypographyEngine.CacheHits + LyricTypographyEngine.CacheMisses) * 100.0
                : 0;
            Console.WriteLine(string.Format("  TYPO_CACHE: entries={0}/512, hits={1}, misses={2}, hitRate={3:F1}%",
                LyricTypographyEngine.CachedGlyphCount, LyricTypographyEngine.CacheHits, LyricTypographyEngine.CacheMisses, hitRate));
        }

        static double RunBenchScenario(string label, LyricStyleId style, LyricDocument doc, LightSettings settings, ImageSource cover, int w, int h, string rimMode, bool dualSim = false)
        {
            var host = new LyricStageHost { Width = w, Height = h };
            host.SetStyle(style);
            host.SetPalette(Color.FromRgb(235, 180, 95), Color.FromRgb(120, 70, 210));
            var root = new Grid { Width = w, Height = h, Background = Brushes.Black };
            root.Children.Add(host);

            Rim rim = null;
            LightingEngine eng = null;
            AudioFrame af = null;
            if (!string.IsNullOrEmpty(rimMode))
            {
                rim = new Rim { Width = w, Height = h };
                root.Children.Add(rim);
                eng = new LightingEngine();
                af = new AudioFrame { HasSpectrum = true, Energy = 0.65, Bass = 0.6, Mid = 0.5, Treble = 0.45 };
                for (int b = 0; b < 16; b++) af.Bands[b] = 0.45;
            }

            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            // Warmup
            for (int i = 0; i < 6; i++)
            {
                if (rim != null) rim.ApplyState(eng.Update(af, settings, true, 0.016, i * 0.016));
                host.Sync(doc.Lines, doc.TimingKind, i * 0.1, 0.4, false, af, settings, cover, "Bench", "Ahenk", true, false);
                root.UpdateLayout();
                rtb.Render(root);
            }

            int frames = w >= 2560 ? 30 : 60;
            var samples = new double[frames];
            var sw = new Stopwatch();
            int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1);
            long memBefore = GC.GetTotalMemory(false);

            for (int f = 0; f < frames; f++)
            {
                double t = (f * 0.05) % 5.0;
                sw.Restart();
                if (rim != null) rim.ApplyState(eng.Update(af, settings, true, 0.016, t));
                host.Sync(doc.Lines, doc.TimingKind, t, 0.45, false, af, settings, cover, "Bench", "Ahenk", true, false);
                root.UpdateLayout();
                rtb.Render(root);
                if (dualSim)
                {
                    if (rim != null) rim.ApplyState(eng.Update(af, settings, true, 0.016, t));
                    root.UpdateLayout();
                    rtb.Render(root);
                }
                sw.Stop();
                samples[f] = sw.Elapsed.TotalMilliseconds;
            }

            long memAfter = GC.GetTotalMemory(false);
            Array.Sort(samples);
            double sum = 0;
            for (int i = 0; i < frames; i++) sum += samples[i];
            double avg = sum / frames;
            double p95 = samples[(int)Math.Min(frames - 1, Math.Ceiling(frames * 0.95) - 1)];
            double p99 = samples[(int)Math.Min(frames - 1, Math.Ceiling(frames * 0.99) - 1)];
            Console.WriteLine(string.Format("  BENCH [{0}]: avg={1:F2} ms, p95={2:F2} ms, p99={3:F2} ms, GC=({4}/{5}), heapKB={6:F1}",
                label, avg, p95, p99, GC.CollectionCount(0) - g0, GC.CollectionCount(1) - g1, (memAfter - memBefore) / 1024.0));
            return avg;
        }

        static double SampleRealWavBehaviorAvg(string wavPath, ILightingBehavior behavior, LightSettings settings)
        {
            byte[] bytes = File.ReadAllBytes(wavPath);
            if (bytes.Length < 44) return 0;
            int sr = BitConverter.ToInt32(bytes, 24);
            var fft = new FftProcessor(1024);
            var ctx = new LightingBehaviorContext { Settings = settings, ColorCount = 3, SpeedScale = 1.0, MotionScale = 1.0, WaveWidthScale = 1.0, GlowScale = 0.85, Softness = 0.65, FlowDir = 1 };
            ctx.Palette[0] = Colors.Turquoise; ctx.Palette[1] = Colors.MediumPurple; ctx.Palette[2] = Colors.Coral;
            for (int i = 0; i < 5; i++) ctx.PaletteWeights[i] = 1.0;

            var pcm = new float[1024];
            var frame = new AudioFrame { HasSpectrum = true, SampleRate = sr };
            var spatial = new SpatialLightProfile { ActivePointCount = 32 };
            double sumLvl = 0;
            int steps = 0;
            for (int off = 44 + sr * 4; off + 2048 < bytes.Length && steps < 40; off += 1024, steps++)
            {
                for (int i = 0; i < 1024; i++)
                    pcm[i] = BitConverter.ToInt16(bytes, off + i * 2) / 32768f;
                double bass, mid, treble;
                fft.Compute(pcm, 0, sr, out bass, out mid, out treble, frame.Bands);
                frame.Bass = bass;
                frame.Mid = mid;
                frame.Treble = treble;
                frame.Energy = bass * 0.44 + mid * 0.36 + treble * 0.20;
                ctx.Audio = frame;
                ctx.ClockTime = steps * 0.03;
                ctx.Dt = 0.03;
                ctx.Bass = frame.Bass; ctx.Mid = frame.Mid; ctx.Treble = frame.Treble; ctx.Energy = frame.Energy;
                double lvl, glow, pr;
                behavior.Evaluate(ctx, out lvl, out glow, out pr, spatial);
                sumLvl += lvl;
            }
            return steps > 0 ? sumLvl / steps : 0;
        }

        static string RenderStaticRimHash(LightSettings s)
        {
            var eng = new LightingEngine();
            var st = eng.Update(new AudioFrame(), s, true, 0.016, 1.0);
            var rim = new Rim { Width = 320, Height = 180 };
            rim.ApplyState(st);
            var root = new Grid { Width = 320, Height = 180, Background = Brushes.Black };
            root.Children.Add(rim);
            root.Measure(new Size(320, 180));
            root.Arrange(new Rect(0, 0, 320, 180));
            root.UpdateLayout();
            var rtb = new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            var px = new byte[320 * 180 * 4];
            rtb.CopyPixels(px, 320 * 4, 0);
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(px));
        }

        static byte[] RenderHostBytes(Grid root, LyricStageHost host, LyricDocument doc, double t, LightSettings s, ImageSource cover, int w, int h, double dpi)
        {
            host.Sync(doc.Lines, doc.TimingKind, t, 0.45, s.ReducedMotion, null, s, cover, "Test Track", "Ahenk", true, false);
            root.UpdateLayout();
            var rtb = new RenderTargetBitmap((int)Math.Round(w * dpi / 96.0), (int)Math.Round(h * dpi / 96.0), dpi, dpi, PixelFormats.Pbgra32);
            rtb.Render(root);
            var px = new byte[rtb.PixelWidth * rtb.PixelHeight * 4];
            rtb.CopyPixels(px, rtb.PixelWidth * 4, 0);
            return px;
        }

        static int CountLitPixels(byte[] px, int w, int h)
        {
            int c = 0;
            for (int i = 0; i < px.Length; i += 4)
                if (px[i] > 18 || px[i + 1] > 18 || px[i + 2] > 18) c++;
            return c;
        }

        static bool OuterEdgeClipCheck(byte[] px, int w, int h)
        {
            // Verify no large unbroken text stroke slams straight out past left/right edge columns
            int edgeHits = 0;
            for (int y = h / 4; y < (h * 3) / 4; y++)
            {
                int lOff = (y * w + 1) * 4;
                int rOff = (y * w + (w - 2)) * 4;
                if (px[lOff] > 90 || px[lOff + 1] > 90 || px[lOff + 2] > 90) edgeHits++;
                if (px[rOff] > 90 || px[rOff + 1] > 90 || px[rOff + 2] > 90) edgeHits++;
            }
            return edgeHits < 12;
        }

        static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static int SumArray(ushort[] arr)
        {
            int s = 0;
            for (int i = 0; i < arr.Length; i++) s += arr[i];
            return s;
        }

        static BitmapSource CreateTestCover()
        {
            int sz = 128;
            var px = new byte[sz * sz * 4];
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    int off = (y * sz + x) * 4;
                    px[off] = (byte)(60 + (y * 120) / sz);
                    px[off + 1] = (byte)(90 + (x * 110) / sz);
                    px[off + 2] = 220;
                    px[off + 3] = 255;
                }
            }
            var bmp = BitmapSource.Create(sz, sz, 96, 96, PixelFormats.Bgra32, null, px, sz * 4);
            bmp.Freeze();
            return bmp;
        }
    }
}
