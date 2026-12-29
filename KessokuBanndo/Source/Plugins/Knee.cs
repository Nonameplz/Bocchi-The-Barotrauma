using Microsoft.Xna.Framework;
using Vertex=Microsoft.Xna.Framework.Graphics.VertexPositionColorTexture;
using static System.MathF;

namespace KessokuBanndoMotion;

// Work in shin space, keeping both ends of the bend tangent to their bones.
internal sealed class Knee
{
    internal const int Cut=76, Rows=32;
    internal readonly Vertex[] Mesh=new Vertex[Rows*4];
    internal Vector2 Upper;
    internal float Angle;
    internal bool Connected => Abs(Angle)<3.05f &&
        (Upper+Pose.Rotate(new(-2.1f,39.2f),Angle)-new Vector2(-.61f,-41.31f)).LengthSquared()<36;
    static Vector2 Curve(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float u){
        float v=1-u;
        return v*v*v*a+3*v*v*u*b+3*v*u*u*c+u*u*u*d;
    }
    internal void Build(Vector2 pos,float rotation,float scale,int dir,Color tint,float z,bool left){
        var pivot=(Upper+Pose.Rotate(new(-2.1f,39.2f),Angle)+new Vector2(-.61f,-41.31f))*.5f;
        float half=Angle*.5f;
        for(int edge=0;edge<2;edge++){
            int side=edge*2-1;
            var start=Upper+Pose.Rotate(new(-2+14*side,Cut-64.6f),Angle);
            var end=new Vector2(-2.5f+13*side,-13);
            bool inside=side*half>0;
            float fold=Pose.Ease((Abs(half)-.85f)/.46f);
            float radius=inside?12f+7*fold:12f;
            var mid=pivot+Pose.Rotate(new(side*radius,0),half);
            float reach=inside?10*(1-fold):10+Abs(half)*3;
            var along=Pose.Rotate(new(0,inside?reach-5*fold:reach),half);
            for(int i=0;i<=Rows;i++){
                Vector2 p;
                if(i<=12)p=Curve(start,start+Pose.Rotate(new(0,reach*(1-.5f*fold)),Angle),mid-along,mid,i/12f);
                else if(i<=24)p=Curve(mid,mid+along,end-new Vector2(0,reach*(1-.5f*fold)),end,(i-12)/12f);
                else {
                    float t=(i-24)/8f;
                    float ease=Pose.Ease(t*1.35f);
                    p=new(-2.5f+1.5f*ease+(13-3*ease)*side,-13+56*t);
                }
                var screen=pos+Pose.Rotate(new Vector2(p.X*dir,p.Y)*scale,rotation);
                // Carry the same three stripes all the way to the hem.
                var uv=new Vector2(((left?80:0)+24+28*edge)/512f,(75.5f+i*2f/Rows)/256f);
                var vertex=new Vertex(new Vector3(screen,z),tint,uv);
                int k=4*(Rows-1-i)+(dir>0?edge:1-edge);
                if(i<Rows)Mesh[k]=vertex;
                if(i>0)Mesh[k+6]=vertex;
            }
        }
    }
}