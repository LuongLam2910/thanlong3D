using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;

namespace DesktopDragon3D
{
    // =========================================================================
    // ONE MASCOT WITH SKILLS: the player's own or a friend's
    // =========================================================================
    internal sealed class PkFighter
    {
        public string Uid = "", Name = "";
        public bool IsMe;
        public bool IsRemote;                   // only its own computer decides what happens to it; here it is just shown
        public bool Outdated;                   // the friend's version does not know the skills yet
        public MascotKind Kind;
        public int Form = 1, Star = 1, Level = 1;   // Form: the star it shows itself in; Star: the one it has reached, opens the skills
        public DragonCombatStats Stats;
        public DragonVisualLoadout Gear;
        public RealmInfo Look;

        public float X, Y, VX, VY;              // middle of the body, in arena units
        public float Size = 1f;                 // how big it is, compared to a mascot with five stars in the big arena; its skills grow with it
        public float GoalX, GoalY;              // where it is heading; for a friend: where it was last reported
        public float NestX, NestY;
        public bool AtNest;                     // on the desktop: it sits on its nest
        public float MouthX = float.NaN, MouthY;    // where fire leaves it; kept up to date by the pictures
        public float Facing = 1f;
        public float AimX, AimY;                // where it is looking for trouble
        public float CastLeft;                  // looks there for a moment after throwing something
        public int Casts, LastCast;             // how many skills it has thrown so far, and which one was the last
        public float DashLeft, DashVX, DashVY;
        public float KickLeft, KickVX, KickVY;  // on the desktop: being thrown back
        public float TossLeft, TossFull, TossHigh;  // thrown up into the air, and down again by the time it is over
        public float TossX, TossY;              // from where,
        public PkShot TossBy;                   // and by what

        public int Hp = 1, MaxHp = 1;
        public float Mana, MaxMana = 1f;
        public float Owed;                      // the fraction of a point of damage left over from the last hits
        public float Shield, ShieldMax, ShieldLeft;
        public float StunLeft, SlowLeft, SlowBy, HasteLeft, HasteBy;
        public float RootLeft, RootSafe;        // tied to the spot; RootSafe: cannot be tied again so soon
        public float BurnLeft, BurnIn, BurnTick;    // BurnTick: share of health one lick of the flames takes
        public PkFighter BurnBy;
        public float SafeLeft, RespawnLeft, FlashLeft, NirvanaLeft;

        public bool Firing;                     // breathes ordinary fire
        public float FireIn;
        public PkShot Beam;                     // the torrent it is pouring out just now
        public int VolleysLeft, VolleySlot;
        public float VolleyIn;

        public PkShot Trail;                    // the trail of fire it is laying just now
        public PkShot Lap;                      // the lap with the chain it is running; only known for the player's own
        public float MirrorLeft, MirrorFull;    // whatever flies at it is sent back
        public float MirrorKnown;               // how long a friend may still tell that it has sent something back,
        public int MirrorThrows;                // and how often that has happened

        public float StandLeft;                 // strikes a blow and stays where it is meanwhile
        public int ComboSlot, ComboNext;        // of a skill with several blows: which one comes next; 0: the first
        public float ComboLeft, ComboWait;      // how long the next one can still be struck, and how soon it can
        public float ComboSince = 99f;          // since the last one
        public int LastStep;                    // which blow the last one was
        public float QueuedLeft;                // its key was pressed a little too early
        public float HiddenLeft;                // out of sight for everybody else
        public float FoundLeft;                 // a friend has just given itself away: what it told before that is out of date
        public float Shown = 1f;                // 1 quite visible .. 0 not at all
        public PkShot Swing;                    // the blow of the staff that came last
        public float Drawn = 1f;                // how big its picture is for that size: on the desktop it may be smaller than the space in which it can be hit
        public float Tall = 1f;                 // how much more the screen stretches the arena downwards than across
        public PkShot Whirl;                    // the staff it is whirling around just now

        public bool GoingHome;                  // on the way to its nest
        public float RestLeft, NestWait;        // resting there; how long until it may go again

        public readonly float[] Cooldown = new float[SkillBook.Slots];
        public int Kills, Deaths;
        public int HeardStates;                 // how many reports of the friend's computer about shield, bonds... were read

        public float Body { get { return PkArena.BodyRadius * Size; } }     // so near to its middle it can be hit
        public bool Held { get { return RootLeft > 0f || StunLeft > 0f || Beam != null || StandLeft > 0f; } }     // cannot leave the spot
        public bool Unseen { get { return !IsMe && Shown < 0.35f; } }
        public bool InCombo(int slot) { return ComboNext > 0 && ComboSlot == slot; }
        public bool Alive { get { return RespawnLeft <= 0f && Hp > 0; } }
        public bool Resting { get { return RestLeft > 0f; } }
        public MascotSkill Skill(int slot) { return SkillBook.Get(Kind, slot, Star); }
        public int Cost(int slot) { return InCombo(slot) ? 0 : Skill(slot).CostAt(Star); }      // paid for with the first blow
        public bool Unlocked(int slot) { return Star >= SkillBook.UnlockStar(slot); }

        public PointF Mouth
        {
            get
            {
                // Without a picture, or with one that is still catching up, the fire starts in front of the body.
                if (float.IsNaN(MouthX) || Math.Abs(MouthX - X) > 260f || Math.Abs(MouthY - Y) > 260f) return new PointF(X + Facing * 50f, Y - 20f);
                return new PointF(MouthX, MouthY);
            }
        }
    }

    // A skill on its way: a bolt in flight, a net, a blast about to land, a charging mascot, a torrent of fire, circling stars...
    internal sealed class PkShot
    {
        public PkFighter Owner;
        public MascotSkill Skill;
        public int Slot;
        public float X, Y, VX, VY;
        public float Age, Life;
        public float Angle;                     // of a torrent or an aimed shot, radians
        public float TickIn;
        public int Seed;
        public bool Done;
        public List<PkFighter> Struck = new List<PkFighter>();      // nobody is hit twice by the same shot
        public bool Half;                       // of a ray that has split; both halves share Struck with it
        public float Size = 1f;                 // of its thrower when it was thrown
        public PkFighter Target;                // whom an aimed shot goes for,
        public float AimX, AimY;                // where that one was last seen; of a peach: where it was thrown from,
        public bool Flying;                     // and whether it has left the mouth
        public Dictionary<PkFighter, float> Due;    // the age at which a circling star may hit somebody again
        public PkFighter Origin;                // who threw it first: a shot that was sent back is as strong as it was
        public bool Returned;                   // was sent back and goes on as another one
        public int Bounced;                     // how often that has happened to it
        public PkFighter TurnedBy;              // of a torrent: who is just turning it back,
        public float TurnedTill;                // and until which age
        public List<TrailSpot> Path;            // of a trail of fire, the oldest spot first
        public float Lead;                      // of a lap: how long it takes to get to the circle, of a peach: to the ground,
        public int Side;                        // and which way round it goes
        public Dictionary<PkFighter, int> Waves;    // of a herd: which waves have already butted somebody,
        public int Sent;                        // and how many have set out
        public StaffGrip Grip;                  // of a skill with the staff: where whoever has it in his hands holds it now

        public float Radius { get { return Skill.RadiusAt(Size); } }
        public float Range { get { return Skill.RangeAt(Size); } }
        public bool Pouring { get { return Skill.Shape == SkillShape.Beam && Age >= Skill.Delay; } }
    }

    internal enum CastResult { Done, Dead, Busy, Locked, Cooling, NoMana, NoTarget }

    // =========================================================================
    // RULES OF THE SKILLS: casting, hitting and telling friends about it.
    // On the desktop they are part of the room battle: the mascots fly in their own windows, the room keeps health, falling and
    // the score, and everybody in the room can be hit. The big arena is a place of its own and does all of that itself.
    // Every player's computer works out the damage to its own mascot from the attacker's known strength,
    // so nobody has to believe a number sent by somebody else.
    // =========================================================================
    internal sealed partial class PkArena
    {
        public const float ViewWidth = 1600f, ViewHeight = 900f, BodyRadius = 52f;      // the view: what one screen shows
        public const float RestSeconds = 5f, NestCooldown = 15f, BreathReach = 280f;
        public const float WalkSpeed = 215f;            // everybody in a room flies this fast, PK on or not: slow enough for skills to hit
        public const float LeastSize = 0.55f, MostSize = 2f;
        private const float StageSize = 0.74f;
        private const float Margin = 60f, SafeSeconds = 2f;
        private const float HaltNear = 115f, HaltFoe = 300f;    // how far from the cursor the mascot stops
        private const float RootBreak = 3f, Tick = SkillBook.FireTick;

        private readonly DragonStateData _state;
        private readonly DragonRoomManager _room;
        private readonly Random _rng = new Random();
        private float _tellAccum, _regenAccum, _nestAccum;
        private float _lookX = 1f, _lookY;      // from the player's mascot to the cursor
        private float _stayX = float.NaN, _stayY;

        public readonly PkPlace Place;
        public readonly float Width, Height;
        public readonly PkFighter Me = new PkFighter();
        public readonly List<PkFighter> Fighters = new List<PkFighter>();
        public readonly List<PkShot> Shots = new List<PkShot>();
        public bool Steered;                    // PK is on: the cursor leads the player's mascot
        public bool IsOpen { get; private set; }

        // For the pictures: a skill was thrown, went off somewhere, or something is worth telling above a mascot.
        public event Action<PkFighter, MascotSkill> SkillCast;
        public event Action<PkShot, float, float> SkillLanded;
        public event Action<PkFighter, bool> Thrown;                    // up into the air; true: it has just come down again
        public event Action<PkShot> Released;                           // a ray has split, or an aimed shot has left the mouth
        public event Action<PkFighter, string, Color, bool> Said;
        public event Action<PkFighter, int, bool, bool> Wounded;        // how much, a critical hit, caught by the shield

