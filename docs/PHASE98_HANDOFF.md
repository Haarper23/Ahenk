# AHENK — Phase 9.8 Devir Notu (Handoff)

- **Güncel sürüm:** `0.9.7.7` (`Phase 9.7.7 — Code Flow Cinematic Experience`)
- **Çalıştırılabilir dosya:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5\Ahenk.exe`
- **Genel karar:** **`CONDITIONALLY READY FOR PHASE 9.8`** (Tüm çevrimdışı geliştirme, derleme, `4013/4013` test, gerçek `0.9.7.6 -> 0.9.7.7` karşılaştırma ve `30/30` görsel çıktı tamamlandı; canlı Spotify + fiziksel çoklu monitör donanım doğrulaması kullanıcı onayı bekliyor.)

## 1. Phase 9.8 Öncesi Zorunlu Kısa Doğrulama
1. Kullanıcı onayıyla **canlı Spotify testi**: aktif parça algılama, söz eşleşmesi, karakter yazımı/vokal senkronu, pause/resume, ileri/geri seek, hızlı şarkı değişimi.
2. Kullanıcı onayıyla **fiziksel 1/2/3 monitör testi**: `Primary Left/Center/Right`, karışık DPI, DWM/GPU gerçek kare aralığı (`Aurora` açıkken `1080p`/`1440p`/`4K`).
3. `tests/Visuals/Phase977VisualExporter.cs:400` kullanılmayan `hw`/`hh` değişken uyarılarının temizlenmesi (kozmetik).

## 2. Phase 9.8 İçin Öneriler
1. **Gerçek MP4 / WebM Dışa Aktarım Hattı (opsiyonel araç):** Sistemde `ffmpeg` veya Media Foundation kodlayıcısı eklenerek kullanıcıların kendi kliplerini 1080p/60 FPS MP4 olarak kaydetmesi.
2. **GPU/Shader Katmanı & DWM Ölçüm Overlay'i:** `Aurora` + `CodeFlow` birleşik sahnelerinde donanım hızlandırmalı FPS/P99 telemetrisi.
3. **Kullanıcı Tema & İmleç Düzenleyici UI:** `CodeFlowCursorTheme` (`Custom` hex seçici dahil) ve `CodeFlowExperience` için canlı önizlemeli kart seçici.
4. **Yerel İsteğe Bağlı Semantik Model Bağdaştırıcısı (`ICodeFlowSemanticProvider`):** Mevcut sıfır-bağımlılıklı `RuleBasedSemanticProvider` varsayılan kalarak, gelecekte çevrimdışı ONNX/küçük model eklentisi için hazır arayüz.
5. **macOS / Çapraz Platform Fizibilite Analizi:** Çekirdek `CodeFlow` mantığının (saf C# `Compiler`/`SemanticMapper`/`TypingEngine`/`StoryDirector`) WPF çizim katmanından ayrılarak değerlendirilmesi.
