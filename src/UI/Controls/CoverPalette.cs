using System;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Services.Lighting;

namespace Ahenk.UI.Controls
{
    internal sealed class AlbumPalette
    {
        public Color Primary { get; set; }
        public Color Secondary { get; set; }
        public Color Accent { get; set; }
        public Color Highlight { get; set; }
        public Color Ambient { get; set; }
        public bool IsMonochrome { get; set; }
        public int ExtractedCount { get; set; }
        public Color[] Roles { get { return new[] { Primary, Secondary, Accent, Highlight, Ambient }; } }
    }

    internal static class CoverPalette
    {
        struct LabBucket
        {
            public Oklab SumLab;
            public double Weight;
            public double Score;
            public Color Rep;
        }

        static readonly Color DefaultPrimary = Color.FromRgb(91, 228, 195);
        static readonly Color DefaultSecondary = Color.FromRgb(147, 112, 219);
        static readonly Color DefaultAccent = Color.FromRgb(255, 143, 177);
        static readonly Color DefaultHighlight = Color.FromRgb(210, 240, 255);
        static readonly Color DefaultAmbient = Color.FromRgb(42, 68, 86);

        // Copies a tiny 48x48 BGRA buffer quickly on UI thread so OKLab clustering runs off-thread without stalling UI.
        public static byte[] ExtractPixelsForBackground(BitmapSource bmp, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (bmp == null || bmp.PixelWidth <= 0 || bmp.PixelHeight <= 0)
                return null;

            double scaleX = 48.0 / bmp.PixelWidth;
            double scaleY = 48.0 / bmp.PixelHeight;
            double scale = Math.Min(scaleX, scaleY);
            if (scale <= 0 || double.IsNaN(scale) || double.IsInfinity(scale)) scale = 1.0;

            BitmapSource source = bmp;
            if (bmp.PixelWidth > 48 || bmp.PixelHeight > 48)
                source = new TransformedBitmap(bmp, new ScaleTransform(scale, scale));

            var pixels = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            width = Math.Max(1, pixels.PixelWidth);
            height = Math.Max(1, pixels.PixelHeight);
            byte[] bytes = new byte[width * height * 4];
            pixels.CopyPixels(bytes, width * 4, 0);
            return bytes;
        }

