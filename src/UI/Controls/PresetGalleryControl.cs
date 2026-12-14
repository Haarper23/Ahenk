using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;

namespace Ahenk.UI.Controls
{
    // Visual card-based Preset Gallery rendering real cached renderer thumbnails and animating ONLY hovered cards.
    internal sealed class PresetGalleryControl : StackPanel
    {
        static readonly Dictionary<string, BitmapSource> ThumbnailCache = new Dictionary<string, BitmapSource>(StringComparer.Ordinal);
        static readonly AudioFrame PreviewAudioSample = CreatePreviewAudioSample();

        readonly WrapPanel filterBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        readonly TextBlock builtInHeader = new TextBlock { Text = "Yerleşik Temalar", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ink("#BFB9C8"), Margin = new Thickness(0, 2, 0, 6) };
        readonly WrapPanel builtInGrid = new WrapPanel();
        readonly TextBlock userHeader = new TextBlock { Text = "Özel Temalar", FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = Ink("#BFB9C8"), Margin = new Thickness(0, 10, 0, 6) };
        readonly WrapPanel userGrid = new WrapPanel();
        readonly TextBlock userEmptyHint = new TextBlock { Text = "Henüz kayıtlı özel tema yok. '+ Yeni Tema' ile mevcut görünümünü kaydedebilirsin.", FontSize = 11.5, Foreground = Ink("#8C8696"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };

        readonly Button allFilterBtn = new Button { FontSize = 11.5, Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(0, 0, 6, 4) };
        readonly Button favFilterBtn = new Button { FontSize = 11.5, Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(0, 0, 10, 4) };
        readonly Button newBtn = new Button { FontSize = 11.5, Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(0, 0, 6, 4) };
        readonly Button moreBtn = new Button { FontSize = 11.5, Padding = new Thickness(9, 4, 9, 4), Margin = new Thickness(0, 0, 0, 4) };
        readonly ContextMenu optionsMenu = new ContextMenu();

        readonly DispatcherTimer hoverAnimTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(66) };
        LightingEngine hoverEngine;
        Rim hoverRim;
        LightingPreset hoveredPreset;
        double hoverClockTime;

        bool favoritesOnly;
        List<LightingPreset> currentPresets = new List<LightingPreset>();
        string currentActiveId = "";

        public event Action<string> PresetSelected;
        public event Action<string> FavoriteToggled;
        public event Action SaveCurrentRequested;
        public event Action CreateNewRequested;
        public event Action DuplicateRequested;
        public event Action RenameRequested;
        public event Action DeleteRequested;
        public event Action ExportRequested;
        public event Action ImportRequested;
        public event Action UndoRequested;
        public event Action ResetDefaultsRequested;

        public PresetGalleryControl()
        {
            Children.Add(filterBar);

            allFilterBtn.Content = "Tümü";
            favFilterBtn.Content = "★ Favoriler";
            newBtn.Content = "+ Yeni Tema";
            moreBtn.Content = "⋯ Seçenekler";

            allFilterBtn.Click += delegate { favoritesOnly = false; RebuildCards(); };
            favFilterBtn.Click += delegate { favoritesOnly = true; RebuildCards(); };
            newBtn.Click += delegate { if (CreateNewRequested != null) CreateNewRequested(); };

            BuildOptionsMenu();
            moreBtn.Click += delegate
            {
                optionsMenu.PlacementTarget = moreBtn;
                optionsMenu.IsOpen = true;
            };

            filterBar.Children.Add(allFilterBtn);
            filterBar.Children.Add(favFilterBtn);
            filterBar.Children.Add(newBtn);
            filterBar.Children.Add(moreBtn);

            Children.Add(builtInHeader);
            Children.Add(builtInGrid);
            Children.Add(userHeader);
            Children.Add(userGrid);
            Children.Add(userEmptyHint);

            hoverAnimTimer.Tick += OnHoverAnimTick;
            IsVisibleChanged += delegate { if (!IsVisible) StopHoverAnimation(); };
            Unloaded += delegate { StopHoverAnimation(); };
        }

        void BuildOptionsMenu()
        {
            AddMenuItem("Seçili temanın üzerine kaydet", delegate { if (SaveCurrentRequested != null) SaveCurrentRequested(); });
            AddMenuItem("Çoğalt", delegate { if (DuplicateRequested != null) DuplicateRequested(); });
            AddMenuItem("Yeniden adlandır", delegate { if (RenameRequested != null) RenameRequested(); });
            AddMenuItem("Sil", delegate { if (DeleteRequested != null) DeleteRequested(); });
            optionsMenu.Items.Add(new Separator());
            AddMenuItem("Dışa aktar (JSON)", delegate { if (ExportRequested != null) ExportRequested(); });
            AddMenuItem("İçe aktar (JSON)", delegate { if (ImportRequested != null) ImportRequested(); });
            optionsMenu.Items.Add(new Separator());
            AddMenuItem("Son değişikliği geri al", delegate { if (UndoRequested != null) UndoRequested(); });
            AddMenuItem("Varsayılan temaya dön", delegate { if (ResetDefaultsRequested != null) ResetDefaultsRequested(); });
        }

