using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.CompilerServices;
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
        public LightningChannel Bolt;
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
    internal class Dragon3DRenderer : IDisposable
    {
        public const int MaxSpineJoints = 54;
        public const int MeshStations = 76;
        public const int WhiskerNodes = 11;
        public const int EyeTrailLen = 12;

        // Drag, whiskers and trails were tuned on screen while the app drew about 30 frames a second. They are
        // converted from that, so everything moves the same on a 60, 75 or 144 Hz screen.
        private const float TunedFramesPerSecond = 30f;

        protected readonly DragonAssetBundle _assets;
        private readonly ScaledSpriteCache _scaleCache = new ScaledSpriteCache();
        private readonly Dictionary<long, PremulTextureBuffer> _bodyMipCache = new Dictionary<long, PremulTextureBuffer>();
        private readonly PremulTextureBuffer[] _breathVfxBufs = new PremulTextureBuffer[8];

        // The surface the frame is drawn on, when there is one: pictures and meshes then go straight into its memory.
        public LayeredCanvas Target;
        private readonly ConditionalWeakTable<Bitmap, PremulTextureBuffer> _spriteTextures = new ConditionalWeakTable<Bitmap, PremulTextureBuffer>();

        private int[] _meshPixels;
        private MeshTriangle[] _triangles = new MeshTriangle[512];      // waiting to be filled in, back to front
        private int _triangleCount;
        private Rectangle _meshUsed;        // part of the layer that holds pixels, so only that part is composited
        private byte[] _shadowStamp;
        private int _meshW, _meshH;

        private Bitmap _vfxLayer;
        private int[] _vfxPixels;
        private Rectangle _vfxUsed;
        private readonly List<FlameSprite> _flames = new List<FlameSprite>();
        private int _vfxW, _vfxH;
        private float _breathStreamAccum = 0.0f;
        private double _nextBoltTime = 0.0;
        protected float _muzzleFlashHeat = 0.0f;
        private float _lastBreathAimRad = 0.0f;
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

        private readonly PointF[] _eyeTrail = new PointF[EyeTrailLen];
        private int _eyeTrailCount = 0;
        private float _eyeTrailAge = 0f;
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
            for (int i = 0; i < 8; i++)
            {
                if (_assets.BreathSprites[i] != null)
                    _breathVfxBufs[i] = new PremulTextureBuffer(_assets.BreathSprites[i]);
            }
        }

        public void Dispose()
        {
            _scaleCache.Dispose();
            _bodyMipCache.Clear();
            if (_vfxLayer != null) { _vfxLayer.Dispose(); _vfxLayer = null; }
        }

        public virtual void ResetPose(float x, float y)
        {
            for (int i = 0; i < MaxSpineJoints; i++)
            {
                Jx[i] = x - i * 8f;
                Jy[i] = y;
                Jz[i] = 0f;
                Jang[i] = 0f;
            }
            for (int i = 0; i < WhiskerNodes; i++)
            {
                _w1x[i] = _w1px[i] = x - i * 5f;
                _w1y[i] = _w1py[i] = y + i * 2f;
                _w2x[i] = _w2px[i] = x - i * 5f;
                _w2y[i] = _w2py[i] = y - i * 2f;
            }
            _eyeTrailCount = 0;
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
            float ex = Jx[0] + cos * (27f * hs) + perpUpX * (8f * hs);
            float ey = Jy[0] + sin * (27f * hs) + perpUpY * (8f * hs);
            _eyeTrailCount = EyeTrailLen;
            for (int i = 0; i < EyeTrailLen; i++)
            {
                float tf = i / (float)(EyeTrailLen - 1);
                _eyeTrail[i] = new PointF(
                    ex - FacingSign * tf * 95f * scale,
                    ey + (float)Math.Sin(tf * Math.PI * 1.2) * 22f * scale - tf * 10f * scale);
            }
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
            Jx[0] = headX;
            Jy[0] = headY;
            Jz[0] = 0.25f;
            Jang[0] = headAng;
            StepHeadTimers(dt);

            float segSpacing = 10.6f * scale;
            float waveSpeed = (SleepBlend > 0.5f) ? 1.8f : 7.0f;
            float moveWaveAmp = ((SleepBlend > 0.5f ? 0.18f : 0.85f) + Math.Min(1.0f, speed / 350f) * 1.35f) * scale;

            for (int i = 1; i < jointCount; i++)
            {
                float u = (float)i / (float)(jointCount - 1);

                if (PerchBlend > 0.02f)
                {
                    // Smooth, wide, natural S-arch cradling the Cloud Nest cushion (zero accordion bunching!)
                    double archAng = u * Math.PI * 1.18 + Math.Sin(_animTime * 1.25 + u * 2.0) * 0.06;
                    float spanX = 96f * scale;
                    float coilX = Jx[0] - FacingSign * ((float)Math.Sin(archAng * 0.72) * spanX + u * 48f * scale);
                    float coilY = Jy[0] + (float)(1.0 - Math.Cos(archAng)) * (22f * scale) + (float)Math.Sin(u * Math.PI) * (14f * scale);

                    float dx = Jx[i] - Jx[i - 1];
                    float dy = Jy[i] - Jy[i - 1];
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (dist < 0.001f) { dx = -FacingSign; dy = 0f; dist = 1f; }
                    float followX = Jx[i - 1] + (dx / dist) * segSpacing;
                    float followY = Jy[i - 1] + (dy / dist) * segSpacing;

                    float blend = 1f - (float)Math.Pow(1f - PerchBlend * 0.35f, dt * TunedFramesPerSecond);
                    float tx = followX * (1.0f - blend) + coilX * blend;
                    float ty = followY * (1.0f - blend) + coilY * blend;

                    float cdx = tx - Jx[i - 1];
                    float cdy = ty - Jy[i - 1];
                    ClampVertebraDirection(i, ref cdx, ref cdy, 11.5f);
                    float restSpacing = segSpacing * (1.0f - PerchBlend * 0.24f);
                    Jx[i] = Jx[i - 1] + cdx * restSpacing;
                    Jy[i] = Jy[i - 1] + cdy * restSpacing;
                    Jz[i] = (float)Math.Cos(archAng) * 0.45f;
                }
                else
                {
                    float dx = Jx[i] - Jx[i - 1];
                    float dy = Jy[i] - Jy[i - 1];
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (dist < 0.001f) { dx = -FacingSign; dy = 0f; dist = 1f; }

                    float perpX = -(dy / dist);
                    float perpY = (dx / dist);
                    float wave = (float)Math.Sin(i * 0.30 - _animTime * waveSpeed) * moveWaveAmp * (0.25f + 0.75f * u);
                    float tx = Jx[i - 1] + (dx / dist) * segSpacing + perpX * wave * dt * 15f;
                    float ty = Jy[i - 1] + (dy / dist) * segSpacing + perpY * wave * dt * 15f;

                    // Proud upright S-neck posture while roaring fire: chest settles below the lifted head (zero hunchback!)
                    if (_roarLiftBlend > 0.02f && i <= 7)
                    {
                        float neckSettle = (8 - i) * 2.4f * _roarLiftBlend * scale;
                        float desiredMinY = Jy[0] + i * 3.8f * _roarLiftBlend * scale;
                        if (ty < desiredMinY)
                        {
                            ty += Math.Min(desiredMinY - ty, neckSettle * dt * 12f);
                        }
                    }

                    float cdx = tx - Jx[i - 1];
                    float cdy = ty - Jy[i - 1];
                    ClampVertebraDirection(i, ref cdx, ref cdy, 13.0f);
                    Jx[i] = Jx[i - 1] + cdx * segSpacing;
                    Jy[i] = Jy[i - 1] + cdy * segSpacing;
                    Jz[i] = (float)Math.Sin(i * 0.28 - _animTime * 6.2) * 0.45f;
                }

                Jang[i] = (float)(Math.Atan2(Jy[i - 1] - Jy[i], Jx[i - 1] - Jx[i]) * 180.0 / Math.PI);
            }

            StepSleepBubbles(dt, headX, headY, scale);
            StepWhiskers(dt, headX, headY, scale, whiskerCode);
            StepEyeTrail(dt, headX, headY, scale);
            StepParticles(dt, realm, scale, speed, jointCount);
        }

        private void ClampVertebraDirection(int i, ref float dirX, ref float dirY, float maxDeg)
        {
            // Reference backward direction from joint i-1 (when roaring, tilt neck socket exit down-back to match lifted head!)
            float prevAng = Jang[i - 1];
            if (i == 1 && _roarLiftBlend > 0.01f && PerchBlend < 0.4f)
            {
                prevAng -= 21.0f * _roarLiftBlend * FacingSign;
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
            float rad = GetVisualHeadAngleDeg() * (float)(Math.PI / 180.0);
            float cos = (float)Math.Cos(rad);
            float sin = (float)Math.Sin(rad);
            float px = -sin * FacingSign;
            float py = cos * FacingSign;

            float snoutDist = 52f * hs;
            _w1x[0] = headX + cos * snoutDist + px * (-6f * hs);
            _w1y[0] = headY + sin * snoutDist + py * (-6f * hs);
            _w2x[0] = headX + cos * snoutDist + px * (10f * hs);
            _w2y[0] = headY + sin * snoutDist + py * (10f * hs);

            float segLen = 7.2f * scale * lenMult;
            StepVerlet(_w1x, _w1y, _w1px, _w1py, segLen, dt, 0.0);
            StepVerlet(_w2x, _w2y, _w2px, _w2py, segLen, dt, 1.8);
            _whiskerDt = dt;
        }

        private void StepVerlet(float[] x, float[] y, float[] ox, float[] oy, float segLen, float dt, double phaseOffset)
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
                float sweepBackX = -FacingSign * 26f * dt;
                float bx = (float)Math.Sin(_animTime * 5.0 + i * 0.5 + phaseOffset) * 18f * calm * dt + sweepBackX;
                float by = ((float)Math.Cos(_animTime * 4.2 + i * 0.4 + phaseOffset) * 14f * calm + 6f) * dt;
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
            float headRad = GetVisualHeadAngleDeg() * (float)(Math.PI / 180.0);
            float perpUpX = (float)Math.Sin(headRad) * FacingSign;
            float perpUpY = -(float)Math.Cos(headRad) * FacingSign;
            float ex = headX + (float)Math.Cos(headRad) * (27f * hs) + perpUpX * (8f * hs);
            float ey = headY + (float)Math.Sin(headRad) * (27f * hs) + perpUpY * (8f * hs);

            _eyeTrailAge += dt * TunedFramesPerSecond;
            if (_eyeTrailAge >= 1f || _eyeTrailCount == 0)
            {
                _eyeTrailAge = Math.Min(1f, Math.Max(0f, _eyeTrailAge - 1f));
                for (int i = EyeTrailLen - 1; i > 0; i--) _eyeTrail[i] = _eyeTrail[i - 1];
                if (_eyeTrailCount < EyeTrailLen) _eyeTrailCount++;
            }
            _eyeTrail[0] = new PointF(ex, ey);
        }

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
                    p.MainColor = (_rng.NextDouble() < 0.65) ? realm.GlowColor : Color.FromArgb(255, 240, 150);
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
        public void StreamContinuous3DBreath(float dt, int bCode, float scale, float baseVx, float baseVy, PointF? aimTarget)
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

        public void SpawnBreathBurst(int bCode, float scale, float baseVx, float baseVy, int count)
        {
            _muzzleFlashHeat = 1.0f;
            if (SleepBlend < 0.35f) _roarLiftBlend = 1.0f;
            SpawnVolumetricBreathInternal(bCode, scale, baseVx, baseVy, count, null, 0f);
        }

        public float LastBreathAimRad { get { return _lastBreathAimRad; } }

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
            float headRad = GetVisualHeadAngleDeg() * (float)(Math.PI / 180.0);
            float perpUpX = (float)Math.Sin(headRad) * FacingSign;
            float perpUpY = -(float)Math.Cos(headRad) * FacingSign;
            mx = Jx[0] + (float)Math.Cos(headRad) * (64f * hs) - perpUpX * (38.5f * hs);
            my = Jy[0] + (float)Math.Sin(headRad) * (64f * hs) - perpUpY * (38.5f * hs);
        }

        private void UpdateLiveBreathAim(float scale, PointF? aimTarget)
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
                    if (localBeamDeg < -72f) localBeamDeg = -72f;
                    if (localBeamDeg > 34f) localBeamDeg = 34f;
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

            // Few, long-lived channels instead of a new random zigzag every frame.
            if ((bCode == 4 || bCode == 5) && _animTime >= _nextBoltTime && Particles.Count < 325)
            {
                Particle3D bolt = BuildFractalLightningParticle(mx, my, aimRad, targetDist, vfxScale, bCode == 5);
                Particles.Add(bolt);
                _nextBoltTime = _animTime + (bCode == 4 ? 0.11 : 0.20) + _rng.NextDouble() * 0.06;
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
            float spread = ((float)_rng.NextDouble() - 0.5f) * 0.16f;
            PointF from = new PointF(mx, my);
            PointF to = new PointF(
                mx + (float)Math.Cos(aimRad + spread) * reach,
                my + (float)Math.Sin(aimRad + spread) * reach);

            Particle3D p = new Particle3D();
            p.X = mx;
            p.Y = my;
            p.IsBreath = true;
            p.IsLightningBolt = true;
            p.MainColor = cosmicGold ? Color.FromArgb(255, 190, 70) : Color.FromArgb(138, 84, 255);
            p.SubColor = cosmicGold ? Color.FromArgb(255, 240, 180) : Color.FromArgb(196, 206, 255);
            p.Size = scale;
            p.Bolt = new LightningChannel(_rng, from, to, 4.4f * scale, p.MainColor, p.SubColor, 2, false);
            p.MaxLife = p.Life = p.Bolt.Duration;
            return p;
        }

        private PremulTextureBuffer GetMipBodyTexture(int paletteIdx, Bitmap stripBmp, float texScale)
        {
            // Quantize scale to 4% steps so HighQualityBicubic pre-filtered mipmap matches 1:1 screen pixel density!
            int qStep = Math.Max(4, Math.Min(50, (int)Math.Round(texScale * 25f)));
            float qScale = qStep / 25f;
            int mw = Math.Max(64, (int)Math.Round(stripBmp.Width * qScale));
            int mh = Math.Max(16, (int)Math.Round(stripBmp.Height * qScale));

            long key = ((long)paletteIdx << 32) | ((long)mw << 16) | (uint)mh;
            PremulTextureBuffer buf;
            if (_bodyMipCache.TryGetValue(key, out buf)) return buf;

            if (_bodyMipCache.Count > 36) _bodyMipCache.Clear();
            Bitmap scaled = _scaleCache.Get(stripBmp, mw, mh);
            buf = new PremulTextureBuffer(scaled);
            _bodyMipCache[key] = buf;
            return buf;
        }

        // Starts an empty mesh layer of the given size.
        protected void BeginMeshLayer(int w, int h)
        {
            EnsureMeshLayerSize(w, h);
            ClearPart(_meshPixels, w, _meshUsed);
            _meshUsed = Rectangle.Empty;
            _triangleCount = 0;
        }

        private static void ClearPart(int[] pixels, int width, Rectangle used)
        {
            for (int y = used.Top; y < used.Bottom; y++) Array.Clear(pixels, y * width + used.Left, used.Width);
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
        private void RenderSeamlessBodyAndTailMesh(Graphics g, int winX, int winY, int viewW, int viewH, int paletteIdx, Bitmap stripBmp, float scale, int jointCount)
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

            PremulTextureBuffer tex = GetMipBodyTexture(paletteIdx, stripBmp, texScale);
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

            CompositeMeshLayer(g);
        }

        // Composite the used part of the premultiplied buffer 1:1 onto Graphics g, straight from its memory.
        protected void CompositeMeshLayer(Graphics g)
        {
            Rectangle rc = _meshUsed;
            if (rc.IsEmpty) return;
            if (Target != null && Target.Width == _meshW && Target.Height == _meshH)
            {
                Target.Add(rc.Top, rc.Bottom, delegate(int from, int to)
                {
                    FillTriangleRows(from, to);
                    Target.BlendRows(_meshPixels, rc, from, to, true);
                });
                _meshUsed = Rectangle.Empty;
                return;
            }
            FrameWork.Rows(rc.Top, rc.Bottom, rc.Width * 4, FillTriangleRows);
            GCHandle pin = GCHandle.Alloc(_meshPixels, GCHandleType.Pinned);
            try
            {
                using (Bitmap layer = new Bitmap(_meshW, _meshH, _meshW * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject()))
                {
                    GraphicsState saved = g.Save();
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.SetClip(rc, CombineMode.Intersect);
                    g.DrawImageUnscaled(layer, 0, 0);
                    g.Restore(saved);
                }
            }
            finally
            {
                pin.Free();
            }
        }

        // Narrows [from, to] to the pixels of a row where start + step * n >= 0 can hold (one pixel of slack on each side).
        private static void ClipSpan(float start, float step, ref int from, ref int to)
        {
            if (step > 1e-7f) from = Math.Max(from, (int)Math.Max(-1f, Math.Floor(-start / step)) - 1);
            else if (step < -1e-7f) to = Math.Min(to, (int)Math.Min(1e6f, Math.Ceiling(-start / step)) + 1);
            else if (start < 0f) to = -1;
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
        private void FillTriangleRows(int from, int to)
        {
            for (int i = 0; i < _triangleCount; i++)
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
                    ClipSpan(w1 + 0.0005f, t.W1X, ref from, ref to);
                    ClipSpan(w2 + 0.0005f, t.W2X, ref from, ref to);
                    ClipSpan(1.0005f - w1 - w2, -t.W1X - t.W2X, ref from, ref to);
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
                    ClipSpan(w1, t.W1X, ref from, ref to);
                    ClipSpan(w2, t.W2X, ref from, ref to);
                    ClipSpan(1.0f - w1 - w2, -t.W1X - t.W2X, ref from, ref to);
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

        // =====================================================================
        // FULL 4K HIGH-QUALITY BICUBIC DRAGON & EQUIPMENT COMPOSITOR
        // =====================================================================
        public virtual void RenderDragon(
            Graphics g, int winX, int winY, int clipW, int clipH,
            RealmInfo realm, DragonVisualLoadout gear, float scale, int jointCount,
            float speed, bool forceEyesClosed, float comboHeat)
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            DragonStage stage = DragonCatalog.Get(_dragonStar);
            float hs = GetHeadScale(scale);
            int effHat = (gear.HatCode > 0) ? gear.HatCode : (UseStarRegaliaDefaults ? stage.NaturalHatCode : 0);
            int effArmor = (gear.ArmorCode > 0) ? gear.ArmorCode : (UseStarRegaliaDefaults ? stage.NaturalArmorCode : 0);
            int effRobe = (gear.RobeCode > 0) ? gear.RobeCode : ((UseStarRegaliaDefaults && _dragonStar >= 5) ? 2 : 0);
            int effClaw = (gear.ClawCode > 0) ? gear.ClawCode : (UseStarRegaliaDefaults ? (_dragonStar >= 5 ? 4 : (_dragonStar >= 3 ? 1 : 0)) : 0);
            int effEye = (gear.EyeCode > 0) ? gear.EyeCode : ((UseStarRegaliaDefaults && _dragonStar >= 5) ? 1 : 0);
            bool hasHalo = (UseStarRegaliaDefaults ? (stage.HaloTier >= 1) : (realm.RealmIndex >= 3)) || effHat == 4;
            bool sunGodHalo = (UseStarRegaliaDefaults && stage.HaloTier >= 2) || effHat == 4;
            int orbitPearls = UseStarRegaliaDefaults ? stage.OrbitPearls : (realm.RealmIndex >= 7 ? 3 : (realm.RealmIndex >= 5 ? 2 : 0));
            bool showJawPearl = UseStarRegaliaDefaults ? stage.HasJawPearl : (realm.RealmIndex >= 3);

            int pal = Math.Max(0, Math.Min(8, gear.PaletteIdx));
            DragonPaletteSprites sprites = _assets.Palettes[pal];
            bool eyesClosed = forceEyesClosed || (SleepBlend > 0.45f) || (_blinkActiveTimer > 0f);

            // 0. Star Evolution Golden Breakthrough Aura
            if (_dragonEvolveGlow > 0.01f)
            {
                float er = 145f * Math.Max(0.65f, scale) * (1.45f - 0.35f * _dragonEvolveGlow);
                float ecx = Jx[Math.Min(jointCount - 1, 3)] - winX;
                float ecy = Jy[Math.Min(jointCount - 1, 3)] - winY;
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(ecx - er, ecy - er, er * 2f, er * 2f);
                    using (PathGradientBrush pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = Color.FromArgb((int)(225 * _dragonEvolveGlow), 255, 248, 205);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, realm.PrimaryColor) };
                        g.FillPath(pgb, gp);
                    }
                }
            }

            // 1. Sacred 3D Halo behind Head
            if (hasHalo)
            {
                DrawSacred3DHalo(g, Jx[0] - winX, Jy[0] - winY, realm, hs, sunGodHalo);
            }

            // 2. Back-pass Long Bào Ribbon
            if (effRobe > 0)
            {
                DrawImperialDragonRobe(g, winX, winY, jointCount, scale, effRobe, false);
            }

            // 3. Back Orbiting Pearls
            if (orbitPearls > 0)
            {
                DrawOrbitingDragonPearls(g, winX, winY, realm, scale, orbitPearls, false);
            }

            // 4. Far-side 3D Legs (anatomically placed behind chest mane & at rear hips!)
            int frontLegIdx = Math.Min(jointCount - 3, Math.Max(4, (int)(jointCount * 0.26f)));
            int hindLegIdx = Math.Min(jointCount - 3, Math.Max(frontLegIdx + 4, (int)(jointCount * 0.66f)));
            float legStarMult = UseStarRegaliaDefaults ? (0.88f + 0.03f * _dragonStar) : 1.0f;
            float tuckAngle = Math.Min(28f, speed * 0.045f) * (1.0f - PerchBlend) + SleepBlend * 18f;
            float legPaddle = (float)Math.Sin(_animTime * 6.5) * (5f + Math.Min(10f, speed * 0.02f)) * (1.0f - SleepBlend * 0.85f);

            DrawDragonLegWithGear(g, sprites.LegFar, winX, winY, frontLegIdx, scale * 0.86f * legStarMult, tuckAngle - legPaddle, true, effArmor, effClaw);
            DrawDragonLegWithGear(g, sprites.LegFar, winX, winY, hindLegIdx, scale * 0.78f * legStarMult, tuckAngle + legPaddle + 6f, true, effArmor, effClaw);

            // 5. WATERTIGHT SEAMLESS 3D BODY + FLAME TAIL PLUME MESH!
            RenderSeamlessBodyAndTailMesh(g, winX, winY, clipW, clipH, pal, sprites.BodyStrip, scale, jointCount);

            // 6. Dorsal Spine Armor Plates (when Armor is equipped or awakened at 5★)
            if (effArmor >= 1 && effArmor <= 4 && _assets.Armors[effArmor] != null)
            {
                for (int i = 3; i < jointCount - 6; i += 5)
                {
                    float u = (float)i / (float)(jointCount - 1);
                    float plateDim = 36f * scale * (1.0f - u * 0.35f);
                    float sRad = Jang[i] * (float)(Math.PI / 180.0);
                    float upX = (float)Math.Sin(sRad) * FacingSign;
                    float upY = -(float)Math.Cos(sRad) * FacingSign;
                    DrawCenteredSpriteHq(
                        g, _assets.Armors[effArmor],
                        (Jx[i] - winX) + upX * (15f * scale),
                        (Jy[i] - winY) + upY * (15f * scale),
                        Jang[i], plateDim, plateDim * FacingSign);
                }
            }

            // 7. Front-pass Long Bào Ribbon
            if (effRobe > 0)
            {
                DrawImperialDragonRobe(g, winX, winY, jointCount, scale, effRobe, true);
            }

            // 8. Near-side 3D Legs + Pauldrons + Claws
            DrawDragonLegWithGear(g, sprites.Leg, winX, winY, Math.Min(jointCount - 2, frontLegIdx + 1), scale * 0.94f * legStarMult, tuckAngle + legPaddle, false, effArmor, effClaw);
            DrawDragonLegWithGear(g, sprites.Leg, winX, winY, Math.Min(jointCount - 2, hindLegIdx + 1), scale * 0.86f * legStarMult, tuckAngle - legPaddle + 5f, false, effArmor, effClaw);

            // 9. Back Whisker
            DrawEquippedWhisker(g, _w1x, _w1y, winX, winY, realm, scale, gear.WhiskerCode, 0.72f);

            // 10. HD 3D Sculpted Dragon Head (3 States: Sleeping Closed-Eyes+Mouth | Calm Closed Mouth | Wide-Open Roaring Fire-Breathing Jaw!)
            bool isRoaringFire = !eyesClosed && (_muzzleFlashHeat > 0.14f);
            Bitmap headBmp = eyesClosed
                ? sprites.HeadSleep
                : (isRoaringFire && sprites.HeadRoar != null ? sprites.HeadRoar : sprites.HeadAwake);

            float roarTremor = isRoaringFire ? ((float)Math.Sin(_animTime * 48.0) * 1.4f * FacingSign) : 0.0f;
            float drawHeadDeg = GetVisualHeadAngleDeg() + roarTremor;
            float headRad = drawHeadDeg * (float)(Math.PI / 180.0);
            float headW = headBmp.Width * 0.415f * hs;
            float headH = headBmp.Height * 0.415f * hs;
            float perpUpX = (float)Math.Sin(headRad) * FacingSign;
            float perpUpY = -(float)Math.Cos(headRad) * FacingSign;
            // Invariant neck-socket projection: pins neck socket pixel (162, 232) to (Jx[0], Jy[0]) at EVERY head lift angle & Star ratio!
            float headCx = (Jx[0] - winX) + (float)Math.Cos(headRad) * (20f * hs) + perpUpX * (8.5f * hs);
            float headCy = (Jy[0] - winY) + (float)Math.Sin(headRad) * (20f * hs) + perpUpY * (8.5f * hs);

            DrawCenteredSpriteHq(g, headBmp, headCx, headCy, drawHeadDeg, headW, headH * FacingSign);

            // 11. 3D Crown / Helmet (tilts seamlessly upward with the roaring head!)
            if (effHat >= 1 && effHat <= 4 && _assets.Hats[effHat] != null)
            {
                Bitmap hatBmp = _assets.Hats[effHat];
                int hPx = Math.Max(8, (int)Math.Round(54f * hs));
                Bitmap hatPre = _scaleCache.Get(hatBmp, hPx, hPx);
                float hatX = headCx + (float)Math.Cos(headRad) * (6f * hs) + perpUpX * (33f * hs);
                float hatY = headCy + (float)Math.Sin(headRad) * (6f * hs) + perpUpY * (33f * hs);
                float hatRot = (FacingSign >= 0f) ? drawHeadDeg : (drawHeadDeg - 180f);
                GraphicsState hst = g.Save();
                g.TranslateTransform(hatX, hatY);
                g.RotateTransform(hatRot);
                DrawScaledSprite(g, hatPre, -hPx * 0.5f, -hPx * 0.5f);
                g.Restore(hst);
            }

            // 12. Glowing Eyes & Eye Light Trail
            if (!eyesClosed && (effEye > 0 || comboHeat > 0.2f))
            {
                DrawEquippedEyeGlow(g, winX, winY, headRad, perpUpX, perpUpY, hs, effEye, realm, speed, comboHeat);
            }

            // 13. Front Whisker
            DrawEquippedWhisker(g, _w2x, _w2y, winX, winY, realm, scale, gear.WhiskerCode, 1.0f);

            // 14. Floating Dragon Pearl below the lower jaw (3★+) & Front Orbiting Pearls (4★..5★)
            if (showJawPearl && SleepBlend < 0.6f)
            {
                BeforeInk(g);
                float pearlDrop = (44f + _roarLiftBlend * 14f) * hs;
                float px = (Jx[0] - winX) + (float)Math.Cos(headRad) * (66f * hs) - perpUpX * pearlDrop;
                float py = (Jy[0] - winY) + (float)Math.Sin(headRad) * (66f * hs) - perpUpY * pearlDrop
                         + (float)Math.Sin(_animTime * 4.2) * 4f * scale;
                DrawGlowing3DPearl(g, px, py, 8.8f * scale, realm.GlowColor, realm.PrimaryColor);
            }
            if (orbitPearls > 0)
            {
                DrawOrbitingDragonPearls(g, winX, winY, realm, scale, orbitPearls, true);
            }

            // 15. HDR 3D Volumetric Breath Weapons, Muzzle Glow, Fractal Lightning & Sleep Zzz!
            RenderHdrVolumetricBreathAndParticles(g, winX, winY, clipW, clipH, gear.BreathCode, scale);
        }

        private void DrawCenteredSpriteHq(Graphics g, Bitmap src, float cx, float cy, float angleDeg, float drawW, float drawH)
        {
            bool flipY = false;
            if (drawH < 0f)
            {
                flipY = true;
                drawH = -drawH;
            }
            int pw = Math.Max(4, (int)Math.Round(drawW));
            int ph = Math.Max(4, (int)Math.Round(drawH));
            Bitmap pre = _scaleCache.Get(src, pw, ph);

            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(angleDeg);
            if (flipY) g.ScaleTransform(1.0f, -1.0f);
            DrawScaledSprite(g, pre, -pw * 0.5f, -ph * 0.5f);
            g.Restore(st);
        }

        // Call before drawing with g: everything added to the surface so far has to be there first.
        protected void BeforeInk(Graphics g)
        {
            if (Target != null) Target.Finish(g);
        }

        // Draws a picture that already has its final size through g's current move, turn and mirror.
        private void DrawScaledSprite(Graphics g, Bitmap pre, float left, float top)
        {
            if (Target == null)
            {
                g.DrawImage(pre, left, top, pre.Width, pre.Height);
                return;
            }
            using (Matrix m = g.Transform)
                Target.DrawSprite(_spriteTextures.GetValue(pre, ReadTexture), m, left, top);
        }

        private static PremulTextureBuffer ReadTexture(Bitmap picture)
        {
            return new PremulTextureBuffer(picture);
        }

        private void DrawDragonLegWithGear(
            Graphics g, Bitmap legBmp, int winX, int winY, int jointIdx,
            float scale, float swingDeg, bool isFarLeg, int armorCode, int clawCode)
        {
            float jx = Jx[jointIdx] - winX;
            float jy = Jy[jointIdx] - winY;
            float bodyRad = Jang[jointIdx] * (float)(Math.PI / 180.0);
            float downX = -(float)Math.Sin(bodyRad) * FacingSign;
            float downY = (float)Math.Cos(bodyRad) * FacingSign;

            float sx = jx + downX * (11f * scale) + (isFarLeg ? 5f * FacingSign : -3f * FacingSign);
            float sy = jy + downY * (11f * scale) + (isFarLeg ? -3f : 3f);

            // legBmp is 270px HD master (0.312f * 270 = 84px at scale=1.0)
            int legW = Math.Max(6, (int)Math.Round(legBmp.Width * 0.312f * scale));
            int legH = Math.Max(6, (int)Math.Round(legBmp.Height * 0.312f * scale));
            Bitmap legPre = _scaleCache.Get(legBmp, legW, legH);

            GraphicsState st = g.Save();
            g.TranslateTransform(sx, sy);
            g.ScaleTransform(FacingSign, 1.0f);
            g.RotateTransform(swingDeg);

            DrawScaledSprite(g, legPre, -legW * 0.34f, -legH * 0.22f);

            if (clawCode > 0)
            {
                BeforeInk(g);
                float cx = legW * 0.40f;
                float cy = legH * 0.55f;
                float cr = (11f + (float)Math.Sin(_animTime * 7.0 + jointIdx) * 2.2f) * scale;
                Color cMain, cCore;
                switch (clawCode)
                {
                    case 1: cMain = Color.FromArgb(255, 75, 20);  cCore = Color.FromArgb(255, 230, 110); break;
                    case 2: cMain = Color.FromArgb(75, 225, 255); cCore = Color.FromArgb(235, 252, 255); break;
                    case 3: cMain = Color.FromArgb(190, 90, 255); cCore = Color.FromArgb(140, 245, 255); break;
                    default: cMain = Color.FromArgb(255, 210, 55); cCore = Color.FromArgb(255, 252, 210); break;
                }
                int aMult = isFarLeg ? 115 : 185;
                using (SolidBrush bAura = new SolidBrush(Color.FromArgb(aMult / 2, cMain)))
                using (SolidBrush bCore = new SolidBrush(Color.FromArgb(aMult, cCore)))
                {
                    g.FillEllipse(bAura, cx - cr * 1.4f, cy - cr * 1.4f, cr * 2.8f, cr * 2.8f);
                    if (clawCode >= 3)
                        g.FillEllipse(bCore, cx - cr * 0.52f, cy - cr * 0.52f, cr * 1.04f, cr * 1.04f);
                }
            }

            if (!isFarLeg && armorCode >= 1 && armorCode <= 4 && _assets.Armors[armorCode] != null)
            {
                int pDim = Math.Max(6, (int)Math.Round(42f * scale));
                Bitmap armPre = _scaleCache.Get(_assets.Armors[armorCode], pDim, pDim);
                DrawScaledSprite(g, armPre, -pDim * 0.52f, -pDim * 0.48f);
                if (armorCode == 3 && SleepBlend < 0.4f)
                {
                    BeforeInk(g);
                    using (Pen pBolt = new Pen(Color.FromArgb(190, 155, 245, 255), 1.5f * scale))
                    {
                        float j1 = ((float)_rng.NextDouble() - 0.5f) * 14f * scale;
                        float j2 = ((float)_rng.NextDouble() - 0.5f) * 14f * scale;
                        g.DrawLines(pBolt, new PointF[]
                        {
                            new PointF(0, 0),
                            new PointF(legW * 0.2f + j1, legH * 0.25f + j2),
                            new PointF(legW * 0.38f, legH * 0.50f)
                        });
                    }
                }
            }

            g.Restore(st);
        }

        private void DrawImperialDragonRobe(Graphics g, int winX, int winY, int jointCount, float scale, int robeCode, bool frontPass)
        {
            BeforeInk(g);
            Color silkMain, goldTrim;
            switch (robeCode)
            {
                case 1: silkMain = Color.FromArgb(215, 225, 38, 42);  goldTrim = Color.FromArgb(235, 255, 215, 85); break;
                case 2: silkMain = Color.FromArgb(225, 242, 178, 24); goldTrim = Color.FromArgb(245, 255, 248, 175); break;
                case 3: silkMain = Color.FromArgb(210, 32, 205, 155); goldTrim = Color.FromArgb(235, 215, 255, 235); break;
                default: silkMain = Color.FromArgb(220, 138, 48, 225); goldTrim = Color.FromArgb(245, 135, 240, 255); break;
            }

            int count = Math.Min(jointCount - 2, 24);
            if (count < 6) return;

            PointF[] ribbonPts = new PointF[count];
            float phaseSign = frontPass ? 1.0f : -1.0f;

            for (int i = 0; i < count; i++)
            {
                int jIdx = Math.Min(jointCount - 1, i + 2);
                float rad = Jang[jIdx] * (float)(Math.PI / 180.0);
                float nx = (float)Math.Sin(rad) * FacingSign;
                float ny = -(float)Math.Cos(rad) * FacingSign;
                float arch = (i < 7)
                    ? (float)Math.Sin((i / 6.0) * Math.PI) * 32f * phaseSign
                    : (float)Math.Sin(i * 0.42 - _animTime * 5.8 + (frontPass ? 0 : Math.PI)) * 22f;

                ribbonPts[i] = new PointF((Jx[jIdx] - winX) + nx * arch * scale, (Jy[jIdx] - winY) + ny * arch * scale);
            }

            using (Pen pSilk = new Pen(silkMain, (frontPass ? 9.5f : 7.5f) * scale))
            using (Pen pTrim = new Pen(goldTrim, 2.0f * scale))
            {
                pSilk.StartCap = LineCap.Round;
                pSilk.EndCap = LineCap.Triangle;
                pTrim.StartCap = LineCap.Round;
                pTrim.EndCap = LineCap.Triangle;
                g.DrawCurve(pSilk, ribbonPts, 0.5f);
                g.DrawCurve(pTrim, ribbonPts, 0.5f);
            }
        }

        private void DrawEquippedEyeGlow(
            Graphics g, int winX, int winY, float headRad, float perpUpX, float perpUpY,
            float scale, int eyeCode, RealmInfo realm, float speed, float comboHeat)
        {
            BeforeInk(g);
            Color eyeCol;
            switch (eyeCode)
            {
                case 1: eyeCol = Color.FromArgb(255, 85, 25); break;
                case 2: eyeCol = Color.FromArgb(75, 235, 255); break;
                case 3: eyeCol = Color.FromArgb(205, 95, 255); break;
                case 4: eyeCol = ColorFromHsv((float)((_animTime * 160.0) % 360.0), 0.85f, 1.0f); break;
                default: eyeCol = realm.GlowColor; break;
            }

            float ex = (Jx[0] - winX) + (float)Math.Cos(headRad) * (27f * scale) + perpUpX * (8f * scale);
            float ey = (Jy[0] - winY) + (float)Math.Sin(headRad) * (27f * scale) + perpUpY * (8f * scale);

            if (eyeCode > 0 && _eyeTrailCount >= 4 && speed > 55f)
            {
                for (int i = 0; i < _eyeTrailCount - 1; i++)
                {
                    float t = 1.0f - (float)i / _eyeTrailCount;
                    int ta = (int)(175 * t * t);
                    using (Pen tp = new Pen(Color.FromArgb(ta, eyeCol), (4.5f * t + 1f) * scale))
                    {
                        tp.StartCap = LineCap.Round;
                        tp.EndCap = LineCap.Round;
                        g.DrawLine(tp, _eyeTrail[i].X - winX, _eyeTrail[i].Y - winY, _eyeTrail[i + 1].X - winX, _eyeTrail[i + 1].Y - winY);
                    }
                }
            }

            float er = (8.5f + comboHeat * 6f) * scale;
            using (SolidBrush bOuter = new SolidBrush(Color.FromArgb(125, eyeCol)))
            using (SolidBrush bCore = new SolidBrush(Color.FromArgb(235, 255, 252, 220)))
            {
                g.FillEllipse(bOuter, ex - er, ey - er, er * 2f, er * 2f);
                if (eyeCode > 0)
                {
                    float cr = 2.8f * scale;
                    g.FillEllipse(bCore, ex - cr, ey - cr, cr * 2f, cr * 2f);
                }
            }
        }

        private void DrawEquippedWhisker(
            Graphics g, float[] wx, float[] wy, int winX, int winY,
            RealmInfo realm, float scale, int whiskCode, float alphaScale)
        {
            BeforeInk(g);
            Color cGlow, cCore;
            switch (whiskCode)
            {
                case 1: cGlow = Color.FromArgb(255, 75, 20);  cCore = Color.FromArgb(255, 235, 130); break;
                case 2: cGlow = Color.FromArgb(45, 235, 175); cCore = Color.FromArgb(205, 255, 235); break;
                case 3: cGlow = Color.FromArgb(95, 220, 255); cCore = Color.FromArgb(240, 250, 255); break;
                case 4: cGlow = ColorFromHsv((float)((_animTime * 130.0) % 360.0), 0.8f, 1.0f); cCore = Color.FromArgb(255, 248, 220); break;
                default: cGlow = realm.GlowColor; cCore = Color.FromArgb(255, 232, 155); break;
            }

            PointF[] pts = new PointF[WhiskerNodes];
            for (int i = 0; i < WhiskerNodes; i++)
            {
                float jx = 0f, jy = 0f;
                if (whiskCode == 3 && i > 0 && SleepBlend < 0.5f)
                {
                    jx = ((float)_rng.NextDouble() - 0.5f) * 6.5f * scale;
                    jy = ((float)_rng.NextDouble() - 0.5f) * 6.5f * scale;
                }
                pts[i] = new PointF(wx[i] - winX + jx, wy[i] - winY + jy);
            }

            int aGlow = Math.Min(255, (int)((115 + (whiskCode > 0 ? 65 : 0)) * alphaScale));
            int aCore = Math.Min(255, (int)(235 * alphaScale));
            using (Pen pGlow = new Pen(Color.FromArgb(aGlow, cGlow), (whiskCode > 0 ? 5.2f : 4.0f) * scale))
            using (Pen pCore = new Pen(Color.FromArgb(aCore, cCore), 1.9f * scale))
            {
                pGlow.StartCap = LineCap.Round;
                pGlow.EndCap = LineCap.Triangle;
                pCore.StartCap = LineCap.Round;
                pCore.EndCap = LineCap.Triangle;
                if (whiskCode == 3) { g.DrawLines(pGlow, pts); g.DrawLines(pCore, pts); }
                else { g.DrawCurve(pGlow, pts, 0.45f); g.DrawCurve(pCore, pts, 0.45f); }
            }
        }

        private void DrawSacred3DHalo(Graphics g, float hx, float hy, RealmInfo realm, float scale, bool sunGod)
        {
            BeforeInk(g);
            GraphicsState st = g.Save();
            g.TranslateTransform(hx - FacingSign * 14f * scale, hy - 8f * scale);
            g.RotateTransform(GetVisualHeadAngleDeg() * 0.3f);
            g.ScaleTransform(0.46f, 1.0f);
            float r = (55f + (sunGod ? 14f : 0f)) * scale;
            float rot = (float)(_animTime * 60.0);

            Color haloCol = sunGod ? Color.FromArgb(255, 220, 85) : realm.GlowColor;
            using (Pen pOuter = new Pen(Color.FromArgb(130, haloCol), 3.4f * scale))
            using (Pen pDash = new Pen(Color.FromArgb(215, 255, 240, 150), 2.1f * scale))
            {
                pDash.DashStyle = DashStyle.DashDot;
                g.DrawEllipse(pOuter, -r, -r, r * 2f, r * 2f);
                g.RotateTransform(rot);
                g.DrawEllipse(pDash, -r * 0.84f, -r * 0.84f, r * 1.68f, r * 1.68f);
            }
            g.Restore(st);
        }

        private void DrawOrbitingDragonPearls(Graphics g, int winX, int winY, RealmInfo realm, float scale, int orbCount, bool frontPass)
        {
            if (orbCount <= 0) return;
            BeforeInk(g);
            float cx = Jx[3] - winX;
            float cy = Jy[3] - winY;
            for (int k = 0; k < orbCount; k++)
            {
                double ph = _animTime * 2.6 + k * (Math.PI * 2.0 / orbCount);
                float z = (float)Math.Sin(ph);
                if (frontPass && z < 0f) continue;
                if (!frontPass && z >= 0f) continue;

                float ox = cx + (float)Math.Cos(ph) * 22f * scale;
                float oy = cy + (float)Math.Sin(ph) * 30f * scale;
                DrawGlowing3DPearl(g, ox, oy, (6.5f + z * 1.8f) * scale, realm.GlowColor, Color.FromArgb(255, 250, 210));
            }
        }

        private static void DrawGlowing3DPearl(Graphics g, float x, float y, float r, Color glowCol, Color coreCol)
        {
            if (r < 2f) return;
            using (SolidBrush bAura = new SolidBrush(Color.FromArgb(75, glowCol)))
            using (SolidBrush bMid = new SolidBrush(Color.FromArgb(190, glowCol)))
            using (SolidBrush bCore = new SolidBrush(Color.FromArgb(250, coreCol)))
            using (SolidBrush bSpec = new SolidBrush(Color.FromArgb(245, 255, 255, 255)))
            {
                g.FillEllipse(bAura, x - r * 2.0f, y - r * 2.0f, r * 4.0f, r * 4.0f);
                g.FillEllipse(bMid, x - r, y - r, r * 2f, r * 2f);
                g.FillEllipse(bCore, x - r * 0.68f, y - r * 0.68f, r * 1.36f, r * 1.36f);
                g.FillEllipse(bSpec, x - r * 0.38f, y - r * 0.42f, r * 0.45f, r * 0.45f);
            }
        }

        private void EnsureVfxLayerSize(int w, int h)
        {
            if (_vfxPixels != null && _vfxW == w && _vfxH == h) return;
            if (_vfxLayer != null) _vfxLayer.Dispose();
            _vfxLayer = null;
            _vfxW = w;
            _vfxH = h;
            _vfxPixels = new int[w * h];
            _vfxUsed = Rectangle.Empty;
        }

        private int GetPrimaryBreathSpriteIdx(int bCode, int variant)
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

        protected void RenderHdrVolumetricBreathAndParticles(Graphics g, int winX, int winY, int clipW, int clipH, int activeBreathCode, float scale)
        {
            bool hasActiveBeam = (_muzzleFlashHeat > 0.08f && SleepBlend < 0.3f);
            bool hasVolumetric = hasActiveBeam;
            if (!hasVolumetric)
            {
                for (int i = 0; i < Particles.Count; i++)
                {
                    if (Particles[i].VfxSpriteIdx >= 0) { hasVolumetric = true; break; }
                }
            }

            if (hasVolumetric)
            {
                EnsureVfxLayerSize(clipW, clipH);
                // Everything the last frame drew lies inside _vfxUsed, so clearing that leaves no ghost trails.
                ClearPart(_vfxPixels, clipW, _vfxUsed);
                _vfxUsed = Rectangle.Empty;
                _flames.Clear();

                float vfxScale = Math.Max(0.62f, scale);

                // 1. CONTINUOUS JAW-LOCKED CORE 3D FLAME JET CONE (100% attached to wide-open roaring mouth even during fast 2,500 px/s mouse drags!)
                if (hasActiveBeam)
                {
                    float mxWorld, myWorld;
                    GetOpenJawsMouthWorldPos(scale, out mxWorld, out myWorld);
                    float mx = mxWorld - winX;
                    float my = myWorld - winY;

                    float aimRad = _lastBreathAimRad;
                    float cosA = (float)Math.Cos(aimRad);
                    float sinA = (float)Math.Sin(aimRad);
                    float coreLen = Math.Min(_lastBreathReach * 0.92f, 195f * vfxScale);

                    int coreTongues = 6;
                    for (int k = 0; k < coreTongues; k++)
                    {
                        // Conveyor-belt scrolling phase (0 -> 1) shooting continuously out of the wide-open roaring throat!
                        float scroll = (float)((_animTime * 5.8 + (double)k / coreTongues) % 1.0);
                        float dist = (14f * vfxScale) + scroll * coreLen;
                        float waveLat = (float)Math.Sin(_animTime * 22.0 + k * 2.1) * (4.5f * scroll * vfxScale);

                        float tx = mx + cosA * dist - sinA * waveLat;
                        float ty = my + sinA * dist + cosA * waveLat;

                        float coneH = (22f + scroll * 38f) * vfxScale;
                        float coneW = coneH * (1.75f + scroll * 0.35f);
                        float env = (float)Math.Sin(Math.Pow(scroll, 0.65) * Math.PI);
                        int intensity = (int)(245f * env * _muzzleFlashHeat);
                        if (intensity > 5)
                        {
                            int spIdx = GetPrimaryBreathSpriteIdx(activeBreathCode, k);
                            PremulTextureBuffer cbuf = _breathVfxBufs[spIdx];
                            if (cbuf != null)
                            {
                                BlitAdditiveRotatedSprite(cbuf, tx, ty, coneW, coneH, aimRad + waveLat * 0.012f, intensity, clipW, clipH);
                            }
                        }
                    }
                }

                // 2. Free-Billowing Turbulent 3D Volumetric Flame Tongues & Spinning 3D Ice Spears!
                for (int i = 0; i < Particles.Count; i++)
                {
                    Particle3D p = Particles[i];
                    if (p.VfxSpriteIdx < 0 || p.VfxSpriteIdx >= 8) continue;
                    PremulTextureBuffer vbuf = _breathVfxBufs[p.VfxSpriteIdx];
                    if (vbuf == null) continue;

                    float t = Math.Max(0f, Math.Min(1f, p.Life / p.MaxLife));
                    float fade = (t > 0.84f) ? ((1.0f - t) / 0.16f * 0.65f + 0.35f) : (float)Math.Pow(t / 0.84f, 0.78);
                    int intensity256 = Math.Max(0, Math.Min(265, (int)(fade * (p.IsIceShard ? 250f : 220f))));
                    if (intensity256 <= 3) continue;

                    BlitAdditiveRotatedSprite(
                        vbuf,
                        p.X - winX, p.Y - winY,
                        p.Size * p.Stretch, p.Size,
                        p.AngleRad, intensity256,
                        clipW, clipH);
                }

                Rectangle fire = _vfxUsed;
                if (Target != null && Target.Width == clipW && Target.Height == clipH)
                {
                    Target.Add(fire.Top, fire.Bottom, delegate(int from, int to)
                    {
                        FillAllFlameRows(from, to);
                        Target.BlendRows(_vfxPixels, fire, from, to, true);
                    });
                    _vfxUsed = Rectangle.Empty;
                }
                else
                {
                    FrameWork.Rows(fire.Top, fire.Bottom, fire.Width * 4, FillAllFlameRows);
                    DrawFlameLayer(g, clipW, clipH);
                }
            }
            BeforeInk(g);

            // Pass B: Incandescent Roaring Throat Illumination Glow right inside the wide-open jaws!
            if (_muzzleFlashHeat > 0.05f && SleepBlend < 0.3f)
            {
                float mxW, myW;
                GetOpenJawsMouthWorldPos(scale, out mxW, out myW);
                float mx = mxW - winX;
                float my = myW - winY;

                Color mCol;
                switch (activeBreathCode)
                {
                    case 2: mCol = Color.FromArgb(95, 225, 255); break;
                    case 3: mCol = Color.FromArgb(45, 245, 175); break;
                    case 4: mCol = Color.FromArgb(195, 95, 255); break;
                    case 5: mCol = Color.FromArgb(255, 225, 120); break;
                    default: mCol = Color.FromArgb(255, 130, 30); break;
                }
                float vfxScale = Math.Max(0.62f, scale);
                float mr = (22f + (float)Math.Sin(_animTime * 40.0) * 3.5f) * vfxScale * _muzzleFlashHeat;
                int ma = (int)(185 * _muzzleFlashHeat);
                using (SolidBrush bOuter = new SolidBrush(Color.FromArgb(ma / 2, mCol)))
                using (SolidBrush bCore = new SolidBrush(Color.FromArgb(Math.Min(255, ma + 50), 255, 252, 225)))
                {
                    g.FillEllipse(bOuter, mx - mr, my - mr, mr * 2f, mr * 2f);
                    float cr = mr * 0.38f;
                    g.FillEllipse(bCore, mx - cr, my - cr, cr * 2f, cr * 2f);
                }
            }

            // Pass C: Crisp Vector HDR Fractal Lightning Bolts, Motion-Streaked Cinder Sparks, Shockwaves & Sleep Zzz!
            for (int i = 0; i < Particles.Count; i++)
            {
                Particle3D p = Particles[i];
                if (p.VfxSpriteIdx >= 0) continue;

                float px = p.X - winX;
                float py = p.Y - winY;

                float t = Math.Max(0f, Math.Min(1f, p.Life / p.MaxLife));

                if (p.IsLightningBolt)
                {
                    float jawX, jawY;
                    GetOpenJawsMouthWorldPos(scale, out jawX, out jawY);
                    p.Bolt.Draw(g, winX, winY, p.MaxLife - p.Life, new PointF(jawX, jawY));
                    continue;
                }

                if (px < -70 || py < -70 || px > clipW + 70 || py > clipH + 70) continue;

                if (p.IsShockwave)
                {
                    int sa = (int)(220 * t * t);
                    using (Pen swPen = new Pen(Color.FromArgb(sa, p.MainColor), 4.5f * t + 1f))
                        g.DrawEllipse(swPen, px - p.Size, py - p.Size, p.Size * 2f, p.Size * 2f);
                    continue;
                }

                if (p.IsSleepZ)
                {
                    int za = (int)(220 * Math.Sin(t * Math.PI));
                    if (za > 5)
                    {
                        using (Font fz = new Font("Segoe UI", Math.Max(7f, p.Size), FontStyle.Bold | FontStyle.Italic))
                        using (SolidBrush bz = new SolidBrush(Color.FromArgb(za, p.MainColor)))
                            g.DrawString(p.TextGlyph, fz, bz, px, py);
                    }
                    continue;
                }

                if (p.IsEmberSpark)
                {
                    int ea = (int)(245 * t);
                    if (ea <= 6) continue;
                    float tailX = px - p.VX * 0.028f;
                    float tailY = py - p.VY * 0.028f;
                    using (Pen pGlow = new Pen(Color.FromArgb(ea / 2, p.MainColor), p.Size * 1.9f))
                    using (Pen pHot = new Pen(Color.FromArgb(ea, p.SubColor), p.Size * 0.85f))
                    {
                        pGlow.StartCap = LineCap.Round;
                        pGlow.EndCap = LineCap.Round;
                        pHot.StartCap = LineCap.Round;
                        pHot.EndCap = LineCap.Round;
                        g.DrawLine(pGlow, tailX, tailY, px, py);
                        g.DrawLine(pHot, tailX, tailY, px, py);
                    }
                    continue;
                }

                int alpha = (int)(235 * t * t);
                if (alpha <= 5) continue;
                float r = p.Size * (0.5f + 0.5f * t);
                using (SolidBrush bGlow = new SolidBrush(Color.FromArgb(alpha / 2, p.MainColor)))
                using (SolidBrush bCore = new SolidBrush(Color.FromArgb(alpha, 255, 248, 205)))
                {
                    g.FillEllipse(bGlow, px - r * 1.65f, py - r * 1.65f, r * 3.3f, r * 3.3f);
                    g.FillEllipse(bCore, px - r * 0.68f, py - r * 0.68f, r * 1.36f, r * 1.36f);
                }
            }
        }

        private void DrawFlameLayer(Graphics g, int clipW, int clipH)
        {
            if (_vfxLayer == null) _vfxLayer = new Bitmap(clipW, clipH, PixelFormat.Format32bppPArgb);
            BitmapData vbd = _vfxLayer.LockBits(new Rectangle(0, 0, clipW, clipH), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                Marshal.Copy(_vfxPixels, 0, vbd.Scan0, _vfxPixels.Length);
            }
            finally
            {
                _vfxLayer.UnlockBits(vbd);
            }
            InterpolationMode prev = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImageUnscaled(_vfxLayer, 0, 0);
            g.InterpolationMode = prev;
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

            fixed (int* tp = f.Tex.Pixels, layer = _vfxPixels)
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
                        uint sr = ((rb >> 24) * power) >> 8;
                        uint sg = (((ag >> 8) & 0xFFu) * power) >> 8;
                        uint sb = (((rb >> 8) & 0xFFu) * power) >> 8;

                        // HDR Additive-Screen Accumulation: overlaps glow incandescent white-hot while staying opaque on bright windows!
                        uint dst = (uint)*px;
                        uint da = dst >> 24;
                        uint nr = Math.Min(255u, ((dst >> 16) & 0xFFu) + sr);
                        uint ng = Math.Min(255u, ((dst >> 8) & 0xFFu) + sg);
                        uint nb = Math.Min(255u, (dst & 0xFFu) + sb);
                        uint na = dst == 0u ? sa : da + (((255u - da) * Math.Min(255u, sa) + 127u) >> 8);
                        na = Math.Min(255u, Math.Max(na, Math.Max(nr, Math.Max(ng, nb))));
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

        public RemoteDragonOverlayForm(DragonAssetBundle assets, RemoteDragonPeer initialPeer)
        {
            _assets = assets;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;

            Rectangle scr = DisplayMonitorHelper.BattleBounds;
            float sx = scr.Left + (initialPeer != null ? initialPeer.SmoothNormX : 0.5f) * scr.Width;
            float sy = scr.Top + (initialPeer != null ? initialPeer.SmoothNormY : 0.5f) * scr.Height;
            SelectRenderer(initialPeer != null ? initialPeer.PhoenixStar : 0, initialPeer != null ? initialPeer.DragonStar : 1, sx, sy);
            EnsureCanvas(initialPeer != null ? initialPeer.DragonScale : 0.8f);
        }

        private void SelectRenderer(int phoenixStar, int dragonStar, float x, float y)
        {
            PhoenixRenderer phoenix = _renderer as PhoenixRenderer;
            if (_renderer == null || (phoenix != null) != (phoenixStar > 0))
            {
                if (_renderer != null) _renderer.Dispose();
                phoenix = phoenixStar > 0 ? new PhoenixRenderer(_assets) : null;
                _renderer = phoenix != null ? phoenix : new Dragon3DRenderer(_assets);
                if (phoenix != null) phoenix.Star = phoenixStar;
                else _renderer.DragonStar = Math.Max(1, dragonStar);
                _renderer.ResetPose(x, y);
            }
            if (phoenix != null) phoenix.Star = phoenixStar;
            else _renderer.DragonStar = Math.Max(1, dragonStar);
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

        public void StepAndRenderPeer(float dt, RemoteDragonPeer peer, bool pvpEnabled)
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
            SelectRenderer(peer.PhoenixStar, peerDStar, hx, hy);
            EnsureCanvas(scale);
            RealmInfo realm = peer.PhoenixStar > 0 ? PhoenixCatalog.Get(peer.PhoenixStar).Look : CombatStatsCalculator.GetRealmForLevel(peer.Level, peerDStar);
            int jointCount = realm.SpineCount;

            _renderer.FacingSign = (peer.FacingSign >= 0f) ? 1f : -1f;

            if (_portalPending)
            {
                // Wait briefly for the friend's first position, so the vortex opens in the right place.
                _portalWait += dt;
                if (!peer.PoseInitialized && _portalWait < 2f) return;
                _portalPending = false;
                float face = _renderer.FacingSign;
                float travel = PortalEntrance.TravelFor(scale, jointCount, peer.PhoenixStar > 0);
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
                _renderer.Target = _canvas;
                _renderer.RenderDragon(g, winX, winY, _canvasSize, _canvasSize, realm, peer.VisualLoadout, scale, jointCount, speed, peer.IsSleeping, peer.IsBreathingFire ? 1.0f : 0.2f);
                if (_portal != null) _portal.Compose(_canvas, g, winX, winY);

                if (_portal == null || _portal.ShowHud) DragonOverheadHudRenderer.DrawDragonOverheadHud(
                    g,
                    hx - winX, hy - winY, scale,
                    peer.Nickname, peer.Level, peer.Stats.CombatPower,
                    false, pvpEnabled,
                    peer.CurrentHp, peer.MaxHp, peer.RespawnTimer, peer.HitFlashTimer, peer.InvulnTimer,
                    peer.SpeechBubbleText, peer.SpeechBubbleTimer,
                    peer.PhoenixStar, peer.NirvanaReady, 0f,
                    peerDStar);
            }

            byte alpha = (peer.RespawnTimer > 0.05f || peer.CurrentHp <= 0) ? (byte)95 : (byte)250;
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
        private Dragon3DRenderer _renderer;     // the one of the active mascot

        private LayeredCanvas _canvas;
        private int _canvasSize = 860;

        private float _headX, _headY, _headAng;
        private float _velX, _velY;
        private double _animTime = 0.0;

        private Point _lastActiveCursor;
        private double _mouseIdleSeconds = 0.0;
        private bool _isPerchedOnNest = false;
        private float _offScreenVisibility = 1.0f;
        private PointF _offScreenExitTarget;
        private bool _hasOffScreenTarget = false;

        // Middle-Mouse-Wheel Hold & Drag Flamethrower state!
        private bool _prevMiddleDown = false;
        private Point _middleDownStart;
        private float _middleHoldSeconds = 0.0f;
        private bool _manualFlameDragging = false;

        private int _lastLevel = 1;
        private int _lastDragonStar = 1;
        private int _lastPhoenixStar = 1;
        private float _comboHeat = 0.0f;
        private float _bannerTimer = 0.0f;
        private string _bannerText = "";
        private readonly Random _rng = new Random();

        private PortalEntrance _portal;         // arriving in a PK room through a vortex
        private int _seenRoomEntry;

        public bool IsSleepingAtNest
        {
            get { return _isPerchedOnNest && _renderer.SleepBlend > 0.45f && !_state.NestHidden; }
        }

        public Dragon3DOverlayForm(DragonStateData state, CloudNestForm nestForm, DragonAssetBundle assets, DragonRoomManager room)
        {
            _state = state;
            _nestForm = nestForm;
            _room = room;
            _dragonRenderer = new Dragon3DRenderer(assets);
            _phoenixRenderer = new PhoenixRenderer(assets);
            SelectActiveRenderer();

            if (_room != null)
            {
                _room.LocalNirvanaTriggered += delegate
                {
                    float sc = _state.GetActiveScale();
                    _phoenixRenderer.PlayEvolution(sc);
                    AddShockwave(Color.FromArgb(255, 220, 75), 1.05f, 22f);
                    _bannerText = "★ NIẾT BÀN TRÙNG SINH — BẤT TỬ HỎA HOÀN! ★";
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
            _lastLevel = _state.GetCurrentLevel();
            _lastDragonStar = _state.GetDragonStar();
            _lastPhoenixStar = _state.GetPhoenixStar();
            _dragonRenderer.DragonStar = _lastDragonStar;
            _phoenixRenderer.Star = _lastPhoenixStar;
            _renderer = _state.ActiveMascot == MascotKind.Phoenix ? _phoenixRenderer : _dragonRenderer;
        }

        // Swaps dragon <-> phoenix in place, at the spot where the previous mascot was flying.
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
            float eff = _state.GetActiveScale();
            int desired = _renderer.GetCanvasSize(eff);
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

            if (_offScreenVisibility > 0.4f && _renderer.SleepBlend < 0.25f && _comboHeat > 0.66f && _rng.NextDouble() < 0.48)
            {
                DragonVisualLoadout gear = _state.GetActiveLoadout();
                _renderer.SpawnBreathBurst(gear.BreathCode, _state.GetActiveScale(), _velX, _velY, 4);
            }

            CheckLevelAndRealmProgress();
        }

        public void ShowcaseNewlyEquipped(ShopItemDef item)
        {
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

        private void CheckLevelAndRealmProgress()
        {
            int curLv = _state.GetCurrentLevel();
            int curDragonStar = _state.GetDragonStar();

            if (_state.ActiveMascot == MascotKind.Phoenix)
            {
                _lastLevel = curLv;
                _lastDragonStar = curDragonStar;
                _dragonRenderer.DragonStar = curDragonStar;
                int star = _state.GetPhoenixStar();
                if (star > _lastPhoenixStar)
                {
                    _lastPhoenixStar = star;
                    _phoenixRenderer.Star = star;
                    if (_room != null) _room.RecalculateLocalCombatStats(false);
                    RealmInfo look = _state.GetActiveLook();
                    TriggerBreakthroughBanner(new string('★', star) + " TIẾN HÓA: " + look.Name.ToUpper() + "!", look.PrimaryColor, true);
                    if (_offScreenVisibility >= 0.2f) _phoenixRenderer.PlayEvolution(_state.GetActiveScale());
                }
                return;
            }

            if (curDragonStar > _lastDragonStar)
            {
                _lastDragonStar = curDragonStar;
                _lastLevel = curLv;
                _dragonRenderer.DragonStar = curDragonStar;
                if (_room != null) _room.RecalculateLocalCombatStats(false);
                RealmInfo dLook = DragonCatalog.Get(curDragonStar).Look;
                TriggerBreakthroughBanner(new string('★', curDragonStar) + " TIẾN HÓA: " + dLook.Name.ToUpper() + "!", dLook.PrimaryColor, true);
                if (_offScreenVisibility >= 0.2f) _dragonRenderer.PlayEvolution(_state.GetActiveScale());
            }
            else if (curLv > _lastLevel)
            {
                _lastLevel = curLv;
                if (_room != null) _room.RecalculateLocalCombatStats(false);
                RealmInfo dLook = _state.GetCurrentRealm();
                TriggerBreakthroughBanner("★ THĂNG CẤP Lv." + curLv + " — " + dLook.Name + "!", dLook.PrimaryColor, false);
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
            _portal = new PortalEntrance(px, py, face, scale, PortalEntrance.TravelFor(scale, jointCount, _state.ActiveMascot == MascotKind.Phoenix), realm);

            PointF head = _portal.Head(_portal.Exit);
            _headX = head.X;
            _headY = head.Y;
            _velX = 0f;
            _velY = 0f;
            _headAng = face > 0f ? 0f : 180f;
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
            float scale = _state.GetActiveScale();
            int jointCount = realm.SpineCount;
            DragonVisualLoadout gear = _state.GetActiveLoadout();
            if (_state.ActiveMascot == MascotKind.Dragon)
                _dragonRenderer.DragonStar = _state.GetDragonStar();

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

            RemoteDragonPeer autoPkTarget = null;
            bool autoPkActive = (_portal == null && !_manualFlameDragging && _room != null && _room.InRoom && _room.PvpEnabled
                && _room.AutoPkEnabled && _room.LocalRespawnTimer <= 0f && _room.LocalHp > 0);
            if (autoPkActive)
            {
                autoPkTarget = _room.FindNearestAliveEnemy(priScr, _headX, _headY);
                if (autoPkTarget != null) _mouseIdleSeconds = 0.0;
                else autoPkActive = false;
            }

            bool isIdleOrRest = _portal == null && !_manualFlameDragging && !autoPkActive && (!_state.FollowMouseMode
                || (_state.IdleReturnSeconds > 0.1f && _mouseIdleSeconds >= _state.IdleReturnSeconds));

            PointF perch = _nestForm.GetPerchScreenPoint();
            float targetX, targetY;
            PointF? activeBreathTarget = null;

            if (_manualFlameDragging && (_room == null || _room.LocalRespawnTimer <= 0f))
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

                PointF restHead = _renderer.GetPerchHeadOffset(scale);
                Screen nestScr = Screen.FromPoint(new Point((int)perch.X, (int)perch.Y));
                bool onRight = perch.X > (nestScr.Bounds.Left + nestScr.Bounds.Width * 0.5f);
                float restFace = onRight ? -1.0f : 1.0f;

                if (_isPerchedOnNest) _renderer.FacingSign = restFace;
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

            float targetPerch = (_isPerchedOnNest && !_state.NestHidden) ? 1.0f : 0.0f;
            _renderer.PerchBlend += (targetPerch - _renderer.PerchBlend) * Ease(3.6f, dt);

            float targetSleep = (_isPerchedOnNest && !_state.NestHidden && _renderer.PerchBlend > 0.65f) ? 1.0f : 0.0f;
            _renderer.SleepBlend += (targetSleep - _renderer.SleepBlend) * Ease(targetSleep > 0.5f ? 1.8f : 7.5f, dt);

            float slowMult = (_room != null && _room.LocalSlowTimer > 0.01f) ? 0.72f : 1.0f;
            float speedMult = _state.SpeedMultiplier * slowMult;
            float stiffness = (isIdleOrRest && !_isPerchedOnNest) ? (19f * speedMult) : (26f * speedMult);
            float damping = 8.8f * (float)Math.Sqrt(speedMult);
            float maxSpd = _manualFlameDragging ? (1150f * speedMult) : (2600f * speedMult);

            // Fixed 240 Hz sub-steps: the flight path is identical at 60, 144 or 240 FPS and never wobbles on uneven frames.
            int subSteps = Math.Max(1, Math.Min(24, (int)Math.Ceiling(dt * 240f)));
            float h = dt / subSteps;
            float speed = 0f;
            for (int s = 0; s < subSteps; s++)
            {
                _velX += ((targetX - _headX) * stiffness - _velX * damping) * h;
                _velY += ((targetY - _headY) * stiffness - _velY * damping) * h;

                speed = (float)Math.Sqrt(_velX * _velX + _velY * _velY);
                if (speed > 45f && _renderer.PerchBlend < 0.35f)
                {
                    float nx = -_velY / speed;
                    float ny = _velX / speed;
                    float slither = (float)Math.Sin((_animTime - dt + h * (s + 1)) * _renderer.SlitherRate) * Math.Min(250f, speed * 0.52f) * _renderer.SlitherGain;
                    _velX += nx * slither * h * 3.0f;
                    _velY += ny * slither * h * 3.0f;
                }

                if (speed > maxSpd)
                {
                    _velX *= maxSpd / speed;
                    _velY *= maxSpd / speed;
                    speed = maxSpd;
                }

                _headX += _velX * h;
                _headY += _velY * h;
            }
            speed = (float)Math.Sqrt(_velX * _velX + _velY * _velY);

            float neutralAngle = (_renderer.FacingSign >= 0f) ? 0f : 180f;
            if (activeBreathTarget.HasValue)
            {
                // Aim 3D Dragon Head proudly toward cursor or Auto-PK enemy while preventing any downward head-droop!
                float fwdDx = Math.Max(28f, (activeBreathTarget.Value.X - _headX) * _renderer.FacingSign);
                float rawDy = activeBreathTarget.Value.Y - _headY;
                float localPitchDeg = (float)(Math.Atan2(rawDy, fwdDx) * 180.0 / Math.PI);
                if (localPitchDeg < -62f) localPitchDeg = -62f;
                if (localPitchDeg > 5f) localPitchDeg = 5f;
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
                    float velAngle = (float)(Math.Atan2(_velY, _velX) * 180.0 / Math.PI);
                    float flightAng = LerpAngleDeg(neutralAngle, velAngle, flightWeight * 0.72f);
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
                _offScreenVisibility = 1.0f;
            }

            _renderer.StepKinematics(dt, _headX, _headY, _headAng, scale, jointCount, speed, gear.WhiskerCode, perch, realm);

            bool isActivelyFiring = activeBreathTarget.HasValue && (_room == null || _room.LocalRespawnTimer <= 0f);
            if (isActivelyFiring)
            {
                _comboHeat = 1.0f;
                _renderer.StreamContinuous3DBreath(dt, gear.BreathCode, scale, _velX, _velY, activeBreathTarget.Value);
            }

            if (_room != null)
            {
                PointF mouthWorld = _renderer.GetMouthWorldPos(scale);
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
                _renderer.Target = _canvas;
                _renderer.RenderDragon(g, winX, winY, _canvasSize, _canvasSize, realm, gear, scale, jointCount, speed, false, _comboHeat);
                if (_portal != null) _portal.Compose(_canvas, g, winX, winY);

                if (_room != null && (_portal == null || _portal.ShowHud) && (_room.InRoom || _room.LocalSpeechTimer > 0.05f))
                {
                    int localPStar = (_state.ActiveMascot == MascotKind.Phoenix) ? _state.GetPhoenixStar() : 0;
                    DragonOverheadHudRenderer.DrawDragonOverheadHud(
                        g,
                        _headX - winX, _headY - winY, scale,
                        _state.PlayerNickname, _state.GetCurrentLevel(), _room.LocalStats.CombatPower,
                        true, _room.InRoom && _room.PvpEnabled,
                        _room.LocalHp, _room.LocalMaxHp, _room.LocalRespawnTimer, _room.LocalHitFlashTimer, _room.LocalInvulnTimer,
                        _room.LocalSpeechBubble, _room.LocalSpeechTimer,
                        localPStar, _room.LocalNirvanaReady, _room.LocalNirvanaCooldown,
                        _state.GetDragonStar());

                    DragonOverheadHudRenderer.DrawFloatingDamageNumbers(g, _room.FloatingTexts, winX, winY, _canvasSize);
                }

                if (_bannerTimer > 0f && _bannerText.Length > 0)
                {
                    float bt = Math.Min(1f, _bannerTimer * 0.9f);
                    int ba = (int)(245 * bt);
                    float bx = (_headX - winX);
                    float by = (_headY - winY) - 76f * scale - (3.5f - Math.Min(3.5f, _bannerTimer)) * 8f;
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
            byte finalAlpha = (byte)Math.Round(_state.DragonOpacity * respawnDim * Math.Max(0f, Math.Min(1f, _offScreenVisibility)));
            _canvas.Push(Handle, winX, winY, finalAlpha);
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
        private readonly PikachuOverlayForm _pikachuForm;
        private readonly PikachuActionPanelForm _pikachuPanel;
        private readonly Dictionary<string, RemoteDragonOverlayForm> _peerOverlays = new Dictionary<string, RemoteDragonOverlayForm>();
        private DragonShopForm _shopForm;
        private MultiplayerLobbyForm _lobbyForm;
        private MascotRoomForm _mascotForm;
        private readonly UpdateService _updates;

        private readonly NotifyIcon _trayIcon;
        private readonly Icon _appIcon;
        private readonly FrameClock _clock;
        private readonly EventWaitHandle _showHubEvent;
        private bool _pendingOpenHubOnLaunch;

        private double _autoSaveAccum = 0.0;
        private double _uiStatsRefreshAccum = 0.0;
        private double _topmostAccum = 0.0;

        public Dragon3DApplicationContext(bool openHubOnLaunch, EventWaitHandle showHubEvent)
        {
            _pendingOpenHubOnLaunch = openHubOnLaunch;
            _showHubEvent = showHubEvent;

            _state = new DragonStateData();
            _state.Load();

            _assets = new DragonAssetBundle();
            _assets.LoadAll();

            _appIcon = CreateIconFromBitmap(_assets.Palettes[1].HeadAwake);
            _room = new DragonRoomManager(_state);
            PortalEntrance.Warm();

            _nestForm = new CloudNestForm(_state, _assets.CloudNest);
            _edgeOrbForm = new EdgeMenuOrbForm(_state, _assets.Palettes[1].HeadAwake);
            _quickMenuForm = new QuickMenuPopupForm(_state);
            _dragonForm = new Dragon3DOverlayForm(_state, _nestForm, _assets, _room);
            _pikachuForm = new PikachuOverlayForm(_state, _nestForm, _assets);
            _pikachuPanel = new PikachuActionPanelForm(_state, _pikachuForm);

            _pikachuForm.RightClickMenuRequested += delegate(Point pt) { _pikachuPanel.ShowAtPoint(pt); };
            _pikachuPanel.SettingsChanged += OnAnyStateChanged;

            _nestForm.StateChanged += OnAnyStateChanged;
            _nestForm.OpenShopRequested += delegate(bool compact) { OpenShopWindow(compact); };
            _nestForm.OpenMascotRequested += OpenMascotRoom;
            _nestForm.OpenArenaRequested += OpenMultiplayerWindow;
            _nestForm.ToggleQuickMenuRequested += ToggleFloatingQuickMenu;
            _nestForm.GlobalInputDetected += delegate(bool isClick, Point pt)
            {
                if (_state.PetMode != PetDisplayMode.PikachuOnly) _dragonForm.OnUserInputEnergy(isClick, pt);
                if (_state.PetMode != PetDisplayMode.DragonOnly) _pikachuForm.OnGlobalUserInput(isClick, pt);
            };

            _edgeOrbForm.OrbClicked += ToggleFloatingQuickMenu;

            _quickMenuForm.SettingsChanged += OnAnyStateChanged;
            _quickMenuForm.OpenShopRequested += delegate(bool compact) { OpenShopWindow(compact); };
            _quickMenuForm.OpenMultiplayerRequested += OpenMultiplayerWindow;
            _quickMenuForm.OpenPikachuPanelRequested += delegate
            {
                Point anchor = new Point(_edgeOrbForm.Left - 8, _edgeOrbForm.Bottom);
                _pikachuPanel.ShowAtPoint(anchor);
            };
            _quickMenuForm.OpenMascotRoomRequested += OpenMascotRoom;
            _quickMenuForm.ResetPositionsRequested += delegate
            {
                _nestForm.ResetToDefaultCorner();
                _edgeOrbForm.ResetToCorner();
                _pikachuForm.ResetToTaskbarCorner();
                OnAnyStateChanged();
            };
            _quickMenuForm.ExitRequested += ExitCleanly;

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _appIcon;
            _trayIcon.Text = "Thần Long 3D & Pikachu (Click mở Cửa Hàng / Menu)";
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) OpenShopWindow(_state.ShopCompactMode);
                else ToggleFloatingQuickMenu();
            };

            _updates = new UpdateService(_appIcon);
            _updates.StatusChanged += SyncUpdateButton;
            _updates.RestartRequested += ExitCleanly;
            _quickMenuForm.UpdateRequested += _updates.OnMenuClicked;
            SyncUpdateButton();

            RefreshOrbIcon();
            _nestForm.Show();
            _edgeOrbForm.Show();
            if (_state.PetMode != PetDisplayMode.PikachuOnly) _dragonForm.Show();
            if (_state.PetMode != PetDisplayMode.DragonOnly) _pikachuForm.Show();

            UpdateInstaller.CleanUpOldFiles();
            if (UpdateInstaller.JustUpdated)
                _trayIcon.ShowBalloonTip(5000, "Thần Long 3D", "Đã cập nhật lên bản " + UpdateFeed.CurrentVersion + ".", ToolTipIcon.Info);

            _clock = new FrameClock(OnMainFrameTick);
        }

        private void SyncUpdateButton()
        {
            _quickMenuForm.SetUpdateStatus(_updates.StatusText, _updates.HasUpdate);
        }

        private void ToggleFloatingQuickMenu()
        {
            if (_quickMenuForm.Visible) _quickMenuForm.Hide();
            else _quickMenuForm.ShowNearOrb(_edgeOrbForm.Bounds);
        }

        private void OnAnyStateChanged()
        {
            if (_quickMenuForm.Visible) _quickMenuForm.RefreshMenuState();
            if (_shopForm != null && !_shopForm.IsDisposed) _shopForm.SyncSlidersAndToggles();
        }

        private void OpenMascotRoom()
        {
            ShowMascotRoom(false);
        }

        private void ShowMascotRoom(bool asLaunchPicker)
        {
            if (_mascotForm == null || _mascotForm.IsDisposed)
            {
                _mascotForm = new MascotRoomForm(_state, _assets, _appIcon);
                _mascotForm.MascotChanged += OnMascotSwitched;
            }
            _mascotForm.LaunchPicker = asLaunchPicker;
            _mascotForm.RefreshRoom();
            _mascotForm.Show();
            _mascotForm.Activate();
        }

        private void OnMascotSwitched()
        {
            _dragonForm.OnMascotChanged();
            if (_state.IsPikachuAlone) _pikachuForm.ShowcaseArrival();
            _room.RecalculateLocalCombatStats(false);
            RefreshOrbIcon();
            OnAnyStateChanged();
            if (_mascotForm != null && !_mascotForm.IsDisposed) _mascotForm.RefreshRoom();
            if (_lobbyForm != null && !_lobbyForm.IsDisposed) _lobbyForm.RefreshAllRoomUi();
        }

        private void RefreshOrbIcon()
        {
            if (_state.IsPikachuAlone && _assets.PikachuIdle != null)
            {
                _edgeOrbForm.SetIcon(_assets.PikachuIdle);
                return;
            }
            _edgeOrbForm.SetIcon(_state.ActiveMascot == MascotKind.Phoenix
                ? _assets.GetPhoenixArt(_state.GetPhoenixStar()).Head
                : _assets.Palettes[_state.GetActiveLoadout().PaletteIdx].HeadAwake);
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
                    if (_lobbyForm != null && !_lobbyForm.IsDisposed) _lobbyForm.RefreshAllRoomUi();
                    if (_state.PetMode != PetDisplayMode.PikachuOnly)
                    {
                        _dragonForm.ShowcaseNewlyEquipped(item);
                    }
                };
                _shopForm.OpenMultiplayerRequested += OpenMultiplayerWindow;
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
                _lobbyForm = new MultiplayerLobbyForm(_state, _room, _appIcon);
                _lobbyForm.OpenShopRequested += delegate { OpenShopWindow(_state.ShopCompactMode); };
                _lobbyForm.SwitchMascotRequested += delegate
                {
                    _state.DeployMainMascot(_state.ActiveMascot);
                    OnMascotSwitched();
                };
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
                }
                pf.StepAndRenderPeer(dt, kv.Value, _room.PvpEnabled);
            }
        }

        // Runs once per screen refresh; dt is the time since the last one in seconds.
        private void OnMainFrameTick(float dt)
        {
            if (_pendingOpenHubOnLaunch)
            {
                _pendingOpenHubOnLaunch = false;
                ShowMascotRoom(true);     // every start by hand begins with: dragon, phoenix or Pikachu?
            }
            else if (_showHubEvent != null && _showHubEvent.WaitOne(0))
            {
                OpenShopWindow(false);
            }

            _nestForm.PollFallbackMouseButtons();

            bool showDragon = (_state.PetMode != PetDisplayMode.PikachuOnly);
            bool showPikachu = (_state.PetMode != PetDisplayMode.DragonOnly);

            if (showDragon)
            {
                if (!_dragonForm.Visible) _dragonForm.Show();
                _dragonForm.StepSimulationAndRender(dt);
            }
            else if (_dragonForm.Visible)
            {
                _dragonForm.Hide();
            }

            _pikachuForm.StepAndRender(dt, showPikachu);
            SyncAndStepRemotePeerWindows(dt);
            bool anySleepingAtNest = (showDragon && _dragonForm.IsSleepingAtNest) || (showPikachu && _pikachuForm.IsSleepingAtNest);
            _nestForm.UpdateAndRender(dt, anySleepingAtNest);
            _edgeOrbForm.UpdateAndRender(dt, _quickMenuForm.Visible);

            if (_shopForm != null && !_shopForm.IsDisposed && _shopForm.Visible)
            {
                _shopForm.StepShopAnimation(dt);
            }
            bool mascotRoomOpen = _mascotForm != null && !_mascotForm.IsDisposed && _mascotForm.Visible;
            if (mascotRoomOpen) _mascotForm.StepRoomAnimation(dt);

            bool calm = (!showDragon || _dragonForm.IsCalm) && (!showPikachu || _pikachuForm.IsCalm) && _peerOverlays.Count == 0;
            _clock.Follow(showDragon ? _dragonForm.MascotPosition : _pikachuForm.PetPosition, calm, DisplayMonitorHelper.ResolveFpsCap(_state.TargetFpsMode));
            _state.LiveMeasuredFps = _clock.MeasuredFps;
            _state.LiveMonitorHz = (int)Math.Round(_clock.RefreshRate);

            _uiStatsRefreshAccum += dt;
            if (_uiStatsRefreshAccum >= 0.4)
            {
                _uiStatsRefreshAccum = 0.0;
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
                NativeMethods.SetWindowPos(_nestForm.Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                NativeMethods.SetWindowPos(_edgeOrbForm.Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                if (_dragonForm.Visible)
                {
                    NativeMethods.SetWindowPos(_dragonForm.Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                }
                if (_pikachuForm.Visible)
                {
                    NativeMethods.SetWindowPos(_pikachuForm.Handle, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
                        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
                }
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
            foreach (RemoteDragonOverlayForm pf in _peerOverlays.Values)
            {
                try { pf.Close(); pf.Dispose(); } catch { }
            }
            _peerOverlays.Clear();
            _trayIcon.Visible = false;
            if (_lobbyForm != null && !_lobbyForm.IsDisposed) _lobbyForm.Close();
            if (_shopForm != null && !_shopForm.IsDisposed) _shopForm.Close();
            if (_mascotForm != null && !_mascotForm.IsDisposed) _mascotForm.Close();
            if (_quickMenuForm != null && !_quickMenuForm.IsDisposed) _quickMenuForm.Close();
            if (_pikachuPanel != null && !_pikachuPanel.IsDisposed) _pikachuPanel.Close();
            _edgeOrbForm.Close();
            _pikachuForm.Close();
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
    // 4X SUPERSAMPLED REAL-3D-ENGINE HD SHOP ATLAS GENERATOR (160x160 x 44)
    // =========================================================================
    internal static class ShopAtlasGenerator
    {
        private const int S = 320;      // 4x supersampled render canvas per icon!
        private const int Cell = 160;   // Crisp 2x Retina output tile in shop_icons_atlas.png (1280 x 960)
        private const int Cols = 8;
        private const int Rows = 6;

        public static void GenerateHdShopAtlas(DragonAssetBundle assets, string outPath)
        {
            using (Bitmap atlas = new Bitmap(Cols * Cell, Rows * Cell, PixelFormat.Format32bppArgb))
            {
                using (Graphics ga = Graphics.FromImage(atlas))
                {
                    ga.Clear(Color.Transparent);
                }

                for (int idx = 0; idx < ShopCatalog.Items.Count && idx < 44; idx++)
                {
                    ShopItemDef item = ShopCatalog.Items[idx];
                    using (Bitmap hiCard = RenderSingleShopCardHiRes(assets, item))
                    using (Bitmap sharpTile = ScaledSpriteCache.ResizeAndSharpenArgb(hiCard, Cell, Cell, 0.34f))
                    {
                        int r = idx / Cols;
                        int c = idx % Cols;
                        using (Graphics ga = Graphics.FromImage(atlas))
                        {
                            ga.CompositingMode = CompositingMode.SourceCopy;
                            ga.DrawImage(sharpTile, new Rectangle(c * Cell, r * Cell, Cell, Cell));
                        }
                    }
                }

                atlas.Save(outPath, ImageFormat.Png);
            }
        }

        private static Bitmap RenderSingleShopCardHiRes(DragonAssetBundle assets, ShopItemDef item)
        {
            Bitmap bmp = new Bitmap(S, S, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                bool isPrismatic = (item.Id == "skin_rainbow" || item.Id == "breath_cosmic" || item.Id == "eye_divine" || item.Id == "whisker_galaxy");

                // 1. Outer Metallic Frame Base
                using (GraphicsPath outerPath = UiDraw.RoundRect(4f, 4f, S - 8f, S - 8f, 36f))
                using (LinearGradientBrush frameBase = new LinearGradientBrush(
                    new Rectangle(0, 0, S, S),
                    Color.FromArgb(62, 50, 82),
                    Color.FromArgb(20, 16, 30),
                    LinearGradientMode.ForwardDiagonal))
                {
                    g.FillPath(frameBase, outerPath);
                }

                // 2. Strictly Clipped Inner Velvet Stage + Radial Rarity Spotlight + 3D Dragon Portrait!
                using (GraphicsPath innerClip = UiDraw.RoundRect(14f, 14f, S - 28f, S - 28f, 26f))
                {
                    using (LinearGradientBrush stageBg = new LinearGradientBrush(
                        new Rectangle(14, 14, S - 28, S - 28),
                        Color.FromArgb(26, 20, 42),
                        Color.FromArgb(11, 9, 18),
                        LinearGradientMode.Vertical))
                    {
                        g.FillPath(stageBg, innerClip);
                    }

                    GraphicsState clipState = g.Save();
                    g.SetClip(innerClip);

                    // Radial rarity spotlight
                    DrawRadialAura(g, S * 0.52f, S * 0.50f, S * 0.54f, item.AccentColor, isPrismatic ? 115 : 105);
                    if (isPrismatic)
                    {
                        DrawRadialAura(g, S * 0.30f, S * 0.34f, S * 0.36f, Color.FromArgb(80, 235, 255), 85);
                        DrawRadialAura(g, S * 0.74f, S * 0.68f, S * 0.38f, Color.FromArgb(255, 195, 70), 85);
                    }

                    // Subtle celestial bokeh motes
                    Random bokehRng = new Random(1000 + item.AtlasIndex * 37);
                    for (int m = 0; m < 9; m++)
                    {
                        float mx = 26f + (float)bokehRng.NextDouble() * (S - 52f);
                        float my = 26f + (float)bokehRng.NextDouble() * (S - 52f);
                        float mr = 2.5f + (float)bokehRng.NextDouble() * 4.5f;
                        using (SolidBrush mb = new SolidBrush(Color.FromArgb(55, 255, 240, 190)))
                        {
                            g.FillEllipse(mb, mx - mr, my - mr, mr * 2f, mr * 2f);
                        }
                    }

                    // Render Category-Specific 3D Dragon & Equipment Showcase!
                    RenderItem3DPortrait(g, assets, item);

                    // Soft inner vignette shadow around edges for deep 3D shadowbox feel
                    using (Pen innerVig = new Pen(Color.FromArgb(115, 6, 4, 12), 10f))
                    {
                        g.DrawPath(innerVig, innerClip);
                    }

                    g.Restore(clipState);

                    // 3. Crisp Double-Beveled Metallic Ornate Border & Corner Studs (drawn cleanly over clipped edge!)
                    Color rimBright = LightenColor(item.AccentColor, 0.42f);
                    Color rimDark = DarkenColor(item.AccentColor, 0.48f);
                    using (GraphicsPath outerRim = UiDraw.RoundRect(5f, 5f, S - 10f, S - 10f, 35f))
                    using (LinearGradientBrush metalBr = new LinearGradientBrush(
                        new Rectangle(0, 0, S, S), rimBright, rimDark, LinearGradientMode.ForwardDiagonal))
                    using (Pen pOuter = new Pen(metalBr, 5.5f))
                    using (Pen pInner = new Pen(Color.FromArgb(215, rimBright), 2.4f))
                    using (Pen pSpec = new Pen(Color.FromArgb(145, 255, 255, 245), 1.4f))
                    {
                        g.DrawPath(pOuter, outerRim);
                        g.DrawPath(pInner, innerClip);
                        g.DrawArc(pSpec, 15f, 15f, 52f, 52f, 180f, 90f);
                    }

                    // 4 Corner Royal Diamond Filigree Accents
                    float[] corners = new float[] { 20f, 20f, S - 20f, 20f, 20f, S - 20f, S - 20f, S - 20f };
                    for (int k = 0; k < 8; k += 2)
                    {
                        UiDraw.DrawGemIcon(g, corners[k], corners[k + 1], 6.2f, rimBright);
                    }
                }
            }
            return bmp;
        }

        private static void RenderItem3DPortrait(Graphics g, DragonAssetBundle assets, ShopItemDef item)
        {
            using (Dragon3DRenderer r = new Dragon3DRenderer(assets))
            {
                r.UseStarRegaliaDefaults = false;
                DragonVisualLoadout gear = new DragonVisualLoadout();
                gear.PaletteIdx = 1;
                RealmInfo realm = DragonStateData.Realms[1];

                switch (item.Category)
                {
                    case EquipCategory.Skin:
                    {
                        // Full S-Coiled Imperial 3D Dragon Medallion showcasing Head, Horns, Claws, Scaled Body & Tail Plume!
                        bool isAuto = (item.VisualCode < 0);
                        gear.PaletteIdx = isAuto ? 0 : item.VisualCode;
                        if (isAuto)
                        {
                            // Evolution Halo behind Auto-Realm Skin so user sees it evolves dynamically with level!
                            using (Pen pEvo1 = new Pen(Color.FromArgb(135, 255, 215, 85), 4.5f))
                            using (Pen pEvo2 = new Pen(Color.FromArgb(95, 95, 235, 255), 3.0f))
                            {
                                pEvo1.DashStyle = DashStyle.DashDot;
                                g.DrawEllipse(pEvo1, 46f, 44f, 228f, 228f);
                                g.DrawEllipse(pEvo2, 66f, 64f, 188f, 188f);
                            }
                        }

                        PointF[] skinCurve = new PointF[]
                        {
                            new PointF(176f, 122f), // Neck Socket (large 3D Head commands upper-right!)
                            new PointF(120f, 150f), // Muscular Chest & Front Clawed Leg
                            new PointF(68f,  196f), // Wide Left Scaled Bend
                            new PointF(128f, 250f), // Lush Bottom Scaled Torso & Ivory Belly
                            new PointF(216f, 244f), // Lower-Right Sweep & Hind Leg
                            new PointF(264f, 188f)  // Upward-Curling Fiery 3D Tail Plume!
                        };
                        r.SetSculptedPortraitPose(skinCurve, 28, -3f, 1.0f, 0.94f, 0);
                        RealmInfo skinRealm = new RealmInfo(1, 5, item.Name, gear.PaletteIdx, item.AccentColor, item.AccentColor, 28);
                        r.RenderDragon(g, 0, 0, S, S, skinRealm, gear, 0.94f, 28, 120f, false, 0.15f);
                        break;
                    }

                    case EquipCategory.Breath:
                    {
                        // Lifted 3D Roaring Dragon Head on Left blasting thick, billowing HDR 3D Volumetric Flame / Ice / Lightning!
                        gear.PaletteIdx = 1;
                        gear.BreathCode = item.VisualCode;
                        r.ResetPose(84f, 184f);
                        PointF aimPt = new PointF(302f, 128f);
                        for (int step = 0; step < 26; step++)
                        {
                            r.StepPreviewPose(0.022f, 84f, 180f, -9f, 0.92f, 18, 0, false, new PointF(84f, 180f));
                            if (step >= 4)
                            {
                                r.StreamContinuous3DBreath(0.022f, gear.BreathCode, 0.92f, 0f, 0f, aimPt);
                            }
                        }
                        r.RenderDragon(g, 0, 0, S, S, realm, gear, 0.92f, 18, 210f, false, 0.95f);
                        break;
                    }

                    case EquipCategory.Armor:
                    {
                        // Heroic 3D Dragon Chest, Shoulder & Foreleg + Prominent Sculpted 256px 3D Metallic Pauldron Showcase!
                        gear.PaletteIdx = 1;
                        gear.ArmorCode = item.VisualCode;
                        PointF[] armorCurve = new PointF[]
                        {
                            new PointF(214f, 108f),
                            new PointF(150f, 152f),
                            new PointF(84f,  196f),
                            new PointF(26f,  238f)
                        };
                        r.SetSculptedPortraitPose(armorCurve, 18, -4f, 1.0f, 1.08f, 0);
                        r.RenderDragon(g, 0, 0, S, S, realm, gear, 1.08f, 18, 90f, false, 0.1f);

                        if (gear.ArmorCode >= 1 && gear.ArmorCode <= 4 && assets.Armors[gear.ArmorCode] != null)
                        {
                            // Foreground gleaming 3D Shoulder Pauldron showcase right over the dragon's shoulder!
                            DrawRadialAura(g, 134f, 184f, 76f, item.AccentColor, 145);
                            g.DrawImage(assets.Armors[gear.ArmorCode], 72f, 122f, 124f, 124f);
                        }
                        break;
                    }

                    case EquipCategory.Robe:
                    {
                        // Sweeping 3D Dragon Shoulders & Torso wrapped in smooth billowing Imperial Silk Long Bào!
                        gear.PaletteIdx = 1;
                        gear.RobeCode = item.VisualCode;
                        PointF[] robeCurve = new PointF[]
                        {
                            new PointF(186f, 118f),
                            new PointF(126f, 150f),
                            new PointF(70f,  198f),
                            new PointF(132f, 250f),
                            new PointF(224f, 242f),
                            new PointF(268f, 190f)
                        };

                        if (gear.RobeCode > 0)
                        {
                            // Back-pass wide celestial silk drape behind dragon shoulders
                            PointF[] backDrape = new PointF[]
                            {
                                new PointF(58f,  166f),
                                new PointF(112f, 84f),
                                new PointF(198f, 88f),
                                new PointF(266f, 154f)
                            };
                            using (Pen pBackGlow = new Pen(Color.FromArgb(85, item.AccentColor), 24f))
                            using (Pen pBackSilk = new Pen(Color.FromArgb(195, DarkenColor(item.AccentColor, 0.18f)), 13f))
                            using (Pen pBackTrim = new Pen(Color.FromArgb(220, 255, 238, 160), 2.5f))
                            {
                                pBackGlow.StartCap = pBackSilk.StartCap = pBackTrim.StartCap = LineCap.Round;
                                pBackGlow.EndCap = pBackSilk.EndCap = pBackTrim.EndCap = LineCap.Round;
                                g.DrawCurve(pBackGlow, backDrape, 0.6f);
                                g.DrawCurve(pBackSilk, backDrape, 0.6f);
                                g.DrawCurve(pBackTrim, backDrape, 0.6f);
                            }
                        }

                        r.SetSculptedPortraitPose(robeCurve, 26, -3f, 1.0f, 0.92f, 0);
                        r.RenderDragon(g, 0, 0, S, S, realm, gear, 0.92f, 26, 150f, false, 0.15f);

                        if (gear.RobeCode > 0)
                        {
                            // Front-pass smooth C-flowing Hỗn Thiên Lăng silk sash wrapping gracefully in front of torso!
                            PointF[] frontSash = new PointF[]
                            {
                                new PointF(46f,  218f),
                                new PointF(122f, 252f),
                                new PointF(212f, 212f),
                                new PointF(274f, 146f)
                            };
                            using (Pen pAura = new Pen(Color.FromArgb(105, item.AccentColor), 24f))
                            using (Pen pSilk = new Pen(Color.FromArgb(238, item.AccentColor), 13.5f))
                            using (Pen pGold = new Pen(Color.FromArgb(248, 255, 245, 180), 3.2f))
                            {
                                pAura.StartCap = pSilk.StartCap = pGold.StartCap = LineCap.Round;
                                pAura.EndCap = pSilk.EndCap = pGold.EndCap = LineCap.Triangle;
                                g.DrawCurve(pAura, frontSash, 0.55f);
                                g.DrawCurve(pSilk, frontSash, 0.55f);
                                g.DrawCurve(pGold, frontSash, 0.55f);
                            }
                        }
                        break;
                    }

                    case EquipCategory.Hat:
                    {
                        // Royal Close-up Portrait centered on the 3D Dragon Brow & Prominent Sculpted 256px 3D Crown!
                        gear.PaletteIdx = 1;
                        gear.HatCode = 0; // Draw dragon head first, then draw crisp hero-scaled 3D Crown right on brow!
                        if (item.VisualCode == 4)
                        {
                            // Radiant Sun-God Halo behind head for Thần Miện Thái Dương!
                            using (Pen pSun1 = new Pen(Color.FromArgb(165, 255, 218, 85), 5.0f))
                            using (Pen pSun2 = new Pen(Color.FromArgb(120, 235, 125, 255), 3.0f))
                            {
                                pSun2.DashStyle = DashStyle.DashDot;
                                g.DrawEllipse(pSun1, 56f, 44f, 196f, 196f);
                                g.DrawEllipse(pSun2, 72f, 60f, 164f, 164f);
                            }
                        }
                        PointF[] hatCurve = new PointF[]
                        {
                            new PointF(132f, 212f),
                            new PointF(68f,  256f),
                            new PointF(12f,  302f)
                        };
                        r.SetSculptedPortraitPose(hatCurve, 14, 5f, 1.0f, 1.28f, 0);
                        r.RenderDragon(g, 0, 0, S, S, realm, gear, 1.28f, 14, 80f, false, 0.1f);

                        if (item.VisualCode >= 1 && item.VisualCode <= 4 && assets.Hats[item.VisualCode] != null)
                        {
                            DrawRadialAura(g, 166f, 126f, 72f, item.AccentColor, 140);
                            GraphicsState hst = g.Save();
                            g.TranslateTransform(166f, 130f);
                            g.RotateTransform(-5f);
                            g.DrawImage(assets.Hats[item.VisualCode], -54f, -54f, 108f, 108f);
                            g.Restore(hst);
                        }
                        break;
                    }

                    case EquipCategory.Eyes:
                    {
                        // Macro Close-up on the Fierce 3D Dragon Eye Socket + Radiant Star-Flare & Comet Light-Trail!
                        gear.PaletteIdx = 1;
                        gear.EyeCode = item.VisualCode;
                        PointF[] eyeCurve = new PointF[]
                        {
                            new PointF(118f, 184f),
                            new PointF(38f,  242f),
                            new PointF(-28f, 298f)
                        };
                        r.SetSculptedPortraitPose(eyeCurve, 12, 5f, 1.0f, 1.56f, 0);
                        r.RenderDragon(g, 0, 0, S, S, realm, gear, 1.56f, 12, 260f, false, gear.EyeCode > 0 ? 0.95f : 0.0f);

                        if (gear.EyeCode > 0)
                        {
                            // Crisp 4-point star glint on the glowing dragon eye
                            float headRad = r.GetVisualHeadAngleDeg() * (float)(Math.PI / 180.0);
                            float upX = (float)Math.Sin(headRad);
                            float upY = -(float)Math.Cos(headRad);
                            float ex = 118f + (float)Math.Cos(headRad) * (27f * 1.56f) + upX * (8f * 1.56f);
                            float ey = 184f + (float)Math.Sin(headRad) * (27f * 1.56f) + upY * (8f * 1.56f);
                            using (Pen pStar = new Pen(Color.FromArgb(235, 255, 255, 245), 3.0f))
                            {
                                pStar.StartCap = LineCap.Triangle;
                                pStar.EndCap = LineCap.Triangle;
                                g.DrawLine(pStar, ex - 28f, ey, ex + 28f, ey);
                                g.DrawLine(pStar, ex, ey - 22f, ex, ey + 22f);
                            }
                        }
                        break;
                    }

                    case EquipCategory.Whiskers:
                    {
                        // Close-up 3D Dragon Snout with graceful S-flowing 3D Whiskers anchored directly at the snout sockets!
                        gear.PaletteIdx = 1;
                        gear.WhiskerCode = item.VisualCode;
                        PointF[] whiskCurve = new PointF[]
                        {
                            new PointF(152f, 122f),
                            new PointF(84f,  158f),
                            new PointF(18f,  210f)
                        };
                        r.SetSculptedPortraitPose(whiskCurve, 14, 4f, 1.0f, 1.08f, gear.WhiskerCode);
                        r.RenderDragon(g, 0, 0, S, S, realm, gear, 1.08f, 14, 140f, false, 0.1f);

                        // Smooth organic S-wave showcase whiskers anchored right at the dragon's upper lip!
                        PointF[] fgW1 = new PointF[] { new PointF(206f, 118f), new PointF(164f, 178f), new PointF(98f, 192f), new PointF(44f, 238f) };
                        PointF[] fgW2 = new PointF[] { new PointF(214f, 134f), new PointF(184f, 214f), new PointF(122f, 236f), new PointF(64f, 268f) };
                        using (Pen pAura = new Pen(Color.FromArgb(125, item.AccentColor), 14f))
                        using (Pen pMain = new Pen(Color.FromArgb(242, item.AccentColor), 7.2f))
                        using (Pen pCore = new Pen(Color.FromArgb(252, 255, 252, 235), 2.6f))
                        {
                            pAura.StartCap = pMain.StartCap = pCore.StartCap = LineCap.Round;
                            pAura.EndCap = pMain.EndCap = pCore.EndCap = LineCap.Triangle;
                            if (gear.WhiskerCode == 3)
                            {
                                PointF[] boltW1 = new PointF[] { new PointF(206f, 118f), new PointF(172f, 168f), new PointF(180f, 182f), new PointF(114f, 206f), new PointF(120f, 220f), new PointF(48f, 244f) };
                                PointF[] boltW2 = new PointF[] { new PointF(214f, 134f), new PointF(188f, 198f), new PointF(196f, 212f), new PointF(134f, 242f), new PointF(70f, 268f) };
                                g.DrawLines(pAura, boltW1); g.DrawLines(pAura, boltW2);
                                g.DrawLines(pMain, boltW1); g.DrawLines(pMain, boltW2);
                                g.DrawLines(pCore, boltW1); g.DrawLines(pCore, boltW2);
                            }
                            else
                            {
                                g.DrawCurve(pAura, fgW1, 0.55f); g.DrawCurve(pAura, fgW2, 0.55f);
                                g.DrawCurve(pMain, fgW1, 0.55f); g.DrawCurve(pMain, fgW2, 0.55f);
                                g.DrawCurve(pCore, fgW1, 0.55f); g.DrawCurve(pCore, fgW2, 0.55f);
                            }
                        }
                        break;
                    }

                    case EquipCategory.Claws:
                    {
                        // Crisp HD Macro of Sculpted 3D Golden-Taloned Dragon Foreleg clutching 3D Elemental Dragon Pearl!
                        Bitmap legBmp = assets.Palettes[1].Leg;
                        if (item.VisualCode > 0)
                        {
                            DrawRadialAura(g, 192f, 196f, 92f, item.AccentColor, 185);
                        }

                        GraphicsState lst = g.Save();
                        g.TranslateTransform(138f, 146f);
                        g.RotateTransform(-8f);
                        g.DrawImage(legBmp, -105f, -102f, 210f, 210f);
                        g.Restore(lst);

                        if (item.VisualCode > 0)
                        {
                            float ox = 194f, oy = 198f;
                            if (item.VisualCode >= 3)
                            {
                                // Radiant 3D Sovereign / Thunder Dragon Pearl inside talons!
                                DrawRadialAura(g, ox, oy, 56f, item.AccentColor, 220);
                                using (SolidBrush bMid = new SolidBrush(Color.FromArgb(225, item.AccentColor)))
                                using (SolidBrush bCore = new SolidBrush(Color.FromArgb(250, 255, 252, 225)))
                                using (SolidBrush bGlint = new SolidBrush(Color.FromArgb(255, 255, 255, 255)))
                                {
                                    g.FillEllipse(bMid, ox - 30f, oy - 30f, 60f, 60f);
                                    g.FillEllipse(bCore, ox - 20f, oy - 20f, 40f, 40f);
                                    g.FillEllipse(bGlint, ox - 13f, oy - 14f, 12f, 12f);
                                }
                                if (item.VisualCode == 3)
                                {
                                    using (Pen pArc = new Pen(Color.FromArgb(235, 180, 250, 255), 3.0f))
                                    {
                                        g.DrawLines(pArc, new PointF[] { new PointF(ox - 46f, oy - 18f), new PointF(ox - 18f, oy - 34f), new PointF(ox + 12f, oy - 24f), new PointF(ox + 44f, oy - 38f) });
                                        g.DrawLines(pArc, new PointF[] { new PointF(ox - 38f, oy + 26f), new PointF(ox - 8f, oy + 36f), new PointF(ox + 22f, oy + 22f), new PointF(ox + 46f, oy + 34f) });
                                    }
                                }
                            }
                            else
                            {
                                // Blazing Fire Talons (1) or Crystalline Frost Talons (2)
                                int vfxIdx = (item.VisualCode == 1) ? 0 : 4;
                                if (assets.BreathSprites[vfxIdx] != null)
                                {
                                    GraphicsState fst = g.Save();
                                    g.TranslateTransform(ox, oy);
                                    g.RotateTransform(-25f);
                                    g.DrawImage(assets.BreathSprites[vfxIdx], -58f, -46f, 116f, 92f);
                                    g.Restore(fst);
                                }
                            }
                        }
                        break;
                    }
                }
            }
        }

        private static void DrawRadialAura(Graphics g, float cx, float cy, float radius, Color col, int centerAlpha)
        {
            if (radius < 4f) return;
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(cx - radius, cy - radius, radius * 2f, radius * 2f);
                using (PathGradientBrush pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterPoint = new PointF(cx, cy);
                    pgb.CenterColor = Color.FromArgb(Math.Max(0, Math.Min(255, centerAlpha)), col);
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, col) };
                    g.FillPath(pgb, gp);
                }
            }
        }

        private static Color LightenColor(Color c, float t)
        {
            return Color.FromArgb(c.A,
                Math.Min(255, (int)(c.R + (255 - c.R) * t)),
                Math.Min(255, (int)(c.G + (255 - c.G) * t)),
                Math.Min(255, (int)(c.B + (255 - c.B) * t)));
        }

        private static Color DarkenColor(Color c, float t)
        {
            return Color.FromArgb(c.A,
                Math.Max(0, (int)(c.R * (1f - t))),
                Math.Max(0, (int)(c.G * (1f - t))),
                Math.Max(0, (int)(c.B * (1f - t))));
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
                room.ConnectionStatus = "Đã vào Phòng Internet TLS (AES-256)";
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
                rival.VisualLoadout = DragonVisualLoadout.FromDictionary(rival.EquippedMap, CombatStatsCalculator.GetRealmForLevel(38));
                rival.Stats = CombatStatsCalculator.Compute(38, rival.EquippedMap, 5);
                rival.MaxHp = rival.Stats.MaxHp;
                room.Peers[rival.Uid] = rival;

                room.ChatMessages.Add(new RoomChatMessage { TimeLocal = DateTime.Now, SenderName = "Hệ Thống", Text = "★ [Chu Tước Đế] (Phượng Hoàng 5★ • LC " + rival.Stats.CombatPower.ToString("N0") + ") đã bay vào phòng!", NameColor = Color.FromArgb(255, 215, 90), IsSystemOrKillFeed = true });
                room.ChatMessages.Add(new RoomChatMessage { TimeLocal = DateTime.Now, SenderName = "Hoàng Kim Long", Text = "Long - Phượng Tranh Bá! Xem lửa ai mạnh hơn!", NameColor = Color.FromArgb(255, 215, 70), IsSystemOrKillFeed = false });
                room.ChatMessages.Add(new RoomChatMessage { TimeLocal = DateTime.Now, SenderName = "Chu Tước Đế", Text = "Thần Phượng 5★ có Niết Bàn bất tử đây!", NameColor = Color.FromArgb(255, 175, 75), IsSystemOrKillFeed = false });
                room.ChatMessages.Add(new RoomChatMessage { TimeLocal = DateTime.Now, SenderName = "Hệ Thống", Text = "★ KỲ TÍCH! Phượng Hoàng 5★ của [Chu Tước Đế] kích hoạt NIẾT BÀN TRÙNG SINH, nổ hỏa hoàn hồi 4,920 HP!", NameColor = Color.FromArgb(100, 250, 185), IsSystemOrKillFeed = true });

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
                        DragonOverheadHudRenderer.DrawDragonOverheadHud(g, 148f, 335f, 0.72f, st.PlayerNickname, st.GetCurrentLevel(), room.LocalStats.CombatPower, true, true, room.LocalHp, room.LocalMaxHp, 0f, 0f, 0f, "Đỡ Tử Lôi Thần Điện nè!", 3.5f, 0, false, 0f, st.GetDragonStar());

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

                        room.SpawnFloatingText(458f, 365f, "★ NIẾT BÀN +4,920 HP!", Color.FromArgb(255, 226, 85), true);
                        room.SpawnFloatingText(185f, 392f, "★ BẠO -540!", Color.FromArgb(255, 145, 75), true);
                        DragonOverheadHudRenderer.DrawFloatingDamageNumbers(g, room.FloatingTexts, 0, 0, 1464);
                    }

                    // Right 760px: Actual MultiplayerLobbyForm Arena & Live Room Chat Window!
                    using (Bitmap iconSrc = new Bitmap(assets.Palettes[1].HeadAwake, new Size(32, 32)))
                    {
                        IntPtr hIco = iconSrc.GetHicon();
                        try
                        {
                            using (Icon ico = Icon.FromHandle(hIco))
                            using (MultiplayerLobbyForm lobby = new MultiplayerLobbyForm(st, room, ico))
                            {
                                lobby.Show();
                                lobby.RefreshAllRoomUi();
                                Application.DoEvents();
                                using (Bitmap lShot = new Bitmap(lobby.Width, lobby.Height, PixelFormat.Format32bppArgb))
                                {
                                    lobby.DrawToBitmap(lShot, new Rectangle(0, 0, lobby.Width, lobby.Height));
                                    g.DrawImageUnscaled(lShot, 666, 36);
                                }
                                lobby.Close();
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
                    System.IO.File.WriteAllText(args[1], r1 + "\r\n" + r2);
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
                        ShopAtlasGenerator.GenerateHdShopAtlas(assets, args[1]);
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
                if (args[0] == "--qa-pikachu-animation")
                {
                    using (DragonAssetBundle assets = new DragonAssetBundle())
                    {
                        assets.LoadAll();
                        PikachuAnimationQa.Run(assets, args[1]);
                    }
                    return;
                }
                if (args[0] == "--qa-pikachu-snapshot")
                {
                    NativeMethods.SetProcessDPIAware();
                    using (DragonAssetBundle assets = new DragonAssetBundle())
                    {
                        assets.LoadAll();
                        PikachuQaSnapshotRenderer.RenderShowcase(assets, args[1]);
                    }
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
                    Application.Run(new Dragon3DApplicationContext(openHubOnLaunch, hubEvent));
                }
            }
        }
    }
}
