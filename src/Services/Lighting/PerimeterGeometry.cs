using System;

namespace Ahenk.Services.Lighting
{
    internal struct PerimeterPoint
    {
        public double X;
        public double Y;
        public double InwardNx;
        public double InwardNy;
        public double TopWeight;
        public double BottomWeight;
        public double LeftWeight;
        public double RightWeight;
    }

    // Arc-length normalized rounded-rectangle perimeter math so light velocity stays uniform
    // across 16:9, ultrawide 21:9, vertical monitors, and rounded/sharp corners.
    internal static class PerimeterGeometry
    {
        public static double Wrap01(double t)
        {
            if (double.IsNaN(t) || double.IsInfinity(t)) return 0;
            t = t - Math.Floor(t);
            if (t < 0) t += 1.0;
            return t >= 1.0 ? 0.0 : t;
        }

        public static double ClampRadius(double width, double height, double cornerRadius)
        {
            if (double.IsNaN(cornerRadius) || double.IsInfinity(cornerRadius) || cornerRadius <= 0)
                return 0;
            double maxR = Math.Max(0, Math.Min(width, height) * 0.25);
            return cornerRadius > maxR ? maxR : cornerRadius;
        }

        public static double ComputePerimeterLength(double width, double height, double cornerRadius)
        {
            double w = Math.Max(4.0, width);
            double h = Math.Max(4.0, height);
            double r = ClampRadius(w, h, cornerRadius);
            return 2.0 * (w - 2.0 * r) + 2.0 * (h - 2.0 * r) + 2.0 * Math.PI * r;
        }

        public static PerimeterPoint EvaluateAt(double t, double width, double height, double cornerRadius)
        {
            double w = Math.Max(4.0, width);
            double h = Math.Max(4.0, height);
            double r = ClampRadius(w, h, cornerRadius);

            double topLen = Math.Max(0, w - 2.0 * r);
            double rightLen = Math.Max(0, h - 2.0 * r);
            double botLen = topLen;
            double leftLen = rightLen;
            double arcLen = 0.5 * Math.PI * r;
            double totalLen = topLen + rightLen + botLen + leftLen + 4.0 * arcLen;
            if (totalLen <= 0.0001) totalLen = 1.0;

            double s = Wrap01(t) * totalLen;
            PerimeterPoint pt = new PerimeterPoint();

            if (s < topLen)
            {
                pt.X = r + s;
                pt.Y = 0;
                pt.InwardNx = 0;
                pt.InwardNy = 1;
                pt.TopWeight = 1;
                return pt;
            }
            s -= topLen;

            if (s < arcLen)
            {
                double a = -0.5 * Math.PI + (s / Math.Max(1e-6, r));
                double ca = Math.Cos(a), sa = Math.Sin(a);
                pt.X = (w - r) + r * ca;
                pt.Y = r + r * sa;
                pt.InwardNx = -ca;
                pt.InwardNy = -sa;
                double blend = (a + 0.5 * Math.PI) / (0.5 * Math.PI);
                pt.TopWeight = 1.0 - blend;
                pt.RightWeight = blend;
                return pt;
            }
            s -= arcLen;

            if (s < rightLen)
            {
                pt.X = w;
                pt.Y = r + s;
                pt.InwardNx = -1;
                pt.InwardNy = 0;
                pt.RightWeight = 1;
                return pt;
            }
            s -= rightLen;

            if (s < arcLen)
            {
                double a = s / Math.Max(1e-6, r);
                double ca = Math.Cos(a), sa = Math.Sin(a);
                pt.X = (w - r) + r * ca;
                pt.Y = (h - r) + r * sa;
                pt.InwardNx = -ca;
                pt.InwardNy = -sa;
                double blend = a / (0.5 * Math.PI);
                pt.RightWeight = 1.0 - blend;
                pt.BottomWeight = blend;
                return pt;
            }
            s -= arcLen;

            if (s < botLen)
            {
                pt.X = (w - r) - s;
                pt.Y = h;
                pt.InwardNx = 0;
                pt.InwardNy = -1;
                pt.BottomWeight = 1;
                return pt;
            }
            s -= botLen;

            if (s < arcLen)
            {
                double a = 0.5 * Math.PI + (s / Math.Max(1e-6, r));
                double ca = Math.Cos(a), sa = Math.Sin(a);
                pt.X = r + r * ca;
                pt.Y = (h - r) + r * sa;
                pt.InwardNx = -ca;
                pt.InwardNy = -sa;
                double blend = (a - 0.5 * Math.PI) / (0.5 * Math.PI);
                pt.BottomWeight = 1.0 - blend;
                pt.LeftWeight = blend;
                return pt;
            }
            s -= arcLen;

            if (s < leftLen)
            {
                pt.X = 0;
                pt.Y = (h - r) - s;
                pt.InwardNx = 1;
                pt.InwardNy = 0;
                pt.LeftWeight = 1;
                return pt;
            }
            s -= leftLen;

            if (arcLen > 1e-6)
            {
                double a = Math.PI + (s / r);
                double ca = Math.Cos(a), sa = Math.Sin(a);
                pt.X = r + r * ca;
                pt.Y = r + r * sa;
                pt.InwardNx = -ca;
                pt.InwardNy = -sa;
                double blend = Math.Max(0, Math.Min(1, (a - Math.PI) / (0.5 * Math.PI)));
                pt.LeftWeight = 1.0 - blend;
                pt.TopWeight = blend;
            }
            else
            {
                pt.X = 0;
                pt.Y = 0;
                pt.InwardNx = 0.7071;
                pt.InwardNy = 0.7071;
                pt.LeftWeight = 0.5;
                pt.TopWeight = 0.5;
            }
            return pt;
        }

