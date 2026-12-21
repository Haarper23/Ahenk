# AHENK Phase 10.0 Beta — Validation Summary

- **Project:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5`
- **Version:** `FileVersion=10.0.0.0`, `ProductVersion=10.0.0-beta.1`, `PhaseTag=Phase 10.0 Beta`
- **Build:** `build.ps1` -> `ExitCode=0`, `Ahenk.exe` (`1,525,248` bytes), `SHA256=25EB0F6F1DE6BD3FCEAB196BEB2412A6314D2B845972686BE1B5B8929A147D09`
- **Live 60s Stability:** `STABLE_60S=True`, `RESPONDING=True`, `WorkingSet=207.2 MB`
- **Full Regression (`test.ps1`, `[A]..[AF]`):** `PASSED=4674 FAILED=0` (`ExitCode=0`)
- **Controlled A/B Profiling (3-Monitor 720p, 3 reps x 90 frames, Offscreen CPU Simulation):**
  - `A (9.9.7 BitmapCache ON)`: `36.58 ms` avg (`P95 45.79 ms`)
  - `B (No BitmapCache)`: `25.87 ms` avg (`P95 31.18 ms`, `-29.3%`)
  - `F (Final 10.0 Beta)`: `25.38 ms` avg (`P95 31.41 ms`, `-36.2%` vs 9.9.7's `39.75 ms`)
- **Visual Evidence (`outputs/phase100beta/`):**
  - `21/21` unique, non-blank, non-transparent PNGs (`DUPLICATES=0`, `BLANK_OR_TRANSPARENT=0`)
  - `14/14` genuine animated GIFs rendered from real production WPF controls (`TrayFlyoutWindow`, `StudioWindow`, `ColorWheelControl`, `GradientStripEditor`, `Rim`, `LyricStageHost`, `AmbientScene`)
- **Unverified Live Items:** Physical GPU/DWM FPS (`NOT VERIFIED`), 3rd physical monitor (`NOT VERIFIED`), interactive 6-track Spotify vocal sync (`NOT VERIFIED`).
- **Decision:** **BETA READY WITH LIMITATIONS**
