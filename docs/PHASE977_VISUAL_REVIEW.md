# AHENK — Phase 9.7.7 Görsel İnceleme ve Önce/Sonra Karşılaştırması

## 1. Referans İnceleme Sınırları
- Instagram referans videoları (`Dgqr_IluXtI`, `DhBU9j6h99F`, `DhBkCbXh3OZ`) doğrudan tarayıcıda oynatılmadı (`NOT DIRECTLY PLAYED`).
- Görev metninde paylaşılan doğrulanmış inceleme notları (`REFERENCE A`, `REFERENCE B`, `REFERENCE C`) tasarım referansı olarak kullanıldı.

## 2. Çıktı Envanteri (`outputs/phase977/`)
- Toplam **30 / 30** sahne klasörü (`01_cinematic_hero_typing` .. `30_full_cinematic_experience`) başarıyla üretildi.
- Disk kullanımı: `EXPORTS_ONLY = 172.26 MB` (`TOTAL_WITH_BASELINE = 202.46 MB`).
- Öncelikli sahneler (`01, 02, 05, 08, 17, 18, 19, 25, 28, 29`): `1920x1080` PNG (`start/mid/end`, `01/02/05/08` için `seq_00..07`) ve `1280x720 @ 30 FPS` GIF (`25_triple_display`: `3840x720` PNG + `1440x270 @ 30 FPS` GIF).
- `30_full_cinematic_experience`: `62s` kesintisiz otomatik üretim (`8` adet `1920x1080` bölüm PNG'si, `3` adet `960x540 @ 15 FPS` bölüm GIF'i, `preview.gif` `960x540 @ 10 FPS`).
- Non-dithered 15-bit LUT quantizer ile `01_cinematic_hero_typing/preview.gif` boyutu `40.8 MB` -> `6.21 MB` seviyesine düşürüldü.

## 3. Görsel Olarak İncelenen Kareler ve Tespit Edip Düzeltilen Kusurlar
`read_file` ile incelenen anahtar kareler:
- `01_cinematic_hero_typing/mid.png`
- `02_camera_closeup/mid.png`
- `08_memory_search_story/mid.png`
- `09_autocomplete/mid.png`
- `17_automatic_director/mid.png`
- `18_cinematic_ide/mid.png`
- `19_story_mode/mid.png`
- `20_classic_ide/mid.png`
- `21_minimal_code/mid.png`
- `25_triple_display/mid.png`
- `28_experience_comparison/mid.png`
- `29_real_before_after/mid.png`
- `30_full_cinematic_experience/ch04_22_30s.png`, `ch05_30_40s.png`

İncelemede yakalanıp düzeltilen **5 gerçek görsel/anlamsal kusur**:
1. **Zoom sırasında sol satır numaralarının kesilmesi (`01_cinematic_hero_typing/mid.png`):** `01..04` yerine `1..4` görünüyordu. `targetPivotX = codeViewport.Left` ve `maxPanRight = 0.0` ile tamamen giderildi.
2. **Sert cursor trail ve glow kenarlığı (`01_cinematic_hero_typing/mid.png`):** Layer 6 çerçevesi kaldırıldı (`0.18` yumuşak glow), cursor nefes boşluğu `1.5px -> 3.5px` artırıldı, Layer 1 trail daha ince ve yatay hale getirildi.
3. **Karma TR/EN şarkılarda İngilizce `"I"` -> `"ı"` dönüşümü (`ch04_22_30s.png`, `29_real_before_after/mid.png`):** Satır düzeyinde kültür algılamayla düzeltildi; `i.remember(you);`, `await i.waitFor(you);`, `const i = "remember you";` doğrulandı. Regression testi eklendi.
4. **`29_real_before_after/mid.png` yarım kırpılma:** Üst-alt tam 16:9 `Stretch.Uniform` yerleşimine geçildi; `0.9.7.6` gerçek baseline ile `0.9.7.7` Cinematic sıfır kırpmayla karşılaştırıldı.
5. **`ch05_30_40s.png` `Repeat Loop` etiketinde `"cue"` fallback'i:** `RepeatLoopBody` üzerinden gerçek döngü kelimesi (`"yine"`) çekilerek düzeltildi.

## 4. Gerçek Önce / Sonra Değerlendirmesi (`29_real_before_after/mid.png`)
| Kriter | Gerçek `0.9.7.6` Baseline | Yeni `0.9.7.7` Code Flow Cinematic |
| :--- | :--- | :--- |
| Ekran kullanımı & kompozisyon | Küçük çerçeveli pencere hissi | Çerçevesiz tam sahne müzik klibi kompozisyonu |
| Tipografi ölçeği (`1080p`) | Sabit `<= 30 DIP` sınırı | `AutomaticDirector 30–46+`, `CinematicIDE 38–60+` (hero `70`) |
| Semantic kod kalitesi | `const i = "remember you";` / `await i.wait(forYou);` | `i.remember(you);` / `await i.waitFor(you);` |
| İmleç & ışık | Standart blok | 6 katmanlı `RosePink` `#FF3B7F` imleç + karakter parıltısı |
| Widget kalitesi | Küçük `195x98` arama kutusu | Büyük `Search memories` (`SEARCHING -> FOUND`), `IntelliSense`, `Repeat Loop` |
| Deneyim modu farkı | Birbirine yakın | 6 modun tamamı hem telemetri hem piksel olarak ayrıştı (`28_experience_comparison`) |
| Boş numaralı satırlar | Alt kısımda 5–6 boş satır | Temiz, yalnızca aktif bağlam + soluk `}` |
| Ana GIF kalitesi | `640x360 @ 15 FPS` | `1280x720 @ 30 FPS` (öncelikli 10 sahne) + `1920x1080` PNG |
