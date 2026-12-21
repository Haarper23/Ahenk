# AHENK — Phase 9.6.1 Validation Report

- **Target Project:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5`
- **Version:** `0.9.6.1` (`Phase 9.6.1`)
- **Validation Date:** `2026-12-17`

## 1. Real-Device / Executable Verification
| Check | Command | Observed Result | Scope |
|---|---|---|---|
| Production Release/Build | `.\build.ps1` | `BUILD OK`, `Ahenk.exe` `1,177,088 bytes` | Real-device `.NET 4.8` / `csc.exe` build |
| Runtime Launch Smoke | `Start-Process Ahenk.exe; Start-Sleep 5` | `SMOKE_EXE\|alive5s=True\|pid=53368\|wsMB=250.6` | Real-device 5s startup & clean process stop |

## 2. Automated Suite & Simulation Verification (`[A]..[R]`)
| Check | Command | Observed Result | Scope |
|---|---|---|---|
| Full Regression Suite `[A]..[R]` | `.\test.ps1` | `PASSED=3802 FAILED=0` | Offscreen / WPF / domain / service simulation |
| Phase 9.6.1 Suite `[R]` (isolated) | `.\test.ps1 -Phase961Only` | `PASSED=299 FAILED=0` | `tests\Phase961\Phase961Tests.cs` |
| Phase 9.6.1 Micro-Benchmark | `.\test.ps1 -Phase961Benchmark` | `choreo_p50=0,005ms`, `choreo_p95=0,008ms`, `sync_p50=0,225ms`, `sync_p95=0,380ms`, `rtbRender_p50=0,79ms`, `rtbRender_p95=1,04ms`, `rtbRender_p99=1,09ms` | Offscreen CPU / `RenderTargetBitmap` |
| Phase 9.6.1 Visual Export (18 scenarios) | `.\test.ps1 -ExportPhase961Visuals` | `EXPORT_P961_DONE\|scenarios=18`, 18 x 4 PNG keyframes + 15.0s 30 FPS GIF (`450` frames, `changing=378..449/449`) | Offscreen WPF rendering (`outputs\phase961\`) |

## 3. Verified Requirements Matrix
1. **P0 Multi-Display Relay Ownership (`DualPerspective.cs` + `PanoramaStageWindow.cs`):** Verified in `[R]` (`CheckRelayOwnershipAndExclusions`) across `AlbumCanvas+Relay+Relay`, `AlbumCanvas+Relay`, `Clock+Relay+Ambient`, `AlbumCanvas+Mirror+Panorama`, and `Relay+Relay+Relay`. Non-lyric displays receive `RelayIndex = -1` and are excluded from `RelayCount`; manual non-relay roles retain their own explicit style in `PanoramaStageWindow`.
2. **P0 Primary Selection & Multi-Monitor Matrix (`DualPerspective.SelectPrimaryViewportIndex`):** Verified in `[R]` (`CheckPrimarySelectionAndDisplayMatrix`) over single, dual, triple, mixed DPI (`1.0`, `1.25`, `1.5`, `1.75`), portrait, mixed-resolution (`1080x1920 + 2560x1440 + 1366x768`), unselected-primary, and `3 -> 2 -> 1 -> 2 -> 3` disconnect/reconnect topologies.
3. **P0 WordJourney & FocusTransfer (`DualPerspective.EvaluateChoreography` + `LyricStageHost.SetChoreographyState`):** Verified in `[R]` (`CheckWordJourneyAndFocusTransferRendering`). `WordJourney` distributes consecutive words across relay participants while grouping `<0.14s` micro-words; linear `FocusTransfer` distinguishes active (`1.0`), neighbor (`0.62`), and distant (`0.42`) panels with verified pixel luminance delta (`maxPxDiff > 20`).
4. **P1 Story JSON Strict Validation & End-to-End Wiring (`LyricStoryEngine.cs` + `StudioCoordinator.cs` + `StudioWindow.cs`):** Verified in `[R]` (`CheckStoryValidationAndImportFlow`) for valid Turkish UTF-8 JSON, fractional schemaVersion (`1.4`), non-object `cues` entries, negative/NaN/Infinity timings, `end < time`, script keys, >64 KB rejection, `LyricStoryStore` load/cache/invalidate, and track-change cleanup.
5. **P1 Style Motion Polish & Lighting Continuity (`CodeFlowRenderer`, `KineticTypeRenderer`, `EditorialRenderer`, `MessengerRenderer`):** Verified across `[Q]`, `[R]`, and `outputs\phase961\` visual captures.

## 4. Explicitly NOT TESTED Live Hardware / Live Spotify Commands
The following live interactive multi-monitor / live Spotify session tests were **NOT** executed during this verification pass (`NOT TESTED`):
- `.\test.ps1 -LiveSpotifyLyrics`
- `.\test.ps1 -LiveCurrent`
- `.\test.ps1 -LiveTriple`
- `.\test.ps1 -LiveDual`
- `.\test.ps1 -LiveAmbient`
- `.\test.ps1 -ProbeSpotify` / `.\test.ps1 -BenchmarkTriple`
