using System;
using System.Globalization;
using System.Windows.Media;
using Ahenk.Domain;

namespace Ahenk.Services.Lighting
{
    internal struct Oklab
    {
        public double L;
        public double A;
        public double B;
    }

    internal static class ColorScience
    {
        static readonly double[] SrgbByteToLinLut = BuildSrgbToLinLut();
        static readonly byte[] LinToSrgbByteLut = BuildLinToSrgbLut();

        static double[] BuildSrgbToLinLut()
        {
            var lut = new double[256];
            for (int i = 0; i < 256; i++)
                lut[i] = SrgbToLinear(i / 255.0);
            return lut;
        }

        static byte[] BuildLinToSrgbLut()
        {
            var lut = new byte[1025];
            for (int i = 0; i <= 1024; i++)
                lut[i] = ClampByte(LinearToSrgb(i / 1024.0) * 255.0);
            return lut;
        }

        public static double SrgbByteToLinear(byte b)
        {
            return SrgbByteToLinLut[b];
        }

        public static byte LinearToSrgbByte(double lin)
        {
            if (double.IsNaN(lin) || lin <= 0) return 0;
            if (lin >= 1.0) return 255;
            return LinToSrgbByteLut[(int)(lin * 1024.0 + 0.5)];
        }

        public static void RgbToHsv(Color c, out double h, out double s, out double v)
        {
            double r = c.R / 255.0;
            double g = c.G / 255.0;
            double b = c.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;

            v = max;
            s = max <= 1e-6 ? 0.0 : delta / max;
            if (delta <= 1e-6)
            {
                h = 0.0;
                return;
            }
            if (max == r) h = 60.0 * (((g - b) / delta) % 6.0);
            else if (max == g) h = 60.0 * (((b - r) / delta) + 2.0);
            else h = 60.0 * (((r - g) / delta) + 4.0);
            if (h < 0) h += 360.0;
        }

        public static Color HsvToRgb(double h, double s, double v)
        {
            double hue = double.IsNaN(h) ? 0.0 : ((h % 360.0) + 360.0) % 360.0;
            double sat = Clamp01(s);
            double val = Clamp01(v);

            double c = val * sat;
            double x = c * (1.0 - Math.Abs(((hue / 60.0) % 2.0) - 1.0));
            double m = val - c;
            double rp, gp, bp;

            if (hue < 60) { rp = c; gp = x; bp = 0; }
            else if (hue < 120) { rp = x; gp = c; bp = 0; }
            else if (hue < 180) { rp = 0; gp = c; bp = x; }
            else if (hue < 240) { rp = 0; gp = x; bp = c; }
            else if (hue < 300) { rp = x; gp = 0; bp = c; }
            else { rp = c; gp = 0; bp = x; }

            return Color.FromRgb(
                ClampByte((rp + m) * 255.0),
                ClampByte((gp + m) * 255.0),
                ClampByte((bp + m) * 255.0));
        }
        public static Oklab ToOklab(Color c)
        {
            double r = SrgbToLinear(c.R / 255.0);
            double g = SrgbToLinear(c.G / 255.0);
            double b = SrgbToLinear(c.B / 255.0);

            double l = 0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b;
            double m = 0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b;
            double s = 0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b;

            double l_ = Cbrt(l);
            double m_ = Cbrt(m);
            double s_ = Cbrt(s);

            return new Oklab
            {
                L = 0.2104542553 * l_ + 0.7936177850 * m_ - 0.0040720468 * s_,
                A = 1.9779984951 * l_ - 2.4285922050 * m_ + 0.4505937099 * s_,
                B = 0.0259040371 * l_ + 0.7827717662 * m_ - 0.8086757660 * s_
            };
        }

