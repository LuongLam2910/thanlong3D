using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DesktopDragon3D
{
    // =========================================================================
    // CLEAN 3D CLOUD NEST (MERGED UNIFIED SCORE & "CHỈ CÓ TỔ" SCORE-HIDE TOGGLE)
    // =========================================================================
    internal sealed class CloudNestForm : Form
    {
        private const int BaseW = 306;
        private const int BaseH = 244;

        private readonly DragonStateData _state;
        private readonly Bitmap _cloudBitmap;
        private LayeredCanvas _canvas;
        private const float RedrawEvery = 1f / 32f;     // the cloud bobs slowly; more frames would not be visible
        private float _sinceDraw = 1f;
        private bool _drawnHover;
        private bool _hiddenShown;
        private PremulTextureBuffer _cloudTexture;      // the cloud at its size on screen
        private PremulTextureBuffer _plaque;            // score plaque, redrawn when its text changes
        private string _plaqueKey = "";
        private int _winW;
        private int _winH;
        private float _appliedScale = -1f;
        private bool _appliedClickThrough = false;

        private bool _isHovered = false;
        private bool _mouseDown = false;
        private bool _isDragging = false;
        private Point _dragStartScreen;
        private Point _dragStartWin;

        private RectangleF _rectShopBtn;
        private RectangleF _rectMascotBtn;
        private RectangleF _rectArenaBtn;
        private RectangleF _rectHideNestBtn;
        private RectangleF _rectToggleScoreBtn;

        private double _animTime = 0.0;
        private float _energyPulse = 0.0f;
        private float _plusOneTimer = 0.0f;

        private readonly bool[] _keyHeld = new bool[256];
        private readonly InputAntiCheatGuard _antiCheat = new InputAntiCheatGuard();
        private bool _rawInputRegistered = false;
        private bool _prevLeftDown = false;
        private bool _prevRightDown = false;
        private DateTime _lastClickRecordUtc = DateTime.MinValue;

        public event Action StateChanged;
        public event Action<bool> OpenShopRequested; // bool compact
        public event Action OpenMascotRequested;
        public event Action OpenArenaRequested;
        public event Action ToggleQuickMenuRequested;
        public event Action<bool, Point> GlobalInputDetected;

        public CloudNestForm(DragonStateData state, Bitmap cloudBmp)
        {
            _state = state;
            _cloudBitmap = cloudBmp;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;

            RebuildCanvasForScale(false);
            PositionNestAtCornerIfUnset();

            MouseEnter += delegate { _isHovered = true; };
            MouseLeave += delegate { _isHovered = false; };
            MouseDown += OnNestMouseDown;
            MouseMove += OnNestMouseMove;
            MouseUp += OnNestMouseUp;
            MouseWheel += OnNestMouseWheel;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                            | NativeMethods.WS_EX_TOPMOST
                            | NativeMethods.WS_EX_TOOLWINDOW
                            | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RegisterGlobalRawInput();
        }

        private void RegisterGlobalRawInput()
        {
            try
            {
                NativeMethods.RAWINPUTDEVICE[] devs = new NativeMethods.RAWINPUTDEVICE[2];
                devs[0].usUsagePage = 0x01;
                devs[0].usUsage = 0x02;
                devs[0].dwFlags = NativeMethods.RIDEV_INPUTSINK;
                devs[0].hwndTarget = Handle;

                devs[1].usUsagePage = 0x01;
                devs[1].usUsage = 0x06;
                devs[1].dwFlags = NativeMethods.RIDEV_INPUTSINK;
                devs[1].hwndTarget = Handle;

                _rawInputRegistered = NativeMethods.RegisterRawInputDevices(
                    devs, 2, (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTDEVICE)));
            }
            catch { _rawInputRegistered = false; }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                m.Result = new IntPtr(NativeMethods.MA_NOACTIVATE);
                return;
            }
            if (m.Msg == NativeMethods.WM_INPUT)
            {
                ProcessRawInput(m.LParam);
            }
            base.WndProc(ref m);
        }

        private void ProcessRawInput(IntPtr hRawInput)
        {
            uint dwSize = 0;
            uint headerSize = (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTHEADER));
            NativeMethods.GetRawInputData(hRawInput, NativeMethods.RID_INPUT, IntPtr.Zero, ref dwSize, headerSize);
            if (dwSize == 0 || dwSize > 1024) return;

            IntPtr buffer = Marshal.AllocHGlobal((int)dwSize);
            try
            {
                if (NativeMethods.GetRawInputData(hRawInput, NativeMethods.RID_INPUT, buffer, ref dwSize, headerSize) != dwSize)
                    return;

                NativeMethods.RAWINPUTHEADER hdr = (NativeMethods.RAWINPUTHEADER)Marshal.PtrToStructure(
                    buffer, typeof(NativeMethods.RAWINPUTHEADER));

                if (hdr.dwType == NativeMethods.RIM_TYPEMOUSE)
                {
                    ushort buttonFlags = (ushort)Marshal.ReadInt16(buffer, (int)headerSize + 4);
                    if ((buttonFlags & (NativeMethods.RI_MOUSE_LEFT_BUTTON_DOWN
                                      | NativeMethods.RI_MOUSE_RIGHT_BUTTON_DOWN
                                      | NativeMethods.RI_MOUSE_MIDDLE_BUTTON_DOWN)) != 0)
                    {
                        RecordMouseClick();
                    }
                }
                else if (hdr.dwType == NativeMethods.RIM_TYPEKEYBOARD)
                {
                    ushort flags = (ushort)Marshal.ReadInt16(buffer, (int)headerSize + 2);
                    ushort vkey = (ushort)Marshal.ReadInt16(buffer, (int)headerSize + 6);
                    int idx = vkey & 0xFF;
                    bool isBreak = (flags & NativeMethods.RI_KEY_BREAK) != 0;
                    if (!isBreak)
                    {
                        if (!_keyHeld[idx])
                        {
                            _keyHeld[idx] = true;
                            if (_antiCheat.AllowKeyDown(idx))
                                RecordKeyPress();
                        }
                    }
                    else
                    {
                        _keyHeld[idx] = false;
                        _antiCheat.NotifyKeyUp(idx);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private void RecordMouseClick()
        {
            DateTime now = DateTime.UtcNow;
            if ((now - _lastClickRecordUtc).TotalMilliseconds < 25) return;
            if (!_antiCheat.AllowMouseClick()) return;
            _lastClickRecordUtc = now;

            _state.EnsureTodayDate();
            _state.TotalClicks++;
            _state.TodayClicks++;
            _state.AddMascotExp();
            _energyPulse = 1.0f;
            _plusOneTimer = 0.65f;

            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);
            if (GlobalInputDetected != null) GlobalInputDetected(true, new Point(pt.X, pt.Y));
        }

        private void RecordKeyPress()
        {
            _state.EnsureTodayDate();
            _state.TotalKeys++;
            _state.TodayKeys++;
            _state.AddMascotExp();
            _energyPulse = 1.0f;
            _plusOneTimer = 0.65f;

            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);
            if (GlobalInputDetected != null) GlobalInputDetected(false, new Point(pt.X, pt.Y));
        }

        public void PollFallbackMouseButtons()
        {
            bool leftDown = (NativeMethods.GetAsyncKeyState(0x01) & 0x8000) != 0;
            bool rightDown = (NativeMethods.GetAsyncKeyState(0x02) & 0x8000) != 0;
            if ((leftDown && !_prevLeftDown) || (rightDown && !_prevRightDown))
            {
                DateTime now = DateTime.UtcNow;
                if (!_rawInputRegistered || (now - _lastClickRecordUtc).TotalMilliseconds > 70)
                    RecordMouseClick();
            }
            _prevLeftDown = leftDown;
            _prevRightDown = rightDown;
        }

        public void RebuildCanvasForScale(bool keepBottomRightAnchor)
        {
            float sc = _state.NestScale;
            if (Math.Abs(sc - _appliedScale) < 0.005f && _canvas != null) return;

            int oldW = _winW;
            int oldH = _winH;
            _winW = Math.Max(120, (int)Math.Round(BaseW * sc));
            _winH = Math.Max(96, (int)Math.Round(BaseH * sc));
            _appliedScale = sc;

            if (_canvas != null) _canvas.Dispose();
            _canvas = new LayeredCanvas(_winW, _winH);
            _cloudTexture = null;
            _plaqueKey = "";
            _sinceDraw = RedrawEvery;
            Size = new Size(_winW, _winH);

            if (keepBottomRightAnchor && _state.NestX != int.MinValue && oldW > 0)
            {
                _state.NestX += (oldW - _winW);
                _state.NestY += (oldH - _winH);
                Location = new Point(_state.NestX, _state.NestY);
            }
        }

        public void PositionNestAtCornerIfUnset()
        {
            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();
            if (_state.NestX == int.MinValue || _state.NestY == int.MinValue)
            {
                _state.NestX = wa.Right - _winW - 58;
                _state.NestY = wa.Bottom - _winH - 8;
            }
            else
            {
                Rectangle test = new Rectangle(_state.NestX + 20, _state.NestY + 20, 60, 60);
                bool onAny = false;
                foreach (Screen scr in Screen.AllScreens)
                {
                    if (scr.Bounds.IntersectsWith(test)) { onAny = true; break; }
                }
                if (!onAny)
                {
                    _state.NestX = wa.Right - _winW - 58;
                    _state.NestY = wa.Bottom - _winH - 8;
                }
            }
            Location = new Point(_state.NestX, _state.NestY);
        }

        public void ResetToDefaultCorner()
        {
            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();
            _state.NestX = wa.Right - _winW - 58;
            _state.NestY = wa.Bottom - _winH - 8;
            _state.NestHidden = false;
            Location = new Point(_state.NestX, _state.NestY);
            _state.Save();
            if (StateChanged != null) StateChanged();
        }

        public PointF GetPerchScreenPoint()
        {
            float sc = _state.NestScale;
            float bob = (float)Math.Sin(_animTime * 2.0) * 3.8f * sc;
            float cloudTopOffset = _state.ShowHudAlways ? 66f : 86f;
            return new PointF(_state.NestX + _winW * 0.50f, _state.NestY + cloudTopOffset * sc + bob);
        }

        private void OnNestMouseWheel(object sender, MouseEventArgs e)
        {
            if (_state.NestHidden) return;
            float delta = (e.Delta > 0) ? 0.08f : -0.08f;
            _state.NestScale = Math.Max(0.40f, Math.Min(1.65f, _state.NestScale + delta));
            RebuildCanvasForScale(true);
            _state.Save();
            if (StateChanged != null) StateChanged();
        }

        private void OnNestMouseDown(object sender, MouseEventArgs e)
        {
            if (_state.NestHidden) return;
            if (e.Button == MouseButtons.Right)
            {
                if (ToggleQuickMenuRequested != null) ToggleQuickMenuRequested();
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                _mouseDown = true;
                _isDragging = false;
                NativeMethods.POINT pt;
                NativeMethods.GetCursorPos(out pt);
                _dragStartScreen = new Point(pt.X, pt.Y);
                _dragStartWin = new Point(_state.NestX, _state.NestY);
            }
        }

        private void OnNestMouseMove(object sender, MouseEventArgs e)
        {
            if (!_mouseDown) return;
            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);
            int dx = pt.X - _dragStartScreen.X;
            int dy = pt.Y - _dragStartScreen.Y;
            if (!_isDragging && (Math.Abs(dx) > 6 || Math.Abs(dy) > 6))
                _isDragging = true;

            if (_isDragging)
            {
                _state.NestX = _dragStartWin.X + dx;
                _state.NestY = _dragStartWin.Y + dy;
                Location = new Point(_state.NestX, _state.NestY);
            }
        }

        private void OnNestMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _mouseDown)
            {
                bool wasDrag = _isDragging;
                _mouseDown = false;
                _isDragging = false;

                if (wasDrag)
                {
                    _state.Save();
                    return;
                }

                PointF localPt = new PointF(e.X, e.Y);
                if (_rectMascotBtn.Contains(localPt))
                {
                    if (OpenMascotRequested != null) OpenMascotRequested();
                    return;
                }
                if (_rectArenaBtn.Contains(localPt))
                {
                    if (OpenArenaRequested != null) OpenArenaRequested();
                    return;
                }
                if (_rectHideNestBtn.Contains(localPt))
                {
                    _state.NestHidden = true;
                    _state.Save();
                    if (StateChanged != null) StateChanged();
                    return;
                }
                if (_rectToggleScoreBtn.Contains(localPt))
                {
                    _state.ShowHudAlways = !_state.ShowHudAlways;
                    _state.Save();
                    if (StateChanged != null) StateChanged();
                    return;
                }
                if (_rectShopBtn.Contains(localPt))
                {
                    if (OpenShopRequested != null) OpenShopRequested(_state.ShopCompactMode);
                    return;
                }

                // Clicking the 3D Cloud toggles Follow Mouse <-> Sleep at Nest!
                _state.FollowMouseMode = !_state.FollowMouseMode;
                _state.Save();
                if (StateChanged != null) StateChanged();
            }
        }

        public void UpdateAndRender(float dt, bool dragonSleepingAtNest)
        {
            _animTime += dt;
            if (_energyPulse > 0f) _energyPulse = Math.Max(0f, _energyPulse - dt * 2.8f);
            if (_plusOneTimer > 0f) _plusOneTimer = Math.Max(0f, _plusOneTimer - dt);

            RebuildCanvasForScale(true);

            if (_state.NestHidden)
            {
                if (!_appliedClickThrough && IsHandleCreated)
                {
                    NativeMethods.SetClickThrough(Handle, true);
                    _appliedClickThrough = true;
                }
                if (!_hiddenShown) _canvas.Push(Handle, _state.NestX, _state.NestY, 0);
                _hiddenShown = true;
                _sinceDraw = RedrawEvery;
                return;
            }
            else if (_appliedClickThrough && IsHandleCreated)
            {
                NativeMethods.SetClickThrough(Handle, false);
                _appliedClickThrough = false;
            }

            _sinceDraw += dt;
            if (_sinceDraw < RedrawEvery && _drawnHover == _isHovered && !_isDragging) return;
            _sinceDraw = 0f;
            _drawnHover = _isHovered;
            _hiddenShown = false;

            float sc = _state.NestScale;
            RealmInfo realm = _state.GetActiveLook();
            float prog = _state.GetActiveProgress01();
            float bobY = (float)Math.Sin(_animTime * 2.0) * 3.8f;

            using (Graphics g = _canvas.BeginFrame())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

                g.ScaleTransform(sc, sc);

                float cloudW = 248f;
                float cloudH = cloudW * ((float)_cloudBitmap.Height / (float)_cloudBitmap.Width);
                float cloudX = (BaseW - cloudW) * 0.5f;
                float cloudY = (_state.ShowHudAlways ? 14f : 34f) + bobY;

                // Soft mystical glow behind Cloud Nest
                int glowAlpha = Math.Min(175, (int)(42 + (_isHovered ? 38 : 0) + _energyPulse * 55 + (dragonSleepingAtNest ? 24 : 0)));
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(new RectangleF(cloudX + 14f, cloudY + 10f, cloudW - 28f, cloudH - 20f));
                    using (PathGradientBrush pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = Color.FromArgb(glowAlpha, realm.GlowColor);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, realm.GlowColor) };
                        g.FillPath(pgb, gp);
                    }
                }

                if (_cloudTexture == null)
                {
                    using (Bitmap fit = ScaledSpriteCache.ResizeHq(_cloudBitmap, Math.Max(2, (int)Math.Round(cloudW * sc)), Math.Max(2, (int)Math.Round(cloudH * sc))))
                        _cloudTexture = new PremulTextureBuffer(fit);
                }
                using (Matrix place = new Matrix(1f, 0f, 0f, 1f, cloudX * sc, cloudY * sc))
                    _canvas.DrawSprite(_cloudTexture, place, 0f, 0f);
                _canvas.Finish(g);

                // Hover mini-pills at top of cloud: [★ Linh Thú] [⚔ PK • Chat] ... [Ẩn/Hiện Điểm] [✕ Ẩn ổ]
                if (_isHovered)
                {
                    RectangleF mascotBase = new RectangleF(8f, 5f, 64f, 19f);
                    _rectMascotBtn = new RectangleF(mascotBase.X * sc, mascotBase.Y * sc, mascotBase.Width * sc, mascotBase.Height * sc);
                    DrawMiniPill(g, mascotBase, "★ Linh Thú", Color.FromArgb(228, 118, 72, 16), Color.FromArgb(245, 255, 218, 95));

                    RectangleF arenaBase = new RectangleF(76f, 5f, 66f, 19f);
                    _rectArenaBtn = new RectangleF(arenaBase.X * sc, arenaBase.Y * sc, arenaBase.Width * sc, arenaBase.Height * sc);
                    DrawMiniPill(g, arenaBase, "⚔ PK • Chat", Color.FromArgb(228, 132, 34, 42), Color.FromArgb(245, 255, 165, 135));

                    RectangleF scoreToggleBase = new RectangleF(BaseW - 122f, 5f, 62f, 19f);
                    _rectToggleScoreBtn = new RectangleF(scoreToggleBase.X * sc, scoreToggleBase.Y * sc, scoreToggleBase.Width * sc, scoreToggleBase.Height * sc);
                    DrawMiniPill(g, scoreToggleBase, _state.ShowHudAlways ? "Ẩn điểm" : "Hiện điểm", Color.FromArgb(215, 36, 30, 52), Color.FromArgb(210, 255, 215, 110));

                    RectangleF hideBase = new RectangleF(BaseW - 56f, 5f, 48f, 19f);
                    _rectHideNestBtn = new RectangleF(hideBase.X * sc, hideBase.Y * sc, hideBase.Width * sc, hideBase.Height * sc);
                    DrawMiniPill(g, hideBase, "✕ Ẩn ổ", Color.FromArgb(215, 54, 24, 34), Color.FromArgb(210, 255, 130, 120));
                }
                else
                {
                    _rectMascotBtn = RectangleF.Empty;
                    _rectArenaBtn = RectangleF.Empty;
                    _rectToggleScoreBtn = RectangleF.Empty;
                    _rectHideNestBtn = RectangleF.Empty;
                }

                // Subtle "+1" golden spirit spark when user types/clicks (only if score HUD is visible)
                if (_state.ShowHudAlways && _plusOneTimer > 0f)
                {
                    float t = _plusOneTimer / 0.65f;
                    int aTxt = (int)(230 * Math.Min(1f, t * 1.4f));
                    float fy = cloudY + 4f - (1.0f - t) * 18f;
                    using (Font fPop = new Font("Segoe UI", 8.2f, FontStyle.Bold))
                    using (SolidBrush bGold = new SolidBrush(Color.FromArgb(aTxt, 255, 238, 130)))
                    {
                        StringFormat sf = new StringFormat();
                        sf.Alignment = StringAlignment.Center;
                        g.DrawString("+1", fPop, bGold, BaseW * 0.5f, fy, sf);
                    }
                }

                // COMPACT SCORE PLAQUE BELOW CLOUD (Hidden completely when ShowHudAlways == false -> "Chỉ có tổ"!)
                if (_state.ShowHudAlways)
                {
                    int pulse = (int)(_energyPulse * 3f);
                    string key = _state.GetActiveTitle() + "|" + _isHovered + "|" + pulse + "|" + _state.FollowMouseMode + "|" + prog + "|"
                        + _state.TotalExp + "|" + _state.AvailablePoints + "|" + realm.PrimaryColor.ToArgb() + "|" + realm.GlowColor.ToArgb();
                    if (key != _plaqueKey || _plaque == null || _plaque.Width != _winW || _plaque.Height != _winH)
                    {
                        _plaqueKey = key;
                        using (Bitmap picture = new Bitmap(_winW, _winH, PixelFormat.Format32bppPArgb))
                        {
                            using (Graphics pg = Graphics.FromImage(picture))
                            {
                                pg.SmoothingMode = SmoothingMode.AntiAlias;
                                pg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                                pg.ScaleTransform(sc, sc);
                                DrawPlaque(pg, sc, realm, prog, pulse / 3f);
                            }
                            _plaque = new PremulTextureBuffer(picture);
                        }
                    }
                    PremulTextureBuffer plaque = _plaque;
                    Rectangle whole = new Rectangle(0, 0, _winW, _winH);
                    _canvas.Add(0, _winH, delegate(int from, int to) { _canvas.BlendRows(plaque.Pixels, whole, from, to, false); });
                }
                else
                {
                    _rectShopBtn = RectangleF.Empty;
                }
            }

            _canvas.Push(Handle, _state.NestX, _state.NestY, 255);
        }

        // Title, buttons, EXP bar and totals below the cloud.
        private void DrawPlaque(Graphics g, float sc, RealmInfo realm, float prog, float pulse)
        {
            float cardW = 276f;
            float cardH = 56f;
            float cardX = (BaseW - cardW) * 0.5f;
            float cardY = BaseH - cardH - 5f;

            using (GraphicsPath cardPath = UiDraw.RoundRect(cardX, cardY, cardW, cardH, 11f))
            {
                using (LinearGradientBrush bgBr = new LinearGradientBrush(
                    new RectangleF(cardX, cardY, cardW, cardH),
                    Color.FromArgb(_isHovered ? 236 : 204, 22, 17, 30),
                    Color.FromArgb(_isHovered ? 245 : 216, 13, 10, 19),
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(bgBr, cardPath);
                }
                int bAlpha = Math.Min(255, (int)(135 + (_isHovered ? 80 : 0) + pulse * 35));
                using (Pen bPen = new Pen(Color.FromArgb(bAlpha, realm.PrimaryColor), 1.3f))
                {
                    g.DrawPath(bPen, cardPath);
                }
            }

            // Line 1: Lv.X • Realm + [Cửa Hàng] + [Theo chuột / Ngủ ở tổ]
            using (Font fTitle = new Font("Segoe UI", 7.8f, FontStyle.Bold))
            using (SolidBrush bRealm = new SolidBrush(realm.PrimaryColor))
            {
                g.DrawString(_state.GetActiveTitle(), fTitle, bRealm, cardX + 9f, cardY + 5f);
            }

            RectangleF shopBase = new RectangleF(cardX + cardW - 135f, cardY + 4f, 60f, 17f);
            _rectShopBtn = new RectangleF(shopBase.X * sc, shopBase.Y * sc, shopBase.Width * sc, shopBase.Height * sc);
            DrawMiniPill(g, shopBase, "Cửa Hàng", Color.FromArgb(220, 102, 64, 18), Color.FromArgb(240, 255, 210, 90));

            string modeStr = _state.FollowMouseMode ? "Theo chuột" : "Ngủ ở tổ";
            Color mBg = _state.FollowMouseMode ? Color.FromArgb(210, 26, 92, 66) : Color.FromArgb(210, 74, 52, 110);
            Color mBd = _state.FollowMouseMode ? Color.FromArgb(235, 90, 240, 170) : Color.FromArgb(235, 195, 155, 255);
            DrawMiniPill(g, new RectangleF(cardX + cardW - 71f, cardY + 4f, 63f, 17f), modeStr, mBg, mBd);

            // Line 2: Sleek EXP Bar
            float barX = cardX + 9f;
            float barY = cardY + 25f;
            float barW = cardW - 18f;
            float barH = 7.5f;
            using (GraphicsPath tPath = UiDraw.RoundRect(barX, barY, barW, barH, 3.5f))
            using (SolidBrush tBr = new SolidBrush(Color.FromArgb(175, 42, 36, 56)))
            {
                g.FillPath(tBr, tPath);
            }
            float fillW = Math.Max(7f, barW * Math.Max(0.02f, prog));
            using (GraphicsPath fPath = UiDraw.RoundRect(barX, barY, fillW, barH, 3.5f))
            using (LinearGradientBrush fBr = new LinearGradientBrush(
                new RectangleF(barX, barY, fillW + 1f, barH), realm.PrimaryColor, realm.GlowColor, LinearGradientMode.Horizontal))
            {
                g.FillPath(fBr, fPath);
            }

            // Line 3: MERGED UNIFIED TOTAL ("Tổng tích lũy: X lượt") & Spendable Points with crisp Vector Gem Icon!
            string totalMerged = string.Format("Tổng tích lũy: {0:N0} lượt", _state.TotalExp);
            string ptsStr = string.Format("{0:N0} điểm", _state.AvailablePoints);
            using (Font fSub = new Font("Segoe UI", 7.3f, FontStyle.Regular))
            using (Font fPts = new Font("Segoe UI", 7.5f, FontStyle.Bold))
            using (SolidBrush bSub = new SolidBrush(Color.FromArgb(228, 224, 220, 238)))
            using (SolidBrush bPts = new SolidBrush(Color.FromArgb(250, 255, 220, 105)))
            {
                g.DrawString(totalMerged, fSub, bSub, cardX + 9f, cardY + 36f);
                SizeF psz = g.MeasureString(ptsStr, fPts);
                float pxRight = cardX + cardW - 8f;
                g.DrawString(ptsStr, fPts, bPts, pxRight - psz.Width, cardY + 35.5f);
                UiDraw.DrawGemIcon(g, pxRight - psz.Width - 7f, cardY + 42.5f, 4.8f, Color.FromArgb(95, 240, 200));
            }
        }

        private static void DrawMiniPill(Graphics g, RectangleF rc, string text, Color bg, Color border)
        {
            using (GraphicsPath p = UiDraw.RoundRect(rc.X, rc.Y, rc.Width, rc.Height, 6.5f))
            using (SolidBrush b = new SolidBrush(bg))
            using (Pen pen = new Pen(border, 1f))
            using (Font f = new Font("Segoe UI", 6.8f, FontStyle.Bold))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(250, 255, 248, 230)))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
                StringFormat sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(text, f, tb, rc, sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _canvas != null) _canvas.Dispose();
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // FLOATING CORNER / SCREEN-EDGE ROYAL DRAGON MENU MEDALLION (1-CLICK MENU!)
    // =========================================================================
    internal sealed class EdgeMenuOrbForm : Form
    {
        private const int OrbSize = 46;
        private readonly DragonStateData _state;
        private Bitmap _iconBmp;
        private readonly LayeredCanvas _canvas;
        private string _drawnKey = "";
        private Bitmap _drawnIcon;

        private bool _hovered = false;
        private bool _mouseDown = false;
        private bool _dragging = false;
        private Point _dragStartScreen;
        private Point _dragStartWin;
        private double _animTime = 0.0;

        public event Action OrbClicked;

        public EdgeMenuOrbForm(DragonStateData state, Bitmap headBmp)
        {
            _state = state;
            _iconBmp = headBmp;
            _canvas = new LayeredCanvas(OrbSize, OrbSize);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = new Size(OrbSize, OrbSize);
            Cursor = Cursors.Hand;

            PositionOrbIfUnset();

            MouseEnter += delegate { _hovered = true; };
            MouseLeave += delegate { _hovered = false; };
            MouseDown += OnOrbMouseDown;
            MouseMove += OnOrbMouseMove;
            MouseUp += OnOrbMouseUp;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                            | NativeMethods.WS_EX_TOPMOST
                            | NativeMethods.WS_EX_TOOLWINDOW
                            | NativeMethods.WS_EX_NOACTIVATE;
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

        public void SetIcon(Bitmap bmp)
        {
            _iconBmp = bmp;
        }

        public void PositionOrbIfUnset()
        {
            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();
            if (_state.OrbX == int.MinValue || _state.OrbY == int.MinValue)
            {
                _state.OrbX = wa.Right - OrbSize - 6;
                _state.OrbY = wa.Bottom - 210;
            }
            else
            {
                Rectangle test = new Rectangle(_state.OrbX, _state.OrbY, OrbSize, OrbSize);
                bool ok = false;
                foreach (Screen scr in Screen.AllScreens)
                {
                    if (scr.Bounds.IntersectsWith(test)) { ok = true; break; }
                }
                if (!ok)
                {
                    _state.OrbX = wa.Right - OrbSize - 6;
                    _state.OrbY = wa.Bottom - 210;
                }
            }
            Location = new Point(_state.OrbX, _state.OrbY);
        }

        public void ResetToCorner()
        {
            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();
            _state.OrbX = wa.Right - OrbSize - 6;
            _state.OrbY = wa.Bottom - 210;
            Location = new Point(_state.OrbX, _state.OrbY);
            _state.Save();
        }

        private void OnOrbMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right)
            {
                _mouseDown = true;
                _dragging = false;
                NativeMethods.POINT pt;
                NativeMethods.GetCursorPos(out pt);
                _dragStartScreen = new Point(pt.X, pt.Y);
                _dragStartWin = new Point(_state.OrbX, _state.OrbY);
            }
        }

        private void OnOrbMouseMove(object sender, MouseEventArgs e)
        {
            if (!_mouseDown) return;
            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);
            int dx = pt.X - _dragStartScreen.X;
            int dy = pt.Y - _dragStartScreen.Y;
            if (!_dragging && (Math.Abs(dx) > 5 || Math.Abs(dy) > 5))
                _dragging = true;

            if (_dragging)
            {
                _state.OrbX = _dragStartWin.X + dx;
                _state.OrbY = _dragStartWin.Y + dy;
                Location = new Point(_state.OrbX, _state.OrbY);
            }
        }

        private void OnOrbMouseUp(object sender, MouseEventArgs e)
        {
            if (_mouseDown)
            {
                bool wasDrag = _dragging;
                _mouseDown = false;
                _dragging = false;
                if (wasDrag)
                {
                    _state.Save();
                }
                else
                {
                    if (OrbClicked != null) OrbClicked();
                }
            }
        }

        public void UpdateAndRender(float dt, bool menuOpen)
        {
            _animTime += dt;
            RealmInfo realm = _state.GetActiveLook();

            // Nothing on the medallion moves by itself, so it is only drawn when something changed.
            string key = _hovered + "|" + menuOpen + "|" + realm.PrimaryColor.ToArgb() + "|" + _state.OrbX + "|" + _state.OrbY;
            if (key == _drawnKey && _iconBmp == _drawnIcon) return;
            _drawnKey = key;
            _drawnIcon = _iconBmp;

            using (Graphics g = _canvas.BeginFrame())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                float cx = OrbSize * 0.5f;
                float cy = OrbSize * 0.5f;
                float r = 19f;

                // Outer golden glow on hover or when menu is open
                if (_hovered || menuOpen)
                {
                    using (SolidBrush bGlow = new SolidBrush(Color.FromArgb(95, realm.PrimaryColor)))
                    {
                        g.FillEllipse(bGlow, cx - r - 3.5f, cy - r - 3.5f, (r + 3.5f) * 2f, (r + 3.5f) * 2f);
                    }
                }

                // Royal dark-obsidian medallion disc
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    new RectangleF(0, 0, OrbSize, OrbSize),
                    Color.FromArgb(245, 34, 26, 48),
                    Color.FromArgb(245, 16, 12, 24),
                    LinearGradientMode.ForwardDiagonal))
                {
                    g.FillEllipse(bg, cx - r, cy - r, r * 2f, r * 2f);
                }

                // Rotating golden rune ring + border
                using (Pen pRim = new Pen(Color.FromArgb(235, 255, 212, 85), _hovered || menuOpen ? 2.0f : 1.5f))
                {
                    g.DrawEllipse(pRim, cx - r, cy - r, r * 2f, r * 2f);
                }

                // 3D Dragon Crest inside the medallion
                MascotRoomForm.DrawFitted(g, _iconBmp, new RectangleF(cx - 14f, cy - 15f, 28f, 28f));

                // Tiny "MENU" badge at bottom rim
                RectangleF tagRc = new RectangleF(cx - 16f, OrbSize - 13f, 32f, 11f);
                using (GraphicsPath tp = UiDraw.RoundRect(tagRc.X, tagRc.Y, tagRc.Width, tagRc.Height, 4f))
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(235, 120, 78, 18)))
                using (Pen tpen = new Pen(Color.FromArgb(235, 255, 220, 95), 0.9f))
                using (Font tf = new Font("Segoe UI", 5.8f, FontStyle.Bold))
                using (SolidBrush ttxt = new SolidBrush(Color.White))
                {
                    g.FillPath(tb, tp);
                    g.DrawPath(tpen, tp);
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString("MENU", tf, ttxt, tagRc, sf);
                }
            }

            byte op = (byte)((_hovered || menuOpen) ? 255 : 195);
            if (!_canvas.Push(Handle, _state.OrbX, _state.OrbY, op)) _drawnKey = "";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _canvas != null) _canvas.Dispose();
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // CUSTOM GLASS & GOLD FLOATING SIDE QUICK MENU (POPS NEXT TO EDGE MEDALLION!)
    // =========================================================================
    internal sealed class QuickMenuPopupForm : Form
    {
        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "DesktopDragonFollower";

        private readonly DragonStateData _state;

        private Label _lblTitle;
        private Label _lblUnifiedStats;
        private GoldenSliderControl _sldDragon;
        private Label _lblDragonPct;
        private GoldenSliderControl _sldNest;
        private Label _lblNestPct;

        private Button _btnMascot;
        private Button _btnMode;
        private Button _btnNestVis;
        private Button _btnScoreVis;
        private Button _btnMidFire;
        private Button _btnPetDragon;
        private Button _btnPetPikachu;
        private Button _btnPetBoth;
        private Button _btnPikachuActions;
        private Button _btnMultiplayer;
        private Button _btnShopCompact;
        private Button _btnShopFull;
        private Button _btnStartup;
        private Button _btnUpdate;
        private Button _btnFps;

        private bool _syncing = false;

        public event Action SettingsChanged;
        public event Action<bool> OpenShopRequested;
        public event Action OpenMultiplayerRequested;
        public event Action OpenPikachuPanelRequested;
        public event Action OpenMascotRoomRequested;
        public event Action ResetPositionsRequested;
        public event Action UpdateRequested;
        public event Action ExitRequested;

        public QuickMenuPopupForm(DragonStateData state)
        {
            _state = state;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = new Size(304, 690);
            BackColor = Color.FromArgb(20, 16, 28);
            ForeColor = Color.FromArgb(242, 238, 248);
            Font = new Font("Segoe UI", 8.8f, FontStyle.Regular);
            DoubleBuffered = true;

            BuildPopupControls();
            Deactivate += delegate { Hide(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RealmInfo realm = _state.GetActiveLook();

            using (Pen outer = new Pen(Color.FromArgb(220, realm.PrimaryColor), 2f))
            using (Pen inner = new Pen(Color.FromArgb(70, 255, 235, 160), 1f))
            {
                g.DrawRectangle(outer, 1, 1, Width - 3, Height - 3);
                g.DrawRectangle(inner, 4, 4, Width - 9, Height - 9);
            }

            // Draw gem icon beside unified stats
            UiDraw.DrawGemIcon(g, 20f, 48f, 5.5f, Color.FromArgb(95, 245, 195));
        }

        private void BuildPopupControls()
        {
            _lblTitle = new Label();
            _lblTitle.Location = new Point(14, 10);
            _lblTitle.Size = new Size(245, 22);
            _lblTitle.Font = new Font("Segoe UI", 10.2f, FontStyle.Bold);
            _lblTitle.ForeColor = Color.FromArgb(255, 215, 85);
            Controls.Add(_lblTitle);

            Button btnClose = MakeMenuBtn("✕", new Point(266, 8), new Size(28, 24), Color.FromArgb(48, 28, 38));
            btnClose.Click += delegate { Hide(); };
            Controls.Add(btnClose);

            _lblUnifiedStats = new Label();
            _lblUnifiedStats.Location = new Point(30, 38);
            _lblUnifiedStats.Size = new Size(262, 20);
            _lblUnifiedStats.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            _lblUnifiedStats.ForeColor = Color.FromArgb(230, 225, 242);
            Controls.Add(_lblUnifiedStats);

            // Sliders Section
            Label lDrag = new Label();
            lDrag.Text = "Cỡ Linh Vật:";
            lDrag.Location = new Point(14, 69);
            lDrag.Size = new Size(88, 20);
            Controls.Add(lDrag);

            _sldDragon = new GoldenSliderControl();
            _sldDragon.Minimum = 35;
            _sldDragon.Maximum = 200;
            _sldDragon.Location = new Point(102, 66);
            _sldDragon.Size = new Size(146, 24);
            _sldDragon.ValueChanged += delegate
            {
                if (_syncing) return;
                _state.UserDragonScale = _sldDragon.Value / 100f;
                _lblDragonPct.Text = _sldDragon.Value + "%";
                _state.Save();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_sldDragon);

            _lblDragonPct = new Label();
            _lblDragonPct.Location = new Point(250, 69);
            _lblDragonPct.Size = new Size(44, 20);
            _lblDragonPct.TextAlign = ContentAlignment.MiddleRight;
            _lblDragonPct.ForeColor = Color.FromArgb(255, 215, 90);
            _lblDragonPct.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            Controls.Add(_lblDragonPct);

            Label lNest = new Label();
            lNest.Text = "Kích cỡ Tổ:";
            lNest.Location = new Point(14, 99);
            lNest.Size = new Size(88, 20);
            Controls.Add(lNest);

            _sldNest = new GoldenSliderControl();
            _sldNest.Minimum = 40;
            _sldNest.Maximum = 165;
            _sldNest.Location = new Point(102, 96);
            _sldNest.Size = new Size(146, 24);
            _sldNest.ValueChanged += delegate
            {
                if (_syncing) return;
                _state.NestScale = _sldNest.Value / 100f;
                _lblNestPct.Text = _sldNest.Value + "%";
                _state.Save();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_sldNest);

            _lblNestPct = new Label();
            _lblNestPct.Location = new Point(250, 99);
            _lblNestPct.Size = new Size(44, 20);
            _lblNestPct.TextAlign = ContentAlignment.MiddleRight;
            _lblNestPct.ForeColor = Color.FromArgb(255, 215, 90);
            _lblNestPct.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            Controls.Add(_lblNestPct);

            _btnMascot = MakeMenuBtn("", new Point(14, 130), new Size(276, 34), Color.FromArgb(128, 84, 20));
            _btnMascot.Click += delegate
            {
                Hide();
                if (OpenMascotRoomRequested != null) OpenMascotRoomRequested();
            };
            Controls.Add(_btnMascot);

            // Who is on the desktop: the main mascot (dragon or phoenix), Pikachu, or both.
            _btnPetDragon = MakeMenuBtn("★ Rồng", new Point(14, 170), new Size(88, 32), Color.FromArgb(52, 42, 74));
            _btnPetDragon.Click += delegate
            {
                _state.DeployMainMascot(_state.ActiveMascot);
                _state.Save();
                RefreshMenuState();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_btnPetDragon);

            _btnPetPikachu = MakeMenuBtn("⚡ Pikachu", new Point(108, 170), new Size(88, 32), Color.FromArgb(132, 92, 18));
            _btnPetPikachu.Click += delegate
            {
                _state.PetMode = PetDisplayMode.PikachuOnly;
                _state.Save();
                RefreshMenuState();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_btnPetPikachu);

            _btnPetBoth = MakeMenuBtn("✦ Cả Hai", new Point(202, 170), new Size(88, 32), Color.FromArgb(32, 94, 72));
            _btnPetBoth.Click += delegate
            {
                _state.PetMode = PetDisplayMode.BothPets;
                _state.Save();
                RefreshMenuState();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_btnPetBoth);

            _btnPikachuActions = MakeMenuBtn("⚡ Bảng Hành Động Pikachu (Sét, Ketchup...)", new Point(14, 210), new Size(276, 34), Color.FromArgb(148, 98, 18));
            _btnPikachuActions.FlatAppearance.BorderColor = Color.FromArgb(245, 255, 224, 75);
            _btnPikachuActions.Click += delegate
            {
                Hide();
                if (OpenPikachuPanelRequested != null) OpenPikachuPanelRequested();
            };
            Controls.Add(_btnPikachuActions);

            // Toggle Buttons
            _btnMode = MakeMenuBtn("", new Point(14, 250), new Size(276, 34), Color.FromArgb(30, 88, 66));
            _btnMode.Click += delegate
            {
                _state.FollowMouseMode = !_state.FollowMouseMode;
                _state.Save();
                RefreshMenuState();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_btnMode);

            _btnNestVis = MakeMenuBtn("", new Point(14, 290), new Size(276, 34), Color.FromArgb(52, 42, 76));
            _btnNestVis.Click += delegate
            {
                _state.NestHidden = !_state.NestHidden;
                _state.Save();
                RefreshMenuState();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_btnNestVis);

            _btnScoreVis = MakeMenuBtn("", new Point(14, 330), new Size(276, 34), Color.FromArgb(42, 38, 64));
            _btnScoreVis.Click += delegate
            {
                _state.ShowHudAlways = !_state.ShowHudAlways;
                _state.Save();
                RefreshMenuState();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_btnScoreVis);

            _btnMidFire = MakeMenuBtn("", new Point(14, 370), new Size(276, 34), Color.FromArgb(110, 46, 22));
            _btnMidFire.Click += delegate
            {
                _state.MiddleDragFireEnabled = !_state.MiddleDragFireEnabled;
                _state.Save();
                RefreshMenuState();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_btnMidFire);

            _btnMultiplayer = MakeMenuBtn("⚔ Phòng Bạn Bè • PK & Chat Online", new Point(14, 410), new Size(276, 36), Color.FromArgb(146, 42, 48));
            _btnMultiplayer.FlatAppearance.BorderColor = Color.FromArgb(245, 255, 215, 85);
            _btnMultiplayer.Click += delegate
            {
                Hide();
                if (OpenMultiplayerRequested != null) OpenMultiplayerRequested();
            };
            Controls.Add(_btnMultiplayer);

            // Two Shop Open Modes: Compact Side Box vs Expanded Window!
            Label lShopHdr = new Label();
            lShopHdr.Text = "MỞ CỬA HÀNG ĐỔI ĐIỂM & XEM THỬ RỒNG 3D:";
            lShopHdr.Font = new Font("Segoe UI", 7.6f, FontStyle.Bold);
            lShopHdr.ForeColor = Color.FromArgb(190, 182, 212);
            lShopHdr.Location = new Point(14, 456);
            lShopHdr.Size = new Size(276, 16);
            Controls.Add(lShopHdr);

            _btnShopCompact = MakeMenuBtn("« Ô Nhỏ Bên Cạnh", new Point(14, 476), new Size(134, 38), Color.FromArgb(115, 76, 20));
            _btnShopCompact.Click += delegate
            {
                Hide();
                if (OpenShopRequested != null) OpenShopRequested(true);
            };
            Controls.Add(_btnShopCompact);

            _btnShopFull = MakeMenuBtn("» Mở To Đầy Đủ", new Point(156, 476), new Size(134, 38), Color.FromArgb(135, 88, 22));
            _btnShopFull.Click += delegate
            {
                Hide();
                if (OpenShopRequested != null) OpenShopRequested(false);
            };
            Controls.Add(_btnShopFull);

            // Bottom Utility Row
            _btnFps = MakeMenuBtn("", new Point(14, 524), new Size(276, 32), Color.FromArgb(24, 70, 96));
            _btnFps.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            _btnFps.Click += delegate
            {
                _state.TargetFpsMode = _state.TargetFpsMode == 0 ? 1 : 0;
                _state.Save();
                RefreshMenuState();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_btnFps);

            _btnStartup = MakeMenuBtn("", new Point(14, 564), new Size(276, 30), Color.FromArgb(34, 30, 48));
            _btnStartup.Font = new Font("Segoe UI", 8.0f, FontStyle.Regular);
            _btnStartup.Click += delegate
            {
                ToggleStartup();
                RefreshMenuState();
            };
            Controls.Add(_btnStartup);

            _btnUpdate = MakeMenuBtn("", new Point(14, 600), new Size(276, 30), Color.FromArgb(34, 30, 48));
            _btnUpdate.Font = new Font("Segoe UI", 8.0f, FontStyle.Regular);
            _btnUpdate.Click += delegate { if (UpdateRequested != null) UpdateRequested(); };
            Controls.Add(_btnUpdate);

            Button btnReset = MakeMenuBtn("Đặt Lại Vị Trí Góc", new Point(14, 638), new Size(156, 32), Color.FromArgb(40, 36, 56));
            btnReset.Font = new Font("Segoe UI", 8.0f, FontStyle.Regular);
            btnReset.Click += delegate
            {
                if (ResetPositionsRequested != null) ResetPositionsRequested();
            };
            Controls.Add(btnReset);

            Button btnExit = MakeMenuBtn("Thoát Ứng Dụng", new Point(176, 638), new Size(114, 32), Color.FromArgb(92, 28, 36));
            btnExit.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            btnExit.Click += delegate
            {
                Hide();
                if (ExitRequested != null) ExitRequested();
            };
            Controls.Add(btnExit);
        }

        private static Button MakeMenuBtn(string text, Point loc, Size sz, Color bg)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = loc;
            b.Size = sz;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(135, 255, 212, 95);
            b.BackColor = bg;
            b.ForeColor = Color.White;
            b.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            return b;
        }

        public void SetUpdateStatus(string text, bool hasUpdate)
        {
            _btnUpdate.Text = text;
            _btnUpdate.BackColor = hasUpdate ? Color.FromArgb(28, 110, 78) : Color.FromArgb(34, 30, 48);
        }

        public void ShowNearOrb(Rectangle orbBounds)
        {
            RefreshMenuState();
            Screen scr = Screen.FromRectangle(orbBounds);
            Rectangle wa = scr.WorkingArea;

            int x = orbBounds.Left - Width - 8;
            if (x < wa.Left + 6) x = orbBounds.Right + 8;
            if (x + Width > wa.Right - 6) x = wa.Right - Width - 6;

            int y = orbBounds.Top - Height / 2;
            if (y + Height > wa.Bottom - 6) y = wa.Bottom - Height - 6;
            if (y < wa.Top + 6) y = wa.Top + 6;

            Location = new Point(x, y);
            Show();
            Activate();
        }

        public void RefreshMenuState()
        {
            _syncing = true;
            bool phoenix = _state.ActiveMascot == MascotKind.Phoenix;
            _lblTitle.Text = (phoenix ? "" : "★ ") + _state.GetActiveTitle();
            _lblTitle.ForeColor = _state.GetActiveLook().PrimaryColor;

            _lblUnifiedStats.Text = string.Format("Tổng cày: {0:N0} lượt  •  {1:N0} điểm", _state.TotalExp, _state.AvailablePoints);

            int dPct = Math.Max(35, Math.Min(200, (int)Math.Round(_state.UserDragonScale * 100f)));
            int nPct = Math.Max(40, Math.Min(165, (int)Math.Round(_state.NestScale * 100f)));
            _sldDragon.Value = dPct;
            _lblDragonPct.Text = dPct + "%";
            _sldNest.Value = nPct;
            _lblNestPct.Text = nPct + "%";

            _btnMascot.Text = phoenix
                ? string.Format("Linh Thú: Phượng Hoàng {0}★ (Click để Đổi)", _state.GetPhoenixStar())
                : string.Format("Linh Thú: Thần Long {0}★ (Click để Đổi)", _state.GetDragonStar());

            _btnPetDragon.BackColor = (_state.PetMode == PetDisplayMode.DragonOnly) ? Color.FromArgb(148, 52, 34) : Color.FromArgb(42, 36, 58);
            _btnPetPikachu.BackColor = (_state.PetMode == PetDisplayMode.PikachuOnly) ? Color.FromArgb(178, 122, 16) : Color.FromArgb(42, 36, 58);
            _btnPetBoth.BackColor = (_state.PetMode == PetDisplayMode.BothPets) ? Color.FromArgb(28, 108, 78) : Color.FromArgb(42, 36, 58);

            string mainName = phoenix ? "Phượng" : "Rồng";
            _btnPetDragon.Text = (_state.PetMode == PetDisplayMode.DragonOnly) ? "✓ " + mainName : "★ " + mainName;
            _btnPetPikachu.Text = (_state.PetMode == PetDisplayMode.PikachuOnly) ? "✓ Pikachu" : "⚡ Pikachu";
            _btnPetBoth.Text = (_state.PetMode == PetDisplayMode.BothPets) ? "✓ Cả Hai" : "✦ Cả Hai";

            _btnMode.Text = _state.FollowMouseMode
                ? "✓ Chế độ: Đang Bay Theo Chuột"
                : "Chế độ: Đang Ngủ Nghỉ Tại Tổ";
            _btnMode.BackColor = _state.FollowMouseMode ? Color.FromArgb(28, 96, 70) : Color.FromArgb(72, 50, 110);

            _btnNestVis.Text = _state.NestHidden
                ? "Tổ Mây: Đang Ẩn (Click để Hiện Lại)"
                : "✓ Tổ Mây: Đang Hiện Trên Màn Hình";
            _btnNestVis.BackColor = _state.NestHidden ? Color.FromArgb(105, 62, 22) : Color.FromArgb(46, 40, 68);

            _btnScoreVis.Text = _state.ShowHudAlways
                ? "✓ Điểm Dưới Tổ: Đang Hiện (Click để Ẩn)"
                : "Điểm Dưới Tổ: Đã Ẩn (Chỉ Hiện Tổ Mây)";
            _btnScoreVis.BackColor = _state.ShowHudAlways ? Color.FromArgb(42, 62, 82) : Color.FromArgb(56, 44, 72);

            _btnMidFire.Text = _state.MiddleDragFireEnabled
                ? "✓ Giữ Con Lăn: Lửa Rồng / Sét Pikachu"
                : "Giữ Con Lăn Bắn Chiêu: Đang Tắt";
            _btnMidFire.BackColor = _state.MiddleDragFireEnabled ? Color.FromArgb(128, 52, 22) : Color.FromArgb(48, 42, 58);

            _btnStartup.Text = IsStartupEnabled()
                ? "✓ Mở cùng Windows: Đang Bật"
                : "Mở cùng Windows: Đang Tắt";

            int hz = Math.Max(30, _state.LiveMonitorHz);
            int fps = _state.LiveMeasuredFps > 0 ? Math.Min(_state.LiveMeasuredFps, hz) : hz;
            int screens = DisplayMonitorHelper.MonitorCount;
            _btnFps.Text = _state.TargetFpsMode == 0
                ? string.Format("✓ Siêu Mượt: {0} FPS • Màn {1}Hz • {2} màn hình", fps, hz, screens)
                : string.Format("Tiết Kiệm Pin: {0} FPS (Click để Siêu Mượt {1}Hz)", fps, hz);
            _btnFps.BackColor = _state.TargetFpsMode == 0 ? Color.FromArgb(22, 86, 118) : Color.FromArgb(52, 46, 64);

            _syncing = false;
            Invalidate();
        }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegKey, false))
                    return key != null && key.GetValue(StartupValueName) != null;
            }
            catch { return false; }
        }

        private static void ToggleStartup()
        {
            try
            {
                bool enable = !IsStartupEnabled();
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegKey, true))
                {
                    if (key != null)
                    {
                        if (enable) key.SetValue(StartupValueName, "\"" + Application.ExecutablePath + "\" --background");
                        else key.DeleteValue(StartupValueName, false);
                    }
                }
            }
            catch { }
        }
    }
}
