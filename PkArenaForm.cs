using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    // =========================================================================
    // KEYS OF THE ARENA
    // Vietnamese typing programs turn W into Ư or E R into Ẻ before a window sees the keys. So while the arena is the active
    // window - and only then - its own few keys are picked up before them. Every other key goes its normal way untouched.
    // =========================================================================
    internal sealed class ArenaKeys : IDisposable
    {
        private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);

        private readonly Func<int, bool, bool> _take;   // key, pressed (true) or let go; true = it was ours
        private readonly HookProc _proc;                // kept here so that it is not collected while Windows uses it
        private readonly bool[] _taken = new bool[256];
        private IntPtr _hook, _window;

        public ArenaKeys(Func<int, bool, bool> take)
        {
            _take = take;
            _proc = OnKey;
        }

        public void Listen(IntPtr window)
        {
            Release();
            _window = window;
            _hook = SetWindowsHookEx(13, _proc, GetModuleHandle(null), 0);
        }

        public void Release()
        {
            if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
            Array.Clear(_taken, 0, _taken.Length);
        }

        public void Dispose() { Release(); }

        private IntPtr OnKey(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0 && GetForegroundWindow() == _window)
            {
                int key = Marshal.ReadInt32(data) & 255, what = message.ToInt32();
                bool down = what == 0x100 || what == 0x104;
                if (down ? !WithCommandKey() && _take(key, true) : _taken[key] && _take(key, false))
                {
                    _taken[key] = down;
                    return new IntPtr(1);
                }
            }
            return CallNextHookEx(_hook, code, message, data);
        }

        // Ctrl+W, Alt+Q, Windows+E and the like are not meant for the arena.
        public static bool WithCommandKey()
        {
            foreach (int key in new int[] { 0x11, 0x12, 0x5B, 0x5C }) if ((NativeMethods.GetAsyncKeyState(key) & 0x8000) != 0) return true;
            return false;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int kind, HookProc proc, IntPtr module, uint thread);

        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hook);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string name);
    }

    // =========================================================================
    // A PICTURE FLOATING OVER THE DESKTOP: the mouse goes right through it
    // =========================================================================
    internal sealed class PkGlass : Form
    {
        public readonly LayeredCanvas Canvas;

        public PkGlass(Rectangle at)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = at;        // on top through its style; the TopMost property would make it the active window for a moment
            Canvas = new LayeredCanvas(at.Width, at.Height);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOPMOST
                            | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public void Put(byte opacity) { Canvas.Push(Handle, Left, Top, opacity); }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Canvas.Dispose();
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // THE PK BUTTON: always on the desktop, right beside the MENU medallion. One click locks the screen for the fight,
    // the next one gives it back.
    // =========================================================================
    internal sealed class PkButtonForm : Form
    {
        private const int Side = 46, Gap = 6;
        private readonly LayeredCanvas _canvas = new LayeredCanvas(Side, Side);
        private string _drawnKey = "";
        private bool _hovered, _down;

        public event Action Clicked;

        public PkButtonForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = new Size(Side, Side);
            Cursor = Cursors.Hand;
            MouseEnter += delegate { _hovered = true; };
            MouseLeave += delegate { _hovered = _down = false; };
            MouseDown += delegate(object s, MouseEventArgs e) { _down = e.Button == MouseButtons.Left; };
            MouseUp += delegate(object s, MouseEventArgs e)
            {
                bool click = _down && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location);
                _down = false;
                if (click && Clicked != null) Clicked();
            };
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                m.Result = new IntPtr(NativeMethods.MA_NOACTIVATE);
                return;
            }
            base.WndProc(ref m);
        }

        // Above the MENU medallion, or below it where there is no space.
        public static Point PlaceBeside(Rectangle menu)
        {
            Rectangle screen = Screen.FromRectangle(menu).Bounds;
            int y = menu.Top - Gap - Side;
            return new Point(menu.Left, y >= screen.Top ? y : menu.Bottom + Gap);
        }

        public void UpdateAndRender(Rectangle menu, bool on)
        {
            Point at = PlaceBeside(menu);
            string key = _hovered + "|" + on + "|" + at;
            if (key == _drawnKey) return;
            _drawnKey = key;
            if (Location != at) Location = at;

            using (Graphics g = _canvas.BeginFrame())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                float c = Side * 0.5f, r = 19f;
                if (_hovered || on)
                    using (SolidBrush glow = new SolidBrush(Color.FromArgb(on ? 130 : 95, 255, 90, 40))) g.FillEllipse(glow, c - r - 3.5f, c - r - 3.5f, (r + 3.5f) * 2f, (r + 3.5f) * 2f);
                using (LinearGradientBrush disc = new LinearGradientBrush(new RectangleF(0f, 0f, Side, Side),
                    on ? Color.FromArgb(250, 222, 62, 34) : Color.FromArgb(245, 74, 22, 26), on ? Color.FromArgb(250, 128, 14, 18) : Color.FromArgb(245, 30, 10, 18), LinearGradientMode.ForwardDiagonal))
                    g.FillEllipse(disc, c - r, c - r, r * 2f, r * 2f);
                using (Pen rim = new Pen(Color.FromArgb(235, 255, 212, 85), _hovered || on ? 2f : 1.5f)) g.DrawEllipse(rim, c - r, c - r, r * 2f, r * 2f);

                using (GraphicsPath tag = UiDraw.RoundRect(c - 17f, Side - 13f, 34f, 11f, 4f))
                using (SolidBrush back = new SolidBrush(on ? Color.FromArgb(240, 30, 10, 18) : Color.FromArgb(235, 150, 34, 24)))
                using (Pen edge = new Pen(Color.FromArgb(235, 255, 220, 95), 0.9f))
                using (Font big = new Font("Segoe UI", 11.5f, FontStyle.Bold))
                using (Font small = new Font("Segoe UI", 5.8f, FontStyle.Bold))
                using (StringFormat mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (SolidBrush gold = new SolidBrush(on ? Color.White : Color.FromArgb(255, 226, 130)))
                {
                    g.DrawString("PK", big, gold, new RectangleF(0f, 0f, Side + 1f, Side - 6f), mid);
                    g.FillPath(back, tag);
                    g.DrawPath(edge, tag);
                    g.DrawString(on ? "THOÁT" : "Q W E R", small, Brushes.White, new RectangleF(c - 20f, Side - 13f, 40f, 11.5f), mid);
                }
            }
            if (!_canvas.Push(Handle, at.X, at.Y, (byte)(_hovered || on ? 255 : 195))) _drawnKey = "";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _canvas.Dispose();
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // WHERE TO FIGHT: two cards beside the PK button. A click anywhere else puts them away again.
    // =========================================================================
    internal sealed class PkChoiceForm : Form
    {
        private const int Pad = 12, Head = 26, CardW = 186, CardH = 146, PictureH = 92;
        private readonly Bitmap _face, _arena;
        private int _over = -1;

        public event Action<PkPlace> Chosen;

        // face: the player's mascot, belongs to somebody else.
        public PkChoiceForm(Bitmap face, Rectangle beside)
        {
            _face = face;
            _arena = PkScenery.Small(CardW - 2, (CardW - 2) * 9 / 16);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            KeyPreview = true;
            Text = "Chọn nơi đấu";
            BackColor = Color.FromArgb(20, 14, 30);
            Size = new Size(Pad * 3 + CardW * 2, Pad * 2 + Head + CardH);
            Rectangle screen = Screen.FromRectangle(beside).WorkingArea;
            int x = beside.Right + 8 + Width <= screen.Right ? beside.Right + 8 : beside.Left - 8 - Width;
            Location = new Point(Math.Max(screen.Left, Math.Min(screen.Right - Width, x)), Math.Max(screen.Top, Math.Min(screen.Bottom - Height, beside.Top + (beside.Height - Height) / 2)));
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public static Rectangle Card(int i) { return new Rectangle(Pad + i * (CardW + Pad), Pad + Head, CardW, CardH); }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (IsHandleCreated && !Disposing) BeginInvoke(new Action(Close));
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
            else if (e.KeyCode == Keys.D1 || e.KeyCode == Keys.NumPad1) Choose(0);
            else if (e.KeyCode == Keys.D2 || e.KeyCode == Keys.NumPad2) Choose(1);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int over = Card(0).Contains(e.Location) ? 0 : Card(1).Contains(e.Location) ? 1 : -1;
            if (over == _over) return;
            _over = over;
            Cursor = over >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < 2; i++) if (Card(i).Contains(e.Location)) { Choose(i); return; }
        }

        private void Choose(int card)
        {
            if (Chosen != null) Chosen(card == 1 ? PkPlace.Stage : PkPlace.Desktop);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (Pen edge = new Pen(Color.FromArgb(214, 168, 78), 2f)) g.DrawRectangle(edge, 1, 1, Width - 2, Height - 2);
            using (Font head = new Font("Segoe UI", 10f, FontStyle.Bold))
            using (Font title = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            using (Font small = new Font("Segoe UI", 8f))
            using (SolidBrush gold = new SolidBrush(Color.FromArgb(255, 222, 120)))
            using (SolidBrush pale = new SolidBrush(Color.FromArgb(206, 198, 222)))
            using (StringFormat mid = new StringFormat { Alignment = StringAlignment.Center })
            {
                g.DrawString("Đấu PK ở đâu?", head, gold, Pad - 2, Pad - 4);
                for (int i = 0; i < 2; i++)
                {
                    Rectangle rc = Card(i);
                    using (GraphicsPath card = UiDraw.RoundRect(rc.X, rc.Y, rc.Width, rc.Height, 9f))
                    using (SolidBrush back = new SolidBrush(_over == i ? Color.FromArgb(72, 50, 100) : Color.FromArgb(38, 28, 56)))
                    using (Pen rim = new Pen(_over == i ? Color.FromArgb(255, 224, 130) : Color.FromArgb(120, 100, 150), _over == i ? 2f : 1.2f))
                    {
                        g.FillPath(back, card);
                        GraphicsState saved = g.Save();
                        g.SetClip(card);
                        g.SetClip(new Rectangle(rc.X, rc.Y, rc.Width, PictureH), CombineMode.Intersect);
                        if (i == 1) g.DrawImage(_arena, rc.X + 1, rc.Y - 4);
                        else PaintDesktop(g, new Rectangle(rc.X, rc.Y, rc.Width, PictureH));
                        float s = 62f / Math.Max(_face.Width, _face.Height);
                        g.DrawImage(_face, rc.X + (i == 1 ? 62 : 16), rc.Y + 24, _face.Width * s, _face.Height * s);
                        g.Restore(saved);
                        g.DrawPath(rim, card);
                    }
                    g.DrawString(i == 0 ? "1 • MÀN HÌNH" : "2 • VÕ ĐÀI", title, gold, new RectangleF(rc.X, rc.Y + PictureH + 8, rc.Width, 20), mid);
                    g.DrawString(i == 0 ? "Đánh ngay trên màn hình" : PkStage.Name + " • rộng gấp 4", small, pale, new RectangleF(rc.X, rc.Y + PictureH + 29, rc.Width, 18), mid);
                }
            }
        }

        private static void PaintDesktop(Graphics g, Rectangle rc)
        {
            using (LinearGradientBrush sky = new LinearGradientBrush(rc, Color.FromArgb(30, 92, 168), Color.FromArgb(96, 164, 216), 50f)) g.FillRectangle(sky, rc);
            using (SolidBrush page = new SolidBrush(Color.FromArgb(236, 240, 246)))
            using (SolidBrush bar = new SolidBrush(Color.FromArgb(70, 110, 160)))
            using (SolidBrush line = new SolidBrush(Color.FromArgb(178, 188, 204)))
            using (SolidBrush task = new SolidBrush(Color.FromArgb(22, 26, 40)))
            {
                g.FillRectangle(page, rc.X + 84, rc.Y + 14, 88, 58);
                g.FillRectangle(bar, rc.X + 84, rc.Y + 14, 88, 9);
                for (int i = 0; i < 4; i++) g.FillRectangle(line, rc.X + 90, rc.Y + 30 + i * 10, i == 3 ? 46 : 74, 4);
                g.FillRectangle(task, rc.X, rc.Bottom - 10, rc.Width, 10);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _arena.Dispose();
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // WORDS AS READY PICTURES: writing them anew for every frame takes longer than drawing a mascot
    // =========================================================================
    internal sealed class InkBox : IDisposable
    {
        private readonly Dictionary<string, Bitmap> _made = new Dictionary<string, Bitmap>();
        private readonly StringFormat _center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        // Centred on (x, y), with a dark edge, and on a dark plate if wanted.
        public void Write(Graphics g, string text, Font font, Color c, float x, float y, bool plate)
        {
            if (c.A < 8 || text.Length == 0) return;
            c = Color.FromArgb(c.A | 15, c);       // sixteen steps are enough for fading away
            string key = font.Size.ToString("F1", CultureInfo.InvariantCulture) + (int)font.Style + (plate ? "p" : "t") + c.ToArgb().ToString("X8") + text;
            Bitmap b;
            if (!_made.TryGetValue(key, out b))
            {
                if (_made.Count >= 260) Clear();
                _made[key] = b = Make(g, text, font, c, plate);
            }
            g.DrawImageUnscaled(b, (int)Math.Round(x - b.Width * 0.5f), (int)Math.Round(y - b.Height * 0.5f));
        }

        private Bitmap Make(Graphics ruler, string text, Font font, Color c, bool plate)
        {
            SizeF size = ruler.MeasureString(text, font);
            float w = size.Width + font.Size * 0.5f, h = font.Size * 1.5f, d = Math.Max(1f, font.Size * 0.07f);
            Bitmap b = new Bitmap((int)Math.Ceiling(w + d * 2f) + 2, (int)Math.Ceiling(Math.Max(h, size.Height) + d * 2f) + 2, PixelFormat.Format32bppPArgb);
            float x = b.Width * 0.5f, y = b.Height * 0.5f;
            using (Graphics g = Graphics.FromImage(b))
            using (SolidBrush dark = new SolidBrush(Color.FromArgb(c.A * 220 / 255, 10, 6, 16)))
            using (SolidBrush ink = new SolidBrush(c))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                if (plate)
                    using (GraphicsPath shape = UiDraw.RoundRect(x - w * 0.5f, y - h * 0.5f, w, h, h * 0.32f))
                    using (SolidBrush back = new SolidBrush(Color.FromArgb(c.A * 185 / 255, 14, 9, 24))) g.FillPath(back, shape);
                g.DrawString(text, font, dark, x + d, y + d, _center);
                g.DrawString(text, font, dark, x - d, y + d, _center);
                g.DrawString(text, font, ink, x, y, _center);
            }
            return b;
        }

        private void Clear()
        {
            foreach (Bitmap b in _made.Values) b.Dispose();
            _made.Clear();
        }

        public void Dispose()
        {
            Clear();
            _center.Dispose();
        }
    }

    // =========================================================================
    // THE FIGHT ITSELF, at one of two places. It ends with the PK button, with Escape, or when another program is called up.
    // On the desktop: a thin dark veil over one screen catches the mouse and the keys, so that nothing behind it can be
    // clicked by mistake, and the fight is drawn above it.
    // In the big arena: the window shows the part of the arena around the player's mascot, and a small map of all of it.
    // =========================================================================
    internal sealed class PkArenaForm : Form
    {
        // How a fighter looks on the screen.
        private sealed class Actor
        {
            public Dragon3DRenderer R;
            public bool Placed;
            public float Scale = 1f, Side = 1f, Pitch, Speed, HeadX, HeadY;
            public double Time;
            public bool WasAlive;
            public float LastNirvana;
            public readonly Tally Health = new Tally(), Shield = new Tally();
            public readonly List<Cry> Cries = new List<Cry>();      // the newest last
        }

        // Hits that follow each other closely are added up into one number beside the health bar.
        private sealed class Tally
        {
            private const float Open = 0.6f, Fade = 0.5f;
            public int Sum;
            public float Age = 99f, Pop;
            public bool Crit;

            public float Seen { get { return Age < Open ? 1f : Math.Max(0f, 1f - (Age - Open) / Fade); } }

            public void Add(int amount, bool crit)
            {
                if (Age >= Open) { Sum = 0; Crit = false; }
                Sum += amount;
                Crit |= crit;
                Age = 0f;
                Pop = Math.Max(Pop, crit ? 1f : 0.35f);
            }

            public void Step(float dt)
            {
                Age += dt;
                Pop = Math.Max(0f, Pop - dt * 5f);
            }
        }

        private sealed class Cry        // a few words over a mascot: tied, shield broken...
        {
            public string Text;
            public Color Color;
            public float Rise, Life, Full;
        }

        private sealed class Mark       // an opened net, visible for a moment
        {
            public float X, Y, Radius, Life, Full, Turn;
            public int Kind;
            public Color Glow;
        }

        private readonly DragonStateData _state;
        private readonly DragonAssetBundle _assets;
        private readonly DragonRoomManager _room;
        private readonly PkArena _arena;
        private readonly PkEffects _fx, _low;           // over the mascots, with all particles, and under them
        private readonly ArenaKeys _keys;
        private readonly PkGlass _stage, _panel, _map;  // the fight (only on the desktop), the skill bar, the small map (only in the big arena)
        private readonly LayeredCanvas _canvas;
        private readonly PkScenery _scenery;            // only in the big arena
        private readonly Bitmap _mapBack;
        private readonly Dictionary<string, Bitmap> _faces = new Dictionary<string, Bitmap>();
        private readonly InkBox _ink = new InkBox();
        private float _eyeX, _eyeY;                     // upper left corner of the view in the big arena, in pixels
        private int _camX, _camY;
        private bool _eyeSet;
        private readonly Func<PointF> _perch;           // where on the nest of the desktop the mascot rests; null: that nest is not on this screen

        private readonly Dictionary<PkFighter, Actor> _actors = new Dictionary<PkFighter, Actor>();
        private readonly List<Mark> _marks = new List<Mark>();
        private readonly Random _rng = new Random();

        private readonly Bitmap _nest;
        private readonly float _k, _ox, _oy, _u;        // arena unit in pixels, corner of the arena, size of the skill bar
        private float _time, _panelWait, _panelSeen = 1f, _mapWait, _mapSeen = 1f, _screenCheck;

        private Point _cursor;
        private bool _firing, _active, _holding;
        private int _held = -1;                         // the skill whose key is down
        private bool _packet;
        private readonly float[] _readyFlash = new float[SkillBook.Slots];
        private readonly bool[] _wasCooling = new bool[SkillBook.Slots];
        private readonly Bitmap[] _icons = new Bitmap[SkillBook.Slots];
        private string _iconsFor = "", _plateFor = "";
        private Bitmap _plate;                          // the parts of the skill bar that stay the same
        private string _notice = "";
        private float _noticeLeft;
        private readonly Font _fSmall, _fBold, _fKey, _fBig, _fHuge, _fName;
        private readonly Font[] _fTally = new Font[4];  // a number jumps up when it grows

        public event Action OffRequested;
        public event Action<PkPlace> PlaceRequested;

        // screen: the one to fight on. start: where the mascot is flying now. All in screen pixels.
        public PkArenaForm(DragonStateData state, DragonAssetBundle assets, DragonRoomManager room, PkPlace place, Rectangle screen, Point start, Func<PointF> perch)
        {
            bool big = place == PkPlace.Stage;
            if (big) perch = null;
            _state = state;
            _assets = assets;
            _room = room;
            _perch = perch;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            Text = "PK";
            BackColor = Color.FromArgb(10, 6, 18);
            if (big) SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            else Opacity = 0.16;
            Cursor = Cursors.Cross;
            Bounds = screen;

            int w = screen.Width, h = screen.Height;
            _u = Math.Max(0.74f, Math.Min(1.35f, h / 860f));
            _k = Math.Min(w / PkArena.ViewWidth, h / PkArena.ViewHeight);
            if (big)
            {
                // Every screen shows about as much as any other, but never anything beyond the edge of the picture.
                _k = Math.Max(_k, Math.Max(w / PkStage.Width, h / PkStage.Height));
                _scenery = new PkScenery(_k);
                _canvas = new LayeredCanvas(w, h);
            }
            else
            {
                _ox = (w - PkArena.ViewWidth * _k) * 0.5f;
                _oy = (h - PkArena.ViewHeight * _k) * 0.5f;
                _stage = new PkGlass(screen) { Owner = this };
                _canvas = _stage.Canvas;
            }
            _canvas.Quick = true;
            int pw = Math.Min(w, (int)(1010f * _u)), ph = Math.Min(h, (int)(250f * _u));
            _panel = new PkGlass(new Rectangle(screen.Left + (w - pw) / 2, screen.Bottom - ph, pw, ph)) { Owner = this };

            int nw = (int)(210f * _k), nh = nw * assets.CloudNest.Height / assets.CloudNest.Width;
            _nest = new Bitmap(nw, nh, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(_nest))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(assets.CloudNest, 0, 0, nw, nh);
            }
            _fSmall = new Font("Segoe UI", 11.5f * _u, FontStyle.Regular, GraphicsUnit.Pixel);
            _fBold = new Font("Segoe UI", 12f * _u, FontStyle.Bold, GraphicsUnit.Pixel);
            _fName = new Font("Segoe UI", Math.Max(10.5f, 15f * _k), FontStyle.Bold, GraphicsUnit.Pixel);
            _fKey = new Font("Segoe UI", 13.5f * _u, FontStyle.Bold, GraphicsUnit.Pixel);
            _fBig = new Font("Segoe UI", 23f * _u, FontStyle.Bold, GraphicsUnit.Pixel);
            _fHuge = new Font("Segoe UI", 44f * _u, FontStyle.Bold, GraphicsUnit.Pixel);
            for (int i = 0; i < _fTally.Length; i++) _fTally[i] = new Font("Segoe UI", _fName.Size * (1.25f + 0.15f * i), FontStyle.Bold, GraphicsUnit.Pixel);
            if (big)
            {
                Rectangle corner = MapPlace();
                _map = new PkGlass(new Rectangle(screen.Left + corner.X, screen.Top + corner.Y, corner.Width, corner.Height)) { Owner = this };
                _mapBack = PaintMapBack(corner.Width, corner.Height);
            }

            _fx = new PkEffects(assets) { K = _k, FinishLater = true };
            _low = new PkEffects(assets) { K = _k, FinishLater = true };
            _keys = new ArenaKeys(TakeKey);
            _arena = new PkArena(state, room, place);
            _arena.SkillCast += OnSkillCast;
            _arena.SkillLanded += OnSkillLanded;
            _arena.Said += OnSaid;
            _arena.Wounded += OnWounded;

            PointF? home = null;
            if (perch != null)
            {
                PointF p = perch();
                home = new PointF(ToArenaX(p.X - screen.Left), ToArenaY(p.Y - screen.Top - PerchDrop * _k));
            }
            PointF? from = null;
            if (!big && screen.Contains(start)) from = new PointF(ToArenaX(start.X - screen.Left), ToArenaY(start.Y - screen.Top));
            _arena.Open(from, home);

            NativeMethods.POINT at;
            NativeMethods.GetCursorPos(out at);
            _cursor = new Point(at.X - screen.Left, at.Y - screen.Top);
            Notice("Chuột: linh thú bay theo  •  Giữ chuột trái: phun lửa  •  Q W E R: chiêu  •  B: về tổ  •  Esc: thoát PK", 7f);
        }

        private const float PerchDrop = 26f;    // the mascot rests a little below the middle of its nest

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public Point Middle { get { return new Point(Left + Width / 2, Top + Height / 2); } }

        // The nest from the desktop is in use, so it has to stay where it is.
        public bool UsesDesktopNest { get { return _perch != null && _arena.Me.AtHome; } }

        // Where the head of the player's mascot is on the screen, for going on from there afterwards. Nothing when it has fallen.
        public PointF? Head
        {
            get
            {
                Actor a;
                if (!_arena.Me.Alive || !_actors.TryGetValue(_arena.Me, out a) || !a.Placed) return null;
                return new PointF(Left + a.HeadX - _camX, Top + a.HeadY - _camY);
            }
        }

        public float Facing { get { return _arena.Me.Facing; } }

        // ------------------------------------------------------------ holding on to the mouse and the keys

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            _active = true;
            _keys.Listen(Handle);
            HoldMouse();
        }

        // Another program was called up (Alt+Tab, the Windows key...): the player wants the computer back.
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            _active = false;
            LetGo();
            if (IsHandleCreated && !Disposing) BeginInvoke(new Action(WhoIsThere));
        }

        // Only another program ends the fight. When one of the app's own windows came up, the fight takes the keys back.
        private void WhoIsThere()
        {
            if (_active || IsDisposed) return;
            if (OursInFront() && IsWindowEnabled(Handle)) Activate();
            if (!_active) AskOff();
        }

        internal static bool OursInFront()
        {
            uint owner;
            GetWindowThreadProcessId(GetForegroundWindow(), out owner);
            return owner == GetCurrentProcessId();
        }

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        internal static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("user32.dll")]
        private static extern bool IsWindowEnabled(IntPtr window);

        private void AskOff()
        {
            if (OffRequested != null) OffRequested();
        }

        private void HoldMouse()
        {
            RECT rc = new RECT { Left = Left, Top = Top, Right = Right, Bottom = Bottom };
            _holding = true;
            ClipCursor(ref rc);
        }

        private void LetGo()
        {
            _keys.Release();
            _held = -1;
            _firing = false;
            if (!_holding) return;      // the fight may already go on at the other place, which holds the mouse now
            _holding = false;
            ClipCursor(IntPtr.Zero);
        }

        // Leaves the fight before the window goes.
        public void EndFight()
        {
            LetGo();
            _arena.Close();
            _arena.Forget();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        private static extern bool ClipCursor(ref RECT rc);

        [DllImport("user32.dll")]
        private static extern bool ClipCursor(IntPtr none);

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            EndFight();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _keys.Dispose();
                foreach (Actor a in _actors.Values) a.R.Dispose();
                _actors.Clear();
                _fx.Dispose();
                _low.Dispose();
                if (_stage != null) _stage.Dispose();
                else _canvas.Dispose();
                _panel.Dispose();
                if (_map != null) _map.Dispose();
                if (_mapBack != null) _mapBack.Dispose();
                if (_scenery != null) _scenery.Dispose();
                foreach (Bitmap b in _faces.Values) b.Dispose();
                _ink.Dispose();
                _nest.Dispose();
                if (_plate != null) _plate.Dispose();
                foreach (Bitmap b in _icons) if (b != null) b.Dispose();
                foreach (Font f in new Font[] { _fSmall, _fBold, _fKey, _fBig, _fHuge, _fName }) f.Dispose();
                foreach (Font f in _fTally) f.Dispose();
            }
            base.Dispose(disposing);
        }

        // ------------------------------------------------------------ orders

        private float ToArenaX(float px) { return (px - _ox) / _k; }
        private float ToArenaY(float py) { return (py - _oy) / _k; }
        private float ToX(float x) { return _ox + x * _k; }             // in pixels of the whole arena
        private float ToY(float y) { return _oy + y * _k; }
        private float SeenX(float x) { return ToX(x) - _camX; }         // in pixels of the screen
        private float SeenY(float y) { return ToY(y) - _camY; }
        private float CursorX { get { return ToArenaX(_cursor.X + _camX); } }
        private float CursorY { get { return ToArenaY(_cursor.Y + _camY); } }

        private bool InView(PkFighter f, float margin)
        {
            float x = SeenX(f.X), y = SeenY(f.Y);
            margin *= _k;
            return x > -margin && y > -margin && x < _canvas.Width + margin && y < _canvas.Height + margin;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointAt(e.Location);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Press(e.Button, e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Middle) _firing = false;
        }

        internal void PointAt(Point p)
        {
            _cursor = p;
            Cursor want = ChipAt(p) >= 0 || OverNestButton(p) ? Cursors.Hand : Cursors.Cross;
            if (Cursor != want) Cursor = want;
        }

        internal void Press(MouseButtons button, Point p)
        {
            _cursor = p;
            if (button == MouseButtons.Right) { _held = -1; return; }      // changed its mind: the skill is not thrown
            if (button != MouseButtons.Left && button != MouseButtons.Middle) return;
            int chip = ChipAt(p);
            if (chip == 0) OtherPlace();
            else if (chip == 1) NextBot();
            else if (chip == 2) _arena.BotFights = !_arena.BotFights;
            else if (OverNestButton(p)) GoHome();
            else _firing = true;
        }

        private void OtherPlace()
        {
            PkPlace other = _arena.Place == PkPlace.Stage ? PkPlace.Desktop : PkPlace.Stage;
            BeginInvoke(new Action(delegate { if (PlaceRequested != null) PlaceRequested(other); }));
        }

        // One kind after the other, then nobody, then from the start.
        private void NextBot()
        {
            int next = (int)_arena.BotKind + 1;
            if (!_arena.BotOn) _arena.BotKind = MascotCatalog.All[0];
            else if (next < MascotCatalog.All.Length) _arena.BotKind = MascotCatalog.All[next];
            else _arena.BotOn = false;
        }

        // True when the key belongs to the fight.
        internal bool TakeKey(int key, bool down)
        {
            int slot = key == 'Q' ? 0 : key == 'W' ? 1 : key == 'E' ? 2 : key == 'R' ? 3 : -1;
            if (slot >= 0)
            {
                if (down) Hold(slot);
                else if (_held == slot) Throw();
                return true;
            }
            if (key == 'B') { if (down) GoHome(); return true; }
            if (key == 27) { if (down) BeginInvoke(new Action(AskOff)); return true; }
            return false;
        }

        private void Hold(int slot)
        {
            if (_held == slot) return;       // the key repeats while it is down
            CastResult may = _arena.CanCast(_arena.Me, slot);
            if (may == CastResult.Done || may == CastResult.Busy) { _held = slot; return; }
            _held = -1;
            Explain(may, slot);
        }

        private void Throw()
        {
            int slot = _held;
            _held = -1;
            _arena.Follow(CursorX, CursorY);
            CastResult done = _arena.Cast(_arena.Me, slot, _arena.AimOf(slot, CursorX, CursorY));
            if (done != CastResult.Done) Explain(done, slot);
        }

        private void Explain(CastResult why, int slot)
        {
            switch (why)
            {
                case CastResult.Locked: Notice("Cần " + SkillBook.UnlockStar(slot) + "★ để mở " + _arena.Me.Skill(slot).Name); break;
                case CastResult.Cooling: Notice("Chiêu " + SkillBook.KeyNames[slot] + " còn hồi " + Math.Ceiling(_arena.Me.Cooldown[slot]) + " giây"); break;
                case CastResult.NoMana: Notice("Chưa đủ mana. Bấm B để về tổ hồi mana"); break;
                case CastResult.Busy: Notice("Đang bị khống chế hoặc đang ra chiêu"); break;
            }
        }

        // On the way home or resting there, the same key calls it back.
        private void GoHome()
        {
            PkFighter me = _arena.Me;
            if (me.GoingHome || me.Resting) { _arena.LeaveHome(); return; }
            if (_arena.GoHome(me)) return;
            if (me.NestWait > 0f && me.Alive) Notice("Về tổ còn chờ " + Math.Ceiling(me.NestWait) + " giây");
        }

        private void Notice(string text, float seconds = 1.8f)
        {
            _notice = text;
            _noticeLeft = seconds;
        }

        // The ordinary way of the keys, for when they could not be picked up early.
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            _packet = e.KeyCode == Keys.Packet;
            if (!e.Control && !e.Alt && TakeKey((int)e.KeyCode, true)) e.Handled = e.SuppressKeyPress = true;
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (TakeKey((int)e.KeyCode, false)) e.Handled = true;
        }

        // Letters a typing program has already changed: Ư was W, Ê was E, the hook above comes from R.
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (!_packet) return;
            _packet = false;
            char c = char.ToLowerInvariant(e.KeyChar);
            int key = "ưăơw".IndexOf(c) >= 0 ? 'W' : "êe".IndexOf(c) >= 0 ? 'E' : "ảẳẩẻểỉỏổởủửỷr".IndexOf(c) >= 0 ? 'R' : c == 'q' ? 'Q' : c == 'b' ? 'B' : 0;
            if (key == 0) return;
            TakeKey(key, true);
            TakeKey(key, false);
            e.Handled = true;
        }

        // ------------------------------------------------------------ what happens in the fight

        private void OnSkillCast(PkFighter f, MascotSkill skill)
        {
            int kind = SkillBook.FlameOf(skill, f.Gear.BreathCode);
            Color glow = SkillBook.GlowOf(skill, f.Gear.BreathCode);
            PointF m = f.Mouth;
            if (skill.Shape == SkillShape.Aura)
            {
                _fx.Burst(ToX(f.X), ToY(f.Y), kind, glow, 18, 300f, 34f);
                _fx.Shockwave(ToX(f.X), ToY(f.Y), glow, 0.40f, 40f);
            }
            else if (skill.Shape == SkillShape.Bolt || skill.Shape == SkillShape.Net) _fx.Burst(ToX(m.X), ToY(m.Y), kind, glow, 7, 170f, 26f);
            else if (skill.Shape == SkillShape.Dash) _fx.Shockwave(ToX(f.X), ToY(f.Y), glow, 0.35f, 26f);
        }

        private void OnSkillLanded(PkFighter f, MascotSkill skill, float x, float y)
        {
            int kind = SkillBook.FlameOf(skill, f.Gear.BreathCode);
            Color glow = SkillBook.GlowOf(skill, f.Gear.BreathCode);
            float px = ToX(x), py = ToY(y);
            switch (skill.Shape)
            {
                case SkillShape.Bolt: _fx.Burst(px, py, kind, glow, 9, 230f, 30f); break;
                case SkillShape.Beam: _fx.Sparks(px, py, glow, 7, 420f); break;
                case SkillShape.Net:
                    _marks.Add(new Mark { X = x, Y = y, Radius = skill.Radius, Life = 0.75f, Full = 0.75f, Kind = kind, Glow = glow, Turn = (float)_rng.NextDouble() });
                    _fx.Burst(px, py, kind, glow, 12, 300f, 30f);
                    _fx.Shockwave(px, py, glow, 0.32f, skill.Radius * 0.4f);
                    break;
                case SkillShape.Blast:
                    _fx.Burst(px, py, kind, glow, 26, skill.Radius * 3.2f, 46f + skill.Radius * 0.12f);
                    _fx.Shockwave(px, py, glow, 0.45f, skill.Radius * 0.4f);
                    break;
                default: _fx.Burst(px, py, kind, glow, 12, 260f, 34f); break;
            }
        }

        private void OnSaid(PkFighter f, string text, Color color, bool big)
        {
            Actor a;
            if (!_actors.TryGetValue(f, out a)) return;
            if (a.Cries.Count > 0 && a.Cries[a.Cries.Count - 1].Text == text) a.Cries.RemoveAt(a.Cries.Count - 1);
            if (a.Cries.Count > 3) a.Cries.RemoveAt(0);
            float life = big ? 1.4f : 1f;
            a.Cries.Add(new Cry { Text = text, Color = color, Life = life, Full = life });
        }

        private void OnWounded(PkFighter f, int amount, bool crit, bool onShield)
        {
            Actor a;
            if (_actors.TryGetValue(f, out a)) (onShield ? a.Shield : a.Health).Add(amount, crit);
        }

        private static void StepWords(Actor a, float dt)
        {
            a.Health.Step(dt);
            a.Shield.Step(dt);
            float lowest = float.MinValue;
            for (int i = a.Cries.Count - 1; i >= 0; i--)
            {
                Cry c = a.Cries[i];
                c.Life -= dt;
                if (c.Life <= 0f) { a.Cries.RemoveAt(i); continue; }
                c.Rise = Math.Max(c.Rise + 0.5f * dt, lowest + 1f);      // counted in lines; a newer one pushes the older ones up
                lowest = c.Rise;
            }
        }

        // ------------------------------------------------------------ one frame

        public void StepArena(float dt)
        {
            if (IsDisposed) return;
            _time += dt;
            // A screen that was unplugged or changed its size ends the fight.
            _screenCheck += dt;
            if (_screenCheck > 1f)
            {
                _screenCheck = 0f;
                if (Screen.FromControl(this).Bounds != Bounds) { AskOff(); return; }
            }

            PkFighter me = _arena.Me;
            if (!me.Alive) _held = -1;
            _arena.Follow(CursorX, CursorY);
            me.Firing = _firing && _held < 0 && !me.Resting;
            _arena.Step(dt);
            _fx.Step(dt);
            _low.Step(dt);
            if (_scenery != null) StepEye(me, dt);

            for (int i = _marks.Count - 1; i >= 0; i--)
            {
                _marks[i].Life -= dt;
                if (_marks[i].Life <= 0f) _marks.RemoveAt(i);
            }
            _noticeLeft = Math.Max(0f, _noticeLeft - dt);
            for (int i = 0; i < SkillBook.Slots; i++)
            {
                bool cooling = me.Cooldown[i] > 0f;
                if (_wasCooling[i] && !cooling) _readyFlash[i] = 0.6f;
                _wasCooling[i] = cooling;
                _readyFlash[i] = Math.Max(0f, _readyFlash[i] - dt);
            }

            List<PkFighter> gone = null;
            foreach (KeyValuePair<PkFighter, Actor> kv in _actors)
                if (!_arena.Fighters.Contains(kv.Key)) { if (gone == null) gone = new List<PkFighter>(); gone.Add(kv.Key); }
            if (gone != null) foreach (PkFighter f in gone) { _actors[f].R.Dispose(); _actors.Remove(f); }
            foreach (PkFighter f in _arena.Fighters) StepActor(f, dt);

            DrawFrame();
            if (_stage != null) _stage.Put(255);
            else using (Graphics g = CreateGraphics()) ShowPicture(g);

            // The bar and the map let what is behind them shine through while the own mascot is there.
            FadeFor(me, BarPlace(), ref _panelSeen, dt);
            if (_map != null)
            {
                FadeFor(me, MapPlace(), ref _mapSeen, dt);
                _mapWait -= dt;
                if (_mapWait <= 0f)
                {
                    _mapWait = 0.045f;
                    DrawMap();
                    _map.Put((byte)(255f * _mapSeen));
                }
            }
            _panelWait -= dt;
            if (_panelWait <= 0f)
            {
                _panelWait = 0.03f;     // thirty times a second is plenty for clocks and bars
                DrawPanel();
                _panel.Put((byte)(255f * _panelSeen));
            }
            if (_panel.Visible) return;
            if (_stage != null) _stage.Show();
            _panel.Show();
            if (_map != null) _map.Show();
        }

        private void FadeFor(PkFighter me, RectangleF place, ref float seen, float dt)
        {
            RectangleF near = place;
            near.Inflate(90f * _k, 60f * _k);
            bool hidden = me.Alive && near.Contains(SeenX(me.X), SeenY(me.Y)) && !place.Contains(_cursor);
            seen += ((hidden ? 0.42f : 1f) - seen) * Ease(8f, dt);
        }

        // The view keeps the player's mascot in the middle and leans a little towards the cursor.
        private void StepEye(PkFighter me, float dt)
        {
            float w = _canvas.Width, h = _canvas.Height;
            float x = Math.Max(0f, Math.Min(_scenery.Width - w, ToX(me.X) - w * 0.5f + (_cursor.X - w * 0.5f) * 0.12f));
            float y = Math.Max(0f, Math.Min(_scenery.Height - h, ToY(me.Y) - h * 0.5f + (_cursor.Y - h * 0.5f) * 0.12f));
            // After falling it wakes up in its nest, far away: the view jumps there too.
            float ease = !_eyeSet || Math.Abs(x - _eyeX) > w * 0.6f || Math.Abs(y - _eyeY) > h * 0.6f ? 1f : Ease(7f, dt);
            _eyeSet = true;
            _eyeX += (x - _eyeX) * ease;
            _eyeY += (y - _eyeY) * ease;
            _camX = (int)Math.Round(_eyeX);
            _camY = (int)Math.Round(_eyeY);
        }

        private void ShowPicture(Graphics g)
        {
            IntPtr hdc = g.GetHdc();
            try { _canvas.CopyTo(hdc, 0, 0); }
            finally { g.ReleaseHdc(hdc); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_scenery != null) ShowPicture(e.Graphics);
        }

        // Every kind is drawn so that the bodies are about as big as the space in which they can be hit.
        private float SizeOf(PkFighter f, Dragon3DRenderer r)
        {
            float grown = (0.74f + 0.065f * (f.Form - 1)) * _k;
            if (f.Kind == MascotKind.Dragon) return 0.86f * grown;
            RectangleF box = r.GetFlightBox();
            return (f.Kind == MascotKind.Phoenix ? 285f : 215f) / box.Height * grown;
        }

        private void StepActor(PkFighter f, float dt)
        {
            Actor a;
            if (!_actors.TryGetValue(f, out a)) _actors[f] = a = new Actor { Time = _rng.NextDouble() * 6.0 };
            StepWords(a, dt);
            if (a.R == null || a.R.Kind != f.Kind)
            {
                if (a.R != null) a.R.Dispose();
                a.R = MascotCatalog.CreateRenderer(f.Kind, _assets);
                a.R.FreeAim = a.R.FinishLater = true;
                a.Placed = false;
            }
            Dragon3DRenderer r = a.R;
            r.FormStar = Math.Max(1, f.Form);
            a.Scale = SizeOf(f, r);
            a.Time += dt;
            float px = ToX(f.X), py = ToY(f.Y), s = a.Scale;

            if (f.Alive != a.WasAlive)
            {
                a.WasAlive = f.Alive;
                a.Placed = false;
                _fx.Burst(px, py, FlameKind(f), f.Look.GlowColor, 26, 380f, 46f);
                _fx.Shockwave(px, py, f.Look.GlowColor, 0.6f, 30f);
            }
            if (f.NirvanaLeft > a.LastNirvana + 1f) { r.PlayEvolution(s); _fx.Shockwave(px, py, Color.FromArgb(255, 220, 90), 0.8f, 40f); }
            a.LastNirvana = f.NirvanaLeft;
            if (!f.Alive) return;

            bool aiming = f.Firing || f.CastLeft > 0f || f.Beam != null;
            float aimX = f.AimX, aimY = f.AimY;
            if (f.Beam != null)
            {
                aimX = f.Beam.X + (float)Math.Cos(f.Beam.Angle) * 500f;
                aimY = f.Beam.Y + (float)Math.Sin(f.Beam.Angle) * 500f;
            }
            float pitch;
            if (aiming) pitch = (float)(Math.Atan2(aimY - f.Y, Math.Max(40f, Math.Abs(aimX - f.X))) * 180.0 / Math.PI);
            else pitch = (float)(Math.Atan2(f.VY, 260f + Math.Abs(f.VX)) * 180.0 / Math.PI) * 0.8f - 5f;
            pitch = Math.Max(-62f, Math.Min(62f, pitch));
            a.Pitch += (pitch - a.Pitch) * Ease(aiming ? 16f : 8f, dt);
            a.Side += (f.Facing - a.Side) * Ease(9f, dt);
            float speed = (float)Math.Sqrt(f.VX * f.VX + f.VY * f.VY) * _k;
            a.Speed += (Math.Max(f.Resting ? 0f : 130f, speed) - a.Speed) * Ease(8f, dt);

            // The head goes where the middle of the body then comes to lie on the fighter's place.
            float headX, headY;
            PointF sway = r.GetHoverSway(a.Time, s);
            if (f.Kind == MascotKind.Dragon)
            {
                headX = px + a.Side * 74f * s;
                headY = py - 10f * s + sway.Y * 0.6f;
            }
            else
            {
                RectangleF box = r.GetFlightBox();
                headX = px - a.Side * (box.Left + box.Right) * 0.5f * s + sway.X * 0.22f;
                headY = py - (box.Top + box.Bottom) * 0.5f * s + sway.Y * 0.4f;
            }
            r.PerchBlend += ((f.Resting ? 1f : 0f) - r.PerchBlend) * Ease(5f, dt);
            if (!f.Resting && r.PerchBlend < 0.001f) r.PerchBlend = 0f;
            PointF rest = r.GetPerchHeadOffset(s), nest = new PointF(ToX(f.NestX), ToY(f.NestY) + PerchDrop * _k);
            if (f.IsMe && UsesDesktopNest) { PointF p = _perch(); nest = new PointF(p.X - Left, p.Y - Top); }
            headX += (nest.X + a.Side * rest.X - headX) * r.PerchBlend;
            headY += (nest.Y + rest.Y - headY) * r.PerchBlend;
            if (!a.Placed)
            {
                a.Placed = true;
                a.Side = f.Facing;
                r.FacingSign = f.Facing;
                r.Particles.Clear();
                r.ResetPose(headX, headY);
            }
            a.HeadX = headX;
            a.HeadY = headY;

            r.FacingSign = f.Facing;
            r.Breeze = f.Kind == MascotKind.Dragon && !f.Resting ? 42f * s : 0f;
            r.StepKinematics(dt, headX, headY, f.Facing >= 0f ? a.Pitch : 180f - a.Pitch, s, f.Look.SpineCount, a.Speed, f.Gear.WhiskerCode, nest, f.Look);
            if (f.Firing && f.Beam == null && f.VolleysLeft == 0 && f.StunLeft <= 0f || f.Beam != null && f.Beam.Pouring)
                r.StreamContinuous3DBreath(dt, f.Gear.BreathCode, s, f.VX * _k, f.VY * _k, new PointF(ToX(aimX), ToY(aimY)));
            PointF mouth = r.GetMouthWorldPos(s);
            f.MouthX = ToArenaX(mouth.X);
            f.MouthY = ToArenaY(mouth.Y);
        }

        private static float Ease(float rate, float dt) { return 1f - (float)Math.Exp(-rate * dt); }

        private static int FlameKind(PkFighter f) { return SkillBook.FlameOf(f.Skill(0), f.Gear.BreathCode); }

        // ------------------------------------------------------------ picture

        private void DrawFrame()
        {
            PkFighter me = _arena.Me;
            using (Graphics g = _canvas.BeginFrame())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                if (_scenery != null)
                {
                    _scenery.Lay(_canvas, _camX, _camY);
                    _canvas.Finish(g);
                }
                foreach (PkFighter f in _arena.Fighters)
                    if (!f.IsMe || !UsesDesktopNest) g.DrawImageUnscaled(_nest, (int)(SeenX(f.NestX) - _nest.Width * 0.5f), (int)(SeenY(f.NestY) + 58f * _k - _nest.Height * 0.5f));
                if (_held >= 0 && me.Alive) DrawRange(g, me, _held);

                g.Flush(FlushIntention.Sync);
                _low.Draw(g, _canvas, _camX, _camY, false, DrawGround, null);

                List<PkFighter> order = new List<PkFighter>(_arena.Fighters);
                order.Sort(delegate(PkFighter a, PkFighter b) { return a.Y.CompareTo(b.Y); });
                foreach (PkFighter f in order)
                {
                    if (!f.Alive || !InView(f, 420f)) continue;
                    Actor a = _actors[f];
                    a.R.Target = _canvas;
                    a.R.RenderDragon(g, _camX, _camY, _canvas.Width, _canvas.Height, f.Look, f.Gear, a.Scale, f.Look.SpineCount, a.Speed, false, f.Firing || f.Beam != null ? 1f : 0.3f);
                }

                _fx.Draw(g, _canvas, _camX, _camY, true, DrawFire, DrawHearts);
                _canvas.Finish(g);

                foreach (PkFighter f in order) if (f.Alive && InView(f, 90f)) DrawBars(g, f, _actors[f]);
                foreach (PkFighter f in _arena.Fighters)
                    if (!f.Alive && !f.IsMe && f.RespawnLeft > 0f) DrawLabel(g, "Hồi sinh " + f.RespawnLeft.ToString("F1", CultureInfo.InvariantCulture) + "s", _fName, Color.FromArgb(255, 180, 140), SeenX(f.NestX), SeenY(f.NestY));
                foreach (PkFighter f in order) if (InView(f, 90f)) DrawWords(g, f, _actors[f]);
                if (!me.Alive) DrawText(g, "HỒI SINH SAU " + Math.Max(1, (int)Math.Ceiling(me.RespawnLeft)), _fHuge, Color.FromArgb(255, 214, 120), _canvas.Width * 0.5f, _canvas.Height * 0.40f);
            }
        }

        // The strip at the bottom. Everything in it is placed as if it were drawn on the whole screen.
        private void DrawPanel()
        {
            using (Graphics g = _panel.Canvas.BeginFrame())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.TranslateTransform(Left - _panel.Left, Top - _panel.Top);
                DrawScore(g);
                DrawChips(g);
                DrawSkillBar(g, _arena.Me);
            }
        }

        // Under the mascots.
        private void DrawGround()
        {
            if (_scenery != null)
                for (int i = 0; i < PkStage.Braziers.Length; i++)
                {
                    PointF b = PkStage.Braziers[i];
                    float flicker = 0.34f + 0.07f * (float)Math.Sin(_time * 9f + i * 2f) + 0.05f * (float)Math.Sin(_time * 23f + i * 5f);
                    _low.Glow(SeenX(b.X), SeenY(b.Y), 330f * _k, Color.FromArgb(255, 150, 60), flicker);
                }
            foreach (PkFighter f in _arena.Fighters)
            {
                if (f.Resting) _low.NestGlow(SeenX(f.NestX), SeenY(f.NestY) + 40f * _k, 120f * _k, 1f, Color.FromArgb(70, 160, 255));
                if (!f.Alive) continue;
                if (f.Shield > 0f) _low.Wings(SeenX(f.X), SeenY(f.Y), 118f * _k, ShieldPower(f), FlameKind(f), ShieldGlow(f), true);
                if (f.SafeLeft > 0f) _low.Ring(SeenX(f.X), SeenY(f.Y), 300f * _k, Color.FromArgb(255, 222, 130), Math.Min(1f, f.SafeLeft * 3f) * (0.55f + 0.2f * (float)Math.Sin(_time * 7f)));
            }
            foreach (PkShot s in _arena.Shots)
                if (s.Skill.Shape == SkillShape.Blast)
                    _low.Warning(SeenX(s.X), SeenY(s.Y), s.Skill.Radius * _k, Math.Min(1f, s.Age / Math.Max(0.05f, s.Life)), KindOf(s), GlowOf(s));
        }

        private static float ShieldPower(PkFighter f)
        {
            float p = 0.45f + 0.55f * Math.Min(1f, f.Shield / Math.Max(1f, f.ShieldMax));
            // It flickers shortly before it is over.
            return !f.IsRemote && f.ShieldLeft < 0.7f && (int)(f.ShieldLeft * 12f) % 2 == 0 ? p * 0.45f : p;
        }

        private static Color ShieldGlow(PkFighter f) { return SkillBook.GlowOf(f.Skill(2), f.Gear.BreathCode); }
        private static int KindOf(PkShot s) { return SkillBook.FlameOf(s.Skill, s.Owner.Gear.BreathCode); }
        private static Color GlowOf(PkShot s) { return SkillBook.GlowOf(s.Skill, s.Owner.Gear.BreathCode); }

        // Over the mascots.
        private void DrawFire()
        {
            foreach (PkFighter f in _arena.Fighters)
            {
                if (!f.Alive) continue;
                float x = SeenX(f.X), y = SeenY(f.Y);
                if (f.Shield > 0f) _fx.Wings(x, y, 118f * _k, ShieldPower(f), FlameKind(f), ShieldGlow(f), false);
                if (f.BurnLeft > 0f) _fx.Flames(x, y + 30f * _k, 74f * _k, Math.Min(1f, f.BurnLeft * 2.5f), 1, 3);
                if (f.RootLeft > 0f) _fx.Bonds(x, y + 6f * _k, 74f * _k, Math.Min(1f, f.RootLeft * 5f), 1, Color.FromArgb(255, 140, 40), 2);
                if (f.DashLeft > 0f) _fx.Flames(x - f.Facing * 30f * _k, y + 20f * _k, 110f * _k, 1f, FlameKind(f), 1);
            }
            foreach (Mark m in _marks)
            {
                float gone = 1f - m.Life / m.Full;
                _fx.Web(SeenX(m.X), SeenY(m.Y), m.Radius * _k, m.Turn + gone * 0.5f, Math.Min(1f, 0.55f + gone * 5f), Math.Min(1f, m.Life / m.Full * 1.8f), m.Kind, m.Glow, 3);
            }
            foreach (PkShot s in _arena.Shots)
            {
                float x = SeenX(s.X), y = SeenY(s.Y);
                if (s.Skill.Shape == SkillShape.Bolt) _fx.FireBall(x, y, (float)Math.Atan2(s.VY, s.VX), s.Skill.Radius * 0.82f * _k, KindOf(s), GlowOf(s), s.Age, s.Seed);
                else if (s.Skill.Shape == SkillShape.Net) _fx.Web(x, y, s.Skill.Radius * 0.75f * _k, s.Age * 9f, Math.Min(1f, 0.10f + 0.75f * s.Age / Math.Max(0.1f, s.Life)), 1f, KindOf(s), GlowOf(s), s.Seed);
                else if (s.Pouring) _fx.Torrent(x, y, s.Angle, s.Age - s.Skill.Delay, s.Life - s.Age, s.Skill.Range * _k, s.Skill.Radius * _k, KindOf(s), GlowOf(s));
                else if (s.Skill.Shape == SkillShape.Beam) _fx.Gather(x, y, s.Angle, Math.Min(1f, s.Age / Math.Max(0.05f, s.Skill.Delay)), s.Skill.Range * _k, s.Skill.Radius * _k, KindOf(s), GlowOf(s), 1f);
            }
        }

        private void DrawHearts()
        {
            foreach (PkShot s in _arena.Shots)
            {
                float x = SeenX(s.X), y = SeenY(s.Y);
                if (s.Skill.Shape == SkillShape.Bolt) _fx.FireBallHeart(x, y, s.Skill.Radius * 0.82f * _k, GlowOf(s), s.Age);
                else if (s.Pouring) _fx.TorrentHeart(x, y, s.Angle, s.Age - s.Skill.Delay, s.Life - s.Age, s.Skill.Range * _k, s.Skill.Radius * _k, GlowOf(s));
            }
        }

        // ------------------------------------------------------------ where a skill will strike

        private void DrawRange(Graphics g, PkFighter me, int slot)
        {
            MascotSkill skill = me.Skill(slot);
            Color c = SkillBook.GlowOf(skill, me.Gear.BreathCode);
            PointF from = me.Mouth;
            if (skill.Shape == SkillShape.Dash || skill.Shape == SkillShape.Blast && skill.Range <= 0f || skill.Shape == SkillShape.Aura) from = new PointF(me.X, me.Y);
            PointF aim = _arena.AimOf(slot, CursorX, CursorY);
            float x = SeenX(from.X), y = SeenY(from.Y), dx = SeenX(aim.X) - x, dy = SeenY(aim.Y) - y, far = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy)), reach = skill.Range * _k;
            float deg = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(54, c)))
            using (Pen rim = new Pen(Color.FromArgb(200, c), 2f * _u))
            using (Pen faint = new Pen(Color.FromArgb(95, c), 1.4f * _u))
            {
                switch (skill.Shape)
                {
                    case SkillShape.Bolt:
                        float half = (skill.Count - 1) * 0.5f * skill.Spread + (float)(Math.Atan2(skill.Radius, skill.Range * 0.5f) * 180.0 / Math.PI);
                        g.FillPie(fill, x - reach, y - reach, reach * 2f, reach * 2f, deg - half, half * 2f);
                        g.DrawPie(rim, x - reach, y - reach, reach * 2f, reach * 2f, deg - half, half * 2f);
                        break;
                    case SkillShape.Net:
                    case SkillShape.Blast:
                        float at = skill.Range <= 0f ? 0f : Math.Min(reach, far), r = skill.Radius * _k;
                        if (reach > 0f) g.DrawEllipse(faint, x - reach, y - reach, reach * 2f, reach * 2f);
                        float tx = x + dx / far * at, ty = y + dy / far * at;
                        g.FillEllipse(fill, tx - r, ty - r, r * 2f, r * 2f);
                        g.DrawEllipse(rim, tx - r, ty - r, r * 2f, r * 2f);
                        break;
                    case SkillShape.Beam:
                    case SkillShape.Dash:
                        float wide = skill.Radius * _k, length = skill.Shape == SkillShape.Dash ? Math.Min(reach, Math.Max(120f * _k, far)) : reach;
                        GraphicsState saved = g.Save();
                        g.TranslateTransform(x, y);
                        g.RotateTransform(deg);
                        g.FillRectangle(fill, 0f, -wide, length, wide * 2f);
                        g.DrawRectangle(rim, 0f, -wide, length, wide * 2f);
                        g.DrawLines(rim, new PointF[] { new PointF(length - wide, -wide * 0.6f), new PointF(length - wide * 0.4f, 0f), new PointF(length - wide, wide * 0.6f) });
                        g.Restore(saved);
                        break;
                    default:
                        float own = 125f * _k;
                        g.FillEllipse(fill, x - own, y - own, own * 2f, own * 2f);
                        g.DrawEllipse(rim, x - own, y - own, own * 2f, own * 2f);
                        break;
                }
            }
        }

        // ------------------------------------------------------------ name, health and mana over a mascot

        private void DrawText(Graphics g, string text, Font font, Color c, float x, float y) { _ink.Write(g, text, font, c, x, y, false); }

        // On a dark plate: there may be anything behind it, a white page as well as a black one.
        private void DrawLabel(Graphics g, string text, Font font, Color c, float x, float y) { _ink.Write(g, text, font, c, x, y, true); }

        private static void FillBar(Graphics g, float x, float y, float w, float h, float part, Color a, Color b)
        {
            float fill = w * Math.Max(0f, Math.Min(1f, part));
            if (fill < 0.6f) return;
            using (LinearGradientBrush br = new LinearGradientBrush(new RectangleF(x - 1f, y - 1f, w + 2f, h + 2f), a, b, LinearGradientMode.Vertical)) g.FillRectangle(br, x, y, fill, h);
        }

        private static readonly Color ManaTop = Color.FromArgb(96, 178, 255), ManaLow = Color.FromArgb(28, 92, 220);

        private RectangleF BarOf(Actor a)
        {
            float w = 132f * Math.Max(0.72f, _k), h = Math.Max(8f, 12f * _k) + Math.Max(3f, 4.5f * _k);
            float x = a.HeadX - _camX - w * 0.5f, y = a.HeadY - _camY - Math.Max(52f * a.Scale, a.R.HeadRoom) - h - 9f;
            return new RectangleF(Math.Max(4f, Math.Min(_canvas.Width - w - 4f, x)), Math.Max(34f * Math.Max(0.8f, _k), y), w, h);     // the name above it has to fit too
        }

        // Beside the bar: what it has just lost. Above the name: what happened to it.
        private void DrawWords(Graphics g, PkFighter f, Actor a)
        {
            if (a.R == null || !a.Placed && a.Cries.Count == 0) return;
            RectangleF bar = BarOf(a);
            DrawTally(g, a.Health, bar, 0f, a.Health.Crit ? Color.FromArgb(255, 226, 70) : Color.FromArgb(255, 126, 92));
            DrawTally(g, a.Shield, bar, a.Health.Seen > 0f ? 1f : 0f, Color.FromArgb(150, 225, 255));
            float line = _fKey.Size * 1.45f, y = bar.Y - 19f * Math.Max(0.8f, _k) - line;
            foreach (Cry c in a.Cries)
            {
                int alpha = (int)(255 * Math.Min(1f, c.Life * 3f));
                DrawLabel(g, c.Text, _fKey, Color.FromArgb(alpha, c.Color), bar.X + bar.Width * 0.5f, Math.Max(line * 0.6f, y - c.Rise * line));
            }
        }

        private void DrawTally(Graphics g, Tally t, RectangleF bar, float line, Color color)
        {
            if (t.Seen <= 0f || t.Sum <= 0) return;
            string text = "-" + t.Sum.ToString("N0") + (t.Crit && line == 0f ? "!" : "");
            Font font = _fTally[Math.Min(_fTally.Length - 1, (int)(t.Pop * _fTally.Length))];
            float half = g.MeasureString(text, font).Width * 0.5f, x = bar.Right + 10f + half;
            if (x + half > _canvas.Width) x = bar.X - 10f - half;
            DrawLabel(g, text, font, Color.FromArgb((int)(255 * t.Seen), color), x, bar.Y + bar.Height * 0.5f + line * _fName.Size * 1.6f - (1f - t.Seen) * 14f * _u);
        }

        private void DrawBars(Graphics g, PkFighter f, Actor a)
        {
            RectangleF bar = BarOf(a);
            float w = bar.Width, low = Math.Max(3f, 4.5f * _k), h = bar.Height - low, x = bar.X, y = bar.Y;
            using (SolidBrush back = new SolidBrush(Color.FromArgb(225, 12, 8, 20)))
            using (Pen rim = new Pen(f.FlashLeft > 0.02f ? Color.White : f.IsMe ? Color.FromArgb(230, 110, 245, 170) : Color.FromArgb(230, 255, 110, 90), 1.4f))
            {
                g.FillRectangle(back, x - 2f, y - 2f, w + 4f, h + low + 5f);
                g.DrawRectangle(rim, x - 2f, y - 2f, w + 4f, h + low + 5f);
            }
            // The shield lies on top of the health; together they never leave the bar.
            float all = Math.Max(f.MaxHp, f.Hp + f.Shield), hp = f.Hp / all;
            if (f.IsMe) FillBar(g, x, y, w, h, hp, Color.FromArgb(120, 250, 150), Color.FromArgb(28, 150, 70));
            else FillBar(g, x, y, w, h, hp, Color.FromArgb(255, 128, 100), Color.FromArgb(178, 28, 34));
            if (f.Shield > 0f) FillBar(g, x + w * hp, y, w * f.Shield / all, h, 1f, Color.FromArgb(250, 252, 255), Color.FromArgb(168, 196, 226));
            using (Pen notch = new Pen(Color.FromArgb(110, 0, 0, 0), 1f))
                for (float v = 10000f; v < all; v += 10000f) g.DrawLine(notch, x + w * v / all, y, x + w * v / all, y + h * 0.6f);
            FillBar(g, x, y + h + 1.5f, w, low, f.Mana / f.MaxMana, ManaTop, ManaLow);
            DrawLabel(g, f.Star + "★ " + f.Name, _fName, f.IsMe ? Color.FromArgb(190, 255, 214) : Color.FromArgb(255, 222, 150), x + w * 0.5f, y - 14f * Math.Max(0.8f, _k));
        }

        private static readonly Color PlateTop = Color.FromArgb(226, 44, 30, 60), PlateLow = Color.FromArgb(238, 15, 10, 26);

        // To the left of the skill bar.
        private void DrawScore(Graphics g)
        {
            RectangleF bar = BarPlace();
            float line = 19f * _u, w = 232f * _u, h = line * _arena.Fighters.Count + 12f * _u, x = bar.X - w - 8f * _u + 10f * _u, y = bar.Bottom - h + 6f * _u;
            using (GraphicsPath plate = UiDraw.RoundRect(bar.X - w - 8f * _u, y - 6f * _u, w, h, 9f * _u))
            using (SolidBrush back = new SolidBrush(Color.FromArgb(214, 18, 12, 30)))
            using (Pen rim = new Pen(Color.FromArgb(120, 214, 168, 78), 1.2f * _u))
            using (SolidBrush mine = new SolidBrush(Color.FromArgb(190, 255, 214)))
            using (SolidBrush other = new SolidBrush(Color.FromArgb(255, 222, 150)))
            {
                g.FillPath(back, plate);
                g.DrawPath(rim, plate);
                foreach (PkFighter f in _arena.Fighters)
                {
                    string name = f.Name.Length > 17 ? f.Name.Substring(0, 16) + "…" : f.Name;
                    g.DrawString(name, _fBold, f.IsMe ? mine : other, x, y);
                    g.DrawString("Hạ " + f.Kills + "  •  Gục " + f.Deaths, _fSmall, f.IsMe ? mine : other, x + 136f * _u, y);
                    y += line;
                }
            }
        }

        // ------------------------------------------------------------ skill bar

        private PointF SlotAt(int slot) { return new PointF(_canvas.Width * 0.5f + (slot - 1.5f) * 70f * _u + 6f * _u, _canvas.Height - 81f * _u); }
        private PointF NestButtonAt() { return new PointF(_canvas.Width * 0.5f + 196f * _u, _canvas.Height - 77f * _u); }

        private static bool Within(Point p, PointF c, float r) { return (p.X - c.X) * (p.X - c.X) + (p.Y - c.Y) * (p.Y - c.Y) <= r * r; }

        private bool OverNestButton(Point p) { return Within(p, NestButtonAt(), 22f * _u); }

        private RectangleF BarPlace()
        {
            float w = 520f * _u, h = 112f * _u;
            return new RectangleF((_canvas.Width - w) * 0.5f, _canvas.Height - h - 6f * _u, w, h);
        }

        // Small buttons to the right of the skill bar: where to fight, who the training partner is, and whether it fights back.
        private RectangleF ChipPlace(int chip)
        {
            RectangleF bar = BarPlace();
            return new RectangleF(bar.Right + 8f * _u, bar.Bottom - (3 - chip) * 34f * _u + 4f * _u, 200f * _u, 30f * _u);
        }

        private int Chips { get { return _arena.FriendCount > 0 ? 1 : _arena.BotOn ? 3 : 2; } }

        private int ChipAt(Point p)
        {
            for (int i = 0; i < Chips; i++) if (ChipPlace(i).Contains(p)) return i;
            return -1;
        }

        private static string NameOf(PkPlace place) { return place == PkPlace.Stage ? "Võ đài" : "Màn hình"; }

        private void DrawChips(Graphics g)
        {
            for (int i = 0; i < Chips; i++)
            {
                RectangleF rc = ChipPlace(i);
                bool over = rc.Contains(_cursor), lit = i == 0 || (i == 1 ? _arena.BotOn : _arena.BotFights);
                string text = i == 0 ? "Nơi đấu: " + NameOf(_arena.Place)
                    : i == 1 ? "Máy tập: " + (_arena.BotOn ? MascotCatalog.GetName(_arena.BotKind) : "TẮT") : "Máy đánh trả: " + (_arena.BotFights ? "BẬT" : "TẮT");
                using (GraphicsPath plate = UiDraw.RoundRect(rc.X, rc.Y, rc.Width, rc.Height, 9f * _u))
                using (SolidBrush back = new SolidBrush(!lit ? Color.FromArgb(over ? 245 : 214, 40, 34, 52) : i == 0 ? Color.FromArgb(over ? 245 : 226, 128, 54, 30) : Color.FromArgb(over ? 245 : 222, 78, 54, 112)))
                using (Pen rim = new Pen(over ? Color.FromArgb(255, 255, 224, 130) : Color.FromArgb(150, 214, 168, 78), 1.3f * _u))
                {
                    g.FillPath(back, plate);
                    g.DrawPath(rim, plate);
                }
                DrawText(g, text, _fBold, Color.White, rc.X + rc.Width * 0.5f, rc.Y + rc.Height * 0.5f);
            }
            RectangleF top = ChipPlace(0);
            RemoteDragonPeer there = _arena.Elsewhere;
            string news = there != null ? (there.Nickname.Length > 14 ? there.Nickname.Substring(0, 13) + "…" : there.Nickname) + " đang ở " + NameOf(_arena.Place == PkPlace.Stage ? PkPlace.Desktop : PkPlace.Stage) + ": bấm để sang"
                : _arena.FriendCount == 0 && _room.InRoom && _room.Peers.Count > 0 ? "Bạn trong phòng chưa bấm PK" : null;
            if (news != null) DrawLabel(g, news, _fSmall, Color.FromArgb(190, 220, 255), top.X + top.Width * 0.5f, top.Y - 12f * _u);
        }

        // ------------------------------------------------------------ small map

        // In the lower right corner; above the buttons where there is no space beside them.
        private Rectangle MapPlace()
        {
            float w = 244f * _u, h = w * PkStage.Height / PkStage.Width, x = _canvas.Width - w - 12f * _u, y = _canvas.Height - h - 12f * _u;
            RectangleF chip = ChipPlace(0);
            if (x < chip.Right + 8f * _u) y = chip.Y - h - 28f * _u;
            return Rectangle.Round(new RectangleF(x, y, w, h));
        }

        private Bitmap PaintMapBack(int w, int h)
        {
            Bitmap back = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            float r = 9f * _u;
            using (Bitmap small = PkScenery.Small(w, h))
            using (TextureBrush paint = new TextureBrush(small))
            using (GraphicsPath edge = UiDraw.RoundRect(1.5f, 1.5f, w - 3f, h - 3f, r))
            using (SolidBrush shade = new SolidBrush(Color.FromArgb(64, 8, 6, 20)))
            using (Pen gold = new Pen(Color.FromArgb(240, 214, 168, 78), 2.4f * _u))
            using (Graphics g = Graphics.FromImage(back))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPath(paint, edge);
                g.FillPath(shade, edge);
                g.DrawPath(gold, edge);
            }
            return back;
        }

        private void DrawMap()
        {
            LayeredCanvas canvas = _map.Canvas;
            float k = canvas.Width / PkStage.Width, per = k / _k;
            using (Graphics g = canvas.BeginFrame())
            using (Pen view = new Pen(Color.FromArgb(235, 255, 255, 255), 1.5f * _u))
            using (SolidBrush cloud = new SolidBrush(Color.FromArgb(225, 226, 238, 255)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawImageUnscaled(_mapBack, 0, 0);
                foreach (PkFighter f in _arena.Fighters)
                {
                    float x = f.NestX * k, y = f.NestY * k, r = 5.5f * _u;
                    using (Pen rim = new Pen(SideColor(f), 1.6f * _u))
                    {
                        g.FillEllipse(cloud, x - r, y - r * 0.6f, r * 2f, r * 1.2f);
                        g.DrawEllipse(rim, x - r, y - r * 0.6f, r * 2f, r * 1.2f);
                    }
                }
                g.DrawRectangle(view, _camX * per, _camY * per, _canvas.Width * per - 1f, _canvas.Height * per - 1f);
                // The own mascot last, on top of the others.
                foreach (PkFighter f in _arena.Fighters) if (!f.IsMe && f.Alive) DrawFace(g, f, k);
                if (_arena.Me.Alive) DrawFace(g, _arena.Me, k);
            }
        }

        private static Color SideColor(PkFighter f) { return f.IsMe ? Color.FromArgb(255, 110, 245, 170) : Color.FromArgb(255, 255, 96, 78); }

        private void DrawFace(Graphics g, PkFighter f, float k)
        {
            int side = (int)(25f * _u);
            string key = f.Kind + "/" + f.Form + "/" + f.IsMe;
            Bitmap face;
            if (!_faces.TryGetValue(key, out face))
            {
                _faces[key] = face = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
                using (Graphics d = Graphics.FromImage(face))
                {
                    d.SmoothingMode = SmoothingMode.AntiAlias;
                    DrawDisc(d, _assets.GetPortrait(_state, f.Kind, f.Form), side * 0.5f, side * 0.5f, side * 0.5f - 1.6f * _u, SideColor(f), 2f * _u);
                }
            }
            g.DrawImageUnscaled(face, (int)(f.X * k - side * 0.5f), (int)(f.Y * k - side * 0.5f));
        }

        private void RefreshIcons(PkFighter me)
        {
            string key = me.Kind + "/" + me.Star + "/" + me.Gear.BreathCode;
            if (key == _iconsFor) return;
            _iconsFor = key;
            for (int i = 0; i < _icons.Length; i++)
            {
                if (_icons[i] != null) _icons[i].Dispose();
                _icons[i] = PkEffects.Icon(_assets, me.Skill(i), me.Gear.BreathCode, (int)(58f * _u));
            }
        }

        // Frame, portrait and the picture of the nest: shrinking those pictures anew for every frame would take too long.
        private void RefreshPlate(PkFighter me, float x, float y, float w, float h)
        {
            string key = _assets.GetPortrait(_state, me.Kind, me.Form).GetHashCode() + "/" + me.Star;
            if (key == _plateFor) return;
            _plateFor = key;
            if (_plate != null) _plate.Dispose();
            _plate = new Bitmap((int)w + 8, (int)h + 8, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(_plate))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.TranslateTransform(3 - (int)x, 3 - (int)y);
                DrawPlate(g, x, y, w, h);
                DrawPortrait(g, me, x + 52f * _u, y + h * 0.5f, 42f * _u);
                DrawNestPicture(g);
            }
        }

        private void DrawPlate(Graphics g, float x, float y, float w, float h)
        {
            using (GraphicsPath plate = UiDraw.RoundRect(x, y, w, h, 16f * _u))
            using (LinearGradientBrush back = new LinearGradientBrush(new RectangleF(x, y - 1f, w, h + 2f), PlateTop, PlateLow, LinearGradientMode.Vertical))
            using (Pen gold = new Pen(Color.FromArgb(235, 214, 168, 78), 2f * _u))
            using (Pen thin = new Pen(Color.FromArgb(90, 255, 232, 170), 1f))
            {
                g.FillPath(back, plate);
                g.DrawPath(gold, plate);
                using (GraphicsPath inner = UiDraw.RoundRect(x + 4f * _u, y + 4f * _u, w - 8f * _u, h - 8f * _u, 13f * _u)) g.DrawPath(thin, inner);
            }
        }

        private void DrawSkillBar(Graphics g, PkFighter me)
        {
            RefreshIcons(me);
            RectangleF bar = BarPlace();
            float w = bar.Width, h = bar.Height, x = bar.X, y = bar.Y;
            RefreshPlate(me, x, y, w, h);
            g.DrawImageUnscaled(_plate, (int)x - 3, (int)y - 3);
            for (int i = 0; i < SkillBook.Slots; i++) DrawSlot(g, me, i);
            DrawNestButton(g, me);

            float bx = x + 106f * _u, bw = 300f * _u, by = _canvas.Height - 44f * _u;
            DrawValueBar(g, bx, by, bw, 14f * _u, (float)me.Hp / me.MaxHp, Color.FromArgb(122, 246, 150), Color.FromArgb(24, 140, 66),
                me.Hp.ToString("N0") + (me.Shield > 0f ? " (+" + ((int)me.Shield).ToString("N0") + ")" : "") + " / " + me.MaxHp.ToString("N0"));
            if (me.Shield > 0f)
            {
                float part = Math.Min(1f, me.Shield / me.MaxHp) * bw;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(190, 236, 244, 255))) g.FillRectangle(b, bx + bw - part, by, part, 4f * _u);
            }
            DrawValueBar(g, bx, by + 17f * _u, bw, 13f * _u, me.Mana / me.MaxMana, ManaTop, ManaLow, ((int)me.Mana).ToString("N0") + " / " + me.MaxMana.ToString("N0"));

            if (_noticeLeft > 0f) DrawLabel(g, _notice, _fKey, Color.FromArgb((int)(255 * Math.Min(1f, _noticeLeft * 2f)), 255, 214, 120), _canvas.Width * 0.5f, y - 20f * _u);
            else if (me.Resting) DrawLabel(g, "Đang nghỉ trong tổ, hồi mana nhanh…", _fKey, Color.FromArgb(150, 210, 255), _canvas.Width * 0.5f, y - 20f * _u);
            else if (me.GoingHome) DrawLabel(g, "Đang bay về tổ…", _fKey, Color.FromArgb(150, 210, 255), _canvas.Width * 0.5f, y - 20f * _u);
            DrawTip(g, me, y);
        }

        private void DrawValueBar(Graphics g, float x, float y, float w, float h, float part, Color a, Color b, string text)
        {
            using (SolidBrush back = new SolidBrush(Color.FromArgb(240, 8, 5, 14))) g.FillRectangle(back, x - 1.5f, y - 1.5f, w + 3f, h + 3f);
            FillBar(g, x, y, w, h, part, a, b);
            DrawText(g, text, _fSmall, Color.White, x + w * 0.5f, y + h * 0.5f);
        }

        private void DrawPortrait(Graphics g, PkFighter me, float x, float y, float r)
        {
            DrawDisc(g, _assets.GetPortrait(_state, me.Kind, me.Form), x, y, r, Color.FromArgb(240, 224, 178, 84), 2.6f * _u);
            DrawText(g, new string('★', me.Star), _fSmall, Color.FromArgb(255, 222, 110), x, y + r - 5f * _u);
        }

        private static void DrawDisc(Graphics g, Bitmap face, float x, float y, float r, Color edge, float wide)
        {
            using (GraphicsPath round = new GraphicsPath())
            using (LinearGradientBrush back = new LinearGradientBrush(new RectangleF(x - r, y - r, r * 2f, r * 2f), Color.FromArgb(84, 58, 104), Color.FromArgb(24, 15, 36), LinearGradientMode.Vertical))
            {
                round.AddEllipse(x - r, y - r, r * 2f, r * 2f);
                g.FillPath(back, round);
                GraphicsState saved = g.Save();
                g.SetClip(round);
                float s = r * 2.05f / Math.Max(face.Width, face.Height);
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g.DrawImage(face, x - face.Width * s * 0.5f, y - face.Height * s * 0.5f, face.Width * s, face.Height * s);
                g.Restore(saved);
            }
            using (Pen rim = new Pen(edge, wide)) g.DrawEllipse(rim, x - r, y - r, r * 2f, r * 2f);
        }

        private void DrawSlot(Graphics g, PkFighter me, int slot)
        {
            PointF c = SlotAt(slot);
            float r = 29f * _u;
            MascotSkill skill = me.Skill(slot);
            RectangleF rc = new RectangleF(c.X - r, c.Y - r, r * 2f, r * 2f);
            bool locked = !me.Unlocked(slot), cooling = me.Cooldown[slot] > 0f, poor = me.Mana < me.Cost(slot);
            if (_icons[slot] != null) g.DrawImageUnscaled(_icons[slot], (int)Math.Round(c.X - _icons[slot].Width * 0.5f), (int)Math.Round(c.Y - _icons[slot].Height * 0.5f));

            if (locked)
            {
                using (SolidBrush grey = new SolidBrush(Color.FromArgb(205, 26, 24, 34))) g.FillEllipse(grey, rc);
                DrawLock(g, c.X, c.Y - 5f * _u, 9f * _u);
                DrawText(g, SkillBook.UnlockStar(slot) + "★", _fBold, Color.FromArgb(255, 214, 110), c.X, c.Y + 14f * _u);
            }
            else if (cooling)
            {
                // The dark part shrinks clockwise until the skill is ready again.
                float left = Math.Min(1f, me.Cooldown[slot] / skill.Cooldown);
                using (SolidBrush dark = new SolidBrush(Color.FromArgb(196, 10, 8, 20))) g.FillPie(dark, rc.X, rc.Y, rc.Width, rc.Height, -90f + 360f * (1f - left), 360f * left);
                using (Pen hand = new Pen(Color.FromArgb(210, 255, 236, 180), 1.6f * _u))
                {
                    double a = (-90.0 + 360.0 * (1f - left)) * Math.PI / 180.0;
                    g.DrawLine(hand, c.X, c.Y, c.X + (float)Math.Cos(a) * r, c.Y + (float)Math.Sin(a) * r);
                }
                float sec = me.Cooldown[slot];
                DrawText(g, sec >= 1f ? ((int)Math.Ceiling(sec)).ToString() : sec.ToString("F1", CultureInfo.InvariantCulture), _fBig, Color.White, c.X, c.Y);
            }
            else if (poor)
                using (SolidBrush blue = new SolidBrush(Color.FromArgb(150, 18, 44, 128))) g.FillEllipse(blue, rc);

            bool ready = !locked && !cooling && !poor;
            Color edge = _held == slot ? Color.FromArgb(255, 255, 246, 190) : ready ? Color.FromArgb(245, 238, 186, 78) : Color.FromArgb(220, 112, 102, 128);
            using (Pen rim = new Pen(edge, (_held == slot ? 3.6f : 2.4f) * _u)) g.DrawEllipse(rim, rc);
            if (_readyFlash[slot] > 0f && ready)
            {
                float t = _readyFlash[slot] / 0.6f, wide = r + (1f - t) * 12f * _u;
                using (Pen flash = new Pen(Color.FromArgb((int)(230 * t), 255, 240, 160), 4f * _u)) g.DrawEllipse(flash, c.X - wide, c.Y - wide, wide * 2f, wide * 2f);
            }

            float kx = c.X - r * 0.74f, ky = c.Y + r * 0.74f, kr = 10f * _u;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(245, 28, 20, 42))) g.FillEllipse(b, kx - kr, ky - kr, kr * 2f, kr * 2f);
            using (Pen p = new Pen(edge, 1.3f * _u)) g.DrawEllipse(p, kx - kr, ky - kr, kr * 2f, kr * 2f);
            DrawText(g, SkillBook.KeyNames[slot], _fKey, Color.White, kx, ky);
            if (!locked) DrawText(g, me.Cost(slot).ToString(), _fBold, poor ? Color.FromArgb(255, 130, 130) : Color.FromArgb(150, 208, 255), c.X + r * 0.78f, c.Y + r * 0.78f);
        }

        private void DrawLock(Graphics g, float x, float y, float s)
        {
            using (Pen p = new Pen(Color.FromArgb(255, 226, 206, 150), 2.2f * _u))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 226, 206, 150)))
            {
                g.DrawArc(p, x - s * 0.55f, y - s * 1.05f, s * 1.1f, s * 1.3f, 180f, 180f);
                g.FillRectangle(b, x - s * 0.8f, y - s * 0.35f, s * 1.6f, s * 1.2f);
            }
        }

        private void DrawNestPicture(Graphics g)
        {
            PointF c = NestButtonAt();
            float r = 22f * _u;
            RectangleF rc = new RectangleF(c.X - r, c.Y - r, r * 2f, r * 2f);
            using (SolidBrush back = new SolidBrush(Color.FromArgb(255, 26, 44, 84))) g.FillEllipse(back, rc);
            GraphicsState saved = g.Save();
            using (GraphicsPath round = new GraphicsPath())
            {
                round.AddEllipse(rc);
                g.SetClip(round);
                float nw = r * 1.75f, nh = nw * _nest.Height / _nest.Width;
                g.DrawImage(_nest, c.X - nw * 0.5f, c.Y - nh * 0.5f, nw, nh);
            }
            g.Restore(saved);
        }

        private void DrawNestButton(Graphics g, PkFighter me)
        {
            PointF c = NestButtonAt();
            float r = 22f * _u;
            RectangleF rc = new RectangleF(c.X - r, c.Y - r, r * 2f, r * 2f);
            bool waiting = me.NestWait > 0f && !me.Resting;
            if (waiting)
            {
                float left = Math.Min(1f, me.NestWait / PkArena.NestCooldown);
                using (SolidBrush dark = new SolidBrush(Color.FromArgb(196, 10, 8, 20))) g.FillPie(dark, rc.X, rc.Y, rc.Width, rc.Height, -90f + 360f * (1f - left), 360f * left);
                DrawText(g, ((int)Math.Ceiling(me.NestWait)).ToString(), _fKey, Color.White, c.X, c.Y);
            }
            using (Pen rim = new Pen(waiting ? Color.FromArgb(220, 112, 102, 128) : Color.FromArgb(240, 120, 190, 255), 2.2f * _u)) g.DrawEllipse(rim, rc);
            DrawText(g, "B • Về tổ", _fSmall, Color.FromArgb(190, 220, 255), c.X, c.Y + r + 10f * _u);
        }

        // What a skill does, while the cursor rests on it.
        private void DrawTip(Graphics g, PkFighter me, float top)
        {
            string title = null, info = null, cost = null;
            for (int i = 0; i < SkillBook.Slots; i++)
            {
                if (!Within(_cursor, SlotAt(i), 29f * _u)) continue;
                MascotSkill s = me.Skill(i);
                title = SkillBook.KeyNames[i] + " • " + s.Name;
                info = s.Info;
                cost = "Tốn " + me.Cost(i) + " mana  •  Hồi chiêu " + s.Cooldown.ToString("0.#", CultureInfo.InvariantCulture) + " giây" + (me.Unlocked(i) ? "" : "  •  Mở khi đạt " + SkillBook.UnlockStar(i) + "★");
            }
            if (title == null && OverNestButton(_cursor))
            {
                title = "B • Về tổ";
                info = "Bay về tổ và nghỉ tối đa " + (int)PkArena.RestSeconds + " giây: mana hồi rất nhanh, không ai đánh được bạn. Ra chiêu hoặc bấm B lần nữa là hết nghỉ.";
                cost = "Dùng lại sau " + (int)PkArena.NestCooldown + " giây";
            }
            if (title == null) return;
            float w = 330f * _u, pad = 11f * _u;
            SizeF body = g.MeasureString(info, _fSmall, (int)(w - pad * 2f));
            float h = body.Height + 50f * _u, x = Math.Max(6f, Math.Min(_canvas.Width - w - 6f, _cursor.X - w * 0.5f)), y = top - h - 8f * _u;
            using (GraphicsPath box = UiDraw.RoundRect(x, y, w, h, 9f * _u))
            using (SolidBrush back = new SolidBrush(Color.FromArgb(244, 22, 15, 34)))
            using (Pen rim = new Pen(Color.FromArgb(230, 222, 176, 84), 1.5f * _u))
            using (SolidBrush t = new SolidBrush(Color.FromArgb(255, 224, 130)))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(232, 226, 244)))
            using (SolidBrush m = new SolidBrush(Color.FromArgb(150, 208, 255)))
            {
                g.FillPath(back, box);
                g.DrawPath(rim, box);
                g.DrawString(title, _fKey, t, x + pad, y + 6f * _u);
                g.DrawString(info, _fSmall, b, new RectangleF(x + pad, y + 25f * _u, w - pad * 2f, body.Height + 4f));
                g.DrawString(cost, _fSmall, m, x + pad, y + h - 20f * _u);
            }
        }
    }
}
