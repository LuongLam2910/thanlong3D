using System;

namespace DesktopDragon3D
{
    // =========================================================================
    // CROWNS AND STAFFS OF METAL FOR NGỘ KHÔNG, in the pixels of WukongRig: x ahead, y up, z to his right.
    // =========================================================================
    internal static class WukongGear
    {
        public const int Staffs = 10, Crowns = 5;
        private const float Head = 30.5f;           // radius of a ring around it

        private static readonly GearMesh[] _staffs = new GearMesh[Staffs];
        private static GearMesh _circlet, _phoenix;
        private static readonly object _gate = new object();

        private static float Sin(float a) { return (float)Math.Sin(a); }
        private static float Cos(float a) { return (float)Math.Cos(a); }

        private static GearMesh Once(ref GearMesh slot, Func<GearMesh> make)
        {
            GearMesh m = slot;
            if (m != null) return m;
            lock (_gate)
            {
                if (slot != null) return slot;
                m = make();
                m.SmallBelow = 0.42f;
                GearMesh.Coarse = true;
                try { m.Small = make(); }
                finally { GearMesh.Coarse = false; }
                return slot = m;
            }
        }

        public static GearMesh Circlet { get { return Once(ref _circlet, MakeCirclet); } }
        public static GearMesh PhoenixCrown { get { return Once(ref _phoenix, MakePhoenixCrown); } }
        public static GearMesh Staff(int code) { return Once(ref _staffs[code], delegate { return MakeStaff(code); }); }

        // Kim Cô: the ring that tightens. Its two ends curl up like clouds over the brow.
        private static GearMesh MakeCirclet()
        {
            GearMesh m = new GearMesh();
            V3 up = new V3(0f, 1f, 0f);
            m.Wire(GearMat.Gold, GearMesh.Coarse ? 26 : 44, 7, delegate(float s) { float a = (s * 2f - 1f) * 3.1416f; return new V3((Head + 1f) * Cos(a) + 1f, 2.5f * Cos(a), (Head - 1.5f) * Sin(a)); }, delegate(float s) { return 2.7f; });
            for (int side = -1; side <= 1; side += 2)
            {
                float sd = side;
                m.Wire(GearMat.SunGold, GearMesh.Coarse ? 14 : 24, 6, delegate(float s)
                {
                    float a = s * 5.6f, r = 5.6f * (1f - 0.62f * s);
                    return new V3(Head + 3.6f - 0.5f * s, 9.5f - r * Cos(a) + 0.8f, sd * (2.2f + r * Sin(a) + 3.2f * s));
                }, delegate(float s) { return 2.0f - 0.7f * s; });
            }
            m.Gem(GearMat.Ruby, GearMat.SunGold, new V3(Head + 3.6f, 3.2f, 0f), new V3(1f, 0.1f, 0f), up, 3.0f, 3.4f);
            return m;
        }

