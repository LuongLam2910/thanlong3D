using System;
using System.Drawing;

namespace DesktopDragon3D
{
    internal enum SkillShape
    {
        Bolt,       // cầu lửa bay thẳng từ miệng về phía con trỏ, có thể bắn nhiều viên và nhiều đợt
        Blast,      // giáng xuống chỗ con trỏ (Range = 0: nổ quanh chính mình)
        Dash,       // linh thú lao về phía con trỏ, húc ai trên đường thì người đó dính đòn
        Aura,       // chỉ tác dụng lên bản thân: hồi máu, tạo khiên, tăng tốc
        Net,        // ném lưới tới chỗ con trỏ, chạm ai hoặc tới nơi thì bung rộng ra
        Beam,       // luồng lửa dài phun liên tục từ miệng, trong lúc phun đứng yên và chỉ xoay chậm được
        Fork,       // một tia bay thẳng; bấm chiêu lần nữa, trúng ai hoặc hết tầm thì tách thành hai tia vuông góc sang hai bên
        Orbit,      // các ngôi sao xoay quanh mình, sao chạm ai thì người đó mất máu
        Lock,       // chọn một người, đứng yên ngắm, rồi bắn luồng sức mạnh bay đuổi theo đúng người đó
        Trail,      // bấm để bật, bấm lần nữa để tắt: chạy tới đâu để lại vệt lửa tới đó, tốn mana theo giây
        Lap,        // tự chạy một vòng quanh chỗ con trỏ, vừa chạy vừa thả xích; vòng khép lại thì ai ở trong bị trói
        Mirror,     // trong chốc lát, chiêu nào bay trúng mình thì dội ngược về người tung
        Herd,       // phân thân thành nhiều đợt, mỗi đợt nhiều con dàn hàng ngang húc về phía con trỏ
        Combo,      // một phím bấm nhiều lần, mỗi lần một cú đánh khác nhau: xem Steps
        Swing,      // một cú của Combo: giáng xuống một vùng trên đất, ai ở phần mạnh nhất của vùng thì bị hất tung
        Vanish,     // lướt về phía con trỏ và tàn hình, để lại phân thân ở chỗ cũ; hết giờ thì phân thân đánh quanh nó rồi tan
        Whirl,      // xoay gậy quanh mình, vừa xoay vừa đi được; mỗi nửa vòng gậy đánh mỗi người một lần
        Peach       // thả một hàng bàn đào ngang chỗ con trỏ; nằm Delay giây thì thành bẫy, ai chạm vào là nổ, sau Hold giây không ai chạm thì tự mất
    }

    internal enum SwingZone { Lane, Fan, Circle }       // vệt chữ nhật, hình nón, vòng tròn quanh mình

    // =========================================================================
    // MỘT CHIÊU. Khoảng cách tính theo đấu trường rộng 1600 x 900, thời gian tính bằng giây.
    // =========================================================================
#pragma warning disable 0649      // vài mục chưa chiêu nào dùng tới, để sẵn cho chiêu sắp thiết kế
    internal sealed class MascotSkill
    {
        public string Name = "";
        public string Info = "";                // mô tả ngắn, hiện khi rê chuột vào ô chiêu
        public SkillShape Shape;
        public float Cooldown = 5f;             // hồi chiêu
        public float Mana = 0.03f;              // tốn bao nhiêu phần của bình mana đầy: 0.03 = 3%. Trail: tốn chừng đó mỗi giây

        public float Power;                     // tổng sát thương khi trúng trọn chiêu: 0.15 = 15% máu, tính theo máu đầy của người tung. Trail: mất chừng đó mỗi giây
        public float Range = 600f;              // tầm xa. Orbit: các sao xoay cách mình bao xa
        public float Radius = 30f;              // độ to của viên đạn, vùng nổ, cú húc, hoặc nửa bề ngang luồng lửa
        public float Speed = 900f;              // tốc độ viên đạn, tấm lưới, cú lướt, vòng chạy hoặc bầy dê
        public float Delay;                     // Blast: báo trước bao lâu rồi mới nổ. Beam: gồng bao lâu rồi mới phun. Lock: ngắm bao lâu. Peach: nằm trên đất bao lâu mới thành bẫy
        public int Count = 1;                   // Bolt: số viên mỗi đợt. Orbit: số sao. Herd: số con mỗi đợt. Whirl: số lần gậy đánh trúng một người. Peach: số quả
        public float Spread;                    // Bolt: góc giữa hai viên cạnh nhau (độ). Swing hình nón: góc mở của cả hình (độ)
        public bool Pierce;                     // Bolt: xuyên qua mục tiêu, bay tiếp
        public bool Spear;                      // Bolt: vẽ thành tia sét dài lao đi, không phải quả cầu. Chỉ dành cho sấm sét
        public int Volleys = 1;                 // Bolt, Herd: số đợt
        public float VolleyGap = 0.3f;          // Bolt, Herd: hai đợt cách nhau bao lâu. Combo: hai cú cách nhau ít nhất bao lâu
        public float Hold;                      // Beam: phun trong bao lâu. Orbit, Whirl: xoay trong bao lâu. Trail: lửa cháy bao lâu. Mirror: phản chiêu bao lâu. Vanish: tàn hình bao lâu. Peach: làm bẫy trong bao lâu
        public float Period = 1.5f;             // Orbit: xoay hết một vòng mất bao lâu. Whirl: nửa vòng
        public float ForkRange, ForkSpeed;      // Fork: hai tia tách ra bay xa bao nhiêu và nhanh bao nhiêu
        public float Turn = 40f;                // Beam: xoay được bao nhiêu độ mỗi giây
        public MascotSkill[] Steps;             // Combo: các cú đánh, theo thứ tự bấm
        public float Window = 2.5f;             // Combo: đánh xong một cú thì còn bao lâu để bấm cú tiếp theo
        public SwingZone Zone;                  // Swing: vùng đánh hình gì
        public float Gap;                       // Peach: hai quả cạnh nhau cách bao xa
        public float Sweet;                     // Swing: phần hất tung, tính từ rìa vào (chữ nhật, hình nón) hoặc từ tâm ra (vòng tròn). 0.3 = 30%

