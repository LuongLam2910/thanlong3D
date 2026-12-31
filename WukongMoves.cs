using System;
using System.Collections.Generic;
using System.Globalization;

namespace DesktopDragon3D
{
    // =========================================================================
    // POSES: what every joint does, as plain numbers. Lengths in the pixels of WukongRig (x ahead, y up, z to his right, from
    // the ground beneath him), angles in degrees. Everything else, elbows, knees, shoulders, follows from them (WukongBody.cs).
    // =========================================================================
    internal static class WukongPose
    {
        public const int AIR = 0, FLIP = 1, TURN = 2,           // the whole figure: height, somersault, turn to the right
            PX = 3, PY = 4, PZ = 5, YAW = 6, PITCH = 7, ROLL = 8,       // hips
            BEND = 9, TWIST = 10, SIDE = 11,                    // from the hips to the shoulders
            HYAW = 12, HPITCH = 13, HROLL = 14,                 // head
            HX = 15, HY = 16, HZ = 17,                          // right hand
            ST = 18, SP = 19, SA = 20,                          // staff: away from upright, its plane turned to the right, that plane tipped over
            GR = 21, GL = 22, ONL = 23,                         // where the hands hold it, from its middle; 1 = the left one holds it too
            LX = 24, LY = 25, LZ = 26,                          // left hand when it is free
            RX = 27, RY = 28, RZ = 29, RP = 30, RT = 31,        // right foot: place, toes down, toes out
            FX = 32, FY = 33, FZ = 34, FP = 35, FT = 36,        // left foot
            KR = 37, KL = 38, ER = 39, EL = 40,                 // knees and elbows: how far they point outwards
            SLEN = 41, OPEN = 42,                               // length of the staff; how far he turns his front to the viewer
            Count = 43;

        private static readonly string[] Names = new string[]
        {
            "AIR", "FLIP", "TURN", "PX", "PY", "PZ", "YAW", "PITCH", "ROLL", "BEND", "TWIST", "SIDE", "HYAW", "HPITCH", "HROLL", "HX", "HY", "HZ", "ST", "SP", "SA", "GR", "GL", "ONL",
            "LX", "LY", "LZ", "RX", "RY", "RZ", "RP", "RT", "FX", "FY", "FZ", "FP", "FT", "KR", "KL", "ER", "EL", "SLEN", "OPEN"
        };

        public static bool Turns(int channel) { return channel == FLIP || channel == TURN || channel == ST || channel == SP || channel == SA; }

        private static readonly Dictionary<string, float[]> Known = new Dictionary<string, float[]>();

        static WukongPose()
        {
            Define("zero", null, "SLEN=1");
            // On the cloud: sideways like on a board, the staff behind him, the other hand ahead.
            Define("ride", "zero", "PY=-24 YAW=6 PITCH=4 BEND=4 TWIST=2 HYAW=-6 HPITCH=2 HX=-14 HY=222 HZ=66 ST=-52 SP=6 SA=8 GR=-42 GL=30 LX=66 LY=290 LZ=-34 RX=-42 RZ=24 RT=34 FX=40 FZ=-20 FT=8 KR=26 KL=14 ER=26 EL=22 OPEN=24");
            Define("fly", "ride", "PY=-52 PX=6 PITCH=16 BEND=16 TWIST=-6 HPITCH=-16 HX=-34 HY=236 HZ=62 ST=-76 SP=4 GR=-30 LX=70 LY=232 LZ=-42 RX=-62 FX=52 KR=30 KL=16 OPEN=20");
            // On his feet, ready to fight.
            Define("guard", "zero", "PY=-34 YAW=10 PITCH=6 BEND=8 TWIST=16 HYAW=-14 HPITCH=-4 HX=14 HY=246 HZ=40 ST=58 SP=-8 SA=-6 GR=-66 GL=8 ONL=1 LX=60 LY=280 LZ=-20 RX=-50 RZ=26 RT=38 FX=44 FZ=-22 FT=6 KR=24 KL=10 ER=34 EL=20 OPEN=18");
            Define("squat", "zero", "PY=-128 PX=-16 PITCH=8 BEND=22 HPITCH=-18 HX=52 HY=196 HZ=54 ST=4 SA=6 GR=-20 LX=30 LY=128 LZ=-60 RX=2 RZ=38 RT=36 FX=10 FZ=-38 FT=34 KR=48 KL=48 ER=30 EL=40 OPEN=22");
            Define("tuck", "zero", "PY=-14 PITCH=10 BEND=30 HPITCH=10 HX=36 HY=238 HZ=40 ST=90 SP=4 GR=0 GL=-50 ONL=1 LX=30 LY=226 LZ=-30 RX=16 RY=92 RZ=20 RP=30 FX=34 FY=104 FZ=-18 FP=30 KR=20 KL=20 ER=40 EL=40 OPEN=10");
        }

