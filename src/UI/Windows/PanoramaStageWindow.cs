using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lyrics;
using Ahenk.Services.Displays;
using Ahenk.Services.Lighting;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Ahenk.UI.Theme;
using Line = Ahenk.Domain.Line;

namespace Ahenk.UI.Windows
{
    // Phase 5.7 — Per-monitor full-screen viewport window connected to one shared virtual stage.
    internal sealed class PanoramaStageWindow : Window
    {
        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

        readonly TranslateTransform relayShift = new TranslateTransform();
        readonly ScaleTransform focusScaleTransform = new ScaleTransform(1.0, 1.0);
        readonly TransformGroup stageTransform = new TransformGroup();
        readonly Grid canvas = new Grid { Background = Brushes.Black, ClipToBounds = true };
        readonly LyricStageHost stageHost = new LyricStageHost { StageAtmosphere = true };
        Grid ambientLayer;
        AmbientScene ambientScene;
        LyricStageHost ambientWords;
        DispatcherTimer ambientClock;
        LightSettings ambientSettings;
        string ambientTitle, ambientArtist;
        ImageSource ambientCover;
        Color ambientPrimary, ambientSecondary;
        bool ambientReduced;
        public bool AmbientMode { get; set; }
        bool ClockVisible { get { return AmbientMode || (viewport != null && viewport.AssignedRole == "Clock"); } }
        public event Action AmbientToggleRequested;
        Border ambientDock;
        Button ambientPlay;
        DispatcherTimer hideDock;

        static Button AmbientButton(string label, string tip)
        {
            var button = new Button {
                Content = label, ToolTip = tip, FontFamily = new FontFamily("Segoe UI Symbol"),
                FontSize = 17, Width = 48, Height = 38, Foreground = Brushes.White,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand, Focusable = false
            };
            var shell = new FrameworkElementFactory(typeof(Border));
            shell.SetValue(Border.CornerRadiusProperty, new CornerRadius(18));
            shell.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(ContentPresenter.ContentProperty, new TemplateBindingExtension(ContentControl.ContentProperty));
            shell.AppendChild(content);
            button.Template = new ControlTemplate(typeof(Button)) { VisualTree = shell };
            button.MouseEnter += delegate { button.Background = AhenkDesignSystem.FrozenBrush(Colors.White, .15); };
            button.MouseLeave += delegate { button.Background = Brushes.Transparent; };
            return button;
        }

