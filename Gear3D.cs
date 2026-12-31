using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopDragon3D
{
    // =========================================================================
    // SMALL 3D ENGINE FOR WORN GEAR: real meshes with metal, gem and silk materials,
    // a depth buffer and 2x2 samples per pixel. Screen space: X right, Y down, Z towards the viewer.
    // =========================================================================
    internal struct V3
    {
        public float X, Y, Z;

        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public static V3 operator +(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static V3 operator -(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static V3 operator *(V3 a, float k) { return new V3(a.X * k, a.Y * k, a.Z * k); }

        public float Length { get { return (float)Math.Sqrt(X * X + Y * Y + Z * Z); } }

        public V3 Unit()
        {
            float l = Length;
            return l < 1e-6f ? new V3(0f, 0f, 1f) : new V3(X / l, Y / l, Z / l);
        }

        public static V3 Cross(V3 a, V3 b)
        {
            return new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        }

        public static float Dot(V3 a, V3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
    }

    // Where a piece sits: origin on screen and the directions of its own forward (X), up (Y) and near side (Z).
    internal struct GearFrame
    {
        public V3 O, F, U, S;
        public float Scale;

        // An upright frame for something that faces along "radians" on screen. turn: -1..1, 1 = facing right, 0 = towards the viewer.
        public static GearFrame Facing(float x, float y, float radians, float turn, float scale)
        {
            float side = turn >= 0f ? 1f : -1f;
            float flat = Math.Abs(turn), deep = (float)Math.Sqrt(Math.Max(0f, 1f - flat * flat));
            float cos = (float)Math.Cos(radians), sin = (float)Math.Sin(radians);
            GearFrame f = new GearFrame();
            f.O = new V3(x, y, 0f);
            f.F = new V3(side * flat * cos, flat * sin, deep);
            f.U = new V3(side * sin, -cos, 0f);
            f.S = new V3(-side * deep * cos, -deep * sin, flat);
            f.Scale = scale;
            return f;
        }

        public V3 At(float x, float y, float z)
        {
            return O + (F * x + U * y + S * z) * Scale;
        }

        // Moved in its own coordinates, then turned about its up axis (yaw, positive = front swings to the viewer),
        // tipped forward (pitch) and leaned to the side (roll), and resized.
        public GearFrame Then(float x, float y, float z, float yaw, float pitch, float roll, float size)
        {
            GearFrame f = this;
            f.O = At(x, y, z);
            Spin(ref f.F, ref f.S, yaw);
            Spin(ref f.U, ref f.F, pitch);
            Spin(ref f.S, ref f.U, roll);
            f.Scale = Scale * size;
            return f;
        }

        private static void Spin(ref V3 a, ref V3 b, float angle)
        {
            if (angle == 0f) return;
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            V3 a2 = a * cos + b * sin;
            b = b * cos - a * sin;
            a = a2;
        }
    }

    internal enum GearMat
    {
        Gold, Steel, SkySteel, RedLacquer, BlueCrystal, Amethyst, Ruby, Emerald, Sapphire, Topaz, Pearl, Ice, Lava,
        SunGold, StormOrb, DragonPearl, SilkRed, SilkGold, SilkJade, SilkAstral, GoldThread, Flame, Jade, Storm, Star,
        Peach, Leaf, Blossom, Vine, Ink, Moon, Soul, Count
    }

    // Colour by direction of the surface (a lit ball seen from the front), so reflections glide when the piece turns.
    internal sealed class GearMaterial
    {
        public const int BallSize = 128;
        public int[] Ball;          // RGB of the surface
        public int[] Inlay;         // RGB of the raised or stitched parts of the pattern
        public GearPattern Pattern;
        public float Relief = 1f;
        public bool Bright;         // shines by itself: no shading from folds, no travelling glint

        // A painted skin instead of one colour: the picture (RGB, 1024 x 1024 and smaller copies) and for every place how much
        // it is metal << 24 | how it tilts (dx + 128) << 16 | (dy + 128) << 8.
        public const int PaintLog = 10;
        public int[][] Paint, Grain;
        public byte[][] Cut;                // how solid the picture and its smaller copies are at every place; null = everywhere. Less than half is a hole.
        private static int[] _daylight;     // by direction: light on cloth, light on metal, gleam of cloth, gleam of metal

        public static int[] Daylight { get { return _daylight ?? (_daylight = MakeDaylight()); } }

        private static int[] MakeDaylight()
        {
            int n = BallSize;
            int[] px = new int[n * n];
            for (int iy = 0; iy < n; iy++)
                for (int ix = 0; ix < n; ix++)
                {
                    float x = ((ix + 0.5f) / n * 2f - 1f) * 1.02f, y = -((iy + 0.5f) / n * 2f - 1f) * 1.02f, d = x * x + y * y;
                    if (d > 0.998f) { float k = (float)Math.Sqrt(0.998f / d); x *= k; y *= k; d = 0.998f; }
                    float z = (float)Math.Sqrt(1f - d), rx = 2f * z * x, ry = 2f * z * y, rz = 2f * z * z - 1f;
                    float light = Math.Max(0f, x * -0.45f + y * 0.62f + z * 0.64f), rim = (1f - z) * (1f - z) * (1f - z);
                    float window = rx * -0.42f + ry * 0.66f + rz * 0.62f, strip = rx * 0.86f + ry * 0.22f + rz * 0.46f;
                    float cloth = 0.56f + 0.72f * light + 0.16f * rim, metal = 0.58f + 0.54f * light + 0.42f * Step(0.70f, 0.95f, window) + 0.22f * Step(0.84f, 0.96f, strip) - 0.16f * (1f - Step(0f, 0.34f, Math.Abs(ry + 0.2f)));
                    float gleam = 0.05f * (float)Math.Pow(light, 12.0) + 0.10f * rim, flash = 0.62f * Step(0.88f, 0.985f, window) + 0.20f * Step(0.90f, 0.98f, strip) + 0.10f * rim;
                    px[iy * n + ix] = (int)Math.Min(255f, cloth * 128f) << 24 | (int)Math.Min(255f, metal * 128f) << 16 | (int)Math.Min(255f, gleam * 255f) << 8 | (int)Math.Min(255f, flash * 255f);
                }
            return px;
        }

        private static readonly GearMaterial[] All = new GearMaterial[(int)GearMat.Count];
        private static readonly object Gate = new object();

        public static GearMaterial Get(GearMat m)
        {
            GearMaterial g = All[(int)m];
            if (g != null) return g;
            lock (Gate)
            {
                if (All[(int)m] == null) All[(int)m] = Build(m);
                return All[(int)m];
            }
        }

        private enum Finish { Metal, Lacquer, Gem, Silk, Pearl, Glow }

        private static GearMaterial Build(GearMat m)
        {
            GearMaterial g = new GearMaterial();
            int[] gold = null;
            if (m == GearMat.Gold || m >= GearMat.SilkRed && m <= GearMat.SilkAstral || m == GearMat.RedLacquer || m == GearMat.SkySteel || m == GearMat.Steel || m == GearMat.SunGold)
                gold = Shine(Finish.Metal, 0x2E0D02, 0x9A4B08, 0xF2A81E, 0xFFE07A, 0xFFFDEB);
            switch (m)
            {
                case GearMat.Gold: g.Ball = gold; g.Inlay = Shine(Finish.Metal, 0x240A02, 0x7A3505, 0xD9881A, 0xFFD262, 0xFFF8DC); g.Pattern = GearPattern.Scroll; break;
                case GearMat.SunGold: g.Ball = Shine(Finish.Metal, 0x7A2400, 0xE0720A, 0xFFC63A, 0xFFEFA0, 0xFFFFFF); g.Inlay = gold; g.Pattern = GearPattern.Scroll; break;
                case GearMat.Steel: g.Ball = Shine(Finish.Metal, 0x0C1018, 0x4B5669, 0xA9B7CC, 0xE6EEFA, 0xFFFFFF); g.Inlay = gold; g.Pattern = GearPattern.Scroll; break;
                case GearMat.SkySteel: g.Ball = Shine(Finish.Metal, 0x04142E, 0x145A96, 0x4DB6EC, 0xC2F1FF, 0xFFFFFF); g.Inlay = Shine(Finish.Metal, 0x0B3350, 0x4FA8D0, 0xC8F4FF, 0xFFFFFF, 0xFFFFFF); g.Pattern = GearPattern.Scroll; break;
                case GearMat.RedLacquer: g.Ball = Shine(Finish.Lacquer, 0x24020A, 0x80060E, 0xD21A1C, 0xFF6A48, 0xFFF0E0); g.Inlay = gold; g.Pattern = GearPattern.Scroll; break;
                case GearMat.BlueCrystal: g.Ball = Shine(Finish.Gem, 0x032A66, 0x0E7ACB, 0x3FD0FF, 0xBDF7FF, 0xFFFFFF); break;
                case GearMat.Ice: g.Ball = Shine(Finish.Gem, 0x2C78B8, 0x5CC4F0, 0xA6ECFF, 0xE6FCFF, 0xFFFFFF); break;
                case GearMat.Amethyst: g.Ball = Shine(Finish.Gem, 0x25044E, 0x7118C4, 0xB65CFF, 0xEBC4FF, 0xFFFFFF); break;
                case GearMat.Ruby: g.Ball = Shine(Finish.Gem, 0x3A0008, 0xB4051C, 0xFF2E42, 0xFFB0A8, 0xFFFFFF); break;
                case GearMat.Emerald: g.Ball = Shine(Finish.Gem, 0x012E1E, 0x058A54, 0x22E08E, 0xB4FFDC, 0xFFFFFF); break;
                case GearMat.Sapphire: g.Ball = Shine(Finish.Gem, 0x020C4A, 0x0D3CC4, 0x3C8CFF, 0xBCE0FF, 0xFFFFFF); break;
                case GearMat.Topaz: g.Ball = Shine(Finish.Gem, 0x5A2200, 0xD87800, 0xFFC52E, 0xFFF1A8, 0xFFFFFF); break;
                case GearMat.Pearl: g.Ball = Shine(Finish.Pearl, 0x6E6480, 0xC0B6C8, 0xF4ECEA, 0xFFFAF2, 0xFFFFFF); break;
                case GearMat.Lava: g.Ball = Shine(Finish.Metal, 0x120304, 0x3A0A06, 0x8A2408, 0xFF8A20, 0xFFE9A0); break;
                case GearMat.StormOrb: g.Ball = Shine(Finish.Glow, 0x1A0A6A, 0x5A2BE8, 0x9A6BFF, 0xA8F0FF, 0xFFFFFF); g.Inlay = Shine(Finish.Glow, 0x6FB8FF, 0xB4F4FF, 0xE8FDFF, 0xFFFFFF, 0xFFFFFF); g.Pattern = GearPattern.Swirl; break;
                case GearMat.DragonPearl: g.Ball = Shine(Finish.Glow, 0x8A2E00, 0xF08A10, 0xFFCB3C, 0xFFF2B0, 0xFFFFFF); g.Inlay = Shine(Finish.Glow, 0xFFB030, 0xFFE070, 0xFFF6C8, 0xFFFFFF, 0xFFFFFF); g.Pattern = GearPattern.Swirl; break;
                case GearMat.SilkRed: g.Ball = Shine(Finish.Silk, 0x3C0208, 0x960A16, 0xDC2026, 0xFF6A58, 0xFFD2BC); g.Inlay = gold; g.Pattern = GearPattern.Clouds; break;
                case GearMat.SilkGold: g.Ball = Shine(Finish.Silk, 0x5C2A02, 0xB86C08, 0xF0B01E, 0xFFDC6A, 0xFFF9D6); g.Inlay = Shine(Finish.Metal, 0x4A0206, 0xA00C10, 0xE03024, 0xFF9A68, 0xFFF2DC); g.Pattern = GearPattern.Scales; break;
                case GearMat.SilkJade: g.Ball = Shine(Finish.Silk, 0x02382C, 0x0A8464, 0x2CCB9C, 0x92F6D2, 0xF0FFF8); g.Inlay = Shine(Finish.Metal, 0x3A6A50, 0xA8D8B8, 0xE8FFE8, 0xFFFFFF, 0xFFFFFF); g.Pattern = GearPattern.Waves; break;
                case GearMat.SilkAstral: g.Ball = Shine(Finish.Silk, 0x0C0438, 0x34128E, 0x6E34DC, 0xB88CFF, 0xF2E4FF); g.Inlay = Shine(Finish.Metal, 0x2C5CB0, 0x86D8FF, 0xE4FAFF, 0xFFFFFF, 0xFFFFFF); g.Pattern = GearPattern.Stars; break;
                case GearMat.GoldThread: g.Ball = Shine(Finish.Metal, 0x4A2204, 0xB0700E, 0xF6C850, 0xFFF0A8, 0xFFFFF4); break;
                case GearMat.Flame: g.Ball = Shine(Finish.Glow, 0xB01800, 0xFF5A0C, 0xFFA024, 0xFFE070, 0xFFFFE8); g.Bright = true; break;
                case GearMat.Jade: g.Ball = Shine(Finish.Gem, 0x064A34, 0x18A878, 0x58F0BC, 0xD0FFEC, 0xFFFFFF); break;
                case GearMat.Storm: g.Ball = Shine(Finish.Glow, 0x2A6AE0, 0x5CC0FF, 0xB0F0FF, 0xEEFDFF, 0xFFFFFF); g.Bright = true; break;
                case GearMat.Peach: g.Ball = Shine(Finish.Silk, 0x8A4218, 0xE2954E, 0xFFD08A, 0xFFEDC0, 0xFFFDF0); g.Inlay = Shine(Finish.Silk, 0x6E0A22, 0xCC2F4C, 0xF9627A, 0xFFA9AC, 0xFFEAE2); g.Pattern = GearPattern.Blush; break;
                case GearMat.Leaf: g.Ball = Shine(Finish.Silk, 0x0B3A12, 0x1F7A2A, 0x4DB545, 0xA6E67A, 0xF0FFD0); break;
                case GearMat.Blossom: g.Ball = Shine(Finish.Silk, 0xB04A72, 0xF08CB0, 0xFFBED4, 0xFFE4EE, 0xFFFFFF); break;
                case GearMat.Vine: g.Ball = Shine(Finish.Lacquer, 0x1E2A0A, 0x47701E, 0x84AC3C, 0xCFE084, 0xFFFFE6); break;
                case GearMat.Ink: g.Ball = Shine(Finish.Lacquer, 0x03090D, 0x0B2029, 0x1C4653, 0x62A6B0, 0xEFFFFF); break;
                case GearMat.Moon: g.Ball = Shine(Finish.Metal, 0x0A161C, 0x4A6470, 0xB4CDD5, 0xEEFBFC, 0xFFFFFF); break;
                case GearMat.Soul: g.Ball = Shine(Finish.Glow, 0x0A8C80, 0x24D8C4, 0x7CF6E6, 0xD8FFFA, 0xFFFFFF); g.Bright = true; break;
                default: g.Ball = Shine(Finish.Glow, 0x7A3CE0, 0xC084FF, 0xF0C8FF, 0xFFF4FF, 0xFFFFFF); g.Bright = true; break;
            }
            if (g.Inlay == null) g.Inlay = g.Ball;
            if (m >= GearMat.SilkRed && m <= GearMat.SilkAstral) g.Relief = 0.6f;
            return g;
        }

        // Lights a ball in a studio: a big soft window up left, a rim strip on the right, a dark horizon, a warm floor.
        private static int[] Shine(Finish finish, params int[] ramp)
        {
            int n = BallSize;
            int[] px = new int[n * n];
            for (int iy = 0; iy < n; iy++)
            {
                for (int ix = 0; ix < n; ix++)
                {
                    float x = ((ix + 0.5f) / n * 2f - 1f) * 1.02f, y = -((iy + 0.5f) / n * 2f - 1f) * 1.02f;
                    float d = x * x + y * y;
                    if (d > 0.998f) { float k = (float)Math.Sqrt(0.998f / d); x *= k; y *= k; d = 0.998f; }
                    float z = (float)Math.Sqrt(1f - d);
                    float rx = 2f * z * x, ry = 2f * z * y, rz = 2f * z * z - 1f;      // where the eye looks after the bounce
                    float window = rx * -0.42f + ry * 0.66f + rz * 0.62f;
                    float strip = rx * 0.86f + ry * 0.22f + rz * 0.46f;
                    float light = Math.Max(0f, x * -0.45f + y * 0.62f + z * 0.64f);
                    float rim = (1f - z) * (1f - z) * (1f - z);
                    float v, white;
                    switch (finish)
                    {
                        case Finish.Metal:
                            v = 0.30f + 0.34f * Step(-0.10f, 0.75f, ry) - 0.24f * (1f - Step(0f, 0.30f, Math.Abs(ry + 0.18f))) + 0.12f * Step(0.35f, 1f, -ry);
                            v += 0.52f * Step(0.74f, 0.93f, window) + 0.26f * Step(0.86f, 0.96f, strip) + 0.16f * light;
                            white = Step(0.90f, 0.985f, window) * 0.65f;
                            break;
                        case Finish.Lacquer:
                            v = 0.16f + 0.42f * light + 0.16f * rim + 0.10f * Step(0.80f, 0.95f, strip);
                            white = Step(0.86f, 0.965f, window) * 0.80f;
                            break;
                        case Finish.Gem:
                            // Light goes in at the top and comes out opposite; the facets in between stay deep.
                            v = 0.22f + 0.62f * (float)Math.Pow(Math.Max(0f, x * 0.45f - y * 0.62f + z * 0.55f), 2.2) + 0.26f * Step(0.25f, 0.9f, light) + 0.20f * rim;
                            white = Step(0.80f, 0.94f, window) * 0.92f;
                            break;
                        case Finish.Silk:
                            v = 0.14f + 0.50f * light + 0.20f * (float)Math.Pow(light, 7.0) + 0.24f * rim;
                            white = 0.16f * (float)Math.Pow(light, 18.0);
                            break;
                        case Finish.Pearl:
                            v = 0.26f + 0.52f * light + 0.18f * rim;
                            white = Step(0.86f, 0.97f, window) * 0.9f;
                            break;
                        default:
                            v = 0.62f - 0.42f * rim + 0.26f * light;
                            white = Step(0.80f, 0.96f, window) * 0.85f;
                            break;
                    }
                    px[iy * n + ix] = Ramp(ramp, v, white, finish == Finish.Pearl ? x * 2.2f + y * 1.4f : float.NaN);
                }
            }
            return px;
        }

        private static float Step(float a, float b, float v)
        {
            v = Math.Max(0f, Math.Min(1f, (v - a) / (b - a)));
            return v * v * (3f - 2f * v);
        }

        private static int Ramp(int[] stops, float v, float white, float shimmer)
        {
            v = Math.Max(0f, Math.Min(0.9999f, v)) * (stops.Length - 1);
            int i = (int)v;
            v -= i;
            int c = 0;
            for (int s = 16; s >= 0; s -= 8)
            {
                float a = stops[i] >> s & 255, b = stops[i + 1] >> s & 255, val = a + (b - a) * v;
                if (!float.IsNaN(shimmer)) val += 15f * (float)Math.Sin(shimmer * 2.6 + s * 0.26);     // mother of pearl
                val += (255f - val) * white;
                c |= Math.Max(0, Math.Min(255, (int)val)) << s;
            }
            return c;
        }
    }

    // A tiling relief: how the surface tilts, how dark it lies, and where the inlay material shows. Drawn once with GDI+.
    internal sealed class GearPattern
    {
        public const int Log = 7, Size = 1 << Log;
        public readonly int[][] Mips = new int[6][];     // inlay << 24 | (dx + 128) << 16 | (dy + 128) << 8 | shade

        public static readonly GearPattern Scroll = new GearPattern(DrawScroll, 2.4f, 210);
        public static readonly GearPattern Clouds = new GearPattern(DrawClouds, 1.3f, 255);
        public static readonly GearPattern Scales = new GearPattern(DrawScales, 1.3f, 235);
        public static readonly GearPattern Waves = new GearPattern(DrawWaves, 1.2f, 235);
        public static readonly GearPattern Stars = new GearPattern(DrawStars, 1.0f, 255);
        public static readonly GearPattern Swirl = new GearPattern(DrawSwirl, 0.4f, 230);

        public static readonly GearPattern Blush = new GearPattern(DrawBlush, 0.5f, 250);

        private delegate void Drawing(Graphics g, float n);

        private GearPattern(Drawing draw, float depth, int inlay)
        {
            const int n = Size;
            float[] h = new float[n * n];
            using (Bitmap b = new Bitmap(n * 2, n * 2, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.Clear(Color.Black);
                    draw(g, n * 2);
                }
                int[] px = new int[n * n * 4];
                BitmapData d = b.LockBits(new Rectangle(0, 0, n * 2, n * 2), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                b.UnlockBits(d);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        int at = y * 2 * n * 2 + x * 2;
                        h[y * n + x] = ((px[at] & 255) + (px[at + 1] & 255) + (px[at + n * 2] & 255) + (px[at + n * 2 + 1] & 255)) / 1020f;
                    }
            }
            Mips[0] = new int[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float c = h[y * n + x];
                    float dx = h[y * n + ((x + 1) & (n - 1))] - h[y * n + ((x + n - 1) & (n - 1))];
                    float dy = h[((y + 1) & (n - 1)) * n + x] - h[((y + n - 1) & (n - 1)) * n + x];
                    // The groove right next to a raised line lies in its shadow.
                    float around = 0f;
                    for (int k = 0; k < 8; k++)
                        around += h[((y + (k < 3 ? -2 : (k < 5 ? 0 : 2)) + n) & (n - 1)) * n + ((x + (k == 0 || k == 3 || k == 5 ? -2 : (k == 2 || k == 4 || k == 7 ? 2 : 0)) + n) & (n - 1))];
                    float shade = 205f - 100f * Math.Max(0f, around / 8f - c) + 30f * c;
                    Mips[0][y * n + x] = Pack(c * inlay, 128f - dx * 60f * depth, 128f - dy * 60f * depth, shade);
                }
            for (int m = 1; m < Mips.Length; m++)
            {
                int w = n >> m, pw = w * 2;
                int[] from = Mips[m - 1], to = Mips[m] = new int[w * w];
                for (int y = 0; y < w; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int a = from[y * 2 * pw + x * 2], b = from[y * 2 * pw + x * 2 + 1], c = from[(y * 2 + 1) * pw + x * 2], e = from[(y * 2 + 1) * pw + x * 2 + 1];
                        int v = 0;
                        for (int s = 0; s < 32; s += 8) v |= (int)((uint)(((a >> s & 255) + (b >> s & 255) + (c >> s & 255) + (e >> s & 255) + 2) >> 2) << s);
                        to[y * w + x] = v;
                    }
            }
        }

        private static int Pack(float mix, float dx, float dy, float shade)
        {
            return (int)((uint)B(mix) << 24) | B(dx) << 16 | B(dy) << 8 | B(shade);
        }

        private static int B(float v) { return Math.Max(0, Math.Min(255, (int)(v + 0.5f))); }

        private static Pen Line(float w)
        {
            Pen p = new Pen(Color.White, w);
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        private static void Curl(Graphics g, Pen p, float x, float y, float r, float start, float turns)
        {
            PointF[] pts = new PointF[22];
            for (int i = 0; i < pts.Length; i++)
            {
                float t = i / (float)(pts.Length - 1), a = start + turns * 6.2832f * t, q = r * (1f - 0.86f * t);
                pts[i] = new PointF(x + (float)Math.Cos(a) * q, y + (float)Math.Sin(a) * q);
            }
            g.DrawCurve(p, pts);
        }

        // Engraved tendrils for metal.
        private static void DrawScroll(Graphics g, float n)
        {
            using (Pen p = Line(n * 0.042f))
            using (Pen thin = Line(n * 0.024f))
            {
                for (int i = -1; i <= 1; i++)
                {
                    float x = i * n;
                    PointF[] stem = new PointF[17];
                    for (int k = 0; k < 17; k++) stem[k] = new PointF(x + n * k / 16f, n * (0.5f + 0.17f * (float)Math.Sin(k / 16.0 * Math.PI * 2.0)));
                    g.DrawCurve(p, stem);
                    Curl(g, p, x + n * 0.25f, n * 0.38f, n * 0.17f, 1.4f, 1.2f);
                    Curl(g, p, x + n * 0.75f, n * 0.62f, n * 0.17f, -1.7f, 1.2f);
                    Curl(g, thin, x + n * 0.02f, n * 0.20f, n * 0.12f, 0.4f, -1.1f);
                    Curl(g, thin, x + n * 0.52f, n * 0.80f, n * 0.12f, 3.4f, -1.1f);
                    Curl(g, thin, x + n * 1.02f, n * 0.20f, n * 0.12f, 0.4f, -1.1f);
                }
            }
        }

        // The cheeks of a peach: pale at the bottom, red towards the top, with fine freckles.
        private static void DrawBlush(Graphics g, float n)
        {
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0f, -1f, n, n + 2f), Color.Black, Color.White, 90f))
            {
                b.Blend = new Blend { Positions = new float[] { 0f, 0.22f, 0.55f, 0.85f, 1f }, Factors = new float[] { 0f, 0.05f, 0.42f, 0.90f, 1f } };
                g.FillRectangle(b, 0f, 0f, n, n);
            }
            Random rng = new Random(5);
            using (SolidBrush light = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
            using (SolidBrush dark = new SolidBrush(Color.FromArgb(46, 0, 0, 0)))
                for (int i = 0; i < 150; i++)
                {
                    float r = n * (0.006f + 0.010f * (float)rng.NextDouble());
                    g.FillEllipse((i & 1) == 0 ? light : dark, n * (float)rng.NextDouble(), n * (0.12f + 0.80f * (float)rng.NextDouble()), r, r);
                }
        }

        // Cloth patterns: V runs across the ribbon and does not repeat, so the borders at 0 and 1 are part of the picture.
        private static void Border(Graphics g, float n)
        {
            using (SolidBrush b = new SolidBrush(Color.White))
            {
                g.FillRectangle(b, 0f, 0f, n, n * 0.095f);
                g.FillRectangle(b, 0f, n * 0.905f, n, n * 0.095f);
            }
            using (Pen thin = Line(n * 0.020f))
            {
                g.DrawLine(thin, 0f, n * 0.15f, n, n * 0.15f);
                g.DrawLine(thin, 0f, n * 0.85f, n, n * 0.85f);
            }
        }

        private static void DrawClouds(Graphics g, float n)
        {
            Border(g, n);
            using (Pen p = Line(n * 0.034f))
                for (int i = -1; i <= 1; i++)
                {
                    float x = i * n;
                    Curl(g, p, x + n * 0.24f, n * 0.42f, n * 0.115f, 3.2f, 1.25f);
                    Curl(g, p, x + n * 0.42f, n * 0.38f, n * 0.095f, -0.1f, -1.25f);
                    g.DrawArc(p, x + n * 0.10f, n * 0.44f, n * 0.44f, n * 0.14f, 10f, 160f);
                    Curl(g, p, x + n * 0.74f, n * 0.62f, n * 0.105f, 0.0f, -1.25f);
                    Curl(g, p, x + n * 0.90f, n * 0.66f, n * 0.080f, 3.1f, 1.2f);
                    g.DrawArc(p, x + n * 0.64f, n * 0.68f, n * 0.38f, n * 0.10f, 10f, 160f);
                }
        }

        private static void DrawScales(Graphics g, float n)
        {
            Border(g, n);
            using (Pen p = Line(n * 0.022f))
            using (SolidBrush dot = new SolidBrush(Color.White))
                for (int row = 0; row < 5; row++)
                    for (int i = -1; i <= 4; i++)
                    {
                        float s = n * 0.25f, x = i * s + (row & 1) * s * 0.5f, y = n * (0.20f + row * 0.125f);
                        g.DrawArc(p, x, y - s * 0.42f, s, s * 0.9f, 0f, 180f);
                        g.FillEllipse(dot, x + s * 0.44f, y + s * 0.16f, s * 0.12f, s * 0.12f);
                    }
        }

        private static void DrawWaves(Graphics g, float n)
        {
            Border(g, n);
            using (Pen p = Line(n * 0.022f))
                for (int row = 0; row < 4; row++)
                    for (int i = -1; i <= 2; i++)
                    {
                        float s = n * 0.5f, x = i * s + (row & 1) * s * 0.5f, y = n * (0.36f + row * 0.15f);
                        for (int k = 0; k < 3; k++)
                        {
                            float r = s * (0.48f - k * 0.13f);
                            g.DrawArc(p, x + s * 0.5f - r, y - r * 0.62f, r * 2f, r * 1.24f, 180f, 180f);
                        }
                    }
        }

        private static void DrawStars(Graphics g, float n)
        {
            Border(g, n);
            using (SolidBrush b = new SolidBrush(Color.White))
                for (int i = 0; i < 22; i++)
                {
                    float x = n * PortalSurface.Hash(i, 1, 71), y = n * (0.20f + 0.60f * PortalSurface.Hash(i, 2, 71));
                    float r = n * (i % 5 == 0 ? 0.075f : 0.018f + 0.018f * PortalSurface.Hash(i, 3, 71));
                    PointF[] star = new PointF[8];
                    for (int side = -1; side <= 1; side++)
                    {
                        for (int k = 0; k < 8; k++)
                        {
                            double a = k * Math.PI / 4.0;
                            float q = (k & 1) == 0 ? r : r * 0.26f;
                            star[k] = new PointF(x + side * n + (float)Math.Cos(a) * q, y + (float)Math.Sin(a) * q);
                        }
                        g.FillPolygon(b, star);
                    }
                }
        }

        private static void DrawSwirl(Graphics g, float n)
        {
            for (int i = 0; i < 7; i++)
                using (Pen p = new Pen(Color.FromArgb(120, 255, 255, 255), n * (0.02f + 0.05f * PortalSurface.Hash(i, 4, 9))))
                    for (int side = -1; side <= 1; side++)
                    {
                        PointF[] pts = new PointF[13];
                        for (int k = 0; k < 13; k++)
                            pts[k] = new PointF(side * n + n * k / 12f, n * (i / 7f + 0.10f * (float)Math.Sin(k / 12.0 * Math.PI * 4.0 + i * 1.7)));
                        g.DrawCurve(p, pts);
                    }
        }
    }

    // =========================================================================
    // MESHES
    // =========================================================================
    internal struct GearVertex
    {
        public V3 P, N;
        public float U, V, Shade;
    }

    internal sealed class GearMesh
    {
        public readonly List<GearVertex> Vertices = new List<GearVertex>();
        public readonly List<int> Corners = new List<int>();        // three per triangle
        public readonly List<GearMat> Materials = new List<GearMat>();      // one per triangle
        public readonly List<bool> Closed = new List<bool>();       // one per triangle: part of a solid, so its inside is never seen
        public readonly List<int> Groups = new List<int>();         // one per triangle: the smooth sheet it belongs to, negative = a wire or stud, 0 = a face of its own
        private bool _solid;
        private int _sheets;
        private bool _wire;

        // The same piece with fewer corners, for when it is so small on screen that they would share a pixel anyway.
        public GearMesh Small;
        public float SmallBelow = 1.3f;     // scale from which on the full mesh pays off
        public static bool Coarse;          // building such a small one now

        public delegate V3 Surface(float s, float t);

        // The finished mesh, for drawing.
        public GearVertex[] Points { get { if (_points == null) Freeze(); return _points; } }
        public int[] Indices { get { if (_points == null) Freeze(); return _indices; } }
        public GearMat[] Skins { get { if (_points == null) Freeze(); return _skins; } }
        public bool[] Solid { get { if (_points == null) Freeze(); return _solids; } }

        public int[] Sheets { get { if (_points == null) Freeze(); return _groups; } }

        private int[] _groups;
        private GearVertex[] _points;
        private int[] _indices;
        private GearMat[] _skins;
        private bool[] _solids;

        private void Freeze()
        {
            _indices = Corners.ToArray();
            _skins = Materials.ToArray();
            _solids = Closed.ToArray();
            _groups = Groups.ToArray();
            _points = Vertices.ToArray();
        }

        // The same piece, but thicker: "low" times as thick at -half, "high" times at +half. into: one made before that is no longer needed.
        public GearMesh Swollen(GearMesh into, float half, float low, float high)
        {
            GearVertex[] from = Points;
            GearMesh m = into == null ? new GearMesh() : into;
            if (m._points == null || m._points.Length != from.Length) m._points = new GearVertex[from.Length];
            m._indices = _indices; m._skins = _skins; m._solids = _solids; m._groups = _groups;
            for (int i = 0; i < from.Length; i++)
            {
                GearVertex v = from[i];
                float k = low + (high - low) * Math.Max(0f, Math.Min(1f, (v.P.Y + half) / (2f * half)));
                v.P.X *= k;
                v.P.Z *= k;
                m._points[i] = v;
            }
            return m;
        }

        // A smooth sheet. s and t run 0..1; uv: how often the pattern repeats along each.
        public GearMesh Sheet(GearMat mat, int ns, int nt, float us, float vt, Surface f)
        {
            int first = Vertices.Count;
            const float E = 0.004f;
            if (!_solid || _wire) _sheets++;
            for (int j = 0; j <= nt; j++)
                for (int i = 0; i <= ns; i++)
                {
                    float s = i / (float)ns, t = j / (float)nt;
                    GearVertex v = new GearVertex();
                    v.P = f(s, t);
                    v.N = V3.Cross(f(s + E, t) - f(s - E, t), f(s, t + E) - f(s, t - E)).Unit();
                    v.U = s * us * GearPattern.Size;
                    v.V = t * vt * GearPattern.Size;
                    v.Shade = 1f;
                    Vertices.Add(v);
                }
            for (int j = 0; j < nt; j++)
                for (int i = 0; i < ns; i++)
                {
                    int a = first + j * (ns + 1) + i;
                    Add(mat, a, a + 1, a + ns + 2);
                    Add(mat, a, a + ns + 2, a + ns + 1);
                }
            return this;
        }

        public void Add(GearMat mat, int a, int b, int c)
        {
            Corners.Add(a); Corners.Add(b); Corners.Add(c);
            Materials.Add(mat);
            Closed.Add(_solid);
            Groups.Add(_solid ? (_wire ? -_sheets : 0) : _sheets);
        }

        // Makes the normals of the vertices from "first" on point away from the core of the solid they belong to.
        private void TurnOut(int first, Func<float, V3> core, int columns)
        {
            for (int i = first; i < Vertices.Count; i++)
            {
                GearVertex v = Vertices[i];
                if (V3.Dot(v.N, v.P - core((i - first) % columns / (float)(columns - 1))) >= 0f) continue;
                v.N = v.N * -1f;
                Vertices[i] = v;
            }
        }

        // One flat, sharp-edged face of a solid around the point "core".
        public void Face(GearMat mat, V3 core, params V3[] p)
        {
            V3 n = V3.Cross(p[1] - p[0], p[2] - p[0]).Unit();
            if (V3.Dot(n, (p[0] + p[1] + p[2]) * (1f / 3f) - core) < 0f) n = n * -1f;
            _solid = true;
            int first = Vertices.Count;
            for (int i = 0; i < p.Length; i++)
            {
                GearVertex v = new GearVertex();
                v.P = p[i];
                v.N = n;
                v.Shade = 1f;
                Vertices.Add(v);
            }
            for (int i = 2; i < p.Length; i++) Add(mat, first, first + i - 1, first + i);
            _solid = false;
        }

        public GearMesh Ball(GearMat mat, V3 c, float r)
        {
            Round(mat, c, r, Coarse ? 14 : 16, Coarse ? 8 : 10, 2f);
            return this;
        }

        // A closed body around the origin: s runs once around it, t from its bottom to its top.
        public GearMesh Lump(GearMat mat, int around, int up, Surface f)
        {
            int first = Vertices.Count;
            _solid = _wire = true;
            Sheet(mat, around, up, 1f, 0.92f, f);
            _solid = _wire = false;
            for (int i = first; i < Vertices.Count; i++)
            {
                GearVertex v = Vertices[i];
                int row = (i - first) / (around + 1);
                if (row == 0 || row == up) v.N = v.P.Unit();        // all corners meet there
                else if (V3.Dot(v.N, v.P) < 0f) v.N = v.N * -1f;
                Vertices[i] = v;
            }
            return this;
        }

        // A stud.
        public void Rivet(GearMat mat, V3 c, float r) { Round(mat, c, r, Coarse ? 5 : 6, Coarse ? 3 : 4, 1f); }

        private void Round(GearMat mat, V3 c, float r, int around, int up, float repeat)
        {
            int first = Vertices.Count;
            _solid = _wire = true;
            Sheet(mat, around, up, repeat, 1f, delegate(float s, float t)
            {
                float a = s * 6.2832f, b = (t - 0.5f) * 3.1416f, q = (float)Math.Cos(b);
                return new V3(c.X + r * q * (float)Math.Cos(a), c.Y + r * (float)Math.Sin(b), c.Z + r * q * (float)Math.Sin(a));
            });
            _solid = _wire = false;
            for (int i = first; i < Vertices.Count; i++)
            {
                GearVertex v = Vertices[i];
                v.N = (v.P - c).Unit();
                Vertices[i] = v;
            }
        }

        // A round wire along a path. thick: radius at 0..1 along it.
        public GearMesh Wire(GearMat mat, int steps, int sides, Func<float, V3> path, Func<float, float> thick)
        {
            int first = Vertices.Count;
            if (Coarse && sides > 4) sides--;
            _solid = _wire = true;
            Sheet(mat, steps, sides, steps * 0.10f, 0.5f, delegate(float s, float t)
            {
                V3 p = path(s), along = (path(s + 0.01f) - path(s - 0.01f)).Unit();
                // A slanted reference that no ring or tendril of the models ever runs along, so the wire does not twist.
                V3 n = V3.Cross(along, new V3(0.5f, 0.35f, 0.8f)).Unit(), b = V3.Cross(along, n);
                float a = t * 6.2832f, r = thick(Math.Max(0f, Math.Min(1f, s)));
                return p + n * (r * (float)Math.Cos(a)) + b * (r * (float)Math.Sin(a));
            });
            _solid = _wire = false;
            TurnOut(first, path, steps + 1);
            return this;
        }

        // A brilliant-cut stone facing "front" in a metal setting.
        public GearMesh Gem(GearMat mat, GearMat setting, V3 c, V3 front, V3 up, float w, float h)
        {
            front = front.Unit();
            V3 right = V3.Cross(up, front).Unit();
            up = V3.Cross(front, right);
            int n = !Coarse ? 10 : (Math.Max(w, h) < 3.2f ? 6 : 8);
            float depth = Math.Min(w, h) * 0.55f;
            V3[] rim = new V3[n], table = new V3[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * 6.2832f / n, b = (i + 0.5f) * 6.2832f / n;
                rim[i] = c + right * (w * (float)Math.Cos(a)) + up * (h * (float)Math.Sin(a)) + front * (depth * 0.25f);
                table[i] = c + right * (w * 0.56f * (float)Math.Cos(b)) + up * (h * 0.56f * (float)Math.Sin(b)) + front * depth;
            }
            V3 core = c - front * (depth * 0.5f);
            Face(mat, core, table);
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n;
                Face(mat, core, rim[i], rim[k], table[i]);
                Face(mat, core, table[i], rim[k], table[k]);
            }
            V3 r = right, u = up, f = front;
            float claw = Math.Min(w, h) * (Coarse ? 0.23f : 0.20f);
            return Wire(setting, Coarse ? n + 2 : 14, Coarse ? 3 : 4, delegate(float s)
            {
                return c + r * (w * 1.08f * (float)Math.Cos(s * 6.2832f)) + u * (h * 1.08f * (float)Math.Sin(s * 6.2832f)) + f * (depth * 0.16f);
            }, delegate(float s) { return claw; });
        }

        // A blade or feather with a sharp ridge: starts at "root", bends from "dir" towards "bend", flat across "side".
        public GearMesh Blade(GearMat mat, V3 root, V3 dir, V3 bend, V3 side, float length, float width, float thick)
        {
            int n = !Coarse ? 6 : (length < 12f ? 3 : 4);
            V3 u = dir.Unit();
            side = (side - u * V3.Dot(side, u)).Unit();
            V3 p = root;
            V3[] left = new V3[n + 1], right = new V3[n + 1], top = new V3[n + 1], low = new V3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                V3 along = (dir.Unit() * (1f - t * 0.75f) + bend * t).Unit();
                V3 across = (side - along * V3.Dot(side, along)).Unit(), ridge = V3.Cross(across, along);
                float w = width * (float)Math.Pow(Math.Max(0f, Math.Sin(Math.PI * Math.Min(1f, 0.22f + 0.78f * t))), 0.8) * (1f - 0.35f * t);
                if (i == n) w = 0f;
                left[i] = p - across * w;
                right[i] = p + across * w;
                top[i] = p + ridge * (thick * (1f - t));
                low[i] = p - ridge * (thick * (1f - t));
                p = p + along * (length / n);
            }
            for (int i = 0; i < n; i++)
            {
                V3 core = (left[i] + right[i] + left[i + 1] + right[i + 1]) * 0.25f;
                Face(mat, core, left[i], left[i + 1], top[i + 1], top[i]);
                Face(mat, core, top[i], top[i + 1], right[i + 1], right[i]);
                Face(mat, core, right[i], right[i + 1], low[i + 1], low[i]);
                Face(mat, core, low[i], low[i + 1], left[i + 1], left[i]);
            }
            return this;
        }

        // A six-sided crystal standing on "root" along "dir".
        public GearMesh Crystal(GearMat mat, V3 root, V3 dir, float length, float r)
        {
            dir = dir.Unit();
            V3 a = V3.Cross(dir, Math.Abs(dir.Z) > 0.8f ? new V3(1f, 0f, 0f) : new V3(0f, 0f, 1f)).Unit(), b = V3.Cross(dir, a);
            V3 tip = root + dir * length;
            for (int i = 0; i < 6; i++)
            {
                float p = i * 1.0472f, q = (i + 1) * 1.0472f;
                V3 d0 = a * (r * (float)Math.Cos(p)) + b * (r * (float)Math.Sin(p)), d1 = a * (r * (float)Math.Cos(q)) + b * (r * (float)Math.Sin(q));
                V3 m0 = root + dir * (length * 0.52f), low0 = root + d0 * 0.55f, low1 = root + d1 * 0.55f;
                Face(mat, (root + m0) * 0.5f, low0, low1, m0 + d1, m0 + d0);
                Face(mat, m0, m0 + d0, m0 + d1, tip);
            }
            return this;
        }
    }

    // =========================================================================
    // DRAWS MESHES FOR ONE PLACE IN THE FRAME (behind the head, around the body, ...)
    // =========================================================================
    internal sealed class GearBatch : ILayerSource
    {
        // Where a triangle lies: all that is needed to find out what it covers.
        private struct Edges
        {
            public float X0, Y0, W1X, W1Y, W2X, W2Y;
            public float Z0, Z1, Z2;
            public int MinX, MaxX, MinY, MaxY;
        }

        // What it looks like.
        private struct Tri
        {
            public float Nx0, Nx1, Nx2, Ny0, Ny1, Ny2, S0, S1, S2, U0, U1, U2, V0, V1, V2;
            public float TuX, TuY, TvX, TvY;       // which way the pattern runs on screen
            public int Mip;
        }

        private struct Moved
        {
            public float X, Y, Z, Nx, Ny, Nz, U, V, Shade;
            public int Ready;
        }

        // One thing to draw: a mesh at its place, or cloth that is still to be woven.
        private struct Job
        {
            public GearMesh Mesh;
            public GearFrame Frame;
            public int Part;
            public Action<GearBatch> Weave;
        }

        private readonly List<Job> _jobs = new List<Job>();
        private int _cost;
        private int _x, _w;         // left edge in pixels and width in samples of everything in here

        private Tri[] _tris = new Tri[1024];
        private Edges[] _edges = new Edges[1024];
        private GearMaterial[] _skins = new GearMaterial[1024];
        private int[] _rows = new int[1024];        // first and last sample row of each triangle, close together for the search
        private int[] _smooth = new int[1024];      // triangles with the same number (not 0) form one smooth surface
        private int _smoothBase;
        private int _count;
        private Moved[] _moved = new Moved[2048];
        private float _near, _far;      // depth of everything in here
        // What each sample of the rows at work shows: depth << 16 | number of the triangle plus one. One small block per core
        // that all batches share, so it stays in the processor's cache. All zero between two uses.
        [ThreadStatic] private static uint[] _cells;
        private const int MostTriangles = 65535;
        private int _left, _top, _right, _bottom;      // in samples

        // Light that travels over everything in the batch now and then: position along the diagonal, in pixels.
        public float GlintAt = float.NaN;
        public float GlintWidth = 14f;

        public void Clear()
        {
            _count = 0;
            _smoothBase = 0;
            _jobs.Clear();
            _cost = 0;
            _near = float.MinValue;
            _far = float.MaxValue;
            _left = _top = int.MaxValue;
            _right = _bottom = int.MinValue;
        }

        public GearBatch() { Clear(); }

        // part: 0 = everything, +1 = only what lies in front of the middle of the piece, -1 = only what lies behind it.
        public void Add(GearMesh mesh, GearFrame f, int part)
        {
            Job j = new Job();
            j.Mesh = f.Scale < mesh.SmallBelow && mesh.Small != null ? mesh.Small : mesh;
            j.Frame = f;
            j.Part = part;
            _jobs.Add(j);
            _cost += j.Mesh.Skins.Length * 50;
        }

        // Cloth: weave calls AddSheet when the frame is put together, possibly on another core.
        public void Add(Action<GearBatch> weave, int cost)
        {
            Job j = new Job();
            j.Weave = weave;
            _jobs.Add(j);
            _cost += cost;
        }

        private unsafe void Place(GearMesh mesh, GearFrame f, int part)
        {
            GearVertex[] vertices = mesh.Points;
            int n = vertices.Length;
            if (_moved.Length < n) _moved = new Moved[n * 2];
            V3 fx = f.F * f.Scale, fy = f.U * f.Scale, fz = f.S * f.Scale;
            GearMat last = GearMat.Count;
            GearMaterial g = null;
            GearMat[] mats = mesh.Skins;
            bool[] closed = mesh.Solid;
            int[] sheets = mesh.Sheets;
            int most = 0;
            fixed (GearVertex* source = vertices)
            fixed (Moved* moved = _moved)
            fixed (int* corners = mesh.Indices)
            {
                // First only which way everything faces: about half of it turns out to be hidden.
                for (int i = 0; i < n; i++)
                {
                    moved[i].Nz = f.F.Z * source[i].N.X + f.U.Z * source[i].N.Y + f.S.Z * source[i].N.Z;
                    moved[i].Ready = 0;
                }
                for (int i = 0, k = 0; i < mats.Length; i++, k += 3)
                {
                    int a = corners[k], b = corners[k + 1], c = corners[k + 2];
                    if (closed[i] && moved[a].Nz < 0f && moved[b].Nz < 0f && moved[c].Nz < 0f) continue;     // the far side of a solid
                    for (int q = 0; q < 3; q++)
                    {
                        int at = corners[k + q];
                        Moved* m = moved + at;
                        if (m->Ready != 0) continue;
                        GearVertex* v = source + at;
                        float x = v->P.X, y = v->P.Y, z = v->P.Z;
                        m->X = f.O.X + fx.X * x + fy.X * y + fz.X * z;
                        m->Y = f.O.Y + fx.Y * x + fy.Y * y + fz.Y * z;
                        m->Z = f.O.Z + fx.Z * x + fy.Z * y + fz.Z * z;
                        x = v->N.X; y = v->N.Y; z = v->N.Z;
                        m->Nx = f.F.X * x + f.U.X * y + f.S.X * z;
                        m->Ny = f.F.Y * x + f.U.Y * y + f.S.Y * z;
                        m->U = v->U;
                        m->V = v->V;
                        m->Shade = v->Shade;
                        m->Ready = 1;
                    }
                    if (mats[i] != last) { last = mats[i]; g = GearMaterial.Get(last); }
                    int sheet = sheets[i];
                    if (Math.Abs(sheet) > most) most = Math.Abs(sheet);
                    Emit(moved + a, moved + b, moved + c, g, part, f.O.Z, sheet == 0 ? 0 : (sheet > 0 ? _smoothBase + sheet : sheet - _smoothBase));
                }
                _smoothBase += most;
            }
        }

        // A sheet given point by point on screen (cloth, whiskers): rows of "across" points, normals from its shape.
        public unsafe void AddSheet(GearMat mat, V3[] points, float[] u, int across, int rows, float vRepeat, int part, float middleZ)
        {
            int n = across * rows;
            if (_moved.Length < n) _moved = new Moved[n * 2];
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < across; i++)
                {
                    int at = j * across + i;
                    V3 du = points[Math.Min(rows - 1, j + 1) * across + i] - points[Math.Max(0, j - 1) * across + i];
                    V3 dv = points[j * across + Math.Min(across - 1, i + 1)] - points[j * across + Math.Max(0, i - 1)];
                    V3 nn = V3.Cross(du, dv).Unit();
                    Moved m = new Moved();
                    m.X = points[at].X; m.Y = points[at].Y; m.Z = points[at].Z;
                    m.Nx = nn.X; m.Ny = nn.Y; m.Nz = nn.Z;
                    m.U = u[j];
                    m.V = (0.5f + (i / (float)(across - 1)) * (GearPattern.Size - 1f)) * vRepeat;
                    m.Shade = 1f;
                    _moved[at] = m;
                }
            GearMaterial g = GearMaterial.Get(mat);
            int whole = ++_smoothBase;
            fixed (Moved* moved = _moved)
                for (int j = 0; j < rows - 1; j++)
                    for (int i = 0; i < across - 1; i++)
                    {
                        Moved* a = moved + j * across + i;
                        Emit(a, a + 1, a + across + 1, g, part, middleZ, whole);
                        Emit(a, a + across + 1, a + across, g, part, middleZ, whole);
                    }
        }

        // A painted skin given point by point on screen: rows of "across" points. round: it closes to a tube, whose inside nobody sees.
        // u, v: the place of every point in the picture, in its pixels.
        public unsafe void AddSkin(GearMaterial skin, V3[] points, float[] u, float[] v, int first, int across, int rows, bool round, float shade)
        {
            int n = across * rows;
            if (_moved.Length < n) _moved = new Moved[n * 2];
            for (int j = 0; j < rows; j++)
            {
                V3 mid = new V3();
                if (round) { for (int i = 0; i < across - 1; i++) mid = mid + points[first + j * across + i]; mid = mid * (1f / (across - 1)); }
                float vote = 0f;
                for (int i = 0; i < across; i++)
                {
                    int at = j * across + i, w = across - 1;
                    int left = round ? (i + w - 1) % w : Math.Max(0, i - 1), right = round ? (i + 1) % w : Math.Min(w, i + 1);
                    V3 p = points[first + at];
                    V3 du = points[first + Math.Min(rows - 1, j + 1) * across + i] - points[first + Math.Max(0, j - 1) * across + i];
                    V3 dv = points[first + j * across + right] - points[first + j * across + left];
                    V3 nn = V3.Cross(du, dv).Unit();
                    if (round) vote += V3.Dot(nn, p - mid);
                    Moved m = new Moved();
                    m.X = p.X; m.Y = p.Y; m.Z = p.Z;
                    m.Nx = nn.X; m.Ny = nn.Y; m.Nz = nn.Z;
                    m.U = u[first + at]; m.V = v[first + at];
                    m.Shade = shade;
                    _moved[at] = m;
                }
                if (vote < 0f) for (int i = 0; i < across; i++) { int at = j * across + i; _moved[at].Nx *= -1f; _moved[at].Ny *= -1f; _moved[at].Nz *= -1f; }
            }
            int whole = ++_smoothBase;
            fixed (Moved* moved = _moved)
                for (int j = 0; j < rows - 1; j++)
                    for (int i = 0; i < across - 1; i++)
                    {
                        Moved* a = moved + j * across + i;
                        if (round && a->Nz < 0f && a[1].Nz < 0f && a[across].Nz < 0f && a[across + 1].Nz < 0f) continue;
                        Emit(a, a + 1, a + across + 1, skin, 0, 0f, whole);
                        Emit(a, a + across + 1, a + across, skin, 0, 0f, whole);
                    }
        }

        private unsafe void Emit(Moved* a, Moved* b, Moved* c, GearMaterial mat, int part, float middleZ, int smooth)
        {
            if (_count == _tris.Length)
            {
                if (_count * 2 > MostTriangles + 1) return;
                Array.Resize(ref _edges, _count * 2);
                Array.Resize(ref _tris, _count * 2);
                Array.Resize(ref _rows, _count * 2);
                Array.Resize(ref _skins, _count * 2);
                Array.Resize(ref _smooth, _count * 2);
            }
            {
                if (part != 0 && (a->Z + b->Z + c->Z) * (1f / 3f) >= middleZ != part > 0) return;
                // Twice the resolution in both directions. Samples lie in the middle of their squares.
                float x0 = a->X * 2f, y0 = a->Y * 2f, x1 = b->X * 2f, y1 = b->Y * 2f, x2 = c->X * 2f, y2 = c->Y * 2f;
                float minY = y0 < y1 ? (y0 < y2 ? y0 : y2) : (y1 < y2 ? y1 : y2), maxY = y0 > y1 ? (y0 > y2 ? y0 : y2) : (y1 > y2 ? y1 : y2);
                int top = Ceiling(minY - 0.501f), bottom = Ceiling(maxY - 0.499f) - 1;
                if (top > bottom) return;
                float minX = x0 < x1 ? (x0 < x2 ? x0 : x2) : (x1 < x2 ? x1 : x2), maxX = x0 > x1 ? (x0 > x2 ? x0 : x2) : (x1 > x2 ? x1 : x2);
                int left = Ceiling(minX - 0.501f), right = Ceiling(maxX - 0.499f) - 1;
                if (left > right) return;
                float area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
                if (!(area > 0.004f || area < -0.004f)) return;
                float inv = 1f / area;
                fixed (Edges* e = &_edges[_count])
                fixed (Tri* t = &_tris[_count])
                {
                    e->X0 = x0; e->Y0 = y0;
                    e->W1X = (y2 - y0) * inv; e->W1Y = (x0 - x2) * inv;
                    e->W2X = (y0 - y1) * inv; e->W2Y = (x1 - x0) * inv;
                    e->Z0 = a->Z; e->Z1 = b->Z - a->Z; e->Z2 = c->Z - a->Z;
                    e->MinX = left; e->MaxX = right; e->MinY = top; e->MaxY = bottom;
                    if (a->Z > _near) _near = a->Z;
                    if (b->Z > _near) _near = b->Z;
                    if (c->Z > _near) _near = c->Z;
                    if (a->Z < _far) _far = a->Z;
                    if (b->Z < _far) _far = b->Z;
                    if (c->Z < _far) _far = c->Z;
                    float flip = a->Nz + b->Nz + c->Nz < 0f ? -1f : 1f;     // both sides of a sheet are lit
                    t->Nx0 = a->Nx * flip; t->Nx1 = b->Nx * flip - t->Nx0; t->Nx2 = c->Nx * flip - t->Nx0;
                    t->Ny0 = a->Ny * flip; t->Ny1 = b->Ny * flip - t->Ny0; t->Ny2 = c->Ny * flip - t->Ny0;
                    t->S0 = a->Shade; t->S1 = b->Shade - a->Shade; t->S2 = c->Shade - a->Shade;
                    t->U0 = a->U; t->U1 = b->U - a->U; t->U2 = c->U - a->U;
                    t->V0 = a->V; t->V1 = b->V - a->V; t->V2 = c->V - a->V;
                    t->Mip = 0;
                    if (mat.Pattern != null || mat.Paint != null)
                    {
                        float ux = t->U1 * e->W1X + t->U2 * e->W2X, uy = t->U1 * e->W1Y + t->U2 * e->W2Y;
                        float vx = t->V1 * e->W1X + t->V2 * e->W2X, vy = t->V1 * e->W1Y + t->V2 * e->W2Y;
                        float lu = (float)Math.Sqrt(ux * ux + uy * uy), lv = (float)Math.Sqrt(vx * vx + vy * vy);
                        float ku = lu > 1e-6f ? 1f / lu : 0f, kv = lv > 1e-6f ? 1f / lv : 0f;
                        t->TuX = ux * ku; t->TuY = uy * ku; t->TvX = vx * kv; t->TvY = vy * kv;
                        float dense = Math.Max(lu, lv) * 2f;     // seen once per pixel, not once per sample
                        int most = (mat.Paint ?? mat.Pattern.Mips).Length - 1;
                        while (t->Mip < most && dense > 1.45f) { t->Mip++; dense *= 0.5f; }
                    }
                }
                _skins[_count] = mat;
                _smooth[_count] = smooth;
                _rows[_count] = Math.Max(-32000, Math.Min(32000, top)) << 16 | (Math.Max(-32000, Math.Min(32000, bottom)) & 0xFFFF);
                _count++;
                if (left < _left) _left = left;
                if (right > _right) _right = right;
                if (top < _top) _top = top;
                if (bottom > _bottom) _bottom = bottom;
            }
        }

        private static int Ceiling(float v)
        {
            int i = (int)v;
            return v > i ? i + 1 : i;
        }

        // Hands the collected meshes to the surface as one layer.
        public void Draw(LayeredCanvas canvas)
        {
            if (_jobs.Count > 0) canvas.Add(this, _cost);
        }

        // Turns, sorts out and measures everything that was collected.
        void ILayerSource.Prepare(int width, int height, out int top, out int bottom)
        {
            for (int i = 0; i < _jobs.Count; i++)
            {
                Job j = _jobs[i];
                if (j.Weave != null) j.Weave(this);
                else Place(j.Mesh, j.Frame, j.Part);
            }
            _jobs.Clear();
            top = bottom = 0;
            if (_count == 0) return;
            int left = Math.Max(0, _left >> 1), right = Math.Min(width, (_right >> 1) + 1);
            top = Math.Max(0, _top >> 1);
            bottom = Math.Min(height, (_bottom >> 1) + 1);
            if (left >= right || top >= bottom) { top = bottom = 0; return; }
            _x = left;
            _w = (right - left) * 2;
        }

        // First finds out which triangle every sample shows, then colours each triangle once per pixel it is seen in.
        unsafe void ILayerSource.Draw(LayeredCanvas canvas, int fromRow, int toRow)
        {
            int s0 = fromRow * 2, s1 = toRow * 2;       // sample rows on screen
            int left = _x, w = _w, ox = _x * 2, count = _count;
            if (_cells == null || _cells.Length < w * (s1 - s0)) _cells = new uint[Math.Max(65536, w * (s1 - s0) * 5 / 4)];
            float deep = 65000f / Math.Max(1f, _near - _far), offset = 1.5f - _far * deep;
            int fold = (int)(3f * deep);
            int* first = stackalloc int[toRow - fromRow], last = stackalloc int[toRow - fromRow];      // the part of each row that got something
            for (int i = 0; i < toRow - fromRow; i++) { first[i] = w; last[i] = -1; }
            fixed (uint* cells = _cells)
            {
                for (int i = 0; i < count; i++)
                {
                    if (_rows[i] >> 16 >= s1 || (short)_rows[i] < s0) continue;
                    if (_skins[i].Cut != null) CoverCut(ref _edges[i], ref _tris[i], _skins[i].Cut[_tris[i].Mip], (uint)i + 1u, cells, deep, offset, ox, w, s0, s1, first, last);
                    else Cover(ref _edges[i], (uint)i + 1u, cells, deep, offset, ox, w, s0, s1, first, last);
                }

                bool glint = !float.IsNaN(GlintAt);
                for (int y = fromRow; y < toRow; y++)
                {
                    uint* a = cells + (y - fromRow) * 2 * w, b = a + w;
                    int* d = canvas.Row(y) + left;
                    int lo = first[y - fromRow] & ~1, hi = last[y - fromRow] | 1;
                    if (lo > hi) continue;
                    for (int x = lo; x <= hi; x += 2)
                    {
                        if ((*(long*)(a + x) | *(long*)(b + x)) == 0L) continue;
                        int p = (int)(a[x] & 0xFFFFu), q = (int)(a[x + 1] & 0xFFFFu), r = (int)(b[x] & 0xFFFFu), s = (int)(b[x + 1] & 0xFFFFu);
                        uint c;
                        int n;
                        if (p == q && r == s && p == r) c = 0xFF000000u | Colour(ref _edges[p - 1], ref _tris[p - 1], _skins[p - 1], ox + x + 1f, y * 2 + 1f);
                        else if ((n = OneSurface(p, q, r, s, a + x, b + x, fold)) != 0)
                        {
                            // Pieces of the same cloth or plate: one look in the middle is as good as four.
                            int one = p != 0 ? p : (q != 0 ? q : (r != 0 ? r : s));
                            c = 0xFF000000u | Colour(ref _edges[one - 1], ref _tris[one - 1], _skins[one - 1], ox + x + 1f, y * 2 + 1f);
                            if (n < 0)
                            {
                                // Round and thin: a second look from the opposite corner.
                                n = -n;
                                int two = s != 0 ? s : (r != 0 ? r : q);
                                if (two != 0 && two != one)
                                {
                                    uint e = 0xFF000000u | Colour(ref _edges[two - 1], ref _tris[two - 1], _skins[two - 1], ox + x + 1f, y * 2 + 1f);
                                    c = (c & e) + ((c ^ e) >> 1 & 0x7F7F7F7Fu);
                                }
                            }
                            if (n < 4) c = ((c >> 8 & 0x00FF00FFu) * (uint)n >> 2 & 0x00FF00FFu) << 8 | ((c & 0x00FF00FFu) * (uint)n >> 2 & 0x00FF00FFu);
                        }
                        else
                        {
                            uint cp = p == 0 ? 0u : 0xFF000000u | Colour(ref _edges[p - 1], ref _tris[p - 1], _skins[p - 1], ox + x + 0.6f, y * 2 + 0.6f);
                            uint cq = q == p ? cp : (q == 0 ? 0u : 0xFF000000u | Colour(ref _edges[q - 1], ref _tris[q - 1], _skins[q - 1], ox + x + 1.4f, y * 2 + 0.6f));
                            uint cr = r == p ? cp : (r == q ? cq : (r == 0 ? 0u : 0xFF000000u | Colour(ref _edges[r - 1], ref _tris[r - 1], _skins[r - 1], ox + x + 0.6f, y * 2 + 1.4f)));
                            uint cs = s == p ? cp : (s == q ? cq : (s == r ? cr : (s == 0 ? 0u : 0xFF000000u | Colour(ref _edges[s - 1], ref _tris[s - 1], _skins[s - 1], ox + x + 1.4f, y * 2 + 1.4f))));
                            uint ag = (cp >> 8 & 0x00FF00FFu) + (cq >> 8 & 0x00FF00FFu) + (cr >> 8 & 0x00FF00FFu) + (cs >> 8 & 0x00FF00FFu);
                            uint rb = (cp & 0x00FF00FFu) + (cq & 0x00FF00FFu) + (cr & 0x00FF00FFu) + (cs & 0x00FF00FFu);
                            c = (ag >> 2 & 0x00FF00FFu) << 8 | (rb >> 2 & 0x00FF00FFu);
                        }
                        if (glint)
                        {
                            float k = 1f - Math.Abs(left + (x >> 1) + y * 0.45f - GlintAt) / GlintWidth;
                            if (k > 0f) c = Lighten(c, k * k * 0.85f);
                        }
                        d[x >> 1] = c >= 0xFF000000u ? (int)c : (int)LayeredCanvas.Blend(c, (uint)d[x >> 1]);
                    }
                    // Leaves everything empty for the next frame.
                    for (int x = lo; x < hi; x += 2) *(long*)(a + x) = *(long*)(b + x) = 0L;
                }
            }
        }

        // How many of the four samples are covered if all of those belong to one smooth surface without a fold between them, otherwise 0.
        // Negative for wires and studs, whose surface bends a lot within a pixel.
        private unsafe int OneSurface(int p, int q, int r, int s, uint* a, uint* b, int fold)
        {
            int n = 0, group = 0, near = 0, far = 65536;
            for (int i = 0; i < 4; i++)
            {
                int id = i == 0 ? p : (i == 1 ? q : (i == 2 ? r : s));
                if (id == 0) continue;
                int g = _smooth[id - 1];
                if (g == 0 || group != 0 && g != group) return 0;
                group = g;
                int z = (int)(((i & 2) == 0 ? a[i] : b[i & 1]) >> 16);
                if (z > near) near = z;
                if (z < far) far = z;
                n++;
            }
            return near - far >= fold ? 0 : (group > 0 ? n : -n);
        }

        private static uint Lighten(uint c, float k)
        {
            uint a = c >> 24, r = c >> 16 & 255u, g = c >> 8 & 255u, b = c & 255u;
            float lum = (r + g + b) / 765f;
            k *= 0.25f + 0.75f * lum;
            r += (uint)((a - r) * k); g += (uint)((a - g) * k); b += (uint)((a - b) * k * 0.9f);
            return a << 24 | r << 16 | g << 8 | b;
        }

        private static unsafe void Cover(ref Edges t, uint id, uint* cells, float deep, float offset, int ox, int w, int s0, int s1, int* first, int* last)
        {
            int y0 = Math.Max(s0, t.MinY), y1 = Math.Min(s1 - 1, t.MaxY);
            int left = Math.Max(ox, t.MinX), right = Math.Min(ox + w - 1, t.MaxX);
            float w1x = t.W1X, w2x = t.W2X, w3x = -w1x - w2x, zx = (w1x * t.Z1 + w2x * t.Z2) * deep;
            if (right - left < 7)
            {
                // Most triangles are tiny: trying every sample beats working out where the row starts and ends.
                for (int y = y0; y <= y1; y++)
                {
                    float cy = y + 0.5f - t.Y0, cx = left + 0.5f - t.X0;
                    float w1 = cx * w1x + cy * t.W1Y + 0.0005f, w2 = cx * w2x + cy * t.W2Y + 0.0005f, w3 = 1.0015f - w1 - w2;
                    float z = (t.Z0 + w1 * t.Z1 + w2 * t.Z2) * deep + offset;
                    int at = (y - s0) * w - ox, r = (y - s0) >> 1;
                    for (int x = left; x <= right; x++, w1 += w1x, w2 += w2x, w3 += w3x, z += zx)
                    {
                        if (w1 < 0f || w2 < 0f || w3 < 0f) continue;
                        int depth = (int)z;
                        if (depth < 1) depth = 1; else if (depth > 65535) depth = 65535;
                        if ((uint)depth <= cells[at + x] >> 16) continue;
                        cells[at + x] = (uint)depth << 16 | id;
                        if (x - ox < first[r]) first[r] = x - ox;
                        if (x - ox > last[r]) last[r] = x - ox;
                    }
                }
                return;
            }
            float d1 = w1x > 1e-7f || w1x < -1e-7f ? -1f / w1x : 0f, d2 = w2x > 1e-7f || w2x < -1e-7f ? -1f / w2x : 0f, d3 = w3x > 1e-7f || w3x < -1e-7f ? -1f / w3x : 0f;
            for (int y = y0; y <= y1; y++)
            {
                float cy = y + 0.5f - t.Y0, cx = left + 0.5f - t.X0;
                float w1 = cx * w1x + cy * t.W1Y + 0.0005f, w2 = cx * w2x + cy * t.W2Y + 0.0005f, w3 = 1.0015f - w1 - w2;
                // The stretch of this row where all three weights are positive.
                float a = 0f, b = right - left;
                if (d1 != 0f) { float at = w1 * d1; if (d1 < 0f) { if (at > a) a = at; } else if (at < b) b = at; } else if (w1 < 0f) continue;
                if (d2 != 0f) { float at = w2 * d2; if (d2 < 0f) { if (at > a) a = at; } else if (at < b) b = at; } else if (w2 < 0f) continue;
                if (d3 != 0f) { float at = w3 * d3; if (d3 < 0f) { if (at > a) a = at; } else if (at < b) b = at; } else if (w3 < 0f) continue;
                if (a > b) continue;
                int from = (int)a, to = (int)b;
                if (from < a) from++;
                if (from > to) continue;
                int row = (y - s0) >> 1;
                if (left - ox + from < first[row]) first[row] = left - ox + from;
                if (left - ox + to > last[row]) last[row] = left - ox + to;
                float z = (t.Z0 + w1 * t.Z1 + w2 * t.Z2) * deep + offset + from * zx;
                uint* o = cells + (y - s0) * w - ox + left;
                for (int x = from; x <= to; x++, z += zx)
                {
                    int depth = (int)z;
                    if (depth < 1) depth = 1; else if (depth > 65535) depth = 65535;
                    if ((uint)depth <= o[x] >> 16) continue;
                    o[x] = (uint)depth << 16 | id;
                }
            }
        }

        // The same for a skin with holes: every sample looks whether there is anything at its place.
        private static unsafe void CoverCut(ref Edges t, ref Tri s, byte[] cut, uint id, uint* cells, float deep, float offset, int ox, int w, int s0, int s1, int* first, int* last)
        {
            int wide = 1 << GearMaterial.PaintLog - s.Mip;
            float shrink = 1f / (1 << s.Mip);
            int y0 = Math.Max(s0, t.MinY), y1 = Math.Min(s1 - 1, t.MaxY), left = Math.Max(ox, t.MinX), right = Math.Min(ox + w - 1, t.MaxX);
            float w1x = t.W1X, w2x = t.W2X, w3x = -w1x - w2x, zx = (w1x * t.Z1 + w2x * t.Z2) * deep;
            for (int y = y0; y <= y1; y++)
            {
                float cy = y + 0.5f - t.Y0, cx = left + 0.5f - t.X0;
                float w1 = cx * w1x + cy * t.W1Y + 0.0005f, w2 = cx * w2x + cy * t.W2Y + 0.0005f, w3 = 1.0015f - w1 - w2;
                float z = (t.Z0 + w1 * t.Z1 + w2 * t.Z2) * deep + offset;
                int at = (y - s0) * w - ox, r = (y - s0) >> 1;
                for (int x = left; x <= right; x++, w1 += w1x, w2 += w2x, w3 += w3x, z += zx)
                {
                    if (w1 < 0f || w2 < 0f || w3 < 0f) continue;
                    int depth = (int)z;
                    if (depth < 1) depth = 1; else if (depth > 65535) depth = 65535;
                    if ((uint)depth <= cells[at + x] >> 16) continue;
                    float fu = (s.U0 + w1 * s.U1 + w2 * s.U2) * shrink, fv = (s.V0 + w1 * s.V1 + w2 * s.V2) * shrink;
                    if (fu < 0f) fu = 0f; else if (fu > wide - 2) fu = wide - 2;
                    if (fv < 0f) fv = 0f; else if (fv > wide - 2) fv = wide - 2;
                    int u = (int)fu, v = (int)fv, on = v * wide + u;
                    fu -= u; fv -= v;
                    if ((cut[on] * (1f - fu) + cut[on + 1] * fu) * (1f - fv) + (cut[on + wide] * (1f - fu) + cut[on + wide + 1] * fu) * fv < 127.5f) continue;
                    cells[at + x] = (uint)depth << 16 | id;
                    if (x - ox < first[r]) first[r] = x - ox;
                    if (x - ox > last[r]) last[r] = x - ox;
                }
            }
        }

        // Between four pixels of a picture, all four channels at once. fx, fy: 0..15.
        private static uint Between(int[] px, int at, int wide, uint fx, uint fy)
        {
            uint a = (uint)px[at], b = (uint)px[at + 1], c = (uint)px[at + wide], d = (uint)px[at + wide + 1];
            uint w11 = fx * fy, w10 = (fx << 4) - w11, w01 = (fy << 4) - w11, w00 = 256u - w11 - w10 - w01;
            uint rb = (a & 0x00FF00FFu) * w00 + (b & 0x00FF00FFu) * w10 + (c & 0x00FF00FFu) * w01 + (d & 0x00FF00FFu) * w11;
            uint ag = (a >> 8 & 0x00FF00FFu) * w00 + (b >> 8 & 0x00FF00FFu) * w10 + (c >> 8 & 0x00FF00FFu) * w01 + (d >> 8 & 0x00FF00FFu) * w11;
            return rb >> 8 & 0x00FF00FFu | ag & 0xFF00FF00u;
        }

        private static uint Painted(ref Tri t, GearMaterial mat, float w1, float w2, float nx, float ny, float shade)
        {
            const int ball = GearMaterial.BallSize;
            int wide = 1 << GearMaterial.PaintLog - t.Mip;
            float shrink = 1f / (1 << t.Mip), u = (t.U0 + w1 * t.U1 + w2 * t.U2) * shrink, v = (t.V0 + w1 * t.V1 + w2 * t.V2) * shrink;
            if (u < 0f) u = 0f; else if (u > wide - 2) u = wide - 2;
            if (v < 0f) v = 0f; else if (v > wide - 2) v = wide - 2;
            int iu = (int)u, iv = (int)v, at = iv * wide + iu;
            uint fx = (uint)((u - iu) * 16f), fy = (uint)((v - iv) * 16f);
            uint c = Between(mat.Paint[t.Mip], at, wide, fx, fy), m = Between(mat.Grain[t.Mip], at, wide, fx, fy);
            float relief = mat.Relief * (1f / 128f), du = ((int)(m >> 16 & 255u) - 128) * relief, dv = ((int)(m >> 8 & 255u) - 128) * relief;
            nx += du * t.TuX + dv * t.TvX;
            ny += du * t.TuY + dv * t.TvY;
            int bx = (int)((nx + 1f) * (ball * 0.5f)), by = (int)((ny + 1f) * (ball * 0.5f));
            if (bx < 0) bx = 0; else if (bx >= ball) bx = ball - 1;
            if (by < 0) by = 0; else if (by >= ball) by = ball - 1;
            uint day = (uint)GearMaterial.Daylight[by * ball + bx], metal = m >> 24;
            uint lit = (uint)(((day >> 24) * (255u - metal) + (day >> 16 & 255u) * metal) * shade), gleam = (day >> 8 & 255u) * (255u - metal) + (day & 255u) * metal;     // 255 * 128 and 255 * 255 = full
            uint r = (c >> 16 & 255u), g = (c >> 8 & 255u), b = c & 255u, top = (r + g + b) / 3u + 40u;
            r = ((r * lit) >> 15) + (gleam * (top + 24u) >> 16);
            g = ((g * lit) >> 15) + (gleam * (top + 14u) >> 16);
            b = ((b * lit) >> 15) + (gleam * top >> 16);
            return (r > 255u ? 255u : r) << 16 | (g > 255u ? 255u : g) << 8 | (b > 255u ? 255u : b);
        }

        // The colour of a triangle at a point in sample coordinates, which may lie a little outside of it.
        private static uint Colour(ref Edges e, ref Tri t, GearMaterial mat, float px, float py)
        {
            const int ball = GearMaterial.BallSize;
            float cx = px - e.X0, cy = py - e.Y0;
            float w1 = cx * e.W1X + cy * e.W1Y, w2 = cx * e.W2X + cy * e.W2Y;
            if (w1 < 0f) w1 = 0f; else if (w1 > 1f) w1 = 1f;
            if (w2 < 0f) w2 = 0f; else if (w2 > 1f - w1) w2 = 1f - w1;
            float nx = t.Nx0 + w1 * t.Nx1 + w2 * t.Nx2, ny = t.Ny0 + w1 * t.Ny1 + w2 * t.Ny2;
            float shade = t.S0 + w1 * t.S1 + w2 * t.S2;
            if (mat.Paint != null) return Painted(ref t, mat, w1, w2, nx, ny, shade);
            uint mix = 0u;
            if (mat.Pattern != null)
            {
                int log = GearPattern.Log - t.Mip, mask = (1 << log) - 1;
                float shrink = 1f / (1 << t.Mip), relief = mat.Relief * (1f / 128f);
                int u = (int)((t.U0 + w1 * t.U1 + w2 * t.U2) * shrink + 4096f), v = (int)((t.V0 + w1 * t.V1 + w2 * t.V2) * shrink + 4096f);
                uint m = (uint)mat.Pattern.Mips[t.Mip][(v & mask) << log | (u & mask)];
                mix = m >> 24;
                float du = ((int)(m >> 16 & 255u) - 128) * relief, dv = ((int)(m >> 8 & 255u) - 128) * relief;
                nx += du * t.TuX + dv * t.TvX;
                ny += du * t.TuY + dv * t.TvY;
                shade *= (m & 255u) * (1f / 205f);
            }
            int bx = (int)((nx + 1f) * (ball * 0.5f)), by = (int)((ny + 1f) * (ball * 0.5f));
            if (bx < 0) bx = 0; else if (bx >= ball) bx = ball - 1;
            if (by < 0) by = 0; else if (by >= ball) by = ball - 1;
            int at = by * ball + bx;
            uint c = (uint)mat.Ball[at] & 0x00FFFFFFu;
            if (mix > 8u)
            {
                uint i = (uint)mat.Inlay[at], keep = 256u - mix;
                c = ((c & 0x00FF00FFu) * keep + (i & 0x00FF00FFu) * mix >> 8 & 0x00FF00FFu) | ((c & 0x0000FF00u) * keep + (i & 0x0000FF00u) * mix >> 8 & 0x0000FF00u);
            }
            if (shade < 0.996f || shade > 1.004f)
            {
                uint k = shade <= 0f ? 0u : (shade >= 1.4f ? 358u : (uint)(int)(shade * 256f));
                if (k <= 256u) c = ((c & 0x00FF00FFu) * k >> 8 & 0x00FF00FFu) | ((c & 0x0000FF00u) * k >> 8 & 0x0000FF00u);
                else
                {
                    uint r = (c >> 16 & 255u) * k >> 8, g = (c >> 8 & 255u) * k >> 8, b = (c & 255u) * k >> 8;
                    c = (r > 255u ? 255u : r) << 16 | (g > 255u ? 255u : g) << 8 | (b > 255u ? 255u : b);
                }
            }
            return c;
        }
    }
}
