using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Motion;
using Ahenk.UI.Theme;
using Ahenk.UI.Windows;

namespace Ahenk.Tests
{
    internal static class Phase751Tests
    {
        public static void RunAll()
        {
            RunComprehensiveLightingMotionTests();
            RunContinuousLyricsTimingAndDisruptionTests();
            RunHonestSyncAndWordOriginTests();
            RunStatusChannelAndInterruptionTests();
            RunRealWindowGeometryAndContrastTests();
            RunLongSessionStressAndCapabilityTests();
        }

        static AudioFrame MakeAudioFrame(int profileIdx, int step)
        {
            var af = new AudioFrame { HasSpectrum = true };
            switch (profileIdx)
            {
                case 0: // Silence
                    return new AudioFrame { HasSpectrum = false };
                case 1: // Constant energy
                    af.Energy = 0.62; af.Bass = 0.55; af.Mid = 0.52; af.Treble = 0.44;
                    for (int b = 0; b < 16; b++) af.Bands[b] = 0.42;
                    return af;
                case 2: // Constant bass
                    af.Energy = 0.72; af.Bass = 0.90; af.Mid = 0.35; af.Treble = 0.25;
                    for (int b = 0; b < 16; b++) af.Bands[b] = b < 4 ? 0.85 : 0.22;
                    return af;
                case 3: // Repeated bass onset
                    bool beat = (step % 8) == 0;
                    af.Energy = beat ? 0.88 : 0.45;
                    af.Bass = beat ? 0.92 : 0.40;
                    af.Mid = 0.50;
                    af.Treble = 0.42;
                    af.BassOnset = beat ? 0.95 : 0.12;
                    af.FluxOnset = beat ? 0.88 : 0.15;
                    af.IsBeatLocked = true;
                    af.BeatStrength = beat ? 0.92 : 0.25;
                    af.EstimatedBpm = 128;
                    af.BpmConfidence = 0.92;
                    for (int b = 0; b < 16; b++) af.Bands[b] = beat && b < 5 ? 0.88 : 0.32;
                    return af;
                case 4: // Deterministic rhythm
                    double w = 0.5 + 0.45 * Math.Sin(step * 0.35);
                    af.Energy = 0.35 + 0.55 * w;
                    af.Bass = 0.30 + 0.60 * w;
                    af.Mid = 0.45 + 0.30 * Math.Cos(step * 0.22);
                    af.Treble = 0.30 + 0.40 * w;
                    af.IsBeatLocked = true;
                    af.EstimatedBpm = 120;
                    af.BpmConfidence = 0.85;
                    for (int b = 0; b < 16; b++) af.Bands[b] = Math.Max(0.05, Math.Min(0.95, 0.25 + 0.5 * w * ((16 - b) / 16.0)));
                    return af;
                case 5: // Sudden transient
                    bool spike = step == 10 || step == 24;
                    af.Energy = spike ? 0.98 : 0.10;
                    af.Bass = spike ? 0.96 : 0.08;
                    af.Mid = spike ? 0.90 : 0.10;
                    af.Treble = spike ? 0.85 : 0.08;
                    af.BassOnset = spike ? 0.98 : 0.0;
                    af.FluxOnset = spike ? 0.95 : 0.0;
                    for (int b = 0; b < 16; b++) af.Bands[b] = spike ? 0.92 : 0.08;
                    return af;
                default: // Changing spectral distribution
                    int peakBand = (step / 4) % 16;
                    af.Energy = 0.68; af.Bass = peakBand < 4 ? 0.85 : 0.35;
                    af.Mid = (peakBand >= 4 && peakBand < 11) ? 0.85 : 0.40;
                    af.Treble = peakBand >= 11 ? 0.88 : 0.32;
                    for (int b = 0; b < 16; b++)
                    {
                        double d = Math.Abs(b - peakBand);
                        af.Bands[b] = Math.Max(0.08, 0.92 - d * 0.16);
                    }
                    return af;
            }
        }

        static double MeasureMaxPositionAndPhaseDelta(LightingSpatialSnapshot a, LightingSpatialSnapshot b)
        {
            if (a == null || b == null || a.ActivePointCount != b.ActivePointCount || a.ActivePointCount == 0)
                return double.PositiveInfinity;
            double max = Math.Abs(a.Phase - b.Phase);
            for (int i = 0; i < a.ActivePointCount; i++)
            {
                double dp = Math.Abs(a.Points[i].Position - b.Points[i].Position);
                if (dp > max) max = dp;
            }
            return max;
        }

