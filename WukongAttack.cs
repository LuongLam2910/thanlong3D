using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // CÔN PHÁP: where the others breathe fire, he strikes. One blow follows the other without a stop, the staff leaves a trail
    // of light, and every blow sends a blade of air (côn khí) to where he aims, in the element of the staff he carries.
    // What a blow does to somebody is not decided here; this is only what one sees of it.
    // =========================================================================
    internal partial class WukongRenderer
    {
        private sealed class Wave
        {
            public float X, Y, VX, VY, Life, Full, Angle, Size, Flat, Roll;
            public int Code, Seed;
            public bool Thrust;
        }

        private struct Mark { public V3 A, B, RootA, RootB; public double Time; public float Power; }

        private readonly List<Wave> _waves = new List<Wave>();
        private readonly Mark[] _marks = new Mark[64];
        private int _markCount, _blow, _seeds, _breath, _hand;
        private float _fighting;                // seconds he still wants to strike
        private float _flash;                   // light at the end of the staff right after a blow
        private double _now;

        private const float TrailSeconds = 0.13f;

        private void ResetAttack()
        {
            _waves.Clear();
            _markCount = 0;
            _fighting = _flash = 0f;
        }

        protected static bool IsBlow(WukongClip c) { return c != null && c.Hit >= 0f && c != WukongMoves.Rotor; }

        public override void StreamContinuous3DBreath(float dt, int bCode, float scale, float baseVx, float baseVy, PointF? aimTarget)
        {
            _breath = bCode;
            _fighting = 0.16f;
            UpdateLiveBreathAim(scale, aimTarget);
        }

        public override void SpawnBreathBurst(int bCode, float scale, float baseVx, float baseVy, int count)
        {
            _breath = bCode;
            UpdateLiveBreathAim(scale, null);
            if (PerchBlend >= 0.5f || IsBlow(_actor.Clip) && !_actor.Open) return;
            Strike(count >= 10 ? BlowMoves[4] : BlowMoves[_blow++ % 4]);
        }

        private void NextBlow() { Strike(BlowMoves[_blow++ % BlowMoves.Length]); }

        private void Strike(WukongClip blow) { _actor.Play(blow, 26f); }

        // The blow lands.
        private void Hit(WukongClip c)
        {
            _hand = Leading(c);
            c = Like(c);
            V3 end = OnScreen(BladeEnd(_hand), Jx[0], Jy[0]);
            _flash = 1f;
            if (c == WukongMoves.Rotor) return;
            float aim = _lastBreathAimRad, size = 0.30f * _side, speed = 2.6f * _side + 260f;
            Wave w = new Wave();
            w.Code = _breath;
            w.Seed = ++_seeds;
            w.Thrust = c == WukongMoves.Thrust;
            // Seen from the side, a level blow makes a flat blade, one from above an upright one.
            w.Flat = c == WukongMoves.Sweep || c == WukongMoves.Round ? 0.42f : 0.95f;
            w.Roll = c == WukongMoves.Rise ? -0.35f : c == WukongMoves.Smash ? 0.30f : c == WukongMoves.Sweep ? 0.95f : -0.8f;
            w.Size = size * (c == WukongMoves.Round ? 1.35f : 1f);
            w.Angle = aim;
            w.VX = (float)Math.Cos(aim) * speed + _velX * 0.5f;
            w.VY = (float)Math.Sin(aim) * speed + _velY * 0.5f;
            w.X = Jx[0] + (float)Math.Cos(aim) * 0.42f * _side;
            w.Y = Jy[0] - 0.02f * _side + (float)Math.Sin(aim) * 0.30f * _side;
            w.Full = w.Life = 0.42f;
            _waves.Add(w);

            Color hot = Mix(Tint(_breath), Color.White, 0.6f), cool = Tint(_breath);
            for (int i = 0; i < 9; i++)
            {
                double a = aim + (_rng.NextDouble() - 0.5) * 1.5;
                float v = (0.8f + 1.5f * (float)_rng.NextDouble()) * _side;
                Particle3D p = new Particle3D();
                p.X = end.X; p.Y = end.Y;
                p.VX = (float)Math.Cos(a) * v + _velX * 0.4f;
                p.VY = (float)Math.Sin(a) * v + _velY * 0.4f;
                p.IsBreath = p.IsEmberSpark = true;
                p.VfxSpriteIdx = -1;
                p.MainColor = cool; p.SubColor = hot;
                p.Size = (2.2f + 2.4f * (float)_rng.NextDouble()) * Math.Max(0.6f, _side / FramePx);
                p.MaxLife = p.Life = 0.22f + 0.28f * (float)_rng.NextDouble();
                Particles.Add(p);
            }
        }

        private void StepWaves(float dt)
        {
            _fighting = Math.Max(0f, _fighting - dt);
            _flash = Math.Max(0f, _flash - dt * 6f);
            for (int i = _waves.Count - 1; i >= 0; i--)
            {
                Wave w = _waves[i];
                w.Life -= dt;
                if (w.Life <= 0f) { _waves.RemoveAt(i); continue; }
                w.X += w.VX * dt;
                w.Y += w.VY * dt;
            }
        }

        // ---------------------------------------------------------------- trail of the staff

        private void Remember(float dt)
        {
            _now += dt;
            V3 a = BladeEnd(0), b = BladeEnd(1);
            Mark m = new Mark();
            m.A = a; m.B = b; m.Time = _now;
            if (TwoBlades) { m.RootA = BladeRoot(0); m.RootB = BladeRoot(1); }
            if (_markCount > 0 && dt > 0f && _held <= 0f)      // a skill has a trail of its own
            {
                Mark last = _marks[(_markCount - 1) & 63];
                float v = Math.Max((a - last.A).Length, (b - last.B).Length) / dt;
                m.Power = last.Power + (Math.Max(0f, Math.Min(1f, (v - 900f) / 1900f)) - last.Power) * 0.35f;
            }
            _marks[_markCount++ & 63] = m;
            if (_markCount > 1 << 20) _markCount -= 1 << 19;
        }

        // Half of the trail lies behind him, half in front.
        private void DrawTrail(float x, float y, bool front, int clipW, int clipH)
        {
            int n = Math.Min(_markCount, 40);
            if (n < 3 || _marks[(_markCount - 1) & 63].Power < 0.03f && _marks[(_markCount - 12) & 63].Power < 0.03f) return;
            PremulTextureBuffer trail = Trail();
            float um = trail.Width - 2.001f, vm = trail.Height - 1.001f;
            bool any = false;
            for (int end = 0; end < 2; end++)
                for (int i = 0; i < n - 1; i++)
                {
                    Mark p = _marks[(_markCount - 1 - i) & 63], q = _marks[(_markCount - 2 - i) & 63];
                    float a0 = (float)(_now - p.Time) / TrailSeconds, a1 = (float)(_now - q.Time) / TrailSeconds;
                    if (a1 >= 1f) break;
                    float weak = 1f - Math.Min(p.Power, q.Power);
                    if (weak > 0.97f) continue;
                    V3 pe = end == 0 ? p.A : p.B, qe = end == 0 ? q.A : q.B, pm = (p.A + p.B) * 0.5f, qm = (q.A + q.B) * 0.5f;
                    if (pe.Z + qe.Z >= 0f != front) continue;
                    a0 = weak * 0.8f + (1f - weak * 0.8f) * a0; a1 = weak * 0.8f + (1f - weak * 0.8f) * a1;
                    if (TwoBlades) { pm = end == 0 ? p.RootA : p.RootB; qm = end == 0 ? q.RootA : q.RootB; }
                    V3 p0 = OnScreen(pm + (pe - pm) * 0.34f, x, y), p1 = OnScreen(pm + (pe - pm) * 1.03f, x, y), p2 = OnScreen(qm + (qe - qm) * 1.03f, x, y), p3 = OnScreen(qm + (qe - qm) * 0.34f, x, y);
                    RasterizeTexturedTri(p0.X, p0.Y, a0 * um, 0f, p1.X, p1.Y, a0 * um, vm, p2.X, p2.Y, a1 * um, vm, trail, clipW, clipH);
                    RasterizeTexturedTri(p0.X, p0.Y, a0 * um, 0f, p2.X, p2.Y, a1 * um, vm, p3.X, p3.Y, a1 * um, 0f, trail, clipW, clipH);
                    any = true;
                }
            if (any) CompositeMeshLayer();
        }

        private PremulTextureBuffer _trail;
        private int _trailCode = -1;

        // Across: how long ago the staff was there. Down: from its middle to its end.
        private PremulTextureBuffer Trail()
        {
            if (_trail != null && _trailCode == _breath) return _trail;
            const int W = 96, H = 64;
            int[] p = new int[W * H];
            Color glow = Tint(_breath);
            for (int y = 0; y < H - 2; y++)
                for (int x = 0; x < W - 2; x++)
                {
                    float age = x / (W - 3f), v = y / (H - 3f), fade = (float)Math.Pow(1f - age, 1.7);
                    float d = (v - 0.945f) / 0.030f, rim = (float)Math.Exp(-d * d);
                    float d2 = (v - 0.80f) / 0.022f, thread = 0.35f * (float)Math.Exp(-d2 * d2);
                    float a = Math.Min(0.92f, fade * (0.46f * v * v * v + 0.90f * rim + thread) * Math.Min(1f, v * 6f)), white = Math.Min(1f, rim * fade * 0.9f);
                    p[y * W + x] = (int)(a * 255f) << 24 | (int)(a * (glow.R + (255 - glow.R) * white)) << 16 | (int)(a * (glow.G + (252 - glow.G) * white)) << 8 | (int)(a * (glow.B + (236 - glow.B) * white));
                }
            _trailCode = _breath;
            return _trail = new PremulTextureBuffer(p, W, H);
        }

        // ---------------------------------------------------------------- blades of air

        // By staff: gold, fire, ice, jade, thunder, stars.
        public static Color ElementColour(int code)
        {
            if (Volt.StyleOf(code) > 0) return Volt.StyleColour(Volt.StyleOf(code));
            switch (code)
            {
                case 1: return Color.FromArgb(255, 92, 26);
                case 2: return Color.FromArgb(90, 208, 255);
                case 3: return Color.FromArgb(60, 236, 160);
                case 4: return Color.FromArgb(120, 150, 255);
                case 5: return Color.FromArgb(206, 104, 255);
                default: return Color.FromArgb(255, 196, 78);
            }
        }

        private void DrawWaves(float x, float y)
        {
            if (_waves.Count == 0 && _flash <= 0.02f) return;
            float ox = x - Jx[0], oy = y - Jy[0];
            if (_flash > 0.02f)
            {
                V3 end = OnScreen(BladeEnd(_hand), x, y);
                Color c = Tint(_breath);
                float r = 0.36f * _side * (0.6f + 0.4f * _flash);
                _lights.Add(LightBatch.Disc, end.X, end.Y, r, r, 0f, c, 0.8f * _flash);
                _lights.Add(LightBatch.Star, end.X, end.Y, r * 1.5f, r * 0.9f, _lastBreathAimRad, Mix(c, Color.White, 0.7f), _flash);
                float ring = 0.62f * _side * (1.15f - _flash);
                _lights.Add(LightBatch.Ring, end.X, end.Y, ring, ring, 0f, c, 0.6f * _flash);
            }
            foreach (Wave w in _waves)
            {
                float t = 1f - w.Life / w.Full, power = Math.Min(1f, t * 9f) * (float)Math.Pow(1f - t, 0.75), grown = w.Size * (0.72f + 0.62f * t);
                Color cool = Tint(w.Code), hot = Mix(cool, Color.White, 0.72f);
                float cx = w.X + ox, cy = w.Y + oy;
                _lights.Add(LightBatch.Disc, cx, cy, grown * 1.7f, grown * (w.Thrust ? 0.7f : 1.7f), w.Angle, cool, 0.42f * power);
                if (w.Thrust) { DrawLance(w, cx, cy, grown, t, power, hot, cool); continue; }
                for (int layer = 0; layer < 3; layer++)
                {
                    // Each inner blade is thinner and a little behind.
                    float r = grown * (1f - 0.17f * layer), back = grown * (0.55f + 0.16f * layer);
                    _lights.Beam(Blade(w, cx, cy, r, back, 1.30f - 0.16f * layer), Taper(0.042f * grown * (1f - 0.30f * layer)), hot, cool, power * (1f - 0.28f * layer));
                }
                Element(w, cx, cy, grown, t, power, hot, cool);
            }
            DrawLights();
        }

        private const int BladePoints = 15;

        // An arc that opens backwards, turned in space around the way it flies.
        private static PointF[] Blade(Wave w, float cx, float cy, float r, float back, float half)
        {
            PointF[] p = new PointF[BladePoints];
            float ca = (float)Math.Cos(w.Angle), sa = (float)Math.Sin(w.Angle);
            for (int i = 0; i < BladePoints; i++)
            {
                float a = (i / (BladePoints - 1f) * 2f - 1f) * half, along = r * (float)Math.Cos(a) - back, across = r * 1.12f * (float)Math.Sin(a);
                // What of it goes towards the viewer is seen shortened, and nearer things lie lower.
                float up = across * w.Flat, ahead = along + across * w.Roll * (1f - w.Flat);
                p[i] = new PointF(cx + ca * ahead - sa * up, cy + sa * ahead + ca * up);
            }
            return p;
        }

        private static float[] Taper(float thick)
        {
            float[] t = new float[BladePoints];
            for (int i = 0; i < BladePoints; i++) t[i] = 0.2f + thick * (float)Math.Pow(Math.Sin(Math.PI * (i + 0.15) / (BladePoints - 0.7)), 1.3);
            return t;
        }

        // The thrust: a long point with rings of air around it.
        private void DrawLance(Wave w, float cx, float cy, float grown, float t, float power, Color hot, Color cool)
        {
            float ca = (float)Math.Cos(w.Angle), sa = (float)Math.Sin(w.Angle);
            _lights.Beam(new PointF[] { new PointF(cx - ca * grown * 1.3f, cy - sa * grown * 1.3f), new PointF(cx, cy), new PointF(cx + ca * grown * 0.55f, cy + sa * grown * 0.55f), new PointF(cx + ca * grown * 0.9f, cy + sa * grown * 0.9f) },
                new float[] { 0.2f, 0.035f * grown, 0.070f * grown, 0.2f }, hot, cool, power);
            for (int i = 0; i < 3; i++)
            {
                float at = 0.35f - 0.42f * i, size = grown * (0.75f - 0.10f * i) * (0.6f + 0.8f * t);
                _lights.Add(LightBatch.Ring, cx + ca * grown * at, cy + sa * grown * at, size * 0.34f, size, w.Angle, cool, 0.8f * power * (1f - 0.2f * i));
            }
            _lights.Add(LightBatch.Star, cx + ca * grown * 0.7f, cy + sa * grown * 0.7f, grown * 0.9f, grown * 0.5f, w.Angle, hot, power);
            Element(w, cx, cy, grown, t, power, hot, cool);
        }

        // What the staff brings along: flames, splinters of ice, leaves of jade light, bolts, stars.
        private void Element(Wave w, float cx, float cy, float grown, float t, float power, Color hot, Color cool)
        {
            if (w.Code == 0) return;
            bool bolts = w.Code == 4 || Volt.StyleOf(w.Code) > 0;
            int n = w.Code == 4 ? 3 : bolts ? 5 : 7;
            for (int i = 0; i < n; i++)
            {
                float h = Hash(w.Seed * 13 + i, 21), side = (i + 0.5f) / n * 2f - 1f, a = w.Angle + side * 1.1f;
                float r = grown * (0.62f + 0.35f * h) , px = cx + (float)Math.Cos(a) * r - (float)Math.Cos(w.Angle) * grown * 0.55f, py = cy + (float)Math.Sin(a) * r * Math.Max(0.55f, w.Flat) - (float)Math.Sin(w.Angle) * grown * 0.55f;
                if (bolts)
                {
                    PointF[] bolt = new PointF[7];
                    float[] thick = new float[7];
                    int beat = (int)(_animTime * 30.0) + i * 31 + w.Seed;
                    for (int k = 0; k < 7; k++)
                    {
                        float off = k == 0 ? 0f : (Hash(beat + k * 7, 22) - 0.5f) * grown * 0.34f;
                        bolt[k] = new PointF(px + (float)Math.Cos(a) * k * grown * 0.13f - (float)Math.Sin(a) * off, py + (float)Math.Sin(a) * k * grown * 0.13f + (float)Math.Cos(a) * off);
                        thick[k] = 0.013f * grown * (1f - k / 7f) + 0.2f;
                    }
                    _lights.Beam(bolt, thick, Color.White, cool, power);
                }
                else if (w.Code == 1)
                {
                    float back = t * grown * (0.5f + 0.7f * h);
                    AddFlame(0, (int)(_animTime * 30.0) + i * 5, px - (float)Math.Cos(w.Angle) * back, py - (float)Math.Sin(w.Angle) * back - t * 0.1f * grown, grown * 0.75f, grown * (0.38f + 0.2f * h), w.Angle + (float)Math.PI, (int)(230f * power), _clipW, _clipH);
                }
                else
                {
                    float spin = (float)_animTime * (3f + 5f * h) + i, s = grown * (0.20f + 0.16f * h);
                    if (w.Code == 2) _lights.Beam(new PointF[] { new PointF(px - (float)Math.Cos(a) * s * 0.7f, py - (float)Math.Sin(a) * s * 0.7f), new PointF(px, py), new PointF(px + (float)Math.Cos(a) * s * 0.7f, py + (float)Math.Sin(a) * s * 0.7f) }, new float[] { 0.2f, s * 0.13f, 0.2f }, Color.White, cool, power);
                    else _lights.Add(LightBatch.Star, px, py, s * (w.Code == 5 ? 1.5f : 1.1f), s * (w.Code == 5 ? 1.5f : 0.6f), spin, w.Code == 5 ? Mix(Rainbow(h + (float)_animTime * 0.4f), Color.White, 0.25f) : hot, power);
                }
            }
        }
    }
}
