using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

namespace DesktopDragon3D
{
    // =========================================================================
    // THE NEST: a cloud that slowly turns around itself, with a golden ring floating around its waist, mist pouring over
    // its edge and light rising out of it. Its top is a round seat seen a little from above, so any mascot can lie, stand
    // or walk on it. Lengths are in units of the nest at scale 1; "seat" is the middle of its top.
    // =========================================================================
    internal sealed class NestCloud : IDisposable
    {
        public const float Tilt = 0.25f;            // how far something nearer to the viewer lies lower on screen
        public const float SeatRadius = 92f;        // half the width of the seat
        public const float SeatBelowPerch = 22f;    // the middle of the seat lies this much below the point mascots rest on

        private const float RingRadius = 115f, RingDrop = 22f;

        private double _time;
        private float _spin;            // how far the cloud has turned
        private float _beat;            // 0..1: a key or click just now
        private Color _accent = Color.FromArgb(255, 214, 110);

        private readonly CloudBank _far = new CloudBank(), _body = new CloudBank(), _veil = new CloudBank(), _fall = new CloudBank(), _over = new CloudBank(), _step = new CloudBank();
        private readonly LightBatch _lights = new LightBatch(), _seatShade = new LightBatch();
        private readonly CloudBank _low = new CloudBank();
        private readonly GearBatch _ringFar = new GearBatch(), _ringNear = new GearBatch(), _floor = new GearBatch();
        private static GearMesh _ring, _seal, _plainRing, _plainSeal;     // the plain ones have fewer and thicker parts, for a small nest

        public void Step(float dt, float beat, Color accent)
        {
            _time += dt;
            _beat = beat;
            _spin += dt * (0.16f + 0.35f * beat);
            _accent = accent;
        }

        private static float Hash(int i, int salt)
        {
            uint h = (uint)(i * 374761393 + salt * 668265263);
            h = (h ^ h >> 13) * 1274126177u;
            return ((h ^ h >> 16) & 0xFFFFu) / 65536f;
        }

        private static float Sin(double a) { return (float)Math.Sin(a); }
        private static float Cos(double a) { return (float)Math.Cos(a); }

        private static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // Pearlescent Tường Vân: warm ivory crests, soft silk midtones and twilight-lavender crevices tinted by the mascot's aura.
        private void Dye(CloudBank bank, float deep)
        {
            Color shade = Mix(Color.FromArgb(124, 114, 168), _accent, 0.22f);
            bank.Shade = Mix(shade, Color.FromArgb(92, 86, 142), deep);
            bank.Body = Mix(Mix(Color.FromArgb(222, 215, 232), _accent, 0.14f), shade, deep * 0.75f);
            bank.Light = Mix(Color.FromArgb(255, 253, 246), bank.Body, deep * 0.50f);
            bank.Glow = Mix(_accent, Color.FromArgb(255, 206, 128), 0.52f);
        }

        // A lobe on a circle around the axis of the cloud: a = where on it (a quarter turn = nearest to the viewer).
        private static void Around(CloudBank bank, float x, float y, float k, float a, float radius, float down, float r, float alpha, float firm, int seed)
        {
            float z = Sin(a) * radius, grow = 1f + z * 0.0012f;
            bank.Add(x + Cos(a) * radius * grow * k, y + (down + z * Tilt) * k, z * 0.55f * k, r * grow * k, alpha, firm, seed);
        }

