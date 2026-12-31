using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    // =========================================================================
    // COLOURS, FONTS AND SMALL PARTS SHARED BY THE FRIENDS, ARENA AND MENU WINDOWS
    // Sizes are written for a 96 dpi screen; U and Text make them fit the real one.
    // =========================================================================
    internal static class UiKit
    {
        public static readonly Color Back = Color.FromArgb(18, 15, 26);
        public static readonly Color Panel = Color.FromArgb(25, 21, 37);
        public static readonly Color Card = Color.FromArgb(35, 30, 52);
        public static readonly Color CardHot = Color.FromArgb(46, 40, 68);
        public static readonly Color Line = Color.FromArgb(54, 47, 76);
        public static readonly Color Gold = Color.FromArgb(255, 214, 92);
        public static readonly Color White = Color.FromArgb(243, 240, 250);
        public static readonly Color Quiet = Color.FromArgb(172, 165, 194);
        public static readonly Color Good = Color.FromArgb(92, 226, 162);
        public static readonly Color Bad = Color.FromArgb(255, 142, 128);

        // Buttons: the one main action of a place, ordinary ones, and those that end something.
        public static readonly Color Main = Color.FromArgb(150, 98, 20);
        public static readonly Color Plain = Color.FromArgb(48, 42, 70);
        public static readonly Color Go = Color.FromArgb(28, 104, 78);
        public static readonly Color End = Color.FromArgb(108, 36, 46);

        public static float Scale = ReadScale();
        private static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();

        private static float ReadScale()
        {
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f, g.DpiX / 96f);
        }

        public static int U(float size) { return (int)Math.Round(size * Scale); }

        public static Rectangle R(float x, float y, float w, float h) { return new Rectangle(U(x), U(y), U(w), U(h)); }

        // Kept for the life of the app, so never dispose one.
        public static Font Text(float pixels, bool bold = false)
        {
            string key = pixels * Scale + "|" + bold;
            Font f;
            if (!_fonts.TryGetValue(key, out f))
                _fonts[key] = f = new Font("Segoe UI", pixels * Scale, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            return f;
        }

        public static Button Button(string text, Color back)
        {
            Button b = new Button();
            b.UseMnemonic = false;
            b.Text = text;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.Font = Text(12f, true);
            b.ForeColor = Color.White;
            b.Cursor = Cursors.Hand;
            Paint(b, back);
            return b;
        }

        public static void Paint(Button b, Color back)
        {
            b.BackColor = back;
            b.FlatAppearance.BorderColor = back == Plain ? Color.FromArgb(82, 73, 112) : ControlPaint.Light(back, 0.35f);
            b.FlatAppearance.MouseOverBackColor = Mix(back, Color.White, 0.10f);
            b.FlatAppearance.MouseDownBackColor = Mix(back, Color.Black, 0.18f);
        }

        // A button with nothing to do right now stays readable; its own click handler does nothing then.
        public static void Paint(Button b, Color back, bool usable)
        {
            Paint(b, usable ? back : Card);
            b.ForeColor = usable ? Color.White : Quiet;
            b.Cursor = usable ? Cursors.Hand : Cursors.Default;
            b.TabStop = usable;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static Label Label(string text, float pixels, bool bold, Color color)
        {
            Label l = new Label();
            l.UseMnemonic = false;
            l.Text = text;
            l.Font = Text(pixels, bold);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            return l;
        }

        public static CueTextBox Box(string cue, int maxLength)
        {
            CueTextBox t = new CueTextBox();
            t.Cue = cue;
            t.AccessibleName = cue;
            t.MaxLength = maxLength;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = Color.FromArgb(38, 32, 57);
            t.ForeColor = White;
            t.Font = Text(14f);
            return t;
        }

        // Lets the user move a borderless window by these parts of it.
        public static void DragBy(Form form, params Control[] handles)
        {
            Point grip = Point.Empty;
            foreach (Control c in handles)
            {
                c.MouseDown += delegate { grip = new Point(Cursor.Position.X - form.Left, Cursor.Position.Y - form.Top); };
                c.MouseMove += delegate(object s, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Left) form.Location = new Point(Cursor.Position.X - grip.X, Cursor.Position.Y - grip.Y);
                };
            }
        }

        public static ContextMenuStrip Menu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.ShowImageMargin = false;
            m.Font = Text(13f);
            m.BackColor = Card;
            m.ForeColor = White;
            m.Renderer = new ToolStripProfessionalRenderer(new MenuColors());
            return m;
        }

        private sealed class MenuColors : ProfessionalColorTable
        {
            public override Color MenuItemSelected { get { return CardHot; } }
            public override Color MenuItemSelectedGradientBegin { get { return CardHot; } }
            public override Color MenuItemSelectedGradientEnd { get { return CardHot; } }
            public override Color MenuItemBorder { get { return Line; } }
            public override Color MenuBorder { get { return Line; } }
            public override Color ToolStripDropDownBackground { get { return Card; } }
        }

        public static void FillRound(Graphics g, Rectangle r, float radius, Color color)
        {
            using (GraphicsPath p = UiDraw.RoundRect(r.X, r.Y, r.Width, r.Height, radius))
            using (SolidBrush b = new SolidBrush(color)) g.FillPath(b, p);
        }

        public static void Badge(Graphics g, int right, int middle, int count)
        {
            if (count <= 0) return;
            string text = count > 99 ? "99+" : count.ToString();
            Size t = TextRenderer.MeasureText(g, text, Text(11f, true), Size.Empty, TextFormatFlags.NoPadding);
            int h = U(18), w = Math.Max(h, t.Width + U(10));
            Rectangle r = new Rectangle(right - w, middle - h / 2, w, h);
            FillRound(g, r, h / 2f, Color.FromArgb(214, 52, 60));
            TextRenderer.DrawText(g, text, Text(11f, true), r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // A text box that says what belongs in it while it is empty, also when it has several lines.
    internal sealed class CueTextBox : TextBox
    {
        public string Cue = "";

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            const int WM_PAINT = 0x000F, WM_PRINTCLIENT = 0x0318;
            if ((m.Msg != WM_PAINT && m.Msg != WM_PRINTCLIENT) || TextLength > 0 || Cue == "") return;
            using (Graphics g = m.Msg == WM_PAINT ? Graphics.FromHwnd(Handle) : Graphics.FromHdc(m.WParam))
                TextRenderer.DrawText(g, Cue, Font, new Rectangle(1, 1, ClientSize.Width - 2, ClientSize.Height - 2), Color.FromArgb(134, 126, 158), BackColor, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            if (TextLength <= 1) Invalidate();
        }
    }

    // Round pictures of mascots, made once per size.
    internal sealed class MascotAvatars : IDisposable
    {
        private readonly DragonAssetBundle _assets;
        private readonly Dictionary<string, Bitmap> _made = new Dictionary<string, Bitmap>();

        public MascotAvatars(DragonAssetBundle assets) { _assets = assets; }

        public void Draw(Graphics g, int x, int y, int size, MascotKind kind, int star, bool online)
        {
            string key = kind + "|" + star + "|" + size;
            Bitmap b;
            if (!_made.TryGetValue(key, out b)) _made[key] = b = Make(kind, star, size);
            g.DrawImageUnscaled(b, x, y);
            if (online) DrawDot(g, x + size, y + size, UiKit.Good);
        }

        public static void DrawDot(Graphics g, int right, int bottom, Color color)
        {
            int d = UiKit.U(12);
            using (SolidBrush rim = new SolidBrush(UiKit.Panel)) g.FillEllipse(rim, right - d, bottom - d, d, d);
            using (SolidBrush dot = new SolidBrush(color)) g.FillEllipse(dot, right - d + UiKit.U(2), bottom - d + UiKit.U(2), d - UiKit.U(4), d - UiKit.U(4));
        }

        public static void DrawGroup(Graphics g, int x, int y, int size, string name)
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(62, 74, 128))) g.FillEllipse(b, x, y, size, size);
            string letter = name.Length == 0 ? "?" : name.Substring(0, char.IsHighSurrogate(name[0]) && name.Length > 1 ? 2 : 1).ToUpper();
            TextRenderer.DrawText(g, letter, UiKit.Text(size * 0.46f / UiKit.Scale, true), new Rectangle(x, y, size, size), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        private Bitmap Make(MascotKind kind, int star, int size)
        {
            Bitmap portrait = kind == MascotKind.Phoenix ? _assets.GetPhoenixPortrait(star, 0)
                : kind == MascotKind.Goat ? _assets.GetGoatPortrait(star, 0)
                : kind == MascotKind.Pikachu ? _assets.GetPikachuPortrait(star)
                : kind == MascotKind.Wukong ? _assets.GetWukongPortrait(star) : _assets.GetDragonPortrait(star);
            Color tint = MascotCatalog.GetLook(kind, star).PrimaryColor;
            Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (SolidBrush back = new SolidBrush(UiKit.Mix(Color.FromArgb(30, 25, 46), tint, 0.22f))) g.FillEllipse(back, 0.5f, 0.5f, size - 1f, size - 1f);
                float pad = size * 0.10f;
                MascotRoomForm.DrawFitted(g, portrait, new RectangleF(pad, pad, size - pad * 2f, size - pad * 2f));
                using (Pen rim = new Pen(Color.FromArgb(150, tint), Math.Max(1f, size / 36f))) g.DrawEllipse(rim, 1f, 1f, size - 2.5f, size - 2.5f);
            }
            return b;
        }

        public void Dispose()
        {
            foreach (Bitmap b in _made.Values) b.Dispose();
            _made.Clear();
        }
    }

    // A switch with its label: the whole row can be clicked.
    internal sealed class SwitchRow : Control
    {
        private bool _on;
        private bool _hot;

        public event Action Toggled;

        public SwitchRow(string text)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Text = text;
            AccessibleRole = AccessibleRole.CheckButton;
            Font = UiKit.Text(13f);
            Cursor = Cursors.Hand;
        }

        public bool On
        {
            get { return _on; }
            set
            {
                if (_on == value) return;
                _on = value;
                Invalidate();
            }
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hot = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hot = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); if (Toggled != null) Toggled(); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent == null ? UiKit.Back : Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_hot || Focused) UiKit.FillRound(g, new Rectangle(0, 0, Width, Height), UiKit.U(7), UiKit.Card);
            int w = UiKit.U(34), h = UiKit.U(18), pad = UiKit.U(8);
            Rectangle track = new Rectangle(Width - w - pad, (Height - h) / 2, w, h);
            UiKit.FillRound(g, track, h / 2f, _on ? Color.FromArgb(34, 150, 106) : Color.FromArgb(70, 63, 94));
            int d = h - UiKit.U(4);
            using (SolidBrush knob = new SolidBrush(Color.White)) g.FillEllipse(knob, _on ? track.Right - d - UiKit.U(2) : track.X + UiKit.U(2), track.Y + UiKit.U(2), d, d);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(pad, 0, track.X - pad * 2, Height), _on ? UiKit.White : UiKit.Quiet,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    // A dark list that draws itself and scrolls by wheel or by its slim bar.
    internal abstract class DarkScroll : Control
    {
        private int _scroll;
        private int _barGrip = -1;
        protected int ContentHeight;
        protected Point Mouse = new Point(-1, -1);

        protected DarkScroll()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = UiKit.Panel;
        }

        protected int MaxScroll { get { return Math.Max(0, ContentHeight - Height); } }
        protected bool IsAtEnd { get { return _scroll >= MaxScroll - UiKit.U(30); } }

        protected int Scroll
        {
            get { return Math.Max(0, Math.Min(MaxScroll, _scroll)); }
            set
            {
                int v = Math.Max(0, Math.Min(MaxScroll, value));
                if (v == _scroll) return;
                _scroll = v;
                Invalidate();
            }
        }

        // y is that of the content's top on screen
        protected abstract void PaintContent(Graphics g, int y);

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            PaintContent(g, -Scroll);
            if (MaxScroll > 0) UiKit.FillRound(g, BarThumb(), UiKit.U(3), _barGrip >= 0 ? Color.FromArgb(150, 138, 190) : Color.FromArgb(86, 78, 116));
        }

        private Rectangle BarThumb()
        {
            int h = Math.Max(UiKit.U(28), (int)((long)Height * Height / Math.Max(1, ContentHeight)));
            int y = (int)((long)(Height - h) * Scroll / Math.Max(1, MaxScroll));
            return new Rectangle(Width - UiKit.U(7), y, UiKit.U(5), h);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Scroll -= e.Delta * UiKit.U(60) / 120;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Form f = FindForm();
            if (f != null && f.ContainsFocus && !(f.ActiveControl is TextBox)) Focus();     // so the wheel works, without stealing the caret
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || MaxScroll == 0 || e.X < Width - UiKit.U(12)) return;
            Rectangle thumb = BarThumb();
            _barGrip = thumb.Contains(new Point(thumb.X, e.Y)) ? e.Y - thumb.Y : thumb.Height / 2;
            DragBar(e.Y);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Mouse = e.Location;
            if (_barGrip >= 0) DragBar(e.Y);
            else Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool wasBar = _barGrip >= 0;
            _barGrip = -1;
            if (wasBar) Invalidate();
            else if (ClientRectangle.Contains(e.Location)) OnPressed(e);
        }

        // A click that was not meant for the scroll bar.
        protected virtual void OnPressed(MouseEventArgs e) { }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Mouse = new Point(-1, -1);
            Invalidate();
        }

        private void DragBar(int y)
        {
            int room = Height - BarThumb().Height;
            if (room > 0) Scroll = (int)((long)(y - _barGrip) * MaxScroll / room);
        }
    }
}
