using System;
using System.Drawing;
using System.Threading;

namespace DesktopDragon3D
{
    // =========================================================================
    // PIKACHU GROWTH TABLE (1 STAR -> 5 STARS)
    // =========================================================================
    internal sealed class PikachuStage
    {
        public readonly int Star;
        public readonly long RequiredExp;
        public readonly float Scale;
        public readonly RealmInfo Look;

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
            new PikachuStage(1, 0, 0.50f, "Pikachu Điện Quang",
                Color.FromArgb(255, 222, 95),  Color.FromArgb(255, 240, 160)),
            new PikachuStage(2, 1500, 0.62f, "Pikachu Mega Lucario",
                Color.FromArgb(75, 190, 255),  Color.FromArgb(255, 110, 125)),
            new PikachuStage(3, 8000, 0.75f, "Pikachu Mega Charizard Y",
                Color.FromArgb(255, 145, 55),  Color.FromArgb(65, 215, 195)),
            new PikachuStage(4, 30000, 0.88f, "Pikachu Mega Rayquaza",
                Color.FromArgb(60, 220, 130),  Color.FromArgb(255, 222, 95)),
            new PikachuStage(5, 90000, 1.00f, "Pikachu Lục Đạo",
                Color.FromArgb(255, 210, 55),  Color.FromArgb(255, 120, 35))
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

        public static float Progress01(long exp)
        {
            int star = StarForExp(exp);
            if (star >= MaxStar) return 1f;
            long from = Get(star).RequiredExp, to = Get(star + 1).RequiredExp;
            return Math.Max(0f, Math.Min(1f, (float)(exp - from) / (float)(to - from)));
        }

        public static float ScaleForExp(long exp)
        {
            int star = StarForExp(exp);
            if (star >= MaxStar) return Get(star).Scale;
            float a = Get(star).Scale, b = Get(star + 1).Scale;
            return a + (b - a) * 0.55f * Progress01(exp);
        }
    }

    internal enum PikachuClip { Fly = 0, Sleep = 1, Thunder = 2, Idle = 3 }

    // =========================================================================
    // THE MOVEMENTS OF ONE STAR, exactly as they were supplied (Charizard_Anime_2_5D/webp), as sheets in
    // assets/pikachu_{fly|sleep|thunder|idle}_{star}.jpg with their _alpha.png. Flying is read at once, the others in the
    // background when they are first wanted. Only star 1 has pictures of standing (idle).
    // =========================================================================
    internal sealed class PikachuStageArt : IDisposable
    {
        private static readonly string[] Names = new string[] { "fly", "sleep", "thunder", "idle" };
        private static readonly int[] PerRow = new int[] { 8, 8, 6, 6 }, Rows = new int[] { 6, 4, 4, 6 };
        private const int Rest = 60000;                 // milliseconds nobody asked for a movement

        public int LastUsed;    // Environment.TickCount

        private readonly int _star;
        private readonly object _gate = new object();   // the pictures come from another thread
        private readonly Bitmap[][] _clips = new Bitmap[4][];
        private readonly bool[] _loading = new bool[4];
        private readonly int[] _used = new int[4];
        private bool _gone;

        public PikachuStageArt(int star)
        {
            _star = star;
            _clips[0] = Read(PikachuClip.Fly);
        }

        public static int Count(PikachuClip clip) { return PerRow[(int)clip] * Rows[(int)clip]; }

        private Bitmap[] Read(PikachuClip clip)
        {
            int i = (int)clip;
            return PictureSheet.Load("pikachu_" + Names[i] + "_" + _star, PerRow[i], Count(clip), Rows[i]);
        }

        // The pictures of a movement, or null while they are still being read. For the thread of the windows.
        public Bitmap[] Get(PikachuClip clip)
        {
            int i = (int)clip;
            _used[i] = Environment.TickCount;
            lock (_gate)
            {
                if (_clips[i] != null) return _clips[i];
                if (_loading[i]) return null;
                _loading[i] = true;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap[] read;
                try { read = Read(clip); }
                catch { return; }       // it goes on without them
                lock (_gate)
                {
                    if (!_gone) { _clips[i] = read; _loading[i] = false; return; }
                }
                PictureSheet.Dispose(read);
            });
            return null;
        }

