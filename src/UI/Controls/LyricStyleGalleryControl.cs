using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Lyrics;
using Ahenk.UI.LyricsEngine;
using Line = Ahenk.Domain.Line;

namespace Ahenk.UI.Controls
{
    // Lyrics Studio 12-style card gallery:
    // - Renders genuine cached RenderTargetBitmap thumbnails from LyricStageHost once per palette change (0 continuous timers).
    // - Cleanly separates Preview selection from Apply ("Sahneye uygula").
    internal sealed class LyricStyleGalleryControl : UserControl
    {
        static readonly List<Line> ThumbnailSampleLines = LrcParser.Parse(
            "[00:00.00]<00:00.00>Karanlıkta <00:00.60>yıldızlar <00:01.30>parlar\n" +
            "[00:02.40]<00:02.40>Ritmin <00:03.00>izi <00:03.60>ekranda");

        sealed class CardRefs
        {
            public LyricStyleId StyleId;
            public Border Root;
            public Image Thumb;
            public TextBlock Badge;
            public Button FavBtn;
        }

        readonly TextBlock countLabel = new TextBlock { Foreground = BrushHex("#BDBACB"), FontWeight = FontWeights.SemiBold };
        readonly TextBlock emptyHint = new TextBlock { Text = "Favorin yok. Tüm stilleri gösterip bir kartın yıldızını seç.", TextWrapping = TextWrapping.Wrap, Foreground = BrushHex("#C1BDCE"), Margin = new Thickness(0,8,0,16) };
        readonly WrapPanel gridPanel = new WrapPanel();
        readonly CheckBox favOnlyCheck = new CheckBox { Content = "Yalnızca favoriler", Foreground = Brushes.WhiteSmoke, Margin = new Thickness(0, 0, 12, 6) };
        readonly List<CardRefs> cards = new List<CardRefs>();

        LyricStyleId previewStyle = LyricStyleId.AhenkSignature;
        LyricStyleId appliedStyle = LyricStyleId.AhenkSignature;
        HashSet<string> favorites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Color thumbPrimary = Color.FromRgb(100, 230, 203);
        Color thumbSecondary = Color.FromRgb(176, 133, 255);
        bool thumbnailsBuilt;

        public event Action<LyricStyleId> PreviewStyleSelected;
        public event Action<LyricStyleId> ApplyStyleRequested;
        public event Action<LyricStyleId> FavoriteToggled;

        public LyricStyleGalleryControl()
        {
            var outer = new StackPanel();
            var topRow = new DockPanel { Margin = new Thickness(0, 8, 0, 8) };
            favOnlyCheck.Click += delegate { RefreshFilterAndStates(); };
            DockPanel.SetDock(favOnlyCheck, Dock.Right);
            topRow.Children.Add(favOnlyCheck);
            topRow.Children.Add(countLabel);
            outer.Children.Add(emptyHint);
            gridPanel.SizeChanged += delegate {
                double width = CardWidth(gridPanel.ActualWidth);
                foreach (var card in cards) card.Root.Width = width;
            };
            outer.Children.Add(topRow);
            outer.Children.Add(gridPanel);
            Content = outer;

            BuildCards();
        }

        internal static double CardWidth(double available)
        {
            int columns = Math.Max(1, Math.Min(6, (int)(available / 166)));
            return Math.Max(1, Math.Floor(available / columns) - 8);
        }

