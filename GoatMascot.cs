using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DesktopDragon3D
{
    // =========================================================================
    // ASSEMBLY TABLE: where every part of the goat sits in its full-body art
    // =========================================================================
    internal struct GoatPart
    {
        public readonly PointF Pivot;   // the joint, as a fraction of the part's own picture
        public readonly PointF At;      // where that joint sits, in rig units from the middle of the body
        public readonly float W, H;     // size of the part's picture in rig units
        public readonly float Turn;     // resting angle in radians (positive = nose down)

        // Read straight off the art: everything in percent, positions measured in the full-body picture.
        public GoatPart(float pivotX, float pivotY, float w, float h, float turn, float x, float y)
        {
            Pivot = new PointF(pivotX / 100f, pivotY / 100f);
            At = new PointF((x - 50f) * 10f, (y - 53f) * 10f);
            W = w * 10f;
            H = h * 10f;
            Turn = turn;
        }

        private GoatPart(PointF pivot, PointF at, float w, float h, float turn)
        {
            Pivot = pivot;
            At = at;
            W = w;
            H = h;
            Turn = turn;
        }

        // Something between two parts: t = 0 the first, 1 the second.
        public static GoatPart Blend(GoatPart a, GoatPart b, float t)
        {
            return new GoatPart(
                new PointF(a.Pivot.X + (b.Pivot.X - a.Pivot.X) * t, a.Pivot.Y + (b.Pivot.Y - a.Pivot.Y) * t),
                new PointF(a.At.X + (b.At.X - a.At.X) * t, a.At.Y + (b.At.Y - a.At.Y) * t),
                a.W + (b.W - a.W) * t, a.H + (b.H - a.H) * t, a.Turn + (b.Turn - a.Turn) * t);
        }
    }

    internal sealed class GoatRig
    {
        public GoatPart Head, Body, Tail, FrontNear, FrontFar, BackNear, BackFar;
        public float NeckTop, NeckEnd;  // rows of the head picture between which the neck bends
        public float LyingDepth;        // from the middle of the body down to the ground when it lies on the nest

        private static readonly GoatRig Kid = new GoatRig
        {
            Head = new GoatPart(48f, 75f, 66.4f, 66.4f, -0.017f, 55.4f, 50.2f),
            Body = new GoatPart(50f, 50f, 66f, 66f, -0.02f, 50f, 58.5f),
            Tail = new GoatPart(95f, 50f, 23.5f, 23.5f, -0.08f, 34.2f, 48.4f),
            FrontNear = new GoatPart(50f, 12f, 62f, 62f, 0f, 56f, 43.9f),
            FrontFar = new GoatPart(50f, 12f, 58f, 58f, 0f, 63.5f, 46f),
            BackNear = new GoatPart(52f, 17f, 56f, 56f, 0.12f, 30.8f, 51.6f),
            BackFar = new GoatPart(52f, 17f, 54f, 54f, 0.02f, 45.5f, 50.5f),
            NeckTop = 0.62f, NeckEnd = 0.88f, LyingDepth = 190f
        };

        private static readonly GoatRig Young = new GoatRig
        {
            Head = new GoatPart(48f, 75f, 57.6f, 57.6f, -0.03f, 58f, 43.6f),
            Body = new GoatPart(50f, 50f, 54f, 50f, -0.12f, 48.5f, 50.5f),
            Tail = new GoatPart(95f, 50f, 18f, 18f, 0.15f, 32.5f, 45f),
            FrontNear = new GoatPart(50f, 12f, 50f, 50f, 0f, 60f, 54f),
            FrontFar = new GoatPart(50f, 12f, 47f, 47f, 0f, 65.8f, 55f),
            BackNear = new GoatPart(52f, 17f, 53f, 53f, 0.22f, 33.6f, 56.2f),
            BackFar = new GoatPart(52f, 17f, 51f, 51f, 0.10f, 44f, 55f),
            NeckTop = 0.46f, NeckEnd = 0.84f, LyingDepth = 150f
        };

        private static readonly GoatRig Grown = new GoatRig
        {
            Head = new GoatPart(48f, 75f, 64f, 64f, 0f, 55.3f, 48.8f),
            Body = new GoatPart(50f, 50f, 54f, 49f, -0.06f, 48.5f, 53.5f),
            Tail = new GoatPart(95f, 50f, 18f, 18f, 0.15f, 32.5f, 48.5f),
            FrontNear = new GoatPart(50f, 12f, 50f, 50f, 0f, 59f, 54f),
            FrontFar = new GoatPart(50f, 12f, 47f, 47f, 0f, 65.8f, 55f),
            BackNear = new GoatPart(52f, 17f, 53f, 53f, 0.22f, 34.1f, 55.8f),
            BackFar = new GoatPart(52f, 17f, 51f, 51f, 0.10f, 48.1f, 55f),
            NeckTop = 0.46f, NeckEnd = 0.84f, LyingDepth = 150f
        };

        // The armored body is painted wider; it hangs from the jewel on its chest.
        private static readonly GoatRig King = new GoatRig
        {
            Head = Grown.Head,
            Body = new GoatPart(82f, 42.5f, 64f, 60f, 0.05f, 70.6f, 50f),
            Tail = Grown.Tail,
            FrontNear = new GoatPart(50f, 12f, 50f, 50f, 0f, 59.5f, 54f),
            FrontFar = Grown.FrontFar,
            BackNear = Grown.BackNear,
            BackFar = Grown.BackFar,
            NeckTop = 0.46f, NeckEnd = 0.84f, LyingDepth = 165f
        };

        public static GoatRig ForStar(int star)
        {
            return star <= 1 ? Kid : star == 2 ? Young : star < 5 ? Grown : King;
        }
    }

    // =========================================================================
    // FIRE GOAT "XÍCH DƯƠNG" GROWTH TABLE (1 STAR -> 5 STARS)
    // =========================================================================
    internal sealed class GoatStage
    {
        public readonly int Star;
        public readonly long RequiredExp;   // inputs collected while the goat is the active mascot
        public readonly float Scale;        // body size of this star
        public readonly PointF Mouth;       // where fire comes out, as a fraction of the head picture
        public readonly RectangleF Eye;     // center (X, Y) and radii (Width, Height), same units
        public readonly Color Fur;          // color of the closed eyelid
        public readonly RealmInfo Look;     // name and colors, in the shape the rest of the UI already uses
        public readonly GoatRig Rig;

        public GoatStage(int star, long requiredExp, float scale,
            PointF mouth, RectangleF eye, Color fur, string name, Color primary, Color glow)
        {
            Star = star;
            RequiredExp = requiredExp;
            Scale = scale;
            Mouth = mouth;
            Eye = eye;
            Fur = fur;
            Look = new RealmInfo(star - 1, star, name, 0, primary, glow, GoatRenderer.BodyPoints);
            Rig = GoatRig.ForStar(star);
        }
    }

    internal static class GoatCatalog
    {
        public const int MaxStar = 5;

        public static readonly GoatStage[] Stages = new GoatStage[]
        {
            new GoatStage(1, 0,     0.46f, new PointF(0.915f, 0.475f), new RectangleF(0.656f, 0.405f, 0.091f, 0.076f), Color.FromArgb(214, 84, 58),
                "Dê Lửa Non",            Color.FromArgb(255, 150, 95),  Color.FromArgb(255, 205, 140)),
            new GoatStage(2, 1500,  0.60f, new PointF(0.900f, 0.380f), new RectangleF(0.699f, 0.281f, 0.056f, 0.034f), Color.FromArgb(196, 52, 38),
                "Tiểu Xích Dương",       Color.FromArgb(255, 120, 70),  Color.FromArgb(255, 185, 95)),
            new GoatStage(3, 8000,  0.74f, new PointF(0.935f, 0.405f), new RectangleF(0.761f, 0.303f, 0.043f, 0.027f), Color.FromArgb(172, 34, 32),
                "Liệt Hỏa Xích Dương",   Color.FromArgb(255, 92, 58),   Color.FromArgb(255, 170, 75)),
            new GoatStage(4, 30000, 0.87f, new PointF(0.935f, 0.425f), new RectangleF(0.756f, 0.297f, 0.041f, 0.026f), Color.FromArgb(170, 34, 32),
                "Kim Giác Xích Dương",   Color.FromArgb(255, 196, 75),  Color.FromArgb(255, 125, 55)),
            new GoatStage(5, 90000, 1.00f, new PointF(0.925f, 0.385f), new RectangleF(0.739f, 0.301f, 0.036f, 0.022f), Color.FromArgb(174, 34, 32),
                "Thần Dương Liệt Diễm",  Color.FromArgb(255, 222, 100), Color.FromArgb(255, 105, 55))
        };

        public static GoatStage Get(int star)
        {
            return Stages[Math.Max(1, Math.Min(MaxStar, star)) - 1];
        }

        private static readonly Dictionary<int, RealmInfo> FurLooks = new Dictionary<int, RealmInfo>();

        // Name of the star, in the colors of the coat being worn.
        public static RealmInfo GetLook(int star, int fur)
        {
            RealmInfo natural = Get(star).Look;
            fur = GoatFur.Clamp(fur);
            if (fur == 0) return natural;
            int key = natural.MinLevel * 100 + fur;
            RealmInfo look;
            if (!FurLooks.TryGetValue(key, out look))
                FurLooks[key] = look = new RealmInfo(natural.RealmIndex, natural.MinLevel, natural.Name, natural.DefaultPaletteIndex,
                    GoatFur.Get(fur).Primary, GoatFur.Get(fur).Glow, natural.SpineCount);
            return look;
        }

        public static int StarForExp(long exp)
        {
            int star = 1;
            while (star < MaxStar && exp >= Stages[star].RequiredExp) star++;
            return star;
        }

        // Progress from the current star to the next one (1 once fully grown).
        public static float Progress01(long exp)
        {
            int star = StarForExp(exp);
            if (star >= MaxStar) return 1f;
            long from = Get(star).RequiredExp;
            long to = Get(star + 1).RequiredExp;
            return Math.Max(0f, Math.Min(1f, (float)(exp - from) / (float)(to - from)));
        }

        // Grows a little with every input, then jumps to the next size when it evolves.
        public static float ScaleForExp(long exp)
        {
            int star = StarForExp(exp);
            if (star >= MaxStar) return Get(star).Scale;
            float a = Get(star).Scale, b = Get(star + 1).Scale;
            return a + (b - a) * 0.55f * Progress01(exp);
        }
    }

    // =========================================================================
    // BODY PARTS OF ONE STAR IN ONE COAT: assets/goat_{part}_{star}.png, square, facing right
    // =========================================================================
    internal sealed class GoatStageArt : IDisposable
    {
        private const float FarShade = 0.84f;

        public readonly Bitmap Head;
        public readonly Bitmap HeadAsleep;
        public readonly Bitmap Body;
        public readonly Bitmap Armor;       // shoulder piece worn over the neck, only on the last star (null before)
        public readonly Bitmap Tail;
        public readonly Bitmap LegFront;
        public readonly Bitmap LegFrontFar;
        public readonly Bitmap LegBack;
        public readonly Bitmap LegBackFar;

        public int LastUsed;    // Environment.TickCount

        // fur: 0 = as painted, otherwise a coat from the shop.
        public GoatStageArt(int star, int fur)
        {
            GoatStage stage = GoatCatalog.Get(star);
            Bitmap head = Load("head", star);
            HeadAsleep = Dyed(CloseEye(head, stage.Eye, stage.Fur), fur);
            Head = Dyed(head, fur);
            Body = Dyed(Load("body", star), fur);
            Armor = star == GoatCatalog.MaxStar ? Dyed(Load("armor", star), fur) : null;
            Tail = Dyed(Load("tail", star), fur);
            LegFront = Dyed(Load("leg_front", star), fur);
            LegFrontFar = AssetLoader.CreateTintedCopy(LegFront, FarShade, 1f);
            LegBack = Dyed(Load("leg_back", star), fur);
            LegBackFar = AssetLoader.CreateTintedCopy(LegBack, FarShade, 1f);
        }

        public void Dispose()
        {
            foreach (Bitmap b in new Bitmap[] { Head, HeadAsleep, Body, Armor, Tail, LegFront, LegFrontFar, LegBack, LegBackFar })
                if (b != null) b.Dispose();
        }

        private static Bitmap Load(string part, int star)
        {
            return AssetLoader.LoadPng("goat_" + part + "_" + star + ".png");
        }

        private static Bitmap Dyed(Bitmap art, int fur)
        {
            if (fur == 0) return art;
            using (art) return GoatFur.Dye(art, fur);
        }

        // The art has no sleeping head: paint a lid in the color of the fur over the open eye.
        private static Bitmap CloseEye(Bitmap head, RectangleF eye, Color fur)
        {
            Bitmap b = new Bitmap(head);
            float cx = eye.X * b.Width, cy = eye.Y * b.Height, rx = eye.Width * b.Width, ry = eye.Height * b.Height;
            Color lit = Color.FromArgb(Math.Min(255, fur.R + 26), Math.Min(255, fur.G + 14), Math.Min(255, fur.B + 10));
            using (Graphics g = Graphics.FromImage(b))
            using (LinearGradientBrush lid = new LinearGradientBrush(
                new RectangleF(cx - rx * 1.3f, cy - ry * 1.4f, rx * 2.6f, ry * 2.8f), lit, fur, LinearGradientMode.Vertical))
            using (Pen lash = new Pen(Color.FromArgb(240, 52, 14, 14), Math.Max(2.4f, ry * 0.20f)))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillEllipse(lid, cx - rx * 1.04f, cy - ry * 1.08f, rx * 2.08f, ry * 2.16f);
                lash.StartCap = LineCap.Round;
                lash.EndCap = LineCap.Round;
                g.DrawArc(lash, cx - rx, cy - ry * 0.75f, rx * 2f, ry * 1.5f, 12f, 156f);
            }
            return b;
        }
    }

    // =========================================================================
    // GOAT RENDERER: a four-legged runner built from the parts of one star.
    // It trots through the air while it hovers and gallops when it hurries, with embers springing from its hooves.
    // Fire, particles and sleep bubbles come from the dragon.
    // Rig units: X forward, Y down, origin in the middle of the body, angles in radians (positive = nose down).
    // =========================================================================
    internal sealed class GoatRenderer : Dragon3DRenderer
    {
        public const int BodyPoints = 32;
        private const float UnitPx = 0.30f;     // screen pixels per rig unit at scale 1

        // One limb at one moment. Upper and Bend are added to the resting angle of its picture.
        private struct LegPose
        {
            public float Upper;     // swing from the shoulder or hip (positive = hoof backwards)
            public float Bend;      // extra turn below the knee or hock
            public float Shorten;   // length of the upper half: a raised leg folds a little towards the viewer
            public float Lift;      // 0 = on its way back, 1 = highest point on the way forward
        }

        // A picture that bends: its rows, and the bone running through them.
        private sealed class Limb
        {
            public readonly float[] V;          // rows, 0 = top of the picture, 1 = bottom
            public readonly float[] BoneX;      // where the bone crosses each row
            public readonly int PivotRow;
            public readonly float Left, Right;  // the part of the picture that is not empty
            public readonly float BendFrom, BendTo;     // rows between which the joint turns

            public Limb(float left, float right, float bendFrom, float bendTo, float[] rows, PointF top, PointF middle, PointF end)
            {
                Left = left;
                Right = right;
                BendFrom = bendFrom;
                BendTo = bendTo;
                V = rows;
                BoneX = new float[rows.Length];
                for (int i = 0; i < rows.Length; i++)
                {
                    float v = rows[i];
                    if (Math.Abs(v - top.Y) < 0.0005f) PivotRow = i;
                    if (v <= top.Y) BoneX[i] = top.X;
                    else if (v <= middle.Y) BoneX[i] = top.X + (middle.X - top.X) * (v - top.Y) / (middle.Y - top.Y);
                    else BoneX[i] = middle.X + (end.X - middle.X) * Math.Min(1f, (v - middle.Y) / (end.Y - middle.Y));
                }
            }
        }

        // The rows lie close together around the joint, or a folded leg looks blocky.
        private const int MaxRows = 32;
        private const float KneeRow = 0.50f;
        private const float HoofRow = 0.93f;
        private static readonly Limb FrontLimb = new Limb(0.30f, 0.70f, 0.42f, 0.58f,
            new float[] { 0f, 0.12f, 0.24f, 0.32f, 0.37f, 0.40f, 0.42f, 0.44f, 0.46f, 0.48f, 0.50f, 0.52f, 0.54f, 0.56f, 0.58f,
                0.60f, 0.62f, 0.64f, 0.66f, 0.68f, 0.70f, 0.72f, 0.74f, 0.76f, 0.80f, 0.86f, 1f },
            new PointF(0.50f, 0.12f), new PointF(0.49f, KneeRow), new PointF(0.52f, HoofRow));
        // The hock bends below the wide thigh, which would be squeezed otherwise.
        private static readonly Limb BackLimb = new Limb(0.26f, 0.74f, 0.48f, 0.72f,
            new float[] { 0f, 0.17f, 0.26f, 0.33f, 0.37f, 0.40f, 0.42f, 0.44f, 0.46f, 0.48f, 0.50f, 0.52f, 0.54f, 0.56f, 0.58f,
                0.60f, 0.62f, 0.64f, 0.66f, 0.68f, 0.70f, 0.72f, 0.74f, 0.76f, 0.80f, 0.86f, 1f },
            new PointF(0.52f, 0.17f), new PointF(0.37f, KneeRow), new PointF(0.46f, HoofRow));
        private static readonly Limb NeckLimb = new Limb(0f, 1f, 0f, 1f,    // every star bends its neck at its own rows
            new float[] { 0f, 0.46f, 0.52f, 0.57f, 0.62f, 0.66f, 0.70f, 0.75f, 0.80f, 0.84f, 0.88f, 1f },
            new PointF(0.48f, 0.75f), new PointF(0.48f, 0.90f), new PointF(0.48f, 1f));

        // Legs in the order front near, front far, back near, back far. A trot moves diagonal pairs together,
        // a gallop throws both front legs and then both back legs.
        private static readonly float[] TrotBeat = { 0f, 3.1416f, 3.1416f, 6.2832f };
        private static readonly float[] GallopBeat = { 0f, 0.75f, 3.45f, 4.15f };

        private readonly Dictionary<int, PremulTextureBuffer> _mips = new Dictionary<int, PremulTextureBuffer>();
        private readonly PointF[] _rowCenter = new PointF[MaxRows];
        private readonly float[] _rowTurn = new float[MaxRows];
        private readonly float[] _rowStretch = new float[MaxRows];
        private readonly Heading[] _rowWay = new Heading[MaxRows];

        // The horns in the head picture of every star: root, highest point and tip of the front one, tip of the other.
        private static readonly PointF[][] HornEnds = new PointF[][]
        {
            new PointF[] { new PointF(0.40f, 0.22f), new PointF(0.30f, 0.13f), new PointF(0.18f, 0.21f), new PointF(0.33f, 0.09f) },
            new PointF[] { new PointF(0.57f, 0.17f), new PointF(0.42f, 0.06f), new PointF(0.09f, 0.14f), new PointF(0.51f, 0.05f) },
            new PointF[] { new PointF(0.66f, 0.19f), new PointF(0.50f, 0.06f), new PointF(0.055f, 0.17f), new PointF(0.156f, 0.27f) },
            new PointF[] { new PointF(0.67f, 0.18f), new PointF(0.53f, 0.06f), new PointF(0.055f, 0.186f), new PointF(0.166f, 0.29f) },
            new PointF[] { new PointF(0.62f, 0.14f), new PointF(0.48f, 0.05f), new PointF(0.07f, 0.195f), new PointF(0.127f, 0.293f) }
        };

        private int _star = 1;
        private int _fur = 0;                   // the coat it was last drawn in
        private GoatStage _stage = GoatCatalog.Get(1);
        private Heading _head = Heading.Of(0f), _body = Heading.Of(0f);     // turning around: the head goes first, the body comes after it
        private float _bodyX, _bodyY;           // middle of the body on screen
        private float _bodyPitch = 0f;
        private float _lean = 0f;               // _bodyPitch without the rearing up of a turn
        private float _headPitch = 0f;
        private double _gait = 0.0;
        private float _run = 0f;                // 0 = trotting on the spot, 1 = full gallop
        private float _velX = 0f, _velY = 0f;
        private float _prevHeadX = float.NaN, _prevHeadY = float.NaN;
        private float _evolveGlow = 0f;
        private float _hoofSparks = 0f;

        // What it does with its body when it uses its skills: rears up for every wave of the herd, holds the horns out while they send shots back.
        private float _rearAge, _rearGap, _rear, _butt, _buttGoal;
        private int _rears;
        private PkFighter _followed;
        private int _castsSeen;

        public GoatRenderer(DragonAssetBundle assets) : base(assets) { }

        public int Star
        {
            get { return _star; }
            set
            {
                int star = Math.Max(1, Math.Min(GoatCatalog.MaxStar, value));
                if (star == _star) return;
                _star = star;
                _stage = GoatCatalog.Get(star);
                _mips.Clear();
            }
        }

        public override MascotKind Kind { get { return MascotKind.Goat; } }

        public override int FormStar
        {
            get { return Star; }
            set { Star = value; }
        }

        // ---------------------------------------------------------------- placement used by the windows

        // Space the goat needs while running to the right, around its neck joint, in pixels at scale 1.
        public override RectangleF GetFlightBox()
        {
            PointF neck = _stage.Rig.Head.At;
            return RectangleF.FromLTRB(
                (-430f - neck.X) * UnitPx, (-520f - neck.Y) * UnitPx,
                (370f - neck.X) * UnitPx, (450f - neck.Y) * UnitPx);
        }

        // Resting: the goat lies on the nest cushion with its legs folded.
        public override PointF GetPerchHeadOffset(float scale)
        {
            PointF neck = _stage.Rig.Head.At;
            return new PointF(neck.X * UnitPx * scale, (neck.Y - _stage.Rig.LyingDepth) * UnitPx * scale);
        }


        // It skips up and down in small bounds next to the cursor.
        public override PointF GetHoverSway(double time, float scale)
        {
            return new PointF((float)Math.Sin(time * 1.1) * 24f * scale, (float)Math.Sin(time * 2.2) * 14f * scale);
        }

        public override float SlitherGain { get { return 0.8f; } }
        public override float SlitherRate { get { return 6.0f; } }

        protected override float GetNaturalMouthAngleDeg()
        {
            float deg = (float)(HeadAngle() * 180.0 / Math.PI) + 4f;
            return FacingSign >= 0f ? deg : 180f - deg;
        }

        protected override void GetOpenJawsMouthWorldPos(float scale, out float mx, out float my)
        {
            TurnNeck();
            PointF m = HeadSpot(LayRows(NeckLimb, _stage.Rig.Head), _stage.Mouth, UnitPx * scale);
            mx = m.X;
            my = m.Y;
        }

        // Where a spot of the head picture (0..1) is on screen. Muzzle and horns lie in the rigid top of the picture, which follows
        // the first row. rows: from LayRows, after TurnNeck.
        private PointF HeadSpot(PointF[] rows, PointF at, float k)
        {
            GoatPart head = _stage.Rig.Head;
            PointF p = Spin(_rowTurn[0], (at.X - NeckLimb.BoneX[0]) * head.W, at.Y * head.H);
            return Place(_head, Jx[0], Jy[0], 0f, k, rows[0].X + p.X, rows[0].Y + p.Y, 0f);
        }

        // ---------------------------------------------------------------- simulation

        public override void FollowFighter(PkFighter f)
        {
            _buttGoal = f != null && f.Alive && f.MirrorLeft > 0.08f ? 1f : 0f;
            if (f == null) { _followed = null; return; }
            if (f != _followed) { _followed = f; _castsSeen = f.Casts; }
            if (f.Casts == _castsSeen) return;
            _castsSeen = f.Casts;
            MascotSkill skill = f.Skill(f.LastCast);
            if (skill.Shape != SkillShape.Herd) return;
            _rears = skill.Volleys;
            _rearGap = Math.Max(0.2f, skill.VolleyGap);
            _rearAge = 0f;
        }

        // Up quickly, on the hind legs until the last wave is off, highest whenever one sets out, and down with a stamp.
        private void StepGestures(float dt)
        {
            _butt += (_buttGoal - _butt) * Ease(dt, _buttGoal > 0f ? 22f : 10f);
            _rear = 0f;
            if (_rears <= 0) return;
            _rearAge += dt;
            float end = _rearGap * (_rears - 1) + 0.30f, landing = _rearAge - end;
            _rear = Smooth(Math.Min(1f, _rearAge / 0.16f)) * (0.72f + 0.28f * (float)Math.Cos((Math.Min(_rearAge, end) - 0.16f) / _rearGap * Math.PI * 2.0));
            if (landing <= 0f) return;
            if (landing >= 0.36f) { _rears = 0; _rear = 0f; }
            else _rear = landing < 0.20f ? _rear - (_rear + 0.16f) * Smooth(landing / 0.20f) : -0.16f * (1f - Smooth((landing - 0.20f) / 0.16f));
        }

        public override void ResetPose(float x, float y)
        {
            base.ResetPose(x, y);
            _rears = 0;
            _rear = _butt = 0f;
            for (int i = 1; i < MaxSpineJoints; i++) { Jx[i] = x; Jy[i] = y; }
            _head = _body = _turn.HeadingAt(0f);
            _bodyPitch = 0f;
            _lean = 0f;
            _headPitch = 0f;
            _velX = 0f;
            _velY = 0f;
            _prevHeadX = float.NaN;
            _prevHeadY = float.NaN;
            _bodyX = x;
            _bodyY = y;
        }

        public override void PlayEvolution(float scale)
        {
            _evolveGlow = 1f;
            for (int i = 0; i < 40; i++)
            {
                double a = i * Math.PI * 2.0 / 40.0 + _rng.NextDouble() * 0.15;
                float spd = (150f + (float)_rng.NextDouble() * 190f) * Math.Max(0.7f, scale);
                Particle3D p = new Particle3D();
                p.X = _bodyX;
                p.Y = _bodyY;
                p.VX = (float)Math.Cos(a) * spd;
                p.VY = (float)Math.Sin(a) * spd;
                p.IsBreath = true;
                p.AngleRad = (float)a;
                p.VfxSpriteIdx = i % 2;
                p.Stretch = 1.6f;
                p.Size = (26f + (float)_rng.NextDouble() * 16f) * Math.Max(0.6f, scale);
                p.MaxLife = 0.65f + (float)_rng.NextDouble() * 0.45f;
                p.Life = p.MaxLife;
                Particles.Add(p);
            }
        }

        public override void StepKinematics(
            float dt, float headX, float headY, float headAng,
            float scale, int jointCount, float speed, int whiskerCode, PointF perch, RealmInfo realm)
        {
            StepHeadTimers(dt);
            if (_evolveGlow > 0f) _evolveGlow = Math.Max(0f, _evolveGlow - dt * 0.7f);

            if (!float.IsNaN(_prevHeadX) && dt > 0f)
            {
                float smooth = Ease(dt, 12f);
                _velX += ((headX - _prevHeadX) / dt - _velX) * smooth;
                _velY += ((headY - _prevHeadY) / dt - _velY) * smooth;
            }
            _prevHeadX = headX;
            _prevHeadY = headY;

            float awake = 1f - PerchBlend;
            float k = UnitPx * scale;
            _run += (Math.Min(1f, speed / 620f) * awake - _run) * Ease(dt, 5f);
            _turn.Step(dt, FacingSign);
            _head = _turn.HeadingAt(0f);
            _body = _turn.HeadingAt(BodyLag);

            // Small goats take quicker steps.
            _gait += dt * (4.6 + 9.4 * _run + 5.0 * _body.Sin) * (1.30 - 0.06 * _star) * awake;

            StepGestures(dt);
            StepBodyPose(dt, headAng, awake);

            Jx[0] = headX;
            Jy[0] = headY;
            Jang[0] = headAng;
            PointF neck = Place(_body, 0f, 0f, _bodyPitch, k, _stage.Rig.Head.At.X, _stage.Rig.Head.At.Y, 0f);
            float trotBob = 5f * (float)Math.Sin(2.0 * _gait), gallopBob = 20f * (float)Math.Sin(_gait + 0.6);
            float bob = (trotBob + (gallopBob - trotBob) * _run) * awake + 2.5f * (float)Math.Sin(_animTime * 1.9) * PerchBlend;
            _bodyX = headX - neck.X;
            _bodyY = headY - neck.Y + bob * k;

            PublishBodyPoints(k, jointCount);
            StepHoofSparks(dt, k, scale, awake);
            StepSleepBubbles(dt, headX, headY - 150f * k, scale);
            StepParticles(dt, realm, scale, speed, jointCount);
        }

        // The body leans into climbs and rocks with the gallop; the head stays steadier than the body.
        private void StepBodyPose(float dt, float headAng, float awake)
        {
            float forward = _velX * FacingSign;
            float climb = (float)Math.Atan2(_velY, Math.Max(220f, forward)) * 0.75f;
            climb = Clamp(climb, -0.50f, 0.42f);

            float aim = (FacingSign >= 0f ? headAng : 180f - headAng) % 360f;
            if (aim > 180f) aim -= 360f;
            if (aim < -180f) aim += 360f;
            aim = Clamp(aim, -34f, 20f) * (float)(Math.PI / 180.0);

            float aiming = Math.Max(_roarLiftBlend, PerchBlend);
            float headGoal = climb * 0.8f + (aim - climb * 0.8f) * aiming
                           + 0.10f * _run
                           + 0.30f * SleepBlend;
            float bodyGoal = climb * (1f - aiming) - 0.12f * _roarLiftBlend * awake;
            _headPitch += (headGoal - _headPitch) * Ease(dt, 13f);
            _lean += (bodyGoal - _lean) * Ease(dt, 6.5f);
            _bodyPitch = _lean - 0.20f * _body.Sin * awake - 0.62f * _rear + 0.09f * _butt;     // the front legs leave the ground while it swings around
        }

        // Bright embers spring from a hoof while it pushes off, and a trail of them when it gallops.
        private void StepHoofSparks(float dt, float k, float scale, float awake)
        {
            _hoofSparks += dt * (5f + 40f * _run) * awake;
            while (_hoofSparks >= 1f)
            {
                _hoofSparks -= 1f;
                if (Particles.Count >= 170) continue;
                PointF hoof = HoofPosition(_rng.Next(4), k);
                Particle3D p = new Particle3D();
                p.X = hoof.X + ((float)_rng.NextDouble() - 0.5f) * 40f * k;
                p.Y = hoof.Y + ((float)_rng.NextDouble() - 0.5f) * 20f * k;
                p.VX = -_velX * 0.08f + ((float)_rng.NextDouble() - 0.5f) * 30f;
                p.VY = 6f - (float)_rng.NextDouble() * 34f;
                p.MaxLife = 0.45f + (float)_rng.NextDouble() * 0.45f;
                p.Life = p.MaxLife;
                p.Size = (3.4f + (float)_rng.NextDouble() * 4.2f) * Math.Min(1.25f, Math.Max(0.6f, scale));
                bool warm = _rng.NextDouble() < 0.6;
                p.MainColor = _fur > 0 ? (warm ? GoatFur.Get(_fur).Style.Trail : GoatFur.Get(_fur).Style.TrailHot)
                    : warm ? Color.FromArgb(255, 150, 50) : Color.FromArgb(255, 225, 120);
                Particles.Add(p);
            }
        }

        // Points the overlay window centers itself on; embers rise from them too.
        private void PublishBodyPoints(float k, int jointCount)
        {
            RectangleF box = GetFlightBox();
            float s = k / UnitPx;
            for (int i = 1; i < jointCount; i++)
            {
                if (i == 1) { Jx[i] = Jx[0]; Jy[i] = Jy[0] + box.Top * s; }
                else if (i == 2) { Jx[i] = Jx[0]; Jy[i] = Jy[0] + box.Bottom * s; }
                else if (i == 3) { Jx[i] = Jx[0] + _body.Cos * box.Left * s; Jy[i] = Jy[0]; }
                else if (i == 4) { Jx[i] = Jx[0] + _body.Cos * box.Right * s; Jy[i] = Jy[0]; }
                else
                {
                    // Along the back, from the rump to the neck.
                    PointF p = Place(_body, _bodyX, _bodyY, _bodyPitch, k, -170f + 45f * ((i - 5) % 5), -45f, 0f);
                    Jx[i] = p.X;
                    Jy[i] = p.Y;
                }
            }
        }

        // ---------------------------------------------------------------- limbs

        private GoatPart LegPart(int leg)
        {
            GoatRig rig = _stage.Rig;
            return leg == 0 ? rig.FrontNear : leg == 1 ? rig.FrontFar : leg == 2 ? rig.BackNear : rig.BackFar;
        }

        // One physical leg: side +1 is on the right of the body, -1 on the left. Which of them is the near one changes
        // gradually while the goat turns, so its place and its step slide from one to the other.
        private void GetLeg(bool front, float side, out GoatPart part, out LegPose pose)
        {
            int leg = front ? 0 : 2;
            float t = _body.Nearness(side);
            part = GoatPart.Blend(LegPart(leg + 1), LegPart(leg), t);
            LegPose a = GetLegPose(leg + 1), b = GetLegPose(leg);
            pose = new LegPose();
            pose.Upper = a.Upper + (b.Upper - a.Upper) * t;
            pose.Bend = a.Bend + (b.Bend - a.Bend) * t;
            pose.Shorten = a.Shorten + (b.Shorten - a.Shorten) * t;
            pose.Lift = a.Lift + (b.Lift - a.Lift) * t;
        }

        private LegPose GetLegPose(int leg)
        {
            bool front = leg < 2, far = (leg & 1) == 1;
            double beat = _gait + TrotBeat[leg] + (GallopBeat[leg] - TrotBeat[leg]) * _run;
            float c = (float)Math.Cos(beat), s = (float)Math.Sin(beat);
            float reach = 0.19f + 0.41f * _run;

            LegPose p = new LegPose();
            p.Lift = Math.Max(0f, s);
            if (front)
            {
                p.Upper = reach * c - 0.10f * _run - 0.05f * p.Lift;
                p.Bend = p.Lift * (0.42f + 0.80f * _run) * (1f + 0.35f * c);
                p.Shorten = 1f - 0.06f * p.Lift;
            }
            else
            {
                p.Upper = reach * 0.88f * c + 0.05f * _run;
                p.Bend = (0.10f + 0.26f * _run) * (float)Math.Cos(beat + 0.5) - 0.22f * _run * p.Lift;
                p.Shorten = 1f - (0.07f + 0.13f * _run) * p.Lift;
            }

            if (_rear > 0f)
            {
                // On its hind legs, beating the air with the front ones.
                float beatAir = (float)Math.Sin(_animTime * 15.0 + leg * 2.4);
                p.Upper += ((front ? -0.70f + 0.30f * beatAir : 0.46f) - p.Upper) * _rear;
                p.Bend += ((front ? 1.15f - 0.35f * beatAir : -0.12f) - p.Bend) * _rear;
            }
            if (_butt > 0.01f)
            {
                // Braced, the front legs ahead of the chest.
                p.Upper += ((front ? -0.34f + (far ? 0.22f : 0f) : 0.30f - (far ? 0.24f : 0f)) - p.Upper) * _butt * 0.85f;
                p.Bend *= 1f - 0.8f * _butt;
                p.Lift *= 1f - _butt;
            }

            // Lying down: front legs tucked under the chest, back legs pointing forward along the ground.
            float lie = Smooth(PerchBlend);
            if (lie > 0f)
            {
                float upper = front ? (far ? -0.62f : -0.74f) : -0.20f - LegPart(leg).Turn;
                float bend = front ? (far ? 2.05f : 2.18f) : -1.16f;
                p.Upper += (upper - p.Upper) * lie;
                p.Bend += (bend - p.Bend) * lie;
                p.Shorten += ((front ? 0.92f : 0.70f) - p.Shorten) * lie;
                p.Lift *= 1f - lie;
            }
            return p;
        }

        // Shoulder and hip on screen. A lying goat pulls its legs up into the body.
        private PointF LegAnchor(GoatPart part, float side, float k)
        {
            return Place(_body, _bodyX, _bodyY, _bodyPitch, k, part.At.X, part.At.Y - 45f * Smooth(PerchBlend), side * LegSpread);
        }

        private PointF HoofPosition(int leg, float k)
        {
            Limb limb = leg < 2 ? FrontLimb : BackLimb;
            float side = (leg & 1) == 0 ? _body.NearSide : -_body.NearSide;
            GoatPart part;
            LegPose pose;
            GetLeg(leg < 2, side, out part, out pose);
            TurnLeg(limb, part, pose);
            PointF[] rows = LayRows(limb, part);
            PointF anchor = LegAnchor(part, side, k);
            PointF hoof = rows[limb.V.Length - 1];
            return Place(_body, anchor.X, anchor.Y, 0f, k, hoof.X, hoof.Y, 0f);
        }

        // Angle and length of every row of a leg: straight above and below, a soft bend at the knee.
        private void TurnLeg(Limb limb, GoatPart part, LegPose pose)
        {
            float lie = Smooth(PerchBlend);
            float from = limb.BendFrom + 0.04f * lie, to = limb.BendTo + (0.76f - limb.BendTo) * lie;    // a tightly folded leg needs a wider bend
            float upper = _bodyPitch * 0.8f + part.Turn + pose.Upper;
            for (int i = 0; i < limb.V.Length; i++)
            {
                _rowTurn[i] = upper + pose.Bend * Smooth((limb.V[i] - from) / (to - from));
                _rowStretch[i] = limb.V[i] <= KneeRow ? pose.Shorten : 1f;
            }
        }

        // The head picture carries the neck: the bottom row moves with the body, the top turns with the head.
        private void TurnNeck()
        {
            GoatRig rig = _stage.Rig;
            float low = _bodyPitch + rig.Head.Turn + 0.12f * _run + 0.16f * SleepBlend;
            float high = HeadAngle();
            for (int i = 0; i < NeckLimb.V.Length; i++)
            {
                _rowTurn[i] = high + (low - high) * Smooth((NeckLimb.V[i] - rig.NeckTop) / (rig.NeckEnd - rig.NeckTop));
                _rowStretch[i] = 1f;
            }
        }

        private float HeadAngle()
        {
            float nod = (0.022f + 0.050f * _run) * (float)Math.Sin((1.0 + (1f - _run)) * _gait - 0.9) * (1f - PerchBlend);
            return _stage.Rig.Head.Turn + _headPitch + nod * (1f - _butt) - 0.16f * _rear + 0.62f * _butt;
        }

        // Walks along the bone from the joint in both directions; the result is in rig units around the joint.
        private PointF[] LayRows(Limb limb, GoatPart part)
        {
            _rowCenter[limb.PivotRow] = PointF.Empty;
            for (int i = limb.PivotRow + 1; i < limb.V.Length; i++) _rowCenter[i] = NextRow(limb, part, i - 1, i);
            for (int i = limb.PivotRow - 1; i >= 0; i--) _rowCenter[i] = NextRow(limb, part, i + 1, i);
            return _rowCenter;
        }

        private PointF NextRow(Limb limb, GoatPart part, int from, int to)
        {
            float dx = (limb.BoneX[to] - limb.BoneX[from]) * part.W;
            float dy = (limb.V[to] - limb.V[from]) * part.H * _rowStretch[Math.Max(from, to)];
            PointF step = Spin((_rowTurn[from] + _rowTurn[to]) * 0.5f, dx, dy);
            return new PointF(_rowCenter[from].X + step.X, _rowCenter[from].Y + step.Y);
        }

        // ---------------------------------------------------------------- drawing

        protected override void DrawMascot(
            Graphics g, int winX, int winY, int clipW, int clipH,
            RealmInfo realm, DragonVisualLoadout gear, float scale, int jointCount,
            float speed, bool forceEyesClosed, float comboHeat)
        {
            HeadRoom = 157f * scale;        // its horns stand high above the neck joint

            _fur = GoatFur.Clamp(gear.SkinCode);
            _style = GoatFur.Get(_fur).Style;
            GoatStageArt art = _assets.GetGoatArt(_star, _fur);
            GoatRig rig = _stage.Rig;
            float k = UnitPx * scale;
            PointF body = new PointF(_bodyX - winX, _bodyY - winY);
            float awake = 1f - PerchBlend;

            if (_evolveGlow > 0.01f)
                DrawEvolutionBurst(body.X, body.Y, 520f * k * (1.5f - 0.4f * _evolveGlow), _evolveGlow, realm);

            BeginMeshLayer(clipW, clipH);

            float wag = (0.07f + 0.10f * _run) * (float)Math.Sin(_animTime * 6.4) * awake
                      + 0.10f * (float)Math.Sin(_gait - 0.8) * _run + 0.03f * (float)Math.Sin(_animTime * 1.7);
            float breathing = 1f + (0.008f + 0.012f * PerchBlend) * (float)Math.Sin(_animTime * 1.9);
            bool eyesClosed = forceEyesClosed || SleepBlend > 0.45f || IsBlinking;
            Bitmap head = eyesClosed ? art.HeadAsleep : art.Head;
            int headSlot = eyesClosed ? 5 : 6;

            SortPieces(art.Armor != null);
            for (int i = 0; i < _order.Length; i++)
            {
                switch (_order[i])
                {
                    case Piece.Tail: DrawPart(art.Tail, 2, body, rig.Tail, wag, 1f, k, clipW, clipH); break;
                    case Piece.Body: DrawPart(art.Body, 3, body, rig.Body, 0f, breathing, k, clipW, clipH); break;
                    case Piece.Neck: DrawNeckAndHead(head, headSlot, winX, winY, k, clipW, clipH); break;
                    case Piece.Armor: if (art.Armor != null) DrawPart(art.Armor, 8, body, rig.Body, 0f, breathing, k, clipW, clipH); break;
                    case Piece.BackRight: DrawLeg(art, false, 1f, winX, winY, k, clipW, clipH); break;
                    case Piece.BackLeft: DrawLeg(art, false, -1f, winX, winY, k, clipW, clipH); break;
                    case Piece.FrontRight: DrawLeg(art, true, 1f, winX, winY, k, clipW, clipH); break;
                    default: DrawLeg(art, true, -1f, winX, winY, k, clipW, clipH); break;
                }
            }

            CompositeMeshLayer();
            if (GoatFur.Get(_fur).Thunder) DrawHornLightning(winX, winY, k, scale);

            RenderHdrVolumetricBreathAndParticles(g, winX, winY, clipW, clipH, gear.BreathCode, scale);
        }

        // Lightning runs along the horns and jumps between them: a storm every second and a half, a crackle in between.
        private void DrawHornLightning(int winX, int winY, float k, float scale)
        {
            float awake = 1f - SleepBlend;
            if (awake < 0.05f) return;
            TurnNeck();
            PointF[] rows = LayRows(NeckLimb, _stage.Rig.Head), ends = HornEnds[_star - 1], p = new PointF[ends.Length];
            for (int i = 0; i < p.Length; i++)
            {
                PointF at = HeadSpot(rows, ends[i], k);
                p[i] = new PointF(at.X - winX, at.Y - winY);
            }
            double round = _animTime * 0.66;
            float storm = 0.40f + 0.60f * (1f - Smooth((float)(round - Math.Floor(round)) / 0.45f));
            float power = storm * awake, bend = 26f * k, width = 1.5f * scale;
            Color core = Color.FromArgb(255, 255, 236), glow = Color.FromArgb(110, 176, 255), spark = Color.FromArgb(255, 236, 120);
            int[] path = { 0, 1, 2, 3, 1 };
            for (int i = 0; i + 1 < path.Length; i++)
            {
                PointF a = p[path[i]], b = p[path[i + 1]];
                if (Flicker(700 + i, 90) > (storm > 0.7f ? -0.6f : 0.1f)) AddBolt(a.X, a.Y, b.X, b.Y, bend, width, core, glow, power, 710 + i);
            }
            for (int i = 2; i < 4; i++)
            {
                float beat = power * (0.8f + 0.2f * Flicker(730 + i, 3));
                _lights.Add(LightBatch.Disc, p[i].X, p[i].Y, 200f * k, 200f * k, 0f, glow, 0.55f * beat);
                _lights.Add(LightBatch.Star, p[i].X, p[i].Y, 150f * k, 150f * k, 0.4f, spark, 0.95f * beat);
            }
            DrawLights();
        }

        private const float LegSpread = 44f;    // from the middle of the body to a leg, sideways
        private const float BodyLag = 0.050f;   // seconds the body turns after the head

        private enum Piece { Tail, Body, Neck, Armor, BackRight, BackLeft, FrontRight, FrontLeft }
        private readonly Piece[] _order = new Piece[8];
        private readonly float[] _near = new float[8];

        // From back to front: at rest the far legs, the body, the near legs and the neck; seen from the front the rump
        // lies behind and the head comes first. With armor on, the shoulder comes out from under the mane and the gold
        // lies on top of both.
        private void SortPieces(bool armored)
        {
            float side = _body.Cos, front = _body.Sin, flat = Math.Abs(side);
            for (int i = 0; i < _order.Length; i++)
            {
                Piece p = (Piece)i;
                float near;
                switch (p)
                {
                    case Piece.Tail: near = -flat - 60f * front; break;
                    case Piece.Body: near = 0f; break;
                    case Piece.Neck: near = (armored ? 1f : 64f) * flat + 90f * front; break;
                    case Piece.Armor: near = 64f * flat + 21f * front; break;
                    case Piece.BackRight: near = 61f * side - flat - 56f * front; break;
                    case Piece.BackLeft: near = -61f * side - flat - 56f * front; break;
                    case Piece.FrontRight: near = 61f * side + flat + 28f * front; break;
                    default: near = -61f * side + flat + 28f * front; break;
                }
                int at = i;
                for (; at > 0 && _near[at - 1] > near; at--)
                {
                    _near[at] = _near[at - 1];
                    _order[at] = _order[at - 1];
                }
                _near[at] = near;
                _order[at] = p;
            }
        }

        private void DrawLeg(GoatStageArt art, bool front, float side, int winX, int winY, float k, int clipW, int clipH)
        {
            bool far = _body.Nearness(side) < 0.5f;
            Bitmap picture = front ? (far ? art.LegFrontFar : art.LegFront) : (far ? art.LegBackFar : art.LegBack);
            Limb limb = front ? FrontLimb : BackLimb;
            GoatPart part;
            LegPose pose;
            GetLeg(front, side, out part, out pose);
            PointF anchor = LegAnchor(part, side, k);
            TurnLeg(limb, part, pose);
            for (int i = 0; i < limb.V.Length; i++) _rowWay[i] = _body;
            DrawRows(picture, front ? (far ? 1 : 7) : (far ? 0 : 4), limb, part, new PointF(anchor.X - winX, anchor.Y - winY), k, clipW, clipH);
        }

        private void DrawNeckAndHead(Bitmap art, int slot, int winX, int winY, float k, int clipW, int clipH)
        {
            TurnNeck();
            // The neck twists: its top looks where the head looks, its foot stays with the body.
            GoatRig rig = _stage.Rig;
            for (int i = 0; i < NeckLimb.V.Length; i++)
                _rowWay[i] = Heading.Of(_head.Angle + (_body.Angle - _head.Angle) * Smooth((NeckLimb.V[i] - rig.NeckTop) / (rig.NeckEnd - rig.NeckTop)));
            DrawRows(art, slot, NeckLimb, _stage.Rig.Head, new PointF(Jx[0] - winX, Jy[0] - winY), k, clipW, clipH);
        }

        // Draws a bending picture row by row, using the angles prepared by TurnLeg or TurnNeck.
        private void DrawRows(Bitmap art, int slot, Limb limb, GoatPart part, PointF anchor, float k, int clipW, int clipH)
        {
            PremulTextureBuffer tex = GetPicture(slot, art, part, k, _rowWay[0], _rowTurn[0]);
            PointF[] rows = LayRows(limb, part);
            if (_head.Sin != 0f || _body.Sin != 0f)
            {
                DrawSolidRows(tex, Relief.Of(art), limb, part, rows, anchor, k, clipW, clipH);
                return;
            }
            PointF left0 = PointF.Empty, middle0 = PointF.Empty, right0 = PointF.Empty;
            for (int i = 0; i < limb.V.Length; i++)
            {
                PointF l = Spin(_rowTurn[i], (limb.Left - limb.BoneX[i]) * part.W, 0f);
                PointF r = Spin(_rowTurn[i], (limb.Right - limb.BoneX[i]) * part.W, 0f);
                PointF left = Place(_body, anchor.X, anchor.Y, 0f, k, rows[i].X + l.X, rows[i].Y + l.Y, 0f);
                PointF right = Place(_body, anchor.X, anchor.Y, 0f, k, rows[i].X + r.X, rows[i].Y + r.Y, 0f);
                PointF middle = new PointF((left.X + right.X) * 0.5f, (left.Y + right.Y) * 0.5f);
                if (i > 0)
                {
                    float half = (limb.Left + limb.Right) * 0.5f;
                    DrawQuad(tex, left0, middle0, middle, left, limb.Left, half, limb.V[i - 1], limb.V[i], clipW, clipH);
                    DrawQuad(tex, middle0, right0, right, middle, half, limb.Right, limb.V[i - 1], limb.V[i], clipW, clipH);
                }
                left0 = left;
                middle0 = middle;
                right0 = right;
            }
        }

        // The same as a solid body, for the moment it turns around.
        private void DrawSolidRows(PremulTextureBuffer tex, Relief relief, Limb limb, GoatPart part, PointF[] rows, PointF anchor, float k, int clipW, int clipH)
        {
            const int columns = 15;
            int last = limb.V.Length - 1, steps = Math.Max(1, (SolidMost - 1) / last), count = last * steps + 1;
            for (int r = 0; r < count; r++)
            {
                int i = Math.Min(last, r / steps), j = Math.Min(last, i + 1);
                _sheetV[r] = limb.V[i] + (limb.V[j] - limb.V[i]) * (r % steps) / steps;
            }
            for (int r = 0; r < count; r++)
            {
                // Between two rows of the limb there are more of these, so the body keeps its outline.
                int i = Math.Min(last, r / steps), j = Math.Min(last, i + 1);
                float t = (r % steps) / (float)steps;
                Heading h = Heading.Of(_rowWay[i].Angle + (_rowWay[j].Angle - _rowWay[i].Angle) * t);
                _sheetSide[r] = new V3(-h.Sin, 0f, h.Cos);
                SpreadColumns(relief, r, count, columns, limb.Left, limb.Right);
                for (int c = 0; c < columns; c++)
                {
                    PointF p = Spin(_rowTurn[i], (_sheetU[r, c] - limb.BoneX[i]) * part.W, 0f), q = Spin(_rowTurn[j], (_sheetU[r, c] - limb.BoneX[j]) * part.W, 0f);
                    float forward = (rows[i].X + p.X + (rows[j].X + q.X - rows[i].X - p.X) * t) * k, down = (rows[i].Y + p.Y + (rows[j].Y + q.Y - rows[i].Y - p.Y) * t) * k;
                    _sheet[r, c] = new V3(anchor.X + forward * h.Cos, anchor.Y + down, forward * h.Sin);
                }
            }
            DrawSolid(tex, relief, count, columns, part.W * k, anchor, 1900f * k, clipW, clipH);
        }

        // A stiff part that sits on the body.
        private void DrawPart(Bitmap art, int slot, PointF body, GoatPart part, float turn, float stretchY, float k, int clipW, int clipH)
        {
            PointF at = Place(_body, body.X, body.Y, _bodyPitch, k, part.At.X, part.At.Y, 0f);
            float angle = _bodyPitch + part.Turn + turn;
            PremulTextureBuffer tex = GetPicture(slot, art, part, k, _body, angle);
            float x0 = -part.Pivot.X * part.W, x1 = (1f - part.Pivot.X) * part.W;
            float y0 = -part.Pivot.Y * part.H * stretchY, y1 = (1f - part.Pivot.Y) * part.H * stretchY;
            if (_body.Sin != 0f)
            {
                LaySolid(Relief.Of(art), TurnedFrame(at.X, at.Y, angle, _body, k), _body, x0, y0, x1 - x0, y1 - y0, 0f, 20);
                DrawSolid(tex, Relief.Of(art), 21, 21, part.W * k, at, 1900f * k, clipW, clipH);
                return;
            }
            DrawQuad(tex,
                Place(_body, at.X, at.Y, angle, k, x0, y0, 0f), Place(_body, at.X, at.Y, angle, k, x1, y0, 0f),
                Place(_body, at.X, at.Y, angle, k, x1, y1, 0f), Place(_body, at.X, at.Y, angle, k, x0, y1, 0f),
                0f, 1f, 0f, 1f, clipW, clipH);
        }

        // Rotates a rig offset, turns it with the goat and moves it to an anchor. aside: how far it lies to the right of the middle.
        private static PointF Place(Heading h, float anchorX, float anchorY, float angle, float k, float x, float y, float aside)
        {
            PointF p = Spin(angle, x, y);
            return new PointF(anchorX + k * (p.X * h.Cos - aside * h.Sin), anchorY + k * p.Y);
        }

        private static PointF Spin(float angle, float x, float y)
        {
            float cs = (float)Math.Cos(angle), sn = (float)Math.Sin(angle);
            return new PointF(x * cs - y * sn, x * sn + y * cs);
        }

        // Corners in picture order: top left, top right, bottom right, bottom left. u/v are 0..1.
        private void DrawQuad(PremulTextureBuffer tex, PointF a, PointF b, PointF c, PointF d,
            float u0, float u1, float v0, float v1, int clipW, int clipH)
        {
            float um = tex.Width - 1.001f, vm = tex.Height - 1.001f;
            u0 *= um; u1 *= um; v0 *= vm; v1 *= vm;
            RasterizeTexturedTri(a.X, a.Y, u0, v0, b.X, b.Y, u1, v0, c.X, c.Y, u1, v1, tex, clipW, clipH);
            RasterizeTexturedTri(a.X, a.Y, u0, v0, c.X, c.Y, u1, v1, d.X, d.Y, u0, v1, tex, clipW, clipH);
        }

        // A little more picture than there are pixels on screen: turned fur stays crisp.
        private const float Dense = 1.2f;

        // A part at its size on screen. As painted, the light is in the picture already; a coat from the shop is lit anew for
        // the way the part is turned, and what lives in it moves on.
        private PremulTextureBuffer GetPicture(int slot, Bitmap art, GoatPart part, float k, Heading way, float angle)
        {
            if (_fur == 0) return GetMip(slot, art, part.W * k, part.H * k);
            float cs = (float)Math.Cos(angle), sn = (float)Math.Sin(angle);
            SkinSurface s = GetSurface(16 * (_star * GoatFur.Count + _fur) + slot, art, part.W * k * Dense, part.H * k * Dense);
            s.Aim(way.Cos * cs, sn, -way.Cos * sn, cs);
            return s.Light(Target, _style, _animTime, 1f, UnitPx / Math.Max(0.4f * UnitPx, k * Dense), slot);
        }

        // Pre-shrunk copy close to the size on screen, so fur stays crisp without flickering.
        private PremulTextureBuffer GetMip(int slot, Bitmap art, float w, float h)
        {
            int lw = MipLevel(art.Width, w), lh = MipLevel(art.Height, h);
            int key = (slot << 16) | (lw << 8) | lh;
            PremulTextureBuffer buf;
            if (_mips.TryGetValue(key, out buf)) return buf;
            if (_mips.Count > 40) _mips.Clear();
            using (Bitmap small = ScaledSpriteCache.ResizeHq(art, MipSize(art.Width, lw), MipSize(art.Height, lh)))
                buf = new PremulTextureBuffer(small);
            _mips[key] = buf;
            return buf;
        }

        private static int MipLevel(int full, float wanted)
        {
            return Math.Max(0, Math.Min(16, (int)Math.Floor(4.0 * Math.Log(full / Math.Max(1.0, wanted), 2.0))));
        }

        private static int MipSize(int full, int level)
        {
            return Math.Max(8, (int)Math.Round(full * Math.Pow(2.0, -level / 4.0)));
        }


        private static float Ease(float dt, float rate)
        {
            return 1f - (float)Math.Exp(-dt * rate);
        }

        private static float Clamp(float v, float lo, float hi)
        {
            return Math.Max(lo, Math.Min(hi, v));
        }

        private static float Smooth(float t)
        {
            t = Clamp(t, 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
