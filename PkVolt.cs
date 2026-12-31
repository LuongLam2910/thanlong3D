using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // LIGHTNING: a jagged line that jumps to a new shape many times a second. Made of light only, there is no fire in it.
    // =========================================================================
    internal static class Volt
    {
        public const int Kind = 8;                      // as the "flame" of a skill: everything is drawn with lightning
        private const int FirstWorn = 6;                // breath codes 6 to 9 are lightning, whoever wears them

        public static bool Is(int kind) { return kind >= Kind; }

        // 0 = not one of the four in the shop, 1 = pierces, 2 = two that wind around each other, 3 = a fan, 4 = strikes from the sky.
        public static int StyleOf(int breathCode) { return breathCode >= FirstWorn ? breathCode - FirstWorn + 1 : 0; }

        public static Color StyleColour(int style)
        {
            switch (style)
            {
                case 1: return Color.FromArgb(60, 150, 255);
                case 2: return Color.FromArgb(255, 200, 40);
                case 3: return Color.FromArgb(255, 45, 60);
                case 4: return Color.FromArgb(160, 105, 255);
                default: return Color.FromArgb(255, 224, 70);
            }
        }

        public static int Beat(double time, double rate) { return (int)(time * rate); }

        // Always the same number (0..1) for the same seed.
        public static float Rnd(int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        // From one place to another in "count" steps; wild: how far it strays, in parts of its length.
        public static PointF[] Path(float x0, float y0, float x1, float y1, int count, float wild, int seed)
        {
            PointF[] path = new PointF[count + 1];
            float dx = x1 - x0, dy = y1 - y0;
            for (int i = 0; i <= count; i++)
            {
                float t = i / (float)count, off = i == 0 || i == count ? 0f : (Rnd(seed * 31 + i * 7) - 0.5f) * 2f * wild;
                float along = i == 0 || i == count ? 0f : (Rnd(seed * 17 + i * 13) - 0.5f) * 0.6f / count;
                path[i] = new PointF(x0 + dx * (t + along) - dy * off, y0 + dy * (t + along) + dx * off);
            }
            return path;
        }

        public static float[] Taper(int points, float from, float to)
        {
            float[] thick = new float[points];
            for (int i = 0; i < points; i++) thick[i] = from + (to - from) * i / (points - 1f);
            return thick;
        }

        // The colour of the lightning Pikachu breathes: of its star, or of the breath it wears.
        public static Color ColourOf(int star, int breathCode)
        {
            if (StyleOf(breathCode) > 0) return StyleColour(StyleOf(breathCode));
            switch (breathCode)
            {
                case 2: return Color.FromArgb(80, 205, 255);
                case 3: return Color.FromArgb(40, 240, 170);
                case 4: return Color.FromArgb(170, 90, 255);
                case 5: return Color.FromArgb(255, 196, 96);
            }
            switch (star)
            {
                case 1: return Color.FromArgb(255, 220, 60);
                case 2: return Color.FromArgb(70, 170, 255);
                case 3: return Color.FromArgb(255, 170, 50);
                case 4: return Color.FromArgb(60, 235, 130);
                default: return Color.FromArgb(255, 200, 55);
            }
        }
    }

    // What the skills look like when they are made of lightning.
    internal sealed partial class PkEffects
    {
        // Wherever a skill asks for a flame, lightning gets a crackling arc of the same length instead.
        private new void AddFlame(int kind, int frame, float x, float y, float w, float h, float radians, int power, int clipW, int clipH)
        {
            if (!Volt.Is(kind)) { base.AddFlame(kind, frame, x, y, w, h, radians, power, clipW, clipH); return; }
            float cx = (float)Math.Cos(radians) * w * 0.42f, cy = (float)Math.Sin(radians) * w * 0.42f;
            Bolt(x - cx, y - cy, x + cx, y + cy, Math.Max(0.7f, h * 0.035f), 0.16f, Volt.StyleColour(kind - Volt.Kind), power / 256f * 0.9f, frame * 11 + Volt.Beat(_animTime, 20.0), false);
        }

        private void Bolt(float x0, float y0, float x1, float y1, float thick, float wild, Color glow, float power, int seed, bool fork)
        {
            float dx = x1 - x0, dy = y1 - y0, far = (float)Math.Sqrt(dx * dx + dy * dy);
            if (power <= 0.02f || far < 2f) return;
            int count = Math.Max(4, Math.Min(12, (int)(far / (26f * K))));
            PointF[] path = Volt.Path(x0, y0, x1, y1, count, wild, seed);
            _lights.Beam(path, Volt.Taper(path.Length, thick, thick * 0.45f), Hot(glow, 0.55f), glow, power);
            if (!fork) return;
            for (int i = 0; i < 2; i++)
            {
                PointF from = path[1 + (int)(Volt.Rnd(seed + i * 5) * (count - 2))];
                float turn = (float)Math.Atan2(dy, dx) + (Volt.Rnd(seed + i * 9 + 3) < 0.5f ? -0.75f : 0.75f), len = far * (0.16f + 0.16f * Volt.Rnd(seed + i * 3 + 1));
                PointF[] twig = Volt.Path(from.X, from.Y, from.X + (float)Math.Cos(turn) * len, from.Y + (float)Math.Sin(turn) * len, 4, 0.16f, seed + 40 + i);
                _lights.Beam(twig, Volt.Taper(twig.Length, thick * 0.6f, thick * 0.12f), Hot(glow, 0.4f), glow, power * 0.85f);
            }
        }

        // Q: a ball of lightning; arcs jump out of it and a crooked trail hangs behind.
        private void VoltBall(float x, float y, float angle, float r, Color glow, float age, int seed)
        {
            int beat = Volt.Beat(_animTime, 24.0) + seed * 13;
            r *= Math.Min(1f, 0.45f + age * 6f);
            _lights.Add(LightBatch.Disc, x, y, r * 7f, r * 7f, 0f, glow, 0.60f);
            for (int i = 0; i < 2; i++)
            {
                float turn = angle + (float)Math.PI + (i - 0.5f) * 0.20f, len = r * (4.4f - i * 1.1f);
                Bolt(x, y, x + (float)Math.Cos(turn) * len, y + (float)Math.Sin(turn) * len, r * 0.17f, 0.13f, glow, 0.95f, beat + i * 7, i == 0);
            }
            for (int i = 0; i < 5; i++)
            {
                double a = i * Math.PI * 0.4 + Volt.Rnd(beat + i) * 1.1;
                float len = r * (1.5f + 1.3f * Volt.Rnd(beat + i * 3 + 1));
                Bolt(x + (float)Math.Cos(a) * r * 0.5f, y + (float)Math.Sin(a) * r * 0.5f, x + (float)Math.Cos(a) * len, y + (float)Math.Sin(a) * len, r * 0.09f, 0.24f, glow, 0.9f, beat + i * 5 + 2, false);
            }
            // Two discs over each other make it look solid.
            for (int i = 0; i < 2; i++) _lights.Add(LightBatch.Disc, x, y, r * 3.6f, r * 3.6f, 0f, Hot(glow, 0.15f), 0.9f);
            _lights.Add(LightBatch.Ring, x, y, r * 3.0f, r * 3.0f, 0f, Hot(glow, 0.35f), 0.9f);
        }

        // R: one of many long bolts. (x, y) is its point, len how much of it hangs behind.
        public void VoltSpear(float x, float y, float angle, float len, float r, Color glow, int seed)
        {
            int beat = Volt.Beat(_animTime, 28.0) + seed * 17;
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle), tx = x - cos * len, ty = y - sin * len;
            _lights.Beam(new PointF[] { new PointF(tx, ty), new PointF(x, y) }, new float[] { r * 0.06f, r * 0.34f }, glow, glow, 0.7f);
            PointF[] core = Volt.Path(tx, ty, x, y, 11, 0.045f, beat);
            _lights.Beam(core, Volt.Taper(core.Length, r * 0.05f, r * 0.24f), Hot(glow, 0.6f), glow, 1f);
            Bolt(tx, ty, x, y, r * 0.09f, 0.10f, glow, 0.9f, beat + 5, true);
            // Barbs that point backwards, like those of an arrow.
            for (int i = 0; i < 4; i++)
            {
                float turn = angle + (float)Math.PI + (i % 2 == 0 ? 0.55f : -0.55f), far = r * (1.7f - 0.35f * (i / 2)) * (0.8f + 0.4f * Volt.Rnd(beat + i)), at = len * 0.16f * (i / 2);
                float bx = x - cos * at, by = y - sin * at;
                Bolt(bx, by, bx + (float)Math.Cos(turn) * far, by + (float)Math.Sin(turn) * far, r * 0.10f, 0.14f, glow, 0.95f, beat + i * 7 + 11, false);
            }
            _lights.Add(LightBatch.Disc, x, y, r * 4.2f, r * 4.2f, 0f, glow, 0.75f);
            _lights.Add(LightBatch.Star, x, y, r * 4.6f, r * 4.6f, angle, Hot(glow, 0.6f), 0.9f);
        }

        // W: the dash. Lightning streaks behind the body and strikes the ground it has passed.
        public void VoltDash(float x, float y, float angle, float size, Color glow)
        {
            int beat = Volt.Beat(_animTime, 26.0);
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            _lights.Add(LightBatch.Disc, x - cos * size * 0.5f, y - sin * size * 0.5f, size * 3.4f, size * 1.7f, angle, glow, 0.6f);
            for (int i = 0; i < 6; i++)
            {
                float side = (i - 2.5f) * size * 0.24f, len = size * (2.6f + 1.3f * Volt.Rnd(beat + i)) * (1f - 0.10f * Math.Abs(i - 2.5f));
                float sx = x - sin * side, sy = y + cos * side;
                Bolt(sx, sy, sx - cos * len, sy - sin * len, size * 0.036f, 0.07f, glow, 0.95f, beat + i * 9, i % 2 == 0);
            }
            // A pointed bow of light in front.
            for (int side = -1; side <= 1; side += 2)
                Bolt(x + cos * size * 0.95f, y + sin * size * 0.95f, x - cos * size * 0.35f - sin * size * 0.85f * side, y - sin * size * 0.35f + cos * size * 0.85f * side, size * 0.045f, 0.06f, Hot(glow, 0.3f), 1f, beat + side * 3 + 60, false);
        }

        // A shield: a cage of lightning that turns around the body.
        private void VoltArmour(float x, float y, float size, float power, Color glow, bool behind)
        {
            int beat = Volt.Beat(_animTime, 16.0);
            if (behind)
            {
                _lights.Add(LightBatch.Disc, x, y, size * 3.3f, size * 3.3f, 0f, glow, 0.42f * power);
                _lights.Add(LightBatch.Ring, x, y, size * 2.9f, size * 2.9f, 0f, glow, 0.35f * power);
                return;
            }
            const int steps = 18;
            for (int band = 0; band < 3; band++)
            {
                PointF[] loop = new PointF[steps + 1];
                float tilt = band * 1.047f + (float)_animTime * (0.9f + band * 0.25f), c = (float)Math.Cos(tilt), s = (float)Math.Sin(tilt);
                for (int i = 0; i <= steps; i++)
                {
                    double a = i * Math.PI * 2.0 / steps;
                    float far = size * (1.12f + 0.13f * (Volt.Rnd(beat * 3 + band * 50 + i % steps) - 0.5f) * 2f), px = (float)Math.Cos(a) * far, py = (float)Math.Sin(a) * far * 0.40f;
                    loop[i] = new PointF(x + px * c - py * s, y + px * s + py * c);
                }
                _lights.Beam(loop, Volt.Taper(steps + 1, 1.9f * K, 1.9f * K), Hot(glow, 0.5f), glow, 0.9f * power);
            }
            for (int i = 0; i < 4; i++)
            {
                double a = i * Math.PI * 0.5 + Volt.Rnd(beat + i) * 1.5, b = a + 0.7;
                Bolt(x + (float)Math.Cos(a) * size * 1.18f, y + (float)Math.Sin(a) * size * 1.18f, x + (float)Math.Cos(b) * size * 1.55f, y + (float)Math.Sin(b) * size * 1.55f, 1.7f * K, 0.20f, glow, 0.9f * power, beat + i * 7, false);
            }
        }

        // A torrent: many bolts wound around each other, with forks that lash out to the sides.
        private void VoltTorrent(float x, float y, float angle, float age, float left, float reach, float radius, Color glow)
        {
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle), open = Math.Min(1f, age / 0.10f), shut = Math.Min(1f, left / 0.22f);
            float power = open * shut, len = reach * (0.15f + 0.85f * open);
            int beat = Volt.Beat(_animTime, 24.0);
            PointF end = new PointF(x + cos * len, y + sin * len);
            _lights.Beam(new PointF[] { new PointF(x, y), end }, new float[] { radius * 0.26f, radius * 0.40f }, Hot(glow, 0.25f), glow, 0.60f * power);
            for (int i = 0; i < 5; i++)
            {
                // They leave the mouth together and strike side by side.
                float side = (i - 2) * radius * 0.42f;
                Bolt(x, y, end.X - sin * side, end.Y + cos * side, radius * (i == 2 ? 0.15f : 0.09f), Math.Min(0.09f, radius * 0.95f / Math.Max(1f, len)), glow, power, beat + i * 17, false);
            }
            for (int i = 0; i < 8; i++)
            {
                float at = len * (0.10f + 0.85f * Volt.Rnd(beat + i * 5)), way = i % 2 == 0 ? 1f : -1f, turn = angle + way * (0.55f + 0.5f * Volt.Rnd(beat + i * 7 + 1)), far = radius * (1.4f + 1.5f * Volt.Rnd(beat + i * 3 + 2));
                float bx = x + cos * at, by = y + sin * at;
                Bolt(bx, by, bx + (float)Math.Cos(turn) * far, by + (float)Math.Sin(turn) * far, radius * 0.055f, 0.20f, glow, 0.9f * power, beat + i * 11 + 5, false);
            }
            _lights.Add(LightBatch.Disc, end.X, end.Y, radius * 5.5f, radius * 5.5f, 0f, glow, 0.75f * power);
            for (int i = 0; i < 6; i++)
            {
                double a = angle + (i - 2.5) * 0.62 + Volt.Rnd(beat + i) * 0.4;
                Bolt(end.X, end.Y, end.X + (float)Math.Cos(a) * radius * 1.9f, end.Y + (float)Math.Sin(a) * radius * 1.9f, radius * 0.07f, 0.22f, glow, power, beat + i * 13 + 9, false);
            }
        }

        // Before a torrent: lightning is drawn into the mouth from all around.
        private void VoltGather(float x, float y, float angle, float t, float reach, float radius, Color glow, float power)
        {
            int beat = Volt.Beat(_animTime, 22.0);
            float r = Ball(t, radius);
            _lights.Add(LightBatch.Disc, x, y, r * 7f, r * 7f, 0f, Deep(glow), Math.Min(1f, 0.3f + t) * power);
            _lights.Add(LightBatch.Rays, x, y, r * 7.4f, r * 7.4f, (float)_animTime * 2.2f, glow, 0.9f * t * power);
            for (int i = 0; i < 9; i++)
            {
                double a = i * 0.698 + Volt.Rnd(beat + i) * 0.6;
                float far = radius * (1.6f + 1.8f * Volt.Rnd(beat + i * 3)) * (0.6f + 0.4f * t);
                Bolt(x + (float)Math.Cos(a) * far, y + (float)Math.Sin(a) * far, x, y, radius * 0.05f, 0.20f, glow, (0.4f + 0.6f * t) * power, beat + i * 7, false);
            }
            PointF end = new PointF(x + (float)Math.Cos(angle) * reach, y + (float)Math.Sin(angle) * reach);
            _lights.Beam(new PointF[] { new PointF(x, y), end }, new float[] { 1.6f * K, 0.8f * K }, Hot(glow, 0.5f), glow, 0.5f * t * power);
        }

        // Where it hits: a bolt comes down from above and breaks up in all directions.
        private void VoltFlash(float x, float y, float r, float gone, Color glow, int seed)
        {
            int beat = Volt.Beat(_animTime, 20.0) + seed;
            float power = (1f - gone) * (1f - gone), wide = r * (2.2f + 4.5f * (float)Math.Sqrt(gone)), first = Math.Max(0f, 1f - gone / 0.6f);
            _lights.Add(LightBatch.Disc, x, y, wide * 2.2f, wide * 2.2f, 0f, Deep(glow), power);
            _lights.Add(LightBatch.Ring, x, y, wide * 2.0f, wide * 0.8f, 0f, Hot(glow, 0.3f), power);
            Bolt(x + (Volt.Rnd(seed) - 0.5f) * r * 3f, y - r * 8f, x, y, r * 0.17f, 0.09f, glow, first, beat, true);
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI * 0.25 + Volt.Rnd(seed + i) * 0.7;
                float far = wide * (0.75f + 0.55f * Volt.Rnd(seed + i * 3));
                Bolt(x, y, x + (float)Math.Cos(a) * far, y + (float)Math.Sin(a) * far, r * 0.09f, 0.18f, glow, power, beat + i * 7, false);
            }
        }

        // Bolts that shoot away from one place, instead of clouds of fire.
        private void VoltBurst(float x, float y, Color glow, int count, float size)
        {
            for (int i = 0; i < count && Particles.Count < 420; i++)
            {
                double a = (i + _rng.NextDouble()) * Math.PI * 2.0 / count;
                float near = size * K * 0.5f, far = size * K * (1.6f + 2.0f * (float)_rng.NextDouble());
                Particle3D p = new Particle3D();
                p.IsBreath = p.IsLightningBolt = true;
                p.BoltPoints = Volt.Path(x + (float)Math.Cos(a) * near, y + (float)Math.Sin(a) * near, x + (float)Math.Cos(a) * far, y + (float)Math.Sin(a) * far, 6, 0.17f, _rng.Next(100000));
                p.X = x;
                p.Y = y;
                p.Size = Math.Max(0.5f, 0.9f * K);
                p.Life = p.MaxLife = 0.12f + 0.20f * (float)_rng.NextDouble();
                p.MainColor = glow;
                p.SubColor = Hot(glow, 0.7f);
                Particles.Add(p);
            }
        }
    }
}
