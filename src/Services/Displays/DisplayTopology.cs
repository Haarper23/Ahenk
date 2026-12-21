using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using Screen = System.Windows.Forms.Screen;

namespace Ahenk.Services.Displays
{
    internal sealed class DisplayDescriptor
    {
        public string DeviceId { get; set; }
        public string FriendlyName { get; set; }
        public int MonitorNumber { get; set; }
        public bool IsPrimary { get; set; }
        public Rect PhysicalBounds { get; set; }
        public Rect WorkingArea { get; set; }
        public Rect LogicalBounds { get; set; }
        public double DpiScale { get; set; }
        public bool IsPortrait { get; set; }
        public int RefreshRateHz { get; set; }
        public bool IsConnected { get; set; }
        public bool IsSimulated { get; set; }
    }

    // Visible portions of one edge, normalized to its own monitor, not to the entire desktop.
    internal sealed class EdgeIntervals
    {
        readonly List<Point> spans = new List<Point> { new Point(0, 1) };
        public bool Any { get { return spans.Count != 0; } }
        internal int Count { get { return spans.Count; } }
        internal Point this[int index] { get { return spans[index]; } }
        public bool Contains(double t)
        {
            for (int i = 0; i < spans.Count; i++)
                if (t >= spans[i].X && t < spans[i].Y) return true;
            return false;
        }
        public void Subtract(double start, double end)
        {
            if (end <= start) return;
            for (int i = spans.Count - 1; i >= 0; i--)
            {
                var s = spans[i];
                if (end <= s.X || start >= s.Y) continue;
                spans.RemoveAt(i);
                if (end < s.Y) spans.Insert(i, new Point(end, s.Y));
                if (start > s.X) spans.Insert(i, new Point(s.X, start));
            }
        }
    }

    internal sealed class DisplayViewport
    {
        public DisplayDescriptor Display { get; set; }
        public Rect ViewportRect { get; set; }
        public Size SharedLightSize { get; set; }
        public Size LightWorld { get; set; }
        public Point? SceneAnchor { get; set; }
        public int AssignedIndex { get; set; }
        public readonly EdgeIntervals Top = new EdgeIntervals(), Bottom = new EdgeIntervals();
        public readonly EdgeIntervals Left = new EdgeIntervals(), Right = new EdgeIntervals();
        public bool EdgeTop { get; set; }
        public bool EdgeBottom { get; set; }
        public bool EdgeLeft { get; set; }
        public bool EdgeRight { get; set; }
        public double AmbientPhaseOffset { get; set; }
        public string AssignedRole { get; set; }
        public bool DualLight { get; set; }
        public Size OriginalLightWorld { get; set; }
        public bool SharedContour { get { return DualLight || AssignedRole == "Panorama"; } }
        public int RelayIndex { get; set; }
        public int RelayCount { get; set; }
    }

    internal sealed class DisplayTopology
    {
        public List<DisplayDescriptor> AllDisplays { get; private set; }
        public List<DisplayViewport> ActiveViewports { get; private set; }
        public Size VirtualSceneSize { get; private set; }
        public string LayoutMode { get; private set; }
        public string SurroundBorderMode { get; private set; }
        public bool HasVirtualCanvas { get { return ActiveViewports.Count > 0 && VirtualSceneSize.Width > 0 && VirtualSceneSize.Height > 0; } }

