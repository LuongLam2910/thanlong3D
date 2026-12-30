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
        Beam        // luồng lửa dài phun liên tục từ miệng, trong lúc phun đứng yên và chỉ xoay chậm được
    }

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
        public float Mana = 0.03f;              // tốn bao nhiêu phần của bình mana đầy: 0.03 = 3%

        public float Power;                     // tổng sát thương khi trúng trọn chiêu: 0.15 = 15% máu, tính theo máu đầy của người tung
        public float Range = 600f;              // tầm xa
        public float Radius = 30f;              // độ to của viên đạn, vùng nổ, cú húc, hoặc nửa bề ngang luồng lửa
        public float Speed = 900f;              // tốc độ viên đạn, tấm lưới hoặc cú lướt
        public float Delay;                     // Blast: báo trước bao lâu rồi mới nổ. Beam: gồng bao lâu rồi mới phun
        public int Count = 1;                   // Bolt: số viên mỗi đợt
        public float Spread;                    // Bolt: góc giữa hai viên cạnh nhau (độ)
        public bool Pierce;                     // Bolt: xuyên qua mục tiêu, bay tiếp
        public int Volleys = 1;                 // Bolt: số đợt
        public float VolleyGap = 0.3f;          // Bolt: hai đợt cách nhau bao lâu
        public float Hold;                      // Beam: phun trong bao lâu
        public float Turn = 40f;                // Beam: xoay được bao nhiêu độ mỗi giây

        // Người trúng chiêu
        public float Stun;                      // choáng bao lâu: không bay, không ra chiêu
        public float Root;                      // trói chân bao lâu: không bay được nhưng vẫn ra chiêu được. Đang có khiên thì không bị trói
        public float Slow, SlowFor;             // chậm bao nhiêu (0.3 = 30%) và trong bao lâu
        public float Push;                      // hất văng bao xa
        public float Burn, BurnFor;             // thiêu đốt: tổng sát thương (0.1 = 10% máu) chia đều trong bao lâu
        public float AgainstShield = 1f;        // đánh vào khiên mạnh gấp mấy lần

        // Người tung chiêu
        public float Heal;                      // hồi máu: 0.2 = 20% máu tối đa
        public float Shield, ShieldFor;         // khiên bằng bao nhiêu phần máu tối đa và giữ bao lâu
        public float Haste, HasteFor;           // nhanh thêm bao nhiêu và trong bao lâu

        // Hình ảnh
        public Color Glow = Color.FromArgb(255, 150, 60);
        public int Flame;                       // 0-1 lửa, 2 tàn lửa, 3 băng, 4 mảnh băng, 5 lửa ngọc, 6 sấm tím, 7 tinh hà
        public bool WearsBreath;                // đổi màu theo Phun Lửa đang mặc

        // Phần sát thương của mỗi viên đạn, hoặc mỗi nhịp của luồng lửa.
        public float PowerPerHit
        {
            get
            {
                if (Shape == SkillShape.Bolt) return Power / (Math.Max(1, Count) * Math.Max(1, Volleys));
                if (Shape == SkillShape.Beam) return Power * SkillBook.FireTick / Math.Max(SkillBook.FireTick, Hold);
                return Power;
            }
        }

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
    // Phượng Hoàng đã có bộ chiêu riêng. Thần Long, Xích Dương, Pikachu và Ngộ Không đang dùng CHIÊU TẠM, chờ thiết kế.
    // Chiêu thứ n mở khi linh thú đạt n sao; đủ 5 sao thì cả bốn chiêu dùng bản mạnh nhất.
    // Mọi người trong phòng phải dùng cùng một phiên bản thì chiêu mới giống nhau trên các máy.
    // =========================================================================
    internal static class SkillBook
    {
        public const int Slots = 4;
        private const float StarGrowth = 1.5f;              // mỗi sao gấp rưỡi sao trước
        private const float FirstHp = 10000f, FirstMana = 500f;
        // Mana các chiêu được chọn để tung đủ bốn chiêu ngay khi hồi, kể cả phần tự hồi này, thì chừng 15 Q, 8 đến 10 W, 5 E, 2 R là cạn bình.
        public const float ManaRegen = 0.02f;               // phần mana tự hồi mỗi giây
        public const float NestMana = 0.2f;                 // nghỉ trong tổ: phần mana hồi mỗi giây
        public const float Regen = 0.01f;                   // phần máu tự hồi mỗi giây
        public const float FireTick = 0.125f;               // lửa thường và luồng lửa gây sát thương mỗi 1/8 giây
        public const float FirePower = 0.005f;              // lửa thường: phần máu mất mỗi nhịp, tức 4% mỗi giây
        public static readonly string[] KeyNames = new string[] { "Q", "W", "E", "R" };

        private static readonly Color Jade = Color.FromArgb(60, 235, 170);
        private static readonly Color Flame = Color.FromArgb(255, 150, 45);
        private static readonly Color Crimson = Color.FromArgb(255, 70, 45);
        private static readonly Color Thunder = Color.FromArgb(255, 224, 70);
        private static readonly Color VoltCyan = Color.FromArgb(75, 220, 255);

        // ------------------------------------------------------------ Phượng Hoàng

        private static readonly MascotSkill[] Phoenix = new MascotSkill[]
        {
            new MascotSkill { Name = "Liên Hoàn Hỏa Cầu", Info = "Bắn 3 đợt cầu lửa, mỗi đợt 3 quả. Trúng hết mất 15% máu, phá khiên mạnh gấp rưỡi.",
                Shape = SkillShape.Bolt, Cooldown = 3f, Mana = 0.03f, Power = 0.15f, Range = 760f, Radius = 24f, Speed = 880f,
                Count = 3, Spread = 7f, Volleys = 3, VolleyGap = 0.3f, AgainstShield = 1.5f, Glow = Flame, Flame = 0, WearsBreath = true },
            new MascotSkill { Name = "Thiên La Hỏa Võng", Info = "Ném lưới lửa bung rộng: trói chân 1,5 giây, mất 10% máu. Người có khiên không bị trói.",
                Shape = SkillShape.Net, Cooldown = 6f, Mana = 0.045f, Power = 0.10f, Range = 600f, Radius = 105f, Speed = 820f,
                Root = 1.5f, Glow = Flame, Flame = 1, WearsBreath = true },
            new MascotSkill { Name = "Phượng Vũ Hộ Thể", Info = "Đôi cánh lửa bao quanh thân, tạo khiên bằng 30% máu trong 4 giây.",
                Shape = SkillShape.Aura, Cooldown = 9f, Mana = 0.09f, Range = 0f, Shield = 0.30f, ShieldFor = 4f, Glow = Flame, Flame = 0, WearsBreath = true },
            new MascotSkill { Name = "Phần Thiên Thần Diễm", Info = "Gồng nửa giây rồi phun luồng lửa cực dài trong 2 giây, trúng trọn mất 50% máu. Lúc phun đứng yên và xoay chậm.",
                Shape = SkillShape.Beam, Cooldown = 22.5f, Mana = 0.25f, Power = 0.50f, Range = 820f, Radius = 44f, Delay = 0.5f, Hold = 2f, Turn = 38f,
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

        // ------------------------------------------------------------ Pikachu (Lôi Hệ)

        private static readonly MascotSkill[] Pikachu = new MascotSkill[]
        {
            new MascotSkill { Name = "Điện Cầu Liên Hoàn", Info = "Phóng 3 đợt điện cầu, mỗi đợt 2 quả làm chậm mục tiêu. Trúng hết mất 15% máu.",
                Shape = SkillShape.Bolt, Cooldown = 3f, Mana = 0.03f, Power = 0.15f, Range = 780f, Radius = 24f, Speed = 960f,
                Count = 2, Spread = 8f, Volleys = 3, VolleyGap = 0.24f, Slow = 0.25f, SlowFor = 1.2f, Glow = Thunder, Flame = 6, WearsBreath = true },
            new MascotSkill { Name = "Điện Quang Thiểm", Info = "Hóa tia chớp lao nhanh về phía con trỏ: húc trúng mất 12% máu, choáng 0,5 giây và tăng tốc.",
                Shape = SkillShape.Dash, Cooldown = 6.5f, Mana = 0.06f, Power = 0.12f, Range = 440f, Radius = 46f, Speed = 1420f,
                Stun = 0.5f, Haste = 0.25f, HasteFor = 2.5f, Glow = VoltCyan, Flame = 6, WearsBreath = true },
            new MascotSkill { Name = "Lôi Giáp Hộ Thân", Info = "Tụ điện quang quanh thân, tạo khiên bằng 26% máu trong 4 giây và tăng tốc 22%.",
                Shape = SkillShape.Aura, Cooldown = 9f, Mana = 0.085f, Range = 0f, Shield = 0.26f, ShieldFor = 4f, Haste = 0.22f, HasteFor = 3.5f,
                Glow = Thunder, Flame = 6, WearsBreath = true },
            new MascotSkill { Name = "Thập Vạn Vôn Thần Lôi", Info = "Gồng nửa giây rồi phóng luồng Thần Lôi cực dài trong 2 giây, trúng trọn mất 50% máu.",
                Shape = SkillShape.Beam, Cooldown = 22.5f, Mana = 0.25f, Power = 0.50f, Range = 860f, Radius = 48f, Delay = 0.45f, Hold = 2f, Turn = 44f,
                Glow = Thunder, Flame = 6, WearsBreath = true }
        };

        private static readonly MascotSkill[] PikachuBest = new MascotSkill[]
        {
            Pikachu[0].Better(delegate(MascotSkill s)
            {
                s.Info = "Phóng 3 đợt điện cầu, mỗi đợt 3 quả bay siêu nhanh, làm chậm 35%. Trúng hết mất 15% máu.";
                s.Count = 3; s.Spread = 7f; s.Speed = 1050f; s.Slow = 0.35f; s.SlowFor = 1.5f;
            }),
            Pikachu[1].Better(delegate(MascotSkill s)
            {
                s.Info = "Hóa tia chớp lao cực xa: húc trúng mất 12% máu, choáng 0,75 giây và tăng tốc 35%.";
                s.Range = 520f; s.Speed = 1580f; s.Stun = 0.75f; s.Haste = 0.35f; s.HasteFor = 3f;
            }),
            Pikachu[2].Better(delegate(MascotSkill s)
            {
                s.Info = "Tụ điện quang Lục Đạo, tạo khiên bằng 32% máu trong 4,5 giây và tăng tốc 30%.";
                s.Shield = 0.32f; s.ShieldFor = 4.5f; s.Haste = 0.30f; s.HasteFor = 4f;
            }),
            Pikachu[3].Better(delegate(MascotSkill s) { s.Radius = 62f; s.Range = 940f; s.Turn = 50f; })
        };

        // ------------------------------------------------------------ chiêu tạm

        private static readonly MascotSkill[] Dragon = Temporary(Jade, 5);
        private static readonly MascotSkill[] Goat = Temporary(Crimson, 1);
        private static readonly MascotSkill[] Wukong = Temporary(Flame, 0);

        private static MascotSkill[] Temporary(Color glow, int flame)
        {
            return new MascotSkill[]
            {
                new MascotSkill { Name = "Chiêu 1 (tạm)", Info = "Phun một viên lửa bay thẳng, mất 15% máu.", Shape = SkillShape.Bolt,
                    Cooldown = 2f, Mana = 0.025f, Power = 0.15f, Range = 780f, Radius = 30f, Speed = 900f, Glow = glow, Flame = flame },
                new MascotSkill { Name = "Chiêu 2 (tạm)", Info = "Gọi lửa giáng xuống một vùng, làm chậm và mất 10% máu.", Shape = SkillShape.Blast,
                    Cooldown = 4.5f, Mana = 0.04f, Power = 0.10f, Range = 620f, Radius = 130f, Delay = 0.55f, Slow = 0.35f, SlowFor = 1.5f, Glow = glow, Flame = flame },
                new MascotSkill { Name = "Chiêu 3 (tạm)", Info = "Lao nhanh về phía con trỏ, húc trúng mất 10% máu.", Shape = SkillShape.Dash,
                    Cooldown = 7f, Mana = 0.08f, Power = 0.10f, Range = 360f, Radius = 40f, Speed = 1300f, Glow = glow, Flame = flame },
                new MascotSkill { Name = "Chiêu 4 (tạm)", Info = "Chiêu cuối: vụ nổ lớn, làm choáng và mất 50% máu.", Shape = SkillShape.Blast,
                    Cooldown = 22.5f, Mana = 0.25f, Power = 0.50f, Range = 700f, Radius = 230f, Delay = 0.95f, Stun = 0.7f, Glow = glow, Flame = flame }
            };
        }

        // ------------------------------------------------------------

        // slot: 0 = Q, 1 = W, 2 = E, 3 = R. star: số sao thật của linh thú, không phải hình dáng đang chọn.
        public static MascotSkill Get(MascotKind kind, int slot, int star)
        {
            if (kind == MascotKind.Phoenix) return (star >= MascotCatalog.MaxStar ? PhoenixBest : Phoenix)[slot];
            if (kind == MascotKind.Pikachu) return (star >= MascotCatalog.MaxStar ? PikachuBest : Pikachu)[slot];
            return (kind == MascotKind.Goat ? Goat : kind == MascotKind.Wukong ? Wukong : Dragon)[slot];
        }

        // Máu đầy và mana đầy ở mỗi cấp sao: 10000 và 500, rồi 15000 và 750, 22500 và 1125...
        public static int HpOf(int star) { return (int)Math.Round(FirstHp * Math.Pow(StarGrowth, star - 1), MidpointRounding.AwayFromZero); }
        public static int ManaOf(int star) { return (int)Math.Round(FirstMana * Math.Pow(StarGrowth, star - 1), MidpointRounding.AwayFromZero); }

        // Cần bao nhiêu sao mới dùng được ô chiêu này.
        public static int UnlockStar(int slot) { return slot + 1; }

        // Màu và loại lửa của chiêu khi linh thú mặc Phun Lửa này.
        public static int FlameOf(MascotSkill skill, int breathCode)
        {
            if (!skill.WearsBreath) return skill.Flame;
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
            if (!skill.WearsBreath) return skill.Glow;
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
