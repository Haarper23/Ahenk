using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ahenk.Services.Lighting;

namespace Ahenk.UI.Controls
{
    internal sealed class ColorWheelControl : FrameworkElement
    {
        const int WheelDiameter = 144;
        const int BarWidth = 18;
        const int Gap = 10;

        static WriteableBitmap cachedWheelBitmap;

        readonly WriteableBitmap valueBarBitmap;
        readonly byte[] valueBarBuffer;

        double hue;
        double sat = 0.7;
        double val = 0.9;
        bool draggingWheel;
        bool draggingBar;
        bool suppressEvents;

        public event Action<Color> ColorChanged;

        public Color SelectedColor
        {
            get { return ColorScience.HsvToRgb(hue, sat, val); }
        }

        public ColorWheelControl()
        {
            Width = WheelDiameter + Gap + BarWidth;
            Height = WheelDiameter;
            Focusable = true;
            Cursor = Cursors.Hand;

            EnsureCachedWheelBitmap();
            valueBarBitmap = new WriteableBitmap(BarWidth, WheelDiameter, 96, 96, PixelFormats.Bgra32, null);
            valueBarBuffer = new byte[BarWidth * WheelDiameter * 4];
            UpdateValueBarBitmap();
        }

        static void EnsureCachedWheelBitmap()
        {
            if (cachedWheelBitmap != null) return;

            int s = WheelDiameter;
            var bmp = new WriteableBitmap(s, s, 96, 96, PixelFormats.Pbgra32, null);
            byte[] buf = new byte[s * s * 4];
            double cx = (s - 1) * 0.5;
            double cy = (s - 1) * 0.5;
            double rad = s * 0.5 - 2.0;

            for (int y = 0; y < s; y++)
            {
                double dy = y - cy;
                for (int x = 0; x < s; x++)
                {
                    double dx = x - cx;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    int off = (y * s + x) * 4;
                    if (dist > rad + 1.2)
                    {
                        buf[off] = buf[off + 1] = buf[off + 2] = buf[off + 3] = 0;
                        continue;
                    }

                    double cov = dist <= rad - 0.5 ? 1.0 : Math.Max(0.0, Math.Min(1.0, (rad + 1.0 - dist) / 1.5));
                    double angle = Math.Atan2(dy, dx) * (180.0 / Math.PI);
                    if (angle < 0) angle += 360.0;
                    double saturation = Math.Min(1.0, dist / Math.Max(1.0, rad));

                    Color col = ColorScience.HsvToRgb(angle, saturation, 1.0);
                    buf[off] = (byte)(col.B * cov + 0.5);
                    buf[off + 1] = (byte)(col.G * cov + 0.5);
                    buf[off + 2] = (byte)(col.R * cov + 0.5);
                    buf[off + 3] = (byte)(cov * 255.0 + 0.5);
                }
            }

            bmp.WritePixels(new Int32Rect(0, 0, s, s), buf, s * 4, 0);
            bmp.Freeze();
            cachedWheelBitmap = bmp;
        }

        void UpdateValueBarBitmap()
        {
            for (int y = 0; y < WheelDiameter; y++)
            {
                double v = 1.0 - (y / (double)(WheelDiameter - 1));
                Color c = ColorScience.HsvToRgb(hue, sat, v);
                for (int x = 0; x < BarWidth; x++)
                {
                    int off = (y * BarWidth + x) * 4;
                    valueBarBuffer[off] = c.B;
                    valueBarBuffer[off + 1] = c.G;
                    valueBarBuffer[off + 2] = c.R;
                    valueBarBuffer[off + 3] = 255;
                }
            }
            valueBarBitmap.WritePixels(new Int32Rect(0, 0, BarWidth, WheelDiameter), valueBarBuffer, BarWidth * 4, 0);
        }

