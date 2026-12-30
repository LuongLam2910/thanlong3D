using System;
using System.Drawing;
using System.Threading;

namespace DesktopDragon3D
{
    // =========================================================================
    // NGỘ KHÔNG GROWTH TABLE (1 STAR -> 5 STARS)
    // =========================================================================
    internal sealed class WukongStage
    {
        public readonly int Star;
        public readonly long RequiredExp;   // inputs collected while it is the active mascot
        public readonly float Scale;        // body size of this star
        public readonly RealmInfo Look;     // name and colors, in the shape the rest of the UI already uses

        public WukongStage(int star, long requiredExp, float scale, string name, Color primary, Color glow)
        {
            Star = star;
            RequiredExp = requiredExp;
            Scale = scale;
            Look = new RealmInfo(star - 1, star, name, 0, primary, glow, PictureRenderer.BodyPoints);
        }
    }

    internal static class WukongCatalog
    {
        public const int MaxStar = 5;

        public static readonly WukongStage[] Stages = new WukongStage[]
        {
            new WukongStage(1, 0,     0.50f, "Thạch Hầu",           Color.FromArgb(226, 190, 140), Color.FromArgb(255, 222, 170)),
            new WukongStage(2, 1500,  0.62f, "Hành Giả",            Color.FromArgb(236, 178, 104), Color.FromArgb(255, 206, 130)),
            new WukongStage(3, 8000,  0.75f, "Mỹ Hầu Vương",        Color.FromArgb(255, 196, 78),  Color.FromArgb(255, 170, 70)),
            new WukongStage(4, 30000, 0.88f, "Tề Thiên Đại Thánh",  Color.FromArgb(255, 184, 66),  Color.FromArgb(255, 120, 60)),
            new WukongStage(5, 90000, 1.00f, "Huyền Giáp Đại Thánh", Color.FromArgb(255, 212, 88), Color.FromArgb(255, 104, 62))
        };

        public static WukongStage Get(int star)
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

    internal enum WukongMove { None = 0, Kick = 1, Jump = 2 }

    // =========================================================================
    // THE PICTURES OF ONE STAR, exactly as they were supplied: one standing (assets/wukong_idle_{star}.png) and 24 each of
    // running, kicking and jumping (assets/wukong_{run|kick|jump}_{star}.jpg with their _alpha.png, 6 x 4), all square, all
    // facing right. Kicking and jumping are read in the background when they are first wanted, and dropped again later.
    // =========================================================================
    internal sealed class WukongStageArt : IDisposable
    {
        public const int Frames = 24;
        private const int PerRow = 6;
        private const int MovesRest = 60000;            // milliseconds nobody asked for a kick or a jump

        public readonly Bitmap Standing;
        public readonly Bitmap[] Running;

        public int LastUsed;    // Environment.TickCount

        private readonly int _star;
        private readonly object _gate = new object();   // the pictures below come from another thread
        private Bitmap[][] _moves;
        private bool _loading, _gone;
        private int _movesUsed;

        public WukongStageArt(int star)
        {
            _star = star;
            Standing = AssetLoader.LoadPng("wukong_idle_" + star + ".png");
            Running = PictureSheet.Load("wukong_run_" + star, PerRow, Frames);
        }

        // The pictures of a move, or null while they are still being read. For the thread of the windows.
        public Bitmap[] GetMove(WukongMove move)
        {
            _movesUsed = Environment.TickCount;
            lock (_gate)
            {
                if (_moves != null) return _moves[move == WukongMove.Kick ? 0 : 1];
                if (_loading) return null;
                _loading = true;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap[] kick = null, jump = null;
                try
                {
                    kick = PictureSheet.Load("wukong_kick_" + _star, PerRow, Frames);
                    jump = PictureSheet.Load("wukong_jump_" + _star, PerRow, Frames);
                }
                catch { PictureSheet.Dispose(kick); return; }   // it goes on without them
                lock (_gate)
                {
                    if (!_gone) { _moves = new Bitmap[][] { kick, jump }; _loading = false; return; }
                }
                PictureSheet.Dispose(kick);
                PictureSheet.Dispose(jump);
            });
            return null;
        }

        public bool HasMoves { get { lock (_gate) return _moves != null; } }

        public void DropUnusedMoves()
        {
            if (HasMoves && unchecked(Environment.TickCount - _movesUsed) > MovesRest) DropMoves();
        }

        private void DropMoves()
        {
            lock (_gate)
            {
                if (_moves == null) return;
                foreach (Bitmap[] move in _moves) PictureSheet.Dispose(move);
                _moves = null;
            }
        }

        // The standing picture without the empty space around it, for cards and lists.
        public static Bitmap MakePortrait(int star)
        {
            RectangleF part = star >= 5 ? new RectangleF(0.0f, 0.005f, 0.955f, 0.955f) : new RectangleF(0.09f, 0.150f, 0.815f, 0.815f);
            return PictureSheet.CutOut("wukong_idle_" + star + ".png", part, 360);
        }

