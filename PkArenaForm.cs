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
    // PK IS ON: this window has the mouse and the keys, so that nothing gets through to the programs behind it, and shows the
    // skill bar. It ends with the menu, with Escape, or when another program is called up.
    // On the desktop it is a veil nobody sees, over the screen the room battle is on. The mascots go on flying in their own
    // windows above it; the player's follows the cursor.
    // In the big arena it shows the part of the arena around the player's mascot, and a small map of all of it.
    // =========================================================================
    internal sealed class PkArenaForm : Form
    {
        // How a fighter looks in the big arena.
        private sealed class Actor
        {
            public Dragon3DRenderer R;
            public bool Placed, WasAlive;
            public float Scale = 1f, Side = 1f, Pitch, Speed, HeadX, HeadY, LastNirvana;
            public double Time;
        }

        private readonly DragonStateData _state;
        private readonly DragonAssetBundle _assets;
        private readonly DragonRoomManager _room;
        private readonly PkRoomFight _fight;            // the room battle on the desktop; null in the big arena
        private readonly PkArena _arena;
        private readonly PkScene _scene;
        private readonly ArenaKeys _keys;
        private readonly PkGlass _panel;                // the skill bar

        // Only in the big arena
        private readonly PkGlass _map;
        private readonly LayeredCanvas _canvas;
        private LayeredCanvas _veil;                    // for somebody who can hardly be seen
        private readonly PkScenery _scenery;
        private readonly Bitmap _mapBack;
        private readonly Dictionary<string, Bitmap> _faces = new Dictionary<string, Bitmap>();
        private readonly Dictionary<PkFighter, Actor> _actors = new Dictionary<PkFighter, Actor>();
        private readonly Random _rng = new Random();
        private float _eyeX, _eyeY;                     // upper left corner of the view, in pixels
        private bool _eyeSet;

        private readonly Bitmap _nest;
        private readonly int _w, _h;
        private readonly float _k, _u;                  // arena unit in pixels, size of the skill bar
        private float _time, _panelWait, _panelSeen = 1f, _mapWait, _mapSeen = 1f, _screenCheck, _away;

        private Point _cursor;
        private bool _firing, _active, _holding, _over;
        private int _split = -1;                        // the key that has just split the ray or thrown something at once, and is still down
        private int _held = -1;                         // the skill whose key is down
        private bool _packet;
        private readonly float[] _readyFlash = new float[SkillBook.Slots];
        private readonly bool[] _wasCooling = new bool[SkillBook.Slots];
        private readonly Bitmap[] _icons = new Bitmap[SkillBook.Slots];
        private string _iconsFor = "", _plateFor = "";
        private Bitmap _plate;                          // the parts of the skill bar that stay the same
        private string _notice = "";
        private float _noticeLeft;
        private readonly Font _fSmall, _fBold, _fBig;

        public Form MenuWindow;                         // while it is open, PK only waits
        public event Action OffRequested;
        public event Action<PkPlace> PlaceRequested;

        // fight: the room battle this belongs to, or null for the big arena. screen: the one to fight on, in pixels.
        public PkArenaForm(DragonStateData state, DragonAssetBundle assets, DragonRoomManager room, PkRoomFight fight, Rectangle screen)
        {
            bool big = fight == null;
            _state = state;
            _assets = assets;
            _room = room;
            _fight = fight;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            Text = "PK";
            BackColor = Color.FromArgb(10, 6, 18);
            if (big) SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            else Opacity = 0.02;        // nobody sees it, but the mouse does not get through
            Cursor = Cursors.Cross;
            Bounds = screen;

            _w = screen.Width;
            _h = screen.Height;
            _u = PkRoomFight.SizeOfTexts(_h);
            if (big)
            {
                // Every screen shows about as much as any other, but never anything beyond the edge of the picture.
                _k = Math.Max(Math.Min(_w / PkArena.ViewWidth, _h / PkArena.ViewHeight), Math.Max(_w / PkStage.Width, _h / PkStage.Height));
                _scenery = new PkScenery(_k);
                _canvas = new LayeredCanvas(_w, _h) { Quick = true };
                _arena = new PkArena(state, room, PkPlace.Stage);
                _scene = new PkScene(_arena, assets, _k, _k, _u);
            }
            else
            {
                _arena = fight.Arena;
                _scene = fight.Scene;
                _k = _scene.K;
            }
            int pw = Math.Min(_w, (int)(1010f * _u)), ph = Math.Min(_h, (int)(250f * _u));
            _panel = new PkGlass(new Rectangle(screen.Left + (_w - pw) / 2, screen.Bottom - ph, pw, ph)) { Owner = this };

            int nw = (int)(210f * _k), nh = nw * assets.CloudNest.Height / assets.CloudNest.Width;
            _nest = new Bitmap(nw, nh, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(_nest))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(assets.CloudNest, 0, 0, nw, nh);
            }
            _fSmall = new Font("Segoe UI", 11.5f * _u, FontStyle.Regular, GraphicsUnit.Pixel);
            _fBold = new Font("Segoe UI", 12f * _u, FontStyle.Bold, GraphicsUnit.Pixel);
            _fBig = new Font("Segoe UI", 23f * _u, FontStyle.Bold, GraphicsUnit.Pixel);
            if (big)
            {
                Rectangle corner = MapPlace();
                _map = new PkGlass(new Rectangle(screen.Left + corner.X, screen.Top + corner.Y, corner.Width, corner.Height)) { Owner = this };
                _mapBack = PaintMapBack(corner.Width, corner.Height);
            }
            _keys = new ArenaKeys(TakeKey);
            if (big) _arena.Open();
            _arena.Steered = true;

            NativeMethods.POINT at;
            NativeMethods.GetCursorPos(out at);
            _cursor = new Point(at.X - screen.Left, at.Y - screen.Top);
            Notice("Chuột: linh thú bay theo  •  Giữ chuột trái: tấn công  •  Q W E R: chiêu  •  B: về tổ  •  Esc: tắt PK", 7f);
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

        public PkPlace Place { get { return _arena.Place; } }

        public Point Middle { get { return new Point(Left + _w / 2, Top + _h / 2); } }

        // Where the head of the player's mascot is on the screen of the big arena, for going on from there afterwards. Nothing when it has fallen.
        public PointF? Head
        {
            get
            {
                Actor a;
                if (!_arena.Me.Alive || !_actors.TryGetValue(_arena.Me, out a) || !a.Placed) return null;
                return new PointF(Left + a.HeadX - _scene.CamX, Top + a.HeadY - _scene.CamY);
            }
        }

        public float Facing { get { return _arena.Me.Facing; } }

        // The windows that belong above everything else, in this order.
        public IEnumerable<Form> Panels
        {
            get
            {
                yield return _panel;
                if (_map != null) yield return _map;
            }
        }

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
            _away = 0f;
            LetGo();
            if (IsHandleCreated && !Disposing) BeginInvoke(new Action(WhoIsThere));
        }

        // Another program or another window of the app ends PK. While the menu is open it only waits. The mascots' windows and
        // the like do not want the keys: when one of them came up, they are taken back.
        private void WhoIsThere()
        {
            if (_active || _over || IsDisposed || MenuWindow != null && MenuWindow.Visible) return;
            IntPtr front = GetForegroundWindow();
            if (front == IntPtr.Zero) front = GetActiveWindow();
            if (!IsWindowVisible(front)) front = IntPtr.Zero;       // the menu that has just closed
            uint owner = 0;
            if (front != IntPtr.Zero) GetWindowThreadProcessId(front, out owner);
            bool idle = front == IntPtr.Zero || owner == GetCurrentProcessId() && (GetWindowLong(front, -20) & NativeMethods.WS_EX_NOACTIVATE) != 0;
            if ((idle || front == Handle) && IsWindowEnabled(Handle))
            {
                Activate();
                if (!_active) SetActiveWindow(Handle);
            }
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
        private static extern IntPtr SetActiveWindow(IntPtr window);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr window, int what);

        [DllImport("user32.dll")]
        private static extern bool IsWindowEnabled(IntPtr window);

        private void AskOff()
        {
            if (OffRequested != null) OffRequested();
        }

        private void HoldMouse()
        {
            if (_over) return;
            RECT rc = new RECT { Left = Left, Top = Top, Right = Right, Bottom = Bottom };
            _holding = true;
            ClipCursor(ref rc);
        }

        private void LetGo()
        {
            _keys.Release();
            _held = _split = -1;
            _firing = false;
            if (!_holding) return;      // the fight may already go on at the other place, which holds the mouse now
            _holding = false;
            ClipCursor(IntPtr.Zero);
        }

        // Leaves the fight before the window goes. The room battle itself goes on without the skill bar.
        public void EndFight()
        {
            if (_over) return;
            _over = true;
            LetGo();
            _arena.Stop();
            if (_fight != null) { _fight.Held = -1; return; }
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
                if (_fight == null) _scene.Dispose();
                if (_canvas != null) _canvas.Dispose();
                if (_veil != null) _veil.Dispose();
                _panel.Dispose();
                if (_map != null) _map.Dispose();
                if (_mapBack != null) _mapBack.Dispose();
                if (_scenery != null) _scenery.Dispose();
                foreach (Bitmap b in _faces.Values) b.Dispose();
                _nest.Dispose();
                if (_plate != null) _plate.Dispose();
                foreach (Bitmap b in _icons) if (b != null) b.Dispose();
                foreach (Font f in new Font[] { _fSmall, _fBold, _fBig }) f.Dispose();
            }
            base.Dispose(disposing);
        }

        // ------------------------------------------------------------ orders

        private PointF CursorAt { get { return new PointF((_cursor.X + _scene.CamX) / _scene.Kx, (_cursor.Y + _scene.CamY) / _scene.Ky); } }

        private bool InView(PkFighter f, float margin)
        {
            float x = _scene.SeenX(f.X), y = _scene.SeenY(f.Y);
            margin *= _k;
            return x > -margin && y > -margin && x < _w + margin && y < _h + margin;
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
            Cursor want = OverChip(p) || OverNestButton(p) ? Cursors.Hand : Cursors.Cross;
            if (Cursor != want) Cursor = want;
        }

        internal void Press(MouseButtons button, Point p)
        {
            _cursor = p;
            if (button == MouseButtons.Right) { _held = -1; return; }      // changed its mind: the skill is not thrown
            if (button != MouseButtons.Left && button != MouseButtons.Middle) return;
            if (OverChip(p)) OtherPlace();
            else if (OverNestButton(p)) GoHome();
            else _firing = true;
        }

        private void OtherPlace()
        {
            PkPlace other = Place == PkPlace.Stage ? PkPlace.Desktop : PkPlace.Stage;
            BeginInvoke(new Action(delegate { if (PlaceRequested != null) PlaceRequested(other); }));
        }

        // True when the key belongs to the fight.
        internal bool TakeKey(int key, bool down)
        {
            int slot = key == 'Q' ? 0 : key == 'W' ? 1 : key == 'E' ? 2 : key == 'R' ? 3 : -1;
            if (slot >= 0)
            {
                if (down) Hold(slot);
                else
                {
                    if (_held == slot) Throw();
                    if (_split == slot) _split = -1;
                }
                return true;
            }
            if (key == 'B') { if (down) GoHome(); return true; }
            if (key == 27) { if (down) BeginInvoke(new Action(AskOff)); return true; }
            return false;
        }

        private void Hold(int slot)
        {
            if (_held == slot || _split == slot) return;       // the key repeats while it is down
            if (_arena.SplitNow(_arena.Me, slot)) { _split = slot; return; }
            CastResult may = _arena.CanCast(_arena.Me, slot);
            if (may == CastResult.Done && _arena.Me.Skill(slot).Instant)      // nothing to aim at
            {
                _held = slot;
                Throw();
                _split = slot;
                return;
            }
            if (may == CastResult.Done || may == CastResult.Busy) { _held = slot; return; }
            _held = -1;
            Explain(may, slot);
        }

        private void Throw()
        {
            int slot = _held;
            PointF at = CursorAt;
            _held = -1;
            _arena.Follow(at.X, at.Y);
            CastResult done = _arena.Cast(_arena.Me, slot, _arena.AimOf(slot, at.X, at.Y));
            if (done != CastResult.Done) Explain(done, slot);
        }

        private void Explain(CastResult why, int slot)
        {
            switch (why)
            {
                case CastResult.Locked: Notice("Cần " + SkillBook.UnlockStar(slot) + "★ để mở " + _arena.Me.Skill(slot).Name); break;
                case CastResult.Cooling: Notice("Chiêu " + SkillBook.KeyNames[slot] + " còn hồi " + Math.Ceiling(_arena.Me.Cooldown[slot]) + " giây"); break;
                case CastResult.NoMana: Notice("Chưa đủ mana. Bấm B để về tổ hồi máu và mana"); break;
                case CastResult.NoTarget: Notice("Không có ai trong tầm để ngắm"); break;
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

        // Why there is nobody to fight with, if so.
        private string Lonely
        {
            get
            {
                if (_arena.FriendCount > 0) return _fight == null || _room.PvpEnabled ? null : "Phòng đang tắt đánh nhau: chiêu không gây sát thương";
                if (!_room.InRoom) return "Bạn chưa vào phòng. Bấm MENU → Phòng đấu để đánh với bạn bè";
                return _fight == null ? "Chưa có bạn nào trong võ đài" : "Phòng chưa có ai khác. Gửi mã phòng cho bạn bè để cùng đánh";
            }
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

        // ------------------------------------------------------------ one frame

        public void StepArena(float dt)
        {
            if (_over || IsDisposed) return;
            _time += dt;
            // A screen that was unplugged or changed its size ends the fight.
            _screenCheck += dt;
            if (_screenCheck > 1f)
            {
                _screenCheck = 0f;
                if (Screen.FromControl(this).Bounds != Bounds) { AskOff(); return; }
            }
            // The menu may have been closed without giving the keys back.
            _away = _active ? 0f : _away + dt;
            if (_away > 0.3f)
            {
                _away = 0f;
                WhoIsThere();
                if (_over) return;
            }

            PkFighter me = _arena.Me;
            if (!me.Alive) _held = -1;
            PointF at = CursorAt;
            _arena.Follow(at.X, at.Y);
            me.Firing = _firing && _held < 0 && !me.Resting && me.Whirl == null;
            if (_fight != null)
            {
                me.Firing &= me.Alive && me.StunLeft <= 0f && me.Beam == null && me.VolleysLeft == 0;
                _fight.Held = _held;
                _fight.Cursor = at;
                _fight.Step(dt);
            }
            else
            {
                _arena.Step(dt);
                _scene.Step(dt);
                StepEye(me, dt);
            }
            _noticeLeft = Math.Max(0f, _noticeLeft - dt);
            for (int i = 0; i < SkillBook.Slots; i++)
            {
                bool cooling = me.Cooldown[i] > 0f;
                if (_wasCooling[i] && !cooling) _readyFlash[i] = 0.6f;
                _wasCooling[i] = cooling;
                _readyFlash[i] = Math.Max(0f, _readyFlash[i] - dt);
            }

            if (_fight == null)
            {
                List<PkFighter> gone = null;
                foreach (KeyValuePair<PkFighter, Actor> kv in _actors)
                    if (!_arena.Fighters.Contains(kv.Key)) { if (gone == null) gone = new List<PkFighter>(); gone.Add(kv.Key); }
                if (gone != null) foreach (PkFighter f in gone) { _actors[f].R.Dispose(); _actors.Remove(f); }
                foreach (PkFighter f in _arena.Fighters) StepActor(f, dt);
                DrawFrame();
                using (Graphics g = CreateGraphics()) ShowPicture(g);
            }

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
            _panel.Show();
            if (_map != null) _map.Show();
        }

        private void FadeFor(PkFighter me, RectangleF place, ref float seen, float dt)
        {
            RectangleF near = place;
            near.Inflate(90f * _k, 60f * _k);
            bool hidden = me.Alive && near.Contains(_scene.SeenX(me.X), _scene.SeenY(me.Y)) && !place.Contains(_cursor);
            seen += ((hidden ? 0.42f : 1f) - seen) * Ease(8f, dt);
        }

        // The view keeps the player's mascot in the middle and leans a little towards the cursor.
        private void StepEye(PkFighter me, float dt)
        {
            float x = Math.Max(0f, Math.Min(_scenery.Width - _w, _scene.ToX(me.X) - _w * 0.5f + (_cursor.X - _w * 0.5f) * 0.12f));
            float y = Math.Max(0f, Math.Min(_scenery.Height - _h, _scene.ToY(me.Y) - _h * 0.5f + (_cursor.Y - _h * 0.5f) * 0.12f));
            // After falling it wakes up in its nest, far away: the view jumps there too.
            float ease = !_eyeSet || Math.Abs(x - _eyeX) > _w * 0.6f || Math.Abs(y - _eyeY) > _h * 0.6f ? 1f : Ease(7f, dt);
            _eyeSet = true;
            _eyeX += (x - _eyeX) * ease;
            _eyeY += (y - _eyeY) * ease;
            _scene.CamX = (int)Math.Round(_eyeX);
            _scene.CamY = (int)Math.Round(_eyeY);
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
            if (_canvas != null) ShowPicture(e.Graphics);
        }

        private void StepActor(PkFighter f, float dt)
        {
            Actor a;
            if (!_actors.TryGetValue(f, out a)) _actors[f] = a = new Actor { Time = _rng.NextDouble() * 6.0 };
            if (a.R == null || a.R.Kind != f.Kind)
            {
                if (a.R != null) a.R.Dispose();
                a.R = MascotCatalog.CreateRenderer(f.Kind, _assets);
                a.R.FreeAim = a.R.FinishLater = true;
                a.Placed = false;
            }
            Dragon3DRenderer r = a.R;
            r.FormStar = Math.Max(1, f.Form);
            a.Scale = PkScene.SizeOf(f.Kind, r) * f.Size * _k;
            a.Time += dt;
            float px = _scene.ToX(f.X), py = _scene.ToY(f.Y), s = a.Scale;

            if (f.Alive != a.WasAlive)
            {
                a.WasAlive = f.Alive;
                a.Placed = false;
                _scene.Burst(f, 26, 380f, 46f, 30f);
            }
            if (f.NirvanaLeft > a.LastNirvana + 1f) { r.PlayEvolution(s); _scene.Shockwave(f, Color.FromArgb(255, 220, 90), 0.8f, 40f); }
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
            PointF sway = r.GetHoverSway(a.Time, s), off = PkScene.HeadFrom(r, a.Side, s);
            float headX = px + off.X, headY = py + off.Y;
            if (f.Kind == MascotKind.Dragon) headY += sway.Y * 0.6f;
            else { headX += sway.X * 0.22f; headY += sway.Y * 0.4f; }
            r.PerchBlend += ((f.Resting ? 1f : 0f) - r.PerchBlend) * Ease(5f, dt);
            if (!f.Resting && r.PerchBlend < 0.001f) r.PerchBlend = 0f;
            PointF rest = r.GetPerchHeadOffset(s), nest = new PointF(_scene.ToX(f.NestX), _scene.ToY(f.NestY) + PerchDrop * _k);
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
            r.FollowFighter(f);
            r.StepKinematics(dt, headX, headY, f.Facing >= 0f ? a.Pitch : 180f - a.Pitch, s, f.Look.SpineCount, a.Speed, f.Gear.WhiskerCode, nest, f.Look);
            if (f.Firing && f.Beam == null && f.VolleysLeft == 0 && f.StunLeft <= 0f || f.Beam != null && f.Beam.Pouring)
                r.StreamContinuous3DBreath(dt, f.Gear.BreathCode, s, f.VX * _k, f.VY * _k, new PointF(_scene.ToX(aimX), _scene.ToY(aimY)));
            PointF mouth = r.GetMouthWorldPos(s);
            f.MouthX = mouth.X / _k;
            f.MouthY = mouth.Y / _k;
        }

        private static float Ease(float rate, float dt) { return 1f - (float)Math.Exp(-rate * dt); }

        // ------------------------------------------------------------ picture of the big arena

        private void DrawFrame()
        {
            PkFighter me = _arena.Me;
            int camX = _scene.CamX, camY = _scene.CamY;
            using (Graphics g = _canvas.BeginFrame())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                _scenery.Lay(_canvas, camX, camY);
                _canvas.Finish(g);
                foreach (PkFighter f in _arena.Fighters)
                    g.DrawImageUnscaled(_nest, (int)(_scene.SeenX(f.NestX) - _nest.Width * 0.5f), (int)(_scene.SeenY(f.NestY) + 58f * _k - _nest.Height * 0.5f));
                if (_held >= 0 && me.Alive) _scene.DrawRange(g, me, _held, CursorAt);

                g.Flush(FlushIntention.Sync);
                _scene.DrawGround(g, _canvas, true, Braziers);

                List<PkFighter> order = new List<PkFighter>(_arena.Fighters);
                order.Sort(delegate(PkFighter a, PkFighter b) { return a.Y.CompareTo(b.Y); });
                foreach (PkFighter f in order)
                {
                    if (!f.Alive || f.Unseen || !InView(f, 420f)) continue;
                    Actor a = _actors[f];
                    if (f.Shown < 0.99f) { DrawFaint(f, a, camX, camY); continue; }
                    a.R.Target = _canvas;
                    a.R.RenderDragon(g, camX, camY, _w, _h, f.Look, f.Gear, a.Scale, f.Look.SpineCount, a.Speed, false, f.Firing || f.Beam != null ? 1f : 0.3f);
                }

                _scene.DrawFire(g, _canvas, true);
                _canvas.Finish(g);

                foreach (PkFighter f in order) if (f.Alive && !f.Unseen && InView(f, 90f)) DrawBars(g, f, BarOf(_actors[f]));
                foreach (PkShot s in _scene.Doubles)
                {
                    float scale, room;
                    PointF head = _scene.DoubleHead(s, out scale, out room);
                    if (head.X > 0f && head.Y > 0f && head.X < _w && head.Y < _h) DrawBars(g, s.Owner, BarOf(head.X, head.Y, scale, room));
                }
                foreach (PkFighter f in _arena.Fighters)
                    if (!f.Alive && !f.IsMe && f.RespawnLeft > 0f) DrawLabel(g, "Hồi sinh " + f.RespawnLeft.ToString("F1", CultureInfo.InvariantCulture) + "s", _scene.NameFont, Color.FromArgb(255, 180, 140), _scene.SeenX(f.NestX), _scene.SeenY(f.NestY));
                foreach (PkFighter f in order) if (!f.Unseen && InView(f, 90f)) _scene.DrawWords(g, f, BarOf(_actors[f]), _w);
                if (!me.Alive) DrawText(g, "HỒI SINH SAU " + Math.Max(1, (int)Math.Ceiling(me.RespawnLeft)), _scene.HugeFont, Color.FromArgb(255, 214, 120), _w * 0.5f, _h * 0.40f);
            }
        }

        // Somebody who can hardly be seen: drawn on a surface of its own first, then laid thinly over the picture.
        private void DrawFaint(PkFighter f, Actor a, int camX, int camY)
        {
            RectangleF box = a.R.GetFlightBox();
            int side = Math.Min(1200, (int)(Math.Max(box.Width, box.Height) * a.Scale * 1.7f) + 40);
            if (_veil == null || _veil.Width < side) { if (_veil != null) _veil.Dispose(); _veil = new LayeredCanvas(side, side); }
            int left = (int)(_scene.ToX(f.X) - _veil.Width * 0.5f), top = (int)(_scene.ToY(f.Y) - _veil.Height * 0.5f);
            _canvas.Finish(null);       // an earlier one may still be waiting on the veil
            using (Graphics g = _veil.BeginFrame())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                a.R.Target = _veil;
                a.R.RenderDragon(g, left, top, _veil.Width, _veil.Height, f.Look, f.Gear, a.Scale, f.Look.SpineCount, a.Speed, false, 0.3f);
                _veil.Finish(g);
                g.Flush(FlushIntention.Sync);
            }
            _veil.EndFrame();
            _canvas.Overlay(_veil, left - camX, top - camY, (int)(256f * f.Shown));
        }

        private void Braziers()
        {
            for (int i = 0; i < PkStage.Braziers.Length; i++)
            {
                PointF b = PkStage.Braziers[i];
                float flicker = 0.34f + 0.07f * (float)Math.Sin(_time * 9f + i * 2f) + 0.05f * (float)Math.Sin(_time * 23f + i * 5f);
                _scene.Glow(b.X, b.Y, 330f, Color.FromArgb(255, 150, 60), flicker);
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
                DrawChip(g);
                DrawSkillBar(g, _arena.Me);
            }
        }

        // ------------------------------------------------------------ name, health and mana over a mascot

        private void DrawText(Graphics g, string text, Font font, Color c, float x, float y) { _scene.Ink.Write(g, text, font, c, x, y, false); }

        // On a dark plate: there may be anything behind it, a white page as well as a black one.
        private void DrawLabel(Graphics g, string text, Font font, Color c, float x, float y) { _scene.Ink.Write(g, text, font, c, x, y, true); }

        private static void FillBar(Graphics g, float x, float y, float w, float h, float part, Color a, Color b)
        {
            float fill = w * Math.Max(0f, Math.Min(1f, part));
            if (fill < 0.6f) return;
            using (LinearGradientBrush br = new LinearGradientBrush(new RectangleF(x - 1f, y - 1f, w + 2f, h + 2f), a, b, LinearGradientMode.Vertical)) g.FillRectangle(br, x, y, fill, h);
        }

        private static readonly Color ManaTop = Color.FromArgb(96, 178, 255), ManaLow = Color.FromArgb(28, 92, 220);

        private RectangleF BarOf(Actor a) { return BarOf(a.HeadX - _scene.CamX, a.HeadY - _scene.CamY, a.Scale, a.R.HeadRoom); }

        // Over a head at (headX, headY) on the screen.
        private RectangleF BarOf(float headX, float headY, float scale, float room)
        {
            float w = 132f * Math.Max(0.72f, _k), h = Math.Max(8f, 12f * _k) + Math.Max(3f, 4.5f * _k);
            float x = headX - w * 0.5f, y = headY - Math.Max(52f * scale, room) - h - 9f;
            return new RectangleF(Math.Max(4f, Math.Min(_w - w - 4f, x)), Math.Max(34f * Math.Max(0.8f, _k), y), w, h);     // the name above it has to fit too
        }

        private void DrawBars(Graphics g, PkFighter f, RectangleF bar)
        {
            float w = bar.Width, low = Math.Max(3f, 4.5f * _k), h = bar.Height - low, x = bar.X, y = bar.Y;
            using (GraphicsPath plate = UiDraw.RoundRect(x - 2f, y - 2f, w + 4f, h + low + 5f, 4.5f))
            using (SolidBrush back = new SolidBrush(Color.FromArgb(228, 12, 8, 22)))
            using (Pen rim = new Pen(f.FlashLeft > 0.02f ? Color.White : f.IsMe ? Color.FromArgb(235, 110, 245, 175) : Color.FromArgb(235, 255, 110, 90), 1.4f))
            {
                g.FillPath(back, plate);
                // The shield lies on top of the health; together they never leave the bar.
                float all = Math.Max(f.MaxHp, f.Hp + f.Shield), hp = f.Hp / all;
                if (f.IsMe) FillBar(g, x, y, w, h, hp, Color.FromArgb(120, 250, 150), Color.FromArgb(28, 150, 70));
                else FillBar(g, x, y, w, h, hp, Color.FromArgb(255, 128, 100), Color.FromArgb(178, 28, 34));
                if (f.Shield > 0f) FillBar(g, x + w * hp, y, w * f.Shield / all, h, 1f, Color.FromArgb(250, 252, 255), Color.FromArgb(168, 196, 226));
                using (Pen notch = new Pen(Color.FromArgb(110, 0, 0, 0), 1f))
                    for (float v = 10000f; v < all; v += 10000f) g.DrawLine(notch, x + w * v / all, y, x + w * v / all, y + h * 0.6f);
                FillBar(g, x, y + h + 1.5f, w, low, f.Mana / f.MaxMana, ManaTop, ManaLow);
                g.DrawPath(rim, plate);
            }
            DrawLabel(g, f.Star + "★ " + f.Name, _scene.NameFont, f.IsMe ? Color.FromArgb(190, 255, 214) : Color.FromArgb(255, 222, 150), x + w * 0.5f, y - 14f * Math.Max(0.8f, _k));
        }

        private static readonly Color PlateTop = Color.FromArgb(232, 42, 30, 64), PlateLow = Color.FromArgb(242, 15, 11, 28);

        // To the left of the skill bar.
        private void DrawScore(Graphics g)
        {
            RectangleF bar = BarPlace();
            float line = 19f * _u, headH = 20f * _u, w = 236f * _u, h = headH + line * _arena.Fighters.Count + 12f * _u;
            float px = bar.X - w - 8f * _u, py = bar.Bottom - h, x = px + 10f * _u, y = py + headH + 5f * _u;
            using (GraphicsPath plate = UiDraw.RoundRect(px, py, w, h, 10f * _u))
            using (LinearGradientBrush back = new LinearGradientBrush(new RectangleF(px, py, w, h + 1f), Color.FromArgb(228, 28, 21, 46), Color.FromArgb(235, 14, 10, 24), LinearGradientMode.Vertical))
            using (Pen rim = new Pen(Color.FromArgb(165, 224, 178, 86), 1.3f * _u))
            using (Pen div = new Pen(Color.FromArgb(85, 224, 178, 86), 1f))
            using (SolidBrush hdr = new SolidBrush(Color.FromArgb(255, 218, 105)))
            using (SolidBrush mine = new SolidBrush(Color.FromArgb(190, 255, 214)))
            using (SolidBrush other = new SolidBrush(Color.FromArgb(245, 232, 185)))
            {
                g.FillPath(back, plate);
                g.DrawPath(rim, plate);
                g.DrawString("BẢNG ĐIỂM PK", _fBold, hdr, x, py + 3.5f * _u);
                g.DrawLine(div, px + 8f * _u, py + headH + 1f * _u, px + w - 8f * _u, py + headH + 1f * _u);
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

        private PointF SlotAt(int slot) { return new PointF(_w * 0.5f + (slot - 1.5f) * 70f * _u + 6f * _u, _h - 81f * _u); }
        private PointF NestButtonAt() { return new PointF(_w * 0.5f + 196f * _u, _h - 77f * _u); }

        private static bool Within(Point p, PointF c, float r) { return (p.X - c.X) * (p.X - c.X) + (p.Y - c.Y) * (p.Y - c.Y) <= r * r; }

        private bool OverNestButton(Point p) { return Within(p, NestButtonAt(), 22f * _u); }

        private RectangleF BarPlace()
        {
            float w = 520f * _u, h = 112f * _u;
            return new RectangleF((_w - w) * 0.5f, _h - h - 6f * _u, w, h);
        }

        // To the right of the skill bar: where to fight. A click goes to the other place.
        private RectangleF ChipPlace()
        {
            RectangleF bar = BarPlace();
            return new RectangleF(bar.Right + 8f * _u, bar.Bottom - 30f * _u, 200f * _u, 30f * _u);
        }

        private bool OverChip(Point p) { return ChipPlace().Contains(p); }

        private void DrawChip(Graphics g)
        {
            RectangleF rc = ChipPlace();
            bool over = rc.Contains(_cursor);
            using (GraphicsPath plate = UiDraw.RoundRect(rc.X, rc.Y, rc.Width, rc.Height, 9f * _u))
            using (LinearGradientBrush back = new LinearGradientBrush(
                new RectangleF(rc.X, rc.Y, rc.Width, rc.Height + 1f),
                over ? Color.FromArgb(248, 164, 78, 32) : Color.FromArgb(236, 124, 54, 28),
                over ? Color.FromArgb(248, 118, 46, 24) : Color.FromArgb(236, 84, 34, 22),
                LinearGradientMode.Vertical))
            using (Pen rim = new Pen(over ? Color.FromArgb(255, 255, 228, 136) : Color.FromArgb(175, 224, 178, 86), 1.35f * _u))
            {
                g.FillPath(back, plate);
                g.DrawPath(rim, plate);
            }
            DrawText(g, "⚔ Nơi đấu: " + (Place == PkPlace.Stage ? "Võ đài" : "Màn hình"), _fBold, Color.White, rc.X + rc.Width * 0.5f, rc.Y + rc.Height * 0.5f);
            RemoteDragonPeer there = _arena.Elsewhere;
            if (there == null) return;
            string name = there.Nickname.Length > 14 ? there.Nickname.Substring(0, 13) + "…" : there.Nickname;
            DrawLabel(g, name + " ở võ đài: bấm để sang", _fSmall, Color.FromArgb(190, 220, 255), rc.X + rc.Width * 0.5f, rc.Y - 12f * _u);
        }

        // ------------------------------------------------------------ small map

        // In the lower right corner; above the buttons where there is no space beside them.
        private Rectangle MapPlace()
        {
            float w = 244f * _u, h = w * PkStage.Height / PkStage.Width, x = _w - w - 12f * _u, y = _h - h - 12f * _u;
            RectangleF chip = ChipPlace();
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
                g.DrawRectangle(view, _scene.CamX * per, _scene.CamY * per, _w * per - 1f, _h * per - 1f);
                // The own mascot last, on top of the others.
                foreach (PkFighter f in _arena.Fighters) if (!f.IsMe && f.Alive && !f.Unseen) DrawFace(g, f, k);
                foreach (PkShot s in _scene.Doubles) DrawFace(g, s.Owner, s.X, s.Y, k);
                if (_arena.Me.Alive) DrawFace(g, _arena.Me, k);
            }
        }

        private static Color SideColor(PkFighter f) { return f.IsMe ? Color.FromArgb(255, 110, 245, 170) : Color.FromArgb(255, 255, 96, 78); }

        private void DrawFace(Graphics g, PkFighter f, float k) { DrawFace(g, f, f.X, f.Y, k); }

        private void DrawFace(Graphics g, PkFighter f, float x, float y, float k)
        {
            int side = (int)(25f * _u);
            string key = f.Kind + "/" + f.Form + "/" + f.Gear.SkinCode + "/" + f.IsMe;
            Bitmap face;
            if (!_faces.TryGetValue(key, out face))
            {
                _faces[key] = face = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
                using (Graphics d = Graphics.FromImage(face))
                {
                    d.SmoothingMode = SmoothingMode.AntiAlias;
                    DrawDisc(d, _assets.GetPortrait(f.Kind, f.Form, f.Gear.SkinCode), side * 0.5f, side * 0.5f, side * 0.5f - 1.6f * _u, SideColor(f), 2f * _u);
                }
            }
            g.DrawImageUnscaled(face, (int)(x * k - side * 0.5f), (int)(y * k - side * 0.5f));
        }

        private void RefreshIcons(PkFighter me)
        {
            string key = me.Kind + "/" + me.Star + "/" + me.Gear.BreathCode + "/" + me.Gear.SkinCode;
            if (key == _iconsFor) return;
            _iconsFor = key;
            for (int i = 0; i < _icons.Length; i++)
            {
                if (_icons[i] != null) _icons[i].Dispose();
                _icons[i] = PkEffects.Icon(_assets, me.Skill(i), me.Gear.BreathCode, me.Gear.SkinCode, (int)(58f * _u));
            }
        }

        // Frame, portrait and the picture of the nest: shrinking those pictures anew for every frame would take too long.
        private void RefreshPlate(PkFighter me, float x, float y, float w, float h)
        {
            string key = _assets.GetPortrait(me.Kind, me.Form, me.Gear.SkinCode).GetHashCode() + "/" + me.Star;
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

            float bx = x + 106f * _u, bw = 300f * _u, by = _h - 44f * _u;
            DrawValueBar(g, bx, by, bw, 14f * _u, (float)me.Hp / me.MaxHp, Color.FromArgb(122, 246, 150), Color.FromArgb(24, 140, 66),
                me.Hp.ToString("N0") + (me.Shield > 0f ? " (+" + ((int)me.Shield).ToString("N0") + ")" : "") + " / " + me.MaxHp.ToString("N0"));
            if (me.Shield > 0f)
            {
                float part = Math.Min(1f, me.Shield / me.MaxHp) * bw;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(190, 236, 244, 255))) g.FillRectangle(b, bx + bw - part, by, part, 4f * _u);
            }
            DrawValueBar(g, bx, by + 17f * _u, bw, 13f * _u, me.Mana / me.MaxMana, ManaTop, ManaLow, ((int)me.Mana).ToString("N0") + " / " + me.MaxMana.ToString("N0"));

            if (_noticeLeft > 0f) DrawLabel(g, _notice, _scene.WordFont, Color.FromArgb((int)(255 * Math.Min(1f, _noticeLeft * 2f)), 255, 214, 120), _w * 0.5f, y - 20f * _u);
            else if (me.Resting) DrawLabel(g, "Đang nghỉ trong tổ, hồi máu và mana nhanh…", _scene.WordFont, Color.FromArgb(150, 210, 255), _w * 0.5f, y - 20f * _u);
            else if (me.GoingHome) DrawLabel(g, "Đang bay về tổ…", _scene.WordFont, Color.FromArgb(150, 210, 255), _w * 0.5f, y - 20f * _u);
            else if (Lonely != null) DrawLabel(g, Lonely, _scene.WordFont, Color.FromArgb(214, 214, 226), _w * 0.5f, y - 20f * _u);
            DrawTip(g, me, y);
        }

        private void DrawValueBar(Graphics g, float x, float y, float w, float h, float part, Color a, Color b, string text)
        {
            float rad = h * 0.46f;
            using (GraphicsPath track = UiDraw.RoundRect(x - 1f, y - 1f, w + 2f, h + 2f, rad))
            using (SolidBrush back = new SolidBrush(Color.FromArgb(236, 10, 7, 18)))
            using (Pen rim = new Pen(Color.FromArgb(95, 255, 232, 175), 1f))
            {
                g.FillPath(back, track);
                float fillW = w * Math.Max(0f, Math.Min(1f, part));
                if (fillW >= 2f)
                {
                    using (GraphicsPath fp = UiDraw.RoundRect(x, y, Math.Max(h * 0.8f, fillW), h, rad * 0.9f))
                    using (LinearGradientBrush br = new LinearGradientBrush(new RectangleF(x, y - 1f, w, h + 2f), a, b, LinearGradientMode.Vertical))
                        g.FillPath(br, fp);
                }
                g.DrawPath(rim, track);
            }
            DrawText(g, text, _fSmall, Color.White, x + w * 0.5f, y + h * 0.5f);
        }

        private void DrawPortrait(Graphics g, PkFighter me, float x, float y, float r)
        {
            DrawDisc(g, _assets.GetPortrait(me.Kind, me.Form, me.Gear.SkinCode), x, y, r, Color.FromArgb(240, 224, 178, 84), 2.6f * _u);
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
            bool locked = !me.Unlocked(slot), cooling = me.Cooldown[slot] > 0f, poor = me.Mana < me.Cost(slot), split = _arena.CanSplit(me, slot), again = me.InCombo(slot);
            if (_icons[slot] != null) g.DrawImageUnscaled(_icons[slot], (int)Math.Round(c.X - _icons[slot].Width * 0.5f), (int)Math.Round(c.Y - _icons[slot].Height * 0.5f));

            if (locked)
            {
                using (SolidBrush grey = new SolidBrush(Color.FromArgb(205, 26, 24, 34))) g.FillEllipse(grey, rc);
                DrawLock(g, c.X, c.Y - 5f * _u, 9f * _u);
                DrawText(g, SkillBook.UnlockStar(slot) + "★", _fBold, Color.FromArgb(255, 214, 110), c.X, c.Y + 14f * _u);
            }
            else if (split) DrawLabel(g, skill.Shape == SkillShape.Trail ? "TẮT" : "TÁCH", _fBold, Color.FromArgb(255, 246, 190), c.X, c.Y);     // the same key once more
            else if (again)
            {
                // The next blow with the same key, and how much time is left for it.
                using (Pen left = new Pen(Color.FromArgb(255, 255, 214, 96), 3.4f * _u)) g.DrawArc(left, rc.X + 5f * _u, rc.Y + 5f * _u, rc.Width - 10f * _u, rc.Height - 10f * _u, -90f, 360f * Math.Min(1f, me.ComboLeft / skill.Window));
                DrawLabel(g, "LẦN " + (me.ComboNext + 1), _fBold, Color.FromArgb(255, 246, 190), c.X, c.Y);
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
            split |= again;
            Color edge = _held == slot || split ? Color.FromArgb(255, 255, 246, 190) : ready ? Color.FromArgb(245, 238, 186, 78) : Color.FromArgb(220, 112, 102, 128);
            using (Pen rim = new Pen(edge, (_held == slot || split ? 3.6f : 2.4f) * _u)) g.DrawEllipse(rim, rc);
            if (_readyFlash[slot] > 0f && ready)
            {
                float t = _readyFlash[slot] / 0.6f, wide = r + (1f - t) * 12f * _u;
                using (Pen flash = new Pen(Color.FromArgb((int)(230 * t), 255, 240, 160), 4f * _u)) g.DrawEllipse(flash, c.X - wide, c.Y - wide, wide * 2f, wide * 2f);
            }

            float kx = c.X - r * 0.74f, ky = c.Y + r * 0.74f, kr = 10f * _u;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(245, 28, 20, 42))) g.FillEllipse(b, kx - kr, ky - kr, kr * 2f, kr * 2f);
            using (Pen p = new Pen(edge, 1.3f * _u)) g.DrawEllipse(p, kx - kr, ky - kr, kr * 2f, kr * 2f);
            DrawText(g, SkillBook.KeyNames[slot], _scene.WordFont, Color.White, kx, ky);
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
                DrawText(g, ((int)Math.Ceiling(me.NestWait)).ToString(), _scene.WordFont, Color.White, c.X, c.Y);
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
                cost = "Tốn " + s.CostAt(me.Star) + (s.Shape == SkillShape.Trail ? " mana mỗi giây" : " mana") + "  •  Hồi chiêu " + s.Cooldown.ToString("0.#", CultureInfo.InvariantCulture) + " giây" + (me.Unlocked(i) ? "" : "  •  Mở khi đạt " + SkillBook.UnlockStar(i) + "★");
            }
            if (title == null && OverNestButton(_cursor))
            {
                title = "B • Về tổ";
                info = "Bay về tổ và nghỉ tối đa " + (int)PkArena.RestSeconds + " giây: máu và mana hồi rất nhanh, không ai đánh được bạn. Ra chiêu hoặc bấm B lần nữa là hết nghỉ.";
                cost = "Dùng lại sau " + (int)PkArena.NestCooldown + " giây";
            }
            if (title == null) return;
            float w = 330f * _u, pad = 11f * _u;
            SizeF body = g.MeasureString(info, _fSmall, (int)(w - pad * 2f));
            float h = body.Height + 50f * _u, x = Math.Max(6f, Math.Min(_w - w - 6f, _cursor.X - w * 0.5f)), y = top - h - 8f * _u;
            using (GraphicsPath box = UiDraw.RoundRect(x, y, w, h, 9f * _u))
            using (SolidBrush back = new SolidBrush(Color.FromArgb(244, 22, 15, 34)))
            using (Pen rim = new Pen(Color.FromArgb(230, 222, 176, 84), 1.5f * _u))
            using (SolidBrush t = new SolidBrush(Color.FromArgb(255, 224, 130)))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(232, 226, 244)))
            using (SolidBrush m = new SolidBrush(Color.FromArgb(150, 208, 255)))
            {
                g.FillPath(back, box);
                g.DrawPath(rim, box);
                g.DrawString(title, _scene.WordFont, t, x + pad, y + 6f * _u);
                g.DrawString(info, _fSmall, b, new RectangleF(x + pad, y + 25f * _u, w - pad * 2f, body.Height + 4f));
                g.DrawString(cost, _fSmall, m, x + pad, y + h - 20f * _u);
            }
        }
    }
}
