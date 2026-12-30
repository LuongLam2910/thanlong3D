using System;

namespace DesktopDragon3D
{
    // =========================================================================
    // THE PIECES OF THE TREASURY AS 3D MODELS
    // X = forwards, Y = up, Z = towards the near side. One unit is one screen pixel on a 100% dragon.
    // =========================================================================
    internal static class GearModels
    {
        public const float CrownRadius = 24f;
        public const float SpineRadius = 18.5f;

        private static readonly GearMesh[] _hats = new GearMesh[5], _shoulders = new GearMesh[5], _plates = new GearMesh[5], _breasts = new GearMesh[5];
        private static readonly GearMesh[] _collars = new GearMesh[5], _rings = new GearMesh[3], _runes = new GearMesh[3];
        private static GearMesh _beads, _frost, _pearl, _storm, _sovereign;
        private static readonly object Gate = new object();

        public static bool Fine;    // twice as smooth, for the pictures in the shop; set before the first model is built
        private static int D(int n) { return Fine ? n * 2 : (GearMesh.Coarse ? (n * 3 + 3) / 4 : n); }

        private delegate GearMesh Maker();

        private static GearMesh Lazy(ref GearMesh slot, Maker make)
        {
            if (slot != null) return slot;
            lock (Gate)
            {
                if (slot != null) return slot;
                GearMesh full = make();
                if (!Fine)
                {
                    GearMesh.Coarse = true;
                    try { full.Small = make(); }
                    finally { GearMesh.Coarse = false; }
                }
                slot = full;
                return slot;
            }
        }

        public static GearMesh Hat(int code) { return Lazy(ref _hats[code], delegate { return MakeHat(code); }); }
        public static GearMesh Shoulder(int code) { return Lazy(ref _shoulders[code], delegate { return MakeShoulder(code); }); }
        public static GearMesh SpinePlate(int code) { return Lazy(ref _plates[code], delegate { return MakePlate(code); }); }
        public static GearMesh Breast(int code) { return Lazy(ref _breasts[code], delegate { return MakeBreast(code); }); }
        public static GearMesh Collar(int code) { return Lazy(ref _collars[code], delegate { return MakeCollar(code); }); }
        public static GearMesh HaloRing(int tier) { return Lazy(ref _rings[tier], delegate { return MakeHaloRing(tier); }); }
        public static GearMesh HaloRunes(int tier) { return Lazy(ref _runes[tier], delegate { return MakeHaloRunes(tier); }); }
        public static GearMesh Beads { get { return Lazy(ref _beads, MakeBeads); } }
        public static GearMesh FrostTalons { get { return Lazy(ref _frost, MakeFrost); } }
        public static GearMesh Pearl { get { return Lazy(ref _pearl, delegate { return Orb(new GearMesh().Ball(GearMat.DragonPearl, new V3(), 1f)); }); } }
        public static GearMesh StormOrb { get { return Lazy(ref _storm, MakeStorm); } }
        public static GearMesh SovereignOrb { get { return Lazy(ref _sovereign, MakeSovereign); } }

        // Builds everything ahead of time, so putting something on never makes the mascot stutter.
        public static void Warm()
        {
            for (int c = 1; c <= 4; c++) { Hat(c); Shoulder(c); SpinePlate(c); Breast(c); Collar(c); }
            for (int t = 1; t <= 2; t++) { HaloRing(t); HaloRunes(t); }
            GearMesh[] rest = new GearMesh[] { Beads, FrostTalons, Pearl, StormOrb, SovereignOrb, Anklet(1), Anklet(2), Anklet(3), Anklet(4) };
            GC.KeepAlive(rest);
            for (int m = 0; m < (int)GearMat.Count; m++) GearMaterial.Get((GearMat)m);
        }

