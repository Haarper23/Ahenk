# AHENK — Phase 7.5 Performans Raporu

Tüm ölçümler `StudioWindow.Player.cs` dahil son kod değişikliğinden sonra `2026-12-12` tarihinde doğrudan çalıştırılan `.\test.ps1`, `.\test.ps1 -ProfileAlbum` ve `.\test.ps1 -BenchmarkTriple` çıktılarından alınmıştır.

## 1. Test Özeti (`.\test.ps1`, `[A]..[N]`)

- **Genel Sonuç:** `PASSED=1947 FAILED=0`

## 2. Ses Analizi, Kanal Stres Testi ve Yaşam Döngüsü (`[C]`, `[G]`)

| Ölçüm | Sonuç |
|---|---|
| `FFT [1024 @ 44100 Hz]` | `res=43,07 Hz, window=23,2 ms, avgCompute=24,2 us, 60Hz-bass=0,438` |
| `FFT [2048 @ 44100 Hz]` | `res=21,53 Hz, window=46,4 ms, avgCompute=33,7 us, 60Hz-bass=0,283` |
| `FFT [4096 @ 44100 Hz]` | `res=10,77 Hz, window=92,9 ms, avgCompute=74,6 us, 60Hz-bass=0,200` |
| `FFT [1024 @ 48000 Hz]` | `res=46,88 Hz, window=21,3 ms, avgCompute=15,9 us, 60Hz-bass=0,417` |
| `FFT [2048 @ 48000 Hz]` | `res=23,44 Hz, window=42,7 ms, avgCompute=34,6 us, 60Hz-bass=0,293` |
| `FFT [4096 @ 48000 Hz]` | `res=11,72 Hz, window=85,3 ms, avgCompute=74,4 us, 60Hz-bass=0,209` |
| `CHANNEL STRESS` | `reads=414711, mixedErrors=0, seqRegressions=0, producerMs=0,9, TryRead avg=0,029 us` |
| `LIFECYCLE ColdStart` | `threads=14->16, handles=368->429, activeWorkers=0, capAlive=False, anaAlive=False, notifierReg=False` |
| `LIFECYCLE WarmStart` | `threads=16->16, handles=429->441` |
| `LIFECYCLE StressDispose(x20)` | `maxDisposeMs=16,4, threadsDelta=0, rawHandlesDelta=200, postGcHandlesDelta=0` |

## 3. Aydınlatma ve Çoklu Katman Render (`[F]`, `[H]`, `[I]`)

| Sahne / Mod | avg / p50 | p95 | p99 | GC |
|---|---|---|---|---|
| `Rim Spectrum Eco @1280x720` (`[F]`) | `avg=7,14 ms` | `9,18 ms` | `9,77 ms` | `(0/0/0)` |
| `Rim Spectrum Balanced @1280x720` (`[F]`) | `avg=7,36 ms` | `9,86 ms` | `9,96 ms` | `(0/0/0)` |
| `Rim Spectrum High @1280x720` (`[F]`) | `avg=7,85 ms` | `9,42 ms` | `10,11 ms` | `(0/0/0)` |
| `RIM_P35_ECO_720P` (`[H]`) | `avg=7,73 ms` | `9,51 ms` | - | `0/0/0` |
| `RIM_P35_BALANCED_720P` (`[H]`) | `avg=7,70 ms` | `8,34 ms` | - | `0/0/0` |
| `RIM_P35_HIGH_720P` (`[H]`) | `avg=7,75 ms` | `8,31 ms` | - | `0/0/0` |
| `Lyrics + Aurora (1280x720)` (`[I]`) | `avg=12,94 ms` | `14,08 ms` | `17,95 ms` | `(0/0)` |
| `Lyrics + Spectrum (1280x720)` (`[I]`) | `avg=15,37 ms` | `20,86 ms` | `36,66 ms` | `(1/0)` |
| `Dual Monitor Combined (2x 1280x720)` (`[I]`) | `avg=27,04 ms` | `32,54 ms` | `43,11 ms` | `(0/0)` |

