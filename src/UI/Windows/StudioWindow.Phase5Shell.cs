using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using Ahenk.App;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Theme;

namespace Ahenk.UI.Windows
{
    internal sealed partial class StudioWindow : Window
    {
        readonly AuroraAmbientBackground auroraBg = new AuroraAmbientBackground();
        readonly OnboardingOverlay onboardingOverlay = new OnboardingOverlay();
        readonly Rim lightingStudioPreview = new Rim();

        readonly Grid rootShellGrid = new Grid();
        readonly ColumnDefinition navColumn = new ColumnDefinition();
        readonly ColumnDefinition rightPanelColumn = new ColumnDefinition();

        readonly Border leftNavRail = new Border();
        readonly Border rightQuickPanel = new Border();
        readonly List<Button> navButtons = new List<Button>();
        readonly List<TextBlock> navLabels = new List<TextBlock>();
        readonly List<Path> navIcons = new List<Path>();
        readonly List<Border> navActiveBars = new List<Border>();
        readonly FrameworkElement[] mainPages = new FrameworkElement[7];
        readonly StackPanel topStageButtonsGroup = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        readonly Ellipse navSpotifyDot = new Ellipse { Width = 7, Height = 7, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock navSpotifyTitle = new TextBlock { Text = "Spotify Bekleniyor", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary) };
        readonly TextBlock navSpotifySub = new TextBlock { Text = "Masaüstü medya oturumu hazır", FontSize = 10.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextMuted), TextWrapping = TextWrapping.Wrap };
        readonly WrapPanel displayProfilesWrap = new WrapPanel { Margin = new Thickness(0, 6, 0, 2) };
        readonly TextBox displayProfileNameBox = new TextBox { Width = 175, Height = 28 };

