using Microsoft.Xna.Framework;
using Vertex=Microsoft.Xna.Framework.Graphics.VertexPositionColorTexture;
using static System.MathF;

namespace KessokuBanndoMotion;

// A single pleated surface anchored to the waist, in right-facing atlas units.
public sealed class Skirt
{
    internal const int Rows=16;
    internal readonly Vertex[] FrontMesh=new Vertex[Rows*4], Lining=new Vertex[Rows*4];
    struct Spring
    {
        public float X,V;
        public void Step(float goal,float rate,float dt)
        {
            V+=((goal-X)*rate*rate-1.65f*rate*V)*dt;
            X+=V*dt;
        }
    }
    Spring upper,hem,flare;
    double last=-1;
    int facing;
    float phase,previous,lean,spread,tilt,fold,gap;
    public float Offset=>hem.X;
    public float Flare=>flare.X;

    public void Advance(double now,int dir,bool water,float vx,float vy,float waist,float right,float left)
    {
        if(!double.IsFinite(now)||!float.IsFinite(vx+vy+waist+right+left))return;
        float dt=(float)(now-last);
        bool reset=last<0||dir!=facing||dt<0||dt>.25f;
        if(!reset&&dt<.0001f)return;
        last=now;facing=dir;
        float r=Pose.Wrap(right-waist)*dir,l=Pose.Wrap(left-waist)*dir;
        float a=Sin(r),b=Sin(l);
        // Follow the knee bisector without spring lag when either leg lifts deeply.
        float middle=(r+l)*.5f;
        fold=Pose.Ease((Max(Abs(r),Abs(l))-.56f)/.65f);
        tilt=fold*Math.Clamp(middle,-2.35f,2.35f);
        gap=Min(1.18f,Abs(r-l)*.5f);
        lean=Math.Clamp(-28*(a+b),-46,46);
        spread=Min(30,Abs(a-b)*26);
        float speed=Math.Clamp((vx*Cos(waist)-vy*Sin(waist))*dir,-8,8);
        if(reset){
            upper=hem=flare=default;previous=speed;phase=0;return;
        }
        float accel=Math.Clamp((speed-previous)/dt,-22,22);
        previous=speed;
        int steps=(int)Ceiling(dt*120);
        float h=dt/steps,rate=water?.65f:1;
        for(int i=0;i<steps;i++){
            phase=(phase+h*(water?2.6f:3+Abs(speed)*1.55f))%(2*PI);
            float wind=water?-4-1.4f*speed+4*Sin(phase):
                -1.45f*speed-.44f*accel+6*Sin(waist)*dir+.34f*Abs(speed)*Sin(phase);
            upper.Step(wind,23*rate,h);
            hem.Step(upper.X,16*rate,h);
            flare.Step(.25f*spread+(water?3:0),19*rate,h);
        }
    }

    internal void Build(Vector2 pos,float scale,float rotation,int dir,Color tint,float frontZ,float backZ)
    {
        var shadow=new Color(tint.ToVector4()*new Vector4(.58f,.59f,.68f,1));
        for(int row=0;row<=Rows;row++){
            float t=(float)row/Rows;
            float u=Max(0,(t-.125f)/.875f),bend=u*u;
            float x=lean*u+upper.X*u*(1-u)+hem.X*bend;
            float width=40+spread*.78f*u+Max(0,flare.X)*bend;
            float y=-20+128*t-(.36f*Abs(lean)+.20f*spread)*bend;
            // Reserve lateral room for both thighs before applying the trailing offset.
            float stride=Pose.Ease((gap-.12f)/.42f);
            x-=stride*(upper.X*u*(1-u)+hem.X*bend)*.68f;
            width+=stride*9*Min(1,u*2);
            float support=Max(0,76*Sin(gap)-12);
            width+=fold*(40+support*Min(1,u*1.48f)-width);
            x+=fold*(-1.8f+.17f*hem.X*bend-x);
            y+=fold*(-20+128*t-16*Sin(gap)*bend-y);
            for(int side=0;side<2;side++){
                int sign=side*2-1;
                float lift=(1-fold)*Max(0,sign*lean)*.3f*bend;
                Vector2 Screen(float dx,float dy){
                    Vector2 hip=new(-1.8f,6.7f);
                    var p=hip+Pose.Rotate(new Vector2(dx,dy)-hip,tilt);
                    return pos+Pose.Rotate(new Vector2(p.X*dir,p.Y)*scale,rotation);
                }
                var uv=new Vector2(side,t);
                int k=row*4+(dir>0?side:1-side);
                var f=new Vertex(new Vector3(Screen(x+sign*width,y-lift),frontZ),tint,uv);
                var b=new Vertex(new Vector3(Screen(x+sign*(width-2*u),y-lift+3*bend),backZ),shadow,uv);
                if(row<Rows){FrontMesh[k]=f;Lining[k]=b;}
                if(row>0){FrontMesh[k-2]=f;Lining[k-2]=b;}
            }
        }
    }
}
