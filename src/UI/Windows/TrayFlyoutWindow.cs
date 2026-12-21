using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Motion;
using Ahenk.UI.Theme;

namespace Ahenk.UI.Windows
{
    // Phase 9.8.1 — Quick Control 2.0: Compact & Expanded Tray Flyout with live Color Wheel,
    // Gradient Strip Editor, granular state preservation (never corrupts ColorMode), and accurate display selection.
    internal sealed class TrayFlyoutWindow : Window
    {
        readonly Border shell = AhenkDesignSystem.CreateGlassPanel(18);
        readonly ScrollViewer contentScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        readonly Ellipse statusDot = new Ellipse { Width = 7, Height = 7, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock statusText = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        readonly Button expandToggleBtn = AhenkDesignSystem.CreateSecondaryButton("Genişlet ⌄");

        readonly Image coverImg = new Image { Stretch = Stretch.UniformToFill };
        readonly TextBlock titleTxt = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary), TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock artistTxt = new TextBlock { FontSize = 11.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), TextTrimming = TextTrimming.CharacterEllipsis };
        readonly Button playBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Play, "Oynat / Duraklat", 32, 13);
        readonly Button prevBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Previous, "Önceki", 28, 12);
        readonly Button nextBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Next, "Sonraki", 28, 12);

        readonly CheckBox lightsToggle = new CheckBox { Content = "Kenar Işıkları", Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary) };
        readonly CheckBox wordsToggle = new CheckBox { Content = "Söz Sahnesi", Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary) };
        readonly Slider brightnessSld = new Slider { Minimum = 0, Maximum = 100 };
        readonly Slider thicknessSld = new Slider { Minimum = 1, Maximum = 12 };
        readonly Slider glowSld = new Slider { Minimum = 0, Maximum = 150 };
        readonly Slider sensSld = new Slider { Minimum = 10, Maximum = 200 };
        readonly TextBlock briValTxt = MakeValLabel();
        readonly TextBlock thickValTxt = MakeValLabel();
        readonly TextBlock glowValTxt = MakeValLabel();
        readonly TextBlock sensValTxt = MakeValLabel();

        readonly ComboBox modeBox = new ComboBox();
        readonly ComboBox colorModeBox = new ComboBox();
        readonly ComboBox styleBox = new ComboBox();
        readonly ComboBox monitorBox = new ComboBox();

        // Tab 2 (Sözler) rich controls
        readonly CheckBox trayDesktopLyricsToggle = new CheckBox { Content = "Masaüstü Söz Katmanı", Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary), Margin = new Thickness(0, 0, 0, 8) };
        readonly TextBox styleSearchBox = new TextBox { Height = 26, FontSize = 11.5, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 6), ToolTip = "19 stil arasında ara..." };
        readonly Slider trayFontSizeSld = new Slider { Minimum = 16, Maximum = 64, Value = 30, IsSnapToTickEnabled = true, TickFrequency = 1 };
        readonly TextBlock trayFontValTxt = MakeValLabel();
        readonly TextBlock trayOffsetValTxt = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.DefaultAccent), VerticalAlignment = VerticalAlignment.Center };
        readonly TextBlock trayOffsetBreakdownTxt = new TextBlock { FontSize = 10.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextMuted), Margin = new Thickness(0, 0, 0, 5), TextWrapping = TextWrapping.Wrap };
        readonly Button[] trayOffsetButtons = new Button[5];
        readonly Button trayOpenLyricsStageBtn = AhenkDesignSystem.CreateSecondaryButton("Söz Sahnesini Aç");
        readonly TranslateTransform shellSlideTransform = new TranslateTransform();
        string boundTrackKey = "";
        int lastTrackOffsetMs, lastGlobalOffsetMs, lastDeviceOffsetMs;
        bool offsetControlsEnabled = true;
        internal string BoundTrackKey { get { return boundTrackKey; } }
        internal string OffsetBreakdownTextForTest { get { return trayOffsetBreakdownTxt.Text; } }
        internal bool AreOffsetControlsEnabledForTest { get { return offsetControlsEnabled && trayOffsetButtons[0] != null && trayOffsetButtons[0].IsEnabled; } }
        internal double FontSizeSliderValueForTest { get { return trayFontSizeSld.Value; } }
        internal void SimulateFontSizeEdit(double pt) { trayFontSizeSld.Value = pt; }
        internal void SimulateOffsetButtonClick(int delta) { if (offsetControlsEnabled && OffsetAdjustRequested != null) OffsetAdjustRequested(delta); }
        internal void SimulateOffsetResetClick() { if (offsetControlsEnabled && OffsetResetRequested != null) OffsetResetRequested(); }
        internal void ApplyProductionTransitionProgress(double progress01)
        {
            double p = Math.Max(0.0, Math.Min(1.0, progress01));
            double eased = AhenkMotion.EaseOutCubic.Ease(p);
            shell.Opacity = 0.05 + 0.95 * eased;
            shellSlideTransform.Y = (1.0 - eased) * 18.0;
        }

        // Tab 3 (Ekranlar) miniature monitor map & quick actions
        readonly WrapPanel trayMonitorMapPanel = new WrapPanel { Margin = new Thickness(0, 2, 0, 8) };
        IList<DisplayDescriptor> lastDisplays;

        // Expanded Color Studio section
        readonly StackPanel expandedSection = new StackPanel { Visibility = Visibility.Collapsed };
        readonly GradientStripEditor gradientStrip = new GradientStripEditor { Margin = new Thickness(0, 4, 0, 6) };
        readonly ColorWheelControl colorWheel = new ColorWheelControl { HorizontalAlignment = HorizontalAlignment.Center };
        readonly ColorWheelControl secondColorWheel = new ColorWheelControl { HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed };
        readonly Grid wheelsGrid = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
        readonly TextBox hexBox = new TextBox { Width = 86, Height = 26, FontFamily = new FontFamily("Consolas"), FontSize = 11.5, VerticalContentAlignment = VerticalAlignment.Center };
        readonly TextBlock ratioInfoTxt = new TextBlock { FontSize = 11, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextMuted), VerticalAlignment = VerticalAlignment.Center };
        readonly Border colorEditorContainer = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 4, 0, 8),
            Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.BgDeep, 0.72),
            BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle, 0.65),
            BorderThickness = new Thickness(1)
        };
        readonly Border compactGradientBar = new Border
        {
            Height = 6,
            CornerRadius = new CornerRadius(3),
            Margin = new Thickness(0, 2, 0, 8)
        };
        readonly Button[] expandedTabBtns = new Button[4];
        readonly FrameworkElement[] expandedTabPanels = new FrameworkElement[4];
        readonly Button[] colorCountBtns = new Button[4];
        int activeExpandedTab;

        internal int ActiveExpandedTabForTest { get { return activeExpandedTab; } }
        internal void SelectExpandedTabForTest(int idx) { SelectExpandedTab(idx); }
        internal void SelectColorCountForTest(int count) { ApplyTrayColorCount(count); }

        readonly Button panoramaBtn = AhenkDesignSystem.CreatePrimaryButton("Sahneyi Başlat", AhenkTokens.DefaultAccent);
        readonly Button openBtn = AhenkDesignSystem.CreateSecondaryButton("Studio'yu Aç");
        readonly Button exitBtn = AhenkDesignSystem.CreateSecondaryButton("Çıkış");

        LightSettings boundSettings;
        bool updatingUi;
        bool isExpanded;
        int activeStopIndex;

        public bool IsExpanded { get { return isExpanded; } }
        public string SelectedMonitorLabel { get { var it = monitorBox.SelectedItem as ComboBoxItem; return it != null ? (it.Content as string ?? "") : ""; } }
        public string SelectedMonitorTag { get { var it = monitorBox.SelectedItem as ComboBoxItem; return it != null ? (it.Tag as string ?? "") : ""; } }

        public event Action TogglePlaybackRequested;
        public event Action PreviousRequested;
        public event Action NextRequested;
        public event Action QuickSettingsEdited;
        public event Action<LyricStyleId> LyricStyleChanged;
        public event Action<string> DisplayQuickSelected;
        public event Action<int> OffsetAdjustRequested;
        public event Action OffsetResetRequested;
        public event Action AutoMatchLyricsRequested;
        public event Action OpenLyricsStageRequested;
        public event Action<string, string> DisplayRoleChanged;
        public event Action<string> DisplayQuickActionRequested;
        public event Action StartPanoramaRequested;
        public event Action OpenMainRequested;
        public event Action ExitRequested;

        public TrayFlyoutWindow()
        {
            Title = "Ahenk · Hızlı Kontrol";
            Width = 384;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;

            shell.Padding = new Thickness(16);
            shell.RenderTransform = shellSlideTransform;
            shell.Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.SurfacePrimary, 0.97);
            shell.BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle, 0.85);
            AhenkDesignSystem.ApplyDarkThemeResources(this, AhenkTokens.DefaultAccent);
            Content = shell;

            contentScroll.MaxHeight = Math.Max(360, SystemParameters.WorkArea.Height - 48);
            var root = new StackPanel();
            contentScroll.Content = root;
            shell.Child = contentScroll;

            // Top brand & status bar
            var topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            expandToggleBtn.Padding = new Thickness(9, 4, 9, 4);
            expandToggleBtn.FontSize = 11;
            expandToggleBtn.Click += delegate { SetExpanded(!isExpanded, true); };
            DockPanel.SetDock(expandToggleBtn, Dock.Right);
            topRow.Children.Add(expandToggleBtn);

            var brandLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            brandLeft.Children.Add(AhenkDesignSystem.CreateVectorIcon(AhenkIcons.WaveLogo, 16, AhenkTokens.DefaultAccent, 2.0));
            brandLeft.Children.Add(new TextBlock
            {
                Text = "AHENK",
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
                Margin = new Thickness(6, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            statusDot.Fill = AhenkDesignSystem.FrozenBrush(AhenkTokens.Success);
            statusText.Text = "Hazır";
            statusText.Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary);
            brandLeft.Children.Add(statusDot);
            brandLeft.Children.Add(statusText);
            topRow.Children.Add(brandLeft);
            root.Children.Add(topRow);

            // Track card + transport
            var hdr = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var covBorder = new Border
            {
                Width = 50, Height = 50, CornerRadius = new CornerRadius(10), ClipToBounds = true,
                Margin = new Thickness(0, 0, 10, 0),
                Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.SurfaceElevated),
                Child = coverImg
            };
            Grid.SetColumn(covBorder, 0); hdr.Children.Add(covBorder);

            var meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            meta.Children.Add(titleTxt);
            meta.Children.Add(artistTxt);
            Grid.SetColumn(meta, 1); hdr.Children.Add(meta);

            var tr = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            prevBtn.Margin = new Thickness(0, 0, 4, 0);
            playBtn.Margin = new Thickness(0, 0, 4, 0);
            tr.Children.Add(prevBtn); tr.Children.Add(playBtn); tr.Children.Add(nextBtn);
            Grid.SetColumn(tr, 2); hdr.Children.Add(tr);
            root.Children.Add(hdr);

            // Compact essential controls
            var compactToggles = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            DockPanel.SetDock(wordsToggle, Dock.Right);
            compactToggles.Children.Add(wordsToggle);
            compactToggles.Children.Add(lightsToggle);
            root.Children.Add(compactToggles);

            root.Children.Add(BuildSliderRow("Parlaklık", brightnessSld, briValTxt));

            for (int i = 0; i < LightingEngine.AllModes.Length; i++) modeBox.Items.Add(LightingEngine.AllModes[i]);
            root.Children.Add(BuildComboRow("Efekt", modeBox));
            compactGradientBar.Background = new LinearGradientBrush(AhenkTokens.DefaultAccent, Color.FromRgb(137, 168, 255), 0);
            root.Children.Add(compactGradientBar);

            // Expanded controls: 4-tab compact control center [ Işık | Renk | Sözler | Ekranlar ]
            PopulateColorModes();
            expandedSection.Children.Add(new Border { Height = 1, Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.BorderSubtle, 0.5), Margin = new Thickness(0, 4, 0, 8) });

            var expTabBar = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 8) };
            string[] expTabLabels = new[] { "Işık", "Renk", "Sözler", "Ekranlar" };
            for (int ti = 0; ti < 4; ti++)
            {
                int captured = ti;
                var tb = new Button
                {
                    Content = expTabLabels[ti],
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Padding = new Thickness(4, 5, 4, 5),
                    Margin = new Thickness(ti == 0 ? 0 : 2, 0, ti == 3 ? 0 : 2, 0),
                    BorderThickness = new Thickness(1)
                };
                tb.Click += delegate { SelectExpandedTab(captured); };
                expandedTabBtns[ti] = tb;
                expTabBar.Children.Add(tb);
            }
            expandedSection.Children.Add(expTabBar);

            // Tab 0: Işık
            var tabLight = new StackPanel();
            tabLight.Children.Add(BuildSliderRow("Kalınlık", thicknessSld, thickValTxt));
            tabLight.Children.Add(BuildSliderRow("Parıltı", glowSld, glowValTxt));
            tabLight.Children.Add(BuildSliderRow("Müzik", sensSld, sensValTxt));
            expandedTabPanels[0] = tabLight;
            expandedSection.Children.Add(tabLight);

            // Tab 1: Renk (Renk Modu + Direct 2/3/4/5 Color Count Selector + Dual/Multi Color Wheel)
            var tabColor = new StackPanel();
            tabColor.Children.Add(BuildComboRow("Renk Modu", colorModeBox));

            var cntRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            cntRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            cntRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var cntLbl = new TextBlock { Text = "Renk Sayısı", FontSize = 11.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(cntLbl, 0); cntRow.Children.Add(cntLbl);
            var cntGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
            for (int ci = 0; ci < 4; ci++)
            {
                int countVal = ci + 2; // 2, 3, 4, 5
                var cb = new Button
                {
                    Content = countVal.ToString(),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Padding = new Thickness(4, 3, 4, 3),
                    Margin = new Thickness(ci == 0 ? 0 : 2, 0, ci == 3 ? 0 : 2, 0),
                    BorderThickness = new Thickness(1)
                };
                cb.Click += delegate { ApplyTrayColorCount(countVal); };
                colorCountBtns[ci] = cb;
                cntGrid.Children.Add(cb);
            }
            Grid.SetColumn(cntGrid, 1); cntRow.Children.Add(cntGrid);
            tabColor.Children.Add(cntRow);

            // Interactive Color Wheel(s) + Gradient Strip Editor
            var colorStack = new StackPanel();
            colorStack.Children.Add(gradientStrip);
            wheelsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            wheelsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            wheelsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(colorWheel, 0);
            Grid.SetColumn(secondColorWheel, 2);
            wheelsGrid.Children.Add(colorWheel);
            wheelsGrid.Children.Add(secondColorWheel);
            colorStack.Children.Add(wheelsGrid);
            var hexRow = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var applyHexBtn = AhenkDesignSystem.CreateSecondaryButton("HEX");
            applyHexBtn.Padding = new Thickness(8, 3, 8, 3);
            applyHexBtn.FontSize = 11;
            applyHexBtn.Margin = new Thickness(6, 0, 0, 0);
            applyHexBtn.Click += delegate { ApplyTypedHex(); };
            var hexControls = new StackPanel { Orientation = Orientation.Horizontal };
            hexControls.Children.Add(hexBox);
            hexControls.Children.Add(applyHexBtn);
            DockPanel.SetDock(hexControls, Dock.Right);
            hexRow.Children.Add(hexControls);
            hexRow.Children.Add(ratioInfoTxt);
            colorStack.Children.Add(hexRow);
            colorEditorContainer.Child = colorStack;
            tabColor.Children.Add(colorEditorContainer);
            expandedTabPanels[1] = tabColor;
            expandedSection.Children.Add(tabColor);

            // Tab 2: Sözler (Desktop toggle, searchable 19 styles, font size, sync offset, stage launch)
            var tabLyrics = new StackPanel();
            tabLyrics.Children.Add(trayDesktopLyricsToggle);
            var searchRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            searchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var sLbl = new TextBlock { Text = "Stil Ara", FontSize = 11.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(sLbl, 0); searchRow.Children.Add(sLbl);
            Grid.SetColumn(styleSearchBox, 1); searchRow.Children.Add(styleSearchBox);
            tabLyrics.Children.Add(searchRow);

            PopulateStyleBox("");
            tabLyrics.Children.Add(BuildComboRow("Söz Stili", styleBox));
            tabLyrics.Children.Add(BuildSliderRow("Boyut", trayFontSizeSld, trayFontValTxt));

            var offHdr = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            DockPanel.SetDock(trayOffsetValTxt, Dock.Right);
            trayOffsetValTxt.Text = "Bu şarkı: 0 ms";
            offHdr.Children.Add(trayOffsetValTxt);
            offHdr.Children.Add(new TextBlock { Text = "Senkron (Aktif Şarkı)", FontSize = 11.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary) });
            tabLyrics.Children.Add(offHdr);
            trayOffsetBreakdownTxt.Text = "Bu şarkı: 0 ms  ·  Genel: 0 ms  ·  Toplam: 0 ms";
            tabLyrics.Children.Add(trayOffsetBreakdownTxt);

            var offBtns = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Margin = new Thickness(0, 0, 0, 6) };
            int[] deltas = new[] { -100, -50, 50, 100 };
            for (int di = 0; di < deltas.Length; di++)
            {
                int delta = deltas[di];
                var ob = AhenkDesignSystem.CreateSecondaryButton((delta > 0 ? "+" : "") + delta);
                ob.Padding = new Thickness(2, 3, 2, 3);
                ob.FontSize = 10.5;
                ob.Margin = new Thickness(di == 0 ? 0 : 2, 0, di == 3 ? 0 : 2, 0);
                ob.Click += delegate { if (offsetControlsEnabled && OffsetAdjustRequested != null) OffsetAdjustRequested(delta); };
                trayOffsetButtons[di] = ob;
                offBtns.Children.Add(ob);
            }
            tabLyrics.Children.Add(offBtns);

            var offActions = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 8) };
            var resetOffBtn = AhenkDesignSystem.CreateSecondaryButton("Sıfırla");
            resetOffBtn.FontSize = 11; resetOffBtn.Padding = new Thickness(4, 4, 4, 4); resetOffBtn.Margin = new Thickness(0, 0, 3, 0);
            resetOffBtn.Click += delegate { if (offsetControlsEnabled && OffsetResetRequested != null) OffsetResetRequested(); };
            trayOffsetButtons[4] = resetOffBtn;
            var autoMatchBtn = AhenkDesignSystem.CreateSecondaryButton("Otomatik Eşleştir");
            autoMatchBtn.FontSize = 11; autoMatchBtn.Padding = new Thickness(4, 4, 4, 4); autoMatchBtn.Margin = new Thickness(3, 0, 0, 0);
            autoMatchBtn.Click += delegate { if (AutoMatchLyricsRequested != null) AutoMatchLyricsRequested(); };
            offActions.Children.Add(resetOffBtn);
            offActions.Children.Add(autoMatchBtn);
            tabLyrics.Children.Add(offActions);

            trayOpenLyricsStageBtn.FontSize = 11.5;
            trayOpenLyricsStageBtn.Padding = new Thickness(8, 5, 8, 5);
            trayOpenLyricsStageBtn.Click += delegate { Hide(); if (OpenLyricsStageRequested != null) OpenLyricsStageRequested(); };
            tabLyrics.Children.Add(trayOpenLyricsStageBtn);
            expandedTabPanels[2] = tabLyrics;
            expandedSection.Children.Add(tabLyrics);

            // Tab 3: Ekranlar (Miniature monitor layout map with role toggle + quick actions)
            var tabDisplays = new StackPanel();
            tabDisplays.Children.Add(new TextBlock { Text = "Bağlı Ekranlar (Rol değiştirmek için tıkla)", FontSize = 11, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextMuted), Margin = new Thickness(0, 0, 0, 4) });
            tabDisplays.Children.Add(trayMonitorMapPanel);
            tabDisplays.Children.Add(BuildComboRow("Hedef", monitorBox));
            var dispQuickGrid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(0, 4, 0, 2) };
            string[][] dispActions = new[]
            {
                new[] { "Tümü", "all" },
                new[] { "Birincil", "primary" },
                new[] { "Panorama", "panorama" },
                new[] { "Dual", "dual" },
                new[] { "Ambient", "ambient" },
                new[] { "Durdur", "stop" }
            };
            for (int ai = 0; ai < dispActions.Length; ai++)
            {
                string actTag = dispActions[ai][1];
                var ab = AhenkDesignSystem.CreateSecondaryButton(dispActions[ai][0]);
                ab.FontSize = 10.5;
                ab.Padding = new Thickness(4, 4, 4, 4);
                ab.Margin = new Thickness(2);
                ab.Click += delegate { if (DisplayQuickActionRequested != null) DisplayQuickActionRequested(actTag); };
                dispQuickGrid.Children.Add(ab);
            }
            tabDisplays.Children.Add(dispQuickGrid);
            expandedTabPanels[3] = tabDisplays;
            expandedSection.Children.Add(tabDisplays);

            SelectExpandedTab(1);
            root.Children.Add(expandedSection);

            panoramaBtn.Margin = new Thickness(0, 10, 0, 8);
            root.Children.Add(panoramaBtn);

            var footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(openBtn, 0); footer.Children.Add(openBtn);
            Grid.SetColumn(exitBtn, 2); footer.Children.Add(exitBtn);
            root.Children.Add(footer);

            WireEvents();
        }

        void PopulateColorModes()
        {
            colorModeBox.Items.Add(new ComboBoxItem { Content = "Otomatik (Albüm)", Tag = "AlbumAuto" });
            colorModeBox.Items.Add(new ComboBoxItem { Content = "Özel (Manuel)", Tag = "Custom" });
            colorModeBox.Items.Add(new ComboBoxItem { Content = "Hibrit (Albüm + Özel)", Tag = "Hybrid" });
            colorModeBox.Items.Add(new ComboBoxItem { Content = "Uyarlanabilir", Tag = "Adaptive" });
            colorModeBox.Items.Add(new ComboBoxItem { Content = "Monokrom", Tag = "Monochrome" });
        }

        void WireEvents()
        {
            prevBtn.Click += delegate { if (PreviousRequested != null) PreviousRequested(); };
            playBtn.Click += delegate { if (TogglePlaybackRequested != null) TogglePlaybackRequested(); };
            nextBtn.Click += delegate { if (NextRequested != null) NextRequested(); };
            panoramaBtn.Click += delegate { Hide(); if (StartPanoramaRequested != null) StartPanoramaRequested(); };
            openBtn.Click += delegate { Hide(); if (OpenMainRequested != null) OpenMainRequested(); };
            exitBtn.Click += delegate { Hide(); if (ExitRequested != null) ExitRequested(); };

            // Granular mutations: each control modifies ONLY its own setting field (never corrupts ColorMode!)
            lightsToggle.Click += delegate { MutateSettings(s => { s.LightsEnabled = lightsToggle.IsChecked == true; }); };
            wordsToggle.Click += delegate { MutateSettings(s => { s.WordsEnabled = wordsToggle.IsChecked == true; }); };
            trayDesktopLyricsToggle.Click += delegate { MutateSettings(s => { s.WordsEnabled = trayDesktopLyricsToggle.IsChecked == true; }); };
            styleSearchBox.TextChanged += delegate { PopulateStyleBox(styleSearchBox.Text); };
            trayFontSizeSld.ValueChanged += delegate
            {
                int sz = (int)Math.Round(trayFontSizeSld.Value);
                trayFontValTxt.Text = sz + " pt";
                MutateSettings(s => { s.LyricSize = sz; });
            };
            brightnessSld.ValueChanged += delegate
            {
                briValTxt.Text = ((int)Math.Round(brightnessSld.Value)) + "%";
                MutateSettings(s => { s.Brightness = brightnessSld.Value; });
            };
            thicknessSld.ValueChanged += delegate
            {
                thickValTxt.Text = ((int)Math.Round(thicknessSld.Value)) + " px";
                MutateSettings(s => { s.Thickness = thicknessSld.Value; });
            };
            glowSld.ValueChanged += delegate
            {
                glowValTxt.Text = ((int)Math.Round(glowSld.Value)) + "%";
                MutateSettings(s => { s.GlowIntensity = glowSld.Value; });
            };
            sensSld.ValueChanged += delegate
            {
                sensValTxt.Text = ((int)Math.Round(sensSld.Value)) + "%";
                MutateSettings(s => { s.Sensitivity = sensSld.Value; });
            };
            modeBox.SelectionChanged += delegate
            {
                if (modeBox.SelectedItem == null) return;
                string m = modeBox.SelectedItem.ToString();
                MutateSettings(s => { s.Mode = LightSettings.NormalizeMode(m); });
            };
            colorModeBox.SelectionChanged += delegate
            {
                var it = colorModeBox.SelectedItem as ComboBoxItem;
                if (it == null) return;
                string cm = LightSettings.NormalizeColorMode(it.Tag as string, false);
                MutateSettings(s =>
                {
                    s.ColorMode = cm;
                    s.Album = string.Equals(cm, "AlbumAuto", StringComparison.OrdinalIgnoreCase);
                });
                UpdateColorEditorVisibility();
            };

            gradientStrip.SelectedStopChanged += idx =>
            {
                activeStopIndex = idx;
                NormalizeActiveStopIndex();
                SyncColorWheelToStop();
                UpdateRatioInfo();
            };
            gradientStrip.StopPositionChanged += (idx, pos) =>
            {
                MutateSettings(s =>
                {
                    s.CustomStopPositions = true;
                    SetStopPosition(s, idx, pos);
                });
                UpdateRatioInfo();
            };
            colorWheel.ColorChanged += col =>
            {
                NormalizeActiveStopIndex();
                if (boundSettings != null && boundSettings.ColorCount == 2) activeStopIndex = 0;
                string hex = ColorScience.ToHex(col);
                hexBox.Text = hex;
                MutateSettings(s =>
                {
                    int cnt = Math.Max(1, Math.Min(5, s.ColorCount));
                    int safeIdx = Math.Max(0, Math.Min(cnt - 1, activeStopIndex));
                    activeStopIndex = safeIdx;
                    SetStopHex(s, safeIdx, hex);
                    if (string.Equals(s.ColorMode, "AlbumAuto", StringComparison.OrdinalIgnoreCase))
                    {
                        s.ColorMode = "Custom";
                        s.Album = false;
                        SelectComboTag(colorModeBox, "Custom");
                    }
                    gradientStrip.RefreshFromSettings(s, null);
                });
                UpdateRatioInfo();
            };
            secondColorWheel.ColorChanged += col =>
            {
                activeStopIndex = 1;
                string hex = ColorScience.ToHex(col);
                hexBox.Text = hex;
                MutateSettings(s =>
                {
                    SetStopHex(s, 1, hex);
                    if (string.Equals(s.ColorMode, "AlbumAuto", StringComparison.OrdinalIgnoreCase))
                    {
                        s.ColorMode = "Custom";
                        s.Album = false;
                        SelectComboTag(colorModeBox, "Custom");
                    }
                    gradientStrip.RefreshFromSettings(s, null);
                });
                UpdateRatioInfo();
            };
            hexBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) { ApplyTypedHex(); e.Handled = true; } };

            styleBox.SelectionChanged += delegate
            {
                var item = styleBox.SelectedItem as ComboBoxItem;
                if (!updatingUi && item != null && LyricStyleChanged != null)
                    LyricStyleChanged((LyricStyleId)item.Tag);
            };
            monitorBox.SelectionChanged += delegate
            {
                var item = monitorBox.SelectedItem as ComboBoxItem;
                if (!updatingUi && item != null && DisplayQuickSelected != null)
                    DisplayQuickSelected(item.Tag as string);
            };

            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    Hide();
                }
            };
            Deactivated += delegate
            {
                // Do not close prematurely if a dropdown popup is currently open.
                if (modeBox.IsDropDownOpen || colorModeBox.IsDropDownOpen || styleBox.IsDropDownOpen || monitorBox.IsDropDownOpen)
                    return;
                Hide();
            };
        }

        void MutateSettings(Action<LightSettings> apply)
        {
            if (updatingUi || boundSettings == null || apply == null) return;
            apply(boundSettings);
            if (QuickSettingsEdited != null) QuickSettingsEdited();
        }

        public void SetExpanded(bool expanded, bool persist)
        {
            isExpanded = expanded;
            expandedSection.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            expandToggleBtn.Content = expanded ? "Kompakt ⌃" : "Genişlet ⌄";
            if (expanded)
            {
                UpdateColorEditorVisibility();
                SyncColorWheelToStop();
                if (boundSettings != null) gradientStrip.RefreshFromSettings(boundSettings, null);
                UpdateRatioInfo();
            }
            if (persist && boundSettings != null && !updatingUi)
            {
                boundSettings.TrayExpanded = expanded;
                if (QuickSettingsEdited != null) QuickSettingsEdited();
            }
            if (IsVisible)
            {
                UpdateLayout();
                PositionNearCursor();
            }
        }

        void UpdateColorEditorVisibility()
        {
            if (boundSettings == null) return;
            string cm = LightSettings.NormalizeColorMode(boundSettings.ColorMode, boundSettings.Album);
            bool showManualEditor = !string.Equals(cm, "AlbumAuto", StringComparison.OrdinalIgnoreCase);
            colorEditorContainer.Visibility = showManualEditor ? Visibility.Visible : Visibility.Collapsed;
            bool dualWheel = showManualEditor && boundSettings.ColorCount == 2;
            secondColorWheel.Visibility = dualWheel ? Visibility.Visible : Visibility.Collapsed;
            colorWheel.LayoutTransform = dualWheel ? new ScaleTransform(0.86, 0.86) : Transform.Identity;
            secondColorWheel.LayoutTransform = dualWheel ? new ScaleTransform(0.86, 0.86) : Transform.Identity;
        }

        void PopulateStyleBox(string filter)
        {
            string q = (filter ?? "").Trim();
            LyricStyleId? curSel = null;
            var curIt = styleBox.SelectedItem as ComboBoxItem;
            if (curIt != null && curIt.Tag is LyricStyleId) curSel = (LyricStyleId)curIt.Tag;
            else if (boundSettings != null) curSel = LyricFrameContext.ParseStyle(boundSettings.LyricStyle);

            bool prevUpdating = updatingUi;
            updatingUi = true;
            try
            {
                styleBox.Items.Clear();
                int selIdx = -1;
                for (int i = 0; i < LyricFrameContext.AllStyleIds.Length; i++)
                {
                    var id = LyricFrameContext.AllStyleIds[i];
                    string name = LyricFrameContext.GetStyleDisplayName(id);
                    if (q.Length > 0 && name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 && id.ToString().IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    int idx = styleBox.Items.Add(new ComboBoxItem { Content = name, Tag = id });
                    if (curSel.HasValue && curSel.Value == id) selIdx = idx;
                }
                if (selIdx >= 0) styleBox.SelectedIndex = selIdx;
                else if (styleBox.Items.Count > 0) styleBox.SelectedIndex = 0;
            }
            finally { updatingUi = prevUpdating; }
        }

        void SelectExpandedTab(int idx)
        {
            if (idx < 0 || idx >= 4) idx = 0;
            activeExpandedTab = idx;
            for (int i = 0; i < 4; i++)
            {
                if (expandedTabPanels[i] != null)
                    expandedTabPanels[i].Visibility = i == idx ? Visibility.Visible : Visibility.Collapsed;
                if (expandedTabBtns[i] != null)
                {
                    bool sel = i == idx;
                    expandedTabBtns[i].Background = AhenkDesignSystem.FrozenBrush(sel ? AhenkTokens.DefaultAccent : AhenkTokens.SurfaceElevated, sel ? 0.22 : 0.85);
                    expandedTabBtns[i].Foreground = AhenkDesignSystem.FrozenBrush(sel ? AhenkTokens.DefaultAccent : AhenkTokens.TextSecondary);
                    expandedTabBtns[i].BorderBrush = AhenkDesignSystem.FrozenBrush(sel ? AhenkTokens.DefaultAccent : AhenkTokens.BorderSubtle, sel ? 0.55 : 0.35);
                }
            }
            // Dynamically re-measure and clamp inside current monitor WorkingArea when tab height changes (e.g. Lyrics -> Color)
            if (IsVisible)
            {
                UpdateLayout();
                ClampToCurrentMonitorWorkArea();
            }
        }

        internal void ClampToCurrentMonitorWorkArea()
        {
            var cur = System.Windows.Forms.Control.MousePosition;
            var scr = System.Windows.Forms.Screen.FromPoint(cur);
            double sx, sy;
            GetTargetMonitorDpiScale(cur, out sx, out sy);
            double waLeft = scr.WorkingArea.Left / sx;
            double waTop = scr.WorkingArea.Top / sy;
            double waRight = scr.WorkingArea.Right / sx;
            double waBottom = scr.WorkingArea.Bottom / sy;
            double availH = Math.Max(260.0, waBottom - waTop - 24.0);
            contentScroll.MaxHeight = Math.Max(240.0, availH - 32.0);
            Measure(new Size(Width, availH));
            double h = Math.Min(availH, DesiredSize.Height > 40 ? DesiredSize.Height : (ActualHeight > 40 ? ActualHeight : 480));
            if (Left < -10000 || Top < -10000) return; // Keep offscreen test coordinates untouched
            if (Top + h > waBottom - 8.0) Top = Math.Max(waTop + 8.0, waBottom - h - 8.0);
            if (Top < waTop + 8.0) Top = waTop + 8.0;
            if (Left + Width > waRight - 8.0) Left = Math.Max(waLeft + 8.0, waRight - Width - 8.0);
            if (Left < waLeft + 8.0) Left = waLeft + 8.0;
        }

        public void SetOffsetAvailability(bool enabled, string disabledReason)
        {
            offsetControlsEnabled = enabled;
            for (int i = 0; i < trayOffsetButtons.Length; i++)
                if (trayOffsetButtons[i] != null) trayOffsetButtons[i].IsEnabled = enabled;
            if (!enabled)
            {
                trayOffsetValTxt.Text = "Bekleniyor";
                trayOffsetBreakdownTxt.Text = string.IsNullOrWhiteSpace(disabledReason)
                    ? "Senkronizasyon için zamanlı sözler gerekli."
                    : disabledReason;
            }
            else
            {
                SetOffsetBreakdown(lastGlobalOffsetMs, lastDeviceOffsetMs, lastTrackOffsetMs, boundTrackKey);
            }
        }

        public void SetOffsetBreakdown(int globalMs, int deviceMs, int trackMs, string trackKey)
        {
            lastGlobalOffsetMs = globalMs;
            lastDeviceOffsetMs = deviceMs;
            lastTrackOffsetMs = trackMs;
            if (trackKey != null) boundTrackKey = trackKey;
            if (!offsetControlsEnabled) return;
            int total = globalMs + deviceMs + trackMs;
            trayOffsetValTxt.Text = "Bu şarkı: " + FormatSignedMs(trackMs);
            trayOffsetBreakdownTxt.Text = string.Format("Bu şarkı: {0}  ·  Genel: {1}  ·  Toplam: {2}",
                FormatSignedMs(trackMs), FormatSignedMs(globalMs), FormatSignedMs(total));
        }

        public void SetCurrentOffsetDisplay(int offsetMs)
        {
            SetOffsetBreakdown(lastGlobalOffsetMs, lastDeviceOffsetMs, offsetMs, boundTrackKey);
        }

        static string FormatSignedMs(int ms)
        {
            return (ms > 0 ? "+" : "") + ms + " ms";
        }

        internal int FilteredStyleCountForTest { get { return styleBox.Items.Count; } }
        internal void SetStyleSearchForTest(string q) { styleSearchBox.Text = q ?? ""; }
        internal int MonitorMapCardCountForTest { get { return trayMonitorMapPanel.Children.Count; } }
        internal string GetMonitorCardRoleLabelForTest(int idx)
        {
            if (idx < 0 || idx >= trayMonitorMapPanel.Children.Count) return "";
            var btn = trayMonitorMapPanel.Children[idx] as Button;
            var sp = btn != null ? btn.Content as StackPanel : null;
            var tb = sp != null && sp.Children.Count >= 2 ? sp.Children[1] as TextBlock : null;
            return tb != null ? (tb.Text ?? "") : "";
        }
        internal bool MonitorCardRoleLabelWrapsWithoutTruncationForTest(int idx)
        {
            if (idx < 0 || idx >= trayMonitorMapPanel.Children.Count) return false;
            var btn = trayMonitorMapPanel.Children[idx] as Button;
            var sp = btn != null ? btn.Content as StackPanel : null;
            var tb = sp != null && sp.Children.Count >= 2 ? sp.Children[1] as TextBlock : null;
            return tb != null && tb.TextWrapping == TextWrapping.Wrap && tb.TextTrimming == TextTrimming.None;
        }

        void ApplyTrayColorCount(int count)
        {
            int clamped = Math.Max(2, Math.Min(5, count));
            MutateSettings(s =>
            {
                s.ColorCount = clamped;
                if (string.Equals(s.ColorMode, "AlbumAuto", StringComparison.OrdinalIgnoreCase))
                {
                    s.ColorMode = "Custom";
                    s.Album = false;
                    SelectComboTag(colorModeBox, "Custom");
                }
            });
            NormalizeActiveStopIndex();
            UpdateColorCountButtons();
            UpdateColorEditorVisibility();
            if (boundSettings != null) gradientStrip.RefreshFromSettings(boundSettings, null);
            SyncColorWheelToStop();
            UpdateRatioInfo();
            RefreshCompactGradientPreview();
        }

        void UpdateColorCountButtons()
        {
            int cur = boundSettings != null ? Math.Max(1, Math.Min(5, boundSettings.ColorCount)) : 2;
            for (int i = 0; i < 4; i++)
            {
                if (colorCountBtns[i] == null) continue;
                bool sel = (i + 2) == cur;
                colorCountBtns[i].Background = AhenkDesignSystem.FrozenBrush(sel ? AhenkTokens.DefaultAccent : AhenkTokens.SurfaceElevated, sel ? 0.24 : 0.85);
                colorCountBtns[i].Foreground = AhenkDesignSystem.FrozenBrush(sel ? AhenkTokens.DefaultAccent : AhenkTokens.TextSecondary);
                colorCountBtns[i].BorderBrush = AhenkDesignSystem.FrozenBrush(sel ? AhenkTokens.DefaultAccent : AhenkTokens.BorderSubtle, sel ? 0.6 : 0.35);
            }
        }

        void RefreshCompactGradientPreview()
        {
            if (boundSettings == null) return;
            Color c1, c2;
            if (!ColorScience.TryParseHex(boundSettings.CustomColor, out c1)) c1 = AhenkTokens.DefaultAccent;
            if (!ColorScience.TryParseHex(boundSettings.SecondColor, out c2)) c2 = Color.FromRgb(137, 168, 255);
            var lg = new LinearGradientBrush(c1, c2, 0);
            lg.Freeze();
            compactGradientBar.Background = lg;
        }

        void NormalizeActiveStopIndex()
        {
            int cnt = boundSettings != null ? Math.Max(1, Math.Min(5, boundSettings.ColorCount)) : 2;
            if (activeStopIndex < 0) activeStopIndex = 0;
            if (activeStopIndex >= cnt) activeStopIndex = cnt - 1;
        }

        void ApplyTypedHex()
        {
            NormalizeActiveStopIndex();
            Color parsed;
            if (!ColorScience.TryParseHex(hexBox.Text, out parsed))
            {
                SyncColorWheelToStop();
                return;
            }
            bool dual = boundSettings != null && boundSettings.ColorCount == 2;
            if (dual && activeStopIndex == 1) secondColorWheel.SetColor(parsed);
            else colorWheel.SetColor(parsed);
            MutateSettings(s =>
            {
                int cnt = Math.Max(1, Math.Min(5, s.ColorCount));
                int safeIdx = Math.Max(0, Math.Min(cnt - 1, activeStopIndex));
                activeStopIndex = safeIdx;
                SetStopHex(s, safeIdx, ColorScience.ToHex(parsed));
                gradientStrip.RefreshFromSettings(s, null);
            });
            UpdateRatioInfo();
        }

        void SyncColorWheelToStop()
        {
            if (boundSettings == null) return;
            NormalizeActiveStopIndex();
            bool dual = boundSettings.ColorCount == 2;
            Color c1;
            if (!ColorScience.TryParseHex(GetStopHex(boundSettings, dual ? 0 : activeStopIndex), out c1)) c1 = AhenkTokens.DefaultAccent;
            colorWheel.SetColor(c1);
            if (dual)
            {
                Color c2;
                if (!ColorScience.TryParseHex(boundSettings.SecondColor, out c2)) c2 = Color.FromRgb(148, 122, 255);
                secondColorWheel.SetColor(c2);
                hexBox.Text = ColorScience.ToHex(activeStopIndex == 1 ? c2 : c1);
            }
            else
            {
                hexBox.Text = ColorScience.ToHex(c1);
            }
        }

        internal int ActiveColorIndexForTest { get { NormalizeActiveStopIndex(); return activeStopIndex; } }
        internal void SelectColorStopForTest(int idx) { activeStopIndex = idx; NormalizeActiveStopIndex(); SyncColorWheelToStop(); UpdateRatioInfo(); }
        internal void ApplyHexForTest(string hex) { hexBox.Text = hex; ApplyTypedHex(); }

        /// <summary>
        /// Updates only live playback metadata (cover, title, artist, play/pause) while tray is open,
        /// without resetting any slider, dropdown, or HEX input the user may be editing.
        /// </summary>
        public void UpdateLiveTrackState(PlaybackSnapshot snap)
        {
            if (snap == null) return;
            boundTrackKey = snap.Key ?? "";
            coverImg.Source = snap.Cover;
            titleTxt.Text = string.IsNullOrWhiteSpace(snap.Title) ? "Spotify bekleniyor" : snap.Title;
            artistTxt.Text = string.IsNullOrWhiteSpace(snap.Artist) ? "Ahenk" : snap.Artist;
            playBtn.Content = AhenkDesignSystem.CreateVectorIcon(snap.IsPlaying ? AhenkIcons.Pause : AhenkIcons.Play, 13, AhenkTokens.TextPrimary);
            prevBtn.IsEnabled = snap.CanSkipPrevious;
            nextBtn.IsEnabled = snap.CanSkipNext;
            statusDot.Fill = AhenkDesignSystem.FrozenBrush(snap.IsPlaying ? AhenkTokens.Success : AhenkTokens.TextMuted);
            statusText.Text = snap.IsPlaying ? "Aktif" : "Beklemede";
        }

        void UpdateRatioInfo()
        {
            if (boundSettings == null) { ratioInfoTxt.Text = ""; return; }
            NormalizeActiveStopIndex();
            UpdateColorCountButtons();
            RefreshCompactGradientPreview();
            int cnt = Math.Max(1, Math.Min(5, boundSettings.ColorCount));
            if (cnt == 2)
            {
                double w1 = Math.Max(1.0, boundSettings.Color1Weight);
                double w2 = Math.Max(1.0, boundSettings.Color2Weight);
                int p1 = (int)Math.Round(100.0 * w1 / (w1 + w2));
                ratioInfoTxt.Text = string.Format("Renk {0}/{1} · %{2} / %{3}", activeStopIndex + 1, cnt, p1, 100 - p1);
            }
            else
            {
                ratioInfoTxt.Text = string.Format("Seçili durak: Renk {0} / {1}", activeStopIndex + 1, cnt);
            }
        }

        static string GetStopHex(LightSettings s, int idx)
        {
            switch (idx)
            {
                case 0: return s.CustomColor ?? "#89E8D2";
                case 1: return s.SecondColor ?? "#8B80F9";
                case 2: return s.Color3 ?? "#FFA975";
                case 3: return s.Color4 ?? "#FF6B9D";
                default: return s.Color5 ?? "#68C8FF";
            }
        }

        static void SetStopHex(LightSettings s, int idx, string hex)
        {
            switch (idx)
            {
                case 0: s.CustomColor = hex; break;
                case 1: s.SecondColor = hex; break;
                case 2: s.Color3 = hex; break;
                case 3: s.Color4 = hex; break;
                default: s.Color5 = hex; break;
            }
        }

        static void SetStopPosition(LightSettings s, int idx, double pos)
        {
            double clamped = Math.Max(0.0, Math.Min(100.0, pos));
            switch (idx)
            {
                case 0: s.Color1Position = clamped; break;
                case 1: s.Color2Position = clamped; break;
                case 2: s.Color3Position = clamped; break;
                case 3: s.Color4Position = clamped; break;
                default: s.Color5Position = clamped; break;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WinPoint { public int X; public int Y; }

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromPoint(WinPoint pt, uint dwFlags);

        [DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        void GetTargetMonitorDpiScale(System.Drawing.Point cur, out double sx, out double sy)
        {
            try
            {
                IntPtr hMon = MonitorFromPoint(new WinPoint { X = cur.X, Y = cur.Y }, 2); // MONITOR_DEFAULTTONEAREST
                if (hMon != IntPtr.Zero)
                {
                    uint dx, dy;
                    if (GetDpiForMonitor(hMon, 0, out dx, out dy) == 0 && dx >= 72 && dy >= 72)
                    {
                        sx = dx / 96.0;
                        sy = dy / 96.0;
                        return;
                    }
                }
            }
            catch (Exception) { }
            var dpi = VisualTreeHelper.GetDpi(this);
            sx = dpi.DpiScaleX > 0.1 ? dpi.DpiScaleX : 1.0;
            sy = dpi.DpiScaleY > 0.1 ? dpi.DpiScaleY : 1.0;
        }

        internal static Rect ComputePlacementRect(
            Point cursorPx,
            Rect workAreaPx,
            double dpiScaleX,
            double dpiScaleY,
            double panelDipW,
            double panelDipH)
        {
            double sx = dpiScaleX > 0.1 ? dpiScaleX : 1.0;
            double sy = dpiScaleY > 0.1 ? dpiScaleY : 1.0;
            double waLeft = workAreaPx.Left / sx;
            double waTop = workAreaPx.Top / sy;
            double waRight = workAreaPx.Right / sx;
            double waBottom = workAreaPx.Bottom / sy;
            double curX = cursorPx.X / sx;
            double curY = cursorPx.Y / sy;

            double availW = Math.Max(260.0, waRight - waLeft - 24.0);
            double availH = Math.Max(220.0, waBottom - waTop - 24.0);
            double w = Math.Min(panelDipW, availW);
            double h = Math.Min(panelDipH, availH);

            double x = Math.Max(waLeft + 12.0, Math.Min(waRight - w - 12.0, curX - w * 0.5));
            double y = (curY < (waTop + waBottom) * 0.5)
                ? Math.Min(waBottom - h - 12.0, waTop + 12.0)
                : Math.Max(waTop + 12.0, waBottom - h - 12.0);
            if (y + h > waBottom - 8.0) y = Math.Max(waTop + 8.0, waBottom - h - 8.0);
            if (x + w > waRight - 8.0) x = Math.Max(waLeft + 8.0, waRight - w - 8.0);
            return new Rect(x, y, w, h);
        }

        public void PositionNearCursor()
        {
            var cur = System.Windows.Forms.Control.MousePosition;
            var scr = System.Windows.Forms.Screen.FromPoint(cur);
            double sx, sy;
            GetTargetMonitorDpiScale(cur, out sx, out sy);

            double waTop = scr.WorkingArea.Top / sy;
            double waBottom = scr.WorkingArea.Bottom / sy;
            double availH = Math.Max(260.0, waBottom - waTop - 24.0);
            contentScroll.MaxHeight = Math.Max(240.0, availH - 32.0);
            if (ActualHeight <= 40 || ActualHeight > availH)
            {
                Measure(new Size(Width, availH));
                Arrange(new Rect(0, 0, Width, Math.Min(DesiredSize.Height, availH)));
            }
            double h = Math.Min(availH, ActualHeight > 40 ? ActualHeight : (DesiredSize.Height > 40 ? DesiredSize.Height : (isExpanded ? 620 : 310)));

            var waPx = new Rect(scr.WorkingArea.Left, scr.WorkingArea.Top, scr.WorkingArea.Width, scr.WorkingArea.Height);
            var placed = ComputePlacementRect(new Point(cur.X, cur.Y), waPx, sx, sy, Width, h);
            Left = placed.Left;
            Top = placed.Top;
            AhenkMotion.AnimateWindowFadeIn(this, boundSettings != null && boundSettings.ReducedMotion);
        }

        public void SyncState(PlaybackSnapshot snap, LightSettings s, IList<DisplayDescriptor> displays)
        {
            updatingUi = true;
            try
            {
                boundSettings = s;
                if (snap != null)
                {
                    boundTrackKey = snap.Key ?? "";
                    coverImg.Source = snap.Cover;
                    titleTxt.Text = string.IsNullOrWhiteSpace(snap.Title) ? "Spotify bekleniyor" : snap.Title;
                    artistTxt.Text = string.IsNullOrWhiteSpace(snap.Artist) ? "Ahenk" : snap.Artist;
                    playBtn.Content = AhenkDesignSystem.CreateVectorIcon(snap.IsPlaying ? AhenkIcons.Pause : AhenkIcons.Play, 13, AhenkTokens.TextPrimary);
                    prevBtn.IsEnabled = snap.CanSkipPrevious;
                    nextBtn.IsEnabled = snap.CanSkipNext;
                    bool playing = snap.IsPlaying;
                    statusDot.Fill = AhenkDesignSystem.FrozenBrush(playing ? AhenkTokens.Success : AhenkTokens.TextMuted);
                    statusText.Text = playing ? "Aktif" : "Beklemede";
                }
                if (s != null)
                {
                    lightsToggle.IsChecked = s.LightsEnabled;
                    wordsToggle.IsChecked = s.WordsEnabled;
                    trayDesktopLyricsToggle.IsChecked = s.WordsEnabled;
                    double szPt = LightSettings.NormalizeLyricSize(s.LyricSize);
                    trayFontSizeSld.Value = szPt;
                    trayFontValTxt.Text = ((int)Math.Round(szPt)) + " pt";
                    SetOffsetBreakdown(s.GlobalLyricOffsetMs, lastDeviceOffsetMs, lastTrackOffsetMs, boundTrackKey);
                    brightnessSld.Value = s.Brightness;
                    thicknessSld.Value = s.Thickness;
                    glowSld.Value = s.GlowIntensity;
                    sensSld.Value = s.Sensitivity;
                    briValTxt.Text = ((int)Math.Round(s.Brightness)) + "%";
                    thickValTxt.Text = ((int)Math.Round(s.Thickness)) + " px";
                    glowValTxt.Text = ((int)Math.Round(s.GlowIntensity)) + "%";
                    sensValTxt.Text = ((int)Math.Round(s.Sensitivity)) + "%";
                    modeBox.SelectedItem = s.Mode;

                    string normColorMode = LightSettings.NormalizeColorMode(s.ColorMode, s.Album);
                    SelectComboTag(colorModeBox, normColorMode);

                    var curStyle = LyricFrameContext.ParseStyle(s.LyricStyle);
                    for (int i = 0; i < styleBox.Items.Count; i++)
                    {
                        var it = styleBox.Items[i] as ComboBoxItem;
                        if (it != null && (LyricStyleId)it.Tag == curStyle) { styleBox.SelectedIndex = i; break; }
                    }

                    SetExpanded(s.TrayExpanded, false);
                    gradientStrip.RefreshFromSettings(s, null);
                    SyncColorWheelToStop();
                    UpdateRatioInfo();
                }

                PopulateDisplaySelector(s, displays);
            }
            finally { updatingUi = false; }
        }

        void PopulateDisplaySelector(LightSettings s, IList<DisplayDescriptor> displays)
        {
            lastDisplays = displays;
            trayMonitorMapPanel.Children.Clear();
            var list = displays ?? DisplayTopology.EnumerateLive();
            string[] roleCycle = LightSettings.CanonicalQuickMonitorRoles;
            for (int mi = 0; mi < list.Count; mi++)
            {
                var d = list[mi];
                string devId = d.DeviceId;
                bool isAuto;
                string resolvedRole = MultiDisplayCoordinator.PreviewEffectiveRoleForDisplay(list, s, devId, out isAuto);
                bool isDisabled = LightSettings.IsDisabledMonitorRole(resolvedRole);
                string roleDisplay = isAuto
                    ? ("Otomatik · " + LightSettings.GetMonitorRoleLabelTr(resolvedRole))
                    : LightSettings.GetMonitorRoleLabelTr(resolvedRole);
                var cardBtn = new Button
                {
                    Width = d.IsPortrait ? 78 : 104,
                    Height = d.IsPortrait ? 62 : 52,
                    Margin = new Thickness(0, 0, 6, 4),
                    Padding = new Thickness(4),
                    Background = AhenkDesignSystem.FrozenBrush(isDisabled ? AhenkTokens.BgDeep : (d.IsPrimary ? AhenkTokens.DefaultAccent : AhenkTokens.SurfaceElevated), isDisabled ? 0.55 : (d.IsPrimary ? 0.22 : 0.88)),
                    BorderBrush = AhenkDesignSystem.FrozenBrush(isDisabled ? AhenkTokens.BorderSubtle : (d.IsPrimary ? AhenkTokens.DefaultAccent : AhenkTokens.BorderSubtle), isDisabled ? 0.30 : 0.65),
                    BorderThickness = new Thickness(1)
                };
                var cardStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                cardStack.Children.Add(new TextBlock
                {
                    Text = "Ekran " + d.MonitorNumber + (d.IsPortrait ? " ▯" : " ▭"),
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = AhenkDesignSystem.FrozenBrush(isDisabled ? AhenkTokens.TextMuted : AhenkTokens.TextPrimary),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                var roleLbl = new TextBlock
                {
                    Text = roleDisplay,
                    FontSize = 9.0,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    Foreground = AhenkDesignSystem.FrozenBrush(isDisabled ? AhenkTokens.TextMuted : AhenkTokens.DefaultAccent),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                cardStack.Children.Add(roleLbl);
                cardBtn.Content = cardStack;
                cardBtn.Click += delegate
                {
                    if (boundSettings == null) return;
                    if (boundSettings.StudioRoles == null) boundSettings.StudioRoles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    string curR = boundSettings.GetActiveModeMonitorRole(devId);
                    int nextIdx = 0;
                    if (!string.IsNullOrEmpty(curR))
                    {
                        for (int ri = 0; ri < roleCycle.Length; ri++)
                            if (string.Equals(roleCycle[ri], curR, StringComparison.OrdinalIgnoreCase)) { nextIdx = (ri + 1) % roleCycle.Length; break; }
                    }
                    string nextR = roleCycle[nextIdx];
                    boundSettings.SetCanonicalMonitorRole(devId, nextR);
                    bool nextDisabled = LightSettings.IsDisabledMonitorRole(nextR);
                    roleLbl.Text = LightSettings.GetMonitorRoleLabelTr(nextR);
                    roleLbl.Foreground = AhenkDesignSystem.FrozenBrush(nextDisabled ? AhenkTokens.TextMuted : AhenkTokens.DefaultAccent);
                    cardBtn.Background = AhenkDesignSystem.FrozenBrush(nextDisabled ? AhenkTokens.BgDeep : (d.IsPrimary ? AhenkTokens.DefaultAccent : AhenkTokens.SurfaceElevated), nextDisabled ? 0.55 : (d.IsPrimary ? 0.22 : 0.88));
                    if (DisplayRoleChanged != null) DisplayRoleChanged(devId, nextR);
                    if (QuickSettingsEdited != null) QuickSettingsEdited();
                };
                trayMonitorMapPanel.Children.Add(cardBtn);
            }

            monitorBox.Items.Clear();
            int totalConnected = displays != null ? displays.Count : 0;
            int selectedCount = 0;
            if (s != null && s.SelectedDisplayIds != null && s.SelectedDisplayIds.Count > 0 && displays != null)
            {
                for (int i = 0; i < displays.Count; i++)
                {
                    if (s.SelectedDisplayIds.Contains(displays[i].DeviceId))
                        selectedCount++;
                }
            }
            if (selectedCount == 0 && totalConnected > 0 && (s == null || !s.PanoramaSelectionCleared))
                selectedCount = totalConnected;

            string allLabel = (selectedCount > 0 && selectedCount < totalConnected)
                ? string.Format("{0} ekran seçili (/{1})", selectedCount, totalConnected)
                : string.Format("Tüm ekranlar · {0}", Math.Max(1, totalConnected));
            monitorBox.Items.Add(new ComboBoxItem { Content = allLabel, Tag = "all" });

            string targetTag = (s != null && !string.IsNullOrWhiteSpace(s.Display)) ? s.Display : "all";
            bool wantPrimary = string.Equals(targetTag, "primary", StringComparison.OrdinalIgnoreCase);
            int matchedIndex = -1;
            if (string.Equals(targetTag, "all", StringComparison.OrdinalIgnoreCase))
                matchedIndex = 0;

            if (displays != null)
            {
                for (int i = 0; i < displays.Count; i++)
                {
                    var d = displays[i];
                    string name = string.IsNullOrWhiteSpace(d.FriendlyName) ? ("Ekran " + d.MonitorNumber) : d.FriendlyName;
                    string prefix = d.IsPrimary ? "Ana ekran" : (d.IsPortrait ? "Dikey ekran" : ("Ekran " + d.MonitorNumber));
                    string label = string.Format("{0} · {1}", prefix, name);
                    monitorBox.Items.Add(new ComboBoxItem { Content = label, Tag = d.DeviceId });
                    if (string.Equals(targetTag, d.DeviceId, StringComparison.OrdinalIgnoreCase)
                        || (wantPrimary && d.IsPrimary))
                        matchedIndex = i + 1;
                }
            }

            // Safe fallback if previously selected display was disconnected
            if (matchedIndex < 0)
            {
                int primaryIdx = 0;
                if (displays != null)
                {
                    for (int i = 0; i < displays.Count; i++)
                    {
                        if (displays[i].IsPrimary) { primaryIdx = i + 1; break; }
                    }
                }
                matchedIndex = totalConnected == 1 ? primaryIdx : 0;
            }
            monitorBox.SelectedIndex = matchedIndex;
        }

        // Backward-compatible helper for callers/tests inspecting current edited state without overwriting unrelated fields.
        public void ReadEditedValues(LightSettings s)
        {
            if (s == null) return;
            s.LightsEnabled = lightsToggle.IsChecked == true;
            s.WordsEnabled = wordsToggle.IsChecked == true;
            s.Brightness = brightnessSld.Value;
            s.Thickness = thicknessSld.Value;
            s.GlowIntensity = glowSld.Value;
            s.Sensitivity = sensSld.Value;
            if (modeBox.SelectedItem != null) s.Mode = LightSettings.NormalizeMode(modeBox.SelectedItem.ToString());
            var cmItem = colorModeBox.SelectedItem as ComboBoxItem;
            if (cmItem != null && cmItem.Tag is string)
            {
                string cm = LightSettings.NormalizeColorMode((string)cmItem.Tag, s.Album);
                s.ColorMode = cm;
                s.Album = string.Equals(cm, "AlbumAuto", StringComparison.OrdinalIgnoreCase);
            }
        }

        // Granular test helpers so unit tests can simulate single control edits directly
        internal void SimulateBrightnessEdit(double val) { brightnessSld.Value = val; }
        internal void SimulateGlowEdit(double val) { glowSld.Value = val; }
        internal void SimulateThicknessEdit(double val) { thicknessSld.Value = val; }
        internal void SimulateModeEdit(string mode) { modeBox.SelectedItem = mode; }
        internal void SimulateColorModeEdit(string colorMode) { SelectComboTag(colorModeBox, colorMode); }

        static void SelectComboTag(ComboBox box, string tag)
        {
            for (int i = 0; i < box.Items.Count; i++)
            {
                var it = box.Items[i] as ComboBoxItem;
                if (it != null && string.Equals(it.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
                {
                    box.SelectedIndex = i;
                    return;
                }
            }
        }

        static TextBlock MakeValLabel()
        {
            return new TextBlock
            {
                FontSize = 11,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextMuted),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
        }

        static UIElement BuildSliderRow(string label, Slider sld, TextBlock valTxt)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
            var t = new TextBlock { Text = label, FontSize = 11.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(t, 0); g.Children.Add(t);
            Grid.SetColumn(sld, 1); g.Children.Add(sld);
            Grid.SetColumn(valTxt, 2); g.Children.Add(valTxt);
            return g;
        }

        static UIElement BuildComboRow(string label, ComboBox box)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var t = new TextBlock { Text = label, FontSize = 11.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(t, 0); g.Children.Add(t);
            Grid.SetColumn(box, 1); g.Children.Add(box);
            return g;
        }
    }
}
