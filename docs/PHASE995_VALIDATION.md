# AHENK — PHASE 9.9.5 VALIDATION REPORT

## 1. Executive Summary
- **Active Workspace:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5`
- **Source Version:** `FileVersion=9.9.5.0`, `ProductVersion=9.9.5`, `UI Version=9.9.5` (`Phase 9.9.5`)
- **Full Regression Suite (`test.ps1`, `[A]..[AC]`):** `PASS` — `PASSED=4542 FAILED=0` (`ExitCode=0`, Phase 9.9.5 `[AC]` = `44/44`, +44 tests over 9.9's `4498`)
- **Production EXE (`build.ps1`):** `BLOCKED` (`CS0016`) — Zero compiler errors (only standard `Windows.winmd` `CS1701` binding warning); disk `Ahenk.exe` is currently locked by the user's running `9.9.0.0` session (per rule 16, user's active session was NOT force-terminated). Close `Ahenk.exe` and run `powershell -ExecutionPolicy Bypass -File .\build.ps1` to emit `9.9.5.0`.
- **Final Decision:** **CONDITIONAL GO** (after closing running `Ahenk.exe` and running `.\build.ps1` to refresh `Ahenk.exe` to `9.9.5.0`).

## 2. Düzeltilen 5 Kritik P0 Hata + Constellation GIF Kök Nedeni
1. **2.1 Dar Ekranlarda Quick Controls Kaybolması (`PASS`):**
   - `StudioWindow.Phase5Shell.cs` + `StudioWindow.cs`: `panelToggleBtn` artık tüm genişliklerde (`Wide`/`Medium`/`Narrow`/`Compact`) görünür; `< 1000 DIP` dar/kompakt ekranlarda bağımsız `narrowDrawerOpen` durumuyla Column 1 üzerinde overlay drawer açılır, `Escape` ile kapanır ve geniş ekran docked `editingSettings` tercihini bozmaz. `OnDpiChanged` eklendi.
2. **2.2 Legacy Calibration Migration (`PASS`):**
   - `LyricsCacheStore.cs`: `GetTrackOffsetMs(track, sourceFingerprint)` ilk okumada `ioLock` altında atomik tek seferlik migration (`baseKey|src:<fp>` + `baseKey|migrated = 1`) uygular + bellek içi koruma tutar. A kaydı açıldıktan sonra kaydetmeden B kaydı açıldığında B artık `+220ms` devralmaz (`0ms`); eşzamanlı iki thread okumasında yalnızca biri devralır.
3. **2.3 Tray Renk Editörü Aktif Renk İndeksi (`PASS`):**
   - `TrayFlyoutWindow.cs`: `NormalizeActiveStopIndex()` eklendi ve tüm `SyncState`, `ApplyTypedHex`, `SyncColorWheelToStop`, `colorWheel.ColorChanged`, `SelectedStopChanged`, `UpdateRatioInfo` yollarına bağlandı. `5 → 3 → 2 → 1` geçişlerinde indeks her zaman görünür aralığa kırpılır (`Color3` güncellenir, gizli `Color5` bozulmaz).
4. **2.4 Otomatik Söz Seçimine Dönüş Hata Yönetimi (`PASS`):**
   - `LyricsCacheStore.cs` (`UserSelectionClearStatus` + `ClearUserSelectedDetailed`) + `StudioCoordinator.cs`: Kilitli dosya veya erişim reddi artık sessizce yutulmuyor; `Failed` + `errorDetail` dönülüyor, bellek/disk tutarlılığı korunuyor ve kullanıcıya yeniden deneme uyarısı gösteriliyor.
5. **2.5 Per-Frame O(1) `LyricStageHost` (`PASS`):**
   - `LyricStageHost.cs`: `Line.GlobalMutationVersion` + 3-noktalı referans (`head/mid/tail`) ile kararlı oynatımda gerçek O(1) fast path (500 / 1000 / 3000 satırlık şarkılarda 300 kare `< 150ms`), mutasyon olduğunda document-scoped doğrulama ile derin satır değişiklikleri hâlâ %100 yakalanıyor.
6. **10. Constellation GIF Görüntü Birikmesi Kök Nedeni (`PASS`):**
   - Kök neden: `GifAnimationWriter.cs` GCE disposal byte'ının `0x00` (do not dispose) olması + şeffaf `RenderTargetBitmap` üzerine arka plansız render. `GifAnimationWriter.cs` disposal method `2` (`0x08` Restore to Background) olarak düzeltildi ve exporter opak `#090B10` sahne zemini üzerine render ediyor.

