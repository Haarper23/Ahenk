using System;
using System.Windows.Media;

namespace Ahenk.Services.Lighting
{
    internal struct LightCenter
    {
        public bool Active;
        public double Position;
        public double SpatialWidth;
        public double LocalIntensity;
        public double LocalThickness;
        public double GlowRadius;
        public double ColorWeight;
        public Color Color;
        public double Direction { get; set; }
        public double Velocity { get; set; }
        public double Acceleration { get; set; }
        public double Lifetime { get; set; }
        public double Age { get; set; }
        public double Decay { get; set; }
        public double BeatInfluence { get; set; }
        public int ProfileShape { get; set; } // 0 = Gaussian, 1 = RaisedCosine, 2 = AsymmetricWaveTail
    }

    internal sealed class LightFieldEvaluator
    {
        public const int MaxCenters = 8;
        public readonly LightCenter[] Centers = new LightCenter[MaxCenters];

        public void Clear()
        {
            for (int i = 0; i < MaxCenters; i++)
                Centers[i].Active = false;
        }

        public static double CircularDelta(double t, double center)
        {
            double d = PerimeterGeometry.Wrap01(t) - PerimeterGeometry.Wrap01(center);
            if (d > 0.5) d -= 1.0;
            else if (d < -0.5) d += 1.0;
            return d;
        }

        public static double EvaluateLobe(double signedDelta, ref LightCenter c)
        {
            double absD = Math.Abs(signedDelta);
            double w = Math.Max(0.015, c.SpatialWidth);

            if (c.ProfileShape == 1)
            {
                double halfSpan = w * 2.15;
                if (absD >= halfSpan) return 0.0;
                return 0.5 * (1.0 + Math.Cos(Math.PI * (absD / halfSpan)));
            }

            if (c.ProfileShape == 2)
            {
                double dir = c.Direction < 0 ? -1.0 : 1.0;
                double forward = signedDelta * dir;
                double sigma = forward >= 0 ? (w * 0.62) : (w * 2.10);
                double u = absD / Math.Max(0.012, sigma);
                return Math.Exp(-0.5 * u * u);
            }

            double g = absD / w;
            return Math.Exp(-0.5 * g * g);
        }

        public void EvaluateToProfile(
            SpatialLightProfile spatial,
            double baseFloor,
            double softKnee,
            Color fallbackColor,
            double glowScale,
            double softness,
            double motionPhase)
        {
            int n = Math.Max(8, Math.Min(SpatialLightProfile.MaxPoints, spatial.ActivePointCount));
            double fallR = ColorScience.SrgbByteToLinear(fallbackColor.R);
            double fallG = ColorScience.SrgbByteToLinear(fallbackColor.G);
            double fallB = ColorScience.SrgbByteToLinear(fallbackColor.B);
            double clampedFloor = Math.Max(0.0, Math.Min(0.85, baseFloor));
            double knee = Math.Max(0.35, softKnee);

            for (int i = 0; i < n; i++)
            {
                double t = i / (double)n;
                double intensityAccum = 0.0;
                double colWeightSum = 0.0;
                double linR = 0.0, linG = 0.0, linB = 0.0;
                double thickSum = 0.0, glowRadSum = 0.0, shapeWeightSum = 0.0;

                for (int cIdx = 0; cIdx < MaxCenters; cIdx++)
                {
                    if (!Centers[cIdx].Active) continue;
                    double d = CircularDelta(t, Centers[cIdx].Position);
                    double lobe = EvaluateLobe(d, ref Centers[cIdx]);
                    if (lobe <= 0.002) continue;

                    double contrib = lobe * Math.Max(0.0, Centers[cIdx].LocalIntensity);
                    intensityAccum += contrib;

                    double cw = contrib * Math.Max(0.05, Centers[cIdx].ColorWeight);
                    colWeightSum += cw;
                    linR += ColorScience.SrgbByteToLinear(Centers[cIdx].Color.R) * cw;
                    linG += ColorScience.SrgbByteToLinear(Centers[cIdx].Color.G) * cw;
                    linB += ColorScience.SrgbByteToLinear(Centers[cIdx].Color.B) * cw;

                    thickSum += contrib * Centers[cIdx].LocalThickness;
                    glowRadSum += contrib * Centers[cIdx].GlowRadius;
                    shapeWeightSum += contrib;
                }

                double softTone = clampedFloor + (1.0 - clampedFloor) * (1.0 - Math.Exp(-knee * intensityAccum));
                double finalInt = Math.Max(0.0, Math.Min(1.25, softTone));

                Color outCol = colWeightSum > 1e-4
                    ? Color.FromRgb(
                        ColorScience.LinearToSrgbByte(linR / colWeightSum),
                        ColorScience.LinearToSrgbByte(linG / colWeightSum),
                        ColorScience.LinearToSrgbByte(linB / colWeightSum))
                    : Color.FromRgb(
                        ColorScience.LinearToSrgbByte(fallR),
                        ColorScience.LinearToSrgbByte(fallG),
                        ColorScience.LinearToSrgbByte(fallB));

                double regionPresence = Math.Min(1.0, intensityAccum);
                double avgThick = shapeWeightSum > 1e-4 ? (thickSum / shapeWeightSum) : 0.72;
                double avgGlowR = shapeWeightSum > 1e-4 ? (glowRadSum / shapeWeightSum) : 0.68;

                double outThick = 0.48 + (avgThick - 0.48) * (0.35 + 0.65 * regionPresence);
                double outGlowRad = 0.50 + (avgGlowR - 0.50) * (0.30 + 0.70 * regionPresence);

                spatial.Points[i] = new LightControlPoint
                {
                    Position = t,
                    Energy = SpatialLightProfile.Sanitize01(finalInt),
                    Intensity = finalInt,
                    Color = outCol,
                    Thickness = Math.Max(0.35, Math.Min(2.4, outThick)),
                    GlowRadius = Math.Max(0.35, Math.Min(2.2, outGlowRad)),
                    GlowIntensity = glowScale * (0.45 + 0.70 * Math.Min(1.15, finalInt)),
                    Softness = softness,
                    MotionPhase = motionPhase
                };
            }

            spatial.SyncEdgeSummaries();
        }
    }
}
