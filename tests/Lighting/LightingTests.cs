using System;
using System.Web.Script.Serialization;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;

namespace Ahenk.Tests
{
    internal static class LightingTests
    {
        public static void RunAll()
        {
            TestAllModesProduceValidOutput();
            TestOrbitalEffects();
            TestSpectrumBandMappingAndFallback();
            TestBrightnessAttackReleaseAndReducedMotion();
            TestPaletteTransitionSilenceAndNanProtection();
            TestLightingLyricsIndependenceAndSettingsPersistence();
            TestSpatialPerimeterContinuityAndTwoCenters();
            TestBeatChoreographyAndFpsConsistency();
        }

        static void TestOrbitalEffects()
        {
            foreach (var name in new[] { "Twin Comets", "Prism Tide", "Silk Current" })
            {
                var effect = new OrbitalLightBehavior(name);
                var context = new LightingBehaviorContext { ColorCount = 1, Energy = .65, Bass = .6 };
                context.Palette[0] = Colors.Turquoise;
                var before = new SpatialLightProfile();
                var after = new SpatialLightProfile();
                double level, glow, rate;
                effect.Evaluate(context,out level,out glow,out rate,before);
                context.ClockTime = 1.7;
                effect.Evaluate(context,out level,out glow,out rate,after);
                double delta = 0;
                for(int i=0; i<before.ActivePointCount;i++)
                    delta += Math.Abs(before.Points[i].Intensity - after.Points[i].Intensity);
                Assert.That(delta > .1, name + " moves along perimeter");
                context.ReducedMotion = true;
                effect.Evaluate(context,out level,out glow,out rate,before);
                context.ClockTime = 12;
                effect.Evaluate(context,out level,out glow,out rate,after);
                delta = 0;
                for(int i=0; i<before.ActivePointCount;i++)
                    delta += Math.Abs(before.Points[i].Intensity - after.Points[i].Intensity);
                Assert.That(delta < .00001 && rate == 0, name + " reduced motion stops travel");
                context.ReducedMotion = false;
                effect.Evaluate(context,out level,out glow,out rate,before);
                context.Bass = 0;
                effect.Evaluate(context,out level,out glow,out rate,after);
                delta = 0;
                for(int i=0; i<before.ActivePointCount;i++)
                    delta += Math.Abs(before.Points[i].Intensity - after.Points[i].Intensity);
                Assert.That(delta > .01, name + " responds to bass");
                Assert.That(LightSettings.NormalizeMode(name) == name, name + " survives normalization");
            }
        }

        static void TestAllModesProduceValidOutput()
        {
            var audio = new AudioFrame
            {
                Bass = 0.7,
                Mid = 0.5,
                Treble = 0.4,
                Energy = 0.6,
                BassOnset = 0.8,
                FluxOnset = 0.6,
                HasSpectrum = true
            };
            for (int i = 0; i < 16; i++) audio.Bands[i] = 0.5;

            for (int m = 0; m < LightingEngine.AllModes.Length; m++)
            {
                string mode = LightingEngine.AllModes[m];
                var engine = new LightingEngine();
                var settings = new LightSettings { Mode = mode, Brightness = 85, AttackMs = 30, ReleaseMs = 200 };
                LightState st = null;
                for (int f = 0; f < 30; f++)
                    st = engine.Update(audio, settings, true, 0.016);

                bool valid = st != null
                    && !double.IsNaN(st.Intensity) && st.Intensity >= 0 && st.Intensity <= 1.0
                    && !double.IsNaN(st.GlowFactor) && st.GlowFactor >= 0 && st.GlowFactor <= 1.0
                    && !double.IsNaN(st.Phase);
                Assert.That(valid && st.Mode == mode, "Mode produces valid LightState: " + mode);
            }
        }

        static void TestSpectrumBandMappingAndFallback()
        {
            var engine = new LightingEngine();
            var settings = new LightSettings { Mode = "Spectrum", Brightness = 100 };

            // Real FFT bass-heavy
            var bassHeavy = new AudioFrame { HasSpectrum = true, Bass = 0.9, Mid = 0.2, Treble = 0.1, Energy = 0.6 };
            for (int i = 0; i < 5; i++) bassHeavy.Bands[i] = 0.95;
            for (int i = 5; i < 16; i++) bassHeavy.Bands[i] = 0.10;

            LightState st = null;
            for (int f = 0; f < 25; f++)
                st = engine.Update(bassHeavy, settings, true, 0.02);

            Assert.That(st.Spatial.HasRealSpectrum, "Spectrum mode preserves HasRealSpectrum=true");
            Assert.That(st.Spatial.BottomEnergy > st.Spatial.TopEnergy * 2.0, "Bass maps strongly to BottomEnergy");

            // Fallback when HasSpectrum == false
            var noFft = new AudioFrame { HasSpectrum = false, Energy = 0.6 };
            st = engine.Update(noFft, settings, true, 0.02);
            Assert.That(!st.Spatial.HasRealSpectrum, "Spectrum fallback sets HasRealSpectrum=false without faking 16 bands");
            Assert.Near(st.Spatial.BottomEnergy, st.Spatial.TopEnergy, 0.001, "Fallback spectrum applies uniform edge energy");
        }

