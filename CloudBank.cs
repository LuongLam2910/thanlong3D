using System;
using System.Drawing;

namespace DesktopDragon3D
{
    // A round piece of cloud: middle on screen, how near it is (Z, in pixels), size and strength.
    internal struct CloudLobe
    {
        public float X, Y, Z, R, Alpha, Firm;      // Firm: how quickly it closes from its outline inwards, 1 = thin mist
        public int Seed;
    }

    // =========================================================================
    // A SOLID CLOUD: round lobes that melt into one another. For every pixel the front of the bank is worked out with
    // the direction it faces, and lit from the upper left, so it keeps its shape and stays sharp at any size and speed.
    // =========================================================================
    internal sealed unsafe class CloudBank
    {
        private const int Grain = 128;              // side of the rough pattern, which repeats
        private const float Flat = 1.20f;           // lobes are this much wider than high
        private const float Reach = 1.22f;          // the pattern pushes the outline out by up to this much
        private static readonly float[] Rough = MakeRough();        // three numbers a point: height and its slope to the right and down

        private CloudLobe[] _lobes = new CloudLobe[64];
        private int _count;

        public Color Shade, Body, Light, Glow;

        public void Begin() { _count = 0; }

        public void Add(float x, float y, float z, float r, float alpha, float firm, int seed)
        {
            if (r < 1.5f || alpha < 0.02f) return;
            if (_count == _lobes.Length) Array.Resize(ref _lobes, _count * 2);
            CloudLobe l = new CloudLobe();
            l.X = x; l.Y = y; l.Z = z; l.R = r;
            l.Alpha = Math.Min(1f, alpha);
            l.Firm = firm;
            l.Seed = seed;
            _lobes[_count++] = l;
        }

        // Adds what was collected to the surface as one layer. middle, size: height on screen where the cloud is neither
        // lit nor shaded by itself, and how far it reaches from there.
        // coarse: worked out for every other pixel and filled in smoothly; on a big cloud nobody can tell the difference.
        public void Lay(LayeredCanvas canvas, float middle, float size, bool coarse)
        {
            if (_count == 0) return;
            CloudLobe[] lobes = new CloudLobe[_count];
            Array.Copy(_lobes, lobes, _count);
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (CloudLobe l in lobes)
            {
                float r = l.R * Reach;
                x0 = Math.Min(x0, l.X - r); x1 = Math.Max(x1, l.X + r);
                y0 = Math.Min(y0, l.Y - r); y1 = Math.Max(y1, l.Y + r);
            }
            int left = Math.Max(0, (int)x0), right = Math.Min(canvas.Width, (int)x1 + 1);
            if (left >= right) return;
            Lamp lamp = new Lamp();
            lamp.Shade = Shade; lamp.Body = Body; lamp.Light = Light; lamp.Glow = Glow;
            if (!coarse)
            {
                lamp.Middle = middle; lamp.Size = size;
                canvas.Add((int)y0, (int)y1 + 1, delegate(int from, int to)
                {
                    Spot[] spots = new Spot[right - left];
                    uint[] line = new uint[right - left];
                    for (int y = from; y < to; y++)
                    {
                        if (!FillRow(lobes, left, y, spots, line, lamp)) continue;
                        int* row = canvas.Row(y);
                        for (int x = left; x < right; x++) if (line[x - left] != 0u) row[x] = (int)LayeredCanvas.Blend(line[x - left], (uint)row[x]);
                    }
                });
                return;
            }

            for (int i = 0; i < lobes.Length; i++) { lobes[i].X *= 0.5f; lobes[i].Y *= 0.5f; lobes[i].Z *= 0.5f; lobes[i].R *= 0.5f; }
            lamp.Middle = middle * 0.5f; lamp.Size = size * 0.5f;
            int start = (left >> 1) - 1, count = (right >> 1) - start + 3;
            canvas.Add((int)y0 - 2, (int)y1 + 3, delegate(int from, int to)
            {
                Spot[] spots = new Spot[count];
                uint[] above = new uint[count], below = new uint[count], swap;
                bool some = false, more = false;
                int have = int.MinValue;        // the row "above" holds
                for (int y = from; y < to; y++)
                {
                    int half = y - 1 >> 1;
                    if (half != have)
                    {
                        if (half == have + 1) { swap = above; above = below; below = swap; some = more; }
                        else some = FillRow(lobes, start, half, spots, above, lamp);
                        more = FillRow(lobes, start, half + 1, spots, below, lamp);
                        have = half;
                    }
                    if (!some && !more) continue;
                    uint fy = (y & 1) != 0 ? 1u : 3u;
                    int* row = canvas.Row(y);
                    for (int x = left; x < right; x++)
                    {
                        int i = (x - 1 >> 1) - start;
                        uint a = above[i], b = above[i + 1], c = below[i], d = below[i + 1];
                        if ((a | b | c | d) == 0u) continue;
                        uint fx = (x & 1) != 0 ? 1u : 3u, w11 = fx * fy, w01 = (4u - fx) * fy, w10 = fx * (4u - fy), w00 = 16u - w11 - w01 - w10;
                        uint rb = ((a & 0x00FF00FFu) * w00 + (b & 0x00FF00FFu) * w10 + (c & 0x00FF00FFu) * w01 + (d & 0x00FF00FFu) * w11 + 0x00080008u) >> 4 & 0x00FF00FFu;
                        uint ag = ((a >> 8 & 0x00FF00FFu) * w00 + (b >> 8 & 0x00FF00FFu) * w10 + (c >> 8 & 0x00FF00FFu) * w01 + (d >> 8 & 0x00FF00FFu) * w11 + 0x00080008u) >> 4 & 0x00FF00FFu;
                        row[x] = (int)LayeredCanvas.Blend(ag << 8 | rb, (uint)row[x]);
                    }
                }
            });
        }