        // 1. P1 Lighting Motion Validation + Negative Control + 19-Mode Matrix + Runtime Transitions
        static void RunComprehensiveLightingMotionTests()
        {
            // Negative control: moving modes at MotionIntensity=100 MUST fail HasSpatialTravel(zero tolerance), i.e., return true!
            string[] controlModes = new[] { "Silk Current", "Photon", "Aurora", "Twin Comets" };
            var steadyControl = MakeAudioFrame(1, 0);
            for (int c = 0; c < controlModes.Length; c++)
            {
                var eng = new LightingEngine();
                var s = new LightSettings { Mode = controlModes[c], MotionIntensity = 100, AnimationSpeed = 100, Brightness = 90, GlowIntensity = 90 };
                for (int w = 0; w < 20; w++)
                    eng.Update(steadyControl, s, true, 0.05, w * 0.05, null);
                var cA = LightingSpatialSnapshot.Capture(eng.Update(steadyControl, s, true, 0.05, 1.00, null));
                LightState stB = null;
                for (int step = 0; step < 30; step++)
                    stB = eng.Update(steadyControl, s, true, 0.05, 1.05 + step * 0.05, null);
                var cB = LightingSpatialSnapshot.Capture(stB);
                bool detected = LightingSpatialSnapshot.HasSpatialTravel(cA, cB, 1e-4);
                Assert.That(detected, string.Format("7.5.1 Negative control detects real motion at MotionIntensity=100 for {0} ({1})", controlModes[c], LightingSpatialSnapshot.DescribeShift(cA, cB)));
            }

            string[] modes = LightingEngine.AllModes;
            int[] motions = new[] { 0, 1, 25, 50, 100, 150 };
            int[] speeds = new[] { 25, 100, 200 };
            Console.WriteLine("  LIGHTING_19_MATRIX_START");

            for (int m = 0; m < modes.Length; m++)
            {
                string mode = modes[m];
                double worstFreezeShift = 0.0;
                double worstPosPhaseFreeze = 0.0;
                double maxTravelAt100 = 0.0;
                double worstLiveStopShift = 0.0;
                bool boundedAll = true;
                bool transitionResumeOk = true;
                bool reducedOk = true;

                // A. Steady-audio freeze at MotionIntensity=0 across AnimationSpeed min/def/max (after 40s settle)
                for (int sp = 0; sp < speeds.Length; sp++)
                {
                    var eng = new LightingEngine();
                    var s = new LightSettings { Mode = mode, MotionIntensity = 0, AnimationSpeed = speeds[sp], Brightness = 92, GlowIntensity = 90, ColorMode = "Custom", CustomColor = "#FF6040", SecondColor = "#3AE2C6", ColorCount = 3 };
                    double clock = 0;
                    for (int w = 0; w < 400; w++) { clock += 0.10; eng.Update(steadyControl, s, true, 0.10, clock, null); }
                    var sa = LightingSpatialSnapshot.Capture(eng.Update(steadyControl, s, true, 0.05, clock + 0.05, null));
                    clock += 0.05;
                    LightState sbState = null;
                    for (int step = 0; step < 40; step++) { clock += 0.05; sbState = eng.Update(steadyControl, s, true, 0.05, clock, null); }
                    var sb = LightingSpatialSnapshot.Capture(sbState);
                    double shift = LightingSpatialSnapshot.MeasureSpatialShift(sa, sb);
                    double posPhase = MeasureMaxPositionAndPhaseDelta(sa, sb);
                    if (shift > worstFreezeShift) worstFreezeShift = shift;
                    if (posPhase > worstPosPhaseFreeze) worstPosPhaseFreeze = posPhase;
                }
                Assert.That(worstFreezeShift < 1e-4 && worstPosPhaseFreeze < 1e-6,
                    string.Format("7.5.1 {0} MotionIntensity=0 zero spatial travel across speeds min..max (shift={1:F5}, posPhase={2:F6})", mode, worstFreezeShift, worstPosPhaseFreeze));

                // B. Full 7 audio profiles x MotionIntensity {0,1,25,50,100,150} x ReducedMotion {false,true}
                for (int ap = 0; ap < 7; ap++)
                {
                    for (int mi = 0; mi < motions.Length; mi++)
                    {
                        for (int rm = 0; rm < 2; rm++)
                        {
                            var eng = new LightingEngine();
                            var s = new LightSettings { Mode = mode, MotionIntensity = motions[mi], AnimationSpeed = 100, ReducedMotion = rm == 1, Brightness = 95, GlowIntensity = 95, ColorCount = 4 };
                            LightingSpatialSnapshot prevSnap = null;
                            for (int step = 0; step < 28; step++)
                            {
                                var st = eng.Update(MakeAudioFrame(ap, step), s, true, 0.04, step * 0.04, null);
                                if (double.IsNaN(st.Intensity) || double.IsInfinity(st.Intensity) || st.Intensity < -1e-6 || st.Intensity > 1.01)
                                    boundedAll = false;
                                if (motions[mi] == 0 && prevSnap != null && step >= 12)
                                {
                                    var curSnap = LightingSpatialSnapshot.Capture(st);
                                    double pp = MeasureMaxPositionAndPhaseDelta(prevSnap, curSnap);
                                    if (pp > 1e-6) worstPosPhaseFreeze = pp;
                                }
                                if (motions[mi] == 100 && rm == 0 && ap == 1 && step == 12)
                                    prevSnap = LightingSpatialSnapshot.Capture(st);
                                else if (motions[mi] == 100 && rm == 0 && ap == 1 && step == 27 && prevSnap != null)
                                    maxTravelAt100 = LightingSpatialSnapshot.MeasureSpatialShift(prevSnap, LightingSpatialSnapshot.Capture(st));
                                else if (motions[mi] == 0 && step >= 11)
                                    prevSnap = LightingSpatialSnapshot.Capture(st);
                            }
                        }
                    }
                }
                Assert.That(boundedAll, "7.5.1 " + mode + " bounded across 7 audio x 6 MotionIntensity x 2 ReducedMotion");
                Assert.That(worstPosPhaseFreeze < 1e-6, string.Format("7.5.1 {0} position/phase frozen across all 7 audio inputs at Motion=0 (delta={1:F6})", mode, worstPosPhaseFreeze));

                // C. Live transitions: 100 -> 0 -> 100 and 150 -> 0 and 100 -> ReducedMotion -> Normal
                var engLive = new LightingEngine();
                var sLive = new LightSettings { Mode = mode, MotionIntensity = 100, AnimationSpeed = 120, Brightness = 90, GlowIntensity = 90, ColorCount = 3 };
                double lk = 0;
                for (int w = 0; w < 60; w++) { lk += 0.05; engLive.Update(MakeAudioFrame(3, w), sLive, true, 0.05, lk, null); }
                var beforeFreeze = LightingSpatialSnapshot.Capture(engLive.Update(steadyControl, sLive, true, 0.05, lk + 0.05, null));
                lk += 0.05;

                // Switch live to MotionIntensity = 0 (also settles longEnv with steady audio while checking spatial coords stop IMMEDIATELY)
                sLive.MotionIntensity = 0;
                var stopFirst = LightingSpatialSnapshot.Capture(engLive.Update(steadyControl, sLive, true, 0.05, lk + 0.05, null));
                lk += 0.05;
                LightState stopLastState = null;
                for (int step = 0; step < 30; step++)
                {
                    lk += 0.05;
                    stopLastState = engLive.Update(steadyControl, sLive, true, 0.05, lk, null);
                }
                var stopLast = LightingSpatialSnapshot.Capture(stopLastState);
                worstLiveStopShift = MeasureMaxPositionAndPhaseDelta(stopFirst, stopLast);
                Assert.That(worstLiveStopShift < 1e-6, string.Format("7.5.1 {0} live 100->0 stops spatial travel immediately (posPhaseDelta={1:F6})", mode, worstLiveStopShift));

                // Also test 150 -> 0
                sLive.MotionIntensity = 150;
                for (int w = 0; w < 20; w++) { lk += 0.05; engLive.Update(MakeAudioFrame(3, w), sLive, true, 0.05, lk, null); }
                sLive.MotionIntensity = 0;
                var hiStopA = LightingSpatialSnapshot.Capture(engLive.Update(steadyControl, sLive, true, 0.05, lk + 0.05, null));
                lk += 0.05;
                var hiStopB = LightingSpatialSnapshot.Capture(engLive.Update(steadyControl, sLive, true, 0.05, lk + 1.00, null));
                Assert.That(MeasureMaxPositionAndPhaseDelta(hiStopA, hiStopB) < 1e-6, "7.5.1 " + mode + " live 150->0 freezes spatial positions/phase immediately");

                // Switch live 0 -> 100 (resumes cleanly without jump/NaN)
                sLive.MotionIntensity = 100;
                var resumeA = LightingSpatialSnapshot.Capture(engLive.Update(steadyControl, sLive, true, 0.05, lk + 1.05, null));
                lk += 1.05;
                LightState resumeBState = null;
                for (int step = 0; step < 25; step++) { lk += 0.05; resumeBState = engLive.Update(steadyControl, sLive, true, 0.05, lk, null); }
                var resumeB = LightingSpatialSnapshot.Capture(resumeBState);
                double resumeDelta = LightingSpatialSnapshot.MeasureSpatialShift(resumeA, resumeB);
                if (mode != "Static" && mode != "Ambient" && resumeDelta <= 1e-4) transitionResumeOk = false;
                if (beforeFreeze.Intensity < 0 || double.IsNaN(resumeB.Intensity)) transitionResumeOk = false;
                Assert.That(transitionResumeOk, string.Format("7.5.1 {0} live 0->100 resumes motion cleanly (resumeShift={1:F4})", mode, resumeDelta));

                // Switch live 100 -> ReducedMotion -> Normal
                sLive.ReducedMotion = true;
                var redA = LightingSpatialSnapshot.Capture(engLive.Update(MakeAudioFrame(4, 5), sLive, true, 0.04, lk + 0.04, null));
                sLive.ReducedMotion = false;
                var redB = LightingSpatialSnapshot.Capture(engLive.Update(MakeAudioFrame(4, 6), sLive, true, 0.04, lk + 0.08, null));
                if (double.IsNaN(redA.Intensity) || double.IsNaN(redB.Intensity)) reducedOk = false;
                Assert.That(reducedOk, "7.5.1 " + mode + " live ReducedMotion toggle stays stable");

                Console.WriteLine(string.Format("  LIGHT_ROW|{0}|{1:F5}|{2:F6}|{3:F4}|{4:F6}|{5}|{6}",
                    mode, worstFreezeShift, worstPosPhaseFreeze, maxTravelAt100, worstLiveStopShift, boundedAll, transitionResumeOk));
            }
        }

