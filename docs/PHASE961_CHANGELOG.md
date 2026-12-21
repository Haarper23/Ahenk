# AHENK — Phase 9.6.1 Changelog (`0.9.6` → `0.9.6.1`)

## Version & Build
- `src\App\Version.cs`: Version bumped from `0.9.6` (`Phase 9.6`) to `0.9.6.1` (`Phase 9.6.1`).

## P0 — Cross-Display Relay Ownership, Primary Selection & Choreography
- `src\Services\Displays\DualPerspective.cs`:
  - Added `SelectPrimaryViewportIndex` so Companion/Adaptive modes assign `"AlbumCanvas"` to at most 1 viewport cleanly (preferring physical primary when selected, else center/main).
  - Added `IsExcludedFromLyricRelay` and `IsLyricCapableRole`; separated role assignment and relay indexing into two passes so excluded roles (`AlbumCanvas`, `Clock`, `Ambient`, `Mirror`, `Panorama`) receive `RelayIndex = -1` and do not inflate `RelayCount`.
  - Implemented media-time `WordJourney` (consecutive word distribution across participants with `<0.14s` micro-word stabilization), linear `FocusTransfer` (`dist == 0` active `1.0`, `dist == 1` neighbor `0.62`, `dist >= 2` distant `0.42`), `PlainText`/`Instrumental` non-flickering fallbacks, and `ReducedMotion` support inside `EvaluateChoreography(...)`.
- `src\UI\LyricsEngine\LyricFrameContext.cs` & `src\UI\LyricsEngine\LyricStageHost.cs`:
  - Extended `CrossDisplayChoreographyState` with `ParticipantIndex`, `ParticipantCount`, `ActiveOwnerParticipant`, `IsOwnerDisplay`, `FocusScale`, `StageOpacity`, `StageShiftX`, `ActiveCueText`, `IsEstimatedWordTiming`, and `ComputeSignature()`.
  - Added `SetChoreographyState(...)` and `SetCustomStory(...)` on `LyricStageHost` and included choreography signature in layout cache invalidation.
- `src\UI\Windows\PanoramaStageWindow.cs`:
  - Preserved user manual styles when `AssignedRole != "Relay"`, wired `FocusScale` + `relayShift` transform group, and fed `DualPerspective.EvaluateChoreography` into `stageHost.SetChoreographyState(...)`.

## P1 — Story Engine Hardening, UI Import/Preview & Style Polish
- `src\Domain\LightSettings.cs`:
  - Added `CodeFlowStoryMode` (`"Automatic"` / `"Custom"`), `CodeFlowCustomStoryPaths` (per-track custom story map), and `NormalizeCodeFlowStoryMode`, preserving backward compatibility on deserialization.
- `src\UI\LyricsEngine\LyricStoryEngine.cs`:
  - Hardened `LyricStoryParser.TryParseJson` (integer `schemaVersion == 1`, strict array validation for `cues`, numeric finite non-negative timings with `end >= time`, recursive unsafe-key rejection, `<= 64 KB` size limit).
  - Added `LyricStoryStore` for local `.json` loading & timestamp-keyed caching while rejecting UNC/network paths.
  - Simplified `LyricStoryRenderer.RenderWidget` by removing repetitive continuous percentage telemetry (`% enerji`) unless meaningful cue notes/tags exist.
- `src\App\StudioCoordinator.cs`, `src\UI\Windows\StudioWindow.cs`, `src\UI\Windows\DisplaysManager.cs`, `src\UI\Windows\OverlayWindow.cs`, `src\UI\Windows\SessionStageWindow.cs`, `src\Services\Displays\MultiDisplayCoordinator.cs`:
  - Wired end-to-end custom Story import/remove/preview UI controls (`Otomatik/Özel` mode, `Hikaye İçe Aktar…`, `Hikayeyi Kaldır`, `Önizle`), per-track binding, and stale story clearing on track changes / idle reset.
- `docs\examples\sample_story.json`: Added sample `schemaVersion: 1` Turkish Story file.
- `src\UI\LyricsEngine\CodeFlowRenderer.cs`, `KineticTypeRenderer.cs`, `EditorialRenderer.cs`, `MessengerRenderer.cs`:
  - `CodeFlow`: active-word edge caret tracking + `FocusBalance` scaling.
  - `KineticType`: `<0.35s` rapid-word flicker damping + `>=1.2s` progressive fill glow + `FocusBalance`.
  - `Editorial`: subtle vertical stagger & leading refinement + `FocusBalance`.
  - `Messenger`: strict `Waiting -> Typing -> Arrival -> Settled` lifecycle (`0.35s..2.6s` typing anticipation) and `Auto` speaker alternation restricted to explicit speaker-prefixed dialogue lines (`Speaker:`).

## Verification & Tooling
- `tests\Phase961\Phase961Tests.cs`: Added `[R]` regression & benchmark suite (299 assertions).
- `tests\Visuals\Phase961VisualExporter.cs`: Added 18-scenario keyframe + 15.0s/30fps animated GIF exporter (`outputs\phase961\`).
- `tests\TestRunner.cs` & `test.ps1`: Wired `[R]`, `-Phase961Only`, `-Phase961Benchmark`, and `-ExportPhase961Visuals`.
