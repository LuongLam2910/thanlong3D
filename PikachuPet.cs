using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    internal enum PetDisplayMode
    {
        DragonOnly = 0,
        PikachuOnly = 1,
        BothPets = 2
    }

    internal enum PikachuAction
    {
        Idle = 0,
        Walk = 1,
        RunChase = 2,
        Jump = 3,
        SitTaskbar = 4,
        Sleep = 5,
        Thunderbolt = 6,
        IronTail = 7,
        VoltTackle = 8,
        EatKetchup = 9,
        EatBerry = 10,
        WaveHappy = 11,
        PetHappy = 12,
        AngrySparks = 13,
        Dragged = 14
    }

    internal sealed class PikachuParticle
    {
        public float X, Y;
        public float VX, VY;
        public float Life, MaxLife;
        public float Size;
        public float Rotation;
        public float Spin;
        public Color MainColor;
        public Color SubColor;
        public int Kind; // 0=Spark, 1=Heart, 2=SleepZ, 3=Note, 4=Dust, 5=Shockwave, 6=Bolt, 8=Star
        public LightningChannel Bolt;
        public bool FollowsEmitter;
        public string Glyph;
    }

    internal struct PikachuAfterimage
    {
        public float X, Y;
        public float Facing;
        public float Scale;
        public float Alpha;
        public float TiltDeg;
    }

    // =========================================================================
    // HD ANIME PIKACHU SPRITE & ELECTRIC STORM VFX RENDERER (60 FPS)
    // =========================================================================
    internal sealed class Pikachu25DRenderer : IDisposable
    {
        private readonly DragonAssetBundle _assets;
        public readonly List<PikachuParticle> Particles = new List<PikachuParticle>();
        public readonly List<PikachuAfterimage> Afterimages = new List<PikachuAfterimage>();
        private readonly Random _rng = new Random(25025);

        public float AnimTime = 0f;
        public float ActionTime = 0f;
        public float SquashX = 1.0f;
        public float SquashY = 1.0f;
        public float BodyTiltDeg = 0f;
        public float SpinDeg = 0f;
        public float IronTailGlow = 0f;
        public float ElectricCharge = 0f;

        private readonly Dictionary<Bitmap, PikachuSpriteMesh> _meshes = new Dictionary<Bitmap, PikachuSpriteMesh>();
        private PikachuAction _visualAction = PikachuAction.Idle;
        private PikachuAction _previousAction = PikachuAction.Idle;
        private PikachuMotionPose _pose, _previousPose;
        private float _blend = 1f;
        private float _gait = 0f;
        private float _turn = 1f;
        private float _prevSpeed = 0f;
        private bool _visualStarted = false;
        private bool _strikeEmitted = false;
        private bool _beamEmitted = false;
        private bool _dashEmitted = false;

        public string SpeechText = "";
        public float SpeechTimer = 0f;

        private float _sparkAccum = 0f;
        private float _zAccum = 0f;
        private float _boltAccum = 0f;
        private float _nextStrike = 0f;
        private float _heartAccum = 0f;

        public Pikachu25DRenderer(DragonAssetBundle assets)
        {
            _assets = assets;
        }

        public void BeginAction(PikachuAction action)
        {
            _previousAction = _visualAction;
            _previousPose = _pose;
            _visualAction = action;
            _blend = _visualStarted ? 0f : 1f;
            _visualStarted = true;
            ActionTime = 0f;
            _sparkAccum = _boltAccum = _heartAccum = _zAccum = 0f;
            _strikeEmitted = _beamEmitted = _dashEmitted = false;
            _nextStrike = 0f;
        }

        public void Dispose()
        {
            foreach (PikachuSpriteMesh m in _meshes.Values) m.Dispose();
            _meshes.Clear();
        }

        public void Say(string text, float duration)
        {
            SpeechText = text;
            SpeechTimer = duration;
        }

        public void SpawnParticlesForBurst(float wx, float wy, float scale, int kind, int count, Color col)
        {
            for (int i = 0; i < count; i++)
            {
                if (Particles.Count > 150) break;
                double ang = _rng.NextDouble() * Math.PI * 2.0;
                float spd = (55f + (float)_rng.NextDouble() * 140f) * scale;
                PikachuParticle p = new PikachuParticle();
                p.X = wx + ((float)_rng.NextDouble() - 0.5f) * 34f * scale;
                p.Y = wy + ((float)_rng.NextDouble() - 0.5f) * 28f * scale;
                p.VX = (float)Math.Cos(ang) * spd;
                p.VY = (float)Math.Sin(ang) * spd - 35f * scale;
                p.MaxLife = 0.45f + (float)_rng.NextDouble() * 0.45f;
                p.Life = p.MaxLife;
                p.Size = (5.5f + (float)_rng.NextDouble() * 6.5f) * scale;
                p.Rotation = (float)(_rng.NextDouble() * 360.0);
                p.Spin = ((float)_rng.NextDouble() - 0.5f) * 260f;
                p.MainColor = col;
                p.SubColor = Color.FromArgb(255, 240, 252, 255);
                p.Kind = kind;
                if (kind == 3) p.Glyph = (_rng.Next(2) == 0) ? "♪" : "♫";
                Particles.Add(p);
            }
        }

        public void SpawnShockwave(float wx, float wy, float startSize, Color col, float duration)
        {
            if (Particles.Count > 160) return;
            PikachuParticle p = new PikachuParticle();
            p.X = wx;
            p.Y = wy;
            p.MaxLife = duration;
            p.Life = duration;
            p.Size = startSize;
            p.MainColor = col;
            p.SubColor = Color.White;
            p.Kind = 5;
            Particles.Add(p);
        }

        private static PointF CheekPos(float wx, float wy, float facing, float scale)
        {
            return new PointF(wx + facing * 16f * scale, wy - 32f * scale);
        }

        // Full cinematic strike (leader, return stroke, re-strikes on the same channel).
        private void SpawnLightningStrike(PointF from, PointF to, float width, Color halo, Color inner, int forkDepth)
        {
            AddBolt(new LightningChannel(_rng, from, to, width, halo, inner, forkDepth, false), from, halo, true);
        }

        // Short crackling arc for charging, trails and angry cheeks.
        public void SpawnLightningBolt(float x1, float y1, float x2, float y2, float scale, Color mainCol, bool withBranch)
        {
            PointF from = new PointF(x1, y1);
            AddBolt(new LightningChannel(_rng, from, new PointF(x2, y2), 2.6f * scale,
                Color.FromArgb(255, 92, 142, 255), mainCol, withBranch ? 1 : 0, true), from, mainCol, false);
        }

        private void AddBolt(LightningChannel bolt, PointF from, Color col, bool followsEmitter)
        {
            if (Particles.Count > 175) return;
            PikachuParticle p = new PikachuParticle();
            p.X = from.X;
            p.Y = from.Y;
            p.MaxLife = p.Life = bolt.Duration;
            p.MainColor = col;
            p.SubColor = Color.White;
            p.Kind = 6;
            p.Bolt = bolt;
            p.FollowsEmitter = followsEmitter;
            Particles.Add(p);
        }

        public void StepVisuals(
            float dt,
            PikachuAction action,
            float wx, float wy,
            float vx, float vy,
            float facing,
            float scale,
            PointF? thunderTarget,
            float duration = 0f, bool held = false)
        {
            dt = PikachuMotion.Clamp(dt, 0f, .1f);
            if (!_visualStarted || _visualAction != action) BeginAction(action);
            AnimTime += dt;
            ActionTime += dt;
            _blend = Math.Min(1f, _blend + dt / .13f);
            if (SpeechTimer > 0f) SpeechTimer = Math.Max(0f, SpeechTimer - dt);
            SquashX += (1f - SquashX) * (1f - (float)Math.Exp(-dt * 11f));
            SquashY += (1f - SquashY) * (1f - (float)Math.Exp(-dt * 11f));

            float speed = (float)Math.Sqrt(vx * vx + vy * vy);
            _prevSpeed = speed;
            // Moving stride is distance-driven, not tied to the WinForms timer.
            float strideFrequency = PikachuMotion.Clamp(speed / Math.Max(.45f, scale) / 72f, 1.2f, 6.4f);
            _gait = (_gait + dt * strideFrequency * 6.2831853f) % 6.2831853f;
            _turn += (facing - _turn) * (1f - (float)Math.Exp(-dt * 19f));
            float dur = duration > .1f ? duration : PikachuMotion.DefaultDuration(action);
            _pose = PikachuMotion.Evaluate(action, ActionTime, AnimTime, dur, speed, vx, vy, facing, held, _gait);
            BodyTiltDeg += (_pose.Tilt - BodyTiltDeg) * (1f - (float)Math.Exp(-dt * 14f));
            SpinDeg = _pose.Spin;
            IronTailGlow += (_pose.TailGlow - IronTailGlow) * (1f - (float)Math.Exp(-dt * 18f));
            ElectricCharge += (_pose.Charge - ElectricCharge) * (1f - (float)Math.Exp(-dt * 17f));

            // Ambient & Action VFX
            if (action == PikachuAction.Sleep)
            {
                _zAccum += dt;
                if (_zAccum >= 0.65f)
                {
                    _zAccum = 0f;
                    PikachuParticle z = new PikachuParticle();
                    z.X = wx - 16f * scale * facing;
                    z.Y = wy - 44f * scale;
                    z.VX = (10f + (float)_rng.NextDouble() * 14f) * facing;
                    z.VY = -28f * scale;
                    z.MaxLife = 2.0f;
                    z.Life = 2.0f;
                    z.Size = 13f * scale;
                    z.MainColor = Color.FromArgb(255, 190, 236, 255);
                    z.SubColor = Color.FromArgb(255, 255, 238, 130);
                    z.Kind = 2;
                    z.Glyph = (_rng.Next(2) == 0) ? "Z" : "z";
                    Particles.Add(z);
                }
            }
            else if (action == PikachuAction.PetHappy || action == PikachuAction.EatKetchup || action == PikachuAction.EatBerry)
            {
                _heartAccum += dt;
                float interval = (action == PikachuAction.PetHappy) ? 0.24f : 0.42f;
                if (_heartAccum >= interval)
                {
                    _heartAccum = 0f;
                    PikachuParticle h = new PikachuParticle();
                    h.X = wx + ((float)_rng.NextDouble() - 0.5f) * 52f * scale;
                    h.Y = wy - 62f * scale;
                    h.VX = ((float)_rng.NextDouble() - 0.5f) * 28f * scale;
                    h.VY = (-42f - (float)_rng.NextDouble() * 26f) * scale;
                    h.MaxLife = 1.15f;
                    h.Life = 1.15f;
                    h.Size = (9f + (float)_rng.NextDouble() * 5f) * scale;
                    h.MainColor = (action == PikachuAction.EatBerry)
                        ? Color.FromArgb(255, 105, 215, 255)
                        : Color.FromArgb(255, 255, 92, 148);
                    h.Kind = 1;
                    Particles.Add(h);
                }
            }
            else if (action == PikachuAction.WaveHappy)
            {
                _heartAccum += dt;
                if (_heartAccum >= 0.34f)
                {
                    _heartAccum = 0f;
                    SpawnParticlesForBurst(wx, wy - 56f * scale, scale, 3, 1, Color.FromArgb(255, 255, 224, 72));
                }
            }

            // Electric attacks use anticipation, peak, and recovery. Warm
            // white/gold cores plus a cool, lower-opacity halo keep the edges readable.
            if (action == PikachuAction.Thunderbolt)
            {
                PointF cheek = CheekPos(wx, wy, facing, scale);
                float cheekX = cheek.X;
                float cheekY = cheek.Y;
                PointF tgt = thunderTarget.HasValue ? thunderTarget.Value
                    : new PointF(wx + facing * 270f * scale, wy - 64f * scale);
                _boltAccum += dt;
                if (_pose.Beam > .12f)
                {
                    if (!_beamEmitted)
                    {
                        _beamEmitted = true;
                        SpawnShockwave(cheekX, cheekY, 16f * scale, Color.FromArgb(255, 255, 222, 85), .38f);
                        SpawnParticlesForBurst(cheekX, cheekY, scale * .8f, 0, 9, Color.FromArgb(255, 255, 235, 108));
                    }
                    // One readable channel at a time; each overlaps the dying tail of the last.
                    if (_boltAccum >= _nextStrike)
                    {
                        _boltAccum = 0f;
                        _nextStrike = .15f + (float)_rng.NextDouble() * .07f;
                        float power = .6f + _pose.Beam * .4f;
                        Color halo = Color.FromArgb(255, 84, 128, 255);
                        SpawnLightningStrike(cheek, tgt, 4.2f * scale * power, halo, Color.FromArgb(255, 255, 238, 150), 2);
                        if (_rng.NextDouble() < .55)
                        {
                            PointF side = new PointF(
                                tgt.X + ((float)_rng.NextDouble() - .5f) * 70f * scale,
                                tgt.Y + ((float)_rng.NextDouble() - .5f) * 60f * scale);
                            SpawnLightningStrike(cheek, side, 1.9f * scale * power, halo, Color.FromArgb(255, 176, 208, 255), 1);
                        }
                        SpawnParticlesForBurst(tgt.X, tgt.Y, scale * .55f, 0, 3, Color.FromArgb(255, 255, 236, 160));
                    }
                }
                else if (_pose.Charge > .12f && !_beamEmitted && _boltAccum >= .09f)
                {
                    _boltAccum %= .09f;
                    double a = _rng.NextDouble() * Math.PI * 2;
                    float len = (27f + 36f * _pose.Charge) * scale;
                    SpawnLightningBolt(cheekX, cheekY, cheekX + (float)Math.Cos(a)*len,
                        cheekY + (float)Math.Sin(a)*len, scale * .55f, Color.FromArgb(255, 255, 219, 64), false);
                }
            }
            else if (action == PikachuAction.VoltTackle)
            {
                _sparkAccum += dt;
                if (_pose.Dash > .10f && !_dashEmitted)
                {
                    _dashEmitted = true;
                    SpawnShockwave(wx, wy - 35f * scale, 18f * scale, Color.FromArgb(255, 255, 225, 70), .32f);
                    SpawnParticlesForBurst(wx, wy - 22f * scale, scale, 0, 9, Color.FromArgb(255, 255, 224, 91));
                }
                if (_pose.Dash > .12f && speed > 25f && _sparkAccum >= .040f)
                {
                    _sparkAccum %= .040f;
                    PikachuAfterimage img = new PikachuAfterimage();
                    img.X = wx; img.Y = wy; img.Facing = facing; img.Scale = scale;
                    img.Alpha = .63f * _pose.Dash; img.TiltDeg = BodyTiltDeg;
                    Afterimages.Add(img);
                    if (Afterimages.Count > 8) Afterimages.RemoveAt(0);
                    float trail = (50f + Math.Min(90f, speed * .08f)) * scale;
                    float bx = wx - facing * trail;
                    float by = wy - 37f * scale;
                    SpawnLightningBolt(wx + facing * 15f * scale, by, bx, by + ((float)_rng.NextDouble()-.5f)*40f*scale,
                        scale * .82f, Color.FromArgb(255, 255, 226, 58), true);
                    SpawnParticlesForBurst(wx - facing * 28f * scale, wy - 28f * scale, scale * .8f, 0, 2, Color.FromArgb(255, 255, 236, 95));
                }
                else if (_pose.Charge > .15f && !_dashEmitted && _sparkAccum >= .09f)
                {
                    _sparkAccum %= .09f;
                    SpawnLightningBolt(wx + facing * 24f * scale, wy - 44f * scale,
                        wx + facing * 49f * scale, wy - (24f + (float)_rng.NextDouble() * 45f) * scale,
                        scale * .48f, Color.FromArgb(255,255,226,66), false);
                }
            }
            else if (action == PikachuAction.AngrySparks)
            {
                _sparkAccum += dt;
                if (_sparkAccum >= 0.075f && _pose.Charge > .12f)
                {
                    _sparkAccum = 0f;
                    float sx = wx + (((_rng.Next(2) == 0) ? 1f : -1f) * 26f * scale);
                    float sy = wy - 44f * scale;
                    float tx = sx + ((float)_rng.NextDouble() - 0.5f) * 85f * scale;
                    float ty = sy + ((float)_rng.NextDouble() - 0.5f) * 75f * scale;
                    SpawnLightningBolt(sx, sy, tx, ty, scale * 0.80f, Color.FromArgb(255, 85, 222, 255), false);
                    SpawnParticlesForBurst(sx, sy, scale * 0.72f, 0, 1, Color.FromArgb(255, 255, 225, 65));
                }
            }
            else if (action == PikachuAction.IronTail)
            {
                if (_pose.Strike > .22f && !_strikeEmitted)
                {
                    _strikeEmitted = true;
                    SpawnShockwave(wx + facing * 34f * scale, wy - 45f * scale, 22f * scale,
                        Color.FromArgb(255, 195, 231, 255), .38f);
                    SpawnParticlesForBurst(wx + facing * 36f * scale, wy - 45f * scale, scale, 8, 11,
                        Color.FromArgb(255, 218, 246, 255));
                }
                _sparkAccum += dt;
                if (_pose.Strike > .10f && _sparkAccum >= .076f)
                {
                    _sparkAccum %= .076f;
                    SpawnParticlesForBurst(wx, wy - 40f * scale, scale * .78f, 8, 2, Color.FromArgb(255, 215, 245, 255));
                }
            }
            else if (action == PikachuAction.RunChase && speed > 165f)
            {
                // Subtle dust trails for ordinary running (electric effects reserved for attacks).
                _sparkAccum += dt;
                if (_sparkAccum >= 0.075f)
                {
                    _sparkAccum = 0f;
                    PikachuParticle sp = new PikachuParticle();
                    sp.X = wx - facing * 26f * scale + ((float)_rng.NextDouble() - 0.5f) * 18f * scale;
                    sp.Y = wy - 26f * scale + ((float)_rng.NextDouble() - 0.5f) * 22f * scale;
                    sp.VX = -vx * 0.16f + ((float)_rng.NextDouble() - 0.5f) * 35f;
                    sp.VY = -vy * 0.16f + ((float)_rng.NextDouble() - 0.5f) * 35f;
                    sp.MaxLife = 0.34f;
                    sp.Life = 0.34f;
                    sp.Size = (4.8f + (float)_rng.NextDouble() * 4.2f) * scale;
                    sp.MainColor = Color.FromArgb(255, 224, 207, 171);
                    sp.SubColor = Color.White;
                    sp.Kind = 4;
                    Particles.Add(sp);
                }
            }

            // Update afterimages
            for (int i = Afterimages.Count - 1; i >= 0; i--)
            {
                PikachuAfterimage a = Afterimages[i];
                a.Alpha -= dt * 3.4f;
                if (a.Alpha <= 0.02f) Afterimages.RemoveAt(i);
                else Afterimages[i] = a;
            }

            // Update particles
            for (int i = Particles.Count - 1; i >= 0; i--)
            {
                PikachuParticle p = Particles[i];
                p.Life -= dt;
                if (p.Life <= 0f)
                {
                    Particles.RemoveAt(i);
                    continue;
                }
                p.X += p.VX * dt;
                p.Y += p.VY * dt;
                p.Rotation += p.Spin * dt;
                if (p.Kind == 0 || p.Kind == 8)
                {
                    p.VY += 90f * dt;
                    p.VX *= (1f - Math.Min(0.8f, dt * 2.5f));
                }
                else if (p.Kind == 4)
                {
                    p.VX *= Math.Max(0f,1f-dt*4f);
                    p.VY -= 14f*dt;
                    p.Size += 12f*scale*dt;
                }
                else if (p.Kind == 1 || p.Kind == 2 || p.Kind == 3)
                {
                    p.X += (float)Math.Sin(AnimTime * 5f + i) * 14f * dt;
                }
                else if (p.Kind == 5)
                {
                    p.Size += dt * 210f * scale;
                }
            }
        }

        private Bitmap PickSpriteForAction(PikachuAction action, float speed, out float baseVisualHeight, out bool spriteNaturallyFacesRight, out int rig)
        {
            spriteNaturallyFacesRight = true;
            baseVisualHeight = 116f; rig = 0;
            switch (action)
            {
                case PikachuAction.Sleep:
                    baseVisualHeight = 86f; rig = 3;
                    spriteNaturallyFacesRight = false;
                    return _assets.PikachuSleep ?? _assets.PikachuIdle;
                case PikachuAction.Thunderbolt:
                case PikachuAction.AngrySparks:
                case PikachuAction.IronTail:
                    baseVisualHeight = 112f; rig = 2;
                    return _assets.PikachuAttack ?? _assets.PikachuIdle;
                case PikachuAction.RunChase:
                case PikachuAction.Walk:
                case PikachuAction.VoltTackle:
                case PikachuAction.Jump:
                    baseVisualHeight = 94f; rig = 1;
                    return _assets.PikachuRun ?? _assets.PikachuIdle;
                case PikachuAction.EatKetchup:
                    baseVisualHeight = 118f; rig = 4;
                    return _assets.PikachuKetchup ?? _assets.PikachuIdle;
                default:
                    return _assets.PikachuIdle;
            }
        }

        private static void DrawWithAlpha(Graphics g, Bitmap bmp, RectangleF dst, float alpha, bool tint)
        {
            if (alpha <= .005f) return;
            if (alpha >= .999f && !tint)
            {
                g.DrawImage(bmp, dst);
                return;
            }
            using (ImageAttributes attr = new ImageAttributes())
            {
                ColorMatrix m = new ColorMatrix();
                m.Matrix00 = tint ? 1.0f : 1f;
                m.Matrix11 = tint ? .93f : 1f;
                m.Matrix22 = tint ? .64f : 1f;
                m.Matrix33 = PikachuMotion.Unit(alpha);
                attr.SetColorMatrix(m, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                PointF[] points = new PointF[] { new PointF(dst.Left, dst.Top), new PointF(dst.Right,dst.Top), new PointF(dst.Left,dst.Bottom) };
                g.DrawImage(bmp, points, new RectangleF(0,0,bmp.Width,bmp.Height), GraphicsUnit.Pixel, attr);
            }
        }

        private void RenderPose(Graphics g, Bitmap bmp, int rig, PikachuMotionPose p, float baseH,
            bool natRight, float sx, float sy, float scale, float alpha, bool previous)
        {
            if (bmp == null || alpha <= .005f) return;
            float drawH = baseH * scale;
            float drawW = drawH * bmp.Width / bmp.Height;
            float turn = Math.Abs(_turn) < .10f ? (_turn < 0 ? -.10f : .10f) : _turn;
            float flip = natRight ? turn : -turn;
            float tilt = previous ? p.Tilt : BodyTiltDeg;
            GraphicsState st = g.Save();
            try
            {
                g.TranslateTransform(sx,sy + p.Bob * scale);
                if (Math.Abs(p.Spin) > .5f)
                {
                    g.TranslateTransform(0f,-drawH*.48f);
                    g.RotateTransform(p.Spin);
                    g.TranslateTransform(0f,drawH*.48f);
                }
                g.RotateTransform(tilt);
                g.ScaleTransform(flip * Math.Max(.75f,p.X) * SquashX, Math.Max(.75f,p.Y) * SquashY);
                if (previous)
                {
                    // The previous static pose is visible only during a short
                    // blend; current pose always receives the deforming mesh.
                    DrawWithAlpha(g,bmp,new RectangleF(-drawW*.5f,-drawH,drawW,drawH),alpha,false);
                }
                else
                {
                    PikachuSpriteMesh mesh;
                    // Render only the detail the display can resolve. Large
                    // pets use the original full-resolution artwork.
                    int maxDimension = scale >= 1.55f ? Math.Max(bmp.Width,bmp.Height) : Math.Min(240,Math.Max(bmp.Width,bmp.Height));
                    if (!_meshes.TryGetValue(bmp,out mesh) || mesh.MaxDimension != maxDimension)
                    {
                        if (mesh != null) mesh.Dispose();
                        mesh=new PikachuSpriteMesh(bmp,maxDimension);
                        _meshes[bmp]=mesh;
                    }
                    Bitmap frame=mesh.Frame(bmp==_assets.PikachuIdle ? 0 : rig,p);
                    float xPad=mesh.Padding * drawW / mesh.SourceWidth;
                    float yPad=mesh.Padding * drawH / mesh.SourceHeight;
                    DrawWithAlpha(g,frame,new RectangleF(-drawW*.5f-xPad,-drawH-yPad,drawW+2*xPad,drawH+2*yPad),alpha,false);
                    if (p.Charge > .04f)
                    {
                        // Light anchored to the supplied sprite's actual cheek,
                        // projected with the same transform as the body.
                        float cx = rig==2 ? .61f : rig==1 ? .71f : .24f;
                        float cy = rig==2 ? .73f : rig==1 ? .54f : .46f;
                        float pulse = .8f + .2f * PikachuMotion.Sin(AnimTime * 25f);
                        float rr=drawH*(.065f+.033f*p.Charge);
                        using (GraphicsPath path=new GraphicsPath())
                        {
                            path.AddEllipse(-drawW*.5f+drawW*cx-rr,-drawH+drawH*cy-rr,2*rr,2*rr);
                            using (PathGradientBrush br=new PathGradientBrush(path))
                            {
                                br.CenterColor=Color.FromArgb((int)(195*alpha*p.Charge*pulse),255,249,178);
                                br.SurroundColors=new Color[]{Color.FromArgb(0,255,205,58)};
                                g.FillPath(br,path);
                            }
                        }
                    }
                }
            }
            finally {g.Restore(st);}
        }

        // =====================================================================
        // MAIN HD ANIME PIKACHU RENDER PASS
        // =====================================================================
        public void RenderPikachuScene(
            Graphics g,
            float originX, float originY,
            float wx, float wy,
            float facing,
            float scale,
            PikachuAction action,
            float speed,
            bool isOnNest,
            float? groundY = null)
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            float sx = wx - originX;
            float sy = wy - originY;

            // 1. Soft grounding shadow (subtle when running/floating, warmer when resting on Cloud Nest)
            float shW = (action == PikachuAction.Sleep ? 88f : 72f) * scale;
            float shH = 16f * scale;
            int shAlpha = isOnNest ? 85 : (action == PikachuAction.Dragged ? 0 : 52);
            float height = groundY.HasValue ? Math.Max(0f,groundY.Value-wy) : 0f;
            float shY = groundY.HasValue ? groundY.Value-originY : sy;
            float shadowFade = 1f - .62f*PikachuMotion.Unit(height/Math.Max(1f,100f*scale));
            shW *= .78f + .22f*shadowFade; shH *= .78f + .22f*shadowFade;
            shAlpha=(int)(shAlpha*shadowFade);
            if (shAlpha > 4)
            {
                using (GraphicsPath sp = new GraphicsPath())
                {
                    sp.AddEllipse(sx - shW * 0.5f, shY - shH * 0.45f + 2f * scale, shW, shH);
                    using (PathGradientBrush pgb = new PathGradientBrush(sp))
                    {
                        pgb.CenterColor = Color.FromArgb(shAlpha, 20, 14, 28);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, 20, 14, 28) };
                        g.FillPath(pgb, sp);
                    }
                }
            }

            // 2. Volt Tackle Electric Comet Afterimages
            for (int i = 0; i < Afterimages.Count; i++)
            {
                PikachuAfterimage a = Afterimages[i];
                float ax = a.X - originX;
                float ay = a.Y - originY;
                Bitmap ghost = _assets.PikachuRun;
                if (ghost != null)
                {
                    float gh = 94f * a.Scale;
                    float gw = gh * ghost.Width / ghost.Height;
                    GraphicsState gs = g.Save();
                    g.TranslateTransform(ax, ay);
                    g.RotateTransform(a.TiltDeg);
                    g.ScaleTransform(a.Facing,1f);
                    DrawWithAlpha(g,ghost,new RectangleF(-gw*.5f,-gh,gw,gh),a.Alpha*.5f,true);
                    g.Restore(gs);
                }
                float rad = 56f * a.Scale;
                using (GraphicsPath gp = new GraphicsPath())
                {
                    gp.AddEllipse(ax - rad, ay - rad * 1.4f, rad * 2f, rad * 1.55f);
                    using (PathGradientBrush pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = Color.FromArgb((int)(155 * a.Alpha), 255, 238, 72);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, 75, 224, 255) };
                        g.FillPath(pgb, gp);
                    }
                }
            }

            // 3. Dramatic Electric Storm Aura behind Pikachu during Thunderbolt / VoltTackle / AngrySparks!
            if (ElectricCharge > 0.04f)
            {
                float pulse = 1.0f + (float)Math.Sin(AnimTime * 16f) * 0.045f;
                float ar = (52f + 30f * ElectricCharge) * scale * pulse;
                using (GraphicsPath ap = new GraphicsPath())
                {
                    ap.AddEllipse(sx - ar, sy - 50f * scale - ar, ar * 2f, ar * 2f);
                    using (PathGradientBrush pgb = new PathGradientBrush(ap))
                    {
                        pgb.CenterColor = Color.FromArgb((int)(122 * ElectricCharge), 255, 220, 74);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, 255, 192, 45) };
                        g.FillPath(pgb, ap);
                    }
                }
            }
            if (IronTailGlow > 0.04f && _pose.Strike > .03f)
            {
                float rSpin = (60f + 14f * _pose.Strike) * scale;
                using (Pen pArc1 = new Pen(Color.FromArgb((int)(215 * IronTailGlow * _pose.Strike), 232, 248, 255), 6.0f * scale))
                using (Pen pArc2 = new Pen(Color.FromArgb((int)(135 * IronTailGlow * _pose.Strike), 105, 215, 255), 12f * scale))
                {
                    pArc1.StartCap = pArc1.EndCap = LineCap.Round;
                    pArc2.StartCap = pArc2.EndCap = LineCap.Round;
                    float startA = SpinDeg + (facing > 0f ? -155f : 25f);
                    g.DrawArc(pArc2, sx - rSpin, sy - 48f * scale - rSpin, rSpin * 2f, rSpin * 2f, startA, 135f);
                    g.DrawArc(pArc1, sx - rSpin, sy - 48f * scale - rSpin, rSpin * 2f, rSpin * 2f, startA + 10f, 115f);
                    g.DrawArc(pArc1, sx - rSpin * 0.84f, sy - 48f * scale - rSpin * 0.84f, rSpin * 1.68f, rSpin * 1.68f, startA + 185f, 95f);
                }
            }

            // 4. Deforming sprite, eased between the existing artwork poses.
            float baseH; bool natRight; int rig;
            Bitmap bmp = PickSpriteForAction(action,speed,out baseH,out natRight,out rig);
            float blend = PikachuMotion.Ease(_blend);
            if (blend < .999f)
            {
                float prevH; bool prevRight; int prevRig;
                Bitmap prev = PickSpriteForAction(_previousAction,_prevSpeed,out prevH,out prevRight,out prevRig);
                if (prev != bmp)
                    RenderPose(g,prev,prevRig,_previousPose,prevH,prevRight,sx,sy,scale,1f-blend,true);
                else blend = 1f;
            }
            RenderPose(g,bmp,rig,_pose,baseH,natRight,sx,sy,scale,blend,false);

            // 5. Foreground VFX Particles (Blue-White-Gold Lightning Storm, Hearts, Zzz, Stars)
            RenderParticles(g, originX, originY, scale, CheekPos(wx, wy, facing, scale));

            // 6. Clean Anime Speech Bubble clearly above Pikachu's ears
            if (SpeechTimer > 0.05f && !string.IsNullOrEmpty(SpeechText))
            {
                float bubbleY = sy - ((action == PikachuAction.Sleep ? 98f : 132f) * scale);
                DrawSpeechBubble(g, sx, bubbleY, scale, SpeechText, Math.Min(1f, SpeechTimer * 2.2f));
            }
        }

        private void RenderParticles(Graphics g, float ox, float oy, float scale, PointF cheek)
        {
            for (int i = 0; i < Particles.Count; i++)
            {
                PikachuParticle p = Particles[i];
                float t = Math.Max(0f, Math.Min(1f, p.Life / p.MaxLife));
                int a = (int)(255 * t);
                if (a <= 4) continue;

                float px = p.X - ox;
                float py = p.Y - oy;

                if (p.Kind == 6)
                {
                    p.Bolt.Draw(g, ox, oy, p.MaxLife - p.Life, p.FollowsEmitter ? (PointF?)cheek : null);
                }
                else if (p.Kind == 5)
                {
                    float r = p.Size;
                    using (Pen pGlow = new Pen(Color.FromArgb((int)(a * 0.48f), p.MainColor), 8f * scale * t))
                    using (Pen pCore = new Pen(Color.FromArgb(a, p.SubColor), 2.3f * scale * t))
                    {
                        g.DrawEllipse(pGlow, px - r, py - r, r * 2f, r * 2f);
                        g.DrawEllipse(pCore, px - r, py - r, r * 2f, r * 2f);
                    }
                }
                else if (p.Kind == 0)
                {
                    // Hot electric spark: a motion-blurred streak along its velocity.
                    float tx = px - p.VX * .055f, ty = py - p.VY * .055f;
                    using (Pen pGlow = new Pen(Color.FromArgb((int)(a * .35f), p.MainColor), Math.Max(1.5f, p.Size * .55f * t)))
                    using (Pen pCore = new Pen(Color.FromArgb(a, p.SubColor), Math.Max(1f, p.Size * .20f * t)))
                    {
                        pGlow.StartCap = pGlow.EndCap = LineCap.Round;
                        pCore.StartCap = pCore.EndCap = LineCap.Round;
                        g.DrawLine(pGlow, tx, ty, px, py);
                        g.DrawLine(pCore, tx, ty, px, py);
                    }
                }
                else if (p.Kind == 4)
                {
                    float r=p.Size;
                    using (SolidBrush dust=new SolidBrush(Color.FromArgb((int)(a*.33f),p.MainColor)))
                        g.FillEllipse(dust,px-r,py-r*.55f,2f*r,1.1f*r);
                }
                else if (p.Kind == 1)
                {
                    float r = p.Size * (0.75f + (1f - t) * 0.35f);
                    DrawHeart(g, px, py, r, Color.FromArgb(a, p.MainColor));
                }
                else if (p.Kind == 2 || p.Kind == 3)
                {
                    float fSz = Math.Max(7.5f, p.Size * (0.85f + (1f - t) * 0.45f));
                    using (Font f = new Font("Segoe UI", fSz, FontStyle.Bold))
                    using (SolidBrush bSh = new SolidBrush(Color.FromArgb(a * 2 / 3, 22, 16, 36)))
                    using (SolidBrush bTx = new SolidBrush(Color.FromArgb(a, p.MainColor)))
                    {
                        string gl = string.IsNullOrEmpty(p.Glyph) ? "Z" : p.Glyph;
                        g.DrawString(gl, f, bSh, px + 1.5f, py + 1.5f);
                        g.DrawString(gl, f, bTx, px, py);
                    }
                }
                else if (p.Kind == 8)
                {
                    float r = p.Size * t;
                    using (Pen pS = new Pen(Color.FromArgb(a, p.MainColor), 2.3f))
                    using (Pen pC = new Pen(Color.FromArgb(a, Color.White), 1.1f))
                    {
                        pS.StartCap = pS.EndCap = LineCap.Triangle;
                        g.DrawLine(pS, px - r, py, px + r, py);
                        g.DrawLine(pS, px, py - r, px, py + r);
                        g.DrawLine(pC, px - r * 0.7f, py, px + r * 0.7f, py);
                        g.DrawLine(pC, px, py - r * 0.7f, px, py + r * 0.7f);
                    }
                }
                else
                {
                    float r = p.Size * (0.4f + 0.6f * t);
                    using (SolidBrush bGlow = new SolidBrush(Color.FromArgb((int)(a * 0.48f), p.MainColor)))
                    using (SolidBrush bCore = new SolidBrush(Color.FromArgb(a, p.SubColor)))
                    {
                        g.FillEllipse(bGlow, px - r * 1.45f, py - r * 1.45f, r * 2.9f, r * 2.9f);
                        g.FillEllipse(bCore, px - r * 0.6f, py - r * 0.6f, r * 1.2f, r * 1.2f);
                    }
                }
            }
        }

        private static void DrawHeart(Graphics g, float cx, float cy, float r, Color col)
        {
            using (GraphicsPath hp = new GraphicsPath())
            {
                hp.AddBezier(new PointF(cx, cy + r * 0.9f), new PointF(cx - r * 1.25f, cy + r * 0.1f), new PointF(cx - r * 1.1f, cy - r * 0.95f), new PointF(cx, cy - r * 0.3f));
                hp.AddBezier(new PointF(cx, cy - r * 0.3f), new PointF(cx + r * 1.1f, cy - r * 0.95f), new PointF(cx + r * 1.25f, cy + r * 0.1f), new PointF(cx, cy + r * 0.9f));
                hp.CloseFigure();
                using (SolidBrush br = new SolidBrush(col))
                using (Pen p = new Pen(Color.FromArgb(col.A, 255, 225, 238), 1.0f))
                {
                    g.FillPath(br, hp);
                    g.DrawPath(p, hp);
                }
            }
        }

        private static void DrawSpeechBubble(Graphics g, float cx, float cy, float scale, string text, float alpha01)
        {
            int a = (int)(242 * Math.Max(0f, Math.Min(1f, alpha01)));
            if (a < 10) return;

            using (Font f = new Font("Segoe UI", Math.Max(8.2f, 9.2f * Math.Min(1.25f, scale)), FontStyle.Bold))
            {
                SizeF sz = g.MeasureString(text, f);
                float padX = 11f;
                float padY = 5f;
                float bw = sz.Width + padX * 2f;
                float bh = sz.Height + padY * 2f;
                float bx = cx - bw * 0.5f;
                float by = cy - bh;

                using (GraphicsPath bp = UiDraw.RoundRect(bx, by, bw, bh, 11f))
                using (SolidBrush brBg = new SolidBrush(Color.FromArgb(a, 255, 252, 232)))
                using (Pen pRim = new Pen(Color.FromArgb(a, 235, 165, 24), 1.8f))
                using (SolidBrush brTxt = new SolidBrush(Color.FromArgb(a, 68, 36, 12)))
                {
                    g.FillPath(brBg, bp);
                    g.DrawPath(pRim, bp);

                    PointF[] tri = new PointF[]
                    {
                        new PointF(cx - 5f, by + bh - 1f),
                        new PointF(cx + 5f, by + bh - 1f),
                        new PointF(cx, by + bh + 6.5f)
                    };
                    g.FillPolygon(brBg, tri);
                    g.DrawLine(pRim, tri[0], tri[2]);
                    g.DrawLine(pRim, tri[1], tri[2]);

                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(text, f, brTxt, new RectangleF(bx, by, bw, bh), sf);
                }
            }
        }
    }

    // =========================================================================
    // FULL-SCREEN FREE-ROAMING PIKACHU OVERLAY (CHASES CURSOR LIKE THE DRAGON!)
    // =========================================================================
    internal sealed class PikachuOverlayForm : Form
    {
        private readonly DragonStateData _state;
        private readonly CloudNestForm _nestForm;
        private readonly Pikachu25DRenderer _renderer;
        private readonly Random _rng = new Random(9925);

        private LayeredCanvas _canvas;
        private int _canvasW = 680;
        private int _canvasH = 540;
        private bool _appliedClickThrough = false;

        // Free 2D screen coordinates (just like the Dragon!)
        private float _x;
        private float _y;
        private float _vx = 0f;
        private float _vy = 0f;
        private float _facing = 1f;

        private bool _isPerchedOnNest = false;
        private float _offScreenVisibility = 1.0f;
        private bool _hasOffScreenTarget = false;
        private PointF _offScreenExitTarget;

        private PikachuAction _action = PikachuAction.Idle;
        private float _actionDuration = 2.6f;
        private float _actionElapsed = 0f;
        private bool _manualActionLocked = false;
        private PointF _roamTarget;
        private PointF _actionOrigin;
        private PointF _actionEnd;
        private float _leapHeight;

        private Point _lastCursor = Point.Empty;
        private double _idleSeconds = 0.0;
        private bool _prevMidDown = false;
        private float _midHoldSec = 0f;
        private bool _midThunderActive = false;

        // Direct Mouse Interaction (Pet, Rapid Poke -> Angry, Drag & Drop, Right-Click Menu!)
        private bool _mouseDown = false;
        private bool _isDragging = false;
        private Point _dragStartScreen;
        private float _dragStartX;
        private float _dragStartY;
        private float _prevDragX;
        private float _prevDragY;
        private readonly Queue<DateTime> _rapidPokeTimes = new Queue<DateTime>();

        public event Action<Point> RightClickMenuRequested;

        public PikachuAction CurrentAction { get { return _action; } }
        public Point PetPosition { get { return new Point((int)_x, (int)_y); } }
        public bool IsCalm { get { return _offScreenVisibility <= 0.01f || IsSleepingAtNest; } }
        public bool IsSleepingAtNest { get { return _isPerchedOnNest && _action == PikachuAction.Sleep && !_state.NestHidden; } }

        public PikachuOverlayForm(DragonStateData state, CloudNestForm nestForm, DragonAssetBundle assets)
        {
            _state = state;
            _nestForm = nestForm;
            _renderer = new Pikachu25DRenderer(assets);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Cursor = Cursors.Hand;

            PointF perch = _nestForm.GetPerchScreenPoint();
            _x = perch.X;
            _y = perch.Y + 18f;
            _roamTarget = new PointF(_x - 160f, _y - 120f);

            EnsureCanvasForScale();

            MouseDown += OnPikachuMouseDown;
            MouseMove += OnPikachuMouseMove;
            MouseUp += OnPikachuMouseUp;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                            | NativeMethods.WS_EX_TOPMOST
                            | NativeMethods.WS_EX_TOOLWINDOW
                            | NativeMethods.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                m.Result = new IntPtr(NativeMethods.MA_NOACTIVATE);
                return;
            }
            base.WndProc(ref m);
        }

        private float GetEffectivePikachuScale()
        {
            // When equipped as the active main Skin, respect UserDragonScale * PikachuScale smoothly!
            float s = _state.PikachuScale;
            if (_state.PetMode == PetDisplayMode.PikachuOnly)
            {
                s = Math.Max(0.42f, Math.Min(2.20f, _state.UserDragonScale * _state.PikachuScale));
            }
            return Math.Max(0.45f, Math.Min(2.20f, s));
        }

        private void EnsureCanvasForScale()
        {
            float sc = GetEffectivePikachuScale();
            int dw = Math.Max(580, Math.Min(1200, (int)Math.Round(740f * Math.Max(0.85f, sc))));
            int dh = Math.Max(480, Math.Min(1000, (int)Math.Round(600f * Math.Max(0.85f, sc))));
            if (_canvas == null || _canvasW != dw || _canvasH != dh)
            {
                if (_canvas != null) _canvas.Dispose();
                _canvasW = dw;
                _canvasH = dh;
                _canvas = new LayeredCanvas(_canvasW, _canvasH);
                Size = new Size(_canvasW, _canvasH);
            }
        }

        private void SyncClickThrough()
        {
            bool wantClickThrough = !_state.PikachuInteractive;
            if (wantClickThrough != _appliedClickThrough && IsHandleCreated)
            {
                _appliedClickThrough = wantClickThrough;
                NativeMethods.SetClickThrough(Handle, wantClickThrough);
            }
        }

        public void ResetToTaskbarCorner()
        {
            PointF perch = _nestForm.GetPerchScreenPoint();
            _x = perch.X;
            _y = perch.Y + 18f;
            _vx = 0f;
            _vy = 0f;
            _offScreenVisibility = 1.0f;
            _hasOffScreenTarget = false;
            TriggerAction(PikachuAction.WaveHappy, 2.2f, true);
        }

        public void ShowcaseArrival()
        {
            _offScreenVisibility = 1.0f;
            _hasOffScreenTarget = false;
            _idleSeconds = 0.0;
            NativeMethods.POINT cur;
            NativeMethods.GetCursorPos(out cur);
            _x = cur.X - 90f;
            _y = cur.Y + 45f;
            TriggerAction(PikachuAction.Thunderbolt, 1.8f, true);
            _renderer.Say("⚡ Pika-Pika!!", 2.2f);
        }

        public void OnGlobalUserInput(bool isClick, Point pt)
        {
            _idleSeconds = 0.0;
            if (_action == PikachuAction.Sleep && !_manualActionLocked)
            {
                _isPerchedOnNest = false;
                _action = PikachuAction.RunChase;
                _actionElapsed = 0f;
                _actionDuration = 2.0f;
                _renderer.Say("Pika! ♪", 1.4f);
            }
            else if (isClick && _offScreenVisibility > 0.2f && _rng.NextDouble() < 0.16)
            {
                float sc = GetEffectivePikachuScale();
                _renderer.SquashX = 1.12f;
                _renderer.SquashY = 0.89f;
                _renderer.SpawnParticlesForBurst(_x, _y - 54f * sc, sc * 0.78f, 0, 3, Color.FromArgb(255, 95, 232, 255));
            }
        }

        public void TriggerAction(PikachuAction act, float durationSec, bool manualLock)
        {
            _action = act;
            _actionElapsed = 0f;
            _actionDuration = Math.Max(.35f, durationSec);
            _manualActionLocked = manualLock;
            _renderer.BeginAction(act);
            _offScreenVisibility = 1.0f;
            _hasOffScreenTarget = false;
            _idleSeconds = 0.0;
            _isPerchedOnNest = false;
            float sc = GetEffectivePikachuScale();
            _actionOrigin = new PointF(_x,_y);
            _actionEnd = _actionOrigin;
            _leapHeight = 0f;
            if (act == PikachuAction.Jump || act == PikachuAction.IronTail || act == PikachuAction.VoltTackle)
            {
                Rectangle area = Screen.FromPoint(new Point((int)_x,(int)_y)).WorkingArea;
                bool dash = act == PikachuAction.VoltTackle;
                float reach = (dash ? 660f : act == PikachuAction.IronTail ? 142f : 112f) * sc;
                float margin = Math.Min(area.Width*.20f, 80f*sc);
                float left = area.Left + margin, right = area.Right - margin;
                float front = _facing > 0f ? right - _x : _x - left;
                float back = _facing > 0f ? _x - left : right - _x;
                if (front < reach*.45f && back > front) _facing = -_facing;
                float endX = PikachuMotion.Clamp(_x + _facing * reach,left,right);
                // Avoid a tiny teleport if the pet is already outside the safe margin.
                if ((endX - _x)*_facing < 0f) endX = _x;
                _actionEnd = new PointF(endX,_y);
                float requestedHeight = (act == PikachuAction.IronTail ? 86f : dash ? 12f : 92f)*sc;
                _leapHeight = Math.Min(requestedHeight,Math.Max(0f,_y-area.Top-125f*sc));
                _vx = _vy = 0f;
            }

            switch (act)
            {
                case PikachuAction.Jump:
                    // The timed leap curve first crouches, then launches/lands.
                    _renderer.Say("Pika-hop!", 1.4f);
                    break;

                case PikachuAction.Thunderbolt:
                    _vx = 0f;
                    _vy = 0f;
                    _renderer.Say("⚡ Pika-CHUUUU!!", durationSec);
                    break;

                case PikachuAction.IronTail:
                    _renderer.Say("★ IRON TAIL!!", durationSec);
                    break;

                case PikachuAction.VoltTackle:
                    _renderer.Say("⚡ VOLT TACKLE!!", durationSec);
                    break;

                case PikachuAction.EatKetchup:
                    _vx = 0f; _vy = 0f;
                    _renderer.Say("Ketchup! Pika~ ♥", durationSec);
                    break;

                case PikachuAction.EatBerry:
                    _vx = 0f; _vy = 0f;
                    _renderer.Say("Oran Berry! Yum~ ♥", durationSec);
                    break;

                case PikachuAction.WaveHappy:
                    _vx = 0f; _vy = 0f;
                    _renderer.Say("Pika-Pika! ♪", durationSec);
                    _renderer.SpawnParticlesForBurst(_x, _y - 62f * sc, sc, 8, 5, Color.FromArgb(255, 255, 228, 85));
                    break;

                case PikachuAction.PetHappy:
                    _vx = 0f; _vy = 0f;
                    _renderer.SquashX = 1.15f;
                    _renderer.SquashY = 0.87f;
                    _renderer.Say("Chu~ ♥", durationSec);
                    _renderer.SpawnParticlesForBurst(_x, _y - 64f * sc, sc, 1, 5, Color.FromArgb(255, 255, 95, 152));
                    break;

                case PikachuAction.AngrySparks:
                    _vx = 0f; _vy = 0f;
                    _renderer.SquashX = 1.16f;
                    _renderer.SquashY = 0.86f;
                    _renderer.Say("Pika-CHU!! #!", durationSec);
                    _renderer.SpawnShockwave(_x, _y - 46f * sc, 16f * sc, Color.FromArgb(255, 95, 225, 255), 0.45f);
                    break;

                case PikachuAction.Sleep:
                    _renderer.Say("Zzz...", 1.8f);
                    break;

                case PikachuAction.Walk:
                {
                    Rectangle wa = Screen.FromPoint(new Point((int)_x, (int)_y)).WorkingArea;
                    _roamTarget = new PointF(
                        wa.Left + 100f + (float)_rng.NextDouble() * Math.Max(140f, wa.Width - 200f),
                        wa.Top + 140f + (float)_rng.NextDouble() * Math.Max(140f, wa.Height - 240f));
                    break;
                }
            }
        }

        private void OnPikachuMouseDown(object sender, MouseEventArgs e)
        {
            if (!_state.PikachuInteractive) return;
            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);

            if (e.Button == MouseButtons.Right)
            {
                if (RightClickMenuRequested != null) RightClickMenuRequested(new Point(pt.X, pt.Y));
                return;
            }

            if (e.Button == MouseButtons.Left)
            {
                _mouseDown = true;
                _isDragging = false;
                _dragStartScreen = new Point(pt.X, pt.Y);
                _dragStartX = _x;
                _dragStartY = _y;
                _prevDragX = _x;
                _prevDragY = _y;
                _idleSeconds = 0.0;
            }
        }

        private void OnPikachuMouseMove(object sender, MouseEventArgs e)
        {
            if (!_mouseDown) return;
            NativeMethods.POINT pt;
            NativeMethods.GetCursorPos(out pt);
            int dx = pt.X - _dragStartScreen.X;
            int dy = pt.Y - _dragStartScreen.Y;
            if (!_isDragging && (dx * dx + dy * dy) > 36)
            {
                _isDragging = true;
                _action = PikachuAction.Dragged;
                _renderer.BeginAction(_action);
                _manualActionLocked = true;
                _isPerchedOnNest = false;
                _renderer.Say("Pika?!", 1.2f);
            }

            if (_isDragging)
            {
                float newX = _dragStartX + dx;
                float newY = _dragStartY + dy;
                _vx = (newX - _prevDragX) * 26f;
                _vy = (newY - _prevDragY) * 26f;
                if (Math.Abs(_vx) > 35f) _facing = (_vx >= 0f) ? 1f : -1f;
                _x = newX;
                _y = newY;
                _prevDragX = newX;
                _prevDragY = newY;
            }
        }

        private void OnPikachuMouseUp(object sender, MouseEventArgs e)
        {
            if (!_mouseDown) return;
            bool wasDrag = _isDragging;
            _mouseDown = false;
            _isDragging = false;

            if (wasDrag)
            {
                _manualActionLocked = false;
                _action = PikachuAction.Idle;
                _actionElapsed = 0f;
                _actionDuration = 1.6f;
                _vx *= 0.35f;
                _vy *= 0.35f;
            }
            else if (e.Button == MouseButtons.Left)
            {
                DateTime now = DateTime.UtcNow;
                _rapidPokeTimes.Enqueue(now);
                while (_rapidPokeTimes.Count > 0 && (now - _rapidPokeTimes.Peek()).TotalSeconds > 2.2)
                    _rapidPokeTimes.Dequeue();

                if (_rapidPokeTimes.Count >= 5)
                {
                    _rapidPokeTimes.Clear();
                    TriggerAction(PikachuAction.AngrySparks, 2.4f, true);
                }
                else
                {
                    TriggerAction(PikachuAction.PetHappy, 1.9f, true);
                }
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

        public void StepAndRender(float dt, bool isActiveVisible)
        {
            if (!isActiveVisible)
            {
                if (Visible) Hide();
                return;
            }
            if (!Visible) Show();
            dt = PikachuMotion.Clamp(dt, 0f, .10f);

            EnsureCanvasForScale();
            SyncClickThrough();

            NativeMethods.POINT cur;
            NativeMethods.GetCursorPos(out cur);
            PointF curPt = new PointF(cur.X, cur.Y);

            int mdx = cur.X - _lastCursor.X;
            int mdy = cur.Y - _lastCursor.Y;
            if (mdx * mdx + mdy * mdy > 144)
            {
                _lastCursor = new Point(cur.X, cur.Y);
                _idleSeconds = 0.0;
            }
            else
            {
                _idleSeconds += dt;
            }

            float sc = GetEffectivePikachuScale();
            PointF perch = _nestForm.GetPerchScreenPoint();

            // Middle-Mouse-Button Hold & Drag = 100,000V Thunderbolt aimed at cursor anywhere on screen!
            bool midDown = _state.MiddleDragFireEnabled && ((NativeMethods.GetAsyncKeyState(0x04) & 0x8000) != 0);
            if (midDown && !_isDragging)
            {
                if (!_prevMidDown) { _midHoldSec = 0f; _midThunderActive = false; }
                else
                {
                    _midHoldSec += dt;
                    if (_midHoldSec >= 0.12f)
                    {
                        if (!_midThunderActive)
                        {
                            TriggerAction(PikachuAction.Thunderbolt, 2.8f, false);
                            _midThunderActive = true;
                            _renderer.Say("⚡ 10 VẠN VÔN!!", 1.8f);
                        }
                        _idleSeconds = 0.0;
                    }
                }
            }
            else
            {
                if (_midThunderActive)
                {
                    _midThunderActive = false;
                    if (_action == PikachuAction.Thunderbolt && !_manualActionLocked)
                    {
                        _action = PikachuAction.Idle;
                        _actionElapsed = 0f;
                        _actionDuration = 1.6f;
                    }
                }
                _midHoldSec = 0f;
            }
            _prevMidDown = midDown;

            PointF? thunderTarget = null;
            float speedMult = _state.SpeedMultiplier;

            bool wantIdleRest = !_midThunderActive && !_isDragging && !_manualActionLocked
                && (!_state.FollowMouseMode || (_state.IdleReturnSeconds > 0.1f && _idleSeconds >= _state.IdleReturnSeconds));

            // --- FREE 2D SCREEN-WIDE MOTION (EXACTLY LIKE THE DRAGON!) ---
            if (_isDragging)
            {
                _action = PikachuAction.Dragged;
                _offScreenVisibility = 1.0f;
            }
            else if (_midThunderActive)
            {
                // Hover/crouch fiercely beside the cursor and blast 100,000V Thunderbolt!
                _action = PikachuAction.Thunderbolt;
                _isPerchedOnNest = false;
                _hasOffScreenTarget = false;
                _offScreenVisibility = 1.0f;

                float aimDx = cur.X - _x;
                if (aimDx > 24f) _facing = 1f;
                else if (aimDx < -24f) _facing = -1f;

                Screen activeScr = Screen.FromPoint(new Point(cur.X, cur.Y));
                Rectangle wb = activeScr.WorkingArea;
                float sideDist = 155f * Math.Max(0.68f, sc);
                float tx = cur.X - _facing * sideDist;
                if (tx < wb.Left + 60f) { _facing = -1f; tx = cur.X + sideDist; }
                else if (tx > wb.Right - 60f) { _facing = 1f; tx = cur.X - sideDist; }
                float ty = Math.Min(wb.Bottom - 20f, cur.Y + 42f * sc);

                SpringMoveTowards(dt, tx, ty, 24f * speedMult, 8.6f, 1200f * speedMult);
                thunderTarget = LimitBeamTarget(curPt,sc);
            }
            else if (_manualActionLocked)
            {
                _actionElapsed += dt;
                _offScreenVisibility = 1.0f;
                _hasOffScreenTarget = false;

                if (_actionElapsed >= _actionDuration)
                {
                    if (_action == PikachuAction.Jump || _action == PikachuAction.IronTail || _action == PikachuAction.VoltTackle)
                    {
                        _x = _actionEnd.X; _y = _actionEnd.Y;
                        _vx = _vy = 0f;
                    }
                    _manualActionLocked = false;
                    _action = PikachuAction.Idle;
                    _actionElapsed = 0f;
                    _actionDuration = 1.8f;
                }
                else
                {
                    StepSpecialManualAction(dt, sc, curPt, perch, speedMult, out thunderTarget);
                }
            }
            else if (wantIdleRest && _state.NestHidden)
            {
                // Run smoothly off the nearest edge when Cloud Nest is hidden (just like Dragon!)
                _isPerchedOnNest = false;
                if (!_hasOffScreenTarget)
                {
                    _offScreenExitTarget = ComputeNearestOffScreenExit(_x, _y, 240f * Math.Max(0.8f, sc));
                    _hasOffScreenTarget = true;
                }
                _action = PikachuAction.RunChase;
                if (Math.Abs(_offScreenExitTarget.X - _x) > 20f) _facing = (_offScreenExitTarget.X >= _x) ? 1f : -1f;
                SpringMoveTowards(dt, _offScreenExitTarget.X, _offScreenExitTarget.Y, 18f * speedMult, 8.0f, 1500f * speedMult);

                float distExit = (float)Math.Sqrt((_offScreenExitTarget.X - _x) * (_offScreenExitTarget.X - _x) + (_offScreenExitTarget.Y - _y) * (_offScreenExitTarget.Y - _y));
                if (distExit < 80f) _offScreenVisibility = Math.Max(0f, _offScreenVisibility - dt * 3.5f);
                if (_offScreenVisibility <= 0.01f)
                {
                    _canvas.Push(Handle, (int)_x - _canvasW / 2, (int)_y - _canvasH / 2, 0);
                    return;
                }
            }
            else if (wantIdleRest && !_state.NestHidden)
            {
                // Return to Cloud Nest and curl up sleeping peacefully (Zzz)!
                _hasOffScreenTarget = false;
                _offScreenVisibility = Math.Min(1.0f, _offScreenVisibility + dt * 4.5f);

                float nestTargetX = perch.X + (_state.PetMode == PetDisplayMode.BothPets ? 44f * _state.NestScale : 0f);
                float nestTargetY = perch.Y + 26f * _state.NestScale;
                float distPerch = (float)Math.Sqrt((_x - nestTargetX) * (_x - nestTargetX) + (_y - nestTargetY) * (_y - nestTargetY));

                if (distPerch < 28f)
                {
                    _isPerchedOnNest = true;
                    _action = PikachuAction.Sleep;
                }
                else
                {
                    _isPerchedOnNest = false;
                    _action = PikachuAction.RunChase;
                    if (Math.Abs(nestTargetX - _x) > 20f) _facing = (nestTargetX >= _x) ? 1f : -1f;
                }

                SpringMoveTowards(dt, nestTargetX, nestTargetY, 18f * speedMult, 8.4f, 1400f * speedMult);
            }
            else
            {
                // ACTIVE MODE: Run & Glide freely anywhere across the entire screen following the mouse cursor!
                _hasOffScreenTarget = false;
                _isPerchedOnNest = false;
                _offScreenVisibility = Math.Min(1.0f, _offScreenVisibility + dt * 5.0f);

                if (_state.PikachuFollowMouse)
                {
                    float dxCur = cur.X - _x;
                    if (dxCur > 34f) _facing = 1f;
                    else if (dxCur < -34f) _facing = -1f;

                    float followGap = (68f + (_state.PetMode == PetDisplayMode.BothPets ? 38f : 0f)) * sc;
                    float tx = cur.X - _facing * followGap;
                    float ty = cur.Y + 34f * sc;

                    SpringMoveTowards(dt, tx, ty, 24f * speedMult, 8.4f, 2200f * speedMult);

                    float distToTarget = (float)Math.Sqrt((tx - _x) * (tx - _x) + (ty - _y) * (ty - _y));
                    float spdNow = (float)Math.Sqrt(_vx * _vx + _vy * _vy);
                    bool wasMoving = _action == PikachuAction.RunChase;
                    _action = (distToTarget > (wasMoving ? 30f : 58f) * sc || spdNow > (wasMoving ? 58f : 110f) * sc)
                        ? PikachuAction.RunChase : PikachuAction.Idle;
                }
                else
                {
                    // Free screen roaming mode (darts around desktop playfully on its own!)
                    _actionElapsed += dt;
                    float distR = (float)Math.Sqrt((_roamTarget.X - _x) * (_roamTarget.X - _x) + (_roamTarget.Y - _y) * (_roamTarget.Y - _y));
                    if (_actionElapsed >= _actionDuration || distR < 40f)
                    {
                        _actionElapsed = 0f;
                        double roll = _rng.NextDouble();
                        if (roll < 0.65)
                        {
                            Rectangle wa = Screen.FromPoint(new Point((int)_x, (int)_y)).WorkingArea;
                            _roamTarget = new PointF(
                                wa.Left + 100f + (float)_rng.NextDouble() * Math.Max(140f, wa.Width - 200f),
                                wa.Top + 140f + (float)_rng.NextDouble() * Math.Max(140f, wa.Height - 240f));
                            _action = PikachuAction.RunChase;
                            _actionDuration = 3.2f;
                        }
                        else if (roll < 0.85)
                        {
                            _action = PikachuAction.WaveHappy;
                            _actionDuration = 2.0f;
                            _renderer.Say("Pika-Pika! ♪", 1.8f);
                        }
                        else
                        {
                            _action = PikachuAction.EatKetchup;
                            _actionDuration = 2.8f;
                            _renderer.Say("Ketchup~ ♥", 2.4f);
                        }
                    }

                    if (_action == PikachuAction.RunChase)
                    {
                        if (Math.Abs(_roamTarget.X - _x) > 20f) _facing = (_roamTarget.X >= _x) ? 1f : -1f;
                        SpringMoveTowards(dt, _roamTarget.X, _roamTarget.Y, 12f * speedMult, 7.2f, 650f * speedMult);
                    }
                    else
                    {
                        _vx *= Math.Max(0f, 1f - dt * 8f);
                        _vy *= Math.Max(0f, 1f - dt * 8f);
                        _x += _vx * dt;
                        _y += _vy * dt;
                    }
                }
            }

            float curSpeed = (float)Math.Sqrt(_vx * _vx + _vy * _vy);
            _renderer.StepVisuals(dt, _action, _x, _y, _vx, _vy, _facing, sc, thunderTarget,
                _manualActionLocked ? _actionDuration : 0f, _midThunderActive);

            // Center canvas around Pikachu (bias slightly toward Thunderbolt target so long lightning never clips)
            float centerX = _x;
            float centerY = _y - 54f * sc;
            if (thunderTarget.HasValue)
            {
                float midX = (_x + thunderTarget.Value.X) * 0.5f;
                float midY = (_y - 46f * sc + thunderTarget.Value.Y) * 0.5f;
                float maxShiftX = _canvasW * 0.34f;
                float maxShiftY = _canvasH * 0.30f;
                centerX = _x + Math.Max(-maxShiftX, Math.Min(maxShiftX, midX - _x));
                centerY = (_y - 54f * sc) + Math.Max(-maxShiftY, Math.Min(maxShiftY, midY - (_y - 54f * sc)));
            }

            int winX = (int)Math.Round(centerX - _canvasW * 0.5f);
            int winY = (int)Math.Round(centerY - _canvasH * 0.5f);

            using (Graphics g = _canvas.BeginFrame())
            {
                float? ground = (_manualActionLocked && (_action == PikachuAction.Jump || _action == PikachuAction.IronTail || _action == PikachuAction.VoltTackle))
                    ? (float?)_actionOrigin.Y : null;
                _renderer.RenderPikachuScene(g, winX, winY, _x, _y, _facing, sc, _action, curSpeed, _isPerchedOnNest, ground);
            }

            byte finalAlpha = (byte)Math.Round(_state.DragonOpacity * Math.Max(0f, Math.Min(1f, _offScreenVisibility)));
            _canvas.Push(Handle, winX, winY, finalAlpha);
        }

        private PointF LimitBeamTarget(PointF target, float scale)
        {
            float dx=target.X-_x,dy=target.Y-(_y-36f*scale);
            float dist=(float)Math.Sqrt(dx*dx+dy*dy);
            float max=312f*scale;
            if (dist>max)
                return new PointF(_x+dx*max/dist,_y-36f*scale+dy*max/dist);
            return target;
        }

        private void SpringMoveTowards(float dt, float tx, float ty, float stiffness, float damping, float maxSpeed)
        {
            int steps=Math.Max(1,(int)Math.Ceiling(dt/.012f));
            float h=dt/steps;
            for(int i=0;i<steps;i++)
            {
                _vx += ((tx - _x) * stiffness - _vx * damping) * h;
                _vy += ((ty - _y) * stiffness - _vy * damping) * h;
                float spd = (float)Math.Sqrt(_vx * _vx + _vy * _vy);
                if (spd > maxSpeed && spd > .01f)
                {
                    _vx *= maxSpeed / spd;
                    _vy *= maxSpeed / spd;
                }
                _x += _vx * h;
                _y += _vy * h;
            }
        }

        private void StepSpecialManualAction(float dt, float sc, PointF curPt, PointF perch, float speedMult, out PointF? thunderTarget)
        {
            thunderTarget = null;
            Rectangle wa = Screen.FromPoint(new Point((int)_x, (int)_y)).WorkingArea;

            switch (_action)
            {
                case PikachuAction.Thunderbolt:
                    _vx = _vy = 0f;
                    if (_actionElapsed < _actionDuration * .22f && Math.Abs(curPt.X - _x) > 28f)
                        _facing = (curPt.X >= _x) ? 1f : -1f;
                    thunderTarget = LimitBeamTarget(new PointF(_x + _facing * 270f * sc, _y - 66f * sc), sc);
                    break;

                case PikachuAction.VoltTackle:
                case PikachuAction.IronTail:
                case PikachuAction.Jump:
                {
                    float u = PikachuMotion.Unit(_actionElapsed / Math.Max(.35f,_actionDuration));
                    bool dash = _action == PikachuAction.VoltTackle;
                    bool tail = _action == PikachuAction.IronTail;
                    float xCurve = dash ? PikachuMotion.DashTravel(u) : PikachuMotion.Ramp(u,tail ? .20f : .17f,tail ? .76f : .80f);
                    float yCurve = PikachuMotion.Leap(u,dash ? .19f : tail ? .20f : .17f,dash ? .89f : tail ? .76f : .80f);
                    float lastX=_x,lastY=_y;
                    _x = PikachuMotion.Lerp(_actionOrigin.X,_actionEnd.X,xCurve);
                    _y = _actionOrigin.Y - _leapHeight*yCurve;
                    if(dt>.0001f) { _vx=(_x-lastX)/dt; _vy=(_y-lastY)/dt; }
                    break;
                }

                case PikachuAction.RunChase:
                {
                    float dx=curPt.X-_x;
                    if(Math.Abs(dx)>35f*sc) _facing=dx>=0f ? 1f : -1f;
                    float gap=82f*sc;
                    SpringMoveTowards(dt,curPt.X-_facing*gap,curPt.Y+34f*sc,22f*speedMult,9.3f,1150f*speedMult);
                    break;
                }

                case PikachuAction.Sleep:
                    if (!_state.NestHidden)
                    {
                        float nx = perch.X;
                        float ny = perch.Y + 26f * _state.NestScale;
                        SpringMoveTowards(dt, nx, ny, 16f * speedMult, 8.2f, 1200f);
                        _isPerchedOnNest = (Math.Abs(_x - nx) < 30f && Math.Abs(_y - ny) < 30f);
                    }
                    else
                    {
                        _vx *= Math.Max(0f, 1f - dt * 10f);
                        _vy *= Math.Max(0f, 1f - dt * 10f);
                    }
                    break;

                case PikachuAction.Walk:
                    if (Math.Abs(_roamTarget.X - _x) > 20f) _facing = (_roamTarget.X >= _x) ? 1f : -1f;
                    SpringMoveTowards(dt, _roamTarget.X, _roamTarget.Y, 14f * speedMult, 7.5f, 750f * speedMult);
                    break;

                default:
                    _vx *= Math.Max(0f, 1f - dt * 10f);
                    _vy *= Math.Max(0f, 1f - dt * 10f);
                    _x += _vx * dt;
                    _y += _vy * dt;
                    break;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_canvas != null) _canvas.Dispose();
                _renderer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // FLOATING PIKACHU ACTION PALETTE (1-CLICK ACTIONS + ELECTRIC MOVES + SIZE)
    // =========================================================================
    internal sealed class PikachuActionPanelForm : Form
    {
        private readonly DragonStateData _state;
        private readonly PikachuOverlayForm _pikachu;

        private GoldenSliderControl _sldPikaScale;
        private Label _lblPikaPct;
        private Button _btnFollow;
        private Button _btnInteract;
        private bool _syncing = false;

        public event Action SettingsChanged;

        public PikachuActionPanelForm(DragonStateData state, PikachuOverlayForm pikachu)
        {
            _state = state;
            _pikachu = pikachu;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = new Size(326, 474);
            BackColor = Color.FromArgb(24, 19, 32);
            ForeColor = Color.FromArgb(248, 244, 232);
            Font = new Font("Segoe UI", 8.8f, FontStyle.Regular);
            DoubleBuffered = true;

            BuildControls();
            Deactivate += delegate { Hide(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (Pen pOut = new Pen(Color.FromArgb(240, 255, 212, 48), 2.2f))
            using (Pen pIn = new Pen(Color.FromArgb(75, 255, 240, 150), 1f))
            {
                g.DrawRectangle(pOut, 1, 1, Width - 3, Height - 3);
                g.DrawRectangle(pIn, 4, 4, Width - 9, Height - 9);
            }
            UiDraw.DrawBoltIcon(g, 20f, 22f, 7.5f, Color.FromArgb(255, 255, 224, 62));
        }

        private void BuildControls()
        {
            Label lblTitle = new Label();
            lblTitle.Text = "PIKACHU • BẢNG HÀNH ĐỘNG";
            lblTitle.Location = new Point(32, 11);
            lblTitle.Size = new Size(254, 22);
            lblTitle.Font = new Font("Segoe UI", 10.0f, FontStyle.Bold);
            lblTitle.ForeColor = Color.FromArgb(255, 224, 65);
            Controls.Add(lblTitle);

            Button btnX = MakeBtn("✕", new Point(288, 9), new Size(28, 24), Color.FromArgb(56, 30, 38), Color.FromArgb(255, 210, 80));
            btnX.Click += delegate { Hide(); };
            Controls.Add(btnX);

            Label lblTip = new Label();
            lblTip.Text = "Click Pikachu để xoa đầu • Kéo thả tự do • Giữ con lăn: Sét 10 vạn Vôn!";
            lblTip.Location = new Point(14, 37);
            lblTip.Size = new Size(298, 28);
            lblTip.Font = new Font("Segoe UI", 7.6f, FontStyle.Italic);
            lblTip.ForeColor = Color.FromArgb(205, 198, 220);
            Controls.Add(lblTip);

            Label lSz = new Label();
            lSz.Text = "Kích cỡ Pikachu:";
            lSz.Location = new Point(14, 72);
            lSz.Size = new Size(102, 20);
            Controls.Add(lSz);

            _sldPikaScale = new GoldenSliderControl();
            _sldPikaScale.Minimum = 45;
            _sldPikaScale.Maximum = 200;
            _sldPikaScale.Location = new Point(116, 69);
            _sldPikaScale.Size = new Size(150, 24);
            _sldPikaScale.ValueChanged += delegate
            {
                if (_syncing) return;
                _state.PikachuScale = _sldPikaScale.Value / 100f;
                _lblPikaPct.Text = _sldPikaScale.Value + "%";
                _state.Save();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_sldPikaScale);

            _lblPikaPct = new Label();
            _lblPikaPct.Location = new Point(268, 72);
            _lblPikaPct.Size = new Size(44, 20);
            _lblPikaPct.TextAlign = ContentAlignment.MiddleRight;
            _lblPikaPct.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            _lblPikaPct.ForeColor = Color.FromArgb(255, 224, 72);
            Controls.Add(_lblPikaPct);

            AddSectionHeader("⚡ CHIÊU THỨC HỆ ĐIỆN (POKÉMON MOVES)", 102);
            AddActionBtn("⚡ 10 Vạn Vôn",   14,  122, 96, 36, Color.FromArgb(148, 96, 16), PikachuAction.Thunderbolt, 2.8f);
            AddActionBtn("★ Iron Tail",      115, 122, 96, 36, Color.FromArgb(52, 76, 114), PikachuAction.IronTail,    1.9f);
            AddActionBtn("» Volt Tackle",    216, 122, 96, 36, Color.FromArgb(132, 62, 18), PikachuAction.VoltTackle,  2.4f);

            AddSectionHeader("★ DI CHUYỂN KHẮP MÀN HÌNH", 168);
            AddActionBtn("» Dạo Khắp Màn",   14,  188, 96, 34, Color.FromArgb(40, 74, 62),  PikachuAction.Walk,       4.2f);
            AddActionBtn("» Theo Chuột",     115, 188, 96, 34, Color.FromArgb(34, 88, 78),  PikachuAction.RunChase,   3.5f);
            AddActionBtn("▲ Nhảy Bật",       216, 188, 96, 34, Color.FromArgb(46, 68, 98),  PikachuAction.Jump,       1.3f);

            AddActionBtn("♪ Vẫy Tay Vui",    14,  228, 146, 34, Color.FromArgb(118, 86, 22), PikachuAction.WaveHappy, 2.6f);
            AddActionBtn("Zzz Ngủ Tổ Mây",   166, 228, 146, 34, Color.FromArgb(44, 42, 78),  PikachuAction.Sleep,    10.0f);

            AddSectionHeader("♥ TƯƠNG TÁC DỄ THƯƠNG", 272);
            AddActionBtn("♥ Ăn Ketchup",     14,  292, 146, 34, Color.FromArgb(128, 36, 40), PikachuAction.EatKetchup, 3.6f);
            AddActionBtn("♥ Xoa Đầu (Chu~)", 166, 292, 146, 34, Color.FromArgb(124, 44, 84), PikachuAction.PetHappy,   2.4f);

            AddActionBtn("⚡ Giận Tóe Lửa",  14,  332, 298, 34, Color.FromArgb(132, 42, 34), PikachuAction.AngrySparks,2.6f);

            _btnFollow = MakeBtn("", new Point(14, 378), new Size(298, 34), Color.FromArgb(34, 82, 68), Color.FromArgb(145, 255, 218, 90));
            _btnFollow.Click += delegate
            {
                _state.PikachuFollowMouse = !_state.PikachuFollowMouse;
                _state.Save();
                RefreshUi();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_btnFollow);

            _btnInteract = MakeBtn("", new Point(14, 420), new Size(298, 34), Color.FromArgb(56, 46, 86), Color.FromArgb(145, 255, 218, 90));
            _btnInteract.Click += delegate
            {
                _state.PikachuInteractive = !_state.PikachuInteractive;
                _state.Save();
                RefreshUi();
                if (SettingsChanged != null) SettingsChanged();
            };
            Controls.Add(_btnInteract);
        }

        private void AddSectionHeader(string text, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(14, y);
            l.Size = new Size(298, 16);
            l.Font = new Font("Segoe UI", 7.6f, FontStyle.Bold);
            l.ForeColor = Color.FromArgb(255, 215, 95);
            Controls.Add(l);
        }

        private void AddActionBtn(string text, int x, int y, int w, int h, Color bg, PikachuAction act, float dur)
        {
            Button b = MakeBtn(text, new Point(x, y), new Size(w, h), bg, Color.FromArgb(160, 255, 218, 85));
            b.Click += delegate
            {
                if (_state.PetMode == PetDisplayMode.DragonOnly)
                {
                    _state.PetMode = PetDisplayMode.PikachuOnly;
                    _state.Save();
                    if (SettingsChanged != null) SettingsChanged();
                }
                _pikachu.TriggerAction(act, dur, true);
            };
            Controls.Add(b);
        }

        private static Button MakeBtn(string text, Point loc, Size sz, Color bg, Color border)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = loc;
            b.Size = sz;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = border;
            b.BackColor = bg;
            b.ForeColor = Color.White;
            b.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            return b;
        }

        public void RefreshUi()
        {
            _syncing = true;
            int pct = Math.Max(45, Math.Min(200, (int)Math.Round(_state.PikachuScale * 100f)));
            _sldPikaScale.Value = pct;
            _lblPikaPct.Text = pct + "%";

            _btnFollow.Text = _state.PikachuFollowMouse
                ? "✓ Chạy Đuổi Theo Chuột Khắp Màn: BẬT"
                : "Đang Dạo Tự Do Khắp Màn Hình";
            _btnFollow.BackColor = _state.PikachuFollowMouse ? Color.FromArgb(30, 92, 72) : Color.FromArgb(52, 54, 86);

            _btnInteract.Text = _state.PikachuInteractive
                ? "✓ Click Xoa Đầu & Kéo Thả Pikachu: BẬT"
                : "Chế Độ Click Xuyên Qua 100% (Tắt Tương Tác)";
            _btnInteract.BackColor = _state.PikachuInteractive ? Color.FromArgb(62, 50, 96) : Color.FromArgb(88, 52, 34);
            _syncing = false;
        }

        public void ShowAtPoint(Point anchor)
        {
            RefreshUi();
            Screen scr = Screen.FromPoint(anchor);
            Rectangle wa = scr.WorkingArea;
            int x = anchor.X - Width / 2;
            int y = anchor.Y - Height - 16;
            if (x < wa.Left + 8) x = wa.Left + 8;
            if (x + Width > wa.Right - 8) x = wa.Right - Width - 8;
            if (y < wa.Top + 8) y = wa.Top + 8;
            if (y + Height > wa.Bottom - 8) y = wa.Bottom - Height - 8;
            Location = new Point(x, y);
            Show();
            Activate();
        }
    }

    // =========================================================================
    // AUTOMATED VISUAL QA SNAPSHOT SHOWCASE FOR HD ANIME PIKACHU SKIN & ACTIONS
    // =========================================================================
    internal static class PikachuQaSnapshotRenderer
    {
        public static void RenderShowcase(DragonAssetBundle assets, string outPath)
        {
            using (Bitmap bmp = new Bitmap(1360, 760, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                using (LinearGradientBrush bg = new LinearGradientBrush(
                    new Rectangle(0, 0, bmp.Width, bmp.Height),
                    Color.FromArgb(255, 18, 24, 42),
                    Color.FromArgb(255, 10, 12, 24),
                    LinearGradientMode.Vertical))
                {
                    g.FillRectangle(bg, 0, 0, bmp.Width, bmp.Height);
                }

                using (Font fHdr = new Font("Segoe UI", 15.5f, FontStyle.Bold))
                using (SolidBrush brHdr = new SolidBrush(Color.FromArgb(255, 255, 224, 65)))
                {
                    g.DrawString("⚡ SKIN PIKACHU ANIME (MIỄN PHÍ 0 ĐIỂM) — CHẠY KHẮP MÀN HÌNH & HÀNH ĐỘNG", fHdr, brHdr, 24f, 16f);
                }

                PikachuAction[] acts = new PikachuAction[]
                {
                    PikachuAction.WaveHappy,
                    PikachuAction.RunChase,
                    PikachuAction.Thunderbolt,
                    PikachuAction.IronTail,
                    PikachuAction.VoltTackle,
                    PikachuAction.EatKetchup,
                    PikachuAction.AngrySparks,
                    PikachuAction.Sleep
                };
                string[] labels = new string[]
                {
                    "1. Vẫy Tay Vui Vẻ (Idle / Wave)",
                    "2. Chạy Đuổi Chuột Khắp Màn Hình",
                    "3. Sét 10 Vạn Vôn (Thunderbolt)",
                    "4. Đuôi Sắt Xoay (Iron Tail)",
                    "5. Lao Điện (Volt Tackle)",
                    "6. Ăn Tương Cà (Eat Ketchup)",
                    "7. Giận Dỗi Tóe Lửa (AngrySparks)",
                    "8. Ngủ Ngon Trên Tổ Mây (Sleep Zzz)"
                };
                string[] speeches = new string[]
                {
                    "Pika-Pika! ♪",
                    "Pika!",
                    "⚡ Pika-CHUUUU!!",
                    "★ IRON TAIL!!",
                    "⚡ VOLT TACKLE!!",
                    "Ketchup~ ♥",
                    "Pika-CHU!! #!",
                    "Zzz..."
                };

                int cols = 4;
                int cellW = 324;
                int cellH = 330;
                for (int i = 0; i < acts.Length; i++)
                {
                    int col = i % cols;
                    int row = i / cols;
                    int x0 = 24 + col * (cellW + 10);
                    int y0 = 60 + row * (cellH + 14);

                    using (GraphicsPath card = UiDraw.RoundRect(x0, y0, cellW, cellH, 16f))
                    using (SolidBrush cb = new SolidBrush(Color.FromArgb(255, 26, 30, 50)))
                    using (Pen cp = new Pen(Color.FromArgb(150, 255, 218, 72), 1.6f))
                    {
                        g.FillPath(cb, card);
                        g.DrawPath(cp, card);
                    }

                    // Show Cloud Nest beneath Sleeping Pikachu in card 8!
                    if (acts[i] == PikachuAction.Sleep && assets.CloudNest != null)
                    {
                        float cw = 210f;
                        float ch = cw * ((float)assets.CloudNest.Height / (float)assets.CloudNest.Width);
                        g.DrawImage(assets.CloudNest, x0 + (cellW - cw) * 0.5f, y0 + cellH - ch - 20f, cw, ch);
                    }

                    Pikachu25DRenderer r = new Pikachu25DRenderer(assets);
                    r.Say(speeches[i], 3.0f);
                    float px = (acts[i] == PikachuAction.Thunderbolt) ? (x0 + 108f) : (x0 + cellW * 0.5f);
                    float py = (acts[i] == PikachuAction.Sleep) ? (y0 + cellH - 80f) : (y0 + cellH - 64f);
                    PointF? tgt = (acts[i] == PikachuAction.Thunderbolt) ? new PointF(x0 + cellW - 22f, py - 84f) : (PointF?)null;

                    float qaT = (acts[i] == PikachuAction.Thunderbolt || acts[i] == PikachuAction.VoltTackle || acts[i] == PikachuAction.IronTail)
                        ? PikachuMotion.DefaultDuration(acts[i]) * .50f : .72f;
                    int frames=(int)Math.Ceiling(qaT*60f);
                    for (int s = 0; s < frames; s++)
                    {
                        float vx = (acts[i] == PikachuAction.VoltTackle || acts[i] == PikachuAction.RunChase) ? 480f : 0f;
                        r.StepVisuals(1f/60f, acts[i], px - (acts[i] == PikachuAction.VoltTackle ? (frames - s) * 2.8f : 0f), py, vx, 0f, 1f, 1.12f, tgt);
                    }
                    r.RenderPikachuScene(g, 0f, 0f, px, py, 1f, 1.12f, acts[i], (acts[i] == PikachuAction.RunChase ? 420f : 0f), acts[i] == PikachuAction.Sleep);
                    r.Dispose();

                    using (Font fLbl = new Font("Segoe UI", 9.0f, FontStyle.Bold))
                    using (SolidBrush brLbl = new SolidBrush(Color.FromArgb(255, 245, 238, 218)))
                    {
                        g.DrawString(labels[i], fLbl, brLbl, x0 + 12f, y0 + cellH - 30f);
                    }
                }

                bmp.Save(outPath, ImageFormat.Png);
            }
        }
    }
}