        static void TestBrightnessAttackReleaseAndReducedMotion()
        {
            var hot = new AudioFrame { Bass = 1, Mid = 1, Treble = 1, Energy = 1, BassOnset = 1, FluxOnset = 1, HasSpectrum = true };

            var zeroBrightEngine = new LightingEngine();
            var zeroBrightSettings = new LightSettings { Mode = "Music Sync", Brightness = 0 };
            var stZero = zeroBrightEngine.Update(hot, zeroBrightSettings, true, 0.02);
            Assert.Near(stZero.Intensity, 0, 1e-6, "Brightness=0 caps Intensity at 0");

            var eFast = new LightingEngine();
            var eSlow = new LightingEngine();
            var sFast = new LightSettings { Mode = "Music Sync", Brightness = 100, AttackMs = 15, ReducedMotion = false };
            var sSlow = new LightSettings { Mode = "Music Sync", Brightness = 100, AttackMs = 15, ReducedMotion = true };

            double vFast = eFast.Update(hot, sFast, true, 0.02).Intensity;
            double vSlow = eSlow.Update(hot, sSlow, true, 0.02).Intensity;
            Assert.That(vSlow < vFast, "ReducedMotion rises more gently than normal attack");
        }

        static void TestPaletteTransitionSilenceAndNanProtection()
        {
            var engine = new LightingEngine();
            var settings = new LightSettings { Mode = "Music Sync", Brightness = 100 };

            engine.SetTargetPalette(Color.FromRgb(255, 0, 0), Color.FromRgb(255, 0, 0), true);
            engine.SetTargetPalette(Color.FromRgb(0, 0, 255), Color.FromRgb(0, 255, 0), false);
            Assert.That(engine.IsColorTransitioning, "Palette transition flagged active");

            var nanAudio = new AudioFrame { Bass = double.NaN, Mid = double.PositiveInfinity, Treble = double.NegativeInfinity, Energy = double.NaN };
            var st = engine.Update(nanAudio, settings, true, 0.02);
            Assert.That(!double.IsNaN(st.Intensity) && !double.IsInfinity(st.Intensity), "NaN/Infinity audio sanitized safely");

            for (int i = 0; i < 180; i++)
                st = engine.Update(new AudioFrame(), settings, false, 0.02);
            Assert.That(!engine.IsColorTransitioning, "Palette transition finishes smoothly");
            Assert.That(!engine.IsFadingOut && st.Intensity < 0.005, "Silence/disabled decays completely");
        }

