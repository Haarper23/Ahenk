# AHENK — Phase 9.7 Performance Report (`0.9.7`)

## 1. Isolated Phase 9.7 Micro-Benchmark (`.\test.ps1 -Phase97Benchmark`)
Measured via `Phase97Tests.RunPerformanceBenchmark()` on `.NET Framework 4.8` WPF `RenderTargetBitmap` (offscreen CPU rasterization):

### A. Lyric Cue Cache (`LyricCueBuilder.GetOrBuildTimeline` + 3-Monitor `EvaluateChoreography`)
900 triple-viewport evaluations (`300 frames x 3 displays`) over cached timelines:
| Word Count | Cues | Cold Timeline Build (ms) | Triple-Monitor 900 Evals (ms) | Per-Evaluation Cost |
|---|---|---|---|---|
| 100 words | 100 | `4.03 ms` | `4.71 ms` | `5.2 µs` |
| 500 words | 500 | `0.04 ms` | `0.28 ms` | `0.3 µs` |
| 1,000 words | 1,000 | `0.08 ms` | `0.32 ms` | `0.4 µs` |
| 3,000 words | 3,000 | `0.26 ms` | `0.29 ms` | `0.3 µs` |
| 10,000 words | 10,000 | `0.90 ms` | `0.29 ms` | `0.3 µs` |

### B. Stage Sync & Render Latency (`KineticType` @ `1280x720`, 120 frames)
- **`LyricStageHost.Sync`:** `p50 = 0.235 ms`, `p95 = 0.378 ms`
- **`RenderTargetBitmap.Render`:** `p50 = 0.77 ms`, `p95 = 1.10 ms`, `p99 = 1.67 ms`
- **GC & Footprint:** `gc0 = 0`, `gc1 = 0`, isolated working set `wsMB = 54.2 MB`

## 2. Full Suite Integrated Measurements (`.\test.ps1`, `[A]..[S]`, `PASSED=3888 FAILED=0`)
- **`[Q]` Style Sync Layout (`1280x720`):** `Messenger=0.196 ms`, `CodeFlow=0.230 ms`, `KineticType=0.185 ms`, `Editorial=0.523 ms`
- **`[O]` 600s Stress Simulation:** `warmupHeapKB=102939 -> sustainedPostGcHeapKB=80683` (`delta=-22256 KB`), `handles=2525->2524(postGC:2221)`
- **`[G]` Audio Dispose Stress (x20):** `maxDisposeMs=26.7 ms`, `threadsDelta=0`, `postGcHandlesDelta=0`
- **Real Executable 5-Second Smoke (`Ahenk.exe`):** `alive5s=True`, `wsMB=288.5 MB`

## 3. Measurement Boundary Note
`RenderTargetBitmap` and `Stopwatch` timings above measure WPF CPU vector drawing & managed layout costs (**VERIFIED BY SIMULATION** / **VERIFIED BY AUTOMATED TEST**). Physical multi-monitor DWM GPU presentation FPS at `180 Hz + 144 Hz + 60 Hz` (`-LiveTriple` / `-BenchmarkTriple`) was **NOT VERIFIED** in this run.
