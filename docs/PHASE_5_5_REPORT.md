# AHENK 5.5 ara sürüm

Bu kopya C sürücüsünde. D sürücüsündeki Phase 5 kaynağı değişmedi. phase55.patch 18 dosya farkını içeriyor.

- StudioCoordinator yeniden aramada çevrimiçi önbelleği atlıyor, manuel LRC önceliğini ve başarısız aramada mevcut senkronlu sözleri koruyor.
- StudioWindow.Player ana oynatıcıyı ve vektör kontrolleri içeriyor. Demo ve dosya açma alt menüde. Aurora ve Obsidian ayrıştırıldı. Sahnelerde gerçek çizicileri kullanan örnek önizlemeler var.
- Panorama açıkça boşaltılan seçimleri koruyor. Seçili ekran kalmazsa sahne kapanıyor. Ekran tanımlama sahne dışında da çağrılabiliyor. Studio modunda bağlı cihaz kimliğine göre rol seçimi eklendi. İçerik modları ve sözsüz durumda kapak desteği eklendi. Statik duraklama için sürekli çizim zorunluluğu kaldırıldı.

Sonraki çalışmalar için PHASE_5_5_VALIDATION.md dosyasına bak.

## Panorama ve söz eşleşmesi güncellemesi

- Ekranlar sekmesinde Constellation panoraması için otomatik akış, dört yön ve odak ekranı seçimi eklendi. Kısmi ortak kenarlarda yalnızca kesişen bölüm maskeleniyor.
- Geçersiz zaman damgalarında düz sözler yedekte tutulurken zamanlı sonuç aranmaya devam ediliyor.
- 1259 kontrol geçti, 0 hata. Yön önizlemeleri simülasyondur. Canlı Spotify ve fiziksel çoklu ekran doğrulaması bekliyor.