        public static GearMat ArmorPlate(int code) { return code == 1 ? GearMat.Steel : (code == 2 ? GearMat.Gold : (code == 3 ? GearMat.SkySteel : GearMat.RedLacquer)); }
        private static GearMat ArmorTrim(int code) { return code == 1 ? GearMat.GoldThread : (code == 2 ? GearMat.SunGold : (code == 3 ? GearMat.Steel : GearMat.GoldThread)); }
        private static GearMat ArmorGem(int code) { return code == 1 ? GearMat.Sapphire : (code == 2 ? GearMat.Ruby : (code == 3 ? GearMat.Amethyst : GearMat.Topaz)); }
        public static GearMat RobeSilk(int code) { return code == 1 ? GearMat.SilkRed : (code == 2 ? GearMat.SilkGold : (code == 3 ? GearMat.SilkJade : GearMat.SilkAstral)); }

        private static float Sin(float a) { return (float)Math.Sin(a); }
        private static float Cos(float a) { return (float)Math.Cos(a); }

        private static float Bump(float x, float width)
        {
            x /= width;
            return x * x >= 1f ? 0f : (1f - x * x) * (1f - x * x);
        }

        // ------------------------------------------------------------ crowns

        // A ring around the head whose upper edge rises and falls: height(angle), angle 0 = brow, -pi..pi.
        private static void Band(GearMesh m, GearMat metal, GearMat trim, float r0, float r1, Func<float, float> height, float rope)
        {
            m.Sheet(metal, D(40), 4, 9f, 0.6f, delegate(float s, float t)
            {
                float a = (s * 2f - 1f) * 3.14159f, r = r0 + (r1 - r0) * t + 1.3f * Sin(t * 3.14159f);
                return new V3(r * Cos(a), height(a) * t, r * Sin(a));
            });
            m.Sheet(metal, D(28), 1, 9f, 0.6f, delegate(float s, float t)       // inside
            {
                float a = (s * 2f - 1f) * 3.14159f, r = r0 + (r1 - r0) * t - 1.4f;
                return new V3(r * Cos(a), height(a) * t, r * Sin(a));
            });
            m.Wire(trim, D(40), 5, delegate(float s) { float a = (s * 2f - 1f) * 3.14159f; return new V3(r0 * Cos(a), 0f, r0 * Sin(a)); }, delegate(float s) { return rope * (1f + 0.22f * Sin(s * 190f)); });
            m.Wire(trim, D(40), 5, delegate(float s) { float a = (s * 2f - 1f) * 3.14159f; return new V3(r1 * Cos(a), height(a), r1 * Sin(a)); }, delegate(float s) { return rope; });
        }

        private static V3 Around(float a, float r, float y) { return new V3(r * Cos(a), y, r * Sin(a)); }

