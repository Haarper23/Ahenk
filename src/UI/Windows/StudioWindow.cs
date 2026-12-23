using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.Services.Lyrics;
using Ahenk.UI.Controls;
using System.Windows.Shell;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Theme;
using Forms = System.Windows.Forms;
using Line = Ahenk.Domain.Line;

namespace Ahenk.UI.Windows
{
    internal sealed partial class StudioWindow : Window
    {
        readonly Grid stage = new Grid(), record = new Grid();
        readonly Image cover = new Image { Stretch = Stretch.UniformToFill };
        readonly TextBlock source = new TextBlock(), song = new TextBlock(), prevVerse = new TextBlock(), verse = new TextBlock(), nextVerse = new TextBlock(), clock = new TextBlock(), status = new TextBlock();
        readonly TextBlock audioStatus = new TextBlock();
        readonly TextBlock modeHintText = new TextBlock(), effectiveQualityText = new TextBlock();
        readonly TextBlock panoramaStatsText = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed,
            FontSize = 12, Margin = new Thickness(0,0,0,10), ToolTip = "Uygulamanın WPF’e gönderdiği karelerin saniyelik ortalaması" };
        public void SetPanoramaStats(string value)
        {
            panoramaStatsText.Text = value;
            panoramaStatsText.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
        }
        readonly GradientStop stageGradStart = new GradientStop(Color.FromRgb(24, 24, 34), 0);
        readonly GradientStop stageGradEnd = new GradientStop(Color.FromRgb(14, 14, 22), 1);
        Color lastPreviewPrimary, lastPreviewSecondary;
        readonly StackPanel soundOptions = new StackPanel(), wordOptions = new StackPanel();
        readonly StackPanel[] lightSections = new StackPanel[8];
        readonly List<Button> lightSectionButtons = new List<Button>();
        int activeLightSection;

        readonly Button settingsButton = new Button(), backTime = new Button(), forwardTime = new Button();
        readonly Button prevButton = new Button(), nextButton = new Button();
        readonly Button soundTab = new Button(), wordTab = new Button(), pauseButton = new Button(), skipButton = new Button();
        readonly Button demo = new Button(), retrySaveManualButton = new Button();

        readonly CheckBox lights = new CheckBox(), captions = new CheckBox(), online = new CheckBox();
        readonly CheckBox experimentalEstimate = new CheckBox(), reducedMotion = new CheckBox(), reducedMotionLighting = new CheckBox(), lyricsReactive = new CheckBox();
        readonly CheckBox monochromeComp = new CheckBox(), ambientReactive = new CheckBox(), beatPrediction = new CheckBox();
        readonly CheckBox edgeTop = new CheckBox(), edgeBottom = new CheckBox(), edgeLeft = new CheckBox(), edgeRight = new CheckBox();
        readonly CheckBox perMonitorCheck = new CheckBox(), monitorEnabledCheck = new CheckBox(), monitorUseGlobalCheck = new CheckBox();

        readonly ComboBox displayPicker = new ComboBox(), stageDisplayPicker = new ComboBox();
        readonly ComboBox quickDisplayPicker = new ComboBox();
        readonly ComboBox monitorPicker = new ComboBox(), monitorModePicker = new ComboBox();
        readonly PresetGalleryControl presetGallery = new PresetGalleryControl();
        readonly LyricStyleGalleryControl lyricStyleGallery = new LyricStyleGalleryControl();
        readonly LyricsDiagnosticsPanel lyricsDiagnostics = new LyricsDiagnosticsPanel();
        readonly Button restorePreview = new Button { Content = "Sahnedeki stile dön", Margin = new Thickness(6,0,0,0), Padding = new Thickness(10,4,10,4) };
        readonly TextBlock previewTitle = new TextBlock { FontSize = 19, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
        readonly TextBlock previewStatusBadge = new TextBlock { FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) };
        readonly Button applyPreviewStyleBtn = new Button { Content = "Sahneye uygula", FontSize = 11.5, Padding = new Thickness(10, 4, 10, 4) };
        readonly Button goldenConstellationBtn = new Button { Content = "★ Golden Constellation", FontSize = 11.5, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(6, 0, 0, 0) };
        readonly Button desktopEditPosBtn = new Button { Content = "Masaüstü konumunu taşı", FontSize = 11.5, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(6, 0, 0, 0) };
        readonly ComboBox lyricFontPicker = new ComboBox(), lyricWeightPicker = new ComboBox(), lyricAlignPicker = new ComboBox();
        readonly ComboBox constellationThemePicker = new ComboBox(), cinematicLayoutPicker = new ComboBox(), desktopPosPicker = new ComboBox();
        readonly CheckBox lyricUseAlbumColors = new CheckBox(), desktopUseActiveStyle = new CheckBox(), desktopShowPlate = new CheckBox(), lightingFollowsLyrics = new CheckBox();
        readonly CheckBox dialogueLightCheck = new CheckBox(), dialogueAltSidesCheck = new CheckBox();
        readonly CheckBox minimalNextLineCheck = new CheckBox(), showStageMetaCheck = new CheckBox(), constCameraTrackCheck = new CheckBox();
        readonly ComboBox messengerLayoutPicker = new ComboBox();
        readonly ComboBox codeFlowStoryModePicker = new ComboBox();
        readonly ComboBox codeFlowExpPicker = new ComboBox(), codeFlowLangPicker = new ComboBox(), codeFlowThemePicker = new ComboBox();
        readonly ComboBox codeFlowTypingPicker = new ComboBox(), codeFlowCursorPicker = new ComboBox(), codeFlowCursorThemePicker = new ComboBox(), codeFlowFreqPicker = new ComboBox();
        readonly CheckBox cfCameraCheck = new CheckBox(), cfTabsCheck = new CheckBox(), cfBreadCheck = new CheckBox(), cfNumsCheck = new CheckBox();
        readonly CheckBox cfIndentCheck = new CheckBox(), cfAlbumCardCheck = new CheckBox(), cfOrigLyricCheck = new CheckBox();
        readonly CheckBox cfGhostCheck = new CheckBox(), cfAutoCheck = new CheckBox(), cfBracketCheck = new CheckBox();
        readonly CheckBox cfSearchCheck = new CheckBox(), cfDiagCheck = new CheckBox(), cfTermCheck = new CheckBox(), cfChorusCheck = new CheckBox();
        readonly CheckBox cfContrastCheck = new CheckBox(), cfRedGlowCheck = new CheckBox(), cfNoFlashCheck = new CheckBox();
        readonly Button cfAdvToggle = new Button { Content = "Gelişmiş Code Flow Ayarları ▾", Margin = new Thickness(0, 4, 0, 4) };
        readonly StackPanel cfAdvPanel = new StackPanel { Visibility = Visibility.Collapsed };
        Slider cfWidthSlider, cfCamStrSlider, cfZoomSlider, cfGlowSlider;
        readonly CheckBox messengerTypingCheck = new CheckBox(), codeFlowStoryCheck = new CheckBox(), intelDirectionCheck = new CheckBox();
        readonly Button advancedLyricsToggle = new Button { Content = "Gelişmiş Tipografi, Hareket & Yıldız Ayarları ▾", Margin = new Thickness(0, 8, 0, 4) };
        readonly StackPanel advancedLyricsPanel = new StackPanel { Visibility = Visibility.Collapsed };
        readonly Button resetLyricsBtn = new Button { Content = "Söz ayarlarını varsayılana döndür", Margin = new Thickness(0, 6, 0, 4) };
        readonly TextBox lyricHighlightHexBox = new TextBox { Width = 86, Height = 26, FontFamily = new FontFamily("Consolas"), FontSize = 12 };
        readonly TextBox lyricSecondaryHexBox = new TextBox { Width = 86, Height = 26, FontFamily = new FontFamily("Consolas"), FontSize = 12 };
        StackPanel constellationThemePanel, cinematicLayoutPanel, dialogueOptionsPanel;
        Slider lyricActiveScaleSlider, lyricLineSpacingSlider, lyricWordSpacingSlider, lyricSecondaryOpSlider;
        Slider lyricGlowSlider, lyricShadowSlider, lyricDimSlider, lyricSoftnessSlider, lyricCameraSlider;
        Slider lyricMotionSpeedSlider, lyricDepthSlider;
        Slider constStarDensitySlider, constStarBrightSlider, constConnOpSlider, constConnThickSlider, constNodeGlowSlider;
        bool desktopEditModeActive;
        LyricStyleId previewedStyleId = LyricStyleId.AhenkSignature;
        LyricStyleId appliedStyleId = LyricStyleId.AhenkSignature;
        readonly TextBlock adjustment = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        readonly Rim preview = new Rim();
        readonly LyricStageHost stylePreview = new LyricStageHost();
        readonly RotateTransform spin = new RotateTransform();
        readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();

        readonly List<Button> modeButtons = new List<Button>();
        readonly List<Button> styleButtons = new List<Button>();
        readonly List<Button> colorModeButtons = new List<Button>();
        readonly List<Button> colorCountButtons = new List<Button>();
        readonly List<Button> flowDirButtons = new List<Button>();
        readonly List<Button> bassOriginButtons = new List<Button>();
        readonly List<Button> spectrumLayoutButtons = new List<Button>();
        readonly List<Button> qualityButtons = new List<Button>();
        readonly List<Button> fpsButtons = new List<Button>();
        readonly List<Button> pausedBehButtons = new List<Button>();