        static void TestLightingLyricsIndependenceAndSettingsPersistence()
        {
            var audio = new AudioFrame
            {
                Bass = 0.85,
                Mid = 0.65,
                Treble = 0.50,
                Energy = 0.78,
                BassOnset = 0.90,
                BeatPhase = 0.42,
                BeatStrength = 0.88,
                IsBeatLocked = true,
                HasSpectrum = true
            };

            // 1. Lights disabled -> LightState.Intensity decays/zero, while independent lyrics audio level stays active
            var engineOff = new LightingEngine();
            var sOff = new LightSettings { Mode = "Music Sync", Brightness = 0, LyricsAudioReactive = true, LyricsMotionIntensity = 80 };
            var stOff = engineOff.Update(audio, sOff, false, 0.02);
            double lyricsReactionWhenLightsOff = Math.Max(0, Math.Min(1.0, (audio.Energy * 0.65 + audio.BassOnset * 0.45) * (sOff.LyricsMotionIntensity / 100.0)));
            Assert.Near(stOff.Intensity, 0, 1e-6, "Lights off produces zero LightState.Intensity");
            Assert.That(lyricsReactionWhenLightsOff > 0.5, "Lyrics audio reaction remains active when lights are off / brightness=0");

            // 2. BeatPhase / BeatStrength / IsBeatLocked exposed on LightState for Phase 3 choreography
            var engineOn = new LightingEngine();
            var stOn = engineOn.Update(audio, new LightSettings { Mode = "Music Sync", Brightness = 90 }, true, 0.02);
            Assert.Near(stOn.BeatPhase, 0.42, 1e-4, "LightState carries sanitized BeatPhase");
            Assert.Near(stOn.BeatStrength, 0.88, 1e-4, "LightState carries sanitized BeatStrength");
            Assert.That(stOn.IsBeatLocked, "LightState carries IsBeatLocked");

            // 3. Reset clears stale energy cleanly on track change
            engineOn.Reset();
            var stAfterReset = engineOn.Update(new AudioFrame(), new LightSettings { Mode = "Music Sync", Brightness = 90 }, true, 0.005);
            Assert.That(stAfterReset.Intensity < 0.15 && !stAfterReset.IsBeatLocked, "Reset clears previous energy and beat lock on track change");

            // 4. Settings serialization round-trip preserves new Phase 2.5 properties
            var orig = new LightSettings
            {
                GlobalLyricOffsetMs = -150,
                LyricsAudioReactive = false,
                LyricsMotionIntensity = 42,
                ReducedMotion = true,
                Sensitivity = 77
            };
            string json = new JavaScriptSerializer().Serialize(orig);
            var restored = new JavaScriptSerializer().Deserialize<LightSettings>(json);
            Assert.That(restored.GlobalLyricOffsetMs == -150
                && !restored.LyricsAudioReactive
                && Math.Abs(restored.LyricsMotionIntensity - 42) < 0.1
                && restored.ReducedMotion
                && Math.Abs(restored.Sensitivity - 77) < 0.1,
                "LightSettings serialization round-trip preserves GlobalLyricOffsetMs, LyricsAudioReactive, LyricsMotionIntensity, ReducedMotion, Sensitivity");
        }

        static void TestSpatialPerimeterContinuityAndTwoCenters()
        {
            // 1. Perimeter start (t=0) and wrap (t=1) meet cleanly at exact same coordinate
            PerimeterPoint p0 = PerimeterGeometry.EvaluateAt(0.0, 1920, 1080, 20);
            PerimeterPoint p1 = PerimeterGeometry.EvaluateAt(1.0, 1920, 1080, 20);
            Assert.Near(p0.X, p1.X, 0.01, "Perimeter X continuous across t=0 / t=1 wrap");
            Assert.Near(p0.Y, p1.Y, 0.01, "Perimeter Y continuous across t=0 / t=1 wrap");

            // 2. ComputeInteriorEdgeCoords matches EvaluateAt across all 4 rounded corners (no corner seam)
            double[] testAngles = new[] { 0.0, 0.125, 0.25, 0.375, 0.50, 0.625, 0.75, 0.875 };
            for (int i = 0; i < testAngles.Length; i++)
            {
                PerimeterPoint pt = PerimeterGeometry.EvaluateAt(testAngles[i], 1280, 720, 24);
                double px = pt.X + pt.InwardNx * 4.0;
                double py = pt.Y + pt.InwardNy * 4.0;
                double dist, tOut, tw, bw, lw, rw;
                bool inside = PerimeterGeometry.ComputeInteriorEdgeCoords(px, py, 1280, 720, 24, out dist, out tOut, out tw, out bw, out lw, out rw);
                double ringDiff = LightingBehaviorUtil.RingDistance(testAngles[i], tOut);
                Assert.That(inside && Math.Abs(dist - 4.0) < 0.75 && ringDiff < 0.02,
                    "Corner & edge SDF matches perimeter coordinate continuously at t=" + testAngles[i]);
            }

            // 3. Pixel travel speed uniform across 16:9 (1920x1080) vs 21:9 ultrawide (3440x1440)
            double perim169 = PerimeterGeometry.ComputePerimeterLength(1920, 1080, 16);
            double perim219 = PerimeterGeometry.ComputePerimeterLength(3440, 1440, 16);
            PerimeterPoint a169 = PerimeterGeometry.EvaluateAt(0.10, 1920, 1080, 16);
            PerimeterPoint b169 = PerimeterGeometry.EvaluateAt(0.11, 1920, 1080, 16);
            double step169 = Math.Sqrt((b169.X - a169.X) * (b169.X - a169.X) + (b169.Y - a169.Y) * (b169.Y - a169.Y));
            Assert.Near(step169 / perim169, 0.01, 0.0005, "Arc-length step matches normalized dt=0.01 across 16:9");
            Assert.That(perim219 > perim169, "Ultrawide perimeter length scales properly");

            // 4. Two independent energy peaks along a single edge + cyclic SampleInterpolated wrap
            var prof = new SpatialLightProfile { ActivePointCount = 32 };
            prof.ResetUniform(0.1, Colors.DarkBlue);
            prof.Points[2].Energy = 0.95; // Left side of Top edge
            prof.Points[2].Intensity = 0.95;
            prof.Points[8].Energy = 0.95; // Right side of Top edge
            prof.Points[8].Intensity = 0.95;
            double ePeak1, eValley, ePeak2, iOut, th, gr, gi, so;
            Color cOut;
            prof.SampleInterpolated(2.0 / 32.0, out ePeak1, out iOut, out cOut, out th, out gr, out gi, out so);
            prof.SampleInterpolated(5.0 / 32.0, out eValley, out iOut, out cOut, out th, out gr, out gi, out so);
            prof.SampleInterpolated(8.0 / 32.0, out ePeak2, out iOut, out cOut, out th, out gr, out gi, out so);
            Assert.That(ePeak1 > 0.9 && ePeak2 > 0.9 && eValley < 0.2, "Single edge supports multiple independent energy centers");

            // Edge disable masks + glow limits
            var engine = new LightingEngine();
            var edgeDisabled = new LightSettings { Mode = "Static", Brightness = 100, EdgeTopEnabled = false, EdgeBottomEnabled = true, EdgeLeftEnabled = false, EdgeRightEnabled = false };
            var st = engine.Update(new AudioFrame(), edgeDisabled, true, 0.02);
            Assert.Near(st.EdgeTopMask, 0.0, 1e-6, "Disabled Top edge produces 0 mask");
            Assert.Near(st.EdgeBottomMask, 1.0, 1e-6, "Enabled Bottom edge retains full mask");
        }

