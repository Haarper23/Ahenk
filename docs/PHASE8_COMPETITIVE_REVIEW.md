# AHENK — Phase 8 Rakip İncelemesi ve Yaratıcı Yönlendirme

## 1. İnceleme Kapsamı ve Erişim Dürüstlüğü

- **Doğrudan Tarayıcı Erişimi Durumu (`BLOCKED`):** Bu oturumda Chrome uzaktan hata ayıklama portu (`DevToolsActivePort`) aktif olmadığı için `https://www.trylumn.xyz/`, `https://www.verci.xyz/` ve `https://www.instagram.com/p/DgJzUXYA5bF/` bağlantıları Chrome üzerinden canlı açılıp videoları oynatılamadı. Canlı tanıtım videoları ve Instagram gönderisi **doğrudan izlenmemiş gibi davranılmamıştır**.
- **Web Arama İndeksinden Doğrulanan Kamusal Bilgiler (`search_web`):**
  - **Lumn (`trylumn.xyz`, Microsoft Store):** macOS ve Windows için kenar ışığı ve müzik senkronu uygulaması. Kamusal sayfalarda doğrulanan özellikler: Spotify/Apple Music sistem medya entegrasyonu, albüm kapağından 2 baskın renk çıkarma, *Music Sync* / *Default* / *Idle* / *No Animation (Static)* modları, kalınlık (`thickness`) ve parıltı (`glow`) kontrolleri, renk tekerleği ile manuel geçersiz kılma, çoklu monitör seçimi, tıklama geçiren (`click-through`) arka plan katmanı, sistem tepsisi denetimi, isteğe bağlı mini oynatıcı/LRCLIB sözler, ~`\$9.99` tek seferlik lisans.
  - **Verci (`verci.xyz`, Microsoft Store):** Spotify ve Apple Music masaüstü ile çalışan kelime senkronlu şarkı sözü uygulaması. Kamusal sayfalarda doğrulanan özellikler: Sistem tepsisinden sık kullanılan stil sabitleme, Spotify/Apple bağlantısı ve şarkıya özel söz kaydırma paneli, *"Match the album cover"* renk uyumu veya özel renkler, 7 yazı tipi ve boyut kaydırıcısı, 10 animasyon stili (*Spider's Web*, *Constellation*, *Native Design*, *Ship*, *Fisheye*, *Visual*, *Fisheye Visual*, *Codestyle*, *Codestyle Visual*, *Branches*), uyanık kalma seçeneği ve yerel gizlilik odaklı lisanslama.

## 2. AHENK (Phase 7.5.1 Çizgisi) vs Lumn vs Verci Karşılaştırması

| Boyut | Lumn (Kamusal Veri) | Verci (Kamusal Veri) | AHENK 7.5.1 Mevcut | Phase 8 Fırsatları |
|---|---|---|---|---|
| **Kenar Işığı Estetiği** | 2 renkli akışkan kenar parıltısı, kalınlık & glow | Yok (söz odaklı) | 19 mod + katmanlı `Rim` | **24 mod** + cam/çekirdek/bloom optik derinliği |
| **Söz Koreografisi** | İsteğe bağlı LRCLIB | 10 özgün stil (Web, Constellation, Ship, Fisheye, Codestyle...) | 12 stil (`Constellation`, `Signature`, `Orbit` vb.) | **15 stil** (*Velvet Flow*, *Prism Focus*, *Horizon Stories*) + güçlendirilmiş *Constellation Pro* |
| **Tam Ekran Sahne** | Minimal Now Playing / ekran kilidi konsepti | Odaklı masaüstü/ekran katmanı | İki temel sahne (Albüm / Söz) | **5 kasıtlı tam ekran modu** (*Cinema*, *Lyric Dream*, *Album Gallery*, *Panorama Immersion*, *Ambient Screensaver*) |
| **Çoklu Monitör** | Seçili/tüm ekran kenar ışığı | Seçili ekran üzerinde sözler | Panorama + Mirror + Studio temel | **7 çoklu ekran düzeni** + grafiksel düzenleyici + çerçeve korumalı kelime akışı |
| **Ön Koşulsuz Otomasyon** | Müzik/albüm senkronu | Parça değişimi & offset | Windows SMTC + WASAPI + LRCLIB + `SceneStore` | Koordineli parça geçişi (`TrackTransitionController`) + akıllı uyarlanabilir ışık yönetmeni |

## 3. Phase 8 Farklılaşma Öncelikleri

1. **Tek Uygulamada Bütünlük:** Kullanıcıların Lumn + Verci'yi ayrı ayrı açarak kurduğu albüm + çevre ışığı + çoklu monitör söz sahnesi deneyimini tek yerel zaman çizelgesi ve sıfır dış bağımlılıkla birleştirmek.
2. **Sahneye Özel Kompozisyon:** Tam ekranı "büyütülmüş ayar penceresi" olmaktan çıkarıp 5 ayrı izleme amacına (*Cinema*, *Lyric Dream*, *Album Gallery*, *Panorama Immersion*, *Ambient Screensaver*) bölmek.
3. **Kendi Tasarım Kimliği:** Rakip görselleri kopyalamadan AHENK'in koyu obsidyen yüzeyi, uyarlanabilir albüm kontrast tokens'ı, plak + cam derinliği ve katmanlı optik kenar ışığı dilini oturtmak.
