# AHENK — Phase 9.8.2 Validation Report (`0.9.8.2`)

## 1. Kök Nedenler & Düzeltmeler
1. **Lyrics Matching Ambiguous Hatası (`LyricsMatchScorer.cs`):**
   - **Kök neden:** (a) Aynı kaydın farklı albüm/deluxe/artist-sırası LRCLIB kopyaları `AreDistinctRecordings` tarafından ayrı kayıt sayılıp `Ambiguous` üretiyordu; (b) `Punctuation` regex'i `Ni**as` içindeki `*` ve `A$AP` içindeki `$` karakterlerini boşlukla silip benzerliği düşürüyordu.
   - **Çözüm:** Genel `$→s` & sansür wildcard (`*`) eşleştirme, sıra-bağımsız çoklu sanatçı kesişimi (`ArtistSetSimilarity`), `DeduplicateScoredCandidates` + `AreEquivalentSyncedLyrics` (aynı içerik+zamanlamalı kopyaları birleştirir, farklı performans zamanlamalarını korur), `Clean`/`Explicit`/`Karaoke` sürüm koruması.
2. **Code Flow Geç Yazma (`CodeFlowTypingEngine.cs`, `WordTimingEstimator.cs`):**
   - **Kök neden:** (a) `const `, `await `, `.`, `(` gibi dekoratif tokenlar `break;` ile kendinden sonraki gerçek vokal kelimesini geciktiriyordu; (b) `ComputeSpanCharCount` kelimenin %90'ına kadar yazımı uzatıyordu; (c) `WordTimingEstimator` kısa pop/rock satırlarını (`parts.Length * 0.72 + 1.6` = 5.2s+) enstrümantal boşluğa yayıyordu.
   - **Çözüm:** Dekoratif tokenlar `mediaTime >= nextRealStart` olduğunda anında tamamlanır (0 ms vokal gecikmesi); kelime yazımı ilk %58–68 pencerede tamamlanır; `WordTimingEstimator` kısa pop satırlarının boşluğa taşmasını sınırlar (`parts.Length * 0.46 + 0.55`), yoğun rap akışını bozmaz.
3. **P1 Review Bugfixleri:**
   - Tray ekran dışına taşma (`SyncState` → `Show` → `UpdateLayout` → `PositionNearCursor` + expand/collapse yeniden konumlama).
   - `"primary"` monitörün gerçek `IsPrimary` ekranla eşleştirilmesi.
   - Tray açıkken canlı Spotify güncellemesi (`UpdateLiveTrackState`) — slider/HEX sıfırlamaz.
   - `SceneStore`: `ReducedMotion` koruması + `ColorWeights`/`ColorBrightnesses`/`ColorPositions` tam kalıcılığı.
   - `CodeFlowCompiler`: `LyricsRevision > 0` için **O(1)** cache yolu (`0.09 µs/lookup` @ 10.000 kelime).
   - `TrayFlyoutWindow`: 2 renkli modda yan yana bağımsız çift HSV renk çarkı.

## 2. Altı Şarkılık Regresyon Tablosu (Sentetik Fixture — Canlı Spotify `NOT VERIFIED`)

| Şarkı (Fixture) | Sanatçı | Kategori | Önceki Durum | 9.8.2 Sonuç | Timing Kaynağı | İlk Karakter Hatası (`error_ms`) | Canlı Spotify |
|---|---|---|---|---|---|---|---|
| Ni**as In Paris | JAY-Z, Kanye West | Matching Failure | Ambiguous (Reddedildi) | **High · Dedup (Not Ambiguous)** | Synced LRC | N/A | NOT VERIFIED |
| Fukk Sleep (feat. FKA twigs) | A$AP Rocky, FKA twigs | Matching Failure | Ambiguous (Reddedildi) | **High · Dedup (Not Ambiguous)** | Synced LRC | N/A | NOT VERIFIED |
| Bring Me To Life | Evanescence | Late Typing | Dekoratif + %90 yayılım gecikmesi | **0.0 ms lag** (WordTimed) | WordTimed (Sentetik) | `avg=0.0, p95=0.0, max=0.0` | NOT VERIFIED |
| Hot N Cold | Katy Perry | Late Typing | 5 kelime 5.2s boşluğa yayılıyordu | **≤ 2.85s** vokal pencere, **0.0 ms** token lag | EstimatedWord (Sentetik) | `avg=0.0, p95=0.0, max=0.0` | NOT VERIFIED |
| All Eyez On Me | 2Pac | Known-Good Baseline | İyi | **Korundu** (`2.6s` yoğun rap + FPS deterministik) | WordTimed + EstimatedWord | `avg=0.0, max=0.0` | NOT VERIFIED |
| ISIS | Joyner Lucas feat. Logic | Known-Good Baseline | İyi | **Korundu** (fast rap 30fps GIF + CSV doğrulandı) | EstimatedWord (Sentetik) | `avg=0.0, p95=0.0, max=0.0` | NOT VERIFIED |

## 3. Build, Test & Performans
- **Build (`.\build.ps1`):** `BUILD OK` — `Ahenk.exe` `0.9.8.2` (`1,466,880` byte).
- **Tam Regresyon (`.\test.ps1`, `[A]..[X]`):** `PASSED=4229 FAILED=0` (Phase 9.8.2: `33/33`).
- **O(1) Cache (10.000 kelime):** `500 lookup = 0.04 ms` (`0.09 µs/lookup`).
- **Code Flow CPU Draw @ 1080p:** `P50 = 1.15 ms`, `P95 = 6.77 ms`, `P99 = 7.96 ms`.
- **30 FPS GIF Süre Doğrulaması:** `word_timing_30fps.gif`, `fast_rap_30fps.gif`, `slow_vocals_30fps.gif` → her biri `120 frame`, target `4.00s`, actual `4.00s`.
- **CSV Raporu:** `outputs/phase982/12_performance/timing_report.csv`.

## 4. Doğrulanamayanlar (`NOT VERIFIED`)
- Canlı Spotify oturumuyla gerçek şarkı eşleştirme, canlı vokal senkronizasyonu ve fiziksel çoklu monitör DWM testi (kullanıcı izni / canlı donanım gerektirir).