        // Người trúng chiêu
        public float Stun;                      // choáng bao lâu: không bay, không ra chiêu
        public float Root;                      // trói chân bao lâu: không bay được nhưng vẫn ra chiêu được. Đang có khiên thì không bị trói
        public float Slow, SlowFor;             // chậm bao nhiêu (0.3 = 30%) và trong bao lâu
        public float Push;                      // hất văng bao xa
        public float Toss;                      // hất tung lên cao bao nhiêu, rơi xuống đúng lúc hết choáng
        public float Burn, BurnFor;             // thiêu đốt: tổng sát thương (0.1 = 10% máu) chia đều trong bao lâu
        public float AgainstShield = 1f;        // đánh vào khiên mạnh gấp mấy lần

        // Người tung chiêu
        public float Heal;                      // hồi máu: 0.2 = 20% máu tối đa
        public float Shield, ShieldFor;         // khiên bằng bao nhiêu phần máu tối đa và giữ bao lâu
        public float Haste, HasteFor;           // nhanh thêm bao nhiêu và trong bao lâu

        // Hình ảnh
        public Color Glow = Color.FromArgb(255, 150, 60);
        public int Flame;                       // 0-1 lửa, 2 tàn lửa, 3 băng, 4 mảnh băng, 5 lửa ngọc, 6 sấm tím, 7 tinh hà, 8 toàn sấm sét, không có lửa
        public bool WearsBreath;                // đổi màu theo Phun Lửa đang mặc
        public bool Staff;                      // côn pháp của Ngộ Không: côn khí và gậy khổng lồ thay cho lửa, đổi màu theo gậy đang cầm

        // Phần sát thương của mỗi viên đạn, mỗi nhịp của luồng lửa, hoặc mỗi lần một ngôi sao quét qua.
        public float PowerPerHit
        {
            get
            {
                if (Shape == SkillShape.Bolt) return Power / (Math.Max(1, Count) * Math.Max(1, Volleys));
                if (Shape == SkillShape.Beam) return Power * SkillBook.FireTick / Math.Max(SkillBook.FireTick, Hold);
                if (Shape == SkillShape.Orbit) return Power * Period / (Math.Max(1, Count) * Math.Max(Period, Hold));
                if (Shape == SkillShape.Trail) return Power * SkillBook.TrailTick;
                if (Shape == SkillShape.Herd) return Power / Math.Max(1, Volleys);      // mỗi đợt húc một người một lần
                if (Shape == SkillShape.Whirl) return Power / Math.Max(1, Count);
                return Power;
            }
        }

        // Bấm là ra ngay, không cần ngắm.
        public bool Instant { get { return Shape == SkillShape.Trail || Shape == SkillShape.Mirror; } }

        // Bắt đầu từ thân mình, không phải từ miệng.
        public bool FromBody { get { return Shape == SkillShape.Dash || Shape == SkillShape.Trail || Shape == SkillShape.Lap || Shape == SkillShape.Mirror || Shape == SkillShape.Herd
            || Shape == SkillShape.Combo || Shape == SkillShape.Swing || Shape == SkillShape.Vanish || Shape == SkillShape.Whirl || Shape == SkillShape.Peach; } }

        // Linh thú càng to thì chiêu càng to và càng xa; tầm xa tăng chậm bằng nửa độ to, riêng vòng sao phải ôm vừa thân nên tăng bằng.
        // size: 1 là linh thú 5 sao ở võ đài, các số bên trên tính cho cỡ đó.
        public float RadiusAt(float size) { return Radius * size; }
        public float RangeAt(float size) { return Range * (Shape == SkillShape.Orbit ? size : 0.5f + 0.5f * size); }
        public float ForkRangeAt(float size) { return ForkRange * (0.5f + 0.5f * size); }

        // Số mana phải trả ở một cấp sao.
        public int CostAt(int star) { return (int)Math.Round(SkillBook.ManaOf(star) * (double)Mana, MidpointRounding.AwayFromZero); }

        // Bản mạnh hơn của chiêu này
        public MascotSkill Better(Action<MascotSkill> change)
        {
            MascotSkill s = (MascotSkill)MemberwiseClone();
            change(s);
            return s;
        }
    }
#pragma warning restore 0649