        private struct Lamp { public Color Shade, Body, Light, Glow; public float Middle, Size; }

        private struct Spot { public float Cover, Z, X, Y, N, Crease; }

        // One row of the cloud as premultiplied colours; false = nothing in it, then "to" is all empty.
        private static bool FillRow(CloudLobe[] lobes, int left, int y, Spot[] line, uint[] to, Lamp lamp)
        {
            int right = left + line.Length;
            Color shade = lamp.Shade, body = lamp.Body, light = lamp.Light, glow = lamp.Glow;
            Array.Clear(to, 0, to.Length);
            fixed (Spot* spots = line)
            fixed (float* rough = Rough)
            {
                int first = right, last = left - 1;
                for (int i = 0; i < lobes.Length; i++)
                {
                    CloudLobe l = lobes[i];
                    float inv = 1f / l.R, dy = (y + 0.5f - l.Y) * inv * Flat;
                    float half = Reach * Reach - dy * dy;
                    if (half <= 0f) continue;
                    half = (float)Math.Sqrt(half) * l.R;
                    int a = Math.Max(left, (int)(l.X - half)), b = Math.Min(right - 1, (int)(l.X + half) + 1);
                    if (a > b) continue;
                    first = Math.Min(first, a);
                    last = Math.Max(last, b);
                    float melt = 0.54f * l.R, su = l.Seed * 37.7f + 400f, sv = l.Seed * 61.3f + 400f;
                    // Small lobes show a small part of the pattern: its bumps stay about as big in all of them.
                    float grain = 22f;
                    for (int x = a; x <= b; x++)
                    {
                        float dx = (x + 0.5f - l.X) * inv, q = dx * dx + dy * dy;
                        if (q >= Reach * Reach) continue;
                        float u = su + dx * grain, v = sv + dy * grain;
                        int iu = (int)u, iv = (int)v;
                        float fu = u - iu, fv = v - iv;
                        int p0 = (iv & Grain - 1) * Grain, p1 = (iv + 1 & Grain - 1) * Grain, c0 = iu & Grain - 1, c1 = iu + 1 & Grain - 1;
                        float* n00 = rough + (p0 + c0) * 3, n10 = rough + (p0 + c1) * 3, n01 = rough + (p1 + c0) * 3, n11 = rough + (p1 + c1) * 3;
                        float w11 = fu * fv, w10 = fu - w11, w01 = fv - w11, w00 = 1f - fu - w01;
                        q -= (n00[0] * w00 + n10[0] * w10 + n01[0] * w01 + n11[0] * w11) * 0.50f;
                        if (q >= 1f) continue;
                        if (q < 0f) q = 0f;
                        float rise = (float)Math.Sqrt(1f - q), z = l.Z + l.R * rise;
                        float c = (1f - q) * l.Firm;
                        c = (c < 1f ? c * c * (3f - 2f * c) : 1f) * l.Alpha;
                        float nx = dx - (n00[1] * w00 + n10[1] * w10 + n01[1] * w01 + n11[1] * w11) * 0.30f;
                        float ny = dy - (n00[2] * w00 + n10[2] * w10 + n01[2] * w01 + n11[2] * w11) * 0.30f;
                        Spot* s = spots + (x - left);
                        if (s->Cover <= 0f)
                        {
                            s->Cover = c; s->Z = z; s->X = nx; s->Y = ny; s->N = rise; s->Crease = 0f;
                            continue;
                        }
                        float k = 0.5f + 0.5f * (z - s->Z) / melt;
                        k = k <= 0f ? 0f : k >= 1f ? 1f : k;
                        float take = k * c;
                        float seam = 4f * k * (1f - k) * Math.Min(s->Cover, c);
                        s->Z += (z - s->Z) * take + 0.32f * melt * k * (1f - k) * c;
                        s->X += (nx - s->X) * take;
                        s->Y += (ny - s->Y) * take;
                        s->N += (rise - s->N) * take;
                        s->Crease = Math.Min(0.48f, s->Crease * (1f - take * 0.50f) + seam * 0.36f);
                        s->Cover += (1f - s->Cover) * c;
                    }
                }
                if (first > last) return false;

                float high = (y + 0.5f - lamp.Middle) / lamp.Size;       // -1 top .. 1 bottom
                float below = high < -1f ? 0f : high > 1f ? Math.Max(0.55f, 1.3f - 0.3f * high) : 0.5f + 0.5f * high;
                for (int x = first; x <= last; x++)
                {
                    Spot* s = spots + (x - left);
                    if (s->Cover <= 0f) continue;
                    float n = s->N + 0.12f, len = 1f / (float)Math.Sqrt(s->X * s->X + s->Y * s->Y + n * n);
                    float nx = s->X * len, ny = s->Y * len, nz = n * len;
                    float lit = (-0.44f * nx - 0.72f * ny + 0.53f * nz + 0.46f) * 0.74f - 0.28f * below - s->Crease;
                    lit = lit < 0f ? 0f : lit > 1f ? 1f : lit;
                    float r, g, b;
                    if (lit < 0.48f)
                    {
                        float t = lit / 0.48f;
                        t = t * t * (3f - 2f * t);
                        r = shade.R + (body.R - shade.R) * t; g = shade.G + (body.G - shade.G) * t; b = shade.B + (body.B - shade.B) * t;
                    }
                    else
                    {
                        float t = (lit - 0.48f) / 0.50f;
                        t = t > 1f ? 1f : t * t * (3f - 2f * t);
                        r = body.R + (light.R - body.R) * t; g = body.G + (light.G - body.G) * t; b = body.B + (light.B - body.B) * t;
                    }
                    // Light shines through where it is thin, most of all along the lower edge.
                    float thin = (1f - nz) * (1f - nz) * (0.20f + 0.40f * below);
                    r += glow.R * thin * 0.55f; g += glow.G * thin * 0.55f; b += glow.B * thin * 0.40f;
                    float a = s->Cover * 255f, m = s->Cover;
                    uint ia = (uint)a, ir = (uint)(Math.Min(255f, r) * m), ig = (uint)(Math.Min(255f, g) * m), ib = (uint)(Math.Min(255f, b) * m);
                    if (ir > ia) ir = ia;
                    if (ig > ia) ig = ia;
                    if (ib > ia) ib = ia;
                    to[x - left] = ia << 24 | ir << 16 | ig << 8 | ib;
                    s->Cover = 0f;
                    s->Crease = 0f;
                }
                return true;
            }
        }

