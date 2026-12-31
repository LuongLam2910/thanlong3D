using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopDragon3D
{
    // =========================================================================
    // SHEETS OF PICTURES: the pictures of one movement lie side by side, colors in assets/{name}.jpg and transparency in
    // assets/{name}_alpha.png. Together they take a third of the room of a PNG.
    // =========================================================================
    internal static class PictureSheet
    {
        public static Bitmap[] Load(string name, int perRow, int count) { return Load(name, perRow, count, 0); }

        // rows: for pictures that are not square; 0 = they are.
        public static Bitmap[] Load(string name, int perRow, int count, int rows)
        {
            Bitmap[] pictures = new Bitmap[count];
            using (Bitmap color = AssetLoader.LoadPng(name + ".jpg"))
            using (Bitmap alpha = AssetLoader.LoadPng(name + "_alpha.png"))
            {
                int side = color.Width / perRow, high = rows > 0 ? color.Height / rows : side;
                int[] c = new int[side * high], a = new int[side * high];
                for (int i = 0; i < count; i++)
                {
                    Rectangle cell = new Rectangle(i % perRow * side, i / perRow * high, side, high);
                    Copy(color, cell, c, false);
                    Copy(alpha, cell, a, false);
                    for (int p = 0; p < c.Length; p++) c[p] = (a[p] & 0xFF) << 24 | c[p] & 0xFFFFFF;
                    pictures[i] = new Bitmap(side, high, PixelFormat.Format32bppArgb);
                    Copy(pictures[i], new Rectangle(0, 0, side, high), c, true);
                }
            }
            return pictures;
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

        // A part (0..1) of a picture, for cards and lists.
        public static Bitmap CutOut(string file, RectangleF part, int size)
        {
            using (Bitmap whole = AssetLoader.LoadPng(file))
            using (Bitmap cut = whole.Clone(new RectangleF(whole.Width * part.X, whole.Height * part.Y, whole.Width * part.Width, whole.Height * part.Height), PixelFormat.Format32bppArgb))
                return ScaledSpriteCache.ResizeHq(cut, size, size);
        }

        public static void Dispose(Bitmap[] pictures)
        {
            if (pictures == null) return;
            foreach (Bitmap b in pictures) if (b != null) b.Dispose();
        }
    }

    // =========================================================================
    // A MASCOT MADE OF WHOLE PICTURES, exactly as they were supplied: nothing is bent or redrawn. It stands while it
    // stays in one place and runs when it moves; going to the left the whole picture is mirrored around its middle.
    // All pictures face right and have the feet at the same height; places in them count from 0 to 1. A picture may be
    // wider than it is high: then what is added lies on the right, and places in it go on beyond 1.
    // Fire, particles and sleep bubbles come from the dragon.
    // =========================================================================
    internal abstract class PictureRenderer : Dragon3DRenderer
    {
        public const int BodyPoints = 32;
        protected const float FramePx = 360f;           // side of a picture on screen at scale 1

        private readonly Dictionary<int, PremulTextureBuffer> _mips = new Dictionary<int, PremulTextureBuffer>();
        protected int _star = 1;
        protected bool _running;
        protected float _clock;         // seconds since it started to run
        protected float _lean;          // radians, positive = nose down
        protected float _velX, _velY;
        private float _prevHeadX = float.NaN, _prevHeadY = float.NaN;
        private float _evolveGlow;

        protected PictureRenderer(DragonAssetBundle assets) : base(assets) { }

        protected abstract int MaxStar { get; }
        protected abstract float JointY { get; }            // the place in the picture (its middle, this far down) that follows the cursor
        protected abstract float GroundY { get; }
        protected abstract float StandingMiddle { get; }    // of the body, from left to right
        protected abstract float TopY { get; }              // the tips of the ears or the feathers while it stands
        protected abstract RectangleF FlightArea { get; }   // the room it takes while it moves
        protected virtual RectangleF BodyArea { get { return FlightArea; } }    // the same without what surrounds it
        protected abstract PointF MouthPlace { get; }       // where fire comes out of the picture shown now
        protected abstract int MipsKept { get; }

        // In the air it leans with the way it takes, whether its legs run or not.
        protected virtual bool Airborne { get { return false; } }

        // The picture to show now; slot: a number of its own; box: the part of it that is not empty.
        protected abstract Bitmap PickPicture(out int slot, out RectangleF box);

        // The room the picture shown now takes, for the window around it.
        protected virtual RectangleF ShownArea { get { return FlightArea; } }
        protected virtual bool BubblesInPicture { get { return false; } }     // it already shows that it sleeps

        // How fast the legs go, 1 = as the pictures were made. moving: pixels per second it covers.
        protected virtual float Pace(float moving, float speed, float side) { return 1f; }

        public override int FormStar
        {
            get { return _star; }
            set
            {
                int star = Math.Max(1, Math.Min(MaxStar, value));
                if (star == _star) return;
                _star = star;
                _mips.Clear();
            }
        }

        // ---------------------------------------------------------------- placement used by the windows

        public override RectangleF GetFlightBox()
        {
            return Around(FlightArea);
        }

        public override RectangleF GetBodyBox() { return Around(BodyArea); }

        private RectangleF Around(RectangleF area)
        {
            return RectangleF.FromLTRB(
                (area.Left - 0.5f) * FramePx, (area.Top - JointY) * FramePx,
                (area.Right - 0.5f) * FramePx, (area.Bottom - JointY) * FramePx);
        }

        // Resting: it stands on the cushion of the nest.
        public override PointF GetPerchHeadOffset(float scale)
        {
            return new PointF((0.5f - StandingMiddle) * FramePx * scale, (JointY - GroundY) * FramePx * scale);
        }

        public override float RestingHeight { get { return (GroundY - TopY) * FramePx; } }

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
            PointF at = MouthPlace, p = Place(at.X, at.Y, FramePx * scale, Jx[0], Jy[0]);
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
            _turn.Step(dt, FacingSign);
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
            _clock += dt * Pace(moving, speed, FramePx * scale);

            // Uphill the nose goes up, downhill down.
            float lean = run || Airborne ? (float)Math.Atan2(_velY, 320f + Math.Abs(_velX)) * 0.5f : 0f;
            _lean += (Math.Max(-0.35f, Math.Min(0.35f, lean)) - _lean) * Ease(dt, 9f);

            Jx[0] = headX;
            Jy[0] = headY;
            Jang[0] = headAng;
            PublishBodyPoints(scale, jointCount);
            if (!BubblesInPicture) StepSleepBubbles(dt, headX, headY - (JointY - TopY) * FramePx * scale, scale);
            StepParticles(dt, realm, scale, speed, jointCount);
        }

        // Points the overlay window centers itself on; embers rise from them too.
        private void PublishBodyPoints(float scale, int jointCount)
        {
            RectangleF box = Around(ShownArea);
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
            HeadRoom = (JointY - TopY) * FramePx * scale;

            float x = Jx[0] - winX, y = Jy[0] - winY, side = FramePx * scale;
            if (_evolveGlow > 0.01f) DrawEvolutionBurst(x, y, 0.45f * side * (1.5f - 0.4f * _evolveGlow), _evolveGlow, realm);

            BeginMeshLayer(clipW, clipH);
            DrawBody(g, x, y, side, clipW, clipH, realm);

            RenderHdrVolumetricBreathAndParticles(g, winX, winY, clipW, clipH, gear.BreathCode, scale);
        }

        protected virtual void DrawBody(Graphics g, float x, float y, float side, int clipW, int clipH, RealmInfo realm)
        {
            int slot;
            RectangleF box;
            Bitmap picture = PickPicture(out slot, out box);
            PremulTextureBuffer tex = GetMip(slot, picture, side);
            DrawPicture(tex, picture, box, side, x, y, clipW, clipH);
            CompositeMeshLayer();
        }

        private void DrawPicture(PremulTextureBuffer tex, Bitmap picture, RectangleF box, float side, float x, float y, int clipW, int clipH)
        {
            if (_turn.Moving(0f))
            {
                DrawTurning(tex, Relief.Of(picture), box, side, x, y, clipW, clipH);
                return;
            }
            PointF a = Place(box.Left, box.Top, side, x, y), b = Place(box.Right, box.Top, side, x, y);
            PointF c = Place(box.Right, box.Bottom, side, x, y), d = Place(box.Left, box.Bottom, side, x, y);
            float um = tex.Width - 1.001f, vm = tex.Height - 1.001f;
            float wide = picture.Width / (float)picture.Height;
            float u0 = box.Left / wide * um, u1 = box.Right / wide * um, v0 = box.Top * vm, v1 = box.Bottom * vm;
            RasterizeTexturedTri(a.X, a.Y, u0, v0, b.X, b.Y, u1, v0, c.X, c.Y, u1, v1, tex, clipW, clipH);
            RasterizeTexturedTri(a.X, a.Y, u0, v0, c.X, c.Y, u1, v1, d.X, d.Y, u0, v1, tex, clipW, clipH);
        }

        // Which way it looks. Seen exactly from the front a picture painted from the side would be as thin as a pole, so
        // the last bit of the way round is skipped.
        protected Heading Way
        {
            get
            {
                Heading h = _turn.HeadingAt(0f);
                if (Math.Abs(h.Cos) < 0.42f) { h.Cos = h.Cos < 0f ? -0.42f : 0.42f; h.Sin = 0.9075f; }
                return h;
            }
        }

        // Turning around it is a body with two sides, not a sheet of paper.
        private void DrawTurning(PremulTextureBuffer tex, Relief relief, RectangleF box, float side, float x, float y, int clipW, int clipH)
        {
            const int Cells = 28;
            Heading h = Way;
            float cs = (float)Math.Cos(_lean), sn = (float)Math.Sin(_lean);
            for (int r = 0; r <= Cells; r++) _sheetV[r] = box.Top + box.Height * r / Cells;
            for (int r = 0; r <= Cells; r++)
            {
                _sheetSide[r] = new V3(-h.Sin, 0f, h.Cos);
                SpreadColumns(relief, r, Cells + 1, Cells + 1, box.Left, box.Right);
                for (int c = 0; c <= Cells; c++)
                {
                    float dx = (_sheetU[r, c] - 0.5f) * side, dy = (_sheetV[r] - JointY) * side, ahead = dx * cs - dy * sn;
                    _sheet[r, c] = new V3(x + h.Cos * ahead, y + dx * sn + dy * cs, h.Sin * ahead);
                }
            }
            DrawSolid(tex, relief, Cells + 1, Cells + 1, side * 0.62f, new PointF(x, y), 1400f, clipW, clipH);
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
            int level = Math.Max(0, Math.Min(16, (int)Math.Floor(4.0 * Math.Log(picture.Height / Math.Max(1.0, side), 2.0))));
            int key = slot << 8 | level;
            PremulTextureBuffer buf;
            if (_mips.TryGetValue(key, out buf)) return buf;
            if (_mips.Count > MipsKept) _mips.Clear();
            float shrink = (float)Math.Pow(2.0, -level / 4.0);
            int w = Math.Max(8, (int)Math.Round(picture.Width * shrink)), h = Math.Max(8, (int)Math.Round(picture.Height * shrink));
            using (Bitmap small = ScaledSpriteCache.ResizeHq(picture, w, h)) buf = new PremulTextureBuffer(small);
            _mips[key] = buf;
            return buf;
        }

        protected static float Ease(float dt, float rate) { return 1f - (float)Math.Exp(-dt * rate); }
    }
}
