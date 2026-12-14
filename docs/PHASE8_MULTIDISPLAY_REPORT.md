# AHENK — Phase 8 Çoklu Ekran ve Panorama Raporu

## 1. Desteklenen 7 Çoklu Ekran Düzeni

`MultiDisplayCoordinator.AssignViewportRoles` ve `StudioWindow.Phase5Shell` aşağıdaki rolleri yönetir:
1. **`Panorama`** — Seçili fiziksel ekranlar arası kesintisiz söz sahnesi ve ortak sanal çevre ışığı.
2. **`Mirror`** — Eşzamanlı ayna sunumu.
3. **`Studio`** — İlk ekranda `AlbumCanvas`, ek yan ekranda `Ambient`, diğerlerinde `Mirror`.
4. **`Hybrid` (Yeni — 8.6)** — İlk seçili ekranda albüm tuvali (`AlbumCanvas`), birincil/merkez ekranda senkronlu odak (`Mirror`), diğer ekranlarda çevresel ışık (`Ambient`).
5. **`Focus`** — Merkez/birincil ekranda odak, yan ekranlarda düşük yorgunluklu `Ambient`.
6. **`SideDisplays`** — Birincil ekran çalışma alanı için serbest kalırken yalnızca yan ekranlarda sahne.
7. **`Single` / `Solo`** — Tek birincil ekranda `Mirror`.

## 2. 7 Çevresel Işık Akışı Deseni & Çerçeve (Bezel) Güvenliği

- **Desenler (`ComputePanoramaLight` & `ComputeSurroundLightState`):** `LeftToRight`, `RightToLeft`, `CenterOutward`, `OutsideInward`, `CircularPerimeter`, `MirroredWaves`, `AlternatingBeat` (+ uyumluluk için `MovingGradient`, `CenterBassWave`, `DistributedPalette`, `Uniform`).
- **Çerçeve Güvenliği:** `AssignViewportRoles` `SceneAnchor` koordinatını aktif ekran kenarından yatay en fazla `%16` / `120 px`, dikey `%18` / `90 px` içe kelepçeler; böylece odak kelimeleri ekranlar arası fiziksel çerçeve birleşim yerine düşmez.
- **Doğrulama:** `[P] 8.6` testinde `3` karışık monitörlü sanal topolojide (`1080x1920`, `1920x1080`, `1280x720`) `7` mod ve `7` ışık deseni doğrulandı; `multidisplay_hybrid_3screen.png` ve `multidisplay_panorama_patterns.png` görselleri dışa aktarıldı.
