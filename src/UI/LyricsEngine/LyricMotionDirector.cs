using System;

namespace Ahenk.UI.LyricsEngine
{
    internal enum MotionCurve
    {
        Smooth,
        Spring,
        Whisper,
        Mechanical
    }

    internal sealed class DirectorMotionProfile
    {
        public MotionCurve Curve { get; set; }
        public double EnterDurationSec { get; set; }
        public double SettleDurationSec { get; set; }
        public double ReleaseDurationSec { get; set; }
        public double OvershootAmount { get; set; }
        public double StaggerStepSec { get; set; }
        public double CameraAmplitude { get; set; }

        public static DirectorMotionProfile Editorial()
        {
            return new DirectorMotionProfile
            {
                Curve = MotionCurve.Whisper,
                EnterDurationSec = 0.24,
                SettleDurationSec = 0.28,
                ReleaseDurationSec = 0.42,
                OvershootAmount = 0.015,
                StaggerStepSec = 0.025,
                CameraAmplitude = 0.35
            };
        }

        public static DirectorMotionProfile Messenger()
        {
            return new DirectorMotionProfile
            {
                Curve = MotionCurve.Spring,
                EnterDurationSec = 0.20,
                SettleDurationSec = 0.24,
                ReleaseDurationSec = 0.40,
                OvershootAmount = 0.06,
                StaggerStepSec = 0.032,
                CameraAmplitude = 0.20
            };
        }

        public static DirectorMotionProfile Kinetic()
        {
            return new DirectorMotionProfile
            {
                Curve = MotionCurve.Spring,
                EnterDurationSec = 0.16,
                SettleDurationSec = 0.22,
                ReleaseDurationSec = 0.36,
                OvershootAmount = 0.085,
                StaggerStepSec = 0.022,
                CameraAmplitude = 0.70
            };
        }

        public static DirectorMotionProfile CodeFlow()
        {
            return new DirectorMotionProfile
            {
                Curve = MotionCurve.Mechanical,
                EnterDurationSec = 0.14,
                SettleDurationSec = 0.16,
                ReleaseDurationSec = 0.28,
                OvershootAmount = 0.01,
                StaggerStepSec = 0.018,
                CameraAmplitude = 0.15
            };
        }
    }

    internal struct LyricTransitionContext
    {
        public double EnterProgress;
        public double SettleScale;
        public double ActiveEmphasis;
        public double ReleaseProgress;
        public double StaggerOffsetY;
        public double StaggerOpacity;
        public double CameraDriftX;
        public double CameraDriftY;
        public bool IsSnapFrame;
    }

    // Shared Phase 9.6 deterministic, media-time-derived motion engine.
    // All curves depend strictly on EffectiveLyricTime / cue timestamps (never dt / FPS),
    // ensuring bit-consistent visuals at 30, 60, 120, 144, 165, and 180 Hz while pausing cleanly.
    internal static class LyricMotionDirector
    {
        public static double Clamp01(double v)
        {
            return v <= 0 ? 0 : (v >= 1 ? 1 : v);
        }

        public static double SmoothStep(double t)
        {
            double x = Clamp01(t);
            return x * x * (3.0 - 2.0 * x);
        }

        public static double CubicEaseOut(double t)
        {
            double x = Clamp01(t);
            double inv = 1.0 - x;
            return 1.0 - inv * inv * inv;
        }

        public static double ExponentialSettle(double ageSec, double tauSec)
        {
            if (ageSec <= 0) return 0;
            if (tauSec <= 0.002) return 1.0;
            return 1.0 - Math.Exp(-ageSec / tauSec);
        }

        // Critically/slightly underdamped spring curve normalized to [0..1] at t >= 1,
        // with strictly bounded overshoot for crisp entry without jitter.
        public static double EvaluateCurve(double progress, MotionCurve curve, double overshoot, bool reducedMotion)
        {
            double t = Clamp01(progress);
            if (reducedMotion || curve == MotionCurve.Mechanical)
                return t;
            if (t >= 1.0) return 1.0;
            if (curve == MotionCurve.Whisper)
                return SmoothStep(t);
            if (curve == MotionCurve.Smooth)
                return CubicEaseOut(t);

            // Spring curve: fast initial velocity, controlled harmonic settle.
            double safeOver = Math.Max(0, Math.Min(0.14, overshoot));
            double decayed = Math.Exp(-6.2 * t);
            double spring = 1.0 - decayed * Math.Cos(Math.PI * 1.45 * t);
            double bump = safeOver * Math.Sin(Math.PI * t) * Math.Exp(-3.0 * t);
            double raw = spring + bump;
            return Math.Max(0, Math.Min(1.0 + safeOver, raw));
        }