        public DisplayTopology()
        {
            AllDisplays = new List<DisplayDescriptor>();
            ActiveViewports = new List<DisplayViewport>();
        }

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        static extern bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode);

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        public static List<DisplayDescriptor> EnumerateLive()
        {
            var list = new List<DisplayDescriptor>();
            Screen[] screens;
            try { screens = Screen.AllScreens; }
            catch (Exception) { return list; }

            for (int i = 0; i < screens.Length; i++)
            {
                var sc = screens[i];
                var b = sc.Bounds;
                var wa = sc.WorkingArea;
                double scale = QueryScreenDpiScale(b.Left + b.Width / 2, b.Top + b.Height / 2);
                int hz = QueryRefreshRateHz(sc.DeviceName);

                list.Add(new DisplayDescriptor
                {
                    DeviceId = sc.DeviceName ?? ("DISPLAY_" + (i + 1)),
                    FriendlyName = CleanDeviceLabel(sc.DeviceName, i + 1),
                    MonitorNumber = i + 1,
                    IsPrimary = sc.Primary,
                    PhysicalBounds = new Rect(b.X, b.Y, b.Width, b.Height),
                    WorkingArea = new Rect(wa.X, wa.Y, wa.Width, wa.Height),
                    LogicalBounds = new Rect(b.X / scale, b.Y / scale, b.Width / scale, b.Height / scale),
                    DpiScale = scale,
                    IsPortrait = b.Height > b.Width,
                    RefreshRateHz = hz,
                    IsConnected = true,
                    IsSimulated = false
                });
            }

            list.Sort((a, b) => a.PhysicalBounds.X != b.PhysicalBounds.X
                ? a.PhysicalBounds.X.CompareTo(b.PhysicalBounds.X)
                : a.PhysicalBounds.Y.CompareTo(b.PhysicalBounds.Y));
            for (int i = 0; i < list.Count; i++)
                list[i].MonitorNumber = i + 1;

            return list;
        }

