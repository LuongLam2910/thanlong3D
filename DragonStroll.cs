using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // THE DRAGON AT HOME. On its nest it is not always asleep: it stands up, looks around, walks along the edge of the
    // cloud with its body bent around it, and curls up again. The spine is laid along a circle that is seen a little from
    // above; everything else (skin, armour, silk, whiskers) is the same as in flight.
    // =========================================================================
    internal partial class Dragon3DRenderer
    {
        private enum Homely { Stand, Walk, Settle, Sleep, Rise }

        private const float LieHeight = 15f;        // of the spine above the ground, at scale 1
        private const float LegReach = 63f;         // from the spine down to the claws
        private const float Stride = 46f;           // how far a foot is carried back while it stands on the ground
        private const float Planted = 0.62f;        // share of a step during which the foot is on the ground

        private bool _home;                 // laid out on the nest
        private Homely _mood;
        private float _moodLeft, _homeTime;
        private double _along;              // where the chest is on the circle, in radians: a quarter turn = nearest to the viewer
        private float _course = 1f;         // +1 = towards growing angles: to the left on the near side
        private float _neckArc = 0.5f, _wide = 1f;      // see NeckArc; radius of the circle
        private float _pace, _step, _upright, _glance, _glanceTo, _glanceLeft, _nod;
        private readonly float[] _tall = new float[MaxSpineJoints], _round = new float[MaxSpineJoints];
        // Whatever the pose jumps by when the dragon comes or goes is kept here and fades away.
        private readonly float[] _slipX = new float[MaxSpineJoints], _slipY = new float[MaxSpineJoints], _slipZ = new float[MaxSpineJoints], _slipA = new float[MaxSpineJoints];
        private float _slipAge = 9f;
        private float _homeLegs;            // 0..1: how much the legs are held for walking instead of flying
        private const float SlipLasts = 1.5f;

        // Can this mascot live on the nest, or does it only rest there?
        public bool Strolls { get { return Kind == MascotKind.Dragon; } }
        public bool IsHome { get { return _home; } }
        public bool HomeAsleep { get { return _home && _mood == Homely.Sleep; } }

        // The cloud it walks on; it steams a little under its feet.
        public NestCloud Ground;

        private bool Loose { get { return _home || _slipAge < SlipLasts; } }

        private static float Circle(float scale, int jointCount, float nestScale)
        {
            // On the seat, unless it is so long that it would bite its own tail.
            return Math.Max(NestCloud.SeatRadius * 0.92f * nestScale, jointCount * 10.6f * scale / 5.0f);
        }

        private static int Chest(int jointCount) { return Math.Min(jointCount - 3, Math.Max(4, (int)(jointCount * 0.26f))); }

        // How much smaller it makes itself at home, so its body fits around the seat.
        public static float HomeShrink(float scale, int jointCount, float nestScale)
        {
            return Math.Max(0.62f, Math.Min(1f, NestCloud.SeatRadius * 0.92f * nestScale * 4.7f / (jointCount * 10.6f * scale)));
        }

        // The part of the circle its neck reaches over. The head is what should come to rest right in front.
        private static float NeckArc(float scale, int jointCount, float circle) { return Chest(jointCount) * 8.4f * scale / circle; }

        // Where its head will be once it has landed, seen from the middle of the seat.
        public PointF LandingSpot(float scale, int jointCount, float nestScale)
        {
            return new PointF(0f, Circle(scale, jointCount, nestScale) * NestCloud.Tilt - (LegReach + 34f) * scale);
        }

        // Lands on the near side of the cloud, looking the way it came.
        public void ComeHome(float facing, float scale, int jointCount, float nestScale)
        {
            _home = true;
            _course = facing >= 0f ? -1f : 1f;
            _neckArc = NeckArc(scale, jointCount, Circle(scale, jointCount, nestScale));
            _along = Math.PI * 0.5 - _course * _neckArc;
            _mood = Homely.Stand;
            _moodLeft = 2.2f;
            _pace = _glance = _glanceTo = _nod = 0f;
            _glanceLeft = 0.8f;
            _upright = 1f;
            _homeTime = 0f;
            _slipAge = 0f;
            for (int i = 0; i < MaxSpineJoints; i++) _round[i] = float.NaN;     // still to be compared with the pose it flew in
        }

        // Takes off: from the next step on it follows its head through the air again.
        private void LeaveHome()
        {
            if (!_home) return;
            _home = false;
            _turn.Reset(FacingSign);
            Heading h = _turn.HeadingAt(0f);
            for (int i = 0; i < MaxSpineJoints; i++)
            {
                _slipX[i] = Jx[i];
                _slipY[i] = Jy[i];
                _slipZ[i] = _depth[i];
                _slipA[i] = _way[i].Angle;
                _way[i] = h;
                _depth[i] = 0f;
                _pitch[i] = PitchOnScreen(Jang[i]);
                if (i == 0) continue;
                _backS[i] = (Jx[i] - Jx[i - 1]) * h.Cos;
                _backY[i] = Jy[i] - Jy[i - 1];
            }
            _slipAge = -1f;         // the step that follows turns the old pose into the difference to the new one
        }

        // How much of the difference is left for a joint: the head is free first, the tail last.
        private static float SlipLeft(float age, int i)
        {
            float t = age / (0.45f + Math.Min(1f, i / 30f) * (SlipLasts - 0.45f));
            return t >= 1f ? 0f : (1f - t) * (1f - t) * (1f + 2f * t);
        }

        // After a step in the air: blends what is left of the pose on the nest into it.
        private void FadeFromHome(float dt, int jointCount)
        {
            if (_slipAge >= SlipLasts) return;
            if (_slipAge < 0f)
            {
                for (int i = 0; i < jointCount; i++)
                {
                    _slipX[i] -= Jx[i];
                    _slipY[i] -= Jy[i];
                    _slipZ[i] -= _depth[i];
                }
                TurnSlip(jointCount);
                _slipX[0] = _slipY[0] = 0f;     // the head goes where the flight takes it
                _slipAge = 0f;
            }
            else _slipAge += dt;
            for (int i = 0; i < jointCount; i++) AddSlip(i, SlipLeft(_slipAge, i));
            AimJoints(jointCount);
        }

        // From old headings to what they differ by, without a joint turning the other way round than the one before it.
        private void TurnSlip(int jointCount)
        {
            float last = 0f;
            for (int i = 0; i < jointCount; i++)
            {
                float a = (float)Math.IEEERemainder(_slipA[i] - _way[i].Angle - last, Math.PI * 2.0);
                _slipA[i] = last = last + a;
            }
        }

        private void AddSlip(int i, float k)
        {
            if (k <= 0f) return;
            Jx[i] += _slipX[i] * k;
            Jy[i] += _slipY[i] * k;
            _depth[i] += _slipZ[i] * k;
            _way[i] = Heading.Round(_way[i].Angle + _slipA[i] * k);
        }

        // Angles of the joints from where they lie.
        private void AimJoints(int jointCount)
        {
            for (int i = 1; i < jointCount; i++)
            {
                float dx = Jx[i - 1] - Jx[i], dy = Jy[i - 1] - Jy[i], dz = _depth[i - 1] - _depth[i];
                Jang[i] = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
                _pitch[i] = (float)(Math.Atan2(dy, Math.Sqrt(dx * dx + dz * dz) + 0.001) * 180.0 / Math.PI);
            }
        }

        // ------------------------------------------------------------ what it feels like doing

        private void StepMood(float dt, bool drowsy)
        {
            _homeTime += dt;
            _moodLeft -= dt;
            float goal = 0f;
            switch (_mood)
            {
                case Homely.Stand:
                    if (_moodLeft > 0f) break;
                    // Tired after a while; nobody around, then sooner.
                    if (_homeTime > (drowsy ? 12f : 32f)) Feel(Homely.Settle, 1.6f);
                    else Feel(Homely.Walk, 9f + 8f * (float)_rng.NextDouble());
                    break;
                case Homely.Walk:
                    goal = 1f;
                    if (_moodLeft > 0f) break;
                    // Stops where it can be seen well: on the near side.
                    float round = (float)Math.IEEERemainder(_along - Math.PI * 0.5 + _course * _neckArc, Math.PI * 2.0);
                    if (Math.Abs(round) < 0.30f) Feel(Homely.Stand, 2.4f + 2.6f * (float)_rng.NextDouble());
                    break;
                case Homely.Settle:
                    if (_moodLeft <= 0f) Feel(Homely.Sleep, (drowsy ? 70f : 26f) + 14f * (float)_rng.NextDouble());
                    break;
                case Homely.Sleep:
                    if (_moodLeft <= 0f) Feel(Homely.Rise, 1.5f);
                    break;
                case Homely.Rise:
                    if (_moodLeft > 0f) break;
                    _homeTime = 0f;
                    Feel(Homely.Stand, 2.0f);
                    break;
            }
            _pace += (goal - _pace) * (1f - (float)Math.Exp(-dt * 2.6f));
            if (goal == 0f && _pace < 0.004f) _pace = 0f;
            bool lies = _mood == Homely.Settle || _mood == Homely.Sleep;
            _upright += ((lies ? 0f : 1f) - _upright) * (1f - (float)Math.Exp(-dt * (lies ? 2.6f : 3.2f)));

            // Looks about, mostly at whoever sits in front of the screen.
            _glanceLeft -= dt;
            if (_glanceLeft <= 0f)
            {
                _glanceLeft = 1.3f + 2.4f * (float)_rng.NextDouble();
                double r = _rng.NextDouble();
                _glanceTo = r < 0.30 ? 0f : (r < 0.75 ? 0.75f : -0.35f) * (_mood == Homely.Walk ? 0.55f : 1f) * (0.7f + 0.3f * (float)_rng.NextDouble());
            }
            float look = lies ? 0.12f : _glanceTo;
            _glance += (look - _glance) * (1f - (float)Math.Exp(-dt * 3.0f));
            _nod += ((lies ? 0f : 2.2f * (float)Math.Sin(_animTime * 1.3) + (_mood == Homely.Stand ? 2.5f * (float)Math.Sin(_animTime * 0.63 + 1.0) : 0f)) - _nod) * (1f - (float)Math.Exp(-dt * 5f));
        }

        private void Feel(Homely mood, float seconds)
        {
            _mood = mood;
            _moodLeft = seconds;
        }

        // ------------------------------------------------------------ the pose

        // One step on the nest. seat: the middle of its top on screen. Moves the head as well; read Jx[0], Jy[0] afterwards.
        public void StepHome(float dt, PointF seat, float nestScale, float scale, int jointCount, bool drowsy, int whiskerCode, RealmInfo realm)
        {
            float oldX = Jx[0], oldY = Jy[0];
            bool arrives = float.IsNaN(_round[0]);
            if (arrives)
                for (int i = 0; i < jointCount; i++) { _slipX[i] = Jx[i]; _slipY[i] = Jy[i]; _slipZ[i] = _depth[i]; _slipA[i] = _way[i].Angle; }

            StepHeadTimers(dt);
            StepMood(dt, drowsy);
            _homeLegs += (1f - _homeLegs) * (1f - (float)Math.Exp(-dt * 6f));
            float circle = Circle(scale, jointCount, nestScale);
            _wide = circle;
            _neckArc = NeckArc(scale, jointCount, circle);
            float speed = 130f * scale * _pace;
            _along += _course * speed * dt / circle;
            _step += speed * dt / (Stride * scale / Planted);
            _step -= (float)Math.Floor(_step);

            float up = _upright * _upright * (3f - 2f * _upright), thick = UseStarRegaliaDefaults ? DragonCatalog.Get(_dragonStar).BodyThickRatio : 1f;
            float ground = LieHeight * thick, reach = LegReach * (UseStarRegaliaDefaults ? 0.88f + 0.03f * _dragonStar : 1f);
            int chest = Chest(jointCount), hip = Math.Min(jointCount - 3, Math.Max(chest + 4, (int)(jointCount * 0.66f)));
            float breath = (float)Math.Sin(_animTime * 1.5);
            for (int i = 0; i < jointCount; i++)
            {
                float h;
                if (i <= chest)
                {
                    // The neck rises in an S to the head; asleep the head lies on the cloud.
                    float n = 1f - i / (float)chest;
                    h = reach + (40f + 9f * _pace) * n * n * (3f - 2f * n) + 3f * (float)Math.Sin(_animTime * 1.7 - n * 1.6) * n;
                    h = h * up + (ground + 1.5f * breath * (1f - n) + 15f * n * n * (3f - 2f * n)) * (1f - up);
                }
                else if (i <= hip)
                {
                    float b = (i - chest) / (float)(hip - chest);
                    h = reach + 5f * (float)Math.Sin(b * Math.PI) + 4.5f * _pace * (float)Math.Sin(_step * Math.PI * 4.0 + b * Math.PI);
                    h = h * up + (ground + (3f + 1.6f * breath) * (float)Math.Sin(b * Math.PI)) * (1f - up);
                }
                else
                {
                    // The tail sinks a little and lifts its tip, which waves.
                    float b = (i - hip) / (float)Math.Max(1, jointCount - 1 - hip);
                    h = reach - 26f * (float)Math.Sin(Math.Min(1f, b * 1.35f) * Math.PI * 0.62f) + 30f * b * b * b + 6f * b * (float)Math.Sin(_animTime * 2.2 - b * 3.0);
                    h = h * up + (ground * (1f - 0.35f * b) + 3f * b * (float)Math.Sin(_animTime * 1.0 - b * 2.0)) * (1f - up);
                }
                _tall[i] = h * scale;
            }

            // The body follows the circle, swinging from side to side with the steps.
            float spacing = 10.6f * scale, angle = (float)Math.IEEERemainder(_along, Math.PI * 2.0);
            LayJoint(chest, angle, circle, seat);
            for (int i = chest + 1; i < jointCount; i++)
            {
                float b = (i - chest) / (float)Math.Max(1, jointCount - 1 - chest);
                angle -= _course * Flat(spacing, _tall[i] - _tall[i - 1]) / circle;
                float swing = (float)Math.Sin(_step * Math.PI * 2.0 - b * 5.0) * 8f * _pace + (float)Math.Sin(_animTime * 1.6 - b * 4.0) * 5f * b * b * up;
                LayJoint(i, angle, circle + swing * Math.Min(1f, b * 3f) * scale, seat);
            }
            // The neck leaves the circle: it turns to where the dragon looks.
            float heading = Around(chest);
            for (int i = chest - 1; i >= 0; i--)
            {
                float n = 1f - i / (float)chest, sway = 0.10f * (float)Math.Sin(_step * Math.PI * 2.0 + 0.8) * _pace;
                heading = Around(chest) + _course * (chest - i) * spacing * 0.8f / circle * (0.6f + 0.5f * (1f - up)) + TowardsViewer(Around(chest)) * _glance * n * n * 0.8f + sway * n;
                float flat = Flat(spacing, _tall[i] - _tall[i + 1]);
                float z = _depth[i + 1] + (float)Math.Sin(heading) * flat;
                Jx[i] = Jx[i + 1] + (float)Math.Cos(heading) * flat;
                _depth[i] = z;
                Jy[i] = seat.Y + z * NestCloud.Tilt - _tall[i];
                _way[i] = Heading.Round(heading);
                Jz[i] = Range(z / circle, -1f, 1f) * 0.45f;
            }
            float face = heading + TowardsViewer(heading) * _glance * 0.45f;
            // Seen from the side the face is at its finest, straight from the front it is flat: it dwells on the one and swings
            // quickly through the other.
            face += 0.40f * (float)Math.Sin(2.0 * (face - Math.PI * 0.5));
            _way[0] = Heading.Round(face);

            if (arrives)
            {
                for (int i = 0; i < jointCount; i++)
                {
                    _slipX[i] -= Jx[i];
                    _slipY[i] -= Jy[i];
                    _slipZ[i] -= _depth[i];
                    _round[i] = 0f;
                }
                TurnSlip(jointCount);
                _slipAge = 0f;
            }
            else if (_slipAge < SlipLasts) _slipAge += dt;
            if (_slipAge < SlipLasts) for (int i = 0; i < jointCount; i++) AddSlip(i, SlipLeft(_slipAge, i));
            AimJoints(jointCount);

            if (_way[0].Cos > 0.12f) FacingSign = 1f;
            else if (_way[0].Cos < -0.12f) FacingSign = -1f;
            _pitch[0] = _nod + 4f * up + (1f - up) * 1f;
            Jang[0] = FacingSign >= 0f ? _pitch[0] : 180f - _pitch[0];

            float moved = dt > 0f ? (float)Math.Sqrt((Jx[0] - oldX) * (Jx[0] - oldX) + (Jy[0] - oldY) * (Jy[0] - oldY)) / dt : 0f;
            StepSleepBubbles(dt, Jx[0], Jy[0], scale);
            StepWhiskers(dt, Jx[0], Jy[0], scale, whiskerCode);
            StepEyeTrail(dt, Jx[0], Jy[0], scale);
            StepWardrobe(dt, scale, jointCount, Math.Min(moved, 120f));
            StepParticles(dt, realm, scale, Math.Min(moved, 120f), jointCount);
        }

        private static float Flat(float spacing, float rise) { return (float)Math.Sqrt(Math.Max(spacing * spacing * 0.12f, spacing * spacing - rise * rise)); }

        private void LayJoint(int i, float angle, float circle, PointF seat)
        {
            float z = (float)Math.Sin(angle) * circle;
            Jx[i] = seat.X + (float)Math.Cos(angle) * circle;
            Jy[i] = seat.Y + z * NestCloud.Tilt - _tall[i];
            _depth[i] = z;
            _round[i] = angle;
            _way[i] = Heading.Round(angle + _course * (float)Math.PI * 0.5f);
            Jz[i] = Range(z / circle, -1f, 1f) * 0.45f;
        }

        private float Around(int i) { return _way[i].Angle; }

        // Which way to turn the head from there to face the viewer: +1 or -1, softly 0 when it does already.
        private static float TowardsViewer(float heading)
        {
            float off = (float)Math.IEEERemainder(Math.PI * 0.5 - heading, Math.PI * 2.0);
            return Range(off * 1.2f, -1f, 1f);
        }

        // ------------------------------------------------------------ drawing it

        private struct Slab { public int Kind, Head, Tail; public float Side, Near; }     // Kind 0 = trunk, 1 = front leg, 2 = hind leg
        private readonly List<Slab> _slabs = new List<Slab>();

        // Trunk and legs in the order of their distance: what lies on the far side of the cloud first.
        private void DrawTrunkAtHome(DragonPaletteSprites sprites, int slots, PremulTextureBuffer tex, int winX, int winY, float scale, int jointCount,
            int armor, int robe, int claw, LegSet legs, int clipW, int clipH)
        {
            _slabs.Clear();
            const int slab = 4;
            for (int head = 0; head < jointCount; head += slab)
            {
                int tail = Math.Min(jointCount - 1, head + slab - 1);
                Slab s = new Slab();
                s.Head = head;
                s.Tail = tail;
                s.Near = 0.5f * (_depth[head] + _depth[tail]) - head * 0.02f;
                _slabs.Add(s);
            }
            for (int k = 0; k < 4; k++)
            {
                Slab s = new Slab();
                bool hind = k >= 2;
                s.Kind = hind ? 2 : 1;
                s.Side = (k & 1) == 0 ? 1f : -1f;
                s.Head = 0;
                s.Tail = jointCount;
                int joint = hind ? legs.Hind : legs.Front;
                s.Near = _depth[joint] + s.Side * _way[joint].Cos * 26f * scale;
                _slabs.Add(s);
            }
            _slabs.Sort(delegate(Slab a, Slab b) { return a.Near.CompareTo(b.Near); });

            int collar = CollarJoint(jointCount);
            foreach (Slab s in _slabs)
            {
                if (s.Kind > 0)
                {
                    DrawLeg(sprites.Leg, slots, winX, winY, s.Kind == 2, s.Side, legs, s.Head, s.Tail, armor, claw, clipW, clipH);
                    continue;
                }
                DrawTrunk(tex, s.Tail, s.Head, scale, clipW, clipH, false);
                if (armor > 0) DrawSpineArmor(winX, winY, jointCount, scale, armor, s.Head, s.Tail);
                if (robe <= 0) continue;
                DrawSash(winX, winY, jointCount, scale, robe, s.Head, s.Tail);
                if (collar >= s.Head && collar <= s.Tail) DrawCollar(winX, winY, jointCount, scale, robe);
            }
        }

        // The shadow it throws on the cloud, before anything of it is drawn.
        private void DrawGroundShadow(int winX, int winY, float scale, int jointCount)
        {
            float there = _home ? 1f - SlipLeft(_slipAge, 0) : 0f;
            if (there <= 0.02f) return;
            float tall = 1f + 0.5f * _upright;
            for (int i = 1; i < jointCount - 2; i += 3)
            {
                float y = Jy[i] + _tall[i] - winY;
                _lights.Shade(Jx[i] - winX, y, 52f * scale * tall, 20f * scale * tall, 0f, 0.20f * there / tall);
            }
            DrawLights();
        }

        // How a leg is held on the nest: degrees it swings back, and how high it is lifted.
        private float HomeSwing(bool hind, float side, out float lift)
        {
            float phase = _step + (hind ? 0.5f : 0f) + (side > 0f ? 0.5f : 0f) + (hind ? 0.08f : 0f);
            phase -= (float)Math.Floor(phase);
            const float wide = 20f, middle = 12f;
            float swing, raised = 0f;
            if (phase < Planted) swing = wide * (2f * phase / Planted - 1f);
            else
            {
                float t = (phase - Planted) / (1f - Planted);
                swing = wide * (float)Math.Cos(t * Math.PI);
                raised = 16f * (float)Math.Sin(t * Math.PI) * _pace;
            }
            swing = middle + swing * _pace + (hind ? 3f : -7f) * (1f - _pace);
            // The foot stays level while the leg swings: the hip gives way.
            float level = Math.Max(-10f, FootLength * (float)Math.Cos((FootAhead - swing) * (Math.PI / 180.0)) - 60f);
            float up = _upright * _upright * (3f - 2f * _upright);
            lift = (raised + level) * up;
            _raised = raised * up;
            return swing * up + (hind ? -44f : -50f) * (1f - up);       // lying down it stretches them out in front
        }

        private const float FootLength = 68f, FootAhead = 36f;      // from the hip to the claws: how far, and how many degrees ahead of straight down
        private float _raised;          // how high the foot HomeSwing was asked for last is in the air

        // Little clouds under its feet.
        private void SteamFeet(int winX, int winY, float scale, LegSet legs, int jointCount)
        {
            if (Ground == null || !_home) return;
            float there = 1f - SlipLeft(_slipAge, 0);
            if (there < 0.05f) return;
            Ground.BeginPuffs();
            for (int k = 0; k < 4; k++)
            {
                bool hind = k >= 2;
                float side = (k & 1) == 0 ? 1f : -1f, lift;
                int joint = hind ? legs.Hind : legs.Front;
                float swing = HomeSwing(hind, side, out lift) * (float)(Math.PI / 180.0);
                Heading h = _way[joint];
                float forward = (FootLength * (float)Math.Sin(FootAhead * (Math.PI / 180.0) - swing) - 4f) * scale, aside = side * 11f * scale;
                float x = Jx[joint] - winX + h.Cos * forward - h.Sin * aside, z = _depth[joint] + h.Sin * forward + h.Cos * aside;
                float y = Jy[joint] + _tall[joint] - winY + (z - _depth[joint]) * NestCloud.Tilt;
                float on = there * Math.Max(0f, 1f - _raised / 10f);
                for (int i = 0; i < 3; i++)
                    Ground.Puff(x + (i - 1) * 8.5f * scale, y + (3f - (i == 1 ? 1.5f : 0f)) * scale, (6.5f + (i == 1 ? 2.2f : 0f)) * scale * (0.55f + 0.45f * on), 0.88f * on, 400 + k * 5 + i);
            }
            if (_upright < 0.95f)
            {
                // Lying down it sinks in along its whole length.
                float low = (1f - _upright) * there;
                for (int i = 1; i < jointCount - 1; i += 2)
                {
                    float y = Jy[i] + _tall[i] - winY;
                    Ground.Puff(Jx[i] - winX + _way[i].Cos * 3f * scale, y + 7f * scale, (7.5f + 2.5f * Flicker01(i)) * scale, 0.85f * low * Range((_depth[i] / Math.Max(1f, _wide) - 0.40f) / 0.3f, 0f, 1f), 430 + i);
                }
            }
            Ground.LayPuffs(Target, Jy[legs.Front] + _tall[legs.Front] - winY, 40f * scale);
        }

        private static float Flicker01(int i) { return 0.5f + 0.5f * (float)Math.Sin(i * 12.9898); }
    }
}
