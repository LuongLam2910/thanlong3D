using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace DesktopDragon3D
{
    // =========================================================================
    // WHAT THE SKILLS LOOK LIKE: fire, nets, blasts, shields and the words beside the health bars, at either place
    // =========================================================================
    internal sealed class PkScene : IDisposable
    {
        // Hits that follow each other closely are added up into one number beside the health bar.
        private sealed class Tally
        {
            private const float Open = 0.6f, Fade = 0.5f;
            public int Sum;
            public float Age = 99f, Pop;
            public bool Crit;

            public float Seen { get { return Age < Open ? 1f : Math.Max(0f, 1f - (Age - Open) / Fade); } }

            public void Add(int amount, bool crit)
            {
                if (Age >= Open) { Sum = 0; Crit = false; }
                Sum += amount;
                Crit |= crit;
                Age = 0f;
                Pop = Math.Max(Pop, crit ? 1f : 0.35f);
            }

            public void Step(float dt)
            {
                Age += dt;
                Pop = Math.Max(0f, Pop - dt * 5f);
            }
        }

        private sealed class Cry        // a few words over a mascot: tied, shield broken...
        {
            public string Text;
            public Color Color;
            public float Rise, Life, Full;
        }

        private sealed class Words
        {
            public readonly Tally Health = new Tally(), Shield = new Tally();
            public readonly List<Cry> Cries = new List<Cry>();      // the newest last

            public bool Seen { get { return Cries.Count > 0 || Health.Seen > 0f || Shield.Seen > 0f; } }

            public void Step(float dt)
            {
                Health.Step(dt);
                Shield.Step(dt);
                float lowest = float.MinValue;
                for (int i = Cries.Count - 1; i >= 0; i--)
                {
                    Cry c = Cries[i];
                    c.Life -= dt;
                    if (c.Life <= 0f) { Cries.RemoveAt(i); continue; }
                    c.Rise = Math.Max(c.Rise + 0.5f * dt, lowest + 1f);      // counted in lines; a newer one pushes the older ones up
                    lowest = c.Rise;
                }
            }
        }

        private sealed class Mark       // an opened net or spikes of rock, visible for a moment
        {
            public float X, Y, Radius, Life, Full, Turn;
            public bool Spikes;
            public int Kind, Seed;
            public Color Glow;
        }

        public readonly PkArena Arena;
        public readonly float Kx, Ky, K, U;             // pixels per arena unit across, down and for sizes; how big texts are
        public readonly InkBox Ink = new InkBox();
        public readonly Font NameFont, WordFont, HugeFont;
        public int CamX, CamY;                          // the surface shows the arena from there on, in pixels

        private readonly PkEffects _fx, _low;           // over the mascots, with all particles, and under them
        private readonly Dictionary<PkFighter, Words> _words = new Dictionary<PkFighter, Words>();
        private readonly List<Mark> _marks = new List<Mark>();
        private readonly Random _rng = new Random();
        private readonly Font[] _fTally = new Font[4];  // a number jumps up when it grows
        private float _time;

        public PkScene(PkArena arena, DragonAssetBundle assets, float kx, float ky, float u)
        {
            Arena = arena;
            Kx = kx;
            Ky = ky;
            K = (float)Math.Sqrt(kx * ky);
            U = u;
            NameFont = new Font("Segoe UI", Math.Max(10.5f, 15f * K), FontStyle.Bold, GraphicsUnit.Pixel);
            WordFont = new Font("Segoe UI", 13.5f * U, FontStyle.Bold, GraphicsUnit.Pixel);
            HugeFont = new Font("Segoe UI", 44f * U, FontStyle.Bold, GraphicsUnit.Pixel);
            for (int i = 0; i < _fTally.Length; i++) _fTally[i] = new Font("Segoe UI", NameFont.Size * (1.25f + 0.15f * i), FontStyle.Bold, GraphicsUnit.Pixel);
            _fx = new PkEffects(assets) { K = K, FinishLater = true };
            _low = new PkEffects(assets) { K = K, FinishLater = true };
            arena.SkillCast += OnSkillCast;
            arena.SkillLanded += OnSkillLanded;
            arena.Released += OnReleased;
            arena.Said += OnSaid;
            arena.Wounded += delegate(PkFighter f, int amount, bool crit, bool onShield) { Words w = WordsOf(f); (onShield ? w.Shield : w.Health).Add(amount, crit); };
        }

        public void Dispose()
        {
            _fx.Dispose();
            _low.Dispose();
            Ink.Dispose();
            foreach (Font f in new Font[] { NameFont, WordFont, HugeFont }) f.Dispose();
            foreach (Font f in _fTally) f.Dispose();
        }

        // ------------------------------------------------------------ where things are

        public float ToX(float x) { return x * Kx; }                    // in pixels of the whole arena
        public float ToY(float y) { return y * Ky; }
        public float SeenX(float x) { return x * Kx - CamX; }           // in pixels of the surface
        public float SeenY(float y) { return y * Ky - CamY; }

        // On a screen that is wider or higher than usual, directions and lengths change with it.
        private float Turned(float angle) { return (float)Math.Atan2(Math.Sin(angle) * Ky, Math.Cos(angle) * Kx); }
        private float Stretched(float length, float angle)
        {
            double x = Math.Cos(angle) * Kx, y = Math.Sin(angle) * Ky;
            return length * (float)Math.Sqrt(x * x + y * y);
        }

        // Every kind is drawn so that the bodies are about as big as the space in which they can be hit: the scale of its
        // pictures at one pixel per arena unit.
        public static float SizeOf(MascotKind kind, int form, Dragon3DRenderer r)
        {
            float grown = 0.74f + 0.065f * (form - 1);
            if (kind == MascotKind.Dragon) return 0.86f * grown;
            return (kind == MascotKind.Phoenix ? 285f : 215f) / r.GetFlightBox().Height * grown;
        }

        // From the middle of the body to the head, on which the pictures hang. side: 1 looks to the right, -1 to the left.
        public static PointF HeadFrom(Dragon3DRenderer r, float side, float scale)
        {
            if (r.Kind == MascotKind.Dragon) return new PointF(side * 74f * scale, -10f * scale);
            RectangleF box = r.GetFlightBox();
            return new PointF(-side * (box.Left + box.Right) * 0.5f * scale, -(box.Top + box.Bottom) * 0.5f * scale);
        }

        // ------------------------------------------------------------ what happens in the fight

        public void Burst(PkFighter f, int count, float speed, float size, float ring)
        {
            _fx.Burst(ToX(f.X), ToY(f.Y), FlameKind(f), f.Look.GlowColor, count, speed, size);
            _fx.Shockwave(ToX(f.X), ToY(f.Y), f.Look.GlowColor, 0.6f, ring);
        }

        public void Shockwave(PkFighter f, Color c, float life, float size) { _fx.Shockwave(ToX(f.X), ToY(f.Y), c, life, size); }

        private void OnSkillCast(PkFighter f, MascotSkill skill)
        {
            int kind = SkillBook.FlameOf(skill, f.Gear.BreathCode);
            Color glow = SkillBook.GlowOf(skill, f.Gear.BreathCode);
            PointF m = f.Mouth;
            if (skill.Shape == SkillShape.Aura)
            {
                _fx.Burst(ToX(f.X), ToY(f.Y), kind, glow, 18, 300f, 34f);
                _fx.Shockwave(ToX(f.X), ToY(f.Y), glow, 0.40f, 40f);
            }
            else if (skill.Shape == SkillShape.Orbit)
            {
                _fx.Burst(ToX(f.X), ToY(f.Y), kind, glow, 12, 260f, 28f);
                _fx.Shockwave(ToX(f.X), ToY(f.Y), glow, 0.45f, 50f);
            }
            else if (skill.Shape == SkillShape.Bolt || skill.Shape == SkillShape.Net || skill.Shape == SkillShape.Fork) _fx.Burst(ToX(m.X), ToY(m.Y), kind, glow, 7, 170f, 26f);
            else if (skill.Shape == SkillShape.Dash) _fx.Shockwave(ToX(f.X), ToY(f.Y), glow, 0.35f, 26f);
        }

        // The ray splits, or the aimed shot leaves the mouth.
        private void OnReleased(PkShot s)
        {
            float x = ToX(s.X), y = ToY(s.Y);
            if (s.Skill.Shape == SkillShape.Fork) { _fx.Burst(x, y, KindOf(s), GlowOf(s), 9, 240f, 28f); _fx.Shockwave(x, y, GlowOf(s), 0.28f, 22f); return; }
            _fx.Burst(x, y, KindOf(s), GlowOf(s), 18, 420f, 46f);
            _fx.Shockwave(x, y, GlowOf(s), 0.45f, 46f);
        }

        private void OnSkillLanded(PkFighter f, MascotSkill skill, float x, float y)
        {
            int kind = SkillBook.FlameOf(skill, f.Gear.BreathCode);
            Color glow = SkillBook.GlowOf(skill, f.Gear.BreathCode);
            float px = ToX(x), py = ToY(y);
            switch (skill.Shape)
            {
                case SkillShape.Bolt:
                case SkillShape.Fork: _fx.Burst(px, py, kind, glow, 9, 230f, 30f); break;
                case SkillShape.Orbit: _fx.Burst(px, py, kind, glow, 5, 210f, 24f); break;
                case SkillShape.Lock:
                    _fx.Burst(px, py, kind, glow, 34, 620f, 74f);
                    _fx.Sparks(px, py, glow, 24, 900f);
                    _fx.Shockwave(px, py, glow, 0.55f, 74f);
                    break;
                case SkillShape.Beam: _fx.Sparks(px, py, glow, 7, 420f); break;
                case SkillShape.Net:
                    _marks.Add(new Mark { X = x, Y = y, Radius = skill.Radius, Life = 0.75f, Full = 0.75f, Kind = kind, Glow = glow, Turn = (float)_rng.NextDouble() });
                    _fx.Burst(px, py, kind, glow, 12, 300f, 30f);
                    _fx.Shockwave(px, py, glow, 0.32f, skill.Radius * 0.4f);
                    break;
                case SkillShape.Blast:
                    _fx.Burst(px, py, kind, glow, 26, skill.Radius * 3.2f, 46f + skill.Radius * 0.12f);
                    _fx.Shockwave(px, py, glow, 0.45f, skill.Radius * 0.4f);
                    if (skill.Toss > 0f) _marks.Add(new Mark { X = x, Y = y, Radius = skill.Radius, Life = 0.95f, Full = 0.95f, Kind = kind, Glow = glow, Spikes = true, Seed = _rng.Next(100) });
                    break;
                default: _fx.Burst(px, py, kind, glow, 12, 260f, 34f); break;
            }
        }

        private Words WordsOf(PkFighter f)
        {
            Words w;
            if (!_words.TryGetValue(f, out w)) _words[f] = w = new Words();
            return w;
        }

        private void OnSaid(PkFighter f, string text, Color color, bool big)
        {
            List<Cry> cries = WordsOf(f).Cries;
            if (cries.Count > 0 && cries[cries.Count - 1].Text == text) cries.RemoveAt(cries.Count - 1);
            if (cries.Count > 3) cries.RemoveAt(0);
            float life = big ? 1.4f : 1f;
            cries.Add(new Cry { Text = text, Color = color, Life = life, Full = life });
        }

        public void Step(float dt)
        {
            _time += dt;
            _fx.Step(dt);
            _low.Step(dt);
            for (int i = _marks.Count - 1; i >= 0; i--)
            {
                _marks[i].Life -= dt;
                if (_marks[i].Life <= 0f) _marks.RemoveAt(i);
            }
            List<PkFighter> gone = null;
            foreach (KeyValuePair<PkFighter, Words> kv in _words)
            {
                kv.Value.Step(dt);
                if (Arena.Fighters.Contains(kv.Key)) continue;
                if (gone == null) gone = new List<PkFighter>();
                gone.Add(kv.Key);
            }
            if (gone != null) foreach (PkFighter f in gone) _words.Remove(f);
        }

        // Something is flying, burning out or still to be read.
        public bool Busy
        {
            get
            {
                if (Arena.Shots.Count > 0 || _marks.Count > 0 || _fx.Particles.Count > 0) return true;
                foreach (Words w in _words.Values) if (w.Seen) return true;
                return false;
            }
        }

        // ------------------------------------------------------------ fire

        private static int FlameKind(PkFighter f) { return SkillBook.FlameOf(f.Skill(0), f.Gear.BreathCode); }
        private static Color ShieldGlow(PkFighter f) { return SkillBook.GlowOf(f.Skill(2), f.Gear.BreathCode); }
        private static int KindOf(PkShot s) { return SkillBook.FlameOf(s.Skill, s.Owner.Gear.BreathCode); }
        private static Color GlowOf(PkShot s) { return SkillBook.GlowOf(s.Skill, s.Owner.Gear.BreathCode); }

        private static float ShieldPower(PkFighter f)
        {
            float p = 0.45f + 0.55f * Math.Min(1f, f.Shield / Math.Max(1f, f.ShieldMax));
            // It flickers shortly before it is over.
            return !f.IsRemote && f.ShieldLeft < 0.7f && (int)(f.ShieldLeft * 12f) % 2 == 0 ? p * 0.45f : p;
        }

        // Under a mascot.
        private void Behind(PkFighter f)
        {
            float s = K * f.Size;
            if (f.Resting) _low.NestGlow(SeenX(Arena.OnDesktop ? f.X : f.NestX), SeenY(Arena.OnDesktop ? f.Y : f.NestY) + 40f * s, 120f * s, 1f, Color.FromArgb(70, 160, 255));
            if (!f.Alive) return;
            if (f.Shield > 0f) _low.Wings(SeenX(f.X), SeenY(f.Y), 118f * s, ShieldPower(f), FlameKind(f), ShieldGlow(f), true);
            // On the desktop the bar over its head already draws a ring around whoever is protected.
            if (f.SafeLeft > 0f && !Arena.OnDesktop) _low.Ring(SeenX(f.X), SeenY(f.Y), 300f * s, Color.FromArgb(255, 222, 130), Math.Min(1f, f.SafeLeft * 3f) * (0.55f + 0.2f * (float)Math.Sin(_time * 7f)));
        }

        // Over a mascot.
        private void InFront(PkFighter f)
        {
            if (!f.Alive) return;
            float x = SeenX(f.X), y = SeenY(f.Y), s = K * f.Size;
            if (f.Shield > 0f) _fx.Wings(x, y, 118f * s, ShieldPower(f), FlameKind(f), ShieldGlow(f), false);
            if (f.BurnLeft > 0f) _fx.Flames(x, y + 30f * s, 74f * s, Math.Min(1f, f.BurnLeft * 2.5f), 1, 3);
            if (f.RootLeft > 0f) _fx.Bonds(x, y + 6f * s, 74f * s, Math.Min(1f, f.RootLeft * 5f), 1, Color.FromArgb(255, 140, 40), 2);
            if (f.DashLeft > 0f) _fx.Flames(x - f.Facing * 30f * s, y + 20f * s, 110f * s, 1f, FlameKind(f), 1);
        }

        private void Warnings()
        {
            foreach (PkShot s in Arena.Shots)
            {
                if (s.Skill.Shape == SkillShape.Orbit) _low.Ring(SeenX(s.X), SeenY(s.Y), s.Skill.Range * 2.38f * K, GlowOf(s), 0.30f * Math.Min(1f, s.Age * 3f) * Math.Min(1f, (s.Life - s.Age) * 5f));
                if (s.Skill.Shape != SkillShape.Blast) continue;
                float t = Math.Min(1f, s.Age / Math.Max(0.05f, s.Life));
                if (s.Skill.Toss > 0f) _low.Cracks(SeenX(s.X), SeenY(s.Y), s.Skill.Radius * K, t, GlowOf(s), s.Seed);
                else _low.Warning(SeenX(s.X), SeenY(s.Y), s.Skill.Radius * K, t, KindOf(s), GlowOf(s));
            }
        }

        // The rock that has come out of the ground; before everything that shines.
        public void DrawRock(Graphics g)
        {
            foreach (Mark m in _marks)
                if (m.Spikes) PkEffects.Spikes(g, SeenX(m.X), SeenY(m.Y), m.Radius * K, Math.Min(1f, (m.Full - m.Life) / 0.09f) * Math.Min(1f, m.Life / 0.22f), m.Glow, m.Seed);
        }

        // Where a circling star has just been, up to where it is now.
        private PointF[] TrailOf(PkShot s, int star)
        {
            PointF[] trail = new PointF[8];
            for (int i = 0; i < trail.Length; i++)
            {
                PointF at = PkArena.StarAt(s, star, Math.Max(0f, s.Age - (trail.Length - 1 - i) * 0.036f));
                trail[i] = new PointF(SeenX(at.X), SeenY(at.Y));
            }
            return trail;
        }

        private void Flying()
        {
            foreach (Mark m in _marks)
            {
                float gone = 1f - m.Life / m.Full;
                if (m.Spikes) { _fx.Eruption(SeenX(m.X), SeenY(m.Y), m.Radius * K, Math.Min(1f, m.Life / m.Full * 1.5f), m.Kind, m.Glow, m.Seed); continue; }
                _fx.Web(SeenX(m.X), SeenY(m.Y), m.Radius * K, m.Turn + gone * 0.5f, Math.Min(1f, 0.55f + gone * 5f), Math.Min(1f, m.Life / m.Full * 1.8f), m.Kind, m.Glow, 3);
            }
            foreach (PkShot s in Arena.Shots)
            {
                float x = SeenX(s.X), y = SeenY(s.Y);
                if (s.Skill.Shape == SkillShape.Bolt) _fx.FireBall(x, y, (float)Math.Atan2(s.VY * Ky, s.VX * Kx), s.Skill.Radius * 0.82f * K, KindOf(s), GlowOf(s), s.Age, s.Seed);
                else if (s.Skill.Shape == SkillShape.Net) _fx.Web(x, y, s.Skill.Radius * 0.75f * K, s.Age * 9f, Math.Min(1f, 0.10f + 0.75f * s.Age / Math.Max(0.1f, s.Life)), 1f, KindOf(s), GlowOf(s), s.Seed);
                else if (s.Skill.Shape == SkillShape.Fork) _fx.Ray(x, y, (float)Math.Atan2(s.VY * Ky, s.VX * Kx), s.Skill.Radius * (s.Half ? 0.8f : 1f) * K, Math.Min(230f, 40f + s.Age * (s.Half ? s.Skill.ForkSpeed : s.Skill.Speed)) * K, s.Half, KindOf(s), GlowOf(s), s.Age, s.Seed);
                else if (s.Skill.Shape == SkillShape.Orbit) for (int i = 0; i < s.Skill.Count; i++) _fx.Star(TrailOf(s, i), s.Skill.Radius * K, KindOf(s), GlowOf(s), i);
                else if (s.Skill.Shape == SkillShape.Lock)
                {
                    float tx = SeenX(s.AimX), ty = SeenY(s.AimY), angle = Turned(s.Angle), r = s.Skill.Radius * K, t = Math.Min(1f, s.Age / Math.Max(0.05f, s.Skill.Delay));
                    if (s.Target != null) _fx.Reticle(tx, ty, 78f * K * s.Target.Size, t, GlowOf(s));
                    if (!s.Flying) { _fx.Gather(x, y, angle, t, (float)Math.Sqrt((tx - x) * (tx - x) + (ty - y) * (ty - y)), r, KindOf(s), GlowOf(s), 1f); continue; }
                    float gone = s.Age - s.Skill.Delay, tail = Math.Min(430f, gone * s.Skill.Speed) * K;
                    if (tail > 30f * K) _fx.Torrent(x - (float)Math.Cos(angle) * tail, y - (float)Math.Sin(angle) * tail, angle, 1f, 1f, tail, r * 0.72f, KindOf(s), GlowOf(s));
                    _fx.Head(x, y, angle, r, KindOf(s), GlowOf(s), gone, s.Seed);
                }
                else if (s.Pouring) _fx.Torrent(x, y, Turned(s.Angle), s.Age - s.Skill.Delay, s.Life - s.Age, Stretched(s.Skill.Range, s.Angle), s.Skill.Radius * K, KindOf(s), GlowOf(s));
                else if (s.Skill.Shape == SkillShape.Beam) _fx.Gather(x, y, Turned(s.Angle), Math.Min(1f, s.Age / Math.Max(0.05f, s.Skill.Delay)), Stretched(s.Skill.Range, s.Angle), s.Skill.Radius * K, KindOf(s), GlowOf(s), 1f);
            }
        }

        private void Hearts()
        {
            foreach (PkShot s in Arena.Shots)
            {
                float x = SeenX(s.X), y = SeenY(s.Y);
                if (s.Skill.Shape == SkillShape.Bolt) _fx.FireBallHeart(x, y, s.Skill.Radius * 0.82f * K, GlowOf(s), s.Age);
                else if (s.Skill.Shape == SkillShape.Fork) _fx.FireBallHeart(x, y, s.Skill.Radius * (s.Half ? 0.62f : 0.85f) * K, GlowOf(s), 1f);
                else if (s.Skill.Shape == SkillShape.Lock && s.Flying) _fx.FireBallHeart(x, y, s.Skill.Radius * 1.05f * K, GlowOf(s), 1f);
                else if (s.Skill.Shape == SkillShape.Orbit)
                    for (int i = 0; i < s.Skill.Count; i++)
                    {
                        PointF at = PkArena.StarAt(s, i, s.Age);
                        _fx.StarHeart(SeenX(at.X), SeenY(at.Y), s.Skill.Radius * K, GlowOf(s), i);
                    }
                else if (s.Pouring) _fx.TorrentHeart(x, y, Turned(s.Angle), s.Age - s.Skill.Delay, s.Life - s.Age, Stretched(s.Skill.Range, s.Angle), s.Skill.Radius * K, GlowOf(s));
            }
        }

        // The lights of the big arena, for its own drawing.
        public void Glow(float x, float y, float size, Color c, float power) { _low.Glow(SeenX(x), SeenY(y), size * K, c, power); }

        // Under all mascots. withMascots: also what belongs to their bodies.
        public void DrawGround(Graphics g, LayeredCanvas canvas, bool withMascots, Action first)
        {
            _low.Draw(g, canvas, CamX, CamY, false, delegate
            {
                if (first != null) first();
                if (withMascots) foreach (PkFighter f in Arena.Fighters) Behind(f);
                Warnings();
            }, null);
        }

        // Over all mascots.
        public void DrawFire(Graphics g, LayeredCanvas canvas, bool withMascots)
        {
            _fx.Draw(g, canvas, CamX, CamY, true, delegate
            {
                if (withMascots) foreach (PkFighter f in Arena.Fighters) InFront(f);
                Flying();
            }, Hearts);
        }

        // What belongs to the body of one mascot, in a window of its own that shows the arena from (left, top) on.
        public void DrawAura(PkFighter f, Graphics g, LayeredCanvas canvas, int left, int top, bool behind)
        {
            if (f.Shield <= 0f && f.BurnLeft <= 0f && f.RootLeft <= 0f && f.DashLeft <= 0f && !f.Resting) return;
            int camX = CamX, camY = CamY;
            CamX = left;
            CamY = top;
            if (behind) _low.Draw(g, canvas, left, top, false, delegate { Behind(f); }, null);
            else
            {
                _fx.Draw(g, canvas, left, top, false, delegate { InFront(f); }, null);
                canvas.Finish(g);
            }
            CamX = camX;
            CamY = camY;
        }

        // ------------------------------------------------------------ where a skill will strike

        public void DrawRange(Graphics g, PkFighter me, int slot, PointF cursor)
        {
            MascotSkill skill = me.Skill(slot);
            Color c = SkillBook.GlowOf(skill, me.Gear.BreathCode);
            PointF from = me.Mouth;
            if (skill.Shape == SkillShape.Dash || skill.Shape == SkillShape.Blast && skill.Range <= 0f || skill.Shape == SkillShape.Aura || skill.Shape == SkillShape.Orbit) from = new PointF(me.X, me.Y);
            PointF aim = Arena.AimOf(slot, cursor.X, cursor.Y);
            float dx = aim.X - from.X, dy = aim.Y - from.Y, far = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy)), reach = skill.Range;
            float deg = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
            GraphicsState saved = g.Save();
            g.TranslateTransform(SeenX(from.X), SeenY(from.Y));
            g.ScaleTransform(Kx, Ky);       // from here on everything is in arena units
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(54, c)))
            using (Pen rim = new Pen(Color.FromArgb(200, c), 2f * U / K))
            using (Pen faint = new Pen(Color.FromArgb(95, c), 1.4f * U / K))
            {
                switch (skill.Shape)
                {
                    case SkillShape.Bolt:
                        float half = (skill.Count - 1) * 0.5f * skill.Spread + (float)(Math.Atan2(skill.Radius, skill.Range * 0.5f) * 180.0 / Math.PI);
                        g.FillPie(fill, -reach, -reach, reach * 2f, reach * 2f, deg - half, half * 2f);
                        g.DrawPie(rim, -reach, -reach, reach * 2f, reach * 2f, deg - half, half * 2f);
                        break;
                    case SkillShape.Net:
                    case SkillShape.Blast:
                        float at = skill.Range <= 0f ? 0f : Math.Min(reach, far), r = skill.Radius;
                        if (reach > 0f) g.DrawEllipse(faint, -reach, -reach, reach * 2f, reach * 2f);
                        float tx = dx / far * at, ty = dy / far * at;
                        g.FillEllipse(fill, tx - r, ty - r, r * 2f, r * 2f);
                        g.DrawEllipse(rim, tx - r, ty - r, r * 2f, r * 2f);
                        break;
                    case SkillShape.Fork:
                        // Straight on, and from its end to both sides; pressing the key again brings the fork nearer.
                        g.RotateTransform(deg);
                        g.FillRectangle(fill, 0f, -skill.Radius, reach, skill.Radius * 2f);
                        g.DrawRectangle(rim, 0f, -skill.Radius, reach, skill.Radius * 2f);
                        g.FillRectangle(fill, reach - skill.Radius, -skill.ForkRange, skill.Radius * 2f, skill.ForkRange * 2f);
                        g.DrawRectangle(faint, reach - skill.Radius, -skill.ForkRange, skill.Radius * 2f, skill.ForkRange * 2f);
                        break;
                    case SkillShape.Orbit:
                        float inner = reach - skill.Radius, outer = reach + skill.Radius;
                        using (GraphicsPath band = new GraphicsPath())
                        {
                            band.AddEllipse(-outer, -outer, outer * 2f, outer * 2f);
                            band.AddEllipse(-inner, -inner, inner * 2f, inner * 2f);
                            g.FillPath(fill, band);
                        }
                        g.DrawEllipse(rim, -outer, -outer, outer * 2f, outer * 2f);
                        g.DrawEllipse(faint, -inner, -inner, inner * 2f, inner * 2f);
                        break;
                    case SkillShape.Lock:
                        PkFighter target = Arena.TargetOf(me, skill, cursor.X, cursor.Y);
                        g.DrawEllipse(faint, -reach, -reach, reach * 2f, reach * 2f);
                        if (target == null) break;
                        float ox = target.X - from.X, oy = target.Y - from.Y, ring = 82f * target.Size;
                        g.DrawLine(faint, 0f, 0f, ox, oy);
                        g.FillEllipse(fill, ox - ring, oy - ring, ring * 2f, ring * 2f);
                        g.DrawEllipse(rim, ox - ring, oy - ring, ring * 2f, ring * 2f);
                        for (int i = 0; i < 4; i++)
                        {
                            float cx = i == 0 ? 1f : i == 1 ? -1f : 0f, cy = i == 2 ? 1f : i == 3 ? -1f : 0f;
                            g.DrawLine(rim, ox + cx * ring * 0.62f, oy + cy * ring * 0.62f, ox + cx * ring * 1.3f, oy + cy * ring * 1.3f);
                        }
                        break;
                    case SkillShape.Beam:
                    case SkillShape.Dash:
                        float wide = skill.Radius, length = skill.Shape == SkillShape.Dash ? Math.Min(reach, Math.Max(120f, far)) : reach;
                        g.RotateTransform(deg);
                        g.FillRectangle(fill, 0f, -wide, length, wide * 2f);
                        g.DrawRectangle(rim, 0f, -wide, length, wide * 2f);
                        g.DrawLines(rim, new PointF[] { new PointF(length - wide, -wide * 0.6f), new PointF(length - wide * 0.4f, 0f), new PointF(length - wide, wide * 0.6f) });
                        break;
                    default:
                        float own = 125f * me.Size;
                        g.FillEllipse(fill, -own, -own, own * 2f, own * 2f);
                        g.DrawEllipse(rim, -own, -own, own * 2f, own * 2f);
                        break;
                }
            }
            g.Restore(saved);
        }

        // ------------------------------------------------------------ words

        // Beside the bar: what it has just lost. Above the name: what happened to it. wide: of the surface.
        public void DrawWords(Graphics g, PkFighter f, RectangleF bar, float wide)
        {
            Words w;
            if (!_words.TryGetValue(f, out w)) return;
            DrawTally(g, w.Health, bar, 0f, w.Health.Crit ? Color.FromArgb(255, 226, 70) : Color.FromArgb(255, 126, 92), wide);
            DrawTally(g, w.Shield, bar, w.Health.Seen > 0f ? 1f : 0f, Color.FromArgb(150, 225, 255), wide);
            float line = WordFont.Size * 1.45f, y = bar.Y - 19f * Math.Max(0.8f, K) - line;
            foreach (Cry c in w.Cries)
            {
                int alpha = (int)(255 * Math.Min(1f, c.Life * 3f));
                Ink.Write(g, c.Text, WordFont, Color.FromArgb(alpha, c.Color), bar.X + bar.Width * 0.5f, Math.Max(line * 0.6f, y - c.Rise * line), true);
            }
        }

        private void DrawTally(Graphics g, Tally t, RectangleF bar, float line, Color color, float wide)
        {
            if (t.Seen <= 0f || t.Sum <= 0) return;
            string text = "-" + t.Sum.ToString("N0") + (t.Crit && line == 0f ? "!" : "");
            Font font = _fTally[Math.Min(_fTally.Length - 1, (int)(t.Pop * _fTally.Length))];
            float half = g.MeasureString(text, font).Width * 0.5f, x = bar.Right + 10f + half;
            if (x + half > wide) x = bar.X - 10f - half;
            Ink.Write(g, text, font, Color.FromArgb((int)(255 * t.Seen), color), x, bar.Y + bar.Height * 0.5f + line * NameFont.Size * 1.6f - (1f - t.Seen) * 14f * U, true);
        }
    }

    // =========================================================================
    // THE SKILLS IN THE ROOM BATTLE, on the desktop. They are there for everybody who is in a room with friends: whoever has
    // not turned PK on sees them and can be hit as well. The mascots fly in windows of their own and draw what belongs to
    // their bodies there. All that flies about between them is drawn on a glass above, which is only there while it is needed.
    // =========================================================================
    internal sealed class PkRoomFight : IDisposable
    {
        public readonly Rectangle Area;                 // the screen the room battle is on
        public readonly PkArena Arena;
        public readonly PkScene Scene;
        public PkGlass Glass { get; private set; }

        // Only while PK is on: the skill whose key is down, and where the cursor is in the arena.
        public int Held = -1;
        public PointF Cursor;

        private readonly Dictionary<PkFighter, RectangleF> _bars = new Dictionary<PkFighter, RectangleF>();
        private bool _painted;
        private float _idle;

        public event Action GlassShown;                 // it has just come up and belongs above the mascots

        public PkRoomFight(DragonStateData state, DragonAssetBundle assets, DragonRoomManager room, Rectangle area)
        {
            Area = area;
            Arena = new PkArena(state, room, PkPlace.Desktop);
            // Friends tell where they are as a part of the screen, so on a wider screen everything lies further apart.
            Scene = new PkScene(Arena, assets, area.Width / PkArena.ViewWidth, area.Height / PkArena.ViewHeight, SizeOfTexts(area.Height));
            Arena.Open();
        }

        public static float SizeOfTexts(int height) { return Math.Max(0.74f, Math.Min(1.35f, height / 860f)); }

        public void Dispose()
        {
            Arena.Close();
            Arena.Forget();
            Scene.Dispose();
            if (Glass != null) Glass.Dispose();
        }

        public PkFighter Find(string uid)
        {
            foreach (PkFighter f in Arena.Fighters) if (f.Uid == uid) return f;
            return null;
        }

        public PointF ToScreen(float x, float y) { return new PointF(Area.Left + Scene.ToX(x), Area.Top + Scene.ToY(y)); }
        public PointF ToArena(float px, float py) { return new PointF((px - Area.Left) / Scene.Kx, (py - Area.Top) / Scene.Ky); }

        // The window of a mascot tells where it has flown.
        public void Locate(PkFighter f, Dragon3DRenderer r, float headX, float headY, float side, float scale, bool atNest)
        {
            PointF off = PkScene.HeadFrom(r, side, scale), mouth = r.GetMouthWorldPos(scale), at = ToArena(headX - off.X, headY - off.Y);
            float size = scale / Math.Max(0.01f, PkScene.SizeOf(r.Kind, f.Form, r) * Scene.K);
            Arena.Put(f, at.X, at.Y, ToArena(mouth.X, mouth.Y), r.FacingSign, Math.Max(0.7f, Math.Min(2f, size)), atNest);
            // As it is drawn over its head, with the phoenix's sign beside it.
            _bars[f] = new RectangleF(headX - Area.Left - 63f, headY - Area.Top - Math.Max(Math.Max(46f, 56f * scale), r.HeadRoom + 13f), f.Kind == MascotKind.Phoenix ? 184f : 126f, 12.5f);
        }

        public void DrawAura(PkFighter f, Graphics g, LayeredCanvas canvas, int winX, int winY, bool behind)
        {
            Scene.DrawAura(f, g, canvas, winX - Area.Left, winY - Area.Top, behind);
        }

        // After all mascots have moved.
        public void Step(float dt)
        {
            Arena.Step(dt);
            Scene.Step(dt);
            PkFighter me = Arena.Me;
            bool fallen = Arena.Steered && !me.Alive && me.RespawnLeft > 0f, range = Held >= 0 && me.Alive;
            bool busy = range || fallen || Scene.Busy;
            if (!busy && !_painted)
            {
                _idle += dt;
                if (_idle > 2f && Glass != null && Glass.Visible) Glass.Hide();
                return;
            }
            _idle = 0f;
            _painted = busy;        // once more after everything is over, to wipe the glass
            if (Glass == null)
            {
                Glass = new PkGlass(Area);
                Glass.Canvas.Quick = true;
            }
            Draw(me, range, fallen);
            Glass.Put(255);
            if (Glass.Visible) return;
            Glass.Show();
            if (GlassShown != null) GlassShown();
        }

        private void Draw(PkFighter me, bool range, bool fallen)
        {
            LayeredCanvas canvas = Glass.Canvas;
            using (Graphics g = canvas.BeginFrame())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                if (range) Scene.DrawRange(g, me, Held, Cursor);
                Scene.DrawRock(g);
                g.Flush(FlushIntention.Sync);
                Scene.DrawGround(g, canvas, false, null);
                Scene.DrawFire(g, canvas, false);
                canvas.Finish(g);
                RectangleF bar;
                foreach (PkFighter f in Arena.Fighters) if (_bars.TryGetValue(f, out bar)) Scene.DrawWords(g, f, bar, canvas.Width);
                if (fallen) Scene.Ink.Write(g, "HỒI SINH SAU " + Math.Max(1, (int)Math.Ceiling(me.RespawnLeft)), Scene.HugeFont, Color.FromArgb(255, 214, 120), canvas.Width * 0.5f, canvas.Height * 0.40f, false);
            }
        }
    }
}