        // Only the face, for tiny round pictures.
        public static Bitmap MakeFace(int star)
        {
            PointF mouth = WukongRenderer.StandingMouth(star);
            return PictureSheet.CutOut("wukong_idle_" + star + ".png", new RectangleF(mouth.X - 0.17f, mouth.Y - 0.18f, 0.28f, 0.28f), 200);
        }

        public void Dispose()
        {
            lock (_gate) _gone = true;
            DropMoves();
            Standing.Dispose();
            PictureSheet.Dispose(Running);
        }
    }

    // =========================================================================
    // NGỘ KHÔNG RENDERER: runs on two legs, kicks when it breathes fire or throws a skill, and jumps for a shield, for a
    // new star and when it leaves its nest. Everything else is in PictureRenderer.
    // =========================================================================
    internal sealed class WukongRenderer : PictureRenderer
    {
        private const float Side = 576f;                // of the supplied pictures: the numbers below count in their pixels
        private const float RunSeconds = 0.030f, KickSeconds = 0.030f, JumpSeconds = 0.040f;    // for each picture
        private const int KickFrom = 5;                 // the skill is thrown at once, so the foot has to come up quickly
        private const float WantedFor = 0.6f;           // a move that cannot start within this time is left out
        private const int StandingSlot = WukongStageArt.Frames, KickSlot = StandingSlot + 1, JumpSlot = KickSlot + WukongStageArt.Frames;

        // What is not empty in the pictures: stars 1 to 4, then star 5 with its long feathers.
        private static readonly RectangleF[] StandingBox = new RectangleF[] { RectangleF.FromLTRB(0.300f, 0.158f, 0.698f, 0.958f), RectangleF.FromLTRB(0.203f, 0.011f, 0.696f, 0.956f) };
        private static readonly RectangleF[] RunningBox = new RectangleF[] { RectangleF.FromLTRB(0.085f, 0.097f, 0.769f, 0.962f), RectangleF.FromLTRB(0.106f, 0.139f, 0.743f, 0.960f) };
        private static readonly RectangleF[] KickBox = new RectangleF[] { RectangleF.FromLTRB(0.058f, 0.054f, 0.965f, 0.960f), RectangleF.FromLTRB(0.078f, 0.097f, 0.943f, 0.958f) };
        private static readonly RectangleF[] JumpBox = new RectangleF[] { RectangleF.FromLTRB(0.085f, 0.045f, 0.779f, 0.962f), RectangleF.FromLTRB(0.106f, 0.089f, 0.752f, 0.960f) };

        // The mouth of each star, standing and in the running picture number 9, and how far the head is from there in all
        // the others (x and y, stars 1 to 4; a little less for star 5).
        private static readonly Point[] StandMouth = new Point[] { new Point(307, 160), new Point(307, 151), new Point(297, 157), new Point(299, 152), new Point(313, 192) };
        private static readonly Point[] RunMouth = new Point[] { new Point(349, 188), new Point(349, 188), new Point(352, 190), new Point(351, 189), new Point(342, 220) };
        private static readonly int[] RunHead = new int[] { 3, 7, 6, 14, 9, 21, 10, 25, 10, 26, 9, 23, 7, 17, 4, 10, 1, 4, 0, 0, 0, -1, 1, 2 };     // the second step is like the first
        private static readonly int[] KickHead = new int[]
        {
            -14, 2, -7, 12, 0, 23, 3, 31, 6, 30, 5, 23, 2, 14, -5, 6, -19, -5, -33, -7, -42, -8, -47, -6,
            -48, -5, -43, -5, -32, -2, -19, 1, -10, 8, 0, 15, 10, 24, 17, 30, 19, 32, 11, 24, -1, 13, -14, 2
        };
        private static readonly int[] JumpHead = new int[]
        {
            -14, 2, 5, 19, 22, 38, 34, 52, 29, 42, 12, 15, 2, -6, -3, -20, -2, -26, 2, -30, 7, -32, 11, -33,
            13, -32, 13, -29, 11, -23, 8, -16, 5, -9, 2, -1, 3, 11, 19, 35, 27, 52, 20, 40, 3, 20, -14, 2
        };

        private WukongMove _move, _wanted;
        private float _moveClock, _wantedLeft;
        private bool _burning, _rested, _movesKept;
        private PkFighter _followed;
        private int _castsSeen;

        public WukongRenderer(DragonAssetBundle assets) : base(assets) { }

        public override MascotKind Kind { get { return MascotKind.Wukong; } }
        protected override int MaxStar { get { return WukongCatalog.MaxStar; } }
        protected override float JointY { get { return 0.52f; } }
        protected override float GroundY { get { return 0.951f; } }
        protected override float StandingMiddle { get { return _star == 5 ? 0.47f : 0.49f; } }
        protected override float TopY { get { return StandingBox[Shape].Top; } }
        protected override RectangleF FlightArea { get { return RectangleF.FromLTRB(0.13f, _star == 5 ? 0.05f : 0.10f, 0.80f, 0.956f); } }
        protected override int MipsKept { get { return 80; } }

