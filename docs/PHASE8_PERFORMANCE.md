# AHENK — Phase 8 Performans Raporu

## 1. Ölçüm Kapsamı ve Sınırları

Tüm aşağıdaki süreler **WPF sentetik CPU/Dispatcher ve `RenderTargetBitmap` rasterleştirme** ölçümleridir (`.\test.ps1` `task-3982` ve `task-3904`). Fiziksel DWM / monitör donanım tarama hızı (144/180 Hz canlı sunum süresi) bu testlerden ölçülmez ve **`UNVERIFIED`** olarak işaretlidir.

## 2. Doğrulanmış Render ve Bellek Sonuçları (`task-3982`)

| Ölçüm / Senaryo | Ort. (ms) | P95 (ms) | P99 (ms) | GC / Bellek Notu |
|---|---|---|---|---|
| `RENDER [Constellation @1280x720]` | `3,19` | `3,86` | `4,01` | `GC=(2/1/1)` |
| `RENDER [Constellation @1920x1080]` | `6,01` | `6,67` | `7,93` | `heapDeltaKB=47,0` |
| `RENDER [Cinematic @1280x720]` | `1,99` | `2,50` | `3,09` | `GC=(0/0/0)` |
| `RENDER [FloatingWords @1280x720]` | `2,03` | `3,53` | `3,67` | `GC=(0/0/0)` |
| `RENDER [Rim Spectrum High @1280x720]` | `8,01` | `10,20` | `10,50` | `GC=(0/0/0)` |
| `BENCH [Desktop Minimal 1280x160]` | `0,61` | `0,70` | `5,43` | `GC=(1/1)` |
| `BENCH [Lyrics + Aurora 1280x720]` | `12,92` | `14,98` | `19,52` | `GC=(0/0)` |
| `BENCH [Lyrics + Spectrum 1280x720]` | `13,17` | `13,60` | `14,25` | `GC=(1/0)` |
| `BENCH [Dual Monitor Combined 2x720p]` | `25,01` | `26,13` | `26,75` | `GC=(0/0)` |
| `BENCH [Signature 4K 3840x2160]` | `20,43` | `21,64` | `22,05` | `GC=(0/0)` |
| `P451 [Golden Constellation 1080p]` | `5,81` | `6,33` | `7,43` | `p50=5,76 ms` |
| `P451 [Album Canvas 1080p]` | `12,27` | `15,58` | `17,12` | `p50=11,42 ms` |

## 3. Çoklu Monitör 3x1080p Karşılaştırması (`-BenchmarkTriple`, `task-3904`)

- **Aurora 3x1080p (60 kare):** toplam `median=91,76 ms` (`p95=96,80 ms`), `rim median=4,81 ms` (`p95=5,49 ms`).
- **Twin Comets 3x1080p:** toplam `median=92,32 ms` (`p95=115,28 ms`), `rim median=4,63 ms` (`p95=6,39 ms`).
- **Prism Tide 3x1080p:** toplam `median=93,90 ms` (`p95=114,90 ms`), `rim median=4,64 ms` (`p95=6,18 ms`).
- **Silk Current 3x1080p:** toplam `median=90,10 ms` (`p95=109,13 ms`), `rim median=4,60 ms` (`p95=6,55 ms`).

## 4. Kalite Kademeleri & Stabilite

- **`6` Kademe:** `Auto`, `Eco`, `Performance`, `Balanced`, `High`, `Ultra`.
- **`STRESS_600S` (`task-3982`):** `warmupHeapKB=90216`, `sustainedPostGcHeapKB=77780` (`deltaHeapKB=-12436`), tutamaç (`handles`) `2223 -> 2223` (post-GC `0` sızıntı).
- **Audio `StressDispose(x20)`:** `maxDisposeMs=19,5`, `threadsDelta=0`, `postGcHandlesDelta=0`.
- **WPF Render Kabiliyeti:** `RENDER_CAPABILITY_TIER=2`.
- **Canlı 5 sn Duman Testi (`Ahenk.exe`):** `aliveAfter5s=True`, `wsMB=223,5`, temiz kapanma `True`.
