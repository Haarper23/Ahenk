# AHENK — Phase 7.5.1 Söz Zamanlaması ve Renderer Raporu

## 1. Merkezi Zamanlama Sözleşmesi ve Tanılama Mimarisi

- **Tek Kaynak Zamanlama Politikası (`LyricFrameContext` + `LyricTimingPolicy`):** Tüm renderer'lar aktiflik kararını yarı-açık aralık (`[At, End)`) ve `LyricTimingPolicy.IsCueSemanticallyActive` üzerinden alır; ilk cue öncesi (`BeforeFirstCue`), ara boşluk (`InterWordSilence`, `InterLineSilence`), enstrümantal (`InstrumentalBreak`) ve son cue sonrası (`Completed`) durumlarında görsel vurgu kapatılır.
- **Gerçek Çizim Kanıtı (`RenderedLyricDiagnostics`):** Tüm 12 renderer aktif kelimeyi gerçekten çizdikten sonra `DrawOperationExecuted = true` bayrağını yazar ve hem satır içi indeks (`ActiveVisualWordIndex == ActiveVisualWordInLineIndex`) hem küresel cue indeksi (`ActiveVisualGlobalCueIndex == SemanticWordIndex`) hem de çizilen kelime metnini (`ActiveVisualWordText`) raporlar.
- **Çerçeve Hızından Bağımsız Davranış (`30..240 FPS`):** Sürekli monoton oynatmada (`seekGeneration` sabit) `30, 60, 75, 90, 120, 144, 165, 180, 240 FPS` hızlarının tamamında aynı medya zamanında birebir aynı küresel cue ve vurgu seçilir.

## 2. Tüm 12 Renderer Sürekli Oynatma ve Piksel Doğrulama Matrisi (`[O]`)

Aşağıdaki değerler `tests\Phase751\Phase751Tests.cs` sürekli oynatma koşusundan (`0.40s..8.20s` @ `60 FPS`, onset `-200..+100 ms`, `30..240 FPS` karşılaştırma ve `960×540` `RenderTargetBitmap` piksel kıyaslaması) birebir alınmıştır:

| Stil (`LyricStyleId`) | Maks Sapma (ms) | Maks Erken (ms) | Maks Geç (ms) | Yanlış Vurgu Kare | Boş Aktif Kare | Seek Piksel Sapma % | FPS Fark Sayısı (30..240) | Seek Maks Bayt Farkı | Aktif Parlak Piksel (960×540) | Sonuç |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| `AhenkSignature` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 4847 | `PASS` |
| `Constellation` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 4418 | `PASS` |
| `Cinematic` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 9225 | `PASS` |
| `FloatingWords` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 5029 | `PASS` |
| `FocusLens` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 4498 | `PASS` |
| `KineticTypography` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 9225 | `PASS` |
| `LiquidLyrics` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 4854 | `PASS` |
| `Orbit` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 6586 | `PASS` |
| `Dialogue` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 36238 | `PASS` |
| `Echo` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 2493 | `PASS` |
| `AlbumCanvas` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 90245 | `PASS` |
| `Minimal` | 0,0 | 0,0 | 0,0 | 0 | 0 | 0,00 | 0 | 0 | 7272 | `PASS` |

## 3. Kapsanan 17 Fikstür, Bozulma Testleri ve Görsel Kanıt

- **17 Fikstür:** Standart kelime zamanlı, 180 BPM hızlı vokal, 3.5 sn yavaş vokal, Türkçe UTF-8 (`ş, ğ, ü, ö, ç, ı, İ, â`), uzun satır, tek kelime satır, >5 sn enstrümantal ara, kelime arası sessizlik, `+/-350 ms` LRC offset, satır zamanlı fallback, tahmini kelime (`EstimatedWord`), nakarat tekrarı, noktalama/kesme/tire, `BeforeFirstCue`, `Completed`, açık bitiş sınırı (`1.499` aktif / `1.500` pasif / `2.000` sonraki), kısmi kelime zamanlaması.
- **Bozulma Dayanıklılığı:** 5 sn duraklatma/devam, ileri/geri arama, `100/250/500/1000 ms` kare takılmaları (`hitch`), satır ortası parça değişimi, geç gelen söz yüklemesi, kelime ortasında stil değişimi ve `ReducedMotion` aç/kapa.
- **Görsel Kanıt:** `docs\visuals\phase751\lyrics_onset_boundary_strip.png` (`-40 ms` ve `-1 ms` aralıklarında `<none>`, tam `0 ms` anında `yıldızlar` vurgusu), `lyrics_all12_grid.png`, `lyrics_turkish_long_line.png`, `lyrics_estimated_vs_real.png` ve 1.0x gerçek zamanlı 3 stil GIF'i.
