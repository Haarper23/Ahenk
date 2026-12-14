using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Ahenk.UI.LyricsEngine
{
    internal sealed class FontPresetInfo
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string RequestedFamily { get; set; }
        public string ResolvedFamily { get; set; }
        public string CategoryLabel { get; set; }
        public bool IsNativeInstalled { get; set; }
    }

    // Shared Typography, Font Discovery, Grapheme Safety, Brush Pool & Bounded FormattedText Cache.
    // Eliminates per-frame text allocation & per-word PushOpacity overhead across all 12 renderers.
    internal static class LyricTypographyEngine
    {
        static readonly object CacheLock = new object();
        static readonly HashSet<string> InstalledFamilies = ProbeSystemFonts();
        static readonly List<FontPresetInfo> VerifiedPresets = BuildVerifiedPresets();

        const int MaxGlyphCacheEntries = 512;
        static readonly Dictionary<string, CacheNode> GlyphCache = new Dictionary<string, CacheNode>(StringComparer.Ordinal);
        static readonly LinkedList<string> GlyphLru = new LinkedList<string>();

        static readonly Dictionary<uint, SolidColorBrush> FrozenBrushCache = new Dictionary<uint, SolidColorBrush>();
        static readonly Dictionary<uint, RadialGradientBrush> FrozenRadialGlowCache = new Dictionary<uint, RadialGradientBrush>();
        static readonly Dictionary<ulong, Pen> FrozenPenCache = new Dictionary<ulong, Pen>();
        static readonly Dictionary<string, Typeface> TypefaceCache = new Dictionary<string, Typeface>(StringComparer.Ordinal);

        public static long CacheHits { get; private set; }
        public static long CacheMisses { get; private set; }
        public static int CachedGlyphCount { get { lock (CacheLock) return GlyphCache.Count; } }

        sealed class CacheNode
        {
            public FormattedText Formatted;
            public LinkedListNode<string> LruNode;
        }

        static HashSet<string> ProbeSystemFonts()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var ff in Fonts.SystemFontFamilies)
                {
                    if (ff != null && !string.IsNullOrWhiteSpace(ff.Source))
                        set.Add(ff.Source.Trim());
                }
            }
            catch (Exception)
            {
                set.Add("Segoe UI");
                set.Add("Arial");
            }
            if (set.Count == 0) set.Add("Segoe UI");
            return set;
        }

        static string ResolveWithFallback(string requested, params string[] fallbacks)
        {
            if (!string.IsNullOrWhiteSpace(requested) && InstalledFamilies.Contains(requested.Trim()))
                return requested.Trim();

            if (fallbacks != null)
            {
                for (int i = 0; i < fallbacks.Length; i++)
                {
                    if (!string.IsNullOrWhiteSpace(fallbacks[i]) && InstalledFamilies.Contains(fallbacks[i]))
                        return fallbacks[i];
                }
            }

            if (InstalledFamilies.Contains("Segoe UI")) return "Segoe UI";
            if (InstalledFamilies.Contains("Arial")) return "Arial";
            foreach (var any in InstalledFamilies) return any;
            return "Segoe UI";
        }

        static List<FontPresetInfo> BuildVerifiedPresets()
        {
            var specs = new[]
            {
                new[] { "modern-sans", "Modern Sans (Segoe UI)", "Segoe UI", "Segoe UI Variable", "Calibri", "Arial" },
                new[] { "rounded", "Rounded (Candara / Bahnschrift)", "Bahnschrift", "Candara", "Segoe UI" },
                new[] { "humanist", "Humanist (Calibri / Candara)", "Calibri", "Candara", "Segoe UI" },
                new[] { "elegant-serif", "Elegant Serif (Georgia)", "Georgia", "Cambria", "Times New Roman" },
                new[] { "editorial", "Editorial (Cambria)", "Cambria", "Georgia", "Times New Roman" },
                new[] { "monospace", "Monospace (Consolas)", "Consolas", "Cascadia Code", "Courier New" },
                new[] { "display", "Display (Trebuchet MS)", "Trebuchet MS", "Bahnschrift", "Segoe UI" },
                new[] { "minimal", "Minimal (Arial / Segoe UI)", "Arial", "Segoe UI", "Verdana" }
            };

            var list = new List<FontPresetInfo>(specs.Length);
            for (int i = 0; i < specs.Length; i++)
            {
                string req = specs[i][2];
                var fb = new string[specs[i].Length - 3];
                Array.Copy(specs[i], 3, fb, 0, fb.Length);
                string resolved = ResolveWithFallback(req, fb);
                list.Add(new FontPresetInfo
                {
                    Id = specs[i][0],
                    DisplayName = specs[i][1],
                    RequestedFamily = req,
                    ResolvedFamily = resolved,
                    CategoryLabel = specs[i][1],
                    IsNativeInstalled = InstalledFamilies.Contains(req)
                });
            }
            return list;
        }

        public static IList<FontPresetInfo> GetVerifiedPresets()
        {
            return VerifiedPresets;
        }

        public static string ResolveFontFamilyName(string requested)
        {
            return ResolveWithFallback(requested, "Segoe UI", "Arial");
        }

        public static FontWeight ParseFontWeight(string name)
        {
            if (string.Equals(name, "Normal", StringComparison.OrdinalIgnoreCase)) return FontWeights.Normal;
            if (string.Equals(name, "Medium", StringComparison.OrdinalIgnoreCase)) return FontWeights.Medium;
            if (string.Equals(name, "Bold", StringComparison.OrdinalIgnoreCase)) return FontWeights.Bold;
            return FontWeights.SemiBold;
        }

        public static Typeface GetTypeface(string family, FontWeight weight, FontStyle style)
        {
            string resolved = ResolveFontFamilyName(family);
            string key = resolved + "|" + weight.ToOpenTypeWeight() + "|" + (style == FontStyles.Italic ? "I" : "N");
            lock (CacheLock)
            {
                Typeface tf;
                if (TypefaceCache.TryGetValue(key, out tf))
                    return tf;
                tf = new Typeface(new FontFamily(resolved), style, weight, FontStretches.Normal, new FontFamily("Segoe UI, Arial"));
                if (TypefaceCache.Count > 64) TypefaceCache.Clear();
                TypefaceCache[key] = tf;
                return tf;
            }
        }

        public static Typeface GetTypeface(LyricTypographyOptions opt, FontWeight? weightOverride = null)
        {
            string fam = opt != null ? opt.FontFamily : "Segoe UI";
            FontWeight w = weightOverride.HasValue ? weightOverride.Value : ParseFontWeight(opt != null ? opt.FontWeight : "SemiBold");
            return GetTypeface(fam, w, FontStyles.Normal);
        }

        // Quantizes alpha to multiples of 3 (~85 discrete frozen brushes max per color) so render loops
        // NEVER invoke dc.PushOpacity and stay allocation-free after warmup.
        public static SolidColorBrush GetFrozenBrush(Color baseColor, double opacity)
        {
            double clamped = opacity <= 0 ? 0 : (opacity >= 1.0 ? 1.0 : opacity);
            int a = (int)Math.Round(clamped * baseColor.A);
            if (a <= 0) a = 0;
            else if (a >= 255) a = 255;
            else a = Math.Min(255, ((a + 1) / 3) * 3);

            uint key = ((uint)a << 24) | ((uint)baseColor.R << 16) | ((uint)baseColor.G << 8) | baseColor.B;
            lock (CacheLock)
            {
                SolidColorBrush b;
                if (FrozenBrushCache.TryGetValue(key, out b))
                    return b;
                if (FrozenBrushCache.Count > 2048) FrozenBrushCache.Clear();
                b = new SolidColorBrush(Color.FromArgb((byte)a, baseColor.R, baseColor.G, baseColor.B));
                b.Freeze();
                FrozenBrushCache[key] = b;
                return b;
            }
        }

        // Smooth feathered radial halo brush (zero hard oval edges), frozen & cached by quantized alpha+RGB.
        public static RadialGradientBrush GetRadialGlowBrush(Color baseColor, double centerOpacity)
        {
            double clamped = centerOpacity <= 0 ? 0 : (centerOpacity >= 1.0 ? 1.0 : centerOpacity);
            int a = (int)Math.Round(clamped * baseColor.A);
            if (a <= 0) a = 0;
            else if (a >= 255) a = 255;
            else a = Math.Min(255, ((a + 1) / 3) * 3);

            uint key = ((uint)a << 24) | ((uint)baseColor.R << 16) | ((uint)baseColor.G << 8) | baseColor.B;
            lock (CacheLock)
            {
                RadialGradientBrush rgb;
                if (FrozenRadialGlowCache.TryGetValue(key, out rgb))
                    return rgb;
                if (FrozenRadialGlowCache.Count > 512) FrozenRadialGlowCache.Clear();
                rgb = new RadialGradientBrush
                {
                    Center = new Point(0.5, 0.5),
                    GradientOrigin = new Point(0.5, 0.5),
                    RadiusX = 0.5,
                    RadiusY = 0.5
                };
                rgb.GradientStops.Add(new GradientStop(Color.FromArgb((byte)a, baseColor.R, baseColor.G, baseColor.B), 0.0));
                rgb.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(a * 0.42), baseColor.R, baseColor.G, baseColor.B), 0.48));
                rgb.GradientStops.Add(new GradientStop(Color.FromArgb(0, baseColor.R, baseColor.G, baseColor.B), 1.0));
                rgb.Freeze();
                FrozenRadialGlowCache[key] = rgb;
                return rgb;
            }
        }

        public static Pen GetFrozenPen(Color baseColor, double opacity, double thickness)
        {
            var brush = GetFrozenBrush(baseColor, opacity);
            int thickQ = Math.Max(1, (int)Math.Round(thickness * 10.0));
            uint colKey = ((uint)brush.Color.A << 24) | ((uint)baseColor.R << 16) | ((uint)baseColor.G << 8) | baseColor.B;
            ulong key = ((ulong)colKey << 20) | (uint)(thickQ & 0xFFFFF);
            lock (CacheLock)
            {
                Pen p;
                if (FrozenPenCache.TryGetValue(key, out p))
                    return p;
                if (FrozenPenCache.Count > 512) FrozenPenCache.Clear();
                p = new Pen(brush, thickQ / 10.0);
                p.StartLineCap = PenLineCap.Round;
                p.EndLineCap = PenLineCap.Round;
                p.Freeze();
                FrozenPenCache[key] = p;
                return p;
            }
        }

        // Safe Turkish & Unicode grapheme cluster splitter (keeps combining diacritics & surrogate pairs intact).
        public static string[] SplitGraphemes(string text)
        {
            if (string.IsNullOrEmpty(text)) return new string[0];
            var en = StringInfo.GetTextElementEnumerator(text);
            var list = new List<string>(text.Length);
            while (en.MoveNext())
                list.Add(en.GetTextElement());
            return list.ToArray();
        }

        public static int GraphemeLength(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return new StringInfo(text).LengthInTextElements;
        }

        public static void ResetStats()
        {
            lock (CacheLock)
            {
                CacheHits = 0;
                CacheMisses = 0;
            }
        }

        public static void ClearGlyphCache()
        {
            lock (CacheLock)
            {
                GlyphCache.Clear();
                GlyphLru.Clear();
            }
        }

        // Bounded LRU FormattedText creation with automatic safe width shrinking for ultra-long Turkish words.
        public static FormattedText GetOrCreateFormattedText(
            string text,
            Typeface typeface,
            double fontSize,
            SolidColorBrush brush,
            double maxWidth,
            TextAlignment alignment,
            double dpi,
            double lineHeightMult = 0)
        {
            if (text == null) text = "";
            double safeSize = Math.Max(9.0, Math.Round(fontSize * 2.0) * 0.5);
            double safeMaxW = Math.Max(40.0, Math.Round(maxWidth));
            double safeDpi = Math.Max(0.75, Math.Round(dpi * 100.0) / 100.0);
            uint brushKey = brush != null ? (((uint)brush.Color.A << 24) | ((uint)brush.Color.R << 16) | ((uint)brush.Color.G << 8) | brush.Color.B) : 0xFFFFFFFF;
            int lhKey = lineHeightMult > 0 ? (int)Math.Round(lineHeightMult * 100.0) : 0;

            string key = string.Concat(
                text, "\u001F",
                typeface.FontFamily.Source, "\u001F",
                typeface.Weight.ToOpenTypeWeight().ToString(CultureInfo.InvariantCulture), "|",
                safeSize.ToString("F1", CultureInfo.InvariantCulture), "|",
                safeMaxW.ToString("F0", CultureInfo.InvariantCulture), "|",
                ((int)alignment).ToString(CultureInfo.InvariantCulture), "|",
                safeDpi.ToString("F2", CultureInfo.InvariantCulture), "|",
                brushKey.ToString("X8", CultureInfo.InvariantCulture), "|",
                lhKey.ToString(CultureInfo.InvariantCulture));

            lock (CacheLock)
            {
                CacheNode existing;
                if (GlyphCache.TryGetValue(key, out existing))
                {
                    CacheHits++;
                    GlyphLru.Remove(existing.LruNode);
                    GlyphLru.AddLast(existing.LruNode);
                    return existing.Formatted;
                }
                CacheMisses++;
            }

            var br = brush ?? Brushes.White;
            if (!br.IsFrozen && br.CanFreeze) br = (SolidColorBrush)br.GetAsFrozen();

            double fitSize = safeSize;
            var ft = BuildFormattedText(text, typeface, fitSize, br, safeMaxW, alignment, safeDpi, lineHeightMult);
            if (ft.Width > safeMaxW && ft.Width > 1.0)
            {
                fitSize = Math.Max(11.0, fitSize * (safeMaxW / ft.Width) * 0.96);
                ft = BuildFormattedText(text, typeface, fitSize, br, safeMaxW, alignment, safeDpi, lineHeightMult);
            }

            lock (CacheLock)
            {
                if (!GlyphCache.ContainsKey(key))
                {
                    if (GlyphCache.Count >= MaxGlyphCacheEntries && GlyphLru.First != null)
                    {
                        string oldest = GlyphLru.First.Value;
                        GlyphLru.RemoveFirst();
                        GlyphCache.Remove(oldest);
                    }
                    var node = new LinkedListNode<string>(key);
                    GlyphLru.AddLast(node);
                    GlyphCache[key] = new CacheNode { Formatted = ft, LruNode = node };
                }
            }
            return ft;
        }

        public static FormattedText BuildMutableFormattedText(
            string text,
            Typeface typeface,
            double fontSize,
            Brush defaultBrush,
            double maxWidth,
            TextAlignment alignment,
            double dpi,
            double lineHeightMult = 0)
        {
            double fitSize = Math.Max(9.0, fontSize);
            double safeMaxW = Math.Max(40.0, maxWidth);
            var ft = BuildFormattedText(text ?? "", typeface, fitSize, defaultBrush, safeMaxW, alignment, dpi, lineHeightMult);
            if (ft.Width > safeMaxW && ft.Width > 1.0)
            {
                fitSize = Math.Max(11.0, fitSize * (safeMaxW / ft.Width) * 0.96);
                ft = BuildFormattedText(text ?? "", typeface, fitSize, defaultBrush, safeMaxW, alignment, dpi, lineHeightMult);
            }
            return ft;
        }

        static FormattedText BuildFormattedText(
            string text,
            Typeface typeface,
            double fontSize,
            Brush brush,
            double maxW,
            TextAlignment alignment,
            double dpi,
            double lineHeightMult)
        {
            var ft = new FormattedText(
                text,
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                typeface,
                fontSize,
                brush,
                dpi);
            ft.Trimming = TextTrimming.None;
            ft.MaxTextWidth = maxW;
            ft.TextAlignment = alignment;
            if (lineHeightMult > 0)
                ft.LineHeight = fontSize * lineHeightMult;
            return ft;
        }

        public static string ApplyLetterSpacing(string text, double letterSpacing)
        {
            if (string.IsNullOrEmpty(text) || letterSpacing <= 0.5) return text;
            // Subtle readable expanded tracking when user drags letter spacing significantly high
            if (letterSpacing >= 3.0)
            {
                var graphemes = SplitGraphemes(text);
                if (graphemes.Length <= 24)
                    return string.Join("\u200A", graphemes);
            }
            return text;
        }

        public static double ComputeResponsiveBaseSize(double width, double height, LyricTypographyOptions opt, double nominalScale = 1.0)
        {
            double minDim = Math.Min(width, height * 1.45);
            double autoBase = Math.Max(18.0, Math.Min(72.0, minDim * 0.056));
            double userFactor = opt != null ? Math.Max(0.60, Math.Min(1.90, opt.BaseFontSize / 30.0)) : 1.0;
            return Math.Max(14.0, Math.Min(108.0, autoBase * userFactor * nominalScale));
        }

        public static TextAlignment ParseAlignment(LyricTypographyOptions opt)
        {
            if (opt == null) return TextAlignment.Center;
            if (string.Equals(opt.Alignment, "Left", StringComparison.OrdinalIgnoreCase)) return TextAlignment.Left;
            if (string.Equals(opt.Alignment, "Right", StringComparison.OrdinalIgnoreCase)) return TextAlignment.Right;
            return TextAlignment.Center;
        }
    }
}
