# AHENK Phase 9.6 Motion Specification (`LyricMotionDirector`)

## 1. Refresh-Rate Invariance
All Phase 9.6 transitions (`EvaluateLineTransition`, `EvaluateWordTransition`, `EvaluateCurve`) are pure functions of `LyricFrameContext.EffectiveLyricTime`, cue boundaries (`At`, `End`), `ReducedMotion`, and `IsSeeking`.
- Frame intervals across `30 Hz`, `60 Hz`, `120 Hz`, `144 Hz`, `165 Hz`, and `180 Hz` converge to identical pixel states at equal media timestamps.
- Paused playback holds `EffectiveLyricTime` constant, yielding `0`-pixel drift across frames.

## 2. Profiles & Bounds
- `DirectorMotionProfile.Messenger()`: `Spring` curve, `EnterDurationSec = 0.20`, bounded overshoot `<= 0.06`, staggered child reveal (`0.032s` step).
- `DirectorMotionProfile.CodeFlow()`: `Mechanical` linear curve, `EnterDurationSec = 0.14`, snappy focus transitions.
- `DirectorMotionProfile.Kinetic()`: `Spring` curve, `EnterDurationSec = 0.16`, `SettleDurationSec = 0.22`, bounded overshoot `<= 0.085` (never exceeds `1.14x` curve envelope).
- `DirectorMotionProfile.Editorial()`: `Whisper` smoothstep curve, `EnterDurationSec = 0.24`, gentle camera drift (`0.35` scale).

## 3. Accessibility & Seek Integrity
- **`ReducedMotion == true`**: Collapses curve evaluation to linear/immediate settle, zeroes stagger offset, disables typing ellipsis dots, caps luminance step deltas in `LightingEngine`, and disables dynamic ambient starlight/aurora shifts.
- **`IsSeeking == true`**: Snaps `IsSnapFrame = true`, `EnterProgress = 1.0`, `StaggerOffsetY = 0.0`, and resets `MusicDirectionEngine` section history cleanly without replaying intermediate words.
- **Semantic Boundary Strictness**: When `Line.HasWordTiming && ActiveWordIndex < 0`, renderers do not highlight any word prematurely and keep `HasVisualActiveHighlight == false`.
