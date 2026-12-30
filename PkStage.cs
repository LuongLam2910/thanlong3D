using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopDragon3D
{
    internal enum PkPlace { Desktop, Stage }        // right on the screen, or in the big arena

    // =========================================================================
    // THE BIG ARENA "THIÊN VÂN ĐÀI": four screens large, seen through a camera that flies along with the mascot.
    // Lengths are arena units; the picture shows 1.2 pixels for each of them.
    // =========================================================================
    internal static class PkStage
    {
        public const string Name = "Thiên Vân Đài";
        public const float Width = 3200f, Height = 1800f;

        // The floor inside the golden border, clockwise and without dents. Nobody leaves it.
        private static readonly PointF[] Floor = Points(660, 424, 2540, 424, 2740, 452, 2904, 536, 3000, 670, 3060, 860, 3096, 1080, 3100, 1240,
            3070, 1380, 2980, 1490, 2800, 1564, 2540, 1584, 660, 1584, 410, 1564, 220, 1490, 130, 1380, 100, 1240, 104, 1080, 140, 860, 200, 670, 296, 536, 460, 452);

        public static readonly PointF[] Nests = Points(350, 960, 2850, 960, 660, 600, 2540, 600, 720, 1400, 2480, 1400, 1600, 540, 1600, 1480, 1040, 960, 2160, 960);
        public static readonly PointF[] Braziers = Points(276, 380, 2920, 380, 290, 1416, 2930, 1412);

        private static PointF[] Points(params int[] v)
        {
            PointF[] p = new PointF[v.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new PointF(v[i * 2], v[i * 2 + 1]);
            return p;
        }

        // The place itself, or the nearest one on the floor.
        public static PointF Keep(float x, float y)
        {
            bool inside = true;
            float best = float.MaxValue;
            PointF at = new PointF(x, y);
            for (int i = 0; i < Floor.Length; i++)
            {
                PointF a = Floor[i], b = Floor[(i + 1) % Floor.Length];
                float ex = b.X - a.X, ey = b.Y - a.Y;
                if (ex * (y - a.Y) - ey * (x - a.X) < 0f) inside = false;
                float t = Math.Max(0f, Math.Min(1f, ((x - a.X) * ex + (y - a.Y) * ey) / (ex * ex + ey * ey)));
                float px = a.X + ex * t, py = a.Y + ey * t, far = (px - x) * (px - x) + (py - y) * (py - y);
                if (far >= best) continue;
                best = far;
                at = new PointF(px, py);
            }
            return inside ? new PointF(x, y) : at;
        }
    }

    // The picture of the big arena at the size it has on this screen. Only there while somebody fights in it.
    internal sealed class PkScenery : IDisposable
    {
        public readonly int Width, Height;
        private readonly Bitmap _picture;
        private readonly BitmapData _data;
        private bool _gone;

        public PkScenery(float pixelsPerUnit)
        {
            // On a Full HD screen that is exactly the size of the picture itself: 3840 x 2160.
            Width = (int)Math.Ceiling(PkStage.Width * pixelsPerUnit - 0.05f);
            Height = (int)Math.Ceiling(PkStage.Height * pixelsPerUnit - 0.05f);
            _picture = AssetLoader.LoadAt("arena_thienvandai.jpg", Width, Height);
            _data = _picture.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        }

        public static Bitmap Small(int width, int height) { return AssetLoader.LoadAt("arena_thienvandai_small.jpg", width, height); }

        // Lays the part that starts at (left, top) underneath everything else.
        public unsafe void Lay(LayeredCanvas canvas, int left, int top)
        {
            int columns = Math.Min(canvas.Width, Width - left);
            canvas.Add(0, Math.Min(canvas.Height, Height - top), delegate(int from, int to)
            {
                for (int y = from; y < to; y++)
                    CopyMemory((IntPtr)canvas.Row(y), new IntPtr(_data.Scan0.ToInt64() + (long)(top + y) * _data.Stride + left * 4L), new UIntPtr((uint)columns * 4u));
            });
        }

        public void Dispose()
        {
            if (_gone) return;
            _gone = true;
            _picture.UnlockBits(_data);
            _picture.Dispose();
        }

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
        private static extern void CopyMemory(IntPtr to, IntPtr from, UIntPtr bytes);
    }
}
