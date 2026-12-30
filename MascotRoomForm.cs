using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    // =========================================================================
    // MASCOT PICKER CARD (DRAGON / PHOENIX)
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

        public MascotCardControl(MascotKind kind)
        {
            Kind = kind;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            BackColor = Color.FromArgb(18, 15, 26);
            Cursor = Cursors.Hand;
        }

        public void UpdateCard(Bitmap portrait, string title, string subtitle, Color accent, bool active, bool viewed)
        {
            _portrait = portrait;
            _title = title;
            _subtitle = subtitle;
            _accent = accent;
            _active = active;
            _viewed = viewed;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            using (GraphicsPath p = UiDraw.RoundRect(1, 1, Width - 3, Height - 3, 10f))
            using (SolidBrush bg = new SolidBrush(_viewed ? Color.FromArgb(46, 37, 66) : (_hovered ? Color.FromArgb(38, 32, 54) : Color.FromArgb(28, 23, 40))))
            using (Pen pen = new Pen(_viewed ? Color.FromArgb(245, 255, 218, 90) : Color.FromArgb(85, 78, 110), _viewed ? 1.8f : 1.1f))
            {
                g.FillPath(bg, p);
                g.DrawPath(pen, p);
            }
            if (_portrait != null) MascotRoomForm.DrawFitted(g, _portrait, new RectangleF(8f, 10f, 68f, Height - 20f));

            float tx = 82f, tw = Width - tx - 6f;
            using (Font f1 = new Font("Segoe UI", 9.4f, FontStyle.Bold))
            using (Font f2 = new Font("Segoe UI", 7.8f, FontStyle.Regular))
            using (Font f3 = new Font("Segoe UI", 7.4f, FontStyle.Bold))
            using (SolidBrush b1 = new SolidBrush(_accent))
            using (SolidBrush b2 = new SolidBrush(Color.FromArgb(212, 208, 228)))
            using (SolidBrush b3 = new SolidBrush(Color.FromArgb(105, 245, 175)))
            {
                g.DrawString(_title, f1, b1, new RectangleF(tx, 12f, tw, 20f));
                g.DrawString(_subtitle, f2, b2, new RectangleF(tx, 33f, tw, 32f));
                if (_active) g.DrawString("✓ Đang xuất chiến", f3, b3, new RectangleF(tx, Height - 25f, tw, 18f));
            }
        }
    }

    // =========================================================================
    // UNIFIED GROWTH PANEL: EXP BAR + FIVE STAR FORMS (1★ -> 5★ SMALL TO LARGE)
    // FOR BOTH CELESTIAL DRAGON AND FIRE PHOENIX!
    // =========================================================================
    internal sealed class MascotGrowthControl : Control
    {
        private readonly DragonStateData _state;
        private readonly DragonAssetBundle _assets;
        private readonly Bitmap[] _dimmedPhoenix = new Bitmap[PhoenixCatalog.MaxStar];
        private readonly Bitmap[] _dimmedDragon = new Bitmap[DragonCatalog.MaxStar];
        private MascotKind _kind;
        private int _viewStar = 1;
        private int _hoverStar = 0;

        public event Action<int> StarClicked;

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

        private RectangleF GetTile(int star)
        {
            const float gap = 6f, left = 10f, top = 74f;
            float w = (Width - left * 2f - gap * (PhoenixCatalog.MaxStar - 1)) / PhoenixCatalog.MaxStar;
            return new RectangleF(left + (star - 1) * (w + gap), top, w, Height - top - 9f);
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
            if (s != _hoverStar) { _hoverStar = s; Cursor = s > 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hoverStar = 0; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int s = HitStar(e.Location);
            if (e.Button == MouseButtons.Left && s > 0 && StarClicked != null) StarClicked(s);
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            bool isPhoenix = (_kind == MascotKind.Phoenix);
            int curStar = isPhoenix ? _state.GetPhoenixStar() : _state.GetDragonStar();
            long curExp = isPhoenix ? _state.PhoenixExp : _state.DragonExp;
            int maxStar = isPhoenix ? PhoenixCatalog.MaxStar : DragonCatalog.MaxStar;
            RealmInfo look = isPhoenix ? PhoenixCatalog.Get(curStar).Look : DragonCatalog.Get(curStar).Look;
            float progress = isPhoenix ? PhoenixCatalog.Progress01(curExp) : DragonCatalog.Progress01(curExp);
            long nextReq = (curStar >= maxStar)
                ? 0L
                : (isPhoenix ? PhoenixCatalog.Get(curStar + 1).RequiredExp : DragonCatalog.Get(curStar + 1).RequiredExp);

            string title = new string('★', curStar) + new string('☆', maxStar - curStar) + "  " + look.Name;
            string progressText = curStar >= maxStar
                ? string.Format("{0:N0} EXP • Đã đạt 5★ tối đa", curExp)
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

            int badgeStar = _viewStar > 0 ? _viewStar : curStar;
            string pvpInfo = isPhoenix
                ? CombatStatsCalculator.GetPhoenixStarPvpBadge(Math.Max(1, badgeStar), _state)
                : CombatStatsCalculator.GetDragonStarPvpBadge(Math.Max(1, badgeStar), _state);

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

            for (int s = 1; s <= maxStar; s++) DrawStarTile(g, s, curStar, isPhoenix);
        }

        private void DrawStarTile(Graphics g, int star, int current, bool isPhoenix)
        {
            RectangleF rc = GetTile(star);
            RealmInfo stageLook = isPhoenix ? PhoenixCatalog.Get(star).Look : DragonCatalog.Get(star).Look;
            long reqExp = isPhoenix ? PhoenixCatalog.Get(star).RequiredExp : DragonCatalog.Get(star).RequiredExp;
            bool reached = star <= current;
            bool viewed = star == _viewStar;

            using (GraphicsPath p = UiDraw.RoundRect(rc.X, rc.Y, rc.Width, rc.Height, 8f))
            using (SolidBrush bg = new SolidBrush(star == current ? Color.FromArgb(34, 54, 43) : (star == _hoverStar ? Color.FromArgb(44, 37, 62) : Color.FromArgb(30, 25, 43))))
            using (Pen pen = new Pen(viewed ? Color.FromArgb(245, 255, 218, 90) : (star == current ? Color.FromArgb(210, 85, 240, 165) : Color.FromArgb(80, 74, 104)), viewed ? 1.8f : 1.1f))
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

            DrawPicture(g, star, reached, isPhoenix, picBox);

            using (Font f1 = new Font("Segoe UI", 7.6f, FontStyle.Bold))
            using (Font f2 = new Font("Segoe UI", 7.2f, FontStyle.Regular))
            using (SolidBrush b1 = new SolidBrush(reached ? stageLook.PrimaryColor : Color.FromArgb(150, 145, 168)))
            using (SolidBrush b2 = new SolidBrush(reached ? Color.FromArgb(120, 240, 180) : Color.FromArgb(178, 173, 196)))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                string need = star == current ? "Hiện tại" : (reached ? "Đã đạt" : string.Format("{0:N0} EXP", reqExp));
                g.DrawString(new string('★', star), f1, b1, new RectangleF(rc.X, rc.Bottom - 36f, rc.Width, 16f), sf);
                g.DrawString(need, f2, b2, new RectangleF(rc.X, rc.Bottom - 19f, rc.Width, 16f), sf);
            }
        }

        private void DrawPicture(Graphics g, int star, bool reached, bool isPhoenix, RectangleF box)
        {
            Bitmap b = isPhoenix ? _assets.GetPhoenixPortrait(star) : _assets.GetDragonPortrait(star);
            Bitmap[] dimArr = isPhoenix ? _dimmedPhoenix : _dimmedDragon;
            if (!reached)
            {
                if (dimArr[star - 1] == null) dimArr[star - 1] = AssetLoader.CreateTintedCopy(b, 0.42f, 0.90f);
                b = dimArr[star - 1]; // silhouette of a form not reached yet
            }
            MascotRoomForm.DrawFitted(g, b, box);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Bitmap b in _dimmedPhoenix) if (b != null) b.Dispose();
                foreach (Bitmap b in _dimmedDragon) if (b != null) b.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // MASCOT ROOM: CHOOSE DRAGON OR PHOENIX, WATCH THE PHOENIX GROW 1★ -> 5★
    // =========================================================================
    internal sealed class MascotRoomForm : Form
    {
        private readonly DragonStateData _state;
        private readonly DragonAssetBundle _assets;

        private readonly MascotCardControl _cardDragon = new MascotCardControl(MascotKind.Dragon);
        private readonly MascotCardControl _cardPhoenix = new MascotCardControl(MascotKind.Phoenix);
        private readonly DragonFittingStageControl _stage;
        private readonly MascotGrowthControl _growth;
        private readonly Button _btnDeploy;

        private readonly MascotCardControl _cardPikachu = new MascotCardControl(MascotKind.Dragon);
        private readonly Label _pikachuInfo;
        private readonly Label _title;
        public bool LaunchPicker;       // shown at start: choosing a pet closes the window
        private MascotKind _viewKind;
        private bool _viewPikachu;
        private int _viewStar;
        private int _knownDragonStar;
        private int _knownPhoenixStar;

        private bool _draggingHeader = false;
        private Point _dragStartScreen;
        private Point _dragStartForm;

        public event Action MascotChanged;

        public MascotRoomForm(DragonStateData state, DragonAssetBundle assets, Icon appIcon)
        {
            _state = state;
            _assets = assets;
            Text = "Linh Thú";
            Icon = appIcon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.FromArgb(18, 15, 26);
            ForeColor = Color.FromArgb(242, 238, 248);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            DoubleBuffered = true;
            Size = new Size(700, 580);

            Panel header = new Panel();
            header.BackColor = Color.FromArgb(28, 22, 40);
            header.Bounds = new Rectangle(2, 2, Width - 4, 38);
            Label title = _title = new Label();
            title.Text = "★ LINH THÚ — CHỌN VÀ NUÔI LỚN";
            title.Font = new Font("Segoe UI", 9.8f, FontStyle.Bold);
            title.ForeColor = Color.FromArgb(255, 218, 90);
            title.Location = new Point(14, 9);
            title.AutoSize = true;
            foreach (Control c in new Control[] { header, title })
            {
                c.MouseDown += OnHeaderMouseDown;
                c.MouseMove += OnHeaderMouseMove;
                c.MouseUp += delegate { _draggingHeader = false; };
            }
            header.Controls.Add(title);
            Button close = DragonShopForm.MakeFlatBtn("✕", new Point(Width - 42, 5), new Size(34, 28), Color.FromArgb(88, 28, 38));
            close.Click += delegate { Hide(); };
            header.Controls.Add(close);
            Controls.Add(header);

            _cardDragon.Bounds = new Rectangle(12, 50, 214, 98);
            _cardPhoenix.Bounds = new Rectangle(12, 154, 214, 98);
            _cardDragon.Click += delegate { SetView(MascotKind.Dragon, _state.GetDragonStar()); };
            _cardPhoenix.Click += delegate { SetView(MascotKind.Phoenix, _state.GetPhoenixStar()); };
            Controls.Add(_cardDragon);
            Controls.Add(_cardPhoenix);
            _cardPikachu.Bounds = new Rectangle(12, 258, 214, 98);
            _cardPikachu.Click += delegate { SetPikachuView(); };
            Controls.Add(_cardPikachu);

            _btnDeploy = DragonShopForm.MakeFlatBtn("", new Point(12, 366), new Size(214, 42), Color.FromArgb(142, 90, 18));
            _btnDeploy.Font = new Font("Segoe UI", 9.6f, FontStyle.Bold);
            _btnDeploy.Click += delegate { Deploy(); };
            Controls.Add(_btnDeploy);

            _stage = new DragonFittingStageControl(_state, _assets);
            _stage.Bounds = new Rectangle(236, 50, Width - 248, 328);
            Controls.Add(_stage);

            Button fire = DragonShopForm.MakeFlatBtn("Phun Lửa Thử", new Point(12, 416), new Size(104, 30), Color.FromArgb(128, 52, 24));
            fire.Click += delegate { _stage.TriggerPreviewBreath(); };
            Controls.Add(fire);
            Button sleep = DragonShopForm.MakeFlatBtn("Ngủ / Thức", new Point(122, 416), new Size(104, 30), Color.FromArgb(64, 48, 102));
            sleep.Click += delegate { _stage.PreviewSleeping = !_stage.PreviewSleeping; };
            Controls.Add(sleep);

            Label hint = new Label();
            hint.Text = "Linh thú đang xuất chiến nhận +1 EXP cho mỗi phím gõ hoặc click chuột (+1 Điểm Đổi Quà).\n\nBấm vào từng mốc 1★ → 5★ bên phải để xem thử hình dáng tiến hóa từ nhỏ đến lớn!";
            hint.ForeColor = Color.FromArgb(190, 184, 210);
            hint.Font = new Font("Segoe UI", 8.2f, FontStyle.Regular);
            hint.Bounds = new Rectangle(12, 454, 214, 118);
            Controls.Add(hint);

            _growth = new MascotGrowthControl(_state, _assets);
            _growth.Bounds = new Rectangle(236, 386, Width - 248, 182);
            _growth.StarClicked += delegate(int star) { SetView(_viewKind, star); };
            Controls.Add(_growth);

            _pikachuInfo = new Label();     // takes the place of the star panel, Pikachu has no stars
            _pikachuInfo.Bounds = _growth.Bounds;
            _pikachuInfo.Padding = new Padding(12);
            _pikachuInfo.BackColor = Color.FromArgb(25, 20, 36);
            _pikachuInfo.ForeColor = Color.FromArgb(222, 218, 236);
            _pikachuInfo.Text = "Pikachu không có cấp sao, không cần nuôi EXP.\n\n"
                + "• Giữ con lăn chuột: 10 Vạn Vôn theo con trỏ\n"
                + "• Chuột phải vào Pikachu: bảng hành động\n"
                + "• Menu > Cả Hai: đi cùng Rồng hoặc Phượng";
            Controls.Add(_pikachuInfo);

            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            if (_state.IsPikachuAlone) SetPikachuView();
            else SetView(_state.ActiveMascot, _state.GetMascotStar(_state.ActiveMascot));
        }

        private void SetPikachuView()
        {
            _viewPikachu = true;
            _growth.Visible = false;
            _pikachuInfo.Visible = true;
            _stage.PreviewPikachu();
            _stage.Caption = "Pikachu • Giữ chuột trong khung để phóng điện";
            RefreshRoom();
        }

        private void SetView(MascotKind kind, int star)
        {
            _viewPikachu = false;
            _growth.Visible = true;
            _pikachuInfo.Visible = false;
            _viewKind = kind;
            _viewStar = Math.Max(1, Math.Min(5, star));
            _knownDragonStar = _state.GetDragonStar();
            _knownPhoenixStar = _state.GetPhoenixStar();
            _stage.PreviewMascotStar(kind, _viewStar);
            _stage.Caption = kind == MascotKind.Phoenix
                ? string.Format("Phượng Hoàng {0}★ • {1}", _viewStar, PhoenixCatalog.Get(_viewStar).Look.Name)
                : string.Format("Thần Long {0}★ • {1}", _viewStar, DragonCatalog.Get(_viewStar).Look.Name);
            _growth.SetView(kind, _viewStar);
            RefreshRoom();
        }

        private void Deploy()
        {
            if (IsViewedDeployed())
            {
                if (LaunchPicker) Hide();
                return;
            }
            if (_viewPikachu) _state.PetMode = PetDisplayMode.PikachuOnly;
            else _state.DeployMainMascot(_viewKind);
            _state.Save();
            if (_viewPikachu) RefreshRoom();
            else SetView(_viewKind, _state.GetMascotStar(_viewKind));
            if (MascotChanged != null) MascotChanged();
            if (LaunchPicker) Hide();
        }

        private bool IsViewedDeployed()
        {
            if (_viewPikachu) return _state.IsPikachuAlone;
            return _state.PetMode == PetDisplayMode.DragonOnly && _state.ActiveMascot == _viewKind;
        }

        public void RefreshRoom()
        {
            int dStar = _state.GetDragonStar();
            int pStar = _state.GetPhoenixStar();
            if (dStar != _knownDragonStar || pStar != _knownPhoenixStar)
            {
                bool followingDragon = !_viewPikachu && _viewKind == MascotKind.Dragon && _viewStar == _knownDragonStar && dStar != _knownDragonStar;
                bool followingPhoenix = !_viewPikachu && _viewKind == MascotKind.Phoenix && _viewStar == _knownPhoenixStar && pStar != _knownPhoenixStar;
                _knownDragonStar = dStar;
                _knownPhoenixStar = pStar;
                if (followingDragon) { SetView(MascotKind.Dragon, dStar); return; }
                if (followingPhoenix) { SetView(MascotKind.Phoenix, pStar); return; }
            }

            RealmInfo dLook = DragonCatalog.Get(dStar).Look;
            RealmInfo pLook = PhoenixCatalog.Get(pStar).Look;
            bool phoenixOut = _state.ActiveMascot == MascotKind.Phoenix;
            _cardDragon.UpdateCard(_assets.GetDragonPortrait(dStar), "Thần Long",
                string.Format("{0}★ {1}", dStar, dLook.Name), dLook.PrimaryColor, !phoenixOut && !_state.IsPikachuAlone, !_viewPikachu && _viewKind == MascotKind.Dragon);
            _cardPhoenix.UpdateCard(_assets.GetPhoenixPortrait(pStar), "Phượng Hoàng Lửa",
                string.Format("{0}★ {1}", pStar, pLook.Name), pLook.PrimaryColor, phoenixOut && !_state.IsPikachuAlone, !_viewPikachu && _viewKind == MascotKind.Phoenix);
            _cardPikachu.UpdateCard(_assets.PikachuIdle, "Pikachu", "10 Vạn Vôn, chạy theo chuột",
                Color.FromArgb(255, 224, 52), _state.PetMode != PetDisplayMode.DragonOnly, _viewPikachu);

            bool active = IsViewedDeployed();
            string viewName = _viewPikachu ? "Pikachu" : (_viewKind == MascotKind.Phoenix ? "Phượng Hoàng" : "Thần Long");
            _btnDeploy.Text = LaunchPicker ? "Chọn " + viewName : (active ? "✓ Đang Xuất Chiến" : "Xuất Chiến");
            _title.Text = LaunchPicker ? "★ HÔM NAY BẠN CHỌN AI? RỒNG • PHƯỢNG • PIKACHU" : "★ LINH THÚ — CHỌN VÀ NUÔI LỚN";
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

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen outer = new Pen(Color.FromArgb(215, _state.GetActiveLook().PrimaryColor), 2f))
                e.Graphics.DrawRectangle(outer, 1, 1, Width - 3, Height - 3);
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
