using Microsoft.Xna.Framework;
using Vertex=Microsoft.Xna.Framework.Graphics.VertexPositionColorTexture;
using static System.MathF;

namespace KessokuBanndoMotion;

// Work in forearm space. Keep the cuff and the two cut lines fixed, even
// when the two bodies drift a little during interpolation.
internal sealed class Sleeve
{
    internal const int Rows=16, TopEnd=57, BottomStart=122;
    internal readonly Vertex[] Mesh=new Vertex[Rows*4];
    internal Vector2 Upper;
    internal float Angle;

    static Vector2 Curve(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float t)
    {
        float v=1-t;
        return v*v*v*a+3*v*v*t*b+3*v*t*t*c+t*t*t*d;
    }

    internal void Build(Vector2 pos,float rotation,float scale,int dir,Color tint,float z,bool left,bool ryo,bool kita=false)
    {
        Vector2 Screen(Vector2 v)=>pos+Pose.Rotate(new Vector2(v.X*dir,v.Y)*scale,rotation);
        // HumanDefaultRagdoll has different anchors on the two arms.
        Vector2 upperAnchor=left?new(-1.4479f,28.2441f):new(1.22094f,28.2025f);
        Vector2 lowerAnchor=left?new(-1.2f,-23.5f):new(1.78775f,-20.79795f);
        var joint=(Upper+Pose.Rotate(upperAnchor,Angle)+lowerAnchor)*.5f;
        var upperAxis=Pose.Rotate(Vector2.UnitY,Angle);
        var tangent=Pose.Rotate(Vector2.UnitY,Angle*.5f);
        var normal=new Vector2(tangent.Y,-tangent.X);
        float bend=Abs(Angle);
        // Leave an almost straight sleeve alone. Above 83 degrees let
        // the inner fabric bunch up and soften the point of the elbow.
        float fold=Pose.Ease((bend-1.45f)/.88f);
        float blend=Pose.Ease((bend-.14f)/.70f);
        float flex=Pose.Ease((bend-.12f)/1.75f);
        for(int edge=0;edge<2;edge++){
            float s=edge*2-1;
            float ax=kita?-3f+12f*s:(ryo?-2.5f:-4.5f)+13.5f*s;
            float bx=kita?-2f+13.5f*s:(ryo?-1.5f:-1.25f)+(ryo?14f:14.75f)*s;
            var a=Upper+Pose.Rotate(new(ax,TopEnd-48.5f),Angle);
            var b=new Vector2(bx,BottomStart-127.5f);
            float reach=Min(15,Vector2.Distance(a,b)*.44f);

            // Two short arcs meet at the elbow. Keep a small rounded tip on
            // the outside and compress the inside as the sleeves fold over.
            bool outside=s*Angle<0;
            float radius=(ax-upperAnchor.X+bx-lowerAnchor.X)*.5f;
            float extra=outside?2.35f*flex-2.6f*fold:Min(4f,Abs(radius)*.4f)*flex+5.2f*fold;
            var mid=joint+normal*(radius+s*extra);
            float handle=outside?5.5f+2.8f*fold:2f*(1-fold);
            float limit=outside ? .39f : .29f*(1-fold);
            var c=a+upperAxis*(Vector2.Distance(a,mid)*limit);
            var d=b-Vector2.UnitY*(Vector2.Distance(b,mid)*limit);
            var along=tangent*handle;
            for(int i=0;i<=Rows;i++){
                float u=(float)i/Rows;
                var p=u<=.5f?Curve(a,c,mid-along,mid,u*2):Curve(mid,mid+along,d,b,u*2-1);
                if(blend<1){
                    var relaxed=Curve(a,a+upperAxis*reach,b-Vector2.UnitY*reach,b,u);
                    p=Vector2.Lerp(relaxed,p,blend);
                }
                var vertex=new Vertex(new Vector3(Screen(p),z),tint,new Vector2(((kita?289:ryo?288:286)+(left?64:0)+(kita?24:27)*edge)/512f,(57+(kita?1:7)*u)/256f));
                int k=i*4+(dir>0?edge:1-edge);
                if(i<Rows)Mesh[k]=vertex;
                if(i>0)Mesh[k-2]=vertex;
            }
        }
    }
}