        private int Shape { get { return _star == 5 ? 1 : 0; } }
        private int RunFrame { get { return (int)(_clock / RunSeconds) % WukongStageArt.Frames; } }
        private int MoveFrame { get { return Math.Min(WukongStageArt.Frames - 1, (int)(_moveClock / MoveSeconds)); } }
        private float MoveSeconds { get { return _move == WukongMove.Kick ? KickSeconds : JumpSeconds; } }

        // The feet keep to the ground: one round of 24 pictures covers about the width of a picture.
        protected override float Pace(float moving, float speed, float side)
        {
            if (moving < 40f) return speed >= 140f ? 1f : 0.75f;    // on the spot, on the stage of the shop
            float stride = (_star == 5 ? 544f : 572f) / Side * side;
            return Math.Max(0.75f, Math.Min(1.9f, moving * RunSeconds * WukongStageArt.Frames / stride));
        }

        public static PointF StandingMouth(int star)
        {
            Point p = StandMouth[star - 1];
            return new PointF(p.X / Side, p.Y / Side);
        }

        protected override PointF MouthPlace
        {
            get
            {
                if (_move == WukongMove.None && !_running) return StandingMouth(_star);
                int[] head = _move == WukongMove.Kick ? KickHead : _move == WukongMove.Jump ? JumpHead : RunHead;
                int i = _move == WukongMove.None ? RunFrame % 12 : MoveFrame;
                float k = _star == 5 ? 0.9f : 1f;
                Point p = RunMouth[_star - 1];
                return new PointF((p.X + head[2 * i] * k) / Side, (p.Y + head[2 * i + 1] * k) / Side);
            }
        }

        // ---------------------------------------------------------------- moves

        public override void ResetPose(float x, float y)
        {
            base.ResetPose(x, y);
            _move = _wanted = WukongMove.None;
            _burning = _rested = false;
        }

        public override void PlayEvolution(float scale)
        {
            base.PlayEvolution(scale);
            Want(WukongMove.Jump);
        }

        public override void FollowFighter(PkFighter f)
        {
            if (f == null) { _followed = null; return; }
            _assets.GetWukongArt(_star).GetMove(WukongMove.Kick);       // so that they are there when the first skill is thrown
            if (f != _followed) { _followed = f; _castsSeen = f.Casts; }
            if (f.Casts == _castsSeen) return;
            _castsSeen = f.Casts;
            Want(f.Skill(f.LastCast).Shape == SkillShape.Aura ? WukongMove.Jump : WukongMove.Kick);
        }

        private void Want(WukongMove move)
        {
            // A kick that has not struck yet serves for both.
            if (move == WukongMove.Kick && _move == move && _moveClock < 12 * KickSeconds) return;
            _wanted = move;
            _wantedLeft = WantedFor;
        }

        public override void StepKinematics(
            float dt, float headX, float headY, float headAng,
            float scale, int jointCount, float speed, int whiskerCode, PointF perch, RealmInfo realm)
        {
            StepMoves(dt);
            base.StepKinematics(dt, headX, headY, headAng, scale, jointCount, speed, whiskerCode, perch, realm);
        }

        private void StepMoves(float dt)
        {
            bool burning = _muzzleFlashHeat > 0.9f;
            if (burning && !_burning) Want(WukongMove.Kick);
            _burning = burning || _burning && _muzzleFlashHeat > 0.05f;

            if (PerchBlend > 0.9f) _rested = true;
            else if (_rested && PerchBlend < 0.5f) { _rested = false; Want(WukongMove.Jump); }

            if (_move != WukongMove.None)
            {
                _moveClock += dt;
                if (_moveClock >= WukongStageArt.Frames * MoveSeconds || PerchBlend >= 0.5f) _move = WukongMove.None;
            }
            if (_wanted == WukongMove.None) return;
            _wantedLeft -= dt;
            if (PerchBlend >= 0.5f || _wantedLeft <= 0f) { _wanted = WukongMove.None; return; }
            if (_assets.GetWukongArt(_star).GetMove(_wanted) == null) return;
            _move = _wanted;
            _moveClock = _move == WukongMove.Kick ? KickFrom * KickSeconds : 0f;
            _wanted = WukongMove.None;
        }

        protected override Bitmap PickPicture(out int slot, out RectangleF box)
        {
            WukongStageArt art = _assets.GetWukongArt(_star);
            Bitmap[] move = _move != WukongMove.None ? art.GetMove(_move) : null;
            if (move != null)
            {
                _movesKept = true;
                slot = (_move == WukongMove.Kick ? KickSlot : JumpSlot) + MoveFrame;
                box = (_move == WukongMove.Kick ? KickBox : JumpBox)[Shape];
                return move[MoveFrame];
            }
            if (_movesKept && !art.HasMoves) { _movesKept = false; ForgetFrom(KickSlot); }
            slot = _running ? RunFrame : StandingSlot;
            box = (_running ? RunningBox : StandingBox)[Shape];
            return _running ? art.Running[slot] : art.Standing;
        }
    }
}
