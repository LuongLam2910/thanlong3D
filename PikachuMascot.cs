using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

namespace DesktopDragon3D
{
    internal enum PikachuMoveStyle
    {
        Hop = 0,     // 1★: agile ground hops with squash-and-stretch
        Dash = 1,    // 2★ Mega Lucario: swift martial bounds & aura dash
        Fly = 2,     // 3★ Mega Charizard Y: winged flight & fiery glide
        Soar = 3,    // 4★ Mega Rayquaza: majestic sky-dragon levitation
        Chakra = 4   // 5★ Naruto Six Paths: golden chakra levitation & ninja dash
    }

    // =========================================================================
    // PIKACHU GROWTH TABLE (1 STAR -> 5 STARS)
    // =========================================================================
    internal sealed class PikachuStage
    {
        public readonly int Star;
        public readonly long RequiredExp;   // inputs collected while it is the active mascot
        public readonly float Scale;        // body size of this star
        public readonly PikachuMoveStyle MoveStyle;
        public readonly Color SparkMain;
        public readonly Color SparkSub;
        public readonly Color AuraMain;
        public readonly Color AuraSub;
        public readonly RealmInfo Look;     // name and colors, in the shape the rest of the UI already uses

        public PikachuStage(
            int star, long requiredExp, float scale, PikachuMoveStyle moveStyle,
            string name, Color primary, Color glow,
            Color sparkMain, Color sparkSub, Color auraMain, Color auraSub)
        {
            Star = star;
            RequiredExp = requiredExp;
            Scale = scale;
            MoveStyle = moveStyle;
            SparkMain = sparkMain;
            SparkSub = sparkSub;
            AuraMain = auraMain;
            AuraSub = auraSub;
            Look = new RealmInfo(star - 1, star, name, 0, primary, glow, PikachuRenderer.BodyPoints);
        }

        public bool IsAerial
        {
            get { return MoveStyle == PikachuMoveStyle.Fly || MoveStyle == PikachuMoveStyle.Soar || MoveStyle == PikachuMoveStyle.Chakra; }
        }
    }

    internal static class PikachuCatalog
    {
        public const int MaxStar = 5;

        public static readonly PikachuStage[] Stages = new PikachuStage[]
        {
            new PikachuStage(1, 0, 0.50f, PikachuMoveStyle.Hop,
                "Pikachu Điện Quang",
                Color.FromArgb(255, 222, 95),  Color.FromArgb(255, 240, 160),
                Color.FromArgb(255, 210, 50),  Color.FromArgb(255, 246, 175),
                Color.FromArgb(55, 205, 255),  Color.FromArgb(195, 246, 255)),

            new PikachuStage(2, 1500, 0.62f, PikachuMoveStyle.Dash,
                "Pikachu Mega Lucario",
                Color.FromArgb(75, 190, 255),  Color.FromArgb(255, 110, 125),
                Color.FromArgb(55, 205, 255),  Color.FromArgb(195, 248, 255),
                Color.FromArgb(255, 95, 115),  Color.FromArgb(255, 200, 205)),

            new PikachuStage(3, 8000, 0.75f, PikachuMoveStyle.Fly,
                "Pikachu Mega Charizard Y",
                Color.FromArgb(255, 145, 55),  Color.FromArgb(65, 215, 195),
                Color.FromArgb(255, 130, 35),  Color.FromArgb(255, 230, 120),
                Color.FromArgb(255, 80, 40),   Color.FromArgb(255, 195, 90)),

            new PikachuStage(4, 30000, 0.88f, PikachuMoveStyle.Soar,
                "Pikachu Mega Rayquaza",
                Color.FromArgb(60, 220, 130),  Color.FromArgb(255, 222, 95),
                Color.FromArgb(65, 235, 145),  Color.FromArgb(205, 255, 220),
                Color.FromArgb(255, 215, 75),  Color.FromArgb(255, 150, 185)),

            new PikachuStage(5, 90000, 1.00f, PikachuMoveStyle.Chakra,
                "Pikachu Lục Đạo",
                Color.FromArgb(255, 210, 55),  Color.FromArgb(255, 120, 35),
                Color.FromArgb(255, 195, 40),  Color.FromArgb(255, 245, 165),
                Color.FromArgb(255, 115, 25),  Color.FromArgb(255, 225, 110))
        };

        public static PikachuStage Get(int star)
        {
            return Stages[Math.Max(1, Math.Min(MaxStar, star)) - 1];
        }

        public static int StarForExp(long exp)
        {
            int star = 1;
            while (star < MaxStar && exp >= Stages[star].RequiredExp) star++;
            return star;
        }

        // Progress from the current star to the next one (1 once fully grown).
        public static float Progress01(long exp)
        {
            int star = StarForExp(exp);
            if (star >= MaxStar) return 1f;
            long from = Get(star).RequiredExp, to = Get(star + 1).RequiredExp;
            return Math.Max(0f, Math.Min(1f, (float)(exp - from) / (float)(to - from)));
        }

        // Grows a little with every input, then jumps to the next size when it evolves.
        public static float ScaleForExp(long exp)
        {
            int star = StarForExp(exp);
            if (star >= MaxStar) return Get(star).Scale;
            float a = Get(star).Scale, b = Get(star + 1).Scale;
            return a + (b - a) * 0.55f * Progress01(exp);
        }
    }