        private static void Define(string name, string from, string changes) { Known[name] = Read(from == null ? new float[Count] : Known[from], changes); }

        public static float[] Get(string name) { return Known[name]; }

        // "name ... CHANNEL=value ...": a known pose, or the given one, with changes.
        public static float[] Read(float[] from, string text)
        {
            float[] p = (float[])from.Clone();
            foreach (string word in text.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = word.IndexOf('=');
                if (eq < 0) { p = (float[])Known[word].Clone(); continue; }
                int c = Array.IndexOf(Names, word.Substring(0, eq));
                if (c < 0) throw new ArgumentException(word);
                bool more = word[eq + 1] == '+';        // "=+5": added to what it was
                float v = float.Parse(word.Substring(eq + (more ? 2 : 1)), CultureInfo.InvariantCulture);
                p[c] = more ? p[c] + v : v;
            }
            return p;
        }
    }

    // =========================================================================
    // A MOVE: poses at certain times and a smooth way through all of them.
    // =========================================================================
    internal sealed class WukongClip
    {
        public readonly string Name;
        public readonly bool Loops;
        public readonly float Seconds;
        public readonly float Hit = -1f;            // when the blow lands
        public readonly float Free;                 // from here on another blow may follow
        private readonly float[] _at;
        private readonly float[][] _pose, _way;     // and how fast everything changes there

        // keys: "seconds [pose] [CHANNEL=value ...]", one after the other, separated by ";". Each starts from the one before.
        // A "!" behind the seconds: it comes to rest there for a moment.
        public WukongClip(string name, bool loops, float hit, float free, string keys)
        {
            Name = name;
            Loops = loops;
            string[] all = keys.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            int n = all.Length;
            _at = new float[n];
            _pose = new float[n][];
            _way = new float[n][];
            bool[] rests = new bool[n];
            float[] last = WukongPose.Get("ride");
            for (int i = 0; i < n; i++)
            {
                string key = all[i].Trim();
                int gap = key.IndexOf(' ');
                string time = gap < 0 ? key : key.Substring(0, gap);
                rests[i] = time.EndsWith("!");
                _at[i] = float.Parse(time.TrimEnd('!'), CultureInfo.InvariantCulture);
                _pose[i] = last = WukongPose.Read(last, gap < 0 ? "" : key.Substring(gap));
            }
            Seconds = _at[n - 1];
            Hit = hit;
            Free = free < 0f ? Seconds : free;
            for (int i = 0; i < n; i++)
            {
                _way[i] = new float[WukongPose.Count];
                bool ends = i == 0 || i == n - 1;
                if (rests[i] || ends && !loops) continue;
                for (int c = 0; c < WukongPose.Count; c++)
                {
                    float v = _pose[i][c], t0, v0, t1, v1;
                    if (i > 0) { t0 = _at[i - 1]; v0 = _pose[i - 1][c]; } else { t0 = _at[n - 2] - Seconds; v0 = _pose[n - 2][c] - _pose[n - 1][c] + v; }
                    if (i < n - 1) { t1 = _at[i + 1]; v1 = _pose[i + 1][c]; } else { t1 = Seconds + _at[1]; v1 = _pose[1][c] - _pose[0][c] + v; }
                    float a = (v - v0) / (_at[i] - t0), b = (v1 - v) / (t1 - _at[i]);
                    // At a turning point it stands still, so that nothing swings further than it was drawn.
                    _way[i][c] = a * b <= 0f ? 0f : 2f * a * b / (a + b) * 0.5f + (a + b) * 0.25f;
                }
            }
        }

