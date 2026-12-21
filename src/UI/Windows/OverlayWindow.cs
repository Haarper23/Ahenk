using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lighting;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Line = Ahenk.Domain.Line;

namespace Ahenk.UI.Windows
{
    internal sealed class OverlayWindow : Window
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

        const int GwlExStyle = -20;
        const int WsExTransparent = 0x20;
        const int WsExToolWindow = 0x80;
        const int WsExNoActivate = 0x08000000;

        System.Drawing.Rectangle bounds;
        readonly Grid root = new Grid();
        readonly Canvas lyricsCanvas = new Canvas();
        readonly Rim edges = new Rim();
        readonly Border lyricsBox = new Border();
        readonly Grid lyricsInner = new Grid();
        readonly LyricStageHost desktopHost = new LyricStageHost();
        readonly TextBlock editHintLabel = new TextBlock();

        // Fallback compatibility caption for legacy Render/ApplyLightState overload
        readonly TextBlock legacyCaption = new TextBlock();
        readonly Border legacyPlate = new Border();
        readonly KaraokeRenderer legacyKaraoke;

        bool editMode;
        bool isDragging;
        Point dragStartWin;
        double dragStartBoxLeft;
        double dragStartBoxTop;

        string currentPosMode = "BottomCenter";
        double customNormX = 0.50;
        double customNormY = 0.85;

        public event Action<double> RenderCpuMeasured;
        public event Action<double, double> CustomPositionChanged;

        public void ResetLyricsEnvelope()
        {
            desktopHost.ResetAudioEnvelope();
        }

        bool studioSelfAvoidance;

        public bool IsStudioSelfAvoidanceActive { get { return studioSelfAvoidance; } }

        void UpdateLyricsVisibility()
        {
            lyricsCanvas.Visibility = (studioSelfAvoidance && !editMode) ? Visibility.Hidden : Visibility.Visible;
        }

        public void SetStudioSelfAvoidance(bool suppress)
        {
            studioSelfAvoidance = suppress;
            UpdateLyricsVisibility();
        }

        public void SetCustomStory(Ahenk.UI.LyricsEngine.LyricStoryDocument doc)
        {
            desktopHost.SetCustomStory(doc);
        }

        public OverlayWindow()
        {
            legacyKaraoke = new KaraokeRenderer(legacyCaption);
            edges.RenderCpuMeasured += ms => { if (RenderCpuMeasured != null) RenderCpuMeasured(ms); };
            desktopHost.RenderCpuMeasured += ms => { if (RenderCpuMeasured != null) RenderCpuMeasured(ms); };
            desktopHost.SetDesktopOverlayMode(true);
            desktopHost.SetStyle(LyricStyleId.Minimal);

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            Left = Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;

            SourceInitialized += delegate
            {
                ApplyClickThroughStyle();
                Place(bounds);
            };
            ContentRendered += delegate { Place(bounds); LayoutLyricsBox(); };
            SizeChanged += delegate
            {
                legacyPlate.MaxWidth = Math.Max(1, ActualWidth * .8);
                LayoutLyricsBox();
            };

            Content = root;
            root.Children.Add(edges);
            root.Children.Add(lyricsCanvas);

            // Unified Desktop Lyrics container
            lyricsBox.CornerRadius = new CornerRadius(12);
            lyricsBox.BorderThickness = new Thickness(1.5);
            lyricsBox.BorderBrush = Brushes.Transparent;
            lyricsBox.Background = Brushes.Transparent;
            lyricsInner.Children.Add(desktopHost);

            editHintLabel.Text = "Sürükleyerek konumlandırın  ·  Ayarlar’dan Konum Düzenleme’yi kapatın";
            editHintLabel.FontSize = 11.5;
            editHintLabel.Foreground = new SolidColorBrush(Color.FromRgb(248, 212, 160));
            editHintLabel.HorizontalAlignment = HorizontalAlignment.Center;
            editHintLabel.VerticalAlignment = VerticalAlignment.Top;
            editHintLabel.Margin = new Thickness(0, 4, 0, 0);
            editHintLabel.Visibility = Visibility.Collapsed;
            lyricsInner.Children.Add(editHintLabel);

            lyricsBox.Child = lyricsInner;
            lyricsBox.Visibility = Visibility.Hidden;
            lyricsCanvas.Children.Add(lyricsBox);

            lyricsBox.MouseLeftButtonDown += OnLyricsBoxMouseDown;
            lyricsBox.MouseMove += OnLyricsBoxMouseMove;
            lyricsBox.MouseLeftButtonUp += OnLyricsBoxMouseUp;

            // Legacy TextBlock plate kept collapsed unless legacy single-line Render/ApplyLightState is called
            legacyPlate.Child = legacyCaption;
            legacyPlate.HorizontalAlignment = HorizontalAlignment.Center;
            legacyPlate.VerticalAlignment = VerticalAlignment.Bottom;
            legacyPlate.Margin = new Thickness(30, 0, 30, 85);
            legacyPlate.MaxWidth = Width * 0.8;
            legacyPlate.Padding = new Thickness(22, 8, 22, 10);
            legacyPlate.CornerRadius = new CornerRadius(13);
            legacyPlate.Background = new SolidColorBrush(Color.FromArgb(215, 16, 19, 27));
            legacyCaption.TextAlignment = TextAlignment.Center;
            legacyCaption.TextWrapping = TextWrapping.Wrap;
            legacyCaption.FontSize = 30;
            legacyCaption.FontWeight = FontWeights.SemiBold;
            root.Children.Add(legacyPlate);
            legacyPlate.Visibility = Visibility.Hidden;
        }

