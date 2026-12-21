using System;
using System.Collections.Generic;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.Services.Lighting
{
    internal sealed class LightingEngine
    {
        public static readonly string[] AllModes = new[]
        {
            "Music Sync",
            "Ambient",
            "Aurora",
            "Bass Pulse",
            "Liquid Flow",
            "Spectrum",
            "Breathing",
            "Cinematic",
            "Twin Comets",
            "Prism Tide",
            "Silk Current",
            "Nebula",
            "Eclipse",
            "Photon",
            "Solar Flare",
            "Velvet",
            "Horizon",
            "Chromatic Tide",
            "Polar Silk",
            "Gravity Waves",
            "Liquid Metal",
            "Supernova",
            "Velvet Night",
            "Static"
        };

        struct DelayedAudioSample
        {
            public double Time;
            public double Bass;
            public double Mid;
            public double Treble;
            public double Energy;
            public double BassOnset;
            public double FluxOnset;
        }

        const int DelayRingSize = 48;

        readonly LightState state = new LightState();
        readonly LightingBehaviorContext ctx = new LightingBehaviorContext();
        readonly AdaptiveLightingDirector director = new AdaptiveLightingDirector();
        readonly Dictionary<string, ILightingBehavior> behaviors;
        AlbumPalette lastAlbumPalette;
        readonly DelayedAudioSample[] delayRing = new DelayedAudioSample[DelayRingSize];
        int delayWrite;
        int delayCount;

        readonly Oklab[] currLabs = new Oklab[5];
        readonly Oklab[] targetLabs = new Oklab[5];
        readonly Color[] albumColors = new Color[5];
        readonly double[] colorBriScratch = new double[5];
        readonly double[] colorWeightScratch = new double[5];
        readonly Color[] customColorScratch = new Color[5];

        double smoothedLevel;
        double smoothedGlow = 0.5;
        double phase;
        double clockTime;
        double motionTime;
        double directionalMotionTime;
        double orbitalMotionTime;
        double beatAccent;
        double beatRefractorySec;
        double adaptiveEnergyAvg = 0.35;
        readonly SpatialLightProfile outgoing = new SpatialLightProfile();
        string lastActiveMode;
        double fadeElapsed, fadeDuration;

        public bool IsColorTransitioning
        {
            get
            {
                if (fadeElapsed < fadeDuration) return true;
                return PaletteMoving();
            }
        }

        bool PaletteMoving()
        {
                double diff = 0;
                for (int i = 0; i < 5; i++)
                {
                    diff += Math.Abs(targetLabs[i].L - currLabs[i].L)
                        + Math.Abs(targetLabs[i].A - currLabs[i].A)
                        + Math.Abs(targetLabs[i].B - currLabs[i].B);
                }
                return diff > 0.015;
        }

        void BlendEffect(double dt)
        {
            if (fadeElapsed >= fadeDuration) return;
            fadeElapsed = Math.Min(fadeDuration, fadeElapsed + dt);
            if (fadeElapsed >= fadeDuration) return;
            double t = fadeElapsed / fadeDuration;
            double old = 1 - t * t * (3 - 2 * t);
            var spatial = state.Spatial;
            for (int i = 0; i < spatial.ActivePointCount; i++)
            {
                var a = outgoing.Points[i];
                var b = spatial.Points[i];
                if (outgoing.ActivePointCount != spatial.ActivePointCount)
                    outgoing.SampleInterpolated(i / (double)spatial.ActivePointCount,
                        out a.Energy, out a.Intensity, out a.Color, out a.Thickness,
                        out a.GlowRadius, out a.GlowIntensity, out a.Softness);
                b.Color = ColorScience.LerpOklab(b.Color, a.Color, old);
                b.Energy += old * (a.Energy - b.Energy);
                b.Intensity += old * (a.Intensity - b.Intensity);
                b.Thickness += old * (a.Thickness - b.Thickness);
                b.GlowRadius += old * (a.GlowRadius - b.GlowRadius);
                b.GlowIntensity += old * (a.GlowIntensity - b.GlowIntensity);
                b.Softness += old * (a.Softness - b.Softness);
                spatial.Points[i] = b;
            }
            spatial.CoreWeight += old * (outgoing.CoreWeight - spatial.CoreWeight);
            spatial.SyncEdgeSummaries();
        }

        public bool IsFadingOut
        {
            get { return smoothedLevel > 0.005; }
        }

        public LightingEngine()
        {
            var list = new ILightingBehavior[]
            {
                new MusicSyncBehavior(),
                new AmbientBehavior(),
                new AuroraBehavior(),
                new BassPulseBehavior(),
                new LiquidFlowBehavior(),
                new SpectrumLightingBehavior(),
                new BreathingBehavior(),
                new CinematicBehavior(),
                new OrbitalLightBehavior("Twin Comets"),
                new OrbitalLightBehavior("Prism Tide"),
                new OrbitalLightBehavior("Silk Current"),
                new NebulaBehavior(),
                new EclipseBehavior(),
                new PhotonBehavior(),
                new SolarFlareBehavior(),
                new VelvetBehavior(),
                new HorizonBehavior(),
                new ChromaticTideBehavior(),
                new PolarSilkBehavior(),
                new GravityWavesBehavior(),
                new LiquidMetalBehavior(),
                new SupernovaBehavior(),
                new VelvetNightBehavior(),
                new StaticBehavior()
            };
            behaviors = new Dictionary<string, ILightingBehavior>(StringComparer.Ordinal);
            for (int i = 0; i < list.Length; i++)
                behaviors[list[i].ModeName] = list[i];

            var def = CoverPalette.BuildFallbackPalette();
            ApplyDefaultColors(def.Roles);
        }

        void ApplyDefaultColors(Color[] roles)
        {
            for (int i = 0; i < 5; i++)
            {
                Color c = roles[i % roles.Length];
                albumColors[i] = c;
                targetLabs[i] = currLabs[i] = ColorScience.ToOklab(c);
            }
        }

        public void Reset()
        {
            lastActiveMode = null;
            fadeElapsed = fadeDuration = 0;
            smoothedLevel = 0;
            smoothedGlow = 0.35;
            motionTime = 0;
            directionalMotionTime = 0;
            orbitalMotionTime = 0;
            phase = 0;
            beatAccent = 0;
            beatRefractorySec = 0;
            delayWrite = delayCount = 0;
            ((MusicSyncBehavior)behaviors["Music Sync"]).Reset();
            ((BassPulseBehavior)behaviors["Bass Pulse"]).Reset();
            ((LiquidFlowBehavior)behaviors["Liquid Flow"]).Reset();
            ((SpectrumLightingBehavior)behaviors["Spectrum"]).Reset();
            ((BreathingBehavior)behaviors["Breathing"]).Reset();
            ((CinematicBehavior)behaviors["Cinematic"]).Reset();
            ((NebulaBehavior)behaviors["Nebula"]).Reset();
            ((EclipseBehavior)behaviors["Eclipse"]).Reset();
            ((PhotonBehavior)behaviors["Photon"]).Reset();
            ((SolarFlareBehavior)behaviors["Solar Flare"]).Reset();
            ((VelvetBehavior)behaviors["Velvet"]).Reset();
            ((HorizonBehavior)behaviors["Horizon"]).Reset();
            ((ChromaticTideBehavior)behaviors["Chromatic Tide"]).Reset();
            ((PolarSilkBehavior)behaviors["Polar Silk"]).Reset();
            ((GravityWavesBehavior)behaviors["Gravity Waves"]).Reset();
            ((SupernovaBehavior)behaviors["Supernova"]).Reset();
            ((VelvetNightBehavior)behaviors["Velvet Night"]).Reset();
            director.Reset();
        }

        public void SetTargetPalette(Color primary, Color secondary, bool immediate)
        {
            Color tertiary = BuildHarmonicTertiary(primary, secondary);
            Color fourth = ColorScience.AdjustColor(primary, 1.05, 1.18, 0.14);
            Color fifth = ColorScience.AdjustColor(secondary, 0.85, 0.65, -0.10);
            SetAlbumColorsArray(new[] { primary, secondary, tertiary, fourth, fifth }, immediate);
        }

        public void SetTargetAlbumPalette(AlbumPalette palette, bool immediate)
        {
            if (palette == null) return;
            lastAlbumPalette = palette;
            SetAlbumColorsArray(palette.Roles, immediate);
        }

        void SetAlbumColorsArray(Color[] roles, bool immediate)
        {
            for (int i = 0; i < 5; i++)
            {
                Color c = roles[i % roles.Length];
                albumColors[i] = c;
                Oklab lab = ColorScience.ToOklab(c);
                targetLabs[i] = lab;
                if (immediate) currLabs[i] = lab;
            }
        }

        static void PrepareGradientProfile(LightingBehaviorContext ctx, LightSettings s)
        {
            int count = Math.Max(1, Math.Min(5, ctx.ColorCount));
            ctx.GradientCount = count;
            ctx.GradientCustomStops = s != null && s.CustomStopPositions;
            ctx.GradientDirShift = (s != null ? s.GradientDirection : 0.0) / 360.0;
            double smoothRatio = s != null ? Clamp(s.GradientSmoothness / 100.0, 0.05, 1.0) : 0.70;
            ctx.GradientSmoothInvPower = 1.0 / (0.45 + 0.55 * smoothRatio);

            double sumW = 0;
            for (int i = 0; i < count; i++)
                sumW += Math.Max(0.05, ctx.PaletteWeights[i]);
            ctx.GradientAutoTotalWeight = Math.Max(0.05, sumW);

            if (!ctx.GradientCustomStops) return;

            for (int i = 0; i < count; i++)
            {
                ctx.GradientSortedPos[i] = i == 0 ? s.Color1Position / 100.0
                    : (i == 1 ? s.Color2Position / 100.0
                    : (i == 2 ? s.Color3Position / 100.0
                    : (i == 3 ? s.Color4Position / 100.0 : s.Color5Position / 100.0)));
                ctx.GradientSortedColors[i] = ctx.Palette[i];
                ctx.GradientSortedWeights[i] = Math.Max(0.1, ctx.PaletteWeights[i]);
                ctx.GradientSortOrder[i] = i;
            }

            // Insertion/selection sort in-place on 1..5 items keeps position, color, and weight aligned even on ties.
            for (int i = 0; i < count - 1; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    if (ctx.GradientSortedPos[j] < ctx.GradientSortedPos[i])
                    {
                        double tp = ctx.GradientSortedPos[i];
                        ctx.GradientSortedPos[i] = ctx.GradientSortedPos[j];
                        ctx.GradientSortedPos[j] = tp;

                        Color tc = ctx.GradientSortedColors[i];
                        ctx.GradientSortedColors[i] = ctx.GradientSortedColors[j];
                        ctx.GradientSortedColors[j] = tc;

                        double tw = ctx.GradientSortedWeights[i];
                        ctx.GradientSortedWeights[i] = ctx.GradientSortedWeights[j];
                        ctx.GradientSortedWeights[j] = tw;
                    }
                }
            }
        }

        public LightState Update(AudioFrame audio, LightSettings settings, bool activeAndEnabled, double dt)
        {
            return Update(audio, settings, activeAndEnabled, dt, -1);
        }

        public LightState Update(AudioFrame audio, LightSettings settings, bool activeAndEnabled, double dt, double sharedClockTime)
        {
            return Update(audio, settings, activeAndEnabled, dt, sharedClockTime, null);
        }

        public LightState Update(AudioFrame audio, LightSettings settings, bool activeAndEnabled, double dt, double sharedClockTime, LyricLightCue? lyricCue)
        {
            double safeDt = double.IsNaN(dt) || double.IsInfinity(dt) ? 0.016 : Clamp(dt, 0.001, 0.25);
            if (sharedClockTime >= 0 && !double.IsNaN(sharedClockTime) && !double.IsInfinity(sharedClockTime))
                clockTime = sharedClockTime;
            else
                clockTime += safeDt;

            var s = settings ?? new LightSettings();
            string requestedMode = director.EvaluateSuggestedMode(s, lastAlbumPalette, audio, clockTime);
            string mode = LightSettings.NormalizeMode(requestedMode);
            bool reduced = s.ReducedMotion;

            // Update desired target colors based on ColorMode & user locks/custom hex
            ResolvePaletteTargets(s, audio);

            double crossfadeSec = Math.Max(0.20, Math.Min(3.0, s.TransitionDurationMs / 1000.0));
            // Snapshot the visible mix before the next behavior overwrites the reusable
            // buffer. A second switch mid-fade therefore starts from the last frame.
            if (!activeAndEnabled || reduced) fadeElapsed = fadeDuration = 0;
            else if (lastActiveMode != null && lastActiveMode != mode)
            {
                outgoing.CopyFrom(state.Spatial);
                fadeElapsed = 0;
                fadeDuration = Math.Min(.8, crossfadeSec);
            }
            lastActiveMode = activeAndEnabled ? mode : null;
            double colorAlpha = 1.0 - Math.Exp(-safeDt / (reduced ? .08 : crossfadeSec * .32));
            for (int i = 0; i < 5; i++)
            {
                currLabs[i].L += (targetLabs[i].L - currLabs[i].L) * colorAlpha;
                currLabs[i].A += (targetLabs[i].A - currLabs[i].A) * colorAlpha;
                currLabs[i].B += (targetLabs[i].B - currLabs[i].B) * colorAlpha;
            }
            if (!PaletteMoving())
            {
                for (int i = 0; i < 5; i++) currLabs[i] = targetLabs[i];
            }

            double satScale = Clamp(Sanitize(s.Saturation, 100) / 100.0, 0, 1.8);
            double tempShift = Clamp(Sanitize(s.ColorTemperature, 0) / 100.0, -1, 1);
            colorBriScratch[0] = s.Color1Brightness / 100.0;
            colorBriScratch[1] = s.Color2Brightness / 100.0;
            colorBriScratch[2] = s.Color3Brightness / 100.0;
            colorBriScratch[3] = s.Color4Brightness / 100.0;
            colorBriScratch[4] = s.Color5Brightness / 100.0;

            colorWeightScratch[0] = s.Color1Weight / 100.0;
            colorWeightScratch[1] = s.Color2Weight / 100.0;
            colorWeightScratch[2] = s.Color3Weight / 100.0;
            colorWeightScratch[3] = s.Color4Weight / 100.0;
            colorWeightScratch[4] = s.Color5Weight / 100.0;

            for (int i = 0; i < 5; i++)
            {
                Color raw = ColorScience.FromOklab(currLabs[i]);
                Color adjusted = ColorScience.AdjustColor(raw, satScale, colorBriScratch[i], tempShift);
                state.ActivePalette[i] = adjusted;
                ctx.Palette[i] = adjusted;
                ctx.PaletteWeights[i] = colorWeightScratch[i];
            }
            state.ActiveColorCount = Math.Max(1, Math.Min(5, s.ColorCount));
            ctx.ColorCount = state.ActiveColorCount;

            // Quality tier resolution (Spatial sampling density)
            string effectiveQuality = LightSettings.NormalizeQualityTier(s.QualityTier);
            int pointCount = (effectiveQuality == "Eco" || effectiveQuality == "Performance") ? 16 : ((effectiveQuality == "High" || effectiveQuality == "Ultra") ? 64 : 32);
            state.Spatial.ActivePointCount = pointCount;
            state.QualityPoints = pointCount;

            double brightness = Clamp(Sanitize(s.Brightness, 80) / 100.0, 0, 1);
            double attackSec = Clamp(Sanitize(s.AttackMs, 35), 10, 150) / 1000.0;
            double releaseSec = Clamp(Sanitize(s.ReleaseMs, 240), 80, 600) / 1000.0;
            if (reduced)
            {
                attackSec = Math.Max(0.14, attackSec);
                releaseSec = Math.Max(0.36, releaseSec);
            }

            // Sample delayed/real-time audio envelope & apply LightingOffsetMs cleanly (separate from Lyrics offset)
            double bass, mid, treble, energy, bassOnset, fluxOnset;
            ResolveAudioWithOffset(audio, s, safeDt, out bass, out mid, out treble, out energy, out bassOnset, out fluxOnset);

            // Beat choreography with anti-double-trigger refractory window
            beatRefractorySec = Math.Max(0, beatRefractorySec - safeDt);
            beatAccent *= Math.Exp(-safeDt / (reduced ? 0.24 : 0.14));
            if (audio != null && activeAndEnabled && mode != "Static")
            {
                double beatGain = Clamp(s.BeatStrength / 100.0, 0, 1.5);
                double leadWindow = s.LightingOffsetMs < -15 && audio.EstimatedBpm > 40
                    ? Math.Min(0.45, Math.Abs(s.LightingOffsetMs) / 1000.0 * (audio.EstimatedBpm / 60.0))
                    : 0;
                bool beatPhaseEdge = s.BeatPredictionEnabled && audio.IsBeatLocked && audio.BpmConfidence >= 0.58 && audio.BeatStrength > 0.35
                    && (audio.BeatPhase < 0.08 || (leadWindow > 0 && audio.BeatPhase >= 1.0 - leadWindow));
                bool strongOnset = bassOnset > 0.30;
                if (beatRefractorySec <= 0 && (strongOnset || beatPhaseEdge))
                {
                    double rawPulse = strongOnset ? bassOnset : audio.BeatStrength;
                    beatAccent = Math.Max(beatAccent, Sanitize01(rawPulse * beatGain));
                    beatRefractorySec = 0.22; // Prevents double-trigger on same beat
                }
            }

            ctx.Audio = audio;
            ctx.Settings = s;
            ctx.ClockTime = clockTime;
            ctx.Dt = safeDt;
            ctx.Phase = phase;
            ctx.Bass = bass;
            ctx.Mid = mid;
            ctx.Treble = treble;
            ctx.Energy = energy;
            ctx.BassOnset = bassOnset;
            ctx.FluxOnset = fluxOnset;
            ctx.BeatAccent = beatAccent;
            ctx.SpeedScale = Clamp(s.AnimationSpeed / 100.0, 0.1, 2.5);
            ctx.MotionScale = Clamp(s.MotionIntensity / 100.0, 0, 1.5);
            ctx.FlowDir = s.FlowDirection < 0 ? -1 : 1;
            ctx.ReducedMotion = reduced;
            if (activeAndEnabled && mode != "Static")
            {
                double baseStep = safeDt * ctx.SpeedScale * ctx.MotionScale;
                double step = baseStep * (reduced ? 0.30 : 1.0);
                motionTime += step;
                directionalMotionTime += step * ctx.FlowDir;
                orbitalMotionTime += baseStep * ctx.FlowDir * (reduced ? 0.0 : 1.0);
            }
            ctx.MotionTime = motionTime;
            ctx.DirectionalMotionTime = directionalMotionTime;
            ctx.OrbitalMotionTime = orbitalMotionTime;
            ctx.HasMotionTime = true;
            ctx.WaveWidthScale = Clamp(s.WaveWidth / 100.0, 0.2, 2.0);
            ctx.GlowScale = Clamp(s.GlowIntensity / 100.0, 0, 1.5);
            ctx.Softness = Clamp(s.Softness / 100.0, 0.05, 1.0);
            PrepareGradientProfile(ctx, s);

            double targetLevel = 0;
            double targetGlow = 0.45;
            double phaseRate = 0;
            double effectiveBrightness = brightness;
            bool isStaticSettled = false;

            if (!activeAndEnabled)
            {
                string pausedBeh = s.LightsEnabled ? LightSettings.NormalizePausedBehavior(s.PausedLightBehavior) : "FadeOff";
                if (pausedBeh == "DimStatic")
                {
                    behaviors["Static"].Evaluate(ctx, out targetLevel, out targetGlow, out phaseRate, state.Spatial);
                    effectiveBrightness *= 0.28;
                    isStaticSettled = !IsColorTransitioning && Math.Abs(smoothedLevel - targetLevel) < 0.004;
                }
                else if (pausedBeh == "AmbientIdle")
                {
                    ctx.Energy = ctx.Bass = ctx.Mid = ctx.Treble = ctx.BassOnset = ctx.BeatAccent = 0;
                    behaviors["Ambient"].Evaluate(ctx, out targetLevel, out targetGlow, out phaseRate, state.Spatial);
                    effectiveBrightness *= 0.42;
                }
                else
                {
                    targetLevel = 0;
                    targetGlow = 0.25;
                    state.Spatial.ResetUniform(0, state.ActivePalette[0]);
                }
            }
            else
            {
                ILightingBehavior activeBehavior;
                if (!behaviors.TryGetValue(mode, out activeBehavior))
                    activeBehavior = behaviors["Music Sync"];

                activeBehavior.Evaluate(ctx, out targetLevel, out targetGlow, out phaseRate, state.Spatial);

                // Phase 4.14: Subtle bounded lyrics choreography when LightingFollowsLyrics is enabled.
                if (s.LightingFollowsLyrics && !reduced && ctx.MotionScale > 0.001 && lyricCue.HasValue && lyricCue.Value.Active)
                    ApplySubtleLyricsChoreography(state.Spatial, lyricCue.Value, ref targetLevel, ref targetGlow);

                if (mode == "Static")
                {
                    releaseSec = Math.Min(releaseSec, 0.14);
                    isStaticSettled = !IsColorTransitioning && Math.Abs(smoothedLevel - targetLevel) < 0.004;
                }
                else if (mode == "Cinematic")
                {
                    releaseSec *= 1.35;
                }
            }

            BlendEffect(safeDt);
            targetLevel = Sanitize01(targetLevel);
            targetGlow = Clamp(Sanitize(targetGlow, 0.45), 0.15, 1.0);

            double tau = targetLevel > smoothedLevel ? attackSec : releaseSec;
            double nextLevel = smoothedLevel + (targetLevel - smoothedLevel) * (1.0 - Math.Exp(-safeDt / Math.Max(0.01, tau)));
            double maxUp = (reduced ? 1.3 : 4.0) * safeDt;
            double maxDown = (reduced ? 1.6 : 6.0) * safeDt;
            if (nextLevel - smoothedLevel > maxUp)
                nextLevel = smoothedLevel + maxUp;
            else if (smoothedLevel - nextLevel > maxDown)
                nextLevel = smoothedLevel - maxDown;

            smoothedLevel = Sanitize01(nextLevel);
            smoothedGlow += (targetGlow - smoothedGlow) * (1.0 - Math.Exp(-safeDt / Math.Max(0.04, releaseSec * 0.8)));
            smoothedGlow = Clamp(Sanitize(smoothedGlow, 0.5), 0.15, 1.0);

            if (activeAndEnabled && mode != "Static")
            {
                double safeRate = Sanitize(phaseRate, 0);
                phase = (phase + safeDt * safeRate) % (Math.PI * 2.0);
                if (phase < 0) phase += Math.PI * 2.0;
            }

            state.Mode = mode;
            state.Primary = state.ActivePalette[0];
            state.Secondary = state.ActiveColorCount >= 2 ? state.ActivePalette[1] : state.ActivePalette[0];
            state.Tertiary = state.ActiveColorCount >= 3 ? state.ActivePalette[2] : BuildHarmonicTertiary(state.Primary, state.Secondary);
            state.Phase = phase;
            state.Intensity = Sanitize01(smoothedLevel * effectiveBrightness);
            state.GlowFactor = smoothedGlow;
            state.CoreIntensity = Clamp(s.CoreIntensity / 100.0, 0, 1.5);
            state.InnerGlow = Clamp(s.InnerGlow / 100.0, 0, 1.5);
            state.OuterGlow = Clamp(s.OuterGlow / 100.0, 0, 1.5);
            state.Diffusion = Clamp(s.Diffusion / 100.0, 0, 1.5);
            state.CoreWeight = !activeAndEnabled && string.Equals(s.PausedLightBehavior, "AmbientIdle", StringComparison.Ordinal)
                ? 0.25
                : Clamp(state.Spatial.CoreWeight, 0.05, 1.5);
            state.GlowIntensity = Clamp(s.GlowIntensity / 100.0, 0, 1.5);
            state.Softness = Clamp(s.Softness / 100.0, 0.05, 1.0);
            state.CornerRadius = Clamp(s.CornerRadius, 0, 48);
            state.AmbientBleed = Clamp(s.AmbientBleed / 100.0, 0, 1.0);
            state.IsStaticSettled = isStaticSettled;

            state.EdgeTopMask = s.EdgeTopEnabled ? Clamp(s.EdgeTopIntensity / 100.0, 0, 1) : 0;
            state.EdgeBottomMask = s.EdgeBottomEnabled ? Clamp(s.EdgeBottomIntensity / 100.0, 0, 1) : 0;
            state.EdgeLeftMask = s.EdgeLeftEnabled ? Clamp(s.EdgeLeftIntensity / 100.0, 0, 1) : 0;
            state.EdgeRightMask = s.EdgeRightEnabled ? Clamp(s.EdgeRightIntensity / 100.0, 0, 1) : 0;

            state.Bass = bass;
            state.Mid = mid;
            state.Treble = treble;
            state.BeatPhase = audio != null ? Sanitize01(audio.BeatPhase) : 0;
            state.BeatStrength = audio != null ? Sanitize01(audio.BeatStrength) : 0;
            state.IsBeatLocked = audio != null && audio.IsBeatLocked;
            state.RenderRevision = ComputeRenderRevision(state, s);

            return state;
        }

        void ResolvePaletteTargets(LightSettings s, AudioFrame audio)
        {
            string colorMode = LightSettings.NormalizeColorMode(s.ColorMode, s.Album);
            Color c1, c2, c3, c4, c5;
            if (!ColorScience.TryParseHex(s.CustomColor, out c1)) c1 = albumColors[0];
            if (!ColorScience.TryParseHex(s.SecondColor, out c2)) c2 = albumColors[1];
            if (!ColorScience.TryParseHex(s.Color3, out c3)) c3 = albumColors[2];
            if (!ColorScience.TryParseHex(s.Color4, out c4)) c4 = albumColors[3];
            if (!ColorScience.TryParseHex(s.Color5, out c5)) c5 = albumColors[4];
            customColorScratch[0] = c1;
            customColorScratch[1] = c2;
            customColorScratch[2] = c3;
            customColorScratch[3] = c4;
            customColorScratch[4] = c5;

            if (colorMode == "Custom")
            {
                for (int i = 0; i < 5; i++) targetLabs[i] = ColorScience.ToOklab(customColorScratch[i]);
            }
            else if (colorMode == "Monochrome")
            {
                Color anchor = (s.LockedColorMask & 1) != 0 ? customColorScratch[0] : albumColors[0];
                targetLabs[0] = ColorScience.ToOklab(anchor);
                targetLabs[1] = ColorScience.ToOklab(ColorScience.AdjustColor(anchor, 0.75, 0.72, 0));
                targetLabs[2] = ColorScience.ToOklab(ColorScience.AdjustColor(anchor, 0.55, 1.24, 0));
                targetLabs[3] = ColorScience.ToOklab(ColorScience.AdjustColor(anchor, 0.35, 1.38, 0));
                targetLabs[4] = ColorScience.ToOklab(ColorScience.AdjustColor(anchor, 0.60, 0.50, 0));
            }
            else if (colorMode == "Hybrid")
            {
                for (int i = 0; i < 5; i++)
                {
                    bool locked = (s.LockedColorMask & (1 << i)) != 0;
                    targetLabs[i] = ColorScience.ToOklab(locked ? customColorScratch[i] : albumColors[i]);
                }
            }
            else if (colorMode == "Adaptive")
            {
                double e = audio != null ? Sanitize01(audio.Energy) : 0;
                double shift = e * 0.45;
                for (int i = 0; i < 5; i++)
                {
                    bool locked = (s.LockedColorMask & (1 << i)) != 0;
                    Color baseCol = locked ? customColorScratch[i] : albumColors[i];
                    Color altCol = albumColors[(i + 2) % 5];
                    targetLabs[i] = ColorScience.ToOklab(ColorScience.LerpOklab(baseCol, altCol, shift));
                }
            }
            else // AlbumAuto
            {
                for (int i = 0; i < 5; i++)
                {
                    bool locked = (s.LockedColorMask & (1 << i)) != 0;
                    targetLabs[i] = ColorScience.ToOklab(locked ? customColorScratch[i] : albumColors[i]);
                }
            }
        }

        void ResolveAudioWithOffset(
            AudioFrame audio,
            LightSettings s,
            double dt,
            out double bass,
            out double mid,
            out double treble,
            out double energy,
            out double bassOnset,
            out double fluxOnset)
        {
            double rawBass = audio != null ? Sanitize01(audio.Bass * (s.BassSensitivity / 100.0)) : 0;
            double rawMid = audio != null ? Sanitize01(audio.Mid * (s.MidSensitivity / 100.0)) : 0;
            double rawTreble = audio != null ? Sanitize01(audio.Treble * (s.TrebleSensitivity / 100.0)) : 0;
            double rawEnergy = audio != null ? Sanitize01(rawBass * 0.44 + rawMid * 0.36 + rawTreble * 0.20) : 0;
            double rawBassOnset = audio != null ? Sanitize01(audio.BassOnset * (s.BassSensitivity / 100.0)) : 0;
            double rawFluxOnset = audio != null ? Sanitize01(audio.FluxOnset) : 0;

            adaptiveEnergyAvg += (rawEnergy - adaptiveEnergyAvg) * (1.0 - Math.Exp(-dt / 4.0));

            delayRing[delayWrite] = new DelayedAudioSample
            {
                Time = clockTime,
                Bass = rawBass,
                Mid = rawMid,
                Treble = rawTreble,
                Energy = rawEnergy,
                BassOnset = rawBassOnset,
                FluxOnset = rawFluxOnset
            };
            delayWrite = (delayWrite + 1) % DelayRingSize;
            if (delayCount < DelayRingSize) delayCount++;

            if (s.LightingOffsetMs > 10 && delayCount > 1)
            {
                double targetTime = clockTime - s.LightingOffsetMs / 1000.0;
                int bestIdx = (delayWrite - 1 + DelayRingSize) % DelayRingSize;
                double bestDiff = double.MaxValue;
                for (int i = 0; i < delayCount; i++)
                {
                    int idx = (delayWrite - 1 - i + DelayRingSize) % DelayRingSize;
                    double diff = Math.Abs(delayRing[idx].Time - targetTime);
                    if (diff < bestDiff) { bestDiff = diff; bestIdx = idx; }
                }
                var d = delayRing[bestIdx];
                bass = d.Bass;
                mid = d.Mid;
                treble = d.Treble;
                energy = d.Energy;
                bassOnset = d.BassOnset;
                fluxOnset = d.FluxOnset;
                return;
            }

            bass = rawBass;
            mid = rawMid;
            treble = rawTreble;
            energy = rawEnergy;
            bassOnset = rawBassOnset;
            fluxOnset = rawFluxOnset;
        }

        static Color BuildHarmonicTertiary(Color a, Color b)
        {
            return ColorScience.LerpOklab(a, b, 0.5);
        }

        static ulong ComputeRenderRevision(LightState st, LightSettings s)
        {
            ulong h = 14695981039346656037UL;
            h = FnvMix(h, st.Mode != null ? (ulong)st.Mode.GetHashCode() : 0UL);
            h = FnvMix(h, (ulong)st.ActiveColorCount);
            h = FnvMix(h, (ulong)st.QualityPoints);
            h = FnvMix(h, st.IsStaticSettled ? 1UL : 0UL);
            for (int i = 0; i < 5; i++)
            {
                Color c = st.ActivePalette[i];
                h = FnvMix(h, ((ulong)c.R << 16) | ((ulong)c.G << 8) | c.B);
            }
            h = FnvMix(h, (ulong)Math.Round(st.Intensity * 2048.0));
            h = FnvMix(h, (ulong)Math.Round(st.GlowFactor * 1024.0));
            h = FnvMix(h, (ulong)Math.Round(st.CornerRadius * 64.0));
            h = FnvMix(h, (ulong)Math.Round(st.CoreIntensity * 512.0));
            h = FnvMix(h, (ulong)Math.Round(st.InnerGlow * 512.0));
            h = FnvMix(h, (ulong)Math.Round(st.OuterGlow * 512.0));
            h = FnvMix(h, (ulong)Math.Round(st.Diffusion * 512.0));
            h = FnvMix(h, (ulong)Math.Round(st.CoreWeight * 512.0));
            h = FnvMix(h, (ulong)Math.Round(st.GlowIntensity * 512.0));
            h = FnvMix(h, (ulong)Math.Round(st.Softness * 512.0));
            h = FnvMix(h, (ulong)Math.Round(st.AmbientBleed * 512.0));
            h = FnvMix(h, (ulong)Math.Round(st.EdgeTopMask * 512.0));
            h = FnvMix(h, (ulong)Math.Round(st.EdgeBottomMask * 512.0));
            h = FnvMix(h, (ulong)Math.Round(st.EdgeLeftMask * 512.0));
            h = FnvMix(h, (ulong)Math.Round(st.EdgeRightMask * 512.0));

            if (s != null)
            {
                h = FnvMix(h, (ulong)Math.Round(s.Thickness * 64.0));
                h = FnvMix(h, (ulong)Math.Round(s.Width * 64.0));
                h = FnvMix(h, (ulong)Math.Round(s.Saturation * 16.0));
                h = FnvMix(h, (ulong)(Math.Round(s.ColorTemperature) + 200));
                h = FnvMix(h, (ulong)Math.Round(s.GradientDirection * 16.0));
                h = FnvMix(h, (ulong)Math.Round(s.GradientSmoothness * 16.0));
                h = FnvMix(h, s.CustomStopPositions ? 1UL : 0UL);
                h = FnvMix(h, (ulong)Math.Round(s.Color1Weight * 8.0));
                h = FnvMix(h, (ulong)Math.Round(s.Color2Weight * 8.0));
                h = FnvMix(h, (ulong)Math.Round(s.Color3Weight * 8.0));
                h = FnvMix(h, (ulong)Math.Round(s.Color4Weight * 8.0));
                h = FnvMix(h, (ulong)Math.Round(s.Color5Weight * 8.0));
                h = FnvMix(h, (ulong)Math.Round(s.Color1Position * 16.0));
                h = FnvMix(h, (ulong)Math.Round(s.Color2Position * 16.0));
                h = FnvMix(h, (ulong)Math.Round(s.Color3Position * 16.0));
                h = FnvMix(h, (ulong)Math.Round(s.Color4Position * 16.0));
                h = FnvMix(h, (ulong)Math.Round(s.Color5Position * 16.0));
            }

            int nPts = Math.Max(8, Math.Min(SpatialLightProfile.MaxPoints, st.Spatial.ActivePointCount));
            int stride = Math.Max(1, nPts / 8);
            for (int i = 0; i < nPts; i += stride)
            {
                var pt = st.Spatial.Points[i];
                h = FnvMix(h, ((ulong)pt.Color.R << 16) | ((ulong)pt.Color.G << 8) | pt.Color.B);
                h = FnvMix(h, (ulong)Math.Round(pt.Intensity * 512.0));
                h = FnvMix(h, (ulong)Math.Round(pt.Thickness * 256.0));
                h = FnvMix(h, (ulong)Math.Round(pt.GlowRadius * 256.0));
            }
            return h;
        }

        static ulong FnvMix(ulong hash, ulong val)
        {
            hash ^= val;
            hash *= 1099511628211UL;
            return hash;
        }

        static double Sanitize(double v, double fallback)
        {
            return double.IsNaN(v) || double.IsInfinity(v) ? fallback : v;
        }

        static double Sanitize01(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v) || v <= 0) return 0;
            return v >= 1.0 ? 1.0 : v;
        }

        static double Clamp(double value, double min, double max)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        // Bounded (<12%) gentle regional accent driven by active lyric cues; never flashes per word or breaks brightness limits.
        static void ApplySubtleLyricsChoreography(SpatialLightProfile spatial, LyricLightCue cue, ref double targetLevel, ref double targetGlow)
        {
            if (spatial == null || spatial.ActivePointCount <= 0) return;
            double strength = Math.Max(0, Math.Min(0.12, cue.PulseStrength * 0.22 + cue.BreathAmount * 0.14));
            if (strength <= 0.004) return;

            double anchor = PerimeterGeometry.Wrap01(cue.AnchorPerimeterT);
            int n = spatial.ActivePointCount;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)n;
                double d = LightingBehaviorUtil.RingDistance(t, anchor);
                double w = Math.Exp(-(d * d) / 0.018);
                if (w > 0.02)
                {
                    var pt = spatial.Points[i];
                    pt.Intensity = Math.Min(1.25, pt.Intensity + strength * w);
                    pt.GlowRadius = Math.Min(2.0, pt.GlowRadius + strength * 0.45 * w);
                    if (cue.AccentColor.A > 0)
                        pt.Color = ColorScience.LerpOklab(pt.Color, cue.AccentColor, strength * 1.4 * w);
                    spatial.Points[i] = pt;
                }
            }
            targetLevel = Math.Min(1.0, targetLevel + strength * 0.35);
            targetGlow = Math.Min(1.0, targetGlow + strength * 0.40);
            spatial.SyncEdgeSummaries();
        }
    }
}