    // =========================================================================
    // BỐN CHIÊU Q W E R CỦA TỪNG LINH THÚ
    // Con nào cũng đã có bộ chiêu riêng.
    // Chiêu thứ n mở khi linh thú đạt n sao; đủ 5 sao thì cả bốn chiêu dùng bản mạnh nhất.
    // Mọi người trong phòng phải dùng cùng một phiên bản thì chiêu mới giống nhau trên các máy.
    // =========================================================================
    internal static class SkillBook
    {
        public const int Slots = 4;
        private const float StarGrowth = 1.5f;              // mỗi sao gấp rưỡi sao trước
        private const float FirstHp = 10000f, FirstMana = 250f;
        private const double LevelGrowth = 0.01;            // mỗi cấp thêm 1% máu của sao đó, 10 cấp là 10%
        // Giá các chiêu: Q 3% (hồi chiêu nhanh hơn thì 2%, bật liên tục thì 1,5% mỗi giây), W 4%, E 6%, R 20%. 10 Q + 5 W + 5 E + 2 R là 120%, bằng một bình đầy và phần tự hồi trong 40 giây đánh.
        public const float ManaRegen = 0.005f;              // phần mana tự hồi mỗi giây
        public const float NestMana = 0.2f, NestHeal = 0.2f;    // nghỉ trong tổ: phần mana và phần máu hồi mỗi giây
        public const float Regen = 0.01f;                   // phần máu tự hồi mỗi giây
        public const float FireTick = 0.125f;               // lửa thường và luồng lửa gây sát thương mỗi 1/8 giây
        public const float TrailTick = 0.25f;               // vệt lửa trên đất gây sát thương mỗi 1/4 giây
        public const float FirePower = 0.005f;              // lửa thường: phần máu mất mỗi nhịp, tức 4% mỗi giây
        public static readonly string[] KeyNames = new string[] { "Q", "W", "E", "R" };

        private static readonly Color Flame = Color.FromArgb(255, 150, 45);
        private static readonly Color Crimson = Color.FromArgb(255, 70, 45);
        private static readonly Color Thunder = Color.FromArgb(255, 224, 70);
        private static readonly Color VoltCyan = Color.FromArgb(75, 220, 255);
        private static readonly Color StaffGold = Color.FromArgb(255, 196, 78);
        private static readonly Color PeachPink = Color.FromArgb(255, 132, 128);

        // ------------------------------------------------------------ Phượng Hoàng

        private static readonly MascotSkill[] Phoenix = new MascotSkill[]
        {
            new MascotSkill { Name = "Liên Hoàn Hỏa Cầu", Info = "Bắn 3 đợt cầu lửa, mỗi đợt 3 quả. Trúng hết mất 15% máu, phá khiên mạnh gấp rưỡi.",
                Shape = SkillShape.Bolt, Cooldown = 3f, Mana = 0.03f, Power = 0.15f, Range = 760f, Radius = 24f, Speed = 880f,
                Count = 3, Spread = 7f, Volleys = 3, VolleyGap = 0.3f, AgainstShield = 1.5f, Glow = Flame, Flame = 0, WearsBreath = true },
            new MascotSkill { Name = "Thiên La Hỏa Võng", Info = "Ném lưới lửa bung rộng: trói chân 1,5 giây, mất 10% máu. Người có khiên không bị trói.",
                Shape = SkillShape.Net, Cooldown = 6f, Mana = 0.04f, Power = 0.10f, Range = 600f, Radius = 105f, Speed = 820f,
                Root = 1.5f, Glow = Flame, Flame = 1, WearsBreath = true },
            new MascotSkill { Name = "Phượng Vũ Hộ Thể", Info = "Đôi cánh lửa bao quanh thân, tạo khiên bằng 30% máu trong 4 giây.",
                Shape = SkillShape.Aura, Cooldown = 9f, Mana = 0.06f, Range = 0f, Shield = 0.30f, ShieldFor = 4f, Glow = Flame, Flame = 0, WearsBreath = true },
            new MascotSkill { Name = "Phần Thiên Thần Diễm", Info = "Gồng nửa giây rồi phun luồng lửa cực dài trong 2 giây, trúng trọn mất 50% máu. Lúc phun đứng yên và xoay chậm.",
                Shape = SkillShape.Beam, Cooldown = 22.5f, Mana = 0.20f, Power = 0.50f, Range = 820f, Radius = 44f, Delay = 0.5f, Hold = 2f, Turn = 38f,
                Glow = Flame, Flame = 0, WearsBreath = true }
        };

        private static readonly MascotSkill[] PhoenixBest = new MascotSkill[]
        {
            Phoenix[0].Better(delegate(MascotSkill s)
            {
                s.Info = "Bắn 3 đợt cầu lửa, mỗi đợt 5 quả. Trúng hết mất 15% máu, phá khiên mạnh gấp rưỡi.";
                s.Count = 5; s.Spread = 6f;
            }),
            Phoenix[1].Better(delegate(MascotSkill s)
            {
                s.Info = "Ném lưới lửa bung rộng: trói chân 2 giây, mất 10% máu. Người có khiên không bị trói.";
                s.Root = 2f;
            }),
            Phoenix[2],
            Phoenix[3].Better(delegate(MascotSkill s) { s.Radius = 58f; s.Range = 900f; })
        };