        public static Color FromOklab(Oklab lab)
        {
            double l = ClampZero(lab.L);
            double a = Sanitize(lab.A, 0);
            double b = Sanitize(lab.B, 0);

            double l_ = l + 0.3963377774 * a + 0.2158037573 * b;
            double m_ = l - 0.1055613458 * a - 0.0638541728 * b;
            double s_ = l - 0.0894841775 * a - 1.2914855480 * b;

            double ll = l_ * l_ * l_;
            double mm = m_ * m_ * m_;
            double ss = s_ * s_ * s_;

            double rLin = +4.0767416621 * ll - 3.3077115913 * mm + 0.2309699292 * ss;
            double gLin = -1.2684380046 * ll + 2.6097574011 * mm - 0.3413193965 * ss;
            double bLin = -0.0041960863 * ll - 0.7034186147 * mm + 1.7076147010 * ss;

            return Color.FromRgb(
                ClampByte(LinearToSrgb(Clamp01(rLin)) * 255.0),
                ClampByte(LinearToSrgb(Clamp01(gLin)) * 255.0),
                ClampByte(LinearToSrgb(Clamp01(bLin)) * 255.0));
        }

        public static double OklabDistance(Color c1, Color c2)
        {
            Oklab x = ToOklab(c1);
            Oklab y = ToOklab(c2);
            double dl = x.L - y.L;
            double da = x.A - y.A;
            double db = x.B - y.B;
            return Math.Sqrt(dl * dl + da * da + db * db);
        }

        public static double Chroma(Oklab lab)
        {
            return Math.Sqrt(lab.A * lab.A + lab.B * lab.B);
        }

        public static Color LerpOklab(Color a, Color b, double t)
        {
            if (t <= 0) return a;
            if (t >= 1) return b;
            Oklab x = ToOklab(a);
            Oklab y = ToOklab(b);
            return FromOklab(new Oklab
            {
                L = x.L + (y.L - x.L) * t,
                A = x.A + (y.A - x.A) * t,
                B = x.B + (y.B - x.B) * t
            });
        }

        public static Color AdjustColor(Color c, double saturationScale, double brightnessScale, double tempShift)
        {
            Oklab lab = ToOklab(c);
            double sat = Clamp(Sanitize(saturationScale, 1.0), 0.0, 1.8);
            double bri = Clamp(Sanitize(brightnessScale, 1.0), 0.15, 1.6);
            double temp = Clamp(Sanitize(tempShift, 0.0), -1.0, 1.0);

            lab.A *= sat;
            lab.B *= sat;

            // Temperature shift: warm (+a, +b), cool (-b)
            lab.A += temp * 0.035;
            lab.B += temp * 0.075;

            if (bri >= 1.0)
                lab.L = lab.L + (0.94 - lab.L) * ((bri - 1.0) * 0.75);
            else
                lab.L *= Math.Max(0.15, bri);

            return FromOklab(lab);
        }

        public static Color LiftMinimumLuma(Color c, double minOkL)
        {
            Oklab lab = ToOklab(c);
            if (lab.L >= minOkL) return c;
            lab.L = minOkL;
            return FromOklab(lab);
        }

        public static Color ComplementaryAccent(Color c)
        {
            Oklab lab = ToOklab(c);
            double chroma = Chroma(lab);
            if (chroma < 0.025)
            {
                // Subtle slate-teal tint when base color is purely neutral and user opted into complementary accent
                return Color.FromRgb(108, 178, 198);
            }
            double angle = Math.Atan2(lab.B, lab.A) + Math.PI * 0.78;
            double newC = Math.Max(0.06, Math.Min(0.16, chroma * 0.92));
            return FromOklab(new Oklab
            {
                L = Math.Max(0.50, Math.Min(0.76, lab.L)),
                A = newC * Math.Cos(angle),
                B = newC * Math.Sin(angle)
            });
        }