        public void Sample(float t, float[] to)
        {
            if (Loops) t -= Seconds * (float)Math.Floor(t / Seconds);
            else t = Math.Max(0f, Math.Min(Seconds, t));
            int i = 0;
            while (i < _at.Length - 2 && t > _at[i + 1]) i++;
            float h = _at[i + 1] - _at[i], s = (t - _at[i]) / h, s2 = s * s, s3 = s2 * s;
            float a = 2f * s3 - 3f * s2 + 1f, b = (s3 - 2f * s2 + s) * h, c = 3f * s2 - 2f * s3, d = (s3 - s2) * h;
            float[] p = _pose[i], q = _pose[i + 1], v = _way[i], w = _way[i + 1];
            for (int k = 0; k < WukongPose.Count; k++) to[k] = p[k] * a + v[k] * b + q[k] * c + w[k] * d;
        }
    }

    // =========================================================================
    // ALL MOVES OF NGỘ KHÔNG
    // =========================================================================
    internal static class WukongMoves
    {
        // Breathing and balancing on the cloud.
        public static readonly WukongClip Ride = new WukongClip("ride", true, -1f, -1f,
            "0 ride; 1.1 PY=-19 BEND=2 HY=228 ST=-55 LY=298 LX=62 HYAW=-2 TWIST=4 SIDE=2; 2.2 PY=-26 BEND=6 HY=220 ST=-50 LY=288 LX=68 HYAW=-12 TWIST=0 SIDE=-1; 3.3 PY=-20 BEND=3 HY=227 ST=-54 LY=296 LX=70 HYAW=-8 HPITCH=5 SIDE=-2; 4.4 ride");
        public static readonly WukongClip Fly = new WukongClip("fly", true, -1f, -1f,
            "0 fly; 0.45 PY=-46 BEND=13 HY=242 ST=-80 LY=240 LZ=-48; 0.9 PY=-54 BEND=17 HY=234 ST=-73 LX=74 LZ=-38; 1.4 fly");

        // Hoa côn: the staff whirls on his right, then crosses over and whirls on his left, like a lying eight.
        public static readonly WukongClip Whirl = new WukongClip("whirl", true, -1f, -1f,
            "0 ride HX=48 HY=276 HZ=44 ST=0 SP=16 SA=8 GR=0 TWIST=6 LX=24 LY=236 LZ=-62 ER=48;" +
            "0.12 HX=54 HY=268 HZ=50 ST=90 SP=20 SA=10; 0.24 HX=48 HY=262 HZ=48 ST=180 SP=18 SA=8 TWIST=12; 0.36 HX=46 HY=272 HZ=38 ST=270 SP=8 SA=0;" +
            "0.48 HX=56 HY=280 HZ=8 ST=360 SP=-10 SA=-10 TWIST=-4; 0.60 HX=58 HY=268 HZ=-14 ST=450 SP=-22 SA=-14 TWIST=-14; 0.72 HX=52 HY=262 HZ=-14 ST=540 SP=-18 SA=-10 TWIST=-14; 0.84 HX=50 HY=272 HZ=14 ST=630 SP=0 SA=0 TWIST=-4;" +
            "0.96 HX=48 HY=276 HZ=44 ST=720 SP=16 SA=8 TWIST=6");
        // Over the head, flat like a rotor.
        public static readonly WukongClip Rotor = new WukongClip("rotor", false, 0.75f, 1.25f,
            "0 ride; 0.18 HX=30 HY=330 HZ=42 ST=40 SP=90 SA=0 GR=0 PY=-34 TWIST=16 LX=30 LY=240 LZ=-60 HPITCH=-8; 0.34 HX=16 HY=432 HZ=22 ST=82 SP=180 PY=-6 BEND=-6 HPITCH=-20;" +
            "0.50 HX=20 HY=440 HZ=14 ST=80 SP=0 ST=82 SP=360 LX=40 LY=300 LZ=-60; 0.64 SP=540 TWIST=-6; 0.78 SP=720 PY=-10; 0.92 SP=880 HY=436; 1.08 HX=10 HY=380 HZ=50 ST=20 SP=980 PY=-30 BEND=6; 1.35 ride SP=1086; 1.5 ride SP=1086");

