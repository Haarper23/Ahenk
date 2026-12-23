using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.UI.Windows;

namespace Ahenk.UI.Controls
{
    // Shared deterministic transition math used by both real-time WPF composition and offscreen validation.
    internal static class AlbumCinemaTransitionMath
    {
        public static double Clamp01(double v)
        {
            if (double.IsNaN(v) || v <= 0.0) return 0.0;
            if (v >= 1.0) return 1.0;
            return v;
        }

        public static double EaseInOutSine(double u)
        {
            u = Clamp01(u);
            return 0.5 - 0.5 * Math.Cos(Math.PI * u);
        }

        public static double EaseOutCubic(double u)
        {
            double inv = 1.0 - Clamp01(u);
            return 1.0 - inv * inv * inv;
        }

        // Entrance: 1.0 (full-bleed focus) -> 0.0 (settled jacket) over durationSec.
        public static double ComputeEntranceExpansion(double elapsedSec, double durationSec)
        {
            if (durationSec <= 0.001) return 0.0;
            return 1.0 - EaseInOutSine(elapsedSec / durationSec);
        }

        // Smooth VelvetFade-inspired crossfade with no black-frame dip (out + in >= 1 near midpoint).
        public static void ComputeCoverCrossfade(double progress01, out double outOpacity, out double inOpacity, out double outScale, out double inScale)
        {
            double p = Clamp01(progress01);
            double e = EaseInOutSine(p);
            outOpacity = 1.0 - EaseInOutSine(Math.Min(1.0, p * 1.15));
            inOpacity = EaseOutCubic(Math.Max(0.0, (p - 0.08) / 0.92));
            outScale = 1.0 - 0.035 * e;
            inScale = 0.965 + 0.035 * e;
        }
    }

    internal sealed class AlbumCinemaScene : Panel
    {
        static readonly BitmapSource SoftShadowSprite = BuildSoftShadowSprite();

        readonly AlbumCinemaBackdrop background = new AlbumCinemaBackdrop();
        readonly AlbumCinemaLyrics lyrics = new AlbumCinemaLyrics();
        readonly Image cover = new Image { Stretch = Stretch.Uniform };
        readonly JacketTransition transition = new JacketTransition();
        readonly Grid sleeve = new Grid();
        readonly Border shadow = new Border { IsHitTestVisible = false };
        readonly ScaleTransform zoom = new ScaleTransform();
        readonly TranslateTransform shift = new TranslateTransform();
        readonly TranslateTransform lyricLift = new TranslateTransform();
        internal static readonly DependencyProperty ExpansionProperty = DependencyProperty.Register(
            "Expansion", typeof(double), typeof(AlbumCinemaScene),
            new PropertyMetadata(0.0, (d, e) => ((AlbumCinemaScene)d).Compose((double)e.NewValue)));
        readonly Border outline = new Border { BorderThickness = new Thickness(1) };
        readonly TextBlock clock = new TextBlock {
            FontFamily = new FontFamily("Segoe UI Light"), Foreground = Brushes.White,
            Opacity = .82, TextAlignment = TextAlignment.Right
        };
        bool started, still, expanded;
        int lastMinute = -1;
        double lastClipW = -1, lastClipH = -1;
        Color lastOutlineAccent = Colors.Transparent;
        Rect lastClockBounds = Rect.Empty;

        static BitmapSource BuildSoftShadowSprite()
        {
            const int S = 128;
            var buf = new byte[S * S * 4];
            double invHalf = 1.0 / (S * 0.5);
            for (int y = 0; y < S; y++)
            {
                double dy = (y + 0.5) * invHalf - 1.0;
                double dy2 = dy * dy;
                int row = y * S * 4;
                for (int x = 0; x < S; x++)
                {
                    double dx = (x + 0.5) * invHalf - 1.0;
                    double r = Math.Sqrt(dx * dx + dy2);
                    if (r >= 1.0) continue;
                    // Smooth two-stage photographic shadow falloff
                    double a;
                    if (r <= 0.48) a = 0.62;
                    else
                    {
                        double u = (r - 0.48) / 0.52;
                        double c = 1.0 - u;
                        a = 0.62 * c * c * (3.0 - 2.0 * c);
                    }
                    byte ab = (byte)(a * 255.0 + 0.5);
                    if (ab == 0) continue;
                    int off = row + x * 4;
                    buf[off] = (byte)((6 * ab + 127) / 255);
                    buf[off + 1] = 0;
                    buf[off + 2] = 0;
                    buf[off + 3] = ab;
                }
            }
            var bmp = BitmapSource.Create(S, S, 96, 96, PixelFormats.Pbgra32, null, buf, S * 4);
            bmp.Freeze();
            return bmp;
        }

