# AHENK — Phase 7.5.1 Performans ve Donanım Raporu

## 1. Tespit Edilen Sistem Donanım Ortamı

- **İşletim Sistemi:** Microsoft Windows 11 Pro (Sürüm `10.0.26300`, Yapı `26300`)
- **GPU (WMI `Win32_VideoController`):** `AMD Radeon RX 9070 XT` (Sürücü: `32.0.32029.2010`, WMI 32-bit `AdapterRAM` rapor sınırı: `4.293.918.720` bayt — gerçek fiziksel DXGI VRAM ayrıca sorgulanmamıştır) + `Microsoft Temel Görüntü Bağdaştırıcısı` (`10.0.26100.1`)
- **CPU / Bellek:** `16` mantıksal işlemci, `33.346.150.400` bayt (~`31,06 GiB`) fiziksel RAM
- **Bağlı Ekranlar:** `DISPLAY1` `1080×1920`, `DISPLAY2` `1920×1080` (Primary), `DISPLAY3` `1097×617`
- **WPF Donanım Katmanı (`RenderCapability.Tier >> 16`):** **`Tier = 2`** (Tam donanım ivmelendirme katmanı bildirimi)

> **Önemli Ölçüm Şeffaflığı Notu:** Aşağıdaki kare süreleri test paketi içinde WPF `RenderTargetBitmap` (CPU yazılım rasterleştirici) ile ölçülmüştür. `RenderTargetBitmap` ölçümleri gerçek GPU destekli DWM pencere sunumunu yansıtmaz; gerçek fiziksel masaüstü/DWM sunum kare hızı bu aşamada **DOĞRULANMAMIŞTIR (`UNVERIFIED`)**.

## 2. Gözlenen Benchmark Sonuçları (`.\test.ps1`, `-ProfileAlbum`, `-BenchmarkTriple`)

### 2.1 Tek Sahne / Çoklu Çözünürlük Yazılım Rasterleştirme (`[F]`, `[I]`, `[J]`, `[K]`)
- `Desktop Minimal (1280×160)`: `avg = 0,60 ms`, `p95 = 0,78 ms`, `p99 = 2,83 ms` (`[K] p50 = 0,51 ms`)
- `Lyrics Studio Preview (420×196)`: `avg = 0,96 ms`, `p95 = 1,22 ms`
- `Cinematic Karaoke (1280×720)`: `avg = 1,79 ms`, `p95 = 2,11 ms`
- `Floating Words (1280×720)`: `avg = 2,65 ms`, `p95 = 3,27 ms`
- `Fullscreen Signature (1280×720)`: `avg = 2,81 ms`, `p95 = 3,24 ms`
- `Fullscreen Constellation (1920×1080)`: `[I] avg = 6,38 ms` / `[J] p50 = 5,06 ms, p95 = 6,98 ms` / `[K] p50 = 6,56 ms, p95 = 8,35 ms`
- `Album Canvas (1080p)`: `[K] avg = 13,73 ms, p95 = 19,17 ms` (`-ProfileAlbum`: `p50 = 12,40 ms, avg = 12,69 ms`)
- `Signature 1440p (2560×1440)`: `avg = 8,32 ms`, `p95 = 10,60 ms`
- `Signature 4K (3840×2160)`: `avg = 21,90 ms`, `p95 = 24,84 ms`
- `Rim Spectrum (1280×720)`: Eco `avg = 7,18 ms`, Balanced `avg = 7,40 ms`, High `avg = 7,90 ms`
- `Typography Cache`: `entries = 512/512`, `hits = 4383`, `misses = 905`, `hitRate = 82,9%`

### 2.2 Çoklu Ekran Üçlü 1080p Benchmark (`-BenchmarkTriple`, 60 kare yazılım `RenderTargetBitmap`)
- `Aurora` (3×1080p): `total median = 95,70 ms`, `p95 = 103,56 ms`, `rim median = 4,96 ms` (`p95 = 6,18 ms`)
- `Twin Comets` (3×1080p): `total median = 94,97 ms`, `p95 = 104,08 ms`, `rim median = 4,76 ms` (`p95 = 5,80 ms`)
- `Prism Tide` (3×1080p): `total median = 95,49 ms`, `p95 = 101,36 ms`, `rim median = 4,48 ms` (`p95 = 5,62 ms`)
- `Silk Current` (3×1080p): `total median = 93,97 ms`, `p95 = 97,79 ms`, `rim median = 4,75 ms` (`p95 = 5,37 ms`)

### 2.3 Ses Yaşam Döngüsü ve 600 Saniye Sürekli Stres Testi (`[G]` + `[O]`)
- **Yaşam Döngüsü (`[G]`):** `ColdStart threads=14->16`, `WarmStart threads=16->16`, `StressDispose(x20)` `maxDisposeMs=26,6 ms`, `threadsDelta=0`, `postGcHandlesDelta=0`.
- **600 Saniye Stres (`[O] STRESS_600S`):** 36.000 ışık/ses adımı + 600 render:
  - Isınma (t=30s) -> Sürdürülen (t=600s, GC sonrası) yönetilen yığın: `78.528 KB -> 74.233 KB` (`deltaHeapKB = -4.295 KB`)
  - Çalışma kümesi (`WorkingSet64`): `495.692 KB -> 473.892 KB`
  - İşletim sistemi tanıtıcıları (`HandleCount`): `2221 -> 2221 (postGC: 2221)` (sıfır sızıntı).
