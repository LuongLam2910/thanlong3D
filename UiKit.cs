using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    internal enum UiGlyph
    {
        None = 0,
        Dragon,
        Shop,
        Friends,
        Swords,
        Sticker,
        GifBadge,
        Image,
        Send,
        Copy,
        Gift,
        Refresh,
        Close,
        Expand,
        Compact,
        Check,
        Plus,
        Spark,
        TikTok,
        Pin
    }

    // =========================================================================
    // G-CLASS CYBER-CELESTIAL GLASSMORPHISM DESIGN SYSTEM FOR DESKTOP WINDOWS
    // Hardware DWM shadows/corners (zero jagged Region clipping), ambient nebula
    // glass lighting, jewel/neon multi-stop gradients, and crisp vector glyphs.
    // =========================================================================
    internal static class UiKit
    {
        public static readonly Color Back = Color.FromArgb(11, 13, 24);
        public static readonly Color Panel = Color.FromArgb(18, 22, 38);
        public static readonly Color Surface = Color.FromArgb(24, 29, 50);
        public static readonly Color Card = Color.FromArgb(30, 36, 62);
        public static readonly Color CardHot = Color.FromArgb(42, 50, 84);
        public static readonly Color Line = Color.FromArgb(58, 68, 108);
        public static readonly Color Gold = Color.FromArgb(255, 214, 92);
        public static readonly Color GoldSoft = Color.FromArgb(248, 194, 88);
        public static readonly Color Cyan = Color.FromArgb(56, 226, 255);
        public static readonly Color NeonPink = Color.FromArgb(255, 46, 118);
        public static readonly Color White = Color.FromArgb(246, 248, 255);
        public static readonly Color Quiet = Color.FromArgb(156, 166, 204);
        public static readonly Color Good = Color.FromArgb(52, 232, 158);
        public static readonly Color Bad = Color.FromArgb(255, 112, 124);

        // Vivid G-Class Game Button Palettes
        public static readonly Color Main = Color.FromArgb(204, 126, 20);      // Radiant Imperial Amber-Gold
        public static readonly Color Plain = Color.FromArgb(34, 41, 70);      // Frosted Midnight Glass
        public static readonly Color Go = Color.FromArgb(18, 146, 104);       // Vivid Emerald Jade
        public static readonly Color End = Color.FromArgb(172, 38, 64);       // Crimson Ruby
        public static readonly Color Royal = Color.FromArgb(98, 56, 188);     // Cyber Amethyst Violet
        public static readonly Color TikTokTone = Color.FromArgb(24, 30, 54); // Neon Cyan/Pink TikTok Glass

        public static float Scale = ReadScale();
        private static readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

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

        public static Button Button(string text, Color back, UiGlyph glyph = UiGlyph.None)
        {
            ProButton b = new ProButton();
            b.UseMnemonic = false;
            b.Text = text;
            b.Glyph = glyph;
            b.Font = Text(12.5f, true);
            b.ForeColor = Color.White;
            b.Cursor = Cursors.Hand;
            Paint(b, back);
            return b;
        }

        public static void Paint(Button b, Color back)
        {
            ProButton pb = b as ProButton;
            if (pb != null)
            {
                pb.Tone = back;
                pb.Usable = true;
                pb.Invalidate();
            }
            b.BackColor = back;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = back == Plain ? Color.FromArgb(78, 90, 142) : ControlPaint.Light(back, 0.35f);
            b.FlatAppearance.MouseOverBackColor = Mix(back, Color.White, 0.12f);
            b.FlatAppearance.MouseDownBackColor = Mix(back, Color.Black, 0.18f);
        }

        // A button with nothing to do right now stays readable; its own click handler does nothing then.
        public static void Paint(Button b, Color back, bool usable)
        {
            ProButton pb = b as ProButton;
            if (pb != null)
            {
                pb.Tone = usable ? back : Card;
                pb.Usable = usable;
            }
            Paint(b, usable ? back : Card);
            if (pb != null) pb.Usable = usable;
            b.ForeColor = usable ? Color.White : Quiet;
            b.Cursor = usable ? Cursors.Hand : Cursors.Default;
            b.TabStop = usable;
            b.Invalidate();
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = t < 0f ? 0f : (t > 1f ? 1f : t);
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
            t.BackColor = Color.FromArgb(20, 25, 44);
            t.ForeColor = White;
            t.Font = Text(13.5f);
            return t;
        }

        // Uses native DWM hardware-composited rounded corners & drop-shadow instead of 1-bit Win32 Region clipping
        // (eliminating all jagged stair-stepped corners!).
        public static void ApplyRoundedWindow(Form form, int radiusPx = 12)
        {
            if (form == null) return;
            if (form.Region != null)
            {
                Region old = form.Region;
                form.Region = null;
                old.Dispose();
            }
            Action applyDwm = delegate
            {
                try
                {
                    if (!form.IsDisposed && form.IsHandleCreated)
                    {
                        int pref = radiusPx > 0 ? 2 : 1; // DWMWCP_ROUND = 2
                        DwmSetWindowAttribute(form.Handle, 33, ref pref, sizeof(int));
                    }
                }
                catch { }
            };
            if (form.IsHandleCreated) applyDwm();
            else form.HandleCreated += delegate { applyDwm(); };
        }

        // Paints a rich ambient G-Class Glassmorphism backdrop with subtle celestial gold & cyber-cyan nebula glows.
        public static void PaintWindowBackdrop(Graphics g, Control form, Color accent)
        {
            if (form == null || form.Width <= 4 || form.Height <= 4) return;
            Rectangle rc = new Rectangle(0, 0, form.Width, form.Height);
            using (LinearGradientBrush bg = new LinearGradientBrush(
                rc,
                Color.FromArgb(14, 17, 32),
                Color.FromArgb(9, 11, 21),
                LinearGradientMode.Vertical))
            {
                g.FillRectangle(bg, rc);
            }

            // Ambient top-left accent nebula glow
            int gw1 = Math.Max(180, (int)(form.Width * 0.65f));
            int gh1 = Math.Max(140, (int)(form.Height * 0.45f));
            DrawSoftGlow(g, -gw1 / 4, -gh1 / 3, gw1, gh1, Color.FromArgb(26, accent));

            // Ambient bottom-right cyber-cyan/violet nebula glow
            int gw2 = Math.Max(180, (int)(form.Width * 0.60f));
            int gh2 = Math.Max(140, (int)(form.Height * 0.45f));
            DrawSoftGlow(g, form.Width - gw2 * 3 / 4, form.Height - gh2 * 2 / 3, gw2, gh2, Color.FromArgb(22, 56, 198, 255));
        }

        public static void DrawSoftGlow(Graphics g, float x, float y, float w, float h, Color centerCol)
        {
            if (w < 16f || h < 16f || centerCol.A == 0) return;
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(x, y, w, h);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = centerCol;
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, centerCol) };
                    g.FillPath(pgb, gp);
                }
            }
        }

        public static void PaintWindowFrame(Graphics g, Control form, Color accent, int radiusPx = 12)
        {
            if (form == null || form.Width <= 4 || form.Height <= 4) return;
            SmoothingMode prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            // Razor-sharp pixel-aligned double glass frame (never clips or stair-steps!)
            using (Pen inner = new Pen(Color.FromArgb(34, 255, 255, 255), 1f))
            using (Pen outer = new Pen(Color.FromArgb(195, Mix(accent, Cyan, 0.16f)), 1f))
            {
                g.DrawRectangle(inner, 1, 1, form.Width - 3, form.Height - 3);
                g.DrawRectangle(outer, 0, 0, form.Width - 1, form.Height - 1);
            }
            // Top luminous glass specular accent bar
            using (LinearGradientBrush topGlow = new LinearGradientBrush(
                new Rectangle(0, 0, Math.Max(4, form.Width), 2),
                Color.FromArgb(230, accent),
                Color.FromArgb(170, Cyan),
                LinearGradientMode.Horizontal))
            {
                g.FillRectangle(topGlow, 1, 0, form.Width - 2, 2);
            }
            g.SmoothingMode = prev;
        }

        public static void PaintHeaderBar(Graphics g, Rectangle bounds, Color accent)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            using (LinearGradientBrush bg = new LinearGradientBrush(
                bounds,
                Mix(Color.FromArgb(26, 32, 58), accent, 0.14f),
                Color.FromArgb(15, 18, 34),
                LinearGradientMode.Vertical))
            {
                g.FillRectangle(bg, bounds);
            }
            // Subtle top glass reflection
            using (Pen glassTop = new Pen(Color.FromArgb(32, 255, 255, 255), 1f))
            {
                g.DrawLine(glassTop, bounds.X + 2, bounds.Y + 1, bounds.Right - 3, bounds.Y + 1);
            }
            // Glowing gradient bottom hairline
            using (LinearGradientBrush line = new LinearGradientBrush(
                new Rectangle(bounds.X, bounds.Bottom - 1, Math.Max(4, bounds.Width), 1),
                Color.FromArgb(190, accent),
                Color.FromArgb(110, Cyan),
                LinearGradientMode.Horizontal))
            {
                g.FillRectangle(line, bounds.X, bounds.Bottom - 1, bounds.Width, 1);
            }
        }

        public static void PaintCard(Graphics g, Rectangle r, float radius, Color fill, Color border, float borderWidth = 1f)
        {
            if (r.Width <= 2 || r.Height <= 2) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = UiDraw.RoundRect(r.X + 0.5f, r.Y + 0.5f, r.Width - 1.5f, r.Height - 1.5f, radius))
            using (LinearGradientBrush bg = new LinearGradientBrush(
                new Rectangle(r.X, r.Y, r.Width, Math.Max(2, r.Height)),
                Mix(fill, Color.White, 0.07f),
                Mix(fill, Color.Black, 0.14f),
                LinearGradientMode.Vertical))
            using (Pen pen = new Pen(border, borderWidth))
            {
                g.FillPath(bg, p);
                if (r.Height >= 26)
                {
                    using (Pen topSheen = new Pen(Color.FromArgb(26, 255, 255, 255), 1f))
                        g.DrawLine(topSheen, r.X + radius * 0.85f, r.Y + 1.5f, r.Right - radius * 0.85f, r.Y + 1.5f);
                }
                g.DrawPath(pen, p);
            }
        }

        public static void PaintInputBox(Graphics g, Control box, bool focused)
        {
            if (box == null || !box.Visible) return;
            Rectangle r = new Rectangle(box.Left - U(10), box.Top - U(5), box.Width + U(20), box.Height + U(10));
            FillRound(g, r, U(10), box.BackColor);
            StrokeRound(g, r, U(10), focused ? Color.FromArgb(230, Cyan) : Color.FromArgb(130, 74, 86, 138), focused ? 1.5f : 1f);
        }

        public static void StrokeRound(Graphics g, Rectangle r, float radius, Color color, float width = 1f)
        {
            if (r.Width <= 1 || r.Height <= 1) return;
            using (GraphicsPath p = UiDraw.RoundRect(r.X + 0.5f, r.Y + 0.5f, r.Width - 1.5f, r.Height - 1.5f, radius))
            using (Pen pen = new Pen(color, width)) g.DrawPath(pen, p);
        }

        // Lets the user move a borderless window by these parts of it.
        public static void DragBy(Form form, params Control[] handles)
        {
            Point grip = Point.Empty;
            foreach (Control c in handles)
            {
                c.MouseDown += delegate(object s, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Left)
                        grip = new Point(Cursor.Position.X - form.Left, Cursor.Position.Y - form.Top);
                };
                c.MouseMove += delegate(object s, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Left)
                        form.Location = new Point(Cursor.Position.X - grip.X, Cursor.Position.Y - grip.Y);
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
            public override Color MenuItemBorder { get { return Cyan; } }
            public override Color MenuBorder { get { return Line; } }
            public override Color ToolStripDropDownBackground { get { return Card; } }
        }

        public static void FillRound(Graphics g, Rectangle r, float radius, Color color)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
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
            using (GraphicsPath gp = UiDraw.RoundRect(r.X, r.Y, r.Width, r.Height, h / 2f))
            using (LinearGradientBrush br = new LinearGradientBrush(r, Color.FromArgb(255, 64, 108), Color.FromArgb(214, 28, 68), LinearGradientMode.Vertical))
                g.FillPath(br, gp);
            StrokeRound(g, r, h / 2f, Color.FromArgb(210, 255, 210, 220), 1f);
            TextRenderer.DrawText(g, text, Text(11f, true), r, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        // Crisp vector icon glyphs (including multi-color TikTok note & neon GIF badge) with zero broken font emojis!
        public static void DrawGlyph(Graphics g, UiGlyph glyph, float cx, float cy, float r, Color col)
        {
            if (glyph == UiGlyph.None || r <= 1f) return;
            SmoothingMode prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float pw = Math.Max(1.45f, r * 0.21f);
            using (Pen pen = new Pen(col, pw) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (SolidBrush br = new SolidBrush(col))
            {
                switch (glyph)
                {
                    case UiGlyph.Dragon:
                        g.DrawArc(pen, cx - r * 0.85f, cy - r * 0.35f, r * 1.7f, r * 1.25f, 10f, 160f);
                        g.DrawLine(pen, cx - r * 0.65f, cy - r * 0.1f, cx - r * 0.92f, cy - r * 0.85f);
                        g.DrawLine(pen, cx - r * 0.65f, cy - r * 0.1f, cx - r * 0.35f, cy - r * 0.72f);
                        g.DrawLine(pen, cx + r * 0.65f, cy - r * 0.1f, cx + r * 0.92f, cy - r * 0.85f);
                        g.DrawLine(pen, cx + r * 0.65f, cy - r * 0.1f, cx + r * 0.35f, cy - r * 0.72f);
                        g.FillEllipse(br, cx - r * 0.27f, cy - r * 0.24f, r * 0.54f, r * 0.54f);
                        break;

                    case UiGlyph.Shop:
                        UiDraw.DrawShopBagIcon(g, cx, cy + r * 0.05f, r * 0.95f, col);
                        break;

                    case UiGlyph.Friends:
                        g.DrawEllipse(pen, cx - r * 0.55f, cy - r * 0.82f, r * 0.72f, r * 0.72f);
                        g.DrawArc(pen, cx - r * 0.95f, cy + r * 0.02f, r * 1.50f, r * 1.15f, 190f, 160f);
                        g.DrawEllipse(pen, cx + r * 0.18f, cy - r * 0.65f, r * 0.54f, r * 0.54f);
                        g.DrawArc(pen, cx + r * 0.05f, cy + r * 0.14f, r * 0.95f, r * 0.88f, 235f, 115f);
                        break;

                    case UiGlyph.Swords:
                        g.DrawLine(pen, cx - r * 0.78f, cy + r * 0.78f, cx + r * 0.78f, cy - r * 0.78f);
                        g.DrawLine(pen, cx - r * 0.72f, cy + r * 0.26f, cx - r * 0.26f, cy + r * 0.72f);
                        g.DrawLine(pen, cx + r * 0.78f, cy + r * 0.78f, cx - r * 0.78f, cy - r * 0.78f);
                        g.DrawLine(pen, cx + r * 0.72f, cy + r * 0.26f, cx + r * 0.26f, cy + r * 0.72f);
                        break;

                    case UiGlyph.Sticker:
                        g.DrawEllipse(pen, cx - r * 0.88f, cy - r * 0.88f, r * 1.76f, r * 1.76f);
                        g.FillEllipse(br, cx - r * 0.44f, cy - r * 0.34f, r * 0.24f, r * 0.28f);
                        g.FillEllipse(br, cx + r * 0.20f, cy - r * 0.34f, r * 0.24f, r * 0.28f);
                        g.DrawArc(pen, cx - r * 0.46f, cy - r * 0.22f, r * 0.92f, r * 0.76f, 18f, 144f);
                        break;

                    case UiGlyph.GifBadge:
                        RectangleF grc = new RectangleF(cx - r * 1.15f, cy - r * 0.74f, r * 2.30f, r * 1.48f);
                        using (GraphicsPath gp = UiDraw.RoundRect(grc.X, grc.Y, grc.Width, grc.Height, r * 0.42f))
                        using (Pen gpPen = new Pen(col, Math.Max(1.3f, pw * 0.85f)))
                            g.DrawPath(gpPen, gp);
                        using (Font gf = new Font("Segoe UI", Math.Max(7.5f, r * 0.84f), FontStyle.Bold, GraphicsUnit.Pixel))
                        using (StringFormat gsf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                            g.DrawString("GIF", gf, br, grc, gsf);
                        break;

                    case UiGlyph.TikTok:
                        // Iconic dual-chromatic TikTok cyber music note (Cyan + Neon Pink + White core!)
                        DrawTikTokNote(g, cx - r * 0.08f, cy - r * 0.05f, r * 0.92f, Color.FromArgb(220, 0, 242, 234));
                        DrawTikTokNote(g, cx + r * 0.08f, cy + r * 0.05f, r * 0.92f, Color.FromArgb(220, 255, 0, 80));
                        DrawTikTokNote(g, cx, cy, r * 0.92f, Color.White);
                        break;

                    case UiGlyph.Pin:
                        g.DrawLine(pen, cx, cy + r * 0.22f, cx, cy + r * 0.88f);
                        g.DrawLine(pen, cx - r * 0.62f, cy + r * 0.20f, cx + r * 0.62f, cy + r * 0.20f);
                        g.DrawLine(pen, cx - r * 0.40f, cy - r * 0.72f, cx + r * 0.40f, cy - r * 0.72f);
                        g.DrawLine(pen, cx - r * 0.34f, cy - r * 0.72f, cx - r * 0.52f, cy + r * 0.20f);
                        g.DrawLine(pen, cx + r * 0.34f, cy - r * 0.72f, cx + r * 0.52f, cy + r * 0.20f);
                        break;

                    case UiGlyph.Image:
                        using (GraphicsPath box = UiDraw.RoundRect(cx - r * 0.88f, cy - r * 0.68f, r * 1.76f, r * 1.36f, r * 0.28f))
                            g.DrawPath(pen, box);
                        g.FillEllipse(br, cx - r * 0.50f, cy - r * 0.38f, r * 0.34f, r * 0.34f);
                        g.DrawLines(pen, new PointF[]
                        {
                            new PointF(cx - r * 0.72f, cy + r * 0.48f),
                            new PointF(cx - r * 0.16f, cy - r * 0.04f),
                            new PointF(cx + r * 0.22f, cy + r * 0.32f),
                            new PointF(cx + r * 0.48f, cy + r * 0.06f),
                            new PointF(cx + r * 0.76f, cy + r * 0.48f)
                        });
                        break;

                    case UiGlyph.Send:
                        PointF[] dart = new PointF[]
                        {
                            new PointF(cx - r * 0.78f, cy - r * 0.72f),
                            new PointF(cx + r * 0.88f, cy),
                            new PointF(cx - r * 0.78f, cy + r * 0.72f),
                            new PointF(cx - r * 0.36f, cy)
                        };
                        g.FillPolygon(br, dart);
                        break;

                    case UiGlyph.Copy:
                        using (GraphicsPath p1 = UiDraw.RoundRect(cx - r * 0.72f, cy - r * 0.42f, r * 1.12f, r * 1.20f, r * 0.22f))
                            g.DrawPath(pen, p1);
                        g.DrawArc(pen, cx - r * 0.28f, cy - r * 0.78f, r * 0.4f, r * 0.4f, 180, 90);
                        g.DrawLine(pen, cx - r * 0.08f, cy - r * 0.78f, cx + r * 0.56f, cy - r * 0.78f);
                        g.DrawLine(pen, cx + r * 0.72f, cy - r * 0.60f, cx + r * 0.72f, cy + r * 0.34f);
                        break;

                    case UiGlyph.Gift:
                        g.DrawRectangle(pen, cx - r * 0.76f, cy - r * 0.22f, r * 1.52f, r * 1.02f);
                        g.DrawLine(pen, cx - r * 0.88f, cy - r * 0.22f, cx + r * 0.88f, cy - r * 0.22f);
                        g.DrawLine(pen, cx, cy - r * 0.65f, cx, cy + r * 0.80f);
                        g.DrawEllipse(pen, cx - r * 0.52f, cy - r * 0.76f, r * 0.52f, r * 0.50f);
                        g.DrawEllipse(pen, cx, cy - r * 0.76f, r * 0.52f, r * 0.50f);
                        break;

                    case UiGlyph.Refresh:
                        g.DrawArc(pen, cx - r * 0.76f, cy - r * 0.76f, r * 1.52f, r * 1.52f, 35f, 285f);
                        g.FillPolygon(br, new PointF[]
                        {
                            new PointF(cx + r * 0.85f, cy - r * 0.65f),
                            new PointF(cx + r * 0.88f, cy + r * 0.05f),
                            new PointF(cx + r * 0.28f, cy - r * 0.22f)
                        });
                        break;

                    case UiGlyph.Close:
                        g.DrawLine(pen, cx - r * 0.56f, cy - r * 0.56f, cx + r * 0.56f, cy + r * 0.56f);
                        g.DrawLine(pen, cx + r * 0.56f, cy - r * 0.56f, cx - r * 0.56f, cy + r * 0.56f);
                        break;

                    case UiGlyph.Expand:
                        g.DrawLines(pen, new PointF[] { new PointF(cx + r * 0.15f, cy - r * 0.72f), new PointF(cx + r * 0.72f, cy - r * 0.72f), new PointF(cx + r * 0.72f, cy - r * 0.15f) });
                        g.DrawLines(pen, new PointF[] { new PointF(cx - r * 0.15f, cy + r * 0.72f), new PointF(cx - r * 0.72f, cy + r * 0.72f), new PointF(cx - r * 0.72f, cy + r * 0.15f) });
                        g.DrawLine(pen, cx - r * 0.68f, cy + r * 0.68f, cx + r * 0.68f, cy - r * 0.68f);
                        break;

                    case UiGlyph.Compact:
                        g.DrawLines(pen, new PointF[] { new PointF(cx + r * 0.72f, cy - r * 0.18f), new PointF(cx + r * 0.18f, cy - r * 0.18f), new PointF(cx + r * 0.18f, cy - r * 0.72f) });
                        g.DrawLines(pen, new PointF[] { new PointF(cx - r * 0.72f, cy + r * 0.18f), new PointF(cx - r * 0.18f, cy + r * 0.18f), new PointF(cx - r * 0.18f, cy + r * 0.72f) });
                        break;

                    case UiGlyph.Check:
                        g.DrawLines(pen, new PointF[] { new PointF(cx - r * 0.68f, cy + r * 0.05f), new PointF(cx - r * 0.18f, cy + r * 0.56f), new PointF(cx + r * 0.72f, cy - r * 0.48f) });
                        break;

                    case UiGlyph.Plus:
                        g.DrawLine(pen, cx - r * 0.65f, cy, cx + r * 0.65f, cy);
                        g.DrawLine(pen, cx, cy - r * 0.65f, cx, cy + r * 0.65f);
                        break;

                    case UiGlyph.Spark:
                        UiDraw.DrawBoltIcon(g, cx, cy, r * 0.88f, col);
                        break;
                }
            }
            g.SmoothingMode = prev;
        }

        private static void DrawTikTokNote(Graphics g, float cx, float cy, float r, Color col)
        {
            float pw = Math.Max(1.6f, r * 0.27f);
            using (Pen p = new Pen(col, pw) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                // Vertical stem
                float sx = cx + r * 0.16f;
                g.DrawLine(p, sx, cy - r * 0.78f, sx, cy + r * 0.40f);
                // Bottom note loop
                g.DrawArc(p, cx - r * 0.66f, cy + r * 0.02f, r * 0.82f, r * 0.76f, -15f, 290f);
                // Top wave flag
                g.DrawArc(p, sx, cy - r * 0.82f, r * 0.64f, r * 0.60f, 180f, -105f);
            }
        }
    }

    // =========================================================================
    // VIVID G-CLASS GLASSMORPHISM BUTTON (DROP-IN SYSTEM.WINDOWS.FORMS.BUTTON)
    // =========================================================================
    internal class ProButton : Button
    {
        public Color Tone = UiKit.Plain;
        public UiGlyph Glyph = UiGlyph.None;
        public Color GlyphColor = Color.Empty;
        public float CornerRadius = 8.5f;
        public bool Usable = true;
        private bool _hovered;
        private bool _pressed;

        public ProButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; _pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _pressed = false; Invalidate(); }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            if (Usable && BackColor.A == 255) Tone = BackColor;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBg = Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : UiKit.Back;
            g.Clear(parentBg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            if (Width <= 2 || Height <= 2) return;

            Color baseCol = Tone.A > 0 ? Tone : BackColor;
            if (!Enabled || !Usable) baseCol = Color.FromArgb(26, 31, 52);

            bool hot = (_hovered || Focused) && Enabled && Usable;
            bool isTikTok = Glyph == UiGlyph.TikTok;

            Color top, bot, rim;
            if (isTikTok && Enabled && Usable)
            {
                top = _pressed ? Color.FromArgb(18, 22, 42) : hot ? Color.FromArgb(38, 46, 82) : Color.FromArgb(26, 32, 58);
                bot = _pressed ? Color.FromArgb(12, 15, 30) : Color.FromArgb(16, 20, 38);
                rim = hot ? UiKit.Cyan : Color.FromArgb(170, 0, 232, 226);
            }
            else
            {
                top = _pressed ? UiKit.Mix(baseCol, Color.Black, 0.14f)
                    : hot ? UiKit.Mix(baseCol, Color.White, 0.22f)
                    : UiKit.Mix(baseCol, Color.White, 0.11f);
                bot = _pressed ? UiKit.Mix(baseCol, Color.Black, 0.28f)
                    : hot ? UiKit.Mix(baseCol, Color.Black, 0.04f)
                    : UiKit.Mix(baseCol, Color.Black, 0.18f);

                rim = !Enabled || !Usable ? Color.FromArgb(52, 60, 94)
                    : baseCol == UiKit.Plain ? (hot ? UiKit.Cyan : Color.FromArgb(82, 96, 152))
                    : hot ? UiKit.Mix(ControlPaint.Light(baseCol, 0.65f), UiKit.Gold, 0.40f)
                    : ControlPaint.Light(baseCol, 0.36f);
            }

            float rad = Math.Min(Height * 0.46f, UiKit.U(CornerRadius));
            RectangleF box = new RectangleF(0.8f, 0.8f, Width - 2.6f, Height - 2.6f);
            using (GraphicsPath path = UiDraw.RoundRect(box.X, box.Y, box.Width, box.Height, rad))
            using (LinearGradientBrush fill = new LinearGradientBrush(new Rectangle(0, 0, Width, Math.Max(2, Height)), top, bot, LinearGradientMode.Vertical))
            {
                g.FillPath(fill, path);

                // Top glass specular reflection
                if (!_pressed && Enabled && Usable && Height >= 22)
                {
                    using (Pen shine = new Pen(Color.FromArgb(hot ? 72 : 38, 255, 255, 255), 1f))
                        g.DrawLine(shine, box.X + rad * 0.72f, box.Y + 1.2f, box.Right - rad * 0.72f, box.Y + 1.2f);
                }

                if (isTikTok && Enabled && Usable)
                {
                    using (LinearGradientBrush ttRim = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(4, Width), Math.Max(4, Height)),
                        Color.FromArgb(hot ? 255 : 200, 0, 242, 234),
                        Color.FromArgb(hot ? 255 : 200, 255, 0, 92),
                        LinearGradientMode.Horizontal))
                    using (Pen border = new Pen(ttRim, hot ? 1.6f : 1.2f))
                        g.DrawPath(border, path);
                }
                else
                {
                    using (Pen border = new Pen(rim, hot ? 1.45f : 1.05f))
                        g.DrawPath(border, path);
                }
            }

            PaintForeground(g);
        }

        protected virtual void PaintForeground(Graphics g)
        {
            Color fg = (!Enabled || !Usable) ? UiKit.Quiet : ForeColor;
            Color ic = GlyphColor.IsEmpty
                ? (Tone == UiKit.Plain ? UiKit.Cyan : fg)
                : GlyphColor;
            string txt = Text ?? "";

            if (Glyph != UiGlyph.None && txt.Length == 0)
            {
                float gr = Math.Min(Width, Height) * 0.27f;
                UiKit.DrawGlyph(g, Glyph, Width * 0.5f, Height * 0.5f, gr, (!Enabled || !Usable) ? UiKit.Quiet : ic);
                return;
            }

            if (Glyph != UiGlyph.None)
            {
                float gr = Math.Min(UiKit.U(8.4f), Height * 0.25f);
                Size tsz = TextRenderer.MeasureText(g, txt, Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                int gap = UiKit.U(6);
                int total = (int)(gr * 2f) + gap + tsz.Width;
                int startX = Math.Max(UiKit.U(6), (Width - total) / 2);
                UiKit.DrawGlyph(g, Glyph, startX + gr, Height * 0.5f, gr, (!Enabled || !Usable) ? UiKit.Quiet : ic);
                Rectangle trc = new Rectangle(startX + (int)(gr * 2f) + gap, 0, Math.Max(10, Width - startX - (int)(gr * 2f) - gap - UiKit.U(4)), Height);
                TextRenderer.DrawText(g, txt, Font, trc, fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(g, txt, Font, new Rectangle(UiKit.U(4), 0, Math.Max(4, Width - UiKit.U(8)), Height), fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    // A text box that says what belongs in it while it is empty, and intercepts Ctrl+V image pasting when hooked.
    internal sealed class CueTextBox : TextBox
    {
        public string Cue = "";
        public Func<bool> ImagePasteRequested;

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData == (Keys.Control | Keys.V) || keyData == (Keys.Shift | Keys.Insert)) && ImagePasteRequested != null)
            {
                try
                {
                    if (Clipboard.ContainsImage() || Clipboard.ContainsFileDropList())
                    {
                        if (ImagePasteRequested()) return true;
                    }
                }
                catch { }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            if (Parent != null) Parent.Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            if (Parent != null) Parent.Invalidate();
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            const int WM_PAINT = 0x000F, WM_PRINTCLIENT = 0x0318;
            if (m.Msg != WM_PAINT && m.Msg != WM_PRINTCLIENT) return;
            using (Graphics g = m.Msg == WM_PAINT ? Graphics.FromHwnd(Handle) : Graphics.FromHdc(m.WParam))
            {
                if (TextLength == 0 && Cue != "")
                {
                    Rectangle rc = new Rectangle(4, Math.Max(1, (ClientSize.Height - Font.Height) / 2), Math.Max(10, ClientSize.Width - 8), Math.Max(10, ClientSize.Height - 2));
                    TextRenderer.DrawText(g, Cue, Font, rc, Color.FromArgb(132, 144, 184), BackColor, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
                if (BorderStyle == BorderStyle.FixedSingle)
                {
                    Color rim = Focused ? UiKit.Cyan : Color.FromArgb(74, 86, 136);
                    using (Pen inner = new Pen(BackColor, 1f))
                    using (Pen p = new Pen(rim, 1f))
                    {
                        g.DrawRectangle(inner, 1, 1, Width - 3, Height - 3);
                        g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
                    }
                }
            }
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

        public DragonAssetBundle Assets { get { return _assets; } }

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
            using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(x, y, Math.Max(2, size), Math.Max(2, size)), Color.FromArgb(92, 68, 198), Color.FromArgb(34, 98, 178), LinearGradientMode.ForwardDiagonal))
                g.FillEllipse(b, x, y, size, size);
            using (Pen rim = new Pen(Color.FromArgb(180, 140, 215, 255), 1.3f))
                g.DrawEllipse(rim, x + 0.5f, y + 0.5f, size - 1.5f, size - 1.5f);
            string letter = name.Length == 0 ? "?" : name.Substring(0, char.IsHighSurrogate(name[0]) && name.Length > 1 ? 2 : 1).ToUpper();
            TextRenderer.DrawText(g, letter, UiKit.Text(size * 0.44f / UiKit.Scale, true), new Rectangle(x, y, size, size), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        private Bitmap Make(MascotKind kind, int star, int size)
        {
            Bitmap portrait = kind == MascotKind.Phoenix ? _assets.GetPhoenixPortrait(star, 0)
                : kind == MascotKind.Goat ? _assets.GetGoatPortrait(star, 0)
                : kind == MascotKind.Pikachu ? _assets.GetPikachuPortrait(star)
                : kind == MascotKind.Wukong ? _assets.GetWukongPortrait(star) : kind == MascotKind.Raven ? _assets.GetRavenPortrait(star) : kind == MascotKind.Demon ? _assets.GetDemonPortrait(star) : _assets.GetDragonPortrait(star);
            Color tint = MascotCatalog.GetLook(kind, star).PrimaryColor;
            Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (LinearGradientBrush back = new LinearGradientBrush(
                    new Rectangle(0, 0, Math.Max(2, size), Math.Max(2, size)),
                    UiKit.Mix(Color.FromArgb(36, 44, 78), tint, 0.30f),
                    UiKit.Mix(Color.FromArgb(16, 20, 38), tint, 0.14f),
                    LinearGradientMode.Vertical))
                {
                    g.FillEllipse(back, 0.5f, 0.5f, size - 1f, size - 1f);
                }
                float pad = size * 0.08f;
                MascotRoomForm.DrawFitted(g, portrait, new RectangleF(pad, pad, size - pad * 2f, size - pad * 2f));
                using (Pen rim = new Pen(Color.FromArgb(205, tint), Math.Max(1.3f, size / 28f))) g.DrawEllipse(rim, 1f, 1f, size - 2.5f, size - 2.5f);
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
            Color clear = Parent == null || Parent.BackColor.A < 255 ? UiKit.Back : Parent.BackColor;
            g.Clear(clear);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_hot || Focused) UiKit.FillRound(g, new Rectangle(0, 1, Width - 1, Height - 2), UiKit.U(7), UiKit.Mix(clear, UiKit.CardHot, 0.7f));
            int w = UiKit.U(38), h = UiKit.U(20), pad = UiKit.U(8);
            Rectangle track = new Rectangle(Width - w - pad, (Height - h) / 2, w, h);
            if (_on)
            {
                using (GraphicsPath tp = UiDraw.RoundRect(track.X, track.Y, track.Width, track.Height, h / 2f))
                using (LinearGradientBrush tb = new LinearGradientBrush(track, Color.FromArgb(24, 210, 148), Color.FromArgb(14, 146, 108), LinearGradientMode.Horizontal))
                    g.FillPath(tb, tp);
            }
            else
            {
                UiKit.FillRound(g, track, h / 2f, Color.FromArgb(46, 54, 86));
            }
            UiKit.StrokeRound(g, track, h / 2f, _on ? Color.FromArgb(165, 130, 255, 205) : Color.FromArgb(120, 88, 100, 152), 1f);
            int d = h - UiKit.U(5);
            int kx = _on ? track.Right - d - UiKit.U(2.5f) : track.X + UiKit.U(2.5f);
            int ky = track.Y + (h - d) / 2;
            using (SolidBrush knob = new SolidBrush(_on ? Color.White : Color.FromArgb(220, 226, 246)))
                g.FillEllipse(knob, kx, ky, d, d);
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
            if (MaxScroll > 0) UiKit.FillRound(g, BarThumb(), UiKit.U(3), _barGrip >= 0 ? UiKit.Cyan : Color.FromArgb(84, 96, 146));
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
            if (f != null && f.ContainsFocus && !(f.ActiveControl is TextBox)) Focus();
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