        // Everything that lies below and behind the mascot. x, y: the middle of the seat on the surface, k: pixels per unit.
        // plain: leaves out ornaments that would be thinner than a pixel. fineGold: draws the gold twice as large and lays it down at half the size.
        public void Paint(LayeredCanvas canvas, float x, float y, float k, bool awake, bool coarse, bool plain, bool fineGold)
        {
            double t = _time;
            _fineGold = fineGold;
            float breath = 1f + 0.018f * Sin(t * 1.1) + 0.05f * _beat;
            _lights.Begin();

            // Light behind it.
            _lights.Add(LightBatch.Disc, x, y + 26f * k, 400f * k, 270f * k, 0f, _accent, 0.72f + 0.25f * _beat + (awake ? 0.06f : 0f));
            _lights.Add(LightBatch.Rays, x, y + 4f * k, 330f * k, 240f * k, (float)(t * 0.05), Mix(_accent, Color.White, 0.35f), 0.50f + 0.25f * _beat);
            _lights.Draw(canvas);

            _far.Begin();
            Dye(_far, 0.30f);
            Wisps(_far, x, y, k, false);
            _far.Lay(canvas, y + 14f * k, 44f * k, coarse);
            DrawRing(canvas, _ringFar, plain, x, y + (RingDrop + 1.6f * Sin(t * 0.9)) * k, k, -_spin * 0.9f, 0.035f * Sin(t * 0.6), -1);

            // The far edge of the seat, a little darker.
            _far.Begin();
            Dye(_far, 0.30f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 0.5236f + _spin * 0.7f, z = Sin(a);
                if (z > 0.25f) continue;
                Around(_far, x, y, k, a, 98f, 4f + 2f * Sin(t * 1.3 + i * 1.9), (19f + 8f * Hash(i, 1)) * breath, Math.Min(1f, (0.25f - z) * 4f), 1.9f, 100 + i);
            }
            _far.Lay(canvas, y + 6f * k, 44f * k, coarse);

            // The underside glows in the mascot's colour, as if a sun were rising below it.
            _low.Begin();
            Dye(_low, 0.10f);
            _low.Body = Mix(_low.Body, Mix(_accent, Color.FromArgb(255, 170, 150), 0.45f), 0.38f);
            _low.Shade = Mix(_low.Shade, Color.FromArgb(196, 92, 116), 0.42f);
            for (int i = 0; i < 9; i++) Around(_low, x, y, k, i * 0.698f + _spin * 0.6f, 52f + 9f * Hash(i, 10), 54f + 3f * Sin(t * 0.7 + i), 17f + 7f * Hash(i, 11), 1f, 2.0f, 60 + i);
            for (int i = 0; i < 5; i++) Around(_low, x, y, k, i * 1.257f - _spin, 19f, 68f + 3f * Sin(t * 0.9 + i * 1.7), 10f + 4f * Hash(i, 12), 0.95f, 1.6f, 70 + i);
            _low.Lay(canvas, y + 52f * k, 34f * k, coarse);

            // The cloud itself in sculpted tiers of billows that get narrower towards the bottom and turn against each other.
            _body.Begin();
            Dye(_body, 0f);
            Around(_body, x, y, k, 0f, 0f, 20f, 34f, 1f, 2.5f, 1);
            for (int i = 0; i < 6; i++) Around(_body, x, y, k, i * 1.0472f - _spin * 0.35f, 31f, 16f, 24f + 4f * Hash(i, 1), 1f, 2.4f, 4 + i);
            for (int i = 0; i < 10; i++) Around(_body, x, y, k, i * 0.6283f + _spin * 0.45f, 58f, 16f, 27f + 6f * Hash(i, 2), 1f, 2.4f, 10 + i);
            for (int i = 0; i < 15; i++)
            {
                float swell = 1f + 0.07f * Sin(t * (0.8 + 0.5 * Hash(i, 3)) + i * 2.1);
                Around(_body, x, y, k, i * 0.4189f + _spin, 93f + 7f * Hash(i, 4), 14f + 3f * Hash(i, 5), (18f + 9f * Hash(i, 6)) * swell * breath, 1f, 2.3f, 20 + i);
            }
            for (int i = 0; i < 12; i++)
            {
                float swell = 1f + 0.06f * Sin(t * 0.9 + i * 1.3);
                Around(_body, x, y, k, i * 0.5236f - _spin * 0.8f, 76f + 8f * Hash(i, 7), 35f + 3f * Hash(i, 8), (20f + 7f * Hash(i, 9)) * swell, 1f, 2.2f, 40 + i);
            }

            // Small billows that run around the edge faster than the rest, growing and melting away again.
            for (int i = 0; i < 12; i++)
            {
                double run = t * (0.075 + 0.05 * Hash(i, 13)) + Hash(i, 14);
                float p = (float)(run - Math.Floor(run)), size = (float)Math.Pow(Math.Sin(p * Math.PI), 0.6);
                Around(_body, x, y, k, i * 0.5236f + p * 2.4f + _spin, 98f + 10f * Hash(i, 15), 9f + 22f * Hash(i, 16) - 5f * size, (9f + 6f * Hash(i, 17)) * size, 1f, 2.0f, 80 + i);
            }
            _body.Lay(canvas, y + 30f * k, 46f * k, coarse);

            // Light from within and the sacred golden lotus Đài Sen nestled softly into the cloud cushion.
            float shine = 0.30f + 0.08f * Sin(t * 1.4) + 0.35f * _beat;
            Color warm = Mix(_accent, Color.FromArgb(255, 196, 102), 0.5f);
            _lights.Shade(x, y + 3f * k, 124f * k, 33f * k, 0f, 0.22f);
            _lights.Add(LightBatch.Disc, x, y + 2f * k, 118f * k, 34f * k, 0f, warm, shine * 0.42f);
            _lights.Draw(canvas);
            if (plain) DrawTurning(canvas, _floor, ref _plainSeal, delegate { return MakeSeal(true); }, x, y + 2.5f * k, k, _spin * 1.1f, 0f, 0);
            else DrawTurning(canvas, _floor, ref _seal, delegate { return MakeSeal(false); }, x, y + 2.5f * k, k, _spin * 1.1f, 0f, 0);

            // Soft mist kissing the rim of the lotus seal so the gold feels embedded in living cloud rather than pasted flat on top.
            _veil.Begin();
            Dye(_veil, 0f);
            for (int i = 0; i < 10; i++)
            {
                float a = i * 0.6283f + _spin * 0.55f;
                Around(_veil, x, y, k, a, 63f + 4f * Hash(i, 33), 5f + 1.5f * Sin(t * 1.1 + i), 11f + 4f * Hash(i, 34), 0.36f, 1.15f, 140 + i);
            }
            _veil.Lay(canvas, y + 26f * k, 44f * k, coarse);

            _lights.Add(LightBatch.Disc, x, y + 60f * k, 130f * k, 62f * k, 0f, warm, shine * 0.55f);
            if (_beat > 0.02f)
            {
                // Every key and click sends a ring of light across the seat.
                float wide = (1f - _beat) * 190f + 40f;
                _lights.Add(LightBatch.Ring, x, y + 6f * k, wide * k, wide * Tilt * 1.15f * k, 0f, _accent, _beat * 0.9f);
            }
            _lights.Draw(canvas);

            DrawRing(canvas, _ringNear, plain, x, y + (RingDrop + 1.6f * Sin(t * 0.9)) * k, k, -_spin * 0.9f, 0.035f * Sin(t * 0.6), 1);

            // Mist pours over the near edge and dissolves on its way down.
            _fall.Begin();
            Dye(_fall, 0f);
            for (int i = 0; i < 18; i++)
            {
                double run = t * (0.11 + 0.06 * Hash(i, 18)) + Hash(i, 19);
                int round = (int)Math.Floor(run);
                float p = (float)(run - round), a = 0.25f + 2.64f * Hash(i * 17 + round, 20), start = Math.Min(1f, p * 5f);
                float left = 1f - p;
                Around(_fall, x, y, k, a + 0.12f * Sin(t * 0.6 + i), 101f - 26f * p, 13f + 60f * p * p + 6f * p, (8f + 7f * Hash(i, 21)) * (0.6f + 0.7f * p) * start, 0.75f * start * left * left * (3f - 2f * left), 1.0f, 200 + i);
            }
            Edge(_fall, x, y, k, 1f);
            Wisps(_fall, x, y, k, true);
            _fall.Lay(canvas, y + 30f * k, 46f * k, coarse);

            Sparks(x, y, k, t);
            _lights.Draw(canvas);
        }

