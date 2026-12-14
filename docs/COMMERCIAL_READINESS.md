# AHENK — Ticari Hazırlık Değerlendirmesi (Phase 7.7)

Bu belge, AHENK'i ~100 USD kalite hedefindeki bağımsız bir Windows ticari ürününe dönüştürmeden önce kapatılması gereken teknik, hukuki/lisanslama ve dağıtım gereksinimlerini listeler. **Bu doküman ürünün satışa hazır olduğu iddiası değildir; eksik listesi ve karar rehberidir.**

## 1. Üçüncü Taraf Servis ve Lisanslama Sınırları

- **Spotify Entegrasyonu (`SpotifySessionService`):**
  - Mevcut mimari Windows **SMTC (`GlobalSystemMediaTransportControls`)** üzerinden çalışır; Spotify Web API OAuth istemcisi, geliştirici anahtarı veya özel kullanıcı kimlik bilgisi saklamaz.
  - **Risk / Sınır:** SMTC bazı Spotify sürümlerinde zaman çizgisi gecikmesi veya yüksek çözünürlüklü kapak yerine küçük kapak verebilir; ticari pazarlamada "Resmi Spotify iş ortağı" ifadesi yerine "Windows medya oturumu uyumlu" ifadesi kullanılmalıdır. Spotify marka varlıkları uygulama içine gömülmemelidir.
- **LRCLIB (`LyricsService`):**
  - `LyricsService` şu an `https://lrclib.net/api/get` ve `https://lrclib.net/api/search` uç noktalarını `User-Agent: Ahenk/0.5.0` ile kullanır.
  - **Gereksinim:** Ticari ölçekli kullanımda istek hızı sınırlaması (rate-limit), yerel önbellek (`LyricsCacheStore`) kullanımının zorunlu tutulması, kullanıcı için "Çevrimiçi söz aramayı kapat" seçeneğinin korunması (`Hizli-Baslangic.txt` içinde belirtildiği gibi) ve LRCLIB kullanım şartlarına uygun atıf/sunucu yükü politikası doğrulanmalıdır. Ücretli/lisanslı söz sağlayıcıları (ör. Musixmatch ticari anlaşması) istenirse `ILyricsProvider` arayüzü hazır durumdadır.

## 2. Windows Dağıtım, Güvenlik ve Paketleme Eksikleri

1. **Kod İmzalama (Code Signing):** Taşınabilir ZIP (`Ahenk-Panorama-Phase7-win-x64.zip`) içindeki `Ahenk.exe` şu an imzasızdır. İndirilen imzasız `.exe` dosyaları Windows SmartScreen uyarısı tetikler. EV / Trusted Signing sertifikası zorunludur.
2. **Kurulum ve Otomatik Güncelleme:** Son kullanıcı için sessiz güncelleme kanalı ve WiX/MSIX/Inno Setup kurulum paketi (`Ahenk-5.5` içinde `package.py` bulunmamaktadır; D diskindeki eski depodan bağımsız olarak güncel yapıya özel temiz paketleyici hazırlanmalıdır).
3. **Çökme Raporlama ve Gizlilik:** Yerel tanılama günlüğü (kişisel veri, ses tamponu veya dosya yolu sızdırmayan) ve kullanıcının açık onayına bağlı hata raporu dışa aktarımı gereklidir.

## 3. Fiziksel Kalite Kapısı (Canlı Doğrulama Bekleyenler)

Ticari sürüm öncesi aşağıdakiler gerçek donanımda doğrulanmalıdır (**mevcut Phase 7 oturumunda fiziksel olarak çalıştırılmamıştır**):
- Farklı DPI/ölçekleme kombinasyonlarında (ör. 100% + 150% karışık monitörler) gerçek çoklu fiziksel monitör üzerinde Panorama pencere yerleşimi ve kenar ışığı hizalaması.
- Canlı Spotify masaüstü oturumunda 1+ saatlik uzun oturumda bellek, GDI/WPF tanıtıcı (handle) ve CPU/GPU termal kararlılığı (`-LiveTriple` ve `-LiveSpotifyLyrics` akışları).
- Farklı ses çıkış aygıtlarına (Bluetooth kulaklık, HDMI ses, DAC) geçişte WASAPI yeniden bağlanma davranışı.
- İngilizce/diğer diller için tam lokalizasyon (`resx` ayrımı; şu an arayüz metinleri Türkçe sabit kodludur).