        // Shades his eyes with the left hand and looks far away.
        public static readonly WukongClip Lookout = new WukongClip("lookout", false, -1f, 2.3f,
            "0 ride; 0.35 LX=52 LY=402 LZ=-18 EL=66 PY=-12 BEND=8 HPITCH=6 HYAW=4 FX=46; 0.9 LX=48 LY=413 LZ=-14 PY=-8 PX=10 BEND=13 HYAW=16 HPITCH=2; 1.5 HYAW=-26 LZ=-28 LX=44 PY=-10 HROLL=-5; 2.0 HYAW=-8 HPITCH=8 HROLL=0 PY=-16; 2.45 ride; 2.6 ride");
        // The staff lies across his shoulders, both arms hang over it.
        public static readonly WukongClip Rest = new WukongClip("rest", false, -1f, 3.3f,
            "0 ride; 0.25 HX=20 HY=300 HZ=72 ST=-20 SP=60 SA=30; 0.6 HX=-14 HY=352 HZ=92 ST=90 SP=92 SA=0 GR=70 GL=-88 ONL=0.6 LX=0 LY=350 LZ=-80 PY=-12 BEND=0 HPITCH=2 ER=60 EL=60;" +
            "0.9 HX=-20 HY=350 HZ=96 ONL=1 PY=-14 SIDE=4 HYAW=10; 1.7 SIDE=-5 HYAW=-24 HROLL=6 PY=-9 HY=356; 2.5 SIDE=4 HYAW=6 HROLL=-4 PY=-15 HY=350; 3.0 HX=0 HY=330 HZ=86 ST=50 SP=70 ONL=0.2 GR=20 LX=40 LY=300 LZ=-50; 3.4 ride; 3.55 ride");
        // A monkey after all: scratches his head.
        public static readonly WukongClip Scratch = new WukongClip("scratch", false, -1f, 1.7f,
            "0 ride; 0.3 LX=20 LY=414 LZ=-34 EL=76 HROLL=10 HPITCH=8 PY=-16; 0.42 LY=424 LX=14; 0.54 LY=412 LX=22; 0.66 LY=424 LX=14 HROLL=13; 0.78 LY=412 LX=22; 0.90 LY=424 LX=14; 1.02 LY=413 LX=22 HROLL=8; 1.45 HROLL=0; 1.75 ride; 1.8 ride");
        // Throws the staff over the back of the hand: one round slow, the next quick, and catches it.
        public static readonly WukongClip Flourish = new WukongClip("flourish", false, -1f, 1.75f,
            "0 ride; 0.3 HX=36 HY=262 HZ=62 ST=30 GR=0 TWIST=14 PY=-34 LX=40 LY=270 LZ=-60; 0.48 HX=58 HY=286 HZ=56 ST=180 SP=14; 0.64 HX=52 HY=300 HZ=50 ST=360 SP=4; 0.80 HX=58 HY=296 HZ=30 ST=540 SP=-14 TWIST=-6; 0.96 HX=56 HY=290 HZ=36 ST=720 SP=0;" +
            "1.12 HX=62 HY=300 HZ=52 ST=870 SP=10 TWIST=6; 1.32! HX=66 HY=306 HZ=54 ST=810 SP=8 GR=-34 PY=-40 BEND=10 LX=-20 LY=296 LZ=-76 HPITCH=-4; 1.6 HX=40 HY=270 HZ=62 ST=740 PY=-30; 1.95 ride ST=668; 2.05 ride ST=668");

        // ---- blows. They begin and end so that one follows the other without a stop.

