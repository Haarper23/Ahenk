# AHENK — Phase 9.7.5 Doğrulama Raporu

## 1. Derleme ve Çalıştırma Doğrulaması
- **Derleme Komutu:** `.\build.ps1`
- **Sonuç:** `BUILD OK` — `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5\Ahenk.exe` (`1,338,880 bytes`, sürüm `0.9.7.5`).
- **Başlatma Kontrolü (`Ahenk.exe` 4 sn):** `SMOKE_ALIVE=True EXE_SIZE=1338880`.

## 2. Otomatik Test Paketi Sonuçları (`.\test.ps1`)
Son kod değişikliğinden sonra tüm test bölümleri (`[A]`–`[T]`) çalıştırılmıştır:
- **Toplam Sonuç:** **`PASSED=3944 FAILED=0`**
- **Kapsanan Fazlar:**
  - `[A]`–`[S]`: Lyrics, PlaybackClock, Audio FFT/BPM/Loopback, Lighting (24 mod matrisi + 3.5.6 sönümleme), CoverPalette/ColorScience, DPI/Rendering, Lifecycle (x20 Dispose), Phase 4/4.5/4.5.1/5/7/7.5/7.5.1/8/9.6/9.6.1/9.7 tamamen geçti.
  - `[T]` Phase 9.7.5 Code Flow Studio & Closure Suite:
    - Phase 9.7 kapanış testleri (`4.1` sentetik SMTC sırası & reddedilen sample koruması, `4.2` belirsiz söz koruması, `4.3` negatif önbellek, `4.4` `LastReportedPosition` vs tahminî saat ayrımı, `4.5` `FrameId` artışı ve vokal öncesi boşluk `IsInVocalGap`).
    - Compiler (EN, TR `çğıöşü`, RTL Unicode geri dönüşü, döngü, dengeli parantez, 100% kelime eşlemesi).
    - **Zorunlu Karakter Açılımı Testi:** `1280x720` gerçek `CodeFlowRenderer` çıktısında satırın %20 (`1.44s`), %50 (`2.10s`) ve %90 (`2.98s`) zaman noktalarında `HighlightProgress` değerinin kesin arttığı ve ölçülen görünür glif piksel sayısının (`CountBrightPixelsInBand`) kesin olarak büyüdüğü doğrulandı.
    - Kamera (`Zoom <= 1.25`, `ReducedMotion == 1.00`), 6 tema, Portrait/Ultrawide/Küçük viewport, Story olayları & seek yeniden kurulumu, ayarlar JSON roundtrip + eski sürüm geçişi (`migration`), çoklu ekran ortak `CodeFlowDocument` paylaşımı doğrulandı.

## 3. Canlı Spotify Doğrulaması
- **Durum:** **`NOT VERIFIED`** (Kullanıcıdan canlı Spotify oynatımı için ayrıca oturum/oynatma izni alınmadan Spotify durumuna müdahale edilmedi ve ses kaydı yapılmadı).
- **Yapılan Doğrulamalar:** Tüm offline medya saati, SMTC zaman damgası sırası (`4.1`) ve LRC/WordTimed/LineTimed simülasyonları otomatik testlerle doğrulandı.
