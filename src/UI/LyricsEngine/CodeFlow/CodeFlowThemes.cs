using System;
using System.Collections.Generic;
using System.Windows.Media;
using Ahenk.Services.Lighting;

namespace Ahenk.UI.LyricsEngine.CodeFlow
{
    internal sealed class CodeFlowThemePalette
    {
        public string ThemeName { get; set; }
        public Color Background { get; set; }
        public Color EditorSurface { get; set; }
        public Color ChromeSurface { get; set; }
        public Color ActiveLine { get; set; }
        public Color Selection { get; set; }
        public Color BorderAccent { get; set; }
        public Color IndentGuide { get; set; }
        public Color LineNumber { get; set; }
        public Color LineNumberActive { get; set; }
        public Color Keyword { get; set; }
        public Color Function { get; set; }
        public Color Object { get; set; }
        public Color Property { get; set; }
        public Color String { get; set; }
        public Color Number { get; set; }
        public Color Comment { get; set; }
        public Color Operator { get; set; }
        public Color Bracket { get; set; }
        public Color Cursor { get; set; }
        public Color Diagnostic { get; set; }
        public Color PrimaryText { get; set; }
        public Color GhostText { get; set; }
        public Color WidgetSurface { get; set; }
        public double GlowMultiplier { get; set; }
        public int Signature { get; set; }

        public Color ColorForToken(CodeFlowTokenType t)
        {
            switch (t)
            {
                case CodeFlowTokenType.Keyword: return Keyword;
                case CodeFlowTokenType.Function:
                case CodeFlowTokenType.Method: return Function;
                case CodeFlowTokenType.Object: return Object;
                case CodeFlowTokenType.Identifier:
                case CodeFlowTokenType.Parameter: return PrimaryText;
                case CodeFlowTokenType.Property: return Property;
                case CodeFlowTokenType.String: return String;
                case CodeFlowTokenType.Number: return Number;
                case CodeFlowTokenType.Comment: return Comment;
                case CodeFlowTokenType.Operator: return Operator;
                case CodeFlowTokenType.Bracket: return Bracket;
                case CodeFlowTokenType.GhostText: return GhostText;
                case CodeFlowTokenType.Diagnostic: return Diagnostic;
                case CodeFlowTokenType.Punctuation: return Operator;
                default: return PrimaryText;
            }
        }
    }

    internal static class CodeFlowThemes
    {
        static readonly object BrushLock = new object();
        static readonly Dictionary<uint, SolidColorBrush> FrozenBrushCache = new Dictionary<uint, SolidColorBrush>();
        static readonly Dictionary<uint, Pen> FrozenPenCache = new Dictionary<uint, Pen>();
        const int MaxCacheEntries = 512;

        public static SolidColorBrush GetBrush(Color c, double opacity)
        {
            byte a = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(c.A * Math.Max(0.0, Math.Min(1.0, opacity)))));
            uint key = ((uint)a << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
            lock (BrushLock)
            {
                SolidColorBrush b;
                if (FrozenBrushCache.TryGetValue(key, out b)) return b;
                if (FrozenBrushCache.Count >= MaxCacheEntries) FrozenBrushCache.Clear();
                b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
                b.Freeze();
                FrozenBrushCache[key] = b;
                return b;
            }
        }

