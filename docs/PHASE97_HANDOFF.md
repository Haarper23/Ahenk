# AHENK — Phase 9.7 Engineering Handoff

## 1. Current State (`0.9.6.1`)
- **Active Project Directory:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5`
- **Build Output:** `Ahenk.exe` (`1,177,088 bytes`, `.NET Framework 4.8`, C# 5, x64, zero external production dependencies).
- **Regression Gate:** `.\test.ps1` (`[A]..[R]`) passes `PASSED=3802 FAILED=0`.
- **Visual Evidence:** `outputs\phase961\` contains all 18 exported scenarios (`450`-frame 15.0s `30 FPS` animated GIFs + 4 lossless keyframe PNGs each).

## 2. Stabilized Foundation Ready for Phase 9.7
1. **True Multi-Display Ownership:** `DualPerspective` cleanly separates participant `RelayIndex` (`0..RelayCount-1`) from non-lyric roles (`RelayIndex = -1`), selects at most 1 `"AlbumCanvas"` via `SelectPrimaryViewportIndex`, and preserves manual roles on non-Relay stages.
2. **Real Media-Time Choreography:** `EvaluateChoreography(...)` computes deterministic `WordJourney` turns (`<0.14s` micro-word grouping) and linear `FocusTransfer` (`1.0 / 0.62 / 0.42`) propagated through `LyricStageHost.SetChoreographyState(...)` and `PanoramaStageWindow`.
3. **Hardened Story Engine:** `LyricStoryParser` and `LyricStoryStore` enforce strict `schemaVersion == 1` typing, finite non-negative timings, UNC rejection, size cap (`<= 64 KB`), and track-bound cleanup wired directly into `StudioWindow` & `StudioCoordinator`.
4. **Refined Core Styles:** `CodeFlow`, `KineticType`, `Editorial`, and `Messenger` render cleanly across landscape, portrait, reduced-motion, pause/seek, and track-switch states.

## 3. Recommended Phase 9.7 Priorities
1. **Interactive Live Hardware Acceptance Pass:** Run `-LiveSpotifyLyrics`, `-LiveDual`, `-LiveTriple`, and `-LiveAmbient` on multi-monitor hardware (e.g., 1920x1080@180Hz + 1080x1920@144Hz + 1097x617@60Hz) to capture real desktop frame pacing & SMTC drift.
2. **Visual Story Timeline Editor:** Add an optional interactive cue editor UI in `StudioWindow` on top of `LyricStoryDocument` / `LyricStoryStore` so users can author/save `.json` stories without leaving AHENK.
3. **Installer & Commercial Polish (`package.py` / Onboarding):** Re-verify MSI/ZIP packaging with `docs\examples\sample_story.json` bundled and refine first-run onboarding for multi-monitor `DualPerspective` presets.
4. **Code Hygiene Before Release:** Commit clean working tree changes and reconcile `Ahenk.csproj` with any future source additions (`test.ps1` auto-discovers files while Visual Studio `.csproj` tracks explicit `<Compile Include>`).
