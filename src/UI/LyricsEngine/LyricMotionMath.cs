using System;
using Ahenk.Domain;

namespace Ahenk.UI.LyricsEngine
{
    internal enum MotionCurveType
    {
        SmoothStep,
        SmootherStep,
        CubicEaseOut,
        QuinticEaseOut,
        CriticallyDampedSpring,
        SubtleOvershoot
    }

    internal enum MotionDirection
    {
        BottomUp,
        TopDown,
        DepthForward,
        HorizontalSweep,
        RadialExpand,
        CalmStatic
    }

    internal sealed class MotionEnvelope
    {
        public double EntranceMs { get; set; }
        public double ReleaseMs { get; set; }
        public double LineTransitionMs { get; set; }
        public double SceneCrossfadeMs { get; set; }
        public double ActiveScale { get; set; }
        public double SecondaryScale { get; set; }
        public bool AllowAnticipation { get; set; }
        public bool AllowFollowThrough { get; set; }
    }

    internal sealed class LyricTransition
    {
        public MotionCurveType Curve { get; set; }
        public double DurationSec { get; set; }
        public double DelaySec { get; set; }

        public double Evaluate(double elapsedSec, bool reducedMotion)
        {
            if (reducedMotion) return elapsedSec >= 0 ? 1.0 : 0.0;
            double dur = Math.Max(0.01, DurationSec);
            double u = LyricMotionMath.Clamp01((elapsedSec - DelaySec) / dur);
            return LyricMotionMath.EvaluateCurve(Curve, u);
        }
    }

    internal sealed class MotionProfile
    {
        public LyricStyleId Style { get; set; }
        public MotionCurveType EntranceCurve { get; set; }
        public MotionCurveType ExitCurve { get; set; }
        public MotionDirection Direction { get; set; }
        public MotionEnvelope Envelope { get; set; }
        public double MotionIntensityScale { get; set; }

        public static MotionProfile ForStyle(LyricStyleId style)
        {
            switch (style)
            {
                case LyricStyleId.Constellation:
                    return Build(style, MotionCurveType.CriticallyDampedSpring, MotionCurveType.SmootherStep, MotionDirection.DepthForward, 200, 360, 460, 650, 1.09, 0.78, true, true, 0.95);
                case LyricStyleId.Cinematic:
                    return Build(style, MotionCurveType.QuinticEaseOut, MotionCurveType.SmootherStep, MotionDirection.BottomUp, 220, 420, 520, 750, 1.06, 0.82, true, true, 0.85);
                case LyricStyleId.FloatingWords:
                    return Build(style, MotionCurveType.CriticallyDampedSpring, MotionCurveType.SmoothStep, MotionDirection.DepthForward, 240, 400, 480, 680, 1.11, 0.72, true, true, 1.0);
                case LyricStyleId.FocusLens:
                    return Build(style, MotionCurveType.CriticallyDampedSpring, MotionCurveType.SmootherStep, MotionDirection.DepthForward, 180, 320, 400, 600, 1.08, 0.74, false, true, 0.80);
                case LyricStyleId.KineticTypography:
                    return Build(style, MotionCurveType.SubtleOvershoot, MotionCurveType.CubicEaseOut, MotionDirection.HorizontalSweep, 140, 260, 320, 500, 1.10, 0.84, true, true, 1.0);
                case LyricStyleId.LiquidLyrics:
                    return Build(style, MotionCurveType.SmootherStep, MotionCurveType.SmootherStep, MotionDirection.BottomUp, 260, 460, 560, 760, 1.07, 0.78, true, true, 0.90);
                case LyricStyleId.Orbit:
                    return Build(style, MotionCurveType.CriticallyDampedSpring, MotionCurveType.SmootherStep, MotionDirection.RadialExpand, 220, 380, 460, 640, 1.08, 0.76, false, true, 0.85);
                case LyricStyleId.Dialogue:
                    return Build(style, MotionCurveType.QuinticEaseOut, MotionCurveType.SmoothStep, MotionDirection.BottomUp, 200, 340, 440, 600, 1.04, 0.86, false, false, 0.75);
                case LyricStyleId.Echo:
                    return Build(style, MotionCurveType.CubicEaseOut, MotionCurveType.QuinticEaseOut, MotionDirection.RadialExpand, 160, 340, 400, 580, 1.10, 0.76, false, true, 0.95);
                case LyricStyleId.AlbumCanvas:
                    return Build(style, MotionCurveType.SmootherStep, MotionCurveType.SmootherStep, MotionDirection.BottomUp, 240, 420, 540, 820, 1.05, 0.84, false, false, 0.70);
                case LyricStyleId.Minimal:
                    return Build(style, MotionCurveType.SmoothStep, MotionCurveType.SmoothStep, MotionDirection.CalmStatic, 180, 280, 340, 520, 1.03, 0.76, false, false, 0.40);
                default: // AhenkSignature
                    return Build(style, MotionCurveType.CriticallyDampedSpring, MotionCurveType.SmootherStep, MotionDirection.BottomUp, 190, 360, 440, 650, 1.09, 0.78, true, true, 0.90);
            }
        }

