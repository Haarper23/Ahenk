using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Ahenk.Domain;
using Ahenk.Services.Audio;
using Ahenk.Services.Lyrics;
using Ahenk.Services.Lighting;
using Ahenk.UI.Controls;
using Ahenk.UI.LyricsEngine;
using Line = Ahenk.Domain.Line;

namespace Ahenk.UI.Windows
{
    internal sealed class JacketTransition
    {
        internal readonly Image Outgoing = new Image { Stretch = Stretch.Uniform, IsHitTestVisible = false };
        readonly Ahenk.UI.Motion.CancelableTransitionToken token = new Ahenk.UI.Motion.CancelableTransitionToken();
        internal long DebugRevision { get { return token.CurrentGeneration; } }

        static DoubleAnimation Tween(double from, double to, double ms)
        {
            return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms))
            {
                EasingFunction = Ahenk.UI.Motion.AhenkMotion.EaseInOutSine,
                FillBehavior = FillBehavior.Stop
            };
        }

        static void Scale(Image image, double from, double to, int ms)
        {
            var scale = new ScaleTransform(to, to);
            image.RenderTransformOrigin = new Point(.5, .5);
            image.RenderTransform = scale;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, Tween(from, to, ms));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, Tween(from, to, ms));
        }

        internal void Cancel(Image cover)
        {
            token.NextGeneration();
            if (cover != null)
            {
                cover.BeginAnimation(UIElement.OpacityProperty, null);
                cover.Opacity = 1.0;
                cover.RenderTransform = Transform.Identity;
                cover.OpacityMask = null;
            }
            Outgoing.BeginAnimation(UIElement.OpacityProperty, null);
            Outgoing.Opacity = 1.0;
            Outgoing.RenderTransform = Transform.Identity;
            Outgoing.Source = null;
        }

        internal void Set(Image cover, ImageSource next, bool reduced, string configured = "Automatic")
        {
            bool unchanged = ReferenceEquals(cover.Source, next);
            if (unchanged && !reduced) return;
            long current = token.NextGeneration();
            // Spotify clears artwork before its thumbnail arrives. Continue the existing
            // fade from its current opacity instead of bringing the old cover back.
            bool awaiting = cover.Source == null;
            var previous = awaiting ? Outgoing.Source : cover.Source;
            double opacity = awaiting ? Outgoing.Opacity : cover.Opacity;
            cover.BeginAnimation(UIElement.OpacityProperty, null);
            Outgoing.BeginAnimation(UIElement.OpacityProperty, null);
            cover.RenderTransform = Outgoing.RenderTransform = Transform.Identity;
            cover.OpacityMask = null;
            cover.Source = next;
            Outgoing.Source = null;
            if (!cover.IsVisible || reduced || !SystemParameters.ClientAreaAnimation) return;

            string style = Ahenk.App.TrackTransitionController.ResolveEffectiveStyle(configured, false);
            int ms = Ahenk.App.TrackTransitionController.ResolveDurationMs(style, false);
            if (previous != null && opacity > 0.001)
            {
                Outgoing.Source = previous;
                if (style == "DepthShift" || style == "VelvetFade")
                    Scale(Outgoing, 1, style == "DepthShift" ? .86 : .97, ms);
                var fade = Tween(opacity, 0, style == "VelvetFade" ? ms * .78 : ms);
                fade.Completed += delegate {
                    if (!token.IsValid(current)) return;
                    Outgoing.Source = null;
                    Outgoing.BeginAnimation(UIElement.OpacityProperty, null);
                };
                Outgoing.BeginAnimation(UIElement.OpacityProperty, fade);
            }
            if (next == null) return;
            if (style == "LightSweep")
            {
                var sweep = new TranslateTransform(1.2, 0);
                cover.OpacityMask = new LinearGradientBrush(Colors.White, Colors.Transparent,
                    new Point(0, 0), new Point(.23, .045)) { RelativeTransform = sweep };
                var reveal = Tween(-.5, 1.2, ms);
                reveal.Completed += delegate { if (token.IsValid(current)) cover.OpacityMask = null; };
                sweep.BeginAnimation(TranslateTransform.XProperty, reveal);
                return;
            }
            if (style == "DepthShift" || style == "VelvetFade")
                Scale(cover, style == "DepthShift" ? .81 : .965, 1, ms);
            if (style == "VelvetFade")
            {
                // Hold the initial state during the delayed entrance.
                var frames = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                frames.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                frames.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms * .18))));
                frames.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), Ahenk.UI.Motion.AhenkMotion.EaseInOutSine));
                cover.BeginAnimation(UIElement.OpacityProperty, frames);
            }
            else cover.BeginAnimation(UIElement.OpacityProperty, Tween(0, 1, ms));
        }
    }

    internal sealed class SessionStageWindow : Window
    {
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

        System.Drawing.Rectangle bounds;
        readonly Grid canvas = new Grid(), controls = new Grid(), art = new Grid();
        readonly Rim light = new Rim();
        readonly LyricStageHost sky = new LyricStageHost { StageAtmosphere = true };
        readonly Image crossfadeOverlay = new Image { Stretch = Stretch.Fill, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        readonly JacketTransition jacket = new JacketTransition();
        readonly Image cover = new Image { Stretch = Stretch.Uniform }, backdrop = new Image { Stretch = Stretch.UniformToFill, Opacity = .18 };
        readonly StackPanel album = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        readonly TextBlock title = CreateText(32), artist = CreateText(18), empty = CreateText(20), time = CreateText(14);
        readonly StackPanel introStrip = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 12, 0, 0) };
        readonly TextBlock introText = CreateText(14);
        readonly ScaleTransform introProgress = new ScaleTransform(0, 1);
        readonly Grid record = new Grid();
        readonly RadialGradientBrush dawn = AlbumWash(), dusk = AlbumWash();
        readonly Grid albumLights = new Grid { IsHitTestVisible = false };
        readonly Grid ambientLayer = new Grid { Background = Brushes.Black, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        readonly AmbientScene ambientScene = new AmbientScene();
        AlbumCinemaScene cinema;
        readonly Button sleeveButton = new Button { Content = "Kapak  ·  C", Visibility = Visibility.Collapsed, Margin = new Thickness(4,0,4,0) };
        internal LyricStageHost AmbientHost { get { return ambientWords; } }
        readonly LyricStageHost ambientWords = new LyricStageHost { ClipToBounds = true };
        readonly TextBlock galleryLyric = new TextBlock
        {
            FontSize = 19, FontWeight = FontWeights.Medium, Foreground = new SolidColorBrush(Color.FromArgb(220, 236, 244, 248)),
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0), Visibility = Visibility.Collapsed
        };
        readonly TranslateTransform cinemaAlbumShift = new TranslateTransform();
        readonly TranslateTransform cinemaSkyShift = new TranslateTransform();
        readonly ScaleTransform cinemaSkyScale = new ScaleTransform(1, 1);
        readonly TransformGroup cinemaSkyTransforms = new TransformGroup();
        bool cinemaAlbumRight;
        FullscreenPresentationMode presentationMode = FullscreenPresentationMode.LyricDream;
        public FullscreenPresentationMode PresentationMode { get { return presentationMode; } }
        public event Action<FullscreenPresentationMode> PresentationModeChanged;

        static RadialGradientBrush AlbumWash()
        {
            var brush = new RadialGradientBrush { RadiusX = .49, RadiusY = .74 };
            brush.GradientStops.Add(new GradientStop(Colors.Black, 0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0,0,0,0), 1));
            return brush;
        }

        internal static double CoverSide(double width, double height, bool metadata)
        {
            return Math.Max(1, Math.Min(width * .78, height * (metadata ? .61 : .76)));
        }

        void ArrangeAlbum()
        {
            double w = canvas.ActualWidth, h = canvas.ActualHeight;
            if (w <= 0 || h <= 0) return;

            if (presentationMode == FullscreenPresentationMode.AhenkCinema)
            {
                bool portrait = h > w * 1.08;
                bool ultrawide = w > h * 2.15;
                if (portrait)
                {
                    double side = Math.Max(100, Math.Min(w * 0.56, h * 0.34));
                    art.Width = art.Height = side;
                    title.MaxWidth = artist.MaxWidth = galleryLyric.MaxWidth = Math.Max(120, w * 0.80);
                    title.FontSize = Math.Max(16, Math.Min(42, h * 0.036));
                    artist.FontSize = Math.Max(12, Math.Min(22, h * 0.020));
                    cinemaAlbumShift.X = 0;
                    cinemaAlbumShift.Y = -h * 0.22;
                    cinemaSkyScale.ScaleX = cinemaSkyScale.ScaleY = 0.88;
                    cinemaSkyShift.X = 0;
                    cinemaSkyShift.Y = h * 0.20;
                }
                else
                {
                    double sideFrac = ultrawide ? 0.28 : 0.32;
                    double side = Math.Max(110, Math.Min(w * sideFrac, h * 0.46));
                    art.Width = art.Height = side;
                    title.MaxWidth = artist.MaxWidth = galleryLyric.MaxWidth = Math.Max(160, side * 1.25);
                    title.FontSize = Math.Max(16, Math.Min(38, h * 0.036));
                    artist.FontSize = Math.Max(12, Math.Min(20, h * 0.020));
                    double dir = cinemaAlbumRight ? 1.0 : -1.0;
                    double splitX = w * (ultrawide ? 0.21 : 0.23);
                    cinemaAlbumShift.X = dir * splitX;
                    cinemaAlbumShift.Y = 0;
                    cinemaSkyScale.ScaleX = cinemaSkyScale.ScaleY = 0.56;
                    cinemaSkyShift.X = -dir * w * (ultrawide ? 0.19 : 0.21);
                    cinemaSkyShift.Y = 0;
                }
                title.Margin = new Thickness(0, Math.Min(20, h * .022), 0, 4);
                return;
            }

            cinemaAlbumShift.X = 0; cinemaAlbumShift.Y = 0;
            cinemaSkyShift.X = 0; cinemaSkyShift.Y = 0;
            cinemaSkyScale.ScaleX = cinemaSkyScale.ScaleY = 1.0;

            double fullSide = CoverSide(w, h, title.Visibility == Visibility.Visible);
            art.Width = art.Height = fullSide;
            title.MaxWidth = artist.MaxWidth = galleryLyric.MaxWidth = Math.Max(1, w * .82);
            title.FontSize = Math.Max(16, Math.Min(56, h * .048));
            artist.FontSize = Math.Max(13, Math.Min(30, h * .026));
            title.Margin = new Thickness(0, Math.Min(28, h * .03), 0, 4);
        }

        void UpdateAlbumLights(double position, double energy, bool reduced, LightSettings settings)
        {
            albumLights.Visibility = album.Visibility;
            if (album.Visibility != Visibility.Visible) return;
            bool aurora = settings == null || settings.BackgroundMode == "Aurora";
            double amount = settings == null ? .7 : Math.Max(0, Math.Min(1, settings.BackgroundIntensity / 100));
            if (settings != null && settings.BackgroundMode == "Obsidian") amount = 0;
            backdrop.Opacity = amount * .25;
            double t = reduced || !aurora ? 0 : position;
            double pulse = reduced || (settings != null && !settings.BackgroundAudioReactive) ? 0 : Math.Max(0, Math.Min(1, energy));
            albumLights.Opacity = aurora ? amount * (.36 + .09 * pulse) : 0;
            if (!aurora || amount == 0) return;
            dawn.Center = dawn.GradientOrigin = new Point(.3 + .09 * Math.Sin(t * .23), .32 + .14 * Math.Sin(t * .32));
            dusk.Center = dusk.GradientOrigin = new Point(.7 + .09 * Math.Sin(t * .19), .55 + .13 * Math.Cos(t * .25));
        }
        readonly Button switchMode = new Button(), play = new Button(), styleCycleBtn = new Button(), goldenBtn = new Button();
        readonly ComboBox styleSelector = new ComboBox();
        readonly List<Button> styleButtons = new List<Button>();
        readonly DispatcherTimer inactivity = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2400) };
        readonly GradientStop tint = new GradientStop(Colors.DarkSlateBlue, 0);
        readonly GradientStop radialEdgeTint = new GradientStop(Color.FromRgb(8, 8, 14), 1);
        readonly Action toggle;
        bool wordsMode;
        bool goldenConstellationMode;
        bool suppressingStyleSelect;
        bool lastReducedMotion;
        bool crossfadeActive;
        long crossfadeGeneration;
        LyricStyleId currentStyleId = LyricStyleId.AhenkSignature;
        Color lastSkyPrimary;
        Color lastSkySecondary;

        public bool WordsMode { get { return wordsMode; } }
        public bool IsTransitioning { get { return crossfadeActive || sky.IsCoverTransitioning; } }
        public LyricLightCue LastLightCue { get { return sky.LastLightCue; } }
        internal bool DebugCrossfadeActive { get { return crossfadeActive; } }
        internal bool DebugHasCrossfadeSnapshot { get { return crossfadeOverlay.Source != null; } }
        public event Action ModeChanged;
        public event Action<LyricStyleId> StyleChanged;
        public event Action GoldenConstellationRequested;
        public event Action<double> RenderCpuMeasured;

        static TextBlock CreateText(double size)
        {
            return new TextBlock
            {
                FontSize = size,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brushes.WhiteSmoke
            };
        }

        public SessionStageWindow(Window owner, Action togglePlayback, bool words)
        {
            toggle = togglePlayback;
            if (owner != null) Resources = owner.Resources;
            Title = "Ahenk · Sahne";
            WindowStartupLocation = WindowStartupLocation.Manual;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            Width = 720;
            Height = 450;
            FontFamily = new FontFamily("Segoe UI");
            Content = canvas;
            canvas.ClipToBounds = true;

            var ambience = new RadialGradientBrush { Center = new Point(.5, .42), GradientOrigin = new Point(.5, .42), RadiusX = .8, RadiusY = .86 };
            ambience.GradientStops.Add(tint);
            ambience.GradientStops.Add(radialEdgeTint);
            canvas.Background = ambience;

            backdrop.Effect = new BlurEffect { Radius = 48 };
            backdrop.IsHitTestVisible = false;
            canvas.Children.Add(backdrop);
            albumLights.Children.Add(new Border { Background = dawn });
            albumLights.Children.Add(new Border { Background = dusk });
            canvas.Children.Add(albumLights);
            canvas.Children.Add(album);
            album.Children.Add(art);

            for (int i = 0; i < 15; i++)
            {
                var ring = new Ellipse
                {
                    Margin = new Thickness(i * 4 + 2),
                    Stroke = new SolidColorBrush(Color.FromArgb(72, 196, 185, 202)),
                    StrokeThickness = 1
                };
                if (i == 0) ring.Fill = new LinearGradientBrush(Color.FromRgb(51, 45, 59), Color.FromRgb(15, 17, 24), 40);
                record.Children.Add(ring);
            }
            record.Children.Add(new Ellipse { Width = 62, Height = 62, Fill = Brushes.Wheat });
            record.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = Brushes.Black });
            art.Children.Add(record);
            art.Children.Add(jacket.Outgoing);
            art.Children.Add(cover);
            RenderOptions.SetBitmapScalingMode(cover, BitmapScalingMode.HighQuality);
            title.TextWrapping = artist.TextWrapping = TextWrapping.NoWrap;
            title.TextTrimming = artist.TextTrimming = TextTrimming.CharacterEllipsis;

            title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(0, 20, 0, 4);
            album.RenderTransform = cinemaAlbumShift;
            cinemaSkyTransforms.Children.Add(cinemaSkyScale);
            cinemaSkyTransforms.Children.Add(cinemaSkyShift);
            sky.RenderTransformOrigin = new Point(0.5, 0.5);
            sky.RenderTransform = cinemaSkyTransforms;

            album.Children.Add(title);
            artist.Foreground = Brushes.LightGray;
            album.Children.Add(artist);
            album.Children.Add(galleryLyric);
            introText.Foreground = new SolidColorBrush(Color.FromRgb(222, 216, 235));
            introStrip.Children.Add(introText);
            var rail = new Grid { Width = 144, Height = 2, Margin = new Thickness(0, 7, 0, 0),
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)) };
            rail.Children.Add(new Border { Background = Brushes.WhiteSmoke, RenderTransform = introProgress });
            introStrip.Children.Add(rail);
            album.Children.Add(introStrip);

            canvas.Children.Add(sky);
            canvas.Children.Add(crossfadeOverlay);
            ambientLayer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(45, GridUnitType.Star) });
            ambientLayer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(55, GridUnitType.Star) });
            Grid.SetRowSpan(ambientScene, 2);
            Grid.SetRow(ambientWords, 1);
            ambientWords.SetStyle(LyricStyleId.Messenger);
            ambientLayer.Children.Add(ambientScene);
            ambientLayer.Children.Add(ambientWords);
            canvas.Children.Add(ambientLayer);
            empty.VerticalAlignment = VerticalAlignment.Center;
            empty.Margin = new Thickness(35);
            canvas.Children.Add(empty);
            SizeChanged += delegate { CancelCrossfade(); };
            Closed += delegate { CancelCrossfade(); };
            canvas.Children.Add(light);
            light.RenderCpuMeasured += ms => { if (RenderCpuMeasured != null) RenderCpuMeasured(ms); };
            sky.RenderCpuMeasured += ms => { if (RenderCpuMeasured != null) RenderCpuMeasured(ms); };
            canvas.Children.Add(controls);

            controls.Margin = new Thickness(22);
            var buttons = new WrapPanel
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top
            };
            controls.Children.Add(buttons);

            AddStyleButton(buttons, "Signature", LyricStyleId.AhenkSignature);
            AddStyleButton(buttons, "Constellation", LyricStyleId.Constellation);
            AddStyleButton(buttons, "Cinematic", LyricStyleId.Cinematic);
            AddStyleButton(buttons, "Floating", LyricStyleId.FloatingWords);

            styleSelector.Width = 172;
            styleSelector.Margin = new Thickness(0, 0, 8, 0);
            for (int i = 0; i < LyricFrameContext.AllStyleIds.Length; i++)
            {
                var stId = LyricFrameContext.AllStyleIds[i];
                styleSelector.Items.Add(new ComboBoxItem { Content = LyricFrameContext.GetStyleDisplayName(stId), Tag = stId });
            }
            styleSelector.SelectionChanged += delegate
            {
                if (suppressingStyleSelect || styleSelector.SelectedItem == null) return;
                NotifyStyle((LyricStyleId)((ComboBoxItem)styleSelector.SelectedItem).Tag);
            };
            buttons.Children.Add(styleSelector);

            goldenBtn.Content = "★ Golden Constellation";
            goldenBtn.Margin = new Thickness(0, 0, 8, 0);
            goldenBtn.Padding = new Thickness(10, 6, 10, 6);
            goldenBtn.Click += delegate { if (GoldenConstellationRequested != null) GoldenConstellationRequested(); };
            buttons.Children.Add(goldenBtn);

            sleeveButton.Click += delegate { if (cinema != null) cinema.ToggleSleeve(); };
            buttons.Children.Add(sleeveButton);
            buttons.Children.Add(switchMode);
            switchMode.Margin = new Thickness(4, 0, 0, 0);
            switchMode.Click += delegate { SelectMode(!wordsMode); };

            var close = new Button { Content = "Kapat  ·  Esc", Margin = new Thickness(8, 0, 0, 0) };
            buttons.Children.Add(close);
            close.Click += delegate { Close(); };

            var footer = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var plate = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(225, 24, 24, 31)),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(12, 6, 12, 6),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Child = footer
            };
            controls.Children.Add(plate);
            footer.Children.Add(play);
            play.Click += delegate { toggle(); };

            time.VerticalAlignment = VerticalAlignment.Center;
            time.Margin = new Thickness(14, 0, 2, 0);
            footer.Children.Add(time);

            inactivity.Tick += delegate
            {
                inactivity.Stop();
                controls.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(280)));
                controls.IsHitTestVisible = false;
                Cursor = Cursors.None;
            };

            MouseMove += delegate { Wake(); };
            PreviewMouseDown += delegate { Wake(); };
            MouseDoubleClick += delegate (object sender, MouseButtonEventArgs e)
            {
                if (controls.IsHitTestVisible && (Keyboard.Modifiers == ModifierKeys.None))
                {
                    Close();
                    e.Handled = true;
                }
            };
            PreviewKeyDown += delegate (object sender, KeyEventArgs e)
            {
                Wake();
                if (e.Key == Key.Escape) { Close(); e.Handled = true; }
                else if (e.Key == Key.Space && !(Keyboard.FocusedElement is Button)) { toggle(); e.Handled = true; }
                else if (e.Key == Key.C && cinema != null) { cinema.ToggleSleeve(); e.Handled = true; }
                else if (e.Key == Key.C && presentationMode == FullscreenPresentationMode.AhenkCinema)
                {
                    cinemaAlbumRight = !cinemaAlbumRight;
                    ArrangeAlbum();
                    e.Handled = true;
                }
                else if (e.Key == Key.Left) { StepStyle(-1); e.Handled = true; }
                else if (e.Key == Key.Right) { StepStyle(1); e.Handled = true; }
                else if (e.Key == Key.F1) { SetPresentationMode(FullscreenPresentationMode.AhenkCinema); e.Handled = true; }
                else if (e.Key == Key.F2) { SetPresentationMode(FullscreenPresentationMode.LyricDream); e.Handled = true; }
                else if (e.Key == Key.F3) { SetPresentationMode(FullscreenPresentationMode.AlbumGallery); e.Handled = true; }
                else if (e.Key == Key.F4) { SetPresentationMode(FullscreenPresentationMode.PanoramaImmersion); e.Handled = true; }
                else if (e.Key == Key.F5) { SetPresentationMode(FullscreenPresentationMode.AmbientScreensaver); e.Handled = true; }
                else if (e.Key == Key.F6) { SetPresentationMode(FullscreenPresentationMode.AlbumCinema); e.Handled = true; }
                else if (e.Key >= Key.D1 && e.Key <= Key.D9)
                {
                    int idx = e.Key - Key.D1;
                    if (idx < LyricFrameContext.AllStyleIds.Length) { NotifyStyle(LyricFrameContext.AllStyleIds[idx]); e.Handled = true; }
                }
                else if (e.Key >= Key.NumPad1 && e.Key <= Key.NumPad9)
                {
                    int idx = e.Key - Key.NumPad1;
                    if (idx < LyricFrameContext.AllStyleIds.Length) { NotifyStyle(LyricFrameContext.AllStyleIds[idx]); e.Handled = true; }
                }
            };

            canvas.SizeChanged += delegate { ArrangeAlbum(); };

            SourceInitialized += delegate { Place(bounds); };
            ContentRendered += delegate { Place(bounds); };
            Loaded += delegate
            {
                if (bounds.IsEmpty) WindowState = WindowState.Maximized;
                else Place(bounds);
                Wake();
            };
            Closed += delegate
            {
                inactivity.Stop();
                CancelCrossfade();
                jacket.Cancel(cover);
                if (cinema != null)
                {
                    cinema.Release();
                    canvas.Children.Remove(cinema);
                    cinema = null;
                }
            };
            SelectMode(words);
        }

        public void Place(System.Drawing.Rectangle area)
        {
            bounds = area;
            if (bounds.IsEmpty) return;
            WindowState = WindowState.Normal;
            var handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
                SetWindowPos(handle, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x0014);
        }

        void Wake()
        {
            controls.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
            controls.IsHitTestVisible = true;
            Cursor = null;
            inactivity.Stop();
            inactivity.Start();
        }

        public void ResetLyricsEnvelope()
        {
            sky.ResetAudioEnvelope();
        }

        void AddStyleButton(Panel panel, string label, LyricStyleId style)
        {
            var btn = new Button
            {
                Content = label,
                Tag = style,
                Margin = new Thickness(0, 0, 6, 0),
                Padding = new Thickness(10, 6, 10, 6)
            };
            btn.Click += delegate { NotifyStyle(style); };
            styleButtons.Add(btn);
            panel.Children.Add(btn);
        }

        void NotifyStyle(LyricStyleId style)
        {
            // Single ownership: let StudioCoordinator apply SetStyle when wired, avoiding duplicate same-style cancellation.
            if (StyleChanged != null)
                StyleChanged(style);
            else
                SetStyle(style);
        }

        void StepStyle(int delta)
        {
            var all = LyricFrameContext.AllStyleIds;
            int idx = Array.IndexOf(all, currentStyleId);
            if (idx < 0) idx = 0;
            int next = (idx + delta + all.Length) % all.Length;
            NotifyStyle(all[next]);
        }

        public void SetGoldenConstellationMode(bool golden)
        {
            goldenConstellationMode = golden;
            if (golden)
            {
                tint.Color = Color.FromRgb(4, 4, 6);
                radialEdgeTint.Color = Color.FromRgb(2, 2, 4);
            }
            else
            {
                radialEdgeTint.Color = Color.FromRgb(8, 8, 14);
            }
        }

        internal void CancelCrossfade()
        {
            crossfadeGeneration++;
            crossfadeActive = false;
            crossfadeOverlay.BeginAnimation(OpacityProperty, null);
            sky.BeginAnimation(OpacityProperty, null);
            crossfadeOverlay.Opacity = 0;
            crossfadeOverlay.Visibility = Visibility.Collapsed;
            crossfadeOverlay.Source = null;
            sky.Opacity = 1.0;
        }

        internal void ForceStyleForTest(LyricStyleId style, bool reducedMotion)
        {
            lastReducedMotion = reducedMotion;
            SetStyle(style);
        }

        public void SetCustomStory(LyricStoryDocument doc)
        {
            sky.SetCustomStory(doc);
        }

        public void SetStyle(LyricStyleId style)
        {
            bool changed = currentStyleId != style;
            currentStyleId = style;

            if (changed)
            {
                bool canCrossfade = wordsMode
                    && sky.Visibility == Visibility.Visible
                    && !lastReducedMotion
                    && sky.ActualWidth >= 16
                    && sky.ActualHeight >= 16;

                if (!canCrossfade)
                {
                    CancelCrossfade();
                    sky.SetStyle(style);
                }
                else
                {
                    // True two-stage crossfade: snapshot previous style, switch renderer behind, cross-dissolve 1->0 & 0->1.
                    // Never queue rapid switches; cap snapshot pixels at <= 2560x1440 to bound 4K memory cost.
                    CancelCrossfade();
                    long gen = ++crossfadeGeneration;

                    int rawW = (int)Math.Ceiling(sky.ActualWidth);
                    int rawH = (int)Math.Ceiling(sky.ActualHeight);
                    double scale = Math.Min(1.0, Math.Min(2560.0 / Math.Max(1, rawW), 1440.0 / Math.Max(1, rawH)));
                    int capW = Math.Max(16, (int)Math.Round(rawW * scale));
                    int capH = Math.Max(16, (int)Math.Round(rawH * scale));
                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(capW, capH, 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);
                    rtb.Render(sky);
                    rtb.Freeze();

                    crossfadeOverlay.Source = rtb;
                    crossfadeOverlay.Opacity = 1.0;
                    crossfadeOverlay.Visibility = Visibility.Visible;
                    crossfadeActive = true;

                    sky.SetStyle(style);
                    sky.Opacity = 0.0;

                    var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
                    var outAnim = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(420)) { EasingFunction = ease };
                    var inAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(420)) { EasingFunction = ease };
                    inAnim.Completed += delegate
                    {
                        if (crossfadeGeneration == gen)
                            CancelCrossfade();
                    };
                    crossfadeOverlay.BeginAnimation(OpacityProperty, outAnim);
                    sky.BeginAnimation(OpacityProperty, inAnim);
                }
            }
            suppressingStyleSelect = true;
            try
            {
                for (int i = 0; i < styleSelector.Items.Count; i++)
                {
                    var item = styleSelector.Items[i] as ComboBoxItem;
                    if (item != null && (LyricStyleId)item.Tag == style)
                    {
                        styleSelector.SelectedIndex = i;
                        break;
                    }
                }
            }
            finally { suppressingStyleSelect = false; }

            bool showStyleControls = wordsMode
                && presentationMode != FullscreenPresentationMode.AmbientScreensaver
                && presentationMode != FullscreenPresentationMode.AlbumCinema;
            var activeBg = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#654938"));
            var idleBg = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#34323C"));
            for (int i = 0; i < styleButtons.Count; i++)
            {
                var itemStyle = (LyricStyleId)styleButtons[i].Tag;
                styleButtons[i].Background = itemStyle == style ? activeBg : idleBg;
                styleButtons[i].Visibility = showStyleControls ? Visibility.Visible : Visibility.Collapsed;
            }
            styleSelector.Visibility = showStyleControls ? Visibility.Visible : Visibility.Collapsed;
            goldenBtn.Visibility = showStyleControls ? Visibility.Visible : Visibility.Collapsed;
        }

        public void SelectMode(bool words)
        {
            SetPresentationMode(words ? FullscreenPresentationMode.LyricDream : FullscreenPresentationMode.AlbumGallery);
        }

        public void SetPresentationMode(FullscreenPresentationMode mode)
        {
            CancelCrossfade();
            presentationMode = mode;
            wordsMode = mode != FullscreenPresentationMode.AlbumGallery;
            introStrip.Visibility = Visibility.Collapsed;

            bool showAlbum = mode == FullscreenPresentationMode.AlbumGallery
                || mode == FullscreenPresentationMode.AhenkCinema;
            bool cinematic = mode == FullscreenPresentationMode.AlbumCinema;
            sleeveButton.Visibility = cinematic ? Visibility.Visible : Visibility.Collapsed;
            if (cinematic && cinema == null)
            {
                cinema = new AlbumCinemaScene();
                canvas.Children.Insert(canvas.Children.IndexOf(empty), cinema);
            }
            else if (!cinematic && cinema != null)
            {
                cinema.Release();
                canvas.Children.Remove(cinema);
                cinema = null;
            }
            bool showSky = mode != FullscreenPresentationMode.AlbumGallery && !cinematic;

            album.Visibility = showAlbum ? Visibility.Visible : Visibility.Hidden;
            albumLights.Visibility = (showAlbum || mode == FullscreenPresentationMode.AmbientScreensaver) ? Visibility.Visible : Visibility.Hidden;
            backdrop.Visibility = (mode == FullscreenPresentationMode.AlbumGallery || mode == FullscreenPresentationMode.AmbientScreensaver) ? Visibility.Visible : Visibility.Hidden;
            sky.Visibility = showSky ? Visibility.Visible : Visibility.Hidden;
            bool ambient = mode == FullscreenPresentationMode.AmbientScreensaver;
            ambientLayer.Visibility = ambient ? Visibility.Visible : Visibility.Collapsed;
            galleryLyric.Visibility = mode == FullscreenPresentationMode.AlbumGallery ? Visibility.Visible : Visibility.Collapsed;

            empty.Visibility = Visibility.Hidden;
            switchMode.Content = wordsMode ? "Albüm görünümü" : "Söz sahnesi";
            for (int i = 0; i < styleButtons.Count; i++)
                styleButtons[i].Visibility = showSky && !ambient ? Visibility.Visible : Visibility.Collapsed;
            styleSelector.Visibility = showSky && !ambient ? Visibility.Visible : Visibility.Collapsed;
            goldenBtn.Visibility = showSky && !ambient ? Visibility.Visible : Visibility.Collapsed;
            ArrangeAlbum();
            Wake();
            if (ModeChanged != null) ModeChanged();
            if (PresentationModeChanged != null) PresentationModeChanged(mode);
        }

        public void SetPalette(Color a, Color b)
        {
            tint.Color = goldenConstellationMode
                ? Color.FromRgb(4, 4, 6)
                : Color.FromRgb((byte)(12 + a.R * .13), (byte)(12 + a.G * .13), (byte)(17 + a.B * .13));
            light.Palette(a, b);
            dawn.GradientStops[0].Color = a;
            dusk.GradientStops[0].Color = b;
            sky.SetPalette(a, b);
            lastSkyPrimary = a;
            lastSkySecondary = b;
        }

        public void Shape(double width, double spread) { light.Shape(width, spread); }
        public void SetQualityTier(string tier) { light.SetQualityTier(tier); }
        public void Flow(double phase) { light.Flow(phase); }

        public void ApplyLightState(LightState state)
        {
            if (state == null) return;
            light.ApplyState(state);
            tint.Color = goldenConstellationMode
                ? Color.FromRgb(4, 4, 6)
                : Color.FromRgb(
                    (byte)(12 + state.Primary.R * .13),
                    (byte)(12 + state.Primary.G * .13),
                    (byte)(17 + state.Primary.B * .13));

            int diff = Math.Abs(state.Primary.R - lastSkyPrimary.R)
                + Math.Abs(state.Primary.G - lastSkyPrimary.G)
                + Math.Abs(state.Primary.B - lastSkyPrimary.B)
                + Math.Abs(state.Secondary.R - lastSkySecondary.R)
                + Math.Abs(state.Secondary.G - lastSkySecondary.G)
                + Math.Abs(state.Secondary.B - lastSkySecondary.B);
            if (diff >= 3)
            {
                lastSkyPrimary = state.Primary;
                lastSkySecondary = state.Secondary;
                dawn.GradientStops[0].Color = state.Primary;
                dusk.GradientStops[0].Color = state.Secondary;
                sky.SetPalette(state.Primary, state.Secondary);
            }
        }

        public void Update(
            string track,
            string by,
            string provider,
            ImageSource image,
            List<Line> lines,
            LyricTimingKind timingKind,
            double lyricTime,
            bool active,
            bool canPlay,
            double brightness,
            double audioLevel,
            bool reducedMotion,
            string timing,
            AudioFrame audioFrame = null,
            LightSettings settings = null,
            long seekGeneration = 0, bool fetchingLyrics = false)
        {
            lastReducedMotion = reducedMotion;
            bool showMeta = settings == null || settings.ShowStageMetadata;
            bool resizeAlbum = showMeta != (title.Visibility == Visibility.Visible);
            title.Visibility = showMeta ? Visibility.Visible : Visibility.Collapsed;
            if (resizeAlbum) ArrangeAlbum();
            artist.Visibility = showMeta ? Visibility.Visible : Visibility.Collapsed;
            title.Text = track;
            artist.Text = string.IsNullOrWhiteSpace(by) ? provider : by;
            if (cinema == null && (cover.Source != image || (reducedMotion && (cover.HasAnimatedProperties || cover.OpacityMask != null || jacket.Outgoing.Source != null))))
            {
                jacket.Set(cover, image, reducedMotion, settings == null ? null : settings.TrackTransitionStyle);
                backdrop.Source = image;
            }
            record.Visibility = image == null ? Visibility.Visible : Visibility.Hidden;
            light.Intensity(brightness);

            bool goldenActive = settings != null
                && currentStyleId == LyricStyleId.Constellation
                && string.Equals(settings.ConstellationTheme, "GoldenNight", StringComparison.OrdinalIgnoreCase);
            SetGoldenConstellationMode(goldenActive);

            if (settings != null)
            {
                cinemaAlbumRight = settings.CinemaAlbumOnRight;
            }

            if (presentationMode == FullscreenPresentationMode.AlbumGallery)
            {
                int curLineIdx = LrcParser.IndexAt(lines, lyricTime);
                galleryLyric.Text = (curLineIdx >= 0 && curLineIdx < lines.Count && !lines[curLineIdx].IsSilenceMarker) ? (lines[curLineIdx].Text ?? "").Trim() : "";
            }

            bool ambient = presentationMode == FullscreenPresentationMode.AmbientScreensaver;
            double intro = wordsMode && !ambient && presentationMode != FullscreenPresentationMode.AhenkCinema ? LrcParser.IntroRemaining(lines, lyricTime) : 0;
            introStrip.Visibility = intro > 0 && showMeta ? Visibility.Visible : Visibility.Collapsed;
            if (cinema != null)
            {
                intro = 0;
                introStrip.Visibility = Visibility.Collapsed;
                cinema.Update(image, timingKind == LyricTimingKind.PlainText || timingKind == LyricTimingKind.Instrumental ? null : lines,
                    lyricTime, audioLevel, active, reducedMotion, showMeta ? track : "", showMeta ? artist.Text : "",
                    showMeta && settings != null && settings.ScreensaverShowClock, settings == null ? "Automatic" : settings.TrackTransitionStyle, lastSkyPrimary);
            }
            else if (ambient)
            {
                var s = settings ?? new LightSettings();
                album.Visibility = backdrop.Visibility = albumLights.Visibility = sky.Visibility = empty.Visibility = Visibility.Hidden;
                introStrip.Visibility = Visibility.Collapsed;
                ambientScene.Update(DateTime.Now, image, showMeta ? track : "", showMeta ? artist.Text : "",
                    lastSkyPrimary, lastSkySecondary, s.ScreensaverShowClock, reducedMotion, s.ScreensaverOledShift,
                    s.ScreensaverDimPercent * .01, s.AmbientBackdrop, s.AmbientWallpaperPath);
                ambientWords.SetPalette(lastSkyPrimary, lastSkySecondary);
                ambientWords.Sync(lines, timingKind, lyricTime, audioLevel, reducedMotion, audioFrame, s, image, track, by, active, false, seekGeneration);
            }
            else if (wordsMode)
            {
                if (presentationMode == FullscreenPresentationMode.AhenkCinema)
                {
                    album.Visibility = Visibility.Visible;
                    albumLights.Visibility = Visibility.Visible;
                    album.Opacity = 1.0;
                    if (lines != null && lines.Count > 0 && timingKind != LyricTimingKind.Instrumental && timingKind != LyricTimingKind.PlainText)
                    {
                        sky.Visibility = Visibility.Visible;
                        empty.Visibility = Visibility.Hidden;
                        sky.Sync(lines, timingKind, lyricTime, audioLevel, reducedMotion, audioFrame, settings, image, track, by, active, false, seekGeneration);
                    }
                    else
                    {
                        sky.Visibility = Visibility.Hidden;
                        empty.Visibility = showMeta ? Visibility.Visible : Visibility.Collapsed;
                        empty.Text = timingKind == LyricTimingKind.Instrumental ? "Enstrümantal parça" : "Sözler bekleniyor…";
                    }
                }
                else if (timingKind == LyricTimingKind.Instrumental)
                {
                    sky.Visibility = Visibility.Hidden;
                    album.Visibility = Visibility.Visible;
                    backdrop.Visibility = Visibility.Visible;
                    album.Opacity = 0.88;
                    empty.Visibility = showMeta ? Visibility.Visible : Visibility.Collapsed;
                    empty.VerticalAlignment = VerticalAlignment.Bottom;
                    empty.Margin = new Thickness(35, 0, 35, 76);
                    empty.Text = "Enstrümantal parça";
                }
                else if (timingKind == LyricTimingKind.PlainText)
                {
                    sky.Visibility = Visibility.Hidden;
                    album.Visibility = Visibility.Visible;
                    backdrop.Visibility = Visibility.Visible;
                    album.Opacity = 0.88;
                    empty.Visibility = showMeta ? Visibility.Visible : Visibility.Collapsed;
                    empty.VerticalAlignment = VerticalAlignment.Bottom;
                    empty.Margin = new Thickness(35, 0, 35, 76);
                    empty.Text = "Yalnızca zaman damgasız söz · Söz ayarlarından LRC ekleyebilirsin.";
                }
                else if (lines == null || lines.Count == 0)
                {
                    sky.Visibility = Visibility.Hidden;
                    album.Visibility = Visibility.Visible;
                    backdrop.Visibility = Visibility.Visible;
                    album.Opacity = 0.90;
                    empty.Visibility = showMeta ? Visibility.Visible : Visibility.Collapsed;
                    empty.VerticalAlignment = VerticalAlignment.Bottom;
                    empty.Margin = new Thickness(35, 0, 35, 76);
                    empty.Text = string.IsNullOrWhiteSpace(track) || track == "Spotify bekleniyor"
                        ? "Bir parça çal veya Ahenk demosunu aç."
                        : fetchingLyrics ? "Şarkı sözleri aranıyor…" : "Bu parça için zamanlı söz yok · Albüm atmosferi aktif.";
                }
                else if (intro > 0)
                {
                    // Derive the dissolve from playback time so pause and rewind are exact.
                    double f = reducedMotion ? 1 : Math.Min(1, intro / .85);
                    album.Opacity = f * f * (3 - 2 * f);
                    album.Visibility = backdrop.Visibility = Visibility.Visible;
                    sky.Visibility = Visibility.Hidden;
                    empty.Visibility = Visibility.Hidden;
                    introText.Text = "İlk sözlere " + (int)Math.Ceiling(intro) + " sn";
                    introProgress.ScaleX = reducedMotion ? 0 : Math.Max(0, lyricTime / (lyricTime + intro));
                }
                else
                {
                    bool keepBgAlbum = presentationMode == FullscreenPresentationMode.AmbientScreensaver;
                    album.Visibility = Visibility.Hidden;
                    album.Opacity = 1.0;
                    backdrop.Visibility = keepBgAlbum ? Visibility.Visible : Visibility.Hidden;
                    sky.Visibility = Visibility.Visible;
                    empty.Visibility = Visibility.Hidden;
                    sky.Sync(lines, timingKind, lyricTime, audioLevel, reducedMotion, audioFrame, settings, image, track, by, active, false, seekGeneration);
                }
            }
            else
            {
                album.Opacity = 1.0;
            }

            UpdateAlbumLights(lyricTime, audioLevel, reducedMotion, settings);
            if (intro > 0)
            {
                backdrop.Opacity *= album.Opacity;
                albumLights.Opacity *= album.Opacity;
            }
            time.Visibility = showMeta ? Visibility.Visible : Visibility.Collapsed;
            time.Text = timing;
            play.IsEnabled = canPlay;
            play.Content = active ? "Duraklat" : "Oynat";
        }
    }
}
