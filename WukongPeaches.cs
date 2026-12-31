using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // THE PEACHES OF NGỘ KHÔNG: he throws three of them in a row across the way he looks. A moment later they
    // are traps: whoever walks into one makes it burst and is tied by its roots. If nobody does, they wither away without harm.
    // First the rules, then the pictures.
    // =========================================================================

    internal sealed partial class PkArena
    {
        public const float PeachFlight = 0.30f;     // from the key until they lie on the ground
        public const float PeachWither = 0.45f;     // how long one takes to vanish that nobody has walked into

        // Where they come to lie: the middle one where the cursor is, the others beside it.
        public PointF[] PeachRow(MascotSkill skill, float size, PointF from, float dx, float dy, float far)
        {
            float at = Math.Max(100f, Math.Min(skill.RangeAt(size), far)), gap = skill.Gap * size, moveX = 0f, moveY = 0f;
            PointF[] row = new PointF[skill.Count];
            for (int i = 0; i < row.Length; i++)
            {
                float off = (i - (row.Length - 1) * 0.5f) * gap;
                row[i] = new PointF(from.X + dx * at - dy * off, from.Y + dy * at + dx * off);
                // At the edge the whole row moves in, or two of them would end up on the same spot.
                PointF kept = Keep(row[i].X, row[i].Y);
                if (Math.Abs(kept.X - row[i].X) > Math.Abs(moveX)) moveX = kept.X - row[i].X;
                if (Math.Abs(kept.Y - row[i].Y) > Math.Abs(moveY)) moveY = kept.Y - row[i].Y;
            }
            for (int i = 0; i < row.Length; i++) row[i] = Keep(row[i].X + moveX, row[i].Y + moveY);
            return row;
        }

        private void ThrowPeaches(PkFighter f, int slot, MascotSkill skill, PointF from, float dx, float dy, float far, float size)
        {
            List<PkFighter> struck = null;
            foreach (PointF at in PeachRow(skill, size, from, dx, dy, far))
            {
                PkShot s = AddShot(f, slot, skill, at.X, at.Y, PeachFlight + skill.Delay + skill.Hold + PeachWither, size);
                s.Lead = PeachFlight;
                s.AimX = from.X;
                s.AimY = from.Y;
                s.Angle = (float)Math.Atan2(dy, dx);
                s.Side = dx >= 0f ? 1 : -1;
                if (struck == null) struck = s.Struck; else s.Struck = struck;      // one of them is enough for anybody
            }
        }

        // From then on it bursts as soon as somebody touches its ring,
        public static float RipeAt(PkShot s) { return s.Lead + s.Skill.Delay; }

        // until then.
        public static float WithersAt(PkShot s) { return s.Life - PeachWither; }

        private void StepPeach(PkShot s)
        {
            if (s.Age < RipeAt(s)) return;
            if (s.Age >= WithersAt(s)) { s.Done = s.Age >= s.Life; return; }
            if (!Fighters.Exists(delegate(PkFighter f) { return f != s.Owner && f.Alive && f.SafeLeft <= 0f && Near(s, f, s.X, s.Y, s.Radius + f.Body); })) return;
            s.Done = true;
            if (SkillLanded != null) SkillLanded(s, s.X, s.Y);
            Sweep(s, s.X, s.Y);
        }
    }

    // =========================================================================
    // WHAT THEY ARE MADE OF, in units of the arena
    // =========================================================================
    internal static class PeachArt
    {
        public const float Loop = 84f;              // how far the roots lie around somebody they have tied

        private static readonly object _gate = new object();
        private static GearMesh _fruit, _petal, _drop, _sprout, _bonds;

        private static float Sin(double a) { return (float)Math.Sin(a); }
        private static float Cos(double a) { return (float)Math.Cos(a); }

        private static GearMesh Once(ref GearMesh slot, Func<GearMesh> make)
        {
            lock (_gate) return slot ?? (slot = make());
        }

        public static GearMesh Fruit { get { return Once(ref _fruit, MakeFruit); } }
        public static GearMesh Petal { get { return Once(ref _petal, MakePetal); } }
        public static GearMesh Drop { get { return Once(ref _drop, delegate { return new GearMesh().Ball(GearMat.Peach, new V3(), 5f); }); } }
        public static GearMesh Sprout { get { return Once(ref _sprout, MakeSprout); } }
        public static GearMesh Bonds { get { return Once(ref _bonds, MakeBonds); } }

        // A peach of immortality: pointed at the top, with a furrow down its front, sitting on three leaves.
        private static GearMesh MakeFruit()
        {
            const float R = 27f;
            GearMesh m = new GearMesh();
            for (int i = 0; i < 3; i++)
            {
                double a = 0.5 + i * 2.1;
                V3 along = new V3(Cos(a), 0f, Sin(a));
                m.Blade(GearMat.Leaf, new V3(0f, -R * 0.74f, 0f), along + new V3(0f, -0.10f, 0f), along * 0.75f + new V3(0f, 0.65f, 0f), new V3(-along.Z, 0f, along.X), R * 1.75f, R * 0.46f, 1.6f);
            }
            m.Lump(GearMat.Peach, 30, 18, delegate(float s, float t)
            {
                // More corners near the furrow.
                double a = s * Math.PI * 2.0 - 0.6 * Math.Sin(s * Math.PI * 2.0), b = (t - 0.5) * Math.PI, side = Math.IEEERemainder(a, Math.PI * 2.0);
                float up = Sin(b), round = Cos(b), high = up > 0f ? up * (1f + 0.30f * up * up * up * up) : up * 0.88f;
                if (up > 0f) round *= 1f - 0.17f * up * up;
                round *= 1f - 0.17f * (float)Math.Exp(-side * side / 0.085) * Math.Min(1f, t * 3f) * (1f - 0.45f * t);
                return new V3(R * round * Cos(a), R * high, R * round * Sin(a));
            });
            return m;
        }

        // One petal of a peach blossom, a shallow bowl with a small notch at its end.
        private static GearMesh MakePetal()
        {
            return new GearMesh().Sheet(GearMat.Blossom, 4, 4, 0.3f, 0.3f, delegate(float s, float t)
            {
                float across = s * 2f - 1f, wide = 7.5f * (float)Math.Pow(Math.Max(0.0, Math.Sin(Math.PI * (0.10 + 0.76 * t))), 0.8);
                return new V3(across * wide, 16f * t - 8f - 2.4f * t * t * (1f - Math.Abs(across)), 3.2f * (across * across + (t - 0.5f) * (t - 0.5f) * 2f));
            });
        }

        // A root that shoots up and curls: ahead is where it bends to.
        private static GearMesh MakeSprout()
        {
            GearMesh m = new GearMesh();
            Func<float, V3> way = delegate(float s)
            {
                double a = s * s * 4.4;
                float r = 15f * (1f - 0.62f * s);
                return new V3(-16f + 8f * s + r * (1f - Cos(a)), 46f * Math.Min(1f, s * 1.45f) * (1f - 0.12f * s) + r * Sin(a) * 0.75f, 4f * Sin(s * 5.0));
            };
            m.Wire(GearMat.Vine, 18, 6, way, delegate(float s) { return 5.2f * (1f - 0.80f * s); });
            for (int i = 0; i < 2; i++) m.Blade(GearMat.Leaf, way(0.32f + 0.26f * i), new V3(-0.5f + i, 0.6f, 0.4f - 0.8f * i), new V3(-0.9f + 1.8f * i, -0.1f, 0f), new V3(0f, 0.3f, 1f), 20f, 6f, 1f);
            return m;
        }

        // Two roots around somebody, crossing each other, with leaves and blossoms on them.
        private static GearMesh MakeBonds()
        {
            GearMesh m = new GearMesh();
            for (int loop = 0; loop < 2; loop++)
            {
                double tilt = loop == 0 ? 0.42 : -0.42;
                float cos = Cos(tilt), sin = Sin(tilt), turn = loop * 1.3f;
                Func<float, V3> way = delegate(float s)
                {
                    double a = s * Math.PI * 2.0;
                    float r = Loop * (1f + 0.035f * Sin(a * 5.0 + turn)), x = r * Cos(a), y = 4.5f * Sin(a * 3.0 + turn);
                    return new V3(x * cos - y * sin, x * sin + y * cos, r * Sin(a));
                };
                m.Wire(GearMat.Vine, 60, 6, way, delegate(float s) { return 5.4f + 1.1f * Sin(s * 44f); });
                for (int i = 0; i < 9; i++)
                {
                    float at = (i + 0.35f * loop) / 9f, up = (i & 1) == 0 ? 1f : -1f;
                    V3 p = way(at), along = (way(at + 0.01f) - way(at - 0.01f)).Unit(), off = new V3(p.X, 0f, p.Z).Unit();
                    if (i % 3 == 1) Flower(m, p + off * 5f, off + new V3(0f, 0.35f, 0f), 9f);
                    else m.Blade(GearMat.Leaf, p, along * 0.7f + new V3(0f, up, 0f) + off * 0.4f, along + off * 0.8f, V3.Cross(off, along), 24f, 7.5f, 1.2f);
                }
            }
            return m;
        }

        private static void Flower(GearMesh m, V3 at, V3 front, float r)
        {
            front = front.Unit();
            V3 right = V3.Cross(new V3(0f, 1f, 0f), front).Unit(), up = V3.Cross(front, right);
            for (int i = 0; i < 5; i++)
            {
                double a = i * Math.PI * 0.4 + 0.3;
                V3 dir = right * Cos(a) + up * Sin(a), side = right * -Sin(a) + up * Cos(a);
                m.Sheet(GearMat.Blossom, 2, 3, 0.2f, 0.2f, delegate(float s, float t)
                {
                    float across = (s * 2f - 1f) * r * 0.52f * (float)Math.Pow(Math.Max(0.0, Math.Sin(Math.PI * (0.10 + 0.78 * t))), 0.7);
                    return at + dir * (r * 1.1f * t) + side * across + front * (r * 0.30f * t * t);
                });
            }
            m.Rivet(GearMat.GoldThread, at + front * (r * 0.12f), r * 0.24f);
        }
    }

    // =========================================================================
    // PICTURES
    // =========================================================================
    internal sealed partial class PkScene
    {
        private const float PeachBurst = 1.05f, PetalFall = 0.80f, InHand = 0.10f;      // seconds: the burst, petals of roots that let go, before they leave his hand

        private readonly GearBatch _peachLow = new GearBatch(), _peachHigh = new GearBatch(), _rootsBack = new GearBatch(), _rootsFront = new GearBatch();
        private readonly Dictionary<PkFighter, float> _rooted = new Dictionary<PkFighter, float>();     // when a peach has burst beside somebody,
        private readonly HashSet<PkFighter> _tied = new HashSet<PkFighter>();       // and whose feet its roots have really tied
        private readonly HashSet<PkShot> _withered = new HashSet<PkShot>();         // peaches that have begun to vanish

        // A number of its own for one of many small things, always the same.
        private static float Own(int seed, int i, int what) { return PkArena.Own(seed, i, what); }

        private void OnPeachesThrown(PkFighter f, Color glow) { _fx.Sparks(ToX(f.X + f.Facing * 40f * f.Size), ToY(f.Y - 20f * f.Size), glow, 8, 320f); }

        private void OnPeachBurst(PkShot s)
        {
            Color glow = GlowOf(s);
            float x = ToX(s.X), y = ToY(s.Y);
            _marks.Add(new Mark { X = s.X, Y = s.Y, Radius = s.Radius, Life = PeachBurst, Full = PeachBurst, Glow = glow, Shape = MarkShape.Peach, Seed = _rng.Next(1000) });
            Clash(s.X, s.Y, s.Radius * 0.80f, glow, 18, 720f);
            _fx.Shockwave(x, y, glow, 0.42f, s.Radius * 0.55f);
            if (_rooted.Count > 40) { _rooted.Clear(); _tied.Clear(); }
            foreach (PkFighter f in Arena.Fighters)
            {
                float dx = f.X - s.X, dy = f.Y - s.Y, far = s.Radius + f.Body + 30f;
                // Whoever is tied by something else already stays tied by that.
                if (f != s.Owner && f.Alive && f.RootLeft <= 0.15f && dx * dx + dy * dy < far * far) _rooted[f] = _time;
            }
        }

        // Tied by the roots of a peach, not by a net or a chain.
        private bool InRoots(PkFighter f)
        {
            float since;
            return f.RootLeft > 0f && f.Alive && _rooted.TryGetValue(f, out since) && _time - since < 4f;
        }

        private void StepPeaches()
        {
            // One that nobody has walked into loses a few petals and is gone.
            _withered.RemoveWhere(delegate(PkShot s) { return s.Done || Arena.Shots.Count == 0; });
            foreach (PkShot s in Arena.Shots)
                if (s.Skill.Shape == SkillShape.Peach && !s.Done && Wither(s) > 0f && _withered.Add(s))
                    _marks.Add(new Mark { X = s.X, Y = s.Y, Radius = 46f * s.Size, Life = PetalFall, Full = PetalFall, Glow = Color.White, Shape = MarkShape.Peach, Kind = 1, Seed = _rng.Next(1000) });
            // Roots that let go scatter their blossoms.
            foreach (PkFighter f in Arena.Fighters)
            {
                float since;
                if (!_rooted.TryGetValue(f, out since)) continue;
                if (InRoots(f)) { _tied.Add(f); continue; }
                // A friend's computer tells a little later that he is tied.
                if (!_tied.Contains(f) && _time - since < 0.6f) continue;
                _rooted.Remove(f);
                if (_tied.Remove(f)) _marks.Add(new Mark { X = f.X, Y = f.Y, Radius = 60f * f.Size, Life = PetalFall, Full = PetalFall, Glow = Color.White, Shape = MarkShape.Peach, Kind = 1, Seed = _rng.Next(1000) });
            }
        }

        // ------------------------------------------------------------ peaches

        // 0: in his hand .. 1: on the ground.
        private static float Flown(float age, float lead) { return Math.Max(0f, Math.Min(1f, (age - InHand) / (lead - InHand))); }

        // Where one of them is, in the arena; high: how far above the ground.
        private static PointF PeachAt(PkShot s, float age, out float high)
        {
            float t = Flown(age, s.Lead), x0 = s.AimX + s.Side * 46f * s.Size, y0 = s.AimY - 28f * s.Size, far = (float)Math.Sqrt((s.X - x0) * (s.X - x0) + (s.Y - y0) * (s.Y - y0));
            high = 4f * t * (1f - t) * (56f * s.Size + 0.16f * far);
            float after = (age - s.Lead) / 0.20f;
            if (after > 0f && after < 1f) high += 4f * after * (1f - after) * 15f * s.Size;        // bounces once
            return new PointF(x0 + (s.X - x0) * t, y0 + (s.Y - y0) * t);
        }

        // How far it has ripened, 0..1.
        private static float Ripe(PkShot s) { return Math.Max(0f, Math.Min(1f, (s.Age - s.Lead) / s.Skill.Delay)); }

        // How far it has vanished, 0..1.
        private static float Wither(PkShot s) { return Math.Max(0f, Math.Min(1f, (s.Age - PkArena.WithersAt(s)) / PkArena.PeachWither)); }

        // It beats faster and faster until it is ripe; after that slowly, while it lies in wait.
        private static float Beat(PkShot s)
        {
            float p = Ripe(s);
            if (p <= 0f) return 0f;
            double turn = p < 1f ? (2.2 * p + 2.6 * p * p) * s.Skill.Delay : 0.9 * (s.Age - PkArena.RipeAt(s));
            return (p < 1f ? 1f : 0.45f) * (0.5f - 0.5f * (float)Math.Cos(turn * Math.PI * 2.0));
        }

        // It swells when it becomes a trap, and calms down again.
        private static float Swell(PkShot s)
        {
            float p = Ripe(s);
            return p < 1f ? StaffWork.Smooth((p - 0.84f) / 0.16f) : (float)Math.Exp(-(s.Age - PkArena.RipeAt(s)) * 9f);
        }

        // Somebody stands in front of it.
        private bool Covered(PkShot s)
        {
            foreach (PkFighter f in Arena.Fighters)
                if (f.Alive && !f.Unseen && f.Y > s.Y && f.Y < s.Y + 110f * f.Size && Math.Abs(f.X - s.X) < 70f * f.Size) return true;
            return false;
        }

        private void DrawPeaches(LayeredCanvas canvas, bool over)
        {
            GearBatch batch = over ? _peachHigh : _peachLow;
            batch.Clear();
            foreach (PkShot s in Arena.Shots)
            {
                if (s.Skill.Shape != SkillShape.Peach || s.Age < InHand * 0.6f) continue;
                bool flies = s.Age < s.Lead + 0.20f;
                if ((flies || !Covered(s)) != over) continue;
                float high, after = s.Age - s.Lead, left = 1f - Flown(s.Age, s.Lead), stays = 1f - StaffWork.Smooth(Wither(s));
                if (stays < 0.04f) continue;
                PointF at = PeachAt(s, s.Age, out high);
                float size = K * s.Size * Math.Min(1f, 0.35f + (s.Age - InHand * 0.6f) * 9f) * (1f + 0.05f * Beat(s) + 0.24f * Swell(s)) * stays;
                // Head over heels through the air, then it rocks a little on the ground.
                float rock = after > 0f ? 0.34f * (float)Math.Exp(-after * 6.5f) * (float)Math.Sin(after * 21f) : 0f, lean = ((s.Seed & 7) - 3.5f) * 0.045f;
                float shiver = Swell(s) * 0.06f * (float)Math.Sin(_time * 70f);
                GearFrame f = GearFrame.Facing(SeenX(at.X), SeenY(at.Y - high) + 18f * K * s.Size * (1f - stays), 0f, 0.42f, size).Then(0f, 0f, 0f, left * 4.2f + lean * 3f, 0.24f - s.Side * left * 7.6f, lean + rock + shiver, 1f);
                f.O.Z = SeenY(at.Y) + 200f;
                batch.Add(PeachArt.Fruit, f, 0);
            }
            foreach (Mark m in _marks) if (m.Shape == MarkShape.Peach) { if (over) Scatter(batch, m); else if (m.Kind == 0) Shoot(batch, m); }
            batch.Draw(canvas);
        }

        // Roots that shoot up in a ring where it burst, and draw back.
        private void Shoot(GearBatch batch, Mark m)
        {
            const int roots = 7;
            for (int i = 0; i < roots; i++)
            {
                float age = m.Age - 0.03f * Own(m.Seed, i, 1), up = Math.Min(1f, age / 0.13f), size = up * (2f - up) * (1f + 0.16f * (float)Math.Sin(Math.Min(1f, age / 0.22f) * Math.PI)) * StaffWork.Smooth(m.Life / 0.30f);
                if (age <= 0f || size < 0.05f) continue;
                double a = (i + 0.5 * Own(m.Seed, i, 2)) * Math.PI * 2.0 / roots;
                float far = m.Radius * (0.62f + 0.16f * Own(m.Seed, i, 3)), x = SeenX(m.X + (float)Math.Cos(a) * far), y = SeenY(m.Y + (float)Math.Sin(a) * far * 0.8f);
                GearFrame f = GearFrame.Facing(x, y + 14f * K * m.Radius / 72f, 0f, 1f, K * m.Radius / 72f * size * (0.85f + 0.4f * Own(m.Seed, i, 4)));
                // It bends towards the middle, and sways.
                f = f.Then(0f, 0f, 0f, (float)(Math.PI + a), 0.10f * (float)Math.Sin(m.Age * 9f + i), 0f, 1f);
                f.O.Z = y;
                batch.Add(PeachArt.Sprout, f, 0);
            }
        }

        // Petals that whirl away and sink, and drops of juice.
        private void Scatter(GearBatch batch, Mark m)
        {
            int petals = m.Kind == 0 ? 20 : 12;
            float unit = K * m.Radius / 72f;
            for (int i = 0; i < petals; i++)
            {
                float t = m.Age, a = (i + Own(m.Seed, i, 5)) * 6.2832f / petals, speed = (m.Kind == 0 ? 430f : 170f) * (0.45f + 0.75f * Own(m.Seed, i, 6));
                float run = speed * (1f - (float)Math.Exp(-4.2f * t)) / 4.2f, size = Math.Min(1f, t * 14f) * StaffWork.Smooth(m.Life / 0.35f) * (0.75f + 0.55f * Own(m.Seed, i, 7));
                if (size < 0.05f) continue;
                float x = SeenX(m.X) + ((float)Math.Cos(a) * run + 9f * (float)Math.Sin(t * 5f + i)) * unit, y = SeenY(m.Y) + ((float)Math.Sin(a) * run * 0.8f - 46f * t + 120f * t * t) * unit;
                GearFrame f = GearFrame.Facing(x, y, 0f, 0.3f, unit * size).Then(0f, 0f, 0f, i + t * (3f + 5f * Own(m.Seed, i, 8)), i * 1.7f + t * (4f + 6f * Own(m.Seed, i, 9)), i * 0.9f, 1f);
                f.O.Z = SeenY(m.Y) + 400f + i;
                batch.Add(PeachArt.Petal, f, 0);
            }
            if (m.Kind != 0) return;
            for (int i = 0; i < 9; i++)
            {
                float t = m.Age, a = (i + Own(m.Seed, i, 10)) * 0.698f, speed = 330f * (0.6f + 0.7f * Own(m.Seed, i, 11)), size = (1.5f - 0.9f * Own(m.Seed, i, 12)) * (1f - t / 0.50f);
                if (size < 0.08f) continue;
                GearFrame f = GearFrame.Facing(SeenX(m.X) + (float)Math.Cos(a) * speed * t * unit, SeenY(m.Y) + ((float)Math.Sin(a) * speed * 0.6f * t - 210f * t + 620f * t * t) * unit, 0f, 0.4f, unit * size);
                f.O.Z = SeenY(m.Y) + 300f;
                batch.Add(PeachArt.Drop, f, 0);
            }
        }

        // ------------------------------------------------------------ roots around somebody

        // only: just this one, in a window of its own. behind: the half that lies behind the body.
        private void DrawRoots(LayeredCanvas canvas, PkFighter only, bool behind)
        {
            GearBatch batch = behind ? _rootsBack : _rootsFront;
            batch.Clear();
            foreach (PkFighter f in Arena.Fighters)
            {
                if (only != null && f != only || f.Unseen || !InRoots(f)) continue;
                float age = _time - _rooted[f], s = K * f.Size * f.Drawn, shut = StaffWork.Smooth((age - 0.05f) / 0.20f), gone = Math.Min(1f, f.RootLeft * 7f);
                if (shut <= 0.03f) continue;
                // They whip around whoever it is and pull tight; that one tugs at them now and then.
                float tug = (float)Math.Sin(age * 41f) * Math.Max(0f, (float)Math.Sin(age * 5.2f)), size = s * (0.35f + 0.65f * shut + 0.20f * (float)Math.Sin(shut * Math.PI)) * gone;
                GearFrame at = GearFrame.Facing(SeenX(f.X) + 2.2f * tug * s, SeenY(f.Y) + 8f * s, 0f, 1f, size).Then(0f, 0f, 0f, 0f, 0f, 0.03f * tug, 1f);
                // Seen a little from above.
                float lean = 0.30f, c = (float)Math.Cos(lean), n = (float)Math.Sin(lean);
                V3 up = at.U, near = at.S;
                at.U = up * c + near * n;
                at.S = near * c - up * n;
                batch.Add(PeachArt.Bonds, at.Then(0f, 0f, 0f, (1f - shut) * 3.4f + age * 0.10f, 0f, 0f, 1f), behind ? -1 : 1);
            }
            batch.Draw(canvas);
        }

        // ------------------------------------------------------------ light

        // On the ground: how far each of them reaches, closing in as it ripens.
        private void PeachGround(PkShot s)
        {
            Color glow = GlowOf(s);
            float high, p = Ripe(s), size = s.Size * K, far = Flown(s.Age, s.Lead), beat = Beat(s), stays = 1f - StaffWork.Smooth(Wither(s)), waits = (p >= 1f ? 0.55f : 1f) * stays;
            PointF at = PeachAt(s, s.Age, out high);
            _low.Shadow(SeenX(at.X), SeenY(at.Y) + 20f * size, 78f * size * (1f - 0.004f * high / s.Size) * (0.4f + 0.6f * stays), 30f * size * (0.4f + 0.6f * stays), 0.55f * Math.Min(1f, far * 3f) * stays);
            if (far <= 0f) return;
            _low.Line(Round(s, s.Radius), 2.2f, glow, (0.25f + 0.40f * p) * far * waits);
            if (p <= 0f) return;
            if (p < 1f) _low.Line(Round(s, s.Radius * (1f - p)), 2.6f, glow, 0.30f + 0.45f * p);
            _low.Glow(SeenX(s.X), SeenY(s.Y), s.Radius * (1.7f + 0.5f * beat) * K, glow, (0.30f + 0.45f * beat) * waits + 0.5f * Swell(s));
        }

        private void PeachLight(PkShot s)
        {
            Color glow = GlowOf(s);
            float high, size = s.Size * K;
            if (s.Age > InHand && s.Age < s.Lead)
            {
                // The way it has just flown.
                PointF[] path = new PointF[7];
                for (int i = 0; i < path.Length; i++)
                {
                    PointF p = PeachAt(s, Math.Max(InHand, s.Age - 0.020f * (path.Length - 1 - i)), out high);
                    path[i] = new PointF(SeenX(p.X), SeenY(p.Y - high));
                }
                _fx.Tail(path, 7.5f * s.Size, glow, 0.8f);
                return;
            }
            float swell = Swell(s);
            if (swell > 0.05f) _fx.Glow(SeenX(s.X), SeenY(s.Y), (70f + 80f * swell) * size, PkEffects.Pale(glow), 0.75f * swell);
        }

        // ------------------------------------------------------------ where they will lie

        private void PeachRange(Graphics g, PkFighter me, MascotSkill skill, PointF from, float dx, float dy, float far, float reach, float girth, Brush fill, Pen rim, Pen faint)
        {
            g.DrawEllipse(faint, -reach, -reach, reach * 2f, reach * 2f);
            PointF[] row = Arena.PeachRow(skill, me.Size, from, dx / far, dy / far, far);
            for (int i = 0; i < row.Length; i++) row[i] = new PointF(row[i].X - from.X, row[i].Y - from.Y);
            g.DrawLines(faint, row);
            foreach (PointF p in row)
            {
                float core = 20f * me.Size;
                g.FillEllipse(fill, p.X - girth, p.Y - girth, girth * 2f, girth * 2f);
                g.DrawEllipse(rim, p.X - girth, p.Y - girth, girth * 2f, girth * 2f);
                g.FillEllipse(fill, p.X - core, p.Y - core, core * 2f, core * 2f);
            }
        }
    }

    internal sealed partial class PkEffects
    {
        public static Color Pale(Color c) { return Hot(c, 0.55f); }

        public void Shadow(float x, float y, float w, float h, float power) { _lights.Shade(x, y, w, h, 0f, power); }

        // Light behind something that flies: the last point is where it is now.
        public void Tail(PointF[] path, float thick, Color glow, float power)
        {
            float[] wide = new float[path.Length];
            for (int i = 0; i < wide.Length; i++) wide[i] = 0.3f + thick * K * i / (wide.Length - 1f);
            _lights.Beam(path, wide, Hot(glow, 0.4f), glow, power);
        }

        // The button: three peaches.
        private static void PaintPeachIcon(Graphics g, LayeredCanvas canvas, float s)
        {
            GearBatch batch = new GearBatch();
            for (int i = 0; i < 3; i++)
            {
                GearFrame f = GearFrame.Facing(s * (i == 0 ? 0.27f : i == 1 ? 0.73f : 0.50f), s * (i == 2 ? 0.58f : 0.42f), 0f, 0.42f, s * (i == 2 ? 0.0112f : 0.0080f)).Then(0f, 0f, 0f, 0.2f * (i - 1), 0.22f, (i == 0 ? 0.30f : i == 1 ? -0.30f : 0f), 1f);
                f.O.Z = i * s;
                batch.Add(PeachArt.Fruit, f, 0);
            }
            batch.Draw(canvas);
            canvas.Finish(g);
        }

        private void PeachIcon(float s, Color glow)
        {
            PointF[] round = new PointF[33];
            for (int i = 0; i < round.Length; i++) round[i] = new PointF(s * 0.5f + s * 0.42f * (float)Math.Cos(i * Math.PI / 16.0), s * 0.72f + s * 0.17f * (float)Math.Sin(i * Math.PI / 16.0));
            Line(round, 1.6f, glow, 0.7f);
            Glow(s * 0.40f, s * 0.44f, s * 0.30f, Hot(glow, 0.6f), 0.35f);
        }
    }
}
