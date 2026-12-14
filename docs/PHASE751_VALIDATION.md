# AHENK — Phase 7.5.1 Doğrulama Raporu

## 1. Derleme, Otomatik Testler ve Paket Doğrulaması

| Kontrol | Komut / Yöntem | Durum | Gözlenen Çıktı |
|---|---|---|---|
| Derleme | `.\build.ps1` | `PASS` | `BUILD OK`, `Ahenk.exe` (`1.011.200` bayt, `2026-12-13 00:24:22`, sıfır dış üretim bağımlılığı) |
| Tam Test Paketi | `.\test.ps1` (`[A]..[O]`) | `PASS` | **`PASSED=2252 FAILED=0`** (hiçbir test atlanmadı veya gevşetilmedi) |
| Albüm & Sahne Profili | `.\test.ps1 -ProfileAlbum` | `PASS` | `Golden Constellation (1080p)` avg `6,55 ms`, `Album Canvas (1080p)` avg `12,69 ms`, `Desktop Minimal` avg `0,57 ms` |
| Üçlü 1080p Benchmark | `.\test.ps1 -BenchmarkTriple` | `PASS` | `Aurora` `95,70 ms`, `Twin Comets` `94,97 ms`, `Prism Tide` `95,49 ms`, `Silk Current` `93,97 ms` (3×1080p yazılım `RenderTargetBitmap` medyanı) |
| Görsel Dışa Aktarım | `.\test.ps1 -ExportPhase751Visuals` | `PASS` | 28 gerçek artifact (`22` PNG + `6` 1.0x GIF); tüm GIF kare çiftleri `%100` ilerleme doğrulamalı (`47/47`, `79/79`, `69/69`) |
| Görsel İnceleme (`read_file`) | PNG piksel incelemesi | `PASS` | İlk incelemede yakalanan 3 sorun (`KaraokeRenderer` boşluk, alt expander 8px kırpılma, onset şerit örneklemesi) düzeltilip yeniden doğrulandı |
| Taşınabilir ZIP & SHA-256 | `Compress-Archive` + `Get-FileHash` | `PASS` | `Ahenk-Panorama-Phase751-win-x64.zip` (`1.319.848` bayt), `allMatch=True` (`5/5` dosya SHA-256 eşleşti) |
| 5 sn Canlı Açılış Duman Testi | `Start-Process Ahenk.exe` | `PASS` | `pid=56384`, `aliveAfter5s=True`, `responding=True`, temiz kapatma başarılı |
| Canlı Spotify Söz Oturumu | `.\test.ps1 -LiveSpotifyLyrics` | `NOT TESTED` | `NOT TESTED — LIVE AUTHORIZATION REQUIRED` (kullanıcı açık onayı olmadan çalıştırılmadı) |
| Canlı Fiziksel Çoklu Monitör | `.\test.ps1 -LiveTriple` | `NOT TESTED` | `NOT TESTED — LIVE AUTHORIZATION REQUIRED` (kullanıcı açık onayı olmadan çalıştırılmadı) |

## 2. Faz 7.5.1 Kritik Kabul Kontrolleri

- **Işık Hareketi ve Anlık Durdurma:** `MotionIntensity=100` negatif kontrolü tüm test edilen hareketli modlarda gerçek konum/faz değişimini yakaladı. `MotionIntensity=0` altında 19 efektin tamamı min/varsayılan/max hızlar ve 7 ses profili genelinde uzamsal seyahati sıfırladı (`pos/phase delta = 0.000000`, kararlı dağılım `shift = 0.00000`); canlı `100->0`, `150->0`, `0->100` ve `ReducedMotion` geçişleri sıçrama veya donuk parçacık hatası olmadan doğrulandı.
- **Söz Motoru (12 Stil × 30..240 FPS × 17 Fikstür):** Sürekli akış simülasyonunda 12 renderer'ın tamamında yanlış vurgu `0`, boş aktif kare `0`, FPS farkı `0`, arama (`seek`) piksel farkı `0` olarak ölçüldü. `EstimatedWord` ile gerçek `WordTimed` belgeleri `LyricsStatusKind.Estimated` ve Türkçe `"Tahmini kelime akışı..."` etiketiyle kesin ayrıştırıldı.
- **Durum & Bildirim Yalıtımı + Hızlı Kesintiler:** 10 yalıtım senaryosu ve `{50, 100, 250, 500, 1000} ms` aralıklı `A -> B -> C` parça atlama testleri temiz geçti; `SaveError -> Ready` geçişinde `Tekrar kaydet` düğmelerinin kaybolduğu doğrulandı.
- **Gerçek Pencere Geometrisi ve Kontrast:** 10 pencere çözünürlüğü (`820×640`..`2560×1440`) × 5 DPI ölçeği (`%100`..`%200`) üzerinde 2×6 Sağ Hızlı Kontrol paneli, dar ekran gizlenme eşiği (`<1110 px`), tam banner görünürlüğü ve WCAG AA (>= 4.5:1) kontrast değerleri doğrulandı.
- **600 Saniye Sürekli Stres Testi:** `RENDER_CAPABILITY_TIER=2`; 36.000 ses/ışık adımı + 600 render çağrısında `warmupHeapKB=78528 -> sustainedPostGcHeapKB=74233` (`deltaHeapKB=-4295`), `handles=2221->2221(postGC:2221)`.

## 3. Paket SHA-256 Kayıtları

- **ZIP (`Ahenk-Panorama-Phase751-win-x64.zip` · `1.319.848` bayt):** `E188E999E9C48699615975C79AED35A627040836E86C03FAEF9F0E586C71850C`
- `Ahenk.exe` (`1.011.200` bayt): `928E7CABDAC42D62FA19E698ECA3CCAF36F2685EAA49C94144A3C8679FB2118B` (`match=True`)
- `Demo.lrc` (`361` bayt): `9F6B47F1D712D357057F35C271473F06B5F45F1E2E93D3CF24F40995CAAB67DD` (`match=True`)
- `Demo.wav` (`1.058.444` bayt): `47DFA007B218CC1745ED8C80C0D180C49AB113180FDC9D930EF223257C7C5134` (`match=True`)
- `Hizli-Baslangic.txt` (`1.558` bayt): `67D6B5F2A5D34C9FCBB48962E73645B1874B56F8D2F91303E0D208093E6EDB09` (`match=True`)
- `Kiyida.jpg` (`44.629` bayt): `70E3C4A66C8B3A49B28F8C08894B2C46BD8D06440D23793DB9A17453362343A6` (`match=True`)
