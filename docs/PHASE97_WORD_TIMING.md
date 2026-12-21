# AHENK — Phase 9.7 Word Timing, TTML & Vocal Sync (`0.9.7`)

## 1. Strict Timing Tier Separation
| Tier | Enum (`LyricTimingKind`) | Source Examples | Semantic Status |
|---|---|---|---|
| **Level A — Native Word** | `WordTimed` | Enhanced LRC `<mm:ss.xx>`, TTML `<span>` | True per-word start & explicit end (`IsEstimated = false`) |
| **Level B — Estimated Word** | `EstimatedWord` | Line-timed LRC + `WordTimingEstimator` | Structural/linguistic heuristic (`IsEstimated = true`); never labeled as native vocal alignment |
| **Level C — Line / Plain / Inst** | `LineTimed` / `PlainText` / `Instrumental` | Standard LRC / Unsynced / Instrumental | Honest fallback; `PlainText` never fakes word-hopping |

## 2. Safe TTML Support (`TtmlParser.cs`)
- Enforces `DtdProcessing.Prohibit`, `XmlResolver = null`, and `MaxTtmlBytes = 512 KB`.
- Parses `hh:mm:ss.fff`, `mm:ss.fff`, `ss.fffs`, `ms`, and `t` tick expressions into monotonic native `Word[]` spans inside `LrcParser.ParseDocument`.

## 3. WordTimingEstimator 2.0 (`WordTimingEstimator.cs`)
- Uses `StringInfo.LengthInTextElements` (UTF-16 grapheme clusters) alongside Turkish vowel-nucleus syllable counting (`a, e, ı, i, o, ö, u, ü`) vs digraph-clustered non-Turkish words.
- Detects sustained vocal elongations (`>= 3` repeated vowels such as `"Aaaaaah"`, `<= 1.75x` weight) while capping phrase span to avoid bleeding across silence/instrumental breaks.

## 4. Universal Sync, Karaoke Fill & Calibration
- `LyricFrameContext.PopulateTimelineState` populates `ActiveLineIndex`, `ActiveWordIndex`, `WordProgress`, `IsInVocalGap`, and `TimingSourceLabel` once per frame so all 19 renderers (`Constellation`, `Cinematic`, `KineticType`, `CodeFlow`, `Editorial`, `Messenger`, etc.) and `KaraokeRenderer` resolve identical boundary indices (`FAILED=0` across `1,539` style samples + `[S]` boundary checks).
- Per-audio-device calibration (`PerAudioDeviceOffsetsMs`, `-1000..+1000 ms`) merges cleanly with Global and Per-Track offsets in `StudioCoordinator`.
