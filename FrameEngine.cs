using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    // =========================================================================
    // SEE-THROUGH WINDOW SURFACE: GDI+, OUR OWN RASTERIZERS AND WINDOWS ALL SHARE
    // ONE BLOCK OF MEMORY, SO SHOWING A FRAME NEEDS NO COPY OR CONVERSION
    // =========================================================================
    internal sealed unsafe class LayeredCanvas : IDisposable
    {
        public readonly int Width;
        public readonly int Height;
        public readonly Bitmap Bitmap;      // premultiplied ARGB view of the surface
        public bool Quick;                  // pictures are a touch softer but take half the time: for a whole screen full of them

        private readonly int* _bits;
        private IntPtr _memDc, _dib, _oldBitmap;
        private Rectangle _used = Rectangle.Empty;      // pixels left by the last frame
        private Rectangle _shown = Rectangle.Empty;     // pixels the window shows now
        private IntPtr _shownBy = IntPtr.Zero;
        private readonly List<Layer> _layers = new List<Layer>();      // waiting to be drawn, back to front

        private struct Layer
        {
            public int Top, Bottom;
            public FrameWork.RowWork Draw;
            public ILayerSource Source;     // still has to be prepared: tells its rows and does its drawing itself
        }

        private struct Chore
        {
            public Action Work;
            public int Cost;
        }

        private readonly List<Chore> _chores = new List<Chore>();      // has to be done before the layers are drawn

        public LayeredCanvas(int width, int height)
        {
            Width = Math.Max(1, width);
            Height = Math.Max(1, height);

            BITMAPINFOHEADER head = new BITMAPINFOHEADER();
            head.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            head.biWidth = Width;
            head.biHeight = -Height;        // top row first
            head.biPlanes = 1;
            head.biBitCount = 32;

            IntPtr bits;
            _memDc = NativeMethods.CreateCompatibleDC(IntPtr.Zero);
            _dib = CreateDIBSection(_memDc, ref head, 0, out bits, IntPtr.Zero, 0);
            if (_dib == IntPtr.Zero || bits == IntPtr.Zero)
            {
                NativeMethods.DeleteDC(_memDc);
                throw new Win32Exception("Could not create a drawing surface of " + Width + "x" + Height + ".");
            }
            _oldBitmap = NativeMethods.SelectObject(_memDc, _dib);
            _bits = (int*)bits;
            Bitmap = new Bitmap(Width, Height, Width * 4, PixelFormat.Format32bppPArgb, bits);
        }

        public int* Row(int y)
        {
            return _bits + (long)y * Width;
        }

        // Adds something that can draw any of its rows independently. Collecting several of these lets the cores share
        // the work once instead of once per picture.
        public void Add(int top, int bottom, FrameWork.RowWork draw)
        {
            Layer l = new Layer();
            l.Top = Math.Max(0, top);
            l.Bottom = Math.Min(Height, bottom);
            l.Draw = draw;
            if (l.Top < l.Bottom) _layers.Add(l);
        }

        // A layer whose content is worked out later, side by side with that of the others.
        public void Add(ILayerSource source, int cost)
        {
            Layer l = new Layer();
            l.Source = source;
            int at = _layers.Count;
            _layers.Add(l);
            Before(delegate
            {
                Layer ready = new Layer();
                ready.Source = source;
                source.Prepare(Width, Height, out ready.Top, out ready.Bottom);
                lock (_chores) _layers[at] = ready;
            }, cost);
        }

        // Something the layers need, for example a freshly lit picture. cost: roughly how many nanoseconds it takes.
        public void Before(Action work, int cost)
        {
            Chore c = new Chore();
            c.Work = work;
            c.Cost = cost;
            _chores.Add(c);
        }

        private void DoChores()
        {
            int count = _chores.Count;
            if (count == 0) return;
            long cost = 0;
            for (int i = 0; i < count; i++) cost += _chores[i].Cost;
            int hands = (int)Math.Min(Math.Min(count, Environment.ProcessorCount), cost / 100000L + 1L);
            if (hands < 2) for (int i = 0; i < count; i++) _chores[i].Work();
            else
            {
                // The long ones first, so that nobody waits for a straggler.
                Chore[] chores = _chores.ToArray();
                Array.Sort(chores, delegate(Chore a, Chore b) { return b.Cost.CompareTo(a.Cost); });
                int next = -1;
                Parallel.For(0, hands, delegate(int hand)
                {
                    for (int i = Interlocked.Increment(ref next); i < chores.Length; i = Interlocked.Increment(ref next)) chores[i].Work();
                });
            }
            _chores.Clear();
        }

        // Draws what was added so far. Needed before anything else draws on the surface with GDI+ (g).
        public void Finish(Graphics g)
        {
            if (_layers.Count == 0) return;
            if (g != null) g.Flush(FlushIntention.Sync);
            DoChores();
            int top = Height, bottom = 0;
            for (int i = 0; i < _layers.Count; i++)
            {
                top = Math.Min(top, _layers[i].Top);
                bottom = Math.Max(bottom, _layers[i].Bottom);
            }
            FrameWork.Rows(top, bottom, 2000, delegate(int from, int to)
            {
                for (int i = 0; i < _layers.Count; i++)
                {
                    int a = Math.Max(from, _layers[i].Top), b = Math.Min(to, _layers[i].Bottom);
                    if (a >= b) continue;
                    if (_layers[i].Source != null) _layers[i].Source.Draw(this, a, b);
                    else _layers[i].Draw(a, b);
                }
            });
            _layers.Clear();
        }

        // What the last frame has drawn on; known after EndFrame.
        public Rectangle Used { get { return _used; } }

        // Lays another surface that was drawn twice as large over this one, four of its pixels in one. left, top: where its corner goes.
        // That is how edges and fine lines stay smooth on something small. Its content has to stay until this one is finished.
        public void AddHalved(LayeredCanvas big, int left, int top)
        {
            Rectangle u = big.Used;
            if (u.IsEmpty) return;
            int x0 = Math.Max(u.Left >> 1, -left), x1 = Math.Min(Math.Min(u.Right + 1 >> 1, big.Width >> 1), Width - left);
            if (x0 >= x1) return;
            Add(top + (u.Top >> 1), top + Math.Min(u.Bottom + 1 >> 1, big.Height >> 1), delegate(int from, int to)
            {
                const uint Two = 0x00FF00FFu, Round = 0x00020002u;
                for (int y = from; y < to; y++)
                {
                    int* to_ = Row(y) + left;
                    uint* a = (uint*)big.Row((y - top) * 2), b = a + big.Width;
                    for (int x = x0; x < x1; x++)
                    {
                        uint p = a[x * 2], q = a[x * 2 + 1], r = b[x * 2], s = b[x * 2 + 1];
                        if ((p | q | r | s) == 0u) continue;
                        uint rb = (p & Two) + (q & Two) + (r & Two) + (s & Two) + Round >> 2 & Two;
                        uint ag = (p >> 8 & Two) + (q >> 8 & Two) + (r >> 8 & Two) + (s >> 8 & Two) + Round >> 2 & Two;
                        uint c = ag << 8 | rb;
                        to_[x] = c >= 0xFF000000u ? (int)c : (int)Blend(c, (uint)to_[x]);
                    }
                }
            });
        }

        // Empties the surface for a new frame.
        public Graphics BeginFrame()
        {
            _layers.Clear();
            _chores.Clear();
            ClearRect(_used);
            _used = Rectangle.Empty;
            return Graphics.FromImage(Bitmap);
        }

        // For a surface that is copied instead of shown: remembers what the next frame has to clear.
        public void EndFrame()
        {
            _used = FindUsedRect();
        }

        // Copies the whole surface into an ordinary window.
        public void CopyTo(IntPtr hdc, int x, int y)
        {
            if (_dib == IntPtr.Zero || hdc == IntPtr.Zero) return;
            GdiFlush();
            BitBlt(hdc, x, y, Width, Height, _memDc, 0, 0, 0x00CC0020);
        }

        // Shows the surface at this screen position. Only the part that changed is handed to Windows.
        public bool Push(IntPtr hwnd, int x, int y, byte opacity)
        {
            if (hwnd == IntPtr.Zero || _dib == IntPtr.Zero) return false;
            Finish(null);
            GdiFlush();
            _used = FindUsedRect();
            Rectangle dirty = _used;
            if (_shownBy != hwnd) dirty = new Rectangle(0, 0, Width, Height);
            else if (!_shown.IsEmpty) dirty = dirty.IsEmpty ? _shown : Rectangle.Union(dirty, _shown);
            if (dirty.IsEmpty) dirty = new Rectangle(0, 0, 1, 1);

            NativeMethods.POINT to = new NativeMethods.POINT(x, y), from = new NativeMethods.POINT(0, 0);
            NativeMethods.SIZE size = new NativeMethods.SIZE(Width, Height);
            NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
            blend.BlendOp = NativeMethods.AC_SRC_OVER;
            blend.SourceConstantAlpha = opacity;
            blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;
            RECT rc;
            rc.Left = dirty.Left; rc.Top = dirty.Top; rc.Right = dirty.Right; rc.Bottom = dirty.Bottom;

            UPDATELAYEREDWINDOWINFO info = new UPDATELAYEREDWINDOWINFO();
            info.cbSize = (uint)sizeof(UPDATELAYEREDWINDOWINFO);
            info.pptDst = &to;
            info.psize = &size;
            info.hdcSrc = _memDc;
            info.pptSrc = &from;
            info.pblend = &blend;
            info.dwFlags = NativeMethods.ULW_ALPHA;
            info.prcDirty = &rc;
            if (UpdateLayeredWindowIndirect(hwnd, ref info))
            {
                _shown = _used;
                _shownBy = hwnd;
                return true;
            }
            _shownBy = IntPtr.Zero;     // send everything next time
            return false;
        }

        private void ClearRect(Rectangle rc)
        {
            if (rc.IsEmpty) return;
            // Emptying is so quick that waking the other cores rarely pays.
            FrameWork.Rows(rc.Top, rc.Bottom, rc.Width / 16, delegate(int from, int to)
            {
                for (int y = from; y < to; y++)
                {
                    int* p = Row(y) + rc.Left;
                    int n = rc.Width;
                    if ((n & 1) != 0) p[--n] = 0;
                    for (int i = 0; i < n; i += 2) *(long*)(p + i) = 0L;
                }
            });
        }

        // The smallest rectangle around everything that is not fully empty. Looking at the pixels themselves
        // means nothing can be forgotten, so no frame leaves traces behind.
        private Rectangle FindUsedRect()
        {
            int left = Width, right = -1, top = Height, bottom = -1;
            object gate = new object();
            FrameWork.Rows(0, Height, Width / 16, delegate(int from, int to)
            {
                int l = Width, r = -1, t = Height, b = -1;
                for (int y = from; y < to; y++)
                {
                    int* row = Row(y);
                    int x = 0, end = Width & ~7;
                    while (x < end)
                    {
                        long* q = (long*)(row + x);
                        if ((q[0] | q[1] | q[2] | q[3]) != 0L) break;
                        x += 8;
                    }
                    while (x < Width && row[x] == 0) x++;
                    if (x == Width) continue;
                    int e = Width - 1;
                    while (row[e] == 0) e--;
                    if (x < l) l = x;
                    if (e > r) r = e;
                    if (t == Height) t = y;
                    b = y;
                }
                if (b < 0) return;
                lock (gate)
                {
                    left = Math.Min(left, l);
                    right = Math.Max(right, r);
                    top = Math.Min(top, t);
                    bottom = Math.Max(bottom, b);
                }
            });
            return bottom < 0 ? Rectangle.Empty : Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
        }

        // Lays rows of premultiplied pixels (same size as the surface) over what is already there. empty: and wipes them.
        public void BlendRows(int[] pixels, Rectangle rc, int fromRow, int toRow, bool empty)
        {
            int left = Math.Max(0, rc.Left), right = Math.Min(Width, rc.Right);
            fixed (int* source = pixels)
            {
                for (int y = Math.Max(fromRow, rc.Top); y < Math.Min(toRow, rc.Bottom); y++)
                {
                    int* s = source + (long)y * Width, d = Row(y);
                    for (int x = left; x < right; x++)
                    {
                        uint c = (uint)s[x];
                        if (c == 0u)
                        {
                            // Long empty stretches go by eight at a time.
                            while (x + 8 < right && (*(long*)(s + x + 1) | *(long*)(s + x + 3) | *(long*)(s + x + 5) | *(long*)(s + x + 7)) == 0L) x += 8;
                            continue;
                        }
                        d[x] = c >= 0xFF000000u ? (int)c : Over(c, (uint)d[x]);
                        if (empty) s[x] = 0;
                    }
                }
            }
        }

        // Removes everything on the far side of a vertical line (facing +1: left of it), with a short soft edge.
        public void ClearBehind(float planeX, float facing)
        {
            const float Soft = 14f;
            uint[] keep = new uint[Width];      // 0..256 per column
            int first = Width, last = -1;
            for (int x = 0; x < Width; x++)
            {
                float k = ((x + 0.5f - planeX) * facing) / Soft + 0.5f;
                keep[x] = k >= 1f ? 256u : (k <= 0f ? 0u : (uint)(k * 256f));
                if (keep[x] == 256u) continue;
                first = Math.Min(first, x);
                last = x;
            }
            if (last < 0) return;
            FrameWork.Rows(0, Height, last - first + 1, delegate(int from, int to)
            {
                for (int y = from; y < to; y++)
                {
                    int* row = Row(y);
                    for (int x = first; x <= last; x++)
                    {
                        uint c = (uint)row[x], k = keep[x];
                        if (c == 0u || k == 256u) continue;
                        row[x] = (int)((((c & 0x00FF00FFu) * k >> 8) & 0x00FF00FFu) | ((((c >> 8) & 0x00FF00FFu) * k) & 0xFF00FF00u));
                    }
                }
            });
        }

        // Tints what is on the surface as if a lamp stood at the line, fading with the distance from it.
        public void LightFrom(float planeX, float facing, float reach, Color lamp, float strength)
        {
            if (strength <= 0.01f) return;
            int first = Math.Max(0, (int)(facing > 0f ? planeX : planeX - reach)), last = Math.Min(Width, (int)(facing > 0f ? planeX + reach : planeX) + 1);
            if (first >= last) return;
            FrameWork.Rows(0, Height, last - first, delegate(int from, int to)
            {
                for (int y = from; y < to; y++)
                {
                    int* row = Row(y);
                    for (int x = first; x < last; x++)
                    {
                        uint c = (uint)row[x], a = c >> 24;
                        if (a == 0u) continue;
                        float k = 1f - Math.Abs(x - planeX) / reach;
                        if (k <= 0f) continue;
                        k *= k * strength;
                        uint r = c >> 16 & 255u, g = c >> 8 & 255u, b = c & 255u;
                        // Bright parts catch more of the light, so the relief of the scales survives.
                        float take = k * (0.25f + 0.75f * (r + g + b) / (3f * a)) * a / 255f;
                        r = Math.Min(a, r + (uint)(lamp.R * take));
                        g = Math.Min(a, g + (uint)(lamp.G * take));
                        b = Math.Min(a, b + (uint)(lamp.B * take));
                        row[x] = (int)(a << 24 | r << 16 | g << 8 | b);
                    }
                }
            });
        }

        // The premultiplied colour of "above" lying on "below".
        public static uint Blend(uint above, uint below)
        {
            return above == 0u ? below : (uint)Over(above, below);
        }

        // Lays a half-size premultiplied picture over (or under) the surface at twice its size, smoothly filtered.
        public void DrawDoubled(Bitmap picture, int left, int top, bool under)
        {
            int pw = picture.Width, ph = picture.Height;
            Rectangle rc = Rectangle.Intersect(new Rectangle(0, 0, Width, Height), new Rectangle(left, top, pw * 2, ph * 2));
            if (rc.IsEmpty) return;
            BitmapData data = picture.LockBits(new Rectangle(0, 0, pw, ph), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                byte* source = (byte*)data.Scan0;
                int stride = data.Stride;
                FrameWork.Rows(rc.Top, rc.Bottom, rc.Width, delegate(int from, int to)
                {
                    uint[] line = new uint[pw + 2];     // one source row, blended between two, with empty ends
                    for (int y = from; y < to; y++)
                    {
                        int v = y - top;
                        int sy = (v - 1) >> 1;
                        uint fy = (v & 1) != 0 ? 1u : 3u;
                        uint* a = (uint*)(source + (long)Math.Max(0, sy) * stride);
                        uint* b = (uint*)(source + (long)Math.Min(ph - 1, sy + 1) * stride);
                        for (int i = 0; i < pw; i++) line[i + 1] = Quarter(a[i], b[i], fy);

                        int* d = Row(y);
                        for (int x = rc.Left; x < rc.Right; x++)
                        {
                            int u = x - left;
                            int sx = ((u - 1) >> 1) + 1;
                            uint c = Quarter(line[sx], line[sx + 1], (u & 1) != 0 ? 1u : 3u);
                            if (c == 0u) continue;
                            uint there = (uint)d[x];
                            if (under) d[x] = there == 0u ? (int)c : (there >= 0xFF000000u ? (int)there : Over(there, c));
                            else d[x] = Over(c, there);
                        }
                    }
                });
            }
            finally { picture.UnlockBits(data); }
        }

        // Lays turned and stretched cloud pictures onto a picture, one after another, rows shared between the cores.
        public static void Stamp(Bitmap target, List<CloudStamp> stamps)
        {
            if (stamps.Count == 0) return;
            int width = target.Width, height = target.Height;
            BitmapData data = target.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
            try
            {
                byte* bits = (byte*)data.Scan0;
                int stride = data.Stride;
                FrameWork.Rows(0, height, width * 4, delegate(int from, int to)
                {
                    for (int i = 0; i < stamps.Count; i++)
                    {
                        CloudStamp s = stamps[i];
                        float cos = (float)Math.Cos(s.Radians), sin = (float)Math.Sin(s.Radians);
                        float halfW = (Math.Abs(cos) * s.Width + Math.Abs(sin) * s.Height) * 0.5f;
                        float halfH = (Math.Abs(sin) * s.Width + Math.Abs(cos) * s.Height) * 0.5f;
                        int x0 = Math.Max(0, (int)(s.X - halfW)), x1 = Math.Min(width, (int)(s.X + halfW) + 1);
                        int y0 = Math.Max(from, (int)(s.Y - halfH)), y1 = Math.Min(to, (int)(s.Y + halfH) + 1);
                        float ux = cos * s.Size / s.Width, uy = sin * s.Size / s.Width;
                        float vx = -sin * s.Size / s.Height, vy = cos * s.Size / s.Height;
                        uint strength = (uint)(s.Opacity * 256f);
                        int limit = s.Size - 1;
                        fixed (int* texels = s.Pixels)
                        {
                            for (int y = y0; y < y1; y++)
                            {
                                float dx = x0 + 0.5f - s.X, dy = y + 0.5f - s.Y;
                                float u = dx * ux + dy * uy + s.Size * 0.5f - 0.5f, v = dx * vx + dy * vy + s.Size * 0.5f - 0.5f;
                                int* d = (int*)(bits + (long)y * stride);
                                for (int x = x0; x < x1; x++, u += ux, v += vx)
                                {
                                    if (u < 0f || v < 0f || u >= limit || v >= limit) continue;
                                    int iu = (int)u, iv = (int)v;
                                    int* t = texels + iv * s.Size + iu;
                                    uint fx = (uint)((u - iu) * 4f), fy = (uint)((v - iv) * 4f);
                                    uint c = Quarter(Quarter((uint)t[0], (uint)t[1], fx), Quarter((uint)t[s.Size], (uint)t[s.Size + 1], fx), fy);
                                    if (c == 0u) continue;
                                    c = ((((c & 0x00FF00FFu) * strength) >> 8) & 0x00FF00FFu) | ((((c >> 8) & 0x00FF00FFu) * strength) & 0xFF00FF00u);
                                    d[x] = Over(c, (uint)d[x]);
                                }
                            }
                        }
                    }
                });
            }
            finally { target.UnlockBits(data); }
        }

        // a moved f quarters of the way to b, on all four channels at once.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint Quarter(uint a, uint b, uint f)
        {
            uint rb = (((a & 0x00FF00FFu) * (4u - f) + (b & 0x00FF00FFu) * f) >> 2) & 0x00FF00FFu;
            uint ag = ((((a >> 8) & 0x00FF00FFu) * (4u - f) + ((b >> 8) & 0x00FF00FFu) * f) >> 2) & 0x00FF00FFu;
            return rb | (ag << 8);
        }

        // Lays a premultiplied picture underneath what is already on the surface.
        public void DrawUnder(Bitmap picture, int left, int top)
        {
            Rectangle rc = Rectangle.Intersect(new Rectangle(0, 0, Width, Height), new Rectangle(left, top, picture.Width, picture.Height));
            if (rc.IsEmpty) return;
            BitmapData data = picture.LockBits(new Rectangle(rc.X - left, rc.Y - top, rc.Width, rc.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                byte* source = (byte*)data.Scan0;
                int stride = data.Stride;
                FrameWork.Rows(0, rc.Height, rc.Width, delegate(int from, int to)
                {
                    for (int y = from; y < to; y++)
                    {
                        int* s = (int*)(source + (long)y * stride);
                        int* d = Row(rc.Y + y) + rc.X;
                        for (int x = 0; x < rc.Width; x++)
                        {
                            uint under = (uint)s[x], above = (uint)d[x];
                            if (under == 0u || above >= 0xFF000000u) continue;
                            d[x] = above == 0u ? (int)under : Over(above, under);
                        }
                    }
                });
            }
            finally { picture.UnlockBits(data); }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Over(uint src, uint dst)
        {
            uint inv = 255u - (src >> 24);
            uint rb = (dst & 0x00FF00FFu) * inv + 0x00800080u;
            uint ag = ((dst >> 8) & 0x00FF00FFu) * inv + 0x00800080u;
            rb = ((rb + ((rb >> 8) & 0x00FF00FFu)) >> 8) & 0x00FF00FFu;
            ag = (ag + ((ag >> 8) & 0x00FF00FFu)) & 0xFF00FF00u;
            return (int)(src + (rb | ag));
        }

        private const int CubicSteps = 64;
        private static readonly int[] CubicWeights = BuildCubicWeights();

        private static int[] BuildCubicWeights()
        {
            int[] w = new int[(CubicSteps + 1) * 4];
            for (int i = 0; i <= CubicSteps; i++)
            {
                double t = i / (double)CubicSteps, t2 = t * t, t3 = t2 * t;
                w[i * 4] = (int)Math.Round(128.0 * (-t3 + 2.0 * t2 - t));
                w[i * 4 + 2] = (int)Math.Round(128.0 * (-3.0 * t3 + 4.0 * t2 + t));
                w[i * 4 + 3] = (int)Math.Round(128.0 * (t3 - t2));
                w[i * 4 + 1] = 256 - w[i * 4] - w[i * 4 + 2] - w[i * 4 + 3];
            }
            return w;
        }

        // Lays another surface over this one, thinner than it is (256 = as it is). It must stay as it is until this one is finished.
        public void Overlay(LayeredCanvas other, int left, int top, int alpha)
        {
            Add(top, top + other.Height, delegate(int from, int to)
            {
                int first = Math.Max(0, left), last = Math.Min(Width, left + other.Width);
                for (int y = from; y < to; y++)
                {
                    int* s = other.Row(y - top) - left, d = Row(y);
                    for (int x = first; x < last; x++) if (s[x] != 0) d[x] = Over(Thin((uint)s[x], (uint)alpha), (uint)d[x]);
                }
            });
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint Thin(uint c, uint alpha)
        {
            return ((c & 0x00FF00FFu) * alpha >> 8 & 0x00FF00FFu) | ((c >> 8 & 0x00FF00FFu) * alpha & 0xFF00FF00u);
        }

        // Draws a picture moved, turned and mirrored by m, with bicubic filtering so it stays sharp while it turns.
        // alpha: 256 = as it is, less = thinner.
        public void DrawSprite(PremulTextureBuffer tex, Matrix m, float left, float top, int alpha = 256)
        {
            float[] e = m.Elements;
            float det = e[0] * e[3] - e[1] * e[2];
            if (Math.Abs(det) < 1e-6f) return;
            // screen -> picture
            float ux = e[3] / det, uy = -e[2] / det, vx = -e[1] / det, vy = e[0] / det;

            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                float px = left + ((i & 1) == 0 ? 0f : tex.Width), py = top + ((i & 2) == 0 ? 0f : tex.Height);
                float sx = px * e[0] + py * e[2] + e[4], sy = px * e[1] + py * e[3] + e[5];
                minX = Math.Min(minX, sx); maxX = Math.Max(maxX, sx);
                minY = Math.Min(minY, sy); maxY = Math.Max(maxY, sy);
            }
            int x0 = Math.Max(0, (int)Math.Floor(minX) - 1), x1 = Math.Min(Width - 1, (int)Math.Ceiling(maxX) + 1);
            int y0 = Math.Max(0, (int)Math.Floor(minY) - 1), y1 = Math.Min(Height - 1, (int)Math.Ceiling(maxY) + 1);
            if (x0 > x1 || y0 > y1) return;

            float u0 = (x0 + 0.5f - e[4]) * ux - e[5] * uy - left - 0.5f;
            float v0 = (x0 + 0.5f - e[4]) * vx - e[5] * vy - top - 0.5f;
            Add(y0, y1 + 1, delegate(int from, int to)
            {
                float stride = 1f / (Math.Max(Math.Abs(ux), Math.Abs(vx)) + 1e-4f);
                fixed (int* texels = tex.Pixels, weights = CubicWeights)
                fixed (byte* gaps = tex.Gaps)
                {
                    for (int y = from; y < to; y++)
                    {
                        float u = u0 + (y + 0.5f) * uy, v = v0 + (y + 0.5f) * vy;
                        int first = 0, last = x1 - x0;
                        Clip(u + 1f, ux, ref first, ref last);
                        Clip(tex.Width - u, -ux, ref first, ref last);
                        Clip(v + 1f, vx, ref first, ref last);
                        Clip(tex.Height - v, -vx, ref first, ref last);
                        int* d = Row(y) + x0;
                        for (int i = first; i <= last; i++)
                        {
                            float tu = u + i * ux, tv = v + i * vx;
                            if (gaps != null && tu >= 0f && tv >= 0f && tu < tex.Width && tv < tex.Height)
                            {
                                int gap = gaps[(int)tv * tex.Width + (int)tu];
                                if (gap > 4)
                                {
                                    i += (int)((gap - 4) * stride);
                                    continue;
                                }
                            }
                            uint c = Quick ? SampleLinear(texels, tex.Width, tex.Height, tu, tv) : SampleCubic(texels, tex.Width, tex.Height, tu, tv, weights);
                            if (c == 0u) continue;
                            if (alpha < 256) c = Thin(c, (uint)alpha);
                            d[i] = c >= 0xFF000000u ? (int)c : Over(c, (uint)d[i]);
                        }
                    }
                }
            });
        }

        // Narrows [first, last] to where start + step * i >= 0.
        private static void Clip(float start, float step, ref int first, ref int last)
        {
            if (step > 1e-6f) first = Math.Max(first, (int)Math.Ceiling(Math.Max(-1e6f, Math.Min(1e6f, -start / step))));
            else if (step < -1e-6f) last = Math.Min(last, (int)Math.Floor(Math.Max(-1e6f, Math.Min(1e6f, -start / step))));
            else if (start < 0f) last = -1;
        }

        private static uint SampleLinear(int* tex, int tw, int th, float u, float v)
        {
            int iu = (int)(u + 4f) - 4, iv = (int)(v + 4f) - 4;      // never less than -1
            uint c00 = 0u, c10 = 0u, c01 = 0u, c11 = 0u;
            if (iu >= 0 && iv >= 0 && iu + 1 < tw && iv + 1 < th)
            {
                uint* t = (uint*)tex + iv * tw + iu;
                c00 = t[0]; c10 = t[1]; c01 = t[tw]; c11 = t[tw + 1];
            }
            else
            {
                bool left = iu >= 0 && iu < tw, right = iu + 1 >= 0 && iu + 1 < tw;
                if (iv >= 0 && iv < th) { if (left) c00 = (uint)tex[iv * tw + iu]; if (right) c10 = (uint)tex[iv * tw + iu + 1]; }
                if (iv + 1 >= 0 && iv + 1 < th) { if (left) c01 = (uint)tex[(iv + 1) * tw + iu]; if (right) c11 = (uint)tex[(iv + 1) * tw + iu + 1]; }
            }
            if ((c00 | c10 | c01 | c11) == 0u) return 0u;
            if (c00 == c10 && c00 == c01 && c00 == c11) return c00;
            uint fx = (uint)((u - iu) * 16f) & 15u, fy = (uint)((v - iv) * 16f) & 15u;
            uint w11 = fx * fy, w10 = (fx << 4) - w11, w01 = (fy << 4) - w11, w00 = 256u - w11 - w10 - w01;
            uint rb = ((c00 & 0x00FF00FFu) * w00 + (c10 & 0x00FF00FFu) * w10 + (c01 & 0x00FF00FFu) * w01 + (c11 & 0x00FF00FFu) * w11) >> 8 & 0x00FF00FFu;
            uint ag = (c00 >> 8 & 0x00FF00FFu) * w00 + (c10 >> 8 & 0x00FF00FFu) * w10 + (c01 >> 8 & 0x00FF00FFu) * w01 + (c11 >> 8 & 0x00FF00FFu) * w11 & 0xFF00FF00u;
            return rb | ag;
        }

        private static uint SampleCubic(int* tex, int tw, int th, float u, float v, int* weights)
        {
            int iu = (int)(u + 4f) - 4, iv = (int)(v + 4f) - 4;      // never less than -1
            int* wx = weights + ((int)((u - iu) * CubicSteps) & 127) * 4;
            int* wy = weights + ((int)((v - iv) * CubicSteps) & 127) * 4;
            // Two channels ride in one 64 bit number, 32 bits apart; signed sums stay exact because the lower one is taken off again at the end.
            long ag = 0L, rb = 0L;
            if (iu >= 1 && iv >= 1 && iu + 2 < tw && iv + 2 < th)
            {
                uint* row = (uint*)tex + (iv - 1) * tw + iu - 1;
                long w0 = wx[0], w1 = wx[1], w2 = wx[2], w3 = wx[3];
                for (int j = 0; j < 4; j++, row += tw)
                {
                    uint c0 = row[0], c1 = row[1], c2 = row[2], c3 = row[3];
                    if ((c0 | c1 | c2 | c3) == 0u) continue;
                    long w = wy[j];
                    ag += w * (Upper(c0) * w0 + Upper(c1) * w1 + Upper(c2) * w2 + Upper(c3) * w3);
                    rb += w * (Lower(c0) * w0 + Lower(c1) * w1 + Lower(c2) * w2 + Lower(c3) * w3);
                }
            }
            else
            {
                for (int j = 0; j < 4; j++)
                {
                    int ty = iv - 1 + j;
                    if (ty < 0 || ty >= th) continue;
                    int* row = tex + ty * tw + iu - 1;
                    for (int i = 0; i < 4; i++)
                    {
                        if (iu - 1 + i < 0 || iu - 1 + i >= tw) continue;
                        uint c = (uint)row[i];
                        long w = wy[j] * wx[i];
                        ag += Upper(c) * w;
                        rb += Lower(c) * w;
                    }
                }
            }
            if ((ag | rb) == 0L) return 0u;
            int g = (int)ag, b = (int)rb;
            int a = (int)((ag - g) >> 32), r = (int)((rb - b) >> 32);
            a = (a + 32768) >> 16;
            if (a <= 0) return 0u;
            if (a > 255) a = 255;
            r = (r + 32768) >> 16; g = (g + 32768) >> 16; b = (b + 32768) >> 16;
            if (r < 0) r = 0; else if (r > a) r = a;
            if (g < 0) g = 0; else if (g > a) g = a;
            if (b < 0) b = 0; else if (b > a) b = a;
            return ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | (uint)b;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static long Upper(uint c) { return (long)((ulong)(c & 0xFF000000u) << 8 | (c >> 8 & 255u)); }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static long Lower(uint c) { return (long)((ulong)(c & 0x00FF0000u) << 16 | (c & 255u)); }

        public void Dispose()
        {
            if (_dib == IntPtr.Zero) return;
            Bitmap.Dispose();
            NativeMethods.SelectObject(_memDc, _oldBitmap);
            NativeMethods.DeleteObject(_dib);
            NativeMethods.DeleteDC(_memDc);
            _dib = IntPtr.Zero;
            _memDc = IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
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
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct UPDATELAYEREDWINDOWINFO
        {
            public uint cbSize;
            public IntPtr hdcDst;
            public NativeMethods.POINT* pptDst;
            public NativeMethods.SIZE* psize;
            public IntPtr hdcSrc;
            public NativeMethods.POINT* pptSrc;
            public uint crKey;
            public NativeMethods.BLENDFUNCTION* pblend;
            public uint dwFlags;
            public RECT* prcDirty;
        }

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        private static extern bool GdiFlush();

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr to, int x, int y, int width, int height, IntPtr from, int fromX, int fromY, int how);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindowIndirect(IntPtr hwnd, ref UPDATELAYEREDWINDOWINFO info);
    }

    // A layer that is worked out just before it is drawn. Draw is called for separate rows at the same time.
    internal interface ILayerSource
    {
        void Prepare(int width, int height, out int top, out int bottom);
        void Draw(LayeredCanvas canvas, int fromRow, int toRow);
    }

    // A cloud picture to lay down: centre, size, turn and strength.
    internal struct CloudStamp
    {
        public int[] Pixels;
        public int Size;
        public float X, Y, Width, Height, Radians, Opacity;
    }

    // Shares the rows of a picture between the processor cores.
    internal static class FrameWork
    {
        public delegate void RowWork(int fromRow, int toRow);

        // cost: roughly how many pixels one row takes; small jobs are done right here.
        public static void Rows(int from, int to, int cost, RowWork work)
        {
            int rows = to - from;
            if (rows <= 0) return;
            int cores = Environment.ProcessorCount;
            if (cores < 2 || (long)rows * cost < 24000L)
            {
                work(from, to);
                return;
            }
            // Small jobs go to few hands: waking a core costs about as much as drawing some thousand pixels.
            int parts = (int)Math.Min(Math.Min((rows + 3) / 4, cores * 3), (long)rows * cost / 12000L + 1L);
            Parallel.For(0, parts, delegate(int i)
            {
                work(from + (int)((long)rows * i / parts), from + (int)((long)rows * (i + 1) / parts));
            });
        }
    }

    // =========================================================================
    // FRAME CLOCK: ONE FRAME PER SCREEN REFRESH OF THE MONITOR THE MASCOT IS ON
    // =========================================================================
    internal sealed class FrameClock : NativeWindow, IDisposable
    {
        private const int WM_NEXT_FRAME = 0x8000 + 0x3D;
        private const double CalmFramesPerSecond = 36.0;

        private readonly Action<float> _onFrame;
        private readonly System.Windows.Forms.Timer _watchdog;
        private readonly Thread _thread;
        private volatile bool _stop;
        private volatile string _device;
        private volatile bool _calm;
        private volatile int _every = 1;    // show a frame every n-th refresh
        private int _queued;
        private long _refreshAt;            // Stopwatch ticks of the refresh the queued frame belongs to
        private long _lastFrameAt;
        private double _workMs;
        private double _refreshMs = 1000.0 / 60.0;
        private bool _inFrame;
        private volatile int _maxFps;       // 0 = every refresh of the monitor (60/75/120/144/165/240/360Hz)
        private int _framesCounted;
        private long _fpsWindowStart;
        private int _measuredFps;
        private readonly bool _fineTimer;

        public FrameClock(Action<float> onFrame)
        {
            _onFrame = onFrame;
            _device = Screen.PrimaryScreen.DeviceName;
            _lastFrameAt = Stopwatch.GetTimestamp();
            _fpsWindowStart = _lastFrameAt;
            // 1 ms system timer: the fallback sleeps and the UI thread wake-ups stay on time instead of 15.6 ms steps.
            try { _fineTimer = timeBeginPeriod(1) == 0; } catch { _fineTimer = false; }
            CreateHandle(new CreateParams());

            _thread = new Thread(WaitForRefreshes);
            _thread.IsBackground = true;
            _thread.Name = "Screen refresh";
            _thread.Priority = ThreadPriority.AboveNormal;
            _thread.Start();

            // Keeps the app alive (input, saving) when the screen stops refreshing, for example while it is switched off.
            _watchdog = new System.Windows.Forms.Timer();
            _watchdog.Interval = 200;
            _watchdog.Tick += delegate
            {
                long now = Stopwatch.GetTimestamp();
                if (Milliseconds(now - _lastFrameAt) > 350.0) RunFrame(now);
            };
            _watchdog.Start();
        }

        public double RefreshRate { get { return 1000.0 / Volatile.Read(ref _refreshMs); } }

        // Frames actually shown during the last half second.
        public int MeasuredFps { get { return _measuredFps; } }

        // The monitor whose refreshes set the pace. calm: hardly anything moves, so fewer frames do.
        public void Follow(Point where, bool calm)
        {
            Follow(where, calm, 0);
        }

        // maxFps: 0 = one frame per refresh of the monitor the mascot is on, otherwise an upper limit (power saving).
        public void Follow(Point where, bool calm, int maxFps)
        {
            string device = Screen.FromPoint(where).DeviceName;
            if (device != _device) _device = device;
            _calm = calm;
            _maxFps = Math.Max(0, maxFps);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg != WM_NEXT_FRAME)
            {
                base.WndProc(ref m);
                return;
            }
            try { RunFrame(Interlocked.Read(ref _refreshAt)); }
            finally { Interlocked.Exchange(ref _queued, 0); }
        }

        private void RunFrame(long at)
        {
            if (_inFrame || _stop) return;
            _inFrame = true;
            try
            {
                // Time runs from refresh to refresh, so uneven drawing times never show up as uneven motion.
                float dt = (float)(Milliseconds(at - _lastFrameAt) / 1000.0);
                if (dt <= 0f) dt = 0.001f;
                _lastFrameAt = at;
                long begin = Stopwatch.GetTimestamp();
                _onFrame(Math.Min(0.1f, dt));
                long end = Stopwatch.GetTimestamp();
                double spent = Milliseconds(end - begin);
                _framesCounted++;
                double window = Milliseconds(end - _fpsWindowStart);
                if (window >= 500.0)
                {
                    _measuredFps = (int)Math.Round(_framesCounted * 1000.0 / window);
                    _framesCounted = 0;
                    _fpsWindowStart = end;
                }
                _workMs += (Math.Min(spent, 200.0) - _workMs) * 0.08;
                ChoosePace();
            }
            finally { _inFrame = false; }
        }

        // When a frame does not fit into one refresh, an even half rate looks smoother than a rate that keeps jumping.
        private void ChoosePace()
        {
            double refresh = Volatile.Read(ref _refreshMs);
            int now = _every, next = now;
            if (_workMs > refresh * now * 0.90) next = now + 1;
            else if (now > 1 && _workMs < refresh * (now - 1) * 0.80) next = now - 1;
            if (_calm) next = Math.Max(next, (int)Math.Round(1000.0 / refresh / CalmFramesPerSecond));
            int cap = _maxFps;
            if (cap > 0) next = Math.Max(next, (int)Math.Round(1000.0 / refresh / cap));
            _every = Math.Max(1, Math.Min(12, next));
        }

        private void WaitForRefreshes()
        {
            string device = null;
            uint adapter = 0;
            uint source = 0;
            int count = 0;
            long previous = Stopwatch.GetTimestamp();
            while (!_stop)
            {
                string wanted = _device;
                if (wanted != device)
                {
                    CloseAdapter(ref adapter);
                    device = wanted;
                    OpenAdapter(device, out adapter, out source);
                }

                if (!WaitForRefresh(adapter, source)) Thread.Sleep(15);
                long now = Stopwatch.GetTimestamp();
                double gap = Milliseconds(now - previous);
                if (gap < 1.0)      // the wait did not wait: never spin
                {
                    Thread.Sleep(10);
                    now = Stopwatch.GetTimestamp();
                    gap = Milliseconds(now - previous);
                }
                previous = now;
                double refresh = Volatile.Read(ref _refreshMs);
                // A long gap is mostly a refresh this thread slept through, so it hardly counts.
                if (gap < 50.0) Volatile.Write(ref _refreshMs, refresh + (gap - refresh) * (gap < refresh * 1.5 ? 0.04 : 0.002));

                if (++count < _every) continue;
                if (Interlocked.CompareExchange(ref _queued, 1, 0) != 0) continue;   // still drawing: take the next refresh
                count = 0;
                Interlocked.Exchange(ref _refreshAt, now);
                if (!PostMessage(Handle, WM_NEXT_FRAME, IntPtr.Zero, IntPtr.Zero)) Interlocked.Exchange(ref _queued, 0);
            }
            CloseAdapter(ref adapter);
        }

        private static bool WaitForRefresh(uint adapter, uint source)
        {
            if (adapter != 0)
            {
                D3DKMT_WAITFORVERTICALBLANKEVENT wait = new D3DKMT_WAITFORVERTICALBLANKEVENT();
                wait.hAdapter = adapter;
                wait.VidPnSourceId = source;
                if (D3DKMTWaitForVerticalBlankEvent(ref wait) == 0) return true;
            }
            try { return DwmFlush() == 0; }
            catch (DllNotFoundException) { return false; }
        }

        private static void OpenAdapter(string device, out uint adapter, out uint source)
        {
            adapter = 0;
            source = 0;
            // "DISPLAY" + device name opens the exact monitor (\\.\DISPLAY2 ...) so each screen waits for its own refresh.
            IntPtr dc = CreateDC("DISPLAY", device, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) dc = CreateDC(device, null, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return;
            try
            {
                D3DKMT_OPENADAPTERFROMHDC open = new D3DKMT_OPENADAPTERFROMHDC();
                open.hDc = dc;
                if (D3DKMTOpenAdapterFromHdc(ref open) == 0)
                {
                    adapter = open.hAdapter;
                    source = open.VidPnSourceId;
                }
            }
            catch (EntryPointNotFoundException) { }
            finally { NativeMethods.DeleteDC(dc); }
        }

        private static void CloseAdapter(ref uint adapter)
        {
            if (adapter == 0) return;
            uint handle = adapter;
            adapter = 0;
            D3DKMTCloseAdapter(ref handle);
        }

        private static double Milliseconds(long ticks)
        {
            return ticks * 1000.0 / Stopwatch.Frequency;
        }

        public void Dispose()
        {
            if (_stop) return;
            _stop = true;
            _watchdog.Dispose();
            _thread.Join(300);
            DestroyHandle();
            if (_fineTimer) { try { timeEndPeriod(1); } catch { } }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3DKMT_OPENADAPTERFROMHDC
        {
            public IntPtr hDc;
            public uint hAdapter;
            public uint LuidLow;
            public int LuidHigh;
            public uint VidPnSourceId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct D3DKMT_WAITFORVERTICALBLANKEVENT
        {
            public uint hAdapter;
            public uint hDevice;
            public uint VidPnSourceId;
        }

        [DllImport("gdi32.dll")]
        private static extern int D3DKMTOpenAdapterFromHdc(ref D3DKMT_OPENADAPTERFROMHDC info);

        [DllImport("gdi32.dll")]
        private static extern int D3DKMTWaitForVerticalBlankEvent(ref D3DKMT_WAITFORVERTICALBLANKEVENT info);

        [DllImport("gdi32.dll")]
        private static extern int D3DKMTCloseAdapter(ref uint adapter);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateDC(string driver, string device, string port, IntPtr mode);

        [DllImport("dwmapi.dll")]
        private static extern int DwmFlush();

        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint period);

        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint period);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    }
}
