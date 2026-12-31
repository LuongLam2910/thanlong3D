using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopDragon3D
{
    // =========================================================================
    // SIZES OF NGỘ KHÔNG'S BODY, one line for each star, in pixels of the standing pictures (assets/wukong_idle_{star}.png).
    // Widths are half widths. The skins (assets/wukong_skin_{star}.png) were cut from the same pictures: every part of the
    // body lies in them as a straight strip, see the places below.
    // =========================================================================
    internal static class WukongRig
    {
        // Places in the skins.
        public static readonly Rectangle Torso = new Rectangle(2, 2, 188, 250), Skirt = new Rectangle(196, 2, 312, 284), Leg = new Rectangle(514, 2, 108, 380),
            Arm = new Rectangle(628, 2, 108, 316), Head = new Rectangle(742, 2, 280, 224), Tail = new Rectangle(2, 292, 40, 250), Staff = new Rectangle(48, 292, 48, 520),
            Feather = new Rectangle(102, 292, 28, 520), Neck = new Rectangle(136, 292, 96, 60), Foot = new Rectangle(238, 292, 60, 112), Fist = new Rectangle(304, 292, 72, 72), Sash = new Rectangle(382, 292, 100, 220);

        public static readonly float[][] ArmWide = new float[][]
        {
            new float[] { 9.0f, 16.9f, 16.9f, 16.0f, 14.9f, 14.5f, 14.4f, 14.6f, 14.3f, 13.5f, 12.1f, 10.2f, 8.8f, 8.1f, 7.2f },
            new float[] { 10.2f, 12.3f, 13.7f, 14.0f, 13.8f, 13.2f, 12.1f, 11.5f, 12.2f, 11.9f, 10.9f, 10.2f, 9.1f, 8.0f, 8.1f },
            new float[] { 11.1f, 15.0f, 17.6f, 19.0f, 20.8f, 22.3f, 23.0f, 21.8f, 16.9f, 12.6f, 11.9f, 10.4f, 9.0f, 7.7f, 8.1f },
            new float[] { 8.6f, 20.2f, 23.0f, 22.0f, 22.0f, 22.8f, 22.8f, 18.1f, 16.4f, 13.2f, 11.8f, 11.1f, 10.3f, 9.5f, 10.1f },
            new float[] { 10.3f, 18.7f, 20.0f, 20.7f, 24.6f, 28.1f, 23.0f, 11.5f, 11.2f, 10.5f, 9.3f, 8.4f, 8.2f, 8.2f, 8.6f }
        };

        public static readonly float[][] ArmElbow = new float[][]
        {
            new float[] { 54.9f },
            new float[] { 48.1f },
            new float[] { 54.4f },
            new float[] { 58.5f },
            new float[] { 65.5f }
        };

        public static readonly float[][] LegWide = new float[][]
        {
            new float[] { 16.0f, 18.8f, 21.0f, 22.7f, 24.2f, 24.5f, 23.5f, 22.7f, 21.3f, 18.5f, 15.6f, 13.7f, 11.9f, 9.4f, 7.3f, 6.9f, 9.1f },
            new float[] { 21.0f, 22.4f, 23.7f, 25.1f, 26.4f, 27.8f, 27.5f, 25.0f, 25.0f, 24.3f, 19.2f, 13.0f, 12.0f, 10.5f, 9.2f, 8.6f, 9.0f },
            new float[] { 21.0f, 21.6f, 22.3f, 22.9f, 23.5f, 24.1f, 25.4f, 26.4f, 21.5f, 15.4f, 14.0f, 12.9f, 11.2f, 10.0f, 9.0f, 8.8f, 10.1f },
            new float[] { 21.0f, 20.6f, 20.3f, 19.9f, 19.6f, 19.2f, 18.8f, 18.5f, 16.8f, 15.3f, 16.5f, 15.9f, 14.0f, 10.7f, 8.7f, 8.9f, 11.5f },
            new float[] { 21.0f, 20.2f, 19.3f, 18.5f, 17.6f, 16.8f, 15.9f, 15.1f, 14.5f, 14.5f, 12.9f, 11.2f, 9.9f, 9.7f, 11.9f, 14.4f, 14.5f }
        };

        public static readonly float[][] LegKnee = new float[][]
        {
            new float[] { 56.0f },
            new float[] { 56.0f },
            new float[] { 57.0f },
            new float[] { 50.5f },
            new float[] { 58.5f }
        };

        public static readonly float[][] TorsoUp = new float[][]
        {
            new float[] { 127.5f, 116.0f, 104.4f, 92.9f, 81.3f, 69.8f, 58.2f, 46.7f, 35.2f, 23.6f, 12.1f, 0.5f, -11.0f },
            new float[] { 143.5f, 132.6f, 121.8f, 110.9f, 100.0f, 89.1f, 78.2f, 67.4f, 56.5f, 45.6f, 34.8f, 23.9f, 13.0f },
            new float[] { 142.5f, 131.7f, 120.9f, 110.1f, 99.3f, 88.5f, 77.8f, 67.0f, 56.2f, 45.4f, 34.6f, 23.8f, 13.0f },
            new float[] { 152.0f, 141.2f, 130.3f, 119.5f, 108.7f, 97.8f, 87.0f, 76.2f, 65.3f, 54.5f, 43.7f, 32.8f, 22.0f },
            new float[] { 130.0f, 120.7f, 111.3f, 102.0f, 92.7f, 83.3f, 74.0f, 64.7f, 55.3f, 46.0f, 36.7f, 27.3f, 18.0f }
        };

        public static readonly float[][] TorsoWide = new float[][]
        {
            new float[] { 19.5f, 34.8f, 36.9f, 36.2f, 34.0f, 30.5f, 27.7f, 26.8f, 29.6f, 32.6f, 35.7f, 39.3f, 43.0f },
            new float[] { 23.0f, 42.8f, 40.8f, 38.8f, 37.6f, 38.2f, 37.0f, 34.1f, 32.6f, 35.8f, 39.0f, 41.9f, 44.5f },
            new float[] { 20.0f, 35.0f, 38.8f, 40.2f, 39.6f, 39.0f, 38.1f, 35.1f, 32.3f, 31.2f, 33.9f, 39.4f, 44.0f },
            new float[] { 18.0f, 29.3f, 32.7f, 34.0f, 34.9f, 36.0f, 36.0f, 35.0f, 34.3f, 34.0f, 36.0f, 40.0f, 44.0f },
            new float[] { 20.5f, 32.5f, 34.3f, 35.0f, 34.0f, 33.2f, 32.6f, 33.5f, 35.7f, 39.0f, 40.2f, 42.3f, 45.5f }
        };

        public static readonly float[][] TorsoAside = new float[][]
        {
            new float[] { 0.0f, -4.9f, -5.5f, -4.7f, -2.4f, -3.0f, -3.9f, -3.4f, -1.8f, -0.9f, -0.8f, -0.7f, 0.0f },
            new float[] { 0.0f, -4.3f, -5.3f, -5.8f, -5.0f, -4.4f, -4.3f, -4.6f, -4.4f, -1.5f, -1.1f, -0.6f, 0.0f },
            new float[] { 0.0f, -1.0f, -3.0f, -4.3f, -4.6f, -3.4f, -2.2f, -3.0f, -2.7f, -2.5f, -2.0f, -0.5f, 0.0f },
            new float[] { 0.0f, 3.2f, 5.2f, 6.0f, 6.0f, 4.3f, 3.5f, 3.9f, 4.0f, 3.8f, 2.5f, 0.9f, 0.0f },
            new float[] { 0.0f, -3.1f, -6.0f, -6.0f, -6.0f, -6.0f, -6.0f, -4.8f, -3.5f, -2.2f, -1.7f, -0.9f, 0.0f }
        };

        public static readonly float[][] SkirtLong = new float[][]
        {
            new float[] { 0.0f },
            new float[] { 103.3f, 92.7f, 86.1f, 81.6f, 77.6f, 91.1f, 98.9f, 131.9f, 138.5f, 150.0f, 129.2f, 111.8f, 90.3f, 73.9f, 60.7f, 58.7f, 64.7f },
            new float[] { 101.8f, 105.5f, 86.5f, 82.0f, 72.7f, 96.6f, 113.4f, 138.0f, 134.6f, 133.1f, 143.2f, 135.1f, 92.6f, 98.7f, 114.6f, 126.4f, 126.1f },
            new float[] { 108.0f, 119.6f, 117.4f, 116.9f, 119.2f, 125.0f, 139.3f, 140.8f, 146.9f, 153.2f, 152.2f, 144.4f, 133.9f, 126.6f, 121.0f, 121.0f, 120.1f },
            new float[] { 129.5f, 134.8f, 132.4f, 120.8f, 130.0f, 165.7f, 169.0f, 167.4f, 149.5f, 135.1f, 155.9f, 159.6f, 127.1f, 125.7f, 125.5f, 125.1f, 120.1f }
        };

        public static readonly float[][] SkirtOut = new float[][]
        {
            new float[] { 0.0f },
            new float[] { -27.0f, -23.3f, -18.9f, -13.9f, -9.1f, -5.6f, -1.0f, -0.6f, 3.9f, 7.5f, 8.6f, 11.4f, 3.8f, 6.8f, 10.5f, 15.4f, 20.0f },
            new float[] { -36.0f, -31.2f, -26.9f, -20.1f, -14.4f, -11.9f, -7.3f, -3.5f, 3.2f, 9.7f, 15.6f, 21.6f, 20.0f, 26.2f, 31.3f, 36.7f, 42.0f },
            new float[] { -41.0f, -38.1f, -33.5f, -28.7f, -24.2f, -19.9f, -17.2f, -13.2f, -9.4f, -5.5f, -1.3f, 2.4f, 6.0f, 9.8f, 14.1f, 19.0f, 24.0f },
            new float[] { -47.0f, -39.9f, -32.2f, -25.5f, -20.1f, -17.2f, -9.6f, -2.0f, 3.4f, 9.2f, 13.3f, 18.6f, 22.2f, 29.2f, 37.0f, 44.3f, 51.0f }
        };

        public static readonly float[][] SkirtTop = new float[][]
        {
            new float[] { 0.0f },
            new float[] { 43.0f, 37.5f },
            new float[] { 34.0f, 35.0f },
            new float[] { 40.0f, 38.5f },
            new float[] { 28.0f, 41.5f }
        };

        public static readonly float[][] StaffWide = new float[][]
        {
            new float[] { 2.6f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 2.6f },
            new float[] { 2.6f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 2.6f },
            new float[] { 3.5f, 8.7f, 8.4f, 8.1f, 8.4f, 8.1f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.8f, 7.8f, 8.4f, 8.4f, 9.0f, 9.3f, 10.4f, 4.0f },
            new float[] { 3.2f, 7.4f, 7.4f, 6.8f, 6.7f, 6.3f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 5.6f, 5.8f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 6.3f, 5.6f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 4.7f, 6.3f, 6.7f, 6.8f, 7.4f, 7.4f, 3.2f },
            new float[] { 3.5f, 7.7f, 7.6f, 7.7f, 7.0f, 8.0f, 6.0f, 8.4f, 9.5f, 6.6f, 5.6f, 5.7f, 5.6f, 4.7f, 4.6f, 4.7f, 4.6f, 4.3f, 4.3f, 4.6f, 4.7f, 4.6f, 4.3f, 4.3f, 4.6f, 4.7f, 4.6f, 4.7f, 5.6f, 5.7f, 5.6f, 6.6f, 9.5f, 8.4f, 6.0f, 8.0f, 7.0f, 7.7f, 7.6f, 7.7f, 3.5f }
        };

        public static readonly float[][] FeatherWide = new float[][]
        {
            new float[] { 4.5f, 6.0f, 6.8f, 6.4f, 6.2f, 5.5f, 5.6f, 5.5f, 5.1f, 3.0f, 3.3f, 4.1f, 4.4f, 4.4f, 4.3f, 4.3f, 4.2f, 4.1f, 3.9f, 3.6f, 3.1f, 2.5f, 1.9f, 1.3f, 0.9f },
            new float[] { 0.0f },
            new float[] { 0.0f },
            new float[] { 0.0f },
            new float[] { 0.0f }
        };
        // The head, from the top to the chin: how far it reaches forwards, backwards and to the side, in heights of the head.
        public static readonly float[] HeadRow = new float[] { 0f, 0.03f, 0.08f, 0.16f, 0.28f, 0.38f, 0.46f, 0.54f, 0.62f, 0.72f, 0.80f, 0.90f, 0.97f, 1f };
        public static readonly float[] HeadFront = new float[] { 0f, 0.13f, 0.23f, 0.32f, 0.40f, 0.435f, 0.40f, 0.41f, 0.43f, 0.45f, 0.44f, 0.39f, 0.28f, 0.12f };
        public static readonly float[] HeadBack = new float[] { 0f, 0.16f, 0.27f, 0.36f, 0.43f, 0.44f, 0.43f, 0.41f, 0.37f, 0.31f, 0.26f, 0.19f, 0.12f, 0.05f };
        public static readonly float[] HeadSide = new float[] { 0f, 0.14f, 0.235f, 0.32f, 0.375f, 0.385f, 0.385f, 0.375f, 0.36f, 0.325f, 0.29f, 0.22f, 0.13f, 0.05f };

        // A value of a line at 0..1 of its length.
        public static float At(float[] line, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t)) * (line.Length - 1);
            int i = Math.Min(line.Length - 2, (int)t);
            return i < 0 ? line[0] : line[i] + (line[i + 1] - line[i]) * (t - i);
        }

        public static float At(float[] places, float[] line, float t)
        {
            int i = 0;
            while (i < places.Length - 2 && t > places[i + 1]) i++;
            float k = Math.Max(0f, Math.Min(1f, (t - places[i]) / (places[i + 1] - places[i])));
            return line[i] + (line[i + 1] - line[i]) * k;
        }
    }

    // =========================================================================
    // THE SKIN OF ONE STAR in the colours of an outfit. assets/wukong_mask_{star}.png tells what is what: red = metal,
    // green = red cloth, blue = dark cloth; fur, hands and face have nothing there and always stay as they are.
    // =========================================================================
    internal static class WukongSkins
    {
        public const int Count = 8;         // 0 = as painted

        // For each outfit: metal, red cloth, dark cloth, from dark to bright. null = as painted.
        private static readonly int[][][] Colours = new int[][][]
        {
            new int[][] { null, null, null },
            new int[][] { null, new int[] { 0x2A0204, 0x9C0A12, 0xE8301E, 0xFFA070 }, new int[] { 0x1C0404, 0x5A0C10, 0xA8201C, 0xF07048 } },                                                      // Xích Diễm
            new int[][] { new int[] { 0x202838, 0x74829C, 0xC8D4E8, 0xFFFFFF }, new int[] { 0x0A1E44, 0x2458A8, 0x5C9CE8, 0xC8E8FF }, new int[] { 0x3A4254, 0x8C98AE, 0xD4DEEC, 0xFFFFFF } },     // Bạch Long Ngân Giáp
            new int[][] { new int[] { 0x2C1804, 0xA8701C, 0xF0C458, 0xFFF6CC }, new int[] { 0x02241C, 0x08705A, 0x24C098, 0xB0FFE0 }, new int[] { 0x04201A, 0x0E5244, 0x2C9C80, 0x90ECD0 } },     // Thanh Ngọc
            new int[][] { new int[] { 0x101C30, 0x3C80B4, 0x98DCFA, 0xFFFFFF }, new int[] { 0x062850, 0x1474BC, 0x50C4F4, 0xD0F6FF }, new int[] { 0x081C38, 0x1C4A7C, 0x4C94CC, 0xB4E8FF } },     // Hàn Băng
            new int[][] { new int[] { 0x2E1A04, 0xB07A1C, 0xF4CC5C, 0xFFF8D4 }, new int[] { 0x1A0440, 0x5C1CB0, 0xA45CF4, 0xE4C4FF }, new int[] { 0x120630, 0x3C1A74, 0x7440C0, 0xC09CF4 } },     // Tử Kim
            new int[][] { new int[] { 0x2A0A02, 0xB4480C, 0xFF9C28, 0xFFEEA0 }, new int[] { 0x080608, 0x2A2228, 0x584C54, 0xA89CA4 }, new int[] { 0x050406, 0x16131A, 0x34303A, 0x7C7480 } },     // Hắc Kim
            new int[][] { new int[] { 0x4A2A04, 0xD49418, 0xFFE070, 0xFFFFF0 }, new int[] { 0x4A0C04, 0xC83C10, 0xFF8C38, 0xFFDC9C }, new int[] { 0x3C2404, 0xA06C14, 0xE8B844, 0xFFF0B4 } }      // Hoàng Kim
        };

        private sealed class Entry { public int Key, Used; public GearMaterial Skin; }
        private static readonly List<Entry> _kept = new List<Entry>();
        private static int _turn;

        public static GearMaterial Get(int star, int outfit)
        {
            if (outfit < 0 || outfit >= Count) outfit = 0;
            int key = star * 16 + outfit;
            lock (_kept)
            {
                foreach (Entry e in _kept) if (e.Key == key) { e.Used = ++_turn; return e.Skin; }
                if (_kept.Count >= 6)
                {
                    int oldest = 0;
                    for (int i = 1; i < _kept.Count; i++) if (_kept[i].Used < _kept[oldest].Used) oldest = i;
                    _kept.RemoveAt(oldest);
                }
                Entry made = new Entry { Key = key, Used = ++_turn, Skin = Load(star, outfit) };
                _kept.Add(made);
                return made.Skin;
            }
        }

        private static int[] Read(string name)
        {
            const int n = 1 << GearMaterial.PaintLog;
            int[] px = new int[n * n];
            using (Bitmap b = AssetLoader.LoadPng(name))
            {
                BitmapData d = b.LockBits(new Rectangle(0, 0, n, Math.Min(n, b.Height)), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d.Scan0, px, 0, n * Math.Min(n, b.Height));
                b.UnlockBits(d);
            }
            return px;
        }

        private static GearMaterial Load(int star, int outfit)
        {
            const int n = 1 << GearMaterial.PaintLog, Levels = 4;
            int[] paint = Read("wukong_skin_" + star + ".png"), mask = Read("wukong_mask_" + star + ".png"), grain = new int[n * n];
            int[][] colours = Colours[outfit];
            FrameWork.Rows(0, n, n * 12, delegate(int from, int to)
            {
                for (int y = from; y < to; y++)
                    for (int x = 0; x < n; x++)
                    {
                        int at = y * n + x, m = mask[at], l = Lum(paint, x - 1, y), r = Lum(paint, x + 1, y), u = Lum(paint, x, y - 1), d = Lum(paint, x, y + 1);
                        int metal = m >> 16 & 255;
                        float deep = 0.20f + 0.34f * metal / 255f;
                        grain[at] = metal << 24 | Byte(128f - (r - l) * deep) << 16 | Byte(128f - (d - u) * deep) << 8;
                    }
            });
            FrameWork.Rows(0, n, n * 12, delegate(int from, int to)
            {
                for (int at = from * n; at < to * n; at++)
                {
                    int c = paint[at] & 0xFFFFFF, m = mask[at];
                    for (int k = 0; k < 3; k++)
                    {
                        float share = (m >> 16 - 8 * k & 255) / 255f;
                        if (share < 0.02f || colours[k] == null) continue;
                        float r = (c >> 16 & 255) / 255f, g = (c >> 8 & 255) / 255f, b = (c & 255) / 255f, max = Math.Max(r, Math.Max(g, b)), v = 0.55f * max + 0.45f * (0.30f * r + 0.55f * g + 0.15f * b);
                        if (k == 2) v = Math.Min(1f, v * 1.7f);
                        else if (k == 1) v = Math.Min(1f, v * 1.12f);
                        c = Mix(c, Pick(colours[k], v), share);
                    }
                    paint[at] = c;
                }
            });
            GearMaterial skin = new GearMaterial();
            skin.Paint = Smaller(paint, Levels);
            skin.Grain = Smaller(grain, Levels);
            skin.Relief = 1f;
            return skin;
        }

        private static int Lum(int[] px, int x, int y)
        {
            const int n = 1 << GearMaterial.PaintLog;
            int c = px[Math.Max(0, Math.Min(n - 1, y)) * n + Math.Max(0, Math.Min(n - 1, x))];
            return ((c >> 16 & 255) * 5 + (c >> 8 & 255) * 9 + (c & 255) * 2) >> 4;
        }

        private static int Byte(float v) { return v < 0f ? 0 : (v > 255f ? 255 : (int)v); }

        private static int Mix(int a, int b, float t)
        {
            int c = 0;
            for (int s = 16; s >= 0; s -= 8) c |= (int)((a >> s & 255) * (1f - t) + (b >> s & 255) * t) << s;
            return c;
        }

        private static int Pick(int[] stops, float v)
        {
            v = Math.Max(0f, Math.Min(0.9999f, v)) * (stops.Length - 1);
            int i = (int)v;
            return Mix(stops[i], stops[i + 1], v - i);
        }

        private static int[][] Smaller(int[] full, int levels)
        {
            int[][] all = new int[levels][];
            all[0] = full;
            for (int m = 1; m < levels; m++)
            {
                int w = 1 << GearMaterial.PaintLog - m, pw = w * 2;
                int[] from = all[m - 1], to = all[m] = new int[w * w];
                for (int y = 0; y < w; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int at = y * 2 * pw + x * 2, v = 0;
                        for (int s = 0; s < 32; s += 8) v |= (int)((uint)(((from[at] >> s & 255) + (from[at + 1] >> s & 255) + (from[at + pw] >> s & 255) + (from[at + pw + 1] >> s & 255) + 2) >> 2) << s);
                        to[y * w + x] = v;
                    }
            }
            return all;
        }
    }
}