        static Brush CreateOutlineBrush(Color accent)
        {
            byte r = (byte)(215 + accent.R * 0.15);
            byte g = (byte)(215 + accent.G * 0.15);
            byte b = (byte)(215 + accent.B * 0.15);
            var brush = new SolidColorBrush(Color.FromArgb(52, r, g, b));
            brush.Freeze();
            return brush;
        }

        internal bool IsExpanded { get { return expanded; } }
        internal double CurrentExpansion { get { return (double)GetValue(ExpansionProperty); } }
        internal bool HasActiveCoverTransition { get { return transition.Outgoing.Source != null || cover.OpacityMask != null; } }
        internal ImageSource DebugCoverSource { get { return cover.Source; } }
        internal int BackdropInvalidationCount { get { return background.InvalidationCount; } }
        internal int LyricsInvalidationCount { get { return lyrics.InvalidationCount; } }
        internal int LyricsCacheCount { get { return lyrics.CacheCount; } }
        internal int ClockUpdateCount { get; private set; }
        internal Rect LastClockBounds { get { return lastClockBounds; } }
        internal Rect LastHeaderBounds { get { return lyrics.LastHeaderBounds; } }
        internal Rect LastActiveLyricBounds { get { return lyrics.LastActiveLyricBounds; } }
        internal bool LastRenderHadActiveText { get { return lyrics.LastRenderHadActiveText; } }
        internal bool DisableBackdropAtmosphereCacheForTest
        {
            get { return background.DisableAtmosphereCacheForTest; }
            set { background.DisableAtmosphereCacheForTest = value; }
        }

        internal void ResetDiagnosticsForTest()
        {
            background.ResetDiagnosticsForTest();
            lyrics.ResetDiagnosticsForTest();
            ClockUpdateCount = 0;
        }

        internal void ToggleSleeve()
        {
            expanded = !expanded;
            MoveTo(expanded ? 1 : 0, 650);
        }

        internal void Release()
        {
            BeginAnimation(ExpansionProperty, null);
            transition.Cancel(cover);
            cover.Source = null;
            cover.Opacity = 1.0;
            cover.RenderTransform = Transform.Identity;
            background.Reset();
            lyrics.Reset();
            started = false;
            expanded = false;
            lastMinute = -1;
            lastClockBounds = Rect.Empty;
            SetValue(ExpansionProperty, 0.0);
        }

        // Deterministic cover crossfade sampling using the shared transition math (for offscreen preview verification).
        internal void ApplyCoverCrossfadeForSample(ImageSource outgoing, ImageSource incoming, double progress01)
        {
            double outOp, inOp, outSc, inSc;
            AlbumCinemaTransitionMath.ComputeCoverCrossfade(progress01, out outOp, out inOp, out outSc, out inSc);
            transition.Cancel(cover);
            cover.Source = incoming;
            cover.Opacity = inOp;
            cover.RenderTransformOrigin = new Point(0.5, 0.5);
            cover.RenderTransform = new ScaleTransform(inSc, inSc);
            if (outgoing != null && outOp > 0.002)
            {
                transition.Outgoing.Source = outgoing;
                transition.Outgoing.Opacity = outOp;
                transition.Outgoing.RenderTransformOrigin = new Point(0.5, 0.5);
                transition.Outgoing.RenderTransform = new ScaleTransform(outSc, outSc);
            }
            else
            {
                transition.Outgoing.Source = null;
                transition.Outgoing.Opacity = 0.0;
            }
        }

