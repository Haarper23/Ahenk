using System;
using System.Windows.Media;

namespace Ahenk.Services.Lighting
{
    internal struct LightControlPoint
    {
        public double Position;
        public double Energy;
        public double Intensity;
        public Color Color;
        public double Thickness;
        public double GlowRadius;
        public double GlowIntensity;
        public double Softness;
        public double MotionPhase;
    }

    internal sealed class SpatialLightProfile
    {
        public const int MaxPoints = 64;

        public double TopEnergy;
        public double BottomEnergy;
        public double LeftEnergy;
        public double RightEnergy;
        public double CornerBlend;
        public double WaveDirection;
        public double WaveSpread;
        public double CoreWeight = 1.0;
        public bool HasRealSpectrum;
        public readonly double[] Bands = new double[16];

        public int ActivePointCount = 32;
        public readonly LightControlPoint[] Points = new LightControlPoint[MaxPoints];

        public void ResetUniform(double energy)
        {
            ResetUniform(energy, Colors.Turquoise);
        }

        public void ResetUniform(double energy, Color color)
        {
            double e = Sanitize01(energy);
            TopEnergy = BottomEnergy = LeftEnergy = RightEnergy = e;
            CornerBlend = 0.5;
            WaveDirection = 1.0;
            WaveSpread = 1.0;
            CoreWeight = 1.0;
            HasRealSpectrum = false;
            Array.Clear(Bands, 0, Bands.Length);

            int count = Math.Max(8, Math.Min(MaxPoints, ActivePointCount));
            for (int i = 0; i < count; i++)
            {
                double t = i / (double)count;
                Points[i] = new LightControlPoint
                {
                    Position = t,
                    Energy = e,
                    Intensity = e,
                    Color = color,
                    Thickness = 1.0,
                    GlowRadius = 1.0,
                    GlowIntensity = 0.75,
                    Softness = 0.65,
                    MotionPhase = 0
                };
            }
        }

        // Derives backward-compatible 4-edge summary values from the continuous perimeter control points.
        public void SyncEdgeSummaries()
        {
            int count = Math.Max(8, Math.Min(MaxPoints, ActivePointCount));
            double topSum = 0, rightSum = 0, botSum = 0, leftSum = 0;
            int topC = 0, rightC = 0, botC = 0, leftC = 0;

            for (int i = 0; i < count; i++)
            {
                double t = i / (double)count;
                double e = Sanitize01(Points[i].Energy);
                if (t < 0.25 || t >= 0.92) { topSum += e; topC++; }
                if (t >= 0.17 && t < 0.50) { rightSum += e; rightC++; }
                if (t >= 0.42 && t < 0.75) { botSum += e; botC++; }
                if (t >= 0.67) { leftSum += e; leftC++; }
            }

            TopEnergy = topC > 0 ? topSum / topC : 0;
            RightEnergy = rightC > 0 ? rightSum / rightC : 0;
            BottomEnergy = botC > 0 ? botSum / botC : 0;
            LeftEnergy = leftC > 0 ? leftSum / leftC : 0;
        }

        public void CopyFrom(SpatialLightProfile src)
        {
            if (src == null) return;
            TopEnergy = src.TopEnergy;
            BottomEnergy = src.BottomEnergy;
            LeftEnergy = src.LeftEnergy;
            RightEnergy = src.RightEnergy;
            CornerBlend = src.CornerBlend;
            WaveDirection = src.WaveDirection;
            WaveSpread = src.WaveSpread;
            CoreWeight = src.CoreWeight;
            HasRealSpectrum = src.HasRealSpectrum;
            ActivePointCount = src.ActivePointCount;
            Array.Copy(src.Bands, Bands, Bands.Length);
            Array.Copy(src.Points, Points, Points.Length);
        }

        // Seamless cyclic interpolation across t in [0, 1) with zero seam between end and start.
        public void SampleInterpolated(
            double t,
            out double energy,
            out double intensity,
            out Color color,
            out double thickness,
            out double glowRadius,
            out double glowIntensity,
            out double softness)
        {
            int count = Math.Max(8, Math.Min(MaxPoints, ActivePointCount));
            double wrapped = PerimeterGeometry.Wrap01(t);
            double scaled = wrapped * count;
            int i0 = ((int)Math.Floor(scaled)) % count;
            if (i0 < 0) i0 += count;
            int i1 = (i0 + 1) % count;
            double frac = scaled - Math.Floor(scaled);
            double s = frac * frac * (3.0 - 2.0 * frac);

            var a = Points[i0];
            var b = Points[i1];

            energy = Sanitize01(a.Energy + (b.Energy - a.Energy) * s);
            intensity = Sanitize01(a.Intensity + (b.Intensity - a.Intensity) * s);
            thickness = ClampRange(a.Thickness + (b.Thickness - a.Thickness) * s, 0.2, 2.8, 1.0);
            glowRadius = ClampRange(a.GlowRadius + (b.GlowRadius - a.GlowRadius) * s, 0.2, 2.4, 1.0);
            glowIntensity = Sanitize01(a.GlowIntensity + (b.GlowIntensity - a.GlowIntensity) * s);
            softness = Sanitize01(a.Softness + (b.Softness - a.Softness) * s);

            color = Color.FromRgb(
                ClampByte(a.Color.R + (b.Color.R - a.Color.R) * s),
                ClampByte(a.Color.G + (b.Color.G - a.Color.G) * s),
                ClampByte(a.Color.B + (b.Color.B - a.Color.B) * s));
        }

        public static double Sanitize01(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v) || v <= 0) return 0;
            return v >= 1.0 ? 1.0 : v;
        }

        static double ClampRange(double v, double min, double max, double fallback)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return fallback;
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        static byte ClampByte(double v)
        {
            if (double.IsNaN(v) || v <= 0) return 0;
            if (v >= 255) return 255;
            return (byte)Math.Round(v);
        }
    }
}
