using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace DesktopDragon3D
{
    // =========================================================================
    // FILM-STYLE LIGHTNING
    // One bolt = one persistent channel. It behaves like real lightning on film:
    //   leader races to the target -> blinding return stroke -> the SAME channel
    //   re-strikes a few times -> forks die first, the trunk cools down last.
    // Shape: midpoint displacement (fractal), with recursive tapering forks.
    // =========================================================================
    internal sealed class LightningChannel
    {
        private sealed class Fork
        {
            public PointF[] Pts;
            public float[] Along;   // 0..1 position on the trunk, per point
            public float Width;     // relative to the trunk
            public int Depth;       // 0 = trunk
        }

        private const float LeaderTime = 0.035f;

        private readonly List<Fork> _forks = new List<Fork>();
        private readonly PointF _start, _end;
        private readonly float _length;
        private readonly float _width;
        private readonly float _strike2, _strike3;
        private readonly bool _spark;
        private readonly Color _halo, _inner;

        public readonly float Duration;

        /// <param name="spark">Short crackle: no leader, no re-strikes, no end flashes.</param>
        public LightningChannel(Random rng, PointF start, PointF end, float width,
            Color halo, Color inner, int forkDepth, bool spark)
        {
            _start = start;
            _end = end;
            _width = Math.Max(0.7f, width);
            _halo = halo;
            _inner = inner;
            _spark = spark;
            _length = Math.Max(8f, Dist(start, end));
            _strike2 = 0.085f + (float)rng.NextDouble() * 0.025f;
            _strike3 = _strike2 + 0.055f + (float)rng.NextDouble() * 0.030f;
            Duration = spark ? 0.09f + (float)rng.NextDouble() * 0.05f : _strike3 + 0.12f;

            PointF[] trunk = Fractal(rng, start, end, 0.17f);
            float[] along = new float[trunk.Length];
            for (int i = 0; i < along.Length; i++) along[i] = i / (float)(along.Length - 1);
            Fork f = new Fork();
            f.Pts = trunk; f.Along = along; f.Width = 1f; f.Depth = 0;
            _forks.Add(f);
            if (forkDepth > 0) AddForks(rng, f, _length, forkDepth);
        }

        private static float Dist(PointF a, PointF b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private static PointF[] Fractal(Random rng, PointF a, PointF b, float roughness)
        {
            float len = Dist(a, b);
            // Finest kink stays about 5px: smaller only blurs into a fuzzy line.
            int levels = Math.Max(2, Math.Min(6, (int)Math.Ceiling(Math.Log(Math.Max(2f, len / 5f), 2))));
            int n = 1 << levels;
            PointF[] p = new PointF[n + 1];
            p[0] = a; p[n] = b;
            float amp = len * roughness;
            for (int step = n; step > 1; step /= 2)
            {
                for (int i = 0; i < n; i += step)
                {
                    PointF s = p[i], e = p[i + step];
                    float dx = e.X - s.X, dy = e.Y - s.Y;
                    float d = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dy * dy));
                    float off = ((float)rng.NextDouble() * 2f - 1f) * amp;
                    float t = 0.5f + ((float)rng.NextDouble() - 0.5f) * 0.24f;
                    p[i + step / 2] = new PointF(s.X + dx * t - dy / d * off, s.Y + dy * t + dx / d * off);
                }
                amp *= 0.54f;
            }
            return p;
        }

        private void AddForks(Random rng, Fork parent, float parentLen, int depthLeft)
        {
            int count = parent.Depth == 0
                ? Math.Max(2, Math.Min(7, (int)(parentLen / 48f)))
                : 1 + rng.Next(2);
            int n = parent.Pts.Length - 1;
            int side = rng.Next(2) == 0 ? 1 : -1;
            for (int i = 0; i < count; i++)
            {
                float at = 0.08f + 0.76f * (i + (float)rng.NextDouble()) / count;
                int idx = Math.Max(1, Math.Min(n - 1, (int)(at * n)));
                PointF root = parent.Pts[idx];
                PointF ahead = parent.Pts[Math.Min(n, idx + Math.Max(2, n / 5))];
                float len = parentLen * (1f - at * 0.6f) * (0.16f + 0.30f * (float)rng.NextDouble());
                if (len < 9f) continue;
                // Forks always lean forward, alternating sides like a river delta.
                double ang = Math.Atan2(ahead.Y - root.Y, ahead.X - root.X)
                    + side * (0.35 + rng.NextDouble() * 0.55);
                if (rng.NextDouble() < 0.8) side = -side;
                PointF tip = new PointF(root.X + (float)Math.Cos(ang) * len, root.Y + (float)Math.Sin(ang) * len);

                Fork f = new Fork();
                f.Pts = Fractal(rng, root, tip, 0.19f);
                f.Width = parent.Width * (0.36f + 0.20f * (float)rng.NextDouble());
                f.Depth = parent.Depth + 1;
                f.Along = new float[f.Pts.Length];
                float a0 = parent.Along[idx];
                float span = len / _length;
                for (int k = 0; k < f.Along.Length; k++)
                    f.Along[k] = a0 + span * k / (f.Along.Length - 1);
                _forks.Add(f);
                if (depthLeft > 1) AddForks(rng, f, len, depthLeft - 1);
            }
        }

        private static float Flash(float age, float at, float decay)
        {
            return age < at ? 0f : (float)Math.Exp(-(age - at) / decay);
        }

        private float Brightness(float age)
        {
            float tail = Math.Max(0f, Math.Min(1f, (Duration - age) / 0.05f));
            if (_spark) return tail;
            if (age < LeaderTime) return 0.42f;
            float b = Flash(age, LeaderTime, 0.050f);
            b = Math.Max(b, 0.80f * Flash(age, _strike2, 0.038f));
            b = Math.Max(b, 0.62f * Flash(age, _strike3, 0.055f));
            return Math.Max(b, 0.30f) * tail;   // the channel keeps glowing between strokes
        }

        /// <param name="origin">Current world position of the emitter, so the root never detaches from it.</param>
        public void Draw(Graphics g, float ox, float oy, float age, PointF? origin)
        {
            float b = Brightness(age);
            if (b <= 0.02f) return;
            float reveal = _spark ? 1f : Math.Min(1f, age / LeaderTime);
            reveal = 0.15f + 0.85f * reveal;
            float mx = origin.HasValue ? origin.Value.X - _start.X : 0f;
            float my = origin.HasValue ? origin.Value.Y - _start.Y : 0f;
            float forkB = _spark ? b : b * Math.Max(0f, 1f - Math.Max(0f, age - LeaderTime) / (Duration * 0.72f));

            GraphicsState st = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (!_spark && reveal >= 1f)
                {
                    float r = (8f + 17f * b) * _width * 0.42f;
                    Glow(g, _start.X + mx - ox, _start.Y + my - oy, r, b * 0.75f);
                    Glow(g, _end.X - ox, _end.Y - oy, r * 1.5f, b);
                }

                List<PointF[]> pts = new List<PointF[]>(_forks.Count);
                using (GraphicsPath trunkPath = new GraphicsPath())
                using (GraphicsPath forkPath = new GraphicsPath())
                using (GraphicsPath bloomPath = new GraphicsPath())
                {
                    for (int i = 0; i < _forks.Count; i++)
                    {
                        PointF[] p = Visible(_forks[i], reveal, mx - ox, my - oy, ox, oy);
                        pts.Add(p);
                        if (p == null) continue;
                        GraphicsPath target = _forks[i].Depth == 0 ? trunkPath : forkPath;
                        target.StartFigure();
                        target.AddLines(p);
                        if (_forks[i].Depth == 0 && !_spark) bloomPath.AddLines(Simplify(p, 4));
                    }

                    // Stacked soft strokes approximate the optical bloom of an over-exposed channel.
                    if (forkPath.PointCount > 1)
                    {
                        Stroke(g, forkPath, _width * 3.4f, _halo, 0.13f * forkB);
                        Stroke(g, forkPath, _width * 1.5f, _halo, 0.30f * forkB);
                    }
                    if (trunkPath.PointCount > 1)
                    {
                        if (!_spark)
                        {
                            Stroke(g, bloomPath, _width * 10.5f, _halo, 0.055f * b);
                            Stroke(g, bloomPath, _width * 7.0f, _halo, 0.085f * b);
                        }
                        Stroke(g, trunkPath, _width * 4.4f, _halo, 0.17f * b);
                        Stroke(g, trunkPath, _width * (0.9f + 1.4f * b), _inner, 0.50f * b);
                    }
                }

                // White-hot tapering cores: forks thin out to a hair at the tip.
                for (int i = _forks.Count - 1; i >= 0; i--)
                {
                    if (pts[i] == null) continue;
                    bool trunk = _forks[i].Depth == 0;
                    float cb = trunk ? b : forkB * (_forks[i].Depth == 1 ? 0.92f : 0.72f);
                    int a = Alpha(Math.Min(1f, (float)Math.Sqrt(cb) * 1.25f)); // cools by thinning, not by turning grey
                    if (a < 4) continue;
                    float w = _width * _forks[i].Width * (0.30f + 0.80f * b);
                    using (GraphicsPath ribbon = Ribbon(pts[i], Math.Max(1.0f, w), trunk ? 0.72f : 0.22f))
                    using (SolidBrush core = new SolidBrush(Color.FromArgb(a, 253, 253, 255)))
                        g.FillPath(core, ribbon);
                }
            }
            finally { g.Restore(st); }
        }

        // Emitter motion bends the channel: full shift at the root, none at the target.
        private static PointF[] Visible(Fork f, float reveal, float dx, float dy, float ox, float oy)
        {
            int n = 0;
            while (n < f.Pts.Length && (reveal >= 1f || f.Along[n] <= reveal)) n++;
            if (n < 2) return null;
            PointF[] r = new PointF[n];
            float mx = dx + ox, my = dy + oy;
            for (int i = 0; i < n; i++)
            {
                float k = Math.Max(0f, 1f - f.Along[i]);
                r[i] = new PointF(f.Pts[i].X + mx * k - ox, f.Pts[i].Y + my * k - oy);
            }
            return r;
        }

        // Wide blurry strokes hide small kinks, so they do not need to pay for them.
        private static PointF[] Simplify(PointF[] p, int step)
        {
            List<PointF> r = new List<PointF>();
            for (int i = 0; i < p.Length - 1; i += step) r.Add(p[i]);
            r.Add(p[p.Length - 1]);
            return r.ToArray();
        }

        private static GraphicsPath Ribbon(PointF[] p, float width, float tipScale)
        {
            int n = p.Length;
            PointF[] poly = new PointF[n * 2];
            for (int i = 0; i < n; i++)
            {
                PointF a = p[Math.Max(0, i - 1)], c = p[Math.Min(n - 1, i + 1)];
                float dx = c.X - a.X, dy = c.Y - a.Y;
                float d = Math.Max(0.01f, (float)Math.Sqrt(dx * dx + dy * dy));
                float h = 0.5f * width * (1f + (tipScale - 1f) * i / (n - 1));
                poly[i] = new PointF(p[i].X - dy / d * h, p[i].Y + dx / d * h);
                poly[2 * n - 1 - i] = new PointF(p[i].X + dy / d * h, p[i].Y - dx / d * h);
            }
            GraphicsPath path = new GraphicsPath(FillMode.Winding);
            path.AddPolygon(poly);
            return path;
        }

        private static int Alpha(float a)
        {
            return Math.Max(0, Math.Min(255, (int)(a * 255f)));
        }

        private static void Stroke(Graphics g, GraphicsPath path, float width, Color c, float alpha)
        {
            int a = Alpha(alpha);
            if (a < 2) return;
            using (Pen pen = new Pen(Color.FromArgb(a, c), width))
            {
                pen.LineJoin = LineJoin.Round;
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawPath(pen, path);
            }
        }

        private void Glow(Graphics g, float x, float y, float r, float power)
        {
            if (r < 2f || power < 0.04f) return;
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(x - r, y - r, r * 2f, r * 2f);
                using (PathGradientBrush br = new PathGradientBrush(path))
                {
                    ColorBlend cb = new ColorBlend();
                    cb.Positions = new float[] { 0f, 0.50f, 0.80f, 1f };
                    cb.Colors = new Color[]
                    {
                        Color.FromArgb(0, _halo),
                        Color.FromArgb(Alpha(0.20f * power), _halo),
                        Color.FromArgb(Alpha(0.55f * power), _halo),
                        Color.FromArgb(Alpha(0.95f * power), 255, 255, 255)
                    };
                    br.InterpolationColors = cb;
                    g.FillPath(br, path);
                }
            }
        }
    }
}
