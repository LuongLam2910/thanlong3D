using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopDragon3D
{
    // How a skin catches the light and what moves on it. Codes 0..8 match the dragon palettes, 9 is only worn by the phoenix.
    internal sealed class SkinStyle
    {
        public enum Motion { None, Embers, Gleam, Jade, Galaxy, Frost, Lava, Rainbow }

        public const int Count = 10;

        public Motion Moving;
        public Color Shine = Color.FromArgb(255, 236, 205);     // highlights on scales and feathers
        public float Gloss = 0.42f;
        public Color Trail = Color.FromArgb(255, 200, 110);     // motes left behind in flight
        public Color TrailHot = Color.FromArgb(255, 245, 200);

        private static readonly SkinStyle[] Styles = Build();

        public static SkinStyle Get(int code)
        {
            return Styles[Math.Max(0, Math.Min(Count - 1, code))];
        }

        public static SkinStyle Make(Motion m, float gloss, int shine, int trail, int hot)
        {
            SkinStyle s = new SkinStyle();
            s.Moving = m;
            s.Gloss = gloss;
            s.Shine = Color.FromArgb(shine >> 16 & 255, shine >> 8 & 255, shine & 255);
            s.Trail = Color.FromArgb(trail >> 16 & 255, trail >> 8 & 255, trail & 255);
            s.TrailHot = Color.FromArgb(hot >> 16 & 255, hot >> 8 & 255, hot & 255);
            return s;
        }

        private static SkinStyle[] Build()
        {
            SkinStyle natural = new SkinStyle();
            return new SkinStyle[]
            {
                natural,
                Make(Motion.Embers, 0.50f, 0xFFD0A8, 0xFF6A20, 0xFFE6A0),
                Make(Motion.Gleam, 0.85f, 0xFFF4C0, 0xFFC840, 0xFFF8D0),
                Make(Motion.Jade, 0.62f, 0xDCFFF0, 0x38E8A8, 0xE4FFF0),
                Make(Motion.Galaxy, 0.55f, 0xE8D0FF, 0xA868FF, 0xD8F0FF),
                natural,
                Make(Motion.Frost, 0.80f, 0xF0FCFF, 0x70D8FF, 0xFFFFFF),
                Make(Motion.Lava, 0.60f, 0xFFD890, 0xFF9820, 0xFFF0B0),
                Make(Motion.Rainbow, 0.60f, 0xFFFFFF, 0xFF80D8, 0xFFFFFF),
                Make(Motion.Gleam, 0.50f, 0xFFFFFF, 0xDCE6FF, 0xFFF4D8)
            };
        }

        // Colour ramps (dark to light) for the main plumage and for the light and golden parts.
        private static readonly int[][] Main = new int[][]
        {
            null,
            new int[] { 0x240106, 0x8C0614, 0xE01C26, 0xFF6E54, 0xFFD0B4 },
            new int[] { 0x3E1602, 0xA05C06, 0xECAC1C, 0xFFDC70, 0xFFF8D8 },
            new int[] { 0x01241E, 0x056A56, 0x18BE90, 0x7CF0CC, 0xE4FFF4 },
            new int[] { 0x10033A, 0x4414A0, 0x8E44F0, 0xCBA0FF, 0xF6E8FF },
            null,
            new int[] { 0x042456, 0x1470C4, 0x50C0FA, 0xB8ECFF, 0xF8FEFF },
            new int[] { 0x040306, 0x15131A, 0x34303C, 0x6E6876, 0xC8C0C8 },
            new int[] { 0x2A0638, 0x9A2A96, 0xF070C0, 0xFFBCE0, 0xFFF2FA },
            new int[] { 0x1E2436, 0x66749A, 0xB4C2DC, 0xE6EDFA, 0xFFFFFF }
        };
        private static readonly int[][] Light = new int[][]
        {
            null,
            new int[] { 0x3A0A04, 0xB8400E, 0xFF9A34, 0xFFD890, 0xFFF6E0 },
            new int[] { 0x5A2E04, 0xD09018, 0xFFE07A, 0xFFF4C8, 0xFFFFF6 },
            new int[] { 0x143A1E, 0x5AA04A, 0xC8E890, 0xECFFD8, 0xFCFFF6 },
            new int[] { 0x40200A, 0xC08428, 0xFFD070, 0xFFECB8, 0xFFFBF0 },
            null,
            new int[] { 0x164870, 0x62B4E0, 0xC2F0FF, 0xEEFCFF, 0xFFFFFF },
            new int[] { 0x301204, 0xA8580C, 0xF4AA2C, 0xFFDC84, 0xFFF6DA },
            new int[] { 0x16486A, 0x3CB4D0, 0xA0F0D8, 0xF8F8B8, 0xFFFFF4 },
            new int[] { 0x4A3A22, 0xB49A66, 0xEAD9AC, 0xFBF3DA, 0xFFFFFF }
        };

        // The same picture in the colours of a skin. Works on the red and golden artwork of both mascots.
        public static Bitmap Recolour(Bitmap art, int code)
        {
            if (code < 0 || code >= Count || Main[code] == null) return new Bitmap(art);
            int[] main = Main[code], light = Light[code];
            return Repaint(art, delegate(int c)
            {
                float r = (c >> 16 & 255) / 255f, g = (c >> 8 & 255) / 255f, b = (c & 255) / 255f;
                float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), span = max - min;
                float hue = span < 0.004f ? 40f : (max == r ? 60f * (g - b) / span : (max == g ? 60f * (2f + (b - r) / span) : 60f * (4f + (r - g) / span)));
                if (hue > 300f) hue -= 360f;
                float sat = max <= 0f ? 0f : span / max;
                if (hue > 85f && hue < 260f && sat > 0.22f) return c;       // jewels keep their colour
                // Red plumage follows one ramp, gold and cream the other, with a soft change between them.
                float gold = Step(14f, 34f, hue);
                gold = Math.Max(gold, Step(0.62f, 0.34f, sat) * Step(0.30f, 0.62f, max));
                float lum = 0.30f * r + 0.52f * g + 0.18f * b;
                float vm = Math.Min(1f, 0.25f * max + 0.75f * lum), vl = 0.94f * (float)Math.Pow(lum, 1.35);
                vm = Step(0f, 1f, vm) * 0.5f + vm * 0.5f;       // a little more contrast than the original
                int a = Pick(main, vm), e = Pick(light, vl), q = 0;
                for (int s = 16; s >= 0; s -= 8) q |= (int)((a >> s & 255) * (1f - gold) + (e >> s & 255) * gold) << s;
                return (c & unchecked((int)0xFF000000)) | q;
            });
        }

        // A copy of a picture with every pixel that is not empty painted over. colour: from the old ARGB value to the new one.
        public static Bitmap Repaint(Bitmap art, Func<int, int> colour)
        {
            int w = art.Width, h = art.Height;
            int[] px = new int[w * h];
            using (Bitmap copy = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(copy))
                {
                    g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    g.DrawImage(art, new Rectangle(0, 0, w, h), 0, 0, w, h, GraphicsUnit.Pixel);
                }
                BitmapData d = copy.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                copy.UnlockBits(d);
            }
            FrameWork.Rows(0, h, w * 8, delegate(int from, int to)
            {
                for (int i = from * w; i < to * w; i++)
                    if ((uint)px[i] >> 24 != 0u) px[i] = colour(px[i]);
            });
            Bitmap done = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            BitmapData o = done.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(px, 0, o.Scan0, px.Length);
            done.UnlockBits(o);
            return done;
        }

        public static float Step(float a, float b, float v)
        {
            v = Math.Max(0f, Math.Min(1f, (v - a) / (b - a)));
            return v * v * (3f - 2f * v);
        }

        public static int Pick(int[] stops, float v)
        {
            v = Math.Max(0f, Math.Min(0.9999f, v)) * (stops.Length - 1);
            int i = (int)v, c = 0;
            v -= i;
            for (int s = 16; s >= 0; s -= 8) c |= (int)((stops[i] >> s & 255) * (1f - v) + (stops[i + 1] >> s & 255) * v) << s;
            return c;
        }
    }

    // =========================================================================
    // ONE BODY PART AT ITS SIZE ON SCREEN, WITH A RELIEF READ FROM ITS SCALES OR FEATHERS.
    // Every frame it is lit again for the way it is turned, and the skin's own motion runs over it.
    // =========================================================================
    internal sealed class SkinSurface
    {
        public readonly PremulTextureBuffer Lit;
        private readonly int _w, _h;
        private readonly int[] _base;
        private readonly sbyte[] _nx, _ny;
        private readonly byte[] _deep;      // how dark and recessed a spot is: where glows live
        private readonly float[] _lx, _ly;  // light in picture coordinates, per column
        private double _litAt = -1.0;
        private float _litDim;
        private SkinStyle _litStyle;

        private static readonly byte[] Gloss = BuildGloss();

        public SkinSurface(Bitmap sized)
        {
            PremulTextureBuffer t = new PremulTextureBuffer(sized);
            _w = t.Width;
            _h = t.Height;
            _base = t.Pixels;
            Lit = new PremulTextureBuffer(new int[_w * _h], _w, _h).FindGaps(_base, 0x02000000u);
            _nx = new sbyte[_w * _h];
            _ny = new sbyte[_w * _h];
            _deep = new byte[_w * _h];
            _lx = new float[_w];
            _ly = new float[_w];
            ReadRelief();
        }

        private void ReadRelief()
        {
            int n = _w * _h;
            float[] lum = new float[n], cover = new float[n];
            for (int i = 0; i < n; i++)
            {
                uint c = (uint)_base[i];
                float a = (c >> 24) / 255f;
                cover[i] = a;
                lum[i] = a < 0.02f ? 0f : ((c >> 16 & 255u) * 0.35f + (c >> 8 & 255u) * 0.50f + (c & 255u) * 0.15f) / 255f;
            }
            float[] near = Blur(lum, 1), wide = Blur(lum, Math.Max(2, _h / 14)), dome = Blur(Blur(cover, Math.Max(2, _h / 9)), Math.Max(2, _h / 9));
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                {
                    int i = y * _w + x;
                    if (cover[i] < 0.02f) continue;
                    int l = y * _w + Math.Max(0, x - 1), r = y * _w + Math.Min(_w - 1, x + 1), u = Math.Max(0, y - 1) * _w + x, d = Math.Min(_h - 1, y + 1) * _w + x;
                    // Fine relief from the drawing, roundness from the outline.
                    float round = _h / 9f;
                    float gx = (near[r] - near[l]) * 2.6f + (dome[r] - dome[l]) * round * 0.75f, gy = (near[d] - near[u]) * 2.6f + (dome[d] - dome[u]) * round * 0.75f;
                    float len = (float)Math.Sqrt(1f + gx * gx + gy * gy);
                    _nx[i] = (sbyte)(-gx / len * 126f);
                    _ny[i] = (sbyte)(-gy / len * 126f);
                    float deep = Math.Max(0f, Math.Min(1f, (wide[i] - lum[i]) * 3.2f + 0.36f - lum[i] * 0.62f));
                    _deep[i] = (byte)(255f * deep * cover[i]);
                }
        }

        private float[] Blur(float[] v, int r)
        {
            float[] a = new float[v.Length], b = new float[v.Length];
            for (int y = 0; y < _h; y++)
            {
                float sum = 0f;
                for (int x = -r; x < _w; x++)
                {
                    if (x + r < _w) sum += v[y * _w + x + r];
                    if (x - r - 1 >= 0) sum -= v[y * _w + x - r - 1];
                    if (x >= 0) a[y * _w + x] = sum / (2 * r + 1);
                }
            }
            for (int x = 0; x < _w; x++)
            {
                float sum = 0f;
                for (int y = -r; y < _h; y++)
                {
                    if (y + r < _h) sum += a[(y + r) * _w + x];
                    if (y - r - 1 >= 0) sum -= a[(y - r - 1) * _w + x];
                    if (y >= 0) b[y * _w + x] = sum / (2 * r + 1);
                }
            }
            return b;
        }

        private static byte[] BuildGloss()
        {
            byte[] t = new byte[256];
            for (int i = 0; i < 256; i++) t[i] = (byte)(255.0 * (0.80 * Math.Pow(i / 255.0, 26.0) + 0.20 * Math.Pow(i / 255.0, 7.0)));
            return t;
        }

        // Light from above left in front of the screen. Aim takes the directions of the picture's X and Y axis on screen.
        private const float Lx = -0.42f, Ly = -0.66f, Lz = 0.62f;

        public void Aim(float xx, float xy, float yx, float yy)
        {
            for (int i = 0; i < _w; i++) AimColumn(i, xx, xy, yx, yy);
        }

        // For the body, which bends: the same for one column.
        public void AimColumn(int column, float xx, float xy, float yx, float yy)
        {
            _lx[column] = Lx * xx + Ly * xy;
            _ly[column] = Lx * yx + Ly * yy;
        }

        public int Columns { get { return _w; } }

        // dim: 1 normal, less for limbs on the far side. density: pattern texels per pixel. offset keeps parts from repeating each other.
        public PremulTextureBuffer Light(LayeredCanvas canvas, SkinStyle style, double time, float dim, float density, int offset)
        {
            // Every picture is lit again 30 to 40 times a second. That is enough for light that glides over it, while the
            // picture itself moves with every frame.
            if (time >= _litAt && time - _litAt < 0.025 && _litStyle == style && Math.Abs(_litDim - dim) < 0.06f) return Lit;
            // Neighbours take turns, so that the work spreads evenly over the frames.
            _litAt = _litStyle == null && (offset & 1) != 0 ? time - 0.016 : time;
            _litStyle = style;
            _litDim = dim;
            canvas.Before(delegate { LightRows(style, time, dim, density, offset, 0, _h); }, _w * _h * 8);
            return Lit;
        }

        // The part facing right and upright, lit for one moment, as a picture of its own.
        public Bitmap Snapshot(SkinStyle style, double time, float density)
        {
            Aim(1f, 0f, 0f, 1f);
            LightRows(style, time, 1f, density, 0, 0, _h);
            Bitmap b = new Bitmap(_w, _h, PixelFormat.Format32bppPArgb);
            BitmapData d = b.LockBits(new Rectangle(0, 0, _w, _h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            Marshal.Copy(Lit.Pixels, 0, d.Scan0, Lit.Pixels.Length);
            b.UnlockBits(d);
            return b;
        }

        private unsafe void LightRows(SkinStyle style, double time, float dim, float density, int offset, int from, int to)
        {
            int glossR = (int)(style.Shine.R * style.Gloss * dim), glossG = (int)(style.Shine.G * style.Gloss * dim), glossB = (int)(style.Shine.B * style.Gloss * dim);
            SkinStyle.Motion motion = style.Moving;
            int step = Math.Max(1, (int)(density * 256f));
            int t1 = (int)(time * 26.0 * density), t2 = (int)(time * 15.0 * density);
            int beat = (int)(time * 90.0);
            // Now and then a band of light runs from head to tail.
            float every = motion == SkinStyle.Motion.Gleam ? 2.6f : 5.2f;
            float band = _w * (1.25f - 1.5f * (float)(time / every - Math.Floor(time / every)) * (motion == SkinStyle.Motion.Gleam ? 1.0f : 1.7f));
            float bandWide = Math.Max(5f, 16f / density);
            fixed (int* source = _base, target = Lit.Pixels)
            fixed (sbyte* nx = _nx, ny = _ny)
            fixed (byte* deep = _deep, gloss = Gloss, cloud = SkinNoise.Cloud, veins = SkinNoise.Veins, speck = SkinNoise.Speck)
            fixed (float* lx = _lx, ly = _ly)
            {
                for (int y = from; y < to; y++)
                {
                    int* s = source + y * _w, d = target + y * _w;
                    int row = y * _w, ty = (y * step >> 8) + offset * 37;
                    for (int x = 0; x < _w; x++)
                    {
                        uint c = (uint)s[x];
                        int a = (int)(c >> 24);
                        if (a < 2) { d[x] = 0; continue; }
                        float px = nx[row + x] * (1f / 127f), py = ny[row + x] * (1f / 127f);
                        float side = px * lx[x] + py * ly[x];
                        float up = 1f - 0.5f * (px * px + py * py);
                        int lit = (int)((0.90f + 0.52f * side + 0.10f * up) * dim * 256f);
                        if (lit < 60) lit = 60;
                        int r = (int)(c >> 16 & 255u) * lit >> 8, g = (int)(c >> 8 & 255u) * lit >> 8, b = (int)(c & 255u) * lit >> 8;

                        // Half way between lamp and eye.
                        float h = side * 0.60f + up * 0.90f;
                        int shine = gloss[h <= 0f ? 0 : (h >= 1f ? 255 : (int)(h * 255f))];
                        float off = Math.Abs(x + y * 0.5f - band);
                        if (off < bandWide) shine += (int)((1f - off / bandWide) * (motion == SkinStyle.Motion.Gleam ? 190f : 90f) * (0.4f + up * 0.6f));
                        // Bright scales mirror more than the creases between them.
                        shine = shine * (96 + (r + g + b) / 5) >> 8;
                        shine = shine * a >> 8;
                        r += glossR * shine >> 8;
                        g += glossG * shine >> 8;
                        b += glossB * shine >> 8;

                        int k = deep[row + x], tx = (x * step >> 8) + offset * 91;
                        switch (motion)
                        {
                            case SkinStyle.Motion.Embers:
                            {
                                // Heat breathing in the creases, moving from head to tail.
                                int n = cloud[(ty & 255) << 8 | (tx * 2 + t1 * 3 & 255)];
                                int e = Math.Max(0, n - 96) * k >> 7;
                                r += e * 235 >> 7; g += e * 82 >> 7; b += e * 10 >> 7;
                                break;
                            }
                            case SkinStyle.Motion.Gleam:
                            {
                                int p = speck[(ty * 2 & 255) << 8 | (tx * 2 & 255)];
                                if (p > 0) { int e = Twinkle(p, beat) * a >> 8; r += e; g += e * 15 >> 4; b += e * 11 >> 4; }
                                break;
                            }
                            case SkinStyle.Motion.Jade:
                            {
                                // Light drifting inside the stone.
                                int n = cloud[(ty * 2 + t2 & 255) << 8 | (tx + t1 & 255)], v = veins[(ty * 2 - t2 & 255) << 8 | (tx * 2 + t2 & 255)];
                                int e = (Math.Max(0, n - 118) * 2 + Math.Max(0, v - 205) * 3) * a >> 8;
                                r += e * 18 >> 7; g += e * 84 >> 7; b += e * 60 >> 7;
                                break;
                            }
                            case SkinStyle.Motion.Galaxy:
                            {
                                int n = cloud[(ty + t2 & 255) << 8 | (tx + t1 & 255)], m = cloud[(ty * 2 + 90 & 255) << 8 | (tx * 2 - t2 & 255)];
                                int e = Math.Max(0, n - 90) * k >> 7;
                                r += (e * (40 + (m >> 1)) >> 7); g += e * 34 >> 7; b += e * (210 - (m >> 2)) >> 7;
                                int p = speck[(ty * 2 & 255) << 8 | (tx * 2 + (t1 >> 2) & 255)];
                                if (p > 0) { e = Twinkle(p, beat) * a >> 8; r += e; g += e; b += e; }
                                break;
                            }
                            case SkinStyle.Motion.Frost:
                            {
                                // Rime on everything that faces away, crystals that flash.
                                int e = (int)((px * px + py * py) * 190f) * a >> 8;
                                r += e * 60 >> 7; g += e * 110 >> 7; b += e * 140 >> 7;
                                int v = veins[(ty * 3 & 255) << 8 | (tx * 3 & 255)];
                                e = Math.Max(0, v - 200) * a >> 7;
                                r += e >> 1; g += e; b += e;
                                int p = speck[(ty * 2 & 255) << 8 | (tx * 2 & 255)];
                                if (p > 0) { e = Twinkle(p, beat) * a >> 8; r += e; g += e; b += e; }
                                break;
                            }
                            case SkinStyle.Motion.Lava:
                            {
                                // Molten cracks: thin ridges of noise that swell and fade.
                                int v = veins[(ty * 2 & 255) << 8 | (tx * 2 & 255)], n = cloud[(ty + t2 & 255) << 8 | (tx + t1 & 255)];
                                int e = Math.Max(0, v - 178) * Math.Max(40, n * 2 - 130) >> 6;
                                e = (e * a >> 8) + ((k * Math.Max(0, n - 120)) >> 8);
                                r += e; g += e * 118 >> 8; b += e * 18 >> 8;
                                break;
                            }
                            case SkinStyle.Motion.Rainbow:
                            {
                                int n = cloud[(ty & 255) << 8 | (tx & 255)];
                                int hue = tx * 3 + ty + (n >> 1) + t1 * 5;
                                int m = (r * 77 + g * 150 + b * 29) >> 8;
                                r = (r * 118 + Wave(hue) * (m + 24) * 138 / 190) >> 8;
                                g = (g * 118 + Wave(hue + 171) * (m + 24) * 138 / 190) >> 8;
                                b = (b * 118 + Wave(hue + 341) * (m + 24) * 138 / 190) >> 8;
                                break;
                            }
                        }
                        if (r > a) r = a;
                        if (g > a) g = a;
                        if (b > a) b = a;
                        d[x] = a << 24 | r << 16 | g << 8 | b;
                    }
                }
            }
        }

        // One sparkle: dark most of the time, a short flash once per round of its own.
        private static int Twinkle(int phase, int beat)
        {
            int t = (beat + phase * 7) & 511;
            return t < 48 ? t * 5 : (t < 96 ? (96 - t) * 5 : 0);
        }

        // 0..255 triangle wave with a flat top, period 512.
        private static int Wave(int v)
        {
            v &= 511;
            v = v < 256 ? v : 511 - v;
            v = v * 2 - 128;
            return v < 0 ? 0 : (v > 255 ? 255 : v);
        }
    }
}