        private static GearMesh MakeHat(int code)
        {
            GearMesh m = new GearMesh();
            V3 up = new V3(0f, 1f, 0f);
            const float R = CrownRadius;
            if (code == 1)
            {
                // Golden circlet: a slim band, two tendrils meeting over the brow, a ruby between them.
                Band(m, GearMat.Gold, GearMat.SunGold, R, R + 0.8f, delegate(float a) { return 6f + 4f * Bump(a, 0.9f); }, 1.3f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float sd = side;
                    m.Wire(GearMat.SunGold, 30, 7, delegate(float s)
                    {
                        float a = sd * (0.95f * (1f - s) + 0.05f), lift = 8f + 17f * Sin(s * 2.2f) * s + 2f;
                        float curl = Math.Max(0f, s - 0.62f) / 0.38f;
                        return new V3((R + 2.2f) * Cos(a) + 3f * Sin(curl * 5f) * curl, lift - 6.5f * (1f - Cos(curl * 4.4f)) * 0.5f, (R + 2.2f) * Sin(a) + sd * 5f * Sin(curl * 4.0f));
                    }, delegate(float s) { return 1.9f - 0.9f * s; });
                    for (int k = 1; k <= 3; k++)
                    {
                        float a = sd * (0.55f + k * 0.62f);
                        m.Gem(k == 2 ? GearMat.Ruby : GearMat.Topaz, GearMat.SunGold, Around(a, R + 1.8f, 3.6f), Around(a, 1f, 0f), up, 2.3f, 2.3f);
                    }
                }
                m.Gem(GearMat.Ruby, GearMat.SunGold, new V3(R + 3f, 8.5f, 0f), new V3(1f, 0.15f, 0f), up, 4.6f, 6f);
                m.Blade(GearMat.SunGold, new V3(R + 1f, 14f, 0f), new V3(0.1f, 1f, 0f), new V3(-0.4f, 1f, 0f), new V3(0f, 0f, 1f), 15f, 3f, 1.4f);
            }
            else if (code == 2)
            {
                // Winged war helm: a pointed brow plate and a fan of steel feathers on each side.
                Band(m, GearMat.SkySteel, GearMat.GoldThread, R + 1f, R - 1f, delegate(float a) { return 9f + 13f * Bump(a, 0.75f); }, 1.4f);
                m.Sheet(GearMat.SkySteel, D(20), 5, 5f, 1f, delegate(float s, float t)       // skull cap
                {
                    float a = s * 6.28318f, e = t * 1.45f;
                    return new V3((R - 1f) * Cos(a) * Cos(e), 8f + 13f * Sin(e), (R - 1f) * Sin(a) * Cos(e));
                });
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int k = 0; k < 6; k++)
                    {
                        float a = 1.05f + k * 0.27f;
                        m.Blade(k % 2 == 0 ? GearMat.GoldThread : GearMat.SkySteel, new V3(4f - k * 3.2f, 7f - k * 0.7f, side * (R + 1f)), new V3(Cos(a), Sin(a), side * 0.42f),
                            new V3(-0.95f, 0.75f - k * 0.10f, side * 0.10f), new V3(1f, 0.2f, 0f), 41f - k * 4.4f, 4.6f, 1.5f);
                    }
                    m.Gem(GearMat.Sapphire, GearMat.GoldThread, new V3(-3f, 7f, side * (R + 3f)), new V3(0.15f, 0.1f, side), up, 4.6f, 4.6f);
                }
                m.Blade(GearMat.GoldThread, new V3(R - 3f, 17f, 0f), new V3(0.35f, 1f, 0f), new V3(-0.9f, 0.9f, 0f), new V3(0f, 0f, 1f), 34f, 3.6f, 2.4f);
                m.Gem(GearMat.Sapphire, GearMat.GoldThread, new V3(R + 1.5f, 11f, 0f), new V3(1f, 0.1f, 0f), up, 4.4f, 6.4f);
            }
            else if (code == 3)
            {
                // Imperial mian guan: lacquer cap, long board that dips to the front. The bead curtains hang separately.
                Band(m, GearMat.Gold, GearMat.SunGold, R - 1f, R - 2f, delegate(float a) { return 7f + 3f * Bump(a, 0.6f); }, 1.4f);
                Band(m, GearMat.RedLacquer, GearMat.GoldThread, R - 5f, R - 6f, delegate(float a) { return 20f; }, 1.1f);
                float[] y = new float[] { 20.5f, 23.2f };
                for (int k = 0; k < 2; k++)
                {
                    float h = y[k];
                    m.Sheet(GearMat.RedLacquer, 12, 8, 3f, 2f, delegate(float s, float t) { return Board(s, t, h); });
                }
                m.Wire(GearMat.SunGold, D(40), 5, BoardEdge, delegate(float s) { return 1.9f; });
                m.Wire(GearMat.GoldThread, 3, 6, delegate(float s) { return new V3(1f, 9f, (s * 2f - 1f) * (R + 7f)); }, delegate(float s) { return 1.2f; });
                m.Gem(GearMat.Emerald, GearMat.SunGold, new V3(R - 0.2f, 6f, 0f), new V3(1f, 0f, 0f), up, 4.6f, 5.4f);
                m.Gem(GearMat.Emerald, GearMat.SunGold, new V3(0f, 24.4f, 0f), up, new V3(1f, 0f, 0f), 6f, 4.4f);
            }
            else
            {
                // Sun god's crown: flames of gold and amethyst rise from a broad band; a sun disc on the brow.
                Band(m, GearMat.SunGold, GearMat.GoldThread, R, R + 1.5f, delegate(float a) { return 8f + 7f * Bump(a, 0.7f); }, 1.5f);
                for (int k = -5; k <= 5; k++)
                {
                    float a = k * 0.50f, tall = 34f - 3.6f * Math.Abs(k);
                    bool stone = (k & 1) != 0;
                    V3 root = Around(a, R + 0.8f, 7f);
                    if (stone) m.Crystal(GearMat.Amethyst, root, new V3(0.26f * Cos(a), 1f, 0.26f * Sin(a)), tall * 0.78f, 2.7f);
                    else m.Blade(GearMat.SunGold, root, new V3(0.42f * Cos(a), 1f, 0.42f * Sin(a)), new V3(-0.15f * Cos(a), 1f, -0.15f * Sin(a)), new V3(-Sin(a), 0f, Cos(a)), tall, 4.6f, 1.9f);
                }
                V3 brow = new V3(R + 3.4f, 9f, 0f);
                for (int k = 0; k < 10; k++)
                {
                    float a = k * 0.62832f;
                    m.Blade(GearMat.GoldThread, brow + new V3(-0.6f, Sin(a) * 4f, Cos(a) * 4f), new V3(0f, Sin(a), Cos(a)), new V3(0.2f, Sin(a), Cos(a)), new V3(0f, -Cos(a), Sin(a)), 6.8f, 1.7f, 0.8f);
                }
                m.Gem(GearMat.Amethyst, GearMat.SunGold, brow, new V3(1f, 0f, 0f), up, 5f, 5f);
                for (int side = -1; side <= 1; side += 2)
                    m.Gem(GearMat.Ruby, GearMat.GoldThread, Around(side * 1.05f, R + 2.4f, 5f), Around(side * 1.05f, 1f, 0f), up, 2.8f, 3f);
            }
            return m;
        }

        public const float BoardHalf = 35f, BoardWide = 17f;

        private static V3 Board(float s, float t, float y)
        {
            float x = (s * 2f - 1f) * BoardHalf, z = (t * 2f - 1f) * BoardWide;
            return new V3(x, y - 0.0022f * x * x + (x > 0f ? -0.05f : 0.05f) * Math.Abs(x), z);
        }

        private static V3 BoardEdge(float s)
        {
            s = (s - (float)Math.Floor(s)) * 4f;
            V3 p = s < 1f ? Board(s, 0f, 21.9f) : (s < 2f ? Board(1f, s - 1f, 21.9f) : (s < 3f ? Board(3f - s, 1f, 21.9f) : Board(0f, 4f - s, 21.9f)));
            return p;
        }

        // Where a string of beads hangs from the board. end: +1 front, -1 back; k: 0..6
        public static V3 BeadHook(int end, int k)
        {
            V3 p = Board(end > 0 ? 1f : 0f, (k + 0.5f) / 7f, 20.5f);
            return p;
        }

        private static GearMesh MakeBeads()
        {
            GearMesh m = new GearMesh();
            GearMat[] kind = new GearMat[] { GearMat.Pearl, GearMat.Emerald, GearMat.Pearl, GearMat.Ruby, GearMat.Pearl, GearMat.Emerald, GearMat.Topaz };
            for (int i = 0; i < kind.Length; i++)
            {
                float y = -2.2f - i * 3.4f;
                m.Rivet(kind[i], new V3(0f, y, 0f), 1.6f);
            }
            return m;
        }

        // ------------------------------------------------------------ armour

        // A winged pauldron over the near shoulder: a crest plate with a swept rim, and pointed lames that hang below it.
        private static GearMesh MakeShoulder(int code)
        {
            GearMesh m = new GearMesh();
            GearMat plate = ArmorPlate(code), trim = ArmorTrim(code), gem = ArmorGem(code);
            for (int k = 2; k >= 0; k--)
            {
                // Every lame is narrower than the one above, ends in a point and stands off a little less.
                float wide = 21f - k * 4.4f, top = 11f - k * 11.5f, deep = k == 0 ? 19f : 16f, z = 9f - k * 2.6f;
                Func<float, float, V3> lame = delegate(float s, float t)
                {
                    float q = s * 2f - 1f, aq = Math.Abs(q);
                    float upper = top + (k == 0 ? 6.5f * (1f - q * q) + 5f * aq * aq * aq : 2f * (1f - q * q));      // the first plate rises to its corners
                    float lower = top - deep * (0.45f + 0.55f * (1f - aq)) + 2.6f * Sin(aq * 3.14159f);
                    float round = (float)Math.Sqrt(Math.Max(0f, 1f - q * q * 0.86f));
                    float flare = (1f - t) * (1f - t) * -3f + t * 2.2f;      // the lower edge lifts away, so the plates read as separate
                    return new V3(wide * q * (1f - 0.10f * t), upper + (lower - upper) * t, z * 0.35f + 11.5f * round + flare);
                };
                m.Sheet(plate, D(12), D(4), 2.4f, 1.2f, delegate(float s, float t) { return lame(s, t); });
                m.Wire(trim, D(16), 5, delegate(float s) { return lame(s, 1f); }, delegate(float s) { return 0.95f + 0.35f * Bump(s - 0.5f, 0.5f); });
                m.Wire(trim, D(k == 0 ? 14 : 8), 5, delegate(float s) { return lame(s, 0f); }, delegate(float s) { return k == 0 ? 1.3f : 0.8f; });
                m.Wire(trim, D(5), 5, delegate(float s) { return lame(0f, s); }, delegate(float s) { return 1.0f; });
                m.Wire(trim, D(5), 5, delegate(float s) { return lame(1f, s); }, delegate(float s) { return 1.0f; });
                m.Rivet(trim, lame(0.16f, 0.45f) + new V3(0f, 0f, 0.5f), 1.2f);
                m.Rivet(trim, lame(0.84f, 0.45f) + new V3(0f, 0f, 0.5f), 1.2f);
            }
            m.Gem(gem, trim, new V3(0f, 10.5f, 17.6f), new V3(0f, 0.25f, 1f), new V3(0f, 1f, 0f), 4.8f, 5.6f);
            for (int side = -1; side <= 1; side += 2)
                m.Blade(trim, new V3(side * 5f, 10f, 17f), new V3(side, 0.35f, 0.1f), new V3(side * 0.3f, 1f, 0f), new V3(0f, 1f, 0f), 13f, 2.4f, 1.1f);

            // Spikes sweep back from the upper rim.
            int horns = code == 1 ? 2 : 3;
            for (int k = 0; k < horns; k++)
            {
                float a = 1.75f + k * 0.40f;
                V3 root = new V3(-3f - k * 6.5f, 16.5f + k * 0.4f, 8f), dir = new V3(Cos(a), Sin(a), 0.15f);
                if (code == 3) m.Crystal(k == 1 ? GearMat.BlueCrystal : GearMat.Amethyst, root, dir, 23f - k * 3f, 3.2f);
                else m.Blade(code == 4 ? GearMat.GoldThread : trim, root, dir, new V3(-1f, 0.45f, 0f), new V3(0f, 0f, 1f), 21f - k * 3f + (code == 4 ? 5f : 0f), 4.2f, 2.1f);
            }
            return m;
        }

        // One hoop of plate wrapped over the back: from the far side over the ridge and down the near flank.
        private static GearMesh MakePlate(int code)
        {
            GearMesh m = new GearMesh();
            GearMat plate = ArmorPlate(code), trim = ArmorTrim(code), gem = ArmorGem(code);
            const float a0 = -0.9f, a1 = 1.72f;
            Func<float, float, V3> hoop = delegate(float s, float t)
            {
                float a = a0 + (a1 - a0) * s, end = Math.Max(0f, (s - 0.62f) / 0.38f);
                float half = 11.5f * (float)Math.Sqrt(Math.Max(0f, 1f - end * end * end));
                float x = (t * 2f - 1f) * half - 1.5f, r = SpineRadius + 2.8f * (1f - t) + 0.9f * Sin(t * 3.14159f);
                return new V3(x, r * Cos(a), r * 0.92f * Sin(a));
            };
            m.Sheet(plate, D(10), D(3), 3f, 1.2f, delegate(float s, float t) { return hoop(s, t); });
            m.Wire(trim, D(10), 4, delegate(float s) { return hoop(s, 0f); }, delegate(float s) { return 1.25f; });
            m.Wire(trim, D(10), 4, delegate(float s) { return hoop(s, 1f); }, delegate(float s) { return 0.95f; });
            m.Gem(gem, trim, hoop(0.66f, 0.45f), new V3(0f, Cos(0.85f), Sin(0.85f)), new V3(1f, 0f, 0f), 3f, 3.8f);
            V3 top = new V3(-1f, SpineRadius + 1.5f, 0f);
            if (code == 3) m.Crystal(GearMat.BlueCrystal, top, new V3(-0.55f, 1f, 0f), 17f, 3f);
            else if (code >= 2) m.Blade(trim, top, new V3(-0.35f, 1f, 0f), new V3(-1f, 0.5f, 0f), new V3(1f, 0f, 0f), code == 4 ? 19f : 14f, 4.2f, 1.9f);
            return m;
        }

        // Breast plates for a bird: crescent lames across the front of an egg-shaped body (half length 40) that sweep up
        // and run out to a point on its near side.
        private static GearMesh MakeBreast(int code)
        {
            GearMesh m = new GearMesh();
            GearMat plate = ArmorPlate(code), trim = ArmorTrim(code), gem = ArmorGem(code);
            const int lames = 4;
            for (int k = lames - 1; k >= 0; k--)
            {
                float mid = 0.52f - k * 0.38f, reach = 1.95f - k * 0.17f, grow = 1.015f + (lames - 1 - k) * 0.028f;
                Func<float, float, V3> lame = delegate(float s, float t)
                {
                    float a = -0.75f + (0.75f + reach) * s, half = 0.33f * (float)Math.Sqrt(Math.Max(0f, 1f - s * s * s));
                    float dip = 0.13f * Bump(a - 0.62f, 0.42f) * t;       // a point in the middle of the lower edge
                    float e = mid + 0.30f * s * s + half * (1f - 2f * t) - dip, g = grow + 0.030f * t;
                    return new V3(40f * g * Cos(e) * Cos(a), 28f * g * Sin(e), 26f * g * Cos(e) * Sin(a));
                };
                m.Sheet(plate, D(16), D(4), 4f, 1.1f, delegate(float s, float t) { return lame(s, t); });
                m.Wire(trim, D(20), 5, delegate(float s) { return lame(s, 1f); }, delegate(float s) { return 1.15f - 0.5f * s; });
                m.Wire(trim, D(20), 5, delegate(float s) { return lame(s, 0f); }, delegate(float s) { return (k == 0 ? 1.15f : 0.8f) * (1f - 0.5f * s); });
                for (int e = 0; e < 3; e++) m.Rivet(trim, lame(0.62f + e * 0.11f, 0.5f), 1.1f);
                if (code >= 2 && k > 0) m.Gem(gem, trim, lame(0.505f, 0.80f), lame(0.505f, 0.8f), new V3(0f, 1f, 0f), 2.3f, 2.7f);
            }
            V3 heart = new V3(40f * 1.10f * Cos(0.60f), 12f, 26f * 1.12f * Sin(0.60f));
            m.Gem(gem, trim, heart, new V3(Cos(0.60f), 0.3f, 1.3f * Sin(0.60f)), new V3(0f, 1f, 0f), 5.6f, 6.8f);
            for (int side = -1; side <= 1; side += 2)
                m.Blade(trim, heart + new V3(-2f * side, 4f, 2f * side), new V3(-0.5f * side, 0.8f, 0.6f * side), new V3(-1f * side, 0.8f, 0.5f * side), new V3(1f, 0f, -0.6f), 15f, 2.6f, 1.2f);
            return m;
        }

        // A cloud collar: scalloped silk with a jewelled ring, worn around the neck (Y = along the neck towards the head).
        private static GearMesh MakeCollar(int code)
        {
            GearMesh m = new GearMesh();
            GearMat silk = RobeSilk(code);
            GearMat gem = code == 1 ? GearMat.Topaz : (code == 2 ? GearMat.Ruby : (code == 3 ? GearMat.Pearl : GearMat.Amethyst));
            for (int k = 1; k >= 0; k--)
            {
                float reach = k == 0 ? 11f : 17f, droop = k == 0 ? 7f : 15f, shift = k * 0.39f;
                Func<float, float, V3> cape = delegate(float s, float t)
                {
                    float a = s * 6.28318f, lobe = (float)Math.Pow(Math.Abs(Cos((a + shift) * 4f)), 0.6);
                    float r = 17f + t * reach * (0.72f + 0.28f * lobe);
                    return new V3(r * Cos(a), -droop * t * t * (0.8f + 0.2f * lobe) - k * 1.2f, r * Sin(a));
                };
                m.Sheet(silk, D(48), 4, 6f, 1f, delegate(float s, float t) { return cape(s, t); });
                m.Wire(GearMat.GoldThread, D(48), 4, delegate(float s) { return cape(s, 1f); }, delegate(float s) { return 0.95f; });
            }
            m.Wire(GearMat.Gold, D(28), 6, delegate(float s) { float a = s * 6.28318f; return new V3(17.5f * Cos(a), 1f, 17.5f * Sin(a)); }, delegate(float s) { return 2.3f; });
            for (int k = 0; k < 8; k++)
            {
                float a = k * 0.7854f;
                m.Gem(gem, GearMat.GoldThread, Around(a, 20f, 1f), Around(a, 1f, 0f), new V3(0f, 1f, 0f), k == 0 ? 4f : 2.4f, k == 0 ? 4.4f : 2.4f);
            }
            return m;
        }

        // ------------------------------------------------------------ halo, orbs

        // Stands behind the head; its front is +X.
        private static GearMesh MakeHaloRing(int tier)
        {
            GearMesh m = new GearMesh();
            float r = tier == 2 ? 62f : 52f;
            GearMat metal = tier == 2 ? GearMat.SunGold : GearMat.Gold;
            m.Wire(metal, D(60), 6, delegate(float s) { float a = s * 6.28318f; return new V3(0f, r * Cos(a), r * Sin(a)); }, delegate(float s) { return 1.9f; });
            int rays = tier == 2 ? 24 : 16;
            for (int k = 0; k < rays; k++)
            {
                float a = k * 6.28318f / rays, tall = tier == 2 ? (k % 2 == 0 ? 19f : 10f) : (k % 4 == 0 ? 12f : 5f);
                V3 d = new V3(0f, Cos(a), Sin(a));
                if (tier == 2 && k % 6 == 0) m.Crystal(GearMat.Topaz, d * (r + 2f), d, tall + 4f, 3f);
                else m.Blade(metal, d * (r + 1f), d, new V3(0f, Cos(a + 0.7f), Sin(a + 0.7f)), new V3(0f, -Sin(a), Cos(a)), tall, tier == 2 ? 3.6f : 2.6f, 1.2f);
            }
            return m;
        }

        private static GearMesh MakeHaloRunes(int tier)
        {
            GearMesh m = new GearMesh();
            float r = tier == 2 ? 50f : 43f;
            const int parts = 12;
            for (int k = 0; k < parts; k++)
            {
                float a0 = k * 6.28318f / parts;
                m.Wire(GearMat.GoldThread, D(4), 4, delegate(float s) { float a = a0 + s * 0.34f; return new V3(0f, r * Cos(a), r * Sin(a)); }, delegate(float s) { return 1.1f; });
                float g = a0 + 0.43f;
                V3 d = new V3(0f, Cos(g), Sin(g));
                m.Gem(tier == 2 ? GearMat.Ruby : GearMat.Topaz, GearMat.GoldThread, d * r, new V3(1f, 0f, 0f), d, 1.7f, 2.9f);
            }
            return m;
        }

        private static GearMesh MakeFrost()
        {
            GearMesh m = new GearMesh();
            for (int k = 0; k < 7; k++)
            {
                float a = -2.5f + k * 0.62f, tall = 15f + 9f * PortalSurface.Hash(k, 2, 8);
                m.Crystal(k % 3 == 1 ? GearMat.BlueCrystal : GearMat.Ice, new V3(5f * Cos(a), 5f * Sin(a), 0f), new V3(Cos(a), Sin(a), 0.7f * Sin(k * 2.1f)), tall, 2.4f + 1.2f * PortalSurface.Hash(k, 3, 8));
            }
            return m;
        }

        // Orbs have radius 1 and are drawn at the size they need.
        private static GearMesh Orb(GearMesh m)
        {
            m.SmallBelow = 13f;
            return m;
        }

        private static GearMesh MakeStorm()
        {
            GearMesh m = new GearMesh().Ball(GearMat.StormOrb, new V3(), 1f);
            for (int k = 0; k < 2; k++)
            {
                float tip = k == 0 ? 0.55f : -0.75f;
                m.Wire(GearMat.Steel, D(28), 5, delegate(float s) { float a = s * 6.28318f; return new V3(1.32f * Cos(a), 1.32f * Sin(a) * Sin(tip), 1.32f * Sin(a) * Cos(tip)); }, delegate(float s) { return 0.075f; });
            }
            return Orb(m);
        }

        private static GearMesh MakeSovereign()
        {
            GearMesh m = new GearMesh().Ball(GearMat.DragonPearl, new V3(), 1f);
            m.Wire(GearMat.SunGold, D(28), 5, delegate(float s) { float a = s * 6.28318f; return new V3(1.24f * Cos(a), 0.30f * Sin(a), 1.24f * Sin(a)); }, delegate(float s) { return 0.10f; });
            for (int k = 0; k < 5; k++)
            {
                float a = 0.6f + k * 0.48f;
                m.Blade(k % 2 == 0 ? GearMat.SunGold : GearMat.Ruby, new V3(Cos(a) * 0.95f, Sin(a) * 0.95f, 0f), new V3(Cos(a), Sin(a), 0f), new V3(-0.6f, 1f, 0f), new V3(-Sin(a), Cos(a), 0f), 1.1f - 0.12f * Math.Abs(k - 2), 0.22f, 0.12f);
            }
            return Orb(m);
        }

        // A jewelled ring for the leg of a bird. Y = along the leg.
        public static GearMesh Anklet(int code)
        {
            return Lazy(ref _anklets[code], delegate
            {
                GearMesh m = new GearMesh();
                Band(m, ArmorPlate(code), ArmorTrim(code), 9f, 10.5f, delegate(float a) { return 9f + 5f * Bump(a, 1f); }, 1.2f);
                m.Gem(ArmorGem(code), ArmorTrim(code), new V3(10.6f, 6f, 0f), new V3(1f, 0f, 0f), new V3(0f, 1f, 0f), 3.2f, 3.8f);
                return m;
            });
        }

        private static readonly GearMesh[] _anklets = new GearMesh[5];
    }
}
