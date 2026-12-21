# AHENK Phase 10.0 Beta 2 — Validation Summary

- **Version:** `FileVersion=10.0.0.1`, `ProductVersion=10.0.0-beta.2`, `PhaseTag=Phase 10.0 Beta 2`
- **EXE:** `Ahenk.exe` (`1,531,392` B, `SHA256=EBF4127DD7680F56EF86AAE7989279D9FA7EFEEF70753A2B7D05C89C7771CC14`)
- **60s Startup Stability:** `STABLE_60S=True`, `RESPONDING=True`, `WS=209.5 MB`
- **Full Regression (`[A]..[AG]`):** `PASSED=4743 FAILED=0` (`ExitCode=0`)
- **Rollback Verification:** `PASS`
- **Distinct A/B 3-Monitor CPU Simulation (3 reps x 90f):**
  - `A (BitmapCache ON, Uncached Text)`: `38.22 ms`
  - `B (No BitmapCache, Uncached Text)`: `27.90 ms`
  - `C (No BitmapCache + Cached Text)`: `26.91 ms`
  - `D (Ambient Dynamic OFF)`: `24.06 ms`
  - `E (Reduced Glow + Rim Eco)`: `25.20 ms`
  - `F (3rd Screen Disabled Skip)`: `17.32 ms`
- **Visuals (`outputs/phase100beta2/`):** `8/8` unique opaque PNGs + `9/9` genuine animated GIFs (`DUPLICATES=0`, `BLANK_OR_TRANSPARENT=0`).
- **Decision:** **CONDITIONAL RC**
