# AHENK — Phase 7.5.1 Işık Motoru Doğrulama Raporu

## 1. Referans Değişmezliği ve Negatif Kontrol

- **Sorunun Kök Nedeni:** Önceki aşamada `LightingEngine` bellek tasarrufu için aynı `LightState` örneğini yeniden kullandığından, ardışık referansları saklayan eski test gerçek hareket gerçekleşse bile sıfır fark ölçebiliyordu.
- **Çözüm:** Üretimdeki sıfır-tahsisat (`zero-allocation`) yeniden kullanımı korunurken test ve tanılama tarafında tüm noktaları, normalize yoğunlukları, renkleri, dairesel ağırlık merkezini ve fazı derin kopyalayan değişmez `LightingSpatialSnapshot` oluşturuldu.
- **Negatif Kontrol Doğrulaması:** `Silk Current`, `Photon`, `Aurora` ve `Twin Comets` modları `MotionIntensity=100` ile çalıştırıldığında `LightingSpatialSnapshot.HasSpatialTravel(..., 1e-4)` gerçek hareketi **%100 yakaladı** (`PASS`).

## 2. Monotonik `MotionTime` ve Parçacık Hızı Düzeltmesi

- `LightingEngine.Update` yalnızca `activeAndEnabled && mode != "Static"` iken `motionTime` entegre eder.
- `PhotonBehavior` içindeki her foton parçacığı yaratım anındaki dondurulmuş hızı yerine temel hızını (`BaseVel`) tutar ve kare hızı `liveVel = BaseVel * motion * speedScale` üzerinden hesaplanır; bu sayede `100->0` ve `150->0` çalışma zamanı geçişlerinde hareket eden parçacıklar ertesi karede donar.
- `BassPulse` hareket yoğunluğu sıfırken yeni gezinen dalga paketi üretmez; `Prism Tide`, `Breathing`, `OrbitalLightBehavior`, `Spectrum` ve tüm sinematik efektler `MotionTime` kullanır.

## 3. Tüm 19 Işık Efekti Kontrol Matrisi (`[O]`)

Test kapsamı: `MotionIntensity {0, 1, 25, 50, 100, 150}` × `ReducedMotion {false, true}` × `AnimationSpeed {25, 100, 200}` × 7 ses profili (Sessizlik, Sabit Enerji, Sabit Bas, Tekrarlayan Bas Vuruşu, Deterministik Ritim, Ani Geçiş, Değişen Spektrum) × Canlı Geçişler (`100->0`, `150->0`, `0->100`, `100->ReducedMotion`, `ReducedMotion->Normal`).

| Efekt (`LightingEngine.AllModes`) | `MI=0` Kararlı Sapma (Shift) | `MI=0` Konum/Faz Delta (7 Ses) | `MI=100` Seyahat Büyüklüğü | Canlı `100->0` Anında Donma | 7×6×2 Sınırlı Çıktı | Canlı `0->100` Devam | Sonuç |
|---|---:|---:|---:|---:|:---:|:---:|---|
| `Music Sync` | 0,00000 | 0,000000 | 0,4473 | 0,000000 | True | True | `PASS` |
| `Ambient` | 0,00000 | 0,000000 | 0,0723 | 0,000000 | True | True | `PASS` |
| `Aurora` | 0,00000 | 0,000000 | 0,5263 | 0,000000 | True | True | `PASS` |
| `Bass Pulse` | 0,00000 | 0,000000 | 0,1440 | 0,000000 | True | True | `PASS` |
| `Liquid Flow` | 0,00000 | 0,000000 | 0,8710 | 0,000000 | True | True | `PASS` |
| `Spectrum` | 0,00000 | 0,000000 | 0,9801 | 0,000000 | True | True | `PASS` |
| `Breathing` | 0,00000 | 0,000000 | 0,0600 | 0,000000 | True | True | `PASS` |
| `Cinematic` | 0,00000 | 0,000000 | 0,2448 | 0,000000 | True | True | `PASS` |
| `Twin Comets` | 0,00000 | 0,000000 | 3,1390 | 0,000000 | True | True | `PASS` |
| `Prism Tide` | 0,00000 | 0,000000 | 0,3359 | 0,000000 | True | True | `PASS` |
| `Silk Current` | 0,00000 | 0,000000 | 0,6882 | 0,000000 | True | True | `PASS` |
| `Nebula` | 0,00000 | 0,000000 | 3,0821 | 0,000000 | True | True | `PASS` |
| `Eclipse` | 0,00000 | 0,000000 | 0,7468 | 0,000000 | True | True | `PASS` |
| `Photon` | 0,00000 | 0,000000 | 0,1838 | 0,000000 | True | True | `PASS` |
| `Solar Flare` | 0,00000 | 0,000000 | 0,1793 | 0,000000 | True | True | `PASS` |
| `Velvet` | 0,00000 | 0,000000 | 0,0480 | 0,000000 | True | True | `PASS` |
| `Horizon` | 0,00000 | 0,000000 | 0,1080 | 0,000000 | True | True | `PASS` |
| `Chromatic Tide` | 0,00000 | 0,000000 | 0,2200 | 0,000000 | True | True | `PASS` |
| `Static` | 0,00000 | 0,000000 | 0,0000 | 0,000000 | True | True | `PASS` |
