using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopDragon3D
{
    // =========================================================================
    // QUỶ VƯƠNG GROWTH TABLE (1 STAR -> 5 STARS)
    // =========================================================================
    internal sealed class DemonStage
    {
        public readonly int Star;
        public readonly long RequiredExp;   // inputs collected while it is the active mascot
        public readonly float Scale;        // body size of this star
        public readonly RealmInfo Look;

        public DemonStage(int star, long requiredExp, float scale, string name, Color primary, Color glow)
        {
            Star = star;
            RequiredExp = requiredExp;
            Scale = scale;
            Look = new RealmInfo(star - 1, star, name, 0, primary, glow, PictureRenderer.BodyPoints);
        }
    }

    internal static class DemonCatalog
    {
        public const int MaxStar = 5;

        public static readonly DemonStage[] Stages = new DemonStage[]
        {
            new DemonStage(1, 0,     0.50f, "Phàm Nhân",     Color.FromArgb(186, 178, 196), Color.FromArgb(168, 160, 186)),
            new DemonStage(2, 1500,  0.62f, "Thợ Săn",       Color.FromArgb(118, 156, 240), Color.FromArgb(92, 140, 250)),
            new DemonStage(3, 8000,  0.75f, "Ảnh Sát",       Color.FromArgb(142, 132, 244), Color.FromArgb(122, 112, 250)),
            new DemonStage(4, 30000, 0.88f, "Dạ Quỷ",        Color.FromArgb(160, 124, 250), Color.FromArgb(142, 98, 255)),
            new DemonStage(5, 90000, 1.00f, "Quỷ Vương",     Color.FromArgb(198, 132, 255), Color.FromArgb(176, 78, 255))
        };

        public static DemonStage Get(int star) { return Stages[Math.Max(1, Math.Min(MaxStar, star)) - 1]; }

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
    // HIS OWN MOVES. The numbers mean the same as in WukongMoves.cs; ST, SP and SA turn the dagger in his right hand, the one in the
    // left hand follows that arm.
    // =========================================================================
    internal static class DemonMoves
    {
        private const string Float = "zero PY=8 YAW=0 PITCH=-1 BEND=1 TWIST=0 HYAW=0 HPITCH=1 HX=10 HY=216 HZ=94 ST=136 SP=58 SA=0 LX=12 LY=216 LZ=-94 RX=4 RY=2 RZ=20 RP=50 RT=12 FX=-14 FY=42 FZ=-24 FP=58 FT=10 KR=8 KL=10 ER=40 EL=40 OPEN=42";
        private const string Glide = "zero PY=-12 PX=8 YAW=4 PITCH=38 BEND=13 TWIST=-4 HYAW=-2 HPITCH=-40 HX=-54 HY=250 HZ=72 ST=-104 SP=-6 SA=0 LX=-46 LY=246 LZ=-76 RX=-104 RY=74 RZ=14 RP=64 RT=6 FX=-70 FY=40 FZ=-13 FP=58 FT=4 KR=8 KL=8 ER=34 EL=34 OPEN=18";
        // Low, one foot ahead, one blade before his chest and one behind.
        private const string Stance = "zero PY=-34 YAW=10 PITCH=8 BEND=12 TWIST=10 HYAW=-16 HPITCH=-8 HX=30 HY=276 HZ=52 ST=64 SP=-16 SA=0 LX=64 LY=296 LZ=-30 RX=-52 RZ=26 RT=36 FX=44 FZ=-22 FT=6 KR=26 KL=12 ER=36 EL=30 OPEN=18";

        public static readonly WukongClip Hover = new WukongClip("d-hover", true, -1f, -1f,
            "0 " + Float + "; 1.3 PY=15 BEND=-1 HY=223 HZ=98 ST=132 LY=224 LZ=-98 LX=9 FY=49 RY=8 RP=55 HYAW=4 SIDE=2; 2.6 PY=7 BEND=3 HY=214 HZ=93 ST=139 LY=213 LZ=-92 LX=15 FY=40 RY=1 RP=48 HYAW=-5 SIDE=-1; 3.9 PY=14 BEND=0 HY=222 HZ=97 ST=133 LY=222 LZ=-97 LX=11 FY=47 RY=7 RP=53 HYAW=-1 HPITCH=4 SIDE=-2; 5.2 " + Float);
        // Leaning far forward, both arms and blades behind him.
        public static readonly WukongClip Soar = new WukongClip("d-soar", true, -1f, -1f,
            "0 " + Glide + "; 0.5 PY=-6 BEND=11 HY=257 ST=-108 LY=253 LZ=-82 RY=82 FY=32; 1.0 PY=-14 BEND=15 HY=246 ST=-101 LX=-52 LZ=-72 RY=68 FY=46; 1.6 " + Glide);
        public static readonly WukongClip Ready = new WukongClip("d-ready", true, -1f, -1f,
            "0 " + Stance + "; 0.6 PY=-28 BEND=9 HY=282 ST=61 LY=301 HYAW=-13 TWIST=8; 1.2 PY=-36 BEND=13 HY=274 ST=66 LY=294 HYAW=-18 TWIST=12; 1.8 " + Stance);

        // Lets the dagger turn around his hand and catches it.
        public static readonly WukongClip Twirl = new WukongClip("d-twirl", false, -1f, 2.0f,
            "0 " + Float + "; 0.28 HX=52 HY=268 HZ=50 ST=60 SP=6 TWIST=6; 0.46 ST=240 HY=276; 0.62 ST=420 HX=56 HY=280; 0.80 ST=600 HY=274; 1.0 ST=780 HY=278 HX=58; 1.35! ST=790 HYAW=-14 HPITCH=6; 1.95 " + Float + " ST=842; 2.1 " + Float + " ST=842");
        // Raises his left hand: what lies in the shadow rises with it.
        public static readonly WukongClip Summon = new WukongClip("d-summon", false, -1f, 2.7f,
            "0 " + Float + "; 0.4 LX=44 LY=236 LZ=-54 BEND=8 HPITCH=10 PY=-4; 1.0 LX=66 LY=326 LZ=-58 EL=44 BEND=-6 HPITCH=-8 PY=18 HYAW=4 TWIST=-6; 1.8! LX=68 LY=334 LZ=-60 PY=22 HPITCH=-10; 2.3 LX=44 LY=270 LZ=-60 PY=8; 2.75 " + Float + "; 2.9 " + Float);
        // Turns his head and loosens his neck.
        public static readonly WukongClip Loosen = new WukongClip("d-loosen", false, -1f, 2.3f,
            "0 " + Float + "; 0.4! HROLL=20 HYAW=6 HPITCH=4; 0.75 HROLL=20; 1.15! HROLL=-20 HYAW=-16 HPITCH=4; 1.5 HROLL=-19; 1.9 HROLL=0 HYAW=16 HPITCH=-6; 2.35 " + Float + "; 2.5 " + Float);
        // Crosses both blades before his face.
        public static readonly WukongClip Cross = new WukongClip("d-cross", false, -1f, 2.1f,
            "0 " + Float + "; 0.35 HX=58 HY=322 HZ=-4 ST=18 SP=60 SA=-34 LX=66 LY=318 LZ=8 EL=54 ER=54 BEND=8 HPITCH=6 PY=-8; 0.55! HX=60 HY=330 HZ=-8 LY=326; 1.45! HX=62 HY=332 PY=-6; 1.62 HX=60 HY=262 HZ=92 ST=100 SP=40 SA=0 LX=60 LY=262 LZ=-92 BEND=0 HPITCH=-6 PY=6; 2.1 " + Float + "; 2.25 " + Float);

        public static readonly WukongClip[] Fidgets = new WukongClip[] { Twirl, Summon, Loosen, Cross };

        // ---- blows, quick ones: one hand after the other.

        // The right blade from outside across to the left.
        public static readonly WukongClip Slash = new WukongClip("d-slash", false, 0.17f, 0.27f,
            "0 " + Stance + "; 0.08 HX=-26 HY=300 HZ=106 ST=70 SP=140 TWIST=44 YAW=16 PY=-40 HYAW=-44 LX=48 LY=270 LZ=-44; 0.13 HX=74 HY=296 HZ=92 ST=84 SP=58 TWIST=18; 0.17 HX=118 HY=284 HZ=20 ST=90 SP=-6 TWIST=-14 PX=18 HYAW=4 PY=-46; 0.22 HX=88 HY=268 HZ=-48 ST=96 SP=-76 TWIST=-36 YAW=-8 HYAW=26 LX=-20 LY=258 LZ=-86; 0.30 HX=52 HY=262 HZ=-66 SP=-110 TWIST=-42; 0.46 " + Stance + "; 0.54 " + Stance);
        // The left one back the other way, upwards.
        public static readonly WukongClip Back = new WukongClip("d-back", false, 0.17f, 0.27f,
            "0 " + Stance + "; 0.08 LX=30 LY=240 LZ=46 TWIST=36 PY=-54 BEND=20 HYAW=-34 HX=-14 HY=268 HZ=88 ST=118 SP=30; 0.13 LX=92 LY=268 LZ=10 TWIST=12; 0.17 LX=116 LY=306 LZ=-34 TWIST=-14 PY=-30 PX=16 BEND=4 HYAW=2; 0.23 LX=70 LY=372 LZ=-92 TWIST=-38 BEND=-6 PY=-14 HYAW=26; 0.32 LX=24 LY=370 LZ=-118 TWIST=-40; 0.48 " + Stance + "; 0.56 " + Stance);
        // Straight ahead with the right one, the whole body behind it.
        public static readonly WukongClip Stab = new WukongClip("d-stab", false, 0.16f, 0.29f,
            "0 " + Stance + "; 0.08 HX=-30 HY=282 HZ=56 ST=88 SP=0 TWIST=38 YAW=16 PX=-20 PY=-44 BEND=6 HYAW=-40; 0.12 HX=50 HY=290 HZ=48 TWIST=16; 0.16 HX=186 HY=292 HZ=12 ST=92 TWIST=-22 YAW=2 PX=42 PY=-64 PITCH=14 BEND=12 HYAW=10 HPITCH=-16 FX=92 RX=-70 RP=18 RY=6 LX=-54 LY=290 LZ=-92; 0.26 HX=188 PX=44; 0.36 HX=104 HY=284 HZ=34 PX=18 PY=-48 TWIST=0 RP=0 RY=0; 0.52 " + Stance + "; 0.60 " + Stance);
        // Both blades down from above, crossing.
        public static readonly WukongClip Cut = new WukongClip("d-cut", false, 0.20f, 0.34f,
            "0 " + Stance + "; 0.10 HX=-4 HY=410 HZ=74 ST=-40 SP=20 LX=0 LY=410 LZ=-74 PY=-10 BEND=-14 PITCH=-6 HPITCH=6 AIR=14 FY=16; 0.15 HX=70 HY=386 HZ=50 ST=20 LX=74 LY=386 LZ=-50; 0.20 HX=118 HY=280 HZ=-6 ST=96 SP=-20 LX=120 LY=276 LZ=8 PY=-56 PX=18 BEND=28 PITCH=12 HPITCH=-20 AIR=0 FY=0 FX=62; 0.27 HX=72 HY=214 HZ=-44 ST=134 SP=-40 LX=76 LY=212 LZ=46 PY=-66 BEND=32; 0.36 PY=-62; 0.54 " + Stance + "; 0.62 " + Stance);
        // Once around himself, both arms out: ends a series.
        public static readonly WukongClip Spin = new WukongClip("d-spin", false, 0.30f, 0.54f,
            "0 " + Stance + "; 0.11 HX=-20 HY=280 HZ=100 ST=88 SP=120 LX=40 LY=280 LZ=40 TWIST=40 PY=-58 BEND=14 HYAW=-36; 0.21 HX=30 HY=296 HZ=128 ST=90 SP=80 LX=10 LY=300 LZ=-128 TWIST=8 TURN=-90 AIR=18 PY=-36 BEND=4 HYAW=-6; 0.30 HX=16 HY=300 HZ=134 SP=86 TURN=-210 AIR=34 FX=26 FY=26 RX=-18 RY=34; 0.40 TURN=-320 AIR=18 FY=10 RY=14; 0.48 HX=70 HY=262 HZ=70 SP=30 LX=66 LY=262 LZ=-70 TURN=-360 AIR=0 PY=-68 BEND=22 FX=48 FY=0 RX=-50 RY=0 HPITCH=-14; 0.60 PY=-60; 0.76 " + Stance + " TURN=-360; 0.84 " + Stance + " TURN=-360");

        public static readonly WukongClip[] Blows = new WukongClip[] { Slash, Back, Stab, Cut, Spin };

        // ---- skills

        // Throws his shadow out of the ground: down on one knee, one blade in the earth.
        public static readonly WukongClip Reign = new WukongClip("d-reign", false, 0.34f, 0.62f,
            "0 " + Stance + "; 0.14 AIR=70 PY=-4 BEND=-10 PITCH=-4 HPITCH=8 HX=20 HY=420 HZ=30 ST=170 SP=0 LX=10 LY=300 LZ=-104 RX=-30 RY=30 RP=26 FX=26 FY=46 FP=16; 0.24 AIR=64 HY=424; 0.34 AIR=0 PY=-104 PX=4 BEND=34 PITCH=16 HPITCH=-30 HX=72 HY=172 HZ=20 ST=178 LX=-34 LY=276 LZ=-104 RX=-62 RY=4 RP=40 FX=48 FY=0 FP=0 KR=20 KL=26; 0.56! PY=-100 BEND=30; 0.74 PY=-60 HX=50 HY=230; 0.92 " + Stance + "; 1.0 " + Stance);
        // Opens both arms, the shadow closes around him.
        public static readonly WukongClip Veil = new WukongClip("d-veil", false, 0.24f, 0.50f,
            "0 " + Stance + "; 0.12 HX=50 HY=290 HZ=-14 ST=20 SP=50 SA=-20 LX=56 LY=286 LZ=16 BEND=22 PY=-50 HPITCH=8; 0.24 HX=10 HY=300 HZ=126 ST=96 SP=70 SA=0 LX=6 LY=300 LZ=-126 BEND=-12 PITCH=-4 PY=-12 HPITCH=-14 AIR=8; 0.44! HY=306 LY=306 PY=-8 AIR=10; 0.70 " + Stance + "; 0.78 " + Stance);
    }

    // =========================================================================
    // QUỶ VƯƠNG RENDERER: the joints, the flight and the blows of WukongRenderer with a body, moves and light of his own.
    // =========================================================================
    internal sealed class DemonRenderer : WukongRenderer
    {
        private readonly DemonBody _demon;
        private float _shout;                       // seconds he still opens his mouth
        private bool _portrait;                     // for a card: nothing flies across him

        public DemonRenderer(DragonAssetBundle assets) : base(assets)
        {
            _demon = new DemonBody(_body);
            _actor.First = DemonMoves.Hover;
        }

        public override MascotKind Kind { get { return MascotKind.Demon; } }
        protected override float TopY { get { return 0.10f; } }
        protected override RectangleF FlightArea { get { return RectangleF.FromLTRB(0.02f, 0.05f, 1.00f, 1.06f); } }
        protected override RectangleF BodyArea { get { return RectangleF.FromLTRB(0.18f, 0.11f, 0.82f, 0.956f); } }
        public override float RestingHeight { get { return 0.64f * FramePx; } }

        protected override WukongClip RideMove { get { return DemonMoves.Hover; } }
        protected override WukongClip FlyMove { get { return DemonMoves.Soar; } }
        protected override WukongClip GuardMove { get { return DemonMoves.Ready; } }
        protected override WukongClip[] FidgetMoves { get { return DemonMoves.Fidgets; } }
        protected override WukongClip[] BlowMoves { get { return DemonMoves.Blows; } }
        protected override bool Whirls { get { return false; } }

        protected override WukongClip BlowFor(MascotSkill skill)
        {
            _shout = 0.55f;
            switch (skill.Shape)
            {
                case SkillShape.Bolt: return DemonMoves.Cut;
                case SkillShape.Dash: return DemonMoves.Stab;
                case SkillShape.Blast: return DemonMoves.Reign;
                case SkillShape.Aura: return DemonMoves.Veil;
                default: return DemonMoves.Spin;
            }
        }

        // What the light of a blow looks like is known for the blows of the staff.
        protected override WukongClip Like(WukongClip blow)
        {
            return blow == DemonMoves.Slash ? WukongMoves.Sweep : blow == DemonMoves.Back ? WukongMoves.Rise : blow == DemonMoves.Stab ? WukongMoves.Thrust
                : blow == DemonMoves.Spin ? WukongMoves.Round : blow == DemonMoves.Cut || blow == DemonMoves.Reign ? WukongMoves.Smash : blow;
        }

        protected override int Leading(WukongClip blow) { return blow == DemonMoves.Back && _demon.Daggers > 1 ? 1 : 0; }

        // Moves that were drawn for a staff: the same with a short blade in each hand.
        protected override void Rework(float[] pose)
        {
            pose[WukongPose.ONL] = 0f;
            pose[WukongPose.SLEN] = 0.34f;
            pose[WukongPose.GR] = -44f;
        }

        protected override float HeadKept { get { return 0.05f; } }     // his face is what one wants to see
        protected override bool OpensWhole { get { return true; } }

        protected override V3 BladeEnd(int side) { return _demon.Tip(side); }
        protected override V3 BladeRoot(int side) { return _demon.Hand(side); }
        protected override bool TwoBlades { get { return true; } }

        // His own light is violet, blue in his younger days; what is bought in the shop changes it.
        protected override Color Tint(int breathCode)
        {
            if (breathCode != 0) return ElementColour(breathCode);
            return DemonCatalog.Get(_star).Look.GlowColor;
        }

        protected override void ResetCloth() { if (_demon != null) _demon.ResetCloth(); }

        protected override void StepCloth(float dt, V3 way, V3 push, double t, float rush)
        {
            _shout = Math.Max(0f, _shout - dt);
            bool calm = _actor.Clip == DemonMoves.Hover || Array.IndexOf(DemonMoves.Fidgets, _actor.Clip) >= 0;
            _demon.Calm = Math.Max(0f, Math.Min(1f, _demon.Calm + (calm ? dt : -dt) * 7f));
            _demon.StepCloth(dt, way, push, t, rush);
        }

        // ---------------------------------------------------------------- drawing

        private int Face
        {
            get
            {
                if (_shut) return 1;
                WukongClip c = _actor.Clip;
                if (_shout > 0f || c != null && (c == DemonMoves.Cut || c == DemonMoves.Spin) && _actor.Time < c.Free) return 2;
                double blink = _animTime % 4.3;
                return blink > 3.9 && blink < 4.02 ? 1 : 0;
            }
        }

        protected override void DrawFigure(float k, float x0, float y0)
        {
            float x = x0, y = y0 - (GroundY - JointY + CloudBob) * _side;
            if (_star >= 4) DrawAura(x, y);
            _demon.Draw(_batch, Face, k, x0, y0);
        }

        // ---------------------------------------------------------------- his power, from four stars on; with five he burns

        private readonly DemonAura _dark = new DemonAura { Seed = 3 }, _burning = new DemonAura { Seed = 11 }, _licking = new DemonAura { Seed = 23 };
        private Color _auraOf;

        private float Power { get { return (_star >= 5 ? 1f : 0.60f) * (1f - 0.75f * SleepBlend); } }
        private bool Furious { get { return _shout > 0f || IsBlow(_actor.Clip); } }

        private void MixAura(Color c)
        {
            if (_dark.Colours != null && c == _auraOf) return;
            _auraOf = c;
            Color black = Color.FromArgb(14, 4, 30), bright = Mix(c, Color.White, 0.30f), deep = Mix(c, black, 0.45f);
            _dark.Colours = DemonAura.Ramp(new Color[] { Mix(c, black, 0.35f), Mix(c, black, 0.72f), Mix(c, black, 0.88f), Mix(c, black, 0.80f) }, new float[] { 0f, 0.20f, 0.5f, 1f }, new float[] { 0f, 0.30f, 0.62f, 0.60f });
            _burning.Colours = DemonAura.Ramp(new Color[] { deep, c, bright, c, deep, Mix(c, black, 0.66f) }, new float[] { 0f, 0.16f, 0.38f, 0.60f, 0.82f, 1f }, new float[] { 0f, 0.34f, 0.72f, 0.74f, 0.66f, 0.56f });
            _licking.Colours = DemonAura.Ramp(new Color[] { deep, c, Mix(c, Color.White, 0.55f), c }, new float[] { 0f, 0.20f, 0.52f, 1f }, new float[] { 0f, 0.26f, 0.62f, 0.50f });
        }

        private void Bones(DemonAura a, float x, float y, float grow)
        {
            float k = _side / Side;
            a.Begin();
            V3 neck = OnScreen(_body.Spine(0).O, x, y), hips = OnScreen(_body.Pelvis.O, x, y);
            a.Add(OnScreen(_body.HeadAt.At(-2f, 22f, 0f), x, y), neck, 22f * k * grow);
            a.Add(neck, hips, 30f * k * grow);
            for (int side = 0; side < 2; side++)
            {
                V3 elbow = OnScreen(_body.Elbow(side), x, y), knee = OnScreen(_body.Knee(side), x, y);
                a.Add(OnScreen(_body.Shoulder(side), x, y), elbow, 13f * k * grow);
                a.Add(elbow, OnScreen(_body.Wrist(side), x, y), 11f * k * grow);
                a.Add(OnScreen(_body.Hip(side), x, y), knee, 15f * k * grow);
                a.Add(knee, OnScreen(_body.Ankle(side), x, y), 11f * k * grow);
            }
            if (_star >= 5) for (int i = 0; i < 3; i++) a.Add(neck, OnScreen(_demon.CapeEnd(i), x, y), 7f * k * grow);
            a.Time = _animTime;
            a.Window = new RectangleF(x - 0.49f * _side, y - 0.485f * _side, 0.98f * _side, 0.99f * _side);
        }

        private void DrawAura(float x, float y)
        {
            float power = Power;
            if (power <= 0.05f) return;
            Color c = Tint(0);
            MixAura(c);
            bool five = _star >= 5;
            float breath = 1f + 0.10f * (float)Math.Sin(_animTime * 1.9) + (Furious ? 0.22f : 0f), fly = Math.Min(1f, _rush * 1.25f);
            // At rest the fire goes up, in flight it stays behind.
            float wx = -Way.Cos * fly * 1.25f, wy = -1f + 0.62f * fly, one = 1f / (float)Math.Sqrt(wx * wx + wy * wy);
            PointF way = new PointF(wx * one, wy * one);
            V3 mid = OnScreen(_body.Pelvis.At(-30f, 40f, 0f), x, y);
            _lights.Add(LightBatch.Disc, mid.X, mid.Y, (five ? 1.02f : 0.80f) * _side, (five ? 1.16f : 1.0f) * _side, 0f, c, (five ? 0.34f : 0.20f) * power * breath);
            DrawLights();
            // Outside the shadow, black; closer to him what burns in it.
            Bones(_dark, x, y, 1f);
            _dark.Tall = (five ? 0.36f : 0.24f) * breath * _side; _dark.Thick = (five ? 0.090f : 0.062f) * _side; _dark.Fast = 0.36f; _dark.Way = way; _dark.Broad = 0.95f;
            _dark.Lay(Target, power);
            Bones(_burning, x, y, 1f);
            _burning.Tall = (five ? 0.33f : 0.20f) * breath * _side; _burning.Thick = (five ? 0.070f : 0.046f) * _side; _burning.Fast = 0.55f; _burning.Way = way; _burning.Broad = 1.0f;
            _burning.Lay(Target, power);
            Sparks(x, y, c, power, false);
            if (five) Circling(x, y, c, power, false);
            DrawLights();
        }

        // What lies between him and the viewer.
        private void DrawAuraInFront(float x, float y)
        {
            float power = Power;
            if (_star < 4 || power <= 0.05f) return;
            Color c = Tint(0);
            if (_star >= 5 && _rush < 0.5f)
            {
                // Low flames in front of the circle he floats over.
                MixAura(c);
                _licking.Begin();
                V3 l = CloudAt(0.5f - 0.17f, 0.99f, 0.05f, x, y), r = CloudAt(0.5f + 0.17f, 0.99f, 0.05f, x, y);
                _licking.Add(l, r, 0.004f * _side);
                _licking.Time = _animTime;
                _licking.Window = _burning.Window;
                _licking.Window.Height += 0.06f * _side;
                _licking.Tall = 0.20f * _side; _licking.Thick = 0.040f * _side; _licking.Fast = 0.70f; _licking.Broad = 1.35f;
                _licking.Lay(Target, power * (1f - 2f * _rush) * 0.85f);
            }
            Sparks(x, y, c, power, true);
            if (_star >= 5)
            {
                Circling(x, y, c, power, true);
                Lightning(x, y, c, power);
            }
            DrawLights();
        }

        // Sparks that rise, half of them behind him.
        private void Sparks(float x, float y, Color c, float power, bool front)
        {
            int n = _star >= 5 ? 34 : 18;
            float back = Way.Cos * _rush;
            for (int i = front ? 1 : 0; i < n; i += 2)
            {
                float life = (float)(_animTime * (0.34 + 0.3 * Hash(i, 51)) + Hash(i, 52)), t = life - (float)Math.Floor(life);
                int turn = ((int)Math.Floor(life) * 17 + i) & 1023;
                V3 foot = OnScreen(new V3((Hash(turn, 53) * 2f - 1f) * 0.27f * Side, 0f, front ? 40f : -40f), x, y);
                float up = (0.02f + 0.80f * t * (0.7f + 0.5f * Hash(turn, 55))) * _side, size = (0.007f + 0.012f * Hash(turn, 54) * Hash(turn, 54)) * _side, sway = (float)Math.Sin(_animTime * 2.7 + i * 2.3) * 0.022f * _side;
                float seen = (float)Math.Sin(3.1416 * Math.Pow(t, 0.7)) * power * (0.7f + 0.3f * (float)Math.Sin(_animTime * 17.0 + i * 5.1));
                _lights.Add(LightBatch.Disc, foot.X + sway - back * up * 0.8f, foot.Y - up, size * 2.1f, size * 3.0f, 0f, c, 0.75f * seen);
                _lights.Add(LightBatch.Disc, foot.X + sway - back * up * 0.8f, foot.Y - up, size * 0.9f, size * 1.4f, 0f, Mix(c, Color.White, 0.8f), 1.3f * seen);
            }
        }

        // Splinters of his power on two slanting ways around him, each with a tail of light.
        private void Circling(float x, float y, Color c, float power, bool front)
        {
            const int Tail = 10;
            power *= 1f - Math.Min(1f, _rush * 2.2f);
            if (power <= 0.03f || _portrait) return;
            for (int i = 0; i < 6; i++)
            {
                int way = i % 2;
                double pace = way == 0 ? 1.25 : -0.95, a = _animTime * pace + i / 2 * 2.0944 + way * 0.9;
                float wide = (way == 0 ? 0.36f : 0.31f) * Side, deep = (way == 0 ? 150f : 130f), high = (way == 0 ? 0.40f : 0.56f) * Side, slant = (way == 0 ? 0.20f : -0.26f);
                PointF[] line = new PointF[Tail];
                float[] thick = new float[Tail];
                float z = 0f;
                for (int k = 0; k < Tail; k++)
                {
                    double at = a - Math.Sign(pace) * k * 0.05;
                    float px = (float)Math.Cos(at) * wide, pz = (float)Math.Sin(at) * deep;
                    V3 p = OnScreen(new V3(px - Way.Cos * _rush * k * 9f, -(high + px * slant - pz * 0.34f + 12f * (float)Math.Sin(_animTime * 1.3 + i)), pz), x, y);
                    if (k == 0) z = pz;
                    line[k] = new PointF(p.X, p.Y);
                    thick[k] = (0.0024f * (1f - k / (Tail - 1f)) * (1f + 0.4f * pz / deep) + 0.0002f) * _side;
                }
                if (z > 0f != front) continue;
                float near = 0.65f + 0.35f * z / deep, seen = power * near;
                _lights.Beam(line, thick, Mix(c, Color.White, 0.35f), c, 0.75f * seen);
                float size = 0.040f * _side * (0.8f + 0.3f * z / deep);
                _lights.Add(LightBatch.Disc, line[0].X, line[0].Y, size * 1.2f, size * 1.2f, 0f, c, 0.75f * seen);
                _lights.Add(LightBatch.Star, line[0].X, line[0].Y, size * 1.5f, size * 1.5f, (float)a, Mix(c, Color.White, 0.72f), 0.95f * seen);
            }
        }

        // Now and then his power leaps from one part of him to another.
        private void Lightning(float x, float y, Color c, float power)
        {
            for (int i = 0; i < 3; i++)
            {
                double beat = _animTime * (Furious ? 3.2 : 1.35) + i * 0.37;
                int turn = ((int)Math.Floor(beat) * 7 + i * 131) & 1023;
                float t = (float)(beat - Math.Floor(beat)) / (Furious ? 0.62f : 0.30f);
                if (t >= 1f || Hash(turn, 71) < 0.20f) continue;
                V3 a, b;
                int side = Hash(turn, 72) < 0.5f ? 0 : 1;
                switch ((int)(Hash(turn, 73) * 5f))
                {
                    case 0: a = _body.Spine(2).At(20f, 0f, 0f); b = _body.Wrist(side); break;
                    case 1: a = _body.Shoulder(side); b = _body.Knee(1 - side); break;
                    case 2: a = _body.Wrist(side); b = _body.Ankle(side); break;
                    case 3: a = _body.Shoulder(side); b = _body.Wrist(side); break;
                    default: a = _body.Pelvis.At(18f, 10f, 0f); b = _body.Ankle(side); break;
                }
                V3 p = OnScreen(a, x, y), q = OnScreen(b, x, y), d = q - p;
                const int Steps = 11;
                PointF[] line = new PointF[Steps];
                float[] thick = new float[Steps];
                float len = Math.Max(1f, (float)Math.Sqrt(d.X * d.X + d.Y * d.Y)), nx = -d.Y / len, ny = d.X / len, bow = (Hash(turn, 74) * 2f - 1f) * 0.34f * len, flick = 0.55f + 0.45f * Hash(((int)(_animTime * 38.0) + i * 57) & 1023, 75);
                int crooked = (int)(_animTime * 22.0);
                for (int s = 0; s < Steps; s++)
                {
                    float k = s / (Steps - 1f), off = bow * 4f * k * (1f - k) + (Hash((s * 13 + crooked * 5 + i * 77) & 1023, 76) * 2f - 1f) * 0.085f * len * (float)Math.Sin(3.1416 * k);
                    line[s] = new PointF(p.X + d.X * k + nx * off, p.Y + d.Y * k + ny * off);
                    thick[s] = (0.0010f + 0.0022f * (float)Math.Sin(3.1416 * k)) * _side;
                }
                float seen = power * flick * (1f - t * t);
                _lights.Beam(line, thick, Mix(c, Color.White, 0.78f), c, 1.05f * seen);
                // A shorter branch.
                int fork = 3 + (int)(Hash(turn, 77) * 4f);
                PointF e = line[fork];
                float bx = (nx * (Hash(turn, 78) < 0.5f ? 1f : -1f) + d.X / len * 0.6f) * 0.10f * _side, by = (ny * (Hash(turn, 78) < 0.5f ? 1f : -1f) + d.Y / len * 0.6f) * 0.10f * _side;
                _lights.Beam(new PointF[] { e, new PointF(e.X + bx * 0.5f + ny * 0.012f * _side, e.Y + by * 0.5f), new PointF(e.X + bx, e.Y + by) }, new float[] { 0.0022f * _side, 0.0014f * _side, 0.0004f * _side }, Mix(c, Color.White, 0.7f), c, 0.8f * seen);
                _lights.Add(LightBatch.Disc, p.X, p.Y, 0.10f * _side, 0.10f * _side, 0f, c, 0.55f * seen);
                _lights.Add(LightBatch.Disc, q.X, q.Y, 0.08f * _side, 0.08f * _side, 0f, c, 0.55f * seen);
            }
        }

        // The seal on the ground: rings, a star of six points that turns, and signs between the rings.
        private void Seal(float x, float y, Color c, float grown)
        {
            float power = Power * grown * (1f - 0.85f * _rush);
            if (_star < 4 || power <= 0.03f) return;
            Color light = Mix(c, Color.White, 0.45f);
            const float Out = 0.275f, In = 0.205f, Flat = 0.30f;
            V3 m = CloudAt(0.5f, 1.0f, 0f, x, y);
            for (int ring = 0; ring < 2; ring++)
            {
                const int N = 40;
                PointF[] line = new PointF[N + 1];
                float[] thick = new float[N + 1];
                float r = ring == 0 ? Out : In;
                for (int i = 0; i <= N; i++) { double a = i * Math.PI * 2.0 / N; line[i] = new PointF(m.X + (float)Math.Cos(a) * r * _side, m.Y + (float)Math.Sin(a) * r * Flat * _side); thick[i] = (0.0017f + 0.0010f * (float)Math.Max(0.0, Math.Sin(a))) * _side; }
                _lights.Beam(line, thick, light, c, 0.80f * power);
            }
            double turn = _animTime * 0.45;
            for (int tri = 0; tri < 2; tri++)
            {
                PointF[] line = new PointF[4];
                float[] thick = new float[4];
                for (int i = 0; i < 4; i++) { double a = turn + tri * Math.PI / 3.0 + i * Math.PI * 2.0 / 3.0; line[i] = new PointF(m.X + (float)Math.Cos(a) * In * _side, m.Y + (float)Math.Sin(a) * In * Flat * _side); thick[i] = 0.0015f * _side; }
                _lights.Beam(line, thick, light, c, 0.62f * power);
            }
            if (_star >= 5)
                for (int i = 0; i < 12; i++)
                {
                    // Each sign: a stroke and a hook.
                    double a = -turn * 0.8 + i * Math.PI / 6.0;
                    PointF[] line = new PointF[4];
                    for (int k = 0; k < 4; k++)
                    {
                        double b = a + (k == 0 ? -0.07 : k == 1 ? 0.03 : k == 2 ? 0.08 : (i % 3 - 1) * 0.06);
                        float r = In + (Out - In) * (k == 0 ? 0.24f : k == 1 ? 0.78f : k == 2 ? 0.45f + 0.1f * (i % 2) : 0.24f + 0.5f * (i % 2));
                        line[k] = new PointF(m.X + (float)Math.Cos(b) * r * _side, m.Y + (float)Math.Sin(b) * r * Flat * _side);
                    }
                    _lights.Beam(line, new float[] { 0.0013f * _side, 0.0015f * _side, 0.0013f * _side, 0.0010f * _side }, light, c, (0.45f + 0.35f * (float)Math.Sin(_animTime * 3.0 + i * 1.05)) * power);
                }
            // A wave that runs outwards on the ground.
            float t = (float)(_animTime / 2.2 % 1.0), wide = (0.30f + 0.62f * t) * _side;
            _lights.Add(LightBatch.Ring, m.X, m.Y, wide, wide * Flat, 0f, c, 0.60f * power * (1f - t) * Math.Min(1f, t * 6f));
        }

        // Dark mist instead of a cloud.
        protected override void DrawCloudBehind(float x, float y, float grown, RealmInfo realm)
        {
            Color c = Tint(0);
            foreach (CloudBank bank in new CloudBank[] { _cloudBack, _cloudFront })
            {
                bank.Begin();
                bank.Shade = Color.FromArgb(12, 8, 22);
                bank.Body = Color.FromArgb(38 + c.R / 16, 28 + c.G / 16, 66 + c.B / 16);
                bank.Light = Color.FromArgb(94 + c.R / 4, 78 + c.G / 4, 130 + c.B / 4);
                bank.Glow = c;
            }
            V3 seat = CloudAt(0.5f, 1.00f, 0f, x, y);
            _cloudMiddle = seat.Y;
            _cloudTall = 0.09f * _side;
            _lights.Add(LightBatch.Disc, seat.X, seat.Y + 0.01f * _side, 0.82f * _side * grown, 0.27f * _side * grown, 0f, c, 0.34f * grown);
            if (_star < 4) _lights.Add(LightBatch.Ring, seat.X, seat.Y + 0.005f * _side, 0.52f * _side * grown, 0.135f * _side * grown, 0f, c, 0.55f * grown * (1f - 0.6f * _rush));
            DrawLights();
            if (grown <= 0.01f) return;
            float longer = 1f + 0.7f * _rush;
            for (int i = 0; i < 22; i++)
            {
                float ring = i < 15 ? 0.165f : 0.075f, a = i * (i < 15 ? 0.4189f : 0.8976f) + _drift * (0.8f + 0.12f * Hash(i, 3)), dx = ring * (float)Math.Cos(a), z = ring * 0.55f * (float)Math.Sin(a), size = (0.052f + 0.018f * Hash(i, 1)) * grown;
                if (dx < 0f) dx *= longer;
                V3 at = CloudAt(0.5f + dx, 0.985f + 0.010f * (float)Math.Sin(_animTime * 1.7 + i * 2.0), z, x, y);
                (z > 0.03f ? _cloudFront : _cloudBack).Add(at.X, at.Y, at.Z * 0.4f, size * _side, 0.36f * grown * (1f - 0.45f * _rush), 0.75f, 120 + i);
            }
            _cloudBack.Lay(Target, _cloudMiddle, _cloudTall, _side > 230f);
            Seal(x, y, c, grown);
            DrawLights();
        }

        protected override Color HotSpark { get { return Color.FromArgb(226, 196, 255); } }

        // The light of his eyes, of the crack in his armour and of his blades.
        protected override void DrawEyes(float x, float y)
        {
            Color c = Tint(0);
            float pulse = 0.85f + 0.15f * (float)Math.Sin(_animTime * 2.6);
            if (_star >= 2 && Face != 1)
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    GearFrame e = _demon.EyeFrame(sd);
                    if (e.F.Z < 0.12f) continue;
                    V3 at = OnScreen(e.O, x, y);
                    float seen = Math.Min(1f, e.F.Z + 0.25f), r = 0.026f * _side * (0.8f + 0.08f * _star);
                    _lights.Add(LightBatch.Disc, at.X, at.Y, r * 1.25f, r * 0.85f, 0f, c, 0.085f * _star * pulse * seen);
                }
            if (_star >= 5)
            {
                GearFrame h = _demon.CrackFrame();
                if (h.F.Z > 0.05f)
                {
                    V3 at = OnScreen(h.O, x, y);
                    float seen = Math.Min(1f, h.F.Z * 1.6f);
                    _lights.Add(LightBatch.Disc, at.X, at.Y, 0.20f * _side, 0.20f * _side, 0f, c, 0.42f * pulse * seen);
                    _lights.Add(LightBatch.Star, at.X, at.Y, 0.115f * _side, 0.115f * _side, 0.12f, Color.FromArgb(246, 224, 255), 0.55f * pulse * seen);
                }
            }
            if (_star >= 4 && !_body.HideStaff)
                for (int side = 0; side < _demon.Daggers; side++)
                {
                    V3 a = _demon.Tip(side), b = _demon.Hand(side), at = OnScreen(b + (a - b) * 0.55f, x, y);
                    _lights.Add(LightBatch.Disc, at.X, at.Y, 0.17f * _side, 0.17f * _side, 0f, c, 0.22f * pulse);
                }
            DrawLights();
            DrawAuraInFront(x, y);
        }

        // ---------------------------------------------------------------- pictures for cards and lists, taken with the figure itself

        public static Bitmap MakePortrait(DragonAssetBundle assets, int star) { return Take(assets, star, 360, 1.9f, 176f, 262f); }
        public static Bitmap MakeFace(DragonAssetBundle assets, int star) { return Take(assets, star, 200, 2.1f, 92f, 282f); }

        private static Bitmap Take(DragonAssetBundle assets, int star, int size, float scale, float x, float y)
        {
            Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            using (DemonRenderer r = new DemonRenderer(assets))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                RealmInfo look = DemonCatalog.Get(star).Look;
                // Dark as he is, he would not stand out from the dark cards: a light behind him.
                using (GraphicsPath round = new GraphicsPath())
                {
                    round.AddEllipse(size * 0.04f, 0f, size * 0.92f, size * 0.96f);
                    using (PathGradientBrush light = new PathGradientBrush(round))
                    {
                        light.CenterColor = Color.FromArgb(150, Mix(look.GlowColor, Color.White, 0.25f));
                        light.SurroundColors = new Color[] { Color.FromArgb(0, look.GlowColor) };
                        g.FillPath(light, round);
                    }
                }
                DragonVisualLoadout gear = new DragonVisualLoadout();
                r._portrait = true;
                r.FormStar = star;
                r.FacingSign = 1f;
                r.ResetPose(x, y);
                r.PoseForPicture(DemonMoves.Hover, 0.6f, 70, scale, 90f, look, gear);
                r.RenderDragon(g, 0, 0, size, size, look, gear, scale, look.SpineCount, 0f, false, 0f);
            }
            Fade(b, size / 5);
            return b;
        }

        // The picture ends at his thighs or shoulders and cuts through his flames: it runs out softly there.
        private static void Fade(Bitmap b, int rows)
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int[] px = new int[b.Width];
            float rim = b.Width * 0.12f;
            for (int y = 0; y < b.Height; y++)
            {
                IntPtr row = new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride);
                Marshal.Copy(row, px, 0, px.Length);
                float down = Math.Min(1f, (b.Height - 1f - y) / rows) * Math.Min(1f, (y + 1f) / (rim * 0.5f));
                for (int x = 0; x < px.Length; x++)
                {
                    float left = down * Math.Min(1f, Math.Min(x + 1f, px.Length - x) / rim);
                    if (left < 1f) px[x] = (int)((uint)(((uint)px[x] >> 24) * left) << 24) | (px[x] & 0xFFFFFF);
                }
                Marshal.Copy(px, 0, row, px.Length);
            }
            b.UnlockBits(d);
        }
    }
}