        // Straight down from above.
        public static readonly WukongClip Smash = new WukongClip("smash", false, 0.27f, 0.42f,
            "0 guard; 0.13 HX=2 HY=394 HZ=22 ST=-62 SP=0 SA=0 GR=-62 GL=-112 PY=-14 PX=-14 BEND=-12 PITCH=-6 TWIST=8 HPITCH=6 HYAW=-6 FX=30 FY=16 SLEN=0.8; 0.19 HX=44 HY=408 HZ=16 ST=-14 PY=-8;0.27 HX=172 HY=236 HZ=6 ST=98 PY=-62 PX=18 BEND=30 PITCH=14 TWIST=-4 HPITCH=-22 FX=66 FY=0 SLEN=1.1; 0.33 HX=162 HY=202 ST=110 PY=-72 BEND=34; 0.45 HX=154 HY=208 ST=106 PY=-66 SLEN=1; 0.64 guard; 0.72 guard");
        // From the right to the left, level with the chest.
        public static readonly WukongClip Sweep = new WukongClip("sweep", false, 0.25f, 0.40f,
            "0 guard; 0.12 HX=-30 HY=276 HZ=92 ST=78 SP=128 SA=0 GR=-62 GL=-108 TWIST=46 YAW=18 PY=-46 PX=-10 BEND=8 HYAW=-46; 0.19 HX=70 HY=270 HZ=104 ST=88 SP=70 TWIST=24;0.25 HX=138 HY=266 HZ=20 ST=90 SP=6 TWIST=-12 PX=16 HYAW=0 SLEN=1.12; 0.31 HX=106 HY=272 HZ=-60 ST=88 SP=-66 TWIST=-40 YAW=-10 HYAW=30; 0.40 HX=56 HY=280 HZ=-92 ST=82 SP=-114 TWIST=-52 SLEN=1; 0.54 HX=40 HY=270 HZ=-30 ST=62 SP=-60 TWIST=-20 HYAW=6 GR=-64 GL=-20; 0.70 guard; 0.76 guard");
        // Back again and upwards.
        public static readonly WukongClip Rise = new WukongClip("rise", false, 0.24f, 0.38f,
            "0 guard; 0.11 HX=60 HY=186 HZ=70 ST=140 SP=40 SA=14 GR=-62 GL=-108 TWIST=26 PY=-62 BEND=22 HYAW=-18 SLEN=0.9; 0.18 HX=128 HY=206 HZ=44 ST=118 SP=14; 0.24 HX=142 HY=300 HZ=14 ST=66 SP=0 TWIST=-8 PY=-30 BEND=4 PX=14 HPITCH=-8 SLEN=1.1; 0.31 HX=84 HY=400 HZ=-6 ST=8 SP=-14 TWIST=-22 PY=-8 BEND=-10 HPITCH=-20 SLEN=0.86; 0.42 HX=36 HY=396 HZ=2 ST=-26 SP=-8 SLEN=0.8; 0.62 guard; 0.70 guard");
        // A long lunge with the point.
        public static readonly WukongClip Thrust = new WukongClip("thrust", false, 0.23f, 0.38f,
            "0 guard; 0.12 HX=-46 HY=262 HZ=54 ST=86 SP=2 SA=0 GR=-80 GL=36 TWIST=40 YAW=16 PX=-26 PY=-44 BEND=2 HYAW=-42 FX=30; 0.17 HX=30 HY=264 HZ=44 TWIST=22;0.23 HX=202 HY=254 HZ=16 ST=90 GR=-90 GL=-34 TWIST=26 YAW=6 PX=44 PY=-66 PITCH=10 BEND=12 HYAW=-24 HPITCH=-14 FX=92 RX=-66 RP=16 RY=6 SLEN=1.24 ONL=0 LX=-10 LY=262 LZ=-104; 0.32 HX=205 SLEN=1.18; 0.44 HX=110 HY=258 HZ=30 GR=-80 GL=-10 PX=20 PY=-50 TWIST=14 HYAW=-14 RP=0 RY=0 SLEN=1 ONL=0.3 LX=60 LZ=-60; 0.64 guard; 0.72 guard");
        // Once around himself with the staff held out: ends a series.
        public static readonly WukongClip Round = new WukongClip("round", false, 0.36f, 0.62f,
            "0 guard; 0.13 HX=-20 HY=270 HZ=92 ST=80 SP=120 SA=0 GR=-70 GL=-116 ONL=1 TWIST=44 PY=-60 BEND=10 HYAW=-40; 0.24 HX=96 HY=280 HZ=70 ST=88 SP=40 TWIST=6 TURN=-70 AIR=12 PY=-46 HYAW=-10 SLEN=1.05;0.36 HX=124 HY=284 HZ=44 ST=90 SP=20 TURN=-200 AIR=26 FX=30 FY=20 RX=-20 RY=30; 0.48 TURN=-320 AIR=10 FX=44 FY=4 RX=-44 RY=8 SLEN=1.12; 0.56 HX=146 HY=250 HZ=6 ST=94 SP=-4 TURN=-360 AIR=0 PY=-70 BEND=20 RY=0 FY=0; 0.68 PY=-62 SLEN=1 ST=96; 0.88 guard TURN=-360; 0.95 guard TURN=-360");

