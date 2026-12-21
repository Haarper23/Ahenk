# AHENK — Phase 9.7.7 Değişiklik Günlüğü (0.9.7.7)

- **Önceki sürüm:** `0.9.7.6` (`Ahenk.exe` ve `src/App/Version.cs` ile doğrulandı)
- **Hedef sürüm:** `0.9.7.7` (`Phase 9.7.7`)
- **Platform:** Windows x64, C# 5.0, WPF, .NET Framework 4.8 (`build.ps1` / `csc.exe`)
- **Harici bağımlılık:** Eklenmedi (0 yeni üretim paketi, 0 ücretli API, 0 dış LLM çağrısı)

## 1. Öne Çıkan Geliştirmeler
- **Responsive Büyük Tipografi (P0):** `CodeFlowEditorRenderer.cs` içindeki sabit `30.0 DIP` üst sınırı kaldırıldı; ekran boyutu, en-boy oranı, dikey mod, kullanıcı `BaseFontSize` ölçeği, aktif satır uzunluğu ve kamera zoom seviyesine göre dinamik hesaplama getirildi:
  - `ClassicIDE`: `22–32 DIP` (nominal `26`, 1080p)
  - `AutomaticDirector`: `30–46 DIP` (nominal `38`, kısa nakaratta `54 DIP`'e kadar)
  - `CinematicIDE`: `38–60 DIP` (nominal `48`, kısa hero satırda `70 DIP`'e kadar)
  - `StoryMode`: `28–42 DIP` (nominal `34`)
  - `MinimalCode`: `34–48 DIP` (nominal `40`)
- **Sinematik Kamera Yönetmeni 2.0 (P0):** `CodeFlowCameraDirector.cs` içine 11 durumlu kamera makinesi eklendi (`Wide`, `Establishing`, `TypingFollow`, `WordFocus`, `LineTransition`, `PhraseFocus`, `ChorusImpact`, `WidgetFocus`, `InstrumentalDrift`, `StoryReveal`, `TrackExit`).
  - Zoom sınırı `1.70x` (sahte sinüs nefes döngüsü yok).
  - Sol satır numaralarının kesilmemesi için pivot `codeViewport.Left` üzerinde sabitlendi ve `maxPanRight = 0.0` uygulandı.
  - Dead-zone (`±11%`) yatay takip, `LineTransition` yumuşak kayması, `WidgetFocus` yukarı Y-eğilimi, `ReducedMotion` `1.00x` kilidi, pause dondurma ve seek/parça değişimi sıfırlaması.
- **Doğal Yazım Motoru 2.0 & 6 Katmanlı İmleç (P0):**
  - `CodeFlowTypingEngine.cs`: Deterministik grapheme hız eğrisi, hızlı rap patlama modu, yavaş ballad yumuşak sönümlemesi, akıllı noktalama, `RecentCharFlashAlpha` (`0..1` / `110 ms`, birikmesiz), `LastRevealedCharStart/Length` ve canlı `ActiveLoopIteration` / `ActiveLoopTotal`.
  - `CodeFlowEditorRenderer.cs`: 6 katmanlı imleç (kısa yatay hareket izi, dış radial hale, iç bloom, renkli blok/çubuk/alt çizgi, beyaz çekirdek şerit, son yazılan karakter parıltısı).
  - Yeni geriye uyumlu ayar: `LightSettings.CodeFlowCursorTheme` (`RosePink` `#FF3B7F` varsayılan, `AlbumAdaptive`, `Cyan`, `White`, `Amber`, `Custom`) ve `StudioWindow.cs` arayüz seçicisi.
- **Semantic Code Generation 2.0:**
  - `CodeFlowSemanticMapper.cs`: 12+ geçerli yapı (`PossessiveMethod`, `PrepositionalCall`, `FluentChain`, `NestedCall`, `Conditional`, `EventHandler`, `AwaitCall`, `NegationCall`, `ReturnStatement`, `Declaration`, `TypedDeclaration`, `RepeatLoop`, `AdverbialRepeat`), reserved keyword koruması, `anti-monotony` şablon çeşitliliği.
  - Düzeltilen sözdizimi/yerel hataları:
    1. `if (you.stay());` hatalı noktalı virgülü geçerli blok/guard yapısıyla düzeltildi.
    2. `EmitChainedMultiLine` başındaki fazlalık `" ."` boşluğu temizlendi.
    3. Karma TR/EN şarkılarda İngilizce `"I"` zamirinin `tr-TR` kültürüyle noktasız `"ı"` karakterine dönüşmesi (`const ı`, `await ı.waitFor`) satır düzeyinde kültür algılamayla düzeltildi.
  - `CodeFlowCompiler.cs`: `ValidateDocumentSyntax` (dengeli `()`/`{}`, kapanmamış string ve 4-boşluk girinti kontrolü).
- **Gerçek Deneyim Modu Ayrışımı & Story Director 2.0:**
  - `CodeFlowExperienceProfile` ile `AutomaticDirector`, `CinematicIDE`, `StoryMode`, `ClassicIDE`, `MinimalCode` ve `ClassicCodeFlow` modları hem telemetri hem piksel düzeyinde ayrıştırıldı.
  - `CodeFlowStoryDirector.cs`: Deneyim moduna duyarlı zamanlama, önek-uyumlu `Autocomplete` (TR/EN), gerçek belge içi `MatchCount` değerli `SearchPanel`, diff tabanlı `FindAndReplace` (`Repeat Loop` etiketinde `"cue"` fallback hatası giderildi) ve şiirsel `InlineDiagnostic`.
  - `CodeFlowWidgetRenderer.cs`: Tüm widget metinleri `perfCache.GetCachedLabel` üzerinden çiziliyor; ekran-uzayı (screen-space) konumlandırma ile zoomed kamera kırpması ve aktif satır/albüm kartı çakışması engellendi.
- **Albüm Kartı, Rim Işığı & Çoklu Ekran:**
  - Kare albüm kartı, 0.35s crossfade, arka parlama, `AlbumAdaptive` monokrom/parlak kapak kontrast koruması (`WCAG >= 4.8:1`).
  - `ctx.OutLightCue` kenar ışığı senkronizasyonu.
  - `RenderCompanionHistoryDisplay` (sözdizimi renklendirmeli geçmiş + `CHORUS`/`LOOP`/`FN` rozetleri) ve `RenderCompanionShowcaseDisplay` (büyük kapak, `MemoryInspector`, ses çubukları, `AHENK TERMINAL`).

## 2. Değiştirilen ve Eklenen Kaynak Dosyalar
- `src/App/Version.cs`
- `src/Domain/LightSettings.cs`
- `src/UI/LyricsEngine/LyricFrameContext.cs`
- `src/UI/LyricsEngine/LyricStageHost.cs`
- `src/UI/Windows/StudioWindow.cs`
- `src/UI/LyricsEngine/CodeFlowRenderer.cs`
- `src/UI/LyricsEngine/CodeFlow/CodeFlowModels.cs`
- `src/UI/LyricsEngine/CodeFlow/CodeFlowThemes.cs`
- `src/UI/LyricsEngine/CodeFlow/CodeFlowPerformanceCache.cs`
- `src/UI/LyricsEngine/CodeFlow/CodeFlowCameraDirector.cs`
- `src/UI/LyricsEngine/CodeFlow/CodeFlowSemanticMapper.cs`
- `src/UI/LyricsEngine/CodeFlow/CodeFlowCompiler.cs`
- `src/UI/LyricsEngine/CodeFlow/CodeFlowTypingEngine.cs`
- `src/UI/LyricsEngine/CodeFlow/CodeFlowStoryDirector.cs`
- `src/UI/LyricsEngine/CodeFlow/CodeFlowWidgetRenderer.cs`
- `src/UI/LyricsEngine/CodeFlow/CodeFlowEditorRenderer.cs`
- `tests/Phase975/Phase975Tests.cs` (kamera üst sınırı `1.25` -> `1.70`)
- `tests/Phase977/Phase977Tests.cs` (yeni `[U]` regresyon + benchmark paketi)
- `tests/Visuals/Phase976BaselineCapture.cs` (yeni gerçek 0.9.7.6 baseline yakalayıcı)
- `tests/Visuals/Phase977VisualExporter.cs` (yeni 30 sahnelik exporter + non-dithered 15-bit LUT)
- `tests/TestRunner.cs`
- `test.ps1`
