# AHENK — Phase 9.7.5 Performans Raporu

## 1. Test Ortamı ve Ölçüm Yöntemi
- **Komut:** `.\test.ps1` (tam `[A]..[T]` paketi içinde `[T] Phase 9.7.5 Code Flow Studio & Closure Suite`).
- **Render Yolu:** WPF yazılım rasterleştirici (`RenderTargetBitmap`, `1920x1080`, `96 DPI`, `Pbgra32`).
- **Not:** `RenderTargetBitmap` ölçümleri CPU tabanlı offscreen yazılım rasterleştirmesidir; donanım hızlandırmalı canlı DWM pencere FPS'i olarak sunulmaz.

## 2. Ölçeklenebilirlik Ölçümleri (`Phase975Tests.RunPerformanceBenchmark`)

| Kelime Sayısı | Kod Satırı (`CodeFlowDocument`) | Soğuk Derleme (`compileMs`) | Yazım + Kamera Değerlendirme (`evalPerFrameUs`) | 1080p RTB p50 (`ms`) | 1080p RTB p95 (`ms`) | 1080p RTB p99 (`ms`) | GC (`gen0/gen1`) | Çalışma Kümesi (`wsMB`) |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | :---: | ---: |
| 100 | 63 | 0.26 ms | 0.8 us | 9.11 ms | 10.50 ms | 11.08 ms | 2 / 0 | 496.4 MB |
| 500 | 296 | 0.71 ms | 0.6 us | — | — | — | — | 496.4 MB |
| 1.000 | 588 | 3.75 ms | 0.6 us | 8.66 ms | 9.43 ms | 10.08 ms | 3 / 0 | 499.3 MB |
| 3.000 | 1.754 | 8.56 ms | 0.8 us | — | — | — | — | 500.3 MB |
| 10.000 | 5.838 | 26.05 ms | 0.9 us | 8.80 ms | 10.51 ms | 12.03 ms | 10 / 4 | 521.3 MB |

## 3. Uygulanan Performans Optimizasyonları
1. **Viewport Sanallaştırması (`CodeFlowTypingEngine`):** İkili arama (`O(log N)`) sayesinde 10.000 kelimelik belgede dahi yalnızca görünür `5–22` satır değerlendirilir (`0.6–0.9 us/kare`).
2. **Sınırlı LRU Önbellekler:** `CodeFlowCompiler` (`16` belge), `CodeFlowPerformanceCache` (`192` sözdizimi renklendirmeli `FormattedText` + `256` küçük etiket), `CodeFlowThemes` (donmuş fırça/kalem önbelleği).
3. **Yazılım Rasterleştirme Overdraw Azaltması:** Tam ekran alfa harmanlamalı arka plan katmanı yerine opak yüzey dolumu (`alpha=1.0`) ve önbelleğe alınmış `RadialGradientBrush` imleç halesi kullanılarak 1080p render süresi `26.78 ms` düzeyinden **`8.80 ms p50 / 10.51 ms p95`** seviyesine düşürüldü (`60 Hz` `16.67 ms` bütçesinin altında).