        // A leap, and down again with the staff planted upright in the ground.
        public static readonly WukongClip Plant = new WukongClip("plant", false, 0.36f, 0.62f,
            "0 guard; 0.08 PY=-80 PX=-6 BEND=24 PITCH=10 HPITCH=-12 HX=34 HY=226 HZ=42 ST=14 SP=0 SA=0 GR=-14 GL=-68 ONL=1; 0.20 AIR=84 PY=-2 PX=0 BEND=-8 PITCH=-4 HPITCH=10 HX=32 HY=356 HZ=30 ST=-4 GR=-40 GL=-94 RX=-30 RY=30 RP=26 FX=26 FY=46 FP=16 SLEN=1.35;" +
            "0.28 AIR=66 BEND=6 HY=344; 0.36 AIR=0 PY=-82 PX=8 BEND=26 PITCH=12 HPITCH=-22 HX=66 HY=196 HZ=18 ST=0 GR=-104 GL=-160 RX=-46 RY=0 RP=0 FX=52 FY=0 FP=0 KR=34 KL=26 SLEN=1.55; 0.46! PY=-78 BEND=22; 0.60 PY=-58 BEND=14 GR=-60 GL=-100 SLEN=1.15; 0.80 guard; 0.90 guard");
        // Round and round with the staff, arms out, knees bent. The turning itself is done by whoever plays it.
        public static readonly WukongClip Cyclone = new WukongClip("cyclone", true, -1f, -1f,
            "0 guard PY=-50 PX=0 BEND=4 PITCH=0 YAW=0 TWIST=10 HYAW=0 HPITCH=2 HX=58 HY=262 HZ=62 ST=90 SP=0 SA=0 GR=0 ONL=0 LX=8 LY=286 LZ=-112 RX=-16 RZ=30 RP=22 RT=20 FX=18 FZ=-24 FP=8 FT=10 KR=40 KL=30 ER=60 EL=60 OPEN=0; 0.25 PY=-42 AIR=8 LY=296 RY=8; 0.5 PY=-50 AIR=0 LY=286 RY=0");

        // Throws something out of his left hand, in a wide bow from behind his hip to the front.
        public static readonly WukongClip Scatter = new WukongClip("scatter", false, -1f, 0.46f,
            "0 guard; 0.09 ONL=0 HX=-26 HY=236 HZ=70 ST=-46 SP=4 SA=2 GR=-46 LX=-44 LY=214 LZ=-40 TWIST=-32 YAW=-10 PY=-62 PX=-12 BEND=16 HYAW=24 HPITCH=2 FX=34; 0.17 LX=70 LY=286 LZ=-104 TWIST=4 PY=-34 PX=10 BEND=6 HYAW=0 FX=50 FY=6;" +
            "0.25 LX=116 LY=318 LZ=-28 TWIST=30 YAW=10 PY=-24 PX=20 BEND=8 PITCH=8 HYAW=-18 HPITCH=-6 FX=54 FY=0; 0.36 LX=104 LY=300 LZ=4 TWIST=34 PY=-32; 0.58 guard; 0.66 guard");

