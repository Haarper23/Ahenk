using System;
using System.Windows.Media;
using Ahenk.Domain;

namespace Ahenk.Services.Lighting
{
    internal static class LightingBehaviorUtil
    {
        public static double Sanitize01(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v) || v <= 0) return 0;
            return v >= 1.0 ? 1.0 : v;
        }

        public static double Clamp(double v, double min, double max)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return min;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        // Seamless cyclic palette lookup around u in [0,1) respecting user color count (1..5),
        // precomputed custom stop positions, weights, direction, and OKLab smoothness (zero allocations).
        public static Color SamplePalette(LightingBehaviorContext ctx, double u)
        {
            int count = Math.Max(1, Math.Min(5, ctx.ColorCount));
            if (count == 1) return ctx.Palette[0];

            double dirShift = (ctx.Settings != null ? ctx.Settings.GradientDirection : 0) / 360.0;
            double x = PerimeterGeometry.Wrap01(u + dirShift);
            double invPow = ctx.GradientCount == count ? ctx.GradientSmoothInvPower : (1.0 / (0.45 + 0.55 * (ctx.Settings != null ? Clamp(ctx.Settings.GradientSmoothness / 100.0, 0.05, 1.0) : 0.70)));

            if (ctx.Settings != null && ctx.Settings.CustomStopPositions)
                return SampleCustomStopsZeroAlloc(ctx, x, count, invPow);

            double sumW = ctx.GradientCount == count && ctx.GradientAutoTotalWeight > 0 ? ctx.GradientAutoTotalWeight : 0;
            if (sumW <= 0)
            {
                for (int i = 0; i < count; i++)
                    sumW += Math.Max(0.05, ctx.PaletteWeights[i]);
            }

            double pos = x * sumW;
            int idx0 = 0;
            double accum = 0;
            double span = 1.0;
            for (int i = 0; i < count; i++)
            {
                double w = Math.Max(0.05, ctx.PaletteWeights[i]);
                if (pos <= accum + w || i == count - 1)
                {
                    idx0 = i;
                    span = w;
                    break;
                }
                accum += w;
            }

            int idx1 = (idx0 + 1) % count;
            double localFrac = Clamp((pos - accum) / Math.Max(0.001, span), 0, 1);
            double curve = Math.Pow(localFrac, invPow);
            double t = curve * curve * (3.0 - 2.0 * curve);
            return ColorScience.LerpOklab(ctx.Palette[idx0], ctx.Palette[idx1], t);
        }

        static Color SampleCustomStopsZeroAlloc(LightingBehaviorContext ctx, double x, int count, double invPow)
        {
            // Fast path: LightingEngine precomputed & sorted arrays with zero allocations.
            if (ctx.GradientCustomStops && ctx.GradientCount == count)
            {
                double firstP = ctx.GradientSortedPos[0];
                double lastP = ctx.GradientSortedPos[count - 1];
                if (x < firstP)
                {
                    double wrapDist = (1.0 - lastP) + firstP;
                    double frac = wrapDist > 1e-4 ? Clamp((x + (1.0 - lastP)) / wrapDist, 0, 1) : 0;
                    return ColorScience.LerpOklab(ctx.GradientSortedColors[count - 1], ctx.GradientSortedColors[0], SmoothCurvePow(frac, invPow));
                }
                if (x >= lastP)
                {
                    double wrapDist = (1.0 - lastP) + firstP;
                    double frac = wrapDist > 1e-4 ? Clamp((x - lastP) / wrapDist, 0, 1) : 0;
                    return ColorScience.LerpOklab(ctx.GradientSortedColors[count - 1], ctx.GradientSortedColors[0], SmoothCurvePow(frac, invPow));
                }

                for (int k = 0; k < count - 1; k++)
                {
                    double p0 = ctx.GradientSortedPos[k];
                    double p1 = ctx.GradientSortedPos[k + 1];
                    if (x >= p0 && x <= p1)
                    {
                        double w0 = ctx.GradientSortedWeights[k];
                        double w1 = ctx.GradientSortedWeights[k + 1];
                        double frac = (p1 - p0) > 1e-4 ? Clamp((x - p0) / (p1 - p0), 0, 1) : 0;
                        double midBias = Clamp(w0 / (w0 + w1), 0.2, 0.8);
                        double biased = frac < 0.5 ? Math.Pow(frac, Math.Log(midBias) / Math.Log(0.5)) : frac;
                        return ColorScience.LerpOklab(ctx.GradientSortedColors[k], ctx.GradientSortedColors[k + 1], SmoothCurvePow(Clamp(biased, 0, 1), invPow));
                    }
                }
                return ctx.GradientSortedColors[0];
            }

            // Fallback when a behavior is invoked directly in unit tests without LightingEngine.Update
            ctx.GradientSortedPos[0] = ctx.Settings.Color1Position / 100.0;
            ctx.GradientSortedPos[1] = ctx.Settings.Color2Position / 100.0;
            ctx.GradientSortedPos[2] = ctx.Settings.Color3Position / 100.0;
            ctx.GradientSortedPos[3] = ctx.Settings.Color4Position / 100.0;
            ctx.GradientSortedPos[4] = ctx.Settings.Color5Position / 100.0;

            for (int i = 0; i < count; i++) ctx.GradientSortOrder[i] = i;
            for (int i = 0; i < count - 1; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    int oi = ctx.GradientSortOrder[i];
                    int oj = ctx.GradientSortOrder[j];
                    if (ctx.GradientSortedPos[oj] < ctx.GradientSortedPos[oi])
                    {
                        ctx.GradientSortOrder[i] = oj;
                        ctx.GradientSortOrder[j] = oi;
                    }
                }
            }

            int firstIdx = ctx.GradientSortOrder[0];
            int lastIdx = ctx.GradientSortOrder[count - 1];
            double fp = ctx.GradientSortedPos[firstIdx];
            double lp = ctx.GradientSortedPos[lastIdx];
            if (x < fp)
            {
                double wrapDist = (1.0 - lp) + fp;
                double frac = wrapDist > 1e-4 ? Clamp((x + (1.0 - lp)) / wrapDist, 0, 1) : 0;
                return ColorScience.LerpOklab(ctx.Palette[lastIdx], ctx.Palette[firstIdx], SmoothCurvePow(frac, invPow));
            }
            if (x >= lp)
            {
                double wrapDist = (1.0 - lp) + fp;
                double frac = wrapDist > 1e-4 ? Clamp((x - lp) / wrapDist, 0, 1) : 0;
                return ColorScience.LerpOklab(ctx.Palette[lastIdx], ctx.Palette[firstIdx], SmoothCurvePow(frac, invPow));
            }
            for (int k = 0; k < count - 1; k++)
            {
                int i0 = ctx.GradientSortOrder[k];
                int i1 = ctx.GradientSortOrder[k + 1];
                double p0 = ctx.GradientSortedPos[i0];
                double p1 = ctx.GradientSortedPos[i1];
                if (x >= p0 && x <= p1)
                {
                    double w0 = Math.Max(0.1, ctx.PaletteWeights[i0]);
                    double w1 = Math.Max(0.1, ctx.PaletteWeights[i1]);
                    double frac = (p1 - p0) > 1e-4 ? Clamp((x - p0) / (p1 - p0), 0, 1) : 0;
                    double midBias = Clamp(w0 / (w0 + w1), 0.2, 0.8);
                    double biased = frac < 0.5 ? Math.Pow(frac, Math.Log(midBias) / Math.Log(0.5)) : frac;
                    return ColorScience.LerpOklab(ctx.Palette[i0], ctx.Palette[i1], SmoothCurvePow(Clamp(biased, 0, 1), invPow));
                }
            }
            return ctx.Palette[firstIdx];
        }

        static double SmoothCurvePow(double frac, double invPow)
        {
            double curve = Math.Pow(frac, invPow);
            return curve * curve * (3.0 - 2.0 * curve);
        }

        public static double RingDistance(double a, double b)
        {
            double d = Math.Abs(PerimeterGeometry.Wrap01(a) - PerimeterGeometry.Wrap01(b));
            return d > 0.5 ? 1.0 - d : d;
        }
    }

    // 1. MUSIC SYNC: Flagship organic choreography — dual bass blooms, drifting mid river, treble glints, calm quiet regions.
    internal sealed class MusicSyncBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Music Sync"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double bassEnv, midEnv, trebleEnv;

        public void Reset()
        {
            bassEnv = midEnv = trebleEnv = 0;
        }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = ctx.Dt;
            bassEnv += (Math.Max(ctx.Bass, ctx.BeatAccent) - bassEnv) * (1.0 - Math.Exp(-dt / (ctx.ReducedMotion ? 0.16 : 0.055)));
            midEnv += (ctx.Mid - midEnv) * (1.0 - Math.Exp(-dt / (ctx.ReducedMotion ? 0.22 : 0.09)));
            trebleEnv += (ctx.Treble - trebleEnv) * (1.0 - Math.Exp(-dt / (ctx.ReducedMotion ? 0.18 : 0.045)));

            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.35 : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.35 : 1.0) * ctx.SpeedScale;
            double waveW = ctx.WaveWidthScale;
            double clk = ctx.HasMotionTime ? ctx.MotionTime : (ctx.ClockTime * speed * motion);
            double phaseT = (ctx.Phase / (Math.PI * 2.0)) * ctx.FlowDir;
            double ampScale = 0.65 + 0.35 * Math.Min(1.5, motion);

            field.Clear();

            // Center 0 & 1: Two strong bottom-flank bass blooms leaving center/sides breathable
            double posBassL = PerimeterGeometry.Wrap01(0.73 + 0.03 * Math.Sin(clk * 0.52));
            double posBassR = PerimeterGeometry.Wrap01(0.58 - 0.03 * Math.Sin(clk * 0.52));
            Color colBass = ColorScience.LerpOklab(LightingBehaviorUtil.SamplePalette(ctx, 0.05), ctx.Palette[0], 0.5);
            Color colAccent = ctx.ColorCount >= 2 ? ctx.Palette[1] : LightingBehaviorUtil.SamplePalette(ctx, 0.5);
            Color colTreble = ctx.ColorCount >= 3 ? ctx.Palette[2] : ColorScience.LerpOklab(colBass, colAccent, 0.5);

            double presence = Math.Min(1.0, Math.Max(ctx.Energy, Math.Max(bassEnv, midEnv)) / 0.10);

            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = posBassL,
                SpatialWidth = 0.085 * waveW * (1.0 + 0.35 * bassEnv),
                LocalIntensity = Math.Min(1.65, 0.08 + 0.28 * presence + 0.85 * bassEnv * ampScale + 0.28 * ctx.BeatAccent),
                LocalThickness = 0.85 + 0.95 * bassEnv,
                GlowRadius = 0.85 + 0.80 * bassEnv,
                ColorWeight = 1.2,
                Color = colBass
            };
            field.Centers[1] = new LightCenter
            {
                Active = true,
                Position = posBassR,
                SpatialWidth = 0.085 * waveW * (1.0 + 0.35 * bassEnv),
                LocalIntensity = Math.Min(1.65, 0.08 + 0.28 * presence + 0.85 * bassEnv * ampScale + 0.28 * ctx.BeatAccent),
                LocalThickness = 0.85 + 0.95 * bassEnv,
                GlowRadius = 0.85 + 0.80 * bassEnv,
                ColorWeight = 1.2,
                Color = LightingBehaviorUtil.SamplePalette(ctx, 0.35 + midEnv * 0.15)
            };

            // Center 2: Mid-range sweeping atmospheric pocket
            double posMid = PerimeterGeometry.Wrap01(0.16 + phaseT * 0.65);
            field.Centers[2] = new LightCenter
            {
                Active = true,
                Position = posMid,
                SpatialWidth = 0.13 * waveW,
                LocalIntensity = Math.Min(1.65, 0.06 + 0.20 * presence + 0.72 * midEnv * ampScale),
                LocalThickness = 0.78 + 0.45 * midEnv,
                GlowRadius = 0.80 + 0.55 * midEnv,
                ColorWeight = 1.0,
                Color = colAccent
            };

            // Center 3: High-frequency nimble shimmer peak
            double posHigh = PerimeterGeometry.Wrap01(0.32 - phaseT * 0.95);
            field.Centers[3] = new LightCenter
            {
                Active = true,
                Position = posHigh,
                SpatialWidth = 0.055 * waveW,
                LocalIntensity = Math.Min(1.65, 0.04 + 0.16 * presence + 0.78 * trebleEnv * ampScale),
                LocalThickness = 0.65 + 0.40 * trebleEnv,
                GlowRadius = 0.70 + 0.45 * trebleEnv,
                ColorWeight = 1.35,
                Color = colTreble
            };

            spatial.CoreWeight = 1.0;
            double quietFloor = 0.03 + 0.08 * presence + 0.08 * ctx.Energy;
            field.EvaluateToProfile(spatial, quietFloor, 1.55, colBass, ctx.GlowScale, ctx.Softness, phaseT);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.08 + 0.26 * presence + 0.34 * bassEnv + 0.22 * midEnv + 0.20 * ctx.BassOnset + 0.18 * ctx.BeatAccent);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.28 + 0.22 * presence + 0.34 * bassEnv + 0.18 * trebleEnv);
            phaseRate = (ctx.ReducedMotion ? 0.10 : 0.28 + 0.90 * ctx.Energy) * speed * motion;
        }
    }

    // 2. AMBIENT: Ultra-soft atmospheric bleed with very gentle low core intensity for distraction-free focus/reading.
    internal sealed class AmbientBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Ambient"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            bool reactive = ctx.Settings == null || ctx.Settings.AmbientAudioReactive;
            double e = reactive ? ctx.Energy * 0.25 : 0.0;
            double speed = ctx.SpeedScale * (ctx.ReducedMotion ? 0.28 : 0.60);
            double tMove = ctx.HasMotionTime ? (ctx.DirectionalMotionTime * 0.60) : (ctx.ClockTime * speed * ctx.MotionScale);
            double phaseT = PerimeterGeometry.Wrap01(tMove * 0.032);

            field.Clear();
            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = phaseT,
                SpatialWidth = 0.24,
                LocalIntensity = 0.68 + 0.22 * e,
                LocalThickness = 0.60,
                GlowRadius = 1.50,
                ColorWeight = 1.0,
                Color = LightingBehaviorUtil.SamplePalette(ctx, phaseT),
                ProfileShape = 1
            };
            field.Centers[1] = new LightCenter
            {
                Active = true,
                Position = PerimeterGeometry.Wrap01(phaseT + 0.50),
                SpatialWidth = 0.26,
                LocalIntensity = 0.60 + 0.20 * e,
                LocalThickness = 0.58,
                GlowRadius = 1.60,
                ColorWeight = 1.0,
                Color = LightingBehaviorUtil.SamplePalette(ctx, phaseT + 0.50),
                ProfileShape = 1
            };

            spatial.CoreWeight = 0.22; // Very low core line; pure soft atmosphere
            field.EvaluateToProfile(spatial, 0.22, 1.25, ctx.Palette[0], ctx.GlowScale * 0.90, Math.Max(0.82, ctx.Softness), phaseT);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.42 + 0.14 * e);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.72 + 0.16 * e);
            phaseRate = 0.12 * speed * ctx.MotionScale;
        }
    }

    // 3. AURORA: 5 independent multi-curtain northern lights gliding in opposing directions across deep dark night gaps.
    internal sealed class AuroraBehavior : ILightingBehavior
    {
        static readonly double[] basePos = { .12, .44, .68, .87, .29 };
        static readonly double[] vels = { .068, -.049, .041, -.077, .029 };
        static readonly double[] widths = { .085, .135, .068, .110, .165 };
        static readonly double[] depths = { 1.45, 1.85, .95, 1.55, 1.20 };
        static readonly double[] ticks = { .72, .53, .91, .64, .41 };
        public string ModeName { get { return "Aurora"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double speed = (ctx.ReducedMotion ? 0.28 : 1.0) * ctx.SpeedScale;
            double motion = (ctx.ReducedMotion ? 0.35 : 1.0) * ctx.MotionScale;
            double dir = ctx.FlowDir;
            double clk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion * dir);
            double waveW = ctx.WaveWidthScale;

            double react = 0.72 + 0.40 * (ctx.Mid * 0.6 + ctx.Treble * 0.4) * (0.55 + 0.45 * Math.Min(1.5, motion));
            field.Clear();

            // 5 counter-drifting organic curtains with deterministic non-repeating shimmer & varying widths

            for (int k = 0; k < 5; k++)
            {
                double shimmer = 0.65 + 0.35 * Math.Sin(clk * ticks[k] + k * 1.7) * Math.Cos(clk * (ticks[k] * 0.63) - k * 0.9);
                double wobble = 0.04 * Math.Sin(clk * (0.48 + k * 0.11) + k);
                double pos = PerimeterGeometry.Wrap01(basePos[k] + clk * vels[k] + wobble);
                double colU = PerimeterGeometry.Wrap01(k / 4.2 + clk * 0.015);
                Color curtainColor = LightingBehaviorUtil.SamplePalette(ctx, colU);
                if (k == 2 && ctx.ColorCount >= 3) curtainColor = ctx.Palette[2];
                else if (k == 3 && ctx.ColorCount >= 4) curtainColor = ctx.Palette[3];

                field.Centers[k] = new LightCenter
                {
                    Active = true,
                    Position = pos,
                    SpatialWidth = widths[k] * waveW * (0.85 + 0.30 * Math.Sin(clk * 0.55 + k * 1.3)),
                    LocalIntensity = (0.52 + 0.68 * shimmer) * react,
                    LocalThickness = 0.62 + 0.72 * shimmer,
                    GlowRadius = depths[k] * (0.78 + 0.42 * shimmer),
                    ColorWeight = 1.15,
                    Color = curtainColor
                };
            }

            spatial.CoreWeight = 0.92;
            // Very dark floor (0.03) guarantees deep starry gaps contrasting against vivid drifting aurora curtains!
            field.EvaluateToProfile(spatial, 0.03, 1.35, ctx.Palette[0], ctx.GlowScale * 1.08, Math.Max(0.72, ctx.Softness), clk * 0.05);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.55 + 0.26 * ctx.Mid + 0.16 * ctx.Treble);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.78 + 0.18 * ctx.Mid);
            phaseRate = (ctx.ReducedMotion ? 0.12 : 0.45 + 0.75 * ctx.Mid) * speed * motion;
        }
    }

    // 4. BASS PULSE: High-contrast propagating asymmetric wave packets (bright wavefront + trailing wake) from configurable origins.
    internal sealed class BassPulseBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Bass Pulse"; } }

        struct WavePulse
        {
            public bool Active;
            public double Travel;
            public double Strength;
        }

        readonly WavePulse[] pulses = new WavePulse[4];
        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double cooldown;

        public void Reset()
        {
            for (int i = 0; i < pulses.Length; i++) pulses[i].Active = false;
            cooldown = 0;
        }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = ctx.Dt;
            double spreadUserScale = ctx.Settings != null ? LightingBehaviorUtil.Clamp(ctx.Settings.BassSpreadSpeed / 100.0, 0.3, 2.2) : 1.0;
            double speed = (ctx.ReducedMotion ? 0.40 : 1.0) * ctx.SpeedScale * spreadUserScale;
            cooldown = Math.Max(0, cooldown - dt);

            double triggerAmp = Math.Max(ctx.BassOnset, ctx.BeatAccent);
            if (cooldown <= 0 && (triggerAmp > 0.24 || (ctx.Bass > 0.32 && ctx.BassOnset > 0.14)) && ctx.MotionScale > 0.001)
            {
                int slot = 0;
                double maxTravel = -1;
                for (int i = 0; i < pulses.Length; i++)
                {
                    if (!pulses[i].Active) { slot = i; break; }
                    if (pulses[i].Travel > maxTravel) { maxTravel = pulses[i].Travel; slot = i; }
                }
                pulses[slot].Active = true;
                pulses[slot].Travel = 0.0;
                double launchAmp = Math.Max(triggerAmp, ctx.Bass * 0.72);
                pulses[slot].Strength = LightingBehaviorUtil.Clamp(launchAmp * (0.65 + 0.50 * ctx.MotionScale), 0.45, 1.35);
                cooldown = 0.17;
            }

            bool anyPulseActive = false;
            for (int i = 0; i < pulses.Length; i++)
            {
                if (!pulses[i].Active) continue;
                pulses[i].Travel += dt * (0.48 + 0.30 * ctx.Bass) * speed * ctx.MotionScale;
                if (ctx.MotionScale > 0.001)
                {
                    pulses[i].Strength *= Math.Exp(-dt / (ctx.ReducedMotion ? 0.55 : 0.72));
                    if (pulses[i].Travel > 0.58 || pulses[i].Strength < 0.03)
                        pulses[i].Active = false;
                }
                else
                {
                    // Zero-motion keeps active anchors stationary while modulating glow/brightness in place via triggerAmp
                    pulses[i].Strength = Math.Max(0.28, triggerAmp * 0.85);
                }
                if (pulses[i].Active) anyPulseActive = true;
            }

            if (ctx.MotionScale <= 0.001 && !anyPulseActive)
            {
                pulses[0].Active = true;
                pulses[0].Travel = 0.0;
                pulses[0].Strength = Math.Max(0.25, triggerAmp * 0.85);
                anyPulseActive = true;
            }

            string origin = ctx.Settings != null ? LightSettings.NormalizeBassOrigin(ctx.Settings.BassOrigin) : "BottomCenter";
            double sigma = 0.036 * ctx.WaveWidthScale;
            double presence = Math.Min(1.0, Math.Max(ctx.Energy, Math.Max(ctx.Bass, triggerAmp)) / 0.10);
            double quietBase = 0.02 + 0.05 * presence + 0.09 * ctx.Bass;

            field.Clear();
            int cIdx = 0;
            double globalBurst = 0;

            for (int p = 0; p < pulses.Length; p++)
            {
                if (!pulses[p].Active) continue;
                double tr = pulses[p].Travel;
                double str = pulses[p].Strength;

                if (origin == "FullPerimeter")
                {
                    globalBurst = Math.Max(globalBurst, str * Math.Exp(-tr * 1.8));
                    continue;
                }

                double o1 = 0.656; // exact 16:9 BottomCenter
                double o2 = 0.656;
                bool twoOrigins = false;
                if (origin == "BottomCorners") { o1 = 0.50; o2 = 0.81; twoOrigins = true; }
                else if (origin == "OppositeEdges") { o1 = 0.156; o2 = 0.656; twoOrigins = true; }

                Color targetWaveCol = ctx.ColorCount >= 3 ? ctx.Palette[2] : (ctx.ColorCount >= 2 ? ctx.Palette[1] : ctx.Palette[0]);
                Color headCol = ColorScience.LerpOklab(ctx.Palette[0], targetWaveCol, Math.Min(1.0, tr * 1.45));

                // Leading right/clockwise wavefront + mirrored counter-clockwise wavefront
                if (cIdx < LightFieldEvaluator.MaxCenters)
                {
                    field.Centers[cIdx++] = new LightCenter
                    {
                        Active = true,
                        Position = PerimeterGeometry.Wrap01(o1 + tr),
                        SpatialWidth = sigma,
                        LocalIntensity = str * 1.15,
                        LocalThickness = 0.90 + 1.30 * str,
                        GlowRadius = 0.85 + 1.05 * str,
                        ColorWeight = 1.2,
                        Color = headCol,
                        Direction = 1,
                        ProfileShape = 2 // AsymmetricWaveTail: crisp bright head + trailing fading tail
                    };
                }
                if (cIdx < LightFieldEvaluator.MaxCenters)
                {
                    field.Centers[cIdx++] = new LightCenter
                    {
                        Active = true,
                        Position = PerimeterGeometry.Wrap01(o1 - tr),
                        SpatialWidth = sigma,
                        LocalIntensity = str * 1.15,
                        LocalThickness = 0.90 + 1.30 * str,
                        GlowRadius = 0.85 + 1.05 * str,
                        ColorWeight = 1.2,
                        Color = headCol,
                        Direction = -1,
                        ProfileShape = 2
                    };
                }
                if (twoOrigins && cIdx + 1 < LightFieldEvaluator.MaxCenters)
                {
                    Color secCol = ctx.ColorCount >= 3 ? ctx.Palette[2] : headCol;
                    field.Centers[cIdx++] = new LightCenter
                    {
                        Active = true,
                        Position = PerimeterGeometry.Wrap01(o2 + tr),
                        SpatialWidth = sigma,
                        LocalIntensity = str * 1.05,
                        LocalThickness = 0.85 + 1.20 * str,
                        GlowRadius = 0.85 + 0.95 * str,
                        ColorWeight = 1.0,
                        Color = secCol,
                        Direction = 1,
                        ProfileShape = 2
                    };
                    field.Centers[cIdx++] = new LightCenter
                    {
                        Active = true,
                        Position = PerimeterGeometry.Wrap01(o2 - tr),
                        SpatialWidth = sigma,
                        LocalIntensity = str * 1.05,
                        LocalThickness = 0.85 + 1.20 * str,
                        GlowRadius = 0.85 + 0.95 * str,
                        ColorWeight = 1.0,
                        Color = secCol,
                        Direction = -1,
                        ProfileShape = 2
                    };
                }
            }

            if (!anyPulseActive && origin != "FullPerimeter")
            {
                field.Centers[cIdx++] = new LightCenter
                {
                    Active = true,
                    Position = origin == "BottomCorners" ? 0.50 : (origin == "OppositeEdges" ? 0.156 : 0.656),
                    SpatialWidth = sigma * 1.45,
                    LocalIntensity = 0.06 + 0.28 * presence + 0.65 * ctx.Bass,
                    LocalThickness = 0.80 + 0.55 * ctx.Bass,
                    GlowRadius = 0.90 + 0.55 * ctx.Bass,
                    ColorWeight = 1.1,
                    Color = ctx.Palette[0],
                    Direction = 1,
                    ProfileShape = 1
                };
            }

            spatial.CoreWeight = 1.12;
            double floorVal = Math.Min(0.95, quietBase + globalBurst * 0.72);
            field.EvaluateToProfile(spatial, floorVal, 1.70, ctx.Palette[0], ctx.GlowScale * 1.10, Math.Max(0.42, ctx.Softness * 0.85), triggerAmp);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.08 + 0.22 * presence + 0.42 * ctx.Bass + 0.36 * triggerAmp);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.28 + 0.20 * presence + 0.52 * Math.Max(ctx.Bass, triggerAmp));
            phaseRate = (ctx.ReducedMotion ? 0.05 : 0.24 + 0.65 * ctx.BassOnset) * speed * ctx.MotionScale;
        }
    }

    // 5. LIQUID FLOW: 4 viscous light blobs moving at different speeds, overtaking, merging & swelling around closed perimeter.
    internal sealed class LiquidFlowBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Liquid Flow"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double p1 = 0.05, p2 = 0.31, p3 = 0.62, p4 = 0.84;

        public void Reset() { p1 = 0.05; p2 = 0.31; p3 = 0.62; p4 = 0.84; }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double speed = (ctx.ReducedMotion ? 0.28 : 1.0) * ctx.SpeedScale;
            double motion = (ctx.ReducedMotion ? 0.42 : 1.0) * ctx.MotionScale;
            double boost = 0.55 + 1.15 * ctx.Energy + 0.65 * ctx.FluxOnset;
            double dir = ctx.FlowDir * motion;
            double ampScale = 0.72 + 0.28 * Math.Min(1.5, motion);

            // Distinct incommensurate velocities force blobs to coalesce, pass through & stretch organically
            p1 = PerimeterGeometry.Wrap01(p1 + ctx.Dt * 0.088 * boost * speed * dir);
            p2 = PerimeterGeometry.Wrap01(p2 + ctx.Dt * 0.044 * boost * speed * dir);
            p3 = PerimeterGeometry.Wrap01(p3 - ctx.Dt * 0.031 * boost * speed * dir);
            p4 = PerimeterGeometry.Wrap01(p4 + ctx.Dt * 0.118 * boost * speed * dir);

            double wBase = 0.115 * ctx.WaveWidthScale;
            double clk = ctx.HasMotionTime ? ctx.MotionTime : (ctx.ClockTime * speed * motion);

            Color c1 = ctx.Palette[0];
            Color c2 = ctx.ColorCount >= 2 ? ctx.Palette[1] : LightingBehaviorUtil.SamplePalette(ctx, 0.33);
            Color c3 = ctx.ColorCount >= 3 ? ctx.Palette[2] : LightingBehaviorUtil.SamplePalette(ctx, 0.66);
            Color c4 = ctx.ColorCount >= 4 ? ctx.Palette[3] : c2;

            field.Clear();
            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = p1,
                SpatialWidth = wBase * (0.90 + 0.30 * Math.Sin(clk * 0.7)),
                LocalIntensity = Math.Min(1.65, (0.72 + 0.35 * ctx.Energy) * ampScale),
                LocalThickness = 1.35 + 0.40 * ctx.Energy,
                GlowRadius = 1.30 + 0.35 * ctx.Energy,
                ColorWeight = 1.25,
                Color = c1,
                ProfileShape = 1
            };
            field.Centers[1] = new LightCenter
            {
                Active = true,
                Position = p2,
                SpatialWidth = wBase * (1.20 + 0.25 * Math.Cos(clk * 0.53)),
                LocalIntensity = Math.Min(1.65, (0.64 + 0.30 * ctx.Mid) * ampScale),
                LocalThickness = 1.15 + 0.30 * ctx.Mid,
                GlowRadius = 1.45,
                ColorWeight = 1.15,
                Color = c2,
                ProfileShape = 1
            };
            field.Centers[2] = new LightCenter
            {
                Active = true,
                Position = p3,
                SpatialWidth = wBase * 0.95,
                LocalIntensity = Math.Min(1.65, (0.58 + 0.28 * ctx.Bass) * ampScale),
                LocalThickness = 1.10 + 0.35 * ctx.Bass,
                GlowRadius = 1.25,
                ColorWeight = 1.10,
                Color = c3,
                ProfileShape = 0
            };
            field.Centers[3] = new LightCenter
            {
                Active = true,
                Position = p4,
                SpatialWidth = wBase * 0.75,
                LocalIntensity = Math.Min(1.65, (0.50 + 0.35 * ctx.Treble) * ampScale),
                LocalThickness = 0.95,
                GlowRadius = 1.05,
                ColorWeight = 1.00,
                Color = c4,
                ProfileShape = 0
            };

            spatial.CoreWeight = 0.95;
            field.EvaluateToProfile(spatial, 0.05, 1.50, c1, ctx.GlowScale, Math.Max(0.65, ctx.Softness), p1);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.36 + 0.34 * ctx.Energy + 0.22 * ctx.FluxOnset);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.62 + 0.32 * ctx.Energy);
            phaseRate = (ctx.ReducedMotion ? 0.20 : 0.65 + 1.55 * ctx.Energy) * speed * motion;
        }
    }

    // 6. SPECTRUM: Maps 16 real FFT bands continuously with distinct physical character per register (wide bass glow, crisp fine treble).
    internal sealed class SpectrumLightingBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Spectrum"; } }

        readonly double[] smoothed = new double[16];
        readonly double[] peaks = new double[16];

        public void Reset()
        {
            Array.Clear(smoothed, 0, smoothed.Length);
            Array.Clear(peaks, 0, peaks.Length);
        }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            var audio = ctx.Audio;
            bool reduced = ctx.ReducedMotion;
            bool hasFft = audio != null && audio.HasSpectrum;

            if (!hasFft || audio == null)
            {
                double e = audio != null ? SpatialLightProfile.Sanitize01(ctx.Energy) : 0;
                double presence = Math.Min(1.0, e / 0.10);
                double floorE = Math.Max(0.04 + 0.22 * presence, e);
                spatial.ResetUniform(floorE, ctx.Palette[0]);
                for (int i = 0; i < spatial.ActivePointCount; i++)
                {
                    double t = i / (double)spatial.ActivePointCount;
                    double wave = 0.78 + 0.22 * Math.Sin(t * Math.PI * 4.0 + ctx.Phase);
                    spatial.Points[i].Energy = SpatialLightProfile.Sanitize01(floorE * wave);
                    spatial.Points[i].Intensity = spatial.Points[i].Energy;
                    spatial.Points[i].Color = LightingBehaviorUtil.SamplePalette(ctx, t);
                    spatial.Points[i].GlowIntensity = ctx.GlowScale;
                    spatial.Points[i].Softness = ctx.Softness;
                }
                spatial.SyncEdgeSummaries();
                targetLevel = 0.08 + 0.26 * presence + 0.50 * e;
                targetGlow = 0.30 + 0.22 * presence + 0.35 * e;
                phaseRate = (reduced ? 0.08 : 0.25 + 0.40 * e) * ctx.MotionScale;
                return;
            }

            spatial.HasRealSpectrum = true;
            spatial.CoreWeight = 1.0;
            double dt = ctx.Dt;
            for (int i = 0; i < 16; i++)
            {
                double prev = i > 0 ? audio.Bands[i - 1] : audio.Bands[i];
                double curr = audio.Bands[i];
                double next = i < 15 ? audio.Bands[i + 1] : audio.Bands[i];
                double blended = prev * 0.14 + curr * 0.72 + next * 0.14;

                // Bass attacks/releases slightly weightier; treble responds faster and sharper
                double regFactor = i / 15.0;
                double attackTau = reduced ? 0.12 : (0.048 - 0.024 * regFactor);
                double releaseTau = reduced ? 0.30 : (0.20 - 0.08 * regFactor);
                double tau = blended > smoothed[i] ? attackTau : releaseTau;

                smoothed[i] += (blended - smoothed[i]) * (1.0 - Math.Exp(-dt / Math.Max(0.015, tau)));
                smoothed[i] = SpatialLightProfile.Sanitize01(smoothed[i]);

                if (smoothed[i] >= peaks[i]) peaks[i] = smoothed[i];
                else peaks[i] *= Math.Exp(-dt / 0.75);

                spatial.Bands[i] = smoothed[i];
            }

            string layout = ctx.Settings != null ? LightSettings.NormalizeSpectrumLayout(ctx.Settings.SpectrumLayout) : "Balanced";
            int n = spatial.ActivePointCount;

            for (int i = 0; i < n; i++)
            {
                double t = i / (double)n;
                double bandCoord;
                if (layout == "Balanced")
                {
                    // Exact 16:9 symmetry: Bottom Center (t=0.656) -> Bass (0), Sides -> Mids (5..10), Top Center (t=0.156) -> Treble (15)
                    double distFromBottom = LightingBehaviorUtil.RingDistance(t, 0.656) * 2.0;
                    bandCoord = distFromBottom * 15.0;
                }
                else if (layout == "Mirrored")
                {
                    double half = t <= 0.5 ? (t * 2.0) : ((1.0 - t) * 2.0);
                    bandCoord = half * 15.0;
                }
                else if (layout == "Circular")
                {
                    bandCoord = PerimeterGeometry.Wrap01(t + ctx.Phase / (Math.PI * 2.0) * 0.25) * 15.0;
                }
                else // BottomUp
                {
                    double dBot = LightingBehaviorUtil.RingDistance(t, 0.656) * 2.0;
                    bandCoord = Math.Pow(dBot, 0.85) * 15.0;
                }

                int b0 = Math.Max(0, Math.Min(15, (int)Math.Floor(bandCoord)));
                int b1 = Math.Min(15, b0 + 1);
                double frac = bandCoord - b0;
                double bandE = smoothed[b0] + (smoothed[b1] - smoothed[b0]) * frac;
                double peakE = peaks[b0] + (peaks[b1] - peaks[b0]) * frac;

                double normBand = bandCoord / 15.0;
                double bassBias = Math.Max(0.0, 1.0 - normBand * 1.4);
                double trebleBias = Math.Max(0.0, (normBand - 0.55) / 0.45);
                // Perceptual lift boosts real music visibility (e.g. Demo.wav) while keeping true silence (0) dark.
                double rawVal = bandE * 0.82 + peakE * 0.18;
                double localVal = rawVal > 0.0025 ? Math.Min(1.0, Math.Pow(rawVal, 0.58) * 1.24) : 0.0;
                double quietFloor = ctx.Energy > 0.008 ? 0.035 : 0.0;

                Color col = LightingBehaviorUtil.SamplePalette(ctx, normBand);
                double localGlowRad = 0.58 + localVal * (0.72 + 0.70 * bassBias - 0.20 * trebleBias);
                double localThick = 0.56 + localVal * (1.02 + 0.55 * bassBias - 0.22 * trebleBias);

                spatial.Points[i] = new LightControlPoint
                {
                    Position = t,
                    Energy = localVal,
                    Intensity = LightingBehaviorUtil.Clamp(quietFloor + 1.16 * localVal, 0, 1.25),
                    Color = col,
                    Thickness = Math.Max(0.45, localThick),
                    GlowRadius = Math.Max(0.48, localGlowRad),
                    GlowIntensity = ctx.GlowScale * (localVal > 0.003 ? (0.34 + 0.96 * localVal) : 0.05),
                    Softness = ctx.Softness * (1.05 - 0.25 * trebleBias),
                    MotionPhase = normBand
                };
            }

            spatial.SyncEdgeSummaries();
            targetLevel = ctx.Energy > 0.003 || spatial.BottomEnergy > 0.003 || spatial.TopEnergy > 0.003
                ? SpatialLightProfile.Sanitize01(0.22 + 0.40 * spatial.BottomEnergy + 0.28 * ((spatial.LeftEnergy + spatial.RightEnergy) * 0.5) + 0.24 * spatial.TopEnergy)
                : 0.0;
            targetGlow = SpatialLightProfile.Sanitize01(0.48 + 0.36 * spatial.TopEnergy + 0.26 * spatial.BottomEnergy);
            phaseRate = (reduced ? 0.10 : 0.28 + 0.95 * ctx.Energy) * ctx.MotionScale;
        }
    }

    // 7. BREATHING: Meditative inhale / crest / longer exhale with coupled core thickness + glow expansion.
    internal sealed class BreathingBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Breathing"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double cyclePos;

        public void Reset() { cyclePos = 0.0; }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double cycleSec = ctx.Settings != null ? LightingBehaviorUtil.Clamp(ctx.Settings.BreathingCycleSec, 2.5, 12.0) : 6.0;
            if (ctx.HasMotionTime)
            {
                double cycleRate = (ctx.MotionScale * (ctx.ReducedMotion ? 0.30 : 1.0) * ctx.SpeedScale) / cycleSec;
                cyclePos = (cyclePos + Math.Max(0.0, ctx.Dt) * cycleRate) % 1.0;
            }
            else
            {
                cyclePos = ctx.MotionScale <= 0.001 ? 0.22 : ((ctx.ClockTime * ctx.MotionScale) / cycleSec) % 1.0;
                if (ctx.MotionScale > 0.001 && ctx.Audio != null && ctx.Audio.IsBeatLocked && ctx.Audio.BpmConfidence >= 0.70 && !ctx.ReducedMotion)
                    cyclePos = (cyclePos * 0.85 + ctx.Audio.BeatPhase * 0.15) % 1.0;
            }

            // Asymmetric organic breathing curve: inhale 0..0.38, hold 0.38..0.48, slow exhale 0.48..1.0
            double breath;
            if (cyclePos < 0.38)
            {
                double u = cyclePos / 0.38;
                breath = u * u * (3.0 - 2.0 * u);
            }
            else if (cyclePos < 0.48)
            {
                breath = 1.0;
            }
            else
            {
                double u = (cyclePos - 0.48) / 0.52;
                double inv = 1.0 - u;
                breath = inv * inv * (3.0 - 2.0 * inv);
            }

            double val = 0.12 + 0.82 * breath + 0.06 * ctx.Energy;
            field.Clear();
            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = 0.156,
                SpatialWidth = 0.22 + 0.12 * breath,
                LocalIntensity = val * 1.05,
                LocalThickness = 0.62 + 0.68 * breath,
                GlowRadius = 0.65 + 0.85 * breath,
                ColorWeight = 1.0,
                Color = LightingBehaviorUtil.SamplePalette(ctx, cyclePos * 0.25),
                ProfileShape = 1
            };
            field.Centers[1] = new LightCenter
            {
                Active = true,
                Position = 0.656,
                SpatialWidth = 0.22 + 0.12 * breath,
                LocalIntensity = val * 1.05,
                LocalThickness = 0.62 + 0.68 * breath,
                GlowRadius = 0.65 + 0.85 * breath,
                ColorWeight = 1.0,
                Color = LightingBehaviorUtil.SamplePalette(ctx, 0.50 + cyclePos * 0.25),
                ProfileShape = 1
            };

            spatial.CoreWeight = 0.78;
            field.EvaluateToProfile(spatial, 0.06 + 0.12 * breath, 1.35, ctx.Palette[0], ctx.GlowScale * (0.55 + 0.55 * breath), Math.Max(0.72, ctx.Softness), cyclePos);

            targetLevel = LightingBehaviorUtil.Sanitize01(val);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.45 + 0.45 * breath);
            phaseRate = (ctx.ReducedMotion ? 0.04 : 0.10) * ctx.MotionScale;
        }
    }

    // 8. CINEMATIC: High-contrast theatrical light pools with deep shadow regions, dual-timescale builds & calm pullbacks.
    internal sealed class CinematicBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Cinematic"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double shortEnv, longEnv = 0.12;

        public void Reset()
        {
            shortEnv = 0;
            longEnv = 0.12;
        }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = ctx.Dt;
            shortEnv += (ctx.Energy - shortEnv) * (1.0 - Math.Exp(-dt / 0.26));
            longEnv += (ctx.Energy - longEnv) * (1.0 - Math.Exp(-dt / 3.80));

            double lift = LightingBehaviorUtil.Clamp((shortEnv - longEnv * 0.55) * 1.75, -0.06, 0.65);
            double compressedEnv = shortEnv > 0.004 ? Math.Pow(shortEnv, 0.58) : 0.0;
            double drama = ctx.Energy <= 0.0025 && shortEnv <= 0.0035
                ? 0.0
                : LightingBehaviorUtil.Clamp(0.32 + compressedEnv * 0.58 + lift * 0.42, 0.20, 1.0);
            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.25 : ctx.MotionScale;
            double clk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * ctx.SpeedScale * motion);
            double sweep = PerimeterGeometry.Wrap01(clk * 0.022);

            // Asymmetric dramatic spotlight pools leaving opposing perimeter borders dark (~0.025) while keeping real music luminous
            double poolA = PerimeterGeometry.Wrap01(0.41 + 0.06 * Math.Sin(clk * 0.28) + sweep * 0.4);
            double poolB = PerimeterGeometry.Wrap01(0.86 - 0.05 * Math.Cos(clk * 0.23) + sweep * 0.4);
            double poolClimax = PerimeterGeometry.Wrap01(0.16 + 0.08 * Math.Sin(clk * 0.35));

            Color warmMain = LightingBehaviorUtil.SamplePalette(ctx, sweep);
            Color deepCool = LightingBehaviorUtil.SamplePalette(ctx, 0.48 + sweep);
            Color accent = ctx.ColorCount >= 4 ? ctx.Palette[3] : (ctx.ColorCount >= 3 ? ctx.Palette[2] : deepCool);

            field.Clear();
            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = poolA,
                SpatialWidth = (0.068 + 0.032 * drama) * ctx.WaveWidthScale,
                LocalIntensity = drama <= 0.001 ? 0.0 : (0.42 + 0.96 * drama + 0.24 * ctx.BeatAccent),
                LocalThickness = 0.76 + 0.92 * drama,
                GlowRadius = 1.08 + 0.95 * drama,
                ColorWeight = 1.25,
                Color = warmMain
            };
            field.Centers[1] = new LightCenter
            {
                Active = true,
                Position = poolB,
                SpatialWidth = (0.064 + 0.030 * drama) * ctx.WaveWidthScale,
                LocalIntensity = drama <= 0.001 ? 0.0 : (0.34 + 0.86 * drama + 0.20 * ctx.BeatAccent),
                LocalThickness = 0.72 + 0.82 * drama,
                GlowRadius = 1.0 + 0.88 * drama,
                ColorWeight = 1.15,
                Color = deepCool
            };
            if (drama > 0.44)
            {
                field.Centers[2] = new LightCenter
                {
                    Active = true,
                    Position = poolClimax,
                    SpatialWidth = 0.054 * ctx.WaveWidthScale,
                    LocalIntensity = (drama - 0.40) * 1.45,
                    LocalThickness = 0.84 + 0.65 * drama,
                    GlowRadius = 1.18,
                    ColorWeight = 1.20,
                    Color = accent
                };
            }

            spatial.CoreWeight = 0.94;
            field.EvaluateToProfile(spatial, drama <= 0.001 ? 0.0 : 0.025, 1.50, warmMain, ctx.GlowScale * 1.14, Math.Max(0.74, ctx.Softness), sweep);

            targetLevel = drama;
            targetGlow = LightingBehaviorUtil.Sanitize01(0.55 + 0.42 * drama);
            phaseRate = (ctx.ReducedMotion ? 0.05 : 0.20 + 0.40 * ctx.Mid) * ctx.SpeedScale * motion;
        }
    }

    // Shared perimeter coordinates keep the trails continuous across display boundaries.
    internal sealed class OrbitalLightBehavior : ILightingBehavior
    {
        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        public string ModeName { get; private set; }
        public OrbitalLightBehavior(string mode) { ModeName = mode; }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow,
            out double phaseRate, SpatialLightProfile spatial)
        {
            field.Clear();
            double speed = ctx.ReducedMotion ? 0 : ctx.SpeedScale * ctx.FlowDir * ctx.MotionScale;
            double t = ctx.HasMotionTime ? ctx.OrbitalMotionTime : (ctx.ClockTime * speed);
            double pulse = ctx.ReducedMotion ? 0 : LightingBehaviorUtil.Sanitize01(ctx.BeatAccent * .7 + ctx.Bass * .3);
            double audioTravel = Math.Min(1.0, ctx.MotionScale);
            if (ModeName == "Silk Current")
            {
                // A continuous wash, narrower moving ribbon and short crest share a single
                // perimeter coordinate across all displays. The beat never resets travel.
                for (int side = 0; side < 2; side++)
                {
                    double sign = side == 0 ? 1 : -1;
                    double head = .08 + .5 * side + sign * (.052 * t + .017 * Math.Sin(.78 * t));
                    for (int layer = 0; layer < 3; layer++)
                    {
                        double band = layer == 0 ? ctx.Bass : layer == 1 ? ctx.Mid : ctx.Treble;
                        double trail = layer == 0 ? .119 : layer == 1 ? .046 : 0;
                        double width = layer == 0 ? .129 : layer == 1 ? .048 : .018;
                        double crest = layer == 2 ? pulse : .25 * pulse;
                        field.Centers[side * 3 + layer] = new LightCenter {
                            Active = true, Direction = sign * ctx.FlowDir,
                            Position = PerimeterGeometry.Wrap01(head - sign * ctx.FlowDir * trail),
                            ProfileShape = layer == 1 ? 2 : 0,
                            SpatialWidth = ctx.WaveWidthScale * width * (1 + .35 * band + .25 * crest),
                            LocalIntensity = .23 + layer * .19 + .42 * band + .53 * crest,
                            LocalThickness = .64 + .23 * layer + .42 * crest,
                            GlowRadius = 1.56 - layer * .28 + .45 * band,
                            ColorWeight = .86 + .34 * layer,
                            Color = LightingBehaviorUtil.SamplePalette(ctx, ((layer + side) % 3) / 3.0)
                        };
                    }
                }
                spatial.CoreWeight = 1.08;
                field.EvaluateToProfile(spatial, .08, 1.18, ctx.Palette[0], ctx.GlowScale, ctx.Softness, t * .052);
                targetLevel = LightingBehaviorUtil.Sanitize01(.70 + .21 * ctx.Energy + .09 * pulse);
                targetGlow = LightingBehaviorUtil.Sanitize01(.66 + .19 * ctx.Bass + .10 * pulse);
                phaseRate = speed * .27;
                return;
            }
            bool twins = ModeName == "Twin Comets";
            int count = twins ? 2 : 6;
            for (int i = 0; i < count; i++)
            {
                int lane = i % 3;
                double dir = i == 0 ? 1 : -1;
                double side = i < 3 ? 0 : .5;
                double band = lane == 0 ? ctx.Bass : lane == 1 ? ctx.Mid : ctx.Treble;
                double pos = twins ? .12 + i * .5 + dir * t * .086 :
                    side + .12 + t * .034 + (lane - 1) * (.056 + .029 * Math.Sin(t * 1.16) + .024 * pulse * audioTravel);
                field.Centers[i] = new LightCenter {
                    Active = true, Position = PerimeterGeometry.Wrap01(pos),
                    Direction = dir * ctx.FlowDir, ProfileShape = twins ? 2 : 0,
                    SpatialWidth = ctx.WaveWidthScale * (twins ? .069 + .032 * pulse : .043 + .018 * band),
                    LocalIntensity = twins ? 1.06 + .27 * pulse : .53 + .48 * band,
                    LocalThickness = twins ? 1.08 + .32 * pulse : .68 + .44 * band,
                    GlowRadius = twins ? 1.25 + .6 * pulse : .92 + .65 * band,
                    ColorWeight = 1.2,
                    Color = LightingBehaviorUtil.SamplePalette(ctx, twins ? i * .5 : lane / 3.0)
                };
            }
            spatial.CoreWeight = twins ? .98 : .74;
            field.EvaluateToProfile(spatial, twins ? .065 : .11, 1.3, ctx.Palette[0],
                ctx.GlowScale, ctx.Softness, t * .04);
            targetLevel = LightingBehaviorUtil.Sanitize01(.66 + .2 * ctx.Energy + .12 * pulse);
            targetGlow = LightingBehaviorUtil.Sanitize01(.74 + .2 * ctx.Mid);
            phaseRate = speed * .33;
        }
    }

    // Motionless gradient with no idle animation when settled.
    internal sealed class StaticBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Static"; } }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            spatial.CoreWeight = 1.0;
            int n = spatial.ActivePointCount;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)n;
                spatial.Points[i] = new LightControlPoint
                {
                    Position = t,
                    Energy = 1.0,
                    Intensity = 1.0,
                    Color = LightingBehaviorUtil.SamplePalette(ctx, t),
                    Thickness = 1.0,
                    GlowRadius = 1.0,
                    GlowIntensity = ctx.GlowScale,
                    Softness = ctx.Softness,
                    MotionPhase = 0
                };
            }

            targetLevel = 1.0;
            targetGlow = 0.72;
            phaseRate = 0;
            spatial.SyncEdgeSummaries();
        }
    }
}
