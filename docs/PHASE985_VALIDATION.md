# AHENK — Phase 9.8.5 Validation Report (`0.9.8.5`)

## 1. Executive Summary
Phase 9.8.5 (`0.9.8.5`), Spotify yeni parça geçişindeki `Length` sızıntısını, tam-şarkı drift-duyarlı lyrics deduplication'ı, kaynak-bazlı kalibrasyonu, gerçek ortak-timeline compiled-timestamp ölçüm altyapısını, Code Flow uzun satır kamera kırpılmasını, Sticky Lyrics Studio önizlemesini, Desktop Overlay self-avoidance'ı ve hedef monitör DPI uyumlu Tray konumlandırmasını tamamladı.
- **Tam Regresyon Paketi (`[A]..[Z]`):** `PASSED=4354 FAILED=0` (`PASS`, `SIMULATED`)
- **Build (`.\build.ps1`):** `BLOCKED` (`CS0016` — `Ahenk.exe` kullanıcı bilgisayarında açık olduğu için çıktı kilitli; kaynak derlemesinde 0 hata, `test.ps1` tüm `src/` ile 0 hata derledi).

## 2. Root Cause Analysis
1. **Spotify `Length` sızıntısı (`SpotifySessionService.cs`):** Yeni parçada WinRT `timeline == null` geldiğinde `clock.ResetForTrack` çağrılıyor ama `Length` sıfırlanmıyordu; önceki parçanın süresi (örn. 300s) taşınıp `DurationResolved` olayını engelleyebiliyordu.
2. **12-Satır Dedup Kesmesi (`LyricsMatchScorer.cs`):** `AreEquivalentSyncedLyrics` en fazla 12 satırı örneklediği için 20+ satırlık şarkıların son bölümündeki drift kaçabiliyordu.
3. **Kaynak-Bağımsız Kalibrasyon (`LyricsCacheStore.cs`):** Offset yalnızca `StableCacheKey` ile saklandığı için alternatif zamanlamalı bir söz kaynağına geçildiğinde eski offset taşınabiliyordu.
4. **In-Place Revision Körlüğü (`LyricStageHost.cs`):** Aynı `List<Line>` referansı ve aynı `Count` ile içerik değiştiğinde `lyricsRevision` artmıyordu.
5. **Lyrics Studio Kaydırma & Desktop Overlay Çakışması:** 19 stil kartı `previewBox`'ı yukarıda bırakıyordu; masaüstü söz katmanı AHENK kendi ayar penceresinin üzerine biniyordu.

## 3. Düzeltilen Hatalar
- `SpotifySessionService.cs`: Yeni parça + null timeline dallarında `Length = 0` ve `durationResolvedGeneration = -1`; aynı nesilde `DurationResolved` yalnızca 1 kez ateşlenir (`PASS`, `SIMULATED`).
- `LyricsMatchScorer.cs`: `<= 40` satırda tüm satırlar, `> 40` satırda baş+orta+son (son satır dahil) + `driftSpan <= 0.30s` kontrolü (`PASS`, `SIMULATED`).
- `LyricsCacheStore.cs`: `GetTrackOffsetMs(track, sourceFingerprint)` / `SetTrackOffsetMs(track, offsetMs, sourceFingerprint)` ile kaynak-bazlı kalibrasyon ve geriye uyumlu API (`PASS`, `SIMULATED`).
- `LyricStageHost.cs`: `ComputeO1LinesStamp` + `InvalidateLyricsRevision()` ile in-place içerik/zamanlama değişiminde O(1) revision güncellemesi (`PASS`, `SIMULATED`).
- `CodeFlowCameraDirector.cs`: Uzun satırlar için genişletilmiş kontrollü `maxPanLeft` (`-0.55..-0.65`) ve kısa satırlarda sıfır sol kırpılma (`PASS`, `SIMULATED`).
- `StudioWindow.cs`: Bağımsız kaydırılabilir `galleryScroll` (`MaxHeight=320`) ile Sticky Lyrics Studio önizlemesi (`PASS`, görsel incelendi).
- `OverlayWindow.cs`, `DisplaysManager.cs`, `StudioCoordinator.cs`: AHENK `StudioWindow` ön plandayken yalnızca aynı monitördeki masaüstü söz katmanını geçici gizler (`PASS`, `SIMULATED`).
- `TrayFlyoutWindow.cs`: `MonitorFromPoint` + `GetDpiForMonitor` (Shcore) ile hedef monitörün gerçek DPI'ı (`PASS`, `SIMULATED`).
- `SceneStore.cs`: Kullanıcının hem `ReducedMotion=true` hem `ReducedMotion=false` tercihi tema değişiminde korunur (`PASS`, `SIMULATED`).

