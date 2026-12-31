using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // CLOTH, HAIR AND TAIL: a net of points that wants to keep its shape, but lags behind, swings and lies on the body.
    // The upper row is sewn on. X right, Y down, Z towards the viewer, in the pixels of WukongRig.
    // =========================================================================
    internal sealed class WukongCloth
    {
        public readonly int Across, Rows;
        public readonly V3[] P, Goal;
        public V3[] Out;                        // for cloth all around him: which way each point has to give way
        private readonly V3[] _old;
        private readonly float[] _long;         // between two rows, for each column
        public float Stiff = 5f, Limp = 1.6f;   // how strongly it is drawn back to its shape, at the top and at the end
        public float Weight = 700f, Air = 1f;
        public float Bend;                      // 0 = folds as it likes; towards 1 it keeps the bow of its shape
        public float Stray;                     // how far its end may be thrown from its shape, 0 = anywhere
        private bool _set;

        public WukongCloth(int across, int rows)
        {
            Across = across;
            Rows = rows;
            P = new V3[across * rows];
            Goal = new V3[across * rows];
            _old = new V3[across * rows];
            _long = new float[across];
        }

        public void Reset() { _set = false; }

        // push: what the air and the way he moves do to it, in pixels per second squared. solid: pairs of points with a radius.
        public void Step(float dt, V3 push, V3[] solid, float[] thick, int solids)
        {
            if (!_set)
            {
                for (int i = 0; i < P.Length; i++) P[i] = _old[i] = Goal[i];
                _set = true;
                return;
            }
            if (dt <= 0f) return;
            for (int c = 0; c < Across; c++) _long[c] = Rows > 1 ? 0f : 1f;
            const int Parts = 2;
            float h = Math.Min(dt, 0.05f) / Parts, keep = (float)Math.Exp(-2.6f * h);
            for (int part = 0; part < Parts; part++)
            {
                for (int r = 0; r < Rows; r++)
                {
                    float down = r / (float)(Rows - 1), draw = 1f - (float)Math.Exp(-(Stiff + (Limp - Stiff) * (float)Math.Sqrt(down)) * h * 6f);
                    for (int c = 0; c < Across; c++)
                    {
                        int i = r * Across + c;
                        if (r == 0)
                        {
                            // Sewn on: goes the whole way in even steps.
                            _old[i] = P[i];
                            P[i] = P[i] + (Goal[i] - P[i]) * (1f / (Parts - part));
                            continue;
                        }
                        V3 p = P[i], v = (p - _old[i]) * keep;
                        float most = 26f;
                        if (v.Length > most) v = v * (most / v.Length);
                        _old[i] = p;
                        p = p + v + new V3(push.X * Air, push.Y * Air + Weight, push.Z * Air) * (h * h * (0.35f + 0.65f * down));
                        p = p + (Goal[i] - p) * draw;
                        if (Stray > 0f)
                        {
                            // Softly: the nearer to the limit, the harder it gets.
                            V3 off = p - Goal[i];
                            float far = off.Length, room = Stray * (0.15f + 0.85f * down);
                            if (far > room * 0.5f) p = Goal[i] + off * (room * (1f - 0.25f * room / far) / far);
                        }
                        P[i] = p;
                    }
                }
                for (int round = 0; round < 3; round++)
                {
                    for (int r = 1; r < Rows; r++)
                        for (int c = 0; c < Across; c++)
                        {
                            // As long as in its shape: from the row above ...
                            int i = r * Across + c, up = i - Across;
                            float want = (Goal[i] - Goal[up]).Length;
                            V3 d = P[i] - P[up];
                            float len = d.Length;
                            if (len > 0.01f) P[i] = P[up] + d * (want / len);
                            // ... and not further from its neighbour.
                            if (c > 0)
                            {
                                V3 e = P[i] - P[i - 1];
                                float wide = (Goal[i] - Goal[i - 1]).Length * 1.12f + 0.5f, is_ = e.Length;
                                if (is_ > wide) { e = e * (0.5f * (1f - wide / is_)); P[i] = P[i] - e; P[i - 1] = P[i - 1] + e; }
                            }
                            if (Bend > 0f) Unfold(i, r, c);
                        }
                    for (int s = 0; s < solids; s++)
                        for (int i = Across; i < P.Length; i++) P[i] = Out != null ? Around(P[i], Out[i], solid[2 * s], solid[2 * s + 1], thick[s]) : Outside(P[i], solid[2 * s], solid[2 * s + 1], thick[s]);
                }
            }
        }

        // Thick cloth: never doubled up between a point and the one two rows above, nor crumpled sideways.
        private void Unfold(int i, int r, int c)
        {
            if (r > 1)
            {
                int far = i - 2 * Across;
                V3 d = P[i] - P[far], shape = Goal[i] - Goal[far];
                float least = shape.Length * Bend, len = d.Length;
                if (len < least) P[i] = P[i] + (len > 1f ? d * ((least - len) / len) : shape.Unit() * least);
            }
            if (c > 0)
            {
                V3 e = P[i] - P[i - 1], shape = Goal[i] - Goal[i - 1];
                float least = shape.Length * Bend * 0.75f, len = e.Length;
                if (len < least)
                {
                    e = (len > 1f ? e * (1f / len) : shape.Unit()) * ((least - len) * 0.5f);
                    P[i] = P[i] + e;
                    P[i - 1] = P[i - 1] - e;
                }
            }
        }

        // Over the outer side of a leg, never through it to the inner one.
        private static V3 Around(V3 p, V3 way, V3 a, V3 b, float r)
        {
            V3 ab = b - a;
            float len = Math.Max(1f, ab.Length), t = V3.Dot(p - a, ab) / (len * len);
            if (t < -0.12f || t > 1.04f) return p;
            V3 u = ab * (1f / len);
            way = (way - u * V3.Dot(way, u)).Unit();
            V3 d = p - (a + ab * t);
            float along = V3.Dot(d, way), aside = (d - way * along).Length;
            if (aside >= r) return p;
            float least = (float)Math.Sqrt(r * r - aside * aside);
            return along >= least ? p : p + way * (least - along);
        }

        private static V3 Outside(V3 p, V3 a, V3 b, float r)
        {
            V3 ab = b - a, ap = p - a;
            float t = V3.Dot(ap, ab) / Math.Max(1f, V3.Dot(ab, ab));
            if (t < -0.05f || t > 1.05f) return p;
            V3 d = p - (a + ab * Math.Max(0f, Math.Min(1f, t)));
            float len = d.Length;
            return len >= r || len < 0.01f ? p : p + d * ((r - len) / len);
        }
    }

    // =========================================================================
    // NGỘ KHÔNG'S BODY: bones, joints that find their own angles from where hands and feet are, and the skin on them.
    // Everything here counts in the pixels of WukongRig; (0, 0, 0) is the ground beneath him.
    // =========================================================================
    internal sealed class WukongBody
    {
        public const float HipHigh = 226f, HipHalf = 18f, ThighLong = 104f, ShinLong = 100f, SoleLow = 22f;
        public const float ShoulderUp = 112f, ShoulderHalf = 36f, UpperLong = 66f, ForeLong = 62f, HandLong = 10f;
        public const float StaffHalf = 193f, HeadHigh = 80f;
        private const int TorsoRows = 13, LimbRows = 16, Around = 13;

        public int Star = 1;
        public int CrownCode, RobeCode, StaffCode;

        public GearFrame Root, Pelvis, Chest, HeadAt;
        public V3 HandR, HandL, StaffMiddle, StaffDir;
        public float StaffSize = 1f;
        public V3 Aim;                  // where a skill points the staff; nowhere = as the pose has it
        public bool HideStaff;          // somebody else draws it just now
        private float _open;
        private readonly GearFrame[] _spine = new GearFrame[TorsoRows];
        private readonly V3[] _shoulder = new V3[2], _elbow = new V3[2], _wrist = new V3[2], _hip = new V3[2], _knee = new V3[2], _ankle = new V3[2], _toe = new V3[2], _armPole = new V3[2], _legPole = new V3[2];
        private readonly float[] _footPitch = new float[2];

        private readonly WukongCloth _skirt = new WukongCloth(33, 6) { Stiff = 9f, Limp = 3.6f, Weight = 260f, Out = new V3[33 * 6] };
        private readonly WukongCloth _apron = new WukongCloth(3, 8) { Stiff = 6f, Limp = 1.6f, Weight = 500f };
        private readonly WukongCloth[] _ribbon = new WukongCloth[] { new WukongCloth(1, 12) { Stiff = 2f, Limp = 0.5f, Weight = 420f, Air = 1.4f }, new WukongCloth(1, 12) { Stiff = 2f, Limp = 0.5f, Weight = 420f, Air = 1.3f } };
        private readonly WukongCloth _tail = new WukongCloth(1, 16) { Stiff = 9f, Limp = 3.2f, Weight = 0f, Air = 0.6f };
        private readonly WukongCloth[] _feather = new WukongCloth[] { new WukongCloth(1, 18) { Stiff = 16f, Limp = 2.4f, Weight = 60f, Air = 0.55f }, new WukongCloth(1, 18) { Stiff = 16f, Limp = 2.4f, Weight = 60f, Air = 0.5f } };
        private readonly WukongCloth _cape = new WukongCloth(9, 10) { Stiff = 4f, Limp = 0.9f, Weight = 620f, Air = 1.5f };
        private readonly V3[] _solid = new V3[12];
        private readonly float[] _thick = new float[6];

        public bool HasFeathers { get { return CrownCode == 2 || CrownCode == 0 && Star == 5; } }
        private float TorsoGrow { get { return 130f / WukongRig.TorsoUp[Star - 1][0]; } }

        public void ResetCloth()
        {
            _skirt.Reset(); _apron.Reset(); _tail.Reset(); _cape.Reset();
            foreach (WukongCloth c in _ribbon) c.Reset();
            foreach (WukongCloth c in _feather) c.Reset();
        }

        // What he has just put on has no place yet.
        public void DressUp(double t)
        {
            _cape.Reset();
            foreach (WukongCloth c in _feather) c.Reset();
            StepCloth(0f, new V3(), new V3(), t, 0f);
        }

        private static float Rad(float deg) { return deg * (float)(Math.PI / 180.0); }
        private static V3 Mix(V3 a, V3 b, float t) { return a + (b - a) * t; }
        private static float Smooth(float t) { t = Math.Max(0f, Math.Min(1f, t)); return t * t * (3f - 2f * t); }

        private static GearFrame Between(GearFrame a, GearFrame b, float t)
        {
            GearFrame f = a;
            f.F = Mix(a.F, b.F, t).Unit();
            f.U = Mix(a.U, b.U, t);
            f.U = (f.U - f.F * V3.Dot(f.U, f.F)).Unit();
            f.S = Mix(a.S, b.S, t);
            f.S = (f.S - f.F * V3.Dot(f.S, f.F) - f.U * V3.Dot(f.S, f.U)).Unit();
            return f;
        }

        // ---------------------------------------------------------------- bones

        // yaw: 0 = he looks at the viewer, positive = to the right. tilt: the whole figure turned on the screen around its middle.
        public void Pose(float[] p, float yaw, float tilt)
        {
            GearFrame g = new GearFrame();
            float sn = (float)Math.Sin(yaw), cs = (float)Math.Cos(yaw);
            g.F = new V3(sn, 0f, cs);
            g.U = new V3(0f, -1f, 0f);
            g.S = new V3(-cs, 0f, sn);
            g.O = new V3(0f, -p[WukongPose.AIR], 0f);
            g.Scale = 1f;
            const float Middle = 235f;
            if (tilt != 0f)
            {
                float c = (float)Math.Cos(tilt), s = (float)Math.Sin(tilt);
                V3 m = g.O + g.U * Middle;
                g.F = Turn(g.F, c, s); g.U = Turn(g.U, c, s); g.S = Turn(g.S, c, s);
                g.O = m - g.U * Middle;
            }
            float flip = p[WukongPose.FLIP], turn = p[WukongPose.TURN];
            if (flip != 0f) g = g.Then(0f, Middle, 0f, 0f, Rad(flip), 0f, 1f).Then(0f, -Middle, 0f, 0f, 0f, 0f, 1f);
            if (turn != 0f) g = g.Then(0f, 0f, 0f, Rad(turn), 0f, 0f, 1f);
            Root = g;
            Pelvis = g.Then(p[WukongPose.PX], HipHigh + p[WukongPose.PY], p[WukongPose.PZ], Rad(p[WukongPose.YAW]), Rad(p[WukongPose.PITCH]), Rad(p[WukongPose.ROLL]), 1f);

            // The spine bends evenly from the hips to the shoulders.
            GearFrame top = Pelvis.Then(0f, 0f, 0f, Rad(p[WukongPose.TWIST]), Rad(p[WukongPose.BEND]), Rad(p[WukongPose.SIDE]), 1f);
            float[] ups = WukongRig.TorsoUp[Star - 1];
            float grow = TorsoGrow, at = 0f;
            V3 o = Pelvis.O;
            for (int i = TorsoRows - 1; i >= 0; i--)
            {
                float up = ups[i] * grow, bent = Smooth((up - 6f) / 92f);
                GearFrame f = Between(Pelvis, top, bent);
                o = o + Between(Pelvis, top, Smooth(((up + at) * 0.5f - 6f) / 92f)).U * (up - at);
                at = up;
                f.O = o;
                _spine[i] = f;
            }
            Chest = _spine[0];      // at the neck

            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? 1f : -1f;
                int foot = side == 0 ? WukongPose.RX : WukongPose.FX;
                _hip[side] = Pelvis.At(0f, 2f, s * HipHalf);
                V3 ankle = Root.At(p[foot], p[foot + 1] + SoleLow, p[foot + 2]);
                _legPole[side] = (Root.F + Root.S * (s * (float)Math.Tan(Rad(p[side == 0 ? WukongPose.KR : WukongPose.KL])))).Unit();
                _knee[side] = Bend(_hip[side], ref ankle, ThighLong, ShinLong, _legPole[side]);
                _ankle[side] = ankle;
                GearFrame f = Root.Then(0f, 0f, 0f, Rad(p[foot + 4]) * s, Rad(p[foot + 3]), 0f, 1f);
                _toe[side] = f.F;
            }

            // The staff hangs on the right hand, the left one goes where the staff is or wherever it likes.
            float th = Rad(p[WukongPose.ST]), sp = Rad(p[WukongPose.SP]), sa = Rad(p[WukongPose.SA]);
            V3 ahead = Root.F * (float)Math.Cos(sp) + Root.S * (float)Math.Sin(sp), across = Root.S * (float)Math.Cos(sp) - Root.F * (float)Math.Sin(sp);
            V3 upright = Root.U * (float)Math.Cos(sa) + across * (float)Math.Sin(sa);
            StaffDir = (upright * (float)Math.Cos(th) + ahead * (float)Math.Sin(th)).Unit();
            if (Aim.X != 0f || Aim.Y != 0f || Aim.Z != 0f) StaffDir = Aim;
            StaffSize = p[WukongPose.SLEN];
            _open = Math.Max(0f, 1f - 3f * p[WukongPose.ONL]);
            V3 right = Root.At(p[WukongPose.HX], p[WukongPose.HY], p[WukongPose.HZ]);
            V3 left = Root.At(p[WukongPose.LX], p[WukongPose.LY], p[WukongPose.LZ]);
            left = Mix(left, right + StaffDir * (p[WukongPose.GL] - p[WukongPose.GR]), p[WukongPose.ONL]);
            GearFrame chest = _spine[2];
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? 1f : -1f, outward = (float)Math.Tan(Rad(Math.Min(80f, p[side == 0 ? WukongPose.ER : WukongPose.EL])));
                V3 hand = side == 0 ? right : left, home = _spine[0].At(0f, ShoulderUp - 130f, s * ShoulderHalf), d = hand - home;
                // The shoulder goes along with the arm a little.
                float reach = Math.Min(1f, d.Length / 130f);
                V3 u = d.Unit();
                _shoulder[side] = home + chest.U * (10f * Math.Max(0f, V3.Dot(u, chest.U)) * reach) + chest.F * (9f * V3.Dot(u, chest.F) * reach);
                _armPole[side] = (chest.U * -0.8f - chest.F * 0.45f + chest.S * (s * outward)).Unit();
                V3 grip = hand;
                _elbow[side] = Bend(_shoulder[side], ref grip, UpperLong, ForeLong + HandLong, _armPole[side]);
                V3 fore = (grip - _elbow[side]).Unit();
                _wrist[side] = _elbow[side] + fore * ForeLong;
                if (side == 0) HandR = grip; else HandL = grip;
            }
            StaffMiddle = HandR - StaffDir * p[WukongPose.GR];

            HeadAt = _spine[0].Then(4f, 2f, 0f, Rad(p[WukongPose.HYAW]), Rad(p[WukongPose.HPITCH] - 0.55f * p[WukongPose.BEND]), Rad(p[WukongPose.HROLL]), 1f);
            HeadAt = HeadAt.Then(7f, 34f, 0f, 0f, 0f, 0f, 1f);
        }

        // A place as the numbers of a pose tell it.
        public V3 InRoot(V3 p) { V3 d = p - Root.O; return new V3(V3.Dot(d, Root.F), V3.Dot(d, Root.U), V3.Dot(d, Root.S)); }

        private static V3 Turn(V3 v, float c, float s) { return new V3(v.X * c - v.Y * s, v.X * s + v.Y * c, v.Z); }

        // The joint between two bones, given both ends; an end that is too far away comes nearer.
        private static V3 Bend(V3 from, ref V3 to, float a, float b, V3 pole)
        {
            V3 d = to - from;
            float len = d.Length, most = (a + b) * 0.995f;
            if (len < 1f) { d = new V3(0f, 1f, 0f); len = 1f; }
            V3 u = d * (1f / len);
            if (len > most) { len = most; to = from + u * len; }
            float least = Math.Abs(a - b) + 12f;
            if (len < least) { len = least; to = from + u * len; }
            float along = (a * a - b * b + len * len) / (2f * len), off = (float)Math.Sqrt(Math.Max(0f, a * a - along * along));
            V3 side = pole - u * V3.Dot(pole, u);
            if (side.Length < 0.05f) side = new V3(u.Y, -u.X, 0.2f);
            return from + u * along + side.Unit() * off;
        }

        // The bones, for a figure with another body on them. side: 0 = right, 1 = left; row: 0 = neck, 12 = hips.
        public const int SpineRows = TorsoRows;
        public GearFrame Spine(int row) { return _spine[row]; }
        public V3 Shoulder(int side) { return _shoulder[side]; }
        public V3 Elbow(int side) { return _elbow[side]; }
        public V3 Wrist(int side) { return _wrist[side]; }
        public V3 Hip(int side) { return _hip[side]; }
        public V3 Knee(int side) { return _knee[side]; }
        public V3 Ankle(int side) { return _ankle[side]; }
        public V3 Toe(int side) { return _toe[side]; }
        public V3 ArmPole(int side) { return _armPole[side]; }
        public V3 LegPole(int side) { return _legPole[side]; }

        // Where the fire of other mascots would come from: what he hits with.
        public V3 StaffEnd(float side) { return StaffMiddle + StaffDir * (side * StaffHalf * StaffSize); }

        // ---------------------------------------------------------------- cloth

        // way: how he moves, push: how he is being accelerated, both in pixels per second. t: seconds, for the waves.
        public void StepCloth(float dt, V3 way, V3 push, double t, float rush)
        {
            float gust = 60f + 220f * rush;
            V3 wind = new V3(-way.X * 2.6f - push.X * 0.55f + gust * 0.35f * (float)Math.Sin(t * 2.1) * (1f - rush), -way.Y * 1.5f - push.Y * 0.45f, gust * 0.4f * (float)Math.Sin(t * 1.3 + 1.0));
            int s = 0;
            float tall = 0f;
            for (int side = 0; side < 2; side++)
            {
                _solid[2 * s] = _hip[side]; _solid[2 * s + 1] = _knee[side] + (_knee[side] - _hip[side]) * 0.1f; _thick[s++] = Star == 1 ? 24f : 25f;
                _solid[2 * s] = _knee[side]; _solid[2 * s + 1] = _ankle[side]; _thick[s++] = 17f;
                tall += _hip[side].Y;
            }
            _solid[2 * s] = _spine[TorsoRows - 1].O; _solid[2 * s + 1] = _spine[3].O; _thick[s++] = 29f;

            if (Star > 1)
            {
                // The skirt: a bell around the hips.
                float[] lng = WukongRig.SkirtLong[Star - 1], aside = WukongRig.SkirtOut[Star - 1], up = WukongRig.SkirtTop[Star - 1];
                float grow = TorsoGrow, high = up[0] * grow, wide = up[1] + 1.5f, deep = wide * 0.70f;
                GearFrame f = Pelvis;
                for (int c = 0; c < 33; c++)
                {
                    double a = Math.PI * c / 16.0;
                    float side = (float)Math.Cos(a), front = (float)Math.Sin(a);
                    int from = c <= 16 ? c : (c <= 24 ? 16 - (c - 16) / 2 : (32 - c) / 2);
                    float len = lng[from], o = c <= 16 ? -aside[from] : (c <= 24 ? -aside[from] : -aside[from]) * (1f - 0.35f * Math.Abs(front));
                    float forth = front * (14f + 0.10f * len);
                    V3 away = (f.F * front + f.S * side + f.U * 0.22f).Unit();
                    for (int r = 0; r < 6; r++)
                    {
                        float k = r / 5f, swell = 1f - (1f - k) * (1f - k) * 0.6f - 0.4f * (1f - k);
                        _skirt.Out[r * 33 + c] = away;
                        _skirt.Goal[r * 33 + c] = f.At(front * deep + forth * swell, high - len * k, side * wide + o * swell);
                    }
                }
                // When he squats it hangs down over his knees.
                float low = Smooth((-Pelvis.O.Y + Root.O.Y > 0f ? 170f - (Root.O.Y - Pelvis.O.Y) : 0f) / 60f);
                _skirt.Stiff = 9f - 3f * low;
                _skirt.Limp = 3.6f - 3.1f * low;
                _skirt.Weight = 260f + 900f * low;
                _skirt.Step(dt, wind, _solid, _thick, 4);
                for (int r = 0; r < 6; r++) _skirt.P[r * 33 + 32] = _skirt.P[r * 33];
            }
            else
            {
                for (int r = 0; r < 8; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        float k = r / 7f, w = 11f + 6f * (float)Math.Sin(Math.Min(1f, k * 1.6f) * 2.2f) - 4f * k;
                        _apron.Goal[r * 3 + c] = Pelvis.At(29f + 5f * k + (c == 1 ? 3f : 0f), 22f - 128f * k, -13f - 4f * k + (1 - c) * w);
                    }
                _apron.Step(dt, wind, _solid, _thick, 4);
            }

            for (int i = 0; i < 2; i++)
            {
                float sd = i == 0 ? 1f : -1f;
                WukongCloth b = _ribbon[i];
                for (int r = 0; r < b.Rows; r++)
                {
                    float k = r / (float)(b.Rows - 1);
                    b.Goal[r] = Pelvis.At(-26f - 52f * k, 24f - (Star == 1 ? 96f : 104f) * k + 10f * (float)Math.Sin(k * 5f + t * 2.2 + i), sd * (13f + 12f * k) + 9f * k * (float)Math.Sin(t * 2.6 + i * 2.0 - k * 4.0));
                }
                V3 flap = wind + new V3(0f, 150f * (0.4f + rush) * (float)Math.Sin(t * (7.0 + 5.0 * rush) + i * 1.9), 220f * (0.4f + rush) * (float)Math.Sin(t * 5.3 + i * 1.3));
                b.Step(dt, flap, _solid, _thick, s);
            }

            // The tail: back, down and up again at its end; it wanders all the time.
            V3 q = Pelvis.At(-20f, -2f, 0f);
            float ang = 2.45f;
            for (int r = 0; r < _tail.Rows; r++)
            {
                _tail.Goal[r] = q;
                float k = r / (float)(_tail.Rows - 1);
                float side = 0.55f * (float)Math.Sin(t * 1.7 - k * 3.2) * k;
                q = q + (Pelvis.U * (float)Math.Cos(ang) - Pelvis.F * (float)Math.Sin(ang) + Pelvis.S * side).Unit() * 11.6f;
                ang += (-0.18f - 0.46f * k * k * 1.4f) + 0.05f * (float)Math.Sin(t * 2.3 - k * 4.0);
            }
            _tail.Step(dt, wind, _solid, _thick, 0);

            if (HasFeathers)
                for (int i = 0; i < 2; i++)
                {
                    float sd = i == 0 ? 1f : -1f;
                    V3 a = HeadAt.At(-6f, 58f, sd * 8f);
                    float bow = 0.12f;
                    for (int r = 0; r < 18; r++)
                    {
                        _feather[i].Goal[r] = a;
                        float k = r / 17f;
                        a = a + (HeadAt.U * (float)Math.Cos(bow) - HeadAt.F * (float)Math.Sin(bow) + HeadAt.S * (sd * 0.22f * (1f - 1.5f * k))).Unit() * 15.0f;
                        bow += 0.02f + 0.46f * k * (1.25f - 0.75f * k);
                    }
                    _feather[i].Step(dt, wind * 0.8f, _solid, _thick, 0);
                }

            if (RobeCode > 0)
            {
                GearFrame c = _spine[1];
                for (int r = 0; r < 10; r++)
                    for (int i = 0; i < 9; i++)
                    {
                        float k = r / 9f, x = 1f - i / 4f, fold = (float)Math.Cos(i * Math.PI) * 7f * k;
                        _cape.Goal[r * 9 + i] = c.At(-17f + 11f * x * x * (1f - k) - 70f * k + fold, 5f - 4f * x * x - 214f * k, x * (38f + 58f * (float)Math.Sqrt(k)));
                    }
                V3 flap = wind + new V3(0f, 90f * (0.4f + rush) * (float)Math.Sin(t * 6.1), 160f * (0.3f + rush) * (float)Math.Sin(t * 4.3));
                _cape.Step(dt, flap, _solid, _thick, s);
            }
        }

        // ---------------------------------------------------------------- skin

        private struct Piece { public int First, Across, Rows; public bool Round; public float Shade; public GearMat Mat; public bool Silk; }

        private readonly List<Piece> _pieces = new List<Piece>();
        private V3[] _p = new V3[4096];
        private float[] _u = new float[4096], _v = new float[4096];
        private int _n;
        private float _k, _x0, _y0;
        private GearMaterial _skin;

        private int Begin(int across, int rows, bool round, float shade)
        {
            if (_n + across * rows > _p.Length)
            {
                int more = Math.Max(_p.Length * 2, _n + across * rows);
                Array.Resize(ref _p, more); Array.Resize(ref _u, more); Array.Resize(ref _v, more);
            }
            Piece q = new Piece();
            q.First = _n; q.Across = across; q.Rows = rows; q.Round = round; q.Shade = shade;
            _pieces.Add(q);
            int first = _n;
            _n += across * rows;
            return first;
        }

        // From body to screen: what is nearer is a little bigger.
        private V3 Screen(V3 p)
        {
            float grow = _k * (1f + p.Z * 0.00055f);
            return new V3(_x0 + p.X * grow, _y0 + p.Y * grow, p.Z * _k);
        }

        private void Set(int i, V3 p, float u, float v) { _p[i] = Screen(p); _u[i] = u; _v[i] = v; }

        // Everything that belongs to the body goes into one batch: whatever is nearer hides the rest, pixel by pixel.
        public void Draw(GearBatch batch, GearMaterial skin, float k, float x0, float y0)
        {
            _skin = skin;
            _k = k; _x0 = x0; _y0 = y0;
            _n = 0;
            _pieces.Clear();
            SkinTorso();
            for (int side = 0; side < 2; side++)
            {
                SkinLimb(_hip[side], _knee[side], _ankle[side], WukongRig.LegWide[Star - 1], WukongRig.LegKnee[Star - 1][0] / 100f, WukongRig.Leg, side, _legPole[side], true);
                SkinFoot(side);
                SkinLimb(_shoulder[side], _elbow[side], _wrist[side], WukongRig.ArmWide[Star - 1], WukongRig.ArmElbow[Star - 1][0] / 100f, WukongRig.Arm, side, _armPole[side], false);
                SkinFist(side);
            }
            SkinHead();
            if (Star > 1) SkinSkirt(); else SkinApron();
            for (int i = 0; i < 2; i++) SkinRibbon(_ribbon[i], i);
            SkinTail();
            if (HasFeathers) for (int i = 0; i < 2; i++) SkinFeather(_feather[i]);
            if (StaffCode == 0 && !HideStaff) SkinStaff();
            if (RobeCode > 0) SkinCape();
            batch.Add(Weave, _n * 90);
            AddGear(batch);
        }

        private void Weave(GearBatch batch)
        {
            foreach (Piece q in _pieces)
            {
                if (!q.Silk) { batch.AddSkin(_skin, _p, _u, _v, q.First, q.Across, q.Rows, q.Round, q.Shade); continue; }
                V3[] at = new V3[q.Across * q.Rows];
                Array.Copy(_p, q.First, at, 0, at.Length);
                float[] u = new float[q.Rows];
                for (int r = 0; r < q.Rows; r++) u[r] = r / (q.Rows - 1f) * GearPattern.Size * 3.4f;
                batch.AddSheet(q.Mat, at, u, q.Across, q.Rows, 1.9f, 0, 0f);
            }
        }

        private void SkinTorso()
        {
            const int A = 21;
            Rectangle t = WukongRig.Torso;
            float[] wide = WukongRig.TorsoWide[Star - 1], aside = WukongRig.TorsoAside[Star - 1];
            int first = Begin(A, TorsoRows + 2, true, 1f);
            for (int r = 0; r < TorsoRows + 2; r++)
            {
                int i = Math.Max(0, Math.Min(TorsoRows - 1, r - 1));
                bool end = r == 0 || r == TorsoRows + 1;
                GearFrame f = _spine[i];
                float w = wide[i] * (end ? 0.3f : 1f), rowk = i / (TorsoRows - 1f), deep = w * (0.60f + 0.14f * rowk), v = t.Y + rowk * (t.Height - 1), belly = 3f * (float)Math.Sin(rowk * 3.1);
                for (int c = 0; c < A; c++)
                {
                    float a = 6.2832f * c / (A - 1), x = (float)Math.Cos(a), z = (float)Math.Sin(a);
                    // Front: from his right side (left in the picture) to the left one. Back: the same way back.
                    float u = z >= 0f ? 0.35f * a / 3.1416f + 0.65f * (1f - x) * 0.5f : 0.35f * (6.2832f - a) / 3.1416f + 0.65f * (1f - x) * 0.5f;
                    float box = (float)Math.Pow(Math.Abs(z), 0.85) * Math.Sign(z);
                    Set(first + r * A + c, f.At(box * deep + (z > 0f ? belly : 0f), 0f, x * w - aside[i]), t.X + u * (t.Width - 1), v);
                }
            }
            // The neck.
            Rectangle n = WukongRig.Neck;
            first = Begin(Around, 5, true, 0.96f);
            V3 low = _spine[0].At(1f, -11f, 0f), high = HeadAt.At(-7f, -20f, 0f);
            for (int r = 0; r < 5; r++)
            {
                float k = r / 4f, w = 15.5f + 5f * (1f - k) * (1f - k);
                GearFrame f = Between(_spine[0], HeadAt, k);
                f.O = Mix(low, high, k);
                for (int c = 0; c < Around; c++)
                {
                    float a = 6.2832f * c / (Around - 1);
                    Set(first + r * Around + c, f.At((float)Math.Sin(a) * w * 0.95f, 0f, (float)Math.Cos(a) * w), n.X + 3f + (n.Width - 7f) * (0.5f - 0.5f * (float)Math.Cos(a)), n.Y + (1f - k) * (n.Height - 1));
                }
            }
        }

        // One smooth tube over both bones; its middle line goes around the joint in a bow.
        private void SkinLimb(V3 a, V3 joint, V3 b, float[] wide, float middle, Rectangle t, int side, V3 pole, bool leg)
        {
            int rows = LimbRows + 2, first = Begin(Around, rows, true, 1f);
            V3 u0 = (joint - a).Unit(), u1 = (b - joint).Unit(), d = (b - a).Unit();
            V3 hinge = V3.Cross(d, leg ? pole * -1f : pole).Unit();        // points to his right for both arms and both legs
            float outward = side == 0 ? 1f : -1f, bow = leg ? 24f : 16f, la = (joint - a).Length, lb = (b - joint).Length;
            for (int r = 0; r < rows; r++)
            {
                float s = Math.Max(0f, Math.Min(1f, (r - 1f) / (LimbRows - 1f)));
                bool end = r == 0 || r == rows - 1;
                V3 mid, way;
                float from = s < 0.5f ? (0.5f - s) * 2f * la : (s - 0.5f) * 2f * lb;       // how far from the joint
                if (from < bow)
                {
                    float q = 0.5f + (s < 0.5f ? -0.5f : 0.5f) * from / bow;
                    V3 p0 = joint - u0 * bow, p2 = joint + u1 * bow;
                    mid = p0 * ((1f - q) * (1f - q)) + joint * (2f * q * (1f - q)) + p2 * (q * q);
                    way = Mix(u0, u1, q).Unit();
                }
                else if (s < 0.5f) { mid = joint - u0 * from; way = u0; }
                else { mid = joint + u1 * from; way = u1; }
                V3 out_ = (hinge - way * V3.Dot(hinge, way)).Unit() * outward, front = V3.Cross(way, out_ * outward);
                float w = WukongRig.At(wide, s) * (end ? (leg && r > 0 ? 0.60f : 0.35f) : 1f), deep = w * (leg ? 1.0f : 0.96f);
                float vk = s < 0.5f ? s * 2f * middle : middle + (s - 0.5f) * 2f * (1f - middle), v = t.Y + Math.Min(vk * (t.Height - 1), t.Height - (leg ? 9f : 3f));
                if (end) mid = mid + way * (r == 0 ? -w * 0.9f : (leg ? 13f : w * 0.5f));
                for (int c = 0; c < Around; c++)
                {
                    float an = 6.2832f * c / (Around - 1), x = -(float)Math.Cos(an), z = (float)Math.Sin(an);
                    float half = an <= 3.1417f ? an / 3.1416f : (6.2832f - an) / 3.1416f, u = 0.4f * half + 0.6f * (1f + x) * 0.5f;
                    Set(first + r * Around + c, mid + out_ * (x * w) + front * (z * deep), t.X + u * (t.Width - 1), v);
                }
            }
        }

        private void SkinFoot(int side)
        {
            const int Rows = 11, A = 11;
            Rectangle t = WukongRig.Foot;
            V3 f = _toe[side], up = (Root.U - f * V3.Dot(Root.U, f)).Unit(), across = V3.Cross(f, up).Unit();
            V3 heel = _ankle[side] - f * 12f;
            int first = Begin(A, Rows, true, 1f);
            for (int r = 0; r < Rows; r++)
            {
                float k = Math.Max(0f, Math.Min(1f, (r - 1f) / (Rows - 3f))), high = 13.5f - 9.2f * (float)Math.Pow(k, 0.62), wide = 8.5f + 4.0f * (float)Math.Sin(k * 2.6f);
                if (r <= 1) { high *= r == 0 ? 0.1f : 0.75f; wide *= r == 0 ? 0.1f : 0.75f; }
                if (r >= Rows - 2) { high *= r == Rows - 1 ? 0.1f : 0.7f; wide *= r == Rows - 1 ? 0.1f : 0.85f; }
                V3 mid = heel + f * (52f * k + (r == 0 ? -3f : r == Rows - 1 ? 2.5f : 0f)) - up * (SoleLow - high - (r == 0 || r == Rows - 1 ? 4f : 0f));
                for (int c = 0; c < A; c++)
                {
                    float a = 6.2832f * c / (A - 1), y = (float)Math.Cos(a), x = (float)Math.Sin(a);
                    float half = a <= 3.1417f ? a / 3.1416f : (6.2832f - a) / 3.1416f;
                    Set(first + r * A + c, mid + up * ((y > 0f ? y : y * 0.95f) * high) + across * (x * wide), t.X + 2f + half * (t.Width - 5), t.Y + 2f + k * (t.Height - 5));
                }
            }
        }

        private void SkinFist(int side)
        {
            const int Rows = 8, A = 13;
            Rectangle t = WukongRig.Fist;
            V3 fore = (_wrist[side] - _elbow[side]).Unit(), mid = _wrist[side] + fore * (HandLong - 1f), grip = StaffDir;
            grip = grip - fore * (V3.Dot(grip, fore) * 0.8f);
            if (grip.Length < 0.2f) grip = Root.S;
            grip = grip.Unit();
            if (V3.Dot(grip, _armPole[side]) > 0f) grip = grip * -1f;
            V3 face = V3.Cross(fore, grip).Unit(), along = V3.Cross(grip, face).Unit();
            // The free hand is flat: longer and thinner.
            float flat = side == 0 ? 0f : _open, high = 12.5f - 2.5f * flat, wide = 11.5f + 7f * flat, thick = 9.5f - 4.5f * flat;
            mid = mid + fore * (6f * flat);
            int first = Begin(A, Rows, true, 1.04f);
            for (int r = 0; r < Rows; r++)
            {
                float b = 3.1416f * (r + 0.02f) / (Rows - 0.96f), y = (float)Math.Cos(b), q = (float)Math.Pow(Math.Sin(b), 0.62);
                for (int c = 0; c < A; c++)
                {
                    float a = 6.2832f * c / (A - 1), x = (float)Math.Cos(a), z = (float)Math.Sin(a);
                    x = Math.Sign(x) * (float)Math.Pow(Math.Abs(x), 0.8);
                    Set(first + r * A + c, mid + grip * (y * high) + along * (x * q * wide) + face * (z * q * thick), t.X + 3f + (0.5f + 0.5f * x * q) * (t.Width - 7), t.Y + 3f + (0.5f - 0.5f * y) * (t.Height - 7));
                }
            }
        }

        private V3 HeadPoint(float row, float lon, float grow)
        {
            float f = WukongRig.At(WukongRig.HeadRow, WukongRig.HeadFront, row), b = WukongRig.At(WukongRig.HeadRow, WukongRig.HeadBack, row), w = WukongRig.At(WukongRig.HeadRow, WukongRig.HeadSide, row);
            float cs = (float)Math.Cos(lon), sn = (float)Math.Sin(lon), z = cs > 0f ? f * cs : b * cs;
            // Brow, nose and mouth stand out in the middle.
            float near = (float)Math.Exp(-lon * lon * 22f);
            z += near * (0.050f * Bump(row, 0.625f, 0.05f) + 0.022f * Bump(row, 0.385f, 0.05f) + 0.022f * Bump(row, 0.745f, 0.06f));
            float eye = (float)Math.Exp(-(Math.Abs(lon) - 0.42f) * (Math.Abs(lon) - 0.42f) * 40f) * Bump(row, 0.475f, 0.04f);
            z -= 0.035f * eye;
            return HeadAt.At(z * HeadHigh * grow, (0.5f - row) * HeadHigh * grow, -sn * w * HeadHigh * grow);
        }

        private static float Bump(float v, float at, float wide) { v = (v - at) / wide; return (float)Math.Exp(-v * v); }

        private void SkinHead()
        {
            const int Rows = 19, A = 29;
            Rectangle t = WukongRig.Head;
            int first = Begin(A, Rows, true, 1.05f);
            for (int r = 0; r < Rows; r++)
            {
                float row = r / (Rows - 1f);
                for (int c = 0; c < A; c++)
                {
                    // Closer together in the face than at the back.
                    float q = c / (A - 1f) * 2f - 1f, lon = 3.1416f * (0.62f * q + 0.38f * q * q * q);
                    Set(first + r * A + c, HeadPoint(row, lon, 1f), t.X + (lon / 6.2832f + 0.5f) * (t.Width - 1), t.Y + row * (t.Height - 1));
                }
            }
            // Tufts of hair stand off all around the head, longer towards the back.
            for (int i = 0; i < Tufts.Length; i++)
            {
                Tuft h = Tufts[i];
                if (h.Row < 0.06f && (HasFeathers || CrownCode > 2)) continue;
                V3 root = HeadPoint(h.Row, h.Lon, 0.93f), core = HeadAt.At(2f, 2f, 0f), dir = ((root - core).Unit() + HeadAt.U * h.Up - HeadAt.F * h.Back).Unit();
                V3 wide = V3.Cross(dir, HeadAt.F + HeadAt.U * 0.3f).Unit(), thick = V3.Cross(dir, wide).Unit();
                float uu = t.X + (h.Lon / 6.2832f + 0.5f) * (t.Width - 1), vv = t.Y + Math.Min(0.34f, h.Row) * (t.Height - 1);
                int at = Begin(4, 3, true, 1f + 0.16f * h.Up);
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 4; c++)
                    {
                        float a = 6.2832f * c / 3f, w = h.Wide * (r == 0 ? 1f : (r == 1 ? 0.62f : 0.05f));
                        Set(at + r * 4 + c, root + dir * (h.Long * r * 0.5f) - HeadAt.F * (h.Back * r * r * 0.9f) + wide * ((float)Math.Cos(a) * w) + thick * ((float)Math.Sin(a) * w), uu + (c % 3 - 1) * 4f, vv + 14f - r * 11f);
                    }
            }
            // Ears.
            for (int sd = -1; sd <= 1; sd += 2)
            {
                V3 mid = HeadPoint(0.50f, sd * 1.62f, 1.0f);
                int at = Begin(9, 6, true, 1f);
                float uu = t.X + (sd * -0.24f * 0f + 0.5f - 0.105f) * (t.Width - 1), vv = t.Y + 0.60f * (t.Height - 1);
                for (int r = 0; r < 6; r++)
                {
                    float b = 3.1416f * (r + 0.05f) / 5.1f, y = (float)Math.Cos(b), q = (float)Math.Sin(b);
                    for (int c = 0; c < 9; c++)
                    {
                        float a = 6.2832f * c / 8f;
                        Set(at + r * 9 + c, mid + HeadAt.U * (y * 8.5f) + HeadAt.F * ((float)Math.Cos(a) * q * 4.6f - 1f) - HeadAt.S * (sd * ((float)Math.Sin(a) * q * 3.4f)), uu + (float)Math.Cos(a) * 5f, vv - y * 6f);
                    }
                }
            }
        }

        private struct Tuft { public float Row, Lon, Long, Wide, Up, Back; }
        private static readonly Tuft[] Tufts = MakeTufts();

        private static Tuft[] MakeTufts()
        {
            List<Tuft> all = new List<Tuft>();
            Random rnd = new Random(7);
            for (int ring = 0; ring < 7; ring++)
            {
                float row = 0.03f + ring * 0.085f;
                int n = ring == 0 ? 5 : 9 + ring * 2;
                for (int i = 0; i < n; i++)
                {
                    float lon = ((i + 0.5f * (ring & 1) + 0.35f * (float)rnd.NextDouble()) / n * 2f - 1f) * 3.1416f;
                    if (row > 0.24f && Math.Abs(lon) < 1.25f + (row > 0.42f ? 0.5f : 0f)) continue;     // the face stays free
                    Tuft t = new Tuft();
                    t.Row = row; t.Lon = lon;
                    float back = 0.5f - 0.5f * (float)Math.Cos(lon);
                    t.Long = (8f + 5f * (float)rnd.NextDouble()) * (0.75f + 0.45f * back);
                    t.Wide = 4.2f + 1.4f * (float)rnd.NextDouble();
                    t.Up = row < 0.3f ? 0.55f : 0.1f;
                    t.Back = 0.35f + 0.5f * back;
                    all.Add(t);
                }
            }
            return all.ToArray();
        }

        private void SkinSkirt()
        {
            const int Rows = 11;
            Rectangle t = WukongRig.Skirt;
            for (int half = 0; half < 3; half++)
            {
                // Front, then the back in two halves, which wear what the skirt shows at its sides.
                int c0 = half == 0 ? 0 : (half == 1 ? 16 : 24), n = half == 0 ? 33 : 17, first = Begin(n, Rows, false, half == 0 ? 1f : 0.88f);
                for (int r = 0; r < Rows; r++)
                    for (int c = 0; c < n; c++)
                    {
                        float k = c * 0.5f, u = half == 0 ? k / 16f : (half == 1 ? 1f - k / 32f : 0.25f - k / 32f);
                        Set(first + r * n + c, Round(_skirt, r * 0.5f, c0 + k), t.X + u * (t.Width - 1), t.Y + r / (Rows - 1f) * (t.Height - 1));
                    }
            }
        }

        private void SkinApron()
        {
            Rectangle t = WukongRig.Sash;
            int first = Begin(3, 8, false, 1f);
            for (int r = 0; r < 8; r++)
                for (int c = 0; c < 3; c++) Set(first + r * 3 + c, _apron.P[r * 3 + c], t.X + c * 0.5f * (t.Width - 1), t.Y + r / 7f * (t.Height - 1));
        }

        private void SkinRibbon(WukongCloth b, int i)
        {
            Rectangle t = WukongRig.Sash;
            int n = b.Rows, first = Begin(3, n, false, 1f);
            for (int r = 0; r < n; r++)
            {
                V3 way = b.P[Math.Min(n - 1, r + 1)] - b.P[Math.Max(0, r - 1)];
                V3 wide = V3.Cross(way, new V3(0.35f, 0.2f, 1f)).Unit();
                float k = r / (n - 1f), w = 5.5f + 6.5f * (float)Math.Sin(Math.Min(1f, k * 1.15f) * 2.4f);
                wide = (wide + Pelvis.S * 0.35f * (float)Math.Sin(k * 6f + i)).Unit();
                for (int c = 0; c < 3; c++)
                    Set(first + r * 3 + c, b.P[r] + wide * ((c - 1) * w) + new V3(0f, 0f, c == 1 ? 2.5f : 0f), t.X + (0.12f + 0.38f * c * (i == 0 ? 1f : 0.9f)) * (t.Width - 1), t.Y + (0.10f + 0.86f * k) * (t.Height - 1));
            }
        }

        private void SkinTail()
        {
            const int A = 9, Fine = 28;
            Rectangle t = WukongRig.Tail;
            int first = Begin(A, Fine, true, 1f);
            V3 out_ = Pelvis.S;
            for (int r = 0; r < Fine; r++)
            {
                float k = r / (Fine - 1f), at = k * (_tail.Rows - 1);
                V3 mid = Line(_tail, at), way = (Line(_tail, Math.Min(_tail.Rows - 1f, at + 0.4f)) - Line(_tail, Math.Max(0f, at - 0.4f))).Unit();
                out_ = (out_ - way * V3.Dot(out_, way)).Unit();
                V3 front = V3.Cross(way, out_);
                float w = (7.4f - 1.4f * k) * (r == Fine - 1 ? 0.15f : r == Fine - 2 ? 0.75f : 1f);
                for (int c = 0; c < A; c++)
                {
                    float a = 6.2832f * c / (A - 1), x = (float)Math.Cos(a);
                    Set(first + r * A + c, mid + out_ * (x * w) + front * ((float)Math.Sin(a) * w), t.X + 1f + (0.5f - 0.5f * x) * (t.Width - 3), t.Y + k * (t.Height - 1));
                }
            }
        }

        // A place on a chain, along a smooth bow through its points.
        public static V3 Line(WukongCloth n, float r)
        {
            int i = Math.Min(n.Rows - 2, (int)r);
            V3 sum = new V3();
            for (int j = -1; j <= 2; j++) sum = sum + n.P[Math.Max(0, Math.Min(n.Rows - 1, i + j)) * n.Across] * Share(j, r - i);
            return sum;
        }

        private void SkinFeather(WukongCloth b)
        {
            Rectangle t = WukongRig.Feather;
            const int Rows = 30;
            int n = b.Rows, first = Begin(3, Rows, false, 1.06f);
            for (int r = 0; r < Rows; r++)
            {
                float k = r / (Rows - 1f), q = k * (n - 1);
                V3 p = Line(b, q), way = Line(b, Math.Min(n - 1f, q + 0.3f)) - Line(b, Math.Max(0f, q - 0.3f));
                V3 wide = V3.Cross(way, new V3(0f, 0f, 1f)).Unit();
                float w = WukongRig.At(WukongRig.FeatherWide[0], k) * 1.05f;
                for (int c = 0; c < 3; c++) Set(first + r * 3 + c, p + wide * ((c - 1) * w) + new V3(0f, 0f, c == 1 ? 1.5f : 0f), t.X + 1f + c * 0.5f * (t.Width - 3), t.Y + k * (t.Height - 1));
            }
        }

        private void SkinStaff()
        {
            const int A = 9, Rows = 30;
            Rectangle t = WukongRig.Staff;
            V3 way = StaffDir, out_ = V3.Cross(way, Math.Abs(way.Z) < 0.9f ? new V3(0f, 0f, 1f) : new V3(1f, 0f, 0f)).Unit(), front = V3.Cross(way, out_);
            int first = Begin(A, Rows, true, 1.08f);
            for (int r = 0; r < Rows; r++)
            {
                float k = Math.Max(0f, Math.Min(1f, (r - 1f) / (Rows - 3f))), w = WukongRig.At(WukongRig.StaffWide[Star - 1], k) * (0.5f + 0.5f * StaffSize) * (r == 0 || r == Rows - 1 ? 0.05f : 1f) * 0.86f;
                V3 mid = StaffMiddle + way * ((1f - 2f * k) * StaffHalf * StaffSize);
                for (int c = 0; c < A; c++)
                {
                    float a = 6.2832f * c / (A - 1);
                    Set(first + r * A + c, mid + out_ * ((float)Math.Cos(a) * w) + front * ((float)Math.Sin(a) * w), t.X + (0.5f - 0.5f * (float)Math.Cos(a)) * (t.Width - 1), t.Y + k * (t.Height - 1));
                }
            }
        }

        private void SkinCape()
        {
            const int Fine = 17, Rows = 19;
            int first = Begin(Fine, Rows, false, 1f);
            Piece q = _pieces[_pieces.Count - 1];
            q.Silk = true;
            q.Mat = GearModels.RobeSilk(RobeCode);
            _pieces[_pieces.Count - 1] = q;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Fine; c++) Set(first + r * Fine + c, Round(_cape, r * 0.5f, c * 0.5f), 0f, 0f);
        }

        // Between the points of a net, along smooth bows.
        public static V3 Round(WukongCloth n, float r, float c)
        {
            int ir = Math.Min(n.Rows - 2, (int)r), ic = Math.Min(Math.Max(0, n.Across - 2), (int)c);
            float fr = r - ir, fc = c - ic;
            V3 sum = new V3();
            for (int j = -1; j <= 2; j++)
            {
                int row = Math.Max(0, Math.Min(n.Rows - 1, ir + j));
                V3 line = new V3();
                for (int i = -1; i <= 2; i++) line = line + n.P[row * n.Across + Math.Max(0, Math.Min(n.Across - 1, ic + i))] * Share(i, fc);
                sum = sum + line * Share(j, fr);
            }
            return sum;
        }

        private static float Share(int i, float t)
        {
            switch (i)
            {
                case -1: return ((-0.5f * t + 1f) * t - 0.5f) * t;
                case 0: return (1.5f * t - 2.5f) * t * t + 1f;
                case 1: return ((-1.5f * t + 2f) * t + 0.5f) * t;
                default: return (0.5f * t - 0.5f) * t * t;
            }
        }

        // ---------------------------------------------------------------- crowns and staffs of metal

        private void AddGear(GearBatch batch)
        {
            if (HasFeathers) batch.Add(WukongGear.PhoenixCrown, Placed(HeadAt, -4f, 41f, 0f, 0.70f), 0);
            if (CrownCode == 1) batch.Add(WukongGear.Circlet, Placed(HeadAt, 1f, 11f, 0f, 1.06f), 0);
            if (CrownCode >= 3) batch.Add(GearModels.Hat(CrownCode == 3 ? 2 : 4), Placed(HeadAt, 0f, 15f, 0f, 1.36f), 0);
            if (StaffCode > 0 && !HideStaff)
            {
                V3 way = StaffDir, out_ = V3.Cross(way, Math.Abs(way.Z) < 0.9f ? new V3(0f, 0f, 1f) : new V3(1f, 0f, 0f)).Unit();
                GearFrame f = new GearFrame();
                V3 a = Screen(StaffMiddle), b = Screen(StaffMiddle + way * 100f);
                f.O = a;
                f.F = out_;
                f.U = way;
                f.S = V3.Cross(out_, way);
                f.Scale = _k * StaffSize * (1f + StaffMiddle.Z * 0.00055f);
                batch.Add(WukongGear.Staff(StaffCode), f, 0);
            }
        }

        public GearFrame Placed(GearFrame f, float x, float y, float z, float size)
        {
            V3 at = f.At(x, y, z);
            f.O = Screen(at);
            f.Scale = _k * size * (1f + at.Z * 0.00055f);
            return f;
        }
    }
}
