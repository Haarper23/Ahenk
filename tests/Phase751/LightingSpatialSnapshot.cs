using System;
using System.Windows.Media;
using Ahenk.Services.Lighting;

namespace Ahenk.Tests
{
    // Deep immutable spatial snapshot so reusable LightState references never mask real frame-to-frame lighting travel.
    internal sealed class LightingSpatialSnapshot
    {
        public string Mode;
        public int ActivePointCount;
        public int ActiveColorCount;
        public double Intensity;
        public double GlowFactor;
        public double Phase;
        public Color Primary;
        public Color Secondary;
        public Color Tertiary;
        public double TopEnergy;
        public double BottomEnergy;
        public double LeftEnergy;
        public double RightEnergy;
        public int PeakPointIndex;
        public double CircularCentroidAngle; // [-PI, PI]
        public LightControlPoint[] Points;
        public double[] NormalizedIntensities;
        public double[] Bands;

        public static LightingSpatialSnapshot Capture(LightState st)
        {
            if (st == null) throw new ArgumentNullException("st");
            int n = Math.Max(0, Math.Min(SpatialLightProfile.MaxPoints, st.Spatial.ActivePointCount));
            var snap = new LightingSpatialSnapshot
            {
                Mode = st.Mode ?? "",
                ActivePointCount = n,
                ActiveColorCount = st.ActiveColorCount,
                Intensity = st.Intensity,
                GlowFactor = st.GlowFactor,
                Phase = st.Phase,
                Primary = st.Primary,
                Secondary = st.Secondary,
                Tertiary = st.Tertiary,
                TopEnergy = st.Spatial.TopEnergy,
                BottomEnergy = st.Spatial.BottomEnergy,
                LeftEnergy = st.Spatial.LeftEnergy,
                RightEnergy = st.Spatial.RightEnergy,
                Points = new LightControlPoint[n],
                NormalizedIntensities = new double[n],
                Bands = new double[st.Spatial.Bands.Length]
            };
            Array.Copy(st.Spatial.Bands, snap.Bands, snap.Bands.Length);

            double sumInt = 0;
            double bestInt = -1;
            int peakIdx = 0;
            double sx = 0, sy = 0;

            for (int i = 0; i < n; i++)
            {
                var pt = st.Spatial.Points[i];
                snap.Points[i] = pt;
                double w = Math.Max(0, pt.Intensity);
                sumInt += w;
                if (w > bestInt) { bestInt = w; peakIdx = i; }
                double ang = pt.Position * Math.PI * 2.0;
                sx += w * Math.Cos(ang);
                sy += w * Math.Sin(ang);
            }
            snap.PeakPointIndex = peakIdx;
            snap.CircularCentroidAngle = (Math.Abs(sx) > 1e-6 || Math.Abs(sy) > 1e-6) ? Math.Atan2(sy, sx) : 0.0;
            double mean = n > 0 ? sumInt / n : 0.0;
            for (int i = 0; i < n; i++)
                snap.NormalizedIntensities[i] = mean > 1e-6 ? snap.Points[i].Intensity / mean : 0.0;

            return snap;
        }

        // Measures true spatial redistribution/travel (normalized profile, point positions, circular centroid, phase),
        // independent of scalar audio-reactive brightness modulation.
        public static double MeasureSpatialShift(LightingSpatialSnapshot a, LightingSpatialSnapshot b)
        {
            if (a == null || b == null || a.ActivePointCount != b.ActivePointCount || a.ActivePointCount == 0)
                return double.PositiveInfinity;

            int n = a.ActivePointCount;
            double maxDiff = Math.Abs(a.Phase - b.Phase);
            for (int i = 0; i < n; i++)
            {
                var pa = a.Points[i];
                var pb = b.Points[i];
                double dPos = Math.Abs(pa.Position - pb.Position);
                double dNorm = Math.Abs(a.NormalizedIntensities[i] - b.NormalizedIntensities[i]);
                double dColor = (Math.Abs(pa.Color.R - pb.Color.R) + Math.Abs(pa.Color.G - pb.Color.G) + Math.Abs(pa.Color.B - pb.Color.B)) / (255.0 * 3.0);

                if (dPos > maxDiff) maxDiff = dPos;
                if (dNorm > maxDiff) maxDiff = dNorm;
                if (dColor > maxDiff) maxDiff = dColor;
            }
            double angDiff = Math.Abs(a.CircularCentroidAngle - b.CircularCentroidAngle);
            if (angDiff > Math.PI) angDiff = Math.PI * 2.0 - angDiff;
            if (angDiff > maxDiff) maxDiff = angDiff;
            return maxDiff;
        }

        public static double MeasureFullDelta(LightingSpatialSnapshot a, LightingSpatialSnapshot b)
        {
            if (a == null || b == null || a.ActivePointCount != b.ActivePointCount || a.ActivePointCount == 0)
                return double.PositiveInfinity;

            double maxDiff = MeasureSpatialShift(a, b);
            for (int i = 0; i < a.ActivePointCount; i++)
            {
                double dRaw = Math.Abs(a.Points[i].Intensity - b.Points[i].Intensity);
                double dThick = Math.Abs(a.Points[i].Thickness - b.Points[i].Thickness);
                double dGlow = Math.Abs(a.Points[i].GlowRadius - b.Points[i].GlowRadius);
                if (dRaw > maxDiff) maxDiff = dRaw;
                if (dThick > maxDiff) maxDiff = dThick;
                if (dGlow > maxDiff) maxDiff = dGlow;
            }
            return maxDiff;
        }

        public static string DescribeShift(LightingSpatialSnapshot a, LightingSpatialSnapshot b)
        {
            if (a == null || b == null || a.ActivePointCount != b.ActivePointCount || a.ActivePointCount == 0)
                return "null/countMismatch";
            double maxPos = 0, maxNorm = 0, maxCol = 0;
            for (int i = 0; i < a.ActivePointCount; i++)
            {
                maxPos = Math.Max(maxPos, Math.Abs(a.Points[i].Position - b.Points[i].Position));
                maxNorm = Math.Max(maxNorm, Math.Abs(a.NormalizedIntensities[i] - b.NormalizedIntensities[i]));
                double dColor = (Math.Abs(a.Points[i].Color.R - b.Points[i].Color.R) + Math.Abs(a.Points[i].Color.G - b.Points[i].Color.G) + Math.Abs(a.Points[i].Color.B - b.Points[i].Color.B)) / (255.0 * 3.0);
                maxCol = Math.Max(maxCol, dColor);
            }
            double angDiff = Math.Abs(a.CircularCentroidAngle - b.CircularCentroidAngle);
            if (angDiff > Math.PI) angDiff = Math.PI * 2.0 - angDiff;
            return string.Format("pos={0:F4} norm={1:F4} col={2:F4} phase={3:F4} cent={4:F4}", maxPos, maxNorm, maxCol, Math.Abs(a.Phase - b.Phase), angDiff);
        }

        // Tolerance = 0.005: allows tiny asymptotic envelope settling under long time-constant effects (e.g. Cinematic 3.8s tau)
        // while immediately failing on any real perimeter coordinate, orbital phase, or spatial peak travel.
        public static bool HasSpatialTravel(LightingSpatialSnapshot a, LightingSpatialSnapshot b, double tolerance)
        {
            return MeasureSpatialShift(a, b) > tolerance;
        }
    }
}
