using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace DesktopDragon3D
{
    // Where the portal stands in space: x right, y down, z towards the viewer, seen through a camera in front of it.
    // The disc is turned about its upright axis, so the mascot flies out sideways and a little towards the viewer.
    internal sealed class PortalSpace
    {
        public const float CosTurn = 0.64f;
        public static readonly float SinTurn = (float)Math.Sqrt(1f - CosTurn * CosTurn);
        public readonly float Facing;
        public readonly float Camera;       // distance of the eye

        public PortalSpace(float facing, float radius)
        {
            Facing = facing;
            Camera = radius * 6f;
        }

        // From the disc's own axes (along it, down, out of it) to space.
        public void ToSpace(float a, float b, float n, out float x, out float y, out float z)
        {
            x = a * CosTurn + n * Facing * SinTurn;
            y = b;
            z = -a * Facing * SinTurn + n * CosTurn;
        }

        // How far in front of the disc a point in space is.
        public float InFront(float x, float z)
        {
            return x * Facing * SinTurn + z * CosTurn;
        }

        public PointF Project(float x, float y, float z)
        {
            float k = Camera / (Camera - z);
            return new PointF(x * k, y * k);
        }

        public PointF ProjectDisc(float a, float b, float n)
        {
            float x, y, z;
            ToSpace(a, b, n, out x, out y, out z);
            return Project(x, y, z);
        }
    }

    // =========================================================================
    // THE PORTAL ITSELF, IN 3D: A BEVELLED METAL RING WITH GLOWING RUNES AROUND A DEEP TUNNEL
    // Rays are cast once per pixel when the portal is made; the hit points (position, normal, depth) are
    // kept, so every frame only has to light and texture them. That is what makes full sharpness affordable.
    // =========================================================================
    internal sealed unsafe class PortalSurface
    {
        private const int Segments = 24;
        private const float TwoPi = (float)(Math.PI * 2.0);

        private struct Hit
        {
            public float Ring;                  // how much of the pixel the ring covers
            public float Nx, Ny, Nz;            // ring: surface normal
            public float Inward, Out;           // ring: normal towards the middle / out of the disc
            public float Angle, Across;         // ring: way around (0..1), across the band (-1..1)
            public float Hole;                  // how much of the pixel the opening covers
            public float Turn, Depth, Size;     // tunnel: way around (0..1), log depth, size of the circle hit in pixels
            public float Near, Fog, Core, Shade;
            public int Mip;
        }

        private readonly Hit[] _hits;
        private readonly int _w, _h;
        private readonly int[] _from, _to;      // first and last pixel hit in each row
        private readonly float[] _metal, _light, _glow;

        public PortalSurface(PortalSpace space, float radius, Color primary, Color glow, Color light)
        {
            _w = (int)Math.Ceiling(radius * 1.90f) | 1;
            _h = (int)Math.Ceiling(radius * 2.60f) | 1;
            _hits = new Hit[_w * _h];
            _from = new int[_h];
            _to = new int[_h];
            _metal = new float[] { 44f + primary.R * 0.62f, 38f + primary.G * 0.56f, 58f + primary.B * 0.50f };
            _light = new float[] { light.R, light.G, light.B };
            _glow = new float[] { (glow.R + 255) * 0.5f, (glow.G + 255) * 0.5f, (glow.B + 255) * 0.5f };
            FrameWork.Rows(0, _h, _w * 60, delegate(int from, int to)
            {
                for (int y = from; y < to; y++)
                {
                    _from[y] = _w;
                    for (int x = 0; x < _w; x++)
                    {
                        Hit h = Cast(space, radius, x - _w / 2, y - _h / 2);
                        _hits[y * _w + x] = h;
                        if (h.Ring <= 0f && h.Hole <= 0f) continue;
                        _from[y] = Math.Min(_from[y], x);
                        _to[y] = x;
                    }
                }
            });
        }

        private static Hit Cast(PortalSpace sp, float radius, float px, float py)
        {
            Hit h = new Hit();
            float eye = sp.Camera;
            float len = (float)Math.Sqrt(px * px + py * py + eye * eye);
            float dx = px / len, dy = py / len, dz = -eye / len;
            float sin = PortalSpace.SinTurn * sp.Facing, cos = PortalSpace.CosTurn;

            // Eye and ray in the disc's own axes.
            float oa = -eye * sin, on = eye * cos;
            float da = dx * cos - dz * sin, db = dy, dn = dx * sin + dz * cos;

            // The ring: a bevelled bar bent into a circle, found by walking along the ray.
            float mid = radius * 0.955f, halfW = radius * 0.112f, halfT = radius * 0.085f, bevel = radius * 0.034f;
            float t = eye - radius * 1.3f, end = eye + radius * 1.3f, closest = 1e9f, at = t;
            for (int i = 0; i < 72 && t < end; i++)
            {
                float d = Bar(oa + da * t, db * t, on + dn * t, mid, halfW, halfT, bevel);
                if (d < closest) { closest = d; at = t; }
                if (d < 0.02f) break;
                t += d;
            }
            h.Ring = Clamp01(1f - closest);
            if (h.Ring > 0f)
            {
                float a = oa + da * at, b = db * at, n = on + dn * at;
                float r = (float)Math.Sqrt(a * a + b * b);
                const float E = 0.35f;
                float here = Bar(a, b, n, mid, halfW, halfT, bevel);
                float ra = a / r, rb = b / r;
                float gr = Bar(a + ra * E, b + rb * E, n, mid, halfW, halfT, bevel) - here;
                float gn = Bar(a, b, n + E, mid, halfW, halfT, bevel) - here;
                float gl = Math.Max(1e-5f, (float)Math.Sqrt(gr * gr + gn * gn));
                gr /= gl;
                gn /= gl;
                float na = ra * gr, nb = rb * gr;
                sp.ToSpace(na, nb, gn, out h.Nx, out h.Ny, out h.Nz);
                h.Inward = -gr;
                h.Out = gn;
                h.Angle = Around(b, a);
                h.Across = (r - mid) / halfW;
            }

            // The opening: where the ray crosses the disc, and which circle of the tunnel is seen there.
            float cross = -on / dn;
            float pa = (oa + da * cross) / mid, pb = db * cross / mid;
            float dist = (float)Math.Sqrt(pa * pa + pb * pb);
            h.Hole = Clamp01((1f - dist) * mid * 0.7f + 0.5f);
            if (h.Hole > 0f)
            {
                // The far end lies off to the side the tunnel comes from; circles shrink towards it.
                float shift = -sp.Facing * 0.30f;
                float ax = pa - shift, q = ax * shift, k = 1f - shift * shift;
                float rho = (q + (float)Math.Sqrt(q * q + k * (ax * ax + pb * pb))) / k;
                rho = Math.Max(0.004f, Math.Min(1f, rho));
                h.Turn = Around(pb, pa - shift * (1f - rho));
                h.Depth = -(float)Math.Log(rho);
                h.Size = rho * mid * 0.8f;
                h.Near = rho;
                h.Fog = 0.40f * (float)Math.Exp(-rho * 3.4f);
                h.Core = 1.35f * (float)Math.Exp(-rho * rho * 75f) + 0.42f * (float)Math.Exp(-rho * 7.5f);
                // The ring throws its shadow on the first stretch of the wall, most of it from the upper left.
                float edge = Smooth(0.62f, 0.93f, dist);
                h.Shade = 1f - edge * Clamp01(0.62f - 0.42f * (pa + pb));
                h.Mip = Math.Max(0, Math.Min(Wall.Length - 1, (int)Math.Round(Math.Log(WallW / (TwoPi * h.Size), 2.0))));
            }
            return h;
        }

        private static float Bar(float a, float b, float n, float mid, float halfW, float halfT, float bevel)
        {
            float qx = Math.Abs((float)Math.Sqrt(a * a + b * b) - mid) - halfW + bevel;
            float qy = Math.Abs(n) - halfT + bevel;
            float ox = Math.Max(qx, 0f), oy = Math.Max(qy, 0f);
            return (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0f) - bevel;
        }

        // Paints the portal underneath what is on the canvas. ripple: how strongly the mascot stirs the surface.
        public void DrawUnder(LayeredCanvas canvas, float cx, float cy, float open, float time, float spin, float ripple)
        {
            int left = Math.Max(0, (int)(cx - _w * 0.5f * open)), right = Math.Min(canvas.Width, (int)(cx + _w * 0.5f * open) + 1);
            int top = Math.Max(0, (int)(cy - _h * 0.5f * open)), bottom = Math.Min(canvas.Height, (int)(cy + _h * 0.5f * open) + 1);
            if (left >= right || top >= bottom) return;
            float step = 1f / open;
            // Pixel centres of the canvas fall exactly on cast rays while the portal is fully open.
            float ox = (float)Math.Round(cx), oy = (float)Math.Round(cy);
            FrameWork.Rows(top, bottom, (right - left) * 8, delegate(int from, int to)
            {
                for (int y = from; y < to; y++)
                {
                    int hy = (int)Math.Floor((y - oy) * step + 0.5f) + _h / 2;
                    if (hy < 0 || hy >= _h) continue;
                    int* row = canvas.Row(y);
                    int first = Math.Max(left, (int)((_from[hy] - _w / 2) / step + ox) - 2), last = Math.Min(right, (int)((_to[hy] - _w / 2) / step + ox) + 3);
                    for (int x = first; x < last; x++)
                    {
                        int hx = (int)Math.Floor((x - ox) * step + 0.5f) + _w / 2;
                        if (hx < 0 || hx >= _w) continue;
                        uint above = (uint)row[x];
                        if (above >= 0xFF000000u) continue;
                        uint c = Shade(ref _hits[hy * _w + hx], time, spin, ripple);
                        if (c != 0u) row[x] = (int)LayeredCanvas.Blend(above, c);
                    }
                }
            });
        }

        private uint Shade(ref Hit h, float time, float spin, float ripple)
        {
            if (h.Ring <= 0f && h.Hole <= 0f) return 0u;
            float r = 0f, g = 0f, b = 0f, alpha = 0f;
            if (h.Hole > 0f && h.Ring < 1f)
            {
                ShadeTunnel(ref h, time, spin, ripple, out r, out g, out b);
                alpha = h.Hole;
            }
            if (h.Ring > 0f)
            {
                float mr, mg, mb;
                ShadeRing(ref h, time, spin, out mr, out mg, out mb);
                float under = alpha * (1f - h.Ring), sum = h.Ring + under;
                r = (Limit(mr) * h.Ring + Limit(r) * under) / sum;
                g = (Limit(mg) * h.Ring + Limit(g) * under) / sum;
                b = (Limit(mb) * h.Ring + Limit(b) * under) / sum;
                alpha = sum;
            }
            uint a = (uint)(alpha * 255f + 0.5f);
            return (a << 24) | ((uint)(Limit(r) * alpha) << 16) | ((uint)(Limit(g) * alpha) << 8) | (uint)(Limit(b) * alpha);
        }

        // Carved walls of cloud winding into the depth, hoops of energy running up from it, and the light at its end.
        private void ShadeTunnel(ref Hit h, float time, float spin, float ripple, out float r, out float g, out float b)
        {
            float depth = h.Depth;
            if (ripple > 0.01f) depth += ripple * 0.045f * Wave(h.Near * 30f - time * 10f);

            uint wall = Sample(h.Turn + depth * 0.21f + spin * 0.17f, (depth - spin * 0.50f) * (WallW / TwoPi), h.Mip, 1);
            uint wisp = Sample(h.Turn + depth * 0.33f + spin * 0.30f + 0.37f, (depth - spin * 1.05f) * (WallW / TwoPi), h.Mip + 1, 2);
            float height = (wall >> 16 & 255u) * (1f / 255f);
            float slopeU = ((int)(wall >> 8 & 255u) - 128) * (1f / 128f), slopeV = ((int)(wall & 255u) - 128) * (1f / 128f);

            // The light sits at the far end: slopes facing it are bright, the others fall into shadow.
            float lit = 0.62f - 1.25f * slopeV + 0.55f * slopeU;
            lit = Math.Max(0.10f, Math.Min(1.9f, lit)) * h.Shade;
            int heat = (int)(Clamp01(height * 0.74f + h.Fog) * 255f) * 3;
            r = Ramp[heat] * lit;
            g = Ramp[heat + 1] * lit;
            b = Ramp[heat + 2] * lit;

            float thread = Clamp01(((wisp >> 16 & 255u) - 168f) * (1f / 60f));
            thread *= thread * (0.95f - 0.55f * h.Near) * h.Shade;

            float run = depth * 1.35f + time * 0.42f;
            float off = Math.Abs(run - Floor(run) - 0.5f) * (1f / 1.35f);
            float hoop = Clamp01(0.011f * h.Size + 0.75f - off * h.Size) + 0.30f * Math.Max(0f, 1f - off * 9f);
            hoop *= (0.35f + 0.65f * height) * Clamp01(h.Near * 7f - 0.5f) * h.Shade;

            float glow = thread * 0.85f + hoop * 0.80f;
            r += _light[0] * glow + 70f * hoop + 235f * h.Core;
            g += _light[1] * glow + 30f * hoop + 250f * h.Core;
            b += _light[2] * glow + 40f * hoop + 255f * h.Core;
        }

        private void ShadeRing(ref Hit h, float time, float spin, out float r, out float g, out float b)
        {
            float way = h.Angle * Segments + spin * 1.6f;
            float cell = way - Floor(way);
            float fromEdge = Math.Min(cell, 1f - cell);

            // Joints between the blocks: a dark cut with a bright lip on one side.
            float joint = Clamp01((fromEdge - 0.022f) * 26f);
            float lip = cell < 0.5f ? Clamp01(1f - Math.Abs(fromEdge - 0.075f) * 34f) : 0f;
            Metal(h.Nx, h.Ny, h.Nz, _metal[0], _metal[1], _metal[2], out r, out g, out b);
            // A fine groove on either side of the runes.
            float line = h.Out > 0.8f ? Clamp01(Math.Abs(Math.Abs(h.Across) - 0.62f) * 22f - 0.25f) : 1f;
            float dark = (0.18f + 0.82f * joint) * (0.35f + 0.65f * line);
            r = r * dark + 60f * lip;
            g = g * dark + 60f * lip;
            b = b * dark + 70f * lip;

            // The tunnel lights the inside of the ring.
            float inner = Math.Max(0f, h.Inward) * (0.75f + 0.15f * Wave(time * 7f + h.Angle * TwoPi * 4f)) * (0.4f + 0.6f * joint);
            r += (_light[0] * 0.55f + 60f) * inner;
            g += _light[1] * 0.72f * inner;
            b += _light[2] * 0.95f * inner;

            if (h.Out > 0.8f && Math.Abs(h.Across) < 0.58f)
            {
                float wave = 0.62f + 0.38f * Wave(h.Angle * TwoPi * 3f - time * 4.5f);
                float ink = Rune(way, h.Across / 0.58f);
                float halo = ink * wave;
                r = r * (1f - ink * 0.6f) + (_light[0] * 0.75f + _glow[0] * 0.45f) * halo;
                g = g * (1f - ink * 0.6f) + (_light[1] * 0.75f + _glow[1] * 0.45f) * halo;
                b = b * (1f - ink * 0.6f) + (_light[2] * 0.75f + _glow[2] * 0.45f) * halo;
            }
        }

        // Polished metal: a lamp at the upper left, a bright sky, a dark horizon and the portal's light from below.
        public static void Metal(float nx, float ny, float nz, float baseR, float baseG, float baseB, out float r, out float g, out float b)
        {
            const float Lx = -0.477f, Ly = -0.668f, Lz = 0.572f;
            float rx = 2f * nz * nx, ry = 2f * nz * ny, rz = 2f * nz * nz - 1f;
            float diffuse = Math.Max(0f, nx * Lx + ny * Ly + nz * Lz);
            float mirror = Math.Max(0f, rx * Lx + ry * Ly + rz * Lz);
            float shine = mirror * mirror;
            shine *= shine;
            shine *= shine;
            float wide = shine;
            shine *= shine;
            shine *= shine;
            float sky = Smooth(0.10f, -0.14f, ry) * (0.42f + 0.58f * Clamp01(-ry));
            float ground = Math.Max(0f, ry);
            float k = 0.16f + 0.52f * diffuse + 0.70f * sky;
            r = baseR * k + 215f * shine + 48f * wide + 34f * ground;
            g = baseG * k + 210f * shine + 46f * wide + 66f * ground;
            b = baseB * k + 205f * shine + 52f * wide + 108f * ground;
        }

        // ------------------------------------------------ textures

        private const int WallW = 1024, WallH = 512, RuneCell = 48;
        // Smaller and smaller copies of the tunnel wall, so the far end stays calm instead of flickering.
        private static readonly int[][] Wall = PaintWall();
        private static readonly byte[] Runes = PaintRunes();
        private static readonly float[] Ramp = PaintRamp();

        // Height in red, slopes in green and blue; repeats seamlessly in both directions.
        private static int[][] PaintWall()
        {
            float[] height = new float[WallW * WallH];
            Parallel.For(0, WallH, delegate(int y)
            {
                for (int x = 0; x < WallW; x++)
                {
                    float u = x / (float)WallW * 8f, v = y / (float)WallH * 4f;
                    float warp = Tiled(u, v, 8, 4, 3, 91) - 0.5f, warp2 = Tiled(u, v, 8, 4, 3, 37) - 0.5f;
                    float billow = 0f, amp = 0.5f, fu = u + warp * 1.5f, fv = v + warp2 * 1.5f;
                    int pu = 8, pv = 4;
                    for (int o = 0; o < 6; o++)
                    {
                        float n = Math.Abs(Noise(fu, fv, pu, pv, 11 + o) * 2f - 1f);
                        billow += (1f - n) * (1f - n) * amp;       // sharp crests, soft valleys
                        fu *= 2f;
                        fv *= 2f;
                        pu *= 2;
                        pv *= 2;
                        amp *= 0.52f;
                    }
                    height[y * WallW + x] = Clamp01((billow - 0.16f) * 1.55f);
                }
            });

            int[] full = new int[WallW * WallH];
            for (int y = 0; y < WallH; y++)
            {
                for (int x = 0; x < WallW; x++)
                {
                    float du = height[y * WallW + (x + 1) % WallW] - height[y * WallW + (x + WallW - 1) % WallW];
                    float dv = height[(y + 1) % WallH * WallW + x] - height[(y + WallH - 1) % WallH * WallW + x];
                    full[y * WallW + x] = ((int)(height[y * WallW + x] * 255f) << 16) | (Slope(du) << 8) | Slope(dv);
                }
            }

            List<int[]> levels = new List<int[]>();
            levels.Add(full);
            int w = WallW, h = WallH;
            while (h > 4)
            {
                int[] big = levels[levels.Count - 1];
                int[] small = new int[w / 2 * (h / 2)];
                for (int y = 0; y < h / 2; y++)
                {
                    for (int x = 0; x < w / 2; x++)
                    {
                        int i = y * 2 * w + x * 2, sum = 0;
                        for (int shift = 0; shift <= 16; shift += 8)
                            sum |= (((big[i] >> shift & 255) + (big[i + 1] >> shift & 255) + (big[i + w] >> shift & 255) + (big[i + w + 1] >> shift & 255) + 2) >> 2) << shift;
                        small[y * (w / 2) + x] = sum;
                    }
                }
                levels.Add(small);
                w /= 2;
                h /= 2;
            }
            return levels.ToArray();
        }

        private static int Slope(float d)
        {
            return Math.Max(0, Math.Min(255, (int)Math.Round(128f + d * 620f)));
        }

        // turn: way around (1 = once), across: position along the depth in full-size texels, times: repeats.
        private static uint Sample(float turn, float along, int mip, int times)
        {
            if (mip >= Wall.Length) mip = Wall.Length - 1;
            int w = WallW >> mip, h = WallH >> mip;
            float u = turn * times * w - 0.5f, v = along * times / (1 << mip) - 0.5f;
            int iu = Floor(u), iv = Floor(v);
            uint fu = (uint)((u - iu) * 256f), fv = (uint)((v - iv) * 256f);
            int x0 = iu & (w - 1), x1 = (iu + 1) & (w - 1), y0 = (iv & (h - 1)) * w, y1 = ((iv + 1) & (h - 1)) * w;
            int[] tex = Wall[mip];
            return Lerp(Lerp((uint)tex[y0 + x0], (uint)tex[y0 + x1], fu), Lerp((uint)tex[y1 + x0], (uint)tex[y1 + x1], fu), fv);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint Lerp(uint a, uint b, uint f)
        {
            uint rb = (((a & 0x00FF00FFu) * (256u - f) + (b & 0x00FF00FFu) * f) >> 8) & 0x00FF00FFu;
            uint g = (((a & 0x0000FF00u) * (256u - f) + (b & 0x0000FF00u) * f) >> 8) & 0x0000FF00u;
            return rb | g;
        }

        // Invented angular signs, one per block of the ring.
        private static byte[] PaintRunes()
        {
            int width = RuneCell * Segments;
            byte[] ink = new byte[width * RuneCell];
            Random rng = new Random(20261);
            using (Bitmap bmp = new Bitmap(width, RuneCell, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (Pen halo = new Pen(Color.FromArgb(70, 255, 255, 255), 9f))
                using (Pen pen = new Pen(Color.White, 3.6f))
                {
                    g.Clear(Color.Black);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    halo.LineJoin = pen.LineJoin = LineJoin.Miter;
                    for (int s = 0; s < Segments; s++)
                    {
                        float x = s * RuneCell;
                        using (GraphicsPath sign = new GraphicsPath())
                        {
                            float stem = x + 18f + rng.Next(3) * 6f;
                            sign.AddLine(stem, 6f, stem, 42f);
                            for (int k = 0; k < 3; k++)
                            {
                                sign.StartFigure();
                                float y0 = 8f + rng.Next(5) * 8f, y1 = 8f + rng.Next(5) * 8f;
                                float side = rng.Next(2) == 0 ? x + 9f : x + 39f;
                                sign.AddLine(stem, y0, side, y1);
                                if (rng.Next(2) == 0) sign.AddLine(side, y1, side, Math.Min(42f, y1 + 10f));
                            }
                            g.DrawPath(halo, sign);
                            g.DrawPath(pen, sign);
                        }
                    }
                }
                for (int y = 0; y < RuneCell; y++)
                    for (int x = 0; x < width; x++) ink[y * width + x] = bmp.GetPixel(x, y).R;
            }
            return ink;
        }

        private static float Rune(float way, float across)
        {
            int width = RuneCell * Segments;
            float u = way * RuneCell - 0.5f, v = (across * 0.5f + 0.5f) * RuneCell - 0.5f;
            int iu = Floor(u), iv = Floor(v);
            if (iv < 0 || iv >= RuneCell - 1) return 0f;
            float fu = u - iu, fv = v - iv;
            int x0 = ((iu % width) + width) % width, x1 = (x0 + 1) % width;
            float top = Runes[iv * width + x0] * (1f - fu) + Runes[iv * width + x1] * fu;
            float low = Runes[(iv + 1) * width + x0] * (1f - fu) + Runes[(iv + 1) * width + x1] * fu;
            return (top * (1f - fv) + low * fv) * (1f / 255f);
        }

        // Night blue, violet, orchid, ice and white.
        private static float[] PaintRamp()
        {
            float[] at = { 0f, 0.22f, 0.46f, 0.68f, 0.86f, 1f };
            float[][] col =
            {
                new float[] { 10f, 4f, 34f }, new float[] { 46f, 16f, 120f }, new float[] { 116f, 46f, 232f },
                new float[] { 186f, 104f, 255f }, new float[] { 120f, 216f, 255f }, new float[] { 238f, 250f, 255f }
            };
            float[] ramp = new float[256 * 3];
            for (int i = 0; i < 256; i++)
            {
                float t = i / 255f;
                int k = 0;
                while (k < at.Length - 2 && t > at[k + 1]) k++;
                float f = Clamp01((t - at[k]) / (at[k + 1] - at[k]));
                for (int c = 0; c < 3; c++) ramp[i * 3 + c] = col[k][c] + (col[k + 1][c] - col[k][c]) * f;
            }
            return ramp;
        }

        private static float Tiled(float x, float y, int px, int py, int octaves, int seed)
        {
            float sum = 0f, amp = 0.53f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Noise(x, y, px, py, seed + o) * amp;
                x *= 2f;
                y *= 2f;
                px *= 2;
                py *= 2;
                amp *= 0.5f;
            }
            return sum;
        }

        // Smooth noise that repeats every px by py cells.
        private static float Noise(float x, float y, int px, int py, int seed)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
            fy = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            int x0 = ((ix % px) + px) % px, x1 = (x0 + 1) % px, y0 = ((iy % py) + py) % py, y1 = (y0 + 1) % py;
            float top = Hash(x0, y0, seed) + (Hash(x1, y0, seed) - Hash(x0, y0, seed)) * fx;
            float low = Hash(x0, y1, seed) + (Hash(x1, y1, seed) - Hash(x0, y1, seed)) * fx;
            return top + (low - top) * fy;
        }

        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        private static float Around(float y, float x)
        {
            float a = (float)Math.Atan2(y, x) / TwoPi;
            return a < 0f ? a + 1f : a;
        }

        private static float Smooth(float from, float to, float v)
        {
            float t = Clamp01((v - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        // Rounds down; much quicker than Math.Floor and exact for the range used here.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Floor(float v)
        {
            int i = (int)v;
            return v < i ? i - 1 : i;
        }

        // Sine from a table: this runs for every pixel of every frame.
        private static readonly float[] Waves = PaintWaves();

        private static float[] PaintWaves()
        {
            float[] w = new float[1024];
            for (int i = 0; i < w.Length; i++) w[i] = (float)Math.Sin(i * Math.PI * 2.0 / w.Length);
            return w;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Wave(float a)
        {
            return Waves[Floor(a * (1024f / TwoPi)) & 1023];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Limit(float v) { return v < 0f ? 0f : (v > 255f ? 255f : v); }
    }
}
