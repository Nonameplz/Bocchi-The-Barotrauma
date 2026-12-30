using Microsoft.Xna.Framework;

namespace KessokuBanndoMotion;

// The unflipped sprites face right. Two lip tips sit on the outline and
// the visible mouth narrows to a single point at the back of the opening.
internal static class ProfileMouth
{
    readonly record struct Shape(float Corner, float Upper, float Lower, float Recess);
    static Shape For(HeadProfile profile) => profile switch {
        HeadProfile.Hitori  => new(95.4f,102.5f,100.1f,2.55f),
        HeadProfile.Ryo     => new(106.7f,113.2f,110.7f,2.55f),
        HeadProfile.RyoLeft => new(102.7f,109.0f,106.4f,2.35f),
        HeadProfile.Kita    => new(97.3f,107.0f,104.3f,2.85f),
        HeadProfile.Nijika  => new(98.8f,106.1f,104.6f,2.45f),
        HeadProfile.Seika   => new(94.7f,101.8f,98.9f,2.35f),
        _ => throw new ArgumentOutOfRangeException(nameof(profile))
    };

    internal static void Render(HeadProfile profile,EyePose pose,Color[] pixels,Color skin,int lipY)
    {
        var shape=For(profile);
        bool wide=pose==EyePose.Gasp;
        float corner=shape.Corner+(wide?0:1.2f);
        float upper=shape.Upper-(wide?0:.9f);
        float lower=shape.Lower+(wide?0:.65f);
        float top=wide?-2.0f:-.7f, bottom=wide?3.3f:1.15f;
        float depth=shape.Recess*(wide ? .74f : .50f);
        // Never cut an interior hole if a different atlas has no face edge here.
        if(pixels[lipY*128+(int)shape.Upper+2].A>16)return;

        // Only the initial cache fill samples the subpixel contour. The alpha
        // mask can recede between the lips but never extend beyond the face.
        const int samples=4;
        for(int dy=-2;dy<=3;dy++)
        for(int x=(int)shape.Corner-2;x<=MathF.Ceiling(shape.Upper)+1;x++){
            ref var pixel=ref pixels[(lipY+dy)*128+x];
            if(pixel.A==0)continue;
            var sum=Vector3.Zero;
            int count=0;
            for(int sy=0;sy<samples;sy++){
                float y=dy+(sy+.5f)/samples-.5f;
                float t=Math.Clamp((y-top)/(bottom-top),0,1);
                float edge=MathHelper.Lerp(upper,lower,t)-depth*4*t*(1-t);
                for(int sx=0;sx<samples;sx++){
                    float px=x+(sx+.5f)/samples-.5f;
                    if(y>top&&y<bottom&&px>edge)continue;
                    // Clear the original smile while preserving the skin and
                    // outline outside the animated part of the lips.
                    Color color=MathF.Abs(y)<1.8f&&px<edge-.45f ? skin : pixel;
                    float a=Math.Clamp((px-corner)/(upper-corner),0,1);
                    float b=Math.Clamp((px-corner)/(lower-corner),0,1);
                    float roof=top*a*(1.55f-.55f*a);
                    float floor=bottom*b*(1.22f-.22f*b);
                    if(px>=corner&&y>=roof-.28f&&y<=floor+.28f){
                        float h=(y-roof)/Math.Max(.1f,floor-roof);
                        float rim=Math.Min(Math.Min(y-roof,floor-y),edge-px);
                        color=rim<.36f ? new Color(85,46,45) :
                            Color.Lerp(new Color(116,48,52),new Color(218,119,109),Math.Clamp((h-.30f)*2.5f,0,1));
                    }
                    sum+=color.ToVector3();
                    count++;
                }
            }
            if(count==0){pixel=Color.Transparent;continue;}
            var rgb=sum/count;
            pixel=new Color(rgb.X,rgb.Y,rgb.Z,Math.Min(pixel.A/255f,count/(float)(samples*samples)));
        }
    }
}
