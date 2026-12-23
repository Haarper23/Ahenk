using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Ahenk.Domain;
using Ahenk.Services.Lyrics;
using System.Collections.Generic;
using Line = Ahenk.Domain.Line;
using Ahenk.UI.Theme;

namespace Ahenk.UI.Windows
{
    internal sealed partial class StudioWindow
    {
        ScrollViewer pageScroll;
        readonly TextBlock artistLine = new TextBlock();
        readonly Path playSymbol = new Path { Width = 18, Height = 20, Stretch = Stretch.Fill, Fill = Brushes.Black };
        static readonly Geometry PlayShape = Geometry.Parse(AhenkIcons.Play);
        static readonly Geometry PauseShape = Geometry.Parse(AhenkIcons.Pause);

        void StyleTransport(Button button, string label, string icon, bool primary)
        {
            button.ToolTip = label;
            System.Windows.Automation.AutomationProperties.SetName(button, label);
            button.Width = button.Height = primary ? 58 : 42;
            button.Margin = new Thickness(6, 0, 6, 0);
            button.Padding = new Thickness(0);
            button.Background = primary ? Ink("#92ECCD") : Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
            var shape = primary ? playSymbol : new Path {
                Width = 16, Height = 16, Stretch = Stretch.Fill, Stroke = Brushes.White,
                Fill = Brushes.White, StrokeThickness = 2, Data = Geometry.Parse(icon) };
            if (primary) shape.Data = PlayShape;
            button.Content = shape;
            var template = new ControlTemplate(typeof(Button));
            var circle = new FrameworkElementFactory(typeof(Border), "Circle");
            circle.SetValue(Border.CornerRadiusProperty, new CornerRadius(32));
            circle.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            circle.AppendChild(presenter);
            template.VisualTree = circle;
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Ink(primary ? "#C1FFE9" : "#344151"), "Circle"));
            template.Triggers.Add(hover);
            foreach (var prop in new[] { Button.IsPressedProperty, UIElement.IsEnabledProperty })
            {
                bool pressed = prop == Button.IsPressedProperty;
                var trigger = new Trigger { Property = prop, Value = pressed };
                trigger.Setters.Add(new Setter(UIElement.OpacityProperty, pressed ? 0.72 : 0.38, "Circle"));
                template.Triggers.Add(trigger);
            }
            button.Template = template;
        }

        readonly Grid albumAura = new Grid { IsHitTestVisible = false, Opacity = 0 };
        readonly Grid stageHalo = new Grid { IsHitTestVisible = false, Opacity = 0.72 };
        readonly GradientStop stageHaloStop = new GradientStop(Color.FromArgb(115, 110, 210, 195), 0);
        readonly Border stageFrame = new Border { CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1), BorderBrush = AhenkDesignSystem.FrozenBrush(Color.FromArgb(52, 255, 255, 255)) };
        readonly Border cinematicBackdropLayer = new Border
        {
            CornerRadius = new CornerRadius(28),
            ClipToBounds = true,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            MaxWidth = 540,
            MaxHeight = 360,
            Margin = new Thickness(-32, -16, -32, -16)
        };
        readonly Image cinematicBackdropImg = new Image { Stretch = Stretch.UniformToFill, Opacity = 0.56 };
        readonly Grid waitingStageOverlay = new Grid { IsHitTestVisible = false, Visibility = Visibility.Visible };
        readonly Grid seekArea = new Grid { Height = 28, Background = Brushes.Transparent, Focusable = true };
        readonly Border seekFill = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left };
        readonly Ellipse seekDot = new Ellipse { Width = 12, Height = 12, Fill = Ink("#EBFFF9"), Stroke = Ink("#17202A"), StrokeThickness = 1.5, HorizontalAlignment = HorizontalAlignment.Left };
        readonly TextBlock remaining = new TextBlock { Foreground = Ink("#C8D3E0"), VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right, Width = 54 };
        readonly DockPanel timeline = new DockPanel { MaxWidth = 560, Margin = new Thickness(10, 4, 10, 2) };
        readonly Border idleOnboardingCard = new Border { Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 4) };
        readonly WrapPanel connect = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        readonly WrapPanel playerActions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        readonly Border transportGlassPill = new Border
        {
            CornerRadius = new CornerRadius(30),
            Background = AhenkDesignSystem.FrozenBrush(Color.FromRgb(18, 22, 31), 0.78),
            BorderBrush = AhenkDesignSystem.FrozenBrush(Color.FromArgb(38, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 6, 14, 6),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 2)
        };
        readonly ProgressBar lyricsLoadingBar = new ProgressBar
        {
            Height = 3,
            Width = 180,
            IsIndeterminate = true,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 8, 0, 2),
            HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.DefaultAccent),
            Background = AhenkDesignSystem.FrozenBrush(Color.FromArgb(40, 255, 255, 255)),
            BorderThickness = new Thickness(0)
        };
        readonly TextBlock statusDetailText = new TextBlock
        {
            FontSize = 11.5,
            Foreground = Ink("#B4C0D0"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(4, 4, 4, 2),
            MaxWidth = 420,
            Visibility = Visibility.Collapsed
        };
        readonly Button toggleStatusDetailsBtn = new Button { Content = "Ayrıntılar", Padding = new Thickness(8, 4, 8, 4), FontSize = 11.5, Visibility = Visibility.Collapsed };
        readonly Border legacyOffsetBanner = new Border { Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 2) };
        readonly TextBlock legacyOffsetText = new TextBlock { FontSize = 12, Foreground = Ink("#F6E9D7"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 340 };
        public event Action AcceptLegacyOffsetRequested;
        public event Action DismissLegacyOffsetRequested;
        internal bool IsLegacyOffsetPromptVisibleForTest { get { return legacyOffsetBanner.Visibility == Visibility.Visible; } }
        public void ShowLegacyOffsetPrompt(int? legacyMs)
        {
            if (legacyMs.HasValue && legacyMs.Value != 0)
            {
                legacyOffsetText.Text = string.Format("Bu parçaya ait olabilecek eski bir {0:+#;-#;0} ms zaman ayarı bulundu.", legacyMs.Value);
                legacyOffsetBanner.Visibility = Visibility.Visible;
            }
            else
            {
                legacyOffsetBanner.Visibility = Visibility.Collapsed;
            }
        }
        LyricsStatusKind currentLyricsStatus = LyricsStatusKind.Idle;
        RecoveryAction currentLyricsActions = RecoveryAction.None;
        string currentLyricsDetail = "";
        readonly Grid sleeve = new Grid { IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center };
        readonly TranslateTransform sleeveShift = new TranslateTransform(), jacketShift = new TranslateTransform();
        readonly RotateTransform glossSpin = new RotateTransform();
        readonly TranslateTransform seekShift = new TranslateTransform();
        bool showVinyl;
        double discTravel;
        void UpdateCinematicBackdrop(ImageSource sourceImage)
        {
            cinematicBackdropImg.Source = sourceImage;
        }

        void PositionVinyl()
        {
            string mode = boundSettings != null ? boundSettings.ArtworkPresentationMode : "ClassicVinyl";
            bool isClean = string.Equals(mode, "CleanArtwork", StringComparison.OrdinalIgnoreCase);
            bool isCinematic = string.Equals(mode, "CinematicArtwork", StringComparison.OrdinalIgnoreCase);
            bool allowVinyl = (boundSettings == null || boundSettings.ShowVinylPlatter) && !isClean && !isCinematic;

            // Never show the giant empty vinyl record on Spotify waiting state
            record.Visibility = Visibility.Collapsed;
            sleeve.Visibility = showVinyl && allowVinyl && discTravel > 1 ? Visibility.Visible : Visibility.Collapsed;
            jacketShift.X = (showVinyl && allowVinyl) ? -discTravel * .5 : 0;
            sleeveShift.X = discTravel * .5;
            cinematicBackdropLayer.Visibility = (isCinematic && showVinyl) ? Visibility.Visible : Visibility.Collapsed;

            if (isCinematic && showVinyl)
            {
                stageHalo.Opacity = 1.0;
                albumAura.Opacity = 0.95;
                stageFrame.CornerRadius = new CornerRadius(24);
                stageFrame.BorderThickness = new Thickness(1.8);
                stageFrame.BorderBrush = AhenkDesignSystem.FrozenBrush(Color.FromArgb(175, 120, 232, 203));
                stageFrame.Effect = new DropShadowEffect { Color = Color.FromRgb(120, 232, 203), BlurRadius = 46, ShadowDepth = 0, Opacity = 0.55 };
            }
            else if (isClean)
            {
                stageHalo.Opacity = 0.10;
                albumAura.Opacity = 0.08;
                stageFrame.CornerRadius = new CornerRadius(12);
                stageFrame.BorderThickness = new Thickness(1);
                stageFrame.BorderBrush = AhenkDesignSystem.FrozenBrush(Color.FromArgb(26, 255, 255, 255));
                stageFrame.Effect = null;
            }
            else
            {
                stageHalo.Opacity = showVinyl ? 0.65 : 0.25;
                albumAura.Opacity = showVinyl ? 0.45 : 0.12;
                stageFrame.CornerRadius = new CornerRadius(20);
                stageFrame.BorderThickness = new Thickness(1);
                stageFrame.BorderBrush = AhenkDesignSystem.FrozenBrush(Color.FromArgb(52, 255, 255, 255));
                stageFrame.Effect = null;
            }
        }

        static DrawingImage PressVinyl()
        {
            var artGroup = new DrawingGroup();
            using (var dc = artGroup.Open())
            {
                var origin = new Point(200, 200);
                // Deep obsidian edge rim + subtle outer highlight
                dc.DrawEllipse(Ink("#08090D"), new Pen(Ink("#626478"), 1.8), origin, 199, 199);
                dc.DrawEllipse(null, new Pen(Ink("#282A36"), 1.0), origin, 196, 196);
                for (int k = 0; k < 78; k++)
                {
                    double r = 193 - k * 1.64;
                    bool band = k % 14 == 0;
                    bool mid = k % 4 == 0;
                    var line = new Pen(Ink(band ? "#4D5062" : mid ? "#2A2C37" : "#181920"), band ? 1.15 : .7);
                    dc.DrawEllipse(null, line, origin, r, r);
                }
                // Dual diagonal anisotropic specular cones for realistic vinyl depth
                var gleam = new LinearGradientBrush { StartPoint = new Point(.18, 0), EndPoint = new Point(.82, 1) };
                foreach (var stop in new[] {
                    new GradientStop(Colors.Transparent, 0),
                    new GradientStop(Colors.Transparent, .32),
                    new GradientStop(Color.FromArgb(42, 198, 210, 236), .45),
                    new GradientStop(Color.FromArgb(88, 218, 232, 250), .485),
                    new GradientStop(Colors.Transparent, .515),
                    new GradientStop(Color.FromArgb(34, 200, 212, 232), .56),
                    new GradientStop(Colors.Transparent, .76) }) gleam.GradientStops.Add(stop);
                gleam.Freeze();
                dc.DrawEllipse(gleam, null, origin, 196, 196);

                var labelGrad = new LinearGradientBrush(Color.FromRgb(142, 235, 206), Color.FromRgb(42, 108, 126), 38);
                labelGrad.Freeze();
                dc.DrawEllipse(labelGrad, new Pen(AhenkDesignSystem.FrozenBrush(Color.FromArgb(90, 255, 255, 255)), 1.0), origin, 62, 62);
                dc.DrawEllipse(null, new Pen(Ink("#2E5C5E"), 1.1), origin, 48, 48);
                dc.DrawEllipse(null, new Pen(AhenkDesignSystem.FrozenBrush(Color.FromArgb(65, 255, 255, 255)), 0.8), origin, 24, 24);
                dc.DrawEllipse(Ink("#0D0F14"), new Pen(Ink("#8296A8"), 1.2), origin, 7.5, 7.5);
            }
            artGroup.Freeze();
            var image = new DrawingImage(artGroup);
            image.Freeze();
            return image;
        }
        readonly Button retryLookup = new Button(), importLyrics = new Button();
        string seekKey = "";
        double durationSec, positionSec, pendingSec;
        bool dragging, seekable;

        internal static double SeekAt(double x, double width, double length)
        {
            if (!(width > 0 && length > 0) || double.IsNaN(x) || double.IsInfinity(length)) return 0;
            return Math.Max(0, Math.Min(1, x / width)) * length;
        }

        readonly Path lyricTicks = new Path { Stroke = Ink("#9FBDBF"), StrokeThickness = 1.4,
            Opacity = .74, IsHitTestVisible = false, Stretch = Stretch.None };
        readonly TextBlock seekHint = new TextBlock { MaxWidth = 330, TextWrapping = TextWrapping.Wrap };
        List<Line> timelineLines;
        double lyricOffset, mapWidth, mapDuration;
        internal void SetTimelineLyrics(List<Line> lines, int offsetMs)
        {
            double offset = offsetMs / 1000.0;
            if (ReferenceEquals(timelineLines, lines) && offset == lyricOffset) return;
            timelineLines = lines;
            lyricOffset = offset;
            mapDuration = -1;
            seekHint.Text = "";
        }

        internal static double AdjacentLyric(List<Line> lines, double position, double offset, bool next)
        {
            if (lines == null || lines.Count == 0) return -1;
            int index = LrcParser.IndexAt(lines, position + offset + (next ? .08 : -.25));
            if (next) index++;
            for (; index >= 0 && index < lines.Count; index += next ? 1 : -1)
                if (!lines[index].IsSilenceMarker && !string.IsNullOrWhiteSpace(lines[index].Text))
                    return Math.Max(0, lines[index].At - offset);
            return -1;
        }

        internal static string SeekCaption(List<Line> lines, double at, double offset)
        {
            int index = LrcParser.IndexAt(lines, at + offset);
            string label = FormatTimestamp(at);
            if (index < 0) return label;
            var line = lines[index];
            if (line.IsSilenceMarker || string.IsNullOrWhiteSpace(line.Text) ||
                (line.HasExplicitEnd && at + offset >= line.End)) return label;
            return label + "   ·   " + line.Text.Trim();
        }

        void UpdateAdjacentPreviewLines(Line activeLine)
        {
            string prevTxt = "";
            string nextTxt = "";
            if (timelineLines != null && activeLine != null)
            {
                int idx = -1;
                for (int i = 0; i < timelineLines.Count; i++)
                    if (ReferenceEquals(timelineLines[i], activeLine) || Math.Abs(timelineLines[i].At - activeLine.At) < 0.01) { idx = i; break; }
                if (idx >= 0)
                {
                    for (int p = idx - 1; p >= 0; p--)
                        if (!timelineLines[p].IsSilenceMarker && !string.IsNullOrWhiteSpace(timelineLines[p].Text)) { prevTxt = timelineLines[p].Text.Trim(); break; }
                    for (int n = idx + 1; n < timelineLines.Count; n++)
                        if (!timelineLines[n].IsSilenceMarker && !string.IsNullOrWhiteSpace(timelineLines[n].Text)) { nextTxt = timelineLines[n].Text.Trim(); break; }
                }
            }
            prevVerse.Text = prevTxt;
            nextVerse.Text = nextTxt;
            prevVerse.Visibility = string.IsNullOrEmpty(prevTxt) ? Visibility.Collapsed : Visibility.Visible;
            nextVerse.Visibility = string.IsNullOrEmpty(nextTxt) ? Visibility.Collapsed : Visibility.Visible;
        }

        void RefreshLyricTicks()
        {
            double width = seekArea.ActualWidth;
            if (mapWidth == width && mapDuration == durationSec) return;
            mapWidth = width;
            mapDuration = durationSec;
            lyricTicks.Data = null;
            if (timelineLines == null || width <= 1 || durationSec <= 0) return;
            var geometry = new StreamGeometry();
            using (var drawing = geometry.Open())
            {
                double previous = -4, lastTime = -10;
                foreach (var line in timelineLines)
                {
                    if (line.IsSilenceMarker || string.IsNullOrWhiteSpace(line.Text)) continue;
                    double t = line.At - lyricOffset;
                    double x = Math.Round(width * t / durationSec);
                    bool section = t - lastTime >= 6;
                    lastTime = t;
                    if (x < 0 || x > width || x - previous < 3) continue;
                    drawing.BeginFigure(new Point(x, 18), false, false);
                    drawing.LineTo(new Point(x, section ? 25 : 21), true, false);
                    previous = x;
                }
            }
            geometry.Freeze();
            lyricTicks.Data = geometry;
        }

        void RefreshTimeline()
        {
            RefreshLyricTicks();
            double current = dragging ? pendingSec : positionSec;
            double ratio = durationSec > 0 ? Math.Max(0,Math.Min(1,current/durationSec)) : 0;
            double x = ratio * seekArea.ActualWidth;
            seekFill.Width = x;
            seekShift.X = x - 5;
            int elapsed = (int)Math.Max(0,current);
            int left = durationSec > 0 ? (int)Math.Ceiling(Math.Max(0,durationSec-current)) : -1;
            if (elapsed != lastElapsed) { lastElapsed = elapsed; clock.Text = FormatTimestamp(elapsed); }
            if (left != lastRemaining) { lastRemaining = left; remaining.Text = left >= 0 ? "−" + FormatTimestamp(left) : "–:––"; }
        }
        int lastElapsed = -2, lastRemaining = -2;

        void BuildTimeline()
        {
            clock.Foreground = Ink("#D2E4E1");
            clock.VerticalAlignment = VerticalAlignment.Center;
            clock.Width = 52;
            DockPanel.SetDock(clock,Dock.Left);
            DockPanel.SetDock(remaining,Dock.Right);
            timeline.Children.Add(clock);
            timeline.Children.Add(remaining);
            timeline.Children.Add(seekArea);
            seekArea.Children.Add(new Border { Height = 5, Background = Ink("#363B48"), CornerRadius = new CornerRadius(2.5) });
            seekFill.Background = new LinearGradientBrush(Color.FromRgb(92,180,202),Color.FromRgb(146,236,205),0);
            seekArea.Children.Add(seekFill);
            seekArea.Children.Add(lyricTicks);
            seekArea.Children.Add(seekDot);
            ToolTipService.SetInitialShowDelay(seekArea, 80);
            ToolTipService.SetShowDuration(seekArea, 30000);
            System.Windows.Automation.AutomationProperties.SetHelpText(seekArea, "Oklarla 5 saniye, Ctrl ve oklarla söz satırı değiştir.");
            seekDot.RenderTransform = seekShift;
            System.Windows.Automation.AutomationProperties.SetName(seekArea,"Şarkı konumu");
            seekArea.SizeChanged += delegate { RefreshTimeline(); };
            seekArea.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) {
                if (!seekable || !seekArea.CaptureMouse()) return;
                seekArea.Focus();
                dragging = true;
                pendingSec = SeekAt(e.GetPosition(seekArea).X, seekArea.ActualWidth, durationSec);
                RefreshTimeline();
                e.Handled = true;
            };
            seekArea.MouseMove += delegate(object sender, MouseEventArgs e) {
                if (!seekable) return;
                double at = SeekAt(e.GetPosition(seekArea).X,seekArea.ActualWidth,durationSec);
                seekHint.Text = SeekCaption(timelineLines, at, lyricOffset);
                seekArea.ToolTip = seekHint;
                if (dragging) { pendingSec = at; RefreshTimeline(); }
            };
            seekArea.LostMouseCapture += delegate { dragging = false; RefreshTimeline(); };
            seekArea.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) {
                if (!dragging) return;
                double at = SeekAt(e.GetPosition(seekArea).X,seekArea.ActualWidth,durationSec);
                seekArea.ReleaseMouseCapture();
                if (seekable && SeekToSpotifyRequested != null) SeekToSpotifyRequested(seekKey,at);
                e.Handled = true;
            };
            seekArea.PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Escape && dragging) { seekArea.ReleaseMouseCapture(); e.Handled = true; return; }
                if (!seekable || dragging || (e.Key != Key.Left && e.Key != Key.Right)) return;
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    double target = AdjacentLyric(timelineLines, positionSec, lyricOffset, e.Key == Key.Right);
                    if (target >= 0 && target < durationSec && SeekToSpotifyRequested != null)
                        SeekToSpotifyRequested(seekKey, target);
                }
                else if (SeekSpotifyRequested != null) SeekSpotifyRequested(e.Key == Key.Left ? -5 : 5);
                e.Handled = true;
            };
        }

        internal static bool NeedsLyricsRecoveryBanner(LyricsStatusKind kind, RecoveryAction actions)
        {
            if (actions != RecoveryAction.None) return true;
            return kind == LyricsStatusKind.Missing
                || kind == LyricsStatusKind.NetworkError
                || kind == LyricsStatusKind.InvalidFile
                || kind == LyricsStatusKind.PermissionDenied
                || kind == LyricsStatusKind.SaveError
                || kind == LyricsStatusKind.PlainText;
        }

        // Legacy signature retained so existing callers remain backward-compatible, delegating to typed rules when used directly.
        internal static bool NeedsLyricsRecoveryBanner(string statusText)
        {
            if (string.IsNullOrWhiteSpace(statusText)) return false;
            return statusText.IndexOf("bulunamadı", StringComparison.OrdinalIgnoreCase) >= 0
                || statusText.IndexOf("kurulamadı", StringComparison.OrdinalIgnoreCase) >= 0
                || statusText.IndexOf("Zamanlamasız", StringComparison.OrdinalIgnoreCase) >= 0
                || statusText.IndexOf("geçersiz", StringComparison.OrdinalIgnoreCase) >= 0
                || statusText.IndexOf("erişilemiyor", StringComparison.OrdinalIgnoreCase) >= 0
                || statusText.IndexOf("alınamadı", StringComparison.OrdinalIgnoreCase) >= 0
                || statusText.IndexOf("okunamadı", StringComparison.OrdinalIgnoreCase) >= 0
                || statusText.IndexOf("verilmedi", StringComparison.OrdinalIgnoreCase) >= 0
                || statusText.IndexOf("kaydedilemedi", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void UpdateRecoveryBannerState()
        {
            bool hasRetrySave = nowPlayingRetrySaveBtn.Visibility == Visibility.Visible;
            bool showRecovery = NeedsLyricsRecoveryBanner(currentLyricsStatus, currentLyricsActions)
                || hasRetrySave;
            lyricsStatusBanner.Visibility = showRecovery ? Visibility.Visible : Visibility.Collapsed;
            lyricsLoadingBar.Visibility = currentLyricsStatus == LyricsStatusKind.Loading ? Visibility.Visible : Visibility.Collapsed;

            bool hasDetail = !string.IsNullOrWhiteSpace(currentLyricsDetail);
            toggleStatusDetailsBtn.Visibility = (showRecovery && hasDetail) ? Visibility.Visible : Visibility.Collapsed;
            if (!showRecovery || !hasDetail) statusDetailText.Visibility = Visibility.Collapsed;
        }

        internal void ApplyAlbumCrossfadeProgressForTest(ImageSource outgoing, ImageSource incoming, double progress01)
        {
            double p = Math.Max(0.0, Math.Min(1.0, progress01));
            double eased = Ahenk.UI.Motion.AhenkMotion.EaseOutCubic.Ease(p);
            jacket.Outgoing.BeginAnimation(UIElement.OpacityProperty, null);
            cover.BeginAnimation(UIElement.OpacityProperty, null);
            jacket.Outgoing.Source = outgoing;
            jacket.Outgoing.Opacity = 1.0 - eased;
            jacket.Outgoing.Visibility = eased < 0.999 ? Visibility.Visible : Visibility.Collapsed;
            cover.Source = incoming;
            cover.Opacity = eased;
            showVinyl = incoming != null;
            waitingStageOverlay.Visibility = Visibility.Collapsed;
            UpdateCinematicBackdrop(eased < 0.5 ? outgoing : incoming);
            // Smooth backdrop tint interpolation between outgoing teal and incoming amber
            stageHaloStop.Color = Color.FromArgb(
                130,
                (byte)(110 + (235 - 110) * eased),
                (byte)(210 + (115 - 210) * eased),
                (byte)(195 + (82 - 195) * eased));
            PositionVinyl();
        }

        internal void SyncPlayerForTest(PlaybackSnapshot snap) { SyncPlayer(snap); }
        internal bool IsQuickControlsVisibleForTest { get { return rightQuickPanel.Visibility == Visibility.Visible; } }

        void SyncPlayer(PlaybackSnapshot snap)
        {
            bool idle = !snap.IsDemo && !snap.IsLocalFile && string.IsNullOrEmpty(snap.Key);
            seekable = !idle && snap.CanSeek && snap.Duration > 0;
            if (dragging && (!seekable || seekKey != snap.Key)) seekArea.ReleaseMouseCapture();
            seekKey = snap.Key;
            durationSec = snap.Duration;
            positionSec = snap.Position;
            seekArea.Cursor = seekable ? Cursors.Hand : Cursors.Arrow;
            seekArea.Focusable = seekable;
            seekDot.Visibility = seekable ? Visibility.Visible : Visibility.Hidden;
            if (!seekable) seekArea.ToolTip = null;
            timeline.Visibility = transportGlassPill.Visibility = playerActions.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
            idleOnboardingCard.Visibility = idle ? Visibility.Visible : Visibility.Collapsed;
            artistLine.Visibility = string.IsNullOrWhiteSpace(snap.Artist) ? Visibility.Collapsed : Visibility.Visible;
            bool allowRecoveryControls = !idle && !snap.IsDemo && !snap.IsLocalFile;
            retryLookup.Visibility = allowRecoveryControls && (currentLyricsActions == RecoveryAction.None || (currentLyricsActions & RecoveryAction.RetryLookup) != 0)
                ? Visibility.Visible : Visibility.Collapsed;
            importLyrics.Visibility = !idle && (currentLyricsActions == RecoveryAction.None || (currentLyricsActions & RecoveryAction.SelectLrc) != 0)
                ? Visibility.Visible : Visibility.Collapsed;
            UpdateRecoveryBannerState();
            RefreshTimeline();
            if (snap.IsPlaying && showVinyl && (boundSettings == null || !boundSettings.ReducedMotion))
                glossSpin.Angle = (snap.Position*9)%360;
        }
        readonly GradientStop auraLeft = new GradientStop(), auraRight = new GradientStop();

        static Border AuraLayer(GradientStop color, double x, double y)
        {
            var center = new Point(x, y);
            var brush = new RadialGradientBrush { Center = center, GradientOrigin = center, RadiusX = .35, RadiusY = .57 };
            brush.GradientStops.Add(color);
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0,0,0,0), 1));
            return new Border { Background = brush };
        }

        internal static double AuraOpacity(string mode, double intensity, bool hasCover)
        {
            if (!hasCover || !String.Equals(mode, "Aurora", StringComparison.OrdinalIgnoreCase) || Double.IsNaN(intensity)) return 0;
            return Math.Min(.5, Math.Max(0, intensity) * .005);
        }

        void RefreshAura()
        {
            var s = boundSettings;
            double opacity = s == null ? 0 : AuraOpacity(s.BackgroundMode, s.BackgroundIntensity, cover.Source != null);
            if (albumAura.Opacity != opacity) albumAura.Opacity = opacity;
            stageHalo.Opacity = cover.Source != null ? Math.Max(0.32, opacity * 1.35) : 0.12;
        }

        internal static double AlbumSide(double width, double height)
        {
            return Math.Max(100, Math.Min(width - 48, Math.Max(150, Math.Min(510, height - 430))));
        }

        FrameworkElement BuildNowPlayingPage(LightSettings lighting)
        {
            var stack = new StackPanel { MaxWidth = 840, VerticalAlignment = VerticalAlignment.Center };
            var stageGlowBrush = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.5),
                GradientOrigin = new Point(0.5, 0.5),
                RadiusX = 0.52,
                RadiusY = 0.52
            };
            stageGlowBrush.GradientStops.Add(stageHaloStop);
            stageGlowBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
            stageHalo.Background = stageGlowBrush;
            stageHalo.Margin = new Thickness(-34, -22, -34, -22);

            stage.ClipToBounds = true;
            stage.Margin = new Thickness(0, 0, 0, 2);
            stage.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 38, ShadowDepth = 12, Opacity = 0.68 };
            var backdrop = new LinearGradientBrush { StartPoint = new Point(0,0), EndPoint = new Point(1,1) };
            backdrop.GradientStops.Add(stageGradStart);
            backdrop.GradientStops.Add(stageGradEnd);
            stage.Background = backdrop;
            record.RenderTransformOrigin = new Point(0.5, 0.5);
            var pressing = PressVinyl();
            record.Children.Add(new Image { Source = pressing, Margin = new Thickness(15) });

            stage.Children.Add(record);
            record.Visibility = Visibility.Collapsed;

            // Sleek Spotify waiting stage overlay (replaces empty vinyl when no album cover is present)
            var waitBg = new RadialGradientBrush(Color.FromArgb(72, 91, 228, 195), Color.FromArgb(220, 11, 15, 24))
            {
                Center = new Point(0.5, 0.45), GradientOrigin = new Point(0.5, 0.45), RadiusX = 0.72, RadiusY = 0.72
            };
            waitBg.Freeze();
            waitingStageOverlay.Background = waitBg;
            var waitContent = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var waitIcon = AhenkDesignSystem.CreateVectorIcon(AhenkIcons.WaveLogo, 54, AhenkTokens.DefaultAccent, 2.6);
            waitIcon.HorizontalAlignment = HorizontalAlignment.Center;
            waitIcon.Margin = new Thickness(0, 0, 0, 14);
            waitContent.Children.Add(waitIcon);
            waitContent.Children.Add(new TextBlock
            {
                Text = "AHENK",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.DefaultAccent),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 4)
            });
            waitContent.Children.Add(new TextBlock
            {
                Text = "Spotify Bekleniyor",
                FontSize = 13,
                Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextSecondary),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            waitingStageOverlay.Children.Add(waitContent);
            stage.Children.Add(waitingStageOverlay);

            cover.Stretch = Stretch.Uniform;
            cover.Cursor = Cursors.Hand;
            cover.ToolTip = "Albüm Sineması tam ekranını aç";
            cover.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
            {
                if (e.Handled || cover.Source == null || waitingStageOverlay.Visibility == Visibility.Visible) return;
                e.Handled = true;
                Raise(OpenAlbumCinemaRequested);
            };
            stage.Children.Add(jacket.Outgoing);
            stage.Children.Add(cover);
            stage.Children.Add(stageFrame);
            stage.Children.Add(preview);
            RenderOptions.SetBitmapScalingMode(cover, BitmapScalingMode.HighQuality);
            albumAura.Children.Add(AuraLayer(auraLeft, .30, .40));
            albumAura.Children.Add(AuraLayer(auraRight, .70, .60));
            albumAura.Margin = new Thickness(0,-26,0,-20);

            // Cinematic Artwork blurred album-art depth backdrop + vignette
            var cinGrid = new Grid();
            cinematicBackdropImg.Effect = new BlurEffect { Radius = 36, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance };
            cinGrid.Children.Add(cinematicBackdropImg);
            var cinVignette = new RadialGradientBrush(Color.FromArgb(40, 8, 12, 20), Color.FromArgb(228, 7, 10, 17))
            {
                Center = new Point(0.5, 0.5), GradientOrigin = new Point(0.5, 0.5), RadiusX = 0.72, RadiusY = 0.72
            };
            cinVignette.Freeze();
            cinGrid.Children.Add(new Border { Background = cinVignette });
            cinematicBackdropLayer.Child = cinGrid;

            var hero = new Grid();
            hero.Children.Add(albumAura);
            hero.Children.Add(cinematicBackdropLayer);
            hero.Children.Add(stageHalo);
            sleeve.RenderTransform = sleeveShift;
            sleeve.Margin = new Thickness(0,4,0,12);
            sleeve.Children.Add(new Image { Source = pressing, RenderTransformOrigin = new Point(.5,.5), RenderTransform = glossSpin });
            sleeve.Visibility = Visibility.Collapsed;
            stage.RenderTransform = jacketShift;
            hero.Children.Add(sleeve);
            hero.Children.Add(stage);
            stack.Children.Add(hero);

            song.FontSize = 36;
            song.FontWeight = FontWeights.SemiBold;
            song.Foreground = Ink("#F6F8FC");
            artistLine.FontSize = 18;
            artistLine.Foreground = Ink("#BFC8D8");
            prevVerse.FontSize = 13;
            prevVerse.Foreground = Ink("#ABB5C9");
            prevVerse.Opacity = 0.88;
            prevVerse.Margin = new Thickness(0, 2, 0, 0);
            prevVerse.Visibility = Visibility.Collapsed;
            verse.FontSize = 18;
            verse.FontWeight = FontWeights.SemiBold;
            verse.Margin = new Thickness(0, 2, 0, 0);
            verse.Cursor = Cursors.Hand;
            verse.ToolTip = "Tam ekran söz sahnesini aç";
            verse.MouseLeftButtonDown += delegate { Raise(OpenWordsStageRequested); };
            nextVerse.FontSize = 13;
            nextVerse.Foreground = Ink("#ABB5C9");
            nextVerse.Opacity = 0.88;
            nextVerse.Margin = new Thickness(0, 1, 0, 2);
            nextVerse.Visibility = Visibility.Collapsed;
            foreach (var text in new[] { song, artistLine, prevVerse, verse, nextVerse })
            {
                text.TextAlignment = TextAlignment.Center;
                text.TextTrimming = TextTrimming.CharacterEllipsis;
                text.TextWrapping = TextWrapping.NoWrap;
                if (text != verse && text != prevVerse && text != nextVerse)
                    text.SetBinding(ToolTipProperty, new System.Windows.Data.Binding("Text") { Source = text });
                stack.Children.Add(text);
            }
            stack.Children.Add(lyricsLoadingBar);
            BuildTimeline();

            var idleStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var idleLogo = AhenkDesignSystem.CreateVectorIcon(AhenkIcons.WaveLogo, 34, AhenkTokens.DefaultAccent, 2.2);
            idleLogo.HorizontalAlignment = HorizontalAlignment.Center;
            idleLogo.Margin = new Thickness(0, 0, 0, 8);
            idleStack.Children.Add(idleLogo);
            idleStack.Children.Add(new TextBlock
            {
                Text = "Spotify’da bir parça açın veya Kıyıda demosunu başlatın",
                FontSize = 13.5,
                Foreground = Ink("#D4DCEA"),
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10)
            });
            AddButton(connect, AhenkDesignSystem.CreatePrimaryButton("Spotify’ı aç", AhenkTokens.DefaultAccent), "Spotify’ı aç", delegate {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("spotify:") { UseShellExecute = true }); }
                catch (System.ComponentModel.Win32Exception) { ShowNotification(new AppNotification { Severity = NotificationSeverity.Error, Category = NotificationCategory.Playback, Message = "Spotify masaüstü uygulaması başlatılamadı." }); }
            });
            AddButton(connect, AhenkDesignSystem.CreateSecondaryButton("Demoyu dinle"), "Demoyu dinle", delegate { Raise(ToggleDemoRequested); });
            idleStack.Children.Add(connect);
            idleOnboardingCard.Background = AhenkDesignSystem.FrozenBrush(Color.FromRgb(16, 20, 28), 0.80);
            idleOnboardingCard.BorderBrush = AhenkDesignSystem.FrozenBrush(Color.FromArgb(44, 255, 255, 255));
            idleOnboardingCard.BorderThickness = new Thickness(1);
            idleOnboardingCard.CornerRadius = new CornerRadius(16);
            idleOnboardingCard.Padding = new Thickness(22, 14, 22, 10);
            idleOnboardingCard.Child = idleStack;
            stack.Children.Add(idleOnboardingCard);

            stack.Children.Add(timeline);
            var controls = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            transportGlassPill.Child = controls;
            stack.Children.Add(transportGlassPill);
            AddButton(controls, backTime, "−15 sn", delegate { if (SeekSpotifyRequested != null) SeekSpotifyRequested(-15); });
            AddButton(controls, prevButton, "Önceki", delegate { if (SendSpotifyCommandRequested != null) SendSpotifyCommandRequested("previous"); });
            AddButton(controls, pauseButton, "Duraklat", delegate { Raise(TogglePlaybackRequested); });
            AddButton(controls, nextButton, "Sonraki", delegate { if (SendSpotifyCommandRequested != null) SendSpotifyCommandRequested("next"); });
            AddButton(controls, skipButton, "+5 sn", delegate { if (SkipLocalRequested != null) SkipLocalRequested(5); });
            AddButton(controls, forwardTime, "+15 sn", delegate { if (SeekSpotifyRequested != null) SeekSpotifyRequested(15); });

            StyleTransport(prevButton, "Önceki", AhenkIcons.Previous, false);
            StyleTransport(pauseButton, "Oynat", AhenkIcons.Play, true);
            StyleTransport(nextButton, "Sonraki", AhenkIcons.Next, false);
            foreach (var small in new[] { backTime, forwardTime, skipButton })
            {
                small.Margin = new Thickness(8, 0, 8, 0);
                small.Background = Brushes.Transparent;
                small.BorderThickness = new Thickness(0);
                small.Foreground = Ink("#CFD9E8");
            }

            var row = playerActions;
            stack.Children.Add(row);
            AddButton(row, AhenkDesignSystem.CreatePrimaryButton("Söz sahnesi", AhenkTokens.DefaultAccent), "Söz sahnesi", delegate { Raise(OpenWordsStageRequested); });
            AddButton(row, new Button(), "Albüm sahnesi", delegate { Raise(OpenAlbumStageRequested); });
            AddButton(row, new Button(), "Panorama", delegate { Raise(StartPanoramaRequested); });
            AddButton(row, new Button(), "Mini oynatıcı", delegate { Raise(MiniPlayerRequested); });

            var recoveryStack = new StackPanel();
            var recovery = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            status.VerticalAlignment = VerticalAlignment.Center;
            status.Margin = new Thickness(4, 0, 12, 6);
            status.Foreground = Ink("#EEF3FA");
            status.MaxWidth = 360;
            status.TextWrapping = TextWrapping.Wrap;
            recovery.Children.Add(status);
            AddButton(recovery, retryLookup, "Yeniden ara", delegate { Raise(ReSearchLyricsRequested); });
            AddButton(recovery, importLyrics, "LRC seç", delegate { Raise(ImportLyricsRequested); });
            AddButton(recovery, nowPlayingRetrySaveBtn, "Tekrar kaydet", delegate { Raise(RetrySaveManualLyricsRequested); });
            toggleStatusDetailsBtn.Margin = new Thickness(0, 0, 8, 8);
            toggleStatusDetailsBtn.Click += delegate
            {
                statusDetailText.Text = currentLyricsDetail ?? "";
                statusDetailText.Visibility = statusDetailText.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            };
            recovery.Children.Add(toggleStatusDetailsBtn);
            recoveryStack.Children.Add(recovery);
            recoveryStack.Children.Add(statusDetailText);
            lyricsStatusBanner.Child = recoveryStack;
            lyricsStatusBanner.Background = AhenkDesignSystem.FrozenBrush(Color.FromRgb(22, 26, 36), 0.86);
            lyricsStatusBanner.BorderBrush = AhenkDesignSystem.FrozenBrush(Color.FromArgb(56, 237, 165, 119));
            lyricsStatusBanner.BorderThickness = new Thickness(1);
            lyricsStatusBanner.CornerRadius = new CornerRadius(12);
            lyricsStatusBanner.Padding = new Thickness(12, 4, 12, 3);
            lyricsStatusBanner.Margin = new Thickness(0, 3, 0, 0);
            lyricsStatusBanner.Visibility = Visibility.Collapsed;
            stack.Children.Add(lyricsStatusBanner);

            var legRow = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            legRow.Children.Add(legacyOffsetText);
            var legAcceptBtn = AhenkDesignSystem.CreatePrimaryButton("Bu kayda uygula", AhenkTokens.DefaultAccent);
            legAcceptBtn.Padding = new Thickness(10, 4, 10, 4); legAcceptBtn.FontSize = 11.5; legAcceptBtn.Margin = new Thickness(0, 0, 6, 0);
            legAcceptBtn.Click += delegate { Raise(AcceptLegacyOffsetRequested); };
            var legSkipBtn = AhenkDesignSystem.CreateSecondaryButton("Şimdilik atla");
            legSkipBtn.Padding = new Thickness(10, 4, 10, 4); legSkipBtn.FontSize = 11.5;
            legSkipBtn.Click += delegate { legacyOffsetBanner.Visibility = Visibility.Collapsed; Raise(DismissLegacyOffsetRequested); };
            legRow.Children.Add(legAcceptBtn);
            legRow.Children.Add(legSkipBtn);
            legacyOffsetBanner.Child = legRow;
            legacyOffsetBanner.Background = AhenkDesignSystem.FrozenBrush(Color.FromRgb(28, 26, 22), 0.90);
            legacyOffsetBanner.BorderBrush = AhenkDesignSystem.FrozenBrush(Color.FromArgb(120, 245, 190, 105));
            legacyOffsetBanner.BorderThickness = new Thickness(1);
            legacyOffsetBanner.CornerRadius = new CornerRadius(12);
            legacyOffsetBanner.Padding = new Thickness(12, 6, 12, 6);
            stack.Children.Add(legacyOffsetBanner);

            var extras = new StackPanel();
            var files = new WrapPanel();
            AddButton(files, demo, "Demoyu aç", delegate { Raise(ToggleDemoRequested); });
            AddButton(files, new Button(), "Dosya aç", delegate { Raise(OpenFileRequested); });
            AddButton(files, new Button(), "Sözleri yeniden ara", delegate { Raise(ReSearchLyricsRequested); });
            AddButton(files, new Button(), "LRC dosyası seç", delegate { Raise(ImportLyricsRequested); });
            extras.Children.Add(files);
            var themesHdr = Label("Hızlı Paletler ve Atmosferler", 13.5, "#F2E8DF");
            themesHdr.FontWeight = FontWeights.SemiBold;
            themesHdr.Margin = new Thickness(2, 4, 0, 8);
            extras.Children.Add(themesHdr);

            var paletteStrip = new WrapPanel();
            extras.Children.Add(paletteStrip);
            AddPresetChip(paletteStrip, "Gelgit", "#59E4BC", "#7F9FFF", lighting);
            AddPresetChip(paletteStrip, "Kor", "#FFAE64", "#F16B9D", lighting);
            AddPresetChip(paletteStrip, "Gece", "#B592FF", "#6ED3F1", lighting);

            extras.Children.Add(quickScenesStrip);

            stack.Children.Add(new Expander { Header = "Demo, dosyalar ve hızlı sahneler", Content = extras,
                Foreground = Ink("#D4DFEE"), FontWeight = FontWeights.Medium, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) });
            return stack;
        }
    }
}