## 4. Söz Motoru ve Albüm Sahnesi Profilleri (`[I]`, `[J]`, `[K]`, `-ProfileAlbum`)

| Sahne | p50 / avg | p95 | p99 | GC |
|---|---|---|---|---|
| `Desktop Minimal (1280x160)` (`[I]`) | `avg=0,53 ms` | `0,70 ms` | `0,75 ms` | `(0/0)` |
| `Desktop Minimal (1280x160)` (`-ProfileAlbum`) | `p50=0,46 ms, avg=0,48 ms` | `0,53 ms` | `1,00 ms` | `(0/0)` |
| `Fullscreen Signature (1280x720)` (`[I]`) | `avg=2,88 ms` | `3,43 ms` | `4,36 ms` | `(1/0)` |
| `Fullscreen Constellation (1920x1080)` (`[I]`) | `avg=6,14 ms` | `6,87 ms` | `7,90 ms` | `(0/0)` |
| `Cinematic Karaoke (1280x720)` (`[I]`) | `avg=1,73 ms` | `1,94 ms` | `2,12 ms` | `(0/0)` |
| `Floating Words (1280x720)` (`[I]`) | `avg=2,51 ms` | `3,14 ms` | `3,62 ms` | `(0/0)` |
| `Golden Constellation @1920x1080` (`[J]`) | `p50=5,17 ms, avg=5,32 ms` | `6,14 ms` | `7,36 ms` | `(0/0)` |
| `Golden Constellation (1080p)` (`-ProfileAlbum`) | `p50=5,99 ms, avg=6,28 ms` | `7,68 ms` | `13,30 ms` | `(0/0)` |
| `Album Canvas (1080p)` (`-ProfileAlbum`) | `p50=11,87 ms, avg=12,38 ms` | `16,09 ms` | `18,58 ms` | `(0/0)` |
| `Album Aurora` (`-ProfileAlbum`) | `p50=15,69 ms, avg=16,12 ms` | `17,15 ms` | `25,94 ms` | `(0/0)` |
| `Album placeholder` (`-ProfileAlbum`) | `p50=8,91 ms, avg=9,17 ms` | `10,41 ms` | `11,60 ms` | `(0/0)` |
| `Signature 1440p (2560x1440)` (`[I]`) | `avg=7,74 ms` | `8,39 ms` | `8,80 ms` | `(0/0)` |
| `Signature 4K (3840x2160)` (`[I]`) | `avg=21,40 ms` | `23,57 ms` | `24,57 ms` | `(0/0)` |
| `TYPO_CACHE` (`[I]`) | `entries=512/512, hits=4384, misses=904, hitRate=82,9%` | - | - | - |

## 5. Üçlü 1080p Yazılım Render Karşılaştırması (`.\test.ps1 -BenchmarkTriple`)

| Mod (3×1080p, 60 kare) | Total median | Total p95 | Rim median | Rim p95 |
|---|---|---|---|---|
| `TRIPLE Aurora` | `100,62 ms` | `118,07 ms` | `5,47 ms` | `6,57 ms` |
| `TRIPLE Twin Comets` | `101,24 ms` | `117,48 ms` | `5,18 ms` | `7,49 ms` |
| `TRIPLE Prism Tide` | `109,43 ms` | `122,03 ms` | `5,70 ms` | `6,92 ms` |
| `TRIPLE Silk Current` | `110,69 ms` | `153,58 ms` | `6,13 ms` | `7,42 ms` |

Not: `-BenchmarkTriple` yazılım `RenderTargetBitmap` (CPU rasterleştirme) üzerinden 3 adet tam 1080p yüzeyi aynı anda tarar; gerçek donanım GPU sunumunda (`DisplaysManager` / DWM) ayrı monitörler paralel kompozisyonlanır.
