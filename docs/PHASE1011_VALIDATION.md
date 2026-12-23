# AHENK 10.1.1 — Album Cinema Polish, Performance & Engineering Hardening Validation

- **Branch:** `feature/10.1-album-cinema`
- **Target Version:** `ProductVersion: 10.1.1-preview.1` | `FileVersion: 10.1.1.1` | `PhaseTag: Phase 10.1.1 Album Cinema`
- **Preview Executable:** `Ahenk.AlbumCinema.exe` (`1,561,088 bytes`, `2026-12-22 13:21:19`, `SHA-256: B1E51A2F86196B787992DBF4EA09E461CAF8C2FF629F1D0B2D13DA8C4DBCFE95`)
- **Protected RC3 Executable:** `Ahenk.exe` (`10.0.0.5` / `10.0.0-rc.3`, `SHA-256: 0EBE714D4B920D66F600AA7AFB8262D111D6A03F5001892B5EEEE9A628350887` — **UNTOUCHED**)

## 1. Baseline Findings
- Baseline `test.ps1 -AlbumCinema`: `23 passed, 0 failed`.
- Baseline `test.ps1 -TimingOnly`: `19 styles, 1539 samples, medianErrMs=3.92, p95ErrMs=4.28, maxErrMs=10.27, failures=0`.
- Protected RC3 `Ahenk.exe` hash matched `0EBE714D4B920D66F600AA7AFB8262D111D6A03F5001892B5EEEE9A628350887`.

## 2. Actual Bugs Identified & Fixed
1. **Resource & Clock Retention on Mode Exit / Close (`AlbumCinemaScene.cs`, `SessionStageWindow.cs`):** Added `AlbumCinemaScene.Release()` and `JacketTransition.Cancel(Image)` and wired both into `SessionStageWindow.SetPresentationMode` and `SessionStageWindow.Closed`.
2. **Style Selector Reappearing Over Album Cinema (`SessionStageWindow.cs:SetStyle`):** Gated style buttons/dropdown visibility with `presentationMode != FullscreenPresentationMode.AlbumCinema`.
3. **Hidden Controls Animating During Album Cinema (`SessionStageWindow.cs:Update`):** Skipped `jacket.Set(cover, ...)` and `backdrop.Source = image` when `cinema != null`.
4. **Reduced-Motion Partial Cancellation (`AlbumCinemaScene.cs`):** Explicitly snaps `ExpansionProperty` to target (`0` or `1`), calls `Compose(target)`, and cancels `JacketTransition`.
5. **Stale Accent Color in Lyric Cache & Hardcoded DPI (`AlbumCinemaLyrics.cs`):** Tracked `highlightedColor` in `LyricLayout.SetHighlight` and passed live `VisualTreeHelper.GetDpi(this).PixelsPerDip` into `FormattedText` and cache keys.
6. **Per-Frame `FormattedText` Allocations & Paused Redraws (`AlbumCinemaLyrics.cs`, `AlbumCinemaBackdrop.cs`):** Added `CachedTextSlot` single-slot caches for artist, title, previous, next, and gap lines; froze all static brushes; skipped `InvalidateVisual()` when paused and unchanged.
7. **Lazy `TransformedBitmap` Retaining Full-Res Source (`AlbumCinemaBackdrop.cs`):** Materialized soft thumbnail once into a frozen ~28×28 `Bgr32` `BitmapSource` and computed average luminance for adaptive bright/dark artwork contrast.
8. **Turkish Case Conversion & Hit-Testing (`AlbumCinemaLyrics.cs`, `StudioWindow.Player.cs`):** Switched artist uppercase to `CultureInfo("tr-TR")` (`i -> İ`) and guarded album art click on `cover.Source != null && waitingStageOverlay.Visibility != Visibility.Visible` with `e.Handled = true`.
9. **Preview Build Target Guard (`build.ps1`):** Broadened preview routing to `$Preview -or $stagedPv -like '10.1.*-preview.*' -or $stagedPv -like '*-preview.*'`.
10. **Centralized Version Expectations (`tests/TestVersionExpectations.cs`):** Replaced 14 duplicate hardcoded version assertions across legacy phase suites with `TestVersionExpectations.CurrentProductVersion` / `CurrentPhaseTag`.

