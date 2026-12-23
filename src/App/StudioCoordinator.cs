using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.Services.Media;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Windows;

namespace Ahenk.App
{
    internal sealed class StudioCoordinator : IDisposable
    {
        static readonly List<Line> PreviewSampleLines = LrcParser.Parse(
            "[00:00.00]<00:00.00>Karanlıkta <00:00.85>akan <00:01.45>ince <00:02.10>çizgiler\n" +
            "[00:03.20]<00:03.20>Her <00:03.65>kelime <00:04.40>ritimle <00:05.20>parlar\n" +
            "[00:06.40]<00:06.40>Duraklatınca <00:07.50>zaman <00:08.30>durur\n" +
            "[00:09.20]<00:09.20>Müziğin <00:10.00>rengi <00:10.80>ekrana <00:11.40>dolur\n");

        readonly LightSettings lighting = LightSettings.Load();
        readonly DisplaysManager overlay = new DisplaysManager();
        readonly AudioSpectrumService audioService = new AudioSpectrumService();
        readonly LightingEngine lightingEngine = new LightingEngine();
        readonly PresetStore presetStore = new PresetStore();
        readonly LyricsService lyricsService = new LyricsService();
        readonly LyricsCacheStore cacheStore = new LyricsCacheStore();
        readonly LocalAudioService localAudio = new LocalAudioService();
        readonly SpotifySessionService spotify;
        readonly StudioWindow window;
        readonly DispatcherTimer sync = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        readonly DispatcherTimer saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        readonly Stopwatch frameClock = Stopwatch.StartNew();
        readonly Stopwatch sharedClock = Stopwatch.StartNew();
        readonly Stopwatch fpsGateClock = Stopwatch.StartNew();
        readonly Stopwatch panoramaStats = new Stopwatch();
        int submittedFrames;
        readonly Stopwatch renderCostClock = new Stopwatch();
        readonly AdaptiveQualityController qualityController = new AdaptiveQualityController();
        readonly Stopwatch previewClock = new Stopwatch();
        readonly Stopwatch audioStatusClock = Stopwatch.StartNew();

        readonly AudioFrame reusableAudioFrame = new AudioFrame();
        readonly PlaybackSnapshot reusableSnapshot = new PlaybackSnapshot();

        readonly SceneStore sceneStore = new SceneStore();
        readonly MultiDisplayCoordinator multiDisplay = new MultiDisplayCoordinator();
        MiniPlayerWindow miniPlayer;
        TrayFlyoutWindow trayFlyout;

        SessionStageWindow theater;
        string activeStageDevice;
        readonly LyricStoryStore storyStore = new LyricStoryStore();
        LyricStoryDocument activeCustomStory;
        TrackIdentity activeTrack = new TrackIdentity();
        LyricDocument currentLyrics = new LyricDocument();
        List<Line> activeRenderLines = new List<Line>();
        LyricTimingKind activeTimingKind = LyricTimingKind.None;
        bool activeEstimatedWords;
        LyricStyleId currentStyle;
        CancellationTokenSource lyricsCts;

        AlbumPalette currentAlbumPalette = CoverPalette.BuildFallbackPalette();
        readonly TrackTransitionController transitionController = new TrackTransitionController();
        long paletteGeneration;
        Color albumColor = Color.FromRgb(91, 228, 195);
        Color albumSecond = Colors.MediumPurple;
        string effectiveAutoQuality = "Balanced";
        bool lastStaticSettled;
        double stageRasterAccumMs;
        long lyricsRevision;
        long documentContentRevision;
        int trackOffsetMs;
        string activeSourceFingerprint = "";
        string sessionManualTrackKey = "";
        string sessionManualRawContent = "";
        bool sessionManualUnsaved;
        List<LyricMatchResult> lastOnlineAlternatives = new List<LyricMatchResult>();
        string lastLyricsErrorDetail = "";
        int lastHttpStatusCode;
        string lastLookupStep = "";
        int lastCandidatesChecked;
        bool lastCacheHit;
        ManualCacheStatus lastManualStatus = ManualCacheStatus.Missing;
        long lastDiagUpdateTick;
        string lastAudioStatusText = "";
        AudioAnalysisState pendingTransientAudioState = AudioAnalysisState.Unavailable;
        long pendingTransientSinceMs;
        bool renderingHooked;
        bool closing;
        long lastSeenAudioDeviceGeneration = -1;
        long sourceSwitchSeekGeneration;
        bool lastWasLocalSource;

        internal sealed class ManualLyricsApplyOutcome
        {
            public bool AcceptedInSession { get; set; }
            public bool SavedToDisk { get; set; }
            public CacheWriteStatus WriteStatus { get; set; }
            public LyricDocument Document { get; set; }
            public string StatusMessage { get; set; }
        }

        public StudioWindow MainWindow { get { return window; } }

        public StudioCoordinator()
        {
            currentStyle = LyricFrameContext.ParseStyle(lighting.LyricStyle);
            window = new StudioWindow(lighting);
            spotify = new SpotifySessionService(window.Dispatcher);

            WireWindowEvents();
            WireServiceEvents();

            sync.Tick += delegate
            {
                if (closing) return;
                if (!localAudio.IsActive) spotify.Poll();
                UpdateAmbientIdle();
            };
            saveTimer.Tick += delegate { SaveLighting(); };

            window.SetActiveStyle(currentStyle);
            RefreshAllOffsetDisplays();
            window.RefreshPresets(presetStore.GetAll(), lighting.ActivePresetId);
            window.RefreshScenes(sceneStore.GetAll(), lighting.ActiveSceneId);
            multiDisplay.RebuildTopology(lighting);
            window.RefreshDisplayTopology(multiDisplay.CurrentTopology, false, lighting);
            multiDisplay.StageClosed += delegate { OnPanoramaClosed(); };
            multiDisplay.AmbientToggleRequested += TogglePlayback;
            ApplyEffectiveQualityTier();
            ApplyPalette(true);
            ApplyShape();
            SetIdle("Spotify masaüstünden bir şarkı başlat.");
        }

        void WireWindowEvents()
        {
            window.Loaded += delegate
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplayChanged;
                overlay.Configure(lighting, activeStageDevice);
                ApplyEffectiveQualityTier();
                overlay.Show();
                sync.Start();
                spotify.Poll();
                Draw();
                if (!lighting.OnboardingCompleted)
                {
                    window.OpenOnboarding(
                        multiDisplay.CurrentTopology != null ? multiDisplay.CurrentTopology.AllDisplays : DisplayTopology.EnumerateLive(),
                        0);
                }
            };

            window.Closed += delegate
            {
                Dispose();
                Application.Current.Shutdown();
            };

            window.IsVisibleChanged += delegate { Draw(); };
            window.StateChanged += delegate { Draw(); };
            window.PreviewVisibilityChanged += delegate { Draw(); };