        public PkArena(DragonStateData state, DragonRoomManager room, PkPlace place = PkPlace.Desktop)
        {
            Place = place;
            Width = place == PkPlace.Stage ? PkStage.Width : ViewWidth;
            Height = place == PkPlace.Stage ? PkStage.Height : ViewHeight;
            _state = state;
            _room = room;
            _room.ArenaPacketReceived += OnPacket;
            Me.IsMe = true;
            Me.Uid = state.PlayerUid;
        }

        // Among friends the level alone decides how big a mascot is, on every computer alike; the big arena has room for bigger ones.
        public float SizeAt(int level) { return Math.Min(MostSize, (OnDesktop ? LeastSize : StageSize) * MascotCatalog.Growth(level)); }

        public bool InRoom { get { return _room.InRoom; } }

        public bool OnDesktop { get { return Place == PkPlace.Desktop; } }

        public int FriendCount { get { return Fighters.Count - 1; } }

        // A friend who is in the big arena while the player is not.
        public RemoteDragonPeer Elsewhere
        {
            get
            {
                if (OnDesktop) foreach (RemoteDragonPeer p in _room.Peers.Values) if (p.InArena) return p;
                return null;
            }
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            Fighters.Clear();
            Shots.Clear();
            Fighters.Add(Me);
            Me.NirvanaLeft = Me.NestWait = 0f;
            Me.ComboNext = 0;
            Array.Clear(Me.Cooldown, 0, Me.Cooldown.Length);
            Me.Facing = 1f;
            if (OnDesktop)
            {
                _room.SkillState = TellState;
                _room.SkillShield = OnShield;
                LookAtMe();
                Me.Mana = Me.MaxMana;
                return;
            }
            _room.InArena = true;
            Me.Kills = Me.Deaths = 0;
            LookAtMe();
            GiveNests();
            Revive(Me);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (OnDesktop)
            {
                _room.SkillState = null;
                _room.SkillShield = null;
                return;
            }
            _room.InArena = false;
            _room.SendArenaPacket("PKB|" + _state.PlayerUid);
        }

        public void Forget() { _room.ArenaPacketReceived -= OnPacket; }

        // Everybody in the big arena gets a nest far from the others. Going by the order of the ids gives the same places on all computers.
        private void GiveNests()
        {
            List<PkFighter> order = new List<PkFighter>(Fighters);
            order.Sort(delegate(PkFighter a, PkFighter b) { return string.CompareOrdinal(a.Uid, b.Uid); });
            List<PointF> taken = new List<PointF>();
            foreach (PkFighter f in order)
            {
                PointF at = PkStage.Nests[0];
                foreach (PointF n in PkStage.Nests) if (Room(n, taken) > Room(at, taken)) at = n;
                f.NestX = at.X;
                f.NestY = at.Y;
                taken.Add(at);
            }
        }

        // How far it is from there to the nearest nest.
        private static float Room(PointF at, List<PointF> taken)
        {
            float least = 5000f;
            foreach (PointF t in taken) least = Math.Min(least, (float)Math.Sqrt((t.X - at.X) * (t.X - at.X) + (t.Y - at.Y) * (t.Y - at.Y)));
            return least;
        }

        // On the desktop: where a mascot is, told by the window it flies in.
        public void Put(PkFighter f, float x, float y, PointF mouth, float facing, float size, bool atNest)
        {
            f.X = x;
            f.Y = y;
            f.MouthX = mouth.X;
            f.MouthY = mouth.Y;
            f.Size = Math.Max(LeastSize, Math.Min(MostSize, size));
            f.AtNest = atNest;
            if (f.IsRemote || !Steered || f.GoingHome || f.Resting) f.Facing = facing;
        }

        // ------------------------------------------------------------ orders

        // The player's mascot flies after the cursor and looks at it. It stops a little way off, and further away when an
        // opponent is there, so that aiming at somebody does not mean flying into them.
        public void Follow(float x, float y)
        {
            float dx = x - Me.X, dy = y - Me.Y, far = (float)Math.Sqrt(dx * dx + dy * dy);
            if (far > 45f) { _lookX = dx / far; _lookY = dy / far; }
            // With the cursor close by, the mouth may already be past it: then only the direction counts.
            Me.AimX = far > 300f ? x : Me.X + _lookX * 300f;
            Me.AimY = far > 300f ? y : Me.Y + _lookY * 300f;
            if (Me.DashLeft > 0f || Me.KickLeft > 0f || Me.Held || Me.GoingHome) _stayX = float.NaN;
            if (Me.GoingHome || Me.Resting || !Me.Alive) return;

            float halt = HaltNear;
            if (Me.Trail == null && Me.Whirl == null)       // the trail of fire has to be laid right where they are, and the staff has to reach them
                foreach (PkFighter o in Fighters)
                    if (o != Me && o.Alive && !o.Unseen && (o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y) < 170f * 170f) halt = HaltFoe;
            // Hovers where it has stopped. Still on its way there while the cursor has come back to it: stops right here instead.
            float gone = (Me.X - _stayX) * (Me.X - _stayX) + (Me.Y - _stayY) * (Me.Y - _stayY);
            if (OnDesktop && far <= halt && gone < 60f * 60f) { Me.GoalX = _stayX; Me.GoalY = _stayY; return; }
            PointF goal = far <= halt ? new PointF(Me.X, Me.Y) : Keep(x - dx / far * halt, y - dy / far * halt);
            _stayX = goal.X;
            _stayY = goal.Y;
            Me.GoalX = goal.X;
            Me.GoalY = goal.Y;
        }

        // Where a skill of the player goes when the cursor is there: some land on the spot, for others only the direction counts.
        public PointF AimOf(int slot, float x, float y)
        {
            SkillShape shape = Me.Skill(slot).Shape;
            PkFighter target = shape == SkillShape.Lock ? TargetOf(Me, Me.Skill(slot), x, y) : null;
            if (target != null) return new PointF(target.X, target.Y);
            return shape == SkillShape.Net || shape == SkillShape.Blast || shape == SkillShape.Dash || shape == SkillShape.Lap || shape == SkillShape.Vanish || shape == SkillShape.Peach ? new PointF(x, y) : new PointF(Me.AimX, Me.AimY);
        }

        // Whom an aimed shot goes for: the one nearest to the cursor, as long as it is in reach.
        public PkFighter TargetOf(PkFighter f, MascotSkill skill, float x, float y)
        {
            PkFighter best = null;
            float least = float.MaxValue;
            foreach (PkFighter o in Fighters)
            {
                if (o == f || !o.Alive || o.Resting || o.HiddenLeft > 0f) continue;
                float dx = o.X - f.X, dy = o.Y - f.Y, reach = skill.RangeAt(f.Size) + o.Body, off = (o.X - x) * (o.X - x) + (o.Y - y) * (o.Y - y);
                if (dx * dx + dy * dy > reach * reach || off >= least) continue;
                least = off;
                best = o;
            }
            return best;
        }

        // The ray that is still in one piece.
        private PkShot RayOf(PkFighter f)
        {
            return Shots.Find(delegate(PkShot s) { return s.Owner == f && s.Skill.Shape == SkillShape.Fork && !s.Half && !s.Done; });
        }

        // The key was pressed again: a ray that is on its way splits right there, a trail of fire is laid no longer.
        public bool CanSplit(PkFighter f, int slot)
        {
            if (f.Skill(slot).Shape == SkillShape.Trail) return f.Trail != null;
            return f.Skill(slot).Shape == SkillShape.Fork && f.Alive && f.StunLeft <= 0f && RayOf(f) != null;
        }

        public bool SplitNow(PkFighter f, int slot)
        {
            if (!CanSplit(f, slot)) return false;
            if (f.Trail != null && f.Trail.Slot == slot)
            {
                EndTrail(f);
                if (f.IsMe) TellSkill(OnDesktop ? "SKF" : "PKF", slot, new PointF(f.X, f.Y), new PointF(0f, 0f), null);
                return true;
            }
            Split(RayOf(f), true);
            return true;
        }

        private void Split(PkShot s, bool tell)
        {
            s.Done = true;
            float speed = Math.Max(1f, (float)Math.Sqrt(s.VX * s.VX + s.VY * s.VY));
            for (int side = -1; side <= 1; side += 2)
            {
                PkShot half = AddShot(s.Owner, s.Slot, s.Skill, s.X, s.Y, s.Skill.ForkRangeAt(s.Size) / s.Skill.ForkSpeed, s.Size);
                half.VX = -s.VY / speed * side * s.Skill.ForkSpeed;
                half.VY = s.VX / speed * side * s.Skill.ForkSpeed;
                half.Half = true;
                half.Struck = s.Struck;
            }
            if (Released != null) Released(s);
            if (tell && s.Owner.IsMe) TellSkill(OnDesktop ? "SKF" : "PKF", s.Slot, new PointF(s.X, s.Y), new PointF(s.VX, s.VY), null);
        }

        // Flies to its nest and rests there to win back health and mana. False when it has only just been there.
        public bool GoHome(PkFighter f)
        {
            if (!f.Alive || f.NestWait > 0f || f.Resting || f.Beam != null || f.Whirl != null) return false;
            f.GoingHome = true;
            return true;
        }

        // PK is switched off: whatever the player had begun is over. What friends have done to the mascot goes on.
        public void Stop()
        {
            Steered = Me.Firing = false;
            Me.VolleysLeft = 0;
            Me.QueuedLeft = 0f;
            EndWhirl(Me);
            EndBeam(Me);
            EndTrail(Me);
            BreakLap(Me);
            LeaveHome();
        }

        public void LeaveHome()
        {
            Me.GoingHome = false;
            if (!Me.Resting) return;
            Me.RestLeft = 0f;
            Me.NestWait = NestCooldown;
        }

