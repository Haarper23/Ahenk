# AHENK — Phase 9.7.5 Typing Engine & Cursor Alignment

## 1. Deterministik Yazım Modeli (`CodeFlowTypingEngine`)
- Bağımsız timer zincirleri yerine kare başına `Evaluate(doc, mediaTime, ...)` hesaplaması kullanılır.
- Aktif kod satırı `doc.Lines` üzerinde ikili arama (`O(log N)`) ile bulunur.
- Her satır içinde gerçek karakter sayısı (`VisibleCharCount`) token zamanlarına (`[RevealStartTime, RevealEndTime]`) ve alt kelime aralıklarına (`WordSubSpans`) göre hesaplanır.

## 2. Grapheme ve Vokal Zamanı Koruması
- `StringInfo.ParseCombiningCharacters` ile Unicode grapheme kümeleri bölünmez (`"I\u0307stanbul"` veya Türkçe birleşik karakterler kesilmez).
- İlk vokal başlamadan (`IsInVocalGap` veya `mediaTime < firstVocalTime - 0.14`) şarkı sözü satırları yazılmaz.
- Gelecek satırlar önceden açığa çıkarılmaz; yalnızca aktif token'ın sonundaki kısa soluk `GhostSuffix` (`<= 6` karakter) ve açık parantez için `AutoCloseSuffix` (`)` / `);`) isteğe bağlı gösterilir.

## 3. Yazım Modları ve İmleç Işığı
- **CharacterByCharacter:** Kelime penceresinin %90'ı boyunca pürüzsüz harf harf akış.
- **WordBurst:** Hızlı kelime patlamaları.
- **Adaptive:** Yavaş baladlarda gereksiz beklemeyi önler (en fazla `0.72s`), hızlı rap bölümlerinde ritme yetişir.
- **Glyph-Ölçülü İmleç (`CodeFlowPerformanceCache.MeasureCursorPosition`):** İmleç konumu `FormattedText.BuildHighlightGeometry` ile doğrudan son görünür karakterin glyph sınırından ölçülür; Block / Bar / Underline stilleri desteklenir. Kısa `85ms` karakter parıltısı (`HasNewCharacterFlash`) `DisableFlashing` / `ReducedMotion` modlarında kapatılır.
- **Seek / Pause / Resume:** Geri veya ileri atlamalarda hem `TypingEngine` hem `CameraDirector` momentum ve parıltı durumunu anında sıfırlar; aynı `t` konumunda bit-birebir deterministik görüntü üretilir.
