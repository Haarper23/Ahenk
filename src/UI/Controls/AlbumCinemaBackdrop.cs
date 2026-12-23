using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ahenk.UI.Controls
{
    // Full-bleed album artwork treatment for the cinematic lyrics surface.
    // Motion is deterministic and driven by the caller's supplied song time.
    internal sealed class AlbumCinemaBackdrop : FrameworkElement
    {
        const double CoverFadeSeconds = 0.85;
        ImageSource currentArt;
        ImageSource previousArt;
        ImageSource softArt, previousSoft;
        internal static readonly DependencyProperty DetailProperty = DependencyProperty.Register(
            "Detail", typeof(double), typeof(AlbumCinemaBackdrop),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly Brush Base = CreateFrozenBrush(Color.FromRgb(7, 8, 12));
        static readonly Brush LandscapeScrim = CreateScrim(true);
        static readonly Brush PortraitScrim = CreateScrim(false);
        static readonly Brush EdgeShade = CreateEdgeShade();
        static readonly Brush BrightArtworkVeil = CreateFrozenBrush(Color.FromArgb(68, 5, 7, 12));
        static readonly Brush VeryBrightArtworkVeil = CreateFrozenBrush(Color.FromArgb(118, 5, 7, 12));

        Brush accentGlow = CreateAccentGlow(Color.FromRgb(88, 112, 168), false);
        Color accentColor = Color.FromRgb(88, 112, 168);
        bool accentBoostedForDark;
        double currentLuminance = 0.30;

        // Pre-baked 1:1 opaque Bgr32 composite of (Base + softArt + Scrim + Veil + AccentGlow + EdgeShade)
        // eliminates 5 full-screen passes (upscaling + 3 gradient/radial-gradient passes) per frame.
        BitmapSource cachedComposedBackdrop;
        ImageSource cachedCompSoftArt;
        int cachedCompW = -1, cachedCompH = -1;
        int cachedCompLumBucket = -1;
        Color cachedCompAccent;

        internal bool DisableAtmosphereCacheForTest;
        internal int InvalidationCount { get; private set; }
        internal double CurrentArtworkLuminance { get { return currentLuminance; } }

        internal void ResetDiagnosticsForTest()
        {
            InvalidationCount = 0;
        }

        void RequestRedraw()
        {
            InvalidationCount++;
            InvalidateVisual();
        }

        static Brush CreateFrozenBrush(Color color)
        {
            var b = new SolidColorBrush(color);
            b.Freeze();
            return b;
        }

        // Materialize a tiny frozen Bgr32 thumbnail once per artwork so OnRender never re-evaluates
        // a TransformedBitmap pipeline and never retains a reference to the full-resolution source.
        static ImageSource SoftenAndMeasureLuminance(ImageSource art, out double avgLuminance)
        {
            avgLuminance = 0.30;
            var bitmap = art as BitmapSource;
            if (bitmap == null || bitmap.PixelWidth < 32 || bitmap.PixelHeight < 32) return art;
            try
            {
                double scale = 28.0 / Math.Min(bitmap.PixelWidth, bitmap.PixelHeight);
                var transformed = new TransformedBitmap(bitmap, new ScaleTransform(scale, scale));
                int w = Math.Max(1, transformed.PixelWidth);
                int h = Math.Max(1, transformed.PixelHeight);
                var converted = new FormatConvertedBitmap(transformed, PixelFormats.Bgr32, null, 0);
                int stride = w * 4;
                var pixels = new byte[stride * h];
                converted.CopyPixels(pixels, stride, 0);

                double lumSum = 0;
                int count = w * h;
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    double b = pixels[i] / 255.0;
                    double g = pixels[i + 1] / 255.0;
                    double r = pixels[i + 2] / 255.0;
                    lumSum += 0.2126 * r + 0.7152 * g + 0.0722 * b;
                }
                if (count > 0) avgLuminance = lumSum / count;

                var materialized = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
                materialized.Freeze();
                return materialized;
            }
            catch (Exception)
            {
                return art;
            }
        }

        double transitionProgress;
        double songSeconds;
        double audioEnergy;
        bool reducedMotion;
        bool playing;
        bool hasRenderedOnce;

        internal AlbumCinemaBackdrop()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        }

        internal void Reset()
        {
            currentArt = null;
            previousArt = null;
            softArt = null;
            previousSoft = null;
            cachedComposedBackdrop = null;
            cachedCompSoftArt = null;
            cachedCompW = cachedCompH = -1;
            cachedCompLumBucket = -1;
            transitionProgress = 0;
            songSeconds = 0;
            audioEnergy = 0;
            currentLuminance = 0.30;
            hasRenderedOnce = false;
            RequestRedraw();
        }

        internal void Update(ImageSource art, bool isReducedMotion, bool isPlaying, double seconds, double energy)
        {
            if (Visibility != Visibility.Visible) return;

            if (!IsFinite(seconds)) seconds = 0;
            if (!IsFinite(energy)) energy = 0;
            seconds = Math.Max(0, seconds);
            energy = Math.Max(0, Math.Min(1, energy));

            bool changed = !object.ReferenceEquals(art, currentArt);
            if (changed)
            {
                previousArt = currentArt;
                previousSoft = softArt;
                double lum;
                softArt = SoftenAndMeasureLuminance(art, out lum);
                currentLuminance = art == null ? 0.15 : lum;
                currentArt = art;
                transitionProgress = 0;
                if (previousArt == null) previousSoft = null;
                UpdateAccentGlowIfNeeded();
            }

            // A new track can reset the position. A seek within the track must never revive the old cover.
            if (previousArt != null)
            {
                double delta = changed ? 0 : seconds - songSeconds;
                if (isReducedMotion || delta < -.04 || delta > 1 || (changed && !isPlaying))
                    transitionProgress = CoverFadeSeconds;
                else if (isPlaying) transitionProgress += Math.Max(0, delta);
            }
            if (transitionProgress >= CoverFadeSeconds) previousArt = previousSoft = null;

            bool stateUnchanged = hasRenderedOnce
                && !changed
                && previousArt == null
                && reducedMotion == isReducedMotion
                && playing == isPlaying
                && ((!isPlaying || isReducedMotion) || (Math.Abs(songSeconds - seconds) < 1e-4 && Math.Abs(audioEnergy - energy) < 1e-3));

            reducedMotion = isReducedMotion;
            playing = isPlaying;
            songSeconds = seconds;
            audioEnergy = energy;

            if (!stateUnchanged)
            {
                hasRenderedOnce = true;
                RequestRedraw();
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double width = ActualWidth;
            double height = ActualHeight;
            if (width < 1 || height < 1) return;

            Rect bounds = new Rect(0, 0, width, height);
            double fade = previousArt == null ? 1.0 : Clamp01(transitionProgress / CoverFadeSeconds);
            fade = fade * fade * (3 - 2 * fade);
            double detail = (double)GetValue(DetailProperty);

            // Fast 1:1 opaque Bgr32 blit when settled (no active crossfade & no full-bleed detail layer).
            // Slightly overscanned by 2% so subtle ambient pan still runs smoothly with zero gradient re-rasterization.
            if (!DisableAtmosphereCacheForTest && previousArt == null && detail <= 0.001)
            {
                var composed = GetOrBuildComposedBackdrop(width, height);
                if (composed != null)
                {
                    double panX = reducedMotion ? 0 : Math.Sin(songSeconds * 0.071) * width * 0.006;
                    double panY = reducedMotion ? 0 : Math.Cos(songSeconds * 0.057) * height * 0.006;
                    double bleedX = width * 0.01;
                    double bleedY = height * 0.01;
                    dc.DrawImage(composed, new Rect(-bleedX + panX, -bleedY + panY, width + bleedX * 2, height + bleedY * 2));
                    return;
                }
            }

            dc.DrawRectangle(Base, null, bounds);
            if (previousArt != null && fade < 1.0)
                DrawArtwork(dc, detail > .5 ? previousArt : previousSoft, bounds, currentArt == null ? 1 - fade : 1, 0.0, 0.0, 0.0);

            if (currentArt != null)
            {
                double drift = reducedMotion ? 0 : Math.Sin(songSeconds * 0.13) * 0.018;
                double pulse = reducedMotion || !playing ? 0 : audioEnergy * 0.006;
                double panX = reducedMotion ? 0 : Math.Sin(songSeconds * 0.071) * width * 0.008;
                double panY = reducedMotion ? 0 : Math.Cos(songSeconds * 0.057) * height * 0.008;
                if (detail < 1) DrawArtwork(dc, softArt, bounds, fade, drift + pulse, panX, panY);
                if (detail > 0) DrawArtwork(dc, currentArt, bounds, fade * detail, drift + pulse, panX, panY);
            }

            DrawAtmosphere(dc, bounds);
        }

        static void DrawArtwork(DrawingContext dc, ImageSource art, Rect bounds, double opacity, double zoom, double panX, double panY)
        {
            if (art == null || opacity <= 0) return;
            double sourceWidth = art.Width;
            double sourceHeight = art.Height;
            if (sourceWidth <= 0 || sourceHeight <= 0) return;

            double scale = Math.Max(bounds.Width / sourceWidth, bounds.Height / sourceHeight) * (1.08 + zoom);
            double drawWidth = sourceWidth * scale;
            double drawHeight = sourceHeight * scale;
            double x = (bounds.Width - drawWidth) * 0.5 + panX;
            double y = (bounds.Height - drawHeight) * 0.5 + panY;
            if (opacity < 0.999) dc.PushOpacity(opacity);
            dc.DrawImage(art, new Rect(x, y, drawWidth, drawHeight));
            if (opacity < 0.999) dc.Pop();
        }

        internal void SetAccent(Color color)
        {
            if (accentColor == color) return;
            accentColor = color;
            UpdateAccentGlowIfNeeded(true);
            RequestRedraw();
        }

        void UpdateAccentGlowIfNeeded(bool force = false)
        {
            bool boostForDark = currentLuminance < 0.16;
            if (!force && boostForDark == accentBoostedForDark) return;
            accentBoostedForDark = boostForDark;
            accentGlow = CreateAccentGlow(accentColor, boostForDark);
        }

        int GetLuminanceBucket()
        {
            if (currentArt == null) return 0;
            if (currentLuminance > 0.74) return 3;
            if (currentLuminance > 0.58) return 2;
            if (currentLuminance < 0.16) return 1;
            return 0;
        }

        BitmapSource GetOrBuildComposedBackdrop(double width, double height)
        {
            int pw = Math.Max(1, Math.Min(2560, (int)Math.Round(width)));
            int ph = Math.Max(1, Math.Min(1440, (int)Math.Round(height)));
            int lumBucket = GetLuminanceBucket();
            if (cachedComposedBackdrop != null
                && cachedCompW == pw
                && cachedCompH == ph
                && cachedCompLumBucket == lumBucket
                && cachedCompAccent == accentColor
                && object.ReferenceEquals(cachedCompSoftArt, softArt))
                return cachedComposedBackdrop;

            var r = new Rect(0, 0, pw, ph);
            var dv = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.Linear);
            using (var rdc = dv.RenderOpen())
            {
                rdc.DrawRectangle(Base, null, r);
                if (softArt != null)
                    DrawArtwork(rdc, softArt, r, 1.0, 0.0, 0.0, 0.0);
                DrawAtmosphereDirect(rdc, r);
            }
            var rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            int stride = pw * 4;
            var pixels = new byte[stride * ph];
            rtb.CopyPixels(pixels, stride, 0);
            var opaque = BitmapSource.Create(pw, ph, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
            opaque.Freeze();

            cachedComposedBackdrop = opaque;
            cachedCompSoftArt = softArt;
            cachedCompW = pw;
            cachedCompH = ph;
            cachedCompLumBucket = lumBucket;
            cachedCompAccent = accentColor;
            return opaque;
        }

        void DrawAtmosphere(DrawingContext dc, Rect bounds)
        {
            DrawAtmosphereDirect(dc, bounds);
        }

        void DrawAtmosphereDirect(DrawingContext dc, Rect bounds)
        {
            bool landscape = bounds.Height <= bounds.Width * 1.08;
            dc.DrawRectangle(landscape ? LandscapeScrim : PortraitScrim, null, bounds);
            if (currentArt != null)
            {
                if (currentLuminance > 0.74)
                    dc.DrawRectangle(VeryBrightArtworkVeil, null, bounds);
                else if (currentLuminance > 0.58)
                    dc.DrawRectangle(BrightArtworkVeil, null, bounds);
            }
            dc.DrawRectangle(accentGlow, null, bounds);
            dc.DrawRectangle(EdgeShade, null, bounds);
        }

        static Brush CreateScrim(bool landscape)
        {
            var brush = new LinearGradientBrush();
            brush.StartPoint = landscape ? new Point(.12, .5) : new Point(.5, .1);
            brush.EndPoint = landscape ? new Point(1, .5) : new Point(.5, 1);
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 5, 7, 12), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(landscape ? (byte)172 : (byte)176, 5, 7, 12), .48));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(landscape ? (byte)222 : (byte)228, 5, 7, 12), 1));
            brush.Freeze();
            return brush;
        }

        static Brush CreateEdgeShade()
        {
            var brush = new LinearGradientBrush { StartPoint = new Point(.5, 0), EndPoint = new Point(.5, 1) };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(48, 3, 5, 9), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 3, 5, 9), .32));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(62, 3, 5, 9), 1));
            brush.Freeze();
            return brush;
        }

        static Brush CreateAccentGlow(Color color, bool boostForDark)
        {
            var brush = new RadialGradientBrush();
            brush.Center = new Point(.28, .34);
            brush.GradientOrigin = brush.Center;
            brush.RadiusX = .72;
            brush.RadiusY = .78;
            byte a0 = boostForDark ? (byte)64 : (byte)42;
            byte a1 = boostForDark ? (byte)24 : (byte)15;
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(a0, color.R, color.G, color.B), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(a1, color.R, color.G, color.B), .55));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
            brush.Freeze();
            return brush;
        }

        static double Clamp01(double value)
        {
            return Math.Max(0, Math.Min(1, value));
        }

        static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