        // Long trails of mist that circle around it, each thick at its head and thin at its end. near: the parts in front of it.
        private void Wisps(CloudBank bank, float x, float y, float k, bool near)
        {
            const int trails = 4, parts = 22;
            for (int n = 0; n < trails; n++)
            {
                float head = n * 6.2832f / trails + _spin * 1.9f + 0.4f * Hash(n, 30), high = 6f + 22f * Hash(n, 31);
                for (int i = 0; i < parts; i++)
                {
                    float p = i / (float)(parts - 1), a = head - 1.05f * p * (1.5f - 0.5f * p), z = Sin(a);
                    if (z > 0f != near) continue;
                    float edge = Math.Min(1f, Math.Abs(z) * 6f + 0.5f), wave = 3.5f * Sin(_time * 1.3 - i * 0.45 + n * 2.0) * (0.3f + p);
                    Around(bank, x, y, k, a, 116f + 13f * p + 4f * Sin(_time * 0.5 + n), high + wave - 9f * p, (9.5f - 6.6f * p) * (0.75f + 0.25f * Math.Min(1f, i * 0.4f)), (0.95f - 0.85f * p) * edge, 1.35f, 300 + n * 30 + i);
                }
            }
        }

        // Low puffs along the near edge of the seat. They are drawn once more over the mascot.
        private void Edge(CloudBank bank, float x, float y, float k, float strength)
        {
            for (int i = 0; i < 17; i++)
            {
                float a = 0.10f + (i + 0.5f) / 17f * 2.94f + 0.05f * Sin(_time * 0.7 + i * 2.3);
                Around(bank, x, y, k, a, 98f, 13f + 5f * Hash(i, 29) + 1.6f * Sin(_time * 1.2 + i * 1.7), (11f + 6f * Hash(i, 22)) * (1f + 0.05f * Sin(_time * 1.6 + i)), strength, 1.15f, 340 + i);
            }
        }