    // =========================================================================
    // PIKACHU PICTURES: loads per-star 2.5D art (pikachu_1.png .. pikachu_5.png)
    // and gracefully falls back to assets/pikachu.png if a star art file is not
    // present yet. Dedicated star art faces 3/4 right; legacy pikachu.png faces left.
    // =========================================================================
    internal static class PikachuPicture
    {
        public static Bitmap Load() { return AssetLoader.LoadPng("pikachu.png"); }

        public static Bitmap LoadForStar(int star, out bool facesLeft)
        {
            star = Math.Max(1, Math.Min(PikachuCatalog.MaxStar, star));
            Bitmap custom = AssetLoader.TryLoadPng("pikachu_" + star + ".png");
            if (custom != null)
            {
                facesLeft = false;
                return custom;
            }
            facesLeft = true;
            return AssetLoader.LoadPng("pikachu.png");
        }

        // Tightly framed square portrait for cards, shop, and star tiles.
        public static Bitmap MakePortrait(int star)
        {
            bool facesLeft;
            using (Bitmap whole = LoadForStar(star, out facesLeft))
            {
                RectangleF crop = facesLeft
                    ? new RectangleF(whole.Width * 0.235f, whole.Height * 0.207f, whole.Width * 0.645f, whole.Height * 0.645f)
                    : FindOpaqueSquareCrop(whole, 0.06f);
                using (Bitmap part = whole.Clone(crop, PixelFormat.Format32bppArgb))
                    return ScaledSpriteCache.ResizeHq(part, 360, 360);
            }
        }

        public static Bitmap MakePortrait() { return MakePortrait(1); }

