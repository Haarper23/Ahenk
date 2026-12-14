# AHENK — Mevcut Durum (Phase 8 Sonrası)

- **Aktif Proje Dizini:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5`
- **Pre-Phase-8 Yedek:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5-backup-pre-phase8-20261213-174645`
- **Platform ve Teknoloji:** Windows x64, .NET Framework 4.8, C# 5 (`csc.exe` via `build.ps1`), WPF, **Sıfır Dış Üretim Bağımlılığı**.
- **Yürütülebilir Dosya:** `Ahenk.exe` (`1,071,104` bayt, derleme `2026-12-13 19:25:03`, SHA-256: `AC0BF6B1EE141A051440E6A94D760DAA4B4DE480E7DB419D829F14032787F9A1`).
- **Taşınabilir Sürüm Paketi:** `outputs\Ahenk-Panorama-Phase8-win-x64.zip` (`1,339,451` bayt, yalnızca 5 çalışma zamanı dosyası, SHA-256 `%100` doğrulandı).
- **Tamamlanan Phase 8 Kapsamı:**
  - **8.0 Teknik Kapanış:** Sürekli `DirectionalMotionTime` / `OrbitalMotionTime` faz sürekliliği (24 efekt), kaydedilmemiş manuel söz `SaveError`/`RetrySave` kilidi, `TrackTransitionController` asenkron `A->B->C` sahipliği, `15` söz stili × `9` FPS sürekli zamanlama & UI/DPI yerleşim doğrulaması.
  - **8.1–8.3 Tasarım & Tam Ekran:** `AhenkDesignSystem` + WCAG AA kontrastlı `AdaptivePaletteTokens`, kompakt 3-satırlı Şimdi Çalıyor + Hızlı Kontrol Paneli, 5 tam ekran sunum modu (`AhenkCinema`, `LyricDream`, `AlbumGallery`, `PanoramaImmersion`, `AmbientScreensaver` OLED pixel-shift ve `HH:mm` saatiyle).
  - **8.4–8.9 Motorlar & Sahneler:** `15` söz stili (`VelvetFlow`, `PrismFocus`, `HorizonStories` eklendi), `24` kenar ışığı efekti (`Polar Silk`, `Gravity Waves`, `Liquid Metal`, `Supernova`, `Velvet Night` eklendi), `AdaptiveLightingDirector` (18 sn histerezis), `7` çoklu ekran modu + `7` aydınlatma deseni + çerçeve korumalı yerleşim, `12` küratörlü Phase 8 sahnesi (kopyala/adlandır/içe-dışa aktar/geri al), `6` kalite kademesi ve Performans/Tanılama kartı.
- **Doğrulama Özeti:** `.\test.ps1` (`[A]..[P]`) -> **`PASSED=3167 FAILED=0`**.
- **Test Edilmeyen Canlı Akışlar:** `-LiveSpotifyLyrics`, `-LiveTriple` (`NOT TESTED — LIVE AUTHORIZATION REQUIRED`), fiziksel DWM gerçek yenileme hızı (`UNVERIFIED`), tarayıcı Chrome/Instagram canlı video erişimi (`BLOCKED — DevToolsActivePort`).