        public static readonly WukongClip Guard = new WukongClip("guard", true, -1f, -1f,
            "0 guard; 0.7 PY=-28 BEND=5 HY=252 ST=55 HYAW=-11 TWIST=14; 1.4 PY=-36 BEND=9 HY=244 ST=60 HYAW=-16 TWIST=18; 2.1 guard");
        // A somersault with drawn up legs.
        public static readonly WukongClip Jump = new WukongClip("jump", false, -1f, 0.72f,
            "0 guard; 0.10 PY=-84 BEND=30 PITCH=14 HX=20 HY=190 HZ=44 HPITCH=-14; 0.20 tuck AIR=40 FLIP=24 PY=0 BEND=12 RX=-20 RY=20 FX=10 FY=26 HY=262; 0.36 tuck AIR=104 FLIP=150; 0.52 tuck AIR=98 FLIP=290; 0.64 guard AIR=34 FLIP=354 PY=-20 RY=8 FY=8 BEND=10; 0.72 guard AIR=0 FLIP=360 PY=-78 BEND=24; 0.95 guard FLIP=360; 1.05 guard FLIP=360");
        public static readonly WukongClip Hop = new WukongClip("hop", false, -1f, 0.38f,
            "0 guard; 0.08 PY=-66 BEND=20; 0.2 AIR=46 PY=-14 BEND=10 RX=-24 RY=34 RP=30 FX=34 FY=44 FP=10; 0.34 ride AIR=6 PY=-34; 0.44 ride PY=-54 BEND=12; 0.62 ride");

        // On the cushion of his nest.
        public static readonly WukongClip Squat = new WukongClip("squat", true, -1f, -1f,
            "0 squat; 1.3 PY=-124 BEND=19 HYAW=10 HPITCH=-14 LY=131; 2.6 PY=-129 BEND=23 HYAW=14 HROLL=3; 3.6 HYAW=-18 PY=-125 BEND=20; 5.0 HYAW=-10 HROLL=-2 PY=-129; 6.2 squat");
        public static readonly WukongClip Sleep = new WukongClip("sleep", true, -1f, -1f,
            "0 squat BEND=34 HPITCH=26 HROLL=8 HYAW=8 PY=-132 HX=48 HY=200; 1.9 BEND=30 HPITCH=20 PY=-128 HY=204; 3.8 squat BEND=34 HPITCH=26 HROLL=8 HYAW=8 PY=-132 HX=48 HY=200");

        public static readonly WukongClip[] Blows = new WukongClip[] { Smash, Sweep, Rise, Thrust, Round };
        public static readonly WukongClip[] Fidgets = new WukongClip[] { Flourish, Lookout, Rest, Rotor, Scratch };

        // Running on his feet. phase: 1 = two steps. The staff trails behind in the right hand.
        public static void Run(float phase, float haste, float[] p)
        {
            float[] g = WukongPose.Get("guard");
            Array.Copy(g, p, p.Length);
            double a = phase * Math.PI * 2.0;
            float sn = (float)Math.Sin(a), cs = (float)Math.Cos(a), twice = (float)Math.Cos(a * 2.0 + 0.7);
            p[WukongPose.PY] = -40f + 8f * twice;
            p[WukongPose.PX] = 6f;
            p[WukongPose.YAW] = -7f * cs;
            p[WukongPose.PITCH] = 12f + 5f * haste;
            p[WukongPose.BEND] = 16f + 5f * haste + 2f * twice;
            p[WukongPose.TWIST] = 15f * cs;
            p[WukongPose.SIDE] = 3f * sn;
            p[WukongPose.HYAW] = -7f * cs;
            p[WukongPose.HPITCH] = -20f;
            p[WukongPose.OPEN] = 6f;
            Foot(phase, p, WukongPose.RX, 14f);
            Foot(phase + 0.5f, p, WukongPose.FX, -13f);
            p[WukongPose.KR] = 14f; p[WukongPose.KL] = 14f;
            p[WukongPose.ONL] = 0f;
            p[WukongPose.HX] = -28f + 16f * cs; p[WukongPose.HY] = 226f + 6f * twice; p[WukongPose.HZ] = 62f;
            p[WukongPose.ST] = -74f - 7f * cs; p[WukongPose.SP] = 5f; p[WukongPose.SA] = 4f; p[WukongPose.GR] = -26f;
            p[WukongPose.LX] = 26f - 54f * cs; p[WukongPose.LY] = 258f + 24f * Math.Abs(cs) - 8f * cs; p[WukongPose.LZ] = -48f + 14f * Math.Max(0f, -cs);
        }