        // Color Studio fields (single-selected-stop clean layout)
        readonly ColorWheelControl colorWheel = new ColorWheelControl();
        readonly GradientStripEditor gradientStrip = new GradientStripEditor();
        readonly Image albumCardThumb = new Image { Width = 38, Height = 38, Stretch = Stretch.UniformToFill };
        readonly Border albumCardFallback = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(6) };
        readonly Button[] albumExtractedSwatches = new Button[5];
        readonly TextBlock colorModeExplainText = new TextBlock { FontSize = 11.5, Foreground = Ink("#A49DAE"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        readonly TextBlock selectedStopTitle = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Ink("#F5EDE4") };
        readonly Border selectedStopBadge = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1), BorderBrush = Ink("#555264"), Margin = new Thickness(0, 0, 8, 0) };
        readonly TextBox activeHexBox = new TextBox { Width = 88, Height = 26, FontFamily = new FontFamily("Consolas"), FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
        readonly CheckBox activeLockCheck = new CheckBox { Content = "Bu rengi sabitle", Foreground = Brushes.WhiteSmoke, VerticalAlignment = VerticalAlignment.Center };
        readonly WrapPanel recentColorsRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 6) };
        readonly WrapPanel favoriteColorsRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 6) };
        readonly Stack<string> colorUndoStack = new Stack<string>();

        int selectedColorIndex;
        AlbumPalette latestAlbumPalette = CoverPalette.BuildFallbackPalette();
        Slider activeStopBriSlider, activeStopWeightSlider, activeStopPosSlider;

        // Quick + Advanced Sliders
        Slider quickBrightnessSlider, quickThicknessSlider, quickGlowSlider, quickSensSlider;
        Slider thicknessSlider, widthSlider, brightnessSlider, coreIntSlider, innerGlowSlider, outerGlowSlider, diffusionSlider, glowIntensitySlider, softnessSlider, saturationSlider, cornerRadiusSlider, bleedSlider;
        Slider tempSlider, gradDirSlider, gradSmoothSlider;
        Slider animSpeedSlider, waveWidthSlider, motionIntensitySlider, transitionMsSlider, bassSpreadSlider, breathingSlider;
        Slider sensitivitySlider, bassSensSlider, midSensSlider, trebleSensSlider, beatStrengthSlider, attackSlider, releaseSlider, lightOffsetSlider;
        Slider edgeTopSlider, edgeBottomSlider, edgeLeftSlider, edgeRightSlider, monitorBriSlider;
        Slider lyricsSizeSlider, lyricsMotionSlider;

        StackPanel bassOriginPanel, spectrumLayoutPanel, breathingCyclePanel, ambientModePanel, perMonitorPanel, perMonitorCustomPanel;
        Action arrangeAction;
        bool editingSettings;
        bool syncingQuickSliders;
        bool unsavedManualPending;
        string unsavedManualDetail = "";
        internal bool HasUnsavedManualRecoveryForTest { get { return unsavedManualPending; } }

        LightSettings boundSettings;
        KaraokeRenderer studioKaraoke;
        bool refreshingDisplays;
        bool refreshingUi;
        bool allowRealClose;

        public event Action ToggleDemoRequested;
        public event Action OpenFileRequested;
        public event Action OpenAlbumStageRequested;
        public event Action OpenAlbumCinemaRequested;
        public event Action OpenWordsStageRequested;
        public event Action<FullscreenPresentationMode> OpenFullscreenModeRequested;
        public event Action TogglePlaybackRequested;
        public event Action<double> SeekSpotifyRequested;
        public event Action<string,double> SeekToSpotifyRequested;
        public event Action<double> SkipLocalRequested;
        public event Action<string> SendSpotifyCommandRequested;
        public event Action ImportLyricsRequested;
        public event Action ImportStoryRequested;
        public event Action RemoveStoryRequested;
        public event Action PreviewStoryRequested;
        public event Action StoryModeChanged;
        public event Action RetrySaveManualLyricsRequested;
        public event Action ReSearchLyricsRequested;
        public event Action<LyricMatchResult> AlternativeMatchSelected;
        public event Action ResetToAutoMatchRequested;
        public event Action GoldenConstellationRequested;
        public event Action<bool> DesktopLyricsEditModeToggled;
        public event Action ToggleDesktopLyricsRequested;
        public event Action<bool> OnlineLyricsToggled;
        public event Action<int> OffsetChangeRequested;
        public event Action OffsetResetRequested;
        public event Action OffsetSaveRequested;
        public event Action<int> GlobalOffsetChangeRequested;
        public event Action GlobalOffsetResetRequested;
        public event Action<int> DeviceOffsetChangeRequested;
        public event Action DeviceOffsetResetRequested;
        public event Action<string> DisplaySelectionChanged;
        public event Action<string> StageDisplaySelectionChanged;
        public event Action<string> LightModeChanged;
        public event Action<LyricStyleId> LyricStyleChanged;
        public event Action<bool> ExperimentalWordEstimateToggled;
        public event Action<bool> ReducedMotionToggled;
        public event Action<bool> LyricsAudioReactiveToggled;
        public event Action<double> LyricsMotionIntensityChanged;
        public event Action PreviewVisibilityChanged;
        public event Action LightingChanged;
        public event Action PaletteChanged;
        public event Action ShapeChanged;
        public event Action QualityOrPerformanceChanged;
        public event Action MonitorProfilesChanged;
        public event Action<string> PresetSelectedRequested;
        public event Action PresetSaveCurrentRequested;
        public event Action<string> PresetCreateRequested;
        public event Action<string> PresetDuplicateRequested;
        public event Action<string> PresetRenameRequested;
        public event Action PresetDeleteRequested;
        public event Action PresetFavoriteToggleRequested;
        public event Action<string> PresetFavoriteByIdRequested;
        public event Action PresetExportRequested;
        public event Action PresetImportRequested;
        public event Action PresetUndoRequested;
        public event Action PresetResetDefaultsRequested;
        public event Action ExitRequested;

        public bool LightsChecked { get { return lights.IsChecked == true; } }
        public bool CaptionsChecked { get { return captions.IsChecked == true; } }
        public bool OnlineChecked { get { return online.IsChecked == true; } }
        public bool IsLyricsPreviewVisible { get { return IsVisible && activeNavPage == 2 && wordOptions.Visibility == Visibility.Visible; } }
        public bool IsCoverTransitioning { get { return stylePreview.IsCoverTransitioning; } }
        double accumulatedRasterMs;
        readonly double[] effectiveStopScratch = new double[5];

        public double ConsumeRenderCpuMs()
        {
            double val = accumulatedRasterMs;
            accumulatedRasterMs = 0;
            return val;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct WinPt { public int X; public int Y; }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr MonitorFromPoint(WinPt pt, uint dwFlags);

        [System.Runtime.InteropServices.DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        internal static Rect ComputeTargetWindowBounds(Rect workAreaDip, Rect? savedBoundsDip)
        {
            double waW = Math.Max(420.0, workAreaDip.Width);
            double waH = Math.Max(420.0, workAreaDip.Height);
            bool portrait = waH > waW * 1.05;

            double maxW = Math.Max(400.0, waW - 24.0);
            double maxH = Math.Max(420.0, waH - 24.0);
            double targetW = portrait ? Math.Min(maxW, Math.Min(1020.0, waW * 0.94)) : Math.Min(1440.0, maxW);
            double targetH = portrait ? Math.Min(maxH, Math.Min(1160.0, waH * 0.84)) : Math.Min(900.0, maxH);

            double left = workAreaDip.Left + Math.Max(0.0, (waW - targetW) * 0.5);
            double top = workAreaDip.Top + Math.Max(0.0, (waH - targetH) * 0.5);

            if (savedBoundsDip.HasValue && savedBoundsDip.Value.Width >= 400.0 && savedBoundsDip.Value.Height >= 420.0)
            {
                var sv = savedBoundsDip.Value;
                targetW = Math.Max(400.0, Math.Min(maxW, sv.Width));
                targetH = Math.Max(420.0, Math.Min(maxH, sv.Height));
                left = Math.Max(workAreaDip.Left, Math.Min(workAreaDip.Right - targetW, sv.Left));
                top = Math.Max(workAreaDip.Top, Math.Min(workAreaDip.Bottom - targetH, sv.Top));
            }
            return new Rect(left, top, targetW, targetH);
        }

        static Rect ResolveStartupWorkAreaDip()
        {
            try
            {
                var cur = System.Windows.Forms.Control.MousePosition;
                var scr = System.Windows.Forms.Screen.FromPoint(cur);
                double sx = 1.0, sy = 1.0;
                try
                {
                    IntPtr hMon = MonitorFromPoint(new WinPt { X = cur.X, Y = cur.Y }, 2);
                    if (hMon != IntPtr.Zero)
                    {
                        uint dx, dy;
                        if (GetDpiForMonitor(hMon, 0, out dx, out dy) == 0 && dx >= 72 && dy >= 72)
                        {
                            sx = dx / 96.0;
                            sy = dy / 96.0;
                        }
                    }
                }
                catch (Exception) { }
                return new Rect(
                    scr.WorkingArea.Left / sx,
                    scr.WorkingArea.Top / sy,
                    scr.WorkingArea.Width / sx,
                    scr.WorkingArea.Height / sy);
            }
            catch (Exception)
            {
                return SystemParameters.WorkArea;
            }
        }

        public StudioWindow(LightSettings lighting)
        {
            boundSettings = lighting;
            Title = "Ahenk";
            var initBounds = ComputeTargetWindowBounds(ResolveStartupWorkAreaDip(), null);
            Width = initBounds.Width;
            Height = initBounds.Height;
            Left = initBounds.Left;
            Top = initBounds.Top;
            MinWidth = 400;
            MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.Manual;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = false;
            ResizeMode = ResizeMode.CanResize;
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 44,
                CornerRadius = new CornerRadius(12),
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(6),
                UseAeroCaptionButtons = false
            });

            BuildStudio(lighting);
            SetupTray();
            preview.RenderCpuMeasured += ms => { accumulatedRasterMs += ms; };
            lightingStudioPreview.RenderCpuMeasured += ms => { accumulatedRasterMs += ms; };
            stylePreview.RenderCpuMeasured += ms => { accumulatedRasterMs += ms; };

            PreviewKeyDown += delegate (object sender, System.Windows.Input.KeyEventArgs e)
            {
                if (e.Key == System.Windows.Input.Key.Escape && IsQuickControlsOverlayDrawerForTest)
                {
                    narrowDrawerOpen = false;
                    if (arrangeAction != null) arrangeAction();
                    e.Handled = true;
                }
            };

            Closing += delegate (object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (!allowRealClose)
                {
                    e.Cancel = true;
                    Hide();
                }
            };
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            try
            {
                var wa = ResolveStartupWorkAreaDip();
                var clamped = ComputeTargetWindowBounds(wa, new Rect(Left, Top, Width, Height));
                Width = clamped.Width;
                Height = clamped.Height;
                Left = clamped.Left;
                Top = clamped.Top;
                if (arrangeAction != null) arrangeAction();
            }
            catch (Exception) { }
        }

        public void ForceClose()
        {
            allowRealClose = true;
            tray.Dispose();
            Close();
        }

        internal void SetSettingsOpenForVisualTest(bool open)
        {
            if (editingSettings != open)
            {
                editingSettings = open;
                if (boundSettings != null) boundSettings.RightPanelOpen = open;
                if (arrangeAction != null) arrangeAction();
                Raise(PreviewVisibilityChanged);
            }
        }

        internal void OpenSettingsTabForVisualTest(bool words)
        {
            SetSettingsOpenForVisualTest(true);
            SelectNavPage(words ? 2 : 1);
        }

        internal string ActiveLightSectionTitleForTest { get; private set; }
        internal string SongHeroTitleForTest { get { return song.Text; } }
        internal string SongHeroArtistForTest { get { return artistLine.Text; } }
        internal int ActiveQuickControlsTabForTest { get { return activeQuickTab; } }
        internal bool IsQuickTabPanelVisibleForTest(int idx) { return idx >= 0 && idx < 3 && rightQuickTabPanels[idx] != null && rightQuickTabPanels[idx].Visibility == Visibility.Visible; }

        internal void SelectLightingSectionForVisualTest(int index)
        {
            OpenSettingsTabForVisualTest(false);
            SelectLightSection(index);
        }

        public void SetSongText(string text)
        {
            string raw = text ?? "";
            int sep = raw.IndexOf(" · ", StringComparison.Ordinal);
            if (sep > 0)
            {
                song.Text = raw.Substring(0, sep).Trim();
                artistLine.Text = raw.Substring(sep + 3).Trim();
                artistLine.Visibility = string.IsNullOrWhiteSpace(artistLine.Text) ? Visibility.Collapsed : Visibility.Visible;
            }
            else
            {
                song.Text = raw;
            }
            rightSongTitle.Text = raw;
        }
        public void SetPlaybackStatus(string text)
        {
            navSpotifySub.Text = string.IsNullOrEmpty(text) ? "Masaüstü medya oturumu hazır" : text;
        }
        public void SetStatus(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                ClearNotification();
                return;
            }
            ShowNotification(new AppNotification
            {
                Severity = NotificationSeverity.Info,
                Category = NotificationCategory.System,
                Message = text
            });
        }

        public void SetUnsavedManualRecovery(bool pending, string detail = null)
        {
            unsavedManualPending = pending;
            unsavedManualDetail = pending ? (detail ?? "") : "";
            SetManualRetryVisible(pending);
            if (pending)
            {
                currentLyricsStatus = LyricsStatusKind.SaveError;
                currentLyricsActions |= RecoveryAction.RetrySave | RecoveryAction.SelectLrc;
                if (!string.IsNullOrEmpty(unsavedManualDetail))
                {
                    currentLyricsDetail = unsavedManualDetail;
                    statusDetailText.Text = currentLyricsDetail;
                }
            }
            UpdateRecoveryBannerState();
        }

        public void SetLyricsStatus(LyricsStatusKind kind, string message, RecoveryAction actions, string detail = null)
        {
            if (unsavedManualPending && kind != LyricsStatusKind.Idle)
            {
                kind = LyricsStatusKind.SaveError;
                actions |= RecoveryAction.RetrySave | RecoveryAction.SelectLrc;
                if (!string.IsNullOrEmpty(message) && message.IndexOf("kaydedilemedi", StringComparison.OrdinalIgnoreCase) < 0)
                    message = "Oturumda geçerli ancak diske kaydedilemedi · " + message;
                if (string.IsNullOrEmpty(detail))
                    detail = unsavedManualDetail;
            }
            currentLyricsStatus = kind;
            currentLyricsActions = actions;
            currentLyricsDetail = detail ?? "";
            status.Text = message ?? "";
            statusDetailText.Text = currentLyricsDetail;
            statusDetailText.Visibility = Visibility.Collapsed;
            bool allowRetrySave = (actions & RecoveryAction.RetrySave) != 0;
            Visibility retryVis = allowRetrySave ? Visibility.Visible : Visibility.Collapsed;
            retrySaveManualButton.Visibility = retryVis;
            nowPlayingRetrySaveBtn.Visibility = retryVis;
            lyricsDiagnostics.SetRetrySaveVisible(allowRetrySave);
            UpdateRecoveryBannerState();
        }
        public void SetAudioAnalysisStatus(string text) { if (audioStatus.Text != text) audioStatus.Text = text; }
        public void SetEffectiveQualityBadge(string text) { if (effectiveQualityText.Text != text) effectiveQualityText.Text = text; }
        readonly JacketTransition jacket = new JacketTransition();
        public void SetCover(ImageSource sourceImage)
        {
            jacket.Set(cover, sourceImage, boundSettings == null || boundSettings.ReducedMotion,
                boundSettings == null ? null : boundSettings.TrackTransitionStyle);
            showVinyl = sourceImage != null;
            UpdateCinematicBackdrop(sourceImage);
            waitingStageOverlay.Visibility = sourceImage == null ? Visibility.Visible : Visibility.Collapsed;
            PositionVinyl();
            RefreshAura();
            albumCardThumb.Source = sourceImage;
            rightCoverThumb.Source = sourceImage;
            RefreshAmbientShortcut(boundSettings);
            albumCardFallback.Visibility = sourceImage == null ? Visibility.Visible : Visibility.Collapsed;
        }
        public ImageSource CurrentCover { get { return cover.Source; } }
        public string SongTitleText { get { return song.Text; } }
        public void SetDemoButtonText(string text) { demo.Content = text; }
        public void SetManualRetryVisible(bool visible)
        {
            Visibility v = visible ? Visibility.Visible : Visibility.Collapsed;
            retrySaveManualButton.Visibility = v;
            nowPlayingRetrySaveBtn.Visibility = v;
            lyricsDiagnostics.SetRetrySaveVisible(visible);
            UpdateRecoveryBannerState();
        }

        public void ResetLyricsEnvelope()
        {
            stylePreview.ResetAudioEnvelope();
        }

        public void UpdateLyricsDiagnostics(LyricsDiagnosticsInfo info)
        {
            lyricsDiagnostics.UpdateDiagnostics(info);
        }
        public void SetOffsetMs(int offsetMs) { SetOffsetBreakdown(0, 0, offsetMs); }
        public void SetOffsetBreakdown(int globalMs, int trackMs) { SetOffsetBreakdown(globalMs, 0, trackMs); }
        public void SetOffsetBreakdown(int globalMs, int deviceMs, int trackMs)
        {
            adjustment.Text = "Genel: " + FormatSignedMs(globalMs)
                + "  ·  Ses Cihazı: " + FormatSignedMs(deviceMs)
                + "  ·  Bu şarkı: " + FormatSignedMs(trackMs)
                + "  ·  Toplam: " + FormatSignedMs(globalMs + deviceMs + trackMs)
                + "   (Erken geliyorsa −, geç geliyorsa +)";
        }
        static string FormatSignedMs(int ms) { return ms == 0 ? "0 ms" : ms.ToString("+0;-0") + " ms"; }
        public void SetPreviewFlow(double phase)
        {
            if (IsVisible)
            {
                preview.Flow(phase);
                if (activeNavPage == 1) lightingStudioPreview.Flow(phase);
            }
        }
        public void SetPreviewShape(double thickness, double spread)
        {
            preview.Shape(thickness, spread * 0.4);
            lightingStudioPreview.Shape(thickness, spread * 0.4);
        }
        public void SetPreviewQualityTier(string tier)
        {
            preview.SetQualityTier(tier);
            lightingStudioPreview.SetQualityTier(tier);
        }

        public void SetAlbumPaletteInfo(AlbumPalette palette, ImageSource coverImg)
        {
            latestAlbumPalette = palette ?? CoverPalette.BuildFallbackPalette();
            if (coverImg != null)
            {
                albumCardThumb.Source = coverImg;
                albumCardFallback.Visibility = Visibility.Collapsed;
            }
            albumCardFallback.Background = new LinearGradientBrush(latestAlbumPalette.Primary, latestAlbumPalette.Secondary, 45);
            for (int i = 0; i < 5; i++)
            {
                if (albumExtractedSwatches[i] != null)
                {
                    Color c = latestAlbumPalette.Roles[i % latestAlbumPalette.Roles.Length];
                    albumExtractedSwatches[i].Background = new SolidColorBrush(c);
                    albumExtractedSwatches[i].ToolTip = "Albüm rengi " + (i + 1) + ": " + ColorScience.ToHex(c) + " (tıkla → seçili renge uygula)";
                }
            }
        }

        public void ApplyLightState(LightState state)
        {
            if (state == null || !IsVisible) return;
            preview.ApplyState(state);
            if (activeNavPage == 1) lightingStudioPreview.ApplyState(state);
            auroraBg.SetTargetPalette(state.Primary, state.Secondary, false);
            RefreshAura();
            if (albumAura.Opacity > 0 && activeNavPage == 0)
            {
                if (auraLeft.Color != state.Primary) auraLeft.Color = state.Primary;
                if (auraRight.Color != state.Secondary) auraRight.Color = state.Secondary;
            }
            stageHaloStop.Color = Color.FromArgb(128, state.Primary.R, state.Primary.G, state.Primary.B);
            stageFrame.BorderBrush = AhenkDesignSystem.FrozenBrush(Color.FromArgb(72, state.Primary.R, state.Primary.G, state.Primary.B));
            stageGradStart.Color = Color.FromRgb((byte)(18 + state.Primary.R / 5), (byte)(18 + state.Primary.G / 5), (byte)(24 + state.Primary.B / 5));
            stageGradEnd.Color = Color.FromRgb((byte)(12 + state.Secondary.R / 9), (byte)(12 + state.Secondary.G / 9), (byte)(18 + state.Secondary.B / 9));

            gradientStrip.RefreshFromSettings(boundSettings, state.ActivePalette);

            int diff = Math.Abs(state.Primary.R - lastPreviewPrimary.R)
                + Math.Abs(state.Primary.G - lastPreviewPrimary.G)
                + Math.Abs(state.Primary.B - lastPreviewPrimary.B)
                + Math.Abs(state.Secondary.R - lastPreviewSecondary.R)
                + Math.Abs(state.Secondary.G - lastPreviewSecondary.G)
                + Math.Abs(state.Secondary.B - lastPreviewSecondary.B);
            if (diff >= 3)
            {
                lastPreviewPrimary = state.Primary;
                lastPreviewSecondary = state.Secondary;
                UpdateDynamicAccent(state.Primary);
                studioKaraoke.SetColor(Color.FromRgb(
                    (byte)(120 + state.Primary.R * .53),
                    (byte)(120 + state.Primary.G * .53),
                    (byte)(120 + state.Primary.B * .53)));
                stylePreview.SetPalette(state.Primary, state.Secondary);
                lyricStyleGallery.SetPalette(state.Primary, state.Secondary);
            }
        }

        public void SetActiveStyle(LyricStyleId style)
        {
            appliedStyleId = style;
            for (int i = 0; i < rightStyleChips.Count; i++)
                rightStyleChips[i].Background = (LyricStyleId)rightStyleChips[i].Tag == style ? Ink("#1E4643") : Ink("#191F2B");
            previewedStyleId = style;
            stylePreview.SetStyle(style);
            UpdateStyleContextVisibility();
            var activeBg = Ink("#1E4643");
            var idleBg = Ink("#191F2B");
            for (int i = 0; i < styleButtons.Count; i++)
            {
                var tag = (LyricStyleId)styleButtons[i].Tag;
                styleButtons[i].Background = tag == style ? activeBg : idleBg;
            }
            UpdatePreviewHeaderState();
        }

        public void SetPreviewedStyle(LyricStyleId style)
        {
            previewedStyleId = style;
            stylePreview.SetStyle(style);
            UpdateStyleContextVisibility();
            UpdatePreviewHeaderState();
        }

        void UpdatePreviewHeaderState()
        {
            bool changed = previewedStyleId != appliedStyleId;
            previewTitle.Text = LyricFrameContext.GetStyleDisplayName(previewedStyleId);
            previewStatusBadge.Text = changed ? "Önizleme   ·   Sahnede " + LyricFrameContext.GetStyleDisplayName(appliedStyleId) : "●   Sahnede";
            restorePreview.Visibility = applyPreviewStyleBtn.Visibility = changed ? Visibility.Visible : Visibility.Collapsed;
            previewStatusBadge.Foreground = Ink(previewedStyleId != appliedStyleId ? "#9AD0FF" : "#94E7CE");
            applyPreviewStyleBtn.IsEnabled = previewedStyleId != appliedStyleId;
            if (boundSettings != null)
                lyricStyleGallery.RefreshStates(previewedStyleId, appliedStyleId, boundSettings.FavoriteLyricStyles);
        }

        void UpdateStyleContextVisibility()
        {
            if (constellationThemePanel != null)
                constellationThemePanel.Visibility = previewedStyleId == LyricStyleId.Constellation ? Visibility.Visible : Visibility.Collapsed;
            if (cinematicLayoutPanel != null)
                cinematicLayoutPanel.Visibility = previewedStyleId == LyricStyleId.Cinematic ? Visibility.Visible : Visibility.Collapsed;
            if (dialogueOptionsPanel != null)
                dialogueOptionsPanel.Visibility = previewedStyleId == LyricStyleId.Dialogue ? Visibility.Visible : Visibility.Collapsed;
        }

        public void SetCustomStory(LyricStoryDocument doc)
        {
            stylePreview.SetCustomStory(doc);
        }

        public void SyncStylePreview(List<Line> lines, LyricTimingKind kind, double mediaTime, double audioLevel, bool reduceMotion)
        {
            SyncStylePreview(lines, kind, mediaTime, audioLevel, reduceMotion, null, boundSettings, CurrentCover, SongTitleText, "", true, 0);
        }

        public void SyncStylePreview(List<Line> lines, LyricTimingKind kind, double mediaTime, double audioLevel, bool reduceMotion, AudioFrame audioFrame, LightSettings settings, ImageSource coverArt, string trackTitle, string trackArtist, bool isPlaying, long seekGeneration = 0)
        {
            if (!IsLyricsPreviewVisible) return;
            stylePreview.Sync(lines, kind, mediaTime, audioLevel, reduceMotion, audioFrame, settings, coverArt, trackTitle, trackArtist, isPlaying, false, seekGeneration);
        }

        public void SetPalette(Color first, Color second)
        {
            auraLeft.Color = first;
            auraRight.Color = second;
            RefreshAura();
            stageGradStart.Color = Color.FromRgb((byte)(18 + first.R / 5), (byte)(18 + first.G / 5), (byte)(24 + first.B / 5));
            stageGradEnd.Color = Color.FromRgb((byte)(12 + second.R / 9), (byte)(12 + second.G / 9), (byte)(18 + second.B / 9));
            lastPreviewPrimary = first;
            lastPreviewSecondary = second;
            auroraBg.SetTargetPalette(first, second, true);
            UpdateDynamicAccent(first);
            studioKaraoke.SetColor(Color.FromRgb(
                (byte)(120 + first.R * .53),
                (byte)(120 + first.G * .53),
                (byte)(120 + first.B * .53)));
            preview.Palette(first, second);
            lightingStudioPreview.Palette(first, second);
            stylePreview.SetPalette(first, second);
            lyricStyleGallery.SetPalette(first, second);
        }

        public void RefreshPresets(List<LightingPreset> presets, string activePresetId)
        {
            refreshingUi = true;
            try
            {
                presetGallery.Refresh(presets, activePresetId);
            }
            finally
            {
                refreshingUi = false;
            }
        }

        public void RefreshDisplays(string selectedDisplay, string selectedStageDisplay)
        {
            refreshingDisplays = true;
            try
            {
                displayPicker.Items.Clear();
                displayPicker.Items.Add(new ComboBoxItem { Content = "Ana ekran", Tag = "primary" });
                displayPicker.Items.Add(new ComboBoxItem { Content = "Tüm ekranlar", Tag = "*" });

                quickDisplayPicker.Items.Clear();
                quickDisplayPicker.Items.Add(new ComboBoxItem { Content = "Ana ekran", Tag = "primary" });
                quickDisplayPicker.Items.Add(new ComboBoxItem { Content = "Tüm ekranlar", Tag = "*" });

                stageDisplayPicker.Items.Clear();
                stageDisplayPicker.Items.Add(new ComboBoxItem { Content = "Otomatik (varsa harici ekran)", Tag = "auto" });
                stageDisplayPicker.Items.Add(new ComboBoxItem { Content = "Ana ekran", Tag = "primary" });

                string prevMon = monitorPicker.SelectedItem is ComboBoxItem ? (string)((ComboBoxItem)monitorPicker.SelectedItem).Tag : null;
                monitorPicker.Items.Clear();

                foreach (var screen in Forms.Screen.AllScreens)
                {
                    string label = screen.DeviceName.Replace(@"\\.\","") + "  ·  " + screen.Bounds.Width + " × " + screen.Bounds.Height;
                    displayPicker.Items.Add(new ComboBoxItem { Content = label, Tag = screen.DeviceName });
                    quickDisplayPicker.Items.Add(new ComboBoxItem { Content = label, Tag = screen.DeviceName });
                    stageDisplayPicker.Items.Add(new ComboBoxItem
                    {
                        Content = label + (screen.Primary ? " (Ana)" : " (Harici)"),
                        Tag = screen.DeviceName
                    });
                    monitorPicker.Items.Add(new ComboBoxItem
                    {
                        Content = label + (screen.Primary ? " (Ana)" : " (Harici)"),
                        Tag = screen.DeviceName
                    });
                }

                SelectTag(displayPicker, selectedDisplay);
                SelectTag(quickDisplayPicker, selectedDisplay);
                SelectTag(stageDisplayPicker, selectedStageDisplay);
                SelectTag(monitorPicker, prevMon);
                LoadSelectedMonitorProfileToUi();
            }
            finally
            {
                refreshingDisplays = false;
            }
        }

        static void SelectTag(ComboBox box, string tag)
        {
            if (box.Items.Count == 0) return;
            box.SelectedIndex = 0;
            if (string.IsNullOrEmpty(tag)) return;
            foreach (ComboBoxItem item in box.Items)
            {
                if (string.Equals((string)item.Tag, tag, StringComparison.OrdinalIgnoreCase))
                {
                    box.SelectedItem = item;
                    break;
                }
            }
        }

        public void RefreshLightingUi(LightSettings s, List<LightingPreset> presets)
        {
            if (s == null) return;
            boundSettings = s;
            refreshingUi = true;
            try
            {
                lights.IsChecked = s.LightsEnabled;
                captions.IsChecked = s.WordsEnabled;
                if (s.ReducedMotion) FinishCoverMotion();
                reducedMotion.IsChecked = s.ReducedMotion;
                reducedMotionLighting.IsChecked = s.ReducedMotion;

                if (quickBrightnessSlider != null) quickBrightnessSlider.Value = s.Brightness;
                if (quickThicknessSlider != null) quickThicknessSlider.Value = s.Thickness;
                if (quickGlowSlider != null) quickGlowSlider.Value = s.GlowIntensity;
                if (quickSensSlider != null) quickSensSlider.Value = s.Sensitivity;

                brightnessSlider.Value = s.Brightness;
                thicknessSlider.Value = s.Thickness;
                coreIntSlider.Value = s.CoreIntensity;
                innerGlowSlider.Value = s.InnerGlow;
                outerGlowSlider.Value = s.OuterGlow;
                diffusionSlider.Value = s.Diffusion;
                widthSlider.Value = s.Width;
                glowIntensitySlider.Value = s.GlowIntensity;
                softnessSlider.Value = s.Softness;
                saturationSlider.Value = s.Saturation;
                cornerRadiusSlider.Value = s.CornerRadius;
                bleedSlider.Value = s.AmbientBleed;

                tempSlider.Value = s.ColorTemperature;
                gradDirSlider.Value = s.GradientDirection;
                gradSmoothSlider.Value = s.GradientSmoothness;
                monochromeComp.IsChecked = s.MonochromeComplementary;

                animSpeedSlider.Value = s.AnimationSpeed;
                waveWidthSlider.Value = s.WaveWidth;
                motionIntensitySlider.Value = s.MotionIntensity;
                transitionMsSlider.Value = s.TransitionDurationMs;
                bassSpreadSlider.Value = s.BassSpreadSpeed;
                breathingSlider.Value = s.BreathingCycleSec;
                ambientReactive.IsChecked = s.AmbientAudioReactive;

                sensitivitySlider.Value = s.Sensitivity;
                bassSensSlider.Value = s.BassSensitivity;
                midSensSlider.Value = s.MidSensitivity;
                trebleSensSlider.Value = s.TrebleSensitivity;
                beatStrengthSlider.Value = s.BeatStrength;
                attackSlider.Value = s.AttackMs;
                releaseSlider.Value = s.ReleaseMs;
                beatPrediction.IsChecked = s.BeatPredictionEnabled;
                lightOffsetSlider.Value = s.LightingOffsetMs;

                edgeTop.IsChecked = s.EdgeTopEnabled;
                edgeBottom.IsChecked = s.EdgeBottomEnabled;
                edgeLeft.IsChecked = s.EdgeLeftEnabled;
                edgeRight.IsChecked = s.EdgeRightEnabled;
                edgeTopSlider.Value = s.EdgeTopIntensity;
                edgeBottomSlider.Value = s.EdgeBottomIntensity;
                edgeLeftSlider.Value = s.EdgeLeftIntensity;
                edgeRightSlider.Value = s.EdgeRightIntensity;
                perMonitorCheck.IsChecked = s.PerMonitorProfilesEnabled;

                if (lyricsSizeSlider != null) lyricsSizeSlider.Value = s.LyricSize;
                if (lyricsMotionSlider != null)
                {
                    lyricsMotionSlider.Value = s.LyricsMotionIntensity;
                    lyricsMotionSlider.IsEnabled = s.LyricsAudioReactive;
                }
                if (lyricActiveScaleSlider != null) lyricActiveScaleSlider.Value = s.LyricActiveScale * 100.0;
                if (lyricLineSpacingSlider != null) lyricLineSpacingSlider.Value = s.LyricLineSpacing * 100.0;
                if (lyricWordSpacingSlider != null) lyricWordSpacingSlider.Value = s.LyricWordSpacing * 100.0;
                if (lyricSecondaryOpSlider != null) lyricSecondaryOpSlider.Value = s.LyricSecondaryOpacity * 100.0;
                if (lyricGlowSlider != null) lyricGlowSlider.Value = s.LyricGlowStrength;
                if (lyricShadowSlider != null) lyricShadowSlider.Value = s.LyricShadowStrength;
                if (lyricDimSlider != null) lyricDimSlider.Value = s.LyricBackgroundDimming;
                if (lyricSoftnessSlider != null) lyricSoftnessSlider.Value = s.LyricTransitionSoftness;
                if (lyricCameraSlider != null) lyricCameraSlider.Value = s.LyricCameraMovement;
                if (lyricMotionSpeedSlider != null) lyricMotionSpeedSlider.Value = s.LyricMotionSpeed;
                if (lyricDepthSlider != null) lyricDepthSlider.Value = s.LyricDepthIntensity;
                if (constStarDensitySlider != null) constStarDensitySlider.Value = s.ConstellationStarDensity;
                if (constStarBrightSlider != null) constStarBrightSlider.Value = s.ConstellationStarBrightness;
                if (constConnOpSlider != null) constConnOpSlider.Value = s.ConstellationConnectionOpacity;
                if (constConnThickSlider != null) constConnThickSlider.Value = s.ConstellationConnectionThickness;
                if (constNodeGlowSlider != null) constNodeGlowSlider.Value = s.ConstellationNodeGlow;
                constCameraTrackCheck.IsChecked = s.ConstellationCameraTracking;
                minimalNextLineCheck.IsChecked = s.MinimalShowNextLine;
                showStageMetaCheck.IsChecked = s.ShowStageMetadata;

                lyricUseAlbumColors.IsChecked = s.LyricUseAlbumColors;
                desktopUseActiveStyle.IsChecked = s.DesktopLyricsUseActiveStyle;
                desktopShowPlate.IsChecked = s.DesktopLyricsShowPlate;
                lightingFollowsLyrics.IsChecked = s.LightingFollowsLyrics;
                dialogueLightCheck.IsChecked = s.DialogueLightTheme;
                dialogueAltSidesCheck.IsChecked = s.DialogueAlternatingSides;
                messengerTypingCheck.IsChecked = s.MessengerTypingAnticipation;
                codeFlowStoryCheck.IsChecked = s.CodeFlowStoryEnabled;
                intelDirectionCheck.IsChecked = s.IntelligentDirectionEnabled;
                SelectTag(messengerLayoutPicker, s.MessengerLayout);
                SelectTag(codeFlowStoryModePicker, s.CodeFlowStoryMode);
                SelectTag(codeFlowExpPicker, s.CodeFlowExperience);
                SelectTag(codeFlowLangPicker, s.CodeFlowLanguage);
                SelectTag(codeFlowThemePicker, s.CodeFlowTheme);
                SelectTag(codeFlowTypingPicker, s.CodeFlowTypingStyle);
                SelectTag(codeFlowCursorPicker, s.CodeFlowCursorStyle);
                SelectTag(codeFlowCursorThemePicker, s.CodeFlowCursorTheme);
                SelectTag(codeFlowFreqPicker, s.CodeFlowStoryFrequency);
                cfCameraCheck.IsChecked = s.CodeFlowCameraEnabled;
                cfTabsCheck.IsChecked = s.CodeFlowShowTabs;
                cfBreadCheck.IsChecked = s.CodeFlowShowBreadcrumbs;
                cfNumsCheck.IsChecked = s.CodeFlowShowLineNumbers;
                cfIndentCheck.IsChecked = s.CodeFlowShowIndentGuides;
                cfAlbumCardCheck.IsChecked = s.CodeFlowShowAlbumCard;
                cfOrigLyricCheck.IsChecked = s.CodeFlowShowOriginalLyrics;
                cfGhostCheck.IsChecked = s.CodeFlowGhostText;
                cfAutoCheck.IsChecked = s.CodeFlowAutocomplete;
                cfBracketCheck.IsChecked = s.CodeFlowAutoCloseBrackets;
                cfSearchCheck.IsChecked = s.CodeFlowSearchOverlays;
                cfDiagCheck.IsChecked = s.CodeFlowDiagnosticsWidgets;
                cfTermCheck.IsChecked = s.CodeFlowTerminalEvents;
                cfChorusCheck.IsChecked = s.CodeFlowChorusIntelligence;
                cfContrastCheck.IsChecked = s.CodeFlowHighContrast;
                cfRedGlowCheck.IsChecked = s.CodeFlowReducedGlow;
                cfNoFlashCheck.IsChecked = s.CodeFlowDisableFlashing;
                if (cfWidthSlider != null) cfWidthSlider.Value = s.CodeFlowEditorWidthPercent;
                if (cfCamStrSlider != null) cfCamStrSlider.Value = s.CodeFlowCameraStrength;
                if (cfZoomSlider != null) cfZoomSlider.Value = s.CodeFlowZoomIntensity;
                if (cfGlowSlider != null) cfGlowSlider.Value = s.CodeFlowCursorGlow;
                lyricHighlightHexBox.Text = s.LyricHighlightColor ?? "#F4C97A";
                lyricSecondaryHexBox.Text = s.LyricSecondaryColor ?? "#A8A3B8";
                SelectTag(lyricFontPicker, s.LyricFontFamily);
                SelectTag(lyricWeightPicker, s.LyricFontWeight);
                SelectTag(lyricAlignPicker, s.LyricAlignment);
                SelectTag(constellationThemePicker, s.ConstellationTheme);
                SelectTag(cinematicLayoutPicker, s.CinematicLayout);
                SelectTag(desktopPosPicker, s.DesktopLyricsPosition);
                SetActiveStyle(LyricFrameContext.ParseStyle(s.EffectiveStyle));

                HighlightModeGroup(modeButtons, s.EffectiveMode);
                HighlightModeGroup(colorModeButtons, s.ColorMode);
                HighlightIntGroup(colorCountButtons, s.ColorCount);
                HighlightIntGroup(flowDirButtons, s.FlowDirection);
                HighlightModeGroup(bassOriginButtons, s.BassOrigin);
                HighlightModeGroup(spectrumLayoutButtons, s.SpectrumLayout);
                HighlightModeGroup(qualityButtons, s.QualityTier);
                HighlightIntGroup(fpsButtons, s.FpsLimit);
                HighlightModeGroup(pausedBehButtons, s.PausedLightBehavior);

                RefreshColorStudioUi(s);
                UpdateModeContextVisibility(s);
                RefreshDisplays(s.Display, s.StageDisplay);
                if (presets != null) RefreshPresets(presets, s.ActivePresetId);
                SyncPhase5Controls(s);
            }
            finally
            {
                refreshingUi = false;
            }
        }

        void RefreshColorStudioUi(LightSettings s)
        {
            if (s == null) return;
            if (selectedColorIndex >= s.ColorCount) selectedColorIndex = Math.Max(0, s.ColorCount - 1);
            gradientStrip.SelectedIndex = selectedColorIndex;
            gradientStrip.RefreshFromSettings(s, null);

            string[] roleLabels = new[] { "1. Ana", "2. İkincil", "3. Vurgu", "4. Parlak", "5. Ortam" };
            selectedStopTitle.Text = roleLabels[selectedColorIndex] + " Renk";

            Color col = GetColorSlot(s, selectedColorIndex);
            selectedStopBadge.Background = new SolidColorBrush(col);
            colorWheel.SetColor(col);
            activeHexBox.Text = ColorScience.ToHex(col);
            activeLockCheck.IsChecked = (s.LockedColorMask & (1 << selectedColorIndex)) != 0;

            bool prevRef = refreshingUi;
            refreshingUi = true;
            if (activeStopBriSlider != null) activeStopBriSlider.Value = GetColorBri(s, selectedColorIndex);
            if (activeStopWeightSlider != null) activeStopWeightSlider.Value = GetColorWeight(s, selectedColorIndex);
            if (activeStopPosSlider != null)
            {
                ColorScience.ComputeEffectiveStopPositions(s, effectiveStopScratch);
                activeStopPosSlider.Value = effectiveStopScratch[selectedColorIndex];
            }
            refreshingUi = prevRef;

            colorModeExplainText.Text = DescribeColorMode(s.ColorMode);
            RebuildSwatchStrip(recentColorsRow, s.RecentColors, s, false);
            RebuildSwatchStrip(favoriteColorsRow, s.FavoriteColors, s, true);
            SetAlbumPaletteInfo(latestAlbumPalette, cover.Source);
        }

        void RebuildSwatchStrip(WrapPanel panel, List<string> hexList, LightSettings s, bool canRemove)
        {
            panel.Children.Clear();
            if (hexList == null || hexList.Count == 0)
            {
                panel.Children.Add(new TextBlock { Text = "Henüz kayıt yok", FontSize = 11, Foreground = Ink("#7E7888"), Margin = new Thickness(0, 2, 0, 2) });
                return;
            }
            for (int i = 0; i < hexList.Count; i++)
            {
                string hex = hexList[i];
                Color c;
                if (!ColorScience.TryParseHex(hex, out c)) continue;
                var b = new Button
                {
                    Width = 22,
                    Height = 22,
                    Padding = new Thickness(0),
                    Margin = new Thickness(0, 0, 5, 4),
                    Background = new SolidColorBrush(c),
                    BorderBrush = Ink("#565366"),
                    ToolTip = canRemove ? (hex + " (Tıkla: uygula · Sağ tık: kaldır)") : (hex + " (Tıkla: uygula)")
                };
                b.Click += delegate
                {
                    PushColorUndo(s);
                    ApplyColorHex(selectedColorIndex, hex, s, true);
                };
                if (canRemove)
                {
                    b.MouseRightButtonDown += delegate (object sender, System.Windows.Input.MouseButtonEventArgs e)
                    {
                        e.Handled = true;
                        s.FavoriteColors.Remove(hex);
                        RefreshColorStudioUi(s);
                        Raise(LightingChanged);
                    };
                }
                panel.Children.Add(b);
            }
        }

        static string DescribeColorMode(string cm)
        {
            if (cm == "AlbumAuto") return "Albüm Oto: Çalan parçanın kapağından çıkarılan renkleri canlı kullanır (kilitlenen slotlar sabit kalır).";
            if (cm == "Custom") return "Özel: Tamamen seçtiğin renk duraklarını kullanır.";
            if (cm == "Hybrid") return "Hibrit: Sabitlediğin slotları korur, kalanları albüm kapağından otomatik tamamlar.";
            if (cm == "Monochrome") return "Tek Ton: Ana renk tonundan uyumlu açık/koyu katmanlar türetir.";
            return "Adaptif: Albüm renklerini müziğin enerjisine göre dinamik olarak kaydırır.";
        }

        void RebuildEffectGalleryCards(LightSettings s)
        {
            var settings = s ?? boundSettings ?? new LightSettings();
            string activeMode = settings.ResolveEffectiveLightingMode();
            HighlightModeGroup(galleryCategoryButtons, selectedGalleryCategory);

            modeButtons.Clear();
            effectGalleryPanel.Children.Clear();

            var filtered = new List<string>();
            if (string.Equals(selectedGalleryCategory, "Son Kullanılan", StringComparison.Ordinal))
            {
                if (settings.RecentLightingModes != null && settings.RecentLightingModes.Count > 0)
                    filtered.AddRange(settings.RecentLightingModes);
                else
                    filtered.Add(activeMode);
            }
            else
            {
                for (int i = 0; i < LightingEngine.AllModes.Length; i++)
                {
                    string modeName = LightingEngine.AllModes[i];
                    var desc = LightingEffectVisuals.GetDescriptor(modeName);
                    if (string.Equals(selectedGalleryCategory, "Tümü", StringComparison.Ordinal))
                        filtered.Add(modeName);
                    else if (string.Equals(selectedGalleryCategory, "Favoriler", StringComparison.Ordinal))
                    {
                        if (settings.IsFavoriteLightingMode(modeName)) filtered.Add(modeName);
                    }
                    else if (string.Equals(desc.Category, selectedGalleryCategory, StringComparison.OrdinalIgnoreCase))
                        filtered.Add(modeName);
                }
            }

            if (filtered.Count == 0)
            {
                effectGalleryPanel.Children.Add(new TextBlock
                {
                    Text = "Bu kategoride henüz kayıtlı efekt yok.",
                    FontSize = 12,
                    Foreground = Ink("#9EA9BA"),
                    Margin = new Thickness(2, 6, 0, 10)
                });
                return;
            }

            for (int i = 0; i < filtered.Count; i++)
            {
                string modeName = filtered[i];
                var desc = LightingEffectVisuals.GetDescriptor(modeName);
                bool isFav = settings.IsFavoriteLightingMode(modeName);

                var cardBtn = new Button
                {
                    Tag = modeName,
                    Width = 198,
                    Margin = new Thickness(0, 0, 8, 8),
                    Padding = new Thickness(8, 7, 8, 7),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch
                };

                var cardStack = new StackPanel();
                var topLine = new DockPanel();
                var favBtn = new Button
                {
                    Content = isFav ? "★" : "☆",
                    FontSize = 12,
                    Padding = new Thickness(4, 0, 4, 0),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = Ink(isFav ? "#F6C86E" : "#8E99AA"),
                    ToolTip = isFav ? "Favorilerden çıkar" : "Favorilere ekle"
                };
                DockPanel.SetDock(favBtn, Dock.Right);
                favBtn.Click += delegate(object sender, RoutedEventArgs e)
                {
                    e.Handled = true;
                    var cur = boundSettings ?? settings;
                    cur.ToggleFavoriteLightingMode(modeName);
                    RebuildEffectGalleryCards(cur);
                    Raise(LightingChanged);
                };
                topLine.Children.Add(favBtn);

                var catBadge = new Border
                {
                    Background = AhenkDesignSystem.FrozenBrush(desc.PrimaryTint, 0.16),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(5, 1, 5, 1),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Child = new TextBlock { Text = desc.Category, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(desc.PrimaryTint) }
                };
                topLine.Children.Add(catBadge);
                cardStack.Children.Add(topLine);

                var thumb = new Image
                {
                    Source = LightingEffectVisuals.GetPreviewImage(modeName),
                    Height = 44,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(0, 5, 0, 5)
                };
                cardStack.Children.Add(new Border { CornerRadius = new CornerRadius(5), ClipToBounds = true, Background = Ink("#080A0F"), Child = thumb });

                var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
                titleRow.Children.Add(BuildModeIcon(modeName));
                titleRow.Children.Add(new TextBlock { Text = modeName, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ink("#F2F5FA"), VerticalAlignment = VerticalAlignment.Center });
                cardStack.Children.Add(titleRow);

                cardStack.Children.Add(new TextBlock
                {
                    Text = desc.ShortSummary,
                    FontSize = 11.5,
                    Foreground = Ink("#A9B4C6"),
                    TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.Wrap, Height = 32, LineHeight = 16,
                    Margin = new Thickness(0, 2, 0, 0)
                });

                cardBtn.Content = cardStack;
                cardBtn.Click += delegate
                {
                    if (refreshingUi) return;
                    var cur = boundSettings ?? settings;
                    cur.SpotifyMode = null;
                    cur.LightingDirectorMode = "Manual";
                    cur.Mode = modeName;
                    cur.RecordRecentLightingMode(modeName);
                    HighlightModeGroup(modeButtons, modeName);
                    HighlightModeGroup(rightModeChips, modeName);
                    SelectTag(directorModeCombo, "Manual");
                    UpdateModeContextVisibility(cur);
                    if (LightModeChanged != null) LightModeChanged(modeName);
                    Raise(LightingChanged);
                };
                modeButtons.Add(cardBtn);
                effectGalleryPanel.Children.Add(cardBtn);
            }
            HighlightModeGroup(modeButtons, activeMode);
            var activeDesc = LightingEffectVisuals.GetDescriptor(activeMode);
            galleryActiveParamsText.Text = "Etkin parametreler: " + activeDesc.ActiveParametersLabel
                + string.Format("   ·   Parlaklık %{0:0} · Hareket %{1:0} · Hız %{2:0}", settings.Brightness, settings.MotionIntensity, settings.AnimationSpeed);
        }

        void UpdateModeContextVisibility(LightSettings s)
        {
            string m = LightSettings.NormalizeMode(s.EffectiveMode);
            bool isStatic = m == "Static";

            if (sensitivitySlider != null) sensitivitySlider.IsEnabled = !isStatic;
            if (quickSensSlider != null) quickSensSlider.IsEnabled = !isStatic;
            if (bassSensSlider != null) bassSensSlider.IsEnabled = !isStatic;
            if (midSensSlider != null) midSensSlider.IsEnabled = !isStatic;
            if (trebleSensSlider != null) trebleSensSlider.IsEnabled = !isStatic;
            if (beatStrengthSlider != null) beatStrengthSlider.IsEnabled = !isStatic;
            if (beatPrediction != null) beatPrediction.IsEnabled = !isStatic;
            if (lightOffsetSlider != null) lightOffsetSlider.IsEnabled = !isStatic;

            if (bassOriginPanel != null) bassOriginPanel.Visibility = m == "Bass Pulse" ? Visibility.Visible : Visibility.Collapsed;
            if (spectrumLayoutPanel != null) spectrumLayoutPanel.Visibility = m == "Spectrum" ? Visibility.Visible : Visibility.Collapsed;
            if (breathingCyclePanel != null) breathingCyclePanel.Visibility = m == "Breathing" ? Visibility.Visible : Visibility.Collapsed;
            if (ambientModePanel != null) ambientModePanel.Visibility = m == "Ambient" ? Visibility.Visible : Visibility.Collapsed;
            if (perMonitorPanel != null) perMonitorPanel.Visibility = s.PerMonitorProfilesEnabled ? Visibility.Visible : Visibility.Collapsed;

            if (modeHintText != null)
                modeHintText.Text = DescribeMode(m);
            var activeDesc = LightingEffectVisuals.GetDescriptor(m);
            galleryActiveParamsText.Text = "Etkin parametreler: " + activeDesc.ActiveParametersLabel
                + string.Format("   ·   Parlaklık %{0:0} · Hareket %{1:0} · Hız %{2:0}", s.Brightness, s.MotionIntensity, s.AnimationSpeed);
        }

        static string DescribeMode(string mode)
        {
            if (mode == "Music Sync") return "Dengeli çok-bantlı tepki: bas kenarları genişletir, tiz parıltı ekler.";
            if (mode == "Ambient") return "Çok düşük çekirdekli, yavaş ve göz yormayan atmosferik alan.";
            if (mode == "Aurora") return "Karanlık boşluklar arasında karşı yönlerde süzülen kuzey ışığı perdeleri.";
            if (mode == "Twin Comets") return "Zıt yönlerde ilerleyen iki ışık izi bas vuruşlarıyla genişler.";
            if (mode == "Silk Current") return "Bas geniş bir ışık halesi oluşturur. Orta ve tiz sesler iki yönde akan şeritleri ve parlak uçlarını şekillendirir.";
            if (mode == "Prism Tide") return "Bas, orta ve tiz sesler üç renk şeridini ayrı ayrı aydınlatır.";
            if (mode == "Nebula") return "Farklı hızlarda süzülen çok katmanlı kozmik bulutsu ve yumuşak bas nefesleri.";
            if (mode == "Eclipse") return "Derin karanlık tutulma zemini etrafında yavaşça dönen sıcak ve soğuk korona yayları.";
            if (mode == "Photon") return "Ritim vuruşlarında kenar boyunca kayıp yumuşakça sönen kontrollü enerji paketleri.";
            if (mode == "Solar Flare") return "Bas darbelerinde iki kutuptan dışa yayılan sıcak ışık dalgaları ve parlak çekirdek.";
            if (mode == "Velvet") return "OLED ekranlar için göz yormayan, düşük çekirdekli ve ekstra yumuşak ipeksi atmosfer.";
            if (mode == "Horizon") return "Çoklu monitörler boyunca yatayda kesintisiz süzülen ufuk ve şafak ışık akışı.";
            if (mode == "Chromatic Tide") return "Bas, orta ve tiz frekansları üç katmanlı zıt renk akıntılarına dönüştürür.";
            if (mode == "Bass Pulse") return "Bas vuruşlarında seçilen bölgeden yayılan parlak dalga ve sönüm izi.";
            if (mode == "Liquid Flow") return "Farklı hızlarda akıp birleşen ve ayrılan organik sıvı ışık kütleleri.";
            if (mode == "Spectrum") return "Gerçek 16 FFT frekans bandının alt (bas) / yan (mid) / üst (tiz) bölgesel tepkisi.";
            if (mode == "Breathing") return "Sakin nefes ritminde yumuşak kalınlık ve glow genişlemesi.";
            if (mode == "Cinematic") return "Karanlık ve parlak odak havuzları arasında güçlü sinematik kontrast.";
            return "Hareketsiz özelleştirilebilir 1-5 renkli gradyan (boşta sıfır GPU/CPU yükü).";
        }

        public void RenderFrame(PlaybackSnapshot snap, Line line, double lyricTime, double previewIntensity, double intro = 0)
        {
            if (!IsVisible) return;

            preview.Intensity(previewIntensity);
            if (activeNavPage == 1) lightingStudioPreview.Intensity(previewIntensity);
            source.Text = snap.SourceLabel;
            topSourcePillText.Text = snap.SourceLabel;
            rightSongSource.Text = snap.SourceLabel;
            if (!string.IsNullOrEmpty(snap.Title)) rightSongTitle.Text = snap.Title;
            var dotColor = snap.IsPlaying ? AhenkTokens.Success : AhenkTokens.Warning;
            var currentDot = topSourcePillDot.Fill as SolidColorBrush;
            if (currentDot == null || currentDot.Color != dotColor) topSourcePillDot.Fill = AhenkDesignSystem.FrozenBrush(dotColor);
            skipButton.Visibility = snap.IsDemo || snap.IsLocalFile ? Visibility.Visible : Visibility.Collapsed;
            pauseButton.Visibility = snap.IsDemo || snap.CanToggle || !string.IsNullOrEmpty(snap.Key) ? Visibility.Visible : Visibility.Collapsed;
            pauseButton.IsEnabled = snap.IsDemo || snap.CanToggle;
            backTime.Visibility = forwardTime.Visibility = !snap.IsDemo && snap.CanSeek ? Visibility.Visible : Visibility.Collapsed;
            prevButton.Visibility = nextButton.Visibility = !snap.IsDemo && !snap.IsLocalFile && !string.IsNullOrEmpty(snap.Key) ? Visibility.Visible : Visibility.Collapsed;
            prevButton.IsEnabled = snap.CanSkipPrevious;
            nextButton.IsEnabled = snap.CanSkipNext;
            var glyph = snap.IsPlaying ? PauseShape : PlayShape;
            if (playSymbol.Data != glyph)
            {
                playSymbol.Data = glyph;
                string label = snap.IsPlaying ? "Duraklat" : "Oynat";
                pauseButton.ToolTip = label;
                System.Windows.Automation.AutomationProperties.SetName(pauseButton, label);
            }
            artistLine.Text = snap.Artist ?? "";
            if (!string.IsNullOrEmpty(snap.Title)) song.Text = snap.Title;

            studioKaraoke.Draw(intro > 0 ? null : line, lyricTime);
            if (intro > 0)
            {
                verse.Text = "İlk sözlere " + (int)Math.Ceiling(intro) + " sn";
                verse.Opacity = .8;
                prevVerse.Visibility = Visibility.Collapsed;
                nextVerse.Visibility = Visibility.Collapsed;
            }
            else
            {
                verse.Opacity = 1.0;
                UpdateAdjacentPreviewLines(line);
            }
            verse.Visibility = intro > 0 || (line != null && !string.IsNullOrWhiteSpace(line.Text)) ? Visibility.Visible : Visibility.Collapsed;
            SyncPlayer(snap);
            UpdateNavSpotifyStatus(snap);

            if (snap.IsPlaying && cover.Source == null && (boundSettings == null || !boundSettings.ReducedMotion))
            {
                if (record.RenderTransform != spin) record.RenderTransform = spin;
                spin.Angle = (snap.Position * 12) % 360;
            }
        }

        public static string FormatTimestamp(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds)) return "–";
            int n = (int)Math.Max(0, seconds);
            return (n / 60) + ":" + (n % 60).ToString("00");
        }

        void SetupTray()
        {
            tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(typeof(StudioWindow).Assembly.Location) ?? System.Drawing.SystemIcons.Application;
            tray.Text = "Ahenk";
            tray.Visible = true;
            tray.ContextMenuStrip = new Forms.ContextMenuStrip();
            tray.ContextMenuStrip.Items.Add("Ahenk’i aç", null, delegate { Show(); Activate(); });
            tray.ContextMenuStrip.Items.Add("Hızlı tepsi paneli", null, delegate { Raise(TrayFlyoutRequested); });
            tray.ContextMenuStrip.Items.Add("Mini oynatıcı", null, delegate { Raise(MiniPlayerRequested); });
            tray.ContextMenuStrip.Items.Add("AHENK Panorama başlat", null, delegate { Raise(StartPanoramaRequested); });
            tray.ContextMenuStrip.Items.Add("Masaüstü sözlerini aç/kapat", null, delegate { Raise(ToggleDesktopLyricsRequested); });
            tray.ContextMenuStrip.Items.Add("Tam ekran söz sahnesi", null, delegate { Show(); Raise(OpenWordsStageRequested); });
            tray.ContextMenuStrip.Items.Add("Golden Constellation sahnesi", null, delegate { Show(); Raise(GoldenConstellationRequested); });
            tray.ContextMenuStrip.Items.Add("Albüm sahnesi", null, delegate { Show(); Raise(OpenAlbumStageRequested); });
            tray.ContextMenuStrip.Items.Add("Çıkış", null, delegate { Raise(ExitRequested); });
            tray.DoubleClick += delegate { Show(); Activate(); };
            tray.MouseClick += delegate (object sender, Forms.MouseEventArgs e)
            {
                if (e.Button == Forms.MouseButtons.Left)
                    Raise(TrayFlyoutRequested);
            };
        }

        void BuildStudio(LightSettings lighting)
        {
            studioKaraoke = new KaraokeRenderer(verse);
            Resources = (ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='Slider'>
    <Setter Property='Height' Value='22'/>
    <Setter Property='IsMoveToPointEnabled' Value='True'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Slider'>
          <Grid Background='Transparent'>
            <Border Height='4' Background='#232834' CornerRadius='2' VerticalAlignment='Center'/>
            <Track Name='PART_Track'>
              <Track.DecreaseRepeatButton>
                <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
                  <RepeatButton.Template>
                    <ControlTemplate>
                      <Border Height='4' CornerRadius='2'>
                        <Border.Background>
                          <LinearGradientBrush StartPoint='0,0' EndPoint='1,0'>
                            <GradientStop Color='#64D7BA' Offset='0'/>
                            <GradientStop Color='#EAC181' Offset='1'/>
                          </LinearGradientBrush>
                        </Border.Background>
                      </Border>
                    </ControlTemplate>
                  </RepeatButton.Template>
                </RepeatButton>
              </Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton>
                <RepeatButton Command='Slider.IncreaseLarge' Opacity='0' Focusable='False'/>
              </Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb Width='13' Height='13'>
                  <Thumb.Template>
                    <ControlTemplate>
                      <Ellipse Name='thDot' Fill='#F5F6F8' Stroke='#181E27' StrokeThickness='1.5'/>
                      <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                          <Setter TargetName='thDot' Property='Fill' Value='#FFFFFF'/>
                          <Setter TargetName='thDot' Property='Stroke' Value='#82E8C0'/>
                        </Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='Button'>
    <Setter Property='HorizontalContentAlignment' Value='Center'/>
    <Setter Property='Foreground' Value='#F5F6F8'/>
    <Setter Property='Background' Value='#181E27'/>
    <Setter Property='BorderBrush' Value='#28303E'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='12,7'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border Name='box' Background='{TemplateBinding Background}' CornerRadius='9' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}'>
            <ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='box' Property='Background' Value='#222A37'/>
              <Setter TargetName='box' Property='BorderBrush' Value='#4A566B'/>
            </Trigger>
            <Trigger Property='IsPressed' Value='True'>
              <Setter TargetName='box' Property='Background' Value='#2B3444'/>
            </Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'>
              <Setter TargetName='box' Property='BorderBrush' Value='#82E8C0'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.38'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='#EAE3ED'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <StackPanel Orientation='Horizontal' Background='Transparent'>
            <Border Name='chkBox' Width='16' Height='16' CornerRadius='4' Background='#1B1A22' BorderBrush='#524F62' BorderThickness='1.2' VerticalAlignment='Center' Margin='0,0,8,0'>
              <Path Name='chkMark' Data='M 3,8 L 6.5,11.5 L 13,4.5' Stroke='#15141A' StrokeThickness='2' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Visibility='Collapsed'/>
            </Border>
            <ContentPresenter VerticalAlignment='Center'/>
          </StackPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='chkBox' Property='Background' Value='#E7B18C'/>
              <Setter TargetName='chkBox' Property='BorderBrush' Value='#E7B18C'/>
              <Setter TargetName='chkMark' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='chkBox' Property='BorderBrush' Value='#F8BE92'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.45'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='TextBox'>
    <Setter Property='Background' Value='#17161E'/>
    <Setter Property='Foreground' Value='#F7F2E9'/>
    <Setter Property='CaretBrush' Value='#F7F2E9'/>
    <Setter Property='BorderBrush' Value='#484556'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='7,3'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TextBox'>
          <Border Name='tbBorder' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='6'>
            <ScrollViewer Name='PART_ContentHost' Margin='0' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsKeyboardFocused' Value='True'>
              <Setter TargetName='tbBorder' Property='BorderBrush' Value='#E7B18C'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ToolTip'>
    <Setter Property='Background' Value='#161B24'/>
    <Setter Property='Foreground' Value='#F0F4FA'/>
    <Setter Property='BorderBrush' Value='#3A4558'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='9,6'/>
    <Setter Property='FontSize' Value='12'/>
  </Style>

  <Style TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='#EEF2F7'/>
    <Setter Property='Background' Value='#141820'/>
    <Setter Property='Padding' Value='10,7'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBoxItem'>
          <Border Name='itemBg' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' CornerRadius='6' Margin='2,1'>
            <ContentPresenter VerticalAlignment='Center' TextElement.Foreground='{TemplateBinding Foreground}'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsHighlighted' Value='True'>
              <Setter TargetName='itemBg' Property='Background' Value='#242C3B'/>
            </Trigger>
            <Trigger Property='IsSelected' Value='True'>
              <Setter TargetName='itemBg' Property='Background' Value='#2E3C50'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Foreground' Value='#8B96A8'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ComboBox'>
    <Setter Property='Foreground' Value='#EEF2F7'/>
    <Setter Property='Background' Value='#141820'/>
    <Setter Property='BorderBrush' Value='#2E3748'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='10,6'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBox'>
          <Grid>
            <ToggleButton Name='ToggleButton' Focusable='False' IsChecked='{Binding Path=IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}' ClickMode='Press'>
              <ToggleButton.Template>
                <ControlTemplate TargetType='ToggleButton'>
                  <Border Name='cbBorder' Background='#141820' BorderBrush='#2E3748' BorderThickness='1' CornerRadius='9' Padding='10,6'>
                    <Grid>
                      <Grid.ColumnDefinitions>
                        <ColumnDefinition Width='*'/>
                        <ColumnDefinition Width='18'/>
                      </Grid.ColumnDefinitions>
                      <Path Grid.Column='1' Data='M 3,6 L 8,11 L 13,6' Stroke='#B6C2D2' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round' HorizontalAlignment='Center' VerticalAlignment='Center'/>
                    </Grid>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'>
                      <Setter TargetName='cbBorder' Property='BorderBrush' Value='#82E8C0'/>
                    </Trigger>
                    <Trigger Property='IsKeyboardFocused' Value='True'>
                      <Setter TargetName='cbBorder' Property='BorderBrush' Value='#82E8C0'/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </ToggleButton.Template>
            </ToggleButton>
            <ContentPresenter Name='ContentSite' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' TextElement.Foreground='{TemplateBinding Foreground}' Margin='10,6,28,6' VerticalAlignment='Center' HorizontalAlignment='Left'/>
            <Popup Name='Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
              <Border Name='DropDownBorder' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='240' Background='#141820' BorderBrush='#343E52' BorderThickness='1' CornerRadius='9' Margin='0,4,0,0' Padding='4'>
                <ScrollViewer VerticalScrollBarVisibility='Auto'>
                  <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/>
                </ScrollViewer>
              </Border>
            </Popup>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='Expander'>
    <Setter Property='Foreground' Value='#CBD5E1'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Expander'>
          <StackPanel>
            <ToggleButton IsChecked='{Binding IsExpanded, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}' Foreground='{TemplateBinding Foreground}' Cursor='Hand'>
              <ToggleButton.Template>
                <ControlTemplate TargetType='ToggleButton'>
                  <Border Name='exHdr' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' Padding='8,6' CornerRadius='8'>
                    <StackPanel Orientation='Horizontal'>
                      <Path Name='exArrow' Data='M 4,2 L 9,6 L 4,10' Stroke='#A8B8CE' StrokeThickness='1.7' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Margin='0,0,8,0' VerticalAlignment='Center'/>
                      <ContentPresenter VerticalAlignment='Center' TextElement.Foreground='{TemplateBinding Foreground}'/>
                    </StackPanel>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsChecked' Value='True'>
                      <Setter TargetName='exArrow' Property='Data' Value='M 2,4 L 6,9 L 10,4'/>
                      <Setter TargetName='exArrow' Property='Stroke' Value='#82E8C0'/>
                    </Trigger>
                    <Trigger Property='IsMouseOver' Value='True'>
                      <Setter TargetName='exHdr' Property='Background' Value='#181E2A'/>
                      <Setter TargetName='exArrow' Property='Stroke' Value='#F0F6FC'/>
                    </Trigger>
                    <Trigger Property='IsKeyboardFocused' Value='True'>
                      <Setter TargetName='exHdr' Property='BorderBrush' Value='#82E8C0'/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </ToggleButton.Template>
              <ContentPresenter ContentSource='Header' TextElement.Foreground='{TemplateBinding Foreground}'/>
            </ToggleButton>
            <ContentPresenter Name='ExpandSite' Visibility='Collapsed' Margin='0,6,0,0'/>
          </StackPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsExpanded' Value='True'>
              <Setter TargetName='ExpandSite' Property='Visibility' Value='Visible'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ContextMenu'>
    <Setter Property='Background' Value='#1D1C25'/>
    <Setter Property='BorderBrush' Value='#4A4759'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Foreground' Value='#F2ECE4'/>
    <Setter Property='Padding' Value='4'/>
  </Style>
  <Style TargetType='MenuItem'>
    <Setter Property='Foreground' Value='#F2ECE4'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Padding' Value='10,6'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='MenuItem'>
          <Border Name='miBg' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' CornerRadius='5'>
            <ContentPresenter ContentSource='Header' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsHighlighted' Value='True'>
              <Setter TargetName='miBg' Property='Background' Value='#343142'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='8'/>
    <Setter Property='MinWidth' Value='8'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Grid Background='#14131A' Width='8'>
            <Track Name='PART_Track' IsDirectionReversed='True'>
              <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType='Thumb'>
                      <Border Name='sbThumb' Background='#3B3848' CornerRadius='4' Margin='1,2'/>
                      <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='sbThumb' Property='Background' Value='#68627C'/></Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>");

            BuildPhase5Shell(lighting);
        }

        void BuildLightingPanel(StackPanel root, LightSettings lighting)
        {
            var topBar = new DockPanel { Margin = new Thickness(0, 4, 0, 6) };
            topBar.Children.Add(lights);
            lights.Content = "Ekran kenarlarını aydınlat";
            lights.IsChecked = lighting.LightsEnabled;
            lights.Click += delegate
            {
                if (refreshingUi) return;
                lighting.LightsEnabled = lights.IsChecked == true;
                Raise(LightingChanged);
            };
            root.Children.Add(topBar);

            var navRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 8) };
            root.Children.Add(navRow);
            string[] secTitles = new[] { "Temel", "Temalar", "Renk Stüdyosu", "Görünüm", "Hareket", "Müzik", "Ekranlar", "Performans" };
            for (int i = 0; i < secTitles.Length; i++)
            {
                int idx = i;
                var btn = new Button { Tag = idx, FontSize = 11.5 };
                AddCompactButton(navRow, btn, secTitles[i], delegate { SelectLightSection(idx); });
                lightSectionButtons.Add(btn);

                lightSections[i] = new StackPanel();
                root.Children.Add(lightSections[i]);
            }

            BuildSectionBasic(lightSections[0], lighting);
            BuildSectionPresets(lightSections[1]);
            BuildSectionColorStudio(lightSections[2], lighting);
            BuildSectionAppearance(lightSections[3], lighting);
            BuildSectionMotion(lightSections[4], lighting);
            BuildSectionMusic(lightSections[5], lighting);
            BuildSectionDisplays(lightSections[6], lighting);
            BuildSectionPerformance(lightSections[7], lighting);

            audioStatus.FontSize = 11.5;
            audioStatus.Foreground = Ink("#9A94A3");
            audioStatus.Margin = new Thickness(0, 12, 0, 0);
            audioStatus.TextWrapping = TextWrapping.Wrap;
            audioStatus.Text = "Ses analizi hazırlanıyor…";
            root.Children.Add(audioStatus);

            SelectLightSection(0);
            UpdateModeContextVisibility(lighting);
        }

        void SelectLightSection(int index)
        {
            string[] secNames = new[] { "Efektler", "Temalar Galerisi", "Renk Stüdyosu", "Optik & Katmanlar" };
            ActiveLightSectionTitleForTest = (index >= 0 && index < secNames.Length) ? secNames[index] : "";
            activeLightSection = Math.Max(0, Math.Min(lightSections.Length - 1, index));
            var activeBg = Ink("#1E4643");
            var idleBg = Ink("#191F2B");
            for (int i = 0; i < lightSections.Length; i++)
            {
                lightSections[i].Visibility = i == activeLightSection ? Visibility.Visible : Visibility.Collapsed;
                lightSectionButtons[i].Background = i == activeLightSection ? activeBg : idleBg;
            }
        }

        string selectedGalleryCategory = "Tümü";
        readonly WrapPanel galleryCategoryStrip = new WrapPanel { Margin = new Thickness(0, 6, 0, 10) };
        readonly WrapPanel effectGalleryPanel = new WrapPanel { Margin = new Thickness(0, 2, 0, 8) };
        readonly List<Button> galleryCategoryButtons = new List<Button>();
        readonly TextBlock galleryActiveParamsText = new TextBlock { FontSize = 11.5, Foreground = Ink("#9CCAB8"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 10) };

        void BuildSectionBasic(StackPanel stack, LightSettings lighting)
        {
            lighting.Mode = LightSettings.NormalizeMode(lighting.Mode);
            var hdrRow = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var galleryActions = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(galleryActions, Dock.Right);
            var savePresetQuick = AhenkDesignSystem.CreateSecondaryButton("Hazır ayar kaydet");
            savePresetQuick.Padding = new Thickness(10, 4, 10, 4);
            savePresetQuick.FontSize = 11.5;
            savePresetQuick.Margin = new Thickness(0, 0, 6, 0);
            savePresetQuick.Click += delegate { Raise(PresetSaveCurrentRequested); };
            var resetDefaultsQuick = AhenkDesignSystem.CreateSecondaryButton("Varsayılana dön");
            resetDefaultsQuick.Padding = new Thickness(10, 4, 10, 4);
            resetDefaultsQuick.FontSize = 11.5;
            resetDefaultsQuick.Click += delegate { Raise(PresetResetDefaultsRequested); };
            galleryActions.Children.Add(savePresetQuick);
            galleryActions.Children.Add(resetDefaultsQuick);
            hdrRow.Children.Add(galleryActions);

            var hdr = Label("Efekt galerisi  ·  " + LightingEngine.AllModes.Length, 15, "#E9EFF9");
            hdr.FontWeight = FontWeights.SemiBold;
            hdr.VerticalAlignment = VerticalAlignment.Center;
            hdrRow.Children.Add(hdr);
            stack.Children.Add(hdrRow);

            galleryCategoryButtons.Clear();
            galleryCategoryStrip.Children.Clear();
            string[] cats = LightingEffectVisuals.Categories;
            for (int c = 0; c < cats.Length; c++)
            {
                string cat = cats[c];
                var catBtn = new Button { Tag = cat, FontSize = 11.5, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 6) };
                catBtn.Content = cat;
                catBtn.Click += delegate
                {
                    selectedGalleryCategory = cat;
                    RebuildEffectGalleryCards(boundSettings ?? lighting);
                };
                galleryCategoryButtons.Add(catBtn);
                galleryCategoryStrip.Children.Add(catBtn);
            }
            stack.Children.Add(galleryCategoryStrip);
            stack.Children.Add(effectGalleryPanel);
            RebuildEffectGalleryCards(lighting);

            modeHintText.FontSize = 12.5;
            modeHintText.Foreground = Ink("#CBD5E1");
            modeHintText.TextWrapping = TextWrapping.Wrap;
            modeHintText.Margin = new Thickness(0, 2, 0, 4);
            stack.Children.Add(modeHintText);
            stack.Children.Add(galleryActiveParamsText);

            var quickCard = new StackPanel();
            stack.Children.Add(Card(quickCard, "#16151C", 12));
            var qTitle = Label("Hızlı Ayarlar", 13, "#F2E8DF");
            qTitle.FontWeight = FontWeights.SemiBold;
            quickCard.Children.Add(qTitle);

            quickBrightnessSlider = AddLightSlider(quickCard, "Parlaklık", 0, 100, lighting.Brightness, "%", v =>
            {
                lighting.Brightness = v;
                SyncSliderPair(brightnessSlider, v);
            });
            quickThicknessSlider = AddLightSlider(quickCard, "Çizgi kalınlığı", 1, 12, lighting.Thickness, " px", v =>
            {
                lighting.Thickness = v;
                SyncSliderPair(thicknessSlider, v);
                Raise(ShapeChanged);
            });
            quickGlowSlider = AddLightSlider(quickCard, "Glow yoğunluğu", 0, 150, lighting.GlowIntensity, "%", v =>
            {
                lighting.GlowIntensity = v;
                SyncSliderPair(glowIntensitySlider, v);
            });
            quickSensSlider = AddLightSlider(quickCard, "Müzik hassasiyeti", 0, 100, lighting.Sensitivity, "%", v =>
            {
                lighting.Sensitivity = v;
                SyncSliderPair(sensitivitySlider, v);
            });

            var monLbl = Label("Hedef Monitör", 12, "#DCD5DE");
            monLbl.Margin = new Thickness(0, 10, 0, 4);
            quickCard.Children.Add(monLbl);
            quickDisplayPicker.SelectionChanged += delegate
            {
                if (refreshingDisplays || refreshingUi || quickDisplayPicker.SelectedItem == null) return;
                lighting.Display = (string)((ComboBoxItem)quickDisplayPicker.SelectedItem).Tag;
                SelectTag(displayPicker, lighting.Display);
                if (DisplaySelectionChanged != null) DisplaySelectionChanged(lighting.Display);
                Raise(LightingChanged);
            };
            quickCard.Children.Add(quickDisplayPicker);

            var jumpRow = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            stack.Children.Add(jumpRow);
            AddCompactButton(jumpRow, new Button { FontSize = 11.5 }, "Temalar Galerisi →", delegate { SelectLightSection(1); });
            AddCompactButton(jumpRow, new Button { FontSize = 11.5 }, "Renk Stüdyosu →", delegate { SelectLightSection(2); });
            AddCompactButton(jumpRow, new Button { FontSize = 11.5 }, "Optik & Katmanlar →", delegate { SelectLightSection(3); });
        }

        void SyncSliderPair(Slider other, double value)
        {
            if (other == null || syncingQuickSliders) return;
            syncingQuickSliders = true;
            try
            {
                if (Math.Abs(other.Value - value) > 0.01) other.Value = value;
            }
            finally { syncingQuickSliders = false; }
        }

        void BuildSectionPresets(StackPanel stack)
        {
            presetGallery.PresetSelected += id => { if (PresetSelectedRequested != null) PresetSelectedRequested(id); };
            presetGallery.FavoriteToggled += id =>
            {
                if (PresetFavoriteByIdRequested != null) PresetFavoriteByIdRequested(id);
                else if (PresetFavoriteToggleRequested != null) PresetFavoriteToggleRequested();
            };
            presetGallery.SaveCurrentRequested += delegate { Raise(PresetSaveCurrentRequested); };
            presetGallery.CreateNewRequested += delegate
            {
                string name = PromptNameDialog("Yeni tema", "Tema adını gir:", "Benim Temam");
                if (!string.IsNullOrWhiteSpace(name) && PresetCreateRequested != null) PresetCreateRequested(name);
            };
            presetGallery.DuplicateRequested += delegate
            {
                string name = PromptNameDialog("Temayı çoğalt", "Yeni kopya adı:", "Yeni Tema Kopyası");
                if (!string.IsNullOrWhiteSpace(name) && PresetDuplicateRequested != null) PresetDuplicateRequested(name);
            };
            presetGallery.RenameRequested += delegate
            {
                string name = PromptNameDialog("Yeniden adlandır", "Yeni tema adı:", "");
                if (!string.IsNullOrWhiteSpace(name) && PresetRenameRequested != null) PresetRenameRequested(name);
            };
            presetGallery.DeleteRequested += delegate { Raise(PresetDeleteRequested); };
            presetGallery.ExportRequested += delegate { Raise(PresetExportRequested); };
            presetGallery.ImportRequested += delegate { Raise(PresetImportRequested); };
            presetGallery.UndoRequested += delegate { Raise(PresetUndoRequested); };
            presetGallery.ResetDefaultsRequested += delegate { Raise(PresetResetDefaultsRequested); };

            stack.Children.Add(presetGallery);
        }

        void BuildSectionColorStudio(StackPanel stack, LightSettings lighting)
        {
            var modeRow = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
            stack.Children.Add(modeRow);
            string[,] cModes = new[,]
            {
                { "Albüm Oto", "AlbumAuto" },
                { "Özel", "Custom" },
                { "Hibrit", "Hybrid" },
                { "Tek Ton", "Monochrome" },
                { "Adaptif", "Adaptive" }
            };
            for (int i = 0; i < 5; i++)
            {
                string label = cModes[i, 0];
                string tag = cModes[i, 1];
                var btn = new Button { Tag = tag, FontSize = 11.5 };
                colorModeButtons.Add(btn);
                AddCompactButton(modeRow, btn, label, delegate
                {
                    if (refreshingUi) return;
                    PushColorUndo(lighting);
                    lighting.ColorMode = tag;
                    lighting.Album = tag == "AlbumAuto" || tag == "Adaptive";
                    HighlightModeGroup(colorModeButtons, tag);
                    RefreshColorStudioUi(lighting);
                    Raise(PaletteChanged);
                    Raise(LightingChanged);
                });
            }
            HighlightModeGroup(colorModeButtons, lighting.ColorMode);
            stack.Children.Add(colorModeExplainText);

            // Album cover + extracted swatches card
            var albumInner = new DockPanel();
            var coverThumbHost = new Border
            {
                Width = 40,
                Height = 40,
                CornerRadius = new CornerRadius(7),
                ClipToBounds = true,
                BorderBrush = Ink("#464354"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0)
            };
            var thumbGrid = new Grid();
            thumbGrid.Children.Add(albumCardFallback);
            thumbGrid.Children.Add(albumCardThumb);
            coverThumbHost.Child = thumbGrid;
            DockPanel.SetDock(coverThumbHost, Dock.Left);
            albumInner.Children.Add(coverThumbHost);

            var albumRight = new StackPanel();
            albumRight.Children.Add(Label("Albüm Kapağı Paleti (Tıkla → Seçili Durak)", 11.5, "#DCD5DE"));
            var albumSwatchesRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            for (int i = 0; i < 5; i++)
            {
                int slot = i;
                var sw = new Button
                {
                    Width = 24,
                    Height = 20,
                    Padding = new Thickness(0),
                    Margin = new Thickness(0, 0, 6, 0),
                    BorderBrush = Ink("#59566A")
                };
                sw.Click += delegate
                {
                    Color chosen = latestAlbumPalette.Roles[slot % latestAlbumPalette.Roles.Length];
                    PushColorUndo(lighting);
                    ApplyColorHex(selectedColorIndex, ColorScience.ToHex(chosen), lighting, true);
                };
                albumExtractedSwatches[i] = sw;
                albumSwatchesRow.Children.Add(sw);
            }
            albumRight.Children.Add(albumSwatchesRow);
            albumInner.Children.Add(albumRight);
            var albumCard = Card(albumInner, "#16151C", 8);
            albumCard.Margin = new Thickness(0, 0, 0, 10);
            stack.Children.Add(albumCard);

            // Live Gradient Strip Editor + Stop Management Toolbar
            var stripHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var stripLabel = Label("Canlı Gradyan Durakları (Seç / Sürükle)", 12.5, "#F2E8DF");
            stripLabel.FontWeight = FontWeights.SemiBold;
            stripHeader.Children.Add(stripLabel);
            stack.Children.Add(stripHeader);

            gradientStrip.SelectedStopChanged += idx =>
            {
                selectedColorIndex = idx;
                RefreshColorStudioUi(lighting);
            };
            gradientStrip.BeforeManualStopEdit += delegate
            {
                ColorScience.SnapshotAutoStopPositionsToManual(lighting);
            };
            gradientStrip.StopPositionChanged += (idx, pct) =>
            {
                ColorScience.SnapshotAutoStopPositionsToManual(lighting);
                SetColorPos(lighting, idx, pct);
                if (activeStopPosSlider != null && !refreshingUi && idx == selectedColorIndex)
                {
                    bool prev = refreshingUi;
                    refreshingUi = true;
                    activeStopPosSlider.Value = pct;
                    refreshingUi = prev;
                }
                Raise(PaletteChanged);
                Raise(LightingChanged);
            };
            stack.Children.Add(gradientStrip);

            var stopTools = new WrapPanel { Margin = new Thickness(0, 6, 0, 8) };
            stack.Children.Add(stopTools);
            AddCompactButton(stopTools, new Button { FontSize = 11 }, "+ Ekle", delegate
            {
                if (lighting.ColorCount >= 5) return;
                PushColorUndo(lighting);
                lighting.ColorCount++;
                lighting.TwoColors = lighting.ColorCount >= 2;
                selectedColorIndex = lighting.ColorCount - 1;
                RefreshColorStudioUi(lighting);
                Raise(PaletteChanged);
                Raise(LightingChanged);
            });
            AddCompactButton(stopTools, new Button { FontSize = 11 }, "− Kaldır", delegate
            {
                if (lighting.ColorCount <= 1) return;
                PushColorUndo(lighting);
                RemoveStopAt(lighting, selectedColorIndex);
                selectedColorIndex = Math.Min(selectedColorIndex, lighting.ColorCount - 1);
                RefreshColorStudioUi(lighting);
                Raise(PaletteChanged);
                Raise(LightingChanged);
            });
            AddCompactButton(stopTools, new Button { FontSize = 11 }, "◀ Sola", delegate { SwapColorSlots(lighting, selectedColorIndex, selectedColorIndex - 1); });
            AddCompactButton(stopTools, new Button { FontSize = 11 }, "Sağa ▶", delegate { SwapColorSlots(lighting, selectedColorIndex, selectedColorIndex + 1); });
            AddCompactButton(stopTools, new Button { FontSize = 11 }, "⇄ Ters Çevir", delegate { ReversePalette(lighting); });
            AddCompactButton(stopTools, new Button { FontSize = 11 }, "↶ Geri Al", delegate { UndoColorChange(lighting); });
            AddCompactButton(stopTools, new Button { FontSize = 11 }, "↺ Varsayılan", delegate { ResetPaletteDefaults(lighting); });

            // Count pills kept compact for quick 1..5 selection
            var countRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            countRow.Children.Add(new TextBlock { Text = "Durak sayısı: ", FontSize = 11.5, Foreground = Ink("#B4AEB9"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 4) });
            for (int c = 1; c <= 5; c++)
            {
                int val = c;
                var btn = new Button { Tag = val, FontSize = 11 };
                colorCountButtons.Add(btn);
                AddCompactButton(countRow, btn, val.ToString(CultureInfo.InvariantCulture), delegate
                {
                    if (refreshingUi) return;
                    PushColorUndo(lighting);
                    lighting.ColorCount = val;
                    lighting.TwoColors = val >= 2;
                    HighlightIntGroup(colorCountButtons, val);
                    RefreshColorStudioUi(lighting);
                    Raise(PaletteChanged);
                    Raise(LightingChanged);
                });
            }
            HighlightIntGroup(colorCountButtons, lighting.ColorCount);
            stack.Children.Add(countRow);

            // Active Single-Stop Editor Card
            var editorPanel = new StackPanel();
            var editorHeader = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            editorHeader.Children.Add(selectedStopBadge);
            editorHeader.Children.Add(selectedStopTitle);
            editorPanel.Children.Add(editorHeader);

            var wheelSplit = new Grid();
            wheelSplit.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            wheelSplit.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            colorWheel.Margin = new Thickness(0, 0, 12, 0);
            colorWheel.ColorChanged += col =>
            {
                if (refreshingUi) return;
                ApplyColorHex(selectedColorIndex, ColorScience.ToHex(col), lighting, true, false);
            };
            wheelSplit.Children.Add(colorWheel);

            var sideCol = new StackPanel();
            Grid.SetColumn(sideCol, 1);
            wheelSplit.Children.Add(sideCol);

            var hexLine = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            hexLine.Children.Add(activeHexBox);
            var copyHexBtn = new Button { Content = "Kopyala", FontSize = 11, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(6, 0, 0, 0) };
            copyHexBtn.Click += delegate
            {
                try { Clipboard.SetText(activeHexBox.Text ?? ""); } catch (System.Runtime.InteropServices.ExternalException) { }
            };
            hexLine.Children.Add(copyHexBtn);
            sideCol.Children.Add(hexLine);

            activeHexBox.LostFocus += delegate { CommitHexText(selectedColorIndex, activeHexBox.Text, lighting); };
            activeHexBox.KeyDown += delegate (object sender, System.Windows.Input.KeyEventArgs e)
            {
                if (e.Key == System.Windows.Input.Key.Enter) CommitHexText(selectedColorIndex, activeHexBox.Text, lighting);
            };

            activeLockCheck.Margin = new Thickness(0, 2, 0, 6);
            activeLockCheck.Click += delegate
            {
                if (refreshingUi) return;
                PushColorUndo(lighting);
                if (activeLockCheck.IsChecked == true) lighting.LockedColorMask |= (1 << selectedColorIndex);
                else lighting.LockedColorMask &= ~(1 << selectedColorIndex);
                RefreshColorStudioUi(lighting);
                Raise(PaletteChanged);
                Raise(LightingChanged);
            };
            sideCol.Children.Add(activeLockCheck);

            activeStopBriSlider = AddLightSlider(sideCol, "Renk parlaklığı", 15, 150, GetColorBri(lighting, selectedColorIndex), "%", v =>
            {
                SetColorBri(lighting, selectedColorIndex, v);
                Raise(PaletteChanged);
            });
            activeStopWeightSlider = AddLightSlider(sideCol, "Renk ağırlığı", 10, 100, GetColorWeight(lighting, selectedColorIndex), "%", v =>
            {
                SetColorWeight(lighting, selectedColorIndex, v);
                Raise(PaletteChanged);
            });
            activeStopPosSlider = AddLightSlider(sideCol, "Durak konumu", 0, 100, GetColorPos(lighting, selectedColorIndex), "%", v =>
            {
                ColorScience.SnapshotAutoStopPositionsToManual(lighting);
                SetColorPos(lighting, selectedColorIndex, v);
                gradientStrip.RefreshFromSettings(lighting, null);
                Raise(PaletteChanged);
            });

            editorPanel.Children.Add(wheelSplit);
            var editorCard = Card(editorPanel, "#16151C", 12);
            editorCard.Margin = new Thickness(0, 0, 0, 10);
            stack.Children.Add(editorCard);

            // Recent & Favorite Colors
            stack.Children.Add(Label("Son Kullanılan Renkler", 11.5, "#C8C1D1"));
            stack.Children.Add(recentColorsRow);

            var favHead = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
            var addFavBtn = new Button { Content = "+ ★ Favoriye ekle", FontSize = 11, Padding = new Thickness(8, 3, 8, 3) };
            DockPanel.SetDock(addFavBtn, Dock.Right);
            addFavBtn.Click += delegate
            {
                string hex = ColorScience.ToHex(GetColorSlot(lighting, selectedColorIndex));
                if (!lighting.FavoriteColors.Contains(hex))
                {
                    if (lighting.FavoriteColors.Count >= 16) lighting.FavoriteColors.RemoveAt(0);
                    lighting.FavoriteColors.Add(hex);
                    RefreshColorStudioUi(lighting);
                    Raise(LightingChanged);
                }
            };
            favHead.Children.Add(addFavBtn);
            favHead.Children.Add(Label("Favori Renkler", 11.5, "#C8C1D1"));
            stack.Children.Add(favHead);
            stack.Children.Add(favoriteColorsRow);

            // Global gradient controls
            AddCheck(stack, monochromeComp, "Tek tonlu albümde tamamlayıcı renk üret", lighting.MonochromeComplementary);
            monochromeComp.Click += delegate
            {
                if (refreshingUi) return;
                lighting.MonochromeComplementary = monochromeComp.IsChecked == true;
                Raise(PaletteChanged);
                Raise(LightingChanged);
            };
            tempSlider = AddLightSlider(stack, "Renk sıcaklığı (Soğuk ↔ Sıcak)", -100, 100, lighting.ColorTemperature, "", v => { lighting.ColorTemperature = v; });
            gradDirSlider = AddLightSlider(stack, "Gradyan yönü", 0, 360, lighting.GradientDirection, "°", v => { lighting.GradientDirection = v; });
            gradSmoothSlider = AddLightSlider(stack, "Gradyan geçiş yumuşaklığı", 5, 100, lighting.GradientSmoothness, "%", v =>
            {
                lighting.GradientSmoothness = v;
                gradientStrip.RefreshFromSettings(lighting, null);
            });

            RefreshColorStudioUi(lighting);
        }

        void BuildSectionAppearance(StackPanel stack, LightSettings lighting)
        {
            brightnessSlider = AddLightSlider(stack, "Genel parlaklık", 0, 100, lighting.Brightness, "%", v =>
            {
                lighting.Brightness = v;
                SyncSliderPair(quickBrightnessSlider, v);
            });
            thicknessSlider = AddLightSlider(stack, "Çekirdek kalınlığı (Core Thickness)", 1, 12, lighting.Thickness, " px", v =>
            {
                lighting.Thickness = v;
                SyncSliderPair(quickThicknessSlider, v);
                Raise(ShapeChanged);
            });
            coreIntSlider = AddLightSlider(stack, "Çekirdek yoğunluğu (Core Intensity)", 0, 150, lighting.CoreIntensity, "%", v => { lighting.CoreIntensity = v; });
            innerGlowSlider = AddLightSlider(stack, "İç parıltı (Inner Glow)", 0, 150, lighting.InnerGlow, "%", v => { lighting.InnerGlow = v; });
            outerGlowSlider = AddLightSlider(stack, "Dış parıltı (Outer Glow)", 0, 150, lighting.OuterGlow, "%", v => { lighting.OuterGlow = v; });
            diffusionSlider = AddLightSlider(stack, "Difüzyon yumuşak yayılım (Diffusion)", 15, 150, lighting.Diffusion, "%", v => { lighting.Diffusion = v; Raise(ShapeChanged); });
            widthSlider = AddLightSlider(stack, "Parıltı yarıçapı (Glow Radius)", 0, 100, lighting.Width, " px", v => { lighting.Width = v; Raise(ShapeChanged); });
            glowIntensitySlider = AddLightSlider(stack, "Genel glow yoğunluğu", 0, 150, lighting.GlowIntensity, "%", v =>
            {
                lighting.GlowIntensity = v;
                SyncSliderPair(quickGlowSlider, v);
            });
            softnessSlider = AddLightSlider(stack, "Yumuşaklık (Softness)", 5, 100, lighting.Softness, "%", v => { lighting.Softness = v; });
            saturationSlider = AddLightSlider(stack, "Renk doygunluğu (Color Saturation)", 0, 180, lighting.Saturation, "%", v => { lighting.Saturation = v; });
            cornerRadiusSlider = AddLightSlider(stack, "Köşe yarıçapı", 0, 48, lighting.CornerRadius, " px", v => { lighting.CornerRadius = v; });
            bleedSlider = AddLightSlider(stack, "Ortam taşması (Ambient Bleed)", 0, 100, lighting.AmbientBleed, "%", v => { lighting.AmbientBleed = v; });
        }

        void BuildSectionMotion(StackPanel stack, LightSettings lighting)
        {
            animSpeedSlider = AddLightSlider(stack, "Animasyon hızı", 10, 250, lighting.AnimationSpeed, "%", v => { lighting.AnimationSpeed = v; });

            stack.Children.Add(Label("Akış yönü", 13, "#DCD5DE"));
            var dirRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 6) };
            stack.Children.Add(dirRow);
            var cwBtn = new Button { Tag = 1, FontSize = 12 };
            var ccwBtn = new Button { Tag = -1, FontSize = 12 };
            flowDirButtons.Add(cwBtn);
            flowDirButtons.Add(ccwBtn);
            AddCompactButton(dirRow, cwBtn, "Saat yönü", delegate { if (!refreshingUi) { lighting.FlowDirection = 1; HighlightIntGroup(flowDirButtons, 1); Raise(LightingChanged); } });
            AddCompactButton(dirRow, ccwBtn, "Ters yön", delegate { if (!refreshingUi) { lighting.FlowDirection = -1; HighlightIntGroup(flowDirButtons, -1); Raise(LightingChanged); } });
            HighlightIntGroup(flowDirButtons, lighting.FlowDirection);

            waveWidthSlider = AddLightSlider(stack, "Dalga genişliği", 20, 200, lighting.WaveWidth, "%", v => { lighting.WaveWidth = v; });
            motionIntensitySlider = AddLightSlider(stack, "Hareket şiddeti", 0, 150, lighting.MotionIntensity, "%", v => { lighting.MotionIntensity = v; });
            transitionMsSlider = AddLightSlider(stack, "Şarkı renk geçiş süresi", 200, 3000, lighting.TransitionDurationMs, " ms", v => { lighting.TransitionDurationMs = (int)Math.Round(v); });

            bassOriginPanel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            bassOriginPanel.Children.Add(Label("Bass çıkış noktası (Bass Pulse)", 13, "#DCD5DE"));
            var originRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
            bassOriginPanel.Children.Add(originRow);
            string[,] origins = new[,] { { "Alt orta", "BottomCenter" }, { "Alt köşeler", "BottomCorners" }, { "Karşılıklı", "OppositeEdges" }, { "Tüm çevre", "FullPerimeter" } };
            for (int i = 0; i < 4; i++)
            {
                string tag = origins[i, 1];
                var btn = new Button { Tag = tag, FontSize = 12 };
                bassOriginButtons.Add(btn);
                AddCompactButton(originRow, btn, origins[i, 0], delegate { if (!refreshingUi) { lighting.BassOrigin = tag; HighlightModeGroup(bassOriginButtons, tag); Raise(LightingChanged); } });
            }
            HighlightModeGroup(bassOriginButtons, lighting.BassOrigin);
            bassSpreadSlider = AddLightSlider(bassOriginPanel, "Bass dalga yayılım hızı", 30, 220, lighting.BassSpreadSpeed, "%", v => { lighting.BassSpreadSpeed = v; });
            stack.Children.Add(bassOriginPanel);

            spectrumLayoutPanel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            spectrumLayoutPanel.Children.Add(Label("Spectrum dağılımı (Spectrum)", 13, "#DCD5DE"));
            var specRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
            spectrumLayoutPanel.Children.Add(specRow);
            string[,] specs = new[,] { { "Dengeli", "Balanced" }, { "Aynalı", "Mirrored" }, { "Dairesel", "Circular" }, { "Alttan yukarı", "BottomUp" } };
            for (int i = 0; i < 4; i++)
            {
                string tag = specs[i, 1];
                var btn = new Button { Tag = tag, FontSize = 12 };
                spectrumLayoutButtons.Add(btn);
                AddCompactButton(specRow, btn, specs[i, 0], delegate { if (!refreshingUi) { lighting.SpectrumLayout = tag; HighlightModeGroup(spectrumLayoutButtons, tag); Raise(LightingChanged); } });
            }
            HighlightModeGroup(spectrumLayoutButtons, lighting.SpectrumLayout);
            stack.Children.Add(spectrumLayoutPanel);

            breathingCyclePanel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            breathingSlider = AddLightSlider(breathingCyclePanel, "Nefes döngüsü (Breathing)", 3, 12, lighting.BreathingCycleSec, " sn", v => { lighting.BreathingCycleSec = v; });
            stack.Children.Add(breathingCyclePanel);

            ambientModePanel = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            AddCheck(ambientModePanel, ambientReactive, "Ambient modda müziğe hafif tepki ver", lighting.AmbientAudioReactive);
            ambientReactive.Click += delegate { if (!refreshingUi) { lighting.AmbientAudioReactive = ambientReactive.IsChecked == true; Raise(LightingChanged); } };
            stack.Children.Add(ambientModePanel);

            AddCheck(stack, reducedMotionLighting, "Hareketi azalt (Reduced Motion)", lighting.ReducedMotion);
            reducedMotionLighting.Click += delegate
            {
                if (refreshingUi) return;
                bool enabled = reducedMotionLighting.IsChecked == true;
                lighting.ReducedMotion = enabled;
                reducedMotion.IsChecked = enabled;
                if (enabled) FinishCoverMotion();
                if (ReducedMotionToggled != null) ReducedMotionToggled(enabled);
                Raise(LightingChanged);
            };
        }

        void BuildSectionMusic(StackPanel stack, LightSettings lighting)
        {
            sensitivitySlider = AddLightSlider(stack, "Genel vuruş hassasiyeti", 0, 100, lighting.Sensitivity, "%", v =>
            {
                lighting.Sensitivity = v;
                SyncSliderPair(quickSensSlider, v);
            });
            bassSensSlider = AddLightSlider(stack, "Bas tepkisi", 0, 200, lighting.BassSensitivity, "%", v => { lighting.BassSensitivity = v; });
            midSensSlider = AddLightSlider(stack, "Mid tepkisi", 0, 200, lighting.MidSensitivity, "%", v => { lighting.MidSensitivity = v; });
            trebleSensSlider = AddLightSlider(stack, "Tiz tepkisi", 0, 200, lighting.TrebleSensitivity, "%", v => { lighting.TrebleSensitivity = v; });
            beatStrengthSlider = AddLightSlider(stack, "Beat (vuruş) vurgusu", 0, 150, lighting.BeatStrength, "%", v => { lighting.BeatStrength = v; });
            attackSlider = AddLightSlider(stack, "Attack (tepki hızı)", 10, 150, lighting.AttackMs, " ms", v => { lighting.AttackMs = v; });
            releaseSlider = AddLightSlider(stack, "Release (sönme süresi)", 80, 600, lighting.ReleaseMs, " ms", v => { lighting.ReleaseMs = v; });

            AddCheck(stack, beatPrediction, "Ritim tahmini kullan (Beat Prediction)", lighting.BeatPredictionEnabled);
            beatPrediction.Click += delegate { if (!refreshingUi) { lighting.BeatPredictionEnabled = beatPrediction.IsChecked == true; Raise(LightingChanged); } };

            lightOffsetSlider = AddLightSlider(stack, "Işık senkron kalibrasyonu", -500, 500, lighting.LightingOffsetMs, " ms", v => { lighting.LightingOffsetMs = (int)Math.Round(v); });
            var offsetNote = Label("Bluetooth/ses çıkış gecikmesi için (+ değeri ışığı geciktirir). Söz senkronundan bağımsızdır.", 12, "#9F98A8");
            offsetNote.Margin = new Thickness(0, 2, 0, 0);
            stack.Children.Add(offsetNote);
        }

        void BuildSectionDisplays(StackPanel stack, LightSettings lighting)
        {
            stack.Children.Add(Label("Masaüstü kenar ışığı ekranı", 13, "#DCD5DE"));
            displayPicker.Margin = new Thickness(0, 4, 0, 8);
            stack.Children.Add(displayPicker);

            stack.Children.Add(Label("Tam ekran sahne / söz ekranı", 13, "#DCD5DE"));
            stageDisplayPicker.Margin = new Thickness(0, 4, 0, 10);
            stack.Children.Add(stageDisplayPicker);

            displayPicker.SelectionChanged += delegate
            {
                if (refreshingDisplays || refreshingUi || displayPicker.SelectedItem == null) return;
                lighting.Display = (string)((ComboBoxItem)displayPicker.SelectedItem).Tag;
                SelectTag(quickDisplayPicker, lighting.Display);
                if (DisplaySelectionChanged != null) DisplaySelectionChanged(lighting.Display);
                Raise(LightingChanged);
            };
            stageDisplayPicker.SelectionChanged += delegate
            {
                if (refreshingDisplays || refreshingUi || stageDisplayPicker.SelectedItem == null) return;
                lighting.StageDisplay = (string)((ComboBoxItem)stageDisplayPicker.SelectedItem).Tag;
                if (StageDisplaySelectionChanged != null) StageDisplaySelectionChanged(lighting.StageDisplay);
                Raise(LightingChanged);
            };

            stack.Children.Add(Label("Aktif ekran kenarları", 13, "#DCD5DE"));
            var edgeCheckRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
            stack.Children.Add(edgeCheckRow);
            AddInlineCheck(edgeCheckRow, edgeTop, "Üst", lighting.EdgeTopEnabled, v => { lighting.EdgeTopEnabled = v; Raise(LightingChanged); });
            AddInlineCheck(edgeCheckRow, edgeBottom, "Alt", lighting.EdgeBottomEnabled, v => { lighting.EdgeBottomEnabled = v; Raise(LightingChanged); });
            AddInlineCheck(edgeCheckRow, edgeLeft, "Sol", lighting.EdgeLeftEnabled, v => { lighting.EdgeLeftEnabled = v; Raise(LightingChanged); });
            AddInlineCheck(edgeCheckRow, edgeRight, "Sağ", lighting.EdgeRightEnabled, v => { lighting.EdgeRightEnabled = v; Raise(LightingChanged); });

            edgeTopSlider = AddLightSlider(stack, "Üst kenar yoğunluğu", 0, 100, lighting.EdgeTopIntensity, "%", v => { lighting.EdgeTopIntensity = v; });
            edgeBottomSlider = AddLightSlider(stack, "Alt kenar yoğunluğu", 0, 100, lighting.EdgeBottomIntensity, "%", v => { lighting.EdgeBottomIntensity = v; });
            edgeLeftSlider = AddLightSlider(stack, "Sol kenar yoğunluğu", 0, 100, lighting.EdgeLeftIntensity, "%", v => { lighting.EdgeLeftIntensity = v; });
            edgeRightSlider = AddLightSlider(stack, "Sağ kenar yoğunluğu", 0, 100, lighting.EdgeRightIntensity, "%", v => { lighting.EdgeRightIntensity = v; });

            AddCheck(stack, perMonitorCheck, "Her monitör için bağımsız profil kullan", lighting.PerMonitorProfilesEnabled);
            perMonitorCheck.Click += delegate
            {
                if (refreshingUi) return;
                lighting.PerMonitorProfilesEnabled = perMonitorCheck.IsChecked == true;
                UpdateModeContextVisibility(lighting);
                LoadSelectedMonitorProfileToUi();
                Raise(MonitorProfilesChanged);
                Raise(LightingChanged);
            };

            perMonitorPanel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            stack.Children.Add(perMonitorPanel);
            perMonitorPanel.Children.Add(Label("Düzenlenen monitör", 13, "#DCD5DE"));
            monitorPicker.Margin = new Thickness(0, 4, 0, 6);
            monitorPicker.SelectionChanged += delegate { if (!refreshingDisplays) LoadSelectedMonitorProfileToUi(); };
            perMonitorPanel.Children.Add(monitorPicker);

            AddCheck(perMonitorPanel, monitorEnabledCheck, "Bu monitörde aydınlatma açık", true);
            AddCheck(perMonitorPanel, monitorUseGlobalCheck, "Genel ayarları kullan", true);
            monitorEnabledCheck.Click += delegate { SaveMonitorProfileFromUi(); };
            monitorUseGlobalCheck.Click += delegate { SaveMonitorProfileFromUi(); };

            perMonitorCustomPanel = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            perMonitorPanel.Children.Add(perMonitorCustomPanel);
            perMonitorCustomPanel.Children.Add(Label("Monitör modu", 12, "#DCD5DE"));
            for (int i = 0; i < LightingEngine.AllModes.Length; i++)
                monitorModePicker.Items.Add(new ComboBoxItem { Content = LightingEngine.AllModes[i], Tag = LightingEngine.AllModes[i] });
            monitorModePicker.Margin = new Thickness(0, 4, 0, 6);
            monitorModePicker.SelectionChanged += delegate { SaveMonitorProfileFromUi(); };
            perMonitorCustomPanel.Children.Add(monitorModePicker);
            monitorBriSlider = AddLightSlider(perMonitorCustomPanel, "Monitör parlaklığı", 0, 100, 80, "%", v => { SaveMonitorProfileFromUi(); });

            RefreshDisplays(lighting.Display, lighting.StageDisplay);
        }

        void LoadSelectedMonitorProfileToUi()
        {
            if (boundSettings == null || monitorPicker.SelectedItem == null) return;
            string dev = (string)((ComboBoxItem)monitorPicker.SelectedItem).Tag;
            var prof = DisplaysManager.FindOrCreateProfile(boundSettings, dev);
            if (prof == null) return;

            bool prev = refreshingUi;
            refreshingUi = true;
            try
            {
                monitorEnabledCheck.IsChecked = prof.Enabled;
                monitorUseGlobalCheck.IsChecked = prof.UseGlobalSettings;
                SelectTag(monitorModePicker, prof.Mode);
                if (monitorBriSlider != null) monitorBriSlider.Value = prof.Brightness;
                if (perMonitorCustomPanel != null)
                    perMonitorCustomPanel.Visibility = (!prof.UseGlobalSettings && prof.Enabled) ? Visibility.Visible : Visibility.Collapsed;
            }
            finally { refreshingUi = prev; }
        }

        void SaveMonitorProfileFromUi()
        {
            if (refreshingUi || refreshingDisplays || boundSettings == null || monitorPicker.SelectedItem == null) return;
            string dev = (string)((ComboBoxItem)monitorPicker.SelectedItem).Tag;
            var prof = DisplaysManager.FindOrCreateProfile(boundSettings, dev);
            if (prof == null) return;

            prof.Enabled = monitorEnabledCheck.IsChecked == true;
            prof.UseGlobalSettings = monitorUseGlobalCheck.IsChecked == true;
            if (monitorModePicker.SelectedItem is ComboBoxItem)
                prof.Mode = (string)((ComboBoxItem)monitorModePicker.SelectedItem).Tag;
            if (monitorBriSlider != null) prof.Brightness = monitorBriSlider.Value;

            if (perMonitorCustomPanel != null)
                perMonitorCustomPanel.Visibility = (!prof.UseGlobalSettings && prof.Enabled) ? Visibility.Visible : Visibility.Collapsed;

            Raise(MonitorProfilesChanged);
            Raise(LightingChanged);
        }

        void BuildSectionPerformance(StackPanel stack, LightSettings lighting)
        {
            stack.Children.Add(Label("Görsel kalite profili", 14, "#F2E8DF"));
            var qRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
            stack.Children.Add(qRow);
            string[] tiers = new[] { "Auto", "Eco", "Performance", "Balanced", "High", "Ultra" };
            for (int i = 0; i < tiers.Length; i++)
            {
                string tier = tiers[i];
                var btn = new Button { Tag = tier, FontSize = 12 };
                qualityButtons.Add(btn);
                AddCompactButton(qRow, btn, tier, delegate
                {
                    if (refreshingUi) return;
                    lighting.QualityTier = tier;
                    HighlightModeGroup(qualityButtons, tier);
                    Raise(QualityOrPerformanceChanged);
                    Raise(LightingChanged);
                });
            }
            HighlightModeGroup(qualityButtons, lighting.QualityTier);

            effectiveQualityText.FontSize = 12;
            effectiveQualityText.Foreground = Ink("#A9A2B0");
            effectiveQualityText.Margin = new Thickness(0, 0, 0, 10);
            effectiveQualityText.Text = "Etkin kalite: " + lighting.QualityTier;
            stack.Children.Add(effectiveQualityText);
            panoramaStatsText.Foreground = Ink("#92ECCD");
            stack.Children.Add(panoramaStatsText);

            stack.Children.Add(Label("Kare hızı hedefi (FPS limiti)", 13, "#DCD5DE"));
            var fRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 10) };
            stack.Children.Add(fRow);
            int[] fpsOpts = new[] { 30, 60, 90, 120, 144 };
            for (int i = 0; i < fpsOpts.Length; i++)
            {
                int fpsVal = fpsOpts[i];
                var btn = new Button { Tag = fpsVal, FontSize = 12 };
                fpsButtons.Add(btn);
                AddCompactButton(fRow, btn, fpsVal + " FPS", delegate
                {
                    if (refreshingUi) return;
                    lighting.FpsLimit = fpsVal;
                    HighlightIntGroup(fpsButtons, fpsVal);
                    Raise(QualityOrPerformanceChanged);
                    Raise(LightingChanged);
                });
            }
            HighlightIntGroup(fpsButtons, lighting.FpsLimit);
            var softwareRim = new CheckBox();
            AddCheck(stack, softwareRim, "Panorama ışıklarında yazılım çizimini kullan", lighting.PanoramaSoftwareRim);
            softwareRim.ToolTip = "Normalde AHENK uygun ekran kartlarında WPF hızlandırmasını kullanır. Görüntü sorunu yaşarsan bu seçeneği aç.";
            softwareRim.Click += delegate {
                if (refreshingUi || boundSettings == null) return;
                boundSettings.PanoramaSoftwareRim = softwareRim.IsChecked == true;
                Raise(QualityOrPerformanceChanged);
                Raise(LightingChanged);
            };

            stack.Children.Add(Label("Müzik duraklatılınca ışık davranışı", 13, "#DCD5DE"));
            var pRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
            stack.Children.Add(pRow);
            string[,] pBehs = new[,] { { "Yumuşakça söndür", "FadeOff" }, { "Kısık sabit bırak", "DimStatic" }, { "Hafif atmosfer", "AmbientIdle" } };
            for (int i = 0; i < 3; i++)
            {
                string tag = pBehs[i, 1];
                var btn = new Button { Tag = tag, FontSize = 12 };
                pausedBehButtons.Add(btn);
                AddCompactButton(pRow, btn, pBehs[i, 0], delegate
                {
                    if (refreshingUi) return;
                    lighting.PausedLightBehavior = tag;
                    HighlightModeGroup(pausedBehButtons, tag);
                    Raise(LightingChanged);
                });
            }
            HighlightModeGroup(pausedBehButtons, lighting.PausedLightBehavior);
        }

        void BuildLyricsPanel(StackPanel wordOptionsRoot, LightSettings lighting)
        {
            // 1. Live Lyrics Studio Preview + Separate Preview vs Apply Header
            var titleBar = new DockPanel { Margin = new Thickness(0,0,0,10) };
            previewStatusBadge.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(previewStatusBadge, Dock.Right);
            titleBar.Children.Add(previewStatusBadge);
            titleBar.Children.Add(previewTitle);
            wordOptionsRoot.Children.Add(titleBar);
            restorePreview.Click += delegate { SetPreviewedStyle(appliedStyleId); };
            UpdatePreviewHeaderState();

            var previewBox = new Border
            {
                Height = 224,
                Margin = new Thickness(0, 2, 0, 8),
                Background = Ink("#09090F"),
                BorderBrush = Ink("#3A3746"),
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(12),
                ClipToBounds = true,
                Child = stylePreview
            };
            wordOptionsRoot.Children.Add(previewBox);

            var previewActions = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            applyPreviewStyleBtn.Click += delegate
            {
                SetActiveStyle(previewedStyleId);
                if (LyricStyleChanged != null) LyricStyleChanged(previewedStyleId);
            };
            goldenConstellationBtn.Background = Ink("#3A2918");
            goldenConstellationBtn.Foreground = Ink("#F6CB76");
            goldenConstellationBtn.Click += delegate { Raise(GoldenConstellationRequested); };
            previewActions.Children.Add(applyPreviewStyleBtn);
            previewActions.Children.Add(restorePreview);
            previewActions.Children.Add(goldenConstellationBtn);
            wordOptionsRoot.Children.Add(previewActions);

            // 2. 12 Visual Cards Style Gallery
            lyricStyleGallery.PreviewStyleSelected += style => { SetPreviewedStyle(style); };
            lyricStyleGallery.ApplyStyleRequested += style =>
            {
                SetActiveStyle(style);
                if (LyricStyleChanged != null) LyricStyleChanged(style);
            };
            lyricStyleGallery.FavoriteToggled += style =>
            {
                string key = LyricFrameContext.StyleKey(style);
                if (lighting.FavoriteLyricStyles == null) lighting.FavoriteLyricStyles = new List<string>();
                if (lighting.FavoriteLyricStyles.Contains(key)) lighting.FavoriteLyricStyles.Remove(key);
                else lighting.FavoriteLyricStyles.Add(key);
                UpdatePreviewHeaderState();
                Raise(LightingChanged);
            };
            // Independent scrollable gallery keeps the live previewBox sticky & visible when selecting lower cards (e.g. Code Flow).
            var galleryScroll = new ScrollViewer
            {
                MaxHeight = 320,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 6, 0),
                Margin = new Thickness(0, 0, 0, 8),
                Content = lyricStyleGallery
            };
            wordOptionsRoot.Children.Add(galleryScroll);

            // 3. Context-Aware Style Options
            constellationThemePanel = new StackPanel { Margin = new Thickness(0, 6, 0, 4) };
            constellationThemePanel.Children.Add(Label("Constellation Teması", 12.5, "#DCD5DE"));
            constellationThemePicker.Items.Add(new ComboBoxItem { Content = "Albüm Renkleri (Album Constellation)", Tag = "AlbumConstellation" });
            constellationThemePicker.Items.Add(new ComboBoxItem { Content = "Altın Gece (Golden Night · Instagram Ref)", Tag = "GoldenNight" });
            constellationThemePicker.Items.Add(new ComboBoxItem { Content = "Minimal Monokrom Yıldızlar", Tag = "MonochromeStars" });
            SelectTag(constellationThemePicker, lighting.ConstellationTheme);
            constellationThemePicker.SelectionChanged += delegate
            {
                if (refreshingUi || constellationThemePicker.SelectedItem == null) return;
                lighting.ConstellationTheme = (string)((ComboBoxItem)constellationThemePicker.SelectedItem).Tag;
                Raise(LightingChanged);
            };
            constellationThemePanel.Children.Add(constellationThemePicker);
            constStarDensitySlider = AddLightSlider(constellationThemePanel, "Yıldız yoğunluğu", 0, 150, lighting.ConstellationStarDensity, "%", v => { lighting.ConstellationStarDensity = v; });
            constStarBrightSlider = AddLightSlider(constellationThemePanel, "Yıldız parlaklığı", 0, 150, lighting.ConstellationStarBrightness, "%", v => { lighting.ConstellationStarBrightness = v; });
            constConnOpSlider = AddLightSlider(constellationThemePanel, "Bağlantı çizgisi opaklığı", 0, 150, lighting.ConstellationConnectionOpacity, "%", v => { lighting.ConstellationConnectionOpacity = v; });
            constConnThickSlider = AddLightSlider(constellationThemePanel, "Bağlantı çizgisi kalınlığı", 40, 200, lighting.ConstellationConnectionThickness, "%", v => { lighting.ConstellationConnectionThickness = v; });
            constNodeGlowSlider = AddLightSlider(constellationThemePanel, "Yıldız düğüm parıltısı", 0, 150, lighting.ConstellationNodeGlow, "%", v => { lighting.ConstellationNodeGlow = v; });
            AddCheck(constellationThemePanel, constCameraTrackCheck, "Yıldız düğümlerinde akıcı kamera takibi", lighting.ConstellationCameraTracking);
            constCameraTrackCheck.Click += delegate { if (!refreshingUi) { lighting.ConstellationCameraTracking = constCameraTrackCheck.IsChecked == true; Raise(LightingChanged); } };
            wordOptionsRoot.Children.Add(constellationThemePanel);

            cinematicLayoutPanel = new StackPanel { Margin = new Thickness(0, 6, 0, 4) };
            cinematicLayoutPanel.Children.Add(Label("Cinematic Düzen Modu", 12.5, "#DCD5DE"));
            cinematicLayoutPicker.Items.Add(new ComboBoxItem { Content = "Ortalı (Centered)", Tag = "Centered" });
            cinematicLayoutPicker.Items.Add(new ComboBoxItem { Content = "Sola Hizalı (Left Aligned)", Tag = "LeftAligned" });
            cinematicLayoutPicker.Items.Add(new ComboBoxItem { Content = "Albüm + Sözler (Split View)", Tag = "AlbumSplit" });
            cinematicLayoutPicker.Items.Add(new ComboBoxItem { Content = "Minimal Karaoke", Tag = "MinimalKaraoke" });
            SelectTag(cinematicLayoutPicker, lighting.CinematicLayout);
            cinematicLayoutPicker.SelectionChanged += delegate
            {
                if (refreshingUi || cinematicLayoutPicker.SelectedItem == null) return;
                lighting.CinematicLayout = (string)((ComboBoxItem)cinematicLayoutPicker.SelectedItem).Tag;
                Raise(LightingChanged);
            };
            cinematicLayoutPanel.Children.Add(cinematicLayoutPicker);
            wordOptionsRoot.Children.Add(cinematicLayoutPanel);

            dialogueOptionsPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };
            AddCheck(dialogueOptionsPanel, dialogueLightCheck, "Dialogue açık renk kart görünümü", lighting.DialogueLightTheme);
            dialogueLightCheck.Click += delegate { if (!refreshingUi) { lighting.DialogueLightTheme = dialogueLightCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(dialogueOptionsPanel, dialogueAltSidesCheck, "Kartları sağ/sol dönüşümlü yerleştir", lighting.DialogueAlternatingSides);
            dialogueAltSidesCheck.Click += delegate { if (!refreshingUi) { lighting.DialogueAlternatingSides = dialogueAltSidesCheck.IsChecked == true; Raise(LightingChanged); } };
            wordOptionsRoot.Children.Add(dialogueOptionsPanel);

            // 4. Desktop Lyrics & Choreography Toggles
            var desktopHdr = Label("Masaüstü Sözleri ve Aydınlatma Uyumu", 13.5, "#F2E8DF");
            desktopHdr.FontWeight = FontWeights.SemiBold;
            desktopHdr.Margin = new Thickness(0, 10, 0, 2);
            wordOptionsRoot.Children.Add(desktopHdr);

            AddCheck(wordOptionsRoot, captions, "Masaüstünde sözleri göster", lighting.WordsEnabled);
            captions.Click += delegate { if (!refreshingUi) { lighting.WordsEnabled = captions.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(wordOptionsRoot, desktopUseActiveStyle, "Masaüstünde aktif stili kullan (kapalıysa Minimal)", lighting.DesktopLyricsUseActiveStyle);
            desktopUseActiveStyle.Click += delegate { if (!refreshingUi) { lighting.DesktopLyricsUseActiveStyle = desktopUseActiveStyle.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(wordOptionsRoot, desktopShowPlate, "Minimal/masaüstü sözlerin arkasında yarı saydam plaka göster", lighting.DesktopLyricsShowPlate);
            desktopShowPlate.Click += delegate { if (!refreshingUi) { lighting.DesktopLyricsShowPlate = desktopShowPlate.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(wordOptionsRoot, lightingFollowsLyrics, "Kenar ışığı aktif sözlerle uyumlu tepki versin (yumuşak)", lighting.LightingFollowsLyrics);
            lightingFollowsLyrics.Click += delegate { if (!refreshingUi) { lighting.LightingFollowsLyrics = lightingFollowsLyrics.IsChecked == true; Raise(LightingChanged); } };

            var posRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
            desktopPosPicker.Width = 175;
            desktopPosPicker.Items.Add(new ComboBoxItem { Content = "Üst Orta", Tag = "TopCenter" });
            desktopPosPicker.Items.Add(new ComboBoxItem { Content = "Ekran Merkezi", Tag = "Center" });
            desktopPosPicker.Items.Add(new ComboBoxItem { Content = "Alt Orta", Tag = "BottomCenter" });
            desktopPosPicker.Items.Add(new ComboBoxItem { Content = "Alt Sol", Tag = "BottomLeft" });
            desktopPosPicker.Items.Add(new ComboBoxItem { Content = "Alt Sağ", Tag = "BottomRight" });
            desktopPosPicker.Items.Add(new ComboBoxItem { Content = "Özel Konum (Sürükle)", Tag = "Custom" });
            SelectTag(desktopPosPicker, lighting.DesktopLyricsPosition);
            desktopPosPicker.SelectionChanged += delegate
            {
                if (refreshingUi || desktopPosPicker.SelectedItem == null) return;
                lighting.DesktopLyricsPosition = (string)((ComboBoxItem)desktopPosPicker.SelectedItem).Tag;
                Raise(LightingChanged);
            };
            desktopEditPosBtn.Click += delegate
            {
                desktopEditModeActive = !desktopEditModeActive;
                desktopEditPosBtn.Content = desktopEditModeActive ? "Konumu kaydet (Tamamla)" : "Masaüstü konumunu taşı";
                desktopEditPosBtn.Background = Ink(desktopEditModeActive ? "#1E4643" : "#2E2C36");
                if (DesktopLyricsEditModeToggled != null) DesktopLyricsEditModeToggled(desktopEditModeActive);
            };
            posRow.Children.Add(desktopPosPicker);
            posRow.Children.Add(desktopEditPosBtn);
            wordOptionsRoot.Children.Add(posRow);

            // 5. Playback, Estimation & Motion Controls
            AddCheck(wordOptionsRoot, online, "Sözleri LRCLIB’de otomatik ara", lighting.OnlineLyricsEnabled);
            online.ToolTip = "Arama için sanatçı, parça, albüm ve süre LRCLIB'e gönderilir.";
            online.Checked += delegate { if (!refreshingUi) { lighting.OnlineLyricsEnabled = true; if (OnlineLyricsToggled != null) OnlineLyricsToggled(true); Raise(LightingChanged); } };
            online.Unchecked += delegate { if (!refreshingUi) { lighting.OnlineLyricsEnabled = false; if (OnlineLyricsToggled != null) OnlineLyricsToggled(false); Raise(LightingChanged); } };

            var spotifyFlow = new CheckBox();
            AddCheck(wordOptionsRoot, spotifyFlow, "Spotify · Kelime akışı (satır zamanlı sözlerde tahmini)", lighting.SpotifyWordFlow);
            spotifyFlow.ToolTip = "Gerçek kelime zamanları varsa her zaman kullanılır. Tahmin, vokal analizi yapmaz.";
            spotifyFlow.Click += delegate
            {
                if (refreshingUi) return;
                lighting.SpotifyWordFlow = spotifyFlow.IsChecked == true;
                if (ExperimentalWordEstimateToggled != null) ExperimentalWordEstimateToggled(lighting.SpotifyWordFlow);
                Raise(LightingChanged);
            };
            AddCheck(wordOptionsRoot, experimentalEstimate, "Yerel dosyalarda tahmini kelime akışı", lighting.ExperimentalWordEstimate);
            experimentalEstimate.Click += delegate
            {
                if (refreshingUi) return;
                lighting.ExperimentalWordEstimate = experimentalEstimate.IsChecked == true;
                if (ExperimentalWordEstimateToggled != null) ExperimentalWordEstimateToggled(lighting.ExperimentalWordEstimate);
                Raise(LightingChanged);
            };

            AddCheck(wordOptionsRoot, reducedMotion, "Hareketi azalt (Reduced Motion)", lighting.ReducedMotion);
            reducedMotion.Click += delegate
            {
                if (refreshingUi) return;
                bool enabled = reducedMotion.IsChecked == true;
                lighting.ReducedMotion = enabled;
                reducedMotionLighting.IsChecked = enabled;
                if (enabled) FinishCoverMotion();
                if (ReducedMotionToggled != null) ReducedMotionToggled(enabled);
                Raise(LightingChanged);
            };

            AddCheck(wordOptionsRoot, lyricsReactive, "Sözleri müziğe duyarlı hareketlendir", lighting.LyricsAudioReactive);
            lyricsReactive.Click += delegate
            {
                if (refreshingUi) return;
                bool enabled = lyricsReactive.IsChecked == true;
                lighting.LyricsAudioReactive = enabled;
                if (lyricsMotionSlider != null) lyricsMotionSlider.IsEnabled = enabled;
                if (LyricsAudioReactiveToggled != null) LyricsAudioReactiveToggled(enabled);
                Raise(LightingChanged);
            };

            // 6. Basic vs Expandable Advanced Typography & Motion Studio
            lyricsSizeSlider = AddLightSlider(wordOptionsRoot, "Yazı boyutu", 16, 64, lighting.LyricSize, " px", v => { lighting.LyricSize = v; Raise(ShapeChanged); });
            AddCheck(wordOptionsRoot, showStageMetaCheck, "Tam ekranda parça adı ve zaman göstergesini göster", lighting.ShowStageMetadata);
            showStageMetaCheck.Click += delegate { if (!refreshingUi) { lighting.ShowStageMetadata = showStageMetaCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(wordOptionsRoot, minimalNextLineCheck, "Minimal stilinde yaklaşan ikinci satırı göster", lighting.MinimalShowNextLine);
            minimalNextLineCheck.Click += delegate { if (!refreshingUi) { lighting.MinimalShowNextLine = minimalNextLineCheck.IsChecked == true; Raise(LightingChanged); } };

            advancedLyricsToggle.HorizontalAlignment = HorizontalAlignment.Left;
            advancedLyricsToggle.Padding = new Thickness(10, 5, 10, 5);
            advancedLyricsToggle.Click += delegate
            {
                bool open = advancedLyricsPanel.Visibility != Visibility.Visible;
                advancedLyricsPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                advancedLyricsToggle.Content = open ? "Gelişmiş Tipografi, Hareket & Yıldız Ayarları ▴" : "Gelişmiş Tipografi, Hareket & Yıldız Ayarları ▾";
            };
            wordOptionsRoot.Children.Add(advancedLyricsToggle);
            wordOptionsRoot.Children.Add(advancedLyricsPanel);

            var typoHdr = Label("Gelişmiş Tipografi, Renk ve Hareket", 13.5, "#F2E8DF");
            typoHdr.FontWeight = FontWeights.SemiBold;
            typoHdr.Margin = new Thickness(0, 6, 0, 4);
            advancedLyricsPanel.Children.Add(typoHdr);

            var fontPresets = LyricTypographyEngine.GetVerifiedPresets();
            for (int i = 0; i < fontPresets.Count; i++)
                lyricFontPicker.Items.Add(new ComboBoxItem { Content = fontPresets[i].DisplayName, Tag = fontPresets[i].ResolvedFamily });
            SelectTag(lyricFontPicker, lighting.LyricFontFamily);
            lyricFontPicker.Margin = new Thickness(0, 2, 0, 6);
            lyricFontPicker.SelectionChanged += delegate
            {
                if (refreshingUi || lyricFontPicker.SelectedItem == null) return;
                lighting.LyricFontFamily = (string)((ComboBoxItem)lyricFontPicker.SelectedItem).Tag;
                Raise(LightingChanged);
            };
            advancedLyricsPanel.Children.Add(lyricFontPicker);

            var typoRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            lyricWeightPicker.Width = 128;
            lyricWeightPicker.Margin = new Thickness(0, 0, 8, 4);
            lyricWeightPicker.Items.Add(new ComboBoxItem { Content = "Normal", Tag = "Normal" });
            lyricWeightPicker.Items.Add(new ComboBoxItem { Content = "Orta (Medium)", Tag = "Medium" });
            lyricWeightPicker.Items.Add(new ComboBoxItem { Content = "Yarı Kalın", Tag = "SemiBold" });
            lyricWeightPicker.Items.Add(new ComboBoxItem { Content = "Kalın (Bold)", Tag = "Bold" });
            SelectTag(lyricWeightPicker, lighting.LyricFontWeight);
            lyricWeightPicker.SelectionChanged += delegate
            {
                if (refreshingUi || lyricWeightPicker.SelectedItem == null) return;
                lighting.LyricFontWeight = (string)((ComboBoxItem)lyricWeightPicker.SelectedItem).Tag;
                Raise(LightingChanged);
            };
            typoRow.Children.Add(lyricWeightPicker);

            lyricAlignPicker.Width = 122;
            lyricAlignPicker.Margin = new Thickness(0, 0, 0, 4);
            lyricAlignPicker.Items.Add(new ComboBoxItem { Content = "Ortala", Tag = "Center" });
            lyricAlignPicker.Items.Add(new ComboBoxItem { Content = "Sola Yasla", Tag = "Left" });
            lyricAlignPicker.Items.Add(new ComboBoxItem { Content = "Sağa Yasla", Tag = "Right" });
            SelectTag(lyricAlignPicker, lighting.LyricAlignment);
            lyricAlignPicker.SelectionChanged += delegate
            {
                if (refreshingUi || lyricAlignPicker.SelectedItem == null) return;
                lighting.LyricAlignment = (string)((ComboBoxItem)lyricAlignPicker.SelectedItem).Tag;
                Raise(LightingChanged);
            };
            typoRow.Children.Add(lyricAlignPicker);
            advancedLyricsPanel.Children.Add(typoRow);

            AddCheck(advancedLyricsPanel, lyricUseAlbumColors, "Söz vurgusunda albüm paleti renklerini kullan", lighting.LyricUseAlbumColors);
            lyricUseAlbumColors.Click += delegate { if (!refreshingUi) { lighting.LyricUseAlbumColors = lyricUseAlbumColors.IsChecked == true; Raise(LightingChanged); } };

            var hexRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
            hexRow.Children.Add(new TextBlock { Text = "Vurgu:", FontSize = 11.5, Foreground = Ink("#C8C1D1"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            lyricHighlightHexBox.Text = lighting.LyricHighlightColor;
            lyricHighlightHexBox.LostFocus += delegate { CommitLyricColorBox(lyricHighlightHexBox, true, lighting); };
            hexRow.Children.Add(lyricHighlightHexBox);
            hexRow.Children.Add(new TextBlock { Text = "  İkincil:", FontSize = 11.5, Foreground = Ink("#C8C1D1"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 4, 0) });
            lyricSecondaryHexBox.Text = lighting.LyricSecondaryColor;
            lyricSecondaryHexBox.LostFocus += delegate { CommitLyricColorBox(lyricSecondaryHexBox, false, lighting); };
            hexRow.Children.Add(lyricSecondaryHexBox);
            advancedLyricsPanel.Children.Add(hexRow);

            lyricActiveScaleSlider = AddLightSlider(advancedLyricsPanel, "Aktif kelime büyütmesi", 100, 145, lighting.LyricActiveScale * 100, "%", v => { lighting.LyricActiveScale = v / 100.0; });
            lyricLineSpacingSlider = AddLightSlider(advancedLyricsPanel, "Satır aralığı", 85, 220, lighting.LyricLineSpacing * 100, "%", v => { lighting.LyricLineSpacing = v / 100.0; });
            lyricWordSpacingSlider = AddLightSlider(advancedLyricsPanel, "Kelime aralığı", 65, 200, lighting.LyricWordSpacing * 100, "%", v => { lighting.LyricWordSpacing = v / 100.0; });
            lyricSecondaryOpSlider = AddLightSlider(advancedLyricsPanel, "İkincil metin opaklığı", 10, 90, lighting.LyricSecondaryOpacity * 100, "%", v => { lighting.LyricSecondaryOpacity = v / 100.0; });
            lyricsMotionSlider = AddLightSlider(advancedLyricsPanel, "Söz hareket şiddeti", 0, 100, lighting.LyricsMotionIntensity, "%", v => { lighting.LyricsMotionIntensity = v; if (LyricsMotionIntensityChanged != null) LyricsMotionIntensityChanged(v); });
            lyricsMotionSlider.IsEnabled = lighting.LyricsAudioReactive;
            lyricMotionSpeedSlider = AddLightSlider(advancedLyricsPanel, "Animasyon hızı", 40, 200, lighting.LyricMotionSpeed, "%", v => { lighting.LyricMotionSpeed = v; });
            lyricDepthSlider = AddLightSlider(advancedLyricsPanel, "Derinlik şiddeti", 0, 150, lighting.LyricDepthIntensity, "%", v => { lighting.LyricDepthIntensity = v; });
            lyricSoftnessSlider = AddLightSlider(advancedLyricsPanel, "Geçiş yumuşaklığı", 0, 100, lighting.LyricTransitionSoftness, "%", v => { lighting.LyricTransitionSoftness = v; });
            lyricCameraSlider = AddLightSlider(advancedLyricsPanel, "Kamera hareketi", 0, 100, lighting.LyricCameraMovement, "%", v => { lighting.LyricCameraMovement = v; });
            lyricGlowSlider = AddLightSlider(advancedLyricsPanel, "Metin parıltısı (Glow)", 0, 100, lighting.LyricGlowStrength, "%", v => { lighting.LyricGlowStrength = v; });
            lyricShadowSlider = AddLightSlider(advancedLyricsPanel, "Metin gölgesi", 0, 100, lighting.LyricShadowStrength, "%", v => { lighting.LyricShadowStrength = v; });
            lyricDimSlider = AddLightSlider(advancedLyricsPanel, "Arka plan karartma", 0, 100, lighting.LyricBackgroundDimming, "%", v => { lighting.LyricBackgroundDimming = v; });

            AddCheck(advancedLyricsPanel, intelDirectionCheck, "Akıllı Müzik Yönlendirmesi (bölüm dinamikleri)", lighting.IntelligentDirectionEnabled);
            intelDirectionCheck.Click += delegate { if (!refreshingUi) { lighting.IntelligentDirectionEnabled = intelDirectionCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(advancedLyricsPanel, messengerTypingCheck, "Messenger 2.0 · Yazma beklentisi animasyonu", lighting.MessengerTypingAnticipation);
            messengerTypingCheck.Click += delegate { if (!refreshingUi) { lighting.MessengerTypingAnticipation = messengerTypingCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(advancedLyricsPanel, codeFlowStoryCheck, "Code Flow Studio · Otomatik editör hikayesi", lighting.CodeFlowStoryEnabled);
            codeFlowStoryCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowStoryEnabled = codeFlowStoryCheck.IsChecked == true; Raise(LightingChanged); } };

            var cfPrimaryWrap = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
            codeFlowExpPicker.Width = 175; codeFlowExpPicker.Margin = new Thickness(0, 0, 6, 4);
            codeFlowExpPicker.Items.Add(new ComboBoxItem { Content = "Deneyim: Otomatik Yönetmen", Tag = "AutomaticDirector" });
            codeFlowExpPicker.Items.Add(new ComboBoxItem { Content = "Deneyim: Sinematik IDE", Tag = "CinematicIDE" });
            codeFlowExpPicker.Items.Add(new ComboBoxItem { Content = "Deneyim: Klasik IDE", Tag = "ClassicIDE" });
            codeFlowExpPicker.Items.Add(new ComboBoxItem { Content = "Deneyim: Minimal Kod", Tag = "MinimalCode" });
            codeFlowExpPicker.Items.Add(new ComboBoxItem { Content = "Deneyim: Hikâye Modu", Tag = "StoryMode" });
            codeFlowExpPicker.Items.Add(new ComboBoxItem { Content = "Deneyim: Klasik Code Flow", Tag = "ClassicCodeFlow" });
            SelectTag(codeFlowExpPicker, lighting.CodeFlowExperience);
            codeFlowExpPicker.SelectionChanged += delegate { if (!refreshingUi && codeFlowExpPicker.SelectedItem != null) { lighting.CodeFlowExperience = (string)((ComboBoxItem)codeFlowExpPicker.SelectedItem).Tag; Raise(LightingChanged); } };
            cfPrimaryWrap.Children.Add(codeFlowExpPicker);

            codeFlowThemePicker.Width = 165; codeFlowThemePicker.Margin = new Thickness(0, 0, 6, 4);
            codeFlowThemePicker.Items.Add(new ComboBoxItem { Content = "Tema: Albüme Uyumlu", Tag = "AlbumAdaptive" });
            codeFlowThemePicker.Items.Add(new ComboBoxItem { Content = "Tema: Midnight", Tag = "Midnight" });
            codeFlowThemePicker.Items.Add(new ComboBoxItem { Content = "Tema: Obsidian", Tag = "Obsidian" });
            codeFlowThemePicker.Items.Add(new ComboBoxItem { Content = "Tema: Neon Circuit", Tag = "NeonCircuit" });
            codeFlowThemePicker.Items.Add(new ComboBoxItem { Content = "Tema: Cherry Byte", Tag = "CherryByte" });
            codeFlowThemePicker.Items.Add(new ComboBoxItem { Content = "Tema: Nordic", Tag = "Nordic" });
            SelectTag(codeFlowThemePicker, lighting.CodeFlowTheme);
            codeFlowThemePicker.SelectionChanged += delegate { if (!refreshingUi && codeFlowThemePicker.SelectedItem != null) { lighting.CodeFlowTheme = (string)((ComboBoxItem)codeFlowThemePicker.SelectedItem).Tag; Raise(LightingChanged); } };
            cfPrimaryWrap.Children.Add(codeFlowThemePicker);

            codeFlowLangPicker.Width = 155; codeFlowLangPicker.Margin = new Thickness(0, 0, 6, 4);
            codeFlowLangPicker.Items.Add(new ComboBoxItem { Content = "Dil: Otomatik", Tag = "Automatic" });
            codeFlowLangPicker.Items.Add(new ComboBoxItem { Content = "Dil: JavaScript", Tag = "JavaScript" });
            codeFlowLangPicker.Items.Add(new ComboBoxItem { Content = "Dil: TypeScript", Tag = "TypeScript" });
            codeFlowLangPicker.Items.Add(new ComboBoxItem { Content = "Dil: Python", Tag = "Python" });
            SelectTag(codeFlowLangPicker, lighting.CodeFlowLanguage);
            codeFlowLangPicker.SelectionChanged += delegate { if (!refreshingUi && codeFlowLangPicker.SelectedItem != null) { lighting.CodeFlowLanguage = (string)((ComboBoxItem)codeFlowLangPicker.SelectedItem).Tag; Raise(LightingChanged); } };
            cfPrimaryWrap.Children.Add(codeFlowLangPicker);

            codeFlowTypingPicker.Width = 165; codeFlowTypingPicker.Margin = new Thickness(0, 0, 6, 4);
            codeFlowTypingPicker.Items.Add(new ComboBoxItem { Content = "Yazım: Harf Harf", Tag = "CharacterByCharacter" });
            codeFlowTypingPicker.Items.Add(new ComboBoxItem { Content = "Yazım: Kelime Patlaması", Tag = "WordBurst" });
            codeFlowTypingPicker.Items.Add(new ComboBoxItem { Content = "Yazım: Uyarlanabilir", Tag = "Adaptive" });
            SelectTag(codeFlowTypingPicker, lighting.CodeFlowTypingStyle);
            codeFlowTypingPicker.SelectionChanged += delegate { if (!refreshingUi && codeFlowTypingPicker.SelectedItem != null) { lighting.CodeFlowTypingStyle = (string)((ComboBoxItem)codeFlowTypingPicker.SelectedItem).Tag; Raise(LightingChanged); } };
            cfPrimaryWrap.Children.Add(codeFlowTypingPicker);
            advancedLyricsPanel.Children.Add(cfPrimaryWrap);

            cfAdvToggle.HorizontalAlignment = HorizontalAlignment.Left;
            cfAdvToggle.Padding = new Thickness(10, 5, 10, 5);
            cfAdvToggle.Click += delegate
            {
                bool open = cfAdvPanel.Visibility != Visibility.Visible;
                cfAdvPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                cfAdvToggle.Content = open ? "Gelişmiş Code Flow Ayarları ▴" : "Gelişmiş Code Flow Ayarları ▾";
            };
            advancedLyricsPanel.Children.Add(cfAdvToggle);

            codeFlowCursorPicker.Width = 160; codeFlowCursorPicker.Margin = new Thickness(0, 2, 6, 4);
            codeFlowCursorPicker.Items.Add(new ComboBoxItem { Content = "İmleç: Blok", Tag = "Block" });
            codeFlowCursorPicker.Items.Add(new ComboBoxItem { Content = "İmleç: Çubuk", Tag = "Bar" });
            codeFlowCursorPicker.Items.Add(new ComboBoxItem { Content = "İmleç: Alt Çizgi", Tag = "Underline" });
            SelectTag(codeFlowCursorPicker, lighting.CodeFlowCursorStyle);
            codeFlowCursorPicker.SelectionChanged += delegate { if (!refreshingUi && codeFlowCursorPicker.SelectedItem != null) { lighting.CodeFlowCursorStyle = (string)((ComboBoxItem)codeFlowCursorPicker.SelectedItem).Tag; Raise(LightingChanged); } };

            codeFlowCursorThemePicker.Width = 165; codeFlowCursorThemePicker.Margin = new Thickness(0, 2, 6, 4);
            codeFlowCursorThemePicker.Items.Add(new ComboBoxItem { Content = "İmleç Rengi: Gül Pembe", Tag = "RosePink" });
            codeFlowCursorThemePicker.Items.Add(new ComboBoxItem { Content = "İmleç Rengi: Albüm Uyumlu", Tag = "AlbumAdaptive" });
            codeFlowCursorThemePicker.Items.Add(new ComboBoxItem { Content = "İmleç Rengi: Cyan", Tag = "Cyan" });
            codeFlowCursorThemePicker.Items.Add(new ComboBoxItem { Content = "İmleç Rengi: Beyaz", Tag = "White" });
            codeFlowCursorThemePicker.Items.Add(new ComboBoxItem { Content = "İmleç Rengi: Amber", Tag = "Amber" });
            codeFlowCursorThemePicker.Items.Add(new ComboBoxItem { Content = "İmleç Rengi: Özel", Tag = "Custom" });
            SelectTag(codeFlowCursorThemePicker, lighting.CodeFlowCursorTheme);
            codeFlowCursorThemePicker.SelectionChanged += delegate { if (!refreshingUi && codeFlowCursorThemePicker.SelectedItem != null) { lighting.CodeFlowCursorTheme = (string)((ComboBoxItem)codeFlowCursorThemePicker.SelectedItem).Tag; Raise(LightingChanged); } };

            codeFlowFreqPicker.Width = 160; codeFlowFreqPicker.Margin = new Thickness(0, 2, 6, 4);
            codeFlowFreqPicker.Items.Add(new ComboBoxItem { Content = "Hikâye Sıklığı: Düşük", Tag = "Low" });
            codeFlowFreqPicker.Items.Add(new ComboBoxItem { Content = "Hikâye Sıklığı: Dengeli", Tag = "Balanced" });
            codeFlowFreqPicker.Items.Add(new ComboBoxItem { Content = "Hikâye Sıklığı: Yüksek", Tag = "High" });
            SelectTag(codeFlowFreqPicker, lighting.CodeFlowStoryFrequency);
            codeFlowFreqPicker.SelectionChanged += delegate { if (!refreshingUi && codeFlowFreqPicker.SelectedItem != null) { lighting.CodeFlowStoryFrequency = (string)((ComboBoxItem)codeFlowFreqPicker.SelectedItem).Tag; Raise(LightingChanged); } };

            var cfDropRow = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
            cfDropRow.Children.Add(codeFlowCursorPicker);
            cfDropRow.Children.Add(codeFlowCursorThemePicker);
            cfDropRow.Children.Add(codeFlowFreqPicker);
            cfAdvPanel.Children.Add(cfDropRow);

            cfWidthSlider = AddLightSlider(cfAdvPanel, "Editör genişliği", 50, 96, lighting.CodeFlowEditorWidthPercent, "%", v => { lighting.CodeFlowEditorWidthPercent = v; });
            cfCamStrSlider = AddLightSlider(cfAdvPanel, "Kamera gücü", 0, 100, lighting.CodeFlowCameraStrength, "%", v => { lighting.CodeFlowCameraStrength = v; });
            cfZoomSlider = AddLightSlider(cfAdvPanel, "Yakınlaştırma (Zoom)", 0, 100, lighting.CodeFlowZoomIntensity, "%", v => { lighting.CodeFlowZoomIntensity = v; });
            cfGlowSlider = AddLightSlider(cfAdvPanel, "İmleç parıltısı", 0, 100, lighting.CodeFlowCursorGlow, "%", v => { lighting.CodeFlowCursorGlow = v; });

            AddCheck(cfAdvPanel, cfCameraCheck, "Sinematik kamera takibi", lighting.CodeFlowCameraEnabled);
            cfCameraCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowCameraEnabled = cfCameraCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfTabsCheck, "Dosya sekmelerini göster", lighting.CodeFlowShowTabs);
            cfTabsCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowShowTabs = cfTabsCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfBreadCheck, "Breadcrumb yolunu göster", lighting.CodeFlowShowBreadcrumbs);
            cfBreadCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowShowBreadcrumbs = cfBreadCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfNumsCheck, "Satır numaralarını göster", lighting.CodeFlowShowLineNumbers);
            cfNumsCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowShowLineNumbers = cfNumsCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfIndentCheck, "Girinti kılavuz çizgileri", lighting.CodeFlowShowIndentGuides);
            cfIndentCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowShowIndentGuides = cfIndentCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfAlbumCardCheck, "Albüm kapağı kartını göster", lighting.CodeFlowShowAlbumCard);
            cfAlbumCardCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowShowAlbumCard = cfAlbumCardCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfOrigLyricCheck, "Alt şeritte orijinal sözü göster", lighting.CodeFlowShowOriginalLyrics);
            cfOrigLyricCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowShowOriginalLyrics = cfOrigLyricCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfGhostCheck, "Ghost text (soluk önizleme)", lighting.CodeFlowGhostText);
            cfGhostCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowGhostText = cfGhostCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfAutoCheck, "Autocomplete açılır listesi", lighting.CodeFlowAutocomplete);
            cfAutoCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowAutocomplete = cfAutoCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfBracketCheck, "Otomatik parantez kapatma", lighting.CodeFlowAutoCloseBrackets);
            cfBracketCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowAutoCloseBrackets = cfBracketCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfSearchCheck, "Arama paneli olayları", lighting.CodeFlowSearchOverlays);
            cfSearchCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowSearchOverlays = cfSearchCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfDiagCheck, "Satır içi diagnostic vurguları", lighting.CodeFlowDiagnosticsWidgets);
            cfDiagCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowDiagnosticsWidgets = cfDiagCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfTermCheck, "Terminal durum akışı", lighting.CodeFlowTerminalEvents);
            cfTermCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowTerminalEvents = cfTermCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfChorusCheck, "Nakarat ve tekrar zekâsı", lighting.CodeFlowChorusIntelligence);
            cfChorusCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowChorusIntelligence = cfChorusCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfContrastCheck, "Yüksek kontrast teması", lighting.CodeFlowHighContrast);
            cfContrastCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowHighContrast = cfContrastCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfRedGlowCheck, "Azaltılmış imleç parıltısı", lighting.CodeFlowReducedGlow);
            cfRedGlowCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowReducedGlow = cfRedGlowCheck.IsChecked == true; Raise(LightingChanged); } };
            AddCheck(cfAdvPanel, cfNoFlashCheck, "Yanıp sönme efektlerini devre dışı bırak", lighting.CodeFlowDisableFlashing);
            cfNoFlashCheck.Click += delegate { if (!refreshingUi) { lighting.CodeFlowDisableFlashing = cfNoFlashCheck.IsChecked == true; Raise(LightingChanged); } };
            advancedLyricsPanel.Children.Add(cfAdvPanel);

            codeFlowStoryModePicker.Width = 220;
            codeFlowStoryModePicker.Margin = new Thickness(0, 2, 0, 4);
            codeFlowStoryModePicker.Items.Add(new ComboBoxItem { Content = "Code Flow Story: Otomatik (Automatic)", Tag = "Automatic" });
            codeFlowStoryModePicker.Items.Add(new ComboBoxItem { Content = "Code Flow Story: Özel JSON (Custom)", Tag = "Custom" });
            SelectTag(codeFlowStoryModePicker, lighting.CodeFlowStoryMode);
            codeFlowStoryModePicker.SelectionChanged += delegate
            {
                if (refreshingUi || codeFlowStoryModePicker.SelectedItem == null) return;
                lighting.CodeFlowStoryMode = (string)((ComboBoxItem)codeFlowStoryModePicker.SelectedItem).Tag;
                Raise(StoryModeChanged);
                Raise(LightingChanged);
            };
            advancedLyricsPanel.Children.Add(codeFlowStoryModePicker);

            var storyRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            AddButton(storyRow, new Button(), "Hikaye İçe Aktar…", delegate { Raise(ImportStoryRequested); });
            AddButton(storyRow, new Button(), "Hikayeyi Kaldır", delegate { Raise(RemoveStoryRequested); });
            AddButton(storyRow, new Button(), "Önizle", delegate { Raise(PreviewStoryRequested); });
            advancedLyricsPanel.Children.Add(storyRow);

            messengerLayoutPicker.Width = 220;
            messengerLayoutPicker.Margin = new Thickness(0, 4, 0, 6);
            messengerLayoutPicker.Items.Add(new ComboBoxItem { Content = "Messenger Düzen: Otomatik", Tag = "Auto" });
            messengerLayoutPicker.Items.Add(new ComboBoxItem { Content = "Messenger Düzen: Sola Yaslı", Tag = "Left" });
            messengerLayoutPicker.Items.Add(new ComboBoxItem { Content = "Messenger Düzen: Diyalog", Tag = "Dialogue" });
            messengerLayoutPicker.Items.Add(new ComboBoxItem { Content = "Messenger Düzen: Ortalı", Tag = "Centered" });
            SelectTag(messengerLayoutPicker, lighting.MessengerLayout);
            messengerLayoutPicker.SelectionChanged += delegate
            {
                if (refreshingUi || messengerLayoutPicker.SelectedItem == null) return;
                lighting.MessengerLayout = (string)((ComboBoxItem)messengerLayoutPicker.SelectedItem).Tag;
                Raise(LightingChanged);
            };
            advancedLyricsPanel.Children.Add(messengerLayoutPicker);

            resetLyricsBtn.Click += delegate
            {
                lighting.ResetLyricsToDefaults();
                RefreshLightingUi(lighting, null);
                SetActiveStyle(LyricFrameContext.ParseStyle(lighting.LyricStyle));
                Raise(ShapeChanged);
                Raise(LightingChanged);
            };
            advancedLyricsPanel.Children.Add(resetLyricsBtn);

            var import = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            wordOptionsRoot.Children.Add(import);
            AddButton(import, new Button(), "LRC dosyası seç", delegate { Raise(ImportLyricsRequested); });
            AddButton(import, new Button(), "Otomatik eşleşmeye dön", delegate { Raise(ResetToAutoMatchRequested); });
            AddButton(import, retrySaveManualButton, "Tekrar kaydet", delegate { Raise(RetrySaveManualLyricsRequested); });
            retrySaveManualButton.Visibility = Visibility.Collapsed;

            AddTimingControls(wordOptionsRoot);

            // 7. Diagnostics Panel
            lyricsDiagnostics.ReSearchRequested += delegate { Raise(ReSearchLyricsRequested); };
            lyricsDiagnostics.ImportManualRequested += delegate { Raise(ImportLyricsRequested); };
            lyricsDiagnostics.RetrySaveManualRequested += delegate { Raise(RetrySaveManualLyricsRequested); };
            lyricsDiagnostics.ResetToAutoMatchRequested += delegate { Raise(ResetToAutoMatchRequested); };
            lyricsDiagnostics.AlternativeSelected += alt => { if (AlternativeMatchSelected != null) AlternativeMatchSelected(alt); };
            wordOptionsRoot.Children.Add(lyricsDiagnostics);

            SetActiveStyle(LyricFrameContext.ParseStyle(lighting.LyricStyle));
        }

        void CommitLyricColorBox(TextBox box, bool isHighlight, LightSettings lighting)
        {
            if (refreshingUi) return;
            Color parsed;
            if (!ColorScience.TryParseHex(box.Text, out parsed))
            {
                box.Text = isHighlight ? lighting.LyricHighlightColor : lighting.LyricSecondaryColor;
                return;
            }
            string hex = ColorScience.ToHex(parsed);
            box.Text = hex;
            if (isHighlight) lighting.LyricHighlightColor = hex;
            else lighting.LyricSecondaryColor = hex;
            lighting.LyricUseAlbumColors = false;
            lyricUseAlbumColors.IsChecked = false;
            Raise(LightingChanged);
        }

        // Color Studio Helpers
        void PushColorUndo(LightSettings s)
        {
            if (s == null) return;
            if (colorUndoStack.Count >= 20) colorUndoStack.Pop();
            colorUndoStack.Push(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(s));
        }

        void UndoColorChange(LightSettings s)
        {
            if (s == null || colorUndoStack.Count == 0) return;
            var prev = LightSettings.DeserializeAndMigrate(colorUndoStack.Pop());
            s.ColorMode = prev.ColorMode;
            s.Album = prev.Album;
            s.ColorCount = prev.ColorCount;
            s.TwoColors = prev.TwoColors;
            s.CustomColor = prev.CustomColor;
            s.SecondColor = prev.SecondColor;
            s.Color3 = prev.Color3;
            s.Color4 = prev.Color4;
            s.Color5 = prev.Color5;
            s.LockedColorMask = prev.LockedColorMask;
            s.Color1Brightness = prev.Color1Brightness;
            s.Color2Brightness = prev.Color2Brightness;
            s.Color3Brightness = prev.Color3Brightness;
            s.Color4Brightness = prev.Color4Brightness;
            s.Color5Brightness = prev.Color5Brightness;
            s.Color1Weight = prev.Color1Weight;
            s.Color2Weight = prev.Color2Weight;
            s.Color3Weight = prev.Color3Weight;
            s.Color4Weight = prev.Color4Weight;
            s.Color5Weight = prev.Color5Weight;
            s.Color1Position = prev.Color1Position;
            s.Color2Position = prev.Color2Position;
            s.Color3Position = prev.Color3Position;
            s.Color4Position = prev.Color4Position;
            s.Color5Position = prev.Color5Position;
            s.CustomStopPositions = prev.CustomStopPositions;
            s.ColorTemperature = prev.ColorTemperature;
            s.GradientDirection = prev.GradientDirection;
            s.GradientSmoothness = prev.GradientSmoothness;
            RefreshLightingUi(s, null);
            Raise(PaletteChanged);
            Raise(LightingChanged);
        }

        void ResetPaletteDefaults(LightSettings s)
        {
            PushColorUndo(s);
            var def = new LightSettings();
            s.ColorMode = def.ColorMode;
            s.Album = def.Album;
            s.ColorCount = def.ColorCount;
            s.TwoColors = def.TwoColors;
            s.CustomColor = def.CustomColor;
            s.SecondColor = def.SecondColor;
            s.Color3 = def.Color3;
            s.Color4 = def.Color4;
            s.Color5 = def.Color5;
            s.LockedColorMask = 0;
            s.Color1Brightness = s.Color2Brightness = s.Color3Brightness = s.Color4Brightness = s.Color5Brightness = 100;
            s.Color1Weight = s.Color2Weight = s.Color3Weight = s.Color4Weight = s.Color5Weight = 100;
            s.CustomStopPositions = false;
            s.GradientDirection = 0;
            s.GradientSmoothness = 70;
            s.ColorTemperature = 0;
            RefreshLightingUi(s, null);
            Raise(PaletteChanged);
            Raise(LightingChanged);
        }

        void RemoveStopAt(LightSettings s, int idx)
        {
            string[] cols = new[] { s.CustomColor, s.SecondColor, s.Color3, s.Color4, s.Color5 };
            double[] bris = new[] { s.Color1Brightness, s.Color2Brightness, s.Color3Brightness, s.Color4Brightness, s.Color5Brightness };
            double[] wgts = new[] { s.Color1Weight, s.Color2Weight, s.Color3Weight, s.Color4Weight, s.Color5Weight };
            double[] poss = new[] { s.Color1Position, s.Color2Position, s.Color3Position, s.Color4Position, s.Color5Position };
            for (int i = idx; i < 4; i++)
            {
                cols[i] = cols[i + 1];
                bris[i] = bris[i + 1];
                wgts[i] = wgts[i + 1];
                poss[i] = poss[i + 1];
            }
            s.CustomColor = cols[0]; s.SecondColor = cols[1]; s.Color3 = cols[2]; s.Color4 = cols[3]; s.Color5 = cols[4];
            s.Color1Brightness = bris[0]; s.Color2Brightness = bris[1]; s.Color3Brightness = bris[2]; s.Color4Brightness = bris[3]; s.Color5Brightness = bris[4];
            s.Color1Weight = wgts[0]; s.Color2Weight = wgts[1]; s.Color3Weight = wgts[2]; s.Color4Weight = wgts[3]; s.Color5Weight = wgts[4];
            s.Color1Position = poss[0]; s.Color2Position = poss[1]; s.Color3Position = poss[2]; s.Color4Position = poss[3]; s.Color5Position = poss[4];
            s.ColorCount = Math.Max(1, s.ColorCount - 1);
            s.TwoColors = s.ColorCount >= 2;
        }

        void SwapColorSlots(LightSettings s, int a, int b)
        {
            if (b < 0 || b >= s.ColorCount || a == b) return;
            PushColorUndo(s);
            string[] cols = new[] { s.CustomColor, s.SecondColor, s.Color3, s.Color4, s.Color5 };
            double[] bris = new[] { s.Color1Brightness, s.Color2Brightness, s.Color3Brightness, s.Color4Brightness, s.Color5Brightness };
            double[] wgts = new[] { s.Color1Weight, s.Color2Weight, s.Color3Weight, s.Color4Weight, s.Color5Weight };

            string tc = cols[a]; cols[a] = cols[b]; cols[b] = tc;
            double tb = bris[a]; bris[a] = bris[b]; bris[b] = tb;
            double tw = wgts[a]; wgts[a] = wgts[b]; wgts[b] = tw;

            s.CustomColor = cols[0]; s.SecondColor = cols[1]; s.Color3 = cols[2]; s.Color4 = cols[3]; s.Color5 = cols[4];
            s.Color1Brightness = bris[0]; s.Color2Brightness = bris[1]; s.Color3Brightness = bris[2]; s.Color4Brightness = bris[3]; s.Color5Brightness = bris[4];
            s.Color1Weight = wgts[0]; s.Color2Weight = wgts[1]; s.Color3Weight = wgts[2]; s.Color4Weight = wgts[3]; s.Color5Weight = wgts[4];
            selectedColorIndex = b;
            RefreshColorStudioUi(s);
            Raise(PaletteChanged);
            Raise(LightingChanged);
        }

        void ReversePalette(LightSettings s)
        {
            if (s.ColorCount <= 1) return;
            PushColorUndo(s);
            string[] cols = new[] { s.CustomColor, s.SecondColor, s.Color3, s.Color4, s.Color5 };
            int n = s.ColorCount;
            for (int i = 0; i < n / 2; i++)
            {
                string tmp = cols[i];
                cols[i] = cols[n - 1 - i];
                cols[n - 1 - i] = tmp;
            }
            s.CustomColor = cols[0]; s.SecondColor = cols[1]; s.Color3 = cols[2]; s.Color4 = cols[3]; s.Color5 = cols[4];
            s.GradientDirection = (s.GradientDirection + 180) % 360;
            RefreshLightingUi(s, null);
            Raise(PaletteChanged);
            Raise(LightingChanged);
        }

        void CommitHexText(int idx, string text, LightSettings lighting)
        {
            if (refreshingUi) return;
            Color parsed;
            if (!ColorScience.TryParseHex(text, out parsed))
            {
                RefreshColorStudioUi(lighting);
                return;
            }
            PushColorUndo(lighting);
            ApplyColorHex(idx, ColorScience.ToHex(parsed), lighting, true);
        }

        void ApplyColorHex(int idx, string hex, LightSettings lighting, bool forceCustomIfDefault, bool syncWheel = true)
        {
            if (idx == 0) lighting.CustomColor = hex;
            else if (idx == 1) lighting.SecondColor = hex;
            else if (idx == 2) lighting.Color3 = hex;
            else if (idx == 3) lighting.Color4 = hex;
            else lighting.Color5 = hex;

            lighting.LockedColorMask |= (1 << idx);
            if (forceCustomIfDefault && lighting.ColorMode == "AlbumAuto")
            {
                lighting.ColorMode = "Hybrid";
                HighlightModeGroup(colorModeButtons, lighting.ColorMode);
            }

            if (!lighting.RecentColors.Contains(hex))
            {
                if (lighting.RecentColors.Count >= 10) lighting.RecentColors.RemoveAt(0);
                lighting.RecentColors.Add(hex);
            }

            if (syncWheel)
                RefreshColorStudioUi(lighting);
            else
            {
                Color c;
                if (!ColorScience.TryParseHex(hex, out c)) c = Colors.Turquoise;
                selectedStopBadge.Background = new SolidColorBrush(c);
                bool prev = refreshingUi;
                refreshingUi = true;
                activeHexBox.Text = hex;
                activeLockCheck.IsChecked = true;
                refreshingUi = prev;
                gradientStrip.RefreshFromSettings(lighting, null);
                colorModeExplainText.Text = DescribeColorMode(lighting.ColorMode);
            }

            Raise(PaletteChanged);
            Raise(LightingChanged);
        }

        static Color GetColorSlot(LightSettings s, int idx)
        {
            string hex = idx == 0 ? s.CustomColor : (idx == 1 ? s.SecondColor : (idx == 2 ? s.Color3 : (idx == 3 ? s.Color4 : s.Color5)));
            Color col;
            if (!ColorScience.TryParseHex(hex, out col)) col = Colors.Turquoise;
            return col;
        }

        static double GetColorBri(LightSettings s, int idx)
        {
            if (idx == 0) return s.Color1Brightness;
            if (idx == 1) return s.Color2Brightness;
            if (idx == 2) return s.Color3Brightness;
            if (idx == 3) return s.Color4Brightness;
            return s.Color5Brightness;
        }

        static void SetColorBri(LightSettings s, int idx, double v)
        {
            if (idx == 0) s.Color1Brightness = v;
            else if (idx == 1) s.Color2Brightness = v;
            else if (idx == 2) s.Color3Brightness = v;
            else if (idx == 3) s.Color4Brightness = v;
            else s.Color5Brightness = v;
        }

        static double GetColorWeight(LightSettings s, int idx)
        {
            if (idx == 0) return s.Color1Weight;
            if (idx == 1) return s.Color2Weight;
            if (idx == 2) return s.Color3Weight;
            if (idx == 3) return s.Color4Weight;
            return s.Color5Weight;
        }

        static void SetColorWeight(LightSettings s, int idx, double v)
        {
            if (idx == 0) s.Color1Weight = v;
            else if (idx == 1) s.Color2Weight = v;
            else if (idx == 2) s.Color3Weight = v;
            else if (idx == 3) s.Color4Weight = v;
            else s.Color5Weight = v;
        }

        static double GetColorPos(LightSettings s, int idx)
        {
            if (idx == 0) return s.Color1Position;
            if (idx == 1) return s.Color2Position;
            if (idx == 2) return s.Color3Position;
            if (idx == 3) return s.Color4Position;
            return s.Color5Position;
        }

        static void SetColorPos(LightSettings s, int idx, double v)
        {
            if (idx == 0) s.Color1Position = v;
            else if (idx == 1) s.Color2Position = v;
            else if (idx == 2) s.Color3Position = v;
            else if (idx == 3) s.Color4Position = v;
            else s.Color5Position = v;
        }

        static UIElement BuildModeIcon(string modeName)
        {
            string data = "M 2,7 L 5,4 L 8,9 L 11,3 L 13,7";
            if (modeName == "Ambient") data = "M 2,7 C 5,3 9,11 12,7";
            else if (modeName == "Aurora") data = "M 1,10 Q 5,2 8,7 T 13,3";
            else if (modeName == "Twin Comets") data = "M1,5 L12,5 9,2 M13,9 L2,9 5,12";
            else if (modeName == "Silk Current") data = "M1,5 C5,0 9,10 13,5 M1,9 C5,4 9,14 13,9";
            else if (modeName == "Prism Tide") data = "M1,12 L7,2 13,12 Z M4,12 L7,7 10,12";
            else if (modeName == "Nebula") data = "M2,7 C3,2 11,2 12,7 C11,12 3,12 2,7 M5,7 A2,2 0 1 1 9,7";
            else if (modeName == "Eclipse") data = "M7,2 A5,5 0 1 0 7,12 A3.5,3.5 0 1 1 7,2";
            else if (modeName == "Photon") data = "M2,7 L10,7 M8,4 L12,7 L8,10";
            else if (modeName == "Solar Flare") data = "M2,11 Q7,2 12,11 M5,11 Q7,6 9,11";
            else if (modeName == "Velvet") data = "M2,8 Q5,5 8,8 T13,8";
            else if (modeName == "Horizon") data = "M1,9 L13,9 M3,6 Q7,3 11,6";
            else if (modeName == "Chromatic Tide") data = "M1,4 Q5,1 9,4 T13,4 M1,10 Q5,7 9,10 T13,10";
            else if (modeName == "Bass Pulse") data = "M 7,7 m -4,0 a 4,4 0 1,0 8,0 a 4,4 0 1,0 -8,0";
            else if (modeName == "Liquid Flow") data = "M 2,8 C 4,2 8,12 12,5";
            else if (modeName == "Spectrum") data = "M 2,11 L 2,6 M 5,11 L 5,3 M 8,11 L 8,5 M 11,11 L 11,7";
            else if (modeName == "Breathing") data = "M 7,3 A 4,4 0 1,1 6.9,3 Z";
            else if (modeName == "Cinematic") data = "M 2,4 L 12,4 L 12,10 L 2,10 Z";
            else if (modeName == "Static") data = "M 2,7 L 12,7";

            return new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(data),
                Stroke = Ink("#E7B18C"),
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 14,
                Height = 14,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        string PromptNameDialog(string title, string prompt, string defaultVal)
        {
            var dlg = new Window
            {
                Title = title,
                Width = 360,
                Height = 165,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = Ink("#1D1C24"),
                Foreground = Ink("#F7F2E9"),
                FontFamily = new FontFamily("Segoe UI")
            };
            var stack = new StackPanel { Margin = new Thickness(16) };
            stack.Children.Add(new TextBlock { Text = prompt, Margin = new Thickness(0, 0, 0, 8), Foreground = Ink("#E6DFEC") });
            var box = new TextBox
            {
                Text = defaultVal ?? "",
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 12)
            };
            stack.Children.Add(box);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var okBtn = new Button { Content = "Tamam", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
            var cancelBtn = new Button { Content = "İptal", Padding = new Thickness(14, 5, 14, 5), IsCancel = true };
            okBtn.Click += delegate { dlg.DialogResult = true; };
            btns.Children.Add(okBtn);
            btns.Children.Add(cancelBtn);
            stack.Children.Add(btns);
            dlg.Content = stack;
            box.Focus();
            box.SelectAll();
            return dlg.ShowDialog() == true ? box.Text : null;
        }

        readonly TextBlock tapHint = Label("", 13, "#A9E9D6");
        readonly Button tapButton = new Button();
        public event Action TimingTap;
        public event Action TimingCancel;

        internal void ShowTapHint(string message, bool armed)
        {
            tapHint.Text = message;
            tapButton.Content = armed ? "Satır başladı" : "Üç dokunuşla ayarla";
        }

        WrapPanel trackOffsetPanel;
        readonly TextBlock trackCalStatusText = new TextBlock { FontSize = 11.5, Foreground = Ink("#F5BE69"), Margin = new Thickness(0, 2, 0, 4), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
        internal bool AreStudioTrackCalibrationControlsEnabledForTest { get { return trackOffsetPanel != null && trackOffsetPanel.IsEnabled; } }
        internal string StudioTrackCalibrationStatusForTest { get { return trackCalStatusText.Text; } }

        public void SetTrackCalibrationAvailability(bool enabled, string disabledReason)
        {
            if (trackOffsetPanel != null) trackOffsetPanel.IsEnabled = enabled;
            tapButton.IsEnabled = enabled;
            if (!enabled)
            {
                trackCalStatusText.Text = string.IsNullOrWhiteSpace(disabledReason) ? "Senkronizasyon için zamanlı sözler gerekli." : disabledReason;
                trackCalStatusText.Visibility = Visibility.Visible;
            }
            else
            {
                trackCalStatusText.Text = "";
                trackCalStatusText.Visibility = Visibility.Collapsed;
            }
        }

        void AddTimingControls(StackPanel words)
        {
            words.Children.Add(Label("Bu şarkıya özel senkronizasyon", 14, "#F2E8DF"));
            words.Children.Add(trackCalStatusText);
            var taps = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
            words.Children.Add(taps);
            AddButton(taps, tapButton, "Üç dokunuşla ayarla", delegate { Raise(TimingTap); });
            AddButton(taps, new Button(), "İptal", delegate { Raise(TimingCancel); });
            tapHint.TextWrapping = TextWrapping.Wrap;
            words.Children.Add(tapHint);
            var trackRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 6) };
            trackOffsetPanel = trackRow;
            words.Children.Add(trackRow);
            AddButton(trackRow, new Button(), "−50 ms", delegate { if (OffsetChangeRequested != null) OffsetChangeRequested(-50); });
            AddButton(trackRow, new Button(), "−10 ms", delegate { if (OffsetChangeRequested != null) OffsetChangeRequested(-10); });
            AddButton(trackRow, new Button(), "+10 ms", delegate { if (OffsetChangeRequested != null) OffsetChangeRequested(10); });
            AddButton(trackRow, new Button(), "+50 ms", delegate { if (OffsetChangeRequested != null) OffsetChangeRequested(50); });
            AddButton(trackRow, new Button(), "Sıfırla", delegate { Raise(OffsetResetRequested); });
            AddButton(trackRow, new Button(), "Bu şarkı için kaydet", delegate { Raise(OffsetSaveRequested); });

            words.Children.Add(Label("Genel senkronizasyon", 14, "#F2E8DF"));
            var globalRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 6) };
            words.Children.Add(globalRow);
            AddButton(globalRow, new Button(), "−250 ms", delegate { if (GlobalOffsetChangeRequested != null) GlobalOffsetChangeRequested(-250); });
            AddButton(globalRow, new Button(), "−50 ms", delegate { if (GlobalOffsetChangeRequested != null) GlobalOffsetChangeRequested(-50); });
            AddButton(globalRow, new Button(), "−10 ms", delegate { if (GlobalOffsetChangeRequested != null) GlobalOffsetChangeRequested(-10); });
            AddButton(globalRow, new Button(), "+10 ms", delegate { if (GlobalOffsetChangeRequested != null) GlobalOffsetChangeRequested(10); });
            AddButton(globalRow, new Button(), "+50 ms", delegate { if (GlobalOffsetChangeRequested != null) GlobalOffsetChangeRequested(50); });
            AddButton(globalRow, new Button(), "+250 ms", delegate { if (GlobalOffsetChangeRequested != null) GlobalOffsetChangeRequested(250); });
            AddButton(globalRow, new Button(), "Sıfırla", delegate { Raise(GlobalOffsetResetRequested); });

            words.Children.Add(Label("Ses cihazı gecikme telafisi", 14, "#F2E8DF"));
            var deviceRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 6) };
            words.Children.Add(deviceRow);
            AddButton(deviceRow, new Button(), "−50 ms", delegate { if (DeviceOffsetChangeRequested != null) DeviceOffsetChangeRequested(-50); });
            AddButton(deviceRow, new Button(), "−10 ms", delegate { if (DeviceOffsetChangeRequested != null) DeviceOffsetChangeRequested(-10); });
            AddButton(deviceRow, new Button(), "+10 ms", delegate { if (DeviceOffsetChangeRequested != null) DeviceOffsetChangeRequested(10); });
            AddButton(deviceRow, new Button(), "+50 ms", delegate { if (DeviceOffsetChangeRequested != null) DeviceOffsetChangeRequested(50); });
            AddButton(deviceRow, new Button(), "Sıfırla", delegate { Raise(DeviceOffsetResetRequested); });

            adjustment.Margin = new Thickness(0, 2, 0, 8);
            adjustment.TextWrapping = TextWrapping.Wrap;
            adjustment.FontSize = 13;
            adjustment.Foreground = Ink("#E9DCCD");
            words.Children.Add(adjustment);
            SetOffsetBreakdown(0, 0);
        }

        void AddPresetChip(WrapPanel parent, string name, string first, string second, LightSettings lighting)
        {
            var primary = (Color)ColorConverter.ConvertFromString(first);
            var secondary = (Color)ColorConverter.ConvertFromString(second);
            var button = new Button();
            AddButton(parent, button, name, delegate
            {
                lighting.CustomColor = first;
                lighting.SecondColor = second;
                lighting.ColorMode = "Custom";
                lighting.Album = false;
                lighting.TwoColors = true;
                lighting.ColorCount = 2;
                RefreshLightingUi(lighting, null);
                Raise(PaletteChanged);
                Raise(LightingChanged);
            });

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new Ellipse { Width = 14, Height = 14, Fill = new LinearGradientBrush(primary, secondary, 25), Margin = new Thickness(0, 0, 7, 0) });
            row.Children.Add(Label(name, 13, "#F7F2E9"));
            button.Content = row;
            System.Windows.Automation.AutomationProperties.SetName(button, name);
        }

        Slider AddLightSlider(StackPanel stack, string name, int min, int max, double value, string unit, Action<double> apply)
        {
            var label = new TextBlock { Margin = new Thickness(0, 6, 0, 1), FontSize = 12.5, Foreground = Ink("#E8E1EC") };
            var slider = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Min(max, Math.Max(min, value)),
                TickFrequency = 1,
                IsSnapToTickEnabled = true
            };
            System.Windows.Automation.AutomationProperties.SetName(slider, name);
            Action update = delegate
            {
                label.Text = name + "   " + slider.Value.ToString("0") + unit;
                if (refreshingUi) return;
                apply(slider.Value);
            };
            label.Text = name + "   " + slider.Value.ToString("0") + unit;
            slider.ValueChanged += delegate
            {
                update();
                if (!refreshingUi) Raise(LightingChanged);
            };
            stack.Children.Add(label);
            stack.Children.Add(slider);
            return slider;
        }

        void SelectPage(bool words)
        {
            SelectNavPage(words ? 2 : 1);
        }

        void AddStyleOption(WrapPanel row, string label, LyricStyleId style)
        {
            var btn = new Button { Tag = style };
            AddButton(row, btn, label, delegate
            {
                SetActiveStyle(style);
                if (LyricStyleChanged != null) LyricStyleChanged(style);
            });
            btn.Padding = new Thickness(9, 5, 9, 5);
            styleButtons.Add(btn);
        }

        void HighlightModeGroup(List<Button> buttons, string activeTag)
        {
            var activeBg = Ink("#1E4643");
            var idleBg = Ink("#191F2B");
            for (int i = 0; i < buttons.Count; i++)
            {
                bool selected = string.Equals((string)buttons[i].Tag, activeTag, StringComparison.OrdinalIgnoreCase);
                buttons[i].Background = selected ? activeBg : idleBg;
                buttons[i].BorderBrush = selected ? Ink("#67CDB7") : Ink("#303846");
            }
        }

        void HighlightIntGroup(List<Button> buttons, int activeTag)
        {
            var activeBg = Ink("#1E4643");
            var idleBg = Ink("#191F2B");
            for (int i = 0; i < buttons.Count; i++)
                buttons[i].Background = (int)buttons[i].Tag == activeTag ? activeBg : idleBg;
        }

        static SolidColorBrush Ink(string hex) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }

        static Border Card(UIElement child, string fill, int pad)
        {
            return new Border
            {
                Background = Ink(fill),
                BorderBrush = Ink("#34323D"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(pad),
                Child = child
            };
        }

        static TextBlock Label(string value, double size, string fill)
        {
            return new TextBlock { Text = value, FontSize = size, Foreground = Ink(fill), TextWrapping = TextWrapping.Wrap };
        }

        static readonly ControlTemplate QuickSwitchTemplate = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(@"
            <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
              <Border x:Name='row' Background='Transparent' CornerRadius='6' Padding='2,6'>
                <DockPanel>
                  <Border DockPanel.Dock='Right' x:Name='track' Width='36' Height='20' Background='#494B59' CornerRadius='10' Padding='3'>
                    <Ellipse x:Name='dot' Width='14' Height='14' Fill='#EFF1F5' HorizontalAlignment='Left'/>
                  </Border>
                  <ContentPresenter VerticalAlignment='Center'/>
                </DockPanel>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property='IsChecked' Value='True'>
                  <Setter TargetName='track' Property='Background' Value='#91EBD1'/>
                  <Setter TargetName='dot' Property='HorizontalAlignment' Value='Right'/>
                  <Setter TargetName='dot' Property='Fill' Value='#10382F'/>
                </Trigger>
                <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='row' Property='Background' Value='#192DDBC1'/></Trigger>
                <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='row' Property='Background' Value='#334971'/></Trigger>
                <Trigger Property='IsEnabled' Value='False'><Setter TargetName='row' Property='Opacity' Value='0.5'/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>");

        static void AddQuickSwitch(StackPanel stack, CheckBox box, string label, bool check)
        {
            AddCheck(stack, box, label, check);
            box.Template = QuickSwitchTemplate;
            box.Margin = new Thickness(0);
            box.FontSize = 13;
            box.Cursor = System.Windows.Input.Cursors.Hand;
        }

        static void AddCheck(StackPanel stack, CheckBox box, string label, bool check)
        {
            box.Content = label;
            box.IsChecked = check;
            box.Foreground = Brushes.WhiteSmoke;
            box.Margin = new Thickness(0, 8, 0, 0);
            stack.Children.Add(box);
        }

        void AddInlineCheck(WrapPanel panel, CheckBox box, string label, bool check, Action<bool> onChanged)
        {
            box.Content = label;
            box.IsChecked = check;
            box.Foreground = Brushes.WhiteSmoke;
            box.Margin = new Thickness(0, 2, 12, 4);
            box.Click += delegate { if (!refreshingUi) onChanged(box.IsChecked == true); };
            panel.Children.Add(box);
        }

        static void AddButton(WrapPanel panel, Button b, string label, Action action)
        {
            b.Content = label;
            b.Margin = new Thickness(0, 0, 8, 8);
            b.Padding = new Thickness(9, 5, 9, 5);
            panel.Children.Add(b);
            b.Click += delegate { action(); };
        }

        static void AddCompactButton(WrapPanel panel, Button b, string label, Action action)
        {
            b.Content = label;
            b.Margin = new Thickness(0, 0, 6, 6);
            b.Padding = new Thickness(8, 4, 8, 4);
            panel.Children.Add(b);
            b.Click += delegate { action(); };
        }

        static void Raise(Action handler)
        {
            if (handler != null) handler();
        }
    }
}
