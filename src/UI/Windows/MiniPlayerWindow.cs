using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Lighting;
using Ahenk.UI.Theme;

namespace Ahenk.UI.Windows
{
    // Phase 5.8 — Always-on-top optional Mini Player with Compact, Horizontal, and Cover Focus layouts.
    internal sealed class MiniPlayerWindow : Window
    {
        readonly Border shell = AhenkDesignSystem.CreateGlassPanel(16);
        readonly Grid root = new Grid();
        readonly Image coverImg = new Image { Stretch = Stretch.UniformToFill };
        readonly Border coverFrame = new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.SurfaceElevated) };
        readonly TextBlock titleTxt = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary), TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock artistTxt = new TextBlock { FontSize = 12, Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary), TextTrimming = TextTrimming.CharacterEllipsis };
        readonly Button prevBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Previous, "Önceki", 30, 12);
        readonly Button playBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Play, "Oynat / Duraklat", 34, 14);
        readonly Button nextBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Next, "Sonraki", 30, 12);
        readonly Button stageBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Lyrics, "Söz Sahnesi", 30, 13);
        readonly Button lightBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Lighting, "Işığı Aç/Kapat", 30, 13);
        readonly Button topBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Fullscreen, "Her Zaman Üstte", 30, 12);
        readonly Button layoutBtn = AhenkDesignSystem.CreateSecondaryButton("Düzen");
        readonly Button expandBtn = AhenkDesignSystem.CreateSecondaryButton("Ana Pencere");
        readonly Button closeBtn = AhenkDesignSystem.CreateIconButton(AhenkIcons.Close, "Kapat", 26, 11);

        string currentLayout = "Compact";

        public event Action TogglePlaybackRequested;
        public event Action PreviousRequested;
        public event Action NextRequested;
        public event Action OpenWordsStageRequested;
        public event Action ToggleLightingRequested;
        public event Action ReturnToMainRequested;
        public event Action<string> LayoutChanged;

        public string CurrentLayout { get { return currentLayout; } }

        public MiniPlayerWindow()
        {
            Title = "Ahenk · Mini Oynatıcı";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = Math.Max(20, SystemParameters.WorkArea.Right - 400);
            Top = Math.Max(20, SystemParameters.WorkArea.Bottom - 210);

            shell.Padding = new Thickness(12);
            shell.Background = AhenkDesignSystem.FrozenBrush(AhenkTokens.SurfacePrimary, 0.96);
            shell.BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.DefaultAccent, 0.35);
            AhenkDesignSystem.ApplyDarkThemeResources(this, AhenkTokens.DefaultAccent);
            shell.Child = root;
            Content = shell;

            coverFrame.Child = coverImg;
            prevBtn.Click += delegate { if (PreviousRequested != null) PreviousRequested(); };
            playBtn.Click += delegate { if (TogglePlaybackRequested != null) TogglePlaybackRequested(); };
            nextBtn.Click += delegate { if (NextRequested != null) NextRequested(); };
            stageBtn.Click += delegate { if (OpenWordsStageRequested != null) OpenWordsStageRequested(); };
            lightBtn.Click += delegate { if (ToggleLightingRequested != null) ToggleLightingRequested(); };
            topBtn.Click += delegate { Topmost = !Topmost; };
            expandBtn.Click += delegate { if (ReturnToMainRequested != null) ReturnToMainRequested(); };
            closeBtn.Click += delegate { Hide(); };
            layoutBtn.Click += delegate { CycleLayout(); };

            shell.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && !(e.OriginalSource is Button))
                {
                    try { DragMove(); }
                    catch (Exception) { }
                }
            };

            SetLayout("Compact");
        }

        public void CycleLayout()
        {
            string next = currentLayout == "Compact" ? "Horizontal" : (currentLayout == "Horizontal" ? "CoverFocus" : "Compact");
            SetLayout(next);
            if (LayoutChanged != null) LayoutChanged(next);
        }

        static void Detach(FrameworkElement el)
        {
            if (el == null) return;
            var p = el.Parent as Panel;
            if (p != null) p.Children.Remove(el);
        }

        public void SetLayout(string layout)
        {
            Detach(coverFrame); Detach(titleTxt); Detach(artistTxt);
            Detach(prevBtn); Detach(playBtn); Detach(nextBtn);
            Detach(stageBtn); Detach(lightBtn); Detach(topBtn);
            Detach(layoutBtn); Detach(expandBtn); Detach(closeBtn);

            currentLayout = string.IsNullOrWhiteSpace(layout) ? "Compact" : layout;
            root.Children.Clear();
            root.ColumnDefinitions.Clear();
            root.RowDefinitions.Clear();

            var transport = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            transport.Children.Add(prevBtn);
            prevBtn.Margin = new Thickness(0, 0, 6, 0);
            transport.Children.Add(playBtn);
            playBtn.Margin = new Thickness(0, 0, 6, 0);
            transport.Children.Add(nextBtn);
            nextBtn.Margin = new Thickness(0, 0, 10, 0);
            transport.Children.Add(stageBtn);
            stageBtn.Margin = new Thickness(0, 0, 6, 0);
            transport.Children.Add(lightBtn);

            if (string.Equals(currentLayout, "Horizontal", StringComparison.OrdinalIgnoreCase))
            {
                Width = 520;
                Height = 86;
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                coverFrame.Width = 56; coverFrame.Height = 56;
                coverFrame.Margin = new Thickness(0, 0, 12, 0);
                Grid.SetColumn(coverFrame, 0);
                root.Children.Add(coverFrame);

                var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
                info.Children.Add(titleTxt);
                info.Children.Add(artistTxt);
                Grid.SetColumn(info, 1);
                root.Children.Add(info);

                var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                right.Children.Add(transport);
                layoutBtn.Content = "Yatay"; layoutBtn.Margin = new Thickness(8, 0, 4, 0);
                right.Children.Add(layoutBtn);
                expandBtn.Content = "Aç"; expandBtn.Margin = new Thickness(0, 0, 4, 0);
                right.Children.Add(expandBtn);
                right.Children.Add(closeBtn);
                Grid.SetColumn(right, 2);
                root.Children.Add(right);
            }
            else if (string.Equals(currentLayout, "CoverFocus", StringComparison.OrdinalIgnoreCase))
            {
                Width = 290;
                Height = 330;
                root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                coverFrame.Width = 200; coverFrame.Height = 200;
                coverFrame.HorizontalAlignment = HorizontalAlignment.Center;
                coverFrame.Margin = new Thickness(0, 6, 0, 8);
                Grid.SetRow(coverFrame, 0);
                root.Children.Add(coverFrame);

                var topActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
                layoutBtn.Content = "Kapak"; layoutBtn.Padding = new Thickness(6, 3, 6, 3); layoutBtn.Margin = new Thickness(0, 0, 4, 0);
                topActions.Children.Add(layoutBtn);
                topActions.Children.Add(closeBtn);
                Grid.SetRow(topActions, 0);
                root.Children.Add(topActions);

                var meta = new StackPanel { Margin = new Thickness(4, 0, 4, 8) };
                titleTxt.TextAlignment = TextAlignment.Center;
                artistTxt.TextAlignment = TextAlignment.Center;
                meta.Children.Add(titleTxt);
                meta.Children.Add(artistTxt);
                Grid.SetRow(meta, 1);
                root.Children.Add(meta);

                var bottom = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                bottom.Children.Add(transport);
                expandBtn.Content = "Ana Pencere"; expandBtn.Margin = new Thickness(0, 6, 0, 0); expandBtn.Padding = new Thickness(8, 4, 8, 4);
                bottom.Children.Add(expandBtn);
                Grid.SetRow(bottom, 2);
                root.Children.Add(bottom);
            }
            else
            {
                Width = 376;
                Height = 166;
                root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                var topGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                coverFrame.Width = 72; coverFrame.Height = 72; coverFrame.Margin = new Thickness(0, 0, 12, 0);
                Grid.SetColumn(coverFrame, 0); topGrid.Children.Add(coverFrame);

                var meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                titleTxt.TextAlignment = TextAlignment.Left;
                artistTxt.TextAlignment = TextAlignment.Left;
                meta.Children.Add(titleTxt);
                meta.Children.Add(artistTxt);
                Grid.SetColumn(meta, 1); topGrid.Children.Add(meta);

                var winBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
                layoutBtn.Content = "Kompakt"; layoutBtn.Padding = new Thickness(6, 3, 6, 3); layoutBtn.Margin = new Thickness(0, 0, 4, 0);
                winBtns.Children.Add(layoutBtn);
                winBtns.Children.Add(closeBtn);
                Grid.SetColumn(winBtns, 2); topGrid.Children.Add(winBtns);

                Grid.SetRow(topGrid, 0); root.Children.Add(topGrid);

                var bottomGrid = new DockPanel();
                expandBtn.Content = "Ana Pencere"; expandBtn.Padding = new Thickness(8, 4, 8, 4);
                DockPanel.SetDock(expandBtn, Dock.Right);
                bottomGrid.Children.Add(expandBtn);
                bottomGrid.Children.Add(transport);
                Grid.SetRow(bottomGrid, 1); root.Children.Add(bottomGrid);
            }
        }

        public void UpdateState(PlaybackSnapshot snap, LightSettings settings, Color accentColor)
        {
            if (snap == null) return;
            coverImg.Source = snap.Cover;
            titleTxt.Text = string.IsNullOrWhiteSpace(snap.Title) ? "Spotify bekleniyor" : snap.Title;
            artistTxt.Text = string.IsNullOrWhiteSpace(snap.Artist) ? (snap.SourceLabel ?? "Ahenk") : snap.Artist;
            playBtn.Content = AhenkDesignSystem.CreateVectorIcon(snap.IsPlaying ? AhenkIcons.Pause : AhenkIcons.Play, 14, AhenkTokens.TextPrimary);
            prevBtn.IsEnabled = snap.CanSkipPrevious;
            nextBtn.IsEnabled = snap.CanSkipNext;
            bool lightsOn = settings != null && settings.LightsEnabled;
            lightBtn.BorderBrush = AhenkDesignSystem.FrozenBrush(lightsOn ? accentColor : AhenkTokens.BorderSubtle);
            shell.BorderBrush = AhenkDesignSystem.FrozenBrush(accentColor, 0.36);
        }
    }
}
