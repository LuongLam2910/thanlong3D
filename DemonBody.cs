using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopDragon3D
{
    // =========================================================================
    // THE SKINS OF QUỶ VƯƠNG: two pictures for each star with everything he is and wears, see DemonAtlas.cs.
    // =========================================================================
    internal sealed class DemonSkin
    {
        private const int Levels = 5;
        public GearMaterial Body, BodyCut;                              // BodyCut: the same picture for what has holes and a ragged edge
        public readonly GearMaterial[] Face = new GearMaterial[3];      // awake, eyes shut, shouting
        public GearMaterial Curls;                                      // what stands out from head, limbs and waist, cut out

        private static readonly DemonSkin[] _kept = new DemonSkin[DemonCatalog.MaxStar];
        private static readonly int[] _used = new int[DemonCatalog.MaxStar];
        private static int[][] _flat;                                   // no relief at all

        // Nobody has drawn the third star yet: until then he wears what he will wear with four.
        public static int Drawn(int star) { return star == 3 ? 4 : Math.Max(1, Math.Min(DemonCatalog.MaxStar, star)); }

        public static DemonSkin Get(int star)
        {
            // They are big: one that nobody has worn for a while, as after the pictures for the cards, is given back.
            int at = Drawn(star) - 1, now = Environment.TickCount;
            lock (_kept)
            {
                for (int i = 0; i < _kept.Length; i++) if (i != at && _kept[i] != null && unchecked(now - _used[i]) > 20000) _kept[i] = null;
                if (_kept[at] == null) _kept[at] = Load(at + 1);
                _used[at] = Environment.TickCount;
                return _kept[at];
            }
        }

        private static int[] Read(string name, Rectangle[] parts, out byte[][] cut)
        {
            const int n = 1 << GearMaterial.PaintLog;
            int[] px = new int[n * n];
            using (Bitmap b = AssetLoader.LoadPng(name))
            {
                BitmapData d = b.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d.Scan0, px, 0, n * n);
                b.UnlockBits(d);
            }
            cut = new byte[Levels][];
            cut[0] = new byte[n * n];
            for (int i = 0; i < px.Length; i++) { cut[0][i] = (byte)((uint)px[i] >> 24); px[i] &= 0xFFFFFF; }
            // From afar thin points and curls would break up: they stay a little thicker.
            for (int m = 1; m < Levels; m++)
            {
                int w = n >> m, pw = w * 2;
                byte[] from = cut[m - 1], to = cut[m] = new byte[w * w];
                for (int y = 0; y < w; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int at = y * 2 * pw + x * 2;
                        to[y * w + x] = (byte)Math.Min(255, (from[at] + from[at + 1] + from[at + pw] + from[at + pw + 1]) * 9 >> 5);
                    }
            }
            Widen(px, n, parts);
            return px;
        }

        private static DemonSkin Load(int star)
        {
            const int n = 1 << GearMaterial.PaintLog;
            byte[][] bodyCut, lookCut;
            int[] px = Read("demon_skin_" + star + ".png", DemonAtlas.Parts, out bodyCut), look = Read("demon_look_" + star + ".png", DemonAtlas.LookParts, out lookCut), grain = new int[n * n];
            FrameWork.Rows(0, n, n * 10, delegate(int from, int to)
            {
                for (int y = from; y < to; y++)
                    for (int x = 0; x < n; x++)
                    {
                        // The painter has put light and shade in already: only a little more from its lines, none in the face.
                        bool steel = DemonAtlas.Weapon.Contains(x, y);
                        float deep = steel ? 0.22f : 0.09f;
                        int l = Lum(px, x - 1, y), r = Lum(px, x + 1, y), u = Lum(px, x, y - 1), d = Lum(px, x, y + 1);
                        grain[y * n + x] = (steel ? 150 : 0) << 24 | Byte(128f - (r - l) * deep) << 16 | Byte(128f - (d - u) * deep) << 8;
                    }
            });
            DemonSkin skin = new DemonSkin();
            skin.Body = new GearMaterial { Paint = WukongSkins.Smaller(px, Levels), Grain = WukongSkins.Smaller(grain, Levels), Relief = 1f };
            skin.BodyCut = new GearMaterial { Paint = skin.Body.Paint, Grain = skin.Body.Grain, Relief = 1f, Cut = bodyCut };
            if (_flat == null)
            {
                int[] still = new int[n * n];
                for (int i = 0; i < still.Length; i++) still[i] = 128 << 16 | 128 << 8;
                _flat = WukongSkins.Smaller(still, Levels);
            }
            int[][] flat = _flat;
            for (int f = 0; f < 3; f++)
            {
                int[] own = look;
                if (f > 0)
                {
                    Rectangle to = DemonAtlas.Face, src = f == 1 ? DemonAtlas.FaceShut : DemonAtlas.FaceRoar;
                    own = (int[])look.Clone();
                    for (int y = 0; y < to.Height; y++) Array.Copy(look, (src.Y + y) * n + src.X, own, (to.Y + y) * n + to.X, to.Width);
                }
                int[][] paint = WukongSkins.Smaller(own, Levels);
                if (f != 1)
                {
                    // Seen from afar his eyes would drown in lashes and hair: the small copies get bigger, clearer ones.
                    int[] clear = (int[])own.Clone();
                    foreach (Point eye in DemonAtlas.Eyes[star]) Clearer(own, clear, n, eye);
                    int[][] far = WukongSkins.Smaller(clear, Levels);
                    for (int m = 3; m < Levels; m++) paint[m] = far[m];
                }
                for (int m = 2; m < Levels; m++) paint[m] = Sharper(paint[m], n >> m, m == 2 ? 0.5f : 0.9f);
                skin.Face[f] = new GearMaterial { Paint = paint, Grain = flat, Relief = 1f };
            }
            skin.Curls = new GearMaterial { Paint = skin.Face[0].Paint, Grain = flat, Relief = 1f, Cut = lookCut };
            return skin;
        }

        // The parts of the picture grow a little into the empty space between them, so that no black shows at their edges.
        private static void Widen(int[] px, int n, Rectangle[] parts)
        {
            const int far = 5;
            byte[] near = new byte[n * n];
            foreach (Rectangle t in parts)
                for (int y = t.Top; y < t.Bottom; y++)
                    for (int x = t.Left; x < t.Right; x++) near[y * n + x] = 255;
            foreach (Rectangle t in parts)
                for (int y = Math.Max(0, t.Top - far); y < Math.Min(n, t.Bottom + far); y++)
                    for (int x = Math.Max(0, t.Left - far); x < Math.Min(n, t.Right + far); x++)
                    {
                        int fx = Math.Max(t.Left, Math.Min(t.Right - 1, x)), fy = Math.Max(t.Top, Math.Min(t.Bottom - 1, y)), close = far + 1 - Math.Max(Math.Abs(fx - x), Math.Abs(fy - y)), at = y * n + x;
                        if (near[at] >= close || px[at] != 0) continue;
                        near[at] = (byte)close;
                        px[at] = px[fy * n + fx];
                    }
        }

        // Small copies are soft: mouth, nose and strands of hair would be gone from afar.
        private static int[] Sharper(int[] px, int w, float much)
        {
            int[] o = (int[])px.Clone();
            for (int y = 1; y < w - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int at = y * w + x, c = 0;
                    for (int s = 0; s < 24; s += 8)
                    {
                        int mid = px[at] >> s & 255, around = (px[at - 1] >> s & 255) + (px[at + 1] >> s & 255) + (px[at - w] >> s & 255) + (px[at + w] >> s & 255);
                        c |= Byte(mid + (mid - around * 0.25f) * much) << s;
                    }
                    o[at] = c;
                }
            return o;
        }

        // One eye half as large again, its colours stronger and its shadows lighter; fades out towards the brow and the cheek.
        private static void Clearer(int[] from, int[] to, int n, Point eye)
        {
            const float wide = 54f, high = 37f;
            for (int y = eye.Y - (int)high; y <= eye.Y + high; y++)
                for (int x = eye.X - (int)wide; x <= eye.X + wide; x++)
                {
                    float dx = (x - eye.X) / wide, dy = (y - eye.Y) / high, d = dx * dx + dy * dy;
                    if (d >= 1f) continue;
                    float mid = (1f - d) * (1f - d) * (3f - 2f * (1f - d)), sx = eye.X + (x - eye.X) * (1f - 0.28f * mid), sy = eye.Y + (y - eye.Y) * (1f - 0.58f * mid);
                    int ix = (int)sx, iy = (int)sy, c = 0;
                    float fx = sx - ix, fy = sy - iy;
                    float[] v = new float[3];
                    for (int s = 0; s < 3; s++)
                    {
                        int sh = s * 8, a = iy * n + ix;
                        v[s] = ((from[a] >> sh & 255) * (1f - fx) + (from[a + 1] >> sh & 255) * fx) * (1f - fy) + ((from[a + n] >> sh & 255) * (1f - fx) + (from[a + n + 1] >> sh & 255) * fx) * fy;
                    }
                    float grey = (v[0] + v[1] + v[2]) / 3f;
                    for (int s = 0; s < 3; s++) c |= Byte(grey + (v[s] - grey) * (1f + 0.7f * mid) * (1f + 0.16f * mid) + 22f * mid) << s * 8;
                    to[y * n + x] = c;
                }
        }

        private static int Lum(int[] px, int x, int y)
        {
            const int n = 1 << GearMaterial.PaintLog;
            int c = px[Math.Max(0, Math.Min(n - 1, y)) * n + Math.Max(0, Math.Min(n - 1, x))];
            return ((c >> 16 & 255) * 5 + (c >> 8 & 255) * 9 + (c & 255) * 2) >> 4;
        }

        private static int Byte(float v) { return v < 0f ? 0 : (v > 255f ? 255 : (int)v); }
    }

    // =========================================================================
    // THE SHAPE OF HIS HEAD with its hair, in the pixels of the drawings: x to his left, y down, z ahead.
    // =========================================================================
    internal static class DemonHead
    {
        // On the head at a height of the drawing. lon: 0 = in front, positive towards his left.
        public static V3 At(float lon, float y)
        {
            float w = DemonAtlas.At(DemonAtlas.HeadY, DemonAtlas.HeadWide, y), f = DemonAtlas.At(DemonAtlas.HeadY, DemonAtlas.HeadFront, y), b = DemonAtlas.At(DemonAtlas.HeadY, DemonAtlas.HeadBack, y);
            float sn = (float)Math.Sin(lon), cs = (float)Math.Cos(lon);
            return new V3(Math.Sign(sn) * (float)Math.Pow(Math.Abs(sn), 0.92) * w, y, (f + b) * 0.5f + (f - b) * 0.5f * cs);
        }
    }

    // =========================================================================
    // THE BODY OF QUỶ VƯƠNG: made after the user's own drawings. Bones and joints are those of WukongBody; the drawings from in front,
    // from behind and from the side are wrapped around them, his hair, collar, cape and daggers have a shape of their own.
    // Lengths in the pixels of WukongRig; in the frame of the head x is ahead, y up, z to his right.
    // =========================================================================
    internal sealed class DemonBody
    {
        private const int CapeAcross = 9, CapeRows = 9, TubeRows = 17, Around = 17;
        private const float HeadAhead = -5f, HeadLift = 12f;

        private static readonly float[] BladeLong = new float[] { 0f, 108f, 132f, 140f, 156f }, BladeGrip = new float[] { 0f, 0.78f, 0.83f, 0.83f, 0.82f };
        private static readonly float[] HeadRows = new float[] { 112f, 120f, 137f, 166f, 212f, 280f, 350f, 420f, 480f, 525f, 560f, 600f, 640f, 672f, 696f, 718f, 750f, 785f, 825f, 860f, 884f, 893f };

        private readonly WukongBody _b;
        private readonly WukongCloth _cape = new WukongCloth(CapeAcross, CapeRows) { Stiff = 4.2f, Limp = 0.9f, Weight = 520f, Air = 1.5f, Bend = 0.92f, Stray = 84f };
        private readonly WukongCloth[] _band = new WukongCloth[2];
        private readonly WukongCloth _bag = new WukongCloth(1, 3) { Stiff = 5f, Limp = 2f, Weight = 700f, Air = 0.5f };
        private readonly V3[] _solid = new V3[14], _dagger = new V3[2];
        private readonly float[] _thick = new float[7];
        private V3 _drag;                       // how the air pulls at his hair
        private double _t;
        private float _rush;

        public DemonBody(WukongBody bones)
        {
            _b = bones;
            for (int i = 0; i < 2; i++) _band[i] = new WukongCloth(1, 12) { Stiff = 1.8f, Limp = 0.5f, Weight = 300f, Air = 1.6f, Bend = 0.8f, Stray = 110f };
        }

        private int Star { get { return Math.Max(1, Math.Min(5, _b.Star)); } }
        private DemonShape Shape { get { return DemonShape.Stars[DemonSkin.Drawn(Star) - 1]; } }
        public int Daggers { get { return Star == 1 ? 0 : Star <= 3 ? 1 : 2; } }

        public void ResetCloth()
        {
            _cape.Reset();
            _bag.Reset();
            foreach (WukongCloth c in _band) c.Reset();
            _drag = new V3();
        }

        private static float Sin(float a) { return (float)Math.Sin(a); }
        private static float Cos(float a) { return (float)Math.Cos(a); }
        private static V3 Mix(V3 a, V3 b, float t) { return a + (b - a) * t; }
        private static float Row(float[] line, float at) { return WukongRig.At(line, at); }

        // The spine at a height above the hips.
        private GearFrame Level(float up)
        {
            float[] ups = WukongRig.TorsoUp[Star - 1];
            float grow = 130f / ups[0];
            int last = WukongBody.SpineRows - 1;
            GearFrame f;
            if (up >= ups[0] * grow) { f = _b.Spine(0); f.O = f.At(0f, up - ups[0] * grow, 0f); return f; }
            if (up <= ups[last] * grow) { f = _b.Spine(last); f.O = f.At(0f, up - ups[last] * grow, 0f); return f; }
            int i = 0;
            while (i < last - 1 && up < ups[i + 1] * grow) i++;
            float t = (ups[i] * grow - up) / ((ups[i] - ups[i + 1]) * grow);
            GearFrame a = _b.Spine(i), b = _b.Spine(i + 1);
            f = a;
            f.O = Mix(a.O, b.O, t);
            f.F = Mix(a.F, b.F, t).Unit();
            f.U = Mix(a.U, b.U, t).Unit();
            f.S = Mix(a.S, b.S, t).Unit();
            return f;
        }

        // ---------------------------------------------------------------- cloth

        public void StepCloth(float dt, V3 way, V3 push, double t, float rush)
        {
            _t = t;
            _rush = rush;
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
                _solid[2 * s] = hip; _solid[2 * s + 1] = knee + (knee - hip) * 0.1f; _thick[s++] = 23f;
                _solid[2 * s] = knee; _solid[2 * s + 1] = _b.Ankle(side); _thick[s++] = 17f;
            }
            _solid[2 * s] = _b.Pelvis.O; _solid[2 * s + 1] = _b.Spine(3).O; _thick[s++] = 29f;
            int body = s;
            for (int side = 0; side < 2; side++) { _solid[2 * s] = _b.Shoulder(side); _solid[2 * s + 1] = _b.Elbow(side); _thick[s++] = 15f; }

            V3 flap = wind + new V3(0f, 80f * (0.4f + rush) * (float)Math.Sin(t * 5.7), 150f * (0.3f + rush) * (float)Math.Sin(t * 4.1));
            if (Star == 5)
            {
                // The plates of its collar lie on his shoulder blades, the rags spread to both sides behind him.
                GearFrame c = _b.Spine(1);
                const float Full = 262f;
                for (int r = 0; r < CapeRows; r++)
                    for (int i = 0; i < CapeAcross; i++)
                    {
                        float k = r / (CapeRows - 1f), x = 1f - 2f * i / (CapeAcross - 1f), fold = (i & 1) == 0 ? 6f * k : -6f * k, breath = 4f * k * (float)Math.Sin(t * 1.7 + i * 0.6);
                        _cape.Goal[r * CapeAcross + i] = c.At(-27f + 16f * x * x * (1f - k) - 40f * k - fold - breath, 20f - 6f * x * x * (1f - k) - Full * k * (1f - 0.07f * x * x), x * (112f + 40f * k));
                    }
                _cape.Step(dt, flap, _solid, _thick, s);
                for (int i = 0; i < 2; i++) StepBand(i, dt, wind, _b.Pelvis.At(-19f, 30f, i == 0 ? 20f : -20f), 11.5f, 7.5f, 15f, body);
            }
            else if (Star == 4)
            {
                // The tail of the coat hangs around the back of his waist.
                const float Full = 158f;
                for (int r = 0; r < CapeRows; r++)
                    for (int i = 0; i < CapeAcross; i++)
                    {
                        float k = r / (CapeRows - 1f), x = 1f - 2f * i / (CapeAcross - 1f), fold = (i & 1) == 0 ? 5f * k : -5f * k;
                        float a = Math.Max(-1.9f, Math.Min(1.9f, x * (4.3f - 2.9f * (float)Math.Pow(k, 0.6))));
                        _cape.Goal[r * CapeAcross + i] = _b.Pelvis.At(-Cos(a) * (25f + 30f * k + fold) - 10f * k, 40f - Full * k, Sin(a) * (40f + 32f * k + fold));
                    }
                _cape.Step(dt, flap, _solid, _thick, body);
            }
            else if (Star == 2)
                for (int i = 0; i < 2; i++)
                {
                    // The cords of his hood.
                    float sd = i == 0 ? 1f : -1f;
                    WukongCloth b = _band[i];
                    for (int r = 0; r < b.Rows; r++)
                    {
                        float k = r / (b.Rows - 1f);
                        b.Goal[r] = _b.Spine(1).At(21f + 13f * (float)Math.Sqrt(k), 5f - 36f * k, sd * (17f + 2f * k));
                    }
                    b.Step(dt, wind * 0.35f, _solid, _thick, 0);
                }
            else if (Star == 1)
            {
                for (int r = 0; r < 3; r++) _bag.Goal[r] = _b.Pelvis.At(2f, 12f - 34f * r, 43f + 2f * r);
                _bag.Step(dt, wind * 0.6f, _solid, _thick, 0);
            }
        }

        private void StepBand(int i, float dt, V3 wind, V3 from, float back, float down, float aside, int solids)
        {
            float sd = i == 0 ? 1f : -1f, t = (float)_t;
            WukongCloth b = _band[i];
            GearFrame p = _b.Pelvis;
            for (int r = 0; r < b.Rows; r++)
            {
                float k = r / (b.Rows - 1f);
                b.Goal[r] = from - p.F * (r * back * 0.8f) - p.U * (r * down + 9f * Sin(k * 5f + t * 2.1f + i)) + p.S * (sd * aside * k + 11f * k * Sin(t * 2.4f + i * 2f - k * 4f));
            }
            V3 wave = wind + new V3(0f, 190f * (0.4f + _rush) * (float)Math.Sin(_t * (6.5 + 5.0 * _rush) + i * 1.9), 240f * (0.4f + _rush) * (float)Math.Sin(_t * 5.1 + i * 1.3));
            b.Step(dt, wave, _solid, _thick, solids);
        }

        // ---------------------------------------------------------------- skin

        private struct Piece { public int First, Across, Rows; public bool Round; public GearMaterial Mat; public float Shade; }

        private readonly List<Piece> _pieces = new List<Piece>();
        private V3[] _p = new V3[8192];
        private float[] _u = new float[8192], _v = new float[8192];
        private int _n;
        private float _k, _x0, _y0;
        private GearMaterial _skin, _cut, _look, _curls;

        private int Begin(int across, int rows, bool round, float shade) { return Begin(across, rows, round, shade, _skin); }

        private int Begin(int across, int rows, bool round, float shade, GearMaterial mat)
        {
            if (_n + across * rows > _p.Length)
            {
                int more = Math.Max(_p.Length * 2, _n + across * rows);
                Array.Resize(ref _p, more); Array.Resize(ref _u, more); Array.Resize(ref _v, more);
            }
            Piece q = new Piece();
            q.First = _n; q.Across = across; q.Rows = rows; q.Round = round; q.Shade = shade; q.Mat = mat;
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

        // u, v: 0..1 across and down one of the parts of the skin.
        private void Set(int i, V3 p, Rectangle t, float u, float v) { Set(i, p, t.X + 1f + u * (t.Width - 3), t.Y + 1f + v * (t.Height - 3)); }

        // face: 0 = awake, 1 = eyes shut, 2 = shouting.
        public void Draw(GearBatch batch, int face, float k, float x0, float y0)
        {
            DemonSkin skin = DemonSkin.Get(Star);
            _skin = skin.Body;
            _cut = skin.BodyCut;
            _look = skin.Face[face];
            _curls = skin.Curls;
            _k = k; _x0 = x0; _y0 = y0;
            _n = 0;
            _pieces.Clear();
            DemonShape s = Shape;
            SkinTorso(s);
            SkinNeck();
            for (int side = 0; side < 2; side++)
            {
                SkinLimb(_b.Hip(side), _b.Knee(side), _b.Ankle(side), s.LegWide, s.LegDeep, s.LegAhead, 0.506f, DemonAtlas.Leg, side, _b.LegPole(side), true);
                SkinFoot(s, side);
                SkinLimb(Shoulder(side), _b.Elbow(side), _b.Wrist(side), s.ArmWide, s.ArmDeep, null, 0.5f, DemonAtlas.Arm, side, _b.ArmPole(side), false);
                SkinHand(side);
                _dagger[side] = DaggerWay(side);
                if (side < Daggers && !_b.HideStaff) SkinDagger(s, side);
            }
            SkinCollar();
            SkinHead();
            SkinCurls();
            if (Star == 5) SkinWaist();
            if (Star >= 4) SkinCape();
            if (Star == 5) for (int i = 0; i < 2; i++) SkinBand(_band[i], 12.5f, 25);
            if (Star == 2) for (int i = 0; i < 2; i++) SkinBand(_band[i], 1.7f, 9);
            if (Star == 1) SkinBag();
            batch.Add(delegate(GearBatch into) { foreach (Piece q in _pieces) into.AddSkin(q.Mat, _p, _u, _v, q.First, q.Across, q.Rows, q.Round, q.Shade); }, _n * 90);
        }

        private void SkinTorso(DemonShape s)
        {
            const int A = 29, N = DemonAtlas.TorsoRows;
            int first = Begin(A, N + 2, true, 0.95f);
            for (int r = 0; r < N + 2; r++)
            {
                int i = Math.Max(0, Math.Min(N - 1, r - 1));
                float rowk = i / (N - 1f), up = (DemonAtlas.HipY - DemonAtlas.TorsoTop - (DemonAtlas.TorsoLow - DemonAtlas.TorsoTop) * rowk) * DemonAtlas.Px, small = r == 0 ? 0.55f : r == N + 1 ? 0.45f : 1f;
                GearFrame f = Level(up + (r == 0 ? 4f : r == N + 1 ? -5f : 0f));
                for (int c = 0; c < A; c++)
                {
                    float q = c / (A - 1f), a = 6.2832f * q, x = Cos(a), z = Sin(a);
                    Set(first + r * A + c, f.At(Math.Sign(z) * (float)Math.Pow(Math.Abs(z), 0.86) * s.TorsoDeep[i] * small + s.TorsoAhead[i], 0f, x * s.TorsoWide[i] * small), DemonAtlas.Torso, q, rowk);
                }
            }
        }

        private void SkinNeck()
        {
            const int A = 17, Rows = 6;
            int first = Begin(A, Rows, true, 0.94f);
            V3 low = _b.Spine(0).At(1f, -7f, 0f), high = _b.HeadAt.At(HeadAhead - 1.5f, HeadLift - 12f, 0f);
            for (int r = 0; r < Rows; r++)
            {
                float k = r / (Rows - 1f), wide = 13.4f - 2.8f * k + 6f * (1f - k) * (1f - k);
                V3 mid = Mix(low, high, k), front = Mix(_b.Spine(0).F, _b.HeadAt.F, k * 0.6f).Unit(), side = Mix(_b.Spine(0).S, _b.HeadAt.S, k * 0.6f).Unit();
                for (int c = 0; c < A; c++)
                {
                    float q = c / (A - 1f), a = 6.2832f * q;
                    Set(first + r * A + c, mid + side * (Cos(a) * wide) + front * (Sin(a) * (11f + 3f * (1f - k))), DemonAtlas.Neck, q, 1f - k);
                }
            }
        }

        // One smooth tube over both bones; its middle line goes around the joint in a bow. The drawing goes all the way around it.
        private void SkinLimb(V3 a, V3 joint, V3 b, float[] wide, float[] deep, float[] ahead, float middle, Rectangle t, int side, V3 pole, bool leg)
        {
            const int Cap = 5, Rows = TubeRows + Cap + 1;      // the shoulder is round
            int first = Begin(Around, Rows, true, leg || Star != 5 ? 0.93f : 0.85f);
            V3 u0 = (joint - a).Unit(), u1 = (b - joint).Unit(), d = (b - a).Unit();
            V3 hinge = V3.Cross(d, leg ? pole * -1f : pole).Unit();
            float outward = side == 0 ? 1f : -1f, bow = leg ? 24f : 16f, la = (joint - a).Length, lb = (b - joint).Length;
            for (int r = 0; r < Rows; r++)
            {
                float s = Math.Max(0f, Math.Min(1f, (r - Cap) / (TubeRows - 1f)));
                bool end = r == Rows - 1;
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
                float vk = s < 0.5f ? s * 2f * middle : middle + (s - 0.5f) * 2f * (1f - middle), small = end ? (leg ? 0.8f : 0.45f) : r < Cap ? Sin(1.5708f * (r + 0.35f) / (Cap + 0.35f)) : 1f;
                float w = Row(wide, vk) * small, h = Row(deep, vk) * small, off = ahead == null ? 0f : Row(ahead, vk);
                if (end) mid = mid + way * (leg ? 9f : w * 0.5f);
                else if (r < Cap) mid = mid - way * (Row(wide, 0f) * (leg || Star == 5 ? 1.05f : 0.78f) * Cos(1.5708f * (r + 0.35f) / (Cap + 0.35f)));
                for (int c = 0; c < Around; c++)
                {
                    float q = c / (Around - 1f), an = 6.2832f * q;
                    Set(first + r * Around + c, mid + out_ * (-Cos(an) * w) + front * (Sin(an) * h + off), t, q, vk);
                }
                if (r >= Cap && !end) { _rowMid[r - Cap] = mid; _rowOut[r - Cap] = out_; _rowFront[r - Cap] = front; _rowAt[r - Cap] = vk; }
            }
            if (Star == 5) SkinSpikes(leg);
        }

        private readonly V3[] _rowMid = new V3[TubeRows], _rowOut = new V3[TubeRows], _rowFront = new V3[TubeRows];
        private readonly float[] _rowAt = new float[TubeRows];

        // Two sheets along the limb that cross in its middle, one with its outline from in front, one from the side: what is drawn
        // beyond the round limb stands out of it, the rest is hidden inside.
        private void SkinSpikes(bool leg)
        {
            const int A = 5;
            int from = leg ? TubeRows / 2 - 1 : TubeRows / 2 - 2, rows = TubeRows - from;
            for (int sheet = 0; sheet < 2; sheet++)
            {
                Rectangle t = leg ? (sheet == 0 ? DemonAtlas.LegFront : DemonAtlas.LegSide) : sheet == 0 ? DemonAtlas.ArmFront : DemonAtlas.ArmSide;
                int first = Begin(A, rows, false, 0.98f, _curls);
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < A; c++)
                    {
                        float u = c / (A - 1f), d = DemonAtlas.SpikeHalf * DemonAtlas.Px * (1f - 2f * u) * 1.06f;
                        V3 aside = sheet == 0 ? _rowOut[from + r] : _rowFront[from + r] * -1f;
                        Set(first + r * A + c, _rowMid[from + r] + aside * d, t, u, _rowAt[from + r]);
                    }
            }
        }

        // The plates around his waist, the same way: to both sides, behind and in front.
        private void SkinWaist()
        {
            const int A = 5, Rows = 6;
            for (int sheet = 0; sheet < 4; sheet++)
            {
                int first = Begin(A, Rows, false, 1f, _curls);
                Rectangle t = sheet < 2 ? DemonAtlas.WaistFront : sheet == 2 ? DemonAtlas.WaistBack : DemonAtlas.WaistSide;
                for (int r = 0; r < Rows; r++)
                {
                    float v = r / (Rows - 1f);
                    GearFrame f = Level((DemonAtlas.HipY - DemonAtlas.WaistTop - (DemonAtlas.WaistLow - DemonAtlas.WaistTop) * v) * DemonAtlas.Px);
                    for (int c = 0; c < A; c++)
                    {
                        float u = c / (A - 1f), d = (DemonAtlas.WaistOut - DemonAtlas.WaistIn) * u;
                        V3 p = sheet < 2 ? f.At(2f, 0f, (sheet == 0 ? 1f : -1f) * (DemonAtlas.WaistIn + d) * DemonAtlas.Px * 1.03f) : f.At((sheet == 2 ? -20f - d : 20f + d) * DemonAtlas.Px, 0f, 0f);
                        Set(first + r * A + c, p, t, u, v);
                    }
                }
            }
        }

        private void SkinFoot(DemonShape s, int side)
        {
            const int Rows = 13, A = 13;
            V3 f = _b.Toe(side), up = (_b.Root.U - f * V3.Dot(_b.Root.U, f)).Unit(), across = V3.Cross(f, up).Unit();
            float lng = s.FootLong[0], back = Row(s.LegDeep, 1f) + 1.5f;
            V3 heel = _b.Ankle(side) - f * back - up * WukongBody.SoleLow;
            int first = Begin(A, Rows, true, 1f);
            for (int r = 0; r < Rows; r++)
            {
                float k = Math.Max(0f, Math.Min(1f, (r - 1f) / (Rows - 3f))), high = Row(s.FootHigh, k), wide = 9.6f + 3.6f * Sin(Math.Min(1f, k * 1.12f) * 2.6f);
                if (r <= 1) { wide *= r == 0 ? 0.2f : 0.78f; high *= r == 0 ? 0.8f : 1f; }
                if (r >= Rows - 2) { wide *= r == Rows - 1 ? 0.15f : 0.62f; high *= r == Rows - 1 ? 0.35f : 0.85f; }
                for (int c = 0; c < A; c++)
                {
                    float a = 6.2832f * c / (A - 1), y = Cos(a), x = Sin(a), box = Math.Sign(x) * (float)Math.Pow(Math.Abs(x), 0.62);
                    Set(first + r * A + c, heel + f * (lng * k + (r == 0 ? -1.5f : r == Rows - 1 ? 1.5f : 0f)) + up * (high * (0.5f + 0.5f * y)) + across * (box * wide), DemonAtlas.Foot, 0.02f + 0.90f * k, 0.5f - 0.5f * y);
                }
            }
        }

        // Where a dagger points: the right one as the pose has it, the left one as it lies in the fist.
        private V3 DaggerWay(int side)
        {
            if (side == 0) return _b.StaffDir;
            // At rest and while he plays with them the left one mirrors the right one.
            if (Calm > 0.99f) return Mirrored;
            V3 fore = (_b.Wrist(1) - _b.Elbow(1)).Unit(), pole = _b.ArmPole(1), front = (pole - fore * V3.Dot(pole, fore)).Unit() * -1f;
            float trail = Math.Min(1f, _rush * 1.4f);
            V3 way = (front * (0.85f * (1f - trail)) + fore * (0.62f + 0.4f * trail)).Unit();
            return Calm < 0.01f ? way : Mix(way, Mirrored, Calm).Unit();
        }

        // Where the cape ends: at one side, in the middle, at the other side.
        public V3 CapeEnd(int i) { return _cape.P[(CapeRows - 2) * CapeAcross + (i == 0 ? 1 : i == 1 ? CapeAcross / 2 : CapeAcross - 2)]; }

        public float Calm;
        private V3 Mirrored { get { return _b.StaffDir - _b.Root.S * (2f * V3.Dot(_b.StaffDir, _b.Root.S)); } }

        // As broad as he is drawn.
        private V3 Shoulder(int side) { return _b.Shoulder(side) + _b.Spine(0).S * ((side == 0 ? 1f : -1f) * (Star == 5 ? 6f : 1f)) - _b.Spine(0).U * (Star == 5 ? 0f : 4f); }

        public V3 Hand(int side) { return side == 0 ? _b.HandR : _b.HandL; }

        // The point of a dagger; without one the fist.
        public V3 Tip(int side)
        {
            float far = side < Daggers ? BladeLong[Star - 1] * BladeGrip[Star - 1] : 16f;
            return Hand(side) + DaggerWay(side) * far;
        }

        private void SkinHand(int side)
        {
            const int Rows = 9, A = 15;
            V3 fore = (_b.Wrist(side) - _b.Elbow(side)).Unit(), mid = _b.Wrist(side) + fore * 9f, grip = DaggerWay(side);
            grip = grip - fore * V3.Dot(grip, fore);
            if (grip.Length < 0.15f) grip = _b.ArmPole(side) * -1f - fore * V3.Dot(_b.ArmPole(side) * -1f, fore);
            grip = grip.Unit();
            V3 face = V3.Cross(fore, grip).Unit();
            int first = Begin(A, Rows, true, 1.02f);
            for (int r = 0; r < Rows; r++)
            {
                float b = 3.1416f * (r + 0.02f) / (Rows - 0.96f), y = Cos(b), q = (float)Math.Pow(Sin(b), 0.55);
                for (int c = 0; c < A; c++)
                {
                    float a = 6.2832f * c / (A - 1), x = Cos(a);
                    x = Math.Sign(x) * (float)Math.Pow(Math.Abs(x), 0.8);
                    Set(first + r * A + c, mid + grip * (y * 11.5f) + fore * (x * q * 12.5f) + face * (Sin(a) * q * 8.6f), DemonAtlas.Hand, 0.5f + 0.48f * x * q, 0.5f - 0.48f * y);
                }
            }
        }

        // Two sides that bulge a little.
        private void SkinDagger(DemonShape s, int side)
        {
            const int Rows = 11;
            V3 way = _dagger[side], edge = V3.Cross(way, new V3(0f, 0f, 1f));
            if (edge.Length < 0.25f) edge = edge + V3.Cross(way, new V3(0f, 1f, 0f)) * 0.5f;
            edge = edge.Unit() * (side == 0 ? 1f : -1f);
            V3 flat = V3.Cross(way, edge).Unit();
            float lng = BladeLong[Star - 1], half = lng * s.WeaponAcross * 0.5f, grip = BladeGrip[Star - 1];
            for (int face = 0; face < 2; face++)
            {
                int first = Begin(5, Rows, false, 1.12f, _cut);
                for (int r = 0; r < Rows; r++)
                    for (int c = 0; c < 5; c++)
                    {
                        float k = r / (Rows - 1f), x = c * 0.5f - 1f, thick = (1f - Math.Abs(x)) * (k > 0.6f ? 3.6f : 2.4f) * Math.Min(1f, k * 6f);
                        Set(first + r * 5 + c, Hand(side) + way * ((grip - k) * lng) + edge * (x * half) + flat * (face == 0 ? thick : -thick), DemonAtlas.Weapon, c * 0.25f, k);
                    }
            }
        }

        // Stands around his neck, open in front. In two halves, because the drawing begins and ends at his right side.
        private void SkinCollar()
        {
            float[] n = DemonAtlas.Collars[DemonSkin.Drawn(Star) - 1];
            if (n == null) return;
            const int A = 14, Rows = 8;
            for (int part = 0; part < 4; part++)
            {
                bool right = part < 2;
                float thin = (part & 1) * 1.6f;
                int first = Begin(A, Rows, false, (part & 1) == 0 ? 1f : 0.66f);
                for (int r = 0; r < Rows; r++)
                    for (int c = 0; c < A; c++)
                    {
                        float k = r / (Rows - 1f), open = (n[7] + (n[8] - n[7]) * k) * 0.0174533f;
                        // From the opening over his right side (0), or over the back up to there (2 pi).
                        float q = c / (A - 1f), a = right ? (1.5708f - open) * (1f - q) : 1.5708f + open + (4.7124f - open) * q, x = Cos(a), z = Sin(a), behind = Math.Max(0f, -z);
                        float y = n[0] + (n[1] + (n[6] - n[1]) * behind - n[0]) * k;
                        float wide = DemonAtlas.CollarWide(n, k) * DemonAtlas.Px - thin, deep = DemonAtlas.CollarDeep(n, k) * DemonAtlas.Px - thin;
                        Set(first + r * A + c, Level((DemonAtlas.HipY - y) * DemonAtlas.Px).At(z * deep - 1f + 2f * k, 0f, x * wide), DemonAtlas.Collar, a / 6.2832f, k);
                    }
            }
        }

        // ---------------------------------------------------------------- head

        // A place in the drawings of his head (x to his left, y down, z ahead), in space.
        private V3 InHead(V3 p) { return _b.HeadAt.At(HeadAhead + p.Z * DemonAtlas.HeadPx, HeadLift + (DemonAtlas.FaceY - p.Y) * DemonAtlas.HeadPx, -p.X * DemonAtlas.HeadPx); }

        private void SkinHead()
        {
            const int A = 57;
            int rows = HeadRows.Length, first = Begin(A, rows, true, 1f, _look);
            for (int r = 0; r < rows; r++)
            {
                float y = HeadRows[r], v = Math.Max(0f, Math.Min(1f, (y - DemonAtlas.TopY) / (DemonAtlas.ChinY - DemonAtlas.TopY))), end = r == 0 || r == rows - 1 ? 0.25f : 1f;
                float nose = (float)(Math.Pow(Math.Max(0f, Math.Min(1f, (y - 555f) / 135f)), 1.3) * (1f - Math.Max(0f, Math.Min(1f, (y - 696f) / 26f))));
                for (int c = 0; c < A; c++)
                {
                    float q = c / (A - 1f) * 2f - 1f, lon = DemonAtlas.Lon(q, y);
                    V3 p = DemonHead.At(lon, y);
                    p.X *= end;
                    if (end < 1f) p.Z = (r == 0 ? 20f : 210f) + (p.Z - (r == 0 ? 20f : 210f)) * end;
                    float in_ = lon * 57.3f / 6.2f;
                    p.Z += 46f * nose * (float)Math.Exp(-in_ * in_);
                    // The hollows of his eyes.
                    float ex = (Math.Abs(p.X) - 100f) / 48f, ey = (y - 585f) / 34f;
                    if (Math.Abs(lon) < 1.4f) p.Z -= 9f * (float)Math.Exp(-ex * ex - ey * ey);
                    Set(first + r * A + c, InHead(p), DemonAtlas.Head, (q + 1f) * 0.5f, v);
                }
            }
        }

        // Sheets with the drawn outline of his hair that stand in his head, crossways: whatever way he looks, one of them shows every curl
        // around the head as it was drawn. turn: 0 = the drawing from in front, 90 = the one from the side.
        private void SkinCurls()
        {
            HairSheet(DemonAtlas.HairFront, 0f, 6f, 800f, DemonAtlas.CurlLeft, DemonAtlas.CurlRight);
            HairSheet(DemonAtlas.HairSide, 90f, 6f, 600f, DemonAtlas.CurlLeft, DemonAtlas.CurlRight);
            HairSheet(DemonAtlas.HairSide, 90f, 600f, 830f, DemonAtlas.CurlLeft, -60f);
            HairSheet(DemonAtlas.HairFront, 45f, 6f, 545f, DemonAtlas.CurlLeft, DemonAtlas.CurlRight);
            HairSheet(DemonAtlas.HairFront, -45f, 6f, 545f, DemonAtlas.CurlLeft, DemonAtlas.CurlRight);
        }

        private void HairSheet(Rectangle t, float turn, float top, float low, float left, float right)
        {
            const int A = 11;
            int rows = Math.Max(4, (int)((low - top) / 80f) + 2), first = Begin(A, rows, false, 0.96f, _curls);
            float ax = Cos(turn * 0.0174533f), az = Sin(turn * 0.0174533f);
            GearFrame h = _b.HeadAt;
            // Seen along its edge a sheet would draw a line over the hair: it draws back into the head.
            float facing = Math.Abs((h.S * az - h.F * ax).Z), near = (h.F * az - h.S * ax).Z, size = 0.70f + 0.34f * Math.Max(0f, Math.Min(1f, (facing - 0.34f) / 0.32f));
            V3 pull = new V3(-V3.Dot(_drag, h.S), -V3.Dot(_drag, h.U), V3.Dot(_drag, h.F));     // in the directions of the drawings
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < A; c++)
                {
                    float u = c / (A - 1f), v = r / (rows - 1f), d = left + (right - left) * u, y = top + (low - top) * v;
                    float far = Math.Max(0f, (float)Math.Sqrt(d * d + (y - 380f) * (y - 380f)) / 330f - 0.72f) * (y < 620f ? 1f : 0.4f);
                    V3 p = new V3(ax * d, y, (turn == 90f ? 0f : 12f) + az * d) + pull * (170f * far);
                    p.X += 16f * far * Sin((float)_t * 2.1f + d * 0.011f + turn);
                    p.Y += 10f * far * Sin((float)_t * 2.7f + d * 0.017f + turn);
                    // The side that comes towards the viewer would stick out of his hair in front.
                    float ahead = Math.Max(0f, Math.Min(1f, (near * d / 300f - 0.12f) / 0.45f)), here = size * (1f - 0.24f * ahead);
                    p = new V3(p.X * here, 400f + (p.Y - 400f) * here, p.Z * here);
                    Set(first + r * A + c, InHead(p), t, (d - DemonAtlas.CurlLeft) / (DemonAtlas.CurlRight - DemonAtlas.CurlLeft), (y - DemonAtlas.CurlTop) / (DemonAtlas.CurlLow - DemonAtlas.CurlTop));
                }
        }

        // Middle of an eye, looking outwards. side: 1 = right.
        public GearFrame EyeFrame(int side)
        {
            GearFrame f = _b.HeadAt;
            Point eye = DemonAtlas.Eyes[Star][side > 0 ? 0 : 1];
            f.O = InHead(new V3((eye.X - 351.5f) * 1.947f, DemonAtlas.TopY + (eye.Y - 2f) * 1.625f, 262f));
            f.F = (f.F + f.S * (side * 0.35f)).Unit();
            return f;
        }

        // The crack in his armour, on the left of his chest.
        public GearFrame CrackFrame()
        {
            GearFrame f = Level(112f);
            f.O = f.At(Shape.TorsoDeep[3] * 0.85f + 2f, 0f, -21f);
            f.F = (f.F - f.S * 0.3f).Unit();
            return f;
        }

        // ---------------------------------------------------------------- what flows

        private void SkinCape()
        {
            const int Fine = 25, Rows = 25;
            int first = Begin(Fine, Rows, false, 1f, _cut);
            for (int r = 0; r < Rows; r++)
                for (int i = 0; i < Fine; i++)
                    Set(first + r * Fine + i, WukongBody.Round(_cape, r / (Rows - 1f) * (CapeRows - 1), i / (Fine - 1f) * (CapeAcross - 1)), DemonAtlas.Flow, i / (Fine - 1f), r / (Rows - 1f));
        }

        private void SkinBand(WukongCloth b, float half, int rows)
        {
            int first = Begin(3, rows, false, 1f, _cut);
            V3 last = _b.Chest.S;
            for (int r = 0; r < rows; r++)
            {
                float k = r / (rows - 1f), at = k * (b.Rows - 1);
                V3 p = WukongBody.Line(b, at), way = WukongBody.Line(b, Math.Min(b.Rows - 1f, at + 0.4f)) - WukongBody.Line(b, Math.Max(0f, at - 0.4f));
                V3 wide = V3.Cross(way, new V3(0.25f, 0.2f, 1f)).Unit();
                if (V3.Dot(wide, last) < 0f) wide = wide * -1f;
                last = wide = Mix(last, wide, 0.6f).Unit();
                for (int c = 0; c < 3; c++) Set(first + r * 3 + c, p + wide * ((c - 1) * half) + new V3(0f, 0f, c == 1 ? half * 0.2f : 0f), DemonAtlas.Flow2, c * 0.5f, k);
            }
        }

        // The bag of his first days: a strap from the left shoulder to the right hip, and the bag beside his hip.
        private void SkinBag()
        {
            // Up his chest, over the shoulder in a small bow and down his back.
            const int Side = 16, Bow = 6, Rows = Side * 2 + Bow;
            DemonShape s = Shape;
            {
                int strap = Begin(3, Rows, false, 1f);
                for (int r = 0; r < Rows; r++)
                {
                    float bow = r < Side ? 0f : r < Side + Bow ? 3.1416f * (r - Side + 1f) / (Bow + 1f) : 3.1416f, k = r < Side ? 1f - r / (Side - 1f) : r < Side + Bow ? 0f : (r - Side - Bow) / (Side - 1f), up = 133f - 121f * k + 2.6f * Sin(bow), z = -26f + 66f * k, row = Math.Max(0f, Math.Min(1f, (DemonAtlas.HipY - up / DemonAtlas.Px - DemonAtlas.TorsoTop) / (DemonAtlas.TorsoLow - DemonAtlas.TorsoTop)));
                    float w = Row(s.TorsoWide, row) + 1f, d = Row(s.TorsoDeep, row) + 1.6f, on = Math.Max(-1f, Math.Min(1f, z / w)), x = d * (float)Math.Pow(Math.Max(0f, 1f - on * on), 0.43) * Cos(bow) + Row(s.TorsoAhead, row);
                    GearFrame f = Level(up);
                    V3 p = f.At(x, 0f, Math.Min(w, z)), wide = (f.S * 0.88f + f.U * 0.48f) * 4.4f;
                    for (int c = 0; c < 3; c++) Set(strap + r * 3 + c, p + wide * (c - 1f), DemonAtlas.Strap, c * 0.5f, (k * 3f) % 1f * 0.94f + 0.03f);
                }
            }
            const int A = 7;
            V3 top = WukongBody.Line(_bag, 0f), low = WukongBody.Line(_bag, 2f), down = (low - top).Unit(), ahead = _b.Pelvis.F, out_ = V3.Cross(ahead, down).Unit();
            if (V3.Dot(out_, _b.Pelvis.S) < 0f) out_ = out_ * -1f;
            for (int inside = 0; inside < 2; inside++)
            {
                int bag = Begin(A, A, false, 1.05f, _cut);
                for (int r = 0; r < A; r++)
                    for (int c = 0; c < A; c++)
                    {
                        float u = c / (A - 1f), v = r / (A - 1f), swell = Sin(u * 3.1416f) * Sin(0.4f + v * 2.5f) * (inside == 0 ? 9f : -2f);
                        Set(bag + r * A + c, top + down * (v * 66f - 6f) + ahead * ((u - 0.5f) * 62f) + out_ * swell, DemonAtlas.Flow, u, v);
                    }
            }
        }
    }
}
