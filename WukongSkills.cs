using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DesktopDragon3D
{
    // =========================================================================
    // NGỘ KHÔNG'S SKILLS IN THE FIGHT: a blade of air, the staff that falls from the sky as big as a pillar, a ring of them
    // around the biggest of all, and the somersault on the cloud. Nothing of it burns.
    // =========================================================================
    internal sealed partial class PkScene
    {
        private const int Ring = 6;                     // so many smaller staffs come down before the big one
        private readonly GearBatch _pillars = new GearBatch();

        private sealed class Planted { public PkShot Shot; public float Age, Full; }      // stands in the ground for a moment
        private readonly List<Planted> _planted = new List<Planted>();

        private static bool IsBig(PkShot s) { return s.Skill.Stun > 0f; }

        private void OnStaffCast(PkFighter f, MascotSkill skill, Color glow)
        {
            float z = f.Size, x = ToX(f.X), y = ToY(f.Y);
            _fx.Shockwave(x, y, glow, 0.35f, (skill.Shape == SkillShape.Blast ? 40f : 26f) * z);
            _fx.Sparks(x, y, glow, 10, 380f);
        }

        private void OnStaffLanded(PkShot s, float x, float y)
        {
            Color glow = GlowOf(s);
            float px = ToX(x), py = ToY(y), radius = s.Radius;
            if (s.Skill.Shape != SkillShape.Blast)
            {
                _fx.Shockwave(px, py, glow, 0.32f, 34f * s.Size);
                _fx.Sparks(px, py, glow, 20, 620f);
                return;
            }
            bool big = IsBig(s);
            _fx.Shockwave(px, py, glow, 0.50f, radius * 0.42f);
            _fx.Shockwave(px, py, Color.White, 0.30f, radius * 0.26f);
            _fx.Sparks(px, py, glow, big ? 54 : 26, big ? 1100f : 760f);
            _marks.Add(new Mark { X = x, Y = y, Radius = radius * 0.62f, Life = 0.6f, Full = 0.6f, Glow = glow, Shape = MarkShape.Impact, Seed = _rng.Next(100) });
            _planted.Add(new Planted { Shot = s, Full = big ? 0.95f : 0.65f });
        }

        private void StepStaffs(float dt)
        {
            for (int i = _planted.Count - 1; i >= 0; i--)
                if ((_planted[i].Age += dt) >= _planted[i].Full) _planted.RemoveAt(i);
            foreach (PkShot s in Arena.Shots)
            {
                if (!s.Skill.Staff || s.Skill.Shape != SkillShape.Blast || !IsBig(s)) continue;
                for (int i = 0; i < Ring; i++)
                {
                    float at = LandsAt(i) * s.Life;
                    if (s.Age < at || s.Age - dt >= at) continue;
                    PointF p = PlaceOf(s, i);
                    _fx.Shockwave(ToX(p.X), ToY(p.Y), GlowOf(s), 0.28f, 30f * s.Size);
                    _fx.Sparks(ToX(p.X), ToY(p.Y), GlowOf(s), 7, 460f);
                }
            }
        }

        // Which part of the warning is over when one of the smaller staffs hits the ground.
        private static float LandsAt(int i) { return 0.34f + 0.085f * i; }

        // One after the other, but not side by side: two opposite each other follow each other.
        private static PointF PlaceOf(PkShot s, int i)
        {
            double a = (i / 2 + (i % 2) * 3) * Math.PI / 3.0 + 0.5 + s.Seed;
            return new PointF(s.X + (float)Math.Cos(a) * s.Radius * 0.80f, s.Y + (float)Math.Sin(a) * s.Radius * 0.80f);
        }

        // left: how far it still has to fall, 1 = out of sight .. 0. thin: it shrinks to a needle when it goes.
        private void Pillar(PkShot s, float x, float y, float size, float left, float thin, float turn, float lean)
        {
            float k = K * size * thin, half = WukongBody.StaffHalf * k, px = SeenX(x), py = SeenY(y);
            GearFrame f = GearFrame.Facing(px, py, 0f, 0.4f, k).Then(0f, 0f, 0f, 0f, 0f, lean, 1f).Then(0f, 0f, 0f, turn, 0f, 0f, 1f);
            float up = half * 0.985f + left * (half * 2f + 700f * K);
            f.O = new V3(px + f.U.X * up, py + f.U.Y * up, SeenY(y) - SeenY(s.Y));
            _pillars.Add(WukongGear.Staff(s.Owner.Gear.BreathCode), f, 0);
        }

        // u: 0 it comes into sight .. 1 it hits the ground, faster and faster.
        private static float Falling(float u) { return 1f - Math.Max(0f, Math.Min(1f, u)) * Math.Max(0f, Math.Min(1f, u)); }

        // Over all mascots: they stand higher than anybody.
        private void DrawStaffs(LayeredCanvas canvas)
        {
            _pillars.Clear();
            foreach (PkShot s in Arena.Shots)
            {
                if (!s.Skill.Staff || s.Skill.Shape != SkillShape.Blast) continue;
                float t = Math.Min(1f, s.Age / Math.Max(0.05f, s.Life));
                bool big = IsBig(s);
                if (big)
                    for (int i = 0; i < Ring; i++)
                    {
                        float u = (t - LandsAt(i) + 0.22f) / 0.22f;
                        if (u <= 0f) continue;
                        PointF p = PlaceOf(s, i);
                        Pillar(s, p.X, p.Y, 1.05f * s.Size, Falling(u), 1f, i + _time * 6f * Falling(u), (p.X - s.X) / s.Radius * 0.16f);
                    }
                float fall = big ? (t - 0.72f) / 0.28f : (t - 0.35f) / 0.65f;
                if (fall > 0f) Pillar(s, s.X, s.Y, (big ? 3.9f : 2.0f) * s.Size, Falling(fall), 1f, _time * 9f * Falling(fall), 0.06f);
            }
            foreach (Planted p in _planted)
            {
                // It trembles, then draws itself together and shoots back up into the sky.
                PkShot s = p.Shot;
                bool big = IsBig(s);
                float t = p.Age / p.Full, gone = Math.Max(0f, (t - 0.55f) / 0.45f), shake = 0.05f * (float)Math.Exp(-p.Age * 9f) * (float)Math.Sin(p.Age * 70f), thin = 1f - 0.75f * gone;
                Pillar(s, s.X, s.Y, (big ? 3.9f : 2.0f) * s.Size, gone * gone, thin, 3f * gone, 0.06f + shake);
                if (big)
                    for (int i = 0; i < Ring; i++)
                    {
                        PointF q = PlaceOf(s, i);
                        Pillar(s, q.X, q.Y, 1.05f * s.Size, gone * gone, thin, i + 3f * gone, (q.X - s.X) / s.Radius * 0.16f + shake);
                    }
            }
            _pillars.Draw(canvas);
        }

        // Where it is going to hit: its shadow grows, a seal turns.
        private void StaffWarning(PkShot s, float t) { _low.Seal(SeenX(s.X), SeenY(s.Y), s.Radius * K, t, GlowOf(s)); }

        // The light around what has just come down.
        private void StaffLight()
        {
            foreach (Planted p in _planted) _fx.StaffFlash(SeenX(p.Shot.X), SeenY(p.Shot.Y), p.Shot.Radius * K, p.Age, GlowOf(p.Shot));
        }
    }

    internal sealed partial class PkEffects
    {
        // A blade of air as his staff throws it. r: half as high as it is.
        public void StaffWave(float x, float y, float angle, float r, Color glow, float age, int seed)
        {
            Color hot = Mix(glow, Color.White, 0.72f);
            float grown = r * (0.6f + 0.4f * Math.Min(1f, age / 0.12f)) * (1f + 0.04f * Wave(26.0, seed)), ca = (float)Math.Cos(angle), sa = (float)Math.Sin(angle);
            _lights.Add(LightBatch.Disc, x, y, r * 3.0f, r * 2.6f, angle, glow, 0.40f);
            const int N = 15;
            for (int layer = 0; layer < 4; layer++)
            {
                float size = grown * (1f - 0.15f * layer), back = grown * (0.45f + 0.30f * layer), half = 1.35f - 0.15f * layer;
                PointF[] p = new PointF[N];
                float[] thick = new float[N];
                for (int i = 0; i < N; i++)
                {
                    float a = (i / (N - 1f) * 2f - 1f) * half, along = size * (float)Math.Cos(a) - back, across = size * 1.15f * (float)Math.Sin(a);
                    p[i] = new PointF(x + ca * along - sa * across, y + sa * along + ca * across);
                    thick[i] = 0.2f + 0.075f * grown * (1f - 0.24f * layer) * (float)Math.Pow(Math.Sin(Math.PI * (i + 0.15) / (N - 0.7)), 1.3);
                }
                _lights.Beam(p, thick, hot, glow, 1f - 0.24f * layer);
            }
            // Threads of air that it tears along.
            for (int i = 0; i < 5; i++)
            {
                float side = (i - 2) * 0.42f * grown, far = grown * (1.5f + 0.5f * Wave(9.0, i * 1.7 + seed)) * Math.Min(1f, age / 0.15f), near = grown * 0.25f;
                _lights.Beam(new PointF[] { new PointF(x - ca * near - sa * side, y - sa * near + ca * side), new PointF(x - ca * (near + far * 0.5f) - sa * side * 0.9f, y - sa * (near + far * 0.5f) + ca * side * 0.9f), new PointF(x - ca * (near + far) - sa * side * 0.8f, y - sa * (near + far) + ca * side * 0.8f) },
                    new float[] { 0.2f, 0.022f * grown, 0.2f }, hot, glow, 0.55f);
            }
            _lights.Add(LightBatch.Star, x + ca * grown * 0.5f, y + sa * grown * 0.5f, grown * 1.1f, grown * 0.8f, angle, hot, 0.7f);
        }

        // t: 0 it begins .. 1 the staff is there.
        public void Seal(float x, float y, float radius, float t, Color glow)
        {
            float open = Math.Min(1f, t * 5f), turn = (float)_animTime * 0.9f;
            _lights.Shade(x, y, radius * 1.7f * t, radius * 1.7f * t, 0f, 0.42f * t);
            _lights.Add(LightBatch.Ring, x, y, radius * 2.38f * open, radius * 2.38f * open, 0f, glow, 0.55f + 0.35f * t);
            float inner = radius * (1.75f - 0.75f * t);
            _lights.Add(LightBatch.Ring, x, y, inner, inner, 0f, glow, 0.30f + 0.5f * t);
            for (int i = 0; i < 8; i++)
            {
                // Points of a compass that close in on the middle.
                float a = turn + i * 0.7854f, ca = (float)Math.Cos(a), sa = (float)Math.Sin(a), from = radius * 0.97f * open, to = radius * (0.80f - 0.42f * t) * open;
                _lights.Beam(new PointF[] { new PointF(x + ca * from, y + sa * from), new PointF(x + ca * (from + to) * 0.5f, y + sa * (from + to) * 0.5f), new PointF(x + ca * to, y + sa * to) }, new float[] { 0.022f * radius, 0.014f * radius, 0.2f }, Mix(glow, Color.White, 0.6f), glow, (0.45f + 0.5f * t) * open);
            }
        }

        public void StaffFlash(float x, float y, float radius, float age, Color glow)
        {
            float p = (float)Math.Exp(-age * 6.5f), wide = radius * (1.3f + 5.5f * age);
            if (p < 0.02f) return;
            _lights.Add(LightBatch.Disc, x, y, radius * 2.6f, radius * 1.9f, 0f, glow, 0.9f * p);
            _lights.Add(LightBatch.Rays, x, y, radius * 2.8f, radius * 2.8f, age * 0.8f, Mix(glow, Color.White, 0.5f), 0.8f * p);
            _lights.Add(LightBatch.Star, x, y, radius * 3.2f, radius * 1.5f, 0f, Color.White, p);
            _lights.Add(LightBatch.Ring, x, y, wide, wide * 0.55f, 0f, Mix(glow, Color.White, 0.4f), p);
            // The ground bursts open along bright cracks.
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.698f + 0.2f, far = radius * (0.75f + 0.35f * (i * 0.618f % 1f)) * Math.Min(1f, 0.35f + age * 9f);
                PointF[] c = new PointF[4];
                for (int k = 0; k < 4; k++)
                {
                    float d = far * k / 3f, off = k == 0 ? 0f : ((i * 7 + k * 5) % 5 - 2) * 0.055f;
                    c[k] = new PointF(x + (float)Math.Cos(a + off) * d, y + (float)Math.Sin(a + off) * d * 0.8f);
                }
                _lights.Beam(c, new float[] { 0.020f * radius, 0.014f * radius, 0.010f * radius, 0.2f }, Mix(glow, Color.White, 0.7f), glow, Math.Min(1f, p * 1.6f));
            }
        }

        // Around him while the cloud carries him off: streaks of wind and wisps that stay behind. (dx, dy): which way he goes.
        public void CloudRush(float x, float y, float size, float dx, float dy, Color glow)
        {
            float far = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy)), ca = dx / far, sa = dy / far;
            Color hot = Mix(glow, Color.White, 0.75f);
            for (int i = 0; i < 9; i++)
            {
                float side = (i - 4) * 0.27f * size, back = size * (0.4f + 0.35f * Wave(31.0, i * 2.3)), len = size * (1.5f + 0.7f * Wave(17.0, i * 1.1));
                float ox = x - sa * side, oy = y + ca * side;
                _lights.Beam(new PointF[] { new PointF(ox - ca * back, oy - sa * back), new PointF(ox - ca * (back + len * 0.4f), oy - sa * (back + len * 0.4f)), new PointF(ox - ca * (back + len), oy - sa * (back + len)) },
                    new float[] { 0.2f, 0.022f * size, 0.2f }, hot, glow, 0.75f - 0.10f * Math.Abs(i - 4));
            }
            float angle = (float)Math.Atan2(sa, ca);
            _lights.Add(LightBatch.Disc, x - ca * size * 0.5f, y - sa * size * 0.5f, size * 3.2f, size * 1.9f, angle, glow, 0.38f);
            // The air he pushes ahead.
            StaffBow(x + ca * size * 0.35f, y + sa * size * 0.35f, angle, size * 1.05f, hot, glow, 0.8f);
        }

        private void StaffBow(float x, float y, float angle, float r, Color hot, Color glow, float power)
        {
            const int N = 13;
            PointF[] p = new PointF[N];
            float[] thick = new float[N];
            float ca = (float)Math.Cos(angle), sa = (float)Math.Sin(angle);
            for (int i = 0; i < N; i++)
            {
                float a = (i / (N - 1f) * 2f - 1f) * 1.2f, along = r * ((float)Math.Cos(a) - 0.45f), across = r * (float)Math.Sin(a);
                p[i] = new PointF(x + ca * along - sa * across, y + sa * along + ca * across);
                thick[i] = 0.2f + 0.035f * r * (float)Math.Sin(Math.PI * i / (N - 1.0));
            }
            _lights.Beam(p, thick, hot, glow, power);
        }

        // ------------------------------------------------------------ the four buttons

        private static void PaintStaffIcon(Graphics g, LayeredCanvas canvas, DragonAssetBundle assets, SkillShape shape, bool big, float s, int breathCode)
        {
            if (shape == SkillShape.Dash)
            {
                Bitmap he = assets.GetWukongPortrait(WukongCatalog.MaxStar);
                GraphicsState saved = g.Save();
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.TranslateTransform(s * 0.56f, s * 0.47f);
                g.RotateTransform(14f);
                Portrait(g, he, 0f, 0f, s * 0.84f);
                g.Restore(saved);
                return;
            }
            GearBatch batch = new GearBatch();
            GearMesh staff = WukongGear.Staff(breathCode);
            float k = s / 386f;
            if (shape == SkillShape.Bolt) batch.Add(staff, GearFrame.Facing(s * 0.40f, s * 0.58f, 0.80f, 0.4f, k * 1.0f), 0);
            else
            {
                float size = k * (big ? 2.5f : 1.55f), foot = s * (big ? 0.80f : 0.74f);
                GearFrame f = GearFrame.Facing(s * 0.5f, foot, 0f, 0.4f, size);
                f.O = new V3(s * 0.5f, foot - WukongBody.StaffHalf * size, 0f);
                batch.Add(staff, f, 0);
                if (big)
                    for (int i = 0; i < 4; i++)
                    {
                        float x = s * (0.5f + (i < 2 ? -1f : 1f) * (i % 2 == 0 ? 0.33f : 0.20f)), y = s * (i % 2 == 0 ? 0.66f : 0.88f), z = k * 1.05f;
                        GearFrame q = GearFrame.Facing(x, y, 0f, 0.4f, z);
                        q.O = new V3(x, y - WukongBody.StaffHalf * z, i % 2 == 0 ? -60f : 60f);
                        batch.Add(staff, q, 0);
                    }
            }
            batch.Draw(canvas);
        }

        private void StaffIcon(SkillShape shape, bool big, float s, Color glow)
        {
            float mid = s * 0.5f;
            if (shape == SkillShape.Bolt) StaffWave(s * 0.66f, s * 0.36f, -0.78f, s * 0.24f, glow, 1f, 2);
            else if (shape == SkillShape.Dash) CloudRush(s * 0.56f, s * 0.50f, s * 0.30f, 1f, -0.12f, glow);
            else
            {
                float y = s * (big ? 0.80f : 0.74f);
                _lights.Add(LightBatch.Ring, mid, y, s * 0.86f, s * 0.34f, 0f, glow, 0.9f);
                _lights.Add(LightBatch.Star, mid, y, s * 0.95f, s * 0.40f, 0f, Mix(glow, Color.White, 0.7f), 0.8f);
                _lights.Add(LightBatch.Disc, mid, y, s * 0.80f, s * 0.42f, 0f, glow, 0.6f);
            }
        }
    }
}
