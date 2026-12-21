# AHENK Phase 9.6 Validation Report (`0.9.6`)

## 1. Automated Verification Summary
All checks ran after final production edits (`CodeFlowRenderer.cs`, `EditorialRenderer.cs`, `DualPerspective.cs`, `MessengerRenderer.cs`):

| Check Command | Scope | Result |
| :--- | :--- | :--- |
| `.\build.ps1` | Clean x64 C# 5 compile (`csc.exe`) | **PASSED** (`Ahenk.exe`, `1,159,168` bytes, exit 0) |
| `.\test.ps1` | Full regression + new suite `[A]..[Q]` | **PASSED** (`PASSED=3503 FAILED=0`, exit 0; baseline was `3436`) |
| `.\test.ps1 -Phase96Benchmark` | Phase 9.6 sync/layout timings | **PASSED** (`0.242 / 0.275 / 0.202 / 0.300 ms`, exit 0) |
| `.\test.ps1 -ExportPhase96Visuals` | PNG grids, 3-screen strip & 20 FPS GIFs | **PASSED** (`EXPORT_P96_DONE`, exit 0) |
| `.\test.ps1 -TimingOnly` | 19 styles × 9 FPS continuous timing sweep | **PASSED** (`styles=19|samples=1539|medianErrMs=3,92|p95ErrMs=4,28|maxErrMs=10,27|failures=0`) |
| `Ahenk.exe` 5s Smoke Test | Real desktop window launch & stability check | **PASSED** (`pid=20464|alive=True|workingSetMB=294,5|threads=35`) |

## 2. Highlights Observed in `[A]..[Q]` (`task-4362`)
- **`[O]` 19-Style Continuous Matrix (`7.5.1`)**: All `19/19` styles (`AhenkSignature`..`Editorial`) report `True` with zero wrong highlights or pixel seek diffs.
- **`[O]` 24-Mode Lighting Continuity**: All `24/24` modes pass spatial continuity (`worstCircularDelta=0.1302` in `[P]`).
- **`[P]` Light 9.5 & Async Ownership**: OKLab retarget-from-visible-frame, `ReducedMotion` snap, and 60 async ownership matrix checks pass.
- **`[Q]` Phase 9.6 Checks (`+67` new assertions)**:
  - Refresh-rate pixel parity & `LyricMotionDirector` invariance verified at `30, 60, 120, 144, 165, 180 Hz`.
  - Pause pixel freeze (`diff=0`), seek snap, and `ReducedMotion` curve collapsing verified.
  - `Messenger 2.0` 4 layouts (`Auto`, `Left`, `Dialogue`, `Centered`) + pre-cue isolation & typing indicator suppression verified.
  - `LyricStoryParser` verified for v1 schema allowlist & rejection of `schemaVersion` mismatch / unsafe `script` payloads.
  - `MusicDirectionEngine` verified for neutral mode when disabled + hysteresis section ramp without rapid thrashing.
  - `DualPerspective` 6 choreography modes (`Relay`, `WordJourney`, `FocusTransfer`, `CinematicPanorama`, `CompanionDisplay`, `AdaptiveArrangement`) verified across 3-display portrait+landscape setups and `3 -> 1` detach fallback.
  - `AmbientScene` 8 backdrops verified with `SkyBuildCount == 1` across dynamic frames.

## 3. Visual Inspection Verification (`outputs\phase96\`)
All PNGs and start/mid/end GIF keyframes were opened and inspected directly:
- Caught & fixed gutter line number overlap (`02` colliding with `Ş`) in `CodeFlowRenderer.cs`.
- Caught & fixed Turkish uppercase locale (`I`/`ı`) in `EditorialRenderer.cs` header (`tr-TR`).
- Re-exported and re-inspected updated `code_flow_2.png`, `editorial_2.png`, and `code_flow_2_start.png` / `_mid.png` / `_end.png`.

## 4. Not Tested / Out of Scope
- Live interactive runs (`-LiveSpotifyLyrics`, `-LiveCurrent`, `-LiveTriple`, `-LiveDual`, `-LiveAmbient`) were NOT executed without explicit authorization (`NOT TESTED`).
