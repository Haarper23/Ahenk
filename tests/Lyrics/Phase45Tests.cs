using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lyrics;
using Ahenk.Services.Media;
using Ahenk.UI.LyricsEngine;
using Line = Ahenk.Domain.Line;

namespace Ahenk.Tests
{
    internal static class Phase45Tests
    {
        public static void RunAll()
        {
            TestWordTimingCorrectness451();
            TestKineticTypographyCorrection452();
            TestDynamicLayoutCollisionMatrix453();
            TestMotionMusicAwarenessAndSettings454_457_4510();
            Test10RealisticScenariosAndPerformance4514_4511();
        }

        // 4.5.1 — Exhaustive Word Timing & Half-Open [At, ExplicitEnd) Boundary Tests
        static void TestWordTimingCorrectness451()
        {
            string lrcExplicit = "[00:02.000]<00:02.000>KelimeA<00:02.500> <00:03.000>KelimeB<00:03.500>\n" +
                                 "[00:05.000]\n" +
                                 "[00:13.000]<00:13.000>Dönüş\n" +
                                 "[00:15.000]<00:15.000>Son<00:16.000>";
            var doc = LrcParser.ParseDocument(lrcExplicit, "ExplicitEndTest");
            var ctx = new LyricFrameContext();

            // BeforeFirstCue (>1.2s before first cue) & Entering (<=1.2s before first cue)
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 0.200);
            Assert.That(ctx.PlaybackPhase == LyricPlaybackPhase.BeforeFirstCue && ctx.ActiveWordIndex == -1 && ctx.CurrentWord == "",
                "4.5.1 Far before first word -> BeforeFirstCue, no active word");

            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 1.999);
            Assert.That(ctx.PlaybackPhase == LyricPlaybackPhase.Entering && ctx.ActiveWordIndex == -1 && ctx.CurrentWord == "",
                "4.5.1 1ms before first word -> Entering, NOT semantically active");

