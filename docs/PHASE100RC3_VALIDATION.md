# AHENK 10.0 RC3 — Windows

Yerel sürüm 10.0.0.5, ürün sürümü 10.0.0-rc.3. Otomatik monitör seçimi önizlemesi artık sahnedeki birincil ekran ve açıkça temizlenmiş seçim ayrımını izliyor. Tepsi kartında uzun rol adları satıra sarılıyor.

## Spotify masaüstü

Her kayıt Spotify'da başlatıldıktan sonra ayrı bir `test.ps1 -LiveCurrent` oturumu çalıştırıldı. Hazır süresi test içindeki algılamadan itibaren ölçüldü. P95, oynatma saatinin Windows medya oturumu zaman çizelgesinden mutlak sapmasıdır. Her kayıtta 87 örnek alındı.

| Kayıt | Kaynak | Hazır (ms) | P95 (ms) | Aktif satır | Tahmini kelime |
|---|---|---:|---:|---:|---:|
| A$AP Rocky — F**k Sleep (feat. FKA twigs) | Önbellek | 48 | 2 | 5 | 26 |
| JAŸ-Z — Ni**as In Paris | LRCLIB arama, HTTP 200, yüksek güven | 1378 | 2 | 2 | 6 |
| 2Pac — All Eyez On Me (ft. Big Syke) | Önbellek | 61 | 1 | 3 | 10 |
| Joyner Lucas — Isis (feat. Logic) | Önbellek | 56 | 2 | 4 | 34 |
| Evanescence — Bring Me To Life | Önbellek | 58 | 1 | 3 | 9 |
| Katy Perry — Hot N Cold | Önbellek | 49 | 2 | 3 | 12 |

Altı kaynak da satır zamanlı. Önbellek kayıtlarında eşleşme güveni bilinmiyor. Ses kaydı alınmadı. Vokal başlangıcı, Code Flow'da görünen karakterlerin zamanı, uygulama açıkken parçalar arası geçiş ve önbelleksiz altı aramanın başarısı bu ölçümle doğrulanamaz.

## Fiziksel ekranlar

Constellation ve MovingGradient ile 3 saniye ısınma ve 12 saniye ölçüm. Panorama pencereleri gerçek, ses spektrumu ve sözler sentetik. Tek ekranda 1920×1080 180 Hz, çiftte ek olarak 1080×1920 144 Hz, ikisi de %100 ölçek.

| Düzen | WPF çağrı/s | P95 aralık | P99 aralık | 16,67 ms üstü | En uzun |
|---|---:|---:|---:|---:|---:|
| Yatay | 179,24 | 6,55 ms | 6,71 ms | 2/2151 | 28,24 ms |
| Yatay + dikey | 179,66 | 5,95 ms | 6,11 ms | 1/2156 | 18,01 ms |

Test doğrudan SyncAll çağırır. StudioCoordinator içindeki FPS sınırlayıcı ve PanoramaClock devreye girmez. WPF çağrı sıklığı monitör başına sunulan gerçek kare sayısını göstermez. Stable öncesi tam uygulamada uzun oturum, gerçek kare sunumu ve Code Flow vokal karşılaştırması bekliyor.

## Tekrar çalıştırma

- Otomatik regresyon için `test.ps1`. RC3 kontrol sayısı 4802, hata sayısı 0.
- Derleme için `build.ps1`. Windows Runtime sürüm eşlemesi ve test alanlarıyla ilgili uyarılar var.
- Ekran düzeni için `tests/RC3PerfPhysicalMonitor.ps1`. Tam ekran ölçümünü başlatmak için `-Run` ekle. Bu ölçümü diğer performans testleriyle eşzamanlı çalıştırma.