        public static AlbumPalette ExtractPalette(byte[] bgra, int width, int height, bool monochromeComplementary)
        {
            if (bgra == null || bgra.Length < 4)
                return BuildFallbackPalette();

            // Step 1: Collect quantized 8x8x8 RGB buckets (ignore alpha < 96)
            var buckets = new Dictionary<int, LabBucket>(128);
            int pixelCount = bgra.Length / 4;
            int validPixels = 0;
            double totalChromaWeighted = 0;

            for (int i = 0; i < pixelCount; i++)
            {
                int off = i * 4;
                byte a = bgra[off + 3];
                if (a < 96) continue;

                byte r = bgra[off + 2];
                byte g = bgra[off + 1];
                byte b = bgra[off];
                Color c = Color.FromRgb(r, g, b);
                Oklab lab = ColorScience.ToOklab(c);

                int key = ((r >> 5) << 6) | ((g >> 5) << 3) | (b >> 5);
                LabBucket bk;
                buckets.TryGetValue(key, out bk);
                bk.SumLab.L += lab.L;
                bk.SumLab.A += lab.A;
                bk.SumLab.B += lab.B;
                bk.Weight += 1.0;
                buckets[key] = bk;

                validPixels++;
                totalChromaWeighted += ColorScience.Chroma(lab);
            }

            if (validPixels == 0 || buckets.Count == 0)
                return BuildFallbackPalette();

            double meanChroma = totalChromaWeighted / validPixels;
            bool isMonochrome = meanChroma < 0.032;

            // Compute representative color and perceptual salience score for each bucket
            var candidates = new List<LabBucket>(buckets.Count);
            foreach (var kv in buckets)
            {
                LabBucket bk = kv.Value;
                Oklab avg = new Oklab
                {
                    L = bk.SumLab.L / bk.Weight,
                    A = bk.SumLab.A / bk.Weight,
                    B = bk.SumLab.B / bk.Weight
                };
                double chroma = ColorScience.Chroma(avg);
                // Penalize crushed blacks / blown whites unless the whole cover is dark/bright
                double lumaBalance = 1.0 - Math.Min(0.65, Math.Abs(avg.L - 0.56) * 0.9);
                double salience = (0.35 + chroma * 4.8) * Math.Max(0.25, lumaBalance);

                bk.SumLab = avg;
                bk.Score = Math.Sqrt(bk.Weight) * salience;
                bk.Rep = ColorScience.FromOklab(avg);
                candidates.Add(bk);
            }

            candidates.Sort(delegate (LabBucket x, LabBucket y) { return y.Score.CompareTo(x.Score); });

            // Handle monochrome / all-black / all-white deterministically without fabricating rainbow colors
            if (isMonochrome)
                return BuildMonochromePalette(candidates[0].Rep, monochromeComplementary);

            // Step 2: Deterministic OKLab k-means seeding (diverse top candidates) + 6 refinement iterations
            double minClusterSep = meanChroma < 0.095 ? 0.065 : 0.11;
            var centroids = new List<Oklab>(6);
            for (int i = 0; i < candidates.Count && centroids.Count < 6; i++)
            {
                Color rep = candidates[i].Rep;
                bool tooClose = false;
                for (int c = 0; c < centroids.Count; c++)
                {
                    if (ColorScience.OklabDistance(rep, ColorScience.FromOklab(centroids[c])) < minClusterSep)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (!tooClose || centroids.Count == 0)
                    centroids.Add(candidates[i].SumLab);
            }

            if (centroids.Count > 1)
            {
                var accum = new Oklab[centroids.Count];
                var weightSum = new double[centroids.Count];

                for (int iter = 0; iter < 6; iter++)
                {
                    Array.Clear(accum, 0, accum.Length);
                    Array.Clear(weightSum, 0, weightSum.Length);

                    for (int i = 0; i < candidates.Count; i++)
                    {
                        Oklab p = candidates[i].SumLab;
                        double w = candidates[i].Weight;
                        int best = 0;
                        double bestDist = double.MaxValue;
                        for (int c = 0; c < centroids.Count; c++)
                        {
                            double dl = p.L - centroids[c].L;
                            double da = p.A - centroids[c].A;
                            double db = p.B - centroids[c].B;
                            double d2 = dl * dl + da * da + db * db;
                            if (d2 < bestDist) { bestDist = d2; best = c; }
                        }
                        accum[best].L += p.L * w;
                        accum[best].A += p.A * w;
                        accum[best].B += p.B * w;
                        weightSum[best] += w;
                    }

                    for (int c = 0; c < centroids.Count; c++)
                    {
                        if (weightSum[c] > 0)
                        {
                            centroids[c] = new Oklab
                            {
                                L = accum[c].L / weightSum[c],
                                A = accum[c].A / weightSum[c],
                                B = accum[c].B / weightSum[c]
                            };
                        }
                    }
                }
            }

            // Rank distinct clusters with chroma preference & merge overly close colors (OKLab dist < 0.12)
            var ranked = new List<LabBucket>(centroids.Count);
            for (int c = 0; c < centroids.Count; c++)
            {
                double totalW = 0;
                for (int i = 0; i < candidates.Count; i++)
                {
                    Oklab p = candidates[i].SumLab;
                    double dl = p.L - centroids[c].L;
                    double da = p.A - centroids[c].A;
                    double db = p.B - centroids[c].B;
                    if (dl * dl + da * da + db * db < 0.04)
                        totalW += candidates[i].Weight;
                }
                if (totalW <= 0) totalW = 1.0;

                Color rep = ColorScience.FromOklab(centroids[c]);
                double ch = ColorScience.Chroma(centroids[c]);
                double lumaPref = 1.0 - Math.Min(0.60, Math.Abs(centroids[c].L - 0.58));
                double score = totalW * (0.25 + ch * 5.2) * lumaPref;

                ranked.Add(new LabBucket { SumLab = centroids[c], Weight = totalW, Score = score, Rep = rep });
            }

            ranked.Sort(delegate (LabBucket x, LabBucket y) { return y.Score.CompareTo(x.Score); });

            var distinct = new List<Color>(5);
            for (int i = 0; i < ranked.Count; i++)
            {
                Color c = ranked[i].Rep;
                bool merged = false;
                for (int j = 0; j < distinct.Count; j++)
                {
                    if (ColorScience.OklabDistance(c, distinct[j]) < minClusterSep)
                    {
                        merged = true;
                        break;
                    }
                }
                if (!merged) distinct.Add(c);
                if (distinct.Count == 5) break;
            }

            Color primary = ColorScience.LiftMinimumLuma(distinct[0], 0.38);
            Color secondary = distinct.Count >= 2
                ? ColorScience.LiftMinimumLuma(distinct[1], 0.34)
                : ColorScience.AdjustColor(primary, 0.85, 1.18, 0.10);
            Color accent = distinct.Count >= 3
                ? ColorScience.LiftMinimumLuma(distinct[2], 0.42)
                : ColorScience.AdjustColor(secondary, 1.12, 1.14, -0.08);
            Color highlight = distinct.Count >= 4
                ? ColorScience.LiftMinimumLuma(distinct[3], 0.68)
                : ColorScience.AdjustColor(primary, 0.72, 1.32, 0.0);
            Color ambient = distinct.Count >= 5
                ? ColorScience.AdjustColor(distinct[4], 0.75, 0.58, 0.0)
                : ColorScience.AdjustColor(primary, 0.70, 0.52, 0.0);

            return new AlbumPalette
            {
                Primary = primary,
                Secondary = secondary,
                Accent = accent,
                Highlight = highlight,
                Ambient = ambient,
                IsMonochrome = false,
                ExtractedCount = distinct.Count
            };
        }

        static AlbumPalette BuildMonochromePalette(Color anchor, bool monochromeComplementary)
        {
            Oklab lab = ColorScience.ToOklab(anchor);
            double baseL = Math.Max(0.40, Math.Min(0.76, lab.L < 0.25 ? 0.55 : lab.L));
            Color p = ColorScience.FromOklab(new Oklab { L = baseL, A = lab.A * 0.4, B = lab.B * 0.4 });
            Color s = ColorScience.AdjustColor(p, 0.3, 0.72, 0);
            Color h = ColorScience.AdjustColor(p, 0.2, 1.28, 0);
            Color a = monochromeComplementary ? ColorScience.ComplementaryAccent(p) : ColorScience.AdjustColor(p, 0.25, 0.90, 0);
            Color amb = ColorScience.AdjustColor(p, 0.2, 0.42, 0);

            return new AlbumPalette
            {
                Primary = p,
                Secondary = s,
                Accent = a,
                Highlight = h,
                Ambient = amb,
                IsMonochrome = true,
                ExtractedCount = 1
            };
        }

        internal static AlbumPalette ForMissingCover(string key)
        {
            if (string.IsNullOrEmpty(key)) return BuildFallbackPalette();
            uint hash = 5381;
            foreach (char c in key) hash = unchecked(hash * 33 + c);
            double hue = hash % 360;
            return new AlbumPalette
            {
                Primary = ColorScience.HsvToRgb(hue, .68, .97),
                Secondary = ColorScience.HsvToRgb(hue + 68, .61, .94),
                Accent = ColorScience.HsvToRgb(hue - 42, .72, 1),
                Highlight = ColorScience.HsvToRgb(hue + 25, .22, 1),
                Ambient = ColorScience.HsvToRgb(hue, .58, .28)
            };
        }

        public static AlbumPalette BuildFallbackPalette()
        {
            return new AlbumPalette
            {
                Primary = DefaultPrimary,
                Secondary = DefaultSecondary,
                Accent = DefaultAccent,
                Highlight = DefaultHighlight,
                Ambient = DefaultAmbient,
                IsMonochrome = false,
                ExtractedCount = 0
            };
        }

        // Backward-compatible 2-color signature
        public static Color[] Extract(byte[] bgra)
        {
            int px = bgra != null ? Math.Max(1, (int)Math.Sqrt(bgra.Length / 4.0)) : 1;
            var pal = ExtractPalette(bgra, px, px, false);
            return new[] { pal.Primary, pal.Secondary };
        }

        public static AlbumPalette ExtractPaletteFromBitmap(BitmapSource bmp, bool monochromeComplementary)
        {
            int w, h;
            byte[] bytes = ExtractPixelsForBackground(bmp, out w, out h);
            return bytes != null ? ExtractPalette(bytes, w, h, monochromeComplementary) : BuildFallbackPalette();
        }

        public static Color[] ExtractFromBitmap(BitmapSource bmp)
        {
            var pal = ExtractPaletteFromBitmap(bmp, false);
            return new[] { pal.Primary, pal.Secondary };
        }
    }
}