        public static bool ComputeInteriorEdgeCoords(
            double px,
            double py,
            double width,
            double height,
            double cornerRadius,
            out double distFromEdge,
            out double t,
            out double topW,
            out double bottomW,
            out double leftW,
            out double rightW)
        {
            double glowDist;
            return ComputeOpticalEdgeCoords(px, py, width, height, cornerRadius, out distFromEdge, out glowDist, out t, out topW, out bottomW, out leftW, out rightW);
        }

        // Separates exact rounded-rectangle distance (coreDistFromEdge, zero outside rounded arc)
        // from C2-smooth optical inward diffusion distance (glowDistFromEdge, zero 45-degree Mach-band miter crease).
        public static bool ComputeOpticalEdgeCoords(
            double px,
            double py,
            double width,
            double height,
            double cornerRadius,
            out double coreDistFromEdge,
            out double glowDistFromEdge,
            out double t,
            out double topW,
            out double bottomW,
            out double leftW,
            out double rightW)
        {
            double w = Math.Max(4.0, width);
            double h = Math.Max(4.0, height);
            double r = ClampRadius(w, h, cornerRadius);

            topW = bottomW = leftW = rightW = 0;

            double halfW = w * 0.5;
            double halfH = h * 0.5;
            double ax = Math.Abs(px - halfW) - (halfW - r);
            double ay = Math.Abs(py - halfH) - (halfH - r);

            if (r > 0.5 && ax > 0 && ay > 0)
            {
                double radial = Math.Sqrt(ax * ax + ay * ay);
                if (radial > r)
                {
                    coreDistFromEdge = 0;
                    glowDistFromEdge = 0;
                    t = 0;
                    return false;
                }
                coreDistFromEdge = r - radial;
            }
            else
            {
                double dTop = py;
                double dBot = h - py;
                double dLeft = px;
                double dRight = w - px;
                coreDistFromEdge = Math.Max(0, Math.Min(Math.Min(dTop, dBot), Math.Min(dLeft, dRight)));
            }

            // True C-infinity smooth-minimum (p = 2.0) optical distance eliminates dark 45-degree miter crease
            double dxEdge = Math.Max(0.0, Math.Min(px, w - px));
            double dyEdge = Math.Max(0.0, Math.Min(py, h - py));
            double dSmooth = (dxEdge <= 1e-4 || dyEdge <= 1e-4)
                ? 0.0
                : (dxEdge * dyEdge) / Math.Sqrt(dxEdge * dxEdge + dyEdge * dyEdge);

            double blendSpan = Math.Max(4.0, r * 0.35);
            double bu = Math.Max(0.0, Math.Min(1.0, coreDistFromEdge / blendSpan));
            double smoothBlend = bu * bu * (3.0 - 2.0 * bu);
            glowDistFromEdge = coreDistFromEdge + (dSmooth - coreDistFromEdge) * smoothBlend;

            // Depth-adaptive virtual corner radius for smooth perimeter parameter t & edge weights
            double rT = Math.Min(Math.Min(w, h) * 0.46, Math.Max(r, coreDistFromEdge * 1.45 + 12.0));
            double topLenT = Math.Max(0, w - 2.0 * rT);
            double rightLenT = Math.Max(0, h - 2.0 * rT);
            double botLenT = topLenT;
            double leftLenT = rightLenT;
            double arcLenT = 0.5 * Math.PI * rT;
            double totalLenT = topLenT + rightLenT + botLenT + leftLenT + 4.0 * arcLenT;
            if (totalLenT <= 0.0001) totalLenT = 1.0;

            double axT = Math.Abs(px - halfW) - (halfW - rT);
            double ayT = Math.Abs(py - halfH) - (halfH - rT);

            if (rT > 0.5 && axT > 0 && ayT > 0)
            {
                double ang = Math.Atan2(ayT, axT);
                double frac = Math.Max(0, Math.Min(1, ang / (0.5 * Math.PI)));

                if (px < halfW && py < halfH)
                {
                    double s = topLenT + arcLenT + rightLenT + arcLenT + botLenT + arcLenT + leftLenT + frac * arcLenT;
                    t = Wrap01(s / totalLenT);
                    leftW = 1.0 - frac;
                    topW = frac;
                }
                else if (px >= halfW && py < halfH)
                {
                    double localFrac = 1.0 - frac;
                    double s = topLenT + localFrac * arcLenT;
                    t = Wrap01(s / totalLenT);
                    topW = 1.0 - localFrac;
                    rightW = localFrac;
                }
                else if (px >= halfW && py >= halfH)
                {
                    double s = topLenT + arcLenT + rightLenT + frac * arcLenT;
                    t = Wrap01(s / totalLenT);
                    rightW = 1.0 - frac;
                    bottomW = frac;
                }
                else
                {
                    double localFrac = 1.0 - frac;
                    double s = topLenT + arcLenT + rightLenT + arcLenT + botLenT + localFrac * arcLenT;
                    t = Wrap01(s / totalLenT);
                    bottomW = 1.0 - localFrac;
                    leftW = localFrac;
                }
                return true;
            }

            double dt2 = py;
            double db2 = h - py;
            double dl2 = px;
            double dr2 = w - px;

            if (dt2 <= db2 && dt2 <= dl2 && dt2 <= dr2)
            {
                double u = Math.Max(0, Math.Min(topLenT, px - rT));
                t = Wrap01(u / totalLenT);
                topW = 1;
            }
            else if (dr2 <= dt2 && dr2 <= db2 && dr2 <= dl2)
            {
                double u = Math.Max(0, Math.Min(rightLenT, py - rT));
                t = Wrap01((topLenT + arcLenT + u) / totalLenT);
                rightW = 1;
            }
            else if (db2 <= dt2 && db2 <= dl2 && db2 <= dr2)
            {
                double u = Math.Max(0, Math.Min(botLenT, (w - rT) - px));
                t = Wrap01((topLenT + arcLenT + rightLenT + arcLenT + u) / totalLenT);
                bottomW = 1;
            }
            else
            {
                double u = Math.Max(0, Math.Min(leftLenT, (h - rT) - py));
                t = Wrap01((topLenT + arcLenT + rightLenT + arcLenT + botLenT + arcLenT + u) / totalLenT);
                leftW = 1;
            }

            return true;
        }
    }
}
