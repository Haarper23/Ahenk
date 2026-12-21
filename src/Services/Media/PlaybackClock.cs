using System;
using System.Diagnostics;

namespace Ahenk.Services.Media
{
    internal enum TimelineEventKind
    {
        Normal,
        Pause,
        Resume,
        SmallCorrection,
        ForwardSeek,
        BackwardSeek,
        LargeDiscontinuity,
        TrackReplacement,
        PlaybackRestart,
        OutputDeviceReplacement
    }

    // Authoritative central playback clock. Decouples media timeline from render FPS,
    // absorbs small SMTC jitter without visual stutter, snaps immediately on true seeks,
    // and rejects stale events from superseded session generations.
    internal sealed class PlaybackClock
    {
        readonly Stopwatch wallClock = Stopwatch.StartNew();
        readonly Func<double> timeSource;

        long activeGeneration;
        string trackKey = "";
        double duration;
        double anchorPos;
        double anchorMono;
        double driftOffset;
        double driftTimeConstant = 0.25;
        double driftLastMono;
        double rate = 1.0;
        bool isPlaying;
        DateTimeOffset lastExternalSampleUtc = DateTimeOffset.MinValue;
        double lastExternalSamplePos = double.NaN;

        public long Generation { get { return activeGeneration; } }
        public long DiscontinuityGeneration { get; private set; }
        public TimelineEventKind LastEventKind { get; private set; }
        public double LastDiscontinuityDeltaSec { get; private set; }
        public double LastObservationAgeMs { get; private set; }
        public double LastDriftMs { get; private set; }
        public double LastAppliedCorrectionMs { get; private set; }
        public double TimingConfidence { get; private set; }
        public double LastReportedPosition { get; private set; }
        public string TrackKey { get { return trackKey; } }
        public double Duration { get { return duration; } }
        public double Rate { get { return rate; } }
        public bool IsPlaying { get { return isPlaying; } }

        public PlaybackClock()
            : this(null)
        {
            DiscontinuityGeneration = 1;
            LastEventKind = TimelineEventKind.Normal;
            TimingConfidence = 1.0;
        }

        public PlaybackClock(Func<double> monotonicSecondsProvider)
        {
            timeSource = monotonicSecondsProvider;
            DiscontinuityGeneration = 1;
            LastEventKind = TimelineEventKind.Normal;
            TimingConfidence = 1.0;
        }

        double NowMono()
        {
            return timeSource != null ? timeSource() : wallClock.Elapsed.TotalSeconds;
        }

        static TimelineEventKind ClassifyJump(double currentPos, double targetPos)
        {
            double delta = targetPos - currentPos;
            double absDelta = Math.Abs(delta);
            if (targetPos <= 0.60 && currentPos > 2.0)
                return TimelineEventKind.PlaybackRestart;
            if (absDelta > 15.0)
                return TimelineEventKind.LargeDiscontinuity;
            return delta >= 0 ? TimelineEventKind.ForwardSeek : TimelineEventKind.BackwardSeek;
        }

        public void NotifyOutputDeviceReplacement()
        {
            LastEventKind = TimelineEventKind.OutputDeviceReplacement;
            LastDiscontinuityDeltaSec = 0;
            DiscontinuityGeneration++;
        }

        public void ResetForTrack(string nextTrackKey, double trackDuration, long generation)
        {
            activeGeneration = generation;
            trackKey = nextTrackKey ?? "";
            duration = trackDuration > 0 ? trackDuration : 0;
            anchorPos = 0;
            anchorMono = NowMono();
            driftOffset = 0;
            driftLastMono = anchorMono;
            rate = 1.0;
            isPlaying = false;
            lastExternalSampleUtc = DateTimeOffset.MinValue;
            lastExternalSamplePos = double.NaN;
            LastReportedPosition = 0;
            LastObservationAgeMs = 0;
            LastDriftMs = 0;
            LastAppliedCorrectionMs = 0;
            TimingConfidence = 1.0;
            LastEventKind = TimelineEventKind.TrackReplacement;
            LastDiscontinuityDeltaSec = 0;
            DiscontinuityGeneration++;
        }

        public void InitializeSynthetic(long generation, double position, bool playing, double playbackRate, double trackDuration)
        {
            if (generation < activeGeneration)
                return;
            if (double.IsNaN(position) || double.IsInfinity(position))
                position = 0;
            double nowMono = NowMono();
            double clampedRate = playbackRate > 0.1 && playbackRate < 4.0 ? playbackRate : 1.0;
            duration = trackDuration > 0 ? trackDuration : duration;
            anchorPos = duration > 0 ? Math.Max(0, Math.Min(duration, position)) : Math.Max(0, position);
            anchorMono = nowMono;
            driftOffset = 0;
            driftLastMono = nowMono;
            isPlaying = playing;
            rate = clampedRate;
            LastAppliedCorrectionMs = 0;
            LastDriftMs = 0;
        }

