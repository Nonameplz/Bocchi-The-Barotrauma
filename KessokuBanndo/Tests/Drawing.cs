using System.Reflection;
using System.Runtime.CompilerServices;
using Barotrauma;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using KessokuBanndoMotion;
using Vertex=Microsoft.Xna.Framework.Graphics.VertexPositionColorTexture;

public class RecordingBatch:DispatchProxy
{
    public List<object?[]> Calls=new();
    protected override object? Invoke(MethodInfo? method,object?[]? args)
    {
        if(method?.Name!="Draw"||args?.Length is not (4 or 9))throw new Exception("Draw signature");
        if(args[1] is Vertex[] mesh)args[1]=mesh.ToArray();
        Calls.Add(args);return null;
    }
    static T Blank<T>(){
        var value=RuntimeHelpers.GetUninitializedObject(typeof(T));
        GC.SuppressFinalize(value);return (T)value;
    }
    static void Check(bool pass,string reason){if(!pass)throw new Exception(reason);}
    public static void Validate(Assembly assembly)
    {
        var batch=Create<ISpriteBatch,RecordingBatch>();
        var calls=((RecordingBatch)batch).Calls;
        int poses=Enum.GetValues<EyePose>().Length;
        var heads=Enumerable.Range(0,poses*Enum.GetValues<SpeechMouth>().Length).Select(_=>Blank<BandHead>()).ToArray();
        typeof(BandHead).GetField("frames",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(heads[0],heads[1..]);
        foreach(var mouth in Enum.GetValues<SpeechMouth>())
        foreach(var pose in Enum.GetValues<EyePose>()){
        var head=heads[0].WithEyes(pose,mouth);
        Check(head==heads[(int)pose+(int)mouth*poses],"cached eye selection");
        var texture=Blank<Texture2D>();
        typeof(Sprite).GetProperty("texture",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(head,texture);
        head.SourceRect=new(0,0,128,128);
        foreach(int trim in new[]{22,26,0})
        foreach(var fx in new[]{SpriteEffects.None,SpriteEffects.FlipHorizontally}){
            head.Trim=trim;
            head.Draw(batch,Vector2.Zero,Color.White,new(64,64),.6f,new Vector2(.25f),fx,.1f);
            var call=calls.Single();
            Check(ReferenceEquals(call[0],texture) && (Rectangle)call[2]! == new Rectangle(0,trim,128,128-trim) &&
                (Vector2)call[5]! == new Vector2(64,64-trim) && head.SourceRect.Height==128,"tuft crop, anchor and restore");
            calls.Clear();
        }
        }
        Console.WriteLine($"PASS {heads.Length} cached face stages x 3 cap crops x 2 directions");
        var sprite=Blank<MotionSprite>();
        typeof(Sprite).GetProperty("texture",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(sprite,Blank<Texture2D>());
        var src=Blank<Sprite>();
        var actor=new Actor{Pose=new(new(0,-80),0,.2f,1),Linked=true,ShowHair=true};
        var second=new Actor();
        Check(Paint.FileMatches(LimbType.Head,"femaleryoyamada_heads.png")&&!Paint.FileMatches(LimbType.Head,"female_heads.png"),"head path");
        Check(Paint.FileMatches(LimbType.Torso,"femaleryoyamada.png")&&!Paint.FileMatches(LimbType.Torso,"female.png"),"torso path");
        for(int i=0;i<80;i++){
            actor.Hair.Advance(i/60.0,1,false,5,0,actor.Pose);
            actor.Skirt.Advance(i/60.0,1,false,5,0,0,.4f,-.4f);
        }
        foreach(var kind in new[]{LimbType.Torso,LimbType.LeftThigh,LimbType.RightThigh}){
            src.SourceRect=kind==LimbType.Torso?new(160,0,112,192):new(kind==LimbType.LeftThigh?80:0,0,80,128);
            src.RelativeOrigin=new(.5f,.5f);src.Depth=.1f;
            sprite.Prepare(src,kind,actor);calls.Clear();
            foreach(var fx in new[]{SpriteEffects.None,SpriteEffects.FlipHorizontally})
                sprite.Draw(batch,Vector2.Zero,Color.White,sprite.Origin,0f,.5f,fx,null);
            int n=kind==LimbType.Torso?3:1;
            Check(calls.Count==n*2,"draw count");
            for(int i=0;i<n;i++){
                var a=calls[i];var b=calls[i+n];
                if(a[1] is Vertex[] mesh){
                    var mirror=(Vertex[])b[1]!;
                    Check(mesh.Length==(i==1?Surface.Rows*4:Surface.Columns*12),"mesh size");
                    Check((float)a[2]!<src.Depth&&(float)a[2]!>src.Depth-.00005f,"layer order");
                    for(int k=0;k<mesh.Length;k++){
                        var x=mesh[k];var y=mirror[k^1];
                        Check(Math.Abs(x.Position.X+y.Position.X)+Math.Abs(x.Position.Y-y.Position.Y)<.0001f &&
                            x.TextureCoordinate==y.TextureCoordinate&&x.Position.Z==(float)a[2]!,"mirrored mesh");
                    }
                }else{
                    Vector2 x=(Vector2)a[1]!,y=(Vector2)b[1]!;
                    Check(Math.Abs(x.X+y.X)+Math.Abs(x.Y-y.Y)+Math.Abs((float)a[4]!+(float)b[4]!)<.0001,"mirrored panel");
                }
            }
        }
        typeof(Sprite).GetProperty("texture",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(src,Blank<Texture2D>());
        actor.Seika=true;
        foreach(bool left in new[]{false,true}){
            src.SourceRect=new(left?80:0,0,80,128);
            sprite.Prepare(src,left?LimbType.LeftThigh:LimbType.RightThigh,actor);
            calls.Clear();
            sprite.Draw(batch,Vector2.Zero,Color.White,new(40,64),0,1f,SpriteEffects.None,null);
            Check(calls.Count==1&&((Rectangle)calls[0][2]!).Height==Knee.Cut,"thigh crop");
            src.SourceRect=new(left?80:0,128,80,128);
            sprite.Prepare(src,left?LimbType.LeftLeg:LimbType.RightLeg,actor);
            for(int deg=-174;deg<=174;deg++){
                var knee=actor.Knee;
                knee.Angle=deg*MathF.PI/180;
                knee.Upper=new Vector2(-.61f,-41.31f)-Pose.Rotate(new(-2.1f,39.2f),knee.Angle);
                Check(knee.Connected,"knee anchor");
                calls.Clear();
                foreach(var fx in new[]{SpriteEffects.None,SpriteEffects.FlipHorizontally})
                    sprite.Draw(batch,Vector2.Zero,Color.White,new(40,64),0,1f,fx,null);
                Check(calls.Count==2,"single connected shin");
                var a=(Vertex[])calls[0][1]!;var b=(Vertex[])calls[1][1]!;
                // Restore top-to-bottom order for seam assertions.
                foreach(var mesh in new[]{a,b})
                    for(int i=0;i<Knee.Rows/2;i++)for(int j=0;j<4;j++){
                        int lo=4*i+j,hi=4*(Knee.Rows-1-i)+j;
                        (mesh[lo],mesh[hi])=(mesh[hi],mesh[lo]);
                    }
                for(int k=0;k<a.Length;k++){
                    var p=a[k].Position;
                    Check(float.IsFinite(p.X+p.Y)&&p.X==-b[k^1].Position.X&&p.Y==b[k^1].Position.Y,"mirror knee");
                    Check(a[k].TextureCoordinate.X==((left?104:24)+28*(k%2))/512f,"same stripe source");
                    if(k>=4&&k%4<2){Check(a[k].Equals(a[k-2]),"knee seam");}
                }
                knee.Upper.X+=10;
                Check(!knee.Connected,"detached knee fallback");
            }
        }
        actor.Seika=false;
        Console.WriteLine("PASS 698 mirrored Seika knee poses, stripe alignment, seams, separation");
        foreach(int style in new[]{0,1,2})
        foreach(bool right in new[]{true,false}){
            bool ryo=style==1;
            actor.Kita=style==2;
            actor.ShortBob=ryo;
            Vector2 elbow=right?new(1.22094f,28.2025f):new(-1.4479f,28.2441f);
            Vector2 lower=right?new(1.78775f,-20.79795f):new(-1.2f,-23.5f);
            src.SourceRect=new(right?272:336,0,64,96);
            sprite.Prepare(src,right?LimbType.RightArm:LimbType.LeftArm,actor);
            calls.Clear();
            sprite.Draw(batch,Vector2.Zero,Color.White,new(32,48),0,1f,SpriteEffects.None,null);
            Check(calls.Count==1&&((Rectangle)calls[0][2]!).Height==Sleeve.TopEnd,"upper sleeve");
            src.SourceRect=new(right?272:336,96,64,64);
            sprite.Prepare(src,right?LimbType.RightForearm:LimbType.LeftForearm,actor);
            Vertex[]? previous=null;
            for(int deg=-143;deg<=143;deg++){
                var s=actor.Sleeve;
                s.Angle=deg*MathF.PI/180;
                s.Upper=lower-Pose.Rotate(elbow,s.Angle);
                calls.Clear();
                foreach(var fx in new[]{SpriteEffects.None,SpriteEffects.FlipHorizontally})
                    sprite.Draw(batch,Vector2.Zero,Color.White,new(32,32),0,1f,fx,null);
                Check(calls.Count==4&&((Rectangle)calls[1][2]!).Y==Sleeve.BottomStart,"forearm crop");
                var a=(Vertex[])calls[0][1]!;var b=(Vertex[])calls[2][1]!;
                Check(a[0].TextureCoordinate.X==((right?286f:350f)+(actor.Kita?3:ryo?2:0))/512f,"sleeve texture side");
                Vector2 At(int index)=>new(a[index].Position.X,a[index].Position.Y);
                for(int edge=0;edge<2;edge++){
                    int side=2*edge-1;
                    float x=actor.Kita?-3+12*side:(ryo?-2.5f:-4.5f)+13.5f*side;
                    float y=actor.Kita?-2+13.5f*side:(ryo?-1.5f:-1.25f)+(ryo?14:14.75f)*side;
                    var start=s.Upper+Pose.Rotate(new(x,8.5f),s.Angle);
                    var end=new Vector2(y,-5.5f);
                    Check(Vector2.Distance(At(edge),start)<.001f&&Vector2.Distance(At(a.Length-2+edge),end)<.001f,"sleeve cut lines");
                    if(Math.Abs(deg)==90 && side*deg<0){
                        var tip=At(Sleeve.Rows*2+edge);
                        var outward=Pose.Rotate(new(side,0),s.Angle*.5f);
                        float extension=Vector2.Dot(tip-lower,outward)-side*(x-elbow.X+y-lower.X)*.5f;
                        Check(extension is >1.5f and <3f,"rounded elbow point");
                    }
                }
                for(int k=0;k<a.Length;k++){
                    var p=a[k].Position;
                    if(previous!=null)Check(Vector3.Distance(previous[k].Position,p)<1.1f,"smooth angle transition");
                    Check(float.IsFinite(p.X+p.Y)&&p.X==-b[k^1].Position.X&&p.Y==b[k^1].Position.Y,"elbow mirror");
                    if(k>=4&&k%4<2){Check(a[k].Equals(a[k-2]),"elbow seam");}
                }
                previous=a;
            }
        }
        actor.Kita=actor.ShortBob=false;
        Console.WriteLine("PASS 574 poses x 3 sleeve styles, mirrored geometry, seams, elbow profile and continuity");
        var cloth=Blank<Sprite>();
        typeof(Sprite).GetProperty("texture",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(cloth,Blank<Texture2D>());
        actor.Cloth=cloth.Texture;
        src.SourceRect=new(160,192,112,64);src.Depth=.121f;
        sprite.Prepare(src,LimbType.Waist,actor);calls.Clear();
        sprite.Draw(batch,Vector2.Zero,Color.White,src.Origin,0,.5f,SpriteEffects.None,null);
        Check(calls.Count==0,"hidden skirt");
        actor.ShowSkirt=true;
        actor.SetSkirtDepths(.06f,.12f,.13f);
        foreach(var fx in new[]{SpriteEffects.None,SpriteEffects.FlipHorizontally})
            sprite.Draw(batch,Vector2.Zero,Color.White,src.Origin,0,.5f,fx,null);
        Check(calls.Count==4&&(float)calls[0][2]!>.13f&&(float)calls[1][2]!<.12f,"lining and front");
        for(int i=0;i<2;i++){
            var a=(Vertex[])calls[i][1]!;var b=(Vertex[])calls[i+2][1]!;
            Check(a[0].Position.Y==-10&&a[0].Position.X==-20,"waist anchor");
            for(int k=0;k<a.Length;k++)
                Check(a[k].Position.X==-b[k^1].Position.X&&a[k].Position.Y==b[k^1].Position.Y,"skirt mirror");
        }
        // Ragdoll orders all 15 limbs by XML depth, then assigns tightly spaced slots.
        var rig=System.Xml.Linq.XDocument.Load("KessokuBanndo_Texture/Ragdolls/HumanDefaultRagdoll.xml");
        var order=rig.Descendants("limb").OrderBy(l=>(float)l.Element("sprite")!.Attribute("Depth")!)
            .Select(l=>l.Attribute("Type")!.Value).ToList();
        foreach(float offset in new[]{.1f,.421f,.89f})
        foreach(float step in new[]{.00005f,.00002f})
        foreach(var fx in new[]{SpriteEffects.None,SpriteEffects.FlipHorizontally}){
            float Z(string part)=>offset+order.IndexOf(part)*step;
            actor.SetSkirtDepths(Z("Torso"),Z("RightThigh"),Z("LeftThigh"));
            calls.Clear();
            sprite.Draw(batch,Vector2.Zero,Color.White,src.Origin,0,.5f,fx,Z("Waist"));
            float back=(float)calls[0][2]!,front=(float)calls[1][2]!;
            foreach(string part in new[]{"RightArm","RightForearm","RightHand","Torso"})
                Check(Z(part)<front,part+" must cover skirt");
            Check(front<Z("RightThigh")&&front>Z("RightThigh")-.000001f,"front and clothing");
            Check(back>Z("LeftThigh")&&back<Z("LeftLeg")&&back<Z("LeftArm"),"lining depth");
            foreach(var call in calls)Check(((Vertex[])call[1]!).All(v=>v.Position.Z==(float)call[2]!),"mesh depth");
        }
        Console.WriteLine("PASS 12 runtime layer cases: near arm, hand, jacket, skirt, thighs, lining");
        src.SourceRect=new(160,0,112,192);
        sprite.Prepare(src,LimbType.Torso,actor);
        foreach(var condition in new[]{(false,false,1),(true,true,2),(true,false,3)}){
            actor.Linked=condition.Item1;actor.ShowHair=Paint.HairAllowed(actor.Linked,condition.Item2);
            calls.Clear();
            sprite.Draw(batch,Vector2.Zero,Color.White,src.Origin,0,.5f,SpriteEffects.None,null);
            Check(calls.Count==condition.Item3,"hidden / hat / visible");
        }
        actor.Nijika=true;
        foreach(float step in new[]{.00005f,.00002f})
        foreach(int dir in new[]{1,-1,1}){
            float Z(string name)=>.421f+order.IndexOf(name)*step;
            actor.Pose=actor.Pose with { Ponytail=true,NearTail=dir<0 };
            actor.Hair.Advance(3,dir,false,0,0,actor.Pose);
            actor.SetTailDepth(Z("Torso"),Z("RightArm"),Z("Head"),Z("LeftLeg"));
            calls.Clear();
            sprite.Draw(batch,Vector2.Zero,Color.White,src.Origin,0,.5f,dir<0?SpriteEffects.FlipHorizontally:SpriteEffects.None,Z("Torso"));
            var tail=(Vertex[])calls[1][1]!;
            float depth=(float)calls[1][2]!;
            Check(tail.All(v=>v.Position.Z==depth),"tail depth");
            Check(dir<0?depth>Z("RightArm")&&depth<Z("Head"):depth>Z("LeftLeg")&&depth<Z("LeftFoot"),"side ponytail layers");
            Check(Vector2.Distance(actor.Hair.Nodes[0],actor.Pose.Root)<.001f,"tail reset on turn");
        }
        actor.Nijika=false;
        actor.Fail(5,new Exception("test"));
        Check(!actor.Available(5)&&second.Available(5)&&actor.Available(7),"failure isolation");
        actor.ShortBob=true;actor.Linked=actor.ShowHair=true;
        calls.Clear();
        sprite.Draw(batch,Vector2.Zero,Color.White,src.Origin,0,.5f,SpriteEffects.None,null);
        Check(calls.Count==2,"bob has no ribbon");
        Check(Paint.NijikaFile(LimbType.Head,"femalenijika_heads.png")&&Paint.NijikaFile(LimbType.Torso,"femalenijika.png")&&!Paint.NijikaFile(LimbType.Head,"femalekita_heads.png"),"Nijika atlas");
        Check(Paint.SeikaFile(LimbType.Head,"femaleseika_heads.png")&&Paint.SeikaFile(LimbType.Torso,"femaleseika.png")&&!Paint.SeikaFile(LimbType.Head,"femalekita_heads.png"),"Seika atlas");
        Check(Paint.KitaFile(LimbType.Head,"femalekita_heads.png")&&Paint.KitaFile(LimbType.Torso,"femalekita.png")&&!Paint.KitaFile(LimbType.Head,"femalehitori_heads.png"),"Kita atlas");
        Check(Paint.HitoriFile(LimbType.Head,"femalehitori_heads.png")&&!Paint.FileMatches(LimbType.Head,"femalehitori_heads.png"),"separate heads");
        var limb=Blank<Limb>();
        typeof(Limb).GetProperty("Sprite")!.GetSetMethod(true)!.Invoke(limb,new object[]{sprite});
        const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
        typeof(Paint).GetField("busy",flags)!.SetValue(null,true);
        typeof(Paint).GetMethod("Finalizer",flags)!.Invoke(null,new object[]{limb,src});
        Check(ReferenceEquals(limb.Sprite,src)&&!(bool)typeof(Paint).GetField("busy",flags)!.GetValue(null)!,"restore");
        Console.WriteLine("PASS sprite restoration, mesh mirroring, draw order, visibility branches, recovery by actor");
    }
}

