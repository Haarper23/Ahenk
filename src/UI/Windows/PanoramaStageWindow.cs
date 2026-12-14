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

        readonly Grid canvas = new Grid { Background = Brushes.Black, ClipToBounds = true };
        readonly LyricStageHost stageHost = new LyricStageHost { StageAtmosphere = true };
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
        readonly Image artInset = new Image { Width = 144, Height = 144, Margin = new Thickness(36),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Stretch = Stretch.Uniform };
        readonly StackPanel fallback = new StackPanel { VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed, MaxWidth = 540 };
        readonly Image fallbackCover = new Image { Width = 240, Height = 240, Stretch = Stretch.Uniform };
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
        internal LyricStageHost Host { get { return stageHost; } }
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
            canvas.Children.Add(stageHost);
            fallback.Children.Add(fallbackCover);
            fallback.Children.Add(fallbackTitle);
            fallback.Children.Add(fallbackDetail);
            canvas.Children.Add(artInset);
            canvas.Children.Add(fallback);
            canvas.Children.Add(outgoing);
            canvas.Children.Add(rim);
            canvas.Children.Add(identifyOverlay);

            identifyTimer.Tick += delegate
            {
                identifyTimer.Stop();
                identifyOverlay.Visibility = Visibility.Collapsed;
            };

            KeyDown += (s, e) =>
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
            LightState surroundLightState, bool fetchingLyrics = false, bool middle = true)
        {
            if (viewport != null && !string.Equals(viewport.AssignedRole, "AlbumCanvas", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(viewport.AssignedRole, "Ambient", StringComparison.OrdinalIgnoreCase))
            {
                LyricStyleId chosen;
                var nextStyle = viewport.AssignedRole == "Panorama" && settings != null && settings.PanoramaFocusMode == "AlbumHero"
                    ? LyricStyleId.AlbumCanvas : Enum.TryParse(viewport.AssignedRole, out chosen) ? chosen : globalStyle;
                string scene = settings == null ? "" : settings.ActiveSceneId ?? "";
                if (lastScene != null && !reducedMotion && IsVisible && stageHost.IsVisible &&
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
            artInset.Source = withArt ? coverArt : null;
            artInset.Visibility = withArt && coverArt != null && lines != null && lines.Count > 0
                ? Visibility.Visible : Visibility.Collapsed;
            bool empty = focus && stageHost.Visibility == Visibility.Visible && (intro > 0 || lines == null || lines.Count == 0)
                && stageHost.ActiveStyle != LyricStyleId.AlbumCanvas;
            double fade = reducedMotion || intro <= 0 ? 1 : Math.Min(1, intro / .85);
            fallback.Opacity = fade * fade * (3 - 2 * fade);
            fallback.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            if (fallbackCover.Source != (empty ? coverArt : null)) fallbackCover.Source = empty ? coverArt : null;
            if (empty)
            {
                bool showMeta = settings == null || settings.ShowStageMetadata;
                fallbackCover.Visibility = coverArt != null ? Visibility.Visible : Visibility.Collapsed;
                fallbackTitle.Text = showMeta ? (trackTitle ?? "") : "";
                string state = intro > 0 ? "İlk sözlere " + (int)Math.Ceiling(intro) + " sn"
                    : fetchingLyrics ? "Şarkı sözleri aranıyor…"
                    : timingKind == LyricTimingKind.Instrumental ? "Enstrümantal"
                    : timingKind == LyricTimingKind.PlainText ? "Zaman damgasız sözler" : "Senkronlu söz yok";
                fallbackDetail.Text = showMeta && !string.IsNullOrWhiteSpace(trackArtist) ? trackArtist + "  ·  " + state : state;
            }
            if (stageHost.Visibility == Visibility.Visible)
            {
                stageHost.Sync(intro > 0 ? introLines : lines, timingKind, lyricTime, audioLevel, reducedMotion, audioFrame, settings, coverArt, trackTitle, trackArtist, isPlaying, false, seekGeneration);
            }

            if (surroundLightState != null)
            {
                if (settings != null)
                {
                    rim.ForceRaster = settings.PanoramaSoftwareRim;
                    rim.Shape(settings.Thickness, settings.Width);
                }
                var scoped = CloneLightWithEdgeMask(surroundLightState, viewport);
                rim.ApplyState(scoped);
                stageHost.SetPalette(scoped.Primary, scoped.Secondary);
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