        readonly TextBlock topSourcePillText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        readonly Ellipse topSourcePillDot = new Ellipse { Width = 7, Height = 7, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly Button panelToggleBtn = new Button();
        readonly Button navCollapseBtn = new Button();
        readonly Button topMiniPlayerBtn = new Button();
        readonly Button topPanoramaBtn = new Button();

        // Now Playing Page 0 additions
        readonly Button nowPlayingRetrySaveBtn = new Button { Content = "Tekrar Kaydet", Visibility = Visibility.Collapsed };
        readonly WrapPanel quickScenesStrip = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        readonly Border lyricsStatusBanner = new Border();
        readonly Border appNotificationBar = new Border { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 12), Padding = new Thickness(12, 8, 12, 8), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1) };
        readonly TextBlock appNotifMessage = new TextBlock { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock appNotifDetail = new TextBlock { FontSize = 11, Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
        readonly Button appNotifDetailsBtn = new Button { Content = "Ayrıntılar", Padding = new Thickness(8, 3, 8, 3), FontSize = 11, Visibility = Visibility.Collapsed, Margin = new Thickness(8, 0, 0, 0) };
        readonly Button appNotifCloseBtn = new Button { Content = "×", Padding = new Thickness(6, 1, 6, 1), FontSize = 13, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Margin = new Thickness(6, 0, 0, 0), ToolTip = "Bildirimi kapat" };
        AppNotification latestNotification;

        internal AppNotification LatestNotificationForTest { get { return latestNotification; } }
        internal LyricsStatusKind CurrentLyricsStatusKindForTest { get { return currentLyricsStatus; } }

        public void ShowNotification(AppNotification note)
        {
            if (note == null || string.IsNullOrWhiteSpace(note.Message))
            {
                ClearNotification();
                return;
            }
            latestNotification = note;
            Color accent = note.Severity == NotificationSeverity.Error ? AhenkTokens.Error
                : (note.Severity == NotificationSeverity.Warning ? AhenkTokens.Warning
                : (note.Severity == NotificationSeverity.Success ? AhenkTokens.Success : AhenkTokens.DefaultAccent));
            appNotificationBar.Background = AhenkDesignSystem.FrozenBrush(Color.FromRgb(18, 22, 31), 0.94);
            appNotificationBar.BorderBrush = AhenkDesignSystem.FrozenBrush(accent, 0.65);
            appNotifMessage.Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary);
            appNotifMessage.Text = note.Message;
            bool hasDetail = !string.IsNullOrWhiteSpace(note.Detail);
            appNotifDetail.Text = note.Detail ?? "";
            appNotifDetail.Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary);
            appNotifDetail.Visibility = Visibility.Collapsed;
            appNotifDetailsBtn.Visibility = hasDetail ? Visibility.Visible : Visibility.Collapsed;
            appNotificationBar.Visibility = Visibility.Visible;
        }

        public void ClearNotification()
        {
            latestNotification = null;
            appNotificationBar.Visibility = Visibility.Collapsed;
            appNotifDetail.Visibility = Visibility.Collapsed;
        }

        // Right Quick Inspector controls (independent of Section 0 quick controls)
        readonly CheckBox rightLightsCheck = new CheckBox();
        readonly CheckBox rightCaptionsCheck = new CheckBox();
        readonly CheckBox pinStyleCheck = new CheckBox();
        readonly CheckBox autoSceneCheck = new CheckBox();
        public event Action SpotifySceneChanged;
        readonly CheckBox rightOnlineCheck = new CheckBox();
        readonly TextBlock rightSongTitle = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock rightSongSource = new TextBlock { FontSize = 11 };
        readonly TextBlock rightSceneBadgeText = new TextBlock { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.DefaultAccent), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
        readonly Image rightCoverThumb = new Image { Stretch = Stretch.UniformToFill };
        Slider rightBriSlider, rightThickSlider, rightGlowSlider, rightMotionSlider, rightSensSlider;
        readonly List<Button> rightModeChips = new List<Button>();
        readonly List<Button> rightStyleChips = new List<Button>();

        // Page 3: Scenes
        readonly WrapPanel scenesGalleryWrap = new WrapPanel();
        readonly TextBox customSceneNameBox = new TextBox { Width = 200, Height = 30 };
        readonly TextBox customSceneDescBox = new TextBox { Width = 260, Height = 30 };
        IList<AhenkScene> cachedScenes = new List<AhenkScene>();
        string currentActiveSceneId = "";

        // Page 4: Displays & AHENK Panorama
        readonly Canvas panoramaDiagramCanvas = new Canvas { Height = 200, ClipToBounds = true };
        readonly WrapPanel monitorSelectionWrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 10) };
        readonly TextBlock panoramaSummaryText = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) };
        readonly TextBlock panoramaStateLabel = new TextBlock { FontSize = 12.5, FontWeight = FontWeights.SemiBold };
        readonly Button startPanoramaBtn = AhenkDesignSystem.CreatePrimaryButton("Panorama Başlat", AhenkTokens.DefaultAccent);
        readonly Button stopPanoramaBtn = AhenkDesignSystem.CreateSecondaryButton("Panoramayı Durdur");
        readonly ComboBox multiDisplayModeCombo = new ComboBox();
        readonly ComboBox panoramaLayoutCombo = new ComboBox();
        readonly ComboBox panoramaAlignCombo = new ComboBox();
        readonly ComboBox panoramaBezelModeCombo = new ComboBox();
        readonly ComboBox panoramaAnchor = new ComboBox();
        readonly ComboBox panoramaDirection = new ComboBox();
        readonly ComboBox panoramaContentCombo = new ComboBox();
        readonly ComboBox surroundBorderCombo = new ComboBox();
        readonly ComboBox surroundPatternCombo = new ComboBox();
        Slider panoramaBezelSlider;
        DisplayTopology latestTopology;
        bool isPanoramaRunning;

        // Page 5: Settings (Aurora BG & Desktop/Onboarding shortcuts)
        readonly ComboBox bgModeCombo = new ComboBox();
        readonly ComboBox directorModeCombo = new ComboBox();
        Slider bgIntensitySlider, bgSpeedSlider, bgDarknessSlider, bgSatSlider;
        readonly CheckBox bgAudioReactiveCheck = new CheckBox();
        readonly CheckBox useDynamicAccentCheck = new CheckBox();
        readonly TextBox bgCustomColorBox = new TextBox { Width = 96, Height = 28, FontFamily = new FontFamily("Consolas"), FontSize = 12 };
        readonly TextBlock diagGpuText = new TextBlock { FontSize = 12, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), Margin = new Thickness(0, 2, 0, 2) };
        readonly TextBlock diagDisplaysText = new TextBlock { FontSize = 12, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), Margin = new Thickness(0, 2, 0, 2) };
        readonly TextBlock diagQualityText = new TextBlock { FontSize = 12, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), Margin = new Thickness(0, 2, 0, 2) };
        readonly TextBlock diagTelemetryText = new TextBlock { FontSize = 12, FontFamily = new FontFamily("Consolas"), Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary), Margin = new Thickness(0, 4, 0, 2), TextWrapping = TextWrapping.Wrap };
        readonly TextBlock diagScopeText = new TextBlock { FontSize = 11, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextMuted), Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap, Text = "Ölçüm kapsamı: WPF CPU/Dispatcher telemetrisi — fiziksel DWM yenileme hızı ölçülmez." };
        readonly Button sceneUndoBtn = AhenkDesignSystem.CreateSecondaryButton("Son Silineni Geri Al");

        int activeNavPage;
        Color currentAccentColor = AhenkTokens.DefaultAccent;

        public event Action StartPanoramaRequested;
        public event Action StopPanoramaRequested;
        public event Action IdentifyDisplaysRequested;
        public event Action RescanDisplaysRequested;
        public event Action DisplayTopologySettingsChanged;
        public event Action<string> SceneSelectedRequested;
        public event Action<string, string> CustomSceneSavedRequested;
        public event Action<string> CustomSceneDeletedRequested;
        public event Action<string> CustomSceneDuplicatedRequested;
        public event Action<string, string> CustomSceneRenamedRequested;
        public event Action CustomSceneUndoRequested;
        public event Action<string> SceneExportRequested;
        public event Action<string> SceneImportRequested;

        public void SetSceneUndoEnabled(bool enabled)
        {
            sceneUndoBtn.IsEnabled = enabled;
        }

        public void UpdatePerformanceTelemetry(int displayCount, string configuredTier, string effectiveTier, double fpsLimit, double avgCpuMs, double p95Ms, double p99Ms, double avgIntervalMs, double p95IntervalMs)
        {
            int tierLevel = RenderCapability.Tier >> 16;
            string tierName = tierLevel >= 2 ? "Tier 2 (Donanım Hızlandırma)" : (tierLevel == 1 ? "Tier 1 (Kısmi)" : "Tier 0 (Yazılım)");
            diagGpuText.Text = "WPF Render Kabiliyeti: " + tierName;
            diagDisplaysText.Text = "Etkin Ekran Sayısı: " + Math.Max(1, displayCount) + "  ·  Hedef FPS: " + (int)Math.Round(fpsLimit);
            diagQualityText.Text = "Kalite Kademesi: " + (configuredTier ?? "Auto") + "  →  Etkin: " + (effectiveTier ?? "Balanced");
            double estFps = avgIntervalMs > 0.1 ? Math.Min(240.0, 1000.0 / avgIntervalMs) : fpsLimit;
            long heapMb = GC.GetTotalMemory(false) / (1024 * 1024);
            diagTelemetryText.Text = string.Format(
                "Tahmini Kare/sn: {0:F1} | CPU Ort: {1:F2} ms · P95: {2:F2} ms · P99: {3:F2} ms | Aralık P95: {4:F1} ms | Bellek: {5} MB",
                estFps, avgCpuMs, p95Ms, p99Ms, p95IntervalMs, heapMb);
        }
        public event Action MiniPlayerRequested;
        public event Action TrayFlyoutRequested;
        public event Action BackgroundSettingsChanged;
        public event Action OnboardingCompletedOrSkipped;
        public event Action<string> DisplayProfileSavedRequested;
        public event Action<string> DisplayProfileAppliedRequested;
        public event Action<string> DisplayProfileDeletedRequested;

        public void SelectNavPage(int pageIndex)
        {
            if (pageIndex < 0) pageIndex = 0;
            if (pageIndex >= mainPages.Length) pageIndex = mainPages.Length - 1;
            activeNavPage = pageIndex;
            if (pageScroll != null) pageScroll.ScrollToTop();

            for (int i = 0; i < mainPages.Length; i++)
            {
                if (mainPages[i] != null)
                    mainPages[i].Visibility = i == activeNavPage ? Visibility.Visible : Visibility.Collapsed;
            }

            if (activeNavPage == 1)
                soundOptions.Visibility = Visibility.Visible;
            else if (activeNavPage == 2)
                wordOptions.Visibility = Visibility.Visible;

            topStageButtonsGroup.Visibility = activeNavPage == 0 ? Visibility.Collapsed : Visibility.Visible;
            UpdateNavHighlights();
            Ahenk.UI.Motion.AhenkMotion.AnimatePageEntrance(mainPages[activeNavPage], boundSettings != null && boundSettings.ReducedMotion);
            if (arrangeAction != null) arrangeAction();
            Raise(PreviewVisibilityChanged);
        }

        internal void SelectNavPageForVisualTest(int pageIndex)
        {
            SelectNavPage(pageIndex);
        }

        public void RefreshScenes(IList<AhenkScene> scenes, string activeSceneId)
        {
            cachedScenes = scenes ?? new List<AhenkScene>();
            currentActiveSceneId = activeSceneId ?? "";
            string activeName = "Özel";
            for (int i = 0; i < cachedScenes.Count; i++)
            {
                if (string.Equals(cachedScenes[i].Id, currentActiveSceneId, StringComparison.OrdinalIgnoreCase))
                {
                    activeName = cachedScenes[i].Name;
                    break;
                }
            }
            rightSceneBadgeText.Text = "Sahne · " + activeName;
            RebuildScenesGallery();
        }

        public void RefreshDisplayTopology(DisplayTopology topology, bool panoramaActive, LightSettings settings)
        {
            latestTopology = topology;
            isPanoramaRunning = panoramaActive;
            RebuildPanoramaDiagram(topology, settings);
            RebuildMonitorSelectionChips(topology, settings);

            if (panoramaStateLabel != null)
            {
                panoramaStateLabel.Text = panoramaActive
                    ? "Durum: AHENK Panorama Aktif (" + (topology != null ? topology.ActiveViewports.Count : 0) + " ekran)"
                    : topology == null || topology.ActiveViewports.Count == 0
                        ? "Bağlı bir ekran seçerek Panorama’yı başlatabilirsin."
                        : "Durum: Hazır — Seçili ekranlara sahneyi yayabilirsiniz";
                panoramaStateLabel.Foreground = AhenkDesignSystem.FrozenBrush(panoramaActive ? AhenkTokens.Success : AhenkTokens.TextSecondary);
            }
            if (startPanoramaBtn != null) startPanoramaBtn.IsEnabled = topology != null && topology.ActiveViewports.Count > 0;
            if (stopPanoramaBtn != null) stopPanoramaBtn.IsEnabled = panoramaActive;
            RebuildDisplayProfilesRow(settings);
        }

        public void OpenOnboarding(IList<DisplayDescriptor> displays, int startStep = 0)
        {
            onboardingOverlay.Open(boundSettings, displays, startStep);
        }

        public void UpdateAuroraBackground(double audioEnergy, double dt, bool reducedMotion)
        {
            if (boundSettings == null || !IsVisible) return;
            auroraBg.ApplyState(
                boundSettings.BackgroundMode,
                boundSettings.BackgroundIntensity,
                boundSettings.BackgroundMotionSpeed,
                boundSettings.BackgroundAudioReactive,
                boundSettings.BackgroundDarkness,
                boundSettings.BackgroundSaturation,
                boundSettings.BackgroundCustomColor,
                reducedMotion || boundSettings.ReducedMotion,
                audioEnergy,
                dt);
        }

        void UpdateDynamicAccent(Color rawPrimary)
        {
            if (boundSettings != null && !boundSettings.UseDynamicAccent)
                currentAccentColor = AhenkTokens.DefaultAccent;
            else
                currentAccentColor = AhenkDesignSystem.ComputeAccessibleAccent(rawPrimary);

            UpdateNavHighlights();
        }

        void UpdateNavHighlights()
        {
            var activeBg = AhenkDesignSystem.FrozenBrush(currentAccentColor, 0.14);
            var activeFg = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary);
            var idleFg = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary);

            for (int i = 0; i < navButtons.Count; i++)
            {
                bool isSel = i == activeNavPage;
                navButtons[i].Background = isSel ? activeBg : Brushes.Transparent;
                navButtons[i].BorderBrush = Brushes.Transparent;
                if (i < navActiveBars.Count)
                {
                    navActiveBars[i].Background = AhenkDesignSystem.FrozenBrush(currentAccentColor);
                    navActiveBars[i].Visibility = isSel ? Visibility.Visible : Visibility.Hidden;
                }
                if (i < navLabels.Count)
                {
                    navLabels[i].Foreground = isSel ? activeFg : idleFg;
                    navLabels[i].FontWeight = isSel ? FontWeights.SemiBold : FontWeights.Normal;
                }
                if (i < navIcons.Count)
                    navIcons[i].Stroke = AhenkDesignSystem.FrozenBrush(isSel ? currentAccentColor : AhenkTokens.TextSecondary);
            }
        }

        void UpdateNavSpotifyStatus(PlaybackSnapshot snap)
        {
            if (snap == null) return;
            Color dotCol;
            if (snap.IsDemo)
            {
                navSpotifyTitle.Text = "Ahenk Demo";
                navSpotifySub.Text = snap.IsPlaying ? "Kıyıda · Oynatılıyor" : "Kıyıda · Duraklatıldı";
                dotCol = AhenkTokens.DefaultAccent;
            }
            else if (snap.IsLocalFile)
            {
                navSpotifyTitle.Text = "Yerel Ses";
                navSpotifySub.Text = snap.IsPlaying ? "Çevrimdışı dosya aktif" : "Duraklatıldı";
                dotCol = AhenkTokens.DefaultAccent;
            }
            else if (!string.IsNullOrEmpty(snap.Key))
            {
                navSpotifyTitle.Text = snap.IsPlaying ? "Spotify Bağlı" : "Spotify Duraklatıldı";
                navSpotifySub.Text = string.IsNullOrEmpty(snap.Title) ? "Oturum etkin" : snap.Title;
                dotCol = snap.IsPlaying ? AhenkTokens.Success : AhenkTokens.Warning;
            }
            else
            {
                navSpotifyTitle.Text = "Spotify Bekleniyor";
                navSpotifySub.Text = "Masaüstü medya oturumu hazır";
                dotCol = AhenkTokens.TextMuted;
            }
            navSpotifyDot.Fill = AhenkDesignSystem.FrozenBrush(dotCol);
        }

        void BuildPhase5Shell(LightSettings lighting)
        {
            editingSettings = lighting != null ? lighting.RightPanelOpen : true;

            Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.BgBase);
            Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary);
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            FontSize = 13.5;

            var outerRoot = new Grid { ClipToBounds = true };
            Content = outerRoot;

            // Layer 0: Cached radial Aurora ambient background
            outerRoot.Children.Add(auroraBg);

            // Layer 1: Dark 3-column Chrome + Navigation + Workspace + Right Panel
            rootShellGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
            rootShellGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            outerRoot.Children.Add(rootShellGrid);

            var topBar = BuildTopChromeBar(lighting);
            Grid.SetRow(topBar, 0);
            rootShellGrid.Children.Add(topBar);

            var bodyGrid = new Grid();
            Grid.SetRow(bodyGrid, 1);
            rootShellGrid.Children.Add(bodyGrid);

            navColumn.Width = new GridLength(lighting != null && lighting.NavCollapsed ? 64 : 218);
            rightPanelColumn.Width = new GridLength(editingSettings ? 285 : 0);
            bodyGrid.ColumnDefinitions.Add(navColumn);
            bodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bodyGrid.ColumnDefinitions.Add(rightPanelColumn);

            BuildLeftNavigationRail(lighting);
            Grid.SetColumn(leftNavRail, 0);
            bodyGrid.Children.Add(leftNavRail);

            // Center Scrollable Page Host
            var centerHost = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(22, 16, 22, 22)
            };
            var centerStack = new StackPanel();
            var notifHeader = new DockPanel();
            var notifBtns = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(notifBtns, Dock.Right);
            appNotifDetailsBtn.Click += delegate
            {
                appNotifDetail.Visibility = appNotifDetail.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            };
            appNotifCloseBtn.Click += delegate { ClearNotification(); };
            notifBtns.Children.Add(appNotifDetailsBtn);
            notifBtns.Children.Add(appNotifCloseBtn);
            notifHeader.Children.Add(notifBtns);
            notifHeader.Children.Add(appNotifMessage);
            var notifBody = new StackPanel();
            notifBody.Children.Add(notifHeader);
            notifBody.Children.Add(appNotifDetail);
            appNotificationBar.Child = notifBody;
            centerStack.Children.Add(appNotificationBar);

            var pagesContainer = new Grid();
            centerStack.Children.Add(pagesContainer);
            centerHost.Content = centerStack;
            pageScroll = centerHost;
            Grid.SetColumn(centerHost, 1);
            bodyGrid.Children.Add(centerHost);

            mainPages[0] = BuildNowPlayingPage(lighting);
            mainPages[1] = BuildLightingStudioPage(lighting);
            mainPages[2] = BuildLyricsStudioPage(lighting);
            mainPages[3] = BuildScenesPage(lighting);
            mainPages[4] = BuildDisplaysPage(lighting);
            mainPages[5] = BuildSettingsPage(lighting);
            mainPages[6] = BuildAboutPage();

            for (int i = 0; i < mainPages.Length; i++)
                pagesContainer.Children.Add(mainPages[i]);

            BuildRightQuickPanel(lighting);
            Grid.SetColumn(rightQuickPanel, 2);
            bodyGrid.Children.Add(rightQuickPanel);

            // Layer 2: Skippable First-run Onboarding Overlay
            Panel.SetZIndex(onboardingOverlay, 50);
            onboardingOverlay.CompletedOrSkipped += delegate
            {
                if (boundSettings != null) boundSettings.OnboardingCompleted = true;
                Raise(OnboardingCompletedOrSkipped);
            };
            onboardingOverlay.SettingsAdjusted += delegate
            {
                RefreshLightingUi(boundSettings, null);
                Raise(LightingChanged);
                Raise(DisplayTopologySettingsChanged);
            };
            outerRoot.Children.Add(onboardingOverlay);

            arrangeAction = delegate
            {
                double effW = ActualWidth > 0 ? ActualWidth : Width;
                double effH = ActualHeight > 0 ? ActualHeight : Height;
                bool veryNarrow = effW < 1110;
                panelToggleBtn.Visibility = veryNarrow ? Visibility.Collapsed : Visibility.Visible;
                navCollapseBtn.Visibility = effW < 900 ? Visibility.Collapsed : Visibility.Visible;
                bool collapseNav = (boundSettings != null && boundSettings.NavCollapsed) || effW < 900;

                navColumn.Width = new GridLength(collapseNav ? 64 : 218);
                for (int i = 0; i < navLabels.Count; i++)
                    navLabels[i].Visibility = collapseNav ? Visibility.Collapsed : Visibility.Visible;

                bool showRight = editingSettings && !veryNarrow && activeNavPage != 1;
                rightPanelColumn.Width = new GridLength(showRight ? 286 : 0);
                rightQuickPanel.Visibility = showRight ? Visibility.Visible : Visibility.Collapsed;

                double side = AlbumSide(effW - navColumn.Width.Value - rightPanelColumn.Width.Value, effH);
                albumAura.MaxWidth = side * 2.05;
                stage.Height = stage.Width = side;
                stageFrame.Height = stageFrame.Width = side;
                sleeve.Height = sleeve.Width = side * .955;
                discTravel = Math.Max(0, Math.Min(side * .43, effW - navColumn.Width.Value - rightPanelColumn.Width.Value - side - 74));
                PositionVinyl();
                jacket.Outgoing.Width = jacket.Outgoing.Height = side;
                cover.Width = cover.Height = record.Width = record.Height = side;
                stage.Clip = new RectangleGeometry(new Rect(0, 0, side, side), 20, 20);
            };

            SizeChanged += delegate { if (arrangeAction != null) arrangeAction(); };
            StateChanged += delegate
            {
                rootShellGrid.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
            };

            SelectNavPage(0);
            arrangeAction();
        }

        Border BuildTopChromeBar(LightSettings lighting)
        {
            var bar = new Border
            {
                Height = 46,
                Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.BgDeep, 0.72),
                BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle, 0.55),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(14, 0, 10, 0)
            };

            var dock = new DockPanel();
            bar.Child = dock;

            var rightTools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            WindowChrome.SetIsHitTestVisibleInChrome(rightTools, true);
            DockPanel.SetDock(rightTools, Dock.Right);
            dock.Children.Add(rightTools);

            var wordsStageQuick = CreateChromeActionButton("Söz Sahnesi", AhenkIcons.Lyrics, delegate { Raise(OpenWordsStageRequested); });
            var albumStageQuick = CreateChromeActionButton("Albüm Sahnesi", AhenkIcons.Fullscreen, delegate { Raise(OpenAlbumStageRequested); });
            topPanoramaBtn.Content = BuildIconLabelRow(AhenkIcons.Panorama, "Panorama", 13, AhenkTokens.TextPrimary);
            StyleChromeButton(topPanoramaBtn);
            topPanoramaBtn.Click += delegate { Raise(StartPanoramaRequested); };

            topMiniPlayerBtn.Content = AhenkDesignSystem.CreateVectorIcon(AhenkIcons.MiniPlayer, 14, AhenkTokens.TextPrimary);
            topMiniPlayerBtn.ToolTip = "Mini Oynatıcı";
            StyleChromeIconButton(topMiniPlayerBtn);
            topMiniPlayerBtn.Click += delegate { Raise(MiniPlayerRequested); };

            panelToggleBtn.Content = AhenkDesignSystem.CreateVectorIcon(AhenkIcons.PanelRight, 14, AhenkTokens.TextPrimary);
            panelToggleBtn.ToolTip = "Hızlı Kontrol Panelini Aç / Kapat";
            StyleChromeIconButton(panelToggleBtn);
            panelToggleBtn.Click += delegate
            {
                editingSettings = !editingSettings;
                if (boundSettings != null) boundSettings.RightPanelOpen = editingSettings;
                if (arrangeAction != null) arrangeAction();
                Raise(LightingChanged);
                Raise(PreviewVisibilityChanged);
            };

            var minBtn = CreateWindowCaptionBtn(AhenkIcons.Minimize, "Simge Durumuna Küçült", delegate { WindowState = WindowState.Minimized; });
            var maxBtn = CreateWindowCaptionBtn(AhenkIcons.Maximize, "Ekranı Kapla / Geri Yükle", delegate
            {
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            });
            var closeBtn = CreateWindowCaptionBtn(AhenkIcons.Close, "Sistem Tepsisine Gizle", delegate { Close(); });

            rightTools.Children.Add(topStageButtonsGroup);
            topStageButtonsGroup.Children.Add(wordsStageQuick);
            topStageButtonsGroup.Children.Add(albumStageQuick);
            topStageButtonsGroup.Children.Add(topPanoramaBtn);
            rightTools.Children.Add(topMiniPlayerBtn);
            rightTools.Children.Add(panelToggleBtn);
            rightTools.Children.Add(new Border { Width = 1, Height = 18, Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle), Margin = new Thickness(6, 0, 6, 0) });
            rightTools.Children.Add(minBtn);
            rightTools.Children.Add(maxBtn);
            rightTools.Children.Add(closeBtn);
            var shortcuts = new[] { wordsStageQuick, albumStageQuick, topPanoramaBtn };
            var captions = new[] { "Söz Sahnesi", "Albüm Sahnesi", "Panorama" };
            var symbols = new[] { AhenkIcons.Lyrics, AhenkIcons.Fullscreen, AhenkIcons.Panorama };
            var fullLabels = new object[shortcuts.Length];
            var compactIcons = new object[shortcuts.Length];
            for (int i = 0; i < shortcuts.Length; i++)
            {
                fullLabels[i] = shortcuts[i].Content;
                compactIcons[i] = AhenkDesignSystem.CreateVectorIcon(symbols[i], 13, AhenkTokens.TextPrimary);
                shortcuts[i].ToolTip = captions[i];
                System.Windows.Automation.AutomationProperties.SetName(shortcuts[i], captions[i]);
            }
            SizeChanged += delegate {
                for (int i = 0; i < shortcuts.Length; i++)
                    shortcuts[i].Content = ActualWidth < 820 ? compactIcons[i] : fullLabels[i];
                
            };

            var leftBrand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            WindowChrome.SetIsHitTestVisibleInChrome(leftBrand, true);
            navCollapseBtn.Content = AhenkDesignSystem.CreateVectorIcon("M 4,6 L 20,6 M 4,12 L 20,12 M 4,18 L 20,18", 15, AhenkTokens.TextSecondary);
            navCollapseBtn.ToolTip = "Gezinme Menüsünü Daralt / Genişlet";
            StyleChromeIconButton(navCollapseBtn);
            navCollapseBtn.Margin = new Thickness(0, 0, 10, 0);
            navCollapseBtn.Click += delegate
            {
                if (boundSettings != null) boundSettings.NavCollapsed = !boundSettings.NavCollapsed;
                if (arrangeAction != null) arrangeAction();
                Raise(LightingChanged);
            };
            leftBrand.Children.Add(navCollapseBtn);
            leftBrand.Children.Add(AhenkDesignSystem.CreateVectorIcon(AhenkIcons.WaveLogo, 20, AhenkTokens.DefaultAccent, 2.2));
            leftBrand.Children.Add(new TextBlock
            {
                Text = "AHENK",
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                Margin = new Thickness(8, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            });

            topSourcePillDot.Fill = AhenkDesignSystem.FrozenBrush(AhenkTokens.DefaultAccent);
            topSourcePillText.Text = "BEKLEMEDE";
            topSourcePillText.Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary);
            var pillRow = new StackPanel { Orientation = Orientation.Horizontal };
            pillRow.Children.Add(topSourcePillDot);
            pillRow.Children.Add(topSourcePillText);
            var sourceBadge = new Border
            {
                Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.SurfacePrimary, 0.85),
                BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle, 0.8),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(10, 3, 10, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Child = pillRow
            };
            leftBrand.Children.Add(sourceBadge);
            SizeChanged += delegate { sourceBadge.Visibility = ActualWidth < 610 ? Visibility.Collapsed : Visibility.Visible; };

            dock.Children.Add(leftBrand);
            return bar;
        }

        void BuildLeftNavigationRail(LightSettings lighting)
        {
            leftNavRail.Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.BgDeep, 0.58);
            leftNavRail.BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle, 0.50);
            leftNavRail.BorderThickness = new Thickness(0, 0, 1, 0);
            leftNavRail.Padding = new Thickness(10, 14, 10, 14);

            var dock = new DockPanel();
            leftNavRail.Child = dock;

            var bottomHint = new Border
            {
                Background = AhenkDesignSystem.FrozenBrush(Color.FromRgb(16, 20, 27), 0.72),
                BorderBrush = AhenkDesignSystem.FrozenBrush(Color.FromArgb(30, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(11, 9, 11, 9),
                Margin = new Thickness(0, 12, 0, 0)
            };
            var bhStack = new StackPanel();
            var bhTopRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2) };
            navSpotifyDot.Fill = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextMuted);
            bhTopRow.Children.Add(navSpotifyDot);
            bhTopRow.Children.Add(navSpotifyTitle);
            bhStack.Children.Add(bhTopRow);
            navSpotifySub.TextTrimming = TextTrimming.CharacterEllipsis;
            bhStack.Children.Add(navSpotifySub);
            bottomHint.Child = bhStack;
            navLabels.Add(navSpotifyTitle);
            bottomHint.SetBinding(VisibilityProperty, new System.Windows.Data.Binding("Visibility") { Source = navSpotifyTitle });
            navLabels.Add(navSpotifySub);
            DockPanel.SetDock(bottomHint, Dock.Bottom);
            dock.Children.Add(bottomHint);

            var itemsPanel = new StackPanel();
            dock.Children.Add(itemsPanel);

            string[] names = new[] { "Şimdi Çalıyor", "Işık Stüdyosu", "Şarkı Sözleri", "Sahneler", "Ekranlar", "Ayarlar", "Hakkında" };
            string[] icons = new[]
            {
                AhenkIcons.NowPlaying,
                AhenkIcons.Lighting,
                AhenkIcons.Lyrics,
                AhenkIcons.Scenes,
                AhenkIcons.Displays,
                AhenkIcons.Settings,
                AhenkIcons.Info
            };

            navButtons.Clear();
            navIcons.Clear();
            navActiveBars.Clear();
            var labelRefs = new List<TextBlock>();

            for (int i = 0; i < names.Length; i++)
            {
                int pageIdx = i;
                var activeBar = new Border
                {
                    Width = 3,
                    Height = 18,
                    CornerRadius = new CornerRadius(2),
                    Margin = new Thickness(0, 0, 9, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = Visibility.Hidden
                };
                var icon = AhenkDesignSystem.CreateVectorIcon(icons[i], 18, AhenkTokens.TextSecondary);
                icon.Margin = new Thickness(0, 0, 12, 0);
                var lbl = new TextBlock
                {
                    Text = names[i],
                    FontSize = 14.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary)
                };
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(activeBar);
                row.Children.Add(icon);
                row.Children.Add(lbl);

                var btn = new Button
                {
                    Content = row,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Background = Brushes.Transparent,
                    BorderBrush = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(8, 10, 12, 10),
                    Margin = new Thickness(0, 0, 0, 4)
                };
                btn.Click += delegate { SelectNavPage(pageIdx); };

                navButtons.Add(btn);
                navIcons.Add(icon);
                navActiveBars.Add(activeBar);
                labelRefs.Add(lbl);
                navLabels.Add(lbl);
                itemsPanel.Children.Add(btn);
            }

            navLabels.Clear();
            for (int i = 0; i < labelRefs.Count; i++) navLabels.Add(labelRefs[i]);
            navLabels.Add(navSpotifyTitle);
            bottomHint.SetBinding(VisibilityProperty, new System.Windows.Data.Binding("Visibility") { Source = navSpotifyTitle });
            navLabels.Add(navSpotifySub);
        }

        FrameworkElement BuildLightingStudioPage(LightSettings lighting)
        {
            var stack = new StackPanel();
            var hdr = new TextBlock
            {
                Text = "Işık Stüdyosu",
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                Margin = new Thickness(0, 0, 0, 12)
            };
            stack.Children.Add(hdr);

            var previewFrame = new Border
            {
                Height = 214,
                CornerRadius = new CornerRadius(16),
                Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.BgDeep, 0.90),
                BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 0, 16),
                ClipToBounds = true
            };
            var previewOverlayGrid = new Grid();
            previewOverlayGrid.Children.Add(lightingStudioPreview);
            previewOverlayGrid.Children.Add(new TextBlock
            {
                Text = "CANLI KENAR IŞIĞI ÖNİZLEMESİ",
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextMuted),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            previewFrame.Child = previewOverlayGrid;
            stack.Children.Add(previewFrame);

            var card = AhenkDesignSystem.CreateGlassPanel(16);
            card.Padding = new Thickness(18);
            BuildLightingPanel(soundOptions, lighting);
            card.Child = soundOptions;
            stack.Children.Add(card);
            return stack;
        }

        FrameworkElement BuildLyricsStudioPage(LightSettings lighting)
        {
            var stack = new StackPanel();
            var hdr = new TextBlock
            {
                Text = "Şarkı Sözleri Stüdyosu",
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                Margin = new Thickness(0, 0, 0, 12)
            };
            stack.Children.Add(hdr);

            var card = AhenkDesignSystem.CreateGlassPanel(16);
            card.Padding = new Thickness(18);
            BuildLyricsPanel(wordOptions, lighting);
            card.Child = wordOptions;
            stack.Children.Add(card);
            return stack;
        }

        FrameworkElement BuildScenesPage(LightSettings lighting)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = "Sahne koleksiyonu",
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                Margin = new Thickness(0, 0, 0, 6)
            });
            stack.Children.Add(new TextBlock
            {
                Text = "Hareketi önizlemek için imleci sahnenin üzerine getir.",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary),
                Margin = new Thickness(0, 0, 0, 16)
            });

            scenesGalleryWrap.SizeChanged += delegate { FitSceneCards(); };
            stack.Children.Add(scenesGalleryWrap);

            // Custom scene creation box
            var saveCard = new StackPanel();
            saveCard.Children.Add(new TextBlock
            {
                Text = "Mevcut Ayarları Yeni Sahne Olarak Kaydet",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                Margin = new Thickness(0, 0, 0, 8)
            });
            var row = new WrapPanel();
            row.Children.Add(new TextBlock { Text = "Ad:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 6), Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary) });
            customSceneNameBox.Margin = new Thickness(0, 0, 10, 6);
            row.Children.Add(customSceneNameBox);
            row.Children.Add(new TextBlock { Text = "Açıklama:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 6), Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary) });
            customSceneDescBox.Margin = new Thickness(0, 0, 10, 6);
            row.Children.Add(customSceneDescBox);
            var saveBtn = AhenkDesignSystem.CreatePrimaryButton("Sahneyi Kaydet", AhenkTokens.DefaultAccent);
            saveBtn.Margin = new Thickness(0, 0, 0, 6);
            saveBtn.Click += delegate
            {
                string n = (customSceneNameBox.Text ?? "").Trim();
                if (string.IsNullOrEmpty(n)) n = "Özel Sahne";
                string d = (customSceneDescBox.Text ?? "").Trim();
                if (CustomSceneSavedRequested != null) CustomSceneSavedRequested(n, d);
                customSceneNameBox.Text = "";
                customSceneDescBox.Text = "";
            };
            row.Children.Add(saveBtn);
            sceneUndoBtn.Padding = new Thickness(10, 6, 10, 6);
            sceneUndoBtn.Margin = new Thickness(8, 0, 0, 6);
            sceneUndoBtn.IsEnabled = false;
            sceneUndoBtn.Click += delegate { if (CustomSceneUndoRequested != null) CustomSceneUndoRequested(); };
            row.Children.Add(sceneUndoBtn);
            var importSceneBtn = AhenkDesignSystem.CreateSecondaryButton("Panodan İçe Aktar");
            importSceneBtn.Padding = new Thickness(10, 6, 10, 6);
            importSceneBtn.Margin = new Thickness(8, 0, 0, 6);
            importSceneBtn.Click += delegate
            {
                string raw = "";
                try { if (Clipboard.ContainsText()) raw = Clipboard.GetText(); }
                catch (Exception) { }
                if (SceneImportRequested != null) SceneImportRequested(raw ?? "");
            };
            row.Children.Add(importSceneBtn);
            saveCard.Children.Add(row);

            var formBorder = AhenkDesignSystem.CreateGlassPanel(14);
            formBorder.Padding = new Thickness(16);
            formBorder.Margin = new Thickness(0, 16, 0, 0);
            formBorder.Child = saveCard;
            stack.Children.Add(formBorder);
            return stack;
        }

        FrameworkElement BuildDisplaysPage(LightSettings lighting)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = "Ekranlar & AHENK Panorama",
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                Margin = new Thickness(0, 0, 0, 6)
            });
            stack.Children.Add(new TextBlock
            {
                Text = "Birden fazla fiziksel ekranı tek bir kesintisiz söz, atmosfer ve çevresel ışık sahnesine dönüştürün.",
                FontSize = 13,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary),
                Margin = new Thickness(0, 0, 0, 14)
            });

            // Topology diagram card
            var diagramStack = new StackPanel();
            var topStatusRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            panoramaStateLabel.Text = "Durum: Hazır";
            topStatusRow.Children.Add(panoramaStateLabel);
            diagramStack.Children.Add(topStatusRow);

            var diagramBox = new Border
            {
                Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.BgDeep, 0.90),
                BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10),
                Child = panoramaDiagramCanvas
            };
            diagramStack.Children.Add(diagramBox);
            diagramStack.Children.Add(panoramaSummaryText);
            diagramStack.Children.Add(new TextBlock { Text = "Aktif Panorama / Çoklu Ekran Seçimi:", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 4) });
            diagramStack.Children.Add(monitorSelectionWrap);

            var btnRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            AddButton(btnRow, new Button(), "Tümünü Seç", delegate { SelectAllDisplaysForPanorama(true); });
            AddButton(btnRow, new Button(), "Seçimi Temizle", delegate { SelectAllDisplaysForPanorama(false); });
            AddButton(btnRow, new Button(), "Yalnızca Birincil", delegate { SelectOnlyPrimaryForPanorama(); });
            AddButton(btnRow, new Button(), "Ekranları Tanımla", delegate { Raise(IdentifyDisplaysRequested); });
            AddButton(btnRow, new Button(), "Yeniden Tara", delegate { Raise(RescanDisplaysRequested); });
            AddButton(btnRow, new Button(), "Düzeni Kaydet", delegate { Raise(DisplayTopologySettingsChanged); Raise(LightingChanged); });
            startPanoramaBtn.Margin = new Thickness(0, 0, 8, 8);
            startPanoramaBtn.Click += delegate { Raise(StartPanoramaRequested); };
            btnRow.Children.Add(startPanoramaBtn);
            stopPanoramaBtn.Margin = new Thickness(0, 0, 8, 8);
            stopPanoramaBtn.Click += delegate { Raise(StopPanoramaRequested); };
            btnRow.Children.Add(stopPanoramaBtn);
            diagramStack.Children.Add(btnRow);

            diagramStack.Children.Add(new TextBlock { Text = "Kayıtlı Ekran Düzeni Profilleri:", FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4), Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary) });
            var profileSaveRow = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
            displayProfileNameBox.Margin = new Thickness(0, 0, 8, 4);
            profileSaveRow.Children.Add(displayProfileNameBox);
            var saveProfileBtn = AhenkDesignSystem.CreateSecondaryButton("Düzen Profilini Kaydet");
            saveProfileBtn.Padding = new Thickness(10, 5, 10, 5);
            saveProfileBtn.Margin = new Thickness(0, 0, 0, 4);
            saveProfileBtn.Click += delegate
            {
                string n = (displayProfileNameBox.Text ?? "").Trim();
                if (DisplayProfileSavedRequested != null) DisplayProfileSavedRequested(n);
                displayProfileNameBox.Text = "";
            };
            profileSaveRow.Children.Add(saveProfileBtn);
            diagramStack.Children.Add(profileSaveRow);
            diagramStack.Children.Add(displayProfilesWrap);
            RebuildDisplayProfilesRow(lighting);

            var diagCard = AhenkDesignSystem.CreateGlassPanel(16);
            diagCard.Padding = new Thickness(18);
            diagCard.Margin = new Thickness(0, 0, 0, 16);
            diagCard.Child = diagramStack;
            stack.Children.Add(diagCard);

            // Multi-display layout & surround controls
            var opts = new StackPanel();
            AddLabeledCombo(opts, "Çoklu Ekran Modu", multiDisplayModeCombo, new[]
            {
                new KeyValuePair<string, string>("Panorama (Tek Kesintisiz Sahne)", "Panorama"),
                new KeyValuePair<string, string>("Mirror (Eşzamanlı Ayna)", "Mirror"),
                new KeyValuePair<string, string>("Studio (Kapak + Söz + Ortam)", "Studio"),
                new KeyValuePair<string, string>("Hybrid (Kapak + Odak + Ortam)", "Hybrid"),
                new KeyValuePair<string, string>("Focus (Merkez Odak + Yan Işık)", "Focus"),
                new KeyValuePair<string, string>("SideDisplays (Yalnız Harici Ekranlar)", "SideDisplays")
            }, lighting != null ? lighting.MultiDisplayMode : "Panorama", tag =>
            {
                if (boundSettings != null) { boundSettings.MultiDisplayMode = tag; Raise(DisplayTopologySettingsChanged); }
            });

            AddLabeledCombo(opts, "Panorama Yerleşim Modu", panoramaLayoutCombo, new[]
            {
                new KeyValuePair<string, string>("Kompakt Birleşik (Boşluksuz 1+3 vb.)", "Compact"),
                new KeyValuePair<string, string>("Fiziksel Konum (Masaüstü Koordinatı)", "Physical")
            }, lighting != null ? lighting.PanoramaLayoutMode : "Compact", tag =>
            {
                if (boundSettings != null) { boundSettings.PanoramaLayoutMode = tag; Raise(DisplayTopologySettingsChanged); }
            });

            AddLabeledCombo(opts, "Dikey Hizalama", panoramaAlignCombo, new[]
            {
                new KeyValuePair<string, string>("Orta (Center)", "Center"),
                new KeyValuePair<string, string>("Üst (Top)", "Top"),
                new KeyValuePair<string, string>("Alt (Bottom)", "Bottom")
            }, lighting != null ? lighting.PanoramaAlignment : "Center", tag =>
            {
                if (boundSettings != null) { boundSettings.PanoramaAlignment = tag; Raise(DisplayTopologySettingsChanged); }
            });

            AddLabeledCombo(opts, "Çerçeve (Bezel) Telafisi", panoramaBezelModeCombo, new[]
            {
                new KeyValuePair<string, string>("Çerçeve Arkasını Gizle (HideBehindBezel)", "HideBehindBezel"),
                new KeyValuePair<string, string>("Kesintisiz Akıt (Continuous)", "Continuous")
            }, lighting != null ? lighting.PanoramaBezelMode : "HideBehindBezel", tag =>
            {
                if (boundSettings != null) { boundSettings.PanoramaBezelMode = tag; Raise(DisplayTopologySettingsChanged); }
            });

            panoramaBezelSlider = AddLightSlider(opts, "Çerçeve Boşluğu (Bezel Gap)", 0, 200, lighting != null ? lighting.PanoramaBezelPx : 0, " px", v =>
            {
                if (boundSettings != null) { boundSettings.PanoramaBezelPx = (int)Math.Round(v); Raise(DisplayTopologySettingsChanged); }
            });

            AddLabeledCombo(opts, "Constellation • Aktif kelimenin odağı", panoramaAnchor, new[]
            {
                new KeyValuePair<string,string>("Birleşik alanın merkezi", "Center"),
                new KeyValuePair<string,string>("Seçili birincil ekran veya ortadaki", "Primary"),
                new KeyValuePair<string,string>("İlk seçili ekran", "First"),
                new KeyValuePair<string,string>("Ortadaki ekran", "Middle"),
                new KeyValuePair<string,string>("Son seçili ekran", "Last")
            }, lighting == null ? "Center" : lighting.PanoramaAnchor ?? "Center", value =>
            {
                if (boundSettings == null) return;
                boundSettings.PanoramaAnchor = value;
                Raise(DisplayTopologySettingsChanged);
                Raise(LightingChanged);
            });
            AddLabeledCombo(opts, "Constellation • Söz akışı", panoramaDirection, new[]
            {
                new KeyValuePair<string,string>("Ekran düzenine göre", "Auto"),
                new KeyValuePair<string,string>("Sağdan sola", "Left"),
                new KeyValuePair<string,string>("Soldan sağa", "Right"),
                new KeyValuePair<string,string>("Aşağıdan yukarı", "Up"),
                new KeyValuePair<string,string>("Yukarıdan aşağı", "Down")
            }, lighting != null ? lighting.PanoramaFlowDirection : "Auto", value =>
            {
                if (boundSettings == null) return;
                boundSettings.PanoramaFlowDirection = value;
                Raise(DisplayTopologySettingsChanged);
                Raise(LightingChanged);
            });
            AddLabeledCombo(opts, "Panorama İçerik Modu", panoramaContentCombo, new[]
            {
                new KeyValuePair<string, string>("Yalnızca Şarkı Sözleri (LyricsOnly)", "LyricsOnly"),
                new KeyValuePair<string, string>("Sözler + Albüm Kapağı (LyricsAndCover)", "LyricsAndCover"),
                new KeyValuePair<string, string>("Odak Albüm Sahnesi (AlbumHero)", "AlbumHero")
            }, lighting != null ? lighting.PanoramaFocusMode : "LyricsOnly", tag =>
            {
                if (boundSettings != null) { boundSettings.PanoramaFocusMode = tag; Raise(DisplayTopologySettingsChanged); }
            });

            AddLabeledCombo(opts, "Panorama • Işık akışı", surroundPatternCombo, new[]
            {
                new KeyValuePair<string,string>("Yavaş renk geçişi", "MovingGradient"),
                new KeyValuePair<string,string>("Soldan sağa", "LeftToRight"),
                new KeyValuePair<string,string>("Sağdan sola", "RightToLeft"),
                new KeyValuePair<string,string>("Merkezden iki yana", "CenterOutward"),
                new KeyValuePair<string,string>("Dıştan merkeze", "OutsideInward"),
                new KeyValuePair<string,string>("Dairesel çevre akışı", "CircularPerimeter"),
                new KeyValuePair<string,string>("Aynalı dalgalar", "MirroredWaves"),
                new KeyValuePair<string,string>("Ritim değişimli", "AlternatingBeat"),
                new KeyValuePair<string,string>("Paleti ekranlara yay", "DistributedPalette"),
                new KeyValuePair<string,string>("Yalnızca seçili ışık efekti", "Uniform")
            }, lighting == null ? "MovingGradient" : lighting.SurroundLightPattern, value =>
            {
                if (boundSettings == null || refreshingUi || boundSettings.SurroundLightPattern == value) return;
                boundSettings.SurroundLightPattern = value;
                Raise(LightingChanged);
            });
            AddLabeledCombo(opts, "Çevresel Işık Kenar Davranışı", surroundBorderCombo, new[]
            {
                new KeyValuePair<string, string>("Dış Çevre (OuterPerimeter — İç Kenarları Gizle)", "OuterPerimeter"),
                new KeyValuePair<string, string>("Tüm Ekran Kenarları (AllScreens)", "AllScreens"),
                new KeyValuePair<string, string>("Ayrı Kenarlar (Separate)", "Separate")
            }, lighting != null ? lighting.SurroundBorderMode : "OuterPerimeter", tag =>
            {
                if (boundSettings != null) { boundSettings.SurroundBorderMode = tag; Raise(DisplayTopologySettingsChanged); }
            });

            var optsCard = AhenkDesignSystem.CreateGlassPanel(16);
            optsCard.Padding = new Thickness(18);
            optsCard.Child = opts;
            stack.Children.Add(optsCard);
            return stack;
        }

        FrameworkElement BuildSettingsPage(LightSettings lighting)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = "Ayarlar & Atmosfer",
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                Margin = new Thickness(0, 0, 0, 12)
            });

            var bgStack = new StackPanel();
            bgStack.Children.Add(new TextBlock
            {
                Text = "Uygulama Arka Planı & Dinamik Vurgu",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                Margin = new Thickness(0, 0, 0, 8)
            });

            AddLabeledCombo(bgStack, "Uyarlanabilir Işık Direktörü", directorModeCombo, new[]
            {
                new KeyValuePair<string, string>("Manuel (Seçili Efekti Koru)", "Manual"),
                new KeyValuePair<string, string>("Otomatik (Albüm + Enerji · 18sn denge)", "Automatic"),
                new KeyValuePair<string, string>("Yalnızca Albüm Rengine Göre", "AlbumColorsOnly"),
                new KeyValuePair<string, string>("Yalnızca Müzik Tepkisine Göre", "MusicReactiveOnly")
            }, lighting != null ? lighting.LightingDirectorMode : "Manual", tag =>
            {
                if (boundSettings != null) { boundSettings.LightingDirectorMode = tag; Raise(LightingChanged); }
            });

            AddLabeledCombo(bgStack, "Arka Plan Modu", bgModeCombo, new[]
            {
                new KeyValuePair<string, string>("Aurora (Albüm renkli canlı atmosfer)", "Aurora"),
                new KeyValuePair<string, string>("Obsidian (Saf koyu minimalist yüzey)", "Obsidian"),
                new KeyValuePair<string, string>("AlbumAmbient (Yumuşak albüm parıltısı)", "AlbumAmbient"),
                new KeyValuePair<string, string>("OledBlack (Tam siyah #050608)", "OledBlack"),
                new KeyValuePair<string, string>("StaticCustom (Özel sabit ton)", "StaticCustom")
            }, lighting != null ? lighting.BackgroundMode : "Aurora", tag =>
            {
                if (boundSettings != null) { boundSettings.BackgroundMode = tag; Raise(BackgroundSettingsChanged); }
            });

            bgIntensitySlider = AddLightSlider(bgStack, "Atmosfer Işık Şiddeti", 0, 100, lighting != null ? lighting.BackgroundIntensity : 58, "%", v =>
            {
                if (boundSettings != null) { boundSettings.BackgroundIntensity = v; Raise(BackgroundSettingsChanged); }
            });
            bgSpeedSlider = AddLightSlider(bgStack, "Hareket Hızı", 0, 100, lighting != null ? lighting.BackgroundMotionSpeed : 42, "%", v =>
            {
                if (boundSettings != null) { boundSettings.BackgroundMotionSpeed = v; Raise(BackgroundSettingsChanged); }
            });
            bgDarknessSlider = AddLightSlider(bgStack, "Arka Plan Koyuluğu", 0, 100, lighting != null ? lighting.BackgroundDarkness : 65, "%", v =>
            {
                if (boundSettings != null) { boundSettings.BackgroundDarkness = v; Raise(BackgroundSettingsChanged); }
            });
            bgSatSlider = AddLightSlider(bgStack, "Renk Doygunluğu", 0, 100, lighting != null ? lighting.BackgroundSaturation : 72, "%", v =>
            {
                if (boundSettings != null) { boundSettings.BackgroundSaturation = v; Raise(BackgroundSettingsChanged); }
            });

            AddCheck(bgStack, bgAudioReactiveCheck, "Arka plan parlaklığını müziğe tepkili yap", lighting != null && lighting.BackgroundAudioReactive);
            bgAudioReactiveCheck.Click += delegate
            {
                if (!refreshingUi && boundSettings != null)
                {
                    boundSettings.BackgroundAudioReactive = bgAudioReactiveCheck.IsChecked == true;
                    Raise(BackgroundSettingsChanged);
                }
            };

            AddCheck(bgStack, useDynamicAccentCheck, "Albüm kapağından erişilebilir vurgu rengi türet", lighting != null ? lighting.UseDynamicAccent : true);
            useDynamicAccentCheck.Click += delegate
            {
                if (!refreshingUi && boundSettings != null)
                {
                    boundSettings.UseDynamicAccent = useDynamicAccentCheck.IsChecked == true;
                    UpdateDynamicAccent(lastPreviewPrimary);
                    Raise(BackgroundSettingsChanged);
                }
            };

            var customBgRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 4) };
            customBgRow.Children.Add(new TextBlock { Text = "Özel Sabit Ton (HEX):", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary) });
            bgCustomColorBox.Text = lighting != null ? (lighting.BackgroundCustomColor ?? "#172030") : "#172030";
            customBgRow.Children.Add(bgCustomColorBox);
            var applyHexBtn = new Button { Content = "Uygula", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(8, 0, 0, 0) };
            applyHexBtn.Click += delegate
            {
                Color c;
                if (boundSettings != null && ColorScience.TryParseHex(bgCustomColorBox.Text, out c))
                {
                    boundSettings.BackgroundCustomColor = ColorScience.ToHex(c);
                    boundSettings.BackgroundMode = "StaticCustom";
                    RefreshLightingUi(boundSettings, null);
                    Raise(BackgroundSettingsChanged);
                }
            };
            customBgRow.Children.Add(applyHexBtn);
            bgStack.Children.Add(customBgRow);

            var bgCard = AhenkDesignSystem.CreateGlassPanel(16);
            bgCard.Padding = new Thickness(18);
            bgCard.Margin = new Thickness(0, 0, 0, 16);
            bgCard.Child = bgStack;
            stack.Children.Add(bgCard);

            // Experience & Satellite Window Shortcuts
            var toolsStack = new StackPanel();
            toolsStack.Children.Add(new TextBlock { Text = "Pencereler ve İlk Kurulum", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary), Margin = new Thickness(0, 0, 0, 8) });
            var btnRow = new WrapPanel();
            AddButton(btnRow, new Button(), "Hoş Geldin Rehberini Aç", delegate { onboardingOverlay.Open(boundSettings, latestTopology != null ? latestTopology.AllDisplays : DisplayTopology.EnumerateLive(), 0); });
            AddButton(btnRow, new Button(), "Mini Oynatıcıyı Aç", delegate { Raise(MiniPlayerRequested); });
            AddButton(btnRow, new Button(), "Hızlı Tepsi Panelini Aç", delegate { Raise(TrayFlyoutRequested); });
            toolsStack.Children.Add(btnRow);

            var toolsCard = AhenkDesignSystem.CreateGlassPanel(16);
            toolsCard.Padding = new Thickness(18);
            toolsCard.Margin = new Thickness(0, 0, 0, 16);
            toolsCard.Child = toolsStack;
            stack.Children.Add(toolsCard);

            var diagStack = new StackPanel();
            diagStack.Children.Add(new TextBlock { Text = "Performans & Tanılama", FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary), Margin = new Thickness(0, 0, 0, 8) });
            diagGpuText.Text = "WPF Render Kabiliyeti: Hazırlanıyor...";
            diagDisplaysText.Text = "Etkin Ekran Sayısı: 1";
            diagQualityText.Text = "Kalite Kademesi: " + (lighting != null ? lighting.QualityTier : "Auto");
            diagTelemetryText.Text = "Kare telemetrisi: İlk kare bekleniyor...";
            diagStack.Children.Add(diagGpuText);
            diagStack.Children.Add(diagDisplaysText);
            diagStack.Children.Add(diagQualityText);
            diagStack.Children.Add(diagTelemetryText);
            diagStack.Children.Add(diagScopeText);
            var diagCard = AhenkDesignSystem.CreateGlassPanel(16);
            diagCard.Padding = new Thickness(18);
            diagCard.Child = diagStack;
            stack.Children.Add(diagCard);

            return stack;
        }

        FrameworkElement BuildAboutPage()
        {
            var stack = new StackPanel();
            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            titleRow.Children.Add(AhenkDesignSystem.CreateVectorIcon(AhenkIcons.WaveLogo, 28, AhenkTokens.DefaultAccent, 2.4));
            titleRow.Children.Add(new TextBlock
            {
                Text = "AHENK",
                FontSize = 24,
                FontWeight = FontWeights.Bold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            stack.Children.Add(titleRow);

            var cardStack = new StackPanel();
            AddAboutLine(cardStack, "Ürün", "Ahenk — " + AppVersionInfo.Version);
            AddAboutLine(cardStack, "Aşama", AppVersionInfo.PhaseTag);
            AddAboutLine(cardStack, "Derleme Kimliği", AppVersionInfo.BuildId);
            AddAboutLine(cardStack, "Çalıştırılabilir Dosya", AppVersionInfo.ExecutablePath);
            AddAboutLine(cardStack, "Platform", "Windows x64 · .NET Framework 4.8 · WPF");
            AddAboutLine(cardStack, "Gizlilik İlkesi", "Tüm gerçek zamanlı ses analizi (WASAPI/FFT) cihazınızda yerel olarak işlenir. Hiçbir ses veya oturum verisi harici sunucuya gönderilmez.");

            var card = AhenkDesignSystem.CreateGlassPanel(16);
            card.Padding = new Thickness(20);
            card.Child = cardStack;
            stack.Children.Add(card);
            return stack;
        }

        void BuildRightQuickPanel(LightSettings lighting)
        {
            rightQuickPanel.Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.BgDeep, 0.56);
            rightQuickPanel.BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle, 0.50);
            rightQuickPanel.BorderThickness = new Thickness(1, 0, 0, 0);
            rightQuickPanel.Padding = new Thickness(14);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            rightQuickPanel.Child = scroll;

            var s = new StackPanel();
            scroll.Content = s;

            s.Children.Add(new TextBlock { Text = "HIZLI KONTROL", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextMuted), Margin = new Thickness(0, 0, 0, 10) });

            // Mini playing card
            var miniGrid = new Grid();
            miniGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            miniGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var artBox = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(8), ClipToBounds = true, Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.SurfaceElevated), Child = rightCoverThumb };
            miniGrid.Children.Add(artBox);
            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            rightSongTitle.Text = "Ahenk Hazır";
            rightSongTitle.Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary);
            rightSongSource.Text = "Spotify bekleniyor";
            rightSongSource.Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary);
            textStack.Children.Add(rightSongTitle);
            textStack.Children.Add(rightSongSource);
            textStack.Children.Add(rightSceneBadgeText);
            Grid.SetColumn(textStack, 1);
            miniGrid.Children.Add(textStack);

            var miniCard = AhenkDesignSystem.CreateGlassPanel(12);
            miniCard.Padding = new Thickness(10);
            miniCard.Margin = new Thickness(0, 0, 0, 12);
            miniCard.Child = miniGrid;
            s.Children.Add(miniCard);

            // Group 1: Işık & Atmosfer
            var lightGroup = new StackPanel();
            AddQuickSwitch(lightGroup, rightLightsCheck, "Kenar ışıkları", lighting != null && lighting.LightsEnabled);
            rightLightsCheck.Click += delegate
            {
                if (refreshingUi || boundSettings == null) return;
                boundSettings.LightsEnabled = rightLightsCheck.IsChecked == true;
                lights.IsChecked = boundSettings.LightsEnabled;
                Raise(LightingChanged);
            };
            rightBriSlider = AddLightSlider(lightGroup, "Parlaklık", 0, 100, lighting != null ? lighting.Brightness : 76, "%", v =>
            {
                if (boundSettings != null) { boundSettings.Brightness = v; RefreshLightingUi(boundSettings, null); }
            });
            rightThickSlider = AddLightSlider(lightGroup, "Kalınlık", 1, 10, lighting != null ? lighting.Thickness : 3, " px", v =>
            {
                if (boundSettings != null) { boundSettings.Thickness = v; Raise(ShapeChanged); RefreshLightingUi(boundSettings, null); }
            });
            rightGlowSlider = AddLightSlider(lightGroup, "Parıltı", 0, 100, lighting != null ? lighting.GlowIntensity : 72, "%", v =>
            {
                if (boundSettings != null) { boundSettings.GlowIntensity = v; RefreshLightingUi(boundSettings, null); }
            });
            rightMotionSlider = AddLightSlider(lightGroup, "Hareket", 0, 150, lighting != null ? lighting.MotionIntensity : 100, "%", v =>
            {
                if (boundSettings != null) { boundSettings.MotionIntensity = v; RefreshLightingUi(boundSettings, null); }
            });

            var swatchStrip = new WrapPanel { Margin = new Thickness(0, 6, 0, 2) };
            var albumAutoChip = new Button { FontSize = 10.5, Padding = new Thickness(7, 3, 7, 3), Margin = new Thickness(0, 0, 5, 4), Content = "Albüm" };
            albumAutoChip.Click += delegate
            {
                if (boundSettings == null) return;
                boundSettings.ColorMode = "AlbumAuto";
                boundSettings.Album = true;
                RefreshLightingUi(boundSettings, null);
                Raise(PaletteChanged);
            };
            swatchStrip.Children.Add(albumAutoChip);
            string[] quickHex = new[] { "#64E6CB", "#E7B873", "#FF7FB0", "#7CC7FF", "#A58BFF" };
            for (int qi = 0; qi < quickHex.Length; qi++)
            {
                string hx = quickHex[qi];
                Color c = (Color)ColorConverter.ConvertFromString(hx);
                var sb = new Button
                {
                    Width = 20, Height = 20, Margin = new Thickness(0, 0, 5, 4),
                    Background = AhenkDesignSystem.FrozenBrush(c),
                    BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle),
                    BorderThickness = new Thickness(1),
                    ToolTip = "Hızlı renk: " + hx
                };
                sb.Click += delegate
                {
                    if (boundSettings == null) return;
                    boundSettings.ColorMode = "Custom";
                    boundSettings.Album = false;
                    boundSettings.CustomColor = hx;
                    RefreshLightingUi(boundSettings, null);
                    Raise(PaletteChanged);
                };
                swatchStrip.Children.Add(sb);
            }
            lightGroup.Children.Add(swatchStrip);

            lightGroup.Children.Add(new TextBlock { Text = "Işık Efekti", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 6), Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary) });
            var modeGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-3, 0, -3, 0) };
            rightModeChips.Clear();
            string[] quickModes = new[] { "Music Sync", "Aurora", "Silk Current", "Nebula", "Eclipse", "Photon", "Horizon", "Velvet", "Chromatic Tide", "Spectrum", "Bass Pulse", "Static" };
            for (int i = 0; i < quickModes.Length; i++)
            {
                string m = quickModes[i];
                var b = new Button { Tag = m, FontSize = 11, Margin = new Thickness(3), Padding = new Thickness(6, 6, 6, 6), HorizontalContentAlignment = HorizontalAlignment.Stretch };
                var miniStack = new StackPanel();
                miniStack.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(5),
                    ClipToBounds = true,
                    Margin = new Thickness(0, 0, 0, 5),
                    Child = new Image { Source = LightingEffectVisuals.GetPreviewImage(m), Height = 28, Stretch = Stretch.UniformToFill }
                });
                miniStack.Children.Add(new TextBlock { Text = m, FontSize = 10.5, FontWeight = FontWeights.Medium, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary), TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center });
                b.Content = miniStack;
                b.ToolTip = LightingEffectVisuals.GetDescriptor(m).ShortSummary;
                b.Click += delegate
                {
                    if (boundSettings == null) return;
                    boundSettings.SpotifyMode = null;
                    boundSettings.Mode = m;
                    boundSettings.RecordRecentLightingMode(m);
                    RefreshLightingUi(boundSettings, null);
                    if (LightModeChanged != null) LightModeChanged(m);
                    Raise(LightingChanged);
                };
                modeGrid.Children.Add(b);
                rightModeChips.Add(b);
            }
            lightGroup.Children.Add(modeGrid);
            var lightCard = AhenkDesignSystem.CreateGlassPanel(12);
            lightCard.Padding = new Thickness(12);
            lightCard.Margin = new Thickness(0, 0, 0, 10);
            lightCard.Child = lightGroup;
            s.Children.Add(lightCard);

            // Group 2: Sözler & Sahne
            var wordsGroup = new StackPanel();
            AddQuickSwitch(wordsGroup, rightCaptionsCheck, "Masaüstü sözleri", lighting != null && lighting.WordsEnabled);
            rightCaptionsCheck.Click += delegate
            {
                if (refreshingUi || boundSettings == null) return;
                boundSettings.WordsEnabled = rightCaptionsCheck.IsChecked == true;
                captions.IsChecked = boundSettings.WordsEnabled;
                Raise(LightingChanged);
            };
            wordsGroup.Children.Add(new TextBlock { Text = "Söz Stili", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 6), Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary) });
            var styleWrap = new WrapPanel();
            rightStyleChips.Clear();
            LyricStyleId[] qStyles = new[]
            {
                LyricStyleId.AhenkSignature,
                LyricStyleId.Constellation,
                LyricStyleId.Cinematic,
                LyricStyleId.Minimal,
                LyricStyleId.FloatingWords,
                LyricStyleId.AlbumCanvas
            };
            for (int i = 0; i < qStyles.Length; i++)
            {
                LyricStyleId st = qStyles[i];
                var b = new Button { Tag = st, FontSize = 11.5 };
                AddCompactButton(styleWrap, b, LyricFrameContext.GetStyleDisplayName(st), delegate
                {
                    SetActiveStyle(st);
                    if (LyricStyleChanged != null) LyricStyleChanged(st);
                });
                rightStyleChips.Add(b);
            }
            wordsGroup.Children.Add(styleWrap);

            wordsGroup.Children.Add(new TextBlock { Text = "Tam Ekran Deneyimi", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 6), Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary) });
            var fsWrap = new WrapPanel();
            Action<string, FullscreenPresentationMode> addFsChip = delegate(string label, FullscreenPresentationMode fsMode)
            {
                var fb = new Button { FontSize = 11 };
                AddCompactButton(fsWrap, fb, label, delegate
                {
                    if (boundSettings != null) boundSettings.FullscreenMode = fsMode.ToString();
                    if (OpenFullscreenModeRequested != null) OpenFullscreenModeRequested(fsMode);
                });
            };
            addFsChip("Sinema", FullscreenPresentationMode.AhenkCinema);
            addFsChip("Söz Düşü", FullscreenPresentationMode.LyricDream);
            addFsChip("Galeri", FullscreenPresentationMode.AlbumGallery);
            addFsChip("Panorama", FullscreenPresentationMode.PanoramaImmersion);
            addFsChip("Ekran Koruyucu", FullscreenPresentationMode.AmbientScreensaver);
            wordsGroup.Children.Add(fsWrap);

            var wordsCard = AhenkDesignSystem.CreateGlassPanel(12);
            wordsCard.Padding = new Thickness(12);
            wordsCard.Margin = new Thickness(0, 0, 0, 10);
            wordsCard.Child = wordsGroup;
            s.Children.Add(wordsCard);

            // Group 3: Collapsible Automation & Sensitivity
            var autoGroup = new StackPanel();
            AddQuickSwitch(autoGroup, autoSceneCheck, "Parçaya göre sahne", lighting != null && lighting.SpotifyAutoScene);
            autoSceneCheck.ToolTip = "Spotify’da ışık efektini ve sabitlenmemiş söz stilini her parçada değiştirir.";
            AddQuickSwitch(autoGroup, pinStyleCheck, "Söz stilini sabitle", lighting != null && lighting.PinSpotifyStyle);
            pinStyleCheck.ToolTip = "Spotify’da yeni parçalarda bu stili koru. Işıklar değişmeye devam eder.";
            pinStyleCheck.Click += delegate
            {
                if (boundSettings == null) return;
                boundSettings.SetStylePin(pinStyleCheck.IsChecked == true);
                Raise(LightingChanged);
            };
            autoSceneCheck.Click += delegate
            {
                if (boundSettings == null) return;
                boundSettings.SpotifyAutoScene = autoSceneCheck.IsChecked == true;
                if (SpotifySceneChanged != null) SpotifySceneChanged();
            };
            AddQuickSwitch(autoGroup, rightOnlineCheck, "Çevrimiçi söz arama", lighting != null && lighting.OnlineLyricsEnabled);
            rightOnlineCheck.ToolTip = "Şarkı bilgilerini LRCLIB üzerinden ara";
            rightOnlineCheck.Click += delegate
            {
                if (refreshingUi || boundSettings == null) return;
                boundSettings.OnlineLyricsEnabled = rightOnlineCheck.IsChecked == true;
                online.IsChecked = boundSettings.OnlineLyricsEnabled;
                if (OnlineLyricsToggled != null) OnlineLyricsToggled(rightOnlineCheck.IsChecked == true);
            };
            rightSensSlider = AddLightSlider(autoGroup, "Ses tepkisi", 10, 200, lighting != null ? lighting.Sensitivity : 100, "%", v =>
            {
                if (boundSettings != null) { boundSettings.Sensitivity = v; RefreshLightingUi(boundSettings, null); }
            });
            s.Children.Add(new Expander
            {
                Header = "Otomasyon ve Hassasiyet",
                IsExpanded = false,
                Foreground = AhenkDesignSystem.FrozenBrush(Color.FromRgb(212, 223, 238)),
                FontWeight = FontWeights.Medium,
                Content = autoGroup,
                Margin = new Thickness(0, 2, 0, 0)
            });
        }

        void SyncPhase5Controls(LightSettings s)
        {
            if (s == null) return;
            rightLightsCheck.IsChecked = s.LightsEnabled;
            rightCaptionsCheck.IsChecked = s.WordsEnabled;
            autoSceneCheck.IsChecked = s.SpotifyAutoScene;
            pinStyleCheck.IsChecked = s.PinSpotifyStyle;
            rightOnlineCheck.IsChecked = s.OnlineLyricsEnabled;
            if (rightBriSlider != null) rightBriSlider.Value = s.Brightness;
            if (rightThickSlider != null) rightThickSlider.Value = s.Thickness;
            if (rightGlowSlider != null) rightGlowSlider.Value = s.GlowIntensity;
            if (rightMotionSlider != null) rightMotionSlider.Value = s.MotionIntensity;
            if (rightSensSlider != null) rightSensSlider.Value = s.Sensitivity;
            HighlightModeGroup(rightModeChips, s.EffectiveMode);

            var activeBg = Ink("#654938");
            var idleBg = Ink("#2B2A34");
            LyricStyleId activeStyle = LyricFrameContext.ParseStyle(s.EffectiveStyle);
            for (int i = 0; i < rightStyleChips.Count; i++)
                rightStyleChips[i].Background = ((LyricStyleId)rightStyleChips[i].Tag) == activeStyle ? activeBg : idleBg;

            SelectTag(multiDisplayModeCombo, s.MultiDisplayMode);
            SelectTag(panoramaLayoutCombo, s.PanoramaLayoutMode);
            SelectTag(panoramaAlignCombo, s.PanoramaAlignment);
            SelectTag(panoramaBezelModeCombo, s.PanoramaBezelMode);
            if (panoramaBezelSlider != null) panoramaBezelSlider.Value = s.PanoramaBezelPx;
            SelectTag(panoramaContentCombo, s.PanoramaFocusMode);
            SelectTag(panoramaAnchor, s.PanoramaAnchor ?? "Center");
            SelectTag(panoramaDirection, s.PanoramaFlowDirection);
            SelectTag(surroundBorderCombo, s.SurroundBorderMode);
            SelectTag(surroundPatternCombo, s.SurroundLightPattern);

            SelectTag(bgModeCombo, s.BackgroundMode);
            SelectTag(directorModeCombo, s.LightingDirectorMode);
            if (bgIntensitySlider != null) bgIntensitySlider.Value = s.BackgroundIntensity;
            if (bgSpeedSlider != null) bgSpeedSlider.Value = s.BackgroundMotionSpeed;
            if (bgDarknessSlider != null) bgDarknessSlider.Value = s.BackgroundDarkness;
            if (bgSatSlider != null) bgSatSlider.Value = s.BackgroundSaturation;
            bgAudioReactiveCheck.IsChecked = s.BackgroundAudioReactive;
            useDynamicAccentCheck.IsChecked = s.UseDynamicAccent;
            bgCustomColorBox.Text = s.BackgroundCustomColor ?? "#172030";
        }

        FrameworkElement CreateScenePreview(AhenkScene scene, Color first, Color second)
        {
            var config = new LightSettings();
            SceneStore.ApplyScene(scene, config, null);
            var sample = Ahenk.Services.Lyrics.LrcParser.ParseDocument(
                "[00:00.00]<00:00.00>Kıyıda <00:00.75>bir <00:01.35>ışık\n[00:02.05]<00:02.05>Gece <00:02.70>renklere <00:03.40>akar", "Örnek");
            var host = new LyricStageHost { Width = 720, Height = 360 };
            host.SetStyle(LyricFrameContext.ParseStyle(config.LyricStyle));
            host.SetPalette(first, second);
            var tint = new LinearGradientBrush(Color.FromArgb(65, first.R, first.G, first.B),
                Color.FromArgb(35, second.R, second.G, second.B), 35);
            var field = new Grid { Width = 720, Height = 360, Background = tint };
            field.Children.Add(host);
            var lights = string.IsNullOrEmpty(scene.LightMode) ? null : new LightingEngine();
            var sampleRim = new Rim { IsHitTestVisible = false };
            if (lights != null)
            {
                lights.SetTargetPalette(first, second, true);
                sampleRim.Shape(5, 45);
                field.Children.Add(sampleRim);
                host.StageAtmosphere = true;
            }
            var frame = new Border { Background = Brushes.Black, Margin = new Thickness(0,0,0,12),
                Child = new Viewbox { Child = field, Stretch = Stretch.Uniform } };
            var watch = new System.Diagnostics.Stopwatch();
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            var audio = new Ahenk.Services.Audio.AudioFrame { Energy = .55, Mid = .48, Treble = .42 };
            Action draw = delegate {
                if (lights != null)
                {
                    double t = watch.Elapsed.TotalSeconds;
                    audio.Bass = .48 + .36 * Math.Cos(t * 10);
                    sampleRim.ApplyState(lights.Update(audio, config, true, .04, t, null));
                }
                host.Sync(sample.Lines, sample.TimingKind, (1.58 + watch.Elapsed.TotalSeconds) % 4.25,
                    0.35, config.ReducedMotion, null, config, CurrentCover, "Kıyıda", "AHENK", true, false);
            };
            timer.Tick += delegate { draw(); };
            frame.Loaded += delegate { draw(); };
            frame.MouseEnter += delegate {
                if (config.ReducedMotion || (boundSettings != null && boundSettings.ReducedMotion)) return;
                watch.Start();
                timer.Start();
            };
            Action stop = delegate { timer.Stop(); watch.Stop(); };
            frame.MouseLeave += delegate { stop(); };
            frame.Unloaded += delegate { stop(); };
            frame.IsVisibleChanged += delegate { if (!frame.IsVisible) stop(); else draw(); };
            draw();
            return frame;
        }

        void FitSceneCards()
        {
            double available = scenesGalleryWrap.ActualWidth;
            if (available < 100) return;
            int columns = Math.Max(1, Math.Min(5, (int)(available / 275)));
            scenesGalleryWrap.ItemWidth = Math.Floor(available / columns);
        }

        void RebuildScenesGallery()
        {
            scenesGalleryWrap.Children.Clear();
            quickScenesStrip.Children.Clear();

            for (int i = 0; i < cachedScenes.Count; i++)
            {
                var sc = cachedScenes[i];
                bool isActive = string.Equals(sc.Id, currentActiveSceneId, StringComparison.OrdinalIgnoreCase);

                var cardStack = new StackPanel();
                var titleRow = new DockPanel();
                var swatch = new Ellipse
                {
                    Width = 12,
                    Height = 12,
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Color c1 = AhenkTokens.DefaultAccent, c2 = Colors.MediumPurple;
                ColorScience.TryParseHex(sc.PrimaryHex, out c1);
                ColorScience.TryParseHex(sc.SecondaryHex, out c2);
                swatch.Fill = new LinearGradientBrush(c1, c2, 35);
                titleRow.Children.Add(swatch);
                titleRow.Children.Add(new TextBlock { Text = sc.Name, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary) });
                cardStack.Children.Add(CreateScenePreview(sc, c1, c2));
                cardStack.Children.Add(titleRow);

                cardStack.Children.Add(new TextBlock
                {
                    Text = sc.Description ?? "",
                    FontSize = 11.5,
                    Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 4, 0, 8),
                    MinHeight = 32
                });

                cardStack.Children.Add(new TextBlock
                {
                    Text = (string.IsNullOrEmpty(sc.LightMode) ? sc.BackgroundMode : sc.LightMode)
                        + "  ·  " + LyricFrameContext.GetStyleDisplayName(LyricFrameContext.ParseStyle(sc.LyricStyle)) + "  ·  " + sc.MultiDisplayMode,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    FontSize = 11,
                    Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextMuted),
                    Margin = new Thickness(0, 0, 0, 8)
                });

                var actRow = new WrapPanel();
                var applyBtn = isActive
                    ? AhenkDesignSystem.CreatePrimaryButton("Aktif Sahne", currentAccentColor)
                    : AhenkDesignSystem.CreateSecondaryButton("Sahneyi Uygula");
                applyBtn.Padding = new Thickness(10, 5, 10, 5);
                applyBtn.Margin = new Thickness(0, 0, 6, 4);
                applyBtn.FontSize = 11.5;
                string sceneId = sc.Id;
                applyBtn.Click += delegate { if (SceneSelectedRequested != null) SceneSelectedRequested(sceneId); };
                actRow.Children.Add(applyBtn);

                var dupBtn = AhenkDesignSystem.CreateSecondaryButton("Kopyala");
                dupBtn.Padding = new Thickness(8, 5, 8, 4);
                dupBtn.Margin = new Thickness(0, 0, 6, 4);
                dupBtn.FontSize = 11;
                dupBtn.Click += delegate { if (CustomSceneDuplicatedRequested != null) CustomSceneDuplicatedRequested(sceneId); };
                actRow.Children.Add(dupBtn);

                var expBtn = AhenkDesignSystem.CreateSecondaryButton("Dışa Aktar");
                expBtn.Padding = new Thickness(8, 5, 8, 4);
                expBtn.Margin = new Thickness(0, 0, 6, 4);
                expBtn.FontSize = 11;
                expBtn.Click += delegate { if (SceneExportRequested != null) SceneExportRequested(sceneId); };
                actRow.Children.Add(expBtn);

                if (!sc.IsBuiltIn)
                {
                    var renBtn = AhenkDesignSystem.CreateSecondaryButton("Yeniden Adlandır");
                    renBtn.Padding = new Thickness(8, 5, 8, 4);
                    renBtn.Margin = new Thickness(0, 0, 6, 4);
                    renBtn.FontSize = 11;
                    renBtn.Click += delegate
                    {
                        string nextTitle = (customSceneNameBox.Text ?? "").Trim();
                        if (CustomSceneRenamedRequested != null) CustomSceneRenamedRequested(sceneId, nextTitle);
                    };
                    actRow.Children.Add(renBtn);

                    var delBtn = AhenkDesignSystem.CreateSecondaryButton("Sil");
                    delBtn.Padding = new Thickness(8, 5, 8, 4);
                    delBtn.Margin = new Thickness(0, 0, 0, 4);
                    delBtn.FontSize = 11.5;
                    delBtn.Click += delegate { if (CustomSceneDeletedRequested != null) CustomSceneDeletedRequested(sceneId); };
                    actRow.Children.Add(delBtn);
                }
                cardStack.Children.Add(actRow);

                var card = AhenkDesignSystem.CreateGlassPanel(12);
                card.Padding = new Thickness(14);
                card.Margin = new Thickness(0, 0, 12, 12);
                card.BorderBrush = isActive
                    ? AhenkDesignSystem.FrozenBrush(currentAccentColor, 0.78)
                    : AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle);
                card.Child = cardStack;
                scenesGalleryWrap.Children.Add(card);

                // First 4 scenes also populate Now Playing quick shortcuts
                if (i < 4)
                {
                    var chip = new Button { FontSize = 11.5, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 8, 6) };
                    chip.Content = "Sahne: " + sc.Name;
                    chip.Click += delegate { if (SceneSelectedRequested != null) SceneSelectedRequested(sceneId); };
                    quickScenesStrip.Children.Add(chip);
                }
            }
        }

        void RebuildMonitorSelectionChips(DisplayTopology topology, LightSettings settings)
        {
            monitorSelectionWrap.Children.Clear();
            if (topology == null || topology.AllDisplays.Count == 0) return;

            for (int i = 0; i < topology.AllDisplays.Count; i++)
            {
                var d = topology.AllDisplays[i];
                bool isSelected = topology.ActiveViewports.Exists(v => string.Equals(v.Display.DeviceId, d.DeviceId, StringComparison.OrdinalIgnoreCase));

                var cb = new CheckBox
                {
                    Content = string.Format("Ekran {0}: {1} ({2}×{3} · %{4:0}){5}",
                        d.MonitorNumber,
                        d.FriendlyName,
                        (int)d.LogicalBounds.Width,
                        (int)d.LogicalBounds.Height,
                        d.DpiScale * 100.0,
                        d.IsPrimary ? " ★" : ""),
                    IsChecked = isSelected,
                    Margin = new Thickness(0, 4, 16, 4),
                    Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary)
                };

                string devId = d.DeviceId;
                cb.Click += delegate
                {
                    if (boundSettings == null) return;
                    if (boundSettings.SelectedDisplayIds == null) boundSettings.SelectedDisplayIds = new List<string>();
                    if (boundSettings.SelectedDisplayIds.Count == 0 && !boundSettings.PanoramaSelectionCleared)
                        foreach (var v in topology.ActiveViewports) boundSettings.SelectedDisplayIds.Add(v.Display.DeviceId);
                    if (cb.IsChecked == true)
                    {
                        if (!boundSettings.SelectedDisplayIds.Contains(devId))
                            boundSettings.SelectedDisplayIds.Add(devId);
                    }
                    else
                    {
                        boundSettings.SelectedDisplayIds.RemoveAll(x => string.Equals(x, devId, StringComparison.OrdinalIgnoreCase));
                    }
                    boundSettings.PanoramaSelectionCleared = boundSettings.SelectedDisplayIds.Count == 0;
                    Raise(DisplayTopologySettingsChanged);
                    Raise(LightingChanged);
                };
                if (settings != null && settings.MultiDisplayMode == "Studio" && isSelected)
                {
                    var group = new StackPanel { Width = 235, Margin = new Thickness(0, 0, 10, 10) };
                    group.Children.Add(cb);
                    var choices = new List<KeyValuePair<string, string>> {
                        new KeyValuePair<string, string>("Otomatik", "Auto"),
                        new KeyValuePair<string, string>("Aktif stili izle", "Mirror"),
                        new KeyValuePair<string, string>("Yalnızca ortam ışığı", "Ambient")
                    };
                    foreach (var id in LyricFrameContext.AllStyleIds)
                        choices.Add(new KeyValuePair<string, string>(LyricFrameContext.GetStyleDisplayName(id), id.ToString()));
                    string role;
                    if (settings.StudioRoles == null || !settings.StudioRoles.TryGetValue(devId, out role)) role = "Auto";
                    AddLabeledCombo(group, "Ekran görevi", new ComboBox(), choices.ToArray(), role, value =>
                    {
                        if (settings.StudioRoles == null) settings.StudioRoles = new Dictionary<string,string>();
                        if (value == "Auto") settings.StudioRoles.Remove(devId);
                        else settings.StudioRoles[devId] = value;
                        Raise(DisplayTopologySettingsChanged);
                        Raise(LightingChanged);
                    });
                    monitorSelectionWrap.Children.Add(group);
                }
                else monitorSelectionWrap.Children.Add(cb);
            }
        }

        void RebuildPanoramaDiagram(DisplayTopology topology, LightSettings settings)
        {
            panoramaDiagramCanvas.Children.Clear();
            if (topology == null || topology.AllDisplays.Count == 0)
            {
                panoramaSummaryText.Text = "Bağlı ekran tespit edilemedi.";
                return;
            }

            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            for (int i = 0; i < topology.AllDisplays.Count; i++)
            {
                var r = topology.AllDisplays[i].LogicalBounds;
                if (r.Left < minX) minX = r.Left;
                if (r.Top < minY) minY = r.Top;
                if (r.Right > maxX) maxX = r.Right;
                if (r.Bottom > maxY) maxY = r.Bottom;
            }

            double spanW = Math.Max(1, maxX - minX);
            double spanH = Math.Max(1, maxY - minY);
            double availW = 540, availH = 176;
            double scale = Math.Min((availW - 24) / spanW, (availH - 24) / spanH);
            double offsetX = (availW - spanW * scale) * 0.5;
            double offsetY = (availH - spanH * scale) * 0.5;

            for (int i = 0; i < topology.AllDisplays.Count; i++)
            {
                var d = topology.AllDisplays[i];
                DisplayViewport activeVp = null;
                for (int v = 0; v < topology.ActiveViewports.Count; v++)
                    if (string.Equals(topology.ActiveViewports[v].Display.DeviceId, d.DeviceId, StringComparison.OrdinalIgnoreCase))
                        activeVp = topology.ActiveViewports[v];

                bool selected = activeVp != null;
                double left = offsetX + (d.LogicalBounds.Left - minX) * scale;
                double top = offsetY + (d.LogicalBounds.Top - minY) * scale;
                double w = Math.Max(46, d.LogicalBounds.Width * scale);
                double h = Math.Max(34, d.LogicalBounds.Height * scale);

                var tile = new Border
                {
                    Width = w,
                    Height = h,
                    CornerRadius = new CornerRadius(7),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = string.Format("Ekran {0}: {1} ({2}×{3} · %{4:0}) — Seçmek veya çıkarmak için tıkla", d.MonitorNumber, d.FriendlyName, (int)d.LogicalBounds.Width, (int)d.LogicalBounds.Height, d.DpiScale * 100.0),
                    Background = AhenkDesignSystem.FrozenBrush(selected ? AhenkTokens.SurfaceElevated : AhenkTokens.SurfacePrimary, selected ? 0.92 : 0.45),
                    BorderBrush = AhenkDesignSystem.FrozenBrush(selected ? currentAccentColor : AhenkTokens.BorderSubtle, selected ? 0.95 : 0.45),
                    BorderThickness = new Thickness(selected ? 2 : 1)
                };
                string clickDevId = d.DeviceId;
                tile.MouseLeftButtonDown += delegate { ToggleDisplayParticipation(clickDevId, !selected); };

                var ts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                ts.Children.Add(new TextBlock
                {
                    Text = d.MonitorNumber + (d.IsPrimary ? " ★" : ""),
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Foreground = AhenkDesignSystem.FrozenBrush(selected ? currentAccentColor : AhenkTokens.TextMuted)
                });
                ts.Children.Add(new TextBlock
                {
                    Text = (int)d.LogicalBounds.Width + "×" + (int)d.LogicalBounds.Height,
                    FontSize = 9.5,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary)
                });
                if (activeVp != null && !string.IsNullOrEmpty(activeVp.AssignedRole))
                {
                    ts.Children.Add(new TextBlock
                    {
                        Text = activeVp.AssignedRole,
                        FontSize = 9,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.Success)
                    });
                }
                tile.Child = ts;

                Canvas.SetLeft(tile, left);
                Canvas.SetTop(tile, top);
                panoramaDiagramCanvas.Children.Add(tile);
            }

            panoramaSummaryText.Text = string.Format(
                "Tespit edilen: {0} ekran · Seçili sahne: {1} ekran · Sanal Tuval: {2:0}×{3:0} · Düzen: {4} · Çevre: {5}",
                topology.AllDisplays.Count,
                topology.ActiveViewports.Count,
                topology.VirtualSceneSize.Width,
                topology.VirtualSceneSize.Height,
                topology.LayoutMode ?? "Compact",
                topology.SurroundBorderMode ?? "OuterPerimeter");
            panoramaSummaryText.Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary);
        }

        void ToggleDisplayParticipation(string devId, bool enable)
        {
            if (boundSettings == null || string.IsNullOrEmpty(devId)) return;
            if (boundSettings.SelectedDisplayIds == null) boundSettings.SelectedDisplayIds = new List<string>();
            if (boundSettings.SelectedDisplayIds.Count == 0 && !boundSettings.PanoramaSelectionCleared && latestTopology != null)
            {
                for (int i = 0; i < latestTopology.ActiveViewports.Count; i++)
                    boundSettings.SelectedDisplayIds.Add(latestTopology.ActiveViewports[i].Display.DeviceId);
            }
            if (enable)
            {
                if (!boundSettings.SelectedDisplayIds.Contains(devId))
                    boundSettings.SelectedDisplayIds.Add(devId);
            }
            else
            {
                boundSettings.SelectedDisplayIds.RemoveAll(x => string.Equals(x, devId, StringComparison.OrdinalIgnoreCase));
            }
            boundSettings.PanoramaSelectionCleared = boundSettings.SelectedDisplayIds.Count == 0;
            Raise(DisplayTopologySettingsChanged);
            Raise(LightingChanged);
        }

        void RebuildDisplayProfilesRow(LightSettings settings)
        {
            displayProfilesWrap.Children.Clear();
            if (settings == null || settings.SavedDisplayProfiles == null || settings.SavedDisplayProfiles.Count == 0)
            {
                displayProfilesWrap.Children.Add(new TextBlock
                {
                    Text = "Henüz kayıtlı ekran düzeni profili yok.",
                    FontSize = 11.5,
                    Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextMuted),
                    Margin = new Thickness(0, 2, 0, 2)
                });
                return;
            }
            for (int i = 0; i < settings.SavedDisplayProfiles.Count; i++)
            {
                var p = settings.SavedDisplayProfiles[i];
                if (p == null) continue;
                string pid = p.Id;
                var pill = new Border
                {
                    Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.SurfacePrimary, 0.85),
                    BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(6, 3, 6, 3),
                    Margin = new Thickness(0, 0, 8, 6)
                };
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                var applyBtn = AhenkDesignSystem.CreateSecondaryButton(string.Format("{0} ({1})", p.Name, p.SelectedDisplayIds != null ? p.SelectedDisplayIds.Count : 0));
                applyBtn.Padding = new Thickness(8, 3, 8, 3);
                applyBtn.FontSize = 11.5;
                applyBtn.BorderThickness = new Thickness(0);
                applyBtn.Click += delegate { if (DisplayProfileAppliedRequested != null) DisplayProfileAppliedRequested(pid); };
                var delBtn = new Button { Content = "×", Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(4, 0, 0, 0), FontSize = 12, Background = Brushes.Transparent, BorderThickness = new Thickness(0), ToolTip = "Profili sil" };
                delBtn.Click += delegate { if (DisplayProfileDeletedRequested != null) DisplayProfileDeletedRequested(pid); };
                row.Children.Add(applyBtn);
                row.Children.Add(delBtn);
                pill.Child = row;
                displayProfilesWrap.Children.Add(pill);
            }
        }

        void SelectAllDisplaysForPanorama(bool all)
        {
            if (boundSettings == null || latestTopology == null) return;
            if (boundSettings.SelectedDisplayIds == null) boundSettings.SelectedDisplayIds = new List<string>();
            boundSettings.SelectedDisplayIds.Clear();
            boundSettings.PanoramaSelectionCleared = !all;
            if (all)
            {
                for (int i = 0; i < latestTopology.AllDisplays.Count; i++)
                    boundSettings.SelectedDisplayIds.Add(latestTopology.AllDisplays[i].DeviceId);
            }
            Raise(DisplayTopologySettingsChanged);
            Raise(LightingChanged);
        }

        void SelectOnlyPrimaryForPanorama()
        {
            if (boundSettings == null || latestTopology == null) return;
            if (boundSettings.SelectedDisplayIds == null) boundSettings.SelectedDisplayIds = new List<string>();
            boundSettings.SelectedDisplayIds.Clear();
            boundSettings.PanoramaSelectionCleared = false;
            for (int i = 0; i < latestTopology.AllDisplays.Count; i++)
                if (latestTopology.AllDisplays[i].IsPrimary)
                    boundSettings.SelectedDisplayIds.Add(latestTopology.AllDisplays[i].DeviceId);
            Raise(DisplayTopologySettingsChanged);
            Raise(LightingChanged);
        }

        static Button CreateChromeActionButton(string label, string iconPath, Action onClick)
        {
            var b = new Button { Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
            b.Content = BuildIconLabelRow(iconPath, label, 12.5, AhenkTokens.TextPrimary);
            StyleChromeButton(b);
            b.Click += delegate { onClick(); };
            return b;
        }

        static StackPanel BuildIconLabelRow(string iconPath, string label, double iconSize, Color iconColor)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = AhenkDesignSystem.CreateVectorIcon(iconPath, iconSize, iconColor);
            icon.Margin = new Thickness(0, 0, 6, 0);
            row.Children.Add(icon);
            row.Children.Add(new TextBlock { Text = label, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center });
            return row;
        }

        static void StyleChromeButton(Button b)
        {
            b.Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.SurfacePrimary, 0.72);
            b.BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle, 0.7);
            b.Padding = new Thickness(10, 4, 10, 4);
            b.Margin = new Thickness(0, 0, 6, 0);
        }

        static void StyleChromeIconButton(Button b)
        {
            b.Width = 28;
            b.Height = 28;
            b.Padding = new Thickness(0);
            b.Background = Brushes.Transparent;
            b.BorderBrush = Brushes.Transparent;
            b.Margin = new Thickness(2, 0, 2, 0);
        }

        static Button CreateWindowCaptionBtn(string iconPath, string tip, Action onClick)
        {
            var b = new Button
            {
                Content = AhenkDesignSystem.CreateVectorIcon(iconPath, 11.5, AhenkTokens.TextSecondary),
                ToolTip = tip
            };
            StyleChromeIconButton(b);
            b.Click += delegate { onClick(); };
            return b;
        }

        static void AddAboutLine(StackPanel stack, string label, string value)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary) });
            var val = new TextBlock { Text = value, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary), TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(val, 1);
            row.Children.Add(val);
            stack.Children.Add(row);
        }

        void AddLabeledCombo(StackPanel stack, string title, ComboBox combo, KeyValuePair<string, string>[] items, string selectedTag, Action<string> onChanged)
        {
            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                Margin = new Thickness(0, 10, 0, 4)
            });
            combo.Items.Clear();
            for (int i = 0; i < items.Length; i++)
                combo.Items.Add(new ComboBoxItem { Content = items[i].Key, Tag = items[i].Value });
            SelectTag(combo, selectedTag);
            combo.SelectionChanged += delegate
            {
                if (refreshingUi || combo.SelectedItem == null) return;
                onChanged((string)((ComboBoxItem)combo.SelectedItem).Tag);
            };
            stack.Children.Add(combo);
        }
    }
}