        public static DisplayTopology BuildLayout(
            IList<DisplayDescriptor> available,
            IList<string> selectedDeviceIds,
            string layoutMode,
            string alignmentMode,
            int bezelPx,
            string bezelMode,
            string surroundBorderMode)
        {
            var topo = new DisplayTopology
            {
                LayoutMode = string.IsNullOrWhiteSpace(layoutMode) ? "Compact" : layoutMode,
                SurroundBorderMode = string.IsNullOrWhiteSpace(surroundBorderMode) ? "OuterPerimeter" : surroundBorderMode
            };

            if (available == null || available.Count == 0)
                return topo;

            for (int i = 0; i < available.Count; i++)
                topo.AllDisplays.Add(available[i]);

            var chosen = new List<DisplayDescriptor>();
            if (selectedDeviceIds != null && selectedDeviceIds.Count > 0)
            {
                var set = new HashSet<string>(selectedDeviceIds, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < available.Count; i++)
                {
                    if (available[i].IsConnected && set.Contains(available[i].DeviceId))
                        chosen.Add(available[i]);
                }
            }
            // Only a null selection requests automatic placement. Empty or missing targets stay empty.
            if (chosen.Count == 0 && selectedDeviceIds != null) return topo;
            if (chosen.Count == 0)
            {
                DisplayDescriptor prim = null;
                for (int i = 0; i < available.Count; i++)
                    if (available[i].IsPrimary) { prim = available[i]; break; }
                chosen.Add(prim ?? available[0]);
            }

            chosen.Sort((a, b) => a.PhysicalBounds.X != b.PhysicalBounds.X
                ? a.PhysicalBounds.X.CompareTo(b.PhysicalBounds.X)
                : a.PhysicalBounds.Y.CompareTo(b.PhysicalBounds.Y));

            double refDipH = 0;
            for (int i = 0; i < chosen.Count; i++)
            {
                double lh = chosen[i].PhysicalBounds.Height / Math.Max(0.5, chosen[i].DpiScale);
                if (lh > refDipH) refDipH = lh;
            }
            if (refDipH <= 10) refDipH = 1080;

            double gapPx = string.Equals(bezelMode, "Automatic", StringComparison.OrdinalIgnoreCase)
                ? 24.0
                : Math.Max(0.0, Math.Min(200.0, (double)bezelPx));
            if (chosen.Count <= 1) gapPx = 0;

            bool isCompact = !string.Equals(topo.LayoutMode, "Physical", StringComparison.OrdinalIgnoreCase);
            double minWorldX = double.MaxValue, minWorldY = double.MaxValue;
            double maxWorldX = double.MinValue, maxWorldY = double.MinValue;

            if (isCompact)
            {
                double cursorX = 0;
                for (int i = 0; i < chosen.Count; i++)
                {
                    var d = chosen[i];
                    double w = d.PhysicalBounds.Width / Math.Max(0.5, d.DpiScale);
                    double h = d.PhysicalBounds.Height / Math.Max(0.5, d.DpiScale);
                    // Normalize mixed-DPI displays smoothly to refDipH height when desired so words cross without sudden scaling snaps
                    double y;
                    if (string.Equals(alignmentMode, "Top", StringComparison.OrdinalIgnoreCase)) y = 0;
                    else if (string.Equals(alignmentMode, "Bottom", StringComparison.OrdinalIgnoreCase)) y = Math.Max(0, refDipH - h);
                    else y = Math.Max(0, (refDipH - h) * 0.5);

                    var vpRect = new Rect(cursorX, y, w, h);
                    topo.ActiveViewports.Add(new DisplayViewport
                    {
                        Display = d,
                        ViewportRect = vpRect,
                        AssignedIndex = i,
                        EdgeTop = true,
                        EdgeBottom = true,
                        EdgeLeft = true,
                        EdgeRight = true,
                        AssignedRole = "Panorama"
                    });
                    minWorldX = Math.Min(minWorldX, vpRect.Left);
                    minWorldY = Math.Min(minWorldY, vpRect.Top);
                    maxWorldX = Math.Max(maxWorldX, vpRect.Right);
                    maxWorldY = Math.Max(maxWorldY, vpRect.Bottom);
                    cursorX += w + gapPx;
                }
            }
            else
            {
                // Physical Layout preserving multi-monitor real geometry (handles negative Windows coordinates safely)
                // One common unit preserves seams. Per-monitor DPI is applied by the viewport transform.
                double sharedScale = Math.Max(0.5, chosen[0].DpiScale);
                double baseMinX = double.MaxValue, baseMinY = double.MaxValue;
                for (int i = 0; i < chosen.Count; i++)
                {
                    var d = chosen[i];
                    double s = sharedScale;
                    baseMinX = Math.Min(baseMinX, d.PhysicalBounds.X / s);
                    baseMinY = Math.Min(baseMinY, d.PhysicalBounds.Y / s);
                }

                for (int i = 0; i < chosen.Count; i++)
                {
                    var d = chosen[i];
                    double s = sharedScale;
                    double w = d.PhysicalBounds.Width / s;
                    double h = d.PhysicalBounds.Height / s;
                    int columns = 0;
                    double lastLeft = double.NegativeInfinity;
                    for (int k = 0; k < i; k++)
                    {
                        double left = chosen[k].PhysicalBounds.Left;
                        if (left < d.PhysicalBounds.Left && left != lastLeft) columns++;
                        lastLeft = left;
                    }
                    double x = (d.PhysicalBounds.X / s) - baseMinX + columns * gapPx / sharedScale;
                    double y = (d.PhysicalBounds.Y / s) - baseMinY;
                    var vpRect = new Rect(x, y, w, h);

                    topo.ActiveViewports.Add(new DisplayViewport
                    {
                        Display = d,
                        ViewportRect = vpRect,
                        AssignedIndex = i,
                        EdgeTop = true,
                        EdgeBottom = true,
                        EdgeLeft = true,
                        EdgeRight = true,
                        AssignedRole = "Panorama"
                    });
                    minWorldX = Math.Min(minWorldX, vpRect.Left);
                    minWorldY = Math.Min(minWorldY, vpRect.Top);
                    maxWorldX = Math.Max(maxWorldX, vpRect.Right);
                    maxWorldY = Math.Max(maxWorldY, vpRect.Bottom);
                }
            }

            if (topo.ActiveViewports.Count > 0)
            {
                topo.VirtualSceneSize = new Size(Math.Max(1.0, maxWorldX - minWorldX), Math.Max(1.0, maxWorldY - minWorldY));
                for (int i = 0; i < topo.ActiveViewports.Count; i++)
                {
                    var vp = topo.ActiveViewports[i];
                    double centerX = vp.ViewportRect.X + vp.ViewportRect.Width * 0.5;
                    vp.AmbientPhaseOffset = Math.Max(0.0, Math.Min(1.0, centerX / topo.VirtualSceneSize.Width));
                }

                if (string.Equals(topo.SurroundBorderMode, "OuterPerimeter", StringComparison.OrdinalIgnoreCase)
                    && topo.ActiveViewports.Count > 1)
                {

                    for (int i = 0; i < topo.ActiveViewports.Count; i++)
                    {
                        for (int j = 0; j < topo.ActiveViewports.Count; j++)
                        {
                            if (i == j) continue;
                            var a = topo.ActiveViewports[i];
                            var b = topo.ActiveViewports[j];
                            Rect ar = isCompact ? a.ViewportRect : a.Display.PhysicalBounds;
                            Rect br = isCompact ? b.ViewportRect : b.Display.PhysicalBounds;
                            if (Math.Abs(br.Left - ar.Right - (isCompact ? gapPx : 0)) < 0.01)
                            {
                                a.Right.Subtract((br.Top-ar.Top)/ar.Height, (br.Bottom-ar.Top)/ar.Height);
                                b.Left.Subtract((ar.Top-br.Top)/br.Height, (ar.Bottom-br.Top)/br.Height);
                                a.EdgeRight = a.Right.Any;
                                b.EdgeLeft = b.Left.Any;
                            }
                            if (Math.Abs(br.Top - ar.Bottom) < 0.01)
                            {
                                a.Bottom.Subtract((br.Left-ar.Left)/ar.Width, (br.Right-ar.Left)/ar.Width);
                                b.Top.Subtract((ar.Left-br.Left)/br.Width, (ar.Right-br.Left)/br.Width);
                                a.EdgeBottom = a.Bottom.Any;
                                b.EdgeTop = b.Top.Any;
                            }
                        }
                    }
                }
            }

            // Only a tiled rectangle can safely use one rounded outer contour.
            // Preserve interval masks for staggered displays, gaps and overlaps.
            if (topo.ActiveViewports.Count > 1 && String.Equals(topo.SurroundBorderMode, "OuterPerimeter", StringComparison.OrdinalIgnoreCase))
            {
                double area = 0;
                bool tiled = true, row = true;
                for (int i = 0; i < topo.ActiveViewports.Count; i++)
                {
                    Rect r = topo.ActiveViewports[i].ViewportRect;
                    var tile = topo.ActiveViewports[i];
                    row &= Math.Abs(r.Height - topo.VirtualSceneSize.Height) < .01 &&
                        (r.Left < .01 || !tile.EdgeLeft) &&
                        (r.Right > topo.VirtualSceneSize.Width - .01 || !tile.EdgeRight);
                    area += r.Width * r.Height;
                    for (int j = 0; j < i; j++)
                    {
                        Rect overlap = Rect.Intersect(r, topo.ActiveViewports[j].ViewportRect);
                        if (!overlap.IsEmpty && overlap.Width * overlap.Height > .01) tiled = false;
                    }
                }
                Size size = topo.VirtualSceneSize;
                foreach (var view in topo.ActiveViewports) view.LightWorld = size;
                if (tiled && (row || Math.Abs(area - size.Width * size.Height) < .1))
                    foreach (var view in topo.ActiveViewports) view.SharedLightSize = size;
            }
            return topo;
        }

