using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopDragon3D
{
    // A feather that has come loose and sails through the air: place in the pixels of the body, how it is turned, 0..1 how much of it is left.
    internal struct LoosePlume { public V3 At, Along, Wide; public float Long, Left; }

    // =========================================================================
    // THE BODY OF BIÊN PT: a wanderer with the porcelain mask of a raven, a coat of feathers and a glaive like a new moon.
    // Bones and joints are those of WukongBody; everything one sees is his own. Nothing here is a picture file.
    // Lengths in the pixels of WukongRig; in the frame of the head x is ahead, y up, z to his right.
    // =========================================================================
    internal sealed class RavenBody
    {
        private const int CapeAcross = 13, CapeRows = 9, Around = 13, LimbRows = 16;

        private static readonly float[] CapeLong = new float[] { 104f, 138f, 176f, 210f, 238f };
        private static readonly int[] MantleRows = new int[] { 1, 2, 2, 3, 3 }, CrestFeathers = new int[] { 2, 3, 5, 7, 9 };
        private static readonly float[] BeakLong = new float[] { 0.62f, 0.74f, 0.86f, 0.96f, 1.04f };

        // From the neck to the hips, from the shoulder to the wrist, from the hip to the ankle: half widths.
        private static readonly float[] TorsoWide = new float[] { 17f, 31f, 36f, 37f, 36.5f, 34.5f, 31.5f, 29f, 28f, 29.5f, 32f, 34.5f, 37f };
        private static readonly float[] ArmWide = new float[] { 10f, 15f, 16f, 15.5f, 14.5f, 13.5f, 12.5f, 12f, 14.5f, 15.5f, 14.5f, 13f, 11.5f, 10.5f, 11.5f };
        private static readonly float[] LegWide = new float[] { 19f, 21f, 21.5f, 21f, 20f, 18.5f, 17f, 15.5f, 15f, 16.5f, 17f, 16f, 14f, 12f, 11f, 11.5f, 13f };

        private readonly WukongBody _b;
        private readonly WukongCloth _cape = new WukongCloth(CapeAcross, CapeRows) { Stiff = 4.5f, Limp = 0.9f, Weight = 520f, Air = 1.5f, Bend = 0.94f, Stray = 72f };
        private readonly WukongCloth[] _panel = new WukongCloth[4], _scarf = new WukongCloth[2];
        private readonly V3[] _solid = new V3[14];
        private readonly float[] _thick = new float[7];
        private V3 _drag;                       // how the air pulls at whatever is stiff
        private double _t;

        public RavenBody(WukongBody bones)
        {
            _b = bones;
            for (int i = 0; i < 4; i++) _panel[i] = new WukongCloth(3, 7) { Stiff = 5f, Limp = 1.5f, Weight = 520f };
            for (int i = 0; i < 2; i++) _scarf[i] = new WukongCloth(1, 14) { Stiff = 1.6f, Limp = 0.45f, Weight = 260f, Air = 1.7f, Bend = 0.8f, Stray = 120f };
        }

        private int Star { get { return Math.Max(1, Math.Min(5, _b.Star)); } }

        public void ResetCloth()
        {
            _cape.Reset();
            foreach (WukongCloth c in _panel) c.Reset();
            foreach (WukongCloth c in _scarf) c.Reset();
            _drag = new V3();
        }

        private static float Sin(float a) { return (float)Math.Sin(a); }
        private static float Cos(float a) { return (float)Math.Cos(a); }
        private static V3 Mix(V3 a, V3 b, float t) { return a + (b - a) * t; }

        // ---------------------------------------------------------------- cloth

        public void StepCloth(float dt, V3 way, V3 push, double t, float rush)
        {
            _t = t;
            float gust = 60f + 220f * rush;
            V3 wind = new V3(-way.X * 2.6f - push.X * 0.55f + gust * 0.45f * (float)Math.Sin(t * 1.9) * (1f - rush), -way.Y * 1.5f - push.Y * 0.45f, gust * 0.4f * (float)Math.Sin(t * 1.2 + 1.0));
            V3 pull = wind * (1f / 1500f);
            float most = pull.Length;
            if (most > 0.8f) pull = pull * (0.8f / most);
            _drag = dt > 0f ? Mix(_drag, pull, 1f - (float)Math.Exp(-dt * 9f)) : pull;

            int s = 0;
            for (int side = 0; side < 2; side++)
            {
                V3 hip = _b.Hip(side), knee = _b.Knee(side);
                _solid[2 * s] = hip; _solid[2 * s + 1] = knee + (knee - hip) * 0.1f; _thick[s++] = 24f;
                _solid[2 * s] = knee; _solid[2 * s + 1] = _b.Ankle(side); _thick[s++] = 18f;
            }
            _solid[2 * s] = _b.Pelvis.O; _solid[2 * s + 1] = _b.Spine(3).O; _thick[s++] = 31f;
            int body = s;
            for (int side = 0; side < 2; side++) { _solid[2 * s] = _b.Shoulder(side); _solid[2 * s + 1] = _b.Elbow(side); _thick[s++] = 16f; }

            // The coat hangs from shoulder to shoulder around his back.
            GearFrame c = _b.Spine(1);
            float full = CapeLong[Star - 1];
            for (int r = 0; r < CapeRows; r++)
            {
                float k = r / (CapeRows - 1f), deep = 20f + (24f + 0.12f * full) * k, wide = 41f + 34f * (float)Math.Pow(k, 0.7);
                for (int i = 0; i < CapeAcross; i++)
                {
                    float x = 1f - 2f * i / (CapeAcross - 1f), a = x * (1.72f - 0.25f * k), fold = (i & 1) == 0 ? 6f * k : -6f * k;
                    float breath = 3.5f * k * (float)Math.Sin(t * 1.7 + i * 0.6);
                    _cape.Goal[r * CapeAcross + i] = c.At(-Cos(a) * (deep + fold) + 2f - 26f * k * full / 238f - breath, 7f - 6f * x * x - full * k * (1f - 0.10f * x * x), Sin(a) * (wide + fold));
                }
            }
            V3 flap = wind + new V3(0f, 80f * (0.4f + rush) * (float)Math.Sin(t * 5.7), 150f * (0.3f + rush) * (float)Math.Sin(t * 4.1));
            _cape.Step(dt, flap, _solid, _thick, s);

            // Four tails of the coat over the legs: front, right, back, left.
            float shorter = 0.72f + 0.07f * Star;
            for (int p = 0; p < 4; p++)
            {
                float a = p * 1.5708f, ca = Cos(a), sa = Sin(a), len = (p == 0 ? 104f : p == 2 ? 112f : 78f) * shorter, w = p % 2 == 0 ? 17f : 15f;
                for (int r = 0; r < 7; r++)
                    for (int i = 0; i < 3; i++)
                    {
                        float k = r / 6f, off = (i - 1) * w * (1f + 0.35f * k), bow = i == 1 ? 3f : 0f;
                        _panel[p].Goal[r * 3 + i] = _b.Pelvis.At(ca * (27f + 9f * k + bow) - sa * off, 16f - len * k, sa * (36f + 9f * k + bow) + ca * off);
                    }
                _panel[p].Step(dt, wind, _solid, _thick, body);
            }

            // The scarf: two long ends from the back of the neck.
            GearFrame n = _b.Spine(0);
            float ends = 11f + 1.6f * Star;
            for (int i = 0; i < 2; i++)
            {
                float sd = i == 0 ? 1f : -1f;
                WukongCloth b = _scarf[i];
                for (int r = 0; r < b.Rows; r++)
                {
                    float k = r / (b.Rows - 1f);
                    b.Goal[r] = n.At(-24f - 78f * k, 6f - r * ends * (0.55f + 0.1f * i) + 12f * Sin(k * 5f + (float)t * 2.1f + i), sd * (9f + 16f * k) + 12f * k * Sin((float)t * 2.4f + i * 2f - k * 4f));
                }
                V3 wave = wind + new V3(0f, 190f * (0.4f + rush) * (float)Math.Sin(t * (6.5 + 5.0 * rush) + i * 1.9), 240f * (0.4f + rush) * (float)Math.Sin(t * 5.1 + i * 1.3));
                b.Step(dt, wave, _solid, _thick, body);
            }
        }

        // ---------------------------------------------------------------- skin

        private struct Piece { public int First, Across, Rows; public bool Round; public float Shade; }

        private readonly List<Piece> _pieces = new List<Piece>();
        private V3[] _p = new V3[8192];
        private float[] _u = new float[8192], _v = new float[8192];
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

        private V3 Screen(V3 p)
        {
            float grow = _k * (1f + p.Z * 0.00055f);
            return new V3(_x0 + p.X * grow, _y0 + p.Y * grow, p.Z * _k);
        }

        private void Set(int i, V3 p, float u, float v) { _p[i] = Screen(p); _u[i] = u; _v[i] = v; }

        private GearFrame Placed(GearFrame f, float size)
        {
            float grow = 1f + f.O.Z * 0.00055f;
            f.O = Screen(f.O);
            f.Scale = _k * size * grow;
            return f;
        }

        // edge: which way the blade of the glaive looks. shut: the eyes. loose: feathers in the air.
        public void Draw(GearBatch batch, GearMaterial skin, float k, float x0, float y0, V3 edge, bool shut, List<LoosePlume> loose)
        {
            _skin = skin;
            _k = k; _x0 = x0; _y0 = y0;
            _n = 0;
            _pieces.Clear();
            SkinTorso();
            for (int side = 0; side < 2; side++)
            {
                SkinLimb(_b.Hip(side), _b.Knee(side), _b.Ankle(side), LegWide, 0.52f, RavenSkins.Leg, side, _b.LegPole(side), true);
                SkinFoot(side);
                SkinLimb(_b.Shoulder(side), _b.Elbow(side), _b.Wrist(side), ArmWide, 0.50f, RavenSkins.Arm, side, _b.ArmPole(side), false);
                SkinHand(side);
            }
            for (int p = 0; p < 4; p++) SkinPanel(_panel[p], p);
            SkinHood();
            SkinMask();
            SkinCape();
            SkinMantle();
            for (int i = 0; i < 2; i++) SkinScarf(_scarf[i], i);
            foreach (LoosePlume f in loose) Feather(f.At - f.Along * (f.Long * 0.5f), f.Along, f.Wide, f.Along * 0f + V3.Cross(f.Along, f.Wide) * (f.Long * 0.22f), f.Long * (0.4f + 0.6f * f.Left), f.Long * 0.17f, RavenSkins.Plume, 1.05f);
            batch.Add(delegate(GearBatch into) { foreach (Piece q in _pieces) into.AddSkin(_skin, _p, _u, _v, q.First, q.Across, q.Rows, q.Round, q.Shade); }, _n * 90);

            batch.Add(RavenGear.Belt, Placed(_b.Spine(10), 1f), 0);
            if (Star >= 3)
                for (int side = 0; side < 2; side++)
                {
                    GearFrame f = _b.Spine(1);
                    f.O = _b.Shoulder(side);
                    if (side == 1) f.S = f.S * -1f;
                    batch.Add(RavenGear.Pauldron(Star), Placed(f, 1f), 0);
                }
            if (!shut)
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    GearFrame e = EyeFrame(sd);
                    batch.Add(RavenGear.Eye, Placed(e, 1f), 0);
                }
            if (_b.HideStaff) return;
            V3 way = _b.StaffDir, ahead = edge - way * V3.Dot(edge, way);
            if (ahead.Length < 0.1f) ahead = V3.Cross(way, new V3(0f, 0f, 1f));
            GearFrame g = new GearFrame();
            g.O = _b.StaffMiddle;
            g.F = ahead.Unit();
            g.U = way;
            g.S = V3.Cross(g.F, g.U);
            batch.Add(RavenGear.Glaive(Star), Placed(g, _b.StaffSize), 0);
        }

        // Where the moon of the glaive is, for its light.
        public V3 MoonAt { get { return _b.StaffEnd(1f); } }

        private void SkinTorso()
        {
            const int A = 21;
            Rectangle t = RavenSkins.Torso;
            int rows = WukongBody.SpineRows, first = Begin(A, rows + 2, true, 1f);
            for (int r = 0; r < rows + 2; r++)
            {
                int i = Math.Max(0, Math.Min(rows - 1, r - 1));
                bool end = r == 0 || r == rows + 1;
                GearFrame f = _b.Spine(i);
                float rowk = i / (rows - 1f), w = TorsoWide[i] * (end ? 0.3f : 1f), deep = w * (0.62f + 0.12f * rowk), chest = 4f * (float)Math.Exp(-(rowk - 0.28f) * (rowk - 0.28f) * 30f);
                for (int c = 0; c < A; c++)
                {
                    float a = 6.2832f * c / (A - 1), x = Cos(a), z = Sin(a);
                    Set(first + r * A + c, f.At(Math.Sign(z) * (float)Math.Pow(Math.Abs(z), 0.85) * deep + (z > 0f ? chest : 0f), 0f, x * w), t.X + (0.5f - 0.5f * x) * (t.Width - 1), t.Y + rowk * (t.Height - 1));
                }
            }
        }

        // One smooth tube over both bones; its middle line goes around the joint in a bow.
        private void SkinLimb(V3 a, V3 joint, V3 b, float[] wide, float middle, Rectangle t, int side, V3 pole, bool leg)
        {
            int rows = LimbRows + 2, first = Begin(Around, rows, true, 1f);
            V3 u0 = (joint - a).Unit(), u1 = (b - joint).Unit(), d = (b - a).Unit();
            V3 hinge = V3.Cross(d, leg ? pole * -1f : pole).Unit();
            float outward = side == 0 ? 1f : -1f, bow = leg ? 24f : 16f, la = (joint - a).Length, lb = (b - joint).Length;
            for (int r = 0; r < rows; r++)
            {
                float s = Math.Max(0f, Math.Min(1f, (r - 1f) / (LimbRows - 1f)));
                bool end = r == 0 || r == rows - 1;
                V3 mid, way;
                float from = s < 0.5f ? (0.5f - s) * 2f * la : (s - 0.5f) * 2f * lb;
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
                float w = WukongRig.At(wide, s) * (end ? (leg && r > 0 ? 0.60f : 0.35f) : 1f);
                float vk = s < 0.5f ? s * 2f * middle : middle + (s - 0.5f) * 2f * (1f - middle);
                if (end) mid = mid + way * (r == 0 ? -w * 0.9f : (leg ? 13f : w * 0.5f));
                for (int c = 0; c < Around; c++)
                {
                    float an = 6.2832f * c / (Around - 1), half = an <= 3.1417f ? an / 3.1416f : (6.2832f - an) / 3.1416f;
                    Set(first + r * Around + c, mid + out_ * (-Cos(an) * w) + front * (Sin(an) * w), t.X + 1f + half * (t.Width - 3), t.Y + vk * (t.Height - 1));
                }
            }
        }

        private void SkinFoot(int side)
        {
            const int Rows = 11, A = 11;
            Rectangle t = RavenSkins.Foot;
            V3 f = _b.Toe(side), up = (_b.Root.U - f * V3.Dot(_b.Root.U, f)).Unit(), across = V3.Cross(f, up).Unit(), heel = _b.Ankle(side) - f * 13f;
            int first = Begin(A, Rows, true, 1f);
            for (int r = 0; r < Rows; r++)
            {
                // A boot that narrows to a point.
                float k = Math.Max(0f, Math.Min(1f, (r - 1f) / (Rows - 3f))), high = 14f - 10f * (float)Math.Pow(k, 0.7), wide = 9.5f + 2.5f * Sin(k * 2.4f) - 5.5f * k * k;
                if (r <= 1) { high *= r == 0 ? 0.1f : 0.78f; wide *= r == 0 ? 0.1f : 0.8f; }
                if (r == Rows - 1) { high *= 0.1f; wide *= 0.1f; }
                V3 mid = heel + f * (58f * k + (r == 0 ? -3f : r == Rows - 1 ? 5f : 0f)) - up * (WukongBody.SoleLow - high - (r == 0 || r == Rows - 1 ? 4f : 0f) - 3f * k * k);
                for (int c = 0; c < A; c++)
                {
                    float a = 6.2832f * c / (A - 1), y = Cos(a), x = Sin(a), half = a <= 3.1417f ? a / 3.1416f : (6.2832f - a) / 3.1416f;
                    Set(first + r * A + c, mid + up * (y * high) + across * (x * wide), t.X + 2f + half * (t.Width - 5), t.Y + 2f + k * (t.Height - 5));
                }
            }
        }

        private void SkinHand(int side)
        {
            const int Rows = 8, A = 13;
            Rectangle t = RavenSkins.Glove;
            V3 fore = (_b.Wrist(side) - _b.Elbow(side)).Unit(), mid = _b.Wrist(side) + fore * 9f, grip = _b.StaffDir;
            grip = grip - fore * (V3.Dot(grip, fore) * 0.8f);
            if (grip.Length < 0.2f) grip = _b.Root.S;
            grip = grip.Unit();
            if (V3.Dot(grip, _b.ArmPole(side)) > 0f) grip = grip * -1f;
            V3 face = V3.Cross(fore, grip).Unit(), along = V3.Cross(grip, face).Unit();
            int first = Begin(A, Rows, true, 1.04f);
            for (int r = 0; r < Rows; r++)
            {
                float b = 3.1416f * (r + 0.02f) / (Rows - 0.96f), y = Cos(b), q = (float)Math.Pow(Sin(b), 0.62);
                for (int c = 0; c < A; c++)
                {
                    float a = 6.2832f * c / (A - 1), x = Cos(a);
                    x = Math.Sign(x) * (float)Math.Pow(Math.Abs(x), 0.8);
                    Set(first + r * A + c, mid + grip * (y * 12.5f) + along * (x * q * 11.5f) + face * (Sin(a) * q * 9.5f), t.X + 3f + (0.5f + 0.5f * x * q) * (t.Width - 7), t.Y + 3f + (0.5f - 0.5f * y) * (t.Height - 7));
                }
            }
        }

        private void SkinPanel(WukongCloth c, int which)
        {
            const int Rows = 11, A = 5;
            Rectangle t = RavenSkins.Panel;
            int first = Begin(A, Rows, false, which == 0 || which == 2 ? 1f : 0.92f);
            for (int r = 0; r < Rows; r++)
                for (int i = 0; i < A; i++) Set(first + r * A + i, WukongBody.Round(c, r * 0.6f, i * 0.5f), t.X + 1f + i / (A - 1f) * (t.Width - 3), t.Y + 1f + r / (Rows - 1f) * (t.Height - 3));
        }

        // ---------------------------------------------------------------- feathers

        private static readonly float[] Outline = new float[] { 0.42f, 0.78f, 0.98f, 1f, 0.92f, 0.70f, 0.06f };

        // A single feather: grows from root along "along", flat across "wide", its end bent by "bend".
        private void Feather(V3 root, V3 along, V3 wide, V3 bend, float length, float width, Rectangle t, float shade)
        {
            const int Rows = 7;
            along = along.Unit();
            wide = (wide - along * V3.Dot(wide, along)).Unit();
            V3 up = V3.Cross(along, wide);
            if (up.Z < 0f) up = up * -1f;
            int first = Begin(3, Rows, false, shade);
            for (int r = 0; r < Rows; r++)
            {
                float k = r / (Rows - 1f), w = width * Outline[r];
                V3 mid = root + along * (length * k) + bend * (k * k);
                Set(first + r * 3, mid - wide * w, t.X + 1f, t.Y + k * (t.Height - 1));
                Set(first + r * 3 + 1, mid + up * (w * 0.22f), t.X + 0.5f * (t.Width - 1), t.Y + k * (t.Height - 1));
                Set(first + r * 3 + 2, mid + wide * w, t.X + t.Width - 2f, t.Y + k * (t.Height - 1));
            }
        }

        private void SkinCape()
        {
            const int Fine = 25, Rows = 17;
            Rectangle t = RavenSkins.Lining;
            int first = Begin(Fine, Rows, false, 0.95f);
            for (int r = 0; r < Rows; r++)
                for (int i = 0; i < Fine; i++) Set(first + r * Fine + i, WukongBody.Round(_cape, r * 0.5f, i * 0.5f), t.X + 1f + i / (Fine - 1f) * (t.Width - 3), t.Y + 1f + r / (Rows - 1f) * (t.Height - 3));

            // Feathers lie on it like tiles on a roof, each row over the one below.
            int rows = 4 + Star, across = 10;
            V3 middle = _b.Spine(1).O;
            for (int r = 0; r < rows; r++)
            {
                float at = (CapeRows - 1f) * (0.02f + 0.86f * r / (rows - 0.4f)), reach = (CapeRows - 1f) / rows * 1.75f;
                int n = across - (r & 1);
                for (int i = 0; i < n; i++)
                {
                    float c = (CapeAcross - 1f) * (i + ((r & 1) == 0 ? 0f : 0.5f)) / (across - 1f);
                    float low = Math.Min(CapeRows - 1f, at + reach);
                    V3 root = WukongBody.Round(_cape, at, c), end = WukongBody.Round(_cape, low, c), half = WukongBody.Round(_cape, (at + low) * 0.5f, c);
                    V3 left = WukongBody.Round(_cape, at, Math.Max(0f, c - 0.5f)), right = WukongBody.Round(_cape, at, Math.Min(CapeAcross - 1f, c + 0.5f)), wide = right - left;
                    V3 along = end - root, out_ = V3.Cross(along, wide).Unit(), away = root - (_b.Pelvis.O + (middle - _b.Pelvis.O) * (1f - at / CapeRows));
                    if (V3.Dot(out_, away) < 0f) out_ = out_ * -1f;
                    // The lowest ones reach beyond the hem.
                    float len = along.Length * (r == rows - 1 ? 1.55f : 1.12f), w = Math.Max(7f, wide.Length * 0.74f * (CapeAcross - 1f) / (across - 1f));
                    V3 bend = (half - (root + end) * 0.5f) * -1.2f;
                    int seed = r * 7 + i * 5;
                    Rectangle f = seed % 11 == 0 && Star >= 3 ? RavenSkins.Silver : r >= rows - 2 ? RavenSkins.Plume : RavenSkins.Dark;
                    Feather(root + out_ * 1.5f, (along + out_ * (5.5f + 0.4f * r)).Unit(), wide, bend, len, w, f, 0.92f + 0.012f * (seed % 13));
                }
            }
        }

        // A thick collar of feathers over the shoulders.
        private void SkinMantle()
        {
            GearFrame c = _b.Spine(0);
            int rows = MantleRows[Star - 1];
            for (int r = rows - 1; r >= 0; r--)
            {
                int n = 15 + 2 * r;
                for (int i = 0; i < n; i++)
                {
                    // From his right side of the throat around the back to the left one.
                    float q = (i + 0.5f) / n * 2f - 1f, a = 3.1416f + q * (2.62f - 0.10f * r), ca = Cos(a), sa = Sin(a), side = Math.Abs(sa);
                    V3 root = c.At(ca * (13f + 3f * r), 3f - 5f * r - 2f * side, sa * (18f + 6f * r));
                    float down = 0.62f + 0.24f * r - 0.30f * side, wag = 0.05f * (float)Math.Sin(_t * 2.6 + i * 0.9 + r);
                    V3 along = c.F * (ca * (0.75f + 0.1f * r)) + c.S * (sa * 1.05f) - c.U * (down + wag) + _drag * 0.35f;
                    V3 wide = c.S * ca - c.F * sa;
                    float len = (30f + 9f * r + 2.4f * Star) * (0.86f + 0.24f * side);
                    Feather(root, along, wide, c.U * (-len * 0.20f), len, 8.2f + 0.8f * r, r == rows - 1 && Star >= 2 ? RavenSkins.Plume : RavenSkins.Dark, 1.0f + 0.03f * (i % 3));
                }
            }
        }

        // ---------------------------------------------------------------- head

        private void SkinHood()
        {
            GearFrame h = _b.HeadAt;
            // What is dark behind the mask.
            Rectangle d = RavenSkins.Shadow;
            int first = Begin(11, 7, true, 1f);
            for (int r = 0; r < 7; r++)
                for (int c = 0; c < 11; c++)
                {
                    float b = 3.1416f * (r + 0.05f) / 6.1f, a = 6.2832f * c / 10f;
                    Set(first + r * 11 + c, h.At(-5f + 20f * Sin(b) * Cos(a), -4f + 29f * Cos(b), 23f * Sin(b) * Sin(a)), d.X + 4f + c * 4f, d.Y + 4f + r * 6f);
                }
            const int Rows = 13, A = 23;
            Rectangle t = RavenSkins.Hood;
            first = Begin(A, Rows, false, 1f);
            for (int r = 0; r < Rows; r++)
            {
                float k = r / (Rows - 1f), q = (float)Math.Sqrt(Math.Max(0.0004f, 1f - Math.Pow(k, 2.7)));
                for (int c = 0; c < A; c++)
                {
                    float phi = (c / (A - 1f) * 2f - 1f) * 2.42f, cs = Cos(phi), sn = Sin(phi), top = (float)Math.Exp(-phi * phi * 3.4f);
                    // A brow that juts out over the mask, and a ridge that runs into a point at the back of the head.
                    float x = 14f - 56f * k + 6f * top * (1f - k) * (1f - k) - 3.5f * Math.Abs(sn) * (1f - k) - 9f * top * k * k;
                    float y = 1f - 4f * k + (37f * cs * (cs < 0f ? 1.18f : 1f) + 7.5f * top * (0.7f + 0.8f * k)) * q + 10f * top * k * k;
                    Set(first + r * A + c, h.At(x, y, 32.5f * sn * q), t.X + 1f + c / (A - 1f) * (t.Width - 3), t.Y + 1f + k * (t.Height - 3));
                }
            }
            // The crest.
            int n = CrestFeathers[Star - 1];
            for (int i = 0; i < n; i++)
            {
                float k = n == 1 ? 0f : i / (n - 1f), sd = (i & 1) == 0 ? 1f : -1f, wag = 0.05f * (float)Math.Sin(_t * 2.2 + i * 1.3);
                V3 root = h.At(12f - 44f * k, 41f + 4f * Sin(k * 3f) - 7f * k * k, sd * (2f + 3f * k));
                V3 along = h.U * (0.95f - 0.80f * k + wag) - h.F * (0.62f + 0.55f * k) + h.S * (sd * (0.10f + 0.16f * k)) + _drag * 0.55f;
                float len = (26f + 5.5f * Star) * (1f - 0.35f * Math.Abs(k - 0.35f));
                Feather(root, along, h.S + h.U * (0.35f * sd), h.F * (-len * 0.16f) + _drag * (len * 0.4f), len, 5.4f + 0.3f * Star, k < 0.5f ? RavenSkins.Plume : RavenSkins.Dark, 1.04f);
            }
        }

        // The mask along its length: from inside the hood to the point of the beak.
        private static readonly float[] MaskAt = new float[] { 0f, 0.10f, 0.24f, 0.36f, 0.46f, 0.58f, 0.72f, 0.88f, 1f };
        private static readonly float[] MaskX = new float[] { -2f, 11f, 20f, 25.5f, 31f, 42f, 56f, 72f, 82f };
        private static readonly float[] MaskY = new float[] { -3f, -3f, -4f, -6.5f, -8.5f, -10.5f, -14.5f, -23f, -32f };
        private static readonly float[] MaskHigh = new float[] { 27f, 27.5f, 24f, 17.5f, 12.5f, 10.2f, 8.2f, 4.8f, 0.5f };
        private static readonly float[] MaskWide = new float[] { 22f, 23f, 20.5f, 15f, 10.6f, 8.4f, 6.6f, 3.6f, 0.4f };

        private V3 MaskPoint(float k, float a, float grow)
        {
            float beak = BeakLong[Star - 1], x = WukongRig.At(MaskAt, MaskX, k), y = WukongRig.At(MaskAt, MaskY, k), h = WukongRig.At(MaskAt, MaskHigh, k), w = WukongRig.At(MaskAt, MaskWide, k);
            if (x > 28f) { x = 28f + (x - 28f) * beak; y = -7.5f + (y + 7.5f) * beak; }
            float ca = Cos(a), sa = Sin(a);
            // A keel along the top of the beak; the chin is flatter.
            float ridge = ca > 0f ? 1f + 0.10f * ca * ca * ca : 0.86f;
            return _b.HeadAt.At(x, y + ca * h * ridge * grow, sa * w * grow);
        }

        private void SkinMask()
        {
            const int Rows = 21, A = 21;
            Rectangle t = RavenSkins.Mask;
            int first = Begin(A, Rows, true, 1.10f);
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < A; c++)
                {
                    float k = r / (Rows - 1f), q = c / (A - 1f);
                    Set(first + r * A + c, MaskPoint(k, q * 6.2832f, 1f), t.X + 1f + q * (t.Width - 3), t.Y + 1f + k * (t.Height - 3));
                }
        }

        // Middle of an eye on the surface of the mask, looking outwards. side: 1 = right.
        public GearFrame EyeFrame(int side)
        {
            const float K = 0.235f, A = 1.02f;
            V3 at = MaskPoint(K, side * A, 1.0f), on = MaskPoint(K + 0.07f, side * A, 1f), low = MaskPoint(K, side * (A + 0.2f), 1f);
            V3 along = (on - at).Unit(), n = V3.Cross(along, low - at).Unit();
            if (V3.Dot(n, at - _b.HeadAt.At(0f, -4f, 0f)) < 0f) n = n * -1f;
            GearFrame f = new GearFrame();
            f.O = at;
            f.F = n;
            f.S = (along - _b.HeadAt.U * 0.42f).Unit();         // slanted: the inner corner is the lower one
            f.S = (f.S - n * V3.Dot(f.S, n)).Unit();
            f.U = V3.Cross(f.S, f.F);
            f.Scale = 1f;
            return f;
        }

        private void SkinScarf(WukongCloth b, int i)
        {
            Rectangle t = RavenSkins.Scarf;
            const int Rows = 27;
            int first = Begin(3, Rows, false, 1f);
            V3 last = _b.Chest.S;
            for (int r = 0; r < Rows; r++)
            {
                float k = r / (Rows - 1f), at = k * (b.Rows - 1);
                V3 p = WukongBody.Line(b, at), way = WukongBody.Line(b, Math.Min(b.Rows - 1f, at + 0.4f)) - WukongBody.Line(b, Math.Max(0f, at - 0.4f));
                V3 wide = V3.Cross(way, new V3(0.25f, 0.2f, 1f)).Unit() + _b.Chest.S * (0.45f * Sin(k * 7f + i + (float)_t * 1.5f));
                wide = (Mix(last, wide.Unit(), 0.6f)).Unit();
                last = wide;
                float w = 6f + 6.5f * Sin(Math.Min(1f, k * 1.1f) * 2.3f);
                for (int c = 0; c < 3; c++) Set(first + r * 3 + c, p + wide * ((c - 1) * w) + new V3(0f, 0f, c == 1 ? 2.5f : 0f), t.X + 1f + c * 0.5f * (t.Width - 3), t.Y + 1f + k * (t.Height - 3));
            }
            if (i > 0) return;
            // Around the neck.
            GearFrame n = _b.Spine(0);
            int ring = Begin(17, 7, true, 1.02f);
            for (int r = 0; r < 7; r++)
                for (int c = 0; c < 17; c++)
                {
                    // A ring lies crosswise in the skin: rows run around its thickness.
                    float a = 6.2832f * c / 16f, k = r / 6f, bulge = Sin(k * 3.1416f);
                    Set(ring + r * 17 + c, n.At(Cos(a) * (15f + 8f * bulge) + 1f, 15f - 19f * k + 2f * Sin(a * 3f), Sin(a) * (17f + 8f * bulge)), t.X + 1f + k * (t.Width - 3), t.Y + 1f + (0.05f + 0.4f * Math.Abs(1f - c / 8f)) * (t.Height - 3));
                }
        }
    }
}
