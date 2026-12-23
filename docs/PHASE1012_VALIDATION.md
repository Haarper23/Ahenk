# AHENK 10.1.2 — Final Polish & Hardening Validation Report

- **Branch:** `feature/10.1-album-cinema`
- **Target Version:** `ProductVersion: 10.1.2-preview.1` | `FileVersion: 10.1.2.1` | `PhaseTag: Phase 10.1.2 Album Cinema`
- **Preview Executable:** `Ahenk.AlbumCinema.exe` (`1,568,256 bytes`, `2026-12-22 14:40:13`, `SHA-256: BD5F6004120C79275A1B927D77E2995FD8BE7510A5392AAC711E70359FDBBE4F`)
- **Protected RC3 Executable:** `Ahenk.exe` (`10.0.0.5` / `10.0.0-rc.3`, `SHA-256: 0EBE714D4B920D66F600AA7AFB8262D111D6A03F5001892B5EEEE9A628350887` — **`RC3_INTACT=True`**)

## 1. Issues Confirmed Before Implementation & Root Causes
1. `AlbumCinemaLyrics.Update` redraw suppression missed in-place `Line`/`Word` mutations when `List<Line>` reference and `Count` stayed identical.
2. `AlbumCinemaBackdrop.OnRender` re-rasterized 5 full-screen passes (base + `softArt` upscale + scrim + radial accent glow + edge shade) every frame.
3. Paused benchmark previously forced `RenderTargetBitmap.Render` per tick instead of measuring actual invalidation counts; `Visibility != Visibility.Visible` scenes still executed `Update`.
4. Benchmark mislabeled `GC.GetTotalMemory` delta as total allocation; GIF verification inspected pre-encode `BitmapSource` frames rather than decoded GIF files.
5. Responsive validation tested resolutions and DPI separately instead of the combined 50-combination matrix.

## 2. Changes Made & Exact Files Modified
- `src/UI/Controls/AlbumCinemaLyrics.cs`: O(1) active/prev/next `Line` reference + `Line.ContentVersion` tracking; `Visibility` gate; `InvalidationCount` & layout bounds diagnostics; tight small-viewport/HiDPI body spacing.
- `src/UI/Controls/AlbumCinemaBackdrop.cs`: Pre-baked 1:1 opaque `Bgr32` composed backdrop cache (`GetOrBuildComposedBackdrop`) with 2% overscan for subtle ambient pan; stronger dark-artwork atmospheric illumination; `Visibility` gate & `InvalidationCount`.
- `src/UI/Controls/AlbumCinemaScene.cs`: Extracted `AlbumCinemaTransitionMath` (shared deterministic entrance & cover crossfade easing), `ApplyCoverCrossfadeForSample`, 3-stop photographic shadow falloff, subtle album-accent outline rim, restrained typography stagger (`lyrics.Opacity` never drops below `0.88`), `Visibility` gate, and `ClockUpdateCount` / bounds diagnostics.
- `src/App/Version.cs` & `tests/TestVersionExpectations.cs`: Bumped to `10.1.2-preview.1` / `10.1.2.1` / `Phase 10.1.2 Album Cinema`.
- `tests/AlbumCinemaTests.cs`: Added 8 in-place lyric mutation tests, paused/idle invalidation suite, 50-combo responsive matrix, 10 post-encode `GifBitmapDecoder` verifications, separated Before/After performance benchmarks, and 100-cycle `WeakReference` lifecycle stress test.

## 3. Before / After Offscreen CPU Performance (`outputs/phase1012/04_performance/benchmark.md`)
> Note: Offscreen WPF `RenderTargetBitmap` CPU timings only — NOT physical GPU/DWM present FPS.

| Scenario | Resolution(s) | Update Avg (ms) | Layout Avg (ms) | Offscreen Render Avg (ms) | Offscreen Render P95 (ms) | Net Heap Delta (KB) | GC (0/1/2) | WS Delta (KB) |
|---|---|---:|---:|---:|---:|---:|---|---:|
| Single 1080p (Before: Multi-Gradient) | 1920x1080 | 0.022 | 0.323 | 49.01 | 57.93 | 1032 | 0/0/0 | 7244 |
| Single 1080p (After: Cached 1:1 Opaque Backdrop) | 1920x1080 | 0.022 | 1.428 | **27.46** | **34.96** | 8972 | 0/0/0 | 17396 |
| Dual (1080p + 1080x1920, After) | 1920x1080 + 1080x1920 | 0.023 | 3.091 | 53.61 | 63.62 | 23943 | 1/0/0 | 45076 |
| Triple (1080p + 1080x1920 + 1440p, After) | 1920x1080 + 1080x1920 + 2560x1440 | 0.026 | 6.166 | 92.73 | 109.34 | 45134 | 3/0/0 | 50916 |

- Controlled A/B Single 1080p Improvement: **`49.01 ms -> 27.46 ms` (`-44.0%`)**.
- Paused/Idle Invalidation (`outputs/phase1012/04_performance/paused_idle_validation.md`): **0** backdrop/lyrics/clock invalidations across 60 paused ticks (clock on & off), 30 reduced-motion ticks, and 30 hidden ticks; immediate redraw (`1`) on artwork arrival, lyric arrival, seek, and resume.

## 4. Test & Verification Results
- `.\test.ps1 -AlbumCinema` (`outputs/phase1012/05_regression/album_cinema_results.txt`): **`250 passed, 0 failed`** (`ExitCode=0`).
- `.\test.ps1 -TimingOnly` (`outputs/phase1012/05_regression/timing_results.txt`): **`19 styles, 1539 samples, medianErrMs=3.92, p95ErrMs=4.28, maxErrMs=10.27, failures=0`** (`ExitCode=0`).
- `.\test.ps1 -Phase982Only` (`outputs/phase1012/05_regression/phase982_results.txt`): **`33 passed, 0 failed`** (`ExitCode=0`).
- 50-Combination Responsive Matrix (`outputs/phase1012/07_responsive_matrix/matrix_50_combos.md`): **`50/50 PASS`** (10 resolutions × 5 simulated logical DPIs `100%`–`200%`; zero collisions, zero NaN, active text & clock within safe bounds).
- Post-Encode Decoded GIF Verification (`outputs/phase1012/03_animations/gif_verification.md`): **`10/10 PASS`** via `GifBitmapDecoder` (`01_album_cinema_entrance.gif`..`10_pause_resume_seek.gif`, zero black frames, exact durations).
- 100-Cycle Resource Lifecycle Stress (`outputs/phase1012/05_regression/lifecycle_stress.md`): Post-GC Net Heap Delta **`-34 KB`**, `MaxCache=3` (cap `48`), `WeakReference` collected: `List<Line>=True`, `BitmapSource=True`, `0` exceptions.

## 5. Remaining Risks & Explicitly Unverified Behavior (`NOT VERIFIED`)
- Live Spotify desktop playback, 6-track real vocal alignment, and physical GPU/DWM 60 FPS fullscreen rendering on live monitors (`NOT VERIFIED` — background-only safety constraints).
- Real-time WPF `DoubleAnimation` compositor clock smoothness on live `SessionStageWindow` (`NOT VERIFIED` interactively; deterministic transition curves verified offscreen via shared `AlbumCinemaTransitionMath`).
- Physical Windows per-monitor DPI switching (`NOT VERIFIED`; logical DIP layout verified across 50 simulated combinations).
