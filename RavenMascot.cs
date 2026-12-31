using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DesktopDragon3D
{
    // =========================================================================
    // BIÊN PT GROWTH TABLE (1 STAR -> 5 STARS)
    // =========================================================================
    internal sealed class RavenStage
    {
        public readonly int Star;
        public readonly long RequiredExp;   // inputs collected while it is the active mascot
        public readonly float Scale;        // body size of this star
        public readonly RealmInfo Look;

        public RavenStage(int star, long requiredExp, float scale, string name, Color primary, Color glow)
        {
            Star = star;
            RequiredExp = requiredExp;
            Scale = scale;
            Look = new RealmInfo(star - 1, star, name, 0, primary, glow, PictureRenderer.BodyPoints);
        }
    }

    internal static class RavenCatalog
    {
        public const int MaxStar = 5;

        public static readonly RavenStage[] Stages = new RavenStage[]
        {
            new RavenStage(1, 0,     0.50f, "Nha Đồng",         Color.FromArgb(150, 196, 202), Color.FromArgb(130, 214, 214)),
            new RavenStage(2, 1500,  0.62f, "Dạ Hành Khách",    Color.FromArgb(132, 206, 208), Color.FromArgb(108, 220, 214)),
            new RavenStage(3, 8000,  0.75f, "Huyền Vũ Sứ",      Color.FromArgb(112, 220, 212), Color.FromArgb(90, 226, 214)),
            new RavenStage(4, 30000, 0.88f, "Nguyệt Liêm Sứ",   Color.FromArgb(104, 232, 218), Color.FromArgb(80, 236, 220)),
            new RavenStage(5, 90000, 1.00f, "Dạ Nha Tôn Giả",   Color.FromArgb(120, 244, 228), Color.FromArgb(84, 240, 222))
        };

        public static RavenStage Get(int star) { return Stages[Math.Max(1, Math.Min(MaxStar, star)) - 1]; }

        public static int StarForExp(long exp)
        {
            int star = 1;
            while (star < MaxStar && exp >= Stages[star].RequiredExp) star++;
            return star;
        }

        public static float Progress01(long exp)
        {
            int star = StarForExp(exp);
            if (star >= MaxStar) return 1f;
            long from = Get(star).RequiredExp, to = Get(star + 1).RequiredExp;
            return Math.Max(0f, Math.Min(1f, (float)(exp - from) / (float)(to - from)));
        }

        public static float ScaleForExp(long exp)
        {
            int star = StarForExp(exp);
            if (star >= MaxStar) return Get(star).Scale;
            float a = Get(star).Scale, b = Get(star + 1).Scale;
            return a + (b - a) * 0.55f * Progress01(exp);
        }
    }

    // =========================================================================
    // HIS OWN MOVES. The numbers mean the same as in WukongMoves.cs.
    // =========================================================================
    internal static class RavenMoves
    {
        private const string Float = "zero PY=2 YAW=8 PITCH=2 BEND=3 TWIST=4 HYAW=-8 HPITCH=2 HX=24 HY=230 HZ=74 ST=-19 SP=10 SA=14 GR=-34 LX=26 LY=214 LZ=-60 RX=-20 RY=12 RZ=15 RP=44 RT=12 FX=20 FY=40 FZ=-15 FP=36 FT=6 KR=10 KL=8 ER=28 EL=34 OPEN=26";
        private const string Glide = "zero PY=-14 PX=8 YAW=4 PITCH=32 BEND=15 TWIST=-6 HYAW=-2 HPITCH=-36 HX=-26 HY=228 HZ=64 ST=-74 SP=6 SA=2 GR=-34 LX=34 LY=222 LZ=-78 RX=-104 RY=66 RZ=14 RP=66 RT=6 FX=-74 FY=34 FZ=-13 FP=60 FT=4 KR=8 KL=8 ER=34 EL=40 OPEN=18";

        // He hangs in the air, one knee drawn up, and rises and sinks with his breath.
        public static readonly WukongClip Hover = new WukongClip("hover", true, -1f, -1f,
            "0 " + Float + "; 1.2 PY=9 BEND=1 HY=237 ST=-22 LY=222 LX=22 FY=46 RY=18 RP=50 HYAW=-3 SIDE=2; 2.4 PY=1 BEND=5 HY=228 ST=-16 LY=210 LX=30 FY=38 RY=10 RP=42 HYAW=-13 SIDE=-1; 3.6 PY=8 BEND=2 HY=236 ST=-21 LY=220 LX=25 FY=45 RY=17 RP=48 HYAW=-9 HPITCH=6 SIDE=-2; 4.8 " + Float);
        // Face down through the air, legs and glaive behind him.
        public static readonly WukongClip Soar = new WukongClip("soar", true, -1f, -1f,
            "0 " + Glide + "; 0.55 PY=-7 BEND=12 HY=234 ST=-78 LY=230 LZ=-84 RY=74 FY=26; 1.1 PY=-16 BEND=17 HY=226 ST=-71 LX=40 LZ=-72 RY=60 FY=42; 1.7 " + Glide);

        // A bird that looks at something: the head tips over in short quick turns.
        public static readonly WukongClip Tilt = new WukongClip("tilt", false, -1f, 2.3f,
            "0 " + Float + "; 0.12! HROLL=24 HYAW=4 HPITCH=6; 0.75! HROLL=25 HYAW=5; 0.86! HROLL=-20 HYAW=-24 HPITCH=2; 1.45! HROLL=-21 HYAW=-25; 1.56! HROLL=8 HYAW=20 HPITCH=12; 2.05! HROLL=8 HYAW=21; 2.3 " + Float + "; 2.45 " + Float);
        // Spreads his arms so that the coat opens like wings.
        public static readonly WukongClip Wings = new WukongClip("wings", false, -1f, 2.5f,
            "0 " + Float + "; 0.35 PY=-14 BEND=18 HPITCH=-10 LX=40 LY=232 LZ=-20 HX=44 HY=240 HZ=30; 0.8 PY=26 BEND=-10 PITCH=-4 HPITCH=16 LX=-14 LY=326 LZ=-128 HX=-14 HY=300 HZ=122 ST=48 SP=78 FY=70 RY=30; 1.5! PY=30 BEND=-12 LY=336 LZ=-130 HY=306; 2.1 PY=4 BEND=4 LX=16 LY=240 LZ=-90; 2.5 " + Float + "; 2.65 " + Float);
        // Lets the moon turn slowly in front of him and catches it.
        public static readonly WukongClip Turning = new WukongClip("turning", false, -1f, 2.3f,
            "0 " + Float + "; 0.3 HX=60 HY=262 HZ=36 ST=20 GR=0 SP=6 SA=0 TWIST=8 LX=16 LY=240 LZ=-72; 0.75 ST=180 HY=272 HZ=26; 1.2 ST=330 HX=62 HY=278; 1.55 ST=480 HY=270 HZ=34; 1.8! ST=385 GR=-30 HX=66 HY=284 PY=-6 BEND=8; 2.25 " + Float + " ST=341; 2.4 " + Float + " ST=341");
        // Bows, one hand on his chest.
        public static readonly WukongClip Bow = new WukongClip("bow", false, -1f, 2.1f,
            "0 " + Float + "; 0.4 LX=34 LY=300 LZ=-6 EL=60 BEND=8; 0.85! BEND=38 PITCH=14 HPITCH=14 LX=52 LY=262 LZ=0 PY=-10 HX=6 HY=226 HZ=76; 1.4! BEND=39 PITCH=14; 1.9 BEND=4 PITCH=2 LX=30 LY=250 LZ=-40; 2.15 " + Float + "; 2.3 " + Float);

        public static readonly WukongClip[] Fidgets = new WukongClip[] { Tilt, Wings, Turning, Bow };
    }

    // =========================================================================
    // BIÊN PT RENDERER: the joints, the flight and the blows of WukongRenderer with a body, moves and light of his own.
    // =========================================================================
    internal sealed class RavenRenderer : WukongRenderer
    {
        private static readonly Color MoonLight = Color.FromArgb(84, 240, 222);

        private sealed class Plume { public float X, Y, VX, VY, Life, Full, Turn, Spin, Size; public int Seed; }

        private readonly RavenBody _raven;
        private readonly List<Plume> _plumes = new List<Plume>();
        private readonly List<LoosePlume> _loose = new List<LoosePlume>();
        private float _shed;
        private int _seeds;

        public RavenRenderer(DragonAssetBundle assets) : base(assets)
        {
            _raven = new RavenBody(_body);
            _actor.First = RavenMoves.Hover;
        }

        public override MascotKind Kind { get { return MascotKind.Raven; } }
        protected override float TopY { get { return _star >= 4 ? 0.06f : 0.09f; } }
        protected override RectangleF FlightArea { get { return RectangleF.FromLTRB(-0.04f, 0.00f, 1.06f, 1.06f); } }
        protected override RectangleF BodyArea { get { return RectangleF.FromLTRB(0.17f, 0.10f, 0.83f, 0.956f); } }
        public override float RestingHeight { get { return 0.66f * FramePx; } }

        protected override WukongClip RideMove { get { return RavenMoves.Hover; } }
        protected override WukongClip FlyMove { get { return RavenMoves.Soar; } }
        protected override WukongClip[] FidgetMoves { get { return RavenMoves.Fidgets; } }

        protected override WukongClip BlowFor(MascotSkill skill)
        {
            switch (skill.Shape)
            {
                case SkillShape.Bolt: return WukongMoves.Sweep;
                case SkillShape.Dash: return WukongMoves.Thrust;
                case SkillShape.Blast: return WukongMoves.Plant;
                case SkillShape.Aura: return WukongMoves.Rise;
                default: return WukongMoves.Round;
            }
        }

        // His own light is that of the moon; what is bought in the shop changes it.
        protected override Color Tint(int breathCode) { return breathCode == 0 ? MoonLight : ElementColour(breathCode); }

        public override void ResetPose(float x, float y)
        {
            base.ResetPose(x, y);
            _plumes.Clear();
            _loose.Clear();
            _shed = 0f;
        }

        // ---------------------------------------------------------------- cloth and loose feathers

        protected override void ResetCloth() { if (_raven != null) _raven.ResetCloth(); }

        protected override void StepCloth(float dt, V3 way, V3 push, double t, float rush)
        {
            _raven.StepCloth(dt, way, push, t, rush);
            for (int i = _plumes.Count - 1; i >= 0; i--)
            {
                Plume p = _plumes[i];
                p.Life -= dt;
                if (p.Life <= 0f) { _plumes.RemoveAt(i); continue; }
                p.X += p.VX * dt + (float)Math.Sin(p.Life * 5.0 + p.Seed) * 0.10f * _side * dt;
                p.Y += p.VY * dt;
                p.VX -= p.VX * Math.Min(1f, dt * 2.4f);
                p.VY += (0.13f * _side - p.VY) * Math.Min(1f, dt * 2.0f);
                p.Turn += p.Spin * dt;
            }
            if (dt <= 0f) return;
            _shed += dt * ((_star >= 2 ? 0.45f : 0.2f) + 7f * rush * rush);
            if (_shed < 1f) return;
            _shed = 0f;
            if (_plumes.Count >= 16) return;
            // From somewhere at the hem of the coat.
            Plume f = new Plume();
            V3 from = OnScreen(_body.Pelvis.At(-34f, 20f + 110f * (float)_rng.NextDouble(), 60f * (float)_rng.NextDouble() - 30f), Jx[0], Jy[0]);
            f.X = from.X; f.Y = from.Y;
            f.VX = _velX * 0.30f - FacingSign * (20f + 160f * rush) * _side / FramePx;
            f.VY = _velY * 0.25f + (float)(_rng.NextDouble() - 0.6) * 0.25f * _side;
            f.Full = f.Life = 0.9f + 0.8f * (float)_rng.NextDouble();
            f.Turn = 6.28f * (float)_rng.NextDouble();
            f.Spin = ((float)_rng.NextDouble() - 0.5f) * 5f;
            f.Size = 20f + 13f * (float)_rng.NextDouble();
            f.Seed = _seeds++;
            _plumes.Add(f);
        }

        private void PlaceLoose()
        {
            _loose.Clear();
            float k = _side / Side, ground = (GroundY - JointY + CloudBob) * _side;
            foreach (Plume p in _plumes)
            {
                float left = p.Life / p.Full, roll = p.Turn * 1.3f + p.Seed;
                LoosePlume f = new LoosePlume();
                f.At = new V3((p.X - Jx[0]) / k, (p.Y - Jy[0] - ground) / k, (p.Seed & 1) == 0 ? 60f : -90f);
                f.Along = new V3((float)Math.Cos(p.Turn), (float)Math.Sin(p.Turn), 0.3f * (float)Math.Sin(roll)).Unit();
                V3 flat = V3.Cross(f.Along, new V3(0f, 0f, 1f)).Unit();
                f.Wide = (flat * (float)Math.Cos(roll) + new V3(0f, 0f, 1f) * (float)Math.Sin(roll)).Unit();
                f.Long = p.Size;
                f.Left = Math.Min(1f, left * 2.5f);
                _loose.Add(f);
            }
            // At four stars and more some of them always circle around his feet.
            int ring = _ride > 0.05f ? (_star >= 5 ? 9 : _star >= 4 ? 6 : 0) : 0;
            for (int i = 0; i < ring; i++)
            {
                float a = (float)(_animTime * (0.9 + 0.8 * _rush)) + i * 6.2832f / ring, high = 14f * (float)Math.Sin(_animTime * 1.6 + i * 1.9), wide = (92f + 10f * (i % 3)) * Smooth(0f, 1f, _ride);
                LoosePlume f = new LoosePlume();
                f.At = new V3((float)Math.Cos(a) * wide, -2f - high + 24f * (float)Math.Sin(a) * 0.4f, (float)Math.Sin(a) * wide * 0.8f);
                f.Along = new V3(-(float)Math.Sin(a), 0.25f * (float)Math.Cos(_animTime * 1.6 + i * 1.9), (float)Math.Cos(a) * 0.8f).Unit();
                f.Wide = (new V3(0f, -1f, 0f) + new V3((float)Math.Cos(a), 0f, (float)Math.Sin(a)) * 0.6f).Unit();
                f.Long = 25f;
                f.Left = Smooth(0f, 1f, _ride);
                _loose.Add(f);
            }
        }

        // ---------------------------------------------------------------- drawing

        protected override void DrawFigure(float k, float x0, float y0)
        {
            float x = x0, y = y0 - (GroundY - JointY + CloudBob) * _side;
            if (_star >= 4) DrawMoon(x, y);
            PlaceLoose();
            // The blade leads whichever way the glaive swings.
            float th = _pose[WukongPose.ST] * 0.0174533f, sp = _pose[WukongPose.SP] * 0.0174533f;
            V3 ahead = _body.Root.F * (float)Math.Cos(sp) + _body.Root.S * (float)Math.Sin(sp);
            _raven.Draw(_batch, RavenSkins.Get(_star), k, x0, y0, ahead * (float)Math.Cos(th) - _body.Root.U * (float)Math.Sin(th), _shut, _loose);
        }

        // Behind his back a pale moon that never quite closes.
        private void DrawMoon(float x, float y)
        {
            V3 at = OnScreen(_body.Chest.At(-60f, 26f, 0f), x, y);
            float power = (_star >= 5 ? 1f : 0.62f) * (1f - 0.75f * SleepBlend), r = (_star >= 5 ? 0.255f : 0.215f) * _side, breath = 1f + 0.02f * (float)Math.Sin(_animTime * 1.4);
            r *= breath;
            Color c = Tint(0);
            _lights.Add(LightBatch.Disc, at.X, at.Y, r * 3.3f, r * 3.3f, 0f, c, 0.30f * power);
            if (_star >= 5) _lights.Add(LightBatch.Rays, at.X, at.Y, r * 3.7f, r * 3.7f, (float)(_animTime * 0.10), c, 0.30f * power);
            const int N = 25;
            PointF[] arc = new PointF[N];
            float[] thick = new float[N];
            float turn = (float)(-0.9 + 0.12 * Math.Sin(_animTime * 0.5));
            for (int i = 0; i < N; i++)
            {
                float s = i / (N - 1f), a = turn + 0.75f + s * 4.78f, full = (float)Math.Sin(s * Math.PI);
                arc[i] = new PointF(at.X + (float)Math.Cos(a) * r * (1f - 0.07f * full), at.Y + (float)Math.Sin(a) * r * (1f - 0.07f * full));
                thick[i] = 0.3f + 0.034f * _side * full * full;
            }
            _lights.Beam(arc, thick, Color.FromArgb(226, 255, 250), c, 0.62f * power);
            if (_star >= 5)
                for (int i = 0; i < 7; i++)
                {
                    float a = (float)(_animTime * 0.35) + i * 0.8976f, far = r * 1.20f;
                    _lights.Add(LightBatch.Star, at.X + (float)Math.Cos(a) * far, at.Y + (float)Math.Sin(a) * far, 0.075f * _side, 0.075f * _side, a, Color.FromArgb(214, 255, 248), 0.55f + 0.25f * (float)Math.Sin(_animTime * 2.4 + i * 2.1));
                }
            DrawLights();
        }

        // Dark mist instead of a cloud.
        protected override void DrawCloudBehind(float x, float y, float grown, RealmInfo realm)
        {
            Color c = Tint(0);
            foreach (CloudBank bank in new CloudBank[] { _cloudBack, _cloudFront })
            {
                bank.Begin();
                bank.Shade = Color.FromArgb(10, 24, 32);
                bank.Body = Color.FromArgb(26, 58, 68);
                bank.Light = Color.FromArgb(112, 190, 192);
                bank.Glow = c;
            }
            V3 seat = CloudAt(0.5f, 1.00f, 0f, x, y);
            _cloudMiddle = seat.Y;
            _cloudTall = 0.09f * _side;
            _lights.Add(LightBatch.Disc, seat.X, seat.Y + 0.01f * _side, 0.80f * _side * grown, 0.26f * _side * grown, 0f, c, 0.30f * grown);
            _lights.Add(LightBatch.Ring, seat.X, seat.Y + 0.005f * _side, 0.52f * _side * grown, 0.135f * _side * grown, 0f, c, 0.55f * grown * (1f - 0.6f * _rush));
            DrawLights();
            if (grown <= 0.01f) return;
            float longer = 1f + 0.7f * _rush;
            for (int i = 0; i < 22; i++)
            {
                // Thin and wide, one running into the other.
                float ring = i < 15 ? 0.165f : 0.075f, a = i * (i < 15 ? 0.4189f : 0.8976f) + _drift * (0.8f + 0.12f * Hash(i, 3)), dx = ring * (float)Math.Cos(a), z = ring * 0.55f * (float)Math.Sin(a), size = (0.052f + 0.016f * Hash(i, 1)) * grown;
                if (dx < 0f) dx *= longer;
                V3 at = CloudAt(0.5f + dx, 0.985f + 0.010f * (float)Math.Sin(_animTime * 1.7 + i * 2.0), z, x, y);
                (z > 0.03f ? _cloudFront : _cloudBack).Add(at.X, at.Y, at.Z * 0.4f, size * _side, 0.34f * grown * (1f - 0.45f * _rush), 0.75f, 90 + i);
            }
            _cloudBack.Lay(Target, _cloudMiddle, _cloudTall, _side > 230f);
        }

        // The light of his eyes on what is around them.
        protected override void DrawEyes(float x, float y)
        {
            if (_shut) return;
            Color c = Tint(0);
            float pulse = 0.85f + 0.15f * (float)Math.Sin(_animTime * 2.6);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                GearFrame e = _raven.EyeFrame(sd);
                if (e.F.Z < 0.12f) continue;
                V3 at = OnScreen(e.O, x, y);
                float seen = Math.Min(1f, e.F.Z + 0.25f), r = 0.050f * _side * (0.8f + 0.06f * _star);
                _lights.Add(LightBatch.Disc, at.X, at.Y, r * 1.9f, r * 1.4f, 0f, c, 0.62f * pulse * seen);
                // Fast through the air they leave a line of light.
                if (_rush > 0.35f && _star >= 3)
                {
                    float back = Way.Cos * _side * 0.16f * (_rush - 0.25f);
                    _lights.Beam(new PointF[] { new PointF(at.X, at.Y), new PointF(at.X - back * 0.5f, at.Y - 0.004f * _side), new PointF(at.X - back, at.Y - 0.012f * _side) }, new float[] { 0.0065f * _side, 0.0035f * _side, 0.2f }, Color.FromArgb(220, 255, 250), c, 0.55f * seen * (_rush - 0.2f));
                }
            }
            if (_star >= 5 && !_body.HideStaff)
            {
                V3 at = OnScreen(_raven.MoonAt, x, y);
                _lights.Add(LightBatch.Disc, at.X, at.Y, 0.24f * _side, 0.24f * _side, 0f, c, 0.34f * pulse);
            }
            DrawLights();
        }

        // ---------------------------------------------------------------- pictures for cards and lists, taken with the figure itself

        public static Bitmap MakePortrait(DragonAssetBundle assets, int star) { return Take(assets, star, 360, 0.93f, 180f, 200f); }
        public static Bitmap MakeFace(DragonAssetBundle assets, int star) { return Take(assets, star, 200, 1.75f, 84f, 296f); }

        private static Bitmap Take(DragonAssetBundle assets, int star, int size, float scale, float x, float y)
        {
            Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            using (RavenRenderer r = new RavenRenderer(assets))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                RealmInfo look = RavenCatalog.Get(star).Look;
                DragonVisualLoadout gear = new DragonVisualLoadout();
                r.FormStar = star;
                r.FacingSign = 1f;
                r.ResetPose(x, y);
                r.PoseForPicture(RavenMoves.Hover, 0.6f, 70, scale, 90f, look, gear);
                r.RenderDragon(g, 0, 0, size, size, look, gear, scale, look.SpineCount, 0f, false, 0f);
            }
            return b;
        }
    }
}
