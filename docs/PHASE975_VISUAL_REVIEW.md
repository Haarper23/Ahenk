# AHENK — Phase 9.7.5 Görsel İnceleme ve Önce/Sonra Karşılaştırması

## 1. İncelenen Referanslar ve Sınırlar
- Prompt içerisinde verilen doğrulanmış görsel gözlemler (`REFERENCE A — Cinematic Code Typing`, `REFERENCE B — Interactive Editor Storytelling`, `REFERENCE C — Semantic Lyrics to Code`) esas alınmıştır.
- Doğrudan erişilemeyen Instagram videoları (`Dgqr_IluXtI`, `DhBU9j6h99F`, `DhBkCbXh3OZ`) tarayıcıda izlenmiş gibi raporlanmamaktadır (`NOT DIRECTLY PLAYED`).

## 2. Üretilen Çıktılarda Gözlenen Gerçek Görsel Kanıtlar (`outputs/phase975/`)
31 senaryonun tamamı gerçek üretim `LyricStageHost` + `CodeFlowRenderer` + `CodeFlowEditorRenderer` hattı üzerinden üretilmiş; anahtar PNG kareleri (`04_real_character_reveal/pct20.png`, `pct50.png`, `pct90.png`, `03_semantic_turkish/mid.png`, `09_autocomplete/mid.png`, `11_memory_search/mid.png`, `13_inline_diagnostics/mid.png`, `23_cherry_byte_theme/mid.png`, `25_portrait_layout/mid.png`, `28_triple_display/mid.png`, `30_old_vs_new_code_flow/mid.png`, `31_full_director_experience/mid.png`, `end.png`) görsel olarak incelenmiştir:
- İlk dışa aktarımda tespit edilip düzeltilen gerçek hatalar:
  1. İmlecin `activeLocalRect.Top` değerini iki kez topladığı için aktif satırın 2 satır altında çizilmesi → düzeltildi (`pct20`, `pct50`, `pct90`, `31_full_director_experience`).
  2. Türkçe OS yereli nedeniyle İngilizce `"I remember you"` ifadesinin `"ıRemember"` şeklinde noktasız `ı` üretmesi ve özne-fiil seçimi → `InvariantCulture` + SVO sırasıyla `i.remember(you);` olarak düzeltildi.
  3. Kamera yakınlaştırmasında sol satır numaralarının hafifçe kesilmesi ve `MemoryInspector` metin kesilmesi → pivot `gutterW * 0.35` olarak sabitlendi ve `MemoryInspector` satırları düzenlendi.
  4. `AlbumAdaptive` temasında satır numarası kontrastı → WCAG/OKLab kontrast düzeltmesiyle belirginleştirildi.

## 3. Phase 9.7 Code Flow vs Phase 9.7.5 Code Flow Studio Karşılaştırması
Kanıt dosyası: `outputs/phase975/30_old_vs_new_code_flow/mid.png` ve `preview.gif`.

| Ölçüt | Önceki Code Flow (0.9.7 / ClassicCodeFlow) | Yeni Code Flow Studio (0.9.7.5) | Doğrulama Durumu |
| :--- | :--- | :--- | :--- |
| Character typing | Aktif satır baştan tam metin + çizgi imleci | Token/grapheme bazlı harf harf açılma (`pct20 -> pct50 -> pct90`) | Görsel + Piksel Testi ile doğrulandı |
| Syntax accuracy | Tek renkli/vurgu metni | 20 token rolü (Keyword, Object, Method, Parameter, String, Comment, Bracket) | Görsel + Compiler Testi |
| Semantic transformation | Düz şarkı sözü satırı (`I wait for you`) | Anlamsal kod (`await i.wait(forYou);`, `kalbim.seniBekliyor();`) | Görsel + Compiler Testi |
| Cursor accuracy | Tahminî genişlik tabanlı ince dikey çizgi | `FormattedText.BuildHighlightGeometry` ile glyph-ölçülü parlak blok/çubuk/alt çizgi | Görsel + Render Testi |
| Editor realism | 3 satırlık sade katman | Sekmeler, breadcrumb, gutter, indent guides, kırılma noktası, albüm kartı | Görsel İnceleme |
| Camera movement | Statik yerleşim | Dead-zone'lu yatay/dikey takip, sınırlı zoom (`<= 1.25`), `ReducedMotion` kilidi | Kamera Testi + Görsel |
| Readability | Sabit tek ölçek | Responsive font/satır yüksekliği, WCAG kontrastı, opsiyonel orijinal söz alt bandı | DPI/Görünüm Matrisi |
| Visual storytelling | Basit statik kartlar | Otomatik `SearchPanel`, `MemoryInspector`, `InlineDiagnostic`, `Autocomplete`, `Terminal` | Hikâye Testi + Görsel |
| Animation smoothness | Satır değişiminde kaba atlama | 90 Hz / 1080p offscreen p50 `8.66–9.11 ms`, seek sonrası deterministik sıfırlama | Benchmark |
| Vocal alignment | Sadece satır başı | Vokal öncesi boşluk koruması (`IsInVocalGap`) + kelime/alt-kelime zamanlaması | Faz 8 & 9.7.5 Testleri |
| Automatic generation | Yok (düz söz) | Sıfır manuel dosya ile tam otomatik derleme + nakarat/döngü çıkarımı | Compiler Testi |
| Multi-display integration | Tekil kopya | Paylaşılan immutable `CodeFlowDocument` + Sol/Orta/Sağ eşlik rolleri | Triple Test + `28_triple_display` |
| Frame time (1080p RTB) | Hafif 3 satır | `8.80 ms` p50, `10.51 ms` p95 (10.000 kelimede dahi sanallaştırılmış) | `[T]` Benchmark |
| Memory usage | Düşük | `~496–521 MB` tam test süreci altında sınırlı; 192 yuvalı LRU metin önbelleği | `[T]` Benchmark |