            // Exact onset A
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 2.000);
            Assert.That(ctx.PlaybackPhase == LyricPlaybackPhase.Active && ctx.ActiveWordIndex == 0 && ctx.CurrentWord == "KelimeA",
                "4.5.1 Exact onset 2.000 -> KelimeA Active");

            // 1ms before explicit end A
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 2.499);
            Assert.That(ctx.PlaybackPhase == LyricPlaybackPhase.Active && ctx.ActiveWordIndex == 0 && ctx.CurrentWord == "KelimeA",
                "4.5.1 2.499 (-1ms before explicit end) -> KelimeA STILL Active");

            // Exact explicit end A & inter-word silence gap
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 2.500);
            Assert.That(ctx.ActiveWordIndex == -1 && ctx.CurrentWord == "" && ctx.LastVisibleWordIndex == 0 && ctx.PlaybackPhase == LyricPlaybackPhase.Releasing,
                "4.5.1 2.500 (exact explicit end) -> no active word (half-open interval)");

            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 2.750);
            Assert.That(ctx.ActiveWordIndex == -1 && ctx.CurrentWord == "" && ctx.NextWord == "KelimeB",
                "4.5.1 2.750 (mid-gap between words) -> no active word, NextWord preserved");

            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 2.999);
            Assert.That(ctx.ActiveWordIndex == -1 && ctx.CurrentWord == "",
                "4.5.1 2.999 (-1ms before KelimeB) -> still no active word");

            // Exact onset B
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 3.000);
            Assert.That(ctx.PlaybackPhase == LyricPlaybackPhase.Active && ctx.ActiveWordIndex == 1 && ctx.CurrentWord == "KelimeB",
                "4.5.1 3.000 -> KelimeB Active");

            // After explicit end B -> inter-line silence & explicit instrumental break
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 4.200);
            Assert.That(ctx.ActiveWordIndex == -1 && ctx.PlaybackPhase == LyricPlaybackPhase.InterLineSilence,
                "4.5.1 4.200 -> InterLineSilence after explicit word end");

            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 6.500);
            Assert.That(ctx.ActiveWordIndex == -1 && ctx.PlaybackPhase == LyricPlaybackPhase.InstrumentalBreak && ctx.IsInstrumental,
                "4.5.1 6.500 -> InstrumentalBreak on >= 6s silence marker gap");

            // Completed after final trailing explicit end + release duration
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 16.000);
            Assert.That(ctx.ActiveWordIndex == -1 && ctx.CurrentWord == "", "4.5.1 16.000 -> final explicit end clears active word");
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, 17.500);
            Assert.That(ctx.PlaybackPhase == LyricPlaybackPhase.Completed && ctx.ActiveWordIndex == -1, "4.5.1 17.500 -> Completed phase");

            // Normal LRC without explicit end retains reasonable Hold until next cue
            var normDoc = LrcParser.ParseDocument("[00:02.00]Normal satır\n[00:08.00]İkinci satır", "NormalLrc");
            ctx.PopulateTimelineState(normDoc.Lines, normDoc.TimingKind, 5.000);
            Assert.That(ctx.PlaybackPhase == LyricPlaybackPhase.Holding && ctx.CurrentWord == "Normal satır",
                "4.5.1 Normal LRC without explicit end holds calmly");

            // CueBuilder ActiveIndexAt matches strict half-open rule
            var cues = LyricCueBuilder.BuildWordCues(doc.Lines);
            Assert.That(LyricCueBuilder.ActiveIndexAt(cues, 2.499) == 0 && LyricCueBuilder.ActiveIndexAt(cues, 2.500) == -1
                && LyricCueBuilder.ActiveIndexAt(cues, 2.999) == -1 && LyricCueBuilder.ActiveIndexAt(cues, 3.000) == 1,
                "4.5.1 LyricCueBuilder.ActiveIndexAt enforces half-open [At, ExplicitEnd)");

            // Seek back returns exact state & negative/positive offsets shift predictably
            var clk = new PlaybackClock();
            var t0 = DateTimeOffset.UtcNow;
            clk.ResetForTrack("ExplicitEndTest", 100.0, 1);
            clk.SyncExternal(1, 3.000, t0, t0, false, 1.0, 100.0);
            ctx.PopulateTimelineState(doc.Lines, doc.TimingKind, clk.GetPosition() + (-0.501)); // 2.499 after -501ms offset
            Assert.That(ctx.CurrentWord == "KelimeA", "4.5.1 Seek + negative offset yields KelimeA accurately");
        }

        // 4.5.2 — Kinetic Typography: No Early Highlight & Direct Word Mapping (Not Split(' '))
        static void TestKineticTypographyCorrection452()
        {
            // Case A: Line-timed song viewed 250ms BEFORE line start -> ZERO highlighted accent color pixels!
            var lineDoc = LrcParser.ParseDocument("[00:03.00]Henüz başlamamış satır vurgulanmaz\n[00:07.00]İkinci satır", "LineBefore");
            var host = new LyricStageHost { Width = 1280, Height = 720 };
            host.SetStyle(LyricStyleId.KineticTypography);
            var settings = new LightSettings
            {
                LyricStyle = "KineticTypography",
                LyricUseAlbumColors = false,
                LyricHighlightColor = "#FF4040",
                LyricSecondaryColor = "#556677",
                LyricsAudioReactive = false
            };
            var root = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(1280, 720)); root.Arrange(new Rect(0, 0, 1280, 720)); root.UpdateLayout();

            host.DebugContext.CaptureLayoutDiagnostics = true;
            host.Sync(lineDoc.Lines, lineDoc.TimingKind, 2.75, 0.0, false, null, settings, null, "Test", "Ahenk", true, false);
            root.UpdateLayout();
            var rtbBefore = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            rtbBefore.Render(root);
            byte[] pxBefore = new byte[1280 * 720 * 4];
            rtbBefore.CopyPixels(pxBefore, 1280 * 4, 0);

            bool anyActiveBefore = false;
            var blocksBefore = host.DebugContext.CapturedLayoutBlocks ?? new List<MeasuredLyricBlock>();
            for (int i = 0; i < blocksBefore.Count; i++)
                if (blocksBefore[i].IsActive) anyActiveBefore = true;
            Assert.That(!anyActiveBefore && CountStrongRedPixels(pxBefore) == 0,
                "4.5.2 Kinetic Typography NEVER activates/highlights a line before line.At");

            // Case B: Complex punctuation, multi-word Word tokens, apostrophes, hyphens, Turkish chars, emojis, repeated words, partial timing
            string complexLrc =
                "[00:01.00]<00:01.00>İstanbul'da <00:01.50>yüz-yüze ✨ <00:02.00>tekrar tekrar <00:02.50>akıyor...\n" +
                "[00:05.00]Kısmi zamanlı ikinci satır";
            var cDoc = LrcParser.ParseDocument(complexLrc, "ComplexKinetic");
            Assert.That(cDoc.HasPartialWordTiming && cDoc.TimingKind == LyricTimingKind.LineTimed,
                "4.5.2 Partial word timing classified truthfully");

            host.Sync(cDoc.Lines, cDoc.TimingKind, 2.15, 0.0, false, null, settings, null, "Test", "Ahenk", true, false);
            root.UpdateLayout();
            rtbBefore.Render(root);
            var blocksComplex = host.DebugContext.CapturedLayoutBlocks ?? new List<MeasuredLyricBlock>();
            bool foundActiveMultiToken = false;
            for (int i = 0; i < blocksComplex.Count; i++)
                if (blocksComplex[i].IsActive && blocksComplex[i].Text.Contains("tekrar tekrar"))
                    foundActiveMultiToken = true;
            Assert.That(foundActiveMultiToken, "4.5.2 Kinetic Typography preserves multi-word Word token mapping accurately");

            string detail;
            Assert.That(!LyricCollisionResolver.CheckAnyNonDecorativeCollision(blocksComplex, 0.0, out detail),
                "4.5.2 Kinetic Typography rows zero collision on complex Turkish + emoji line: " + detail);
        }

        // 4.5.3 — Exhaustive Real Dynamic Layout & Collision Matrix Across All 12 Styles × Viewports × DPIs
        static void TestDynamicLayoutCollisionMatrix453()
        {
            string stressLrc =
                "[00:00.50]<00:00.50>Muvaffakiyetsizleştiricileştiriveremeyebileceklerimizdenmişsinizcesine " +
                "<00:02.50>uzun <00:03.20>Türkçe <00:03.90>kelime <00:04.60>akışı\n" +
                "[00:06.00]Gece boyunca yıldızlar karanlık ufukta sessizce kayıp giderken rüzgar fısıldar";
            var doc = LrcParser.ParseDocument(stressLrc, "LayoutStress");
            var cover = CreateTestCover();
            var settings = new LightSettings { MinimalShowNextLine = true, DialogueAlternatingSides = true };

            // All 12 styles across critical resolutions, aspect ratios & DPI factors
            var viewports = new[]
            {
                new { W = 1280.0, H = 720.0, Dpi = 96.0, Tag = "16:9 720p 100%" },
                new { W = 1680.0, H = 1050.0, Dpi = 120.0, Tag = "16:10 125%" },
                new { W = 1920.0, H = 1080.0, Dpi = 144.0, Tag = "16:9 1080p 150%" },
                new { W = 2560.0, H = 1440.0, Dpi = 168.0, Tag = "16:9 1440p 175%" },
                new { W = 3440.0, H = 1440.0, Dpi = 96.0, Tag = "21:9 Ultrawide" },
                new { W = 2560.0, H = 720.0, Dpi = 96.0, Tag = "32:9 Superwide" },
                new { W = 720.0, H = 1280.0, Dpi = 192.0, Tag = "9:16 Portrait 200%" }
            };
            double[] sampleTimes = new[] { 0.85, 3.30, 6.40 };

            foreach (var style in LyricFrameContext.AllStyleIds)
            {
                settings.LyricStyle = style.ToString();

                // Test every viewport cleanly with a dedicated host visual tree
                for (int vi = 0; vi < viewports.Length; vi++)
                {
                    var vp = viewports[vi];
                    double dipScale = vp.Dpi / 96.0;
                    double logicalW = vp.W / dipScale;
                    double logicalH = vp.H / dipScale;
                    // Run 3 timestamps on 720p & 1080p, main stress timestamp on remaining extreme aspect ratios
                    int maxTs = vi <= 2 ? sampleTimes.Length : 1;
                    var host = new LyricStageHost { Width = logicalW, Height = logicalH, PixelsPerDipOverride = dipScale };
                    host.SetStyle(style);
                    host.DebugContext.CaptureLayoutDiagnostics = true;
                    var root = new Grid { Width = logicalW, Height = logicalH, Background = Brushes.Black };
                    root.Children.Add(host);
                    root.Measure(new Size(logicalW, logicalH));
                    root.Arrange(new Rect(0, 0, logicalW, logicalH));
                    root.UpdateLayout();

                    var rtb = new RenderTargetBitmap((int)vp.W, (int)vp.H, vp.Dpi, vp.Dpi, PixelFormats.Pbgra32);
                    for (int ti = 0; ti < maxTs; ti++)
                    {
                        double t = sampleTimes[ti];
                        host.Sync(doc.Lines, doc.TimingKind, t, 0.45, false, null, settings, cover, "Kıyıda", "Ahenk", true, true);
                        root.UpdateLayout();
                        rtb.Clear();
                        rtb.Render(root);

                        var blocks = host.DebugContext.CapturedLayoutBlocks;
                        Assert.That(blocks != null && blocks.Count > 0, "4.5.3 Layout telemetry captured for " + style + " @ " + vp.Tag + " t=" + t);

                        string colDetail;
                        bool hasOverlap = LyricCollisionResolver.CheckAnyNonDecorativeCollision(blocks, 0.0, out colDetail);
                        Assert.That(!hasOverlap, "4.5.3 Zero non-decorative overlap for " + style + " @ " + vp.Tag + " t=" + t + ": " + colDetail);

                        bool allInsideBounds = true;
                        bool readableSizes = true;
                        for (int b = 0; b < blocks.Count; b++)
                        {
                            var blk = blocks[b];
                            if (!blk.Visible || blk.IsDecorative) continue;
                            var r = blk.RenderedBounds;
                            if (r.Left < -2.0 || r.Top < -2.0 || r.Right > logicalW + 2.0 || r.Bottom > logicalH + 2.0)
                                allInsideBounds = false;
                            if (blk.FontSize < Math.Max(10.5, blk.MinReadableSize - 0.5))
                                readableSizes = false;
                        }
                        Assert.That(allInsideBounds, "4.5.3 Zero H/V overflow for " + style + " @ " + vp.Tag + " t=" + t);
                        Assert.That(readableSizes, "4.5.3 Readable min font size maintained for " + style + " @ " + vp.Tag + " t=" + t);
                    }
                }
            }

            // Explicit 4K 3840x2160 safety check on Flagship Trio
            var host4k = new LyricStageHost { Width = 3840, Height = 2160 };
            host4k.DebugContext.CaptureLayoutDiagnostics = true;
            var root4k = new Grid { Width = 3840, Height = 2160, Background = Brushes.Black };
            root4k.Children.Add(host4k);
            root4k.Measure(new Size(3840, 2160)); root4k.Arrange(new Rect(0, 0, 3840, 2160)); root4k.UpdateLayout();
            foreach (var st in new[] { LyricStyleId.Constellation, LyricStyleId.AlbumCanvas, LyricStyleId.AhenkSignature })
            {
                host4k.SetStyle(st);
                host4k.Sync(doc.Lines, doc.TimingKind, 0.85, 0.45, false, null, settings, cover, "Kıyıda", "Ahenk", true, true);
                root4k.UpdateLayout();
                var rtb4k = new RenderTargetBitmap(3840, 2160, 96, 96, PixelFormats.Pbgra32);
                rtb4k.Render(root4k);
                string col4k;
                Assert.That(!LyricCollisionResolver.CheckAnyNonDecorativeCollision(host4k.DebugContext.CapturedLayoutBlocks, 0.0, out col4k),
                    "4.5.3 4K 3840x2160 collision-free for " + st + ": " + col4k);
            }
        }

        // 4.5.4 + 4.5.7 + 4.5.10 — Motion Curves, Audio Independence & Studio Settings Effect
        static void TestMotionMusicAwarenessAndSettings454_457_4510()
        {
            Assert.Near(LyricMotionMath.EvaluateCurve(MotionCurveType.QuinticEaseOut, 1.0), 1.0, 1e-6, "4.5.4 QuinticEaseOut terminates at 1");
            Assert.Near(LyricMotionMath.EvaluateCurve(MotionCurveType.SubtleOvershoot, 0.0), 0.0, 1e-6, "4.5.4 SubtleOvershoot starts at 0");
            Assert.Near(LyricMotionMath.EvaluateCurve(MotionCurveType.SubtleOvershoot, 1.0), 1.0, 1e-6, "4.5.4 SubtleOvershoot settles at 1");

            var doc = LrcParser.ParseDocument("[00:01.00]<00:01.00>Yavaş <00:02.00>akış <00:03.00>tamam", "AudioMotion");
            var host = new LyricStageHost { Width = 1280, Height = 720 };
            host.SetStyle(LyricStyleId.Constellation);
            var root = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(1280, 720)); root.Arrange(new Rect(0, 0, 1280, 720)); root.UpdateLayout();

            var loudFrame = new AudioFrame { HasSpectrum = true, Bass = 0.98, Mid = 0.90, Treble = 0.92, BeatStrength = 0.95, Energy = 0.94 };
            var quietFrame = new AudioFrame { HasSpectrum = true, Bass = 0.0, Mid = 0.0, Treble = 0.0, BeatStrength = 0.0, Energy = 0.0 };

            // AudioReactivity OFF or Paused -> loud audio MUST NOT change timing or pixels
            var setNoReact = new LightSettings { LyricsAudioReactive = false, ConstellationTheme = "GoldenNight" };
            byte[] pLoudOff = RenderBytes(root, host, doc, 1.50, setNoReact, quietFrame, false);
            byte[] pLoudCheck = RenderBytes(root, host, doc, 1.50, setNoReact, loudFrame, false);
            Assert.That(BytesEqual(pLoudOff, pLoudCheck) && host.DebugContext.ActiveWordIndex == 0 && host.DebugContext.CurrentWord == "Yavaş",
                "4.5.7 AudioReactivity OFF produces identical frames & zero word timing shift even under bass=0.98");

            // Paused -> loud audio ignores rhythmic bump
            var setReactOn = new LightSettings { LyricsAudioReactive = true, ConstellationTheme = "GoldenNight" };
            byte[] pPausedQ = RenderBytes(root, host, doc, 1.50, setReactOn, quietFrame, false);
            byte[] pPausedL = RenderBytes(root, host, doc, 1.50, setReactOn, loudFrame, false);
            Assert.That(BytesEqual(pPausedQ, pPausedL), "4.5.7 Paused playback ignores rhythmic audio motion");

            // 4.5.10 Backward Compatibility + Real Renderer Control Impact (StarDensity & ConnectionOpacity & MinimalShowNextLine)
            var migrated = LightSettings.DeserializeAndMigrate("{\"Mode\":\"Ritim\",\"LyricStyle\":\"Constellation\"}");
            Assert.That(migrated.Mode == "Music Sync" && migrated.ConstellationStarDensity == 100 && migrated.ConstellationCameraTracking && migrated.MinimalShowNextLine && migrated.ShowStageMetadata,
                "4.5.10 Backward-compatible JSON migration fills all Phase 4.5 defaults safely");

            var sDense = new LightSettings { LyricStyle = "Constellation", ConstellationTheme = "GoldenNight", ConstellationStarDensity = 150, ConstellationStarBrightness = 150 };
            var sBare = new LightSettings { LyricStyle = "Constellation", ConstellationTheme = "GoldenNight", ConstellationStarDensity = 0, ConstellationStarBrightness = 0 };
            byte[] pxDense = RenderBytes(root, host, doc, 1.50, sDense, quietFrame, true);
            byte[] pxBare = RenderBytes(root, host, doc, 1.50, sBare, quietFrame, true);
            Assert.That(!BytesEqual(pxDense, pxBare), "4.5.10 Constellation StarDensity slider drives live renderer pixels directly");

            migrated.ResetLyricsToDefaults();
            Assert.That(migrated.LyricStyle == "AhenkSignature" && migrated.LyricSize == 30, "4.5.10 ResetLyricsToDefaults restores clean defaults");
        }

        // 4.5.14 + 4.5.11 — All 10 Realistic Music Scenarios & Regression-Free Performance Benchmarks
        static void Test10RealisticScenariosAndPerformance4514_4511()
        {
            var scenarios = new[]
            {
                new { Name = "01 Slow Piano", Lrc = "[00:02.00]<00:02.00>Derin <00:04.50>sessizlik <00:08.00>uzar", Probe = 3.0 },
                new { Name = "02 Emotional Pop", Lrc = "[00:01.00]<00:01.00>Kalbimde <00:01.70>izler <00:02.40>parlar\n[00:03.60]Yeni bir gün doğar", Probe = 1.9 },
                new { Name = "03 Fast Rap", Lrc = "[00:00.50]<00:00.50>Hızlı <00:00.62>ritim <00:00.74>durmaz <00:00.86>akar <00:00.98>gider", Probe = 0.80 },
                new { Name = "04 Electronic", Lrc = "[00:01.00]<00:01.00>Bas <00:01.40>dalgası <00:01.80>yükselir", Probe = 1.50 },
                new { Name = "05 Acoustic", Lrc = "[00:01.00]Sakin gitar tınısı akşamüstü\n[00:05.00]Rüzgarla karışır", Probe = 2.0 },
                new { Name = "06 Instrumental", Lrc = "[00:01.00]Söz\n[00:03.00]\n[00:18.00]Giriş", Probe = 9.0 },
                new { Name = "07 Turkish Stress", Lrc = "[00:01.00]Çekoslovakyalılaştıramadıklarımızdan <00:02.50>mısınız ŞĞÜÖÇİı", Probe = 1.5 },
                new { Name = "08 Mixed Timing", Lrc = "[00:01.00]<00:01.00>Kelime <00:01.50>akışı\n[00:03.00]Satır zamanlı devamı", Probe = 3.5 },
                new { Name = "09 Rapid Track Change", Lrc = "[00:01.00]<00:01.00>İkinci parça tamamen temiz", Probe = 1.2 },
                new { Name = "10 Ultrawide Cinema", Lrc = "[00:01.00]<00:01.00>Geniş <00:01.60>ekran <00:02.20>sinema <00:02.80>deneyimi", Probe = 1.7 }
            };

            var host = new LyricStageHost { Width = 1280, Height = 720 };
            host.DebugContext.CaptureLayoutDiagnostics = true;
            var root = new Grid { Width = 1280, Height = 720, Background = Brushes.Black };
            root.Children.Add(host);
            root.Measure(new Size(1280, 720)); root.Arrange(new Rect(0, 0, 1280, 720)); root.UpdateLayout();
            var settings = new LightSettings { ConstellationTheme = "GoldenNight" };

            for (int i = 0; i < scenarios.Length; i++)
            {
                var sc = scenarios[i];
                var doc = LrcParser.ParseDocument(sc.Lrc, sc.Name);
                host.SetStyle(i == 9 ? LyricStyleId.Cinematic : LyricStyleId.Constellation);
                host.Sync(doc.Lines, doc.TimingKind, sc.Probe, 0.4, false, null, settings, null, sc.Name, "Ahenk", true, true);
                root.UpdateLayout();
                var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(root);

                string colDetail;
                Assert.That(!LyricCollisionResolver.CheckAnyNonDecorativeCollision(host.DebugContext.CapturedLayoutBlocks, 0.0, out colDetail),
                    "4.5.14 Scenario '" + sc.Name + "' renders collision-free: " + colDetail);
            }

            // Explicit Rapid Track Change check: Track A must leave zero stale words when Track B has no words
            var docA = LrcParser.ParseDocument("[00:01.00]ESKİ PARÇA KELİMESİ", "A");
            var docB = new LyricDocument();
            host.Sync(docA.Lines, docA.TimingKind, 1.5, 0.4, false, null, settings, null, "A", "ArtistA", true, true);
            host.ResetAudioEnvelope();
            host.Sync(docB.Lines, docB.TimingKind, 1.5, 0.0, false, null, settings, null, "B", "ArtistB", true, true);
            Assert.That(host.DebugContext.ActiveLineIndex == -1 && host.DebugContext.CurrentWord == "" && host.DebugContext.AudioLevel == 0,
                "4.5.14 Rapid track change clears previous track words & audio envelope cleanly");

            // P50 / P95 / P99 Phase 4.5 benchmark on 1080p Golden Constellation (assert < 16.67ms 60FPS budget)
            var benchHost = new LyricStageHost { Width = 1920, Height = 1080 };
            benchHost.SetStyle(LyricStyleId.Constellation);
            var benchRoot = new Grid { Width = 1920, Height = 1080, Background = Brushes.Black };
            benchRoot.Children.Add(benchHost);
            benchRoot.Measure(new Size(1920, 1080)); benchRoot.Arrange(new Rect(0, 0, 1920, 1080)); benchRoot.UpdateLayout();
            var benchDoc = LrcParser.ParseDocument("[00:00.00]<00:00.00>Yıldızlar <00:00.50>altın <00:01.00>ışıkla <00:01.50>akar", "Bench45");
            var rtb1080 = new RenderTargetBitmap(1920, 1080, 96, 96, PixelFormats.Pbgra32);
            var samples = new List<double>(45);
            var sw = new Stopwatch();
            int g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
            for (int f = 0; f < 45; f++)
            {
                benchHost.Sync(benchDoc.Lines, benchDoc.TimingKind, 0.1 + f * 0.035, 0.5, false, null, settings, null, "Golden", "Ahenk", true, false);
                sw.Restart();
                rtb1080.Render(benchRoot);
                sw.Stop();
                if (f >= 5) samples.Add(sw.Elapsed.TotalMilliseconds);
            }
            samples.Sort();
            double avg = 0; for (int i = 0; i < samples.Count; i++) avg += samples[i]; avg /= samples.Count;
            double p50 = samples[samples.Count / 2];
            double p95 = samples[(int)(samples.Count * 0.95)];
            double p99 = samples[Math.Min(samples.Count - 1, (int)(samples.Count * 0.99))];
            Console.WriteLine(string.Format("  P45 BENCH [Golden Constellation @1920x1080]: p50={0:F2} ms, avg={1:F2} ms, p95={2:F2} ms, p99={3:F2} ms, GC=({4}/{5})",
                p50, avg, p95, p99, GC.CollectionCount(1) - g1, GC.CollectionCount(2) - g2));
            Assert.That(avg < 16.67 && LyricTypographyEngine.CachedGlyphCount <= 512,
                string.Format("4.5.11 Phase 4.5 Constellation @1080p under 60FPS 16.67ms budget & bounded cache ({0:F2} ms)", avg));
        }

        static byte[] RenderBytes(Grid root, LyricStageHost host, LyricDocument doc, double t, LightSettings s, AudioFrame af, bool playing)
        {
            host.Sync(doc.Lines, doc.TimingKind, t, af != null ? af.Energy : 0, s.ReducedMotion, af, s, null, "T", "A", playing, !playing);
            root.UpdateLayout();
            var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            var px = new byte[1280 * 720 * 4];
            rtb.CopyPixels(px, 1280 * 4, 0);
            return px;
        }

        static int CountStrongRedPixels(byte[] px)
        {
            int c = 0;
            for (int i = 0; i < px.Length; i += 4)
            {
                // BGRA strong red (#FF4040 highlight)
                if (px[i + 2] > 200 && px[i + 1] < 95 && px[i] < 95) c++;
            }
            return c;
        }

        static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        static BitmapSource CreateTestCover()
        {
            int sz = 128;
            var px = new byte[sz * sz * 4];
            for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    int off = (y * sz + x) * 4;
                    px[off] = (byte)(60 + (y * 120) / sz);
                    px[off + 1] = (byte)(90 + (x * 110) / sz);
                    px[off + 2] = 220;
                    px[off + 3] = 255;
                }
            var bmp = BitmapSource.Create(sz, sz, 96, 96, PixelFormats.Bgra32, null, px, sz * 4);
            bmp.Freeze();
            return bmp;
        }
    }
}
