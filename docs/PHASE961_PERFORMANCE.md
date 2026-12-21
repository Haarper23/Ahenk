# AHENK — Phase 9.6.1 Performance Report

## 1. Phase 9.6.1 Isolated Benchmark (`.\test.ps1 -Phase961Benchmark`)
Measured offline on `.NET Framework 4.8` WPF dispatcher + offscreen `RenderTargetBitmap` (`1280x720`, `KineticType` + `EvaluateChoreography` over sustained frames):
- **Choreography Evaluation (`EvaluateChoreography`):** `p50 = 0.005 ms`, `p95 = 0.008 ms`
- **Lyric Stage Sync (`LyricStageHost.Sync`):** `p50 = 0.225 ms`, `p95 = 0.380 ms`
- **Offscreen Frame Render (`RenderTargetBitmap.Render`):** `p50 = 0.79 ms`, `p95 = 1.04 ms`, `p99 = 1.09 ms`
- **Managed Memory & GC:** `heapDeltaKB = 1227.4 KB`, `gc0 = 0`, `gc1 = 0`, isolated benchmark `wsMB = 50.1 MB`

## 2. Full Suite Integrated Performance Snapshots (`.\test.ps1`)
From `[A]..[R]` complete run (`PASSED=3802 FAILED=0`):
- **Phase 9.6 Style Layout Benchmarks (`[Q]`):**
  - `Messenger@1280x720`: `avgSyncLayoutMs = 0.225 ms`
  - `CodeFlow@1280x720`: `avgSyncLayoutMs = 0.241 ms`
  - `KineticType@1280x720`: `avgSyncLayoutMs = 0.170 ms`
  - `Editorial@1280x720`: `avgSyncLayoutMs = 0.244 ms`
- **Phase 9.6.1 Choreographed Sync + Render (`[R]` inside full suite):**
  - `choreo_p50 = 0.005 ms`, `choreo_p95 = 0.007 ms`
  - `sync_p50 = 0.219 ms`, `sync_p95 = 0.342 ms`
  - `rtbRender_p50 = 0.72 ms`, `rtbRender_p95 = 1.30 ms`, `rtbRender_p99 = 1.33 ms`
- **600s Sustained Stress Check (`[O]`):**
  - `STRESS_600S`: `warmupHeapKB=127015 -> sustainedPostGcHeapKB=80543` (`delta=-46472 KB`), `handles=2547->2547 (postGC:2244)`
- **Audio Lifecycle Stress x20 (`[G]`):**
  - `LIFECYCLE StressDispose(x20)`: `maxDisposeMs = 20.1 ms`, `threadsDelta = 0`, `postGcHandlesDelta = 0`
- **5-Second Live Executable Launch (`Ahenk.exe`):**
  - Working set after 5s idle startup: `250.6 MB` (`alive5s = True`)

## 3. Interpretation & Notes
- `EvaluateChoreography` adds sub-`0.01 ms` overhead per monitor per frame, safely within 60 Hz (`16.67 ms`) and 180 Hz (`5.56 ms`) desktop frame budgets for 3 simultaneous displays.
- Offscreen `RenderTargetBitmap` CPU timings confirm WPF drawing graph light footprint (`gc0=0, gc1=0` during benchmark window); live multi-monitor GPU compositing throughput (`-LiveTriple` / `-BenchmarkTriple`) was **NOT TESTED** in this headless verification run.