        public void DropUnused()
        {
            lock (_gate)
                for (int i = 1; i < _clips.Length; i++)
                {
                    if (_clips[i] == null || unchecked(Environment.TickCount - _used[i]) < Rest) continue;
                    PictureSheet.Dispose(_clips[i]);
                    _clips[i] = null;
                }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                _gone = true;
                for (int i = 0; i < _clips.Length; i++) { PictureSheet.Dispose(_clips[i]); _clips[i] = null; }
            }
        }
    }

    // =========================================================================
    // PIKACHU RENDERER: flies when it moves, sleeps in its nest and throws lightning when it breathes fire or casts a
    // skill. Star 1 gets off and stands when it stays in one place. Everything else is in PictureRenderer.
    // =========================================================================
    internal sealed class PikachuRenderer : PictureRenderer
    {
        private const float Side = 512f;                // the supplied pictures were this high; the numbers below count in their pixels
        private static readonly float[] Seconds = new float[] { 0.030f, 0.100f, 0.070f, 0.080f };    // for each picture
        // Which of the lightning pictures are shown. In 9 to 19 a bolt that goes straight ahead is part of the picture; they
        // are left out, because the bolts drawn here go where they are aimed.
        private static readonly int[] Strike = new int[] { 6, 7, 8, 8, 7, 20, 21, 22, 23 }, Charge = new int[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
        private const int StrikeLoop = 5;               // the first ones are repeated as long as it goes on
        private const float WantedFor = 0.6f;           // lightning that cannot start within this time is left out
        private const float StandAfter = 0.7f;          // seconds without moving

        // What is not empty in the pictures of all stars.
        private static readonly RectangleF[] Boxes = new RectangleF[]
        {
            RectangleF.FromLTRB(0.030f, 0.070f, 0.960f, 0.810f), RectangleF.FromLTRB(0.030f, 0.360f, 0.965f, 0.845f),
            RectangleF.FromLTRB(0.045f, 0.050f, 0.960f, 0.835f), RectangleF.FromLTRB(0.030f, 0.070f, 0.655f, 0.835f)
        };

        // Where the mouth is (x and y): in every fourth picture of flying and in every one of the lightning, for each star.
        private static readonly short[][] FlyMouth = new short[][]
        {
            new short[] { 278, 135, 284, 147, 287, 153, 285, 147, 281, 137, 279, 131, 279, 136, 279, 144, 276, 146, 272, 139, 270, 130, 272, 127 },
            new short[] { 278, 158, 283, 170, 284, 176, 282, 170, 280, 160, 278, 155, 278, 159, 278, 167, 275, 169, 272, 163, 271, 153, 273, 150 },
            new short[] { 310, 211, 315, 216, 318, 212, 319, 203, 318, 193, 315, 187, 311, 185, 306, 186, 303, 187, 302, 189, 303, 194, 306, 202 },
            new short[] { 277, 161, 282, 173, 284, 178, 282, 172, 279, 162, 277, 157, 277, 161, 277, 169, 275, 172, 271, 165, 270, 155, 272, 153 },
            new short[] { 280, 156, 285, 168, 286, 174, 285, 168, 282, 158, 280, 153, 280, 157, 280, 165, 278, 168, 274, 161, 272, 151, 274, 148 }
        };
        private static readonly short[][] ThunderMouth = new short[][]
        {
            new short[] { 266, 221, 266, 220, 267, 219, 267, 216, 267, 213, 267, 209, 268, 207, 268, 205, 268, 205, 271, 215, 303, 231, 315, 233, 314, 233, 313, 233, 315, 232, 313, 233, 314, 233, 315, 232, 309, 232, 279, 223, 266, 220, 266, 221, 266, 221, 266, 221 },
            new short[] { 288, 250, 287, 249, 287, 247, 286, 244, 285, 241, 283, 238, 282, 235, 281, 233, 281, 233, 288, 244, 309, 262, 316, 265, 315, 265, 315, 265, 316, 264, 315, 265, 315, 265, 316, 265, 312, 264, 295, 254, 288, 250, 288, 250, 288, 250, 288, 250 },
            new short[] { 292, 226, 291, 225, 290, 223, 288, 220, 285, 217, 283, 213, 281, 210, 279, 208, 279, 208, 290, 220, 315, 239, 323, 242, 322, 242, 322, 242, 323, 241, 322, 242, 322, 242, 323, 242, 319, 241, 300, 230, 292, 226, 292, 226, 292, 226, 292, 226 },
            new short[] { 288, 245, 287, 244, 286, 242, 285, 239, 283, 236, 281, 233, 280, 230, 278, 228, 279, 228, 287, 239, 310, 258, 318, 260, 317, 260, 317, 261, 318, 260, 317, 261, 317, 260, 318, 260, 314, 260, 296, 249, 288, 245, 288, 245, 288, 245, 288, 245 },
            new short[] { 293, 240, 293, 239, 292, 237, 290, 234, 289, 230, 287, 227, 285, 224, 284, 222, 284, 222, 292, 234, 315, 253, 323, 256, 322, 256, 321, 256, 323, 256, 321, 256, 322, 256, 323, 256, 319, 255, 301, 244, 293, 240, 293, 240, 293, 240, 293, 240 }
        };

        private PikachuClip _clip = PikachuClip.Fly;
        private float _clipClock, _wantedLeft, _still;
        private bool _burning, _gather, _wantGather, _volleys;
        private PkFighter _followed;
        private int _castsSeen;

        public PikachuRenderer(DragonAssetBundle assets) : base(assets) { }

        public override MascotKind Kind { get { return MascotKind.Pikachu; } }
        protected override int MaxStar { get { return PikachuCatalog.MaxStar; } }
        protected override float JointY { get { return 0.50f; } }
        protected override float GroundY { get { return 0.816f; } }
        protected override float StandingMiddle { get { return 0.40f; } }       // of the sleeping one
        protected override float TopY { get { return 0.080f; } }
        protected override RectangleF FlightArea { get { return Boxes[0]; } }
        protected override Color? LightningOf(int breathCode) { return Volt.ColourOf(_star, breathCode); }
        protected override bool BubblesInPicture { get { return true; } }
        protected override int MipsKept { get { return 150; } }
        public override float RestingHeight { get { return (GroundY - 0.40f) * FramePx; } }

        private int Frame
        {
            get
            {
                int count = PikachuStageArt.Count(_clip), i = (int)(_clipClock / Seconds[(int)_clip]);
                if (_clip != PikachuClip.Thunder) return i % count;
                int[] shown = _gather ? Charge : Strike;
                return shown[Math.Min(shown.Length - 1, i)];
            }
        }

        protected override PointF MouthPlace
        {
            get
            {
                if (_clip == PikachuClip.Sleep) return new PointF(0.65f, 0.70f);
                if (_clip == PikachuClip.Idle) return new PointF(0.52f, 0.43f);
                short[] at = (_clip == PikachuClip.Fly ? FlyMouth : ThunderMouth)[_star - 1];
                int i = _clip == PikachuClip.Fly ? Frame / 4 : Frame;
                return new PointF(at[2 * i] / Side, at[2 * i + 1] / Side);
            }
        }

        // ---------------------------------------------------------------- which movement

        public override void ResetPose(float x, float y)
        {
            base.ResetPose(x, y);
            _clip = PikachuClip.Fly;
            _clipClock = _wantedLeft = _still = 0f;
            _burning = false;
        }

        public override void FollowFighter(PkFighter f)
        {
            _volleys = f != null && f.VolleysLeft > 0;
            if (f == null) { _followed = null; return; }
            _assets.GetPikachuArt(_star).Get(PikachuClip.Thunder);      // so that it is there when the first skill is thrown
            if (f != _followed) { _followed = f; _castsSeen = f.Casts; }
            if (f.Casts == _castsSeen) return;
            _castsSeen = f.Casts;
            SkillShape shape = f.Skill(f.LastCast).Shape;
            if (shape != SkillShape.Dash) Want(shape == SkillShape.Aura);   // it dashes on its wings
        }

        // gather: it only charges itself, nothing is thrown.
        private void Want(bool gather)
        {
            _wantGather = gather;
            _wantedLeft = WantedFor;
        }

        public override void StepKinematics(
            float dt, float headX, float headY, float headAng,
            float scale, int jointCount, float speed, int whiskerCode, PointF perch, RealmInfo realm)
        {
            StepClip(dt);
            base.StepKinematics(dt, headX, headY, headAng, scale, jointCount, speed, whiskerCode, perch, realm);
        }

        private void StepClip(float dt)
        {
            PikachuStageArt art = _assets.GetPikachuArt(_star);
            _clipClock += dt;
            _still = _running ? 0f : _still + dt;

            bool burning = _muzzleFlashHeat > 0.9f;
            if (burning && !_burning) Want(false);
            _burning = burning || _burning && _muzzleFlashHeat > 0.05f;

            bool rests = PerchBlend >= 0.5f;
            if (_clip == PikachuClip.Thunder && !rests)
            {
                float each = Seconds[(int)PikachuClip.Thunder];
                // As long as the fire or a row of bolts goes on, so does the lightning.
                if ((burning || _volleys) && !_gather && _clipClock >= StrikeLoop * each) _clipClock -= StrikeLoop * each;
                if (_clipClock >= (_gather ? Charge : Strike).Length * each) Show(PikachuClip.Fly);
            }
            if (_wantedLeft > 0f)
            {
                _wantedLeft -= dt;
                if (rests) _wantedLeft = 0f;
                else if (art.Get(PikachuClip.Thunder) != null)
                {
                    _wantedLeft = 0f;
                    _gather = _wantGather;
                    Show(PikachuClip.Thunder);
                }
            }
            if (_clip == PikachuClip.Thunder && !rests) return;

            PikachuClip next = rests ? PikachuClip.Sleep : _star == 1 && _still > StandAfter ? PikachuClip.Idle : PikachuClip.Fly;
            if (next != _clip && art.Get(next) != null) Show(next);
            else if (_clip == PikachuClip.Idle && _star != 1) Show(PikachuClip.Fly);
        }

        private void Show(PikachuClip clip)
        {
            _clip = clip;
            _clipClock = 0f;
        }

        protected override Bitmap PickPicture(out int slot, out RectangleF box)
        {
            PikachuStageArt art = _assets.GetPikachuArt(_star);
            Bitmap[] pictures = art.Get(_clip);
            if (pictures == null)
            {
                // Another star was picked, or the pictures have been dropped: it flies until they are there.
                Show(PikachuClip.Fly);
                pictures = art.Get(PikachuClip.Fly);
            }
            slot = (int)_clip * 64 + Frame;
            box = Boxes[(int)_clip];
            return pictures[Frame];
        }
    }
}