        // ------------------------------------------------------------ Thần Long

        private static readonly MascotSkill[] Dragon = new MascotSkill[]
        {
            new MascotSkill { Name = "Song Long Phân Ảnh", Info = "Bắn một tia sáng. Bấm Q lần nữa, trúng ai hoặc hết tầm thì tia tách làm hai, bay vuông góc sang hai bên. Mỗi người chỉ dính một lần, mất 15% máu.",
                Shape = SkillShape.Fork, Cooldown = 3f, Mana = 0.03f, Power = 0.15f, Range = 640f, Radius = 42f, Speed = 600f,
                ForkRange = 400f, ForkSpeed = 760f, Glow = Flame, Flame = 0, WearsBreath = true },
            new MascotSkill { Name = "Tinh Tú Hoàn Vũ", Info = "3 ngôi sao xoay quanh rồng trong 4 giây, sao quét trúng ai người đó mất máu. Đứng trong vòng xoay suốt thì mất 20% máu; áp sát rồng thì sao không chạm tới.",
                Shape = SkillShape.Orbit, Cooldown = 7f, Mana = 0.04f, Power = 0.20f, Range = 250f, Radius = 26f, Count = 3, Hold = 4f, Period = 1.5f,
                Glow = Flame, Flame = 0, WearsBreath = true },
            new MascotSkill { Name = "Địa Long Chấn", Info = "Mặt đất nứt ra, hơn nửa giây sau núi lửa phun trào: hất tung kẻ địch và làm choáng 1 giây, mất 10% máu.",
                Shape = SkillShape.Blast, Cooldown = 8f, Mana = 0.06f, Power = 0.10f, Range = 640f, Radius = 130f, Delay = 0.6f, Stun = 1f, Toss = 150f,
                Glow = Flame, Flame = 0, WearsBreath = true },
            new MascotSkill { Name = "Thiên Long Phá Diệt", Info = "Khóa người gần con trỏ nhất, đứng yên ngắm 1 giây rồi bắn luồng sức mạnh khổng lồ đuổi theo tới cùng, mất 50% máu. Đang ngắm mà bị choáng thì hỏng.",
                Shape = SkillShape.Lock, Cooldown = 22.5f, Mana = 0.20f, Power = 0.50f, Range = 1500f, Radius = 60f, Speed = 1150f, Delay = 1f,
                Glow = Flame, Flame = 0, WearsBreath = true }
        };

        private static readonly MascotSkill[] DragonBest = new MascotSkill[]
        {
            Dragon[0].Better(delegate(MascotSkill s) { s.ForkRange = 520f; }),
            Dragon[1].Better(delegate(MascotSkill s)
            {
                s.Info = "4 ngôi sao xoay quanh rồng trong 4 giây, sao quét trúng ai người đó mất máu. Đứng trong vòng xoay suốt thì mất 20% máu; áp sát rồng thì sao không chạm tới.";
                s.Count = 4;
            }),
            Dragon[2].Better(delegate(MascotSkill s)
            {
                s.Info = "Mặt đất nứt ra, hơn nửa giây sau núi lửa phun trào: hất tung kẻ địch và làm choáng 1,25 giây, mất 10% máu.";
                s.Stun = 1.25f; s.Toss = 180f; s.Radius = 145f;
            }),
            Dragon[3].Better(delegate(MascotSkill s)
            {
                s.Info = "Khóa người gần con trỏ nhất, đứng yên ngắm 0,8 giây rồi bắn luồng sức mạnh khổng lồ đuổi theo tới cùng, mất 50% máu. Đang ngắm mà bị choáng thì hỏng.";
                s.Delay = 0.8f; s.Radius = 72f;
            })
        };

        // ------------------------------------------------------------ Xích Dương

        private static readonly MascotSkill[] Goat = new MascotSkill[]
        {
            new MascotSkill { Name = "Hỏa Đề Trường Lộ", Info = "Bật lên thì chạy nhanh hơn 20% và để lại vệt lửa cháy 3 giây trên đường đi. Ai đứng trong lửa mất 8% máu mỗi giây. Bấm Q lần nữa để tắt.",
                Shape = SkillShape.Trail, Cooldown = 0.5f, Mana = 0.015f, Power = 0.08f, Range = 0f, Radius = 46f, Hold = 3f, Haste = 0.20f,
                Glow = Crimson, Flame = 0, WearsBreath = true },
            new MascotSkill { Name = "Hỏa Liên Khóa Địa", Info = "Dê tự chạy một vòng quanh chỗ con trỏ và thả xích lửa. Vòng khép lại, ai ở trong bị trói chân 1,5 giây, mất 10% máu. Người có khiên không bị trói; dê bị choáng giữa chừng thì xích đứt.",
                Shape = SkillShape.Lap, Cooldown = 7f, Mana = 0.04f, Power = 0.10f, Range = 520f, Radius = 150f, Speed = 1500f, Root = 1.5f,
                Glow = Crimson, Flame = 0, WearsBreath = true },
            new MascotSkill { Name = "Kim Giác Hoàn Chiêu", Info = "Trong 1 giây, cầu lửa, lưới, tia sáng và đạn khóa bay trúng dê đều dội ngược về người tung, mạnh như cũ. Ai phun luồng lửa dài vào dê thì tự mất máu.",
                Shape = SkillShape.Mirror, Cooldown = 9f, Mana = 0.06f, Range = 0f, Hold = 1f, Glow = Color.FromArgb(255, 206, 92), Flame = 0 },
            new MascotSkill { Name = "Vạn Dương Bôn Đằng", Info = "Phân thân thành 4 đợt, mỗi đợt 5 con dê lửa, húc liên tục về phía con trỏ. Mỗi đợt húc một người một lần: đẩy lùi, làm chậm. Trúng đủ 4 đợt mất 50% máu.",
                Shape = SkillShape.Herd, Cooldown = 22.5f, Mana = 0.20f, Power = 0.50f, Range = 900f, Radius = 34f, Speed = 1050f, Count = 5, Volleys = 4, VolleyGap = 0.45f,
                Slow = 0.25f, SlowFor = 0.6f, Push = 40f, Glow = Crimson, Flame = 0, WearsBreath = true }
        };