        public void SetColor(Color c)
        {
            double h, s, v;
            ColorScience.RgbToHsv(c, out h, out s, out v);
            suppressEvents = true;
            try
            {
                if (s > 0.02) hue = h;
                sat = s;
                val = v;
                UpdateValueBarBitmap();
                InvalidateVisual();
            }
            finally
            {
                suppressEvents = false;
            }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Focus();
            Point p = e.GetPosition(this);
            if (p.X >= WheelDiameter + Gap * 0.5)
            {
                draggingBar = true;
                draggingWheel = false;
                CaptureMouse();
                ApplyBarPoint(p);
            }
            else
            {
                draggingWheel = true;
                draggingBar = false;
                CaptureMouse();
                ApplyWheelPoint(p);
            }
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.LeftButton != MouseButtonState.Pressed) return;
            Point p = e.GetPosition(this);
            if (draggingWheel) ApplyWheelPoint(p);
            else if (draggingBar) ApplyBarPoint(p);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (draggingWheel || draggingBar)
            {
                draggingWheel = draggingBar = false;
                ReleaseMouseCapture();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            bool fine = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            double hStep = fine ? 1.0 : 5.0;
            double svStep = fine ? 0.01 : 0.04;
            bool handled = true;

            if (e.Key == Key.Left) hue = (hue - hStep + 360.0) % 360.0;
            else if (e.Key == Key.Right) hue = (hue + hStep) % 360.0;
            else if (e.Key == Key.Up) sat = Math.Min(1.0, sat + svStep);
            else if (e.Key == Key.Down) sat = Math.Max(0.0, sat - svStep);
            else if (e.Key == Key.PageUp || e.Key == Key.OemPlus) val = Math.Min(1.0, val + svStep);
            else if (e.Key == Key.PageDown || e.Key == Key.OemMinus) val = Math.Max(0.05, val - svStep);
            else handled = false;

            if (handled)
            {
                e.Handled = true;
                UpdateValueBarBitmap();
                InvalidateVisual();
                NotifyChanged();
            }
        }

        void ApplyWheelPoint(Point p)
        {
            double cx = (WheelDiameter - 1) * 0.5;
            double cy = (WheelDiameter - 1) * 0.5;
            double rad = WheelDiameter * 0.5 - 2.0;
            double dx = p.X - cx;
            double dy = p.Y - cy;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            double ang = Math.Atan2(dy, dx) * (180.0 / Math.PI);
            if (ang < 0) ang += 360.0;

            hue = ang;
            sat = Math.Max(0.0, Math.Min(1.0, dist / Math.Max(1.0, rad)));
            UpdateValueBarBitmap();
            InvalidateVisual();
            NotifyChanged();
        }

        void ApplyBarPoint(Point p)
        {
            double clampedY = Math.Max(0.0, Math.Min(WheelDiameter - 1, p.Y));
            val = Math.Max(0.02, Math.Min(1.0, 1.0 - (clampedY / (WheelDiameter - 1))));
            InvalidateVisual();
            NotifyChanged();
        }

        void NotifyChanged()
        {
            if (suppressEvents) return;
            var handler = ColorChanged;
            if (handler != null) handler(SelectedColor);
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (cachedWheelBitmap != null)
                dc.DrawImage(cachedWheelBitmap, new Rect(0, 0, WheelDiameter, WheelDiameter));

            // Selected marker on wheel
            double cx = (WheelDiameter - 1) * 0.5;
            double cy = (WheelDiameter - 1) * 0.5;
            double rad = WheelDiameter * 0.5 - 2.0;
            double angRad = hue * (Math.PI / 180.0);
            double mx = cx + Math.Cos(angRad) * sat * rad;
            double my = cy + Math.Sin(angRad) * sat * rad;

            dc.DrawEllipse(new SolidColorBrush(SelectedColor), new Pen(Brushes.Black, 2.5), new Point(mx, my), 6.5, 6.5);
            dc.DrawEllipse(null, new Pen(Brushes.White, 1.6), new Point(mx, my), 6.5, 6.5);

            // Value bar
            Rect barRect = new Rect(WheelDiameter + Gap, 0, BarWidth, WheelDiameter);
            dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(80, 80, 94)), 1.0), barRect, 4, 4);
            dc.DrawImage(valueBarBitmap, barRect);

            double vy = (1.0 - val) * (WheelDiameter - 1);
            dc.DrawRoundedRectangle(null, new Pen(Brushes.White, 1.8), new Rect(WheelDiameter + Gap - 1.5, Math.Max(0, Math.Min(WheelDiameter - 5, vy - 2.5)), BarWidth + 3, 5), 2, 2);
        }
    }
}
