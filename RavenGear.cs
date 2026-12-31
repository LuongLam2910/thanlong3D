using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopDragon3D
{
    // =========================================================================
    // WHAT BIÊN PT CARRIES, of metal: x ahead, y up, z to his right.
    // =========================================================================
    internal static class RavenGear
    {
        private static readonly GearMesh[] _glaives = new GearMesh[6], _pauldrons = new GearMesh[6];
        private static GearMesh _belt, _eye;
        private static readonly object _gate = new object();

        private static float Sin(float a) { return (float)Math.Sin(a); }
        private static float Cos(float a) { return (float)Math.Cos(a); }

        private static GearMesh Once(ref GearMesh slot, Func<GearMesh> make)
        {
            GearMesh m = slot;
            if (m != null) return m;
            lock (_gate)
            {
                if (slot != null) return slot;
                m = make();
                m.SmallBelow = 0.42f;
                GearMesh.Coarse = true;
                try { m.Small = make(); }
                finally { GearMesh.Coarse = false; }
                return slot = m;
            }
        }

        public static GearMesh Glaive(int star) { return Once(ref _glaives[star], delegate { return MakeGlaive(star); }); }
        public static GearMesh Pauldron(int star) { return Once(ref _pauldrons[star], delegate { return MakePauldron(star); }); }
        public static GearMesh Belt { get { return Once(ref _belt, MakeBelt); } }
        public static GearMesh Eye { get { return Once(ref _eye, MakeEye); } }

        private static GearMesh MakeBelt()
        {
            GearMesh m = new GearMesh();
            for (int k = 0; k < 2; k++)
            {
                float y = 5f - 9f * k;
                m.Wire(GearMat.Moon, GearMesh.Coarse ? 20 : 34, 5, delegate(float s) { float a = s * 6.2832f; return new V3(25.5f * Cos(a) + 1f, y, 34f * Sin(a)); }, delegate(float s) { return 1.7f; });
            }
            m.Gem(GearMat.Topaz, GearMat.Moon, new V3(27f, 0.5f, 0f), new V3(1f, 0f, 0f), new V3(0f, 1f, 0f), 5.4f, 6.6f);
            return m;
        }

        // An almond of light in the mask. x: out of the surface.
        private static GearMesh MakeEye()
        {
            return new GearMesh().Lump(GearMat.Soul, GearMesh.Coarse ? 10 : 16, GearMesh.Coarse ? 5 : 8, delegate(float s, float t)
            {
                float a = s * 6.2832f, b = (t - 0.5f) * 3.1416f, q = Cos(b), z = 7.4f * Sin(b);
                return new V3(1.5f * q * Cos(a) + 0.3f, 3.1f * q * q * Sin(a), z);
            });
        }

        // Three to five blades like feathers, one over the other.
        private static GearMesh MakePauldron(int star)
        {
            GearMesh m = new GearMesh();
            int n = star;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)Math.Max(1, n - 1);
                m.Blade((i & 1) == 0 ? GearMat.Moon : GearMat.Ink, new V3(9f - 17f * k, 15f - 2.5f * i, 0f), new V3(0.30f - 0.65f * k, 0.55f - 0.32f * k, 1f), new V3(0.10f - 0.75f * k, -0.10f - 0.40f * k, 0.8f), new V3(1f, 0f, -0.2f), 34f + 4.5f * star - 5f * Math.Abs(k - 0.4f), 9.5f, 3.2f);
            }
            m.Gem(star >= 5 ? GearMat.Soul : GearMat.Topaz, GearMat.Moon, new V3(3f, 17f, 7f), new V3(0.35f, 0.75f, 0.5f), new V3(0f, 0.4f, -1f), 4.6f, 4.6f);
            return m;
        }

        // A new moon on a long shaft. y runs along the shaft, the horns of the moon point ahead.
        private static GearMesh MakeGlaive(int star)
        {
            GearMesh m = new GearMesh();
            const float Half = WukongBody.StaffHalf;
            bool coarse = GearMesh.Coarse;
            float r = 30f + 7.5f * star, foot = Half - 26f;
            m.Wire(GearMat.Ink, coarse ? 10 : 18, coarse ? 7 : 9, delegate(float s) { return new V3(0f, -Half + 14f + (Half + foot - 8f) * s, 0f); }, delegate(float s) { return 4.6f; });
            foreach (float y in new float[] { foot - 6f, foot - 14f, 26f, -26f, -Half + 22f })
            {
                float at = y;
                m.Wire(GearMat.Moon, coarse ? 8 : 14, 5, delegate(float s) { return new V3(6.2f * Cos(s * 6.2832f), at, 6.2f * Sin(s * 6.2832f)); }, delegate(float s) { return 1.7f; });
            }
            m.Blade(GearMat.Moon, new V3(0f, -Half + 20f, 0f), new V3(0f, -1f, 0f), new V3(0f, -1f, 0f), new V3(1f, 0f, 0f), 30f, 5.5f, 3f);
            Moon(m, GearMat.Moon, new V3(r - 2f, foot + 8f, 0f), r, 0.31f * r, 1.02f, 4.55f, 4.4f, coarse ? 12 : 24);
            if (star >= 3)
            {
                // A line of light in the blade, on both sides.
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = side * 2.7f;
                    m.Wire(GearMat.Soul, coarse ? 12 : 26, 4, delegate(float s) { float a = 1.35f + 2.9f * s, d = r * 0.88f; return new V3(r - 2f + d * Cos(a), foot + 8f + d * Sin(a), z); }, delegate(float s) { return 1.5f * (float)Math.Pow(Math.Max(0.0, Math.Sin(s * 3.1416)), 0.5) + 0.2f; });
                }
            }
            if (star >= 4) Moon(m, GearMat.Moon, new V3(-15f, -Half + 34f, 0f), 17f, 6f, -1.9f, 1.9f, 2.6f, coarse ? 7 : 12);
            if (star >= 5) m.Ball(GearMat.Soul, new V3(r - 2f, foot + 8f, 0f), 8.5f);
            else if (star >= 2) m.Gem(GearMat.Topaz, GearMat.Moon, new V3(0f, foot + 8f, 4.5f), new V3(0f, 0f, 1f), new V3(0f, 1f, 0f), 4f, 5f);
            return m;
        }

        // A crescent with a sharp ridge between two angles of a circle.
        private static void Moon(GearMesh m, GearMat mat, V3 c, float r, float wide, float from, float to, float thick, int n)
        {
            V3[] rim = new V3[n + 1], cut = new V3[n + 1], top = new V3[n + 1], low = new V3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float s = i / (float)n, a = from + (to - from) * s, full = (float)Math.Pow(Math.Max(0.0, Math.Sin(s * Math.PI)), 0.72), w = wide * full;
                V3 d = new V3(Cos(a), Sin(a), 0f);
                rim[i] = c + d * r;
                cut[i] = c + d * (r - w);
                top[i] = c + d * (r - w * 0.42f) + new V3(0f, 0f, thick * full);
                low[i] = c + d * (r - w * 0.42f) - new V3(0f, 0f, thick * full);
            }
            for (int i = 0; i < n; i++)
            {
                V3 core = (rim[i] + cut[i] + rim[i + 1] + cut[i + 1]) * 0.25f;
                m.Face(mat, core, rim[i], rim[i + 1], top[i + 1], top[i]);
                m.Face(mat, core, top[i], top[i + 1], cut[i + 1], cut[i]);
                m.Face(mat, core, cut[i], cut[i + 1], low[i + 1], low[i]);
                m.Face(mat, core, low[i], low[i + 1], rim[i + 1], rim[i]);
            }
        }
    }

    // =========================================================================
    // HIS CLOTHES, painted when he is first seen: one sheet for each star. Nothing of it is stored in the app.
    // =========================================================================
    internal static class RavenSkins
    {
        public static readonly Rectangle Torso = new Rectangle(2, 2, 252, 380), Arm = new Rectangle(260, 2, 120, 316), Leg = new Rectangle(386, 2, 120, 380),
            Dark = new Rectangle(512, 2, 60, 300), Plume = new Rectangle(578, 2, 60, 300), Silver = new Rectangle(644, 2, 60, 300), Mask = new Rectangle(710, 2, 304, 300),
            Hood = new Rectangle(710, 308, 304, 240), Glove = new Rectangle(512, 308, 64, 64), Foot = new Rectangle(582, 308, 60, 110), Shadow = new Rectangle(648, 308, 56, 56),
            Lining = new Rectangle(2, 388, 252, 250), Scarf = new Rectangle(260, 388, 100, 300), Panel = new Rectangle(366, 388, 130, 300);

        // Cloth, cloth in the light, glow; the higher the star, the deeper the ink and the brighter the moon in it.
        private static readonly int[][] Tones = new int[][]
        {
            new int[] { 0x2C3E47, 0x4A6470, 0x5C98A0 }, new int[] { 0x22353F, 0x3C5A67, 0x55B0B4 }, new int[] { 0x182B35, 0x2E4D5B, 0x4CCBC4 },
            new int[] { 0x11222C, 0x24404E, 0x48DDD0 }, new int[] { 0x0C1A23, 0x1C3644, 0x54F0DC }
        };

        private static readonly GearMaterial[] _made = new GearMaterial[6];
        private static readonly object _gate = new object();

        public static GearMaterial Get(int star)
        {
            star = Math.Max(1, Math.Min(5, star));
            GearMaterial g = _made[star];
            if (g != null) return g;
            lock (_gate)
            {
                if (_made[star] != null) return _made[star];
                // Two stars at a time are plenty: the one that rides out and the one looked at in the shop.
                int kept = 0;
                for (int i = 1; i < 6; i++) if (_made[i] != null && ++kept >= 2) _made[i] = null;
                return _made[star] = Paint(star);
            }
        }

        private static Color C(int rgb) { return Color.FromArgb(255, rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255); }
        private static Color C(int alpha, int rgb) { return Color.FromArgb(alpha, rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255); }

        private const int SilverTone = 0xC4D8DE, Bone = 0xEDE6D6, Amber = 0xC9682C;

        private static GearMaterial Paint(int star)
        {
            const int n = 1 << GearMaterial.PaintLog, Levels = 4;
            int[] tone = Tones[star - 1], paint, mask;
            using (Bitmap colour = new Bitmap(n, n, PixelFormat.Format32bppArgb))
            using (Bitmap metal = new Bitmap(n, n, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(colour))
            using (Graphics q = Graphics.FromImage(metal))
            {
                g.SmoothingMode = q.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = q.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(C(tone[0]));
                q.Clear(Color.Black);
                Brushes_(g, q, star, tone);
                paint = Read(colour, n);
                mask = Read(metal, n);
            }
            int[] grain = new int[n * n];
            FrameWork.Rows(0, n, n * 12, delegate(int from, int to)
            {
                for (int y = from; y < to; y++)
                    for (int x = 0; x < n; x++)
                    {
                        // A fine weave, and the same light and dark as a relief.
                        int at = y * n + x, m = mask[at] >> 16 & 255;
                        float deep = 0.22f + 0.30f * m / 255f, weave = ((x + y & 3) - 1.5f) * (m > 60 ? 0.4f : 1.8f);
                        grain[at] = m << 24 | Byte(128f - (Lum(paint, x + 1, y) - Lum(paint, x - 1, y)) * deep + weave) << 16 | Byte(128f - (Lum(paint, x, y + 1) - Lum(paint, x, y - 1)) * deep - weave) << 8;
                    }
            });
            GearMaterial skin = new GearMaterial();
            skin.Paint = Smaller(paint, Levels);
            skin.Grain = Smaller(grain, Levels);
            return skin;
        }

        private static void Fill(Graphics g, Rectangle r, int top, int bottom)
        {
            Rectangle more = Rectangle.Inflate(r, 2, 2);
            using (LinearGradientBrush b = new LinearGradientBrush(Rectangle.Inflate(more, 0, 1), C(top), C(bottom), LinearGradientMode.Vertical)) g.FillRectangle(b, more);
        }

        private static int Blend(int a, int b, float t)
        {
            int c = 0;
            for (int s = 16; s >= 0; s -= 8) c |= (int)((a >> s & 255) * (1f - t) + (b >> s & 255) * t) << s;
            return c;
        }

        // A line in the colours and, when it is of metal, in the mask too.
        private static void Line(Graphics g, Graphics q, int rgb, float wide, bool metal, params PointF[] p)
        {
            using (Pen a = new Pen(C(rgb), wide)) { a.LineJoin = LineJoin.Round; a.StartCap = a.EndCap = LineCap.Round; g.DrawLines(a, p); }
            if (metal) using (Pen a = new Pen(Color.FromArgb(255, 220, 220, 220), wide)) { a.LineJoin = LineJoin.Round; q.DrawLines(a, p); }
        }

        private static PointF P(Rectangle r, float u, float v) { return new PointF(r.X + u * r.Width, r.Y + v * r.Height); }

        private static void Band(Graphics g, Graphics q, Rectangle r, float v0, float v1, int rgb, bool metal)
        {
            RectangleF b = new RectangleF(r.X - 2f, r.Y + v0 * r.Height, r.Width + 4f, (v1 - v0) * r.Height);
            using (LinearGradientBrush f = new LinearGradientBrush(RectangleF.Inflate(b, 0f, 1f), C(Blend(rgb, 0xFFFFFF, 0.25f)), C(Blend(rgb, 0x000000, 0.35f)), LinearGradientMode.Vertical)) g.FillRectangle(f, b);
            if (metal) using (SolidBrush f = new SolidBrush(Color.FromArgb(255, 220, 220, 220))) q.FillRectangle(f, b);
        }

        private static void Crescent(Graphics g, Graphics q, PointF at, float r, float turn, int rgb, bool metal)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddArc(at.X - r, at.Y - r, 2f * r, 2f * r, turn + 50f, 260f);
                double a = turn * Math.PI / 180.0;
                float ox = at.X + (float)Math.Cos(a) * r * 0.42f, oy = at.Y + (float)Math.Sin(a) * r * 0.42f, s = r * 0.80f;
                p.AddArc(ox - s, oy - s, 2f * s, 2f * s, turn + 288f, -216f);
                p.CloseFigure();
                using (SolidBrush b = new SolidBrush(C(rgb))) g.FillPath(b, p);
                if (metal) using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 220, 220, 220))) q.FillPath(b, p);
            }
        }

        private static void Brushes_(Graphics g, Graphics q, int star, int[] tone)
        {
            int cloth = tone[0], light = tone[1], glow = tone[2], deep = Blend(cloth, 0x000000, 0.45f);

            // The coat over his chest: rows of small dark feathers, closed in the middle with silver.
            Fill(g, Torso, light, cloth);
            for (int row = 13; row >= 0; row--)
                for (int i = -1; i < 10; i++)
                {
                    float w = 28f, x = Torso.X + i * w + (row & 1) * w * 0.5f, y = Torso.Y + 6f + row * 27f;
                    using (GraphicsPath p = new GraphicsPath())
                    {
                        p.AddBezier(x, y, x, y + 24f, x + w * 0.35f, y + 33f, x + w * 0.5f, y + 38f);
                        p.AddBezier(x + w * 0.5f, y + 38f, x + w * 0.65f, y + 33f, x + w, y + 24f, x + w, y);
                        using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x - 1f, y - 1f, w + 2f, 41f), C(Blend(deep, cloth, 0.4f)), C(Blend(cloth, light, 0.75f)), LinearGradientMode.Vertical)) g.FillPath(b, p);
                        using (Pen e = new Pen(C(150, Blend(light, glow, 0.35f)), 1.3f)) g.DrawPath(e, p);
                    }
                }
            Line(g, q, deep, 13f, false, P(Torso, 0.5f, 0f), P(Torso, 0.5f, 1f));
            Line(g, q, SilverTone, 2.4f, true, P(Torso, 0.475f, 0f), P(Torso, 0.475f, 1f));
            Line(g, q, SilverTone, 2.4f, true, P(Torso, 0.525f, 0f), P(Torso, 0.525f, 1f));
            for (int i = 0; i < 2 + star; i++) Line(g, q, star >= 4 ? glow : SilverTone, 4.2f, star < 4, P(Torso, 0.462f, 0.16f + 0.10f * i), P(Torso, 0.538f, 0.16f + 0.10f * i));
            // A strap from the right shoulder to the left hip.
            Line(g, q, 0x4A2E1C, 15f, false, P(Torso, 0.10f, 0.10f), P(Torso, 0.88f, 0.86f));
            Line(g, q, 0x7C5030, 9f, false, P(Torso, 0.10f, 0.10f), P(Torso, 0.88f, 0.86f));
            Crescent(g, q, P(Torso, 0.36f, 0.36f), 13f, -35f, SilverTone, true);

            // Sleeves, and long bracers with a band for every star.
            Fill(g, Arm, light, cloth);
            for (int i = 0; i < 7; i++) Line(g, q, Blend(cloth, deep, 0.6f), 3f, false, P(Arm, 0f, 0.05f + 0.06f * i), P(Arm, 0.5f, 0.09f + 0.06f * i), P(Arm, 1f, 0.05f + 0.06f * i));
            Band(g, q, Arm, 0.50f, 1.01f, 0x26333B, false);
            Band(g, q, Arm, 0.49f, 0.53f, SilverTone, true);
            Band(g, q, Arm, 0.95f, 1.01f, SilverTone, true);
            for (int i = 0; i < star; i++) Band(g, q, Arm, 0.575f + 0.072f * i, 0.603f + 0.072f * i, SilverTone, true);
            if (star >= 3) Line(g, q, glow, 4f, false, P(Arm, 0.15f, 0.54f), P(Arm, 0.15f, 0.94f));

            // Trousers, then boots with straps; from three stars on a plate over the knee.
            Fill(g, Leg, cloth, Blend(cloth, deep, 0.5f));
            for (int i = 0; i < 6; i++) Line(g, q, Blend(cloth, light, 0.5f), 2f, false, P(Leg, 0.15f + 0.13f * i, 0f), P(Leg, 0.22f + 0.11f * i, 0.5f));
            Fill(g, new Rectangle(Leg.X, Leg.Y + Leg.Height * 58 / 100, Leg.Width, Leg.Height * 42 / 100), 0x2A2622, 0x15130F);
            Band(g, q, Leg, 0.565f, 0.60f, SilverTone, true);
            for (int i = 0; i < 4; i++)
            {
                Line(g, q, 0x5A3E28, 9f, false, P(Leg, 0f, 0.665f + 0.085f * i), P(Leg, 1f, 0.685f + 0.085f * i));
                Line(g, q, SilverTone, 6f, true, P(Leg, 0.47f, 0.674f + 0.085f * i), P(Leg, 0.55f, 0.676f + 0.085f * i));
            }
            if (star >= 3)
                using (GraphicsPath p = new GraphicsPath())
                {
                    p.AddPolygon(new PointF[] { P(Leg, 0.5f, 0.42f), P(Leg, 0.80f, 0.48f), P(Leg, 0.72f, 0.57f), P(Leg, 0.5f, 0.63f), P(Leg, 0.28f, 0.57f), P(Leg, 0.20f, 0.48f) });
                    using (SolidBrush b = new SolidBrush(C(0x9FB6BE))) g.FillPath(b, p);
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 220, 220, 220))) q.FillPath(b, p);
                    using (Pen e = new Pen(C(star >= 5 ? glow : 0xF2FBFC), 3f)) g.DrawPath(e, p);
                }
            Fill(g, Foot, 0x2A2622, 0x100E0B);
            Line(g, q, 0x5A3E28, 8f, false, P(Foot, 0f, 0.22f), P(Foot, 1f, 0.26f));
            Band(g, q, Foot, 0.80f, 1.01f, SilverTone, true);
            Fill(g, Glove, 0x3A322A, 0x1C1814);
            for (int i = 0; i < 4; i++) Line(g, q, 0x100D0A, 2.5f, false, P(Glove, 0.55f, 0.14f + 0.24f * i), P(Glove, 1f, 0.14f + 0.24f * i));
            Fill(g, Shadow, 0x04080A, 0x04080A);

            FeatherSkin(g, q, Dark, Blend(cloth, deep, 0.55f), Blend(light, cloth, 0.25f), Blend(light, glow, 0.18f), false);
            FeatherSkin(g, q, Plume, Blend(cloth, deep, 0.45f), Blend(light, glow, 0.30f), glow, false);
            FeatherSkin(g, q, Silver, 0x5E747E, 0xC2D4DA, 0xF4FCFD, true);

            // Porcelain: around it u = 0 is the top, 0.5 the chin; v runs to the point of the beak.
            Fill(g, Mask, Bone, 0xD9CDB6);
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(Mask.X - 2f, Mask.Y + 0.62f * Mask.Height, Mask.Width + 4f, 0.40f * Mask.Height), C(0, 0x1C2A30), C(255, 0x1C2A30), LinearGradientMode.Vertical))
                g.FillRectangle(b, Mask.X - 2f, Mask.Y + 0.63f * Mask.Height, Mask.Width + 4f, 0.38f * Mask.Height);
            for (int side = 0; side < 2; side++)
            {
                Func<float, float, PointF> at = delegate(float u, float v) { return P(Mask, side == 0 ? u : 1f - u, v); };
                // The socket of the eye, a stroke of ink behind it and one down to the beak.
                using (GraphicsPath p = new GraphicsPath())
                {
                    p.AddClosedCurve(new PointF[] { at(0.085f, 0.105f), at(0.155f, 0.13f), at(0.218f, 0.235f), at(0.205f, 0.335f), at(0.150f, 0.315f), at(0.100f, 0.20f) }, 0.4f);
                    using (SolidBrush b = new SolidBrush(C(0x0A1216))) g.FillPath(b, p);
                    using (Pen e = new Pen(C(star >= 3 ? glow : 0x31525A), 3.2f)) g.DrawPath(e, p);
                }
                Line(g, q, 0x1E3A42, 5f, false, at(0.215f, 0.30f), at(0.255f, 0.40f), at(0.235f, 0.54f), at(0.265f, 0.68f));
                if (star >= 2) Line(g, q, 0x1E3A42, 3.4f, false, at(0.30f, 0.12f), at(0.335f, 0.24f), at(0.31f, 0.36f));
                if (star >= 4) Line(g, q, 0xB98A3C, 3f, true, at(0.04f, 0.10f), at(0.05f, 0.30f), at(0.03f, 0.46f), at(0.045f, 0.62f));
                Line(g, q, 0x2A2A26, 2.2f, false, at(0.285f, 0.44f), at(0.29f, 0.62f), at(0.28f, 0.90f));       // where the beak would open
                Line(g, q, 0xC4B79E, 1.2f, false, at(0.37f, 0.10f), at(0.40f, 0.20f), at(0.385f, 0.27f), at(0.41f, 0.36f));
            }
            // On the brow a moon for the higher stars.
            if (star >= 3) foreach (float u in new float[] { 0f, 1f }) Crescent(g, q, P(Mask, u, 0.20f), 13f, 90f, star >= 5 ? glow : 0xB98A3C, star < 5);

            Fill(g, Hood, light, Blend(cloth, deep, 0.3f));
            for (int i = 0; i < 8; i++) Line(g, q, Blend(cloth, deep, 0.7f), 2.6f, false, P(Hood, 0.06f + 0.126f * i, 0.12f), P(Hood, 0.10f + 0.115f * i, 0.55f), P(Hood, 0.30f + 0.058f * i, 1f));
            Band(g, q, Hood, -0.01f, 0.055f, SilverTone, true);
            Band(g, q, Hood, 0.075f, 0.10f, star >= 3 ? glow : Blend(SilverTone, cloth, 0.5f), false);

            Fill(g, Lining, Blend(0x0F5A5C, cloth, 0.35f), Blend(glow, 0x0E3A44, 0.55f));
            for (int row = 0; row < 5; row++)
                for (int i = 0; i < 6; i++) Crescent(g, q, new PointF(Lining.X + 20f + i * 42f + (row & 1) * 21f, Lining.Y + 28f + row * 48f), 7f, 20f + 40f * i, Blend(0x0F5A5C, glow, 0.55f), false);

            Fill(g, Scarf, Amber, Blend(Amber, 0x5A1E10, 0.55f));
            for (int i = 0; i < 9; i++) Line(g, q, Blend(Amber, 0x5A1E10, 0.35f), 3f, false, P(Scarf, 0f, 0.06f + 0.11f * i), P(Scarf, 0.5f, 0.09f + 0.11f * i), P(Scarf, 1f, 0.05f + 0.11f * i));
            Line(g, q, 0xF0B860, 4f, false, P(Scarf, 0.07f, 0f), P(Scarf, 0.07f, 1f));
            Line(g, q, 0xF0B860, 4f, false, P(Scarf, 0.93f, 0f), P(Scarf, 0.93f, 1f));
            Band(g, q, Scarf, 0.93f, 1.01f, 0xF0B860, false);

            Fill(g, Panel, light, Blend(cloth, deep, 0.35f));
            Line(g, q, SilverTone, 5f, true, P(Panel, 0.05f, 0f), P(Panel, 0.05f, 0.90f), P(Panel, 0.5f, 0.985f), P(Panel, 0.95f, 0.90f), P(Panel, 0.95f, 0f));
            Line(g, q, star >= 3 ? glow : light, 2.6f, false, P(Panel, 0.14f, 0f), P(Panel, 0.14f, 0.86f), P(Panel, 0.5f, 0.93f), P(Panel, 0.86f, 0.86f), P(Panel, 0.86f, 0f));
            Crescent(g, q, P(Panel, 0.5f, 0.70f), 20f, 90f, star >= 4 ? glow : SilverTone, star < 4);
            for (int i = 0; i < 3; i++) Line(g, q, Blend(SilverTone, cloth, 0.3f), 3f, true, P(Panel, 0.30f, 0.18f + 0.12f * i), P(Panel, 0.5f, 0.23f + 0.12f * i), P(Panel, 0.70f, 0.18f + 0.12f * i));
        }

        // The shaft in the middle, barbs to both sides, a bright rim towards its end.
        private static void FeatherSkin(Graphics g, Graphics q, Rectangle r, int root, int tip, int rim, bool metal)
        {
            Fill(g, r, root, tip);
            float mid = r.X + 0.5f * r.Width;
            for (int i = 0; i < 46; i++)
            {
                float y = r.Y - 20f + i * 7f, k = i / 45f;
                int c = (i & 1) == 0 ? Blend(root, 0x000000, 0.35f) : Blend(tip, 0xFFFFFF, 0.10f);
                using (Pen p = new Pen(C(120, c), 1.8f)) { g.DrawLine(p, mid, y, r.X - 2f, y + 26f); g.DrawLine(p, mid, y, r.Right + 2f, y + 26f); }
                if (i % 9 == 4 && k > 0.3f) using (Pen p = new Pen(C(200, Blend(root, 0x000000, 0.6f)), 2.6f)) g.DrawLine(p, mid + (i % 2 == 0 ? 5f : -5f), y, i % 2 == 0 ? r.Right + 2f : r.X - 2f, y + 24f);
            }
            for (int side = 0; side < 2; side++)
            {
                Rectangle edge = new Rectangle(side == 0 ? r.X - 2 : r.Right - 7, r.Y + r.Height / 4, 9, r.Height * 3 / 4 + 2);
                using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(edge.X, edge.Y - 1, edge.Width, edge.Height + 2), C(0, rim), C(235, rim), LinearGradientMode.Vertical)) g.FillRectangle(b, edge);
            }
            using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(r.X - 2, r.Bottom - 62, r.Width + 4, 66), C(0, rim), C(210, rim), LinearGradientMode.Vertical)) g.FillRectangle(b, r.X - 2, r.Bottom - 60, r.Width + 4, 62);
            using (Pen p = new Pen(C(Blend(rim, 0xFFFFFF, 0.35f)), 2.6f)) g.DrawLine(p, mid, r.Y - 2f, mid, r.Bottom);
            if (metal) using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 130, 130, 130))) q.FillRectangle(b, Rectangle.Inflate(r, 2, 2));
        }

        // ---------------------------------------------------------------- pixels

        private static int[] Read(Bitmap b, int n)
        {
            int[] px = new int[n * n];
            BitmapData d = b.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0, px, 0, n * n);
            b.UnlockBits(d);
            return px;
        }

        private static int Lum(int[] px, int x, int y)
        {
            const int n = 1 << GearMaterial.PaintLog;
            int c = px[Math.Max(0, Math.Min(n - 1, y)) * n + Math.Max(0, Math.Min(n - 1, x))];
            return ((c >> 16 & 255) * 5 + (c >> 8 & 255) * 9 + (c & 255) * 2) >> 4;
        }

        private static int Byte(float v) { return v < 0f ? 0 : (v > 255f ? 255 : (int)v); }

        private static int[][] Smaller(int[] full, int levels)
        {
            int[][] all = new int[levels][];
            all[0] = full;
            for (int m = 1; m < levels; m++)
            {
                int w = 1 << GearMaterial.PaintLog - m, pw = w * 2;
                int[] from = all[m - 1], to = all[m] = new int[w * w];
                for (int y = 0; y < w; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int at = y * 2 * pw + x * 2, v = 0;
                        for (int s = 0; s < 32; s += 8) v |= (int)((uint)(((from[at] >> s & 255) + (from[at + 1] >> s & 255) + (from[at + pw] >> s & 255) + (from[at + pw + 1] >> s & 255) + 2) >> 2) << s);
                        to[y * w + x] = v;
                    }
            }
            return all;
        }
    }
}