        private static readonly MascotSkill[] GoatBest = new MascotSkill[]
        {
            Goat[0].Better(delegate(MascotSkill s)
            {
                s.Info = "Bật lên thì chạy nhanh hơn 20% và để lại vệt lửa rộng, cháy 3,5 giây trên đường đi. Ai đứng trong lửa mất 8% máu mỗi giây. Bấm Q lần nữa để tắt.";
                s.Radius = 54f; s.Hold = 3.5f;
            }),
            Goat[1].Better(delegate(MascotSkill s)
            {
                s.Info = "Dê tự chạy một vòng quanh chỗ con trỏ và thả xích lửa. Vòng khép lại, ai ở trong bị trói chân 2 giây, mất 10% máu. Người có khiên không bị trói; dê bị choáng giữa chừng thì xích đứt.";
                s.Root = 2f;
            }),
            Goat[2].Better(delegate(MascotSkill s)
            {
                s.Info = "Trong 1,25 giây, cầu lửa, lưới, tia sáng và đạn khóa bay trúng dê đều dội ngược về người tung, mạnh như cũ. Ai phun luồng lửa dài vào dê thì tự mất máu.";
                s.Hold = 1.25f;
            }),
            Goat[3].Better(delegate(MascotSkill s)
            {
                s.Info = "Phân thân thành 4 đợt, mỗi đợt 6 con dê lửa, húc liên tục về phía con trỏ. Mỗi đợt húc một người một lần: đẩy lùi, làm chậm. Trúng đủ 4 đợt mất 50% máu.";
                s.Count = 6; s.Range = 1050f;
            })
        };

        // ------------------------------------------------------------ Pikachu (Lôi Hệ)

        private static readonly MascotSkill[] Pikachu = new MascotSkill[]
        {
            new MascotSkill { Name = "Điện Cầu", Info = "Quăng ra một quả cầu điện lớn, trúng ai thì người đó mất 15% máu và chậm 30%.",
                Shape = SkillShape.Bolt, Cooldown = 3f, Mana = 0.03f, Power = 0.15f, Range = 820f, Radius = 44f, Speed = 1000f,
                Slow = 0.30f, SlowFor = 1.2f, Glow = Thunder, Flame = Volt.Kind, WearsBreath = true },
            new MascotSkill { Name = "Siêu Tốc Điện Quang", Info = "Lao đi với siêu tốc độ về phía con trỏ: húc trúng ai thì người đó choáng 1 giây và mất 12% máu.",
                Shape = SkillShape.Dash, Cooldown = 7f, Mana = 0.04f, Power = 0.12f, Range = 520f, Radius = 48f, Speed = 2200f,
                Stun = 1f, Haste = 0.25f, HasteFor = 2.5f, Glow = VoltCyan, Flame = Volt.Kind, WearsBreath = true },
            new MascotSkill { Name = "Thiên La Điện Võng", Info = "Quăng ra một lưới điện, chạm ai hoặc tới nơi thì bung rộng: ai dính lưới bị choáng 1,25 giây và mất 10% máu.",
                Shape = SkillShape.Net, Cooldown = 9f, Mana = 0.06f, Power = 0.10f, Range = 640f, Radius = 120f, Speed = 900f,
                Stun = 1.25f, Glow = Thunder, Flame = Volt.Kind, WearsBreath = true },
            new MascotSkill { Name = "Thập Lôi Vạn Vôn", Info = "Bắn liên tiếp 10 tia điện ngàn vôn về phía con trỏ, xuyên qua mọi mục tiêu. Mỗi tia mất 7% máu, trúng đủ 10 tia mất 70% máu.",
                Shape = SkillShape.Bolt, Cooldown = 22.5f, Mana = 0.20f, Power = 0.70f, Range = 900f, Radius = 34f, Speed = 2000f,
                Volleys = 10, VolleyGap = 0.16f, Pierce = true, Spear = true, Glow = Thunder, Flame = Volt.Kind, WearsBreath = true }
        };