        public static LyricTransitionContext EvaluateLineTransition(
            LyricFrameContext ctx,
            double lineAt,
            double lineEnd,
            int itemIndex,
            DirectorMotionProfile profile)
        {
            var result = new LyricTransitionContext();
            if (ctx == null)
            {
                result.EnterProgress = 1.0;
                result.SettleScale = 1.0;
                result.StaggerOpacity = 1.0;
                return result;
            }

            DirectorMotionProfile p = profile ?? DirectorMotionProfile.Editorial();
            bool snap = ctx.ReducedMotion || ctx.IsSeeking;
            result.IsSnapFrame = snap;

            double speed = Math.Max(0.45, Math.Min(1.8, ctx.Typography != null ? ctx.Typography.MotionSpeed : 1.0));
            double t = ctx.EffectiveLyricTime;
            double age = Math.Max(0, t - lineAt);
            double enterDur = Math.Max(0.06, p.EnterDurationSec / speed);

            if (snap)
            {
                result.EnterProgress = 1.0;
                result.SettleScale = 1.0;
                result.StaggerOffsetY = 0;
                result.StaggerOpacity = 1.0;
                result.ActiveEmphasis = ctx.ActiveLineIndex >= 0 ? 1.0 : 0.0;
                result.ReleaseProgress = ctx.ReleaseProgress;
                return result;
            }

            double rawEnter = Clamp01(age / enterDur);
            double easedEnter = EvaluateCurve(rawEnter, p.Curve, p.OvershootAmount, false);
            result.EnterProgress = Clamp01(easedEnter);

            double overshootDelta = (easedEnter - 1.0);
            result.SettleScale = 1.0 + overshootDelta * 0.45;

            int safeIdx = Math.Max(0, Math.Min(8, itemIndex));
            double staggerDelay = safeIdx * p.StaggerStepSec;
            double staggerT = Clamp01((age - staggerDelay) / Math.Max(0.08, enterDur));
            double staggerEase = EvaluateCurve(staggerT, p.Curve, p.OvershootAmount * 0.5, false);
            result.StaggerOpacity = Clamp01(staggerEase);
            result.StaggerOffsetY = (1.0 - Clamp01(staggerEase)) * 10.0;

            double dur = double.IsInfinity(lineEnd) || lineEnd <= lineAt ? 3.5 : (lineEnd - lineAt);
            result.ActiveEmphasis = Clamp01(age / Math.Max(0.08, Math.Min(0.28, dur * 0.35)));
            result.ReleaseProgress = t >= lineEnd && !double.IsInfinity(lineEnd)
                ? Clamp01((t - lineEnd) / Math.Max(0.10, p.ReleaseDurationSec))
                : 0.0;

            double camAmp = p.CameraAmplitude * (ctx.Typography != null ? ctx.Typography.CameraMovement : 0.75);
            if (ctx.Direction != null) camAmp *= ctx.Direction.MotionScale;
            result.CameraDriftX = Math.Sin(t * 0.65) * 4.5 * camAmp;
            result.CameraDriftY = Math.Cos(t * 0.48) * 3.0 * camAmp;
            return result;
        }

        public static LyricTransitionContext EvaluateWordTransition(
            LyricFrameContext ctx,
            double wordStart,
            double wordEnd,
            bool hasExplicitEnd,
            int wordIndex,
            DirectorMotionProfile profile)
        {
            var result = new LyricTransitionContext();
            if (ctx == null)
            {
                result.EnterProgress = 1.0;
                result.SettleScale = 1.0;
                result.StaggerOpacity = 1.0;
                return result;
            }

            DirectorMotionProfile p = profile ?? DirectorMotionProfile.Kinetic();
            bool snap = ctx.ReducedMotion || ctx.IsSeeking;
            result.IsSnapFrame = snap;

            double t = ctx.EffectiveLyricTime;
            bool semanticActive = LyricTimingPolicy.IsCueSemanticallyActive(t, wordStart, wordEnd, hasExplicitEnd);
            if (snap)
            {
                result.EnterProgress = semanticActive ? 1.0 : 0.0;
                result.SettleScale = 1.0;
                result.ActiveEmphasis = semanticActive ? 1.0 : 0.0;
                result.StaggerOpacity = 1.0;
                result.ReleaseProgress = (!semanticActive && hasExplicitEnd && t >= wordEnd) ? 1.0 : 0.0;
                return result;
            }

            double age = t - wordStart;
            double settleDur = Math.Max(0.06, p.SettleDurationSec / Math.Max(0.45, Math.Min(1.8, ctx.Typography != null ? ctx.Typography.MotionSpeed : 1.0)));

            if (age < 0)
            {
                result.EnterProgress = 0;
                result.SettleScale = 1.0;
                result.ActiveEmphasis = 0;
                result.StaggerOpacity = 0.85;
                return result;
            }

            double curve = EvaluateCurve(age / settleDur, p.Curve, p.OvershootAmount, false);
            result.EnterProgress = Clamp01(curve);
            result.SettleScale = 1.0 + Math.Max(-0.04, (curve - 1.0) * 0.55);
            result.ActiveEmphasis = semanticActive ? Clamp01(curve) : 0.0;
            result.StaggerOpacity = 1.0;

            if (!semanticActive && hasExplicitEnd && t >= wordEnd)
                result.ReleaseProgress = Clamp01((t - wordEnd) / Math.Max(0.08, p.ReleaseDurationSec));

            return result;
        }
    }
}
