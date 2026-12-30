using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    // =========================================================================
    // 3D OVERHEAD HUD RENDERER: HP BAR, COMBAT POWER, NAME TAG & SPEECH BUBBLE
    // =========================================================================
    internal static class DragonOverheadHudRenderer
    {
        public static void DrawDragonOverheadHud(
            Graphics g,
            float headLocalX, float headLocalY, float scale,
            string nickname, int level, int combatPower,
            bool isLocalPlayer, bool showHpBar,
            int curHp, int maxHp, float respawnTimer, float hitFlashTimer, float invulnTimer,
            string speechText, float speechTimer,
            int phoenixStar = 0, bool nirvanaReady = false, float nirvanaCooldown = 0f,
            int dragonStar = 0, float headRoom = 0f)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            float anchorY = headLocalY - Math.Max(Math.Max(46f, 56f * scale), headRoom + 13f);

            // 1. Golden Invulnerability / Nirvana Fire Shield Aura
            if (invulnTimer > 0.05f)
            {
                float sr = 58f * Math.Max(0.65f, scale);
                Color shCol = (phoenixStar > 0) ? Color.FromArgb(255, 205, 65) : Color.FromArgb(110, 245, 255);
                using (Pen pShield = new Pen(Color.FromArgb(195, shCol), 2.5f))
                using (SolidBrush bShield = new SolidBrush(Color.FromArgb(38, shCol)))
                {
                    pShield.DashStyle = DashStyle.Dash;
                    g.FillEllipse(bShield, headLocalX - sr, headLocalY - sr, sr * 2f, sr * 2f);
                    g.DrawEllipse(pShield, headLocalX - sr, headLocalY - sr, sr * 2f, sr * 2f);
                }
            }

            // 2. RPG Segmented 3D Health Bar + Phoenix Nirvana Rebirth Seal (when PvP is active)
            if (showHpBar)
            {
                float barW = 126f;
                float barH = 12.5f;
                float bx = headLocalX - barW * 0.5f;
                float by = anchorY;

                using (GraphicsPath bgPath = UiDraw.RoundRect(bx - 1f, by - 1f, barW + 2f, barH + 2f, 5f))
                using (SolidBrush bgBr = new SolidBrush(Color.FromArgb(218, 14, 11, 22)))
                using (Pen borderPen = new Pen(hitFlashTimer > 0.01f
                    ? Color.FromArgb(255, 255, 255, 255)
                    : (phoenixStar > 0 ? Color.FromArgb(235, 255, 190, 65) : (isLocalPlayer ? Color.FromArgb(220, 95, 235, 185) : Color.FromArgb(225, 255, 115, 90))), 1.4f))
                {
                    g.FillPath(bgBr, bgPath);

                    if (respawnTimer > 0.01f || curHp <= 0)
                    {
                        using (Font fDead = new Font("Segoe UI", 6.8f, FontStyle.Bold))
                        using (SolidBrush bDead = new SolidBrush(Color.FromArgb(245, 255, 175, 140)))
                        {
                            StringFormat sf = new StringFormat();
                            sf.Alignment = StringAlignment.Center;
                            sf.LineAlignment = StringAlignment.Center;
                            string deadTxt = string.Format(CultureInfo.InvariantCulture, "Hồi sinh: {0:F1}s", Math.Max(0.1f, respawnTimer));
                            g.DrawString(deadTxt, fDead, bDead, new RectangleF(bx, by - 1f, barW, barH + 2f), sf);
                        }
                    }
                    else
                    {
                        float hpFrac = Math.Max(0f, Math.Min(1f, (float)curHp / Math.Max(1f, (float)maxHp)));
                        float fillW = Math.Max(4f, barW * hpFrac);

                        Color c1, c2;
                        if (hitFlashTimer > 0.02f)
                        {
                            c1 = Color.FromArgb(255, 255, 245);
                            c2 = Color.FromArgb(255, 210, 180);
                        }
                        else if (phoenixStar > 0 && !isLocalPlayer)
                        {
                            c1 = Color.FromArgb(225, 92, 24);
                            c2 = Color.FromArgb(255, 202, 65);
                        }
                        else if (isLocalPlayer)
                        {
                            c1 = (hpFrac > 0.35f) ? Color.FromArgb(35, 195, 125) : Color.FromArgb(235, 95, 45);
                            c2 = (hpFrac > 0.35f) ? Color.FromArgb(95, 250, 185) : Color.FromArgb(255, 165, 75);
                        }
                        else
                        {
                            c1 = Color.FromArgb(205, 42, 48);
                            c2 = Color.FromArgb(255, 115, 65);
                        }

                        using (GraphicsPath fillPath = UiDraw.RoundRect(bx, by, fillW, barH, 4f))
                        using (LinearGradientBrush fillBr = new LinearGradientBrush(
                            new RectangleF(bx, by, fillW + 2f, barH), c1, c2, LinearGradientMode.Horizontal))
                        {
                            g.FillPath(fillBr, fillPath);
                        }

                        using (Pen notchPen = new Pen(Color.FromArgb(75, 0, 0, 0), 1f))
                        {
                            for (int k = 1; k <= 3; k++)
                            {
                                float nx = bx + barW * (k * 0.25f);
                                g.DrawLine(notchPen, nx, by + 1f, nx, by + barH - 1f);
                            }
                        }

                        string hpStr = string.Format("{0:N0} / {1:N0}", curHp, maxHp);
                        using (Font fHp = new Font("Segoe UI", 6.5f, FontStyle.Bold))
                        using (SolidBrush bShadow = new SolidBrush(Color.FromArgb(220, 10, 8, 16)))
                        using (SolidBrush bHp = new SolidBrush(Color.White))
                        {
                            StringFormat sf = new StringFormat();
                            sf.Alignment = StringAlignment.Center;
                            sf.LineAlignment = StringAlignment.Center;
                            g.DrawString(hpStr, fHp, bShadow, new RectangleF(bx + 1f, by + 0.5f, barW, barH + 1f), sf);
                            g.DrawString(hpStr, fHp, bHp, new RectangleF(bx, by - 0.5f, barW, barH + 1f), sf);
                        }
                    }

                    g.DrawPath(borderPen, bgPath);
                }

                // Glowing Phoenix Nirvana Rebirth Crest Pill right beside the HP Bar!
                if (phoenixStar > 0 && respawnTimer <= 0.01f && curHp > 0)
                {
                    bool ready = nirvanaReady || (isLocalPlayer && nirvanaCooldown <= 0.01f);
                    string nbLabel = ready
                        ? "★Niết Bàn"
                        : (isLocalPlayer ? string.Format("NB {0:F0}s", Math.Ceiling(nirvanaCooldown)) : "");
                    if (nbLabel.Length > 0)
                    {
                        RectangleF nbRc = new RectangleF(bx + barW + 4f, by - 1f, ready ? 54f : 42f, barH + 2f);
                        Color nbBg = ready ? Color.FromArgb(225, 165, 76, 14) : Color.FromArgb(195, 42, 36, 56);
                        Color nbBd = ready ? Color.FromArgb(250, 255, 224, 90) : Color.FromArgb(160, 130, 125, 155);
                        Color nbFg = ready ? Color.FromArgb(255, 250, 205) : Color.FromArgb(205, 200, 220);
                        using (GraphicsPath nbp = UiDraw.RoundRect(nbRc.X, nbRc.Y, nbRc.Width, nbRc.Height, 5f))
                        using (SolidBrush nbb = new SolidBrush(nbBg))
                        using (Pen nbPen = new Pen(nbBd, 1.1f))
                        using (Font fNb = new Font("Segoe UI", 6.2f, FontStyle.Bold))
                        using (SolidBrush nbt = new SolidBrush(nbFg))
                        {
                            g.FillPath(nbb, nbp);
                            g.DrawPath(nbPen, nbp);
                            StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                            g.DrawString(nbLabel, fNb, nbt, nbRc, sf);
                        }
                    }
                }

                anchorY -= 19f;
            }

            // 3. Mascot Star / Level + Name + Combat Power Pill
            int effDStar = dragonStar > 0 ? Math.Max(1, Math.Min(DragonCatalog.MaxStar, dragonStar)) : DragonCatalog.StarForLevel(level);
            string rankPrefix = (phoenixStar > 0)
                ? (new string('★', phoenixStar) + new string('☆', Math.Max(0, PhoenixCatalog.MaxStar - phoenixStar)))
                : (new string('★', effDStar) + new string('☆', Math.Max(0, DragonCatalog.MaxStar - effDStar)) + " Lv." + level);
            string tagText = string.Format("{0}  {1} • LC {2:N0}", rankPrefix, nickname, combatPower);
            using (Font fTag = new Font("Segoe UI", 7.6f, FontStyle.Bold))
            {
                SizeF tsz = g.MeasureString(tagText, fTag);
                float pw = tsz.Width + 14f;
                float ph = 17f;
                float px = headLocalX - pw * 0.5f;
                float py = anchorY - 3f;

                Color nameCol = (phoenixStar > 0)
                    ? Color.FromArgb(255, 205, 85)
                    : (isLocalPlayer ? Color.FromArgb(125, 250, 205) : Color.FromArgb(255, 218, 105));
                using (GraphicsPath tagPath = UiDraw.RoundRect(px, py, pw, ph, 7f))
                using (SolidBrush tagBg = new SolidBrush(Color.FromArgb(198, 18, 14, 28)))
                using (Pen tagPen = new Pen(Color.FromArgb(175, nameCol), 1.1f))
                using (SolidBrush tagFg = new SolidBrush(nameCol))
                {
                    g.FillPath(tagBg, tagPath);
                    g.DrawPath(tagPen, tagPath);
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(tagText, fTag, tagFg, new RectangleF(px, py, pw, ph), sf);
                }

                anchorY = py - 8f;
            }

            // 4. Live 3D Speech Bubble when player chats in the Room!
            if (speechTimer > 0.05f && !string.IsNullOrEmpty(speechText))
            {
                float alphaFrac = Math.Min(1f, speechTimer * 1.4f);
                int ba = (int)Math.Round(242 * alphaFrac);

                using (Font fChat = new Font("Segoe UI", 8.5f, FontStyle.Bold))
                {
                    float maxBubbleW = 220f;
                    SizeF csz = g.MeasureString(speechText, fChat, (int)maxBubbleW);
                    float bw = Math.Max(64f, Math.Min(maxBubbleW + 20f, csz.Width + 20f));
                    float bh = Math.Max(26f, csz.Height + 12f);
                    float bx = headLocalX - bw * 0.5f;
                    float by = anchorY - bh - 6f;

                    using (GraphicsPath bPath = UiDraw.RoundRect(bx, by, bw, bh, 9f))
                    using (SolidBrush bFill = new SolidBrush(Color.FromArgb(ba, 26, 20, 42)))
                    using (Pen bRim = new Pen(Color.FromArgb(ba, 255, 218, 95), 1.6f))
                    using (SolidBrush bTxt = new SolidBrush(Color.FromArgb(ba, 255, 250, 235)))
                    {
                        g.FillPath(bFill, bPath);
                        g.DrawPath(bRim, bPath);

                        // Pointer tail down toward dragon head
                        PointF[] tail = new PointF[]
                        {
                            new PointF(headLocalX - 6f, by + bh - 1f),
                            new PointF(headLocalX + 6f, by + bh - 1f),
                            new PointF(headLocalX, by + bh + 7f)
                        };
                        g.FillPolygon(bFill, tail);
                        g.DrawLine(bRim, tail[0], tail[2]);
                        g.DrawLine(bRim, tail[1], tail[2]);

                        StringFormat sf = new StringFormat();
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString(speechText, fChat, bTxt, new RectangleF(bx + 8f, by + 4f, bw - 16f, bh - 8f), sf);
                    }
                }
            }
        }

        public static void DrawFloatingDamageNumbers(Graphics g, List<FloatingCombatText> list, int winX, int winY, int canvasSize)
        {
            if (list == null || list.Count == 0) return;
            for (int i = 0; i < list.Count; i++)
            {
                FloatingCombatText ft = list[i];
                float lx = ft.ScreenX - winX;
                float ly = ft.ScreenY - winY;
                if (lx < -80f || ly < -40f || lx > canvasSize + 80f || ly > canvasSize + 40f)
                    continue;

                float t = Math.Max(0f, Math.Min(1f, ft.Life / Math.Max(0.01f, ft.MaxLife)));
                int a = (int)Math.Round(255f * Math.Min(1f, t * 1.6f));
                float pt = ft.IsCrit ? 12.0f : 9.8f;

                using (Font f = new Font("Segoe UI", pt, FontStyle.Bold))
                using (SolidBrush bOut = new SolidBrush(Color.FromArgb(a, 16, 8, 18)))
                using (SolidBrush bMain = new SolidBrush(Color.FromArgb(a, ft.MainColor)))
                {
                    SizeF sz = g.MeasureString(ft.Text, f);
                    float dx = lx - sz.Width * 0.5f;
                    float dy = ly - sz.Height * 0.5f;
                    g.DrawString(ft.Text, f, bOut, dx - 1.5f, dy + 1.5f);
                    g.DrawString(ft.Text, f, bOut, dx + 1.5f, dy + 1.5f);
                    g.DrawString(ft.Text, f, bOut, dx, dy - 1.5f);
                    g.DrawString(ft.Text, f, bMain, dx, dy);
                }
            }
        }
    }

    // =========================================================================
    // MULTIPLAYER ARENA, PVP CONTROL & LIVE ROOM CHAT WINDOW
    // (Supports Full Arena Studio View + Compact Corner Chat/PK HUD!)
    // =========================================================================
    internal sealed class MultiplayerLobbyForm : Form
    {
        private readonly DragonStateData _state;
        private readonly DragonRoomManager _room;

        private bool _compactMode = false;
        private bool _dragging = false;
        private Point _dragScreenStart;
        private Point _dragFormStart;

        // Titlebar
        private Panel _headerPanel;
        private Label _lblTitle;
        private Button _btnSwitchMascot;
        private Button _btnCompactToggle;
        private Button _btnOpenShop;
        private Button _btnClose;

        // Identity & My Combat Power Strip
        private Panel _profilePanel;
        private TextBox _txtNickname;
        private Button _btnSaveNick;
        private Label _lblMyCombatStats;

        // Room Connection Panel (Online 6-Digit Code + LAN Auto-Discovery)
        private Panel _connPanel;
        private Button _btnCreateOnline;
        private TextBox _txtRoomCode;
        private Button _btnJoinOnline;
        private Button _btnCopyCode;
        private Button _btnHostLan;
        private ComboBox _cmbLanRooms;
        private Button _btnJoinLan;
        private Button _btnLeaveRoom;
        private Label _lblConnStatus;

        // PvP Mode & Auto-PK Controls Bar
        private Panel _pvpBar;
        private Button _btnTogglePvp;
        private Button _btnToggleAutoPk;
        private Button _btnResetScores;

        // Live Dragon Roster / Scoreboard
        private Panel _rosterContainer;
        private Label _lblRosterHeader;
        private ListBox _lstRoster;

        // Live Room Chat Panel (Custom Owner-Drawn Anti-Aliased Dark RPG Chat Feed!)
        private Panel _chatContainer;
        private Label _lblChatHeader;
        private ListBox _lstChat;
        private TextBox _txtChatInput;
        private Button _btnSendChat;

        private readonly List<DiscoveredLanRoom> _cachedLanList = new List<DiscoveredLanRoom>();

        public event Action OpenShopRequested;
        public event Action SwitchMascotRequested;

        public MultiplayerLobbyForm(DragonStateData state, DragonRoomManager room, Icon appIcon)
        {
            _state = state;
            _room = room;

            Text = "Đấu Trường Thần Long Online — Phòng Bạn Bè, PK & Chat";
            Icon = appIcon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.FromArgb(18, 15, 27);
            ForeColor = Color.FromArgb(242, 238, 250);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            DoubleBuffered = true;

            BuildControls();
            ApplyLayout(true);
            RefreshAllRoomUi();
            RebuildFullChatLog();

            _room.RoomUiChanged += SafeRefreshFromRoom;
            _room.ChatMessageAdded += SafeAppendChatFromRoom;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _room.RoomUiChanged -= SafeRefreshFromRoom;
            _room.ChatMessageAdded -= SafeAppendChatFromRoom;
            base.OnFormClosing(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            RealmInfo realm = _state.GetCurrentRealm();
            using (Pen outer = new Pen(Color.FromArgb(220, realm.PrimaryColor), 2f))
            {
                e.Graphics.DrawRectangle(outer, 1, 1, Width - 3, Height - 3);
            }
        }

        private void SafeRefreshFromRoom()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(RefreshAllRoomUi)); return; }
            RefreshAllRoomUi();
        }

        private void SafeAppendChatFromRoom(RoomChatMessage msg)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action<RoomChatMessage>(AppendSingleChatLine), msg); return; }
            AppendSingleChatLine(msg);
        }

        private void BuildControls()
        {
            // 1. Royal Draggable Titlebar
            _headerPanel = new Panel { BackColor = Color.FromArgb(30, 22, 44) };
            _headerPanel.MouseDown += OnHdrDown;
            _headerPanel.MouseMove += OnHdrMove;
            _headerPanel.MouseUp += OnHdrUp;

            _lblTitle = new Label
            {
                UseMnemonic = false,
                Text = "★ ĐẤU TRƯỜNG & PHÒNG CHAT THẦN LONG ONLINE",
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(255, 218, 90),
                Location = new Point(12, 9),
                AutoSize = true
            };
            _lblTitle.MouseDown += OnHdrDown;
            _lblTitle.MouseMove += OnHdrMove;
            _lblTitle.MouseUp += OnHdrUp;
            _headerPanel.Controls.Add(_lblTitle);

            _btnSwitchMascot = MakeBtn("", new Point(0, 5), new Size(128, 28), Color.FromArgb(136, 62, 22));
            _btnSwitchMascot.Click += delegate
            {
                _state.ActiveMascot = (_state.ActiveMascot == MascotKind.Phoenix) ? MascotKind.Dragon : MascotKind.Phoenix;
                _state.Save();
                _room.RecalculateLocalCombatStats(false);
                if (SwitchMascotRequested != null) SwitchMascotRequested();
                RefreshAllRoomUi();
            };
            _headerPanel.Controls.Add(_btnSwitchMascot);

            _btnOpenShop = MakeBtn("Bảo Các Đổi Giáp", new Point(0, 5), new Size(120, 28), Color.FromArgb(108, 72, 20));
            _btnOpenShop.Click += delegate { if (OpenShopRequested != null) OpenShopRequested(); };
            _headerPanel.Controls.Add(_btnOpenShop);

            _btnCompactToggle = MakeBtn("« Thu Gọn Góc", new Point(0, 5), new Size(118, 28), Color.FromArgb(62, 48, 94));
            _btnCompactToggle.Click += delegate
            {
                _compactMode = !_compactMode;
                ApplyLayout(true);
            };
            _headerPanel.Controls.Add(_btnCompactToggle);

            _btnClose = MakeBtn("✕", new Point(0, 5), new Size(34, 28), Color.FromArgb(92, 28, 38));
            _btnClose.Click += delegate { Hide(); };
            _headerPanel.Controls.Add(_btnClose);
            Controls.Add(_headerPanel);

            // 2. Player Identity & Combat Stats Panel
            _profilePanel = new Panel { BackColor = Color.FromArgb(24, 19, 36) };
            Label lNick = new Label
            {
                Text = "Tên Rồng:",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Location = new Point(10, 9),
                AutoSize = true
            };
            _profilePanel.Controls.Add(lNick);

            _txtNickname = new TextBox
            {
                Text = _state.PlayerNickname,
                MaxLength = 16,
                BackColor = Color.FromArgb(36, 30, 54),
                ForeColor = Color.FromArgb(255, 232, 130),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Bounds = new Rectangle(78, 6, 126, 23)
            };
            _profilePanel.Controls.Add(_txtNickname);

            _btnSaveNick = MakeBtn("Lưu Tên", new Point(208, 5), new Size(68, 25), Color.FromArgb(46, 86, 66));
            _btnSaveNick.Click += delegate
            {
                string clean = (_txtNickname.Text ?? "").Trim();
                if (clean.Length > 0)
                {
                    _state.PlayerNickname = clean;
                    _state.Save();
                    RefreshAllRoomUi();
                }
            };
            _profilePanel.Controls.Add(_btnSaveNick);

            _lblMyCombatStats = new Label
            {
                Font = new Font("Segoe UI", 8.4f, FontStyle.Bold),
                ForeColor = Color.FromArgb(115, 245, 200),
                Location = new Point(286, 9),
                AutoSize = true
            };
            _profilePanel.Controls.Add(_lblMyCombatStats);
            Controls.Add(_profilePanel);

            // 3. Connection Panel (Internet 6-Digit Room Code + LAN Wi-Fi Auto-Discovery)
            _connPanel = new Panel { BackColor = Color.FromArgb(22, 18, 33) };

            Label lNet = new Label
            {
                Text = "PHÒNG INTERNET:",
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(255, 208, 95),
                Location = new Point(10, 10),
                AutoSize = true
            };
            _connPanel.Controls.Add(lNet);

            _btnCreateOnline = MakeBtn("+ Tạo Phòng 6 Số", new Point(116, 5), new Size(132, 27), Color.FromArgb(138, 86, 18));
            _btnCreateOnline.Click += delegate
            {
                SaveNickIfEdited();
                string code = _room.CreateRandom6DigitRoomCode();
                _txtRoomCode.Text = code;
                _room.HostOrJoinOnlineRoom(code, true);
            };
            _connPanel.Controls.Add(_btnCreateOnline);

            _txtRoomCode = new TextBox
            {
                Text = "",
                MaxLength = 10,
                BackColor = Color.FromArgb(36, 30, 56),
                ForeColor = Color.FromArgb(110, 248, 255),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 10.5f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Center,
                Bounds = new Rectangle(256, 6, 94, 25)
            };
            _connPanel.Controls.Add(_txtRoomCode);

            _btnJoinOnline = MakeBtn("Vào Phòng Online", new Point(354, 5), new Size(128, 27), Color.FromArgb(32, 98, 76));
            _btnJoinOnline.Click += delegate
            {
                SaveNickIfEdited();
                string code = (_txtRoomCode.Text ?? "").Trim();
                if (code.Length < 3)
                {
                    code = _room.CreateRandom6DigitRoomCode();
                    _txtRoomCode.Text = code;
                }
                _room.HostOrJoinOnlineRoom(code, false);
            };
            _connPanel.Controls.Add(_btnJoinOnline);

            _btnCopyCode = MakeBtn("Copy Mã", new Point(486, 5), new Size(76, 27), Color.FromArgb(54, 46, 82));
            _btnCopyCode.Click += delegate
            {
                string c = !string.IsNullOrEmpty(_room.RoomCode) ? _room.RoomCode : (_txtRoomCode.Text ?? "").Trim();
                if (c.Length > 0)
                {
                    try { Clipboard.SetText(c); } catch { }
                    _btnCopyCode.Text = "✓ Đã Copy";
                }
            };
            _connPanel.Controls.Add(_btnCopyCode);

            _btnLeaveRoom = MakeBtn("Rời Phòng", new Point(568, 5), new Size(92, 27), Color.FromArgb(108, 34, 44));
            _btnLeaveRoom.Click += delegate { _room.LeaveRoom(true); };
            _connPanel.Controls.Add(_btnLeaveRoom);

            // Row 2: LAN Auto-Discovery
            Label lLan = new Label
            {
                Text = "MẠNG LAN / WI-FI:",
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(135, 220, 255),
                Location = new Point(10, 42),
                AutoSize = true
            };
            _connPanel.Controls.Add(lLan);

            _btnHostLan = MakeBtn("Mở Phòng LAN", new Point(116, 37), new Size(132, 26), Color.FromArgb(38, 78, 118));
            _btnHostLan.Click += delegate
            {
                SaveNickIfEdited();
                _room.HostLanRoom();
                _txtRoomCode.Text = _room.RoomCode;
            };
            _connPanel.Controls.Add(_btnHostLan);

            _cmbLanRooms = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDown,
                BackColor = Color.FromArgb(34, 29, 52),
                ForeColor = Color.FromArgb(235, 235, 248),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.4f),
                Bounds = new Rectangle(256, 38, 226, 24),
                Text = "Tự tìm phòng LAN hoặc nhập IP:Port..."
            };
            _connPanel.Controls.Add(_cmbLanRooms);

            _btnJoinLan = MakeBtn("Vào LAN", new Point(486, 37), new Size(76, 26), Color.FromArgb(44, 92, 125));
            _btnJoinLan.Click += delegate { OnJoinLanClicked(); };
            _connPanel.Controls.Add(_btnJoinLan);

            _lblConnStatus = new Label
            {
                Font = new Font("Segoe UI", 8.0f, FontStyle.Bold),
                ForeColor = Color.FromArgb(255, 215, 95),
                Location = new Point(10, 68),
                AutoSize = true
            };
            _connPanel.Controls.Add(_lblConnStatus);
            Controls.Add(_connPanel);

            // 4. PvP Arena Controls Bar (Peace/PvP Toggle + Auto-PK Toggle + Reset HP)
            _pvpBar = new Panel { BackColor = Color.FromArgb(27, 20, 38) };

            _btnTogglePvp = MakeBtn("", new Point(8, 5), new Size(220, 30), Color.FromArgb(132, 40, 36));
            _btnTogglePvp.Click += delegate { _room.SetRoomPvpMode(!_room.PvpEnabled); };
            _pvpBar.Controls.Add(_btnTogglePvp);

            _btnToggleAutoPk = MakeBtn("", new Point(234, 5), new Size(242, 30), Color.FromArgb(52, 44, 78));
            _btnToggleAutoPk.Click += delegate
            {
                if (!_room.PvpEnabled) _room.SetRoomPvpMode(true);
                _room.AutoPkEnabled = !_room.AutoPkEnabled;
                RefreshAllRoomUi();
            };
            _pvpBar.Controls.Add(_btnToggleAutoPk);

            _btnResetScores = MakeBtn("♥ Hồi Đầy Máu & Reset Tỷ Số", new Point(482, 5), new Size(192, 30), Color.FromArgb(42, 78, 64));
            _btnResetScores.Click += delegate { _room.ResetAllHpAndScores(); };
            _pvpBar.Controls.Add(_btnResetScores);
            Controls.Add(_pvpBar);

            // 5. Live Roster & Scoreboard
            _rosterContainer = new Panel { BackColor = Color.FromArgb(21, 17, 32) };
            _lblRosterHeader = new Label
            {
                UseMnemonic = false,
                Text = "★ RỒNG TRONG PHÒNG & BẢNG XẾP HẠNG CHIẾN ĐẤU",
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(255, 215, 90),
                Location = new Point(8, 6),
                AutoSize = true
            };
            _rosterContainer.Controls.Add(_lblRosterHeader);

            _lstRoster = new ListBox
            {
                BackColor = Color.FromArgb(15, 12, 24),
                ForeColor = Color.FromArgb(240, 236, 250),
                BorderStyle = BorderStyle.FixedSingle,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 42,
                IntegralHeight = false
            };
            _lstRoster.DrawItem += OnDrawRosterItem;
            _rosterContainer.Controls.Add(_lstRoster);
            Controls.Add(_rosterContainer);

            // 6. Real-Time Room Chat Panel
            _chatContainer = new Panel { BackColor = Color.FromArgb(21, 17, 32) };
            _lblChatHeader = new Label
            {
                Text = "★ PHÒNG CHAT TRỰC TIẾP (Hiện bong bóng lời thoại trên đầu Rồng!)",
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(115, 238, 255),
                Location = new Point(8, 6),
                AutoSize = true
            };
            _chatContainer.Controls.Add(_lblChatHeader);

            _lstChat = new ListBox
            {
                BackColor = Color.FromArgb(14, 11, 22),
                ForeColor = Color.FromArgb(236, 232, 248),
                BorderStyle = BorderStyle.FixedSingle,
                DrawMode = DrawMode.OwnerDrawVariable,
                IntegralHeight = false,
                SelectionMode = SelectionMode.None
            };
            _lstChat.MeasureItem += OnMeasureChatItem;
            _lstChat.DrawItem += OnDrawChatItem;
            _chatContainer.Controls.Add(_lstChat);

            _txtChatInput = new TextBox
            {
                BackColor = Color.FromArgb(34, 28, 52),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.2f),
                MaxLength = 140
            };
            _txtChatInput.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Enter)
                {
                    ke.SuppressKeyPress = true;
                    SendCurrentChatInput();
                }
            };
            _chatContainer.Controls.Add(_txtChatInput);

            _btnSendChat = MakeBtn("Gửi Chat", new Point(0, 0), new Size(78, 27), Color.FromArgb(136, 86, 20));
            _btnSendChat.Click += delegate { SendCurrentChatInput(); };
            _chatContainer.Controls.Add(_btnSendChat);
            Controls.Add(_chatContainer);
        }

        private void ApplyLayout(bool reposition)
        {
            SuspendLayout();
            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();

            if (_compactMode)
            {
                // Compact Corner HUD Mode: Live Auto-PK + Roster + Live Room Chat!
                int W = 368;
                int H = 438;
                Size = new Size(W, H);
                if (reposition)
                {
                    Location = new Point(wa.Right - W - 56, Math.Max(wa.Top + 16, wa.Bottom - H - 16));
                }

                _lblTitle.Text = "★ PK & CHAT ONLINE";
                _btnOpenShop.Visible = false;
                _btnSwitchMascot.Visible = false;
                _btnCompactToggle.Text = "» Mở Rộng";
                _headerPanel.Bounds = new Rectangle(2, 2, W - 4, 36);
                _btnClose.Location = new Point(W - 40, 4);
                _btnCompactToggle.Size = new Size(94, 27);
                _btnCompactToggle.Location = new Point(W - 138, 4);

                _profilePanel.Visible = false;
                _connPanel.Visible = false;

                _pvpBar.Bounds = new Rectangle(6, 42, W - 12, 36);
                int half = (W - 24) / 2;
                _btnTogglePvp.Bounds = new Rectangle(4, 3, half, 29);
                _btnToggleAutoPk.Bounds = new Rectangle(8 + half, 3, half, 29);
                _btnResetScores.Visible = false;

                _rosterContainer.Bounds = new Rectangle(6, 82, W - 12, 118);
                _lstRoster.Bounds = new Rectangle(6, 25, W - 24, 88);

                _chatContainer.Bounds = new Rectangle(6, 204, W - 12, H - 210);
                _lblChatHeader.Text = "★ CHAT TRỰC TIẾP TRONG PHÒNG";
                int cw = _chatContainer.Width;
                int ch = _chatContainer.Height;
                _lstChat.Bounds = new Rectangle(6, 26, cw - 12, ch - 64);
                _txtChatInput.Bounds = new Rectangle(6, ch - 33, cw - 92, 26);
                _btnSendChat.Bounds = new Rectangle(cw - 82, ch - 34, 76, 27);
            }
            else
            {
                // Full Arena Studio Mode (784 x 566)
                int W = 784;
                int H = 566;
                Size = new Size(W, H);
                if (reposition)
                {
                    Location = new Point(wa.Left + (wa.Width - W) / 2, wa.Top + (wa.Height - H) / 2);
                }

                _lblTitle.Text = "★ ĐẤU TRƯỜNG LONG - PHƯỢNG & PHÒNG CHAT";
                _lblTitle.Font = new Font("Segoe UI", 9.3f, FontStyle.Bold);
                _btnOpenShop.Visible = true;
                _btnSwitchMascot.Visible = true;
                _btnCompactToggle.Text = "« Thu Gọn Góc";
                _headerPanel.Bounds = new Rectangle(2, 2, W - 4, 38);
                _btnClose.Location = new Point(W - 42, 5);
                _btnCompactToggle.Size = new Size(112, 28);
                _btnCompactToggle.Location = new Point(W - 158, 5);
                _btnOpenShop.Size = new Size(116, 28);
                _btnOpenShop.Location = new Point(W - 278, 5);
                _btnSwitchMascot.Size = new Size(126, 28);
                _btnSwitchMascot.Location = new Point(W - 408, 5);

                _profilePanel.Visible = true;
                _profilePanel.Bounds = new Rectangle(6, 42, W - 12, 36);

                _connPanel.Visible = true;
                _connPanel.Bounds = new Rectangle(6, 82, W - 12, 92);
                _btnLeaveRoom.Location = new Point(W - 114, 5);

                _pvpBar.Bounds = new Rectangle(6, 178, W - 12, 40);
                _btnTogglePvp.Bounds = new Rectangle(8, 5, 236, 30);
                _btnToggleAutoPk.Bounds = new Rectangle(250, 5, 272, 30);
                _btnResetScores.Visible = true;
                _btnResetScores.Bounds = new Rectangle(528, 5, W - 548, 30);

                int bodyTop = 222;
                int bodyH = H - bodyTop - 8;
                int leftW = 344;
                _rosterContainer.Bounds = new Rectangle(6, bodyTop, leftW, bodyH);
                _lstRoster.Bounds = new Rectangle(6, 26, leftW - 12, bodyH - 32);

                int rightX = leftW + 12;
                int rightW = W - rightX - 6;
                _chatContainer.Bounds = new Rectangle(rightX, bodyTop, rightW, bodyH);
                _lblChatHeader.Text = "★ PHÒNG CHAT TRỰC TIẾP (Nổi lời thoại trên Rồng)";
                _lstChat.Bounds = new Rectangle(8, 26, rightW - 16, bodyH - 66);
                _txtChatInput.Bounds = new Rectangle(8, bodyH - 34, rightW - 98, 26);
                _btnSendChat.Bounds = new Rectangle(rightW - 86, bodyH - 35, 78, 28);
            }

            ResumeLayout(true);
            Invalidate();
        }

        private void SaveNickIfEdited()
        {
            string clean = (_txtNickname.Text ?? "").Trim();
            if (clean.Length > 0 && clean != _state.PlayerNickname)
            {
                _state.PlayerNickname = clean;
                _state.Save();
            }
        }

        private void OnJoinLanClicked()
        {
            SaveNickIfEdited();
            int sel = _cmbLanRooms.SelectedIndex;
            if (sel >= 0 && sel < _cachedLanList.Count)
            {
                DiscoveredLanRoom r = _cachedLanList[sel];
                _txtRoomCode.Text = r.RoomCode;
                _room.JoinLanRoom(r.HostIp, r.TcpPort, r.RoomCode);
                return;
            }

            // Fallback manual "IP:Port" or "IP" entry
            string raw = (_cmbLanRooms.Text ?? "").Trim();
            if (raw.Length > 0 && !raw.StartsWith("Tự tìm") && !raw.StartsWith("Chưa thấy"))
            {
                string host = raw;
                int port = 29105;
                int colon = raw.IndexOf(':');
                if (colon > 0)
                {
                    host = raw.Substring(0, colon).Trim();
                    int.TryParse(raw.Substring(colon + 1).Trim(), out port);
                }
                string code = (_txtRoomCode.Text ?? "").Trim();
                if (code.Length == 0) code = "LAN";
                _room.JoinLanRoom(host, port, code);
            }
        }

        private void SendCurrentChatInput()
        {
            string msg = (_txtChatInput.Text ?? "").Trim();
            if (msg.Length == 0) return;
            _txtChatInput.Text = "";
            _room.SendChatMessage(msg);
        }

        public void PeriodicRefreshTick()
        {
            if (!Visible || IsDisposed) return;
            RefreshStatsAndRosterOnly();
            RefreshLanDropdown();
        }

        private void RefreshLanDropdown()
        {
            if (_cmbLanRooms.DroppedDown || _cmbLanRooms.Focused) return;
            List<DiscoveredLanRoom> found = _room.GetDiscoveredLanRooms();
            if (found.Count == 0 && _cachedLanList.Count == 0) return;

            _cachedLanList.Clear();
            _cachedLanList.AddRange(found);
            _cmbLanRooms.Items.Clear();
            for (int i = 0; i < found.Count; i++)
            {
                DiscoveredLanRoom r = found[i];
                _cmbLanRooms.Items.Add(string.Format("Phòng [{0}] của {1} ({2} người • {3}:{4})",
                    r.RoomCode, r.HostName, r.PlayerCount, r.HostIp, r.TcpPort));
            }
            if (found.Count > 0 && _cmbLanRooms.SelectedIndex < 0)
            {
                _cmbLanRooms.SelectedIndex = 0;
            }
        }

        public void RefreshAllRoomUi()
        {
            if (IsDisposed) return;
            _room.RecalculateLocalCombatStats(false);

            if (!string.IsNullOrEmpty(_room.RoomCode) && !_txtRoomCode.Focused)
                _txtRoomCode.Text = _room.RoomCode;

            _btnCopyCode.Text = "Copy Mã";
            _btnLeaveRoom.Enabled = _room.InRoom;
            _btnSwitchMascot.Text = (_state.ActiveMascot == MascotKind.Phoenix)
                ? ("Đang: Phượng " + _state.GetPhoenixStar() + "★")
                : ("Đang: Long " + _state.GetDragonStar() + "★");
            _btnSwitchMascot.BackColor = (_state.ActiveMascot == MascotKind.Phoenix)
                ? Color.FromArgb(156, 68, 18)
                : Color.FromArgb(38, 88, 72);

            int totalDragons = _room.InRoom ? (1 + _room.Peers.Count) : 1;
            _lblConnStatus.Text = _room.InRoom
                ? string.Format("● MÃ PHÒNG: [{0}]  •  {1}  •  Đang có {2} Linh Thú giao chiến",
                    _room.RoomCode, _room.ConnectionStatus, totalDragons)
                : "○ Chưa vào phòng — Bấm [+ Tạo Phòng 6 Số] gửi mã cho bạn bè hoặc chọn Phòng LAN!";
            _lblConnStatus.ForeColor = (_room.InRoom && _room.IsTransportConnected)
                ? Color.FromArgb(100, 250, 185)
                : Color.FromArgb(255, 212, 95);

            if (_room.PvpEnabled)
            {
                _btnTogglePvp.Text = _compactMode ? "⚔ Đang: ĐẤU PvP" : "⚔ Chế Độ: ĐẤU TRƯỜNG PvP";
                _btnTogglePvp.BackColor = Color.FromArgb(148, 42, 36);
            }
            else
            {
                _btnTogglePvp.Text = _compactMode ? "✓ Đang: HÒA BÌNH" : "✓ Chế Độ: HÒA BÌNH (Bay Cùng)";
                _btnTogglePvp.BackColor = Color.FromArgb(34, 96, 72);
            }

            if (_room.AutoPkEnabled)
            {
                _btnToggleAutoPk.Text = _compactMode ? "★ Auto-PK: BẬT" : "★ Tự Động Đánh (Auto-PK): BẬT";
                _btnToggleAutoPk.BackColor = Color.FromArgb(165, 98, 18);
            }
            else
            {
                _btnToggleAutoPk.Text = _compactMode ? "Auto-PK: TẮT" : "Tự Động Đánh (Auto-PK): TẮT";
                _btnToggleAutoPk.BackColor = Color.FromArgb(48, 42, 74);
            }

            RefreshStatsAndRosterOnly();
        }

        private void RefreshStatsAndRosterOnly()
        {
            DragonCombatStats s = _room.LocalStats;
            string passiveSuffix = (_state.ActiveMascot == MascotKind.Phoenix)
                ? (_room.LocalNirvanaReady
                    ? " • ★Niết Bàn"
                    : string.Format(" • NB {0:F0}s", Math.Ceiling(_room.LocalNirvanaCooldown)))
                : string.Format(" • ★Long Lân -{0}%", (int)Math.Round(s.DamageReduction * 100f));
            _lblMyCombatStats.Text = string.Format(
                "★ LC {0:N0} • ♥ {1:N0} HP • ⚔ {2:N0} Công • ★ {3:N0} Giáp • {4}% Bạo{5}",
                s.CombatPower, s.MaxHp, s.AttackPower, s.Defense, (int)Math.Round(s.CritChance * 100f), passiveSuffix);

            int myPStar = (_state.ActiveMascot == MascotKind.Phoenix) ? _state.GetPhoenixStar() : 0;
            int myDStar = _state.GetDragonStar();
            List<RosterRowData> rows = new List<RosterRowData>();
            rows.Add(new RosterRowData
            {
                IsSelf = true,
                Name = _state.PlayerNickname + " (Bạn)",
                Level = _state.GetCurrentLevel(),
                DragonStar = myDStar,
                PhoenixStar = myPStar,
                NirvanaReady = _room.LocalNirvanaReady,
                CombatPower = s.CombatPower,
                CurHp = _room.LocalHp,
                MaxHp = _room.LocalMaxHp,
                Kills = _room.LocalKills,
                Deaths = _room.LocalDeaths,
                Accent = myPStar > 0 ? Color.FromArgb(255, 205, 85) : Color.FromArgb(95, 245, 185)
            });

            foreach (RemoteDragonPeer p in _room.Peers.Values)
            {
                rows.Add(new RosterRowData
                {
                    IsSelf = false,
                    Name = p.Nickname,
                    Level = p.Level,
                    DragonStar = p.DragonStar > 0 ? p.DragonStar : DragonCatalog.StarForLevel(p.Level),
                    PhoenixStar = p.PhoenixStar,
                    NirvanaReady = p.NirvanaReady,
                    CombatPower = p.Stats.CombatPower,
                    CurHp = p.CurrentHp,
                    MaxHp = Math.Max(1, p.MaxHp),
                    Kills = p.Kills,
                    Deaths = p.Deaths,
                    Accent = p.PhoenixStar > 0
                        ? PhoenixCatalog.Get(p.PhoenixStar).Look.PrimaryColor
                        : CombatStatsCalculator.GetRealmForLevel(p.Level, p.DragonStar).PrimaryColor
                });
            }

            _lstRoster.BeginUpdate();
            while (_lstRoster.Items.Count > rows.Count) _lstRoster.Items.RemoveAt(_lstRoster.Items.Count - 1);
            for (int i = 0; i < rows.Count; i++)
            {
                if (i < _lstRoster.Items.Count) _lstRoster.Items[i] = rows[i];
                else _lstRoster.Items.Add(rows[i]);
            }
            _lstRoster.EndUpdate();
        }

        private sealed class RosterRowData
        {
            public bool IsSelf;
            public string Name;
            public int Level;
            public int DragonStar;
            public int PhoenixStar;
            public bool NirvanaReady;
            public int CombatPower;
            public int CurHp;
            public int MaxHp;
            public int Kills;
            public int Deaths;
            public Color Accent;
        }

        private void OnDrawRosterItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _lstRoster.Items.Count) return;
            RosterRowData r = _lstRoster.Items[e.Index] as RosterRowData;
            if (r == null) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rc = e.Bounds;

            Color bg = r.IsSelf ? Color.FromArgb(26, 38, 36) : Color.FromArgb(24, 20, 36);
            using (SolidBrush bBg = new SolidBrush(bg))
            using (Pen pSep = new Pen(Color.FromArgb(48, 42, 68), 1f))
            {
                g.FillRectangle(bBg, rc);
                g.DrawLine(pSep, rc.Left + 4, rc.Bottom - 1, rc.Right - 4, rc.Bottom - 1);
            }

            using (Font fName = new Font("Segoe UI", 7.6f, FontStyle.Bold))
            using (Font fSub = new Font("Segoe UI", 7.2f, FontStyle.Bold))
            using (SolidBrush bName = new SolidBrush(r.Accent))
            using (SolidBrush bScore = new SolidBrush(Color.FromArgb(255, 220, 110)))
            {
                string kd = string.Format("Hạ {0} / Bại {1}", r.Kills, r.Deaths);
                SizeF ksz = g.MeasureString(kd, fSub);
                float kdLeft = rc.Right - ksz.Width - 8f;
                g.DrawString(kd, fSub, bScore, kdLeft, rc.Top + 5);

                string rankTag = (r.PhoenixStar > 0)
                    ? ("Phượng " + r.PhoenixStar + "★" + (r.NirvanaReady ? "•NB" : ""))
                    : ("Long " + Math.Max(1, r.DragonStar) + "★•Lv." + r.Level);
                StringFormat sfClip = new StringFormat(StringFormatFlags.NoWrap);
                sfClip.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(string.Format("[{0}] {1} • LC {2:N0}", rankTag, r.Name, r.CombatPower),
                    fName, bName, new RectangleF(rc.Left + 7f, rc.Top + 4.5f, Math.Max(80f, kdLeft - rc.Left - 12f), 17f), sfClip);
            }

            // Mini HP Bar inside Roster Row
            float bx = rc.Left + 8;
            float by = rc.Top + 24;
            float bw = rc.Width - 16;
            float bh = 11f;
            float frac = Math.Max(0f, Math.Min(1f, (float)r.CurHp / Math.Max(1f, (float)r.MaxHp)));

            using (SolidBrush bTrack = new SolidBrush(Color.FromArgb(42, 34, 58)))
            using (SolidBrush bFill = new SolidBrush(r.IsSelf ? Color.FromArgb(48, 210, 138) : Color.FromArgb(228, 72, 62)))
            using (Font fHp = new Font("Segoe UI", 6.5f, FontStyle.Bold))
            using (SolidBrush bTxt = new SolidBrush(Color.White))
            {
                g.FillRectangle(bTrack, bx, by, bw, bh);
                g.FillRectangle(bFill, bx, by, Math.Max(3f, bw * frac), bh);
                StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(string.Format("{0:N0} / {1:N0} HP", r.CurHp, r.MaxHp), fHp, bTxt, new RectangleF(bx, by - 0.5f, bw, bh + 1f), sf);
            }
        }

        private void RebuildFullChatLog()
        {
            _lstChat.Items.Clear();
            if (_room.ChatMessages.Count == 0)
            {
                AppendSingleChatLine(new RoomChatMessage
                {
                    TimeLocal = DateTime.Now,
                    SenderName = "Hệ Thống",
                    Text = "Chào mừng đến Đấu Trường Thần Long! Hãy tạo Mã Phòng 6 Số gửi bạn bè để cùng bay trên màn hình, chat trực tiếp & tỷ thí PvP theo sức mạnh Skin/Giáp!",
                    NameColor = Color.FromArgb(255, 215, 95),
                    IsSystemOrKillFeed = true
                });
                return;
            }
            for (int i = 0; i < _room.ChatMessages.Count; i++)
            {
                AppendSingleChatLine(_room.ChatMessages[i]);
            }
        }

        private void AppendSingleChatLine(RoomChatMessage m)
        {
            if (_lstChat.IsDisposed) return;
            _lstChat.Items.Add(m);
            if (_lstChat.Items.Count > 120) _lstChat.Items.RemoveAt(0);
            _lstChat.TopIndex = Math.Max(0, _lstChat.Items.Count - 1);
        }

        private void OnMeasureChatItem(object sender, MeasureItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _lstChat.Items.Count) return;
            RoomChatMessage m = _lstChat.Items[e.Index] as RoomChatMessage;
            if (m == null) { e.ItemHeight = 22; return; }

            int availW = Math.Max(160, _lstChat.ClientSize.Width - 16);
            string full = m.IsSystemOrKillFeed
                ? ("[" + m.TimeLocal.ToString("HH:mm") + "] " + m.Text)
                : ("[" + m.TimeLocal.ToString("HH:mm") + "] " + m.SenderName + ": " + m.Text);
            using (Font f = new Font("Segoe UI", 8.6f, m.IsSystemOrKillFeed ? FontStyle.Bold : FontStyle.Regular))
            {
                SizeF sz = e.Graphics.MeasureString(full, f, availW);
                e.ItemHeight = Math.Max(22, (int)Math.Ceiling(sz.Height) + 8);
            }
        }

        private void OnDrawChatItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _lstChat.Items.Count) return;
            RoomChatMessage m = _lstChat.Items[e.Index] as RoomChatMessage;
            if (m == null) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Rectangle rc = e.Bounds;

            Color rowBg = m.IsSystemOrKillFeed ? Color.FromArgb(22, 18, 34) : ((e.Index % 2 == 0) ? Color.FromArgb(16, 13, 25) : Color.FromArgb(19, 15, 29));
            using (SolidBrush bBg = new SolidBrush(rowBg))
            {
                g.FillRectangle(bBg, rc);
            }

            RectangleF textRc = new RectangleF(rc.Left + 6f, rc.Top + 3f, Math.Max(80f, rc.Width - 12f), rc.Height - 4f);
            string timePrefix = "[" + m.TimeLocal.ToString("HH:mm") + "] ";

            if (m.IsSystemOrKillFeed)
            {
                using (Font fSys = new Font("Segoe UI", 8.5f, FontStyle.Bold))
                using (SolidBrush bSys = new SolidBrush(m.NameColor))
                {
                    g.DrawString(timePrefix + m.Text, fSys, bSys, textRc);
                }
            }
            else
            {
                using (Font fBold = new Font("Segoe UI", 8.6f, FontStyle.Bold))
                using (Font fBody = new Font("Segoe UI", 8.6f, FontStyle.Regular))
                using (SolidBrush bTime = new SolidBrush(Color.FromArgb(130, 124, 155)))
                using (SolidBrush bName = new SolidBrush(m.NameColor))
                using (SolidBrush bMsg = new SolidBrush(Color.FromArgb(245, 242, 255)))
                {
                    SizeF tSz = g.MeasureString(timePrefix, fBody);
                    g.DrawString(timePrefix, fBody, bTime, textRc.X, textRc.Y);

                    string namePart = m.SenderName + ": ";
                    SizeF nSz = g.MeasureString(namePart, fBold);
                    g.DrawString(namePart, fBold, bName, textRc.X + tSz.Width - 3f, textRc.Y);

                    float msgX = textRc.X + tSz.Width + nSz.Width - 6f;
                    if (msgX < textRc.Right - 65f)
                    {
                        g.DrawString(m.Text, fBody, bMsg, new RectangleF(msgX, textRc.Y, textRc.Right - msgX, textRc.Height));
                    }
                    else
                    {
                        g.DrawString(m.Text, fBody, bMsg, new RectangleF(textRc.X + 8f, textRc.Y + 16f, textRc.Width - 8f, textRc.Height - 16f));
                    }
                }
            }
        }

        private static Button MakeBtn(string text, Point loc, Size sz, Color bg)
        {
            Button b = new Button();
            b.UseMnemonic = false;
            b.Text = text;
            b.Location = loc;
            b.Size = sz;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(135, 255, 212, 95);
            b.BackColor = bg;
            b.ForeColor = Color.White;
            b.Font = new Font("Segoe UI", 8.1f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            return b;
        }

        private void OnHdrDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                NativeMethods.POINT pt;
                NativeMethods.GetCursorPos(out pt);
                _dragScreenStart = new Point(pt.X, pt.Y);
                _dragFormStart = Location;
            }
        }

        private void OnHdrMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);
            Location = new Point(_dragFormStart.X + (pt.X - _dragScreenStart.X), _dragFormStart.Y + (pt.Y - _dragScreenStart.Y));
        }

        private void OnHdrUp(object sender, MouseEventArgs e)
        {
            _dragging = false;
        }
    }
}