        private static readonly MascotSkill[] PikachuBest = new MascotSkill[]
        {
            Pikachu[0].Better(delegate(MascotSkill s)
            {
                s.Info = "Quăng ra một quả cầu điện khổng lồ, trúng ai thì người đó mất 15% máu và chậm 40%.";
                s.Radius = 54f; s.Range = 880f; s.Speed = 1100f; s.Slow = 0.40f; s.SlowFor = 1.5f;
            }),
            Pikachu[1].Better(delegate(MascotSkill s)
            {
                s.Info = "Lao đi với siêu tốc độ, xa hơn nữa: húc trúng ai thì người đó choáng 1,25 giây và mất 12% máu.";
                s.Range = 600f; s.Speed = 2500f; s.Stun = 1.25f; s.Haste = 0.35f; s.HasteFor = 3f;
            }),
            Pikachu[2].Better(delegate(MascotSkill s)
            {
                s.Info = "Quăng ra một lưới điện rộng, chạm ai hoặc tới nơi thì bung ra: ai dính lưới bị choáng 1,5 giây và mất 10% máu.";
                s.Stun = 1.5f; s.Radius = 145f; s.Range = 700f;
            }),
            Pikachu[3].Better(delegate(MascotSkill s) { s.Radius = 42f; s.Range = 980f; s.Speed = 2200f; })
        };

        // ------------------------------------------------------------ Ngộ Không

        private static readonly MascotSkill[] Wukong = new MascotSkill[]
        {
            new MascotSkill { Name = "Như Ý Tam Côn", Info = "Bấm 3 lần, mỗi lần một cú gậy: lần 1 nện thẳng một vệt dài, lần 2 quét hình nón, lần 3 dựng vòng cột quanh mình. Ai đứng ở rìa (lần 1, 2) hoặc ở giữa (lần 3) thì bị hất tung. Trúng cả 3 lần mất 15% máu.",
                Shape = SkillShape.Combo, Cooldown = 3f, Mana = 0.03f, Power = 0.15f, Range = 360f, Window = 2.5f, VolleyGap = 0.45f, Glow = StaffGold, Staff = true,
                Steps = Blows(62f, 80f, 210f, 0.5f, 0.7f) },
            new MascotSkill { Name = "Thân Ngoại Hóa Thân", Info = "Lướt về phía con trỏ và tàn hình 1,5 giây, để lại phân thân ở chỗ cũ. Hết giờ phân thân quét gậy rồi tan, ai đứng gần nó mất 10% máu. Ra chiêu, phun lửa hoặc bị khống chế thì lộ mình.",
                Shape = SkillShape.Vanish, Cooldown = 7f, Mana = 0.04f, Power = 0.10f, Range = 340f, Radius = 150f, Speed = 1350f, Hold = 1.5f, Glow = StaffGold, Staff = true },
            new MascotSkill { Name = "Bàn Đào Định Thân", Info = "Thả 3 quả bàn đào thành hàng ngang ở chỗ con trỏ. Sau 0,7 giây đào thành bẫy: ai đi qua là nổ, bị rễ đào trói chân 1,5 giây và mất 10% máu. Sau 3 giây không ai chạm thì đào tự biến mất. Người có khiên không bị trói.",
                Shape = SkillShape.Peach, Cooldown = 8f, Mana = 0.06f, Power = 0.10f, Range = 230f, Radius = 72f, Gap = 128f, Count = 3, Delay = 0.7f, Hold = 3f, Root = 1.5f, Glow = PeachPink },
            new MascotSkill { Name = "Đại Náo Thiên Cung", Info = "Xoay gậy quanh mình trong 2 giây, vừa xoay vừa chạy nhanh hơn 20%. Gậy quét qua ai thì người đó mất máu; đứng trong vòng xoay suốt thì mất 50% máu. Bị choáng thì dừng.",
                Shape = SkillShape.Whirl, Cooldown = 22.5f, Mana = 0.20f, Power = 0.50f, Range = 0f, Radius = 215f, Hold = 2f, Period = 0.25f, Count = 8, Haste = 0.20f, Glow = StaffGold, Staff = true }
        };

        private static readonly MascotSkill[] WukongBest = new MascotSkill[]
        {
            Wukong[0].Better(delegate(MascotSkill s) { s.Steps = Blows(74f, 95f, 235f, 0.6f, 0.85f); }),
            Wukong[1].Better(delegate(MascotSkill s)
            {
                s.Info = "Lướt về phía con trỏ và tàn hình 2 giây, để lại phân thân ở chỗ cũ. Hết giờ phân thân quét gậy rồi tan, ai đứng gần nó mất 10% máu. Ra chiêu, phun lửa hoặc bị khống chế thì lộ mình.";
                s.Hold = 2f;
            }),
            Wukong[2].Better(delegate(MascotSkill s)
            {
                s.Info = "Thả 3 quả bàn đào thành hàng ngang ở chỗ con trỏ. Sau 0,7 giây đào thành bẫy: ai đi qua là nổ, bị rễ đào trói chân 2 giây và mất 10% máu. Sau 3 giây không ai chạm thì đào tự biến mất. Người có khiên không bị trói.";
                s.Root = 2f; s.Radius = 80f; s.Gap = 140f;
            }),
            Wukong[3].Better(delegate(MascotSkill s) { s.Radius = 240f; })
        };

