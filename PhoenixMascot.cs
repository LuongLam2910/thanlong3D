using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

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
    // BODY PARTS OF ONE STAR: assets/phoenix_{part}_{star}.png, square, facing right
    // =========================================================================
    internal sealed class PhoenixStageArt : IDisposable
    {
        public readonly Bitmap Head;
        public readonly Bitmap HeadAsleep;
        public readonly Bitmap Body;
        public readonly Bitmap Wing;
        public readonly Bitmap WingFar;
        public readonly Bitmap Tail;
        public readonly Bitmap Leg;
        public readonly Bitmap LegFar;

        public int LastUsed;    // Environment.TickCount

        public PhoenixStageArt(int star, PhoenixOutfit outfit)
        {
            Head = Load(PhoenixPart.Head, star, outfit);
            HeadAsleep = CloseEye(Head, PhoenixCatalog.Get(star).Eye);
            Body = Load(PhoenixPart.Body, star, outfit);
            Wing = Load(PhoenixPart.Wing, star, outfit);
            WingFar = AssetLoader.CreateTintedCopy(Wing, 0.70f, 1f);
            Tail = Load(PhoenixPart.Tail, star, outfit);
            Leg = Load(PhoenixPart.Leg, star, outfit);
            LegFar = AssetLoader.CreateTintedCopy(Leg, 0.70f, 1f);
        }

        public void Dispose()
        {
            foreach (Bitmap b in new Bitmap[] { Head, HeadAsleep, Body, Wing, WingFar, Tail, Leg, LegFar })
                b.Dispose();
        }

        private static Bitmap Load(PhoenixPart part, int star, PhoenixOutfit outfit)
        {
            string file = "phoenix_" + part.ToString().ToLowerInvariant() + "_" + star + ".png";
            if (outfit.Key == 0) return AssetLoader.LoadPng(file);
            using (Bitmap natural = AssetLoader.LoadPng(file))
                return PhoenixGear.Dress(natural, part, star, outfit);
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
    // through a short, soft tail. Fire, particles and sleep bubbles come from the dragon.
    // Rig units: X forward, Y down, origin in the middle of the body, angles in radians (positive = nose down).
    // =========================================================================
    internal sealed class PhoenixRenderer : Dragon3DRenderer
    {
        public const int BodyPoints = 32;
        private const float UnitPx = 0.41f;     // screen pixels per rig unit at scale 1
        private const float Tex = 512f;         // the pivots below are given in a 512 px picture
        private const int WingGrid = 8;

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

        private readonly Dictionary<int, PremulTextureBuffer> _mips = new Dictionary<int, PremulTextureBuffer>();
        private readonly float[,] _wx = new float[WingGrid + 1, WingGrid + 1];
        private readonly float[,] _wy = new float[WingGrid + 1, WingGrid + 1];

        private int _star = 1;
        private PhoenixStage _stage = PhoenixCatalog.Get(1);
        private int _outfitKey = 0;
        private float _yaw = 1f;                // eased FacingSign, so turning looks like a 3D spin
        private float _bodyX, _bodyY;           // middle of the body on screen
        private float _bodyPitch = 0f;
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
                _mips.Clear();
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
            PointF p = Place(Jx[0], Jy[0], HeadAngle(), scale * UnitPx,
                (_stage.Beak.X - HeadPivot.X) * u, (_stage.Beak.Y - HeadPivot.Y) * u);
            mx = p.X;
            my = p.Y;
        }

        // ---------------------------------------------------------------- simulation

        public override void ResetPose(float x, float y)
        {
            base.ResetPose(x, y);
            for (int i = 1; i < MaxSpineJoints; i++) { Jx[i] = x; Jy[i] = y; }
            _yaw = FacingSign;
            _bodyPitch = 0f;
            _headPitch = 0f;
            _velX = 0f;
            _velY = 0f;
            _prevHeadX = float.NaN;
            _prevHeadY = float.NaN;
            _bodyX = x;
            _bodyY = y;
            _feathersReady = false;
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
            _yaw += (FacingSign - _yaw) * Ease(dt, 11f);

            // One wing beat takes 1.28 s in the art pack; small birds and fast flight beat quicker.
            _flap += dt * (4.9 + 3.6 * _flight) * (1.42 - 0.08 * _star) * awake;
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
            _bodyPitch += (bodyGoal - _bodyPitch) * Ease(dt, 5.5f);
        }

        private void StepFeathers(float dt, float k, float awake)
        {
            PointF root = Place(_bodyX, _bodyY, _bodyPitch, k, -80f, 7f);
            float tailLen = _stage.TailW * TailPivot.X / Tex * k;
            StepChain(_tail, dt, root, tailLen, 0.04f, 0.10f * awake + 0.45f * PerchBlend,
                15f, 7f, 0.15f * awake + 0.02f, 3.2f, 1.0f);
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
                Math.Sin(elevation) + 0.8 * (1.0 - Math.Abs(_yaw)),
                -_yaw * Math.Cos(elevation));
        }

        // Points the overlay window centers itself on; embers rise from them too.
        private void PublishBodyPoints(float k, int jointCount)
        {
            float wing = _stage.NearWing;
            PointF up = Place(_bodyX, _bodyY, 0f, k, -0.55f * wing, -0.95f * wing);
            PointF down = Place(_bodyX, _bodyY, 0f, k, -0.55f * wing, 0.56f * wing);
            PointF beak = Place(Jx[0], Jy[0], 0f, k, 0.4f * _stage.HeadSize, 0f);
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

        public override void RenderDragon(
            Graphics g, int winX, int winY, int clipW, int clipH,
            RealmInfo realm, DragonVisualLoadout gear, float scale, int jointCount,
            float speed, bool forceEyesClosed, float comboHeat)
        {
            g.SmoothingMode = SmoothingMode.HighQuality;

            PhoenixStageArt art = _assets.GetPhoenixArt(_star, gear.Phoenix);
            if (gear.Phoenix.Key != _outfitKey)
            {
                _outfitKey = gear.Phoenix.Key;
                _mips.Clear();
            }
            float k = UnitPx * scale;
            float bx = _bodyX - winX, by = _bodyY - winY;
            float beat = (float)_flap;
            float awake = 1f - PerchBlend;

            if (_evolveGlow > 0.01f)
                DrawEvolutionGlow(g, new PointF(bx, by), _stage.NearWing * k * (1.5f - 0.4f * _evolveGlow), realm);

            BeginMeshLayer(clipW, clipH);

            DrawWing(art.WingFar, 0, bx, by, k, new PointF(40f, -43f), new PointF(450f, 400f),
                _stage.FarWingW, _stage.FarWingH, 0.68f, -0.34f, beat + 0.19f, clipW, clipH);

            float legSwing = 0.14f * (float)Math.Sin(beat - 0.6f) * awake;
            DrawPart(art.LegFar, 1, Place(bx, by, _bodyPitch, k, 30f, 49f - 14f * PerchBlend), _bodyPitch + 0.57f + legSwing - 0.55f * PerchBlend,
                k, new PointF(180f, 145f), 116f, 116f, clipW, clipH);

            DrawFeather(art.Tail, 3, _tail, winX, winY, TailPivot, _stage.TailW * k, _stage.TailH * k, clipW, clipH);

            DrawPart(art.Body, 4, new PointF(bx, by), _bodyPitch - 0.03f, k, new PointF(256f, 256f), 310f, 296f, clipW, clipH);
            DrawPart(art.Leg, 5, Place(bx, by, _bodyPitch, k, -34f, 51f - 14f * PerchBlend), _bodyPitch + 0.77f + legSwing - 0.60f * PerchBlend,
                k, new PointF(180f, 145f), 133f, 133f, clipW, clipH);

            bool eyesClosed = forceEyesClosed || SleepBlend > 0.45f || IsBlinking;
            DrawPart(eyesClosed ? art.HeadAsleep : art.Head, eyesClosed ? 6 : 7, new PointF(Jx[0] - winX, Jy[0] - winY), HeadAngle(),
                k, HeadPivot, _stage.HeadSize, _stage.HeadSize, clipW, clipH);

            DrawWing(art.Wing, 8, bx, by, k, new PointF(12f, -26f), new PointF(453f, 397f),
                _stage.NearWing, _stage.NearWing, 0.04f, -0.46f, beat, clipW, clipH);

            CompositeMeshLayer(g);

            RenderHdrVolumetricBreathAndParticles(g, winX, winY, clipW, clipH, gear.BreathCode, scale);
        }

        // Shop picture of one piece of phoenix gear: the grown bird wearing just that, close up on what it covers.
        public static Bitmap PaintItemPicture(DragonAssetBundle assets, ShopItemDef item, int size)
        {
            const int star = 5;
            DragonVisualLoadout gear = new DragonVisualLoadout();
            if (item.Category == EquipCategory.PhoenixPlumage) gear.Phoenix.Plumage = item.VisualCode;
            else if (item.Category == EquipCategory.PhoenixArmor) gear.Phoenix.Armor = item.VisualCode;
            else gear.Phoenix.Crown = item.VisualCode;

            Bitmap picture = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(picture))
            {
                if (item.Category == EquipCategory.PhoenixCrown)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    float cut = size / 0.82f;
                    g.DrawImage(assets.GetPhoenixArt(star, gear.Phoenix).Head, size - cut * 0.99f, 0f, cut, cut);
                    return picture;
                }
                using (PhoenixRenderer bird = new PhoenixRenderer(assets))
                {
                    bird.Star = star;
                    RectangleF box = bird.GetFlightBox();
                    float zoom = item.Category == EquipCategory.PhoenixArmor ? 1.45f : 1.02f;
                    float scale = size * zoom / Math.Max(box.Width, box.Height);
                    float x = size * 0.5f - (box.Left + box.Right) * 0.5f * scale;
                    float y = size * 0.5f - (box.Top + box.Bottom) * 0.5f * scale;
                    if (item.Category == EquipCategory.PhoenixArmor) x -= size * 0.17f;
                    bird.ResetPose(x, y);
                    for (int i = 0; i < 30; i++)
                        bird.StepKinematics(0.02f, x, y, -4f, scale, BodyPoints, 0f, 0, PointF.Empty, PhoenixCatalog.Get(star).Look);
                    bird.Particles.Clear();
                    bird.RenderDragon(g, 0, 0, size, size, PhoenixCatalog.Get(star).Look, gear, scale, BodyPoints, 0f, false, 0f);
                }
            }
            return picture;
        }

        private float HeadAngle()
        {
            return 0.08f + _headPitch + 0.055f * (float)Math.Sin(_flap - 0.9) * (1f - PerchBlend);
        }

        // Rotates a rig offset, mirrors it with the facing direction and moves it to an anchor on screen.
        private PointF Place(float anchorX, float anchorY, float angle, float k, float x, float y)
        {
            float cs = (float)Math.Cos(angle), sn = (float)Math.Sin(angle);
            return new PointF(anchorX + _yaw * k * (x * cs - y * sn), anchorY + k * (x * sn + y * cs));
        }

        private void DrawPart(Bitmap art, int slot, PointF anchor, float angle, float k, PointF pivot, float w, float h, int clipW, int clipH)
        {
            PremulTextureBuffer tex = GetMip(slot, art, w * k, h * k);
            float x0 = -pivot.X * w / Tex, x1 = (Tex - pivot.X) * w / Tex;
            float y0 = -pivot.Y * h / Tex, y1 = (Tex - pivot.Y) * h / Tex;
            PointF a = Place(anchor.X, anchor.Y, angle, k, x0, y0);
            PointF b = Place(anchor.X, anchor.Y, angle, k, x1, y0);
            PointF c = Place(anchor.X, anchor.Y, angle, k, x1, y1);
            PointF d = Place(anchor.X, anchor.Y, angle, k, x0, y1);
            DrawQuad(tex, a.X, a.Y, b.X, b.Y, c.X, c.Y, d.X, d.Y, 0f, 1f, 0f, 1f, clipW, clipH);
        }

        // The wing beats by folding vertically; the tips follow the shoulder a moment later, so it bends like a real one.
        private void DrawWing(Bitmap art, int slot, float bx, float by, float k, PointF joint, PointF pivot,
            float w, float h, float restAngle, float foldedAngle, float beat, int clipW, int clipH)
        {
            float fold = PerchBlend * PerchBlend * (3f - 2f * PerchBlend);
            PointF anchor = Place(bx, by, _bodyPitch, k, joint.X, joint.Y);
            float flying = restAngle + 0.29f * (float)Math.Cos(beat);
            float angle = _bodyPitch + flying + (foldedAngle - flying) * fold;
            float width = w * ((1f - 0.10f * (float)Math.Sin(beat)) * (1f - fold) + 0.80f * fold);
            float foldedHeight = 0.34f + 0.012f * (float)Math.Sin(_animTime * 1.9);

            for (int r = 0; r <= WingGrid; r++)
            {
                float v = r / (float)WingGrid * Tex - pivot.Y;
                for (int c = 0; c <= WingGrid; c++)
                {
                    float u = c / (float)WingGrid * Tex - pivot.X;
                    float reach = (float)Math.Sqrt(u * u + v * v) / 600f;
                    float open = 0.24f + 0.76f * (float)Math.Cos(beat - 0.85f * reach);
                    open *= 1.4f - 0.4f * open * open;      // hurry through the moment the wing is seen edge-on
                    open += (foldedHeight - open) * fold;
                    PointF p = Place(anchor.X, anchor.Y, angle, k, u * width / Tex, v * h / Tex * open);
                    _wx[r, c] = p.X;
                    _wy[r, c] = p.Y;
                }
            }

            PremulTextureBuffer tex = GetMip(slot, art, w * k, h * k);
            for (int r = 0; r < WingGrid; r++)
                for (int c = 0; c < WingGrid; c++)
                    DrawQuad(tex,
                        _wx[r, c], _wy[r, c], _wx[r, c + 1], _wy[r, c + 1],
                        _wx[r + 1, c + 1], _wy[r + 1, c + 1], _wx[r + 1, c], _wy[r + 1, c],
                        c / (float)WingGrid, (c + 1) / (float)WingGrid, r / (float)WingGrid, (r + 1) / (float)WingGrid,
                        clipW, clipH);
        }

        // Lays the feather picture along its chain, from the quill (pivot) out to the tip (left edge of the picture).
        private void DrawFeather(Bitmap art, int slot, FeatherChain c, int winX, int winY, PointF pivot, float w, float h, int clipW, int clipH)
        {
            PremulTextureBuffer tex = GetMip(slot, art, w, h);
            int n = c.Segments;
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

        // Pre-shrunk copy close to the size on screen, so feathers stay crisp without flickering.
        private PremulTextureBuffer GetMip(int slot, Bitmap art, float w, float h)
        {
            int lw = MipLevel(art.Width, w), lh = MipLevel(art.Height, h);
            int key = (slot << 16) | (lw << 8) | lh;
            PremulTextureBuffer buf;
            if (_mips.TryGetValue(key, out buf)) return buf;
            if (_mips.Count > 40) _mips.Clear();
            using (Bitmap small = ScaledSpriteCache.ResizeHq(art, MipSize(art.Width, lw), MipSize(art.Height, lh)))
                buf = new PremulTextureBuffer(small);
            _mips[key] = buf;
            return buf;
        }

        private static int MipLevel(int full, float wanted)
        {
            return Math.Max(0, Math.Min(16, (int)Math.Floor(4.0 * Math.Log(full / Math.Max(1.0, wanted), 2.0))));
        }

        private static int MipSize(int full, int level)
        {
            return Math.Max(8, (int)Math.Round(full * Math.Pow(2.0, -level / 4.0)));
        }

        private void DrawEvolutionGlow(Graphics g, PointF c, float radius, RealmInfo realm)
        {
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(c.X - radius, c.Y - radius, radius * 2f, radius * 2f);
                using (PathGradientBrush pg = new PathGradientBrush(gp))
                {
                    pg.CenterColor = Color.FromArgb((int)(235 * _evolveGlow), 255, 250, 215);
                    pg.SurroundColors = new Color[] { Color.FromArgb(0, realm.PrimaryColor) };
                    g.FillPath(pg, gp);
                }
            }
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