        void BuildCards()
        {
            gridPanel.Children.Clear();
            cards.Clear();

            var all = LyricFrameContext.AllStyleIds;
            for (int i = 0; i < all.Length; i++)
            {
                LyricStyleId id = all[i];
                var cardRoot = new Border
                {
                    Focusable = true, Width = 158,
                    Margin = new Thickness(0, 0, 8, 8),
                    Padding = new Thickness(6),
                    CornerRadius = new CornerRadius(10),
                    BorderThickness = new Thickness(1.4),
                    Background = BrushHex("#131A24"),
                    BorderBrush = BrushHex("#303846"),
                    Cursor = Cursors.Hand,
                    ToolTip = LyricFrameContext.GetStyleDescription(id) + "\nTıkla: Önizle · Çift tıkla: Sahneye uygula"
                };

                var inner = new StackPanel();
                var thumbFrame = new Border
                {
                    Height = 91,
                    CornerRadius = new CornerRadius(7),
                    Background = BrushHex("#09090F"),
                    ClipToBounds = true,
                    Margin = new Thickness(0, 0, 0, 5)
                };
                var thumbImg = new Image { Stretch = Stretch.UniformToFill };
                thumbFrame.Child = thumbImg;
                inner.Children.Add(thumbFrame);

                var titleRow = new DockPanel();
                var favBtn = new Button
                {
                    Content = "☆",
                    FontSize = 11,
                    Padding = new Thickness(4, 1, 4, 1),
                    Margin = new Thickness(4, 0, 0, 0),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = BrushHex("#A9A2B4"),
                    ToolTip = "Favorilere ekle/kaldır"
                };
                DockPanel.SetDock(favBtn, Dock.Right);
                favBtn.Click += delegate (object sender, RoutedEventArgs e)
                {
                    e.Handled = true;
                    if (FavoriteToggled != null) FavoriteToggled(id);
                };
                titleRow.Children.Add(favBtn);

                var nameTxt = new TextBlock
                {
                    Text = LyricFrameContext.GetStyleDisplayName(id),
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = BrushHex("#F2ECE4"),
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                titleRow.Children.Add(nameTxt);
                inner.Children.Add(titleRow);

                var badgeTxt = new TextBlock
                {
                    FontSize = 11,
                    Foreground = BrushHex("#A8A2B2"),
                    Margin = new Thickness(0, 2, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                inner.Children.Add(badgeTxt);

                cardRoot.Child = inner;
                System.Windows.Automation.AutomationProperties.SetName(cardRoot, nameTxt.Text);
                cardRoot.KeyDown += delegate(object sender, KeyEventArgs e) {
                    if (e.OriginalSource != cardRoot) return;
                    if (e.Key == Key.Space && PreviewStyleSelected != null) PreviewStyleSelected(id);
                    else if (e.Key == Key.Enter && ApplyStyleRequested != null) ApplyStyleRequested(id);
                    else return;
                    e.Handled = true;
                };
                cardRoot.GotKeyboardFocus += delegate { cardRoot.BorderBrush = BrushHex("#ADDAFF"); };
                cardRoot.LostKeyboardFocus += delegate { UpdateSingleCardChrome(id); };

                cardRoot.MouseLeftButtonDown += delegate (object sender, MouseButtonEventArgs e)
                {
                    if (e.ClickCount >= 2)
                    {
                        if (ApplyStyleRequested != null) ApplyStyleRequested(id);
                    }
                    else
                    {
                        if (PreviewStyleSelected != null) PreviewStyleSelected(id);
                    }
                    e.Handled = true;
                };
                cardRoot.MouseEnter += delegate
                {
                    if (id != previewStyle && id != appliedStyle)
                        cardRoot.BorderBrush = BrushHex("#6B647A");
                };
                cardRoot.MouseLeave += delegate
                {
                    UpdateSingleCardChrome(id);
                };

                gridPanel.Children.Add(cardRoot);
                cards.Add(new CardRefs
                {
                    StyleId = id,
                    Root = cardRoot,
                    Thumb = thumbImg,
                    Badge = badgeTxt,
                    FavBtn = favBtn
                });
            }

            RebuildThumbnails();
            RefreshFilterAndStates();
        }

        public void SetPalette(Color primary, Color secondary)
        {
            int diff = Math.Abs(primary.R - thumbPrimary.R) + Math.Abs(primary.G - thumbPrimary.G) + Math.Abs(primary.B - thumbPrimary.B)
                + Math.Abs(secondary.R - thumbSecondary.R) + Math.Abs(secondary.G - thumbSecondary.G) + Math.Abs(secondary.B - thumbSecondary.B);
            if (thumbnailsBuilt && diff < 18) return;
            thumbPrimary = primary;
            thumbSecondary = secondary;
            RebuildThumbnails();
        }

        public void RefreshStates(LyricStyleId preview, LyricStyleId applied, IList<string> favoriteKeys)
        {
            previewStyle = preview;
            appliedStyle = applied;
            favorites.Clear();
            if (favoriteKeys != null)
            {
                for (int i = 0; i < favoriteKeys.Count; i++)
                    if (!string.IsNullOrWhiteSpace(favoriteKeys[i]))
                        favorites.Add(favoriteKeys[i]);
            }
            RefreshFilterAndStates();
        }

        void RefreshFilterAndStates()
        {
            int visible = 0;
            bool favOnly = favOnlyCheck.IsChecked == true;
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i];
                bool isFav = favorites.Contains(LyricFrameContext.StyleKey(c.StyleId));
                c.Root.Visibility = (!favOnly || isFav) ? Visibility.Visible : Visibility.Collapsed;
                if (c.Root.Visibility == Visibility.Visible) visible++;
                System.Windows.Automation.AutomationProperties.SetName(c.FavBtn, LyricFrameContext.GetStyleDisplayName(c.StyleId) + (isFav ? " favorilerden çıkar" : " favorilere ekle"));
                c.FavBtn.Content = isFav ? "★" : "☆";
                c.FavBtn.Foreground = BrushHex(isFav ? "#94E7CE" : "#8E8898");
                UpdateCardAppearance(c);
            }
            countLabel.Text = (favOnly ? "Favoriler" : "Stil koleksiyonu") + "   ·   " + visible;
            emptyHint.Visibility = visible == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void UpdateSingleCardChrome(LyricStyleId id)
        {
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].StyleId == id)
                {
                    UpdateCardAppearance(cards[i]);
                    return;
                }
            }
        }

