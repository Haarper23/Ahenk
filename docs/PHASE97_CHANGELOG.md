# AHENK — Phase 9.7 Changelog (`0.9.6.1` → `0.9.7`)

## Version Bump
- `src\App\Version.cs`: Bumped assembly & product version to `0.9.7` (`Phase 9.7`).

## Phase 9.7.0 — Closure of Phase 9.6.1 Independent Review Findings
1. **Story Import Race Condition (`src\App\StudioCoordinator.cs`):** `ImportStory()` now captures `RuntimeKey` + `transitionController.CurrentGeneration` before opening `OpenFileDialog`; `CanCommitStoryImport` & `TryCommitStoryImport` reject imports if track changed, returned (`A -> B -> A`), or session closed.
2. **Fast Vocal `WordJourney` Flicker (`src\Services\Displays\DualPerspective.cs`):** Anchors `WordJourney` transition easing to `GroupStartTimes` (first word of owner turn group) instead of individual micro-word timestamps so `<0.14s` consecutive words never dip opacity back to `0.42`.
3. **Word Cue Caching (`src\UI\LyricsEngine\LyricCueBuilder.cs`):** Added `CachedLyricTimeline` + bounded LRU cache (`16` entries) with precomputed `CueTurns`, `GroupStartTimes`, `PrevCueIdxForTurn`, and `FirstVocalLineIndex`.
4. **FocusTransfer First-Vocal Bug (`src\Services\Displays\DualPerspective.cs`):** Starts `FocusTransfer` turn tracking at `FirstVocalLineIndex` instead of `lines[0].At`, handling `0s`/`5s`/`30s` silence intros and all-instrumental tracks safely.
5. **Story End Time Accuracy (`src\UI\LyricsEngine\LyricStoryEngine.cs`):** Preserves explicit valid `end` spans (`<= 3600s`) without `15.0s` clamping; explicit `end` takes precedence over `duration`; `FindActiveCue` respects `c.End ?? (c.Time + c.Duration)`.
6. **Visual Exporter Parity (`tests\Visuals\Phase961VisualExporter.cs` & `Phase97VisualExporter.cs`):** Removed artificial `0.15` opacity floor.

## Phase 9.7.1 — Spotify Intelligence, PlaybackClock & Lyrics Intelligence
- `src\Domain\Models.cs`: Added `Ambiguous` confidence level, extended `TrackIdentity` (`SourceId`, `NormalizedTitle`, `PrimaryArtist`, `VersionTags`, `Revision`) and `PlaybackSnapshot` (clock/sync telemetry).
- `src\App\TrackTransitionController.cs`: Added `TransitionPhase` lifecycle tracking + `NotifyVocalEntered`.
- `src\Services\Media\SpotifySessionService.cs`: Added `SpotifySessionState`, `SessionCandidateInfo`, `SelectBestSessionIndex` (explicit Spotify priority & non-Spotify browser rejection), idempotent `Watch`, and recovery poll backoff.
- `src\Services\Media\PlaybackClock.cs`: Added out-of-order and duplicate SMTC rejection, `0–20 ms` deadzone, sleep-gap bounds, drift metrics, and `CreateSnapshot(...)`.
- `src\Services\Lyrics\LyricsMatchScorer.cs`: Unicode FormC + smart-quote/dash normalization preserving Turkish (`İ/I/ı/i/Ş/Ğ/Ç/Ö/Ü`), instrumental-tag conflict rejection, and `SelectBestWithAmbiguity`.
- `src\Services\Lyrics\LyricsService.cs`: Bounded exponential backoff + `Retry-After` on HTTP `429`/`5xx`, ambiguity marking, and `.ConfigureAwait(false)` deadlock prevention.
- `src\Services\Lyrics\LyricsCacheStore.cs`: Bounded `64`-entry disk-validated L1 LRU cache, 15m TTL verified no-match negative cache, corrupt file isolation, and `ClearAllCache()`.

## Phase 9.7.2 — Word-Level Vocal Sync, Calibration & Diagnostics
- `src\Services\Lyrics\TtmlParser.cs` + `Ahenk.csproj` + `src\Services\Lyrics\LrcParser.cs`: Safe DTD-prohibited `.ttml` native word parser (`<= 512 KB`).
- `src\Services\Lyrics\WordTimingEstimator.cs`: Grapheme-aware (`StringInfo`) length and sustained vowel elongation heuristics (`Aaaaaah`) bounded within line & silence intervals.
- `src\UI\LyricsEngine\LyricFrameContext.cs` & `LyricStageHost.cs`: Exposed unified `IsInVocalGap`, `TimingSourceLabel`, `FrameId`, and `CurrentContext`.
- `src\Domain\LightSettings.cs`, `src\Services\Audio\AudioSpectrumService.cs`, `src\UI\Windows\StudioWindow.cs`, `src\UI\Controls\LyricsDiagnosticsPanel.cs`, `src\App\StudioCoordinator.cs`: Added `PerAudioDeviceOffsetsMs`, endpoint tracking, UI calibration hints, and extended non-intrusive diagnostics telemetry.
