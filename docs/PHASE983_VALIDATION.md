# AHENK — Phase 9.8.3 Validation Report (`0.9.8.3`)

## 1. Gerçek Spotify Crash Kök Nedeni ve Çözümü (P0)
- **Event Log Hatası:** `Ahenk.exe 0.9.8.2` — `System.NullReferenceException` (`SpotifySessionService.ReadClock` ← `SpotifySessionService.ScheduleClock`).
- **Kök Neden:** Spotify duraklatılmışken başka parçaya geçildiğinde WinRT `GetTimelineProperties()`, `GetPlaybackInfo()` veya `info.Controls` geçici olarak `null` dönebiliyor; `ReadClock` null kontrolü yapmadan dereference edip WPF UI dispatcher thread'ini düşürüyordu.
- **Çözüm (`SpotifySessionService.cs`):** `PlaybackClockSample` + `CaptureSampleSafe(tl, info)` + `ApplyClockSample(...)` katmanı eklendi. Null timeline, null playback, null `info.Controls`, geçersiz `PlaybackRate` (`<= 0`, `NaN`, `Infinity`, `> 4`), negatif `Position`/`EndTime`, stale `sessionGeneration`, `COMException`/`ObjectDisposedException`/`InvalidOperationException` ve `Dispose` sonrası callback'ler güvenli işlenir; eski parçanın zamanı yeni parçaya sızmaz.

## 2. Düzeltilen Dosyalar
- `src/Services/Media/SpotifySessionService.cs`
- `src/Services/Lyrics/LyricsService.cs` (Ambiguous durumda #1 önerilen aday `Alternatives[0]` olarak korunur; `AddUniqueCandidate` farklı içerikleri metadata çakışmasıyla elemez)
- `src/Services/Lyrics/LyricsMatchScorer.cs` (`AreEquivalentSyncedLyrics`: `<= 0.25s` avg / `<= 0.45s` max; 500–1250 ms sistematik offsetler ayrı kayıt olarak korunur)
- `src/UI/LyricsEngine/CodeFlow/CodeFlowSemanticMapper.cs` (fallback kelime dağılımı gerçek satır sınırını aşmaz)
- `src/UI/LyricsEngine/LyricFrameContext.cs`, `LyricStageHost.cs`, `CodeFlow/CodeFlowEditorRenderer.cs`, `CodeFlow/CodeFlowCompiler.cs` (gerçek production O(1) `LyricsRevision` hattı + istatistik sayaçları)
- `src/UI/LyricsEngine/CodeFlow/CodeFlowCameraDirector.cs` (kısa satır ve kompakt önizlemede sol kırpılma koruması)
- `src/UI/Windows/TrayFlyoutWindow.cs` (ikinci renk çarkı HEX bugfix + hedef monitör work-area `MaxHeight`)
- `src/Domain/SceneStore.cs` (`DuplicateScene` deep-copy tüm renk ağırlık/parlaklık/pozisyon alanları)
- `src/App/Version.cs` (`0.9.8.3`)

## 3. Source-Word Timing Sonuçları (`outputs/phase983/03_source_word_timing/source_word_timing.csv`)
- Beklenen zaman doğrudan `Line.Words[w].At * 1000.0` (ASLA `tok.RevealStartTime` değil).
- `BringMeToLife_Synthetic` (WordTimed @ 60 FPS): 4/4 kelime görünür, `signed_error_ms` = `0.0–16.7 ms` (1 frame içi, 0 erken sızıntı, 0 eksik).
- `HotNCold_Estimated_Synthetic` (EstimatedWord @ 60 FPS): 5/5 kelime görünür, `signed_error_ms` = `16.7 ms`.
- **Negatif Kontrol (+300 ms kasıtlı gecikme):** Test `>= 285 ms` regresyonu kesin yakaladı.

## 4. Production Cache Benchmark (Gerçek `CodeFlowEditorRenderer` + `LyricFrameContext.LyricsRevision`)
- 3 ekran × 20 kare (200 satır): **`Compiles = 1`, `CacheHits = 59`, `FullFingerprintScans = 0`**.
- 10.000 kelime O(1) lookup: `500 lookup = 0.07 ms` (`0.14 µs/lookup`).
- 1080p Code Flow CPU Draw: `P50 = 1.07 ms`, `P95 = 1.55 ms`, `P99 = 3.07 ms`.

## 5. Altı Şarkılık Regresyon Tablosu (Sentetik — Canlı Spotify `NOT VERIFIED`)

| # | Şarkı | Sanatçı | Spotify ID (Ref) | Sentetik Durum (9.8.3) | Canlı Spotify |
|---|---|---|---|---|---|
| 1 | Ni**as In Paris | JAY-Z, Kanye West | `1auxYwYrFRqZP7t3s7w4um` | High · Dedup (Not Ambiguous) + Crash Fixed | NOT VERIFIED |
| 2 | Fukk Sleep | A$AP Rocky, FKA twigs | `1AqemxWsT0iGg5Lvkm16Bt` | High · Dedup (Not Ambiguous) | NOT VERIFIED |
| 3 | Bring Me To Life | Evanescence | `0COqiPhxzoWICwFCS4eZcp` | WordTimed `0.0–16.7 ms` @ 60fps + Sol kırpılma koruması | NOT VERIFIED |
| 4 | Hot N Cold | Katy Perry | `0iGckQFyv6svOfAbAY9aWJ` | EstimatedWord `≤ 2.85s` pencere, 5/5 görünür | NOT VERIFIED |
| 5 | All Eyez On Me | 2Pac, Big Syke | `4VQNCzfZ3MdHEwwErNXpBo` | Baseline korundu (30/60/120/144 FPS deterministik) | NOT VERIFIED |
| 6 | Isis | Joyner Lucas, Logic | `4h7qcXBtaOJnmrapxoWxGf` | Baseline korundu (fast rap + 0 lag) | NOT VERIFIED |

## 6. Build & Test Sonuçları
- **Build (`.\build.ps1`):** `BUILD OK` — `Ahenk.exe` `0.9.8.3` (`1,470,464` byte).
- **Tam Regresyon (`.\test.ps1`, `[A]..[Y]`):** `PASSED=4269 FAILED=0` (Phase 9.8.3: `40/40`).

## 7. Doğrulanamayanlar (`NOT VERIFIED`)
- Canlı Spotify oturumunda duraklatılmış geçiş, canlı vokal senkronizasyonu ve fiziksel çoklu monitör + karma DPI donanım testi (kullanıcı izni / canlı ortam gerektirir).
