# AHENK — Phase 8 Doğrulama Raporu

## 1. Otomatik Test Koşusu Özeti

- **Komut:** `.\test.ps1` (`task-3982`, son kod düzenlemesinden sonra koşturuldu)
- **Sonuç:** **`PASSED=3167 FAILED=0`** (`[A]..[P]` tüm bölümler dahil, çıkış kodu `0`)
- **Phase 8 Regresyon Özeti (`[P]`):**
  - `8.0.1` Söz zamanlama: `15` stil × `9` FPS (`30..240`), `10s/60s/180s` parça zaman çizelgesi, `300` kare (5 sn @ 60 FPS) gerçek duraklatma, `100..1000 ms` kare takılmaları, `5s->180s->5s` geri/ileri sarma -> `medianErrMs=0,00`, `p95ErrMs=0,00`, `maxErrMs=0,00`, `failures=0`.
  - `8.0.2` Işık sürekliliği: `24` efekt (`MotionIntensity=0` donma + `ReducedMotion` + `FlowDirection` + `AnimationSpeed` geçişleri) -> `worstCircularDelta=0,0000`.
  - `8.0.3` Kaydedilmemiş manuel LRC kurtarma kilidi: stil, offset, arkaplan, ekran ve `ReducedMotion` değişimlerinde `SaveError` banner'ı korundu.
  - `8.0.4` Asenkron `A->B->C` sahipliği (`TrackTransitionController`): `4` sıralama × `6` gecikme × `5` kanal = `360` doğrulama kontrolü `PASS`.
  - `8.0.5` Gerçek UI yerleşim ve DPI ayrımı: `1024x700`, `1280x800`, `1440x900`, `1920x1080` × `7` sayfa, klavye odağı, kaydırma kapsayıcıları, canlı OS ekran DPI ayrımı `PASS`.
  - `8.3–8.8` 5 tam ekran modu, `AdaptivePaletteTokens` WCAG AA kontrastı (`>= 4.5:1`), `AdaptiveLightingDirector` 18 sn bekleme, `7` çoklu ekran modu + `7` desen, `12` sahne CRUD + Geri Al `PASS`.

## 2. Görsel & GIF Doğrulaması (`-ExportPhase8Visuals`)

- `docs\visuals\phase8\` altında `26` çıktı + `before_player.png` + `4` gerçek `1.0x` GIF üretildi ve ana kareler görsel olarak incelendi (`read_file`).
- GIF doğrulaması:
  - `velvet_flow_1x.gif`: `40` kare, `20,0 fps`, `changingPairs=39/39`, `startMidEndDiff=True`, `2,017,101` bayt.
  - `constellation_pro_1x.gif`: `40` kare, `20,0 fps`, `changingPairs=39/39`, `startMidEndDiff=True`, `2,052,210` bayt.
  - `polar_silk_1x.gif`: `40` kare, `20,0 fps`, `changingPairs=39/39`, `startMidEndDiff=True`, `1,786,554` bayt.
  - `supernova_1x.gif`: `40` kare, `20,0 fps`, `changingPairs=39/39`, `startMidEndDiff=True`, `1,845,406` bayt.

## 3. Paketleme ve Canlı Test Kapsamı

- `outputs\Ahenk-Panorama-Phase8-win-x64.zip` (`1,339,451` bayt, `5` çalışma dosyası): açıldı, 5 dosyanın tamamı SHA-256 ile `%100` (`ZIP_SHA256_ALL_MATCH=True`) eşleşti.
- Canlı `Ahenk.exe` 5 saniyelik duman başlatma testi geçti (`aliveAfter5s=True`, `wsMB=223,5`).
- `-LiveSpotifyLyrics` ve `-LiveTriple` kullanıcı onayı olmadan çalıştırılmadı (`NOT TESTED — LIVE AUTHORIZATION REQUIRED`).
