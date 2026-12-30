using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopDragon3D
{
    // =========================================================================
    // PIKACHU GROWTH TABLE (1 STAR -> 5 STARS)
    // =========================================================================
    internal sealed class PikachuStage
    {
        public readonly int Star;
        public readonly long RequiredExp;   // inputs collected while it is the active mascot
        public readonly float Scale;        // body size of this star
        public readonly RealmInfo Look;     // name and colors, in the shape the rest of the UI already uses

        public PikachuStage(int star, long requiredExp, float scale, string name, Color primary, Color glow)
        {
            Star = star;
            RequiredExp = requiredExp;
            Scale = scale;
            Look = new RealmInfo(star - 1, star, name, 0, primary, glow, PikachuRenderer.BodyPoints);
        }
    }

    internal static class PikachuCatalog
    {
        public const int MaxStar = 5;

        public static readonly PikachuStage[] Stages = new PikachuStage[]
        {
            new PikachuStage(1, 0,     0.50f, "Pikachu Nhí",         Color.FromArgb(255, 222, 95),  Color.FromArgb(255, 240, 160)),
            new PikachuStage(2, 1500,  0.62f, "Pikachu Tinh Nghịch", Color.FromArgb(255, 214, 70),  Color.FromArgb(255, 236, 140)),
            new PikachuStage(3, 8000,  0.75f, "Pikachu Dũng Mãnh",   Color.FromArgb(255, 204, 50),  Color.FromArgb(255, 176, 70)),
            new PikachuStage(4, 30000, 0.88f, "Pikachu Vòng Ngọc",   Color.FromArgb(255, 206, 60),  Color.FromArgb(110, 200, 255)),
            new PikachuStage(5, 90000, 1.00f, "Pikachu Vương Miện",  Color.FromArgb(255, 224, 95),  Color.FromArgb(255, 190, 60))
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
    // THE PICTURES OF ONE STAR, exactly as they were supplied: one standing, sixteen running, all square, all facing
    // right, with the feet on the same spot. The running ones lie on one sheet of 4 x 4, colors in
    // assets/pikachu_run_{star}.jpg and transparency in assets/pikachu_run_{star}_alpha.png: a third of the size of a PNG.
    // =========================================================================
    internal sealed class PikachuStageArt : IDisposable
    {
        public const int Frames = 16;
        private const int PerRow = 4;

        public readonly Bitmap Standing;
        public readonly Bitmap[] Running = new Bitmap[Frames];

        public int LastUsed;    // Environment.TickCount

        public PikachuStageArt(int star)
        {
            Standing = AssetLoader.LoadPng("pikachu_idle_" + star + ".png");
            using (Bitmap color = AssetLoader.LoadPng("pikachu_run_" + star + ".jpg"))
            using (Bitmap alpha = AssetLoader.LoadPng("pikachu_run_" + star + "_alpha.png"))
            {
                int side = color.Width / PerRow;
                int[] c = new int[side * side], a = new int[side * side];
                for (int i = 0; i < Frames; i++)
                {
                    Rectangle cell = new Rectangle(i % PerRow * side, i / PerRow * side, side, side);
                    Copy(color, cell, c, false);
                    Copy(alpha, cell, a, false);
                    for (int p = 0; p < c.Length; p++) c[p] = (a[p] & 0xFF) << 24 | c[p] & 0xFFFFFF;
                    Running[i] = new Bitmap(side, side, PixelFormat.Format32bppArgb);
                    Copy(Running[i], new Rectangle(0, 0, side, side), c, true);
                }
            }
        }

        private static void Copy(Bitmap b, Rectangle part, int[] pixels, bool write)
        {
            BitmapData d = b.LockBits(part, write ? ImageLockMode.WriteOnly : ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int y = 0; y < part.Height; y++)
                {
                    IntPtr row = new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride);
                    if (write) Marshal.Copy(pixels, y * part.Width, row, part.Width);
                    else Marshal.Copy(row, pixels, y * part.Width, part.Width);
                }
            }
            finally { b.UnlockBits(d); }
        }

        // The standing picture without the empty space around it, for cards and lists.
        public static Bitmap MakePortrait(int star)
        {
            using (Bitmap whole = AssetLoader.LoadPng("pikachu_idle_" + star + ".png"))
            using (Bitmap part = whole.Clone(new RectangleF(whole.Width * 0.098f, whole.Height * 0.214f, whole.Width * 0.645f, whole.Height * 0.645f), PixelFormat.Format32bppArgb))
                return ScaledSpriteCache.ResizeHq(part, 360, 360);
        }

        public void Dispose()
        {
            Standing.Dispose();
            foreach (Bitmap b in Running) b.Dispose();
        }
    }

    // =========================================================================
    // PIKACHU RENDERER: shows the supplied pictures one after the other. It stands while it stays in one place and runs
    // on all fours when it moves; going to the left the whole picture is mirrored around its middle.
    // Fire, particles and sleep bubbles come from the dragon.
    // =========================================================================
    internal sealed class PikachuRenderer : Dragon3DRenderer
    {
        public const int BodyPoints = 32;
        private const float FramePx = 360f;             // side of a picture on screen at scale 1
        private const float FrameSeconds = 0.030f;      // one round of sixteen takes 480 ms
        private const float JointY = 0.56f;             // the place in the picture (its middle, this far down) that follows the cursor
        private const float GroundY = 0.825f;

        // What is not empty in the standing and in the running pictures of all stars, in parts of a picture.
        private static readonly RectangleF StandingBox = RectangleF.FromLTRB(0.095f, 0.225f, 0.74f, 0.845f);
        private static readonly RectangleF RunningBox = RectangleF.FromLTRB(0.045f, 0.355f, 0.95f, 0.845f);

        // Where fire comes out; the running head moves a little from picture to picture.
        private static readonly PointF StandingMouth = new PointF(0.585f, 0.532f);
        private static readonly PointF[] RunningMouth = new PointF[]
        {
            new PointF(0.770f, 0.621f), new PointF(0.768f, 0.622f), new PointF(0.759f, 0.630f), new PointF(0.753f, 0.640f),
            new PointF(0.751f, 0.644f), new PointF(0.756f, 0.641f), new PointF(0.764f, 0.633f), new PointF(0.771f, 0.625f),
            new PointF(0.770f, 0.621f), new PointF(0.762f, 0.624f), new PointF(0.751f, 0.632f), new PointF(0.743f, 0.641f),
            new PointF(0.740f, 0.646f), new PointF(0.746f, 0.645f), new PointF(0.756f, 0.638f), new PointF(0.766f, 0.628f)
        };

        private readonly Dictionary<int, PremulTextureBuffer> _mips = new Dictionary<int, PremulTextureBuffer>();
        private int _star = 1;
        private bool _running;
        private float _clock;           // seconds since it started to run
        private float _lean;            // radians, positive = nose down
        private float _velX, _velY;
        private float _prevHeadX = float.NaN, _prevHeadY = float.NaN;
        private float _evolveGlow;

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
                _mips.Clear();
            }
        }

        private int Frame { get { return (int)(_clock / FrameSeconds) % PikachuStageArt.Frames; } }

        // ---------------------------------------------------------------- placement used by the windows

        public override RectangleF GetFlightBox()
        {
            return RectangleF.FromLTRB(
                (RunningBox.Left - 0.5f) * FramePx, (StandingBox.Top - JointY) * FramePx,
                (RunningBox.Right - 0.5f) * FramePx, (RunningBox.Bottom - JointY) * FramePx);
        }

        // Resting: it stands on the cushion of the nest.
        public override PointF GetPerchHeadOffset(float scale)
        {
            return new PointF(-0.024f * FramePx * scale, (JointY - GroundY) * FramePx * scale);
        }

        // It stays where it stands.
        public override PointF GetHoverSway(double time, float scale) { return PointF.Empty; }
        public override float SlitherGain { get { return 0f; } }

        protected override float GetNaturalMouthAngleDeg()
        {
            float deg = (float)(_lean * 180.0 / Math.PI);
            return FacingSign >= 0f ? deg : 180f - deg;
        }

        protected override void GetOpenJawsMouthWorldPos(float scale, out float mx, out float my)
        {
            PointF at = _running ? RunningMouth[Frame] : StandingMouth;
            PointF p = Place(at.X, at.Y, FramePx * scale, Jx[0], Jy[0]);
            mx = p.X;
            my = p.Y;
        }

        // ---------------------------------------------------------------- simulation

        public override void ResetPose(float x, float y)
        {
            base.ResetPose(x, y);
            for (int i = 1; i < MaxSpineJoints; i++) { Jx[i] = x; Jy[i] = y; }
            _running = false;
            _lean = _velX = _velY = 0f;
            _prevHeadX = _prevHeadY = float.NaN;
        }

        public override void PlayEvolution(float scale)
        {
            _evolveGlow = 1f;
            for (int i = 0; i < 40; i++)
            {
                double a = i * Math.PI * 2.0 / 40.0 + _rng.NextDouble() * 0.15;
                float spd = (150f + (float)_rng.NextDouble() * 190f) * Math.Max(0.7f, scale);
                Particle3D p = new Particle3D();
                p.X = Jx[0];
                p.Y = Jy[0];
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
                float smooth = Ease(dt, 14f);
                _velX += ((headX - _prevHeadX) / dt - _velX) * smooth;
                _velY += ((headY - _prevHeadY) / dt - _velY) * smooth;
            }
            _prevHeadX = headX;
            _prevHeadY = headY;

            // It takes a little more to start running than to go on, so it does not twitch in between.
            // On the stage of the shop it runs on the spot: there the speed comes from the window.
            float moving = (float)Math.Sqrt(_velX * _velX + _velY * _velY);
            bool run = PerchBlend < 0.5f && (moving > (_running ? 26f : 60f) || speed > (_running ? 140f : 155f));
            if (run && !_running) _clock = 0f;
            _running = run;
            _clock += dt;

            // Uphill the nose goes up, downhill down.
            float lean = run ? (float)Math.Atan2(_velY, 320f + Math.Abs(_velX)) * 0.5f : 0f;
            _lean += (Math.Max(-0.35f, Math.Min(0.35f, lean)) - _lean) * Ease(dt, 9f);

            Jx[0] = headX;
            Jy[0] = headY;
            Jang[0] = headAng;
            PublishBodyPoints(scale, jointCount);
            StepSleepBubbles(dt, headX, headY - (JointY - StandingBox.Top) * FramePx * scale, scale);
            StepParticles(dt, realm, scale, speed, jointCount);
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
                    PointF p = Place(0.36f + 0.06f * ((i - 5) % 5), 0.66f, FramePx * scale, Jx[0], Jy[0]);
                    Jx[i] = p.X;
                    Jy[i] = p.Y;
                }
            }
        }

        // ---------------------------------------------------------------- drawing

        protected override void DrawMascot(
            Graphics g, int winX, int winY, int clipW, int clipH,
            RealmInfo realm, DragonVisualLoadout gear, float scale, int jointCount,
            float speed, bool forceEyesClosed, float comboHeat)
        {
            HeadRoom = (JointY - StandingBox.Top) * FramePx * scale;     // the ears

            float x = Jx[0] - winX, y = Jy[0] - winY, side = FramePx * scale;
            if (_evolveGlow > 0.01f) DrawEvolutionBurst(x, y, 0.45f * side * (1.5f - 0.4f * _evolveGlow), _evolveGlow, realm);

            PikachuStageArt art = _assets.GetPikachuArt(_star);
            int frame = Frame;
            BeginMeshLayer(clipW, clipH);
            if (_running) DrawPicture(art.Running[frame], frame, RunningBox, side, x, y, clipW, clipH);
            else DrawPicture(art.Standing, PikachuStageArt.Frames, StandingBox, side, x, y, clipW, clipH);
            CompositeMeshLayer();

            RenderHdrVolumetricBreathAndParticles(g, winX, winY, clipW, clipH, gear.BreathCode, scale);
        }

        // box: the part of the picture that is not empty.
        private void DrawPicture(Bitmap picture, int slot, RectangleF box, float side, float x, float y, int clipW, int clipH)
        {
            PremulTextureBuffer tex = GetMip(slot, picture, side);
            PointF a = Place(box.Left, box.Top, side, x, y), b = Place(box.Right, box.Top, side, x, y);
            PointF c = Place(box.Right, box.Bottom, side, x, y), d = Place(box.Left, box.Bottom, side, x, y);
            float um = tex.Width - 1.001f, vm = tex.Height - 1.001f;
            float u0 = box.Left * um, u1 = box.Right * um, v0 = box.Top * vm, v1 = box.Bottom * vm;
            RasterizeTexturedTri(a.X, a.Y, u0, v0, b.X, b.Y, u1, v0, c.X, c.Y, u1, v1, tex, clipW, clipH);
            RasterizeTexturedTri(a.X, a.Y, u0, v0, c.X, c.Y, u1, v1, d.X, d.Y, u0, v1, tex, clipW, clipH);
        }

        // Where a point of the picture (0..1) lands when its joint is at (x, y).
        private PointF Place(float u, float v, float side, float x, float y)
        {
            float dx = (u - 0.5f) * side, dy = (v - JointY) * side;
            float cs = (float)Math.Cos(_lean), sn = (float)Math.Sin(_lean);
            return new PointF(x + (FacingSign >= 0f ? 1f : -1f) * (dx * cs - dy * sn), y + dx * sn + dy * cs);
        }

        // Pre-shrunk copy close to the size on screen, so the outline stays crisp without flickering.
        private PremulTextureBuffer GetMip(int slot, Bitmap picture, float side)
        {
            int level = Math.Max(0, Math.Min(16, (int)Math.Floor(4.0 * Math.Log(picture.Width / Math.Max(1.0, side), 2.0))));
            int key = slot << 8 | level;
            PremulTextureBuffer buf;
            if (_mips.TryGetValue(key, out buf)) return buf;
            if (_mips.Count > 36) _mips.Clear();
            int size = Math.Max(8, (int)Math.Round(picture.Width * Math.Pow(2.0, -level / 4.0)));
            using (Bitmap small = ScaledSpriteCache.ResizeHq(picture, size, size)) buf = new PremulTextureBuffer(small);
            _mips[key] = buf;
            return buf;
        }

        private static float Ease(float dt, float rate) { return 1f - (float)Math.Exp(-dt * rate); }
    }
}
