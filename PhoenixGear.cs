using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DesktopDragon3D
{
    // What the phoenix wears: codes of the items in ShopCatalog (0 = natural).
    internal struct PhoenixOutfit
    {
        public int Plumage;
        public int Armor;
        public int Crown;

        public PhoenixOutfit(int plumage, int armor, int crown)
        {
            Plumage = plumage;
            Armor = armor;
            Crown = crown;
        }

        public int Key { get { return Plumage | (Armor << 4) | (Crown << 8); } }
    }

    internal enum PhoenixPart
    {
        Head,
        Body,
        Wing,
        Tail,
        Leg
    }

    // =========================================================================
    // DRESSES THE PHOENIX ART: dyes the feathers, forges armor out of the feathers that are already
    // painted, and sets a crown on the brow. Works on the part pictures themselves, once per outfit,
    // so gear bends with the wings and costs nothing while flying. Coordinates are for a 512 px picture.
    // =========================================================================
    internal static class PhoenixGear
    {
        public const int PlumageCount = 8;
        public const int ArmorCount = 5;
        public const int CrownCount = 5;
        private const int Rainbow = 7;
        private const float Tex = 512f;

        // Where the dark red feathers (…0) and the bright yellow ones (…1) end up. Hues in degrees.
        private struct Dye
        {
            public float Hue0, Hue1, Sat0, Sat1, Light0, Light1, Lift;
            public float From;      // feathers redder than this hue count as fully dark ones
            public Color Primary, Glow;

            public Dye(float hue0, float hue1, float sat0, float sat1, float light0, float light1, float lift, float from, Color primary, Color glow)
            {
                From = from;
                Hue0 = hue0; Hue1 = hue1;
                Sat0 = sat0; Sat1 = sat1;
                Light0 = light0; Light1 = light1;
                Lift = lift;
                Primary = primary;
                Glow = glow;
            }
        }

        private static readonly Dye[] Dyes = new Dye[]
        {
            new Dye(0f, 0f, 1f, 1f, 1f, 1f, 0f, -2f, Color.Empty, Color.Empty),
            new Dye(26f, 50f, 1.00f, 1.00f, 1.05f, 1.00f, 0.05f, -2f, Color.FromArgb(255, 212, 80), Color.FromArgb(255, 238, 150)),     // gold
            new Dye(176f, 92f, 0.88f, 0.72f, 0.88f, 0.98f, 0.00f, -2f, Color.FromArgb(70, 232, 180), Color.FromArgb(190, 255, 150)),    // jade
            new Dye(220f, 186f, 0.92f, 0.85f, 1.05f, 1.02f, 0.03f, -2f, Color.FromArgb(105, 205, 255), Color.FromArgb(190, 245, 255)),  // ice
            new Dye(264f, 322f, 0.82f, 0.88f, 0.98f, 1.00f, 0.02f, -2f, Color.FromArgb(200, 125, 255), Color.FromArgb(255, 165, 235)),  // violet
            new Dye(222f, 206f, 0.32f, 0.38f, 0.66f, 0.74f, 0.36f, -2f, Color.FromArgb(232, 238, 250), Color.FromArgb(255, 240, 205)),   // snow
            new Dye(262f, 402f, 0.16f, 1.00f, 0.36f, 0.92f, 0.00f, 27f, Color.FromArgb(255, 190, 70), Color.FromArgb(255, 120, 45)),    // obsidian
            new Dye(0f, 40f, 0.95f, 0.90f, 1.05f, 1.00f, 0.03f, -2f, Color.FromArgb(255, 140, 215), Color.FromArgb(150, 225, 255))      // rainbow
        };

        // A metal from its shadows to its shine, with the color of its rims and gems.
        private struct Metal
        {
            public Color Dark, Mid, Light, Shine, Rim, Gem;

            public Metal(Color dark, Color mid, Color light, Color shine, Color rim, Color gem)
            {
                Dark = dark; Mid = mid; Light = light; Shine = shine; Rim = rim; Gem = gem;
            }
        }

        private static readonly Metal Silver = new Metal(
            Color.FromArgb(30, 36, 50), Color.FromArgb(112, 124, 146), Color.FromArgb(202, 213, 230), Color.White,
            Color.FromArgb(228, 236, 248), Color.FromArgb(50, 185, 245));
        private static readonly Metal Gold = new Metal(
            Color.FromArgb(70, 34, 8), Color.FromArgb(188, 116, 26), Color.FromArgb(250, 206, 86), Color.FromArgb(255, 252, 215),
            Color.FromArgb(255, 226, 120), Color.FromArgb(232, 36, 52));
        private static readonly Metal Azure = new Metal(
            Color.FromArgb(12, 30, 74), Color.FromArgb(40, 108, 184), Color.FromArgb(128, 210, 250), Color.FromArgb(244, 255, 255),
            Color.FromArgb(224, 242, 255), Color.FromArgb(170, 90, 245));
        private static readonly Metal Obsidian = new Metal(
            Color.FromArgb(12, 9, 16), Color.FromArgb(48, 34, 50), Color.FromArgb(168, 52, 36), Color.FromArgb(255, 196, 96),
            Color.FromArgb(255, 212, 92), Color.FromArgb(255, 150, 30));

        private static readonly Metal Ember = new Metal(
            Color.FromArgb(74, 8, 10), Color.FromArgb(196, 28, 22), Color.FromArgb(255, 122, 30), Color.FromArgb(255, 244, 170),
            Color.FromArgb(255, 220, 104), Color.FromArgb(255, 60, 36));

        private static readonly Metal[] ArmorMetals = new Metal[] { Silver, Silver, Gold, Azure, Obsidian };
        private static readonly Metal[] CrownMetals = new Metal[] { Silver, Silver, Gold, Azure, Ember };

        // Skull line of each star, from the brow to the back of the head: that is where the crown sits.
        private static readonly PointF[][] SkullLines = new PointF[][]
        {
            new PointF[] { new PointF(424f, 178f), new PointF(376f, 122f), new PointF(296f, 96f) },
            new PointF[] { new PointF(414f, 188f), new PointF(360f, 128f), new PointF(282f, 98f) },
            new PointF[] { new PointF(428f, 188f), new PointF(376f, 138f), new PointF(298f, 116f) },
            new PointF[] { new PointF(410f, 178f), new PointF(356f, 118f), new PointF(276f, 96f) },
            new PointF[] { new PointF(424f, 178f), new PointF(366f, 122f), new PointF(284f, 104f) }
        };

        private static readonly Dictionary<int, RealmInfo> Looks = new Dictionary<int, RealmInfo>();

        // Name of the star, in the colors of the feathers being worn.
        public static RealmInfo GetLook(int star, int plumage)
        {
            RealmInfo natural = PhoenixCatalog.Get(star).Look;
            if (plumage <= 0 || plumage >= PlumageCount) return natural;
            int key = star * 100 + plumage;
            RealmInfo look;
            if (!Looks.TryGetValue(key, out look))
            {
                look = new RealmInfo(natural.RealmIndex, natural.MinLevel, natural.Name, natural.DefaultPaletteIndex,
                    Dyes[plumage].Primary, Dyes[plumage].Glow, natural.SpineCount);
                Looks[key] = look;
            }
            return look;
        }

        // A new picture of one body part in this outfit.
        public static Bitmap Dress(Bitmap part, PhoenixPart kind, int star, PhoenixOutfit outfit)
        {
            Bitmap b = new Bitmap(part.Width, part.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(part, new Rectangle(0, 0, b.Width, b.Height), new Rectangle(0, 0, part.Width, part.Height), GraphicsUnit.Pixel);
            }
            int plumage = outfit.Plumage > 0 && outfit.Plumage < PlumageCount ? outfit.Plumage : 0;
            int armor = outfit.Armor > 0 && outfit.Armor < ArmorCount && kind != PhoenixPart.Tail ? outfit.Armor : 0;
            if (plumage > 0 || armor > 0) Paint(b, kind, plumage, armor);
            if (kind == PhoenixPart.Head && outfit.Crown > 0 && outfit.Crown < CrownCount) SetCrown(b, star, outfit.Crown);
            return b;
        }

        private static unsafe void Paint(Bitmap b, PhoenixPart kind, int plumage, int armor)
        {
            int w = b.Width, h = b.Height;
            BitmapData bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                byte* first = (byte*)bd.Scan0;
                int stride = bd.Stride;
                float unit = Tex / w;
                FrameWork.Rows(0, h, w * 8, delegate(int from, int to)
                {
                    for (int y = from; y < to; y++)
                    {
                        byte* p = first + y * stride;
                        for (int x = 0; x < w; x++, p += 4)
                        {
                            if (p[3] == 0) continue;
                            float r = p[2] / 255f, g = p[1] / 255f, bl = p[0] / 255f;
                            float light = 0.30f * r + 0.59f * g + 0.11f * bl;
                            if (plumage > 0) DyeFeather(ref r, ref g, ref bl, plumage, x / (float)w, y / (float)h, kind);
                            if (armor > 0) Forge(ref r, ref g, ref bl, light, x * unit, y * unit, kind, armor);
                            p[2] = ToByte(r);
                            p[1] = ToByte(g);
                            p[0] = ToByte(bl);
                        }
                    }
                });
            }
            finally
            {
                b.UnlockBits(bd);
            }
        }

        // ---------------------------------------------------------------- feathers

        private static void DyeFeather(ref float r, ref float g, ref float b, int plumage, float u, float v, PhoenixPart kind)
        {
            float hue, sat, light;
            ToHsl(r, g, b, out hue, out sat, out light);
            float warm = hue > 180f ? hue - 360f : hue;
            // Only the fire colors change: the turquoise gems of the grown bird stay as they are.
            float take = Smooth(-48f, -32f, warm) * (1f - Smooth(72f, 92f, warm));
            if (take <= 0f) return;

            Dye d = Dyes[plumage];
            float t = Smooth(d.From, 48f, warm);
            float newHue = d.Hue0 + (d.Hue1 - d.Hue0) * t;
            if (plumage == Rainbow) newHue += 330f * (kind == PhoenixPart.Wing ? 1f - v * 0.75f - u * 0.25f : u * 0.8f + v * 0.2f);
            float newSat = Math.Min(1f, sat * (d.Sat0 + (d.Sat1 - d.Sat0) * t));
            float newLight = Math.Min(0.985f, light * (d.Light0 + (d.Light1 - d.Light0) * t) + d.Lift);

            float nr, ng, nb;
            FromHsl(newHue, newSat, newLight, out nr, out ng, out nb);
            r += (nr - r) * take;
            g += (ng - g) * take;
            b += (nb - b) * take;
        }

        // ---------------------------------------------------------------- armor

        // Distance to the edge of the plates in picture units, positive inside.
        private static float PlateDepth(PhoenixPart kind, float x, float y, int tier)
        {
            float grow = (tier - 1) * 9f;
            switch (kind)
            {
                case PhoenixPart.Body: return EllipseDepth(x, y, 505f, 290f, 215f + grow, 225f + grow, 9f);
                case PhoenixPart.Wing: return EllipseDepth(x, y, 478f, 392f, 158f + grow, 190f + grow, 8f);
                case PhoenixPart.Head: return y - (398f - grow * 0.6f) + 0.0011f * (x - 265f) * (x - 265f) + 8f * Math.Abs((float)Math.Sin(x * 0.045f)) - 4f;
                case PhoenixPart.Leg: return (y - 292f) + 0.32f * (x - 190f);
                default: return -1000f;
            }
        }

        private static float EllipseDepth(float x, float y, float cx, float cy, float rx, float ry, float scallop)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            float edge = scallop * Math.Abs((float)Math.Sin(Math.Atan2(dy, dx) * 9.0));
            return (1f - (float)Math.Sqrt(dx * dx + dy * dy)) * Math.Min(rx, ry) + edge - scallop * 0.5f;
        }

        private static PointF GemCenter(PhoenixPart kind)
        {
            switch (kind)
            {
                case PhoenixPart.Body: return new PointF(418f, 336f);
                case PhoenixPart.Wing: return new PointF(440f, 372f);
                case PhoenixPart.Head: return new PointF(318f, 438f);
                default: return new PointF(196f, 318f);
            }
        }

        private static float GemRadius(PhoenixPart kind)
        {
            return kind == PhoenixPart.Leg ? 13f : (kind == PhoenixPart.Head ? 15f : 20f);
        }

        // Turns the painted feathers into metal ones: same strokes, metal colors, with rims, rows of plates and a gem.
        private static void Forge(ref float r, ref float g, ref float b, float light, float x, float y, PhoenixPart kind, int tier)
        {
            const float rim = 11f;
            float depth = PlateDepth(kind, x, y, tier);
            if (depth < -14f) return;
            Metal m = ArmorMetals[tier];

            if (depth < 0f)     // the plates throw a soft shadow on the feathers
            {
                float shade = 1f - 0.45f * (1f + depth / 14f);
                r *= shade; g *= shade; b *= shade;
                return;
            }

            float mr, mg, mb;
            if (depth < rim)
            {
                // Rounded rim: bright on the upper half, dark where it meets the plates.
                float round = (float)Math.Sin(depth / rim * Math.PI);
                float lit = 0.34f + 0.66f * round * (0.62f + 0.38f * light);
                Shade(m.Rim, lit, out mr, out mg, out mb);
            }
            else
            {
                float row = (depth - rim) / 38f;
                float inRow = row - (float)Math.Floor(row);
                float level = Clamp01((light - 0.16f) * 1.12f);
                level = level * 0.86f + 0.12f * (1f - y / Tex);
                level *= 1f - 0.55f * (1f - Smooth(0f, 0.16f, inRow));      // groove between two rows
                level = Math.Min(1f, level + 0.16f * Smooth(0.14f, 0.24f, inRow) * (1f - Smooth(0.24f, 0.46f, inRow)));
                Ramp(m, level, out mr, out mg, out mb);
            }

            PointF gem = GemCenter(kind);
            float radius = GemRadius(kind);
            float gx = x - gem.X, gy = y - gem.Y;
            float gd = (float)Math.Sqrt(gx * gx + gy * gy);
            if (gd < radius + 7f)
            {
                if (gd > radius)
                {
                    float round = (float)Math.Sin((gd - radius) / 7f * Math.PI);
                    Shade(m.Rim, 0.28f + 0.62f * round, out mr, out mg, out mb);
                }
                else
                {
                    float up = Clamp01(0.5f - (gx * 0.5f + gy * 0.85f) / (radius * 2f));
                    Shade(m.Gem, 0.38f + 0.85f * (1f - up), out mr, out mg, out mb);
                    float hx = gx + radius * 0.34f, hy = gy + radius * 0.38f;
                    float shine = 1f - Smooth(radius * 0.10f, radius * 0.42f, (float)Math.Sqrt(hx * hx + hy * hy));
                    mr += (1f - mr) * shine; mg += (1f - mg) * shine; mb += (1f - mb) * shine;
                }
            }

            float take = Math.Min(1f, depth * 0.9f);
            r += (mr - r) * take;
            g += (mg - g) * take;
            b += (mb - b) * take;
        }

        private static void Shade(Color c, float lit, out float r, out float g, out float b)
        {
            r = Math.Min(1f, c.R / 255f * lit);
            g = Math.Min(1f, c.G / 255f * lit);
            b = Math.Min(1f, c.B / 255f * lit);
        }

        private static void Ramp(Metal m, float level, out float r, out float g, out float b)
        {
            Color from = m.Dark, to = m.Mid;
            float t = level / 0.40f;
            if (level > 0.78f) { from = m.Light; to = m.Shine; t = (level - 0.78f) / 0.22f; }
            else if (level > 0.40f) { from = m.Mid; to = m.Light; t = (level - 0.40f) / 0.38f; }
            r = (from.R + (to.R - from.R) * t) / 255f;
            g = (from.G + (to.G - from.G) * t) / 255f;
            b = (from.B + (to.B - from.B) * t) / 255f;
        }

        // ---------------------------------------------------------------- crown

        // A band along the skull line with metal feathers rising from it, taller for better crowns.
        private static void SetCrown(Bitmap head, int star, int tier)
        {
            PointF[] line = SkullLines[Math.Max(1, Math.Min(SkullLines.Length, star)) - 1];
            Metal m = CrownMetals[tier];
            int feathers = 3 + tier;
            using (Graphics g = Graphics.FromImage(head))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(head.Width / Tex, head.Height / Tex);

                // Back to front, so the feather above the brow lies on top.
                for (int i = feathers - 1; i >= 0; i--)
                {
                    float t = 0.10f + 0.84f * i / (feathers - 1);
                    float tall = 1f - 0.62f * Math.Abs(t - 0.36f);
                    DrawCrownFeather(g, m, AlongLine(line, t), NormalAt(line, t), (60f + 8f * tier) * tall, 19f + 1.5f * tier);
                }

                PointF[] band = new PointF[13];
                for (int i = 0; i < band.Length; i++) band[i] = AlongLine(line, i / (band.Length - 1f));
                using (Pen dark = MakeBandPen(m.Dark, 23f))
                using (Pen mid = MakeBandPen(m.Mid, 18f))
                using (Pen light = MakeBandPen(m.Light, 10f))
                using (Pen shine = MakeBandPen(m.Shine, 3f))
                {
                    g.DrawLines(dark, band);
                    g.DrawLines(mid, band);
                    g.TranslateTransform(1.5f, -2f);
                    g.DrawLines(light, band);
                    g.TranslateTransform(1f, -2f);
                    g.DrawLines(shine, band);
                    g.TranslateTransform(-2.5f, 4f);
                }
                DrawGem(g, m, AlongLine(line, 0.20f), 14f + tier * 1.5f);
                for (int i = 0; i < tier; i++) DrawGem(g, m, AlongLine(line, 0.46f + 0.19f * i), 7.5f);
            }
        }

        private static Pen MakeBandPen(Color c, float width)
        {
            Pen p = new Pen(c, width);
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        private static void DrawCrownFeather(Graphics g, Metal m, PointF root, PointF up, float length, float width)
        {
            // Swept back: the tip leans away from the beak.
            PointF back = new PointF(up.Y, -up.X);
            PointF tip = new PointF(
                root.X + up.X * length + back.X * length * 0.30f,
                root.Y + up.Y * length + back.Y * length * 0.30f);
            PointF bulge = new PointF(root.X + up.X * length * 0.5f, root.Y + up.Y * length * 0.5f);
            PointF front = new PointF(root.X - back.X * width * 0.5f, root.Y - back.Y * width * 0.5f);
            PointF rear = new PointF(root.X + back.X * width * 0.5f, root.Y + back.Y * width * 0.5f);
            PointF frontBulge = new PointF(bulge.X - back.X * width * 0.95f, bulge.Y - back.Y * width * 0.95f);
            PointF rearBulge = new PointF(bulge.X + back.X * width * 0.75f, bulge.Y + back.Y * width * 0.75f);

            using (GraphicsPath blade = new GraphicsPath())
            using (GraphicsPath half = new GraphicsPath())
            using (LinearGradientBrush metal = new LinearGradientBrush(root, tip, m.Mid, m.Shine))
            using (SolidBrush lit = new SolidBrush(Color.FromArgb(120, m.Shine)))
            using (Pen edge = new Pen(m.Dark, 3.2f))
            using (Pen vein = new Pen(Color.FromArgb(200, m.Mid), 2f))
            {
                blade.AddBezier(front, frontBulge, bulge, tip);
                blade.AddBezier(tip, rearBulge, rearBulge, rear);
                blade.CloseFigure();
                ColorBlend blend = new ColorBlend();
                blend.Colors = new Color[] { m.Dark, m.Mid, m.Light, m.Shine };
                blend.Positions = new float[] { 0f, 0.22f, 0.72f, 1f };
                metal.InterpolationColors = blend;
                metal.WrapMode = WrapMode.TileFlipXY;
                edge.LineJoin = LineJoin.Round;
                g.DrawPath(edge, blade);
                g.FillPath(metal, blade);
                half.AddBezier(front, frontBulge, bulge, tip);
                half.AddLine(tip, root);
                half.CloseFigure();
                g.FillPath(lit, half);
                g.DrawLine(vein, root, new PointF(root.X + (tip.X - root.X) * 0.8f, root.Y + (tip.Y - root.Y) * 0.8f));
            }
        }

        private static void DrawGem(Graphics g, Metal m, PointF c, float radius)
        {
            RectangleF socket = new RectangleF(c.X - radius - 4f, c.Y - radius - 4f, radius * 2f + 8f, radius * 2f + 8f);
            RectangleF stone = new RectangleF(c.X - radius, c.Y - radius, radius * 2f, radius * 2f);
            using (SolidBrush rim = new SolidBrush(m.Rim))
            using (Pen edge = new Pen(m.Dark, 2.2f))
            using (LinearGradientBrush fill = new LinearGradientBrush(stone, Scale(m.Gem, 1.25f), Scale(m.Gem, 0.42f), LinearGradientMode.Vertical))
            using (SolidBrush shine = new SolidBrush(Color.FromArgb(215, 255, 255, 255)))
            {
                g.FillEllipse(rim, socket);
                g.DrawEllipse(edge, socket);
                g.FillEllipse(fill, stone);
                g.FillEllipse(shine, c.X - radius * 0.55f, c.Y - radius * 0.62f, radius * 0.62f, radius * 0.46f);
            }
        }

        private static Color Scale(Color c, float k)
        {
            return Color.FromArgb(c.A, Math.Min(255, (int)(c.R * k)), Math.Min(255, (int)(c.G * k)), Math.Min(255, (int)(c.B * k)));
        }

        private static PointF AlongLine(PointF[] q, float t)
        {
            float a = (1f - t) * (1f - t), c = t * t, b = 1f - a - c;
            PointF mid = new PointF(2f * q[1].X - 0.5f * (q[0].X + q[2].X), 2f * q[1].Y - 0.5f * (q[0].Y + q[2].Y));
            return new PointF(q[0].X * a + mid.X * b + q[2].X * c, q[0].Y * a + mid.Y * b + q[2].Y * c);
        }

        // Points out of the head: up and, at the brow, forward.
        private static PointF NormalAt(PointF[] q, float t)
        {
            PointF a = AlongLine(q, Math.Max(0f, t - 0.05f)), b = AlongLine(q, Math.Min(1f, t + 0.05f));
            float dx = b.X - a.X, dy = b.Y - a.Y;
            float len = Math.Max(0.001f, (float)Math.Sqrt(dx * dx + dy * dy));
            return new PointF(-dy / len, dx / len);
        }

        // ---------------------------------------------------------------- small helpers

        private static float Smooth(float from, float to, float v)
        {
            float t = Clamp01((v - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }

        private static byte ToByte(float v)
        {
            return (byte)(Clamp01(v) * 255f + 0.5f);
        }

        private static void ToHsl(float r, float g, float b, out float hue, out float sat, out float light)
        {
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            float span = max - min;
            light = (max + min) * 0.5f;
            hue = 0f;
            sat = 0f;
            if (span < 0.0005f) return;
            sat = span / (1f - Math.Abs(2f * light - 1f) + 0.0001f);
            if (max == r) hue = 60f * ((g - b) / span);
            else if (max == g) hue = 60f * ((b - r) / span + 2f);
            else hue = 60f * ((r - g) / span + 4f);
            if (hue < 0f) hue += 360f;
        }

        private static void FromHsl(float hue, float sat, float light, out float r, out float g, out float b)
        {
            hue = hue % 360f;
            if (hue < 0f) hue += 360f;
            float c = (1f - Math.Abs(2f * light - 1f)) * sat;
            float side = hue / 60f;
            float x = c * (1f - Math.Abs(side % 2f - 1f));
            float m = light - c * 0.5f;
            r = m; g = m; b = m;
            if (side < 1f) { r += c; g += x; }
            else if (side < 2f) { r += x; g += c; }
            else if (side < 3f) { g += c; b += x; }
            else if (side < 4f) { g += x; b += c; }
            else if (side < 5f) { r += x; b += c; }
            else { r += c; b += x; }
        }
    }
}
