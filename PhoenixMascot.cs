using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DesktopDragon3D
{
    // =========================================================================
    // FIRE PHOENIX GROWTH TABLE (1 STAR -> 5 STARS)
    // =========================================================================
    internal sealed class PhoenixStage
    {
        public readonly int Star;
        public readonly long RequiredExp;   // inputs collected while the phoenix is the active mascot
        public readonly float Scale;        // body size of this star
        public readonly PointF Beak;        // where fire comes out, in the 512 px head picture
        public readonly RectangleF Eye;     // center (X, Y) and radii (Width, Height) in the 512 px head picture
        public readonly RealmInfo Look;     // name and colors, in the shape the rest of the UI already uses

        public PhoenixStage(int star, long requiredExp, float scale,
            PointF beak, RectangleF eye, string name, Color primary, Color glow)
        {
            Star = star;
            RequiredExp = requiredExp;
            Scale = scale;
            Beak = beak;
            Eye = eye;
            Look = new RealmInfo(star - 1, star, name, 0, primary, glow, PhoenixRenderer.BodyPoints);
        }

        // Part sizes in rig units, straight from the art pack's assembly table.
        public float NearWing { get { return 294f + 30f * (Star - 1); } }
        public float FarWingW { get { return 252.84f + 25.8f * (Star - 1); } }
        public float FarWingH { get { return 273.42f + 27.9f * (Star - 1); } }
        public float HeadSize { get { return Star == 1 ? 290f : 224f; } }
        public float TailW { get { return 270f + 48f * (Star - 1); } }
        public float TailH { get { return 205f + 15f * (Star - 1); } }
    }

    internal static class PhoenixCatalog
    {
        public const int MaxStar = 5;

        public static readonly PhoenixStage[] Stages = new PhoenixStage[]
        {
            new PhoenixStage(1, 0,     0.55f, new PointF(434f, 330f), new RectangleF(352f, 266f, 42f, 40f), "Phượng Non",           Color.FromArgb(255, 205, 95),  Color.FromArgb(255, 228, 140)),
            new PhoenixStage(2, 1500,  0.66f, new PointF(455f, 290f), new RectangleF(366f, 228f, 17f, 12f), "Tiểu Hỏa Phượng",      Color.FromArgb(255, 160, 65),  Color.FromArgb(255, 205, 110)),
            new PhoenixStage(3, 8000,  0.77f, new PointF(453f, 293f), new RectangleF(387f, 229f, 19f, 12f), "Xích Viêm Phượng",     Color.FromArgb(255, 105, 60),  Color.FromArgb(255, 175, 80)),
            new PhoenixStage(4, 30000, 0.88f, new PointF(450f, 286f), new RectangleF(379f, 220f, 26f, 15f), "Kim Diễm Phượng",      Color.FromArgb(255, 200, 70),  Color.FromArgb(255, 130, 55)),
            new PhoenixStage(5, 90000, 1.00f, new PointF(447f, 290f), new RectangleF(395f, 231f, 20f, 11f), "Thần Phượng Niết Bàn", Color.FromArgb(255, 226, 105), Color.FromArgb(255, 110, 60))
        };

        public static PhoenixStage Get(int star)
        {
            return Stages[Math.Max(1, Math.Min(MaxStar, star)) - 1];
        }

        // Main color and glow of every plumage that can be worn (index = skin code, empty = the colors of the star).
        private static readonly Color[][] PlumageColors = new Color[][]
        {
            null,
            new Color[] { Color.FromArgb(255, 98, 66), Color.FromArgb(255, 186, 110) },
            new Color[] { Color.FromArgb(255, 212, 80), Color.FromArgb(255, 238, 150) },
            new Color[] { Color.FromArgb(70, 232, 180), Color.FromArgb(190, 255, 150) },
            new Color[] { Color.FromArgb(200, 125, 255), Color.FromArgb(255, 165, 235) },
            null,
            new Color[] { Color.FromArgb(105, 205, 255), Color.FromArgb(190, 245, 255) },
            new Color[] { Color.FromArgb(255, 190, 70), Color.FromArgb(255, 120, 45) },
            new Color[] { Color.FromArgb(255, 140, 215), Color.FromArgb(150, 225, 255) },
            new Color[] { Color.FromArgb(232, 238, 250), Color.FromArgb(255, 240, 205) }
        };
        private static readonly Dictionary<int, RealmInfo> PlumageLooks = new Dictionary<int, RealmInfo>();

        // Name of the star, in the colors of the feathers being worn.
        public static RealmInfo GetLook(int star, int plumage)
        {
            RealmInfo natural = Get(star).Look;
            if (plumage <= 0 || plumage >= PlumageColors.Length || PlumageColors[plumage] == null) return natural;
            int key = star * 100 + plumage;
            RealmInfo look;
            if (!PlumageLooks.TryGetValue(key, out look))
            {
                look = new RealmInfo(natural.RealmIndex, natural.MinLevel, natural.Name, natural.DefaultPaletteIndex,
                    PlumageColors[plumage][0], PlumageColors[plumage][1], natural.SpineCount);
                PlumageLooks[key] = look;
            }
            return look;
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
            long from = Get(star).RequiredExp;
            long to = Get(star + 1).RequiredExp;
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
    // BODY PARTS OF ONE STAR IN ONE SKIN: assets/phoenix_{part}_{star}.png, square, facing right
    // =========================================================================
    internal sealed class PhoenixStageArt : IDisposable
    {
        public readonly Bitmap Head;
        public readonly Bitmap HeadAsleep;
        public readonly Bitmap Body;
        public readonly Bitmap Wing;
        public readonly Bitmap Tail;
        public readonly Bitmap Leg;
        public int LastUsed;        // Environment.TickCount

        // skin: 0 = the plumage of the star, otherwise the colours of a skin from the shop.
        public PhoenixStageArt(int star, int skin)
        {
            Head = Load("head", star, skin);
            HeadAsleep = CloseEye(Head, PhoenixCatalog.Get(star).Eye);
            Body = Load("body", star, skin);
            Wing = Load("wing", star, skin);
            Tail = Load("tail", star, skin);
            Leg = Load("leg", star, skin);
        }

        public void Dispose()
        {
            foreach (Bitmap b in new Bitmap[] { Head, HeadAsleep, Body, Wing, Tail, Leg }) b.Dispose();
        }

        private static Bitmap Load(string part, int star, int skin)
        {
            Bitmap art = AssetLoader.LoadPng("phoenix_" + part + "_" + star + ".png");
            if (skin <= 0) return art;
            using (art) return SkinStyle.Recolour(art, skin);
        }

        // The art has no sleeping head: paint a lid in the color of the feathers above the eye.
        private static Bitmap CloseEye(Bitmap head, RectangleF eye)
        {
            Bitmap b = new Bitmap(head);
            float k = head.Width / 512f;
            float cx = eye.X * k, cy = eye.Y * k, rx = eye.Width * k, ry = eye.Height * k;
            Color above = AverageColor(head, cx, cy - ry * 1.45f, rx * 0.55f);
            Color below = AverageColor(head, cx, cy + ry * 1.45f, rx * 0.55f);
            using (Graphics g = Graphics.FromImage(b))
            using (LinearGradientBrush lid = new LinearGradientBrush(
                new RectangleF(cx - rx * 1.3f, cy - ry * 1.4f, rx * 2.6f, ry * 2.8f), above, below, LinearGradientMode.Vertical))
            using (Pen lash = new Pen(Color.FromArgb(235, 74, 22, 14), Math.Max(2.2f, ry * 0.22f)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillEllipse(lid, cx - rx * 1.12f, cy - ry * 1.15f, rx * 2.24f, ry * 2.3f);
                lash.StartCap = LineCap.Round;
                lash.EndCap = LineCap.Round;
                g.DrawArc(lash, cx - rx, cy - ry * 0.75f, rx * 2f, ry * 1.5f, 12f, 156f);
            }
            return b;
        }

        private static Color AverageColor(Bitmap b, float cx, float cy, float radius)
        {
            int r = 0, g = 0, bl = 0, n = 0;
            int reach = Math.Max(2, (int)radius);
            for (int y = (int)cy - 2; y <= (int)cy + 2; y++)
            {
                for (int x = (int)cx - reach; x <= (int)cx + reach; x++)
                {
                    if (x < 0 || y < 0 || x >= b.Width || y >= b.Height) continue;
                    Color c = b.GetPixel(x, y);
                    if (c.A < 200) continue;
                    r += c.R; g += c.G; bl += c.B; n++;
                }
            }
            return n == 0 ? Color.FromArgb(200, 80, 40) : Color.FromArgb(r / n, g / n, bl / n);
        }
    }

    // =========================================================================
    // PHOENIX RENDERER: jointed bird built from the parts of one star.
    // The body rolls through the air like a wave that starts at the head and runs out
    // through a short, soft tail. Fire, particles, skins and everything worn are shared with the dragon.
    // Rig units: X forward, Y down, origin in the middle of the body, angles in radians (positive = nose down).
    // =========================================================================
    internal sealed class PhoenixRenderer : Dragon3DRenderer
    {
        public const int BodyPoints = 32;
        private const float UnitPx = 0.41f;     // screen pixels per rig unit at scale 1
        private const float Tex = 512f;         // the pivots below are given in a 512 px picture
        private const int WingGrid = 10;

        private static readonly PointF HeadJoint = new PointF(98f, -36f);
        private static readonly PointF HeadPivot = new PointF(248f, 383f);
        private static readonly PointF TailPivot = new PointF(457f, 239f);

        // A soft feather: joints that trail behind the bird, plus a wave travelling to the tip.
        private sealed class FeatherChain
        {
            public readonly int Segments;
            public readonly float[] X, Y;           // where the joints trail
            public readonly float[] DrawX, DrawY;   // the same joints with the wave on top

            public FeatherChain(int segments)
            {
                Segments = segments;
                X = new float[segments + 1];
                Y = new float[segments + 1];
                DrawX = new float[segments + 1];
                DrawY = new float[segments + 1];
            }
        }

        private readonly FeatherChain _tail = new FeatherChain(12);
        private bool _feathersReady = false;

        private readonly Streamer[] _crest = new Streamer[] { new Streamer(), new Streamer(), new Streamer() };
        private readonly LightTrail _tipNear = new LightTrail(), _tipFar = new LightTrail();
        private bool _hasCrest;
        private readonly float[,] _wx = new float[WingGrid + 1, WingGrid + 1];
        private readonly float[,] _wy = new float[WingGrid + 1, WingGrid + 1];

        private int _star = 1;
        private PhoenixStage _stage = PhoenixCatalog.Get(1);
        private Heading _head = Heading.Of(0f), _body = Heading.Of(0f);     // turning around: the head goes first, the body comes after it
        private float _bodyX, _bodyY;           // middle of the body on screen
        private float _bodyPitch = 0f;
        private float _lean = 0f;               // _bodyPitch without the rearing up of a turn
        private float _headPitch = 0f;
        private double _flap = 0.0;
        private double _wave = 0.0;
        private float _flight = 0f;             // 0 = hovering, 1 = fast flight
        private float _velX = 0f, _velY = 0f;
        private float _prevHeadX = float.NaN, _prevHeadY = float.NaN;
        private float _evolveGlow = 0f;

        public PhoenixRenderer(DragonAssetBundle assets) : base(assets) { }

        public int Star
        {
            get { return _star; }
            set
            {
                int star = Math.Max(1, Math.Min(PhoenixCatalog.MaxStar, value));
                if (star == _star) return;
                _star = star;
                _stage = PhoenixCatalog.Get(star);
                _feathersReady = false;
            }
        }

        public override MascotKind Kind { get { return MascotKind.Phoenix; } }

        public override int FormStar
        {
            get { return Star; }
            set { Star = value; }
        }

        // ---------------------------------------------------------------- placement used by the windows

        // Space the bird needs while flying to the right, around its head joint, in pixels at scale 1.
        public override RectangleF GetFlightBox()
        {
            float left = -HeadJoint.X - 80f - 0.89f * _stage.TailW;
            float right = (_stage.Beak.X - HeadPivot.X) * _stage.HeadSize / Tex + 14f;
            float top = 10f - 0.95f * _stage.NearWing;
            float bottom = 10f + 0.56f * _stage.NearWing;
            return RectangleF.FromLTRB(left * UnitPx, top * UnitPx, right * UnitPx, bottom * UnitPx);
        }

        // Resting: the belly sits on the nest cushion.
        public override PointF GetPerchHeadOffset(float scale)
        {
            return new PointF(HeadJoint.X * UnitPx * scale, (HeadJoint.Y - 88f) * UnitPx * scale);
        }

        // The phoenix circles in a lying figure of eight instead of bobbing on the spot.
        public override PointF GetHoverSway(double time, float scale)
        {
            return new PointF((float)Math.Sin(time * 1.35) * 34f * scale, (float)Math.Sin(time * 2.7) * 21f * scale);
        }

        public override float SlitherGain { get { return 2.3f; } }
        public override float SlitherRate { get { return 6.4f; } }

        protected override float GetNaturalMouthAngleDeg()
        {
            float deg = (float)(HeadAngle() * 180.0 / Math.PI);
            return FacingSign >= 0f ? deg : 180f - deg;
        }

        protected override void GetOpenJawsMouthWorldPos(float scale, out float mx, out float my)
        {
            float u = _stage.HeadSize / Tex;
            PointF p = Place(_head, Jx[0], Jy[0], HeadAngle(), scale * UnitPx,
                (_stage.Beak.X - HeadPivot.X) * u, (_stage.Beak.Y - HeadPivot.Y) * u, 0f);
            mx = p.X;
            my = p.Y;
        }

        // ---------------------------------------------------------------- simulation

        public override void ResetPose(float x, float y)
        {
            base.ResetPose(x, y);
            for (int i = 1; i < MaxSpineJoints; i++) { Jx[i] = x; Jy[i] = y; }
            _head = _body = _turn.HeadingAt(0f);
            _bodyPitch = 0f;
            _lean = 0f;
            _headPitch = 0f;
            _velX = 0f;
            _velY = 0f;
            _prevHeadX = float.NaN;
            _prevHeadY = float.NaN;
            _bodyX = x;
            _bodyY = y;
            _feathersReady = false;
            _tipNear.Reset();
            _tipFar.Reset();
            foreach (Streamer c in _crest) c.Reset();
        }

        public override void PlayEvolution(float scale)
        {
            _evolveGlow = 1f;
            for (int i = 0; i < 40; i++)
            {
                double a = i * Math.PI * 2.0 / 40.0 + _rng.NextDouble() * 0.15;
                float spd = (150f + (float)_rng.NextDouble() * 190f) * Math.Max(0.7f, scale);
                Particle3D p = new Particle3D();
                p.X = _bodyX;
                p.Y = _bodyY;
                p.VX = (float)Math.Cos(a) * spd;
                p.VY = (float)Math.Sin(a) * spd;
                p.IsBreath = true;
                p.AngleRad = (float)a;
                p.VfxSpriteIdx = i % 2;
                p.Stretch = 1.6f;
                p.Size = (26f + (float)_rng.NextDouble() * 16f) * Math.Max(0.6f, scale);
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
                float smooth = Ease(dt, 12f);
                _velX += ((headX - _prevHeadX) / dt - _velX) * smooth;
                _velY += ((headY - _prevHeadY) / dt - _velY) * smooth;
            }
            _prevHeadX = headX;
            _prevHeadY = headY;

            float awake = 1f - PerchBlend;
            float k = UnitPx * scale;
            _flight += (Math.Min(1f, speed / 520f) * awake - _flight) * Ease(dt, 6f);
            _turn.Step(dt, FacingSign);
            _head = _turn.HeadingAt(0f);
            _body = _turn.HeadingAt(BodyLag);
            if (_body.Sin > 0.2f)
            {
                // The wings trade places: their light starts anew once the bird has come around.
                _tipNear.Reset();
                _tipFar.Reset();
            }

            // One wing beat takes 1.28 s in the art pack; small birds and fast flight beat quicker.
            _flap += dt * (4.9 + 3.6 * _flight + 5.0 * _body.Sin) * (1.42 - 0.08 * _star) * awake;
            _wave += dt * ((3.9 + 2.6 * _flight) * awake + 1.3 * PerchBlend);

            StepBodyPose(dt, headAng, awake);

            Jx[0] = headX;
            Jy[0] = headY;
            Jang[0] = headAng;
            PointF joint = Place(0f, 0f, _bodyPitch, k, HeadJoint.X, HeadJoint.Y);
            float bob = (float)Math.Sin(_flap) * 7f * awake + (float)Math.Sin(_animTime * 1.9) * 2f * PerchBlend;
            _bodyX = headX - joint.X;
            _bodyY = headY - joint.Y + bob * k;

            StepFeathers(dt, k, awake);
            StepWorn(dt, k, scale, speed, awake, whiskerCode);
            _feathersReady = true;
            PublishBodyPoints(k, jointCount);

            StepSleepBubbles(dt, headX, headY, scale);
            StepParticles(dt, realm, scale, speed, jointCount);
        }

        // The head leads, the body follows later and softer: that delay is what makes the flight weave.
        private void StepBodyPose(float dt, float headAng, float awake)
        {
            float forward = _velX * FacingSign;
            float climb = (float)Math.Atan2(_velY, Math.Max(170f, forward)) * 0.85f;
            climb = Clamp(climb, -0.62f, 0.52f);

            float aim = (FacingSign >= 0f ? headAng : 180f - headAng) % 360f;
            if (aim > 180f) aim -= 360f;
            if (aim < -180f) aim += 360f;
            aim = Clamp(aim, -46f, 24f) * (float)(Math.PI / 180.0);

            float aiming = Math.Max(_roarLiftBlend, PerchBlend);
            float headGoal = climb + (aim - climb) * aiming
                           + 0.09f * (float)Math.Sin(_wave) * awake
                           + 0.30f * SleepBlend;
            float bodyGoal = climb * 0.75f * (1f - aiming)
                           - 0.13f * _roarLiftBlend * awake
                           + 0.11f * (float)Math.Sin(_wave - 1.0) * awake
                           - 0.05f * PerchBlend;
            _headPitch += (headGoal - _headPitch) * Ease(dt, 13f);
            _lean += (bodyGoal - _lean) * Ease(dt, 5.5f);
            _bodyPitch = _lean - 0.26f * _body.Sin * awake;     // rears up while it swings around, like a bird that brakes
        }

        private void StepFeathers(float dt, float k, float awake)
        {
            PointF root = Place(_bodyX, _bodyY, _bodyPitch, k, -80f, 7f);
            float tailLen = _stage.TailW * TailPivot.X / Tex * k;
            StepChain(_tail, dt, root, tailLen, 0.04f, 0.10f * awake + 0.45f * PerchBlend,
                15f, 7f, 0.15f * awake + 0.02f, 3.2f, 1.0f);
        }

        // Silk, crest plumes and the light behind the eye and the wing tips.
        private void StepWorn(float dt, float k, float scale, float speed, float awake, int crestCode)
        {
            _cloth += dt * (3.0 + Math.Min(5.0, speed * 0.010)) * (1.0 - 0.6 * SleepBlend);
            _sway += (Clamp(-speed * 0.0011f, -0.5f, 0f) - _sway) * Ease(dt, 5f);
            float lean = _bodyPitch * 1.3f, length = CapeLength * k;
            _scarfNear.Step(dt, Place(_bodyX, _bodyY, _bodyPitch, k, -6f, -62f), RestAngle(-0.16f - lean), 0.22f * awake + 0.75f * PerchBlend, length, 0.34f * awake + 0.03f, 5.4f, _cloth, awake);
            _scarfFar.Step(dt, Place(_bodyX, _bodyY, _bodyPitch, k, 22f, -70f), RestAngle(-0.36f - lean), 0.12f * awake + 0.80f * PerchBlend, length * 1.1f, 0.38f * awake + 0.03f, 4.8f, _cloth * 0.93 + 1.4, awake);

            GearFrame head = HeadFrame(0f, 0f, k);
            _hasCrest = crestCode > 0;
            float plume = (crestCode == 4 ? 128f : 100f) * Math.Max(0.6f, _stage.HeadSize / 224f) * scale;
            for (int i = 0; i < 3; i++)
            {
                V3 root = OnHead(head, CrestRoots[i].X, CrestRoots[i].Y);
                _crest[i].Step(dt, new PointF(root.X, root.Y), RestAngle(-1.25f + i * 0.33f - _headPitch), 1.15f + 0.30f * PerchBlend, plume * (1f - 0.12f * i), 0.16f * awake + 0.04f, 4.2f, _cloth * 0.9 + i * 0.9, awake);
            }

            V3 eye = OnHead(head, _stage.Eye.X, _stage.Eye.Y);
            _eyeTrail.Step(dt, new PointF(eye.X, eye.Y));
            _tipNear.Step(dt, WingPoint(NearWing(), _bodyX, _bodyY, k, 60f, 28f));
            _tipFar.Step(dt, WingPoint(FarWing(), _bodyX, _bodyY, k, 60f, 28f));
        }

        private static readonly PointF[] CrestRoots = new PointF[] { new PointF(285f, 128f), new PointF(238f, 165f), new PointF(205f, 225f) };

        // Coordinates of the 512 px head picture, turned with the head. winX, winY: 0 for screen coordinates.
        private GearFrame HeadFrame(float winX, float winY, float k)
        {
            return TurnedFrame(Jx[0] - winX, Jy[0] - winY, HeadAngle(), _head, k * _stage.HeadSize / Tex);
        }

        private static V3 OnHead(GearFrame head, float tx, float ty)
        {
            return head.At(tx - HeadPivot.X, HeadPivot.Y - ty, 0f);
        }

        // elevation: angle below the horizontal at the root; droop: how much further the tip hangs.
        private void StepChain(
            FeatherChain c, float dt, PointF root, float length, float elevation, float droop,
            float rootRate, float tipRate, float waveAmp, float waveTurns, float phase)
        {
            int n = c.Segments;
            float seg = length / n;
            float maxBend = 4.6f / n;

            // Air streaming past the bird: carries every movement of the body down the feather as a soft wave,
            // even while it hovers on the spot.
            float wind = length * 0.85f * (1f - PerchBlend) * dt;

            c.X[0] = root.X;
            c.Y[0] = root.Y;
            c.DrawX[0] = root.X;
            c.DrawY[0] = root.Y;

            float prev = RestAngle(elevation - _bodyPitch * 1.3f);
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                float rest = RestAngle(elevation - _bodyPitch * 1.3f * (1f - 0.6f * t) + droop * t);
                float ang = rest;
                if (_feathersReady)
                {
                    float rate = rootRate + (tipRate - rootRate) * (float)Math.Sqrt(t);
                    ang = (float)Math.Atan2(
                        c.Y[i] + (float)Math.Sin(rest) * wind - c.Y[i - 1],
                        c.X[i] + (float)Math.Cos(rest) * wind - c.X[i - 1]);
                    ang += AngleDiff(rest, ang) * Ease(dt, rate);
                    ang = prev + Clamp(AngleDiff(ang, prev), -maxBend, maxBend);
                }
                prev = ang;

                c.X[i] = c.X[i - 1] + (float)Math.Cos(ang) * seg;
                c.Y[i] = c.Y[i - 1] + (float)Math.Sin(ang) * seg;

                double drawn = ang + waveAmp * (0.22f + 0.78f * t) * Math.Sin(_wave - 1.6 - waveTurns * t - phase);
                c.DrawX[i] = c.DrawX[i - 1] + (float)Math.Cos(drawn) * seg;
                c.DrawY[i] = c.DrawY[i - 1] + (float)Math.Sin(drawn) * seg;
            }
        }

        // Direction a feather wants to point: backwards, swinging through below while the bird turns around.
        private float RestAngle(float elevation)
        {
            return (float)Math.Atan2(
                Math.Sin(elevation) + 0.8 * (1.0 - Math.Abs(_body.Cos)),
                -_body.Cos * Math.Cos(elevation));
        }

        // Points the overlay window centers itself on; embers rise from them too.
        private void PublishBodyPoints(float k, int jointCount)
        {
            float wing = _stage.NearWing;
            PointF up = Place(_bodyX, _bodyY, 0f, k, -0.55f * wing, -0.95f * wing);
            PointF down = Place(_bodyX, _bodyY, 0f, k, -0.55f * wing, 0.56f * wing);
            PointF beak = Place(_head, Jx[0], Jy[0], 0f, k, 0.4f * _stage.HeadSize, 0f, 0f);
            for (int i = 1; i < jointCount; i++)
            {
                if (i == 1) { Jx[i] = up.X; Jy[i] = up.Y; }
                else if (i == 2) { Jx[i] = down.X; Jy[i] = down.Y; }
                else if (i == 3) { Jx[i] = beak.X; Jy[i] = beak.Y; }
                else
                {
                    int node = Math.Max(2, _tail.Segments - (i - 4) % 5);
                    Jx[i] = _tail.DrawX[node];
                    Jy[i] = _tail.DrawY[node];
                }
            }
        }

        // ---------------------------------------------------------------- drawing

        // Middle and radius of the crown in the head picture of every star, and how far the skull slopes to the front.
        private static readonly float[][] CrownSeat = new float[][]
        {
            new float[] { 338f, 172f, 88f, 0.18f },
            new float[] { 338f, 178f, 66f, 0.45f },
            new float[] { 346f, 182f, 66f, 0.45f },
            new float[] { 342f, 155f, 78f, 0.40f },
            new float[] { 346f, 160f, 84f, 0.40f }
        };

        protected override void DrawMascot(
            Graphics g, int winX, int winY, int clipW, int clipH,
            RealmInfo realm, DragonVisualLoadout gear, float scale, int jointCount,
            float speed, bool forceEyesClosed, float comboHeat)
        {
            int skin = Math.Max(0, Math.Min(SkinStyle.Count - 1, gear.SkinCode));
            _style = SkinStyle.Get(skin);
            PhoenixStageArt art = _assets.GetPhoenixArt(_star, skin);
            int slots = 16 * (16 + _star * SkinStyle.Count + skin);
            float k = UnitPx * scale;
            float bx = _bodyX - winX, by = _bodyY - winY;
            float awake = 1f - PerchBlend;
            float nearSide = _body.NearSide;
            float legSwing = 0.14f * (float)Math.Sin(_flap - 0.6) * awake;
            Color trail = skin == 0 ? realm.GlowColor : _style.Trail;
            float streak = Clamp((speed - 160f) / 420f, 0f, 1f) * awake * 0.75f * Clamp(1f - _body.Sin * 5f, 0f, 1f);
            GearFrame head = HeadFrame(winX, winY, k);

            if (_evolveGlow > 0.01f) DrawEvolutionBurst(bx, by, _stage.NearWing * k * (1.5f - 0.4f * _evolveGlow), _evolveGlow, realm);

            BeginMeshLayer(clipW, clipH);
            _tipFar.Draw(_lights, winX, winY, 1.4f * scale, Mix(trail, Color.White, 0.5f), trail, streak * 0.7f);
            DrawLights();
            DrawWing(art.Wing, slots, FarWing(), bx, by, k, clipW, clipH);
            // Seen from the front, both wings spread out behind the body.
            bool bothBehind = Math.Abs(_body.Cos) < 0.55f * _body.Sin;
            if (bothBehind) DrawWing(art.Wing, slots + 8, NearWing(), bx, by, k, clipW, clipH);
            CompositeMeshLayer();

            int halo = gear.HatCode == 4 ? 2 : (_star >= PhoenixCatalog.MaxStar ? 1 : 0);
            HeadRoom = (halo == 2 ? 114f : (halo == 1 ? 97f : (gear.HatCode > 0 || _star == 1 ? 74f : 62f))) * scale;
            if (halo > 0) DrawHalo(head.Then(236f - HeadPivot.X, HeadPivot.Y - 200f, 0f, 0f, 0f, 0f, scale * 0.92f / head.Scale), halo, realm.GlowColor);
            if (gear.RobeCode > 0) DrawCape(winX, winY, k, gear.RobeCode, false);

            DrawLeg(art.Leg, slots, bx, by, k, scale, legSwing, -nearSide, gear, clipW, clipH);
            DrawFeather(art.Tail, slots + 3, _tail, winX, winY, TailPivot, _stage.TailW * k, _stage.TailH * k, k, clipW, clipH);
            DrawPart(art.Body, slots + 4, _body, new PointF(bx, by), _bodyPitch - 0.03f, k, new PointF(256f, 256f), 310f, 296f, 1f, 1f, clipW, clipH);
            DrawLeg(art.Leg, slots, bx, by, k, scale, legSwing, nearSide, gear, clipW, clipH);

            if (gear.ArmorCode > 0)
            {
                GearBatch b = NextBatch();
                b.Add(GearModels.Breast(gear.ArmorCode), TurnedFrame(bx, by, _bodyPitch - 0.03f, _body, k).Then(0f, -12f, 0f, 0f, 0f, 0f, 3.55f), 1);
                b.Draw(Target);
            }

            // The head throws a soft shadow on the breast it stands in front of.
            PointF nape = Place(bx, by, _bodyPitch, k, 78f, -8f);
            _lights.Shade(nape.X, nape.Y, 190f * k, 130f * k, 0f, 0.30f);
            DrawLights();

            GearFrame neck = head.Then(272f - HeadPivot.X, HeadPivot.Y - 432f, 0f, 0f, 0.30f, 0f, k * 2.35f / head.Scale).Then(0f, 0f, 0f, 0.95f, 0f, 0f, 1f).Then(0f, 0f, 0f, 0f, 0.34f, 0f, 1f);
            if (gear.RobeCode > 0) DrawNeckPiece(neck, gear.RobeCode, -1);
            float[] seat = CrownSeat[_star - 1];
            GearFrame crown = head.Then(seat[0] - HeadPivot.X, HeadPivot.Y - seat[1], 0f, 0f, gear.HatCode == 3 ? seat[3] * 0.35f : seat[3], 0f, 1f)
                .Then(0f, 0f, 0f, 0.70f + 0.05f * (float)Math.Sin(_animTime * 1.1), 0.08f, -0.08f, seat[2] / GearModels.CrownRadius);
            if (gear.HatCode > 0) DrawHat(crown, gear.HatCode, -1);
            if (_hasCrest && gear.WhiskerCode > 0) DrawCrest(winX, winY, scale, gear.WhiskerCode);

            bool eyesClosed = forceEyesClosed || SleepBlend > 0.45f || IsBlinking;
            DrawPart(eyesClosed ? art.HeadAsleep : art.Head, slots + (eyesClosed ? 6 : 7), _head, new PointF(Jx[0] - winX, Jy[0] - winY), HeadAngle(),
                k, HeadPivot, _stage.HeadSize, _stage.HeadSize, 1f, 1f, clipW, clipH);
            CompositeMeshLayer();

            if (gear.RobeCode > 0) DrawNeckPiece(neck, gear.RobeCode, 1);
            if (gear.HatCode > 0) DrawHat(crown, gear.HatCode, 1);
            if (!eyesClosed && (gear.EyeCode > 0 || comboHeat > 0.2f))
            {
                // From the front both eyes shine, one on each side of the head.
                for (int side = -1; side <= 1; side += 2)
                {
                    float seen = side * _head.Cos + 0.45f * _head.Sin;
                    if (seen <= 0.05f) continue;
                    V3 e = head.At(_stage.Eye.X - HeadPivot.X, HeadPivot.Y - _stage.Eye.Y, 52f * side * _head.NearSide);
                    DrawEye(e.X, e.Y, Math.Max(2.4f, _stage.Eye.Width * head.Scale * (_star == 1 ? 0.62f : 1.05f)) * Math.Min(1f, 0.35f + seen), (HeadAngle() + 0.12f) * _head.NearSide, gear.EyeCode, realm, speed, comboHeat, winX, winY, _eyeTrail);
                }
            }

            if (gear.RobeCode > 0) DrawCape(winX, winY, k, gear.RobeCode, true);
            _tipNear.Draw(_lights, winX, winY, 1.7f * scale, Mix(trail, Color.White, 0.5f), trail, streak);
            if (!bothBehind)
            {
                PointF joint = Place(bx, by, _bodyPitch, k, -20f, -8f);
                _lights.Shade(joint.X, joint.Y, 230f * k, 150f * k, 0f, 0.34f * Math.Abs(_body.Cos));
                DrawLights();
                DrawWing(art.Wing, slots + 8, NearWing(), bx, by, k, clipW, clipH);
            }
            CompositeMeshLayer();
            for (int i = bothBehind ? 0 : 1; i < 2 && gear.ArmorCode > 0; i++)
            {
                float side = i == 0 ? -nearSide : nearSide;
                PointF p = Place(_body, bx, by, _bodyPitch, k, 0f, -22f, side * WingRoot);
                _lights.Shade(p.X, p.Y + 8f * scale, 130f * k, 120f * k, 0f, 0.42f);
                DrawLights();
                GearBatch b = NextBatch();
                b.Add(GearModels.Shoulder(gear.ArmorCode), TurnedFrame(p.X, p.Y, _bodyPitch + WingAngle(NearWing()) * 0.35f, _body, k).Then(0f, 0f, 0f, 0.15f, 0f, 0f, 2.25f), 0);
                b.Draw(Target);
            }

            RenderHdrVolumetricBreathAndParticles(g, winX, winY, clipW, clipH, gear.BreathCode, scale);
        }

        private float CapeLength { get { return 290f + 34f * _star; } }

        private void DrawCape(int winX, int winY, float k, int code, bool front)
        {
            GearBatch b = NextBatch();
            float length = CapeLength * k;
            Silk.Ribbon(b, GearModels.RobeSilk(code), front ? _scarfNear : _scarfFar, winX, winY, (front ? 33f : 36f) * k, length, front ? 20f : -10f, _cloth + (front ? 2.0 : 0.0), 0.5f);
            b.Draw(Target);
        }

        private void DrawNeckPiece(GearFrame neck, int code, int part)
        {
            GearBatch b = NextBatch();
            b.Add(GearModels.Collar(code), neck, part);
            b.Draw(Target);
        }

        // Three plumes that stream from the back of the head, each ending in a jewel of light.
        private void DrawCrest(int winX, int winY, float scale, int code)
        {
            Color c = code == 1 ? Color.FromArgb(255, 120, 30) : (code == 2 ? Color.FromArgb(50, 240, 170) : (code == 3 ? Color.FromArgb(110, 190, 255) : ColorFromHsv((float)((_animTime * 70.0) % 360.0), 0.6f, 1f)));
            for (int i = 2; i >= 0; i--)
            {
                PointF[] path = new PointF[28];
                for (int n = 0; n < path.Length; n++)
                {
                    PointF p = _crest[i].At(n / (path.Length - 1f));
                    path[n] = new PointF(p.X - winX, p.Y - winY);
                }
                DrawStrand(path, (2.5f - 0.3f * i) * scale, code, 1f, i + 1);
                PointF end = path[path.Length - 1];
                float beat = 0.8f + 0.2f * (float)Math.Sin(_animTime * 3.4 + i * 1.7);
                _lights.Add(LightBatch.Disc, end.X, end.Y, 26f * scale, 26f * scale, 0f, c, 0.9f * beat);
                _lights.Add(LightBatch.Star, end.X, end.Y, 34f * scale, 34f * scale, 0.3f, Mix(c, Color.White, 0.6f), beat);
            }
            DrawLights();
        }

        // side: +1 the right leg, -1 the left one. Which of them is the near one changes gradually while the bird turns.
        private void DrawLeg(Bitmap art, int slots, float bx, float by, float k, float scale, float swing, float side, DragonVisualLoadout gear, int clipW, int clipH)
        {
            float near = _body.Nearness(side);
            bool far = near < 0.5f;
            float picture = far ? 116f : 133f, size = 116f + 17f * near;
            float angle = _bodyPitch + 0.57f - 0.55f * PerchBlend + (0.20f - 0.05f * PerchBlend) * near + swing;
            PointF hip = Place(_body, bx, by, _bodyPitch, k, 30f - 64f * near, 49f + 2f * near - 14f * PerchBlend, side * 34f);
            DrawPart(art, slots + (far ? 1 : 5), _body, hip, angle, k, new PointF(180f, 145f), picture, picture, size / picture, 0.70f + 0.30f * near, clipW, clipH);
            CompositeMeshLayer();

            float t = size / Tex;
            Func<float, float, PointF> at = delegate(float tx, float ty) { return Place(hip.X, hip.Y, angle, k, (tx - 180f) * t, (ty - 145f) * t); };
            if (gear.ArmorCode > 0)
            {
                PointF p = at(200f, 308f);
                GearBatch b = NextBatch();
                b.Add(GearModels.Anklet(gear.ArmorCode), TurnedFrame(p.X, p.Y, angle, _body, k).Then(0f, 0f, 0f, 0f, -0.95f, 0f, 1f).Then(0f, -6f, 0f, 0.8f, 0f, 0f, far ? 0.95f : 1.1f), 1);
                b.Draw(Target);
            }
            if (gear.ClawCode > 0)
                DrawClaws(at(335f, 392f), new PointF[] { at(462f, 325f), at(462f, 438f), at(375f, 482f), at(262f, 462f) }, (far ? 0.66f : 0.76f) * scale, gear.ClawCode, far, far ? 1 : 5, clipW, clipH);
        }

        private float HeadAngle()
        {
            return 0.08f + _headPitch + 0.055f * (float)Math.Sin(_flap - 0.9) * (1f - PerchBlend);
        }

        // Rotates a rig offset, turns it with the body and moves it to an anchor on screen.
        private PointF Place(float anchorX, float anchorY, float angle, float k, float x, float y)
        {
            return Place(_body, anchorX, anchorY, angle, k, x, y, 0f);
        }

        // aside: how far it lies to the right of the middle of the bird.
        private static PointF Place(Heading h, float anchorX, float anchorY, float angle, float k, float x, float y, float aside)
        {
            float cs = (float)Math.Cos(angle), sn = (float)Math.Sin(angle);
            return new PointF(anchorX + k * ((x * cs - y * sn) * h.Cos - aside * h.Sin), anchorY + k * (x * sn + y * cs));
        }

        // A little more picture than there are pixels on screen: turned feathers stay crisp.
        private const float Dense = 1.2f;

        private PremulTextureBuffer LightPart(Bitmap art, int slot, float w, float h, float k, float dim, float xx, float xy, float yx, float yy)
        {
            SkinSurface s = GetSurface(slot, art, w * k * Dense, h * k * Dense);
            s.Aim(xx, xy, yx, yy);
            return s.Light(Target, _style, _animTime, dim, UnitPx / Math.Max(0.4f * UnitPx, k * Dense), slot & 15);
        }

        // w, h: size the picture is prepared for; grow: how much bigger it is drawn right now.
        private void DrawPart(Bitmap art, int slot, Heading way, PointF anchor, float angle, float k, PointF pivot, float w, float h, float grow, float dim, int clipW, int clipH)
        {
            float cs = (float)Math.Cos(angle), sn = (float)Math.Sin(angle);
            PremulTextureBuffer tex = LightPart(art, slot, w, h, k, dim, way.Cos * cs, sn, -way.Cos * sn, cs);
            k *= grow;
            float x0 = -pivot.X * w / Tex, x1 = (Tex - pivot.X) * w / Tex;
            float y0 = -pivot.Y * h / Tex, y1 = (Tex - pivot.Y) * h / Tex;
            if (way.Sin != 0f)
            {
                LaySolid(Relief.Of(art), TurnedFrame(anchor.X, anchor.Y, angle, way, k), way, x0, y0, x1 - x0, y1 - y0, 0f, 20);
                DrawSolid(tex, Relief.Of(art), 21, 21, w * k, anchor, 1500f * k, clipW, clipH);
                return;
            }
            PointF a = Place(way, anchor.X, anchor.Y, angle, k, x0, y0, 0f);
            PointF b = Place(way, anchor.X, anchor.Y, angle, k, x1, y0, 0f);
            PointF c = Place(way, anchor.X, anchor.Y, angle, k, x1, y1, 0f);
            PointF d = Place(way, anchor.X, anchor.Y, angle, k, x0, y1, 0f);
            DrawQuad(tex, a.X, a.Y, b.X, b.Y, c.X, c.Y, d.X, d.Y, 0f, 1f, 0f, 1f, clipW, clipH);
        }

        private struct WingShape
        {
            public PointF Joint, Pivot;
            public float W, H, Rest, Folded, Beat, Dim;
            public float PictureW, PictureH;    // size its picture is prepared for
            public float Side;                  // +1 the right wing, -1 the left one
        }

        private const float WingRoot = 30f;     // from the middle of the body to the shoulder, sideways
        private const float BodyLag = 0.045f;   // seconds the body turns after the head

        // The wing on the near side and the one behind the body. They trade places while the bird turns, so each of them
        // slowly takes over the shape of the other.
        private WingShape NearWing() { return BlendWing(_body.NearSide); }
        private WingShape FarWing() { return BlendWing(-_body.NearSide); }

        private WingShape BlendWing(float side)
        {
            WingShape a = FarShape(), b = NearShape();
            float t = _body.Nearness(side);
            WingShape w = t >= 0.5f ? b : a;
            w.Side = side;
            w.Joint = new PointF(a.Joint.X + (b.Joint.X - a.Joint.X) * t, a.Joint.Y + (b.Joint.Y - a.Joint.Y) * t);
            w.Pivot = new PointF(a.Pivot.X + (b.Pivot.X - a.Pivot.X) * t, a.Pivot.Y + (b.Pivot.Y - a.Pivot.Y) * t);
            w.W = a.W + (b.W - a.W) * t;
            w.H = a.H + (b.H - a.H) * t;
            w.Rest = a.Rest + (b.Rest - a.Rest) * t;
            w.Folded = a.Folded + (b.Folded - a.Folded) * t;
            w.Beat = a.Beat + (b.Beat - a.Beat) * t;
            w.Dim = a.Dim + (b.Dim - a.Dim) * t;
            return w;
        }

        private WingShape NearShape()
        {
            WingShape w = new WingShape();
            w.Joint = new PointF(12f, -26f); w.Pivot = new PointF(453f, 397f);
            w.W = w.H = w.PictureW = w.PictureH = _stage.NearWing;
            w.Dim = 1f;
            w.Rest = 0.04f; w.Folded = -0.46f; w.Beat = (float)_flap;
            return w;
        }

        private WingShape FarShape()
        {
            WingShape w = new WingShape();
            w.Joint = new PointF(40f, -43f); w.Pivot = new PointF(450f, 400f);
            w.W = w.PictureW = _stage.FarWingW;
            w.H = w.PictureH = _stage.FarWingH;
            w.Dim = 0.70f;
            w.Rest = 0.68f; w.Folded = -0.34f; w.Beat = (float)_flap + 0.19f;
            return w;
        }

        private float Fold { get { return PerchBlend * PerchBlend * (3f - 2f * PerchBlend); } }

        private float WingAngle(WingShape w)
        {
            float flying = w.Rest + 0.29f * (float)Math.Cos(w.Beat);
            return flying + (w.Folded - flying) * Fold;
        }

        // How far the wing is opened at some distance from the shoulder: 1 = flat towards the viewer, below 0 = seen from behind.
        private float WingOpen(WingShape w, float reach)
        {
            float open = 0.24f + 0.76f * (float)Math.Cos(w.Beat - 0.85f * reach);
            open *= 1.4f - 0.4f * open * open;      // hurry through the moment the wing is seen edge-on
            open += (0.92f - open) * 0.45f * _body.Sin;     // spread wide while turning
            return open + (0.34f + 0.012f * (float)Math.Sin(_animTime * 1.9) - open) * Fold;
        }

        // The wing beats by folding vertically; the tips follow the shoulder a moment later, so it bends like a real one,
        // and a small wave runs out through the flight feathers.
        private PointF WingPoint(WingShape w, float bx, float by, float k, float tx, float ty)
        {
            float u = tx - w.Pivot.X, v = ty - w.Pivot.Y, fold = Fold;
            float reach = (float)Math.Sqrt(u * u + v * v) / 600f;
            float width = w.W * ((1f - 0.10f * (float)Math.Sin(w.Beat)) * (1f - fold) + 0.80f * fold);
            float ripple = 11f * reach * reach * (float)Math.Sin(_wave * 2.3 - reach * 5.0 + ty * 0.012) * (1f - fold) * (0.6f + 0.8f * _flight);
            PointF anchor = Place(_body, bx, by, _bodyPitch, k, w.Joint.X, w.Joint.Y, w.Side * WingRoot);
            float x = u * width / Tex, y = v * w.H / Tex * WingOpen(w, reach) + ripple;
            // From the front a wing points sideways, away from the body.
            float aside = _body.Sin == 0f ? 0f : w.Side * 0.72f * (float)Math.Sqrt(x * x + 0.35f * y * y);
            return Place(_body, anchor.X, anchor.Y, _bodyPitch + WingAngle(w), k, x, y, aside);
        }

        private void DrawWing(Bitmap art, int slot, WingShape w, float bx, float by, float k, int clipW, int clipH)
        {
            for (int r = 0; r <= WingGrid; r++)
                for (int c = 0; c <= WingGrid; c++)
                {
                    PointF p = WingPoint(w, bx, by, k, c * Tex / WingGrid, r * Tex / WingGrid);
                    _wx[r, c] = p.X;
                    _wy[r, c] = p.Y;
                }

            float angle = _bodyPitch + WingAngle(w), open = WingOpen(w, 0.6f), cs = (float)Math.Cos(angle), sn = (float)Math.Sin(angle), side = _body.Cos;
            float flat = Clamp(open * 1.4f, -1f, 1f);
            // Raised wings catch the light, lowered ones turn away from it.
            PremulTextureBuffer tex = LightPart(art, slot, w.PictureW, w.PictureH, k, w.Dim * (0.95f + 0.09f * flat), side * cs, sn, -side * sn * flat, cs * flat);
            for (int r = 0; r < WingGrid; r++)
                for (int c = 0; c < WingGrid; c++)
                    DrawQuad(tex,
                        _wx[r, c], _wy[r, c], _wx[r, c + 1], _wy[r, c + 1],
                        _wx[r + 1, c + 1], _wy[r + 1, c + 1], _wx[r + 1, c], _wy[r + 1, c],
                        c / (float)WingGrid, (c + 1) / (float)WingGrid, r / (float)WingGrid, (r + 1) / (float)WingGrid,
                        clipW, clipH);
        }

        // Lays the feather picture along its chain, from the quill (pivot) out to the tip (left edge of the picture).
        private void DrawFeather(Bitmap art, int slot, FeatherChain c, int winX, int winY, PointF pivot, float w, float h, float k, int clipW, int clipH)
        {
            int n = c.Segments;
            float tx = c.DrawX[0] - c.DrawX[n], ty = c.DrawY[0] - c.DrawY[n], tl = Math.Max(0.001f, (float)Math.Sqrt(tx * tx + ty * ty));
            PremulTextureBuffer tex = LightPart(art, slot, w / k, h / k, k, 0.94f, tx / tl, ty / tl, -ty / tl, tx / tl);
            float up = -pivot.Y * h / Tex, down = (Tex - pivot.Y) * h / Tex;

            // The bit of picture behind the pivot lies hidden under the body.
            float dx = c.DrawX[0] - c.DrawX[1], dy = c.DrawY[0] - c.DrawY[1];
            float ext = (Tex - pivot.X) / pivot.X * n;
            float px = c.DrawX[0] + dx * ext - winX, py = c.DrawY[0] + dy * ext - winY;
            float len = Math.Max(0.001f, (float)Math.Sqrt(dx * dx + dy * dy));
            float nx = -dy / len, ny = dx / len;
            float ax = px + nx * up, ay = py + ny * up, bx = px + nx * down, by = py + ny * down;
            float u = 1f;

            for (int i = 0; i <= n; i++)
            {
                int i0 = Math.Max(0, i - 1), i1 = Math.Min(n, i + 1);
                dx = c.DrawX[i1] - c.DrawX[i0];
                dy = c.DrawY[i1] - c.DrawY[i0];
                len = Math.Max(0.001f, (float)Math.Sqrt(dx * dx + dy * dy));
                nx = dy / len;
                ny = -dx / len;
                px = c.DrawX[i] - winX;
                py = c.DrawY[i] - winY;
                float ax2 = px + nx * up, ay2 = py + ny * up, bx2 = px + nx * down, by2 = py + ny * down;
                float u2 = pivot.X / Tex * (1f - i / (float)n);
                DrawQuad(tex, ax2, ay2, ax, ay, bx, by, bx2, by2, u2, u, 0f, 1f, clipW, clipH);
                ax = ax2; ay = ay2; bx = bx2; by = by2; u = u2;
            }
        }

        // Corners in picture order: top left, top right, bottom right, bottom left. u/v are 0..1.
        private void DrawQuad(PremulTextureBuffer tex,
            float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3,
            float u0, float u1, float v0, float v1, int clipW, int clipH)
        {
            float um = tex.Width - 1.001f, vm = tex.Height - 1.001f;
            u0 *= um; u1 *= um; v0 *= vm; v1 *= vm;
            RasterizeTexturedTri(x0, y0, u0, v0, x1, y1, u1, v0, x2, y2, u1, v1, tex, clipW, clipH);
            RasterizeTexturedTri(x0, y0, u0, v0, x2, y2, u1, v1, x3, y3, u0, v1, tex, clipW, clipH);
        }

        private static float Ease(float dt, float rate)
        {
            return 1f - (float)Math.Exp(-dt * rate);
        }

        private static float Clamp(float v, float lo, float hi)
        {
            return Math.Max(lo, Math.Min(hi, v));
        }

        private static float AngleDiff(float to, float from)
        {
            return (float)Math.IEEERemainder(to - from, Math.PI * 2.0);
        }
    }
}