        // Finds the tightest square crop around non-transparent pixels with a small margin.
        private static RectangleF FindOpaqueSquareCrop(Bitmap bmp, float padFrac)
        {
            int w = bmp.Width, h = bmp.Height;
            int minX = w, minY = h, maxX = -1, maxY = -1;
            int step = Math.Max(1, Math.Min(w, h) / 128);
            for (int y = 0; y < h; y += step)
            {
                for (int x = 0; x < w; x += step)
                {
                    if (bmp.GetPixel(x, y).A > 20)
                    {
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            if (maxX <= minX || maxY <= minY) return new RectangleF(0, 0, w, h);

            float bw = maxX - minX + step;
            float bh = maxY - minY + step;
            float side = Math.Max(bw, bh) * (1f + padFrac * 2f);
            float cx = (minX + maxX) * 0.5f;
            float cy = (minY + maxY) * 0.5f;
            side = Math.Min(side, Math.Min(w, h));
            float left = Math.Max(0f, Math.Min(w - side, cx - side * 0.5f));
            float top = Math.Max(0f, Math.Min(h - side, cy - side * 0.5f));
            return new RectangleF(left, top, side, side);
        }
    }

    // =========================================================================
    // PIKACHU 2.5D RENDERER:
    // Renders each star's 2.5D sprite on a deformable 6x6 mesh grid with:
    // - Smooth 2.5D turning (TurnMotion with foreshortening & perspective skew)
    // - Breathing, squash-and-stretch, ear/cape/wing/ribbon secondary motion
    // - Form-specific locomotion: Hop (1★), Aura Dash (2★), Winged Fly (3★),
    //   Dragon Soar (4★), Six Paths Chakra Levitation (5★)
    // - Attack/roar anticipation & thrust, cozy perch/sleep, and themed VFX.
    // =========================================================================
    internal sealed class PikachuRenderer : Dragon3DRenderer
    {
        public const int BodyPoints = 32;
        private const float FramePx = 360f;             // side of a picture on screen at scale 1
        private const float HopSeconds = 0.30f;         // ground hop period (1★)
        private const float DashSeconds = 0.26f;        // martial dash bound period (2★)
        private const float HopHeight = 0.062f;         // jump apex in parts of a picture
        private const float JointY = 0.56f;             // cursor-follow anchor inside picture
        private const float GroundY = 0.835f;

        private const int GridCols = 6;
        private const int GridRows = 6;

        // Non-empty bounds for legacy pikachu.png vs dedicated 2.5D star sprites.
        private static readonly RectangleF LegacyBody = RectangleF.FromLTRB(0.325f, 0.220f, 0.785f, 0.840f);
        private static readonly RectangleF StarBody = RectangleF.FromLTRB(0.080f, 0.080f, 0.920f, 0.920f);
        // Mouth / attack origin in forward-facing normalized coordinates (facing RIGHT).
        private static readonly PointF LegacyMouthRight = new PointF(0.5395f, 0.517f);
        private static readonly PointF StarMouthRight = new PointF(0.585f, 0.485f);

        private readonly Dictionary<int, PremulTextureBuffer> _mips = new Dictionary<int, PremulTextureBuffer>();
        private readonly PointF[,] _meshPts = new PointF[GridRows + 1, GridCols + 1];
        private readonly float[,] _meshU = new float[GridRows + 1, GridCols + 1];
        private readonly float[,] _meshV = new float[GridRows + 1, GridCols + 1];

        private int _star = 1;
        private PikachuStage _stage = PikachuCatalog.Get(1);
        private bool _running;
        private float _clock;           // seconds since movement started
        private float _hop;             // vertical hop/float offset in parts of a picture
        private float _prevHop;
        private float _landSquash;      // 0..1 elastic landing compression
        private float _idleBounce;      // occasional cute idle bounce
        private float _idleBounceWait = 3.2f;
        private float _boltWait;        // seconds until next lightning/aura spark
        private float _breathBoltWait;  // seconds until next forward Thunderbolt arc while breathing/attacking
        private float _emberWait;       // seconds until next fire/aura trail particle
        private float _lean;            // radians, positive = nose down
        private float _velX, _velY;
        private float _prevHeadX = float.NaN, _prevHeadY = float.NaN;
        private float _evolveGlow;
        private float _moveBlend;       // 0 = idle, 1 = full run/fly
        private float _waveClock;       // continuous phase for cape/wings/ribbons
        private float _flapClock;       // continuous phase for wingbeat/float
        private Heading _heading = Heading.Of(0f);

        public PikachuRenderer(DragonAssetBundle assets) : base(assets) { }

        public override MascotKind Kind { get { return MascotKind.Pikachu; } }

        public override int FormStar
        {
            get { return _star; }
            set
            {
                int star = Math.Max(1, Math.Min(PikachuCatalog.MaxStar, value));
                if (star == _star) return;
                _star = star;
                _stage = PikachuCatalog.Get(star);
            }
        }

        private RectangleF CurrentBody(bool facesLeft)
        {
            return facesLeft ? LegacyBody : StarBody;
        }

        // ---------------------------------------------------------------- placement used by the windows

        public override RectangleF GetFlightBox()
        {
            bool facesLeft;
            _assets.GetPikachuPicture(_star, out facesLeft);
            RectangleF box = CurrentBody(facesLeft);
            return RectangleF.FromLTRB(
                (box.Left - 0.56f) * FramePx, (box.Top - HopHeight - JointY) * FramePx,
                (box.Right - 0.44f) * FramePx, (box.Bottom - JointY) * FramePx);
        }

        // Resting: stands/settles on the cushion of the nest.
        public override PointF GetPerchHeadOffset(float scale)
        {
            bool facesLeft;
            _assets.GetPikachuPicture(_star, out facesLeft);
            float ground = facesLeft ? 0.825f : GroundY;
            return new PointF(0f, (JointY - ground) * FramePx * scale);
        }

        // Ground forms (1★, 2★) stay planted; aerial forms (3★ Charizard, 4★ Rayquaza, 5★ Lục Đạo) float smoothly.
        public override PointF GetHoverSway(double time, float scale)
        {
            if (!_stage.IsAerial) return PointF.Empty;
            float ampY = _stage.MoveStyle == PikachuMoveStyle.Fly ? 8.5f : _stage.MoveStyle == PikachuMoveStyle.Soar ? 10.5f : 7.5f;
            float ampX = _stage.MoveStyle == PikachuMoveStyle.Soar ? 5.0f : 3.2f;
            float freq = _stage.MoveStyle == PikachuMoveStyle.Fly ? 2.8f : _stage.MoveStyle == PikachuMoveStyle.Soar ? 2.0f : 2.5f;
            return new PointF(
                (float)Math.Sin(time * (freq * 0.5)) * ampX * scale,
                (float)Math.Sin(time * freq) * ampY * scale);
        }

        public override float SlitherGain { get { return 0f; } }

        protected override float GetNaturalMouthAngleDeg()
        {
            float deg = (float)(_lean * 180.0 / Math.PI);
            return FacingSign >= 0f ? deg : 180f - deg;
        }

        protected override void GetOpenJawsMouthWorldPos(float scale, out float mx, out float my)
        {
            bool facesLeft;
            _assets.GetPikachuPicture(_star, out facesLeft);
            PointF m = facesLeft ? LegacyMouthRight : StarMouthRight;
            PointF p = PlaceForward(m.X, m.Y, FramePx * scale, Jx[0], Jy[0]);
            mx = p.X;
            my = p.Y;
        }

        // ---------------------------------------------------------------- simulation

        public override void ResetPose(float x, float y)
        {
            base.ResetPose(x, y);
            for (int i = 1; i < MaxSpineJoints; i++) { Jx[i] = x; Jy[i] = y; }
            _turn.Reset(FacingSign);
            _heading = _turn.HeadingAt(0f);
            _running = false;
            _moveBlend = 0f;
            _lean = _velX = _velY = _hop = _prevHop = _landSquash = _idleBounce = _boltWait = _breathBoltWait = _emberWait = 0f;
            _prevHeadX = _prevHeadY = float.NaN;
        }

        public override void PlayEvolution(float scale)
        {
            _evolveGlow = 1f;
            for (int i = 0; i < 44; i++)
            {
                double a = i * Math.PI * 2.0 / 44.0 + _rng.NextDouble() * 0.14;
                float spd = (155f + (float)_rng.NextDouble() * 200f) * Math.Max(0.7f, scale);
                Particle3D p = new Particle3D();
                p.X = Jx[0];
                p.Y = Jy[0];
                p.VX = (float)Math.Cos(a) * spd;
                p.VY = (float)Math.Sin(a) * spd;
                p.IsBreath = true;
                p.AngleRad = (float)a;
                p.VfxSpriteIdx = i % 2;
                p.Stretch = 1.65f;
                p.Size = (26f + (float)_rng.NextDouble() * 18f) * Math.Max(0.6f, scale);
                p.MaxLife = 0.65f + (float)_rng.NextDouble() * 0.45f;
                p.Life = p.MaxLife;
                Particles.Add(p);
            }
        }

        public override void StepKinematics(
            float dt, float headX, float headY, float headAng,
            float scale, int jointCount, float speed, int whiskerCode, PointF perch, RealmInfo realm)
        {
            StepHeadTimers(dt);
            if (_evolveGlow > 0f) _evolveGlow = Math.Max(0f, _evolveGlow - dt * 0.7f);

            if (!float.IsNaN(_prevHeadX) && dt > 0f)
            {
                float smooth = Ease(dt, 14f);
                _velX += ((headX - _prevHeadX) / dt - _velX) * smooth;
                _velY += ((headY - _prevHeadY) / dt - _velY) * smooth;
            }
            _prevHeadX = headX;
            _prevHeadY = headY;

            // Smooth 2.5D turning instead of abrupt mirror flip.
            _turn.Step(dt, FacingSign);
            _heading = _turn.HeadingAt(0f);

            float awake = 1f - PerchBlend;
            float moving = (float)Math.Sqrt(_velX * _velX + _velY * _velY);
            bool run = PerchBlend < 0.5f && (moving > (_running ? 26f : 58f) || speed > (_running ? 140f : 155f));
            if (run && !_running) _clock = 0f;
            _running = run;
            _clock += dt;

            float targetMove = run ? Math.Min(1f, Math.Max(moving / 360f, (speed - 110f) / 360f)) : 0f;
            _moveBlend += (Math.Max(0f, targetMove) - _moveBlend) * Ease(dt, 9f);

            // Continuous secondary motion clocks (faster when moving, calm when sleeping).
            float sleepSlow = 1f - 0.65f * SleepBlend;
            _waveClock += dt * (2.6f + 6.5f * _moveBlend) * sleepSlow;
            _flapClock += dt * ((_stage.MoveStyle == PikachuMoveStyle.Fly ? 5.8f : 3.2f) + 6.2f * _moveBlend) * sleepSlow;

            // Occasional playful idle bounce when awake and standing still.
            if (!_running && PerchBlend < 0.3f && SleepBlend < 0.2f && _roarLiftBlend < 0.1f)
            {
                _idleBounceWait -= dt;
                if (_idleBounceWait <= 0f)
                {
                    _idleBounce = 1f;
                    _idleBounceWait = 3.5f + (float)_rng.NextDouble() * 4.0f;
                }
            }
            if (_idleBounce > 0f) _idleBounce = Math.Max(0f, _idleBounce - dt * 2.8f);

            // Forward lean / flight banking pitch tailored to movement style.
            float leanGoal = ComputeLeanGoal(run, speed, awake);
            _lean += (leanGoal - _lean) * Ease(dt, 9.5f);

            // Vertical bounce / flight bob tailored to movement style.
            _prevHop = _hop;
            float hopGoal = ComputeHopGoal(run, awake);
            _hop += (hopGoal - _hop) * Ease(dt, run ? 36f : 13f);

            // Trigger landing squash when a ground hopper touches down.
            if (!_stage.IsAerial && _prevHop > 0.015f && _hop <= 0.015f)
                _landSquash = Math.Min(1f, _landSquash + 0.75f);
            _landSquash = Math.Max(0f, _landSquash - dt * 6.5f);

            Jx[0] = headX;
            Jy[0] = headY;
            Jang[0] = headAng;
            PublishBodyPoints(scale, jointCount);
            StepThemedVfx(dt, scale, awake);
            bool facesLeft;
            _assets.GetPikachuPicture(_star, out facesLeft);
            RectangleF body = CurrentBody(facesLeft);
            StepSleepBubbles(dt, headX, headY - (JointY - body.Top) * FramePx * scale, scale);
            StepParticles(dt, realm, scale, speed, jointCount);
        }

        private float ComputeLeanGoal(bool run, float speed, float awake)
        {
            if (PerchBlend > 0.6f) return 0.04f * SleepBlend;

            float aheadScale = _stage.MoveStyle == PikachuMoveStyle.Dash ? 0.30f
                : _stage.MoveStyle == PikachuMoveStyle.Fly ? 0.28f
                : _stage.MoveStyle == PikachuMoveStyle.Chakra ? 0.26f
                : 0.22f;
            float ahead = Math.Min(aheadScale, Math.Max(Math.Abs(_velX), Math.Max(0f, speed - 120f)) / 2200f);
            float climbFactor = _stage.IsAerial ? 0.42f : 0.24f;
            float climb = (float)Math.Atan2(_velY, 300f + Math.Abs(_velX)) * climbFactor;
            float goal = run ? (ahead + climb) : 0f;

            // Subtle recoil-then-thrust tilt when breathing/attacking.
            goal -= 0.10f * _roarLiftBlend * awake;
            // Slight cheerful tilt while turning around.
            goal += 0.06f * _heading.Sin * awake;

            return Clamp(goal, -0.32f, 0.38f);
        }

        private float ComputeHopGoal(bool run, float awake)
        {
            float bounceExtra = _idleBounce > 0f ? 0.028f * (float)Math.Sin(_idleBounce * Math.PI) : 0f;
            if (!run)
            {
                if (_stage.IsAerial && awake > 0.05f)
                {
                    float floatAmp = _stage.MoveStyle == PikachuMoveStyle.Soar ? 0.024f : 0.018f;
                    return (0.022f + floatAmp * (float)Math.Sin(_flapClock)) * awake;
                }
                return bounceExtra * awake;
            }

            switch (_stage.MoveStyle)
            {
                case PikachuMoveStyle.Dash:
                    // Quick low-arc martial bounds.
                    return (HopHeight * 0.78f) * (float)Math.Abs(Math.Sin(_clock * Math.PI / DashSeconds));
                case PikachuMoveStyle.Fly:
                    // Winged flight wave: stays aloft and bobs smoothly with wingbeats.
                    return 0.036f + 0.024f * (float)Math.Sin(_flapClock);
                case PikachuMoveStyle.Soar:
                    // Smooth sky-dragon levitation glide.
                    return 0.042f + 0.018f * (float)Math.Sin(_flapClock * 0.85f);
                case PikachuMoveStyle.Chakra:
                    // Intense ninja chakra hover-dash.
                    return 0.032f + 0.016f * (float)Math.Sin(_flapClock * 1.15f);
                default:
                    // Classic energetic Pikachu hop.
                    return HopHeight * (float)Math.Abs(Math.Sin(_clock * Math.PI / HopSeconds));
            }
        }

        // Lightning, aura sparks, and elemental trails tailored to each of the 5 Pikachu forms.
        private void StepThemedVfx(float dt, float scale, float awake)
        {
            if (SleepBlend > 0.4f) return;

            float side = FramePx * scale;

            // 1) Forward Thunderbolt lightning stream while breathing / casting skills
            if (_roarLiftBlend > 0.12f)
            {
                _breathBoltWait -= dt;
                if (_breathBoltWait <= 0f && Particles.Count < 195)
                {
                    _breathBoltWait = 0.042f * (0.7f + 0.6f * (float)_rng.NextDouble());
                    float mx, my;
                    GetOpenJawsMouthWorldPos(scale, out mx, out my);
                    float ang = LastBreathAimRad + ((float)_rng.NextDouble() - 0.5f) * 0.24f;
                    float reach = (145f + 22f * _star + (float)_rng.NextDouble() * 95f) * Math.Max(0.65f, scale);
                    float tx = mx + (float)Math.Cos(ang) * reach;
                    float ty = my + (float)Math.Sin(ang) * reach;

                    Particle3D b = new Particle3D();
                    b.IsLightningBolt = true;
                    b.BoltPoints = ZigzagWorld(mx, my, tx, ty, 7, 18f * Math.Max(0.65f, scale));
                    if (_rng.NextDouble() < 0.72)
                    {
                        float midX = mx + (tx - mx) * 0.45f;
                        float midY = my + (ty - my) * 0.45f;
                        float branchAng = ang + ((float)_rng.NextDouble() < 0.5f ? 0.38f : -0.38f);
                        float bLen = reach * 0.42f;
                        b.BoltBranch = ZigzagWorld(midX, midY, midX + (float)Math.Cos(branchAng) * bLen, midY + (float)Math.Sin(branchAng) * bLen, 4, 12f * Math.Max(0.65f, scale));
                    }
                    bool altColor = _rng.NextDouble() < 0.45;
                    b.MainColor = altColor ? _stage.AuraMain : _stage.SparkMain;
                    b.SubColor = altColor ? _stage.AuraSub : _stage.SparkSub;
                    b.X = mx;
                    b.Y = my;
                    b.Size = (1.85f + 0.16f * _star) * Math.Max(0.6f, scale);
                    b.MaxLife = b.Life = 0.09f + 0.07f * (float)_rng.NextDouble();
                    Particles.Add(b);
                }
            }

            // 2) Electric / Aura lightning arcs around the body (all forms are Pikachu at heart!)
            _boltWait -= dt;
            if (_boltWait <= 0f && Particles.Count < 185)
            {
                float often = (0.72f + 0.16f * _star) * (1f + 0.85f * _roarLiftBlend);
                _boltWait = (_running ? 0.075f : 0.36f) * (0.6f + 0.8f * (float)_rng.NextDouble()) / often;

                double a = _rng.NextDouble() * Math.PI * 2.0;
                // Back side is u < 0.45 in forward-right coordinates.
                float u = _running ? 0.30f + 0.12f * (float)_rng.NextDouble() : 0.50f + 0.15f * (float)Math.Cos(a);
                float v = _running ? 0.38f + 0.38f * (float)_rng.NextDouble() : 0.54f + 0.22f * (float)Math.Sin(a);
                float du = _running ? -1f : (float)Math.Cos(a);
                float dv = _running ? 0.5f * (float)(_rng.NextDouble() - 0.5) : (float)Math.Sin(a) * 0.6f;
                float length = 0.10f + 0.08f * (float)_rng.NextDouble();

                Particle3D p = new Particle3D();
                p.IsLightningBolt = true;
                p.BoltPoints = Zigzag(u, v, u + du * length, v + dv * length, 6, side);
                if (_rng.NextDouble() < 0.52)
                    p.BoltBranch = Zigzag(u + du * length * 0.4f, v + dv * length * 0.4f, u + du * length * 0.85f, v + dv * length * 0.85f + 0.05f, 4, side);
                bool alt = _rng.NextDouble() < 0.45;
                p.MainColor = alt ? _stage.AuraMain : _stage.SparkMain;
                p.SubColor = alt ? _stage.AuraSub : _stage.SparkSub;
                p.X = p.BoltPoints[0].X;
                p.Y = p.BoltPoints[0].Y;
                p.Size = (1.45f + 0.12f * _star) * Math.Max(0.55f, scale);
                p.MaxLife = p.Life = 0.12f + 0.10f * (float)_rng.NextDouble();
                Particles.Add(p);
            }

            // 3) Form-specific ambient embers / aura motes (2★ Lucario Aura, 3★ Charizard Fire, 4★ Rayquaza Wind, 5★ Kurama Chakra)
            if (_star >= 2)
            {
                _emberWait -= dt * (1f + 2.6f * _moveBlend + 1.8f * _roarLiftBlend);
                if (_emberWait <= 0f && Particles.Count < 195)
                {
                    _emberWait = (_stage.MoveStyle == PikachuMoveStyle.Chakra ? 0.042f : 0.072f) * (0.65f + 0.7f * (float)_rng.NextDouble());
                    float u = _running ? 0.22f + 0.20f * (float)_rng.NextDouble() : 0.28f + 0.44f * (float)_rng.NextDouble();
                    float v = _stage.MoveStyle == PikachuMoveStyle.Fly
                        ? 0.50f + 0.30f * (float)_rng.NextDouble()
                        : _stage.MoveStyle == PikachuMoveStyle.Chakra
                        ? 0.32f + 0.52f * (float)_rng.NextDouble()
                        : 0.34f + 0.46f * (float)_rng.NextDouble();
                    PointF origin = PlaceForward(u, v, side, Jx[0], Jy[0]);

                    Particle3D e = new Particle3D();
                    e.X = origin.X;
                    e.Y = origin.Y;
                    if (_stage.MoveStyle == PikachuMoveStyle.Soar)
                    {
                        // Swirling emerald-gold dragon wind orbit
                        double swirl = _waveClock * 1.4 + _rng.NextDouble() * Math.PI * 2.0;
                        e.VX = -_velX * 0.12f + (float)Math.Cos(swirl) * 38f;
                        e.VY = -18f + (float)Math.Sin(swirl) * 28f;
                    }
                    else
                    {
                        e.VX = -_velX * 0.14f - FacingSign * (20f + 42f * _moveBlend) + ((float)_rng.NextDouble() - 0.5f) * 30f;
                        e.VY = (_stage.MoveStyle == PikachuMoveStyle.Fly || _stage.MoveStyle == PikachuMoveStyle.Chakra ? -44f : -26f)
                             - (float)_rng.NextDouble() * 36f;
                    }
                    e.MaxLife = 0.38f + (float)_rng.NextDouble() * 0.38f;
                    e.Life = e.MaxLife;
                    e.Size = (3.4f + (float)_rng.NextDouble() * 4.8f) * Math.Max(0.6f, scale);
                    bool useAura = _rng.NextDouble() < 0.55;
                    e.MainColor = useAura ? _stage.AuraMain : _stage.SparkMain;
                    e.SubColor = useAura ? _stage.AuraSub : _stage.SparkSub;
                    Particles.Add(e);
                }
            }
        }

        // A jagged lightning bolt between two world-pixel coordinates.
        private PointF[] ZigzagWorld(float x0, float y0, float x1, float y1, int count, float jitter)
        {
            PointF[] line = new PointF[count];
            float dx = x1 - x0, dy = y1 - y0;
            float len = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
            float nx = -dy / len, ny = dx / len;
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f);
                float off = (i == 0 || i == count - 1) ? 0f : ((float)_rng.NextDouble() - 0.5f) * 2f * jitter;
                line[i] = new PointF(x0 + dx * t + nx * off, y0 + dy * t + ny * off);
            }
            return line;
        }

        // A jagged lightning bolt between two forward-facing points of the picture, in screen pixels.
        private PointF[] Zigzag(float u0, float v0, float u1, float v1, int count, float side)
        {
            PointF[] line = new PointF[count];
            float du = u1 - u0, dv = v1 - v0;
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f), off = i == 0 ? 0f : ((float)_rng.NextDouble() - 0.5f) * 0.42f;
                line[i] = PlaceForward(u0 + du * t - dv * off, v0 + dv * t + du * off, side, Jx[0], Jy[0]);
            }
            return line;
        }