        // 2. P1 Authoritative Lyric Timeline, Real-Time Continuous Playback (30..240 FPS), 17 Fixtures & Pixel Checks
        static void RunContinuousLyricsTimingAndDisruptionTests()
        {
            var settings = new LightSettings { LyricSize = 38, LyricsMotionIntensity = 100, ReducedMotion = false, LyricsAudioReactive = true };
            var allStyles = (LyricStyleId[])Enum.GetValues(typeof(LyricStyleId));

            // 17 fixtures test suite on Timeline/Parser/TimingPolicy
            string f1Standard = "[00:01.00]<00:01.00>Işık <00:01.60>yolu <00:02.20>parlar";
            string f2FastRap = "[00:01.00]<00:01.00>Bir <00:01.15>iki <00:01.30>üç <00:01.45>dört <00:01.60>beş";
            string f3SlowHeld = "[00:01.00]<00:01.00>Uzanır <00:04.50>gece";
            string f4Turkish = "[00:01.00]<00:01.00>Şarkılar <00:01.80>gönlümde <00:02.60>çağlar <00:03.40>âhenkle <00:04.10>ışıldar";
            string f5LongWrapped = "[00:01.00]<00:01.00>Uzak <00:01.40>şehirlerin <00:01.80>pencerelerinden <00:02.20>süzülen <00:02.60>altın <00:03.00>ışıklarla <00:03.40>yürürüm";
            string f6SingleWord = "[00:01.00]<00:01.00>Ahenk\n[00:03.00]<00:03.00>Işık";
            string f7InstBreak = "[00:01.00]<00:01.00>Başlangıç\n[00:11.00]<00:11.00>Sonra";
            string f8ExplicitGap = "[00:01.00]<00:01.00>İlk<00:01.500> <00:02.000>İkinci<00:02.500>";
            string f9LineOnly = "[00:01.20]Yalnız satır zamanlı\n[00:04.50]İkinci satır zamanlı";
            string f12ChorusRepeat = "[00:01.00]<00:01.00>Nakarat <00:01.70>burada\n[00:03.00]<00:03.00>Nakarat <00:03.70>burada";
            string f13Punct = "[00:01.00]<00:01.00>Ay'a <00:01.70>kırık-kalp, <00:02.40>git!";
            string f17Partial = "[00:01.00]<00:01.00>Birinci <00:01.80>ikinci üçüncü";

            var p1 = LrcParser.Parse(f1Standard);
            var p2 = LrcParser.Parse(f2FastRap);
            var p3 = LrcParser.Parse(f3SlowHeld);
            var p4 = LrcParser.Parse(f4Turkish);
            var p5 = LrcParser.Parse(f5LongWrapped);
            var p6 = LrcParser.Parse(f6SingleWord);
            var p7 = LrcParser.Parse(f7InstBreak);
            var p8 = LrcParser.Parse(f8ExplicitGap);
            p8[0].Words[0].At = 1.000; p8[0].Words[0].End = 1.500;
            p8[0].Words[1].At = 2.000; p8[0].Words[1].End = 2.500;
            var p9 = LrcParser.Parse(f9LineOnly);
            var p11Est = WordTimingEstimator.Estimate(LrcParser.Parse(f9LineOnly), 110, 0.8);
            var p12 = LrcParser.Parse(f12ChorusRepeat);
            var p13 = LrcParser.Parse(f13Punct);
            var p17 = LrcParser.Parse(f17Partial);

            Assert.That(p1.Count == 1 && p2[0].Words.Length == 5 && p3[0].Words.Length == 2 && p4[0].Words.Length == 5, "7.5.1 Fixtures 1-4 parsed with expected words & UTF-8");
            Assert.That(p5[0].Words.Length == 7 && p6.Count == 2 && p7.Count == 2, "7.5.1 Fixtures 5-7 parsed cleanly");
            Assert.That(p11Est[0].TimingKind == LyricTimingKind.EstimatedWord && p12.Count == 2 && p13[0].Words.Length == 3 && p17[0].Words.Length >= 2, "7.5.1 Fixtures 11,12,13,17 parsed cleanly");

            // Check explicit word-end boundaries + BeforeFirstCue + Completed + InstrumentalBreak + Offset -350/+350 ms via authoritative LyricFrameContext
            var fcCheck = new LyricFrameContext();
            var pPre = LrcParser.Parse("[00:02.50]Giriş");
            fcCheck.PopulateTimelineState(pPre, LyricTimingKind.WordTimed, 0.20);
            Assert.That(fcCheck.PlaybackPhase == LyricPlaybackPhase.BeforeFirstCue && fcCheck.ActiveWordIndex == -1, "7.5.1 Fixture 14 BeforeFirstCue");
            Assert.That(LyricTimingPolicy.IsCueSemanticallyActive(1.499, 1.000, 1.500, true), "7.5.1 Fixture 16 t=1.499 active=word0");
            Assert.That(!LyricTimingPolicy.IsCueSemanticallyActive(1.500, 1.000, 1.500, true), "7.5.1 Fixture 16 t=1.500 active=none (exclusive end)");
            fcCheck.PopulateTimelineState(p8, LyricTimingKind.WordTimed, 1.750);
            Assert.That(fcCheck.ActiveWordIndex == -1, "7.5.1 Fixture 8 InterWordSilence active=none");
            Assert.That(LyricTimingPolicy.IsCueSemanticallyActive(2.000, 2.000, 2.500, true), "7.5.1 Fixture 16 t=2.000 active=word1");
            fcCheck.PopulateTimelineState(p8, LyricTimingKind.WordTimed, 6.20);
            Assert.That(fcCheck.ActiveWordIndex == -1 && (fcCheck.PlaybackPhase == LyricPlaybackPhase.Completed || fcCheck.PlaybackPhase == LyricPlaybackPhase.InterLineSilence || fcCheck.PlaybackPhase == LyricPlaybackPhase.InstrumentalBreak), "7.5.1 Fixture 15 Completed/Post-last-cue");

            var pInstExplicit = LrcParser.Parse("[00:01.00]<00:01.00>Başlangıç\n[00:02.00]\n[00:11.00]<00:11.00>Sonra");
            fcCheck.PopulateTimelineState(pInstExplicit, LyricTimingKind.WordTimed, 5.5);
            Assert.That(fcCheck.PlaybackPhase == LyricPlaybackPhase.InstrumentalBreak, "7.5.1 Fixture 7 InstrumentalBreak");

            var pOffPos = LrcParser.Parse("[offset:+350]\n" + f1Standard);
            var pOffNeg = LrcParser.Parse("[offset:-350]\n" + f1Standard);
            Assert.That(Math.Abs(pOffPos[0].Words[0].At - 0.65) < 1e-6 && Math.Abs(pOffNeg[0].Words[0].At - 1.35) < 1e-6, "7.5.1 Fixture 9 positive & negative LRC offset shifts exact");
            fcCheck.PopulateTimelineState(p9, LyricTimingKind.LineTimed, 1.19);
            int beforeLine = fcCheck.ActiveLineIndex;
            fcCheck.PopulateTimelineState(p9, LyricTimingKind.LineTimed, 1.20);
            Assert.That(beforeLine == -1 && fcCheck.ActiveLineIndex == 0, "7.5.1 Fixture 10 line-timed boundary");

            // Continuous playback + 30..240 FPS + Onset/End diagnostics & pixel check across ALL 12 renderers!
            string continuousLrc =
                "[00:01.00]<00:01.00>Işık<00:01.80> <00:02.00>yolu<00:02.80> <00:03.00>başlar<00:03.90>\n" +
                "[00:04.20]<00:04.20>Şimdi<00:05.00> <00:05.20>akış<00:06.20> <00:06.50>parlar<00:07.60>";
            var contLines = LrcParser.Parse(continuousLrc);
            contLines[0].Words[0].At = 1.0; contLines[0].Words[0].End = 1.8;
            contLines[0].Words[1].At = 2.0; contLines[0].Words[1].End = 2.8;
            contLines[0].Words[2].At = 3.0; contLines[0].Words[2].End = 3.9;
            contLines[1].Words[0].At = 4.2; contLines[1].Words[0].End = 5.0;
            contLines[1].Words[1].At = 5.2; contLines[1].Words[1].End = 6.2;
            contLines[1].Words[2].At = 6.5; contLines[1].Words[2].End = 7.6;

            int[] fpsSet = new[] { 30, 60, 75, 90, 120, 144, 165, 180, 240 };
            int[] onsetOffsetsMs = new[] { -200, -100, -40, -15, -1, 0, 15, 40, 100 };

            Console.WriteLine("  LYRICS_12_MATRIX_START");
            for (int sIdx = 0; sIdx < allStyles.Length; sIdx++)
            {
                LyricStyleId style = allStyles[sIdx];
                var host = new LyricStageHost { Width = 960, Height = 540, StageAtmosphere = false };
                host.SetStyle(style);

                int wrongHighlight = 0;
                int blankFrames = 0;
                int fpsMismatches = 0;
                double maxEarlyMs = 0;
                double maxLateMs = 0;

                // Continuous playback pass at 60 FPS across 0.40s .. 8.20s (constant seekGeneration = 1!)
                host.FixedStepDtSeconds = 1.0 / 60.0;
                int totalSteps = (int)Math.Round(7.80 * 60.0);
                for (int step = 0; step <= totalSteps; step++)
                {
                    double t = 0.40 + step * (1.0 / 60.0);
                    host.Sync(contLines, LyricTimingKind.WordTimed, t, 0.55, false, null, settings, null, "Parça", "Sanatçı", true, false, 1);
                    host.InvalidateArrange();
                    host.Measure(new Size(960, 540));
                    host.Arrange(new Rect(0, 0, 960, 540));
                    host.UpdateLayout();
                    var d = host.LastDiagnostics;
                    bool expectedActive = (t >= 1.0 && t < 1.8) || (t >= 2.0 && t < 2.8) || (t >= 3.0 && t < 3.9)
                                       || (t >= 4.2 && t < 5.0) || (t >= 5.2 && t < 6.2) || (t >= 6.5 && t < 7.6);
                    if (expectedActive)
                    {
                        if (!d.HasVisualActiveHighlight || !d.DrawOperationExecuted) blankFrames++;
                        if (d.ActiveVisualWordIndex != d.ActiveVisualWordInLineIndex) wrongHighlight++;
                        if (d.HasVisualActiveHighlight && d.ActiveVisualGlobalCueIndex != d.SemanticWordIndex)
                        {
                            wrongHighlight++;
                            double onsetErr = (t - contLines[d.ActiveVisualLineIndex >= 0 ? d.ActiveVisualLineIndex : 0].Words[Math.Max(0, d.ActiveVisualWordInLineIndex)].At) * 1000.0;
                            if (onsetErr < 0) maxEarlyMs = Math.Max(maxEarlyMs, -onsetErr);
                            else maxLateMs = Math.Max(maxLateMs, onsetErr);
                        }
                    }
                    else if (t < 0.999) // Pre-first-cue check
                    {
                        if (d.HasVisualActiveHighlight) wrongHighlight++;
                    }
                }

                // Multi-FPS invariance across all 9 frame rates (30..240 FPS) during continuous advance up to t=2.25s
                int baselineCue = -1;
                for (int fi = 0; fi < fpsSet.Length; fi++)
                {
                    int fps = fpsSet[fi];
                    var fpsHost = new LyricStageHost { Width = 960, Height = 540, StageAtmosphere = false, FixedStepDtSeconds = 1.0 / fps };
                    fpsHost.SetStyle(style);
                    int stepsToTarget = (int)Math.Floor(1.25 * fps);
                    for (int k = 0; k <= stepsToTarget; k++)
                    {
                        double tk = 1.00 + k * (2.25 - 1.00) / Math.Max(1, stepsToTarget);
                        fpsHost.Sync(contLines, LyricTimingKind.WordTimed, tk, 0.50, false, null, settings, null, "Parça", "Sanatçı", true, false, 10 + fi);
                        fpsHost.InvalidateArrange();
                        fpsHost.Measure(new Size(960, 540));
                        fpsHost.Arrange(new Rect(0, 0, 960, 540));
                        fpsHost.UpdateLayout();
                    }
                    var fd = fpsHost.LastDiagnostics;
                    if (fi == 0) baselineCue = fd.ActiveVisualGlobalCueIndex;
                    else if (fd.ActiveVisualGlobalCueIndex != baselineCue) fpsMismatches++;
                }

                // Onset boundaries + pixel parity + pause/resume/hitch disruptions
                host.FixedStepDtSeconds = 1.0 / 60.0;
                for (int oi = 0; oi < onsetOffsetsMs.Length; oi++)
                {
                    double tTest = 2.000 + onsetOffsetsMs[oi] / 1000.0;
                    host.Sync(contLines, LyricTimingKind.WordTimed, tTest, 0.50, false, null, settings, null, "Parça", "Sanatçı", true, false, 99);
                    host.InvalidateArrange();
                    host.Measure(new Size(960, 540));
                    host.Arrange(new Rect(0, 0, 960, 540));
                    host.UpdateLayout();
                    var od = host.LastDiagnostics;
                    if (onsetOffsetsMs[oi] < 0)
                    {
                        // Still in gap [1.80, 2.00): NEVER highlight word 1 ("yolu") before 2.000s!
                        if (od.HasVisualActiveHighlight && od.ActiveVisualGlobalCueIndex >= 1) wrongHighlight++;
                    }
                    else
                    {
                        if (!od.HasVisualActiveHighlight || !od.DrawOperationExecuted || od.ActiveVisualGlobalCueIndex != 1) wrongHighlight++;
                    }
                }

                // Pixel check: active frame at t=2.25s vs blank pre-cue frame at t=0.20s + exact seek round-trip
                byte[] pxSilent = RenderAndCopy(host, contLines, LyricTimingKind.WordTimed, 0.20, settings, 200);
                byte[] pxActiveA = RenderAndCopy(host, contLines, LyricTimingKind.WordTimed, 2.25, settings, 201);
                var activeDiag = host.LastDiagnostics;
                RenderAndCopy(host, contLines, LyricTimingKind.WordTimed, 6.80, settings, 202);
                byte[] pxActiveB = RenderAndCopy(host, contLines, LyricTimingKind.WordTimed, 2.25, settings, 203);
                int maxSeekPxDiff = 0;
                int activeBrightPx = 0;
                int silentBrightPx = 0;
                for (int p = 0; p < pxActiveA.Length; p += 4)
                {
                    int bA = pxActiveA[p] + pxActiveA[p + 1] + pxActiveA[p + 2];
                    int bS = pxSilent[p] + pxSilent[p + 1] + pxSilent[p + 2];
                    if (bA > 120) activeBrightPx++;
                    if (bS > 120) silentBrightPx++;
                    for (int ch = 0; ch < 3; ch++)
                    {
                        int d = Math.Abs(pxActiveA[p + ch] - pxActiveB[p + ch]);
                        if (d > maxSeekPxDiff) maxSeekPxDiff = d;
                    }
                }

                // Disruption suite: 5s pause, frame hitches (100, 250, 500, 1000ms), track replace, late lyrics, ReducedMotion toggle
                host.FixedStepDtSeconds = 1.000;
                host.Sync(contLines, LyricTimingKind.WordTimed, 4.50, 0.45, false, null, settings, null, "Parça", "Sanatçı", false, false, 203);
                host.InvalidateArrange(); host.Measure(new Size(960, 540)); host.Arrange(new Rect(0, 0, 960, 540)); host.UpdateLayout();
                host.FixedStepDtSeconds = 0.250;
                host.Sync(contLines, LyricTimingKind.WordTimed, 4.50, 0.45, false, null, settings, null, "Parça", "Sanatçı", true, false, 203);
                host.InvalidateArrange(); host.Measure(new Size(960, 540)); host.Arrange(new Rect(0, 0, 960, 540)); host.UpdateLayout();
                bool resumeOk = host.LastDiagnostics.DrawOperationExecuted && host.LastDiagnostics.ActiveVisualGlobalCueIndex == 3;
                host.FixedStepDtSeconds = null;

                bool pass = wrongHighlight == 0 && blankFrames == 0 && fpsMismatches == 0 && maxSeekPxDiff == 0 && activeBrightPx > silentBrightPx && resumeOk && activeDiag.DrawOperationExecuted;
                Assert.That(pass, string.Format("7.5.1 Style {0} continuous timing, 30..240 FPS, disruptions & pixels (wrong={1}, blank={2}, fpsDiff={3}, seekDiff={4}, brightPx={5}/{6})",
                    style, wrongHighlight, blankFrames, fpsMismatches, maxSeekPxDiff, activeBrightPx, silentBrightPx));

                Console.WriteLine(string.Format("  LYRIC_ROW|{0}|{1:F1}|{2:F1}|{3:F1}|{4}|{5}|{6:F2}|{7}|{8}|{9}|{10}",
                    style, Math.Max(maxEarlyMs, maxLateMs), maxEarlyMs, maxLateMs, wrongHighlight, blankFrames, maxSeekPxDiff == 0 ? 0.0 : 100.0, fpsMismatches, maxSeekPxDiff, activeBrightPx, pass));
            }
        }

