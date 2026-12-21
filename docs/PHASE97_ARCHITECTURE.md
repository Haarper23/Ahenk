# AHENK — Phase 9.7 System Architecture (`0.9.7`)

## 1. End-to-End Runtime Pipeline
```
Spotify Desktop / Store (Windows GSMTC)
        │
        ▼
SpotifySessionService (SessionState, SelectBestSessionIndex, idempotent Watch)
        │
        ▼
TrackIdentity + TrackTransitionController (TransitionPhase + TrackGeneration)
        │
        ├──► PlaybackClock ──────────────────────► AudioSpectrumService (WASAPI / EndpointId)
        │      (monotonic stopwatch, deadzone,              │
        │       bounded drift, CreateSnapshot)              ▼
        │                                          MusicDirectionEngine + LightingEngine
        ├──► LyricsService + TtmlParser + LrcParser         │
        │      + LyricsMatchScorer + WordTimingEstimator    │
        │      + LyricsCacheStore (L1 LRU + L2 atomic)      │
        │                                                   │
        ├──► LyricCueBuilder.GetOrBuildTimeline             │
        │      (CachedLyricTimeline bounded LRU, O(log N))  │
        │                                                   │
        └──────► Shared Frame Snapshot + Palette ───────────┘
                        │
                        ▼
             DualPerspective / MultiDisplayCoordinator
                        │
                        ▼
        Single / Dual / Triple Displays + LyricStageHost (19 Styles) + Rim
```

## 2. Core Architectural Upgrades in `0.9.7`
- **Single Immutable Lyric Timeline (`CachedLyricTimeline`):** Built once per `(lines reference, content revision)` inside `LyricCueBuilder.GetOrBuildTimeline`, shared across up to 3 physical displays without rebuilding cue arrays per frame (`max 16` LRU entries).
- **Authoritative Central Clock (`PlaybackClock` -> `PlaybackSnapshot`):** Produces unified timestamps (`EffectiveLyricTime`, `AnimationTime`, `TrackGeneration`, `SeekGeneration`, `TimingConfidence`, `ObservationAgeMs`, `ClockDriftMs`, `AppliedCorrectionMs`).
- **One-Time Calibration Sum:** `GlobalLyricOffsetMs + PerAudioDeviceOffsetsMs[EndpointId] + trackOffsetMs` computed once in `StudioCoordinator` without altering underlying `PlaybackClock.GetPosition()`.
- **Non-Deadlocking Async IO:** `LyricsService` internal awaits use `.ConfigureAwait(false)` so synchronous or WPF Dispatcher callers never deadlock UI continuations.