        // Points the overlay window centers itself on; embers rise from them too.
        private void PublishBodyPoints(float scale, int jointCount)
        {
            RectangleF box = GetFlightBox();
            for (int i = 1; i < jointCount; i++)
            {
                if (i == 1) { Jx[i] = Jx[0]; Jy[i] = Jy[0] + box.Top * scale; }
                else if (i == 2) { Jx[i] = Jx[0]; Jy[i] = Jy[0] + box.Bottom * scale; }
                else if (i == 3) { Jx[i] = Jx[0] + FacingSign * box.Left * scale; Jy[i] = Jy[0]; }
                else if (i == 4) { Jx[i] = Jx[0] + FacingSign * box.Right * scale; Jy[i] = Jy[0]; }
                else
                {
                    PointF p = PlaceForward(0.38f + 0.05f * ((i - 5) % 5), 0.64f, FramePx * scale, Jx[0], Jy[0]);
                    Jx[i] = p.X;
                    Jy[i] = p.Y;
                }
            }
        }

        // ---------------------------------------------------------------- 2.5D deformable mesh drawing

        protected override void DrawMascot(
            Graphics g, int winX, int winY, int clipW, int clipH,
            RealmInfo realm, DragonVisualLoadout gear, float scale, int jointCount,
            float speed, bool forceEyesClosed, float comboHeat)
        {
            bool facesLeft;
            Bitmap picture = _assets.GetPikachuPicture(_star, out facesLeft);
            RectangleF body = CurrentBody(facesLeft);
            HeadRoom = (JointY - body.Top + HopHeight) * FramePx * scale;

            float x = Jx[0] - winX, y = Jy[0] - winY, side = FramePx * scale;

            // Ambient per-star HDR elemental aura halo behind Pikachu (pulses with life, surges on dash/attack).
            float awakeGlow = Math.Max(0f, 1f - SleepBlend);
            if (awakeGlow > 0.02f)
            {
                float pulse = 0.88f + 0.12f * (float)Math.Sin(_animTime * (2.8f + 1.8f * _moveBlend));
                float baseAura = (0.08f + 0.038f * _star + 0.10f * _moveBlend + 0.16f * _roarLiftBlend) * awakeGlow * pulse;
                float auraRadius = (0.34f + 0.025f * _star + 0.06f * _roarLiftBlend) * side;
                DrawEvolutionBurst(x, y - _hop * side * 0.6f, auraRadius, Math.Min(0.45f, baseAura), _stage.Look);
            }

            if (_evolveGlow > 0.01f)
                DrawEvolutionBurst(x, y, 0.48f * side * (1.5f - 0.4f * _evolveGlow), _evolveGlow, realm);

            BeginMeshLayer(clipW, clipH);
            DrawDeformed25D(picture, body, facesLeft, side, x, y, clipW, clipH);
            CompositeMeshLayer();

            // Default breath for Pikachu is Thunder (code 4), while still honoring any custom shop breath equipped.
            int activeBreath = gear.BreathCode == 0 ? 4 : gear.BreathCode;
            RenderHdrVolumetricBreathAndParticles(g, winX, winY, clipW, clipH, activeBreath, scale);
        }