        // Soft contact shadow cast onto the seat directly beneath perched mascots so they feel grounded on the cloud.
        public void PaintSeatShadow(LayeredCanvas canvas, float x, float y, float k, float strength)
        {
            if (strength < 0.03f) return;
            _seatShade.Begin();
            _seatShade.Shade(x, y + 3f * k, 108f * k, 30f * k, 0f, 0.26f * strength);
            _seatShade.Shade(x, y + 4f * k, 64f * k, 18f * k, 0f, 0.18f * strength);
            _seatShade.Draw(canvas);
        }

        // What lies in front of the mascot, for the window it is drawn in.
        public void PaintOver(LayeredCanvas canvas, float x, float y, float k, float strength, float sinks)
        {
            if (strength < 0.03f) return;
            _over.Begin();
            Dye(_over, 0f);
            Edge(_over, x, y, k, strength);
            // It sinks in where it lies or stands.
            for (int i = 0; i < 9 && sinks > 0.03f; i++)
            {
                float a = 0.35f + i * 0.305f + 0.08f * Sin(_time * 0.6 + i * 2.1);
                Around(_over, x, y, k, a, 56f, 6f + 1.5f * Sin(_time * 1.1 + i * 1.9), (8.5f + 4f * Hash(i, 28)) * (1f + 0.06f * Sin(_time * 1.4 + i)), 0.95f * strength * sinks, 1.5f, 360 + i);
            }
            _over.Lay(canvas, y + 30f * k, 46f * k, false);
        }

        // Mist around the feet of somebody who walks on it. Collected with Puff, then laid down in one go.
        public void BeginPuffs() { _step.Begin(); Dye(_step, 0f); }
        public void Puff(float x, float y, float r, float strength, int seed) { _step.Add(x, y, 0f, r, strength, 1.25f, seed); }
        public void LayPuffs(LayeredCanvas canvas, float middle, float size) { _step.Lay(canvas, middle, size, false); }

