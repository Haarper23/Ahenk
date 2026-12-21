# AHENK Phase 9.6 Release Notes (`0.9.6`)

## Yenilikler ve İyileştirmeler
- **Paylaşılan Hareket Yönetmeni (`LyricMotionDirector`)**: `30 Hz – 180 Hz` tüm ekran yenileme hızlarında piksel düzeyinde tutarlı medya-zamanlı yay (`Spring`), yumuşak giriş (`Whisper` / `Smooth`) ve mekanik geçiş profilleri; duraklatmada sıfır kayma ve aramada (`Seek`) anında odaklanma.
- **Akıllı Müzik Yönlendirmesi (`MusicDirectionEngine`)**: `AudioFrame` enerji, bas, vuruş gücü ve söz yoğunluğuyla `Giriş`, `Sakin`, `Kıta`, `Yükseliş`, `Yüksek Enerji`, `Nakarat`, `Enstrümantal` ve `Kapanış` bölümlerini histerezis korumasıyla yumuşak şekilde ayırt eder; devre dışı bırakıldığında tam nötr kalır.
- **Messenger 2.0**: Doğrudan alfa fırçaları (`PushOpacity` olmadan), üst cam parıltısı, `Auto / Left / Dialogue / Centered` düzenleri ve hızlı/uzun aralarda güvenli yazma göstergesi.
- **Code Flow 2.0 & Code Story (`LyricStoryEngine`)**: Satır numarası oluğu, aktif sözcük alt çizgisi, imleç ve sürüm doğrulamalı (`schemaVersion = 1`) güvenli hikaye kartları.
- **Kinetic Type 2.0 & Editorial 2.0**: Kontrollü yay tepkisi, derinlik geri çekilmesi, Türkçe karakter uyumlu sığdırma (`tr-TR` başlık biçimlendirmesiyle) ve dikey/ultra geniş duyarlı sütun yerleşimi.
- **Çoklu Ekran Koreografisi (`DualChoreographyMode`)**: `Relay`, `WordJourney`, `FocusTransfer`, `CinematicPanorama`, `CompanionDisplay` ve `AdaptiveArrangement` modları + ekran çıkarma geri dönüşü.
- **Ambient 2.0 & Işık İnceliği**: `DeepSpace`, `MidnightOcean`, `MountainDusk`, `PureBlackOled` arka planları, statik gökyüzü önbelleği (`Sky`), köşe parıltısı yumuşatma ve `ReducedMotion` parlaklık sıçrama sınırı.

## Doğrulama Özeti
- `.\build.ps1`: `BUILD OK` (`Ahenk.exe`, `0.9.6`)
- `.\test.ps1`: `PASSED=3503 FAILED=0` (`[A]..[Q]`)
- `Ahenk.exe` 5 saniyelik açılış smoke testi: Başarılı (`alive=True`).