        void AddMenuItem(string header, Action clickAction)
        {
            var mi = new MenuItem { Header = header };
            mi.Click += delegate { clickAction(); };
            optionsMenu.Items.Add(mi);
        }

        public void Refresh(List<LightingPreset> presets, string activeId)
        {
            currentPresets = presets ?? new List<LightingPreset>();
            currentActiveId = activeId ?? "";
            RebuildCards();
        }

        void RebuildCards()
        {
            StopHoverAnimation();
            builtInGrid.Children.Clear();
            userGrid.Children.Clear();

            var activeTint = Ink("#654938");
            var idleTint = Ink("#2B2A34");
            allFilterBtn.Background = favoritesOnly ? idleTint : activeTint;
            favFilterBtn.Background = favoritesOnly ? activeTint : idleTint;

            int builtCount = 0;
            int userCount = 0;

            for (int i = 0; i < currentPresets.Count; i++)
            {
                var p = currentPresets[i];
                if (favoritesOnly && !p.IsFavorite) continue;

                Border card = CreatePresetCard(p);
                if (p.IsBuiltIn)
                {
                    builtInGrid.Children.Add(card);
                    builtCount++;
                }
                else
                {
                    userGrid.Children.Add(card);
                    userCount++;
                }
            }

            builtInHeader.Visibility = builtCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            builtInGrid.Visibility = builtCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            userHeader.Visibility = Visibility.Visible;
            userGrid.Visibility = userCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            userEmptyHint.Visibility = userCount == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        Border CreatePresetCard(LightingPreset p)
        {
            bool isSelected = string.Equals(p.Id, currentActiveId, StringComparison.OrdinalIgnoreCase);

            var card = new Border
            {
                Width = 148,
                Margin = new Thickness(0, 0, 8, 8),
                Padding = new Thickness(6),
                CornerRadius = new CornerRadius(10),
                Background = Ink(isSelected ? "#262332" : "#181720"),
                BorderBrush = Ink(isSelected ? "#E7B18C" : "#353342"),
                BorderThickness = new Thickness(isSelected ? 1.6 : 1.0),
                Cursor = Cursors.Hand,
                Tag = p.Id
            };

            var root = new StackPanel();
            card.Child = root;

            var thumbContainer = new Grid { Height = 64, Margin = new Thickness(0, 0, 0, 6), ClipToBounds = true };
            var screenBg = new Border { CornerRadius = new CornerRadius(7), Background = Ink("#0A0B10"), BorderBrush = Ink("#262530"), BorderThickness = new Thickness(1) };
            thumbContainer.Children.Add(screenBg);

            var img = new Image { Source = GetOrCreateThumbnail(p), Stretch = Stretch.Fill };
            thumbContainer.Children.Add(img);

            var liveOverlayHost = new Border { Visibility = Visibility.Collapsed };
            thumbContainer.Children.Add(liveOverlayHost);

            var modePill = new Border
            {
                Background = Ink("#B814141B"),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1.5, 5, 1.5),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(5, 0, 0, 5),
                Child = new TextBlock { Text = p.Mode, FontSize = 9.5, Foreground = Ink("#E2DCEB") }
            };
            thumbContainer.Children.Add(modePill);

            var starBtn = new Button
            {
                Content = p.IsFavorite ? "★" : "☆",
                FontSize = 11,
                Padding = new Thickness(4, 0, 4, 0),
                Height = 20,
                MinWidth = 22,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 4, 0),
                Background = Ink("#AA181720"),
                BorderBrush = Ink("#454354"),
                Foreground = Ink(p.IsFavorite ? "#F5C26B" : "#C9C3D4")
            };
            starBtn.Click += delegate (object s, RoutedEventArgs e)
            {
                e.Handled = true;
                if (FavoriteToggled != null) FavoriteToggled(p.Id);
            };
            thumbContainer.Children.Add(starBtn);

            root.Children.Add(thumbContainer);