        public CastResult CanCast(PkFighter f, int slot)
        {
            if (!f.Alive) return CastResult.Dead;
            if (!f.Unlocked(slot)) return CastResult.Locked;
            if (f.Cooldown[slot] > 0f) return CastResult.Cooling;
            if (f.Mana < f.Cost(slot)) return CastResult.NoMana;
            if (f.StunLeft > 0f || f.DashLeft > 0f || f.Beam != null || f.VolleysLeft > 0) return CastResult.Busy;
            if (f.StandLeft > 0f || f.Whirl != null || f.InCombo(slot) && f.ComboWait > 0f) return CastResult.Busy;
            SkillShape shape = f.Skill(slot).Shape;
            if (f.RootLeft > 0f && (shape == SkillShape.Dash || shape == SkillShape.Lap || shape == SkillShape.Vanish)) return CastResult.Busy;
            return CastResult.Done;
        }

        // aim: the spot under the cursor.
        public CastResult Cast(PkFighter f, int slot, PointF aim)
        {
            CastResult may = CanCast(f, slot);
            if (may == CastResult.Busy && Remember(f, slot)) return CastResult.Done;
            if (may != CastResult.Done) return may;
            PkFighter target = null;
            int step = f.InCombo(slot) ? f.ComboNext : 0;
            if (f.Skill(slot).Shape == SkillShape.Lock)
            {
                target = TargetOf(f, f.Skill(slot), aim.X, aim.Y);
                if (target == null) return CastResult.NoTarget;
                aim = new PointF(target.X, target.Y);
            }
            if (f.Skill(slot).Shape != SkillShape.Trail) f.Mana -= f.Cost(slot);      // that one costs as long as it is on
            PointF from = f.Skill(slot).FromBody ? new PointF(f.X, f.Y) : f.Mouth;
            Launch(f, slot, from, aim, true, target, f.Size, step);
            if (f.IsMe) TellSkill(OnDesktop ? "SKC" : "PKC", slot, from, aim, target, step);
            return CastResult.Done;
        }