## 3. Exact Files Modified / Added
- Modified: `src/UI/Controls/AlbumCinemaBackdrop.cs`, `src/UI/Controls/AlbumCinemaLyrics.cs`, `src/UI/Controls/AlbumCinemaScene.cs`, `src/UI/Windows/SessionStageWindow.cs`, `src/UI/Windows/StudioWindow.Player.cs`, `src/App/Version.cs`, `build.ps1`, `tests/AlbumCinemaTests.cs`, and 14 phase test files (centralized version constants).
- Added: `tests/TestVersionExpectations.cs`, `outputs/phase1011/**`, `docs/PHASE1011_VALIDATION.md`.

## 4. Offscreen Performance Measurements (`outputs/phase1011/04_performance/benchmark.md`)
> Note: Offscreen WPF `RenderTargetBitmap` CPU rasterization only — NOT physical GPU/DWM present FPS.

| Scenario | Resolution(s) | Avg (ms) | P95 (ms) | Alloc / 60f (KB) |
|---|---|---:|---:|---:|
| Single Monitor (Playing) | 1920x1080 | 38.22 | 49.36 | 40 |
| Single Monitor (Paused) | 1920x1080 | 39.40 | 47.82 | 40 |
| Dual Monitor (Landscape + Portrait) | 1920x1080 + 1080x1920 | 75.11 | 89.55 | 72 |
| Triple Monitor (Adaptive) | 1920x1080 + 1080x1920 + 2560x1440 | 146.21 | 175.59 | 104 |

- 40x Enter/Exit `Release()` Net Managed Heap Delta: **`23 KB`**.

## 5. Test Results
- `.\test.ps1 -AlbumCinema` (`outputs/phase1011/05_regression/album_cinema_results.txt`): **`141 passed, 0 failed`** (`ExitCode=0`).
- `.\test.ps1 -TimingOnly` (`outputs/phase1011/05_regression/timing_results.txt`): **`19 styles, 1539 samples, medianErrMs=3.92, p95ErrMs=4.28, maxErrMs=10.27, failures=0`** (`ExitCode=0`).
- `.\test.ps1 -Phase982Only` (`outputs/phase1011/05_regression/phase982_lyrics_results.txt`): **`33 passed, 0 failed`** (`ExitCode=0`, headless lyrics matching & O(1) cache verification).

## 6. Screenshots & Animated Previews
- Screenshots (`outputs/phase1011/02_screenshots/`): 10 resolutions (`1280x720`, `1920x1080`, `2560x1440`, `3840x2160`, `1080x1920`, `1440x2560`, `2560x1080`, `3440x1440`, `1366x768`, `1024x768`), 5 DPI scales (`100%`–`200%`), plus bright/dark/monochrome/estimated/instrumental/no-metadata Turkish state captures. Visually inspected `res_1920x1080.png`, `res_1080x1920.png`, `res_3440x1440.png`, and `state_bright_artwork.png`.
- Animations (`outputs/phase1011/03_animations/`): `01_landscape_playback.gif`, `02_portrait_playback.gif`, `03_album_cover_transition.gif`, `04_full_bleed_transition.gif`, `05_word_highlighting.gif`, `06_rapid_track_change.gif`, `07_reduced_motion.gif`, `08_dark_bright_artwork.gif` (all verified for exact duration, zero black frames, and real frame progression).

## 7. Explicitly Unverified Behavior (`NOT VERIFIED`)
- Live Spotify desktop playback & 6-track real audio vocal alignment (forbidden by background-only safety rules).
- Physical GPU/DWM fullscreen 60 FPS presentation on live monitors (forbidden by background-only safety rules).
- Interactive `SessionStageWindow` mouse/keyboard/tray window tests (offscreen-only validation performed).

## 8. Final Executable & RC3 Protection Verification
- Preview: `Ahenk.AlbumCinema.exe` | `10.1.1.1` / `10.1.1-preview.1` | `SHA-256: B1E51A2F86196B787992DBF4EA09E461CAF8C2FF629F1D0B2D13DA8C4DBCFE95`.
- RC3: `Ahenk.exe` | `10.0.0.5` / `10.0.0-rc.3` | `SHA-256: 0EBE714D4B920D66F600AA7AFB8262D111D6A03F5001892B5EEEE9A628350887` (`RC3_INTACT=True`).