        // Ba cú của Q. wide: nửa bề ngang vệt chữ nhật; open: góc mở của hình nón; round: bán kính vòng tròn; up, high: hất tung bao lâu ở hai cú đầu và ở cú cuối.
        private static MascotSkill[] Blows(float wide, float open, float round, float up, float high)
        {
            return new MascotSkill[]
            {
                new MascotSkill { Name = "Nện", Shape = SkillShape.Swing, Zone = SwingZone.Lane, Power = 0.04f, Range = 360f, Radius = wide, Delay = 0.32f, Sweet = 0.36f, Stun = up, Toss = 95f, Glow = StaffGold, Staff = true },
                new MascotSkill { Name = "Quét", Shape = SkillShape.Swing, Zone = SwingZone.Fan, Power = 0.05f, Range = 305f, Spread = open, Delay = 0.30f, Sweet = 0.36f, Stun = up, Toss = 95f, Glow = StaffGold, Staff = true },
                new MascotSkill { Name = "Dựng cột", Shape = SkillShape.Swing, Zone = SwingZone.Circle, Power = 0.06f, Range = 0f, Radius = round, Delay = 0.36f, Sweet = 0.50f, Stun = high, Toss = 140f, Glow = StaffGold, Staff = true }
            };
        }

        // ------------------------------------------------------------ Biên PT

        private static readonly Color MoonTeal = Color.FromArgb(84, 240, 222);

        private static readonly MascotSkill[] Raven = new MascotSkill[]
        {
            new MascotSkill { Name = "Nguyệt Vũ Phi Nhận", Info = "Vung liềm phóng 2 đợt lưỡi trăng, mỗi đợt 3 lưỡi. Trúng hết mất 15% máu.",
                Shape = SkillShape.Bolt, Cooldown = 3f, Mana = 0.03f, Power = 0.15f, Range = 720f, Radius = 26f, Speed = 980f,
                Count = 3, Spread = 7f, Volleys = 2, VolleyGap = 0.28f, Glow = MoonTeal, Flame = 5, WearsBreath = true },
            new MascotSkill { Name = "Dạ Hành Bộ", Info = "Lao vút về phía con trỏ. Chém trúng ai trên đường thì người đó choáng 0,75 giây và mất 10% máu.",
                Shape = SkillShape.Dash, Cooldown = 7f, Mana = 0.04f, Power = 0.10f, Range = 440f, Radius = 60f, Speed = 1900f, Stun = 0.75f, Glow = MoonTeal, Flame = 5, WearsBreath = true },
            new MascotSkill { Name = "Hắc Vũ Hộ Thân", Info = "Khép áo lông vũ quanh mình: khiên bằng 30% máu trong 4 giây và nhanh hơn 20% trong 2 giây.",
                Shape = SkillShape.Aura, Cooldown = 9f, Mana = 0.06f, Range = 0f, Shield = 0.30f, ShieldFor = 4f, Haste = 0.20f, HasteFor = 2f, Glow = MoonTeal, Flame = 5, WearsBreath = true },
            new MascotSkill { Name = "Nguyệt Thực", Info = "Gọi vầng trăng khuyết giáng xuống chỗ con trỏ sau 0,8 giây. Ai ở trong vùng mất 50% máu và chậm 40% trong 2 giây.",
                Shape = SkillShape.Blast, Cooldown = 22.5f, Mana = 0.20f, Power = 0.50f, Range = 620f, Radius = 165f, Delay = 0.8f, Slow = 0.40f, SlowFor = 2f, Glow = MoonTeal, Flame = 5, WearsBreath = true }
        };

        private static readonly MascotSkill[] RavenBest = new MascotSkill[]
        {
            Raven[0].Better(delegate(MascotSkill s) { s.Info = "Vung liềm phóng 2 đợt lưỡi trăng, mỗi đợt 5 lưỡi. Trúng hết mất 15% máu."; s.Count = 5; s.Spread = 5f; }),
            Raven[1].Better(delegate(MascotSkill s) { s.Info = "Lao vút về phía con trỏ. Chém trúng ai trên đường thì người đó choáng 1 giây và mất 10% máu."; s.Stun = 1f; s.Range = 520f; }),
            Raven[2],
            Raven[3].Better(delegate(MascotSkill s) { s.Radius = 190f; })
        };

        // ------------------------------------------------------------ Quỷ Vương

        private static readonly Color DemonViolet = Color.FromArgb(176, 78, 255);

