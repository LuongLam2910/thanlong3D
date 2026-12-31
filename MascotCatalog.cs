using System;

namespace DesktopDragon3D
{
    internal enum MascotKind
    {
        Dragon = 0,
        Phoenix = 1,
        Goat = 2,
        Pikachu = 3,
        Wukong = 4
    }

    // =========================================================================
    // WHAT THE WINDOWS NEED TO KNOW ABOUT EACH KIND OF MASCOT, IN ONE PLACE
    // =========================================================================
    internal static class MascotCatalog
    {
        public const int MaxStar = 5;
        public static readonly MascotKind[] All = new MascotKind[] { MascotKind.Dragon, MascotKind.Phoenix, MascotKind.Goat, MascotKind.Pikachu, MascotKind.Wukong };

        public static string GetName(MascotKind kind)
        {
            switch (kind)
            {
                case MascotKind.Phoenix: return "Phượng Hoàng";
                case MascotKind.Goat: return "Xích Dương";
                case MascotKind.Pikachu: return "Pikachu";
                case MascotKind.Wukong: return "Ngộ Không";
                default: return "Thần Long";
            }
        }

        // One syllable, for tight spots like the player list.
        public static string GetShortName(MascotKind kind)
        {
            switch (kind)
            {
                case MascotKind.Phoenix: return "Phượng";
                case MascotKind.Goat: return "Dương";
                case MascotKind.Pikachu: return "Pika";
                case MascotKind.Wukong: return "Ngộ";
                default: return "Long";
            }
        }

        // What makes it take less damage in the arena.
        public static string GetHideName(MascotKind kind)
        {
            switch (kind)
            {
                case MascotKind.Goat: return "Da Lửa";
                case MascotKind.Pikachu: return "Lông Dày";
                case MascotKind.Wukong: return "Mình Đồng";
                default: return "Long Lân";
            }
        }

        // Name and colors of one star form.
        public static RealmInfo GetLook(MascotKind kind, int star)
        {
            switch (kind)
            {
                case MascotKind.Phoenix: return PhoenixCatalog.Get(star).Look;
                case MascotKind.Goat: return GoatCatalog.Get(star).Look;
                case MascotKind.Pikachu: return PikachuCatalog.Get(star).Look;
                case MascotKind.Wukong: return WukongCatalog.Get(star).Look;
                default: return DragonCatalog.Get(star).Look;
            }
        }

        // The same in the colors of its feathers or fur. coat: of no meaning for the mascots that have neither.
        public static RealmInfo GetLook(MascotKind kind, int star, int coat)
        {
            return kind == MascotKind.Phoenix ? PhoenixCatalog.GetLook(star, coat)
                : kind == MascotKind.Goat ? GoatCatalog.GetLook(star, coat) : GetLook(kind, star);
        }

        public static long GetRequiredExp(MascotKind kind, int star)
        {
            switch (kind)
            {
                case MascotKind.Phoenix: return PhoenixCatalog.Get(star).RequiredExp;
                case MascotKind.Goat: return GoatCatalog.Get(star).RequiredExp;
                case MascotKind.Pikachu: return PikachuCatalog.Get(star).RequiredExp;
                case MascotKind.Wukong: return WukongCatalog.Get(star).RequiredExp;
                default: return DragonCatalog.Get(star).RequiredExp;
            }
        }

        public static int StarForExp(MascotKind kind, long exp)
        {
            switch (kind)
            {
                case MascotKind.Phoenix: return PhoenixCatalog.StarForExp(exp);
                case MascotKind.Goat: return GoatCatalog.StarForExp(exp);
                case MascotKind.Pikachu: return PikachuCatalog.StarForExp(exp);
                case MascotKind.Wukong: return WukongCatalog.StarForExp(exp);
                default: return DragonCatalog.StarForExp(exp);
            }
        }

        // Progress from the current star to the next one.
        public static float Progress01(MascotKind kind, long exp)
        {
            switch (kind)
            {
                case MascotKind.Phoenix: return PhoenixCatalog.Progress01(exp);
                case MascotKind.Goat: return GoatCatalog.Progress01(exp);
                case MascotKind.Pikachu: return PikachuCatalog.Progress01(exp);
                case MascotKind.Wukong: return WukongCatalog.Progress01(exp);
                default: return DragonCatalog.Progress01(exp);
            }
        }

        public static float ScaleForExp(MascotKind kind, long exp)
        {
            switch (kind)
            {
                case MascotKind.Phoenix: return PhoenixCatalog.ScaleForExp(exp);
                case MascotKind.Goat: return GoatCatalog.ScaleForExp(exp);
                case MascotKind.Pikachu: return PikachuCatalog.ScaleForExp(exp);
                case MascotKind.Wukong: return WukongCatalog.ScaleForExp(exp);
                default: return DragonCatalog.ScaleForExp(exp);
            }
        }

        // In a room nobody picks a size. Everybody starts as small as the smallest setting of a full-grown mascot, whatever its star,
        // and is 10 % bigger every ten levels; the bar over its head grows with it.
        private const float RoomScale = 0.35f;

        public static float Growth(int level)
        {
            return 1f + 0.1f * (Math.Max(1, Math.Min(DragonStateData.MaxLevel, level)) / 10);
        }

        public static float RoomScaleAt(MascotKind kind, int level)
        {
            return RoomScale * ScaleForExp(kind, GetRequiredExp(kind, MaxStar)) * Growth(level);
        }

        // The kind saved in a file; anything unknown (a newer version's mascot) becomes the dragon.
        public static MascotKind FromSaved(int value)
        {
            return Enum.IsDefined(typeof(MascotKind), value) ? (MascotKind)value : MascotKind.Dragon;
        }

        public static Dragon3DRenderer CreateRenderer(MascotKind kind, DragonAssetBundle assets)
        {
            switch (kind)
            {
                case MascotKind.Phoenix: return new PhoenixRenderer(assets);
                case MascotKind.Goat: return new GoatRenderer(assets);
                case MascotKind.Pikachu: return new PikachuRenderer(assets);
                case MascotKind.Wukong: return new WukongRenderer(assets);
                default: return new Dragon3DRenderer(assets);
            }
        }
    }
}
