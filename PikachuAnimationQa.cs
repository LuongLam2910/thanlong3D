using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace DesktopDragon3D
{
    internal static class PikachuAnimationQa
    {
        private static void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("Animation QA: " + name);
        }

        private static PikachuMotionPose Pose(PikachuAction action, float u)
        {
            float d=PikachuMotion.DefaultDuration(action);
            return PikachuMotion.Evaluate(action,u*d,u*d,d,420f,420f,0f,1f,false,u*30f);
        }

        public static void Run(DragonAssetBundle assets, string folder)
        {
            Directory.CreateDirectory(folder);
            StringBuilder report=new StringBuilder();
            Check(Pose(PikachuAction.Thunderbolt,.10f).Beam==0f,"no beam before charge");
            Check(Pose(PikachuAction.Thunderbolt,.50f).Beam>.95f,"beam at release");
            Check(Pose(PikachuAction.Thunderbolt,.97f).Beam==0f,"beam stops before idle");
            Check(Pose(PikachuAction.IronTail,.50f).Strike>.90f,"tail strike peak");
            Check(Pose(PikachuAction.IronTail,1f).Spin==0f,"tail spin settles at recovery");
            Check(Pose(PikachuAction.VoltTackle,.05f).Dash==0f,"dash waits for windup");
            Check(Pose(PikachuAction.VoltTackle,.50f).Dash>.95f,"dash active");
            Check(Pose(PikachuAction.VoltTackle,1f).Dash==0f,"dash braking ends");
            float last=0f;
            for(int i=0;i<=1000;i++)
            {
                float u=i/1000f, v=PikachuMotion.DashTravel(u);
                Check(v>=last-.00001f && v>=0f && v<=1.00001f,"monotonic travel");
                last=v;
            }
            Check(Math.Abs(last-1f)<.00001f,"dash endpoint");
            Check(Math.Abs(PikachuMotion.Leap(.50f,0f,1f)-1f)<.00001f,"leap apex");
            report.AppendLine("PASS: attack phases, leap, monotonic dash travel");
            foreach(PikachuAction action in Enum.GetValues(typeof(PikachuAction)))
            {
                using(Pikachu25DRenderer renderer=new Pikachu25DRenderer(assets))
                using(Bitmap strip=new Bitmap(1152,318,PixelFormat.Format32bppArgb))
                using(Graphics g=Graphics.FromImage(strip))
                {
                    g.Clear(Color.FromArgb(255,25,32,48));
                    float duration=PikachuMotion.DefaultDuration(action);
                    float[] keys=new float[]{.10f,.30f,.52f,.83f};
                    float elapsed=0f;
                    for(int k=0;k<keys.Length;k++)
                    {
                        float u=keys[k];
                        while(elapsed+1f/60f<=u*duration)
                        {
                            elapsed+=1f/60f;
                            float speed=action==PikachuAction.RunChase||action==PikachuAction.VoltTackle||action==PikachuAction.Walk ? 380f : 0f;
                            PointF? target=action==PikachuAction.Thunderbolt ? (PointF?)new PointF(256f,150f) : null;
                            renderer.StepVisuals(1f/60f,action,120f,240f,speed,0f,1f,1f,target,duration,false);
                        }
                        PikachuMotionPose p=Pose(action,u);
                        Check(!float.IsNaN(p.X)&&!float.IsNaN(p.Y)&&p.X>.6f&&p.Y>.6f,"finite scale: "+action);
                        RenderKeyPose(g, renderer, action, k, u);
                    }
                    strip.Save(Path.Combine(folder,action+".png"),ImageFormat.Png);
                    report.AppendLine("PASS: rendered "+action+" key poses");
                }
            }
            File.WriteAllText(Path.Combine(folder,"QA_RESULTS.txt"),report.ToString(),Encoding.UTF8);
        }

        private static void RenderKeyPose(Graphics g,Pikachu25DRenderer r,PikachuAction a,int k,float u)
        {
            System.Drawing.Drawing2D.GraphicsState st=g.Save();
            try
            {
                g.SetClip(new Rectangle(k*288,0,288,318));
                g.TranslateTransform(k*288,0);
                r.RenderPikachuScene(g,0,0,120,240,1f,1f,a,380f,a==PikachuAction.Sleep);
                using(Brush brush=new SolidBrush(Color.White))
                using(Font font=new Font("Segoe UI",10f))
                    g.DrawString(a+"  "+(int)(u*100f)+"%",font,brush,10,10);
            }
            finally { g.Restore(st); }
        }
    }
}
