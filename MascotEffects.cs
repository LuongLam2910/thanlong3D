using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopDragon3D
{
    // Shared tiling noise, 0..255 per texel.
    internal static class SkinNoise
    {
        public const int Log = 8, Size = 1 << Log, Mask = Size - 1;
        public static readonly byte[] Cloud = Build(3, 5, false);
        public static readonly byte[] Veins = Build(5, 4, true);
        public static readonly byte[] Speck = BuildSpecks();

        private static byte[] Build(int cells, int octaves, bool ridged)
        {
            byte[] b = new byte[Size * Size];
            float[] v = new float[Size * Size];
            float lo = float.MaxValue, hi = float.MinValue;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float n = Fractal(x / (float)Size, y / (float)Size, cells, cells, octaves, ridged ? 17 : 5, ridged);
                    v[y * Size + x] = n;
                    lo = Math.Min(lo, n);
                    hi = Math.Max(hi, n);
                }
            for (int i = 0; i < b.Length; i++) b[i] = (byte)(255f * (v[i] - lo) / (hi - lo));
            return b;
        }

        // Mostly zero, with single bright points that serve as sparkles and stars; the value is the point's phase.
        private static byte[] BuildSpecks()
        {
            byte[] b = new byte[Size * Size];
            for (int i = 0; i < 900; i++)
                b[(int)(PortalSurface.Hash(i, 1, 33) * (Size - 1)) * Size + (int)(PortalSurface.Hash(i, 2, 33) * (Size - 1))] = (byte)(1 + 254 * PortalSurface.Hash(i, 3, 33));
            return b;
        }

        // Smooth noise that repeats after 1 in both directions.
        public static float Fractal(float x, float y, int px, int py, int octaves, int seed, bool ridged)
        {
            float sum = 0f, amp = 0.5f, all = 0f;
            for (int o = 0; o < octaves; o++)
            {
                float n = Value(x * px, y * py, px, py, seed + o * 7);
                if (ridged) n = 1f - Math.Abs(n * 2f - 1f);
                sum += n * amp;
                all += amp;
                amp *= 0.5f;
                px *= 2;
                py *= 2;
            }
            return sum / all;
        }

        private static float Value(float x, float y, int px, int py, int seed)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int x0 = Wrap(ix, px), x1 = Wrap(ix + 1, px), y0 = Wrap(iy, py), y1 = Wrap(iy + 1, py);
            float a = PortalSurface.Hash(x0, y0, seed), b = PortalSurface.Hash(x1, y0, seed);
            float c = PortalSurface.Hash(x0, y1, seed), d = PortalSurface.Hash(x1, y1, seed);
            return a + (b - a) * fx + (c - a + (a - b - c + d) * fx) * fy;
        }

        private static int Wrap(int v, int n) { v %= n; return v < 0 ? v + n : v; }
    }

    // =========================================================================
    // GLOWS, GLINTS, RINGS, SHADES AND BEAMS OF LIGHT, collected and drawn as one layer
    // =========================================================================
    internal sealed class LightBatch
    {
        private const int MaskLog = 7, MaskSize = 1 << MaskLog;
        public static readonly byte[] Disc = Mask(delegate(float x, float y, float r) { float k = Math.Max(0f, 1f - r); return k * k * (0.35f + 0.65f * k); });
        public static readonly byte[] Star = Mask(delegate(float x, float y, float r)
        {
            float k = Math.Max(0f, 1f - r);
            float ray = 0.0042f / (Math.Abs(x) * Math.Abs(y) * 2.4f + 0.0042f) * k * k;
            return Math.Min(1f, ray + 1.5f * (float)Math.Exp(-r * r * 90f) + 0.16f * k * k * k);
        });
        public static readonly byte[] Ring = Mask(delegate(float x, float y, float r)
        {
            float d = r - 0.84f;
            return d > 0f ? (float)Math.Exp(-d * d * 900f) : Math.Min(1f, (float)Math.Exp(-d * d * 420f) + 0.30f * (float)Math.Exp(d * 7f) * Math.Min(1f, r * 1.4f));
        });
        public static readonly byte[] Rays = Mask(delegate(float x, float y, float r)
        {
            float a = (float)Math.Atan2(y, x), k = Math.Max(0f, 1f - r);
            float beam = 0.5f + 0.5f * (float)Math.Cos(a * 14f), thin = 0.5f + 0.5f * (float)Math.Cos(a * 6f + 0.8f);
            return k * k * (0.25f + 0.75f * beam * beam * beam * (0.4f + 0.6f * thin)) * Math.Min(1f, r * 3f);
        });

        // For every strength 0..255: the square of the distance (in texels) from the middle beyond which a shape stays weaker.
        private static readonly Dictionary<byte[], float[]> Reaches = Measure(Disc, Star, Ring, Rays);

        private static Dictionary<byte[], float[]> Measure(params byte[][] shapes)
        {
            Dictionary<byte[], float[]> all = new Dictionary<byte[], float[]>();
            foreach (byte[] shape in shapes)
            {
                float[] far = new float[256];
                for (int y = 0; y < MaskSize; y++)
                    for (int x = 0; x < MaskSize; x++)
                    {
                        float dx = Math.Abs(x + 0.5f - MaskSize * 0.5f) + 0.5f, dy = Math.Abs(y + 0.5f - MaskSize * 0.5f) + 0.5f;
                        int v = shape[y * MaskSize + x];
                        far[v] = Math.Max(far[v], dx * dx + dy * dy);
                    }
                for (int v = 254; v >= 0; v--) far[v] = Math.Max(far[v], far[v + 1]);
                all[shape] = far;
            }
            return all;
        }

        private struct Stamp
        {
            public byte[] Shape;
            public float X, Y, Ux, Uy, Vx, Vy;
            public int MinX, MaxX, MinY, MaxY;
            public int R, G, B;
            public bool Shade;
            public PointF[] Path;       // a beam: points and half width at each of them
            public float[] Thick;
            public int CoreR, CoreG, CoreB;
            public float Power;
        }

        private Stamp[] _stamps = new Stamp[256];
        private int _count, _drawn;

        public void Begin() { _count = _drawn = 0; }

        // A shape of light, w x h pixels, turned by "radians". power 1 = full colour in the middle.
        public void Add(byte[] shape, float x, float y, float w, float h, float radians, Color c, float power)
        {
            if (power <= 0.012f || w < 1f || h < 1f) return;
            Stamp s = Place(shape, x, y, w, h, radians);
            power = Math.Min(1.6f, power) * 256f / 255f;
            s.R = (int)(c.R * power); s.G = (int)(c.G * power); s.B = (int)(c.B * power);
            Push(ref s);
        }

        // Darkens what is already there, nothing else: the shadow a piece throws on the mascot.
        public void Shade(float x, float y, float w, float h, float radians, float power)
        {
            if (power <= 0.012f || w < 1f || h < 1f) return;
            Stamp s = Place(Disc, x, y, w, h, radians);
            s.Shade = true;
            s.R = (int)(Math.Min(1f, power) * 256f);
            Push(ref s);
        }

        // A glowing line with a hot core. thick: half width of the core at every point.
        public void Beam(PointF[] path, float[] thick, Color core, Color glow, float power)
        {
            if (power <= 0.012f || path.Length < 2) return;
            Stamp s = new Stamp();
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < path.Length; i++)
            {
                float reach = Reach(thick[i]) + 1f;
                x0 = Math.Min(x0, path[i].X - reach); x1 = Math.Max(x1, path[i].X + reach);
                y0 = Math.Min(y0, path[i].Y - reach); y1 = Math.Max(y1, path[i].Y + reach);
            }
            s.MinX = (int)x0; s.MaxX = (int)x1 + 1; s.MinY = (int)y0; s.MaxY = (int)y1 + 1;
            s.Path = path;
            s.Thick = thick;
            s.R = glow.R; s.G = glow.G; s.B = glow.B;
            s.CoreR = core.R; s.CoreG = core.G; s.CoreB = core.B;
            s.Power = power;
            Push(ref s);
        }

        private static float Reach(float thick) { return thick * 3.4f + 1.5f; }

        private static Stamp Place(byte[] shape, float x, float y, float w, float h, float radians)
        {
            float cos = (float)Math.Cos(radians), sin = (float)Math.Sin(radians);
            float hx = (Math.Abs(cos) * w + Math.Abs(sin) * h) * 0.5f, hy = (Math.Abs(sin) * w + Math.Abs(cos) * h) * 0.5f;
            Stamp s = new Stamp();
            s.Shape = shape;
            s.X = x; s.Y = y;
            s.Ux = cos * MaskSize / w; s.Uy = sin * MaskSize / w;
            s.Vx = -sin * MaskSize / h; s.Vy = cos * MaskSize / h;
            s.MinX = (int)Math.Floor(x - hx); s.MaxX = (int)Math.Ceiling(x + hx);
            s.MinY = (int)Math.Floor(y - hy); s.MaxY = (int)Math.Ceiling(y + hy);
            return s;
        }

        private void Push(ref Stamp s)
        {
            if (_count == _stamps.Length) Array.Resize(ref _stamps, _count * 2);
            _stamps[_count++] = s;
        }

        // Puts everything added since the last call on top of what the surface has so far.
        public void Draw(LayeredCanvas canvas)
        {
            int first = _drawn, last = _count;
            if (first == last) return;
            _drawn = last;
            int top = canvas.Height, bottom = 0;
            for (int i = first; i < last; i++)
            {
                top = Math.Min(top, _stamps[i].MinY);
                bottom = Math.Max(bottom, _stamps[i].MaxY + 1);
            }
            canvas.Add(top, bottom, delegate(int from, int to)
            {
                float[] near = null;
                for (int i = first; i < last; i++)
                {
                    if (_stamps[i].MinY >= to || _stamps[i].MaxY < from) continue;
                    if (_stamps[i].Path != null)
                    {
                        if (near == null) near = new float[canvas.Width];
                        FillBeam(canvas, ref _stamps[i], near, from, to);
                    }
                    else FillStamp(canvas, ref _stamps[i], from, to);
                }
            });
        }

        private static unsafe void FillStamp(LayeredCanvas canvas, ref Stamp s, int from, int to)
        {
            int x0 = Math.Max(0, s.MinX), x1 = Math.Min(canvas.Width - 1, s.MaxX);
            int cr = s.R, cg = s.G, cb = s.B;
            // Weaker than this it changes nothing.
            int least = Math.Min(255, Math.Max(2, (255 + Math.Max(cr, Math.Max(cg, cb))) / Math.Max(1, Math.Max(cr, Math.Max(cg, cb)))));
            float reach = Math.Min(Reaches[s.Shape][least], (MaskSize * 0.5f - 0.05f) * (MaskSize * 0.5f - 0.05f));
            float qa = s.Ux * s.Ux + s.Vx * s.Vx;
            int stepU = (int)(s.Ux * 65536f), stepV = (int)(s.Vx * 65536f);
            fixed (byte* mask = s.Shape)
            {
                for (int y = Math.Max(from, s.MinY); y < Math.Min(to, s.MaxY + 1); y++)
                {
                    // The part of the row that lies inside the circle around the middle of the shape.
                    float dx = x0 + 0.5f - s.X, dy = y + 0.5f - s.Y;
                    float u0 = dx * s.Ux + dy * s.Uy, v0 = dx * s.Vx + dy * s.Vy;
                    float qb = u0 * s.Ux + v0 * s.Vx, root = qb * qb - qa * (u0 * u0 + v0 * v0 - reach);
                    if (root <= 0f) continue;
                    root = (float)Math.Sqrt(root);
                    int a = Math.Max(0, (int)Math.Ceiling((-qb - root) / qa)), b = Math.Min(x1 - x0, (int)Math.Floor((-qb + root) / qa));
                    if (a > b) continue;
                    int u = (int)((u0 + a * s.Ux + MaskSize * 0.5f) * 65536f), v = (int)((v0 + a * s.Vx + MaskSize * 0.5f) * 65536f);
                    int* row = canvas.Row(y) + x0;
                    if (s.Shade)
                    {
                        for (int x = a; x <= b; x++, u += stepU, v += stepV)
                        {
                            uint d = (uint)row[x];
                            if (d == 0u) continue;
                            uint k = (uint)(256 - (mask[(v >> 16 & MaskSize - 1) << MaskLog | u >> 16 & MaskSize - 1] * cr >> 8));
                            row[x] = (int)((d & 0xFF000000u) | ((d & 0x00FF00FFu) * k >> 8 & 0x00FF00FFu) | ((d & 0x0000FF00u) * k >> 8 & 0x0000FF00u));
                        }
                        continue;
                    }
                    for (int x = a; x <= b; x++, u += stepU, v += stepV)
                    {
                        int m = mask[(v >> 16 & MaskSize - 1) << MaskLog | u >> 16 & MaskSize - 1];
                        if (m >= least) row[x] = Screen((uint)row[x], m * cr >> 8, m * cg >> 8, m * cb >> 8);
                    }
                }
            }
        }

        private static unsafe void FillBeam(LayeredCanvas canvas, ref Stamp s, float[] near, int from, int to)
        {
            int left = Math.Max(0, s.MinX), right = Math.Min(canvas.Width - 1, s.MaxX);
            if (left > right) return;
            for (int y = Math.Max(from, s.MinY); y < Math.Min(to, s.MaxY + 1); y++)
            {
                int lo = right + 1, hi = left - 1;      // the part of the row the line comes near to
                float cy = y + 0.5f;
                for (int i = 0; i + 1 < s.Path.Length; i++)
                {
                    PointF a = s.Path[i], b = s.Path[i + 1];
                    float reach = Reach(Math.Max(s.Thick[i], s.Thick[i + 1]));
                    if (cy < Math.Min(a.Y, b.Y) - reach || cy > Math.Max(a.Y, b.Y) + reach) continue;
                    float ex = b.X - a.X, ey = b.Y - a.Y, per = 1f / Math.Max(1e-4f, ex * ex + ey * ey), limit = (reach + 1f) * (reach + 1f);
                    int x0 = Math.Max(left, (int)(Math.Min(a.X, b.X) - reach)), x1 = Math.Min(right, (int)(Math.Max(a.X, b.X) + reach) + 1);
                    if (x0 > x1) continue;
                    // Distance to the line, in widths, 99 = far away.
                    if (lo > hi) { for (int x = x0; x <= x1; x++) near[x] = 99f; lo = x0; hi = x1; }
                    while (lo > x0) near[--lo] = 99f;
                    while (hi < x1) near[++hi] = 99f;
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f - a.X, py = cy - a.Y;
                        float t = (px * ex + py * ey) * per;
                        t = t < 0f ? 0f : (t > 1f ? 1f : t);
                        px -= ex * t;
                        py -= ey * t;
                        float far = px * px + py * py;
                        if (far > limit) continue;
                        float thick = s.Thick[i] + (s.Thick[i + 1] - s.Thick[i]) * t;
                        if (thick <= 0.02f) continue;
                        float d = (float)Math.Sqrt(far) / (thick + 0.35f);
                        if (d < near[x]) near[x] = d;
                    }
                }
                int* row = canvas.Row(y);
                for (int x = lo; x <= hi; x++)
                {
                    float d = near[x];
                    if (d >= 3.4f) continue;
                    float core = d < 0.6f ? 1f : (d < 1.4f ? (1.4f - d) * 1.25f : 0f);
                    float halo = 1f - d / 3.4f;
                    halo *= halo * 0.75f;
                    core *= s.Power * 256f;
                    halo *= s.Power * 256f;
                    row[x] = Screen((uint)row[x],
                        Math.Min(255, (int)(s.CoreR * core + s.R * halo) >> 8),
                        Math.Min(255, (int)(s.CoreG * core + s.G * halo) >> 8),
                        Math.Min(255, (int)(s.CoreB * core + s.B * halo) >> 8));
                }
            }
        }

        // Adds light without ever burning out, and keeps the pixel a valid premultiplied one.
        private static int Screen(uint d, int r, int g, int b)
        {
            if (r > 255) r = 255;
            if (g > 255) g = 255;
            if (b > 255) b = 255;
            int a = Math.Max(r, Math.Max(g, b));
            if (d == 0u) return a << 24 | r << 16 | g << 8 | b;
            int da = (int)(d >> 24), dr = (int)(d >> 16 & 255u), dg = (int)(d >> 8 & 255u), db = (int)(d & 255u);
            da += a * (255 - da) >> 8;
            dr = Math.Min(da, dr + (r * (255 - dr) >> 8));
            dg = Math.Min(da, dg + (g * (255 - dg) >> 8));
            db = Math.Min(da, db + (b * (255 - db) >> 8));
            return da << 24 | dr << 16 | dg << 8 | db;
        }

        private static byte[] Mask(Func<float, float, float, float> f)
        {
            byte[] m = new byte[MaskSize * MaskSize];
            for (int y = 0; y < MaskSize; y++)
                for (int x = 0; x < MaskSize; x++)
                {
                    float u = (x + 0.5f) / MaskSize * 2f - 1f, v = (y + 0.5f) / MaskSize * 2f - 1f, r = (float)Math.Sqrt(u * u + v * v);
                    m[y * MaskSize + x] = r >= 1f ? (byte)0 : (byte)Math.Max(0f, Math.Min(255f, 255f * f(u, v, r)));
                }
            return m;
        }
    }

    // =========================================================================
    // SOMETHING LONG AND SOFT THAT TRAILS BEHIND THE MASCOT: silk, crest plumes
    // =========================================================================
    internal sealed class Streamer
    {
        public const int Nodes = 13;
        public readonly float[] X = new float[Nodes], Y = new float[Nodes];     // with the wave on top
        private readonly float[] _x = new float[Nodes], _y = new float[Nodes];
        private bool _ready;

        public void Reset() { _ready = false; }

        // back: the direction it wants to stream (radians on screen); droop: how much more the end hangs down.
        public void Step(float dt, PointF root, float back, float droop, float length, float wave, float turns, double clock, float air)
        {
            float seg = length / (Nodes - 1), wind = length * 0.9f * air * dt;
            float down = Math.Cos(back) >= 0.0 ? 1f : -1f;      // which way is down for something pointing back
            _x[0] = X[0] = root.X;
            _y[0] = Y[0] = root.Y;
            float prev = back;
            for (int i = 1; i < Nodes; i++)
            {
                float t = i / (float)(Nodes - 1), rest = back + droop * t * down, ang = rest;
                if (_ready)
                {
                    ang = (float)Math.Atan2(_y[i] + (float)Math.Sin(rest) * wind - _y[i - 1], _x[i] + (float)Math.Cos(rest) * wind - _x[i - 1]);
                    ang += Turn(rest - ang) * (1f - (float)Math.Exp(-dt * (13f - 8f * t)));
                    ang = prev + Math.Max(-0.42f, Math.Min(0.42f, Turn(ang - prev)));
                }
                prev = ang;
                _x[i] = _x[i - 1] + (float)Math.Cos(ang) * seg;
                _y[i] = _y[i - 1] + (float)Math.Sin(ang) * seg;
                double shown = ang + wave * (0.15f + 0.85f * t) * Math.Sin(clock - turns * t) + wave * 0.35f * t * Math.Sin(clock * 1.7 - turns * 2.1 * t);
                X[i] = X[i - 1] + (float)Math.Cos(shown) * seg;
                Y[i] = Y[i - 1] + (float)Math.Sin(shown) * seg;
            }
            _ready = true;
        }

        private static float Turn(float a) { return (float)Math.IEEERemainder(a, Math.PI * 2.0); }

        // Everything k times as far from the corner of the screen; back again with 1 / k.
        public void Zoom(float k) { for (int i = 0; i < Nodes; i++) { X[i] *= k; Y[i] *= k; } }

        // A point along it (0..1), on a smooth curve through the nodes.
        public PointF At(float t)
        {
            t = Math.Max(0f, Math.Min(0.9999f, t)) * (Nodes - 1);
            int i = (int)t;
            t -= i;
            int a = Math.Max(0, i - 1), d = Math.Min(Nodes - 1, i + 2);
            return new PointF(Curve(X[a], X[i], X[i + 1], X[d], t), Curve(Y[a], Y[i], Y[i + 1], Y[d], t));
        }

        private static float Curve(float a, float b, float c, float d, float t)
        {
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
        }
    }

    // Turns streamers and curves into lit, folded cloth.
    internal static class Silk
    {
        private const int Across = 9;

        private struct Mark
        {
            public V3 Centre, Across, Lift;
            public float GatherSin, GatherCos, WaveSin, WaveCos;
        }

        // width: half width in pixels. z: how near the viewer it hangs. swell: how much it widens behind the root.
        public static void Ribbon(GearBatch batch, GearMat mat, Streamer s, float ox, float oy, float width, float length, float z, double clock, float swell)
        {
            batch.Add(delegate(GearBatch b) { Weave(b, mat, s, ox, oy, width, length, z, clock, swell); }, 300000);
        }

        private static void Weave(GearBatch batch, GearMat mat, Streamer s, float ox, float oy, float width, float length, float z, double clock, float swell)
        {
            const int rows = 36, marks = 48;
            // Everything that only depends on the way down the cloth is worked out once per mark and blended in between.
            Mark[] line = new Mark[marks + 1];
            for (int k = 0; k <= marks; k++)
            {
                float t = k / (float)marks;
                PointF c = s.At(t), a = s.At(t - 0.02f), b = s.At(t + 0.02f);
                V3 along = new V3(b.X - a.X, b.Y - a.Y, 0f).Unit();
                float w = width * (0.55f + swell * (float)Math.Sin(Math.Min(1f, t * 1.15f) * 2.2f)) * (1f + 0.10f * (float)Math.Sin(clock * 1.6 - t * 11.0));
                double turn = 0.72 * Math.Sin(clock * 0.9 - t * 5.2) + 0.25, gather = clock * 1.3 - t * 6.0, wave = clock * 1.8 - t * 11.0;
                float deep = width * (0.35f + 0.65f * t);
                line[k].Centre = new V3(c.X - ox, c.Y - oy, z);
                line[k].Across = new V3(-along.Y * (float)Math.Cos(turn), along.X * (float)Math.Cos(turn), (float)Math.Sin(turn));
                V3 lift = V3.Cross(along, line[k].Across);
                line[k].Lift = new V3(lift.X * 0.30f, lift.Y * 0.30f, lift.Z);
                line[k].Across = line[k].Across * w;
                line[k].GatherSin = 0.26f * deep * (float)Math.Sin(gather); line[k].GatherCos = 0.26f * deep * (float)Math.Cos(gather);
                line[k].WaveSin = 0.52f * deep * (float)Math.Sin(wave); line[k].WaveCos = 0.52f * deep * (float)Math.Cos(wave);
            }
            V3[] p = new V3[rows * Across];
            float[] u = new float[rows];
            for (int j = 0; j < rows; j++) u[j] = j / (float)(rows - 1) * length / Math.Max(1f, width * 2f) * GearPattern.Size * 0.62f;
            for (int i = 0; i < Across; i++)
            {
                float q = i / (float)(Across - 1) * 2f - 1f;
                float gs = (float)Math.Sin(q * 5.2f), gc = (float)Math.Cos(q * 5.2f), ws = (float)Math.Sin(q * 0.9f), wc = (float)Math.Cos(q * 0.9f);
                // The end is cut like a swallow's tail, its two points a little uneven.
                float cut = (1f - 0.15f * (1f - Math.Abs(q)) - 0.05f * Math.Max(0f, q)) * marks / (rows - 1);
                for (int j = 0; j < rows; j++)
                {
                    float t = j * cut;
                    int k = Math.Min(marks - 1, (int)t);
                    t -= k;
                    Mark a = line[k], b = line[k + 1];
                    // Soft gathers that run along the cloth, and waves that run down it.
                    float fa = a.GatherSin * gc + a.GatherCos * gs + a.WaveSin * wc + a.WaveCos * ws, fb = b.GatherSin * gc + b.GatherCos * gs + b.WaveSin * wc + b.WaveCos * ws;
                    V3 va = a.Centre + a.Across * q + a.Lift * fa, vb = b.Centre + b.Across * q + b.Lift * fb;
                    p[j * Across + i] = va + (vb - va) * t;
                }
            }
            batch.AddSheet(mat, p, u, Across, rows, 1f, 0, 0f);
        }

        public delegate void SpinePoint(float t, out V3 centre, out V3 up, out V3 along, out float radius);

        // A sash wound around the body: only the near or the far half is added, so it really goes around.
        // from, to: the stretch of it that is wanted, 0..1.
        public static void Sash(GearBatch batch, GearMat mat, SpinePoint spine, float turns, float phase, float halfWidth, int part, float from, float to)
        {
            batch.Add(delegate(GearBatch b) { Wind(b, mat, spine, turns, phase, halfWidth, part, from, to); }, 150000);
        }

        private static void Wind(GearBatch batch, GearMat mat, SpinePoint spine, float turns, float phase, float halfWidth, int part, float from, float to)
        {
            const int rows = 96;
            V3[] p = new V3[rows * 5];
            float[] u = new float[rows];
            float run = 0f;
            V3 last = new V3();
            for (int j = 0; j < rows; j++)
            {
                float t = j / (float)(rows - 1), a = phase + turns * 6.2832f * t;
                V3 c, up, along;
                float r;
                spine(t, out c, out up, out along, out r);
                float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
                V3 flank = V3.Cross(along, up).Unit();
                if (flank.Z < 0f) flank = flank * -1f;
                V3 mid = c + up * (cos * r) + flank * (sin * r);
                float w = halfWidth * (float)Math.Pow(Math.Sin(Math.PI * (0.06 + 0.88 * t)), 0.35);
                // Lies on the body, leaning along the winding.
                V3 across = (along + up * (0.38f * sin) - flank * (0.38f * cos)).Unit();
                V3 outward = up * cos + flank * sin;
                if (j > 0) run += (mid - last).Length;
                last = mid;
                u[j] = run / Math.Max(1f, halfWidth * 2f) * GearPattern.Size * 0.62f;
                for (int i = 0; i < 5; i++)
                {
                    float q = i / 4f * 2f - 1f;
                    p[j * 5 + i] = mid + across * (q * w) + outward * (halfWidth * 0.30f * (1f - q * q));
                }
            }
            int first = Math.Max(0, (int)(from * (rows - 1))), count = Math.Min(rows - 1, (int)Math.Ceiling(to * (rows - 1))) - first + 1;
            if (count < 2) return;
            if (count < rows)
            {
                Array.Copy(p, first * 5, p, 0, count * 5);
                Array.Copy(u, first, u, 0, count);
            }
            batch.AddSheet(mat, p, u, 5, count, 1f, part, 0f);
        }

        // A round, tapering strand along a list of points.
        public static void Strand(GearBatch batch, GearMat mat, PointF[] path, float root, float tip, float z)
        {
            batch.Add(delegate(GearBatch b) { Spin(b, mat, path, root, tip, z); }, 40000);
        }

        private static void Spin(GearBatch batch, GearMat mat, PointF[] path, float root, float tip, float z)
        {
            const int sides = 6;
            int rows = path.Length;
            V3[] p = new V3[rows * sides];
            float[] u = new float[rows];
            for (int j = 0; j < rows; j++)
            {
                PointF a = path[Math.Max(0, j - 1)], b = path[Math.Min(rows - 1, j + 1)];
                V3 along = new V3(b.X - a.X, b.Y - a.Y, 0f).Unit();
                float t = j / (float)(rows - 1), r = root + (tip - root) * t;
                for (int i = 0; i < sides; i++)
                {
                    float q = i / (float)(sides - 1) * 3.1416f;     // only the half that can be seen
                    float c = (float)Math.Cos(q) * r, d = (float)Math.Sin(q) * r;
                    p[j * sides + i] = new V3(path[j].X - along.Y * c, path[j].Y + along.X * c, z + d);
                }
            }
            batch.AddSheet(mat, p, u, sides, rows, 1f, 0, 0f);
        }
    }

    // =========================================================================
    // MOVING FIRE: every element has a loop of pictures, so each tongue boils while it flies
    // =========================================================================
    internal static class FlameBook
    {
        public const int Kinds = 8, Frames = 10, IceShard = 4;
        private const int S = 128;
        private static readonly PremulTextureBuffer[][] Books = new PremulTextureBuffer[Kinds][];
        private static readonly object Gate = new object();

        // kind: 0, 1 fire, 2 embers, 3 frost, 4 ice shard, 5 jade fire, 6 plasma, 7 cosmic
        public static PremulTextureBuffer Get(int kind, int frame)
        {
            PremulTextureBuffer[] book = Books[kind];
            if (book == null)
            {
                lock (Gate)
                {
                    if (Books[kind] == null) Books[kind] = kind == IceShard ? Shards() : Burn(kind);
                    book = Books[kind];
                }
            }
            return book[(frame % Frames + Frames) % Frames];
        }

        public static void Warm()
        {
            for (int k = 0; k < Kinds; k++) Get(k, 0);
        }

        private static readonly int[][] Ramps = new int[][]
        {
            new int[] { 0x5A0600, 0xD62A02, 0xFF7A10, 0xFFC848, 0xFFF6C8 },
            new int[] { 0x4A0204, 0xC21404, 0xFF5408, 0xFFB030, 0xFFF0B4 },
            new int[] { 0x5A1C00, 0xC85A06, 0xFF9C24, 0xFFD870, 0xFFF8DC },
            new int[] { 0x06306E, 0x1478D0, 0x46C4FF, 0xB4F0FF, 0xFFFFFF },
            null,
            new int[] { 0x013C2C, 0x04966A, 0x1EE6A4, 0x9CFFD8, 0xF6FFF4 },
            new int[] { 0x1E0660, 0x5A1CD8, 0x9C5CFF, 0xA8E4FF, 0xFFFFFF },
            null
        };

        private static PremulTextureBuffer[] Burn(int kind)
        {
            PremulTextureBuffer[] book = new PremulTextureBuffer[Frames];
            int[] ramp = Ramps[kind];
            bool plasma = kind == 6, frost = kind == 3;
            FrameWork.Rows(0, Frames, 40000, delegate(int from, int to)
            {
                for (int f = from; f < to; f++)
                {
                    float phase = f / (float)Frames;
                    int[] px = new int[S * S];
                    for (int y = 0; y < S; y++)
                        for (int x = 0; x < S; x++)
                        {
                            float u = (x + 0.5f) / S, v = (y + 0.5f) / S * 2f - 1f;
                            // The fire streams towards +X; the loop closes because the noise repeats after 1.
                            float bend = SkinNoise.Fractal(u - phase, v * 0.5f + 0.5f, 3, 2, 3, 40 + kind, false) - 0.5f;
                            float n = SkinNoise.Fractal(u * 1.0f - phase + bend * 0.16f, v * 0.5f + bend * 0.40f, 4, 3, 5, 60 + kind, plasma);
                            float edge = Math.Min(1f, u * 5.5f) * Math.Min(1f, (1f - u) * 1.5f);
                            float half = 0.80f * (float)Math.Pow(Math.Sin(Math.PI * Math.Min(1f, 0.10f + 0.90f * u)), 0.75);
                            float body = 1f - Math.Abs(v + bend * 0.55f) / Math.Max(0.05f, half);
                            float heat = body * 0.95f + (n - 0.55f) * (plasma ? 2.0f : 1.75f) * (0.45f + 0.75f * u);
                            heat = heat * edge - (1f - edge) * 0.25f;
                            if (heat <= 0.02f) continue;
                            // A crisp front with a thin soft rim, instead of a blurry blob.
                            float a = Smooth(0.02f, frost ? 0.60f : 0.36f, heat);
                            float hot = Math.Min(1f, heat * (plasma ? 1.15f : 1.30f));
                            int c;
                            if (kind == 7)
                            {
                                Color hue = Dragon3DRenderer.ColorFromHsv((408f - 210f * u - 90f * (n - 0.5f)) % 360f, 0.85f * (1f - hot * hot), 1f);
                                float k = 0.35f + 0.65f * hot;
                                c = (int)(hue.R * k) << 16 | (int)(hue.G * k) << 8 | (int)(hue.B * k);
                            }
                            else c = Pick(ramp, hot);
                            float cover = a * (0.50f + 0.42f * hot);
                            px[y * S + x] = (int)(cover * 255f) << 24 | (int)((c >> 16 & 255) * cover) << 16 | (int)((c >> 8 & 255) * cover) << 8 | (int)((c & 255) * cover);
                        }
                    book[f] = new PremulTextureBuffer(px, S, S).FindGaps(px, 0x02000000u);
                }
            });
            return book;
        }

        // A tumbling ice crystal, lit like the other gems.
        private static PremulTextureBuffer[] Shards()
        {
            PremulTextureBuffer[] book = new PremulTextureBuffer[Frames];
            GearMesh mesh = new GearMesh();
            mesh.Crystal(GearMat.Ice, new V3(-6f, 0f, 0f), new V3(1f, 0f, 0f), 60f, 13f);
            mesh.Crystal(GearMat.Ice, new V3(6f, 0f, 0f), new V3(-1f, 0f, 0f), 44f, 13f);
            mesh.Crystal(GearMat.BlueCrystal, new V3(-10f, 0f, 0f), new V3(0.75f, 0.6f, 0.2f), 34f, 7f);
            GearBatch batch = new GearBatch();
            using (LayeredCanvas canvas = new LayeredCanvas(S, S))
                for (int f = 0; f < Frames; f++)
                {
                    using (Graphics g = canvas.BeginFrame())
                    {
                        g.Clear(Color.Transparent);
                        batch.Clear();
                        // The mesh repeats after a sixth of a turn; one odd piece makes the tumble visible.
                        batch.Add(mesh, GearFrame.Facing(S * 0.5f, S * 0.5f, 0f, 1f, 1f).Then(0f, 0f, 0f, 0f, 0f, f * 6.2832f / Frames, 1f), 0);
                        batch.Draw(canvas);
                        canvas.Finish(g);
                    }
                    book[f] = new PremulTextureBuffer(canvas.Bitmap);
                    book[f].FindGaps(book[f].Pixels, 0x02000000u);
                }
            return book;
        }

        private static float Smooth(float a, float b, float v)
        {
            v = Math.Max(0f, Math.Min(1f, (v - a) / (b - a)));
            return v * v * (3f - 2f * v);
        }

        private static int Pick(int[] stops, float v)
        {
            v = Math.Max(0f, Math.Min(0.9999f, v)) * (stops.Length - 1);
            int i = (int)v, c = 0;
            v -= i;
            for (int s = 16; s >= 0; s -= 8) c |= (int)((stops[i] >> s & 255) * (1f - v) + (stops[i + 1] >> s & 255) * v) << s;
            return c;
        }
    }
}
