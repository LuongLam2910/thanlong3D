using System;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // NGỘ KHÔNG GROWTH TABLE (1 STAR -> 5 STARS)
    // =========================================================================
    internal sealed class WukongStage
    {
        public readonly int Star;
        public readonly long RequiredExp;   // inputs collected while it is the active mascot
        public readonly float Scale;        // body size of this star
        public readonly RealmInfo Look;     // name and colors, in the shape the rest of the UI already uses

        public WukongStage(int star, long requiredExp, float scale, string name, Color primary, Color glow)
        {
            Star = star;
            RequiredExp = requiredExp;
            Scale = scale;
            Look = new RealmInfo(star - 1, star, name, 0, primary, glow, PictureRenderer.BodyPoints);
        }
    }

    internal static class WukongCatalog
    {
        public const int MaxStar = 5;

        public static readonly WukongStage[] Stages = new WukongStage[]
        {
            new WukongStage(1, 0,     0.50f, "Thạch Hầu",           Color.FromArgb(226, 190, 140), Color.FromArgb(255, 222, 170)),
            new WukongStage(2, 1500,  0.62f, "Hành Giả",            Color.FromArgb(236, 178, 104), Color.FromArgb(255, 206, 130)),
            new WukongStage(3, 8000,  0.75f, "Mỹ Hầu Vương",        Color.FromArgb(255, 196, 78),  Color.FromArgb(255, 170, 70)),
            new WukongStage(4, 30000, 0.88f, "Tề Thiên Đại Thánh",  Color.FromArgb(255, 184, 66),  Color.FromArgb(255, 120, 60)),
            new WukongStage(5, 90000, 1.00f, "Huyền Giáp Đại Thánh", Color.FromArgb(255, 212, 88), Color.FromArgb(255, 104, 62))
        };

        public static WukongStage Get(int star)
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
    // THE STANDING PICTURES (assets/wukong_idle_{star}.png), for cards, lists and small round tiles.
    // =========================================================================
    internal static class WukongPictures
    {
        private static readonly PointF[] Mouth = new PointF[] { new PointF(307f, 160f), new PointF(307f, 151f), new PointF(297f, 157f), new PointF(299f, 152f), new PointF(313f, 192f) };   // of 576

        public static Bitmap MakePortrait(int star)
        {
            RectangleF part = star >= 5 ? new RectangleF(0.0f, 0.005f, 0.955f, 0.955f) : new RectangleF(0.09f, 0.150f, 0.815f, 0.815f);
            return PictureSheet.CutOut("wukong_idle_" + star + ".png", part, 360);
        }

        public static Bitmap MakeFace(int star)
        {
            PointF mouth = Mouth[star - 1];
            return PictureSheet.CutOut("wukong_idle_" + star + ".png", new RectangleF(mouth.X / 576f - 0.17f, mouth.Y / 576f - 0.18f, 0.28f, 0.28f), 200);
        }
    }

    // =========================================================================
    // NGỘ KHÔNG RENDERER: a body with bones and joints (WukongBody.cs) that plays moves (WukongMoves.cs). Everywhere but in a
    // battle he rides his cloud (WukongFlight.cs); he fights with the staff instead of breathing fire (WukongAttack.cs).
    // =========================================================================
    internal partial class WukongRenderer : PictureRenderer
    {
        protected const float Side = 576f;                // what 1 is in WukongBody
        private const float Tick = 1f / 240f;           // the staff is so fast that its way is followed in small steps

        protected readonly WukongBody _body = new WukongBody();
        protected readonly WukongActor _actor = new WukongActor();
        protected readonly GearBatch _batch = new GearBatch();
        protected readonly float[] _pose = new float[WukongPose.Count];
        private bool _posed, _rested;
        private int _outfit, _cloudCode, _lastFidget = -1, _whirls;
        private float _untilFidget = 3f, _flown;
        private PkFighter _followed;
        private int _castsSeen;

        public WukongRenderer(DragonAssetBundle assets) : base(assets) { }

        // What another figure with the same bones does in its own way (RavenMascot.cs, DemonMascot.cs).
        protected virtual WukongClip RideMove { get { return WukongMoves.Ride; } }
        protected virtual WukongClip FlyMove { get { return WukongMoves.Fly; } }
        protected virtual WukongClip[] FidgetMoves { get { return WukongMoves.Fidgets; } }
        protected virtual WukongClip GuardMove { get { return WukongMoves.Guard; } }
        protected virtual WukongClip[] BlowMoves { get { return WukongMoves.Blows; } }
        protected virtual bool Whirls { get { return true; } }                          // now and then he whirls his staff beside him
        protected virtual WukongClip Like(WukongClip blow) { return blow; }             // which blow of the staff its light resembles
        protected virtual int Leading(WukongClip blow) { return 0; }                    // the hand that strikes: 1 = the left one
        protected virtual void Rework(float[] pose) { }
        protected virtual float HeadKept { get { return 0.8f; } }                       // how much of the turn towards the viewer his head does not follow
        protected virtual bool OpensWhole { get { return false; } }                     // hands and feet turn to the viewer as well
        protected virtual bool TwoBlades { get { return false; } }                      // short ones, one in each hand, instead of the staff
        protected virtual V3 BladeEnd(int side) { return _body.StaffEnd(side == 0 ? 1f : -1f); }
        protected virtual V3 BladeRoot(int side) { return _body.StaffMiddle; }
        protected virtual WukongClip BlowFor(MascotSkill skill) { return skill.Shape == SkillShape.Blast ? WukongMoves.Smash : WukongMoves.Round; }
        protected virtual Color Tint(int breathCode) { return ElementColour(breathCode); }
        protected virtual void ResetCloth() { _body.ResetCloth(); }
        protected virtual void StepCloth(float dt, V3 way, V3 push, double t, float rush) { _body.StepCloth(dt, way, push, t, rush); }
        protected virtual void DrawFigure(float k, float x0, float y0) { _body.Draw(_batch, WukongSkins.Get(_star, _outfit), k, x0, y0); }
        protected virtual void DrawCloudInFront() { _cloudFront.Lay(Target, _cloudMiddle, _cloudTall, _side > 230f); }

        public override MascotKind Kind { get { return MascotKind.Wukong; } }
        protected override int MaxStar { get { return WukongCatalog.MaxStar; } }
        protected override float JointY { get { return 0.52f; } }
        protected override float GroundY { get { return 0.951f; } }
        protected override float StandingMiddle { get { return 0.50f; } }
        protected override float TopY { get { return _star == 5 ? 0.02f : 0.155f; } }
        protected override RectangleF FlightArea { get { return RectangleF.FromLTRB(0.00f, _star == 5 ? 0.02f : 0.06f, 1.02f, 1.09f); } }     // with cloud and staff
        protected override RectangleF BodyArea { get { return RectangleF.FromLTRB(0.17f, _star == 5 ? 0.04f : 0.12f, 0.83f, 0.956f); } }
        protected override bool Airborne { get { return _ride > 0.3f; } }
        public override float RestingHeight { get { return (_star == 5 ? 0.76f : 0.62f) * FramePx; } }    // he squats

        // What he looks at the viewer with: to the right 58 degrees away from him, and around past the front to the left.
        private float Yaw { get { return ((float)Math.PI * 0.5f - _turn.HeadingAt(0f).Angle) * 0.65f; } }
        private float Aside { get { return (float)Math.Sin(Yaw) / 0.853f; } }        // 1 = to the right, -1 = to the left
        private float _yaw, _leant, _bent, _crouched;                                // how he has been drawn, between two pictures

        // ---------------------------------------------------------------- moves

        public override void ResetPose(float x, float y)
        {
            base.ResetPose(x, y);
            _actor.Reset();
            ResetCloth();
            _posed = _rested = false;
            ResetFlight();
            ResetAttack();
            ResetArt();
        }

        public override void PlayEvolution(float scale)
        {
            base.PlayEvolution(scale);
            _actor.Play(WukongMoves.Jump, 16f);
        }

        public override void FollowFighter(PkFighter f)
        {
            if (f == null) { _followed = null; _artClip = null; return; }
            if (f != _followed) { _followed = f; _castsSeen = f.Casts; }
            if (f.Casts == _castsSeen) return;
            _castsSeen = f.Casts;
            MascotSkill skill = f.Skill(f.LastCast);
            _artClip = null;
            if (!Perform(f, skill)) Strike(BlowFor(skill));
        }

        public override void StepKinematics(
            float dt, float headX, float headY, float headAng,
            float scale, int jointCount, float speed, int whiskerCode, PointF perch, RealmInfo realm)
        {
            base.StepKinematics(dt, headX, headY, headAng, scale, jointCount, speed, whiskerCode, perch, realm);
            StepArt(dt);
            StepFlight(dt, speed, scale);
            ChooseMove(dt);
            Act(dt, speed);
            ShowStaff();
            StepWaves(dt);
            ReachOut();
        }

        // What he does next. Blows and leaps are played to the point from where another move may follow.
        private void ChooseMove(float dt)
        {
            bool rests = PerchBlend >= 0.5f;
            if (Whirling) { _actor.Play(WukongMoves.Cyclone, 18f); return; }
            if (_fighting > 0f && !rests)
            {
                if (_actor.Open || !IsBlow(_actor.Clip) && _actor.Clip != WukongMoves.Jump) NextBlow();
                return;
            }
            if (rests)
            {
                _rested = true;
                if (_actor.Clip == null || _actor.Open) _actor.Play(SleepBlend > 0.5f ? WukongMoves.Sleep : WukongMoves.Squat, 7f);
                return;
            }
            if (!_actor.Open) return;
            if (_leaps != null)
            {
                _actor.Play(_leaps, 18f);
                _leaps = null;
                return;
            }
            if (!_riding)
            {
                if (_rested) { _rested = false; if (_followed != null) { _actor.Play(WukongMoves.Jump, 14f); return; } }
                if (_running) _actor.Run(12f);
                else _actor.Play(GuardMove, 9f);
                return;
            }
            _rested = false;

            if (_rush > 0.42f || _rush > 0.30f && _flown > 0f)
            {
                // Low over the cloud, and again and again the staff whirls beside him.
                float before = _flown;
                _flown += dt;
                if (Whirls && _actor.Clip != WukongMoves.Whirl && _flown % 3.4f > 0.55f && (before % 3.4f <= 0.55f || before == 0f)) _actor.Play(WukongMoves.Whirl, 10f);
                else if (_actor.Clip != WukongMoves.Whirl || _flown % 3.4f <= 0.55f) _actor.Play(FlyMove, 8f);
                _untilFidget = Math.Max(_untilFidget, 1.2f);
                return;
            }
            _flown = 0f;
            if (_actor.Clip == WukongMoves.Whirl && _actor.Time < WukongMoves.Whirl.Seconds * _whirls) return;
            _untilFidget -= dt;
            if (_untilFidget > 0f)
            {
                if (_actor.Clip == null || _actor.Clip.Loops || _actor.Done || _actor.Clip == WukongMoves.Hop || IsBlow(_actor.Clip)) _actor.Play(RideMove, 7f);
                return;
            }
            // Something to do while nothing happens, never the same twice.
            int choice = FidgetMoves.Length + (Whirls ? 2 : 0), next = _rng.Next(choice);
            if (next == _lastFidget) next = (next + 1) % choice;
            _lastFidget = next;
            if (next >= FidgetMoves.Length) { _whirls = 2 + _rng.Next(2); _actor.Play(WukongMoves.Whirl, 9f); }
            else _actor.Play(FidgetMoves[next], 9f);
            _untilFidget = 2.2f + 3.5f * (float)_rng.NextDouble();
        }

        private void Act(float dt, float speed)
        {
            float moving = (float)Math.Sqrt(_velX * _velX + _velY * _velY), pace = moving < 40f ? speed : moving;
            float rate = _actor.Clip == WukongMoves.Whirl ? 0.85f + 0.55f * _rush : _actor.Clip != null && _actor.Clip == _artClip ? _artRate : IsBlow(_actor.Clip) ? 1.12f : 1f;
            _actor.RunHaste = Math.Min(1f, pace / 520f);
            float left = Math.Min(dt, 0.1f);
            if (!_posed) StandStill();
            do
            {
                float h = Math.Min(left, Tick), before = _actor.Time, part = left > 0f ? h / left : 1f;
                left -= h;
                // In small steps too, or the trail of the staff would have teeth.
                _yaw += (Yaw - _yaw) * part;
                _leant += (_lean - _leant) * part;
                _bent += (_bend - _bent) * part;
                _crouched += (_crouch - _crouched) * part;
                if (_actor.Running) _actor.RunPhase += h * Math.Max(1.1f, Math.Min(2.6f, pace / (WukongMoves.Stride / Side * _side)));
                _actor.Step(h, rate);
                PoseBody();
                Remember(h);
                WukongClip c = _actor.Clip;
                if (c != null && c != _artClip && c.Hit >= 0f && before < c.Hit && _actor.Time >= c.Hit) Hit(c);
            }
            while (left > 0.00001f);

            float k = Side / _side;
            float still = Math.Max(0f, speed - moving) * Way.Cos;      // on the stage of the shop the air moves instead of him
            StepCloth(dt, new V3((_velX + still) * k, _velY * k, 0f), new V3(_pushX * Side * FacingSign, _pushY * Side, 0f), _animTime, _rush);
        }

        private void StandStill()
        {
            _yaw = Yaw;
            _leant = _lean;
            _bent = _bend;
            _crouched = _crouch;
        }

        // The move, and on top of it what the way he flies does to him.
        private void PoseBody()
        {
            _body.Star = _star;
            Array.Copy(_actor.Pose, _pose, _pose.Length);
            Rework(_pose);
            float face = (float)Math.Sin(_yaw) / 0.853f, open = _pose[WukongPose.OPEN] * face;
            _pose[OpensWhole ? WukongPose.TURN : WukongPose.YAW] += open;
            _pose[WukongPose.HYAW] -= open * HeadKept;
            // To the left the other leg stands in front, or the viewer would see his legs crossed. Turning round he steps past.
            float swap = Smooth(-0.6f, 0.6f, -face);
            for (int i = 0; i < 5; i++) Swap(WukongPose.RX + i, WukongPose.FX + i, i == 2 ? -1f : 1f, swap);
            Swap(WukongPose.KR, WukongPose.KL, 1f, swap);
            _pose[WukongPose.PY] -= _crouched * Side;
            _pose[WukongPose.BEND] += _bent * 57f;
            _pose[WukongPose.PITCH] += _bent * 34f;
            _pose[WukongPose.HPITCH] -= _bent * 50f;
            _pose[WukongPose.TURN] += _turned;
            _body.Pose(_pose, _yaw, _leant * face);
            HoldStaff();
            _posed = true;
        }

        private void Swap(int a, int b, float sign, float t)
        {
            float p = _pose[a], q = _pose[b];
            _pose[a] = p + (q * sign - p) * t;
            _pose[b] = q + (p * sign - q) * t;
        }

        // The wind and the window ask where he ends: his waves may be far ahead.
        private void ReachOut()
        {
            foreach (Wave w in _waves)
            {
                if (w.X > Jx[4] == FacingSign > 0f) Jx[4] = w.X;
                if (w.Y < Jy[1]) Jy[1] = w.Y;
                if (w.Y > Jy[2]) Jy[2] = w.Y;
            }
        }

        // He holds a pose for the pictures of the shop. wind: how fast the air passes him.
        public void PoseForPicture(WukongClip clip, float at, int steps, float scale, float wind, RealmInfo realm, DragonVisualLoadout gear)
        {
            float x = Jx[0], y = Jy[0];
            Wear(gear);
            _side = FramePx * scale;
            for (int i = 0; i < steps; i++)
            {
                base.StepKinematics(1f / 60f, x, y, 0f, scale, realm.SpineCount, 0f, 0, new PointF(x, y), realm);
                StepFlight(1f / 60f, 0f, scale);
                _actor.Play(clip, 14f);
                _actor.Time = at;
                _actor.Step(1f / 60f, 0f);
                StandStill();
                PoseBody();
                StepCloth(1f / 60f, new V3(wind, 0f, 0f), new V3(), _animTime, wind > 0f ? 0.6f : 0f);
            }
            Particles.Clear();
        }

        // ---------------------------------------------------------------- places

        protected V3 OnScreen(V3 p, float x, float y)
        {
            float k = _side / Side, grow = k * (1f + p.Z * 0.00055f);
            return new V3(x + p.X * grow, y + (GroundY - JointY + CloudBob) * _side + p.Y * grow, p.Z * k);
        }

        protected override void GetOpenJawsMouthWorldPos(float scale, out float mx, out float my)
        {
            // In a somersault it would run around him.
            _side = FramePx * scale;
            mx = Jx[0] + 0.10f * _side * Aside;
            my = Jy[0] - 0.20f * _side;
        }

        // ---------------------------------------------------------------- drawing

        protected override void DrawMascot(
            Graphics g, int winX, int winY, int clipW, int clipH,
            RealmInfo realm, DragonVisualLoadout gear, float scale, int jointCount,
            float speed, bool forceEyesClosed, float comboHeat)
        {
            Wear(gear);
            _shut = forceEyesClosed || SleepBlend > 0.5f;
            _eyes = _shut ? 0 : gear.EyeCode;
            base.DrawMascot(g, winX, winY, clipW, clipH, realm, gear, scale, jointCount, speed, forceEyesClosed, comboHeat);
        }

        private void Wear(DragonVisualLoadout gear)
        {
            _outfit = gear.SkinCode;
            _cloudCode = gear.CloudCode;
            _breath = gear.BreathCode;
            bool other = _body.CrownCode != gear.HatCode || _body.RobeCode != gear.RobeCode;
            _body.CrownCode = gear.HatCode;
            _body.RobeCode = gear.RobeCode;
            _body.StaffCode = gear.BreathCode;
            if (other && _posed) _body.DressUp(_animTime);      // a new cape or new feathers hang right from the first picture
        }

        private int _eyes, _clipW, _clipH;
        protected bool _shut;                           // the eyes

        protected override void DrawBody(Graphics g, float x, float y, float side, int clipW, int clipH, RealmInfo realm)
        {
            _side = side;
            _clipW = clipW;
            _clipH = clipH;
            if (!_posed)
            {
                // For pictures of him that never moved.
                _fresh = true;
                StepFlight(0f, 0f, side / FramePx);
                _actor.Step(0f, 1f);
                StandStill();
                PoseBody();
                StepCloth(0f, new V3(), new V3(), 0.0, 0f);
            }
            if (_ride > 0.3f && _star != 5) HeadRoom = Math.Max(HeadRoom, (JointY - 0.10f) * side);
            float cloud = Smooth(0f, 1f, _ride);
            if (cloud > 0.01f || _wake.Count > 0) DrawCloudBehind(x, y, cloud, realm);
            else if (!_bare) DrawFootShade(x, y);
            DrawTrail(x, y, false, clipW, clipH);
            _batch.Clear();
            V3 at = OnScreen(new V3(), x, y);
            DrawFigure(side / Side, at.X, at.Y);
            _batch.Draw(Target);
            DrawTrail(x, y, true, clipW, clipH);
            if (cloud > 0.01f) DrawCloudInFront();
            DrawEyes(x, y);
            DrawWaves(x, y);
        }

        private void DrawFootShade(float x, float y)
        {
            float high = _pose[WukongPose.AIR];
            _lights.Shade(x, y + (GroundY - JointY + 0.004f) * _side, 0.40f * _side, 0.070f * _side, 0f, 0.34f / (1f + high * 0.02f));
            DrawLights();
        }

        // Hỏa nhãn kim tinh.
        protected virtual void DrawEyes(float x, float y)
        {
            if (_eyes <= 0) return;
            Color c = EyeColour(_eyes);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                V3 p = _body.HeadAt.At(33f, 2f, sd * 9.5f);
                V3 look = _body.HeadAt.F * 1f + _body.HeadAt.S * (sd * 0.45f);
                if (look.Z < 0.15f) continue;
                V3 at = OnScreen(p, x, y);
                float pulse = 0.85f + 0.15f * (float)Math.Sin(_animTime * 5.0 + sd), r = 0.040f * _side * Math.Min(1f, look.Z + 0.3f);
                _lights.Add(LightBatch.Disc, at.X, at.Y, r * 1.5f, r * 1.2f, 0f, c, 0.75f * pulse);
                _lights.Add(LightBatch.Star, at.X, at.Y, r * 2.4f, r * 1.1f, 0.1f, Mix(c, Color.White, 0.55f), 0.8f * pulse);
            }
            DrawLights();
        }

        private Color EyeColour(int code)
        {
            switch (code)
            {
                case 1: return Color.FromArgb(255, 120, 24);
                case 2: return Color.FromArgb(70, 200, 255);
                case 3: return Color.FromArgb(190, 80, 255);
                default: return Rainbow((float)(_animTime * 0.35));
            }
        }

        private static Color Rainbow(float turn)
        {
            double a = turn * Math.PI * 2.0;
            return Color.FromArgb((int)(150 + 105 * Math.Sin(a)), (int)(150 + 105 * Math.Sin(a + 2.094)), (int)(150 + 105 * Math.Sin(a + 4.189)));
        }

        // Nothing of him is a picture any more.
        protected override PointF MouthPlace { get { return new PointF(0.60f, 0.32f); } }
        protected override int MipsKept { get { return 1; } }
        protected override Bitmap PickPicture(out int slot, out RectangleF box) { throw new InvalidOperationException(); }
    }
}