        public static bool TryParseHex(string raw, out Color color)
        {
            color = Colors.Transparent;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim();
            if (!s.StartsWith("#", StringComparison.Ordinal)) s = "#" + s;
            if (s.Length != 7 && s.Length != 9) return false;

            try
            {
                int offset = s.Length == 9 ? 3 : 1;
                byte r = byte.Parse(s.Substring(offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                byte g = byte.Parse(s.Substring(offset + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                byte b = byte.Parse(s.Substring(offset + 4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                color = Color.FromRgb(r, g, b);
                return true;
            }
            catch (FormatException) { return false; }
            catch (OverflowException) { return false; }
        }

        public static string ToHex(Color c)
        {
            return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        // Single source of truth for gradient stop positions (0..100) in both auto-weight and manual modes.
        public static void ComputeEffectiveStopPositions(LightSettings s, double[] dest5)
        {
            if (dest5 == null || dest5.Length < 5) return;
            if (s == null)
            {
                dest5[0] = 0; dest5[1] = 25; dest5[2] = 50; dest5[3] = 75; dest5[4] = 100;
                return;
            }

            if (s.CustomStopPositions)
            {
                dest5[0] = Clamp(Sanitize(s.Color1Position, 0), 0, 100);
                dest5[1] = Clamp(Sanitize(s.Color2Position, 25), 0, 100);
                dest5[2] = Clamp(Sanitize(s.Color3Position, 50), 0, 100);
                dest5[3] = Clamp(Sanitize(s.Color4Position, 75), 0, 100);
                dest5[4] = Clamp(Sanitize(s.Color5Position, 100), 0, 100);
                return;
            }

            int count = Math.Max(1, Math.Min(5, s.ColorCount));
            double w0 = Math.Max(5.0, Sanitize(s.Color1Weight, 100));
            double w1 = Math.Max(5.0, Sanitize(s.Color2Weight, 100));
            double w2 = Math.Max(5.0, Sanitize(s.Color3Weight, 100));
            double w3 = Math.Max(5.0, Sanitize(s.Color4Weight, 100));
            double w4 = Math.Max(5.0, Sanitize(s.Color5Weight, 100));
            double[] ws = new[] { w0, w1, w2, w3, w4 };

            double sumW = 0;
            for (int i = 0; i < count; i++) sumW += ws[i];

            double acc = 0;
            for (int i = 0; i < count; i++)
            {
                double w = ws[i];
                dest5[i] = count == 1 ? 50.0 : ((acc + w * 0.5) / sumW) * 100.0;
                acc += w;
            }
            for (int i = count; i < 5; i++)
                dest5[i] = count <= 1 ? 100.0 : Math.Min(100.0, i * 25.0);
        }

        // Captures currently visible auto positions before switching CustomStopPositions to true so sibling stops never jump.
        public static void SnapshotAutoStopPositionsToManual(LightSettings s)
        {
            if (s == null || s.CustomStopPositions) return;
            double[] eff = new double[5];
            ComputeEffectiveStopPositions(s, eff);
            s.Color1Position = eff[0];
            s.Color2Position = eff[1];
            s.Color3Position = eff[2];
            s.Color4Position = eff[3];
            s.Color5Position = eff[4];
            s.CustomStopPositions = true;
        }

        public static double RelativeLuminance(Color c)
        {
            double r = SrgbToLinear(c.R / 255.0);
            double g = SrgbToLinear(c.G / 255.0);
            double b = SrgbToLinear(c.B / 255.0);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
        }

        public static double ContrastRatio(Color foreground, Color background)
        {
            double l1 = RelativeLuminance(foreground);
            double l2 = RelativeLuminance(background);
            if (l1 < l2) { double t = l1; l1 = l2; l2 = t; }
            return (l1 + 0.05) / (l2 + 0.05);
        }

        static double SrgbToLinear(double c)
        {
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        static double LinearToSrgb(double c)
        {
            if (c <= 0) return 0;
            if (c >= 1) return 1;
            return c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1.0 / 2.4) - 0.055;
        }

        static double Cbrt(double x)
        {
            if (x == 0) return 0;
            return x > 0 ? Math.Pow(x, 1.0 / 3.0) : -Math.Pow(-x, 1.0 / 3.0);
        }

        static double Sanitize(double v, double fallback)
        {
            return double.IsNaN(v) || double.IsInfinity(v) ? fallback : v;
        }

        static double Clamp(double v, double min, double max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        static double Clamp01(double v) { return Clamp(v, 0, 1); }
        static double ClampZero(double v) { return double.IsNaN(v) || v < 0 ? 0 : (v > 1 ? 1 : v); }

        static byte ClampByte(double v)
        {
            if (double.IsNaN(v) || v <= 0) return 0;
            if (v >= 255) return 255;
            return (byte)Math.Round(v);
        }
    }
}