        private static void Foot(float phase, float[] p, int at, float side)
        {
            phase -= (float)Math.Floor(phase);
            const float Down = 0.40f, Ahead = 62f, Behind = -72f;
            float x, y, toes;
            if (phase < Down)
            {
                float k = phase / Down;
                x = Ahead + (Behind - Ahead) * k;
                y = 10f * Math.Max(0f, k - 0.75f) * 4f;
                toes = -12f * Math.Max(0f, 1f - k * 5f) + 46f * Math.Max(0f, (k - 0.6f) / 0.4f);
            }
            else
            {
                float k = (phase - Down) / (1f - Down), e = k * k * (3f - 2f * k);
                x = Behind + (Ahead - Behind) * e;
                y = 10f * (1f - k) + 74f * (float)Math.Pow(Math.Sin(Math.PI * Math.Pow(k, 0.8)), 1.2);
                toes = 46f + 24f * (float)Math.Sin(k * 3.1416f) - 58f * e;
            }
            p[at] = x; p[at + 1] = y; p[at + 2] = side; p[at + 3] = toes; p[at + 4] = 4f;
        }

        // How far he comes in one round of Run, so that his feet do not slide.
        public const float Stride = 335f;
    }

    // =========================================================================
    // PLAYS MOVES: when a new one begins, everything swings over from where it was and how fast it went, without a jerk.
    // =========================================================================
    internal sealed class WukongActor
    {
        public readonly float[] Pose = new float[WukongPose.Count];
        private readonly float[] _now = new float[WukongPose.Count], _before = new float[WukongPose.Count], _off = new float[WukongPose.Count], _offWay = new float[WukongPose.Count], _way = new float[WukongPose.Count];
        private float[] _haste = new float[] { 14f };
        private bool _set, _cut;

        public WukongClip Clip { get; private set; }
        public float Time;
        public float RunPhase;
        public bool Running { get; private set; }
        public float RunHaste;
        public WukongClip First = WukongMoves.Ride;     // what he begins with

        public void Reset() { _set = false; Clip = null; Running = false; Array.Clear(_off, 0, _off.Length); Array.Clear(_offWay, 0, _offWay.Length); }

        public bool Done { get { return Clip != null && !Clip.Loops && Time >= Clip.Seconds; } }
        public bool Open { get { return Clip == null || Clip.Loops || Time >= Clip.Free; } }

        // haste: how quickly he swings over.
        public void Play(WukongClip clip, float haste)
        {
            if (Clip == clip && clip.Loops && !Running) return;
            Clip = clip;
            Running = false;
            Time = 0f;
            _haste[0] = haste;
            _cut = true;
        }

        public void Run(float haste)
        {
            if (Running) return;
            Running = true;
            Clip = null;
            _haste[0] = haste;
            _cut = true;
        }

        private void Take(float[] to)
        {
            if (Running) WukongMoves.Run(RunPhase, RunHaste, to);
            else Clip.Sample(Time, to);
        }

        public void Step(float dt, float rate)
        {
            if (Clip == null && !Running) Play(First, 12f);
            if (dt <= 0f && _set && !_cut) return;
            Time += dt * rate;
            Take(_now);
            if (!_set)
            {
                _set = true;
                _cut = false;
                Array.Copy(_now, Pose, Pose.Length);
                Array.Clear(_way, 0, _way.Length);
                return;
            }
            if (_cut)
            {
                // What it showed last and how that moved: from now on the difference dies away.
                _cut = false;
                for (int i = 0; i < Pose.Length; i++)
                {
                    float d = Pose[i] + _way[i] * dt - _now[i];
                    if (WukongPose.Turns(i)) d = (float)Math.IEEERemainder(d, 360.0);
                    _off[i] = d;
                    _offWay[i] = Math.Max(-2600f, Math.Min(2600f, _way[i]));
                }
                Array.Copy(_now, _before, _now.Length);
            }
            float h = _haste[0], fade = (float)Math.Exp(-h * dt);
            for (int i = 0; i < Pose.Length; i++)
            {
                float b = _offWay[i] + h * _off[i], off = (_off[i] + b * dt) * fade;
                _offWay[i] = (_offWay[i] - h * b * dt) * fade;
                _off[i] = off;
                float v = _now[i] + off, step = v - Pose[i];
                if (WukongPose.Turns(i)) step = (float)Math.IEEERemainder(step, 360.0);
                if (dt > 0.0001f) _way[i] = step / dt;
                Pose[i] = v;
            }
        }
    }
}
