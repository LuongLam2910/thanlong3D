using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace DesktopDragon3D
{
    // =========================================================================
    // THE FOUR SKILLS OF THE GOAT, for everything the other mascots have no use for: a trail of fire behind the running goat,
    // a lap with a chain around a chosen spot, horns that send shots back to whoever threw them, and a herd that charges.
    // First the rules, then the pictures.
    // =========================================================================

    internal struct TrailSpot
    {
        public float X, Y, Born;        // Born: the age of the skill at which it was laid

        public TrailSpot(float x, float y, float born) { X = x; Y = y; Born = born; }
    }

    internal sealed partial class PkArena
    {
        private const float SpotGap = 34f, SpotJoin = 150f;     // between two spots of the trail; further apart they are not one line
        private const float HerdGap = 1.9f;                     // from one goat of the herd to the next, in radii
        private const int MostThrows = 40;                      // so many shots one pair of horns sends back at most
        private static readonly Color HornGold = Color.FromArgb(255, 214, 104);

        // A shot was sent back: by whom, and the shot on its new way.
        public event Action<PkFighter, PkShot> SentBack;

        // ------------------------------------------------------------ trail

        private void LayTrail(PkFighter f, int slot, MascotSkill skill, float size)
        {
            EndTrail(f);
            PkShot s = AddShot(f, slot, skill, f.X, f.Y, float.MaxValue, size);
            s.Path = new List<TrailSpot>();
            s.TickIn = SkillBook.TrailTick;
            f.Trail = s;
        }

        // Nothing more is laid; what lies there burns out.
        private static void EndTrail(PkFighter f)
        {
            if (f.Trail == null) return;
            f.Cooldown[f.Trail.Slot] = Math.Max(f.Cooldown[f.Trail.Slot], f.Trail.Skill.Cooldown);
            f.Trail = null;
        }

        // A friend's computer tells all the time whether the trail is on, so a lost message does no harm.
        private void SeeTrail(PkFighter f, bool on)
        {
            if (!on)
            {
                if (f.Trail != null && f.Trail.Age > 0.5f) EndTrail(f);
                return;
            }
            if (f.Trail != null || !f.Alive || f.Outdated) return;
            int slot = SlotOf(f, SkillShape.Trail);
            if (slot >= 0 && f.Cooldown[slot] <= 0f) LayTrail(f, slot, f.Skill(slot), f.Size);
        }

        // Where it has a skill like that, if it may already use it; -1: nowhere.
        private static int SlotOf(PkFighter f, SkillShape shape)
        {
            for (int slot = 0; slot < SkillBook.Slots; slot++) if (f.Skill(slot).Shape == shape && f.Unlocked(slot)) return slot;
            return -1;
        }

        private void StepTrail(PkShot s, float dt)
        {
            PkFighter f = s.Owner;
            if (f.Trail == s && (!f.Alive || f.Resting || f.Skill(s.Slot).Shape != SkillShape.Trail)) EndTrail(f);
            if (f.Trail == s)
            {
                float x = f.X, y = f.Y + 30f * f.Size;
                s.X = x;
                s.Y = y;
                int last = s.Path.Count - 1;
                float gap = SpotGap * s.Size;
                if (last < 0 || (s.Path[last].X - x) * (s.Path[last].X - x) + (s.Path[last].Y - y) * (s.Path[last].Y - y) > gap * gap) s.Path.Add(new TrailSpot(x, y, s.Age));
                else s.Path[last] = new TrailSpot(s.Path[last].X, s.Path[last].Y, s.Age);       // stands there and keeps it burning
                if (!f.IsRemote)
                {
                    f.HasteBy = s.Skill.Haste;
                    f.HasteLeft = Math.Max(f.HasteLeft, 0.12f);
                    f.Mana -= s.Skill.CostAt(f.Star) * dt;
                    if (f.Mana <= 0f)
                    {
                        f.Mana = 0f;
                        EndTrail(f);
                        Say(f, "HẾT MANA, TẮT VỆT LỬA", Color.FromArgb(150, 208, 255), false);
                    }
                }
            }
            while (s.Path.Count > 0 && s.Path[0].Born + s.Skill.Hold < s.Age) s.Path.RemoveAt(0);
            if (s.Path.Count == 0) { s.Done = f.Trail != s; return; }

            s.TickIn -= dt;
            if (s.TickIn > 0f) return;
            s.TickIn += SkillBook.TrailTick;
            for (int i = 0; i < Fighters.Count; i++)
            {
                PkFighter o = Fighters[i];
                if (o == f || !o.Alive || !InTrail(s, o)) continue;
                Hurt(f, o, s.Skill.PowerPerHit, s.Skill.AgainstShield);
                if (SkillLanded != null) SkillLanded(s, o.X, o.Y);
            }
        }

        private static bool InTrail(PkShot s, PkFighter o)
        {
            float reach = s.Radius + o.Body * 0.75f;
            for (int i = 0; i < s.Path.Count; i++)
            {
                TrailSpot a = s.Path[i], b = i + 1 < s.Path.Count ? s.Path[i + 1] : a;
                if (Math.Abs(b.X - a.X) > SpotJoin || Math.Abs(b.Y - a.Y) > SpotJoin) b = a;    // was carried off in between
                if (Near(o, a.X, a.Y, b.X, b.Y, reach)) return true;
            }
            return false;
        }

        // ------------------------------------------------------------ lap with the chain

        // It runs by itself: straight to the circle around the spot, then once around. The same on every computer, as it only
        // depends on where it stood and on the spot.
        private void BeginLap(PkFighter f, int slot, MascotSkill skill, PointF from, PointF aim, float size)
        {
            float dx = aim.X - from.X, dy = aim.Y - from.Y, far = (float)Math.Sqrt(dx * dx + dy * dy), range = skill.RangeAt(size);
            if (far > range) aim = new PointF(from.X + dx / far * range, from.Y + dy / far * range);
            aim = Keep(aim.X, aim.Y);
            PkShot s = AddShot(f, slot, skill, aim.X, aim.Y, 0f, size);
            dx = from.X - aim.X;
            dy = from.Y - aim.Y;
            far = (float)Math.Sqrt(dx * dx + dy * dy);
            s.AimX = from.X;
            s.AimY = from.Y;
            s.Angle = far < 1f ? (f.Facing > 0f ? 0f : (float)Math.PI) : (float)Math.Atan2(dy, dx);
            s.Side = aim.X >= from.X ? 1 : -1;
            s.Lead = Math.Abs(far - s.Radius) / skill.Speed;
            s.Life = s.Lead + 2f * (float)Math.PI * s.Radius / skill.Speed;
            if (f.IsRemote) return;
            f.GoingHome = false;
            f.Lap = s;
            LeadLap(f, 1f / 60f);
        }

        // Stopped on its way: the chain falls apart and holds nobody.
        private static void BreakLap(PkFighter f)
        {
            if (f.Lap == null) return;
            f.Lap.Done = true;
            f.Lap = null;
            f.DashLeft = 0f;
        }

        // How far around it is: 0 where the chain begins .. 1 closed. Below 0 it is still on its way there.
        public static float LapDone(PkShot s, float age) { return (age - s.Lead) / Math.Max(0.01f, s.Life - s.Lead); }

        // Where the goat is at an age of the skill.
        public static PointF LapAt(PkShot s, float age)
        {
            float done = LapDone(s, age);
            if (done >= 0f) return LapPoint(s, Math.Min(1f, done));
            PointF at = LapPoint(s, 0f);
            float t = Math.Max(0f, age) / Math.Max(0.01f, s.Lead);
            return new PointF(s.AimX + (at.X - s.AimX) * t, s.AimY + (at.Y - s.AimY) * t);
        }

        public static PointF LapPoint(PkShot s, float done)
        {
            double a = s.Angle + s.Side * done * Math.PI * 2.0;
            return new PointF(s.X + (float)Math.Cos(a) * s.Radius, s.Y + (float)Math.Sin(a) * s.Radius);
        }

        // Before the mascot is moved: the speed that brings it to where it has to be after this frame.
        private void LeadLap(PkFighter f, float dt)
        {
            PkShot s = f.Lap;
            if (s == null) return;
            if (s.Done || !f.Alive || f.StunLeft > 0f || f.RootLeft > 0f || f.TossLeft > 0f) { BreakLap(f); return; }
            PointF to = LapAt(s, s.Age + dt);
            to = Keep(to.X, to.Y);
            float vx = (to.X - f.X) / Math.Max(0.001f, dt), vy = (to.Y - f.Y) / Math.Max(0.001f, dt), v = (float)Math.Sqrt(vx * vx + vy * vy), most = s.Skill.Speed * 2.2f;
            if (v > most) { vx *= most / v; vy *= most / v; }
            f.DashVX = vx;
            f.DashVY = vy;
            f.DashLeft = Math.Max(0f, s.Life - s.Age);
            if (Math.Abs(vx) > 300f) f.Facing = vx > 0f ? 1f : -1f;
            if (f.IsMe) _stayX = float.NaN;
        }

        private void StepLap(PkShot s)
        {
            PkFighter f = s.Owner;
            if (!f.Alive || f.StunLeft > 0f || f.RootLeft > 0f || !f.IsRemote && f.Lap != s) { s.Done = true; return; }
            if (s.Age < s.Life) return;
            if (f.Lap == s) BreakLap(f);
            s.Done = true;
            if (SkillLanded != null) SkillLanded(s, s.X, s.Y);
            Sweep(s, s.X, s.Y);
        }

        // ------------------------------------------------------------ horns that send shots back

        private static void RaiseHorns(PkFighter f, MascotSkill skill)
        {
            f.MirrorLeft = f.MirrorFull = skill.Hold;
            f.MirrorKnown = skill.Hold + 2.5f;
            f.MirrorThrows = 0;
        }

        // Only what flies can be sent back; the ground, a charging mascot and ordinary fire cannot. A torrent is turned back beat by beat.
        private static bool Flies(SkillShape shape)
        {
            return shape == SkillShape.Bolt || shape == SkillShape.Net || shape == SkillShape.Fork || shape == SkillShape.Lock;
        }

        private static bool TurnsBack(PkShot s, PkFighter f) { return f.MirrorLeft > 0f && f != s.Owner && Flies(s.Skill.Shape); }

        // The shot has met the horns. Where it flies from here is told by the computer of the one with the horns; the others only let it vanish.
        private void TurnBack(PkShot s, PkFighter f)
        {
            s.Done = s.Returned = true;
            // Two pairs of horns do not play ball forever.
            if (f.IsRemote || s.Bounced >= 3 || ++f.MirrorThrows > MostThrows) return;
            PkFighter to = s.Owner;
            PointF aim = new PointF(to.X, to.Y);
            SendBack(f, to, s.Origin, s.Slot, s.Skill, s.X, s.Y, aim, s.Size, s.Bounced + 1);
            if (!f.IsMe) return;
            _room.SendArenaPacket(string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}|{4:F0}|{5:F0}|{6:F0}|{7:F0}|{8}|{9:F2}|{10}|{11}",
                OnDesktop ? "SKR" : "PKR", _state.PlayerUid, Guid.NewGuid().ToString("N").Substring(0, 8), s.Slot, s.X, s.Y, aim.X, aim.Y, to.Uid, s.Size, s.Origin.Uid, s.Half ? 1 : 0));
        }

        // As strong as it was: the damage still goes by the health of the one who first threw it.
        private void SendBack(PkFighter f, PkFighter to, PkFighter origin, int slot, MascotSkill skill, float x, float y, PointF aim, float size, int bounced)
        {
            float dx = aim.X - x, dy = aim.Y - y, far = (float)Math.Sqrt(dx * dx + dy * dy);
            if (far < 1f) { dx = f.Facing; dy = 0f; far = 1f; }
            PkShot s;
            if (skill.Shape == SkillShape.Lock)
            {
                s = AddShot(f, slot, skill, x, y, skill.Delay + 8f, size);
                s.Age = skill.Delay;
                s.Flying = true;
                s.Target = to;
                s.AimX = aim.X;
                s.AimY = aim.Y;
                s.Angle = (float)Math.Atan2(dy, dx);
            }
            else
            {
                float speed = skill.Shape == SkillShape.Fork ? skill.ForkSpeed : skill.Speed;
                float way = skill.Shape == SkillShape.Net ? Math.Max(90f, far) : far + 180f;
                s = AddShot(f, slot, skill, x, y, way / speed, size);
                s.VX = dx / far * speed;
                s.VY = dy / far * speed;
                s.Half = skill.Shape == SkillShape.Fork;    // does not split any more
                s.Age = 0.001f;
            }
            s.Origin = origin;
            s.Bounced = bounced;
            Say(f, "PHẢN CHIÊU!", HornGold, true);
            if (SentBack != null) SentBack(f, s);
        }

        // A friend's goat has sent a shot back, perhaps one of the player's own.
        private void ReadBack(PkFighter f, string[] p)
        {
            float[] v, told;
            if (p.Length < 11 || !Numbers(p, 3, 5, out v) || !Numbers(p, 9, 1, out told)) return;
            int slot = (int)v[0];
            if (slot < 0 || slot >= SkillBook.Slots || !f.Alive) return;
            PkFighter to = Fighters.Find(delegate(PkFighter o) { return o.Uid == p[8]; }), origin = Fighters.Find(delegate(PkFighter o) { return o.Uid == p[10]; });
            if (to == null || origin == null || to == f || origin == f) return;
            // Only what has really been thrown can come back, only while the horns are up, and not more often than balls can fly.
            MascotSkill skill = origin.Skill(slot);
            if (!Flies(skill.Shape) || !origin.Unlocked(slot) || origin.Cooldown[slot] <= 0f) return;
            if (f.MirrorKnown <= 0f)
            {
                // The message about the horns themselves got lost.
                int horns = SlotOf(f, SkillShape.Mirror);
                if (horns < 0 || f.Cooldown[horns] > 0.5f) return;
                f.Cooldown[horns] = f.Skill(horns).Cooldown;
                RaiseHorns(f, f.Skill(horns));
            }
            if (++f.MirrorThrows > MostThrows) return;

            // Here the same shot may be a little further on its way, a ray may even have split already.
            bool whole = skill.Shape == SkillShape.Fork && (p.Length < 12 || p[11] != "1");
            PkShot same = null;
            float least = 450f * 450f;
            foreach (PkShot s in Shots)
            {
                if (s.Done || s.Origin != origin || s.Slot != slot || s.Owner == f || s.Skill.Shape == SkillShape.Lock && !s.Flying) continue;
                float dx = s.X - v[1], dy = s.Y - v[2], off = dx * dx + dy * dy;
                if (whole) { s.Done = s.Returned = true; continue; }
                if (off >= least) continue;
                least = off;
                same = s;
            }
            if (same != null) same.Done = same.Returned = true;
            SendBack(f, to, origin, slot, skill, v[1], v[2], new PointF(v[3], v[4]), Math.Max(LeastSize, Math.Min(MostSize, told[0])), same != null ? same.Bounced + 1 : 1);
        }

        // One beat of a torrent that pours onto the horns goes back into the one it comes from.
        private void Rebound(PkShot s, PkFighter f)
        {
            s.TurnedBy = f;
            s.TurnedTill = s.Age + Tick * 1.7f;
            Hurt(f, s.Owner, s.Skill.PowerPerHit, s.Skill.AgainstShield, s.Origin.MaxHp);
            if (SkillLanded != null) SkillLanded(s, s.Owner.X, s.Owner.Y);
        }

        // ------------------------------------------------------------ herd

        private void CallHerd(PkFighter f, int slot, MascotSkill skill, PointF from, float dx, float dy, float size)
        {
            PkShot s = AddShot(f, slot, skill, from.X, from.Y, (skill.Volleys - 1) * skill.VolleyGap + (skill.RangeAt(size) + HerdDeep * size) / skill.Speed + 0.02f, size);
            s.Angle = (float)Math.Atan2(dy, dx);
            s.Waves = new Dictionary<PkFighter, int>();
        }

        private const float HerdDeep = 175f;        // so far the last goat of a wave runs behind the first

        // From the middle of the herd to its edge.
        public static float HerdWide(MascotSkill skill, float size) { return ((skill.Count - 1) * 0.5f * HerdGap + 1f) * skill.RadiusAt(size); }

        // A number between 0 and 1 for one goat of the herd, the same on every computer.
        internal static float Own(int wave, int goat, int what)
        {
            double v = (wave * 7 + goat * 3 + what * 5 + 1) * 0.6180339887;
            return (float)(v - Math.Floor(v));
        }

        // Where one goat of the herd is at an age of the skill. False: not there yet, or already gone. run: 0 has just set out .. 1 at the end.
        public static bool HerdAt(PkShot s, int wave, int goat, float age, out PointF at, out float run)
        {
            // Like geese: the one in the middle leads, every other one keeps a length behind its neighbours.
            float middle = goat - (s.Skill.Count - 1) * 0.5f;
            float behind = ((goat & 1) * 92f + Math.Abs(middle) * 20f + Own(wave, goat, 0) * 28f) * s.Size;
            float gone = (age - wave * s.Skill.VolleyGap) * s.Skill.Speed - behind;
            run = gone / Math.Max(1f, s.Range);
            float aside = (middle * HerdGap + (Own(wave, goat, 1) - 0.5f) * 0.5f + ((wave & 1) - 0.5f) * 0.6f) * s.Radius;
            // They come out of the goat itself and spread as they run.
            aside *= Math.Min(1f, 0.25f + Math.Max(0f, gone) / 260f);
            float cos = (float)Math.Cos(s.Angle), sin = (float)Math.Sin(s.Angle);
            at = new PointF(s.X + cos * gone - sin * aside, s.Y + sin * gone + cos * aside);
            return run >= 0f && run <= 1f;
        }

        private void StepHerd(PkShot s, float dt)
        {
            if (s.Age >= s.Life) { s.Done = true; return; }
            while (s.Sent < s.Skill.Volleys && s.Age >= s.Sent * s.Skill.VolleyGap)
            {
                s.Sent++;
                if (Released != null) Released(s);
            }
            for (int i = 0; i < Fighters.Count; i++)
            {
                PkFighter f = Fighters[i];
                if (f == s.Owner || !f.Alive) continue;
                int had;
                s.Waves.TryGetValue(f, out had);
                for (int wave = 0; wave < s.Sent; wave++)
                {
                    if ((had >> wave & 1) != 0) continue;       // every wave butts the same one only once
                    for (int goat = 0; goat < s.Skill.Count; goat++)
                    {
                        PointF was, at;
                        float run;
                        if (!HerdAt(s, wave, goat, s.Age, out at, out run)) continue;
                        if (!HerdAt(s, wave, goat, s.Age - dt, out was, out run)) was = at;
                        if (!Near(f, was.X, was.Y, at.X, at.Y, s.Radius + f.Body * 0.8f)) continue;
                        had |= 1 << wave;
                        s.Waves[f] = had;
                        Strike(s, f);
                        if (SkillLanded != null) SkillLanded(s, (at.X + f.X) * 0.5f, (at.Y + f.Y) * 0.5f);
                        break;
                    }
                }
            }
        }
    }

    // =========================================================================
    // PICTURES OF THE FOUR SKILLS
    // =========================================================================
    internal sealed partial class PkScene
    {
        private const float HerdSize = 0.60f;       // a goat of the herd compared to the one that has called it
        private readonly GoatHerd _herd;
        private readonly List<PointF> _sparking = new List<PointF>();
        private readonly HornArt _horns = new HornArt();
        private readonly Dictionary<PkFighter, float> _struck = new Dictionary<PkFighter, float>();       // when the horns last sent something back
        private readonly Dictionary<PkFighter, float> _chained = new Dictionary<PkFighter, float>();      // when a chain was last pulled tight around somebody

        // Where the goat's skills begin.
        private void OnGoatCast(PkFighter f, MascotSkill skill, int kind, Color glow)
        {
            float x = ToX(f.X), y = ToY(f.Y), z = f.Size;
            if (skill.Shape == SkillShape.Trail) Boom(f.X, f.Y + 40f * z, 24f * z, 0.34f, kind, glow, 14);
            else if (skill.Shape == SkillShape.Lap) _fx.Shockwave(x, y, glow, 0.30f, 26f * z);
            else if (skill.Shape == SkillShape.Mirror)
            {
                _fx.Shockwave(x, y, glow, 0.40f, 44f * z);
                _fx.Sparks(x, y, glow, 22, 520f);
            }
            else if (skill.Shape == SkillShape.Herd) _fx.Shockwave(x, y, glow, 0.55f, 60f * z);
        }

        private void OnSentBack(PkFighter f, PkShot s)
        {
            float x = ToX(s.X), y = ToY(s.Y);
            Color gold = SkillBook.GlowOf(f.Skill(2), 0);
            if (_struck.Count > 40) _struck.Clear();       // whoever has left long ago
            _struck[f] = _time;
            _fx.Shockwave(x, y, gold, 0.24f, 20f * f.Size);
            _fx.Sparks(x, y, gold, 9, 820f);
        }

        // One more wave of the herd sets out.
        private void OnWave(PkShot s)
        {
            float x = ToX(s.X), y = ToY(s.Y);
            // Not too much of it: the goat itself stays in sight while the others leap out of it.
            _fx.Sparks(x, y, GlowOf(s), 16, 760f);
            _fx.Shockwave(x, y, GlowOf(s), 0.35f, 40f * s.Size);
        }

        private void OnGoatLanded(PkShot s, float px, float py, float x, float y)
        {
            int kind = KindOf(s);
            Color glow = GlowOf(s);
            float z = s.Size;
            if (s.Skill.Shape == SkillShape.Trail) Boom(x, y + 20f * z, 17f * z, 0.30f, kind, glow, 5);
            else if (s.Skill.Shape == SkillShape.Herd)
            {
                Boom(x, y, 34f * z, 0.40f, kind, glow, 14);
            }
            else
            {
                _marks.Add(new Mark { X = x, Y = y, Radius = s.Radius, Life = 0.36f, Full = 0.36f, Kind = kind, Glow = glow, Shape = MarkShape.Chain, Turn = s.Angle });
                if (_chained.Count > 40) _chained.Clear();
                foreach (PkFighter f in Arena.Fighters)
                {
                    float dx = f.X - s.X, dy = f.Y - s.Y, far = s.Radius + 40f * f.Size;
                    if (f != s.Owner && f.Alive && !InRoots(f) && dx * dx + dy * dy < far * far) _chained[f] = _time;
                }
                _fx.Shockwave(px, py, glow, 0.35f, s.Radius * 0.4f);
                _fx.Sparks(px, py, glow, 20, 640f);
            }
        }

        // A friend's goat is seen a little later than its message comes in; the chain waits for it.
        private static float LapAge(PkShot s) { return s.Owner.IsRemote ? s.Age - 0.09f : s.Age; }

        private bool GroundFire
        {
            get
            {
                foreach (PkShot s in Arena.Shots) if (s.Skill.Shape == SkillShape.Trail || s.Skill.Shape == SkillShape.Lap) return true;
                foreach (Mark m in _marks) if (m.Shape == MarkShape.Chain) return true;
                return false;
            }
        }

        // How far a closed chain has been pulled tight, and how far it has turned meanwhile.
        private static float Pulled(Mark m, out float turn)
        {
            float t = Math.Min(1f, m.Age / 0.26f);
            turn = m.Turn + t * 1.4f;
            return m.Radius * (1f - 0.62f * t * t * (3f - 2f * t)) * (1f + 0.05f * (float)Math.Sin(m.Age * 46f) * Math.Max(0f, 1f - m.Age / 0.5f));
        }

        // The fire on it goes out while it is pulled.
        private void ClosedFire()
        {
            foreach (Mark m in _marks)
            {
                if (m.Shape != MarkShape.Chain) continue;
                float turn, r = Pulled(m, out turn), power = 0.9f * Math.Max(0f, 1f - m.Age / 0.28f);
                for (int i = 0; i < 15; i++)
                {
                    double a = turn + i * Math.PI * 2.0 / 15.0;
                    _low.TrailFire(SeenX(m.X + (float)Math.Cos(a) * r), SeenY(m.Y + (float)Math.Sin(a) * r), 24f * m.Radius / 150f * K, power, m.Kind, m.Glow, i * 3, (i & 1) == 0);
                }
            }
        }

        // On the ground, under the mascots.
        private void GoatGround(PkShot s)
        {
            if (s.Skill.Shape == SkillShape.Trail)
            {
                for (int i = 0; i < s.Path.Count; i++)
                {
                    TrailSpot at = s.Path[i];
                    // It flares up behind the hooves, burns, and shrinks away.
                    float old = s.Age - at.Born, fade = Math.Min(1f, 0.25f + old * 4.5f) * Math.Min(1f, (s.Skill.Hold - old) / 0.7f);
                    _low.TrailFire(SeenX(at.X), SeenY(at.Y), s.Radius * K, fade, KindOf(s), GlowOf(s), i + (int)(at.X + at.Y), (i & 1) == 0);
                }
                return;
            }
            if (s.Skill.Shape != SkillShape.Lap) return;
            float age = LapAge(s), done = PkArena.LapDone(s, age), burning = Math.Min(1f, s.Age / 0.10f) * Math.Min(1f, (s.Life - s.Age) / 0.10f);
            if (burning > 0f)
            {
                // Fire streams from the goat as it races around.
                PointF here = PkArena.LapAt(s, age), next = PkArena.LapAt(s, age + 0.02f), before = PkArena.LapAt(s, age - 0.02f);
                _low.RunningFire(SeenX(here.X), SeenY(here.Y), (float)Math.Atan2((next.Y - before.Y) * Ky, (next.X - before.X) * Kx), 52f * s.Size * K, 0.5f, burning, KindOf(s), GlowOf(s), 3);
            }
            _low.Ring(SeenX(s.X), SeenY(s.Y), s.Radius * 2.38f * K, GlowOf(s), 0.35f + 0.35f * Math.Max(0f, done));
            if (done <= 0f) return;
            int fires = 1 + (int)(Math.Min(1f, done) * 15f);
            for (int i = 0; i < fires; i++)
            {
                PointF at = PkArena.LapPoint(s, Math.Min(done, i / 15f));
                _low.TrailFire(SeenX(at.X), SeenY(at.Y), 24f * s.Size * K, 0.9f, KindOf(s), GlowOf(s), i * 3, (i & 1) == 0);
            }
        }

        // The chain is painted, not lit; before everything else on the ground.
        private void DrawChains(Graphics g)
        {
            bool any = false;
            foreach (PkShot s in Arena.Shots)
            {
                if (s.Skill.Shape != SkillShape.Lap) continue;
                float done = Math.Min(1f, PkArena.LapDone(s, LapAge(s)));
                if (done <= 0f) continue;
                PointF[] path = new PointF[2 + (int)(done * 40f)];
                for (int i = 0; i < path.Length; i++)
                {
                    float part = done * i / (path.Length - 1f), old = (done - part) * (s.Life - s.Lead);
                    PointF at = PkArena.LapPoint(s, part);
                    // Freshly dropped it still sways.
                    float sway = 9f * (float)Math.Sin(part * 40f + old * 26f) * Math.Max(0f, 1f - old / 0.28f) * s.Size;
                    double a = s.Angle + s.Side * part * Math.PI * 2.0;
                    path[i] = new PointF(SeenX(at.X + (float)Math.Cos(a) * sway), SeenY(at.Y + (float)Math.Sin(a) * sway));
                }
                GoatHerd.Chain(g, path, 19f * s.Size * K, GlowOf(s), 1f);
                any = true;
            }
            foreach (Mark m in _marks)
            {
                if (m.Shape != MarkShape.Chain) continue;
                // Closed, it is pulled tight with a jerk.
                float turn, r = Pulled(m, out turn);
                PointF[] path = new PointF[37];
                for (int i = 0; i < path.Length; i++)
                {
                    double a = turn + i * Math.PI * 2.0 / 36.0;
                    path[i] = new PointF(SeenX(m.X + (float)Math.Cos(a) * r), SeenY(m.Y + (float)Math.Sin(a) * r));
                }
                GoatHerd.Chain(g, path, 19f * m.Radius / 150f * K, m.Glow, Math.Min(1f, m.Life / 0.12f));
                any = true;
            }
            if (any) g.Flush(FlushIntention.Sync);
        }

        private struct Runner
        {
            public float X, Y, Size, Step;
        }

        // The herd, those further back first.
        private void DrawHerd(LayeredCanvas canvas)
        {
            foreach (PkShot s in Arena.Shots)
            {
                if (s.Skill.Shape != SkillShape.Herd) continue;
                List<Runner> all = new List<Runner>();
                for (int wave = 0; wave < s.Sent; wave++)
                    for (int goat = 0; goat < s.Skill.Count; goat++)
                    {
                        PointF at;
                        float run;
                        if (!PkArena.HerdAt(s, wave, goat, s.Age, out at, out run)) continue;
                        // It grows out of the fire and is swallowed by it again.
                        float grown = Math.Min(1f, 0.30f + run / 0.09f) * Math.Min(1f, 0.25f + (1f - run) / 0.08f), own = PkArena.Own(wave, goat, 2);
                        all.Add(new Runner { X = SeenX(at.X), Y = SeenY(at.Y), Size = SizeOfHerd(s) * grown * (0.92f + 0.16f * own), Step = s.Age * 3f + own });
                    }
                all.Sort(delegate(Runner a, Runner b) { return a.Y.CompareTo(b.Y); });
                float angle = Turned(s.Angle);
                foreach (Runner r in all) _herd.Draw(canvas, s.Owner, r.Size, angle, r.X, r.Y, r.Step);
            }
        }

        private float SizeOfHerd(PkShot s) { return K * s.Size * HerdSize; }

        // Over the mascots.
        private void GoatFire(PkShot s)
        {
            if (s.Skill.Shape == SkillShape.Beam && s.TurnedBy != null && s.Age < s.TurnedTill)
            {
                float x = SeenX(s.TurnedBy.X), y = SeenY(s.TurnedBy.Y), dx = SeenX(s.Owner.X) - x, dy = SeenY(s.Owner.Y) - y, far = (float)Math.Sqrt(dx * dx + dy * dy);
                if (far > 30f * K) _fx.Torrent(x, y, (float)Math.Atan2(dy, dx), 1f, 1f, far, s.Radius * 0.75f * K, KindOf(s), SkillBook.GlowOf(s.TurnedBy.Skill(2), 0));
                return;
            }
            if (s.Skill.Shape != SkillShape.Herd) return;
            float angle = Turned(s.Angle);
            for (int wave = 0; wave < s.Sent; wave++)
                for (int goat = 0; goat < s.Skill.Count; goat++)
                {
                    PointF at;
                    float run;
                    if (!PkArena.HerdAt(s, wave, goat, s.Age, out at, out run)) continue;
                    // The flames get longer as it runs off, so they do not cover the goat it came from.
                    _fx.RunningFire(SeenX(at.X), SeenY(at.Y), angle, s.Radius * K, run, Math.Min(1f, 0.10f + run / 0.18f), KindOf(s), GlowOf(s), wave * 5 + goat);
                }
        }

        // Tied by the goat's chain, not by a net.
        private bool InChain(PkFighter f)
        {
            float since;
            return f.RootLeft > 0f && f.Alive && _chained.TryGetValue(f, out since) && _time - since < 4f;
        }

        // Two loops of the chain around somebody it has caught. behind: the half of them that lies behind the body.
        private void Binds(PkFighter f, Graphics g, bool behind)
        {
            float age = _time - _chained[f], s = K * f.Size * f.Drawn, x = SeenX(f.X), y = SeenY(f.Y) + 8f * s;
            float shut = Math.Max(0f, Math.Min(1f, (age - 0.14f) / 0.16f)), power = shut * Math.Min(1f, f.RootLeft * 5f);
            if (power <= 0.02f) return;
            // Whoever is tied tugs at it now and then.
            float tug = (float)Math.Sin(age * 41f) * Math.Max(0f, (float)Math.Sin(age * 5.2f)) * 3.2f * s;
            for (int loop = 0; loop < 2; loop++)
            {
                double tilt = loop == 0 ? 0.40 : -0.40, cos = Math.Cos(tilt), sin = Math.Sin(tilt);
                float w = (84f + 34f * (1f - shut)) * s + tug, h = 27f * s;
                PointF[] path = new PointF[17];
                for (int i = 0; i < path.Length; i++)
                {
                    double a = (behind ? Math.PI : 0.0) + i * Math.PI / 16.0, px = Math.Cos(a) * w, py = Math.Sin(a) * h;
                    path[i] = new PointF(x + tug * 0.6f + (float)(px * cos - py * sin), y + (float)(px * sin + py * cos));
                }
                GoatHerd.Chain(g, path, 13.5f * s, Color.FromArgb(255, 96, 40), power);
            }
        }

        // What the goat's skills put behind the body of one mascot.
        private void GoatBehind(PkFighter f, Graphics g, LayeredCanvas canvas)
        {
            if (InChain(f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Binds(f, g, true);
                g.Flush(FlushIntention.Sync);
            }
            if (f.MirrorLeft <= 0f || !f.Alive) return;
            float s = K * f.Size * f.Drawn, x = SeenX(f.X), y = SeenY(f.Y), age = f.MirrorFull - f.MirrorLeft;
            // They shoot out a little too far, jerk whenever something strikes them, and draw back into the crown at the end.
            float grown = Math.Min(1f, Math.Min(age / 0.17f, f.MirrorLeft / 0.17f)), swing = 1f + 0.10f * (float)Math.Sin(Math.Min(1f, age / 0.30f) * Math.PI) + 0.10f * Struck(f);
            _horns.Draw(canvas, x, y - 10f * s, HornSize * s * swing, grown);
        }

        // And in front of it.
        private void GoatFront(PkFighter f, Graphics g, LayeredCanvas canvas)
        {
            if (!InChain(f)) return;
            canvas.Finish(g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Binds(f, g, false);
            g.Flush(FlushIntention.Sync);
        }

        private const float HornSize = 106f;

        // 1: something has just been sent back .. 0.
        private float Struck(PkFighter f)
        {
            float since;
            return _struck.TryGetValue(f, out since) ? Math.Max(0f, 1f - (_time - since) / 0.22f) : 0f;
        }

        private void Horns(PkFighter f, float x, float y, float s, bool behind)
        {
            if (f.MirrorLeft <= 0f) return;
            float power = Math.Min(1f, (f.MirrorFull - f.MirrorLeft) / 0.12f) * Math.Min(1f, f.MirrorLeft / 0.15f);
            (behind ? _low : _fx).HornLight(x, y, HornSize * s, power, Struck(f), SkillBook.GlowOf(f.Skill(2), 0), behind);
        }

        private void StepGoat(float dt)
        {
            // The pictures of the running goat are made one by one, long before they are needed.
            foreach (PkFighter f in Arena.Fighters)
            {
                if (f.Kind != MascotKind.Goat) continue;
                if (f.Unlocked(2) && _horns.Prepare(HornSize * K * f.Size * f.Drawn)) break;
                if (f.Unlocked(3) && _herd.Prepare(f, K * f.Size * HerdSize)) break;
            }

            // Embers spring up from whatever burns or gallops.
            foreach (PkShot s in Arena.Shots)
            {
                _sparking.Clear();
                float often = 0f, vx = 0f, vy = -60f * K, low = 0f;
                if (s.Skill.Shape == SkillShape.Trail)
                {
                    often = 1.6f;
                    foreach (TrailSpot at in s.Path) _sparking.Add(new PointF(at.X, at.Y));
                }
                else if (s.Skill.Shape == SkillShape.Lap)
                {
                    often = 70f;
                    _sparking.Add(PkArena.LapAt(s, LapAge(s)));
                }
                else if (s.Skill.Shape == SkillShape.Herd)
                {
                    often = 13f;
                    low = 44f * s.Size;
                    vx = -(float)Math.Cos(s.Angle) * 150f * K;
                    vy = -(float)Math.Sin(s.Angle) * 150f * K - 40f * K;
                    for (int wave = 0; wave < s.Sent; wave++)
                        for (int goat = 0; goat < s.Skill.Count; goat++)
                        {
                            PointF at;
                            float run;
                            if (PkArena.HerdAt(s, wave, goat, s.Age, out at, out run)) _sparking.Add(at);
                        }
                }
                foreach (PointF at in _sparking)
                    if (_rng.NextDouble() < often * dt) _fx.Ember(ToX(at.X), ToY(at.Y + low), GlowOf(s), vx, vy, s.Radius * 0.8f * K);
            }
        }

        // reach, girth: how far and how wide, in arena units; the picture has been moved to where the skill starts.
        private void GoatRange(Graphics g, MascotSkill skill, float size, float dx, float dy, float far, float reach, float girth, float deg, Brush fill, Pen rim, Pen faint)
        {
            if (skill.Shape == SkillShape.Lap)
            {
                float at = Math.Min(reach, far), x = dx / far * at, y = dy / far * at;
                g.DrawEllipse(faint, -reach, -reach, reach * 2f, reach * 2f);
                g.FillEllipse(fill, x - girth, y - girth, girth * 2f, girth * 2f);
                using (Pen links = new Pen(rim.Color, rim.Width * 2.2f) { DashStyle = DashStyle.Dash }) g.DrawEllipse(links, x - girth, y - girth, girth * 2f, girth * 2f);
                return;
            }
            float wide = PkArena.HerdWide(skill, size);
            g.RotateTransform(deg);
            g.FillRectangle(fill, 0f, -wide, reach, wide * 2f);
            g.DrawRectangle(rim, 0f, -wide, reach, wide * 2f);
            for (int i = 1; i <= 3; i++)
            {
                float x = reach * i / 3f - 20f;
                g.DrawLines(rim, new PointF[] { new PointF(x - wide * 0.3f, -wide * 0.5f), new PointF(x, 0f), new PointF(x - wide * 0.3f, wide * 0.5f) });
            }
        }
    }

    internal sealed partial class PkEffects
    {
        // One bright speck that flies up and goes out.
        public void Ember(float x, float y, Color glow, float vx, float vy, float around)
        {
            if (Particles.Count >= 380) return;
            Particle3D p = new Particle3D();
            p.X = x + ((float)_rng.NextDouble() - 0.5f) * around;
            p.Y = y + ((float)_rng.NextDouble() - 0.5f) * around * 0.6f;
            p.VX = vx + ((float)_rng.NextDouble() - 0.5f) * 70f * K;
            p.VY = vy * (0.5f + (float)_rng.NextDouble()) - 20f * K;
            p.IsBreath = p.IsEmberSpark = true;
            p.Size = (2.2f + 2.6f * (float)_rng.NextDouble()) * K;
            p.Life = p.MaxLife = 0.35f + 0.45f * (float)_rng.NextDouble();
            p.MainColor = glow;
            p.SubColor = Hot(glow, 0.7f);
            Particles.Add(p);
        }

        // One spot of burning ground. power: how high it burns. lit: with a light of its own; every second one is enough.
        public void TrailFire(float x, float y, float r, float power, int kind, Color glow, int seed, bool lit)
        {
            if (power <= 0.04f) return;
            if (lit) _lights.Add(LightBatch.Disc, x, y + r * 0.25f, r * 4.0f, r * 2.2f, 0f, glow, 0.42f * power);
            for (int i = 0; i < 2; i++)
            {
                float tall = r * (i == 0 ? 2.0f : 1.35f) * (0.25f + 0.75f * power) * (1f + 0.15f * Wave(9.0 + i * 4.0, seed * 1.7 + i * 2.0));
                float side = r * ((i == 0 ? -0.14f : 0.34f) * ((seed & 1) == 0 ? 1f : -1f) + 0.10f * Wave(5.0, seed));
                AddFlame(kind, (int)(_animTime * 20.0) + seed * 3 + i * 7, x + side, y + r * 0.42f - tall * 0.42f, tall * 1.2f, tall * 0.66f, -1.57f + 0.13f * Wave(7.0, seed * 2.1 + i), 238, _w, _h);
            }
        }

        // The fire around one goat that races along: it streams back from its hips and its hooves. run: 0 sets out .. 1 is gone.
        // grown: how long the flames are already.
        public void RunningFire(float x, float y, float angle, float r, float run, float grown, int kind, Color glow, int seed)
        {
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle), back = angle + (float)Math.PI;
            float veil = Math.Max(0f, (run - 0.90f) / 0.10f);        // it goes up in fire
            _lights.Add(LightBatch.Disc, x - cos * r, y - sin * r, r * 6.4f, r * 4.4f, angle, glow, 0.42f * grown + 0.30f * veil);
            for (int i = 0; i < 3; i++)
            {
                // From the hips, from the back, from the hooves.
                float len = r * (i == 0 ? 4.8f : i == 1 ? 3.4f : 3.0f) * (0.25f + 0.75f * grown) * (1f + 0.12f * Wave(16.0, seed + i * 2.0)), low = i == 0 ? 0.20f : i == 1 ? -0.45f : 1.25f, off = len * 0.5f + r * (i == 0 ? -0.35f : i == 1 ? 0.1f : -0.2f);
                AddFlame(kind, (int)(_animTime * 26.0) + seed * 3 + i * 5, x - cos * off, y - sin * off + low * r, len, len * (i == 0 ? 0.42f : 0.36f), back + 0.08f * Wave(13.0, seed + i), (int)(240f * Math.Min(1f, grown * 2f)), _w, _h);
            }
            if (veil <= 0.02f) return;
            for (int i = 0; i < 2; i++) AddFlame(kind, (int)(_animTime * 24.0) + seed * 7 + i * 6, x - cos * r * 0.8f * i, y - sin * r * 0.8f * i, r * (3.0f + 1.6f * veil), r * (2.2f + 1.0f * veil), back + (i - 0.5f) * 0.7f, (int)(240f * Math.Min(1f, veil * 1.3f)), _w, _h);
        }

        // The light around the horns that send everything back. struck: 1 something has just hit them .. 0.
        public void HornLight(float x, float y, float size, float power, float struck, Color glow, bool behind)
        {
            if (power <= 0.02f) return;
            if (behind)
            {
                _lights.Add(LightBatch.Disc, x, y, size * 3.3f, size * 3.0f, 0f, Deep(glow), (0.34f + 0.4f * struck) * power);
                _lights.Add(LightBatch.Rays, x, y, size * 3.4f, size * 3.4f, (float)_animTime * 1.2f, Deep(glow), (0.30f + 0.5f * struck) * power);
                return;
            }
            // A thin ring that nothing gets through.
            _lights.Add(LightBatch.Ring, x, y, size * 2.95f, size * 2.95f, 0f, Hot(glow, 0.15f * struck), (0.36f + 0.08f * Wave(19.0, 0.0) + 0.5f * struck) * power);
            for (int i = 0; i < 3; i++)
            {
                double a = _animTime * 4.2 + i * Math.PI * 2.0 / 3.0;
                _lights.Add(LightBatch.Star, x + (float)Math.Cos(a) * size * 1.24f, y + (float)Math.Sin(a) * size * 1.24f, size * 0.42f, size * 0.42f, (float)a, Hot(glow, 0.5f), 0.9f * power);
            }
            // A gleam runs down both horns.
            float t = Part(_animTime * 1.35), seen = Math.Min(1f, t * 6f) * Math.Min(1f, (1f - t) * 3f) * power;
            PointF at = HornArt.Middle(t * 0.8f);
            for (int side = -1; side <= 1; side += 2)
            {
                float gx = x + side * at.X * size, gy = y + (at.Y - 0.09f) * size;
                _lights.Add(LightBatch.Disc, gx, gy, size * 0.62f, size * 0.62f, 0f, glow, 0.55f * seen);
                _lights.Add(LightBatch.Star, gx, gy, size * 0.75f, size * 0.75f, t * 3f * side, Hot(glow, 0.7f), seen);
            }
        }

        // Fire that licks at a pulled chain.
        public void ChainFire(float x, float y, float size, float power, int kind, Color glow)
        {
            _lights.Add(LightBatch.Disc, x, y, size * 2.9f, size * 2.0f, 0f, glow, 0.34f * power);
            for (int i = 0; i < 6; i++)
            {
                double a = 0.30 + i * 0.508;
                float tall = size * (0.46f + 0.10f * Wave(11.0, i * 1.9));
                AddFlame(kind, (int)(_animTime * 22.0) + i * 4, x + (float)Math.Cos(a) * size * 1.0f, y + (float)Math.Sin(a) * size * 0.42f - tall * 0.30f, tall * 1.2f, tall * 0.62f, -1.57f + 0.15f * Wave(7.0, i), (int)(225f * power), _w, _h);
            }
        }

        // The parts of the four buttons that shine.
        private void GoatIcon(SkillShape shape, float s, int kind, Color glow)
        {
            float mid = s * 0.5f;
            if (shape == SkillShape.Trail)
                for (int i = 0; i < 7; i++)
                {
                    float t = i / 6f;
                    TrailFire(s * (0.12f + 0.62f * t), s * (0.82f - 0.06f * t + 0.05f * (float)Math.Sin(t * 5.0)), s * (0.10f + 0.03f * t), 0.45f + 0.55f * t, kind, glow, i, true);
                }
            else if (shape == SkillShape.Lap)
            {
                Ring(mid, mid, s * 0.86f, glow, 0.5f);
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4.0;
                    TrailFire(mid + (float)Math.Cos(a) * s * 0.34f, mid + (float)Math.Sin(a) * s * 0.34f, s * 0.055f, 0.8f, kind, glow, i, false);
                }
            }
            else if (shape == SkillShape.Mirror) _lights.Add(LightBatch.Ring, mid, mid, s * 0.94f, s * 0.94f, 0f, glow, 0.5f);
            else for (int i = 0; i < 3; i++) RunningFire(s * (0.32f + 0.17f * i), s * (0.34f + 0.17f * i), 0f, s * 0.12f, 0.5f, 1f, kind, glow, i);
        }

        // The parts of them that are painted.
        private static void PaintGoatIcon(Graphics g, DragonAssetBundle assets, SkillShape shape, int fur, float s, Color glow)
        {
            if (shape != SkillShape.Trail && shape != SkillShape.Mirror && shape != SkillShape.Herd && shape != SkillShape.Lap) return;     // somebody else's skill
            Bitmap goat = assets.GetGoatPortrait(GoatCatalog.MaxStar, fur);
            GraphicsState saved = g.Save();
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (shape == SkillShape.Trail) Portrait(g, goat, s * 0.66f, s * 0.42f, s * 0.58f);
            else if (shape == SkillShape.Mirror)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    GraphicsState still = g.Save();
                    g.TranslateTransform(s * 0.5f, s * 0.50f);
                    g.ScaleTransform(side, 1f);
                    HornArt.Paint(g, s * 0.335f, 1f);
                    g.Restore(still);
                }
                Portrait(g, goat, s * 0.50f, s * 0.55f, s * 0.60f);
            }
            else if (shape == SkillShape.Herd) for (int i = 0; i < 3; i++) Portrait(g, goat, s * (0.38f + 0.17f * i), s * (0.34f + 0.17f * i), s * 0.46f);
            else if (shape == SkillShape.Lap)
            {
                PointF[] path = new PointF[33];
                for (int i = 0; i < path.Length; i++)
                {
                    double a = i * Math.PI / 16.0;
                    path[i] = new PointF(s * 0.5f + (float)Math.Cos(a) * s * 0.34f, s * 0.5f + (float)Math.Sin(a) * s * 0.34f);
                }
                Portrait(g, goat, s * 0.5f, s * 0.5f, s * 0.42f);
                GoatHerd.Chain(g, path, s * 0.075f, glow, 1f);
            }
            g.Restore(saved);
        }

        private static void Portrait(Graphics g, Bitmap goat, float x, float y, float size)
        {
            float k = size / Math.Max(goat.Width, goat.Height);
            g.DrawImage(goat, x - goat.Width * k * 0.5f, y - goat.Height * k * 0.5f, goat.Width * k, goat.Height * k);
        }
    }

    // =========================================================================
    // A RAM'S HORN OF GOLD, painted in advance, step by step as it sprouts
    // =========================================================================
    internal sealed class HornArt
    {
        private const int Steps = 11, Rings = 24;
        private const float Left = -0.30f, Top = -1.00f, Wide = 1.90f, High = 1.95f;       // what the picture shows, the middle of the goat at (0, 0)

        private readonly PremulTextureBuffer[] _pictures = new PremulTextureBuffer[Steps];
        private int _made;
        private float _size;

        // The middle line of the right horn: from the crown outwards, down, and curled in. t: 0 root .. 1 tip.
        public static PointF Middle(float t)
        {
            double a = Bend(t);
            float far = 0.74f - 0.55f * t;
            return new PointF(0.58f + (float)Math.Cos(a) * far, (float)Math.Sin(a) * far);
        }

        private static double Bend(float t) { return -2.30 + 6.1 * Math.Pow(t, 0.84); }

        // Makes one more picture, if any are still missing. size: pixels per unit. False: all of them are there.
        public bool Prepare(float size)
        {
            if (_made == _pictures.Length && size > _size * 1.3f || _size <= 0f) { _made = 0; _size = size; }
            if (_made == _pictures.Length) return false;
            int w = (int)(Wide * _size) + 2, h = (int)(High * _size) + 2;
            int[] pixels = new int[w * h];
            using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TranslateTransform(-Left * _size, -Top * _size);
                    Paint(g, _size, (_made + 1f) / Steps);
                }
                BitmapData data = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), pixels, y * w, w);
                b.UnlockBits(data);
            }
            _pictures[_made++] = new PremulTextureBuffer(pixels, w, h).FindGaps(pixels, 0x04000000u);
            return true;
        }

        // Both horns around (x, y). grown: 0 just sprouting .. 1 whole.
        public void Draw(LayeredCanvas canvas, float x, float y, float size, float grown)
        {
            if (_made == 0) Prepare(size);
            PremulTextureBuffer picture = _pictures[Math.Min((int)(grown * (Steps - 1) + 0.5f), _made - 1)];
            float k = size / _size;
            for (int side = -1; side <= 1; side += 2)
                using (Matrix m = new Matrix(side * k, 0f, 0f, k, x, y)) canvas.DrawSprite(picture, m, Left * _size, Top * _size);
        }

        // The right horn, its goat's middle at the origin.
        public static void Paint(Graphics g, float size, float grown)
        {
            const int fine = 3;     // steps per ring
            int steps = Math.Max(2, (int)(Rings * grown + 0.5f)) * fine;
            PointF[] outer = new PointF[steps + 1], inner = new PointF[steps + 1], line = new PointF[steps + 1];
            float[] half = new float[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)(Rings * fine), tip = i / (float)steps;
                PointF m = Middle(t);
                double a = Bend(t);
                // Every ring swells in its middle.
                half[i] = ((0.150f * (0.55f + 0.45f * grown)) * (float)Math.Pow(1f - tip, 0.80) + 0.008f) * (1f + 0.09f * (float)Math.Sin((i % fine) * Math.PI / fine));
                float cos = (float)Math.Cos(a) * half[i], sin = (float)Math.Sin(a) * half[i];
                line[i] = new PointF(m.X * size, m.Y * size);
                outer[i] = new PointF((m.X + cos) * size, (m.Y + sin) * size);
                inner[i] = new PointF((m.X - cos) * size, (m.Y - sin) * size);
            }
            using (GraphicsPath whole = new GraphicsPath())
            {
                PointF[] back = (PointF[])inner.Clone();
                Array.Reverse(back);
                whole.AddLines(outer);
                whole.AddLines(back);
                whole.CloseFigure();
                foreach (int n in new int[] { 3, 2, 1 })
                    using (Pen halo = new Pen(Color.FromArgb(34, 255, 176, 40), size * 0.055f * n) { LineJoin = LineJoin.Round }) g.DrawPath(halo, whole);
                using (Pen rim = new Pen(Color.FromArgb(255, 92, 40, 8), Math.Max(1.2f, size * 0.034f)) { LineJoin = LineJoin.Round }) g.DrawPath(rim, whole);
                using (Brush dark = new SolidBrush(Color.FromArgb(255, 150, 74, 14))) g.FillPath(dark, whole);
            }
            for (int i = 0; i + fine <= steps; i += fine)
            {
                PointF from = outer[i + 1], to = inner[i + 1];
                float dx = to.X - from.X, dy = to.Y - from.Y;
                if (dx * dx + dy * dy < 1.5f) break;
                from = new PointF(from.X - dx * 0.12f, from.Y - dy * 0.12f);
                to = new PointF(to.X + dx * 0.12f, to.Y + dy * 0.12f);
                PointF[] ring = new PointF[(fine + 1) * 2];
                for (int n = 0; n <= fine; n++) { ring[n] = outer[i + n]; ring[ring.Length - 1 - n] = inner[i + n]; }
                using (LinearGradientBrush gold = new LinearGradientBrush(from, to, Color.Gold, Color.Brown))
                {
                    gold.WrapMode = WrapMode.TileFlipXY;
                    gold.InterpolationColors = new ColorBlend
                    {
                        Positions = new float[] { 0f, 0.18f, 0.36f, 0.66f, 1f },
                        Colors = new Color[] { Color.FromArgb(255, 226, 150, 40), Color.FromArgb(255, 255, 246, 196), Color.FromArgb(255, 255, 206, 84), Color.FromArgb(255, 214, 128, 26), Color.FromArgb(255, 116, 50, 10) }
                    };
                    g.FillPolygon(gold, ring);
                }
                if (i == 0) continue;
                // The groove between two rings, bent towards the tip.
                PointF ahead = line[Math.Min(steps, i + 1)];
                float deep = half[i] * size;
                using (Pen groove = new Pen(Color.FromArgb(210, 112, 50, 8), Math.Max(0.8f, deep * 0.15f)))
                using (Pen lit = new Pen(Color.FromArgb(150, 255, 240, 180), Math.Max(0.5f, deep * 0.08f)))
                {
                    g.DrawCurve(groove, new PointF[] { outer[i], ahead, inner[i] }, 0.6f);
                    PointF next = line[Math.Min(steps, i + 2)], side = outer[i + 1];
                    g.DrawLine(lit, new PointF(side.X * 0.82f + next.X * 0.18f, side.Y * 0.82f + next.Y * 0.18f), new PointF(side.X * 0.35f + next.X * 0.65f, side.Y * 0.35f + next.Y * 0.65f));
                }
            }
            // Where both horns meet sits a clasp with a red stone in it.
            float top = Middle(0f).Y * size, r = size * 0.185f * (0.6f + 0.4f * grown);
            Disc(g, 0f, top, r * 1.12f, Color.FromArgb(255, 92, 40, 8), Color.FromArgb(255, 92, 40, 8));
            Disc(g, 0f, top, r, Color.FromArgb(255, 255, 240, 170), Color.FromArgb(255, 176, 92, 16));
            Disc(g, 0f, top, r * 0.70f, Color.FromArgb(255, 110, 46, 8), Color.FromArgb(255, 232, 160, 48));
            Disc(g, 0f, top, r * 0.56f, Color.FromArgb(255, 255, 104, 58), Color.FromArgb(255, 124, 6, 12));
            using (Brush shine = new SolidBrush(Color.FromArgb(210, 255, 232, 214))) g.FillEllipse(shine, -r * 0.30f, top - r * 0.38f, r * 0.26f, r * 0.20f);
        }

        // Lit from above.
        private static void Disc(Graphics g, float x, float y, float r, Color above, Color below)
        {
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x - r - 1f, y - r - 1f, r * 2f + 2f, r * 2f + 2f), above, below, 90f)) g.FillEllipse(b, x - r, y - r, r * 2f, r * 2f);
        }
    }

    // =========================================================================
    // THE GALLOPING GOAT AS A FEW READY-MADE PICTURES: a herd of them costs hardly more than copying
    // =========================================================================
    internal sealed class GoatHerd : IDisposable
    {
        private const int Frames = 16;
        private const int Most = 10;            // gallops kept, more than there are goats in a room

        // The gallop of one star in one coat.
        private sealed class Gallop
        {
            public int Star, Fur, Used;
            public readonly PremulTextureBuffer[] Pictures = new PremulTextureBuffer[Frames];       // to the right, level
            public int Made;
            public float Size;
            public GoatRenderer Goat;       // only until all pictures are made
            public LayeredCanvas Canvas;
        }

        private readonly DragonAssetBundle _assets;
        private readonly List<Gallop> _all = new List<Gallop>();
        private int _turn;

        public GoatHerd(DragonAssetBundle assets) { _assets = assets; }

        public void Dispose()
        {
            foreach (Gallop a in _all) StopMaking(a);
            _all.Clear();
        }

        private Gallop Find(PkFighter f)
        {
            int star = Math.Max(1, Math.Min(GoatCatalog.MaxStar, f.Form)), fur = GoatFur.Clamp(f.Gear.SkinCode);
            foreach (Gallop a in _all) if (a.Star == star && a.Fur == fur) { a.Used = ++_turn; return a; }
            return null;
        }

        private Gallop Begin(PkFighter f, float size)
        {
            Gallop oldest = Find(f);
            if (oldest == null && _all.Count >= Most)
            {
                oldest = _all[0];
                foreach (Gallop a in _all) if (a.Used < oldest.Used) oldest = a;
            }
            if (oldest != null) { StopMaking(oldest); _all.Remove(oldest); }
            Gallop made = new Gallop { Star = Math.Max(1, Math.Min(GoatCatalog.MaxStar, f.Form)), Fur = GoatFur.Clamp(f.Gear.SkinCode), Size = size, Used = ++_turn };
            _all.Add(made);
            return made;
        }

        private static void StopMaking(Gallop a)
        {
            if (a.Goat != null) { a.Goat.Dispose(); a.Goat = null; }
            if (a.Canvas != null) { a.Canvas.Dispose(); a.Canvas = null; }
        }

        // Makes one more picture, if any are still missing. size: pixels per arena unit. False: all of them are there.
        public bool Prepare(PkFighter f, float size)
        {
            Gallop a = Find(f);
            if (a == null || a.Made == Frames && size > a.Size * 1.3f) a = Begin(f, size);       // it has grown a lot since
            if (a.Made >= Frames) return false;

            int star = a.Star;
            RealmInfo look = GoatCatalog.GetLook(star, a.Fur);
            if (a.Goat == null) a.Goat = new GoatRenderer(_assets) { FormStar = star, FacingSign = 1f };
            RectangleF box = a.Goat.GetFlightBox();
            float scale = 215f / box.Height * a.Size;
            int w = (int)(box.Width * scale * 1.12f) + 8, h = (int)(box.Height * scale * 1.06f) + 8;
            float x = w * 0.5f - (box.Left + box.Right) * 0.5f * scale, y = h * 0.5f - (box.Top + box.Bottom) * 0.5f * scale;
            if (a.Canvas == null)
            {
                a.Canvas = new LayeredCanvas(w, h);
                a.Goat.ResetPose(x, y);
                for (int i = 0; i < 90; i++) Run(a.Goat, 1f / 60f, x, y, scale, look);      // until it is in full gallop
            }
            float stride = 6.2831853f / (14f * (1.30f - 0.06f * star)) / Frames;
            Run(a.Goat, stride, x, y, scale, look);
            a.Goat.Particles.Clear();
            a.Goat.Target = a.Canvas;
            int[] pixels = new int[w * h];
            using (Graphics g = a.Canvas.BeginFrame())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                a.Goat.RenderDragon(g, 0, 0, w, h, look, new DragonVisualLoadout { SkinCode = a.Fur }, scale, look.SpineCount, 900f, false, 0.3f);
                a.Canvas.Finish(g);
                g.Flush(FlushIntention.Sync);
            }
            unsafe
            {
                for (int row = 0; row < h; row++)
                {
                    int* from = a.Canvas.Row(row);
                    for (int i = 0; i < w; i++) pixels[row * w + i] = from[i];
                }
            }
            a.Canvas.EndFrame();
            a.Pictures[a.Made++] = new PremulTextureBuffer(pixels, w, h).FindGaps(pixels, 0x04000000u);
            if (a.Made == Frames) StopMaking(a);
            return true;
        }

        private static void Run(GoatRenderer goat, float dt, float x, float y, float scale, RealmInfo look)
        {
            goat.StepKinematics(dt, x, y, 0f, scale, look.SpineCount, 900f, 0, new PointF(x, y), look);
        }

        // One goat of the herd with its middle at (x, y). size: pixels per arena unit. angle: on the screen. step: how many strides it has made.
        public void Draw(LayeredCanvas canvas, PkFighter owner, float size, float angle, float x, float y, float step)
        {
            Gallop a = Find(owner);
            if (a == null || a.Made == 0) { Prepare(owner, size); a = Find(owner); }
            PremulTextureBuffer picture = a.Pictures[(int)((step - Math.Floor(step)) * Frames) % Frames % a.Made];
            float tilt = (float)(Math.Asin(Math.Max(-1.0, Math.Min(1.0, Math.Sin(angle)))) * 180.0 / Math.PI), k = size / a.Size;
            using (Matrix m = new Matrix())
            {
                m.Translate(x, y);
                if (Math.Cos(angle) < 0.0) m.Scale(-1f, 1f);
                m.Rotate(Math.Max(-58f, Math.Min(58f, tilt)));      // nose down when it runs down
                m.Scale(k, k);
                canvas.DrawSprite(picture, m, -picture.Width * 0.5f, -picture.Height * 0.5f);
            }
        }

        // Links of glowing iron along a line, seen from the front and from the side in turn.
        public static void Chain(Graphics g, PointF[] path, float link, Color glow, float power)
        {
            int alpha = (int)(255f * Math.Max(0f, Math.Min(1f, power)));
            if (alpha < 4 || path.Length < 2) return;
            link = Math.Max(4f, link);
            Color iron = Color.FromArgb(alpha, 58, 30, 26), gold = Color.FromArgb(alpha, 255, 208, 116), hot = Color.FromArgb(alpha * 3 / 4, glow);
            using (Pen dark = new Pen(iron, link * 0.52f))
            using (Pen bright = new Pen(gold, link * 0.24f))
            using (Pen halo = new Pen(hot, link * 0.80f))
            {
                dark.StartCap = dark.EndCap = bright.StartCap = bright.EndCap = halo.StartCap = halo.EndCap = LineCap.Round;
                float ahead = 0f;
                int count = 0;
                for (int i = 1; i < path.Length; i++)
                {
                    float dx = path[i].X - path[i - 1].X, dy = path[i].Y - path[i - 1].Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (len < 0.01f) continue;
                    float cos = dx / len, sin = dy / len;
                    for (; ahead <= len; ahead += link * 1.12f, count++)
                    {
                        float x = path[i - 1].X + cos * ahead, y = path[i - 1].Y + sin * ahead;
                        PointF a = new PointF(x - cos * link * 0.55f, y - sin * link * 0.55f), b = new PointF(x + cos * link * 0.55f, y + sin * link * 0.55f);
                        if ((count & 1) == 0)
                        {
                            g.DrawLine(halo, a, b);
                            g.DrawLine(dark, a, b);
                            g.DrawLine(bright, a, b);
                            continue;
                        }
                        GraphicsState saved = g.Save();
                        g.TranslateTransform(x, y);
                        g.MultiplyTransform(new Matrix(cos, sin, -sin, cos, 0f, 0f));
                        g.DrawEllipse(dark, -link * 0.72f, -link * 0.44f, link * 1.44f, link * 0.88f);
                        g.DrawEllipse(bright, -link * 0.72f, -link * 0.44f, link * 1.44f, link * 0.88f);
                        g.Restore(saved);
                    }
                    ahead -= len;
                }
            }
        }
    }
}
