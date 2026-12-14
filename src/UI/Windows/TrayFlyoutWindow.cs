using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Theme;

namespace Ahenk.UI.Windows
{
    // Phase 5.8 — Dark compact System Tray quick-control flyout panel.
    internal sealed class TrayFlyoutWindow : Window
    {
        readonly Border shell = AhenkDesignSystem.CreateGlassPanel(18);
        readonly Image coverImg = new Image { Stretch = Stretch.UniformToFill };
        readonly TextBlock titleTxt = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary), TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock artistTxt = new TextBlock { FontSize = 11.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), TextTrimming = TextTrimming.CharacterEllipsis };
        readonly Button playBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Play, "Oynat / Duraklat", 32, 13);
        readonly Button prevBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Previous, "Önceki", 28, 12);
        readonly Button nextBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Next, "Sonraki", 28, 12);

        readonly CheckBox lightsToggle = new CheckBox { Content = "Kenar Işığı", Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary), Margin = new Thickness(0, 0, 12, 0) };
        readonly CheckBox albumToggle = new CheckBox { Content = "Albüm Renkleri", Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary) };
        readonly Slider brightnessSld = new Slider { Minimum = 0, Maximum = 100 };
        readonly Slider thicknessSld = new Slider { Minimum = 1, Maximum = 12 };
        readonly Slider glowSld = new Slider { Minimum = 0, Maximum = 150 };
        readonly ComboBox modeBox = new ComboBox();
        readonly ComboBox styleBox = new ComboBox();
        readonly ComboBox monitorBox = new ComboBox();
        readonly Button panoramaBtn = AhenkDesignSystem.CreatePrimaryButton("Panorama Başlat", AhenkTokens.DefaultAccent);
        readonly Button openBtn = AhenkDesignSystem.CreateSecondaryButton("Uygulamayı Aç");
        readonly Button exitBtn = AhenkDesignSystem.CreateSecondaryButton("Çıkış");

        bool updatingUi;

        public event Action TogglePlaybackRequested;
        public event Action PreviousRequested;
        public event Action NextRequested;
        public event Action QuickSettingsEdited;
        public event Action<LyricStyleId> LyricStyleChanged;
        public event Action<string> DisplayQuickSelected;
        public event Action StartPanoramaRequested;
        public event Action OpenMainRequested;
        public event Action ExitRequested;

        public TrayFlyoutWindow()
        {
            Title = "Ahenk · Hızlı Kontrol";
            Width = 348;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;

            shell.Padding = new Thickness(14);
            Content = shell;

            var root = new StackPanel();
            shell.Child = root;

            // Header track + transport
            var hdr = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var covBorder = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(10), ClipToBounds = true, Margin = new Thickness(0, 0, 10, 0), Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.SurfaceElevated), Child = coverImg };
            Grid.SetColumn(covBorder, 0); hdr.Children.Add(covBorder);

            var meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            meta.Children.Add(titleTxt);
            meta.Children.Add(artistTxt);
            Grid.SetColumn(meta, 1); hdr.Children.Add(meta);

            var tr = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            prevBtn.Margin = new Thickness(0, 0, 4, 0);
            playBtn.Margin = new Thickness(0, 0, 4, 0);
            tr.Children.Add(prevBtn); tr.Children.Add(playBtn); tr.Children.Add(nextBtn);
            Grid.SetColumn(tr, 2); hdr.Children.Add(tr);
            root.Children.Add(hdr);

            var toggles = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            toggles.Children.Add(lightsToggle);
            toggles.Children.Add(albumToggle);
            root.Children.Add(toggles);

            root.Children.Add(BuildSliderRow("Parlaklık", brightnessSld));
            root.Children.Add(BuildSliderRow("Kalınlık", thicknessSld));
            root.Children.Add(BuildSliderRow("Glow", glowSld));

            for (int i = 0; i < LightingEngine.AllModes.Length; i++) modeBox.Items.Add(LightingEngine.AllModes[i]);
            for (int i = 0; i < LyricFrameContext.AllStyleIds.Length; i++)
                styleBox.Items.Add(new ComboBoxItem { Content = LyricFrameContext.GetStyleDisplayName(LyricFrameContext.AllStyleIds[i]), Tag = LyricFrameContext.AllStyleIds[i] });

            root.Children.Add(BuildComboRow("Işık Modu", modeBox));
            root.Children.Add(BuildComboRow("Söz Stili", styleBox));
            root.Children.Add(BuildComboRow("Ekran", monitorBox));

            panoramaBtn.Margin = new Thickness(0, 8, 0, 8);
            root.Children.Add(panoramaBtn);

            var footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(openBtn, 0); footer.Children.Add(openBtn);
            Grid.SetColumn(exitBtn, 2); footer.Children.Add(exitBtn);
            root.Children.Add(footer);

            prevBtn.Click += delegate { if (PreviousRequested != null) PreviousRequested(); };
            playBtn.Click += delegate { if (TogglePlaybackRequested != null) TogglePlaybackRequested(); };
            nextBtn.Click += delegate { if (NextRequested != null) NextRequested(); };
            panoramaBtn.Click += delegate { Hide(); if (StartPanoramaRequested != null) StartPanoramaRequested(); };
            openBtn.Click += delegate { Hide(); if (OpenMainRequested != null) OpenMainRequested(); };
            exitBtn.Click += delegate { Hide(); if (ExitRequested != null) ExitRequested(); };

            lightsToggle.Click += delegate { if (!updatingUi && QuickSettingsEdited != null) QuickSettingsEdited(); };
            albumToggle.Click += delegate { if (!updatingUi && QuickSettingsEdited != null) QuickSettingsEdited(); };
            brightnessSld.ValueChanged += delegate { if (!updatingUi && QuickSettingsEdited != null) QuickSettingsEdited(); };
            thicknessSld.ValueChanged += delegate { if (!updatingUi && QuickSettingsEdited != null) QuickSettingsEdited(); };
            glowSld.ValueChanged += delegate { if (!updatingUi && QuickSettingsEdited != null) QuickSettingsEdited(); };
            modeBox.SelectionChanged += delegate { if (!updatingUi && QuickSettingsEdited != null) QuickSettingsEdited(); };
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

            Deactivated += delegate { Hide(); };
        }

        public void PositionNearCursor()
        {
            var wa = SystemParameters.WorkArea;
            var cur = System.Windows.Forms.Control.MousePosition;
            double x = Math.Max(wa.Left + 12, Math.Min(wa.Right - Width - 12, cur.X - Width * 0.5));
            double y = Math.Max(wa.Top + 12, wa.Bottom - Math.Max(340, ActualHeight) - 12);
            Left = x;
            Top = y;
        }

        public void SyncState(PlaybackSnapshot snap, LightSettings s, IList<DisplayDescriptor> displays)
        {
            updatingUi = true;
            try
            {
                if (snap != null)
                {
                    coverImg.Source = snap.Cover;
                    titleTxt.Text = string.IsNullOrWhiteSpace(snap.Title) ? "Spotify bekleniyor" : snap.Title;
                    artistTxt.Text = string.IsNullOrWhiteSpace(snap.Artist) ? "Ahenk" : snap.Artist;
                    playBtn.Content = AhenkDesignSystem.CreateVectorIcon(snap.IsPlaying ? AhenkIcons.Pause : AhenkIcons.Play, 13, AhenkTokens.TextPrimary);
                    prevBtn.IsEnabled = snap.CanSkipPrevious;
                    nextBtn.IsEnabled = snap.CanSkipNext;
                }
                if (s != null)
                {
                    lightsToggle.IsChecked = s.LightsEnabled;
                    albumToggle.IsChecked = s.Album;
                    brightnessSld.Value = s.Brightness;
                    thicknessSld.Value = s.Thickness;
                    glowSld.Value = s.GlowIntensity;
                    modeBox.SelectedItem = s.Mode;
                    var curStyle = LyricFrameContext.ParseStyle(s.LyricStyle);
                    for (int i = 0; i < styleBox.Items.Count; i++)
                    {
                        var it = styleBox.Items[i] as ComboBoxItem;
                        if (it != null && (LyricStyleId)it.Tag == curStyle) { styleBox.SelectedIndex = i; break; }
                    }
                }
                monitorBox.Items.Clear();
                monitorBox.Items.Add(new ComboBoxItem { Content = "Tüm Seçili Ekranlar (" + (displays != null ? displays.Count : 1) + ")", Tag = "all" });
                if (displays != null)
                {
                    for (int i = 0; i < displays.Count; i++)
                        monitorBox.Items.Add(new ComboBoxItem { Content = "Ekran " + displays[i].MonitorNumber + (displays[i].IsPrimary ? " (Birincil)" : ""), Tag = displays[i].DeviceId });
                }
                monitorBox.SelectedIndex = 0;
            }
            finally { updatingUi = false; }
        }

        public void ReadEditedValues(LightSettings s)
        {
            if (s == null) return;
            s.LightsEnabled = lightsToggle.IsChecked == true;
            s.Album = albumToggle.IsChecked == true;
            s.ColorMode = s.Album ? "AlbumAuto" : "Manual";
            s.Brightness = brightnessSld.Value;
            s.Thickness = thicknessSld.Value;
            s.GlowIntensity = glowSld.Value;
            if (modeBox.SelectedItem != null) s.Mode = modeBox.SelectedItem.ToString();
        }

        static UIElement BuildSliderRow(string label, Slider sld)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var t = new TextBlock { Text = label, FontSize = 11.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(t, 0); g.Children.Add(t);
            Grid.SetColumn(sld, 1); g.Children.Add(sld);
            return g;
        }

        static UIElement BuildComboRow(string label, ComboBox box)
        {
            var g = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var t = new TextBlock { Text = label, FontSize = 11.5, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(t, 0); g.Children.Add(t);
            Grid.SetColumn(box, 1); g.Children.Add(box);
            return g;
        }
    }
}
