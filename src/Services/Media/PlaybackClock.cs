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
        double driftLastMono;
        double rate = 1.0;
        bool isPlaying;

        public long Generation { get { return activeGeneration; } }
        public long DiscontinuityGeneration { get; private set; }
        public TimelineEventKind LastEventKind { get; private set; }
        public double LastDiscontinuityDeltaSec { get; private set; }
        public string TrackKey { get { return trackKey; } }
        public double Duration { get { return duration; } }
        public double Rate { get { return rate; } }
        public bool IsPlaying { get { return isPlaying; } }

        public PlaybackClock()
            : this(null)
        {
            DiscontinuityGeneration = 1;
            LastEventKind = TimelineEventKind.Normal;
        }

        public PlaybackClock(Func<double> monotonicSecondsProvider)
        {
            timeSource = monotonicSecondsProvider;
            DiscontinuityGeneration = 1;
            LastEventKind = TimelineEventKind.Normal;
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
            LastEventKind = TimelineEventKind.TrackReplacement;
            LastDiscontinuityDeltaSec = 0;
            DiscontinuityGeneration++;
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

            double nowMono = NowMono();
            double clampedRate = playbackRate > 0.1 && playbackRate < 4.0 ? playbackRate : 1.0;
            duration = trackDuration > 0 ? trackDuration : duration;

            double ageSec = (nowUtc - sampleUtc).TotalSeconds;
            double estimatedExternal = samplePosition;
            if (playing && ageSec >= 0 && ageSec < 120.0)
                estimatedExternal += ageSec * clampedRate;

            if (duration > 0)
                estimatedExternal = Math.Max(0, Math.Min(duration, estimatedExternal));
            else
                estimatedExternal = Math.Max(0, estimatedExternal);

            if (generation > activeGeneration)
            {
                activeGeneration = generation;
                anchorPos = estimatedExternal;
                anchorMono = nowMono;
                driftOffset = 0;
                driftLastMono = nowMono;
                isPlaying = playing;
                rate = clampedRate;
                LastEventKind = TimelineEventKind.TrackReplacement;
                LastDiscontinuityDeltaSec = 0;
                DiscontinuityGeneration++;
                return true;
            }

            double currentPos = GetRawPositionAt(nowMono);
            double delta = estimatedExternal - currentPos;
            double absDelta = Math.Abs(delta);

            if (absDelta > 0.45)
            {
                // Snap immediately on true forward/backward seeks, restarts, or large jumps.
                anchorPos = estimatedExternal;
                anchorMono = nowMono;
                driftOffset = 0;
                driftLastMono = nowMono;
                LastEventKind = ClassifyJump(currentPos, estimatedExternal);
                LastDiscontinuityDeltaSec = delta;
                DiscontinuityGeneration++;
            }
            else if (!playing || !isPlaying)
            {
                // Pause, resume, or paused micro-adjustments never trigger seek resets.
                LastEventKind = (!playing && isPlaying)
                    ? TimelineEventKind.Pause
                    : (playing && !isPlaying ? TimelineEventKind.Resume : (absDelta > 0.035 ? TimelineEventKind.SmallCorrection : TimelineEventKind.Normal));
                LastDiscontinuityDeltaSec = 0;
                anchorPos = estimatedExternal;
                anchorMono = nowMono;
                driftOffset = 0;
                driftLastMono = nowMono;
            }
            else if (absDelta > 0.035)
            {
                // Absorb small jitter smoothly without causing visible animation stutter or fake seeks.
                anchorPos = currentPos;
                anchorMono = nowMono;
                driftOffset = delta;
                driftLastMono = nowMono;
                LastEventKind = TimelineEventKind.SmallCorrection;
                LastDiscontinuityDeltaSec = 0;
            }
            else
            {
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
                double decay = Math.Exp(-dt / 0.25);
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

            double decay = Math.Exp(-dt / 0.25);
            double consumed = driftOffset * (1.0 - decay);
            anchorPos += consumed;
            driftOffset *= decay;
            driftLastMono = nowMono;
            if (Math.Abs(driftOffset) <= 0.0005)
                driftOffset = 0;
        }
    }
}
