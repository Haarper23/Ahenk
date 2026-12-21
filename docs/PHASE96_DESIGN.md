# AHENK Phase 9.6 Architecture & Visual Design (`0.9.6`)

## 1. Visual Language & Core Modules
Phase 9.6 builds directly on the Phase 9.5 codebase (`Ahenk-5.5`, Windows x64, .NET Framework 4.8, WPF, C# 5, zero external production dependencies):

- **Shared Deterministic Motion Layer (`src\UI\LyricsEngine\LyricMotionDirector.cs`)**:
  - Evaluates `MotionCurve` (`Smooth`, `Spring`, `Whisper`, `Mechanical`) through `DirectorMotionProfile` configurations (`Editorial()`, `Messenger()`, `Kinetic()`, `CodeFlow()`).
  - Driven strictly by media time (`EffectiveLyricTime`) and cue timestamps, decoupled from wall-clock `dt` / frame rate.
- **Music Intelligence (`src\Services\Lighting\MusicDirectionEngine.cs`)**:
  - Evaluates verified `AudioFrame` features (`Energy`, `Bass`, `FluxOnset`, `BeatStrength`, `EnergyTrend`) alongside lyric density and instrumental breaks to classify sections (`Intro`, `Calm`, `Verse`, `BuildUp`, `HighEnergy`, `ChorusCandidate`, `Instrumental`, `Outro`).
  - Uses hysteresis confirmation (`1.2s–2.0s`) and a section cooldown (`6.0s` standard / `2.5s` urgent boundaries) so visuals evolve smoothly without oscillation.
  - Neutralizes cleanly when `IntelligentDirectionEnabled == false` or `ReducedMotion == true`.
- **Stage Typography & Story Engine (`src\UI\LyricsEngine\`)**:
  - `MessengerRenderer.cs` (Messenger 2.0): Direct alpha frozen brushes (zero `dc.PushOpacity`), specular top bubble highlight, 4 layouts (`Auto`, `Left`, `Dialogue`, `Centered`), and optional typing indicator suppressed on rapid cues (`<0.55s`) and long instrumental breaks (`>4.0s`).
  - `CodeFlowRenderer.cs` + `LyricStoryEngine.cs` (Code Flow 2.0): Code-editor line-number gutter, syntax token underline & cursor, plus strict schema-validated JSON parser (`schemaVersion == 1`, allowlisted `LyricStoryEventType`, script-key rejection) and auto-synthesized IDE telemetry widgets.
  - `KineticTypeRenderer.cs` (Kinetic Type 2.0): Controlled spring overshoot, depth-retreated history cues, section-aware punch, and safe-area clamping for Turkish multi-character diacritics (`Şğüöçıİ`).
  - `EditorialRenderer.cs` (Editorial 2.0): Folio masthead with music-section tag, hairline progress rule, and responsive column geometry for Portrait and Ultrawide viewports.
- **Ambient 2.0 (`src\UI\Controls\AmbientScene.cs`)**:
  - Adds `DeepSpace`, `MidnightOcean`, `MountainDusk`, and `PureBlackOled` backdrops alongside `Aurora`, `Midnight`, `Album`, and `Custom`.
  - Caches static `DrawingGroup` (`sky`) separately from dynamic twilight/starlight/wave overlay layers.
- **Studio Settings & UI Exposure**:
  - Exposed in `StudioWindow.cs` (Lyrics Advanced Panel) and `StudioWindow.Phase5Shell.cs` (Displays & Ambient sections) with backward-compatible JSON deserialization defaults in `src\Domain\LightSettings.cs`.
