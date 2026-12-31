using System;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // FLAMES THAT RISE FROM A BODY: for every place is worked out how far below it the body burns; the pattern of the fire, which climbs
    // all the time, says how high it reaches there. So the tongues follow every pose, and bend when he flies.
    // =========================================================================
    internal sealed unsafe class DemonAura
    {
        private const int Cell = 12, Log = 8, Tile = 1 << Log;
        private static byte[] _broad, _fine;                    // the pattern: broad tongues and what flickers in them
        private static readonly object Gate = new object();

        private struct Bone { public float X0, Y0, X1, Y1, R; }
        private Bone[] _bones = new Bone[24];
        private int _count;

        public int[] Colours;                                   // 256 of them, from the outermost tip to the heart, premultiplied
        public float Tall, Thick, Fast, Broad = 1f;             // Tall, Thick: in pixels
        public PointF Way = new PointF(0f, -1f);                // where the fire goes, one long
        public RectangleF Window;                               // where it may burn; towards its edge it goes out
        public double Time;
        public int Seed;

        public void Begin() { _count = 0; }

        public void Add(V3 a, V3 b, float r)
        {
            if (_count == _bones.Length) return;
            Bone o = new Bone();
            o.X0 = a.X; o.Y0 = a.Y; o.X1 = b.X; o.Y1 = b.Y; o.R = r;
            _bones[_count++] = o;
        }

        private static byte[] Pattern(int across, int down, int octaves, int seed)
        {
            float[] v = new float[Tile * Tile];
            float lo = float.MaxValue, hi = float.MinValue;
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    float n = v[y * Tile + x] = SkinNoise.Fractal(x / (float)Tile, y / (float)Tile, across, down, octaves, seed, false);
                    lo = Math.Min(lo, n);
                    hi = Math.Max(hi, n);
                }
            byte[] b = new byte[v.Length];
            for (int i = 0; i < b.Length; i++) b[i] = (byte)(255f * (v[i] - lo) / (hi - lo));
            return b;
        }

        // Colours with how solid they are, evenly spread from the tip to the heart.
        public static int[] Ramp(Color[] stops, float[] at, float[] solid)
        {
            int[] all = new int[256];
            for (int i = 1; i < 256; i++)
            {
                float h = i / 255f;
                int k = 0;
                while (k < at.Length - 2 && h > at[k + 1]) k++;
                float t = Math.Max(0f, Math.Min(1f, (h - at[k]) / (at[k + 1] - at[k]))), a = solid[k] + (solid[k + 1] - solid[k]) * t;
                Color p = stops[k], q = stops[k + 1];
                all[i] = (int)(a * 255f) << 24 | (int)((p.R + (q.R - p.R) * t) * a) << 16 | (int)((p.G + (q.G - p.G) * t) * a) << 8 | (int)((p.B + (q.B - p.B) * t) * a);
            }
            return all;
        }

        // power: 0 = nothing, 1 = as the colours are.
        public void Lay(LayeredCanvas canvas, float power)
        {
            if (_count == 0 || power <= 0.02f || Tall < 4f) return;
            lock (Gate)
                if (_broad == null)
                {
                    _broad = Pattern(10, 6, 2, 91);
                    _fine = Pattern(19, 13, 3, 57);
                }
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < _count; i++)
            {
                Bone b = _bones[i];
                x0 = Math.Min(x0, Math.Min(b.X0, b.X1) - b.R); x1 = Math.Max(x1, Math.Max(b.X0, b.X1) + b.R);
                y0 = Math.Min(y0, Math.Min(b.Y0, b.Y1) - b.R); y1 = Math.Max(y1, Math.Max(b.Y0, b.Y1) + b.R);
            }
            float aside = Thick * 1.4f + Math.Abs(Way.X) * Tall;
            int left = Math.Max(0, (int)Math.Max(Window.Left, x0 - aside)), right = Math.Min(canvas.Width, (int)Math.Min(Window.Right, x1 + aside) + 1);
            int top = Math.Max(0, (int)Math.Max(Window.Top, y0 + Math.Min(0f, Way.Y) * Tall - Thick)), bottom = Math.Min(canvas.Height, (int)Math.Min(Window.Bottom, y1 + Thick) + 1);
            if (right - left < 4 || bottom - top < 4) return;

            // How far it is to the body, on a coarse grid that reaches a little further.
            int gx = left - 2 * Cell, gy = top - 2 * Cell, gw = (right - left) / Cell + 6, gh = (int)(bottom - top + Tall * 1.2f) / Cell + 6;
            float[] near = new float[gw * gh];
            for (int j = 0; j < gh; j++)
                for (int i = 0; i < gw; i++)
                {
                    float px = gx + i * Cell, py = gy + j * Cell, best = 1e6f;
                    for (int n = 0; n < _count; n++)
                    {
                        Bone b = _bones[n];
                        float ex = b.X1 - b.X0, ey = b.Y1 - b.Y0, qx = px - b.X0, qy = py - b.Y0, t = (qx * ex + qy * ey) / Math.Max(0.01f, ex * ex + ey * ey);
                        t = t < 0f ? 0f : t > 1f ? 1f : t;
                        qx -= ex * t; qy -= ey * t;
                        float d = (float)Math.Sqrt(qx * qx + qy * qy) - b.R;
                        if (d < best) best = d;
                    }
                    near[j * gw + i] = best;
                }

            float tall = Tall, thick = Thick, dx = Way.X, dy = Way.Y, scale = 1.05f * Tile / (Broad * 6.2f * thick), rise = (float)(Time * Fast % 1.0) * Tile, rise2 = (float)(Time * Fast * 1.7 % 1.0) * Tile, ox = Seed * 37.7f, edge = Math.Max(6f, tall * 0.30f);
            RectangleF win = Window;
            int[] colours = Colours;
            byte[] broad = _broad, fine = _fine;
            int strong = (int)(Math.Min(1f, power) * 256f);
            canvas.Add(top, bottom, delegate(int from, int to)
            {
                int half = (right - left) / 2 + 2;
                float[] above = new float[half], below = new float[half];
                int have = int.MinValue;
                fixed (float* grid = near) fixed (byte* pb = broad) fixed (byte* pf = fine) fixed (int* colour = colours)
                    for (int y = from; y < to; y++)
                    {
                        int row = (y - top) >> 1;
                        if (row != have)
                        {
                            if (row == have + 1) { float[] s = above; above = below; below = s; }
                            else Heat(above, top + row * 2, left, grid, gw, gh, gx, gy, pb, pf, scale, ox, rise, rise2, tall, thick, dx, dy, win, edge);
                            Heat(below, top + row * 2 + 2, left, grid, gw, gh, gx, gy, pb, pf, scale, ox, rise, rise2, tall, thick, dx, dy, win, edge);
                            have = row;
                        }
                        float down = ((y - top) & 1) * 0.5f;
                        int* o = canvas.Row(y);
                        for (int x = left; x < right; x++)
                        {
                            int i = (x - left) >> 1;
                            float h = above[i] + (below[i] - above[i]) * down;
                            if (((x - left) & 1) != 0) h = (h + above[i + 1] + (below[i + 1] - above[i + 1]) * down) * 0.5f;
                            if (h <= 0.004f) continue;
                            uint c = (uint)colour[h >= 1f ? 255 : (int)(h * 255f)];
                            if (strong < 256) c = ((c >> 8 & 0x00FF00FFu) * (uint)strong & 0xFF00FF00u) | ((c & 0x00FF00FFu) * (uint)strong >> 8 & 0x00FF00FFu);
                            if (c != 0u) o[x] = (int)LayeredCanvas.Blend(c, (uint)o[x]);
                        }
                    }
            });
        }

        // One line of the fire, for every other pixel.
        private static void Heat(float[] line, int y, int left, float* near, int gw, int gh, int gx, int gy, byte* broad, byte* fine, float scale, float ox, float rise, float rise2, float tall, float thick, float dx, float dy, RectangleF win, float edge)
        {
            const float Far = 8192f;            // no place in the pattern is negative
            float ends = Math.Min(1f, Math.Min((y - win.Top) / edge, (win.Bottom - y) / edge));
            if (ends <= 0f) { Array.Clear(line, 0, line.Length); return; }
            for (int i = 0; i < line.Length; i++)
            {
                float x = left + i * 2, across = (y * dx - x * dy) * scale + Far, along = -(x * dx + y * dy) * scale;
                float n1 = At(broad, across + ox, along * 0.32f + rise + Far), n2 = At(fine, across * 0.9f + 31f + n1 * 34f, along * 0.58f + rise2 + Far), n = 0.66f * n1 + 0.34f * n2;
                float high = n > 0.22f ? (n - 0.22f) * 1.42f : 0f;
                high = high > 1f ? 1f : high;
                float up = high * high * tall, sway = (n2 - 0.5f) * thick * 1.1f, sx = (x - dy * sway - dx * up - gx) * (1f / Cell), sy = (y + dx * sway - dy * up - gy) * (1f / Cell);
                if (sx < 0f) sx = 0f; else if (sx > gw - 1.01f) sx = gw - 1.01f;
                if (sy < 0f) sy = 0f; else if (sy > gh - 1.01f) sy = gh - 1.01f;
                int ix = (int)sx, iy = (int)sy;
                float* g = near + iy * gw + ix;
                sx -= ix; sy -= iy;
                float d = (g[0] * (1f - sx) + g[1] * sx) * (1f - sy) + (g[gw] * (1f - sx) + g[gw + 1] * sx) * sy, reach = thick * (0.35f + 0.9f * n);
                float h = 1f - d / reach;
                if (h <= 0f) { line[i] = 0f; continue; }
                if (h > 1f) h = 1f;
                // Thinner towards the tips, and never quite even.
                h *= 0.42f + 0.30f * n1 + 0.55f * n2;
                h *= 1f - 0.62f * up / tall;
                float side = Math.Min(ends, Math.Min((x - win.Left) / edge, (win.Right - x) / edge));
                if (side < 1f) h = side <= 0f ? 0f : h - (1f - side) * 0.8f;
                line[i] = h < 0f ? 0f : h;
            }
        }

        private static float At(byte* p, float u, float v)
        {
            int iu = (int)u, iv = (int)v;
            float fu = u - iu, fv = v - iv;
            iu &= Tile - 1; iv &= Tile - 1;
            int ju = iu + 1 & Tile - 1, jv = iv + 1 & Tile - 1;
            float a = p[iv << Log | iu], b = p[iv << Log | ju], c = p[jv << Log | iu], d = p[jv << Log | ju];
            return ((a + (b - a) * fu) * (1f - fv) + (c + (d - c) * fu) * fv) * (1f / 255f);
        }
    }
}
