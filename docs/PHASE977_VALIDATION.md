# AHENK — Phase 9.7.7 Doğrulama Raporu

## 1. Ortam ve Sürüm Doğrulaması
- **Çalışma dizini:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5`
- **Doğrulanan `Ahenk.exe`:** `0.9.7.7` (`1.418.240` bayt, `2026-12-20 01:53:05`)
- **Önceki baseline:** `0.9.7.6` (`outputs/phase977/_baseline976/` altında `240` auto + `240` cine kare ve `6` adet `1920x1080` PNG doğrulandı)
- **Eski `D:\antigravityprojects\Ahenk`:** Dokunulmadı.

## 2. Derleme ve Test Sonuçları
- **`.\build.ps1`:** `BUILD OK` (`0` hata).
- **Tam regresyon paketi `.\test.ps1` (`[A]..[U]`):** **`PASSED=4013 FAILED=0`** (1m 45s).
- **Son düzeltmeler sonrası `.\test.ps1 -Phase977Only` (karma TR/EN `"I"` regresyon testi dahil):** **`PASSED=63 FAILED=0`**.
- **Son düzeltmeler sonrası `.\test.ps1 -Phase975Only` (9.7.6 hotfixleri dahil):** **`PASSED=56 FAILED=0`** (`1080p` RTB p50 `10.57–10.95 ms`, p95 `11.51–13.88 ms`).
- **Benchmark `.\test.ps1 -Phase977Benchmark`:** `0` hata; 7 yapılandırma raporlandı (`docs/PHASE977_PERFORMANCE.md`).
- **Görsel dışa aktarım `.\test.ps1 -ExportPhase977Visuals`:** `30 / 30` sahne başarılı (`EXPORTS_ONLY = 172.26 MB`).

## 3. Doğrulama Sınıflandırması
### Simülasyon / Otomatik Test ile Doğrulananlar
- `1080p`, `1440p`, `4K`, `Portrait`, `Ultrawide` responsive tipografi ve sınır koruması.
- 6 deneyim modunun (`AutomaticDirector`, `CinematicIDE`, `StoryMode`, `ClassicIDE`, `MinimalCode`, `ClassicCodeFlow`) hem telemetri hem `RenderTargetBitmap` piksel düzeyinde ayrışımı (`> 3%` fark).
- 11 `CodeFlowCameraMode` durumu, dead-zone kararlılığı, `LineTransition` yumuşak kayması, `Zoom <= 1.70`, pause dondurma, seek/track reset, `ReducedMotion` `1.00x` kilidi.
- 6 katmanlı imleç, grapheme-güvenli takip, `110 ms` birikmesiz flash sönümlemesi.
- `CodeFlowCompiler.ValidateDocumentSyntax` (EN, TR, FastRap, SlowBallad, 62s Showcase).
- Karma TR/EN `"I"` koruması, Türkçe `ş/ğ/ı/İ/ö/ü/ç`, RTL fallback, `RepeatCount == 3` (`ActiveLoopIteration 1->2->3`), `SearchPanel` çakışmasızlık.
- `Single`, `Dual`, `Triple` (`Primary Left/Center/Right`) gerçek `DisplayTopology` + `DualPerspective` rolleri, manuel rol koruması ve paylaşılan immutable `CodeFlowDocument`.
- `CodeFlowCursorTheme` JSON round-trip ve eski ayar migrasyonu (`RosePink`).
- Tüm `9.7.6` hotfixleri (`429/503/timeout/corrupt` negative cache engeli, mid-line search kronolojisi, belirsiz aday reddi, tekrar döngüsü tek çağrı, tek monitör `CompanionDisplay`).

### Gerçek Cihazda Doğrulananlar
- Windows x64 `.NET Framework 4.8` derlemesi ve `Ahenk.exe` ikili sürüm metadatası.
- Yerel WPF offscreen `RenderTargetBitmap` rasterleştirme ve görsel PNG incelemesi.

### Doğrulanamayanlar (`NOT VERIFIED`)
- Canlı Spotify oturumu üzerinde gerçek şarkıyla vokal-harf senkronizasyonu, pause/resume, seek ve şarkı geçişi.
- Fiziksel tek / çift / üçlü monitörde DWM GPU kare süresi ve çoklu DPI karışık pencere deneyimi.
- Instagram referans videolarının doğrudan tarayıcı oynatımı (`NOT DIRECTLY PLAYED`).