        public static Pen GetPen(Color c, double opacity, double thickness)
        {
            byte a = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(c.A * Math.Max(0.0, Math.Min(1.0, opacity)))));
            uint tq = (uint)Math.Max(1, Math.Min(63, (int)Math.Round(thickness * 10.0)));
            uint key = (tq << 26) ^ (((uint)a << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B);
            lock (BrushLock)
            {
                Pen p;
                if (FrozenPenCache.TryGetValue(key, out p)) return p;
                if (FrozenPenCache.Count >= MaxCacheEntries) FrozenPenCache.Clear();
                var b = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B));
                b.Freeze();
                p = new Pen(b, thickness);
                p.Freeze();
                FrozenPenCache[key] = p;
                return p;
            }
        }

        public static Color ResolveCursorColor(string cursorTheme, CodeFlowThemePalette palette, Color userHighlightColor)
        {
            if (string.Equals(cursorTheme, "AlbumAdaptive", StringComparison.OrdinalIgnoreCase))
            {
                if (palette != null)
                    return palette.BorderAccent.A > 0 ? palette.BorderAccent : palette.Cursor;
                return Color.FromRgb(0xFF, 0x3B, 0x7F);
            }
            if (string.Equals(cursorTheme, "Cyan", StringComparison.OrdinalIgnoreCase))
                return Color.FromRgb(0x38, 0xF2, 0xFF);
            if (string.Equals(cursorTheme, "White", StringComparison.OrdinalIgnoreCase))
                return Color.FromRgb(0xFF, 0xFF, 0xFF);
            if (string.Equals(cursorTheme, "Amber", StringComparison.OrdinalIgnoreCase))
                return Color.FromRgb(0xFF, 0xB3, 0x47);
            if (string.Equals(cursorTheme, "Custom", StringComparison.OrdinalIgnoreCase))
                return userHighlightColor.A > 0 ? Color.FromRgb(userHighlightColor.R, userHighlightColor.G, userHighlightColor.B) : Color.FromRgb(0xFF, 0x3B, 0x7F);
            return Color.FromRgb(0xFF, 0x3B, 0x7F);
        }

        public static CodeFlowThemePalette Resolve(string themeName, Color albumPrimary, Color albumSecondary, Color albumAccent, bool highContrast, bool reducedGlow)
        {
            return Resolve(themeName, albumPrimary, albumSecondary, albumAccent, highContrast, reducedGlow, "RosePink", Color.FromRgb(0xFF, 0x3B, 0x7F));
        }

        public static CodeFlowThemePalette Resolve(string themeName, Color albumPrimary, Color albumSecondary, Color albumAccent, bool highContrast, bool reducedGlow, string cursorTheme, Color userHighlightColor)
        {
            CodeFlowThemePalette p;
            if (themeName == "Obsidian")
                p = CreateObsidian();
            else if (themeName == "NeonCircuit")
                p = CreateNeonCircuit();
            else if (themeName == "CherryByte")
                p = CreateCherryByte();
            else if (themeName == "Nordic")
                p = CreateNordic();
            else if (themeName == "AlbumAdaptive")
                p = CreateAlbumAdaptive(albumPrimary, albumSecondary, albumAccent);
            else
                p = CreateMidnight();

            p.Cursor = ResolveCursorColor(cursorTheme, p, userHighlightColor);

            if (highContrast)
            {
                p.Background = Color.FromRgb(5, 6, 10);
                p.EditorSurface = Color.FromRgb(8, 10, 16);
                p.PrimaryText = Color.FromRgb(255, 255, 255);
                p.Comment = EnsureContrast(Color.FromRgb(170, 182, 206), p.EditorSurface, 4.8);
                p.Keyword = EnsureContrast(p.Keyword, p.EditorSurface, 5.2);
                p.Function = EnsureContrast(p.Function, p.EditorSurface, 5.2);
                p.Object = EnsureContrast(p.Object, p.EditorSurface, 5.2);
                p.Property = EnsureContrast(p.Property, p.EditorSurface, 5.2);
                p.String = EnsureContrast(p.String, p.EditorSurface, 5.2);
                p.Number = EnsureContrast(p.Number, p.EditorSurface, 5.2);
                p.Cursor = EnsureContrast(p.Cursor, p.EditorSurface, 4.8);
            }
            if (reducedGlow)
                p.GlowMultiplier *= 0.35;

            p.Signature = ComputeSig(p);
            return p;
        }

        static CodeFlowThemePalette CreateMidnight()
        {
            return new CodeFlowThemePalette
            {
                ThemeName = "Midnight",
                Background = Color.FromRgb(9, 11, 18),
                EditorSurface = Color.FromRgb(16, 19, 29),
                ChromeSurface = Color.FromRgb(12, 15, 24),
                ActiveLine = Color.FromRgb(25, 30, 44),
                Selection = Color.FromRgb(44, 58, 96),
                BorderAccent = Color.FromRgb(100, 228, 208),
                IndentGuide = Color.FromRgb(42, 49, 72),
                LineNumber = Color.FromRgb(78, 89, 114),
                LineNumberActive = Color.FromRgb(170, 186, 222),
                Keyword = Color.FromRgb(199, 146, 234),
                Function = Color.FromRgb(130, 170, 255),
                Object = Color.FromRgb(100, 228, 208),
                Property = Color.FromRgb(137, 221, 255),
                String = Color.FromRgb(247, 199, 124),
                Number = Color.FromRgb(247, 140, 108),
                Comment = Color.FromRgb(115, 125, 147),
                Operator = Color.FromRgb(178, 189, 213),
                Bracket = Color.FromRgb(255, 213, 128),
                Cursor = Color.FromRgb(255, 65, 108),
                Diagnostic = Color.FromRgb(255, 83, 112),
                PrimaryText = Color.FromRgb(237, 242, 255),
                GhostText = Color.FromRgb(112, 126, 156),
                WidgetSurface = Color.FromRgb(20, 24, 38),
                GlowMultiplier = 1.0
            };
        }

        static CodeFlowThemePalette CreateObsidian()
        {
            return new CodeFlowThemePalette
            {
                ThemeName = "Obsidian",
                Background = Color.FromRgb(6, 6, 8),
                EditorSurface = Color.FromRgb(11, 11, 14),
                ChromeSurface = Color.FromRgb(9, 9, 12),
                ActiveLine = Color.FromRgb(22, 22, 27),
                Selection = Color.FromRgb(56, 48, 34),
                BorderAccent = Color.FromRgb(245, 190, 108),
                IndentGuide = Color.FromRgb(38, 38, 46),
                LineNumber = Color.FromRgb(82, 82, 94),
                LineNumberActive = Color.FromRgb(220, 212, 196),
                Keyword = Color.FromRgb(245, 190, 108),
                Function = Color.FromRgb(240, 240, 245),
                Object = Color.FromRgb(250, 212, 146),
                Property = Color.FromRgb(198, 206, 220),
                String = Color.FromRgb(255, 168, 92),
                Number = Color.FromRgb(230, 152, 112),
                Comment = Color.FromRgb(108, 108, 120),
                Operator = Color.FromRgb(175, 178, 188),
                Bracket = Color.FromRgb(245, 190, 108),
                Cursor = Color.FromRgb(245, 190, 108),
                Diagnostic = Color.FromRgb(248, 113, 113),
                PrimaryText = Color.FromRgb(245, 245, 247),
                GhostText = Color.FromRgb(110, 110, 124),
                WidgetSurface = Color.FromRgb(17, 17, 22),
                GlowMultiplier = 0.55
            };
        }

        static CodeFlowThemePalette CreateNeonCircuit()
        {
            return new CodeFlowThemePalette
            {
                ThemeName = "NeonCircuit",
                Background = Color.FromRgb(7, 8, 18),
                EditorSurface = Color.FromRgb(12, 14, 28),
                ChromeSurface = Color.FromRgb(9, 11, 22),
                ActiveLine = Color.FromRgb(22, 26, 48),
                Selection = Color.FromRgb(42, 74, 112),
                BorderAccent = Color.FromRgb(56, 242, 255),
                IndentGuide = Color.FromRgb(38, 46, 78),
                LineNumber = Color.FromRgb(78, 98, 140),
                LineNumberActive = Color.FromRgb(56, 242, 255),
                Keyword = Color.FromRgb(210, 120, 255),
                Function = Color.FromRgb(56, 242, 255),
                Object = Color.FromRgb(94, 255, 210),
                Property = Color.FromRgb(140, 200, 255),
                String = Color.FromRgb(255, 210, 110),
                Number = Color.FromRgb(255, 128, 175),
                Comment = Color.FromRgb(106, 124, 166),
                Operator = Color.FromRgb(186, 214, 245),
                Bracket = Color.FromRgb(255, 232, 120),
                Cursor = Color.FromRgb(56, 242, 255),
                Diagnostic = Color.FromRgb(255, 72, 130),
                PrimaryText = Color.FromRgb(236, 248, 255),
                GhostText = Color.FromRgb(98, 122, 168),
                WidgetSurface = Color.FromRgb(16, 20, 38),
                GlowMultiplier = 1.25
            };
        }

        static CodeFlowThemePalette CreateCherryByte()
        {
            return new CodeFlowThemePalette
            {
                ThemeName = "CherryByte",
                Background = Color.FromRgb(18, 9, 14),
                EditorSurface = Color.FromRgb(26, 13, 20),
                ChromeSurface = Color.FromRgb(21, 10, 16),
                ActiveLine = Color.FromRgb(42, 20, 31),
                Selection = Color.FromRgb(86, 34, 54),
                BorderAccent = Color.FromRgb(255, 92, 138),
                IndentGuide = Color.FromRgb(64, 34, 48),
                LineNumber = Color.FromRgb(126, 84, 102),
                LineNumberActive = Color.FromRgb(255, 176, 198),
                Keyword = Color.FromRgb(255, 134, 172),
                Function = Color.FromRgb(255, 198, 140),
                Object = Color.FromRgb(255, 224, 178),
                Property = Color.FromRgb(244, 172, 212),
                String = Color.FromRgb(255, 214, 165),
                Number = Color.FromRgb(255, 145, 128),
                Comment = Color.FromRgb(152, 114, 130),
                Operator = Color.FromRgb(228, 192, 205),
                Bracket = Color.FromRgb(255, 205, 135),
                Cursor = Color.FromRgb(255, 65, 108),
                Diagnostic = Color.FromRgb(255, 107, 107),
                PrimaryText = Color.FromRgb(255, 240, 245),
                GhostText = Color.FromRgb(146, 106, 124),
                WidgetSurface = Color.FromRgb(34, 17, 26),
                GlowMultiplier = 1.05
            };
        }

        static CodeFlowThemePalette CreateNordic()
        {
            return new CodeFlowThemePalette
            {
                ThemeName = "Nordic",
                Background = Color.FromRgb(18, 22, 29),
                EditorSurface = Color.FromRgb(24, 29, 38),
                ChromeSurface = Color.FromRgb(20, 25, 33),
                ActiveLine = Color.FromRgb(34, 41, 54),
                Selection = Color.FromRgb(54, 72, 92),
                BorderAccent = Color.FromRgb(136, 192, 208),
                IndentGuide = Color.FromRgb(54, 62, 78),
                LineNumber = Color.FromRgb(94, 108, 128),
                LineNumberActive = Color.FromRgb(216, 222, 233),
                Keyword = Color.FromRgb(180, 142, 173),
                Function = Color.FromRgb(136, 192, 208),
                Object = Color.FromRgb(143, 188, 187),
                Property = Color.FromRgb(129, 161, 193),
                String = Color.FromRgb(235, 203, 139),
                Number = Color.FromRgb(208, 135, 112),
                Comment = Color.FromRgb(124, 138, 158),
                Operator = Color.FromRgb(192, 204, 220),
                Bracket = Color.FromRgb(235, 203, 139),
                Cursor = Color.FromRgb(136, 192, 208),
                Diagnostic = Color.FromRgb(191, 97, 106),
                PrimaryText = Color.FromRgb(236, 239, 244),
                GhostText = Color.FromRgb(120, 134, 154),
                WidgetSurface = Color.FromRgb(30, 36, 48),
                GlowMultiplier = 0.72
            };
        }

        static CodeFlowThemePalette CreateAlbumAdaptive(Color pri, Color sec, Color acc)
        {
            var baseP = CreateMidnight();
            baseP.ThemeName = "AlbumAdaptive";
            Oklab pLab = ColorScience.ToOklab(pri);
            Oklab sLab = ColorScience.ToOklab(sec);
            Oklab aLab = ColorScience.ToOklab(acc);

            double pChroma = Math.Sqrt(pLab.A * pLab.A + pLab.B * pLab.B);
            double sChroma = Math.Sqrt(sLab.A * sLab.A + sLab.B * sLab.B);
            double aChroma = Math.Sqrt(aLab.A * aLab.A + aLab.B * aLab.B);
            double maxChroma = Math.Max(pChroma, Math.Max(sChroma, aChroma));
            bool isMonochrome = maxChroma < 0.025;
            bool isVeryBright = pLab.L > 0.80 || sLab.L > 0.80;

            Color srcPri = pri;
            Color srcSec = sec;
            Color srcAcc = acc;
            if (isMonochrome)
            {
                srcPri = Color.FromRgb(0x5E, 0xEA, 0xD4); // Vibrant teal fallback
                srcSec = Color.FromRgb(0x82, 0xAA, 0xFF); // Crisp sky blue
                srcAcc = Color.FromRgb(0xFF, 0x3B, 0x7F); // Vibrant rose pink fallback
                pLab = ColorScience.ToOklab(srcPri);
                sLab = ColorScience.ToOklab(srcSec);
            }

            // Clamp surface tinting strictly to dark, comfortable luminance range (L=0.10..0.16)
            double tintScale = isMonochrome ? 0.06 : (isVeryBright ? 0.08 : 0.13);
            double clampedPA = Math.Max(-0.08, Math.Min(0.08, pLab.A));
            double clampedPB = Math.Max(-0.08, Math.Min(0.08, pLab.B));
            double clampedSA = Math.Max(-0.08, Math.Min(0.08, sLab.A));
            double clampedSB = Math.Max(-0.08, Math.Min(0.08, sLab.B));

            baseP.Background = ColorScience.FromOklab(new Oklab { L = 0.10, A = clampedPA * tintScale * 0.85, B = clampedPB * tintScale * 0.85 });
            baseP.ChromeSurface = ColorScience.FromOklab(new Oklab { L = 0.12, A = clampedPA * tintScale * 0.90, B = clampedPB * tintScale * 0.90 });
            baseP.EditorSurface = ColorScience.FromOklab(new Oklab { L = 0.14, A = clampedPA * tintScale, B = clampedPB * tintScale });
            baseP.WidgetSurface = ColorScience.FromOklab(new Oklab { L = 0.165, A = clampedPA * tintScale * 1.1, B = clampedPB * tintScale * 1.1 });
            baseP.ActiveLine = ColorScience.FromOklab(new Oklab { L = 0.20, A = clampedSA * (tintScale * 1.25), B = clampedSB * (tintScale * 1.25) });

            double satBoost = isVeryBright ? 1.24 : 1.14;
            Color normPri = EnsureContrast(ColorScience.AdjustColor(srcPri, isVeryBright ? 0.92 : 1.12, satBoost, 0), baseP.EditorSurface, 4.8);
            Color normSec = EnsureContrast(ColorScience.AdjustColor(srcSec, isVeryBright ? 0.94 : 1.16, satBoost, 0), baseP.EditorSurface, 4.8);
            Color normAcc = EnsureContrast(ColorScience.AdjustColor(srcAcc, isVeryBright ? 0.94 : 1.15, isVeryBright ? 1.22 : 1.08, 0), baseP.EditorSurface, 4.8);
            Color harm = EnsureContrast(ColorScience.AdjustColor(srcPri, isVeryBright ? 0.96 : 1.18, satBoost, 0.38), baseP.EditorSurface, 4.8);
            Color stringCol = EnsureContrast(ColorScience.AdjustColor(srcAcc, isVeryBright ? 0.95 : 1.12, 0.95, 0.18), baseP.EditorSurface, 4.8);

            // Guarantee distinct syntax role colors even on monochromatic or near-hue covers
            if (isMonochrome || ColorDist(normPri, normSec) < 42.0)
                normSec = EnsureContrast(Color.FromRgb(130, 178, 255), baseP.EditorSurface, 4.8);
            if (isMonochrome || ColorDist(normPri, harm) < 42.0)
                harm = EnsureContrast(Color.FromRgb(206, 152, 242), baseP.EditorSurface, 4.8);
            if (isMonochrome || ColorDist(stringCol, normPri) < 42.0)
                stringCol = EnsureContrast(Color.FromRgb(249, 202, 128), baseP.EditorSurface, 4.8);

            baseP.Object = normPri;
            baseP.Function = normSec;
            baseP.Keyword = harm;
            baseP.Property = EnsureContrast(ColorScience.LerpOklab(normPri, Color.FromRgb(152, 224, 255), 0.45), baseP.EditorSurface, 4.8);
            baseP.String = stringCol;
            baseP.Number = EnsureContrast(Color.FromRgb(250, 148, 122), baseP.EditorSurface, 4.8);
            baseP.Comment = EnsureContrast(Color.FromRgb(132, 146, 172), baseP.EditorSurface, 4.8);
            baseP.PrimaryText = EnsureContrast(Color.FromRgb(242, 245, 255), baseP.EditorSurface, 10.0);
            baseP.Operator = EnsureContrast(Color.FromRgb(190, 202, 224), baseP.EditorSurface, 5.2);
            baseP.BorderAccent = normPri;
            baseP.Cursor = isMonochrome ? Color.FromRgb(0xFF, 0x3B, 0x7F) : normAcc;
            baseP.Bracket = EnsureContrast(ColorScience.LerpOklab(normSec, Color.FromRgb(255, 224, 150), 0.45), baseP.EditorSurface, 4.8);
            baseP.LineNumber = EnsureContrast(Color.FromRgb(118, 130, 154), baseP.EditorSurface, 3.2);
            baseP.LineNumberActive = EnsureContrast(normPri, baseP.EditorSurface, 5.2);
            baseP.GlowMultiplier = 1.05;
            return baseP;
        }

        static double ColorDist(Color a, Color b)
        {
            double dr = a.R - b.R;
            double dg = a.G - b.G;
            double db = a.B - b.B;
            return Math.Sqrt(dr * dr + dg * dg + db * db);
        }

        public static Color EnsureContrast(Color fg, Color bg, double minRatio)
        {
            if (ContrastRatio(fg, bg) >= minRatio) return fg;
            Oklab lab = ColorScience.ToOklab(fg);
            for (int i = 0; i < 12; i++)
            {
                lab = new Oklab { L = Math.Min(0.96, lab.L + 0.055), A = lab.A * 0.96, B = lab.B * 0.96 };
                Color cand = ColorScience.FromOklab(lab);
                if (ContrastRatio(cand, bg) >= minRatio) return cand;
            }
            return Color.FromRgb(237, 242, 255);
        }

        static double ContrastRatio(Color a, Color b)
        {
            double l1 = RelativeLum(a);
            double l2 = RelativeLum(b);
            double hi = Math.Max(l1, l2);
            double lo = Math.Min(l1, l2);
            return (hi + 0.05) / (lo + 0.05);
        }

        static double RelativeLum(Color c)
        {
            return 0.2126 * Lin(c.R / 255.0) + 0.7152 * Lin(c.G / 255.0) + 0.0722 * Lin(c.B / 255.0);
        }

        static double Lin(double v)
        {
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        static int ComputeSig(CodeFlowThemePalette p)
        {
            unchecked
            {
                int h = p.ThemeName != null ? p.ThemeName.GetHashCode() : 0;
                h = (h * 397) ^ p.Background.GetHashCode();
                h = (h * 397) ^ p.Object.GetHashCode();
                h = (h * 397) ^ p.Function.GetHashCode();
                h = (h * 397) ^ p.Cursor.GetHashCode();
                h = (h * 397) ^ p.PrimaryText.GetHashCode();
                return h;
            }
        }
    }
}