        private void Sparks(float x, float y, float k, double t)
        {
            for (int i = 0; i < 16; i++)
            {
                double run = t * (0.10 + 0.09 * Hash(i, 23)) + Hash(i, 24);
                int round = (int)Math.Floor(run);
                float p = (float)(run - round), a = 6.2832f * Hash(i * 13 + round, 25) + p * 0.9f, radius = 60f + 72f * Hash(i * 13 + round, 26);
                float sx = x + Cos(a) * radius * k, sy = y + (Sin(a) * radius * Tilt + 22f - 62f * p + 5f * Sin(t * 1.7 + i)) * k;
                float size = (7f + 8f * Hash(i, 27)) * (0.7f + 0.5f * _beat) * k, on = Sin(p * Math.PI) * (0.65f + 0.35f * Sin(t * 5.0 + i * 2.2));
                _lights.Add(LightBatch.Star, sx, sy, size, size, (float)(t * 0.4 + i), i % 3 == 0 ? Mix(_accent, Color.White, 0.6f) : Color.FromArgb(255, 226, 150), on * 0.95f);
            }
        }

        // ------------------------------------------------------------ the ring

        private void DrawRing(LayeredCanvas canvas, GearBatch batch, bool plain, float x, float y, float k, float turn, float lean, int part)
        {
            if (plain) DrawTurning(canvas, batch, ref _plainRing, delegate { return MakeRing(true); }, x, y, k, turn, lean, part);
            else DrawTurning(canvas, batch, ref _ring, delegate { return MakeRing(false); }, x, y, k, turn, lean, part);
        }

        // Something that lies level and turns around the axis of the cloud.
        private void DrawTurning(LayeredCanvas canvas, GearBatch batch, ref GearMesh mesh, Func<GearMesh> make, float x, float y, float k, float turn, float lean, int part)
        {
            if (mesh == null) mesh = make();
            if (!_fineGold)
            {
                LayTurning(canvas, batch, mesh, x, y, k, turn, lean, part);
                return;
            }
            // A surface of its own for each piece: it has to last until the whole nest is finished.
            int slot = part + 1, w = (int)(136f * k) + 2, h = (int)(54f * k) + 2, left = (int)x - w, top = (int)y - h;
            LayeredCanvas big = _gold[slot];
            if (big == null || big.Width != w * 4 || big.Height != h * 4)
            {
                if (big != null) big.Dispose();
                _gold[slot] = big = new LayeredCanvas(w * 4, h * 4);
            }
            using (Graphics g = big.BeginFrame())
            {
                LayTurning(big, batch, mesh, (x - left) * 2f, (y - top) * 2f, k * 2f, turn, lean, part);
                big.Finish(g);
            }
            big.EndFrame();
            canvas.AddHalved(big, left, top);
        }

        private bool _fineGold;
        private readonly LayeredCanvas[] _gold = new LayeredCanvas[3];

        public void Dispose()
        {
            for (int i = 0; i < _gold.Length; i++)
            {
                if (_gold[i] != null) _gold[i].Dispose();
                _gold[i] = null;
            }
        }

        private static void LayTurning(LayeredCanvas canvas, GearBatch batch, GearMesh mesh, float x, float y, float k, float turn, float lean, int part)
        {
            float c = Cos(turn), s = Sin(turn);
            const float up = 0.968f;        // seen from above by the same angle as the seat
            GearFrame f = new GearFrame();
            f.O = new V3(x, y, 0f);
            f.F = new V3(c, s * Tilt + c * lean, s * up);
            f.S = new V3(-s, c * Tilt - s * lean, c * up);
            f.U = new V3(lean, -up, Tilt);
            f.Scale = k;
            batch.Clear();
            batch.Add(mesh, f, part);
            batch.Draw(canvas);
        }

