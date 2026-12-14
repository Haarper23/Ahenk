# Doğrulama

- PASS — build.ps1 başarılı. System.Runtime sürümü için CS1701 uyarısı mevcut.
- PASS — test.ps1 1259 kontrol geçti, 0 hata. Studio ekran rolü 1+3 düzeninde sınandı.
- PASS — patch ters yönde git apply --reverse --check ile doğrulandı.
- PARTIAL — docs/visuals/phase55 altında 1280×800 üretim pencere bileşenleri örnek verilerle çizildi. Spotify durumları test verisidir. İki ve üç ekran kayıtları sanal görünüm alanları kullanıyor. Her biri 450 kare ve 15000 ms. Aurora yalnızca arka plan bileşeni, 300 kare ve 10000 ms.
- NOT TESTED — gerçek Spotify uçtan uca söz görüntüleme, fiziksel çoklu ekran, ekran tanımlama pencerelerinin gerçek DPI yerleşimi, GPU akıcılığı ve bağımsız EXE oturumu.
- Açık işler — gerçek şarkıda söz arama hatasının kök nedeni, monitör geçişlerinin koordinat ölçümü, gelişmiş ışık ve söz stüdyoları, mini oynatıcı, tepsi ve canlı pencere geçişleri.

## Panorama ve söz eşleşmesi güncellemesi

- Ekranlar sekmesinde Constellation panoraması için otomatik akış, dört yön ve odak ekranı seçimi eklendi. Kısmi ortak kenarlarda yalnızca kesişen bölüm maskeleniyor.
- Geçersiz zaman damgalarında düz sözler yedekte tutulurken zamanlı sonuç aranmaya devam ediliyor.
- 1259 kontrol geçti, 0 hata. Yön önizlemeleri simülasyondur. Canlı Spotify ve fiziksel çoklu ekran doğrulaması bekliyor.