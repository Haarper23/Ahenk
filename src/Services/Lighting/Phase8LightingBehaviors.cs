using System;
using System.Windows.Media;

namespace Ahenk.Services.Lighting
{
    // Phase 8.5 — Five distinct, phase-continuous, ReducedMotion-safe and Motion=0 freeze-compliant lighting effects.

    // 20. POLAR SILK: Three frequency-driven continuous aurora ribbon bands (bass / mid / treble layers).
    internal sealed class PolarSilkBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Polar Silk"; } }
        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double smoothEnergy = 0.25;

        public void Reset() { smoothEnergy = 0.25; }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = Math.Max(0.001, ctx.Dt);
            smoothEnergy += (ctx.Energy - smoothEnergy) * (1.0 - Math.Exp(-dt / 0.18));
            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.28 : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.30 : 1.0) * ctx.SpeedScale;
            double clk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion * ctx.FlowDir);

            field.Clear();
            double[] bands = new[] { ctx.Bass, ctx.Mid, ctx.Treble };
            double[] rates = new[] { 0.024, -0.031, 0.043 };
            double[] widths = new[] { 0.14, 0.11, 0.08 };
            for (int i = 0; i < 3; i++)
            {
                double p = PerimeterGeometry.Wrap01(0.18 + i * 0.31 + clk * rates[i]);
                Color c = i == 0 ? ctx.Palette[0] : (i == 1 && ctx.ColorCount >= 2 ? ctx.Palette[1] : LightingBehaviorUtil.SamplePalette(ctx, 0.65 + clk * 0.01));
                field.Centers[i] = new LightCenter
                {
                    Active = true,
                    Position = p,
                    SpatialWidth = widths[i] * ctx.WaveWidthScale * (0.9 + 0.3 * bands[i]),
                    LocalIntensity = 0.28 + 0.72 * bands[i] + 0.15 * ctx.BeatAccent,
                    LocalThickness = 0.75 + 0.55 * bands[i],
                    GlowRadius = 1.15 + 0.55 * smoothEnergy,
                    ColorWeight = 1.15,
                    Color = c,
                    ProfileShape = 1
                };
            }
            spatial.CoreWeight = 0.90;
            field.EvaluateToProfile(spatial, 0.05, 1.32, ctx.Palette[0], ctx.GlowScale * 1.10, Math.Max(0.76, ctx.Softness), PerimeterGeometry.Wrap01(clk * 0.02));
            targetLevel = LightingBehaviorUtil.Sanitize01(0.36 + 0.54 * smoothEnergy);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.64 + 0.28 * smoothEnergy);
            phaseRate = speed * motion * 0.22;
        }
    }

    // 21. GRAVITY WAVES: Damped bass-driven harmonic swells propagating softly along outer edges.
    internal sealed class GravityWavesBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Gravity Waves"; } }
        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double waveEnv = 0.15;
        double arcSpan = 0.10;

        public void Reset() { waveEnv = 0.15; arcSpan = 0.10; }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = Math.Max(0.001, ctx.Dt);
            double drive = Math.Max(ctx.Bass * 0.9, ctx.BeatAccent);
            waveEnv += (drive - waveEnv) * (1.0 - Math.Exp(-dt / (drive > waveEnv ? 0.05 : 0.36)));
            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.28 : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.30 : 1.0) * ctx.SpeedScale;
            double clk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion * ctx.FlowDir);

            double pMain = PerimeterGeometry.Wrap01(0.66 + 0.08 * Math.Sin(clk * 0.42));
            if (ctx.MotionScale > 0.001)
                arcSpan += (0.10 + 0.16 * waveEnv - arcSpan) * (1.0 - Math.Exp(-dt / 0.16));
            double arcOffset = arcSpan;
            field.Clear();
            field.Centers[0] = new LightCenter { Active = true, Position = pMain, SpatialWidth = 0.095 * ctx.WaveWidthScale, LocalIntensity = 0.30 + 0.95 * waveEnv, LocalThickness = 0.85 + 0.85 * waveEnv, GlowRadius = 1.25 + 0.70 * waveEnv, ColorWeight = 1.3, Color = ctx.Palette[0], ProfileShape = 2 };
            field.Centers[1] = new LightCenter { Active = true, Position = PerimeterGeometry.Wrap01(pMain - arcOffset), SpatialWidth = 0.075 * ctx.WaveWidthScale, LocalIntensity = 0.22 + 0.70 * waveEnv, LocalThickness = 0.72 + 0.55 * waveEnv, GlowRadius = 1.15, ColorWeight = 1.05, Color = LightingBehaviorUtil.SamplePalette(ctx, 0.38), ProfileShape = 2 };
            field.Centers[2] = new LightCenter { Active = true, Position = PerimeterGeometry.Wrap01(pMain + arcOffset), SpatialWidth = 0.075 * ctx.WaveWidthScale, LocalIntensity = 0.22 + 0.70 * waveEnv, LocalThickness = 0.72 + 0.55 * waveEnv, GlowRadius = 1.15, ColorWeight = 1.05, Color = LightingBehaviorUtil.SamplePalette(ctx, 0.72), ProfileShape = 2 };

            spatial.CoreWeight = 0.92;
            field.EvaluateToProfile(spatial, 0.04, 1.38, ctx.Palette[0], ctx.GlowScale * 1.14, Math.Max(0.74, ctx.Softness), PerimeterGeometry.Wrap01(clk * 0.03));
            targetLevel = LightingBehaviorUtil.Sanitize01(0.28 + 0.64 * waveEnv);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.58 + 0.34 * waveEnv);
            phaseRate = speed * motion * 0.24;
        }
    }

    // 22. LIQUID METAL: Slow glossy specular highlights over cool slate base tones.
    internal sealed class LiquidMetalBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Liquid Metal"; } }
        readonly LightFieldEvaluator field = new LightFieldEvaluator();

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.25 : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.28 : 1.0) * ctx.SpeedScale;
            double clk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion * ctx.FlowDir);

            Color chrome = ColorScience.AdjustColor(LightingBehaviorUtil.SamplePalette(ctx, 0.15), 1.14, 0.52, 0.0);
            Color glint = ColorScience.LerpOklab(chrome, Colors.White, 0.38);
            double a = PerimeterGeometry.Wrap01(0.14 + clk * 0.022);
            double b = PerimeterGeometry.Wrap01(0.64 + clk * 0.022);

            field.Clear();
            field.Centers[0] = new LightCenter { Active = true, Position = a, SpatialWidth = 0.045 * ctx.WaveWidthScale, LocalIntensity = 0.45 + 0.65 * ctx.Treble + 0.20 * ctx.Energy, LocalThickness = 0.90 + 0.45 * ctx.Energy, GlowRadius = 1.08 + 0.40 * ctx.Energy, ColorWeight = 1.4, Color = glint };
            field.Centers[1] = new LightCenter { Active = true, Position = b, SpatialWidth = 0.055 * ctx.WaveWidthScale, LocalIntensity = 0.38 + 0.52 * ctx.Mid, LocalThickness = 0.80 + 0.38 * ctx.Mid, GlowRadius = 1.04, ColorWeight = 1.15, Color = chrome };

            spatial.CoreWeight = 1.05;
            field.EvaluateToProfile(spatial, 0.10, 1.24, chrome, ctx.GlowScale * 0.96, Math.Max(0.62, ctx.Softness), a);
            targetLevel = LightingBehaviorUtil.Sanitize01(0.42 + 0.38 * ctx.Energy);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.60 + 0.24 * ctx.Treble);
            phaseRate = speed * motion * 0.15;
        }
    }

    // 23. SUPERNOVA: Controlled radial arc bloom triggered on strong musical events with graceful exponential decay.
    internal sealed class SupernovaBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Supernova"; } }
        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double bloomEnv = 0.12;

        public void Reset() { bloomEnv = 0.12; }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = Math.Max(0.001, ctx.Dt);
            double peak = Math.Max(ctx.BeatAccent, Math.Max(ctx.BassOnset, ctx.Energy * 0.85));
            bloomEnv += (peak - bloomEnv) * (1.0 - Math.Exp(-dt / (peak > bloomEnv ? 0.06 : 0.44)));
            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.25 : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.28 : 1.0) * ctx.SpeedScale;
            double clk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion * ctx.FlowDir);

            Color core = ColorScience.AdjustColor(ctx.Palette[0], 1.12, 1.08, 0.0);
            Color rimCol = ctx.ColorCount >= 2 ? ctx.Palette[1] : LightingBehaviorUtil.SamplePalette(ctx, 0.55);
            double anchor = PerimeterGeometry.Wrap01(0.50 + clk * 0.014);

            field.Clear();
            field.Centers[0] = new LightCenter { Active = true, Position = anchor, SpatialWidth = (0.14 + 0.12 * bloomEnv) * ctx.WaveWidthScale, LocalIntensity = 0.26 + 0.88 * bloomEnv, LocalThickness = 0.80 + 0.85 * bloomEnv, GlowRadius = 1.25 + 0.90 * bloomEnv, ColorWeight = 1.35, Color = core, ProfileShape = 1 };
            field.Centers[1] = new LightCenter { Active = true, Position = PerimeterGeometry.Wrap01(anchor + 0.50), SpatialWidth = (0.12 + 0.10 * bloomEnv) * ctx.WaveWidthScale, LocalIntensity = 0.20 + 0.72 * bloomEnv, LocalThickness = 0.72 + 0.65 * bloomEnv, GlowRadius = 1.18 + 0.72 * bloomEnv, ColorWeight = 1.15, Color = rimCol, ProfileShape = 1 };

            spatial.CoreWeight = 0.86;
            field.EvaluateToProfile(spatial, 0.04 + 0.05 * bloomEnv, 1.34, core, ctx.GlowScale * 1.18, Math.Max(0.80, ctx.Softness), anchor);
            targetLevel = LightingBehaviorUtil.Sanitize01(0.32 + 0.58 * bloomEnv);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.66 + 0.30 * bloomEnv);
            phaseRate = speed * motion * 0.16;
        }
    }

    // 24. VELVET NIGHT: Ultra-restrained low-brightness atmospheric drift tailored for calm nighttime listening.
    internal sealed class VelvetNightBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Velvet Night"; } }
        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double nightEnv = 0.12;

        public void Reset() { nightEnv = 0.12; }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = Math.Max(0.001, ctx.Dt);
            nightEnv += ((0.16 + 0.26 * ctx.Energy) - nightEnv) * (1.0 - Math.Exp(-dt / 0.55));
            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.22 : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.22 : 1.0) * ctx.SpeedScale;
            double clk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion * ctx.FlowDir);

            double p1 = PerimeterGeometry.Wrap01(0.28 + clk * 0.008);
            double p2 = PerimeterGeometry.Wrap01(0.78 + clk * 0.008);
            Color deepA = ColorScience.AdjustColor(LightingBehaviorUtil.SamplePalette(ctx, 0.10), 0.62, 0.74, 0.0);
            Color deepB = ColorScience.AdjustColor(LightingBehaviorUtil.SamplePalette(ctx, 0.62), 0.58, 0.72, 0.0);

            field.Clear();
            field.Centers[0] = new LightCenter { Active = true, Position = p1, SpatialWidth = 0.26 * ctx.WaveWidthScale, LocalIntensity = 0.18 + 0.22 * nightEnv, LocalThickness = 0.62 + 0.18 * nightEnv, GlowRadius = 1.45, ColorWeight = 1.0, Color = deepA, ProfileShape = 1 };
            field.Centers[1] = new LightCenter { Active = true, Position = p2, SpatialWidth = 0.26 * ctx.WaveWidthScale, LocalIntensity = 0.16 + 0.20 * nightEnv, LocalThickness = 0.60 + 0.16 * nightEnv, GlowRadius = 1.40, ColorWeight = 1.0, Color = deepB, ProfileShape = 1 };

            spatial.CoreWeight = 0.28;
            field.EvaluateToProfile(spatial, 0.05, 1.05, deepA, ctx.GlowScale * 1.10, Math.Max(0.94, ctx.Softness), p1);
            targetLevel = LightingBehaviorUtil.Sanitize01(0.24 + 0.20 * nightEnv);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.68 + 0.16 * nightEnv);
            phaseRate = speed * motion * 0.06;
        }
    }
}
