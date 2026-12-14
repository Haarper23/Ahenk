# AHENK — Yapay Zekâ Destekli Gerçek Vokal Hizalama Fizibilite Raporu (Phase 7.4)

Bu doküman, AHENK içinde yalnızca satır zamanlamalı (`LineTimed`) veya zamansız sözler yerine gerçek ses sinyaline dayalı kelime/fonem hizalaması (`WordTimed`) eklenmesinin teknik fizibilitesini özetler. Mevcut sürümde `WordTimingEstimator` (`src/Services/Lyrics/WordTimingEstimator.cs`) dilsel/yapısal kestirim üretir (`TimingKind = LyricTimingKind.EstimatedWord`, `IsEstimated = true`); gerçek yapay zekâ vokal hizalaması **henüz yoktur** ve sahte doğruluk iddiası yapılmaz.

## 1. Doğrulanan Hedef Donanım (Yerel Makine)

CIM/WMI sorgusuyla doğrulanan yerel geliştirme ortamı:
- **GPU:** `AMD Radeon RX 9070 XT` (WMI 32-bit `AdapterRAM` alanı `4293918720` olarak raporlar; 16 GB VRAM sınıfı RDNA donanımı).
- **Sistem Belleği:** `33.346.150.400` bayt (~32 GB RAM).
- **Kısıt:** CUDA bulunmamaktadır (AMD GPU). Yerel çıkarım için NVIDIA CUDA yerine **DirectML** (veya CPU AVX2/ONNX) hedeflenmelidir.

## 2. Teknik Mimari Seçenekleri

1. **Çevrimdışı / Yerel Dosya Hizalaması (`LocalAudioService` / MP3-WAV-FLAC):**
   - **Adım A (Vokal Ayrıştırma, isteğe bağlı):** Kısa STFT/UNet tabanlı vokal izolasyonu veya doğrudan ham mono 16 kHz karışım üzerinde zorunlu hizalama (`Forced Alignment`).
   - **Adım B (CTC / Wav2Vec2 / Whisper-Timestamped):** Bilinen şarkı sözü metni elde olduğundan serbest transkripsiyon yerine *forced alignment* (CTC olasılık matrisi + Viterbi hizalama) çok daha düşük hata ve çok daha düşük VRAM maliyeti sunar.
   - **Çalışma Zamanı:** `Microsoft.ML.OnnxRuntime.DirectML` (NuGet üretim bağımlılığı gerektirir — şu an AHENK sıfır üretim bağımlılığı politikasıyla derlenmektedir; eklemeden önce kullanıcı onayı gerekir).
   - **Gecikme:** 3 dakikalık bir yerel parça DirectML üzerinde önden toplu işlenirse (arka planda birkaç saniye içinde), oynatma sırasında 0 ms gecikmeyle gerçek `WordTimed` önbelleğe (`LyricsCacheStore`) yazılabilir.

2. **Canlı Spotify Akışında Sınırlamalar (Kritik Mimari Kısıt):**
   - AHENK şu an `AudioSpectrumService` üzerinden WASAPI process loopback (`Spotify.exe`) yakalamaktadır.
   - Gerçek zamanlı akışta yalnızca *geçmiş* 1–3 saniyelik ses tamponu analiz edilebilir; henüz çalınmamış gelecekteki vokali görmek mümkün değildir.
   - Bu nedenle canlı Spotify çalımında gerçek zamanlı hizalama ancak:
     - (a) Görsel animasyonun 150–400 ms bilinçli gecikmeyle veya "sonradan vurgu düzeltmesi" ile çalışmasıyla, ya da
     - (b) Kullanıcının yerel dosyası/önbelleği eşleştiğinde önceden hizalanmış zaman damgalarının yüklenmesiyle mümkündür.
   - **DRM / Lisans Sınırı:** Spotify akış sesinin kalıcı olarak diske kaydedilmesi veya üçüncü taraf sunuculara yüklenmesi platform kullanım koşullarına aykırıdır; tüm analiz yalnızca RAM içi kayan pencerede (`ring buffer`) kalmalıdır.

## 3. Önerilen Yol Haritası (Sonraki Aşama İçin)

1. **Aşama A (Güvenli Başlangıç):** Yerel ses dosyaları (`LocalAudioService`) için harici opsiyonel yan süreç (`worker.exe` veya kullanıcı onaylı `OnnxRuntime.DirectML`) üzerinden *offline forced alignment* -> sonucu `LyricsCacheStore` içine kalıcı `WordTimed` olarak kaydetme.
2. **Aşama B (Spotify Canlı Destek):** Kayan RAM içi ses tamponunda *streaming VAD + vokal başlangıç tespiti (onset)* ile mevcut `WordTimingEstimator` tahminlerini kayma miktarına göre canlı kalibre etme (ağır LLM/ASR yükü olmadan < 2 ms/kare CPU bütçesi).
