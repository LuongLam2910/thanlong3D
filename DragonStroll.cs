using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // THE DRAGON AT HOME. On its nest it moves like an Eastern divine dragon: mostly poised and serene, occasionally
    // taking a slow, weighty, sinuous prowl around the lotus cushion before curling inward to sleep. Its trunk follows
    // the 3D ellipse of the cloud while its head leads turns smoothly so the painted face stays crisp and heroic.
    // =========================================================================
    internal partial class Dragon3DRenderer
    {
        private enum Homely { Stand, Walk, Settle, Sleep, Rise }

        private const float LieHeight = 13f;        // spine above the cloud cushion while coiled asleep, at scale 1
        private const float StandHeight = 39f;      // low, grounded serpentine prowl height so all four claws plant into the cloud
        private const float Stride = 34f;           // distance a planted claw carries the body during one step
        private const float Planted = 0.68f;        // share of a gait cycle during which each foot stays planted

        private bool _home;                 // laid out on the nest
        private Homely _mood;
        private float _moodLeft, _homeTime;
        private double _along;              // where the chest is on the circle, in radians: PI/2 = nearest to the viewer
        private float _course = 1f;         // +1 = growing angles (walks left on the near side, right on the far side)
        private float _neckArc = 0.5f, _wide = 1f;
        private float _pace, _step, _upright, _nod;
        private readonly float[] _tall = new float[MaxSpineJoints], _round = new float[MaxSpineJoints];
        private readonly float[] _neckWay = new float[MaxSpineJoints];
        // Whatever the pose jumps by when the dragon comes or goes is kept here and fades away.
        private readonly float[] _slipX = new float[MaxSpineJoints], _slipY = new float[MaxSpineJoints], _slipZ = new float[MaxSpineJoints], _slipA = new float[MaxSpineJoints];
        private float _slipAge = 9f;
        private float _homeLegs;            // 0..1: how much the legs are held for walking instead of flying
        private const float SlipLasts = 1.5f;

        // Can this mascot live on the nest, or does it only rest there?
        public bool Strolls { get { return Kind == MascotKind.Dragon; } }
        public bool IsHome { get { return _home; } }
        public bool HomeAsleep { get { return _home && (_mood == Homely.Sleep || _mood == Homely.Settle && _upright < 0.35f); } }
        public float HomeUpright { get { return _home ? _upright : 1f; } }

        // The cloud it walks on; it steams gently under its feet.
        public NestCloud Ground;

        private bool Loose { get { return _home || _slipAge < SlipLasts; } }

        // Track radius well inside the 92-unit cloud seat so claws, neck and tail never hang off into empty air.
        private static float Circle(float scale, int jointCount, float nestScale)
        {
            float seatTrack = NestCloud.SeatRadius * 0.67f * nestScale;
            float maxTrack = NestCloud.SeatRadius * 0.73f * nestScale;
            return Math.Min(maxTrack, Math.Max(seatTrack, jointCount * 9.8f * scale / 5.3f));
        }

        private static int Chest(int jointCount) { return Math.Min(jointCount - 3, Math.Max(4, (int)(jointCount * 0.26f))); }

        // How much smaller it makes itself at home so its whole serpentine body fits comfortably on the cloud cushion.
        public static float HomeShrink(float scale, int jointCount, float nestScale)
        {
            float room = NestCloud.SeatRadius * 0.67f * nestScale * 5.25f;
            return Math.Max(0.28f, Math.Min(1f, room / Math.Max(1f, jointCount * 9.8f * scale)));
        }

        // The arc of the track its neck reaches over, placing the head right in front when landing.
        private static float NeckArc(float scale, int jointCount, float circle)
        {
            return Chest(jointCount) * 8.8f * scale / Math.Max(8f, circle);
        }

        // Where its head will be once it has landed, seen from the middle of the seat.
        public PointF LandingSpot(float scale, int jointCount, float nestScale)
        {
            return new PointF(0f, Circle(scale, jointCount, nestScale) * NestCloud.Tilt - (StandHeight + 24f) * scale);
        }

        // Lands on the near side of the cloud, looking the way it came.
        public void ComeHome(float facing, float scale, int jointCount, float nestScale)
        {
            _home = true;
            FacingSign = facing >= 0f ? 1f : -1f;
            _turn.Reset(FacingSign);
            _course = FacingSign >= 0f ? -1f : 1f;
            _neckArc = NeckArc(scale, jointCount, Circle(scale, jointCount, nestScale));
            _along = Math.PI * 0.5 - _course * _neckArc * 0.85f;
            _mood = Homely.Stand;
            _moodLeft = 4.8f + 2.2f * (float)_rng.NextDouble();
            _pace = _nod = 0f;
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

        // ------------------------------------------------------------ calm, royal rhythm

        private void StepMood(float dt, bool drowsy)
        {
            _homeTime += dt;
            _moodLeft -= dt;
            float goal = 0f;
            float tireAt = drowsy ? 14f : 26f;
            switch (_mood)
            {
                case Homely.Stand:
                    if (_moodLeft > 0f) break;
                    if (_homeTime >= tireAt) Feel(Homely.Settle, 2.2f);
                    else Feel(Homely.Walk, 5.8f + 4.2f * (float)_rng.NextDouble());
                    break;
                case Homely.Walk:
                    goal = 1f;
                    if (_moodLeft > 0f) break;
                    // Pauses anywhere along the flattering front presentation arc of the cloud.
                    float front = (float)Math.IEEERemainder(_along + _course * _neckArc * 0.85f - Math.PI * 0.5, Math.PI * 2.0);
                    if (Math.Abs(front) < 0.85f)
                    {
                        if (_homeTime >= tireAt) Feel(Homely.Settle, 2.2f);
                        else Feel(Homely.Stand, 5.5f + 4.5f * (float)_rng.NextDouble());
                    }
                    break;
                case Homely.Settle:
                    if (_moodLeft <= 0f) Feel(Homely.Sleep, (drowsy ? 75f : 34f) + 16f * (float)_rng.NextDouble());
                    break;
                case Homely.Sleep:
                    if (_moodLeft <= 0f) Feel(Homely.Rise, 2.0f);
                    break;
                case Homely.Rise:
                    if (_moodLeft > 0f) break;
                    _homeTime = 0f;
                    Feel(Homely.Stand, 4.8f + 2.5f * (float)_rng.NextDouble());
                    break;
            }
            // Weighty, unhurried acceleration and deceleration.
            _pace += (goal - _pace) * (1f - (float)Math.Exp(-dt * 1.75f));
            if (goal == 0f && _pace < 0.004f) _pace = 0f;
            bool lies = _mood == Homely.Settle || _mood == Homely.Sleep;
            _upright += ((lies ? 0f : 1f) - _upright) * (1f - (float)Math.Exp(-dt * (lies ? 1.8f : 2.2f)));

            float targetNod = lies ? 0f
                : 1.8f * (float)Math.Sin(_animTime * 1.05) + (_mood == Homely.Stand ? 2.1f * (float)Math.Sin(_animTime * 0.52 + 1.0) : 0f);
            _nod += (targetNod - _nod) * (1f - (float)Math.Exp(-dt * 4.2f));
        }

        private void Feel(Homely mood, float seconds)
        {
            _mood = mood;
            _moodLeft = seconds;
        }

        // ------------------------------------------------------------ the serpentine pose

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

            float baseCircle = Circle(scale, jointCount, nestScale);
            float up = _upright * _upright * (3f - 2f * _upright);
            // Coils inward snugly over the golden lotus seal as it settles to sleep.
            float circle = baseCircle * (0.80f + 0.20f * up);
            _wide = circle;
            _neckArc = NeckArc(scale, jointCount, baseCircle);

            // Calm, majestic prowl: ~14-16s per full revolution, ~1.1 deliberate footsteps per second.
            float walkScale = Math.Min(scale, baseCircle / 62f);
            float speed = 27f * walkScale * _pace;
            _along += _course * speed * dt / Math.Max(12f, circle);
            _step += speed * dt / Math.Max(4f, Stride * walkScale / Planted);
            _step -= (float)Math.Floor(_step);

            float thick = UseStarRegaliaDefaults ? DragonCatalog.Get(_dragonStar).BodyThickRatio : 1f;
            float ground = LieHeight * thick;
            float reach = StandHeight * (UseStarRegaliaDefaults ? 0.90f + 0.025f * _dragonStar : 1f);
            int chest = Chest(jointCount), hip = Math.Min(jointCount - 3, Math.Max(chest + 4, (int)(jointCount * 0.66f)));
            float breath = (float)Math.Sin(_animTime * 1.35);

            for (int i = 0; i < jointCount; i++)
            {
                float h;
                if (i <= chest)
                {
                    // Poised S-curved Eastern dragon neck; rises slightly prouder on the far arc so the chin clears the foreground body coil.
                    float n = 1f - i / (float)chest;
                    float farLift = Math.Max(0f, -(float)Math.Sin(_along + _course * _neckArc * 0.5f)) * 11f;
                    float awakeH = reach + (23f + farLift + 3.5f * _pace) * n * n * (3f - 2f * n) + 2.2f * (float)Math.Sin(_animTime * 1.35 - n * 1.5) * n;
                    float sleepH = ground + 1.2f * breath * (1f - n) + 9.5f * n * n * (3f - 2f * n);
                    h = awakeH * up + sleepH * (1f - up);
                }
                else if (i <= hip)
                {
                    // Gentle nine-bend serpentine arch along the back, undulating smoothly once per stride.
                    float b = (i - chest) / (float)(hip - chest);
                    float arch = 6.5f * (float)Math.Sin(b * Math.PI);
                    float wave = 2.0f * _pace * (float)Math.Sin(_step * Math.PI * 2.0 - b * Math.PI * 1.3)
                               + 1.6f * (1f - _pace) * (float)Math.Sin(_animTime * 1.2 - b * 2.0);
                    float awakeH = reach + arch + wave;
                    float sleepH = ground + (2.4f + 1.4f * breath) * (float)Math.Sin(b * Math.PI);
                    h = awakeH * up + sleepH * (1f - up);
                }
                else
                {
                    // The tail flows gracefully down toward the cloud and curls its fiery plume tip softly upward.
                    float b = (i - hip) / (float)Math.Max(1, jointCount - 1 - hip);
                    float awakeH = reach - 23f * (float)Math.Sin(b * Math.PI * 0.72f) + 7.5f * b * b
                                 + 3.2f * b * (float)Math.Sin(_animTime * 1.55 - b * 2.6);
                    float sleepH = ground * (1f - 0.30f * b) + 2.0f * b * (float)Math.Sin(_animTime * 0.9 - b * 1.8);
                    h = awakeH * up + sleepH * (1f - up);
                }
                _tall[i] = h * scale;
            }

            // Slightly more compact spacing when coiled asleep so the body nestles comfortably on the lotus cushion.
            float spacing = (9.4f + 0.8f * up) * scale;
            float angle = (float)Math.IEEERemainder(_along, Math.PI * 2.0);
            LayJoint(chest, angle, circle, seat);
            for (int i = chest + 1; i < jointCount; i++)
            {
                float b = (i - chest) / (float)Math.Max(1, jointCount - 1 - chest);
                float tailEase = i > hip ? (i - hip) / (float)Math.Max(1, jointCount - 1 - hip) : 0f;
                // Relax angular wrap slightly near the tail tip and flare gently so the tail plume sweeps visibly instead of bunching end-on.
                angle -= _course * Flat(spacing, _tall[i] - _tall[i - 1]) * (1f - 0.26f * tailEase * tailEase * up) / Math.Max(12f, circle);
                float swing = (float)Math.Sin(_step * Math.PI * 2.0 - b * 4.2) * 3.8f * _pace
                            + (float)Math.Sin(_animTime * 1.25 - b * 3.4) * 3.5f * b * b * up
                            + 8.5f * tailEase * tailEase * up;
                LayJoint(i, angle, circle + swing * Math.Min(1f, b * 2.5f) * scale, seat);
            }

            // The neck curves smoothly with the cloud cushion instead of shooting tangentially off the edge.
            float chestWay = Around(chest);
            _neckWay[chest] = chestWay;
            for (int i = chest - 1; i >= 0; i--)
            {
                float n = 1f - i / (float)chest;
                float sway = 0.05f * (float)Math.Sin(_step * Math.PI * 2.0 + 0.7) * _pace;
                float neckCurve = 0.90f + 0.14f * (1f - up);
                float heading = chestWay + _course * (chest - i) * spacing * neckCurve / Math.Max(12f, circle) + sway * n;
                float flat = Flat(spacing, _tall[i] - _tall[i + 1]);
                float z = _depth[i + 1] + (float)Math.Sin(heading) * flat;
                Jx[i] = Jx[i + 1] + (float)Math.Cos(heading) * flat;
                _depth[i] = z;
                Jy[i] = seat.Y + z * NestCloud.Tilt - _tall[i];
                _neckWay[i] = heading;
                Jz[i] = Range(z / Math.Max(1f, circle), -1f, 1f) * 0.45f;
            }

            // Head presentation: faces along the screen vector from chest to head (Jx[0] - Jx[chest]) so the snout never folds
            // backward into its own neck, and swings smoothly across the front via TurnMotion when crossing from one side to the other.
            float neckDx = (Jx[0] - Jx[chest]) / Math.Max(0.2f, scale);
            if (neckDx > 3.5f) FacingSign = 1f;
            else if (neckDx < -3.5f) FacingSign = -1f;
            _turn.Step(dt, FacingSign);
            _way[0] = _turn.HeadingAt(0f);
            for (int i = 1; i < chest; i++)
            {
                float t = i / (float)chest;
                t = t * t * (3f - 2f * t);
                float lead = _turn.HeadingAt(i * 0.011f).Angle;
                float diff = (float)Math.IEEERemainder(_neckWay[i] - lead, Math.PI * 2.0);
                _way[i] = Heading.Round(lead + diff * t);
            }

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
            if (_slipAge < SlipLasts)
            {
                for (int i = 0; i < jointCount; i++) AddSlip(i, SlipLeft(_slipAge, i));
                _way[0] = _turn.HeadingAt(0f);
            }
            AimJoints(jointCount);

            _pitch[0] = _nod + 3.0f * up + (1f - up) * 1.5f;
            Jang[0] = FacingSign >= 0f ? _pitch[0] : 180f - _pitch[0];

            float moved = dt > 0f ? (float)Math.Sqrt((Jx[0] - oldX) * (Jx[0] - oldX) + (Jy[0] - oldY) * (Jy[0] - oldY)) / dt : 0f;
            StepSleepBubbles(dt, Jx[0], Jy[0], scale);
            StepWhiskers(dt, Jx[0], Jy[0], scale, whiskerCode);
            StepEyeTrail(dt, Jx[0], Jy[0], scale);
            StepWardrobe(dt, scale, jointCount, Math.Min(moved, 90f));
            StepParticles(dt, realm, scale, Math.Min(moved, 90f), jointCount);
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
            Jz[i] = Range(z / Math.Max(1f, circle), -1f, 1f) * 0.45f;
        }

        private float Around(int i) { return _way[i].Angle; }

        // ------------------------------------------------------------ watertight depth-sorted drawing

        private struct Slab
        {
            public int Kind;                    // 0 = trunk span, 1 = front leg, 2 = hind leg
            public int FirstStation, LastStation;
            public float HeadJoint, TailJoint;
            public float Side, Near;
        }
        private readonly List<Slab> _slabs = new List<Slab>();

        // Trunk and legs sorted back-to-front by 3D depth, using exact non-overlapping station spans so fins never double-darken.
        private void DrawTrunkAtHome(DragonPaletteSprites sprites, int slots, PremulTextureBuffer tex, int winX, int winY, float scale, int jointCount,
            int armor, int robe, int claw, LegSet legs, int clipW, int clipH)
        {
            _slabs.Clear();
            const int span = 8;
            for (int s0 = 0; s0 < MeshStations - 1; s0 += span)
            {
                int s1 = Math.Min(MeshStations - 1, s0 + span);
                Slab s = new Slab();
                s.FirstStation = s0;
                s.LastStation = s1;
                s.TailJoint = s0 == 0 ? jointCount + 1f : _tubeJoint[s0];
                s.HeadJoint = s1 == MeshStations - 1 ? -1f : _tubeJoint[s1];
                s.Near = 0.5f * (_tubeAt[s0].Z + _tubeAt[s1].Z) + s0 * 0.015f;
                _slabs.Add(s);
            }
            for (int k = 0; k < 4; k++)
            {
                Slab s = new Slab();
                bool hind = k >= 2;
                s.Kind = hind ? 2 : 1;
                s.Side = (k & 1) == 0 ? 1f : -1f;
                int joint = hind ? legs.Hind : legs.Front;
                s.Near = _depth[joint] + s.Side * _way[joint].Cos * 24f * scale;
                _slabs.Add(s);
            }
            _slabs.Sort(delegate(Slab a, Slab b) { return a.Near.CompareTo(b.Near); });

            int collar = CollarJoint(jointCount);
            foreach (Slab s in _slabs)
            {
                if (s.Kind > 0)
                {
                    DrawLeg(sprites.Leg, slots, winX, winY, s.Kind == 2, s.Side, legs, 0, jointCount, armor, claw, clipW, clipH);
                    continue;
                }
                DrawTrunkStations(tex, s.FirstStation, s.LastStation, scale, clipW, clipH, false);
                int jHead = Math.Max(0, (int)Math.Ceiling(s.HeadJoint + 0.0001f));
                int jTail = Math.Min(jointCount - 1, (int)Math.Floor(s.TailJoint));
                if (armor > 0 && jHead <= jTail) DrawSpineArmor(winX, winY, jointCount, scale, armor, jHead, jTail);
                if (robe <= 0) continue;
                DrawSashSpan(winX, winY, jointCount, scale, robe, s.HeadJoint, s.TailJoint);
                if (collar > s.HeadJoint && collar <= s.TailJoint) DrawCollar(winX, winY, jointCount, scale, robe);
            }
        }

        // Soft contact shadow cast onto the cloud cushion beneath the dragon's coils.
        private void DrawGroundShadow(int winX, int winY, float scale, int jointCount)
        {
            float there = _home ? 1f - SlipLeft(_slipAge, 0) : 0f;
            if (there <= 0.02f) return;
            float tall = 1f + 0.35f * _upright;
            for (int i = 1; i < jointCount - 2; i += 2)
            {
                float y = Jy[i] + _tall[i] - winY;
                _lights.Shade(Jx[i] - winX, y + 2f * scale, 48f * scale * tall, 18f * scale * tall, 0f, 0.22f * there / tall);
            }
            DrawLights();
        }

        // Calm, grounded quadrupedal dragon stride: degrees the limb swings back, and how high the paw lifts.
        private float HomeSwing(bool hind, float side, out float lift)
        {
            float phase = _step + (hind ? 0.5f : 0f) + (side > 0f ? 0.5f : 0f) + (hind ? 0.08f : 0f);
            phase -= (float)Math.Floor(phase);
            const float wide = 12.5f, middle = 4.5f;
            float swing, raised = 0f;
            if (phase < Planted) swing = wide * (2f * phase / Planted - 1f);
            else
            {
                float t = (phase - Planted) / (1f - Planted);
                swing = wide * (float)Math.Cos(t * Math.PI);
                raised = 9.5f * (float)Math.Sin(t * Math.PI) * _pace;
            }
            swing = middle + swing * _pace + (hind ? 3f : -4f) * (1f - _pace);
            float level = Math.Max(-6f, FootLength * (float)Math.Cos((FootAhead - swing) * (Math.PI / 180.0)) - 55f);
            float up = _upright * _upright * (3f - 2f * _upright);
            lift = (raised + level) * up;
            _raised = raised * up;
            return swing * up + (hind ? -32f : -38f) * (1f - up);
        }

        private const float FootLength = 60f, FootAhead = 35f;
        private float _raised;

        // Subtle cloud wisps around planted claws while standing or walking.
        private void SteamFeet(int winX, int winY, float scale, LegSet legs, int jointCount)
        {
            if (Ground == null || !_home) return;
            float there = (1f - SlipLeft(_slipAge, 0)) * (0.35f + 0.65f * _upright);
            if (there < 0.05f) return;
            Ground.BeginPuffs();
            for (int k = 0; k < 4; k++)
            {
                bool hind = k >= 2;
                float side = (k & 1) == 0 ? 1f : -1f, lift;
                int joint = hind ? legs.Hind : legs.Front;
                float swing = HomeSwing(hind, side, out lift) * (float)(Math.PI / 180.0);
                Heading h = _way[joint];
                float forward = (FootLength * (float)Math.Sin(FootAhead * (Math.PI / 180.0) - swing) - 4f) * scale, aside = side * 9.5f * scale;
                float x = Jx[joint] - winX + h.Cos * forward - h.Sin * aside, z = _depth[joint] + h.Sin * forward + h.Cos * aside;
                float y = Jy[joint] + _tall[joint] - winY + (z - _depth[joint]) * NestCloud.Tilt;
                float on = there * Math.Max(0f, 1f - _raised / 8f);
                if (on <= 0.04f) continue;
                for (int i = 0; i < 3; i++)
                    Ground.Puff(x + (i - 1) * 7.5f * scale, y + (4f - (i == 1 ? 1.2f : 0f)) * scale, (5.5f + (i == 1 ? 2.0f : 0f)) * scale * (0.6f + 0.4f * on), 0.55f * on, 400 + k * 5 + i);
            }
            Ground.LayPuffs(Target, Jy[legs.Front] + _tall[legs.Front] - winY, 40f * scale);
        }
    }
}
