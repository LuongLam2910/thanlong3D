using System;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // THE STAFF IN THE SKILLS: where it is at every moment of a blow, a whirl or the strike of a double. The rules, the lights
    // and whoever has it in his hands all go by this, so that it hits where it is seen.
    // =========================================================================
    internal static class StaffWork
    {
        public const float InHand = 0.49f;          // as long as he always carries it, in parts of how far a blow reaches

        public static float Smooth(float t) { t = Math.Max(0f, Math.Min(1f, t)); return t * t * (3f - 2f * t); }

        // Of one of the first two blows: how far it is off its aim in radians, how far it reaches and how bright its way is, both 0..1.
        public static float Swung(PkShot s, float age, out float length, out float seen)
        {
            float d = s.Skill.Delay, t = age / d, after = age - d;
            if (s.Skill.Zone == SwingZone.Lane)
            {
                // Lifted over his head, then it comes down faster and faster while it grows.
                float up = Smooth(t / 0.42f), down = Math.Max(0f, Math.Min(1f, (t - 0.42f) / 0.58f));
                length = InHand + 0.22f * up + (0.78f - InHand) * down * (2f - down) - (1f - InHand) * Smooth((after - 0.14f) / 0.20f);
                seen = Math.Min(1f, t / 0.18f) * Math.Max(0f, Math.Min(1f, 1f - (after - 0.14f) / 0.16f));
                // The far end jumps once more where it has struck.
                float off = after > 0f ? 0.05f * (float)Math.Abs(Math.Sin(after * 26f)) * Math.Max(0f, 1f - after / 0.2f) : (1.85f + 0.55f * up) * (1f - down * down * down);
                return -s.Side * off;
            }
            // Drawn back, then right across.
            float half = s.Skill.Spread * (float)Math.PI / 360f, back = Smooth(age / (d - 0.13f)), over = Smooth((after + 0.13f) / 0.20f);
            length = InHand + (1f - InHand) * (Smooth(age / (d - 0.04f)) - Smooth((after - 0.12f) / 0.20f));
            seen = Math.Min(1f, t / 0.18f) * Math.Max(0f, Math.Min(1f, 1f - (after - 0.10f) / 0.18f));
            return s.Side * half * (-0.90f - 0.40f * back + 2.42f * over);
        }

        // How far a double has come on its way out: 0 stands there .. 1 strikes now.
        public static float Striking(PkShot s) { return Math.Max(0f, 1f - (s.Life - s.Age) / 0.30f); }

        // How far the whirling staff has grown.
        public static float Grown(PkShot s) { return Math.Min(1f, Math.Min(0.30f + s.Age / 0.16f, 0.15f + (s.Life - s.Age) / 0.14f)); }

        // It turns around his middle: how far it has turned, and half its length in units of the arena.
        public static bool Spins(PkShot s, out float angle, out float half)
        {
            angle = half = 0f;
            if (s.Skill.Shape == SkillShape.Whirl) { angle = PkArena.StaffAngle(s, s.Age); half = s.Radius * Grown(s); return true; }
            float t = s.Skill.Shape == SkillShape.Vanish ? Striking(s) : 0f;
            if (t <= 0f) return false;
            angle = s.Side * t * 7.5f;
            half = s.Radius * (0.35f + 0.65f * t);
            return true;
        }

        // How much of it is up to the skill and not to his own move: 0..1.
        public static float Hold(PkShot s)
        {
            float t = s.Skill.Shape == SkillShape.Vanish ? s.Age - (s.Life - 0.30f) : s.Age, left = s.Life - s.Age;
            return Smooth(t / 0.09f) * (s.Skill.Shape == SkillShape.Vanish ? 1f : Smooth(left / (s.Skill.Shape == SkillShape.Whirl ? 0.10f : 0.14f)));
        }

        // Whether the skill moves the staff at all just now.
        public static bool Moves(PkShot s)
        {
            if (s.Done) return false;
            if (s.Skill.Shape == SkillShape.Vanish) return Striking(s) > 0f;
            return s.Skill.Shape == SkillShape.Whirl || s.Skill.Shape == SkillShape.Swing && s.Skill.Zone != SwingZone.Circle;
        }
    }

    // Where the staff of a skill is, as he holds it: in pixels from the middle of his body.
    internal sealed class StaffGrip
    {
        public V3 Middle, Way;
        public float Scale, Swell;      // pixels per unit of the mesh; how many times thicker its far end is
        public float Age;               // of the skill when that was so
    }

    // =========================================================================
    // NGỘ KHÔNG AT HIS SKILLS: his hands lead the staff to where the skill strikes, and it grows out of them. It is drawn by the
    // scene of the fight, over everybody and wherever it reaches, for his own window would cut it off.
    // =========================================================================
    internal sealed partial class WukongRenderer
    {
        private struct Hands { public V3 At, Way, Middle; public float Size, Right, Left; }

        private const float Butt = 131f, Apart = 50f;       // from the near end of the staff to the right hand, and from that one to the left

        private PkShot _art, _double, _spent;
        private WukongClip _artClip;
        private float _artRate = 1f, _artAge, _artStill;
        private float _held;                        // 0: his own move holds the staff .. 1: the skill does
        private float _turned;                      // degrees he has spun around with the staff
        private float _swell = 1f;
        private Hands _shown, _from, _goal;
        private bool _onFeet, _bare;                // a double or a shadow: no cloud; no shade under it either

        // This one is not himself but the double he has left behind.
        public void FollowDouble(PkShot s)
        {
            _double = s;
            _onFeet = true;
        }

        private void ResetArt()
        {
            _art = null;
            _artClip = null;
            _held = _turned = 0f;
        }

        // He throws a skill that has moves of its own.
        private bool Perform(PkFighter f, MascotSkill skill)
        {
            if (skill.Shape == SkillShape.Combo)
            {
                WukongClip clip = f.LastStep == 0 ? WukongMoves.Smash : f.LastStep == 1 ? WukongMoves.Sweep : WukongMoves.Plant;
                _artClip = clip;
                _artRate = clip.Hit / Math.Max(0.05f, skill.Steps[f.LastStep].Delay);       // it lands when the blow does
                _actor.Play(clip, 26f);
                return true;
            }
            if (skill.Shape == SkillShape.Whirl) { _actor.Play(WukongMoves.Cyclone, 18f); return true; }
            if (skill.Shape == SkillShape.Peach) { _actor.Play(WukongMoves.Scatter, 26f); return true; }
            if (skill.Shape != SkillShape.Vanish) return false;
            _actor.Run(20f);
            return true;
        }

        private bool Whirling { get { return _art != null && (_art.Skill.Shape == SkillShape.Whirl || _art.Skill.Shape == SkillShape.Vanish); } }

        private void StepArt(float dt)
        {
            PkShot s = _double != null ? _double : _followed == null ? null : _followed.Whirl != null ? _followed.Whirl : _followed.Swing;
            if (s != null && !StaffWork.Moves(s)) s = null;
            // One that nobody counts on any more, because the fight is over.
            if (s == null || s != _art || s.Age != _artAge) _artStill = 0f;
            else if ((_artStill += dt) > 0.25f) _spent = s;
            if (s == _spent) s = null;
            if (s != null && s != _art) _from = _shown;
            _art = s;
            if (s != null) _artAge = s.Age;

            float angle, half;
            if (_art != null)
            {
                _held = StaffWork.Hold(_art);
                if (StaffWork.Spins(_art, out angle, out half))
                    _turned = _art.Skill.Shape == SkillShape.Whirl ? _art.Side * 180f * _art.Age / _art.Skill.Period : _art.Side * 720f * StaffWork.Striking(_art);
                return;
            }
            // Knocked out of his hands: it is back at once, and he comes to a stop the short way round.
            _held = _artClip != null && IsBlow(_artClip) ? Math.Max(0f, _held - dt / 0.12f) : 0f;
            _turned = (float)Math.IEEERemainder(_turned, 360.0) * (float)Math.Exp(-14f * dt);
            if (Math.Abs(_turned) < 0.5f) _turned = 0f;
        }

        private static V3 Blend(V3 a, V3 b, float t) { return a + (b - a) * t; }

        private Hands HandsNow()
        {
            Hands h = new Hands();
            h.At = _body.HandR; h.Way = _body.StaffDir; h.Middle = _body.StaffMiddle; h.Size = _body.StaffSize;
            h.Right = _pose[WukongPose.GR]; h.Left = _pose[WukongPose.GL];
            return h;
        }

        // The middle of his body, on which everything in a fight hangs, in the pixels of the body.
        private float MiddleY { get { return ((BodyArea.Top + BodyArea.Bottom) * 0.5f - GroundY) * Side; } }

        // After his own move has put him in place: his hands go to where the skill needs them.
        private void HoldStaff()
        {
            _swell = 1f;
            _body.HideStaff = false;
            if (_held <= 0.001f) { _shown = HandsNow(); return; }
            PkShot s = _art;
            Hands own = HandsNow();
            if (s != null)
            {
                PkFighter f = s.Owner;
                float unit = BodyArea.Height * Side / (215f * Math.Max(0.05f, s.Size * f.Drawn)), wide = 1f / (float)Math.Sqrt(f.Tall), angle, half;     // pixels of the body for one unit of the arena
                if (StaffWork.Spins(s, out angle, out half))
                {
                    Hands goal = new Hands();
                    goal.Way = new V3((float)Math.Cos(angle) * wide, (float)Math.Sin(angle) * wide * f.Tall, 0f);
                    float far = goal.Way.Length;
                    goal.Way = goal.Way * (1f / far);
                    goal.Middle = new V3(0f, MiddleY, 60f);
                    goal.Size = half * unit * far / WukongBody.StaffHalf;
                    Hands was = s.Age < 0.12f || s.Skill.Shape == SkillShape.Vanish ? _from : own;
                    if (V3.Dot(was.Way, goal.Way) < 0f) was.Way = was.Way * -1f;        // both of its ends are the same
                    _shown = goal;
                    _shown.Way = Blend(was.Way, goal.Way, _held).Unit();
                    _shown.Middle = Blend(was.Middle, goal.Middle, _held);
                    _shown.Size = was.Size + (goal.Size - was.Size) * _held;
                    _body.HideStaff = true;
                    return;
                }
                float length, seen, at = s.Angle + StaffWork.Swung(s, s.Age, out length, out seen), reach = s.Range * length * unit;
                V3 end = new V3((float)Math.Cos(at) * reach * wide, MiddleY + (float)Math.Sin(at) * reach * wide * f.Tall, 0f);
                V3 chest = Blend(_body.Pelvis.O, _body.Chest.O, 0.75f), to = end - chest;
                _goal.At = chest + to.Unit() * 96f + new V3(0f, 0f, 30f);
                to = end - _goal.At;
                _goal.Way = to.Unit();
                _goal.Size = (to.Length + Butt) / (WukongBody.StaffHalf * 2f);
                _goal.Right = Butt - WukongBody.StaffHalf * _goal.Size;
                _goal.Left = _goal.Right - Apart;
                _swell = 1f + ((s.Skill.Zone == SwingZone.Lane ? 2.9f : 1.7f) - 1f) * _held * Math.Max(0f, Math.Min(1f, (length - StaffWork.InHand) / (1f - StaffWork.InHand)));
                _body.HideStaff = true;
            }
            Hands old = s != null && s.Age < s.Skill.Delay * 0.6f ? _from : own;
            V3 way = Blend(old.Way, _goal.Way, _held), hand = Blend(old.At, _goal.At, _held);
            if (way.Length < 0.2f) way = _goal.Way;
            V3 r = _body.InRoot(hand);
            _pose[WukongPose.HX] = r.X; _pose[WukongPose.HY] = r.Y; _pose[WukongPose.HZ] = r.Z;
            _pose[WukongPose.GR] = old.Right + (_goal.Right - old.Right) * _held;
            _pose[WukongPose.GL] = old.Left + (_goal.Left - old.Left) * _held;
            _pose[WukongPose.ONL] += (1f - _pose[WukongPose.ONL]) * _held;
            _pose[WukongPose.SLEN] = old.Size + (_goal.Size - old.Size) * _held;
            _body.Aim = way.Unit();
            _body.Pose(_pose, _yaw, _leant * (float)Math.Sin(_yaw) / 0.853f);
            _body.Aim = new V3();
            _shown = HandsNow();
        }

        // For the scene of the fight.
        private void ShowStaff()
        {
            if (_art == null) return;
            V3 at = OnScreen(_shown.Middle, 0f, -(BodyArea.Top + BodyArea.Bottom - 2f * JointY) * 0.5f * _side);
            _art.Grip = new StaffGrip { Middle = at, Way = _shown.Way, Scale = _side / Side * _shown.Size * (1f + _shown.Middle.Z * 0.00055f), Swell = _swell, Age = _art.Age };
        }

        // Running on his feet, for the pictures of his shadows. phase: 1 = two steps.
        public void PoseRunning(float phase, float scale, RealmInfo realm, DragonVisualLoadout gear)
        {
            float x = Jx[0], y = Jy[0];
            Wear(gear);
            _onFeet = _bare = true;
            for (int i = 0; i < 16; i++)
            {
                base.StepKinematics(1f / 60f, x, y, 0f, scale, realm.SpineCount, 0f, 0, new PointF(x, y), realm);
                StepFlight(1f / 60f, 0f, scale);
                _actor.Run(14f);
                _actor.RunPhase = phase;
                _actor.RunHaste = 1f;
                _actor.Step(1f / 60f, 1f);
                StandStill();
                PoseBody();
                _body.StepCloth(1f / 60f, new V3(420f, 0f, 0f), new V3(), _animTime, 0.8f);
            }
            Particles.Clear();
        }
    }
}
