using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DesktopDragon3D
{
    // A light that is drawn out behind a moving point: eyes and wing tips.
    internal sealed class LightTrail
    {
        private const int Length = 14;
        private readonly PointF[] _p = new PointF[Length];
        private int _count;
        private float _age;

        public void Reset() { _count = 0; }

        public void Step(float dt, PointF p)
        {
            _age += dt * 40f;
            if (_age >= 1f || _count == 0)
            {
                _age = Math.Min(1f, Math.Max(0f, _age - 1f));
                for (int i = Length - 1; i > 0; i--) _p[i] = _p[i - 1];
                if (_count < Length) _count++;
            }
            _p[0] = p;
        }

        public void Zoom(float k) { for (int i = 0; i < _count; i++) _p[i] = new PointF(_p[i].X * k, _p[i].Y * k); }

        // For still pictures: a trail along these points.
        public void Set(Func<float, PointF> path)
        {
            _count = Length;
            for (int i = 0; i < Length; i++) _p[i] = path(i / (float)(Length - 1));
        }

        public void Draw(LightBatch lights, int winX, int winY, float width, Color core, Color glow, float power)
        {
            if (_count < 4 || power < 0.03f) return;
            PointF[] path = new PointF[_count];
            float[] thick = new float[_count];
            for (int i = 0; i < _count; i++)
            {
                path[i] = new PointF(_p[i].X - winX, _p[i].Y - winY);
                float t = 1f - i / (float)(_count - 1);
                thick[i] = width * t * t;
            }
            lights.Beam(path, thick, core, glow, power);
        }
    }

    // =========================================================================
    // WHAT DRAGON AND PHOENIX WEAR: the parts of the renderer that draw skins and gear
    // =========================================================================
    internal partial class Dragon3DRenderer
    {
        protected readonly LightBatch _lights = new LightBatch();
        private readonly List<GearBatch> _gear = new List<GearBatch>();
        private int _gearUsed;
        private readonly Dictionary<long, SkinSurface> _surfaces = new Dictionary<long, SkinSurface>();
        private LayeredCanvas _own;         // used when the picture goes somewhere else than an overlay window
        protected SkinStyle _style = SkinStyle.Get(0);

        // With several mascots on one surface: leaves the drawing to whoever calls Target.Finish in the end, so that the cores share all of it at once.
        public bool FinishLater;

        protected readonly Streamer _scarfNear = new Streamer(), _scarfFar = new Streamer();
        protected readonly LightTrail _eyeTrail = new LightTrail();
        protected double _cloth;

        // ------------------------------------------------------------ frame

        // Draws the mascot with everything it wears. Straight onto Target if there is one of this size, otherwise through a surface of its own.
        public void RenderDragon(
            Graphics g, int winX, int winY, int clipW, int clipH,
            RealmInfo realm, DragonVisualLoadout gear, float scale, int jointCount,
            float speed, bool forceEyesClosed, float comboHeat)
        {
            _lights.Begin();
            _gearUsed = 0;
            EnsureVfxLayerSize(clipW, clipH);
            _flames.Clear();
            _vfxUsed = Rectangle.Empty;

            if (Target != null && Target.Width == clipW && Target.Height == clipH)
            {
                if (MayRefine && Kind == MascotKind.Dragon && (scale < 0.65f || scale < 1.20f && (Loose || SpineTurning(jointCount))))
                {
                    RenderFine(g, winX, winY, clipW, clipH, realm, gear, scale, jointCount, speed, forceEyesClosed, comboHeat);
                    return;
                }
                DrawMascot(g, winX, winY, clipW, clipH, realm, gear, scale, jointCount, speed, forceEyesClosed, comboHeat);
                if (!FinishLater) Target.Finish(g);
                return;
            }

            if (_own == null || _own.Width != clipW || _own.Height != clipH)
            {
                if (_own != null) _own.Dispose();
                _own = new LayeredCanvas(clipW, clipH);
            }
            LayeredCanvas window = Target;
            Target = _own;
            try
            {
                using (Graphics own = _own.BeginFrame())
                {
                    DrawMascot(own, winX, winY, clipW, clipH, realm, gear, scale, jointCount, speed, forceEyesClosed, comboHeat);
                    _own.Finish(own);
                    own.Flush(FlushIntention.Sync);
                }
                _own.EndFrame();
            }
            finally { Target = window; }
            GraphicsState saved = g.Save();
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(_own.Bitmap, new Rectangle(0, 0, clipW, clipH), 0, 0, clipW, clipH, GraphicsUnit.Pixel);
            g.Restore(saved);
        }

        // Layers of 3D pieces, taken in the order they are drawn.
        protected GearBatch NextBatch()
        {
            if (_gearUsed == _gear.Count) _gear.Add(new GearBatch());
            GearBatch b = _gear[_gearUsed++];
            b.Clear();
            // A gleam wanders over the metal every few seconds.
            double t = _animTime * 0.24 + _gearUsed * 0.02;
            t = (t - Math.Floor(t)) * 3.4 - 1.0;
            b.GlintAt = t > 1.6 ? float.NaN : (float)t * Target.Width;
            b.GlintWidth = Target.Width * 0.022f + 8f;
            return b;
        }

        protected void DrawLights() { _lights.Draw(Target); }

        // A body part at its size on screen, ready to be lit. slot: one per place it appears in a frame.
        protected SkinSurface GetSurface(int slot, Bitmap art, float w, float h)
        {
            int pw = Math.Max(6, (int)Math.Round(w)), ph = Math.Max(6, (int)Math.Round(h));
            long key = (long)slot << 40 | (long)pw << 20 | (uint)ph;
            SkinSurface s;
            if (_surfaces.TryGetValue(key, out s)) return s;
            if (_surfaces.Count > 44) _surfaces.Clear();
            using (Bitmap sized = ScaledSpriteCache.ResizeAndSharpenArgb(art, pw, ph, pw < art.Width ? 0.30f : 0f)) s = new SkinSurface(sized);
            _surfaces[key] = s;
            return s;
        }

        private static float Range(float v, float lo, float hi) { return Math.Max(lo, Math.Min(hi, v)); }

        // Changes 24 times a second, the same for a whole frame: what lightning needs to flicker without turning to noise.
        protected float Flicker(int a, int b)
        {
            return PortalSurface.Hash(a, (int)(_animTime * 24.0) * 31 + b, 77) * 2f - 1f;
        }

        // A jagged bolt between two points.
        protected void AddBolt(float x0, float y0, float x1, float y1, float bend, float width, Color core, Color glow, float power, int seed)
        {
            const int n = 7;
            PointF[] p = new PointF[n + 1];
            float[] thick = new float[n + 1];
            float dx = x1 - x0, dy = y1 - y0, len = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, off = i == 0 || i == n ? 0f : Flicker(seed, i) * bend;
                p[i] = new PointF(x0 + dx * t - dy / len * off, y0 + dy * t + dx / len * off);
                thick[i] = width * (1f - 0.6f * t);
            }
            _lights.Beam(p, thick, core, glow, power);
        }

        protected static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        // ------------------------------------------------------------ pieces both mascots share

        // Rings of light standing behind the head. at: centre and head direction; the halo itself is turned towards the viewer.
        protected void DrawHalo(GearFrame at, int tier, Color glow)
        {
            float size = at.Scale, fade = 1f - 0.75f * SleepBlend;
            float r = (tier == 2 ? 74f : 58f) * size;
            Color warm = tier == 2 ? Color.FromArgb(255, 196, 70) : Mix(glow, Color.FromArgb(255, 225, 140), 0.4f);
            float breathe = 0.85f + 0.15f * (float)Math.Sin(_animTime * 2.1);
            float tilt = (float)Math.Atan2(at.F.Y, Math.Abs(at.F.X) + 0.001f) * (at.F.X >= 0f ? 1f : -1f);
            _lights.Add(LightBatch.Disc, at.O.X, at.O.Y, r * 2.5f, r * 3.1f, tilt, warm, 0.42f * breathe * fade);
            _lights.Add(LightBatch.Rays, at.O.X, at.O.Y, r * 2.7f, r * 3.4f, tilt + (float)_animTime * 0.10f, warm, (tier == 2 ? 0.75f : 0.45f) * breathe * fade);
            DrawLights();
            GearBatch b = NextBatch();
            float yaw = 0.88f + 0.05f * (float)Math.Sin(_animTime * 0.9);
            b.Add(GearModels.HaloRing(tier), at.Then(0f, 0f, 0f, yaw, 0f, (float)_animTime * 0.35f, 1f), 0);
            b.Add(GearModels.HaloRunes(tier), at.Then(1.5f, 0f, 0f, yaw, 0f, -(float)_animTime * 0.6f, 1f), 0);
            b.Draw(Target);
        }

        // part: -1 the half behind the head, +1 the half in front of it.
        protected void DrawHat(GearFrame f, int code, int part)
        {
            GearBatch b = NextBatch();
            if (part > 0)
            {
                V3 foot = f.At(0f, -3f, 0f);
                _lights.Shade(foot.X, foot.Y, 70f * f.Scale, 30f * f.Scale, (float)Math.Atan2(f.F.Y, f.F.X + 0.001f), 0.55f);
                DrawLights();
            }
            b.Add(GearModels.Hat(code), f, part);
            if (code == 3)
            {
                // Curtains of beads: each string swings a little later than its neighbour.
                float push = Range(_sway, -0.5f, 0.5f);
                for (int end = -1; end <= 1; end += 2)
                {
                    if (end != part) continue;
                    for (int k = 0; k < 7; k++)
                    {
                        V3 hook = GearModels.BeadHook(end, k);
                        float swing = 0.13f * (float)Math.Sin(_animTime * 3.1 - k * 0.45 + end) + push;
                        GearFrame s = f.Then(hook.X, hook.Y, hook.Z, 0f, swing, 0f, 1f);
                        b.Add(GearModels.Beads, s, 0);
                    }
                }
            }
            b.Draw(Target);
            if (part < 0) return;

            V3 jewel = f.At(GearModels.CrownRadius + 4f, 9f, 0f);
            float flash = (float)Math.Pow(0.5 + 0.5 * Math.Sin(_animTime * 1.7), 12.0);
            Color c = code == 1 ? Color.FromArgb(255, 120, 110) : (code == 2 ? Color.FromArgb(140, 200, 255) : (code == 3 ? Color.FromArgb(150, 255, 210) : Color.FromArgb(225, 170, 255)));
            _lights.Add(LightBatch.Star, jewel.X, jewel.Y, 46f * f.Scale, 46f * f.Scale, 0.2f, c, 0.35f + 0.65f * flash);
            if (code == 4)
            {
                V3 top = f.At(4f, 26f, 0f);
                _lights.Add(LightBatch.Disc, top.X, top.Y, 110f * f.Scale, 90f * f.Scale, 0f, Color.FromArgb(255, 190, 80), 0.30f);
                for (int k = 0; k < 5; k++)
                {
                    // Sparks that rise from the points of the crown.
                    double t = _animTime * 0.55 + k * 0.2;
                    float life = (float)(t - Math.Floor(t)), a = k * 2.4f + (float)Math.Floor(t) * 1.3f;
                    V3 p = f.At((float)Math.Cos(a) * 20f, 24f + life * 34f, (float)Math.Sin(a) * 20f);
                    _lights.Add(LightBatch.Star, p.X, p.Y, 15f * f.Scale, 15f * f.Scale, 0f, Color.FromArgb(255, 224, 140), (float)Math.Sin(life * Math.PI));
                }
            }
            DrawLights();
        }

        protected float _sway;      // how hard hanging things are blown back, follows the speed

        protected static void ClawColours(int code, out Color main, out Color core)
        {
            switch (code)
            {
                case 1: main = Color.FromArgb(255, 96, 22); core = Color.FromArgb(255, 226, 130); break;
                case 2: main = Color.FromArgb(70, 200, 255); core = Color.FromArgb(232, 252, 255); break;
                case 3: main = Color.FromArgb(142, 86, 255); core = Color.FromArgb(190, 246, 255); break;
                default: main = Color.FromArgb(255, 182, 40); core = Color.FromArgb(255, 250, 205); break;
            }
        }

        // palm: what the foot holds; tips: the ends of the talons; size 1 = foot of a 100% dragon.
        protected void DrawClaws(PointF palm, PointF[] tips, float size, int code, bool far, int seed, int clipW, int clipH)
        {
            if (code <= 0) return;
            Color main, core;
            ClawColours(code, out main, out core);
            float power = far ? 0.55f : 1f, facing = FacingSign;
            float pulse = 1f + 0.10f * (float)Math.Sin(_animTime * 6.0 + seed);
            _lights.Add(LightBatch.Disc, palm.X, palm.Y, 74f * size * pulse, 74f * size * pulse, 0f, main, (code == 1 ? 0.45f : 0.60f) * power);
            if (code == 1)
            {
                DrawLights();
                for (int i = 0; i < tips.Length; i++)
                {
                    // Tongues that lick back and up from each talon.
                    for (int k = 0; k < 2; k++)
                    {
                        float beat = (float)Math.Sin(_animTime * 9.0 + i * 1.9 + k * 2.6 + seed);
                        float a = -1.5708f - facing * (0.55f + 0.24f * beat + k * 0.35f);
                        float len = (30f + 7f * beat - k * 7f) * size, wide = (17f - k * 3f) * size;
                        AddFlame(k, (int)(_animTime * 17.0) + i * 3 + k * 5 + seed, tips[i].X + (float)Math.Cos(a) * len * 0.36f, tips[i].Y + (float)Math.Sin(a) * len * 0.36f,
                            len, wide, a, (int)(235f * power), clipW, clipH);
                    }
                }
                return;
            }
            DrawLights();
            GearBatch b = NextBatch();
            GearFrame f = GearFrame.Facing(palm.X, palm.Y, 0f, facing, size);
            float spin = (float)_animTime * 1.1f + seed;
            if (code == 2) b.Add(GearModels.FrostTalons, f.Then(0f, 0f, 0f, 0.35f * (float)Math.Sin(spin), 0f, 0f, 0.92f), 0);
            else if (code == 3) b.Add(GearModels.StormOrb, f.Then(0f, 0f, 0f, spin * 1.6f, 0.3f * (float)Math.Sin(spin), 0f, 9.5f * pulse), 0);
            else b.Add(GearModels.SovereignOrb, f.Then(0f, 0f, 0f, 0.6f * (float)Math.Sin(spin * 0.8f), 0.15f, 0f, 10f * pulse), 0);
            b.Draw(Target);

            if (code == 2)
            {
                for (int k = 0; k < 3; k++)
                {
                    float flash = (float)Math.Pow(0.5 + 0.5 * Math.Sin(_animTime * 3.0 + k * 2.1 + seed), 8.0);
                    _lights.Add(LightBatch.Star, palm.X + (k - 1) * 13f * size, palm.Y + (k == 1 ? -12f : 8f) * size, 26f * size, 26f * size, 0f, core, flash * power);
                }
            }
            else if (code == 3)
            {
                for (int i = 0; i < tips.Length; i++)
                    if (Flicker(seed + i * 5, 90) > -0.35f) AddBolt(palm.X, palm.Y, tips[i].X, tips[i].Y, 7f * size, 1.1f * size, Color.White, main, power, seed * 7 + i);
                _lights.Add(LightBatch.Star, palm.X, palm.Y, 44f * size, 44f * size, (float)_animTime, core, 0.7f * power);
            }
            else
            {
                _lights.Add(LightBatch.Rays, palm.X, palm.Y, 74f * size, 74f * size, (float)_animTime * 0.7f, main, 0.8f * power);
                _lights.Add(LightBatch.Star, palm.X - 3f * size, palm.Y - 4f * size, 38f * size, 38f * size, 0.15f, core, 0.7f * power);
            }
            DrawLights();
        }

        protected static Color EyeColour(int code, RealmInfo realm, double time)
        {
            switch (code)
            {
                case 1: return Color.FromArgb(255, 92, 24);
                case 2: return Color.FromArgb(64, 206, 255);
                case 3: return Color.FromArgb(188, 92, 255);
                case 4: return ColorFromHsv((float)((time * 90.0) % 360.0), 0.80f, 1f);
                default: return realm.GlowColor;
            }
        }

        // size: radius of the eye in pixels.
        protected void DrawEye(float x, float y, float size, float radians, int code, RealmInfo realm, float speed, float heat, int winX, int winY, LightTrail trail)
        {
            Color c = EyeColour(code, realm, _animTime), hot = Mix(c, Color.White, 0.75f);
            float beat = 0.88f + 0.12f * (float)Math.Sin(_animTime * 5.0);
            if (code > 0) trail.Draw(_lights, winX, winY, size * 0.30f, Mix(c, Color.White, 0.35f), c, Range((speed - 40f) / 130f, 0f, 1f) * 0.75f);
            float power = code > 0 ? 1f : heat * 0.7f;
            _lights.Add(LightBatch.Disc, x, y, size * (6.4f + heat * 2.5f), size * (5.2f + heat * 2f), radians, c, 0.62f * power * beat);
            if (code > 0)
            {
                // A long flare across the eye and a hot star in the pupil.
                _lights.Add(LightBatch.Star, x, y, size * 9.5f, size * 3.6f, radians, c, 0.9f * beat);
                _lights.Add(LightBatch.Star, x, y, size * 3.6f, size * 3.6f, radians, hot, beat);
                if (code == 3)
                    for (int k = 0; k < 2; k++)
                    {
                        float a = Flicker(k, 7) * 3.1f;
                        AddBolt(x, y, x + (float)Math.Cos(a) * size * 4.5f, y + (float)Math.Sin(a) * size * 3.4f, size * 0.9f, size * 0.16f, Color.White, c, 0.9f, 300 + k);
                    }
                if (code == 4) _lights.Add(LightBatch.Ring, x, y, size * 5.4f, size * 4.2f, radians + (float)_animTime, ColorFromHsv((float)((_animTime * 90.0 + 140.0) % 360.0), 0.7f, 1f), 0.75f);
            }
            DrawLights();
        }

        // A whisker or crest plume in one of the five styles. path in window coordinates, thick = radius at the root.
        protected void DrawStrand(PointF[] path, float thick, int code, float alpha, int seed)
        {
            int n = path.Length;
            Color glow = code == 1 ? Color.FromArgb(255, 86, 18) : (code == 2 ? Color.FromArgb(40, 230, 165) : (code == 3 ? Color.FromArgb(80, 170, 255) : ColorFromHsv((float)((_animTime * 70.0 + seed * 60) % 360.0), 0.75f, 1f)));
            if (code > 0)
            {
                PointF[] halo = path;
                float[] wide = new float[n];
                for (int i = 0; i < n; i++) wide[i] = thick * (code == 3 ? 0.55f : 1.2f) * (1f - 0.65f * i / (n - 1f));
                if (code == 3)
                {
                    halo = new PointF[n];
                    for (int i = 0; i < n; i++)
                    {
                        float j = i == 0 ? 0f : Math.Min(1f, i * 0.4f) * thick * 2.6f * (1f - 0.8f * SleepBlend);
                        halo[i] = new PointF(path[i].X + Flicker(seed * 40 + i, 1) * j, path[i].Y + Flicker(seed * 40 + i, 2) * j);
                    }
                    path = halo;
                }
                _lights.Beam(halo, wide, code == 3 ? Color.White : glow, glow, (code == 3 ? 1f : 0.62f) * alpha);
                DrawLights();
            }
            if (code != 3)
            {
                GearBatch b = NextBatch();
                GearMat m = code == 0 ? GearMat.GoldThread : (code == 1 ? GearMat.Flame : (code == 2 ? GearMat.Jade : GearMat.Star));
                Silk.Strand(b, m, path, thick * (code == 0 ? 0.95f : 1.15f), thick * 0.18f, 0f);
                b.Draw(Target);
            }
            else
            {
                for (int k = 0; k < 2; k++)
                {
                    int i = 2 + (int)((Flicker(seed + k, 55) * 0.5f + 0.5f) * (n - 4));
                    AddBolt(path[i].X, path[i].Y, path[i].X + Flicker(seed + k, 56) * thick * 13f, path[i].Y + Flicker(seed + k, 57) * thick * 13f, thick * 2.5f, thick * 0.32f, Color.White, glow, alpha, 500 + seed * 9 + k);
                }
            }
            if (code == 0) return;
            // Lights running down to the tip.
            int motes = code == 4 ? 5 : 2;
            for (int k = 0; k < motes; k++)
            {
                double t = _animTime * (code == 1 ? 1.1 : 0.55) + k / (double)motes + seed * 0.13;
                t -= Math.Floor(t);
                float at = (float)t * (n - 1);
                int i = Math.Min(n - 2, (int)at);
                float x = path[i].X + (path[i + 1].X - path[i].X) * (at - i), y = path[i].Y + (path[i + 1].Y - path[i].Y) * (at - i);
                Color c = code == 4 ? ColorFromHsv((float)((_animTime * 70.0 + k * 72) % 360.0), 0.45f, 1f) : Mix(glow, Color.White, 0.55f);
                float size = thick * (code == 4 ? 15f : 10f);
                _lights.Add(LightBatch.Star, x, y, size, size, (float)_animTime, c, (float)Math.Sin(t * Math.PI) * alpha);
            }
            DrawLights();
        }

        protected static PointF[] Smooth(float[] x, float[] y, int count, int steps, int winX, int winY)
        {
            PointF[] p = new PointF[(count - 1) * steps + 1];
            for (int i = 0; i < p.Length; i++)
            {
                int k = Math.Min(count - 2, i / steps);
                float t = i / (float)steps - k;
                int a = Math.Max(0, k - 1), d = Math.Min(count - 1, k + 2);
                p[i] = new PointF(CatmullRom(x[a], x[k], x[k + 1], x[d], t) - winX, CatmullRom(y[a], y[k], y[k + 1], y[d], t) - winY);
            }
            return p;
        }

        protected void AddFlame(int kind, int frame, float x, float y, float length, float width, float radians, int power, int clipW, int clipH)
        {
            BlitAdditiveRotatedSprite(FlameBook.Get(kind, frame), x, y, length, width, radians, power, clipW, clipH);
        }

        // ------------------------------------------------------------ dragon

        private void ResetWardrobe()
        {
            _scarfNear.Reset();
            _scarfFar.Reset();
            _eyeTrail.Reset();
        }

        // On the nest the ends are gathered up, so they do not hang over its edge.
        private float SilkLength(int jointCount, float scale) { return Math.Min(190f, jointCount * 5.4f) * scale * (1f - 0.50f * _homeLegs); }

        // Things on the head grow towards the viewer just as the head itself does while it is turned.
        private V3 InFront(V3 p, int winX, int winY, float hs)
        {
            float x = Jx[0] - winX, y = Jy[0] - winY, grow = _way[0].Sin == 0f ? 1f : 1f + Range(p.Z / (520f * hs), -0.3f, 0.3f);
            return new V3(x + (p.X - x) * grow, y + (p.Y - y) * grow, p.Z);
        }

        // ------------------------------------------------------------ twice as fine

        // Draws the dragon twice as large and lays it down at half the size, whenever that shows: when it is small, turns, or
        // walks on its nest. Only for windows of its own, not for an arena full of mascots.
        public bool MayRefine;
        // Pictures are prepared for this many times the size drawn now, so a dragon that grows or shrinks for a moment needs no new ones.
        public float ArtRatio = 1f;
        private bool _refining;
        private LayeredCanvas _double;

        private void RenderFine(Graphics g, int winX, int winY, int clipW, int clipH, RealmInfo realm, DragonVisualLoadout gear, float scale, int jointCount,
            float speed, bool forceEyesClosed, float comboHeat)
        {
            float x0 = Jx[0], x1 = Jx[0], y0 = Jy[0], y1 = Jy[0];
            for (int i = 1; i < jointCount; i++)
            {
                x0 = Math.Min(x0, Jx[i]); x1 = Math.Max(x1, Jx[i]);
                y0 = Math.Min(y0, Jy[i]); y1 = Math.Max(y1, Jy[i]);
            }
            float room = 215f * scale + 24f;
            int left = Math.Max(0, (int)(x0 - room) - winX), top = Math.Max(0, (int)(y0 - room) - winY);
            int right = Math.Min(clipW, (int)(x1 + room) - winX), bottom = Math.Min(clipH, (int)(y1 + room) - winY);
            if (left >= right || top >= bottom) return;
            int w = (right - left + 63) / 64 * 128, h = (bottom - top + 63) / 64 * 128;
            if (_double == null || _double.Width < w || _double.Height < h || _double.Width > w * 2 || _double.Height > h * 2)
            {
                if (_double != null) { w = Math.Max(w, _double.Width > w * 2 ? w : _double.Width); h = Math.Max(h, _double.Height > h * 2 ? h : _double.Height); _double.Dispose(); }
                _double = new LayeredCanvas(w, h);
            }
            LayeredCanvas window = Target;
            Target = _double;
            _refining = true;
            Zoom(2f);
            try
            {
                using (Graphics big = _double.BeginFrame())
                {
                    EnsureVfxLayerSize(_double.Width, _double.Height);
                    DrawMascot(big, (winX + left) * 2, (winY + top) * 2, _double.Width, _double.Height, realm, gear, scale * 2f, jointCount, speed, forceEyesClosed, comboHeat);
                    _double.Finish(big);
                }
                _double.EndFrame();
            }
            finally
            {
                Zoom(0.5f);
                _refining = false;
                Target = window;
            }
            HeadRoom *= 0.5f;
            window.AddHalved(_double, left, top);

            _lights.Begin();
            _flames.Clear();
            _vfxUsed = Rectangle.Empty;
            EnsureVfxLayerSize(clipW, clipH);
            RenderHdrVolumetricBreathAndParticles(g, winX, winY, clipW, clipH, gear.BreathCode, scale);
            window.Finish(g);
        }

        // All that has a place on screen, k times as far from its corner. Twice and half are exact, so nothing drifts.
        private void Zoom(float k)
        {
            for (int i = 0; i < MaxSpineJoints; i++) { Jx[i] *= k; Jy[i] *= k; _depth[i] *= k; _tall[i] *= k; }
            for (int i = 0; i < WhiskerNodes; i++) { _w1x[i] *= k; _w1y[i] *= k; _w2x[i] *= k; _w2y[i] *= k; }
            _wide *= k;
            _scarfNear.Zoom(k);
            _scarfFar.Zoom(k);
            _eyeTrail.Zoom(k);
        }

        private int CollarJoint(int jointCount) { return Math.Min(jointCount - 4, 6); }

        private void StepWardrobe(float dt, float scale, int jointCount, float speed)
        {
            _cloth += dt * (3.0 + Math.Min(5.0, speed * 0.010)) * (1.0 - 0.6 * SleepBlend);
            _sway += (Range(-speed * 0.0011f, -0.5f, 0f) - _sway) * (1f - (float)Math.Exp(-dt * 5f));
            int j = CollarJoint(jointCount);
            V3 along = Along(j), up = Dorsal(j);
            // Backwards, swinging through below while the body turns around.
            float back = (float)Math.Atan2(-along.Y + 0.8f * (1f - Math.Abs(_way[j].Cos)), -along.X), long_ = SilkLength(jointCount, scale);
            float upX = up.X, upY = up.Y;
            float air = 1f - PerchBlend, breeze = Math.Max(air, 0.36f * _homeLegs * _upright), lift = -0.10f * _way[j].NearSide;
            float droop = 0.5f * PerchBlend * (1f - 0.62f * _homeLegs * _upright);
            _scarfNear.Step(dt, new PointF(Jx[j] - upX * 4f * scale, Jy[j] - upY * 4f * scale), back + lift, 0.30f + droop, long_, 0.24f * breeze + 0.03f, 5.0f, _cloth, breeze);
            _scarfFar.Step(dt, new PointF(Jx[j] + upX * 14f * scale, Jy[j] + upY * 14f * scale), back - lift * 4f, 0.10f + droop, long_ * 1.08f, 0.28f * breeze + 0.03f, 4.4f, _cloth * 0.93 + 1.4, breeze);
        }

        private void DrawSilks(int winX, int winY, int jointCount, float scale, int code, bool front)
        {
            GearMat silk = GearModels.RobeSilk(code);
            GearBatch b = NextBatch();
            float length = SilkLength(jointCount, scale);
            if (!front) Silk.Ribbon(b, silk, _scarfFar, winX, winY, 15f * scale, length, -10f, _cloth, 0.5f);
            else Silk.Ribbon(b, silk, _scarfNear, winX, winY, 13f * scale, length, 26f, _cloth + 2.0, 0.45f);
            if (!front || !SpineTurning(jointCount) && !Loose) AddSash(b, winX, winY, jointCount, scale, silk, front, 0, jointCount - 1);
            b.Draw(Target);
        }

        private void DrawSash(int winX, int winY, int jointCount, float scale, int code, int head, int tail)
        {
            DrawSashSpan(winX, winY, jointCount, scale, code, head - 0.5f, tail + 0.5f);
        }

        private void DrawSashSpan(int winX, int winY, int jointCount, float scale, int code, float headJoint, float tailJoint)
        {
            GearBatch b = NextBatch();
            AddSashSpan(b, winX, winY, jointCount, scale, GearModels.RobeSilk(code), true, headJoint, tailJoint);
            b.Draw(Target);
        }

        // Only what lies between the joints head and tail.
        private void AddSash(GearBatch b, int winX, int winY, int jointCount, float scale, GearMat silk, bool front, int head, int tail)
        {
            AddSashSpan(b, winX, winY, jointCount, scale, silk, front, head - 0.5f, tail + 0.5f);
        }

        private void AddSashSpan(GearBatch b, int winX, int winY, int jointCount, float scale, GearMat silk, bool front, float headJoint, float tailJoint)
        {
            // The sash winds around the trunk between the collar and the hind legs.
            int from = CollarJoint(jointCount) + 3, to = Math.Max(from + 5, (int)(jointCount * 0.66f));
            float thickMult = UseStarRegaliaDefaults ? DragonCatalog.Get(_dragonStar).BodyThickRatio : 1f;
            Silk.Sash(b, silk, delegate(float t, out V3 c, out V3 up, out V3 along, out float r)
            {
                float at = from + (to - from) * t;
                int i = Math.Min(jointCount - 2, (int)at);
                float k = at - i;
                c = new V3(Jx[i] + (Jx[i + 1] - Jx[i]) * k - winX, Jy[i] + (Jy[i + 1] - Jy[i]) * k - winY, 0f);
                along = (Along(i) * (1f - k) + Along(i + 1) * k).Unit();
                up = (Dorsal(i) * (1f - k) + Dorsal(i + 1) * k).Unit();
                r = (21f - 4f * t) * scale * thickMult;
            }, Math.Max(1.2f, (to - from) / 9f), (float)(-_cloth * 0.16), 7.5f * scale, front ? 1 : -1,
                Range((headJoint - from) / (to - from), 0f, 1f), Range((tailJoint - from) / (to - from), 0f, 1f));
        }

        private void DrawCollar(int winX, int winY, int jointCount, float scale, int code)
        {
            int j = CollarJoint(jointCount);
            GearFrame f = new GearFrame();
            f.O = new V3(Jx[j] - winX, Jy[j] - winY, 0f);
            f.U = Along(j);
            f.F = (NearFlank(j) * 0.8f - Dorsal(j) * 0.6f).Unit();
            f.S = V3.Cross(f.F, f.U);
            f.Scale = scale * (UseStarRegaliaDefaults ? DragonCatalog.Get(_dragonStar).BodyThickRatio : 1f);
            // Tipped towards the viewer, so the ring reads as a ring.
            GearBatch b = NextBatch();
            b.Add(GearModels.Collar(code), f.Then(0f, 2f, 0f, 0f, 0.30f, 0f, 1f), 1);
            b.Draw(Target);
        }

        // Only the plates between the joints head and tail.
        private void DrawSpineArmor(int winX, int winY, int jointCount, float scale, int code, int head, int tail)
        {
            GearBatch b = NextBatch();
            float thickMult = UseStarRegaliaDefaults ? DragonCatalog.Get(_dragonStar).BodyThickRatio : 1f;
            int last = jointCount - Math.Max(5, jointCount / 5);
            // From the tail towards the head, each hoop over the one behind it.
            for (int i = last; i >= 5; i -= 2)
            {
                if (i < head || i > tail) continue;
                float t = i / (float)(jointCount - 1), a = Jang[i] * (float)(Math.PI / 180.0);
                GearFrame f = new GearFrame();
                f.O = new V3(Jx[i] - winX, Jy[i] - winY, _depth[i] - i * 0.6f);
                f.F = Along(i);
                f.U = Dorsal(i);
                f.S = NearFlank(i);
                f.Scale = scale * thickMult * (1.02f - 0.30f * t);
                V3 low = f.At(-3f, -8f, 0f);
                if ((i & 2) == 0) _lights.Shade(low.X, low.Y, 46f * f.Scale, 34f * f.Scale, a, 0.30f);
                b.Add(GearModels.SpinePlate(code), f, 0);
            }
            DrawLights();
            b.Draw(Target);
            if (head > 0) return;       // the light that plays on all of them, once
            if (code == 3 && SleepBlend < 0.5f)
            {
                // Charge jumping from crystal to crystal along the ridge.
                for (int k = 0; k < 3; k++)
                {
                    int i = 5 + 2 * (int)((Flicker(k, 40) * 0.5f + 0.5f) * Math.Max(1, (last - 9) / 2));
                    int n = Math.Min(last, i + 4);
                    PointF p = Ridge(i, 30f * scale, winX, winY), q = Ridge(n, 28f * scale, winX, winY);
                    AddBolt(p.X, p.Y, q.X, q.Y, 9f * scale, 1.2f * scale, Color.White, Color.FromArgb(70, 170, 255), 0.95f, 60 + k);
                }
                DrawLights();
            }
            else if (code == 4)
            {
                for (int k = 0; k < 4; k++)
                {
                    int i = 5 + 2 * (int)(k * (last - 5) / 8f);
                    PointF p = Ridge(i, 24f * scale, winX, winY);
                    _lights.Add(LightBatch.Disc, p.X, p.Y, 46f * scale, 40f * scale, 0f, Color.FromArgb(255, 150, 40), 0.26f + 0.12f * (float)Math.Sin(_animTime * 3.0 + k));
                }
                DrawLights();
            }
        }

        private PointF Ridge(int joint, float height, int winX, int winY)
        {
            V3 up = Dorsal(joint);
            return new PointF(Jx[joint] - winX + up.X * height, Jy[joint] - winY + up.Y * height);
        }

        // Where the legs grow and how they swing in this frame.
        private struct LegSet
        {
            public int Front, Hind;         // joints of the far legs; the near ones sit one joint further back
            public float Size, Tuck, Paddle;
        }

        // side: +1 the leg on the right side of the body, -1 the one on the left. Which of them is the near one, bigger and
        // brighter, changes gradually while the body turns. Nothing is drawn unless it grows between the joints head and tail.
        private void DrawLeg(Bitmap art, int slots, int winX, int winY, bool hind, float side, LegSet legs, int head, int tail, int armor, int claw, int clipW, int clipH)
        {
            const float Px = 0.312f;        // screen pixels per picture pixel at scale 1
            int joint = hind ? legs.Hind : legs.Front;
            if (joint < head || joint > tail) return;
            Heading way = _way[joint];
            float near = way.Nearness(side);
            bool far = near < 0.5f;
            int slot = slots + (far ? 1 : 3) + (hind ? 1 : 0);
            float farSize = (hind ? 0.78f : 0.86f) * legs.Size, nearSize = (hind ? 0.86f : 0.94f) * legs.Size;
            float scale = farSize + (nearSize - farSize) * near, surface = far ? farSize : nearSize;
            float swingDeg = legs.Tuck + (hind ? 6f - near : 0f) + legs.Paddle * (hind ? 1f - 2f * near : 2f * near - 1f);
            float lift = 0f;
            if (_homeLegs > 0.01f) swingDeg += (HomeSwing(hind, side, out lift) - swingDeg) * _homeLegs;

            V3 up = Dorsal(joint);
            float x = Jx[joint] + (Jx[joint + 1] - Jx[joint]) * near - winX - up.X * 11f * scale + (6f - 9.5f * near) * scale * way.Cos - (Loose ? way.Sin * side * 5.0f * scale : 0f);
            float y = Jy[joint] + (Jy[joint + 1] - Jy[joint]) * near - winY - up.Y * 11f * scale + (7f * near - 3.5f) * scale - lift * _homeLegs * legs.Size;
            float a = swingDeg * (float)(Math.PI / 180.0), aside = side * 9f * scale;
            GearFrame limb = TurnedFrame(x, y, a, way, 1f);

            SkinSurface s = GetSurface(slot, art, art.Width * Px * surface * ArtRatio, art.Height * Px * surface * ArtRatio);
            s.Aim(limb.F.X, limb.F.Y, -limb.U.X, -limb.U.Y);
            PremulTextureBuffer lit = s.Light(Target, _style, _animTime, 0.70f + 0.30f * near, 1f / Math.Max(0.5f, surface), slot);
            if (way.Sin == 0f || Loose)
            {
                // Keep leg artwork razor-sharp with bicubic sampling at all cloud angles, foreshortening gently around side curves.
                float fit = 1f / ArtRatio;
                float face = way.NearSide * (Loose ? 0.74f + 0.26f * Math.Abs(way.Cos) : 1f);
                float cosA = (float)Math.Cos(a), sinA = (float)Math.Sin(a);
                limb.F = new V3(cosA * face, sinA, 0f);
                limb.U = new V3(sinA * face, -cosA, 0f);
                limb.S = new V3(0f, 0f, way.NearSide);
                using (Matrix m = new Matrix(limb.F.X * fit, limb.F.Y * fit, -limb.U.X * fit, -limb.U.Y * fit, x, y))
                    Target.DrawSprite(lit, m, -lit.Width * 0.34f, -lit.Height * 0.22f);
            }
            else
            {
                float w = art.Width * Px * scale, h = art.Height * Px * scale;
                LaySolid(Relief.Of(art), limb, way, -w * 0.34f, -h * 0.22f, w, h, aside, 14);
                DrawSolid(lit, Relief.Of(art), 15, 15, w * 0.7f, new PointF(x, y), 800f * scale, clipW, clipH);
                CompositeMeshLayer();
            }

            float mirror = way.NearSide;
            Func<float, float, PointF> at = delegate(float tx, float ty)
            {
                V3 p = limb.At((tx - 92f) * Px * scale, (53f - ty) * Px * scale, aside * mirror);
                return new PointF(p.X, p.Y);
            };
            if (armor > 0 && !far)
            {
                PointF p = at(96f, 44f);
                _lights.Shade(p.X, p.Y + 10f * scale, 58f * scale, 56f * scale, 0f, 0.42f);
                DrawLights();
                GearBatch b = NextBatch();
                b.Add(GearModels.Shoulder(armor), TurnedFrame(p.X, p.Y, a * 0.6f, way, scale).Then(0f, 4f, 0f, 0.18f + 0.05f * (float)Math.Sin(_animTime * 2.0), 0f, 0f, 0.92f), 0);
                b.Draw(Target);
            }
            if (claw > 0) DrawClaws(at(203f, 190f), new PointF[] { at(150f, 214f), at(200f, 228f), at(240f, 218f), at(256f, 180f) }, scale, claw, far, slot & 15, clipW, clipH);
        }

        private void DrawWhisker(float[] x, float[] y, int winX, int winY, float scale, int code, float alpha, int seed)
        {
            DrawStrand(Smooth(x, y, WhiskerNodes, 3, winX, winY), (code > 0 ? 2.1f : 1.5f) * scale, code, alpha, seed);
        }

        private void DrawPearl(float x, float y, float r, Color glow)
        {
            if (r < 1.5f) return;
            _lights.Add(LightBatch.Disc, x, y, r * 7f, r * 7f, 0f, glow, 0.6f);
            DrawLights();
            GearBatch b = NextBatch();
            b.Add(GearModels.Pearl, GearFrame.Facing(x, y, 0f, 1f, r).Then(0f, 0f, 0f, (float)_animTime * 1.3f, 0.3f, 0f, 1f), 0);
            b.Draw(Target);
            _lights.Add(LightBatch.Star, x - r * 0.3f, y - r * 0.35f, r * 4.2f, r * 4.2f, 0f, Color.FromArgb(255, 252, 225), 0.55f + 0.25f * (float)Math.Sin(_animTime * 3.0));
            DrawLights();
        }

        // Pearls circling the chest: half of the way behind it, half in front.
        private void DrawOrbitPearls(int winX, int winY, RealmInfo realm, float scale, int jointCount, int count, bool front)
        {
            // On the nest, where it holds its neck up, they circle its shoulders instead of passing in front of its face.
            float at = 4f + _homeLegs * Math.Max(0f, jointCount * 0.26f - 1f);
            int j = (int)at;
            float cx = Jx[j] + (Jx[j + 1] - Jx[j]) * (at - j) - winX, cy = Jy[j] + (Jy[j + 1] - Jy[j]) * (at - j) - winY;
            for (int k = 0; k < count; k++)
            {
                double ph = _animTime * 1.9 + k * (Math.PI * 2.0 / count);
                float z = (float)Math.Sin(ph);
                if (z >= 0f != front) continue;
                DrawPearl(cx + (float)Math.Cos(ph) * 44f * scale, cy + (z * 26f - (float)Math.Cos(ph) * 14f) * scale, (6.2f + z * 1.5f) * scale, realm.GlowColor);
            }
        }

        private void DrawEvolution(float x, float y, float radius, float glow, RealmInfo realm)
        {
            _lights.Add(LightBatch.Disc, x, y, radius * 2.2f, radius * 2.2f, 0f, Mix(realm.PrimaryColor, Color.White, 0.5f), glow);
            _lights.Add(LightBatch.Rays, x, y, radius * 3.2f, radius * 3.2f, (float)_animTime * 0.6f, realm.PrimaryColor, glow * 1.4f);
            _lights.Add(LightBatch.Ring, x, y, radius * 3.4f * (1.2f - glow), radius * 3.4f * (1.2f - glow), 0f, Color.FromArgb(255, 236, 170), glow);
            DrawLights();
        }

        protected void DrawEvolutionBurst(float x, float y, float radius, float glow, RealmInfo realm) { DrawEvolution(x, y, radius, glow, realm); }

        // How far horns, crown and halo reach above the first joint, in pixels: name and health bar stand on top of that.
        public float HeadRoom { get; protected set; }

        protected virtual void DrawMascot(
            Graphics g, int winX, int winY, int clipW, int clipH,
            RealmInfo realm, DragonVisualLoadout gear, float scale, int jointCount,
            float speed, bool forceEyesClosed, float comboHeat)
        {
            DragonStage stage = DragonCatalog.Get(_dragonStar);
            bool own = UseStarRegaliaDefaults;      // the regalia a high star grows by itself
            float hs = GetHeadScale(scale);
            int hat = gear.HatCode > 0 ? gear.HatCode : (own ? stage.NaturalHatCode : 0);
            int armor = gear.ArmorCode > 0 ? gear.ArmorCode : (own ? stage.NaturalArmorCode : 0);
            int robe = gear.RobeCode > 0 ? gear.RobeCode : (own && _dragonStar >= 5 ? 2 : 0);
            int claw = gear.ClawCode > 0 ? gear.ClawCode : (own ? (_dragonStar >= 5 ? 4 : (_dragonStar >= 3 ? 1 : 0)) : 0);
            int eye = gear.EyeCode > 0 ? gear.EyeCode : (own && _dragonStar >= 5 ? 1 : 0);
            int halo = hat == 4 || own && stage.HaloTier >= 2 ? 2 : ((own ? stage.HaloTier >= 1 : realm.RealmIndex >= 3) ? 1 : 0);
            HeadRoom = (halo == 2 ? 102f : (halo == 1 ? 84f : (hat > 0 ? 78f : 64f))) * hs;
            int pearls = own ? stage.OrbitPearls : (realm.RealmIndex >= 7 ? 3 : (realm.RealmIndex >= 5 ? 2 : 0));
            bool jawPearl = own ? stage.HasJawPearl : realm.RealmIndex >= 3;

            int pal = Math.Max(0, Math.Min(8, gear.PaletteIdx));
            _style = SkinStyle.Get(pal);
            DragonPaletteSprites sprites = _assets.Palettes[pal];
            int slots = 16 * (pal + 1);
            bool eyesClosed = forceEyesClosed || SleepBlend > 0.45f || _blinkActiveTimer > 0f;

            bool roaring = !eyesClosed && _muzzleFlashHeat > 0.14f;
            // It carries the pearl between its open jaws. For fire or a blink/sleep it closes or swallows it.
            float pearl = jawPearl ? Range(1f - SleepBlend * 2.2f, 0f, 1f) * Range(1f - _roarLiftBlend * 2.5f, 0f, 1f) : 0f;
            bool open = roaring || !eyesClosed && pearl > 0f;
            // The neck socket of the picture stays pinned to the first joint at every angle.
            GearFrame head = HeadFrame(Jx[0] - winX, Jy[0] - winY, hs).Then(0f, 0f, 0f, 0f, roaring ? (float)Math.Sin(_animTime * 48.0) * -0.024f : 0f, 0f, 1f).Then(20f, 8.5f, 0f, 0f, 0f, 0f, 1f);
            bool turning = SpineTurning(jointCount) || Loose;

            if (_dragonEvolveGlow > 0.01f)
            {
                int c = Math.Min(jointCount - 1, 3);
                DrawEvolution(Jx[c] - winX, Jy[c] - winY, 145f * Math.Max(0.65f, scale) * (1.45f - 0.35f * _dragonEvolveGlow), _dragonEvolveGlow, realm);
            }
            if (halo > 0) DrawHalo(head.Then(-22f, 8f, 0f, 0f, 0f, 0f, 1f), halo, realm.GlowColor);
            if (robe > 0) DrawSilks(winX, winY, jointCount, scale, robe, false);
            if (pearls > 0) DrawOrbitPearls(winX, winY, realm, scale, jointCount, pearls, false);

            int frontLeg = Math.Min(jointCount - 3, Math.Max(4, (int)(jointCount * 0.26f)));
            int hindLeg = Math.Min(jointCount - 3, Math.Max(frontLeg + 4, (int)(jointCount * 0.66f)));
            float legSize = scale * (own ? 0.88f + 0.03f * _dragonStar : 1f);
            float tuck = Math.Min(28f, speed * 0.045f) * (1f - PerchBlend) + SleepBlend * 18f;
            float paddle = (float)Math.Sin(_animTime * 6.5) * (5f + Math.Min(10f, speed * 0.02f)) * (1f - SleepBlend * 0.85f);
            LegSet legs = new LegSet();
            legs.Front = frontLeg;
            legs.Hind = hindLeg;
            legs.Size = legSize;
            legs.Tuck = tuck;
            legs.Paddle = paddle;
            if (turning)
            {
                DrawGroundShadow(winX, winY, scale, jointCount);
                DrawTurningTrunk(sprites, slots, winX, winY, scale, jointCount, armor, robe, claw, legs, clipW, clipH);
                SteamFeet(winX, winY, scale, legs, jointCount);
                if (robe > 0) DrawSilks(winX, winY, jointCount, scale, robe, true);
            }
            else
            {
                float farSide = -_way[0].NearSide;
                DrawLeg(sprites.Leg, slots, winX, winY, false, farSide, legs, 0, jointCount, armor, claw, clipW, clipH);
                DrawLeg(sprites.Leg, slots, winX, winY, true, farSide, legs, 0, jointCount, armor, claw, clipW, clipH);

                RenderSeamlessBodyAndTailMesh(winX, winY, clipW, clipH, slots, sprites.BodyStrip, scale, jointCount);
                if (armor > 0) DrawSpineArmor(winX, winY, jointCount, scale, armor, 0, jointCount);
                if (robe > 0)
                {
                    DrawSilks(winX, winY, jointCount, scale, robe, true);
                    DrawCollar(winX, winY, jointCount, scale, robe);
                }

                DrawLeg(sprites.Leg, slots, winX, winY, false, -farSide, legs, 0, jointCount, armor, claw, clipW, clipH);
                DrawLeg(sprites.Leg, slots, winX, winY, true, -farSide, legs, 0, jointCount, armor, claw, clipW, clipH);
            }

            DrawWhisker(_w1x, _w1y, winX, winY, scale, gear.WhiskerCode, 0.75f, 1);

            GearFrame brow = head.Then(17f, 24f, 0f, 0.78f + 0.05f * (float)Math.Sin(_animTime * 1.1), 0.10f, -0.10f, 1.06f);
            brow.O = InFront(brow.O, winX, winY, hs);
            if (hat > 0) DrawHat(brow, hat, -1);

            Heading look = _way[0];
            V3 jaws = InFront(head.At(43f, -36f, 0f), winX, winY, hs);
            Bitmap art = open ? sprites.HeadRoar : (eyesClosed ? sprites.HeadSleep : sprites.HeadAwake);
            SkinSurface face = GetSurface(slots + (open ? 6 : (eyesClosed ? 5 : 7)), art, art.Width * 0.415f * hs * ArtRatio, art.Height * 0.415f * hs * ArtRatio);
            face.Aim(head.F.X, head.F.Y, -head.U.X, -head.U.Y);
            PremulTextureBuffer lit = face.Light(Target, _style, _animTime, 1f, 1f / Math.Max(0.5f, hs), 7);
            if (look.Sin == 0f)
            {
                float fit = 1f / ArtRatio;
                using (Matrix m = new Matrix(head.F.X * fit, head.F.Y * fit, -head.U.X * fit, -head.U.Y * fit, head.O.X, head.O.Y)) Target.DrawSprite(lit, m, -lit.Width * 0.5f, -lit.Height * 0.5f);
            }
            else
            {
                GearFrame flat = head;
                flat.Scale = 1f;
                float w = art.Width * 0.415f * hs, h = art.Height * 0.415f * hs;
                LaySolid(Relief.Of(art), flat, look, -w * 0.5f, -h * 0.5f, w, h, 0f, 24);
                DrawSolid(lit, Relief.Of(art), 25, 25, w, new PointF(Jx[0] - winX, Jy[0] - winY), 520f * hs, clipW, clipH);
                CompositeMeshLayer();
            }

            // The more the head turns its back, the more of the pearl it hides.
            pearl *= Range((look.Sin + 0.80f) / 0.35f, 0f, 1f);
            if (pearl > 0f) DrawPearl(jaws.X, jaws.Y, 8.4f * hs * pearl, realm.GlowColor);
            if (hat > 0) DrawHat(brow, hat, 1);
            if (!eyesClosed && (eye > 0 || comboHeat > 0.2f))
            {
                // From the front both eyes shine, one on each side of the head.
                for (int side = -1; side <= 1; side += 2)
                {
                    float seen = side * look.Cos + 0.45f * look.Sin;
                    if (seen <= 0.05f) continue;
                    V3 e = head.At(19f, 0.5f, 20f * side * look.NearSide);
                    DrawEye(e.X, e.Y, 5.2f * hs * Math.Min(1f, 0.35f + seen), (float)Math.Atan2(head.F.Y, head.F.X + 0.001f) + 0.30f * look.NearSide, eye, realm, speed, comboHeat, winX, winY, _eyeTrail);
                }
            }
            DrawWhisker(_w2x, _w2y, winX, winY, scale, gear.WhiskerCode, 1f, 2);

            if (pearls > 0) DrawOrbitPearls(winX, winY, realm, scale, jointCount, pearls, true);
            if (_refining)
            {
                LayFlames();        // those of the claws; everything else in the air is drawn at normal size
                return;
            }

            RenderHdrVolumetricBreathAndParticles(g, winX, winY, clipW, clipH, gear.BreathCode, scale);
        }
    }
}