        void CreateAmbientDock()
        {
            ambientPlay = AmbientButton("▶", "Oynat");
            var close = AmbientButton("×", "Sahneden çık (Esc)");
            ambientPlay.Click += delegate { if (AmbientToggleRequested != null) AmbientToggleRequested(); };
            close.Click += delegate { if (EscapePressed != null) EscapePressed(); };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(ambientPlay);
            buttons.Children.Add(new Border { Width = 1, Height = 18, Background = AhenkDesignSystem.FrozenBrush(Colors.White, .22) });
            buttons.Children.Add(close);
            ambientDock = new Border {
                Child = buttons, CornerRadius = new CornerRadius(24), Padding = new Thickness(5, 4, 5, 4),
                VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 24), Background = AhenkDesignSystem.FrozenBrush(Color.FromRgb(13,16,28), .88),
                BorderThickness = new Thickness(1), BorderBrush = AhenkDesignSystem.FrozenBrush(Colors.White, .22),
                Visibility = Visibility.Collapsed
            };
            canvas.Children.Add(ambientDock);
            hideDock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2500) };
            hideDock.Tick += delegate { hideDock.Stop(); ambientDock.Visibility = Visibility.Collapsed; };
            PreviewMouseMove += delegate {
                if (!ClockVisible) return;
                ambientDock.Visibility = Visibility.Visible;
                hideDock.Stop();
                hideDock.Start();
            };
            Closed += delegate { hideDock.Stop(); };
        }

        void RefreshAmbient()
        {
            var s = ambientSettings;
            if (s == null || !ClockVisible) return;
            ambientScene.Update(DateTime.Now, ambientCover, s.ShowStageMetadata ? ambientTitle : "",
                s.ShowStageMetadata ? ambientArtist : "", ambientPrimary, ambientSecondary,
                s.ScreensaverShowClock, ambientReduced, s.ScreensaverOledShift,
                Math.Max(0, Math.Min(1, s.ScreensaverDimPercent * .01)), s.AmbientBackdrop, s.AmbientWallpaperPath);
        }

        void EnsureAmbientLayer()
        {
            if (ambientLayer == null)
            {
                // Local WPF dimensions follow this display's DPI and orientation. Never slice
                // a single clock or bubble across the shared panorama's bezel boundaries.
                ambientLayer = new Grid { Background = Brushes.Black, IsHitTestVisible = false };
                ambientLayer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(45, GridUnitType.Star) });
                ambientLayer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(55, GridUnitType.Star) });
                ambientScene = new AmbientScene();
                Grid.SetRowSpan(ambientScene, 2);
                ambientLayer.Children.Add(ambientScene);
                ambientWords = new LyricStageHost { ClipToBounds = true };
                ambientWords.SetStyle(LyricStyleId.Messenger);
                Grid.SetRow(ambientWords, 1);
                ambientLayer.Children.Add(ambientWords);
                canvas.Children.Insert(canvas.Children.IndexOf(rim), ambientLayer);
                CreateAmbientDock();
                ambientClock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                ambientClock.Tick += delegate { RefreshAmbient(); };
                Closed += delegate { ambientClock.Stop(); };
            }
            if (!ambientClock.IsEnabled)
            {
                ambientLayer.Visibility = Visibility.Visible;
                ambientClock.Start();
            }
        }
        readonly Rim rim = new Rim();
        readonly Border outgoing = new Border { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        string lastScene;
        long transition;

        void FadePreviousScene()
        {
            var drawing = VisualTreeHelper.GetDrawing(stageHost);
            if (drawing == null || stageHost.ActualWidth < 1 || stageHost.ActualHeight < 1) return;
            var prior = drawing.CloneCurrentValue();
            if (!prior.CanFreeze) return;
            prior.Freeze();
            var group = new DrawingGroup();
            var area = new Rect(0,0,stageHost.ActualWidth,stageHost.ActualHeight);
            using (var dc = group.Open())
            {
                dc.DrawRectangle(Brushes.Black, null, area);
                dc.DrawDrawing(prior);
            }
            group.Freeze();
            outgoing.Background = new DrawingBrush(group) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = area };
            outgoing.Visibility = Visibility.Visible;
            long id = ++transition;
            var fade = new System.Windows.Media.Animation.DoubleAnimation(1,0,TimeSpan.FromMilliseconds(380)) {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut }
            };
            fade.Completed += delegate {
                if (id != transition) return;
                outgoing.Visibility = Visibility.Collapsed;
                outgoing.Background = null;
                outgoing.BeginAnimation(OpacityProperty,null);
            };
            outgoing.BeginAnimation(OpacityProperty,fade);
        }
        readonly JacketTransition insetTransition = new JacketTransition(), fallbackTransition = new JacketTransition();
        readonly Image artInset = new Image { Stretch = Stretch.Uniform };
        readonly Grid insetFrame = new Grid { Width = 144, Height = 144, Margin = new Thickness(36),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        readonly StackPanel fallback = new StackPanel { VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed, MaxWidth = 540 };
        readonly Grid fallbackFrame = new Grid { Width = 240, Height = 240 };
        readonly Image fallbackCover = new Image { Stretch = Stretch.Uniform };
        readonly TextBlock fallbackTitle = new TextBlock { FontSize = 30, Foreground = Brushes.White,
            Margin = new Thickness(0, 16, 0, 6), TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock fallbackDetail = new TextBlock { FontSize = 17, Foreground = Brushes.LightGray,
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };

        internal static void ShowDisplayNumber(DisplayDescriptor display)
        {
            var badge = new Window {
                ShowActivated = false, ShowInTaskbar = false, Topmost = true, WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize, Width = 240, Height = 150, Background = Brushes.Black,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Content = new TextBlock { Text = display.MonitorNumber.ToString(), Foreground = Brushes.White,
                    FontSize = 78, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center }
            };
            var bounds = display.PhysicalBounds;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            badge.SourceInitialized += delegate {
                int w = (int)Math.Min(bounds.Width, 240 * Math.Max(1, display.DpiScale));
                int h = (int)Math.Min(bounds.Height, 150 * Math.Max(1, display.DpiScale));
                SetWindowPos(new WindowInteropHelper(badge).Handle, IntPtr.Zero,
                    (int)(bounds.X + (bounds.Width-w)/2), (int)(bounds.Y + (bounds.Height-h)/2), w, h, 0x0014);
            };
            timer.Tick += delegate { timer.Stop(); badge.Close(); };
            badge.Closed += delegate { timer.Stop(); };
            badge.Show();
            timer.Start();
        }
        readonly Border identifyOverlay = new Border
        {
            Background = AhenkDesignSystem.FrozenBrush(Color.FromRgb(10, 12, 18), 0.86),
            BorderBrush = AhenkDesignSystem.FrozenBrush(AhenkTokens.DefaultAccent, 0.9),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(24),
            Padding = new Thickness(34, 18, 34, 18),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        readonly TextBlock identifyLabel = new TextBlock
        {
            FontSize = 68,
            FontWeight = FontWeights.Bold,
            Foreground = AhenkDesignSystem.FrozenBrush(AhenkTokens.TextPrimary),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        readonly DispatcherTimer identifyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2200) };

        DisplayViewport viewport;

        public event Action EscapePressed;
        internal LyricStageHost Host { get { return ClockVisible && ambientWords != null ? ambientWords : stageHost; } }
        internal Rim RimControl { get { return rim; } }

        public PanoramaStageWindow(DisplayViewport initialViewport)
        {
            Title = "Ahenk · Panorama Sahne";
            WindowStartupLocation = WindowStartupLocation.Manual;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Background = Brushes.Black;
            Content = canvas;

            identifyOverlay.Child = identifyLabel;
            stageTransform.Children.Add(focusScaleTransform);
            stageTransform.Children.Add(relayShift);
            stageHost.RenderTransformOrigin = new Point(0.5, 0.5);
            stageHost.RenderTransform = stageTransform;
            canvas.Children.Add(stageHost);
            fallbackFrame.Children.Add(fallbackTransition.Outgoing);
            fallbackFrame.Children.Add(fallbackCover);
            fallback.Children.Add(fallbackFrame);
            fallback.Children.Add(fallbackTitle);
            fallback.Children.Add(fallbackDetail);
            insetFrame.Children.Add(insetTransition.Outgoing);
            insetFrame.Children.Add(artInset);
            canvas.Children.Add(insetFrame);
            canvas.Children.Add(fallback);
            canvas.Children.Add(outgoing);
            canvas.Children.Add(rim);
            canvas.Children.Add(identifyOverlay);

            identifyTimer.Tick += delegate
            {
                identifyTimer.Stop();
                identifyOverlay.Visibility = Visibility.Collapsed;
            };

            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && EscapePressed != null)
                {
                    e.Handled = true;
                    EscapePressed();
                }
            };

            SourceInitialized += delegate { ApplyPhysicalPlacement(); };
            ApplyViewport(initialViewport, Size.Empty);
        }

        public void ApplyViewport(DisplayViewport vp, Size virtualSceneSize)
        {
            viewport = vp;
            rim.SetEdgeViewport(vp);
            stageHost.SceneAnchor = vp != null && vp.AssignedRole == "Panorama" ? vp.SceneAnchor : null;
            stageHost.InvalidateVisual();
            if (vp == null || vp.Display == null) return;

            if (string.Equals(vp.AssignedRole, "AlbumCanvas", StringComparison.OrdinalIgnoreCase))
            {
                stageHost.SetStyle(LyricStyleId.AlbumCanvas);
                stageHost.PanoramaViewport = null;
                stageHost.PanoramaVirtualSize = null;
                stageHost.Visibility = Visibility.Visible;
            }
            else if (string.Equals(vp.AssignedRole, "Ambient", StringComparison.OrdinalIgnoreCase))
            {
                stageHost.Visibility = Visibility.Collapsed;
                stageHost.PanoramaViewport = null;
                stageHost.PanoramaVirtualSize = null;
            }
            else if (vp.AssignedRole != "Panorama")
            {
                stageHost.Visibility = Visibility.Visible;
                stageHost.PanoramaViewport = null;
                stageHost.PanoramaVirtualSize = null;
            }
            else
            {
                stageHost.Visibility = Visibility.Visible;
                if (virtualSceneSize.Width > 1 && virtualSceneSize.Height > 1)
                {
                    stageHost.PanoramaViewport = vp.ViewportRect;
                    stageHost.PanoramaVirtualSize = virtualSceneSize;
                }
                else
                {
                    stageHost.PanoramaViewport = null;
                    stageHost.PanoramaVirtualSize = null;
                }
            }

            ApplyPhysicalPlacement();
        }

        void ApplyPhysicalPlacement()
        {
            if (viewport == null || viewport.Display == null) return;
            var b = viewport.Display.PhysicalBounds;
            var lb = viewport.Display.LogicalBounds;
            Left = lb.Left;
            Top = lb.Top;
            Width = Math.Max(160, lb.Width);
            Height = Math.Max(120, lb.Height);

            var handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
                SetWindowPos(handle, IntPtr.Zero, (int)b.X, (int)b.Y, (int)b.Width, (int)b.Height, 0x0014);
        }

        public void FlashIdentifyBadge(int screenNumber)
        {
            identifyLabel.Text = screenNumber.ToString();
            identifyOverlay.Visibility = Visibility.Visible;
            identifyTimer.Stop();
            identifyTimer.Start();
        }

        internal bool NeedsTransitionFrame { get { return stageHost.Visibility == Visibility.Visible && (stageHost.IsCoverTransitioning || coverChanged); } }
        bool coverChanged;
        ImageSource lastFrameCover;

        static readonly List<Line> introLines = new List<Line>();
        internal static bool IsTitleScreen(DisplayViewport vp, bool middle)
        {
            if (vp == null || vp.AssignedRole != "Panorama") return true;
            return vp.SceneAnchor.HasValue ? vp.ViewportRect.Contains(vp.SceneAnchor.Value) : middle;
        }

        public void SyncFrame(
            List<Line> lines,
            LyricTimingKind timingKind,
            double lyricTime,
            double audioLevel,
            bool reducedMotion,
            AudioFrame audioFrame,
            LightSettings settings,
            ImageSource coverArt,
            string trackTitle,
            string trackArtist,
            bool isPlaying,
            long seekGeneration,
            LyricStyleId globalStyle,
            LightState surroundLightState, bool fetchingLyrics = false, bool middle = true, Ahenk.Services.Displays.DisplayTopology topology = null)
        {
            double sample = lyricTime;
            string choreoMode = LightSettings.NormalizeDualChoreographyMode(settings != null ? settings.DualChoreographyMode : null);
            bool isParticipatingRelay = viewport != null && viewport.RelayIndex >= 0;
            bool relay = viewport != null && (viewport.AssignedRole == "Relay" || isParticipatingRelay);
            bool clock = ClockVisible && settings != null;
            if ((clock || reducedMotion || stageHost.Visibility != Visibility.Visible) && outgoing.Visibility == Visibility.Visible)
            {
                this.transition++;
                outgoing.BeginAnimation(OpacityProperty, null);
                outgoing.Visibility = Visibility.Collapsed;
                outgoing.Background = null;
            }
            if (clock)
            {
                lastScene = null;
                fallback.Visibility = insetFrame.Visibility = Visibility.Collapsed;
                EnsureAmbientLayer();
                string symbol = isPlaying ? "Ⅱ" : "▶";
                if (!Equals(ambientPlay.Content, symbol))
                {
                    ambientPlay.Content = symbol;
                    ambientPlay.ToolTip = isPlaying ? "Duraklat" : "Oynat";
                }
                ambientSettings = settings;
                ambientCover = coverArt;
                ambientTitle = trackTitle;
                ambientArtist = trackArtist;
                ambientReduced = reducedMotion;
                ambientPrimary = surroundLightState == null ? Colors.Aquamarine : surroundLightState.Primary;
                ambientSecondary = surroundLightState == null ? Colors.MediumPurple : surroundLightState.Secondary;
                RefreshAmbient();
                ambientWords.SetPalette(ambientPrimary, ambientSecondary);
                ambientWords.Sync(lines ?? introLines, timingKind, lyricTime, audioLevel, reducedMotion, audioFrame,
                    settings, coverArt, trackTitle, trackArtist, isPlaying, false, seekGeneration);
                ApplyRim(settings, surroundLightState);
                return;
            }
            if (ambientLayer != null && ambientLayer.Visibility == Visibility.Visible)
            {
                ambientClock.Stop();
                hideDock.Stop();
                ambientDock.Visibility = Visibility.Collapsed;
                ambientLayer.Visibility = Visibility.Collapsed;
                ambientSettings = null;
                ambientCover = null;
            }
            if (viewport != null && !string.Equals(viewport.AssignedRole, "AlbumCanvas", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(viewport.AssignedRole, "Ambient", StringComparison.OrdinalIgnoreCase))
            {
                LyricStyleId chosen;
                var nextStyle = string.Equals(viewport.AssignedRole, "Relay", StringComparison.OrdinalIgnoreCase)
                    ? (globalStyle == LyricStyleId.CodeFlow ? LyricStyleId.CodeFlow : LyricStyleId.KineticType) :
                    viewport.AssignedRole == "Panorama" && settings != null && settings.PanoramaFocusMode == "AlbumHero"
                    ? LyricStyleId.AlbumCanvas : Enum.TryParse(viewport.AssignedRole, out chosen) ? chosen : globalStyle;
                string scene = settings == null ? "" : settings.ActiveSceneId ?? "";
                if (lastScene != null && !reducedMotion && IsVisible && stageHost.IsVisible && stageHost.Opacity >= .99 &&
                    (nextStyle != stageHost.ActiveStyle || scene != lastScene)) FadePreviousScene();
                lastScene = scene;
                stageHost.SetStyle(nextStyle);
            }

            coverChanged = !ReferenceEquals(lastFrameCover, coverArt);
            lastFrameCover = coverArt;
            bool withArt = viewport != null && viewport.AssignedRole == "Panorama" && settings != null
                && settings.PanoramaFocusMode == "LyricsAndCover" && viewport.ViewportRect.Left == 0;
            double intro = stageHost.ActiveStyle == LyricStyleId.AlbumCanvas ? 0 : LrcParser.IntroRemaining(lines, lyricTime);
            bool focus = IsTitleScreen(viewport, middle);
            withArt = withArt && intro <= 0;
            string transition = settings == null ? null : settings.TrackTransitionStyle;
            insetFrame.Visibility = withArt && coverArt != null && lines != null && lines.Count > 0
                ? Visibility.Visible : Visibility.Collapsed;
            var insetSource = insetFrame.Visibility == Visibility.Visible ? coverArt : null;
            if (artInset.Source != insetSource || (reducedMotion && (artInset.OpacityMask != null || artInset.HasAnimatedProperties)))
                insetTransition.Set(artInset, insetSource, reducedMotion, transition);
            bool unavailable = lines == null || lines.Count == 0 || (relay && (timingKind == LyricTimingKind.None ||
                timingKind == LyricTimingKind.Instrumental || timingKind == LyricTimingKind.PlainText));
            var choreoState = DualPerspective.EvaluateChoreography(viewport, topology, settings, lines, timingKind, lyricTime, audioLevel, reducedMotion, out sample);
            stageHost.Opacity = (relay && !unavailable && intro <= 0) ? choreoState.StageOpacity : 1.0;
            double dx = 0;
            if (relay && !reducedMotion && stageHost.Opacity > 0)
            {
                if (choreoMode == "WordJourney" || choreoMode == "FocusTransfer")
                    dx = choreoState.StageShiftX;
                else if (stageHost.Opacity < 1)
                {
                    double distance = Math.Min(52, ActualWidth * .036);
                    dx = distance * (1 - stageHost.Opacity) * (sample < lyricTime ? 1 : -1);
                }
            }
            if (relayShift.X != dx) relayShift.X = dx;
            double sc = (!reducedMotion && relay && !unavailable && intro <= 0) ? choreoState.FocusScale : 1.0;
            if (Math.Abs(focusScaleTransform.ScaleX - sc) > 1e-4)
            {
                focusScaleTransform.ScaleX = sc;
                focusScaleTransform.ScaleY = sc;
            }
            stageHost.SetChoreographyState(choreoState);
            bool empty = focus && stageHost.Visibility == Visibility.Visible && (intro > 0 || unavailable)
                && stageHost.ActiveStyle != LyricStyleId.AlbumCanvas;
            double fade = reducedMotion || intro <= 0 ? 1 : Math.Min(1, intro / .85);
            fallback.Opacity = fade * fade * (3 - 2 * fade);
            fallback.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            var fallbackSource = empty ? coverArt : null;
            fallbackFrame.Visibility = fallbackSource == null ? Visibility.Collapsed : Visibility.Visible;
            if (fallbackCover.Source != fallbackSource || (reducedMotion && (fallbackCover.OpacityMask != null || fallbackCover.HasAnimatedProperties)))
                fallbackTransition.Set(fallbackCover, fallbackSource, reducedMotion, transition);
            if (empty)
            {
                bool showMeta = settings == null || settings.ShowStageMetadata;
                fallbackTitle.Text = showMeta ? (trackTitle ?? "") : "";
                string state = intro > 0 ? "İlk sözlere " + (int)Math.Ceiling(intro) + " sn"
                    : fetchingLyrics ? "Şarkı sözleri aranıyor…"
                    : timingKind == LyricTimingKind.Instrumental ? "Enstrümantal"
                    : timingKind == LyricTimingKind.PlainText ? "Zaman damgasız sözler" : "Senkronlu söz yok";
                fallbackDetail.Text = showMeta && !string.IsNullOrWhiteSpace(trackArtist) ? trackArtist + "  ·  " + state : state;
            }
            if (stageHost.Visibility == Visibility.Visible)
            {
                stageHost.Sync(intro > 0 || empty ? introLines : lines, timingKind, sample, audioLevel, reducedMotion, audioFrame, settings, coverArt, trackTitle, trackArtist, isPlaying, false, seekGeneration);
            }

            ApplyRim(settings, surroundLightState);
        }

        void ApplyRim(LightSettings settings, LightState surroundLightState)
        {
            if (surroundLightState != null)
            {
                if (settings != null)
                {
                    rim.ForceRaster = settings.PanoramaSoftwareRim;
                    rim.Shape(settings.Thickness, settings.Width);
                }
                var scoped = CloneLightWithEdgeMask(surroundLightState, viewport);
                rim.ApplyState(scoped);
                if (!ClockVisible) stageHost.SetPalette(scoped.Primary, scoped.Secondary);
            }
        }

        readonly LightState maskedFrame = new LightState();
        LightState CloneLightWithEdgeMask(LightState src, DisplayViewport vp)
        {
            var dst = maskedFrame;
            dst.CopyFrom(src);
            if (vp != null)
            {
                dst.EdgeTopMask = vp.EdgeTop ? src.EdgeTopMask : 0.0;
                dst.EdgeBottomMask = vp.EdgeBottom ? src.EdgeBottomMask : 0.0;
                dst.EdgeLeftMask = vp.EdgeLeft ? src.EdgeLeftMask : 0.0;
                dst.EdgeRightMask = vp.EdgeRight ? src.EdgeRightMask : 0.0;
                if (!vp.EdgeTop || !vp.EdgeBottom || !vp.EdgeLeft || !vp.EdgeRight)
                    dst.RenderRevision = unchecked(src.RenderRevision + (ulong)(vp.AssignedIndex + 1));
            }
            return dst;
        }
    }
}
