using Microsoft.Xna.Framework;

namespace KessokuBanndoMotion;

internal enum EyePose { Open, Half, Narrow, Closed, Hurt, Weak, Gasp, Pant, Dazed,
    Pain, SeverePain, Bleeding, Burn, Poison, Fear, Drunk, Infection, Focus, Relief, Winded }

// One clock per crew member. Repeated draws at the same unpaused time are idempotent.
internal sealed class Blink
{
    readonly Random random;
    double last=double.NaN,start;
    bool resting;
    internal bool Waking { get; private set; }

    internal Blink():this(new Random()){}
    internal Blink(Random random)=>this.random=random;

    internal EyePose Sample(double now,bool dead,bool unconscious)
    {
        bool reset=double.IsNaN(last)||now<last;
        if(reset){resting=false;Waking=false;}
        last=now;
        if(dead||unconscious){
            resting=true;
            return EyePose.Closed;
        }
        if(resting){
            resting=false;
            Waking=true;
            start=now-.11; // Wake up on the opening half of the curve.
        }
        else if(reset||now>=start+.20){
            Waking=false;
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

    internal static void Render(HeadProfile profile,EyePose pose,Color[] pixels,SpeechMouth mouth=SpeechMouth.None)
    {
        RenderEyes(profile,pose,pixels);
        if(mouth!=SpeechMouth.None||pose is EyePose.Gasp or EyePose.Pant)
            ProfileMouth.Render(profile,mouth==SpeechMouth.Wide||pose==EyePose.Gasp,pixels,
                eyes[(int)profile].Skin,features[(int)profile].LipY);
    }

    static void RenderEyes(HeadProfile profile,EyePose pose,Color[] pixels)
    {
        if(pose==EyePose.Open)return;
        var eye=eyes[(int)profile];
        float amount=pose switch {
            EyePose.Half=>.50f, EyePose.Narrow=>.82f, EyePose.Weak=>.57f,
            EyePose.Gasp or EyePose.Pant=>.72f, EyePose.Dazed=>.38f,
            EyePose.Pain=>.52f, EyePose.SeverePain=>.87f, EyePose.Bleeding=>.62f,
            EyePose.Poison=>.71f, EyePose.Fear=>.04f, EyePose.Drunk=>.66f,
            EyePose.Infection=>.43f, EyePose.Focus=>.28f, EyePose.Winded=>.55f, _=>1
        };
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
            if(pose==EyePose.Hurt)lid=eye.Outer-2.6f+4.4f*t+1.1f*arc;
            if(pose==EyePose.Weak)lid+=1.6f-3*t;
            if(pose is EyePose.Focus or EyePose.Pain or EyePose.SeverePain)lid+=3*t-1;
            if(pose==EyePose.Burn)lid=eye.Outer-2+5*t;
            if(pose==EyePose.Relief)lid=closed-4.3f*arc;
            if(pose==EyePose.Drunk)lid+=2-3*t;
            float weight=.32f+.70f*arc+.62f*(1-t);
            if(profile==HeadProfile.Kita)bottom=Math.Min(bottom,62+i*2);
            for(int y=top;y<=bottom;y++){
                int index=y*128+x;
                Color original=pixels[index];
                if(original.A==0)continue;
                float dy=y-lid;
                // Retain the lower iris only while the eye is still open.
                bool iris=amount<1 && dy>0 && t>.28f && t<.93f &&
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
                if(iris&&pose==EyePose.Dazed){
                    float fade=Math.Clamp((570-original.R-original.G-original.B)/300f,0,1);
                    if(profile==HeadProfile.Ryo&&y<76)fade=0;
                    baseColor=Color.Lerp(original,new Color(166,157,173),.66f*fade);
                }
                float line=Math.Clamp(weight+.5f-MathF.Abs(dy),0,1);
                if(pose==EyePose.Hurt&&t<.6f)
                    line=Math.Max(line,Math.Clamp(1.3f-MathF.Abs(dy-4.8f+8*t),0,1));
                var result=Color.Lerp(baseColor,ink,line);
                result.A=original.A;
                pixels[index]=result;
            }
        }
        if(pose>=EyePose.Hurt)Details(profile,pose,pixels,eye.Skin);
    }

    // Original brow endpoints, midpoint height and mouth centre in the unflipped atlas.
    readonly record struct Landmarks(int Start,int End,int Outer,int Middle,int Inner,int LipX,int LipY);
    static readonly Landmarks[] features=[
        new(79,94,44,41,40,97,81),new(94,102,42,39,39,108,96),
        new(93,98,42,41,40,104,97),new(75,98,41,36,38,99,84),
        new(85,101,57,54,53,100,95),new(78,96,63,64,67,96,102)
    ];
    static void Details(HeadProfile profile,EyePose pose,Color[] pixels,Color skin)
    {
        var f=features[(int)profile];
        bool gasping=pose is EyePose.Gasp or EyePose.Pant;
        bool tense=pose is EyePose.Hurt or EyePose.Pain or EyePose.SeverePain or EyePose.Burn or EyePose.Focus||gasping;
        void Mix(int x,int y,Color color,float weight){
            ref Color p=ref pixels[y*128+x];
            if(p.A<245||weight<=0)return;
            var a=p.A;
            p=Color.Lerp(p,color,Math.Min(1,weight));
            p.A=a;
        }
        Color ink=profile is HeadProfile.Ryo or HeadProfile.RyoLeft?new(9,15,38):new(75,38,37);
        for(int x=f.Start;x<=f.End;x++){
            float t=(x-f.Start)/(float)(f.End-f.Start);
            float old=MathHelper.Lerp(f.Outer,f.Inner,t)+4*t*(1-t)*(f.Middle-(f.Outer+f.Inner)*.5f);
            float yNew=tense?f.Middle-1+6*t:f.Middle+3-5*t;
            if(pose==EyePose.Dazed)yNew=old-2;
            if(pose==EyePose.Fear)yNew=Math.Max(33.25f,old-3);
            if(pose==EyePose.Focus)yNew=f.Middle+1+5*t;
            if(pose==EyePose.Relief)yNew=old+1;
            if(pose==EyePose.Winded)yNew=old+2;
            // Soften the original brow, sampling along the vertical hair strands.
            int mid=(int)MathF.Round(old);
            var above=pixels[(mid-3)*128+x];
            var below=pixels[(mid+3)*128+x];
            for(int y=mid-2;y<=mid+2;y++){
                var p=pixels[y*128+x];
                var fill=Color.Lerp(above,below,(y-mid+3)/6f);
                if(p.R+15<fill.R&&above.A>245&&below.A>245)Mix(x,y,fill,.86f);
            }
            int line=(int)MathF.Floor(yNew);
            for(int y=line-1;y<=line+2;y++)
                Mix(x,y,ink,(1.14f-MathF.Abs(y-yNew))*(tense?.97f:.78f));
        }
        if(gasping||pose==EyePose.Focus)return;
        Color? tint=pose switch {
            EyePose.Bleeding=>new Color(255,251,242), EyePose.Burn=>new Color(239,96,70),
            EyePose.Poison=>new Color(105,164,136), EyePose.Fear=>new Color(99,121,181),
            EyePose.Drunk=>new Color(251,72,86), EyePose.Infection=>new Color(198,81,100),
            EyePose.Winded=>new Color(247,138,120), _=>null
        };
        if(tint is {} color){
            var eye=eyes[(int)profile];
            for(int dx=-7;dx<=7;dx++)
            for(int dy=-3;dy<=3;dy++){
                // Keep the whole gradient below the mole on the left atlas.
                int x=eye.X+8+dx,y=eye.Bottom+(profile==HeadProfile.RyoLeft?8:4)+dy;
                var p=pixels[y*128+x];
                if(p.R<206||p.G<164||p.B<135||p.R<p.B)continue;
                Mix(x,y,color,.48f*(1-dx*dx/64f-dy*dy/16f));
            }
        }
        if(profile is not (HeadProfile.Kita or HeadProfile.Nijika)&&pose<EyePose.Pain)return;
        for(int dx=-5;dx<=4;dx++)
        for(int dy=-3;dy<=3;dy++){
            int x=f.LipX+dx,y=f.LipY+dy;
            if(pixels[y*128+x].A<245||pixels[y*128+x+1].A<245)continue;
            if(Math.Abs(dy)<=1&&dx<3)Mix(x,y,skin,.92f);
            float curve=pose==EyePose.Relief?-.12f:pose==EyePose.SeverePain?.2f:.12f;
            if(Math.Abs(dx)<=3)Mix(x,y,ink,1-MathF.Abs(dy-curve*dx*dx));
        }
    }
}
