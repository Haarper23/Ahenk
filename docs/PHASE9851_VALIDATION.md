# AHENK — PHASE 9.8.5.1 VALIDATION REPORT

## 1. Executive Summary
- **Active Workspace:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5`
- **Version:** `9.8.5.1` (`AssemblyVersion`, `AssemblyFileVersion`, `AssemblyInformationalVersion` / `ProductVersion`, `AppVersionInfo.Version`)
- **Production Build (`build.ps1`):** `PASS` (`ExitCode=0`, `Ahenk.exe` rebuilt from `0.9.8.3` → `9.8.5.1`, SHA256 verified, launched & verified live)
- **Full Regression Suite (`test.ps1`, `[A]..[AA]`):** `PASS` (`PASSED=4507 FAILED=0`, `ExitCode=0`, Phase 9.8.5.1 `[AA]` = `153/153`)
- **Final Decision:** **CONDITIONAL GO** (All P0 code integrations, production EXE build/launch, and 4,507 regression tests pass; 6-track live Spotify vocal validation and physical multi-monitor hardware verification remain `NOT RUN` for manual desktop verification.)

## 2. Bulunan Gerçek Kök Nedenler
1. **Stale Production EXE:** Previous `build.ps1` failed with `CS0016` while `Ahenk.exe` (`0.9.8.3`) was locked by a running instance.
2. **Source-Specific Calibration Disconnected:** `StudioCoordinator` still called legacy `GetTrackOffsetMs(track)` / `SetTrackOffsetMs(track, ms)` without passing a deterministic source fingerprint, leaving source-aware offsets unused at runtime.
3. **Manual Alternative Selection Not Persistent & Race-Prone:** `ApplyAlternativeMatch` wrote to `Online/` instead of a dedicated persistent user-selected store and did not cancel in-flight automatic online lookups.
4. **5-Line Sampling Blind Spot in `LyricStageHost`:** `ComputeO1LinesStamp` only sampled 5 line indices (`0, n/4, n/2, 3n/4, n-1`), missing in-place mutations on unsampled lines (e.g. lines 17, 37, 63, 91 of a 100-line song) and word-level timing edits.
5. **Word-Level Equivalence Gap in `LyricsMatchScorer`:** `AreEquivalentSyncedLyrics` compared line start timestamps without checking per-word timestamps/durations or strict intro/outro line-count divergence.
6. **Giant CamelCase Identifiers in Code Flow:** Long 8–10 word lyric lines collapsed into long unbreakable identifiers instead of wrapping semantically across multiple lines or readable string literals.

## 3. Değiştirilen Dosyalar
- `src/App/Version.cs` — Bumped to `9.8.5.1` (`AssemblyVersion`, `AssemblyFileVersion`, `AssemblyInformationalVersion`, `Phase 9.8.5.1`).
- `src/Domain/Models.cs` — Added `Line.GlobalMutationVersion` (atomic O(1) mutation tracking in `Line`/`Word` setters) and `LyricDocument` metadata (`IsUserSelected`, `SourceFingerprint`, `CandidateId`, `Revision`).
- `src/Services/Lyrics/LyricsCacheStore.cs` — Added deterministic SHA-256 `ComputeSourceFingerprint` & `ComputeTimingFingerprint`, `UserSelectedLyricsRecord`, dedicated `Selected/` persistence (`SaveUserSelected`, `TryLoadUserSelected`, `HasUserSelected`, `ClearUserSelected`), strict priority `Manual > Selected > Online > Legacy`, and safe legacy un-scoped offset fallback.
- `src/App/StudioCoordinator.cs` — Wired `activeSourceFingerprint` into `TrackChanged`, `DurationResolved`, `OpenLocalFile`, `SetLyricDocument`, `ResetOffset`, `SaveTrackOffsetExplicit`, `ChangeOffset`; upgraded `ApplyAlternativeMatch` via `ApplyAlternativeSelectionCore` with async cancellation & revision bump; guarded `ReloadSpotifyLyrics` against overwriting `Manual` or `UserSelected`; bumped `Line.BumpGlobalMutationVersion()` in `RebuildActiveRenderLines`.
- `src/UI/LyricsEngine/LyricStageHost.cs` — Replaced 5-line sampling with O(1) `Line.GlobalMutationVersion` check (zero per-frame hashing, 100% mutation coverage).
- `src/Services/Lyrics/LyricsMatchScorer.cs` — Upgraded `AreEquivalentSyncedLyrics` for word-level start/duration/order comparison, finite line-end checks, and intro/outro divergence; added `+3.0` scoring preference for real `WordTimed` candidates.
- `src/UI/LyricsEngine/CodeFlow/CodeFlowSemanticMapper.cs` — Added semantic multi-line wrapping (`EmitWrappedCallLines`, `AddQuotedWordsToken`) for long lines (`>= 8` words) and readable string literals for long parameter spans (`> 22` chars across `>= 3` words).
- `src/UI/LyricsEngine/CodeFlow/CodeFlowCameraDirector.cs` — Faster leftward return time constant (`0.16s`) when transitioning from long lines back to short lines.
- `tests/Phase9851/Phase9851Tests.cs`, `tests/Visuals/Phase9851VisualExporter.cs`, `tests/TestRunner.cs`, `test.ps1`, and version assertions in `tests/Phase98..Phase985`.

## 4. Üretim Entegrasyonu Düzeltmeleri
- Source-specific calibration, persistent user selection, async race cancellation, and O(1) mutation revision invalidation are all wired directly into `StudioCoordinator`, `LyricsCacheStore`, `LyricStageHost`, and `CodeFlowCompiler`.

## 5. Kaynak Kalibrasyonu Sonuçları (`PASS` — `SIMULATED`)
- Deterministic SHA-256 `fp_*` fingerprints verified identical across restarts and distinct for different timings of the same text.
- Coordinator integration verified: Source A (`+220ms`), Source B (`-150ms`), A→B→A switching, restart persistence, reset B leaves A (`+220ms`) intact, legacy un-scoped fallback preserved.
- Evidence: `outputs/phase9851/03_calibration/source_switch_results.txt`.

## 6. Manuel Seçim Sonuçları (`PASS` — `SIMULATED`)
- Pending automatic lookup A is cancelled (`IsCancellationRequested=True`) and `lyricsRevision` is bumped when user selects B.
- Priority order verified: `Manual LRC > UserSelected > Online cache`.
- Survives restart, rapid A→B→A switching, clear-to-auto recovery, and corrupt `.lrc`/`.meta.json` resilience.
- Evidence: `outputs/phase9851/03_calibration/manual_selection_results.txt`.

## 7. Code Flow Revision Sonuçları (`PASS` — `SIMULATED`)
- 100-line song loaded into real `LyricStageHost` + `CodeFlowRenderer`:
  - Unchanged frames: `TotalCompiles` constant, `CurrentLyricsRevision` constant (O(1) check, zero per-frame hashing).
  - In-place mutations on lines 17, 63, 91 (text) and line 37 word 1 (`At` timestamp) with identical `List<Line>` reference and `Count=100`: every mutation triggered automatic recompile without manual revision bumps.

## 8. Senkronizasyon Metrikleri (`PASS` — `SIMULATED`)
- **Dataset:** `outputs/phase9851/02_sync/word_timing_report.csv` (192 rows across 30 / 60 / 120 / 144 FPS, Main & Companion).
- **Main 60 FPS Summary (`timing_summary.json`):** `medianAbsMs=13.33ms`, `meanAbsMs=10.28ms`, `p95Ms=16.67ms`, `p99Ms=16.67ms`, `maxMs=16.67ms`, `earlyCount=0`, `lateCount=0`, `missingWords=0`, `clippedWords=0`, `occludedWords=0`.
- **Negative Controls (`negative_controls.txt`):**
  - `+300ms` Late Shift: `SignedErrorMs=300.0ms` → `DETECTED (PASS)`
  - `-300ms` Early Shift: `SignedErrorMs=-283.3ms` → `DETECTED (PASS)`
  - Offscreen Active Word: `CameraVisible=False, InsideViewport=False` → `DETECTED (PASS)`
  - Widget Occlusion: `CoveredByWidget=True, CameraVisible=False` → `DETECTED (PASS)`

## 9. Görsel Görünürlük Sonuçları (`PASS` — `SIMULATED`)
- Every source word's glyph bounding box is projected through real `CodeFlowCameraDirector` transform (`Pivot`, `Zoom`, `OffsetX`, `OffsetY`) and checked against `codeViewport`, safe area, and widget occlusion rect.
- Visual inspection of `codeflow_preview.png`, `now_playing.png`, `lyrics_studio.png`, and `tray_flyout.png` confirmed crisp typography, wrapped semantic lines (`remember.every("single moment we had together█`), zero widget occlusion, and sticky Lyrics Studio preview.

## 10. Spotify Canlı Test Sonuçları (`NOT RUN`)
- Live 6-track Spotify playback validation was **not run** (requires interactive user Spotify session; see `outputs/phase9851/06_spotify/live_test_results.md`). Synthetic tests are NOT reported as live vocal accuracy.

## 11. Arayüz ve DPI Sonuçları (`PASS` — `SIMULATED`)
- Rendered and inspected real WPF windows: `now_playing.png`, `quick_controls.png`, `lyrics_studio.png`, `codeflow_preview.png`, `tray_flyout.png`, `overlay_self_avoidance.png`.
- Sticky Lyrics Studio preview, Overlay self-avoidance, Tray target-monitor DPI (`MonitorFromPoint` + `GetDpiForMonitor`), and `ReducedMotion` preservation verified.

## 12. Build Doğrulaması (`PASS` — `LIVE VERIFIED`)
- Command: `powershell -ExecutionPolicy Bypass -File .\build.ps1`
- ExitCode: `0` (zero compile errors).
- Evidence: `outputs/phase9851/01_build/build_result.txt`.

## 13. EXE Sürüm ve Hash Doğrulaması (`PASS` — `LIVE VERIFIED`)
- **Backup of Previous EXE:** `outputs/phase9851/01_build/Ahenk.0.9.8.3.backup.exe`
- **Before:** `FileVersion=0.9.8.3`, `ProductVersion=0.9.8.3`, `SHA256=04644F103D565585CC916B685E66E83A4DCA7C329F15D3402805CE012CD8F554`
- **After:** `FileVersion=9.8.5.1`, `ProductVersion=9.8.5.1`, `LastWriteTime=2026-12-21T10:54:35.7100995+03:00`, `SHA256=C5F8BAA5213D0A7A4D9A5F26F7DCBBE0B9C86789D6D9EBCB4561D1F9D8FF7F0A`
- **Running Process Verification (`executable_verification.txt`):** Launched `Ahenk.exe` (`PID=30604`), `AliveAfter3s=True`, `MainWindowHandle=131604`, `MainWindowTitle=Ahenk`, `RunningFileVersion=9.8.5.1` (Source = Disk = Running Process match 100%).

## 14. Tam Regresyon Sonuçları (`PASS`)
- Command: `powershell -ExecutionPolicy Bypass -File .\test.ps1`
- Result: `PASSED=4507 FAILED=0` (`ExitCode=0`), including Phase 9.8.5.1 `[AA]` (`153/153`).
- Evidence: `outputs/phase9851/07_regression/full_test_results.txt`.

## 15. Görsel Kanıt Yolları
- `outputs/phase9851/01_build/`: `build_result.txt`, `version_before_after.txt`, `executable_verification.txt`, `Ahenk.0.9.8.3.backup.exe`
- `outputs/phase9851/02_sync/`: `word_timing_report.csv`, `timing_summary.json`, `negative_controls.txt`
- `outputs/phase9851/03_calibration/`: `source_switch_results.txt`, `manual_selection_results.txt`
- `outputs/phase9851/04_codeflow/`: `long_line_camera.gif`, `fast_rap_typing.gif`, `slow_vocal_typing.gif`, `chorus_terminal.gif`, `seek_recovery.gif`, `narrow_viewport.gif`, `pause_resume.gif` (all 30 FPS)
- `outputs/phase9851/05_interface/`: `now_playing.png`, `lyrics_studio.png`, `codeflow_preview.png`, `quick_controls.png`, `tray_flyout.png`, `overlay_self_avoidance.png`
- `outputs/phase9851/06_spotify/`: `live_test_results.md`
- `outputs/phase9851/07_regression/`: `full_test_results.txt`
- `outputs/phase9851/08_performance/`: `performance_summary.md` (`SIMULATED`: 1-Display `3.90ms`, 2-Display `7.78ms`, 3-Display `11.55ms`, Gen0/1/2 = `0/0/0`, Tier 2)

## 16. Çalıştırılamayan Testler
- 6-track live Spotify playback & vocal comparison (`NOT RUN`).
- Physical multi-monitor mixed-DPI / live GPU-DWM framerate capture (`NOT RUN` — offscreen CPU simulation reported separately as `SIMULATED`).

## 17. Kalan Riskler
- Real-world SMTC jitter and LRCLIB live provider timing variance across the 6 Spotify tracks still require a quick manual desktop smoke run on the updated `9.8.5.1` `Ahenk.exe`.
- Physical mixed-DPI multi-monitor placement should be spot-checked on actual multi-monitor hardware.

## 18. Final Release Gate & 9.9 Readiness Kararı

### P0
- [x] Kaynak sürümü güncel (`9.8.5.1`) — `PASS`
- [x] Üretim `Ahenk.exe` güncel (`9.8.5.1`) — `LIVE VERIFIED`
- [x] Çalışan EXE güncel (`RunningFileVersion=9.8.5.1`) — `LIVE VERIFIED`
- [x] Üretim build exit code 0 — `LIVE VERIFIED`
- [x] Uygulama açılışı başarılı — `LIVE VERIFIED`
- [x] Tam regresyon paketi başarılı (`4507/4507`) — `PASS`
- [x] Kaynak bazlı kalibrasyon coordinator'a bağlı — `PASS`
- [x] Manuel alternatif seçimi kalıcı — `PASS`
- [x] Eski async sonuçları manuel seçimi ezemiyor — `PASS`
- [x] Gerçek lyric revision invalidation çalışıyor (100-satır testi) — `PASS`
- [x] Kelime zaman farkları karşılaştırılıyor — `PASS`
- [x] Önceki parçanın süresi yeni parçaya taşınmıyor — `PASS`
- [x] Gerçek compiled timestamp ölçülüyor — `PASS`
- [x] Görsel görünürlük doğrulanıyor — `SIMULATED` / `PASS`
- [x] Negative controls çalışıyor (`+300ms`, `-300ms`, offscreen, occlusion) — `PASS`

### P1
- [x] Code Flow aktif imleç görünür — `PASS`
- [x] Uzun identifier sorunu azaltıldı (semantic line wrapping) — `PASS`
- [x] Aktif kelime kırpılmıyor — `SIMULATED` / `PASS`
- [x] Terminal aktif kelimeyi örtmüyor — `SIMULATED` / `PASS`
- [x] Kamera uzun-kısa satır geçişinde kararlı — `SIMULATED` / `PASS`
- [x] Sticky preview çalışıyor — `PASS`
- [x] Desktop overlay ayar arayüzünü örtmüyor — `SIMULATED` / `PASS`
- [x] Quick controls okunabilir — `PASS`
- [x] Tray DPI davranışı doğrulandı — `SIMULATED` / `PASS`
- [x] Reduced Motion tercihleri korunuyor — `PASS`

### LIVE VALIDATION
- [ ] Altı Spotify parçası test edildi — `NOT RUN`
- [ ] İleri ve geri sarma doğrulandı (canlı Spotify) — `NOT RUN`
- [ ] Pause/resume doğrulandı (canlı Spotify) — `NOT RUN`
- [ ] Şarkı değişimlerinde çökme görülmedi (canlı Spotify) — `NOT RUN`
- [ ] Code Flow gerçek etkin sahnede doğrulandı (canlı Spotify) — `NOT RUN`
- [ ] Fiziksel çoklu monitör testi yapıldı — `NOT RUN`

**SON KARAR: CONDITIONAL GO** — Tüm P0 üretim entegrasyonları, `9.8.5.1` `Ahenk.exe` build/açılış doğrulaması ve `4507/4507` tam regresyon testi geçti. Bağımsız Codex incelemesi için durduruldu (Phase 9.9 başlatılmadı).
