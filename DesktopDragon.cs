using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    internal sealed class Particle3D
    {
        public float X, Y;
        public float VX, VY;
        public float Life, MaxLife;
        public float Size;
        public float Stretch = 1.0f;
        public float AngleRad;
        public float SpinRadPerSec;
        public int VfxSpriteIdx = -1; // 0..7 => HD 3D Volumetric FBM Breath Sprite!
        public Color MainColor;
        public Color SubColor;
        public bool IsBreath;
        public bool IsEmberSpark;
        public bool IsIceShard;
        public bool IsLightningBolt;
        public PointF[] BoltPoints;
        public PointF[] BoltBranch;
        public bool IsShockwave;
        public bool IsSleepZ;
        public string TextGlyph;
    }

    // =========================================================================
    // FAST PREMULTIPLIED TEXTURE BUFFER FOR WATERTIGHT SPINE-3D RIBBON MESH
    // =========================================================================
    internal sealed class PremulTextureBuffer
    {
        public readonly int Width;
        public readonly int Height;
        public readonly int[] Pixels;
        public byte[] Gaps;     // per pixel: how many pixels away the nearest one with something in it is; null = not known

        // Looks for the empty parts once, so that drawing can jump over them. Pixels below "least" count as empty.
        public PremulTextureBuffer FindGaps(int[] pixels, uint least)
        {
            byte[] gaps = new byte[Width * Height];
            // Down and up again; the edge of the picture counts as empty.
            for (int pass = 0; pass < 2; pass++)
            {
                int back = pass == 0 ? -1 : 1;
                for (int n = 0; n < Height; n++)
                {
                    int y = pass == 0 ? n : Height - 1 - n, side = 254;
                    bool row = y + back >= 0 && y + back < Height;
                    for (int m = 0; m < Width; m++)
                    {
                        int x = pass == 0 ? m : Width - 1 - m, i = y * Width + x;
                        if ((uint)pixels[i] >= least) { side = 0; continue; }
                        int near = pass == 0 || gaps[i] > side + 1 ? side : gaps[i] - 1;
                        if (row)
                        {
                            int up = i + back * Width;
                            if (gaps[up] < near) near = gaps[up];
                            if (x > 0 && gaps[up - 1] < near) near = gaps[up - 1];
                            if (x < Width - 1 && gaps[up + 1] < near) near = gaps[up + 1];
                        }
                        side = Math.Min(254, near + 1);
                        gaps[i] = (byte)side;
                    }
                }
            }
            Gaps = gaps;
            return this;
        }

        public PremulTextureBuffer(int[] premulPixels, int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = premulPixels;
        }

        public PremulTextureBuffer(Bitmap premulBmp)
        {
            Width = premulBmp.Width;
            Height = premulBmp.Height;
            Pixels = new int[Width * Height];
            BitmapData bd = premulBmp.LockBits(
                new Rectangle(0, 0, Width, Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppPArgb);
            try
            {
                Marshal.Copy(bd.Scan0, Pixels, 0, Pixels.Length);
            }
            finally
            {
                premulBmp.UnlockBits(bd);
            }
        }
    }

    // =========================================================================
    // REUSABLE 3D ARTICULATED DRAGON RENDERER (WATERTIGHT SPINE MESH + 4K HQ)
    // =========================================================================
    internal partial class Dragon3DRenderer : IDisposable
    {
        public const int MaxSpineJoints = 54;
        public const int MeshStations = 76;
        public const int WhiskerNodes = 11;

        // Drag, whiskers and trails were tuned on screen while the app drew about 30 frames a second. They are
        // converted from that, so everything moves the same on a 60, 75 or 144 Hz screen.
        private const float TunedFramesPerSecond = 30f;

        protected readonly DragonAssetBundle _assets;

        // The surface the frame is drawn on, when there is one: pictures and meshes then go straight into its memory.
        public LayeredCanvas Target;

        private int[] _meshPixels;
        private MeshTriangle[] _triangles = new MeshTriangle[512];      // waiting to be filled in, back to front
        private int _triangleCount, _firstTriangle;
        private Rectangle _meshUsed;        // part of the layer that holds pixels, so only that part is composited
        private byte[] _shadowStamp;
        private int _meshW, _meshH;

        private int[] _vfxPixels;
        private Rectangle _vfxUsed;
        private readonly List<FlameSprite> _flames = new List<FlameSprite>();
        private int _vfxW, _vfxH;
        private float _breathStreamAccum = 0.0f;
        protected float _muzzleFlashHeat = 0.0f;
        protected float _lastBreathAimRad = 0.0f;
        private float _lastBreathReach = 180.0f;
        private float _prevMouthX = float.NaN;
        private float _prevMouthY = float.NaN;

        // Reusable mesh station arrays (Tail = 0 -> Neck = MeshStations - 1)
        private readonly float[] _arcLen = new float[MaxSpineJoints];
        private readonly float[] _mx = new float[MeshStations];
        private readonly float[] _my = new float[MeshStations];
        private readonly float[] _mz = new float[MeshStations];
        private readonly float[] _upx = new float[MeshStations];
        private readonly float[] _upy = new float[MeshStations];
        private readonly float[] _tmpX = new float[MeshStations];
        private readonly float[] _tmpY = new float[MeshStations];
        private readonly float[] _topX = new float[MeshStations];
        private readonly float[] _topY = new float[MeshStations];
        private readonly float[] _botX = new float[MeshStations];
        private readonly float[] _botY = new float[MeshStations];

        // Spine joints (0 = Neck Socket, jointCount - 1 = Tail Tip)
        public readonly float[] Jx = new float[MaxSpineJoints];
        public readonly float[] Jy = new float[MaxSpineJoints];
        public readonly float[] Jz = new float[MaxSpineJoints];
        public readonly float[] Jang = new float[MaxSpineJoints];

        private readonly float[] _w1x = new float[WhiskerNodes];
        private readonly float[] _w1y = new float[WhiskerNodes];
        private readonly float[] _w1px = new float[WhiskerNodes];
        private readonly float[] _w1py = new float[WhiskerNodes];

        private readonly float[] _w2x = new float[WhiskerNodes];
        private readonly float[] _w2y = new float[WhiskerNodes];
        private readonly float[] _w2px = new float[WhiskerNodes];
        private readonly float[] _w2py = new float[WhiskerNodes];

        private float _whiskerDt = 1f / TunedFramesPerSecond;

        public float FacingSign = 1.0f;
        public float PerchBlend = 0.0f;
        public float SleepBlend = 0.0f;
        protected float _roarLiftBlend = 0.0f;
        private float _sleepZAccum = 0.0f;

        private int _dragonStar = 3;
        private float _dragonEvolveGlow = 0.0f;
        public bool UseStarRegaliaDefaults = true;

        public int DragonStar
        {
            get { return _dragonStar; }
            set { _dragonStar = Math.Max(1, Math.Min(DragonCatalog.MaxStar, value)); }
        }

        private float GetHeadScale(float scale)
        {
            return scale * (UseStarRegaliaDefaults ? DragonCatalog.Get(_dragonStar).HeadRatio : 1.0f);
        }

        public virtual void PlayEvolution(float scale)
        {
            _dragonEvolveGlow = 1.0f;
            float cx = Jx[2];
            float cy = Jy[2];
            for (int i = 0; i < 40; i++)
            {
                double a = i * Math.PI * 2.0 / 40.0 + _rng.NextDouble() * 0.15;
                float spd = (155f + (float)_rng.NextDouble() * 195f) * Math.Max(0.7f, scale);
                Particle3D p = new Particle3D();
                p.X = cx;
                p.Y = cy;
                p.VX = (float)Math.Cos(a) * spd;
                p.VY = (float)Math.Sin(a) * spd;
                p.IsBreath = true;
                p.AngleRad = (float)a;
                p.VfxSpriteIdx = (i % 3 == 0) ? 7 : (i % 2);
                p.Stretch = 1.6f;
                p.Size = (26f + (float)_rng.NextDouble() * 18f) * Math.Max(0.6f, scale);
                p.MaxLife = 0.65f + (float)_rng.NextDouble() * 0.45f;
                p.Life = p.MaxLife;
                Particles.Add(p);
            }
        }

        public float RoarLiftBlend { get { return _roarLiftBlend; } }

        // Computes the visual 3D head pitch angle: compensates for the artwork's +30.5 deg downward jaw slant
        // and proudly lifts the dragon's cranium & horns UPWARD when roaring fire!
        public float GetVisualHeadAngleDeg()
        {
            float awakeFactor = Math.Max(0f, 1.0f - SleepBlend);
            float calmNobleLift = 9.5f * awakeFactor;
            float roarExtraLift = 26.5f * _roarLiftBlend * awakeFactor;
            return Jang[0] - (calmNobleLift + roarExtraLift) * FacingSign;
        }

        // Direction the open mouth points when there is no aim target.
        // Dragon artwork: the open mouth bisector sits +30.5 deg below GetVisualHeadAngleDeg(), which with -36 deg roar lift points ~5.5 deg UPWARD!
        protected virtual float GetNaturalMouthAngleDeg()
        {
            return GetVisualHeadAngleDeg() + 30.5f * FacingSign;
        }

        public virtual MascotKind Kind { get { return MascotKind.Dragon; } }

        // The 1★..5★ form being drawn, whatever the mascot is.
        public virtual int FormStar
        {
            get { return DragonStar; }
            set { DragonStar = value; }
        }

        // Space the mascot needs while moving to the right, around its head joint, in pixels at scale 1.
        // Empty for the dragon, whose body goes wherever its head has been.
        public virtual RectangleF GetFlightBox()
        {
            return RectangleF.Empty;
        }

        // The same without what only surrounds the mascot, such as a cloud: how big it is as an opponent.
        public virtual RectangleF GetBodyBox() { return GetFlightBox(); }

        // Side of the square window the mascot is drawn in, in pixels.
        public virtual int GetCanvasSize(float scale)
        {
            return Math.Max(760, Math.Min(1400, (int)Math.Round(920f * Math.Max(0.85f, scale))));
        }

        // Head position relative to the nest perch point while resting (X = forward, Y = down).
        public virtual PointF GetPerchHeadOffset(float scale)
        {
            return new PointF(16f * scale, -24f * scale);
        }

        // With PK on: called before every step with what the mascot is doing in the battle, or null outside of one.
        public virtual void FollowFighter(PkFighter fighter) { }

        // How far it reaches above the cushion while resting, at scale 1; 0 for those that lie down.
        public virtual float RestingHeight { get { return 0f; } }

        // Where the mascot drifts while it hovers next to the cursor.
        public virtual PointF GetHoverSway(double time, float scale)
        {
            return new PointF(0f, (float)Math.Sin(time * 3.4) * 13f * scale);
        }

        // How strongly and how fast the flight path snakes from side to side.
        public virtual float SlitherGain { get { return 1f; } }
        public virtual float SlitherRate { get { return 8.4f; } }

        protected bool IsBlinking { get { return _blinkActiveTimer > 0f; } }

        private float _nextBlinkTimer = 4.5f;
        private float _blinkActiveTimer = 0.0f;
        protected double _animTime = 0.0;

        public readonly List<Particle3D> Particles = new List<Particle3D>();
        protected readonly Random _rng = new Random();

        public Dragon3DRenderer(DragonAssetBundle assets)
        {
            _assets = assets;
            ReadSpine();
        }

        public void Dispose()
        {
            _surfaces.Clear();
            if (_own != null) { _own.Dispose(); _own = null; }
            if (_double != null) { _double.Dispose(); _double = null; }
        }

        public virtual void ResetPose(float x, float y)
        {
            for (int i = 0; i < MaxSpineJoints; i++)
            {
                Jx[i] = x - i * 8f * FacingSign;
                Jy[i] = y;
                Jz[i] = 0f;
                Jang[i] = FacingSign >= 0f ? 0f : 180f;
            }
            ReadSpine();
            for (int i = 0; i < WhiskerNodes; i++)
            {
                _w1x[i] = _w1px[i] = x - i * 5f * FacingSign;
                _w1y[i] = _w1py[i] = y + i * 2f;
                _w2x[i] = _w2px[i] = x - i * 5f * FacingSign;
                _w2y[i] = _w2py[i] = y - i * 2f;
            }
            ResetWardrobe();
        }

        public void StepPreviewPose(
            float dt, float headX, float headY, float headAng,
            float scale, int jointCount, int whiskerCode, bool sleeping, PointF perch)
        {
            FacingSign = 1.0f;
            PerchBlend += ((sleeping ? 1f : 0f) - PerchBlend) * Math.Min(1f, dt * 5f);
            SleepBlend += ((sleeping ? 1f : 0f) - SleepBlend) * Math.Min(1f, dt * 5f);
            StepKinematics(dt, headX, headY, headAng, scale, jointCount, sleeping ? 5f : 180f, whiskerCode, perch, DragonStateData.Realms[2]);
        }

        // Sculpted deterministic Catmull-Rom 3D Medallion Pose for razor-sharp Shop Atlas Portraits!
        public void SetSculptedPortraitPose(PointF[] ctrlPts, int jointCount, float headAngDeg, float facingSign, float scale, int whiskerCode)
        {
            FacingSign = facingSign;
            PerchBlend = 0f;
            SleepBlend = 0f;
            _blinkActiveTimer = 0f;
            _animTime = 1.35;

            int nCtrl = ctrlPts.Length;
            for (int i = 0; i < jointCount; i++)
            {
                float u = (i / (float)Math.Max(1, jointCount - 1)) * (nCtrl - 1);
                int seg = Math.Min(nCtrl - 2, (int)Math.Floor(u));
                float t = u - seg;
                PointF p0 = ctrlPts[Math.Max(0, seg - 1)];
                PointF p1 = ctrlPts[seg];
                PointF p2 = ctrlPts[Math.Min(nCtrl - 1, seg + 1)];
                PointF p3 = ctrlPts[Math.Min(nCtrl - 1, seg + 2)];
                Jx[i] = CatmullRom(p0.X, p1.X, p2.X, p3.X, t);
                Jy[i] = CatmullRom(p0.Y, p1.Y, p2.Y, p3.Y, t);
                Jz[i] = (float)Math.Cos(u * 1.3) * 0.35f;
            }
            Jang[0] = headAngDeg;
            for (int i = 1; i < jointCount; i++)
            {
                Jang[i] = (float)(Math.Atan2(Jy[i - 1] - Jy[i], Jx[i - 1] - Jx[i]) * 180.0 / Math.PI);
            }
            ReadSpine();

            // Sculpt graceful S-flowing 3D whiskers from the snout!
            float hs = GetHeadScale(scale);
            float starWhisk = UseStarRegaliaDefaults ? DragonCatalog.Get(_dragonStar).WhiskerRatio : 1.0f;
            float lenMult = starWhisk * ((whiskerCode == 4) ? 1.42f : ((whiskerCode >= 1) ? 1.22f : 1.05f));
            float rad = GetVisualHeadAngleDeg() * (float)(Math.PI / 180.0);
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);
            float px = -sin * FacingSign;
            float py = cos * FacingSign;
            float snoutDist = 52f * hs;
            _w1x[0] = Jx[0] + cos * snoutDist + px * (-6f * hs);
            _w1y[0] = Jy[0] + sin * snoutDist + py * (-6f * hs);
            _w2x[0] = Jx[0] + cos * snoutDist + px * (10f * hs);
            _w2y[0] = Jy[0] + sin * snoutDist + py * (10f * hs);

            float segLen = 9.5f * scale * lenMult;
            for (int i = 1; i < WhiskerNodes; i++)
            {
                float wf = i / (float)(WhiskerNodes - 1);
                float ang1 = (-150f + (float)Math.Sin(wf * Math.PI * 1.65) * 44f) * (float)(Math.PI / 180.0);
                float ang2 = (-132f - (float)Math.Cos(wf * Math.PI * 1.55) * 42f) * (float)(Math.PI / 180.0);
                _w1x[i] = _w1x[i - 1] + (float)Math.Cos(ang1) * segLen * FacingSign;
                _w1y[i] = _w1y[i - 1] - (float)Math.Sin(ang1) * segLen * 0.68f;
                _w2x[i] = _w2x[i - 1] + (float)Math.Cos(ang2) * segLen * FacingSign;
                _w2y[i] = _w2y[i - 1] - (float)Math.Sin(ang2) * segLen * 0.72f;
            }

            // Sculpt sweeping comet eye light-trail!
            float perpUpX = (float)Math.Sin(rad) * FacingSign;
            float perpUpY = -(float)Math.Cos(rad) * FacingSign;
            float ex = Jx[0] + cos * (39f * hs) + perpUpX * (9f * hs);
            float ey = Jy[0] + sin * (39f * hs) + perpUpY * (9f * hs);
            float facing = FacingSign;
            _eyeTrail.Set(delegate(float t)
            {
                return new PointF(ex - facing * t * 95f * scale, ey + (float)Math.Sin(t * Math.PI * 1.2) * 22f * scale - t * 10f * scale);
            });

            // Let the silk settle into the pose.
            _scarfNear.Reset();
            _scarfFar.Reset();
            for (int i = 0; i < 30; i++) StepWardrobe(0.03f, scale, jointCount, 120f);
        }

        // Clock, blinking and roar blend shared by every mascot.
        protected void StepHeadTimers(float dt)
        {
            _animTime += dt;
            if (_dragonEvolveGlow > 0f) _dragonEvolveGlow = Math.Max(0f, _dragonEvolveGlow - dt * 0.7f);

            if (_blinkActiveTimer > 0f) _blinkActiveTimer -= dt;
            else
            {
                _nextBlinkTimer -= dt;
                if (_nextBlinkTimer <= 0f)
                {
                    _blinkActiveTimer = 0.13f;
                    _nextBlinkTimer = 4.2f + (float)_rng.NextDouble() * 3.8f;
                }
            }

            bool wantRoarLift = (_muzzleFlashHeat > 0.08f && SleepBlend < 0.35f);
            if (wantRoarLift)
                _roarLiftBlend = Math.Min(1.0f, _roarLiftBlend + dt * 15.0f);
            else
                _roarLiftBlend = Math.Max(0.0f, _roarLiftBlend - dt * 5.2f);
        }

        protected void StepSleepBubbles(float dt, float headX, float headY, float scale)
        {
            if (SleepBlend <= 0.65f) return;
            _sleepZAccum += dt;
            if (_sleepZAccum < 1.35f) return;
            _sleepZAccum = 0f;
            if (Particles.Count >= 100) return;

            Particle3D pz = new Particle3D();
            pz.X = headX + FacingSign * 22f * scale;
            pz.Y = headY - 18f * scale;
            pz.VX = FacingSign * 8f + ((float)_rng.NextDouble() - 0.5f) * 10f;
            pz.VY = -24f - (float)_rng.NextDouble() * 10f;
            pz.MaxLife = 2.0f;
            pz.Life = pz.MaxLife;
            pz.Size = (9.5f + (_rng.Next(0, 2) * 3.0f)) * Math.Max(0.75f, Math.Min(1.3f, scale));
            pz.IsSleepZ = true;
            pz.TextGlyph = (_rng.NextDouble() < 0.5) ? "Z" : "z";
            pz.MainColor = Color.FromArgb(255, 235, 165);
            Particles.Add(pz);
        }

        public virtual void StepKinematics(
            float dt, float headX, float headY, float headAng,
            float scale, int jointCount, float speed, int whiskerCode, PointF perch, RealmInfo realm)
        {
            if (_home) LeaveHome();
            _homeLegs = Math.Max(0f, _homeLegs - dt * 3f);
            // How the joint in front moved during this step, in space. Turning around does not count: that only swings the body.
            V3 pull = new V3(headX - Jx[0], headY - Jy[0], 0f);
            Jx[0] = headX;
            Jy[0] = headY;
            Jz[0] = 0.25f;
            Jang[0] = headAng;
            StepHeadTimers(dt);
            _turn.Step(dt, FacingSign);
            _way[0] = _turn.HeadingAt(0f);
            _pitch[0] = PitchOnScreen(headAng);

            float segSpacing = 10.6f * scale;
            float waveSpeed = (SleepBlend > 0.5f) ? 1.8f : 7.0f;
            float moveWaveAmp = ((SleepBlend > 0.5f ? 0.18f : 0.85f) + Math.Min(1.0f, speed / 350f) * 1.35f) * scale;

            // Every joint is moved in the upright plane it points along (S forward, Y down), which itself turns after the head.
            float alongS = 0f, alongY = 0f;     // the joint in front, seen from the head
            bool turning = SpineTurning(jointCount);
            for (int i = 1; i < jointCount; i++)
            {
                float u = (float)i / (float)(jointCount - 1);
                Heading was = _way[i];
                float dx = _backS[i] - (pull.X * was.Cos + pull.Z * was.Sin) - (Breeze + TurnGust * scale * was.Sin) * dt;
                float dy = _backY[i] - pull.Y;

                // A body can be pulled along, not pushed together: backing up moves it as a whole.
                float length = (float)Math.Sqrt(_backS[i] * _backS[i] + _backY[i] * _backY[i]);
                if (length > 0.001f)
                {
                    float bx = _backS[i] / length, by = _backY[i] / length;
                    float push = (pull.X * was.Cos + pull.Z * was.Sin) * bx + pull.Y * by - (turning ? 0f : segSpacing * 0.5f);
                    if (push > 0f) { dx += bx * push; dy += by * push; }
                }
                float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                if (dist < 0.001f) { dx = -1f; dy = 0f; dist = 1f; }
                float newS, newY;

                if (PerchBlend > 0.02f)
                {
                    // Smooth, wide, natural S-arch cradling the Cloud Nest cushion (zero accordion bunching!)
                    double archAng = u * Math.PI * 1.18 + Math.Sin(_animTime * 1.25 + u * 2.0) * 0.06;
                    float spanX = 96f * scale;
                    float coilX = -((float)Math.Sin(archAng * 0.72) * spanX + u * 48f * scale);
                    float coilY = (float)(1.0 - Math.Cos(archAng)) * (22f * scale) + (float)Math.Sin(u * Math.PI) * (14f * scale);

                    float followX = alongS + (dx / dist) * segSpacing;
                    float followY = alongY + (dy / dist) * segSpacing;

                    float blend = 1f - (float)Math.Pow(1f - PerchBlend * 0.35f, dt * TunedFramesPerSecond);
                    float tx = followX * (1.0f - blend) + coilX * blend;
                    float ty = followY * (1.0f - blend) + coilY * blend;

                    float cdx = tx - alongS;
                    float cdy = ty - alongY;
                    ClampVertebraDirection(i, ref cdx, ref cdy, 11.5f);
                    float restSpacing = segSpacing * (1.0f - PerchBlend * 0.24f);
                    newS = cdx * restSpacing;
                    newY = cdy * restSpacing;
                    Jz[i] = (float)Math.Cos(archAng) * 0.45f;
                }
                else
                {
                    float perpX = -(dy / dist);
                    float perpY = (dx / dist);
                    float wave = (float)Math.Sin(i * 0.30 - _animTime * waveSpeed) * moveWaveAmp * (0.25f + 0.75f * u);
                    float tx = alongS + (dx / dist) * segSpacing + perpX * wave * dt * 15f;
                    float ty = alongY + (dy / dist) * segSpacing + perpY * wave * dt * 15f;

                    // Proud upright S-neck posture while roaring fire: chest settles below the lifted head (zero hunchback!)
                    if (_roarLiftBlend > 0.02f && i <= 7)
                    {
                        float neckSettle = (8 - i) * 2.4f * _roarLiftBlend * scale;
                        float desiredMinY = i * 3.8f * _roarLiftBlend * scale;
                        if (ty < desiredMinY)
                        {
                            ty += Math.Min(desiredMinY - ty, neckSettle * dt * 12f);
                        }
                    }

                    float cdx = tx - alongS;
                    float cdy = ty - alongY;
                    ClampVertebraDirection(i, ref cdx, ref cdy, 13.0f);
                    newS = cdx * segSpacing;
                    newY = cdy * segSpacing;
                    Jz[i] = (float)Math.Sin(i * 0.28 - _animTime * 6.2) * 0.45f;
                }

                pull = pull + new V3((newS - _backS[i]) * was.Cos, newY - _backY[i], (newS - _backS[i]) * was.Sin);
                _backS[i] = newS;
                _backY[i] = newY;
                alongS += newS;
                alongY += newY;
                _pitch[i] = (float)(Math.Atan2(-newY, -newS) * 180.0 / Math.PI);
                _way[i] = _turn.HeadingAt(i * JointLag);
                Jx[i] = Jx[i - 1] + newS * _way[i].Cos;
                Jy[i] = Jy[i - 1] + newY;
                _depth[i] = _depth[i - 1] + newS * _way[i].Sin;

                Jang[i] = (float)(Math.Atan2(Jy[i - 1] - Jy[i], Jx[i - 1] - Jx[i]) * 180.0 / Math.PI);
            }

            FadeFromHome(dt, jointCount);

            StepSleepBubbles(dt, headX, headY, scale);
            StepWhiskers(dt, headX, headY, scale, whiskerCode);
            StepEyeTrail(dt, headX, headY, scale);
            StepWardrobe(dt, scale, jointCount, speed);
            StepParticles(dt, realm, scale, speed, jointCount);
        }

        private void ClampVertebraDirection(int i, ref float dirX, ref float dirY, float maxDeg)
        {
            // Reference backward direction from joint i-1 (when roaring, tilt neck socket exit down-back to match lifted head!)
            float prevAng = _pitch[i - 1];
            if (i == 1 && _roarLiftBlend > 0.01f && PerchBlend < 0.4f)
            {
                prevAng -= 21.0f * _roarLiftBlend;
            }
            float refBackRad = (prevAng + 180.0f) * (float)(Math.PI / 180.0);
            float rx = (float)Math.Cos(refBackRad);
            float ry = (float)Math.Sin(refBackRad);

            float len = (float)Math.Sqrt(dirX * dirX + dirY * dirY);
            if (len < 0.001f)
            {
                dirX = rx;
                dirY = ry;
                return;
            }
            dirX /= len;
            dirY /= len;

            float dot = dirX * rx + dirY * ry;
            float cross = rx * dirY - ry * dirX;
            float ang = (float)Math.Atan2(cross, dot);
            float maxRad = maxDeg * (float)(Math.PI / 180.0);
            if (ang > maxRad) ang = maxRad;
            else if (ang < -maxRad) ang = -maxRad;

            float ca = (float)Math.Cos(ang);
            float sa = (float)Math.Sin(ang);
            dirX = rx * ca - ry * sa;
            dirY = rx * sa + ry * ca;
        }

        private void StepWhiskers(float dt, float headX, float headY, float scale, int wCode)
        {
            float hs = GetHeadScale(scale);
            float starWhisk = UseStarRegaliaDefaults ? DragonCatalog.Get(_dragonStar).WhiskerRatio : 1.0f;
            float lenMult = starWhisk * ((wCode == 4) ? 1.45f : ((wCode >= 1) ? 1.18f : 1.0f));
            GearFrame head = HeadFrame(headX, headY, hs);
            float right = _way[0].NearSide * 9f;        // one on each side of the snout
            V3 far = head.At(52f, 6f, -right), near = head.At(52f, -10f, right);
            far = InFront(far, 0, 0, hs);
            near = InFront(near, 0, 0, hs);
            _w1x[0] = far.X;
            _w1y[0] = far.Y;
            _w2x[0] = near.X;
            _w2y[0] = near.Y;

            float segLen = 7.2f * scale * lenMult;
            StepVerlet(_w1x, _w1y, _w1px, _w1py, segLen, dt, 0.0, 6f);
            StepVerlet(_w2x, _w2y, _w2px, _w2py, segLen, dt, 1.8, 26f);     // the near one hangs lower, clear of the face
            _whiskerDt = dt;
        }

        private void StepVerlet(float[] x, float[] y, float[] ox, float[] oy, float segLen, float dt, double phaseOffset, float weight)
        {
            float calm = 1.0f - SleepBlend * 0.7f;
            float frames = dt * TunedFramesPerSecond;
            float keep = (float)Math.Pow(0.87f, frames) * dt / Math.Max(0.001f, _whiskerDt);
            dt *= frames;       // from here on: a push per tuned frame, spread over the time that really passed
            for (int i = 1; i < WhiskerNodes; i++)
            {
                float vx = (x[i] - ox[i]) * keep;
                float vy = (y[i] - oy[i]) * keep;
                ox[i] = x[i];
                oy[i] = y[i];

                // Gentle backward-swept flow so whiskers trail gracefully along the cheek instead of hanging straight down!
                float sweepBackX = -_way[0].Cos * 26f * dt;
                float bx = (float)Math.Sin(_animTime * 5.0 + i * 0.5 + phaseOffset) * 18f * calm * dt + sweepBackX;
                float by = ((float)Math.Cos(_animTime * 4.2 + i * 0.4 + phaseOffset) * 14f * calm + weight) * dt;
                x[i] += vx + bx;
                y[i] += vy + by;
            }
            for (int iter = 0; iter < 3; iter++)
            {
                for (int i = 1; i < WhiskerNodes; i++)
                {
                    float dx = x[i] - x[i - 1];
                    float dy = y[i] - y[i - 1];
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (d > 0.001f)
                    {
                        float diff = (d - segLen) / d;
                        if (i == 1) { x[i] -= dx * diff; y[i] -= dy * diff; }
                        else
                        {
                            x[i - 1] += dx * diff * 0.35f;
                            y[i - 1] += dy * diff * 0.35f;
                            x[i] -= dx * diff * 0.65f;
                            y[i] -= dy * diff * 0.65f;
                        }
                    }
                }
            }
        }

        private void StepEyeTrail(float dt, float headX, float headY, float scale)
        {
            float hs = GetHeadScale(scale);
            V3 eye = HeadFrame(headX, headY, hs).At(39f, 9f, 0f);
            _eyeTrail.Step(dt, new PointF(eye.X, eye.Y));
        }

        // The brighter ones among the sparks that rise from a body in its own colours.
        protected virtual Color HotSpark { get { return Color.FromArgb(255, 240, 150); } }

        protected void StepParticles(float dt, RealmInfo realm, float scale, float speed, int jointCount)
        {
            if (_muzzleFlashHeat > 0f)
            {
                _muzzleFlashHeat = Math.Max(0f, _muzzleFlashHeat - dt * 3.8f);
                if (_muzzleFlashHeat <= 0.01f) { _prevMouthX = float.NaN; _prevMouthY = float.NaN; }
            }

            if (SleepBlend < 0.5f)
            {
                float rate = (speed > 80f ? 11f : 1.8f) * (0.6f + realm.RealmIndex * 0.22f);
                if (_rng.NextDouble() < rate * dt && Particles.Count < 220)
                {
                    int idx = _rng.Next(0, Math.Max(1, jointCount));
                    Particle3D p = new Particle3D();
                    p.X = Jx[idx] + ((float)_rng.NextDouble() - 0.5f) * 22f * scale;
                    p.Y = Jy[idx] + ((float)_rng.NextDouble() - 0.5f) * 22f * scale;
                    p.VX = ((float)_rng.NextDouble() - 0.5f) * 24f;
                    p.VY = -12f - (float)_rng.NextDouble() * 20f;
                    p.MaxLife = 0.55f + (float)_rng.NextDouble() * 0.35f;
                    p.Life = p.MaxLife;
                    p.Size = (3.0f + (float)_rng.NextDouble() * 3.5f) * Math.Min(1.25f, scale);
                    bool plain = _style == SkinStyle.Get(0);
                    if (_rng.NextDouble() < 0.65) p.MainColor = plain ? realm.GlowColor : _style.Trail;
                    else p.MainColor = plain ? HotSpark : _style.TrailHot;
                    Particles.Add(p);
                }
            }

            float frames = dt * TunedFramesPerSecond;
            float emberDrag = (float)Math.Pow(0.96, frames), iceDrag = (float)Math.Pow(0.97, frames), flameDrag = (float)Math.Pow(0.945, frames);
            for (int i = Particles.Count - 1; i >= 0; i--)
            {
                Particle3D p = Particles[i];
                p.Life -= dt;
                if (p.Life <= 0f) { Particles.RemoveAt(i); continue; }
                if (p.IsShockwave) p.Size += dt * 340f;
                else if (p.IsSleepZ)
                {
                    p.X += p.VX * dt + (float)Math.Sin(_animTime * 3.2 + p.Life * 4.0) * 14f * dt;
                    p.Y += p.VY * dt;
                }
                else if (!p.IsLightningBolt)
                {
                    p.X += p.VX * dt;
                    p.Y += p.VY * dt;
                    p.AngleRad += p.SpinRadPerSec * dt;
                    if (p.IsBreath)
                    {
                        // Real fluid expansion & thermal buoyancy as flame jet travels away from muzzle!
                        float drag = p.IsEmberSpark ? emberDrag : (p.IsIceShard ? iceDrag : flameDrag);
                        p.VX *= drag;
                        p.VY = p.VY * drag - (p.IsIceShard ? -14f : 38f) * dt;
                        if (p.VfxSpriteIdx >= 0 && !p.IsIceShard)
                        {
                            p.Size += dt * 46f * Math.Max(0.6f, scale);
                        }
                    }
                }
            }
        }

        // Continuous 3D Volumetric Dragon Breath Streamer (for Middle-Mouse Hold & Drag + Fitting Room!)
        public virtual void StreamContinuous3DBreath(float dt, int bCode, float scale, float baseVx, float baseVy, PointF? aimTarget)
        {
            _muzzleFlashHeat = 1.0f;
            if (SleepBlend < 0.35f) _roarLiftBlend = Math.Min(1.0f, Math.Max(_roarLiftBlend, 0.78f) + dt * 15.0f);
            float rate = (bCode == 0) ? 75f : 115f;
            _breathStreamAccum += dt * rate;
            int toSpawn = (int)_breathStreamAccum;
            if (toSpawn <= 0)
            {
                // Still update live aim ray for the jaw-locked core flame cone every single frame!
                UpdateLiveBreathAim(scale, aimTarget);
                return;
            }
            _breathStreamAccum -= toSpawn;
            if (toSpawn > 10) toSpawn = 10;

            SpawnVolumetricBreathInternal(bCode, scale, baseVx, baseVy, toSpawn, aimTarget, Math.Min(1f, toSpawn / rate * TunedFramesPerSecond));
        }

        public virtual void SpawnBreathBurst(int bCode, float scale, float baseVx, float baseVy, int count)
        {
            _muzzleFlashHeat = 1.0f;
            if (SleepBlend < 0.35f) _roarLiftBlend = 1.0f;
            SpawnVolumetricBreathInternal(bCode, scale, baseVx, baseVy, count, null, 0f);
        }

        // null: it breathes fire. Otherwise lightning of this colour, and no fire at all.
        protected virtual Color? LightningOf(int breathCode)
        {
            int style = Volt.StyleOf(breathCode);
            return style > 0 ? Volt.StyleColour(style) : (Color?)null;
        }

        private void SpawnLightningBreath(Color glow, float scale, int count, float chance)
        {
            float vfxScale = Math.Max(0.62f, scale), mx, my;
            GetOpenJawsMouthWorldPos(scale, out mx, out my);
            float cos = (float)Math.Cos(_lastBreathAimRad), sin = (float)Math.Sin(_lastBreathAimRad);
            for (int i = 0; i < count; i++)
            {
                if (_rng.NextDouble() > 0.5) continue;
                // Sparks jump off along the way and fly on.
                float at = _lastBreathReach * (float)_rng.NextDouble(), speed = 160f + 260f * (float)_rng.NextDouble();
                double a = _lastBreathAimRad + (_rng.NextDouble() - 0.5) * 2.2;
                Particle3D p = new Particle3D();
                p.X = mx + cos * at;
                p.Y = my + sin * at;
                p.VX = (float)Math.Cos(a) * speed;
                p.VY = (float)Math.Sin(a) * speed;
                p.IsBreath = p.IsEmberSpark = true;
                p.Size = (2.0f + 2.2f * (float)_rng.NextDouble()) * vfxScale;
                p.Life = p.MaxLife = 0.18f + 0.22f * (float)_rng.NextDouble();
                p.MainColor = glow;
                p.SubColor = Mix(glow, Color.White, 0.75f);
                Particles.Add(p);
            }
            if (_rng.NextDouble() > 0.55 * chance) return;
            Particle3D bolt = BuildFractalLightningParticle(mx, my, _lastBreathAimRad, _lastBreathReach, vfxScale, false);
            bolt.MainColor = glow;
            bolt.SubColor = Mix(glow, Color.White, 0.7f);
            Particles.Add(bolt);
        }

        // The bolts that stay at the mouth as long as it goes on; they jump to a new shape all the time.
        private void AddLightningBreath(float mx, float my, Color glow, float vfxScale, int style)
        {
            float cos = (float)Math.Cos(_lastBreathAimRad), sin = (float)Math.Sin(_lastBreathAimRad), len = _lastBreathReach, power = Math.Min(1f, _muzzleFlashHeat);
            int beat = Volt.Beat(_animTime, 24.0);
            Color core = Mix(glow, Color.White, style == 4 ? 0.8f : style == 3 ? 0.28f : 0.55f);
            if (style > 0) { AddWornLightning(mx, my, cos, sin, len, core, glow, power, vfxScale, style, beat); return; }
            for (int i = 0; i < 3; i++)
            {
                float side = (i - 1) * 16f * vfxScale;
                PointF[] path = Volt.Path(mx, my, mx + cos * len - sin * side, my + sin * len + cos * side, 10, 0.055f + 0.02f * i, beat * 3 + i);
                _lights.Beam(path, Volt.Taper(path.Length, (i == 1 ? 4.2f : 2.4f) * vfxScale, 1.2f * vfxScale), core, glow, power);
            }
            for (int i = 0; i < 5; i++)
            {
                float at = len * (0.15f + 0.75f * Volt.Rnd(beat + i * 5)), turn = _lastBreathAimRad + (i % 2 == 0 ? 0.8f : -0.8f), far = (26f + 34f * Volt.Rnd(beat + i * 3)) * vfxScale;
                float bx = mx + cos * at, by = my + sin * at;
                PointF[] twig = Volt.Path(bx, by, bx + (float)Math.Cos(turn) * far, by + (float)Math.Sin(turn) * far, 4, 0.2f, beat * 7 + i);
                _lights.Beam(twig, Volt.Taper(twig.Length, 1.7f * vfxScale, 0.4f * vfxScale), core, glow, 0.9f * power);
            }
            _lights.Add(LightBatch.Disc, mx + cos * len, my + sin * len, 90f * vfxScale, 90f * vfxScale, 0f, glow, 0.7f * power);
            _lights.Add(LightBatch.Star, mx + cos * len, my + sin * len, 120f * vfxScale, 120f * vfxScale, beat, core, 0.8f * power);
        }

        private void Strand(float x0, float y0, float x1, float y1, int count, float wild, float from, float to, Color core, Color glow, float power, int seed)
        {
            PointF[] path = Volt.Path(x0, y0, x1, y1, count, wild, seed);
            _lights.Beam(path, Volt.Taper(path.Length, from, to), core, glow, power);
        }

        // The four kinds of lightning from the shop, each with a shape of its own.
        private void AddWornLightning(float mx, float my, float cos, float sin, float len, Color core, Color glow, float power, float k, int style, int beat)
        {
            float ex = mx + cos * len, ey = my + sin * len;
            switch (style)
            {
                case 1:
                    // A lance, as good as straight, with thorns on both sides.
                    _lights.Beam(new PointF[] { new PointF(mx, my), new PointF(ex, ey) }, new float[] { 9f * k, 4f * k }, glow, glow, 0.75f * power);
                    Strand(mx, my, ex, ey, 12, 0.022f, 5.5f * k, 2.6f * k, core, glow, power, beat);
                    for (int i = 0; i < 10; i++)
                    {
                        float at = len * (0.10f + 0.085f * i), turn = _lastBreathAimRad + (i % 2 == 0 ? 0.62f : -0.62f), far = (24f + 34f * Volt.Rnd(beat + i * 3)) * k, bx = mx + cos * at, by = my + sin * at;
                        Strand(bx, by, bx + (float)Math.Cos(turn) * far, by + (float)Math.Sin(turn) * far, 3, 0.16f, 2.2f * k, 0.4f * k, core, glow, 0.95f * power, beat * 5 + i);
                    }
                    break;
                case 2:
                    // Two strands that wind around each other and meet again at the end.
                    for (int twin = 0; twin < 2; twin++)
                    {
                        const int steps = 22;
                        PointF[] path = new PointF[steps + 1];
                        for (int i = 0; i <= steps; i++)
                        {
                            float t = i / (float)steps, wide = 27f * k * (float)Math.Sin(Math.PI * Math.Min(1f, 0.06f + t * 0.94f));
                            float off = (float)Math.Sin(t * 13.0 - _animTime * 17.0 + twin * Math.PI) * wide + (Volt.Rnd(beat * 7 + twin * 40 + i) - 0.5f) * 11f * k;
                            path[i] = new PointF(mx + cos * len * t - sin * off, my + sin * len * t + cos * off);
                        }
                        _lights.Beam(path, Volt.Taper(steps + 1, 4.4f * k, 2.6f * k), core, glow, power);
                    }
                    Strand(mx, my, ex, ey, 10, 0.04f, 1.6f * k, 1.0f * k, core, glow, 0.8f * power, beat);
                    break;
                case 3:
                    // A claw: five bolts that spread out, the middle one the longest.
                    for (int i = 0; i < 5; i++)
                    {
                        float turn = _lastBreathAimRad + (i - 2) * 0.17f, far = len * (1.05f - 0.10f * Math.Abs(i - 2)), tx = mx + (float)Math.Cos(turn) * far, ty = my + (float)Math.Sin(turn) * far;
                        Strand(mx, my, tx, ty, 9, 0.065f, (i == 2 ? 5.2f : 3.8f) * k, 1.3f * k, core, glow, power, beat * 3 + i * 7);
                        float fork = turn + (i < 2 ? -0.5f : 0.5f), mid = far * 0.62f, bx = mx + (float)Math.Cos(turn) * mid, by = my + (float)Math.Sin(turn) * mid;
                        Strand(bx, by, bx + (float)Math.Cos(fork) * 60f * k, by + (float)Math.Sin(fork) * 60f * k, 4, 0.18f, 1.8f * k, 0.4f * k, core, glow, 0.9f * power, beat + i * 11);
                    }
                    break;
                default:
                    // The storm: a thick stream, and one bolt after the other that comes down on it from above.
                    _lights.Beam(new PointF[] { new PointF(mx, my), new PointF(ex, ey) }, new float[] { 8f * k, 13f * k }, glow, glow, 0.7f * power);
                    for (int i = 0; i < 3; i++) Strand(mx, my, ex - sin * (i - 1) * 22f * k, ey + cos * (i - 1) * 22f * k, 10, 0.06f, (i == 1 ? 5.4f : 2.8f) * k, 1.8f * k, core, glow, power, beat * 3 + i);
                    for (int i = 0; i < 3; i++)
                    {
                        double run = _animTime * 3.4 + i / 3.0;
                        int turnNo = (int)run;
                        float gone = (float)(run - turnNo), at = len * (0.30f + 0.72f * Volt.Rnd(turnNo * 3 + i)), px = mx + cos * at, py = my + sin * at, fade = (1f - gone) * power;
                        Strand(px + (Volt.Rnd(turnNo + i * 5) - 0.5f) * 80f * k, py - 185f * k, px, py, 8, 0.08f, 2.4f * k, 5.0f * k, core, glow, fade, beat + i * 9);
                        float ring = (30f + 110f * gone) * k;
                        _lights.Add(LightBatch.Ring, px, py, ring, ring * 0.45f, 0f, core, 0.9f * fade);
                        _lights.Add(LightBatch.Star, px, py, 110f * k, 110f * k, turnNo, core, fade);
                    }
                    break;
            }
            _lights.Add(LightBatch.Disc, ex, ey, 100f * k, 100f * k, 0f, glow, 0.75f * power);
            _lights.Add(LightBatch.Star, ex, ey, 140f * k, 140f * k, beat, core, 0.8f * power);
        }

        public float LastBreathAimRad { get { return _lastBreathAimRad; } }

        // While PK is on fire goes wherever the player aims, otherwise only where the jaws point naturally.
        public bool FreeAim;

        public PointF GetMouthWorldPos(float scale)
        {
            float mx, my;
            GetOpenJawsMouthWorldPos(scale, out mx, out my);
            return new PointF(mx, my);
        }

        protected virtual void GetOpenJawsMouthWorldPos(float scale, out float mx, out float my)
        {
            // Project from the lifted visual head angle so mouth cavity stays 100% centered between upper & lower roaring fangs!
            float hs = GetHeadScale(scale);
            V3 mouth = HeadFrame(Jx[0], Jy[0], hs).At(64f, -38.5f, 0f);
            mx = mouth.X;
            my = mouth.Y;
        }

        protected void UpdateLiveBreathAim(float scale, PointF? aimTarget)
        {
            float mx, my;
            GetOpenJawsMouthWorldPos(scale, out mx, out my);
            float vfxScale = Math.Max(0.62f, scale);
            _lastBreathAimRad = GetNaturalMouthAngleDeg() * (float)(Math.PI / 180.0);
            _lastBreathReach = 195f * vfxScale;

            if (aimTarget.HasValue)
            {
                float adx = aimTarget.Value.X - mx;
                float ady = aimTarget.Value.Y - my;
                float d2 = adx * adx + ady * ady;
                if (d2 > 25f)
                {
                    // Clamp beam cone relative to facing direction so fire pours naturally forward out of the lifted roaring jaws!
                    float fwdX = Math.Max(22f, adx * FacingSign);
                    float localBeamDeg = (float)(Math.Atan2(ady, fwdX) * 180.0 / Math.PI);
                    if (localBeamDeg < (FreeAim ? -86f : -72f)) localBeamDeg = FreeAim ? -86f : -72f;
                    if (localBeamDeg > (FreeAim ? 86f : 34f)) localBeamDeg = FreeAim ? 86f : 34f;
                    float worldBeamDeg = (FacingSign >= 0f) ? localBeamDeg : (180f - localBeamDeg);
                    _lastBreathAimRad = worldBeamDeg * (float)(Math.PI / 180.0);
                    _lastBreathReach = Math.Max(120f * vfxScale, Math.Min(340f * vfxScale, (float)Math.Sqrt(d2)));
                }
            }
        }

        private void SpawnVolumetricBreathInternal(int bCode, float scale, float baseVx, float baseVy, int count, PointF? aimTarget, float streamFrames)
        {
            // streamFrames: how many tuned frames of a continuous stream this is; 0 for a single burst
            bool isContinuousStream = streamFrames > 0f;
            float chance = isContinuousStream ? streamFrames : 1f;
            if (Particles.Count > 320) return;

            // Enforce generous minimum visual breath scale so even a 50% mini baby dragon shoots a thick, lush, unbroken 3D flame torrent!
            float vfxScale = Math.Max(0.62f, scale);

            float mx, my;
            GetOpenJawsMouthWorldPos(scale, out mx, out my);
            UpdateLiveBreathAim(scale, aimTarget);

            Color? volt = LightningOf(bCode);
            if (volt.HasValue) { SpawnLightningBreath(volt.Value, scale, count, chance); return; }

            float aimRad = _lastBreathAimRad;
            float targetDist = _lastBreathReach;

            if (float.IsNaN(_prevMouthX)) { _prevMouthX = mx; _prevMouthY = my; }

            float jetSpeedBase = isContinuousStream
                ? Math.Max(220f * vfxScale, Math.Min(520f, targetDist * 1.55f))
                : (210f + 85f * vfxScale);

            for (int i = 0; i < count; i++)
            {
                // Sub-step spawn point smoothly between previous frame mouth & current frame mouth so fast mouse drags NEVER leave gaps!
                float subT = (i + 1f) / (float)count;
                float spawnX = _prevMouthX + (mx - _prevMouthX) * subT;
                float spawnY = _prevMouthY + (my - _prevMouthY) * subT;

                double cone = (bCode == 4) ? 0.16 : ((bCode == 5) ? 0.20 : 0.24);
                double ang = aimRad + (_rng.NextDouble() - 0.5) * cone;
                float spd = jetSpeedBase * (0.65f + (float)_rng.NextDouble() * 0.55f);

                Particle3D p = new Particle3D();
                float jitterFwd = (float)_rng.NextDouble() * 24f * vfxScale;
                p.X = spawnX + (float)Math.Cos(ang) * jitterFwd;
                p.Y = spawnY + (float)Math.Sin(ang) * jitterFwd;
                // Couple 72% of dragon flight velocity so the flame plume moves cohesively with the flying dragon!
                p.VX = (float)Math.Cos(ang) * spd + baseVx * 0.72f;
                p.VY = (float)Math.Sin(ang) * spd + baseVy * 0.72f;
                p.IsBreath = true;
                p.AngleRad = (float)ang;
                p.SpinRadPerSec = ((float)_rng.NextDouble() - 0.5f) * 2.2f;

                switch (bCode)
                {
                    case 0: // Đốm Lửa Sơ Khai
                        p.VfxSpriteIdx = 2;
                        p.MaxLife = 0.38f + (float)_rng.NextDouble() * 0.20f;
                        p.Size = (26f + (float)_rng.NextDouble() * 14f) * vfxScale;
                        p.Stretch = 1.65f;
                        p.MainColor = Color.FromArgb(255, 145, 45);
                        p.SubColor = Color.FromArgb(255, 240, 170);
                        break;

                    case 1: // Tam Muội Chân Hỏa
                        p.VfxSpriteIdx = (_rng.Next(0, 2) == 0) ? 0 : 1;
                        p.MaxLife = 0.46f + (float)_rng.NextDouble() * 0.24f;
                        p.Size = (36f + (float)_rng.NextDouble() * 20f) * vfxScale;
                        p.Stretch = 1.75f;
                        p.MainColor = Color.FromArgb(255, 78, 18);
                        p.SubColor = Color.FromArgb(255, 242, 165);
                        break;

                    case 2: // Hàn Băng Tuyệt Đỉnh
                        bool isCrystal = (_rng.NextDouble() < 0.34);
                        p.VfxSpriteIdx = isCrystal ? 4 : 3;
                        p.IsIceShard = isCrystal;
                        p.MaxLife = isCrystal ? (0.50f + (float)_rng.NextDouble() * 0.22f) : (0.46f + (float)_rng.NextDouble() * 0.22f);
                        p.Size = (isCrystal ? (20f + (float)_rng.NextDouble() * 14f) : (34f + (float)_rng.NextDouble() * 18f)) * vfxScale;
                        p.Stretch = 1.65f;
                        p.SpinRadPerSec = isCrystal ? (((float)_rng.NextDouble() - 0.5f) * 7.0f) : p.SpinRadPerSec;
                        p.MainColor = Color.FromArgb(70, 215, 255);
                        p.SubColor = Color.FromArgb(235, 252, 255);
                        break;

                    case 3: // Thanh Liên Địa Tâm Hỏa
                        p.VfxSpriteIdx = 5;
                        p.MaxLife = 0.46f + (float)_rng.NextDouble() * 0.24f;
                        p.Size = (35f + (float)_rng.NextDouble() * 19f) * vfxScale;
                        p.Stretch = 1.72f;
                        p.MainColor = Color.FromArgb(30, 235, 165);
                        p.SubColor = Color.FromArgb(205, 255, 235);
                        break;

                    case 4: // Tử Lôi Thần Điện
                        p.VfxSpriteIdx = 6;
                        p.MaxLife = 0.38f + (float)_rng.NextDouble() * 0.18f;
                        p.Size = (32f + (float)_rng.NextDouble() * 16f) * vfxScale;
                        p.Stretch = 1.85f;
                        p.MainColor = Color.FromArgb(185, 78, 255);
                        p.SubColor = Color.FromArgb(145, 245, 255);
                        break;

                    default: // Tinh Hà Hủy Diệt
                        p.VfxSpriteIdx = 7;
                        p.MaxLife = 0.48f + (float)_rng.NextDouble() * 0.24f;
                        p.Size = (38f + (float)_rng.NextDouble() * 22f) * vfxScale;
                        p.Stretch = 1.88f;
                        int hueStep = (i * 55 + (int)(_animTime * 260)) % 360;
                        p.MainColor = ColorFromHsv(hueStep, 0.85f, 1.0f);
                        p.SubColor = Color.FromArgb(255, 255, 240);
                        break;
                }

                p.Life = p.MaxLife;
                Particles.Add(p);

                if (_rng.NextDouble() < 0.45 && Particles.Count < 325)
                {
                    Particle3D sp = new Particle3D();
                    double sang = aimRad + (_rng.NextDouble() - 0.5) * 0.48;
                    float sspd = spd * (0.85f + (float)_rng.NextDouble() * 0.45f);
                    sp.X = spawnX;
                    sp.Y = spawnY;
                    sp.VX = (float)Math.Cos(sang) * sspd + baseVx * 0.65f;
                    sp.VY = (float)Math.Sin(sang) * sspd + baseVy * 0.65f;
                    sp.IsBreath = true;
                    sp.IsEmberSpark = true;
                    sp.MaxLife = 0.34f + (float)_rng.NextDouble() * 0.26f;
                    sp.Life = sp.MaxLife;
                    sp.Size = (2.2f + (float)_rng.NextDouble() * 2.4f) * vfxScale;
                    sp.MainColor = p.MainColor;
                    sp.SubColor = p.SubColor;
                    Particles.Add(sp);
                }
            }

            _prevMouthX = mx;
            _prevMouthY = my;

            if ((bCode == 4 || bCode == 5) && _rng.NextDouble() < (bCode == 4 ? 0.88 : 0.48) * chance && Particles.Count < 325)
            {
                Particle3D bolt = BuildFractalLightningParticle(mx, my, aimRad, targetDist, vfxScale, bCode == 5);
                Particles.Add(bolt);
            }

            if (bCode == 5 && (!isContinuousStream || _rng.NextDouble() < 0.16 * chance))
            {
                Particle3D sw = new Particle3D();
                sw.X = mx;
                sw.Y = my;
                sw.MaxLife = 0.42f;
                sw.Life = 0.42f;
                sw.Size = 10f * vfxScale;
                sw.IsShockwave = true;
                sw.MainColor = Color.FromArgb(255, 225, 110);
                Particles.Add(sw);
            }
        }

        private Particle3D BuildFractalLightningParticle(float mx, float my, float aimRad, float reach, float scale, bool cosmicGold)
        {
            int segs = 9;
            PointF[] mainPts = new PointF[segs + 1];
            mainPts[0] = new PointF(mx, my);
            float cos = (float)Math.Cos(aimRad);
            float sin = (float)Math.Sin(aimRad);
            float px = -sin;
            float py = cos;

            for (int k = 1; k <= segs; k++)
            {
                float frac = k / (float)segs;
                float env = (float)Math.Sin(frac * Math.PI);
                float jitter = ((float)_rng.NextDouble() - 0.5f) * 34f * scale * env;
                mainPts[k] = new PointF(
                    mx + cos * (reach * frac) + px * jitter,
                    my + sin * (reach * frac) + py * jitter);
            }

            // Secondary fork branching off segment 4
            PointF[] branch = new PointF[5];
            branch[0] = mainPts[4];
            float forkAng = aimRad + (_rng.NextDouble() < 0.5 ? 0.45f : -0.45f);
            float fCos = (float)Math.Cos(forkAng);
            float fSin = (float)Math.Sin(forkAng);
            for (int k = 1; k < 5; k++)
            {
                float d = (reach * 0.12f) * k;
                branch[k] = new PointF(
                    branch[0].X + fCos * d + ((float)_rng.NextDouble() - 0.5f) * 14f * scale,
                    branch[0].Y + fSin * d + ((float)_rng.NextDouble() - 0.5f) * 14f * scale);
            }

            Particle3D p = new Particle3D();
            p.X = mx;
            p.Y = my;
            p.IsBreath = true;
            p.IsLightningBolt = true;
            p.BoltPoints = mainPts;
            p.BoltBranch = branch;
            p.MaxLife = 0.14f + (float)_rng.NextDouble() * 0.08f;
            p.Life = p.MaxLife;
            p.Size = scale;
            p.MainColor = cosmicGold ? Color.FromArgb(255, 210, 75) : Color.FromArgb(185, 75, 255);
            p.SubColor = cosmicGold ? Color.FromArgb(255, 255, 235) : Color.FromArgb(155, 248, 255);
            return p;
        }

        // Starts an empty mesh layer of the given size.
        protected void BeginMeshLayer(int w, int h)
        {
            EnsureMeshLayerSize(w, h);
            _meshUsed = Rectangle.Empty;
            _triangleCount = 0;
            _firstTriangle = 0;
        }

        private void MarkMeshUsed(int minX, int minY, int maxX, int maxY)
        {
            Rectangle rc = Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1);
            _meshUsed = _meshUsed.IsEmpty ? rc : Rectangle.Union(_meshUsed, rc);
        }

        private void EnsureMeshLayerSize(int w, int h)
        {
            if (_meshPixels != null && _meshW == w && _meshH == h) return;
            _meshW = w;
            _meshH = h;
            _meshUsed = Rectangle.Empty;
            _meshPixels = new int[w * h];
            _shadowStamp = new byte[w * h];
        }

        // =====================================================================
        // WATERTIGHT SPINE-3D CURVED RIBBON MESH BUILDER & RASTERIZER
        // =====================================================================
        private void RenderSeamlessBodyAndTailMesh(int winX, int winY, int viewW, int viewH, int slot, Bitmap stripBmp, float scale, int jointCount)
        {
            BeginMeshLayer(viewW, viewH);

            // 1. Build cumulative arc-length from Tail Tip (jointCount - 1) to Neck Socket (0)
            _arcLen[0] = 0f;
            for (int k = 1; k < jointCount; k++)
            {
                int curJ = (jointCount - 1) - k;
                int prevJ = curJ + 1;
                float dx = Jx[curJ] - Jx[prevJ];
                float dy = Jy[curJ] - Jy[prevJ];
                _arcLen[k] = _arcLen[k - 1] + (float)Math.Sqrt(dx * dx + dy * dy);
            }
            float totalArc = Math.Max(1f, _arcLen[jointCount - 1]);

            // 2. Resample spine smoothly onto MeshStations uniform stations using Catmull-Rom interpolation!
            int segIdx = 0;
            for (int s = 0; s < MeshStations; s++)
            {
                float targetD = (s / (float)(MeshStations - 1)) * totalArc;
                while (segIdx < jointCount - 2 && _arcLen[segIdx + 1] < targetD) segIdx++;

                float d0 = _arcLen[segIdx];
                float d1 = _arcLen[segIdx + 1];
                float t = (d1 > d0 + 0.0001f) ? (targetD - d0) / (d1 - d0) : 0f;

                // Map station back to Jx/Jy indices (tail -> neck)
                int j1 = (jointCount - 1) - segIdx;
                int j2 = j1 - 1;
                int j0 = Math.Min(jointCount - 1, j1 + 1);
                int j3 = Math.Max(0, j2 - 1);

                _mx[s] = CatmullRom(Jx[j0], Jx[j1], Jx[j2], Jx[j3], t) - winX;
                _my[s] = CatmullRom(Jy[j0], Jy[j1], Jy[j2], Jy[j3], t) - winY;
                _mz[s] = Jz[j1] * (1f - t) + Jz[j2] * t;
            }

            // 3. Compute screen-consistent Dorsal Up normals & smooth them so tight curves never pinch!
            for (int s = 0; s < MeshStations; s++)
            {
                int s0 = Math.Max(0, s - 1);
                int s1 = Math.Min(MeshStations - 1, s + 1);
                float tx = _mx[s1] - _mx[s0];
                float ty = _my[s1] - _my[s0];
                float tl = (float)Math.Sqrt(tx * tx + ty * ty);
                if (tl < 0.001f) { tx = FacingSign; ty = 0f; tl = 1f; }
                tx /= tl;
                ty /= tl;
                // Dorsal Up perpendicular to tangent (pointing towardHead)
                _upx[s] = ty * FacingSign;
                _upy[s] = -tx * FacingSign;
            }

            // 4-pass normal smoothing prevents self-intersecting bowties on tight turns/coils!
            for (int pass = 0; pass < 4; pass++)
            {
                _tmpX[0] = _upx[0]; _tmpY[0] = _upy[0];
                _tmpX[MeshStations - 1] = _upx[MeshStations - 1];
                _tmpY[MeshStations - 1] = _upy[MeshStations - 1];
                for (int s = 1; s < MeshStations - 1; s++)
                {
                    float nx = 0.25f * _upx[s - 1] + 0.50f * _upx[s] + 0.25f * _upx[s + 1];
                    float ny = 0.25f * _upy[s - 1] + 0.50f * _upy[s] + 0.25f * _upy[s + 1];
                    float nl = (float)Math.Sqrt(nx * nx + ny * ny);
                    if (nl > 0.001f) { _tmpX[s] = nx / nl; _tmpY[s] = ny / nl; }
                    else { _tmpX[s] = _upx[s]; _tmpY[s] = _upy[s]; }
                }
                Array.Copy(_tmpX, _upx, MeshStations);
                Array.Copy(_tmpY, _upy, MeshStations);
            }

            // 4. Compute ribbon edge vertices matching BodyMeta (35px cylinder thickness at scale = 1.0, scaled by Star morphology!)
            float thickMult = UseStarRegaliaDefaults ? DragonCatalog.Get(_dragonStar).BodyThickRatio : 1.0f;
            float screenThick = 35.0f * scale * thickMult;
            float texScale = screenThick / Math.Max(1f, BodyMeta.Thick);
            float baseTopExt = BodyMeta.CenterY * texScale;
            float baseBotExt = (BodyMeta.TexH - BodyMeta.CenterY) * texScale;

            float drawn = Math.Max(4f, (float)Math.Round(texScale * ArtRatio * 50f)) / 50f;      // in steps, so a growing dragon does not need a new picture every frame
            SkinSurface skin = GetSurface(slot, stripBmp, Math.Max(64f, stripBmp.Width * drawn), Math.Max(16f, stripBmp.Height * drawn));
            for (int c = 0; c < skin.Columns; c++)
            {
                int s = Math.Min(MeshStations - 1, c * MeshStations / skin.Columns);
                skin.AimColumn(c, -_upy[s] * FacingSign, _upx[s] * FacingSign, -_upx[s], -_upy[s]);
            }
            PremulTextureBuffer tex = skin.Light(Target, _style, _animTime, 1f, 1f / Math.Max(0.5f, scale), 3);
            float twMax = tex.Width - 1.001f;
            float thMax = tex.Height - 1.001f;

            int minBoundX = viewW, maxBoundX = 0, minBoundY = viewH, maxBoundY = 0;

            for (int s = 0; s < MeshStations; s++)
            {
                float zScale = 1.0f + _mz[s] * 0.07f;
                float te = baseTopExt * zScale;
                float be = baseBotExt * zScale;
                _topX[s] = _mx[s] + _upx[s] * te;
                _topY[s] = _my[s] + _upy[s] * te;
                _botX[s] = _mx[s] - _upx[s] * be;
                _botY[s] = _my[s] - _upy[s] * be;

                int xLo = (int)Math.Floor(Math.Min(_topX[s], _botX[s])) - 2;
                int xHi = (int)Math.Ceiling(Math.Max(_topX[s], _botX[s])) + (int)(8f * scale) + 4;
                int yLo = (int)Math.Floor(Math.Min(_topY[s], _botY[s])) - 2;
                int yHi = (int)Math.Ceiling(Math.Max(_topY[s], _botY[s])) + (int)(22f * scale) + 4;
                if (xLo < minBoundX) minBoundX = xLo;
                if (xHi > maxBoundX) maxBoundX = xHi;
                if (yLo < minBoundY) minBoundY = yLo;
                if (yHi > maxBoundY) maxBoundY = yHi;
            }

            minBoundX = Math.Max(0, minBoundX);
            minBoundY = Math.Max(0, minBoundY);
            maxBoundX = Math.Min(viewW - 1, maxBoundX);
            maxBoundY = Math.Min(viewH - 1, maxBoundY);
            if (minBoundX >= maxBoundX || minBoundY >= maxBoundY) return;

            // Clear shadow stamp only within active bounding rectangle
            for (int row = minBoundY; row <= maxBoundY; row++)
            {
                Array.Clear(_shadowStamp, row * viewW + minBoundX, maxBoundX - minBoundX + 1);
            }

            // 5. Soft 3D Floating Drop-Shadow Pass (single-stamped so overlapping coils never double-darken!)
            float shOffX = 4.0f * scale;
            float shOffY = 15.0f * scale;
            for (int s = 0; s < MeshStations - 1; s++)
            {
                float u0 = (s / (float)(MeshStations - 1)) * twMax;
                float u1 = ((s + 1) / (float)(MeshStations - 1)) * twMax;
                RasterizeShadowTri(
                    _topX[s] + shOffX, _topY[s] + shOffY, u0, 0f,
                    _topX[s + 1] + shOffX, _topY[s + 1] + shOffY, u1, 0f,
                    _botX[s + 1] + shOffX, _botY[s + 1] + shOffY, u1, thMax,
                    tex, viewW, viewH);
                RasterizeShadowTri(
                    _topX[s] + shOffX, _topY[s] + shOffY, u0, 0f,
                    _botX[s + 1] + shOffX, _botY[s + 1] + shOffY, u1, thMax,
                    _botX[s] + shOffX, _botY[s] + shOffY, u0, thMax,
                    tex, viewW, viewH);
            }

            // 6. Main Crisp Bilinear Textured 3D Body + Tail Mesh Pass!
            int quadCount = MeshStations - 1;
            int[] quadOrder = new int[quadCount];
            for (int q = 0; q < quadCount; q++) quadOrder[q] = q; // 0 = Tail -> quadCount-1 = Neck

            if (PerchBlend > 0.40f)
            {
                // Depth-sort coils in 3D when curled on the Cloud Nest!
                Array.Sort(quadOrder, delegate(int a, int b)
                {
                    float za = _mz[a] + a * 0.006f;
                    float zb = _mz[b] + b * 0.006f;
                    return za.CompareTo(zb);
                });
            }

            for (int qi = 0; qi < quadCount; qi++)
            {
                int s = quadOrder[qi];
                float u0 = (s / (float)quadCount) * twMax;
                float u1 = ((s + 1) / (float)quadCount) * twMax;

                RasterizeTexturedTri(
                    _topX[s], _topY[s], u0, 0f,
                    _topX[s + 1], _topY[s + 1], u1, 0f,
                    _botX[s + 1], _botY[s + 1], u1, thMax,
                    tex, viewW, viewH);

                RasterizeTexturedTri(
                    _topX[s], _topY[s], u0, 0f,
                    _botX[s + 1], _botY[s + 1], u1, thMax,
                    _botX[s], _botY[s], u0, thMax,
                    tex, viewW, viewH);
            }

            CompositeMeshLayer();
        }

        // Hands the triangles added since the last call to the surface as one layer. A frame may do this several times,
        // so other things can lie between the parts.
        protected void CompositeMeshLayer()
        {
            Rectangle rc = _meshUsed;
            int first = _firstTriangle, last = _triangleCount;
            _meshUsed = Rectangle.Empty;
            _firstTriangle = last;
            if (rc.IsEmpty) return;
            LayeredCanvas target = Target;
            target.Add(rc.Top, rc.Bottom, delegate(int from, int to)
            {
                FillTriangleRows(first, last, from, to);
                target.BlendRows(_meshPixels, rc, from, to, true);
            });
        }

        // Narrows [from, to] to the pixels of a row where start + step * n >= 0 can hold (one pixel of slack on each side).
        private static void ClipSpan(float start, float step, ref int from, ref int to)
        {
            ClipSpan(start, Inverse(step), step, ref from, ref to);
        }

        private static float Inverse(float step) { return step > 1e-7f || step < -1e-7f ? -1f / step : 0f; }

        // The same with -1 / step worked out beforehand, for many rows of one shape.
        private static void ClipSpan(float start, float inverse, float step, ref int from, ref int to)
        {
            if (inverse == 0f)
            {
                if (start < 0f) to = -1;
                return;
            }
            float at = start * inverse;
            at = at < -8f ? -8f : (at > 1e6f ? 1e6f : at);
            int n = (int)(at + 8f) - 8;     // rounded down
            if (step > 0f) { if (n - 1 > from) from = n - 1; }
            else if (n + 2 < to) to = n + 2;
        }

        // One triangle of the mesh with everything needed to fill any of its rows on its own.
        private struct MeshTriangle
        {
            public float X0, Y0, U0, V0;
            public float W1X, W1Y, W2X, W2Y;        // how the two weights change per pixel
            public float U1, V1, U2, V2;            // relative to U0, V0
            public int MinX, MaxX, MinY, MaxY;
            public PremulTextureBuffer Tex;
            public bool Shadow;
        }

        protected void RasterizeTexturedTri(
            float x0, float y0, float u0, float v0,
            float x1, float y1, float u1, float v1,
            float x2, float y2, float u2, float v2,
            PremulTextureBuffer tex, int viewW, int viewH)
        {
            AddTriangle(x0, y0, u0, v0, x1, y1, u1, v1, x2, y2, u2, v2, tex, viewW, viewH, false);
        }

        private void RasterizeShadowTri(
            float x0, float y0, float u0, float v0,
            float x1, float y1, float u1, float v1,
            float x2, float y2, float u2, float v2,
            PremulTextureBuffer tex, int viewW, int viewH)
        {
            AddTriangle(x0, y0, u0, v0, x1, y1, u1, v1, x2, y2, u2, v2, tex, viewW, viewH, true);
        }

        private void AddTriangle(
            float x0, float y0, float u0, float v0,
            float x1, float y1, float u1, float v1,
            float x2, float y2, float u2, float v2,
            PremulTextureBuffer tex, int viewW, int viewH, bool shadow)
        {
            float denom = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
            if (Math.Abs(denom) < 0.05f) return;
            float invDenom = 1.0f / denom;

            MeshTriangle t = new MeshTriangle();
            t.MinX = Math.Max(0, (int)Math.Floor(Math.Min(x0, Math.Min(x1, x2))));
            t.MaxX = Math.Min(viewW - 1, (int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2))));
            t.MinY = Math.Max(0, (int)Math.Floor(Math.Min(y0, Math.Min(y1, y2))));
            t.MaxY = Math.Min(viewH - 1, (int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2))));
            if (t.MinX > t.MaxX || t.MinY > t.MaxY) return;
            MarkMeshUsed(t.MinX, t.MinY, t.MaxX, t.MaxY);

            t.X0 = x0; t.Y0 = y0; t.U0 = u0; t.V0 = v0;
            t.W1X = (y2 - y0) * invDenom;
            t.W1Y = (x0 - x2) * invDenom;
            t.W2X = (y0 - y1) * invDenom;
            t.W2Y = (x1 - x0) * invDenom;
            t.U1 = u1 - u0; t.V1 = v1 - v0; t.U2 = u2 - u0; t.V2 = v2 - v0;
            t.Tex = tex;
            t.Shadow = shadow;
            if (_triangleCount == _triangles.Length) Array.Resize(ref _triangles, _triangles.Length * 2);
            _triangles[_triangleCount++] = t;
        }

        // Fills some rows of the mesh. Every core gets its own rows and goes through all triangles in order, so the
        // picture is the same as when they are drawn one after another.
        private void FillTriangleRows(int first, int last, int from, int to)
        {
            for (int i = first; i < last; i++)
            {
                int y0 = Math.Max(from, _triangles[i].MinY), y1 = Math.Min(to - 1, _triangles[i].MaxY);
                if (y0 > y1) continue;
                if (_triangles[i].Shadow) FillShadowRows(ref _triangles[i], y0, y1);
                else FillTexturedRows(ref _triangles[i], y0, y1);
            }
        }

        private unsafe void FillTexturedRows(ref MeshTriangle t, int y0, int y1)
        {
            float dudx = t.W1X * t.U1 + t.W2X * t.U2;
            float dvdx = t.W1X * t.V1 + t.W2X * t.V2;
            int tw = t.Tex.Width;
            int th = t.Tex.Height;
            float w3x = -t.W1X - t.W2X, i1 = Inverse(t.W1X), i2 = Inverse(t.W2X), i3 = Inverse(w3x);

            fixed (int* tp = t.Tex.Pixels, mesh = _meshPixels)
            {
                for (int py = y0; py <= y1; py++)
                {
                    float cy = py + 0.5f - t.Y0;
                    float cx = (t.MinX + 0.5f) - t.X0;
                    float w1 = cx * t.W1X + cy * t.W1Y;
                    float w2 = cx * t.W2X + cy * t.W2Y;
                    float tu = t.U0 + w1 * t.U1 + w2 * t.U2;
                    float tv = t.V0 + w1 * t.V1 + w2 * t.V2;

                    // Skip straight to the part of the row that lies inside the triangle
                    int from = 0, to = t.MaxX - t.MinX;
                    ClipSpan(w1 + 0.0005f, i1, t.W1X, ref from, ref to);
                    ClipSpan(w2 + 0.0005f, i2, t.W2X, ref from, ref to);
                    ClipSpan(1.0005f - w1 - w2, i3, w3x, ref from, ref to);
                    if (from > to) continue;
                    w1 += from * t.W1X;
                    w2 += from * t.W2X;
                    tu += from * dudx;
                    tv += from * dvdx;

                    int* px = mesh + py * _meshW + t.MinX + from;
                    int* last = mesh + py * _meshW + t.MinX + to;
                    for (; px <= last; px++, w1 += t.W1X, w2 += t.W2X, tu += dudx, tv += dvdx)
                    {
                        if (1.0f - w1 - w2 < -0.0005f || w1 < -0.0005f || w2 < -0.0005f) continue;

                        // Bilinear 2x2 texel fetch in premultiplied ARGB space
                        int ix = (int)tu;
                        int iy = (int)tv;
                        if (ix < 0 || iy < 0 || ix >= tw - 1 || iy >= th - 1) continue;
                        int* texel = tp + iy * tw + ix;
                        uint c00 = (uint)texel[0];
                        uint c10 = (uint)texel[1];
                        uint c01 = (uint)texel[tw];
                        uint c11 = (uint)texel[tw + 1];
                        if ((c00 | c10 | c01 | c11) < 0x01000000u) continue;

                        // Just outside the edge tu and tv can be slightly negative
                        uint fx = (uint)Math.Max(0, (int)((tu - ix) * 256f));
                        uint fy = (uint)Math.Max(0, (int)((tv - iy) * 256f));
                        uint w00 = ((256 - fx) * (256 - fy)) >> 8;
                        uint w10 = (fx * (256 - fy)) >> 8;
                        uint w01 = ((256 - fx) * fy) >> 8;
                        uint w11 = (fx * fy) >> 8;

                        // Two channels at a time: alpha + green, red + blue
                        uint ag = ((c00 >> 8) & 0x00FF00FFu) * w00 + ((c10 >> 8) & 0x00FF00FFu) * w10
                                + ((c01 >> 8) & 0x00FF00FFu) * w01 + ((c11 >> 8) & 0x00FF00FFu) * w11;
                        uint sa = ag >> 24;
                        if (sa <= 1) continue;
                        uint rb = (c00 & 0x00FF00FFu) * w00 + (c10 & 0x00FF00FFu) * w10
                                + (c01 & 0x00FF00FFu) * w01 + (c11 & 0x00FF00FFu) * w11;
                        uint src = (ag & 0xFF00FF00u) | ((rb >> 8) & 0x00FF00FFu);

                        uint dst = (uint)*px;
                        if (sa >= 254 || dst == 0)
                        {
                            *px = (int)src;
                        }
                        else
                        {
                            uint inv = 255u - sa;
                            uint under = ((((dst >> 8) & 0x00FF00FFu) * inv + 0x007F007Fu) & 0xFF00FF00u)
                                       | ((((dst & 0x00FF00FFu) * inv + 0x007F007Fu) >> 8) & 0x00FF00FFu);
                            *px = (int)(src + under);
                        }
                    }
                }
            }
        }

        private unsafe void FillShadowRows(ref MeshTriangle t, int y0, int y1)
        {
            float dudx = t.W1X * t.U1 + t.W2X * t.U2;
            float dvdx = t.W1X * t.V1 + t.W2X * t.V2;
            int tw = t.Tex.Width;
            int th = t.Tex.Height;
            float w3x = -t.W1X - t.W2X, i1 = Inverse(t.W1X), i2 = Inverse(t.W2X), i3 = Inverse(w3x);

            fixed (int* tp = t.Tex.Pixels, mesh = _meshPixels)
            fixed (byte* stamp = _shadowStamp)
            {
                for (int py = y0; py <= y1; py++)
                {
                    float cy = py + 0.5f - t.Y0;
                    float cx = (t.MinX + 0.5f) - t.X0;
                    float w1 = cx * t.W1X + cy * t.W1Y;
                    float w2 = cx * t.W2X + cy * t.W2Y;
                    float tu = t.U0 + w1 * t.U1 + w2 * t.U2;
                    float tv = t.V0 + w1 * t.V1 + w2 * t.V2;

                    int from = 0, to = t.MaxX - t.MinX;
                    ClipSpan(w1, i1, t.W1X, ref from, ref to);
                    ClipSpan(w2, i2, t.W2X, ref from, ref to);
                    ClipSpan(1.0f - w1 - w2, i3, w3x, ref from, ref to);
                    if (from > to) continue;
                    w1 += from * t.W1X;
                    w2 += from * t.W2X;
                    tu += from * dudx;
                    tv += from * dvdx;

                    int at = py * _meshW + t.MinX + from, last = py * _meshW + t.MinX + to;
                    for (; at <= last; at++, w1 += t.W1X, w2 += t.W2X, tu += dudx, tv += dvdx)
                    {
                        if (1.0f - w1 - w2 < 0f || w1 < 0f || w2 < 0f || stamp[at] != 0) continue;
                        int ix = (int)tu;
                        int iy = (int)tv;
                        if (ix < 0 || iy < 0 || ix >= tw || iy >= th) continue;
                        uint texA = ((uint)tp[iy * tw + ix]) >> 24;
                        if (texA <= 32) continue;
                        stamp[at] = 1;
                        uint sa = (texA * 52u) >> 8; // ~20% soft ambient shadow
                        mesh[at] = (int)((sa << 24) | (3u << 16) | (2u << 8) | 5u);
                    }
                }
            }
        }

        private static float CatmullRom(float p0, float p1, float p2, float p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) +
                           (-p0 + p2) * t +
                           (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                           (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        // Call before drawing with g: everything added to the surface so far has to be there first.
        protected void BeforeInk(Graphics g)
        {
            Target.Finish(g);
        }

        private void LayFlames()
        {
            DrawLights();
            if (_flames.Count == 0) return;
            Rectangle fire = _vfxUsed;
            LayeredCanvas target = Target;
            if (!fire.IsEmpty) target.Add(fire.Top, fire.Bottom, delegate(int from, int to)
            {
                FillAllFlameRows(from, to);
                target.BlendRows(_vfxPixels, fire, from, to, true);
            });
            _vfxUsed = Rectangle.Empty;
        }

        // The layer is empty between two uses, so one block of memory does for windows of any size.
        private void EnsureVfxLayerSize(int w, int h)
        {
            if (_vfxPixels != null && _vfxPixels.Length >= w * h)
            {
                _vfxW = w;
                _vfxH = h;
                return;
            }
            _vfxW = w;
            _vfxH = h;
            _vfxPixels = new int[w * h];
            _vfxUsed = Rectangle.Empty;
        }

        private static int GetPrimaryBreathSpriteIdx(int bCode, int variant)
        {
            switch (bCode)
            {
                case 0: return 2;
                case 1: return (variant % 2 == 0) ? 0 : 1;
                case 2: return 3;
                case 3: return 5;
                case 4: return 6;
                default: return 7;
            }
        }

        private static Color BreathColour(int code)
        {
            switch (code)
            {
                case 2: return Color.FromArgb(80, 205, 255);
                case 3: return Color.FromArgb(40, 240, 170);
                case 4: return Color.FromArgb(170, 90, 255);
                case 5: return Color.FromArgb(255, 196, 96);
                default: return Color.FromArgb(255, 122, 28);
            }
        }

        // Breath, lightning, sparks, rings, motes and sleep letters, on top of everything else.
        protected void RenderHdrVolumetricBreathAndParticles(Graphics g, int winX, int winY, int clipW, int clipH, int activeBreathCode, float scale)
        {
            float vfxScale = Math.Max(0.62f, scale);
            bool breathing = _muzzleFlashHeat > 0.08f && SleepBlend < 0.3f;
            float mx = 0f, my = 0f;
            Color? volt = LightningOf(activeBreathCode);
            Color breath = volt ?? BreathColour(activeBreathCode);
            if (breathing)
            {
                GetOpenJawsMouthWorldPos(scale, out mx, out my);
                mx -= winX;
                my -= winY;

                // The heart of the jet stays locked to the jaws, however fast the head moves.
                float cosA = (float)Math.Cos(_lastBreathAimRad), sinA = (float)Math.Sin(_lastBreathAimRad);
                float coreLen = Math.Min(_lastBreathReach * 0.92f, 195f * vfxScale);
                _lights.Add(LightBatch.Disc, mx + cosA * coreLen * 0.45f, my + sinA * coreLen * 0.45f, coreLen * 1.7f, 120f * vfxScale, _lastBreathAimRad, breath, 0.55f * _muzzleFlashHeat);
                if (volt.HasValue) AddLightningBreath(mx, my, breath, vfxScale, Volt.StyleOf(activeBreathCode));
                int tongues = volt.HasValue ? 0 : 8;
                for (int k = 0; k < tongues; k++)
                {
                    double run = _animTime * 4.6 + (double)k / tongues;
                    float scroll = (float)(run - Math.Floor(run));
                    float dist = 12f * vfxScale + scroll * coreLen;
                    float side = (float)Math.Sin(_animTime * 17.0 + k * 2.1) * 6f * scroll * vfxScale;
                    float height = (24f + scroll * 46f) * vfxScale;
                    float power = 256f * (float)Math.Sin(Math.Pow(scroll, 0.62) * Math.PI) * _muzzleFlashHeat;
                    AddFlame(GetPrimaryBreathSpriteIdx(activeBreathCode, k), (int)(scroll * FlameBook.Frames * 1.3f) + k * 3,
                        mx + cosA * dist - sinA * side, my + sinA * dist + cosA * side, height * (1.9f + scroll * 0.35f), height,
                        _lastBreathAimRad + side * 0.012f, (int)power, clipW, clipH);
                }
            }

            for (int i = 0; i < Particles.Count; i++)
            {
                Particle3D p = Particles[i];
                if (p.VfxSpriteIdx < 0 || p.VfxSpriteIdx >= FlameBook.Kinds) continue;
                float t = Math.Max(0f, Math.Min(1f, p.Life / p.MaxLife));
                float fade = t > 0.84f ? (1f - t) / 0.16f * 0.65f + 0.35f : (float)Math.Pow(t / 0.84f, 0.78);
                // Each tongue plays its own loop while it burns out; crystals tumble as they spin.
                int frame = p.IsIceShard ? (int)(p.AngleRad * 2.4f + 100f) : (int)((1f - t) * 13f) + (int)(p.SpinRadPerSec * 9f + 40f);
                AddFlame(p.VfxSpriteIdx, frame, p.X - winX, p.Y - winY, p.Size * p.Stretch, p.Size, p.AngleRad, (int)(fade * (p.IsIceShard ? 256f : 240f)), clipW, clipH);
            }

            LayFlames();

            if (breathing)
            {
                float flicker = 1f + 0.12f * (float)Math.Sin(_animTime * 40.0), r = 58f * vfxScale * _muzzleFlashHeat * flicker;
                _lights.Add(LightBatch.Disc, mx, my, r * 1.7f, r * 1.7f, 0f, breath, _muzzleFlashHeat);
                _lights.Add(LightBatch.Star, mx, my, r * 2.4f, r * 1.1f, _lastBreathAimRad, Mix(breath, Color.White, 0.6f), _muzzleFlashHeat);
            }

            bool letters = false;
            for (int i = 0; i < Particles.Count; i++)
            {
                Particle3D p = Particles[i];
                if (p.VfxSpriteIdx >= 0) continue;
                if (p.IsSleepZ) { letters = true; continue; }
                float px = p.X - winX, py = p.Y - winY, t = Math.Max(0f, Math.Min(1f, p.Life / p.MaxLife));

                if (p.IsLightningBolt && p.BoltPoints != null)
                {
                    AddParticleBolt(p.BoltPoints, winX, winY, 2.1f * p.Size, p, t);
                    if (p.BoltBranch != null) AddParticleBolt(p.BoltBranch, winX, winY, 1.2f * p.Size, p, t * 0.9f);
                    continue;
                }
                if (px < -90f || py < -90f || px > clipW + 90f || py > clipH + 90f) continue;
                if (p.IsShockwave)
                {
                    float size = p.Size * 2f / 0.84f;
                    _lights.Add(LightBatch.Ring, px, py, size, size, 0f, p.MainColor, t * 1.1f);
                    _lights.Add(LightBatch.Disc, px, py, size * 0.9f, size * 0.9f, 0f, p.MainColor, t * t * 0.35f);
                }
                else if (p.IsEmberSpark)
                {
                    PointF[] path = new PointF[] { new PointF(px, py), new PointF(px - p.VX * 0.030f, py - p.VY * 0.030f) };
                    _lights.Beam(path, new float[] { p.Size * 0.42f * (0.4f + 0.6f * t), 0.15f }, p.SubColor, p.MainColor, t);
                }
                else
                {
                    // Motes twinkle: every one at its own pace.
                    float size = p.Size * (0.5f + 0.5f * t), blink = 0.72f + 0.28f * (float)Math.Sin(_animTime * 11.0 + p.Size * 40f);
                    _lights.Add(LightBatch.Disc, px, py, size * 5f, size * 5f, 0f, p.MainColor, t * 0.85f);
                    _lights.Add(LightBatch.Star, px, py, size * 6.2f, size * 6.2f, p.Size, Mix(p.MainColor, Color.White, 0.55f), t * blink);
                }
            }
            DrawLights();
            if (!letters) return;

            BeforeInk(g);
            for (int i = 0; i < Particles.Count; i++)
            {
                Particle3D p = Particles[i];
                if (!p.IsSleepZ) continue;
                int za = (int)(220 * Math.Sin(Math.Max(0f, Math.Min(1f, p.Life / p.MaxLife)) * Math.PI));
                if (za <= 5) continue;
                using (Font fz = new Font("Segoe UI", Math.Max(7f, p.Size), FontStyle.Bold | FontStyle.Italic))
                using (SolidBrush bz = new SolidBrush(Color.FromArgb(za, p.MainColor)))
                    g.DrawString(p.TextGlyph, fz, bz, p.X - winX, p.Y - winY);
            }
        }

        private void AddParticleBolt(PointF[] points, int winX, int winY, float width, Particle3D p, float power)
        {
            PointF[] path = new PointF[points.Length];
            float[] thick = new float[points.Length];
            for (int k = 0; k < path.Length; k++)
            {
                path[k] = new PointF(points[k].X - winX, points[k].Y - winY);
                thick[k] = width * (1f - 0.7f * k / (path.Length - 1f));
            }
            _lights.Beam(path, thick, Mix(p.SubColor, Color.White, 0.6f), p.MainColor, Math.Min(1f, power * 1.4f));
        }

        // One glowing flame tongue, turned around its center.
        private sealed class FlameSprite
        {
            public PremulTextureBuffer Tex;
            public float Cx, Cy, Dudx, Dudy, Dvdx, Dvdy;
            public uint Intensity;
            public int MinX, MaxX, MinY, MaxY;
        }

        private void BlitAdditiveRotatedSprite(
            PremulTextureBuffer tex, float cx, float cy, float drawW, float drawH,
            float angleRad, int intensity256, int clipW, int clipH)
        {
            if (drawW < 4f || drawH < 4f) return;
            float cos = (float)Math.Cos(angleRad);
            float sin = (float)Math.Sin(angleRad);

            float halfW = drawW * 0.5f;
            float halfH = drawH * 0.5f;
            float extX = Math.Abs(cos) * halfW + Math.Abs(sin) * halfH;
            float extY = Math.Abs(sin) * halfW + Math.Abs(cos) * halfH;

            FlameSprite f = new FlameSprite();
            f.MinX = Math.Max(0, (int)Math.Floor(cx - extX));
            f.MaxX = Math.Min(clipW - 1, (int)Math.Ceiling(cx + extX));
            f.MinY = Math.Max(0, (int)Math.Floor(cy - extY));
            f.MaxY = Math.Min(clipH - 1, (int)Math.Ceiling(cy + extY));
            if (f.MinX > f.MaxX || f.MinY > f.MaxY) return;

            float invW = (tex.Width - 1.001f) / drawW;
            float invH = (tex.Height - 1.001f) / drawH;
            f.Tex = tex;
            f.Cx = cx;
            f.Cy = cy;
            f.Dudx = cos * invW;
            f.Dudy = sin * invW;
            f.Dvdx = -sin * invH;
            f.Dvdy = cos * invH;
            f.Intensity = (uint)intensity256;
            _flames.Add(f);
            Rectangle rc = Rectangle.FromLTRB(f.MinX, f.MinY, f.MaxX + 1, f.MaxY + 1);
            _vfxUsed = _vfxUsed.IsEmpty ? rc : Rectangle.Union(_vfxUsed, rc);
        }

        private void FillAllFlameRows(int from, int to)
        {
            for (int i = 0; i < _flames.Count; i++) FillFlameRows(_flames[i], from, to);
        }

        private unsafe void FillFlameRows(FlameSprite f, int fromRow, int toRow)
        {
            int tw = f.Tex.Width;
            int th = f.Tex.Height;
            float midU = (tw - 1.001f) * 0.5f;
            float midV = (th - 1.001f) * 0.5f;
            uint power = f.Intensity;
            int lastRow = Math.Min(toRow - 1, f.MaxY);

            // Pixels on screen per pixel of the picture: how far a gap in it reaches.
            float stride = 1f / (Math.Max(Math.Abs(f.Dudx), Math.Abs(f.Dvdx)) + 1e-4f);
            fixed (int* tp = f.Tex.Pixels, layer = _vfxPixels)
            fixed (byte* gaps = f.Tex.Gaps)
            {
                for (int py = Math.Max(fromRow, f.MinY); py <= lastRow; py++)
                {
                    float dy = (py + 0.5f) - f.Cy;
                    float dx0 = (f.MinX + 0.5f) - f.Cx;
                    float tu = midU + dx0 * f.Dudx + dy * f.Dudy;
                    float tv = midV + dx0 * f.Dvdx + dy * f.Dvdy;

                    int from = 0, to = f.MaxX - f.MinX;
                    ClipSpan(tu, f.Dudx, ref from, ref to);
                    ClipSpan(tw - 1 - tu, -f.Dudx, ref from, ref to);
                    ClipSpan(tv, f.Dvdx, ref from, ref to);
                    ClipSpan(th - 1 - tv, -f.Dvdx, ref from, ref to);
                    if (from > to) continue;
                    tu += from * f.Dudx;
                    tv += from * f.Dvdx;

                    int* px = layer + py * _vfxW + f.MinX + from;
                    int* last = layer + py * _vfxW + f.MinX + to;
                    for (; px <= last; px++, tu += f.Dudx, tv += f.Dvdx)
                    {
                        int ix = (int)tu;
                        int iy = (int)tv;
                        if (ix < 0 || iy < 0 || ix >= tw - 1 || iy >= th - 1) continue;
                        int gap = gaps[iy * tw + ix];
                        if (gap > 3)
                        {
                            int jump = (int)((gap - 3) * stride);
                            px += jump;
                            tu += jump * f.Dudx;
                            tv += jump * f.Dvdx;
                            continue;
                        }
                        int* texel = tp + iy * tw + ix;
                        uint c00 = (uint)texel[0];
                        uint c10 = (uint)texel[1];
                        uint c01 = (uint)texel[tw];
                        uint c11 = (uint)texel[tw + 1];
                        if ((c00 | c10 | c01 | c11) < 0x02000000u) continue;

                        // Just outside the edge tu and tv can be slightly negative
                        uint fx = (uint)Math.Max(0, (int)((tu - ix) * 256f));
                        uint fy = (uint)Math.Max(0, (int)((tv - iy) * 256f));
                        uint w00 = ((256 - fx) * (256 - fy)) >> 8;
                        uint w10 = (fx * (256 - fy)) >> 8;
                        uint w01 = ((256 - fx) * fy) >> 8;
                        uint w11 = (fx * fy) >> 8;

                        uint ag = ((c00 >> 8) & 0x00FF00FFu) * w00 + ((c10 >> 8) & 0x00FF00FFu) * w10
                                + ((c01 >> 8) & 0x00FF00FFu) * w01 + ((c11 >> 8) & 0x00FF00FFu) * w11;
                        uint sa = ((ag >> 24) * power) >> 8;
                        if (sa <= 2) continue;
                        uint rb = (c00 & 0x00FF00FFu) * w00 + (c10 & 0x00FF00FFu) * w10
                                + (c01 & 0x00FF00FFu) * w01 + (c11 & 0x00FF00FFu) * w11;
                        rb = (rb >> 8 & 0x00FF00FFu) * power >> 8 & 0x00FF00FFu;
                        uint sg = (((ag >> 8) & 0xFFu) * power) >> 8;

                        // Between covering and adding: overlaps grow hotter, yet every tongue keeps its own shape and colour.
                        uint dst = (uint)*px;
                        if (sa > 255u) sa = 255u;
                        uint na = sa, ng = sg;
                        if (dst != 0u)
                        {
                            uint da = dst >> 24, keep = 256u - (sa * 205u >> 8);
                            rb += (dst & 0x00FF00FFu) * keep >> 8 & 0x00FF00FFu;
                            ng += ((dst >> 8) & 0xFFu) * keep >> 8;
                            na = da + (((255u - da) * sa + 127u) >> 8);
                            // Red and blue stop at 255.
                            uint full = rb & 0x01000100u;
                            rb = (rb | full - (full >> 8)) & 0x00FF00FFu;
                        }
                        if (ng > 255u) ng = 255u;
                        uint nr = rb >> 16, nb = rb & 255u;
                        if (nr > na) na = nr;
                        if (ng > na) na = ng;
                        if (nb > na) na = nb;
                        *px = (int)((na << 24) | (nr << 16) | (ng << 8) | nb);
                    }
                }
            }
        }

        public static Color ColorFromHsv(float hue, float sat, float val)
        {
            int hi = Convert.ToInt32(Math.Floor(hue / 60f)) % 6;
            if (hi < 0) hi += 6;
            double f = hue / 60.0 - Math.Floor(hue / 60.0);
            val = val * 255f;
            int v = Math.Max(0, Math.Min(255, Convert.ToInt32(val)));
            int p = Math.Max(0, Math.Min(255, Convert.ToInt32(val * (1 - sat))));
            int q = Math.Max(0, Math.Min(255, Convert.ToInt32(val * (1 - f * sat))));
            int t = Math.Max(0, Math.Min(255, Convert.ToInt32(val * (1 - (1 - f) * sat))));
            switch (hi)
            {
                case 0: return Color.FromArgb(255, v, t, p);
                case 1: return Color.FromArgb(255, q, v, p);
                case 2: return Color.FromArgb(255, p, v, t);
                case 3: return Color.FromArgb(255, p, q, v);
                case 4: return Color.FromArgb(255, t, p, v);
                default: return Color.FromArgb(255, v, p, q);
            }
        }
    }

    // =========================================================================
    // REMOTE FRIEND'S 3D DRAGON CLICK-THROUGH OVERLAY WINDOW (+ HP BAR!)
    // =========================================================================
    internal sealed class RemoteDragonOverlayForm : Form
    {
        private readonly DragonAssetBundle _assets;
        private Dragon3DRenderer _renderer;     // dragon or phoenix, whichever the friend is flying
        private LayeredCanvas _canvas;
        private int _canvasSize = 860;

        private PortalEntrance _portal;
        private bool _portalPending = true;     // a friend who just appeared arrives through a vortex
        private float _portalWait;
        private PointF _portalHead;
        private float _bodySide = 1f;           // which side of the head the body is on: glides over when it turns

        public RemoteDragonOverlayForm(DragonAssetBundle assets, RemoteDragonPeer initialPeer)
        {
            _assets = assets;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            // On top through its style: with the TopMost property every friend who comes would take the keys away from PK.

            Rectangle scr = DisplayMonitorHelper.BattleBounds;
            float sx = scr.Left + (initialPeer != null ? initialPeer.SmoothNormX : 0.5f) * scr.Width;
            float sy = scr.Top + (initialPeer != null ? initialPeer.SmoothNormY : 0.5f) * scr.Height;
            SelectRenderer(initialPeer != null ? initialPeer.Kind : MascotKind.Dragon, initialPeer != null ? initialPeer.FormStar : 1, sx, sy);
            EnsureCanvas(initialPeer != null ? initialPeer.DragonScale : 0.8f);
        }

        private void SelectRenderer(MascotKind kind, int star, float x, float y)
        {
            bool isNew = _renderer == null || _renderer.Kind != kind;
            if (isNew)
            {
                if (_renderer != null) _renderer.Dispose();
                _renderer = MascotCatalog.CreateRenderer(kind, _assets);
                _renderer.MayRefine = true;
                _renderer.FreeAim = true;       // the friend's own computer has already decided how far down it may aim
            }
            _renderer.FormStar = Math.Max(1, star);
            if (isNew) _renderer.ResetPose(x, y);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        // Frame-rate independent smoothing factor: the same glide at 60, 144 or 240 FPS.
        private static float Ease(float rate, float dt)
        {
            return 1f - (float)Math.Exp(-rate * dt);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                            | NativeMethods.WS_EX_TRANSPARENT
                            | NativeMethods.WS_EX_TOPMOST
                            | NativeMethods.WS_EX_TOOLWINDOW
                            | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        private void EnsureCanvas(float scale)
        {
            int desired = _renderer.GetCanvasSize(scale);
            if (_portal != null) desired = Math.Max(desired, _portal.CanvasSize);
            if (_canvas == null || Math.Abs(_canvasSize - desired) >= 64)
            {
                if (_canvas != null) _canvas.Dispose();
                _canvasSize = desired;
                _canvas = new LayeredCanvas(_canvasSize, _canvasSize);
                Size = new Size(_canvasSize, _canvasSize);
            }
        }

        // fight: the skills of the room battle, if they are there already.
        public void StepAndRenderPeer(float dt, RemoteDragonPeer peer, bool pvpEnabled, PkRoomFight fight)
        {
            if (peer == null) return;
            float scale = Math.Max(0.30f, Math.Min(2.0f, peer.DragonScale));
            Rectangle scr = DisplayMonitorHelper.BattleBounds;
            float hx = scr.Left + peer.SmoothNormX * scr.Width;
            float hy = scr.Top + peer.SmoothNormY * scr.Height;
            float vx = peer.VelNormX * scr.Width;
            float vy = peer.VelNormY * scr.Height;
            float speed = (float)Math.Sqrt(vx * vx + vy * vy);

            int peerDStar = peer.DragonStar > 0 ? peer.DragonStar : DragonCatalog.StarForLevel(peer.Level);
            SelectRenderer(peer.Kind, peer.FormStar, hx, hy);
            EnsureCanvas(scale);
            RealmInfo realm = peer.Look;
            int jointCount = realm.SpineCount;

            _renderer.FacingSign = (peer.FacingSign >= 0f) ? 1f : -1f;

            if (_portalPending)
            {
                // Wait briefly for the friend's first position, so the vortex opens in the right place.
                _portalWait += dt;
                if (!peer.PoseInitialized && _portalWait < 2f) return;
                _portalPending = false;
                float face = _renderer.FacingSign;
                float travel = PortalEntrance.TravelFor(scale, jointCount, peer.Kind);
                float px = Math.Max(scr.Left + 110f, Math.Min(scr.Right - 110f, hx - face * travel));
                _portal = new PortalEntrance(px, hy, face, scale, travel, realm);
                EnsureCanvas(scale);        // the vortex needs a bigger window
                _portalHead = _portal.Head(new PointF(hx, hy));
                PortalEntrance.LayBodyBehind(_renderer, _portalHead.X, _portalHead.Y, face);
            }
            if (_portal != null)
            {
                _portal.Step(dt);
                if (_portal.Done) { _portal.Dispose(); _portal = null; EnsureCanvas(scale); }
                else
                {
                    PointF head = _portal.Head(new PointF(hx, hy));
                    speed = Math.Min(600f, Math.Abs(head.X - _portalHead.X) / Math.Max(0.001f, dt));
                    _portalHead = head;
                    hx = head.X;
                    hy = head.Y;
                    _renderer.FacingSign = _portal.Facing;
                }
            }

            float targetSleep = peer.IsSleeping ? 1f : 0f;
            _renderer.PerchBlend += (targetSleep - _renderer.PerchBlend) * Ease(4f, dt);
            _renderer.SleepBlend += (targetSleep - _renderer.SleepBlend) * Ease(4f, dt);

            float headAng = _portal == null ? peer.HeadAngDeg : (_portal.Facing > 0f ? 0f : 180f);
            PkFighter fighter = fight != null ? fight.Find(peer.Uid) : null;
            _renderer.FollowFighter(fighter);
            _renderer.StepKinematics(dt, hx, hy, headAng, scale, jointCount, speed, peer.VisualLoadout.WhiskerCode, new PointF(hx, hy), realm);

            if (peer.NirvanaBurstVisualTimer > 0.90f)
            {
                peer.NirvanaBurstVisualTimer = 0.89f; // Trigger 1-shot 40-flame radial Nirvana explosion on peer's Phoenix!
                PhoenixRenderer pr = _renderer as PhoenixRenderer;
                if (pr != null) pr.PlayEvolution(scale);
            }

            if (_portal == null && peer.IsBreathingFire && peer.RespawnTimer <= 0f && peer.CurrentHp > 0)
            {
                PointF aimScreen = new PointF(scr.Left + peer.AimNormX * scr.Width, scr.Top + peer.AimNormY * scr.Height);
                _renderer.StreamContinuous3DBreath(dt, peer.VisualLoadout.BreathCode, scale, vx, vy, aimScreen);
            }

            _bodySide += (_renderer.FacingSign - _bodySide) * Ease(9f, dt);
            if (fighter != null)
            {
                if (fighter.Beam != null && fighter.Beam.Pouring)
                    _renderer.StreamContinuous3DBreath(dt, peer.VisualLoadout.BreathCode, scale, vx, vy, fight.ToScreen(fighter.AimX, fighter.AimY));
                fight.Locate(fighter, _renderer, hx, hy, _bodySide, scale, peer.IsSleeping);
            }

            float minX = _renderer.Jx[0], maxX = _renderer.Jx[0], minY = _renderer.Jy[0], maxY = _renderer.Jy[0];
            for (int i = 1; i < jointCount; i++)
            {
                if (_renderer.Jx[i] < minX) minX = _renderer.Jx[i];
                if (_renderer.Jx[i] > maxX) maxX = _renderer.Jx[i];
                if (_renderer.Jy[i] < minY) minY = _renderer.Jy[i];
                if (_renderer.Jy[i] > maxY) maxY = _renderer.Jy[i];
            }
            for (int i = 0; i < _renderer.Particles.Count; i++)
            {
                Particle3D pt = _renderer.Particles[i];
                if (!pt.IsBreath) continue;
                if (pt.X < minX) minX = pt.X;
                if (pt.X > maxX) maxX = pt.X;
                if (pt.Y < minY) minY = pt.Y;
                if (pt.Y > maxY) maxY = pt.Y;
            }
            int winX = (int)Math.Round((minX + maxX) * 0.5f - _canvasSize * 0.5f);
            int winY = (int)Math.Round((minY + maxY) * 0.5f - _canvasSize * 0.5f);
            if (_portal != null)
            {
                winX = (int)Math.Round((_portal.X + hx) * 0.5f - _canvasSize * 0.5f);
                winY = (int)Math.Round(_portal.Y - _canvasSize * 0.5f);
            }

            using (Graphics g = _canvas.BeginFrame())
            {
                if (fighter != null) fight.DrawAura(fighter, g, _canvas, winX, winY, true);
                _renderer.Target = _canvas;
                _renderer.RenderDragon(g, winX, winY, _canvasSize, _canvasSize, realm, peer.VisualLoadout, scale, jointCount, speed, peer.IsSleeping, peer.IsBreathingFire ? 1.0f : 0.2f);
                if (fighter != null) fight.DrawAura(fighter, g, _canvas, winX, winY, false);
                if (_portal != null) _portal.Compose(_canvas, g, winX, winY);

                if (_portal == null || _portal.ShowHud) DragonOverheadHudRenderer.DrawDragonOverheadHud(
                    g,
                    hx - winX, hy - winY, scale,
                    peer.Nickname, peer.Level, peer.Stats.CombatPower,
                    false, pvpEnabled,
                    peer.CurrentHp, peer.MaxHp, peer.RespawnTimer, peer.HitFlashTimer, peer.InvulnTimer,
                    peer.SpeechBubbleText, peer.SpeechBubbleTimer,
                    peer.PhoenixStar, peer.NirvanaReady, 0f,
                    peerDStar, _renderer.HeadRoom, fighter != null ? fighter.Shield : 0f);
            }

            byte alpha = (peer.RespawnTimer > 0.05f || peer.CurrentHp <= 0) ? (byte)95 : (byte)250;
            if (fighter != null) alpha = (byte)(alpha * fighter.Shown);
            _canvas.Push(Handle, winX, winY, alpha);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _renderer.Dispose();
                if (_portal != null) _portal.Dispose();
                if (_canvas != null) _canvas.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // DESKTOP CLICK-THROUGH 3D DRAGON OVERLAY WINDOW
    // =========================================================================
    internal sealed class Dragon3DOverlayForm : Form
    {
        private readonly DragonStateData _state;
        private readonly CloudNestForm _nestForm;
        private readonly DragonRoomManager _room;
        private readonly Dragon3DRenderer _dragonRenderer;
        private readonly PhoenixRenderer _phoenixRenderer;
        private readonly GoatRenderer _goatRenderer;
        private readonly PikachuRenderer _pikachuRenderer;
        private readonly WukongRenderer _wukongRenderer;
        private readonly RavenRenderer _ravenRenderer;
        private readonly DemonRenderer _demonRenderer;
        private Dragon3DRenderer _renderer;     // the one of the active mascot

        private LayeredCanvas _canvas;
        private int _canvasSize = 860;

        private float _headX, _headY, _headAng;
        private float _headFacing = 1f;     // the side _headAng was last given for
        private float _velX, _velY;
        private double _animTime = 0.0;

        private Point _lastActiveCursor;
        private double _mouseIdleSeconds = 0.0;
        private bool _isPerchedOnNest = false;
        private bool _wasHome;              // walked or slept on the nest in the last step, with its head there
        private float _homeX, _homeY, _homeSize = 1f;
        private float _offScreenVisibility = 1.0f;
        private PointF _offScreenExitTarget;
        private bool _hasOffScreenTarget = false;

        // Middle-Mouse-Wheel Hold & Drag Flamethrower state!
        private bool _prevMiddleDown = false;
        private Point _middleDownStart;
        private float _middleHoldSeconds = 0.0f;
        private bool _manualFlameDragging = false;

        private int _lastLevel = 1;             // of the mascot on the desktop
        private int _lastStar = 1;              // of the mascot on the desktop
        private float _comboHeat = 0.0f;
        private float _bannerTimer = 0.0f;
        private string _bannerText = "";
        private readonly Random _rng = new Random();

        private PortalEntrance _portal;         // arriving in a PK room through a vortex
        private int _seenRoomEntry;
        private float _bodySide = 1f;           // which side of the head the body is on: glides over when it turns
        private float _shownScale;              // glides to another size as well, after leaving a room for example; 0 = take the right one at once

        public PkRoomFight Fight;               // the skills of the room battle; null when there is nobody to use them with

        public bool IsAwakeAtNest { get { return _renderer.IsHome && !_renderer.HomeAsleep; } }

        public bool IsSleepingAtNest
        {
            get { return _isPerchedOnNest && _renderer.SleepBlend > 0.45f && !_state.NestHidden; }
        }

        public Dragon3DOverlayForm(DragonStateData state, CloudNestForm nestForm, DragonAssetBundle assets, DragonRoomManager room)
        {
            _state = state;
            _nestForm = nestForm;
            _room = room;
            _dragonRenderer = new Dragon3DRenderer(assets) { Ground = nestForm.Cloud, MayRefine = true };
            _phoenixRenderer = new PhoenixRenderer(assets);
            _goatRenderer = new GoatRenderer(assets);
            _pikachuRenderer = new PikachuRenderer(assets);
            _wukongRenderer = new WukongRenderer(assets);
            _ravenRenderer = new RavenRenderer(assets);
            _demonRenderer = new DemonRenderer(assets);
            SelectActiveRenderer();

            if (_room != null)
            {
                _room.LocalNirvanaTriggered += delegate
                {
                    float sc = _state.GetActiveScale();
                    _phoenixRenderer.PlayEvolution(sc);
                    AddShockwave(Color.FromArgb(255, 220, 75), 1.05f, 22f);
                    _bannerText = "Niết Bàn: hồi sinh!";
                    _bannerTimer = 3.2f;
                };
            }

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;

            EnsureCanvasForScale();

            NativeMethods.POINT cur;
            NativeMethods.GetCursorPos(out cur);
            _lastActiveCursor = new Point(cur.X, cur.Y);

            PointF perch = _nestForm.GetPerchScreenPoint();
            _headX = _state.FollowMouseMode ? (cur.X - 75f) : perch.X;
            _headY = _state.FollowMouseMode ? (cur.Y - 35f) : perch.Y;
            _renderer.ResetPose(_headX, _headY);
        }

        private void SelectActiveRenderer()
        {
            _lastLevel = _state.GetMascotLevel(_state.ActiveMascot);
            _lastStar = _state.GetMascotStar(_state.ActiveMascot);
            _renderer = _state.ActiveMascot == MascotKind.Goat ? _goatRenderer
                : _state.ActiveMascot == MascotKind.Pikachu ? _pikachuRenderer
                : _state.ActiveMascot == MascotKind.Wukong ? _wukongRenderer
                : _state.ActiveMascot == MascotKind.Raven ? _ravenRenderer
                : _state.ActiveMascot == MascotKind.Demon ? _demonRenderer
                : _state.ActiveMascot == MascotKind.Phoenix ? _phoenixRenderer : _dragonRenderer;
            _renderer.FormStar = _state.GetFormStar(_state.ActiveMascot);
        }

        // Swaps one mascot for another in place, at the spot where the previous one was flying.
        public void OnMascotChanged()
        {
            EndPortal();
            float facing = _renderer.FacingSign;
            _renderer.Particles.Clear();
            SelectActiveRenderer();
            _renderer.Particles.Clear();
            _renderer.FacingSign = facing;
            _renderer.PerchBlend = 0f;
            _renderer.SleepBlend = 0f;
            _renderer.ResetPose(_headX, _headY);
            _shownScale = 0f;
            _isPerchedOnNest = false;
            _hasOffScreenTarget = false;
            _bannerTimer = 0f;
            AddShockwave(_state.GetActiveLook().GlowColor, 0.7f, 16f);
        }

        private void AddShockwave(Color col, float life, float size)
        {
            Particle3D ring = new Particle3D();
            ring.X = _headX;
            ring.Y = _headY;
            ring.MaxLife = life;
            ring.Life = life;
            ring.Size = size;
            ring.IsShockwave = true;
            ring.MainColor = col;
            _renderer.Particles.Add(ring);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        // Frame-rate independent smoothing factor: the same glide at 60, 144 or 240 FPS.
        private static float Ease(float rate, float dt)
        {
            return 1f - (float)Math.Exp(-rate * dt);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                            | NativeMethods.WS_EX_TRANSPARENT
                            | NativeMethods.WS_EX_TOPMOST
                            | NativeMethods.WS_EX_TOOLWINDOW
                            | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        public Point MascotPosition { get { return new Point((int)_headX, (int)_headY); } }

        // Asleep on the nest or away: only slow breathing moves.
        public bool IsCalm
        {
            get { if (_portal != null) return false; return _offScreenVisibility <= 0.01f || (IsSleepingAtNest && _renderer.SleepBlend > 0.95f && _renderer.PerchBlend > 0.95f && _bannerTimer <= 0f); }
        }

        private void EnsureCanvasForScale()
        {
            int desired = _renderer.GetCanvasSize(Math.Max(_state.GetActiveScale(), _shownScale));
            if (_portal != null) desired = Math.Max(desired, _portal.CanvasSize);
            // Small changes keep the old window; it would flicker while the size slider moves.
            if (_canvas == null || Math.Abs(_canvasSize - desired) >= 64)
            {
                if (_canvas != null) _canvas.Dispose();
                _canvasSize = desired;
                _canvas = new LayeredCanvas(_canvasSize, _canvasSize);
                Size = new Size(_canvasSize, _canvasSize);
            }
        }

        public void OnUserInputEnergy(bool isClick, Point cursorPos)
        {
            if (isClick) _mouseIdleSeconds = 0.0;
            _comboHeat = Math.Min(1.0f, _comboHeat + 0.15f);

            if (_offScreenVisibility > 0.15f && _renderer.Particles.Count < 120)
            {
                RealmInfo realm = _state.GetActiveLook();
                Particle3D p = new Particle3D();
                if (_isPerchedOnNest && !_state.NestHidden)
                {
                    PointF perch = _nestForm.GetPerchScreenPoint();
                    p.X = perch.X + ((float)_rng.NextDouble() - 0.5f) * 80f * _state.NestScale;
                    p.Y = perch.Y + 28f * _state.NestScale;
                    p.VX = (_headX - p.X) * 1.6f;
                    p.VY = -45f - (float)_rng.NextDouble() * 35f;
                }
                else
                {
                    p.X = _headX + ((float)_rng.NextDouble() - 0.5f) * 46f;
                    p.Y = _headY + ((float)_rng.NextDouble() - 0.5f) * 46f;
                    p.VX = ((float)_rng.NextDouble() - 0.5f) * 55f;
                    p.VY = -30f - (float)_rng.NextDouble() * 40f;
                }
                p.MaxLife = 0.62f;
                p.Life = p.MaxLife;
                p.Size = 4.2f + (float)_rng.NextDouble() * 3.5f;
                p.MainColor = realm.GlowColor;
                _renderer.Particles.Add(p);
            }

            if (_offScreenVisibility > 0.4f && !_isPerchedOnNest && _renderer.SleepBlend < 0.25f && _comboHeat > 0.66f && _rng.NextDouble() < 0.48)
            {
                DragonVisualLoadout gear = _state.GetActiveLoadout();
                _renderer.SpawnBreathBurst(gear.BreathCode, _state.GetActiveScale(), _velX, _velY, 4);
            }

            CheckLevelAndRealmProgress();
        }

        public void ShowcaseNewlyEquipped(ShopItemDef item)
        {
            if (!ShopCatalog.IsWornBy(item.Category, _state.ActiveMascot)) return;     // gear of the mascot that is resting
            _renderer.SleepBlend = 0f;
            _offScreenVisibility = 1.0f;
            DragonVisualLoadout gear = _state.GetActiveLoadout();
            if (item.Category == EquipCategory.Breath)
            {
                _renderer.SpawnBreathBurst(gear.BreathCode, _state.GetActiveScale(), _velX, _velY, 15);
            }
            else
            {
                AddShockwave(item.AccentColor, 0.7f, 16f);
            }
        }

        // After every key and click, and when a gift code has lent stars or takes them back.
        public void CheckLevelAndRealmProgress()
        {
            MascotKind kind = _state.ActiveMascot;
            int level = _state.GetMascotLevel(kind);
            int star = _state.GetMascotStar(kind);
            bool evolved = star > _lastStar;
            bool levelUp = level > _lastLevel;

            // Strength among friends grows with both.
            if ((evolved || levelUp) && _room != null) _room.RecalculateLocalCombatStats(false);
            _lastLevel = level;
            if (evolved) _state.FollowEvolution(kind, _lastStar, star);
            _lastStar = star;
            _renderer.FormStar = _state.GetFormStar(kind);

            RealmInfo look = _state.GetMascotLookAt(kind, star);
            if (evolved)
            {
                TriggerBreakthroughBanner(new string('★', star) + " Tiến hóa: " + look.Name + "!", look.PrimaryColor, true);
                if (_offScreenVisibility >= 0.2f) _renderer.PlayEvolution(_state.GetActiveScale());
            }
            else if (levelUp)
            {
                TriggerBreakthroughBanner("Lên cấp " + level + ": " + look.Name + "!", look.PrimaryColor, false);
            }
        }

        private void TriggerBreakthroughBanner(string msg, Color col, bool majorRealm)
        {
            _bannerText = msg;
            _bannerTimer = majorRealm ? 4.2f : 2.6f;
            if (_offScreenVisibility < 0.2f) return;

            AddShockwave(col, majorRealm ? 1.1f : 0.75f, 18f);

            if (_renderer.SleepBlend < 0.3f)
            {
                DragonVisualLoadout gear = _state.GetActiveLoadout();
                _renderer.SpawnBreathBurst(gear.BreathCode, _state.GetActiveScale(), _velX, _velY, majorRealm ? 14 : 7);
            }
        }

        private PointF ComputeNearestOffScreenExit(float curX, float curY, float margin)
        {
            Screen scr = Screen.FromPoint(new Point((int)curX, (int)curY));
            Rectangle b = scr.Bounds;
            float dLeft = Math.Abs(curX - b.Left);
            float dRight = Math.Abs(b.Right - curX);
            float dTop = Math.Abs(curY - b.Top);
            float dBot = Math.Abs(b.Bottom - curY);
            float minD = Math.Min(Math.Min(dLeft, dRight), Math.Min(dTop, dBot));
            if (minD == dRight) return new PointF(b.Right + margin, curY);
            if (minD == dLeft) return new PointF(b.Left - margin, curY);
            if (minD == dBot) return new PointF(curX, b.Bottom + margin);
            return new PointF(curX, b.Top - margin);
        }

        private void EndPortal()
        {
            if (_portal == null) return;
            _portal.Dispose();
            _portal = null;
        }

        private void StartPortal(float scale, int jointCount, RealmInfo realm)
        {
            EndPortal();
            Rectangle wb = DisplayMonitorHelper.BattleWorkingArea;
            // A random spot on either side, so players do not all arrive on top of each other.
            float face = _rng.Next(2) == 0 ? 1f : -1f;
            float inset = wb.Width * (0.16f + 0.14f * (float)_rng.NextDouble());
            float px = face > 0f ? wb.Left + inset : wb.Right - inset;
            float py = wb.Top + wb.Height * (0.36f + 0.24f * (float)_rng.NextDouble());
            _portal = new PortalEntrance(px, py, face, scale, PortalEntrance.TravelFor(scale, jointCount, _state.ActiveMascot), realm);

            PointF head = _portal.Head(_portal.Exit);
            _headX = head.X;
            _headY = head.Y;
            _velX = 0f;
            _velY = 0f;
            _headAng = face > 0f ? 0f : 180f;
            _headFacing = face;
            _isPerchedOnNest = false;
            _hasOffScreenTarget = false;
            _offScreenVisibility = 1.0f;
            PortalEntrance.LayBodyBehind(_renderer, _headX, _headY, face);
        }

        public void StepSimulationAndRender(float dt)
        {
            _animTime += dt;
            EnsureCanvasForScale();

            if (_comboHeat > 0f) _comboHeat = Math.Max(0f, _comboHeat - dt * 0.34f);
            if (_bannerTimer > 0f) _bannerTimer = Math.Max(0f, _bannerTimer - dt);

            NativeMethods.POINT cur;
            NativeMethods.GetCursorPos(out cur);

            int mdx = cur.X - _lastActiveCursor.X;
            int mdy = cur.Y - _lastActiveCursor.Y;
            if (mdx * mdx + mdy * mdy > 144)
            {
                _lastActiveCursor = new Point(cur.X, cur.Y);
                _mouseIdleSeconds = 0.0;
            }
            else
            {
                _mouseIdleSeconds += dt;
            }

            RealmInfo realm = _state.GetActiveLook();
            // Out of the vortex it comes in the size it has among friends.
            bool arrives = _room != null && _seenRoomEntry != _room.RoomEntrySerial && _room.InRoom;
            float scale = _state.GetActiveScale();
            if (_shownScale > 0f && !arrives) scale = Math.Abs(scale - _shownScale) < 0.002f ? scale : _shownScale + (scale - _shownScale) * Ease(7f, dt);
            _shownScale = scale;
            int jointCount = realm.SpineCount;
            DragonVisualLoadout gear = _state.GetActiveLoadout();
            if (_state.ActiveMascot == MascotKind.Dragon)
                _dragonRenderer.DragonStar = _state.GetFormStar(MascotKind.Dragon);

            // Check Middle-Mouse-Button (Scroll Wheel Button) Hold & Drag for Manual 3D Flamethrower!
            bool midDown = _state.MiddleDragFireEnabled && ((NativeMethods.GetAsyncKeyState(0x04) & 0x8000) != 0);
            if (midDown)
            {
                if (!_prevMiddleDown)
                {
                    _middleDownStart = new Point(cur.X, cur.Y);
                    _middleHoldSeconds = 0f;
                    _manualFlameDragging = false;
                }
                else
                {
                    _middleHoldSeconds += dt;
                    int ddx = cur.X - _middleDownStart.X;
                    int ddy = cur.Y - _middleDownStart.Y;
                    if (!_manualFlameDragging && (_middleHoldSeconds >= 0.12f || (ddx * ddx + ddy * ddy) >= 64))
                    {
                        _manualFlameDragging = true;
                    }
                }
            }
            else
            {
                _manualFlameDragging = false;
                _middleHoldSeconds = 0f;
            }
            _prevMiddleDown = midDown;

            if (_manualFlameDragging) _mouseIdleSeconds = 0.0;

            // PvP coordinates live on the monitor holding the cloud nest, so battles work on any screen of a multi-monitor desk.
            PointF nestPt = _nestForm.GetPerchScreenPoint();
            DisplayMonitorHelper.BattleBounds = DisplayMonitorHelper.GetMonitorBoundsAt(new Point((int)nestPt.X, (int)nestPt.Y));
            Rectangle priScr = DisplayMonitorHelper.BattleBounds;

            if (_room != null && _seenRoomEntry != _room.RoomEntrySerial)
            {
                _seenRoomEntry = _room.RoomEntrySerial;
                if (_room.InRoom) StartPortal(scale, jointCount, realm);
            }
            if (_portal != null)
            {
                _portal.Step(dt);
                if (_portal.Done || !_room.InRoom) EndPortal();
                else _manualFlameDragging = false;
            }

            // PK on: the mascot flies where the cursor leads it and does nothing on its own.
            PkFighter fighter = Fight != null && _portal == null ? Fight.Arena.Me : null;
            bool steered = fighter != null && Fight.Arena.Steered;
            bool goesHome = steered && (fighter.GoingHome || fighter.Resting) && !_state.NestHidden;
            _renderer.FreeAim = steered;
            if (steered)
            {
                _manualFlameDragging = false;
                _mouseIdleSeconds = 0.0;
            }

            RemoteDragonPeer autoPkTarget = null;
            bool autoPkActive = (_portal == null && !steered && !_manualFlameDragging && _room != null && _room.InRoom && _room.PvpEnabled
                && _room.AutoPkEnabled && _room.LocalRespawnTimer <= 0f && _room.LocalHp > 0);
            if (autoPkActive)
            {
                autoPkTarget = _room.FindNearestAliveEnemy(priScr, _headX, _headY);
                if (autoPkTarget != null) _mouseIdleSeconds = 0.0;
                else autoPkActive = false;
            }

            bool isIdleOrRest = steered ? goesHome : _portal == null && !_manualFlameDragging && !autoPkActive && (!_state.FollowMouseMode
                || (_state.IdleReturnSeconds > 0.1f && _mouseIdleSeconds >= _state.IdleReturnSeconds));

            // A dragon that lives on its nest makes itself fit.
            bool livesHere = isIdleOrRest && !_state.NestHidden && !steered && _renderer.Strolls;
            float fits = livesHere ? Dragon3DRenderer.HomeShrink(scale, jointCount, _state.NestScale) : 1f;
            _homeSize += (fits - _homeSize) * Ease(3.2f, dt);
            if (Math.Abs(fits - _homeSize) < 0.001f) _homeSize = fits;
            _renderer.ArtRatio = fits / _homeSize;
            scale *= _homeSize;

            PointF perch = _nestForm.GetPerchScreenPoint();
            float targetX, targetY;
            PointF? activeBreathTarget = null;
            bool strolls = false;       // lives on the nest by itself instead of only resting there

            if (steered && !goesHome)
            {
                _hasOffScreenTarget = false;
                _isPerchedOnNest = false;
                _offScreenVisibility = Math.Min(1.0f, _offScreenVisibility + dt * 5.0f);
                _renderer.FacingSign = fighter.Facing;

                PointF goal = Fight.ToScreen(fighter.GoalX, fighter.GoalY), off = PkScene.HeadFrom(_renderer, _bodySide, scale), sway = _renderer.GetHoverSway(_animTime, scale);
                targetX = goal.X + off.X + sway.X * 0.4f;
                targetY = goal.Y + off.Y + sway.Y;
            }
            else if (_manualFlameDragging && (_room == null || _room.LocalRespawnTimer <= 0f))
            {
                // MANUAL 3D FLAMETHROWER MODE: Hover proudly to the side & slightly BELOW cursor so dragon ALWAYS lifts its head UPWARD to roar!
                _hasOffScreenTarget = false;
                _isPerchedOnNest = false;
                _offScreenVisibility = 1.0f;
                _renderer.SleepBlend = 0f;

                float aimDx = cur.X - _headX;
                if (aimDx > 28f) _renderer.FacingSign = 1.0f;
                else if (aimDx < -28f) _renderer.FacingSign = -1.0f;

                float vfxSc = Math.Max(0.62f, scale);
                Screen activeScr = Screen.FromPoint(new Point(cur.X, cur.Y));
                Rectangle wb = activeScr.WorkingArea;

                float sideDist = 162f * vfxSc;
                targetX = cur.X - _renderer.FacingSign * sideDist;
                if (targetX < wb.Left + 55f)
                {
                    _renderer.FacingSign = -1.0f;
                    targetX = cur.X + sideDist;
                }
                else if (targetX > wb.Right - 55f)
                {
                    _renderer.FacingSign = 1.0f;
                    targetX = cur.X - sideDist;
                }

                // Hover +34px lower than cursor Y so the dragon naturally rears its neck & head UPWARD toward your target!
                targetY = Math.Min(wb.Bottom - 45f, cur.Y + 34f * vfxSc) + (float)Math.Sin(_animTime * 4.2) * 3f;
                activeBreathTarget = new PointF(cur.X, cur.Y);
            }
            else if (autoPkActive && autoPkTarget != null)
            {
                // AUTONOMOUS AI PVP DOGFIGHT MODE: Weave & orbit tactically around enemy dragon and blast 3D Fire!
                _hasOffScreenTarget = false;
                _isPerchedOnNest = false;
                _offScreenVisibility = 1.0f;
                _renderer.SleepBlend = 0f;

                float ex = priScr.Left + autoPkTarget.SmoothNormX * priScr.Width;
                float ey = priScr.Top + autoPkTarget.SmoothNormY * priScr.Height;
                float vfxSc = Math.Max(0.65f, scale);

                // Flip flank side smoothly every ~3.4s for dynamic aerial kung-fu dogfights!
                float flankSide = (Math.Sin(_animTime * 0.92) >= 0.0) ? -1.0f : 1.0f;
                float standoff = (172f + (float)Math.Sin(_animTime * 2.7) * 34f) * vfxSc;
                targetX = ex + flankSide * standoff;
                targetY = ey + 28f * vfxSc + (float)Math.Cos(_animTime * 3.8) * 38f * vfxSc;

                // Clamp inside working area
                Rectangle wb = DisplayMonitorHelper.BattleWorkingArea;
                targetX = Math.Max(wb.Left + 65f, Math.Min(wb.Right - 65f, targetX));
                targetY = Math.Max(wb.Top + 75f, Math.Min(wb.Bottom - 65f, targetY));

                float dxE = ex - _headX;
                if (Math.Abs(dxE) > 18f) _renderer.FacingSign = (dxE >= 0f) ? 1.0f : -1.0f;

                float distToEnemy = (float)Math.Sqrt(dxE * dxE + (ey - _headY) * (ey - _headY));
                if (distToEnemy <= 285f * vfxSc * (_room != null ? _room.LocalStats.BreathReachBonus : 1f))
                {
                    activeBreathTarget = new PointF(ex, ey);
                }
            }
            else if (isIdleOrRest && _state.NestHidden)
            {
                _isPerchedOnNest = false;
                if (!_hasOffScreenTarget)
                {
                    _offScreenExitTarget = ComputeNearestOffScreenExit(_headX, _headY, 340f * Math.Max(0.8f, scale));
                    _hasOffScreenTarget = true;
                }
                targetX = _offScreenExitTarget.X;
                targetY = _offScreenExitTarget.Y;

                float dxExit = targetX - _headX;
                if (Math.Abs(dxExit) > 25f) _renderer.FacingSign = dxExit >= 0f ? 1.0f : -1.0f;

                float distExit = (float)Math.Sqrt((targetX - _headX) * (targetX - _headX) + (targetY - _headY) * (targetY - _headY));
                if (distExit < 85f) _offScreenVisibility = Math.Max(0f, _offScreenVisibility - dt * 3.5f);

                if (_offScreenVisibility <= 0.01f)
                {
                    _canvas.Push(Handle, (int)_headX - _canvasSize / 2, (int)_headY - _canvasSize / 2, 0);
                    return;
                }
            }
            else if (isIdleOrRest && !_state.NestHidden)
            {
                _hasOffScreenTarget = false;
                _offScreenVisibility = Math.Min(1.0f, _offScreenVisibility + dt * 4.5f);

                PointF restHead;
                Screen nestScr = Screen.FromPoint(new Point((int)perch.X, (int)perch.Y));
                bool onRight = perch.X > (nestScr.Bounds.Left + nestScr.Bounds.Width * 0.5f);
                float restFace = onRight ? -1.0f : 1.0f;
                strolls = livesHere;
                if (strolls)
                {
                    restHead = _renderer.LandingSpot(scale, jointCount, _state.NestScale);
                    restHead.Y += NestCloud.SeatBelowPerch * _state.NestScale;
                }
                else restHead = _renderer.GetPerchHeadOffset(scale);

                if (_isPerchedOnNest)
                {
                    if (!strolls) _renderer.FacingSign = restFace;
                }
                else
                {
                    float dxHome = perch.X - _headX;
                    if (Math.Abs(dxHome) > 28f) _renderer.FacingSign = dxHome >= 0f ? 1.0f : -1.0f;
                }

                // Always aim for the resting side, otherwise a wide mascot keeps turning around above the nest.
                float dxRest = perch.X + restFace * restHead.X - _headX;
                float dyRest = perch.Y + restHead.Y - _headY;
                if (dxRest * dxRest + dyRest * dyRest < 50f * 50f) _isPerchedOnNest = true;

                float breathRate = (_renderer.SleepBlend > 0.5f) ? 1.25f : 2.1f;
                float sleepDropY = _renderer.SleepBlend * 11f * _state.NestScale;
                float swayX = (float)Math.Sin(_animTime * breathRate) * (7f * (1.2f - _renderer.SleepBlend * 0.6f)) * scale + restFace * restHead.X;
                float swayY = restHead.Y + sleepDropY + (float)Math.Cos(_animTime * breathRate) * 5.5f;

                targetX = perch.X + swayX;
                targetY = perch.Y + swayY;
            }
            else
            {
                _hasOffScreenTarget = false;
                _isPerchedOnNest = false;
                _offScreenVisibility = Math.Min(1.0f, _offScreenVisibility + dt * 5.0f);

                float dxCur = cur.X - _headX;
                if (dxCur > 34f) _renderer.FacingSign = 1.0f;
                else if (dxCur < -34f) _renderer.FacingSign = -1.0f;

                float followGap = 56f * scale + 18f;
                PointF sway = _renderer.GetHoverSway(_animTime, scale);
                targetX = cur.X - _renderer.FacingSign * followGap + sway.X;
                targetY = cur.Y - 15f * scale + sway.Y;
            }

            // What the skills make of it: whoever breathes a torrent or is stunned has no ordinary fire, a dash or a blow carries
            // it along, bonds hold it fast. That goes for a mascot whose owner has not turned PK on as well.
            PointF? look = null;
            bool thrown = false, held = false;
            float skillSpeed = 1f;
            if (fighter != null)
            {
                if (steered && fighter.Firing) activeBreathTarget = Fight.ToScreen(fighter.AimX, fighter.AimY);
                if (fighter.StunLeft > 0f || fighter.Beam != null) activeBreathTarget = null;
                if (fighter.Beam != null)
                    look = Fight.ToScreen(fighter.Beam.X + (float)Math.Cos(fighter.Beam.Angle) * 500f, fighter.Beam.Y + (float)Math.Sin(fighter.Beam.Angle) * 500f);
                else if (steered && fighter.CastLeft > 0f) look = Fight.ToScreen(fighter.AimX, fighter.AimY);
                thrown = fighter.DashLeft > 0f || fighter.KickLeft > 0f;
                held = fighter.Held;
                if (fighter.Lap != null) _renderer.FacingSign = fighter.Facing;       // running a lap it looks where it runs, not at the cursor
                skillSpeed = (fighter.SlowLeft > 0f ? 1f - fighter.SlowBy : 1f) * (fighter.HasteLeft > 0f ? 1f + fighter.HasteBy : 1f);
            }
            if (activeBreathTarget.HasValue) look = activeBreathTarget;

            float targetPerch = (_isPerchedOnNest && !_state.NestHidden) ? 1.0f : 0.0f;
            _renderer.PerchBlend += (targetPerch - _renderer.PerchBlend) * Ease(3.6f, dt);

            strolls &= _isPerchedOnNest && _portal == null;
            float targetSleep = (_isPerchedOnNest && !_state.NestHidden && _renderer.PerchBlend > 0.65f && (!strolls || _renderer.HomeAsleep)) ? 1.0f : 0.0f;
            _renderer.SleepBlend += (targetSleep - _renderer.SleepBlend) * Ease(targetSleep > 0.5f ? 1.8f : 7.5f, dt);

            float slowMult = (_room != null && _room.LocalSlowTimer > 0.01f) ? 0.72f : 1.0f;
            bool amongFriends = steered || _room != null && _room.InRoom;       // there everybody is equally fast, and too slow to outrun the skills
            float speedMult = (amongFriends ? 1.0f : _state.SpeedMultiplier) * slowMult * skillSpeed;
            float stiffness = (isIdleOrRest && !_isPerchedOnNest) ? (19f * speedMult) : (26f * speedMult);
            float damping = 8.8f * (float)Math.Sqrt(speedMult);
            float maxSpd = amongFriends ? PkArena.WalkSpeed * PkRoomFight.PixelsPerUnit(priScr) * speedMult : _manualFlameDragging ? (1150f * speedMult) : (2600f * speedMult);

            // Fixed 240 Hz sub-steps: the flight path is identical at 60, 144 or 240 FPS and never wobbles on uneven frames.
            int subSteps = Math.Max(1, Math.Min(24, (int)Math.Ceiling(dt * 240f)));
            float h = dt / subSteps;
            float speed = 0f;
            for (int s = 0; s < subSteps; s++)
            {
                if (thrown)
                {
                    bool dash = fighter.DashLeft > 0f;
                    _velX = (dash ? fighter.DashVX : fighter.KickVX) * Fight.Scene.Kx;
                    _velY = (dash ? fighter.DashVY : fighter.KickVY) * Fight.Scene.Ky;
                }
                else if (held)
                {
                    _velX -= _velX * 18f * h;
                    _velY -= _velY * 18f * h;
                }
                else
                {
                    _velX += ((targetX - _headX) * stiffness - _velX * damping) * h;
                    _velY += ((targetY - _headY) * stiffness - _velY * damping) * h;
                }

                speed = (float)Math.Sqrt(_velX * _velX + _velY * _velY);
                if (!thrown && !held && speed > 45f && _renderer.PerchBlend < 0.35f)
                {
                    float nx = -_velY / speed;
                    float ny = _velX / speed;
                    float slither = (float)Math.Sin((_animTime - dt + h * (s + 1)) * _renderer.SlitherRate) * Math.Min(250f, speed * 0.52f) * _renderer.SlitherGain;
                    _velX += nx * slither * h * 3.0f;
                    _velY += ny * slither * h * 3.0f;
                }

                if (!thrown && speed > maxSpd)
                {
                    _velX *= maxSpd / speed;
                    _velY *= maxSpd / speed;
                    speed = maxSpd;
                }

                _headX += _velX * h;
                _headY += _velY * h;
            }
            if (steered || thrown)
            {
                // Nobody leaves the screen the battle is on.
                _headX = Math.Max(priScr.Left + 30f, Math.Min(priScr.Right - 30f, _headX));
                _headY = Math.Max(priScr.Top + 30f, Math.Min(priScr.Bottom - 30f, _headY));
            }
            speed = (float)Math.Sqrt(_velX * _velX + _velY * _velY);

            float neutralAngle = (_renderer.FacingSign >= 0f) ? 0f : 180f;
            if (_renderer.FacingSign != _headFacing)
            {
                // Looking the other way keeps the nose as high as it was; the renderer swings the head around.
                _headFacing = _renderer.FacingSign;
                _headAng = 180f - _headAng;
            }
            if (look.HasValue)
            {
                // Aim 3D Dragon Head proudly toward cursor or Auto-PK enemy while preventing any downward head-droop!
                float fwdDx = Math.Max(28f, (look.Value.X - _headX) * _renderer.FacingSign);
                float rawDy = look.Value.Y - _headY;
                float localPitchDeg = (float)(Math.Atan2(rawDy, fwdDx) * 180.0 / Math.PI);
                float lowest = steered ? 62f : 5f;      // with PK on it may also aim at somebody below
                if (localPitchDeg < -62f) localPitchDeg = -62f;
                if (localPitchDeg > lowest) localPitchDeg = lowest;
                float heroAimAng = (_renderer.FacingSign >= 0f) ? localPitchDeg : (180f - localPitchDeg);
                _headAng = LerpAngleDeg(_headAng, heroAimAng, Ease(18f, dt));
            }
            else if (_renderer.RoarLiftBlend > 0.15f && _renderer.SleepBlend < 0.3f)
            {
                // Auto-roar bursts (combo, level-up, shop equip): rear head proudly UPWARD (-14 deg skyward)!
                float autoRoarAng = (_renderer.FacingSign >= 0f) ? -14f : 194f;
                _headAng = LerpAngleDeg(_headAng, autoRoarAng, Ease(14f, dt));
            }
            else
            {
                float flightWeight = Math.Min(1.0f, speed / 140f) * (1.0f - _renderer.PerchBlend * 0.85f);
                if (flightWeight > 0.05f)
                {
                    // While it still drifts the old way after turning, the nose stays level instead of pointing backwards.
                    float climb = (float)(Math.Atan2(_velY, Math.Max(90f, _velX * _renderer.FacingSign)) * 180.0 / Math.PI) * flightWeight * 0.72f;
                    float flightAng = _renderer.FacingSign >= 0f ? climb : 180f - climb;
                    // Glide the head toward the flight direction instead of snapping to it each frame.
                    _headAng = LerpAngleDeg(_headAng, flightAng, Ease(22f, dt));
                }
                else
                {
                    float restPitch = (_renderer.SleepBlend * 9.5f + (float)Math.Sin(_animTime * (_renderer.SleepBlend > 0.5f ? 1.3 : 2.4)) * (4.5f - _renderer.SleepBlend * 2.5f)) * _renderer.FacingSign;
                    _headAng = LerpAngleDeg(_headAng, neutralAngle + restPitch, Ease(6.5f, dt));
                }
            }

            if (_portal != null)
            {
                // The vortex leads the flight until the whole body is out; then steering takes over again.
                PointF head = _portal.Head(_portal.Exit);
                _velX = Math.Max(-600f, Math.Min(600f, (head.X - _portal.X) * 0.5f));
                _velY = 0f;
                speed = Math.Abs(_velX);
                _headX = head.X;
                _headY = head.Y;
                _headAng = _portal.Facing > 0f ? 0f : 180f;
                _renderer.FacingSign = _portal.Facing;
                _headFacing = _portal.Facing;
                _offScreenVisibility = 1.0f;
            }

            _renderer.FollowFighter(fighter);
            if (strolls)
            {
                // At home it goes where it likes; the flight takes over again from there.
                if (!_renderer.IsHome) _renderer.ComeHome(_renderer.FacingSign, scale, jointCount, _state.NestScale);
                _renderer.StepHome(dt, _nestForm.GetSeatScreenPoint(), _state.NestScale, scale, jointCount, _mouseIdleSeconds > 150.0, gear.WhiskerCode, realm);
                float per = 1f / Math.Max(0.004f, dt);
                _velX = Math.Max(-300f, Math.Min(300f, (_renderer.Jx[0] - _homeX) * per)) * (_wasHome ? 1f : 0f);
                _velY = Math.Max(-300f, Math.Min(300f, (_renderer.Jy[0] - _homeY) * per)) * (_wasHome ? 1f : 0f);
                _headX = _homeX = _renderer.Jx[0];
                _headY = _homeY = _renderer.Jy[0];
                _headAng = _renderer.Jang[0];
                _headFacing = _renderer.FacingSign;
                speed = (float)Math.Sqrt(_velX * _velX + _velY * _velY);
            }
            else _renderer.StepKinematics(dt, _headX, _headY, _headAng, scale, jointCount, speed, gear.WhiskerCode, perch, realm);
            _wasHome = strolls;

            bool isActivelyFiring = activeBreathTarget.HasValue && (_room == null || _room.LocalRespawnTimer <= 0f);
            bool pours = fighter != null && fighter.Beam != null && fighter.Beam.Pouring && look.HasValue;
            if (isActivelyFiring || pours)
            {
                _comboHeat = 1.0f;
                _renderer.StreamContinuous3DBreath(dt, gear.BreathCode, scale, _velX, _velY, look.Value);
            }
            _bodySide += (_renderer.FacingSign - _bodySide) * Ease(9f, dt);
            if (Fight != null) Fight.Locate(Fight.Arena.Me, _renderer, _headX, _headY, _bodySide, scale, _isPerchedOnNest);

            if (_room != null)
            {
                PointF mouthWorld = _renderer.GetMouthWorldPos(scale);
                _room.LocalAtNest = !steered && _portal == null && _isPerchedOnNest && !_state.NestHidden;
                _room.StepRoomAndCombat(
                    dt, priScr,
                    _headX, _headY, _velX, _velY,
                    _renderer.FacingSign, _headAng,
                    IsSleepingAtNest, isActivelyFiring,
                    mouthWorld, _renderer.LastBreathAimRad);
            }

            float minX = _renderer.Jx[0], maxX = _renderer.Jx[0], minY = _renderer.Jy[0], maxY = _renderer.Jy[0];
            for (int i = 1; i < jointCount; i++)
            {
                if (_renderer.Jx[i] < minX) minX = _renderer.Jx[i];
                if (_renderer.Jx[i] > maxX) maxX = _renderer.Jx[i];
                if (_renderer.Jy[i] < minY) minY = _renderer.Jy[i];
                if (_renderer.Jy[i] > maxY) maxY = _renderer.Jy[i];
            }
            // Also include active breath particles in center calculation so long flame streams never clip!
            for (int i = 0; i < _renderer.Particles.Count; i++)
            {
                Particle3D p = _renderer.Particles[i];
                if (!p.IsBreath) continue;
                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Y > maxY) maxY = p.Y;
            }
            int winX = (int)Math.Round((minX + maxX) * 0.5f - _canvasSize * 0.5f);
            int winY = (int)Math.Round((minY + maxY) * 0.5f - _canvasSize * 0.5f);
            if (_portal != null)
            {
                winX = (int)Math.Round((_portal.X + _headX) * 0.5f - _canvasSize * 0.5f);
                winY = (int)Math.Round(_portal.Y - _canvasSize * 0.5f);
            }

            using (Graphics g = _canvas.BeginFrame())
            {
                if (Fight != null) Fight.DrawAura(Fight.Arena.Me, g, _canvas, winX, winY, true);
                if (_renderer.PerchBlend > 0.03f && !_state.NestHidden && !_renderer.IsHome)
                {
                    PointF seat = _nestForm.GetSeatScreenPoint();
                    _nestForm.Cloud.PaintSeatShadow(_canvas, seat.X - winX, seat.Y - winY, _state.NestScale, _renderer.PerchBlend);
                }
                _renderer.Target = _canvas;
                _renderer.RenderDragon(g, winX, winY, _canvasSize, _canvasSize, realm, gear, scale, jointCount, speed, false, _comboHeat);
                if (_renderer.PerchBlend > 0.03f && !_state.NestHidden)
                {
                    PointF seat = _nestForm.GetSeatScreenPoint();
                    float sinks = _renderer.IsHome ? (1f - _renderer.HomeUpright) * 0.85f : 1f;
                    _nestForm.Cloud.PaintOver(_canvas, seat.X - winX, seat.Y - winY, _state.NestScale, _renderer.PerchBlend, sinks);
                }
                if (Fight != null) Fight.DrawAura(Fight.Arena.Me, g, _canvas, winX, winY, false);
                if (_portal != null) _portal.Compose(_canvas, g, winX, winY);

                if (_room != null && (_portal == null || _portal.ShowHud) && (_room.InRoom || _room.LocalSpeechTimer > 0.05f))
                {
                    int localPStar = (_state.ActiveMascot == MascotKind.Phoenix) ? _state.GetPhoenixStar() : 0;
                    DragonOverheadHudRenderer.DrawDragonOverheadHud(
                        g,
                        _headX - winX, _headY - winY, scale,
                        _state.PlayerNickname, _state.GetActiveLevel(), _room.LocalStats.CombatPower,
                        true, _room.InRoom && _room.PvpEnabled,
                        _room.LocalHp, _room.LocalMaxHp, _room.LocalRespawnTimer, _room.LocalHitFlashTimer, _room.LocalInvulnTimer,
                        _room.LocalSpeechBubble, _room.LocalSpeechTimer,
                        localPStar, _room.LocalNirvanaReady, _room.LocalNirvanaCooldown,
                        _state.GetBattleDragonStar(), _renderer.HeadRoom, Fight != null ? Fight.Arena.Me.Shield : 0f);

                    DragonOverheadHudRenderer.DrawFloatingDamageNumbers(g, _room.FloatingTexts, winX, winY, _canvasSize);
                }

                if (_bannerTimer > 0f && _bannerText.Length > 0)
                {
                    float bt = Math.Min(1f, _bannerTimer * 0.9f);
                    int ba = (int)(245 * bt);
                    float bx = (_headX - winX);
                    float by = (_headY - winY) - Math.Max(76f * scale, _renderer.HeadRoom + 14f) - (3.5f - Math.Min(3.5f, _bannerTimer)) * 8f;
                    using (Font fBan = new Font("Segoe UI", 10.5f, FontStyle.Bold))
                    using (SolidBrush bBack = new SolidBrush(Color.FromArgb(ba * 4 / 5, 18, 12, 28)))
                    using (SolidBrush bText = new SolidBrush(Color.FromArgb(ba, 255, 235, 115)))
                    using (Pen pGold = new Pen(Color.FromArgb(ba, realm.PrimaryColor), 1.6f))
                    {
                        SizeF sz = g.MeasureString(_bannerText, fBan);
                        RectangleF rc = new RectangleF(bx - sz.Width * 0.5f - 14f, by - sz.Height * 0.5f - 5f, sz.Width + 28f, sz.Height + 10f);
                        g.FillRectangle(bBack, rc);
                        g.DrawRectangle(pGold, rc.X, rc.Y, rc.Width, rc.Height);
                        StringFormat sf = new StringFormat();
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString(_bannerText, fBan, bText, rc, sf);
                    }
                }
            }

            float respawnDim = (_room != null && _room.InRoom && _room.PvpEnabled && _room.LocalRespawnTimer > 0.05f) ? 0.38f : 1.0f;
            if (fighter != null) respawnDim *= fighter.Shown;       // out of sight for the others, a shadow for its owner
            byte finalAlpha = (byte)Math.Round(_state.DragonOpacity * respawnDim * Math.Max(0f, Math.Min(1f, _offScreenVisibility)));
            _canvas.Push(Handle, winX, winY, finalAlpha);
        }

        // After the big arena: goes on from where the fight ended, or from its nest when it had fallen.
        public void ComeBack(PointF? head, float facing)
        {
            EndPortal();
            PointF at = head ?? _nestForm.GetPerchScreenPoint();
            _headX = at.X;
            _headY = at.Y;
            _velX = _velY = 0f;
            _mouseIdleSeconds = 0.0;
            _isPerchedOnNest = _hasOffScreenTarget = false;
            _offScreenVisibility = 1f;
            _renderer.Particles.Clear();
            _renderer.FacingSign = facing;
            _renderer.PerchBlend = _renderer.SleepBlend = 0f;
            _renderer.ResetPose(_headX, _headY);
        }

        // The big arena draws the mascot itself, but the room still has to be served.
        public void StepRoomOnly(float dt)
        {
            PointF nest = _nestForm.GetPerchScreenPoint();
            DisplayMonitorHelper.BattleBounds = DisplayMonitorHelper.GetMonitorBoundsAt(new Point((int)nest.X, (int)nest.Y));
            _room.StepRoomAndCombat(dt, DisplayMonitorHelper.BattleBounds, _headX, _headY, 0f, 0f,
                _renderer.FacingSign, _headAng, false, false, new PointF(_headX, _headY), 0f);
            _seenRoomEntry = _room.RoomEntrySerial;
        }

        private static float LerpAngleDeg(float a, float b, float t)
        {
            float diff = (b - a) % 360f;
            if (diff > 180f) diff -= 360f;
            if (diff < -180f) diff += 360f;
            return a + diff * t;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _dragonRenderer.Dispose();
                _phoenixRenderer.Dispose();
                _goatRenderer.Dispose();
                _pikachuRenderer.Dispose();
                _wukongRenderer.Dispose();
                EndPortal();
                if (_canvas != null) _canvas.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // COORDINATOR: FLOATING EDGE MENU MEDALLION + CLOUD NEST + SHOP + DRAGON
    // =========================================================================
    internal sealed class Dragon3DApplicationContext : ApplicationContext
    {
        private readonly DragonStateData _state;
        private readonly DragonAssetBundle _assets;
        private readonly DragonRoomManager _room;
        private readonly CloudNestForm _nestForm;
        private readonly EdgeMenuOrbForm _edgeOrbForm;
        private readonly QuickMenuPopupForm _quickMenuForm;
        private readonly Dragon3DOverlayForm _dragonForm;
        private readonly Dictionary<string, RemoteDragonOverlayForm> _peerOverlays = new Dictionary<string, RemoteDragonOverlayForm>();
        private DragonShopForm _shopForm;
        private MultiplayerLobbyForm _lobbyForm;
        private MascotRoomForm _mascotForm;
        private TikTokMiniAppForm _tiktokForm;
        private GiftCodeForm _giftForm;
        private PkRoomFight _fight;          // the skills of the room battle: there for everybody in a room with friends, PK or not
        private PkArenaForm _pkForm;         // only there while PK is on
        private IntPtr _frontBeforePk;       // the program that had the keys: gets them back afterwards
        private readonly FriendHub _friends;
        private FriendsForm _friendsForm;
        private bool _balloonIsFromFriends;
        private DateTime _nextFriendBalloonUtc;
        private readonly UpdateService _updates;

        private readonly NotifyIcon _trayIcon;
        private readonly Icon _appIcon;
        private readonly FrameClock _clock;
        private readonly EventWaitHandle _showHubEvent;
        private bool _pendingOpenHubOnLaunch;

        private double _autoSaveAccum = 0.0;
        private double _uiStatsRefreshAccum = 0.0;
        private double _topmostAccum = 0.0;
        private double _friendsAccum = 0.0;

        // Two running copies would fight over one mailbox, so only the ordinary one is reachable for friends.
        public Dragon3DApplicationContext(bool openHubOnLaunch, EventWaitHandle showHubEvent, bool reachable)
        {
            _pendingOpenHubOnLaunch = openHubOnLaunch;
            _showHubEvent = showHubEvent;

            _state = new DragonStateData();
            _state.Load();

            _assets = new DragonAssetBundle();
            _assets.LoadAll();

            _appIcon = CreateIconFromBitmap(_assets.Palettes[1].HeadAwake);
            _room = new DragonRoomManager(_state);
            _friends = reachable ? new FriendHub(_state, new RelayFriendWire(), FriendHub.DefaultPath)
                : new FriendHub(_state, new LocalFriendWire(new LocalFriendWire.Post()), null);
            _friends.Changed += OnFriendsChanged;
            _friends.MessageArrived += OnFriendMessage;
            _friends.RequestArrived += delegate(FriendRequest r) { TellFriendNews("Lời mời kết bạn", r.Name + " muốn kết bạn với bạn."); };
            _friends.FriendAdded += delegate(FriendContact f) { TellFriendNews("Bạn mới", "Bạn và " + f.Name + " đã là bạn bè."); };
            _room.FriendRequestArrived += _friends.TakeRoomRequest;
            PortalEntrance.Warm();
            // Models, metals, flames and scale patterns are made ahead of time: putting something on must not make the mascot stutter.
            ThreadPool.QueueUserWorkItem(delegate { GearModels.Warm(); FlameBook.Warm(); });

            _nestForm = new CloudNestForm(_state);
            _edgeOrbForm = new EdgeMenuOrbForm(_state, _assets.Palettes[1].HeadAwake);
            _quickMenuForm = new QuickMenuPopupForm(_state);
            _dragonForm = new Dragon3DOverlayForm(_state, _nestForm, _assets, _room);

            _nestForm.StateChanged += OnAnyStateChanged;
            _nestForm.OpenShopRequested += delegate(bool compact) { OpenShopWindow(compact); };
            _nestForm.OpenMascotRequested += OpenMascotRoom;
            _nestForm.OpenArenaRequested += OpenMultiplayerWindow;
            _nestForm.ToggleQuickMenuRequested += ToggleFloatingQuickMenu;
            _nestForm.GlobalInputDetected += delegate(bool isClick, Point pt)
            {
                if (_pkForm == null) _dragonForm.OnUserInputEnergy(isClick, pt);
            };

            _edgeOrbForm.OrbClicked += ToggleFloatingQuickMenu;

            _quickMenuForm.SettingsChanged += OnAnyStateChanged;
            _quickMenuForm.OpenShopRequested += delegate { OpenShopWindow(_state.ShopCompactMode); };
            _quickMenuForm.OpenMultiplayerRequested += OpenMultiplayerWindow;
            _quickMenuForm.OpenFriendsRequested += delegate { OpenFriendsWindow(true); };
            _quickMenuForm.OpenTikTokRequested += OpenTikTokMiniApp;
            _quickMenuForm.PkRequested += TogglePk;
            _quickMenuForm.OpenMascotRoomRequested += OpenMascotRoom;
            _quickMenuForm.GiftCodeRequested += OpenGiftCodeWindow;
            _quickMenuForm.ResetPositionsRequested += delegate
            {
                _nestForm.ResetToDefaultCorner();
                _edgeOrbForm.ResetToCorner();
                OnAnyStateChanged();
            };
            _quickMenuForm.ExitRequested += ExitCleanly;

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _appIcon;
            _trayIcon.Text = "Thần Long 3D: bấm để mở cửa hàng, bấm phải để mở menu";
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) OpenShopWindow(_state.ShopCompactMode);
                else ToggleFloatingQuickMenu();
            };
            _trayIcon.BalloonTipClicked += delegate { if (_balloonIsFromFriends) OpenFriendsWindow(true); };

            _updates = new UpdateService(_appIcon);
            _updates.StatusChanged += SyncUpdateButton;
            _updates.RestartRequested += ExitCleanly;
            _quickMenuForm.UpdateRequested += _updates.OnMenuClicked;
            SyncUpdateButton();

            RefreshOrbIcon();
            OnFriendsChanged();
            _nestForm.Show();
            _edgeOrbForm.Show();
            _dragonForm.Show();

            UpdateInstaller.CleanUpOldFiles();
            if (UpdateInstaller.JustUpdated)
                ShowBalloon("Thần Long 3D", "Đã cập nhật lên bản " + UpdateFeed.CurrentVersion + ".", false);

            _clock = new FrameClock(OnMainFrameTick);
        }

        private void SyncUpdateButton()
        {
            _quickMenuForm.SetUpdateStatus(_updates.StatusText, _updates.HasUpdate);
        }

        private void ToggleFloatingQuickMenu()
        {
            if (_quickMenuForm.Visible) { _quickMenuForm.Hide(); return; }
            if (_pkForm == null) _frontBeforePk = PkArenaForm.GetForegroundWindow();
            _quickMenuForm.Owner = _pkForm;     // above the veil, and when it closes the fight gets the keys back
            _quickMenuForm.ShowNearOrb(_edgeOrbForm.Bounds);
        }

        private void OnAnyStateChanged()
        {
            if (_quickMenuForm.Visible) _quickMenuForm.RefreshMenuState();
            if (_shopForm != null && !_shopForm.IsDisposed) _shopForm.SyncSlidersAndToggles();
        }

        private void OpenMascotRoom()
        {
            if (_mascotForm == null || _mascotForm.IsDisposed)
            {
                _mascotForm = new MascotRoomForm(_state, _assets, _appIcon);
                _mascotForm.MascotChanged += OnMascotSwitched;
            }
            _mascotForm.RefreshRoom();
            _mascotForm.Show();
            _mascotForm.Activate();
        }

        private void OnMascotSwitched()
        {
            _dragonForm.OnMascotChanged();
            _room.RecalculateLocalCombatStats(false);
            RefreshOrbIcon();
            OnAnyStateChanged();
            if (_mascotForm != null && !_mascotForm.IsDisposed) _mascotForm.RefreshRoom();
            _friends.TellProfile();
            if (_friendsForm != null) _friendsForm.Reload();
            RefreshLobby();
        }

        private void RefreshLobby()
        {
            if (_lobbyForm != null && !_lobbyForm.IsDisposed) _lobbyForm.RefreshAllRoomUi();
        }

        private void OpenTikTokMiniApp()
        {
            if (_tiktokForm == null || _tiktokForm.IsDisposed)
            {
                _tiktokForm = new TikTokMiniAppForm(_appIcon);
                _tiktokForm.ShareToChatRequested += delegate(string url)
                {
                    _room.SendChatMessage("Xem video TikTok này nè: " + url);
                };
            }
            if (!_tiktokForm.Visible) _tiktokForm.Show();
            _tiktokForm.BringToFront();
            _tiktokForm.Activate();
        }

        // ---------------------------------------------------------------------
        // Friends
        // ---------------------------------------------------------------------
        private void OpenFriendsWindow(bool showNews)
        {
            if (_friendsForm == null)
            {
                _friendsForm = new FriendsForm(_state, _friends, _room, _assets, _appIcon);
                _friendsForm.OpenArenaRequested += OpenMultiplayerWindow;
                _friendsForm.OpenTikTokRequested += OpenTikTokMiniApp;
                _friendsForm.ProfileChanged += RefreshLobby;
            }
            _friendsForm.Show();
            _friendsForm.Activate();
            if (showNews) _friendsForm.OpenNews();
        }

        private void OnFriendsChanged()
        {
            int unread = _friends.Unread;
            _edgeOrbForm.Unread = unread;
            _quickMenuForm.SetUnread(unread);
            if (_lobbyForm != null) _lobbyForm.ShowUnread();
            if (_shopForm != null && !_shopForm.IsDisposed) _shopForm.ShowUnread(unread);
        }

        private void OnFriendMessage(ChatThread thread, ChatLine line)
        {
            if (_friendsForm != null && _friendsForm.IsReading(thread)) return;
            if (thread.Group == null)
                TellFriendNews(line.FromName, line.Kind == ChatLineKind.RoomInvite ? "Mời bạn vào phòng đấu." : "Đã gửi cho bạn một tin nhắn.");
            else
                TellFriendNews(thread.Title, line.Kind == ChatLineKind.RoomInvite ? line.FromName + " mời cả nhóm vào phòng đấu."
                    : line.Kind == ChatLineKind.Note ? line.Text : line.FromName + " đã gửi một tin nhắn.");
        }

        // Says who, never what: others may be looking at this screen.
        private void TellFriendNews(string title, string text)
        {
            if (!_friends.Notify) return;
            _room.LocalSpeechBubble = title + ": " + text;
            _room.LocalSpeechTimer = 5f;
            if (DateTime.UtcNow < _nextFriendBalloonUtc) return;
            _nextFriendBalloonUtc = DateTime.UtcNow.AddSeconds(8);
            ShowBalloon(title, text, true);
        }

        private void ShowBalloon(string title, string text, bool fromFriends)
        {
            _balloonIsFromFriends = fromFriends;
            _trayIcon.ShowBalloonTip(5000, title, text, ToolTipIcon.Info);
        }

        private void OpenGiftCodeWindow()
        {
            if (_giftForm == null || _giftForm.IsDisposed)
            {
                _giftForm = new GiftCodeForm(_state, _appIcon);
                _giftForm.Redeemed += OnTrialChanged;
                _giftForm.Show();
            }
            _giftForm.Activate();
        }

        // Gear and stars lent by a gift code can be used, or have been taken back.
        private void OnTrialChanged()
        {
            _dragonForm.CheckLevelAndRealmProgress();
            _room.RecalculateLocalCombatStats(false);
            RefreshOrbIcon();
            _friends.TellProfile();
            if (_friendsForm != null) _friendsForm.Reload();
            if (_shopForm != null && !_shopForm.IsDisposed) _shopForm.OnTrialChanged();
            if (_quickMenuForm.Visible) _quickMenuForm.RefreshMenuState();
            if (_mascotForm != null && !_mascotForm.IsDisposed) _mascotForm.RefreshRoom();
            RefreshLobby();
        }

        private void FollowTrial()
        {
            if (_state.TrialCode == "") return;
            _state.FollowTrialClock(DateTime.UtcNow);
            if (!_state.IsTrialActive)
            {
                GiftCode over = GiftCodes.Find(_state.TrialCode);
                _state.EndTrial();
                _state.SaveInBackground();
                OnTrialChanged();
                ShowBalloon("Thần Long 3D", over != null && over.LentStar > 0
                    ? "Đã hết giờ dùng thử. Linh thú đã về cấp sao và đồ của bạn." : "Đã hết giờ dùng thử. Linh thú đã mặc lại đồ của bạn.", false);
            }
            if (_giftForm != null && !_giftForm.IsDisposed) _giftForm.RefreshTimeLeft();
        }

        private void RefreshOrbIcon()
        {
            DragonVisualLoadout gear = _state.GetActiveLoadout();
            _edgeOrbForm.SetIcon(
                _state.ActiveMascot == MascotKind.Phoenix ? _assets.GetPhoenixArt(_state.GetFormStar(MascotKind.Phoenix), gear.SkinCode).Head
                : _state.ActiveMascot == MascotKind.Goat ? _assets.GetGoatArt(_state.GetFormStar(MascotKind.Goat), gear.SkinCode).Head
                : _state.ActiveMascot == MascotKind.Pikachu ? _assets.GetPikachuPortrait(_state.GetFormStar(MascotKind.Pikachu))
                : _state.ActiveMascot == MascotKind.Wukong ? _assets.GetWukongFace(_state.GetFormStar(MascotKind.Wukong))
                : _state.ActiveMascot == MascotKind.Raven ? _assets.GetRavenFace(_state.GetFormStar(MascotKind.Raven))
                : _state.ActiveMascot == MascotKind.Demon ? _assets.GetDemonFace(_state.GetFormStar(MascotKind.Demon))
                : _assets.Palettes[gear.PaletteIdx].HeadAwake);
        }

        public void OpenShopWindow(bool compactMode)
        {
            if (_shopForm == null || _shopForm.IsDisposed)
            {
                _shopForm = new DragonShopForm(_state, _assets, _appIcon, compactMode);
                _shopForm.SettingsOrEquipChanged += delegate
                {
                    if (_quickMenuForm.Visible) _quickMenuForm.RefreshMenuState();
                };
                _shopForm.MascotChanged += OnMascotSwitched;
                _shopForm.RealItemEquipped += delegate(ShopItemDef item)
                {
                    _room.RecalculateLocalCombatStats(false);
                    RefreshLobby();
                    _dragonForm.ShowcaseNewlyEquipped(item);
                };
                _shopForm.OpenMultiplayerRequested += OpenMultiplayerWindow;
                _shopForm.OpenFriendsRequested += delegate { OpenFriendsWindow(true); };
                _shopForm.OpenTikTokRequested += OpenTikTokMiniApp;
                _shopForm.ShowUnread(_friends.Unread);
                _shopForm.GiftCodeRequested += OpenGiftCodeWindow;
                _shopForm.Show();
            }
            else
            {
                bool modeChanged = (_state.ShopCompactMode != compactMode);
                if (modeChanged) _shopForm.SetCompactMode(compactMode, true);
                _shopForm.SyncSlidersAndToggles();
                _shopForm.RefreshHeaderStats();
                _shopForm.PopulateCategoryCards();
                if (!_shopForm.Visible) _shopForm.Show();
                _shopForm.BringToFront();
                _shopForm.Activate();
            }
        }

        public void OpenMultiplayerWindow()
        {
            if (_lobbyForm == null || _lobbyForm.IsDisposed)
            {
                _lobbyForm = new MultiplayerLobbyForm(_state, _room, _friends, _assets, _appIcon);
                _lobbyForm.OpenShopRequested += delegate { OpenShopWindow(_state.ShopCompactMode); };
                _lobbyForm.OpenFriendsRequested += delegate { OpenFriendsWindow(true); };
                _lobbyForm.OpenTikTokRequested += OpenTikTokMiniApp;
                _lobbyForm.ProfileChanged += delegate
                {
                    _friends.TellProfile();
                    if (_friendsForm != null) _friendsForm.Reload();
                };
                _lobbyForm.SwitchMascotRequested += OnMascotSwitched;
                _lobbyForm.Show();
            }
            else
            {
                _lobbyForm.RefreshAllRoomUi();
                if (!_lobbyForm.Visible) _lobbyForm.Show();
                _lobbyForm.BringToFront();
                _lobbyForm.Activate();
            }
        }

        // ---------------------------------------------------------------------
        // PK. On: the skill bar comes up right in the room battle, the mouse and Q W E R belong to the mascot and nothing gets
        // through to the programs behind. Off: everything is as before. A button beside the skill bar leads to the big arena.
        // ---------------------------------------------------------------------
        private void TogglePk()
        {
            if (_pkForm != null) EndPk();
            else StartPk(PkPlace.Desktop);
        }

        // Also moves a fight that is going on to the other place.
        private void StartPk(PkPlace place)
        {
            PkArenaForm old = _pkForm;
            _quickMenuForm.Owner = null;
            if (old != null)
            {
                if (old.Place == PkPlace.Stage) _dragonForm.ComeBack(old.Head, old.Facing);
                old.EndFight();
            }
            NativeMethods.POINT at;
            NativeMethods.GetCursorPos(out at);
            Rectangle screen = place == PkPlace.Desktop ? DisplayMonitorHelper.BattleBounds : Screen.FromPoint(new Point(at.X, at.Y)).Bounds;
            if (place == PkPlace.Desktop) BeginFight(); else DropFight();
            PkArenaForm pk = new PkArenaForm(_state, _assets, _room, _fight, screen) { MenuWindow = _quickMenuForm };
            pk.OffRequested += delegate { if (_pkForm == pk) EndPk(); };
            pk.FormClosed += delegate { if (_pkForm == pk) EndPk(); };
            pk.PlaceRequested += delegate(PkPlace other) { if (_pkForm == pk) StartPk(other); };
            pk.Activated += delegate { if (_pkForm == pk) RaisePk(); };
            _pkForm = pk;
            _quickMenuForm.PkOn = true;
            _updates.KeepQuiet(true);
            // The mascots would take the keys away from the fight if they came back later than the fight's own window.
            if (place == PkPlace.Desktop) ShowDesktop(true);
            // The new window takes over before the old one goes, so that no other program comes to the front in between.
            pk.Show();
            pk.Activate();
            RaisePk();
            if (old == null) return;
            old.Close();
            old.Dispose();
        }

        private void EndPk()
        {
            if (_pkForm == null) return;
            PkArenaForm pk = _pkForm;
            _pkForm = null;
            _quickMenuForm.PkOn = false;
            _quickMenuForm.Owner = null;        // or it would be closed together with the fight
            bool ours = PkArenaForm.OursInFront(), menuOpen = _quickMenuForm.Visible;
            if (pk.Place == PkPlace.Stage) _dragonForm.ComeBack(pk.Head, pk.Facing);
            pk.Close();
            pk.Dispose();
            ShowDesktop(true);
            if (ours && !menuOpen && _frontBeforePk != IntPtr.Zero) PkArenaForm.SetForegroundWindow(_frontBeforePk);
            _updates.KeepQuiet(false);
        }

        private void BeginFight()
        {
            if (_fight != null) return;
            _fight = new PkRoomFight(_state, _assets, _room, DisplayMonitorHelper.BattleBounds);
            _fight.GlassShown += RaiseFight;
            _dragonForm.Fight = _fight;
        }

        private void DropFight()
        {
            if (_fight == null) return;
            _dragonForm.Fight = null;
            _fight.Dispose();
            _fight = null;
        }

        // Whoever is in a room with friends sees their skills and can be hit by them, whether PK is on or not.
        private void KeepFight()
        {
            if (_fight != null && _fight.Area != DisplayMonitorHelper.BattleBounds)
            {
                EndPk();        // the nest, and with it the battle, has moved to another screen
                DropFight();
            }
            if (_pkForm != null || _room.InRoom && _room.Peers.Count > 0) BeginFight();
            else DropFight();
        }

        private void ShowDesktop(bool on)
        {
            if (_dragonForm.Visible != on) _dragonForm.Visible = on;
            if (_nestForm.Visible != on) _nestForm.Visible = on;
            if (!on) foreach (RemoteDragonOverlayForm f in _peerOverlays.Values) if (f.Visible) f.Visible = false;
        }

        // Only this window: without the last flag the skill bar would pull the veil, its owner, up over the mascots.
        private static void Lift(Form f)
        {
            const uint noOwnerZOrder = 0x0200;
            NativeMethods.SetWindowPos(f.Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | noOwnerZOrder);
        }

        // The veil over everything else; above it the mascots, the fire, the skill bar and the medallion, which leads to the menu.
        // The nest stays under the veil: a click on it would move it.
        private void RaisePk()
        {
            if (_pkForm == null) return;
            Lift(_pkForm);
            if (_pkForm.Place == PkPlace.Desktop)
            {
                foreach (RemoteDragonOverlayForm f in _peerOverlays.Values) Lift(f);
                Lift(_dragonForm);
                if (_fight != null && _fight.Glass != null) Lift(_fight.Glass);
            }
            foreach (Form f in _pkForm.Panels) Lift(f);
            Lift(_edgeOrbForm);
            if (_quickMenuForm.Visible) Lift(_quickMenuForm);
        }

        // Fire above the mascots.
        private void RaiseFight()
        {
            if (_pkForm != null) RaisePk();
            else if (_fight != null && _fight.Glass != null) Lift(_fight.Glass);
        }

        private void SyncAndStepRemotePeerWindows(float dt)
        {
            if (!_room.InRoom || _room.Peers.Count == 0)
            {
                if (_peerOverlays.Count > 0)
                {
                    foreach (RemoteDragonOverlayForm f in _peerOverlays.Values)
                    {
                        try { f.Close(); f.Dispose(); } catch { }
                    }
                    _peerOverlays.Clear();
                }
                return;
            }

            List<string> stale = null;
            foreach (KeyValuePair<string, RemoteDragonOverlayForm> kv in _peerOverlays)
            {
                if (!_room.Peers.ContainsKey(kv.Key))
                {
                    if (stale == null) stale = new List<string>();
                    stale.Add(kv.Key);
                }
            }
            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++)
                {
                    RemoteDragonOverlayForm dead = _peerOverlays[stale[i]];
                    _peerOverlays.Remove(stale[i]);
                    try { dead.Close(); dead.Dispose(); } catch { }
                }
            }

            foreach (KeyValuePair<string, RemoteDragonPeer> kv in _room.Peers)
            {
                RemoteDragonOverlayForm pf;
                if (!_peerOverlays.TryGetValue(kv.Key, out pf))
                {
                    pf = new RemoteDragonOverlayForm(_assets, kv.Value);
                    pf.Show();
                    _peerOverlays[kv.Key] = pf;
                    RaiseFight();
                }
                // A friend in the big arena is not on the desktop.
                if (pf.Visible == kv.Value.InArena) pf.Visible = !kv.Value.InArena;
                if (pf.Visible) pf.StepAndRenderPeer(dt, kv.Value, _room.PvpEnabled, _fight);
            }
        }

        // Runs once per screen refresh; dt is the time since the last one in seconds.
        private void OnMainFrameTick(float dt)
        {
            if (_pendingOpenHubOnLaunch)
            {
                _pendingOpenHubOnLaunch = false;
                OpenShopWindow(false);
            }
            else if (_showHubEvent != null && _showHubEvent.WaitOne(0))
            {
                OpenShopWindow(false);
            }

            _nestForm.PollFallbackMouseButtons();
            if (_pkForm != null && _pkForm.Place == PkPlace.Stage)
            {
                _dragonForm.StepRoomOnly(dt);
                _pkForm.StepArena(dt);
                if (_pkForm != null && _pkForm.Place == PkPlace.Stage) ShowDesktop(false);
            }
            else
            {
                KeepFight();
                _dragonForm.StepSimulationAndRender(dt);
                SyncAndStepRemotePeerWindows(dt);
                _nestForm.UpdateAndRender(dt, _dragonForm.IsSleepingAtNest, _dragonForm.IsAwakeAtNest);
                if (_pkForm != null) _pkForm.StepArena(dt);
                else if (_fight != null) _fight.Step(dt);
            }
            _edgeOrbForm.UpdateAndRender(_quickMenuForm.Visible);

            if (_shopForm != null && !_shopForm.IsDisposed && _shopForm.Visible)
            {
                _shopForm.StepShopAnimation(dt);
            }
            bool mascotRoomOpen = _mascotForm != null && !_mascotForm.IsDisposed && _mascotForm.Visible;
            if (mascotRoomOpen) _mascotForm.StepRoomAnimation(dt);

            if (_pkForm != null) _clock.Follow(_pkForm.Middle, false, DisplayMonitorHelper.ResolveFpsCap(_state.TargetFpsMode));
            else _clock.Follow(_dragonForm.MascotPosition, _dragonForm.IsCalm && _peerOverlays.Count == 0, DisplayMonitorHelper.ResolveFpsCap(_state.TargetFpsMode));
            _state.LiveMeasuredFps = _clock.MeasuredFps;
            _state.LiveMonitorHz = (int)Math.Round(_clock.RefreshRate);

            _friendsAccum += dt;
            if (_friendsAccum >= 0.1)
            {
                _friendsAccum = 0.0;
                _friends.Step();
            }

            _uiStatsRefreshAccum += dt;
            if (_uiStatsRefreshAccum >= 0.4)
            {
                _uiStatsRefreshAccum = 0.0;
                FollowTrial();
                if (_shopForm != null && !_shopForm.IsDisposed && _shopForm.Visible)
                    _shopForm.RefreshHeaderStats();
                if (_lobbyForm != null && !_lobbyForm.IsDisposed && _lobbyForm.Visible)
                    _lobbyForm.PeriodicRefreshTick();
                if (_quickMenuForm.Visible)
                    _quickMenuForm.RefreshMenuState();
                if (mascotRoomOpen) _mascotForm.RefreshRoom();
                RefreshOrbIcon();
            }

            _autoSaveAccum += dt;
            if (_autoSaveAccum >= 6.0)
            {
                _autoSaveAccum = 0.0;
                _state.SaveInBackground();
            }

            _topmostAccum += dt;
            if (_topmostAccum >= 5.0)
            {
                _topmostAccum = 0.0;
                if (_pkForm != null) { RaisePk(); return; }
                Lift(_nestForm);
                Lift(_edgeOrbForm);
                Lift(_dragonForm);
                RaiseFight();
            }
        }

        private static Icon CreateIconFromBitmap(Bitmap src)
        {
            using (Bitmap bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.Clear(Color.Transparent);
                    float sc = Math.Min(30f / src.Width, 30f / src.Height);
                    float w = src.Width * sc;
                    float h = src.Height * sc;
                    g.DrawImage(src, (32f - w) * 0.5f, (32f - h) * 0.5f, w, h);
                }
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(hIcon))
                        return (Icon)tmp.Clone();
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        private void ExitCleanly()
        {
            _clock.Dispose();
            _updates.Dispose();
            _state.Save();
            _room.Dispose();
            _friends.Dispose();
            foreach (RemoteDragonOverlayForm pf in _peerOverlays.Values)
            {
                try { pf.Close(); pf.Dispose(); } catch { }
            }
            _peerOverlays.Clear();
            _trayIcon.Visible = false;
            if (_lobbyForm != null) _lobbyForm.Dispose();
            if (_friendsForm != null) _friendsForm.Dispose();
            if (_tiktokForm != null) _tiktokForm.Dispose();
            if (_shopForm != null && !_shopForm.IsDisposed) _shopForm.Close();
            if (_mascotForm != null && !_mascotForm.IsDisposed) _mascotForm.Close();
            EndPk();
            DropFight();
            if (_quickMenuForm != null && !_quickMenuForm.IsDisposed) _quickMenuForm.Close();
            _edgeOrbForm.Close();
            _dragonForm.Close();
            _nestForm.Close();
            _assets.Dispose();
            _trayIcon.Dispose();
            _appIcon.Dispose();
            ExitThread();
            Application.Exit();
        }
    }

    // =========================================================================
    // 4X SUPERSAMPLED FULL-BODY TRANSPARENT DRAGON STAR PORTRAIT GENERATOR (1★ -> 5★)
    // =========================================================================
    internal static class DragonStarPortraitGenerator
    {
        private const int HiW = 1040;
        private const int HiH = 860;
        private const int OutW = 320;
        private const int OutH = 264;

        public static void GenerateAll(DragonAssetBundle assets, string assetsDir)
        {
            if (!Directory.Exists(assetsDir)) Directory.CreateDirectory(assetsDir);
            GearModels.Fine = true;
            for (int star = 1; star <= DragonCatalog.MaxStar; star++)
            {
                using (Bitmap bmp = RenderStarPortrait(assets, star))
                {
                    string outFile = Path.Combine(assetsDir, "dragon_portrait_" + star + ".png");
                    bmp.Save(outFile, ImageFormat.Png);
                }
            }
        }

        private static Bitmap RenderStarPortrait(DragonAssetBundle assets, int star)
        {
            DragonStage stg = DragonCatalog.Get(star);
            using (Bitmap hi = new Bitmap(HiW, HiH, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(hi))
                using (Dragon3DRenderer r = new Dragon3DRenderer(assets))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                    r.DragonStar = star;
                    r.UseStarRegaliaDefaults = true;

                    DragonVisualLoadout gear = new DragonVisualLoadout
                    {
                        PaletteIdx = stg.Look.DefaultPaletteIndex,
                        BreathCode = (star >= 5) ? 1 : 0,
                        ArmorCode = stg.NaturalArmorCode,
                        RobeCode = (star >= 5) ? 2 : 0,
                        HatCode = stg.NaturalHatCode,
                        EyeCode = (star >= 5) ? 1 : 0,
                        WhiskerCode = (star >= 4) ? 1 : 0,
                        ClawCode = (star >= 5) ? 4 : ((star >= 3) ? 1 : 0)
                    };

                    PointF[] curve;
                    float poseScale;
                    float headAng;
                    switch (star)
                    {
                        case 1: // 1★ Ấu Long Sơ Khai — cute compact baby hatchling hop, short playful tail!
                            poseScale = 1.92f;
                            headAng = -6f;
                            curve = new PointF[]
                            {
                                new PointF(610f, 385f),
                                new PointF(515f, 440f),
                                new PointF(410f, 425f),
                                new PointF(355f, 350f)
                            };
                            break;
                        case 2: // 2★ Tiểu Hỏa Long — agile rising young crimson serpent!
                            poseScale = 1.96f;
                            headAng = -5f;
                            curve = new PointF[]
                            {
                                new PointF(640f, 345f),
                                new PointF(510f, 408f),
                                new PointF(375f, 488f),
                                new PointF(440f, 565f),
                                new PointF(565f, 520f)
                            };
                            break;
                        case 3: // 3★ Xích Viễm Linh Long — heroic coiled spirit dragon with luminous Dragon Pearl!
                            poseScale = 1.98f;
                            headAng = -4f;
                            curve = new PointF[]
                            {
                                new PointF(645f, 315f),
                                new PointF(492f, 382f),
                                new PointF(315f, 480f),
                                new PointF(455f, 595f),
                                new PointF(645f, 565f),
                                new PointF(735f, 445f)
                            };
                            break;
                        case 4: // 4★ Hoàng Kim Thiên Long — gleaming 24K Gold double-S sky coil + Circlet & Sacred Halo!
                            poseScale = 1.96f;
                            headAng = -5f;
                            curve = new PointF[]
                            {
                                new PointF(655f, 292f),
                                new PointF(490f, 355f),
                                new PointF(285f, 448f),
                                new PointF(380f, 588f),
                                new PointF(595f, 602f),
                                new PointF(750f, 512f),
                                new PointF(785f, 378f)
                            };
                            break;
                        default: // 5★ Thái Cổ Chí Tôn Long — colossal nine-bend Sovereign Dragon + 5-Peak Crown, Golden Armor, Silk Sash, Double Halo & 3 Tam Long Châu!
                            poseScale = 1.94f;
                            headAng = -7f;
                            curve = new PointF[]
                            {
                                new PointF(668f, 282f),
                                new PointF(492f, 342f),
                                new PointF(272f, 422f),
                                new PointF(298f, 568f),
                                new PointF(495f, 628f),
                                new PointF(708f, 578f),
                                new PointF(805f, 455f),
                                new PointF(755f, 322f)
                            };
                            break;
                    }

                    // Soft warm divine aura behind higher stars (3★..5★)
                    if (star >= 3)
                    {
                        float auraR = (star == 3) ? 220f : ((star == 4) ? 275f : 330f);
                        int auraA = (star == 3) ? 55 : ((star == 4) ? 75 : 95);
                        using (GraphicsPath gp = new GraphicsPath())
                        {
                            gp.AddEllipse(520f - auraR, 440f - auraR * 0.85f, auraR * 2f, auraR * 1.7f);
                            using (PathGradientBrush pgb = new PathGradientBrush(gp))
                            {
                                pgb.CenterColor = Color.FromArgb(auraA, stg.Look.GlowColor);
                                pgb.SurroundColors = new Color[] { Color.FromArgb(0, stg.Look.PrimaryColor) };
                                g.FillPath(pgb, gp);
                            }
                        }
                    }

                    r.SetSculptedPortraitPose(curve, stg.SpineCount, headAng, 1.0f, poseScale, gear.WhiskerCode);
                    r.RenderDragon(g, 0, 0, HiW, HiH, stg.Look, gear, poseScale, stg.SpineCount, 180f, false, star >= 4 ? 0.45f : 0.15f);
                }

                // Auto-crop non-transparent bounds cleanly and supersample-sharpen into OutW x OutH (320 x 264)
                Rectangle bounds = FindAlphaBounds(hi, 6);
                Bitmap framedHi = new Bitmap(OutW * 2, OutH * 2, PixelFormat.Format32bppArgb);
                using (Graphics gf = Graphics.FromImage(framedHi))
                {
                    gf.Clear(Color.Transparent);
                    gf.SmoothingMode = SmoothingMode.HighQuality;
                    gf.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    gf.PixelOffsetMode = PixelOffsetMode.HighQuality;

                    float pad = 16f;
                    float availW = framedHi.Width - pad * 2f;
                    float availH = framedHi.Height - pad * 2f;
                    float sc = Math.Min(availW / Math.Max(1f, bounds.Width), availH / Math.Max(1f, bounds.Height));
                    float dw = bounds.Width * sc;
                    float dh = bounds.Height * sc;
                    float dx = (framedHi.Width - dw) * 0.5f;
                    float dy = (framedHi.Height - dh) * 0.5f;
                    gf.DrawImage(hi, new RectangleF(dx, dy, dw, dh), bounds, GraphicsUnit.Pixel);
                }

                using (framedHi)
                {
                    return ScaledSpriteCache.ResizeAndSharpenArgb(framedHi, OutW, OutH, 0.28f);
                }
            }
        }

        private static Rectangle FindAlphaBounds(Bitmap bmp, int alphaThreshold)
        {
            int w = bmp.Width, h = bmp.Height;
            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            int minX = w, minY = h, maxX = 0, maxY = 0;
            try
            {
                int[] px = new int[w * h];
                Marshal.Copy(bd.Scan0, px, 0, px.Length);
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int a = (px[row + x] >> 24) & 0xFF;
                        if (a >= alphaThreshold)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }
            }
            finally
            {
                bmp.UnlockBits(bd);
            }
            if (minX >= maxX || minY >= maxY) return new Rectangle(0, 0, w, h);
            return Rectangle.FromLTRB(Math.Max(0, minX - 4), Math.Max(0, minY - 4), Math.Min(w, maxX + 5), Math.Min(h, maxY + 5));
        }
    }

    internal static class Program
    {
        // Self-test renderer snapshot mode (--qa-snapshot <path>) to verify exact runtime output pixel-for-pixel!
        private static void RenderQaSnapshot(string outPath)
        {
            using (DragonAssetBundle assets = new DragonAssetBundle())
            {
                assets.LoadAll();
                using (Bitmap qa = new Bitmap(1320, 740, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(qa))
                {
                    g.Clear(Color.FromArgb(255, 22, 18, 30));
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                    int[] showcaseSkins = new int[] { 0, 1, 6, 3, 4, 7 };
                    for (int k = 0; k < 6; k++)
                    {
                        int col = k % 2;
                        int row = k / 2;
                        float cx = 195f + col * 645f;
                        float cy = 125f + row * 238f;

                        using (Dragon3DRenderer r = new Dragon3DRenderer(assets))
                        {
                            DragonVisualLoadout gear = new DragonVisualLoadout();
                            gear.PaletteIdx = showcaseSkins[k];
                            gear.BreathCode = k; // Showcase ALL 6 3D Volumetric Breath Weapons (0..5)!
                            gear.HatCode = (k == 1) ? 3 : ((k == 5) ? 4 : 0);
                            gear.ArmorCode = (k == 5) ? 2 : 0;
                            gear.ClawCode = (k == 3) ? 4 : 0;

                            float testScale = (k == 0) ? 0.38f : 0.74f; // k==0 tests mini 50% dragon moving diagonally fast!
                            r.ResetPose(cx + 40f, cy + 42f);
                            for (int step = 0; step < 26; step++)
                            {
                                float moveX = (k == 0) ? (step * 5.5f) : 0f;
                                float moveY = (k == 0) ? (-step * 3.0f) : ((float)Math.Sin(step * 0.22) * 8f);
                                float hx = cx + 95f + moveX;
                                float hy = cy + 12f + moveY;
                                float ang = (k == 0) ? -22f : -10f;
                                PointF target = new PointF(hx + (float)Math.Cos(ang * Math.PI / 180.0) * 240f, hy + (float)Math.Sin(ang * Math.PI / 180.0) * 240f);
                                r.StepPreviewPose(0.022f, hx, hy, ang, testScale, 32, 0, false, new PointF(cx, cy));
                                if (step >= 6)
                                {
                                    r.StreamContinuous3DBreath(0.022f, k, testScale, (k == 0) ? 250f : 0f, (k == 0) ? -136f : 0f, target);
                                }
                            }
                            r.RenderDragon(g, 0, 0, qa.Width, qa.Height, DragonStateData.Realms[2], gear, testScale, 32, 220f, false, 1.0f);
                        }
                    }
                    qa.Save(outPath, ImageFormat.Png);
                }
            }
        }

        private static void RenderQaShopUiSnapshot(string outPath)
        {
            DragonStateData st = new DragonStateData();
            st.EphemeralQaMode = true;
            st.TotalClicks = 12650;
            st.TotalKeys = 24850;
            st.TodayClicks = 1420;
            st.TodayKeys = 3180;
            st.PhoenixExp = 1850;
            st.OwnedItems.Add("skin_crimson");
            st.OwnedItems.Add("skin_gold");
            st.Equipped[EquipCategory.Skin] = "skin_gold";
            st.UserDragonScale = 0.85f;
            st.NestScale = 0.90f;
            using (DragonAssetBundle assets = new DragonAssetBundle())
            {
                assets.LoadAll();
                using (Bitmap iconSrc = new Bitmap(assets.Palettes[1].HeadAwake, new Size(32, 32)))
                {
                    IntPtr hIco = iconSrc.GetHicon();
                    try
                    {
                        using (Icon ico = Icon.FromHandle(hIco))
                        using (DragonShopForm shop = new DragonShopForm(st, assets, ico, false))
                        {
                            shop.Show();
                            for (int k = 0; k < 10; k++) shop.StepShopAnimation(0.025f);
                            Application.DoEvents();
                            string mascotOut = outPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                                ? outPath.Substring(0, outPath.Length - 4) + "_mascot.png"
                                : (outPath + "_mascot.png");
                            using (Bitmap mShot = new Bitmap(shop.Width, shop.Height, PixelFormat.Format32bppArgb))
                            {
                                shop.DrawToBitmap(mShot, new Rectangle(0, 0, shop.Width, shop.Height));
                                mShot.Save(mascotOut, ImageFormat.Png);
                            }

                            shop.SetCompactMode(true, false);
                            Application.DoEvents();
                            string compactOut = outPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                                ? outPath.Substring(0, outPath.Length - 4) + "_compact.png"
                                : (outPath + "_compact.png");
                            using (Bitmap cShot = new Bitmap(shop.Width, shop.Height, PixelFormat.Format32bppArgb))
                            {
                                shop.DrawToBitmap(cShot, new Rectangle(0, 0, shop.Width, shop.Height));
                                cShot.Save(compactOut, ImageFormat.Png);
                            }

                            shop.SetCompactMode(false, false);
                            shop.SelectCategoryForQa(EquipCategory.Skin);
                            Application.DoEvents();
                            using (Bitmap shot = new Bitmap(shop.Width, shop.Height, PixelFormat.Format32bppArgb))
                            {
                                shop.DrawToBitmap(shot, new Rectangle(0, 0, shop.Width, shop.Height));
                                shot.Save(outPath, ImageFormat.Png);
                            }

                            st.ActiveMascot = MascotKind.Phoenix;
                            shop.SyncSlidersAndToggles();
                            shop.SelectCategoryForQa(EquipCategory.Armor);
                            Application.DoEvents();
                            using (Bitmap shot = new Bitmap(shop.Width, shop.Height, PixelFormat.Format32bppArgb))
                            {
                                shop.DrawToBitmap(shot, new Rectangle(0, 0, shop.Width, shop.Height));
                                shot.Save(Path.ChangeExtension(outPath, null) + "_phoenix.png", ImageFormat.Png);
                            }
                            shop.Close();
                        }
                    }
                    finally
                    {
                        NativeMethods.DestroyIcon(hIco);
                    }
                }
            }
        }

        private static void RenderQaPvpArenaSnapshot(string outPath)
        {
            DragonStateData st = new DragonStateData
            {
                EphemeralQaMode = true,
                PlayerUid = "QA_HERO",
                PlayerNickname = "Hoàng Kim Long",
                TotalClicks = 42000,
                TotalKeys = 68000
            };
            st.Equipped[EquipCategory.Skin] = "skin_gold";
            st.Equipped[EquipCategory.Breath] = "breath_crimson";
            st.Equipped[EquipCategory.Armor] = "armor_gold";
            st.Equipped[EquipCategory.Hat] = "hat_emperor";
            st.Equipped[EquipCategory.Claws] = "claw_sovereign";

            using (DragonAssetBundle assets = new DragonAssetBundle())
            using (DragonRoomManager room = new DragonRoomManager(st))
            {
                assets.LoadAll();
                room.InRoom = true;
                room.IsTransportConnected = true;
                room.RoomCode = "868999";
                room.ConnectionStatus = "Đã kết nối";
                room.PvpEnabled = true;
                room.AutoPkEnabled = true;
                room.LocalHp = 3850;
                room.LocalKills = 3;
                room.LocalDeaths = 1;

                RemoteDragonPeer rival = new RemoteDragonPeer
                {
                    Uid = "RIVAL_1",
                    Nickname = "Chu Tước Đế",
                    Level = 38,
                    PhoenixStar = 5,
                    NirvanaReady = true,
                    DragonScale = 0.82f,
                    CurrentHp = 4920,
                    Kills = 2,
                    Deaths = 1,
                    SpeechBubbleText = "Thần Phượng 5★ có Niết Bàn bất tử đây!",
                    SpeechBubbleTimer = 4.0f
                };
                rival.EquippedMap[EquipCategory.Breath] = "breath_crimson";
                rival.VisualLoadout = DragonVisualLoadout.FromDictionary(rival.EquippedMap, CombatStatsCalculator.GetRealmForLevel(38), MascotKind.Phoenix);
                rival.Stats = CombatStatsCalculator.Compute(38, rival.EquippedMap, 5);
                rival.MaxHp = rival.Stats.MaxHp;
                room.Peers[rival.Uid] = rival;

                room.ChatMessages.Add(new RoomChatMessage { TimeLocal = DateTime.Now, SenderName = "Hệ thống", Text = "Chu Tước Đế đã vào phòng (Phượng Hoàng 5★, lực chiến " + rival.Stats.CombatPower.ToString("N0") + ").", NameColor = Color.FromArgb(255, 215, 90), IsSystemOrKillFeed = true });
                room.ChatMessages.Add(new RoomChatMessage { TimeLocal = DateTime.Now, SenderName = "Hoàng Kim Long", Text = "Long - Phượng Tranh Bá! Xem lửa ai mạnh hơn!", NameColor = Color.FromArgb(255, 215, 70), IsSystemOrKillFeed = false });
                room.ChatMessages.Add(new RoomChatMessage { TimeLocal = DateTime.Now, SenderName = "Chu Tước Đế", Text = "Thần Phượng 5★ có Niết Bàn bất tử đây!", NameColor = Color.FromArgb(255, 175, 75), IsSystemOrKillFeed = false });
                room.ChatMessages.Add(new RoomChatMessage { TimeLocal = DateTime.Now, SenderName = "Hệ thống", Text = "Niết Bàn: Phượng Hoàng 5★ của Chu Tước Đế sống lại với 4,920 máu.", NameColor = Color.FromArgb(100, 250, 185), IsSystemOrKillFeed = true });

                using (Bitmap qa = new Bitmap(1464, 640, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(qa))
                {
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, 1464, 640), Color.FromArgb(22, 17, 34), Color.FromArgb(12, 10, 20), LinearGradientMode.Vertical))
                    {
                        g.FillRectangle(bg, 0, 0, 1464, 640);
                    }

                    // Left 650px: Live Desktop PvP Duel — Hoàng Kim Đế Long vs 5★ Thần Phượng Niết Bàn!
                    using (Dragon3DRenderer rHero = new Dragon3DRenderer(assets))
                    using (PhoenixRenderer rPhoenix = new PhoenixRenderer(assets))
                    {
                        rHero.DragonStar = st.GetDragonStar();
                        rHero.ResetPose(118f, 345f);
                        for (int s = 0; s < 22; s++)
                        {
                            rHero.StepPreviewPose(0.022f, 148f, 335f, -8f, 0.72f, 34, 0, false, new PointF(148f, 335f));
                            if (s >= 4) rHero.StreamContinuous3DBreath(0.022f, 4, 0.72f, 0f, 0f, new PointF(475f, 300f));
                        }
                        rHero.RenderDragon(g, 0, 0, 700, 640, st.GetCurrentRealm(), new DragonVisualLoadout { PaletteIdx = 2, BreathCode = 4, ArmorCode = 2, HatCode = 3, ClawCode = 4 }, 0.72f, 34, 210f, false, 1.0f);
                        DragonOverheadHudRenderer.DrawDragonOverheadHud(g, 148f, 335f, 0.72f, st.PlayerNickname, st.GetActiveLevel(), room.LocalStats.CombatPower, true, true, room.LocalHp, room.LocalMaxHp, 0f, 0f, 0f, "Đỡ Tử Lôi Thần Điện nè!", 3.5f, 0, false, 0f, st.GetDragonStar());

                        rPhoenix.Star = 5;
                        rPhoenix.FacingSign = -1.0f;
                        rPhoenix.ResetPose(495f, 295f);
                        for (int s = 0; s < 24; s++)
                        {
                            rPhoenix.FacingSign = -1.0f;
                            rPhoenix.StepKinematics(0.025f, 470f, 292f, 186f, 0.74f, PhoenixRenderer.BodyPoints, 220f, 0, new PointF(470f, 292f), PhoenixCatalog.Get(5).Look);
                            if (s >= 5) rPhoenix.StreamContinuous3DBreath(0.025f, 1, 0.74f, 0f, 0f, new PointF(185f, 332f));
                        }
                        rPhoenix.RenderDragon(g, 0, 0, 700, 640, PhoenixCatalog.Get(5).Look, rival.VisualLoadout, 0.74f, PhoenixRenderer.BodyPoints, 220f, false, 1.0f);
                        DragonOverheadHudRenderer.DrawDragonOverheadHud(g, 470f, 292f, 0.74f, rival.Nickname, rival.Level, rival.Stats.CombatPower, false, true, rival.CurrentHp, rival.MaxHp, 0f, 0f, 0.8f, rival.SpeechBubbleText, 4.0f, 5, true, 0f);

                        room.SpawnFloatingText(458f, 365f, "Niết Bàn +4,920", Color.FromArgb(255, 226, 85), true);
                        room.SpawnFloatingText(185f, 392f, "Chí mạng -540", Color.FromArgb(255, 145, 75), true);
                        DragonOverheadHudRenderer.DrawFloatingDamageNumbers(g, room.FloatingTexts, 0, 0, 1464);
                    }

                    // Right 760px: Actual MultiplayerLobbyForm Arena & Live Room Chat Window!
                    using (Bitmap iconSrc = new Bitmap(assets.Palettes[1].HeadAwake, new Size(32, 32)))
                    {
                        IntPtr hIco = iconSrc.GetHicon();
                        try
                        {
                            using (Icon ico = Icon.FromHandle(hIco))
                            using (FriendHub friends = new FriendHub(st, new LocalFriendWire(new LocalFriendWire.Post()), null))
                            using (MultiplayerLobbyForm lobby = new MultiplayerLobbyForm(st, room, friends, assets, ico))
                            {
                                lobby.Show();
                                lobby.RefreshAllRoomUi();
                                Application.DoEvents();
                                using (Bitmap lShot = new Bitmap(lobby.Width, lobby.Height, PixelFormat.Format32bppArgb))
                                {
                                    lobby.DrawToBitmap(lShot, new Rectangle(0, 0, lobby.Width, lobby.Height));
                                    g.DrawImageUnscaled(lShot, 666, 36);
                                }
                            }
                        }
                        finally { NativeMethods.DestroyIcon(hIco); }
                    }

                    qa.Save(outPath, ImageFormat.Png);
                }
            }
        }

        private const string ShowHubEventName = "Local\\DesktopDragon3D_ShowHubEvent_v6";

        // If an older build or different path of DesktopDragon.exe is currently running, replace it cleanly
        // so double-clicking a newly built/updated DesktopDragon.exe ALWAYS launches the new version!
        private static bool ReplaceOlderRunningInstancesIfNeeded()
        {
            bool killedAny = false;
            try
            {
                string myPath = Application.ExecutablePath;
                FileInfo myInfo = new FileInfo(myPath);
                int myPid = Process.GetCurrentProcess().Id;
                Process[] procs = Process.GetProcessesByName("DesktopDragon");
                for (int i = 0; i < procs.Length; i++)
                {
                    Process p = procs[i];
                    try
                    {
                        if (p.Id == myPid) continue;
                        string otherPath = p.MainModule != null ? p.MainModule.FileName : "";
                        bool shouldReplace = false;
                        if (!string.IsNullOrEmpty(otherPath))
                        {
                            FileInfo otherInfo = new FileInfo(otherPath);
                            if (!string.Equals(otherInfo.FullName, myInfo.FullName, StringComparison.OrdinalIgnoreCase))
                                shouldReplace = true;
                            else if (otherInfo.Length != myInfo.Length || Math.Abs((myInfo.LastWriteTimeUtc - otherInfo.LastWriteTimeUtc).TotalSeconds) > 1.0)
                                shouldReplace = true;
                            else if (p.StartTime.ToUniversalTime() < myInfo.LastWriteTimeUtc.AddSeconds(-2.0))
                                shouldReplace = true;
                        }
                        if (shouldReplace)
                        {
                            p.Kill();
                            p.WaitForExit(1500);
                            killedAny = true;
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }
            return killedAny;
        }

        [STAThread]
        private static void Main(string[] args)
        {
            bool allowMultiInstance = false;
            bool startInBackground = false;
            if (args != null && args.Length >= 1)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--allow-multi") allowMultiInstance = true;
                    if (args[i] == "--background" || args[i] == "--silent") startInBackground = true;
                }
                if (args[0] == UpdateInstaller.AfterUpdateArg && args.Length >= 2)
                    UpdateInstaller.WaitForPreviousProcess(args[1]);
                if (args[0] == "--describe-parts" && args.Length >= 2)
                {
                    System.IO.File.WriteAllText(args[1], UpdatePart.DescribeRunningExe());
                    return;
                }
                if (args[0] == "--verify-update" && args.Length >= 3)
                {
                    // release.ps1 runs this: the new exe itself must accept the manifest it ships with.
                    Environment.ExitCode = 1;
                    try
                    {
                        UpdateManifest m = UpdateManifest.ParseSigned(System.IO.File.ReadAllBytes(args[1]), UpdateKey.PublicXml);
                        if (m.Version.Equals(UpdateFeed.CurrentVersion) && m.MatchesFile(args[2])) Environment.ExitCode = 0;
                    }
                    catch (System.IO.InvalidDataException) { }
                    return;
                }
                if (args[0] == "--self-test" && args.Length >= 2)
                {
                    string r1 = DragonSecurityVault.RunVaultSelfTest();
                    string r2 = DragonRoomManager.RunMultiplayerSelfTest();
                    string r3 = FriendHub.RunSelfTest();
                    System.IO.File.WriteAllText(args[1], r1 + "\r\n" + r2 + "\r\n" + r3);
                    return;
                }
            }
            if (args != null && args.Length >= 2)
            {
                if (args[0] == "--qa-snapshot")
                {
                    NativeMethods.SetProcessDPIAware();
                    RenderQaSnapshot(args[1]);
                    return;
                }
                if (args[0] == "--render-shop-atlas")
                {
                    NativeMethods.SetProcessDPIAware();
                    using (DragonAssetBundle assets = new DragonAssetBundle())
                    {
                        assets.LoadAll();
                        ShopAtlasGenerator.GenerateBoth(assets, args[1]);
                    }
                    return;
                }
                if (args[0] == "--render-dragon-portraits")
                {
                    NativeMethods.SetProcessDPIAware();
                    using (DragonAssetBundle assets = new DragonAssetBundle())
                    {
                        assets.LoadAll();
                        DragonStarPortraitGenerator.GenerateAll(assets, args[1]);
                    }
                    return;
                }
                if (args[0] == "--qa-shop-snapshot")
                {
                    NativeMethods.SetProcessDPIAware();
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    RenderQaShopUiSnapshot(args[1]);
                    return;
                }
                if (args[0] == "--qa-pvp-snapshot")
                {
                    NativeMethods.SetProcessDPIAware();
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    RenderQaPvpArenaSnapshot(args[1]);
                    return;
                }
            }

            if (!allowMultiInstance)
            {
                ReplaceOlderRunningInstancesIfNeeded();
            }

            string mutexName = allowMultiInstance
                ? ("Local\\DesktopDragon3D_Multi_" + Guid.NewGuid().ToString("N"))
                : "Local\\DesktopDragon3D_RPG_Sanctuary_v6";

            bool createdNew;
            using (Mutex mutex = new Mutex(true, mutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Same up-to-date EXE is already running: signal it to immediately pop open the Shop / Linh Thú / PK Hub!
                    try
                    {
                        using (EventWaitHandle ev = new EventWaitHandle(false, EventResetMode.AutoReset, ShowHubEventName))
                        {
                            ev.Set();
                        }
                    }
                    catch { }
                    return;
                }

                NativeMethods.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                EventWaitHandle hubEvent = null;
                if (!allowMultiInstance)
                {
                    try { hubEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowHubEventName); }
                    catch { hubEvent = null; }
                }
                using (hubEvent)
                {
                    bool openHubOnLaunch = !startInBackground && !allowMultiInstance;
                    Application.Run(new Dragon3DApplicationContext(openHubOnLaunch, hubEvent, !allowMultiInstance));
                }
            }
        }
    }
}