        // Subdivides the sprite into a 6x6 mesh and applies 2.5D turning foreshortening, breathing,
        // squash-and-stretch, attack punch, and trailing cape/wing/ribbon secondary motion.
        private void DrawDeformed25D(
            Bitmap picture, RectangleF box, bool facesLeft,
            float side, float x, float y, int clipW, int clipH)
        {
            PremulTextureBuffer tex = GetMip(_star, picture, side);
            float um = tex.Width - 1.001f, vm = tex.Height - 1.001f;

            // Elastic squash-and-stretch factors
            float hopRise = Math.Max(0f, (_hop - _prevHop) * 18f);
            float stretchY = 1f
                + 0.065f * Math.Min(1f, hopRise)
                - 0.095f * _landSquash
                - 0.045f * SleepBlend
                + 0.065f * _roarLiftBlend
                + 0.12f * (float)Math.Sin(_evolveGlow * Math.PI) * _evolveGlow;
            float squashX = 1f / Math.Max(0.84f, Math.Min(1.18f, stretchY));

            float breathRate = SleepBlend > 0.5f ? 1.55f : 3.1f;
            float breathAmp = SleepBlend > 0.5f ? 0.028f : 0.018f;
            float breath = (float)Math.Sin(_animTime * breathRate) * breathAmp;

            // Smooth 2.5D horizontal turn scale (never flattens to 0px mid-turn).
            float turnCos = _heading.Cos;
            float turnSign = turnCos >= 0f ? 1f : -1f;
            float turnWidth = 0.24f + 0.76f * Math.Abs(turnCos);
            float turnLift = 0.026f * _heading.Sin;    // slight upward arc during turn

            float cs = (float)Math.Cos(_lean), sn = (float)Math.Sin(_lean);
            float boxW = box.Width, boxH = box.Height;
            float boxCx = (box.Left + box.Right) * 0.5f;

            for (int r = 0; r <= GridRows; r++)
            {
                float ty = r / (float)GridRows;             // 0 = top (ears/hood), 1 = bottom (feet)
                float v = box.Top + ty * boxH;
                float topWeight = 1f - ty;                  // 1 at top, 0 at feet
                float chestBell = (float)Math.Sin(ty * Math.PI); // peaks at middle torso

                for (int c = 0; c <= GridCols; c++)
                {
                    float tx = c / (float)GridCols;
                    // Texture coordinate samples the source bitmap directly.
                    float srcU = box.Left + tx * boxW;
                    _meshU[r, c] = srcU * um;
                    _meshV[r, c] = v * vm;

                    // Convert to canonical forward-facing (facing RIGHT) horizontal coordinate.
                    float fwdU = facesLeft ? (1f - srcU) : srcU;
                    float fwdCenter = facesLeft ? (1f - boxCx) : boxCx;
                    float nu = (fwdU - fwdCenter) / Math.Max(0.01f, boxW * 0.5f); // -1 = back/tail, +1 = front/face

                    // Local position around joint before deformation.
                    float dx = (fwdU - 0.5f) * side;
                    float dy = (v - _hop - turnLift - JointY) * side;

                    // 1) Breathing & squash-and-stretch anchored near feet (ty = 1).
                    dx *= squashX * (1f + breath * chestBell * 1.4f);
                    float feetY = (box.Bottom - _hop - turnLift - JointY) * side;
                    dy = feetY + (dy - feetY) * (stretchY + breath * topWeight * 0.9f);

                    // 2) Secondary motion on trailing half (cape, wings, tail, ribbons, cloak).
                    float backWeight = Math.Max(0f, -nu);
                    if (backWeight > 0.01f)
                    {
                        float flutter = (float)Math.Sin(_waveClock - backWeight * 1.7f - ty * 1.1f);
                        float amp = (_stage.IsAerial ? 0.024f : 0.016f) * (0.35f + 0.95f * _moveBlend) * side;
                        dy += flutter * backWeight * amp;
                        dx -= Math.Abs(flutter) * backWeight * amp * 0.35f;

                        // Extra wingbeat lift for Mega Charizard Y (3★) and dragon ribbon undulation for Rayquaza (4★).
                        if (_stage.MoveStyle == PikachuMoveStyle.Fly)
                        {
                            float wingZone = backWeight * (0.35f + 0.65f * topWeight);
                            dy += (float)Math.Sin(_flapClock) * wingZone * (0.030f + 0.025f * _moveBlend) * side;
                        }
                        else if (_stage.MoveStyle == PikachuMoveStyle.Soar)
                        {
                            dy += (float)Math.Sin(_waveClock * 1.2f - backWeight * 2.5f) * backWeight * 0.022f * side;
                        }
                    }

                    // 3) Subtle ear/head inertia & attack forward thrust near the top/front.
                    dx += (0.030f * _roarLiftBlend * Math.Max(0f, nu + 0.3f) * topWeight) * side;
                    dx -= Clamp(_velX / 2400f, -0.025f, 0.025f) * topWeight * topWeight * side * FacingSign;

                    // 4) 2.5D perspective foreshortening during TurnMotion.
                    float persp = 1f + 0.09f * _heading.Sin * nu;
                    dx *= turnWidth * persp;
                    dy *= (1f + 0.04f * _heading.Sin * nu);

                    // 5) Rotate by lean and mirror smoothly by turnSign.
                    float rx = dx * cs - dy * sn;
                    float ry = dx * sn + dy * cs;
                    _meshPts[r, c] = new PointF(x + turnSign * rx, y + ry);
                }
            }

            // Rasterize the deformed 2.5D mesh.
            for (int r = 0; r < GridRows; r++)
            {
                for (int c = 0; c < GridCols; c++)
                {
                    PointF a = _meshPts[r, c], b = _meshPts[r, c + 1];
                    PointF d = _meshPts[r + 1, c], e = _meshPts[r + 1, c + 1];
                    float ua = _meshU[r, c], va = _meshV[r, c];
                    float ub = _meshU[r, c + 1], vb = _meshV[r, c + 1];
                    float ud = _meshU[r + 1, c], vd = _meshV[r + 1, c];
                    float ue = _meshU[r + 1, c + 1], ve = _meshV[r + 1, c + 1];

                    RasterizeTexturedTri(a.X, a.Y, ua, va, b.X, b.Y, ub, vb, e.X, e.Y, ue, ve, tex, clipW, clipH);
                    RasterizeTexturedTri(a.X, a.Y, ua, va, e.X, e.Y, ue, ve, d.X, d.Y, ud, vd, tex, clipW, clipH);
                }
            }
        }