## 4. Değiştirilen Dosyalar
- `src/Services/Media/SpotifySessionService.cs`
- `src/Services/Lyrics/LyricsMatchScorer.cs`, `src/Services/Lyrics/LyricsCacheStore.cs`
- `src/UI/LyricsEngine/LyricStageHost.cs`, `src/UI/LyricsEngine/CodeFlow/CodeFlowCameraDirector.cs`
- `src/UI/Windows/StudioWindow.cs`, `src/UI/Windows/OverlayWindow.cs`, `src/UI/Windows/DisplaysManager.cs`, `src/UI/Windows/TrayFlyoutWindow.cs`
- `src/App/StudioCoordinator.cs`, `src/Domain/SceneStore.cs`, `src/App/Version.cs` (`0.9.8.5`)
- `tests/Phase985/Phase985Tests.cs`, `tests/Visuals/Phase985VisualExporter.cs`, `tests/TestRunner.cs`, `test.ps1`

## 5. Mimari Kararlar
- Mevcut C# 5 / .NET 4.8 sıfır-üretim-bağımlılık mimarisi ve 19 söz stili korundu; hedef monitör DPI için yalnızca yerleşik Windows `user32.dll`/`shcore.dll` P/Invoke (güvenli fallback'li) kullanıldı.

## 6. Spotify Clock Sonuçları
- `300s A → null timeline B → 180s late timeline B`: `Length: 300 → 0 → 180`, `DurationResolved(180)` tam 1 kez ateşlendi (`PASS`, `SIMULATED`).
- Canlı Spotify oturum testi: `NOT RUN` (kullanıcı izni / açık `Ahenk.exe` süreci).

## 7. Lyrics Matching Sonuçları
- 20 satırlık şarkıda 14. satırdan sonraki `+1.10s` drift yakalandı ve duplicate birleştirilmedi (`PASS`, `SIMULATED`).
- Kaynak-bazlı kalibrasyon (`lrclib-rec-101` vs `lrclib-rec-202`): eski kalibrasyon farklı kaynağa taşınmadı (`PASS`, `SIMULATED`).

## 8. Word Timing İstatistikleri (`outputs/phase985/03_word_sync/phase985_word_sync.csv`)
- Gerçek `compiled_start_ms` derlenmiş dokümandan okundu; tek ortak frame timeline üzerinde hem Main (`CodeFlowTypingEngine.Evaluate`) hem Companion (`ComputeCompanionLineVisibleChars`) ölçüldü.
- `BringMeToLife_WordTimed` @ 60 FPS: 9/9 kelime, `signed_error_ms` ∈ `[0.0, 16.7] ms`, `Main == Companion`, `missing = 0`, `early = 0` (`PASS`, `SIMULATED`).
- `BringMeToLife_WordTimed` @ 120 FPS: 9/9 kelime, `signed_error_ms` ∈ `[3.3, 8.3] ms` (`PASS`, `SIMULATED`).
- `HotNCold_Estimated` & `AllEyezOnMe_Estimated` @ 60 FPS: `signed_error_ms` ∈ `[0.0, 16.7] ms` (`PASS`, `SIMULATED` — tahmini zamanlama, canlı vokal olarak raporlanmaz).
- **Negative Controls:** `+300 ms` geç kalma (`>= 285 ms`) ve `-300 ms` erken sızıntı (`<= -280 ms`) kesin yakalandı (`PASS`, `SIMULATED`).

