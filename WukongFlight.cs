using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopDragon3D
{
    // =========================================================================
    // CÂN ĐẨU VÂN: when he rides his cloud, how it carries him, and what it leaves behind.
    // =========================================================================
    internal partial class WukongRenderer
    {
        private const float FeetY = 0.951f, HipX = 0.50f;

        private bool _riding, _fresh = true;
        protected float _ride;                    // 0..1: how much cloud there is
        private WukongClip _leaps;              // how he is about to get onto it
        private float _groundTime = 10f, _runTime, _stillTime;
        protected float _rush;                    // 0..1: how fast he flies
        private float _crouch, _crouchV, _bend, _bendV;
        private float _oldVelX, _oldVelY, _pushX, _pushY, _wakeLeft;
        protected float _side = FramePx, _drift;

        private sealed class Puff { public float X, Y, VX, VY, R, Life, Full; public int Seed; }
        private readonly List<Puff> _wake = new List<Puff>();
        protected readonly CloudBank _cloudBack = new CloudBank(), _cloudFront = new CloudBank();
        private int _puffs;

        // ---------------------------------------------------------------- simulation

        private void ResetFlight()
        {
            _fresh = true;
            _riding = false;
            _ride = _rush = _flown = 0f;
            _leaps = null;
            _crouch = _crouchV = _bend = _bendV = 0f;
            _pushX = _pushY = _oldVelX = _oldVelY = 0f;
            _wake.Clear();
        }

        // In a battle he fights on his feet and takes the cloud for a dash or a longer way; everywhere else he always rides it.
        private bool WantsCloud(float dt)
        {
            _runTime = _running ? _runTime + dt : 0f;
            _stillTime = _running ? 0f : _stillTime + dt;
            if (PerchBlend >= 0.5f || _onFeet || Whirling) return false;
            if (_followed == null) return true;
            if (_fighting > 0f || IsBlow(_actor.Clip) && !_actor.Open) return _riding;
            return _followed.DashLeft > 0f && _followed.HiddenLeft <= 0f || _runTime > 0.45f || _riding && _stillTime < 0.25f;
        }

        private void StepFlight(float dt, float speed, float scale)
        {
            _side = FramePx * scale;
            bool ride = WantsCloud(dt);
            if (_fresh)
            {
                _fresh = false;
                if (ride) { _riding = true; _ride = 1f; }
            }
            _groundTime = _riding ? 0f : _groundTime + dt;
            if (ride && !_riding)
            {
                _leaps = _groundTime > 1.2f || _followed != null && _followed.DashLeft > 0f ? WukongMoves.Jump : WukongMoves.Hop;
            }
            _riding = ride;
            _ride = Toward(_ride, ride ? 1f : 0f, dt / (ride ? 0.50f : 0.42f));

            float moving = (float)Math.Sqrt(_velX * _velX + _velY * _velY), pace = Math.Max(moving, speed);
            _rush += (Math.Min(1f, pace / 560f) - _rush) * Ease(dt, 5f);
            _drift += dt * (0.16f + 0.75f * _rush);

            // What pushes him, in sides of the picture per second squared; forward is positive.
            if (dt > 0f)
            {
                float k = Ease(dt, 16f), face = FacingSign >= 0f ? 1f : -1f;
                _pushX += (Range((_velX - _oldVelX) / dt / _side * face, 14f) - _pushX) * k;
                _pushY += (Range((_velY - _oldVelY) / dt / _side, 14f) - _pushY) * k;
                _oldVelX = _velX;
                _oldVelY = _velY;
            }
            float crouch = 0.008f * (float)Math.Sin(_animTime * 2.3) + Range(-_pushY * 0.0050f, 0.045f);
            float sway = 0.015f * (float)Math.Sin(_animTime * 1.15 + 0.6) + Range(-_pushX * 0.015f, 0.16f);
            for (float left = Math.Min(dt, 0.1f); left > 0f; left -= 1f / 240f)
            {
                float h = Math.Min(left, 1f / 240f);
                Spring(ref _crouch, ref _crouchV, crouch, 15f, 0.55f, h);
                Spring(ref _bend, ref _bendV, sway, 9f, 0.55f, h);
            }
            StepWake(dt, moving, pace);
        }

        // The cloud leaves small pieces behind that thin out in the air.
        private void StepWake(float dt, float moving, float pace)
        {
            for (int i = _wake.Count - 1; i >= 0; i--)
            {
                Puff p = _wake[i];
                p.Life -= dt;
                if (p.Life <= 0f) { _wake.RemoveAt(i); continue; }
                p.X += p.VX * dt;
                p.Y += p.VY * dt;
                p.VX -= p.VX * Ease(dt, 1.6f);
            }
            if (_ride < 0.7f || pace < 90f) { _wakeLeft = 0f; return; }
            _wakeLeft += pace * dt / _side;
            float still = Math.Max(0f, pace - moving);      // on the stage of the shop the air moves instead of him
            for (int n = 0; _wakeLeft >= 0.05f; _wakeLeft -= 0.05f, n++)
            {
                if (n > 6 || _wake.Count >= 34) { _wakeLeft = 0f; break; }
                V3 at = CloudAt(0.30f + 0.12f * (float)_rng.NextDouble(), 0.985f + 0.05f * (float)_rng.NextDouble(), 0f, Jx[0], Jy[0]);
                float back = _wakeLeft / Math.Max(0.05f, pace * dt / _side);        // spread over the way since the last picture
                Puff p = new Puff();
                p.X = at.X - _velX * dt * back;
                p.Y = at.Y - _velY * dt * back;
                p.VX = _velX * 0.22f - Way.Cos * still * 1.4f;
                p.VY = _velY * 0.15f - 0.05f * _side * (float)_rng.NextDouble();
                p.Full = p.Life = 0.55f + 0.5f * (float)_rng.NextDouble();
                p.R = (0.034f + 0.026f * (float)_rng.NextDouble()) * (0.75f + 0.45f * _rush) * _side;
                p.Seed = _puffs++ & 1023;
                _wake.Add(p);
            }
        }

        private static void Spring(ref float at, ref float speed, float goal, float haste, float calm, float dt)
        {
            speed += ((goal - at) * haste * haste - 2f * haste * calm * speed) * dt;
            at += speed * dt;
        }

        private static float Toward(float v, float goal, float step) { return v < goal ? Math.Min(goal, v + step) : Math.Max(goal, v - step); }
        private static float Range(float v, float most) { return Math.Max(-most, Math.Min(most, v)); }

        protected static float Smooth(float from, float to, float v)
        {
            float t = Math.Max(0f, Math.Min(1f, (v - from) / (to - from)));
            return t * t * (3f - 2f * t);
        }

        // ---------------------------------------------------------------- places

        // The cloud goes up and down under him, and gives way when he leans on it.
        protected float CloudBob { get { return _ride * (0.012f * (float)Math.Sin(_animTime * 2.3 - 0.5) + 0.35f * Math.Max(0f, _crouch)); } }

        protected V3 CloudAt(float u, float v, float z, float x, float y)
        {
            // Seen a little from above: what is nearer lies lower.
            return InSpace(u, v + z * 0.30f, z, _lean * 0.75f, x, y + CloudBob * _side);
        }

        private V3 InSpace(float u, float v, float z, float tilt, float x, float y)
        {
            float dx = u - 0.5f, dy = v - JointY, cs = (float)Math.Cos(tilt), sn = (float)Math.Sin(tilt);
            float ahead = dx * cs - dy * sn, down = dx * sn + dy * cs;
            Heading h = Way;
            float near = h.Sin * ahead + z * Math.Abs(h.Cos), grow = (1f + near * 0.16f) * _side;
            return new V3(x + (h.Cos * ahead - h.Sin * h.Cos * z) * grow, y + down * grow, near * _side);
        }

        // He hovers a little while the cloud carries him.
        public override PointF GetHoverSway(double time, float scale)
        {
            return _riding ? new PointF((float)Math.Cos(time * 1.1) * 6f * scale, (float)Math.Sin(time * 2.0) * 7f * scale) : PointF.Empty;
        }

        // ---------------------------------------------------------------- cloud

        protected float _cloudMiddle, _cloudTall;

        protected static float Hash(int i, int salt)
        {
            uint h = (uint)(i * 374761393 + salt * 668265263);
            h = (h ^ h >> 13) * 1274126177u;
            return ((h ^ h >> 16) & 0xFFFFu) / 65536f;
        }

        // Cân Đẩu Vân is golden; others can be had in the shop.
        private Color CloudColour(RealmInfo realm)
        {
            switch (_cloudCode)
            {
                case 1: return Color.FromArgb(196, 222, 255);
                case 2: return Color.FromArgb(255, 112, 52);
                case 3: return Color.FromArgb(70, 226, 172);
                case 4: return Color.FromArgb(172, 104, 255);
                case 5: return Rainbow((float)(_animTime * 0.10));
                default: return Mix(realm.GlowColor, Color.FromArgb(255, 204, 100), 0.80f);
            }
        }

        protected virtual void DrawCloudBehind(float x, float y, float grown, RealmInfo realm)
        {
            Color gold = CloudColour(realm);
            bool pale = _star == 1 && _cloudCode == 0;
            foreach (CloudBank bank in new CloudBank[] { _cloudBack, _cloudFront })
            {
                bank.Begin();
                bank.Shade = Mix(Mix(gold, Color.FromArgb(150, 96, 104), 0.58f), Color.FromArgb(150, 142, 168), pale ? 0.6f : 0f);
                bank.Body = Mix(gold, Color.FromArgb(255, 238, 214), pale ? 0.80f : 0.62f - 0.06f * _star);
                bank.Light = Color.FromArgb(255, 253, 244);
                bank.Glow = gold;
            }

            V3 seat = CloudAt(HipX, 0.99f, 0f, x, y);
            _cloudMiddle = seat.Y + 0.015f * _side;
            _cloudTall = 0.115f * _side;
            _lights.Add(LightBatch.Disc, seat.X, seat.Y + 0.02f * _side, 1.05f * _side * grown, 0.46f * _side * grown, 0f, gold, 0.34f * grown);
            if (_rush > 0.25f && grown > 0.6f) AddWind(x, y, gold, (_rush - 0.25f) * grown);
            DrawLights();

            for (int i = 0; i < _wake.Count; i++)
            {
                Puff p = _wake[i];
                float left = p.Life / p.Full, young = Math.Min(1f, (1f - left) * 7f);
                _cloudBack.Add(p.X - Jx[0] + x, p.Y - Jy[0] + y, -0.30f * _side, p.R * (0.6f + 0.4f * young) * (1.25f - 0.35f * left), 0.85f * left * left * (3f - 2f * left), 1.0f, p.Seed);
            }
            if (grown > 0.01f)
            {
                double t = _animTime;
                float longer = 1f + 0.30f * _rush;
                // The bank: a ring of big lobes around his feet, filled in the middle.
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 0.698f + 0.2f, ring = i < 9 ? 1f : 0f;
                    float dx = ring > 0f ? 0.200f * (float)Math.Cos(a) : (i - 10) * 0.105f, z = ring * 0.095f * (float)Math.Sin(a), r = i < 9 ? 0.066f + 0.018f * Hash(i, 1) : 0.080f;
                    Lobe(x, y, dx * (dx < 0f ? longer : 1f), 0.038f + 0.008f * Hash(i, 2) - 0.10f * Math.Max(0f, z), z, r * (1f - 2.2f * Math.Max(0f, z)), i, grown, t, 1f);
                }
                // It tapers off behind him and curls up in front.
                for (int i = 0; i < 9; i++)
                {
                    float wave = 0.0065f * (i + 1) * (float)Math.Sin(t * (2.6 + 3.5 * _rush) - i * 0.55);
                    Lobe(x, y, -(0.225f + 0.034f * i) * longer, 0.040f + wave - 0.003f * i, 0.02f * (i % 2 == 0 ? 1f : -1f), 0.062f - 0.0044f * i, 20 + i, grown, t, 1f - 0.085f * i);
                }
                for (int i = 0; i < 4; i++)
                {
                    float a = 0.5f - i * 1.05f - 0.25f * (float)Math.Sin(t * 1.6);
                    Lobe(x, y, 0.232f + 0.050f * (float)Math.Cos(a), 0.022f + 0.050f * (float)Math.Sin(a), 0.01f, 0.046f - 0.0075f * i, 30 + i, grown, t, 1f);
                }
                // Small billows roll over it from the front to the back.
                for (int i = 0; i < 14; i++)
                {
                    float p = Hash(i, 3) + _drift * (0.75f + 0.5f * Hash(i, 4));
                    int round = (int)p;
                    p -= round;
                    float z = (Hash(i, 5 + round % 50) * 2f - 1f) * 0.13f, size = (float)Math.Pow(Math.Sin(p * Math.PI), 0.55);
                    float dx = 0.235f - p * 0.50f * longer;
                    Lobe(x, y, dx, 0.030f - 0.045f * (float)Math.Sin(p * Math.PI) * (1f - Math.Abs(z) * 4f) + Math.Abs(z) * 0.12f, z, (0.030f + 0.018f * Hash(i, 6)) * size, 40 + i, grown, t, 0.95f);
                }
                // These lie in front of the feet, which sink in a little.
                for (int i = 0; i < 7; i++)
                {
                    float dx = -0.175f + 0.060f * i + 0.012f * (float)Math.Sin(t * 1.3 + i * 1.7);
                    float r = (0.034f + 0.011f * Hash(i, 7)) * grown;
                    V3 at = CloudAt(HipX + dx, FeetY + 0.012f + r * 0.55f + 0.006f * (float)Math.Sin(t * 1.9 + i * 2.1), 0.045f, x, y);
                    _cloudFront.Add(at.X, at.Y, at.Z, r * _side, grown, 1.9f, 70 + i);
                }
            }
            _cloudBack.Lay(Target, _cloudMiddle, _cloudTall, _side > 230f);
            V3 feet = CloudAt(HipX, FeetY + 0.012f, 0f, x, y);
            _lights.Shade(feet.X, feet.Y, 0.40f * _side, 0.085f * _side, 0f, 0.42f * grown / (1f + 0.03f * _pose[WukongPose.AIR]));
            DrawLights();
        }

        private void Lobe(float x, float y, float dx, float dy, float z, float r, int i, float grown, double t, float strength)
        {
            float turn = (float)(t * (0.9 + 0.7 * Hash(i, 8))) + i * 2.4f, open = Smooth(0f, 1f, grown * 1.5f - 0.5f * Hash(i, 9));
            Heading h = Way;
            // The bank itself really turns around with him: what was in front comes to lie at the side.
            float deep = Math.Abs(h.Cos) * z;
            V3 at = CloudAt(HipX + dx * (0.55f + 0.45f * open) + 0.008f * (float)Math.Cos(turn), FeetY + dy + 0.007f * (float)Math.Sin(turn), deep, x, y);
            (deep > 0.085f ? _cloudFront : _cloudBack).Add(at.X, at.Y, at.Z * 0.45f, r * open * (1f + 0.05f * (float)Math.Sin(turn * 1.3f)) * _side, Math.Min(1f, open * 1.6f) * strength, 1.1f + 1.1f * strength, i);
        }

        // Fine lines of air along the way.
        private void AddWind(float x, float y, Color c, float power)
        {
            float moving = (float)Math.Sqrt(_velX * _velX + _velY * _velY), face = Way.Cos;
            float ux = moving > 60f ? -_velX / moving : -face, uy = moving > 60f ? -_velY / moving : 0f;
            for (int i = 0; i < 5; i++)
            {
                double run = _animTime * (1.5 + 0.7 * Hash(i, 11)) + Hash(i, 12);
                int round = (int)run;
                float p = (float)(run - round), side = (Hash(i * 7 + round, 13) - 0.5f) * 0.80f, from = (0.10f + 0.55f * p) * _side, len = (0.16f + 0.22f * Hash(i, 14)) * _side;
                float sx = x - uy * side * _side + ux * from, sy = y + 0.10f * _side + ux * side * _side + uy * from;
                float k = (float)Math.Sin(p * Math.PI) * Math.Min(1f, power * 1.5f);
                _lights.Beam(new PointF[] { new PointF(sx, sy), new PointF(sx + ux * len * 0.4f, sy + uy * len * 0.4f), new PointF(sx + ux * len, sy + uy * len) },
                    new float[] { 0.25f, 0.0024f * _side, 0.15f }, Color.FromArgb(255, 250, 232), c, 0.34f * k);
            }
        }
    }
}
