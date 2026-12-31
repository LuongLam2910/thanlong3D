using System;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // THE COATS OF THE GOAT: every one of them dyes the red fur, the cream beard and the gold of horns and armor
    // in colors of its own, and has its own way to catch the light. Code 0 is the goat as it was painted.
    // =========================================================================
    internal sealed class GoatFur
    {
        public const int Count = 10;

        public readonly SkinStyle Style;
        public readonly Color Primary, Glow;        // of its name, its embers and its evolution
        public readonly bool Thunder;               // lightning jumps between the horns
        private readonly int[] _coat, _beard, _horn;        // dark to light; null = as painted

        private GoatFur(SkinStyle style, int primary, int glow, bool thunder, int[] coat, int[] beard, int[] horn)
        {
            Style = style;
            Primary = Color.FromArgb(primary >> 16 & 255, primary >> 8 & 255, primary & 255);
            Glow = Color.FromArgb(glow >> 16 & 255, glow >> 8 & 255, glow & 255);
            Thunder = thunder;
            _coat = coat;
            _beard = beard;
            _horn = horn;
        }

        private static readonly int[] Gold = { 0x3E1E02, 0xA8680C, 0xF0B838, 0xFFE48C, 0xFFFCE4 };

        private static readonly GoatFur[] All = new GoatFur[Count]
        {
            new GoatFur(SkinStyle.Get(0), 0, 0, false, null, null, null),
            // Cherry blossom
            new GoatFur(SkinStyle.Make(SkinStyle.Motion.None, 0.50f, 0xFFE6F0, 0xFF9CC8, 0xFFE8F2), 0xFF9CC6, 0xFFD2E4, false,
                new int[] { 0x4A1030, 0xB04A78, 0xF08CB4, 0xFFC4DA, 0xFFF0F6 },
                new int[] { 0x8A5060, 0xD8A0A8, 0xFBE0DC, 0xFFF4EE, 0xFFFFFF },
                new int[] { 0x5A2420, 0xB8685A, 0xF2B49A, 0xFFE0CC, 0xFFF8F0 }),
            // Gold, with horns of red lacquer
            new GoatFur(SkinStyle.Make(SkinStyle.Motion.Gleam, 0.80f, 0xFFF4C0, 0xFFC840, 0xFFF8D0), 0xFFD450, 0xFFEE96, false,
                new int[] { 0x4A2004, 0xB06E0C, 0xF0B42C, 0xFFE07C, 0xFFFADC },
                new int[] { 0x6A4A1C, 0xC8A258, 0xFBE8B0, 0xFFF8DC, 0xFFFFFF },
                new int[] { 0x2E0208, 0x8E0A18, 0xDC2C30, 0xFF8C70, 0xFFE6D8 }),
            // Jade
            new GoatFur(SkinStyle.Make(SkinStyle.Motion.Jade, 0.62f, 0xDCFFF0, 0x38E8A8, 0xE4FFF0), 0x46E8B4, 0xBEFF96, false,
                new int[] { 0x01241E, 0x066A54, 0x1CB88C, 0x7CEECA, 0xE4FFF4 },
                new int[] { 0x3A4A2A, 0x90A870, 0xDCEFC0, 0xF6FFE8, 0xFFFFFF },
                Gold),
            // Ice, with horns of crystal
            new GoatFur(SkinStyle.Make(SkinStyle.Motion.Frost, 0.80f, 0xF0FCFF, 0x70D8FF, 0xFFFFFF), 0x69CDFF, 0xBEF5FF, false,
                new int[] { 0x062A5C, 0x1E78C8, 0x58BEF6, 0xB4E8FF, 0xF6FDFF },
                new int[] { 0x4A7090, 0xA0CCE4, 0xE4F6FF, 0xF8FEFF, 0xFFFFFF },
                new int[] { 0x0E4A6A, 0x3CA8D0, 0x96EAF8, 0xDCFCFF, 0xFFFFFF }),
            // Violet galaxy
            new GoatFur(SkinStyle.Make(SkinStyle.Motion.Galaxy, 0.55f, 0xE8D0FF, 0xA868FF, 0xD8F0FF), 0xC87DFF, 0xFFA5EB, false,
                new int[] { 0x10033A, 0x44169C, 0x8C46EC, 0xC8A0FF, 0xF6E8FF },
                new int[] { 0x3A2A5A, 0x8E78B8, 0xD8C8F4, 0xF2EAFF, 0xFFFFFF },
                Gold),
            // Snow white
            new GoatFur(SkinStyle.Make(SkinStyle.Motion.Gleam, 0.50f, 0xFFFFFF, 0xDCE6FF, 0xFFF4D8), 0xE8EEFA, 0xFFF0CD, false,
                new int[] { 0x48506C, 0xB2BFDA, 0xE6EEF9, 0xF8FBFF, 0xFFFFFF },
                new int[] { 0x5A5044, 0xBCAE94, 0xF0E6D0, 0xFFFBF0, 0xFFFFFF },
                Gold),
            // Thunder: the night sky, and horns as yellow as a flash
            new GoatFur(SkinStyle.Make(SkinStyle.Motion.None, 0.62f, 0xD8E8FF, 0x8CC8FF, 0xFFFFC8), 0x78AAFF, 0xFFF07D, true,
                new int[] { 0x060A1E, 0x14245C, 0x2E4CA8, 0x7C9CF0, 0xDCE8FF },
                new int[] { 0x2A3450, 0x7888B0, 0xC4D4F0, 0xEAF4FF, 0xFFFFFF },
                new int[] { 0x4A3400, 0xC89A08, 0xFFE23C, 0xFFF69C, 0xFFFFEC }),
            // Obsidian, with horns still glowing from the forge
            new GoatFur(SkinStyle.Make(SkinStyle.Motion.Lava, 0.60f, 0xFFD890, 0xFF9820, 0xFFF0B0), 0xFFA03C, 0xFF782D, false,
                new int[] { 0x040306, 0x17141C, 0x38323E, 0x746A74, 0xC8BEC4 },
                new int[] { 0x1C181C, 0x544C52, 0x9C9298, 0xD4CCD0, 0xF8F4F4 },
                new int[] { 0x300A02, 0xA83606, 0xFF8420, 0xFFCE64, 0xFFF8D0 }),
            // All the colors of the rainbow
            new GoatFur(SkinStyle.Make(SkinStyle.Motion.Rainbow, 0.60f, 0xFFFFFF, 0xFF80D8, 0xFFFFFF), 0xFF8CD7, 0x96E1FF, false,
                new int[] { 0x2A0638, 0x9A2A96, 0xF070C0, 0xFFBCE0, 0xFFF2FA },
                new int[] { 0x2A5A70, 0x7CC4D4, 0xD0F4EC, 0xFAFCE0, 0xFFFFFF },
                Gold)
        };

        public static int Clamp(int code) { return Math.Max(0, Math.Min(Count - 1, code)); }

        public static GoatFur Get(int code) { return All[Clamp(code)]; }

        // One of the goat's pictures in this coat.
        public static Bitmap Dye(Bitmap art, int code)
        {
            GoatFur fur = Get(code);
            if (fur._coat == null) return new Bitmap(art);
            return SkinStyle.Repaint(art, fur.DyePixel);
        }

        // The limits are measured in the art: red fur has hues up to 14 degrees, the cream is pale, the gold strong or yellow.
        private int DyePixel(int c)
        {
            float r = (c >> 16 & 255) / 255f, g = (c >> 8 & 255) / 255f, b = (c & 255) / 255f;
            float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), span = max - min;
            float hue = span < 0.004f ? 34f : (max == r ? 60f * (g - b) / span : (max == g ? 60f * (2f + (b - r) / span) : 60f * (4f + (r - g) / span)));
            if (hue > 260f) hue -= 360f;
            float sat = max <= 0f ? 0f : span / max, lum = 0.30f * r + 0.52f * g + 0.18f * b;

            float bright = Math.Max(SkinStyle.Step(13f, 26f, hue), SkinStyle.Step(0.62f, 0.34f, sat) * SkinStyle.Step(0.30f, 0.62f, max));
            float metal = Math.Max(SkinStyle.Step(0.62f, 0.80f, sat), SkinStyle.Step(40f, 48f, hue) * SkinStyle.Step(0.10f, 0.22f, sat));
            float fur = Math.Min(1f, 0.25f * max + 0.75f * lum), pale = 0.94f * (float)Math.Pow(lum, 1.35);
            fur = SkinStyle.Step(0f, 1f, fur) * 0.5f + fur * 0.5f;       // a little more contrast than painted
            int coat = SkinStyle.Pick(_coat, fur), beard = SkinStyle.Pick(_beard, pale), horn = SkinStyle.Pick(_horn, pale), q = 0;
            for (int s = 16; s >= 0; s -= 8)
            {
                float light = (beard >> s & 255) * (1f - metal) + (horn >> s & 255) * metal;
                q |= (int)((coat >> s & 255) * (1f - bright) + light * bright) << s;
            }
            return c & unchecked((int)0xFF000000) | q;
        }

        // The small picture of the whole goat, with the light of its coat frozen in one moment.
        public static Bitmap Portrait(Bitmap natural, int code)
        {
            using (Bitmap dyed = Dye(natural, code)) return new SkinSurface(dyed).Snapshot(Get(code).Style, 1.7, 0.9f);
        }
    }
}
