using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    // =========================================================================
    // MASCOT PICKER CARD
    // =========================================================================
    internal sealed class MascotCardControl : Control
    {
        public readonly MascotKind Kind;
        private Bitmap _portrait;
        private string _title = "";
        private string _subtitle = "";
        private Color _accent = Color.White;
        private bool _active;
        private bool _viewed;
        private bool _hovered;
        private readonly bool _hasDeployButton;
        private bool _deployHovered;

        public event Action Chosen;
        public event Action DeployClicked;

        public MascotCardControl(MascotKind kind, bool hasDeployButton)
        {
            Kind = kind;
            _hasDeployButton = hasDeployButton;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = Color.FromArgb(18, 15, 26);
            Cursor = Cursors.Hand;
        }

        public void UpdateCard(Bitmap portrait, string title, string subtitle, Color accent, bool active, bool viewed)
        {
            if (portrait == _portrait && title == _title && subtitle == _subtitle && accent == _accent && active == _active && viewed == _viewed) return;
            _portrait = portrait;
            _title = title;
            _subtitle = subtitle;
            _accent = accent;
            _active = active;
            _viewed = viewed;
            Invalidate();
        }

        // All of them side by side in the small shop: only room for the name and the button.
        public bool IsTiny { get { return Width < 180; } }
        public bool IsNarrow { get { return Width < 105; } }

        // Six of them leave little room: a smaller picture, so that name and button keep theirs.
        private float SmallPicture { get { return Width < 80 ? 25f : 34f; } }
        private bool IsSmall { get { return Width < 120; } }

        // To the right of the text on a wide card, below the name on a narrow one.
        private RectangleF DeployButton
        {
            get
            {
                if (!_hasDeployButton) return RectangleF.Empty;
                if (IsSmall) return new RectangleF(SmallPicture + 6f, Height - 24f, Width - SmallPicture - 10f, 19f);
                if (IsTiny) return new RectangleF(48f, Height - 24f, Width - 55f, 19f);
                return Width >= 280
                    ? new RectangleF(Width - 106f, (Height - 28f) * 0.5f, 96f, 28f)
                    : new RectangleF(Width - 89f, Height - 26f, 82f, 20f);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _deployHovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool over = DeployButton.Contains(e.Location);
            if (over != _deployHovered) { _deployHovered = over; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            Action clicked = DeployButton.Contains(e.Location) ? DeployClicked : Chosen;
            if (clicked != null) clicked();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            if (_hasDeployButton) { PaintWithDeployButton(g); return; }

            using (GraphicsPath p = UiDraw.RoundRect(1, 1, Width - 3, Height - 3, 10f))
            using (SolidBrush bg = new SolidBrush(_viewed ? Color.FromArgb(46, 37, 66) : (_hovered ? Color.FromArgb(38, 32, 54) : Color.FromArgb(28, 23, 40))))
            using (Pen pen = new Pen(_viewed ? Color.FromArgb(245, 255, 218, 90) : Color.FromArgb(85, 78, 110), _viewed ? 1.8f : 1.1f))
            {
                g.FillPath(bg, p);
                g.DrawPath(pen, p);
            }
            bool low = Height < 84, flat = Height < 60;      // seven of them: three close lines of text, none of them wraps
            if (_portrait != null) MascotRoomForm.DrawFitted(g, _portrait, low ? new RectangleF(8f, 4f, 68f, Height - 8f) : new RectangleF(8f, 10f, 68f, Height - 20f));

            float tx = 82f, tw = Width - tx - 6f;
            using (Font f1 = new Font("Segoe UI", 9.4f, FontStyle.Bold))
            using (Font f2 = new Font("Segoe UI", 7.8f, FontStyle.Regular))
            using (Font f3 = new Font("Segoe UI", 7.4f, FontStyle.Bold))
            using (SolidBrush b1 = new SolidBrush(_accent))
            using (SolidBrush b2 = new SolidBrush(Color.FromArgb(212, 208, 228)))
            using (SolidBrush b3 = new SolidBrush(Color.FromArgb(105, 245, 175)))
            using (StringFormat line = new StringFormat())
            {
                if (flat) { line.FormatFlags = StringFormatFlags.NoWrap; line.Trimming = StringTrimming.EllipsisCharacter; }
                float top = flat ? (_active ? 1f : (Height - 35f) * 0.5f) : low ? 4f : 12f;
                g.DrawString(_title, f1, b1, new RectangleF(tx, top, tw, 20f));
                g.DrawString(_subtitle, f2, b2, new RectangleF(tx, flat ? top + 17f : low ? 22f : 33f, tw, flat ? 16f : 32f), line);
                if (_active) g.DrawString("✓ Đang xuất chiến", f3, b3, new RectangleF(tx, Height - (flat ? 17f : low ? 19f : 25f), tw, 18f));
            }
        }

        private void PaintWithDeployButton(Graphics g)
        {
            using (GraphicsPath p = UiDraw.RoundRect(1, 1, Width - 3, Height - 3, 9f))
            using (SolidBrush bg = new SolidBrush(_viewed ? Color.FromArgb(58, 44, 78) : (_hovered ? Color.FromArgb(38, 32, 54) : Color.FromArgb(26, 21, 38))))
            using (Pen pen = new Pen(_viewed ? Color.FromArgb(245, 255, 218, 90) : Color.FromArgb(85, 78, 110), _viewed ? 1.8f : 1.1f))
            {
                g.FillPath(bg, p);
                g.DrawPath(pen, p);
            }
            float side = IsSmall ? SmallPicture : Height - 10f;
            if (_portrait != null) MascotRoomForm.DrawFitted(g, _portrait, new RectangleF(IsSmall ? 3f : IsTiny ? 4f : 7f, (Height - side) * 0.5f, side, side));

            float tx = IsSmall ? side + 4f : IsTiny ? side + 6f : side + 12f;
            using (Font f1 = IsTiny ? FontToFit(g, _title, 8.4f, Width - tx - 2f) : new Font("Segoe UI", 9.4f, FontStyle.Bold))
            using (Font f2 = new Font("Segoe UI", 8.2f, FontStyle.Regular))
            using (SolidBrush b1 = new SolidBrush(_accent))
            using (SolidBrush b2 = new SolidBrush(Color.FromArgb(218, 213, 234)))
            {
                g.DrawString(_title, f1, b1, tx, Height * 0.5f - 20f);
                if (!IsTiny)
                {
                    using (StringFormat oneLine = new StringFormat(StringFormatFlags.NoWrap))
                    {
                        oneLine.Trimming = StringTrimming.EllipsisCharacter;
                        g.DrawString(_subtitle, f2, b2, new RectangleF(tx, Height * 0.5f + 2f, DeployButton.X - tx, 17f), oneLine);
                    }
                }
            }

            RectangleF rc = DeployButton;
            string label = IsNarrow ? (_active ? "✓" : "Dùng") : _active ? "✓ Đang dùng" : "Xuất chiến";
            Color fill = _active ? Color.FromArgb(30, 112, 76) : (_deployHovered ? Color.FromArgb(172, 112, 22) : Color.FromArgb(142, 90, 18));
            using (GraphicsPath p = UiDraw.RoundRect(rc.X, rc.Y, rc.Width, rc.Height, 6f))
            using (SolidBrush bg = new SolidBrush(fill))
            using (Pen pen = new Pen(_active ? Color.FromArgb(95, 245, 175) : Color.FromArgb(255, 222, 95), 1.1f))
            using (Font f = IsSmall ? FontToFit(g, label, 7.8f, rc.Width) : new Font("Segoe UI", 7.8f, FontStyle.Bold))
            using (SolidBrush text = new SolidBrush(_active ? Color.FromArgb(220, 255, 235) : Color.FromArgb(255, 248, 205)))
            using (StringFormat center = new StringFormat(StringFormatFlags.NoWrap))
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                g.FillPath(bg, p);
                g.DrawPath(pen, p);
                if (IsSmall) center.FormatFlags |= StringFormatFlags.NoClip;
                g.DrawString(label, f, text, rc, center);
            }
        }

        // The name in one piece, a little smaller where it has to be.
        private static Font FontToFit(Graphics g, string text, float size, float width)
        {
            while (true)
            {
                Font f = new Font("Segoe UI", size, FontStyle.Bold);
                if (size <= 5.9f || g.MeasureString(text, f).Width <= width) return f;
                f.Dispose();
                size -= 0.3f;
            }
        }
    }

    // =========================================================================
    // UNIFIED GROWTH PANEL: EXP BAR + FIVE STAR FORMS (1★ -> 5★ SMALL TO LARGE)
    // FOR EVERY KIND OF MASCOT
    // =========================================================================
    internal sealed class MascotGrowthControl : Control
    {
        private readonly DragonStateData _state;
        private readonly DragonAssetBundle _assets;
        private readonly Dictionary<Bitmap, Bitmap> _dimmed = new Dictionary<Bitmap, Bitmap>();     // forms not reached yet
        private MascotKind _kind;
        private int _viewStar = 1;
        private int _hoverStar = 0;
        private bool _hoverSwitch = false;
        private long _paintedExp = -1L;
        private int _paintedForm = 0;

        public event Action<int> StarClicked;
        public event Action FormPicked;     // the state already holds the new choice

        public MascotGrowthControl(DragonStateData state, DragonAssetBundle assets)
        {
            _state = state;
            _assets = assets;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = Color.FromArgb(25, 20, 36);
        }

        public void SetView(MascotKind kind, int viewStar)
        {
            _kind = kind;
            _viewStar = Math.Max(1, Math.Min(5, viewStar));
            Invalidate();
        }

        // A tall panel has room to say where the EXP comes from.
        private bool HasHint { get { return Height >= 266; } }

        public void RefreshExp()
        {
            if (_state.GetOwnExp(_kind) != _paintedExp || _state.GetFormStar(_kind) != _paintedForm) Invalidate();
        }

        private bool PickingOn { get { return _state.PickStarOn[(int)_kind]; } }

        // With one star there is nothing to choose from.
        private bool CanPick { get { return _state.GetMascotStar(_kind) > 1; } }

        // The switch and the text next to it.
        private RectangleF SwitchRow { get { return new RectangleF(10f, 72f, Width - 20f, 21f); } }

        private RectangleF GetTile(int star)
        {
            const float gap = 6f, left = 10f, top = 100f;
            float w = (Width - left * 2f - gap * (MascotCatalog.MaxStar - 1)) / MascotCatalog.MaxStar;
            return new RectangleF(left + (star - 1) * (w + gap), top, w, Height - top - (HasHint ? 27f : 9f));
        }

        private int HitStar(Point p)
        {
            for (int s = 1; s <= 5; s++)
                if (GetTile(s).Contains(p)) return s;
            return 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int s = HitStar(e.Location);
            bool onSwitch = CanPick && SwitchRow.Contains(e.Location);
            if (s != _hoverStar || onSwitch != _hoverSwitch)
            {
                _hoverStar = s;
                _hoverSwitch = onSwitch;
                Cursor = s > 0 || onSwitch ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverStar = 0; _hoverSwitch = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int s = HitStar(e.Location);
                if (s > 0) ClickStar(s);
                else if (SwitchRow.Contains(e.Location)) ClickSwitch();
            }
            base.OnMouseClick(e);
        }

        // Every star can be looked at; while picking is on, a star that was reached is also the one to ride out in.
        public void ClickStar(int star)
        {
            if (PickingOn && star <= _state.GetMascotStar(_kind) && star != _state.PickedStar[(int)_kind])
            {
                _state.PickedStar[(int)_kind] = star;
                if (FormPicked != null) FormPicked();
            }
            if (StarClicked != null) StarClicked(star);
        }

        public void ClickSwitch()
        {
            if (!CanPick) return;
            _state.SetPickStarOn(_kind, !PickingOn);
            if (FormPicked != null) FormPicked();
            if (StarClicked != null) StarClicked(_state.GetFormStar(_kind));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            int curStar = _state.GetMascotStar(_kind);
            long curExp = _state.GetMascotExp(_kind);
            _paintedExp = _state.GetOwnExp(_kind);
            const int maxStar = MascotCatalog.MaxStar;
            _paintedForm = _state.GetFormStar(_kind);
            RealmInfo look = _state.GetMascotLookAt(_kind, curStar);
            float progress = MascotCatalog.Progress01(_kind, curExp);
            long nextReq = (curStar >= maxStar) ? 0L : MascotCatalog.GetRequiredExp(_kind, curStar + 1);

            string title = new string('★', curStar) + new string('☆', maxStar - curStar) + "  " + look.Name;
            string progressText = _state.IsStarLent(_kind) ? string.Format("{0:N0} EXP • Đang mượn {1}★ bằng mã", _paintedExp, curStar)
                : curStar >= maxStar
                ? string.Format("{0:N0} EXP • Đã đạt cấp sao cao nhất", curExp)
                : string.Format("{0:N0} / {1:N0} EXP lên {2}★", curExp, nextReq, curStar + 1);

            using (Font f1 = new Font("Segoe UI", 9.8f, FontStyle.Bold))
            using (Font f2 = new Font("Segoe UI", 8.0f, FontStyle.Regular))
            using (SolidBrush b1 = new SolidBrush(look.PrimaryColor))
            using (SolidBrush b2 = new SolidBrush(Color.FromArgb(222, 218, 236)))
            using (StringFormat right = new StringFormat())
            {
                right.Alignment = StringAlignment.Far;
                g.DrawString(title, f1, b1, 9f, 8f);
                g.DrawString(progressText, f2, b2, new RectangleF(Width * 0.48f, 11f, Width * 0.52f - 9f, 18f), right);
            }
            using (GraphicsPath track = UiDraw.RoundRect(10f, 36f, Width - 20f, 10f, 5f))
            using (GraphicsPath fill = UiDraw.RoundRect(10f, 36f, Math.Max(10f, (Width - 20f) * progress), 10f, 5f))
            using (SolidBrush bt = new SolidBrush(Color.FromArgb(50, 43, 68)))
            using (LinearGradientBrush bf = new LinearGradientBrush(new RectangleF(9f, 36f, Width - 18f, 10f), look.PrimaryColor, look.GlowColor, LinearGradientMode.Horizontal))
            {
                g.FillPath(bt, track);
                g.FillPath(bf, fill);
            }

            // A mascot that rides out in a lower form keeps the strength of its highest star.
            int badgeStar = PickingOn && _viewStar <= curStar ? curStar : _viewStar;
            string pvpInfo = CombatStatsCalculator.GetStarPvpBadge(_kind, badgeStar, _state);

            float pvpFontSz = 7.6f;
            while (pvpFontSz > 6.1f)
            {
                using (Font fMeasure = new Font("Segoe UI", pvpFontSz, FontStyle.Bold))
                {
                    if (g.MeasureString(pvpInfo, fMeasure).Width <= Width - 18f) break;
                }
                pvpFontSz -= 0.3f;
            }
            using (Font fPvp = new Font("Segoe UI", pvpFontSz, FontStyle.Bold))
            using (SolidBrush bPvp = new SolidBrush(Color.FromArgb(255, 215, 95)))
            {
                g.DrawString(pvpInfo, fPvp, bPvp, 10f, 52f);
            }

            DrawSwitch(g, curStar);
            for (int s = 1; s <= maxStar; s++) DrawStarTile(g, s, curStar);
            UiKit.StrokeRound(g, new Rectangle(0, 0, Width - 1, Height - 1), 10f, Color.FromArgb(85, 76, 114), 1.1f);
            if (!HasHint) return;
            using (Font fHint = new Font("Segoe UI", 7.8f, FontStyle.Regular))
            using (SolidBrush bHint = new SolidBrush(Color.FromArgb(190, 184, 210)))
                g.DrawString("Linh thú đang xuất chiến nhận 1 EXP cho mỗi lần gõ phím hoặc bấm chuột.", fHint, bHint, 9f, Height - 21f);
        }

        private void DrawSwitch(Graphics g, int reached)
        {
            RectangleF row = SwitchRow;
            const float w = 34f, h = 17f;
            float y = row.Y + (row.Height - h) * 0.5f;
            bool on = PickingOn && CanPick;
            Color track = on ? Color.FromArgb(38, 150, 98) : Color.FromArgb(62, 55, 84);
            if (_hoverSwitch) track = Color.FromArgb(track.R + 16, track.G + 16, track.B + 16);
            using (GraphicsPath p = UiDraw.RoundRect(row.X, y, w, h, h * 0.5f))
            using (SolidBrush b = new SolidBrush(track))
            using (Pen pen = new Pen(on ? Color.FromArgb(110, 245, 180) : Color.FromArgb(112, 104, 142), 1.1f))
            using (SolidBrush knob = new SolidBrush(CanPick ? Color.White : Color.FromArgb(128, 122, 150)))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
                g.FillEllipse(knob, on ? row.X + w - h + 2.5f : row.X + 2.5f, y + 2.5f, h - 5f, h - 5f);
            }

            string text = !CanPick ? "Chọn hình dáng xuất chiến: mở khi đạt 2★"
                : on ? string.Format("Chọn hình dáng xuất chiến: bật • bấm một sao từ 1★ đến {0}★", reached)
                : "Chọn hình dáng xuất chiến: tắt • luôn dùng sao cao nhất";
            using (Font f = new Font("Segoe UI", 8.0f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(on ? Color.FromArgb(130, 245, 188) : Color.FromArgb(200, 195, 218)))
            using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap))
            {
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(text, f, b, new RectangleF(row.X + w + 7f, row.Y, row.Width - w - 7f, row.Height), sf);
            }
        }

        private void DrawStarTile(Graphics g, int star, int current)
        {
            bool isOut = star == _paintedForm;      // the form this mascot rides out in
            RectangleF rc = GetTile(star);
            RealmInfo stageLook = MascotCatalog.GetLook(_kind, star);
            long reqExp = MascotCatalog.GetRequiredExp(_kind, star);
            bool reached = star <= current;
            bool viewed = star == _viewStar;

            using (GraphicsPath p = UiDraw.RoundRect(rc.X, rc.Y, rc.Width, rc.Height, 8f))
            using (SolidBrush bg = new SolidBrush(isOut ? Color.FromArgb(34, 54, 43) : (star == _hoverStar ? Color.FromArgb(44, 37, 62) : Color.FromArgb(30, 25, 43))))
            using (Pen pen = new Pen(viewed ? Color.FromArgb(245, 255, 218, 90) : (isOut ? Color.FromArgb(210, 85, 240, 165) : Color.FromArgb(80, 74, 104)), viewed ? 1.8f : 1.1f))
            {
                g.FillPath(bg, p);
                g.DrawPath(pen, p);
            }

            // Progressive Small-to-Large Framing (1★ compact fledgling -> 5★ colossal divine beast)!
            float availX = rc.X + 4f;
            float availY = rc.Y + 5f;
            float availW = Math.Max(16f, rc.Width - 8f);
            float availH = Math.Max(16f, rc.Height - 43f);
            float sizeFrac = 0.62f + 0.095f * (star - 1); // 62% -> 71.5% -> 81% -> 90.5% -> 100%
            float pw = availW * sizeFrac;
            float ph = availH * sizeFrac;
            RectangleF picBox = new RectangleF(
                availX + (availW - pw) * 0.5f,
                availY + (availH - ph) * 0.58f,
                pw, ph);

            DrawPicture(g, star, reached, picBox);

            using (Font f1 = new Font("Segoe UI", 7.6f, FontStyle.Bold))
            using (Font f2 = new Font("Segoe UI", 7.2f, FontStyle.Regular))
            using (SolidBrush b1 = new SolidBrush(reached ? stageLook.PrimaryColor : Color.FromArgb(150, 145, 168)))
            using (SolidBrush b2 = new SolidBrush(reached ? Color.FromArgb(120, 240, 180) : Color.FromArgb(178, 173, 196)))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                string need = !reached ? string.Format("{0:N0} EXP", reqExp)
                    : PickingOn && CanPick ? (isOut ? "✓ Đang chọn" : "Bấm để chọn")
                    : isOut ? "Hiện tại" : "Đã đạt";
                g.DrawString(new string('★', star), f1, b1, new RectangleF(rc.X, rc.Bottom - 36f, rc.Width, 16f), sf);
                g.DrawString(need, f2, b2, new RectangleF(rc.X, rc.Bottom - 19f, rc.Width, 16f), sf);
            }
        }

        private void DrawPicture(Graphics g, int star, bool reached, RectangleF box)
        {
            Bitmap b = _assets.GetPortrait(_state, _kind, star);
            if (!reached)
            {
                Bitmap dim;
                if (!_dimmed.TryGetValue(b, out dim)) _dimmed[b] = dim = AssetLoader.CreateTintedCopy(b, 0.42f, 0.90f);
                b = dim;
            }
            MascotRoomForm.DrawFitted(g, b, box);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Bitmap b in _dimmed.Values) b.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // MASCOT ROOM: CHOOSE A MASCOT AND WATCH IT GROW 1★ -> 5★
    // =========================================================================
    internal sealed class MascotRoomForm : Form
    {
        private readonly DragonStateData _state;
        private readonly DragonAssetBundle _assets;

        private readonly List<MascotCardControl> _cards = new List<MascotCardControl>();
        private readonly DragonFittingStageControl _stage;
        private readonly MascotGrowthControl _growth;
        private readonly Button _btnDeploy;

        private MascotKind _viewKind;
        private int _viewStar;
        private int _knownStar;         // form the mascot being looked at rides out in

        private bool _draggingHeader = false;
        private Point _dragStartScreen;
        private Point _dragStartForm;

        public event Action MascotChanged;

        public MascotRoomForm(DragonStateData state, DragonAssetBundle assets, Icon appIcon)
        {
            _state = state;
            _assets = assets;
            Text = "Linh thú — Thần Long 3D";
            Icon = appIcon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            BackColor = UiKit.Back;
            ForeColor = Color.FromArgb(242, 238, 248);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            DoubleBuffered = true;
            Size = new Size(700, 698);
            UiKit.ApplyRoundedWindow(this, 12);

            Panel header = new Panel();
            header.BackColor = Color.FromArgb(28, 22, 40);
            header.Bounds = new Rectangle(2, 2, Width - 4, 40);
            header.Paint += delegate(object s, PaintEventArgs pe)
            {
                UiKit.PaintHeaderBar(pe.Graphics, header.ClientRectangle, _state.GetActiveLook().PrimaryColor);
            };
            Label title = new Label();
            title.UseMnemonic = false;
            title.Text = "Điện Linh Thú & Tiến Hóa 1★ → 5★";
            title.Font = new Font("Segoe UI", 10.2f, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(255, 218, 90);
            title.BackColor = Color.Transparent;
            title.Location = new Point(14, 10);
            title.AutoSize = true;
            foreach (Control c in new Control[] { header, title })
            {
                c.MouseDown += OnHeaderMouseDown;
                c.MouseMove += OnHeaderMouseMove;
                c.MouseUp += delegate { _draggingHeader = false; };
            }
            header.Controls.Add(title);
            Button close = DragonShopForm.MakeFlatBtn("✕", new Point(Width - 42, 6), new Size(34, 28), Color.FromArgb(124, 38, 50));
            close.Click += delegate { Hide(); };
            header.Controls.Add(close);
            Controls.Add(header);

            foreach (MascotKind kind in MascotCatalog.All)
            {
                MascotKind captured = kind;
                MascotCardControl card = new MascotCardControl(kind, false);
                int from = 50 + _cards.Count * 384 / MascotCatalog.All.Length, to = 50 + (_cards.Count + 1) * 384 / MascotCatalog.All.Length;
                card.Bounds = new Rectangle(12, from, 214, to - from - 6);     // together as high as the stage
                card.Chosen += delegate { SetView(captured, _state.GetFormStar(captured)); };
                _cards.Add(card);
                Controls.Add(card);
            }

            _btnDeploy = DragonShopForm.MakeFlatBtn("", new Point(12, 436), new Size(214, 36), Color.FromArgb(142, 90, 18));
            _btnDeploy.Font = new Font("Segoe UI", 9.6f, FontStyle.Bold);
            _btnDeploy.Click += delegate { Deploy(); };
            Controls.Add(_btnDeploy);

            _stage = new DragonFittingStageControl(_state, _assets);
            _stage.Bounds = new Rectangle(236, 50, Width - 248, 422);
            Controls.Add(_stage);

            Button fire = DragonShopForm.MakeFlatBtn("Thử tấn công", new Point(12, 480), new Size(104, 30), Color.FromArgb(128, 52, 24));
            fire.Click += delegate { _stage.TriggerPreviewBreath(); };
            Controls.Add(fire);
            Button sleep = DragonShopForm.MakeFlatBtn("Ngủ / thức", new Point(122, 480), new Size(104, 30), Color.FromArgb(64, 48, 102));
            sleep.Click += delegate { _stage.PreviewSleeping = !_stage.PreviewSleeping; };
            Controls.Add(sleep);

            Label hint = new Label();
            hint.Text = "Mỗi lần gõ phím hoặc bấm chuột, linh thú đang xuất chiến nhận 1 EXP và bạn nhận 1 điểm.\n\nBấm các mốc từ 1★ đến 5★ để xem trước hình dáng.\n\nBật “Chọn hình dáng xuất chiến” để dùng bất kỳ sao nào đã đạt. Sức đấu vẫn tính theo sao cao nhất.";
            hint.ForeColor = Color.FromArgb(198, 192, 218);
            hint.BackColor = UiKit.Panel;
            hint.Font = new Font("Segoe UI", 8.2f, FontStyle.Regular);
            hint.Bounds = new Rectangle(22, 525, 194, 154);
            Controls.Add(hint);

            _growth = new MascotGrowthControl(_state, _assets);
            _growth.Bounds = new Rectangle(236, 478, Width - 248, 208);
            _growth.StarClicked += delegate(int star) { SetView(_viewKind, star); };
            _growth.FormPicked += OnFormPicked;
            Controls.Add(_growth);

            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            SetView(_state.ActiveMascot, _state.GetFormStar(_state.ActiveMascot));
        }

        private void SetView(MascotKind kind, int star)
        {
            _viewKind = kind;
            _viewStar = Math.Max(1, Math.Min(5, star));
            _knownStar = _state.GetFormStar(kind);
            _stage.PreviewMascotStar(kind, _viewStar);
            _stage.Caption = string.Format("{0} {1}★ • {2}", MascotCatalog.GetName(kind), _viewStar, MascotCatalog.GetLook(kind, _viewStar).Name);
            _growth.SetView(kind, _viewStar);
            RefreshRoom();
        }

        private void Deploy()
        {
            if (_state.ActiveMascot == _viewKind) return;
            _state.ActiveMascot = _viewKind;
            _state.Save();
            SetView(_viewKind, _state.GetFormStar(_viewKind));
            if (MascotChanged != null) MascotChanged();
        }

        // Another star form was picked, or picking was turned on or off.
        private void OnFormPicked()
        {
            _knownStar = _state.GetFormStar(_viewKind);
            _state.SaveInBackground();
            RefreshRoom();
            if (_viewKind == _state.ActiveMascot && MascotChanged != null) MascotChanged();
        }

        public void RefreshRoom()
        {
            // The mascot may evolve while it is being looked at.
            int nowStar = _state.GetFormStar(_viewKind);
            if (nowStar != _knownStar)
            {
                bool following = _viewStar == _knownStar;
                _knownStar = nowStar;
                if (following) { SetView(_viewKind, nowStar); return; }
            }

            foreach (MascotCardControl card in _cards)
            {
                RealmInfo look = _state.GetMascotLook(card.Kind);
                card.UpdateCard(_assets.GetPortrait(_state, card.Kind, _state.GetFormStar(card.Kind)), MascotCatalog.GetName(card.Kind),
                    string.Format("{0} Lv.{1} {2}", _state.GetStarText(card.Kind), _state.GetMascotLevel(card.Kind), look.Name),
                    look.PrimaryColor, _state.ActiveMascot == card.Kind, _viewKind == card.Kind);
            }

            bool active = _state.ActiveMascot == _viewKind;
            _btnDeploy.Text = active ? "✓ Đang xuất chiến" : "Xuất chiến";
            _btnDeploy.BackColor = active ? Color.FromArgb(30, 100, 70) : Color.FromArgb(142, 90, 18);
            _growth.Invalidate();
        }

        public void StepRoomAnimation(float dt)
        {
            _stage.StepPreview(dt);
        }

        public static void DrawFitted(Graphics g, Bitmap b, RectangleF box)
        {
            float k = Math.Min(box.Width / b.Width, box.Height / b.Height);
            float w = b.Width * k, h = b.Height * k;
            g.DrawImage(b, box.X + (box.Width - w) * 0.5f, box.Y + (box.Height - h) * 0.5f, w, h);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Hide(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Color accent = _state.GetActiveLook().PrimaryColor;
            UiKit.PaintWindowBackdrop(e.Graphics, this, accent);
            UiKit.PaintCard(e.Graphics, new Rectangle(12, 516, 214, 170), 10f, UiKit.Panel, UiKit.Line, 1f);
            UiKit.PaintWindowFrame(e.Graphics, this, accent, 12);
        }

        private void OnHeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            _draggingHeader = true;
            _dragStartScreen = Cursor.Position;
            _dragStartForm = Location;
        }

        private void OnHeaderMouseMove(object sender, MouseEventArgs e)
        {
            if (!_draggingHeader) return;
            Point p = Cursor.Position;
            Location = new Point(_dragStartForm.X + p.X - _dragStartScreen.X, _dragStartForm.Y + p.Y - _dragStartScreen.Y);
        }
    }
}
