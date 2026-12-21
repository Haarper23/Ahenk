# AHENK — PHASE 9.9.7 VALIDATION REPORT

- **Workspace:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5`
- **Production EXE (`LIVE VERIFIED`):**
  - Path: `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5\Ahenk.exe`
  - `FileVersion=9.9.7.0`, `ProductVersion=9.9.7`, `Size=1508352 bytes`
  - `SHA256=560FA72DD9B4FA662B10EA3FA94D1C9C7D36BE53CBE4DA790D0FB3F4DC3C59A4`
  - Atomic Replacement: `System.IO.File.Replace` with verified backup SHA-256 (`outputs/staging/Ahenk.prev.20261221_154241.backup.exe`)
  - Live Launch: `PID=22384`, `MAIN_WINDOW_HANDLE=1245250`, `MAIN_WINDOW_TITLE=Ahenk`, `MAIN_WINDOW_RESPONDING=True`, **`STABLE_60S=True`** (`outputs/phase997/10_technical/build_verification.txt`)
- **Full Regression (`PASS`):** `PASSED=4622 FAILED=0` (`ExitCode=0`, `[A]..[AE]`, Phase 9.9.7 `[AE]` = `55/55`, `outputs/phase997/10_technical/regression_results.txt`)
- **Visual & Motion Audit (`PASS`):** `UNIQUE_PNGS=20`, `DUPLICATES=0` (`outputs/phase997/10_technical/visual_hash_audit.txt`), `14/14` animated GIFs (`outputs/phase997/08_motion/motion_manifest.md`)
- **Performance (`SIMULATED` offscreen CPU, 720p, Tier 2):** Single `12.40ms` (`0/90`), Dual `15.38ms` (`11/90`), 3-Monitor `39.75ms` (`90/90` — `AmbientScene` `BitmapCache` added software `RenderTargetBitmap` copy overhead in offscreen CPU test), Paused `4.01ms` (`outputs/phase997/09_performance/performance_before_after.md`).
- **Decision:** **CONDITIONAL GO** (`outputs/phase997/12_release_candidate/readiness.md`).
