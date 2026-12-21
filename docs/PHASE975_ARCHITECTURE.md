# AHENK — Phase 9.7.5 Mimari Raporu (Code Flow Studio)

- **Sürüm:** `0.9.7.5` (`src/App/Version.cs`)
- **Platform:** Windows x64, C# 5, WPF, .NET Framework 4.8, sıfır harici üretim bağımlılığı
- **Hedef:** Herhangi bir Spotify veya yerel şarkının sözlerini kullanıcıdan manuel JSON/preset istemeden otomatik olarak anlamlı, sözdizimsel renklendirmeli, karakter karakter yazılan, sinematik kameralı bir IDE sahnesine dönüştürmek.

## 1. Veri Akışı
1. **Spotify / Yerel Medya Oturumu (`SpotifySessionService` / `LocalAudioService` / `PlaybackClock`):** Tek gerçek zaman kaynağı; sentetik başlangıç (`InitializeSynthetic`) ile gerçek SMTC gözlemleri (`SyncExternal`) ayrıldı ve `LastReportedPosition` ile tahminî oynatma konumu ayrıştırıldı.
2. **Söz Doğrulama (`LyricsService`, `LyricsCacheStore`, `StudioCoordinator`):** Doğrulanmış senkronlu sözler belirsiz (`IsAmbiguous`) veya reddedilmiş adaylarla ezilmez; doğrulanmış bulunamayan parçalar ağ hatasından ayrılarak negatif önbelleğe (`RecordVerifiedNoMatch`) alınır.
3. **Paylaşılan Zihin Çizelgesi (`LyricStageHost`, `LyricFrameContext`):** Monoton `FrameId` artışı ve vokal öncesi boşluk (`IsInVocalGap`) tutarlılığı bütün 19 renderer arasında paylaşılır.
4. **Code Flow Studio Derleyici ve Yürütücü (`src/UI/LyricsEngine/CodeFlow/`):**
   - `CodeFlowModels.cs`: 20 token türü, `CodeFlowToken`, `CodeFlowWordSubSpan`, `CodeFlowLine`, `CodeFlowStoryEvent`, `CodeFlowDocument`, `ICodeFlowSemanticProvider`.
   - `CodeFlowSemanticMapper.cs`: Türkçe ve İngilizce eklemeli/dilbilgisel haritalama + Unicode/RTL güvenli geri dönüş (`RuleBasedSemanticProvider`).
   - `CodeFlowCompiler.cs`: 16 yuvalı LRU belge önbelleği (`GetOrCompile`) ile tek, çift ve üçlü monitörler aynı immutable `CodeFlowDocument` örneğini paylaşır.
   - `CodeFlowStoryDirector.cs`: Otomatik arama paneli, bellek inceleyici, inline diagnostic, autocomplete, tekrar/döngü ve terminal olayları.
   - `CodeFlowTypingEngine.cs`: İkili arama (`O(log N)`) + `StringInfo.ParseCombiningCharacters` grapheme korumalı deterministik karakter açığa çıkarma.
   - `CodeFlowCameraDirector.cs`: Dead-zone merkezli akıcı yatay/dikey takip, sınırlı zoom (`1.00–1.25`), seek sıfırlaması ve `ReducedMotion` kilidi (`1.00`).
   - `CodeFlowThemes.cs` & `CodeFlowPerformanceCache.cs`: 6 tema (`AlbumAdaptive`, `Midnight`, `Obsidian`, `NeonCircuit`, `CherryByte`, `Nordic`), OKLab/WCAG kontrast koruması ve 192 yuvalı `FormattedText` önbelleği.
   - `CodeFlowWidgetRenderer.cs` & `CodeFlowEditorRenderer.cs`: Sanallaştırılmış görünüm penceresi (`viewport`), glyph-hizalı imleç, albüm kartı, çoklu ekran rolleri (`CompanionDisplay` Sol/Orta/Sağ).
   - `CodeFlowRenderer.cs`: Üretim `ILyricStyleRenderer` köprüsü + isteğe bağlı `"ClassicCodeFlow"` geriye uyumluluğu.
