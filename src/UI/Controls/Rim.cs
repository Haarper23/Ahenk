using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Services.Lighting;

namespace Ahenk.UI.Controls
{
    // 4-Layer Continuous Spatial Perimeter Engine:
    // Layer 1 (Core): Seamless per-pixel native-DPI linear-light variable-thickness contour (zero line segments).
    // Layers 2-4 (Inner Bloom + Soft Diffusion + Ambient Atmosphere): 4 non-overlapping edge SDF strips (zero interior waste).
    internal sealed class Rim : FrameworkElement
    {
        const int PerimeterLutSize = 256;
        const int PerimeterLutMask = PerimeterLutSize - 1;
        const int ExpLutSize = 512;
        const double ExpLutMaxX = 8.0;

        static readonly float[] ExpNegLut = BuildExpLut();
        static readonly double[] Bayer4x4 = new[]
        {
            -0.5000,  0.0000, -0.3750,  0.1250,
             0.2500, -0.2500,  0.3750, -0.1250,
            -0.3125,  0.1875, -0.4375,  0.0625,
             0.4375, -0.0625,  0.3125, -0.1875
        };

        static float[] BuildExpLut()
        {
            var arr = new float[ExpLutSize];
            for (int i = 0; i < ExpLutSize; i++)
                arr[i] = (float)Math.Exp(-(i / (double)(ExpLutSize - 1)) * ExpLutMaxX);
            return arr;
        }

        static double FastExpNeg(double x)
        {
            if (x <= 0) return 1.0;
            if (x >= ExpLutMaxX) return 0.0;
            int idx = (int)(x * ((ExpLutSize - 1) / ExpLutMaxX));
            return ExpNegLut[idx];
        }

        struct StripPixel
        {
            public int ByteOffset;
            public float LutPos;
            public float CoreDistPx;
            public float GlowDistPx;
            public float TopW;
            public float BotW;
            public float LeftW;
            public float RightW;
            public byte DitherIdx;
        }

        sealed class StripSurface
        {
            public Rect LogicalRect;
            public int EdgeKind; // 0=All, 1=Top, 2=Bottom, 3=Left, 4=Right
            public WriteableBitmap Bitmap;
            public int BmpW;
            public int BmpH;
            public byte[] Buffer = new byte[0];
            public StripPixel[] Pixels = new StripPixel[0];
            public bool Visible;
        }

        readonly double[] lutIntensity = new double[PerimeterLutSize];
        readonly double[] lutThickness = new double[PerimeterLutSize];
        readonly double[] lutGlowRadius = new double[PerimeterLutSize];
        readonly double[] lutInvGlowRadius = new double[PerimeterLutSize];
        readonly double[] lutGlowIntensity = new double[PerimeterLutSize];
        readonly double[] lutSoftness = new double[PerimeterLutSize];
        readonly double[] lutRLin = new double[PerimeterLutSize];
        readonly double[] lutGLin = new double[PerimeterLutSize];
        readonly double[] lutBLin = new double[PerimeterLutSize];
        internal bool DisableParallelOptimizationForTest;

        const int LinearSrgbLutSize = 1024;
        static readonly byte[] LinearToSrgbLut = BuildLinearToSrgbLut();
        static byte[] BuildLinearToSrgbLut()
        {
            var lut = new byte[LinearSrgbLutSize + 1];
            for (int i = 0; i <= LinearSrgbLutSize; i++)
                lut[i] = ColorScience.LinearToSrgbByte((double)i / LinearSrgbLutSize);
            return lut;
        }
        static byte FastLinearToSrgbByte(double lin)
        {
            if (lin <= 0.0) return 0;
            if (lin >= 1.0) return 255;
            return LinearToSrgbLut[(int)(lin * LinearSrgbLutSize + 0.5)];
        }

        readonly StripSurface[] glowStrips = new StripSurface[4];
        readonly StripSurface[] coreStrips = new StripSurface[4];
        readonly SpatialLightProfile localSpatialFallback = new SpatialLightProfile();

        int activeGlowStripCount;
        int activeCoreStripCount;

        SpatialLightProfile activeSpatial;
        double lutBuiltW = -1, lutBuiltH = -1, lutBuiltCorner = -1, lutBuiltReach = -1, lutBuiltCoreReach = -1, lutBuiltDpi = -1;
        string lutBuiltQuality = "";
        string qualityTier = "Balanced";
        bool lutDirty = true;
        bool bitmapDirty = true;

        double thickness = 2.0;
        double spread = 36.0;
        double intensity = 0.8;
        double glowFactor = 0.55;
        double glowIntensity = 0.75;
        double coreIntensity = 1.0;
        double innerGlow = 1.0;
        double outerGlow = 1.0;
        double diffusionScale = 1.0;
        double coreWeight = 1.0;
        double softness = 0.65;
        double ambientBleed = 0.22;
        double cornerRadius = 16.0;
        double phase;
        Ahenk.Services.Displays.DisplayViewport edgeViewport;
        internal void SetEdgeViewport(Ahenk.Services.Displays.DisplayViewport viewport)
        {
            if (ReferenceEquals(edgeViewport, viewport)) return;
            edgeViewport = viewport;
            lastStaticDrawnValid = false;
            lutDirty = bitmapDirty = true;
            InvalidateVisual();
        }

        double edgeTopMask = 1.0, edgeBotMask = 1.0, edgeLeftMask = 1.0, edgeRightMask = 1.0;
        bool hasExplicitSpatialProfile;
        bool isStaticSettled;
        bool lastStaticDrawnValid;
        ulong lastRenderedRevision;
        double dpiScaleOverride = 0;
        readonly Stopwatch renderStopwatch = new Stopwatch();

        Color primary = Colors.Turquoise;
        Color secondary = Colors.MediumPurple;
        Color tertiary = Color.FromRgb(138, 190, 245);

