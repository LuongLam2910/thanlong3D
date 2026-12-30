using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DesktopDragon3D
{
    // Time-based choreography; the existing supplied artwork remains untouched.
    // All motion values are normalized (seconds, degrees, sprite-relative units).
    internal struct PikachuMotionPose
    {
        public float X, Y, Tilt, Bob, Spin;
        public float Charge, Beam, TailGlow, Dash, Strike;
        public float Gait, Ear, Tail, Paw, Blink;
    }

    internal static class PikachuMotion
    {
        public static float Clamp(float x, float lo, float hi) { return Math.Max(lo, Math.Min(hi, x)); }
        public static float Unit(float x) { return Clamp(x, 0f, 1f); }
        public static float Ease(float x) { x = Unit(x); return x * x * (3f - 2f * x); }
        public static float Range(float x, float a, float b) { return Unit((x - a) / (b - a)); }
        public static float Ramp(float x, float a, float b) { return Ease(Range(x, a, b)); }
        public static float Pulse(float x, float a, float b, float c, float d)
        { return Ramp(x, a, b) * (1f - Ramp(x, c, d)); }
        public static float Sin(float x) { return (float)Math.Sin(x); }
        public static float Cos(float x) { return (float)Math.Cos(x); }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * t; }

        public static float DefaultDuration(PikachuAction action)
        {
            switch (action)
            {
                case PikachuAction.Thunderbolt: return 2.8f;
                case PikachuAction.IronTail: return 1.9f;
                case PikachuAction.VoltTackle: return 2.4f;
                case PikachuAction.Jump: return 1.3f;
                case PikachuAction.WaveHappy: return 2.6f;
                default: return 2f;
            }
        }

        public static PikachuMotionPose Evaluate(PikachuAction action, float t, float global, float duration,
            float speed, float vx, float vy, float facing, bool held, float gait)
        {
            float u = Unit(t / Math.Max(0.25f, duration));
            PikachuMotionPose p = new PikachuMotionPose();
            float sleep = action == PikachuAction.Sleep ? 1f : 0f;
            float breath = Sin(global * (sleep > 0 ? 2.5f : 3.1f));
            p.X = 1f - breath * 0.009f; p.Y = 1f + breath * 0.015f;
            p.Ear = Sin(global * 2.7f - 0.5f) * 0.17f;
            p.Tail = Sin(global * 2.2f - 0.9f) * 0.24f;
            p.Paw = Sin(global * 3f) * 0.12f;
            p.Gait = gait;
            float blinkCycle = global % 4.37f;
            p.Blink = Pulse(blinkCycle, 3.88f, 3.94f, 3.96f, 4.07f);
            switch (action)
            {
                case PikachuAction.Walk:
                case PikachuAction.RunChase:
                {
                    float run = action == PikachuAction.RunChase ? 1f : .40f;
                    float moving = Unit(speed / 95f);
                    float step = Cos(gait);
                    float stride = Sin(gait);
                    p.X += run * .070f * stride * moving;
                    p.Y -= run * .050f * stride * moving;
                    p.Bob = -moving * (2.5f + run * 6f) * (0.5f - 0.5f * step);
                    p.Tilt = facing * (run * 5f + Clamp(vy / 75f, -13f, 13f)) * moving;
                    p.Ear = Sin(gait - .75f) * moving;
                    p.Tail = Sin(gait - 1.2f) * moving;
                    p.Paw = stride * moving;
                    break;
                }
                case PikachuAction.Jump:
                {
                    float load = Pulse(u, 0f, .11f, .14f, .22f);
                    float flight = Pulse(u, .15f, .28f, .65f, .81f);
                    float land = Pulse(u, .76f, .84f, .89f, .99f);
                    p.X += .17f * load - .11f * flight + .15f * land;
                    p.Y += -.19f * load + .15f * flight - .16f * land;
                    p.Tilt = facing * (-11f * flight * Cos(Range(u,.17f,.79f) * (float)Math.PI));
                    p.Ear += .9f * flight * Sin(u * 10f - .6f);
                    p.Tail += .8f * flight;
                    p.Paw += flight;
                    break;
                }
                case PikachuAction.Thunderbolt:
                {
                    float load = held ? Ramp(t, .02f, .42f) : Ramp(u, .01f, .23f);
                    float beam = held ? Ramp(t, .42f, .54f) : Pulse(u, .23f, .31f, .74f, .87f);
                    float recover = held ? 1f : 1f - Ramp(u, .76f, .99f);
                    float recoil = beam * (.6f + .4f * Sin(t * 27f));
                    p.Charge = recover * Math.Max(load * .8f, beam);
                    p.Beam = beam;
                    p.X += .12f * load * recover - .025f * recoil;
                    p.Y -= .15f * load * recover - .07f * beam;
                    p.Tilt = facing * (-8f * load * recover + 6f * beam);
                    p.Bob = -recoil * 1.8f;
                    p.Ear = -.8f * load * recover + .45f * beam * Sin(t * 30f);
                    p.Tail = .9f * load * recover + .45f * recoil;
                    p.Paw = load * recover - .4f * beam;
                    p.Blink = 0f;
                    break;
                }
                case PikachuAction.IronTail:
                {
                    float crouch = Pulse(u, 0f, .12f, .16f, .27f);
                    float swing = Ramp(u, .25f, .70f);
                    float flight = Pulse(u, .19f, .30f, .64f, .77f);
                    float land = Pulse(u, .73f, .82f, .88f, .99f);
                    p.Spin = facing * 360f * swing;
                    if (swing >= .9999f) p.Spin = 0f;
                    p.TailGlow = Pulse(u, .09f, .28f, .71f, .96f);
                    p.Strike = Pulse(u, .33f, .44f, .63f, .76f);
                    p.X += .16f * crouch - .09f * flight + .12f * land;
                    p.Y -= .18f * crouch - .09f * flight + .14f * land;
                    p.Tilt = -facing * 12f * crouch;
                    p.Tail = -1.1f * crouch + 1.4f * p.Strike;
                    p.Ear = -flight * .75f;
                    p.Paw = flight * .65f;
                    p.Blink = 0f;
                    break;
                }
                case PikachuAction.VoltTackle:
                {
                    float prep = Pulse(u, 0f, .12f, .18f, .28f);
                    float dash = Pulse(u, .20f, .34f, .66f, .89f);
                    float brake = Pulse(u, .72f, .83f, .87f, .99f);
                    p.Dash = dash;
                    p.Charge = Math.Max(prep * .88f, dash);
                    p.X += .15f * prep + .20f * dash + .15f * brake;
                    p.Y -= .18f * prep + .12f * dash + .13f * brake;
                    p.Tilt = facing * (8f * dash - 9f * brake);
                    p.Bob = -dash * (2.5f + 2f * Sin(gait));
                    p.Ear = -.9f * dash + .3f * Sin(gait - .9f);
                    p.Tail = Sin(gait - 1.4f) * dash - .65f * prep;
                    p.Paw = Sin(gait) * dash;
                    p.Blink = 0f;
                    break;
                }
                case PikachuAction.AngrySparks:
                    p.Charge = Pulse(u, 0f, .16f, .74f, 1f) * .75f;
                    p.X += .09f * p.Charge; p.Y -= .11f * p.Charge;
                    p.Ear = -.7f + .22f * Sin(t * 12f);
                    p.Tail = .7f * Sin(t * 9f);
                    p.Tilt = facing * 3f * Sin(t * 14f);
                    p.Blink = 0f;
                    break;
                case PikachuAction.Sleep:
                    p.X = 1f + .011f * breath; p.Y = 1f + .023f * breath;
                    p.Ear = .13f * Sin(global * 1.4f); p.Tail = .14f * Sin(global * 1.8f);
                    p.Paw = 0f; p.Blink = 0f;
                    break;
                case PikachuAction.WaveHappy:
                    p.Paw = Sin(t * 12f) * .98f;
                    p.Ear = Sin(t * 5f - .7f) * .65f;
                    p.Tail = Sin(t * 5.2f - 1.2f) * .8f;
                    p.Tilt = 4f * Sin(t * 5.5f);
                    p.Bob = -5f * (0.5f - 0.5f * Cos(t * 5.5f));
                    break;
                case PikachuAction.PetHappy:
                    p.Paw = .3f * Sin(t * 5.5f); p.Ear = .65f * Sin(t * 5f);
                    p.Tail = .8f * Sin(t * 7f);
                    p.X += .04f * Sin(t * 5f); p.Y -= .04f * Sin(t * 5f);
                    p.Tilt = 3.5f * Sin(t * 4f);
                    break;
                case PikachuAction.EatKetchup:
                case PikachuAction.EatBerry:
                    p.Paw = .75f * Sin(t * 8f);
                    p.Tail = .38f * Sin(t * 5f - .6f);
                    p.Tilt = 2f * Sin(t * 4f);
                    p.Y += .025f * Sin(t * 8f);
                    break;
                case PikachuAction.Dragged:
                    p.Tilt = Clamp(-vx * .025f, -26f, 26f);
                    p.X -= .07f; p.Y += .08f;
                    p.Ear = Clamp(-vy / 420f, -1f, 1f);
                    p.Tail = Clamp(-vx * facing / 430f, -1.2f, 1.2f);
                    p.Paw = Sin(global * 7f) * .5f;
                    break;
            }
            return p;
        }

        // Deterministic travel curves shared by the overlay and QA. No bouncing off
        // the screen edge, nor a sudden downward fall after an airborne dash.
        public static float Leap(float u, float start, float end)
        {
            float k = Range(u, start, end);
            return 4f * k * (1f - k);
        }

        public static float DashTravel(float u)
        {
            // accelerate, maintain speed, then ease out; constant and continuous
            // velocity in the midsection (integral of a trapezoidal speed profile).
            float x = Range(u, .19f, .89f);
            const float a = .21f;
            const float b = .76f;
            const float area = .5f * a + (b - a) + .5f * (1f - b);
            if (x < a) return .5f * x * x / a / area;
            if (x < b) return (.5f * a + x - a) / area;
            float z = 1f - x;
            return 1f - .5f * z * z / (1f - b) / area;
        }
    }

    // Small control lattice with an inverse, continuous texture warp.
    // This is 2.5D deformation, not a newly drawn character or a 3D model.
    internal sealed class PikachuSpriteMesh : IDisposable
    {
        private const int Cells = 18;
        private const int Pad = 31;
        private readonly int _w, _h, _ow, _oh;
        private readonly int[] _src, _dest;
        private readonly Bitmap _out;
        private readonly float[] _dx = new float[(Cells + 1) * (Cells + 1)];
        private readonly float[] _dy = new float[(Cells + 1) * (Cells + 1)];

        public PikachuSpriteMesh(Bitmap source, int maxDimension)
        {
            float factor = Math.Min(1f, (float)maxDimension / Math.Max(source.Width,source.Height));
            _w = Math.Max(1,(int)Math.Round(source.Width * factor));
            _h = Math.Max(1,(int)Math.Round(source.Height * factor));
            _ow = _w + Pad * 2; _oh = _h + Pad * 2;
            _src = new int[_w * _h]; _dest = new int[_ow * _oh];
            _out = new Bitmap(_ow, _oh, PixelFormat.Format32bppPArgb);
            using (Bitmap copy = new Bitmap(_w, _h, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(copy))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(source, 0, 0, _w, _h);
                }
                BitmapData data = copy.LockBits(new Rectangle(0,0,_w,_h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                try
                {
                    for (int y=0; y<_h; y++)
                        Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), _src, y * _w, _w);
                }
                finally { copy.UnlockBits(data); }
            }
        }

        private void Move(float cx,float cy,float rx,float ry,float dx,float dy)
        {
            for (int j=0; j<=Cells; j++)
            {
                float y = ((float)j * _oh / Cells - Pad) / _h;
                for (int i=0; i<=Cells; i++)
                {
                    float x = ((float)i * _ow / Cells - Pad) / _w;
                    float qx = (x-cx)/rx, qy=(y-cy)/ry;
                    float d=qx*qx+qy*qy;
                    if (d>=1f) continue;
                    float k=(1f-d)*(1f-d);
                    int n=j*(Cells+1)+i;
                    _dx[n]+=dx*k; _dy[n]+=dy*k;
                }
            }
        }

        private void BuildRig(int rig, PikachuMotionPose p)
        {
            Array.Clear(_dx, 0, _dx.Length); Array.Clear(_dy,0,_dy.Length);
            float e=p.Ear, tail=p.Tail, paw=p.Paw;
            // Each group acts on selected regions of the provided pose: distal
            // ear/limb/tail motion fades toward the attachment to avoid seams.
            if (rig == 1) // running profile
            {
                Move(.12f,.20f,.29f,.31f,.018f*tail,.067f*tail);
                Move(.60f,.17f,.22f,.20f,-.045f*e,.034f*e);
                Move(.79f,.12f,.17f,.20f,-.037f*e,.038f*e);
                Move(.89f,.77f,.20f,.22f,.072f*paw,-.052f*paw);
                Move(.75f,.88f,.18f,.18f,-.078f*paw,.047f*paw);
                Move(.23f,.91f,.19f,.18f,-.077f*paw,-.047f*paw);
                Move(.42f,.92f,.15f,.16f,.073f*paw,.047f*paw);
                Move(.75f,.45f,.23f,.27f,.012f*paw,-.016f*paw);
            }
            else if (rig == 2) // low fighting pose
            {
                Move(.15f,.13f,.29f,.31f,.059f*tail,-.042f*tail);
                Move(.29f,.31f,.23f,.32f,.029f*tail,-.018f*tail);
                Move(.44f,.39f,.21f,.25f,-.031f*e,.051f*e);
                Move(.79f,.30f,.18f,.23f,.034f*e,.049f*e);
                Move(.43f,.92f,.20f,.17f,-.024f*paw,.028f*paw);
                Move(.91f,.91f,.18f,.16f,.033f*paw,-.024f*paw);
                Move(.78f,.66f,.24f,.24f,.008f*paw,-.011f*paw);
            }
            else if (rig == 3) // curled sleeping pose
            {
                Move(.09f,.55f,.19f,.25f,-.035f*e,.035f*e);
                Move(.55f,.06f,.23f,.21f,.023f*e,-.022f*e);
                Move(.77f,.85f,.27f,.27f,.026f*tail,.04f*tail);
            }
            else if (rig == 4) // eating, arms and prop move together
            {
                Move(.34f,.09f,.19f,.23f,-.036f*e,.028f*e);
                Move(.86f,.24f,.22f,.23f,.046f*e,.019f*e);
                Move(.88f,.47f,.20f,.29f,.019f*tail,.051f*tail);
                Move(.30f,.61f,.33f,.34f,.014f*paw,-.029f*paw);
                Move(.49f,.69f,.27f,.23f,.014f*paw,-.028f*paw);
            }
            else // upright, expressive face and raised paw
            {
                Move(.10f,.095f,.23f,.23f,-.055f*e,.025f*e);
                Move(.76f,.07f,.22f,.21f,.052f*e,.031f*e);
                Move(.90f,.34f,.21f,.29f,.016f*tail,.060f*tail);
                Move(.76f,.52f,.17f,.19f,.025f*paw,-.043f*paw);
                Move(.30f,.74f,.15f,.18f,-.015f*paw,.023f*paw);
                Move(.24f,.96f,.17f,.10f,-.010f*paw,0);
                Move(.63f,.96f,.17f,.10f,.010f*paw,0);
                // Compress the eye regions vertically for a brief soft blink.
                if (p.Blink > .01f)
                {
                    Move(.30f,.323f,.078f,.052f,0,.023f*p.Blink);
                    Move(.30f,.390f,.078f,.052f,0,-.023f*p.Blink);
                    Move(.535f,.31f,.078f,.052f,0,.023f*p.Blink);
                    Move(.535f,.375f,.078f,.052f,0,-.023f*p.Blink);
                }
            }
        }

        private static int Mix(int x, int y, float a)
        {
            int r=(int)((x&255)+((y&255)-(x&255))*a+.5f);
            int g=(int)(((x>>8)&255)+(((y>>8)&255)-((x>>8)&255))*a+.5f);
            int b=(int)(((x>>16)&255)+(((y>>16)&255)-((x>>16)&255))*a+.5f);
            int q=(int)(((x>>24)&255)+(((y>>24)&255)-((x>>24)&255))*a+.5f);
            return r | (g<<8) | (b<<16) | (q<<24);
        }

        private int Sample(float x,float y)
        {
            // Transparent padding; clamp only when an actual sample is in range.
            if (x < -1f || y < -1f || x >= _w || y >= _h) return 0;
            int ix=(int)Math.Floor(x), iy=(int)Math.Floor(y);
            float fx=x-ix, fy=y-iy;
            int a=0,b=0,c=0,d=0;
            if(iy>=0 && iy<_h) { if(ix>=0) a=_src[iy*_w+ix]; if(ix+1<_w) b=_src[iy*_w+ix+1]; }
            if(iy+1<_h) { if(ix>=0) c=_src[(iy+1)*_w+ix]; if(ix+1<_w) d=_src[(iy+1)*_w+ix+1]; }
            if ((a|b|c|d)==0) return 0;
            return Mix(Mix(a,b,fx),Mix(c,d,fx),fy);
        }

        private static int Silver(int pixel, float glow)
        {
            int a=(int)((uint)pixel>>24);
            if (a==0 || glow<=.01f) return pixel;
            int b=(int)((pixel&255)+(a-(pixel&255))*glow);
            int g=(int)(((pixel>>8)&255)+(a*.97f-((pixel>>8)&255))*glow);
            int r=(int)(((pixel>>16)&255)+(a*.90f-((pixel>>16)&255))*glow);
            return (a<<24)|(r<<16)|(g<<8)|b;
        }

        public Bitmap Frame(int rig,PikachuMotionPose pose)
        {
            BuildRig(rig,pose);
            int pitch=Cells+1;
            float gxUnit=(float)Cells/_ow, gyUnit=(float)Cells/_oh;
            for(int y=0; y<_oh; y++)
            {
                float gy=y*gyUnit; int j=(int)gy; float fy=gy-j;
                int row=j*pitch;
                for(int x=0;x<_ow;x++)
                {
                    float gx=x*gxUnit; int i=(int)gx; float fx=gx-i;
                    int n=row+i;
                    float dx=PikachuMotion.Lerp(PikachuMotion.Lerp(_dx[n],_dx[n+1],fx),PikachuMotion.Lerp(_dx[n+pitch],_dx[n+pitch+1],fx),fy);
                    float dy=PikachuMotion.Lerp(PikachuMotion.Lerp(_dy[n],_dy[n+1],fx),PikachuMotion.Lerp(_dy[n+pitch],_dy[n+pitch+1],fx),fy);
                    float sx=x-Pad-dx*_w, sy=y-Pad-dy*_h;
                    int pix=Sample(sx,sy);
                    if (rig==2 && pose.TailGlow>.01f && sx<_w*.39f && sy<_h*.47f)
                    {
                        float region=(1f-PikachuMotion.Ramp(sx/_w,.31f,.39f))*(1f-PikachuMotion.Ramp(sy/_h,.36f,.47f));
                        pix=Silver(pix, region*pose.TailGlow*.88f);
                    }
                    _dest[y*_ow+x]=pix;
                }
            }
            BitmapData data=_out.LockBits(new Rectangle(0,0,_ow,_oh),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
            try
            {
                for(int y=0;y<_oh;y++) Marshal.Copy(_dest,y*_ow,IntPtr.Add(data.Scan0,y*data.Stride),_ow);
            }
            finally { _out.UnlockBits(data); }
            return _out;
        }

        public int Padding { get { return Pad; } }
        public int MaxDimension { get { return Math.Max(_w,_h); } }
        public int SourceWidth { get { return _w; } }
        public int SourceHeight { get { return _h; } }
        public void Dispose() { _out.Dispose(); }
    }
}