        public bool SyncExternal(
            long generation,
            double samplePosition,
            DateTimeOffset sampleUtc,
            DateTimeOffset nowUtc,
            bool playing,
            double playbackRate,
            double trackDuration)
        {
            if (generation < activeGeneration)
                return false;

            if (double.IsNaN(samplePosition) || double.IsInfinity(samplePosition))
                return false;

            // Reject strictly out-of-order stale SMTC observations within the same generation
            if (generation == activeGeneration && lastExternalSampleUtc != DateTimeOffset.MinValue && sampleUtc < lastExternalSampleUtc)
                return false;

            double nowMono = NowMono();
            double clampedRate = playbackRate > 0.1 && playbackRate < 4.0 ? playbackRate : 1.0;
            duration = trackDuration > 0 ? trackDuration : duration;

            double ageSec = (nowUtc - sampleUtc).TotalSeconds;
            LastObservationAgeMs = ageSec >= 0 ? Math.Min(120000.0, ageSec * 1000.0) : 0.0;
            TimingConfidence = ageSec >= 0 && ageSec <= 3.0 ? 1.0 : (ageSec <= 15.0 ? 0.85 : 0.60);

            double estimatedExternal = samplePosition;
            if (playing && ageSec >= 0 && ageSec < 120.0)
                estimatedExternal += ageSec * clampedRate;

            if (duration > 0)
                estimatedExternal = Math.Max(0, Math.Min(duration, estimatedExternal));
            else
                estimatedExternal = Math.Max(0, estimatedExternal);

            // Ignore exact duplicate timestamp+position repeats without state transition
            if (generation == activeGeneration
                && lastExternalSampleUtc == sampleUtc
                && !double.IsNaN(lastExternalSamplePos)
                && Math.Abs(samplePosition - lastExternalSamplePos) < 1e-6
                && playing == isPlaying
                && Math.Abs(rate - clampedRate) < 1e-9)
            {
                return true;
            }

            lastExternalSampleUtc = sampleUtc;
            lastExternalSamplePos = samplePosition;
            LastReportedPosition = samplePosition;

            if (generation > activeGeneration)
            {
                activeGeneration = generation;
                anchorPos = estimatedExternal;
                anchorMono = nowMono;
                driftOffset = 0;
                driftLastMono = nowMono;
                isPlaying = playing;
                rate = clampedRate;
                LastDriftMs = 0;
                LastAppliedCorrectionMs = 0;
                LastEventKind = TimelineEventKind.TrackReplacement;
                LastDiscontinuityDeltaSec = 0;
                DiscontinuityGeneration++;
                return true;
            }

            double currentPos = GetRawPositionAt(nowMono);
            double delta = estimatedExternal - currentPos;
            double absDelta = Math.Abs(delta);
            LastDriftMs = delta * 1000.0;

            if (absDelta > 0.45)
            {
                // Snap immediately on true forward/backward seeks, restarts, or large jumps.
                anchorPos = estimatedExternal;
                anchorMono = nowMono;
                driftOffset = 0;
                driftLastMono = nowMono;
                LastAppliedCorrectionMs = delta * 1000.0;
                LastEventKind = ClassifyJump(currentPos, estimatedExternal);
                LastDiscontinuityDeltaSec = delta;
                DiscontinuityGeneration++;
            }
            else if (!playing || !isPlaying)
            {
                // Pause, resume, or paused micro-adjustments never trigger seek resets.
                LastEventKind = (!playing && isPlaying)
                    ? TimelineEventKind.Pause
                    : (playing && !isPlaying ? TimelineEventKind.Resume : (absDelta > 0.020 ? TimelineEventKind.SmallCorrection : TimelineEventKind.Normal));
                LastDiscontinuityDeltaSec = 0;
                LastAppliedCorrectionMs = (!playing && isPlaying) ? 0 : delta * 1000.0;
                anchorPos = estimatedExternal;
                anchorMono = nowMono;
                driftOffset = 0;
                driftLastMono = nowMono;
            }
            else if (absDelta > 0.020 || Math.Abs(rate - clampedRate) > 1e-9)
            {
                // 0-20ms is ignored as SMTC jitter deadzone; 20-450ms applies bounded smooth correction without backward stutter.
                anchorPos = currentPos;
                anchorMono = nowMono;
                driftOffset = delta;
                driftTimeConstant = Math.Max(0.25, -delta / (0.8 * clampedRate));
                driftLastMono = nowMono;
                LastAppliedCorrectionMs = delta * 1000.0;
                LastEventKind = TimelineEventKind.SmallCorrection;
                LastDiscontinuityDeltaSec = 0;
            }
            else
            {
                LastAppliedCorrectionMs = 0;
                LastEventKind = TimelineEventKind.Normal;
                LastDiscontinuityDeltaSec = 0;
            }

            isPlaying = playing;
            rate = clampedRate;
            return true;
        }

