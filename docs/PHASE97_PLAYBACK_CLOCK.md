# AHENK — Phase 9.7 Playback Clock Specification (`PlaybackClock.cs`)

## 1. Core Model
`PlaybackClock` maintains a monotonic stopwatch anchor (`Stopwatch.StartNew()` or injected monotonic test clock):
$$\text{estimatedPosition}(t_{\text{mono}}) = \text{anchorPos} + (isPlaying ? \max(0, t_{\text{mono}} - \text{anchorMono}) \cdot rate : 0)$$
When a new external SMTC observation `(samplePosition, sampleUtc, nowUtc, playing, playbackRate, trackDuration)` arrives:
1. **Generation Isolation:** `generation < activeGeneration` returns `false` immediately.
2. **Temporal Ordering & Duplicate Guard:** Observations older than `lastExternalSampleUtc` (`sampleUtc < lastExternalSampleUtc`) within the same generation are rejected (`return false`) without causing backward jumps. Identical `(sampleUtc, samplePosition, playing, rate)` repeats return `true` without raising discontinuity.
3. **Age & Confidence Compensation:** External age `ageSec = (nowUtc - sampleUtc).TotalSeconds` advances `samplePosition` only while `playing` and `0 <= ageSec < 120` (avoiding huge jump after system sleep/hibernate). Confidence (`TimingConfidence`) drops from `1.0` (`<= 3s`) to `0.85` (`<= 15s`) and `0.60` (`> 15s`).

## 2. Drift Correction & Seek Thresholds
- **`|delta| <= 0.020s` (0–20 ms):** Deadzone; triggers `TimelineEventKind.Normal`, zero drift adjustment.
- **`0.020s < |delta| <= 0.450s` while Playing:** Exponential decay (`driftTimeConstant >= 0.25s`, limiting initial rewind slowdown to `<= 80%` playback speed so lyrics never step backward).
- **`|delta| > 0.450s`:** Instant snap (`ClassifyJump` -> `ForwardSeek`, `BackwardSeek`, `PlaybackRestart`, or `LargeDiscontinuity`), incrementing `DiscontinuityGeneration`.
- **Pause / Resume:** `Pause()` freezes `anchorPos`; `Resume()` resets `anchorMono` without adding paused wall-clock duration.

## 3. Shared Snapshot (`CreateSnapshot`)
Produces a unified `PlaybackSnapshot` (`FrameId`, `Position`, `EffectiveLyricTime`, `AnimationTime`, `TrackGeneration`, `SeekGeneration`, `ObservationAgeMs`, `ClockDriftMs`, `AppliedCorrectionMs`).
- **Verification:** **VERIFIED BY AUTOMATED TEST** (`[B]` & `[S]`).
