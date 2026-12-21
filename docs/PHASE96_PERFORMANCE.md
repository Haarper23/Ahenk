# AHENK Phase 9.6 Performance Report (`0.9.6`)

Measured on Windows x64, `AMD Radeon RX 9070 XT` + `AMD Radeon(TM) Graphics`, `31.06 GB` RAM (`RENDER_CAPABILITY_TIER=2`).

## 1. Phase 9.6 Renderer Benchmarks (`.\test.ps1 -Phase96Benchmark` & `[Q]`)
60-frame sync/layout timings at `1280x720` (`PHASE96_BENCH`, final `[A]..[Q]` run `task-4362`):
- **Messenger 2.0 (`Messenger@1280x720`)**: `avgSyncLayoutMs = 0.238 ms`
- **Code Flow 2.0 (`CodeFlow@1280x720`)**: `avgSyncLayoutMs = 0.343 ms`
- **Kinetic Type 2.0 (`KineticType@1280x720`)**: `avgSyncLayoutMs = 0.217 ms`
- **Editorial 2.0 (`Editorial@1280x720`)**: `avgSyncLayoutMs = 0.267 ms`

*(Isolated `-Phase96Benchmark` run prior to final build measured `0.242 ms`, `0.275 ms`, `0.202 ms`, `0.300 ms` respectively — well inside the `< 8.0 ms` budget.)*

## 2. Core Suite Regression Timings (`task-4362`, final run)
- `RENDER [Constellation @1280x720]`: `avg = 3.74 ms`, `p95 = 4.66 ms`, `p99 = 4.90 ms`, `GC = (1/1/0)`
- `RENDER [Constellation @1920x1080]`: `avg = 7.27 ms`, `p95 = 8.65 ms`, `p99 = 8.89 ms`
- `RENDER [Rim Spectrum Eco / Balanced / High @1280x720]`: `avg = 8.23 ms / 9.03 ms / 7.96 ms`
- `BENCH [Dual Monitor Combined (2x 1280x720)]`: `avg = 26.05 ms`, `p95 = 27.41 ms`, `GC = (1/1)`
- `P451 BENCH [Golden Constellation (1080p)]`: `p50 = 6.37 ms`, `avg = 6.39 ms`, `p95 = 7.26 ms`
- `TYPO_CACHE`: `512/512` entries, `4383` hits, `905` misses (`82.9%` hit rate)
- `STRESS_600S`: `warmupHeapKB=117520`, `sustainedPostGcHeapKB=80392`, `deltaHeapKB=-37128`, `handles=2263->2253 (postGC:2245)`
- `LIFECYCLE StressDispose(x20)`: `maxDisposeMs=25.9`, `threadsDelta=0`, `postGcHandlesDelta=0`

## 3. Allocation & Caching Optimizations
- Removed `dc.PushOpacity` software layer allocation from `MessengerRenderer.cs` in favor of quantized frozen brushes (`LyricTypographyEngine.GetFrozenBrush`).
- Separated cached static `DrawingGroup` (`SkyBuildCount == 1` across time-only `Update()` ticks) from lightweight dynamic overlays in `AmbientScene.cs`.