        void ApplyClickThroughStyle()
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            int ex = GetWindowLong(hwnd, GwlExStyle);
            ex |= WsExNoActivate | WsExToolWindow;
            if (editMode) ex &= ~WsExTransparent;
            else ex |= WsExTransparent;
            SetWindowLong(hwnd, GwlExStyle, ex);
        }

        public void SetLyricsEditMode(bool enabled)
        {
            if (editMode == enabled) return;
            editMode = enabled;
            isDragging = false;
            ApplyClickThroughStyle();

            if (editMode)
            {
                lyricsBox.BorderBrush = new SolidColorBrush(Color.FromRgb(231, 177, 140));
                lyricsBox.Background = new SolidColorBrush(Color.FromArgb(145, 18, 18, 26));
                lyricsBox.Cursor = Cursors.SizeAll;
                editHintLabel.Visibility = Visibility.Visible;
                lyricsBox.Visibility = Visibility.Visible;
                legacyPlate.Visibility = Visibility.Hidden;
            }
            else
            {
                lyricsBox.BorderBrush = Brushes.Transparent;
                lyricsBox.Background = Brushes.Transparent;
                lyricsBox.Cursor = null;
                editHintLabel.Visibility = Visibility.Collapsed;
                if (IsMouseCaptured) ReleaseMouseCapture();
            }
            LayoutLyricsBox();
            UpdateLyricsVisibility();
        }

        void OnLyricsBoxMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!editMode) return;
            isDragging = true;
            dragStartWin = e.GetPosition(lyricsCanvas);
            dragStartBoxLeft = Canvas.GetLeft(lyricsBox);
            dragStartBoxTop = Canvas.GetTop(lyricsBox);
            if (double.IsNaN(dragStartBoxLeft)) dragStartBoxLeft = 0;
            if (double.IsNaN(dragStartBoxTop)) dragStartBoxTop = 0;
            lyricsBox.CaptureMouse();
            e.Handled = true;
        }

        void OnLyricsBoxMouseMove(object sender, MouseEventArgs e)
        {
            if (!editMode || !isDragging || e.LeftButton != MouseButtonState.Pressed) return;
            double w = ActualWidth > 20 ? ActualWidth : Width;
            double h = ActualHeight > 20 ? ActualHeight : Height;
            Point cur = e.GetPosition(lyricsCanvas);
            double nextL = Math.Max(16, Math.Min(w - lyricsBox.Width - 16, dragStartBoxLeft + (cur.X - dragStartWin.X)));
            double nextT = Math.Max(16, Math.Min(h - lyricsBox.Height - 16, dragStartBoxTop + (cur.Y - dragStartWin.Y)));
            Canvas.SetLeft(lyricsBox, nextL);
            Canvas.SetTop(lyricsBox, nextT);
            customNormX = Math.Max(0.05, Math.Min(0.95, (nextL + lyricsBox.Width * 0.5) / Math.Max(1, w)));
            customNormY = Math.Max(0.05, Math.Min(0.95, (nextT + lyricsBox.Height * 0.5) / Math.Max(1, h)));
            currentPosMode = "Custom";
        }

        void OnLyricsBoxMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!isDragging) return;
            isDragging = false;
            if (lyricsBox.IsMouseCaptured) lyricsBox.ReleaseMouseCapture();
            if (CustomPositionChanged != null)
                CustomPositionChanged(customNormX, customNormY);
        }

        void LayoutLyricsBox()
        {
            double w = ActualWidth > 40 ? ActualWidth : Width;
            double h = ActualHeight > 40 ? ActualHeight : Height;
            if (w < 40 || h < 40) return;

            bool cornerAnchor = string.Equals(currentPosMode, "BottomLeft", StringComparison.OrdinalIgnoreCase)
                || string.Equals(currentPosMode, "BottomRight", StringComparison.OrdinalIgnoreCase);

            double boxW = cornerAnchor ? Math.Min(720, Math.Max(280, w * 0.44)) : Math.Min(1160, Math.Max(320, w * 0.76));
            double boxH = Math.Min(210, Math.Max(118, h * 0.165));
            lyricsBox.Width = boxW;
            lyricsBox.Height = boxH;

            double left;
            double top;
            if (string.Equals(currentPosMode, "TopCenter", StringComparison.OrdinalIgnoreCase))
            {
                left = (w - boxW) * 0.5;
                top = h * 0.055;
            }
            else if (string.Equals(currentPosMode, "Center", StringComparison.OrdinalIgnoreCase))
            {
                left = (w - boxW) * 0.5;
                top = (h - boxH) * 0.5;
            }
            else if (string.Equals(currentPosMode, "BottomLeft", StringComparison.OrdinalIgnoreCase))
            {
                left = w * 0.045;
                top = h - boxH - h * 0.075;
            }
            else if (string.Equals(currentPosMode, "BottomRight", StringComparison.OrdinalIgnoreCase))
            {
                left = w - boxW - w * 0.045;
                top = h - boxH - h * 0.075;
            }
            else if (string.Equals(currentPosMode, "Custom", StringComparison.OrdinalIgnoreCase))
            {
                left = Math.Max(16, Math.Min(w - boxW - 16, w * customNormX - boxW * 0.5));
                top = Math.Max(16, Math.Min(h - boxH - 16, h * customNormY - boxH * 0.5));
            }
            else
            {
                left = (w - boxW) * 0.5;
                top = h - boxH - h * 0.075;
            }

            Canvas.SetLeft(lyricsBox, left);
            Canvas.SetTop(lyricsBox, top);
        }

        public void Place(System.Drawing.Rectangle area)
        {
            bounds = area;
            var handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero && !bounds.IsEmpty)
                SetWindowPos(handle, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x14);
        }

        public void SetQualityTier(string tier) { edges.SetQualityTier(tier); }
        public void Flow(double phase) { edges.Flow(phase); }
        public void SetCaptionSize(double value) { legacyCaption.FontSize = value; }
        public void Shape(double thickness, double spread) { edges.Shape(thickness, spread); }

        public void Palette(Color primary, Color secondary)
        {
            Color c = primary;
            while ((0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) < 162)
            {
                c = Color.FromRgb(
                    (byte)(c.R + (255 - c.R) * 0.22),
                    (byte)(c.G + (255 - c.G) * 0.22),
                    (byte)(c.B + (255 - c.B) * 0.22));
            }
            legacyKaraoke.SetColor(c);
            edges.Palette(primary, secondary);
            desktopHost.SetPalette(primary, secondary);
        }

        public void Render(double peak, Line line, double time)
        {
            edges.Intensity(peak);
            lyricsBox.Visibility = editMode ? Visibility.Visible : Visibility.Hidden;
            legacyPlate.Visibility = line == null || line.Text.Length == 0 ? Visibility.Hidden : Visibility.Visible;
            legacyKaraoke.Draw(line, time);
        }

        public void ApplyLightState(LightState state, Line line, double time)
        {
            if (state != null)
            {
                edges.ApplyState(state);
                Color c = state.Primary;
                while ((0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) < 162)
                {
                    c = Color.FromRgb(
                        (byte)(c.R + (255 - c.R) * 0.22),
                        (byte)(c.G + (255 - c.G) * 0.22),
                        (byte)(c.B + (255 - c.B) * 0.22));
                }
                legacyKaraoke.SetColor(c);
                desktopHost.SetPalette(state.Primary, state.Secondary);
            }
            lyricsBox.Visibility = editMode ? Visibility.Visible : Visibility.Hidden;
            legacyPlate.Visibility = line == null || line.Text.Length == 0 ? Visibility.Hidden : Visibility.Visible;
            legacyKaraoke.Draw(line, time);
        }

        // Unified Engine path for Phase 4 Desktop Lyrics
        public void ApplyUnifiedState(
            LightState state,
            List<Line> lines,
            LyricTimingKind timingKind,
            double lyricTime,
            double lyricsAudioLevel,
            AudioFrame audioFrame,
            LightSettings settings,
            ImageSource coverArt,
            string title,
            string artist,
            bool isPlaying,
            bool showLyrics,
            long seekGeneration = 0)
        {
            if (state != null)
            {
                edges.ApplyState(state);
                desktopHost.SetPalette(state.Primary, state.Secondary);
            }

            legacyPlate.Visibility = Visibility.Hidden;

            if (settings != null)
            {
                string nextPos = LightSettings.NormalizeDesktopLyricsPosition(settings.DesktopLyricsPosition);
                if (!isDragging && (currentPosMode != nextPos
                    || Math.Abs(customNormX - settings.DesktopLyricsCustomX) > 0.002
                    || Math.Abs(customNormY - settings.DesktopLyricsCustomY) > 0.002))
                {
                    currentPosMode = nextPos;
                    customNormX = settings.DesktopLyricsCustomX;
                    customNormY = settings.DesktopLyricsCustomY;
                    LayoutLyricsBox();
                }

                LyricStyleId targetStyle = settings.DesktopLyricsUseActiveStyle
                    ? LyricFrameContext.ParseStyle(settings.EffectiveStyle)
                    : LyricStyleId.Minimal;
                // AlbumCanvas is meant for full canvases; fall back to Minimal cleanly in transparent desktop mode
                if (targetStyle == LyricStyleId.AlbumCanvas)
                    targetStyle = LyricStyleId.Minimal;
                desktopHost.SetStyle(targetStyle);
            }

            bool hasSync = lines != null && lines.Count > 0 && showLyrics;
            if (!hasSync && !editMode)
            {
                lyricsBox.Visibility = Visibility.Hidden;
                return;
            }

            lyricsBox.Visibility = Visibility.Visible;
            if (hasSync)
            {
                desktopHost.Sync(
                    lines,
                    timingKind,
                    lyricTime,
                    lyricsAudioLevel,
                    settings != null && settings.ReducedMotion,
                    audioFrame,
                    settings,
                    coverArt,
                    title,
                    artist,
                    isPlaying,
                    false,
                    seekGeneration);
            }
        }
    }
}
