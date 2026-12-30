using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading.Tasks;

namespace DesktopDragon3D
{
    // =========================================================================
    // TELEPORT VORTEX: PLAYED WHEN A MASCOT ENTERS A PK ROOM
    // The vortex opens, the mascot flies out of it head first, then it closes.
    // Whatever has not passed through the vortex yet is cut away.
    // =========================================================================
    internal sealed class PortalEntrance : IDisposable
    {
        private const float OpenTime = 1.00f;
        private const float EmergeStart = 0.90f;
        private const float EmergeTime = 2.40f;
        private const float CloseTime = 1.00f;
        private const float Swirl = 0.65f;          // how fast everything inside the portal turns
        public const float Duration = EmergeStart + EmergeTime + CloseTime;

        public readonly float X, Y;         // screen position of the vortex
        public readonly float Facing;       // +1: the mascot comes out to the right, -1: to the left
        private readonly float _radius, _lead, _travel;
        private readonly int _side;                 // of the pictures below, in screen pixels
        // A violet and cyan tunnel stands out behind every mascot; its rim takes the mascot's own colour.
        private static readonly Color Deep = Color.FromArgb(96, 36, 200);
        private static readonly Color Arm = Color.FromArgb(178, 92, 255);
        private static readonly Color Light = Color.FromArgb(80, 225, 255);
        private readonly Color _primary, _glow;
        private readonly PortalSpace _space;
        private readonly PortalSurface _surface;    // the ring and the tunnel
        private readonly Bitmap _sharp;             // between portal and mascot: lightning, sparks, passing parts
        private readonly Bitmap _back;              // behind the portal: the far side of everything that circles it
        private readonly Bitmap _cloud, _mist;      // soft parts at half size: behind and in front of the mascot
        private float _t;
        private int _frame;
        private float _cloudOpen;

        public PortalEntrance(float x, float y, float facing, float scale, float travel, RealmInfo realm)
        {
            X = x;
            Y = y;
            Facing = facing >= 0f ? 1f : -1f;
            _travel = travel;
            _lead = 140f * Math.Max(0.6f, scale);       // the head reaches this far ahead of its joint
            _radius = Math.Max(160f, Math.Min(300f, 255f * scale));
            _primary = realm.PrimaryColor;
            _glow = realm.GlowColor;
            int side = (int)Math.Ceiling(_radius * 3.3f);
            side += side & 1;
            _side = side;
            _space = new PortalSpace(Facing, _radius);
            _surface = new PortalSurface(_space, _radius, _primary, _glow, Light);
            _sharp = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
            _back = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
            _cloud = new Bitmap(side / 2, side / 2, PixelFormat.Format32bppPArgb);
            _mist = new Bitmap(side / 2, side / 2, PixelFormat.Format32bppPArgb);
        }

        // Length of flight needed until the tail is out too.
        public static float TravelFor(float scale, int jointCount, MascotKind kind)
        {
            return kind != MascotKind.Dragon ? 360f * scale : (10.6f * jointCount + 110f) * scale;
        }

