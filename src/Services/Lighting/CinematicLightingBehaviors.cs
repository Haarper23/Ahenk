using System;
using System.Windows.Media;

namespace Ahenk.Services.Lighting
{
    // Phase 7.2 — Seven mathematically distinct, zero-allocation cinematic lighting behaviors
    // tuned for smooth perceptual OKLab color continuity, reduced motion safety, and 3-monitor coherence.

    // 1. NEBULA: Wide drifting cosmic gas layers with irrational harmonic frequencies and gentle low-end expansion.
    internal sealed class NebulaBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Nebula"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double nebulaBassEnv, nebulaMidEnv;

        public void Reset()
        {
            nebulaBassEnv = 0.08;
            nebulaMidEnv = 0.06;
        }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = Math.Max(0.001, ctx.Dt);
            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.25 : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.28 : 1.0) * ctx.SpeedScale * ctx.FlowDir;
            double spatialClk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion);

            nebulaBassEnv += (ctx.Bass - nebulaBassEnv) * (1.0 - Math.Exp(-dt / 0.14));
            nebulaMidEnv += (ctx.Mid - nebulaMidEnv) * (1.0 - Math.Exp(-dt / 0.22));

            field.Clear();

            Color colA = ColorScience.LerpOklab(LightingBehaviorUtil.SamplePalette(ctx, 0.08), LightingBehaviorUtil.SamplePalette(ctx, 0.28 + 0.10 * Math.Sin(spatialClk * 0.19)), 0.45);
            Color colB = LightingBehaviorUtil.SamplePalette(ctx, 0.52 + 0.09 * Math.Cos(spatialClk * 0.13));
            Color colC = ctx.ColorCount >= 3 ? ctx.Palette[2] : LightingBehaviorUtil.SamplePalette(ctx, 0.82);

            double pos1 = PerimeterGeometry.Wrap01(0.14 + spatialClk * 0.014 + 0.06 * Math.Sin(spatialClk * 0.23));
            double pos2 = PerimeterGeometry.Wrap01(0.47 - spatialClk * 0.011 + 0.07 * Math.Cos(spatialClk * 0.17));
            double pos3 = PerimeterGeometry.Wrap01(0.79 + spatialClk * 0.018 + 0.05 * Math.Sin(spatialClk * 0.29));

            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = pos1,
                ProfileShape = 1,
                SpatialWidth = (0.165 + 0.045 * nebulaBassEnv) * ctx.WaveWidthScale,
                LocalIntensity = 0.36 + 0.54 * nebulaBassEnv + 0.16 * ctx.BeatAccent,
                LocalThickness = 0.88 + 0.55 * nebulaBassEnv,
                GlowRadius = 1.38 + 0.65 * nebulaBassEnv,
                ColorWeight = 1.25,
                Color = colA
            };
            field.Centers[1] = new LightCenter
            {
                Active = true,
                Position = pos2,
                ProfileShape = 0,
                SpatialWidth = (0.145 + 0.035 * nebulaMidEnv) * ctx.WaveWidthScale,
                LocalIntensity = 0.28 + 0.48 * nebulaMidEnv + 0.14 * nebulaBassEnv,
                LocalThickness = 0.78 + 0.42 * nebulaMidEnv,
                GlowRadius = 1.30 + 0.55 * nebulaMidEnv,
                ColorWeight = 1.10,
                Color = colB
            };
            field.Centers[2] = new LightCenter
            {
                Active = true,
                Position = pos3,
                ProfileShape = 1,
                SpatialWidth = (0.125 + 0.030 * ctx.Treble) * ctx.WaveWidthScale,
                LocalIntensity = 0.22 + 0.44 * ctx.Energy + 0.24 * ctx.Treble,
                LocalThickness = 0.74 + 0.35 * ctx.Energy,
                GlowRadius = 1.24 + 0.48 * ctx.Treble,
                ColorWeight = 0.95,
                Color = colC
            };

            spatial.CoreWeight = 0.76;
            field.EvaluateToProfile(spatial, 0.12 + 0.08 * nebulaBassEnv, 1.32, colA, ctx.GlowScale * 1.18, Math.Max(0.82, ctx.Softness), spatialClk * 0.02);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.46 + 0.38 * ctx.Energy + 0.16 * nebulaBassEnv);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.76 + 0.22 * nebulaMidEnv);
            phaseRate = speed * motion * 0.14;
        }
    }

    // 2. ECLIPSE: Deep high-contrast umbra dark perimeter with slowly orbiting twin luminous corona arcs.
    internal sealed class EclipseBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Eclipse"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double coronaEnv;

        public void Reset()
        {
            coronaEnv = 0.10;
        }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = Math.Max(0.001, ctx.Dt);
            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.25 : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.22 : 1.0) * ctx.SpeedScale * ctx.FlowDir;
            double spatialClk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion);

            coronaEnv += (Math.Max(ctx.Energy, ctx.BeatAccent * 0.85) - coronaEnv) * (1.0 - Math.Exp(-dt / 0.18));

            double orbit = PerimeterGeometry.Wrap01(0.22 + spatialClk * 0.032);
            double opposite = PerimeterGeometry.Wrap01(orbit + 0.50);

            Color coreWarm = ColorScience.AdjustColor(LightingBehaviorUtil.SamplePalette(ctx, orbit), 1.08, 1.12, 0.04);
            Color coronaCool = LightingBehaviorUtil.SamplePalette(ctx, orbit + 0.45);

            field.Clear();
            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = orbit,
                Direction = speed >= 0 ? 1 : -1,
                ProfileShape = 2,
                SpatialWidth = (0.048 + 0.022 * coronaEnv) * ctx.WaveWidthScale,
                LocalIntensity = 0.55 + 0.72 * coronaEnv + 0.25 * ctx.BeatAccent,
                LocalThickness = 0.72 + 0.65 * coronaEnv,
                GlowRadius = 1.18 + 0.75 * coronaEnv,
                ColorWeight = 1.4,
                Color = coreWarm
            };
            field.Centers[1] = new LightCenter
            {
                Active = true,
                Position = opposite,
                Direction = speed >= 0 ? -1 : 1,
                ProfileShape = 2,
                SpatialWidth = (0.044 + 0.020 * ctx.Mid) * ctx.WaveWidthScale,
                LocalIntensity = 0.42 + 0.62 * coronaEnv,
                LocalThickness = 0.66 + 0.55 * coronaEnv,
                GlowRadius = 1.12 + 0.62 * coronaEnv,
                ColorWeight = 1.25,
                Color = coronaCool
            };
            if (ctx.Treble > 0.18)
            {
                field.Centers[2] = new LightCenter
                {
                    Active = true,
                    Position = PerimeterGeometry.Wrap01(orbit + 0.065),
                    ProfileShape = 0,
                    SpatialWidth = 0.024 * ctx.WaveWidthScale,
                    LocalIntensity = 0.25 + 0.68 * ctx.Treble,
                    LocalThickness = 0.54 + 0.30 * ctx.Treble,
                    GlowRadius = 0.90 + 0.45 * ctx.Treble,
                    ColorWeight = 0.90,
                    Color = LightingBehaviorUtil.SamplePalette(ctx, 0.90)
                };
            }

            // Very low dark floor creates real umbra contrast against corona arcs
            spatial.CoreWeight = 0.88;
            field.EvaluateToProfile(spatial, 0.014, 1.48, coreWarm, ctx.GlowScale * 1.15, Math.Max(0.76, ctx.Softness), orbit);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.32 + 0.50 * coronaEnv + 0.14 * ctx.BeatAccent);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.62 + 0.34 * coronaEnv);
            phaseRate = speed * motion * 0.16;
        }
    }

    // 3. PHOTON: Zero-allocation fixed packet pool launching gliding beat-driven light packets around the perimeter.
    internal sealed class PhotonBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Photon"; } }

        struct PhotonPacket
        {
            public bool Active;
            public double Pos;
            public double BaseVel;
            public double Life;
            public double MaxLife;
            public double Energy;
            public Color Tint;
        }

        const int PoolCapacity = 6;
        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        readonly PhotonPacket[] packets = new PhotonPacket[PoolCapacity];
        int nextSlot;
        double spawnCooldown;

        public void Reset()
        {
            for (int i = 0; i < PoolCapacity; i++)
                packets[i].Active = false;
            nextSlot = 0;
            spawnCooldown = 0;
        }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = Math.Max(0.001, ctx.Dt);
            double motion = ctx.ReducedMotion ? 0.28 * ctx.MotionScale : ctx.MotionScale;
            double speedScale = (ctx.ReducedMotion ? 0.32 : 1.0) * ctx.SpeedScale;
            double spatialClk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speedScale * motion);
            spawnCooldown = Math.Max(0.0, spawnCooldown - dt);

            bool beatHit = ctx.BeatAccent > 0.28 || ctx.BassOnset > 0.24 || ctx.FluxOnset > 0.26 || (ctx.Energy > 0.34 && ctx.Bass > 0.28);
            bool shouldSpawn = beatHit && spawnCooldown <= 0.0 && motion > 0.001;
            if (shouldSpawn)
            {
                double dir = (nextSlot % 2 == 0 ? 1.0 : -1.0) * ctx.FlowDir;
                double origin = (nextSlot % 2 == 0) ? 0.62 : 0.72;
                double baseVel = (0.14 + 0.14 * LightingBehaviorUtil.Sanitize01(ctx.BeatAccent + ctx.Bass * 0.4)) * dir;
                packets[nextSlot] = new PhotonPacket
                {
                    Active = true,
                    Pos = PerimeterGeometry.Wrap01(origin + 0.04 * Math.Sin(spatialClk * 1.7)),
                    BaseVel = baseVel,
                    Life = 0.0,
                    MaxLife = ctx.ReducedMotion ? 1.65 : 1.35,
                    Energy = 0.58 + 0.42 * LightingBehaviorUtil.Sanitize01(ctx.BeatAccent + ctx.Energy * 0.4),
                    Tint = LightingBehaviorUtil.SamplePalette(ctx, (nextSlot * 0.27) + ctx.Mid * 0.25)
                };
                nextSlot = (nextSlot + 1) % PoolCapacity;
                spawnCooldown = ctx.ReducedMotion ? 0.42 : 0.22;
            }

            field.Clear();

            // Always keep two calm baseline guide centers so quiet gaps remain smoothly lit without strobing
            double guidePos = PerimeterGeometry.Wrap01(spatialClk * 0.03);
            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = guidePos,
                ProfileShape = 0,
                SpatialWidth = 0.12 * ctx.WaveWidthScale,
                LocalIntensity = 0.28 + 0.34 * ctx.Mid,
                LocalThickness = 0.58 + 0.25 * ctx.Mid,
                GlowRadius = 0.90 + 0.30 * ctx.Mid,
                ColorWeight = 0.65,
                Color = LightingBehaviorUtil.SamplePalette(ctx, guidePos)
            };

            int fieldIdx = 1;
            double maxPacketEnergy = 0.0;
            for (int i = 0; i < PoolCapacity; i++)
            {
                if (!packets[i].Active) continue;
                packets[i].Life += dt;
                if (packets[i].Life >= packets[i].MaxLife)
                {
                    packets[i].Active = false;
                    continue;
                }
                double liveVel = packets[i].BaseVel * motion * speedScale;
                packets[i].Pos = PerimeterGeometry.Wrap01(packets[i].Pos + liveVel * dt);
                double norm = packets[i].Life / Math.Max(0.1, packets[i].MaxLife);
                double fade = Math.Sin(Math.Min(1.0, norm * 4.5) * Math.PI * 0.5) * Math.Exp(-2.15 * norm);
                double amp = packets[i].Energy * fade;
                maxPacketEnergy = Math.Max(maxPacketEnergy, amp);

                if (fieldIdx < LightFieldEvaluator.MaxCenters)
                {
                    field.Centers[fieldIdx++] = new LightCenter
                    {
                        Active = true,
                        Position = packets[i].Pos,
                        Direction = liveVel >= 0 ? 1 : -1,
                        ProfileShape = 2,
                        SpatialWidth = (0.026 + 0.024 * (1.0 - norm)) * ctx.WaveWidthScale,
                        LocalIntensity = 0.28 + 1.05 * amp,
                        LocalThickness = 0.65 + 0.72 * amp,
                        GlowRadius = 0.95 + 0.68 * amp,
                        ColorWeight = 1.25,
                        Color = packets[i].Tint
                    };
                }
            }

            spatial.CoreWeight = 0.96;
            field.EvaluateToProfile(spatial, 0.045, 1.38, ctx.Palette[0], ctx.GlowScale, Math.Max(0.65, ctx.Softness), guidePos);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.36 + 0.44 * Math.Max(maxPacketEnergy, ctx.Energy * 0.7) + 0.16 * ctx.BeatAccent);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.55 + 0.40 * maxPacketEnergy);
            phaseRate = speedScale * motion * 0.30;
        }
    }

    // 4. SOLAR FLARE: Opposing thermal flare arcs expanding outward on bass impulses with soft-clipped glow.
    internal sealed class SolarFlareBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Solar Flare"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double flareEnergy, flareSpread, archSpan;

        public void Reset()
        {
            flareEnergy = 0.12;
            flareSpread = 0.0;
            archSpan = 0.0;
        }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = Math.Max(0.001, ctx.Dt);
            double bassHit = Math.Max(ctx.Bass * 0.92, ctx.BeatAccent);
            double atk = 1.0 - Math.Exp(-dt / (bassHit > flareEnergy ? 0.045 : 0.32));
            flareEnergy += (bassHit - flareEnergy) * atk;

            double motion = ctx.ReducedMotion ? 0.30 * ctx.MotionScale : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.32 : 1.0) * ctx.SpeedScale * ctx.FlowDir;
            double spatialClk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion);
            flareSpread = PerimeterGeometry.Wrap01(flareSpread + dt * (0.03 + 0.10 * flareEnergy) * speed * motion);

            if (motion > 0.001)
                archSpan = (0.04 + 0.22 * flareEnergy) * Math.Min(1.5, motion);
            Color flareCore = ColorScience.AdjustColor(ctx.Palette[0], 1.15, 1.12, 0.05);
            Color flareEdge = ctx.ColorCount >= 2 ? ctx.Palette[1] : LightingBehaviorUtil.SamplePalette(ctx, 0.35);

            field.Clear();
            double baseBottom = PerimeterGeometry.Wrap01(0.66 + 0.025 * Math.Sin(spatialClk * 0.6));
            double baseTop = PerimeterGeometry.Wrap01(baseBottom + 0.50);

            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = baseBottom,
                ProfileShape = 1,
                SpatialWidth = (0.075 + 0.055 * flareEnergy) * ctx.WaveWidthScale,
                LocalIntensity = 0.32 + 1.02 * flareEnergy,
                LocalThickness = 0.78 + 0.85 * flareEnergy,
                GlowRadius = 1.10 + 0.85 * flareEnergy,
                ColorWeight = 1.35,
                Color = flareCore
            };
            field.Centers[1] = new LightCenter
            {
                Active = true,
                Position = PerimeterGeometry.Wrap01(baseBottom - archSpan),
                Direction = -1,
                ProfileShape = 2,
                SpatialWidth = 0.052 * ctx.WaveWidthScale,
                LocalIntensity = 0.16 + 0.72 * flareEnergy + 0.25 * ctx.Mid,
                LocalThickness = 0.66 + 0.58 * flareEnergy,
                GlowRadius = 0.98 + 0.64 * flareEnergy,
                ColorWeight = 1.0,
                Color = flareEdge
            };
            field.Centers[2] = new LightCenter
            {
                Active = true,
                Position = PerimeterGeometry.Wrap01(baseBottom + archSpan),
                Direction = 1,
                ProfileShape = 2,
                SpatialWidth = 0.052 * ctx.WaveWidthScale,
                LocalIntensity = 0.16 + 0.72 * flareEnergy + 0.25 * ctx.Mid,
                LocalThickness = 0.66 + 0.58 * flareEnergy,
                GlowRadius = 0.98 + 0.64 * flareEnergy,
                ColorWeight = 1.0,
                Color = flareEdge
            };
            field.Centers[3] = new LightCenter
            {
                Active = true,
                Position = baseTop,
                ProfileShape = 0,
                SpatialWidth = 0.068 * ctx.WaveWidthScale,
                LocalIntensity = 0.14 + 0.55 * ctx.Treble + 0.28 * flareEnergy,
                LocalThickness = 0.62 + 0.42 * ctx.Energy,
                GlowRadius = 1.05 + 0.50 * flareEnergy,
                ColorWeight = 0.90,
                Color = LightingBehaviorUtil.SamplePalette(ctx, 0.55 + flareSpread * 0.2)
            };

            spatial.CoreWeight = 0.92;
            field.EvaluateToProfile(spatial, 0.05 + 0.06 * flareEnergy, 1.35, flareCore, ctx.GlowScale * 1.12, Math.Max(0.70, ctx.Softness), flareSpread);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.42 + 0.50 * flareEnergy + 0.08 * ctx.Treble);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.64 + 0.34 * flareEnergy);
            phaseRate = speed * motion * 0.24;
        }
    }

    // 5. VELVET: OLED-optimized ultra-silky low-core atmospheric glow without harsh peaks or flickers.
    internal sealed class VelvetBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Velvet"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double smoothVelvet = 0.18;

        public void Reset()
        {
            smoothVelvet = 0.18;
        }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = Math.Max(0.001, ctx.Dt);
            double desired = 0.22 + 0.34 * ctx.Energy + 0.12 * ctx.Bass;
            smoothVelvet += (desired - smoothVelvet) * (1.0 - Math.Exp(-dt / 0.42));

            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.25 : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.25 : 1.0) * ctx.SpeedScale * ctx.FlowDir;
            double spatialClk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion);

            double pA = PerimeterGeometry.Wrap01(0.20 + spatialClk * 0.012);
            double pB = PerimeterGeometry.Wrap01(0.70 + spatialClk * 0.012);
            Color cA = ColorScience.AdjustColor(LightingBehaviorUtil.SamplePalette(ctx, 0.12 + 0.04 * Math.Sin(spatialClk * 0.15)), 0.78, 0.86, 0.0);
            Color cB = ColorScience.AdjustColor(LightingBehaviorUtil.SamplePalette(ctx, 0.62 - 0.04 * Math.Cos(spatialClk * 0.14)), 0.76, 0.84, 0.0);

            field.Clear();
            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = pA,
                ProfileShape = 1,
                SpatialWidth = 0.24 * ctx.WaveWidthScale,
                LocalIntensity = 0.26 + 0.30 * smoothVelvet,
                LocalThickness = 0.72 + 0.20 * smoothVelvet,
                GlowRadius = 1.48 + 0.35 * smoothVelvet,
                ColorWeight = 1.0,
                Color = cA
            };
            field.Centers[1] = new LightCenter
            {
                Active = true,
                Position = pB,
                ProfileShape = 1,
                SpatialWidth = 0.24 * ctx.WaveWidthScale,
                LocalIntensity = 0.24 + 0.28 * smoothVelvet,
                LocalThickness = 0.70 + 0.20 * smoothVelvet,
                GlowRadius = 1.44 + 0.32 * smoothVelvet,
                ColorWeight = 1.0,
                Color = cB
            };

            spatial.CoreWeight = 0.42; // Soft ambient halo rather than bright hard strip for OLED comfort
            field.EvaluateToProfile(spatial, 0.08 + 0.05 * smoothVelvet, 1.15, cA, ctx.GlowScale * 1.25, Math.Max(0.92, ctx.Softness), pA);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.32 + 0.24 * smoothVelvet);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.72 + 0.16 * smoothVelvet);
            phaseRate = speed * motion * 0.08;
        }
    }

    // 6. HORIZON: Continuous horizontal multi-display dusk/dawn gradient wave spanning unified perimeter coordinates.
    internal sealed class HorizonBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Horizon"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double horizonSwell;

        public void Reset()
        {
            horizonSwell = 0.14;
        }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = Math.Max(0.001, ctx.Dt);
            double desired = 0.25 + 0.45 * ctx.Bass + 0.30 * ctx.Mid;
            horizonSwell += (desired - horizonSwell) * (1.0 - Math.Exp(-dt / 0.16));

            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.25 : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.30 : 1.0) * ctx.SpeedScale * ctx.FlowDir;
            double spatialClk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion);
            double sweep = PerimeterGeometry.Wrap01(spatialClk * 0.026);

            // Anchored along opposing horizontal flanks (left/right & lower horizon seams) so 3 monitors sweep seamlessly
            Color dawn = LightingBehaviorUtil.SamplePalette(ctx, 0.04 + sweep * 0.25);
            Color dusk = LightingBehaviorUtil.SamplePalette(ctx, 0.54 + sweep * 0.25);
            Color zenith = ctx.ColorCount >= 3 ? ctx.Palette[2] : ColorScience.LerpOklab(dawn, dusk, 0.5);

            field.Clear();
            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = 0.66, // bottom center horizon warmth
                ProfileShape = 1,
                SpatialWidth = 0.20 * ctx.WaveWidthScale,
                LocalIntensity = 0.34 + 0.68 * horizonSwell,
                LocalThickness = 0.80 + 0.52 * horizonSwell,
                GlowRadius = 1.25 + 0.55 * horizonSwell,
                ColorWeight = 1.3,
                Color = dawn
            };
            field.Centers[1] = new LightCenter
            {
                Active = true,
                Position = PerimeterGeometry.Wrap01(0.42 + 0.04 * Math.Sin(spatialClk * 0.38)), // left wing glow
                ProfileShape = 0,
                SpatialWidth = 0.13 * ctx.WaveWidthScale,
                LocalIntensity = 0.24 + 0.54 * ctx.Mid + 0.18 * ctx.BeatAccent,
                LocalThickness = 0.72 + 0.38 * ctx.Mid,
                GlowRadius = 1.15 + 0.44 * ctx.Mid,
                ColorWeight = 1.0,
                Color = dusk
            };
            field.Centers[2] = new LightCenter
            {
                Active = true,
                Position = PerimeterGeometry.Wrap01(0.92 - 0.04 * Math.Sin(spatialClk * 0.38)), // right wing glow
                ProfileShape = 0,
                SpatialWidth = 0.13 * ctx.WaveWidthScale,
                LocalIntensity = 0.24 + 0.54 * ctx.Mid + 0.18 * ctx.BeatAccent,
                LocalThickness = 0.72 + 0.38 * ctx.Mid,
                GlowRadius = 1.15 + 0.44 * ctx.Mid,
                ColorWeight = 1.0,
                Color = zenith
            };

            spatial.CoreWeight = 0.84;
            field.EvaluateToProfile(spatial, 0.16 + 0.08 * ctx.Treble, 1.28, dawn, ctx.GlowScale * 1.08, Math.Max(0.80, ctx.Softness), sweep);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.45 + 0.42 * horizonSwell + 0.10 * ctx.Treble);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.68 + 0.26 * horizonSwell);
            phaseRate = speed * motion * 0.18;
        }
    }

    // 7. CHROMATIC TIDE: Frequency-stratified opposing color currents (bass base + counter mid crest + treble iridescence).
    internal sealed class ChromaticTideBehavior : ILightingBehavior
    {
        public string ModeName { get { return "Chromatic Tide"; } }

        readonly LightFieldEvaluator field = new LightFieldEvaluator();
        double bassSwell, midCrest, trebleSpark;

        public void Reset()
        {
            bassSwell = 0.10;
            midCrest = 0.10;
            trebleSpark = 0.05;
        }

        public void Evaluate(LightingBehaviorContext ctx, out double targetLevel, out double targetGlow, out double phaseRate, SpatialLightProfile spatial)
        {
            double dt = Math.Max(0.001, ctx.Dt);
            bassSwell += (ctx.Bass - bassSwell) * (1.0 - Math.Exp(-dt / 0.09));
            midCrest += (ctx.Mid - midCrest) * (1.0 - Math.Exp(-dt / 0.13));
            trebleSpark += (ctx.Treble - trebleSpark) * (1.0 - Math.Exp(-dt / 0.07));

            double motion = ctx.ReducedMotion ? ctx.MotionScale * 0.25 : ctx.MotionScale;
            double speed = (ctx.ReducedMotion ? 0.30 : 1.0) * ctx.SpeedScale * ctx.FlowDir;
            double spatialClk = ctx.HasMotionTime ? ctx.DirectionalMotionTime : (ctx.ClockTime * speed * motion);

            double posBass = PerimeterGeometry.Wrap01(0.66 + spatialClk * 0.036);
            double posMid = PerimeterGeometry.Wrap01(0.16 - spatialClk * 0.048);
            double posTreble = PerimeterGeometry.Wrap01(0.38 + spatialClk * 0.068);
            double posCounter = PerimeterGeometry.Wrap01(0.88 - spatialClk * 0.052);

            Color cBass = ctx.Palette[0];
            Color cMid = ctx.ColorCount >= 2 ? ctx.Palette[1] : LightingBehaviorUtil.SamplePalette(ctx, 0.40);
            Color cTreble = ctx.ColorCount >= 3 ? ctx.Palette[2] : ColorScience.AdjustColor(cMid, 1.12, 1.18, 0.16);
            Color cFourth = ctx.ColorCount >= 4 ? ctx.Palette[3] : LightingBehaviorUtil.SamplePalette(ctx, 0.78);

            field.Clear();
            field.Centers[0] = new LightCenter
            {
                Active = true,
                Position = posBass,
                Direction = speed >= 0 ? 1 : -1,
                ProfileShape = 2,
                SpatialWidth = (0.11 + 0.05 * bassSwell) * ctx.WaveWidthScale,
                LocalIntensity = 0.24 + 0.88 * bassSwell + 0.22 * ctx.BeatAccent,
                LocalThickness = 0.82 + 0.80 * bassSwell,
                GlowRadius = 1.05 + 0.65 * bassSwell,
                ColorWeight = 1.30,
                Color = cBass
            };
            field.Centers[1] = new LightCenter
            {
                Active = true,
                Position = posMid,
                Direction = speed >= 0 ? -1 : 1,
                ProfileShape = 2,
                SpatialWidth = (0.09 + 0.04 * midCrest) * ctx.WaveWidthScale,
                LocalIntensity = 0.20 + 0.80 * midCrest,
                LocalThickness = 0.74 + 0.56 * midCrest,
                GlowRadius = 1.00 + 0.52 * midCrest,
                ColorWeight = 1.15,
                Color = cMid
            };
            field.Centers[2] = new LightCenter
            {
                Active = true,
                Position = posTreble,
                ProfileShape = 0,
                SpatialWidth = (0.045 + 0.025 * trebleSpark) * ctx.WaveWidthScale,
                LocalIntensity = 0.12 + 0.78 * trebleSpark,
                LocalThickness = 0.60 + 0.42 * trebleSpark,
                GlowRadius = 0.88 + 0.48 * trebleSpark,
                ColorWeight = 1.0,
                Color = cTreble
            };
            field.Centers[3] = new LightCenter
            {
                Active = true,
                Position = posCounter,
                ProfileShape = 0,
                SpatialWidth = (0.042 + 0.022 * trebleSpark) * ctx.WaveWidthScale,
                LocalIntensity = 0.12 + 0.72 * trebleSpark,
                LocalThickness = 0.60 + 0.36 * trebleSpark,
                GlowRadius = 0.85 + 0.42 * trebleSpark,
                ColorWeight = 0.95,
                Color = cFourth
            };

            spatial.CoreWeight = 0.90;
            field.EvaluateToProfile(spatial, 0.08, 1.36, cBass, ctx.GlowScale * 1.10, Math.Max(0.72, ctx.Softness), posBass);

            targetLevel = LightingBehaviorUtil.Sanitize01(0.38 + 0.40 * bassSwell + 0.24 * midCrest + 0.14 * trebleSpark);
            targetGlow = LightingBehaviorUtil.Sanitize01(0.62 + 0.32 * Math.Max(bassSwell, midCrest));
            phaseRate = speed * motion * 0.26;
        }
    }
}
