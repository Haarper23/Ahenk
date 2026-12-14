using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Domain;
using Ahenk.Services.Lighting;

namespace Ahenk.UI.Controls
{
    internal sealed class GradientStripEditor : FrameworkElement
    {
        const int StripPixelW = 240;
        const int StripPixelH = 12;

        readonly WriteableBitmap stripBitmap = new WriteableBitmap(StripPixelW, StripPixelH, 96, 96, PixelFormats.Pbgra32, null);
        readonly byte[] stripBuffer = new byte[StripPixelW * StripPixelH * 4];
        readonly Color[] stopColors = new Color[5];
        readonly double[] stopPositions = new double[] { 0, 25, 50, 75, 100 };
        readonly double[] stopWeights = new double[] { 100, 100, 100, 100, 100 };
        readonly Point[] handleCenters = new Point[5];

        int colorCount = 3;
        int lockedMask;
        int selectedIndex;
        bool customPositions;
        double smoothness = 70;
        int draggingIndex = -1;

        public int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                int next = Math.Max(0, Math.Min(Math.Max(0, colorCount - 1), value));
                if (selectedIndex == next) return;
                selectedIndex = next;
                InvalidateVisual();
            }
        }

        public event Action<int> SelectedStopChanged;
        public event Action<int, double> StopPositionChanged;
        public event Action BeforeManualStopEdit;

        public GradientStripEditor()
        {
            Height = 36;
            MinWidth = 180;
            Cursor = Cursors.Hand;
            RenderOptions.SetBitmapScalingMode(stripBitmap, BitmapScalingMode.Linear);
            stopColors[0] = Color.FromRgb(100, 230, 203);
            stopColors[1] = Color.FromRgb(176, 133, 255);
            stopColors[2] = Color.FromRgb(255, 143, 177);
            stopColors[3] = Color.FromRgb(124, 199, 255);
            stopColors[4] = Color.FromRgb(255, 211, 155);
            RebuildStripBitmap();
        }

        public void RefreshFromSettings(LightSettings s, Color[] resolvedPalette)
        {
            if (s == null) return;
            colorCount = Math.Max(1, Math.Min(5, s.ColorCount));
            if (selectedIndex >= colorCount) selectedIndex = colorCount - 1;
            lockedMask = s.LockedColorMask;
            customPositions = s.CustomStopPositions;
            smoothness = s.GradientSmoothness;

            string[] hexes = new[] { s.CustomColor, s.SecondColor, s.Color3, s.Color4, s.Color5 };
            for (int i = 0; i < 5; i++)
            {
                Color c;
                if (resolvedPalette != null && i < resolvedPalette.Length)
                    c = resolvedPalette[i];
                else if (!ColorScience.TryParseHex(hexes[i], out c))
                    c = Colors.Turquoise;
                stopColors[i] = c;
            }

            stopWeights[0] = s.Color1Weight;
            stopWeights[1] = s.Color2Weight;
            stopWeights[2] = s.Color3Weight;
            stopWeights[3] = s.Color4Weight;
            stopWeights[4] = s.Color5Weight;

            if (customPositions)
            {
                ColorScience.ComputeEffectiveStopPositions(s, stopPositions);
            }
            else
            {
                ColorScience.ComputeEffectiveStopPositions(s, stopPositions);
            }

            RebuildStripBitmap();
            InvalidateVisual();
        }

        void RebuildStripBitmap()
        {
            for (int x = 0; x < StripPixelW; x++)
            {
                double u = x / (double)(StripPixelW - 1);
                Color col = SampleStripAt(u);
                for (int y = 0; y < StripPixelH; y++)
                {
                    int off = (y * StripPixelW + x) * 4;
                    stripBuffer[off] = col.B;
                    stripBuffer[off + 1] = col.G;
                    stripBuffer[off + 2] = col.R;
                    stripBuffer[off + 3] = 255;
                }
            }
            stripBitmap.WritePixels(new Int32Rect(0, 0, StripPixelW, StripPixelH), stripBuffer, StripPixelW * 4, 0);
        }

        Color SampleStripAt(double u)
        {
            if (colorCount <= 1) return stopColors[0];
            double smoothRatio = Math.Max(0.05, Math.Min(1.0, smoothness / 100.0));

            int[] order = new int[colorCount];
            for (int i = 0; i < colorCount; i++) order[i] = i;
            for (int i = 0; i < colorCount - 1; i++)
            {
                for (int j = i + 1; j < colorCount; j++)
                {
                    if (stopPositions[order[j]] < stopPositions[order[i]])
                    {
                        int tmp = order[i];
                        order[i] = order[j];
                        order[j] = tmp;
                    }
                }
            }

            double pct = u * 100.0;
            if (pct <= stopPositions[order[0]]) return stopColors[order[0]];
            if (pct >= stopPositions[order[colorCount - 1]]) return stopColors[order[colorCount - 1]];

            for (int k = 0; k < colorCount - 1; k++)
            {
                double p0 = stopPositions[order[k]];
                double p1 = stopPositions[order[k + 1]];
                if (pct >= p0 && pct <= p1)
                {
                    double frac = (p1 - p0) > 0.05 ? (pct - p0) / (p1 - p0) : 0;
                    double curve = Math.Pow(Math.Max(0, Math.Min(1, frac)), 1.0 / (0.45 + 0.55 * smoothRatio));
                    double t = curve * curve * (3.0 - 2.0 * curve);
                    return ColorScience.LerpOklab(stopColors[order[k]], stopColors[order[k + 1]], t);
                }
            }
            return stopColors[order[0]];
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Point p = e.GetPosition(this);
            int hit = -1;
            double bestDist = 18.0;
            for (int i = 0; i < colorCount; i++)
            {
                double dx = p.X - handleCenters[i].X;
                double dy = p.Y - handleCenters[i].Y;
                double d = Math.Sqrt(dx * dx + dy * dy);
                if (d < bestDist)
                {
                    bestDist = d;
                    hit = i;
                }
            }

            if (hit >= 0)
            {
                selectedIndex = hit;
                draggingIndex = hit;
                CaptureMouse();
                InvalidateVisual();
                if (SelectedStopChanged != null) SelectedStopChanged(hit);
                e.Handled = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (draggingIndex < 0 || e.LeftButton != MouseButtonState.Pressed) return;
            double w = ActualWidth > 20 ? ActualWidth : 240;
            double pad = 11.0;
            double innerW = Math.Max(10.0, w - pad * 2.0);
            double pct = Math.Max(0.0, Math.Min(100.0, ((e.GetPosition(this).X - pad) / innerW) * 100.0));
            if (!customPositions)
            {
                customPositions = true;
                if (BeforeManualStopEdit != null) BeforeManualStopEdit();
            }
            stopPositions[draggingIndex] = pct;
            RebuildStripBitmap();
            InvalidateVisual();
            if (StopPositionChanged != null) StopPositionChanged(draggingIndex, pct);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (draggingIndex >= 0)
            {
                draggingIndex = -1;
                ReleaseMouseCapture();
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double w = ActualWidth > 20 ? ActualWidth : 240;
            double h = ActualHeight > 16 ? ActualHeight : 36;
            double pad = 11.0;
            double stripH = 18.0;
            double stripY = (h - stripH) * 0.5;
            Rect stripRect = new Rect(pad, stripY, Math.Max(10.0, w - pad * 2.0), stripH);

            dc.PushClip(new RectangleGeometry(stripRect, 7, 7));
            dc.DrawImage(stripBitmap, stripRect);
            dc.Pop();
            dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(74, 72, 88)), 1.0), stripRect, 7, 7);

            for (int i = 0; i < colorCount; i++)
            {
                double x = stripRect.X + (Math.Max(0, Math.Min(100, stopPositions[i])) / 100.0) * stripRect.Width;
                double y = stripRect.Y + stripRect.Height * 0.5;
                handleCenters[i] = new Point(x, y);

                bool isSel = i == selectedIndex;
                bool isLocked = (lockedMask & (1 << i)) != 0;
                double r = isSel ? 9.5 : 7.5;

                dc.DrawEllipse(new SolidColorBrush(stopColors[i]), new Pen(new SolidColorBrush(Color.FromRgb(18, 17, 24)), 2.2), handleCenters[i], r, r);
                if (isSel)
                    dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromRgb(248, 195, 148)), 2.0), handleCenters[i], r + 2.0, r + 2.0);
                else if (isLocked)
                    dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromRgb(220, 218, 232)), 1.3), handleCenters[i], r + 1.2, r + 1.2);

                var ft = new FormattedText(
                    (i + 1).ToString(CultureInfo.InvariantCulture),
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    isSel ? 9.5 : 8.5,
                    IsLight(stopColors[i]) ? Brushes.Black : Brushes.White,
                    VisualTreeHelper.GetDpi(this).PixelsPerDip);
                dc.DrawText(ft, new Point(x - ft.Width * 0.5, y - ft.Height * 0.5));
            }
        }

        static bool IsLight(Color c)
        {
            return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) > 155;
        }
    }
}