        // The golden lotus Đài Sen set into the seat: eight sculpted petals around a pearl heart.
        private static GearMesh MakeSeal(bool plain)
        {
            GearMesh m = new GearMesh();
            const float two = 6.28318f;
            m.Wire(GearMat.SunGold, 56, 4, delegate(float s) { return new V3(58f * Cos(s * two), 0f, 58f * Sin(s * two)); }, delegate(float s) { return plain ? 2.4f : 1.55f; });
            m.Wire(GearMat.SunGold, 36, 4, delegate(float s) { return new V3(21f * Cos(s * two), 0f, 21f * Sin(s * two)); }, delegate(float s) { return plain ? 2.1f : 1.35f; });
            m.Rivet(GearMat.Pearl, new V3(0f, 1.8f, 0f), plain ? 4.4f : 3.4f);
            for (int i = 0; i < 8; i++)
            {
                float mid = i * two / 8f;
                m.Rivet(GearMat.Pearl, new V3(58f * Cos(mid), 1.3f, 58f * Sin(mid)), plain ? 3.6f : 2.4f);
                if (!plain) m.Wire(GearMat.GoldThread, 16, 4, delegate(float s)
                {
                    float p = 1f - Math.Abs(s * 2f - 1f), side = s < 0.5f ? -1f : 1f, r = 22f + 33f * p;
                    float w = mid + side * 0.34f * (float)Math.Pow(Math.Max(0f, Math.Sin(Math.Pow(p, 0.75) * Math.PI)), 0.8);
                    return new V3(r * Cos(w), 0.6f * Sin(p * Math.PI), r * Sin(w));
                }, delegate(float s) { return 1.25f; });
            }
            return m;
        }

        // Two golden hoops joined by cloud scrolls, set with warm imperial amber-topaz and luminous pearls.
        private static GearMesh MakeRing(bool plain)
        {
            GearMesh m = new GearMesh();
            const float two = 6.28318f, r = RingRadius;
            for (int row = 0; row < 2; row++)
            {
                float y = row == 0 ? 4.6f : -4.6f, thick = (row == 0 ? 1.45f : 1.15f) * (plain ? 1.55f : 1f);
                m.Wire(GearMat.SunGold, 72, 5, delegate(float s) { return new V3(r * Cos(s * two), y, r * Sin(s * two)); }, delegate(float s) { return thick; });
            }
            const int parts = 16;
            for (int i = 0; i < parts; i++)
            {
                float a = i * two / parts;
                V3 n = new V3(Cos(a), 0f, Sin(a)), along = new V3(-Sin(a), 0f, Cos(a));
                V3 at = n * (r + 0.5f);
                if (i % 2 == 0)
                {
                    m.Gem(i % 4 == 0 ? GearMat.Topaz : GearMat.Pearl, GearMat.SunGold, at + n * 0.8f, n, new V3(0f, 1f, 0f), plain ? 5.2f : 3.8f, plain ? 6.4f : 4.9f);
                    m.Rivet(GearMat.Pearl, at + new V3(0f, -8.6f, 0f), 1.9f);
                    m.Crystal(GearMat.SunGold, at + new V3(0f, 5.4f, 0f), new V3(0f, 1f, 0f), 5.8f, 1.55f);
                }
                if (plain) continue;
                // A scroll to each side of the stone.
                for (int side = -1; side <= 1; side += 2)
                {
                    if (i % 2 != 0 && side > 0) continue;
                    float turn = side;
                    V3 mid = i % 2 == 0 ? at + along * (9.0f * side) : at;
                    m.Wire(GearMat.GoldThread, 16, 4, delegate(float s)
                    {
                        float w = s * 7.2f, reach = 4.0f * (1f - 0.80f * s);
                        return mid + along * (turn * reach * Cos(w)) + new V3(0f, reach * Sin(w), 0f) + n * (1.1f * s);
                    }, delegate(float s) { return 1.08f - 0.38f * s; });
                }
            }
            return m;
        }

        // A still picture of it, for places that show the nest small or far away.
        public static Bitmap Portrait(int width)
        {
            NestCloud c = new NestCloud();
            c.Step(4f, 0f, Color.FromArgb(255, 214, 120));
            float k = width / 300f;
            int height = (int)(197f * k);
            using (LayeredCanvas canvas = new LayeredCanvas(width, height))
            {
                using (Graphics g = canvas.BeginFrame())
                {
                    c.Paint(canvas, width * 0.5f, 94f * k, k, false, false, false, false);
                    canvas.Finish(g);
                }
                return new Bitmap(canvas.Bitmap);
            }
        }
    }
}