        void MoveTo(double target, double duration)
        {
            double from = (double)GetValue(ExpansionProperty);
            BeginAnimation(ExpansionProperty, null);
            SetValue(ExpansionProperty, target);
            if (!still && IsVisible && Math.Abs(from - target) > .001)
            {
                double remainingMs = Math.Max(80.0, duration * Math.Abs(target - from));
                BeginAnimation(ExpansionProperty, new DoubleAnimation(from, target, TimeSpan.FromMilliseconds(remainingMs)) {
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop });
            }
            else
            {
                Compose(target);
            }
        }

        // One reversible timeline keeps the jacket, its shadow, typography stagger, and the full-bleed image together.
        void Compose(double p)
        {
            p = AlbumCinemaTransitionMath.Clamp01(p);
            var slot = sleeve.RenderSize;
            bool portrait = ActualHeight > ActualWidth * 1.08;
            zoom.ScaleX = zoom.ScaleY = 1 + .49 * p * p;
            shift.X = portrait ? 0 : slot.Width * .13 * p;
            shift.Y = portrait ? slot.Height * .10 * p : 0;
            sleeve.Opacity = shadow.Opacity = 1 - p * p * (3 - 2 * p);
            background.SetValue(AlbumCinemaBackdrop.DetailProperty, p);
            // Restrained typography stagger that never hides or delays active lyrics.
            lyricLift.Y = slot.Height * .025 * Math.Sin(p * Math.PI);
            lyrics.Opacity = 0.88 + 0.12 * (1.0 - Math.Sin(p * Math.PI) * 0.65);
        }

