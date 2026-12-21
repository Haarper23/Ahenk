# AHENK — Phase 9.8.1 Validation Report (`0.9.8.1`)

## 1. Düzeltilen Teknik Hatalar (P0)
- **2.1 Tema geri alma & renk durumu korunması (`SceneStore.cs`):** Bağımsız `ThemeSettingsSnapshot` ile `ColorCount` (1–5), `Color1..5`, ağırlıklar, pozisyonlar, parlaklıklar, `Brightness/Thickness/Glow/Motion/Sensitivity`, arka plan ve söz stili tam geri yüklenir. `Developer (3 renk) → Pure (2 renk)` geçişinde 3. renk sızıntısı giderildi. Kullanıcı ekran seçimleri ve `GlobalLyricOffsetMs` korunur.
- **2.2 Tray ColorMode bozulması (`TrayFlyoutWindow.cs`, `StudioCoordinator.cs`):** Her kontrol yalnızca kendi alanını günceller (`MutateSettings`); parlaklık/kalınlık/glow/efekt değişimi `Hybrid`, `Adaptive`, `Monochrome`, `Custom` modlarını bozmaz. `Manual` yerine tek merkezden `Custom` kullanılır.
- **2.3 Tray monitör seçimi (`TrayFlyoutWindow.cs`):** Gerçek `Display` ve `SelectedDisplayIds` okunur; `SelectedIndex = 0` zorlaması kaldırıldı; kısmi seçim (`2 ekran seçili (/3)`) ve kopan monitörde güvenli fallback doğrulandı.
- **2.4 Code Flow cache invalidation (`CodeFlowCompiler.cs`):** Zero-allocation tam kelime ve >512 satır taramasıyla 4 kelimeli satırda yalnızca 1. indeksin zamanlama/metin değişimi ve 550. satırdaki değişim yakalanır; değişmeyen karelerde cache reuse korunur.
- **2.5 Multi-monitor doğrulama (`Phase981Tests.cs`):** Gerçek `DisplayTopology.BuildLayout` + `MultiDisplayCoordinator.AssignViewportRoles` üretim yoluyla tek 1080p, tek 4K %150 DPI, çift karma, üçlü portrait/negatif-X, primary-right senaryolarında ekran başına görünür karakter sınırı ve no-spoiler doğrulandı (simülasyon).
- **2.6 GIF zamanlama hatası (`Phase98VisualExporter.cs:245`):** `1000 / fps` yerine gerçek `fps` geçirildi; tüm exporter'lar tarandı; 30 FPS GIF süreleri dosyadan geri okunarak birebir doğrulandı (`4.00s` / `5.00s` / `10.00s`).

## 2. Build & Test Sonuçları
- **Build (`.\build.ps1`):** `BUILD OK` — `Ahenk.exe` `0.9.8.1` (`1,459,712` byte), `Ahenk.csproj` ↔ `src/*.cs`: `99/99` (0 eksik).
- **Tam Regresyon Paketi (`.\test.ps1`, `[A]..[W]`):** `PASSED=4196 FAILED=0` (Phase 9.8.1: `94/94`).

## 3. Performans (Offscreen CPU — Fiziksel GPU/DWM FPS Değildir)
- **Phase 9.8 Code Flow CPU Draw @ 1080p:** `P50 = 1.10 ms`, `P95 = 5.29 ms`, `P99 = 20.17 ms`, `Gen0 = 2`.
- **Phase 9.7.5 RTB @ 1080p (100 / 1000 / 10000 kelime):** `P95 = 10.20 ms / 9.35 ms / 14.61 ms` (< 16.67 ms).
- **Tray Lifecycle Stress (20x create/sync/expand/close):** Hatasız, `< 15 s`.

## 4. Görsel Doğrulama (`outputs/phase981/`)
- **PNG:** `01_now_playing` (1280×800, 1920×1080), `02_quick_control` (compact, expanded), `03_color_wheels`, `04_gradient_editor`, `05_light_studio`, `06_lyrics_gallery`, `07_display_studio`, `08_themes`, `09_mini_player`, `10_settings`, `13_responsive` (1024×720).
- **30 FPS GIF (dosyadan geri okunarak süre doğrulandı):**
  - `11_motion/01_navigation_transition.gif` (`120f`, target `4.00s`, actual `4.00s`)
  - `11_motion/03_quick_control_open_close.gif` (`120f`, target `4.00s`, actual `4.00s`)
  - `11_motion/04_color_wheel_drag.gif` (`120f`, target `4.00s`, actual `4.00s`)
  - `11_motion/06_light_effect_switch.gif` (`120f`, target `4.00s`, actual `4.00s`)
  - `12_codeflow_regression/11_codeflow_triple_sync.gif` (`150f`, target `5.00s`, actual `5.00s`)

## 5. Doğrulanamayanlar (`NOT VERIFIED`)
- Canlı Spotify oynatma/seek/şarkı geçiş testi (kullanıcı izni gerektirir).
- Fiziksel çoklu monitör + gerçek %125/%150/%200 karma DPI donanım testi ve DWM FPS ölçümü.
- Harici referans sitelerin (`trylumn.xyz`, `verci.xyz`) canlı tarayıcı incelemesi.
