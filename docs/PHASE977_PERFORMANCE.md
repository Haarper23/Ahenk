# AHENK — Phase 9.7.7 Performans Raporu

> **Önemli Ölçüm Notu:** Aşağıdaki süreler **WPF `RenderTargetBitmap` CPU tabanlı offscreen yazılım rasterleştirmesidir**. Fiziksel GPU / DWM kompozit pencere FPS değeri olarak sunulmamaktadır.

## 1. CodeFlow İzole `1080p` Ölçeklenebilirlik (`.\test.ps1 -Phase975Only`, `StageAtmosphere = false`)
| Kelime Sayısı | Kod Satırı | Derleme (`ms`) | Yazım + Kamera (`us/kare`) | p50 (`ms`) | p95 (`ms`) | p99 (`ms`) | GC (`gen0/gen1`) | Çalışma Kümesi (`MB`) |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | :---: | ---: |
| 100 | 62 | 2.83 | 1.4 | 10.81 | 11.98 | 12.42 | 1 / 0 | 90.7 |
| 500 | 292 | 1.09 | 1.0 | — | — | — | — | 90.7 |
| 1.000 | 579 | 4.46 | 0.8 | 10.57 | 11.51 | 13.32 | 2 / 0 | 95.6 |
| 3.000 | 1.729 | 8.70 | 1.8 | — | — | — | — | 98.1 |
| 10.000 | 5.754 | 36.67 | 1.2 | 10.95 | 13.88 | 14.64 | 9 / 4 | 131.0 |

*(Tam `[A]..[U]` test paketi içi `4000+` test sonrası sıcak heap altında: `100` kelime p50 `10.45 ms` / p95 `12.22 ms`, `1.000` kelime p50 `10.45 ms` / p95 `14.08 ms`, `10.000` kelime p50 `10.83 ms` / p95 `13.25 ms` — tamamı `< 16.67 ms` 60 Hz bütçesinde.)*

## 2. Çoklu Çözünürlük / Çoklu Ekran Matrisi (`.\test.ps1 -Phase977Benchmark`, `StageAtmosphere = true`, `Aurora` aktif, `24` örnek kare)
| Yapılandırma | Çözünürlük | Derleme (`ms`) | Yazım (`us`) | Kamera (`us`) | RTB p50 (`ms`) | RTB p95 (`ms`) | RTB p99 (`ms`) | Cum. Alloc (`KB`) | Net Heap Delta (`KB`) | GC (`0/1/2`) | WS (`MB`) | CPU (`ms`) |
| :--- | :--- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | :---: | ---: | ---: |
| `1080p` | `1920x1080` | 49.12 | 134.2 | 74.4 | 26.40 | 28.58 | 30.68 | 5117.4 | +5117.4 | 0/0/0 | 68.3 | 671.9 |
| `1440p` | `2560x1440` | 1.97 | 0.8 | 0.2 | 44.06 | 51.02 | 53.03 | 5032.5 | -896.6 | 1/1/1 | 84.9 | 1109.4 |
| `4K` | `3840x2160` | 0.27 | 0.8 | 0.2 | 99.13 | 102.36 | 103.32 | 5040.8 | -571.1 | 1/0/0 | 118.0 | 2312.5 |
| `Ultrawide` | `2560x1080` | 0.20 | 0.7 | 0.2 | 32.18 | 33.21 | 34.85 | 5032.5 | -583.6 | 1/0/0 | 130.4 | 796.9 |
| `Portrait` | `1080x1920` | 0.21 | 0.8 | 0.1 | 25.02 | 26.82 | 31.97 | 5064.5 | +5064.5 | 0/0/0 | 140.6 | 609.4 |
| `Dual` | `2560x720` | 0.22 | 0.8 | 0.2 | 25.54 | 26.69 | 28.16 | 6728.7 | +1066.7 | 1/0/0 | 150.0 | 656.3 |
| `Triple` | `3840x720` | 0.20 | 0.6 | 0.2 | 38.78 | 45.54 | 48.69 | 9151.5 | -2117.6 | 2/0/0 | 163.5 | 1015.6 |

*(Not: `Cum. Alloc (KB)`, `.NET Framework 4.8` `AppDomain.MonitoringTotalAllocatedMemorySize` ile 24 örnek kare boyunca ölçülen toplam kümülatif bellek tahsisidir. `Net Heap Delta (KB)` ise `GC.GetTotalMemory(false)` farkıdır; GC çalışması sırasında negatif değerler sıfırlanmadan işaretli olarak raporlanır. Önceki tablodaki `0.0 KB` değerleri `Math.Max(0, ...)` kaynaklı yanıltıcı sıfırlamaydı ve düzeltildi.)*

## 3. Uygulanan Performans Teknikleri ve Bulgular
- **Sıcak Kare Maliyeti:** `CodeFlowTypingEngine` (`0.6–1.1 us`) ve `CodeFlowCameraDirector` (`0.2–0.3 us`) toplamı `< 1.5 us/kare`.
- **İzole `1080p` vs `Aurora` Farkı:** İlk `CinematicIDE` paralel aura elipsi tam ekran alfa harmanlama nedeniyle yazılım rasterleştirmesinde `19.66 ms` p95 üretiyordu; kompakt odak halesine (`<= 300x165`) çekilip opak yüzey dolumu (`alpha=1.0`) korunduğunda `10.94–13.88 ms` p95 seviyesine indi. `Aurora` (`StageAtmosphere = true`) iki büyük tam ekran radial gradient eklediğinden CPU RTB süresini `~29 ms` seviyesine taşır; canlı donanım DWM GPU hızlandırmasında bu gradyanlar GPU shader ile işlenir.
- **Sıfır `BlurEffect` & Sınırlı Önbellekler:** `256` yuvalı `FormattedText` LRU önbelleği, `384` küçük etiket yuvası, `16` belge LRU önbelleği, donmuş fırça/kalem/radial gradient havuzu.
- **GPU Kullanımı:** Offscreen CPU test ortamında doğrudan ölçülemedi (`NOT MEASURED`).
