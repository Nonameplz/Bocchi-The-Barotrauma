using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Vertex=Microsoft.Xna.Framework.Graphics.VertexPositionColorTexture;
using static System.MathF;

namespace KessokuBanndoMotion;

// SpriteBatch in Barotrauma 1.15 accepts arrays of quads in TL,TR,BL,BR order.
// Duplicate edge vertices exactly, and swap columns on reflection to retain winding.
internal sealed class Surface
{
    public const int Rows=48, Columns=12;
    internal readonly Vertex[] Ribbon=new Vertex[4*Rows];
    internal readonly Vertex[] Collar=new Vertex[4*Columns*3];
    static readonly Vector2 White=new(490f/512,242f/256);
    static readonly Color Skin=new(248,233,218), Shadow=new(231,194,165), Ink=new(99,73,68);
    static Color Shade(Color a,Color b)=>new(a.ToVector4()*b.ToVector4());
    static void Quad(Vertex[] arr,int i,int dir,Vertex a,Vertex b,Vertex c,Vertex d)
    {
        int l=dir>0?0:1, r=1-l;
        arr[i+l]=a;arr[i+r]=b;arr[i+2+l]=c;arr[i+2+r]=d;
    }
    static Vector2 Unit(Vector2 d) => d/Max(.0001f,d.Length());
    static Vector2 Cubic(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float u)
    {
        float v=1-u;
        return v*v*v*a+3*v*v*u*b+3*v*u*u*c+u*u*u*d;
    }
    public void Build(Pose pose, Hair hair, Vector2 pos,float scale,int dir,Color color,float depth,bool ribbon=true,bool ryo=false,bool kita=false,float? hairDepth=null,bool seika=false)
    {
        Vector2 Screen(Vector2 xy)=>pos+new Vector2(xy.X*dir,xy.Y)*scale;
        if(ribbon){
        var nodes=hair.Nodes;
        Span<Vector2> tangents=stackalloc Vector2[Hair.Count+1];
        tangents[0]=new(-Sin(pose.H),Cos(pose.H));
        for(int j=1;j<=Hair.Count;j++)
            tangents[j]=Unit(nodes[Math.Min(Hair.Count,j+1)]-nodes[j-1]);
        float zh=hairDepth??depth-.000012f;
        Vertex left=default,right=default;
        for(int k=0;k<=Rows;k++)
        {
            // Kita's shoulder-length hair follows the proximal section of the chain.
            if(kita){
                // Anchor both edges beneath the scalp. The lower controls follow the moving chain.
                float t=(float)k/Rows;
                Vector2 Edge(float side){
                    return Cubic(pose.Skull(-13.5f+14f*side,-6),
                                 pose.Skull(-14f+17f*side,15),
                                 nodes[2]+Pose.Rotate(new(-2+19*side,-6),pose.T),
                                 nodes[3]+Pose.Rotate(new(-3+22*side,-4),pose.T),t);
                }
                float vK=(57f+112f*t)/256;
                Vertex aK=new(new Vector3(Screen(Edge(-1)),zh),color,new Vector2(402f/512,vK));
                Vertex bK=new(new Vector3(Screen(Edge(1)),zh),color,new Vector2(463f/512,vK));
                if(k>0)Quad(Ribbon,4*(k-1),dir,left,right,aK,bK);
                left=aK;right=bK;
                continue;
            }
            float s=k*pose.Segment*Hair.Count/Rows;
            int i=s<2*pose.Segment?0:Math.Min(Hair.Count-1,(int)(s/pose.Segment)),j=i==0?2:i+1;
            float length=(j-i)*pose.Segment,u=(s-i*pose.Segment)/length,v=1-u;
            Vector2 a=nodes[i],b=nodes[j]-a,m=tangents[i]*length,n=tangents[j]*length;
            Vector2 center=a+u*u*(3-2*u)*b+u*v*(v*m-u*n);
            Vector2 tangent=Unit(6*u*v*b+v*(1-3*u)*m+u*(3*u-2)*n);
            float blend=Pose.Ease((s-10)/42);
            Vector2 normal=new Vector2(tangent.Y,-tangent.X)*(.875f*pose.HeadScale*(1-blend)+blend);
            float cx=38.4f+.6f*Pose.Ease(s/46);
            if(seika){normal*=.65f+.35f*Pose.Ease(s/52);cx=30.5f;}
            if(pose.Ponytail){ normal*=pose.NearTail?.39f:.33f; cx=30.5f; }
            // Trim the round crown under the head, retaining the full tip.
            float y=(pose.Ponytail?4f+165f*k/Rows:44f+125f*k/Rows)/256;
            Vertex l=new(new Vector3(Screen(center-normal*cx),zh),color,new Vector2(402f/512,y));
            Vertex r=new(new Vector3(Screen(center+normal*(61-cx)),zh),color,new Vector2(463f/512,y));
            if(k>0)Quad(Ribbon,4*(k-1),dir,left,right,l,r);
            left=l;right=r;
        }

        }
        float zn=depth-.000017f;
        var dark=Shade(color,Ink);
        var light=Shade(color,Skin);
        var shadow=Shade(color,Shadow);
        var back=pose.Skull(-7.1f,4.5f);
        var front=pose.Skull(3.2f,5.5f);
        float lx=-12+3.5f*Pose.Ease((pose.T-pose.H)/.64f);
        Vertex SkinPoint(Vector2 xy,Color shade)=>new(new Vector3(Screen(xy),zn),shade,White);
        Vertex top=default,mid=default,low=default,edge=default;
        for(int j=0;j<=Columns;j++)
        {
            float u=(float)j/Columns;
            var jaw=Vector2.Lerp(back,front,u);
            var bottom=Pose.Rotate(Cubic(new(lx,-64.4f),new(lx+3,-62),new(-1,-61.6f),new(2.8f,-62.6f),u),pose.T);
            if(kita||seika||(ryo&&pose.Ponytail))bottom+=Pose.Rotate(new(0,4f),pose.T);
            if(ryo)bottom+=Pose.Rotate(new(0,1.6f),pose.T);
            var margin=Pose.Rotate(new(0,.27f),pose.T);
            var a=SkinPoint(jaw,shadow);
            var b=SkinPoint(Vector2.Lerp(jaw,bottom,.57f+.18f*Abs(2*u-1)),light);
            var c=SkinPoint(bottom-margin,light);
            var d=SkinPoint(bottom+margin,dark);
            if(seika){
                var band=Shade(color,new Color(35,33,45));
                b=SkinPoint(bottom-Pose.Rotate(new(0,3.4f),pose.T),light);
                c=SkinPoint(bottom-Pose.Rotate(new(0,3.2f),pose.T),band);
                d=SkinPoint(bottom+margin,band);
            }
            if(j>0)
            {
                int idx=(j-1)*12;
                Quad(Collar,idx,dir,top,a,mid,b);
                Quad(Collar,idx+4,dir,mid,b,low,c);
                Quad(Collar,idx+8,dir,low,c,edge,d);
            }
            top=a;mid=b;low=c;edge=d;
        }
    }
}