        public bool SyncLocal(long generation, double position, double trackDuration, bool playing)
        {
            if (generation < activeGeneration)
                return false;

            double nowMono = NowMono();
            bool genChanged = generation > activeGeneration;
            double prevPos = GetRawPositionAt(nowMono);
            activeGeneration = generation;
            duration = trackDuration > 0 ? trackDuration : 0;
            double clampedPos = duration > 0 ? Math.Max(0, Math.Min(duration, position)) : Math.Max(0, position);
            double delta = clampedPos - prevPos;
            double absDelta = Math.Abs(delta);

            if (genChanged)
            {
                LastEventKind = TimelineEventKind.TrackReplacement;
                LastDiscontinuityDeltaSec = 0;
                DiscontinuityGeneration++;
            }
            else if (absDelta > 0.45)
            {
                LastEventKind = ClassifyJump(prevPos, clampedPos);
                LastDiscontinuityDeltaSec = delta;
                DiscontinuityGeneration++;
            }
            else if (!playing && isPlaying)
            {
                LastEventKind = TimelineEventKind.Pause;
                LastDiscontinuityDeltaSec = 0;
            }
            else if (playing && !isPlaying)
            {
                LastEventKind = TimelineEventKind.Resume;
                LastDiscontinuityDeltaSec = 0;
            }
            else
            {
                LastEventKind = absDelta > 0.035 ? TimelineEventKind.SmallCorrection : TimelineEventKind.Normal;
                LastDiscontinuityDeltaSec = 0;
            }

            anchorPos = clampedPos;
            anchorMono = nowMono;
            LastReportedPosition = clampedPos;
            driftOffset = 0;
            driftLastMono = nowMono;
            isPlaying = playing;
            rate = 1.0;
            return true;
        }

        public void Pause()
        {
            double nowMono = NowMono();
            if (!isPlaying) return;
            anchorPos = GetPositionAt(nowMono);
            anchorMono = nowMono;
            driftOffset = 0;
            driftLastMono = nowMono;
            isPlaying = false;
            LastEventKind = TimelineEventKind.Pause;
            LastDiscontinuityDeltaSec = 0;
        }

        public void Resume()
        {
            double nowMono = NowMono();
            if (isPlaying) return;
            anchorMono = nowMono;
            driftLastMono = nowMono;
            isPlaying = true;
            LastEventKind = TimelineEventKind.Resume;
            LastDiscontinuityDeltaSec = 0;
        }

        public void SeekTo(double seconds)
        {
            double nowMono = NowMono();
            double currentPos = GetPositionAt(nowMono);
            double target = Math.Max(0, duration > 0 ? Math.Min(duration, seconds) : seconds);
            anchorPos = target;
            anchorMono = nowMono;
            driftOffset = 0;
            driftLastMono = nowMono;
            LastEventKind = ClassifyJump(currentPos, target);
            LastDiscontinuityDeltaSec = target - currentPos;
            DiscontinuityGeneration++;
        }

        public double GetPosition()
        {
            return GetPositionAt(NowMono());
        }

        public double GetLyricTime(int globalOffsetMs, int trackOffsetMs)
        {
            return GetPosition() + (globalOffsetMs + trackOffsetMs) / 1000.0;
        }

        public Ahenk.Domain.PlaybackSnapshot CreateSnapshot(long frameId, double totalOffsetSec)
        {
            double nowMono = NowMono();
            double pos = GetPositionAt(nowMono);
            return new Ahenk.Domain.PlaybackSnapshot
            {
                FrameId = frameId,
                Key = trackKey,
                Position = pos,
                Duration = duration,
                EffectiveLyricTime = pos + totalOffsetSec,
                AnimationTime = nowMono,
                IsPlaying = isPlaying,
                PlaybackRate = rate,
                TrackGeneration = activeGeneration,
                SeekGeneration = DiscontinuityGeneration,
                TimingConfidence = TimingConfidence,
                ObservationAgeMs = LastObservationAgeMs,
                ClockDriftMs = LastDriftMs,
                AppliedCorrectionMs = LastAppliedCorrectionMs
            };
        }

        double GetPositionAt(double nowMono)
        {
            UpdateDrift(nowMono);
            double pos = GetRawPositionAt(nowMono);
            if (duration > 0) pos = Math.Min(duration, pos);
            return Math.Max(0, pos);
        }

        double GetRawPositionAt(double nowMono)
        {
            double basePos = anchorPos + (isPlaying ? Math.Max(0, nowMono - anchorMono) * rate : 0);
            if (Math.Abs(driftOffset) > 0.0005 && isPlaying)
            {
                double dt = Math.Max(0, nowMono - driftLastMono);
                double decay = Math.Exp(-dt / driftTimeConstant);
                return basePos + driftOffset * (1.0 - decay);
            }
            return basePos;
        }

        void UpdateDrift(double nowMono)
        {
            if (Math.Abs(driftOffset) <= 0.0005)
            {
                driftOffset = 0;
                driftLastMono = nowMono;
                return;
            }
            double dt = Math.Max(0, nowMono - driftLastMono);
            if (dt <= 0) return;

            double decay = Math.Exp(-dt / driftTimeConstant);
            double consumed = driftOffset * (1.0 - decay);
            anchorPos += consumed;
            driftOffset *= decay;
            driftLastMono = nowMono;
            if (Math.Abs(driftOffset) <= 0.0005)
                driftOffset = 0;
        }
    }
}
