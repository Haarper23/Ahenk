# AHENK 8.5 Windows önizlemesi

14 Aralık 2026 · Aşama 8 tabanı 0b5a786

## Değişiklikler

- Eski söz sorgusu, iptal geri çağrıları çalışmadan önce geçersiz hale geliyor. Kaynağı sorgunun kendisi serbest bırakıyor. Kapak yanıtı Spotify oturumu ve parça anahtarı ile kontrol ediliyor.
- Oynatma hızı değişince medya saati yeniden sabitleniyor. Yeni hız geçmiş süreye uygulanmıyor.
- LRCLIB standart aramalarından sonra süre biliniyorsa başlık araması denenebiliyor. Bu yolda normalleştirilmiş başlık ve ana sanatçı eşitliği, sürüm kontrolü, yüksek güven ve en fazla iki saniye süre farkı aranıyor.
- Otomatik ışık yönetimi kayıtlı Static modunda da ses alabiliyor. Yönetim modu değişince önceki bekleme süresi sıfırlanıyor.
- Panorama ortak saati hareket, yön ve hız ayarlarını kullanıyor. Ritim değişimli desen kilitli vuruş fazını veya ses başlangıcını izliyor.

## Doğrulama

- build.ps1 başarılı. Windows.winmd derlemesinde mevcut CS1701 uyarısı sürüyor.
- test.ps1 başlangıçta 3167 başarılı, son koşuda 2872 başarılı, 0 başarısız. Eski sıra testinde hiç kullanılmayan altı gecikme değeri aynı 64 kontrolü altı kez tekrarlıyordu. Tekrarlar kaldırıldı ve geç gelen A → B → A sağlayıcı yanıtları ayrı sınandı.
- test.ps1 -TimingOnly ile zamanlama bölümü ayrıca çalıştırılabilir. 15 stil, 9 kare hızı, 182 saniyelik sentetik zaman çizelgesi. Her adımda Sync, sınırlarda ve aralarda örnekli WPF çizimi. 1215 ilk vurgu örneği, medyan 3,92 ms, P95 4,28 ms, en yüksek 10,27 ms. Bu değerler gerçek vokal veya fiziksel sunum gecikmesi ölçmez.
- 24 efektin normalize enerji dağılımında en yüksek dairesel taşıma mesafesi 0,1302 çevre. Fiziksel üç monitör testi yapılmadı.
- İlk canlı koşu CancelPendingLyrics hatasıyla kesildi. Düzeltmeden sonra iki geçiş 116 ve 156 ms sürdü. İlk iki parçada HTTP 200 ile kullanılabilir söz bulunamadı. Üçüncüde 162 ms içinde yüksek güvenli satır zamanları geldi, kelimeler tahmin edildi. Canlı test 1/3, çıkış kodu 1. Sonradan eklenen başlık araması çevrimdışı örneklerle doğrulandı. Aynı parçalarda yeniden canlı ölçüm bekliyor.
- outputs/Ahenk-8.5-preview-win-x64.zip içindeki beş dosyanın SHA-256 değerleri yerel dosyalarla eşleşti.

## 17 Aralık 2026 · 8.5 doğrulaması ve 9.0 başlangıcı

Spotify üç parçanın tamamında satır zamanlı sözler sağladı. Kaynak ilk parçada yerel önbellek, diğer ikisinde LRCLIB idi. İlk koşudaki eski parçaların birebir tekrarlandığı bilinmiyor.

| Parça | Geçiş algılama | Hazır | Saat farkı P95 | Aktif satır | Tahmini kelime |
|---|---:|---:|---:|---:|---:|
| 1 | Başlangıç | 168 ms | 5 ms | 6 | 29 |
| 2 | 116 ms | 1085 ms | 2 ms | 0 | 0 |
| 3 | 374 ms | 1272 ms | 42 ms | 3 | 10 |

