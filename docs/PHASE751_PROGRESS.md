# AHENK — Phase 7.5.1 İlerleme Raporu

## 1. Kapsam ve Yedekleme

- **Aktif Proje Dizini:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5`
- **Phase 7.5.1 Öncesi Yedek:** `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5-backup-pre-phase751-20261212-235111` (otomatik geri dönüş güvencesi; dokunulmamış).
- **Hedef Teknoloji:** Windows x64 · C# 5 · WPF · .NET Framework 4.8 · Sıfır dış üretim bağımlılığı.

## 2. Tamamlanan Teknik Çalışmalar (P1 / P2)

### 2.1 P1 — Işık Hareketi Mimarisi & Derin Uzamsal Anlık Görüntü (`MotionTime` + `LightingSpatialSnapshot`)
- `src\Services\Lighting\ILightingBehavior.cs` ve `src\Services\Lighting\LightingEngine.cs`: `LightingBehaviorContext` içine birikimli `MotionTime` ve `HasMotionTime` eklendi. `LightingEngine.Update` içinde yalnızca `activeAndEnabled && mode != "Static"` iken `motionTime += safeDt * ctx.SpeedScale * ctx.MotionScale * (reduced ? 0.30 : 1.0)` entegre edilerek hız ve hareket yoğunluğu sıfıra indiğinde zaman atlaması olmadan anlık durma sağlandı. `ApplySubtleLyricsChoreography` çağrısı `ctx.MotionScale > 0.001` koşuluna bağlandı.
- `src\Services\Lighting\LightingBehaviors.cs` & `src\Services\Lighting\CinematicLightingBehaviors.cs`: `MusicSync`, `Ambient`, `Aurora`, `LiquidFlow`, `Cinematic`, `OrbitalLightBehavior` (`Twin Comets`, `Prism Tide`, `Silk Current`), `BassPulse`, `Spectrum`, `Breathing`, `Nebula`, `Eclipse`, `SolarFlare`, `Velvet`, `Horizon`, `ChromaticTide` ve `PhotonBehavior` güncellendi. `PhotonBehavior` parçacıklarının artık çalışma zamanında `BaseVel` saklayıp her karede `BaseVel * motion * speedScale` hızıyla ilerlemesi sağlandığı için `100->0` ve `150->0` geçişlerinde mevcut parçacıklar anında donar.
- `tests\Phase751\LightingSpatialSnapshot.cs` & `tests\Phase75\Phase75Tests.cs`: Değişebilir `LightState` referansı kıyaslaması kaldırılarak `Position`, `NormalizedIntensities`, `Color`, `Phase`, `CircularCentroidAngle` alanlarını kopyalayan derin değişmez anlık görüntü mekanizması (`LightingSpatialSnapshot`) kuruldu.

### 2.2 P1 — 12 Renderer İçin Merkezi Görsel Tanılama (`RenderedLyricDiagnostics`) ve Zamanlama Eşitliği
- `src\UI\LyricsEngine\LyricFrameContext.cs` & `src\UI\LyricsEngine\LyricCueBuilder.cs`: `RenderedLyricDiagnostics` yapısına `DrawOperationExecuted`, `ActiveVisualWordInLineIndex`, `ActiveVisualGlobalCueIndex` ve `ActiveVisualWordText` eklendi; satır tabanlı renderer'lar için `LyricCueBuilder.ComputeGlobalCueIndex` yardımcısı eklendi.
- Tüm 12 renderer (`AhenkSignature`, `Constellation`, `Cinematic`, `FloatingWords`, `AlbumCanvas`, `FocusLens`, `KineticTypography`, `LiquidLyrics`, `Orbit`, `Dialogue`, `Echo`, `Minimal`) aktif vurgu çiziminden hemen sonra `DrawOperationExecuted = true` yazacak şekilde standartlaştırıldı; 5 satır tabanlı renderer (`AlbumCanvas`, `Cinematic`, `KineticTypography`, `Dialogue`, `Minimal`) içindeki `SemanticWordIndex` alanı da küresel cue indeksine hizalandı.

### 2.3 P1 — Dürüst Kelime Senkronu Ayrımı & `KaraokeRenderer` Boşluk Düzeltmesi
- `src\App\StudioCoordinator.cs`: `ClassifyLyricsDocument` ve `BuildLyricsStatusMessage` içine `LyricTimingKind.EstimatedWord` dalı eklendi; tahmini sözler hiçbir zaman gerçek kelime zamanlıymış gibi raporlanmaz (`LyricsStatusKind.Estimated` ve `"Tahmini kelime akışı · Satır senkronlu kaynaktan."`).
- `src\UI\Controls\KaraokeRenderer.cs`: Açık bitiş etiketli kelimelerde (`<00:04.10> <00:04.30>`) kelimelerin bitişik çizilmesi (`Ritminakışı...`) giderildi.

### 2.4 P2 — Yalıtılmış Durum/Bildirim Kanalları & Duyarlı Hızlı Kontrol Paneli
- `src\UI\Windows\StudioWindow.cs` & `src\App\StudioCoordinator.cs`: `SetPlaybackStatus` ayrıştırıldı; eski `SetStatus` çağrıları `currentLyricsStatus`'u bozmadan yalnızca bildirim kanalına (`ShowNotification`) yönlendirildi; `StudioCoordinator.cs` içindeki 20 eski `window.SetStatus` çağrısı tür güvenli `SetPlaybackStatus`, `SetLyricsStatus` veya `ShowNotification` metotlarına taşındı. Yeni parça ve `SetIdle` geçişlerinde bildirimler ve bayat `Tekrar kaydet` düğmeleri temizlenir.
- `src\UI\Windows\StudioWindow.Phase5Shell.cs`: Sağ Hızlı Kontrol panelindeki `WrapPanel` (11 mod, 114 px sabit genişlik) `UniformGrid { Columns = 2 }` (12 mod, `"Bass Pulse"` dahil, 28 px önizleme) düzenine geçirilerek yatay ölü boşluk giderildi.
- `src\UI\Windows\StudioWindow.Player.cs`: `1280×800` çözünürlükte hata banner'ı açıkken alt `Demo, dosyalar ve hızlı sahneler` bölümünün kırpılmaması için dikey boşluklar sıkılaştırıldı (`AlbumSide` matematiksel kontratı korunarak).

### 2.5 Test ve Görsel Doğrulama Altyapısı
- `tests\Phase751\Phase751Tests.cs` (`[O]`): Negatif kontrol + 19 mod kontrol matrisi + 30..240 FPS kesintisiz söz akışı + 17 fikstür + bozulma senaryoları + piksel kontrolü + 10 durum senaryosu + hızlı A->B->C kesinti + 10 çözünürlük × 5 DPI + WCAG + 600 sn stres testi.
- `tests\Visuals\Phase751VisualExporter.cs` (`-ExportPhase751Visuals`): `docs\visuals\phase751\` altında 28 gerçek görsel ve 1.0x hızda 6 animasyonlu GIF.