        // Where a forward-facing point (u: 0=back..1=front, v: 0=top..1=bottom) lands on screen.
        private PointF PlaceForward(float u, float v, float side, float x, float y)
        {
            float turnSign = _heading.Cos >= 0f ? 1f : -1f;
            float turnWidth = 0.24f + 0.76f * Math.Abs(_heading.Cos);
            float dx = (u - 0.5f) * side * turnWidth;
            float dy = (v - _hop - JointY) * side;
            float cs = (float)Math.Cos(_lean), sn = (float)Math.Sin(_lean);
            return new PointF(x + turnSign * (dx * cs - dy * sn), y + dx * sn + dy * cs);
        }

        // Pre-shrunk copy close to the size on screen, cached per (star, mip level).
        private PremulTextureBuffer GetMip(int star, Bitmap picture, float side)
        {
            int level = Math.Max(0, Math.Min(16, (int)Math.Floor(4.0 * Math.Log(picture.Width / Math.Max(1.0, side), 2.0))));
            int key = star * 32 + level;
            PremulTextureBuffer buf;
            if (_mips.TryGetValue(key, out buf)) return buf;
            int size = Math.Max(8, (int)Math.Round(picture.Width * Math.Pow(2.0, -level / 4.0)));
            using (Bitmap small = ScaledSpriteCache.ResizeHq(picture, size, size)) buf = new PremulTextureBuffer(small);
            _mips[key] = buf;
            return buf;
        }

        private static float Clamp(float v, float lo, float hi) { return v < lo ? lo : v > hi ? hi : v; }
        private static float Ease(float dt, float rate) { return 1f - (float)Math.Exp(-dt * rate); }
    }
}
