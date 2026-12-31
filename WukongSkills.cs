using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DesktopDragon3D
{
    // =========================================================================
    // THE SKILLS OF NGỘ KHÔNG, for everything the other mascots have no use for: three blows with the staff on one key,
    // each on ground of another shape and strongest at another part of it; a leap out of sight that leaves a double behind;
    // the somersault on the cloud; and whirling with the staff. First the rules, then the pictures. Nothing of it burns,
    // unless the staff he carries is made of fire. How the staff moves is in WukongArts.cs.
    // =========================================================================

    internal sealed partial class PkArena
    {
        private const float KeyEarly = 0.6f;        // so long a key that was pressed too soon is remembered

        // ------------------------------------------------------------ three blows

        // What the key does next: the blow whose turn it is, or the skill itself.
        public static MascotSkill BlowOf(PkFighter f, int slot)
        {
            MascotSkill skill = f.Skill(slot);
            return skill.Shape == SkillShape.Combo ? skill.Steps[f.InCombo(slot) ? Math.Min(f.ComboNext, skill.Steps.Length - 1) : 0] : skill;
        }

        private static void CountBlow(PkFighter f, int slot, MascotSkill skill, int step)
        {
            f.ComboSlot = slot;
            f.ComboNext = step + 1;
            f.ComboLeft = skill.Window;
            f.ComboWait = skill.VolleyGap;
            f.ComboSince = f.QueuedLeft = 0f;
            f.LastStep = step;
            f.Cooldown[slot] = 0f;
            if (f.ComboNext >= skill.Steps.Length) EndCombo(f);
        }

        // All blows struck, or the time for the next one has run out: only now it has to wait.
        private static void EndCombo(PkFighter f)
        {
            f.QueuedLeft = 0f;
            if (f.ComboNext == 0) return;
            f.ComboNext = 0;
            f.Cooldown[f.ComboSlot] = f.Skill(f.ComboSlot).Cooldown;
        }

        private static void RunCombo(PkFighter f, float dt)
        {
            f.StandLeft = Less(f.StandLeft, dt);
            f.ComboWait = Less(f.ComboWait, dt);
            f.ComboSince = Math.Min(99f, f.ComboSince + dt);
            if (f.ComboNext == 0) return;
            f.ComboLeft = Less(f.ComboLeft, dt);
            if (f.ComboLeft <= 0f) EndCombo(f);
        }

        // The key came while the last blow was still going on: the next one follows as soon as it can.
        private bool Remember(PkFighter f, int slot)
        {
            if (!f.IsMe || !f.InCombo(slot) || !f.Alive || f.StunLeft > 0f || f.DashLeft > 0f || f.Whirl != null) return false;
            f.QueuedLeft = KeyEarly;
            return true;
        }

        private void RunQueue(PkFighter f, float dt)
        {
            if (f.QueuedLeft <= 0f) return;
            f.QueuedLeft = Less(f.QueuedLeft, dt);
            if (!f.InCombo(f.ComboSlot)) { f.QueuedLeft = 0f; return; }
            if (CanCast(f, f.ComboSlot) != CastResult.Done) return;
            f.QueuedLeft = 0f;
            Cast(f, f.ComboSlot, new PointF(f.AimX, f.AimY));
        }

        // A friend tells which blow it was. Any message may have got lost, but none may come too often.
        private static bool MayStrike(PkFighter f, int slot, MascotSkill skill, int step)
        {
            if (f.InCombo(slot) && step > 0) return step >= f.ComboNext && f.ComboSince > skill.VolleyGap - 0.3f;
            return f.ComboSince > skill.Cooldown - 0.5f;
        }

        private void BeginSwing(PkFighter f, int slot, MascotSkill blow, PointF from, float dx, float dy, float size)
        {
            PkShot s = AddShot(f, slot, blow, from.X, from.Y, blow.Delay + 0.42f, size);
            s.Angle = (float)Math.Atan2(dy, dx);
            s.Side = dx >= 0f ? 1 : -1;
            f.Swing = s;
            if (f.IsRemote) return;
            f.GoingHome = false;
            f.StandLeft = blow.Delay + 0.06f;
        }

        private void StepSwing(PkShot s)
        {
            if (s.Sent == 0)
            {
                PkFighter f = s.Owner;
                // Knocked out of its hands before it came down.
                if (!f.Alive || f.StunLeft > 0f || f.TossLeft > 0f) { s.Done = true; return; }
                if (s.Age < s.Skill.Delay) return;
                s.Sent = 1;
                if (Released != null) Released(s);
                for (int i = 0; i < Fighters.Count; i++)
                {
                    PkFighter o = Fighters[i];
                    int hit = o == f || !o.Alive ? 0 : InZone(s, o);
                    if (hit == 0) continue;
                    Strike(s, o, hit == 2);
                    if (SkillLanded != null) SkillLanded(s, o.X, o.Y);
                }
            }
            if (s.Age >= s.Life) s.Done = true;
        }

        // 0: out of it, 1: hit, 2: hit where the blow is strongest and thrown up.
        public static int InZone(PkShot s, PkFighter f)
        {
            float dx = f.X - s.X, dy = f.Y - s.Y, far = (float)Math.Sqrt(dx * dx + dy * dy), body = f.Body * 0.8f, reach = s.Range, edge = reach * (1f - s.Skill.Sweet);
            if (s.Skill.Zone == SwingZone.Circle)
            {
                if (far > s.Radius + body) return 0;
                return far <= s.Radius * s.Skill.Sweet + body * 0.35f ? 2 : 1;
            }
            if (s.Skill.Zone == SwingZone.Lane)
            {
                float cos = (float)Math.Cos(s.Angle), sin = (float)Math.Sin(s.Angle), along = dx * cos + dy * sin;
                if (along < -body * 0.5f || along > reach + body || Math.Abs(dy * cos - dx * sin) > s.Radius + body) return 0;
                return along > edge ? 2 : 1;
            }
            if (far > reach + body) return 0;
            if (far > body)
            {
                double off = Math.Atan2(dy, dx) - s.Angle;
                off -= Math.PI * 2.0 * Math.Round(off / (Math.PI * 2.0));
                if (Math.Abs(off) > s.Skill.Spread * Math.PI / 360.0 + Math.Asin(Math.Min(1.0, body / far))) return 0;
            }
            return far > edge ? 2 : 1;
        }

        // ------------------------------------------------------------ out of sight

        // The double stays where the leap began, and the shot with it.
        private void Vanish(PkFighter f, int slot, MascotSkill skill, PointF from, float dx, float dy, float far, float size)
        {
            float way = Math.Max(120f, Math.Min(skill.RangeAt(size), far));
            PkShot s = AddShot(f, slot, skill, from.X, from.Y, skill.Hold, size);
            s.VX = dx * skill.Speed;
            s.VY = dy * skill.Speed;
            s.Lead = way / skill.Speed;
            s.Side = dx >= 0f ? 1 : -1;
            f.HiddenLeft = skill.Hold;
            f.FoundLeft = 0f;
            if (f.IsRemote) return;
            f.GoingHome = false;
            f.DashLeft = s.Lead;
            f.DashVX = s.VX;
            f.DashVY = s.VY;
            if (f.IsMe) Say(f, "TÀN HÌNH", Color.FromArgb(255, 226, 150), false);
        }

        // Whoever attacks, or is held by somebody, can be seen again.
        private static void RunHidden(PkFighter f, float dt)
        {
            f.FoundLeft = Less(f.FoundLeft, dt);
            if (f.HiddenLeft > 0f) f.HiddenLeft = f.Firing || !f.Alive || f.StunLeft > 0f || f.RootLeft > 0f || f.TossLeft > 0f ? 0f : Less(f.HiddenLeft, dt);
            float want = f.HiddenLeft <= 0f ? 1f : f.IsMe ? 0.5f : 0f;
            f.Shown += (want - f.Shown) * (1f - (float)Math.Exp(-16f * dt));
            if (Math.Abs(want - f.Shown) < 0.02f) f.Shown = want;
        }

        // A friend's computer tells all the time whether it is out of sight, so a lost message does no harm.
        private void SeeHidden(PkFighter f, bool on)
        {
            if (on) { if (f.Alive && f.FoundLeft <= 0f && SlotOf(f, SkillShape.Vanish) >= 0) f.HiddenLeft = Math.Max(f.HiddenLeft, 0.4f); return; }
            if (f.HiddenLeft <= 0f) return;
            foreach (PkShot s in Shots) if (s.Owner == f && s.Skill.Shape == SkillShape.Vanish && s.Age < 0.6f) return;      // this was told before it leapt
            f.HiddenLeft = 0f;
        }

        // The double strikes around itself and is gone.
        private void StepDouble(PkShot s)
        {
            if (!s.Owner.Alive) { s.Done = true; return; }
            if (s.Age < s.Life) return;
            s.Done = true;
            if (SkillLanded != null) SkillLanded(s, s.X, s.Y);
            Sweep(s, s.X, s.Y);
        }

        // As the others in the room see it.
        public RemoteDragonPeer PeerOf(PkFighter f)
        {
            RemoteDragonPeer peer;
            return _room.Peers.TryGetValue(f.Uid, out peer) ? peer : null;
        }

        // ------------------------------------------------------------ whirling staff

        private void BeginWhirl(PkFighter f, int slot, MascotSkill skill, float dx, float dy, float size)
        {
            PkShot s = AddShot(f, slot, skill, f.X, f.Y, skill.Hold + 0.02f, size);
            s.Side = dx >= 0f ? 1 : -1;
            s.Angle = (float)Math.Atan2(dy, dx) - s.Side * 1.1f;
            s.Due = new Dictionary<PkFighter, float>();
            s.Waves = new Dictionary<PkFighter, int>();
            f.Whirl = s;
            f.GoingHome = false;
        }

        private static void EndWhirl(PkFighter f)
        {
            if (f.Whirl == null) return;
            f.Whirl.Done = true;
            f.Whirl = null;
        }

        // Of one half of the staff; the other one points the opposite way.
        public static float StaffAngle(PkShot s, float age) { return s.Angle + s.Side * (float)Math.PI * age / s.Skill.Period; }

        private void StepWhirl(PkShot s, float dt)
        {
            PkFighter f = s.Owner;
            s.X = f.X;
            s.Y = f.Y;
            if (f.Whirl != s || !f.Alive || f.StunLeft > 0f || f.Resting || s.Age >= s.Life)
            {
                s.Done = true;
                if (f.Whirl == s) f.Whirl = null;
                return;
            }
            if (!f.IsRemote)
            {
                f.HasteBy = s.Skill.Haste;
                f.HasteLeft = Math.Max(f.HasteLeft, 0.12f);
            }
            for (int i = 0; i < Fighters.Count; i++)
            {
                PkFighter o = Fighters[i];
                float due;
                int had;
                if (o == f || !o.Alive || s.Due.TryGetValue(o, out due) && s.Age < due) continue;
                s.Waves.TryGetValue(o, out had);
                if (had >= s.Skill.Count || !Sweeps(s, o, s.Age - dt, s.Age)) continue;
                float dx = o.X - s.X, dy = o.Y - s.Y, far = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy)), at = Math.Max(0f, far - o.Body * 0.5f) / far;
                // The same half is still touching it for a while, close by all the time; the next blow is that of the other half.
                s.Due[o] = s.Age + (far < o.Body * 1.4f ? 0.95f : 0.72f) * s.Skill.Period;
                s.Waves[o] = had + 1;
                Strike(s, o);
                if (SkillLanded != null) SkillLanded(s, s.X + dx * at, s.Y + dy * at);
            }
        }

        // Whether the staff passed over somebody between two ages of the skill.
        private static bool Sweeps(PkShot s, PkFighter o, float from, float to)
        {
            float dx = o.X - s.X, dy = o.Y - s.Y, far = (float)Math.Sqrt(dx * dx + dy * dy), thick = o.Body * 0.8f + 12f * s.Size;
            if (far > s.Radius + o.Body * 0.8f) return false;
            if (far <= thick) return true;
            double half = Math.Asin(thick / far), at = Math.Atan2(dy, dx);
            int steps = 1 + (int)((to - from) / 0.012f);
            for (int i = 1; i <= steps; i++)
            {
                double off = StaffAngle(s, from + (to - from) * i / steps) - at;
                off -= Math.PI * Math.Round(off / Math.PI);
                if (Math.Abs(off) <= half) return true;
            }
            return false;
        }
    }

    // =========================================================================
    // PICTURES OF THESE SKILLS
    // =========================================================================
    internal sealed partial class PkScene
    {
        private const int Pillars = 7;                  // of the third blow
        private const float PillarSize = 0.50f, PillarThick = 2.6f;

        private readonly GearBatch _pillars = new GearBatch(), _behind = new GearBatch();      // staffs over the mascots and under them
        private readonly GearMesh[] _thick = new GearMesh[WukongGear.Staffs];
        private readonly List<GearMesh> _swollen = new List<GearMesh>();
        private int _swells;

        private sealed class Strike { public float X, Y, Radius, Age; public Color Glow; }     // where something has just been hit
        private readonly List<Strike> _strikes = new List<Strike>();
        private const float StrikeSeconds = 0.5f;

        // The double of somebody who is out of sight: a Ngộ Không like himself, on a surface of its own.
        private sealed class Stand : IDisposable
        {
            public WukongRenderer R;
            public LayeredCanvas Veil;
            public PkShot Shot;
            public float HeadX, HeadY, Scale;

            public void Dispose()
            {
                R.Dispose();
                if (Veil != null) Veil.Dispose();
            }
        }

        private readonly List<Stand> _stands = new List<Stand>();
        private readonly DragonAssetBundle _monkeys;
        private readonly MonkeyGhosts _ghosts;
        private readonly Dictionary<PkFighter, bool> _hid = new Dictionary<PkFighter, bool>();

        private static bool Burns(PkShot s) { return s.Owner.Gear.BreathCode == 1; }

        private void Clash(float x, float y, float radius, Color glow, int sparks, float speed)
        {
            _strikes.Add(new Strike { X = x, Y = y, Radius = radius, Glow = glow });
            _fx.Sparks(ToX(x), ToY(y), glow, sparks, speed);
        }

        // Where the skills begin.
        private void OnStaffCast(PkFighter f, MascotSkill skill, Color glow)
        {
            float x = ToX(f.X), y = ToY(f.Y), z = f.Size;
            if (skill.Shape == SkillShape.Swing) { _fx.Shockwave(x, y, glow, 0.22f, 20f * z); return; }
            if (skill.Shape == SkillShape.Vanish)
            {
                // A flash of light, and he is two.
                _strikes.Add(new Strike { X = f.X, Y = f.Y, Radius = 56f * z, Glow = glow });
                _fx.Shockwave(x, y, glow, 0.36f, 40f * z);
                _fx.Sparks(x, y, glow, 26, 460f);
                return;
            }
            bool whirl = skill.Shape == SkillShape.Whirl;
            _fx.Shockwave(x, y, glow, whirl ? 0.40f : 0.35f, (whirl ? 60f : 26f) * z);
            _fx.Sparks(x, y, glow, whirl ? 24 : 10, whirl ? 620f : 380f);
        }

        // One of the three blows has come down.
        private void OnBlow(PkShot s)
        {
            Color glow = GlowOf(s);
            float z = s.Size, cos = (float)Math.Cos(s.Angle), sin = (float)Math.Sin(s.Angle), reach = s.Range;
            if (s.Skill.Zone == SwingZone.Lane)
            {
                float at = reach * (1f - s.Skill.Sweet * 0.5f), x = s.X + cos * at, y = s.Y + sin * at;
                Clash(x, y, 74f * z, glow, 30, 820f);
                _fx.Shockwave(ToX(x), ToY(y), glow, 0.42f, 52f * z);
                _marks.Add(new Mark { X = x, Y = y, Radius = 66f * z, Life = 0.6f, Full = 0.6f, Glow = glow, Shape = MarkShape.Impact, Seed = _rng.Next(100) });
                for (int i = 1; i < 6; i++) _fx.Sparks(ToX(s.X + cos * reach * i / 6f), ToY(s.Y + sin * reach * i / 6f), glow, 5, 460f);
                return;
            }
            if (s.Skill.Zone == SwingZone.Fan)
            {
                for (int i = 0; i < 9; i++)
                {
                    double a = s.Angle + (i / 8.0 - 0.5) * s.Skill.Spread * Math.PI / 180.0;
                    float far = reach * (1f - s.Skill.Sweet * 0.5f);
                    _fx.Sparks(ToX(s.X + (float)Math.Cos(a) * far), ToY(s.Y + (float)Math.Sin(a) * far), glow, 7, 620f);
                }
                return;
            }
            float px = ToX(s.X), py = ToY(s.Y);
            Clash(s.X, s.Y + 42f * z, s.Radius * s.Skill.Sweet, glow, 40, 900f);       // at his feet
            _fx.Shockwave(px, py, glow, 0.50f, s.Radius * 0.42f);
            _marks.Add(new Mark { X = s.X, Y = s.Y, Radius = s.Radius * 0.52f, Life = 0.6f, Full = 0.6f, Glow = glow, Shape = MarkShape.Impact, Seed = _rng.Next(100) });
            for (int i = 0; i < Pillars; i++) { PointF at = PillarAt(s, i); _fx.Sparks(ToX(at.X), ToY(at.Y), glow, 6, 420f); }
        }

        private void OnStaffLanded(PkShot s, float x, float y)
        {
            Color glow = GlowOf(s);
            float z = s.Size;
            if (s.Skill.Shape == SkillShape.Whirl) { Clash(x, y, 26f * z, glow, 8, 520f); return; }
            if (s.Skill.Shape == SkillShape.Swing) { Clash(x, y, 34f * z, glow, 12, 620f); return; }
            if (s.Skill.Shape == SkillShape.Vanish)
            {
                Clash(x, y, 58f * z, glow, 26, 700f);
                _fx.Shockwave(ToX(x), ToY(y), glow, 0.38f, s.Radius * 0.42f);
                return;
            }
            _fx.Shockwave(ToX(x), ToY(y), glow, 0.32f, 34f * z);
            _fx.Sparks(ToX(x), ToY(y), glow, 20, 620f);
        }

        // ------------------------------------------------------------ staffs

        private static PointF PillarAt(PkShot s, int i)
        {
            double a = i * Math.PI * 2.0 / Pillars - Math.PI * 0.5;       // none right in front of him
            float far = s.Radius * s.Skill.Sweet * 1.12f;
            return new PointF(s.X + (float)Math.Cos(a) * far, s.Y + (float)Math.Sin(a) * far);
        }

        // The pillars of the third blow shoot up out of the ground, stand, and sink.
        private static float Risen(PkShot s)
        {
            float after = s.Age - s.Skill.Delay;
            if (after < -0.07f) return 0f;
            if (after < 0.05f) return 1.14f * StaffWork.Smooth((after + 0.07f) / 0.12f);
            if (after < 0.20f) return 1f + 0.14f * Math.Max(0f, 1f - (after - 0.05f) / 0.07f);
            return 1f - StaffWork.Smooth((after - 0.20f) / 0.20f);
        }

        private void RaisePillars(GearBatch batch, PkShot s, bool front)
        {
            float up = Risen(s);
            if (up <= 0.03f) return;
            int code = s.Owner.Gear.BreathCode;
            if (_thick[code] == null) _thick[code] = WukongGear.Staff(code).Swollen(null, WukongBody.StaffHalf, PillarThick, PillarThick);
            for (int i = 0; i < Pillars; i++)
            {
                PointF at = PillarAt(s, i);
                if (at.Y > s.Y != front) continue;
                // It leans away from him a little and turns while it comes.
                float k = K * PillarSize * s.Size * up, half = WukongBody.StaffHalf * k, lean = (at.X - s.X) / s.Radius * 0.22f;
                GearFrame f = GearFrame.Facing(0f, 0f, 0f, 0.4f, k).Then(0f, 0f, 0f, 0f, 0f, lean, 1f).Then(0f, 0f, 0f, i + 5f * (1f - Math.Min(1f, up)), 0f, 0f, 1f);
                f.O = new V3(SeenX(at.X) + f.U.X * half, SeenY(at.Y) + 34f * s.Size * K + f.U.Y * half, SeenY(at.Y) - SeenY(s.Y));
                batch.Add(_thick[code], f, 0);
            }
        }

        // Over all mascots: the staff wherever a skill swings it.
        private void DrawStaffs(LayeredCanvas canvas)
        {
            _pillars.Clear();
            _swells = 0;
            foreach (PkShot s in Arena.Shots)
            {
                if (!s.Skill.Staff) continue;
                if (s.Skill.Shape == SkillShape.Swing && s.Skill.Zone == SwingZone.Circle) { RaisePillars(_pillars, s, true); continue; }
                StaffGrip h = s.Grip;
                if (h == null || s.Age - h.Age > 0.12f || s.Skill.Shape == SkillShape.Swing && s.Owner.Swing != s) continue;       // he has struck again since
                bool twin = s.Skill.Shape == SkillShape.Vanish;
                GearMesh staff = WukongGear.Staff(s.Owner.Gear.BreathCode);
                if (h.Swell > 1.02f)
                {
                    if (_swells >= _swollen.Count) _swollen.Add(null);
                    staff = _swollen[_swells] = staff.Swollen(_swollen[_swells], WukongBody.StaffHalf, 1f, h.Swell);
                    _swells++;
                }
                GearFrame f = new GearFrame();
                f.O = new V3(SeenX(twin ? s.X : s.Owner.X) + h.Middle.X, SeenY(twin ? s.Y : s.Owner.Y) + h.Middle.Y, h.Middle.Z);
                f.U = h.Way;
                f.F = V3.Cross(h.Way, Math.Abs(h.Way.Z) < 0.9f ? new V3(0f, 0f, 1f) : new V3(1f, 0f, 0f)).Unit();
                f.S = V3.Cross(f.F, f.U);
                f.Scale = h.Scale;
                _pillars.Add(staff, f, 0);
            }
            _pillars.Draw(canvas);
        }

        // ------------------------------------------------------------ out of sight

        private void StepDoubles(float dt)
        {
            foreach (Stand d in _stands) if (d.Shot != null && (d.Shot.Done || !Arena.Shots.Contains(d.Shot))) d.Shot = null;
            foreach (PkShot s in Arena.Shots)
            {
                if (s.Skill.Shape != SkillShape.Vanish || s.Done) continue;
                Stand d = null;
                foreach (Stand e in _stands) if (e.Shot == s) d = e;
                bool fresh = d == null;
                if (fresh)
                {
                    foreach (Stand e in _stands) if (e.Shot == null) d = e;
                    if (d == null) _stands.Add(d = new Stand { R = new WukongRenderer(_monkeys) });
                    d.Shot = s;
                }
                WukongRenderer r = d.R;
                RealmInfo look = s.Owner.Look;
                r.FormStar = Math.Max(1, s.Owner.Form);
                r.FacingSign = s.Side;
                d.Scale = SizeOf(MascotKind.Wukong, MascotCatalog.MaxStar, r) * K * s.Size;
                PointF off = HeadFrom(r, s.Side, d.Scale);
                d.HeadX = ToX(s.X) + off.X;
                d.HeadY = ToY(s.Y) + off.Y;
                r.FollowDouble(s);
                if (fresh) { r.Particles.Clear(); r.ResetPose(d.HeadX, d.HeadY); }
                r.StepKinematics(dt, d.HeadX, d.HeadY, s.Side > 0 ? 0f : 180f, d.Scale, look.SpineCount, 0f, 0, new PointF(d.HeadX, d.HeadY), look);
            }
        }

        // Under all mascots: the shadows he leaves behind, his double, and the pillars at the back.
        private void DrawDoubles(LayeredCanvas canvas)
        {
            _behind.Clear();
            foreach (PkShot s in Arena.Shots)
            {
                if (s.Skill.Shape == SkillShape.Swing && s.Skill.Zone == SwingZone.Circle) RaisePillars(_behind, s, false);
                if (s.Skill.Shape != SkillShape.Vanish) continue;
                const int shadows = 7;
                for (int i = 0; i < shadows; i++)
                {
                    float part = (i + 0.6f) / shadows, old = s.Age - part * s.Lead, fade = 1f - old / (0.36f + 0.34f * part);
                    if (old < 0f || fade <= 0f) continue;
                    _ghosts.Draw(canvas, s.Owner, i, SeenX(s.X + s.VX * s.Lead * part), SeenY(s.Y + s.VY * s.Lead * part), s.Side, s.Size * K, (int)(225f * fade));
                }
            }
            _behind.Draw(canvas);
            foreach (Stand d in _stands)
            {
                PkShot s = d.Shot;
                if (s == null || s.Done) continue;
                float x = SeenX(s.X), y = SeenY(s.Y);
                RectangleF box = d.R.GetFlightBox();
                int side = Math.Min(1200, (int)(Math.Max(box.Width, box.Height) * d.Scale * 1.5f) + 40);
                if (x < -side || y < -side || x > canvas.Width + side || y > canvas.Height + side) continue;
                if (d.Veil == null || d.Veil.Width < side) { if (d.Veil != null) d.Veil.Dispose(); d.Veil = new LayeredCanvas(side, side); }
                int left = (int)(ToX(s.X) - d.Veil.Width * 0.5f), top = (int)(ToY(s.Y) - d.Veil.Height * 0.5f);
                using (Graphics g = d.Veil.BeginFrame())
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    d.R.Target = d.Veil;
                    d.R.RenderDragon(g, left, top, d.Veil.Width, d.Veil.Height, s.Owner.Look, s.Owner.Gear, d.Scale, s.Owner.Look.SpineCount, 0f, false, 0.2f);
                    d.Veil.Finish(g);
                    g.Flush(FlushIntention.Sync);
                }
                d.Veil.EndFrame();
                canvas.Overlay(d.Veil, left - CamX, top - CamY, (int)(256f * Math.Min(1f, 0.35f + s.Age * 9f)));
            }
        }

        // The doubles that friends have left behind, for whoever draws the names and bars: they have to look real.
        public IEnumerable<PkShot> Doubles
        {
            get
            {
                foreach (PkShot s in Arena.Shots)
                    if (s.Skill.Shape == SkillShape.Vanish && !s.Done && s.Owner.IsRemote && s.Owner.Alive) yield return s;
            }
        }

        // Where the head of a double is on the surface, how big it is drawn, and how much room is needed above the head.
        public PointF DoubleHead(PkShot s, out float scale, out float room)
        {
            foreach (Stand d in _stands)
                if (d.Shot == s) { scale = d.Scale; room = d.R.HeadRoom; return new PointF(d.HeadX - CamX, d.HeadY - CamY); }
            scale = room = 0f;
            return new PointF(-1f, -1f);
        }

        private void StepStaffs(float dt)
        {
            for (int i = _strikes.Count - 1; i >= 0; i--) if ((_strikes[i].Age += dt) >= StrikeSeconds) _strikes.RemoveAt(i);
            StepDoubles(dt);
            foreach (PkFighter f in Arena.Fighters)
            {
                bool hidden = f.HiddenLeft > 0f, was;
                _hid.TryGetValue(f, out was);
                if (hidden != was)
                {
                    if (_hid.Count > 40) _hid.Clear();
                    _hid[f] = hidden;
                    if (!hidden && f.Alive)
                    {
                        // There he is again.
                        Color glow = SkillBook.GlowOf(f.Skill(1), f.Gear.BreathCode);
                        _fx.Shockwave(ToX(f.X), ToY(f.Y), glow, 0.30f, 34f * f.Size);
                        _fx.Sparks(ToX(f.X), ToY(f.Y), glow, 14, 420f);
                    }
                }
                // The shadows are made one by one, long before they are needed.
                if (f.Kind == MascotKind.Wukong && f.Unlocked(1) && _ghosts.Prepare(f, f.Size * K)) break;
            }
            foreach (PkShot s in Arena.Shots)
            {
                if (s.Skill.Shape != SkillShape.Whirl || _rng.NextDouble() > 60.0 * dt) continue;
                double a = PkArena.StaffAngle(s, s.Age) + (_rng.Next(2) == 0 ? 0.0 : Math.PI);
                float far = s.Radius * (0.75f + 0.25f * (float)_rng.NextDouble()), c = (float)Math.Cos(a), n = (float)Math.Sin(a);
                _fx.Ember(ToX(s.X + c * far), ToY(s.Y + n * far), GlowOf(s), -n * s.Side * 420f * K, c * s.Side * 420f * K, 14f * K);
            }
        }

        // ------------------------------------------------------------ light

        // On the ground: where a blow comes down, brightest where it throws people up.
        private void StaffGround(PkShot s)
        {
            Color glow = GlowOf(s);
            if (s.Skill.Shape == SkillShape.Whirl)
            {
                float grown = StaffWork.Grown(s);
                _low.Line(Round(s, s.Radius * grown), 3.2f, glow, 0.55f);
                _low.Glow(SeenX(s.X), SeenY(s.Y), s.Radius * 2.5f * grown * K, glow, 0.30f);
                return;
            }
            if (s.Skill.Shape == SkillShape.Vanish)
            {
                float t = StaffWork.Striking(s);
                if (t > 0f) _low.Line(Round(s, s.Radius), 2.6f, glow, 0.8f * t);
                return;
            }
            if (s.Skill.Shape != SkillShape.Swing) return;
            float early = Math.Min(1f, s.Age / s.Skill.Delay), after = s.Age - s.Skill.Delay, fade = after < 0f ? 1f : Math.Max(0f, 1f - after / 0.32f), power = (0.30f + 0.45f * early) * fade;
            if (power <= 0.02f) return;
            if (s.Skill.Zone == SwingZone.Circle)
            {
                float inner = s.Radius * s.Skill.Sweet;
                _low.Line(Round(s, s.Radius), 2.2f, glow, power);
                _low.Line(Round(s, inner), 3.4f, glow, power);
                _low.Seal(SeenX(s.X), SeenY(s.Y), inner * K, early, glow, fade);
                return;
            }
            float reach = s.Range, edge = reach * (1f - s.Skill.Sweet), w = s.Radius;
            if (s.Skill.Zone == SwingZone.Lane)
            {
                _low.Line(new PointF[] { Spot(s, 0f, -w), Spot(s, reach, -w), Spot(s, reach, w), Spot(s, 0f, w) }, 2.2f, glow, power);
                _low.Line(new PointF[] { Spot(s, edge, -w), Spot(s, edge, w) }, 1.6f, glow, power * 0.8f);
                PointF mid = Spot(s, (edge + reach) * 0.5f, 0f);
                _low.Glow(mid.X, mid.Y, w * 3.6f * K, glow, power * 0.9f);
                if (after <= 0f) return;
                // The ground has split under it.
                PointF[] crack = new PointF[10];
                for (int i = 0; i < crack.Length; i++) crack[i] = Spot(s, reach * (0.14f + 0.84f * i / 9f), (PkArena.Own(s.Seed % 7, i, 1) - 0.5f) * w * 0.9f);
                _low.Line(crack, 5.5f * Math.Max(0.1f, 1f - after / 0.40f), glow, Math.Max(0f, 1f - after / 0.40f));
                return;
            }
            double half = s.Skill.Spread * Math.PI / 360.0;
            PointF[] outer = Arc(s, reach, half), inside = Arc(s, edge, half), whole = new PointF[outer.Length + 2];
            whole[0] = whole[whole.Length - 1] = Spot(s, 0f, 0f);
            outer.CopyTo(whole, 1);
            _low.Line(whole, 2.2f, glow, power);
            _low.Line(inside, 1.6f, glow, power * 0.8f);
            _low.Line(Arc(s, (edge + reach) * 0.5f, half * 0.94), 15f * s.Size, glow, power * 0.35f);
        }

        // A place on the ground of a blow, on the surface: so far ahead and so far aside.
        private PointF Spot(PkShot s, float ahead, float aside)
        {
            float cos = (float)Math.Cos(s.Angle), sin = (float)Math.Sin(s.Angle);
            return new PointF(SeenX(s.X + cos * ahead - sin * aside), SeenY(s.Y + sin * ahead + cos * aside));
        }

        private PointF[] Round(PkShot s, float far)
        {
            PointF[] path = new PointF[57];
            for (int i = 0; i < path.Length; i++) path[i] = new PointF(SeenX(s.X + far * (float)Math.Cos(i * Math.PI / 28.0)), SeenY(s.Y + far * (float)Math.Sin(i * Math.PI / 28.0)));
            return path;
        }

        private PointF[] Arc(PkShot s, float far, double half)
        {
            PointF[] path = new PointF[13];
            for (int i = 0; i < path.Length; i++) path[i] = Spot(s, far * (float)Math.Cos(half * (i / 6.0 - 1.0)), far * (float)Math.Sin(half * (i / 6.0 - 1.0)));
            return path;
        }

        // Where somebody or the ground has just been hit.
        private void StaffLight()
        {
            foreach (Strike h in _strikes) _fx.StaffFlash(SeenX(h.X), SeenY(h.Y), h.Radius * K, h.Age, h.Glow);
        }

        // The light of the skills, over the mascots.
        private void StaffFire(PkShot s)
        {
            float x = SeenX(s.X), y = SeenY(s.Y), r = s.Radius * K, angle, half;
            int kind = KindOf(s);
            bool burns = Burns(s);
            Color glow = GlowOf(s);
            if (s.Skill.Shape == SkillShape.Vanish)
            {
                float t = StaffWork.Striking(s);
                if (t > 0.05f && StaffWork.Spins(s, out angle, out half))
                    for (int i = 0; i < 2; i++) _fx.Swoosh(x, y, r * 0.45f * t, half * K, angle - s.Side * 1.6f + i * 3.1416f, angle + i * 3.1416f, t, kind, glow, 0);
                return;
            }
            if (s.Skill.Shape == SkillShape.Whirl)
            {
                float grown = StaffWork.Grown(s), now = PkArena.StaffAngle(s, s.Age), power = Math.Min(1f, s.Age * 8f) * Math.Min(1f, (s.Life - s.Age) * 8f);
                for (int i = 0; i < 2; i++) _fx.Swoosh(x, y, r * 0.52f * grown, r * grown, now - s.Side * 1.75f + i * 3.1416f, now + i * 3.1416f, power, kind, glow, burns ? 3 : 0);
                _fx.Whirlwind(x, y, 66f * s.Size * K, s.Side, power, glow);
                // Blades of light fly off the staff to all sides, one ring after the other.
                for (int ring = 0; ring < 3; ring++)
                {
                    float turn = s.Age / (s.Skill.Period * 1.5f) - ring / 3f, run = turn - (float)Math.Floor(turn);
                    if (turn < 0f) continue;
                    for (int i = 0; i < 4; i++) _fx.Blade(x, y, r * (0.42f + 0.66f * run), i * 1.5708f + (float)Math.Floor(turn) * 0.9f + ring * 0.6f + s.Side * run * 0.9f, r * 0.30f, power * Math.Min(1f, run * 5f) * (1f - run), glow);
                }
                return;
            }
            if (s.Skill.Shape != SkillShape.Swing) return;
            float after = s.Age - s.Skill.Delay;
            if (s.Skill.Zone == SwingZone.Circle)
            {
                float up = Risen(s);
                if (up > 0.03f)
                    for (int i = 0; i < Pillars; i++)
                    {
                        PointF at = PillarAt(s, i);
                        _fx.Glow(SeenX(at.X), SeenY(at.Y) + 26f * s.Size * K, 92f * s.Size * K, glow, 0.55f * Math.Min(1f, up));
                    }
                float gone = after / 0.40f;
                if (gone > 0f && gone < 1f) _fx.Line(Round(s, s.Radius * (0.35f + 0.65f * (float)Math.Sqrt(gone))), 1.5f + 8f * (1f - gone), glow, 1f - gone);
                return;
            }
            // The wake of the staff.
            float length, seen, was, faint, to = StaffWork.Swung(s, s.Age, out length, out seen), from = StaffWork.Swung(s, Math.Max(0f, s.Age - 0.085f), out was, out faint);
            bool lane = s.Skill.Zone == SwingZone.Lane;
            float far = s.Range * length * K, fast = Math.Min(1f, Math.Abs(to - from) / 0.45f) * seen;
            if (fast > 0.05f) _fx.Swoosh(x, y, far * (lane ? 0.42f : 0.50f), far * 0.99f, Turned(s.Angle + from), Turned(s.Angle + to), fast, kind, glow, burns ? lane ? 4 : 5 : 0);
            // The far end glows, and most of all when it strikes.
            float end = Turned(s.Angle + to), hot = after < 0f ? 0.5f : Math.Max(0f, 1f - after / 0.25f);
            _fx.Glow(x + (float)Math.Cos(end) * far * 0.95f, y + (float)Math.Sin(end) * far * 0.95f, (lane ? 190f : 130f) * s.Size * K, glow, (0.35f + 0.65f * hot) * seen);
            // The second blow drives the air ahead of it, out to the rim.
            float blown = (after + 0.04f) / 0.26f;
            if (lane || blown <= 0f || blown >= 1f) return;
            float aim = Turned(s.Angle), out_ = Stretched(s.Range * (0.34f + 0.60f * blown), s.Angle);
            _fx.StaffWave(x + (float)Math.Cos(aim) * out_, y + (float)Math.Sin(aim) * out_, aim, s.Range * 0.34f * (0.6f + 0.4f * blown) * K, glow, blown, s.Seed, Math.Min(1f, 2.2f * (1f - blown)));
        }

        // skill: the blow whose turn it is; the picture has been moved to where the skill starts.
        private static void StaffRange(Graphics g, MascotSkill skill, float size, float dx, float dy, float far, float deg, Color c, Brush fill, Pen rim, Pen faint)
        {
            float reach = skill.RangeAt(size), r = skill.RadiusAt(size), edge = reach * (1f - skill.Sweet);
            using (SolidBrush strong = new SolidBrush(Color.FromArgb(120, c)))
            {
                if (skill.Shape == SkillShape.Vanish)
                {
                    float way = Math.Max(120f, Math.Min(reach, far)), w = 26f * size;
                    g.FillEllipse(fill, -r, -r, r * 2f, r * 2f);
                    g.DrawEllipse(faint, -r, -r, r * 2f, r * 2f);
                    g.RotateTransform(deg);
                    g.FillRectangle(fill, 0f, -w, way, w * 2f);
                    g.DrawRectangle(rim, 0f, -w, way, w * 2f);
                    g.DrawLines(rim, new PointF[] { new PointF(way - w * 1.4f, -w * 0.7f), new PointF(way - w * 0.4f, 0f), new PointF(way - w * 1.4f, w * 0.7f) });
                }
                else if (skill.Shape == SkillShape.Whirl || skill.Zone == SwingZone.Circle)
                {
                    g.FillEllipse(fill, -r, -r, r * 2f, r * 2f);
                    g.DrawEllipse(rim, -r, -r, r * 2f, r * 2f);
                    if (skill.Shape == SkillShape.Whirl) return;
                    float inner = r * skill.Sweet;
                    g.FillEllipse(strong, -inner, -inner, inner * 2f, inner * 2f);
                    g.DrawEllipse(faint, -inner, -inner, inner * 2f, inner * 2f);
                }
                else if (skill.Zone == SwingZone.Lane)
                {
                    g.RotateTransform(deg);
                    g.FillRectangle(fill, 0f, -r, edge, r * 2f);
                    g.FillRectangle(strong, edge, -r, reach - edge, r * 2f);
                    g.DrawRectangle(rim, 0f, -r, reach, r * 2f);
                }
                else
                {
                    float half = skill.Spread * 0.5f;
                    using (GraphicsPath rand = new GraphicsPath())
                    {
                        rand.AddArc(-reach, -reach, reach * 2f, reach * 2f, deg - half, half * 2f);
                        rand.AddArc(-edge, -edge, edge * 2f, edge * 2f, deg + half, -half * 2f);
                        rand.CloseFigure();
                        g.FillPath(strong, rand);
                    }
                    g.FillPie(fill, -edge, -edge, edge * 2f, edge * 2f, deg - half, half * 2f);
                    g.DrawPie(rim, -reach, -reach, reach * 2f, reach * 2f, deg - half, half * 2f);
                }
            }
        }
    }


    internal sealed partial class PkEffects
    {
        // A line of light. thick: in arena units.
        public void Line(PointF[] path, float thick, Color glow, float power)
        {
            float[] wide = new float[path.Length];
            for (int i = 0; i < wide.Length; i++) wide[i] = thick * K;
            _lights.Beam(path, wide, Hot(glow, 0.45f), glow, power);
        }

        // The crescent a staff leaves in the air, from one direction to the other: nothing where it was, broad where it is now.
        public void Swoosh(float x, float y, float near, float far, float from, float to, float power, int kind, Color glow, int flames)
        {
            const int steps = 10;
            if (power <= 0.03f) return;
            // The short way round.
            to -= (float)(Math.PI * 2.0 * Math.Round((to - from) / (Math.PI * 2.0)));
            for (int band = 0; band < 3; band++)
            {
                PointF[] path = new PointF[steps + 1];
                float[] thick = new float[steps + 1];
                float at = near + (far - near) * (0.34f + 0.31f * band);
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps, a = from + (to - from) * (band * 0.10f + (1f - band * 0.10f) * t);
                    path[i] = new PointF(x + (float)Math.Cos(a) * at, y + (float)Math.Sin(a) * at);
                    thick[i] = (far - near) * 0.105f * t * t + 0.4f;
                }
                _lights.Beam(path, thick, Hot(glow, band == 2 ? 0.7f : 0.35f), glow, power * (0.55f + 0.20f * band));
            }
            float back = to >= from ? -1.5708f : 1.5708f;
            for (int i = 0; i < flames; i++)
            {
                float t = 1f - (i + 0.2f) / flames, a = from + (to - from) * t, tall = (far - near) * (0.34f + 0.42f * t) * (1f + 0.12f * Wave(15.0, i * 2.1)), at = far - tall * 0.30f;
                AddFlame(kind, (int)(_animTime * 26.0) + i * 5, x + (float)Math.Cos(a) * at, y + (float)Math.Sin(a) * at, tall * 1.9f, tall * 0.86f, a + back, (int)(215f * power * (0.35f + 0.65f * t)), _w, _h);
            }
        }

        // A thin crescent that flies outwards from (x, y).
        public void Blade(float x, float y, float far, float angle, float length, float power, Color glow)
        {
            const int steps = 6;
            if (power <= 0.03f) return;
            PointF[] path = new PointF[steps + 1];
            float[] thick = new float[steps + 1];
            float half = length * 0.5f / Math.Max(1f, far);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps, a = angle + (t * 2f - 1f) * half;
                path[i] = new PointF(x + (float)Math.Cos(a) * far, y + (float)Math.Sin(a) * far);
                thick[i] = 0.4f + length * 0.045f * (float)Math.Sin(Math.PI * t);
            }
            _lights.Beam(path, thick, Hot(glow, 0.75f), glow, power);
        }

        // The air around somebody who spins on the spot.
        public void Whirlwind(float x, float y, float size, int side, float power, Color glow)
        {
            _lights.Add(LightBatch.Disc, x, y, size * 3.4f, size * 3.4f, 0f, Deep(glow), 0.45f * power);
            for (int band = 0; band < 4; band++)
            {
                const int steps = 10;
                PointF[] path = new PointF[steps + 1];
                float[] thick = new float[steps + 1];
                float w = size * (0.92f + 0.12f * Wave(6.0, band * 1.9)), high = size * (band * 0.52f - 0.86f);
                double turn = side * (_animTime * (17.0 + band * 1.3) + band * 1.7);
                for (int i = 0; i <= steps; i++)
                {
                    double a = turn + side * i * 3.6 / steps;
                    path[i] = new PointF(x + (float)Math.Cos(a) * w, y + high + (float)Math.Sin(a) * w * 0.24f);
                    thick[i] = 0.3f + 3.2f * K * (float)Math.Sin(Math.PI * i / steps);
                }
                _lights.Beam(path, thick, Hot(glow, 0.6f), glow, 0.75f * power);
            }
        }

        // A blade of air as his staff throws it. r: half as high as it is.
        public void StaffWave(float x, float y, float angle, float r, Color glow, float age, int seed, float power = 1f)
        {
            Color hot = Mix(glow, Color.White, 0.72f);
            float grown = r * (0.6f + 0.4f * Math.Min(1f, age / 0.12f)) * (1f + 0.04f * Wave(26.0, seed)), ca = (float)Math.Cos(angle), sa = (float)Math.Sin(angle);
            _lights.Add(LightBatch.Disc, x, y, r * 3.0f, r * 2.6f, angle, glow, 0.40f * power);
            const int N = 15;
            for (int layer = 0; layer < 4; layer++)
            {
                float size = grown * (1f - 0.15f * layer), back = grown * (0.45f + 0.30f * layer), half = 1.35f - 0.15f * layer;
                PointF[] p = new PointF[N];
                float[] thick = new float[N];
                for (int i = 0; i < N; i++)
                {
                    float a = (i / (N - 1f) * 2f - 1f) * half, along = size * (float)Math.Cos(a) - back, across = size * 1.15f * (float)Math.Sin(a);
                    p[i] = new PointF(x + ca * along - sa * across, y + sa * along + ca * across);
                    thick[i] = 0.2f + 0.075f * grown * (1f - 0.24f * layer) * (float)Math.Pow(Math.Sin(Math.PI * (i + 0.15) / (N - 0.7)), 1.3);
                }
                _lights.Beam(p, thick, hot, glow, (1f - 0.24f * layer) * power);
            }
            // Threads of air that it tears along.
            for (int i = 0; i < 5; i++)
            {
                float side = (i - 2) * 0.42f * grown, far = grown * (1.5f + 0.5f * Wave(9.0, i * 1.7 + seed)) * Math.Min(1f, age / 0.15f), near = grown * 0.25f;
                _lights.Beam(new PointF[] { new PointF(x - ca * near - sa * side, y - sa * near + ca * side), new PointF(x - ca * (near + far * 0.5f) - sa * side * 0.9f, y - sa * (near + far * 0.5f) + ca * side * 0.9f), new PointF(x - ca * (near + far) - sa * side * 0.8f, y - sa * (near + far) + ca * side * 0.8f) },
                    new float[] { 0.2f, 0.022f * grown, 0.2f }, hot, glow, 0.55f * power);
            }
            _lights.Add(LightBatch.Star, x + ca * grown * 0.5f, y + sa * grown * 0.5f, grown * 1.1f, grown * 0.8f, angle, hot, 0.7f * power);
        }

        // t: 0 it begins .. 1 the staff is there.
        public void Seal(float x, float y, float radius, float t, Color glow, float power = 1f)
        {
            float open = Math.Min(1f, t * 5f) * power, turn = (float)_animTime * 0.9f;
            _lights.Shade(x, y, radius * 1.7f * t, radius * 1.7f * t, 0f, 0.42f * t);
            _lights.Add(LightBatch.Ring, x, y, radius * 2.38f * open, radius * 2.38f * open, 0f, glow, 0.55f + 0.35f * t);
            float inner = radius * (1.75f - 0.75f * t);
            _lights.Add(LightBatch.Ring, x, y, inner, inner, 0f, glow, 0.30f + 0.5f * t);
            for (int i = 0; i < 8; i++)
            {
                // Points of a compass that close in on the middle.
                float a = turn + i * 0.7854f, ca = (float)Math.Cos(a), sa = (float)Math.Sin(a), from = radius * 0.97f * open, to = radius * (0.80f - 0.42f * t) * open;
                _lights.Beam(new PointF[] { new PointF(x + ca * from, y + sa * from), new PointF(x + ca * (from + to) * 0.5f, y + sa * (from + to) * 0.5f), new PointF(x + ca * to, y + sa * to) }, new float[] { 0.022f * radius, 0.014f * radius, 0.2f }, Mix(glow, Color.White, 0.6f), glow, (0.45f + 0.5f * t) * open);
            }
        }

        public void StaffFlash(float x, float y, float radius, float age, Color glow)
        {
            float p = (float)Math.Exp(-age * 6.5f), wide = radius * (1.3f + 5.5f * age);
            if (p < 0.02f) return;
            _lights.Add(LightBatch.Disc, x, y, radius * 2.6f, radius * 1.9f, 0f, glow, 0.9f * p);
            _lights.Add(LightBatch.Rays, x, y, radius * 2.8f, radius * 2.8f, age * 0.8f, Mix(glow, Color.White, 0.5f), 0.8f * p);
            _lights.Add(LightBatch.Star, x, y, radius * 3.2f, radius * 1.5f, 0f, Color.White, p);
            _lights.Add(LightBatch.Ring, x, y, wide, wide * 0.55f, 0f, Mix(glow, Color.White, 0.4f), p);
            // The ground bursts open along bright cracks.
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.698f + 0.2f, far = radius * (0.75f + 0.35f * (i * 0.618f % 1f)) * Math.Min(1f, 0.35f + age * 9f);
                PointF[] c = new PointF[4];
                for (int k = 0; k < 4; k++)
                {
                    float d = far * k / 3f, off = k == 0 ? 0f : ((i * 7 + k * 5) % 5 - 2) * 0.055f;
                    c[k] = new PointF(x + (float)Math.Cos(a + off) * d, y + (float)Math.Sin(a + off) * d * 0.8f);
                }
                _lights.Beam(c, new float[] { 0.020f * radius, 0.014f * radius, 0.010f * radius, 0.2f }, Mix(glow, Color.White, 0.7f), glow, Math.Min(1f, p * 1.6f));
            }
        }

        // Around him while the cloud carries him off: streaks of wind and wisps that stay behind. (dx, dy): which way he goes.
        public void CloudRush(float x, float y, float size, float dx, float dy, Color glow)
        {
            float far = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy)), ca = dx / far, sa = dy / far;
            Color hot = Mix(glow, Color.White, 0.75f);
            for (int i = 0; i < 9; i++)
            {
                float side = (i - 4) * 0.27f * size, back = size * (0.4f + 0.35f * Wave(31.0, i * 2.3)), len = size * (1.5f + 0.7f * Wave(17.0, i * 1.1));
                float ox = x - sa * side, oy = y + ca * side;
                _lights.Beam(new PointF[] { new PointF(ox - ca * back, oy - sa * back), new PointF(ox - ca * (back + len * 0.4f), oy - sa * (back + len * 0.4f)), new PointF(ox - ca * (back + len), oy - sa * (back + len)) },
                    new float[] { 0.2f, 0.022f * size, 0.2f }, hot, glow, 0.75f - 0.10f * Math.Abs(i - 4));
            }
            float angle = (float)Math.Atan2(sa, ca);
            _lights.Add(LightBatch.Disc, x - ca * size * 0.5f, y - sa * size * 0.5f, size * 3.2f, size * 1.9f, angle, glow, 0.38f);
            // The air he pushes ahead.
            StaffBow(x + ca * size * 0.35f, y + sa * size * 0.35f, angle, size * 1.05f, hot, glow, 0.8f);
        }

        private void StaffBow(float x, float y, float angle, float r, Color hot, Color glow, float power)
        {
            const int N = 13;
            PointF[] p = new PointF[N];
            float[] thick = new float[N];
            float ca = (float)Math.Cos(angle), sa = (float)Math.Sin(angle);
            for (int i = 0; i < N; i++)
            {
                float a = (i / (N - 1f) * 2f - 1f) * 1.2f, along = r * ((float)Math.Cos(a) - 0.45f), across = r * (float)Math.Sin(a);
                p[i] = new PointF(x + ca * along - sa * across, y + sa * along + ca * across);
                thick[i] = 0.2f + 0.035f * r * (float)Math.Sin(Math.PI * i / (N - 1.0));
            }
            _lights.Beam(p, thick, hot, glow, power);
        }

        // ------------------------------------------------------------ the four buttons

        private static void PaintStaffIcon(Graphics g, LayeredCanvas canvas, DragonAssetBundle assets, SkillShape shape, float s, int breathCode)
        {
            Bitmap he = assets.GetWukongPortrait(WukongCatalog.MaxStar);
            GraphicsState saved = g.Save();
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (shape == SkillShape.Dash)
            {
                g.TranslateTransform(s * 0.56f, s * 0.47f);
                g.RotateTransform(14f);
                Portrait(g, he, 0f, 0f, s * 0.84f);
            }
            else if (shape == SkillShape.Vanish)
                for (int i = 0; i < 3; i++)
                    using (ImageAttributes thin = new ImageAttributes())
                    {
                        thin.SetColorMatrix(new ColorMatrix { Matrix33 = 0.28f + 0.36f * i });
                        float k = s * 0.70f / Math.Max(he.Width, he.Height), w = he.Width * k, h = he.Height * k, x = s * (0.32f + 0.15f * i), y = s * 0.54f;
                        g.DrawImage(he, Rectangle.Round(new RectangleF(x - w * 0.5f, y - h * 0.5f, w, h)), 0, 0, he.Width, he.Height, GraphicsUnit.Pixel, thin);
                    }
            else
            {
                bool whirl = shape == SkillShape.Whirl;
                if (!whirl) Portrait(g, he, s * 0.36f, s * 0.60f, s * 0.66f);
                GearBatch batch = new GearBatch();
                GearMesh staff = WukongGear.Staff(breathCode).Swollen(null, WukongBody.StaffHalf, whirl ? 1.5f : 1.3f, whirl ? 1.5f : 3.2f);
                batch.Add(staff, whirl ? GearFrame.Facing(s * 0.5f, s * 0.5f, 0.785f, 0.4f, s * 0.92f / 386f) : GearFrame.Facing(s * 0.57f, s * 0.55f, 0.92f, 0.4f, s * 0.86f / 386f), 0);
                batch.Draw(canvas);
                canvas.Finish(g);
                if (whirl) Portrait(g, he, s * 0.5f, s * 0.52f, s * 0.60f);
            }
            g.Restore(saved);
        }

        // The parts of them that shine.
        private void StaffIcon(SkillShape shape, float s, Color glow)
        {
            float mid = s * 0.5f;
            if (shape == SkillShape.Dash) CloudRush(s * 0.56f, s * 0.50f, s * 0.30f, 1f, -0.12f, glow);
            else if (shape == SkillShape.Combo)
            {
                Swoosh(s * 0.16f, s * 0.90f, s * 0.34f, s * 0.86f, -1.60f, -0.62f, 1f, 0, glow, 0);
                Glow(s * 0.80f, s * 0.38f, s * 0.42f, glow, 0.7f);
            }
            else if (shape == SkillShape.Vanish)
            {
                Glow(s * 0.66f, s * 0.54f, s * 0.95f, glow, 0.4f);
                for (int i = 0; i < 4; i++) Line(new PointF[] { new PointF(s * (0.10f + 0.03f * i), s * (0.26f + 0.17f * i)), new PointF(s * (0.44f + 0.04f * i), s * (0.26f + 0.17f * i)) }, 1.6f, glow, 0.6f);
            }
            else
            {
                PointF[] round = new PointF[41];
                for (int i = 0; i < round.Length; i++) round[i] = new PointF(mid + s * 0.41f * (float)Math.Cos(i * Math.PI / 20.0), mid + s * 0.41f * (float)Math.Sin(i * Math.PI / 20.0));
                Line(round, 1.4f, glow, 0.6f);
                for (int i = 0; i < 2; i++) Swoosh(mid, mid, s * 0.24f, s * 0.44f, -2.5f + i * 3.1416f, -0.78f + i * 3.1416f, 1f, 0, glow, 0);
            }
        }
    }

    // =========================================================================
    // THE SHADOWS HE LEAVES BEHIND: himself while he runs, in all he wears, turned into light and kept as pictures
    // =========================================================================
    internal sealed class MonkeyGhosts : IDisposable
    {
        private const int Count = 4, Most = 8;          // pictures of one round of steps; looks that are kept

        private sealed class Set
        {
            public readonly PremulTextureBuffer[] Shadow = new PremulTextureBuffer[Count];
            public string Look;
            public float Unit;              // pixels per arena unit they were made for, times how big he is
            public int Used;
        }

        private readonly DragonAssetBundle _assets;
        private readonly List<Set> _sets = new List<Set>();
        private WukongRenderer _him;
        private int _turn;

        public MonkeyGhosts(DragonAssetBundle assets) { _assets = assets; }

        public void Dispose()
        {
            if (_him != null) _him.Dispose();
            _him = null;
        }

        private Set For(PkFighter f, float unit)
        {
            DragonVisualLoadout g = f.Gear;
            string look = f.Form + " " + g.SkinCode + " " + g.HatCode + " " + g.RobeCode + " " + g.BreathCode;
            Set found = null;
            foreach (Set s in _sets) if (s.Look == look) found = s;
            if (found != null && unit > found.Unit * 1.3f) { _sets.Remove(found); found = null; }
            if (found == null)
            {
                if (_sets.Count >= Most)
                {
                    Set oldest = _sets[0];
                    foreach (Set s in _sets) if (s.Used < oldest.Used) oldest = s;
                    _sets.Remove(oldest);
                }
                _sets.Add(found = new Set { Look = look, Unit = unit });
            }
            found.Used = ++_turn;
            return found;
        }

        // Makes one more picture, if any are still missing. unit: pixels per arena unit for somebody of his size.
        public bool Prepare(PkFighter f, float unit)
        {
            Set set = For(f, unit);
            for (int i = 0; i < Count; i++) if (set.Shadow[i] == null) { Make(f, set, i); return true; }
            return false;
        }

        private void Make(PkFighter f, Set set, int pose)
        {
            if (_him == null) _him = new WukongRenderer(_assets) { FacingSign = 1f };
            WukongRenderer r = _him;
            r.FormStar = Math.Max(1, f.Form);
            float scale = PkScene.SizeOf(MascotKind.Wukong, MascotCatalog.MaxStar, r) * set.Unit;
            RectangleF box = r.GetFlightBox();
            int side = (int)(Math.Max(box.Width, box.Height) * scale * 1.25f) + 24;
            PointF off = PkScene.HeadFrom(r, 1f, scale);
            r.ResetPose(side * 0.5f + off.X, side * 0.5f + off.Y);
            r.PoseRunning(pose / (float)Count, scale, f.Look, f.Gear);
            int[] from;
            using (LayeredCanvas canvas = new LayeredCanvas(side, side))
            {
                using (Graphics g = canvas.BeginFrame())
                {
                    r.Target = canvas;
                    r.RenderDragon(g, 0, 0, side, side, f.Look, f.Gear, scale, f.Look.SpineCount, 0f, false, 0f);
                    canvas.Finish(g);
                    g.Flush(FlushIntention.Sync);
                }
                r.Target = null;
                from = new PremulTextureBuffer(canvas.Bitmap).Pixels;
            }
            // Dark parts turn into the deep colour of his staff, bright ones into its light.
            Color glow = WukongRenderer.ElementColour(f.Gear.BreathCode);
            int[] to = new int[from.Length];
            for (int i = 0; i < from.Length; i++)
            {
                uint c = (uint)from[i], a = c >> 24;
                if (a == 0u) continue;
                float light = Math.Min(1f, ((c >> 16 & 255u) * 0.3f + (c >> 8 & 255u) * 0.5f + (c & 255u) * 0.2f) / a), k = a * 0.80f;
                float low = 0.62f + 0.38f * light, white = 0.70f * light * light;
                to[i] = (int)k << 24 | Tint(glow.R, low, white, k) << 16 | Tint(glow.G, low, white, k) << 8 | Tint(glow.B, low, white, k);
            }
            set.Shadow[pose] = new PremulTextureBuffer(to, side, side).FindGaps(to, 0x04000000u);
        }

        private static int Tint(byte c, float low, float white, float alpha)
        {
            float v = c * low;
            return (int)((v + (255f - v) * white) * alpha / 255f);
        }

        // The middle of his body at (x, y). facing: 1 right, -1 left. unit: pixels per arena unit for his size. alpha: 256 = solid.
        public void Draw(LayeredCanvas canvas, PkFighter f, int pose, float x, float y, int facing, float unit, int alpha)
        {
            if (alpha < 4) return;
            Set set = For(f, unit);
            pose %= Count;
            if (set.Shadow[pose] == null) Make(f, set, pose);
            PremulTextureBuffer picture = set.Shadow[pose];
            float k = unit / set.Unit;
            using (Matrix m = new Matrix(facing * k, 0f, 0f, k, x, y)) canvas.DrawSprite(picture, m, -picture.Width * 0.5f, -picture.Height * 0.5f, Math.Min(256, alpha));
        }
    }
}
