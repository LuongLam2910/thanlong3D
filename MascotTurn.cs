using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DesktopDragon3D
{
    // Which way something points, seen from above: 0 = right, 90 degrees = at the viewer, 180 degrees = left.
    internal struct Heading
    {
        public float Angle, Cos, Sin;

        public static Heading Of(float angle)
        {
            Heading h = new Heading();
            h.Angle = angle;
            if (angle < 0.0005f) h.Cos = 1f;
            else if (angle > TurnMotion.Left - 0.0005f) h.Cos = -1f;
            else { h.Cos = (float)Math.Cos(angle); h.Sin = (float)Math.Sin(angle); }
            return h;
        }

        // The same for any angle, also those that point away from the viewer.
        public static Heading Round(float angle)
        {
            Heading h = new Heading();
            h.Angle = angle;
            h.Cos = (float)Math.Cos(angle);
            h.Sin = (float)Math.Sin(angle);
            return h;
        }

        // +1 while the right side of the body is the one the viewer sees, -1 for the left side.
        public float NearSide { get { return Cos >= 0f ? 1f : -1f; } }

        // How near a limb on that side is: 0 = on the far side of the body, 1 = on the near side.
        public float Nearness(float side) { return 0.5f + 0.5f * side * Cos; }
    }

    // =========================================================================
    // TURNING AROUND. A mascot never flips: its nose swings past the viewer, softly at the start and at the end.
    // The last second is remembered, so neck, body and tail can follow the head one after the other.
    // =========================================================================
    internal sealed class TurnMotion
    {
        public const float Left = (float)Math.PI;
        private const float Haste = 12.5f, Tick = 1f / 240f;
        private const int Length = 256;

        private readonly float[] _past = new float[Length];
        private int _now;
        private float _angle, _speed, _left, _still = 10f;

        public void Reset(float facing)
        {
            _angle = facing >= 0f ? 0f : Left;
            _speed = 0f;
            _still = 10f;
            for (int i = 0; i < Length; i++) _past[i] = _angle;
        }

        // Fixed steps, so a turn looks the same at 60 and at 240 pictures a second.
        public void Step(float dt, float facing)
        {
            float goal = facing >= 0f ? 0f : Left;
            _left += Math.Min(dt, 0.5f);
            while (_left >= Tick)
            {
                _left -= Tick;
                _speed += ((goal - _angle) * Haste * Haste - 2f * Haste * _speed) * Tick;
                _angle = Math.Max(0f, Math.Min(Left, _angle + _speed * Tick));
                if (Math.Abs(goal - _angle) < 0.004f && Math.Abs(_speed) < 0.06f)
                {
                    _angle = goal;
                    _speed = 0f;
                    _still = Math.Min(10f, _still + Tick);
                }
                else _still = 0f;
                _now = (_now + 1) % Length;
                _past[_now] = _angle;
            }
        }

        // Is anything that follows the head by at most this many seconds still on its way around?
        public bool Moving(float delay) { return _still <= delay + 3f * Tick; }

        public float At(float delay)
        {
            float back = Math.Max(0f, Math.Min(Length - 2.01f, (delay - _left) / Tick));
            int i = (int)back;
            float a = _past[(_now - i + Length) % Length], b = _past[(_now - i - 1 + Length) % Length];
            return a + (b - a) * (back - i);
        }

        public Heading HeadingAt(float delay) { return Heading.Of(At(delay)); }
    }

    // =========================================================================
    // HOW FAR A FLAT PICTURE BULGES: thick in the middle, thin at its outline. With this a body part painted from
    // the side has a left and a right half, and can be turned like something solid.
    // =========================================================================
    internal sealed class Relief
    {
        private const int Cells = 48;
        private const float Deepest = 0.17f;        // half of the greatest thickness, in widths of the picture

        private readonly int _w, _h;
        private readonly float[] _deep;
        private readonly bool[] _solid;
        private readonly float[] _from, _to;            // per row: where the picture begins and ends, 0..1
        private readonly float[] _skinFrom, _skinTo;    // the same without whiskers and loose hairs

        private static readonly ConditionalWeakTable<Bitmap, Relief> Known = new ConditionalWeakTable<Bitmap, Relief>();

        public static Relief Of(Bitmap art)
        {
            return Known.GetValue(art, delegate(Bitmap b) { return new Relief(b); });
        }

        private Relief(Bitmap art)
        {
            _w = Cells;
            _h = Math.Max(4, (int)Math.Round(Cells * (double)art.Height / art.Width));
            _solid = new bool[_w * _h];
            _from = new float[_h];
            _to = new float[_h];
            _skinFrom = new float[_h];
            _skinTo = new float[_h];
            float[] first = new float[_w * _h], last = new float[_w * _h];      // per cell: where the picture begins and ends in it
            ReadOutline(art, first, last);

            // Distance to the outline, in widths of the picture.
            const float far = 9f, side = 1f / Cells, corner = 1.414f / Cells;
            float[] d = new float[_w * _h];
            for (int i = 0; i < d.Length; i++) d[i] = _solid[i] ? far : 0f;
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                {
                    float v = d[y * _w + x];
                    v = Math.Min(v, Math.Min(Near(d, x - 1, y) + side, Near(d, x, y - 1) + side));
                    d[y * _w + x] = Math.Min(v, Math.Min(Near(d, x - 1, y - 1) + corner, Near(d, x + 1, y - 1) + corner));
                }
            for (int y = _h - 1; y >= 0; y--)
                for (int x = _w - 1; x >= 0; x--)
                {
                    float v = d[y * _w + x];
                    v = Math.Min(v, Math.Min(Near(d, x + 1, y) + side, Near(d, x, y + 1) + side));
                    d[y * _w + x] = Math.Min(v, Math.Min(Near(d, x + 1, y + 1) + corner, Near(d, x - 1, y + 1) + corner));
                }

            // The body is what lies close to somewhere thick; whiskers, horns and loose hairs are not.
            for (int y = 0; y < _h; y++)
            {
                _skinFrom[y] = 1f;
                _skinTo[y] = 0f;
                for (int x = 0; x < _w; x++)
                {
                    if (!_solid[y * _w + x]) continue;
                    bool thick = false;
                    for (int j = -2; j <= 2; j++)
                        for (int i = -2; i <= 2; i++) thick |= Near(d, x + i, y + j) > side * 2.5f;
                    if (!thick) continue;
                    _skinFrom[y] = Math.Min(_skinFrom[y], first[y * _w + x]);
                    _skinTo[y] = Math.Max(_skinTo[y], last[y * _w + x]);
                }
            }
            CloseEmptyRows(_skinFrom, _skinTo);

            // Round edges, a broad back, no steps.
            for (int i = 0; i < d.Length; i++) d[i] = Deepest * (float)Math.Sin(Math.Min(1f, Math.Max(0f, d[i] - side * 0.5f) / Deepest) * Math.PI * 0.5);
            _deep = new float[d.Length];
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                {
                    float sum = 0f;
                    for (int j = -1; j <= 1; j++)
                        for (int i = -1; i <= 1; i++) sum += Near(d, x + i, y + j);
                    _deep[y * _w + x] = sum / 9f;
                }
        }

        private float Near(float[] d, int x, int y)
        {
            return x < 0 || y < 0 || x >= _w || y >= _h ? 0f : d[y * _w + x];
        }

        private void ReadOutline(Bitmap art, float[] first, float[] last)
        {
            BitmapData bits = art.LockBits(new Rectangle(0, 0, art.Width, art.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int[] row = new int[art.Width];
                int[] sum = new int[_w * _h], seen = new int[_w * _h];
                for (int i = 0; i < _h; i++) { _from[i] = 1f; _to[i] = 0f; }
                for (int y = 0; y < art.Height; y++)
                {
                    Marshal.Copy(new IntPtr(bits.Scan0.ToInt64() + (long)y * bits.Stride), row, 0, row.Length);
                    int line = Math.Min(_h - 1, y * _h / art.Height), at = line * _w;
                    for (int x = 0; x < row.Length; x++)
                    {
                        int cell = at + x * _w / row.Length, a = (int)((uint)row[x] >> 24);
                        sum[cell] += a;
                        seen[cell]++;
                        if (a < 40) continue;
                        float left = x / (float)row.Length, right = (x + 1) / (float)row.Length;
                        _from[line] = Math.Min(_from[line], left);
                        _to[line] = Math.Max(_to[line], right);
                        if (last[cell] == 0f || left < first[cell]) first[cell] = left;
                        last[cell] = Math.Max(last[cell], right);
                    }
                }
                for (int i = 0; i < sum.Length; i++) _solid[i] = sum[i] > 110 * seen[i];
                CloseEmptyRows(_from, _to);
            }
            finally { art.UnlockBits(bits); }
        }

        // Empty rows close in on the middle of the nearest row that has something.
        private static void CloseEmptyRows(float[] from, float[] to)
        {
            for (int i = 1; i < from.Length; i++) if (from[i] > to[i] && from[i - 1] <= to[i - 1]) from[i] = to[i] = (from[i - 1] + to[i - 1]) * 0.5f;
            for (int i = from.Length - 2; i >= 0; i--) if (from[i] > to[i]) from[i] = to[i] = (from[i + 1] + to[i + 1]) * 0.5f;
        }

        // Where the body in the picture begins and ends at one height.
        public void Outline(float v, out float from, out float to)
        {
            float y = Math.Max(0f, Math.Min(_h - 1.001f, v * _h - 0.5f));
            int i = (int)y;
            y -= i;
            from = _skinFrom[i] + (_skinFrom[i + 1] - _skinFrom[i]) * y;
            to = _skinTo[i] + (_skinTo[i + 1] - _skinTo[i]) * y;
        }

        // Where the picture begins and ends between two heights, taken wide enough that nothing is cut off.
        public void Span(float top, float bottom, out float from, out float to)
        {
            int first = Math.Max(0, Math.Min(_h - 1, (int)(top * _h) - 1)), last = Math.Max(0, Math.Min(_h - 1, (int)(bottom * _h) + 1));
            from = 1f;
            to = 0f;
            for (int i = first; i <= last; i++)
            {
                from = Math.Min(from, _from[i]);
                to = Math.Max(to, _to[i]);
            }
        }

        // u, v: 0..1 across the picture.
        public float At(float u, float v)
        {
            float x = Math.Max(0f, Math.Min(_w - 1.001f, u * _w - 0.5f)), y = Math.Max(0f, Math.Min(_h - 1.001f, v * _h - 0.5f));
            int ix = (int)x, iy = (int)y, i = iy * _w + ix;
            x -= ix;
            y -= iy;
            return (_deep[i] * (1f - x) + _deep[i + 1] * x) * (1f - y) + (_deep[i + _w] * (1f - x) + _deep[i + _w + 1] * x) * y;
        }
    }

    // The parts of the renderer that draw a mascot while it turns around.
    internal partial class Dragon3DRenderer
    {
        protected readonly TurnMotion _turn = new TurnMotion();

        // An upright frame for something that points along "pitch" (positive = down) while it is turned to h. S is the side the viewer sees.
        protected static GearFrame TurnedFrame(float x, float y, float pitch, Heading h, float scale)
        {
            float cos = (float)Math.Cos(pitch), sin = (float)Math.Sin(pitch), near = h.NearSide;
            GearFrame f = new GearFrame();
            f.O = new V3(x, y, 0f);
            f.F = new V3(cos * h.Cos, sin, cos * h.Sin);
            f.U = new V3(sin * h.Cos, -cos, sin * h.Sin);
            f.S = new V3(-h.Sin * near, 0f, h.Cos * near);
            f.Scale = scale;
            return f;
        }

        // ------------------------------------------------------------ solid pictures

        protected const int SolidMost = 34;
        private const float Lining = 0.24f;     // how far towards the middle the skin under small holes is taken from
        protected readonly V3[,] _sheet = new V3[SolidMost, SolidMost];      // [row, column]: the plane in the middle of the part, on screen
        protected readonly V3[] _sheetSide = new V3[SolidMost];              // per row: towards the right side of the body
        protected readonly float[,] _sheetU = new float[SolidMost, SolidMost];
        protected readonly float[] _sheetV = new float[SolidMost];
        private readonly float[,,] _solidX = new float[2, SolidMost, SolidMost], _solidY = new float[2, SolidMost, SolidMost];

        // Spreads the columns of a row from outline to outline, close together at both ends where the body rounds off.
        // Both halves meet exactly at the outline, so there is no gap between them when it is seen from the front.
        // The first and the last column lie further out: they hold whatever sticks out between two rows, thin as a fin.
        protected void SpreadColumns(Relief relief, int row, int rows, int columns, float left, float right)
        {
            float from, to;
            relief.Span(_sheetV[Math.Max(0, row - 1)], _sheetV[Math.Min(rows - 1, row + 1)], out from, out to);
            _sheetU[row, 0] = from = Math.Max(left, Math.Min(right, from));
            _sheetU[row, columns - 1] = to = Math.Max(from, Math.Min(right, to));
            float skinFrom, skinTo;
            relief.Outline(_sheetV[row], out skinFrom, out skinTo);
            skinFrom = Math.Max(from, Math.Min(to, skinFrom));
            skinTo = Math.Max(skinFrom, Math.Min(to, skinTo));
            for (int c = 1; c < columns - 1; c++)
                _sheetU[row, c] = skinFrom + (skinTo - skinFrom) * (0.5f - 0.5f * (float)Math.Cos(Math.PI * (c - 1) / (columns - 3)));
        }

        // Draws the part laid out in _sheet as a closed body whose two halves carry the same picture.
        // width: width of the picture on screen. focus: how strongly near things grow; the smaller, the stronger.
        protected void DrawSolid(PremulTextureBuffer tex, Relief relief, int rows, int columns, float width, PointF origin, float focus, int clipW, int clipH)
        {
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    float deep = c < 2 || c > columns - 3 ? 0f : relief.At(_sheetU[r, c], _sheetV[r]) * width;
                    for (int half = 0; half < 2; half++)
                    {
                        V3 p = _sheet[r, c] + _sheetSide[r] * (half == 0 ? deep : -deep);
                        float grow = 1f + Range(p.Z / focus, -0.3f, 0.3f);
                        _solidX[half, r, c] = origin.X + (p.X - origin.X) * grow;
                        _solidY[half, r, c] = origin.Y + (p.Y - origin.Y) * grow;
                    }
                }

            float um = tex.Width - 1.001f, vm = tex.Height - 1.001f;
            bool frontLast = _sheet[rows / 2, columns - 1].Z >= _sheet[rows / 2, 0].Z;
            // Seen from the front, the picture has small holes along its edge. The skin next to them is laid underneath first.
            bool lined = Math.Abs(_sheetSide[rows / 2].Z) < 0.8f;
            for (int i = lined ? 1 - columns : 0; i < columns - 1; i++)
            {
                bool lining = i < 0;
                int at = lining ? i + columns - 1 : i, c = frontLast ? at : columns - 2 - at;
                if (lining && (c == 0 || c == columns - 2)) continue;
                for (int half = 0; half < 2; half++)
                    for (int r = 0; r < rows - 1; r++)
                    {
                        float x0 = _solidX[half, r, c], y0 = _solidY[half, r, c], x1 = _solidX[half, r, c + 1], y1 = _solidY[half, r, c + 1];
                        float x2 = _solidX[half, r + 1, c + 1], y2 = _solidY[half, r + 1, c + 1], x3 = _solidX[half, r + 1, c], y3 = _solidY[half, r + 1, c];
                        // Only what looks at the viewer: the right half unmirrored, the left half mirrored.
                        float area = (x2 - x0) * (y3 - y1) - (x3 - x1) * (y2 - y0);
                        if (half == 0 ? area <= 0f : area >= 0f) continue;
                        float v0 = _sheetV[r] * vm, v1 = _sheetV[r + 1] * vm;
                        float u0 = _sheetU[r, c] * um, u1 = _sheetU[r, c + 1] * um, u2 = _sheetU[r + 1, c + 1] * um, u3 = _sheetU[r + 1, c] * um;
                        if (lining)
                        {
                            float mid0 = (_sheetU[r, 1] + _sheetU[r, columns - 2]) * 0.5f * um, mid1 = (_sheetU[r + 1, 1] + _sheetU[r + 1, columns - 2]) * 0.5f * um;
                            u0 += (mid0 - u0) * Lining;
                            u1 += (mid0 - u1) * Lining;
                            u2 += (mid1 - u2) * Lining;
                            u3 += (mid1 - u3) * Lining;
                        }
                        RasterizeTexturedTri(x0, y0, u0, v0, x1, y1, u1, v0, x2, y2, u2, v1, tex, clipW, clipH);
                        RasterizeTexturedTri(x0, y0, u0, v0, x2, y2, u2, v1, x3, y3, u3, v1, tex, clipW, clipH);
                    }
            }
        }

        // Lays out a stiff picture: left/top/width/height in the units of the frame (Y down).
        // aside: how far it sits from the middle of the body, positive = on the right side.
        protected void LaySolid(Relief relief, GearFrame f, Heading h, float left, float top, float width, float height, float aside, int cells)
        {
            V3 right = new V3(-h.Sin, 0f, h.Cos);
            for (int r = 0; r <= cells; r++) _sheetV[r] = r / (float)cells;
            for (int r = 0; r <= cells; r++)
            {
                _sheetSide[r] = right;
                SpreadColumns(relief, r, cells + 1, cells + 1, 0f, 1f);
                for (int c = 0; c <= cells; c++)
                    _sheet[r, c] = f.O + (f.F * (left + width * _sheetU[r, c]) - f.U * (top + height * _sheetV[r]) + right * aside) * f.Scale;
            }
        }

        // ------------------------------------------------------------ the dragon's spine in space

        private const float JointLag = 0.011f;      // seconds each joint follows the one before it
        private const float TurnGust = 120f;        // pixels a second: while a joint swings around, the air stretches it out behind the head
        private readonly Heading[] _way = new Heading[MaxSpineJoints];       // where each joint points, seen from above
        private readonly float[] _pitch = new float[MaxSpineJoints];         // and how steeply, in degrees, positive = down
        private readonly float[] _backS = new float[MaxSpineJoints];         // from the joint before it to this one, along its heading
        private readonly float[] _backY = new float[MaxSpineJoints];         // the same, down the screen
        private readonly float[] _depth = new float[MaxSpineJoints];         // towards the viewer, 0 = the head

        // Wind from the front in pixels a second: stretches a dragon that hovers on the spot.
        public float Breeze;

        // Pitch of an angle on screen, whichever way the mascot looks: positive = down.
        protected float PitchOnScreen(float screenDeg)
        {
            float a = (float)Math.IEEERemainder(FacingSign >= 0f ? screenDeg : 180f - screenDeg, 360.0);
            return a > 90f ? 180f - a : (a < -90f ? -180f - a : a);
        }

        // Takes over a pose that was written straight into the joints.
        private void ReadSpine()
        {
            _home = false;
            _slipAge = SlipLasts;
            _turn.Reset(FacingSign);
            Heading h = _turn.HeadingAt(0f);
            for (int i = 0; i < MaxSpineJoints; i++)
            {
                _way[i] = h;
                _depth[i] = 0f;
                _pitch[i] = PitchOnScreen(Jang[i]);
                if (i == 0) continue;
                _backS[i] = (Jx[i] - Jx[i - 1]) * h.Cos;
                _backY[i] = Jy[i] - Jy[i - 1];
            }
        }

        private bool SpineTurning(int jointCount) { return _turn.Moving(jointCount * JointLag); }

        private V3 Along(int i)
        {
            float a = _pitch[i] * (float)(Math.PI / 180.0), cos = (float)Math.Cos(a);
            return new V3(cos * _way[i].Cos, (float)Math.Sin(a), cos * _way[i].Sin);
        }

        private V3 Dorsal(int i)
        {
            float a = _pitch[i] * (float)(Math.PI / 180.0), sin = (float)Math.Sin(a);
            return new V3(sin * _way[i].Cos, -(float)Math.Cos(a), sin * _way[i].Sin);
        }

        // The side of the body the viewer sees at that joint.
        private V3 NearFlank(int i)
        {
            float near = _way[i].NearSide;
            return new V3(-_way[i].Sin * near, 0f, _way[i].Cos * near);
        }

        // The head as it is shown: lifted a little, more when it roars.
        private GearFrame HeadFrame(float x, float y, float hs)
        {
            float awake = Math.Max(0f, 1f - SleepBlend);
            float pitch = _pitch[0] - (9.5f + 26.5f * _roarLiftBlend) * awake;
            return TurnedFrame(x, y, pitch * (float)(Math.PI / 180.0), _way[0], hs);
        }

        // ------------------------------------------------------------ the body as a round trunk

        private const int TubePoints = 11;
        private static readonly float[] TubeHeight = { 9f, 1f, 0.92f, 0.71f, 0.38f, 0f, -0.38f, -0.71f, -0.92f, -1f, -9f };   // in body radii; 9 = edge of the picture
        private readonly V3[] _tubeAt = new V3[MeshStations], _tubeUp = new V3[MeshStations], _tubeUp2 = new V3[MeshStations], _tubeRight = new V3[MeshStations];
        private readonly float[] _tubeJoint = new float[MeshStations];
        private readonly float[,] _tubeV = new float[MeshStations, TubePoints];
        private readonly float[,,] _tubeX = new float[2, MeshStations, TubePoints], _tubeY = new float[2, MeshStations, TubePoints];

        // Trunk radius as a share of the full one, from the tail tip (0) to the neck (1); the tail plume is nearly flat.
        private static float TrunkShape(float along)
        {
            float join = BodyMeta.PlumeLen / BodyMeta.TexW;
            if (along >= join) return BodyMeta.JoinThick + (1f - BodyMeta.JoinThick) * (along - join) / (1f - join);
            return BodyMeta.JoinThick * (0.15f + 0.85f * along / join);
        }

        private void LayTrunk(int winX, int winY, float scale, int jointCount)
        {
            _arcLen[0] = 0f;
            for (int k = 1; k < jointCount; k++)
            {
                int j = jointCount - 1 - k;
                float dx = Jx[j] - Jx[j + 1], dy = Jy[j] - Jy[j + 1], dz = _depth[j] - _depth[j + 1];
                _arcLen[k] = _arcLen[k - 1] + (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            }
            float total = Math.Max(1f, _arcLen[jointCount - 1]);
            int seg = 0;
            for (int s = 0; s < MeshStations; s++)
            {
                float at = s / (float)(MeshStations - 1) * total;
                while (seg < jointCount - 2 && _arcLen[seg + 1] < at) seg++;
                float d0 = _arcLen[seg], d1 = _arcLen[seg + 1], t = d1 > d0 + 0.0001f ? (at - d0) / (d1 - d0) : 0f;
                int j1 = jointCount - 1 - seg, j2 = j1 - 1, j0 = Math.Min(jointCount - 1, j1 + 1), j3 = Math.Max(0, j2 - 1);
                _tubeAt[s] = new V3(
                    CatmullRom(Jx[j0], Jx[j1], Jx[j2], Jx[j3], t) - winX,
                    CatmullRom(Jy[j0], Jy[j1], Jy[j2], Jy[j3], t) - winY,
                    CatmullRom(_depth[j0], _depth[j1], _depth[j2], _depth[j3], t));
                _mz[s] = Jz[j1] * (1f - t) + Jz[j2] * t;
                _tubeJoint[s] = j1 - t;
                float da = (float)Math.IEEERemainder(_way[j2].Angle - _way[j1].Angle, Math.PI * 2.0);
                Heading h = Heading.Round(_way[j1].Angle + da * t);
                _tubeRight[s] = new V3(-h.Sin, 0f, h.Cos);
            }
            for (int s = 0; s < MeshStations; s++)
            {
                V3 along = (_tubeAt[Math.Min(MeshStations - 1, s + 1)] - _tubeAt[Math.Max(0, s - 1)]).Unit();
                _tubeUp[s] = V3.Cross(along, _tubeRight[s]).Unit();
            }
            for (int pass = 0; pass < 4; pass++)
            {
                for (int s = 0; s < MeshStations; s++)
                    _tubeUp2[s] = s == 0 || s == MeshStations - 1 ? _tubeUp[s] : (_tubeUp[s - 1] * 0.25f + _tubeUp[s] * 0.5f + _tubeUp[s + 1] * 0.25f).Unit();
                Array.Copy(_tubeUp2, _tubeUp, MeshStations);
            }

            float full = 35f * scale * (UseStarRegaliaDefaults ? DragonCatalog.Get(_dragonStar).BodyThickRatio : 1f);
            float perTexel = full / Math.Max(1f, BodyMeta.Thick), above = BodyMeta.CenterY, below = BodyMeta.CenterY - BodyMeta.TexH;
            for (int s = 0; s < MeshStations; s++)
            {
                float radius = 0.5f * BodyMeta.Thick * TrunkShape(s / (float)(MeshStations - 1));
                // What lies further back is a little smaller.
                float size = perTexel * (1f + _mz[s] * 0.07f) * (1f + Range(_tubeAt[s].Z / (700f * scale), -0.3f, 0.2f));
                for (int p = 0; p < TubePoints; p++)
                {
                    float y = p == 0 ? above : (p == TubePoints - 1 ? below : TubeHeight[p] * radius);
                    float z = Math.Abs(y) >= radius ? 0f : (float)Math.Sqrt(radius * radius - y * y);
                    // Along the ridge and the belly both halves meet; the skin there is taken from a little further in, where it has no holes.
                    float skinY = Math.Abs(y) == radius ? y * 0.93f : y;
                    _tubeV[s, p] = (BodyMeta.CenterY - skinY) / BodyMeta.TexH;
                    V3 skin = _tubeAt[s] + _tubeUp[s] * (y * size), out_ = _tubeRight[s] * (z * size);
                    _tubeX[0, s, p] = skin.X + out_.X; _tubeY[0, s, p] = skin.Y + out_.Y;
                    _tubeX[1, s, p] = skin.X - out_.X; _tubeY[1, s, p] = skin.Y - out_.Y;
                }
            }
        }

        // The trunk between two joints, tail end first; its shadow falls on whatever was drawn before.
        private void DrawTrunk(PremulTextureBuffer tex, int tailJoint, int headJoint, float scale, int clipW, int clipH, bool shadow)
        {
            int first = MeshStations, last = -1;
            for (int s = 0; s < MeshStations; s++)
            {
                if (_tubeJoint[s] > tailJoint + 0.51f || _tubeJoint[s] < headJoint - 0.51f) continue;
                first = Math.Min(first, s);
                last = Math.Max(last, s);
            }
            if (last < 0) return;
            first = Math.Max(0, first - 1);
            last = Math.Min(MeshStations - 1, last + 1);
            DrawTrunkStations(tex, first, last, scale, clipW, clipH, shadow);
        }

        // Exact station interval [firstStation .. lastStation - 1] with zero overlap across adjacent spans.
        private void DrawTrunkStations(PremulTextureBuffer tex, int first, int last, float scale, int clipW, int clipH, bool shadow)
        {
            if (first >= last) return;
            float um = tex.Width - 1.001f, vm = tex.Height - 1.001f;
            for (int pass = shadow ? 0 : 1; pass < 2; pass++)
                for (int s = first; s < last; s++)
                {
                    float u0 = s / (float)(MeshStations - 1) * um, u1 = (s + 1) / (float)(MeshStations - 1) * um;
                    for (int half = 0; half < 2; half++)
                        for (int p = 0; p < TubePoints - 1; p++)
                        {
                            float x0 = _tubeX[half, s, p], y0 = _tubeY[half, s, p], x1 = _tubeX[half, s + 1, p], y1 = _tubeY[half, s + 1, p];
                            float x2 = _tubeX[half, s + 1, p + 1], y2 = _tubeY[half, s + 1, p + 1], x3 = _tubeX[half, s, p + 1], y3 = _tubeY[half, s, p + 1];
                            float area = (x2 - x0) * (y3 - y1) - (x3 - x1) * (y2 - y0);
                            if (half == 0 ? area <= 0f : area >= 0f) continue;
                            float v0 = _tubeV[s, p] * vm, v1 = _tubeV[s + 1, p] * vm, v2 = _tubeV[s + 1, p + 1] * vm, v3 = _tubeV[s, p + 1] * vm;
                            if (pass == 0)
                            {
                                float sx = 4f * scale, sy = 15f * scale;
                                RasterizeShadowTri(x0 + sx, y0 + sy, u0, v0, x1 + sx, y1 + sy, u1, v1, x2 + sx, y2 + sy, u1, v2, tex, clipW, clipH);
                                RasterizeShadowTri(x0 + sx, y0 + sy, u0, v0, x2 + sx, y2 + sy, u1, v2, x3 + sx, y3 + sy, u0, v3, tex, clipW, clipH);
                            }
                            else
                            {
                                RasterizeTexturedTri(x0, y0, u0, v0, x1, y1, u1, v1, x2, y2, u1, v2, tex, clipW, clipH);
                                RasterizeTexturedTri(x0, y0, u0, v0, x2, y2, u1, v2, x3, y3, u0, v3, tex, clipW, clipH);
                            }
                        }
                }
            CompositeMeshLayer();
        }

        // Body, legs and everything on them while the turn runs down the spine. The part that still points the old way
        // lies behind the part that has come around, so it is drawn first, with all it carries.
        private void DrawTurningTrunk(DragonPaletteSprites sprites, int slots, int winX, int winY, float scale, int jointCount,
            int armor, int robe, int claw, LegSet legs, int clipW, int clipH)
        {
            BeginMeshLayer(clipW, clipH);
            Array.Clear(_shadowStamp, 0, _shadowStamp.Length);
            LayTrunk(winX, winY, scale, jointCount);

            float full = 35f * scale * (UseStarRegaliaDefaults ? DragonCatalog.Get(_dragonStar).BodyThickRatio : 1f) / Math.Max(1f, BodyMeta.Thick);
            float drawn = Math.Max(4f, (float)Math.Round(full * ArtRatio * 50f)) / 50f;
            Bitmap strip = sprites.BodyStrip;
            SkinSurface skin = GetSurface(slots, strip, Math.Max(64f, strip.Width * drawn), Math.Max(16f, strip.Height * drawn));
            for (int c = 0; c < skin.Columns; c++)
            {
                int s = Math.Min(MeshStations - 1, c * MeshStations / skin.Columns);
                V3 along = (_tubeAt[Math.Min(MeshStations - 1, s + 1)] - _tubeAt[Math.Max(0, s - 1)]).Unit();
                skin.AimColumn(c, along.X, along.Y, -_tubeUp[s].X, -_tubeUp[s].Y);
            }
            PremulTextureBuffer tex = skin.Light(Target, _style, _animTime, 1f, 1f / Math.Max(0.5f, scale), 3);

            if (Loose)
            {
                DrawTrunkAtHome(sprites, slots, tex, winX, winY, scale, jointCount, armor, robe, claw, legs, clipW, clipH);
                return;
            }
            int tail = jointCount - 1;
            while (tail >= 0)
            {
                int head = tail;
                while (head > 0 && _way[head - 1].NearSide == _way[tail].NearSide) head--;
                for (int k = 0; k < 2; k++) DrawLeg(sprites.Leg, slots, winX, winY, k == 1, -_way[tail].NearSide, legs, head, tail, armor, claw, clipW, clipH);
                DrawTrunk(tex, tail, head, scale, clipW, clipH, true);
                if (armor > 0) DrawSpineArmor(winX, winY, jointCount, scale, armor, head, tail);
                if (robe > 0)
                {
                    DrawSash(winX, winY, jointCount, scale, robe, head, tail);
                    int collar = CollarJoint(jointCount);
                    if (collar >= head && collar <= tail) DrawCollar(winX, winY, jointCount, scale, robe);
                }
                for (int k = 0; k < 2; k++) DrawLeg(sprites.Leg, slots, winX, winY, k == 1, _way[tail].NearSide, legs, head, tail, armor, claw, clipW, clipH);
                tail = head - 1;
            }
        }
    }
}