        private static readonly MascotSkill[] Demon = new MascotSkill[]
        {
            new MascotSkill { Name = "Song Đao Đoạt Ảnh", Info = "Chém chéo hai đao, phóng 3 đợt đao ảnh, mỗi đợt 2 lưỡi. Trúng hết mất 15% máu.",
                Shape = SkillShape.Bolt, Cooldown = 3f, Mana = 0.03f, Power = 0.15f, Range = 700f, Radius = 26f, Speed = 1080f,
                Count = 2, Spread = 8f, Volleys = 3, VolleyGap = 0.16f, Glow = DemonViolet, Flame = 6, WearsBreath = true },
            new MascotSkill { Name = "Quỷ Bộ", Info = "Hóa bóng lao vút về phía con trỏ. Đâm trúng ai trên đường thì người đó choáng 0,75 giây và mất 10% máu.",
                Shape = SkillShape.Dash, Cooldown = 7f, Mana = 0.04f, Power = 0.10f, Range = 460f, Radius = 60f, Speed = 2100f, Stun = 0.75f, Glow = DemonViolet, Flame = 6, WearsBreath = true },
            new MascotSkill { Name = "Ma Giáp", Info = "Bóng tối khép quanh mình: khiên bằng 30% máu trong 4 giây và nhanh hơn 25% trong 2,5 giây.",
                Shape = SkillShape.Aura, Cooldown = 9f, Mana = 0.06f, Range = 0f, Shield = 0.30f, ShieldFor = 4f, Haste = 0.25f, HasteFor = 2.5f, Glow = DemonViolet, Flame = 6, WearsBreath = true },
            new MascotSkill { Name = "Quỷ Vương Giáng Thế", Info = "Cắm đao xuống đất, bóng tối nổ tung chỗ con trỏ sau 0,8 giây. Ai ở trong vùng mất 50% máu và chậm 40% trong 2 giây.",
                Shape = SkillShape.Blast, Cooldown = 22.5f, Mana = 0.20f, Power = 0.50f, Range = 620f, Radius = 165f, Delay = 0.8f, Slow = 0.40f, SlowFor = 2f, Glow = DemonViolet, Flame = 6, WearsBreath = true }
        };

        private static readonly MascotSkill[] DemonBest = new MascotSkill[]
        {
            Demon[0].Better(delegate(MascotSkill s) { s.Info = "Chém chéo hai đao, phóng 3 đợt đao ảnh, mỗi đợt 3 lưỡi. Trúng hết mất 15% máu."; s.Count = 3; }),
            Demon[1].Better(delegate(MascotSkill s) { s.Info = "Hóa bóng lao vút về phía con trỏ. Đâm trúng ai trên đường thì người đó choáng 1 giây và mất 10% máu."; s.Stun = 1f; s.Range = 540f; }),
            Demon[2],
            Demon[3].Better(delegate(MascotSkill s) { s.Radius = 190f; })
        };

        // ------------------------------------------------------------

        // slot: 0 = Q, 1 = W, 2 = E, 3 = R. star: số sao thật của linh thú, không phải hình dáng đang chọn.
        public static MascotSkill Get(MascotKind kind, int slot, int star)
        {
            if (kind == MascotKind.Phoenix) return (star >= MascotCatalog.MaxStar ? PhoenixBest : Phoenix)[slot];
            if (kind == MascotKind.Dragon) return (star >= MascotCatalog.MaxStar ? DragonBest : Dragon)[slot];
            if (kind == MascotKind.Pikachu) return (star >= MascotCatalog.MaxStar ? PikachuBest : Pikachu)[slot];
            if (kind == MascotKind.Goat) return (star >= MascotCatalog.MaxStar ? GoatBest : Goat)[slot];
            if (kind == MascotKind.Raven) return (star >= MascotCatalog.MaxStar ? RavenBest : Raven)[slot];
            if (kind == MascotKind.Demon) return (star >= MascotCatalog.MaxStar ? DemonBest : Demon)[slot];
            return (star >= MascotCatalog.MaxStar ? WukongBest : Wukong)[slot];
        }

        // Máu đầy theo sao và cấp của linh thú: 1 sao cấp 1 là 10000, 5 sao cấp 22 là 61256, 5 sao cấp 100 là 100744.
        public static int HpAt(int star, int level)
        {
            return (int)Math.Round(FirstHp * Math.Pow(StarGrowth, star - 1) * (1.0 + LevelGrowth * (Math.Max(1, level) - 1)), MidpointRounding.AwayFromZero);
        }

        // Mana đầy ở mỗi cấp sao: 250, rồi 375, 563...
        public static int ManaOf(int star) { return (int)Math.Round(FirstMana * Math.Pow(StarGrowth, star - 1), MidpointRounding.AwayFromZero); }

        // Cần bao nhiêu sao mới dùng được ô chiêu này.
        public static int UnlockStar(int slot) { return slot + 1; }

        // Màu và loại lửa của chiêu khi linh thú mặc Phun Lửa này.
        public static int FlameOf(MascotSkill skill, int breathCode)
        {
            if (skill.WearsBreath && Volt.StyleOf(breathCode) > 0) return Volt.Kind + Volt.StyleOf(breathCode);
            if (!skill.WearsBreath || Volt.Is(skill.Flame)) return skill.Flame;      // sấm sét chỉ đổi màu, không bao giờ thành lửa
            switch (breathCode)
            {
                case 2: return 3;
                case 3: return 5;
                case 4: return 6;
                case 5: return 7;
                default: return skill.Flame;
            }
        }

        public static Color GlowOf(MascotSkill skill, int breathCode)
        {
            if (skill.Staff) return WukongRenderer.ElementColour(breathCode);
            if (!skill.WearsBreath) return skill.Glow;
            if (Volt.StyleOf(breathCode) > 0) return Volt.StyleColour(Volt.StyleOf(breathCode));
            switch (breathCode)
            {
                case 2: return Color.FromArgb(80, 205, 255);
                case 3: return Color.FromArgb(40, 240, 170);
                case 4: return Color.FromArgb(170, 90, 255);
                case 5: return Color.FromArgb(255, 196, 96);
                default: return skill.Glow;
            }
        }
    }
}