        internal AlbumCinemaScene()
        {
            ClipToBounds = true;
            IsHitTestVisible = false;
            RenderOptions.SetBitmapScalingMode(cover, BitmapScalingMode.HighQuality);
            var shade = new RadialGradientBrush();
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(164, 0, 0, 6), .50));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(72, 0, 0, 6), .76));
            shade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 6), 1));
            shade.Freeze();
            shadow.Background = shade;
            outline.BorderBrush = CreateOutlineBrush(Colors.White);

            Children.Add(background);
            Children.Add(shadow);
            var camera = new TransformGroup();
            camera.Children.Add(zoom);
            camera.Children.Add(shift);
            sleeve.RenderTransformOrigin = shadow.RenderTransformOrigin = new Point(.5, .5);
            sleeve.RenderTransform = shadow.RenderTransform = camera;
            lyrics.RenderTransform = lyricLift;
            sleeve.Children.Add(cover);
            sleeve.Children.Add(transition.Outgoing);
            sleeve.Children.Add(outline);
            Children.Add(sleeve);
            Children.Add(lyrics);
            lyrics.ClipToBounds = true;
            Children.Add(clock);
        }

        internal void Update(ImageSource art, List<Line> lines, double position, double energy,
            bool playing, bool reduced, string title, string artist, bool showClock, string style, Color accent)
        {
            if (Visibility != Visibility.Visible) return;

            reduced |= !SystemParameters.ClientAreaAnimation;
            bool stopMotion = reduced && !still;
            still = reduced;
            if (stopMotion)
            {
                double target = expanded ? 1.0 : 0.0;
                BeginAnimation(ExpansionProperty, null);
                SetValue(ExpansionProperty, target);
                Compose(target);
                transition.Cancel(cover);
            }

            if (lastOutlineAccent != accent)
            {
                lastOutlineAccent = accent;
                outline.BorderBrush = CreateOutlineBrush(accent);
            }

            background.SetAccent(accent);
            background.Update(art, reduced, playing, position, energy);
            shadow.Visibility = outline.Visibility = art == null ? Visibility.Hidden : Visibility.Visible;
            if (!ReferenceEquals(cover.Source, art) || stopMotion)
                transition.Set(cover, art, reduced, style);

            if (!started)
            {
                started = true;
                if (art != null && !still && IsVisible && !expanded)
                {
                    SetValue(ExpansionProperty, 1.0);
                    MoveTo(0, 910);
                }
            }

            lyrics.SetAccent(accent);
            lyrics.Update(lines, position, reduced, title, artist);
            Visibility clockVis = showClock ? Visibility.Visible : Visibility.Collapsed;
            if (clock.Visibility != clockVis) clock.Visibility = clockVis;
            if (showClock)
            {
                var now = DateTime.Now;
                int minute = now.Hour * 60 + now.Minute;
                if (minute != lastMinute)
                {
                    lastMinute = minute;
                    clock.Text = now.ToString("HH:mm");
                    ClockUpdateCount++;
                }
            }
        }

        internal static Rect[] LayoutFor(double w, double h)
        {
            if (w <= 0 || h <= 0 || double.IsNaN(w) || double.IsNaN(h)) return new[] { new Rect(), new Rect() };
            bool portrait = h > w * 1.08;
            bool ultrawide = !portrait && (w / Math.Max(1.0, h) >= 2.05);
            double side = portrait
                ? Math.Min(w * .66, h * .34)
                : Math.Min(w * (ultrawide ? .30 : .36), h * .62);
            double cx = w * (portrait ? .5 : (ultrawide ? .30 : .265));
            double cy = h * (portrait ? .275 : .5);
            Rect coverRect = new Rect(cx - side / 2, cy - side / 2, side, side);
            Rect lyricRect = portrait
                ? new Rect(.075 * w, .49 * h, .85 * w, .44 * h)
                : (ultrawide
                    ? new Rect(.50 * w, .15 * h, .41 * w, .70 * h)
                    : new Rect(.515 * w, .15 * h, .425 * w, .70 * h));
            return new[] { coverRect, lyricRect };
        }

        protected override Size MeasureOverride(Size size)
        {
            if (double.IsInfinity(size.Width) || double.IsInfinity(size.Height) || size.Width <= 0 || size.Height <= 0)
                return new Size();
            var slots = LayoutFor(size.Width, size.Height);
            background.Measure(size);
            shadow.Measure(size);
            sleeve.Measure(slots[0].Size);
            lyrics.Measure(slots[1].Size);
            double clockFont = Math.Max(11, Math.Min(34, size.Height * .026));
            if (Math.Abs(clock.FontSize - clockFont) > 0.25) clock.FontSize = clockFont;
            clock.Measure(size);
            return size;
        }

        protected override Size ArrangeOverride(Size size)
        {
            if (size.Width <= 0 || size.Height <= 0) return size;
            var slots = LayoutFor(size.Width, size.Height);
            background.Arrange(new Rect(size));
            sleeve.Arrange(slots[0]);
            var halo = slots[0];
            halo.Inflate(halo.Width * .28, halo.Height * .28);
            halo.Offset(0, slots[0].Height * .06);
            shadow.Arrange(halo);
            Compose((double)GetValue(ExpansionProperty));

            if (Math.Abs(slots[0].Width - lastClipW) > 0.5 || Math.Abs(slots[0].Height - lastClipH) > 0.5)
            {
                lastClipW = slots[0].Width;
                lastClipH = slots[0].Height;
                double radius = slots[0].Width * .035;
                var clip = new RectangleGeometry(new Rect(slots[0].Size), radius, radius);
                clip.Freeze();
                sleeve.Clip = clip;
                outline.CornerRadius = new CornerRadius(radius);
            }

            lyrics.Arrange(slots[1]);
            bool portrait = size.Height > size.Width * 1.08;
            double clockH = Math.Max(12, clock.DesiredSize.Height);
            double clockY = portrait
                ? Math.Max(6, Math.Min(size.Height * .025, Math.Max(6, slots[0].Top - clockH - 6)))
                : Math.Max(8, Math.Min(size.Height * .042, Math.Max(8, slots[1].Top - clockH - 6)));
            lastClockBounds = new Rect(.06 * size.Width, clockY, .88 * size.Width, clockH);
            clock.Arrange(lastClockBounds);
            return size;
        }
    }
}