## 9. Code Flow Görsel Değerlendirmesi
- `codeflow_long_line_30fps.gif`, `codeflow_fast_rap_30fps.gif`, `codeflow_seek_recovery_30fps.gif`: 120 benzersiz kare, `4.00s` (dosyadan süre doğrulandı, `PASS`, `SIMULATED`).

## 10. UI Önce / Sonra Karşılaştırması
- `lyrics_studio_sticky_preview.png`: Üstte canlı Code Flow önizlemesi sabit, altta bağımsız kaydırılabilir 19 stil galerisi — görsel olarak doğrulandı (`PASS`).

## 11. Çoklu Monitör Sonuçları
- 3 ekran × 20 kare üretim cache testi (`Compiles=1`, `CacheHits=59`, `FullFingerprintScans=0`), Overlay self-avoidance yalnızca `StudioWindow`'un bulunduğu monitörde çalışır (`PASS`, `SIMULATED`).
- Fiziksel çoklu monitör donanım testi: `NOT RUN`.

## 12. Performans Ölçümleri (Offscreen CPU — Fiziksel GPU/DWM FPS Değildir)
- 1080p Code Flow CPU Draw: `P50 = 1.10 ms`, `P95 = 1.68 ms`, `P99 = 5.80 ms`, `Gen0 = 1` (`PASS`, `SIMULATED`).
- 10.000 kelime O(1) cache: `0.10 µs/lookup` (`PASS`, `SIMULATED`).
- `RENDER_CAPABILITY_TIER = 2`.

## 13. Çalıştırılan Komutlar
- `powershell -ExecutionPolicy Bypass -File .\test.ps1 -Phase985Only` → `PASSED=85 FAILED=0`
- `powershell -ExecutionPolicy Bypass -File .\test.ps1 -ExportPhase985Visuals` → `exit=0`
- `powershell -ExecutionPolicy Bypass -File .\test.ps1` → `PASSED=4354 FAILED=0`
- `powershell -ExecutionPolicy Bypass -File .\build.ps1` → `BLOCKED` (`CS0016` dosya kilidi: `Ahenk.exe` çalışıyor)

## 14. Test Sayıları
- Toplam: **`PASSED=4354 FAILED=0`** (`[A]..[Z]`)
- Yeni Phase 9.8.5 (`[Z]`): **`PASSED=85 FAILED=0`**

## 15. Görsel & Veri Çıktı Yolları
- `outputs/phase985/03_word_sync/phase985_word_sync.csv`
- `outputs/phase985/04_codeflow_camera/codeflow_long_line_30fps.gif`
- `outputs/phase985/05_codeflow_typing/codeflow_fast_rap_30fps.gif`
- `outputs/phase985/05_codeflow_typing/codeflow_seek_recovery_30fps.gif`
- `outputs/phase985/08_lyrics_studio/lyrics_studio_sticky_preview.png`

## 16. Doğrulanamayan Senaryolar
- Canlı Spotify 6-şarkı testi (`NOT RUN` — kullanıcı izni / canlı oturum gerekir).
- Fiziksel 2/3 monitör ve gerçek karma-DPI DWM akıcılık testi (`NOT RUN`).
- `Ahenk.exe` üzerine yazma (`BLOCKED` — çalışan `Ahenk.exe` kapatılıp `.\build.ps1` yeniden çalıştırılmalı).

## 17. Kalan Gerçek Riskler
- Çalışan `Ahenk.exe` (0.9.8.3) kapatılmadan yeni `0.9.8.5` ikilisi diske yazılamadı.
- Canlı Spotify vokal-kelime milisaniye doğrulaması yalnızca sentetik fixture'larla ölçüldü.

## 18. Karar
**CONDITIONAL GO** — Tüm kaynak düzeltmeleri, `4354/4354` regresyon testleri, gerçek compiled-timestamp + negative-control ölçümleri ve görsel çıktılar tamamlandı. Açık `Ahenk.exe` kapatılıp `.\build.ps1` çalıştırıldıktan sonra bağımsız Codex incelemesine ve canlı Spotify smoke testine hazır.