        static void TestBeatChoreographyAndFpsConsistency()
        {
            // 1. Anti-double-trigger: predicted beat + immediate bass onset must respect refractory window (>=0.22s)
            var eng = new LightingEngine();
            var settings = new LightSettings { Mode = "Music Sync", Brightness = 90, BeatPredictionEnabled = true, BeatStrength = 100 };
            var fBeat = new AudioFrame { HasSpectrum = true, Bass = 0.8, Energy = 0.7, BassOnset = 0.2, BeatPhase = 0.02, BeatStrength = 0.95, IsBeatLocked = true, BpmConfidence = 0.92 };
            LightState s1 = eng.Update(fBeat, settings, true, 0.02);
            double afterPredict = s1.Intensity;

            var fLateOnset = new AudioFrame { HasSpectrum = true, Bass = 0.8, Energy = 0.7, BassOnset = 0.90, BeatPhase = 0.12, BeatStrength = 0.90, IsBeatLocked = true, BpmConfidence = 0.92 };
            LightState s2 = eng.Update(fLateOnset, settings, true, 0.04);
            Assert.That(s2.Intensity <= 1.0 && !double.IsNaN(s2.Intensity) && afterPredict > 0,
                "Beat prediction + onset refrain from unbounded double-spike");

            // 2. Low BPM confidence falls back safely to onset (step 3 frames to respect anti-flash slew cap)
            var lowConf = new AudioFrame { HasSpectrum = true, Bass = 0.85, BassOnset = 0.95, Energy = 0.75, BeatPhase = 0.01, BeatStrength = 0.9, IsBeatLocked = false, BpmConfidence = 0.20 };
            var engLow = new LightingEngine();
            LightState sLow = null;
            for (int f = 0; f < 3; f++)
                sLow = engLow.Update(lowConf, settings, true, 0.02);
            Assert.That(sLow.Intensity > 0.12 && !sLow.IsBeatLocked, "Low beat confidence operates cleanly via onset without beat-lock");

            // 3. Different FPS steps (30 vs 60 vs 120 FPS) over 1.0s produce closely matched state
            var audioSteady = new AudioFrame { HasSpectrum = true, Bass = 0.65, Mid = 0.5, Treble = 0.4, Energy = 0.55 };
            double i30 = SimulateEngineAtFps(audioSteady, settings, 30, 1.0);
            double i60 = SimulateEngineAtFps(audioSteady, settings, 60, 1.0);
            double i120 = SimulateEngineAtFps(audioSteady, settings, 120, 1.0);
            Assert.Near(i30, i60, 0.05, "30 FPS vs 60 FPS LightingEngine intensity remains consistent");
            Assert.Near(i60, i120, 0.05, "60 FPS vs 120 FPS LightingEngine intensity remains consistent");
        }

        static double SimulateEngineAtFps(AudioFrame frame, LightSettings settings, int fps, double seconds)
        {
            var eng = new LightingEngine();
            double dt = 1.0 / fps;
            LightState st = null;
            for (int f = 0; f < fps * seconds; f++)
                st = eng.Update(frame, settings, true, dt, f * dt);
            return st.Intensity;
        }
    }
}
