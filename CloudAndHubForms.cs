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
        private LayeredCanvas _canvas;
        private const float RedrawEvery = 1f / 32f;     // the cloud drifts slowly; more frames would not be visible
        private const float FineBelow = 0.8f;           // up to this size the cloud is drawn twice as large, so it stays sharp
        private const float PlainBelow = 0.62f;         // smaller than this, fine ornaments would be thinner than a pixel
        private const float CompactBelow = 0.76f;       // smaller than this, the plaque and its buttons could not be read
        private LayeredCanvas _double;                  // for that
        private float _sinceDraw = 1f;
        private bool _drawnHover;
        private bool _hiddenShown;
        private readonly NestCloud _cloud = new NestCloud();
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
        private double _drawnAnimTime = 0.0;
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

        public CloudNestForm(DragonStateData state)
        {
            _state = state;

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

        // Where mascots rest, in units of the nest from the top of its window (locked to the last drawn cloud frame so overlays never jitter).
        private float PerchY { get { return (_state.ShowHudAlways ? 66f : 86f) + (float)Math.Sin(_drawnAnimTime * 1.5) * 3.2f; } }

        public PointF GetPerchScreenPoint()
        {
            return new PointF(_state.NestX + _winW * 0.50f, _state.NestY + PerchY * _state.NestScale);
        }

        // The middle of the round seat on top of the cloud.
        public PointF GetSeatScreenPoint()
        {
            PointF perch = GetPerchScreenPoint();
            return new PointF(perch.X, perch.Y + NestCloud.SeatBelowPerch * _state.NestScale);
        }

        public NestCloud Cloud { get { return _cloud; } }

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

                // Clicking the 3D Cloud switches between following the mouse and staying on the nest.
                _state.FollowMouseMode = !_state.FollowMouseMode;
                _state.Save();
                if (StateChanged != null) StateChanged();
            }
        }

        // lively: somebody walks on it. Then a small nest, which costs little, moves in step with them, frame by frame.
        public void UpdateAndRender(float dt, bool dragonSleepingAtNest, bool lively)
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
            float cadence = lively ? 1f / 60f : RedrawEvery;
            if (_sinceDraw < cadence && _drawnHover == _isHovered && !_isDragging) return;
            _drawnAnimTime = _animTime;
            _cloud.Step(Math.Min(_sinceDraw, 0.1f), _energyPulse, _state.GetActiveLook().GlowColor);
            _sinceDraw = 0f;
            _drawnHover = _isHovered;
            _hiddenShown = false;

            float sc = _state.NestScale;
            RealmInfo realm = _state.GetActiveLook();
            float prog = _state.GetActiveProgress01();
            float seatY = PerchY + NestCloud.SeatBelowPerch;
            bool compact = sc < CompactBelow;

            using (Graphics g = _canvas.BeginFrame())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

                g.ScaleTransform(sc, sc);

                PaintCloud(_winW * 0.5f, seatY * sc, sc, _isHovered || !dragonSleepingAtNest);
                _canvas.Finish(g);

                // Hover mini-pills at top of cloud: mascots, arena, score on/off, hide the nest. A small nest has no room for them;
                // the menu on the right mouse button offers the same.
                if (_isHovered && !compact)
                {
                    RectangleF mascotBase = new RectangleF(8f, 5f, 64f, 19f);
                    _rectMascotBtn = new RectangleF(mascotBase.X * sc, mascotBase.Y * sc, mascotBase.Width * sc, mascotBase.Height * sc);
                    DrawMiniPill(g, mascotBase, "Linh thú", Color.FromArgb(228, 118, 72, 16), Color.FromArgb(245, 255, 218, 95));

                    RectangleF arenaBase = new RectangleF(76f, 5f, 66f, 19f);
                    _rectArenaBtn = new RectangleF(arenaBase.X * sc, arenaBase.Y * sc, arenaBase.Width * sc, arenaBase.Height * sc);
                    DrawMiniPill(g, arenaBase, "Phòng đấu", Color.FromArgb(228, 132, 34, 42), Color.FromArgb(245, 255, 165, 135));

                    RectangleF scoreToggleBase = new RectangleF(BaseW - 122f, 5f, 62f, 19f);
                    _rectToggleScoreBtn = new RectangleF(scoreToggleBase.X * sc, scoreToggleBase.Y * sc, scoreToggleBase.Width * sc, scoreToggleBase.Height * sc);
                    DrawMiniPill(g, scoreToggleBase, _state.ShowHudAlways ? "Ẩn điểm" : "Hiện điểm", Color.FromArgb(215, 36, 30, 52), Color.FromArgb(210, 255, 215, 110));

                    RectangleF hideBase = new RectangleF(BaseW - 56f, 5f, 48f, 19f);
                    _rectHideNestBtn = new RectangleF(hideBase.X * sc, hideBase.Y * sc, hideBase.Width * sc, hideBase.Height * sc);
                    DrawMiniPill(g, hideBase, "Ẩn tổ", Color.FromArgb(215, 54, 24, 34), Color.FromArgb(210, 255, 130, 120));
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
                    float fy = seatY - 70f - (1.0f - t) * 18f;
                    using (Font fPop = new Font("Segoe UI", compact ? 6.4f / sc : 8.2f, FontStyle.Bold))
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
                                if (compact) DrawCompactPlaque(pg, sc, realm, prog, pulse / 3f);
                                else
                                {
                                    pg.ScaleTransform(sc, sc);
                                    DrawPlaque(pg, sc, realm, prog, pulse / 3f);
                                }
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

        private void PaintCloud(float x, float y, float sc, bool awake)
        {
            if (sc >= FineBelow)
            {
                _cloud.Paint(_canvas, x, y, sc, awake, false, false, true);
                return;
            }
            if (_double == null || _double.Width != _winW * 2 || _double.Height != _winH * 2)
            {
                if (_double != null) _double.Dispose();
                _double = new LayeredCanvas(_winW * 2, _winH * 2);
            }
            using (Graphics big = _double.BeginFrame())
            {
                _cloud.Paint(_double, x * 2f, y * 2f, sc * 2f, awake, false, sc < PlainBelow, false);
                _double.Finish(big);
            }
            _double.EndFrame();
            _canvas.AddHalved(_double, 0, 0);
        }

        // For a small nest: only star, level, points and the EXP bar, in letters of a size that can be read. In pixels of the screen.
        private void DrawCompactPlaque(Graphics g, float sc, RealmInfo realm, float prog, float pulse)
        {
            _rectShopBtn = RectangleF.Empty;
            float cardW = (float)Math.Round(276f * sc), cardH = (float)Math.Round(Math.Max(23f, 40f * sc));
            float cardX = (float)Math.Round((_winW - cardW) * 0.5f) + 0.5f, cardY = _winH - cardH - 1.5f;
            using (GraphicsPath card = UiDraw.RoundRect(cardX, cardY, cardW, cardH, 6f))
            using (SolidBrush back = new SolidBrush(Color.FromArgb(_isHovered ? 244 : 222, 16, 12, 24)))
            using (Pen edge = new Pen(Color.FromArgb(Math.Min(255, (int)(150 + (_isHovered ? 70 : 0) + pulse * 35)), realm.PrimaryColor), 1f))
            {
                g.FillPath(back, card);
                g.DrawPath(edge, card);
            }

            float barH = 4f, barX = cardX + 5.5f, barY = cardY + cardH - barH - 3.5f, barW = cardW - 11f;
            using (SolidBrush rest = new SolidBrush(Color.FromArgb(62, 54, 82))) g.FillRectangle(rest, barX, barY, barW, barH);
            float fill = Math.Max(3f, barW * Math.Min(1f, prog));
            using (LinearGradientBrush full = new LinearGradientBrush(new RectangleF(barX, barY, fill + 1f, barH), realm.PrimaryColor, realm.GlowColor, LinearGradientMode.Horizontal))
                g.FillRectangle(full, barX, barY, fill, barH);

            string title = string.Format("{0}★ Lv.{1}", _state.GetFormStar(_state.ActiveMascot), _state.GetMascotLevel(_state.ActiveMascot));
            string points = string.Format("{0:N0}", _state.AvailablePoints);
            using (Font font = new Font("Segoe UI", Math.Max(11f, 17f * sc), FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush name = new SolidBrush(Mix(realm.PrimaryColor, Color.White, 0.35f)))
            using (SolidBrush gold = new SolidBrush(Color.FromArgb(255, 226, 125)))
            using (StringFormat tight = new StringFormat(StringFormat.GenericTypographic))
            {
                tight.FormatFlags |= StringFormatFlags.NoWrap;
                SizeF left = g.MeasureString(title, font, 1000, tight), right = g.MeasureString(points, font, 1000, tight);
                float y = (float)Math.Round(cardY + (barY - cardY - left.Height) * 0.5f);
                g.DrawString(title, font, name, (float)Math.Round(barX), y, tight);
                if (left.Width + right.Width + 16f > barW) return;
                float x = (float)Math.Round(barX + barW - right.Width);
                g.DrawString(points, font, gold, x, y, tight);
                UiDraw.DrawGemIcon(g, x - 6f, y + left.Height * 0.54f, 3.6f, Color.FromArgb(95, 240, 200));
            }
        }

        private static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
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

            // Line 1: star, level and name of the mascot + [Cửa Hàng] + [Theo chuột / Ở tổ]
            using (Font fTitle = new Font("Segoe UI", 7.8f, FontStyle.Bold))
            using (SolidBrush bRealm = new SolidBrush(realm.PrimaryColor))
            using (StringFormat oneLine = new StringFormat(StringFormatFlags.NoWrap))
            {
                oneLine.Trimming = StringTrimming.EllipsisCharacter;
                string title = string.Format("{0}★ Lv.{1} • {2}", _state.GetFormStar(_state.ActiveMascot), _state.GetMascotLevel(_state.ActiveMascot), realm.Name);
                g.DrawString(title, fTitle, bRealm, new RectangleF(cardX + 9f, cardY + 5f, cardW - 146f, 16f), oneLine);
            }

            RectangleF shopBase = new RectangleF(cardX + cardW - 135f, cardY + 4f, 60f, 17f);
            _rectShopBtn = new RectangleF(shopBase.X * sc, shopBase.Y * sc, shopBase.Width * sc, shopBase.Height * sc);
            DrawMiniPill(g, shopBase, "Cửa hàng", Color.FromArgb(220, 102, 64, 18), Color.FromArgb(240, 255, 210, 90));

            string modeStr = _state.FollowMouseMode ? "Theo chuột" : "Ở tổ";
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
            string totalMerged = string.Format("Tổng: {0:N0} lượt", _state.TotalExp);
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
            if (disposing && _double != null) _double.Dispose();
            if (disposing) _cloud.Dispose();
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

        public int Unread;                  // new messages and friend requests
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

        public void UpdateAndRender(bool menuOpen)
        {
            RealmInfo realm = _state.GetActiveLook();

            // Nothing on the medallion moves by itself, so it is only drawn when something changed.
            string key = _hovered + "|" + menuOpen + "|" + realm.PrimaryColor.ToArgb() + "|" + _state.OrbX + "|" + _state.OrbY + "|" + Unread;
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

                if (Unread > 0)
                {
                    string count = Unread > 9 ? "9+" : Unread.ToString();
                    RectangleF dot = new RectangleF(OrbSize - 19f, 1f, 18f, 18f);
                    using (SolidBrush red = new SolidBrush(Color.FromArgb(222, 48, 58)))
                    using (Font f = new Font("Segoe UI", 10.5f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        g.FillEllipse(red, dot);
                        g.DrawString(count, f, Brushes.White, new RectangleF(dot.X - 3f, dot.Y + 0.5f, dot.Width + 6f, dot.Height), sf);
                    }
                }
            }

            byte op = (byte)((_hovered || menuOpen || Unread > 0) ? 255 : 195);
            if (!_canvas.Push(Handle, _state.OrbX, _state.OrbY, op)) _drawnKey = "";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _canvas != null) _canvas.Dispose();
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // ONE OF THE FOUR BIG DOORS OF THE MENU, WITH THE NUMBER OF NEW THINGS BEHIND IT
    // =========================================================================
    internal sealed class MenuTile : ProButton
    {
        private int _count;

        public MenuTile(string text, Color back, UiGlyph glyph = UiGlyph.None)
        {
            UseMnemonic = false;
            Text = text;
            Glyph = glyph;
            CornerRadius = 9f;
            Font = UiKit.Text(13.5f, true);
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
            UiKit.Paint(this, back);
        }

        public int Count
        {
            get { return _count; }
            set
            {
                if (_count == value) return;
                _count = value;
                AccessibleDescription = value > 0 ? value + " mục mới" : "";
                Invalidate();
            }
        }

        protected override void PaintForeground(Graphics g)
        {
            base.PaintForeground(g);
            UiKit.Badge(g, Width - UiKit.U(7), UiKit.U(14), _count);
        }
    }

    // =========================================================================
    // THE MENU NEXT TO THE MEDALLION
    // =========================================================================
    internal sealed class QuickMenuPopupForm : Form
    {
        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "DesktopDragonFollower";

        private readonly DragonStateData _state;
        private readonly Panel _slidersCard = new Panel();
        private readonly Panel _switchesCard = new Panel();
        private Label _title;
        private Label _points;
        private MenuTile _btnFriends, _btnPk;
        private GoldenSliderControl _sldMascot;
        private Label _mascotSize, _sizeNote;
        private GoldenSliderControl _sldNest;
        private Label _nestSize;
        private SwitchRow _follow;
        private SwitchRow _nest;
        private SwitchRow _score;
        private SwitchRow _fire;
        private SwitchRow _smooth;
        private SwitchRow _startup;
        private Button _btnGiftCode;
        private Button _btnUpdate;
        private bool _syncing;

        public event Action SettingsChanged;
        public event Action OpenShopRequested;
        public event Action OpenMultiplayerRequested;
        public event Action OpenFriendsRequested;
        public event Action OpenTikTokRequested;
        public event Action PkRequested;
        public event Action OpenMascotRoomRequested;
        public event Action GiftCodeRequested;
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
            KeyPreview = true;
            BackColor = UiKit.Back;
            ForeColor = UiKit.White;
            Font = UiKit.Text(13f);
            DoubleBuffered = true;
            Build();
            Deactivate += delegate { Hide(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color accent = _state.GetActiveLook().PrimaryColor;
            UiKit.PaintWindowBackdrop(g, this, accent);
            UiKit.PaintHeaderBar(g, new Rectangle(0, 0, Width, UiKit.U(60)), accent);
            UiDraw.DrawGemIcon(g, UiKit.U(20), UiKit.U(43), UiKit.U(4.6f), Color.FromArgb(95, 245, 195));
            UiKit.PaintWindowFrame(g, this, accent, 12);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (key == Keys.Escape) { Hide(); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }

        private void Build()
        {
            const int left = 14, wide = 300, half = 147;
            _title = UiKit.Label("", 15f, true, UiKit.Gold);
            _title.Bounds = UiKit.R(left, 10, 260, 22);
            _title.AutoEllipsis = true;
            Controls.Add(_title);

            Button close = AddButton("", UiKit.End, 284, 8, 30, 28, Hide, UiGlyph.Close);
            close.AccessibleName = "Đóng";

            _points = UiKit.Label("", 12f, false, UiKit.Quiet);
            _points.Bounds = UiKit.R(left + 15, 34, wide - 15, 18);
            Controls.Add(_points);

            int y = 68;
            AddTile("Linh thú", UiKit.Main, left, y, UiGlyph.Dragon, delegate { return OpenMascotRoomRequested; });
            AddTile("Cửa hàng", Color.FromArgb(146, 86, 22), left + half + 6, y, UiGlyph.Shop, delegate { return OpenShopRequested; });
            y += 50;
            _btnFriends = AddTile("Bạn bè", UiKit.Go, left, y, UiGlyph.Friends, delegate { return OpenFriendsRequested; });
            AddTile("Phòng đấu", Color.FromArgb(164, 38, 58), left + half + 6, y, UiGlyph.Swords, delegate { return OpenMultiplayerRequested; });

            y += 50;
            _btnPk = AddTile("", UiKit.Plain, left, y, UiGlyph.Swords, delegate { return PkRequested; });
            _btnPk.Bounds = UiKit.R(left, y, half, 44);
            PkOn = false;
            MenuTile btnTikTok = AddTile("Lướt TikTok", UiKit.TikTokTone, left + half + 6, y, UiGlyph.TikTok, delegate { return OpenTikTokRequested; });
            btnTikTok.Bounds = UiKit.R(left + half + 6, y, half, 44);

            y += 50;
            _slidersCard.BackColor = UiKit.Panel;
            _slidersCard.Bounds = UiKit.R(left, y, wide, 66);
            _slidersCard.Paint += delegate(object s, PaintEventArgs e)
            {
                UiKit.PaintCard(e.Graphics, _slidersCard.ClientRectangle, UiKit.U(9), UiKit.Panel, UiKit.Line, 1f);
            };
            _sldMascot = AddSlider(_slidersCard, "Cỡ linh thú", 7, 35, 200, out _mascotSize, delegate(int v) { _state.UserDragonScale = v / 100f; });
            _sizeNote = UiKit.Label("theo cấp khi ở trong phòng", 12f, false, UiKit.Quiet);
            _sizeNote.Bounds = UiKit.R(98, 11, 194, 20);
            _sizeNote.Visible = false;
            _slidersCard.Controls.Add(_sizeNote);
            _sldNest = AddSlider(_slidersCard, "Cỡ tổ mây", 35, 40, 165, out _nestSize, delegate(int v) { _state.NestScale = v / 100f; });
            Controls.Add(_slidersCard);

            y += 74;
            _switchesCard.BackColor = UiKit.Panel;
            int swY = 5;
            _follow = AddSwitch(_switchesCard, "Bay theo chuột", ref swY, delegate { _state.FollowMouseMode = !_state.FollowMouseMode; });
            _nest = AddSwitch(_switchesCard, "Hiện tổ mây", ref swY, delegate { _state.NestHidden = !_state.NestHidden; });
            _score = AddSwitch(_switchesCard, "Hiện điểm dưới tổ mây", ref swY, delegate { _state.ShowHudAlways = !_state.ShowHudAlways; });
            _fire = AddSwitch(_switchesCard, "Giữ con lăn chuột để tấn công", ref swY, delegate { _state.MiddleDragFireEnabled = !_state.MiddleDragFireEnabled; });
            _smooth = AddSwitch(_switchesCard, "", ref swY, delegate { _state.TargetFpsMode = _state.TargetFpsMode == 0 ? 1 : 0; });
            _startup = AddSwitch(_switchesCard, "Mở cùng Windows", ref swY, ToggleStartup);
            _switchesCard.Bounds = UiKit.R(left, y, wide, swY + 5);
            _switchesCard.Paint += delegate(object s, PaintEventArgs e)
            {
                UiKit.PaintCard(e.Graphics, _switchesCard.ClientRectangle, UiKit.U(9), UiKit.Panel, UiKit.Line, 1f);
            };
            Controls.Add(_switchesCard);

            y += swY + 12;
            _btnGiftCode = AddButton("", UiKit.Plain, left, y, wide, 32, delegate { Go(GiftCodeRequested); }, UiGlyph.Gift);
            y += 37;
            _btnUpdate = AddButton("", UiKit.Plain, left, y, wide, 32, delegate { if (UpdateRequested != null) UpdateRequested(); }, UiGlyph.Refresh);
            y += 37;
            AddButton("Đặt lại vị trí", UiKit.Plain, left, y, half, 32, delegate { if (ResetPositionsRequested != null) ResetPositionsRequested(); });
            AddButton("Thoát", UiKit.End, left + half + 6, y, half, 32, delegate { Go(ExitRequested); });

            Size = new Size(UiKit.U(328), UiKit.U(y + 44));
            UiKit.ApplyRoundedWindow(this, 12);
        }

        private void Go(Action open)
        {
            Hide();
            if (open != null) open();
        }

        private MenuTile AddTile(string text, Color back, int x, int y, UiGlyph glyph, Func<Action> open)
        {
            MenuTile t = new MenuTile(text, back, glyph);
            t.Bounds = UiKit.R(x, y, 147, 44);
            t.Click += delegate { Go(open()); };
            Controls.Add(t);
            return t;
        }

        private Button AddButton(string text, Color back, int x, int y, int w, int h, Action click, UiGlyph glyph = UiGlyph.None)
        {
            Button b = UiKit.Button(text, back, glyph);
            b.Bounds = UiKit.R(x, y, w, h);
            b.Click += delegate { click(); };
            Controls.Add(b);
            return b;
        }

        private SwitchRow AddSwitch(Control host, string text, ref int y, Action flip)
        {
            SwitchRow s = new SwitchRow(text);
            s.Bounds = UiKit.R(5, y, 290, 29);
            s.Toggled += delegate
            {
                flip();
                _state.Save();
                RefreshMenuState();
                if (SettingsChanged != null) SettingsChanged();
            };
            host.Controls.Add(s);
            y += 29;
            return s;
        }

        private GoldenSliderControl AddSlider(Control host, string text, int y, int min, int max, out Label percent, Action<int> set)
        {
            Label name = UiKit.Label(text, 12.5f, false, UiKit.White);
            name.Bounds = UiKit.R(10, y + 3, 84, 20);
            host.Controls.Add(name);
            Label shown = UiKit.Label("", 12.5f, true, UiKit.Gold);
            shown.Bounds = UiKit.R(242, y + 3, 48, 20);
            shown.TextAlign = ContentAlignment.TopRight;
            host.Controls.Add(shown);
            GoldenSliderControl s = new GoldenSliderControl { Minimum = min, Maximum = max, Bounds = UiKit.R(94, y, 146, 24) };
            s.AccessibleName = text;
            s.ValueChanged += delegate
            {
                if (_syncing) return;
                set(s.Value);
                shown.Text = s.Value + "%";
                _state.Save();
                if (SettingsChanged != null) SettingsChanged();
            };
            host.Controls.Add(s);
            percent = shown;
            return s;
        }

        public void SetUnread(int count) { _btnFriends.Count = count; }

        public bool PkOn
        {
            set
            {
                _btnPk.Text = value ? "Tắt chế độ PK" : "PK (Q W E R)";
                UiKit.Paint(_btnPk, value ? UiKit.End : Color.FromArgb(182, 68, 22));
            }
        }

        public void SetUpdateStatus(string text, bool hasUpdate)
        {
            _btnUpdate.Text = text;
            UiKit.Paint(_btnUpdate, hasUpdate ? UiKit.Go : UiKit.Plain);
        }

        public void ShowNearOrb(Rectangle orbBounds)
        {
            RefreshMenuState();
            Rectangle wa = Screen.FromRectangle(orbBounds).WorkingArea;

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
            _title.Text = _state.GetActiveTitle();
            _title.ForeColor = _state.GetActiveLook().PrimaryColor;
            _points.Text = string.Format("{0:N0} điểm   ·   Tổng {1:N0} lượt gõ và bấm", _state.AvailablePoints, _state.TotalExp);

            _sldMascot.Value = Math.Max(35, Math.Min(200, (int)Math.Round(_state.UserDragonScale * 100f)));
            _mascotSize.Text = _sldMascot.Value + "%";
            _sldMascot.Visible = _mascotSize.Visible = !_state.InRoom;
            _sizeNote.Visible = _state.InRoom;
            _sldNest.Value = Math.Max(40, Math.Min(165, (int)Math.Round(_state.NestScale * 100f)));
            _nestSize.Text = _sldNest.Value + "%";

            _follow.On = _state.FollowMouseMode;
            _nest.On = !_state.NestHidden;
            _score.On = _state.ShowHudAlways;
            _fire.On = _state.MiddleDragFireEnabled;
            _startup.On = IsStartupEnabled();

            int hz = Math.Max(30, _state.LiveMonitorHz);
            int fps = _state.LiveMeasuredFps > 0 ? Math.Min(_state.LiveMeasuredFps, hz) : hz;
            _smooth.On = _state.TargetFpsMode == 0;
            _smooth.Text = "Chuyển động mượt nhất (" + fps + " hình/giây)";

            _btnGiftCode.Text = _state.IsTrialActive ? "Đang dùng thử, còn " + GiftCodes.FormatLeft(_state.TrialLeft) : "Nhập mã quà tặng";
            UiKit.Paint(_btnGiftCode, _state.IsTrialActive ? UiKit.Go : UiKit.Plain);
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