        // step: which blow it is, of a skill that has several.
        private void TellSkill(string what, int slot, PointF from, PointF aim, PkFighter target, int step = 0)
        {
            _room.SendArenaPacket(string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3}|{4:F0}|{5:F0}|{6:F0}|{7:F0}|{8}|{9:F2}|{10}",
                what, _state.PlayerUid, Guid.NewGuid().ToString("N").Substring(0, 8), slot, from.X, from.Y, aim.X, aim.Y, target != null ? target.Uid : "", Me.Size, step));
        }

        // size: of the mascot on its own computer. On another screen it may look bigger or smaller, but its skills reach equally far everywhere.
        private void Launch(PkFighter f, int slot, PointF from, PointF aim, bool first, PkFighter target, float size, int step = 0)
        {
            MascotSkill skill = f.Skill(slot);
            if (f.HiddenLeft > 0f) f.FoundLeft = 0.4f;
            f.HiddenLeft = 0f;
            if (first)
            {
                f.Casts++;
                f.LastCast = slot;
                f.Cooldown[slot] = skill.Shape == SkillShape.Trail ? 0f : skill.Cooldown;       // counts from when it is switched off
                if (skill.Shape == SkillShape.Combo) CountBlow(f, slot, skill, step);           // counts from the last blow
                if (skill.Volleys > 1 && skill.Shape == SkillShape.Bolt) { f.VolleysLeft = skill.Volleys - 1; f.VolleyIn = skill.VolleyGap; f.VolleySlot = slot; }
            }
            if (skill.Shape == SkillShape.Combo) skill = skill.Steps[step];
            float range = skill.RangeAt(size);
            if (!skill.Instant && skill.Shape != SkillShape.Lap)
            {
                f.CastLeft = 0.35f;
                f.AimX = aim.X;
                f.AimY = aim.Y;
                if (skill.Shape != SkillShape.Aura && skill.Shape != SkillShape.Orbit) f.Facing = aim.X > f.X ? 1f : -1f;
            }

            if (!f.IsRemote)
            {
                if (skill.Shape != SkillShape.Aura) BreakRest(f);
                if (skill.Heal > 0f) Heal(f, (int)Math.Round(f.MaxHp * skill.Heal), true);
                if (skill.Shield > 0f) { f.Shield = f.ShieldMax = f.MaxHp * skill.Shield; f.ShieldLeft = skill.ShieldFor; }
                if (skill.Haste > 0f && skill.HasteFor > 0f) { f.HasteBy = skill.Haste; f.HasteLeft = skill.HasteFor; }
                _stayX = float.NaN;
            }

            bool aroundSelf = skill.Shape == SkillShape.Dash || skill.Shape == SkillShape.Orbit || (skill.Shape == SkillShape.Blast && skill.Range <= 0f);
            // A friend tells where its dash begins: here its picture is still on the way there.
            if (aroundSelf && !(skill.Shape == SkillShape.Dash && f.IsRemote)) from = new PointF(f.X, f.Y);
            float dx = aim.X - from.X, dy = aim.Y - from.Y, far = (float)Math.Sqrt(dx * dx + dy * dy);
            if (far < 1f) { dx = f.Facing; dy = 0f; far = 1f; }
            dx /= far;
            dy /= far;

            if (skill.Shape == SkillShape.Bolt)
            {
                double middle = Math.Atan2(dy, dx);
                for (int i = 0; i < Math.Max(1, skill.Count); i++)
                {
                    double a = middle + (i - (skill.Count - 1) * 0.5) * skill.Spread * Math.PI / 180.0;
                    PkShot s = AddShot(f, slot, skill, from.X, from.Y, range / skill.Speed, size);
                    s.VX = (float)Math.Cos(a) * skill.Speed;
                    s.VY = (float)Math.Sin(a) * skill.Speed;
                }
            }
            else if (skill.Shape == SkillShape.Fork)
            {
                PkShot s = AddShot(f, slot, skill, from.X, from.Y, range / skill.Speed, size);
                s.VX = dx * skill.Speed;
                s.VY = dy * skill.Speed;
            }
            else if (skill.Shape == SkillShape.Orbit) AddShot(f, slot, skill, f.X, f.Y, skill.Hold, size).Due = new Dictionary<PkFighter, float>();
            else if (skill.Shape == SkillShape.Net)
            {
                PkShot s = AddShot(f, slot, skill, from.X, from.Y, Math.Max(90f, Math.Min(range, far)) / skill.Speed, size);
                s.VX = dx * skill.Speed;
                s.VY = dy * skill.Speed;
            }
            else if (skill.Shape == SkillShape.Blast)
            {
                float reach = aroundSelf ? 0f : Math.Min(range, far);
                AddShot(f, slot, skill, from.X + dx * reach, from.Y + dy * reach, skill.Delay, size);
            }
            else if (skill.Shape == SkillShape.Beam || skill.Shape == SkillShape.Lock)
            {
                // While it takes aim it is held like one that pours out fire.
                f.Beam = AddShot(f, slot, skill, from.X, from.Y, skill.Delay + (skill.Shape == SkillShape.Lock ? 8f : skill.Hold), size);
                f.Beam.TickIn = Tick * 0.5f;      // half a beat in, so that every torrent has the same number of beats
                f.Beam.Target = target;
                f.Beam.AimX = aim.X;
                f.Beam.AimY = aim.Y;
                f.Beam.Angle = (float)Math.Atan2(dy, dx);
                f.GoingHome = false;
                if (!f.IsRemote) { f.GoalX = f.X; f.GoalY = f.Y; }
            }
            else if (skill.Shape == SkillShape.Dash)
            {
                float time = Math.Max(120f, Math.Min(range, far)) / skill.Speed;
                PkShot s = AddShot(f, slot, skill, from.X, from.Y, time, size);
                s.VX = dx * skill.Speed;
                s.VY = dy * skill.Speed;
                if (!f.IsRemote)
                {
                    f.GoingHome = false;
                    f.DashLeft = time;
                    f.DashVX = dx * skill.Speed;
                    f.DashVY = dy * skill.Speed;
                }
            }
            else if (skill.Shape == SkillShape.Trail) LayTrail(f, slot, skill, size);
            else if (skill.Shape == SkillShape.Lap) BeginLap(f, slot, skill, from, aim, size);
            else if (skill.Shape == SkillShape.Mirror) RaiseHorns(f, skill);
            else if (skill.Shape == SkillShape.Herd) CallHerd(f, slot, skill, from, dx, dy, size);
            else if (skill.Shape == SkillShape.Swing) BeginSwing(f, slot, skill, from, dx, dy, size);
            else if (skill.Shape == SkillShape.Vanish) Vanish(f, slot, skill, from, dx, dy, far, size);
            else if (skill.Shape == SkillShape.Whirl) BeginWhirl(f, slot, skill, dx, dy, size);
            else if (skill.Shape == SkillShape.Peach) ThrowPeaches(f, slot, skill, from, dx, dy, far, size);
            if (SkillCast != null) SkillCast(f, skill);
        }

        private PkShot AddShot(PkFighter owner, int slot, MascotSkill skill, float x, float y, float life, float size)
        {
            PkShot s = new PkShot { Owner = owner, Slot = slot, Skill = skill, X = x, Y = y, Life = life, Seed = _rng.Next(1000), Size = size, Origin = owner };
            Shots.Add(s);
            return s;
        }

        // ------------------------------------------------------------ one frame

        public void Step(float dt)
        {
            if (!IsOpen) return;
            LookAtMe();
            if (OnDesktop) FollowRoom(); else FollowFriends();

            _regenAccum += dt;
            bool regen = _regenAccum >= 1f;
            if (regen) _regenAccum -= 1f;
            for (int i = 0; i < Fighters.Count; i++)
            {
                PkFighter f = Fighters[i];
                RunTimers(f, dt);
                if (f.IsRemote) { if (!OnDesktop) Glide(f, dt); continue; }
                if (regen && f.Alive && !OnDesktop) Heal(f, (int)Math.Round(f.MaxHp * SkillBook.Regen), false);
                RunVolleys(f, dt);
                if (f.IsMe) RunQueue(f, dt);
                if (!OnDesktop) Move(f, dt);
                else
                {
                    f.DashLeft = Less(f.DashLeft, dt);
                    f.KickLeft = Less(f.KickLeft, dt);
                    if (RunToss(f, dt)) f.KickLeft = f.TossLeft > 0f ? 0.1f : dt;
                    if (Steered) LookAhead(f);
                }
                RunNest(f, dt);
                RunBurn(f, dt);
            }
            if (!OnDesktop) for (int i = 0; i < Fighters.Count; i++) Breathe(Fighters[i], dt);

            for (int i = 0; i < Shots.Count; i++) StepShot(Shots[i], dt);
            Shots.RemoveAll(delegate(PkShot s) { return s.Done; });
            LeadLap(Me, dt);

            if (OnDesktop) return;      // the room tells the rest together with the state of the mascot
            _tellAccum += dt;
            if (_tellAccum >= 0.055f)
            {
                _tellAccum = 0f;
                TellFriends();
            }
        }

        private void LookAtMe()
        {
            MascotKind kind = _state.ActiveMascot;
            Refresh(Me, _state.PlayerNickname, kind, _state.GetFormStar(kind), _state.GetMascotStar(kind), _state.GetActiveLevel(),
                _room.LocalStats, _state.GetActiveLoadout(), _state.GetActiveLook());
            if (!OnDesktop) return;
            bool was = Me.Alive;
            Me.MaxHp = Math.Max(1, _room.LocalMaxHp);
            Me.Hp = _room.LocalHp;
            Me.RespawnLeft = _room.LocalRespawnTimer;
            Me.SafeLeft = _room.LocalInvulnTimer;
            Me.NirvanaLeft = _room.LocalNirvanaCooldown;
            Me.Kills = _room.LocalKills;
            Me.Deaths = _room.LocalDeaths;
            if (was == Me.Alive) return;
            Drop(Me);
            if (Me.Alive) Me.Mana = Me.MaxMana;
        }

        // The room battle goes on: everybody who is in it can use skills and be hit by them.
        private void FollowRoom()
        {
            for (int i = Fighters.Count - 1; i >= 0; i--)
            {
                PkFighter f = Fighters[i];
                RemoteDragonPeer peer;
                if (!f.IsRemote || _room.Peers.TryGetValue(f.Uid, out peer) && !peer.InArena && !_room.InArena) continue;
                Fighters.RemoveAt(i);
                Shots.RemoveAll(delegate(PkShot s) { return s.Owner == f; });
            }
            if (_room.InArena) return;
            foreach (RemoteDragonPeer peer in _room.Peers.Values)
            {
                if (peer.InArena || !peer.PoseInitialized) continue;
                PkFighter f = Fighters.Find(delegate(PkFighter o) { return o.Uid == peer.Uid; });
                if (f == null)      // where exactly it is, its window will tell from now on
                    Fighters.Add(f = new PkFighter { Uid = peer.Uid, IsRemote = true, X = peer.SmoothNormX * Width, Y = peer.SmoothNormY * Height });
                Refresh(f, peer);
                f.MaxHp = Math.Max(1, peer.MaxHp);
                f.Hp = peer.CurrentHp;
                f.RespawnLeft = peer.RespawnTimer;
                f.SafeLeft = peer.InvulnTimer;
                f.Kills = peer.Kills;
                f.Deaths = peer.Deaths;
                f.Outdated = peer.SkillState == null;
                if (!f.Alive) Drop(f);
                if (peer.IsBreathingFire && f.HiddenLeft > 0f) { f.HiddenLeft = 0f; f.FoundLeft = 0.4f; }
                peer.Hidden = f.HiddenLeft > 0f;
                if (peer.SkillState == null || peer.StateCount == f.HeardStates) continue;
                f.HeardStates = peer.StateCount;
                ReadState(f, peer.SkillState.Split(','));
            }
        }

        // Shield, tied, burning, stunned, pouring fire and in which direction, resting, protected, laying a trail of fire, out of sight.
        private string TellState()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:F0},{1:F1},{2:F1},{3:F1},{4},{5:F3},{6},{7:F1},{8},{9}",
                Me.Shield, Me.RootLeft, Me.BurnLeft, Me.StunLeft, Me.Beam != null ? 1 : 0, Me.Beam != null ? Me.Beam.Angle : 0f, Me.Resting ? 1 : 0, Me.SafeLeft, Me.Trail != null ? 1 : 0, Me.HiddenLeft > 0f ? 1 : 0);
        }

        private void ReadState(PkFighter f, string[] p)
        {
            float[] v, trail, hidden;
            if (!Numbers(p, 0, 8, out v)) return;
            ShowShield(f, v[0]);
            f.RootLeft = Math.Max(0f, Math.Min(6f, v[1]));
            f.BurnLeft = Math.Max(0f, Math.Min(6f, v[2]));
            f.StunLeft = Math.Max(0f, Math.Min(6f, v[3]));
            if (f.Beam != null)
            {
                if (v[4] < 0.5f) { if (HasStopped(f.Beam)) EndBeam(f); }
                else
                {
                    PointF m = f.Mouth;
                    f.AimX = m.X + (float)Math.Cos(v[5]) * 600f;
                    f.AimY = m.Y + (float)Math.Sin(v[5]) * 600f;
                }
            }
            f.RestLeft = v[6] > 0.5f ? 1f : 0f;
            if (Numbers(p, 8, 1, out trail)) SeeTrail(f, trail[0] > 0.5f);      // older versions do not tell it
            if (Numbers(p, 9, 1, out hidden)) SeeHidden(f, hidden[0] > 0.5f);
            RemoteDragonPeer peer;
            if (_room.Peers.TryGetValue(f.Uid, out peer)) peer.InvulnTimer = Math.Max(peer.InvulnTimer, Math.Min(3f, v[7]));
        }

        // Its owner no longer holds it. An aimed shot that is about to leave the mouth has not been broken off: there it was only
        // a moment ahead.
        private static bool HasStopped(PkShot beam)
        {
            return beam.Age > 0.5f && (beam.Skill.Shape != SkillShape.Lock || beam.Age < beam.Skill.Delay - 0.3f);
        }

        private void ShowShield(PkFighter f, float shield)
        {
            shield = Math.Max(0f, Math.Min(f.MaxHp, shield));
            if (shield > f.Shield + 1f) f.ShieldMax = shield;
            else if (shield > 0f && !OnDesktop) Wound(f, (int)(f.Shield - shield), false, true);
            f.Shield = shield;
            f.ShieldLeft = shield > 0f ? 1f : 0f;
        }

        private void Refresh(PkFighter f, string name, MascotKind kind, int form, int star, int level, DragonCombatStats stats, DragonVisualLoadout gear, RealmInfo look)
        {
            f.Name = name;
            f.Kind = kind;
            f.Form = form;
            f.Star = star;
            f.Level = level;
            f.Stats = stats;
            f.Gear = gear;
            f.Look = look;
            float maxMana = SkillBook.ManaOf(star);
            // Another star: as tired as before.
            if (f.MaxMana != maxMana) f.Mana *= maxMana / f.MaxMana;
            f.MaxMana = maxMana;
            if (OnDesktop) return;      // there the room keeps the health, and its window tells how big it is
            f.Size = SizeAt(level);
            int maxHp = SkillBook.HpAt(star, level);
            if (f.MaxHp == maxHp) return;
            if (!f.IsRemote && f.Hp > 0) f.Hp = Math.Max(1, (int)Math.Round((double)f.Hp * maxHp / f.MaxHp));
            f.MaxHp = maxHp;
        }

        private void Refresh(PkFighter f, RemoteDragonPeer peer)
        {
            Refresh(f, peer.Nickname, peer.Kind, peer.FormStar, peer.BattleStar, peer.Level, peer.Stats, peer.VisualLoadout, peer.Look);
        }

        private void FollowFriends()
        {
            for (int i = Fighters.Count - 1; i >= 0; i--)
            {
                PkFighter f = Fighters[i];
                if (!f.IsRemote) continue;
                RemoteDragonPeer peer;
                if (_room.Peers.TryGetValue(f.Uid, out peer) && peer.InArena) { Refresh(f, peer); continue; }
                Fighters.RemoveAt(i);
                Shots.RemoveAll(delegate(PkShot s) { return s.Owner == f; });
                GiveNests();
            }
        }

        private static float Less(float v, float dt) { return Math.Max(0f, v - dt); }

        private void RunTimers(PkFighter f, float dt)
        {
            for (int i = 0; i < f.Cooldown.Length; i++) f.Cooldown[i] = Less(f.Cooldown[i], dt);
            f.CastLeft = Less(f.CastLeft, dt);
            f.FlashLeft = Less(f.FlashLeft, dt);
            f.NirvanaLeft = Less(f.NirvanaLeft, dt);
            f.StunLeft = Less(f.StunLeft, dt);
            f.SlowLeft = Less(f.SlowLeft, dt);
            f.HasteLeft = Less(f.HasteLeft, dt);
            f.RootLeft = Less(f.RootLeft, dt);
            f.RootSafe = Less(f.RootSafe, dt);
            f.BurnLeft = Less(f.BurnLeft, dt);
            f.SafeLeft = Less(f.SafeLeft, dt);
            f.NestWait = Less(f.NestWait, dt);
            f.MirrorLeft = Less(f.MirrorLeft, dt);
            f.MirrorKnown = Less(f.MirrorKnown, dt);
            RunCombo(f, dt);
            RunHidden(f, dt);
            f.ShieldLeft = Less(f.ShieldLeft, dt);
            if (f.ShieldLeft <= 0f && (OnDesktop || !f.IsRemote)) f.Shield = 0f;
            if (f.IsRemote && f.TossLeft > 0f)
            {
                f.TossLeft = Less(f.TossLeft, dt);
                if (f.TossLeft <= 0f && f.Alive && Thrown != null) Thrown(f, true);
            }
            if (f.IsRemote && f.VolleysLeft > 0)
            {
                f.VolleyIn -= dt;
                if (f.VolleyIn < -1.5f) f.VolleysLeft = 0;      // the message about the next one got lost
            }
            if (!f.IsRemote && f.Alive) f.Mana = Math.Min(f.MaxMana, f.Mana + f.MaxMana * SkillBook.ManaRegen * dt);
            if (f.RespawnLeft <= 0f || OnDesktop) return;
            f.RespawnLeft = Less(f.RespawnLeft, dt);
            if (f.RespawnLeft > 0f || f.IsRemote) return;
            Revive(f);
            Say(f, "★ HỒI SINH!", Color.FromArgb(110, 255, 185), true);
        }

        // Fit again, at its own nest.
        private void Revive(PkFighter f)
        {
            f.MaxHp = SkillBook.HpAt(f.Star, f.Level);
            f.MaxMana = SkillBook.ManaOf(f.Star);
            f.Hp = f.MaxHp;
            f.Mana = f.MaxMana;
            f.RespawnLeft = f.VX = f.VY = 0f;
            Drop(f);
            f.SafeLeft = SafeSeconds;
            PointF at = Keep(f.NestX, f.NestY);
            f.X = f.GoalX = at.X;
            f.Y = f.GoalY = at.Y;
            f.AimX = Width * 0.5f;
            f.AimY = f.Y;
            f.MouthX = float.NaN;
        }

        // Whatever it was doing and whatever had been done to it is over.
        private static void Drop(PkFighter f)
        {
            f.Owed = f.StunLeft = f.SlowLeft = f.HasteLeft = f.DashLeft = f.KickLeft = f.TossLeft = f.Shield = f.ShieldLeft = f.RootLeft = f.RootSafe = f.BurnLeft = f.RestLeft = f.MirrorLeft = f.MirrorKnown = f.StandLeft = f.HiddenLeft = 0f;
            f.VolleysLeft = 0;
            f.GoingHome = f.Firing = false;
            EndBeam(f);
            EndTrail(f);
            BreakLap(f);
            EndCombo(f);
            EndWhirl(f);
        }

        private static void EndBeam(PkFighter f)
        {
            if (f.Beam == null) return;
            f.Beam.Done = true;
            f.Beam = null;
        }

        private void RunVolleys(PkFighter f, float dt)
        {
            if (f.VolleysLeft <= 0) return;
            if (!f.Alive || f.StunLeft > 0f) { f.VolleysLeft = 0; return; }
            f.VolleyIn -= dt;
            if (f.VolleyIn > 0f) return;
            f.VolleysLeft--;
            f.VolleyIn += f.Skill(f.VolleySlot).VolleyGap;
            PointF from = f.Mouth, aim = new PointF(f.AimX, f.AimY);
            Launch(f, f.VolleySlot, from, aim, false, null, f.Size);
            if (f.IsMe) TellSkill(OnDesktop ? "SKV" : "PKV", f.VolleySlot, from, aim, null);
        }

        // Steered by the cursor it looks at it; while it pours out fire it looks along the fire.
        private static void LookAhead(PkFighter f)
        {
            if (!f.Alive || f.GoingHome || f.Resting || f.Lap != null || f.StandLeft > 0f) return;
            if (f.Beam != null) f.Facing = Math.Cos(f.Beam.Angle) >= 0.0 ? 1f : -1f;
            else if (Math.Abs(f.AimX - f.X) > (f.Firing ? 12f : 60f)) f.Facing = f.AimX > f.X ? 1f : -1f;
        }

        // Up into the air and down again to where it was, as somebody who is thrown up falls. The rest of the way of one frame.
        private bool RunToss(PkFighter f, float dt)
        {
            if (f.TossLeft <= 0f || !f.Alive)
            {
                // Has just come down: one frame without any speed, or it would slide on.
                bool landed = f.TossFull > 0f && f.Alive;
                f.TossFull = 0f;
                if (landed) f.KickVX = f.KickVY = 0f;
                if (landed && Thrown != null) Thrown(f, true);
                return landed;
            }
            float t = Math.Min(dt, f.TossLeft), middle = 1f - (f.TossLeft - t * 0.5f) / f.TossFull;
            f.TossLeft -= t;
            f.KickVX = 0f;
            f.KickVY = -4f * f.TossHigh / f.TossFull * (1f - 2f * middle) * t / Math.Max(0.0001f, dt);
            return true;
        }

        private void Move(PkFighter f, float dt)
        {
            if (RunToss(f, dt))
            {
                f.Y += f.KickVY * dt;
                f.VX = 0f;
                f.VY = f.TossLeft > 0f ? f.KickVY : 0f;
            }
            else if (f.DashLeft > 0f && f.Alive)
            {
                float t = Math.Min(dt, f.DashLeft);
                f.X += f.DashVX * t;
                f.Y += f.DashVY * t;
                f.DashLeft -= t;
                f.VX = f.DashVX * 0.25f;
                f.VY = f.DashVY * 0.25f;
                if (f.DashLeft <= 0f) { f.GoalX = f.X; f.GoalY = f.Y; }
            }
            else
            {
                float wantX = 0f, wantY = 0f;
                if (f.Alive && f.StunLeft <= 0f && f.RootLeft <= 0f && f.Beam == null && f.StandLeft <= 0f)
                {
                    float dx = f.GoalX - f.X, dy = f.GoalY - f.Y, far = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (far > 4f)
                    {
                        float speed = WalkSpeed * (f.SlowLeft > 0f ? 1f - f.SlowBy : 1f) * (f.HasteLeft > 0f ? 1f + f.HasteBy : 1f);
                        speed = Math.Min(speed, far * 6f);
                        wantX = dx / far * speed;
                        wantY = dy / far * speed;
                    }
                }
                float ease = 1f - (float)Math.Exp((f.RootLeft > 0f || f.StandLeft > 0f ? -18f : -10f) * dt);
                f.VX += (wantX - f.VX) * ease;
                f.VY += (wantY - f.VY) * ease;
                f.X += f.VX * dt;
                f.Y += f.VY * dt;
                if (f.Alive && f.Beam != null) f.Facing = Math.Cos(f.Beam.Angle) >= 0.0 ? 1f : -1f;
                else if (f.StandLeft > 0f) { }      // looks where it strikes
                else if (f.Alive && (f.Firing || f.IsMe && !f.GoingHome && !f.Resting))
                {
                    if (Math.Abs(f.AimX - f.X) > (f.Firing ? 12f : 60f)) f.Facing = f.AimX > f.X ? 1f : -1f;
                }
                else if (f.CastLeft <= 0f && Math.Abs(f.VX) > 40f) f.Facing = f.VX > 0f ? 1f : -1f;
            }
            PointF at = Keep(f.X, f.Y);
            f.X = at.X;
            f.Y = at.Y;
        }

        // A friend's mascot between two reports.
        private void Glide(PkFighter f, float dt)
        {
            PointF at = Keep(f.GoalX + f.VX * dt * 0.6f, f.GoalY + f.VY * dt * 0.6f);
            f.GoalX = at.X;
            f.GoalY = at.Y;
            float ease = 1f - (float)Math.Exp(-15f * dt);
            f.X += (f.GoalX - f.X) * ease;
            f.Y += (f.GoalY - f.Y) * ease;
        }

        // ------------------------------------------------------------ nest

        private void RunNest(PkFighter f, float dt)
        {
            if (f.GoingHome && f.Alive)
            {
                bool there = f.AtNest || _state.NestHidden;     // without a nest on the desktop it rests where it is
                if (!OnDesktop)
                {
                    PointF at = Keep(f.NestX, f.NestY);
                    f.GoalX = at.X;
                    f.GoalY = at.Y;
                    float dx = f.X - f.GoalX, dy = f.Y - f.GoalY;
                    there = dx * dx + dy * dy < 30f * 30f;
                }
                if (there)
                {
                    f.GoingHome = false;
                    f.RestLeft = RestSeconds;
                    f.NestWait = RestSeconds + NestCooldown;
                }
            }
            if (!f.Resting) return;
            f.RestLeft = Less(f.RestLeft, dt);
            f.SafeLeft = Math.Max(f.SafeLeft, 0.1f);
            if (OnDesktop) _room.LocalInvulnTimer = Math.Max(_room.LocalInvulnTimer, 0.1f);
            f.BurnLeft = 0f;
            f.Mana = Math.Min(f.MaxMana, f.Mana + f.MaxMana * SkillBook.NestMana * dt);
            _nestAccum += f.MaxHp * SkillBook.NestHeal * dt;
            int healed = (int)_nestAccum;
            _nestAccum -= healed;
            Heal(f, healed, false);
            if (f.Mana >= f.MaxMana && f.Hp >= f.MaxHp || !f.Alive) f.RestLeft = 0f;
            if (!f.Resting) f.NestWait = NestCooldown;
        }

        // Whoever attacks is no longer protected, neither by the nest nor by having just come back.
        private void BreakRest(PkFighter f)
        {
            if (f.Resting) { f.RestLeft = 0f; f.NestWait = NestCooldown; }
            f.SafeLeft = Math.Min(f.SafeLeft, 0f);
            if (OnDesktop) _room.LocalInvulnTimer = 0f;
        }

        // ------------------------------------------------------------ hits

        // The ordinary fire: costs nothing, reaches a short way, as in the battles on the desktop.
        private void Breathe(PkFighter f, float dt)
        {
            if (!f.Firing || !f.Alive || f.StunLeft > 0f || f.Beam != null || f.VolleysLeft > 0 || f.Whirl != null || f.Resting) { f.FireIn = 0f; return; }
            if (!f.IsRemote) BreakRest(f);
            f.FireIn += dt;
            if (f.FireIn < Tick) return;
            f.FireIn = Math.Min(f.FireIn - Tick, Tick);
            PointF m = f.Mouth;
            float dx = f.AimX - m.X, dy = f.AimY - m.Y, far = (float)Math.Sqrt(dx * dx + dy * dy), reach = BreathReach * f.Stats.BreathReachBonus;
            if (far < 1f) { dx = f.Facing; dy = 0f; far = 1f; }
            dx /= far;
            dy /= far;
            PkFighter nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < Fighters.Count; i++)
            {
                PkFighter o = Fighters[i];
                if (o == f || !o.Alive) continue;
                float ox = o.X - m.X, oy = o.Y - m.Y, along = ox * dx + oy * dy;
                if (along < -20f || along > reach + o.Body || Math.Abs(oy * dx - ox * dy) > 20f + Math.Max(0f, along) * 0.24f + o.Body) continue;
                if (f.Stats.HasSplash) Hurt(f, o, SkillBook.FirePower, 1f);
                else if (along < best) { best = along; nearest = o; }
                if (!o.IsRemote && o.SafeLeft <= 0f && f.Stats.SlowOnHit > 0.01f && o.SlowLeft < 1f) { o.SlowBy = 0.28f; o.SlowLeft = 1.4f; }
            }
            if (nearest != null) Hurt(f, nearest, SkillBook.FirePower, 1f);
        }

        private void StepShot(PkShot s, float dt)
        {
            if (s.Done) return;     // a ray that a key or a message has split since the last frame
            float x0 = s.X, y0 = s.Y;
            SkillShape shape = s.Skill.Shape;
            // Breast to breast the mouth is already past the other one: the first bit of the way starts inside the thrower.
            if (s.Age <= 0f && (shape == SkillShape.Bolt || shape == SkillShape.Net || shape == SkillShape.Fork && !s.Half)) { x0 = s.Owner.X; y0 = s.Owner.Y; }
            s.Age += dt;
            if (shape == SkillShape.Beam) { StepBeam(s, dt); return; }
            if (shape == SkillShape.Lock) { StepLock(s, dt); return; }
            if (shape == SkillShape.Orbit) { StepOrbit(s, dt); return; }
            if (shape == SkillShape.Trail) { StepTrail(s, dt); return; }
            if (shape == SkillShape.Lap) { StepLap(s); return; }
            if (shape == SkillShape.Herd) { StepHerd(s, dt); return; }
            if (shape == SkillShape.Swing) { StepSwing(s); return; }
            if (shape == SkillShape.Vanish) { StepDouble(s); return; }
            if (shape == SkillShape.Whirl) { StepWhirl(s, dt); return; }
            if (shape == SkillShape.Peach) { StepPeach(s); return; }
            if (shape == SkillShape.Blast)
            {
                if (s.Skill.Range <= 0f) { s.X = s.Owner.X; s.Y = s.Owner.Y; }
                if (s.Age < s.Life) return;
                s.Done = true;
                if (SkillLanded != null) SkillLanded(s, s.X, s.Y);
                Sweep(s, s.X, s.Y);
                return;
            }
            if (shape == SkillShape.Dash)
            {
                // The picture of a friend lags behind and would arrive when the dash is long over: the blow goes the way that was told.
                PointF at = s.Owner.IsRemote ? Keep(s.X + s.VX * Math.Min(dt, s.Life - s.Age + dt), s.Y + s.VY * Math.Min(dt, s.Life - s.Age + dt)) : new PointF(s.Owner.X, s.Owner.Y);
                s.X = at.X;
                s.Y = at.Y;
                Sweep(s, x0, y0);
                if (s.Age >= s.Life || !s.Owner.Alive) s.Done = true;
                return;
            }
            s.X += s.VX * dt;
            s.Y += s.VY * dt;
            bool over = s.Age >= s.Life || s.X < -80f || s.Y < -80f || s.X > Width + 80f || s.Y > Height + 80f;
            if (shape == SkillShape.Net)
            {
                // Opens where it was thrown to, or on the first one it touches.
                if (!over && !Touches(s, x0, y0)) return;
                // It does not even open over whoever sends it back.
                PkFighter back = Fighters.Find(delegate(PkFighter o) { return o.Alive && TurnsBack(s, o) && Near(s, o, x0, y0, s.Radius + o.Body); });
                if (back != null) { TurnBack(s, back); return; }
                s.Done = true;
                if (SkillLanded != null) SkillLanded(s, s.X, s.Y);
                Sweep(s, s.X, s.Y);
                return;
            }
            Sweep(s, x0, y0);
            bool hit = s.Done;
            if (over) s.Done = true;
            // At the end of its way it splits on every computer at the same time; where it hit somebody only the thrower knows for sure.
            if (s.Done && shape == SkillShape.Fork && !s.Half && !s.Returned) Split(s, hit);
        }

        // How far the ring of stars has opened: they wind outwards first, and fly off a little when they burn out.
        private static float Opened(PkShot s, float age)
        {
            float grow = Math.Max(0f, Math.Min(1f, age / 0.35f)), gone = 1f - StarPower(s, age);
            return 0.15f + 0.85f * grow * (2f - grow) + 0.22f * gone * gone;
        }

        // How brightly the stars still burn.
        public static float StarPower(PkShot s, float age) { return Math.Max(0f, Math.Min(1f, (s.Life - age) / 0.40f)); }

        // Where one of the circling stars is at an age of the skill.
        public static PointF StarAt(PkShot s, int star, float age)
        {
            float far = s.Range * Opened(s, age);
            double a = (star / (double)s.Skill.Count + age / s.Skill.Period) * Math.PI * 2.0;
            return new PointF(s.X + (float)Math.Cos(a) * far, s.Y + (float)Math.Sin(a) * far);
        }

        private void StepOrbit(PkShot s, float dt)
        {
            s.X = s.Owner.X;
            s.Y = s.Owner.Y;
            if (s.Age >= s.Life || !s.Owner.Alive || s.Owner.Resting) { s.Done = true; return; }
            // On their way out they spare whoever is close to the dragon, and burnt out they hurt nobody.
            if (Opened(s, s.Age) < 0.6f || StarPower(s, s.Age) < 0.3f) return;
            for (int i = 0; i < Fighters.Count; i++)
            {
                PkFighter f = Fighters[i];
                float due;
                if (f == s.Owner || !f.Alive || s.Due.TryGetValue(f, out due) && s.Age < due) continue;
                for (int star = 0; star < s.Skill.Count; star++)
                {
                    PointF was = StarAt(s, star, s.Age - dt), at = StarAt(s, star, s.Age);
                    if (!Near(f, was.X, was.Y, at.X, at.Y, s.Radius + f.Body)) continue;
                    // The same star is still touching it for a while; the next hit is that of the next star.
                    s.Due[f] = s.Age + 0.85f * s.Skill.Period / s.Skill.Count;
                    Strike(s, f);
                    if (SkillLanded != null) SkillLanded(s, (at.X + f.X) * 0.5f, (at.Y + f.Y) * 0.5f);
                    break;
                }
            }
        }

        // First it stands still and takes aim, then the shot follows its target until it gets there. Nobody else is hit.
        private void StepLock(PkShot s, float dt)
        {
            PkFighter f = s.Owner;
            if (s.Target != null && (!s.Target.Alive || !Fighters.Contains(s.Target))) s.Target = null;     // goes on to where that one was
            if (s.Target != null) { s.AimX = s.Target.X; s.AimY = s.Target.Y; }
            if (!s.Flying)
            {
                if (f.Beam != s) { s.Done = true; return; }
                if (!f.Alive || f.StunLeft > 0f || s.Target == null) { EndBeam(f); return; }
                PointF m = f.Mouth;
                s.X = m.X;
                s.Y = m.Y;
                s.Angle = (float)Math.Atan2(s.AimY - s.Y, s.AimX - s.X);
                if (s.Age < s.Skill.Delay) return;
                s.Flying = true;
                f.Beam = null;
                f.CastLeft = 0.45f;
                f.AimX = s.AimX;
                f.AimY = s.AimY;
                if (Released != null) Released(s);
                return;
            }
            float dx = s.AimX - s.X, dy = s.AimY - s.Y, far = (float)Math.Sqrt(dx * dx + dy * dy), step = s.Skill.Speed * dt;
            if (far > step + 30f && s.Age < s.Life)
            {
                s.Angle = (float)Math.Atan2(dy, dx);
                s.X += dx / far * step;
                s.Y += dy / far * step;
                return;
            }
            s.X = s.AimX;
            s.Y = s.AimY;
            if (s.Target != null && TurnsBack(s, s.Target)) { TurnBack(s, s.Target); return; }
            s.Done = true;
            if (SkillLanded != null) SkillLanded(s, s.X, s.Y);
            if (s.Target != null) Strike(s, s.Target);
        }

        private void StepBeam(PkShot s, float dt)
        {
            PkFighter f = s.Owner;
            if (f.Beam != s) { s.Done = true; return; }
            PointF m = f.Mouth;
            s.X = m.X;
            s.Y = m.Y;
            if (s.Age >= s.Life || !f.Alive || f.StunLeft > 0f) { EndBeam(f); return; }

            // While it gathers strength it follows the cursor well, once the fire pours out only slowly.
            float want = (float)Math.Atan2(f.AimY - s.Y, f.AimX - s.X), turn = want - s.Angle;
            while (turn > Math.PI) turn -= (float)(Math.PI * 2.0);
            while (turn < -Math.PI) turn += (float)(Math.PI * 2.0);
            float most = s.Skill.Turn * (s.Pouring && !f.IsRemote ? 1f : 6f) * (float)Math.PI / 180f * dt;
            s.Angle += Math.Max(-most, Math.Min(most, turn));
            if (!s.Pouring) return;

            s.TickIn -= dt;
            if (s.TickIn > 0f) return;
            s.TickIn += Tick;
            float dx = (float)Math.Cos(s.Angle), dy = (float)Math.Sin(s.Angle);
            for (int i = 0; i < Fighters.Count; i++)
            {
                PkFighter o = Fighters[i];
                if (o == f || !o.Alive) continue;
                float ox = o.X - s.X, oy = o.Y - s.Y, along = ox * dx + oy * dy;
                bool within = along > -20f && along < s.Range + o.Body * 0.5f && Math.Abs(oy * dx - ox * dy) < s.Radius + o.Body * 0.8f;
                // Breast to breast the mouth is already past the other one: the fire takes hold all the same.
                bool touching = (o.X - f.X) * (o.X - f.X) + (o.Y - f.Y) * (o.Y - f.Y) < (o.Body + 20f) * (o.Body + 20f);
                if (!within && !touching) continue;
                if (o.MirrorLeft > 0f) { Rebound(s, o); continue; }
                Hurt(f, o, s.Skill.PowerPerHit, s.Skill.AgainstShield);
                if (SkillLanded != null) SkillLanded(s, o.X, o.Y);
            }
        }

        // How near the way of the shot from (x0, y0) to where it is now leads past a mascot.
        private static bool Near(PkShot s, PkFighter f, float x0, float y0, float reach) { return Near(f, x0, y0, s.X, s.Y, reach); }

        private static bool Near(PkFighter f, float x0, float y0, float x1, float y1, float reach)
        {
            float ex = x1 - x0, ey = y1 - y0, len = ex * ex + ey * ey;
            float t = len < 0.01f ? 0f : Math.Max(0f, Math.Min(1f, ((f.X - x0) * ex + (f.Y - y0) * ey) / len));
            float dx = f.X - (x0 + ex * t), dy = f.Y - (y0 + ey * t);
            return dx * dx + dy * dy <= reach * reach;
        }

        private bool Touches(PkShot s, float x0, float y0)
        {
            foreach (PkFighter f in Fighters)
                if (f != s.Owner && f.Alive && Near(s, f, x0, y0, f.Body)) return true;
            return false;
        }

        // Everybody the shot touches between (x0, y0) and where it is now.
        private void Sweep(PkShot s, float x0, float y0)
        {
            bool single = s.Skill.Shape == SkillShape.Bolt && !s.Skill.Pierce || s.Skill.Shape == SkillShape.Fork;
            bool wide = s.Skill.Shape == SkillShape.Blast || s.Skill.Shape == SkillShape.Net || s.Skill.Shape == SkillShape.Lap || s.Skill.Shape == SkillShape.Vanish || s.Skill.Shape == SkillShape.Peach;
            for (int i = 0; i < Fighters.Count; i++)
            {
                PkFighter f = Fighters[i];
                if (f == s.Owner || !f.Alive || s.Struck.Contains(f) || !Near(s, f, x0, y0, s.Radius + f.Body)) continue;
                if (TurnsBack(s, f)) { TurnBack(s, f); return; }
                s.Struck.Add(f);
                Strike(s, f);
                if (wide) continue;
                if (SkillLanded != null) SkillLanded(s, f.X, f.Y);
                if (single) { s.Done = true; return; }
            }
        }

        // strong: with everything that goes with it. A blow of the staff throws up only those it strikes in the right place.
        private void Strike(PkShot s, PkFighter f, bool strong = true)
        {
            PkFighter by = s.Owner;
            MascotSkill skill = s.Skill;
            bool guarded = f.Shield > 0f;
            Hurt(by, f, skill.PowerPerHit, skill.AgainstShield, s.Origin.MaxHp);
            if (f.SafeLeft > 0f || !f.Alive) return;
            if (strong && skill.Toss > 0f && (!f.IsRemote || !f.Outdated && (!OnDesktop || _room.PvpEnabled))) Toss(f, s);
            if (f.IsRemote) return;

            if (strong && skill.Stun > 0f) { f.StunLeft = Math.Max(f.StunLeft, skill.Stun); f.DashLeft = 0f; }
            if (skill.Root > 0f)
            {
                if (guarded) Say(f, "KHIÊN CHẶN TRÓI!", Color.FromArgb(150, 225, 255), false);
                else if (f.RootSafe > 0f) Say(f, "MIỄN TRÓI", Color.FromArgb(200, 210, 230), false);
                else
                {
                    f.RootLeft = skill.Root;
                    f.RootSafe = skill.Root + RootBreak;
                    f.DashLeft = 0f;
                    Say(f, "TRÓI CHÂN!", Color.FromArgb(255, 170, 60), false);
                }
            }
            if (skill.SlowFor > 0f) { f.SlowBy = skill.Slow; f.SlowLeft = skill.SlowFor; }
            if (skill.Burn > 0f)
            {
                f.BurnLeft = skill.BurnFor;
                f.BurnIn = 0.25f;
                f.BurnTick = skill.Burn * 0.25f / Math.Max(0.25f, skill.BurnFor);
                f.BurnBy = by;
            }
            if (skill.Push > 0f)
            {
                float dx = f.X - by.X, dy = f.Y - by.Y, far = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
                if (skill.Shape == SkillShape.Herd) { dx = (float)Math.Cos(s.Angle); dy = (float)Math.Sin(s.Angle); far = 1f; }     // carried along
                f.VX += dx / far * skill.Push * 10f;
                f.VY += dy / far * skill.Push * 10f;
                f.KickLeft = 0.15f;
                if (f.IsMe) _stayX = float.NaN;
                f.KickVX = dx / far * skill.Push / 0.15f;
                f.KickVY = dy / far * skill.Push / 0.15f;
            }
        }

        // A friend's own computer makes it fly; here it only shows at once that it has been thrown up.
        private void Toss(PkFighter f, PkShot by)
        {
            f.TossLeft = f.TossFull = Math.Max(0.2f, by.Skill.Stun);
            f.TossHigh = by.Skill.Toss;
            f.TossX = f.X;
            f.TossY = f.Y;
            f.TossBy = by;
            if (f.IsMe) _stayX = float.NaN;
            Say(f, "HẤT TUNG!", Color.FromArgb(255, 206, 96), false);
            if (Thrown != null) Thrown(f, false);
        }

        private void RunBurn(PkFighter f, float dt)
        {
            if (f.BurnLeft <= 0f || !f.Alive || f.BurnBy == null) return;
            f.BurnIn -= dt;
            if (f.BurnIn > 0f) return;
            f.BurnIn += 0.25f;
            Hurt(f.BurnBy, f, f.BurnTick, 1f);
        }

        // share: of the attacker's own full health. Armour does not change it, so between equals a skill always takes what
        // its description says. fullHp: when it was somebody else who gave the blow its strength.
        private void Hurt(PkFighter by, PkFighter f, float share, float againstShield, float fullHp = 0f)
        {
            if (f.SafeLeft > 0f || !f.Alive || share <= 0f || OnDesktop && !_room.PvpEnabled) return;
            if (f.Outdated)
            {
                if (by.IsMe) Say(f, "Bạn này chưa cập nhật app", Color.FromArgb(214, 214, 226), false);
                return;
            }
            f.Owed += (fullHp > 0f ? fullHp : by.MaxHp) * share;
            int damage = (int)(f.Owed + 0.01f);
            f.Owed -= damage;
            if (!by.IsRemote && by.Alive && by.Stats.LifeSteal > 0.01f) Heal(by, (int)Math.Round(damage * by.Stats.LifeSteal), false);
            if (f.IsRemote)
            {
                // Its own computer does the rest and reports the health that is left. In the room the attacker sees at once what it did.
                if (!OnDesktop) return;
                RemoteDragonPeer peer;
                if (_room.Peers.TryGetValue(f.Uid, out peer)) peer.HitFlashTimer = 0.16f;
                if (by.IsMe) Wound(f, damage, false, f.Shield > 0f);
                return;
            }

            f.FlashLeft = 0.18f;
            damage = OnShield(f, damage, againstShield);
            if (damage <= 0) return;
            Wound(f, damage, false, false);
            if (OnDesktop) { _room.TakeSkillHit(by.Uid, damage); f.Hp = _room.LocalHp; return; }
            f.Hp = Math.Max(0, f.Hp - damage);
            if (f.Hp == 0) Fall(f, by);
        }

        // Ordinary fire of the room battle is caught by the shield as well.
        private int OnShield(int damage) { return OnShield(Me, damage, 1f); }

        // How much of the damage gets through.
        private int OnShield(PkFighter f, int damage, float againstShield)
        {
            if (f.Shield <= 0f) return damage;
            float onShield = damage * againstShield;
            if (onShield < f.Shield) { f.Shield -= onShield; Wound(f, (int)onShield, false, true); return 0; }
            Wound(f, (int)f.Shield, false, true);
            damage = (int)((onShield - f.Shield) / againstShield);
            f.Shield = f.ShieldLeft = 0f;
            Say(f, "VỠ KHIÊN!", Color.FromArgb(150, 225, 255), true);
            return damage;
        }

        private void Heal(PkFighter f, int amount, bool tell)
        {
            if (!f.Alive || amount <= 0) return;
            f.Hp = Math.Min(f.MaxHp, f.Hp + amount);
            if (OnDesktop) _room.LocalHp = Math.Max(_room.LocalHp, f.Hp);
            if (tell) Say(f, "+" + amount.ToString("N0"), Color.FromArgb(120, 255, 160), false);
        }

        private void Fall(PkFighter f, PkFighter by)
        {
            // The phoenix rises from its ashes, as it does in the room battles.
            if (f.Stats.NirvanaHealRatio > 0.01f && f.NirvanaLeft <= 0f)
            {
                f.Hp = Math.Max(1, (int)Math.Round(f.MaxHp * f.Stats.NirvanaHealRatio));
                f.NirvanaLeft = f.Stats.NirvanaCooldownSec;
                f.SafeLeft = 2.5f;
                f.BurnLeft = f.RootLeft = 0f;
                Say(f, "★ NIẾT BÀN +" + f.Hp.ToString("N0") + " HP!", Color.FromArgb(255, 226, 85), true);
                return;
            }
            f.Deaths++;
            f.RespawnLeft = DragonRoomManager.RespawnAfter(f.Deaths);
            Drop(f);
            Say(f, "GỤC NGÃ!", Color.FromArgb(255, 120, 90), true);
            if (!by.IsRemote) by.Kills++;
            else if (f.IsMe) _room.SendArenaPacket("PKK|" + _state.PlayerUid + "|" + Guid.NewGuid().ToString("N").Substring(0, 8) + "|" + by.Uid);
        }

        private void Wound(PkFighter f, int damage, bool crit, bool onShield)
        {
            if (Wounded != null && damage > 0) Wounded(f, damage, crit, onShield);
        }

        private void Say(PkFighter f, string text, Color color, bool big)
        {
            if (Said != null) Said(f, text, color, big);
        }

        // The nearest place where a mascot may be.
        private PointF Keep(float x, float y)
        {
            if (Place == PkPlace.Stage) return PkStage.Keep(x, y);
            return new PointF(Math.Max(Margin, Math.Min(Width - Margin, x)), Math.Max(Margin, Math.Min(Height - Margin, y)));
        }

        // ------------------------------------------------------------ friends
        // In the room battle: SKC a skill was cast, SKV its next volley, SKF its key was pressed again (the ray splits, the trail
        // of fire ends), SKR a shot was sent back. In the big arena: PKS state (18 a second), PKC, PKV, PKF and PKR the same as
        // those four, PKK "you beat me", PKB left the arena. Older versions of the app do not know these and skip them.

        private const int FlagFiring = 1, FlagResting = 2, FlagBeam = 4, FlagTrail = 8, FlagHidden = 16;
        private const float NoHome = -9999f;

        private void TellFriends()
        {
            if (_room.Peers.Count == 0) return;
            int flags = (Me.Firing ? FlagFiring : 0) | (Me.Resting ? FlagResting : 0) | (Me.Beam != null ? FlagBeam : 0) | (Me.Trail != null ? FlagTrail : 0) | (Me.HiddenLeft > 0f ? FlagHidden : 0);
            float aimX = Me.AimX, aimY = Me.AimY;
            if (Me.Beam != null)
            {
                aimX = Me.Beam.X + (float)Math.Cos(Me.Beam.Angle) * 600f;
                aimY = Me.Beam.Y + (float)Math.Sin(Me.Beam.Angle) * 600f;
            }
            _room.SendArenaPacket(string.Format(CultureInfo.InvariantCulture,
                "PKS|{0}|{1:F0}|{2:F0}|{3:F0}|{4:F0}|{5:F0}|{6}|{7:F0}|{8:F1}|{9:F1}|{10:F1}|{11:F0}|{12}|{13}|{14:F0}|{15:F0}|{16:F0}|{17}|{18:F1}|{19:F1}|{20:F0}|{21:F0}|{22}",
                _state.PlayerUid, Me.X, Me.Y, Me.VX, Me.VY, Me.Facing, Me.Hp, Me.Shield, Me.RespawnLeft, Me.SafeLeft, Me.StunLeft, Me.NirvanaLeft, Me.Kills, Me.Deaths,
                Me.Mana, aimX, aimY, flags, Me.RootLeft, Me.BurnLeft, NoHome, 0f, (int)Place));
        }

        private void OnPacket(RemoteDragonPeer peer, string[] p)
        {
            if (!IsOpen) return;
            PkFighter f = Fighters.Find(delegate(PkFighter o) { return o.Uid == peer.Uid; });
            if (OnDesktop)
            {
                if (f == null || !_room.PvpEnabled || _room.InArena) return;
                if (p[0] == "SKC" || p[0] == "SKV") ReadSkill(f, p);
                else if (p[0] == "SKF") ReadSplit(f, p);
                else if (p[0] == "SKR") ReadBack(f, p);
                return;
            }
            if (p[0] == "PKS") ReadState(peer, f, p);
            else if ((p[0] == "PKC" || p[0] == "PKV") && f != null) ReadSkill(f, p);
            else if (p[0] == "PKF" && f != null) ReadSplit(f, p);
            else if (p[0] == "PKR" && f != null) ReadBack(f, p);
            else if (p[0] == "PKK" && p.Length >= 4 && p[3] == _state.PlayerUid)
            {
                Me.Kills++;
                Say(Me, "★ HẠ GỤC " + peer.Nickname + "!", Color.FromArgb(255, 226, 85), true);
            }
        }

        private void ReadState(RemoteDragonPeer peer, PkFighter f, string[] p)
        {
            float[] v;
            if (!Numbers(p, 2, 22, out v)) return;
            if ((int)v[21] != (int)Place)
            {
                if (f == null) return;
                Fighters.Remove(f);
                Shots.RemoveAll(delegate(PkShot s) { return s.Owner == f; });
                GiveNests();
                return;
            }
            PointF goal = Keep(v[0], v[1]);
            if (f == null)
            {
                f = new PkFighter { Uid = peer.Uid, IsRemote = true, X = goal.X, Y = goal.Y, Hp = 0 };
                Refresh(f, peer);
                Fighters.Add(f);
                GiveNests();
            }
            bool wasAlive = f.Alive;
            int hp = (int)Math.Max(0f, Math.Min(f.MaxHp, v[5]));
            f.GoalX = goal.X;
            f.GoalY = goal.Y;
            f.VX = Math.Max(-2500f, Math.Min(2500f, v[2]));
            f.VY = Math.Max(-2500f, Math.Min(2500f, v[3]));
            if (f.CastLeft <= 0f) f.Facing = v[4] >= 0f ? 1f : -1f;
            ShowShield(f, v[6]);
            f.RespawnLeft = Math.Max(0f, v[7]);
            f.SafeLeft = Math.Max(0f, Math.Min(5f, v[8]));
            f.StunLeft = Math.Max(0f, v[9]);
            f.NirvanaLeft = Math.Max(0f, v[10]);
            f.Kills = (int)Math.Max(0f, v[11]);
            f.Deaths = (int)Math.Max(0f, v[12]);
            f.Mana = Math.Max(0f, Math.Min(f.MaxMana, v[13]));
            f.AimX = Math.Max(-1200f, Math.Min(Width + 1200f, v[14]));
            f.AimY = Math.Max(-1200f, Math.Min(Height + 1200f, v[15]));
            int flags = (int)v[16];
            f.Firing = (flags & FlagFiring) != 0;
            f.RestLeft = (flags & FlagResting) != 0 ? 1f : 0f;
            if (f.Beam != null && HasStopped(f.Beam) && (flags & FlagBeam) == 0) EndBeam(f);
            f.RootLeft = Math.Max(0f, v[17]);
            f.BurnLeft = Math.Max(0f, v[18]);
            if (wasAlive && hp < f.Hp)
            {
                f.FlashLeft = 0.18f;
                Wound(f, f.Hp - hp, false, false);
            }
            f.Hp = hp;
            SeeTrail(f, (flags & FlagTrail) != 0);
            SeeHidden(f, (flags & FlagHidden) != 0);
            if (wasAlive && !f.Alive) { EndBeam(f); EndTrail(f); EndWhirl(f); Say(f, "GỤC NGÃ!", Color.FromArgb(255, 120, 90), true); }
            if (!wasAlive && f.Alive) { f.X = f.GoalX; f.Y = f.GoalY; }
        }

        private void ReadSkill(PkFighter f, string[] p)
        {
            float[] v;
            if (!Numbers(p, 3, 5, out v)) return;
            int slot = (int)v[0];
            if (slot < 0 || slot >= SkillBook.Slots || !f.Alive || !f.Unlocked(slot)) return;
            bool first = p[0] == "PKC" || p[0] == "SKC";
            MascotSkill skill = f.Skill(slot);
            int step = 0;
            if (skill.Shape == SkillShape.Combo)
            {
                float[] blow;
                if (Numbers(p, 10, 1, out blow)) step = (int)Math.Max(0f, Math.Min(skill.Steps.Length - 1f, blow[0]));
                if (!first || !MayStrike(f, slot, skill, step)) return;
            }
            else if (first)
            {
                // Messages may arrive a little closer together than they were sent, but not much.
                if (f.Cooldown[slot] > Math.Min(0.5f, f.Skill(slot).Cooldown * 0.25f)) return;
            }
            else
            {
                if (f.VolleysLeft <= 0 || f.VolleySlot != slot) return;
                f.VolleysLeft--;
                f.VolleyIn = f.Skill(slot).VolleyGap;
            }
            PointF from = new PointF(v[1], v[2]);
            if (Math.Abs(from.X - f.X) > 320f || Math.Abs(from.Y - f.Y) > 320f) from = new PointF(f.X, f.Y);
            PkFighter target = p.Length > 8 ? Fighters.Find(delegate(PkFighter o) { return o != f && o.Uid == p[8]; }) : null;
            float size = f.Size;
            float[] told;
            if (Numbers(p, 9, 1, out told)) size = Math.Max(LeastSize, Math.Min(MostSize, told[0]));      // older versions do not tell it
            Launch(f, slot, from, new PointF(v[3], v[4]), first, target, size, step);
        }

        // The ray of a friend has split, at that place. Nothing to do if it has already done so here. Or it has switched its trail off.
        private void ReadSplit(PkFighter f, string[] p)
        {
            float[] v;
            if (!Numbers(p, 3, 5, out v)) return;
            if (f.Trail != null && f.Trail.Slot == (int)v[0]) { EndTrail(f); return; }
            PkShot s = RayOf(f);
            if (s == null) return;
            if (Math.Abs(v[1] - s.X) < 400f && Math.Abs(v[2] - s.Y) < 400f)
            {
                // This may come right behind the cast: whoever is on the bit of its way that has not been flown here is hit all the same.
                float x0 = s.Age <= 0f ? f.X : s.X, y0 = s.Age <= 0f ? f.Y : s.Y;
                s.X = v[1];
                s.Y = v[2];
                Sweep(s, x0, y0);
                if (s.Returned) return;
            }
            Split(s, false);
        }

        private static bool Numbers(string[] p, int first, int count, out float[] values)
        {
            values = new float[count];
            if (p.Length < first + count) return false;
            for (int i = 0; i < count; i++)
            {
                if (!float.TryParse(p[first + i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i])
                    || float.IsNaN(values[i]) || float.IsInfinity(values[i])) return false;
            }
            return true;
        }
    }
}
