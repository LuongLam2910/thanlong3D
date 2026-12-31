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
        public static DragonAssetBundle Assets;

        // The bar grows as the mascot does: 10 % every ten levels.
        public static float BarWidth(int level) { return 126f * MascotCatalog.Growth(level); }

        public static void DrawDragonOverheadHud(
            Graphics g,
            float headLocalX, float headLocalY, float scale,
            string nickname, int level, int combatPower,
            bool isLocalPlayer, bool showHpBar,
            int curHp, int maxHp, float respawnTimer, float hitFlashTimer, float invulnTimer,
            string speechText, float speechTimer,
            int phoenixStar = 0, bool nirvanaReady = false, float nirvanaCooldown = 0f,
            int dragonStar = 0, float headRoom = 0f, float shield = 0f)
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
                float barW = BarWidth(level);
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
                        // The shield lies on top of the health; together they never leave the bar.
                        float whole = Math.Max(1f, Math.Max((float)maxHp, curHp + shield));
                        float hpFrac = Math.Max(0f, Math.Min(1f, curHp / whole));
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
                        if (shield >= 1f)
                            using (SolidBrush white = new SolidBrush(Color.FromArgb(225, 214, 230, 250)))
                                g.FillRectangle(white, bx + barW * hpFrac, by + 1f, Math.Min(barW * (1f - hpFrac), barW * shield / whole), barH - 2f);

                        // One notch for every 10,000, a stronger one for every 50,000: more health, more parts.
                        using (Pen notchPen = new Pen(Color.FromArgb(75, 0, 0, 0), 1f))
                        using (Pen strongPen = new Pen(Color.FromArgb(150, 0, 0, 0), 1.4f))
                        {
                            for (int k = 1; k * 10000f < whole; k++)
                            {
                                float nx = bx + barW * (k * 10000f / whole);
                                g.DrawLine(k % 5 == 0 ? strongPen : notchPen, nx, by + 1f, nx, by + barH - 1f);
                            }
                        }

                        string hpStr = shield >= 1f ? string.Format("{0:N0} (+{1:N0})", curHp, shield) : string.Format("{0:N0} / {1:N0}", curHp, maxHp);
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
                        ? "Niết Bàn"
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
                : (new string('★', effDStar) + new string('☆', Math.Max(0, DragonCatalog.MaxStar - effDStar)));
            rankPrefix += " Lv." + level;
            string tagText = string.Format("{0}  {1} • Lực chiến {2:N0}", rankPrefix, nickname, combatPower);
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

            // 4. Live 3D Speech Bubble when player chats or sends a TikTok GIF / Sticker in the Room!
            if (speechTimer > 0.05f && !string.IsNullOrEmpty(speechText))
            {
                float alphaFrac = Math.Min(1f, speechTimer * 1.4f);
                int ba = (int)Math.Round(242 * alphaFrac);

                string gifUrl;
                bool isRemoteSticker = false;
                DragonStickerDef stickerDef = null;
                bool isGif = OnlineGifService.TryParseMedia(speechText, out gifUrl, out isRemoteSticker);
                bool isSticker = !isGif && DragonStickerBook.TryParse(speechText, out stickerDef);

                if (isGif || (isSticker && Assets != null))
                {
                    bool transparentMode = isSticker || isRemoteSticker;
                    float bw = transparentMode ? 94f : 96f, bh = transparentMode ? 94f : 84f;
                    float bx = headLocalX - bw * 0.5f;
                    float by = anchorY - bh - 6f;

                    if (transparentMode)
                    {
                        UiKit.DrawSoftGlow(g, bx - 6f, by - 6f, bw + 12f, bh + 12f, Color.FromArgb(Math.Min(110, ba / 2), 56, 226, 255));
                        Rectangle mediaRc = new Rectangle((int)Math.Round(bx + 3f), (int)Math.Round(by + 3f), (int)Math.Round(bw - 6f), (int)Math.Round(bh - 6f));
                        if (isGif)
                        {
                            AnimatedGifReel reel = OnlineGifService.GetOrLoadReel(gifUrl, 114);
                            Bitmap frame = reel != null ? reel.FrameAt(OnlineGifService.NowTickMs) : null;
                            if (frame != null)
                            {
                                float sc = Math.Min((float)mediaRc.Width / frame.Width, (float)mediaRc.Height / frame.Height);
                                float dw = frame.Width * sc, dh = frame.Height * sc;
                                g.DrawImage(frame, mediaRc.X + (mediaRc.Width - dw) * 0.5f, mediaRc.Y + (mediaRc.Height - dh) * 0.5f, dw, dh);
                            }
                        }
                        else
                        {
                            DragonStickerBook.DrawAnimated(g, Assets, stickerDef, mediaRc, DragonStickerBook.CurrentTick);
                        }
                        return;
                    }

                    using (GraphicsPath bPath = UiDraw.RoundRect(bx, by, bw, bh, 11f))
                    using (SolidBrush bFill = new SolidBrush(Color.FromArgb(ba, 16, 20, 38)))
                    using (Pen bRim = new Pen(Color.FromArgb(ba, 56, 226, 255), 1.7f))
                    {
                        g.FillPath(bFill, bPath);
                        g.DrawPath(bRim, bPath);
                        PointF[] tail = new PointF[]
                        {
                            new PointF(headLocalX - 6f, by + bh - 1f),
                            new PointF(headLocalX + 6f, by + bh - 1f),
                            new PointF(headLocalX, by + bh + 7f)
                        };
                        g.FillPolygon(bFill, tail);
                        g.DrawLine(bRim, tail[0], tail[2]);
                        g.DrawLine(bRim, tail[1], tail[2]);

                        Rectangle mediaRc = new Rectangle((int)Math.Round(bx + 4f), (int)Math.Round(by + 4f), (int)Math.Round(bw - 8f), (int)Math.Round(bh - 8f));
                        AnimatedGifReel reel = OnlineGifService.GetOrLoadReel(gifUrl, 114);
                        Bitmap frame = reel != null ? reel.FrameAt(OnlineGifService.NowTickMs) : null;
                        if (frame != null)
                        {
                            GraphicsState st = g.Save();
                            using (GraphicsPath clip = UiDraw.RoundRect(mediaRc.X, mediaRc.Y, mediaRc.Width, mediaRc.Height, 8f))
                            {
                                g.SetClip(clip);
                                float sc = Math.Max((float)mediaRc.Width / frame.Width, (float)mediaRc.Height / frame.Height);
                                float dw = frame.Width * sc, dh = frame.Height * sc;
                                g.DrawImage(frame, mediaRc.X + (mediaRc.Width - dw) * 0.5f, mediaRc.Y + (mediaRc.Height - dh) * 0.5f, dw, dh);
                            }
                            g.Restore(st);
                        }
                        else
                        {
                            using (Font fg = new Font("Segoe UI", 8f, FontStyle.Bold))
                            using (SolidBrush bg = new SolidBrush(Color.FromArgb(ba, 56, 226, 255)))
                            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                                g.DrawString("GIF...", fg, bg, mediaRc, sf);
                        }
                    }
                    return;
                }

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
    // PEOPLE IN THE ROOM: PICTURE, STRENGTH, HEALTH AND SCORE
    // =========================================================================
    internal sealed class RoomPeopleList : DarkScroll
    {
        public sealed class Row
        {
            public string Uid;              // null: the user
            public string Name;
            public string Below;
            public MascotKind Kind;
            public int Star;
            public int Hp;
            public int MaxHp;
            public int Kills;
            public int Deaths;
            public string Action;           // text of its button, or null
            public bool ActionDone;
        }

        private readonly MascotAvatars _avatars;
        private List<Row> _rows = new List<Row>();

        public event Action<string> ActionClicked;

        public RoomPeopleList(MascotAvatars avatars)
        {
            _avatars = avatars;
            BackColor = Color.FromArgb(18, 15, 29);
            AccessibleName = "Người trong phòng";
        }

        private static int RowH { get { return UiKit.U(68); } }

        public void SetRows(List<Row> rows)
        {
            _rows = rows;
            ContentHeight = rows.Count * RowH + UiKit.U(6);
            Invalidate();
        }

        private Rectangle ActionBox(int y)
        {
            return new Rectangle(Width - UiKit.U(96), y + UiKit.U(34), UiKit.U(82), UiKit.U(25));
        }

        protected override void PaintContent(Graphics g, int y)
        {
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            y += UiKit.U(3);
            foreach (Row r in _rows)
            {
                bool me = r.Uid == null;
                Rectangle row = new Rectangle(UiKit.U(5), y + UiKit.U(2), Width - UiKit.U(14), RowH - UiKit.U(4));
                Color fill = me ? Color.FromArgb(26, 44, 46) : UiKit.Card;
                Color rim = me ? Color.FromArgb(135, 88, 232, 164) : Color.FromArgb(95, 76, 66, 112);
                UiKit.PaintCard(g, row, UiKit.U(9), fill, rim, 1f);
                _avatars.Draw(g, UiKit.U(13), y + UiKit.U(13), UiKit.U(42), r.Kind, r.Star, false);

                int left = UiKit.U(64), right = Width - UiKit.U(18);
                string score = "Thắng " + r.Kills + " · Thua " + r.Deaths;
                int sw = TextRenderer.MeasureText(g, score, UiKit.Text(11f, true), Size.Empty, TextFormatFlags.NoPadding).Width;
                TextRenderer.DrawText(g, score, UiKit.Text(11f, true), new Point(right - sw, y + UiKit.U(9)), UiKit.Gold, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, r.Name, UiKit.Text(13f, true), new Rectangle(left, y + UiKit.U(7), right - sw - left - UiKit.U(8), UiKit.U(20)), UiKit.White, flags);
                int textRight = r.Action == null ? right : ActionBox(y).X - UiKit.U(8);
                TextRenderer.DrawText(g, r.Below, UiKit.Text(11f), new Rectangle(left, y + UiKit.U(26), textRight - left, UiKit.U(16)), UiKit.Quiet, flags);

                Rectangle bar = new Rectangle(left, y + UiKit.U(44), Math.Max(40, textRight - left), UiKit.U(14));
                UiKit.FillRound(g, bar, bar.Height / 2f, Color.FromArgb(46, 40, 68));
                float part = Math.Max(0f, Math.Min(1f, r.Hp / (float)Math.Max(1, r.MaxHp)));
                if (part > 0f)
                {
                    Rectangle hpFill = new Rectangle(bar.X, bar.Y, Math.Max(bar.Height, (int)(bar.Width * part)), bar.Height);
                    UiKit.FillRound(g, hpFill, bar.Height / 2f, me ? Color.FromArgb(32, 152, 102) : Color.FromArgb(196, 56, 54));
                }
                UiKit.StrokeRound(g, bar, bar.Height / 2f, Color.FromArgb(75, 255, 255, 255), 1f);
                TextRenderer.DrawText(g, string.Format("{0:N0} / {1:N0}", r.Hp, r.MaxHp), UiKit.Text(11f, true), bar, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                if (r.Action != null)
                {
                    Rectangle a = ActionBox(y);
                    Color back = r.ActionDone ? UiKit.Panel : a.Contains(Mouse) ? UiKit.Mix(UiKit.Go, Color.White, 0.14f) : UiKit.Go;
                    UiKit.FillRound(g, a, UiKit.U(6), back);
                    if (!r.ActionDone) UiKit.StrokeRound(g, a, UiKit.U(6), Color.FromArgb(140, 120, 255, 190), 1f);
                    TextRenderer.DrawText(g, r.Action, UiKit.Text(11f, true), a, r.ActionDone ? UiKit.Quiet : Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                y += RowH;
            }
        }

        private Row OnAction(Point p)
        {
            int inside = p.Y + Scroll - UiKit.U(3), i = inside / RowH;
            if (inside < 0 || i >= _rows.Count) return null;
            Row r = _rows[i];
            return r.Action != null && !r.ActionDone && ActionBox(i * RowH + UiKit.U(3)).Contains(p.X, p.Y + Scroll) ? r : null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = OnAction(e.Location) != null ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnPressed(MouseEventArgs e)
        {
            Row r = e.Button == MouseButtons.Left ? OnAction(e.Location) : null;
            if (r != null && ActionClicked != null) ActionClicked(r.Uid);
        }
    }

    // =========================================================================
    // WHAT IS SAID AND WHAT HAPPENS IN THE ROOM (LIVE TIKTOK GIFS + PHOTOS!)
    // =========================================================================
    internal sealed class RoomChatView : DarkScroll
    {
        private sealed class Piece
        {
            public RoomChatMessage Message;
            public int Y;
            public int Height;
            public Rectangle Card;
            public Rectangle MediaBox;      // relative to Card
            public string GifUrl;
            public bool IsRemoteSticker;
            public DragonStickerDef Sticker;
            public bool IsImage;
            public bool NaturalLoaded;
        }

        private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
        private readonly DragonAssetBundle _assets;
        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly Timer _animTimer;
        private List<RoomChatMessage> _messages = new List<RoomChatMessage>();
        private bool _hasAnimated;

        public string WhenEmpty = "";

        public RoomChatView(DragonAssetBundle assets)
        {
            _assets = assets;
            BackColor = Color.FromArgb(17, 14, 27);
            AccessibleName = "Trò chuyện trong phòng";

            _animTimer = new Timer { Interval = 55 };
            _animTimer.Tick += delegate
            {
                if (Visible && _hasAnimated) Invalidate();
            };
            VisibleChanged += delegate { _animTimer.Enabled = Visible && _hasAnimated; };
            OnlineGifService.MediaUpdated += OnMediaUpdated;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                OnlineGifService.MediaUpdated -= OnMediaUpdated;
                _animTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        private void OnMediaUpdated()
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action(OnMediaUpdated)); } catch { }
                return;
            }
            bool needRelayout = false;
            foreach (Piece p in _pieces)
            {
                if (p.GifUrl != null && !p.NaturalLoaded)
                {
                    AnimatedGifReel reel = OnlineGifService.GetOrLoadReel(p.GifUrl, 196);
                    if (reel != null && reel.Frames != null && reel.Frames.Length > 0)
                    {
                        needRelayout = true;
                        break;
                    }
                }
            }
            if (needRelayout)
            {
                bool follow = IsAtEnd;
                Arrange();
                if (follow) Scroll = MaxScroll;
            }
            if (Visible) Invalidate();
        }

        public void Show(List<RoomChatMessage> messages)
        {
            bool follow = IsAtEnd;
            _messages = messages;
            Arrange();
            if (follow) Scroll = MaxScroll;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            bool follow = IsAtEnd;
            Arrange();
            if (follow) Scroll = MaxScroll;
        }

        private void Arrange()
        {
            _pieces.Clear();
            _hasAnimated = false;
            int y = UiKit.U(6);
            int cardLeft = UiKit.U(6), cardW = Math.Max(UiKit.U(120), Width - UiKit.U(16));
            int bodyW = Math.Max(UiKit.U(80), cardW - UiKit.U(20));

            foreach (RoomChatMessage m in _messages)
            {
                Piece p = new Piece { Message = m, Y = y };
                if (m.IsSystemOrKillFeed)
                {
                    int th = TextRenderer.MeasureText(m.Text, UiKit.Text(12f), new Size(bodyW - UiKit.U(36), int.MaxValue), Wrap).Height;
                    int ch = Math.Max(UiKit.U(24), th + UiKit.U(10));
                    p.Card = new Rectangle(cardLeft, y, cardW, ch);
                    p.Height = ch;
                    y += ch + UiKit.U(5);
                }
                else
                {
                    int headH = UiKit.U(22);
                    DragonStickerDef st = null;
                    string gifUrl = null;

                    if (!string.IsNullOrEmpty(m.ImageBase64))
                    {
                        p.IsImage = true;
                        ChatImageCache.Entry img = ChatImageCache.Get(m.ImageId ?? "rmimg", m.ImageBase64, Math.Min(bodyW, UiKit.U(216)), UiKit.U(156));
                        int iw = img != null ? img.ThumbSize.Width : UiKit.U(164);
                        int ih = img != null ? img.ThumbSize.Height : UiKit.U(110);
                        p.MediaBox = new Rectangle(UiKit.U(10), headH + UiKit.U(2), iw, ih);
                        int ch = headH + ih + UiKit.U(10);
                        p.Card = new Rectangle(cardLeft, y, cardW, ch);
                        p.Height = ch;
                    }
                    else if (OnlineGifService.TryParseMedia(m.Text, out gifUrl, out p.IsRemoteSticker))
                    {
                        p.GifUrl = gifUrl;
                        _hasAnimated = true;
                        AnimatedGifReel reel = OnlineGifService.GetOrLoadReel(gifUrl, 210);
                        Size gsz = ChatView.FitGifBox(gifUrl, p.IsRemoteSticker, reel, Math.Min(bodyW, UiKit.U(206)), UiKit.U(152), out p.NaturalLoaded);
                        p.MediaBox = new Rectangle(UiKit.U(10), headH + UiKit.U(2), gsz.Width, gsz.Height);
                        int ch = headH + gsz.Height + UiKit.U(10);
                        p.Card = new Rectangle(cardLeft, y, cardW, ch);
                        p.Height = ch;
                    }
                    else if (DragonStickerBook.TryParse(m.Text, out st))
                    {
                        p.Sticker = st;
                        _hasAnimated = true;
                        int sq = UiKit.U(98);
                        p.MediaBox = new Rectangle(UiKit.U(10), headH + UiKit.U(1), sq, sq);
                        int ch = headH + sq + UiKit.U(8);
                        p.Card = new Rectangle(cardLeft, y, cardW, ch);
                        p.Height = ch;
                    }
                    else
                    {
                        int th = TextRenderer.MeasureText(m.Text, UiKit.Text(13f), new Size(bodyW, int.MaxValue), Wrap).Height;
                        int ch = headH + th + UiKit.U(8);
                        p.Card = new Rectangle(cardLeft, y, cardW, ch);
                        p.Height = ch;
                    }
                    y += p.Height + UiKit.U(6);
                }
                _pieces.Add(p);
            }
            ContentHeight = y + UiKit.U(6);
            _animTimer.Enabled = Visible && _hasAnimated;
        }

        protected override void PaintContent(Graphics g, int top)
        {
            if (_pieces.Count == 0)
            {
                TextRenderer.DrawText(g, WhenEmpty, UiKit.Text(12.5f),
                    new Rectangle(UiKit.U(14), UiKit.U(12), Width - UiKit.U(28), Height - UiKit.U(20)),
                    UiKit.Quiet, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                return;
            }

            int nowMs = OnlineGifService.NowTickMs;
            int stickerTick = DragonStickerBook.CurrentTick;

            foreach (Piece p in _pieces)
            {
                Rectangle card = p.Card;
                card.Y += top;
                if (card.Y > Height) break;
                if (card.Bottom < 0) continue;

                RoomChatMessage m = p.Message;
                string ts = m.TimeLocal.ToString("HH:mm");

                if (m.IsSystemOrKillFeed)
                {
                    UiKit.FillRound(g, card, UiKit.U(7), Color.FromArgb(26, 22, 42));
                    UiKit.StrokeRound(g, card, UiKit.U(7), Color.FromArgb(75, 255, 208, 92), 1f);
                    TextRenderer.DrawText(g, ts, UiKit.Text(10.5f), new Point(card.X + UiKit.U(8), card.Y + UiKit.U(6)), UiKit.Quiet, TextFormatFlags.NoPadding);
                    TextRenderer.DrawText(g, m.Text, UiKit.Text(12f),
                        new Rectangle(card.X + UiKit.U(44), card.Y + UiKit.U(5), Math.Max(40, card.Width - UiKit.U(52)), card.Height - UiKit.U(8)),
                        UiKit.Mix(UiKit.Gold, Color.White, 0.15f), Wrap);
                    continue;
                }

                Color fill = m.IsMine ? Color.FromArgb(30, 38, 72) : Color.FromArgb(22, 27, 48);
                Color rim = m.IsMine ? Color.FromArgb(135, 96, 175, 255) : Color.FromArgb(95, 72, 84, 136);
                bool hoverMedia = (p.IsImage || p.GifUrl != null) && card.Contains(Mouse);
                if (hoverMedia) rim = UiKit.Cyan;
                UiKit.PaintCard(g, card, UiKit.U(10), fill, rim, hoverMedia ? 1.4f : 1f);

                int tw = TextRenderer.MeasureText(g, ts, UiKit.Text(10.5f), Size.Empty, TextFormatFlags.NoPadding).Width;
                TextRenderer.DrawText(g, ts, UiKit.Text(10.5f), new Point(card.Right - tw - UiKit.U(9), card.Y + UiKit.U(5)), UiKit.Quiet, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, m.SenderName, UiKit.Text(12.5f, true),
                    new Rectangle(card.X + UiKit.U(10), card.Y + UiKit.U(4), Math.Max(40, card.Width - tw - UiKit.U(26)), UiKit.U(18)),
                    m.NameColor, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

                if (p.IsImage)
                {
                    Rectangle mrc = new Rectangle(card.X + p.MediaBox.X, card.Y + p.MediaBox.Y, p.MediaBox.Width, p.MediaBox.Height);
                    ChatImageCache.Entry img = ChatImageCache.Get(m.ImageId ?? "rmimg", m.ImageBase64, mrc.Width, mrc.Height);
                    if (img != null && img.Thumb != null) g.DrawImage(img.Thumb, mrc);
                    else
                    {
                        UiKit.FillRound(g, mrc, UiKit.U(8), UiKit.Surface);
                        TextRenderer.DrawText(g, "Không đọc được ảnh", UiKit.Text(11.5f), mrc, UiKit.Quiet, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                }
                else if (p.GifUrl != null)
                {
                    Rectangle mrc = new Rectangle(card.X + p.MediaBox.X, card.Y + p.MediaBox.Y, p.MediaBox.Width, p.MediaBox.Height);
                    ChatView.DrawOnlineGifBox(g, p.GifUrl, p.IsRemoteSticker, mrc, nowMs);
                }
                else if (p.Sticker != null)
                {
                    Rectangle mrc = new Rectangle(card.X + p.MediaBox.X, card.Y + p.MediaBox.Y, p.MediaBox.Width, p.MediaBox.Height);
                    DragonStickerBook.DrawAnimated(g, _assets, p.Sticker, mrc, stickerTick);
                }
                else
                {
                    int bodyY = card.Y + UiKit.U(22);
                    TextRenderer.DrawText(g, m.Text, UiKit.Text(13f),
                        new Rectangle(card.X + UiKit.U(10), bodyY, Math.Max(40, card.Width - UiKit.U(20)), card.Bottom - bodyY - UiKit.U(4)),
                        UiKit.White, Wrap);
                }
            }
        }

        private Piece At(Point pt)
        {
            Point inside = new Point(pt.X, pt.Y + Scroll);
            return _pieces.Find(delegate(Piece x) { return !x.Message.IsSystemOrKillFeed && x.Card.Contains(inside); });
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Piece hit = At(e.Location);
            Cursor = (hit != null && (hit.IsImage || hit.GifUrl != null)) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnPressed(MouseEventArgs e)
        {
            Piece hit = At(e.Location);
            if (hit == null) return;
            RoomChatMessage m = hit.Message;

            if (e.Button == MouseButtons.Left)
            {
                if (hit.IsImage) ImagePreviewForm.ShowImage(FindForm(), m.ImageBase64, m.SenderName);
                else if (hit.GifUrl != null) ImagePreviewForm.ShowOnlineGif(FindForm(), hit.GifUrl, m.SenderName);
                return;
            }

            if (e.Button != MouseButtons.Right) return;
            ContextMenuStrip menu = UiKit.Menu();
            if (hit.IsImage)
            {
                menu.Items.Add("Xem ảnh lớn").Click += delegate { ImagePreviewForm.ShowImage(FindForm(), m.ImageBase64, m.SenderName); };
                menu.Items.Add("Sao chép ảnh").Click += delegate
                {
                    ChatImageCache.Entry ent = ChatImageCache.Get(m.ImageId ?? "rmimg", m.ImageBase64, 240, 180);
                    if (ent != null) ImagePreviewForm.CopyImage(ent.Full);
                };
                menu.Items.Add("Lưu ảnh...").Click += delegate
                {
                    ChatImageCache.Entry ent = ChatImageCache.Get(m.ImageId ?? "rmimg", m.ImageBase64, 240, 180);
                    if (ent != null) ImagePreviewForm.SaveImage(FindForm(), ent.Full);
                };
            }
            else if (hit.GifUrl != null)
            {
                menu.Items.Add("Phóng to GIF").Click += delegate { ImagePreviewForm.ShowOnlineGif(FindForm(), hit.GifUrl, m.SenderName); };
                menu.Items.Add("Sao chép liên kết GIF").Click += delegate { FriendsForm.Copy(hit.GifUrl); };
            }
            else
            {
                menu.Items.Add("Sao chép tin nhắn").Click += delegate { FriendsForm.Copy(m.Text); };
            }
            menu.Show(this, e.Location);
        }
    }

    // =========================================================================
    // THE ARENA WINDOW: ENTER A ROOM, FIGHT AND TALK. IT ALSO HAS A SMALL FORM FOR A CORNER.
    // =========================================================================
    internal sealed class MultiplayerLobbyForm : Form
    {
        private readonly DragonStateData _state;
        private readonly DragonRoomManager _room;
        private readonly FriendHub _hub;
        private readonly MascotAvatars _avatars;
        private StickerPickerPopup _gifPopup;
        private readonly HashSet<string> _asked = new HashSet<string>();     // people here who were sent a friend request
        private bool _compact;

        private readonly Panel _header = new Panel();
        private Label _title;
        private Button _btnTikTok;
        private Button _btnFriends;
        private Button _btnShop;
        private Button _btnCompact;
        private Button _btnClose;

        private readonly Panel _me = new Panel();
        private Label _nameLabel;
        private CueTextBox _name;
        private Button _btnName;
        private Button _btnMascot;
        private Label _stats;

        // Before a room is entered: one line for the Internet, one for the local network.
        private readonly Panel _enter = new Panel();
        private Button _btnCreate;
        private CueTextBox _code;
        private Button _btnJoin;
        private Label _codeHint;
        private Button _btnHostLan;
        private CueTextBox _address;
        private Button _btnJoinLan;
        private Button _btnFound;
        private List<DiscoveredLanRoom> _found = new List<DiscoveredLanRoom>();

        private readonly Panel _inside = new Panel();
        private Label _roomCode;
        private Label _status;
        private Button _btnCopy;
        private Button _btnInvite;
        private Button _btnLeave;

        private readonly Panel _fight = new Panel();
        private SwitchRow _pvp;
        private SwitchRow _auto;
        private Button _btnReset;

        private Label _peopleTitle;
        private RoomPeopleList _people;
        private Label _chatTitle;
        private RoomChatView _chat;
        private ChatComposerBar _composer;

        public event Action OpenShopRequested;
        public event Action OpenFriendsRequested;
        public event Action OpenTikTokRequested;
        public event Action SwitchMascotRequested;
        public event Action ProfileChanged;

        public MultiplayerLobbyForm(DragonStateData state, DragonRoomManager room, FriendHub hub, DragonAssetBundle assets, Icon appIcon)
        {
            _state = state;
            _room = room;
            _hub = hub;
            _avatars = new MascotAvatars(assets);

            Text = "Phòng đấu — Thần Long 3D";
            Icon = appIcon;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = UiKit.Back;
            ForeColor = UiKit.White;
            Font = UiKit.Text(13f);

            Build();
            Arrange(true);
            RefreshAllRoomUi();
            _chat.Show(_room.ChatMessages);

            _room.RoomUiChanged += SafeRefreshFromRoom;
            _room.ChatMessageAdded += SafeShowChat;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _room.RoomUiChanged -= SafeRefreshFromRoom;
                _room.ChatMessageAdded -= SafeShowChat;
                if (_gifPopup != null) _gifPopup.Dispose();
                _avatars.Dispose();
            }
            base.Dispose(disposing);
        }

        private void SafeRefreshFromRoom()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(RefreshAllRoomUi)); return; }
            RefreshAllRoomUi();
        }

        private void SafeShowChat(RoomChatMessage msg)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action<RoomChatMessage>(SafeShowChat), msg); return; }
            _chat.Show(_room.ChatMessages);
        }

        // ---------------------------------------------------------------------
        // Controls
        // ---------------------------------------------------------------------
        private static Button Add(Control to, string text, Color back, Action click, UiGlyph glyph = UiGlyph.None)
        {
            Button b = UiKit.Button(text, back, glyph);
            b.Click += delegate { click(); };
            to.Controls.Add(b);
            return b;
        }

        private static Label Add(Control to, Label label)
        {
            to.Controls.Add(label);
            return label;
        }

        private static void OnEnter(TextBox box, Action act)
        {
            box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = e.Handled = true;
                act();
            };
        }

        private void Build()
        {
            _header.BackColor = Color.FromArgb(26, 21, 40);
            _header.Paint += delegate(object s, PaintEventArgs e) { UiKit.PaintHeaderBar(e.Graphics, _header.ClientRectangle, UiKit.Gold); };
            _title = Add(_header, UiKit.Label("Phòng đấu & Phòng Chat", 15f, true, UiKit.Gold));
            _btnTikTok = Add(_header, "TikTok", UiKit.TikTokTone, delegate { if (OpenTikTokRequested != null) OpenTikTokRequested(); }, UiGlyph.TikTok);
            _btnFriends = Add(_header, "Bạn bè", UiKit.Plain, delegate { if (OpenFriendsRequested != null) OpenFriendsRequested(); }, UiGlyph.Friends);
            _btnShop = Add(_header, "Cửa hàng", UiKit.Plain, delegate { if (OpenShopRequested != null) OpenShopRequested(); }, UiGlyph.Shop);
            _btnCompact = Add(_header, "", UiKit.Plain, delegate { _compact = !_compact; Arrange(true); }, UiGlyph.Compact);
            _btnClose = Add(_header, "", UiKit.End, Hide, UiGlyph.Close);
            _btnClose.AccessibleName = "Đóng";
            UiKit.DragBy(this, _header, _title);
            Controls.Add(_header);

            foreach (Panel p in new Panel[] { _me, _enter, _inside, _fight })
            {
                Panel card = p;
                card.BackColor = UiKit.Panel;
                card.Paint += delegate(object s, PaintEventArgs e)
                {
                    UiKit.PaintCard(e.Graphics, card.ClientRectangle, UiKit.U(10), UiKit.Panel, UiKit.Line, 1f);
                };
                Controls.Add(card);
            }

            _nameLabel = Add(_me, UiKit.Label("Tên", 13f, true, UiKit.White));
            _name = UiKit.Box("Tên của bạn", FriendHub.MaxName);
            _name.Text = _state.PlayerNickname;
            OnEnter(_name, SaveName);
            _me.Controls.Add(_name);
            _btnName = Add(_me, "Lưu", UiKit.Go, SaveName);
            _name.TextChanged += delegate { ShowNameButton(); };
            _btnMascot = Add(_me, "", UiKit.Plain, ChooseMascot, UiGlyph.Dragon);
            _stats = Add(_me, UiKit.Label("", 12f, false, UiKit.Quiet));
            _stats.AutoEllipsis = true;

            Add(_enter, UiKit.Label("Qua Internet", 13f, true, UiKit.White)).Bounds = UiKit.R(12, 14, 100, 20);
            _btnCreate = Add(_enter, "Tạo phòng mới", UiKit.Main, delegate
            {
                SaveName();
                _room.HostOrJoinOnlineRoom(RoomKeys.NewCode(), true);
            }, UiGlyph.Plus);
            _code = UiKit.Box("Nhập mã phòng", 14);
            OnEnter(_code, JoinByCode);
            _enter.Controls.Add(_code);
            _btnJoin = Add(_enter, "Vào phòng", UiKit.Go, JoinByCode);
            _codeHint = Add(_enter, UiKit.Label("", 12f, false, UiKit.Quiet));
            Add(_enter, UiKit.Label("Cùng Wi-Fi", 13f, true, UiKit.White)).Bounds = UiKit.R(12, 50, 100, 20);
            _btnHostLan = Add(_enter, "Mở phòng LAN", UiKit.Plain, delegate { SaveName(); _room.HostLanRoom(); });
            _address = UiKit.Box("Địa chỉ IP của chủ phòng", 60);
            OnEnter(_address, JoinByAddress);
            _enter.Controls.Add(_address);
            _btnJoinLan = Add(_enter, "Vào phòng", UiKit.Go, JoinByAddress);
            _btnFound = Add(_enter, "", UiKit.Plain, ShowFoundRooms);

            _roomCode = Add(_inside, UiKit.Label("", 20f, true, UiKit.Cyan));
            _status = Add(_inside, UiKit.Label("", 12f, false, UiKit.Quiet));
            _status.AutoEllipsis = true;
            _btnCopy = Add(_inside, "Sao chép mã", UiKit.Plain, delegate { FriendsForm.Copy(_room.RoomCode); _btnCopy.Text = "✓ Đã sao chép"; }, UiGlyph.Copy);
            _btnInvite = Add(_inside, "Mời bạn bè ▾", UiKit.Main, InviteFriends, UiGlyph.Friends);
            _btnLeave = Add(_inside, "Rời phòng", UiKit.End, delegate { _room.LeaveRoom(true); });

            _pvp = new SwitchRow("Cho phép đánh nhau (PvP)");
            _pvp.Toggled += delegate { _room.SetRoomPvpMode(!_room.PvpEnabled); };
            _fight.Controls.Add(_pvp);
            _auto = new SwitchRow("Tự động đánh");
            _auto.Toggled += delegate
            {
                if (!_room.PvpEnabled) _room.SetRoomPvpMode(true);
                _room.AutoPkEnabled = !_room.AutoPkEnabled;
                RefreshAllRoomUi();
            };
            _fight.Controls.Add(_auto);
            _btnReset = Add(_fight, "Hồi đầy máu, đặt lại tỷ số", UiKit.Plain, delegate { _room.ResetAllHpAndScores(); }, UiGlyph.Refresh);

            _peopleTitle = Add(this, UiKit.Label("", 13f, true, UiKit.GoldSoft));
            _people = new RoomPeopleList(_avatars);
            _people.ActionClicked += AskToBeFriends;
            Controls.Add(_people);

            _chatTitle = Add(this, UiKit.Label("Phòng Chat • GIF/Sticker TikTok & Gửi Ảnh", 13f, true, UiKit.Cyan));
            _chat = new RoomChatView(_avatars.Assets);
            _chat.WhenEmpty = "Tạo phòng mới rồi gửi mã phòng cho bạn bè, hoặc nhập mã phòng của họ.\n\n• Bấm icon Sticker / GIF ở góc phải ô chat để gửi GIF & Sticker động trong suốt chuẩn GIPHY TikTok!\n• Bấm icon Ảnh (hoặc dán Ctrl+V / kéo-thả ảnh) để gửi ảnh!\n• Bấm nút TikTok ở thanh trên để mở Mini-App lướt video TikTok trực tiếp!";
            Controls.Add(_chat);

            _composer = new ChatComposerBar("Nhắn tin, dán ảnh (Ctrl+V)...", 180, false);
            _composer.SendClicked += SendChat;
            _composer.OpenMediaTabClicked += OpenGifPicker;
            _composer.PickImageClicked += PickAndSendImage;
            _composer.InnerBox.ImagePasteRequested = delegate
            {
                byte[] jpg = ChatImageCodec.TryReadFromClipboard();
                return jpg != null && _room.SendChatImage(jpg);
            };
            Controls.Add(_composer);

            // Drag & Drop images into Room Chat
            foreach (Control dropTarget in new Control[] { this, _chat })
            {
                dropTarget.AllowDrop = true;
                dropTarget.DragEnter += OnRoomDragEnter;
                dropTarget.DragDrop += OnRoomDragDrop;
            }
        }

        private void OnRoomDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data != null && (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Bitmap)))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }

        private void OnRoomDragDrop(object sender, DragEventArgs e)
        {
            byte[] jpg = ChatImageCodec.TryReadFromDrag(e.Data);
            if (jpg != null)
            {
                _room.SendChatImage(jpg);
                _composer.FocusInput();
            }
        }

        private void OpenGifPicker(int initialTab)
        {
            if (_gifPopup == null || _gifPopup.IsDisposed)
            {
                _gifPopup = new StickerPickerPopup(_avatars.Assets);
                _gifPopup.GifSelected += delegate(OnlineGifItem item)
                {
                    _room.SendOnlineGif(item);
                    _composer.FocusInput();
                };
                _gifPopup.StickerSelected += delegate(DragonStickerDef st)
                {
                    _room.SendChatSticker(st);
                    _composer.FocusInput();
                };
                _gifPopup.EmojiSelected += delegate(string em)
                {
                    _composer.InsertAtCaret(em);
                };
            }
            _gifPopup.ShowAbove(_composer, initialTab);
        }

        private void PickAndSendImage()
        {
            string unused;
            byte[] jpg = ChatImageCodec.PickImageWithDialog(this, out unused);
            if (jpg != null)
            {
                _room.SendChatImage(jpg);
                _composer.FocusInput();
            }
        }

        private void Arrange(bool reposition)
        {
            SuspendLayout();
            Rectangle wa = DisplayMonitorHelper.GetActiveUserWorkingArea();
            int m = UiKit.U(8), gap = UiKit.U(6);
            Size = _compact
                ? new Size(UiKit.U(384), Math.Min(UiKit.U(556), wa.Height - 10))
                : new Size(Math.Min(UiKit.U(812), wa.Width - 10), Math.Min(UiKit.U(590), wa.Height - 10));
            if (reposition)
                Location = _compact ? new Point(wa.Right - Width - UiKit.U(56), Math.Max(wa.Top, wa.Bottom - Height - UiKit.U(16)))
                    : new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);

            UiKit.ApplyRoundedWindow(this, 12);

            _header.Bounds = new Rectangle(2, 2, Width - 4, UiKit.U(44));
            _title.Text = _compact ? "Phòng đấu" : "Phòng đấu & Phòng Chat";
            _title.Bounds = UiKit.R(14, 10, _compact ? 94 : 240, 24);
            int x = _header.Width - UiKit.U(8);
            _btnShop.Visible = !_compact;
            _btnCompact.Text = _compact ? "Mở rộng" : "Thu nhỏ";
            ProButton pbCompact = _btnCompact as ProButton;
            if (pbCompact != null) pbCompact.Glyph = _compact ? UiGlyph.Expand : UiGlyph.Compact;
            _btnTikTok.Text = _compact ? "" : "TikTok";

            foreach (Button b in new Button[] { _btnClose, _btnCompact, _btnShop, _btnFriends, _btnTikTok })
            {
                if (b == _btnShop && _compact) continue;
                int bw = UiKit.U(b == _btnClose ? 34 : (b == _btnTikTok && _compact ? 36 : (_compact ? 92 : 98)));
                b.Bounds = new Rectangle(x - bw, UiKit.U(7), bw, UiKit.U(30));
                x -= bw + gap;
            }

            int w = Width - m * 2, y = _header.Bottom + gap;
            _me.Visible = !_compact;
            if (!_compact)
            {
                _me.Bounds = new Rectangle(m, y, w, UiKit.U(68));
                _nameLabel.Bounds = UiKit.R(12, 12, 34, 20);
                _name.Bounds = UiKit.R(50, 9, 210, 28);
                _btnName.Bounds = UiKit.R(266, 8, 64, 28);
                _btnMascot.Bounds = new Rectangle(w - UiKit.U(226), UiKit.U(8), UiKit.U(216), UiKit.U(28));
                _stats.Bounds = new Rectangle(UiKit.U(12), UiKit.U(43), w - UiKit.U(24), UiKit.U(18));
                y = _me.Bottom + gap;

                _enter.Bounds = _inside.Bounds = new Rectangle(m, y, w, UiKit.U(82));
                _btnCreate.Bounds = UiKit.R(116, 9, 134, 30);
                _code.Bounds = UiKit.R(258, 10, 186, 28);
                _btnJoin.Bounds = UiKit.R(450, 9, 92, 30);
                _codeHint.Bounds = new Rectangle(UiKit.U(552), UiKit.U(15), w - UiKit.U(562), UiKit.U(20));
                _btnHostLan.Bounds = UiKit.R(116, 44, 134, 30);
                _address.Bounds = UiKit.R(258, 45, 186, 28);
                _btnJoinLan.Bounds = UiKit.R(450, 44, 92, 30);
                _btnFound.Bounds = new Rectangle(UiKit.U(552), UiKit.U(44), w - UiKit.U(562), UiKit.U(30));
                y = _enter.Bottom + gap;
            }
            else
            {
                _inside.Bounds = new Rectangle(m, y, w, UiKit.U(60));
                y = (_room.InRoom ? _inside.Bottom : _header.Bottom) + gap;
            }

            int bh = UiKit.U(30), by = (_inside.Height - bh) / 2;
            _btnLeave.Bounds = new Rectangle(w - UiKit.U(10) - UiKit.U(92), by, UiKit.U(92), bh);
            _btnInvite.Bounds = new Rectangle(_btnLeave.Left - UiKit.U(128), by, UiKit.U(122), bh);
            _btnCopy.Bounds = new Rectangle(_btnInvite.Left - UiKit.U(128), by, UiKit.U(122), bh);
            _btnCopy.Visible = !_compact;
            int textRight = (_compact ? _btnInvite : _btnCopy).Left - UiKit.U(8);
            _roomCode.Font = UiKit.Text(_compact ? 15f : 20f, true);
            _roomCode.Bounds = new Rectangle(UiKit.U(12), by - UiKit.U(_compact ? 6 : 9), Math.Max(40, textRight - UiKit.U(12)), UiKit.U(_compact ? 22 : 28));
            _status.Bounds = new Rectangle(UiKit.U(12), _roomCode.Bottom, Math.Max(40, textRight - UiKit.U(12)), UiKit.U(18));

            _fight.Bounds = new Rectangle(m, y, w, UiKit.U(40));
            _btnReset.Visible = !_compact;
            if (_compact)
            {
                _pvp.Text = "Đánh nhau";
                _pvp.Bounds = new Rectangle(UiKit.U(4), UiKit.U(4), w / 2 - UiKit.U(6), UiKit.U(32));
                _auto.Bounds = new Rectangle(w / 2 + UiKit.U(2), UiKit.U(4), w / 2 - UiKit.U(6), UiKit.U(32));
            }
            else
            {
                _pvp.Text = "Cho phép đánh nhau (PvP)";
                _pvp.Bounds = UiKit.R(6, 4, 248, 32);
                _auto.Bounds = UiKit.R(266, 4, 170, 32);
                _btnReset.Bounds = new Rectangle(w - UiKit.U(226), UiKit.U(5), UiKit.U(216), UiKit.U(30));
            }
            y = _fight.Bottom + gap;

            int bottom = Height - m, inputH = UiKit.U(38);
            if (_compact)
            {
                _peopleTitle.Bounds = new Rectangle(m + UiKit.U(4), y, w, UiKit.U(20));
                _people.Bounds = new Rectangle(m, y + UiKit.U(22), w, UiKit.U(136));
                y = _people.Bottom + gap;
                _chatTitle.Bounds = new Rectangle(m + UiKit.U(4), y, w, UiKit.U(20));
                _chat.Bounds = new Rectangle(m, y + UiKit.U(22), w, bottom - inputH - gap - y - UiKit.U(22));
            }
            else
            {
                int left = UiKit.U(366);
                _peopleTitle.Bounds = new Rectangle(m + UiKit.U(4), y, left, UiKit.U(20));
                _people.Bounds = new Rectangle(m, y + UiKit.U(24), left, bottom - y - UiKit.U(24));
                int cx = m + left + m;
                _chatTitle.Bounds = new Rectangle(cx + UiKit.U(4), y, Width - cx - m, UiKit.U(20));
                _chat.Bounds = new Rectangle(cx, y + UiKit.U(24), Width - cx - m, bottom - inputH - gap - y - UiKit.U(24));
            }

            _composer.Bounds = new Rectangle(_chat.Left, bottom - inputH, _chat.Width, inputH);

            ShowPanels();
            ResumeLayout(true);
            Invalidate();
        }

        private bool _insideShown;

        private void ShowPanels()
        {
            _insideShown = _room.InRoom;
            _enter.Visible = !_compact && !_room.InRoom;
            _inside.Visible = _room.InRoom;
        }

        // ---------------------------------------------------------------------
        // Actions
        // ---------------------------------------------------------------------
        private void SaveName()
        {
            string clean = FriendHub.CleanName(_name.Text, "");
            if (clean == "") { _name.Text = _state.PlayerNickname; return; }
            if (clean != _state.PlayerNickname)
            {
                _state.PlayerNickname = clean;
                _state.Save();
                RefreshAllRoomUi();
                if (ProfileChanged != null) ProfileChanged();
            }
            _name.Text = clean;
            ShowNameButton();
        }

        private void ShowNameButton()
        {
            bool edited = FriendHub.CleanName(_name.Text, "") != _state.PlayerNickname;
            UiKit.Paint(_btnName, UiKit.Go, edited);
        }

        private void ChooseMascot()
        {
            ContextMenuStrip menu = UiKit.Menu();
            foreach (MascotKind kind in MascotCatalog.All)
            {
                MascotKind k = kind;
                menu.Items.Add((k == _state.ActiveMascot ? "✓ " : "") + MascotCatalog.GetName(k) + " " + _state.GetMascotStar(k) + "★").Click += delegate
                {
                    if (k == _state.ActiveMascot) return;
                    _state.ActiveMascot = k;
                    _state.Save();
                    _room.RecalculateLocalCombatStats(false);
                    if (SwitchMascotRequested != null) SwitchMascotRequested();
                    RefreshAllRoomUi();
                };
            }
            menu.Show(_btnMascot, new Point(0, _btnMascot.Height + 2));
        }

        private void JoinByCode()
        {
            string code = RoomPacketCrypto.NormalizeRoomCode(_code.Text);
            if (_code.Text.Trim().Length < 3)
            {
                Hint("Hãy nhập mã phòng trước.", UiKit.Bad);
                _code.Focus();
                return;
            }
            SaveName();
            _code.Text = "";
            _room.HostOrJoinOnlineRoom(code, false);
        }

        private void Hint(string text, Color color)
        {
            _codeHint.Text = text;
            _codeHint.ForeColor = color;
        }

        // "IP" or "IP:port"
        private void JoinByAddress()
        {
            string host = _address.Text.Trim();
            if (host == "") { _address.Focus(); return; }
            int port = 29105, colon = host.IndexOf(':');
            if (colon > 0)
            {
                int typed;
                if (int.TryParse(host.Substring(colon + 1).Trim(), out typed) && typed > 0 && typed < 65536) port = typed;
                host = host.Substring(0, colon).Trim();
            }
            foreach (DiscoveredLanRoom r in _found)
                if (r.HostIp == host && r.TcpPort == port) { JoinFound(r); return; }
            // The messages of a room are locked with its code, so an address alone is not enough.
            string code = _code.Text.Trim();
            if (code.Length < 3)
            {
                Hint("Nhập cả mã phòng ở ô bên cạnh.", UiKit.Bad);
                _code.Focus();
                return;
            }
            SaveName();
            _room.JoinLanRoom(host, port, code);
        }

        private void JoinFound(DiscoveredLanRoom r)
        {
            SaveName();
            _room.JoinLanRoom(r.HostIp, r.TcpPort, r.RoomCode);
        }

        private void ShowFoundRooms()
        {
            if (_found.Count == 0) return;
            ContextMenuStrip menu = UiKit.Menu();
            foreach (DiscoveredLanRoom found in _found)
            {
                DiscoveredLanRoom r = found;
                menu.Items.Add("Phòng của " + r.HostName.Replace("&", "&&") + ", " + r.PlayerCount + " người").Click += delegate { JoinFound(r); };
            }
            menu.Show(_btnFound, new Point(0, _btnFound.Height + 2));
        }

        // Friends first, those who are here now on top; then the groups.
        private void InviteFriends()
        {
            string code = _room.RoomCode;
            List<ChatThread> threads = _hub.Threads.FindAll(delegate(ChatThread t) { return t.CanWrite; });
            if (threads.Count == 0)
            {
                if (OpenFriendsRequested != null) OpenFriendsRequested();
                return;
            }
            threads.Sort(delegate(ChatThread a, ChatThread b)
            {
                int ra = a.Group != null ? 2 : a.Friend.IsOnline ? 0 : 1, rb = b.Group != null ? 2 : b.Friend.IsOnline ? 0 : 1;
                return ra != rb ? ra - rb : string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase);
            });
            ContextMenuStrip menu = UiKit.Menu();
            foreach (ChatThread each in threads)
            {
                ChatThread t = each;
                string what = t.Group != null ? "Nhóm " + t.Title : t.Title + (t.Friend.IsOnline ? " (đang trực tuyến)" : "");
                menu.Items.Add(what.Replace("&", "&&")).Click += delegate
                {
                    if (!_room.InRoom || _room.RoomCode != code || !_hub.SendRoomInvite(t, code)) return;
                    _invited = "Đã gửi lời mời tới " + t.Title + ".";
                    _invitedUtc = DateTime.UtcNow;
                    RefreshAllRoomUi();
                };
            }
            menu.MaximumSize = new Size(0, UiKit.U(420));
            menu.Show(_btnInvite, new Point(0, _btnInvite.Height + 2));
        }

        private string _invited = "";
        private DateTime _invitedUtc;

        private void AskToBeFriends(string uid)
        {
            RemoteDragonPeer peer;
            if (!_room.Peers.TryGetValue(uid, out peer)) return;
            string request = _hub.MakeRoomRequest(peer.Nickname);
            if (request == null) return;
            _room.SendFriendRequest(uid, request);
            _asked.Add(uid);
            RefreshRows();
        }

        private void SendChat()
        {
            string text = _composer.InputText.Trim();
            if (text == "") return;
            _composer.InputText = "";
            _room.SendChatMessage(text);
        }

        // ---------------------------------------------------------------------
        // Showing what is going on
        // ---------------------------------------------------------------------
        public void PeriodicRefreshTick()
        {
            if (!Visible || IsDisposed) return;
            ShowStatus();
            RefreshRows();
            RefreshFoundRooms();
        }

        private void RefreshFoundRooms()
        {
            if (_room.InRoom) return;
            _found = _room.GetDiscoveredLanRooms();
            string text = _found.Count == 0 ? "Chưa thấy phòng LAN gần đây" : "Có " + _found.Count + " phòng gần đây ▾";
            if (_btnFound.Text == text) return;
            _btnFound.Text = text;
            UiKit.Paint(_btnFound, UiKit.Go, _found.Count > 0);
        }

        public void RefreshAllRoomUi()
        {
            if (IsDisposed) return;
            _room.RecalculateLocalCombatStats(false);
            if (_insideShown != _room.InRoom)
            {
                if (!_room.InRoom) _asked.Clear();
                _invited = "";
                Hint("Hỏi bạn bè mã phòng của họ.", UiKit.Quiet);
                Arrange(false);
            }
            if (_codeHint.Text == "") Hint("Hỏi bạn bè mã phòng của họ.", UiKit.Quiet);
            if (!_name.Focused) _name.Text = _state.PlayerNickname;
            ShowNameButton();

            ShowUnread();
            _btnMascot.Text = MascotCatalog.GetName(_state.ActiveMascot) + " " + _state.GetMascotStar(_state.ActiveMascot) + "★ ▾";
            _roomCode.Text = "Phòng " + RoomKeys.Show(_room.RoomCode);
            _btnCopy.Text = "Sao chép mã";
            _btnInvite.Visible = _room.IsOnlineRelay;
            _pvp.On = _room.PvpEnabled;
            _auto.On = _room.AutoPkEnabled;
            _composer.CanWrite = true;
            _composer.Cue = _room.InRoom ? "Nhắn tin, dán ảnh (Ctrl+V)..." : "Nhắn thử hoặc tạo phòng chat...";
            _chat.Show(_room.ChatMessages);
            ShowStatus();
            RefreshFoundRooms();
            RefreshRows();
        }

        public void ShowUnread()
        {
            int n = _hub.Unread;
            string text = n > 0 ? "Bạn bè (" + (n > 99 ? "99+" : n.ToString()) + ")" : "Bạn bè";
            if (_btnFriends.Text == text) return;
            _btnFriends.Text = text;
            UiKit.Paint(_btnFriends, n > 0 ? UiKit.Main : UiKit.Plain);
        }

        private void ShowStatus()
        {
            bool fresh = _invited != "" && (DateTime.UtcNow - _invitedUtc).TotalSeconds < 5;
            string text = fresh ? _invited : _room.ConnectionStatus;
            if (_status.Text != text) _status.Text = text;
            _status.ForeColor = fresh || _room.IsTransportConnected ? UiKit.Good : UiKit.Gold;
        }

        private void RefreshRows()
        {
            DragonCombatStats s = _room.LocalStats;
            string gift = _state.ActiveMascot == MascotKind.Phoenix
                ? (_room.LocalNirvanaReady ? "Niết Bàn: sẵn sàng" : string.Format("Niết Bàn: còn {0:F0} giây", Math.Ceiling(_room.LocalNirvanaCooldown)))
                : string.Format("{1}: giảm {0}% sát thương", (int)Math.Round(s.DamageReduction * 100f), MascotCatalog.GetHideName(_state.ActiveMascot));
            string stats = string.Format("Lực chiến {0:N0}   ·   Máu {1:N0}   ·   Công {2:N0}   ·   Giáp {3:N0}   ·   Chí mạng {4}%   ·   {5}",
                s.CombatPower, s.MaxHp, s.AttackPower, s.Defense, (int)Math.Round(s.CritChance * 100f), gift);
            if (_stats.Text != stats) _stats.Text = stats;

            List<RoomPeopleList.Row> rows = new List<RoomPeopleList.Row>();
            rows.Add(new RoomPeopleList.Row
            {
                Name = _state.PlayerNickname + " (bạn)",
                Below = Describe(_state.ActiveMascot, _state.GetMascotStar(_state.ActiveMascot), _state.GetActiveLevel(), s.CombatPower),
                Kind = _state.ActiveMascot,
                Star = _state.GetFormStar(_state.ActiveMascot),
                Hp = _room.LocalHp,
                MaxHp = _room.LocalMaxHp,
                Kills = _room.LocalKills,
                Deaths = _room.LocalDeaths
            });
            foreach (RemoteDragonPeer p in _room.Peers.Values)
            {
                bool asked = _asked.Contains(p.Uid);
                rows.Add(new RoomPeopleList.Row
                {
                    Uid = p.Uid,
                    Name = p.Nickname,
                    Below = Describe(p.Kind, p.BattleStar, p.Level, p.Stats.CombatPower),
                    Kind = p.Kind,
                    Star = p.FormStar,
                    Hp = p.CurrentHp,
                    MaxHp = Math.Max(1, p.MaxHp),
                    Kills = p.Kills,
                    Deaths = p.Deaths,
                    Action = asked ? "Đã gửi" : "+ Kết bạn",
                    ActionDone = asked
                });
            }
            _people.SetRows(rows);
            string title = _room.InRoom ? "Trong phòng (" + rows.Count + ")" : "Linh thú của bạn";
            if (_peopleTitle.Text != title) _peopleTitle.Text = title;
        }

        private static string Describe(MascotKind kind, int star, int level, int power)
        {
            return string.Format("{0} {1}★ Lv.{2}, lực chiến {3:N0}", MascotCatalog.GetName(kind), star, level, power);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;            // Alt+F4 hides it, like ✕
                Hide();
            }
            base.OnFormClosing(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            UiKit.PaintWindowBackdrop(e.Graphics, this, UiKit.Cyan);
            UiKit.PaintWindowFrame(e.Graphics, this, UiKit.Gold, 12);
        }
    }
}
