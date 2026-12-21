using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Lighting;
using Ahenk.UI.LyricsEngine;

namespace Ahenk.UI.Controls
{
    // Ambient 2.0 (Phase 9.6.8): Caches static backdrop geometry separately from lightweight
    // dynamic shimmer/twinkle/parallax layers so OnRender runs with minimal allocation,
    // plus DeepSpace, MidnightOcean, MountainDusk, and PureBlackOled themes.
    internal sealed class AmbientScene : FrameworkElement
    {
        internal static readonly string[] AllBackdrops = new[]
        {
            "Aurora",
            "Midnight",
            "Album",
            "Custom",
            "DeepSpace",
            "MidnightOcean",
            "MountainDusk",
            "PureBlackOled"
        };

        static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("tr-TR");
        static readonly Typeface ClockTypeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Light, FontStretches.Normal);
        static readonly Typeface TrackTypeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        const long MaxWallpaperBytes = 64L * 1024 * 1024;
        const long MaxWallpaperPixels = 80000000L;

        DrawingGroup sky;
        BitmapSource skyBitmap;
        string cachedGlowKey1 = "", cachedGlowKey2 = "";
        BitmapSource cachedGlowBmp1, cachedGlowBmp2;
        double builtW = -1, builtH = -1;
        string builtTheme = "";
        Color builtPrimary, builtSecondary;
        ImageSource builtCover;
        BitmapImage wallpaper, pendingWallpaper;
        string loadedPath = "", pendingPath = "";
        long pathGeneration;

        // Cached FormattedText instances so OnRender allocates zero typography objects on steady frames.
        string cachedClockKey = "";
        FormattedText cachedClockFt;
        string cachedDateKey = "";
        FormattedText cachedDateFt;
        string cachedTitleKey = "";
        FormattedText cachedTitleFt;
        string cachedArtistKey = "";
        FormattedText cachedArtistFt;

        internal bool DynamicOverlayEnabled = true;
        internal bool ReducedGlowMode;
        internal bool DisableTextCacheForTest;
        internal bool DisableSkyBitmapCacheForTest;

        DateTime timeNow = DateTime.Now;
        ImageSource coverArt;
        string trackTitle = "", trackArtist = "";
        Color primary = Color.FromRgb(84, 218, 200), secondary = Color.FromRgb(148, 128, 255);
        bool showClock = true, reducedMotion, oledShift = true;
        double brightnessScale = 1.0;
        string backdropTheme = "Aurora";

        internal int SkyBuildCount { get; private set; }

        internal static BitmapImage LoadWallpaper(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            try
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext != ".jpg" && ext != ".jpeg" && ext != ".png") return null;
                Uri u = new Uri(path);
                if (u.IsUnc) return null;
                string root = Path.GetPathRoot(path);
                if (!string.IsNullOrEmpty(root) && new DriveInfo(root).DriveType == DriveType.Network) return null;
                var info = new FileInfo(path);
                if (!info.Exists || info.Length <= 0 || info.Length > MaxWallpaperBytes) return null;

