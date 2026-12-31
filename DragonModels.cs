using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    internal static class NativeMethods
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int WM_INPUT = 0x00FF;
        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int MA_NOACTIVATE = 3;

        public const uint RIDEV_INPUTSINK = 0x00000100;
        public const uint RID_INPUT = 0x10000003;
        public const uint RIM_TYPEMOUSE = 0;
        public const uint RIM_TYPEKEYBOARD = 1;

        public const ushort RI_MOUSE_LEFT_BUTTON_DOWN = 0x0001;
        public const ushort RI_MOUSE_RIGHT_BUTTON_DOWN = 0x0004;
        public const ushort RI_MOUSE_MIDDLE_BUTTON_DOWN = 0x0010;
        public const ushort RI_KEY_BREAK = 0x0001;

        public const int ULW_ALPHA = 0x00000002;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
            public POINT(int x, int y) { X = x; Y = y; }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE
        {
            public int cx;
            public int cy;
            public SIZE(int cx, int cy) { this.cx = cx; this.cy = cy; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTDEVICE
        {
            public ushort usUsagePage;
            public ushort usUsage;
            public uint dwFlags;
            public IntPtr hwndTarget;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTHEADER
        {
            public uint dwType;
            public uint dwSize;
            public IntPtr hDevice;
            public IntPtr wParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public uint bmiColors;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        public const int VREFRESH = 116;

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterRawInputDevices(
            [In] RAWINPUTDEVICE[] pRawInputDevices,
            uint uiNumDevices,
            uint cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputData(
            IntPtr hRawInput,
            uint uiCommand,
            IntPtr pData,
            ref uint pcbSize,
            uint cbSizeHeader);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr CreateDIBSection(
            IntPtr hdc,
            [In] ref BITMAPINFO pbmi,
            uint iUsage,
            out IntPtr ppvBits,
            IntPtr hSection,
            uint dwOffset);

        [DllImport("gdi32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr CreateIC(
            string lpszDriver,
            string lpszDevice,
            string lpszOutput,
            IntPtr lpdvmInit);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        public static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

        [DllImport("user32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
        public static extern bool EnumDisplaySettingsA(
            string lpszDeviceName,
            int iModeNum,
            [In, Out] byte[] lpDevMode);

        [DllImport("kernel32.dll", EntryPoint = "RtlZeroMemory", ExactSpelling = true)]
        public static extern void ZeroMemory(IntPtr dest, IntPtr size);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern bool PeekMessage(
            out MSG lpMsg,
            IntPtr hWnd,
            uint wMsgFilterMin,
            uint wMsgFilterMax,
            uint wRemoveMsg);

        [DllImport("winmm.dll", ExactSpelling = true)]
        public static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll", ExactSpelling = true)]
        public static extern uint timeEndPeriod(uint uPeriod);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int X,
            int Y,
            int cx,
            int cy,
            uint uFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern bool DestroyIcon(IntPtr handle);

        public static void SetClickThrough(IntPtr hwnd, bool clickThrough)
        {
            if (hwnd == IntPtr.Zero) return;
            int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
            int next = clickThrough ? (ex | WS_EX_TRANSPARENT) : (ex & ~WS_EX_TRANSPARENT);
            if (next != ex) SetWindowLong(hwnd, GWL_EXSTYLE, next);
        }
    }

    // =========================================================================
    // MULTI-MONITOR TOPOLOGY & 144Hz–360Hz HARDWARE REFRESH RATE MANAGER
    // Supports 1..16 monitors, negative coordinates, mixed resolutions & live hotplug!
    // =========================================================================
    internal static class DisplayMonitorHelper
    {
        private struct MonitorEntry
        {
            public Rectangle Bounds;
            public Rectangle WorkingArea;
            public int RefreshHz;
        }

        private static MonitorEntry[] _monitors = new MonitorEntry[0];
        private static Rectangle _virtualBounds = Rectangle.Empty;
        private static int _maxRefreshHz = 144;
        private static DateTime _lastProbeUtc = DateTime.MinValue;

        static DisplayMonitorHelper()
        {
            try
            {
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate { InvalidateCache(); };
            }
            catch { }
            RefreshTopologyIfNeeded(true);
        }

        public static void InvalidateCache()
        {
            _lastProbeUtc = DateTime.MinValue;
        }

        public static void RefreshTopologyIfNeeded(bool force = false)
        {
            DateTime now = DateTime.UtcNow;
            // Probing is slow-ish (driver calls), so it only runs at start and when Windows reports a display change.
            if (!force && _monitors.Length > 0 && _lastProbeUtc != DateTime.MinValue)
                return;

            _lastProbeUtc = now;
            Screen[] scrs = Screen.AllScreens;
            if (scrs == null || scrs.Length == 0) scrs = new Screen[] { Screen.PrimaryScreen };

            MonitorEntry[] list = new MonitorEntry[scrs.Length];
            Rectangle virt = scrs[0].Bounds;
            int maxHz = 60;

            for (int i = 0; i < scrs.Length; i++)
            {
                Screen s = scrs[i];
                int hz = QueryDeviceRefreshHz(s.DeviceName);
                list[i] = new MonitorEntry
                {
                    Bounds = s.Bounds,
                    WorkingArea = s.WorkingArea,
                    RefreshHz = hz
                };
                virt = Rectangle.Union(virt, s.Bounds);
                if (hz > maxHz) maxHz = hz;
            }

            _monitors = list;
            _virtualBounds = virt;
            _maxRefreshHz = maxHz;
        }

        private static int QueryDeviceRefreshHz(string deviceName)
        {
            // 1. Primary WDDM multi-monitor query via EnumDisplaySettingsA (ENUM_CURRENT_SETTINGS = -1)
            // Reads exact per-monitor Hz even on mixed 60Hz + 144Hz/240Hz dual-monitor setups!
            try
            {
                byte[] dm = new byte[220];
                dm[36] = 156; // DEVMODEA.dmSize = 156 (little-endian ushort at offset 36)
                dm[37] = 0;
                if (NativeMethods.EnumDisplaySettingsA(deviceName, -1, dm))
                {
                    int freq = BitConverter.ToInt32(dm, 120); // dmDisplayFrequency at offset 120
                    if (freq >= 30 && freq <= 500) return freq;
                }
            }
            catch { }

            // 2. Fallback GDI VREFRESH query
            try
            {
                IntPtr hic = NativeMethods.CreateIC("DISPLAY", deviceName, null, IntPtr.Zero);
                if (hic == IntPtr.Zero && !string.IsNullOrEmpty(deviceName))
                    hic = NativeMethods.CreateIC(null, deviceName, null, IntPtr.Zero);
                if (hic != IntPtr.Zero)
                {
                    try
                    {
                        int hz = NativeMethods.GetDeviceCaps(hic, NativeMethods.VREFRESH);
                        if (hz >= 30 && hz <= 500) return hz;
                    }
                    finally
                    {
                        NativeMethods.DeleteDC(hic);
                    }
                }
            }
            catch { }
            return 60;
        }

        public static int MonitorCount
        {
            get { RefreshTopologyIfNeeded(); return Math.Max(1, _monitors.Length); }
        }

        public static int MaxRefreshHz
        {
            get { RefreshTopologyIfNeeded(); return _maxRefreshHz; }
        }

        public static Rectangle VirtualDesktopBounds
        {
            get
            {
                RefreshTopologyIfNeeded();
                return _virtualBounds.IsEmpty ? SystemInformation.VirtualScreen : _virtualBounds;
            }
        }

        public static Rectangle GetMonitorBoundsAt(Point pt)
        {
            RefreshTopologyIfNeeded();
            for (int i = 0; i < _monitors.Length; i++)
            {
                if (_monitors[i].Bounds.Contains(pt)) return _monitors[i].Bounds;
            }
            return Screen.FromPoint(pt).Bounds;
        }

        public static Rectangle GetMonitorWorkingAreaAt(Point pt)
        {
            RefreshTopologyIfNeeded();
            for (int i = 0; i < _monitors.Length; i++)
            {
                if (_monitors[i].Bounds.Contains(pt)) return _monitors[i].WorkingArea;
            }
            return Screen.FromPoint(pt).WorkingArea;
        }

        public static Rectangle GetActiveUserWorkingArea()
        {
            NativeMethods.POINT pt;
            if (NativeMethods.GetCursorPos(out pt))
                return GetMonitorWorkingAreaAt(new Point(pt.X, pt.Y));
            return Screen.PrimaryScreen.WorkingArea;
        }

        public static int GetMonitorRefreshHzAt(Point pt)
        {
            RefreshTopologyIfNeeded();
            for (int i = 0; i < _monitors.Length; i++)
            {
                if (_monitors[i].Bounds.Contains(pt)) return _monitors[i].RefreshHz;
            }
            return _maxRefreshHz;
        }

        public static bool IsVisibleOnAnyMonitor(Rectangle rect, int minOverlapPx = 28)
        {
            RefreshTopologyIfNeeded();
            for (int i = 0; i < _monitors.Length; i++)
            {
                Rectangle inter = Rectangle.Intersect(_monitors[i].Bounds, rect);
                if (inter.Width >= minOverlapPx && inter.Height >= minOverlapPx)
                    return true;
            }
            return false;
        }

        // TargetFpsMode: 0 = one frame per refresh of the monitor (60/120/144/165/240Hz...), otherwise power saving at 60 FPS.
        public static int ResolveFpsCap(int targetFpsMode)
        {
            return targetFpsMode == 0 ? 0 : 60;
        }

        // The screen PvP coordinates are mapped onto: the monitor holding the cloud nest (set every frame).
        private static Rectangle _battleBounds = Rectangle.Empty;
        public static Rectangle BattleBounds
        {
            get { return _battleBounds.IsEmpty ? Screen.PrimaryScreen.Bounds : _battleBounds; }
            set { _battleBounds = value; }
        }

        public static Rectangle BattleWorkingArea
        {
            get
            {
                Rectangle b = BattleBounds;
                return GetMonitorWorkingAreaAt(new Point(b.Left + b.Width / 2, b.Top + b.Height / 2));
            }
        }
    }

    // =========================================================================
    // CRISP VECTOR ICONS & ROUNDED GEOMETRY (ZERO MISSING EMOJI GLYPHS!)
    // =========================================================================
    internal static class UiDraw
    {
        public static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(Math.Min(w, h), r * 2f);
            if (d <= 0.5f)
            {
                path.AddRectangle(new RectangleF(x, y, w, h));
                return path;
            }
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void DrawGemIcon(Graphics g, float cx, float cy, float r, Color mainCol)
        {
            PointF[] outer = new PointF[]
            {
                new PointF(cx, cy - r),
                new PointF(cx + r * 0.88f, cy - r * 0.15f),
                new PointF(cx, cy + r),
                new PointF(cx - r * 0.88f, cy - r * 0.15f)
            };
            PointF[] topFacet = new PointF[]
            {
                new PointF(cx, cy - r),
                new PointF(cx + r * 0.88f, cy - r * 0.15f),
                new PointF(cx, cy - r * 0.05f),
                new PointF(cx - r * 0.88f, cy - r * 0.15f)
            };
            using (SolidBrush bMain = new SolidBrush(mainCol))
            using (SolidBrush bHi = new SolidBrush(Color.FromArgb(180, 255, 255, 255)))
            using (Pen pRim = new Pen(Color.FromArgb(220, 255, 248, 210), 1f))
            {
                g.FillPolygon(bMain, outer);
                g.FillPolygon(bHi, topFacet);
                g.DrawPolygon(pRim, outer);
            }
        }

        public static void DrawEyeToggleIcon(Graphics g, float cx, float cy, float r, Color col, bool open)
        {
            using (Pen p = new Pen(col, 1.5f))
            using (SolidBrush b = new SolidBrush(col))
            {
                g.DrawArc(p, cx - r, cy - r * 0.7f, r * 2f, r * 1.4f, 195, 150);
                g.DrawArc(p, cx - r, cy - r * 0.7f, r * 2f, r * 1.4f, 15, 150);
                if (open)
                {
                    g.FillEllipse(b, cx - r * 0.34f, cy - r * 0.34f, r * 0.68f, r * 0.68f);
                }
                else
                {
                    g.DrawLine(p, cx - r * 0.85f, cy + r * 0.6f, cx + r * 0.85f, cy - r * 0.6f);
                }
            }
        }

        public static void DrawShopBagIcon(Graphics g, float cx, float cy, float r, Color col)
        {
            using (Pen p = new Pen(col, 1.5f))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(90, col)))
            {
                RectangleF body = new RectangleF(cx - r * 0.75f, cy - r * 0.3f, r * 1.5f, r * 1.25f);
                g.FillRectangle(b, body);
                g.DrawRectangle(p, body.X, body.Y, body.Width, body.Height);
                g.DrawArc(p, cx - r * 0.42f, cy - r * 0.85f, r * 0.84f, r * 0.9f, 180, 180);
            }
        }

        public static void DrawBoltIcon(Graphics g, float cx, float cy, float r, Color col)
        {
            PointF[] pts = new PointF[]
            {
                new PointF(cx + r * 0.15f, cy - r),
                new PointF(cx - r * 0.65f, cy + r * 0.1f),
                new PointF(cx - r * 0.05f, cy + r * 0.1f),
                new PointF(cx - r * 0.25f, cy + r),
                new PointF(cx + r * 0.65f, cy - r * 0.1f),
                new PointF(cx + r * 0.05f, cy - r * 0.1f)
            };
            using (SolidBrush b = new SolidBrush(col))
            {
                g.FillPolygon(b, pts);
            }
        }
    }

    // =========================================================================
    // CUSTOM OWNER-DRAWN DARK-GOLD RPG SLIDER (NO UGLY WINFORMS TRACKBAR!)
    // =========================================================================
    internal sealed class GoldenSliderControl : Control
    {
        private int _min = 35;
        private int _max = 200;
        private int _val = 100;
        private bool _dragging = false;
        private bool _hovered = false;

        public event EventHandler ValueChanged;

        public int Minimum
        {
            get { return _min; }
            set { _min = value; Invalidate(); }
        }

        public int Maximum
        {
            get { return _max; }
            set { _max = value; Invalidate(); }
        }

        public int Value
        {
            get { return _val; }
            set
            {
                int clamped = Math.Max(_min, Math.Min(_max, value));
                if (_val != clamped)
                {
                    _val = clamped;
                    Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            }
        }

        public GoldenSliderControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Size = new Size(160, 24);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                UpdateFromMouse(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) UpdateFromMouse(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragging = false;
            base.OnMouseUp(e);
        }

        private void UpdateFromMouse(int mouseX)
        {
            float pad = 9f;
            float trackW = Math.Max(10f, Width - pad * 2f);
            float t = Math.Max(0f, Math.Min(1f, (mouseX - pad) / trackW));
            Value = (int)Math.Round(_min + t * (_max - _min));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float pad = 9f;
            float trackW = Math.Max(10f, Width - pad * 2f);
            float cy = Height * 0.5f;
            float trackH = 6f;

            float frac = (_max > _min) ? (float)(_val - _min) / (float)(_max - _min) : 0f;
            float fillW = Math.Max(4f, trackW * frac);
            float knobX = pad + trackW * frac;

            using (GraphicsPath bgPath = UiDraw.RoundRect(pad, cy - trackH * 0.5f, trackW, trackH, 3f))
            using (SolidBrush bgBr = new SolidBrush(Color.FromArgb(52, 45, 68)))
            using (Pen bgPen = new Pen(Color.FromArgb(85, 75, 110), 1f))
            {
                g.FillPath(bgBr, bgPath);
                g.DrawPath(bgPen, bgPath);
            }

            using (GraphicsPath fillPath = UiDraw.RoundRect(pad, cy - trackH * 0.5f, fillW, trackH, 3f))
            using (LinearGradientBrush fillBr = new LinearGradientBrush(
                new RectangleF(pad, cy - 4f, fillW + 2f, 8f),
                Color.FromArgb(235, 155, 35),
                Color.FromArgb(255, 228, 105),
                LinearGradientMode.Horizontal))
            {
                g.FillPath(fillBr, fillPath);
            }

            float kr = (_hovered || _dragging) ? 7.5f : 6.5f;
            using (SolidBrush glowBr = new SolidBrush(Color.FromArgb(_hovered || _dragging ? 90 : 45, 255, 215, 85)))
            using (SolidBrush knobBr = new SolidBrush(Color.FromArgb(255, 238, 155)))
            using (Pen knobPen = new Pen(Color.FromArgb(180, 115, 25), 1.4f))
            {
                g.FillEllipse(glowBr, knobX - kr * 1.6f, cy - kr * 1.6f, kr * 3.2f, kr * 3.2f);
                g.FillEllipse(knobBr, knobX - kr, cy - kr, kr * 2f, kr * 2f);
                g.DrawEllipse(knobPen, knobX - kr, cy - kr, kr * 2f, kr * 2f);
            }
        }
    }

    internal enum EquipCategory
    {
        Skin = 0,
        Breath = 1,
        Armor = 2,
        Robe = 3,
        Hat = 4,
        Eyes = 5,
        Whiskers = 6,
        Claws = 7,
        PhoenixPlumage = 8,
        PhoenixArmor = 9,
        PhoenixCrown = 10,
        WukongOutfit = 11,
        WukongCrown = 12,
        WukongCloud = 13,
        GoatFur = 14
    }

    internal sealed class ShopItemDef
    {
        public int AtlasIndex;      // tile in the sheets of pictures, one sheet for each of the three that wear gear; the same number may be another piece there
        public string Id;
        public EquipCategory Category;
        public string Name;
        public string Description;
        public long Cost;
        public int VisualCode;
        public Color AccentColor;

        public ShopItemDef(int atlasIdx, string id, EquipCategory cat, string name, string desc, long cost, int visualCode, Color accent)
        {
            AtlasIndex = atlasIdx;
            Id = id;
            Category = cat;
            Name = name;
            Description = desc;
            Cost = cost;
            VisualCode = visualCode;
            AccentColor = accent;
        }
    }

    internal static class ShopCatalog
    {
        public static readonly List<ShopItemDef> Items = new List<ShopItemDef>();

        static ShopCatalog()
        {
            int idx = 0;
            // 1. SKIN THÂN RỒNG (8 items: 0..7)
            Items.Add(new ShopItemDef(idx++, "skin_auto",     EquipCategory.Skin, "Long Giáp Theo Sao",    "Tự tiến hóa vảy & thần thái 3D từ 1★ đến 5★.", 0, -1, Color.FromArgb(255, 190, 95)));
            Items.Add(new ShopItemDef(idx++, "skin_crimson",  EquipCategory.Skin, "Xích Diễm Hỏa Long",    "Vảy hồng ngọc rực lửa phương Đông cổ điển.", 400, 1, Color.FromArgb(245, 70, 50)));
            Items.Add(new ShopItemDef(idx++, "skin_gold",     EquipCategory.Skin, "Hoàng Kim Đế Long",     "Kim giáp vàng ròng 24K lấp lánh hoàng gia.", 2500, 2, Color.FromArgb(255, 215, 70)));
            Items.Add(new ShopItemDef(idx++, "skin_jade",     EquipCategory.Skin, "Ngọc Bích Thanh Long",  "Vảy ngọc bích cẩm thạch linh khí cửu thiên.", 6500, 3, Color.FromArgb(60, 230, 180)));
            Items.Add(new ShopItemDef(idx++, "skin_ice",      EquipCategory.Skin, "Hàn Băng Tinh Long",    "Băng tinh lam ngọc cực hàn tỏa sương tuyết.", 15000, 6, Color.FromArgb(95, 220, 255)));
            Items.Add(new ShopItemDef(idx++, "skin_cosmic",   EquipCategory.Skin, "Tử Kim Tinh Hà Long",   "Vảy tím ngân hà kết hợp sừng vàng tinh tú.", 35000, 4, Color.FromArgb(190, 105, 255)));
            Items.Add(new ShopItemDef(idx++, "skin_obsidian", EquipCategory.Skin, "Hắc Kim Ma Thần Long",  "Hắc diệu thạch viền vàng nóng chảy bá đạo.", 75000, 7, Color.FromArgb(255, 195, 75)));
            Items.Add(new ShopItemDef(idx++, "skin_rainbow",  EquipCategory.Skin, "Thất Sắc Hồng Hoang",   "Thần giáp cầu vồng lưu chuyển 7 sắc thần thoại.", 160000, 8, Color.FromArgb(255, 130, 220)));

            // 2. PHUN LỬA (6 items: 8..13)
            Items.Add(new ShopItemDef(idx++, "breath_ember",     EquipCategory.Breath, "Đốm Lửa Sơ Khai",       "Hơi thở tàn lửa ấm áp khi gõ hoặc bấm nhanh.", 0, 0, Color.FromArgb(255, 150, 80)));
            Items.Add(new ShopItemDef(idx++, "breath_crimson",   EquipCategory.Breath, "Tam Muội Chân Hỏa",     "Phun cầu lửa đỏ vàng cuồn cuộn cực mạnh!", 300, 1, Color.FromArgb(255, 90, 35)));
            Items.Add(new ShopItemDef(idx++, "breath_frost",     EquipCategory.Breath, "Hàn Băng Tuyệt Đỉnh",   "Phun bão tuyết hàn băng & pha lê băng giá.", 2000, 2, Color.FromArgb(100, 230, 255)));
            Items.Add(new ShopItemDef(idx++, "breath_jade",      EquipCategory.Breath, "Thanh Liên Địa Tâm Hỏa","Ngọn lửa sen xanh ngọc bích thần bí.", 6000, 3, Color.FromArgb(65, 250, 185)));
            Items.Add(new ShopItemDef(idx++, "breath_lightning", EquipCategory.Breath, "Tử Lôi Thần Điện",      "Phun tia sét hồ quang tím-lam xé không gian!", 18000, 4, Color.FromArgb(195, 115, 255)));
            Items.Add(new ShopItemDef(idx++, "breath_cosmic",    EquipCategory.Breath, "Tinh Hà Hủy Diệt",      "Phun luồng quang phổ thất sắc & vòng xung kích!", 60000, 5, Color.FromArgb(255, 225, 95)));

            // Sấm sét: linh thú nào mặc cũng phun sét thay cho lửa. Hình thẻ nằm ở hàng cuối của hai tấm ảnh.
            Items.Add(new ShopItemDef(48, "breath_volt_azure",  EquipCategory.Breath, "Thanh Lôi Phá Không",  "Một tia sét lam thẳng tắp, đâm nhánh tua tủa!", 9000, 6, Color.FromArgb(70, 165, 255)));
            Items.Add(new ShopItemDef(49, "breath_volt_twin",   EquipCategory.Breath, "Kim Lôi Song Long",    "Hai luồng sét vàng xoắn lấy nhau như song long!", 30000, 7, Color.FromArgb(255, 205, 50)));
            Items.Add(new ShopItemDef(50, "breath_volt_blood",  EquipCategory.Breath, "Huyết Lôi Cuồng Nộ",   "Chùm sét đỏ xòe rộng như móng vuốt xé trời!", 90000, 8, Color.FromArgb(255, 60, 70)));
            Items.Add(new ShopItemDef(51, "breath_volt_heaven", EquipCategory.Breath, "Thiên Kiếp Thần Lôi",  "Thần lôi tím trắng, gọi sét trời giáng liên hồi!", 150000, 9, Color.FromArgb(175, 130, 255)));

            // 3. ÁO GIÁP TAY CHÂN (5 items: 14..18)
            Items.Add(new ShopItemDef(idx++, "armor_none",    EquipCategory.Armor, "Không mặc giáp",        "Thân rồng tự nhiên thanh thoát.", 0, 0, Color.FromArgb(160, 160, 175)));
            Items.Add(new ShopItemDef(idx++, "armor_steel",   EquipCategory.Armor, "Thiết Giáp Chiến Long", "Giáp vai, chân & hộ tâm phiến thép bạc 3D.", 500, 1, Color.FromArgb(200, 218, 240)));
            Items.Add(new ShopItemDef(idx++, "armor_gold",    EquipCategory.Armor, "Hoàng Kim Chiến Giáp",  "Giáp tứ chi vàng ròng nạm hồng ngọc.", 3500, 2, Color.FromArgb(255, 205, 65)));
            Items.Add(new ShopItemDef(idx++, "armor_thunder", EquipCategory.Armor, "Lôi Thần Tinh Giáp",    "Giáp kim cương lam phóng tia điện quanh thân.", 14000, 3, Color.FromArgb(95, 235, 255)));
            Items.Add(new ShopItemDef(idx++, "armor_supreme", EquipCategory.Armor, "Thái Cổ Thần Giáp",     "Thần giáp đỏ-vàng chí tôn hộ thể hoàng kim!", 50000, 4, Color.FromArgb(255, 95, 75)));

            // 4. LONG BÀO (5 items: 19..23)
            Items.Add(new ShopItemDef(idx++, "robe_none",    EquipCategory.Robe, "Không khoác áo",      "Để lộ toàn bộ vảy rồng 3D.", 0, 0, Color.FromArgb(160, 160, 175)));
            Items.Add(new ShopItemDef(idx++, "robe_red",     EquipCategory.Robe, "Hồng Vân Phi Phong",   "Lụa đỏ Hỗn Thiên Lăng thêu vàng bay quanh vai.", 600, 1, Color.FromArgb(245, 65, 65)));
            Items.Add(new ShopItemDef(idx++, "robe_emperor", EquipCategory.Robe, "Hoàng Bào Cửu Long",   "Long bào hoàng đế lụa vàng kim uy nghiêm!", 4500, 2, Color.FromArgb(255, 215, 60)));
            Items.Add(new ShopItemDef(idx++, "robe_jade",    EquipCategory.Robe, "Bích Ngọc Tiên Y",     "Tiên bào lụa ngọc bích tỏa sương tiên giới.", 16000, 3, Color.FromArgb(75, 240, 190)));
            Items.Add(new ShopItemDef(idx++, "robe_astral",  EquipCategory.Robe, "Tinh Không Thần Bào",  "Thần bào tím ngân hà viền kim tuyến sao băng!", 55000, 4, Color.FromArgb(195, 110, 255)));

            // 5. MŨ / VƯƠNG MIỆN (5 items: 24..28)
            Items.Add(new ShopItemDef(idx++, "hat_none",    EquipCategory.Hat, "Không đội mũ",          "Sừng rồng vàng tự nhiên.", 0, 0, Color.FromArgb(160, 160, 175)));
            Items.Add(new ShopItemDef(idx++, "hat_circlet", EquipCategory.Hat, "Kim Cô Linh Hoàn",      "Vòng kim cô vàng nạm hồng ngọc trên trán.", 350, 1, Color.FromArgb(255, 200, 70)));
            Items.Add(new ShopItemDef(idx++, "hat_warlord", EquipCategory.Hat, "Mũ Chiến Thần Long",    "Mũ chiến tướng cánh vàng nạm ngọc lam.", 2800, 2, Color.FromArgb(95, 225, 255)));
            Items.Add(new ShopItemDef(idx++, "hat_emperor", EquipCategory.Hat, "Mũ Bình Thiên Đế Vương","Miện hoàng đế rủ chuỗi ngọc châu đẳng cấp!", 12000, 3, Color.FromArgb(255, 220, 80)));
            Items.Add(new ShopItemDef(idx++, "hat_sungod",  EquipCategory.Hat, "Thần Miện Thái Dương",  "Vương miện 5 đỉnh thái dương tỏa hào quang!", 45000, 4, Color.FromArgb(230, 110, 255)));

            // 6. MẮT RỒNG (5 items: 29..33)
            Items.Add(new ShopItemDef(idx++, "eye_default", EquipCategory.Eyes, "Mắt Hổ Phách",          "Ánh mắt hổ phách (nhắm mắt khi ngủ ở tổ).", 0, 0, Color.FromArgb(240, 190, 75)));
            Items.Add(new ShopItemDef(idx++, "eye_fire",    EquipCategory.Eyes, "Hỏa Nhãn Kim Tinh",     "Mắt rực lửa đỏ-vàng kéo vệt sáng khi bay!", 250, 1, Color.FromArgb(255, 90, 40)));
            Items.Add(new ShopItemDef(idx++, "eye_ice",     EquipCategory.Eyes, "Băng Lam Linh Nhãn",    "Mắt lam băng cực quang sắc lạnh.", 1800, 2, Color.FromArgb(90, 230, 255)));
            Items.Add(new ShopItemDef(idx++, "eye_thunder", EquipCategory.Eyes, "Tử Điện Thần Nhãn",     "Mắt tím lôi điện lóe hồ quang thần bí.", 8500, 3, Color.FromArgb(205, 100, 255)));
            Items.Add(new ShopItemDef(idx++, "eye_divine",  EquipCategory.Eyes, "Thiên Nhãn Thất Sắc",   "Thần nhãn đổi màu cầu vồng rực rỡ!", 32000, 4, Color.FromArgb(255, 230, 120)));

            // 7. RÂU RỒNG (5 items: 34..38)
            Items.Add(new ShopItemDef(idx++, "whisker_default",   EquipCategory.Whiskers, "Râu Tơ Vàng",         "Đôi râu rồng ánh kim mềm mại.", 0, 0, Color.FromArgb(245, 205, 105)));
            Items.Add(new ShopItemDef(idx++, "whisker_flame",     EquipCategory.Whiskers, "Râu Lửa Phượng Hoàng","Râu lửa đỏ cam rực cháy dài thướt tha.", 300, 1, Color.FromArgb(255, 95, 40)));
            Items.Add(new ShopItemDef(idx++, "whisker_jade",      EquipCategory.Whiskers, "Râu Ngọc Bích Tiên",  "Râu linh khí lục bảo phát sáng dịu mắt.", 2200, 2, Color.FromArgb(70, 245, 185)));
            Items.Add(new ShopItemDef(idx++, "whisker_lightning", EquipCategory.Whiskers, "Râu Lôi Điện",        "Râu biến thành 2 chuỗi sét giật sống động!", 10000, 3, Color.FromArgb(115, 230, 255)));
            Items.Add(new ShopItemDef(idx++, "whisker_galaxy",    EquipCategory.Whiskers, "Râu Dải Ngân Hà",     "Râu siêu dài lưu chuyển ánh sao thất sắc!", 38000, 4, Color.FromArgb(215, 130, 255)));

            // 8. MÓNG VUỐT (5 items: 39..43)
            Items.Add(new ShopItemDef(idx++, "claw_default",   EquipCategory.Claws, "Vuốt Vàng Tự Nhiên",   "Móng vuốt vàng sắc bén tự nhiên.", 0, 0, Color.FromArgb(235, 195, 95)));
            Items.Add(new ShopItemDef(idx++, "claw_flame",     EquipCategory.Claws, "Vuốt Lửa Xích Viêm",   "4 chân bọc hỏa diễm đỏ rực quanh móng vuốt!", 400, 1, Color.FromArgb(255, 85, 35)));
            Items.Add(new ShopItemDef(idx++, "claw_frost",     EquipCategory.Claws, "Vuốt Hàn Băng",        "Móng vuốt bọc tinh thể băng giá phát sáng.", 2600, 2, Color.FromArgb(95, 230, 255)));
            Items.Add(new ShopItemDef(idx++, "claw_thunder",   EquipCategory.Claws, "Vuốt Lôi Châu",        "4 chân quắp Lôi Châu phát tia sét uy mãnh!", 11000, 3, Color.FromArgb(200, 120, 255)));
            Items.Add(new ShopItemDef(idx++, "claw_sovereign", EquipCategory.Claws, "Vuốt Long Châu Đế Tôn","Tứ chi quắp Long Châu Hoàng Kim thần quang!", 42000, 4, Color.FromArgb(255, 225, 85)));

            // PHOENIX GEAR: worn by the phoenix alone. Codes choose the same colours and 3D models as the dragon's pieces.
            Items.Add(new ShopItemDef(0,   "plume_natural",  EquipCategory.PhoenixPlumage, "Hỏa Vũ Nguyên Bản",    "Bộ lông lửa tự nhiên, đổi dáng theo từng sao.", 0, 0, Color.FromArgb(255, 160, 80)));
            Items.Add(new ShopItemDef(1,   "plume_crimson",  EquipCategory.PhoenixPlumage, "Xích Diễm Hỏa Phượng", "Lông vũ hồng ngọc cháy rực như than hồng.", 250, 1, Color.FromArgb(245, 84, 60)));
            Items.Add(new ShopItemDef(2,   "plume_gold",     EquipCategory.PhoenixPlumage, "Hoàng Kim Phượng",     "Lông vàng ròng rực rỡ như nắng sớm.", 400, 2, Color.FromArgb(255, 215, 80)));
            Items.Add(new ShopItemDef(3,   "plume_jade",     EquipCategory.PhoenixPlumage, "Ngọc Bích Thanh Loan", "Loan điểu lông xanh ngọc, chót lông lục non.", 2500, 3, Color.FromArgb(80, 232, 180)));
            Items.Add(new ShopItemDef(4,   "plume_ice",      EquipCategory.PhoenixPlumage, "Hàn Băng Phượng",      "Lông băng lam lạnh giá, đầu cánh phủ sương.", 6500, 6, Color.FromArgb(110, 210, 255)));
            Items.Add(new ShopItemDef(5,   "plume_violet",   EquipCategory.PhoenixPlumage, "Tử Kim Tinh Hà Phượng", "Đôi cánh tím ngân hà lấp lánh muôn vì sao.", 15000, 4, Color.FromArgb(205, 135, 255)));
            Items.Add(new ShopItemDef(idx, "plume_snow",     EquipCategory.PhoenixPlumage, "Bạch Ngọc Phượng",     "Lông trắng như tuyết, chót lông ánh kim nhạt.", 35000, 9, Color.FromArgb(232, 238, 250)));
            Items.Add(new ShopItemDef(6,   "plume_obsidian", EquipCategory.PhoenixPlumage, "Hắc Kim Ma Phượng",    "Lông hắc diệu thạch viền vàng nóng chảy.", 75000, 7, Color.FromArgb(255, 190, 75)));
            Items.Add(new ShopItemDef(7,   "plume_rainbow",  EquipCategory.PhoenixPlumage, "Thất Sắc Thần Phượng", "Bảy sắc cầu vồng lưu chuyển khắp bộ lông.", 160000, 8, Color.FromArgb(255, 145, 215)));

            Items.Add(new ShopItemDef(14, "wingarmor_none",   EquipCategory.PhoenixArmor, "Không mặc giáp",      "Để lộ bộ lông vũ tự nhiên.", 0, 0, Color.FromArgb(160, 160, 175)));
            Items.Add(new ShopItemDef(15, "wingarmor_silver", EquipCategory.PhoenixArmor, "Ngân Vũ Chiến Giáp",  "Hộ tâm, giáp vai & vòng chân thép bạc 3D.", 500, 1, Color.FromArgb(205, 218, 240)));
            Items.Add(new ShopItemDef(16, "wingarmor_gold",   EquipCategory.PhoenixArmor, "Hoàng Kim Vũ Giáp",   "Giáp ngực & vai vàng ròng nạm hồng ngọc.", 3500, 2, Color.FromArgb(255, 208, 75)));
            Items.Add(new ShopItemDef(17, "wingarmor_azure",  EquipCategory.PhoenixArmor, "Lôi Thần Vũ Giáp",    "Giáp lam gắn tinh thể, tia điện chạy quanh vai.", 14000, 3, Color.FromArgb(115, 210, 255)));
            Items.Add(new ShopItemDef(18, "wingarmor_ember",  EquipCategory.PhoenixArmor, "Thái Cổ Phượng Giáp", "Giáp sơn son viền vàng chí tôn hộ thể!", 50000, 4, Color.FromArgb(255, 110, 84)));

            Items.Add(new ShopItemDef(24, "plumecrown_none",   EquipCategory.PhoenixCrown, "Không đội mũ",         "Mào lông tự nhiên của phượng hoàng.", 0, 0, Color.FromArgb(160, 160, 175)));
            Items.Add(new ShopItemDef(25, "plumecrown_silver", EquipCategory.PhoenixCrown, "Kim Cô Linh Hoàn",     "Vòng vàng nạm hồng ngọc ôm lấy trán.", 350, 1, Color.FromArgb(255, 200, 70)));
            Items.Add(new ShopItemDef(26, "plumecrown_gold",   EquipCategory.PhoenixCrown, "Mũ Chiến Thần Vũ",     "Mũ chiến tướng cánh vàng nạm ngọc lam.", 2800, 2, Color.FromArgb(95, 225, 255)));
            Items.Add(new ShopItemDef(27, "plumecrown_azure",  EquipCategory.PhoenixCrown, "Phượng Miện Đế Vương", "Miện hoàng đế rủ chuỗi ngọc châu đẳng cấp!", 12000, 3, Color.FromArgb(255, 220, 80)));
            Items.Add(new ShopItemDef(28, "plumecrown_ember",  EquipCategory.PhoenixCrown, "Thần Miện Thái Dương", "Vương miện 5 đỉnh thái dương tỏa hào quang!", 45000, 4, Color.FromArgb(230, 110, 255)));

            // NGỘ KHÔNG'S GEAR: outfits, crowns and clouds. His staffs are the breath weapons of the others, under names of their own.
            Items.Add(new ShopItemDef(0,  "wk_outfit_star",   EquipCategory.WukongOutfit, "Chiến Bào Theo Sao",     "Y phục vốn có, đổi theo từng sao từ Thạch Hầu đến Đại Thánh.", 0, 0, Color.FromArgb(255, 196, 90)));
            Items.Add(new ShopItemDef(1,  "wk_outfit_flame",  EquipCategory.WukongOutfit, "Hỏa Diệm Sơn",           "Lụa đỏ và giáp nung như vừa bước ra từ Hỏa Diệm Sơn.", 400, 1, Color.FromArgb(245, 78, 48)));
            Items.Add(new ShopItemDef(2,  "wk_outfit_silver", EquipCategory.WukongOutfit, "Bạch Long Ngân Giáp",    "Giáp bạc, áo trắng, lụa lam của Đông Hải Long Cung.", 2500, 2, Color.FromArgb(205, 224, 250)));
            Items.Add(new ShopItemDef(3,  "wk_outfit_jade",   EquipCategory.WukongOutfit, "Hoa Quả Sơn Ngọc Bào",   "Ngọc bích viền vàng, linh khí của Hoa Quả Sơn.", 6500, 3, Color.FromArgb(60, 226, 172)));
            Items.Add(new ShopItemDef(4,  "wk_outfit_ice",    EquipCategory.WukongOutfit, "Hàn Băng Chiến Giáp",    "Giáp băng lam lấp lánh, lụa xanh lạnh như tuyết.", 15000, 4, Color.FromArgb(100, 212, 255)));
            Items.Add(new ShopItemDef(5,  "wk_outfit_violet", EquipCategory.WukongOutfit, "Tử Kim Tiên Giáp",       "Tím ngân hà viền tử kim, dáng vẻ bậc tiên trên trời.", 35000, 5, Color.FromArgb(182, 104, 255)));
            Items.Add(new ShopItemDef(6,  "wk_outfit_black",  EquipCategory.WukongOutfit, "Hắc Ma Lục Nhĩ",         "Giáp đen viền dung nham của Lục Nhĩ Mỹ Hầu.", 75000, 6, Color.FromArgb(255, 150, 50)));
            Items.Add(new ShopItemDef(7,  "wk_outfit_gold",   EquipCategory.WukongOutfit, "Đấu Chiến Thắng Phật",   "Toàn thân vàng ròng, hào quang của Đấu Chiến Thắng Phật.", 160000, 7, Color.FromArgb(255, 222, 96)));

            Items.Add(new ShopItemDef(24, "wk_crown_star",    EquipCategory.WukongCrown, "Theo Sao",               "Mũ vốn có: từ 3★ có kim cô, 5★ có lông trĩ.", 0, 0, Color.FromArgb(160, 160, 175)));
            Items.Add(new ShopItemDef(25, "wk_crown_circlet", EquipCategory.WukongCrown, "Kim Cô",                 "Vòng vàng cuộn mây trên trán, nạm hồng ngọc.", 350, 1, Color.FromArgb(255, 206, 76)));
            Items.Add(new ShopItemDef(26, "wk_crown_phoenix", EquipCategory.WukongCrown, "Phượng Sí Tử Kim Quan",  "Mũ cánh phượng cắm hai lông trĩ dài tung bay!", 2800, 2, Color.FromArgb(255, 176, 60)));
            Items.Add(new ShopItemDef(27, "wk_crown_war",     EquipCategory.WukongCrown, "Mũ Thiên Tướng",         "Mũ chiến cánh thép nạm ngọc lam của thiên binh.", 12000, 3, Color.FromArgb(95, 225, 255)));
            Items.Add(new ShopItemDef(28, "wk_crown_sun",     EquipCategory.WukongCrown, "Thái Dương Thần Miện",   "Vương miện lửa vàng và thạch anh tím.", 45000, 4, Color.FromArgb(230, 110, 255)));

            Items.Add(new ShopItemDef(34, "wk_cloud_gold",    EquipCategory.WukongCloud, "Cân Đẩu Vân",            "Mây vàng một bước vạn dặm.", 0, 0, Color.FromArgb(255, 210, 100)));
            Items.Add(new ShopItemDef(35, "wk_cloud_white",   EquipCategory.WukongCloud, "Bạch Vân",               "Mây trắng ánh lam nhẹ như sương sớm.", 300, 1, Color.FromArgb(205, 226, 255)));
            Items.Add(new ShopItemDef(36, "wk_cloud_fire",    EquipCategory.WukongCloud, "Hỏa Vân",                "Mây lửa đỏ cam cuồn cuộn dưới chân.", 2200, 2, Color.FromArgb(255, 112, 52)));
            Items.Add(new ShopItemDef(37, "wk_cloud_jade",    EquipCategory.WukongCloud, "Thanh Vân",              "Mây ngọc bích mang linh khí núi rừng.", 8000, 3, Color.FromArgb(70, 226, 172)));
            Items.Add(new ShopItemDef(38, "wk_cloud_violet",  EquipCategory.WukongCloud, "Tử Vân",                 "Mây tím của tiên giới lúc hoàng hôn.", 20000, 4, Color.FromArgb(172, 104, 255)));
            Items.Add(new ShopItemDef(39, "wk_cloud_rainbow", EquipCategory.WukongCloud, "Thất Sắc Tường Vân",     "Mây bảy sắc đổi màu theo từng nhịp bay!", 45000, 5, Color.FromArgb(255, 170, 220)));

            // THE GOAT'S COATS. They are on no sheet: their pictures are dyed when they are first looked at.
            Items.Add(new ShopItemDef(0, "goatfur_natural",  EquipCategory.GoatFur, "Hỏa Mao Nguyên Bản",    "Bộ lông lửa tự nhiên, đổi dáng theo từng sao.", 0, 0, Color.FromArgb(255, 160, 80)));
            Items.Add(new ShopItemDef(1, "goatfur_sakura",   EquipCategory.GoatFur, "Anh Đào Linh Dương",    "Lông hồng hoa đào, sừng vàng hồng dịu mắt.", 250, 1, Color.FromArgb(255, 150, 198)));
            Items.Add(new ShopItemDef(2, "goatfur_gold",     EquipCategory.GoatFur, "Hoàng Kim Dương",       "Lông vàng ròng lấp lánh, cặp sừng đỏ son.", 400, 2, Color.FromArgb(255, 212, 80)));
            Items.Add(new ShopItemDef(3, "goatfur_jade",     EquipCategory.GoatFur, "Ngọc Bích Linh Dương",  "Lông xanh ngọc, linh khí trôi trong thân.", 2500, 3, Color.FromArgb(70, 232, 180)));
            Items.Add(new ShopItemDef(4, "goatfur_ice",      EquipCategory.GoatFur, "Hàn Băng Dương",        "Lông băng lam phủ sương, cặp sừng pha lê.", 6500, 4, Color.FromArgb(110, 210, 255)));
            Items.Add(new ShopItemDef(5, "goatfur_violet",   EquipCategory.GoatFur, "Tử Tinh Ngân Hà Dương", "Lông tím ngân hà, sao lấp lánh khắp mình.", 15000, 5, Color.FromArgb(200, 130, 255)));
            Items.Add(new ShopItemDef(6, "goatfur_snow",     EquipCategory.GoatFur, "Bạch Ngọc Linh Dương",  "Lông trắng như tuyết, râu ngà, sừng vàng.", 35000, 6, Color.FromArgb(232, 238, 250)));
            Items.Add(new ShopItemDef(7, "goatfur_thunder",  EquipCategory.GoatFur, "Lôi Giác Dương",        "Lông xanh thẳm, cặp sừng vàng phóng tia sét!", 50000, 7, Color.FromArgb(120, 170, 255)));
            Items.Add(new ShopItemDef(8, "goatfur_obsidian", EquipCategory.GoatFur, "Hắc Diệm Ma Dương",     "Lông đen nứt ánh dung nham, sừng nung đỏ!", 75000, 8, Color.FromArgb(255, 160, 60)));
            Items.Add(new ShopItemDef(9, "goatfur_rainbow",  EquipCategory.GoatFur, "Thất Sắc Thần Dương",   "Bảy sắc cầu vồng lưu chuyển khắp bộ lông.", 160000, 9, Color.FromArgb(255, 145, 215)));

            NamePhoenixGear();
            NameWukongGear();
        }

        private static readonly EquipCategory[] DragonCategories = new EquipCategory[]
        {
            EquipCategory.Skin, EquipCategory.Breath, EquipCategory.Armor, EquipCategory.Robe,
            EquipCategory.Hat, EquipCategory.Eyes, EquipCategory.Whiskers, EquipCategory.Claws
        };

        private static readonly EquipCategory[] PhoenixCategories = new EquipCategory[]
        {
            EquipCategory.PhoenixPlumage, EquipCategory.Breath, EquipCategory.PhoenixArmor, EquipCategory.Robe,
            EquipCategory.PhoenixCrown, EquipCategory.Eyes, EquipCategory.Whiskers, EquipCategory.Claws
        };

        private static readonly EquipCategory[] GoatCategories = new EquipCategory[] { EquipCategory.GoatFur, EquipCategory.Breath };

        private static readonly EquipCategory[] BreathOnly = new EquipCategory[] { EquipCategory.Breath };

        private static readonly EquipCategory[] WukongCategories = new EquipCategory[]
        {
            EquipCategory.WukongOutfit, EquipCategory.Breath, EquipCategory.WukongCrown, EquipCategory.Robe,
            EquipCategory.Eyes, EquipCategory.WukongCloud
        };

        // What a mascot can wear. The phoenix, the goat and Ngộ Không have some kinds of their own; the rest they share with the dragon.
        public static EquipCategory[] GetCategories(MascotKind kind)
        {
            return kind == MascotKind.Phoenix ? PhoenixCategories : kind == MascotKind.Dragon ? DragonCategories : kind == MascotKind.Wukong ? WukongCategories
                : kind == MascotKind.Goat ? GoatCategories : BreathOnly;
        }

        public static bool IsWornBy(EquipCategory cat, MascotKind kind)
        {
            return Array.IndexOf(GetCategories(kind), cat) >= 0;
        }

        // Shared gear sits differently on the phoenix, so it has its own names there. Not listed: the texts fit both.
        private static readonly Dictionary<string, string[]> PhoenixTexts = new Dictionary<string, string[]>();
        private static void On(string id, string name, string description) { PhoenixTexts[id] = new string[] { name, description }; }

        private static void NamePhoenixGear()
        {

            On("robe_none", "Không khoác lụa", "Để lộ trọn đôi cánh và bộ đuôi.");
            On("robe_red", "Hồng Vân Phi Phong", "Đôi dải lụa đỏ thêu vàng tung bay sau lưng.");
            On("robe_emperor", "Hoàng Lăng Phượng Bào", "Cổ áo và dải lụa vàng kim của bậc đế vương!");
            On("robe_jade", "Bích Ngọc Vũ Y", "Dải lụa ngọc bích nhẹ như sương tiên giới.");
            On("robe_astral", "Tinh Không Vũ Y", "Dải lụa tím ngân hà lấm tấm sao băng!");

            On("eye_default", "Mắt Hổ Phách", "Ánh mắt hổ phách (nhắm khi ngủ ở tổ).");
            On("whisker_default", "Mào Lông Tự Nhiên", "Mào lông vũ vốn có của phượng hoàng.");
            On("whisker_flame", "Mào Lửa Xích Viêm", "Ba dải mào lửa cháy dài phía sau đầu.");
            On("whisker_jade", "Mào Ngọc Bích Tiên", "Ba dải mào lục bảo phát sáng dịu mắt.");
            On("whisker_lightning", "Mào Lôi Điện", "Ba dải mào hóa thành chuỗi sét giật!");
            On("whisker_galaxy", "Mào Dải Ngân Hà", "Ba dải mào siêu dài lưu chuyển ánh sao!");
            On("claw_default", "Vuốt Vàng Tự Nhiên", "Đôi vuốt vàng sắc bén tự nhiên.");
            On("claw_flame", "Vuốt Lửa Xích Viêm", "Đôi chân bọc lửa đỏ rực quanh móng vuốt!");
            On("claw_frost", "Vuốt Hàn Băng", "Móng vuốt kết hoa băng tinh thể phát sáng.");
            On("claw_thunder", "Vuốt Lôi Châu", "Đôi chân quắp Lôi Châu phóng tia sét!");
            On("claw_sovereign", "Vuốt Phượng Châu Đế Tôn", "Đôi chân quắp Phượng Châu hoàng kim!");
        }

        // The same for Ngộ Không: what is fire for the others is a staff in his hands.
        private static readonly Dictionary<string, string[]> WukongTexts = new Dictionary<string, string[]>();
        private static void OnWukong(string id, string name, string description) { WukongTexts[id] = new string[] { name, description }; }

        private static void NameWukongGear()
        {
            OnWukong("breath_ember", "Thiết Bổng Theo Sao", "Từ gậy gỗ của Thạch Hầu đến gậy vàng của Đại Thánh.");
            OnWukong("breath_crimson", "Hỏa Diệm Thần Bổng", "Gậy sơn son đầu dung nham, mỗi đòn cuốn theo lửa.");
            OnWukong("breath_frost", "Hàn Băng Côn", "Gậy băng tinh, côn khí mang gai băng buốt giá.");
            OnWukong("breath_jade", "Thanh Long Bổng", "Gậy ngọc bích có rồng vàng quấn quanh.");
            OnWukong("breath_lightning", "Lôi Đình Côn", "Gậy thép lam, mỗi đòn đánh ra tia sét.");
            OnWukong("breath_cosmic", "Định Hải Thần Châm", "Gậy tinh hà trấn biển, côn khí rắc đầy sao!");
            OnWukong("breath_volt_azure", "Thanh Lôi Côn", "Gậy lam thép xanh, mỗi đòn đâm ra tia sét lam.");
            OnWukong("breath_volt_twin", "Kim Lôi Song Long Bổng", "Gậy vàng ròng, sét vàng chạy quanh hai đầu.");
            OnWukong("breath_volt_blood", "Huyết Lôi Ma Bổng", "Gậy đỏ rực, đòn nào cũng xé ra sét đỏ!");
            OnWukong("breath_volt_heaven", "Thiên Kiếp Thần Châm", "Gậy tím mang thần lôi của thiên kiếp!");
            OnWukong("robe_none", "Không khoác áo", "Để lộ trọn bộ giáp sau lưng.");
            OnWukong("robe_red", "Hồng Vân Chiến Bào", "Áo choàng đỏ thêu mây vàng tung bay sau lưng.");
            OnWukong("robe_emperor", "Tề Thiên Hoàng Bào", "Áo choàng vàng kim của Tề Thiên Đại Thánh!");
            OnWukong("robe_jade", "Bích Ngọc Tiên Bào", "Áo choàng ngọc bích nhẹ như sương tiên giới.");
            OnWukong("robe_astral", "Tinh Không Thần Bào", "Áo choàng tím ngân hà lấm tấm sao băng!");
            OnWukong("eye_default", "Mắt Tự Nhiên", "Ánh mắt sắc của Mỹ Hầu Vương.");
            OnWukong("eye_fire", "Hỏa Nhãn Kim Tinh", "Luyện trong lò Bát Quái, nhìn thấu yêu ma!");
        }

        private static string[] OwnTexts(ShopItemDef item, MascotKind kind)
        {
            string[] t = null;
            if (kind == MascotKind.Phoenix) PhoenixTexts.TryGetValue(item.Id, out t);
            else if (kind == MascotKind.Wukong) WukongTexts.TryGetValue(item.Id, out t);
            return t;
        }

        public static string NameFor(ShopItemDef item, MascotKind kind)
        {
            string[] t = OwnTexts(item, kind);
            return t != null ? t[0] : item.Name;
        }

        public static string DescriptionFor(ShopItemDef item, MascotKind kind)
        {
            string[] t = OwnTexts(item, kind);
            return t != null ? t[1] : item.Description;
        }

        public static ShopItemDef Find(string id)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Id == id) return Items[i];
            }
            return null;
        }

        public static List<ShopItemDef> GetByCategory(EquipCategory cat)
        {
            List<ShopItemDef> res = new List<ShopItemDef>();
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Category == cat) res.Add(Items[i]);
            }
            return res;
        }

        // The item whose picture stands on the category's tab.
        public static string GetCategoryRepresentativeId(EquipCategory cat)
        {
            switch (cat)
            {
                case EquipCategory.Skin:           return "skin_gold";
                case EquipCategory.Breath:         return "breath_crimson";
                case EquipCategory.Armor:          return "armor_gold";
                case EquipCategory.Robe:           return "robe_emperor";
                case EquipCategory.Hat:            return "hat_emperor";
                case EquipCategory.Eyes:           return "eye_fire";
                case EquipCategory.Whiskers:       return "whisker_flame";
                case EquipCategory.Claws:          return "claw_sovereign";
                case EquipCategory.PhoenixPlumage: return "plume_ice";
                case EquipCategory.PhoenixArmor:   return "wingarmor_gold";
                case EquipCategory.WukongOutfit:   return "wk_outfit_gold";
                case EquipCategory.WukongCrown:    return "wk_crown_phoenix";
                case EquipCategory.WukongCloud:    return "wk_cloud_gold";
                case EquipCategory.GoatFur:        return "goatfur_ice";
                default:                           return "plumecrown_gold";
            }
        }

        public static string GetCategoryTitle(EquipCategory cat, MascotKind kind)
        {
            bool bird = kind == MascotKind.Phoenix;
            switch (cat)
            {
                case EquipCategory.Skin:     return "Skin";
                case EquipCategory.Breath:   return kind == MascotKind.Wukong ? "Thiết bổng" : kind == MascotKind.Raven ? "Liềm trăng" : kind == MascotKind.Demon ? "Song đao" : "Phun lửa";
                case EquipCategory.Armor:    return "Áo giáp";
                case EquipCategory.Robe:     return bird ? "Dải lụa" : "Áo choàng";
                case EquipCategory.Hat:      return "Mũ";
                case EquipCategory.Eyes:     return "Mắt";
                case EquipCategory.Whiskers: return bird ? "Mào" : "Râu";
                case EquipCategory.Claws:    return "Móng vuốt";
                case EquipCategory.PhoenixPlumage: return "Bộ lông";
                case EquipCategory.PhoenixArmor:   return "Áo giáp";
                case EquipCategory.PhoenixCrown:   return "Vương miện";
                case EquipCategory.WukongOutfit:   return "Chiến giáp";
                case EquipCategory.WukongCrown:    return "Kim cô, mũ";
                case EquipCategory.WukongCloud:    return "Mây";
                case EquipCategory.GoatFur:        return "Bộ lông";
                default: return cat.ToString();
            }
        }
    }

    internal struct DragonVisualLoadout
    {
        public int PaletteIdx;      // colours of the dragon: its skin, or those of its star
        public int SkinCode;        // the skin that is worn, 0 = the natural colours of the star
        public int BreathCode;
        public int ArmorCode;
        public int RobeCode;
        public int HatCode;
        public int EyeCode;
        public int WhiskerCode;
        public int ClawCode;
        public int CloudCode;       // what Ngộ Không rides on

        // What this mascot shows of everything the user has equipped.
        public static DragonVisualLoadout FromDictionary(Dictionary<EquipCategory, string> map, RealmInfo realm, MascotKind kind)
        {
            bool bird = kind == MascotKind.Phoenix, ape = kind == MascotKind.Wukong;
            DragonVisualLoadout l = new DragonVisualLoadout();
            l.PaletteIdx = realm.DefaultPaletteIndex;

            EquipCategory coat = bird ? EquipCategory.PhoenixPlumage : ape ? EquipCategory.WukongOutfit : kind == MascotKind.Goat ? EquipCategory.GoatFur : EquipCategory.Skin;
            ShopItemDef sSkin = GetFromMap(map, coat);
            if (sSkin != null && sSkin.VisualCode >= 0) l.SkinCode = sSkin.VisualCode;
            if (coat == EquipCategory.Skin && sSkin != null && sSkin.VisualCode >= 0) l.PaletteIdx = sSkin.VisualCode;

            ShopItemDef sBreath = GetFromMap(map, EquipCategory.Breath);
            l.BreathCode = (sBreath != null) ? sBreath.VisualCode : 0;

            ShopItemDef sArmor = GetFromMap(map, bird ? EquipCategory.PhoenixArmor : EquipCategory.Armor);
            l.ArmorCode = (sArmor != null) ? sArmor.VisualCode : 0;

            ShopItemDef sRobe = GetFromMap(map, EquipCategory.Robe);
            l.RobeCode = (sRobe != null) ? sRobe.VisualCode : 0;

            ShopItemDef sHat = GetFromMap(map, bird ? EquipCategory.PhoenixCrown : ape ? EquipCategory.WukongCrown : EquipCategory.Hat);
            l.HatCode = (sHat != null) ? sHat.VisualCode : 0;

            ShopItemDef sEye = GetFromMap(map, EquipCategory.Eyes);
            l.EyeCode = (sEye != null) ? sEye.VisualCode : 0;

            ShopItemDef sWhisk = GetFromMap(map, EquipCategory.Whiskers);
            l.WhiskerCode = (sWhisk != null) ? sWhisk.VisualCode : 0;

            ShopItemDef sClaw = GetFromMap(map, EquipCategory.Claws);
            l.ClawCode = (sClaw != null) ? sClaw.VisualCode : 0;

            ShopItemDef sCloud = GetFromMap(map, EquipCategory.WukongCloud);
            l.CloudCode = (sCloud != null) ? sCloud.VisualCode : 0;

            return l;
        }

        private static ShopItemDef GetFromMap(Dictionary<EquipCategory, string> map, EquipCategory cat)
        {
            string id;
            if (map != null && map.TryGetValue(cat, out id))
            {
                return ShopCatalog.Find(id);
            }
            return null;
        }
    }

    // =========================================================================
    // CELESTIAL DRAGON GROWTH TABLE (1 STAR -> 5 STARS, UNIFIED WITH PHOENIX!)
    // =========================================================================
    internal sealed class DragonStage
    {
        public readonly int Star;
        public readonly long RequiredExp;     // inputs collected while the dragon is the active mascot
        public readonly float Scale;          // body size from small fledgling (1★) to colossal sovereign (5★)
        public readonly int SpineCount;       // body length in spine joints (short nimble 18 -> nine-bend 49)
        public readonly float HeadRatio;      // cute oversized baby head (1.20x at 1★) -> heroic 1.00x
        public readonly float BodyThickRatio; // slender baby torso (0.84x at 1★) -> muscular 1.10x at 5★
        public readonly float WhiskerRatio;   // short baby whiskers (0.50x) -> sweeping celestial whiskers (1.36x)
        public readonly int NaturalHatCode;   // natural diadem/crown awakened at 4★..5★ (overridden by shop hat)
        public readonly int NaturalArmorCode; // natural golden regalia awakened at 5★ (overridden by shop armor)
        public readonly int HaloTier;         // 0 = none, 1 = sacred rune halo (4★), 2 = double sun-god halo (5★)
        public readonly int OrbitPearls;      // orbiting dragon pearls (2 at 4★, 3 at 5★)
        public readonly bool HasJawPearl;     // floating luminous Dragon Pearl below jaw (3★+)
        public readonly float DamageReduction;// PvP "Long Lân Hộ Thể" passive damage reduction (6% -> 26%)
        public readonly RealmInfo Look;

        public DragonStage(
            int star, long requiredExp, float scale, int spineCount,
            float headRatio, float bodyThickRatio, float whiskerRatio,
            int naturalHat, int naturalArmor, int haloTier, int orbitPearls, bool hasJawPearl,
            float dmgRed, int paletteIdx, string name, Color primary, Color glow)
        {
            Star = star;
            RequiredExp = requiredExp;
            Scale = scale;
            SpineCount = spineCount;
            HeadRatio = headRatio;
            BodyThickRatio = bodyThickRatio;
            WhiskerRatio = whiskerRatio;
            NaturalHatCode = naturalHat;
            NaturalArmorCode = naturalArmor;
            HaloTier = haloTier;
            OrbitPearls = orbitPearls;
            HasJawPearl = hasJawPearl;
            DamageReduction = dmgRed;
            Look = new RealmInfo(star - 1, star, name, paletteIdx, primary, glow, spineCount);
        }
    }

    internal static class DragonCatalog
    {
        public const int MaxStar = 5;

        public static readonly DragonStage[] Stages = new DragonStage[]
        {
            new DragonStage(1, 0,     0.50f, 18, 1.20f, 0.84f, 0.50f, 0, 0, 0, 0, false, 0.06f, 0, "Ấu Long Sơ Khai",      Color.FromArgb(255, 175, 95),  Color.FromArgb(255, 218, 140)),
            new DragonStage(2, 1500,  0.63f, 25, 1.08f, 0.93f, 0.76f, 0, 0, 0, 0, false, 0.10f, 1, "Tiểu Hỏa Long",        Color.FromArgb(255, 110, 62),  Color.FromArgb(255, 185, 95)),
            new DragonStage(3, 8000,  0.77f, 33, 1.00f, 1.00f, 1.00f, 0, 0, 0, 0, true,  0.15f, 5, "Xích Viễm Linh Long",  Color.FromArgb(255, 148, 52),  Color.FromArgb(255, 215, 90)),
            new DragonStage(4, 30000, 0.91f, 41, 1.00f, 1.04f, 1.18f, 1, 0, 1, 2, true,  0.20f, 2, "Hoàng Kim Thiên Long", Color.FromArgb(255, 216, 72),  Color.FromArgb(255, 244, 145)),
            new DragonStage(5, 90000, 1.06f, 49, 1.00f, 1.10f, 1.36f, 4, 2, 2, 3, true,  0.26f, 2, "Thái Cổ Chí Tôn Long", Color.FromArgb(255, 230, 95),  Color.FromArgb(255, 125, 55))
        };

        public static DragonStage Get(int star)
        {
            return Stages[Math.Max(1, Math.Min(MaxStar, star)) - 1];
        }

        public static int StarForExp(long exp)
        {
            int star = 1;
            while (star < MaxStar && exp >= Stages[star].RequiredExp) star++;
            return star;
        }

        public static int StarForLevel(int level)
        {
            return StarForExp(DragonStateData.GetRequiredExpForLevel(Math.Max(1, level)));
        }

        public static float Progress01(long exp)
        {
            int star = StarForExp(exp);
            if (star >= MaxStar) return 1f;
            long from = Get(star).RequiredExp;
            long to = Get(star + 1).RequiredExp;
            return Math.Max(0f, Math.Min(1f, (float)(exp - from) / (float)(to - from)));
        }

        // Grows smoothly with every input within the current star, then leaps to the next morphology on star-up!
        public static float ScaleForExp(long exp)
        {
            int star = StarForExp(exp);
            if (star >= MaxStar)
            {
                float bonus = Math.Min(0.14f, (float)Math.Sqrt(Math.Max(0L, exp - Get(MaxStar).RequiredExp) / 250000.0) * 0.14f);
                return Get(star).Scale + bonus;
            }
            float a = Get(star).Scale, b = Get(star + 1).Scale;
            return a + (b - a) * 0.55f * Progress01(exp);
        }
    }

    internal sealed class RealmInfo
    {
        public int RealmIndex;
        public int MinLevel;
        public string Name;
        public int DefaultPaletteIndex;
        public Color PrimaryColor;
        public Color GlowColor;
        public int SpineCount;

        public RealmInfo(int idx, int minLv, string name, int paletteIdx, Color primary, Color glow, int spineCount)
        {
            RealmIndex = idx;
            MinLevel = minLv;
            Name = name;
            DefaultPaletteIndex = paletteIdx;
            PrimaryColor = primary;
            GlowColor = glow;
            SpineCount = spineCount;
        }
    }

    internal sealed class DragonStateData
    {
        public long VaultSequence = 0;
        public string PlayerUid = "";
        public string PlayerNickname = "";
        public bool EphemeralQaMode = false;

        public long TotalClicks = 0;
        public long TotalKeys = 0;
        public long TodayClicks = 0;
        public long TodayKeys = 0;
        public string TodayDateStr = "";
        public long SpentPoints = 0;

        public MascotKind ActiveMascot = MascotKind.Dragon;
        public long PhoenixExp = 0;             // grows only while the phoenix is the active mascot
        public long GoatExp = 0;                // the same for the goat
        public long PikachuExp = 0;             // for Pikachu
        public long WukongExp = 0;              // and for Ngộ Không
        public long RavenExp = 0;               // and for Biên PT
        public long DemonExp = 0;               // and for Quỷ Vương

        // The star form each mascot rides out in, indexed by MascotKind. Off: always the highest star it has reached.
        public readonly bool[] PickStarOn = new bool[MascotCatalog.All.Length];
        public readonly int[] PickedStar = new int[MascotCatalog.All.Length];       // 0 = nothing picked yet

        public bool FollowMouseMode = true;
        public bool MiddleDragFireEnabled = true;
        public bool NestHidden = false;
        public bool ShowHudAlways = true;       // false => "Chỉ có tổ" (hides score plaque below Cloud Nest!)
        public bool ShopCompactMode = false;    // true => Ô nhỏ bên cạnh, false => Mở to toàn cửa sổ
        public float IdleReturnSeconds = 4.0f;
        public float SpeedMultiplier = 1.0f;
        public float UserDragonScale = 1.0f;
        public bool InRoom;                     // not saved: together with friends the level decides the size, not UserDragonScale
        public float NestScale = 1.0f;
        public byte DragonOpacity = 255;
        public int TargetFpsMode = 0;           // 0 = every monitor refresh (max smoothness), 1+ = power saving 60 FPS
        public int LiveMeasuredFps = 0;         // runtime only: frames shown per second
        public int LiveMonitorHz = 60;          // runtime only: refresh rate of the monitor the mascot is on

        public int NestX = int.MinValue;
        public int NestY = int.MinValue;
        public int OrbX = int.MinValue;
        public int OrbY = int.MinValue;

        public readonly HashSet<string> OwnedItems = new HashSet<string>();
        public readonly Dictionary<EquipCategory, string> Equipped = new Dictionary<EquipCategory, string>();

        // A gift code that lets the user wear things it does not own for a while.
        public string TrialCode = "";                                               // "" = no trial
        public long TrialEndUtc = 0;                                                // both in UTC ticks
        public long TrialClockUtc = 0;                                              // the time when the trial was last looked at
        public readonly HashSet<string> UsedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<EquipCategory, string> WornBeforeTrial = new Dictionary<EquipCategory, string>();

        public static readonly RealmInfo[] Realms = new RealmInfo[]
        {
            new RealmInfo(0, 1,  "Ấu Long Sơ Khai",         0, Color.FromArgb(255, 115, 85),  Color.FromArgb(255, 175, 95),  24),
            new RealmInfo(1, 5,  "Xích Hỏa Linh Long",      1, Color.FromArgb(255, 75,  45),  Color.FromArgb(255, 155, 40),  29),
            new RealmInfo(2, 12, "Hoàng Kim Giao Long",     2, Color.FromArgb(255, 215, 70),  Color.FromArgb(255, 240, 140), 34),
            new RealmInfo(3, 22, "Ngọc Bích Thiên Long",    3, Color.FromArgb(65,  235, 185), Color.FromArgb(145, 255, 225), 38),
            new RealmInfo(4, 35, "Hàn Băng Tuyệt Thế Long", 6, Color.FromArgb(95,  225, 255), Color.FromArgb(185, 245, 255), 42),
            new RealmInfo(5, 50, "Tử Kim Tinh Hà Long",     4, Color.FromArgb(195, 110, 255), Color.FromArgb(120, 235, 255), 45),
            new RealmInfo(6, 70, "Hắc Kim Ma Thần Long",    7, Color.FromArgb(255, 195, 70),  Color.FromArgb(255, 120, 45),  47),
            new RealmInfo(7, 90, "Thái Cổ Chí Tôn Long",    5, Color.FromArgb(255, 225, 85),  Color.FromArgb(255, 95,  65),  50)
        };

        public DragonStateData()
        {
            TodayDateStr = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            foreach (ShopItemDef item in ShopCatalog.Items)
            {
                if (item.Cost == 0)
                {
                    OwnedItems.Add(item.Id);
                    if (!Equipped.ContainsKey(item.Category))
                        Equipped[item.Category] = item.Id;
                }
            }
        }

        public void EnsureTodayDate()
        {
            string nowStr = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (TodayDateStr != nowStr)
            {
                TodayDateStr = nowStr;
                TodayClicks = 0;
                TodayKeys = 0;
            }
        }

        // Unified Total Interaction Score (Clicks + Keystrokes merged into 1 single total!)
        public long TotalExp
        {
            get { return Math.Max(0L, TotalClicks + TotalKeys); }
        }

        // Every mascot earns EXP while it is deployed; the dragon owns all inputs the others did not earn,
        // so everything typed before they existed counts for it.
        public long DragonExp
        {
            get
            {
                long others = Math.Max(0L, PhoenixExp) + Math.Max(0L, GoatExp) + Math.Max(0L, PikachuExp) + Math.Max(0L, WukongExp) + Math.Max(0L, RavenExp) + Math.Max(0L, DemonExp);
                return Math.Max(0L, TotalExp - others);
            }
        }

        public long TodayTotal
        {
            get { return Math.Max(0L, TodayClicks + TodayKeys); }
        }

        public long AvailablePoints
        {
            get { return Math.Max(0L, TotalExp - SpentPoints); }
        }

        public static long GetRequiredExpForLevel(int level)
        {
            if (level <= 1) return 0L;
            return (long)Math.Round(300.0 * Math.Pow(level - 1, 1.85));
        }

        public const int MaxLevel = 200;

        public static int GetLevelForExp(long exp)
        {
            int lv = 1;
            while (lv < MaxLevel && exp >= GetRequiredExpForLevel(lv + 1)) lv++;
            return lv;
        }

        // Every mascot has its own EXP, and with it its own level. While a gift code lends stars it has at least
        // the EXP of that one; what it has earned itself does not change.
        public long GetMascotExp(MascotKind kind)
        {
            long own = GetOwnExp(kind);
            return LentStar > 0 ? Math.Max(own, MascotCatalog.GetRequiredExp(kind, LentStar)) : own;
        }

        public bool IsStarLent(MascotKind kind)
        {
            return GetMascotExp(kind) != GetOwnExp(kind);
        }

        public long GetOwnExp(MascotKind kind)
        {
            switch (kind)
            {
                case MascotKind.Phoenix: return PhoenixExp;
                case MascotKind.Goat: return GoatExp;
                case MascotKind.Pikachu: return PikachuExp;
                case MascotKind.Wukong: return WukongExp;
                case MascotKind.Raven: return RavenExp;
                case MascotKind.Demon: return DemonExp;
                default: return DragonExp;
            }
        }

        public int GetMascotLevel(MascotKind kind)
        {
            return GetLevelForExp(GetMascotExp(kind));
        }

        public int GetActiveLevel()
        {
            return GetMascotLevel(ActiveMascot);
        }

        // The level it has in that star, or the nearest one it had or will have there.
        public int GetLevelInStar(MascotKind kind, int star)
        {
            int from = GetLevelForExp(MascotCatalog.GetRequiredExp(kind, star));
            int to = star >= MascotCatalog.MaxStar ? MaxLevel : GetLevelForExp(MascotCatalog.GetRequiredExp(kind, star + 1) - 1);
            return Math.Max(from, Math.Min(to, GetMascotLevel(kind)));
        }

        public float GetMascotLevelProgress01(MascotKind kind)
        {
            long exp = GetMascotExp(kind);
            int lv = GetLevelForExp(exp);
            if (lv >= MaxLevel) return 1f;
            long from = GetRequiredExpForLevel(lv);
            long span = Math.Max(1L, GetRequiredExpForLevel(lv + 1) - from);
            return Math.Max(0f, Math.Min(1f, (float)(exp - from) / (float)span));
        }

        public RealmInfo GetCurrentRealm()
        {
            return DragonCatalog.Get(GetFormStar(MascotKind.Dragon)).Look;
        }

        public float GetNaturalLevelScale()
        {
            return DragonCatalog.ScaleForExp(GetMascotExp(MascotKind.Dragon));
        }

        public float GetEffectiveDragonScale()
        {
            return Math.Max(0.22f, Math.Min(2.40f, GetNaturalLevelScale() * UserDragonScale));
        }

        // ---- Active mascot: name, colors, progress and size used by the desktop windows ----
        public void AddMascotExp()
        {
            if (ActiveMascot == MascotKind.Phoenix) PhoenixExp++;
            else if (ActiveMascot == MascotKind.Goat) GoatExp++;
            else if (ActiveMascot == MascotKind.Pikachu) PikachuExp++;
            else if (ActiveMascot == MascotKind.Wukong) WukongExp++;
            else if (ActiveMascot == MascotKind.Raven) RavenExp++;
            else if (ActiveMascot == MascotKind.Demon) DemonExp++;
        }

        public int GetDragonStar()
        {
            return GetMascotStar(MascotKind.Dragon);
        }

        public int GetPhoenixStar()
        {
            return GetMascotStar(MascotKind.Phoenix);
        }

        public int GetMascotStar(MascotKind kind)
        {
            return MascotCatalog.StarForExp(kind, GetMascotExp(kind));
        }

        // The form shown on the desktop: the picked star, but never above the one it has reached.
        // It changes looks and size only; strength in the arena follows GetMascotStar.
        public int GetFormStar(MascotKind kind)
        {
            int reached = GetMascotStar(kind), picked = PickedStar[(int)kind];
            return PickStarOn[(int)kind] && picked >= 1 ? Math.Min(picked, reached) : reached;
        }

        public void SetPickStarOn(MascotKind kind, bool on)
        {
            if (on && PickedStar[(int)kind] < 1) PickedStar[(int)kind] = GetMascotStar(kind);
            PickStarOn[(int)kind] = on;
        }

        // Someone who rides out in the highest form wants the new one after an evolution.
        public void FollowEvolution(MascotKind kind, int oldStar, int newStar)
        {
            if (PickedStar[(int)kind] == oldStar) PickedStar[(int)kind] = newStar;
        }

        // "5★", or "3★/5★" while a lower form is out.
        public string GetStarText(MascotKind kind)
        {
            int form = GetFormStar(kind), reached = GetMascotStar(kind);
            return form == reached ? reached + "★" : form + "★/" + reached + "★";
        }

        // In the arena the goat, Pikachu and Ngộ Không have the strength of a dragon of their own star.
        public int GetBattleDragonStar()
        {
            return GetMascotStar(ActiveMascot == MascotKind.Phoenix ? MascotKind.Dragon : ActiveMascot);
        }

        // Name and colors of a mascot in the form it rides out in.
        public RealmInfo GetMascotLook(MascotKind kind)
        {
            return GetMascotLookAt(kind, GetFormStar(kind));
        }

        // The same for any star, in the feathers or fur it wears.
        public RealmInfo GetMascotLookAt(MascotKind kind, int star)
        {
            return MascotCatalog.GetLook(kind, star, GetCoat(kind));
        }

        // Code of the feathers or fur it wears; 0 for the mascots that have neither.
        public int GetCoat(MascotKind kind)
        {
            return kind == MascotKind.Phoenix ? GetEquippedItem(EquipCategory.PhoenixPlumage).VisualCode
                : kind == MascotKind.Goat ? GetEquippedItem(EquipCategory.GoatFur).VisualCode : 0;
        }

        public RealmInfo GetActiveLook()
        {
            return GetMascotLook(ActiveMascot);
        }

        public string GetActiveTitle()
        {
            return string.Format("{0}★ {1} • Lv.{2}", GetFormStar(ActiveMascot), GetActiveLook().Name, GetMascotLevel(ActiveMascot));
        }

        public float GetActiveProgress01()
        {
            return MascotCatalog.Progress01(ActiveMascot, GetMascotExp(ActiveMascot));
        }

        public float GetActiveScale()
        {
            if (InRoom) return MascotCatalog.RoomScaleAt(ActiveMascot, GetActiveLevel());
            // A lower form is shown fully grown, as it was right before it evolved.
            long exp = GetMascotExp(ActiveMascot);
            int form = GetFormStar(ActiveMascot);
            if (form < GetMascotStar(ActiveMascot)) exp = MascotCatalog.GetRequiredExp(ActiveMascot, form + 1) - 1;
            return Math.Max(0.22f, Math.Min(2.40f, MascotCatalog.ScaleForExp(ActiveMascot, exp) * UserDragonScale));
        }

        public ShopItemDef GetEquippedItem(EquipCategory cat)
        {
            string id;
            if (Equipped.TryGetValue(cat, out id))
            {
                ShopItemDef found = ShopCatalog.Find(id);
                if (found != null) return found;
            }
            List<ShopItemDef> list = ShopCatalog.GetByCategory(cat);
            return list.Count > 0 ? list[0] : null;
        }

        // ---- Gear that is owned, and gear a gift code lends ----
        public bool Owns(ShopItemDef item)
        {
            return item.Cost == 0 || OwnedItems.Contains(item.Id);
        }

        public bool CanWear(ShopItemDef item)
        {
            return Owns(item) || (IsTrialActive && Array.IndexOf(GiftCodes.Find(TrialCode).Unlocks, item.Category) >= 0);
        }

        public void Wear(ShopItemDef item)
        {
            ShopItemDef worn = GetEquippedItem(item.Category);
            if (!Owns(item) && Owns(worn)) WornBeforeTrial[item.Category] = worn.Id;
            Equipped[item.Category] = item.Id;
        }

        // Takes off everything the user may not wear and puts back what it wore before, or else the free item.
        public void TakeOffForbiddenGear()
        {
            foreach (EquipCategory cat in Enum.GetValues(typeof(EquipCategory)))
            {
                string id;
                ShopItemDef worn = Equipped.TryGetValue(cat, out id) ? ShopCatalog.Find(id) : null;
                if (worn != null && CanWear(worn)) continue;
                ShopItemDef before = WornBeforeTrial.TryGetValue(cat, out id) ? ShopCatalog.Find(id) : null;
                Equipped[cat] = before != null && before.Category == cat && Owns(before) ? id : ShopCatalog.GetByCategory(cat)[0].Id;
            }
        }

        public bool IsTrialActive
        {
            get { return TrialEndUtc > TrialClockUtc && GiftCodes.Find(TrialCode) != null; }
        }

        public int LentStar         // 0 = none
        {
            get { return IsTrialActive ? GiftCodes.Find(TrialCode).LentStar : 0; }
        }

        public TimeSpan TrialLeft
        {
            get { return TimeSpan.FromTicks(Math.Max(0L, TrialEndUtc - TrialClockUtc)); }
        }

        // Turning the computer's clock back does not make a trial longer: its end moves back just as far.
        public void FollowTrialClock(DateTime utcNow)
        {
            if (utcNow.Ticks < TrialClockUtc) TrialEndUtc -= TrialClockUtc - utcNow.Ticks;
            TrialClockUtc = utcNow.Ticks;
        }

        public GiftResult Redeem(string typed, DateTime utcNow)
        {
            GiftCode gift = GiftCodes.Find(typed);
            if (gift == null) return GiftResult.Unknown;
            if (UsedCodes.Contains(gift.Code)) return GiftResult.AlreadyUsed;
            if (TrialCode != "") return GiftResult.TrialRunning;
            int[] reached = Array.ConvertAll(MascotCatalog.All, GetMascotStar);
            UsedCodes.Add(gift.Code);
            TrialCode = gift.Code;
            TrialClockUtc = utcNow.Ticks;
            TrialEndUtc = (utcNow + gift.Lasts).Ticks;
            for (int i = 0; i < reached.Length; i++) FollowEvolution(MascotCatalog.All[i], reached[i], GetMascotStar(MascotCatalog.All[i]));
            return GiftResult.Accepted;
        }

        public void EndTrial()
        {
            TrialCode = "";
            TrialEndUtc = 0;
            TakeOffForbiddenGear();
            WornBeforeTrial.Clear();
        }

        public DragonVisualLoadout GetActiveLoadout()
        {
            return GetLoadout(ActiveMascot);
        }

        // What one of the user's mascots wears, deployed or not.
        public DragonVisualLoadout GetLoadout(MascotKind kind)
        {
            return DragonVisualLoadout.FromDictionary(Equipped, GetCurrentRealm(), kind);
        }

        public void Load()
        {
            DragonSecurityVault.LoadSecureOrMigrate(this);
        }

        public void Save()
        {
            DragonSecurityVault.SaveSecure(this);
        }

        // For the regular autosave: encrypting takes a few hundred milliseconds and would freeze the mascot.
        public void SaveInBackground()
        {
            DragonSecurityVault.SaveSecureInBackground(this);
        }
    }

    internal sealed class DragonPaletteSprites : IDisposable
    {
        public Bitmap HeadAwake;
        public Bitmap HeadSleep;
        public Bitmap HeadRoar;
        public Bitmap Leg;
        public Bitmap BodyStrip;   // continuous texture: tail plume (left) -> body -> neck (right)

        public void Dispose()
        {
            if (HeadAwake != null) HeadAwake.Dispose();
            if (HeadSleep != null) HeadSleep.Dispose();
            if (HeadRoar != null) HeadRoar.Dispose();
            if (Leg != null) Leg.Dispose();
            if (BodyStrip != null) BodyStrip.Dispose();
        }
    }

    // Geometry of body_tier*.png (written by the asset build script into body_meta.cfg)
    internal static class BodyMeta
    {
        public static float TexW = 1600f;
        public static float TexH = 200f;
        public static float CenterY = 100f;     // body center line (tex px)
        public static float Thick = 70f;        // body thickness without fins (tex px)
        public static float PlumeLen = 400f;    // tail plume length from left edge (tex px)
        public static float JoinThick = 0.6f;   // plume thickness at join / body thickness

        public static void Load()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("body_meta.cfg"))
                {
                    if (s == null) return;
                    using (StreamReader r = new StreamReader(s))
                    {
                        string line;
                        while ((line = r.ReadLine()) != null)
                        {
                            int eq = line.IndexOf('=');
                            if (eq <= 0) continue;
                            string k = line.Substring(0, eq).Trim();
                            float v;
                            if (!float.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue;
                            if (k == "TexW") TexW = v;
                            else if (k == "TexH") TexH = v;
                            else if (k == "CenterY") CenterY = v;
                            else if (k == "Thick") Thick = v;
                            else if (k == "PlumeLen") PlumeLen = v;
                            else if (k == "JoinThick") JoinThick = v;
                        }
                    }
                }
            }
            catch { }
        }
    }

    // High-quality pre-scaled sprite cache: sprites are resized once with bicubic filtering,
    // then drawn 1:1 every frame, so they stay sharp at any dragon size.
    internal sealed class ScaledSpriteCache : IDisposable
    {
        private readonly Dictionary<long, Bitmap> _map = new Dictionary<long, Bitmap>();
        private readonly Dictionary<Bitmap, int> _ids = new Dictionary<Bitmap, int>();

        public Bitmap Get(Bitmap src, int w, int h)
        {
            if (src == null) return null;
            if (w < 2) w = 2;
            if (h < 2) h = 2;
            int id;
            if (!_ids.TryGetValue(src, out id))
            {
                id = _ids.Count + 1;
                _ids[src] = id;
            }
            long key = ((long)id << 40) | ((long)(uint)w << 20) | (long)(uint)h;
            Bitmap b;
            if (_map.TryGetValue(key, out b)) return b;
            if (_map.Count > 360) Clear();
            b = ResizeHq(src, w, h);
            _map[key] = b;
            return b;
        }

        public static Bitmap ResizeHq(Bitmap src, int w, int h)
        {
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            using (ImageAttributes ia = new ImageAttributes())
            {
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                ia.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
            }
            return b;
        }

        public static Bitmap ResizeAndSharpenArgb(Bitmap src, int w, int h, float amount)
        {
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            using (ImageAttributes ia = new ImageAttributes())
            {
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                ia.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
            }
            if (amount <= 0.01f || w < 6 || h < 6) return b;

            BitmapData bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int len = w * h;
                int[] srcPx = new int[len];
                int[] dstPx = new int[len];
                Marshal.Copy(bd.Scan0, srcPx, 0, len);
                Array.Copy(srcPx, dstPx, len);

                for (int y = 1; y < h - 1; y++)
                {
                    int row = y * w;
                    for (int x = 1; x < w - 1; x++)
                    {
                        int idx = row + x;
                        uint c = (uint)srcPx[idx];
                        uint a = c >> 24;
                        if (a < 24u) continue;

                        uint u = (uint)srcPx[idx - w];
                        uint d = (uint)srcPx[idx + w];
                        uint l = (uint)srcPx[idx - 1];
                        uint r = (uint)srcPx[idx + 1];

                        int cr = (int)((c >> 16) & 0xFFu);
                        int cg = (int)((c >> 8) & 0xFFu);
                        int cb = (int)(c & 0xFFu);

                        float avgR = (((u >> 16) & 0xFFu) + ((d >> 16) & 0xFFu) + ((l >> 16) & 0xFFu) + ((r >> 16) & 0xFFu)) * 0.25f;
                        float avgG = (((u >> 8) & 0xFFu) + ((d >> 8) & 0xFFu) + ((l >> 8) & 0xFFu) + ((r >> 8) & 0xFFu)) * 0.25f;
                        float avgB = ((u & 0xFFu) + (d & 0xFFu) + (l & 0xFFu) + (r & 0xFFu)) * 0.25f;

                        int nr = Math.Max(0, Math.Min(255, (int)Math.Round(cr + (cr - avgR) * amount)));
                        int ng = Math.Max(0, Math.Min(255, (int)Math.Round(cg + (cg - avgG) * amount)));
                        int nb = Math.Max(0, Math.Min(255, (int)Math.Round(cb + (cb - avgB) * amount)));

                        dstPx[idx] = (int)((a << 24) | ((uint)nr << 16) | ((uint)ng << 8) | (uint)nb);
                    }
                }
                Marshal.Copy(dstPx, 0, bd.Scan0, len);
            }
            finally
            {
                b.UnlockBits(bd);
            }
            return b;
        }

        public void Clear()
        {
            foreach (Bitmap b in _map.Values) b.Dispose();
            _map.Clear();
        }

        public void Dispose()
        {
            Clear();
        }
    }

    internal sealed class DragonAssetBundle : IDisposable
    {
        public Bitmap CloudNest;
        public readonly DragonPaletteSprites[] Palettes = new DragonPaletteSprites[9];
        private const int IconTiles = 56;       // 8 x 7 on each sheet
        private readonly Bitmap[] _dragonCards = new Bitmap[IconTiles], _dragonTabs = new Bitmap[IconTiles];
        private readonly Bitmap[] _phoenixCards = new Bitmap[IconTiles], _phoenixTabs = new Bitmap[IconTiles];
        private readonly Bitmap[] _wukongCards = new Bitmap[IconTiles], _wukongTabs = new Bitmap[IconTiles];
        private readonly Dictionary<int, PhoenixStageArt> _phoenix = new Dictionary<int, PhoenixStageArt>();
        private readonly Dictionary<int, Bitmap> _phoenixPortraits = new Dictionary<int, Bitmap>();
        private readonly Bitmap[] _dragonPortraits = new Bitmap[DragonCatalog.MaxStar];
        private readonly Dictionary<int, GoatStageArt> _goat = new Dictionary<int, GoatStageArt>();
        private readonly Dictionary<int, Bitmap> _goatPortraits = new Dictionary<int, Bitmap>();
        private readonly Bitmap[] _furCards = new Bitmap[GoatFur.Count], _furTabs = new Bitmap[GoatFur.Count];
        private readonly Bitmap[] _pikachuPortraits = new Bitmap[PikachuCatalog.MaxStar];
        private readonly Dictionary<int, PikachuStageArt> _pikachu = new Dictionary<int, PikachuStageArt>();
        private readonly Bitmap[] _wukongPortraits = new Bitmap[WukongCatalog.MaxStar], _wukongFaces = new Bitmap[WukongCatalog.MaxStar];
        private readonly Bitmap[] _ravenPortraits = new Bitmap[RavenCatalog.MaxStar], _ravenFaces = new Bitmap[RavenCatalog.MaxStar];
        private readonly Bitmap[] _demonPortraits = new Bitmap[DemonCatalog.MaxStar], _demonFaces = new Bitmap[DemonCatalog.MaxStar];

        // Small full-body picture of the dragon at a given star (1★..5★), for cards and star tiles.
        public Bitmap GetDragonPortrait(int star)
        {
            int idx = Math.Max(1, Math.Min(DragonCatalog.MaxStar, star)) - 1;
            if (_dragonPortraits[idx] == null)
            {
                try { _dragonPortraits[idx] = AssetLoader.LoadPng("dragon_portrait_" + (idx + 1) + ".png"); }
                catch { _dragonPortraits[idx] = Palettes[DragonCatalog.Get(idx + 1).Look.DefaultPaletteIndex].HeadAwake; }
            }
            return _dragonPortraits[idx];
        }

        // Small picture of the whole bird in the given feathers, for cards and star tiles.
        public Bitmap GetPhoenixPortrait(int star, int plumage)
        {
            star = Math.Max(1, Math.Min(PhoenixCatalog.MaxStar, star));
            int key = star * 100 + plumage;
            Bitmap portrait;
            if (!_phoenixPortraits.TryGetValue(key, out portrait))
            {
                using (Bitmap natural = AssetLoader.LoadPng("phoenix_portrait_" + star + ".png"))
                    portrait = SkinStyle.Recolour(natural, plumage);
                _phoenixPortraits[key] = portrait;
            }
            return portrait;
        }

        // The user's own mascot at any star, in the feathers or fur it wears.
        public Bitmap GetPortrait(DragonStateData state, MascotKind kind, int star)
        {
            return GetPortrait(kind, star, state.GetCoat(kind));
        }

        // Anybody's mascot. coat: code of its feathers or fur, of no meaning for the others.
        public Bitmap GetPortrait(MascotKind kind, int star, int coat)
        {
            switch (kind)
            {
                case MascotKind.Phoenix: return GetPhoenixPortrait(star, coat);
                case MascotKind.Goat: return GetGoatPortrait(star, coat);
                case MascotKind.Pikachu: return GetPikachuPortrait(star);
                case MascotKind.Wukong: return GetWukongPortrait(star);
                case MascotKind.Raven: return GetRavenPortrait(star);
                case MascotKind.Demon: return GetDemonPortrait(star);
                default: return GetDragonPortrait(star);
            }
        }

        public Bitmap GetGoatPortrait(int star, int fur)
        {
            star = Math.Max(1, Math.Min(GoatCatalog.MaxStar, star));
            fur = GoatFur.Clamp(fur);
            int key = star * 100 + fur;
            Bitmap portrait;
            if (!_goatPortraits.TryGetValue(key, out portrait))
            {
                portrait = AssetLoader.LoadPng("goat_portrait_" + star + ".png");
                if (fur > 0) using (Bitmap natural = portrait) portrait = GoatFur.Portrait(natural, fur);
                _goatPortraits[key] = portrait;
            }
            return portrait;
        }

        public Bitmap GetPikachuPortrait(int star)
        {
            int idx = Math.Max(1, Math.Min(PikachuCatalog.MaxStar, star)) - 1;
            if (_pikachuPortraits[idx] == null) _pikachuPortraits[idx] = AssetLoader.LoadPng("pikachu_portrait_" + (idx + 1) + ".png");
            return _pikachuPortraits[idx];
        }

        // The movements of one star. What nobody asked for in the last minute is dropped again.
        public PikachuStageArt GetPikachuArt(int star)
        {
            int now = Environment.TickCount;
            PikachuStageArt art;
            if (!_pikachu.TryGetValue(star, out art)) _pikachu[star] = art = new PikachuStageArt(star);
            art.LastUsed = now;
            art.DropUnused();
            if (_pikachu.Count > 1)
            {
                foreach (KeyValuePair<int, PikachuStageArt> kv in _pikachu)
                {
                    if (unchecked(now - kv.Value.LastUsed) < (_pikachu.Count > 3 ? 5000 : 60000)) continue;
                    kv.Value.Dispose();
                    _pikachu.Remove(kv.Key);
                    break;      // the next one goes with the next picture
                }
            }
            return art;
        }

        public Bitmap GetWukongPortrait(int star)
        {
            int idx = Math.Max(1, Math.Min(WukongCatalog.MaxStar, star)) - 1;
            if (_wukongPortraits[idx] == null) _wukongPortraits[idx] = WukongPictures.MakePortrait(idx + 1);
            return _wukongPortraits[idx];
        }

        // Biên PT has no picture files: these are taken with the figure itself, once.
        public Bitmap GetRavenPortrait(int star)
        {
            int idx = Math.Max(1, Math.Min(RavenCatalog.MaxStar, star)) - 1;
            if (_ravenPortraits[idx] == null) _ravenPortraits[idx] = RavenRenderer.MakePortrait(this, idx + 1);
            return _ravenPortraits[idx];
        }

        // Quỷ Vương too.
        public Bitmap GetDemonPortrait(int star)
        {
            int idx = Math.Max(1, Math.Min(DemonCatalog.MaxStar, star)) - 1;
            if (_demonPortraits[idx] == null) _demonPortraits[idx] = DemonRenderer.MakePortrait(this, idx + 1);
            return _demonPortraits[idx];
        }

        public Bitmap GetDemonFace(int star)
        {
            int idx = Math.Max(1, Math.Min(DemonCatalog.MaxStar, star)) - 1;
            if (_demonFaces[idx] == null) _demonFaces[idx] = DemonRenderer.MakeFace(this, idx + 1);
            return _demonFaces[idx];
        }

        public Bitmap GetRavenFace(int star)
        {
            int idx = Math.Max(1, Math.Min(RavenCatalog.MaxStar, star)) - 1;
            if (_ravenFaces[idx] == null) _ravenFaces[idx] = RavenRenderer.MakeFace(this, idx + 1);
            return _ravenFaces[idx];
        }

        public Bitmap GetWukongFace(int star)
        {
            int idx = Math.Max(1, Math.Min(WukongCatalog.MaxStar, star)) - 1;
            if (_wukongFaces[idx] == null) _wukongFaces[idx] = WukongPictures.MakeFace(idx + 1);
            return _wukongFaces[idx];
        }

        // Body parts of one star of the goat in one coat, loaded on first use. Ask again for every frame instead of keeping
        // the result: a set nobody asked for lately is thrown away when others are needed.
        public GoatStageArt GetGoatArt(int star, int fur)
        {
            int key = star * 16 + fur;
            GoatStageArt art;
            if (!_goat.TryGetValue(key, out art))
            {
                if (_goat.Count >= 4)
                {
                    int now = Environment.TickCount;
                    foreach (int old in new List<int>(_goat.Keys))
                    {
                        if (unchecked(now - _goat[old].LastUsed) < 5000) continue;
                        _goat[old].Dispose();
                        _goat.Remove(old);
                    }
                }
                _goat[key] = art = new GoatStageArt(star, fur);
            }
            art.LastUsed = Environment.TickCount;
            return art;
        }

        // Body parts of one star in the colours of a skin. Loaded on first use, so dragon-only users pay nothing for them.
        // Ask again for every frame instead of keeping the result: sets nobody asked for lately are thrown away.
        public PhoenixStageArt GetPhoenixArt(int star, int skin)
        {
            int key = star * 16 + skin;
            PhoenixStageArt art;
            if (!_phoenix.TryGetValue(key, out art))
            {
                if (_phoenix.Count >= 5)
                {
                    int now = Environment.TickCount;
                    foreach (int old in new List<int>(_phoenix.Keys))
                    {
                        if (unchecked(now - _phoenix[old].LastUsed) < 5000) continue;
                        _phoenix[old].Dispose();
                        _phoenix.Remove(old);
                    }
                }
                _phoenix[key] = art = new PhoenixStageArt(star, skin);
            }
            art.LastUsed = Environment.TickCount;
            return art;
        }

        // The small picture on a category's tab.
        public Bitmap GetCategoryThumb(EquipCategory cat, MascotKind kind)
        {
            return GetItemTab(ShopCatalog.Find(ShopCatalog.GetCategoryRepresentativeId(cat)), kind);
        }

        // Picture of a shop item as this mascot wears it: 80 x 80 for the cards, 22 x 22 for the tabs.
        public Bitmap GetItemCard(ShopItemDef item, MascotKind kind)
        {
            if (item.Category == EquipCategory.GoatFur) return GetFurPicture(_furCards, item, 80, 0.28f);
            int atlasIndex = item.AtlasIndex;
            Bitmap[] cards = kind == MascotKind.Phoenix ? _phoenixCards : kind == MascotKind.Wukong ? _wukongCards : _dragonCards;
            if (cards[atlasIndex] == null) LoadIcons(kind);
            return cards[atlasIndex];
        }

        public Bitmap GetItemTab(ShopItemDef item, MascotKind kind)
        {
            if (item.Category == EquipCategory.GoatFur) return GetFurPicture(_furTabs, item, 22, 0.22f);
            int atlasIndex = item.AtlasIndex;
            Bitmap[] tabs = kind == MascotKind.Phoenix ? _phoenixTabs : kind == MascotKind.Wukong ? _wukongTabs : _dragonTabs;
            if (tabs[atlasIndex] == null) LoadIcons(kind);
            return tabs[atlasIndex];
        }

        private Bitmap GetFurPicture(Bitmap[] made, ShopItemDef item, int size, float sharpen)
        {
            int fur = item.VisualCode;
            if (made[fur] == null)
                using (Bitmap tile = ShopAtlasGenerator.RenderFurTile(this, item)) made[fur] = ScaledSpriteCache.ResizeAndSharpenArgb(tile, size, size, sharpen);
            return made[fur];
        }

        // Cuts the sheet of 8 x 7 tiles and sharpens every picture at the size it is shown.
        private void LoadIcons(MascotKind kind)
        {
            bool bird = kind == MascotKind.Phoenix, ape = kind == MascotKind.Wukong;
            using (Bitmap atlas = AssetLoader.LoadPng(bird ? "shop_icons_phoenix.png" : ape ? "shop_icons_wukong.png" : "shop_icons_atlas.png"))
            {
                const int cols = 8;
                int cell = atlas.Width / cols;
                using (Bitmap tile = new Bitmap(cell, cell, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(tile))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    for (int i = 0; i < IconTiles; i++)
                    {
                        g.DrawImage(atlas, new Rectangle(0, 0, cell, cell), new Rectangle(i % cols * cell, i / cols * cell, cell, cell), GraphicsUnit.Pixel);
                        g.Flush(FlushIntention.Sync);
                        (bird ? _phoenixCards : ape ? _wukongCards : _dragonCards)[i] = ScaledSpriteCache.ResizeAndSharpenArgb(tile, 80, 80, 0.28f);
                        (bird ? _phoenixTabs : ape ? _wukongTabs : _dragonTabs)[i] = ScaledSpriteCache.ResizeAndSharpenArgb(tile, 22, 22, 0.22f);
                    }
                }
            }
        }

        public void LoadAll()
        {
            DragonOverheadHudRenderer.Assets = this;
            BodyMeta.Load();
            CloudNest = NestCloud.Portrait(420);
            for (int p = 0; p < 9; p++)
            {
                DragonPaletteSprites ps = new DragonPaletteSprites();
                ps.HeadAwake = AssetLoader.LoadPng("head_tier" + p + ".png");
                ps.HeadSleep = AssetLoader.LoadPng("head_sleep_tier" + p + ".png");
                ps.HeadRoar = AssetLoader.LoadPng("head_roar_tier" + p + ".png");
                ps.Leg = AssetLoader.LoadPng("leg_tier" + p + ".png");
                ps.BodyStrip = AssetLoader.LoadPng("body_tier" + p + ".png");
                Palettes[p] = ps;
            }
        }

        public void Dispose()
        {
            if (CloudNest != null) CloudNest.Dispose();
            for (int i = 0; i < Palettes.Length; i++)
                if (Palettes[i] != null) Palettes[i].Dispose();

            foreach (GoatStageArt art in _goat.Values) art.Dispose();
            PictureSheet.Dispose(_wukongPortraits);
            PictureSheet.Dispose(_wukongFaces);
            foreach (Bitmap b in _pikachuPortraits)
                if (b != null) b.Dispose();
            foreach (PikachuStageArt art in _pikachu.Values) art.Dispose();
            foreach (Bitmap b in _goatPortraits.Values) b.Dispose();
            foreach (PhoenixStageArt art in _phoenix.Values) art.Dispose();
            foreach (Bitmap b in _phoenixPortraits.Values) b.Dispose();
            foreach (Bitmap[] set in new Bitmap[][] { _dragonCards, _dragonTabs, _phoenixCards, _phoenixTabs, _wukongCards, _wukongTabs, _furCards, _furTabs })
                foreach (Bitmap b in set)
                    if (b != null) b.Dispose();
            for (int i = 0; i < _dragonPortraits.Length; i++)
            {
                if (_dragonPortraits[i] != null)
                {
                    bool isSharedHead = false;
                    for (int p = 0; p < Palettes.Length; p++)
                        if (Palettes[p] != null && ReferenceEquals(_dragonPortraits[i], Palettes[p].HeadAwake)) isSharedHead = true;
                    if (!isSharedHead) _dragonPortraits[i].Dispose();
                }
            }
        }
    }

    internal static class AssetLoader
    {
        public static Bitmap TryLoadPng(string name)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            Stream s = asm.GetManifestResourceStream(name);
            if (s != null)
            {
                using (s)
                using (Bitmap tmp = new Bitmap(s))
                    return new Bitmap(tmp);
            }
            string disk = Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets"), name);
            if (File.Exists(disk))
            {
                using (Bitmap tmp = new Bitmap(disk))
                    return new Bitmap(tmp);
            }
            return null;
        }

        public static Bitmap LoadPng(string name)
        {
            Bitmap bmp = TryLoadPng(name);
            if (bmp != null) return bmp;
            throw new FileNotFoundException("Missing 3D asset: " + name);
        }

        // A picture brought to exactly this size, ready to be drawn quickly.
        public static Bitmap LoadAt(string name, int width, int height)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
                ?? File.OpenRead(Path.Combine(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets"), name)))
            using (Bitmap raw = new Bitmap(s))
            {
                Bitmap made = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(made))
                using (ImageAttributes edge = new ImageAttributes())
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.InterpolationMode = raw.Width == width && raw.Height == height ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                    edge.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(raw, new Rectangle(0, 0, width, height), 0, 0, raw.Width, raw.Height, GraphicsUnit.Pixel, edge);
                }
                return made;
            }
        }

        public static Bitmap CreateTintedCopy(Bitmap src, float brightness, float alphaMult)
        {
            Bitmap dst = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(dst))
            using (ImageAttributes ia = new ImageAttributes())
            {
                ColorMatrix cm = new ColorMatrix(new float[][]
                {
                    new float[] { brightness, 0, 0, 0, 0 },
                    new float[] { 0, brightness, 0, 0, 0 },
                    new float[] { 0, 0, brightness, 0, 0 },
                    new float[] { 0, 0, 0, alphaMult, 0 },
                    new float[] { 0, 0, 0, 0, 1 }
                });
                ia.SetColorMatrix(cm);
                g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
            }
            return dst;
        }
    }
}