        internal static string Caption(LyricStyleId id)
        {
            switch (id)
            {
                case LyricStyleId.AhenkSignature: return "Merkezde tek kelime";
                case LyricStyleId.Constellation: return "Yıldızlar arası akış";
                case LyricStyleId.Cinematic: return "Akıcı karaoke";
                case LyricStyleId.FloatingWords: return "Derinlik ve süzülme";
                case LyricStyleId.FocusLens: return "Yakınlaşan kelimeler";
                case LyricStyleId.KineticTypography: return "Ritmik tipografi";
                case LyricStyleId.LiquidLyrics: return "Renk dalgaları";
                case LyricStyleId.Orbit: return "Eliptik yörünge";
                case LyricStyleId.Dialogue: return "Sohbet balonları";
                case LyricStyleId.Echo: return "Katmanlı yankı";
                case LyricStyleId.AlbumCanvas: return "Albüm ve sözler";
                case LyricStyleId.Messenger: return "Mesaj balonları";
                case LyricStyleId.CodeFlow: return "Kod editörü";
                case LyricStyleId.KineticType: return "Kelime odağı";
                case LyricStyleId.Editorial: return "Dergi düzeni";
                case LyricStyleId.Minimal: return "Sade satırlar";
                case LyricStyleId.VelvetFlow: return "İpek şerit akışı";
                case LyricStyleId.PrismFocus: return "Spektral odak";
                case LyricStyleId.HorizonStories: return "Geniş ekran hikâyesi";
                default: return "";
            }
        }

        void UpdateCardAppearance(CardRefs c)
        {
            bool isPrev = c.StyleId == previewStyle;
            bool isApp = c.StyleId == appliedStyle;
            if (isPrev && isApp)
            {
                c.Root.BorderBrush = BrushHex("#84E9CF");
                c.Root.Background = BrushHex("#142F32");
                c.Badge.Text = "Sahnede · Aktif";
                c.Badge.Foreground = BrushHex("#94E7CE");
            }
            else if (isPrev)
            {
                c.Root.BorderBrush = BrushHex("#8CC7FF");
                c.Root.Background = BrushHex("#1D212E");
                c.Badge.Text = "Önizleniyor";
                c.Badge.Foreground = BrushHex("#9AD0FF");
            }
            else if (isApp)
            {
                c.Root.BorderBrush = BrushHex("#59B4A2");
                c.Root.Background = BrushHex("#162628");
                c.Badge.Text = "Sahnede";
                c.Badge.Foreground = BrushHex("#84E9CF");
            }
            else
            {
                c.Root.BorderBrush = BrushHex("#303846");
                c.Root.Background = BrushHex("#131A24");
                c.Badge.Text = Caption(c.StyleId);
                c.Badge.Foreground = BrushHex("#B2BDD1");
            }
        }

        void RebuildThumbnails()
        {
            thumbnailsBuilt = true;
            var host = new LyricStageHost { Width = 320, Height = 180 };
            host.SetPalette(thumbPrimary, thumbSecondary);
            var bgGrid = new Grid { Width = 320, Height = 180, Background = BrushHex("#09090F") };
            bgGrid.Children.Add(host);
            bgGrid.Measure(new Size(320, 180));
            bgGrid.Arrange(new Rect(0, 0, 320, 180));

            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i];
                host.SetStyle(c.StyleId);
                host.Sync(ThumbnailSampleLines, LyricTimingKind.WordTimed, 0.72, 0.45, false, null, null, null, "Kıyıda", "Ahenk", true, false);
                bgGrid.UpdateLayout();

                var rtb = new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(bgGrid);
                rtb.Freeze();
                c.Thumb.Source = rtb;
            }
        }

        static SolidColorBrush BrushHex(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }
}
