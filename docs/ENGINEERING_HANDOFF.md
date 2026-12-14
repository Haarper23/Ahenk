# AHENK — Mühendislik Devir Notu (Phase 7.5)

## 1. Derleme ve Test Komutları

Tüm komutlar `C:\Users\User\Documents\Codex\2026-12-10\https-www-trylumn-xyz-https-www\Ahenk-5.5` kök dizininden çalıştırılır:
- **Derleme:** `.\build.ps1` (C# 5, .NET Framework 4.8, Windows x64, `csc.exe`, sıfır dış üretim bağımlılığı).
- **Tam Otomatik Test Paketi (`[A]..[N]`):** `.\test.ps1`
- **Albüm / Çoklu Monitör Profilleri:** `.\test.ps1 -ProfileAlbum` ve `.\test.ps1 -BenchmarkTriple`
- **Görsel Dışa Aktarım:** `.\test.ps1 -ExportPlayer` ve `.\test.ps1 -ExportPhase75Visuals` (`docs\visuals\phase75\`)
- **Canlı Doğrulama Bayrakları (yalnızca kullanıcı açıkça isterse):** `.\test.ps1 -LiveSpotifyLyrics`, `.\test.ps1 -LiveTriple`

## 2. Phase 7.5 Dosya ve Mimari Haritası

| Konu | Dosyalar | Özet |
|---|---|---|
| 7.5.1 Ses Yaşam Döngüsü | `src/Services/Audio/AudioSpectrumService.cs`, `tests/Integration/LifecycleTests.cs` | `ActiveWorkerCount`, `CaptureThreadAlive`, `AnalysisThreadAlive`, `SyncPrimitivesDisposed`, `EndpointNotifierRegistered` izleme özellikleri, `asyncOp` COM temizliği; `ColdStart` + `WarmStart` + 20 döngülü `StressDispose` doğrulaması. |
| 7.5.2 Söz Zamanlama & Tanılama | `src/UI/LyricsEngine/LyricFrameContext.cs`, `LyricStageHost.cs`, `LyricCueBuilder.cs`, 12 renderer (`AhenkSignatureRenderer.cs`, `ConstellationRenderer.cs`, `CinematicRenderer.cs`, `FloatingWordsRenderer.cs`, `AlbumCanvasRenderer.cs`, `SignatureAdditionalRenderers.cs`) | `RenderedLyricDiagnostics` (`LastDiagnostics`) ile çizilen gerçek görsel durum raporlama; `OrbitRenderer`, `FocusLensRenderer`, `EchoRenderer` ve `FloatingWordsRenderer` vurgularının `LyricTimingPolicy` ile birebir hizalanması. |
| 7.5.3 19 Işık Efekti Tutarlılığı | `src/Services/Lighting/CinematicLightingBehaviors.cs`, `src/Services/Lighting/LightingBehaviors.cs` | `MotionIntensity = 0` konum dondurma + ses tepkisi koruma, `MotionIntensity = 150` ve `ReducedMotion` sınırlandırması. |
| 7.5.4 Etkin Mod & Ses Talebi | `src/Domain/LightSettings.cs`, `src/Services/Audio/AudioDemandEvaluator.cs`, `src/UI/Windows/DisplaysManager.cs` | `ResolveEffectiveLightingMode`, `ResolveEffectiveLyricStyle`, `ResolveEffectiveAudioDemand`; kayıtlı ayarların korunması ve çalışma zamanı çözümlemesinin tekilleştirilmesi. |
| 7.5.5 Tür Güvenli Durum | `src/Domain/AppStatus.cs`, `src/App/StudioCoordinator.cs`, `src/UI/Windows/StudioWindow.Player.cs`, `StudioWindow.cs`, `StudioWindow.Phase5Shell.cs` | `PlaybackStatusKind`, `LyricsStatusKind`, `RecoveryAction`, `AppNotification`, kapatılabilir `appNotificationBar`, `lyricsLoadingBar`, ayrıntı aç/kapa ve tekrar kaydet desteği. |
| 7.5.6 Kontrast & Erişilebilirlik | `src/Services/Lighting/ColorScience.cs`, `src/UI/Windows/StudioWindow.cs`, `StudioWindow.Player.cs`, `StudioWindow.Phase5Shell.cs` | `ContrastRatio` / `RelativeLuminance` yardımcıları, `Expander` iç `ToggleButton` `Foreground` / `TextElement.Foreground` aktarımı, odak halkaları, `ToolTip` ve WCAG oran kontrolleri. |
| 7.5.7 / 7.5.8 Hareket & Galeri UI | `src/UI/Motion/AhenkMotion.cs`, `src/UI/Controls/LightingEffectVisuals.cs`, `src/UI/Theme/AhenkDesignSystem.cs`, `src/UI/Windows/SessionStageWindow.cs` | `CancelableTransitionToken`, sayfa giriş animasyonu, geliştirilmiş `JacketTransition` & `PressVinyl()`, sağ panel mini görsel kartları, 19 modlu kategorili/favorili/son kullanılanlı Işık Galerisi. |
| 7.5.9 / 7.5.10 Test & Görsel Paketi | `tests/Phase75/Phase75Tests.cs`, `tests/Visuals/Phase75VisualExporter.cs`, `tests/TestRunner.cs`, `test.ps1` | `[N]` bölümü (12 renderer teşhis/seek/FPS, 19 efekt, etkin mod, durum/hata, WCAG, karma 3 monitör `1080×1920 + 1920×1080 + 1097×617` fikstürü) ve `--export-phase75-visuals`. |