        // Paints the shared textures ahead of time, so the first room entry does not stutter.
        public static void Warm()
        {
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(PortalEntrance).TypeHandle);
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(PortalSurface).TypeHandle);
            });
        }

        // Side of the mascot's window while the vortex is on screen: the big portal and the whole flight must fit.
        public int CanvasSize
        {
            get { return Math.Max(1100, Math.Min(1700, (int)Math.Ceiling(_radius * 3.3f + _travel))); }
        }

        // Turning time: the animations inside run on this, so they can be slowed without changing the schedule.
        private float Spin { get { return _t * Swirl; } }

        public void Step(float dt) { _t += dt; }

        public bool Done { get { return _t >= Duration; } }
        public bool ShowHud { get { return Emerged > 0.7f; } }

        private float Emerged
        {
            get
            {
                float e = Clamp01((_t - EmergeStart) / EmergeTime);
                return e * e * (3f - 2f * e);
            }
        }

        // Where the flight ends when nothing else decides it.
        public PointF Exit { get { return new PointF(X + Facing * _travel, Y); } }

        // Head position on the way from inside the vortex to "end".
        public PointF Head(PointF end)
        {
            float e = Emerged;
            float startX = X - Facing * _lead;
            float bob = (float)Math.Sin(e * Math.PI * 2.0) * _radius * 0.10f;
            return new PointF(startX + (end.X - startX) * e, Y + (end.Y - Y) * e + bob);
        }

        // Call after the mascot is drawn and before its name and HP bar.
        public void Compose(LayeredCanvas canvas, Graphics g, int winX, int winY)
        {
            float cx = X - winX, cy = Y - winY;
            g.Flush(FlushIntention.Sync);
            canvas.Finish(g);
            // Until the head starts to come out, nothing of the mascot is visible.
            if (_t < EmergeStart) canvas.ClearBehind(Facing > 0f ? canvas.Width + 16f : -16f, Facing);
            else
            {
                canvas.ClearBehind(cx, Facing);
                canvas.LightFrom(cx, Facing, _radius * 1.5f, Mix(Light, Arm, 0.45f), 0.34f * Clamp01(Openness()));
            }

            float open = Openness();
            bool visible = open > 0.01f;
            List<Facet> near = new List<Facet>();
            if (visible) BuildOrbit(open, near);
            // Separate pictures, so the cores can paint them at the same time.
            // Cloud drifts slowly: while the portal stands open, the bank behind and the mist in front take turns.
            bool steady = _frame > 0 && Math.Abs(open - _cloudOpen) < 0.002f;
            bool cloud = visible && (!steady || (_frame & 1) == 0), mist = !steady || (_frame & 1) == 1;
            _frame++;
            _cloudOpen = open;
            Parallel.Invoke(
                delegate { if (cloud) DrawCloud(open); },
                delegate { if (visible) DrawSharp(open); },
                delegate { if (visible) DrawBack(); },
                delegate { if (mist) DrawMist(open); });
            if (visible)
            {
                float mx = (float)Math.Round(cx), my = (float)Math.Round(cy);
                int left = (int)mx - _side / 2, top = (int)my - _side / 2;
                float stir = Clamp01((_t - EmergeStart + 0.25f) * 3f) * (1f - Emerged);
                // Each call slides under what is already there, from the nearest layer to the farthest.
                canvas.DrawUnder(_sharp, left, top);
                _surface.DrawUnder(canvas, mx, my, open, _t, Spin, stir);
                canvas.DrawUnder(_back, left, top);
                canvas.DrawDoubled(_cloud, left, top, true);
            }
            DrawFront(canvas, g, cx, cy, open, near);
        }

        // 0 = closed, 1 = fully open (overshoots a little while opening).
        private float Openness()
        {
            if (_t < OpenTime)
            {
                float u = Clamp01(_t / OpenTime) - 1f;
                return 1f + 2.4f * u * u * u + 1.4f * u * u;
            }
            float closing = Clamp01((_t - (Duration - CloseTime)) / CloseTime);
            return 1f - closing * closing;
        }

        // Everything behind the mascot: light rays, rolling cloud and the turning nebula, then the crisp energy on top.
        private void DrawCloud(float open)
        {
            float c = _side * 0.5f;
            float ry = _radius * open;
            float rx = ry * 0.60f;
            float pulse = 1f + 0.035f * (float)Math.Sin(_t * 11f);

            using (Graphics g = Graphics.FromImage(_cloud))
            {
                Prepare(g);
                g.ScaleTransform(0.5f, 0.5f);

                FillGlow(g, c, c, rx * 1.55f * pulse, ry * 1.40f * pulse, Color.FromArgb(150, Arm), Color.FromArgb(0, Deep));
                DrawRays(g, c, rx, ry, open);

                // Outer bank of cloud, rolling slowly the other way.
                for (int i = 0; i < 30; i++)
                {
                    bool outer = i % 2 == 0;
                    double ang = i * Math.PI * 2.0 / 30 + Spin * (outer ? 0.7 : 1.1) + Math.Sin(i * 7.3) * 0.25;
                    float reach = (outer ? 1.20f : 1.02f) + 0.10f * (float)Math.Sin(Spin * 2.3f + i * 1.7f);
                    float size = _radius * (0.74f + 0.22f * (float)Math.Sin(i * 3.1f)) * open;
                    AddPuff(_cloudStamps, Puffs[(i / 2) % 2], c + (float)Math.Cos(ang) * rx * reach, c + (float)Math.Sin(ang) * ry * reach,
                        size, size, (float)Math.Sin(i * 47f) * 24f + Spin * (outer ? 9f : -7f), 0.95f * Clamp01(open));
                }

                StampPuffs(g, _cloud, _cloudStamps);
            }
        }

        private void DrawSharp(float open)
        {
            float c = _side * 0.5f;
            float ry = _radius * open;
            float rx = ry * 0.60f;
            float thick = Math.Max(1f, _radius / 110f);
            using (Graphics g = Graphics.FromImage(_sharp))
            {
                Prepare(g);
                g.TranslateTransform(c, c);
                DrawLightning(g, thick, open);
                DrawSparks(g, thick, open);
                Fill(g, _passing);
            }
        }

        private void DrawBack()
        {
            using (Graphics g = Graphics.FromImage(_back))
            {
                Prepare(g);
                g.TranslateTransform(_side * 0.5f, _side * 0.5f);
                Fill(g, _behind);
            }
        }

        // ------------------------------------------------ solid things circling the portal

        // One flat, lit piece of surface, already on screen.
        private struct Facet
        {
            public PointF[] Shape;
            public Color Fill;
            public float Z;
            public bool Crystal;
        }

        private readonly List<Facet> _behind = new List<Facet>(), _passing = new List<Facet>();

        // Sorts every piece by where it is: behind the disc, between disc and mascot, or nearer than the mascot.
        private void BuildOrbit(float open, List<Facet> near)
        {
            _behind.Clear();
            _passing.Clear();
            float grow = Math.Min(1f, open) * _radius;
            AddHoop(near, grow * 1.20f, grow * 0.017f, 0.34f, Spin * 1.6f + 0.4f, Spin * 0.8f, _primary);
            AddHoop(near, grow * 1.31f, grow * 0.012f, 0.46f, -Spin * 1.3f + 2.4f, -Spin * 0.6f + 1.3f, Arm);

            for (int i = 0; i < 18; i++)
            {
                double a = i * 2.39996 + Spin * (0.75 + 0.35 * PortalSurface.Hash(i, 1, 3));
                float reach = grow * (1.14f + 0.24f * PortalSurface.Hash(i, 2, 3));
                float lift = grow * 0.55f * (PortalSurface.Hash(i, 3, 3) - 0.40f) + grow * 0.05f * (float)Math.Sin(_t * 1.7f + i);
                float size = grow * (0.026f + 0.038f * PortalSurface.Hash(i, 4, 3));
                float x, y, z;
                _space.ToSpace((float)Math.Cos(a) * reach, (float)Math.Sin(a) * reach, lift, out x, out y, out z);
                AddCrystal(near, x, y, z, size, i * 1.7f + Spin * 2.2f, i * 0.9f + Spin * 1.4f, i % 3 == 0 ? _glow : (i % 3 == 1 ? Light : Arm));
            }
            Comparison<Facet> farFirst = delegate(Facet p, Facet q) { return p.Z.CompareTo(q.Z); };
            _behind.Sort(farFirst);
            _passing.Sort(farFirst);
            near.Sort(farFirst);
        }

        private void AddFacet(List<Facet> near, float x, float y, float z, PointF[] shape, float nx, float ny, float nz, Color col, float lightUp, bool crystal)
        {
            float r, g, b;
            PortalSurface.Metal(nx, ny, nz, 30f + col.R * 0.8f, 26f + col.G * 0.8f, 40f + col.B * 0.8f, out r, out g, out b);
            Facet f = new Facet();
            f.Shape = shape;
            f.Z = z;
            f.Crystal = crystal;
            f.Fill = Color.FromArgb(255, Byte(r + col.R * lightUp), Byte(g + col.G * lightUp), Byte(b + col.B * lightUp));
            (_space.InFront(x, z) <= 0f ? _behind : (z > 0f ? near : _passing)).Add(f);
        }

        // A thin metal hoop with real thickness around the portal, swaying like a spun coin.
        // lean: how far it tips away from the portal's own plane; way: the direction it tips to.
        private void AddHoop(List<Facet> near, float radius, float half, float lean, float way, float roll, Color col)
        {
            // Axis of the hoop and two directions across it.
            float ax, ay, az, ex, ey, ez;
            float tip = (float)Math.Sin(lean);
            _space.ToSpace(tip * (float)Math.Cos(way), tip * (float)Math.Sin(way), (float)Math.Cos(lean), out ax, out ay, out az);
            float flat = (float)Math.Sqrt(ax * ax + az * az);
            ex = az / flat;
            ey = 0f;
            ez = -ax / flat;
            float fx = ay * ez - az * ey, fy = az * ex - ax * ez, fz = ax * ey - ay * ex;
            const int Parts = 54;
            float[] dir = new float[(Parts + 1) * 3];
            PointF[,] rim = new PointF[Parts + 1, 4];
            for (int i = 0; i <= Parts; i++)
            {
                // Pieces overlap a hair, so no seams show between them.
                double a = i * Math.PI * 2.0 / Parts + roll;
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                float x = ex * c + fx * s, y = ey * c + fy * s, z = ez * c + fz * s;
                dir[i * 3] = x;
                dir[i * 3 + 1] = y;
                dir[i * 3 + 2] = z;
                for (int k = 0; k < 4; k++)
                {
                    float rad = radius + (k < 2 ? half : -half) * 0.8f, up = (k == 0 || k == 3 ? half : -half);
                    rim[i, k] = _space.Project(x * rad + ax * up, y * rad + ay * up, z * rad + az * up);
                }
            }
            for (int i = 0; i < Parts; i++)
            {
                int j = i + 1;
                float nx = dir[i * 3], ny = dir[i * 3 + 1], nz = dir[i * 3 + 2];
                float mx = nx * radius, my = ny * radius, mz = nz * radius;
                float lamp = i % 9 == 0 ? 0.95f : 0.06f;       // a few glowing studs show the turning
                // Of the outer and inner wall, and of the two flat sides, only the one facing the eye is seen.
                float wall = nz >= 0f ? 1f : -1f, side = az >= 0f ? 1f : -1f;
                int w0 = wall > 0f ? 0 : 3, w1 = wall > 0f ? 1 : 2, s0 = side > 0f ? 0 : 1, s1 = side > 0f ? 3 : 2;
                AddFacet(near, mx, my, mz, Quad(rim, i, j, s0, s1), ax * side, ay * side, az * side, col, 0.04f, false);
                AddFacet(near, mx, my, mz + 0.01f, Quad(rim, i, j, w0, w1), nx * wall, ny * wall, nz * wall, col, lamp, false);
            }
        }

        private static PointF[] Quad(PointF[,] rim, int i, int j, int k0, int k1)
        {
            PointF a = rim[i, k0], b = rim[j, k0], c = rim[j, k1], d = rim[i, k1];
            const float Over = 0.10f;
            b = new PointF(b.X + (b.X - a.X) * Over, b.Y + (b.Y - a.Y) * Over);
            c = new PointF(c.X + (c.X - d.X) * Over, c.Y + (c.Y - d.Y) * Over);
            return new PointF[] { a, b, c, d };
        }

        // A long eight-sided gem.
        private void AddCrystal(List<Facet> near, float x, float y, float z, float size, float yaw, float pitch, Color col)
        {
            float cy = (float)Math.Cos(yaw), sy = (float)Math.Sin(yaw), cp = (float)Math.Cos(pitch), sp = (float)Math.Sin(pitch);
            float[][] v = new float[6][];
            for (int i = 0; i < 6; i++)
            {
                float px = i == 0 ? 1f : (i == 1 ? -1f : 0f), py = i == 2 ? 2.3f : (i == 3 ? -2.3f : 0f), pz = i == 4 ? 1f : (i == 5 ? -1f : 0f);
                float qx = px * cy + pz * sy, qz = -px * sy + pz * cy;
                v[i] = new float[] { qx * size, (py * cp - qz * sp) * size, (py * sp + qz * cp) * size };
            }
            for (int f = 0; f < 8; f++)
            {
                float[] a = v[f & 1], b = v[2 + (f >> 1 & 1)], c = v[4 + (f >> 2)];
                float ux = b[0] - a[0], uy = b[1] - a[1], uz = b[2] - a[2], wx = c[0] - a[0], wy = c[1] - a[1], wz = c[2] - a[2];
                float nx = uy * wz - uz * wy, ny = uz * wx - ux * wz, nz = ux * wy - uy * wx;
                float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (len < 1e-4f) continue;
                if (nx * a[0] + ny * a[1] + nz * a[2] < 0f) len = -len;       // point outwards
                nx /= len;
                ny /= len;
                nz /= len;
                if (nz <= 0f) continue;
                PointF[] shape =
                {
                    _space.Project(x + a[0], y + a[1], z + a[2]), _space.Project(x + b[0], y + b[1], z + b[2]), _space.Project(x + c[0], y + c[1], z + c[2])
                };
                AddFacet(near, x, y, z, shape, nx, ny, nz, col, 0.22f + 0.30f * nz, true);
            }
        }

        private static void Fill(Graphics g, List<Facet> facets)
        {
            using (SolidBrush brush = new SolidBrush(Color.White))
            using (Pen edge = new Pen(Color.White, 0.9f))
            {
                edge.LineJoin = LineJoin.Round;
                for (int i = 0; i < facets.Count; i++)
                {
                    brush.Color = facets[i].Fill;
                    g.FillPolygon(brush, facets[i].Shape);
                    if (!facets[i].Crystal) continue;
                    edge.Color = Color.FromArgb(150, Lighten(facets[i].Fill));
                    g.DrawPolygon(edge, facets[i].Shape);
                }
            }
        }

        private static int Byte(float v)
        {
            return v < 0f ? 0 : (v > 255f ? 255 : (int)v);
        }

        private static void Prepare(Graphics g)
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
        }

        // Fog over the mouth of the portal and the mist the mascot drags along.
        private void DrawMist(float open)
        {
            float shown = Clamp01(open);
            float c = _side * 0.5f;
            using (Graphics m = Graphics.FromImage(_mist))
            {
                Prepare(m);
                m.ScaleTransform(0.5f, 0.5f);

                if (open > 0.01f)
                {
                    float ry = _radius * open;
                    FillGlow(m, c, c, ry * 0.07f, ry * 0.80f, Color.FromArgb(120, Lighten(Light)), Color.FromArgb(0, Arm));

                    // Thin fog lying over the mouth of the portal and along its foot.
                    for (int i = 0; i < 9; i++)
                    {
                        float sway = (float)Math.Sin(Spin * 1.9f + i * 2.1f);
                        float x = c + Facing * _radius * (0.05f + 0.09f * (i % 3)) + sway * _radius * 0.16f;
                        float y = c + ry * (-0.60f + 0.19f * i);
                        float size = _radius * (0.62f + 0.055f * i) * open;
                        AddPuff(_mistStamps, Puffs[i % 2], x, y, size * 1.35f, size * 0.75f, sway * 9f, (i >= 6 ? 0.85f : 0.16f) * shown);
                    }
                }

                // Mist dragged out of the tunnel by the mascot; it thins out as it drifts.
                for (int i = 0; i < 34; i++)
                {
                    float born = EmergeStart - 0.20f + i * 0.072f;
                    float age = (_t - born) / 1.35f;
                    if (age <= 0f || age >= 1f) continue;
                    float spread = (float)Math.Sin(i * 12.9898f);
                    float x = c + Facing * _radius * (0.10f + age * (0.75f + 0.35f * (float)Math.Sin(i * 4.1f)));
                    float y = c + spread * _radius * (0.45f + 0.35f * age) + age * _radius * 0.18f;
                    float size = _radius * (0.38f + 0.68f * age);
                    AddPuff(_mistStamps, Puffs[i % 2], x, y, size, size * 0.78f, (float)Math.Sin(i * 61f) * 30f + age * 18f, 0.42f * (float)Math.Sin(age * Math.PI));
                }
                StampPuffs(m, _mist, _mistStamps);
            }
        }

        // What passes over the mascot: the sheet of light at the cut, drifting mist, speed lines and shock rings.
        private void DrawFront(LayeredCanvas canvas, Graphics g, float cx, float cy, float open, List<Facet> near)
        {
            float thick = Math.Max(1f, _radius / 110f);
            float c = _side * 0.5f;
            int left = (int)Math.Round(cx - c), top = (int)Math.Round(cy - c);
            g.Flush(FlushIntention.Sync);
            canvas.DrawDoubled(_mist, left, top, false);

            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;

            GraphicsState flat = g.Save();
            g.TranslateTransform(cx, cy);
            Fill(g, near);
            g.Restore(flat);

            // Speed lines while the body shoots out.
            float rush = (float)Math.Sin(Math.PI * Clamp01((_t - EmergeStart) / EmergeTime));
            if (rush > 0.02f)
            {
                for (int i = 0; i < 12; i++)
                {
                    float run = (i * 0.618f + Spin * 1.9f) % 1f;
                    float y = cy + (float)Math.Sin(i * 78.233f) * _radius * 0.80f;
                    float x = cx + Facing * _radius * (0.12f + run * 1.35f);
                    float length = _radius * (0.20f + 0.25f * (i % 3) / 2f);
                    Color col = i % 3 == 0 ? Lighten(_glow) : Lighten(Light);
                    DrawTrail(g, x - Facing * length, y, x, y, col, (int)(190 * rush * (1f - run)), 2.2f * thick);
                }
            }

            DrawShock(g, cx, cy, 0.08f, thick);
            DrawShock(g, cx, cy, EmergeStart + 0.05f, thick);
            DrawShock(g, cx, cy, Duration - 0.42f, thick);

            // Flash as the portal snaps open and shut.
            float flash = Math.Max(1f - Math.Abs(_t - 0.22f) / 0.22f, 1f - Math.Abs(_t - (Duration - 0.20f)) / 0.20f);
            if (flash > 0f)
            {
                float fr = _radius * (0.35f + 0.55f * flash);
                FillGlow(g, cx, cy, fr * 0.75f, fr, Color.FromArgb((int)(235 * flash), 255, 255, 255), Color.FromArgb(0, Light));
                DrawTrail(g, cx, cy, cx - fr * 1.5f, cy, Color.White, (int)(230 * flash), 3f * thick);
                DrawTrail(g, cx, cy, cx + fr * 1.5f, cy, Color.White, (int)(230 * flash), 3f * thick);
            }
            g.Restore(state);
        }

        private void DrawRays(Graphics g, float c, float rx, float ry, float open)
        {
            for (int i = 0; i < 14; i++)
            {
                double ang = i * Math.PI * 2.0 / 14 + Spin * 0.55;
                float flicker = 0.5f + 0.5f * (float)Math.Sin(Spin * 6f + i * 2.4f);
                float reach = 1.30f + 0.35f * flicker;
                const double Half = 0.085;
                PointF[] ray = new PointF[]
                {
                    new PointF(c, c),
                    new PointF(c + (float)Math.Cos(ang - Half) * rx * reach, c + (float)Math.Sin(ang - Half) * ry * reach),
                    new PointF(c + (float)Math.Cos(ang + Half) * rx * reach, c + (float)Math.Sin(ang + Half) * ry * reach)
                };
                Color col = i % 2 == 0 ? Light : Arm;
                using (PathGradientBrush b = new PathGradientBrush(ray))
                {
                    b.CenterPoint = new PointF(c, c);
                    b.CenterColor = Color.FromArgb((int)((120 + 135 * flicker) * Clamp01(open)), col);
                    b.SurroundColors = new Color[] { Color.FromArgb(0, col) };
                    g.FillPolygon(b, ray);
                }
            }
        }

        // Jagged bolts jumping off the ring into space, redrawn about fourteen times a second.
        private void DrawLightning(Graphics g, float thick, float open)
        {
            Random rng = new Random((int)(Spin * 14f) * 7919 + 17);
            using (Pen glow = new Pen(Color.FromArgb((int)(90 * Clamp01(open)), Light), 5f * thick))
            using (Pen core = new Pen(Color.FromArgb((int)(250 * Clamp01(open)), 235, 250, 255), 1.3f * thick))
            {
                glow.LineJoin = core.LineJoin = LineJoin.Round;
                for (int bolt = 0; bolt < 4; bolt++)
                {
                    double a = rng.NextDouble() * Math.PI * 2.0;
                    double sweep = (rng.NextDouble() - 0.5) * 1.3;
                    PointF[] pts = new PointF[9];
                    for (int i = 0; i < pts.Length; i++)
                    {
                        double u = i / (double)(pts.Length - 1), ang = a + sweep * u;
                        // An arc from the ring out towards the viewer and back to it.
                        float d = _radius * open * (0.98f + (float)((rng.NextDouble() - 0.5) * 0.13));
                        float lift = _radius * open * (0.08f + 0.34f * (float)Math.Sin(u * Math.PI) + (float)((rng.NextDouble() - 0.5) * 0.07));
                        pts[i] = _space.ProjectDisc((float)Math.Cos(ang) * d, (float)Math.Sin(ang) * d, lift);
                    }
                    g.DrawLines(glow, pts);
                    g.DrawLines(core, pts);
                }
            }
        }

        // Sparks drawn in from all around: they circle in space and dive into the opening.
        private void DrawSparks(Graphics g, float thick, float open)
        {
            for (int i = 0; i < 34; i++)
            {
                float life = (i * 0.618f + Spin * 0.80f) % 1f;
                PointF tail = Spark(i, Math.Max(0f, life - 0.09f), open), head = Spark(i, life, open);
                Color col = i % 3 == 0 ? Lighten(_glow) : Lighten(Light);
                DrawTrail(g, tail.X, tail.Y, head.X, head.Y, col, (int)(250 * (float)Math.Sin(life * Math.PI) * Clamp01(open)), (1.2f + (i % 3) * 0.6f) * thick);
            }
        }

        private PointF Spark(int i, float life, float open)
        {
            float d = _radius * open * (1.40f - 1.22f * life);
            double ang = i * 2.39996 + Spin * 1.6 + life * 3.4;
            float lift = _radius * open * 0.75f * (1f - life) * (0.25f + 0.75f * PortalSurface.Hash(i, 9, 5));
            return _space.ProjectDisc((float)Math.Cos(ang) * d, (float)Math.Sin(ang) * d, lift);
        }

        // A line that fades from nothing at (x0, y0) to a bright dot at (x1, y1).
        private static void DrawTrail(Graphics g, float x0, float y0, float x1, float y1, Color col, int alpha, float width)
        {
            if (alpha <= 4) return;
            alpha = Math.Min(255, alpha);
            const int Parts = 3;
            for (int i = 0; i < Parts; i++)
            {
                float a = i / (float)Parts, b = (i + 1) / (float)Parts;
                using (Pen pen = new Pen(Color.FromArgb(alpha * (i + 1) / Parts, col), width * (0.4f + 0.6f * b)))
                {
                    if (i == Parts - 1) pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, x0 + (x1 - x0) * a, y0 + (y1 - y0) * a, x0 + (x1 - x0) * b, y0 + (y1 - y0) * b);
                }
            }
        }

        private void DrawShock(Graphics g, float cx, float cy, float at, float thick)
        {
            float u = (_t - at) / 0.42f;
            if (u <= 0f || u >= 1f) return;
            float grow = 1f - (1f - u) * (1f - u);
            float size = _radius * (0.80f + 0.60f * grow);
            PointF[] ring = new PointF[72];
            for (int i = 0; i < ring.Length; i++)
            {
                double a = i * Math.PI * 2.0 / ring.Length;
                PointF p = _space.ProjectDisc((float)Math.Cos(a) * size, (float)Math.Sin(a) * size, _radius * 0.30f * grow);
                ring[i] = new PointF(cx + p.X, cy + p.Y);
            }
            using (Pen wide = new Pen(Color.FromArgb((int)(80 * (1f - u)), Light), 14f * thick * (1f - u) + 1f))
            using (Pen fine = new Pen(Color.FromArgb((int)(220 * (1f - u)), 245, 250, 255), 1.8f * thick))
            {
                g.DrawPolygon(wide, ring);
                g.DrawPolygon(fine, ring);
            }
        }

        // Puffs are collected and then stamped by all processor cores at once, far faster than one GDI+ call each.
        private readonly List<CloudStamp> _cloudStamps = new List<CloudStamp>(), _mistStamps = new List<CloudStamp>();

        private static void AddPuff(List<CloudStamp> list, int[] puff, float x, float y, float w, float h, float degrees, float opacity)
        {
            if (opacity <= 0.01f || w < 2f || h < 2f) return;
            CloudStamp s = new CloudStamp();        // the soft layers are half size
            s.Pixels = puff;
            s.Size = PuffSize;
            s.X = x * 0.5f;
            s.Y = y * 0.5f;
            s.Width = w * 0.5f;
            s.Height = h * 0.5f;
            s.Radians = degrees % 360f * (float)(Math.PI / 180.0);
            s.Opacity = Clamp01(opacity);
            list.Add(s);
        }

        private static void StampPuffs(Graphics g, Bitmap layer, List<CloudStamp> list)
        {
            g.Flush(FlushIntention.Sync);
            LayeredCanvas.Stamp(layer, list);
            list.Clear();
        }

        // ------------------------------------------------ textures, painted once and shared by every portal

        private const int PuffSize = 160;
        private static readonly int[][] Puffs = { PaintPuff(5, Color.FromArgb(246, 238, 255)), PaintPuff(29, Color.FromArgb(206, 240, 255)) };

        // One billowing cloud, lit from the upper left with violet shadows, as premultiplied pixels.
        private static int[] PaintPuff(int seed, Color tint)
        {
            float[] body = new float[PuffSize * PuffSize];
            for (int y = 0; y < PuffSize; y++)
            {
                for (int x = 0; x < PuffSize; x++)
                {
                    float dx = (x + 0.5f) / PuffSize * 2f - 1f, dy = (y + 0.5f) / PuffSize * 2f - 1f;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    float n = Fbm(dx * 2.9f + 9f, dy * 2.9f + 9f, seed);
                    body[y * PuffSize + x] = Math.Max(0f, 1f - d * 1.08f) * 0.95f + (n - 0.5f) * 1.15f * Clamp01((1f - d) * 2.2f);
                }
            }
            Color shadow = Color.FromArgb(104, 78, 186);
            int[] px = new int[PuffSize * PuffSize];
            for (int y = 0; y < PuffSize; y++)
            {
                for (int x = 0; x < PuffSize; x++)
                {
                    float here = body[y * PuffSize + x];
                    float alpha = Clamp01((here - 0.06f) / 0.42f);
                    if (alpha <= 0f) continue;
                    // How much cloud lies between this point and the light.
                    float block = 0f;
                    for (int k = 1; k <= 4; k++)
                        block += Math.Max(0f, body[Math.Max(0, y - k * 5) * PuffSize + Math.Max(0, x - k * 3)] - here + 0.06f);
                    float light = Clamp01(1.02f - block * 0.85f);
                    px[y * PuffSize + x] = Premultiply(Mix(shadow, tint, light), alpha * alpha * (3f - 2f * alpha) * 0.92f);
                }
            }
            return px;
        }

        private static float Fbm(float x, float y, int seed)
        {
            float sum = 0f, amp = 0.53f;
            for (int octave = 0; octave < 5; octave++)
            {
                int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
                float fx = x - ix, fy = y - iy;
                fx = fx * fx * (3f - 2f * fx);
                fy = fy * fy * (3f - 2f * fy);
                float top = PortalSurface.Hash(ix, iy, seed) + (PortalSurface.Hash(ix + 1, iy, seed) - PortalSurface.Hash(ix, iy, seed)) * fx;
                float bottom = PortalSurface.Hash(ix, iy + 1, seed) + (PortalSurface.Hash(ix + 1, iy + 1, seed) - PortalSurface.Hash(ix, iy + 1, seed)) * fx;
                sum += (top + (bottom - top) * fy) * amp;
                x *= 2.03f;
                y *= 2.03f;
                amp *= 0.5f;
            }
            return sum;
        }

        private static Color Mix(Color a, Color b, float t)
        {
            t = Clamp01(t);
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        private static int Premultiply(Color c, float alpha)
        {
            int a = (int)(Clamp01(alpha) * 255f);
            return (a << 24) | ((c.R * a / 255) << 16) | ((c.G * a / 255) << 8) | (c.B * a / 255);
        }

        private static void FillGlow(Graphics g, float cx, float cy, float rx, float ry, Color center, Color edge)
        {
            if (rx < 1f || ry < 1f) return;
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
                using (PathGradientBrush brush = new PathGradientBrush(path))
                {
                    brush.CenterColor = center;
                    brush.SurroundColors = new Color[] { edge };
                    g.FillPath(brush, path);
                }
            }
        }

        private static Color Lighten(Color c)
        {
            return Color.FromArgb(255, (c.R + 255) / 2, (c.G + 255) / 2, (c.B + 255) / 2);
        }

        private static float Clamp01(float v)
        {
            return v < 0f ? 0f : (v > 1f ? 1f : v);
        }

        // A renderer lays a fresh body out to the left of the head; this turns it around for a left-facing exit.
        public static void LayBodyBehind(Dragon3DRenderer renderer, float headX, float headY, float facing)
        {
            renderer.FacingSign = facing;
            renderer.PerchBlend = 0f;
            renderer.SleepBlend = 0f;
            renderer.Particles.Clear();
            renderer.ResetPose(headX, headY);
            if (facing >= 0f) return;
            for (int i = 1; i < Dragon3DRenderer.MaxSpineJoints; i++) renderer.Jx[i] = 2f * headX - renderer.Jx[i];
        }

        public void Dispose()
        {
            _sharp.Dispose();
            _back.Dispose();
            _cloud.Dispose();
            _mist.Dispose();
        }
    }
}
