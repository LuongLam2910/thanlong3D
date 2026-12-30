using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DesktopDragon3D
{
    // =========================================================================
    // PICTURES OF THE SKILLS: fireballs, nets, wings of fire, torrents, blasts, rays, circling stars, spikes of rock.
    // Uses the flames, lights and particles the mascots themselves are drawn with; everything is in pixels of the surface.
    // =========================================================================
    internal sealed class PkEffects : Dragon3DRenderer
    {
        private static readonly RealmInfo AnyRealm = DragonCatalog.Get(1).Look;

        private Action _paint, _over;
        private bool _particles;
        private int _w, _h;

        public float K = 1f;                // pixels per arena unit

        public PkEffects(DragonAssetBundle assets) : base(assets)
        {
            SleepBlend = 1f;                // no motes of its own
        }

        public double Time { get { return _animTime; } }

        public void Step(float dt)
        {
            _animTime += dt;
            StepParticles(dt, AnyRealm, Math.Max(0.6f, K), 0f, 1);
        }

        // Draws one layer: paint first, then flames and particles, then what over adds on top of them.
        // Particles live in the whole arena, of which the surface shows the part from (left, top) on; paint and over know that themselves.
        public void Draw(Graphics g, LayeredCanvas canvas, int left, int top, bool particles, Action paint, Action over)
        {
            Target = canvas;
            _paint = paint;
            _over = over;
            _particles = particles;
            _w = canvas.Width;
            _h = canvas.Height;
            RenderDragon(g, left, top, _w, _h, AnyRealm, new DragonVisualLoadout(), 1f, 1, 0f, true, 0f);
        }

        protected override void DrawMascot(
            Graphics g, int winX, int winY, int clipW, int clipH,
            RealmInfo realm, DragonVisualLoadout gear, float scale, int jointCount,
            float speed, bool forceEyesClosed, float comboHeat)
        {
            _paint();
            if (_particles) RenderHdrVolumetricBreathAndParticles(g, winX, winY, clipW, clipH, 0, K);
            else DrawLights();
            if (_over == null) return;
            _over();
            DrawLights();
        }

        private static Color Hot(Color c, float t) { return Mix(c, Color.White, t); }

        private float Wave(double rate, double phase) { return (float)Math.Sin(_animTime * rate + phase); }

        private static float Part(double v) { return (float)(v - Math.Floor(v)); }

        // ------------------------------------------------------------ fireball

        public void FireBall(float x, float y, float angle, float r, int kind, Color glow, float age, int seed)
        {
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle), back = angle + (float)Math.PI;
            float grow = Math.Min(1f, 0.45f + age * 6f);
            r *= grow;
            _lights.Add(LightBatch.Disc, x, y, r * 7.5f, r * 7.5f, 0f, glow, 0.62f);
            // The tail licks from side to side while the ball flies.
            for (int i = 0; i < 3; i++)
            {
                float len = r * (6.6f - i * 1.3f), wide = r * (3.3f - i * 0.45f), side = Wave(21.0 + i * 5.0, seed + i * 2.0) * r * 0.22f * i;
                float off = len * 0.5f - r * 1.25f;
                AddFlame(kind, (int)(age * 30f) + seed + i * 3, x - cos * off - sin * side, y - sin * off + cos * side, len, wide, back + Wave(17.0, seed + i) * 0.05f * i, 236, _w, _h);
            }
        }

        public void FireBallHeart(float x, float y, float r, Color glow, float age)
        {
            r *= Math.Min(1f, 0.45f + age * 6f);
            _lights.Add(LightBatch.Disc, x, y, r * 2.9f, r * 2.9f, 0f, Hot(glow, 0.62f), 1f);
            _lights.Add(LightBatch.Star, x, y, r * 5.4f, r * 5.4f, age * 5f, Hot(glow, 0.7f), 0.75f);
        }

        // ------------------------------------------------------------ net

        // A web of glowing strands with fire on its knots. open: 0 folded .. 1 spread out.
        public void Web(float x, float y, float radius, float turn, float open, float power, int kind, Color glow, int seed)
        {
            if (power <= 0.02f) return;
            const int spokes = 9;
            float r = radius * (0.22f + 0.78f * open);
            _lights.Add(LightBatch.Disc, x, y, r * 2.7f, r * 2.7f, 0f, glow, 0.42f * power);
            PointF[] rim = new PointF[spokes + 1];
            for (int ring = 1; ring <= 3; ring++)
            {
                PointF[] loop = new PointF[spokes + 1];
                float[] thick = new float[spokes + 1];
                for (int i = 0; i <= spokes; i++)
                {
                    double a = turn + i * Math.PI * 2.0 / spokes;
                    float sag = 1f + 0.05f * Wave(9.0, i * 1.7 + ring + seed);
                    float at = r * ring / 3f * (i == spokes ? 1f + 0.05f * Wave(9.0, ring + seed) : sag);
                    loop[i] = new PointF(x + (float)Math.Cos(a) * at, y + (float)Math.Sin(a) * at * 0.92f);
                    thick[i] = (ring == 3 ? 2.0f : 1.4f) * K;
                }
                loop[spokes] = loop[0];
                _lights.Beam(loop, thick, Hot(glow, 0.65f), glow, power * (ring == 3 ? 1f : 0.8f));
                if (ring == 3) rim = loop;
            }
            for (int i = 0; i < spokes; i++)
            {
                float dx = rim[i].X - x, dy = rim[i].Y - y;
                _lights.Beam(new PointF[] { new PointF(x, y), rim[i] }, new float[] { 1.7f * K, 1.2f * K }, Hot(glow, 0.65f), glow, power * 0.85f);
                float size = Math.Min(62f * K, r * 0.62f) * (0.85f + 0.15f * Wave(13.0, i + seed));
                float a = (float)Math.Atan2(dy, dx);
                AddFlame(kind, (int)(_animTime * 20.0) + i * 3, rim[i].X + dx / Math.Max(1f, r) * size * 0.30f, rim[i].Y + dy / Math.Max(1f, r) * size * 0.30f, size * 1.25f, size * 0.62f, a, (int)(225f * power), _w, _h);
            }
        }

        // The same web wrapped around somebody who cannot get away.
        public void Bonds(float x, float y, float size, float power, int kind, Color glow, int seed)
        {
            float tight = 1f + 0.03f * Wave(16.0, seed);
            for (int band = 0; band < 3; band++)
            {
                const int steps = 14;
                PointF[] loop = new PointF[steps + 1];
                float[] thick = new float[steps + 1];
                float tilt = (band - 1) * 0.55f, w = size * (1.02f - 0.10f * Math.Abs(band - 1)) * tight, h = size * 0.34f;
                for (int i = 0; i <= steps; i++)
                {
                    double a = i * Math.PI * 2.0 / steps;
                    float px = (float)Math.Cos(a) * w, py = (float)Math.Sin(a) * h;
                    loop[i] = new PointF(x + px * (float)Math.Cos(tilt) - py * (float)Math.Sin(tilt), y + (band - 1) * size * 0.30f + px * (float)Math.Sin(tilt) + py * (float)Math.Cos(tilt));
                    thick[i] = 1.9f * K;
                }
                _lights.Beam(loop, thick, Hot(glow, 0.7f), glow, power);
            }
            _lights.Add(LightBatch.Disc, x, y, size * 3f, size * 3f, 0f, glow, 0.30f * power);
            for (int i = 0; i < 6; i++)
            {
                double a = i * Math.PI / 3.0 + _animTime * 1.3;
                AddFlame(kind, (int)(_animTime * 20.0) + i * 4, x + (float)Math.Cos(a) * size * 0.95f, y + (float)Math.Sin(a) * size * 0.50f - 12f * K, 44f * K, 26f * K, -1.57f + 0.2f * Wave(7.0, i), (int)(210f * power), _w, _h);
            }
        }

        // ------------------------------------------------------------ wings of fire

        // Two burning wings folded around the body. power fades as the shield wears off.
        public void Wings(float x, float y, float size, float power, int kind, Color glow, bool behind)
        {
            if (behind)
            {
                _lights.Add(LightBatch.Disc, x, y, size * 3.4f, size * 3.4f, 0f, glow, 0.42f * power);
                _lights.Add(LightBatch.Ring, x, y, size * 2.75f, size * 2.75f, 0f, Hot(glow, 0.25f), 0.62f * power);
                return;
            }
            float beat = 0.07f * Wave(5.2, 0.0);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 7; i++)
                {
                    // Along the leading edge from below the feet up to over the head; the feathers point up and outwards.
                    float t = i / 6f, a = 1.25f - 2.55f * t;
                    float ax = side * (float)Math.Cos(a) * size * 1.02f, ay = (float)Math.Sin(a) * size * 1.06f;
                    float lean = -1.57f + side * (1.05f - 1.25f * t + beat);
                    float len = size * (0.62f + 0.62f * (float)Math.Sin(Math.PI * (0.18f + 0.72f * t))) * (1f + 0.07f * Wave(11.0, i * 1.3 + side));
                    AddFlame(kind, (int)(_animTime * 17.0) + i * 3 + (side > 0 ? 5 : 0), x + ax + (float)Math.Cos(lean) * len * 0.22f, y + ay + (float)Math.Sin(lean) * len * 0.22f,
                        len, len * 0.46f, lean, (int)(214f * power), _w, _h);
                }
        }

        // ------------------------------------------------------------ torrent of fire

        public void Gather(float x, float y, float angle, float t, float reach, float radius, int kind, Color glow, float power)
        {
            // Light is drawn into the beak from all sides and grows brighter.
            for (int i = 0; i < 12; i++)
            {
                float run = Part(_animTime * 2.6 + i * 0.37), away = (1f - run) * 130f * K;
                double a = i * 2.399 + _animTime * 0.8;
                float px = x + (float)Math.Cos(a) * away, py = y + (float)Math.Sin(a) * away;
                _lights.Beam(new PointF[] { new PointF(px, py), new PointF(px + (float)Math.Cos(a) * 26f * K, py + (float)Math.Sin(a) * 26f * K) }, new float[] { 2.0f * K, 0.3f }, Hot(glow, 0.6f), glow, run * t * power);
            }
            float r = (30f + 74f * t) * K;
            _lights.Add(LightBatch.Rays, x, y, r * 3.4f, r * 3.4f, (float)_animTime * 2.2f, glow, 0.9f * t);
            _lights.Add(LightBatch.Disc, x, y, r * 2.1f, r * 2.1f, 0f, Hot(glow, 0.4f), t);
            // A thin line shows where it is going to strike.
            PointF end = new PointF(x + (float)Math.Cos(angle) * reach, y + (float)Math.Sin(angle) * reach);
            _lights.Beam(new PointF[] { new PointF(x, y), end }, new float[] { 1.6f * K, 0.8f * K }, Hot(glow, 0.5f), glow, 0.55f * t);
        }

        // left: seconds until it dies down.
        public void Torrent(float x, float y, float angle, float age, float left, float reach, float radius, int kind, Color glow)
        {
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            float open = Math.Min(1f, age / 0.16f), shut = Math.Min(1f, left / 0.22f), power = open * shut;
            float len = reach * (0.15f + 0.85f * open), pulse = 1f + 0.06f * Wave(31.0, 0.0);
            radius *= (0.35f + 0.65f * shut) * pulse;

            // Wide lines of light cost the most of all: few pieces, and no wider than the flames around them.
            const int parts = 6;
            PointF[] path = new PointF[parts + 1];
            float[] core = new float[parts + 1], halo = new float[parts + 1];
            for (int i = 0; i <= parts; i++)
            {
                float t = i / (float)parts, side = Wave(13.0, t * 9.0) * radius * 0.16f * t;
                path[i] = new PointF(x + cos * len * t - sin * side, y + sin * len * t + cos * side);
                float shape = Math.Min(1f, 0.30f + t * 2.4f) * (t > 0.88f ? 1f - (t - 0.88f) * 5f : 1f);
                core[i] = radius * 0.32f * shape;
                halo[i] = radius * 0.46f * shape;
            }
            _lights.Beam(path, halo, glow, glow, 0.85f * power);
            _lights.Beam(path, core, Hot(glow, 0.55f), glow, power);

            // Tongues race along it, small at the mouth and wide at the far end.
            int tongues = (int)(reach / (60f * K)) + 4;
            for (int i = 0; i < tongues; i++)
            {
                float run = Part(_animTime * 1.9 + i * 0.6180339), dist = run * len;
                float tall = radius * (0.95f + 1.75f * Math.Min(1f, run * 1.7f)) * (0.88f + 0.24f * Part(i * 0.7548));
                float side = (Part(i * 0.5698) - 0.5f) * radius * 0.95f * Math.Min(1f, run * 2.5f);
                float fade = Math.Min(1f, run * 9f) * Math.Min(1f, (1f - run) * 4.5f);
                AddFlame(kind == 0 ? i & 1 : kind, (int)(_animTime * 26.0) + i * 3, x + cos * dist - sin * side, y + sin * dist + cos * side,
                    tall * 2.45f, tall, angle + 0.10f * Wave(9.0, i * 2.1), (int)(228f * fade * power), _w, _h);
            }
            _lights.Add(LightBatch.Disc, x + cos * len * 0.96f, y + sin * len * 0.96f, radius * 5.5f, radius * 5.5f, 0f, glow, 0.7f * power);
        }

        public void TorrentHeart(float x, float y, float angle, float age, float left, float reach, float radius, Color glow)
        {
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            float open = Math.Min(1f, age / 0.16f), power = open * Math.Min(1f, left / 0.22f), len = reach * (0.15f + 0.85f * open) * 0.93f;
            const int parts = 6;
            PointF[] path = new PointF[parts + 1];
            float[] thin = new float[parts + 1];
            for (int i = 0; i <= parts; i++)
            {
                float t = i / (float)parts, side = Wave(13.0, t * 9.0) * radius * 0.16f * t;
                path[i] = new PointF(x + cos * len * t - sin * side, y + sin * len * t + cos * side);
                thin[i] = radius * 0.17f * Math.Min(1f, 0.5f + t * 2f) * (1f - 0.75f * t);
            }
            _lights.Beam(path, thin, Color.FromArgb(255, 252, 236), Hot(glow, 0.35f), 0.92f * power);
            float r = radius * (1f + 0.12f * Wave(37.0, 1.0));
            _lights.Add(LightBatch.Star, x, y, r * 5.6f, r * 3.0f, angle, Hot(glow, 0.6f), power);
            _lights.Add(LightBatch.Disc, x, y, r * 2.8f, r * 2.8f, 0f, Hot(glow, 0.5f), power);
        }

        // ------------------------------------------------------------ ray, circling stars, aimed shot

        // A lance of light with two dragons of light winding around it; once it has split, only one is left. len: how much of its
        // way shines behind it.
        public void Ray(float x, float y, float angle, float r, float len, bool half, int kind, Color glow, float age, int seed)
        {
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            _lights.Add(LightBatch.Disc, x, y, r * 7f, r * 7f, 0f, glow, 0.55f);
            _lights.Beam(new PointF[] { new PointF(x - cos * len, y - sin * len), new PointF(x - cos * len * 0.45f, y - sin * len * 0.45f), new PointF(x, y) },
                new float[] { r * 0.05f, r * 0.24f, r * 0.42f }, Hot(glow, 0.75f), glow, 1f);
            const int steps = 9;
            for (int twin = 0; twin < (half ? 1 : 2); twin++)
            {
                PointF[] path = new PointF[steps + 1];
                float[] thick = new float[steps + 1];
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps, off = (float)Math.Sin(t * 9.0 - age * 24.0 + twin * Math.PI + seed) * r * 0.95f * (float)Math.Sin(Math.PI * (0.12f + 0.80f * t)), back = len * (1f - t) * 0.94f;
                    path[i] = new PointF(x - cos * back - sin * off, y - sin * back + cos * off);
                    thick[i] = r * (0.05f + 0.13f * t);
                }
                _lights.Beam(path, thick, Hot(glow, 0.55f), glow, 0.9f);
            }
            AddFlame(kind, (int)(age * 30f) + seed, x - cos * r * 1.9f, y - sin * r * 1.9f, r * 5.6f, r * 2.7f, angle + (float)Math.PI, 225, _w, _h);
        }

        // One of the circling stars; trail: where it has just been, the oldest place first.
        public void Star(PointF[] trail, float r, int kind, Color glow, int seed)
        {
            int n = trail.Length;
            PointF at = trail[n - 1], before = trail[n - 2];
            float[] thick = new float[n];
            for (int i = 0; i < n; i++) thick[i] = r * 0.42f * i / (n - 1f);
            _lights.Beam(trail, thick, Hot(glow, 0.5f), glow, 0.85f);
            _lights.Add(LightBatch.Disc, at.X, at.Y, r * 5.6f, r * 5.6f, 0f, glow, 0.6f);
            float back = (float)Math.Atan2(before.Y - at.Y, before.X - at.X);
            AddFlame(kind, (int)(_animTime * 30.0) + seed * 5, at.X + (float)Math.Cos(back) * r * 1.5f, at.Y + (float)Math.Sin(back) * r * 1.5f, r * 4.8f, r * 2.5f, back, 230, _w, _h);
        }

        public void StarHeart(float x, float y, float r, Color glow, int seed)
        {
            _lights.Add(LightBatch.Disc, x, y, r * 2.6f, r * 2.6f, 0f, Hot(glow, 0.65f), 1f);
            _lights.Add(LightBatch.Star, x, y, r * 6.4f, r * 6.4f, (float)_animTime * 2.4f + seed, Hot(glow, 0.75f), 0.95f);
        }

        // Closes in on whoever is being aimed at. t: 0 just begun .. 1 about to fire.
        public void Reticle(float x, float y, float size, float t, Color glow)
        {
            float r = size * (2.1f - 1.1f * t), turn = (1f - t) * 2.2f, power = 0.45f + 0.55f * t;
            _lights.Add(LightBatch.Ring, x, y, r * 2.38f, r * 2.38f, 0f, Hot(glow, 0.2f), 0.85f * power);
            for (int i = 0; i < 4; i++)
            {
                double a = turn + i * Math.PI * 0.5;
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                _lights.Beam(new PointF[] { new PointF(x + c * r * 1.28f, y + s * r * 1.28f), new PointF(x + c * r * 0.62f, y + s * r * 0.62f) }, new float[] { 2.6f * K, 0.7f * K }, Hot(glow, 0.7f), glow, power);
            }
            _lights.Add(LightBatch.Disc, x, y, 26f * K, 26f * K, 0f, Hot(glow, 0.6f), power);
        }

        // The head of the aimed shot; the stream behind it is a torrent that ends there.
        public void Head(float x, float y, float angle, float r, int kind, Color glow, float age, int seed)
        {
            FireBall(x, y, angle, r, kind, glow, age + 1f, seed);
            _lights.Add(LightBatch.Rays, x, y, r * 8.5f, r * 8.5f, age * 3f, glow, 0.8f);
            _lights.Add(LightBatch.Ring, x, y, r * 4.2f, r * 4.2f, 0f, Hot(glow, 0.3f), 0.5f + 0.2f * Wave(23.0, seed));
        }

        // ------------------------------------------------------------ the ground breaks open

        // The cracks run outwards from the middle. t: 0 just called .. 1 the rock comes up now.
        public void Cracks(float x, float y, float radius, float t, Color glow, int seed)
        {
            _lights.Add(LightBatch.Ring, x, y, radius * 2.38f, radius * 2.38f, 0f, glow, 0.45f + 0.4f * t);
            _lights.Add(LightBatch.Disc, x, y, radius * 2.2f * t, radius * 2.2f * t, 0f, glow, 0.30f + 0.35f * t);
            for (int i = 0; i < 9; i++)
            {
                const int steps = 4;
                PointF[] path = new PointF[steps + 1];
                float[] thick = new float[steps + 1];
                double a = i * Math.PI * 2.0 / 9.0 + Part(seed * 0.37) * 0.6;
                float far = radius * (0.72f + 0.26f * Part((i + seed) * 0.6180339)) * Math.Min(1f, 0.15f + t * 1.4f);
                for (int k = 0; k <= steps; k++)
                {
                    float at = far * k / steps;
                    double bend = k == 0 ? 0.0 : (Part((i * 7 + k * 3 + seed) * 0.7548) - 0.5) * 0.62;
                    path[k] = new PointF(x + (float)Math.Cos(a + bend) * at, y + (float)Math.Sin(a + bend) * at);
                    thick[k] = (3.4f - 2.8f * k / steps) * K * (0.6f + 0.6f * t);
                }
                _lights.Beam(path, thick, Hot(glow, 0.6f), glow, 0.55f + 0.45f * t);
            }
        }

        // Spikes of rock. This one is painted, not lit: rock is darker than what is behind it. up: 0 in the ground .. 1 all the way out.
        public static void Spikes(Graphics g, float x, float y, float radius, float up, Color glow, int seed)
        {
            if (up <= 0.02f) return;
            const int count = 13;
            int[] order = new int[count];
            float[] foot = new float[count];
            for (int i = 0; i < count; i++)
            {
                order[i] = i;
                double a = i * 2.399963 + seed;
                foot[i] = (float)Math.Sin(a) * Spread(i, count);
            }
            Array.Sort(foot, order);        // the ones in front cover those behind
            Color dark = Mix(glow, Color.FromArgb(34, 22, 34), 0.86f), pale = Mix(glow, Color.FromArgb(112, 92, 104), 0.72f);
            using (SolidBrush shade = new SolidBrush(dark))
            using (SolidBrush lit = new SolidBrush(pale))
            using (Pen edge = new Pen(Color.FromArgb(220, Mix(glow, Color.White, 0.35f)), Math.Max(1f, radius * 0.012f)))
            {
                edge.LineJoin = LineJoin.Round;
                for (int k = 0; k < count; k++)
                {
                    int i = order[k];
                    double a = i * 2.399963 + seed;
                    float out1 = Spread(i, count), side = (float)Math.Cos(a) * out1;
                    float bx = x + side * radius * 0.86f, by = y + radius * (0.42f + 0.40f * foot[k]);
                    float tall = radius * (1.42f - 0.72f * out1) * (0.84f + 0.32f * Part((i + seed) * 0.7548)) * up, wide = radius * (0.15f + 0.05f * Part(i * 0.5698));
                    PointF tip = new PointF(bx + side * radius * 0.34f * up, by - tall), left = new PointF(bx - wide, by), right = new PointF(bx + wide, by), ridge = new PointF(bx + wide * 0.18f, by + wide * 0.34f);
                    g.FillPolygon(lit, new PointF[] { left, tip, ridge });
                    g.FillPolygon(shade, new PointF[] { ridge, tip, right });
                    g.DrawLines(edge, new PointF[] { left, tip, right });
                }
            }
        }

        private static float Spread(int i, int count) { return (float)Math.Sqrt((i + 0.3) / count); }

        // Fire that shoots up between the spikes.
        public void Eruption(float x, float y, float radius, float power, int kind, Color glow, int seed)
        {
            _lights.Add(LightBatch.Disc, x, y + radius * 0.35f, radius * 2.7f, radius * 1.7f, 0f, glow, 0.75f * power);
            for (int i = 0; i < 7; i++)
            {
                float side = (i - 3) / 3f, tall = radius * (1.55f - 0.70f * Math.Abs(side)) * (0.75f + 0.25f * power) * (1f + 0.10f * Wave(15.0, i * 1.9 + seed));
                AddFlame(kind, (int)(_animTime * 24.0) + i * 4 + seed, x + side * radius * 0.74f, y + radius * 0.45f - tall * 0.42f, tall * 1.15f, tall * 0.44f, -1.57f + side * 0.22f, (int)(200f * power), _w, _h);
            }
        }

        // ------------------------------------------------------------ others

        // Where something is about to come down. t: 0 just called .. 1 now.
        public void Warning(float x, float y, float radius, float t, int kind, Color glow)
        {
            _lights.Add(LightBatch.Ring, x, y, radius * 2.38f, radius * 2.38f, 0f, glow, 0.55f + 0.4f * t);
            _lights.Add(LightBatch.Disc, x, y, radius * 2.3f * t, radius * 2.3f * t, 0f, glow, 0.35f + 0.3f * t);
            for (int i = 0; i < 10; i++)
            {
                double a = i * Math.PI / 5.0 + _animTime * 1.6;
                float size = (18f + 34f * t) * K;
                AddFlame(kind, (int)(_animTime * 20.0) + i * 3, x + (float)Math.Cos(a) * radius, y + (float)Math.Sin(a) * radius - size * 0.35f, size * 1.35f, size * 0.8f, -1.57f, (int)(120f + 90f * t), _w, _h);
            }
        }

        public void Flames(float x, float y, float size, float power, int kind, int seed)
        {
            for (int i = 0; i < 5; i++)
            {
                float side = (i - 2) * size * 0.34f, tall = size * (0.85f - 0.13f * Math.Abs(i - 2)) * (1f + 0.12f * Wave(12.0, i * 2.0 + seed));
                AddFlame(kind, (int)(_animTime * 18.0) + i * 3 + seed, x + side, y - tall * 0.30f, tall * 1.25f, tall * 0.62f, -1.57f + 0.16f * Wave(8.0, i + seed), (int)(190f * power), _w, _h);
            }
            _lights.Add(LightBatch.Disc, x, y, size * 2.6f, size * 1.9f, 0f, Color.FromArgb(255, 120, 40), 0.35f * power);
        }

        // Mana streams up out of the nest.
        public void NestGlow(float x, float y, float size, float power, Color glow)
        {
            _lights.Add(LightBatch.Disc, x, y, size * 2.6f, size * 1.5f, 0f, glow, 0.55f * power);
            for (int i = 0; i < 14; i++)
            {
                float run = Part(_animTime * 0.75 + i * 0.6180339), side = (Part(i * 0.7548) - 0.5f) * size * 1.35f;
                float py = y + size * 0.25f - run * size * 1.5f, fade = (float)Math.Sin(run * Math.PI) * power;
                _lights.Beam(new PointF[] { new PointF(x + side, py), new PointF(x + side * 0.96f, py - 22f * K) }, new float[] { 0.5f * K, 1.7f * K }, Hot(glow, 0.6f), glow, fade);
            }
        }

        public void Ring(float x, float y, float size, Color c, float power)
        {
            _lights.Add(LightBatch.Ring, x, y, size, size, 0f, c, power);
        }

        public void Glow(float x, float y, float size, Color c, float power)
        {
            _lights.Add(LightBatch.Disc, x, y, size, size, 0f, c, power);
        }

        // ------------------------------------------------------------ sparks and bursts

        public void Burst(float x, float y, int kind, Color glow, int count, float speed, float size)
        {
            for (int i = 0; i < count && Particles.Count < 420; i++)
            {
                double a = i * Math.PI * 2.0 / count + _rng.NextDouble() * 0.5;
                float v = speed * K * (0.55f + 0.75f * (float)_rng.NextDouble());
                Particle3D p = new Particle3D();
                p.X = x;
                p.Y = y;
                p.VX = (float)Math.Cos(a) * v;
                p.VY = (float)Math.Sin(a) * v;
                p.IsBreath = true;
                p.AngleRad = (float)a;
                p.SpinRadPerSec = ((float)_rng.NextDouble() - 0.5f) * 2f;
                p.VfxSpriteIdx = kind;
                p.Stretch = 1.7f;
                p.Size = size * K * (0.7f + 0.6f * (float)_rng.NextDouble());
                p.Life = p.MaxLife = 0.28f + 0.26f * (float)_rng.NextDouble();
                p.MainColor = glow;
                p.SubColor = Hot(glow, 0.7f);
                Particles.Add(p);
            }
            Sparks(x, y, glow, count, speed * 1.5f);
        }

        public void Sparks(float x, float y, Color glow, int count, float speed)
        {
            for (int i = 0; i < count && Particles.Count < 460; i++)
            {
                double a = _rng.NextDouble() * Math.PI * 2.0;
                float v = speed * K * (0.4f + 0.8f * (float)_rng.NextDouble());
                Particle3D p = new Particle3D();
                p.X = x;
                p.Y = y;
                p.VX = (float)Math.Cos(a) * v;
                p.VY = (float)Math.Sin(a) * v;
                p.IsBreath = p.IsEmberSpark = true;
                p.Size = (2.4f + 2.6f * (float)_rng.NextDouble()) * K;
                p.Life = p.MaxLife = 0.30f + 0.35f * (float)_rng.NextDouble();
                p.MainColor = glow;
                p.SubColor = Hot(glow, 0.7f);
                Particles.Add(p);
            }
        }

        public void Shockwave(float x, float y, Color glow, float life, float size)
        {
            Particle3D p = new Particle3D();
            p.X = x;
            p.Y = y;
            p.Life = p.MaxLife = life;
            p.Size = size * K;
            p.IsShockwave = true;
            p.MainColor = glow;
            Particles.Add(p);
        }

        // ------------------------------------------------------------ picture of a skill for its button

        private static PointF[] IconTrail(float s, double part)
        {
            PointF[] trail = new PointF[7];
            for (int i = 0; i < trail.Length; i++)
            {
                double a = part * Math.PI * 2.0 - 0.6 - (trail.Length - 1 - i) * 0.16;
                trail[i] = new PointF(s * 0.5f + (float)Math.Cos(a) * s * 0.30f, s * 0.5f + (float)Math.Sin(a) * s * 0.30f);
            }
            return trail;
        }

        public static Bitmap Icon(DragonAssetBundle assets, MascotSkill skill, int breathCode, int size)
        {
            int kind = SkillBook.FlameOf(skill, breathCode);
            Color glow = SkillBook.GlowOf(skill, breathCode);
            float s = size, mid = s * 0.5f;
            using (PkEffects fx = new PkEffects(assets))
            using (LayeredCanvas canvas = new LayeredCanvas(size, size))
            {
                fx.K = s / 150f;
                fx._animTime = 1.37;
                using (Graphics g = canvas.BeginFrame())
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(0, 0, s, s), Mix(glow, Color.FromArgb(24, 10, 26), 0.72f), Color.FromArgb(18, 8, 24), 60f))
                        g.FillRectangle(b, 0, 0, s, s);
                    if (skill.Toss > 0f) Spikes(g, mid, s * 0.60f, s * 0.36f, 1f, glow, 4);
                    fx.Draw(g, canvas, 0, 0, true, delegate
                    {
                        switch (skill.Shape)
                        {
                            case SkillShape.Bolt:
                                int balls = Math.Min(3, skill.Count);
                                for (int i = 0; i < balls; i++)
                                {
                                    float a = -0.75f + (i - (balls - 1) * 0.5f) * 0.42f, far = s * (balls > 1 ? 0.62f : 0.50f);
                                    fx.FireBall(s * 0.16f + (float)Math.Cos(a) * far, s * 0.86f + (float)Math.Sin(a) * far, a, s * (balls > 1 ? 0.078f : 0.12f), kind, glow, 1f, i * 3);
                                }
                                break;
                            case SkillShape.Net: fx.Web(mid, mid, s * 0.36f, 0.2f, 1f, 1f, kind, glow, 1); break;
                            case SkillShape.Aura:
                                fx.Wings(mid, s * 0.56f, s * 0.27f, 1f, kind, glow, true);
                                fx.Wings(mid, s * 0.56f, s * 0.27f, 1f, kind, glow, false);
                                break;
                            case SkillShape.Beam: fx.Torrent(s * 0.10f, s * 0.86f, -0.76f, 1f, 1f, s * 1.15f, s * 0.15f, kind, glow); break;
                            case SkillShape.Fork:
                                fx.Ray(s * 0.55f, s * 0.50f, -0.78f, s * 0.085f, s * 0.52f, false, kind, glow, 1f, 1);
                                fx.Ray(s * 0.30f, s * 0.24f, -2.35f, s * 0.062f, s * 0.34f, true, kind, glow, 1f, 2);
                                fx.Ray(s * 0.80f, s * 0.75f, 0.79f, s * 0.062f, s * 0.34f, true, kind, glow, 1f, 3);
                                break;
                            case SkillShape.Orbit:
                                fx.Ring(mid, mid, s * 0.72f, glow, 0.55f);
                                for (int i = 0; i < skill.Count; i++) fx.Star(IconTrail(s, i / (double)skill.Count), s * 0.075f, kind, glow, i);
                                break;
                            case SkillShape.Lock:
                                fx.Torrent(s * 0.02f, s * 0.98f, -0.785f, 1f, 1f, s * 0.78f, s * 0.10f, kind, glow);
                                fx.Head(s * 0.56f, s * 0.44f, -0.785f, s * 0.12f, kind, glow, 1f, 2);
                                fx.Reticle(s * 0.60f, s * 0.40f, s * 0.25f, 1f, glow);
                                break;
                            case SkillShape.Blast:
                                if (skill.Toss > 0f) { fx.Eruption(mid, s * 0.60f, s * 0.30f, 0.7f, kind, glow, 1); break; }
                                fx.Warning(mid, s * 0.60f, s * 0.28f, 1f, kind, glow);
                                fx.Flames(mid, s * 0.62f, s * 0.42f, 1f, kind, 2);
                                break;
                            default:
                                for (int i = 0; i < 3; i++) fx.AddFlame(kind, i * 3, s * (0.36f + 0.10f * i), s * (0.70f - 0.17f * i), s * 0.66f, s * 0.24f, 2.62f, 240, size, size);
                                break;
                        }
                    }, delegate
                    {
                        if (skill.Shape == SkillShape.Beam) fx.TorrentHeart(s * 0.10f, s * 0.86f, -0.76f, 1f, 1f, s * 1.15f, s * 0.15f, glow);
                        if (skill.Shape == SkillShape.Aura) fx.Glow(mid, s * 0.58f, s * 0.52f, Hot(glow, 0.5f), 0.7f);
                        if (skill.Shape == SkillShape.Net) fx.Glow(mid, mid, s * 0.30f, Hot(glow, 0.6f), 0.8f);
                        if (skill.Shape == SkillShape.Fork) { fx.FireBallHeart(s * 0.55f, s * 0.50f, s * 0.08f, glow, 1f); fx.FireBallHeart(s * 0.30f, s * 0.24f, s * 0.05f, glow, 1f); fx.FireBallHeart(s * 0.80f, s * 0.75f, s * 0.05f, glow, 1f); }
                        if (skill.Shape == SkillShape.Lock) fx.FireBallHeart(s * 0.56f, s * 0.44f, s * 0.12f, glow, 1f);
                        if (skill.Shape == SkillShape.Orbit)
                        {
                            fx.Glow(mid, mid, s * 0.34f, Hot(glow, 0.5f), 0.7f);
                            for (int i = 0; i < skill.Count; i++) { PointF[] trail = IconTrail(s, i / (double)skill.Count); fx.StarHeart(trail[trail.Length - 1].X, trail[trail.Length - 1].Y, s * 0.075f, glow, i); }
                        }
                        if (skill.Shape == SkillShape.Dash) fx.Glow(s * 0.68f, s * 0.30f, s * 0.34f, Hot(glow, 0.6f), 0.9f);
                        if (skill.Shape != SkillShape.Bolt) return;
                        int balls = Math.Min(3, skill.Count);
                        for (int i = 0; i < balls; i++)
                        {
                            float a = -0.75f + (i - (balls - 1) * 0.5f) * 0.42f, far = s * (balls > 1 ? 0.62f : 0.50f);
                            fx.FireBallHeart(s * 0.16f + (float)Math.Cos(a) * far, s * 0.86f + (float)Math.Sin(a) * far, s * (balls > 1 ? 0.078f : 0.12f), glow, 1f);
                        }
                    });
                    canvas.Finish(g);
                    g.Flush(FlushIntention.Sync);
                }
                // Cut out as a disc.
                Bitmap round = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(round))
                using (Bitmap square = canvas.Bitmap.Clone(new Rectangle(0, 0, size, size), PixelFormat.Format32bppPArgb))
                using (TextureBrush b = new TextureBrush(square))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillEllipse(b, 0.5f, 0.5f, s - 1f, s - 1f);
                }
                return round;
            }
        }
    }
}
