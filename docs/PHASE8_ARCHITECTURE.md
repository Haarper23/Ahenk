# AHENK — Phase 8 Mimari Özeti

## Katmanlar ve Yeni Bileşenler

1. **`src/App/`**
   - `StudioCoordinator.cs`: Ana medya döngüsü, kalite kademesi telemetrisi (`UpdatePerformanceTelemetry`), sahne CRUD işlemleri (Kopyala/Adlandır/Geri Al/İçe-Dışa Aktar), asenkron `TrackTransitionController` entegrasyonu ve kaydedilmemiş manuel LRC koruması (`SetUnsavedManualRecovery`).
   - `TrackTransitionController.cs` (**Yeni — 8.7**): Monotonik parça jenerasyonu (`BeginTrack`) ile `Metadata`, `Cover`, `Palette`, `Lyrics` ve `Scene` kanallarında eski `A`/`B` asenkron yanıtlarının `C` aktifken üzerine yazmasını engelleyen merkezi kapı.

2. **`src/Domain/`**
   - `Models.cs` & `LightSettings.cs`: `VelvetFlow`, `PrismFocus`, `HorizonStories` stilleri; `FullscreenPresentationMode` (`AhenkCinema`, `LyricDream`, `AlbumGallery`, `PanoramaImmersion`, `AmbientScreensaver`); Phase 8 ayar alanları (`ShowVinylPlatter`, `FullscreenMode`, `CinemaAlbumOnRight`, `ScreensaverShowClock`, `ScreensaverOledShift`, `ScreensaverDimPercent`, `TrackTransitionStyle`, `LightingDirectorMode`, `ConstellationDensity`, `ShowInstrumentalCountdown`). `NormalizeDirectorMode` `"Auto"` / `"Automatic"` biçimlerini birleştirir.
   - `SceneStore.cs`: Eski tüm dahili kimlikleri koruyarak `12` küratörlü Phase 8 sahnesi + `DuplicateScene`, `RenameCustomScene`, `ExportSceneJson`, `ImportSceneJson`, `UndoLastDelete`.

3. **`src/Services/Lighting/`**
   - `LightingEngine.cs`: `24` mod kaydı, `DirectionalMotionTime` & `OrbitalMotionTime` sürekli saat entegrasyonu, `ctx.FlowDir` ön-entegrasyon sıralaması ve `AdaptiveLightingDirector` bağlaması.
   - `Phase8LightingBehaviors.cs` (**Yeni — 8.5**): `Polar Silk`, `Gravity Waves`, `Liquid Metal`, `Supernova`, `Velvet Night`.
   - `AdaptiveLightingDirector.cs` (**Yeni — 8.5**): `Manual`, `Automatic`/`Auto`, `AlbumColorsOnly`, `MusicReactiveOnly` modlarında en az `18.0` sn bekleme histerezisi (`MinimumDwellSeconds`).
   - `AdaptiveQualityController.cs`: P95/P99 kare süresi ve kare aralığı telemetrisi.

4. **`src/Services/Displays/`**
   - `MultiDisplayCoordinator.cs`: `Hybrid` ve `Single`/`Solo` rol desteği, ekran çerçevesi (`bezel`) güvenlik kelepçeli `SceneAnchor`, `7` çevresel ışık deseni (`LeftToRight`, `RightToLeft`, `CenterOutward`, `OutsideInward`, `CircularPerimeter`, `MirroredWaves`, `AlternatingBeat`).

5. **`src/UI/`**
   - `Theme/AhenkDesignSystem.cs`: `BgObsidian`, `SurfaceGlass`, `BorderGlow`, tipografi/süre/boşluk tokenları ve `ComputeAdaptivePaletteTokens`.
   - `Controls/Rim.cs`: High/Ultra kademelerinde `PushOpacity` ayırmadan önbellekli `bloomFades` (`OpacityMask`) dış hale katmanı.
   - `LyricsEngine/Phase8LyricRenderers.cs` (**Yeni — 8.4**): `LyricLayoutEngine` tabanlı `VelvetFlowRenderer`, `PrismFocusRenderer`, `HorizonStoriesRenderer`.
   - `Windows/SessionStageWindow.cs`: 5 tam ekran sunum düzeni, `F1..F5` geçişi, `C` ile sinema albüm/söz yönü değiştirme, `AmbientScreensaver` OLED piksel kaydırma ve saat katmanı.
   - `Windows/StudioWindow.Phase5Shell.cs`: Kompakt sağ kontrol paneli, Performans & Tanılama kartı, Sahne yönetim eylemleri ve Direktör seçici.