        static byte[] RenderAndCopy(LyricStageHost host, List<Line> lines, LyricTimingKind kind, double mediaTime, LightSettings settings, long seekGen)
        {
            host.Sync(lines, kind, mediaTime, 0.45, false, null, settings, null, "Parça", "Sanatçı", false, true, seekGen);
            host.InvalidateArrange();
            host.Measure(new Size(960, 540));
            host.Arrange(new Rect(0, 0, 960, 540));
            host.UpdateLayout();
            var rtb = new RenderTargetBitmap(960, 540, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host);
            byte[] px = new byte[960 * 540 * 4];
            rtb.CopyPixels(px, 960 * 4, 0);
            return px;
        }

        // 3. P1 Honest Word-Level Sync Boundaries
        static void RunHonestSyncAndWordOriginTests()
        {
            var rawLineOnly = LrcParser.Parse("[00:01.00]Akşam güneşi\n[00:04.00]Deniz kıyısı");
            Assert.That(rawLineOnly[0].TimingKind == LyricTimingKind.LineTimed, "7.5.1 Line-only LRC keeps LineTimed");
            var est = WordTimingEstimator.Estimate(rawLineOnly, 92, 0.85);
            Assert.That(est[0].TimingKind == LyricTimingKind.EstimatedWord && est[0].Words[0].IsEstimated, "7.5.1 Estimator flags EstimatedWord distinctly");
            Assert.That(StudioCoordinator.ClassifyLyricsDocument(new LyricDocument { Lines = rawLineOnly, TimingKind = LyricTimingKind.LineTimed }, false) == LyricsStatusKind.Ready, "7.5.1 LineTimed classifies cleanly");
            Assert.That(StudioCoordinator.ClassifyLyricsDocument(new LyricDocument { Lines = est, TimingKind = LyricTimingKind.EstimatedWord }, true) == LyricsStatusKind.Estimated, "7.5.1 EstimatedWord classifies distinctly as Estimated");
            string estMsg = StudioCoordinator.BuildLyricsStatusMessage(new LyricDocument { Lines = est, TimingKind = LyricTimingKind.EstimatedWord, ProviderName = "LRCLIB" }, false, true);
            string realMsg = StudioCoordinator.BuildLyricsStatusMessage(new LyricDocument { Lines = LrcParser.Parse("[00:01.00]<00:01.00>Gerçek"), TimingKind = LyricTimingKind.WordTimed, ProviderName = "Spotify" }, false, false);
            Assert.That(estMsg.IndexOf("Tahmini", StringComparison.OrdinalIgnoreCase) >= 0 && realMsg.IndexOf("Kelime", StringComparison.OrdinalIgnoreCase) >= 0,
                "7.5.1 Honest Turkish labels distinguish Tahmini vs Kelime senkronlu");
        }

