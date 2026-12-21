# AHENK görsel deneyim yol haritası

## Windows 10.0 RC3 ve sonrası

RC3 önceliği Spotify'da altı parçanın zamanlaması, otomatik ekran seçimi ve tek/çift ekranda 60 FPS hedefi. Yatay ve dikey ekranı birlikte ölç. Üç ekran desteğini koru. Stable kararı için canlı sonuçları benzetimden, satır zamanlamasını gerçek kelime zamanlamasından ayır.

Stable sonrasında Windows ve macOS için önerilen sıra

- **10.1 Album Cinema** — [Albüm](https://www.instagram.com/p/DgO71FkgpsG/) kapağına tıklayınca [tam ekran geçişi](https://www.instagram.com/p/DhBI2tjITcu/), okunaklı sözler, otomatik gizlenen kontroller ve isteğe bağlı saat.
- **10.2 Book Flow ve Editorial Flow** — [Kitap](https://www.instagram.com/p/Dg_X46Mhn2i/) paragrafında fosforlu vurgu ve kıtalarda sayfa geçişi. [Kolajın ilk stiline](https://www.instagram.com/reel/DgOfs0QxWOf/) öncelik ver. Yatay ve dikey ekran için aynı kelimeleri ayrı diz. İkinci stili Kinetic Type içinde isteğe bağlı Glow Motion olarak değerlendir.
- **10.3 Orbit Flow** — [Küre](https://www.instagram.com/reel/Dgd6aBpolvK/) çevresinde perspektifli sözler, merkezde net odak, azaltılmış hareket seçeneği.
- **10.4 Live Wallpaper** — [VoxelWall](https://voxelwall.app/) referansıyla masaüstü simgelerinin arkasında beş özgün sahne prototipi. Yağmur, uzay, dalgalar, aurora ve albüm renkleri. Yerel frekans analizi, 15/30/60 FPS, pil tasarrufu ve oyun sırasında duraklatma.
- **10.5** — İsteğe bağlı otomatik sahne seçimi, ayrı monitör görevleri, iki sayfalı kitap ve ortak ışık geçişleri. Her mod tek ekranda da kullanılabilmeli.

Bu plan mevcut aşamalara isteğe bağlı görünümler ekler. Öncelik Windows sürümünü tamamlamak. [8.5 önizlemesindeki](PHASE85_PREVIEW.md) Spotify eşleşmesi, söz zamanlaması ve ışık performansı çalışmaları sürüyor. Aşağıdaki maddeler geliştirme hedefidir.

## 9.0 — Söz animasyonları

Windows 0.9.0 sürümünde bu dört stil söz galerisinden veya Söz Stili hızlı seçiminden açılır. Eski Kinetic Typography seçeneği korundu. Kinetic Type ayrı bir stildir.

- Kelime zamanlı bir parçada önce Code Flow imlecini, sonra Kinetic Type odağını aynı bölümde karşılaştır. Satır zamanlı kaynaklarda kelime tahmini kapalıyken tüm satırın vurgulanması beklenir.
- Messenger için dikey bir sahnede uzun satırları, Editorial için geniş bir sahnede önceki ve sonraki satırları kontrol et. Hareketi azalt seçeneği açıkken giriş hareketleri durur, okunan söz değişmeye devam eder.
- Görsel karşılaştırmayı yeniden üretmek için `powershell.exe -NoProfile -File .\test.ps1 -ExportPhase9Visuals` çalıştır. `outputs/phase9` altında 4,06, 4,89 ve 5,58 saniyedeki kareler iki ekran oranında kaydedilir. Her karede sol üstte Messenger, sağ üstte Code Flow, sol altta Kinetic Type, sağ altta Editorial yer alır. Arka plan ve kapak test verisidir.

### Tasarım referansları

- **Code Flow** — Editör görünümü, hareketli imleç, sözcük renklendirme ve albüm kartı. [Arama](https://www.instagram.com/p/DhBU9j6h99F/), [yazım](https://www.instagram.com/p/DhBkCbXh3OZ/) ve [tekrarlar](https://www.instagram.com/p/DhA6WXMNMSc/) örneklerinden yararlan. Şarkıya özel esprileri ayrı tasarla. Otomatik görünümde sözleri değiştirme.
- **Messenger** — Aktif satırı mesaj balonunda göster. Önceki balonları yukarı kaydırıp soluklaştır. Uzun Türkçe satırlarda taşmayı denetle.
- **Kinetic Type** — Aktif kelimeyi büyüt ve çevresindeki sözcükleri okunabilir tut.
- **Editorial** — Dergi sayfası düzeninde yakın satırları göster ve okunan bölümü vurgula.

Tüm stiller ortak medya saatini izlesin. Kelime zamanları yoksa satır vurgusu kullan. İsteğe bağlı tahmini akışı açıkça belirt. Duraklatma, ileri sarma, parça geçişi ve hareket azaltma seçeneklerini her stilde doğrula.

## 9.1 — Ambient

Windows 0.9.1 sürümünde Tam Ekran Deneyimi altında **Ambient · Ekran Koruyucu** seçeneğini aç. Ekran seçimi yoksa tek sahne hedefi kullanılır. Bir ekran seçildiğinde o monitör, iki veya üç seçildiğinde her monitör kendi boyutuna göre aynı saati ve Messenger sözlerini gösterir. F5 mevcut tek sahneyi Ambient görünümüne geçirir. Fareyle oynatma araçları açılır, Esc sahneyi kapatır.

**Ambient ayarları** ile Aurora, albüm, gece yarısı veya yerel JPG/PNG arka planı seçilebilir. Sabit sürücüdeki görseller 64 MiB ve 80 megapikselle sınırlıdır. Özel görsel okunamazsa çizilen manzara kullanılır. Saat ve OLED kaydırma ayrı ayarlanır. Otomatik açılış başlangıçta kapalıdır. Müzik sürerken 1, 5, 10 veya 15 dakikalık hareketsizlikten sonra açılan sahne kullanıcı geri geldiğinde kapanır. Windows kilit ayarları değişmez.

17 Aralık 2026 ölçümünde `test.ps1 -LiveAmbient` yerel demo ile 1920×1080, 1080×1920 ve 1097×617 monitörlerde çalıştı. Altı saniyelik vektör bölümünde 60,00 gönderim/sn, P95 17,09 ms ve 360/360/360 çizim görüldü. Yazılım bölümünde 59,17 gönderim/sn, P95 32,19 ms ve 25 ms üstü 66 aralık görüldü. Bunlar uygulama sayaçlarıdır. Tek ve çift ekran yerleşimleri otomatik kontrollerle sınandı. Otomatik açılış ve fiziksel tek/çift monitör oturumları ayrıca denenmeli.

### Referanslar ve hedefler

Öncelikli [mesaj balonları ve kenar ışığı](https://www.instagram.com/p/DgO71FkgpsG/) ile [sinematik arka plan](https://www.instagram.com/p/DhBI2tjITcu/) örneklerini aynı seçilebilir tam ekran görünümünde birleştir.

- Saat, tarih, kullanıcının seçtiği duvar kâğıdı, albüm renkleriyle uyumlu kenar ışığı ve yarı saydam söz kartları sun.
- Fare hareketiyle kontroller görünsün. Kullanıcının belirlediği boşta kalma süresinden sonra isteğe bağlı otomatik açılışı ve Esc ile dönüşü dene.
- İşletim sistemi kilit ekranı desteğini ayrıca araştır. Sistem kilidini ve güvenlik ayarlarını koru.

## 9.2 — Dual Perspective

Windows 0.9.2 için Ekranlar → Çoklu Ekran Modu → Dual Perspective seç. Ekranları işaretle ve her monitörün görevini belirle. Panorama Başlat ile aç, Esc ile çık. İpek akışı seçeneği Panorama • Işık akışı altında. Studio ve Dual Perspective görevleri ekran profillerinde ayrı saklanır.

Otomatik düzen tek ekranda Kinetic Type, iki ekranda Kinetic Type ve Editorial, üç ekranda Album Canvas, Kinetic Type ve Messenger kullanır. Saat ve mesajlar, yalnızca ışık, aktif stili izleme veya 19 stilden biri seçilebilir. İki ya da daha çok ekrana Satır devri verildiğinde konuşulmayan boş işaretler atlanır. Yeni söz zamanında başlar, önceki ekran en fazla 180 ms içinde söner. Hareket azaltıldığında geçiş anlıktır.

Yerel demo için `test.ps1 -LiveDual` üç fiziksel ekranı yaklaşık 15 saniye kaplar. 17 Aralık 2026 ölçümünde vektör çiziminde 60,00 gönderim/sn ve P95 17,14 ms, yazılım çiziminde 59,22 gönderim/sn ve P95 32,14 ms görüldü. 25 ms üstündeki aralık sayıları sırasıyla 0 ve 67. Bunlar fiziksel sunum FPS ölçümü değildir. `-ExportPhase9Visuals` örnekleri outputs/phase9 altında Dual0, Dual1, Dual2 olarak üretir.

[Birbirini tamamlayan ekranlar](https://www.instagram.com/p/Dg_X46Mhn2i/) için mevcut panorama seçeneğini koru. İki ekranda Kinetic Type ve Editorial, üç ekranda albüm kapağı, aktif kelime ve Messenger düzenleri sun. Ekran rolleri değiştirilebilsin. Ortak medya saati ve ışık geçişlerini farklı DPI, yön ve yenileme hızlarında, monitör çıkarılırken ve tekrar bağlanırken doğrula. Gerçek sunum hızını uygulamanın çizim sayacından ayrı ölç.

## 9.5 — Arayüz, hareket ve ışık geçişleri

Windows 0.9.5 sürümünde Ambient önizlemesi sol menüden tam ekran açılır. Işık Stüdyosu efekt sayısını güncel listeden okur. Işık kartlarında efekt açıklamaları iki satıra yayılır. Menü ve stil galerisinde seçili öğeler aynı vurgu rengini kullanır.

Messenger ve Editorial hızlı satırlarda giriş süresini kısaltır. Kinetic Type kısa kelimelerde hareketi azaltır. Code Flow gelecek sözcükleri soluk gösterir. Zamanlama kaynağı önceki sürümlerle aynıdır. Bir şarkıda yalnızca satır zamanı varsa kelime hareketleri tahmini kalabilir.

Efekt değiştiğinde son görünen ışık deseni saklanır. Renk, enerji, kalınlık ve ışıma yeni desene birlikte geçer. Arada tekrar efekt değiştirmek son görünen kareyi başlangıç olarak kullanır. Hareket azaltma, geçişteyken de devreye girebilir.

### Instagram referansları

- 9.0 ilk üç editör videosunun genel yazım dilini Code Flow ile karşılıyor. 9.5 imleç ve okunabilirliği geliştiriyor. Şarkıya özel arama, çağrı günlüğü ve hikâye sahneleri hazır değil. Bunlara ayrı bir sürüm tarihi atanmadı.
- 9.1 saat, albüm kartı, kişisel arka plan ve baloncukları birleştiriyor. 9.5 katmanlı manzaraları ve kartı yeniliyor. Bu, uygulama içi ekran koruyucudur.
- 9.2 ortak müzik saatiyle farklı monitörlerde farklı söz rolleri sunuyor. 9.5 aynı rollerin kullandığı çizicileri ve ışık motorunu güncelliyor.
- 11.0 macOS hedefi Windows sürümünden sonra planlanıyor.

Görsel örnekleri üretmek için `test.ps1 -ExportPlayer -Phase5VisualOutDir outputs/after95`, `test.ps1 -ExportPhase8Visuals -Phase8VisualOutDir outputs/after95` ve `test.ps1 -ExportPhase9Visuals` kullanılabilir. GIF dosyaları 20 kare/sn hızında önizlemelerdir.

## 11.0 — macOS

Windows tamamlandıktan sonra Ambient, söz stilleri ve ekran rollerini macOS'a taşı. İki platformda aynı örnek parça ve zaman damgalarıyla balon yerleşimini, kelime vurgusunu, renk geçişlerini ve hareket azaltmayı karşılaştır. Sistem kilidi ve boşta kalma davranışlarını platform bazında doğrula.

## Phase 9.6 (`0.9.6`) — Completed
- **Cinematic Lyrics & Shared Motion**: Added `LyricMotionDirector` (deterministic media-time motion engine across 30–180 Hz) and `LyricStoryEngine` (strict schema-validated JSON + zero-I/O IDE widgets); upgraded `Messenger 2.0`, `Code Flow 2.0`, `Kinetic Type 2.0`, and `Editorial 2.0`.
- **Intelligent Music Direction**: Added `MusicDirectionEngine` (`Intro`, `Calm`, `Verse`, `BuildUp`, `HighEnergy`, `ChorusCandidate`, `Instrumental`, `Outro`) with hysteresis/cooldown and neutral bypass.
- **Cross-Display Choreography & Ambient 2.0**: Added 6 `DualChoreographyMode` presets (`Relay`, `WordJourney`, `FocusTransfer`, `CinematicPanorama`, `CompanionDisplay`, `AdaptiveArrangement`), `DeepSpace`/`MidnightOcean`/`MountainDusk`/`PureBlackOled` backdrops with cached static sky, corner glow softening, and `ReducedMotion` luminance ramp clamping (`PASSED=3503 FAILED=0`, `[A]..[Q]`).