        static MotionProfile Build(
            LyricStyleId style,
            MotionCurveType ent,
            MotionCurveType ex,
            MotionDirection dir,
            double entMs,
            double relMs,
            double lineMs,
            double sceneMs,
            double actScale,
            double secScale,
            bool ant,
            bool fol,
            double intensity)
        {
            return new MotionProfile
            {
                Style = style,
                EntranceCurve = ent,
                ExitCurve = ex,
                Direction = dir,
                MotionIntensityScale = intensity,
                Envelope = new MotionEnvelope
                {
                    EntranceMs = entMs,
                    ReleaseMs = relMs,
                    LineTransitionMs = lineMs,
                    SceneCrossfadeMs = sceneMs,
                    ActiveScale = actScale,
                    SecondaryScale = secScale,
                    AllowAnticipation = ant,
                    AllowFollowThrough = fol
                }
            };
        }
    }

    internal static class MotionChoreography
    {
        public static double ComputeStaggeredFactor(int indexOffset, double arrivalProgress, int maxStep)
        {
            double stagger = Math.Abs(indexOffset) * 0.09;
            return LyricMotionMath.Clamp01((arrivalProgress - stagger) / Math.Max(0.25, 1.0 - stagger));
        }

        public static double ComputeTempoAdaptedEntranceSec(double gapBeforeSec, MotionEnvelope env, double speedScale, double softnessNorm, bool reducedMotion)
        {
            double minSec = reducedMotion ? 0.08 : Math.Max(0.11, (env != null ? env.EntranceMs : 160.0) / 1000.0 * 0.68);
            double maxSec = reducedMotion ? 0.18 : Math.Min(0.32, (env != null ? env.EntranceMs : 260.0) / 1000.0 * 1.20);
            double spd = LyricMotionMath.Clamp(speedScale, 0.45, 2.0);
            return LyricMotionMath.ComputeAdaptiveDuration(gapBeforeSec, minSec / spd, maxSec / spd, softnessNorm, reducedMotion);
        }
    }

    internal enum LyricWordLifecyclePhase
    {
        Hidden,
        Anticipation,
        Arrival,
        Active,
        Sustain,
        Release,
        Exit
    }

    // Pure deterministic motion curves & lifecycle evaluators for the 6-stage AHENK word motion language:
    // Anticipation -> Arrival (completing cleanly AT cue.At) -> Active -> Sustain -> Release -> Exit.
    // All curves depend strictly on MediaTime & cue intervals (frame-rate independent, seek safe, pause safe).
    internal static class LyricMotionMath
    {
        public static double Clamp(double v, double min, double max)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return min;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        public static double Clamp01(double v)
        {
            return Clamp(v, 0.0, 1.0);
        }

        public static double Lerp(double a, double b, double t)
        {
            return a + (b - a) * Clamp01(t);
        }

        public static double SmoothStep(double x)
        {
            double t = Clamp01(x);
            return t * t * (3.0 - 2.0 * t);
        }

        // Quintic C2-continuous easing for gentle camera pans & lyrical drift.
        public static double SmootherStep(double x)
        {
            double t = Clamp01(x);
            return t * t * t * (t * (t * 6.0 - 15.0) + 10.0);
        }

        public static double EaseOutCubic(double x)
        {
            double inv = 1.0 - Clamp01(x);
            return 1.0 - inv * inv * inv;
        }

        public static double EaseOutQuint(double x)
        {
            double inv = 1.0 - Clamp01(x);
            double inv2 = inv * inv;
            return 1.0 - inv2 * inv2 * inv;
        }

        // Gentle deterministic overshoot peaking near ~1.035 before settling cleanly at 1.0.
        public static double SubtleOvershoot(double x)
        {
            double t = Clamp01(x);
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            const double s = 0.65;
            double p = t - 1.0;
            return 1.0 + p * p * ((s + 1.0) * p + s);
        }

