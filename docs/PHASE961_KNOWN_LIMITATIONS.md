# AHENK — Phase 9.6.1 Known Limitations

1. **Live Multi-Monitor / Live Spotify Hardware Runs Not Executed Here:**
   `-LiveSpotifyLyrics`, `-LiveCurrent`, `-LiveTriple`, `-LiveDual`, and `-LiveAmbient` require active physical desktop windows / live Spotify SMTC sessions and were not executed in this verification pass. Automated verification rests on the 3,802-assertion `[A]..[R]` offline/offscreen test suite and the 5-second `Ahenk.exe` launch smoke test.
2. **Offline Story Data Remains Track-Bound Manually:**
   Phase 9.6.1 provides strict JSON schema validation, local file import (`Hikaye İçe Aktar…`), removal, preview, and track-change reset, plus automatic Story mode (`CodeFlow`). There is not yet an embedded in-app Story timeline editor/authoring GUI or remote community Story repository.
3. **Word-Level Timing When Only Line-Level LRC Exists:**
   Cross-display `WordJourney` and per-word styles operate cleanly on enhanced word-timed LRC; when a track provides only line-level LRC, `WordTimingEstimator` supplies estimated word offsets (`IsEstimatedWordTiming = true`), whereas `PlainText` intentionally falls back to a stable single-primary presentation to avoid misleading word-hopping.
4. **Offline Visual Exporter Scope (`09_companion_display` M3):**
   In `Phase961VisualExporter`, multi-display thumbnails wrap `LyricStageHost` inside monitor bezels so `"Ambient"` displays render `Constellation` preview unless rendered standalone (`11_ambient_motion` renders `AmbientScene` directly); runtime multi-monitor windows (`PanoramaStageWindow` / `DisplaysManager`) handle dedicated roles natively.
5. **GIF Output Constraints (No External `ffmpeg` Dependency):**
   In keeping with AHENK's zero-external-production-dependency rule (`ffmpeg` not present), `preview.gif` exports use `.NET` `GifBitmapEncoder` 256-color quantization at `640x360` (`360x640` portrait), paired with lossless full-resolution `1280x720` (`720x1280` portrait) PNG keyframes for crisp typography review.