İkinci parçanın ilk satırı 66,39 saniyede başlıyor. Örnekleme 23,9 saniyede bitti. İki çevrimiçi sonuç yüksek güvenli. Önbellekte ham sözler saklandığından ilk parçanın eşleşme güveni bilinmiyor. Test çıktısındaki Rejected varsayılanı bu durum için UnknownCached olarak düzeltildi. Saat farkı Spotify zaman çizelgesine göre hesaplanır. Vokal hatasını ölçmez.

Fiziksel düzen 1920×1080 180 Hz, 1080×1920 144 Hz ve 1097×617 60 Hz. Altı saniyelik iki ayrı bölümde vektör yolu 60,00 gönderim/sn, P95 17,10 ms, 25 ms üstü 0, çizimler 360/360/360. Yazılım yolu 59,01 gönderim/sn, P95 32,08 ms, 25 ms üstü 70, çizimler 353/353/353. Saat kaynağı da değiştiği için fark tek başına GPU'ya atfedilemez. Fiziksel sunum hızı ölçülmedi.

Tek, çift ve üç ekran için 4K, dikey ve yatay 1440p, %100–150 ölçek, negatif koordinatlar ve ışık sınırları otomatik test kapsamına alındı. Gerçek 4K donanımda performans, yazılım yolundaki takılmalar ve vokal zamanlaması açık doğrulama konuları. [9.0 planı](ROADMAP.md) Messenger ile başladı.

## 16 Aralık 2026 · 0.8.5 sinematik önizleme

Ayarlar → Şarkı değişiminde albüm kapağı üzerinden geçişi seçip "Geçişi önizle" ile yerel örnek kapaklarda dene. Otomatik seçim Kadife kullanır. Yumuşak geçiş, Kadife, Işık taraması, Derinlik ve Minimal seçenekleri ana oynatıcıya, albüm sahnesine, Album Canvas ve panorama kapaklarına bağlandı. Hareketi azalt seçeneği açıldığında kapak doğrudan gösterilir.

14 Aralık canlı ölçümleri, son panorama arayüzü değişikliklerinden önce alındı.

- Spotify ve LRCLIB tekrar testinde üç parçada da yüksek güvenli satır zamanları geldi. Hazır olma süreleri 725, 1344 ve 230 ms. Sonraki parça algılama süreleri 187 ve 85 ms. Saat farkı P95 sırasıyla 1, 8 ve 1 ms. İkinci parçada 2 satır ve 16 tahmini kelime örneklendi. Diğer iki parçanın ilk sözleri ölçüm aralığından sonra başladı. Bunların önceki testte eşleşmeyen parçalar olduğu doğrulanmadı.
- Üç fiziksel monitör 1920×1080 180 Hz, 1080×1920 144 Hz ve 1097×617 60 Hz. Twin Comets ve MovingGradient ile iki ayrı 6 saniyelik ölçüm yapıldı. Vektör yolunda 60,00 gönderim/sn, P95 17,10 ms, P99 17,20 ms, en yüksek 17,44 ms, 25 ms üzerinde 0 aralık, 360/360/360 çizim. Yazılım yolunda 57,20 gönderim/sn, P95 36,80 ms, 25 ms üzerinde 85 aralık, 343/343/343 çizim. Bunlar uygulama ve çizim sayaçlarıdır. Monitörlerdeki gerçek sunum zamanı ölçülmedi.
- Son bağımsız koşuda 2921 kontrol geçti, 0 hata. Önceki koşuda ilk boş çizimden kaynaklanan kapak önbelleği sorunu düzeltildi. Görsel dışa aktarımıyla çakışan koşuda Spectrum yazılım çizimi 18,35 ms ile 16,67 ms sınırını aştı. Tek başına çalıştırıldığında geçti. Paket SHA-256 7FCEC7F82DAA428810F57810C22F7A78258A1A8C9D48CFCF54EF4134DCADC90F
