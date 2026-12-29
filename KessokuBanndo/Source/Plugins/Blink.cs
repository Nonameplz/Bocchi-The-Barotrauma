using Microsoft.Xna.Framework;

namespace KessokuBanndoMotion;

internal enum EyePose { Open, Half, Narrow, Closed }

// One clock per crew member. Repeated draws at the same unpaused time are idempotent.
internal sealed class Blink
{
    readonly Random random;
    double last=double.NaN,start;
    bool resting;

    internal Blink():this(new Random()){}
    internal Blink(Random random)=>this.random=random;

    internal EyePose Sample(double now,bool dead,bool unconscious)
    {
        bool reset=double.IsNaN(last)||now<last;
        last=now;
        if(dead||unconscious){
            resting=true;
            return EyePose.Closed;
        }
        if(resting){
            resting=false;
            start=now-.11; // Wake up on the opening half of the curve.
        }
        else if(reset||now>=start+.20){
            start=now+2.4+random.NextDouble()*3.1;
        }
        return (now-start) switch {
            <0=>EyePose.Open,
            <.030=>EyePose.Half,
            <.055=>EyePose.Narrow,
            <.105=>EyePose.Closed,
            <.145=>EyePose.Narrow,
            _=>EyePose.Half
        };
    }
}

// Coordinates are in the original 128px, unflipped head. The upper mask follows
// the fringe. Move the lash over the iris without stretching the pupil or hair.
internal static class Eyelids
{
    sealed record Eye(int X,int[] Top,int Bottom,float Outer,float Inner,float Bow,Color Skin);
    static readonly Eye[] eyes={
        new(80,[60,57,55,54,53,53,52,52,52,52,52,52,52,52],67,61.7f,62.7f,2.6f,new(247,230,216)),
        new(87,[66,65,65,64,64,63,63,63,64,64,64,64,64,64,64,63,64,65],80,74.8f,76,2.5f,new(247,219,194)),
        new(83,[68,68,67,66,66,65,65,65,65,65,65,65,65,65,65,65,65,65,67],80,74,75,2.8f,new(247,219,194)),
        new(76,[54,54,53,52,52,52,51,51,53,51,50,50,50,50,50,50,50,51,51,52],69,60,63.5f,3.1f,new(252,221,202)),
        new(85,[73,72,71,70,69,68,67,67,66,66,65,65,65,65,66],81,75.5f,77.5f,2.2f,new(251,224,201)),
        new(78,[75,74,74,74,74,74,74,74,74,74,74,74,74,74,75,75,75],87,81,82.2f,2.2f,new(248,217,194))
    };

    internal static void Render(HeadProfile profile,EyePose pose,Color[] pixels)
    {
        if(pose==EyePose.Open)return;
        var eye=eyes[(int)profile];
        float amount=pose switch { EyePose.Half=>.50f, EyePose.Narrow=>.82f, _=>1 };
        for(int i=0;i<eye.Top.Length;i++){
            int x=eye.X+i,top=eye.Top[i],bottom=eye.Bottom;
            float t=(i+.5f)/eye.Top.Length;
            float arc=4*t*(1-t);
            float closed=MathHelper.Lerp(eye.Outer,eye.Inner,t)+eye.Bow*arc;
            // Keep notches in the fringe mask out of the smooth eyelash curve.
            float open=profile switch {
                HeadProfile.Kita=>52.5f+4*(1-t)*(1-t)-1.25f*arc,
                HeadProfile.RyoLeft=>68-2*arc,
                _=>top+1.2f
            };
            float lid=MathHelper.Lerp(open,closed,amount);
            float weight=.32f+.70f*arc+.62f*(1-t);
            if(profile==HeadProfile.Kita)bottom=Math.Min(bottom,62+i*2);
            for(int y=top;y<=bottom;y++){
                int index=y*128+x;
                Color original=pixels[index];
                if(original.A==0)continue;
                float dy=y-lid;
                // Retain the lower iris only while the eye is still open.
                bool iris=pose!=EyePose.Closed && dy>0 && t>.28f && t<.93f &&
                    (pose!=EyePose.Narrow || dy<=3.8f-15*(t-.64f)*(t-.64f));
                Color fill=eye.Skin,ink=new(38,26,31);
                if(profile==HeadProfile.RyoLeft && (x+y<=152 || x-y>=33)){
                    fill=new(24,52,100);
                    ink=new(8,16,33);
                }
                if(profile==HeadProfile.Ryo && y<=76){
                    // Keep existing strand edges on either side of the pupil.
                    bool strand=(x<=95||x>=103)&&y>=69;
                    fill=strand?original:Color.Lerp(new Color(27,58,116),new Color(14,33,71),
                        Math.Clamp((y-71)*.18f,0,1));
                    if(y==76&&!strand)fill=Color.Lerp(fill,eye.Skin,.45f);
                    ink=new(15,24,48);
                }
                float shadow=Math.Clamp(1-MathF.Abs(dy+2)*.45f,0,1)*.12f;
                Color baseColor=iris?original:Color.Lerp(fill,ink,shadow);
                float line=Math.Clamp(weight+.5f-MathF.Abs(dy),0,1);
                var result=Color.Lerp(baseColor,ink,line);
                result.A=original.A;
                pixels[index]=result;
            }
        }
    }
}
