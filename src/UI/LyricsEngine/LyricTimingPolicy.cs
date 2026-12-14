using System;

namespace Ahenk.UI.LyricsEngine
{
    internal enum LyricPlaybackPhase
    {
        BeforeFirstCue,
        Entering,
        Active,
        Holding,
        Releasing,
        InterWordSilence,
        InterLineSilence,
        InstrumentalBreak,
        Completed
    }

    internal struct LyricCueInfo
    {
        public double At;
        public double ExplicitEnd;
        public bool HasExplicitEnd;
        public double NextAt;
        public bool NextIsSilenceMarker;
        public bool IsLastCue;
        public bool IsLineLevel;
    }

    // Shared timing rules across all lyric renderers:
    // 1. Preparation & Arrival finish cleanly AT cue.At (never lagging behind vocal onset).
    // 2. Active semantic state obeys half-open interval [At, ExplicitEnd) whenever ExplicitEnd is specified.
    // 3. Visual opacity/release fade is decoupled from semantic active status so faded trailing text never claims to be active.
    internal static class LyricTimingPolicy
    {
        public static bool IsCueSemanticallyActive(double mediaTime, double start, double end, bool hasExplicitEnd)
        {
            if (mediaTime < start) return false;
            if (hasExplicitEnd && !double.IsInfinity(end))
                return end > start ? mediaTime < end : false;
            return true;
        }

        public static double EvaluateReleaseProgress(double mediaTime, double explicitEnd, double releaseDur)
        {
            if (double.IsInfinity(explicitEnd) || mediaTime <= explicitEnd) return 0.0;
            return LyricMotionMath.Clamp01((mediaTime - explicitEnd) / Math.Max(0.05, releaseDur));
        }

        public static bool IsCueEntering(double mediaTime, double cueAt, double windowSec)
        {
            return mediaTime < cueAt && (cueAt - mediaTime) <= Math.Max(0.05, windowSec);
        }
        public static double ComputeArrivalProgress(double mediaTime, double cueAt, double prevCueAt, bool reducedMotion)
        {
            return ComputeArrivalProgress(mediaTime, cueAt, prevCueAt, reducedMotion, 0.65);
        }

        public static double ComputeArrivalProgress(double mediaTime, double cueAt, double prevCueAt, bool reducedMotion, double softnessNorm)
        {
            double gapBefore = double.IsNaN(prevCueAt) ? 1.0 : Math.Max(0.05, cueAt - prevCueAt);
            double arrivalDur = LyricMotionMath.ComputeAdaptiveDuration(gapBefore, 0.07, 0.42, softnessNorm, reducedMotion);
            double startMoveAt = cueAt - arrivalDur;
            if (mediaTime <= startMoveAt) return 0.0;
            if (mediaTime >= cueAt) return 1.0;
            return LyricMotionMath.CriticallyDampedSpring((mediaTime - startMoveAt) / Math.Max(0.01, arrivalDur), reducedMotion ? 8.5 : 5.5);
        }

        // Move only at the tail of a cue. Motion settings must never advance the vocal clock.
        internal static double FocusTravel(double time, double next, double current, bool reduced, double softness)
        {
            if (time >= next) return 1;
            if (reduced || time <= current) return 0;
            double span = Math.Min((next - current) * .28, Math.Min(.16, .075 + .065 * Math.Max(0, softness)));
            return span <= 0 ? 0 : LyricMotionMath.SmoothStep(LyricMotionMath.Clamp01(1 - (next - time) / span));
        }

        public static double ComputeCueVisibility(double mediaTime, LyricCueInfo cue)
        {
            if (mediaTime < cue.At)
            {
                double untilCue = cue.At - mediaTime;
                if (untilCue > 1.2) return 0.0;
                return LyricMotionMath.SmoothStep(1.0 - untilCue / 1.2);
            }

            double elapsed = mediaTime - cue.At;

            // Explicit end (silence marker or explicit word/line boundary)
            if (cue.HasExplicitEnd && !double.IsInfinity(cue.ExplicitEnd))
            {
                double holdUntil = cue.ExplicitEnd;
                if (mediaTime <= holdUntil) return 1.0;
                return 1.0 - LyricMotionMath.SmoothStep((mediaTime - holdUntil) / 0.90);
            }

            // Next cue is known and near: stay fully visible until next cue takes over.
            if (!cue.IsLastCue && !double.IsInfinity(cue.NextAt))
            {
                double gap = cue.NextAt - cue.At;
                double holdLimit = cue.IsLineLevel ? 7.0 : 5.5;
                double fadeCeiling = cue.IsLineLevel ? 11.0 : 10.0;

                if (gap <= fadeCeiling)
                {
                    if (elapsed <= holdLimit) return 1.0;
                    // Gentle dim only for very long held vocals without cutting them off early.
                    return 1.0 - 0.35 * LyricMotionMath.SmoothStep((elapsed - holdLimit) / 2.5);
                }

                // True long gap (>10-11s): remain strong for long vocals, then fade smoothly before next phrase.
                if (elapsed <= holdLimit) return 1.0;
                double fadeStart = holdLimit;
                double fadeDur = 2.4;
                double vis = 1.0 - LyricMotionMath.SmoothStep((elapsed - fadeStart) / fadeDur);
                if (cue.NextAt - mediaTime < 1.0)
                    vis = Math.Max(vis, 0.35 * LyricMotionMath.SmoothStep(1.0 - (cue.NextAt - mediaTime)));
                return vis;
            }

            // Last cue in song: remain visible long enough for trailing hold, never stay stuck forever.
            double lastHold = cue.IsLineLevel ? 7.0 : 6.0;
            if (elapsed <= lastHold) return 1.0;
            return 1.0 - LyricMotionMath.SmoothStep((elapsed - lastHold) / 2.2);
        }
    }
}