        public int RenderPassCount { get; private set; }
        public double LastRenderCpuMs { get; private set; }
        public event Action<double> RenderCpuMeasured;

        public Rim()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
            activeSpatial = localSpatialFallback;
            localSpatialFallback.ResetUniform(0.8, primary);
            for (int i = 0; i < 4; i++)
            {
                glowStrips[i] = new StripSurface();
                coreStrips[i] = new StripSurface();
            }
        }

        internal void SetDpiScaleForTest(double scale)
        {
            double clamped = Math.Max(0.5, Math.Min(4.0, scale));
            if (Math.Abs(dpiScaleOverride - clamped) < 0.001) return;
            dpiScaleOverride = clamped;
            lutDirty = true;
            bitmapDirty = true;
            lastStaticDrawnValid = false;
            InvalidateVisual();
        }

        double ResolveDpiScale()
        {
            if (dpiScaleOverride > 0) return dpiScaleOverride;
            var src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                double m11 = src.CompositionTarget.TransformToDevice.M11;
                if (m11 > 0.25 && !double.IsNaN(m11)) return Math.Min(3.0, m11);
            }
            return 1.0;
        }

        public void SetQualityTier(string tier)
        {
            string norm = tier == "Eco" || tier == "High" ? tier : "Balanced";
            if (qualityTier == norm) return;
            qualityTier = norm;
            lutDirty = true;
            bitmapDirty = true;
            lastStaticDrawnValid = false;
            InvalidateVisual();
        }

        public void Shape(double strokeThickness, double glowSpread)
        {
            double nextT = Math.Max(0, strokeThickness);
            double nextS = Math.Max(0, glowSpread);
            if (Math.Abs(thickness - nextT) < 0.05 && Math.Abs(spread - nextS) < 0.05) return;

            thickness = nextT;
            spread = nextS;
            lutDirty = true;
            bitmapDirty = true;
            lastStaticDrawnValid = false;
            InvalidateVisual();
        }

        public void Flow(double nextPhase)
        {
            if (Math.Abs(phase - nextPhase) < 0.002) return;
            phase = nextPhase;
            hasExplicitSpatialProfile = false;
            bitmapDirty = true;
            lastStaticDrawnValid = false;
            InvalidateVisual();
        }

        public void Palette(Color a, Color b)
        {
            Color c = Color.FromRgb(
                (byte)Math.Min(255, (a.R * 0.45 + b.R * 0.55) * 0.82 + 42),
                (byte)Math.Min(255, (a.G * 0.55 + b.G * 0.45) * 0.85 + 38),
                (byte)Math.Min(255, (a.B * 0.40 + b.B * 0.60) * 0.88 + 48));
            if (primary == a && secondary == b && tertiary == c) return;
            primary = a;
            secondary = b;
            tertiary = c;
            hasExplicitSpatialProfile = false;
            bitmapDirty = true;
            lastStaticDrawnValid = false;
            InvalidateVisual();
        }

        public void Intensity(double value)
        {
            double next = Math.Max(0, Math.Min(1, value));
            if (Math.Abs(intensity - next) < 0.003) return;
            intensity = next;
            bitmapDirty = true;
            lastStaticDrawnValid = false;
            InvalidateVisual();
        }

        public void ApplyState(LightState state)
        {
            if (state == null) return;

            double dpiNow = ResolveDpiScale();
            if (state.IsStaticSettled
                && isStaticSettled
                && lastStaticDrawnValid
                && !lutDirty
                && state.RenderRevision != 0
                && state.RenderRevision == lastRenderedRevision
                && Math.Abs(dpiNow - lutBuiltDpi) < 0.01)
            {
                return;
            }

            primary = state.Primary;
            secondary = state.Secondary;
            tertiary = state.Tertiary;
            phase = state.Phase;
            intensity = Math.Max(0, Math.Min(1, state.Intensity));
            glowFactor = Math.Max(0.1, Math.Min(1, state.GlowFactor));
            glowIntensity = Math.Max(0, Math.Min(1.5, state.GlowIntensity));
            coreIntensity = Math.Max(0, Math.Min(1.5, state.CoreIntensity));
            innerGlow = Math.Max(0, Math.Min(1.5, state.InnerGlow));
            outerGlow = Math.Max(0, Math.Min(1.5, state.OuterGlow));
            diffusionScale = Math.Max(0.15, Math.Min(1.5, state.Diffusion));
            coreWeight = Math.Max(0.05, Math.Min(1.5, state.CoreWeight));
            softness = Math.Max(0.05, Math.Min(1, state.Softness));
            ambientBleed = Math.Max(0, Math.Min(1, state.AmbientBleed));

            if (Math.Abs(cornerRadius - state.CornerRadius) > 0.25)
            {
                cornerRadius = Math.Max(0, state.CornerRadius);
                lutDirty = true;
            }

            edgeTopMask = state.EdgeTopMask;
            edgeBotMask = state.EdgeBottomMask;
            edgeLeftMask = state.EdgeLeftMask;
            edgeRightMask = state.EdgeRightMask;
            isStaticSettled = state.IsStaticSettled;

            if (state.Spatial != null && state.Spatial.ActivePointCount >= 8)
            {
                activeSpatial = state.Spatial;
                hasExplicitSpatialProfile = true;
            }
            else
            {
                activeSpatial = localSpatialFallback;
                hasExplicitSpatialProfile = false;
            }

            bitmapDirty = true;
            lastStaticDrawnValid = state.IsStaticSettled;
            lastRenderedRevision = state.RenderRevision;
            InvalidateVisual();
        }

        void RefreshFallbackSpatial()
        {
            localSpatialFallback.ActivePointCount = 32;
            localSpatialFallback.CoreWeight = 1.0;
            for (int i = 0; i < 32; i++)
            {
                double t = i / 32.0;
                double ang = phase + t * Math.PI * 2.0;
                Color c = SampleThreeColorWheel(ang);
                localSpatialFallback.Points[i] = new LightControlPoint
                {
                    Position = t,
                    Energy = 1.0,
                    Intensity = 1.0,
                    Color = c,
                    Thickness = 1.0,
                    GlowRadius = 1.0,
                    GlowIntensity = glowIntensity,
                    Softness = softness,
                    MotionPhase = ang
                };
            }
        }

        Color SampleThreeColorWheel(double theta)
        {
            double twoPi = Math.PI * 2.0;
            double t = theta % twoPi;
            if (t < 0) t += twoPi;
            double u = t / twoPi * 3.0;
            int seg = (int)u;
            double frac = u - seg;
            double smooth = frac * frac * (3.0 - 2.0 * frac);

            if (seg == 0) return ColorScience.LerpOklab(primary, secondary, smooth);
            if (seg == 1) return ColorScience.LerpOklab(secondary, tertiary, smooth);
            return ColorScience.LerpOklab(tertiary, primary, smooth);
        }

        double ComputeMaxReachPx(double w, double h)
        {
            double baseSpread = Math.Max(4.0, spread * (0.70 + 0.30 * diffusionScale));
            double maxDimCap = Math.Min(w, h) * 0.45;
            double bleedExtend = ambientBleed > 0.01 ? (42.0 + baseSpread * 1.65) : 0;
            return Math.Min(maxDimCap, Math.Max(thickness + baseSpread * 2.35, bleedExtend));
        }

        double ComputeCoreReachPx(double w, double h)
        {
            return Math.Min(Math.Min(w, h) * 0.28, Math.Max(6.0, thickness * 2.8 + 4.5));
        }

        void EnsureGeometryCache(double w, double h)
        {
            double maxReachPx = ComputeMaxReachPx(w, h);
            double coreReachPx = ComputeCoreReachPx(w, h);
            double dpiNow = ResolveDpiScale();

            bool geomChanged = lutDirty
                || !string.Equals(lutBuiltQuality, qualityTier, StringComparison.Ordinal)
                || Math.Abs(lutBuiltW - w) > 1.5
                || Math.Abs(lutBuiltH - h) > 1.5
                || Math.Abs(lutBuiltCorner - cornerRadius) > 0.5
                || Math.Abs(lutBuiltReach - maxReachPx) > 3.0
                || Math.Abs(lutBuiltCoreReach - coreReachPx) > 1.5
                || Math.Abs(lutBuiltDpi - dpiNow) > 0.05;

            if (!geomChanged) return;

            lutDirty = false;
            lutBuiltW = w;
            lutBuiltH = h;
            lutBuiltCorner = cornerRadius;
            lutBuiltReach = maxReachPx;
            lutBuiltCoreReach = coreReachPx;
            lutBuiltDpi = dpiNow;
            lutBuiltQuality = qualityTier;

            double glowPxPerDip = qualityTier == "Eco" ? 0.36 : (qualityTier == "High" ? 0.65 : 0.48);
            if (Math.Max(w, h) <= 320) glowPxPerDip = Math.Min(1.0, glowPxPerDip * 1.5);

            double corePxPerDip = Math.Max(1.0, Math.Min(2.0, dpiNow));
            if (Math.Max(w, h) > 2600 && qualityTier == "Eco") corePxPerDip = 1.0;

            BuildStripLayout(glowStrips, out activeGlowStripCount, w, h, maxReachPx, glowPxPerDip, false);
            BuildStripLayout(coreStrips, out activeCoreStripCount, w, h, coreReachPx, corePxPerDip, true);
        }

        void BuildStripLayout(StripSurface[] strips, out int activeCount, double w, double h, double depthDip, double pxPerDip, bool isCore)
        {
            bool singleStrip = (depthDip * 2.0 >= h * 0.80) || (depthDip * 2.0 >= w * 0.80);
            if (singleStrip)
            {
                activeCount = 1;
                SetupStrip(strips[0], 0, 0, 0, w, h, w, h, depthDip, pxPerDip, isCore);
                for (int i = 1; i < 4; i++) strips[i].Visible = false;
                return;
            }

            activeCount = 4;
            double d = Math.Ceiling(depthDip);
            SetupStrip(strips[0], 1, 0, 0, w, d, w, h, depthDip, pxPerDip, isCore);
            SetupStrip(strips[1], 2, 0, h - d, w, d, w, h, depthDip, pxPerDip, isCore);
            SetupStrip(strips[2], 3, 0, d, d, h - 2.0 * d, w, h, depthDip, pxPerDip, isCore);
            SetupStrip(strips[3], 4, w - d, d, d, h - 2.0 * d, w, h, depthDip, pxPerDip, isCore);
        }

        void SetupStrip(StripSurface strip, int edgeKind, double rx, double ry, double rw, double rh, double fullW, double fullH, double depthLimit, double pxPerDip, bool isCore)
        {
            strip.EdgeKind = edgeKind;
            strip.LogicalRect = new Rect(rx, ry, Math.Max(1.0, rw), Math.Max(1.0, rh));
            strip.Visible = rw > 0.5 && rh > 0.5;
            if (!strip.Visible) return;

            // Only subsample diffuse light along a long edge, never across the falloff or the core.
            double along = !isCore && edgeViewport != null && edgeViewport.SharedLightSize.Width > 0
                && edgeViewport.SharedContour && Math.Max(rw,rh) >= 800 ? .45 : 1;
            int bw = Math.Max(2, (int)Math.Ceiling(rw * pxPerDip * (edgeKind == 1 || edgeKind == 2 ? along : 1)));
            int bh = Math.Max(2, (int)Math.Ceiling(rh * pxPerDip * (edgeKind == 3 || edgeKind == 4 ? along : 1)));

            if (strip.Bitmap == null || strip.BmpW != bw || strip.BmpH != bh)
            {
                strip.BmpW = bw;
                strip.BmpH = bh;
                strip.Bitmap = new WriteableBitmap(bw, bh, 96, 96, PixelFormats.Pbgra32, null);
                RenderOptions.SetBitmapScalingMode(strip.Bitmap, BitmapScalingMode.Linear);
                strip.Buffer = new byte[bw * bh * 4];
            }
            else
            {
                Array.Clear(strip.Buffer, 0, strip.Buffer.Length);
            }

            double sx = rw / bw;
            double sy = rh / bh;
            double offsetX = 0, offsetY = 0, contourW = fullW, contourH = fullH;
            if (edgeViewport != null && edgeViewport.SharedContour &&
                edgeViewport.SharedLightSize.Width > 0 && edgeViewport.SharedLightSize.Height > 0)
            {
                Rect tile = edgeViewport.ViewportRect;
                offsetX = tile.X * fullW / tile.Width;
                offsetY = tile.Y * fullH / tile.Height;
                contourW = edgeViewport.SharedLightSize.Width * fullW / tile.Width;
                contourH = edgeViewport.SharedLightSize.Height * fullH / tile.Height;
            }
            int cap = Math.Min(bw * bh, Math.Max(32, (bw * bh) / (isCore ? 2 : 1)));
            var list = new StripPixel[cap];
            int count = 0;

            for (int py = 0; py < bh; py++)
            {
                double wy = ry + (py + 0.5) * sy;
                int y4 = (py & 3) << 2;
                for (int px = 0; px < bw; px++)
                {
                    double wx = rx + (px + 0.5) * sx;
                    double coreDist, glowDist, t, tw, bwEdge, lw, rwEdge;
                    if (!PerimeterGeometry.ComputeOpticalEdgeCoords(wx + offsetX, wy + offsetY, contourW, contourH, cornerRadius, out coreDist, out glowDist, out t, out tw, out bwEdge, out lw, out rwEdge))
                        continue;

                    double testDist = isCore ? coreDist : glowDist;
                    if (testDist > depthLimit)
                        continue;

                    // Bake intervals into both the glow and core maps once per layout change.
                    if (edgeViewport != null)
                    {
                        if (tw > 0 && !edgeViewport.Top.Contains(wx/fullW)) tw = 0;
                        if (bwEdge > 0 && !edgeViewport.Bottom.Contains(wx/fullW)) bwEdge = 0;
                        if (lw > 0 && !edgeViewport.Left.Contains(wy/fullH)) lw = 0;
                        if (rwEdge > 0 && !edgeViewport.Right.Contains(wy/fullH)) rwEdge = 0;
                    }
                    double lutPos = PerimeterGeometry.Wrap01(t) * PerimeterLutSize;
                    if (lutPos >= PerimeterLutSize) lutPos -= PerimeterLutSize;

                    if (count >= list.Length)
                    {
                        var grown = new StripPixel[list.Length * 2];
                        Array.Copy(list, grown, list.Length);
                        list = grown;
                    }

                    list[count++] = new StripPixel
                    {
                        ByteOffset = (py * bw + px) * 4,
                        LutPos = (float)lutPos,
                        CoreDistPx = (float)coreDist,
                        GlowDistPx = (float)glowDist,
                        TopW = (float)tw,
                        BotW = (float)bwEdge,
                        LeftW = (float)lw,
                        RightW = (float)rwEdge,
                        DitherIdx = (byte)(y4 | (px & 3))
                    };
                }
            }

            if (count != list.Length)
            {
                strip.Pixels = new StripPixel[count];
                Array.Copy(list, strip.Pixels, count);
            }
            else
            {
                strip.Pixels = list;
            }
        }

        double maxLocalThickness;
        void PopulatePerimeterLut()
        {
            maxLocalThickness = 0;
            if (!hasExplicitSpatialProfile)
                RefreshFallbackSpatial();

            var profile = activeSpatial ?? localSpatialFallback;
            for (int i = 0; i < PerimeterLutSize; i++)
            {
                double t = i / (double)PerimeterLutSize;
                double e, localInt, thick, glowRad, gInt, soft;
                Color c;
                profile.SampleInterpolated(t, out e, out localInt, out c, out thick, out glowRad, out gInt, out soft);

                lutIntensity[i] = Math.Max(0, Math.Min(1.35, localInt));
                lutThickness[i] = thick;
                maxLocalThickness = Math.Max(maxLocalThickness, thick);
                lutGlowRadius[i] = glowRad;
                lutInvGlowRadius[i] = 1.0 / Math.Max(0.25, glowRad);
                lutGlowIntensity[i] = gInt;
                lutSoftness[i] = soft;
                lutRLin[i] = ColorScience.SrgbByteToLinear(c.R);
                lutGLin[i] = ColorScience.SrgbByteToLinear(c.G);
                lutBLin[i] = ColorScience.SrgbByteToLinear(c.B);
            }
        }

        void SampleLutContinuous(float lutPos, out double localInt, out double localThick, out double localGlowRad, out double localGlowInt, out double rLin, out double gLin, out double bLin)
        {
            int i0 = ((int)lutPos) & PerimeterLutMask;
            int i1 = (i0 + 1) & PerimeterLutMask;
            double f = lutPos - (int)lutPos;

            localInt = lutIntensity[i0] + (lutIntensity[i1] - lutIntensity[i0]) * f;
            localThick = lutThickness[i0] + (lutThickness[i1] - lutThickness[i0]) * f;
            localGlowRad = lutGlowRadius[i0] + (lutGlowRadius[i1] - lutGlowRadius[i0]) * f;
            localGlowInt = lutGlowIntensity[i0] + (lutGlowIntensity[i1] - lutGlowIntensity[i0]) * f;
            rLin = lutRLin[i0] + (lutRLin[i1] - lutRLin[i0]) * f;
            gLin = lutGLin[i0] + (lutGLin[i1] - lutGLin[i0]) * f;
            bLin = lutBLin[i0] + (lutBLin[i1] - lutBLin[i0]) * f;
        }

        bool IsStripEdgeEnabled(int edgeKind)
        {
            if (edgeKind == 0) return true;
            if (edgeKind == 1) return edgeTopMask > 0.002 || edgeLeftMask > 0.002 || edgeRightMask > 0.002;
            if (edgeKind == 2) return edgeBotMask > 0.002 || edgeLeftMask > 0.002 || edgeRightMask > 0.002;
            if (edgeKind == 3) return edgeLeftMask > 0.002;
            return edgeRightMask > 0.002;
        }

        void UpdateAllStrips()
        {
            RenderPassCount++;
            bitmapDirty = false;

            bool drawGlow = spread > 0.25 || ambientBleed > 0.01;
            if (drawGlow)
            {
                double effectiveSpread = Math.Max(1.0, spread * (0.50 + 0.50 * glowFactor) * (0.55 + 0.45 * diffusionScale));
                double innerBaseSigma = Math.Max(2.2, effectiveSpread * (0.16 + 0.14 * softness));
                double diffBaseSigma = Math.Max(7.0, effectiveSpread * (0.68 + 0.58 * softness) * (0.65 + 0.35 * diffusionScale));
                double bleedSigma = Math.Max(22.0, effectiveSpread * 1.95 + 24.0);
                double coreOffset = thickness * 0.35;
                double globalGlowScale = intensity * glowIntensity;

                double invInner = 1.0 / innerBaseSigma;
                double invDiff = 1.0 / diffBaseSigma;
                double invBleed = 1.0 / bleedSigma;
                double invReach = 1.0 / Math.Max(4.0, lutBuiltReach);
                bool hasInner = innerGlow > 0.005;
                bool hasOuter = outerGlow > 0.005;
                bool hasBleed = ambientBleed > 0.01;
                double innerCoeff = 0.54 * innerGlow;
                double outerCoeff = 0.36 * outerGlow;
                double bleedCoeff = 0.13 * ambientBleed;

                Action<int> computeGlowStrip = sIdx =>
                {
                    var strip = glowStrips[sIdx];
                    if (!strip.Visible || !IsStripEdgeEnabled(strip.EdgeKind) || strip.Pixels.Length == 0)
                        return;

                    var pixels = strip.Pixels;
                    var buf = strip.Buffer;
                    int len = pixels.Length;

                    for (int i = 0; i < len; i++)
                    {
                        StripPixel bp = pixels[i];
                        double horizWeight = bp.TopW * edgeTopMask + bp.BotW * edgeBotMask;
                        double vertWeight = bp.LeftW * edgeLeftMask + bp.RightW * edgeRightMask;
                        double cornerOverlap = horizWeight * vertWeight;
                        double cornerAtten = cornerOverlap > 0.0005 ? Math.Max(0.84, 1.0 - 0.22 * Math.Min(1.0, cornerOverlap * 4.0)) : 1.0;
                        double edgeMask = (horizWeight + vertWeight) * cornerAtten;
                        int off = bp.ByteOffset;

                        if (edgeMask <= 0.002)
                        {
                            buf[off] = 0; buf[off + 1] = 0; buf[off + 2] = 0; buf[off + 3] = 0;
                            continue;
                        }

                        int i0 = ((int)bp.LutPos) & PerimeterLutMask;
                        int i1 = (i0 + 1) & PerimeterLutMask;
                        double frac = bp.LutPos - (int)bp.LutPos;
                        double lInt = lutIntensity[i0] + (lutIntensity[i1] - lutIntensity[i0]) * frac;
                        double lGlowInt = lutGlowIntensity[i0] + (lutGlowIntensity[i1] - lutGlowIntensity[i0]) * frac;

                        double localAlpha = globalGlowScale * lInt * lGlowInt * edgeMask;
                        if (localAlpha <= 0.002)
                        {
                            buf[off] = 0; buf[off + 1] = 0; buf[off + 2] = 0; buf[off + 3] = 0;
                            continue;
                        }

                        double invRad = lutInvGlowRadius[i0] + (lutInvGlowRadius[i1] - lutInvGlowRadius[i0]) * frac;
                        double d = Math.Max(0, bp.GlowDistPx - coreOffset);

                        double reachNorm = bp.GlowDistPx * invReach;
                        double win = 1.0;
                        if (reachNorm >= 1.0) win = 0.0;
                        else if (reachNorm > 0.55)
                        {
                            double u = (reachNorm - 0.55) * 2.2222222222222223;
                            double c = 1.0 - u;
                            win = c * c * (3.0 - 2.0 * c);
                        }

                        double dInvRad = d * invRad;
                        double inner = hasInner ? (innerCoeff * FastExpNeg(dInvRad * invInner)) : 0.0;
                        double dn = dInvRad * invDiff;
                        double diffusion = hasOuter ? (outerCoeff * FastExpNeg(dn * (0.62 + 0.52 * dn))) : 0.0;
                        double bleed = hasBleed ? (bleedCoeff * FastExpNeg(dInvRad * invBleed)) : 0.0;

                        double alpha = (inner + diffusion + bleed) * localAlpha * win;
                        if (alpha > 0.92) alpha = 0.92;
                        if (alpha < 0.0018)
                        {
                            buf[off] = 0; buf[off + 1] = 0; buf[off + 2] = 0; buf[off + 3] = 0;
                            continue;
                        }

                        double rLin = lutRLin[i0] + (lutRLin[i1] - lutRLin[i0]) * frac;
                        double gLin = lutGLin[i0] + (lutGLin[i1] - lutGLin[i0]) * frac;
                        double bLin = lutBLin[i0] + (lutBLin[i1] - lutBLin[i0]) * frac;
                        byte sr = DisableParallelOptimizationForTest ? ColorScience.LinearToSrgbByte(rLin) : FastLinearToSrgbByte(rLin);
                        byte sg = DisableParallelOptimizationForTest ? ColorScience.LinearToSrgbByte(gLin) : FastLinearToSrgbByte(gLin);
                        byte sb = DisableParallelOptimizationForTest ? ColorScience.LinearToSrgbByte(bLin) : FastLinearToSrgbByte(bLin);

                        double dither = alpha < 0.28 ? (Bayer4x4[bp.DitherIdx] * 0.85) : 0.0;
                        byte aByte = (byte)Clamp255(alpha * 255.0 + dither + 0.5);
                        buf[off] = (byte)Clamp255(sb * alpha + dither * 0.5 + 0.5);
                        buf[off + 1] = (byte)Clamp255(sg * alpha + dither * 0.5 + 0.5);
                        buf[off + 2] = (byte)Clamp255(sr * alpha + dither * 0.5 + 0.5);
                        buf[off + 3] = aByte;
                    }
                };

                if (!DisableParallelOptimizationForTest && activeGlowStripCount > 1)
                    Parallel.For(0, activeGlowStripCount, computeGlowStrip);
                else
                    for (int sIdx = 0; sIdx < activeGlowStripCount; sIdx++) computeGlowStrip(sIdx);

                for (int sIdx = 0; sIdx < activeGlowStripCount; sIdx++)
                {
                    var strip = glowStrips[sIdx];
                    if (strip.Visible && IsStripEdgeEnabled(strip.EdgeKind) && strip.Pixels.Length > 0)
                        strip.Bitmap.WritePixels(new Int32Rect(0, 0, strip.BmpW, strip.BmpH), strip.Buffer, strip.BmpW * 4, 0);
                }
            }

            if (thickness > 0.15 && coreIntensity > 0.005)
            {
                double aaSpan = Math.Max(0.55, 0.78 / Math.Max(1.0, lutBuiltDpi));
                double outerLimit = Math.Max(.45, thickness * maxLocalThickness * (.58 + .42 * 1.35)) + aaSpan;
                double globalCoreScale = Math.Max(0, Math.Min(1.35, intensity * coreIntensity * coreWeight));

                Action<int> computeCoreStrip = sIdx =>
                {
                    var strip = coreStrips[sIdx];
                    if (!strip.Visible || !IsStripEdgeEnabled(strip.EdgeKind) || strip.Pixels.Length == 0)
                        return;

                    var pixels = strip.Pixels;
                    var buf = strip.Buffer;
                    int len = pixels.Length;

                    for (int i = 0; i < len; i++)
                    {
                        StripPixel bp = pixels[i];
                        double horizWeight = bp.TopW * edgeTopMask + bp.BotW * edgeBotMask;
                        double vertWeight = bp.LeftW * edgeLeftMask + bp.RightW * edgeRightMask;
                        double cornerOverlap = horizWeight * vertWeight;
                        double cornerAtten = cornerOverlap > 0.0005 ? Math.Max(0.84, 1.0 - 0.22 * Math.Min(1.0, cornerOverlap * 4.0)) : 1.0;
                        double edgeMask = (horizWeight + vertWeight) * cornerAtten;
                        int off = bp.ByteOffset;

                        if (edgeMask <= 0.002 || bp.CoreDistPx > outerLimit)
                        {
                            buf[off] = 0; buf[off + 1] = 0; buf[off + 2] = 0; buf[off + 3] = 0;
                            continue;
                        }

                        double lInt, lThick, lGlowRad, lGlowInt, rLin, gLin, bLin;
                        SampleLutContinuous(bp.LutPos, out lInt, out lThick, out lGlowRad, out lGlowInt, out rLin, out gLin, out bLin);

                        double effThick = Math.Max(0.45, thickness * lThick * (0.58 + 0.42 * lInt));
                        double d = bp.CoreDistPx;

                        if (d > effThick + aaSpan)
                        {
                            buf[off] = 0; buf[off + 1] = 0; buf[off + 2] = 0; buf[off + 3] = 0;
                            continue;
                        }

                        double innerCov;
                        if (d <= effThick - aaSpan) innerCov = 1.0;
                        else
                        {
                            double u = (d - (effThick - aaSpan)) / (2.0 * aaSpan);
                            double inv = 1.0 - Math.Max(0.0, Math.Min(1.0, u));
                            innerCov = inv * inv * (3.0 - 2.0 * inv);
                        }

                        double spineDist = Math.Abs(d - effThick * 0.42) / Math.Max(0.5, effThick * 0.55);
                        double coreBoost = 1.0 + 0.14 * Math.Max(0.0, 1.0 - spineDist * spineDist);

                        double alpha = Math.Min(1.0, globalCoreScale * (0.28 + 0.72 * lInt) * edgeMask * innerCov * coreBoost);
                        if (alpha <= 0.002)
                        {
                            buf[off] = 0; buf[off + 1] = 0; buf[off + 2] = 0; buf[off + 3] = 0;
                            continue;
                        }

                        double boostLin = 0.95 + 0.10 * innerCov;
                        byte sr = DisableParallelOptimizationForTest ? ColorScience.LinearToSrgbByte(Math.Min(1.0, rLin * boostLin)) : FastLinearToSrgbByte(rLin * boostLin);
                        byte sg = DisableParallelOptimizationForTest ? ColorScience.LinearToSrgbByte(Math.Min(1.0, gLin * boostLin)) : FastLinearToSrgbByte(gLin * boostLin);
                        byte sb = DisableParallelOptimizationForTest ? ColorScience.LinearToSrgbByte(Math.Min(1.0, bLin * boostLin)) : FastLinearToSrgbByte(bLin * boostLin);

                        byte aByte = (byte)Clamp255(alpha * 255.0 + 0.5);
                        buf[off] = (byte)Clamp255(sb * alpha + 0.5);
                        buf[off + 1] = (byte)Clamp255(sg * alpha + 0.5);
                        buf[off + 2] = (byte)Clamp255(sr * alpha + 0.5);
                        buf[off + 3] = aByte;
                    }
                };

                if (!DisableParallelOptimizationForTest && activeCoreStripCount > 1)
                    Parallel.For(0, activeCoreStripCount, computeCoreStrip);
                else
                    for (int sIdx = 0; sIdx < activeCoreStripCount; sIdx++) computeCoreStrip(sIdx);

                for (int sIdx = 0; sIdx < activeCoreStripCount; sIdx++)
                {
                    var strip = coreStrips[sIdx];
                    if (strip.Visible && IsStripEdgeEnabled(strip.EdgeKind) && strip.Pixels.Length > 0)
                        strip.Bitmap.WritePixels(new Int32Rect(0, 0, strip.BmpW, strip.BmpH), strip.Buffer, strip.BmpW * 4, 0);
                }
            }
        }

        static double Clamp255(double v)
        {
            if (v <= 0) return 0;
            return v >= 255 ? 255 : v;
        }

        // Keep only the colour stops on the UI thread. WPF's compositor rasterizes
        // these strips at the monitor's DPI, including the glow falloff.
        readonly LinearGradientBrush[] rails = new LinearGradientBrush[8];
        readonly LinearGradientBrush[] fades = new LinearGradientBrush[4];
        readonly LinearGradientBrush[] bloomFades = new LinearGradientBrush[4];
        internal bool UsedCompositor { get; private set; }
        bool forceRaster;
        internal bool ForceRaster
        {
            get { return forceRaster; }
            set
            {
                if (forceRaster == value) return;
                forceRaster = value;
                lastStaticDrawnValid = false;
                lutDirty = bitmapDirty = true;
                InvalidateVisual();
            }
        }
        internal bool PreviewVector { get; set; }

        LinearGradientBrush Rail(int index, int samples, bool horizontal)
        {
            var brush = rails[index];
            if (brush == null || brush.GradientStops.Count != samples + 1)
            {
                brush = new LinearGradientBrush { StartPoint = new Point(), EndPoint = horizontal ? new Point(1,0) : new Point(0,1) };
                for (int i = 0; i <= samples; i++) brush.GradientStops.Add(new GradientStop(Colors.Transparent, (double)i/samples));
                rails[index] = brush;
            }
            return brush;
        }

        static Color WithAlpha(Color color, double alpha)
        {
            color.A = (byte)(255 * Math.Min(1, Math.Max(0,alpha)) + .5);
            return color;
        }

        void DrawRail(DrawingContext dc, int edge, double w, double h, double mask,
            Ahenk.Services.Displays.EdgeIntervals spans)
        {
            if (mask <= .002 || !spans.Any) return;
            bool horizontal = edge < 2, reverse = (edge & 1) != 0;
            int n = (qualityTier == "Ultra") ? 64 : (qualityTier == "High") ? 48 : (qualityTier == "Eco" || qualityTier == "Performance") ? 12 : 24;
            var core = Rail(edge*2,n,horizontal);
            var haze = Rail(edge*2+1,n,horizontal);
            Rect tile = edgeViewport.ViewportRect;
            Size scene = edgeViewport.LightWorld;
            if (scene.Width <= 0 || scene.Height <= 0 || !edgeViewport.SharedContour)
            {
                scene = new Size(w,h);
                tile = new Rect(0,0,w,h);
            }
            double perimeter = 2 * (scene.Width + scene.Height);
            double radius = 0, weight = 0;
            for (int i=0;i<=n;i++)
            {
                double u = (double)i/n;
                double x = tile.Left + tile.Width*u, y = tile.Top + tile.Height*u;
                double d = edge == 0 ? x : edge == 1 ? 2*scene.Width+scene.Height-x :
                    edge == 2 ? perimeter-y : scene.Width+y;
                double energy, power, thick, reach, glow, soft;
                Color color;
                activeSpatial.SampleInterpolated(PerimeterGeometry.Wrap01(d/perimeter),out energy,out power,
                    out color,out thick,out reach,out glow,out soft);
                double coreAlpha = mask*intensity*coreIntensity*coreWeight*(.28+.72*power);
                double hazeAlpha = mask*intensity*glowIntensity*power*glow*(.52*innerGlow+.4*outerGlow+.08*ambientBleed);
                core.GradientStops[i].Color = WithAlpha(color, coreAlpha * (1.85 - .85*Math.Min(1,coreAlpha)));
                haze.GradientStops[i].Color = WithAlpha(color, 1 - Math.Pow(1 - Math.Min(1,hazeAlpha), 2.15));
                radius += reach;
                weight += thick;
            }
            // Adjacent monitor rails must use the same thickness and falloff at a seam.
            if (edgeViewport.SharedContour && activeSpatial.ActivePointCount > 0)
            {
                radius = weight = 0;
                for (int j = 0; j < activeSpatial.ActivePointCount; j++)
                {
                    radius += activeSpatial.Points[j].GlowRadius;
                    weight += activeSpatial.Points[j].Thickness;
                }
                radius *= (n+1.0)/activeSpatial.ActivePointCount;
                weight *= (n+1.0)/activeSpatial.ActivePointCount;
            }
            double depth = Math.Min((horizontal?h:w)*.45,spread*(1+glowFactor)*(.65+.55*diffusionScale)*radius/(n+1));
            double line = Math.Min((horizontal?h:w)*.2, thickness*weight/(n+1));
            var fade = fades[edge];
            if (fade == null)
            {
                fade = new LinearGradientBrush {
                    StartPoint = horizontal ? new Point(0,reverse?1:0) : new Point(reverse?1:0,0),
                    EndPoint = horizontal ? new Point(0,reverse?0:1) : new Point(reverse?0:1,0) };
                fade.GradientStops.Add(new GradientStop(Colors.Black,0));
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(93,0,0,0),.18));
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(24,0,0,0),.52));
                fade.GradientStops.Add(new GradientStop(Color.FromArgb(0,0,0,0),1));
                fades[edge] = fade;
            }
            fade.GradientStops[1].Offset = .08 + .18*softness;
            var bloomFade = bloomFades[edge];
            if (bloomFade == null)
            {
                bloomFade = new LinearGradientBrush {
                    StartPoint = horizontal ? new Point(0,reverse?1:0) : new Point(reverse?1:0,0),
                    EndPoint = horizontal ? new Point(0,reverse?0:1) : new Point(reverse?0:1,0) };
                bloomFade.GradientStops.Add(new GradientStop(Color.FromArgb(72,0,0,0),0));
                bloomFade.GradientStops.Add(new GradientStop(Color.FromArgb(26,0,0,0),.22));
                bloomFade.GradientStops.Add(new GradientStop(Color.FromArgb(7,0,0,0),.55));
                bloomFade.GradientStops.Add(new GradientStop(Color.FromArgb(0,0,0,0),1));
                bloomFades[edge] = bloomFade;
            }
            bloomFade.GradientStops[1].Offset = .12 + .20*softness;
            for (int i=0;i<spans.Count;i++)
            {
                Point span = spans[i];
                bool partial = span.X > 0 || span.Y < 1;
                if (partial) dc.PushClip(new RectangleGeometry(horizontal ?
                    new Rect(span.X*w,0,(span.Y-span.X)*w,h) : new Rect(0,span.X*h,w,(span.Y-span.X)*h)));
                if ((qualityTier == "High" || qualityTier == "Ultra") && depth > 14.0 && glowIntensity > 0.15)
                {
                    double bloomDepth = Math.Min(horizontal ? h * 0.56 : w * 0.56, depth * 1.28);
                    dc.PushOpacityMask(bloomFade);
                    dc.DrawRectangle(haze, null, horizontal ? new Rect(0, reverse ? h - bloomDepth : 0, w, bloomDepth) : new Rect(reverse ? w - bloomDepth : 0, 0, bloomDepth, h));
                    dc.Pop();
                }
                if (depth > .25 && glowIntensity > .002)
                {
                    dc.PushOpacityMask(fade);
                    dc.DrawRectangle(haze,null,horizontal ? new Rect(0,reverse?h-depth:0,w,depth) : new Rect(reverse?w-depth:0,0,depth,h));
                    dc.Pop();
                }
                if (line > .15 && coreIntensity > .002)
                    dc.DrawRectangle(core,null,horizontal ? new Rect(0,reverse?h-line:0,w,line) : new Rect(reverse?w-line:0,0,line,h));
                if (partial) dc.Pop();
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (intensity <= 0.002) { LastRenderCpuMs = 0; return; }
            if (edgeTopMask <= 0.002 && edgeBotMask <= 0.002 && edgeLeftMask <= 0.002 && edgeRightMask <= 0.002) { LastRenderCpuMs = 0; return; }

            double w = ActualWidth, h = ActualHeight;
            if (w < 4 || h < 4) { LastRenderCpuMs = 0; return; }

            renderStopwatch.Restart();
            var source = PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource;
            UsedCompositor = !ForceRaster && edgeViewport != null && hasExplicitSpatialProfile &&
                (PreviewVector || (source != null && source.CompositionTarget != null && (RenderCapability.Tier >> 16) >= 2 &&
                 source.CompositionTarget.RenderMode != System.Windows.Interop.RenderMode.SoftwareOnly &&
                 RenderOptions.ProcessRenderMode != System.Windows.Interop.RenderMode.SoftwareOnly));
            if (UsedCompositor)
            {
                DrawRail(dc,0,w,h,edgeTopMask,edgeViewport.Top);
                DrawRail(dc,1,w,h,edgeBotMask,edgeViewport.Bottom);
                DrawRail(dc,2,w,h,edgeLeftMask,edgeViewport.Left);
                DrawRail(dc,3,w,h,edgeRightMask,edgeViewport.Right);
                lutBuiltDpi = ResolveDpiScale();
                lutDirty = false;
                RenderPassCount++;
                FinishRender();
                return;
            }
            if (rails[0] != null && activeCoreStripCount == 0) lutDirty = true;
            EnsureGeometryCache(w, h);
            if (bitmapDirty)
            {
                PopulatePerimeterLut();
                UpdateAllStrips();
            }

            if (spread > 0.25 || ambientBleed > 0.01)
            {
                for (int i = 0; i < activeGlowStripCount; i++)
                {
                    var st = glowStrips[i];
                    if (st.Visible && st.Bitmap != null && IsStripEdgeEnabled(st.EdgeKind))
                        dc.DrawImage(st.Bitmap, st.LogicalRect);
                }
            }

            if (thickness > 0.15 && coreIntensity > 0.005)
            {
                for (int i = 0; i < activeCoreStripCount; i++)
                {
                    var st = coreStrips[i];
                    if (st.Visible && st.Bitmap != null && IsStripEdgeEnabled(st.EdgeKind))
                        dc.DrawImage(st.Bitmap, st.LogicalRect);
                }
            }
            FinishRender();
        }

        void FinishRender()
        {
            renderStopwatch.Stop();
            double cpuMs = renderStopwatch.Elapsed.TotalMilliseconds;
            LastRenderCpuMs = cpuMs;
            if (RenderCpuMeasured != null)
                RenderCpuMeasured(cpuMs);
        }
    }
}
