# AHENK — Phase 9.7.5 Bilinen Kısıtlar

1. **Canlı Spotify Çalma Testi:** Bu oturumda kullanıcının canlı Spotify çalma listesiyle uçtan uca görsel gözlem testi yapılmadı (`NOT VERIFIED`).
2. **MP4 Kodlama Aracı:** Ortamda `ffmpeg` ikilisi kurulu olmadığı için `outputs/phase975/` altındaki 31 görsel çıktı yüksek çözünürlüklü PNG anahtar kareleri (`1920x1080` / `1280x720`) ve animasyonlu GIF (`preview.gif`) olarak üretildi; doğrudan H.264/MP4 kodlaması yapılmadı.
3. **Kural Tabanlı Doğal Dil Sınırları:** `RuleBasedSemanticProvider` ek harici LLM olmadan tamamen deterministik ve çevrimdışı çalışır; çok mecazlı veya devrik edebi mısralarda sözdizimi kalıbı kelime sırasını koruyan genel nesne/metot veya değişken/string yapılarına düşer.
4. **Yazılım Rasterleştirme vs Donanım Ekran Hızı:** Performans ölçümleri (`~8.66–10.51 ms` @1080p) WPF CPU `RenderTargetBitmap` üzerindendir; 144/180 Hz fiziksel donanım monitörlerinde canlı GPU DWM kare süresi donanım testiyle ölçülmelidir.
5. **Instagram Referans Videoları:** Dış ağ bağlantılı referans Instagram reels içeriklerine doğrudan tarayıcı oturumuyla erişilmemiş, kullanıcı prompt'unda verilen doğrulanmış inceleme notları esas alınmıştır.
