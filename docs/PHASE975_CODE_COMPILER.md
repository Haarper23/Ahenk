# AHENK — Phase 9.7.5 Code Compiler

## 1. Amaç ve Kapsam
`CodeFlowCompiler` (`src/UI/LyricsEngine/CodeFlow/CodeFlowCompiler.cs`), şarkı yüklendiğinde bir kez `CodeFlowDocument` üretir. Kare başına derleme, regex veya JSON parse yapılmaz.

## 2. Önbellek ve Çoklu Ekran Paylaşımı
- `CodeFlowCompiler.GetOrCompile(lines, options)` 16 girişli LRU önbelleği kullanır (`DocCacheKey`: `LinesRef`, `LinesCount`, `TimingKind`, `TrackTitle`, `TrackArtist`, `CodeLanguage`, `Experience`, `ChorusIntelligence`, `StoryEnabled`, `StoryFrequency`, `CustomStoryRef`).
- Tek, çift veya üçlü monitör sahneleri aynı şarkı ve ayarlarda `object.ReferenceEquals` düzeyinde aynı immutable `CodeFlowDocument` nesnesini paylaşır.

## 3. Belge Yapısı ve Zamanlama
- **Dosya Adı ve Breadcrumb:** Parça adından deterministik olarak üretilir (örn. `midnight.js`, `gece_ve_kod.flow.ts`, Python modunda `.py`). Breadcrumb `music › {artist} › {file} › play()` biçimindedir.
- **Sarma Yapısı:** Başlık yorumu (`// Artist — Track`), `async function play() {` (veya `async def play():`), anlamsal kod satırları ve fonksiyon sonu kapanış parantezi `}`.
- **Dekoratif Ön Ekler:** `await `, `const `, `return ` gibi yapısal ön ekler vokal başlamadan hemen önceki kısa hazırlık aralığına (`<= 0.12s–0.14s`) yerleştirilir; gerçek ilk kelimenin vokal zamanlaması geciktirilmez.
- **Bileşik Kelimeler:** `CodeFlowWordSubSpan` sayesinde `seniBekliyor` veya `yavaşUzaklaşıyorum` gibi bileşik identifier'ların her kelimesi kendi gerçek `[RevealStartTime, RevealEndTime]` aralığında yazılır.

## 4. Kaynak Eşlemesi (Lyric Fidelity)
- Her kaynak kelime `OriginalWordIndex` ve `SourceWordIndices` üzerinden en az bir gerçek kod token'ına bağlanır (`MappedSourceWords == TotalSourceWords`).
- Nakarat tekrarlarında ilk blok `function chorus() { ... }`, tekrar eden nakaratta `chorus(); // ...` çağrısı ve ardından gerçek zamanlı söylenen satır üretilir; böylece vokal kelimeleri hiçbir zaman kaybolmaz.