        // Phượng Sí Tử Kim Quan: a high band with a phoenix whose wings go back along the temples. The feathers hang on it.
        private static GearMesh MakePhoenixCrown()
        {
            GearMesh m = new GearMesh();
            V3 up = new V3(0f, 1f, 0f);
            int n = GearMesh.Coarse ? 24 : 40;
            m.Sheet(GearMat.Gold, n, 4, 7f, 0.7f, delegate(float s, float t)
            {
                float a = (s * 2f - 1f) * 3.1416f, front = Math.Max(0f, Cos(a)), high = 9f + 15f * front * front * front, r = Head - 1f - 6f * t * t + 1.6f * Sin(t * 3.1416f);
                return new V3(r * Cos(a), high * t - 10f, r * Sin(a) * 0.95f);
            });
            m.Wire(GearMat.SunGold, n, 5, delegate(float s) { float a = (s * 2f - 1f) * 3.1416f; return new V3((Head - 0.6f) * Cos(a), -10f, (Head - 0.6f) * Sin(a) * 0.95f); }, delegate(float s) { return 1.9f; });
            m.Wire(GearMat.SunGold, n, 5, delegate(float s) { float a = (s * 2f - 1f) * 3.1416f, front = Math.Max(0f, Cos(a)); return new V3((Head - 7f) * Cos(a), -1f + 15f * front * front * front, (Head - 7f) * Sin(a) * 0.95f); }, delegate(float s) { return 1.6f; });
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 5; k++)
                    m.Blade((k & 1) == 0 ? GearMat.SunGold : GearMat.Gold, new V3(17f - 7f * k, -3f + 1.0f * k, side * (Head * (0.72f + 0.07f * k))), new V3(-0.35f - 0.10f * k, 1f - 0.14f * k, side * 0.34f), new V3(-1f, 0.75f - 0.16f * k, side * 0.12f), new V3(0.9f, 0.3f, 0f), 27f - 2.0f * k, 4.2f, 1.6f);
                // The two sockets of the feathers.
                m.Wire(GearMat.Gold, 6, 7, delegate(float s) { return new V3(-3f - 3f * s, 8f + 13f * s, side * 9f); }, delegate(float s) { return 3.4f - 0.8f * s; });
                m.Ball(GearMat.Ruby, new V3(-6f, 22f, side * 9f), 3.6f);
            }
            m.Blade(GearMat.SunGold, new V3(Head - 8f, 11f, 0f), new V3(0.25f, 1f, 0f), new V3(-0.5f, 1f, 0f), new V3(0f, 0f, 1f), 24f, 4.4f, 2.2f);
            m.Gem(GearMat.Ruby, GearMat.SunGold, new V3(Head - 1.5f, 1f, 0f), new V3(1f, 0.2f, 0f), up, 5.2f, 6.4f);
            return m;
        }

        // 1 fire, 2 ice, 3 jade dragon, 4 thunder, 5 stars, 6 to 9 the lightnings of the shop: blue, gold, red, violet. 0 is all gold: his own is painted on the skin, but in the sky it is this one.
        private static GearMesh MakeStaff(int code)
        {
            GearMesh m = new GearMesh();
            const float Half = WukongBody.StaffHalf;
            GearMat shaft = code == 0 ? GearMat.Gold : code == 1 ? GearMat.RedLacquer : code == 2 ? GearMat.Ice : code == 3 ? GearMat.Jade : code == 4 ? GearMat.SkySteel : GearMat.Amethyst;
            GearMat ends = code == 0 ? GearMat.SunGold : code == 1 ? GearMat.Lava : code == 2 ? GearMat.BlueCrystal : code == 3 ? GearMat.Gold : code == 4 ? GearMat.Steel : GearMat.SunGold;
            if (code == 6) { shaft = GearMat.BlueCrystal; ends = GearMat.SkySteel; }
            else if (code == 7) { shaft = GearMat.Gold; ends = GearMat.SunGold; }
            else if (code == 8) { shaft = GearMat.RedLacquer; ends = GearMat.Steel; }
            GearMat trim = code == 0 ? GearMat.RedLacquer : code == 2 ? GearMat.Steel : code == 4 ? GearMat.GoldThread : GearMat.SunGold;
            GearMat stone = code == 0 ? GearMat.Ruby : code == 1 ? GearMat.Topaz : code == 2 ? GearMat.Sapphire : code == 3 ? GearMat.Emerald : code == 7 ? GearMat.Topaz : code == 8 ? GearMat.Ruby : code == 4 || code > 5 ? GearMat.StormOrb : GearMat.Star;
            bool coarse = GearMesh.Coarse;
            float body = code == 5 ? 5.4f : 5.0f;
            m.Wire(shaft, coarse ? 10 : 18, coarse ? 7 : 10, delegate(float s) { return new V3(0f, (s * 2f - 1f) * (Half - 40f), 0f); }, delegate(float s) { return body; });
            for (int side = -1; side <= 1; side += 2)
            {
                float sd = side;
                // The heavy end: swells, narrows, ends in a round cap.
                m.Wire(ends, coarse ? 10 : 20, coarse ? 8 : 12, delegate(float s) { return new V3(0f, sd * (Half - 46f + 46f * s), 0f); }, delegate(float s)
                {
                    float r = 7.2f + 1.7f * Sin(s * 9.4f);
                    return s > 0.93f ? r * (float)Math.Sqrt(Math.Max(0.02f, 1f - (s - 0.93f) * (s - 0.93f) / 0.0049f)) : r;
                });
                float[] rings = new float[] { 48f, 43f, 6f, 58f };
                foreach (float ring in rings)
                {
                    float y = sd * (Half - ring);
                    m.Wire(trim, coarse ? 8 : 14, 5, delegate(float s) { return new V3(8.0f * Cos(s * 6.2832f), y, 8.0f * Sin(s * 6.2832f)); }, delegate(float s) { return 1.7f; });
                }
                for (int k = 0; k < 4; k++)
                {
                    float a = k * 1.5708f;
                    V3 out_ = new V3(Cos(a), 0f, Sin(a));
                    m.Gem(stone, trim, out_ * 7.6f + new V3(0f, sd * (Half - 25f), 0f), out_, new V3(0f, 1f, 0f), 3.4f, 5.6f);
                }
                if (code == 1 || code == 4 || code > 5)
                    for (int k = 0; k < 4; k++)
                    {
                        // Flames, or the prongs of a thunderbolt, stand off around the end.
                        float a = 0.7854f + k * 1.5708f;
                        V3 out_ = new V3(Cos(a), 0f, Sin(a));
                        m.Blade(code == 1 ? GearMat.Flame : GearMat.Storm, out_ * 6f + new V3(0f, sd * (Half - 34f), 0f), out_ + new V3(0f, sd * 0.7f, 0f), new V3(-0.25f * out_.X, sd, -0.25f * out_.Z), new V3(-out_.Z, 0f, out_.X), code == 1 ? 34f : 40f, 4.2f, 1.6f);
                    }
                else if (code == 2)
                    for (int k = 0; k < 5; k++)
                    {
                        float a = k * 1.2566f + 0.3f;
                        m.Crystal(GearMat.Ice, new V3(4f * Cos(a), sd * (Half - 30f + 5f * k), 4f * Sin(a)), new V3(0.75f * Cos(a), sd, 0.75f * Sin(a)), 25f - 2.5f * k, 3.2f);
                    }
                else if (code == 3)
                    m.Wire(GearMat.Gold, coarse ? 26 : 60, 6, delegate(float s) { float a = s * 19f, r = 7.2f + 0.6f * Sin(s * 3.1416f); return new V3(r * Cos(a), sd * (Half - 50f - 74f * s), sd * r * Sin(a)); }, delegate(float s) { return 2.7f * (1f - 0.75f * s); });
                else if (code == 5)
                {
                    m.Ball(GearMat.Star, new V3(0f, sd * (Half + 7f), 0f), 8.5f);
                    for (int k = 0; k < 2; k++)
                    {
                        float tip = 0.5f + 1.2f * k;
                        m.Wire(GearMat.SunGold, coarse ? 14 : 26, 5, delegate(float s) { float a = s * 6.2832f; return new V3(14f * Cos(a), sd * (Half + 7f) + 14f * Sin(a) * Cos(tip), 14f * Sin(a) * Sin(tip)); }, delegate(float s) { return 1.2f; });
                    }
                }
            }
            return m;
        }
    }
}