                using (var fs = File.OpenRead(path))
                {
                    var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                    if (!(decoder is JpegBitmapDecoder || decoder is PngBitmapDecoder) || decoder.Frames.Count == 0)
                        return null;
                    var frame = decoder.Frames[0];
                    if ((long)frame.PixelWidth * frame.PixelHeight > MaxWallpaperPixels)
                        return null;
                }

                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 1920;
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch (Exception)
            {
                return null;
            }
        }

        async void ChangeWallpaper(string path)
        {
            long gen = ++pathGeneration;
            pendingPath = path ?? "";
            if (string.IsNullOrEmpty(pendingPath))
            {
                wallpaper = null;
                loadedPath = "";
                InvalidateVisual();
                return;
            }
            BitmapImage loaded = await Task.Run(delegate { return LoadWallpaper(pendingPath); });
            if (gen != pathGeneration) return;
            pendingWallpaper = loaded;
            wallpaper = loaded;
            loadedPath = pendingPath;
            builtTheme = "";
            InvalidateVisual();
        }

        public AmbientScene()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
            // Phase 10.0 Beta: Do NOT attach BitmapCache on AmbientScene — controlled A/B profiling proved
            // BitmapCache forces intermediate bitmap blits every render pass, regressing 3-monitor rendering by +54.7%.
            // Static backdrop geometry is pre-rasterized into an opaque frozen Bgr32 BitmapSource and typography is cached per-key.
        }

        public void Update(
            DateTime now,
            ImageSource cover,
            string title,
            string artist,
            Color primaryColor,
            Color secondaryColor,
            bool clock,
            bool reduced,
            bool shift,
            double brightness,
            string backdrop,
            string customPath = null)
        {
            timeNow = now;
            coverArt = cover;
            trackTitle = title ?? "";
            trackArtist = artist ?? "";
            primary = primaryColor;
            secondary = secondaryColor;
            showClock = clock;
            reducedMotion = reduced;
            oledShift = shift;
            brightnessScale = Math.Max(0.15, Math.Min(1.0, brightness));
            backdropTheme = LightSettings.NormalizeAmbientBackdrop(backdrop);

            string requested = backdropTheme == "Custom" ? (customPath ?? "") : "";
            if (!string.Equals(requested, pendingPath, StringComparison.OrdinalIgnoreCase))
                ChangeWallpaper(requested);

            InvalidateVisual();
        }

        static void Glow(DrawingContext dc, Rect bounds, Color color)
        {
            var g = new RadialGradientBrush(Color.FromArgb(color.A, color.R, color.G, color.B), Color.FromArgb(0, color.R, color.G, color.B));
            g.Freeze();
            dc.DrawEllipse(g, null, new Point(bounds.Left + bounds.Width * 0.5, bounds.Top + bounds.Height * 0.5), bounds.Width * 0.5, bounds.Height * 0.5);
        }

        void EnsureStaticSky(double w, double h)
        {
            bool coverDiff = backdropTheme == "Album" && !ReferenceEquals(builtCover, coverArt);
            if (sky != null
                && Math.Abs(builtW - w) < 1.0
                && Math.Abs(builtH - h) < 1.0
                && string.Equals(builtTheme, backdropTheme, StringComparison.Ordinal)
                && builtPrimary == primary
                && builtSecondary == secondary
                && !coverDiff)
            {
                return;
            }

            builtW = w;
            builtH = h;
            builtTheme = backdropTheme;
            builtPrimary = primary;
            builtSecondary = secondary;
            builtCover = coverArt;
            SkyBuildCount++;

            var dg = new DrawingGroup();
            using (var dc = dg.Open())
            {
                var full = new Rect(0, 0, w, h);
                if (backdropTheme == "PureBlackOled")
                {
                    dc.DrawRectangle(Brushes.Black, null, full);
                }
                else if (backdropTheme == "Custom" && wallpaper != null)
                {
                    dc.DrawRectangle(Brushes.Black, null, full);
                    double sx = w / Math.Max(1.0, wallpaper.Width);
                    double sy = h / Math.Max(1.0, wallpaper.Height);
                    double sc = Math.Max(sx, sy);
                    double dw = wallpaper.Width * sc;
                    double dh = wallpaper.Height * sc;
                    dc.DrawImage(wallpaper, new Rect((w - dw) * 0.5, (h - dh) * 0.5, dw, dh));
                    dc.DrawRectangle(LyricTypographyEngine.GetFrozenBrush(Colors.Black, 0.52), null, full);
                }
                else if (backdropTheme == "Album" && coverArt != null)
                {
                    dc.DrawRectangle(Brushes.Black, null, full);
                    dc.DrawImage(coverArt, full);
                    dc.DrawRectangle(LyricTypographyEngine.GetFrozenBrush(Color.FromRgb(4, 6, 12), 0.72), null, full);
                }
                else if (backdropTheme == "DeepSpace")
                {
                    var spaceBg = new LinearGradientBrush(
                        Color.FromRgb(4, 6, 16),
                        ColorScience.LerpOklab(Color.FromRgb(10, 12, 28), secondary, 0.16),
                        90);
                    spaceBg.Freeze();
                    dc.DrawRectangle(spaceBg, null, full);
                    Glow(dc, new Rect(w * 0.12, h * 0.08, w * 0.65, h * 0.55), Color.FromArgb(46, secondary.R, secondary.G, secondary.B));
                    Glow(dc, new Rect(w * 0.35, h * 0.32, w * 0.55, h * 0.52), Color.FromArgb(32, primary.R, primary.G, primary.B));

                    var rng = new Random(9601);
                    for (int s = 0; s < 48; s++)
                    {
                        double px = rng.NextDouble() * w;
                        double py = rng.NextDouble() * h * 0.85;
                        double r = 0.7 + rng.NextDouble() * 1.3;
                        dc.DrawEllipse(LyricTypographyEngine.GetFrozenBrush(Colors.White, 0.20 + rng.NextDouble() * 0.45), null, new Point(px, py), r, r);
                    }
                }
                else if (backdropTheme == "MidnightOcean")
                {
                    var oceanBg = new LinearGradientBrush(
                        Color.FromRgb(3, 10, 18),
                        ColorScience.LerpOklab(Color.FromRgb(6, 28, 42), primary, 0.22),
                        90);
                    oceanBg.Freeze();
                    dc.DrawRectangle(oceanBg, null, full);
                    Glow(dc, new Rect(-w * 0.1, h * 0.42, w * 1.2, h * 0.55), Color.FromArgb(48, primary.R, primary.G, primary.B));
                }
                else if (backdropTheme == "MountainDusk")
                {
                    var duskBg = new LinearGradientBrush(
                        Color.FromRgb(10, 11, 24),
                        ColorScience.LerpOklab(Color.FromRgb(36, 22, 42), secondary, 0.32),
                        90);
                    duskBg.Freeze();
                    dc.DrawRectangle(duskBg, null, full);

                    var ridge1 = BuildMountainGeometry(w, h, 0.72, 0.11, 91);
                    var ridge2 = BuildMountainGeometry(w, h, 0.81, 0.08, 47);
                    dc.DrawGeometry(LyricTypographyEngine.GetFrozenBrush(Color.FromRgb(14, 15, 28), 0.88), null, ridge1);
                    dc.DrawGeometry(LyricTypographyEngine.GetFrozenBrush(Color.FromRgb(7, 8, 15), 0.96), null, ridge2);
                }
                else if (backdropTheme == "Midnight")
                {
                    var midBg = new LinearGradientBrush(Color.FromRgb(3, 5, 11), Color.FromRgb(9, 14, 26), 90);
                    midBg.Freeze();
                    dc.DrawRectangle(midBg, null, full);
                    Glow(dc, new Rect(w * 0.15, h * 0.15, w * 0.70, h * 0.65), Color.FromArgb(30, primary.R, primary.G, primary.B));
                }
                else // Aurora
                {
                    var aurBg = new LinearGradientBrush(Color.FromRgb(5, 8, 15), Color.FromRgb(10, 16, 26), 90);
                    aurBg.Freeze();
                    dc.DrawRectangle(aurBg, null, full);
                    Glow(dc, new Rect(-w * 0.05, h * 0.05, w * 0.68, h * 0.56), Color.FromArgb(58, primary.R, primary.G, primary.B));
                    Glow(dc, new Rect(w * 0.36, h * 0.28, w * 0.66, h * 0.58), Color.FromArgb(52, secondary.R, secondary.G, secondary.B));
                }
            }
            dg.Freeze();
            sky = dg;
            int sw = Math.Max(1, Math.Min(3840, (int)Math.Round(w)));
            int sh = Math.Max(1, Math.Min(2160, (int)Math.Round(h)));
            var dv = new DrawingVisual();
            using (var rdc = dv.RenderOpen())
            {
                rdc.DrawDrawing(dg);
            }
            var rtb = new RenderTargetBitmap(sw, sh, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            int stride = sw * 4;
            var pixels = new byte[stride * sh];
            rtb.CopyPixels(pixels, stride, 0);
            // Convert once to exact 1:1 opaque Bgr32 BitmapSource so OnRender performs a pure 1:1 opaque pixel copy (zero alpha blending, zero scaling).
            var opaque = BitmapSource.Create(sw, sh, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
            opaque.Freeze();
            skyBitmap = opaque;
        }

        static StreamGeometry BuildMountainGeometry(double w, double h, double baseYRatio, double ampRatio, int seed)
        {
            var sg = new StreamGeometry();
            var rng = new Random(seed);
            using (var gc = sg.Open())
            {
                double baseY = h * baseYRatio;
                gc.BeginFigure(new Point(0, h), true, true);
                gc.LineTo(new Point(0, baseY), true, false);
                int steps = 10;
                for (int i = 1; i <= steps; i++)
                {
                    double x = (w * i) / steps;
                    double y = baseY - Math.Sin(i * 0.85) * h * ampRatio * (0.6 + 0.4 * rng.NextDouble());
                    gc.LineTo(new Point(x, y), true, false);
                }
                gc.LineTo(new Point(w, h), true, false);
            }
            sg.Freeze();
            return sg;
        }

        static BitmapSource GetOrBuildRadialGlowSprite(ref string keySlot, ref BitmapSource bmpSlot, Color color, double opacity)
        {
            int opQ = (int)Math.Round(Math.Max(0.0, Math.Min(1.0, opacity)) * 100.0);
            string key = color.R + "," + color.G + "," + color.B + "|" + opQ;
            if (bmpSlot != null && string.Equals(keySlot, key, StringComparison.Ordinal))
                return bmpSlot;
            keySlot = key;
            const int S = 64;
            var buf = new byte[S * S * 4];
            double invHalf = 1.0 / (S * 0.5);
            double alphaScale = opQ * 0.01;
            for (int y = 0; y < S; y++)
            {
                double dy = (y + 0.5) * invHalf - 1.0;
                double dy2 = dy * dy;
                int row = y * S * 4;
                for (int x = 0; x < S; x++)
                {
                    double dx = (x + 0.5) * invHalf - 1.0;
                    double r2 = dx * dx + dy2;
                    if (r2 >= 1.0) continue;
                    double falloff = 1.0 - Math.Sqrt(r2);
                    double a = falloff * falloff * alphaScale;
                    byte ab = (byte)(a * 255.0 + 0.5);
                    if (ab == 0) continue;
                    int off = row + x * 4;
                    // Premultiplied Pbgra32
                    buf[off] = (byte)((color.B * ab + 127) / 255);
                    buf[off + 1] = (byte)((color.G * ab + 127) / 255);
                    buf[off + 2] = (byte)((color.R * ab + 127) / 255);
                    buf[off + 3] = ab;
                }
            }
            var bmp = BitmapSource.Create(S, S, 96, 96, PixelFormats.Pbgra32, null, buf, S * 4);
            bmp.Freeze();
            bmpSlot = bmp;
            return bmp;
        }

        void RenderDynamicAtmosphereOverlay(DrawingContext dc, double w, double h)
        {
            if (!DynamicOverlayEnabled || backdropTheme == "PureBlackOled") return;
            double phase = reducedMotion ? 0.0 : (timeNow.TimeOfDay.TotalSeconds * 0.35);
            if (backdropTheme == "DeepSpace")
            {
                int starCount = ReducedGlowMode ? 3 : 6;
                for (int i = 0; i < starCount; i++)
                {
                    double tw = reducedMotion ? 0.45 : (0.20 + 0.60 * Math.Abs(Math.Sin(phase * 1.3 + i * 1.4)));
                    double x = w * (0.14 + 0.14 * i);
                    double y = h * (0.18 + ((i * 37) % 50) * 0.01);
                    dc.DrawEllipse(LyricTypographyEngine.GetFrozenBrush(Colors.White, tw * brightnessScale), null, new Point(x, y), 1.8, 1.8);
                }
            }
            else if (backdropTheme == "MidnightOcean")
            {
                double shift = Math.Sin(phase * 0.9) * w * 0.05;
                double op = (ReducedGlowMode ? 0.07 : 0.12) * brightnessScale;
                double cx = w * 0.50 + shift, cy = h * 0.72, rx = w * 0.46, ry = h * 0.22;
                if (!DisableSkyBitmapCacheForTest)
                    dc.DrawImage(GetOrBuildRadialGlowSprite(ref cachedGlowKey1, ref cachedGlowBmp1, primary, op), new Rect(cx - rx, cy - ry, rx * 2, ry * 2));
                else
                    dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(primary, op), null, new Point(cx, cy), rx, ry);
            }
            else if (backdropTheme == "Aurora" || backdropTheme == "MountainDusk")
            {
                double wave = Math.Sin(phase * 0.75);
                double op1 = (ReducedGlowMode ? 0.07 : 0.11) * brightnessScale;
                double cx1 = w * (0.35 + 0.08 * wave), cy1 = h * 0.36, rx1 = w * 0.38, ry1 = h * 0.26;
                if (!DisableSkyBitmapCacheForTest)
                    dc.DrawImage(GetOrBuildRadialGlowSprite(ref cachedGlowKey1, ref cachedGlowBmp1, primary, op1), new Rect(cx1 - rx1, cy1 - ry1, rx1 * 2, ry1 * 2));
                else
                    dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(primary, op1), null, new Point(cx1, cy1), rx1, ry1);
                if (!ReducedGlowMode)
                {
                    double op2 = 0.10 * brightnessScale;
                    double cx2 = w * (0.65 - 0.08 * wave), cy2 = h * 0.44, rx2 = w * 0.34, ry2 = h * 0.24;
                    if (!DisableSkyBitmapCacheForTest)
                        dc.DrawImage(GetOrBuildRadialGlowSprite(ref cachedGlowKey2, ref cachedGlowBmp2, secondary, op2), new Rect(cx2 - rx2, cy2 - ry2, rx2 * 2, ry2 * 2));
                    else
                        dc.DrawEllipse(LyricTypographyEngine.GetRadialGlowBrush(secondary, op2), null, new Point(cx2, cy2), rx2, ry2);
                }
            }
        }

        FormattedText GetOrBuildCachedText(ref string cacheKey, ref FormattedText cachedFt, string text, Typeface face, double size, Color color, double opacity)
        {
            if (string.IsNullOrEmpty(text)) return null;
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            if (dpi <= 0) dpi = 1.0;
            int szQ = (int)Math.Round(size * 4.0);
            int opQ = (int)Math.Round(opacity * 100.0);
            int dpiQ = (int)Math.Round(dpi * 100.0);
            string key = text + "|" + szQ + "|" + opQ + "|" + dpiQ + "|" + color.R + "," + color.G + "," + color.B;
            if (!DisableTextCacheForTest && cachedFt != null && string.Equals(cacheKey, key, StringComparison.Ordinal))
                return cachedFt;
            cacheKey = key;
            cachedFt = new FormattedText(text, Culture, FlowDirection.LeftToRight, face, size,
                LyricTypographyEngine.GetFrozenBrush(color, opacity), dpi);
            return cachedFt;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double w = ActualWidth, h = ActualHeight;
            if (w < 8 || h < 8) return;

            EnsureStaticSky(w, h);
            if (!DisableSkyBitmapCacheForTest && skyBitmap != null)
                dc.DrawImage(skyBitmap, new Rect(0, 0, w, h));
            else if (sky != null)
                dc.DrawDrawing(sky);
            RenderDynamicAtmosphereOverlay(dc, w, h);

            double sx = 0, sy = 0;
            if (oledShift && !reducedMotion)
            {
                int slot = (int)(timeNow.TimeOfDay.TotalSeconds / 15.0) % 4;
                sx = (slot == 1 || slot == 2) ? 6 : -6;
                sy = (slot >= 2) ? 4 : -4;
            }

            if (showClock && w >= 220 && h >= 140)
            {
                string clockStr = timeNow.ToString("HH:mm", Culture);
                string dateStr = timeNow.ToString("d MMMM dddd", Culture);
                double clockSize = Math.Max(32, Math.Min(92, h * 0.11));
                var cFt = GetOrBuildCachedText(ref cachedClockKey, ref cachedClockFt, clockStr, ClockTypeface, clockSize, Colors.White, 0.90 * brightnessScale);
                if (cFt != null) dc.DrawText(cFt, new Point(w * 0.07 + sx, h * 0.09 + sy));
                var dFt = GetOrBuildCachedText(ref cachedDateKey, ref cachedDateFt, dateStr, ClockTypeface, Math.Max(14, clockSize * 0.24), Color.FromRgb(206, 224, 232), 0.72 * brightnessScale);
                if (dFt != null) dc.DrawText(dFt, new Point(w * 0.07 + sx + 2, h * 0.09 + sy + clockSize * 1.12));
            }

            if ((!string.IsNullOrEmpty(trackTitle) || coverArt != null) && w >= 240 && h >= 140)
            {
                double cardH = Math.Min(72, h * 0.14);
                double cardY = h - cardH - h * 0.08 + sy;
                double cardX = w * 0.07 + sx;
                double artSide = coverArt != null ? cardH : 0;
                if (coverArt != null)
                    dc.DrawImage(coverArt, new Rect(cardX, cardY, artSide, artSide));

                var tFt = GetOrBuildCachedText(ref cachedTitleKey, ref cachedTitleFt, trackTitle, TrackTypeface, Math.Max(13, cardH * 0.30), Colors.White, 0.92 * brightnessScale);
                if (tFt != null) dc.DrawText(tFt, new Point(cardX + (artSide > 0 ? artSide + 14 : 0), cardY + 6));
                var aFt = GetOrBuildCachedText(ref cachedArtistKey, ref cachedArtistFt, trackArtist, TrackTypeface, Math.Max(11, cardH * 0.22), Color.FromRgb(186, 200, 214), 0.74 * brightnessScale);
                if (aFt != null) dc.DrawText(aFt, new Point(cardX + (artSide > 0 ? artSide + 14 : 0), cardY + cardH * 0.52));
            }
        }
    }
}