        static double QueryScreenDpiScale(int px, int py)
        {
            try
            {
                var hmon = MonitorFromPoint(new POINT { X = px, Y = py }, 2);
                if (hmon != IntPtr.Zero)
                {
                    uint dx, dy;
                    if (GetDpiForMonitor(hmon, 0, out dx, out dy) == 0 && dx >= 72 && dx <= 384)
                        return dx / 96.0;
                }
            }
            catch (Exception) { }
            return 1.0;
        }

        static int QueryRefreshRateHz(string deviceName)
        {
            try
            {
                var dm = new DEVMODE();
                dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                if (EnumDisplaySettings(deviceName, -1, ref dm) && dm.dmDisplayFrequency >= 24 && dm.dmDisplayFrequency <= 360)
                    return dm.dmDisplayFrequency;
            }
            catch (Exception) { }
            return 60;
        }

        static string CleanDeviceLabel(string dev, int fallbackIdx)
        {
            if (string.IsNullOrWhiteSpace(dev)) return "Ekran " + fallbackIdx;
            int slash = dev.LastIndexOf('\\');
            string tail = slash >= 0 && slash + 1 < dev.Length ? dev.Substring(slash + 1) : dev;
            return tail.Replace("DISPLAY", "Ekran ");
        }
    }
}
