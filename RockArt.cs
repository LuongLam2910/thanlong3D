using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace DesktopDragon3D
{
    // =========================================================================
    // A VOLCANO THAT BREAKS OUT OF THE GROUND: its cone with lava running down, hewn spikes around it, rubble, dust and the pit.
    // The pictures are worked out once for every color of fire, pixel by pixel, and then only placed; all cores share that.
    // =========================================================================
    internal static class RockArt
    {
        private const int Shapes = 6, Stones = 5, SpikeW = 150, SpikeH = 400, StoneSize = 64, PuffSize = 128, PitW = 320, PitH = 176, ConeW = 440, ConeH = 250;

        private sealed class Set
        {
            public readonly Picture[] Spike = new Picture[Shapes], Stone = new Picture[Stones];
            public Picture Pit, Cone, Puff;
        }

        // Premultiplied pixels, with a clear rim so that nothing is cut off hard, and the same picture at half the size.
        private sealed class Picture
        {
            public int W, H;
            public int[] Pixels;
            public Picture Half;
        }

        // A picture on its way to the surface: where it lies there, and where in the picture each of those pixels comes from.
        private struct Placed
        {
            public Picture Art;
            public int MinX, MaxX, MinY, MaxY;
            public float U0, V0, Ux, Uy, Vx, Vy, EndV;
            public int Power;
        }

        private static readonly Dictionary<int, Set> _sets = new Dictionary<int, Set>();
        private static readonly object _gate = new object();

        // Works in the background, so that the pictures are there by the time the ground breaks open.
        public static void Prepare(Color glow)
        {
            ThreadPool.QueueUserWorkItem(delegate { try { SetOf(glow); } catch (Exception) { } });
        }

        private static Set SetOf(Color glow)
        {
            lock (_gate)
            {
                Set set;
                if (_sets.TryGetValue(glow.ToArgb(), out set)) return set;
                set = new Set();
                for (int i = 0; i < Shapes; i++) set.Spike[i] = MakeSpike(i, glow);
                for (int i = 0; i < Stones; i++) set.Stone[i] = MakeStone(i, glow);
                set.Puff = MakePuff(glow);
                set.Pit = MakePit(glow);
                set.Cone = MakeCone(glow);
                _sets[glow.ToArgb()] = set;
                return set;
            }
        }

        // Null as long as the pictures are still being worked out.
        private static Set Ready(Color glow)
        {
            if (!Monitor.TryEnter(_gate)) return null;
            try
            {
                Set set;
                return _sets.TryGetValue(glow.ToArgb(), out set) ? set : null;
            }
            finally { Monitor.Exit(_gate); }
        }

        // ------------------------------------------------------------ placing

        // The ground gives way before the rock comes. t: 0 just called .. 1 the rock comes up now.
        public static void Trembling(LayeredCanvas canvas, float x, float y, float radius, float t, float time, Color glow, int seed)
        {
            Set set = Ready(glow);
            if (set == null) return;
            List<Placed> g = new List<Placed>(96);
            Pit(g, set, x, y, radius, 0.25f + 0.60f * t);
            for (int i = 0; i < 12; i++)
            {
                double a = i * 2.399963 + seed;
                float far = 0.30f + 0.62f * Part(i * 0.618f + seed * 0.13f), hop = Math.Abs((float)Math.Sin(time * 31.0 + i * 2.1)) * radius * 0.07f * t;
                if (far > 0.25f + t) continue;
                Stone(g, set, i, x + (float)Math.Cos(a) * radius * far, GroundOf(y, radius) + (float)Math.Sin(a) * radius * far * 0.48f - hop, radius * (0.09f + 0.08f * Part(i * 0.755f)), i * 47f + time * 40f * t);
            }
            Lay(canvas, g);
        }

        // A volcano with broken rock around its foot. age: how long it has been out, left: until it is gone again.
        // calm: only the rock itself, for a button.
        public static void Volcano(LayeredCanvas canvas, float x, float y, float radius, float age, float left, bool calm, Color glow, int seed)
        {
            Set set = SetOf(glow);
            const int count = 15;
            int[] order = new int[count];
            float[] foot = new float[count];
            for (int i = 0; i < count; i++)
            {
                order[i] = i;
                foot[i] = (float)Math.Sin(TurnOf(i, seed)) * FarOf(i);
            }
            Array.Sort(foot, order);        // the ones in front cover those behind

            List<Placed> g = new List<Placed>(96);
            float ground = GroundOf(y, radius), sink = Sinking(left);
            Pit(g, set, x, y, radius, (calm ? 0.95f : 0.85f + 0.15f * Math.Min(1f, age / 0.1f)) * (0.35f + 0.65f * sink));
            if (!calm)
            {
                for (int i = 0; i < 4; i++) Puff(g, set, x + (i - 1.5f) * radius * 0.52f, ground - radius * (0.30f + 0.55f * age), radius * (0.75f + 1.0f * age), age / 0.85f + 0.05f * i);
                // Smoke rises out of the crater all the time.
                for (int i = 0; i < 6; i++)
                {
                    float t = Part(age * 0.95f + i / 6f);
                    if (t > age * 1.6f) continue;
                    Puff(g, set, x + (Part((i + seed) * 0.618f) - 0.5f) * radius * (0.3f + 0.9f * t), CraterOf(y, radius, age, left) - radius * (0.10f + 1.25f * t), radius * (0.26f + 0.52f * t), 0.18f + 0.82f * t + 0.6f * (1f - sink));
                }
            }
            for (int k = 0; k < count; k++)
            {
                int i = order[k];
                if (i == 0)
                {
                    float rise = calm ? 1f : Risen(age, left);
                    if (rise > 0.03f) Rock(g, set.Cone, x, ground + radius * 0.10f, radius * ConeWide, radius * ConeTall, rise, 0f);
                    continue;
                }
                float far = FarOf(i), side = (float)Math.Cos(TurnOf(i, seed)) * far, chance = Part((i + seed) * 0.7548f), other = Part((i + seed) * 0.5698f);
                // The middle comes first, and all of it a little too far.
                float up = calm ? 1f : Up((age - far * 0.07f - 0.025f * other) / 0.13f);
                float down = Math.Max(0f, Math.Min(1f, sink * 1.35f - 0.35f * (1f - far)));
                up *= down * down * (3f - 2f * down);
                if (up <= 0.03f) continue;
                float tall = radius * (i < 6 ? 0.84f : 0.56f) * (0.82f + 0.34f * chance), wide = tall * (0.36f + 0.07f * other) * (i < 6 ? 1f : 1.12f);
                float bx = x + side * radius * 0.92f, by = ground + foot[k] * radius * 0.46f, lean = side * 30f + (other - 0.5f) * 13f;
                int shape = (i + seed) % Shapes;
                Rock(g, set.Spike[shape], bx, by, wide, tall, up, lean);
                for (int n = 0; n < 3; n++)
                    Stone(g, set, i * 3 + n, bx + (n - 1 + 0.5f * (chance - 0.5f)) * wide * 0.46f, by + radius * (0.004f + 0.020f * n), radius * (0.040f + 0.055f * Part((i * 3 + n) * 0.618f)) * Math.Min(1f, up * 1.6f), (Part((i * 3 + n) * 0.37f) - 0.5f) * 70f);
            }
            if (!calm)
            {
                for (int i = 0; i < 5; i++) Puff(g, set, x + (i - 2f) * radius * (0.42f + 0.30f * age), ground + radius * (0.34f - 0.10f * age), radius * (0.55f + 0.9f * age), age / 0.62f + 0.04f * i);
                Splinters(g, set, x, ground, radius, age, 16, seed);
            }
            Lay(canvas, g);
        }

        // Where somebody has come down hard: a dent, dust to all sides and a few splinters.
        public static void Impact(LayeredCanvas canvas, float x, float y, float radius, float age, float left, Color glow, int seed)
        {
            Set set = Ready(glow);
            if (set == null) return;
            List<Placed> g = new List<Placed>(96);
            float ground = GroundOf(y, radius) + radius * 0.14f;
            Pit(g, set, x, y + radius * 0.14f, radius, 0.55f * Math.Min(1f, 0.5f + age * 9f) * Math.Min(1f, left / 0.22f));
            for (int i = 0; i < 6; i++) Puff(g, set, x + (i - 2.5f) * radius * (0.24f + 0.95f * age), ground - radius * (0.05f + 0.35f * age * (i % 2 + 1)), radius * (0.36f + 0.75f * age), age / 0.58f);
            Splinters(g, set, x, ground, radius * 0.72f, age, 9, seed);
            Lay(canvas, g);
        }

        // Bits of rock fly off and come down again.
        private static void Splinters(List<Placed> g, Set set, float x, float ground, float radius, float age, int count, int seed)
        {
            for (int i = 0; i < count; i++)
            {
                float chance = Part((i + seed) * 0.618f), other = Part((i + seed) * 0.755f), side = (i * 2f / (count - 1f) - 1f) * (1.1f + 0.9f * chance);
                float high = (3.3f + 2.1f * other) * age - 6.8f * age * age, size = radius * (0.045f + 0.075f * chance) * Math.Min(1f, 3.2f + 6f * high);
                if (high < -0.45f || size <= 0.5f) continue;
                Stone(g, set, i, x + side * radius * (0.35f + 1.15f * age), ground - high * radius, size, i * 71f + age * 620f * (chance - 0.5f) * 2f);
            }
        }

        // The height at which the fire leaves the volcano.
        public static float CraterOf(float y, float radius, float age, float left)
        {
            return GroundOf(y, radius) + radius * (0.10f - ConeTall * (1f - ConeMouth) * Risen(age, left));
        }

        private const float ConeWide = 1.72f, ConeTall = 0.98f, ConeMouth = 0.15f;     // the mouth: how far below the top of the picture

        // Out of the ground with a jolt, a little too far at first.
        private static float Up(float p)
        {
            if (p <= 0f) return 0f;
            p = Math.Min(1f, p) - 1f;
            return 1f + 2.2f * p * p * p + 1.2f * p * p;
        }

        private static float Sinking(float left) { return Math.Max(0f, Math.Min(1f, left / 0.34f)); }

        private static float Risen(float age, float left)
        {
            float down = Sinking(left);
            return Up(age / 0.16f) * down * down * (3f - 2f * down);
        }

        private static float GroundOf(float y, float radius) { return y + radius * 0.36f; }
        private static double TurnOf(int i, int seed) { return i == 0 ? 0.0 : i < 6 ? (i + 0.35 * Part(seed * 0.37f)) * Math.PI * 0.4 : (i + 0.5 * Part(i * 0.618f)) * Math.PI * 2.0 / 9.0 + seed; }
        private static float FarOf(int i) { return i == 0 ? 0f : i < 6 ? 0.76f + 0.10f * Part(i * 0.755f) : 0.92f + 0.14f * Part(i * 0.57f); }
        private static float Part(float v) { return v - (float)Math.Floor(v); }

        // Only the part above the ground is there, so it grows out of it and does not swell.
        private static void Rock(List<Placed> g, Picture art, float x, float y, float wide, float tall, float up, float lean)
        {
            Place(g, art, x, y, -wide * 0.5f, -tall * up, wide, tall * up, lean, Math.Min(1f, up), 1f);
        }

        private static void Stone(List<Placed> g, Set set, int shape, float x, float y, float size, float turn)
        {
            Place(g, set.Stone[shape % Stones], x, y, -size, -size * 0.8f, size * 2f, size * 1.6f, turn, 1f, 1f);
        }

        private static void Puff(List<Placed> g, Set set, float x, float y, float size, float gone)
        {
            if (gone >= 0f && gone < 1f) Place(g, set.Puff, x, y, -size, -size * 0.72f, size * 2f, size * 1.44f, 0f, 1f, 1f - gone);
        }

        private static void Pit(List<Placed> g, Set set, float x, float y, float radius, float open)
        {
            float w = radius * 2.55f * open, h = w * PitH / PitW;
            Place(g, set.Pit, x, GroundOf(y, radius), -w * 0.5f, -h * 0.5f, w, h, 0f, 1f, 1f);
        }

        // A box beside the point (x, y), turned around it by "lean" degrees. shown: how much of the picture there is, from its top.
        private static void Place(List<Placed> g, Picture art, float x, float y, float left, float top, float w, float h, float lean, float shown, float power)
        {
            if (w < 1.5f || h < 1.5f || power <= 0.01f) return;
            while (art.Half != null && w < art.W * 0.55f) art = art.Half;
            float cos = (float)Math.Cos(lean * Math.PI / 180.0), sin = (float)Math.Sin(lean * Math.PI / 180.0);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                float a = left + (i & 1) * w, b = top + (i >> 1) * h, px = x + a * cos - b * sin, py = y + a * sin + b * cos;
                x0 = Math.Min(x0, px);
                x1 = Math.Max(x1, px);
                y0 = Math.Min(y0, py);
                y1 = Math.Max(y1, py);
            }
            float perX = art.W / w, perY = art.H * shown / h;
            Placed p = new Placed();
            p.Art = art;
            p.MinX = (int)Math.Floor(x0);
            p.MaxX = (int)Math.Ceiling(x1);
            p.MinY = (int)Math.Floor(y0);
            p.MaxY = (int)Math.Ceiling(y1);
            p.Ux = cos * perX;
            p.Uy = sin * perX;
            p.Vx = -sin * perY;
            p.Vy = cos * perY;
            // For the middle of the pixel (0, 0); the middle of a pixel of the picture is at a whole number.
            p.U0 = ((0.5f - x) * cos + (0.5f - y) * sin - left) * perX - 0.5f;
            p.V0 = (-(0.5f - x) * sin + (0.5f - y) * cos - top) * perY - 0.5f;
            p.EndV = art.H * shown - 1f;
            p.Power = (int)(Math.Min(1f, power) * 256f);
            g.Add(p);
        }

        private static void Lay(LayeredCanvas canvas, List<Placed> g)
        {
            if (g.Count == 0) return;
            int top = canvas.Height, bottom = 0;
            for (int i = 0; i < g.Count; i++)
            {
                top = Math.Min(top, g[i].MinY);
                bottom = Math.Max(bottom, g[i].MaxY + 1);
            }
            Placed[] ready = g.ToArray();
            canvas.Add(top, bottom, delegate(int from, int to)
            {
                for (int i = 0; i < ready.Length; i++) if (ready[i].MinY < to && ready[i].MaxY >= from) Fill(canvas, ref ready[i], from, to);
            });
        }

        // Where a + n * step stays within 0..end.
        private static void Clip(float a, float step, float end, ref int first, ref int last)
        {
            if (Math.Abs(step) < 1e-6f) { if (a < 0f || a > end) last = first - 1; return; }
            float one = -a / step, two = (end - a) / step;
            if (one > two) { float swap = one; one = two; two = swap; }
            first = Math.Max(first, (int)Math.Ceiling(Math.Max(-1e6f, one)));
            last = Math.Min(last, (int)Math.Floor(Math.Min(1e6f, two)));
        }

        private static unsafe void Fill(LayeredCanvas canvas, ref Placed p, int from, int to)
        {
            int w = p.Art.W, h = p.Art.H, stepU = (int)(p.Ux * 65536f), stepV = (int)(p.Vx * 65536f), power = p.Power;
            fixed (int* art = p.Art.Pixels)
                for (int y = Math.Max(from, p.MinY); y < Math.Min(to, p.MaxY + 1); y++)
                {
                    int first = Math.Max(0, p.MinX), last = Math.Min(canvas.Width - 1, p.MaxX);
                    float u0 = p.U0 + y * p.Uy, v0 = p.V0 + y * p.Vy;
                    Clip(u0, p.Ux, w - 1.01f, ref first, ref last);
                    Clip(v0, p.Vx, Math.Min(h - 1.01f, p.EndV), ref first, ref last);
                    if (first > last) continue;
                    int u = Math.Max(0, (int)((u0 + first * p.Ux) * 65536f)), v = Math.Max(0, (int)((v0 + first * p.Vx) * 65536f));
                    int* row = canvas.Row(y);
                    for (int x = first; x <= last; x++, u += stepU, v += stepV)
                    {
                        int iu = u >> 16, iv = v >> 16;
                        if ((uint)iu >= (uint)(w - 1) || (uint)iv >= (uint)(h - 1)) continue;
                        int* t = art + iv * w + iu;
                        uint c00 = (uint)t[0], c10 = (uint)t[1], c01 = (uint)t[w], c11 = (uint)t[w + 1];
                        if ((c00 | c10 | c01 | c11) < 0x01000000u) continue;
                        uint fx = (uint)(u >> 8 & 255), fy = (uint)(v >> 8 & 255);
                        uint w11 = fx * fy >> 8, w10 = fx - w11, w01 = fy - w11, w00 = 256u - w10 - w01 - w11;
                        uint rb = ((c00 & 0x00FF00FFu) * w00 + (c10 & 0x00FF00FFu) * w10 + (c01 & 0x00FF00FFu) * w01 + (c11 & 0x00FF00FFu) * w11) >> 8 & 0x00FF00FFu;
                        uint ag = ((c00 >> 8 & 0x00FF00FFu) * w00 + (c10 >> 8 & 0x00FF00FFu) * w10 + (c01 >> 8 & 0x00FF00FFu) * w01 + (c11 >> 8 & 0x00FF00FFu) * w11) >> 8 & 0x00FF00FFu;
                        if (power < 256)
                        {
                            rb = rb * (uint)power >> 8 & 0x00FF00FFu;
                            ag = ag * (uint)power >> 8 & 0x00FF00FFu;
                        }
                        uint cover = ag >> 16;
                        if (cover == 0u) continue;
                        uint keep = 256u - cover - (cover >> 7), below = (uint)row[x];
                        rb += (below & 0x00FF00FFu) * keep >> 8 & 0x00FF00FFu;
                        ag += (below >> 8 & 0x00FF00FFu) * keep >> 8 & 0x00FF00FFu;
                        row[x] = (int)(ag << 8 | rb);
                    }
                }
        }

        // ------------------------------------------------------------ the pictures

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint n = (uint)(x * 374761393 + y * 668265263);
                n = (n ^ (n >> 13)) * 1274126177u;
                return ((n ^ (n >> 16)) & 0xFFFFFF) / 16777215f;
            }
        }

        private static float Noise(float x, float y)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return a + (b - a) * fx + (c - a + (a - b - c + d) * fx) * fy;
        }

        private static float Rough(float x, float y, int layers)
        {
            float sum = 0f, part = 0.5f, all = 0f;
            for (int i = 0; i < layers; i++)
            {
                sum += Noise(x, y) * part;
                all += part;
                part *= 0.5f;
                x = x * 2.03f + 17.1f;
                y = y * 2.03f + 9.7f;
            }
            return sum / all;
        }

        private static float Step(float from, float to, float v)
        {
            float t = Math.Max(0f, Math.Min(1f, (v - from) / (to - from)));
            return t * t * (3f - 2f * t);
        }

        private static int Pack(float r, float g, float b, float a)
        {
            a = Math.Max(0f, Math.Min(1f, a));
            return ((int)(a * 255f + 0.5f) << 24) | (Byte(r, a) << 16) | (Byte(g, a) << 8) | Byte(b, a);
        }

        private static int Byte(float v, float a) { return (int)(Math.Max(0f, Math.Min(1f, v)) * a * 255f + 0.5f); }

        private static Picture FromPixels(int[] px, int w, int h)
        {
            Picture p = new Picture();
            p.W = w;
            p.H = h;
            p.Pixels = px;
            if (w < 48 || h < 48) return p;
            int hw = w / 2, hh = h / 2;
            int[] half = new int[hw * hh];
            for (int y = 0; y < hh; y++)
                for (int x = 0; x < hw; x++)
                {
                    int at = y * 2 * w + x * 2;
                    uint a = (uint)px[at], b = (uint)px[at + 1], c = (uint)px[at + w], d = (uint)px[at + w + 1];
                    uint rb = ((a & 0x00FF00FFu) + (b & 0x00FF00FFu) + (c & 0x00FF00FFu) + (d & 0x00FF00FFu)) >> 2 & 0x00FF00FFu;
                    uint ag = ((a >> 8 & 0x00FF00FFu) + (b >> 8 & 0x00FF00FFu) + (c >> 8 & 0x00FF00FFu) + (d >> 8 & 0x00FF00FFu)) >> 2 & 0x00FF00FFu;
                    half[y * hw + x] = (int)(ag << 8 | rb);
                }
            p.Half = FromPixels(half, hw, hh);
            return p;
        }

        // Rock with a hewn side of the given slope under a light from the upper left, with the fire of the pit below it.
        // low: 0 far above the fire .. 1 right in it; edge: how much of a chipped edge it is; vein: how much of a glowing crack.
        private static int Shade(float nx, float ny, float nz, float grain, float low, float edge, float vein, Color glow, float alpha)
        {
            float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
            nx /= len;
            ny /= len;
            nz /= len;
            float key = Math.Max(0f, nx * -0.56f + ny * -0.60f + nz * 0.57f), fire = Math.Max(0f, 0.35f + nx * 0.30f + ny * 0.75f) * low * low;
            float shine = Math.Max(0f, nx * -0.33f + ny * -0.36f + nz * 0.87f);
            shine = (float)Math.Pow(shine, 26.0) * 0.26f;
            float gr = glow.R / 255f, gg = glow.G / 255f, gb = glow.B / 255f;
            float r = 0.22f + 0.30f * grain + 0.05f * gr, g = 0.185f + 0.265f * grain + 0.035f * gg, b = 0.20f + 0.25f * grain + 0.035f * gb;
            float chip = edge * (0.12f + 0.55f * key);
            float hot = vein * vein;
            return Pack(
                r * (0.20f + 1.28f * key + 1.9f * fire * gr) + shine + chip + vein * gr * 1.05f + hot * 0.26f,
                g * (0.21f + 1.20f * key + 1.9f * fire * gg) + shine + chip * 0.90f + vein * gg * 0.95f + hot * 0.24f,
                b * (0.27f + 1.08f * key + 1.9f * fire * gb) + shine + chip * 0.80f + vein * gb * 0.95f + hot * 0.18f, alpha);
        }

        private static Picture MakeSpike(int shape, Color glow)
        {
            const int cuts = 8, w = SpikeW, h = SpikeH;
            Random rng = new Random(911 + shape * 37);
            Func<float> any = delegate { return (float)rng.NextDouble(); };
            float[] middle = new float[cuts + 1], left = new float[cuts + 1], right = new float[cuts + 1], first = new float[cuts + 1], second = new float[cuts + 1];
            float[,] tiltX = new float[cuts, 3], tiltY = new float[cuts, 3];
            float bend = ((shape & 1) == 0 ? 1f : -1f) * (0.07f + 0.13f * any());
            for (int i = 0; i <= cuts; i++)
            {
                float v = i / (float)cuts, wide = 0.42f * (float)Math.Pow(v, 0.78);
                middle[i] = 0.5f + bend * (1f - v) * (1f - v) + (i == 0 || i == cuts ? 0f : 0.035f * (any() - 0.5f));
                left[i] = wide * (0.80f + 0.34f * any());
                right[i] = wide * (0.80f + 0.34f * any());
                first[i] = 0.30f + 0.20f * (any() - 0.5f);
                second[i] = 0.68f + 0.20f * (any() - 0.5f);
                if (i < cuts) for (int f = 0; f < 3; f++) { tiltX[i, f] = 0.50f * (any() - 0.5f); tiltY[i, f] = 0.62f * (any() - 0.5f); }
            }

            float[] bump = new float[(w + 1) * (h + 1)];
            for (int y = 0; y <= h; y++)
                for (int x = 0; x <= w; x++) bump[y * (w + 1) + x] = Rough(x / 21f + shape * 31f, y / 40f + shape * 7f, 4);

            int[] px = new int[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h, at = v * cuts;
                int cut = Math.Min(cuts - 1, (int)at);
                float t = at - cut, mid = Between(middle, cut, t), from = (mid - Between(left, cut, t)) * w, to = (mid + Between(right, cut, t)) * w, across = Math.Max(0.6f, to - from);
                float a = Between(first, cut, t), b = Between(second, cut, t);
                for (int x = Math.Max(0, (int)from - 2); x < Math.Min(w, (int)to + 3); x++)
                {
                    float grain = bump[y * (w + 1) + x], ragged = (grain - 0.5f) * 5f * Math.Min(1f, across / 30f);
                    float inside = Math.Min(x + 0.5f - from + ragged, to - x - 0.5f + ragged) + 0.5f;
                    if (inside <= 0f) continue;
                    float q = (x + 0.5f - from) / across + (grain - 0.5f) * 0.10f;
                    int side = q < a ? 0 : q < b ? 1 : 2;
                    // The hewn breaks do not run level but a little askew.
                    int hewn = Math.Max(0, Math.Min(cuts - 1, (int)(at + (q - 0.5f) * (0.9f - 0.6f * side) + (grain - 0.5f) * 0.5f)));
                    float gx = bump[y * (w + 1) + x + 1] - grain, gy = bump[(y + 1) * (w + 1) + x] - grain;
                    float nx = (side == 0 ? -0.80f : side == 1 ? 0.06f : 0.82f) + tiltX[hewn, side] - gx * 5.5f, ny = (side == 1 ? -0.22f : -0.08f) + tiltY[hewn, side] - gy * 6.5f, nz = side == 1 ? 0.95f : 0.60f;
                    float ridge = Math.Min(Math.Abs(q - a), Math.Abs(q - b)) * across;
                    float edge = (float)Math.Exp(-ridge / 1.7f) * (0.25f + 0.9f * grain) + 0.75f * (float)Math.Exp(-(x + 0.5f - from) / 1.9f);
                    float web = 1f - Math.Abs(2f * Rough(x / 33f + shape * 13f + 50f, y / 47f + shape * 3f, 3) - 1f);
                    float vein = Step(0.905f, 0.985f, web) * Step(0.30f, 0.95f, v + (grain - 0.5f) * 0.3f);
                    float halo = Step(0.70f, 0.95f, web) * Step(0.45f, 1f, v) * 0.20f;
                    float bottom = Math.Min(1f, (1f - v) * 22f + (grain - 0.35f) * 1.2f);
                    px[y * w + x] = Shade(nx, ny, nz, Step(0.25f, 0.78f, grain) * 0.85f + 0.15f * (1f - v), v, edge, vein + halo, glow, Math.Min(1f, inside) * bottom);
                }
            }
            return FromPixels(px, w, h);
        }

        private static int Blend(int a, int b, float t)
        {
            int k = (int)(Math.Max(0f, Math.Min(1f, t)) * 256f), sum = 0;
            for (int shift = 0; shift < 32; shift += 8) sum |= (((int)((uint)a >> shift & 255u) * (256 - k) + (int)((uint)b >> shift & 255u) * k) >> 8) << shift;
            return sum;
        }

        // The cone, seen a little from above: hewn flanks with gullies, a crater full of lava and streams that run down from it.
        private static Picture MakeCone(Color glow)
        {
            const int w = ConeW, h = ConeH;
            const float mouth = ConeMouth, rimX = 0.25f, rimY = 0.085f;
            float gr = glow.R / 255f, gg = glow.G / 255f, gb = glow.B / 255f;
            float[] stream = { -0.70f, -0.24f, 0.17f, 0.62f }, reach = { 0.72f, 1.05f, 0.80f, 0.94f }, broad = { 0.075f, 0.105f, 0.070f, 0.085f };
            // The outline flares towards the ground.
            float[] half = new float[h + 1];
            for (int y = 0; y <= h; y++)
            {
                float v = Math.Max(0f, (y / (float)h - mouth) / (1f - mouth));
                half[y] = rimX + (0.96f - rimX) * (float)Math.Pow(v, 1.45) + 0.035f * (Noise(y / 17f, 4f) - 0.5f);
            }
            float[] bump = new float[(w + 1) * (h + 1)];
            for (int y = 0; y <= h; y++)
                for (int x = 0; x <= w; x++)
                {
                    float a = ((x + 0.5f) / w * 2f - 1f) / half[y];
                    bump[y * (w + 1) + x] = 0.55f * Rough(a * 6.5f + 40f, y / 58f, 3) + 0.45f * Rough(x / 17f, y / 13f, 4);
                }
            int[] px = new int[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, grain = bump[y * (w + 1) + x], a = u / half[y], run = (v - mouth) / (1f - mouth);
                    float ex = u / rimX, ey = (v - mouth) / rimY, ring = (float)Math.Sqrt(ex * ex + ey * ey) + (grain - 0.5f) * 0.34f;
                    float gx = bump[y * (w + 1) + x + 1] - grain, gy = bump[(y + 1) * (w + 1) + x] - grain;
                    if (ring < 1f)
                    {
                        // The lava in the crater, and its wall, lit from below.
                        float lava = 1f - Step(0.62f, 0.80f, ring), heat = 0.55f + 0.75f * Rough(x / 13f + 9f, y / 6f, 3);
                        float inside = Math.Min(1f, (1f - ring) * 14f);
                        if (lava > 0.01f)
                        {
                            float hot = heat * heat * 0.62f, r = gr * heat * 1.15f + hot, g = gg * heat * 1.05f + hot * 0.80f, b = gb * heat * 1.00f + hot * 0.42f;
                            float dark = 1f - lava;
                            px[y * w + x] = Pack(r * lava + (0.16f + 0.35f * gr) * dark, g * lava + (0.12f + 0.30f * gg) * dark, b * lava + (0.12f + 0.28f * gb) * dark, inside);
                        }
                        else px[y * w + x] = Shade(-ex * 0.5f - gx * 5f, v < mouth ? 0.35f : -0.6f, 0.7f, grain, 0.95f, v > mouth ? 0.55f * Step(0.80f, 0.95f, ring) : 0.15f, 0.25f * (1f - Step(0.80f, 0.92f, ring)), glow, inside);
                        continue;
                    }
                    if (run < 0f || Math.Abs(a) >= 1f) continue;
                    // At a slant the foot is a bow: lowest in the middle.
                    float bow = 0.985f - 0.16f * (1f - (float)Math.Sqrt(Math.Max(0f, 1f - u * u)));
                    float edgeIn = (1f - Math.Abs(a)) * half[y] * w * 0.5f + (grain - 0.5f) * 5f + 0.5f, bottom = (bow - v) * 26f + (grain - 0.35f) * 1.8f;
                    if (edgeIn <= 0f || bottom <= 0f) continue;
                    float nx = a * 0.86f - gx * 7.5f, ny = -0.36f - gy * 6.0f, nz = 0.30f + 0.62f * (float)Math.Sqrt(1f - a * a);
                    float vein = 0f, shore = 0f;
                    for (int i = 0; i < stream.Length; i++)
                    {
                        float at = stream[i] + 0.16f * (Noise(run * 5f + i * 9f, i * 3f + 1f) - 0.5f), wide = broad[i] * (0.75f + 0.6f * Noise(run * 8f + i * 5f, 7f)) * (1.25f - 0.5f * run), off = Math.Abs(a - at);
                        float flows = 1f - Step(reach[i] - 0.16f, reach[i], run + (grain - 0.5f) * 0.16f);
                        vein = Math.Max(vein, (1f - Step(wide * 0.45f, wide, off + (grain - 0.5f) * 0.05f)) * flows);
                        shore = Math.Max(shore, (1f - Step(wide * 0.8f, wide * 2.6f, off)) * flows);
                    }
                    float web = 1f - Math.Abs(2f * Rough(x / 30f + 70f, y / 26f, 3) - 1f), crack = Step(0.92f, 0.99f, web) * 0.55f * Step(0.15f, 0.7f, run);
                    float low = Math.Max(0.30f * run, Math.Max(0.80f * shore, (float)Math.Exp(-run * 9f)));
                    float edge = 0.55f * (float)Math.Exp(-(ring - 1f) * 9f) + 0.40f * Step(0.60f, 0.80f, grain) * Math.Max(0f, -gx * 9f);
                    float cover = Math.Min(1f, edgeIn) * Math.Min(1f, bottom);
                    if (vein < 0.98f) px[y * w + x] = Shade(nx, ny, nz, Step(0.28f, 0.74f, grain) * 0.85f, low, edge, crack + 0.10f * shore, glow, cover);
                    if (vein <= 0.02f) continue;
                    // Cooler and redder towards its banks and further down, with darker skin floating on it.
                    float warm = (0.42f + 0.40f * vein + 0.22f * (1f - run)) * (0.66f + 0.55f * Rough(x / 8f + 3f, y / 13f, 3)), white = warm * warm * 0.58f;
                    px[y * w + x] = Blend(px[y * w + x], Pack(gr * warm * 1.25f + white, gg * warm * 1.02f + white * 0.72f, gb * warm * 0.95f + white * 0.34f, cover), vein);
                }
            }
            return FromPixels(px, w, h);
        }

        private static float Between(float[] v, int i, float t) { return v[i] + (v[i + 1] - v[i]) * t; }

        // A boulder with flat faces: every pixel belongs to the face that looks its way.
        private static Picture MakeStone(int shape, Color glow)
        {
            const int s = StoneSize, faces = 17;
            Random rng = new Random(57 + shape * 11);
            float[] fx = new float[faces], fy = new float[faces], fz = new float[faces], cut = new float[faces];
            for (int i = 0; i < faces; i++)
            {
                // Spread evenly over the side that is seen, and a little beyond.
                float z = 1f - (i + 0.5f) / faces * 1.25f, around = i * 2.399963f + shape * 1.7f + 0.7f * (float)rng.NextDouble(), flat = (float)Math.Sqrt(Math.Max(0f, 1f - z * z));
                fx[i] = (float)Math.Cos(around) * flat;
                fy[i] = (float)Math.Sin(around) * flat;
                fz[i] = z;
                cut[i] = 0.70f + 0.24f * (float)rng.NextDouble();
            }
            int[] px = new int[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = ((x + 0.5f) / s * 2f - 1f) * 1.06f, dy = ((y + 0.5f) / s * 2f - 1f) * 1.06f;
                    // The planes of the faces hold the stone together: the nearest one that is hit from the front is seen.
                    float near = 9f, second = 9f;
                    int face = 0;
                    for (int i = 0; i < faces; i++)
                    {
                        float left = cut[i] - dx * fx[i] - dy * fy[i];
                        if (fz[i] < 0.02f) { if (left < 0f) near = -9f; continue; }
                        float z = left / fz[i];
                        if (z < near) { second = near; near = z; face = i; }
                        else if (z < second) second = z;
                    }
                    float far = -0.55f + 0.9f * (dx * dx + dy * dy);
                    float inside = (near - far) * s * 0.30f;
                    if (inside <= 0f) continue;
                    float grain = Rough(x / 7f + shape * 9f, y / 7f, 3), edge = (float)Math.Exp(-(second - near) * 20f);
                    px[y * s + x] = Shade(fx[face] + (grain - 0.5f) * 0.45f, fy[face] + (grain - 0.5f) * 0.4f, fz[face], grain * 0.75f, 0.35f + 0.45f * Math.Max(0f, dy), edge * 0.55f, 0f, glow, Math.Min(1f, inside));
                }
            return FromPixels(px, s, s);
        }

        private static Picture MakePuff(Color glow)
        {
            const int s = PuffSize;
            int[] px = new int[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f, cloud = Rough(x / 23f + 5f, y / 23f + 2f, 4);
                    float r = (float)Math.Sqrt(dx * dx + dy * dy) + (0.5f - cloud) * 0.75f, a = (1f - Step(0.25f, 0.86f, r)) * 0.62f;
                    a *= 1f - Step(0.80f, 1f, (float)Math.Sqrt(dx * dx + dy * dy));
                    if (a <= 0.004f) continue;
                    float light = 0.72f + 0.42f * (cloud - 0.5f) - 0.20f * dy;
                    px[y * s + x] = Pack(light * (0.70f + 0.10f * glow.R / 255f), light * (0.62f + 0.08f * glow.G / 255f), light * (0.56f + 0.08f * glow.B / 255f), a);
                }
            return FromPixels(px, s, s);
        }

        // The broken ground, seen at a slant: slabs around a hole with the fire in it.
        private static Picture MakePit(Color glow)
        {
            const int w = PitW, h = PitH;
            float gr = glow.R / 255f, gg = glow.G / 255f, gb = glow.B / 255f;
            int[] px = new int[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f, r = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f) continue;
                    double turn = Math.Atan2(dy, dx);
                    float ring = (float)(turn / (Math.PI * 2.0) + 0.5) * 17f, jag = 0.60f + 0.30f * Hash((int)ring, 3) * Math.Min(1f, 6f * Math.Min(ring - (int)ring, 1f - ring + (int)ring));
                    float grain = Rough(x / 15f, y / 9f, 4), hole = 1f - Step(jag - 0.10f, jag + 0.02f, r + (grain - 0.5f) * 0.12f), dark = 1f - Step(0.55f, 0.99f, r + (grain - 0.5f) * 0.22f);
                    float web = 1f - Math.Abs(2f * Rough(x / 40f + 3f, y / 24f + 8f, 3) - 1f), fire = Math.Max(1f - Step(0.05f, 0.62f, r), Step(0.90f, 0.985f, web) * (1f - Step(0.6f, 0.95f, r)));
                    fire *= 0.55f + 0.7f * grain;
                    float a = Math.Max(0.92f * hole, 0.62f * dark);
                    if (a <= 0.004f) continue;
                    float earth = 0.05f + 0.13f * grain;
                    px[y * w + x] = Pack(earth + fire * gr * 0.95f + fire * fire * 0.25f, earth * 0.85f + fire * gg * 0.85f + fire * fire * 0.2f, earth * 0.85f + fire * gb * 0.85f + fire * fire * 0.12f, a);
                }
            return FromPixels(px, w, h);
        }
    }
}