        private static float[] MakeRough()
        {
            float[] h = new float[Grain * Grain];
            float power = 0.62f;
            for (int cells = 8, octave = 0; octave < 3; cells *= 2, octave++, power *= 0.46f)
            {
                float[] dots = new float[cells * cells];
                Random rng = new Random(71 + octave);
                for (int i = 0; i < dots.Length; i++) dots[i] = (float)rng.NextDouble() * 2f - 1f;
                for (int y = 0; y < Grain; y++)
                    for (int x = 0; x < Grain; x++)
                    {
                        float u = x * cells / (float)Grain, v = y * cells / (float)Grain;
                        int iu = (int)u, iv = (int)v;
                        u -= iu; v -= iv;
                        u = u * u * (3f - 2f * u);
                        v = v * v * (3f - 2f * v);
                        int ju = (iu + 1) % cells, jv = (iv + 1) % cells;
                        float a = dots[iv * cells + iu] + (dots[iv * cells + ju] - dots[iv * cells + iu]) * u;
                        float b = dots[jv * cells + iu] + (dots[jv * cells + ju] - dots[jv * cells + iu]) * u;
                        h[y * Grain + x] += (a + (b - a) * v) * power;
                    }
            }
            float[] all = new float[Grain * Grain * 3];
            for (int y = 0; y < Grain; y++)
                for (int x = 0; x < Grain; x++)
                {
                    int i = (y * Grain + x) * 3;
                    all[i] = h[y * Grain + x];
                    all[i + 1] = (h[y * Grain + (x + 1) % Grain] - h[y * Grain + (x + Grain - 1) % Grain]) * 2.2f;
                    all[i + 2] = (h[(y + 1) % Grain * Grain + x] - h[(y + Grain - 1) % Grain * Grain + x]) * 2.2f;
                }
            return all;
        }
    }
}