            window.ToggleDemoRequested += ToggleDemo;
            window.OpenFileRequested += ChooseAudio;
            window.OpenAlbumStageRequested += delegate { OpenFullscreenMode(FullscreenPresentationMode.AlbumGallery); };
            window.OpenAlbumCinemaRequested += delegate
            {
                if (lighting != null) lighting.FullscreenMode = FullscreenPresentationMode.AlbumCinema.ToString();
                OpenFullscreenMode(FullscreenPresentationMode.AlbumCinema);
            };
            window.OpenWordsStageRequested += delegate { OpenFullscreenMode(FullscreenPresentationMode.LyricDream); };
            window.OpenFullscreenModeRequested += OpenFullscreenMode;
            window.TogglePlaybackRequested += TogglePlayback;
            window.SeekSpotifyRequested += async seconds => {
                if (closing) return;
                if (localAudio.IsActive) { localAudio.SkipBy(seconds); Draw(); }
                else await spotify.SeekByAsync(seconds);
            };
            window.SeekToSpotifyRequested += async (key, seconds) => {
                if (closing) return;
                if (localAudio.IsActive)
                {
                    if (activeTrack.RuntimeKey != key) return;
                    localAudio.SkipBy(seconds - localAudio.Position);
                    Draw();
                }
                else if (spotify.Key == key) await spotify.SeekToAsync(seconds);
            };
            window.SkipLocalRequested += seconds => { localAudio.SkipBy(seconds); Draw(); };
            window.SendSpotifyCommandRequested += async cmd => { if (!localAudio.IsActive) await spotify.SendPlaybackAsync(cmd); };
            window.ImportLyricsRequested += ImportLyrics;
            window.ImportStoryRequested += ImportStory;
            window.RemoveStoryRequested += RemoveStory;
            window.PreviewStoryRequested += PreviewStory;
            window.StoryModeChanged += delegate { ApplyCustomStoryForCurrentTrack(); Draw(); };
            window.RetrySaveManualLyricsRequested += RetrySaveManualLyrics;
            window.ReSearchLyricsRequested += delegate { ReloadSpotifyLyrics(true); };
            window.AcceptLegacyOffsetRequested += delegate
            {
                int legMs;
                if (!string.IsNullOrEmpty(activeTrack.RuntimeKey)
                    && !string.IsNullOrEmpty(activeSourceFingerprint)
                    && cacheStore.HasAmbiguousLegacyOffset(activeTrack, out legMs))
                {
                    if (cacheStore.AcceptLegacyOffsetForSource(activeTrack, activeSourceFingerprint))
                    {
                        trackOffsetMs = legMs;
                        window.ShowLegacyOffsetPrompt(null);
                        RefreshAllOffsetDisplays();
                        Draw();
                        window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Lyrics, Message = string.Format("Eski kalibrasyon bu kayda uygulandı ({0:+#;-#;0} ms).", legMs) });
                    }
                    else
                    {
                        window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = "Kalibrasyon diske kaydedilemedi; eski veri korundu." });
                    }
                }
            };
            window.DismissLegacyOffsetRequested += delegate { window.ShowLegacyOffsetPrompt(null); };
            window.AlternativeMatchSelected += ApplyAlternativeMatch;
            window.ResetToAutoMatchRequested += ResetToAutoMatch;
            window.GoldenConstellationRequested += ActivateGoldenConstellationScene;
            window.DesktopLyricsEditModeToggled += enabled => { overlay.SetLyricsEditMode(enabled); };
            window.Activated += delegate { UpdateOverlaySelfAvoidance(); };
            window.Deactivated += delegate { overlay.SetStudioForegroundDisplay(null); };
            window.LocationChanged += delegate { UpdateOverlaySelfAvoidance(); };
            window.StateChanged += delegate { UpdateOverlaySelfAvoidance(); };
            window.ToggleDesktopLyricsRequested += delegate
            {
                lighting.WordsEnabled = !lighting.WordsEnabled;
                window.RefreshLightingUi(lighting, null);
                ScheduleLightingSave();
                Draw();
            };
            overlay.CustomPositionChanged += (nx, ny) =>
            {
                lighting.DesktopLyricsPosition = "Custom";
                lighting.DesktopLyricsCustomX = nx;
                lighting.DesktopLyricsCustomY = ny;
                window.RefreshLightingUi(lighting, null);
                ScheduleLightingSave();
                Draw();
            };
            window.OnlineLyricsToggled += delegate { ReloadSpotifyLyrics(); };
            window.ExperimentalWordEstimateToggled += delegate
            {
                RebuildActiveRenderLines();
                if (!localAudio.IsActive && !string.IsNullOrEmpty(spotify.Key))
                    ApplyTypedDocumentStatus(currentLyrics, false, activeEstimatedWords);
                Draw();
            };
            window.ReducedMotionToggled += delegate { Draw(); };
            window.LyricsAudioReactiveToggled += delegate { Draw(); };
            window.LyricsMotionIntensityChanged += delegate { Draw(); };
            window.LyricStyleChanged += style => { SetLyricStyle(style, true); };
            window.TimingTap += TapTiming;
            window.TimingCancel += CancelTapPreview;
            window.OffsetChangeRequested += delta => { ChangeOffset(delta); Draw(); };
            window.OffsetResetRequested += delegate { ResetOffset(true); Draw(); };
            window.OffsetSaveRequested += delegate { SaveTrackOffsetExplicit(); Draw(); };
            window.GlobalOffsetChangeRequested += delta => { ChangeGlobalOffset(delta); Draw(); };
            window.GlobalOffsetResetRequested += delegate { ResetGlobalOffset(); Draw(); };
            window.DeviceOffsetChangeRequested += delta => { ChangeDeviceOffset(delta); Draw(); };
            window.DeviceOffsetResetRequested += delegate { ResetDeviceOffset(); Draw(); };
            window.DisplaySelectionChanged += display => { overlay.Configure(lighting, activeStageDevice); Draw(); };
            window.StageDisplaySelectionChanged += stageDisplay => { RelocateStage(stageDisplay); Draw(); };
            window.MonitorProfilesChanged += delegate { overlay.Configure(lighting, activeStageDevice); ApplyEffectiveQualityTier(); Draw(); };
            window.QualityOrPerformanceChanged += delegate
            {
                qualityController.ResetPacing();
                ApplyEffectiveQualityTier();
                Draw();
            };
            window.SpotifySceneChanged += delegate
            {
                UpdateSpotifyScene(localAudio.IsActive ? null : spotify.Key);
                ScheduleLightingSave();
                Draw();
            };
            window.LightModeChanged += delegate
            {
                lighting.SpotifyMode = null;
                lighting.LightingDirectorMode = "Manual";
                lightingEngine.Reset();
                overlay.ResetMonitorEngines();
                Draw();
            };
            window.LightingChanged += delegate
            {
                ScheduleLightingSave();
                if (lighting.EffectiveMode == "Static" || lighting.PausedLightBehavior != "FadeOff")
                    Draw();
            };
            window.PaletteChanged += delegate
            {
                if (window.CurrentCover != null)
                    StartAsyncAlbumPaletteExtraction(window.CurrentCover as BitmapSource, lighting.MonochromeComplementary);
                else
                    ApplyPalette(false);
                Draw();
            };
            window.ShapeChanged += ApplyShape;

            WirePresetEvents();
            window.StartPanoramaRequested += delegate { StartPanorama(); };
            window.StopPanoramaRequested += delegate { StopPanorama(); };
            window.IdentifyDisplaysRequested += delegate { multiDisplay.IdentifyAllDisplays(); };
            window.RescanDisplaysRequested += delegate
            {
                multiDisplay.RebuildTopology(lighting);
                window.RefreshDisplayTopology(multiDisplay.CurrentTopology, multiDisplay.IsActive, lighting);
                Draw();
            };
            window.DisplayTopologySettingsChanged += delegate
            {
                multiDisplay.RebuildTopology(lighting);
                window.RefreshDisplayTopology(multiDisplay.CurrentTopology, multiDisplay.IsActive, lighting);
                ApplyEffectiveQualityTier();
                ScheduleLightingSave();
                Draw();
            };
            window.DisplayProfileSavedRequested += name =>
            {
                lighting.SaveCurrentDisplayProfile(name);
                window.RefreshDisplayTopology(multiDisplay.CurrentTopology, multiDisplay.IsActive, lighting);
                ScheduleLightingSave();
            };
            window.DisplayProfileAppliedRequested += id =>
            {
                if (!lighting.ApplyDisplayProfile(id)) return;
                multiDisplay.RebuildTopology(lighting);
                window.RefreshLightingUi(lighting, presetStore.GetAll());
                window.RefreshDisplayTopology(multiDisplay.CurrentTopology, multiDisplay.IsActive, lighting);
                ApplyEffectiveQualityTier();
                ScheduleLightingSave();
                Draw();
            };
            window.DisplayProfileDeletedRequested += id =>
            {
                if (!lighting.DeleteDisplayProfile(id)) return;
                window.RefreshDisplayTopology(multiDisplay.CurrentTopology, multiDisplay.IsActive, lighting);
                ScheduleLightingSave();
            };
            window.SceneSelectedRequested += id => ApplyScene(id);
            window.RestorePreviousThemeRequested += RestorePreviousTheme;
            window.CustomSceneSavedRequested += (name, desc) => SaveCustomScene(name, desc);
            window.CustomSceneDeletedRequested += id => DeleteCustomScene(id);
            window.CustomSceneDuplicatedRequested += id => DuplicateCustomScene(id);
            window.CustomSceneRenamedRequested += (id, newName) => RenameCustomScene(id, newName);
            window.CustomSceneUndoRequested += UndoDeleteCustomScene;
            window.SceneExportRequested += id => ExportCustomScene(id);
            window.SceneImportRequested += json => ImportCustomScene(json);
            window.MiniPlayerRequested += ToggleMiniPlayer;
            window.TrayFlyoutRequested += ToggleTrayFlyout;
            window.BackgroundSettingsChanged += delegate { ScheduleLightingSave(); Draw(); };
            window.OnboardingCompletedOrSkipped += delegate { lighting.OnboardingCompleted = true; ScheduleLightingSave(); };
            window.ExitRequested += delegate
            {
                closing = true;
                window.ForceClose();
            };
        }

        void WireServiceEvents()
        {
            spotify.ClockUpdated += Draw;
            spotify.StatusChanged += msg => { if (!localAudio.IsActive) window.SetPlaybackStatus(msg); };
            spotify.BecameIdle += msg => { if (!localAudio.IsActive) SetIdle(msg); };

            spotify.TrackChanged += (artist, title, album, length) =>
            {
                if (localAudio.IsActive) return;
                CancelPendingLyrics();
                ClearInSessionManual();
                lastOnlineAlternatives.Clear();
                lastLyricsErrorDetail = "";
                paletteGeneration++;
                activeTrack = BuildSpotifyTrackIdentity(spotify.Key, artist, title, album, length);
                transitionController.BeginTrack(activeTrack.RuntimeKey);
                activeSourceFingerprint = "";
                trackOffsetMs = 0;
                RefreshAllOffsetDisplays();

                window.SetCover(null);
                window.SetSongText(title + " · " + artist);
                window.ClearNotification();
                window.SetLyricsStatus(LyricsStatusKind.Loading, "Şarkı algılandı · " + title, RecoveryAction.None);
                // Immediately clear prior track's lyrics & audio envelope before loading new track's lyrics
                SetLyricDocument(new LyricDocument());
                audioService.Reset();
                lightingEngine.Reset();
                overlay.ResetMonitorEngines();
                window.ResetLyricsEnvelope();
                if (theater != null) theater.ResetLyricsEnvelope();
                ApplyCustomStoryForCurrentTrack();
                UpdateSpotifyScene(spotify.Key);
                RestorePaletteIfCoverMissing(paletteGeneration);
                ReloadSpotifyLyrics();
                Draw();
            };

            spotify.DurationResolved += resolvedLen =>
            {
                if (localAudio.IsActive || closing || activeTrack == null || string.IsNullOrEmpty(spotify.Key)) return;
                if (activeTrack.DurationSeconds <= 1.0 && resolvedLen > 5.0)
                {
                    activeTrack = BuildSpotifyTrackIdentity(spotify.Key, spotify.Artist, spotify.Title, spotify.Album, resolvedLen);
                    trackOffsetMs = string.IsNullOrEmpty(activeSourceFingerprint)
                        ? 0
                        : cacheStore.GetTrackOffsetMs(activeTrack, activeSourceFingerprint);
                    RefreshAllOffsetDisplays();
                    if (!HasInSessionManualFor(activeTrack)) ReloadSpotifyLyrics();
                }
            };

            spotify.CoverLoaded += (bmp, generation, key) =>
            {
                if (localAudio.IsActive || closing) return;
                if (generation != spotify.SessionGeneration || activeTrack == null || activeTrack.RuntimeKey != key) return;
                if (!transitionController.TryCommitCover(transitionController.CurrentGeneration, key)) return;
                window.SetCover(bmp);
                StartAsyncAlbumPaletteExtraction(bmp, lighting.MonochromeComplementary);
                Draw();
            };

            localAudio.PlaybackFailed += delegate
            {
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Error, Category = NotificationCategory.Playback, Message = "Ses dosyası oynatılamadı. Başka bir dosya seçebilirsin." });
                Draw();
            };
        }

        internal static TrackIdentity BuildSpotifyTrackIdentity(string runtimeKey, string artist, string title, string album, double length)
        {
            return new TrackIdentity
            {
                SpotifyTrackId = "", // Not exposed by SMTC in current integration; never fabricate.
                Artist = artist ?? "",
                Title = title ?? "",
                Album = album ?? "",
                DurationSeconds = length > 0 ? length : 0,
                VersionTag = LyricsMatchScorer.FormatVersionTags(title),
                RuntimeKey = runtimeKey ?? ""
            };
        }

        static TrackIdentity BuildLocalTrackIdentity(string path, bool demoFile)
        {
            long len = 0;
            long ticks = 0;
            try
            {
                var fi = new FileInfo(path);
                if (fi.Exists)
                {
                    len = fi.Length;
                    ticks = fi.LastWriteTimeUtc.Ticks;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            string title = demoFile ? "Kıyıda" : Path.GetFileNameWithoutExtension(path);
            return new TrackIdentity
            {
                Artist = demoFile ? "Ahenk" : "",
                Title = title ?? "",
                LocalFilePath = path ?? "",
                LocalFileLength = len,
                LocalFileLastWriteTicks = ticks,
                RuntimeKey = "local:" + (path ?? "")
            };
        }

        void OnCompositionRendering(object sender, EventArgs e)
        {
            if (closing) return;
            double elapsedMs = fpsGateClock.Elapsed.TotalMilliseconds;
            fpsGateClock.Restart();

            if (panoramaClock == null && !qualityController.ShouldRenderFrame(elapsedMs, lighting.FpsLimit))
                return;

            renderCostClock.Restart();
            Draw();
            renderCostClock.Stop();

            double uiMs = renderCostClock.Elapsed.TotalMilliseconds;
            if (multiDisplay.IsActive)
            {
                if (!panoramaStats.IsRunning) panoramaStats.Start();
                else submittedFrames++;
                double seconds = panoramaStats.Elapsed.TotalSeconds;
                if (seconds >= 1)
                {
                    window.SetPanoramaStats(string.Format("Panorama   ·   {0:F1} kare/sn   ·   WPF hızlandırma {1}/{2} ekran",
                        submittedFrames / seconds, multiDisplay.CompositorCount, multiDisplay.OpenWindowCount));
                    panoramaStats.Restart();
                    submittedFrames = 0;
                }
            }
            double rasterMs = overlay.ConsumeRenderCpuMs() + window.ConsumeRenderCpuMs()
                + multiDisplay.ConsumeRenderCpuMs() + stageRasterAccumMs;
            stageRasterAccumMs = 0;
            qualityController.RecordStageBreakdown(uiMs, rasterMs);

            string nextTier = qualityController.RecordFrame(
                uiMs + rasterMs,
                elapsedMs,
                lighting.FpsLimit,
                lighting.QualityTier);

            if (!string.Equals(nextTier, effectiveAutoQuality, StringComparison.Ordinal))
            {
                effectiveAutoQuality = nextTier;
                ApplyEffectiveQualityTier();
            }
        }

        void ApplyEffectiveQualityTier()
        {
            string tier = string.Equals(lighting.QualityTier, "Auto", StringComparison.OrdinalIgnoreCase)
                ? effectiveAutoQuality
                : LightSettings.NormalizeQualityTier(lighting.QualityTier);

            window.SetPreviewQualityTier(tier);
            multiDisplay.SetQualityTier(tier);
            if (theater != null) theater.SetQualityTier(tier);
            overlay.SetQualityTier(tier, lighting);
            window.SetEffectiveQualityBadge("Etkin kalite: " + tier + (lighting.QualityTier == "Auto" ? " (Otomatik)" : ""));
        }

        void StartAsyncAlbumPaletteExtraction(BitmapSource bmp, bool monoComplement)
        {
            long reqGen = ++paletteGeneration;
            long trGen = transitionController.CurrentGeneration;
            string trKey = activeTrack != null ? activeTrack.RuntimeKey : "";
            int w, h;
            byte[] pixels = CoverPalette.ExtractPixelsForBackground(bmp, out w, out h);
            if (pixels == null)
            {
                if (!transitionController.TryCommitPalette(trGen, trKey)) return;
                currentAlbumPalette = CoverPalette.BuildFallbackPalette();
                albumColor = currentAlbumPalette.Primary;
                albumSecond = currentAlbumPalette.Secondary;
                ApplyPalette(false);
                return;
            }

            Task.Run(delegate
            {
                AlbumPalette extracted = CoverPalette.ExtractPalette(pixels, w, h, monoComplement);
                window.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (closing || reqGen != paletteGeneration) return;
                    if (!transitionController.TryCommitPalette(trGen, trKey)) return;
                    currentAlbumPalette = extracted;
                    albumColor = extracted.Primary;
                    albumSecond = extracted.Secondary;
                    ApplyPalette(false);
                    Draw();
                }));
            });
        }

        void WirePresetEvents()
        {
            window.PresetSelectedRequested += id =>
            {
                var p = presetStore.FindById(id);
                if (p == null) return;
                presetStore.PushUndo(lighting);
                lighting.SpotifyMode = null;
                PresetStore.ApplyTo(p, lighting);
                lightingEngine.Reset();
                overlay.ResetMonitorEngines();
                window.RefreshLightingUi(lighting, presetStore.GetAll());
                ApplyEffectiveQualityTier();
                ApplyPalette(false);
                ApplyShape();
                ScheduleLightingSave();
                Draw();
            };
            window.PresetSaveCurrentRequested += delegate
            {
                if (presetStore.UpdateFromSettings(lighting.ActivePresetId, lighting))
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Theme, Message = "Seçili kullanıcı teması güncellendi." });
                else
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Theme, Message = "Yerleşik temalar üzerine yazılamaz; 'Yeni' veya 'Çoğalt' kullanabilirsin." });
            };
            window.PresetCreateRequested += name =>
            {
                var created = presetStore.CreateFromSettings(name, lighting);
                lighting.ActivePresetId = created.Id;
                window.RefreshPresets(presetStore.GetAll(), lighting.ActivePresetId);
                ScheduleLightingSave();
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Theme, Message = "Yeni tema kaydedildi: " + created.Name });
            };
            window.PresetDuplicateRequested += name =>
            {
                var dup = presetStore.Duplicate(lighting.ActivePresetId, name);
                if (dup == null) return;
                lighting.ActivePresetId = dup.Id;
                window.RefreshPresets(presetStore.GetAll(), lighting.ActivePresetId);
                ScheduleLightingSave();
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Theme, Message = "Tema kopyalandı: " + dup.Name });
            };
            window.PresetRenameRequested += name =>
            {
                if (presetStore.Rename(lighting.ActivePresetId, name))
                {
                    window.RefreshPresets(presetStore.GetAll(), lighting.ActivePresetId);
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Theme, Message = "Tema yeniden adlandırıldı." });
                }
                else
                {
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Theme, Message = "Yalnızca kullanıcı temaları yeniden adlandırılabilir." });
                }
            };
            window.PresetDeleteRequested += delegate
            {
                if (presetStore.Delete(lighting.ActivePresetId))
                {
                    lighting.ActivePresetId = "ahenk-signature";
                    window.RefreshPresets(presetStore.GetAll(), lighting.ActivePresetId);
                    ScheduleLightingSave();
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Theme, Message = "Kullanıcı teması silindi." });
                }
                else
                {
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Theme, Message = "Yerleşik temalar silinemez." });
                }
            };
            window.PresetFavoriteToggleRequested += delegate
            {
                presetStore.ToggleFavorite(lighting.ActivePresetId);
                window.RefreshPresets(presetStore.GetAll(), lighting.ActivePresetId);
            };
            window.PresetFavoriteByIdRequested += id =>
            {
                presetStore.ToggleFavorite(id);
                window.RefreshPresets(presetStore.GetAll(), lighting.ActivePresetId);
            };
            window.PresetExportRequested += delegate
            {
                var p = presetStore.FindById(lighting.ActivePresetId);
                if (p == null) return;
                var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Ahenk Tema JSON (*.json)|*.json", FileName = p.Name + ".json" };
                if (dlg.ShowDialog() != true) return;
                try
                {
                    File.WriteAllText(dlg.FileName, PresetStore.ExportJson(p));
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Theme, Message = "Tema dışa aktarıldı." });
                }
                catch (IOException ex) { window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Error, Category = NotificationCategory.Theme, Message = "Tema dışa aktarılamadı.", Detail = ex.Message }); }
                catch (UnauthorizedAccessException ex) { window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Error, Category = NotificationCategory.Theme, Message = "Dosya yazma izni yok.", Detail = ex.Message }); }
            };
            window.PresetImportRequested += delegate
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Ahenk Tema JSON (*.json)|*.json" };
                if (dlg.ShowDialog() != true) return;
                try
                {
                    string json = File.ReadAllText(dlg.FileName);
                    LightingPreset imp;
                    string err;
                    if (!presetStore.TryImportJson(json, out imp, out err))
                    {
                        window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Theme, Message = "Tema içe aktarılamadı: " + err });
                        return;
                    }
                    presetStore.PushUndo(lighting);
                    PresetStore.ApplyTo(imp, lighting);
                    window.RefreshLightingUi(lighting, presetStore.GetAll());
                    ApplyEffectiveQualityTier();
                    ApplyPalette(false);
                    ApplyShape();
                    ScheduleLightingSave();
                    Draw();
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Theme, Message = "Tema içe aktarıldı: " + imp.Name });
                }
                catch (IOException ex) { window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Error, Category = NotificationCategory.Theme, Message = "Tema dosyası okunamadı.", Detail = ex.Message }); }
                catch (UnauthorizedAccessException ex) { window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Error, Category = NotificationCategory.Theme, Message = "Tema dosyasına erişim yok.", Detail = ex.Message }); }
            };
            window.PresetUndoRequested += delegate
            {
                if (!presetStore.TryUndo(lighting))
                {
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Info, Category = NotificationCategory.Theme, Message = "Geri alınacak değişiklik yok." });
                    return;
                }
                window.RefreshLightingUi(lighting, presetStore.GetAll());
                ApplyEffectiveQualityTier();
                ApplyPalette(false);
                ApplyShape();
                ScheduleLightingSave();
                Draw();
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Info, Category = NotificationCategory.Theme, Message = "Tema değişikliği geri alındı." });
            };
            window.PresetResetDefaultsRequested += delegate
            {
                presetStore.ResetBuiltInDefaults(lighting);
                window.RefreshLightingUi(lighting, presetStore.GetAll());
                ApplyEffectiveQualityTier();
                ApplyPalette(false);
                ApplyShape();
                ScheduleLightingSave();
                Draw();
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Info, Category = NotificationCategory.Theme, Message = "Varsayılan aydınlatma temasına dönüldü." });
            };
        }

        PanoramaClock panoramaClock;
        bool clockUnavailable;
        void UpdateRenderingSubscription(bool continuous)
        {
            if (closing) continuous = false;
            if ((!continuous || !multiDisplay.IsActive) && panoramaStats.IsRunning)
            {
                panoramaStats.Reset();
                submittedFrames = 0;
                window.SetPanoramaStats("");
            }
            bool useClock = continuous && multiDisplay.IsActive && lighting.FpsLimit == 60 && !clockUnavailable;
            if (useClock && panoramaClock == null)
            {
                panoramaClock = PanoramaClock.Start(window.Dispatcher, delegate { OnCompositionRendering(null, EventArgs.Empty); });
                clockUnavailable = panoramaClock == null;
            }
            else if (!useClock && panoramaClock != null)
            {
                panoramaClock.Dispose();
                panoramaClock = null;
            }
            if (panoramaClock != null) continuous = false;
            if (continuous && !renderingHooked)
            {
                CompositionTarget.Rendering += OnCompositionRendering;
                renderingHooked = true;
            }
            else if (!continuous && renderingHooked)
            {
                CompositionTarget.Rendering -= OnCompositionRendering;
                renderingHooked = false;
            }
        }

        async void RestorePaletteIfCoverMissing(long generation)
        {
            await Task.Delay(650);
            if (closing || generation != paletteGeneration || window.CurrentCover != null) return;
            currentAlbumPalette = CoverPalette.ForMissingCover(spotify.Key);
            albumColor = currentAlbumPalette.Primary;
            albumSecond = currentAlbumPalette.Secondary;
            ApplyPalette(false);
            Draw();
        }

        void UpdateSpotifyScene(string key)
        {
            lighting.SelectSpotifyScene(key);
            currentStyle = LyricFrameContext.ParseStyle(lighting.EffectiveStyle);
            window.RefreshLightingUi(lighting, null);
            if (theater != null) theater.SetStyle(currentStyle);
        }

        void SetLyricStyle(LyricStyleId style, bool persist)
        {
            currentStyle = style;
            window.SetActiveStyle(style);
            if (theater != null) theater.SetStyle(style);
            if (persist)
            {
                lighting.SpotifyStyle = null;
                lighting.LyricStyle = LyricFrameContext.StyleKey(style);
                ScheduleLightingSave();
            }
            Draw();
        }

        void DisplayChanged(object sender, EventArgs args)
        {
            window.Dispatcher.BeginInvoke(new Action(delegate
            {
                if (closing) return;
                window.RefreshDisplays(lighting.Display, lighting.StageDisplay);
                RelocateStage(lighting.StageDisplay);
                multiDisplay.HandleDisplaySettingsChanged(lighting);
                window.RefreshDisplayTopology(multiDisplay.CurrentTopology, multiDisplay.IsActive, lighting);
                if (!multiDisplay.IsActive)
                    overlay.Configure(lighting, activeStageDevice);
                Draw();
            }));
        }

        void StartPanorama(bool ambient = false)
        {
            automaticAmbient = false;
            multiDisplay.RebuildTopology(lighting);
            if (multiDisplay.CurrentTopology.ActiveViewports.Count == 0)
            {
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Display, Message = "Panorama için bağlı bir ekran seç." });
                return;
            }
            if (theater != null)
            {
                theater.Close();
                theater = null;
                activeStageDevice = null;
            }
            multiDisplay.Start(lighting, ambient);
            multiDisplay.SetCustomStory(activeCustomStory);
            if (multiDisplay.IsActive)
                overlay.Hide();
            window.RefreshDisplayTopology(multiDisplay.CurrentTopology, multiDisplay.IsActive, lighting);
            ApplyEffectiveQualityTier();
            ApplyPalette(true);
            Draw();
        }

        void StopPanorama()
        {
            if (!multiDisplay.IsActive) return;
            multiDisplay.Stop();
            OnPanoramaClosed();
        }

        void OnPanoramaClosed()
        {
            automaticAmbient = false;
            window.RefreshDisplayTopology(multiDisplay.CurrentTopology, multiDisplay.IsActive, lighting);
            if (!closing)
            {
                overlay.Configure(lighting, activeStageDevice);
                overlay.Show();
                Draw();
            }
        }

        void ApplyScene(string sceneId)
        {
            var sc = sceneStore.FindById(sceneId);
            if (sc == null) return;
            sceneStore.CapturePreThemeSnapshot(lighting);
            lighting.SelectSpotifyScene(null);
            SceneStore.ApplyScene(sc, lighting, presetStore);
            currentStyle = LyricFrameContext.ParseStyle(lighting.LyricStyle);
            window.SetActiveStyle(currentStyle);
            if (theater != null) theater.SetStyle(currentStyle);
            // Keep the current envelope and palette as the starting point of the transition.
            multiDisplay.RebuildTopology(lighting);
            window.RefreshLightingUi(lighting, presetStore.GetAll());
            window.RefreshScenes(sceneStore.GetAll(), lighting.ActiveSceneId);
            window.SetRestorePreviousThemeEnabled(sceneStore.CanRestorePreviousTheme);
            window.RefreshDisplayTopology(multiDisplay.CurrentTopology, multiDisplay.IsActive, lighting);
            ApplyPalette(false);
            ApplyShape();
            ApplyEffectiveQualityTier();
            ScheduleLightingSave();
            Draw();
        }

        void RestorePreviousTheme()
        {
            if (!sceneStore.RestorePreviousTheme(lighting, presetStore)) return;
            currentStyle = LyricFrameContext.ParseStyle(lighting.LyricStyle);
            window.SetActiveStyle(currentStyle);
            if (theater != null) theater.SetStyle(currentStyle);
            multiDisplay.RebuildTopology(lighting);
            window.RefreshLightingUi(lighting, presetStore.GetAll());
            window.RefreshScenes(sceneStore.GetAll(), lighting.ActiveSceneId);
            window.SetRestorePreviousThemeEnabled(sceneStore.CanRestorePreviousTheme);
            window.RefreshDisplayTopology(multiDisplay.CurrentTopology, multiDisplay.IsActive, lighting);
            ApplyPalette(false);
            ApplyShape();
            ApplyEffectiveQualityTier();
            ScheduleLightingSave();
            Draw();
        }

        void SaveCustomScene(string name, string desc)
        {
            var saved = sceneStore.SaveCustomScene(name, desc, lighting);
            if (saved != null) lighting.ActiveSceneId = saved.Id;
            window.RefreshScenes(sceneStore.GetAll(), lighting.ActiveSceneId);
            ScheduleLightingSave();
        }

        void DeleteCustomScene(string id)
        {
            sceneStore.DeleteCustomScene(id);
            if (string.Equals(lighting.ActiveSceneId, id, StringComparison.OrdinalIgnoreCase))
                lighting.ActiveSceneId = "";
            window.SetSceneUndoEnabled(sceneStore.CanUndoDelete);
            window.RefreshScenes(sceneStore.GetAll(), lighting.ActiveSceneId);
            ScheduleLightingSave();
        }

        void DuplicateCustomScene(string id)
        {
            var copy = sceneStore.DuplicateScene(id);
            if (copy != null)
            {
                lighting.ActiveSceneId = copy.Id;
                window.RefreshScenes(sceneStore.GetAll(), lighting.ActiveSceneId);
                ScheduleLightingSave();
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.System, Message = "Sahne kopyalandı: " + copy.Name });
            }
        }

        void RenameCustomScene(string id, string newName)
        {
            string target = string.IsNullOrWhiteSpace(newName) ? "Özel Sahne (" + DateTime.Now.ToString("HH:mm") + ")" : newName;
            if (sceneStore.RenameCustomScene(id, target, null))
            {
                window.RefreshScenes(sceneStore.GetAll(), lighting.ActiveSceneId);
                ScheduleLightingSave();
            }
        }

        void UndoDeleteCustomScene()
        {
            var restored = sceneStore.UndoLastDelete();
            window.SetSceneUndoEnabled(sceneStore.CanUndoDelete);
            if (restored != null)
            {
                window.RefreshScenes(sceneStore.GetAll(), lighting.ActiveSceneId);
                ScheduleLightingSave();
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.System, Message = "Silinen sahne geri alındı: " + restored.Name });
            }
        }

        void ExportCustomScene(string id)
        {
            string json = sceneStore.ExportSceneJson(id);
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                Clipboard.SetText(json);
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.System, Message = "Sahne JSON verisi panoya kopyalandı." });
            }
            catch (Exception) { }
        }

        void ImportCustomScene(string json)
        {
            var imported = sceneStore.ImportSceneJson(json);
            if (imported != null)
            {
                lighting.ActiveSceneId = imported.Id;
                window.RefreshScenes(sceneStore.GetAll(), lighting.ActiveSceneId);
                ScheduleLightingSave();
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.System, Message = "Sahne içe aktarıldı: " + imported.Name });
            }
            else
            {
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.System, Message = "Geçerli sahne JSON verisi panoda bulunamadı." });
            }
        }

        void ToggleMiniPlayer()
        {
            if (miniPlayer == null)
            {
                miniPlayer = new MiniPlayerWindow();
                miniPlayer.TogglePlaybackRequested += TogglePlayback;
                miniPlayer.PreviousRequested += async delegate { if (!localAudio.IsActive) await spotify.SendPlaybackAsync("previous"); };
                miniPlayer.NextRequested += async delegate { if (!localAudio.IsActive) await spotify.SendPlaybackAsync("next"); };
                miniPlayer.OpenWordsStageRequested += delegate { OpenStage(true); };
                miniPlayer.ToggleLightingRequested += delegate
                {
                    lighting.LightsEnabled = !lighting.LightsEnabled;
                    window.RefreshLightingUi(lighting, null);
                    ScheduleLightingSave();
                    Draw();
                };
                miniPlayer.ReturnToMainRequested += delegate { window.Show(); window.Activate(); };
                miniPlayer.LayoutChanged += layoutName => { lighting.MiniPlayerLayout = layoutName; ScheduleLightingSave(); };
            }

            if (miniPlayer.IsVisible)
            {
                miniPlayer.Hide();
            }
            else
            {
                miniPlayer.SetLayout(lighting.MiniPlayerLayout);
                miniPlayer.Topmost = lighting.MiniPlayerTopmost;
                miniPlayer.Show();
                miniPlayer.Activate();
                Draw();
            }
        }

        void ToggleTrayFlyout()
        {
            if (trayFlyout == null)
            {
                trayFlyout = new TrayFlyoutWindow();
                trayFlyout.TogglePlaybackRequested += TogglePlayback;
                trayFlyout.PreviousRequested += async delegate { if (!localAudio.IsActive) await spotify.SendPlaybackAsync("previous"); };
                trayFlyout.NextRequested += async delegate { if (!localAudio.IsActive) await spotify.SendPlaybackAsync("next"); };
                trayFlyout.QuickSettingsEdited += delegate
                {
                    // TrayFlyoutWindow now mutates bound lighting fields granularly without overwriting unrelated ColorMode.
                    window.RefreshLightingUi(lighting, null);
                    ApplyShape();
                    ApplyPalette(false);
                    ScheduleLightingSave();
                    Draw();
                };
                trayFlyout.LyricStyleChanged += style => { SetLyricStyle(style, true); };
                trayFlyout.OffsetAdjustRequested += delta =>
                {
                    string message;
                    var res = TryApplyTrayTrackOffset(cacheStore, activeTrack, activeSourceFingerprint, trayFlyout.BoundTrackKey, ref trackOffsetMs, delta, out message);
                    if (res == TrayOffsetResult.Rejected)
                    {
                        if (!string.IsNullOrEmpty(message))
                            window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = message });
                        return;
                    }
                    if (res == TrayOffsetResult.AppliedSessionOnly && !string.IsNullOrEmpty(message))
                        window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = message });
                    ClearTaps("");
                    RefreshAllOffsetDisplays();
                    Draw();
                };
                trayFlyout.OffsetResetRequested += delegate
                {
                    string message;
                    var res = TryResetTrayTrackOffset(cacheStore, activeTrack, activeSourceFingerprint, trayFlyout.BoundTrackKey, ref trackOffsetMs, out message);
                    if (res == TrayOffsetResult.Rejected)
                    {
                        if (!string.IsNullOrEmpty(message))
                            window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = message });
                        return;
                    }
                    if (res == TrayOffsetResult.AppliedSessionOnly && !string.IsNullOrEmpty(message))
                        window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = message });
                    ClearTaps("");
                    RefreshAllOffsetDisplays();
                    Draw();
                };
                trayFlyout.AutoMatchLyricsRequested += delegate { ReloadSpotifyLyrics(true); };
                trayFlyout.OpenLyricsStageRequested += delegate { OpenStage(true); };
                trayFlyout.DisplayRoleChanged += (devId, role) =>
                {
                    multiDisplay.RebuildTopology(lighting);
                    window.RefreshDisplayTopology(multiDisplay.CurrentTopology, multiDisplay.IsActive, lighting);
                    ApplyEffectiveQualityTier();
                    ScheduleLightingSave();
                    Draw();
                };
                trayFlyout.DisplayQuickActionRequested += act =>
                {
                    if (act == "all" || act == "primary")
                    {
                        lighting.Display = act;
                        overlay.Configure(lighting, activeStageDevice);
                        window.RefreshDisplays(lighting.Display, lighting.StageDisplay);
                        ScheduleLightingSave();
                        Draw();
                    }
                    else if (act == "panorama") StartPanorama(false);
                    else if (act == "dual")
                    {
                        lighting.MultiDisplayMode = "DualPerspective";
                        StartPanorama(false);
                    }
                    else if (act == "ambient") StartPanorama(true);
                    else if (act == "stop") { StopPanorama(); }
                };
                trayFlyout.DisplayQuickSelected += tag =>
                {
                    lighting.Display = tag;
                    overlay.Configure(lighting, activeStageDevice);
                    window.RefreshDisplays(lighting.Display, lighting.StageDisplay);
                    ScheduleLightingSave();
                    Draw();
                };
                trayFlyout.StartPanoramaRequested += delegate { StartPanorama(); };
                trayFlyout.OpenMainRequested += delegate { window.Show(); window.Activate(); };
                trayFlyout.ExitRequested += delegate { closing = true; window.ForceClose(); };
            }

            if (trayFlyout.IsVisible)
            {
                trayFlyout.Hide();
            }
            else
            {
                // Apply real state & layout BEFORE positioning so expanded height never clips off-screen.
                var displays = multiDisplay.CurrentTopology != null && multiDisplay.CurrentTopology.AllDisplays != null
                    ? multiDisplay.CurrentTopology.AllDisplays
                    : DisplayTopology.EnumerateLive();
                trayFlyout.SyncState(reusableSnapshot, lighting, displays);
                RefreshAllOffsetDisplays();
                trayFlyout.Show();
                trayFlyout.UpdateLayout();
                trayFlyout.PositionNearCursor();
                trayFlyout.Activate();
            }
        }

        void UpdateOverlaySelfAvoidance()
        {
            if (window == null || overlay == null) return;
            if (!window.IsActive || !window.IsVisible || window.WindowState == WindowState.Minimized)
            {
                overlay.SetStudioForegroundDisplay(null);
                return;
            }
            try
            {
                var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    var scr = System.Windows.Forms.Screen.FromHandle(hwnd);
                    overlay.SetStudioForegroundDisplay(scr != null ? scr.DeviceName : null);
                    return;
                }
            }
            catch (Exception) { }
            overlay.SetStudioForegroundDisplay(null);
        }

        void RelocateStage(string stageSelection)
        {
            if (theater == null) return;
            var targetScreen = DisplaysManager.ResolveStageScreen(stageSelection);
            if (targetScreen != null)
            {
                theater.Place(targetScreen.Bounds);
                activeStageDevice = targetScreen.DeviceName;
            }
            else
            {
                activeStageDevice = null;
            }
            overlay.Configure(lighting, activeStageDevice);
        }

        void SetIdle(string message)
        {
            if (lighting.SpotifyMode != null || lighting.SpotifyStyle != null) UpdateSpotifyScene(null);
            paletteGeneration++;
            CancelPendingLyrics();
            ClearInSessionManual();
            activeTrack = new TrackIdentity();
            transitionController.ResetToIdle();
            trackOffsetMs = 0;
            RefreshAllOffsetDisplays();
            window.SetCover(null);
            lyricsRevision++;
            lastOnlineAlternatives.Clear();
            lastLyricsErrorDetail = "";
            SetLyricDocument(new LyricDocument());
            window.ResetLyricsEnvelope();
            if (theater != null) theater.ResetLyricsEnvelope();
            overlay.ResetMonitorEngines();
            ApplyCustomStoryForCurrentTrack();
            window.SetSongText("Spotify bekleniyor");
            window.ClearNotification();
            window.SetLyricsStatus(LyricsStatusKind.Idle, message, RecoveryAction.None);
            Draw();
        }

        void ClearInSessionManual()
        {
            sessionManualTrackKey = "";
            sessionManualRawContent = "";
            sessionManualUnsaved = false;
            window.SetUnsavedManualRecovery(false);
        }

        void ToggleDemo()
        {
            if (localAudio.IsActive) ReturnToSpotify();
            else StartLocalFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Demo.wav"), true);
        }

        void ChooseAudio()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Ses dosyası|*.mp3;*.wav;*.m4a;*.wma;*.aac" };
            if (dialog.ShowDialog() == true)
                StartLocalFile(dialog.FileName, false);
        }

        void StartLocalFile(string path, bool demoFile)
        {
            var localTrack = BuildLocalTrackIdentity(path, demoFile);
            var loadedDoc = new LyricDocument();
            string note = null;
            LyricsStatusKind localErrKind = LyricsStatusKind.Idle;
            try
            {
                if (!File.Exists(path))
                {
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Error, Category = NotificationCategory.Playback, Message = "Ses dosyası bulunamadı." });
                    return;
                }

                // Prefer manual cached override for this local file if user imported one earlier.
                LyricDocument cachedManual;
                if (cacheStore.TryLoad(localTrack, out cachedManual) && cachedManual.CacheKind == LyricCacheKind.Manual)
                {
                    loadedDoc = cachedManual;
                }
                else
                {
                    string sidecar = Path.ChangeExtension(path, ".lrc");
                    if (File.Exists(sidecar))
                        loadedDoc = LrcParser.ParseDocument(File.ReadAllText(sidecar), demoFile ? "Demo LRC" : "Yerel LRC", LyricCacheKind.Local);
                }
            }
            catch (IOException) { note = "Söz dosyası okunamadı."; localErrKind = LyricsStatusKind.InvalidFile; }
            catch (UnauthorizedAccessException) { note = "Söz dosyasına erişim yok."; localErrKind = LyricsStatusKind.PermissionDenied; }

            CancelPendingLyrics();
            ClearInSessionManual();
            paletteGeneration++;
            spotify.Reset();
            UpdateSpotifyScene(null);
            lyricsRevision++;

            activeTrack = localTrack;
            transitionController.BeginTrack(activeTrack.RuntimeKey);
            activeSourceFingerprint = "";
            trackOffsetMs = 0;
            RefreshAllOffsetDisplays();

            var coverImage = localAudio.Open(path, demoFile);
            window.SetCover(coverImage);
            window.ClearNotification();
            SetLyricDocument(loadedDoc);
            window.SetSongText(demoFile ? "Kıyıda" : Path.GetFileNameWithoutExtension(path));
            window.SetDemoButtonText("Spotify’a dön");
            if (note != null)
                window.SetLyricsStatus(localErrKind, note, RecoveryAction.SelectLrc);
            else
                ApplyTypedDocumentStatus(loadedDoc, true, activeEstimatedWords);

            audioService.Reset();
            lightingEngine.Reset();
            overlay.ResetMonitorEngines();
            window.ResetLyricsEnvelope();
            ApplyCustomStoryForCurrentTrack();
            if (theater != null) theater.ResetLyricsEnvelope();
            if (coverImage is BitmapSource)
            {
                StartAsyncAlbumPaletteExtraction((BitmapSource)coverImage, lighting.MonochromeComplementary);
            }
            else
            {
                currentAlbumPalette = CoverPalette.BuildFallbackPalette();
                albumColor = Colors.Turquoise;
                albumSecond = Colors.MediumPurple;
                ApplyPalette(false);
            }
            Draw();
        }

        void ReturnToSpotify()
        {
            localAudio.Close();
            window.SetDemoButtonText("Demoyu aç");
            SetIdle("Spotify aranıyor…");
            spotify.Poll();
        }

        async void TogglePlayback()
        {
            if (localAudio.IsActive)
            {
                localAudio.TogglePlayback();
                Draw();
                return;
            }
            if (spotify.HasSession && spotify.CanToggle)
                await spotify.SendPlaybackAsync(spotify.IsPlaying ? "pause" : "play");
        }

        [StructLayout(LayoutKind.Sequential)]
        struct LastInput
        {
            public uint Size;
            public uint Tick;
        }

        [DllImport("user32.dll")]
        static extern bool GetLastInputInfo(ref LastInput input);

        [DllImport("user32.dll")]
        static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);

        [DllImport("user32.dll")]
        static extern bool CloseDesktop(IntPtr desktop);

        bool automaticAmbient;
        uint? lastAmbientInput;
        long ambientMinute;

        static bool CanReadInputDesktop()
        {
            // Read-only probe. Never switch desktops or change Windows lock policy.
            IntPtr desktop = OpenInputDesktop(0, false, 1);
            if (desktop == IntPtr.Zero) return false;
            CloseDesktop(desktop);
            return true;
        }

        void UpdateAmbientIdle()
        {
            bool playing = localAudio.IsActive ? !localAudio.IsPaused : spotify.IsPlaying;
            bool ambient = (theater != null && theater.PresentationMode == FullscreenPresentationMode.AmbientScreensaver)
                || (multiDisplay.IsActive && multiDisplay.IsAmbient);
            if (!ambient) automaticAmbient = false;
            if (ambient && !playing && !automaticAmbient)
            {
                long minute = DateTime.Now.Ticks / TimeSpan.TicksPerMinute;
                if (ambientMinute != minute) { ambientMinute = minute; Draw(); }
            }
            int minutes = lighting.AmbientIdleMinutes;
            if (!automaticAmbient && (minutes <= 0 || !playing || theater != null || multiDisplay.IsActive)) return;
            var input = new LastInput { Size = (uint)Marshal.SizeOf(typeof(LastInput)) };
            bool idle = minutes > 0 && playing && GetLastInputInfo(ref input)
                && unchecked((uint)Environment.TickCount - input.Tick) >= minutes * 60000L;
            if (automaticAmbient)
            {
                if (idle && lastAmbientInput == input.Tick && CanReadInputDesktop()) return;
                automaticAmbient = false;
                if (theater != null) theater.Close();
                else if (multiDisplay.IsActive && multiDisplay.IsAmbient) StopPanorama();
                return;
            }
            if (!idle || lastAmbientInput == input.Tick || !CanReadInputDesktop()) return;
            lastAmbientInput = input.Tick;
            OpenFullscreenMode(FullscreenPresentationMode.AmbientScreensaver);
            automaticAmbient = (theater != null && theater.PresentationMode == FullscreenPresentationMode.AmbientScreensaver)
                || (multiDisplay.IsActive && multiDisplay.IsAmbient);
        }

        void OpenFullscreenMode(FullscreenPresentationMode mode)
        {
            bool ambient = mode == FullscreenPresentationMode.AmbientScreensaver;
            if ((ambient || mode == FullscreenPresentationMode.PanoramaImmersion) && multiDisplay != null && lighting.SelectedDisplayIds != null && lighting.SelectedDisplayIds.Count >= 2)
            {
                StartPanorama(ambient);
                return;
            }
            OpenStage(mode != FullscreenPresentationMode.AlbumGallery, ambient && lighting.SelectedDisplayIds != null &&
                lighting.SelectedDisplayIds.Count == 1 ? lighting.SelectedDisplayIds[0] : null, mode);
        }

        void OpenStage(bool words, string selectedDevice = null, FullscreenPresentationMode? requestedMode = null)
        {
            automaticAmbient = false;
            if (multiDisplay.IsActive)
                multiDisplay.Stop();
            var targetScreen = DisplaysManager.ResolveStageScreen(selectedDevice ?? lighting.StageDisplay);
            if (theater != null)
            {
                if (targetScreen != null)
                {
                    theater.Place(targetScreen.Bounds);
                    activeStageDevice = targetScreen.DeviceName;
                    overlay.Configure(lighting, activeStageDevice);
                }
                theater.SetStyle(currentStyle);
                if (requestedMode.HasValue) theater.SetPresentationMode(requestedMode.Value);
                else theater.SelectMode(words);
                theater.Activate();
                Draw();
                return;
            }

            theater = new SessionStageWindow(window, TogglePlayback, words);
            if (requestedMode.HasValue) theater.SetPresentationMode(requestedMode.Value);
            theater.SetStyle(currentStyle);
            theater.SetCustomStory(activeCustomStory);
            theater.ModeChanged += Draw;
            theater.StyleChanged += style => { SetLyricStyle(style, true); };
            theater.GoldenConstellationRequested += ActivateGoldenConstellationScene;
            theater.RenderCpuMeasured += ms => { stageRasterAccumMs += ms; };
            if (targetScreen != null)
            {
                theater.Place(targetScreen.Bounds);
                activeStageDevice = targetScreen.DeviceName;
            }
            theater.Closed += delegate
            {
                theater = null;
                activeStageDevice = null;
                if (!closing)
                {
                    overlay.Configure(lighting, null);
                    overlay.Show();
                    Draw();
                }
            };
            ApplyShape();
            ApplyEffectiveQualityTier();
            ApplyPalette(true);
            overlay.Configure(lighting, activeStageDevice);
            theater.Show();
            Draw();
        }

        void CancelPendingLyrics()
        {
            CancelLyricsRequest(ref lyricsCts, ref lyricsRevision);
        }

        internal static void CancelLyricsRequest(ref CancellationTokenSource current, ref long revision)
        {
            // Cancel may synchronously resume the old lookup, including its finally block.
            // Detach before invoking callbacks; the lookup owns and disposes its own source.
            var pending = current;
            if (pending == null) return;
            current = null;
            revision++;
            pending.Cancel();
        }

        void SetLyricDocument(LyricDocument doc)
        {
            ClearTaps("");
            currentLyrics = doc ?? new LyricDocument();
            documentContentRevision++;
            currentLyrics.Revision = documentContentRevision;
            activeSourceFingerprint = ResolveDocumentSourceFingerprint(currentLyrics);
            currentLyrics.SourceFingerprint = activeSourceFingerprint;
            trackOffsetMs = ResolveSourceOffsetForDocument(cacheStore, activeTrack, currentLyrics, activeSourceFingerprint);
            int pendingLegacyMs;
            if (!string.IsNullOrEmpty(activeTrack.RuntimeKey)
                && !string.IsNullOrEmpty(activeSourceFingerprint)
                && trackOffsetMs == 0
                && cacheStore.HasAmbiguousLegacyOffset(activeTrack, out pendingLegacyMs))
                window.ShowLegacyOffsetPrompt(pendingLegacyMs);
            else
                window.ShowLegacyOffsetPrompt(null);
            RefreshAllOffsetDisplays();
            RebuildActiveRenderLines();
        }

        internal static string ResolveDocumentSourceFingerprint(LyricDocument doc)
        {
            if (doc == null || !doc.HasSyncedLines) return "";
            if (!string.IsNullOrWhiteSpace(doc.SourceFingerprint))
                return doc.SourceFingerprint;
            return LyricsCacheStore.ComputeSourceFingerprint(doc);
        }

        internal static int ResolveSourceOffsetForDocument(LyricsCacheStore store, TrackIdentity track, LyricDocument doc, string sourceFingerprint)
        {
            if (store == null || track == null || string.IsNullOrEmpty(track.RuntimeKey)) return 0;
            if (doc == null || !doc.HasSyncedLines || string.IsNullOrEmpty(sourceFingerprint)) return 0;
            return store.GetTrackOffsetMs(track, sourceFingerprint);
        }

        void RebuildActiveRenderLines()
        {
            Line.BumpGlobalMutationVersion();
            if (currentLyrics == null || !currentLyrics.HasSyncedLines)
            {
                activeRenderLines = new List<Line>();
                activeTimingKind = currentLyrics != null ? currentLyrics.TimingKind : LyricTimingKind.None;
                activeEstimatedWords = false;
                return;
            }

            bool estimate = localAudio.IsActive || string.IsNullOrEmpty(spotify.Key)
                ? lighting.ExperimentalWordEstimate : lighting.SpotifyWordFlow;
            if (estimate && currentLyrics.TimingKind == LyricTimingKind.LineTimed)
            {
                activeRenderLines = WordTimingEstimator.Estimate(
                    currentLyrics.Lines,
                    reusableAudioFrame.EstimatedBpm,
                    reusableAudioFrame.BpmConfidence);
                activeTimingKind = LyricTimingKind.EstimatedWord;
                activeEstimatedWords = true;
            }
            else
            {
                activeRenderLines = currentLyrics.Lines;
                activeTimingKind = currentLyrics.TimingKind;
                activeEstimatedWords = false;
            }
        }

        internal static LyricsStatusKind ClassifyLyricsDocument(LyricDocument doc, bool isEstimated)
        {
            if (doc == null || doc.TimingKind == LyricTimingKind.None) return LyricsStatusKind.Missing;
            if (doc.TimingKind == LyricTimingKind.WordTimed) return LyricsStatusKind.Ready;
            if (doc.TimingKind == LyricTimingKind.EstimatedWord) return LyricsStatusKind.Estimated;
            if (doc.TimingKind == LyricTimingKind.LineTimed) return isEstimated ? LyricsStatusKind.Estimated : LyricsStatusKind.Ready;
            if (doc.TimingKind == LyricTimingKind.Instrumental) return LyricsStatusKind.Instrumental;
            if (doc.TimingKind == LyricTimingKind.PlainText) return LyricsStatusKind.PlainText;
            return LyricsStatusKind.Missing;
        }

        void ApplyTypedDocumentStatus(LyricDocument doc, bool isLocalSource, bool isEstimated)
        {
            if (sessionManualUnsaved)
            {
                string detail = BuildLyricsStatusMessage(doc, isLocalSource, isEstimated);
                window.SetUnsavedManualRecovery(true, detail);
                window.SetLyricsStatus(LyricsStatusKind.SaveError, "Şarkı sözleri oturumda geçerli ancak diske kaydedilemedi.", RecoveryAction.RetrySave | RecoveryAction.SelectLrc, detail);
                return;
            }
            LyricsStatusKind kind = ClassifyLyricsDocument(doc, isEstimated);
            RecoveryAction acts = kind == LyricsStatusKind.Missing || kind == LyricsStatusKind.PlainText
                ? (isLocalSource ? RecoveryAction.SelectLrc : (RecoveryAction.RetryLookup | RecoveryAction.SelectLrc))
                : RecoveryAction.None;
            window.SetLyricsStatus(kind, BuildLyricsStatusMessage(doc, isLocalSource, isEstimated), acts, lastLyricsErrorDetail);
        }

        internal static string BuildLyricsStatusMessage(LyricDocument doc, bool isLocalSource, bool isEstimated)
        {
            if (doc == null || doc.TimingKind == LyricTimingKind.None)
                return "Söz bulunamadı. LRC dosyası seçebilirsin.";

            if (doc.TimingKind == LyricTimingKind.WordTimed)
                return isLocalSource ? "Kelime senkronlu sözler hazır." : "Kelime senkronlu sözler hazır · Spotify";

            if (doc.TimingKind == LyricTimingKind.EstimatedWord)
                return "Tahmini kelime akışı · Satır senkronlu kaynaktan.";

            if (doc.TimingKind == LyricTimingKind.LineTimed)
            {
                if (isEstimated)
                    return "Tahmini kelime akışı · Satır senkronlu kaynaktan.";
                if (doc.HasPartialWordTiming)
                    return "Kısmi kelime + satır senkronlu sözler hazır.";
                return isLocalSource ? "Satır senkronlu sözler hazır." : "Satır senkronlu sözler hazır · Spotify";
            }

            if (doc.TimingKind == LyricTimingKind.Instrumental)
                return "Enstrümantal parça.";

            if (doc.TimingKind == LyricTimingKind.PlainText)
                return "Zamanlamasız söz bulundu. LRC dosyası seçebilirsin.";

            return "Şarkı sözleri bulunamadı. LRC dosyası seçebilirsin.";
        }

        void ActivateGoldenConstellationScene()
        {
            presetStore.PushUndo(lighting);
            var goldenPreset = presetStore.FindById("ahenk-golden-constellation");
            if (goldenPreset != null)
                PresetStore.ApplyTo(goldenPreset, lighting);

            lighting.LyricStyle = LyricFrameContext.StyleKey(LyricStyleId.Constellation);
            lighting.ConstellationTheme = "GoldenNight";
            lighting.WordsEnabled = true;

            SetLyricStyle(LyricStyleId.Constellation, true);
            window.RefreshLightingUi(lighting, presetStore.GetAll());
            ApplyEffectiveQualityTier();
            ApplyPalette(false);
            ApplyShape();
            ScheduleLightingSave();
            OpenStage(true);
            window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Theme, Message = "AHENK — Golden Constellation sahnesi açıldı." });
        }

        internal static LyricDocument ApplyAlternativeSelectionCore(
            TrackIdentity track,
            LyricMatchResult alt,
            LyricsCacheStore store,
            ref CancellationTokenSource pendingCts,
            ref long revision)
        {
            bool saved;
            return ApplyAlternativeSelectionCore(track, alt, store, ref pendingCts, ref revision, out saved);
        }

        internal static LyricDocument ApplyAlternativeSelectionCore(
            TrackIdentity track,
            LyricMatchResult alt,
            LyricsCacheStore store,
            ref CancellationTokenSource pendingCts,
            ref long revision,
            out bool savedToDisk)
        {
            savedToDisk = false;
            if (track == null || alt == null || alt.Candidate == null) return null;

            // Cancel any pending automatic online lookup and bump generation so stale callbacks cannot overwrite user selection.
            CancelLyricsRequest(ref pendingCts, ref revision);
            revision++;

            var doc = LyricsService.BuildDocumentFromCandidate(alt.Candidate, alt.Confidence);
            doc.ProviderName = "LRCLIB · Manuel seçim";
            doc.IsUserSelected = true;
            doc.CandidateId = ((alt.Candidate.ArtistName ?? "") + "|" + (alt.Candidate.TrackName ?? "") + "|" + (alt.Candidate.AlbumName ?? "") + "|" + Math.Round(alt.Candidate.Duration).ToString(System.Globalization.CultureInfo.InvariantCulture)).Trim();
            doc.SourceFingerprint = LyricsCacheStore.ComputeSourceFingerprint(doc);

            if (store != null && doc.HasSyncedLines && !string.IsNullOrWhiteSpace(alt.Candidate.SyncedLyrics))
            {
                var meta = new UserSelectedLyricsRecord
                {
                    TrackKey = track.StableCacheKey(),
                    Provider = doc.ProviderName,
                    CandidateId = doc.CandidateId,
                    SourceFingerprint = doc.SourceFingerprint,
                    TimingFingerprint = LyricsCacheStore.ComputeTimingFingerprint(doc),
                    SelectionOrigin = "ManualAlternative",
                    UserSelected = true,
                    TrackName = alt.Candidate.TrackName ?? "",
                    ArtistName = alt.Candidate.ArtistName ?? "",
                    AlbumName = alt.Candidate.AlbumName ?? ""
                };
                savedToDisk = store.SaveUserSelected(track, alt.Candidate.SyncedLyrics, meta);
            }
            return doc;
        }

        internal static bool ClearUserSelectedMatchCore(TrackIdentity track, LyricsCacheStore store)
        {
            if (track == null || store == null) return false;
            return store.ClearUserSelected(track);
        }

        internal static UserSelectionClearStatus ClearUserSelectedMatchDetailed(TrackIdentity track, LyricsCacheStore store, out string errorDetail)
        {
            errorDetail = "";
            if (track == null || store == null) return UserSelectionClearStatus.NotPresent;
            return store.ClearUserSelectedDetailed(track, out errorDetail);
        }

        void ResetToAutoMatch()
        {
            if (string.IsNullOrEmpty(activeTrack.RuntimeKey)) return;
            string errDetail;
            var status = ClearUserSelectedMatchDetailed(activeTrack, cacheStore, out errDetail);
            if (status == UserSelectionClearStatus.Failed || status == UserSelectionClearStatus.PartialFailure)
            {
                window.ShowNotification(new AppNotification
                {
                    Severity = NotificationSeverity.Error,
                    Category = NotificationCategory.Lyrics,
                    Message = status == UserSelectionClearStatus.PartialFailure
                        ? "Manuel söz tercihi yalnızca kısmen temizlenebildi; kilitli dosyayı kapatıp tekrar deneyebilirsin."
                        : "Manuel söz tercihi silinemedi; dosya kilitli veya erişim reddedildi. Tekrar deneyebilirsin.",
                    Detail = errDetail
                });
                Draw();
                return;
            }
            if (currentLyrics != null) currentLyrics.IsUserSelected = false;
            ReloadSpotifyLyrics(true);
            window.ShowNotification(new AppNotification
            {
                Severity = NotificationSeverity.Info,
                Category = NotificationCategory.Lyrics,
                Message = status == UserSelectionClearStatus.Cleared
                    ? "Manuel söz seçimi temizlendi; otomatik eşleşmeye dönüldü."
                    : "Otomatik söz eşleştirmesi yeniden başlatıldı."
            });
            Draw();
        }

        void ApplyAlternativeMatch(LyricMatchResult alt)
        {
            if (alt == null || alt.Candidate == null || string.IsNullOrEmpty(activeTrack.RuntimeKey))
                return;
            if (HasInSessionManualFor(activeTrack))
            {
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = "Bu parçada aktif manuel LRC var; alternatif eşleşme üzerine yazılmadı." });
                return;
            }

            bool savedToDisk;
            var doc = ApplyAlternativeSelectionCore(activeTrack, alt, cacheStore, ref lyricsCts, ref lyricsRevision, out savedToDisk);
            if (doc == null) return;
            SetLyricDocument(doc);
            if (savedToDisk)
            {
                window.SetLyricsStatus(ClassifyLyricsDocument(doc, activeEstimatedWords), "Alternatif eşleşme kaydedildi: " + alt.Candidate.ArtistName + " — " + alt.Candidate.TrackName, RecoveryAction.None);
            }
            else
            {
                window.SetLyricsStatus(ClassifyLyricsDocument(doc, activeEstimatedWords), "Alternatif eşleşme bu oturumda uygulandı (diske kaydedilemedi).", RecoveryAction.SelectLrc);
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = "Seçilen söz kaynağı bu oturumda uygulandı ancak diske kaydedilemedi." });
            }
            Draw();
        }

        bool HasInSessionManualFor(TrackIdentity query)
        {
            return query != null
                && !string.IsNullOrEmpty(sessionManualTrackKey)
                && string.Equals(sessionManualTrackKey, query.RuntimeKey, StringComparison.Ordinal)
                && currentLyrics != null
                && currentLyrics.CacheKind == LyricCacheKind.Manual
                && currentLyrics.HasSyncedLines;
        }

        static string BuildFallbackManualWarning(ManualCacheStatus manualState, string onlineLabel)
        {
            if (manualState == ManualCacheStatus.Invalid)
                return "Manuel LRC geçersiz; " + onlineLabel + " kullanılıyor.";
            if (manualState == ManualCacheStatus.TemporarilyUnavailable || manualState == ManualCacheStatus.AccessDenied)
                return "Manuel LRC şu an okunamadı; geçici olarak " + onlineLabel + " kullanılıyor.";
            return BuildLyricsStatusMessage(null, false, false);
        }

        internal static bool UseCachedLyrics(LyricDocument cached, bool refresh)
        {
            return cached != null && (!refresh || cached.CacheKind == LyricCacheKind.Manual || cached.IsUserSelected);
        }

        internal static bool PreserveSyncedLyrics(LyricDocument current, LyricDocument incoming)
        {
            return current != null && current.HasSyncedLines && (incoming == null || !incoming.HasSyncedLines);
        }

        internal static bool ShouldRejectAmbiguousOrLowConfidence(LyricDocument current, OnlineLyricsFetchResult fetched)
        {
            if (fetched == null) return false;
            if (fetched.IsAmbiguous) return true;
            // Empty verified no-match results carry Confidence == Rejected with TimingKind == None; let them flow to negative caching/Missing status.
            if (fetched.Confidence == LyricMatchConfidence.Rejected
                && fetched.Document != null
                && fetched.Document.TimingKind != LyricTimingKind.None)
                return true;
            return false;
        }

        internal static bool ShouldRecordNegativeCache(OnlineLyricsFetchResult fetched)
        {
            if (fetched == null || fetched.NetworkError || fetched.IsAmbiguous) return false;
            if (fetched.LastHttpStatusCode != 200 && fetched.LastHttpStatusCode != 404) return false;
            return fetched.Document == null || fetched.Document.TimingKind == LyricTimingKind.None;
        }

        internal static LyricsStatusKind ResolveUnacceptedOnlineStatus(LyricDocument current, OnlineLyricsFetchResult fetched, out string message, out RecoveryAction recovery)
        {
            bool hasExisting = current != null && current.HasSyncedLines;
            if (fetched != null && fetched.NetworkError)
            {
                message = hasExisting
                    ? "Bağlantı kurulamadı. Mevcut sözler korunuyor."
                    : "İnternet bağlantısı kurulamadı. Yeniden deneyebilir veya LRC seçebilirsin.";
                recovery = RecoveryAction.RetryLookup | RecoveryAction.SelectLrc;
                return LyricsStatusKind.NetworkError;
            }
            if (fetched != null && fetched.IsAmbiguous)
            {
                message = hasExisting
                    ? "Birden fazla belirsiz şarkı sözü adayı bulundu; güvenilir eşleşme korundu."
                    : "Birden fazla belirsiz şarkı sözü adayı bulundu; LRC seçebilir veya yeniden arayabilirsin.";
                recovery = RecoveryAction.RetryLookup | RecoveryAction.SelectLrc;
                return hasExisting ? LyricsStatusKind.Ready : LyricsStatusKind.Missing;
            }
            if (hasExisting)
            {
                message = "Yeni senkronlu eşleşme bulunamadı. Mevcut sözler korunuyor.";
                recovery = RecoveryAction.None;
                return LyricsStatusKind.Ready;
            }
            message = "Söz bulunamadı. LRC dosyası seçebilirsin.";
            recovery = RecoveryAction.RetryLookup | RecoveryAction.SelectLrc;
            return LyricsStatusKind.Missing;
        }

        async void ReloadSpotifyLyrics(bool refresh = false)
        {
            if (localAudio.IsActive || string.IsNullOrEmpty(spotify.Key)) return;
            CancelPendingLyrics();

            long transitionToken = transitionController.CurrentGeneration;
            long token = ++lyricsRevision;
            var query = activeTrack;

            // Keep manually imported lyrics active for this track even if saving to disk failed.
            if (HasInSessionManualFor(query))
                return;

            // TrackChanged already clears the old track. Keep same-track lyrics visible during retries.
            if (refresh && !window.OnlineChecked)
            {
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = "Yeniden aramak için LRCLIB çevrimiçi aramayı aç." });
                return;
            }

            var request = new CancellationTokenSource();
            lyricsCts = request;
            var ct = request.Token;

            try
            {
                lastOnlineAlternatives = new List<LyricMatchResult>();
                lastLyricsErrorDetail = "";
                lastHttpStatusCode = 0;
                lastLookupStep = "";
                lastCandidatesChecked = 0;
                lastCacheHit = false;
                if (refresh)
                    cacheStore.ClearNegativeCache(query);

                var lookup = cacheStore.LoadWithDiagnostics(query);
                lastManualStatus = lookup.ManualStatus;
                if (lookup.Found && UseCachedLyrics(lookup.Document, refresh))
                {
                    lastCacheHit = true;
                    lastLookupStep = "Yerel Önbellek";
                    if (lyricsRevision != token || closing || activeTrack.RuntimeKey != query.RuntimeKey || HasInSessionManualFor(query)) return;
                    if (!transitionController.TryCommitLyrics(transitionToken, query.RuntimeKey)) return;
                    SetLyricDocument(lookup.Document);
                    string msg = lookup.UsedFallbackAfterManualIssue
                        ? BuildFallbackManualWarning(lookup.ManualStatus, "önbellekteki sözler")
                        : BuildLyricsStatusMessage(lookup.Document, false, activeEstimatedWords);
                    window.SetLyricsStatus(ClassifyLyricsDocument(lookup.Document, activeEstimatedWords), msg, RecoveryAction.None, lastLyricsErrorDetail);
                    Draw();
                    return;
                }

                if (!refresh && cacheStore.IsNegativeCached(query))
                {
                    lastLookupStep = "Negatif Önbellek";
                    if (lookup.ManualStatus == ManualCacheStatus.Missing)
                    {
                        window.SetLyricsStatus(LyricsStatusKind.Missing, "Bu parça için söz bulunamadı (önbellekten doğrulandı). LRC dosyası seçebilirsin.", RecoveryAction.RetryLookup | RecoveryAction.SelectLrc, lastLyricsErrorDetail);
                        Draw();
                        return;
                    }
                }

                if (window.OnlineChecked)
                {
                    window.SetLyricsStatus(LyricsStatusKind.Loading, lookup.ManualStatus == ManualCacheStatus.Invalid
                        ? "Kayıtlı manuel LRC geçersiz; şarkı sözleri aranıyor…"
                        : "Şarkı sözleri aranıyor…", RecoveryAction.None);

                    // Give late SMTC duration updates a chance to complete the identity before network matching.
                    if (query.DurationSeconds <= 1 && !refresh) await Task.Delay(300, ct);
                    var fetched = await Task.Run(() => lyricsService.FetchOnlineAsync(query, ct), ct);

                    // Strict race & manual priority guard before touching UI or disk cache.
                    if (lyricsRevision != token || closing || ct.IsCancellationRequested || activeTrack.RuntimeKey != query.RuntimeKey)
                        return;
                    if (!transitionController.IsCurrent(transitionToken, query.RuntimeKey))
                        return;

                    if (fetched != null)
                    {
                        lastOnlineAlternatives = fetched.Alternatives ?? new List<LyricMatchResult>();
                        lastLyricsErrorDetail = fetched.LastErrorDetail ?? "";
                        lastHttpStatusCode = fetched.LastHttpStatusCode;
                        lastLookupStep = fetched.LookupStepUsed ?? "";
                        lastCandidatesChecked = fetched.CandidatesChecked;
                    }

                    if (HasInSessionManualFor(query))
                        return;

                    LyricDocument manualDoc;
                    ManualCacheStatus manualState = cacheStore.InspectManual(query, out manualDoc);
                    lastManualStatus = manualState;
                    if (manualState == ManualCacheStatus.Valid)
                    {
                        SetLyricDocument(manualDoc);
                        ApplyTypedDocumentStatus(manualDoc, false, activeEstimatedWords);
                        Draw();
                        return;
                    }

                    LyricDocument selectedDoc;
                    UserSelectedLyricsRecord selectedMeta;
                    if (cacheStore.TryLoadUserSelected(query, out selectedDoc, out selectedMeta))
                    {
                        SetLyricDocument(selectedDoc);
                        ApplyTypedDocumentStatus(selectedDoc, false, activeEstimatedWords);
                        Draw();
                        return;
                    }

                    if (PreserveSyncedLyrics(currentLyrics, fetched == null ? null : fetched.Document)
                        || ShouldRejectAmbiguousOrLowConfidence(currentLyrics, fetched))
                    {
                        string statusMsg;
                        RecoveryAction rec;
                        LyricsStatusKind stKind = ResolveUnacceptedOnlineStatus(currentLyrics, fetched, out statusMsg, out rec);
                        if (stKind == LyricsStatusKind.Missing && ShouldRecordNegativeCache(fetched))
                            cacheStore.RecordVerifiedNoMatch(query);
                        window.SetLyricsStatus(stKind, statusMsg, rec, lastLyricsErrorDetail);
                        Draw();
                        return;
                    }

                    if (fetched != null && fetched.Document != null && fetched.Document.TimingKind != LyricTimingKind.None)
                    {
                        if (!transitionController.TryCommitLyrics(transitionToken, query.RuntimeKey)) return;
                        SetLyricDocument(fetched.Document);
                        if (fetched.Document.HasSyncedLines
                            && !fetched.IsAmbiguous
                            && fetched.Confidence >= LyricMatchConfidence.Medium
                            && !string.IsNullOrWhiteSpace(fetched.RawSyncedContent))
                        {
                            cacheStore.SaveOnline(query, fetched.RawSyncedContent);
                        }

                        string statusMsg = manualState != ManualCacheStatus.Missing
                            ? BuildFallbackManualWarning(manualState, "çevrimiçi sözler")
                            : BuildLyricsStatusMessage(fetched.Document, false, activeEstimatedWords);
                        LyricsStatusKind k = ClassifyLyricsDocument(fetched.Document, activeEstimatedWords);
                        RecoveryAction a = (k == LyricsStatusKind.PlainText) ? (RecoveryAction.RetryLookup | RecoveryAction.SelectLrc) : RecoveryAction.None;
                        window.SetLyricsStatus(k, statusMsg, a, lastLyricsErrorDetail);
                        Draw();
                        return;
                    }

                    if (fetched != null && fetched.NetworkError)
                    {
                        window.SetLyricsStatus(LyricsStatusKind.NetworkError, "İnternet bağlantısı kurulamadı. Yeniden deneyebilir veya LRC seçebilirsin.", RecoveryAction.RetryLookup | RecoveryAction.SelectLrc, lastLyricsErrorDetail);
                        Draw();
                        return;
                    }

                    if (ShouldRecordNegativeCache(fetched))
                        cacheStore.RecordVerifiedNoMatch(query);

                    if (manualState == ManualCacheStatus.Invalid)
                    {
                        window.SetLyricsStatus(LyricsStatusKind.InvalidFile, "Manuel LRC dosyası geçersiz. Yeni bir LRC seçebilirsin.", RecoveryAction.SelectLrc);
                        Draw();
                        return;
                    }
                    if (manualState == ManualCacheStatus.TemporarilyUnavailable || manualState == ManualCacheStatus.AccessDenied)
                    {
                        window.SetLyricsStatus(LyricsStatusKind.PermissionDenied, "Manuel LRC dosyasına şu an erişilemiyor.", RecoveryAction.SelectLrc);
                        Draw();
                        return;
                    }
                }

                window.SetLyricsStatus(LyricsStatusKind.Missing, "Söz bulunamadı. LRC dosyası seçebilirsin.", RecoveryAction.RetryLookup | RecoveryAction.SelectLrc, lastLyricsErrorDetail);
                Draw();
            }
            catch (OperationCanceledException)
            {
                // Track changed before network call completed.
            }
            catch (Exception ex)
            {
                if (lyricsRevision == token && !closing && activeTrack.RuntimeKey == query.RuntimeKey)
                {
                    lastLyricsErrorDetail = ex.Message;
                    window.SetLyricsStatus(LyricsStatusKind.NetworkError, "Söz alınamadı. Yerel LRC dosyası seçebilirsin.", RecoveryAction.RetryLookup | RecoveryAction.SelectLrc, ex.Message);
                }
            }
            finally
            {
                bool ownsSlot = ReferenceEquals(lyricsCts, request);
                if (ownsSlot) lyricsCts = null;
                request.Dispose();
                if (ownsSlot && !closing) Draw();
            }
        }

        internal static ManualLyricsApplyOutcome ApplyManualLyricsImport(TrackIdentity track, string rawContent, LyricsCacheStore store)
        {
            var doc = LrcParser.ParseDocument(rawContent ?? "", "Manuel LRC", LyricCacheKind.Manual);
            if (!doc.HasSyncedLines)
            {
                return new ManualLyricsApplyOutcome
                {
                    AcceptedInSession = false,
                    SavedToDisk = false,
                    WriteStatus = CacheWriteStatus.InvalidContent,
                    Document = new LyricDocument(),
                    StatusMessage = "Dosyada geçerli zaman damgası bulunamadı."
                };
            }

            CacheWriteStatus status = store != null ? store.SaveManualDetailed(track, rawContent) : CacheWriteStatus.IoError;
            if (status == CacheWriteStatus.Saved)
            {
                return new ManualLyricsApplyOutcome
                {
                    AcceptedInSession = true,
                    SavedToDisk = true,
                    WriteStatus = status,
                    Document = doc,
                    StatusMessage = "Manuel şarkı sözleri kaydedildi (" + (doc.TimingKind == LyricTimingKind.WordTimed ? "Kelime senkronlu" : "Satır senkronlu") + ")."
                };
            }

            return new ManualLyricsApplyOutcome
            {
                AcceptedInSession = true,
                SavedToDisk = false,
                WriteStatus = status,
                Document = doc,
                StatusMessage = "Şarkı sözleri bu oturuma eklendi ancak diske kaydedilemedi."
            };
        }

        void SetActiveCustomStory(LyricStoryDocument doc)
        {
            activeCustomStory = doc;
            window.SetCustomStory(doc);
            if (theater != null) theater.SetCustomStory(doc);
            overlay.SetCustomStory(doc);
            multiDisplay.SetCustomStory(doc);
        }

        void ApplyCustomStoryForCurrentTrack()
        {
            SetActiveCustomStory(null);
            if (lighting == null || !string.Equals(lighting.CodeFlowStoryMode, "Custom", StringComparison.OrdinalIgnoreCase))
                return;
            string key = activeTrack != null ? (activeTrack.RuntimeKey ?? "") : "";
            string path = null;
            if (!string.IsNullOrEmpty(key) && lighting.CodeFlowCustomStoryPaths != null)
                lighting.CodeFlowCustomStoryPaths.TryGetValue(key, out path);
            if (string.IsNullOrWhiteSpace(path)) return;

            var loaded = storyStore.LoadFromFile(path, key);
            if (loaded.Success && loaded.Document != null)
                SetActiveCustomStory(loaded.Document);
            else if (!string.IsNullOrEmpty(loaded.ErrorMessage))
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = loaded.ErrorMessage });
        }

        void ImportStory()
        {
            if (activeTrack == null || string.IsNullOrEmpty(activeTrack.RuntimeKey))
            {
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = "Önce hikayeyi bağlayacağınız bir parça açın." });
                return;
            }
            string capturedKey = activeTrack.RuntimeKey;
            long capturedGen = transitionController.CurrentGeneration;
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Code Flow Hikaye JSON Dosyası Seç", Filter = "Ahenk Hikaye JSON (*.json)|*.json" };
            if (dlg.ShowDialog() != true) return;

            string msg;
            bool ok = TryCommitStoryImport(dlg.FileName, capturedKey, capturedGen, out msg);
            window.ShowNotification(new AppNotification
            {
                Severity = ok ? NotificationSeverity.Success : NotificationSeverity.Warning,
                Category = NotificationCategory.Lyrics,
                Message = msg
            });
        }

        internal static bool CanCommitStoryImport(string activeTrackKey, long currentGen, string capturedKey, long capturedGen)
        {
            return !string.IsNullOrEmpty(capturedKey)
                && !string.IsNullOrEmpty(activeTrackKey)
                && string.Equals(activeTrackKey, capturedKey, StringComparison.Ordinal)
                && currentGen == capturedGen;
        }

        internal bool TryCommitStoryImport(string filePath, string capturedKey, long capturedGen, out string message)
        {
            message = "";
            string curKey = activeTrack != null ? (activeTrack.RuntimeKey ?? "") : "";
            if (!CanCommitStoryImport(curKey, transitionController.CurrentGeneration, capturedKey, capturedGen))
            {
                message = "Dosya seçimi sırasında parça değiştiği veya oturum kapandığı için hikaye içe aktarması iptal edildi.";
                return false;
            }

            var res = storyStore.LoadFromFile(filePath, capturedKey);
            if (!res.Success || res.Document == null)
            {
                message = "Hikaye yüklenemedi: " + res.ErrorMessage;
                return false;
            }

            // Re-verify track identity & generation after disk IO before mutating track settings
            curKey = activeTrack != null ? (activeTrack.RuntimeKey ?? "") : "";
            if (!CanCommitStoryImport(curKey, transitionController.CurrentGeneration, capturedKey, capturedGen))
            {
                message = "Hikaye yüklenirken parça değiştiği için işlem iptal edildi.";
                return false;
            }

            if (lighting.CodeFlowCustomStoryPaths == null)
                lighting.CodeFlowCustomStoryPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            lighting.CodeFlowCustomStoryPaths[capturedKey] = Path.GetFullPath(filePath);
            lighting.CodeFlowStoryMode = "Custom";
            lighting.CodeFlowStoryEnabled = true;
            SetActiveCustomStory(res.Document);
            if (window != null) window.RefreshLightingUi(lighting, null);
            ScheduleLightingSave();
            Draw();
            message = "Özel Code Flow hikayesi yüklendi (" + res.Document.Cues.Count + " olay).";
            return true;
        }

        void RemoveStory()
        {
            string key = activeTrack != null ? (activeTrack.RuntimeKey ?? "") : "";
            if (!string.IsNullOrEmpty(key) && lighting.CodeFlowCustomStoryPaths != null)
                lighting.CodeFlowCustomStoryPaths.Remove(key);
            lighting.CodeFlowStoryMode = "Automatic";
            SetActiveCustomStory(null);
            window.RefreshLightingUi(lighting, null);
            ScheduleLightingSave();
            Draw();
            window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Lyrics, Message = "Özel hikaye kaldırıldı; otomatik Code Flow hikayesine dönüldü." });
        }

        void PreviewStory()
        {
            lighting.CodeFlowStoryEnabled = true;
            SetLyricStyle(LyricStyleId.CodeFlow, true);
            window.SelectNavPage(2);
            ApplyCustomStoryForCurrentTrack();
            Draw();
        }

        void ImportLyrics()
        {
            if (!localAudio.IsActive && string.IsNullOrEmpty(spotify.Key))
            {
                MessageBox.Show("Önce Spotify’da sözlerini eklemek istediğin parçayı aç.");
                return;
            }

            var capturedTrack = activeTrack;
            string selectedKey = spotify.Key;
            string selectedPath = localAudio.LocalPath;
            bool wasLocal = localAudio.IsActive;

            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Zaman damgalı sözler (*.lrc;*.ttml)|*.lrc;*.ttml" };
            if (dlg.ShowDialog() != true || selectedKey != spotify.Key || wasLocal != localAudio.IsActive || selectedPath != localAudio.LocalPath)
                return;

            try
            {
                string input = File.ReadAllText(dlg.FileName);
                var outcome = ApplyManualLyricsImport(capturedTrack, input, cacheStore);
                if (!outcome.AcceptedInSession)
                {
                    window.SetLyricsStatus(LyricsStatusKind.InvalidFile, outcome.StatusMessage, RecoveryAction.SelectLrc);
                    return;
                }

                // Cancel any pending online fetch so it cannot race with manual selection, even if disk save failed.
                CancelPendingLyrics();
                lyricsRevision++;

                sessionManualTrackKey = capturedTrack.RuntimeKey;
                sessionManualRawContent = input;
                sessionManualUnsaved = !outcome.SavedToDisk;
                window.SetUnsavedManualRecovery(sessionManualUnsaved, outcome.SavedToDisk ? null : outcome.StatusMessage);

                SetLyricDocument(outcome.Document);
                window.SetLyricsStatus(
                    outcome.SavedToDisk ? LyricsStatusKind.Ready : LyricsStatusKind.SaveError,
                    outcome.StatusMessage,
                    outcome.SavedToDisk ? RecoveryAction.None : (RecoveryAction.RetrySave | RecoveryAction.SelectLrc));
                Draw();
            }
            catch (IOException ex) { window.SetLyricsStatus(LyricsStatusKind.InvalidFile, "Söz dosyası okunamadı.", RecoveryAction.SelectLrc, ex.Message); }
            catch (UnauthorizedAccessException ex) { window.SetLyricsStatus(LyricsStatusKind.PermissionDenied, "Söz dosyasına erişim izni verilmedi.", RecoveryAction.SelectLrc, ex.Message); }
        }

        void RetrySaveManualLyrics()
        {
            if (!sessionManualUnsaved || string.IsNullOrWhiteSpace(sessionManualRawContent))
                return;
            if (!HasInSessionManualFor(activeTrack))
                return;

            var outcome = ApplyManualLyricsImport(activeTrack, sessionManualRawContent, cacheStore);
            if (outcome.SavedToDisk)
            {
                sessionManualUnsaved = false;
                window.SetUnsavedManualRecovery(false);
                window.SetLyricsStatus(LyricsStatusKind.Ready, outcome.StatusMessage, RecoveryAction.None);
            }
            else
            {
                window.SetUnsavedManualRecovery(true, outcome.StatusMessage);
                window.SetLyricsStatus(LyricsStatusKind.SaveError, outcome.StatusMessage, RecoveryAction.RetrySave | RecoveryAction.SelectLrc);
            }
        }

        readonly List<int> tapOffsets = new List<int>();
        int? beforeTapPreview;
        void CancelTapPreview()
        {
            if (beforeTapPreview.HasValue)
            {
                trackOffsetMs = beforeTapPreview.Value;
                RefreshAllOffsetDisplays();
            }
            ClearTaps("");
            Draw();
        }

        int tapLine = -1;
        long tapSeek;

        void ClearTaps(string message)
        {
            beforeTapPreview = null;
            tapLine = -1;
            tapOffsets.Clear();
            window.ShowTapHint(message, false);
        }

        internal static int? MedianOffset(int a, int b, int c)
        {
            var values = new[] { a, b, c };
            Array.Sort(values);
            if (values[1] < -5000 || values[1] > 5000 ||
                Math.Min((long)values[1] - values[0], (long)values[2] - values[1]) > 250) return null;
            return values[1];
        }

        void TapTiming()
        {
            if (beforeTapPreview.HasValue) CancelTapPreview();
            bool local = localAudio.IsActive;
            if (local ? localAudio.IsPaused : !spotify.IsPlaying)
            {
                ClearTaps("Önce müziği başlat.");
                return;
            }
            double position = local ? localAudio.Position : spotify.CurrentPosition();
            long seek = local ? localAudio.DiscontinuityGeneration : spotify.DiscontinuityGeneration;
            double reference = position + lighting.GlobalLyricOffsetMs / 1000.0;
            if (tapLine >= 0)
            {
                if (seek != tapSeek || tapLine >= activeRenderLines.Count)
                {
                    ClearTaps("Oynatma konumu değişti. Yeniden başlat.");
                    return;
                }
                int sample = (int)Math.Round((activeRenderLines[tapLine].At - reference) * 1000);
                if (sample < -5000 || sample > 5000)
                {
                    ClearTaps("Satır aralığı kaçırıldı. Yeniden dene.");
                    return;
                }
                tapOffsets.Add(sample);
                if (tapOffsets.Count == 3)
                {
                    var result = MedianOffset(tapOffsets[0], tapOffsets[1], tapOffsets[2]);
                    if (!result.HasValue) { ClearTaps("Dokunuşlar tutarsız. Ayar değişmedi."); return; }
                    int previous = trackOffsetMs;
                    trackOffsetMs = result.Value;
                    RefreshAllOffsetDisplays();
                    ClearTaps(string.Format("Önizleme {0:+#;-#;0} ms · Kalıcı olması için “Bu şarkı için kaydet”e bas.", trackOffsetMs));
                    beforeTapPreview = previous;
                    Draw();
                    return;
                }
            }
            else tapSeek = seek;

            double earliest = reference + trackOffsetMs / 1000.0 + (tapLine < 0 ? 1.5 : .55);
            int next = activeRenderLines.FindIndex(tapLine + 1, l => l.At >= earliest && !l.IsSilenceMarker && !string.IsNullOrWhiteSpace(l.Text));
            if (next < 0) { ClearTaps("Yeterli zamanlı satır yok. Daha erken bir bölümden başla."); return; }
            tapLine = next;
            window.ShowTapHint((tapOffsets.Count + 1) + "/3 · Bu satırı duyunca dokun  “" + activeRenderLines[next].Text + "”", true);
        }

        void ResetOffset(bool persistTrack)
        {
            ClearTaps("");
            if (!persistTrack)
            {
                trackOffsetMs = 0;
                RefreshAllOffsetDisplays();
                return;
            }
            string message;
            var res = TryResetTrayTrackOffset(cacheStore, activeTrack, activeSourceFingerprint, "", ref trackOffsetMs, out message);
            if (res == TrayOffsetResult.Rejected || res == TrayOffsetResult.AppliedSessionOnly)
            {
                if (!string.IsNullOrEmpty(message))
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = message });
            }
            RefreshAllOffsetDisplays();
        }

        internal static TrayOffsetResult TrySaveTrackOffsetExplicit(
            LyricsCacheStore store,
            TrackIdentity currentTrack,
            string sourceFingerprint,
            int currentTrackOffsetMs,
            out string statusMessage)
        {
            statusMessage = "";
            if (currentTrack == null || string.IsNullOrWhiteSpace(currentTrack.RuntimeKey))
            {
                statusMessage = "Kaydetmek için önce bir parça çalın veya demo açın.";
                return TrayOffsetResult.Rejected;
            }
            if (string.IsNullOrWhiteSpace(sourceFingerprint))
            {
                statusMessage = "Senkronizasyon için zamanlı sözler gerekli.";
                return TrayOffsetResult.Rejected;
            }
            if (store != null && !store.SetTrackOffsetMs(currentTrack, currentTrackOffsetMs, sourceFingerprint))
            {
                statusMessage = "Zaman ayarı bu oturumda uygulandı ancak kaydedilemedi.";
                return TrayOffsetResult.AppliedSessionOnly;
            }
            return TrayOffsetResult.AppliedAndSaved;
        }

        void SaveTrackOffsetExplicit()
        {
            string message;
            var res = TrySaveTrackOffsetExplicit(cacheStore, activeTrack, activeSourceFingerprint, trackOffsetMs, out message);
            if (res == TrayOffsetResult.AppliedAndSaved)
            {
                ClearTaps("");
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Success, Category = NotificationCategory.Lyrics, Message = string.Format("Bu şarkıya özel zamanlama kaydedildi ({0:+#;-#;0} ms).", trackOffsetMs) });
            }
            else if (!string.IsNullOrEmpty(message))
            {
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = message });
            }
        }

        int CurrentDeviceOffsetMs()
        {
            string devId = audioService != null ? audioService.ActiveOutputDeviceId : "default";
            return lighting != null ? lighting.GetDeviceOffsetMs(devId) : 0;
        }

        internal enum TrayOffsetResult
        {
            AppliedAndSaved,
            AppliedSessionOnly,
            Rejected
        }

        internal static TrayOffsetResult TryApplyTrayTrackOffset(
            LyricsCacheStore store,
            TrackIdentity currentTrack,
            string sourceFingerprint,
            string trayBoundTrackKey,
            ref int currentTrackOffsetMs,
            int delta,
            out string statusMessage)
        {
            statusMessage = "";
            if (currentTrack == null || string.IsNullOrWhiteSpace(currentTrack.RuntimeKey))
            {
                statusMessage = "Aktif şarkı kimliği doğrulanmadığı için kalibrasyon uygulanmadı.";
                return TrayOffsetResult.Rejected;
            }
            if (string.IsNullOrWhiteSpace(sourceFingerprint))
            {
                statusMessage = "Senkronizasyon için zamanlı sözler gerekli.";
                return TrayOffsetResult.Rejected;
            }
            if (!string.IsNullOrWhiteSpace(trayBoundTrackKey)
                && !string.Equals(trayBoundTrackKey, currentTrack.RuntimeKey, StringComparison.OrdinalIgnoreCase))
            {
                statusMessage = "Şarkı değiştiği için eski senkron isteği yoksayıldı.";
                return TrayOffsetResult.Rejected;
            }
            currentTrackOffsetMs = Math.Max(-5000, Math.Min(5000, currentTrackOffsetMs + delta));
            if (store != null && !store.SetTrackOffsetMs(currentTrack, currentTrackOffsetMs, sourceFingerprint))
            {
                statusMessage = "Zaman ayarı bu oturumda uygulandı ancak kaydedilemedi.";
                return TrayOffsetResult.AppliedSessionOnly;
            }
            return TrayOffsetResult.AppliedAndSaved;
        }

        internal static TrayOffsetResult TryResetTrayTrackOffset(
            LyricsCacheStore store,
            TrackIdentity currentTrack,
            string sourceFingerprint,
            string trayBoundTrackKey,
            ref int currentTrackOffsetMs,
            out string statusMessage)
        {
            statusMessage = "";
            if (currentTrack == null || string.IsNullOrWhiteSpace(currentTrack.RuntimeKey))
            {
                statusMessage = "Aktif şarkı kimliği doğrulanmadığı için sıfırlama uygulanmadı.";
                return TrayOffsetResult.Rejected;
            }
            if (string.IsNullOrWhiteSpace(sourceFingerprint))
            {
                statusMessage = "Senkronizasyon için zamanlı sözler gerekli.";
                return TrayOffsetResult.Rejected;
            }
            if (!string.IsNullOrWhiteSpace(trayBoundTrackKey)
                && !string.Equals(trayBoundTrackKey, currentTrack.RuntimeKey, StringComparison.OrdinalIgnoreCase))
            {
                statusMessage = "Şarkı değiştiği için eski sıfırlama isteği yoksayıldı.";
                return TrayOffsetResult.Rejected;
            }
            currentTrackOffsetMs = 0;
            if (store != null && !store.SetTrackOffsetMs(currentTrack, 0, sourceFingerprint))
            {
                statusMessage = "Zaman ayarı bu oturumda sıfırlandı ancak kaydedilemedi.";
                return TrayOffsetResult.AppliedSessionOnly;
            }
            return TrayOffsetResult.AppliedAndSaved;
        }

        void RefreshAllOffsetDisplays()
        {
            int devOff = CurrentDeviceOffsetMs();
            bool hasTrack = activeTrack != null && !string.IsNullOrWhiteSpace(activeTrack.RuntimeKey);
            bool hasVerifiedFp = hasTrack && !string.IsNullOrWhiteSpace(activeSourceFingerprint);
            string reason = !hasTrack
                ? "Aktif şarkı bekleniyor."
                : (currentLyrics != null && !currentLyrics.HasSyncedLines
                    ? "Senkronizasyon için zamanlı sözler gerekli."
                    : "Şarkı sözleri yükleniyor.");
            window.SetTrackCalibrationAvailability(hasVerifiedFp, reason);
            window.SetOffsetBreakdown(lighting.GlobalLyricOffsetMs, devOff, trackOffsetMs);
            if (trayFlyout != null)
            {
                trayFlyout.SetOffsetAvailability(hasVerifiedFp, reason);
                if (hasVerifiedFp)
                    trayFlyout.SetOffsetBreakdown(lighting.GlobalLyricOffsetMs, devOff, trackOffsetMs, activeTrack.RuntimeKey);
            }
        }

        void ChangeOffset(int delta)
        {
            ClearTaps("");
            string message;
            var res = TryApplyTrayTrackOffset(cacheStore, activeTrack, activeSourceFingerprint, "", ref trackOffsetMs, delta, out message);
            if (res == TrayOffsetResult.Rejected)
            {
                if (!string.IsNullOrEmpty(message))
                    window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = message });
                return;
            }
            if (res == TrayOffsetResult.AppliedSessionOnly && !string.IsNullOrEmpty(message))
                window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Warning, Category = NotificationCategory.Lyrics, Message = message });
            RefreshAllOffsetDisplays();
        }

        void ResetGlobalOffset()
        {
            CancelTapPreview();
            lighting.GlobalLyricOffsetMs = 0;
            RefreshAllOffsetDisplays();
            ScheduleLightingSave();
        }

        void ChangeGlobalOffset(int delta)
        {
            CancelTapPreview();
            lighting.GlobalLyricOffsetMs = Math.Max(-5000, Math.Min(5000, lighting.GlobalLyricOffsetMs + delta));
            RefreshAllOffsetDisplays();
            ScheduleLightingSave();
        }

        void ResetDeviceOffset()
        {
            CancelTapPreview();
            string devId = audioService != null ? audioService.ActiveOutputDeviceId : "default";
            lighting.SetDeviceOffsetMs(devId, 0);
            RefreshAllOffsetDisplays();
            ScheduleLightingSave();
        }

        void ChangeDeviceOffset(int delta)
        {
            CancelTapPreview();
            string devId = audioService != null ? audioService.ActiveOutputDeviceId : "default";
            int cur = lighting.GetDeviceOffsetMs(devId);
            lighting.SetDeviceOffsetMs(devId, cur + delta);
            RefreshAllOffsetDisplays();
            ScheduleLightingSave();
        }

        void ScheduleLightingSave()
        {
            saveTimer.Stop();
            saveTimer.Start();
        }

        void SaveLighting()
        {
            saveTimer.Stop();
            try { lighting.Save(); }
            catch (IOException ex) { window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Error, Category = NotificationCategory.System, Message = "Işık ayarları kaydedilemedi.", Detail = ex.Message }); }
            catch (UnauthorizedAccessException ex) { window.ShowNotification(new AppNotification { Severity = NotificationSeverity.Error, Category = NotificationCategory.System, Message = "Işık ayarları kaydedilemedi (erişim izni yok).", Detail = ex.Message }); }
        }

        void ApplyShape()
        {
            if (theater != null) theater.Shape(lighting.Thickness, lighting.Width);
            overlay.Shape(lighting.Thickness, lighting.Width);
            overlay.SetCaptionSize(lighting.LyricSize);
            window.SetPreviewShape(lighting.Thickness, lighting.Width);
        }

        void ApplyPalette(bool immediate)
        {
            Color chosenFirst, chosenSecond;
            if (!ColorScience.TryParseHex(lighting.CustomColor, out chosenFirst)) chosenFirst = albumColor;
            if (!ColorScience.TryParseHex(lighting.SecondColor, out chosenSecond)) chosenSecond = Colors.MediumPurple;

            if (currentAlbumPalette == null)
                currentAlbumPalette = CoverPalette.BuildFallbackPalette();

            lightingEngine.SetTargetAlbumPalette(currentAlbumPalette, immediate);
            overlay.SetTargetAlbumPalette(currentAlbumPalette, immediate);
            window.SetAlbumPaletteInfo(currentAlbumPalette, window.CurrentCover);

            bool useAlbumAuto = lighting.ColorMode == "AlbumAuto" || lighting.ColorMode == "Adaptive";
            var first = useAlbumAuto ? albumColor : chosenFirst;
            var second = lighting.ColorCount >= 2 ? (useAlbumAuto ? albumSecond : chosenSecond) : first;

            if (immediate)
            {
                window.SetPalette(first, second);
                if (theater != null) theater.SetPalette(first, second);
                overlay.Palette(first, second);
            }
        }

        static string FormatAudioAnalysisLabel(AudioAnalysisState state)
        {
            if (state == AudioAnalysisState.SpotifyFft) return "Ses analizi: Spotify FFT (İzole · Bas · Mid · Tiz)";
            if (state == AudioAnalysisState.LocalFft) return "Ses analizi: Local FFT (Ahenk · Bas · Mid · Tiz)";
            if (state == AudioAnalysisState.SystemFft) return "Ses analizi: System FFT (Diğer sistem sesleri etkileyebilir)";
            if (state == AudioAnalysisState.SessionPeak) return "Ses analizi: Session Peak (Oturum seviyesi)";
            if (state == AudioAnalysisState.Silent) return "Ses analizi: Sessiz (Aktif ses sinyali yok)";
            if (state == AudioAnalysisState.Connecting) return "Ses analizi: Bağlanıyor…";
            if (state == AudioAnalysisState.Recovering) return "Ses analizi: Yeniden bağlanıyor…";
            return "Ses analizi: Kullanılamıyor";
        }

        void UpdateAudioStatusText(AudioAnalysisState state)
        {
            bool isTransient = state == AudioAnalysisState.Connecting || state == AudioAnalysisState.Recovering;
            long nowMs = audioStatusClock.ElapsedMilliseconds;
            if (isTransient && !string.IsNullOrEmpty(lastAudioStatusText))
            {
                if (pendingTransientAudioState != state)
                {
                    pendingTransientAudioState = state;
                    pendingTransientSinceMs = nowMs;
                    return;
                }
                if (nowMs - pendingTransientSinceMs < 350)
                    return;
            }
            else
            {
                pendingTransientAudioState = AudioAnalysisState.Unavailable;
                pendingTransientSinceMs = 0;
            }

            string nextAudioStatus = FormatAudioAnalysisLabel(state);
            if (!string.Equals(lastAudioStatusText, nextAudioStatus, StringComparison.Ordinal))
            {
                lastAudioStatusText = nextAudioStatus;
                window.SetAudioAnalysisStatus(nextAudioStatus);
            }
        }

        void Draw()
        {
            long curDevGen = audioService.DeviceGeneration;
            if (lastSeenAudioDeviceGeneration >= 0 && curDevGen != lastSeenAudioDeviceGeneration)
            {
                spotify.Clock.NotifyOutputDeviceReplacement();
                sourceSwitchSeekGeneration++;
            }
            lastSeenAudioDeviceGeneration = curDevGen;

            bool isLocal = localAudio.IsActive;
            if (isLocal != lastWasLocalSource)
            {
                lastWasLocalSource = isLocal;
                sourceSwitchSeekGeneration++;
            }

            long seekGeneration = (isLocal ? localAudio.DiscontinuityGeneration : spotify.DiscontinuityGeneration) + sourceSwitchSeekGeneration + curDevGen;
            bool active = isLocal ? !localAudio.IsPaused : spotify.IsPlaying;
            double position = isLocal ? localAudio.Position : spotify.CurrentPosition();
            double duration = isLocal ? localAudio.Duration : spotify.Length;

            double dt = frameClock.Elapsed.TotalSeconds;
            frameClock.Restart();

            bool previewVisible = window.IsLyricsPreviewVisible;
            if (previewVisible && !previewClock.IsRunning) previewClock.Start();
            else if (!previewVisible && previewClock.IsRunning) previewClock.Stop();

            bool needAudio = AudioDemandEvaluator.Evaluate(
                lighting,
                active,
                window.LightsChecked,
                theater != null || multiDisplay.IsActive,
                previewVisible,
                window.IsVisible,
                overlay.GetActiveDeviceKeys());
            if (active && window.LightsChecked && multiDisplay.IsActive && lighting.SurroundLightPattern == "AlternatingBeat"
                && !lighting.ReducedMotion && lighting.MotionIntensity > 0) needAudio = true;
            audioService.SetCaptureDemand(needAudio, isLocal, lighting.Sensitivity / 100.0);

            if (needAudio)
                audioService.ReadLatestFrame(reusableAudioFrame);
            else
                reusableAudioFrame.ResetToSilent(0, 0, 0, AudioSourceType.Unavailable);

            double sharedNow = sharedClock.Elapsed.TotalSeconds;
            LyricLightCue? activeCue = theater != null && theater.WordsMode ? theater.LastLightCue : (LyricLightCue?)null;
            LightState lightState = lightingEngine.Update(
                reusableAudioFrame,
                lighting,
                active && window.LightsChecked,
                dt,
                sharedNow,
                activeCue);
            lastStaticSettled = lightState.IsStaticSettled;

            UpdateAudioStatusText(reusableAudioFrame.AnalysisState);

            // Independent lyrics audio reaction: lighting brightness/toggle never changes lyrics reactivity.
            double lyricsAudioLevel = 0;
            if (active && lighting.LyricsAudioReactive)
            {
                double rawReaction = reusableAudioFrame.Energy * 0.65 + reusableAudioFrame.BassOnset * 0.45;
                double gain = Math.Max(0, Math.Min(1.0, lighting.LyricsMotionIntensity / 100.0));
                lyricsAudioLevel = Math.Max(0, Math.Min(1.0, rawReaction * gain));
            }

            bool lightingAnimating = window.LightsChecked && (
                (active && (lighting.EffectiveMode != "Static" || !lastStaticSettled))
                || (!active && (lightingEngine.IsFadingOut || lighting.PausedLightBehavior == "AmbientIdle"))
                || lightingEngine.IsColorTransitioning
                || overlay.AnyOverlayTransitioningOrFading()
                || overlay.AnyOverlayAnimating(lighting, active));

            bool hasActiveVisualTransitions = (theater != null && theater.IsTransitioning) || window.IsCoverTransitioning;
            bool needContinuous = active
                || previewVisible
                || lightingAnimating
                || hasActiveVisualTransitions;
            UpdateRenderingSubscription(needContinuous || multiDisplay.NeedsTransitionFrame);
            window.UpdateAuroraBackground(reusableAudioFrame.Energy, dt, lighting.ReducedMotion);

            int totalOffsetMs = lighting.GlobalLyricOffsetMs + CurrentDeviceOffsetMs() + trackOffsetMs;
            double lyricTime = position + totalOffsetMs / 1000.0;
            int idx = LrcParser.IndexAt(activeRenderLines, lyricTime);
            var current = idx < 0 ? null : activeRenderLines[idx];

            reusableSnapshot.Key = isLocal ? activeTrack.RuntimeKey : spotify.Key;
            reusableSnapshot.Title = isLocal ? window.SongTitleText : (string.IsNullOrEmpty(spotify.Key) ? window.SongTitleText : spotify.Title);
            reusableSnapshot.Artist = isLocal ? (localAudio.IsDemo ? "Ahenk" : "") : spotify.Artist;
            reusableSnapshot.Album = spotify.Album;
            reusableSnapshot.SourceLabel = isLocal
                ? (localAudio.IsDemo ? "DEMO  /  KIYIDA" : "YEREL SES")
                : (string.IsNullOrEmpty(spotify.Key) ? "SPOTIFY  /  BEKLEMEDE" : (active ? "SPOTIFY  /  ÇALIYOR" : "SPOTIFY  /  DURAKLATILDI"));
            reusableSnapshot.ProviderBadge = isLocal ? (localAudio.IsDemo ? "AHENK DEMO" : "YEREL SES") : "SPOTIFY";
            reusableSnapshot.Position = position;
            reusableSnapshot.ReportedPosition = isLocal ? position : spotify.Clock.LastReportedPosition;
            reusableSnapshot.FrameId++;
            reusableSnapshot.Duration = duration;
            reusableSnapshot.IsPlaying = active;
            reusableSnapshot.IsDemo = isLocal && localAudio.IsDemo;
            reusableSnapshot.IsLocalFile = isLocal && !localAudio.IsDemo;
            reusableSnapshot.CanToggle = isLocal || spotify.CanToggle;
            reusableSnapshot.CanSeek = isLocal ? duration > 0 : spotify.HasSession && spotify.CanSeek;
            reusableSnapshot.CanSkipPrevious = !isLocal && spotify.CanSkipPrevious;
            reusableSnapshot.CanSkipNext = !isLocal && spotify.CanSkipNext;
            reusableSnapshot.Cover = window.CurrentCover;
            reusableSnapshot.EffectiveLyricTime = lyricTime;
            reusableSnapshot.AnimationTime = sharedClock.Elapsed.TotalSeconds;
            reusableSnapshot.TrackGeneration = transitionController.CurrentGeneration;
            reusableSnapshot.SeekGeneration = seekGeneration;
            reusableSnapshot.PlaybackRate = isLocal ? 1.0 : spotify.Clock.Rate;
            reusableSnapshot.TimingConfidence = isLocal ? 1.0 : spotify.Clock.TimingConfidence;
            reusableSnapshot.ObservationAgeMs = isLocal ? 0 : spotify.Clock.LastObservationAgeMs;
            reusableSnapshot.ClockDriftMs = isLocal ? 0 : spotify.Clock.LastDriftMs;
            reusableSnapshot.AppliedCorrectionMs = isLocal ? 0 : spotify.Clock.LastAppliedCorrectionMs;

            if (theater != null)
            {
                theater.Update(
                    reusableSnapshot.Title,
                    reusableSnapshot.Artist,
                    reusableSnapshot.ProviderBadge,
                    reusableSnapshot.Cover,
                    activeRenderLines,
                    activeTimingKind,
                    lyricTime,
                    reusableSnapshot.IsPlaying,
                    reusableSnapshot.CanToggle,
                    lightState.Intensity,
                    lyricsAudioLevel,
                    lighting.ReducedMotion,
                    StudioWindow.FormatTimestamp(position) + "  /  " + StudioWindow.FormatTimestamp(duration),
                    reusableAudioFrame,
                    lighting,
                    seekGeneration, lyricsCts != null);
                theater.ApplyLightState(lightState);
            }

            if (previewVisible)
            {
                bool useRealLyrics = activeRenderLines.Count > 0;
                var previewLines = useRealLyrics ? activeRenderLines : PreviewSampleLines;
                var previewKind = useRealLyrics ? activeTimingKind : LyricTimingKind.WordTimed;
                double previewTime = useRealLyrics ? lyricTime : (previewClock.Elapsed.TotalSeconds % 12.0);
                double previewAudio = useRealLyrics ? lyricsAudioLevel : 0.35 + 0.25 * Math.Sin(previewTime * 2.4);
                window.SyncStylePreview(previewLines, previewKind, previewTime, previewAudio, lighting.ReducedMotion, reusableAudioFrame, lighting, reusableSnapshot.Cover, reusableSnapshot.Title, reusableSnapshot.Artist, reusableSnapshot.IsPlaying || !useRealLyrics, seekGeneration);

                long nowTick = Environment.TickCount;
                if (lastDiagUpdateTick == 0 || unchecked((uint)(nowTick - lastDiagUpdateTick)) >= 400)
                {
                    lastDiagUpdateTick = nowTick;
                    PublishDiagnostics(reusableSnapshot, isLocal, active, idx, KaraokeRenderer.ActiveIndex(current, lyricTime));
                }
            }

            double previewIntensity = window.LightsChecked
                ? (active ? lightState.Intensity : lighting.Brightness / 100.0 * 0.45)
                : 0;
            window.SetTimelineLyrics(activeRenderLines, totalOffsetMs);
            window.RenderFrame(reusableSnapshot, current, lyricTime, previewIntensity, LrcParser.IntroRemaining(activeRenderLines, lyricTime));
            window.ApplyLightState(lightState);

            if (miniPlayer != null && miniPlayer.IsVisible)
                miniPlayer.UpdateState(reusableSnapshot, lighting, lightState.Primary);
            if (trayFlyout != null && trayFlyout.IsVisible)
                trayFlyout.UpdateLiveTrackState(reusableSnapshot);

            if (multiDisplay.IsActive)
            {
                multiDisplay.SyncAll(
                    activeRenderLines,
                    activeTimingKind,
                    lyricTime,
                    lyricsAudioLevel,
                    lighting.ReducedMotion,
                    reusableAudioFrame,
                    lighting,
                    reusableSnapshot.Cover,
                    reusableSnapshot.Title,
                    reusableSnapshot.Artist,
                    active,
                    seekGeneration,
                    currentStyle,
                    lightState,
                    sharedNow, lyricsCts != null);
                if (!needContinuous && multiDisplay.NeedsTransitionFrame) UpdateRenderingSubscription(true);
            }
            else
            {
                bool showDesktopCaptions = theater == null && window.CaptionsChecked && currentLyrics != null && currentLyrics.HasSyncedLines;
                overlay.ApplyFrameUnified(
                    reusableAudioFrame,
                    lighting,
                    lightState,
                    active && window.LightsChecked,
                    dt,
                    sharedNow,
                    activeRenderLines,
                    activeTimingKind,
                    lyricTime,
                    lyricsAudioLevel,
                    reusableSnapshot.Cover,
                    reusableSnapshot.Title,
                    reusableSnapshot.Artist,
                    active,
                    showDesktopCaptions,
                    null,
                    seekGeneration);
            }
        }

        void PublishDiagnostics(PlaybackSnapshot snap, bool isLocal, bool active, int lineIndex, int wordIndex)
        {
            string manualStateLabel = "Yok";
            if (HasInSessionManualFor(activeTrack))
                manualStateLabel = sessionManualUnsaved ? "Oturumda aktif (diske kaydedilemedi)" : "Aktif (Manuel LRC)";
            else if (lastManualStatus == ManualCacheStatus.Invalid)
                manualStateLabel = "Diskte bozuk/geçersiz dosya bulundu (yedek kullanıldı)";
            else if (lastManualStatus == ManualCacheStatus.TemporarilyUnavailable || lastManualStatus == ManualCacheStatus.AccessDenied)
                manualStateLabel = "Erişilemiyor / kilitli (geçici)";

            string confLabel = "—";
            if (currentLyrics != null && currentLyrics.HasSyncedLines)
            {
                if (currentLyrics.MatchConfidence == LyricMatchConfidence.High) confLabel = "Yüksek";
                else if (currentLyrics.MatchConfidence == LyricMatchConfidence.Medium) confLabel = "Orta";
                else if (currentLyrics.MatchConfidence == LyricMatchConfidence.Low) confLabel = "Düşük";
                else confLabel = currentLyrics.CacheKind == LyricCacheKind.Online
                    ? "Önbellek (güven kaydı yok)" : "Manuel / Yerel";
            }

            string cacheKindLabel = "";
            if (currentLyrics != null)
            {
                if (currentLyrics.CacheKind == LyricCacheKind.Manual) cacheKindLabel = "Manuel";
                else if (currentLyrics.CacheKind == LyricCacheKind.Online) cacheKindLabel = currentLyrics.IsFromCache ? "Önbellek" : "Çevrimiçi";
                else if (currentLyrics.CacheKind == LyricCacheKind.Local) cacheKindLabel = "Yerel LRC";
            }

            window.UpdateLyricsDiagnostics(new LyricsDiagnosticsInfo
            {
                IsLocalDemo = isLocal,
                SpotifyRunning = !isLocal && spotify.IsSpotifyProcessRunning(),
                ActiveMediaSession = !isLocal && spotify.HasSession,
                TrackName = snap.Title + (string.IsNullOrWhiteSpace(snap.Artist) ? "" : " — " + snap.Artist),
                TrackDurationSec = snap.Duration,
                MediaClockUpdating = active,
                LyricsFound = currentLyrics != null && (currentLyrics.HasSyncedLines || currentLyrics.TimingKind == LyricTimingKind.PlainText || currentLyrics.TimingKind == LyricTimingKind.Instrumental),
                ProviderName = currentLyrics != null && !string.IsNullOrWhiteSpace(currentLyrics.ProviderName) ? currentLyrics.ProviderName : (currentLyrics != null ? currentLyrics.SourceLabel : "—"),
                CacheKindLabel = cacheKindLabel,
                MatchConfidenceLabel = confLabel,
                TimingKindLabel = currentLyrics != null ? currentLyrics.TimingSummaryLabel(activeEstimatedWords) : "Söz bulunamadı",
                EstimatedActive = activeEstimatedWords,
                ManualStatusLabel = manualStateLabel,
                GlobalOffsetMs = lighting.GlobalLyricOffsetMs,
                DeviceOffsetMs = CurrentDeviceOffsetMs(),
                TrackOffsetMs = trackOffsetMs,
                TrackGeneration = snap.TrackGeneration,
                ReportedMediaPositionSec = snap.ReportedPosition,
                EstimatedMediaPositionSec = snap.Position,
                ObservationAgeMs = snap.ObservationAgeMs,
                ClockDriftMs = snap.ClockDriftMs,
                AppliedCorrectionMs = snap.AppliedCorrectionMs,
                EffectiveLyricTimeSec = snap.EffectiveLyricTime,
                WordProgress = currentLyrics != null && lineIndex >= 0 && lineIndex < activeRenderLines.Count && wordIndex >= 0 && activeRenderLines[lineIndex].Words != null && wordIndex < activeRenderLines[lineIndex].Words.Length
                    ? Math.Max(0, Math.Min(1, (snap.EffectiveLyricTime - activeRenderLines[lineIndex].Words[wordIndex].At) / Math.Max(0.05, (double.IsInfinity(activeRenderLines[lineIndex].Words[wordIndex].End) ? activeRenderLines[lineIndex].Words[wordIndex].At + 0.6 : activeRenderLines[lineIndex].Words[wordIndex].End) - activeRenderLines[lineIndex].Words[wordIndex].At)))
                    : 0,
                DisplayRole = string.IsNullOrEmpty(lighting.DualChoreographyMode) ? "Primary" : lighting.DualChoreographyMode,
                TechnicalErrorDetail = string.IsNullOrWhiteSpace(lastLyricsErrorDetail) && currentLyrics != null ? currentLyrics.LastErrorDetail : lastLyricsErrorDetail,
                HttpStatusCode = lastHttpStatusCode,
                LookupStatus = lastLookupStep,
                CacheHit = lastCacheHit,
                CandidatesChecked = lastCandidatesChecked,
                ActiveLineIndex = lineIndex,
                ActiveWordIndex = wordIndex,
                RendererState = theater != null ? "Sahne (" + LyricFrameContext.GetStyleDisplayName(currentStyle) + ")" : LyricFrameContext.GetStyleDisplayName(currentStyle),
                ExecutablePath = AppVersionInfo.ExecutablePath,
                VersionLabel = AppVersionInfo.Version + " (" + AppVersionInfo.BuildId + ")",
                Alternatives = lastOnlineAlternatives
            });

            int dispCount = multiDisplay.CurrentTopology != null && multiDisplay.CurrentTopology.AllDisplays != null
                ? Math.Max(1, multiDisplay.CurrentTopology.AllDisplays.Count)
                : 1;
            window.UpdatePerformanceTelemetry(
                dispCount,
                lighting.QualityTier,
                qualityController.CurrentAutoTier,
                lighting.FpsLimit,
                qualityController.LastAvgRenderMs,
                qualityController.LastP95RenderMs,
                qualityController.LastP99RenderMs,
                qualityController.LastAvgFrameIntervalMs,
                qualityController.LastP95FrameIntervalMs);
        }

        public void Dispose()
        {
            closing = true;
            UpdateRenderingSubscription(false);
            CancelPendingLyrics();
            if (saveTimer.IsEnabled) SaveLighting();
            sync.Stop();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            if (theater != null)
            {
                theater.Close();
                theater = null;
            }
            multiDisplay.Dispose();
            if (miniPlayer != null) { miniPlayer.Close(); miniPlayer = null; }
            if (trayFlyout != null) { trayFlyout.Close(); trayFlyout = null; }
            spotify.Dispose();
            localAudio.Dispose();
            audioService.Dispose();
            overlay.Close();
        }
    }
}
