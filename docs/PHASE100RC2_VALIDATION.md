# AHENK 10.0 RC2 — Final Validation & Stable Release Gate Report

- **Release:** `10.0.0-rc.2` (`FileVersion: 10.0.0.4`, `PhaseTag: Phase 10.0 RC2`)
- **Single-Source RunId:** `RC2-20261221-152529-3c9da1` (`2026-12-21T15:25:29.1463803Z`)
- **Production EXE:** `Ahenk.exe` (`1,541,120 bytes`, `SHA-256: 8621C440A48A7DDBE5BEA26CD3E2AA7A0CAB834350FEAEFC225F116E32B6A50D`)
- **Full Regression (`[A]..[AJ]`):** `4800 PASS / 0 FAIL` (`ExitCode=0`)
- **Rollback Audit (`File.Replace`):** `PASS` (`BLOCKED_ON_LOCK=True`, `PRESERVED_ON_FAIL=True`, `REPLACED_WHEN_FREE=True`, `ROLLBACK_RESTORED=True`)
- **60s Live Startup Stability:** `STABLE_60S=True`, `RESPONDING_60S=True`, `WorkingSet=212.4 MB`, `Handles=2500`, `Threads=118`
- **Decision:** **`CONDITIONAL STABLE`**

## 1. RC2 Production Improvements
1. **AmbientScene Optimization (`src/UI/Controls/AmbientScene.cs`):**
   - Pre-rasterized static sky once into an exact 1:1 opaque frozen `PixelFormats.Bgr32` `BitmapSource` (`NearestNeighbor` 1:1 opaque blit) + cached 64×64 radial glow sprites for dynamic overlay.
   - Measured A/B (`RunId: RC2-20261221-152529-3c9da1`): **`9.52 ms -> 4.94 ms` (`-4.58 ms` / `-48.1%`)**.
2. **Rim Lighting Optimization (`src/UI/Controls/Rim.cs`):**
   - Precomputed `lutInvGlowRadius` + static 1024-entry `LinearToSrgbLut` + `Parallel.For` 4-strip computation for both glow and core strips (UI-thread `WritePixels`).
   - Measured A/B: **`7.05 ms -> 6.98 ms` (`-0.06 ms` / `-0.9%`)**.
3. **Offscreen CPU Multi-Display Benchmark (NOT Physical GPU FPS):**
   - Single: `13.09 ms`, Dual: `15.32 ms`, Triple: **`23.36 ms`** (down from `30.31 ms` in RC1, `-23.0%`), 3rd Disabled: **`16.12 ms`** (`< 16.67 ms`).
4. **Unified Auto Monitor Role Display (`MultiDisplayCoordinator.PreviewEffectiveRoleForDisplay`):**
   - Both `TrayFlyoutWindow` (`03_monitor_roles/tray_displays_auto_resolved.png`) and `StudioWindow.Phase5Shell` resolve Auto monitor labels through the production engine and render `"Otomatik · <Rol>"` matching `AssignedRole`.
5. **Real Renderer Lifecycle Instrumentation (`MultiDisplayCoordinator`):**
   - Tracks `TotalWindowsCreated`, `TotalWindowsClosed`, and `PerDisplaySyncCount`, and unsubscribes `RenderCpuMeasured` & `EscapePressed` when closing disabled windows.
6. **All 19 Styles Word/Line Timing + CodeFlow Character Timing:**
   - Verified all 19 registered styles (`LyricFrameContext.AllStyleIds`), pause freeze, forward/backward seek, 10-minute synthetic drift = `0.00 ms`, and monotonic CodeFlow rap character progression.
7. **100 Distinct Artwork Stress + 30x Lifecycle + Real Exception Capture:**
   - Sustained Heap `+160 KB`, Handles `-4`, Threads `0`, Captured Exceptions `0` (`AppDomain.CurrentDomain.UnhandledException`).
8. **Visual Audit (`outputs/phase100rc2/`):**
   - `8` unique opaque PNGs, `8` motion GIFs (`DUPLICATES=0`, `BLANK=0`), single `RunId` synced across `run_metadata.json`, `readiness.md`, and all markdown reports.

## 2. Unverified Live Environment Items (Why `CONDITIONAL STABLE`)
1. **Interactive 6-Track Live Spotify Playback & Vocal Drift:** `NOT VERIFIED` (`SPOTIFY_RUNNING=0` during runtime check).
2. **Physical GPU/DWM Live Present FPS & 3rd Physical Monitor:** `NOT VERIFIED` (`2` physical displays connected: `\\.\DISPLAY2` Primary `1920x1080`, `\\.\DISPLAY1` Portrait `1080x1920`).
3. **15–30 Minute Real Wall-Clock Interactive Soak:** `NOT VERIFIED` (60s live startup + accelerated 100-artwork/30x-lifecycle stress passed).
