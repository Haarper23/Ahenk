# AHENK — PHASE 9.9.6 VALIDATION REPORT

- **Workspace:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5`
- **Build & EXE (`LIVE VERIFIED`):**
  - Path: `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5\Ahenk.exe`
  - `FileVersion=9.9.6.0`, `ProductVersion=9.9.6`, `Size=1498624 bytes`, `LastWrite=2026-12-21T12:51:54.6643889+03:00`
  - `SHA256=672EF5F35F7877123AC20B3574FB10648E2EDFAEBD10ECBE400741B19DA8A116` (changed from `9.9.0.0` `3F7224C9...`)
  - Live Launch: `PID=31820`, `MAIN_WINDOW_HANDLE=3342880`, `MAIN_WINDOW_TITLE=Ahenk`, `MAIN_WINDOW_RESPONDING=True`, `STABLE_30S=True` (`outputs/phase996/10_technical/build_verification.txt`)
- **Full Regression (`PASS`):** `PASSED=4562 FAILED=0` (`ExitCode=0`, `[A]..[AD]`, Phase 9.9.6 `[AD]` = `20/20`, `outputs/phase996/10_technical/regression_results.txt`)
- **Visual Hash Audit (`PASS`):** `TOTAL_PNGS=17 DUPLICATES=0` (`outputs/phase996/10_technical/visual_hash_audit.txt`)
- **Multi-Role Offscreen CPU Performance (`SIMULATED`, 720p, Tier 2):**
  - Single Monitor (`Main(CodeFlow)+Rim`): Mean `12.51ms`, P95 `13.47ms`, `0` frames > 16.67ms, `345.9 MB`
  - Dual Perspective (`Main(CodeFlow)+Companion(Constellation)+Rim`): Mean `16.67ms`, P95 `23.64ms`, `350.6 MB`
  - 3-Monitor Panorama (`Main+Companion+Ambient+Rim`): Mean `25.70ms`, P95 `32.93ms`, `208.6 MB` (offscreen software `RenderTargetBitmap` compositing of 4 full 720p visuals sequentially on CPU; physical DWM GPU compositing runs in parallel on hardware)
  - Paused Idle: Mean `3.97ms`, P95 `4.21ms`, `0/0/0` GC
- **Readiness Gate:** See `outputs/phase996/12_release_candidate/readiness.md` — **CONDITIONAL GO** for Phase 10.0.