        public static double EvaluateCurve(MotionCurveType curve, double u)
        {
            switch (curve)
            {
                case MotionCurveType.SmootherStep: return SmootherStep(u);
                case MotionCurveType.CubicEaseOut: return EaseOutCubic(u);
                case MotionCurveType.QuinticEaseOut: return EaseOutQuint(u);
                case MotionCurveType.CriticallyDampedSpring: return CriticallyDampedSpring(u, 5.8);
                case MotionCurveType.SubtleOvershoot: return SubtleOvershoot(u);
                default: return SmoothStep(u);
            }
        }

        public static double EaseInOutCubic(double x)
        {
            double t = Clamp01(x);
            return t < 0.5 ? 4.0 * t * t * t : 1.0 - Math.Pow(-2.0 * t + 2.0, 3.0) * 0.5;
        }

        // Analytic critically damped spring approach from 0 -> 1 over normalized u in [0,1].
        // Zero overshoot & completely deterministic regardless of frame delta!
        public static double CriticallyDampedSpring(double u, double stiffness)
        {
            double t = Clamp01(u);
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            double w = Math.Max(3.0, Math.Min(12.0, stiffness));
            double raw = 1.0 - (1.0 + w * t) * Math.Exp(-w * t);
            double maxRaw = 1.0 - (1.0 + w) * Math.Exp(-w);
            return maxRaw > 1e-6 ? Clamp01(raw / maxRaw) : t;
        }

        // Scales motion duration dynamically to tempo/cue spacing:
        // Fast rap intervals (e.g. 0.12s) compress to 70-110ms so cues never lag or collide.
        // Normal lines use 160-350ms; wide ballad gaps expand softly up to ~550-650ms.
        public static double ComputeAdaptiveDuration(double gapBeforeSec, double minSec, double maxSec, double softnessNorm, bool reducedMotion)
        {
            double gap = double.IsNaN(gapBeforeSec) || double.IsInfinity(gapBeforeSec) ? 1.0 : Math.Max(0.05, gapBeforeSec);
            double lo = reducedMotion ? minSec * 0.75 : minSec;
            double hi = reducedMotion ? maxSec * 0.55 : maxSec;
            double softScale = 0.65 + 0.55 * Clamp01(softnessNorm);
            double raw = gap * 0.48 * softScale;
            double bounded = Clamp(raw, lo, Math.Min(hi, Math.Max(lo, gap * 0.88)));
            return bounded;
        }

        public static LyricWordLifecyclePhase ClassifyPhase(
            double mediaTime,
            double cueAt,
            double cueEnd,
            double prevCueAt,
            bool reducedMotion,
            double softnessNorm,
            out double phaseProgress)
        {
            phaseProgress = 0;
            double arrivalDur = ComputeAdaptiveDuration(cueAt - prevCueAt, 0.07, 0.42, softnessNorm, reducedMotion);
            double anticipationStart = cueAt - Math.Min(1.35, arrivalDur + 0.65);

            if (mediaTime < anticipationStart)
                return LyricWordLifecyclePhase.Hidden;

            double arrivalStart = cueAt - arrivalDur;
            if (mediaTime < arrivalStart)
            {
                phaseProgress = Clamp01((mediaTime - anticipationStart) / Math.Max(0.05, arrivalStart - anticipationStart));
                return LyricWordLifecyclePhase.Anticipation;
            }

            if (mediaTime < cueAt)
            {
                phaseProgress = Clamp01((mediaTime - arrivalStart) / Math.Max(0.02, arrivalDur));
                return LyricWordLifecyclePhase.Arrival;
            }

            double safeEnd = double.IsInfinity(cueEnd) ? (cueAt + 5.0) : Math.Max(cueAt + 0.04, cueEnd);
            double activeSpan = safeEnd - cueAt;
            if (mediaTime <= safeEnd)
            {
                phaseProgress = Clamp01((mediaTime - cueAt) / Math.Max(0.04, activeSpan));
                return (activeSpan > 1.8 && phaseProgress > 0.35) ? LyricWordLifecyclePhase.Sustain : LyricWordLifecyclePhase.Active;
            }

            double exitAge = mediaTime - safeEnd;
            double releaseDur = reducedMotion ? 0.25 : 0.45;
            if (exitAge <= releaseDur)
            {
                phaseProgress = Clamp01(exitAge / releaseDur);
                return LyricWordLifecyclePhase.Release;
            }

            double fadeOutDur = 1.65;
            if (exitAge <= releaseDur + fadeOutDur)
            {
                phaseProgress = Clamp01((exitAge - releaseDur) / fadeOutDur);
                return LyricWordLifecyclePhase.Exit;
            }

            return LyricWordLifecyclePhase.Hidden;
        }
    }
}
