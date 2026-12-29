using Microsoft.Xna.Framework;
using static System.MathF;

namespace KessokuBanndoMotion;

// Canonical coordinates: origin at torso centre, X towards the face, Y down,
// distances in jacket atlas pixels. Never mutate a physics body's transform.
internal readonly record struct Pose(Vector2 Head, float T, float H, float HeadScale)
{
    public static Vector2 Rotate(Vector2 p, float a)
    {
        var (s,c) = SinCos(a);
        return new(c*p.X-s*p.Y,s*p.X+c*p.Y);
    }
    public static float Wrap(float a) => IEEERemainder(a,2*PI);
    public static float Ease(float t) { t=Math.Clamp(t,0,1); return t*t*(3-2*t); }
    public static Pose FromDraw(Vector2 torso,Vector2 head,float torsoAngle,float headAngle,
                                float torsoScale,float headScale,int dir)
    {
        Vector2 d=head-torso;
        float t=Wrap(-torsoAngle*dir);
        return new(new Vector2(d.X*dir,-d.Y)/torsoScale,t,t+Wrap((torsoAngle-headAngle)*dir),
                   2*headScale/torsoScale);
    }
    public bool Valid => float.IsFinite(Head.X+Head.Y+T+H+HeadScale) &&
        HeadScale is > .65f and < 1.5f && Head.LengthSquared() is > 900 and < 16900 &&
        Abs(H-T)<1.65f;
    public Vector2 Skull(float x,float y) => Head+Rotate(new Vector2(x,y)*HeadScale,H);
    public bool Ponytail {get;init;}
    public bool NearTail {get;init;}
    public float Segment => Ponytail ? 210f/Hair.Count : Hair.Length;
    public Vector2 Root => Ponytail ? Skull(NearTail?-14:-24,-20) : Skull(-14.35f,-4);
}

internal sealed class Hair
{
    public const int Count=8;
    public const float Length=165f/Count;
    internal readonly Vector2[] Nodes=new Vector2[Count+1];
    readonly Vector2[] prev=new Vector2[Count+1];
    double last=double.NaN, remainder;
    float oldSpeed, phase;
    int facing;
    Pose previous;

    public void Advance(double now,int dir,bool wet,float speed,float vertical,Pose p)
    {
        if(!double.IsFinite(now)||!p.Valid||!float.IsFinite(speed+vertical))
            throw new ArgumentException("Invalid head or velocity");
        speed=Math.Clamp(speed,-8,8);
        double span=now-last;
        Vector2 root=p.Root;
        if(!double.IsFinite(span)||span<0||span>.25||dir!=facing||
           Vector2.DistanceSquared(Nodes[0],root)>36*36||Abs(Pose.Wrap(p.T-previous.T))>.8f)
        {
            Vector2 segment=Pose.Rotate(new Vector2(0,p.Segment),p.T);
            for(int j=0;j<=Count;j++) Nodes[j]=prev[j]=root+segment*j;
            facing=dir; previous=p; oldSpeed=speed; last=now; remainder=phase=0;
            return;
        }
        // Accumulate time at 120 Hz, including high refresh rates and repeated render passes.
        remainder+=span*120;
        int steps=(int)Floor((float)(remainder+.000001));
        if(steps==0)
        {
            Vector2 shift=root-Nodes[0];
            for(int i=0;i<=Count;i++){Nodes[i]+=shift;prev[i]+=shift;}
            last=now;
            return;
        }
        remainder-=steps;
        float ax=Math.Clamp((speed-oldSpeed)*120/steps,-65,65);
        Vector2 start=Nodes[0];
        for(int i=1;i<=steps;i++)
        {
            float a=(float)i/steps;
            float t=previous.T+Pose.Wrap(p.T-previous.T)*a;
            float h=t+(previous.H-previous.T)*(1-a)+(p.H-p.T)*a;
            Step(Vector2.Lerp(start,root,a),t,h,wet,speed,ax,vertical,p.Segment,p.Ponytail?(p.NearTail?24:27):(wet?19:21));
        }
        previous=p;oldSpeed=speed;last=now;
    }

    void Step(Vector2 root,float t,float h,bool wet,float speed,float ax,float vertical,float segmentLength,float clearance)
    {
        float drag=wet?.925f:.945f;
        phase=(phase+1f/48)%(2*PI);
        for(int j=1;j<=Count;j++)
        {
            Vector2 a=Nodes[j];
            float fx=wet?-115*speed:-205*speed-5*ax;
            float fy=wet?-90+65*Sin(phase+(float)j/Count)-115*Math.Clamp(vertical,-6,6):1890;
            Nodes[j]=a+(a-prev[j])*drag+new Vector2(fx,fy)/14400;
            prev[j]=a;
        }
        Nodes[0]=root;
        for(int k=0;k<8;k++)
        for(int j=Count;j>0;j--)
        {
            var d=Nodes[j]-Nodes[j-1];
            var correction=d*(1-segmentLength/Max(.01f,d.Length()));
            float w=j==1?0:.5f;
            Nodes[j-1]+=correction*w;
            Nodes[j]-=correction*(1-w);
        }
        float angle=t;
        for(int j=1;j<=Count;j++)
        {
            var a=Nodes[j-1];
            var d=Nodes[j]-a;
            float u=(float)j/Count;
            float next=t+Pose.Wrap(Atan2(-d.X,d.Y)-t);
            float rest=t+(h-t)*.48f*Max(0,1-u*3);
            next+=(rest-next)*(j==1?.18f:j==2?.035f:.002f);
            float bend=j==1?.34f:.21f;
            var local=Pose.Rotate(a,-t);
            float guard=local.Y<30?Asin(Math.Clamp((local.X+clearance)/segmentLength,-.18f,.36f)):-.25f;
            angle=Math.Clamp(Math.Clamp(next,angle-bend,angle+bend),
                             t+Max(guard,-.1f-u*.09f),t+.30f+u*.72f);
            Nodes[j]=a+new Vector2(-Sin(angle),Cos(angle))*segmentLength;
        }
    }
}
