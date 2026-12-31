using System;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // THE SKIN OF QUỶ VƯƠNG: assets/demon_skin_{star}.png holds every part of the drawings (front, back and side view, head with
    // three faces, hand, weapon, what flows) unrolled around the bones. This is where everything lies in it.
    // =========================================================================
    internal static class DemonAtlas
    {
        public static readonly Rectangle
            Weapon = new Rectangle(2, 306, 110, 450), Torso = new Rectangle(116, 306, 360, 300), Ear = new Rectangle(480, 300, 64, 72), Hair = new Rectangle(548, 300, 60, 200), Neck = new Rectangle(612, 300, 64, 72),
            Hand = new Rectangle(480, 504, 110, 100), Strap = new Rectangle(594, 504, 40, 100), Arm = new Rectangle(116, 610, 220, 300), Collar = new Rectangle(116, 914, 220, 70),
            Leg = new Rectangle(340, 610, 240, 410), Flow = new Rectangle(680, 2, 342, 512), Flow2 = new Rectangle(680, 520, 100, 340), Foot = new Rectangle(680, 870, 180, 80);

        public static readonly Rectangle[] Parts = new Rectangle[] { Torso, Ear, Hair, Neck, Hand, Strap, Arm, Collar, Leg, Foot };

        // The second picture, assets/demon_look_{star}.png: his head unrolled, twice as sharp, with the other two faces, and what the drawings
        // show beyond the outline of head and limbs: curls, spikes and plates. It lies cut out on flat sheets that stand in the body.
        public static readonly Rectangle
            Head = new Rectangle(2, 2, 700, 478), Face = new Rectangle(240, 226, 232, 222), FaceShut = new Rectangle(706, 2, 232, 222), FaceRoar = new Rectangle(706, 228, 232, 222),
            HairFront = new Rectangle(2, 484, 438, 536), HairSide = new Rectangle(444, 484, 438, 536),
            LegFront = new Rectangle(886, 484, 66, 340), LegSide = new Rectangle(956, 484, 66, 340), ArmFront = new Rectangle(886, 828, 66, 192), ArmSide = new Rectangle(956, 828, 66, 192),
            WaistFront = new Rectangle(942, 2, 78, 150), WaistBack = new Rectangle(942, 156, 78, 150), WaistSide = new Rectangle(942, 310, 78, 150);

        public static readonly Rectangle[] LookParts = new Rectangle[] { Head, FaceShut, FaceRoar };

        // Which part of the drawings of the head the sheets of hair show, and how far beside the middle of a limb and of the waist the others reach.
        public const float CurlLeft = -446f, CurlRight = 426f, CurlTop = 6f, CurlLow = 1010f, SpikeHalf = 78f, WaistIn = 60f, WaistOut = 140f, WaistTop = 530f, WaistLow = 740f, LegTop = 726f, LegLow = 1386f;

        // The middle of his eyes in the picture of his head, by star: the right one, the left one.
        public static readonly Point[][] Eyes = new Point[][]
        {
            null,
            new Point[] { new Point(308, 271), new Point(400, 271) },
            new Point[] { new Point(303, 291), new Point(408, 291) },
            new Point[] { new Point(305, 301), new Point(416, 301) },
            new Point[] { new Point(305, 301), new Point(416, 301) },
            new Point[] { new Point(305, 284), new Point(402, 284) }
        };

        // One pixel of the drawings (1024 x 1536) in the lengths of WukongRig, and one of the head drawings (1024 x 1024).
        public const float Px = 0.311f, HeadPx = 0.096f;

        // The head by rows of its drawing: half as wide, how far to the front and how far to the back.
        public static readonly float[] HeadY = new float[] { 118f, 135f, 165f, 220f, 300f, 380f, 450f, 520f, 548f, 578f, 620f, 670f, 695f, 753f, 790f, 832f, 870f, 893f };
        public static readonly float[] HeadWide = new float[] { 30f, 105f, 178f, 250f, 296f, 308f, 300f, 270f, 240f, 206f, 190f, 183f, 177f, 147f, 115f, 82f, 45f, 14f };
        public static readonly float[] HeadFront = new float[] { 70f, 165f, 222f, 284f, 336f, 350f, 340f, 314f, 300f, 288f, 288f, 294f, 296f, 290f, 276f, 264f, 248f, 222f };
        public static readonly float[] HeadBack = new float[] { -10f, -100f, -165f, -222f, -276f, -304f, -310f, -308f, -304f, -304f, -272f, -235f, -205f, -140f, -60f, 70f, 160f, 198f };
        public const float FrontAxis = 524f, SideAxis = 480f, TopY = 118f, ChinY = 893f, FaceY = 500f;

        // Around the head at a height of the drawing, -1..1 from the back over his right side, the face and his left side to the back
        // again. The narrower the head, the less of the picture its face takes, so that mouth and chin stay as sharp as the rest.
        public static float Lon(float q, float y)
        {
            float round = At(HeadY, HeadWide, y) + 0.5f * (At(HeadY, HeadFront, y) - At(HeadY, HeadBack, y));
            float a = Math.Abs(q), front = 0.52f * Math.Min(1f, round / 666f), t = Math.Min(1f, a / front);
            float lon = a >= front ? 1.5708f + 1.5708f * (a - front) / (1f - front) : 1.5708f * t;
            return q < 0f ? -lon : lon;
        }

        public static float At(float[] places, float[] line, float t)
        {
            int i = 0;
            while (i < places.Length - 2 && t > places[i + 1]) i++;
            float k = Math.Max(0f, Math.Min(1f, (t - places[i]) / (places[i + 1] - places[i])));
            k = i > 0 && i < places.Length - 2 ? k * k * (3f - 2f * k) * 0.35f + k * 0.65f : k;
            return line[i] + (line[i + 1] - line[i]) * k;
        }

        // Collars, in pixels of the drawings: upper and lower edge, half as wide above and below, half as deep above and below, lower
        // edge at the back, how far it is open in front (degrees) above and below, how much it bulges.
        public static readonly float[][] Collars = new float[][]
        {
            null,
            new float[] { 254f, 336f, 66f, 104f, 62f, 74f, 404f, 34f, 24f, 24f },
            new float[] { 247f, 306f, 94f, 58f, 66f, 50f, 306f, 72f, 40f, 0f },
            new float[] { 247f, 306f, 94f, 58f, 66f, 50f, 306f, 72f, 40f, 0f },
            new float[] { 247f, 308f, 70f, 52f, 56f, 46f, 308f, 72f, 36f, 0f }
        };

        public static float CollarWide(float[] c, float k) { return c[2] + (c[3] - c[2]) * (1f - (1f - k) * (1f - k)) + c[9] * (float)Math.Sin(k * 3.1416f); }
        public static float CollarDeep(float[] c, float k) { return c[4] + (c[5] - c[4]) * (1f - (1f - k) * (1f - k)) + c[9] * (float)Math.Sin(k * 3.1416f); }

        // Rows measured in the drawings.
        public const int TorsoRows = 19, LimbRows = 15;
        public const float TorsoTop = 300f, TorsoLow = 812f, HipY = 732f;
    }
}
