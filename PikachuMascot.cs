using System;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // PIKACHU GROWTH TABLE (1 STAR -> 5 STARS)
    // =========================================================================
    internal sealed class PikachuStage
    {
        public readonly int Star;
        public readonly long RequiredExp;   // inputs collected while it is the active mascot
        public readonly float Scale;        // body size of this star
        public readonly RealmInfo Look;     // name and colors, in the shape the rest of the UI already uses

        public PikachuStage(int star, long requiredExp, float scale, string name, Color primary, Color glow)
        {
            Star = star;
            RequiredExp = requiredExp;
            Scale = scale;
            Look = new RealmInfo(star - 1, star, name, 0, primary, glow, PikachuRenderer.BodyPoints);
        }
    }

    internal static class PikachuCatalog
    {
        public const int MaxStar = 5;

        public static readonly PikachuStage[] Stages = new PikachuStage[]
        {
            new PikachuStage(1, 0,     0.50f, "Pikachu Nhí",         Color.FromArgb(255, 222, 95),  Color.FromArgb(255, 240, 160)),
            new PikachuStage(2, 1500,  0.62f, "Pikachu Tinh Nghịch", Color.FromArgb(255, 214, 70),  Color.FromArgb(255, 236, 140)),
            new PikachuStage(3, 8000,  0.75f, "Pikachu Dũng Mãnh",   Color.FromArgb(255, 204, 50),  Color.FromArgb(255, 176, 70)),
            new PikachuStage(4, 30000, 0.88f, "Pikachu Vòng Ngọc",   Color.FromArgb(255, 206, 60),  Color.FromArgb(110, 200, 255)),
            new PikachuStage(5, 90000, 1.00f, "Pikachu Vương Miện",  Color.FromArgb(255, 224, 95),  Color.FromArgb(255, 190, 60))
        };

        public static PikachuStage Get(int star)
        {
            return Stages[Math.Max(1, Math.Min(MaxStar, star)) - 1];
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
            long from = Get(star).RequiredExp, to = Get(star + 1).RequiredExp;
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
    // THE PICTURES OF ONE STAR, exactly as they were supplied: one standing (assets/pikachu_idle_{star}.png) and sixteen
    // running (assets/pikachu_run_{star}.jpg with its _alpha.png, 4 x 4), all square, all facing right.
    // =========================================================================
    internal sealed class PikachuStageArt : IDisposable
    {
        public const int Frames = 16;

        public readonly Bitmap Standing;
        public readonly Bitmap[] Running;

        public int LastUsed;    // Environment.TickCount

        public PikachuStageArt(int star)
        {
            Standing = AssetLoader.LoadPng("pikachu_idle_" + star + ".png");
            Running = PictureSheet.Load("pikachu_run_" + star, 4, Frames);
        }

        // The standing picture without the empty space around it, for cards and lists.
        public static Bitmap MakePortrait(int star)
        {
            return PictureSheet.CutOut("pikachu_idle_" + star + ".png", new RectangleF(0.098f, 0.214f, 0.645f, 0.645f), 360);
        }

        public void Dispose()
        {
            Standing.Dispose();
            PictureSheet.Dispose(Running);
        }
    }

    // =========================================================================
    // PIKACHU RENDERER: runs on all fours. Everything else is in PictureRenderer.
    // =========================================================================
    internal sealed class PikachuRenderer : PictureRenderer
    {
        private const float FrameSeconds = 0.030f;      // one round of sixteen takes 480 ms

        // What is not empty in the standing and in the running pictures of all stars.
        private static readonly RectangleF StandingBox = RectangleF.FromLTRB(0.095f, 0.225f, 0.74f, 0.845f);
        private static readonly RectangleF RunningBox = RectangleF.FromLTRB(0.045f, 0.355f, 0.95f, 0.845f);

        // Where fire comes out; the running head moves a little from picture to picture.
        private static readonly PointF StandingMouth = new PointF(0.585f, 0.532f);
        private static readonly PointF[] RunningMouth = new PointF[]
        {
            new PointF(0.770f, 0.621f), new PointF(0.768f, 0.622f), new PointF(0.759f, 0.630f), new PointF(0.753f, 0.640f),
            new PointF(0.751f, 0.644f), new PointF(0.756f, 0.641f), new PointF(0.764f, 0.633f), new PointF(0.771f, 0.625f),
            new PointF(0.770f, 0.621f), new PointF(0.762f, 0.624f), new PointF(0.751f, 0.632f), new PointF(0.743f, 0.641f),
            new PointF(0.740f, 0.646f), new PointF(0.746f, 0.645f), new PointF(0.756f, 0.638f), new PointF(0.766f, 0.628f)
        };

        public PikachuRenderer(DragonAssetBundle assets) : base(assets) { }

        public override MascotKind Kind { get { return MascotKind.Pikachu; } }
        protected override int MaxStar { get { return PikachuCatalog.MaxStar; } }
        protected override float JointY { get { return 0.56f; } }
        protected override float GroundY { get { return 0.825f; } }
        protected override float StandingMiddle { get { return 0.524f; } }
        protected override float TopY { get { return StandingBox.Top; } }
        protected override RectangleF FlightArea { get { return RectangleF.FromLTRB(RunningBox.Left, StandingBox.Top, RunningBox.Right, RunningBox.Bottom); } }
        protected override PointF MouthPlace { get { return _running ? RunningMouth[Frame] : StandingMouth; } }
        protected override int MipsKept { get { return 36; } }

        private int Frame { get { return (int)(_clock / FrameSeconds) % PikachuStageArt.Frames; } }

        protected override Bitmap PickPicture(out int slot, out RectangleF box)
        {
            PikachuStageArt art = _assets.GetPikachuArt(_star);
            slot = _running ? Frame : PikachuStageArt.Frames;
            box = _running ? RunningBox : StandingBox;
            return _running ? art.Running[slot] : art.Standing;
        }
    }
}