            var title = new TextBlock
            {
                Text = p.Name,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Ink("#F4EFE8"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            root.Children.Add(title);

            var dotsRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            string[] cols = new[] { p.CustomColor, p.SecondColor, p.Color3, p.Color4, p.Color5 };
            int showCount = Math.Max(1, Math.Min(4, p.ColorCount));
            for (int c = 0; c < showCount; c++)
            {
                Color parsed;
                if (!ColorScience.TryParseHex(cols[c], out parsed)) parsed = Colors.Turquoise;
                dotsRow.Children.Add(new System.Windows.Shapes.Ellipse
                {
                    Width = 8,
                    Height = 8,
                    Fill = new SolidColorBrush(parsed),
                    Margin = new Thickness(0, 0, 4, 0)
                });
            }
            if (isSelected)
            {
                dotsRow.Children.Add(new TextBlock
                {
                    Text = "Etkin",
                    FontSize = 9.5,
                    Foreground = Ink("#E7B18C"),
                    Margin = new Thickness(4, -2, 0, 0)
                });
            }
            root.Children.Add(dotsRow);

            card.MouseEnter += delegate
            {
                if (!isSelected) card.BorderBrush = Ink("#7B768F");
                StartHoverAnimation(p, liveOverlayHost, img);
            };
            card.MouseLeave += delegate
            {
                card.BorderBrush = Ink(isSelected ? "#E7B18C" : "#353342");
                liveOverlayHost.Visibility = Visibility.Collapsed;
                img.Visibility = Visibility.Visible;
                StopHoverAnimation();
            };
            card.MouseLeftButtonDown += delegate
            {
                if (PresetSelected != null) PresetSelected(p.Id);
            };

            return card;
        }

        void StartHoverAnimation(LightingPreset p, Border host, Image staticImg)
        {
            if (p == null || string.Equals(p.Mode, "Static", StringComparison.Ordinal)) return;
            StopHoverAnimation();
            hoveredPreset = p;
            hoverEngine = new LightingEngine();
            hoverRim = new Rim { Width = 134, Height = 64 };
            hoverRim.SetQualityTier("Eco");
            var settings = new LightSettings();
            PresetStore.ApplyTo(p, settings);
            settings.QualityTier = "Eco";
            hoverRim.Shape(Math.Max(1.2, settings.Thickness * 0.75), Math.Max(8.0, settings.Width * 0.42));
            hoverClockTime = 0;

            host.Child = hoverRim;
            host.Visibility = Visibility.Visible;
            staticImg.Visibility = Visibility.Collapsed;

            RenderOneHoverFrame();
            hoverAnimTimer.Start();
        }

        void OnHoverAnimTick(object sender, EventArgs e)
        {
            if (hoveredPreset == null || hoverRim == null || hoverEngine == null || !IsVisible)
            {
                StopHoverAnimation();
                return;
            }
            RenderOneHoverFrame();
        }

        void RenderOneHoverFrame()
        {
            var settings = new LightSettings();
            PresetStore.ApplyTo(hoveredPreset, settings);
            settings.QualityTier = "Eco";
            hoverClockTime += 0.08;
            LightState st = hoverEngine.Update(PreviewAudioSample, settings, true, 0.08, hoverClockTime);
            hoverRim.ApplyState(st);
        }

        void StopHoverAnimation()
        {
            hoverAnimTimer.Stop();
            hoveredPreset = null;
            hoverEngine = null;
            hoverRim = null;
        }

        public static BitmapSource GetOrCreateThumbnail(LightingPreset p)
        {
            if (p == null) return null;
            string key = p.Id + "|" + p.Mode + "|" + p.ColorMode + "|" + p.ColorCount + "|"
                + p.CustomColor + "|" + p.SecondColor + "|" + p.Color3 + "|" + p.Color4 + "|"
                + (int)p.Brightness + "|" + (int)p.GlowIntensity + "|" + (int)p.Width;

            BitmapSource cached;
            if (ThumbnailCache.TryGetValue(key, out cached))
                return cached;

            BitmapSource rendered = RenderPresetThumbnail(p, 134, 64);
            ThumbnailCache[key] = rendered;
            return rendered;
        }

        public static BitmapSource RenderPresetThumbnail(LightingPreset p, int w, int h)
        {
            var s = new LightSettings();
            PresetStore.ApplyTo(p, s);
            s.ColorMode = "Custom"; // Show the preset's signature palette cleanly in thumbnails
            s.QualityTier = "Balanced";

            var eng = new LightingEngine();
            LightState st = null;
            int steps = string.Equals(s.Mode, "Static", StringComparison.Ordinal) ? 2 : 24;
            for (int i = 0; i < steps; i++)
                st = eng.Update(PreviewAudioSample, s, true, 0.045, i * 0.045);

            var root = new Grid { Width = w, Height = h, Background = new SolidColorBrush(Color.FromRgb(10, 11, 16)) };
            var rim = new Rim { Width = w, Height = h };
            root.Children.Add(rim);
            root.Measure(new Size(w, h));
            root.Arrange(new Rect(0, 0, w, h));
            rim.SetQualityTier("Balanced");
            rim.Shape(Math.Max(1.4, s.Thickness * 0.72), Math.Max(8.0, s.Width * 0.42));
            rim.ApplyState(st);
            root.UpdateLayout();

            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);
            rtb.Freeze();
            return rtb;
        }

        static AudioFrame CreatePreviewAudioSample()
        {
            var f = new AudioFrame
            {
                HasSpectrum = true,
                Bass = 0.78,
                Mid = 0.62,
                Treble = 0.56,
                Energy = 0.72,
                BassOnset = 0.85,
                FluxOnset = 0.65,
                IsOnset = true,
                EstimatedBpm = 122,
                BpmConfidence = 0.9,
                BeatPhase = 0.04,
                BeatStrength = 0.85,
                IsBeatLocked = true
            };
            for (int i = 0; i < 16; i++)
                f.Bands[i] = i < 5 ? 0.80 : (i < 11 ? 0.58 : 0.48);
            return f;
        }

        static SolidColorBrush Ink(string hex)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        }
    }
}