## 3. Değiştirilen Dosyalar
- `src/App/Version.cs` (`9.9.5.0` / `9.9.5`)
- `src/App/StudioCoordinator.cs` (`ClearUserSelectedMatchDetailed` + `ResetToAutoMatch` error UI)
- `src/Services/Lyrics/LyricsCacheStore.cs` (atomic first-read legacy migration + `ClearUserSelectedDetailed`)
- `src/UI/LyricsEngine/LyricStageHost.cs` (O(1) steady-frame fast path)
- `src/UI/Windows/StudioWindow.cs` (`OnDpiChanged` + `Escape` closes narrow drawer)
- `src/UI/Windows/StudioWindow.Phase5Shell.cs` (`narrowDrawerOpen` overlay drawer + always-visible `panelToggleBtn`)
- `src/UI/Windows/StudioWindow.Player.cs` (distinct `CleanArtwork`, `CinematicArtwork`, `ClassicVinyl` framing)
- `src/UI/Windows/TrayFlyoutWindow.cs` (`NormalizeActiveStopIndex()`)
- `tests/Visuals/GifAnimationWriter.cs` (GIF89a Disposal Method 2)
- `tests/Phase995/Phase995Tests.cs`, `tests/Visuals/Phase995VisualExporter.cs`, `tests/TestRunner.cs`, `test.ps1`, version checks in `Phase98..Phase99Tests`.

## 4. Performans Sonuçları (`SIMULATED` — Offscreen CPU, Fiziksel GPU/DWM FPS Değildir)
Kaynak: `outputs/phase995/09_performance/performance_summary.md` (`RenderTier = Tier 2`)

| Senaryo | Ekran | Mean (ms) | P50 (ms) | P95 (ms) | P99 (ms) | Gen0/1/2 |
|---|---:|---:|---:|---:|---:|---|
| Code Flow 1-Display (720p) | 1 | 5.56 | 5.52 | 5.83 | 6.76 | 1/0/0 |
| Constellation 1-Display (720p) | 1 | 2.56 | 2.42 | 3.81 | 3.91 | 0/0/0 |
| Dual Perspective 2-Display (720p) | 2 | 10.59 | 10.50 | 11.60 | 12.34 | 3/0/0 |
| Panorama 3-Display (720p) | 3 | 15.97 | 15.83 | 17.69 | 18.55 | 3/0/0 |
| Paused Idle 1-Display (720p) | 1 | 3.92 | 3.89 | 4.10 | 4.79 | 0/0/0 |

## 5. Görsel Doğrulama (Tur 1 & Tur 2 — `SIMULATED` / Offscreen WPF Render)
- Tur 1 incelemesinde `classic_vinyl.png`, `clean_artwork.png`, `cinematic_artwork.png` karelerinin 550ms cover crossfade başlangıcında karanlık yakalandığı tespit edildi → Tur 2'de anlık snap ile yeniden üretilip görsel olarak doğrulandı (3 mod artık yüksek çözünürlüklü test kapağıyla açıkça farklı).
- `narrow_overlay_drawer.png` (`820x700`), `tray_expanded_dual_wheel.png`, `main_quick_controls.png` (`lyrics_studio.png` ile tamamen farklı), `code_flow_12s_30fps.gif`, `constellation_12s_30fps.gif` (12sn, 30 FPS, Disposal Method 2, sıfır hayalet iz) üretildi.

## 6. Build & EXE Durumu
- **Yedek:** `outputs/phase995/10_technical/Ahenk.9.9.0.0.backup.exe`
- **Diskteki Mevcut EXE:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5\Ahenk.exe` (`FileVersion=9.9.0.0`, `ProductVersion=9.9.0`, `Size=1490944`, `SHA256=3F7224C965E746AA72B286C8F970BF39DEDD78672E6899A377139F64FDE36ABC`)
- **Build Sonucu:** `BLOCKED` (`CS0016` — dosya kullanıcı tarafından açık olan `Ahenk.exe` tarafından kilitli; sıfır derleme hatası).

## 7. Tamamlanma Kriterleri
- [x] Dar ekranlarda Quick Controls erişilebilir — `PASS`
- [x] Calibration migration hatası düzeltildi — `PASS`
- [x] Renk indeksi hatası düzeltildi — `PASS`
- [x] Manuel söz tercihi reset hatası düzeltildi — `PASS`
- [x] Per-frame lyrics taraması optimize edildi — `PASS`
- [x] Sabit başarı raporları kaldırıldı — `PASS`
- [x] Gerçek renderer testleri eklendi — `PASS`
- [x] Üç albüm görünümü gerçekten farklı — `PASS` (`SIMULATED`)
- [x] Tray paneli + çift renk çarkı + 5 renk editörü — `PASS` (`SIMULATED`)
- [x] Constellation görüntü birikmesi araştırıldı ve giderildi — `PASS`
- [x] Reduced Motion çalışıyor — `PASS`
- [x] Performans ölçümleri raporlandı — `PASS` (`SIMULATED`)
- [x] Regression testleri çalıştırıldı (`4542/4542`) — `PASS`
- [ ] `Ahenk.exe` `9.9.5.0` olarak güncellendi — `BLOCKED` (açık kullanıcı oturumu kilitli; kapatılıp `.\build.ps1` çalıştırılmalı)
- [ ] Fiziksel çoklu monitör & canlı 6 parça Spotify doğrulaması — `NOT VERIFIED`