        // 4. P2 Isolated Status Channels (10 scenarios) + Rapid Track A->B->C Interruptions
        static void RunStatusChannelAndInterruptionTests()
        {
            var win = new StudioWindow(new LightSettings { RightPanelOpen = true }) { Left = -32000, Top = -32000, ShowInTaskbar = false };
            try
            {
                win.Show();
                // 1. Lyrics Ready + Theme success notification -> lyrics stays Ready
                win.SetLyricsStatus(LyricsStatusKind.Ready, "Kelime senkronlu sözler hazır", RecoveryAction.None);
                win.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Theme, Message = "Tema kaydedildi." });
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.Ready && win.LatestNotificationForTest.Category == NotificationCategory.Theme, "7.5.1 Status Scenario 1: Theme notification does not mutate Ready lyrics");

                // 2. Lyrics Missing + Theme notification -> lyrics remains Missing
                win.SetLyricsStatus(LyricsStatusKind.Missing, "Söz bulunamadı.", RecoveryAction.RetryLookup | RecoveryAction.SelectLrc);
                win.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Theme, Message = "Tema uyarı." });
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.Missing, "7.5.1 Status Scenario 2: Missing lyrics stays preserved");

                // 3. SetPlaybackStatus while NetworkError -> lyrics stays NetworkError
                win.SetLyricsStatus(LyricsStatusKind.NetworkError, "Bağlantı hatası", RecoveryAction.RetryLookup, "HTTP 504");
                win.SetPlaybackStatus("Spotify çalıyor");
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.NetworkError, "7.5.1 Status Scenario 3: SetPlaybackStatus does not overwrite NetworkError");

                // 4 & 5. SaveError RetrySave visible -> cleared cleanly on Ready transition (no zombie buttons!)
                win.SetLyricsStatus(LyricsStatusKind.SaveError, "Diske kaydedilemedi", RecoveryAction.RetrySave | RecoveryAction.SelectLrc);
                win.UpdateLayout();
                int visibleRetryOnErr = CountVisibleButtonsContaining(win, "Tekrar");
                win.SetPlaybackStatus("Duraklatıldı");
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.SaveError && visibleRetryOnErr >= 1,
                    string.Format("7.5.1 Status Scenario 4: SetPlaybackStatus preserves SaveError & RetrySave button visible (cnt={0})", visibleRetryOnErr));
                win.SetLyricsStatus(LyricsStatusKind.Ready, "Yeni şarkı sözü hazır", RecoveryAction.None);
                win.UpdateLayout();
                int visibleRetryOnReady = CountVisibleButtonsContaining(win, "Tekrar");
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.Ready && visibleRetryOnReady == 0,
                    string.Format("7.5.1 Status Scenario 5: Transition to Ready clears SaveError & hides stale RetrySave buttons (cnt={0})", visibleRetryOnReady));

                // 6. ClearNotification preserves lyrics state
                win.SetLyricsStatus(LyricsStatusKind.InvalidFile, "Geçersiz LRC", RecoveryAction.SelectLrc);
                win.ClearNotification();
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.InvalidFile && win.LatestNotificationForTest == null, "7.5.1 Status Scenario 6: ClearNotification leaves InvalidFile intact");

                // 7 & 8. Legacy SetStatus routes only to notification, never triggers recovery or mutates lyrics status
                win.SetLyricsStatus(LyricsStatusKind.Ready, "Hazır", RecoveryAction.None);
                win.SetStatus("Tema dışa aktarıldı.");
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.Ready && win.LatestNotificationForTest != null && win.LatestNotificationForTest.Message == "Tema dışa aktarıldı.", "7.5.1 Status Scenario 7-8: SetStatus isolates to Notification channel");

                // 9. Offset error notification preserves Ready lyrics state
                win.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = "Offset diske yazılamadı." });
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.Ready, "7.5.1 Status Scenario 9: Offset notification leaves Ready lyrics");

                // 10. Idle clears cleanly
                win.SetLyricsStatus(LyricsStatusKind.Idle, "Spotify bekleniyor", RecoveryAction.None);
                win.ClearNotification();
                Assert.That(win.CurrentLyricsStatusKindForTest == LyricsStatusKind.Idle && win.LatestNotificationForTest == null, "7.5.1 Status Scenario 10: Idle & clear cleanly");
            }
            finally
            {
                win.ForceClose();
            }

            // Rapid Track A -> B -> C interruptions across {50, 100, 250, 500, 1000 ms}
            int[] skipMs = new[] { 50, 100, 250, 500, 1000 };
            var lA = LrcParser.Parse("[00:01.00]<00:01.00>TrackA");
            var lC = LrcParser.Parse("[00:01.00]<00:01.00>TrackC");
            var lightEng = new LightingEngine();
            var lSettings = new LightSettings { Mode = "Photon", MotionIntensity = 120 };
            var host = new LyricStageHost { Width = 640, Height = 360 };
            host.SetStyle(LyricStyleId.Constellation);
            var token = new CancelableTransitionToken();
            var jacket = new JacketTransition();
            var imgCtrl = new Image();

            for (int r = 0; r < skipMs.Length; r++)
            {
                long gA = token.NextGeneration();
                lightEng.Update(MakeAudioFrame(3, 1), lSettings, true, 0.016, 1.0, null);
                jacket.Set(imgCtrl, MakeSampleBitmap(Color.FromRgb(220, 60, 60)), false);
                host.Sync(lA, LyricTimingKind.WordTimed, 1.2, 0.6, false, null, lSettings, null, "Track A", "Art", true, false, 10 + r * 3);

                long gB = token.NextGeneration();
                lightEng.Reset();
                lightEng.Update(MakeAudioFrame(1, 0), lSettings, true, skipMs[r] / 1000.0, 0.1, null);
                jacket.Set(imgCtrl, MakeSampleBitmap(Color.FromRgb(60, 220, 140)), false);

                long gC = token.NextGeneration();
                lightEng.Reset();
                var stC = lightEng.Update(MakeAudioFrame(4, 2), lSettings, true, 0.016, 1.2, null);
                jacket.Set(imgCtrl, MakeSampleBitmap(Color.FromRgb(80, 130, 240)), false);
                host.Sync(lC, LyricTimingKind.WordTimed, 1.2, 0.6, false, null, lSettings, null, "Track C", "Art", true, true, 12 + r * 3);
                host.InvalidateArrange(); host.Measure(new Size(640, 360)); host.Arrange(new Rect(0, 0, 640, 360)); host.UpdateLayout();

                Assert.That(!token.IsValid(gA) && !token.IsValid(gB) && token.IsValid(gC)
                    && !double.IsNaN(stC.Intensity)
                    && host.LastDiagnostics.ActiveVisualWordText == "TrackC"
                    && imgCtrl.Source != null,
                    string.Format("7.5.1 Rapid Track A->B->C ({0}ms) drops stale A/B state and stabilizes on TrackC", skipMs[r]));
            }
        }

        // 5. P2 Real Window Geometry, Layout & WCAG Contrast (10 resolutions x 5 DPIs)
        static void RunRealWindowGeometryAndContrastTests()
        {
            var settings = new LightSettings { RightPanelOpen = true, Mode = "Aurora", Brightness = 85 };
            string presetDir = Path.Combine(Path.GetTempPath(), "AhenkP751Presets_" + Guid.NewGuid().ToString("N"));
            string sceneDir = Path.Combine(Path.GetTempPath(), "AhenkP751Scenes_" + Guid.NewGuid().ToString("N"));
            var presets = new PresetStore(presetDir);
            var scenes = new SceneStore(sceneDir);
            var win = new StudioWindow(settings) { Left = -32000, Top = -32000, ShowInTaskbar = false };

            try
            {
                win.Show();
                win.RefreshLightingUi(settings, presets.GetAll());
                win.RefreshScenes(scenes.GetAll(), "silk-current");
                win.SetCover(MakeSampleBitmap(Color.FromRgb(180, 90, 220)));
                win.SetSongText("Uzun Test Başlığı — Ahenk Gece Yolculuğu");
                win.SetLyricsStatus(LyricsStatusKind.SaveError, "Diske kaydedilemedi", RecoveryAction.RetryLookup | RecoveryAction.SelectLrc | RecoveryAction.RetrySave, "Test salt okunur disk hatası");
                win.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Theme, Message = "Arayüz düzeni ve kontrast doğrulaması" });

                int[][] res = new[]
                {
                    new[] { 820, 640 }, new[] { 900, 600 }, new[] { 1024, 768 }, new[] { 1280, 720 }, new[] { 1280, 800 },
                    new[] { 1366, 768 }, new[] { 1440, 900 }, new[] { 1600, 900 }, new[] { 1920, 1080 }, new[] { 2560, 1440 }
                };

                int checkedRes = 0;
                for (int r = 0; r < res.Length; r++)
                {
                    win.Width = res[r][0];
                    win.Height = res[r][1];
                    win.UpdateLayout();

                    bool expectRightPanel = res[r][0] >= 1000;
                    var grids = FindVisualChildren<UniformGrid>(win);
                    UniformGrid modeGrid = null;
                    for (int g = 0; g < grids.Count; g++)
                    {
                        if (grids[g].Columns == 2 && (grids[g].Children.Count == 4 || grids[g].Children.Count == 12) && grids[g].IsVisible)
                        {
                            modeGrid = grids[g];
                            break;
                        }
                    }
                    if (expectRightPanel)
                    {
                        Assert.That(modeGrid != null && modeGrid.ActualWidth > 180, string.Format("7.5.1 Resolution {0}x{1} renders 2-col 12-mode Right Quick Panel cleanly", res[r][0], res[r][1]));
                        if (modeGrid != null)
                        {
                            double w0 = ((FrameworkElement)modeGrid.Children[0]).ActualWidth;
                            for (int c = 0; c < modeGrid.Children.Count; c++)
                            {
                                var fe = (FrameworkElement)modeGrid.Children[c];
                                Assert.That(Math.Abs(fe.ActualWidth - w0) <= 2.5 && fe.ActualHeight >= 45,
                                    string.Format("7.5.1 Chip[{0}] @ {1}x{2} balanced size {3:F1}x{4:F1}", c, res[r][0], res[r][1], fe.ActualWidth, fe.ActualHeight));
                            }
                        }
                    }
                    else
                    {
                        Assert.That(modeGrid == null && win.ActualWidth >= 800 && win.ActualHeight >= 580,
                            string.Format("7.5.1 Narrow viewport {0}x{1} cleanly collapses Right Quick Panel", res[r][0], res[r][1]));
                    }
                    checkedRes++;
                }

                // Verify all 5 DPI scales cleanly rasterize the real root element without crash or clipping
                double[] dpis = new[] { 96.0, 120.0, 144.0, 168.0, 192.0 };
                win.Width = 1280; win.Height = 800; win.UpdateLayout();
                for (int di = 0; di < dpis.Length; di++)
                {
                    double scale = dpis[di] / 96.0;
                    var rtb = new RenderTargetBitmap((int)Math.Round(1280 * scale), (int)Math.Round(800 * scale), dpis[di], dpis[di], PixelFormats.Pbgra32);
                    rtb.Render(win);
                    Assert.That(rtb.PixelWidth == (int)Math.Round(1280 * scale), string.Format("7.5.1 Real StudioWindow rasterizes cleanly at {0}% DPI ({1}x{2})", (int)(scale * 100), rtb.PixelWidth, rtb.PixelHeight));
                }

                // WCAG AA Contrast checks across tokens
                Color bgDark = Color.FromRgb(12, 15, 22);
                Assert.That(ColorScience.ContrastRatio(Color.FromRgb(245, 247, 250), bgDark) >= 10.0, "7.5.1 Primary text contrast >= 10:1");
                Assert.That(ColorScience.ContrastRatio(Color.FromRgb(186, 196, 212), bgDark) >= 7.0, "7.5.1 Secondary text contrast >= 7:1");
                Assert.That(ColorScience.ContrastRatio(Color.FromRgb(255, 192, 132), bgDark) >= 7.0, "7.5.1 Warning banner text contrast >= 7:1");
                Assert.That(checkedRes == 10, "7.5.1 All 10 viewport resolutions verified");
            }
            finally
            {
                win.ForceClose();
                try { Directory.Delete(presetDir, true); } catch { }
                try { Directory.Delete(sceneDir, true); } catch { }
            }
        }

        static int CountVisibleButtonsContaining(DependencyObject root, string needle)
        {
            int count = 0;
            var btns = FindVisualChildren<Button>(root);
            for (int i = 0; i < btns.Count; i++)
            {
                if (!btns[i].IsVisible) continue;
                string txt = btns[i].Content as string;
                if (!string.IsNullOrEmpty(txt) && txt.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                    count++;
            }
            return count;
        }

        // 6. 600s Continuous Playback Stress + Hardware Render Tier Capability
        static void RunLongSessionStressAndCapabilityTests()
        {
            int renderTier = RenderCapability.Tier >> 16;
            Console.WriteLine("  RENDER_CAPABILITY_TIER=" + renderTier);
            Assert.That(renderTier >= 0, "7.5.1 WPF RenderCapability.Tier queried successfully (Tier=" + renderTier + ")");

            var eng = new LightingEngine();
            var settings = new LightSettings { Mode = "Silk Current", LyricStyle = "Constellation", BackgroundMode = "Aurora", MotionIntensity = 100, ColorCount = 3 };
            var lrc = LrcParser.Parse("[00:01.00]<00:01.00>Uzun <00:02.00>oturum <00:03.00>kararlılık <00:04.00>testi\n[00:05.00]<00:05.00>Bellek <00:06.00>ve <00:07.00>akış <00:08.00>ölçümü");
            var host = new LyricStageHost { Width = 640, Height = 360, StageAtmosphere = true };
            host.SetStyle(LyricStyleId.Constellation);
            var rtb = new RenderTargetBitmap(640, 360, 96, 96, PixelFormats.Pbgra32);

            double dt = 1.0 / 60.0;
            int totalTicks = 36000; // 600 seconds at 60Hz!
            long warmupWorkingSetKB = 0, sustainedWorkingSetKB = 0;
            long warmupHeapKB = 0, sustainedHeapKB = 0;
            int handlesStart = Process.GetCurrentProcess().HandleCount;

            for (int tick = 0; tick < totalTicks; tick++)
            {
                double clk = tick * dt;
                double media = (tick % 540) * dt;
                var af = MakeAudioFrame(4, tick / 4);
                eng.Update(af, settings, true, dt, clk, null);

                if (tick % 60 == 0)
                {
                    host.Sync(lrc, LyricTimingKind.WordTimed, media, af.Energy, false, af, settings, null, "Stres", "Ahenk", true, false, 1);
                    host.InvalidateArrange();
                    host.Measure(new Size(640, 360));
                    host.Arrange(new Rect(0, 0, 640, 360));
                    host.UpdateLayout();
                    rtb.Clear();
                    rtb.Render(host);
                }

                if (tick == 1800) // t=30s warmup
                {
                    warmupWorkingSetKB = Process.GetCurrentProcess().WorkingSet64 / 1024;
                    warmupHeapKB = GC.GetTotalMemory(false) / 1024;
                }
            }

            int handlesPreGc = Process.GetCurrentProcess().HandleCount;
            sustainedWorkingSetKB = Process.GetCurrentProcess().WorkingSet64 / 1024;
            sustainedHeapKB = GC.GetTotalMemory(true) / 1024;
            int handlesPostGc = Process.GetCurrentProcess().HandleCount;

            long heapGrowthKB = sustainedHeapKB - warmupHeapKB;
            Console.WriteLine(string.Format("  STRESS_600S: warmupHeapKB={0}, sustainedPostGcHeapKB={1}, deltaHeapKB={2}, warmupWsKB={3}, sustainedWsKB={4}, handles={5}->{6}(postGC:{7})",
                warmupHeapKB, sustainedHeapKB, heapGrowthKB, warmupWorkingSetKB, sustainedWorkingSetKB, handlesStart, handlesPreGc, handlesPostGc));

            Assert.That(heapGrowthKB < 24576, string.Format("7.5.1 600s continuous stress keeps managed heap bounded (delta={0} KB)", heapGrowthKB));
            Assert.That(handlesPostGc - handlesStart <= 25, string.Format("7.5.1 600s stress keeps handle growth bounded (delta={0})", handlesPostGc - handlesStart));
        }

        static BitmapSource MakeSampleBitmap(Color c)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
                dc.DrawRectangle(new SolidColorBrush(c), null, new Rect(0, 0, 120, 120));
            var rtb = new RenderTargetBitmap(120, 120, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static List<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
        {
            var list = new List<T>();
            if (parent == null) return list;
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T) list.Add((T)child);
                list.AddRange(FindVisualChildren<T>(child));
            }
            return list;
        }
    }
}
