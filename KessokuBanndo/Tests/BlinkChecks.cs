using KessokuBanndoMotion;
using Microsoft.Xna.Framework;
using Barotrauma.Plugins;

internal static class BlinkChecks
{
    static void Check(bool ok,string name)
    {
        if(!ok)throw new Exception("Blink: "+name);
    }

    internal static void Run()
    {
        var blink=new Blink(new Random(42));
        double start=2.4+new Random(42).NextDouble()*3.1;
        EyePose At(double time)=>blink.Sample(time,false,false);
        Check(At(0)==EyePose.Open && At(start-.01)==EyePose.Open,"initial delay");
        foreach(var (dt,expected) in new[]{
            (.01,EyePose.Half),(.04,EyePose.Narrow),(.075,EyePose.Closed),
            (.12,EyePose.Narrow),(.16,EyePose.Half),(.21,EyePose.Open)
        }){
            Check(At(start+dt)==expected&&At(start+dt)==expected,"phase and paused redraw");
        }
        Check(blink.Sample(6,false,true)==EyePose.Closed&&blink.Sample(30,false,true)==EyePose.Closed,"unconscious");
        Check(blink.Sample(30,true,false)==EyePose.Closed&&blink.Sample(120,true,false)==EyePose.Closed,"dead");
        Check(At(120)==EyePose.Narrow&&At(120.055)==EyePose.Half&&At(120.1)==EyePose.Open,"revive");
        Check(At(0)==EyePose.Open&&At(10000)==EyePose.Open,"time reset and catch-up");
        var other=new Blink(new Random(1));
        Check(other.Sample(0,false,false)==EyePose.Open&&blink.Sample(0,false,true)==EyePose.Closed
            &&other.Sample(0,false,false)==EyePose.Open,"independent actors");

        var source=Enumerable.Repeat(new Color(255,255,255,252),128*128).ToArray();
        foreach(var profile in Enum.GetValues<HeadProfile>()){
            Color[] previous=Array.Empty<Color>();
            foreach(var pose in Enum.GetValues<EyePose>()){
                var frame=(Color[])source.Clone();
                Eyelids.Render(profile,pose,frame);
                Check((pose==EyePose.Open)==frame.SequenceEqual(source),"open identity");
                // The solid test texture has no face boundary. Gasp and Pant
                // must share the eye pose without carving a hole in this case.
                Check(frame.SequenceEqual(previous)==(pose==EyePose.Pant),"solid atlas fallback");
                for(int i=0;i<frame.Length;i++){
                    if(source[i]==frame[i])continue;
                    int x=i%128,y=i/128;
                    Check(frame[i].A==source[i].A,"alpha");
                    Check(pose<=EyePose.Closed ? x is >=76 and <=104 && y is >=50 and <=87 :
                        x is >=75 and <=112 && y is >=33 and <=105,$"face bounds {profile}/{pose} at {x},{y}");
                    if(profile==HeadProfile.RyoLeft)Check(!(x is >=88 and <=91 && y is >=81 and <=84),"mole");
                }
                previous=frame;
            }
            var empty=new Color[128*128];
            Eyelids.Render(profile,EyePose.Closed,empty);
            Check(empty.All(c=>c==Color.Transparent),"transparent area");
        }
        Console.WriteLine($"PASS blink timing, paused redraw, actor isolation, unconsciousness, death, recovery, 6 profiles x {Enum.GetValues<EyePose>().Length} poses");
        States();
#if KB_COMPAT
        Frames("FaceTests");
#endif
    }

    static void States()
    {
        var settings=new List<ISetting>();
        FaceSettings.Register(settings.Add);
        Check(settings.Count==12&&settings.Count==Enum.GetValues<Effect>().Length&&settings.All(s=>s.SyncMode==SettingSyncMode.NoSync),"local settings");
        var actor=new Expression();
        var character=(Barotrauma.Character)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Barotrauma.Character));
        GC.SuppressFinalize(character);
        actor.Attach(character);actor.Attach(character);
        Check(character.OnAttacked?.GetInvocationList().Length==1,"single damage subscription");
        character.OnAttacked!.Invoke(character,new Barotrauma.AttackResult(5f));
        Check(actor.Sample(Barotrauma.Timing.TotalTimeUnpaused,false,false,1,100,false,false,false)==EyePose.Hurt,"game damage event");
        actor.Detach(character);
        Check(character.OnAttacked==null,"subscription cleanup");
        actor=new Expression();
        EyePose At(double t,float hp=1,float oxygen=100,bool stun=false,bool asleep=false)=>
            actor.Sample(t,false,asleep,hp,oxygen,stun,inWater:false,wearingDivingSuit:true);
        Check(At(0)==EyePose.Open&&At(.1,.34f)==EyePose.Weak&&At(.2,.44f)==EyePose.Weak&&At(.3,.45f)==EyePose.Open,"weak thresholds");
        Check(At(.4,.3f,39)==EyePose.Weak&&At(.89,.3f,39)==EyePose.Weak&&At(.91,.3f,39)==EyePose.Gasp,"low oxygen delay");
        Check(At(1.5,.3f,54,true)==EyePose.Pant&&At(2,.3f,54,true)==EyePose.Dazed,"pant and stun");
        actor.Hit(2,0);
        Check(At(2,.3f,54,true)==EyePose.Dazed,"no damage");
        actor.Hit(2,1);
        Check(At(2,.3f,54,true)==EyePose.Hurt&&At(2,.3f,54,true)==EyePose.Hurt,"hit priority and pause");
        Check(At(2.24)==EyePose.Narrow&&At(2.31)==EyePose.Half&&At(2.36)==EyePose.Open,"hit recovery");
        actor.Hit(2.4,1);
        Check(At(2.41,asleep:true)==EyePose.Closed&&At(2.43)==EyePose.Narrow&&At(2.6)==EyePose.Open,"rest overrides hit");
        Check(At(0)==EyePose.Open&&At(.1,1,20)==EyePose.Open&&At(.61,1,20)==EyePose.Gasp&&At(.62,1,55)==EyePose.Open,"reset and oxygen recovery");
        Breathing();
        foreach(var option in FaceSettings.All){
            option.Stage(false);Check(option.Value&&!option.PendingValue,"pending");
            option.Revert();Check(option.PendingValue,"cancel");
            option.Stage(false);option.Apply();Check(!option.Value,"apply");
            var xml=new System.Xml.Linq.XElement("Setting");
            option.Save(xml);option.ResetToDefault();option.Load(xml);
            Check(!option.Value,"restore face preference");
        }
        actor.Hit(1,5);
        Check(At(1,.1f,10,true)==EyePose.Open&&At(2,.1f,10,true)==EyePose.Open&&
            actor.Sample(3,true,false,0,0,true,false,true)==EyePose.Open,"disabled");
        foreach(var option in FaceSettings.All)option.ResetToDefault();
        Situations();
        Console.WriteLine($"PASS {settings.Count} settings, expression priority, hysteresis, pause, hit, recovery and reset");
    }

    static void Situations()
    {
        void Disable(Effect effect){
            var option=FaceSettings.All[(int)effect];
            option.Stage(false);option.Apply();
        }
        foreach(var (type,id,effect,pose) in new[]{
            ("damage","bitewounds",Effect.Pain,EyePose.Pain),
            ("bleeding","bleedingnonstop",Effect.Bleed,EyePose.Bleeding),
            ("debuff","drunk",Effect.Drunk,EyePose.Drunk),
        }){
            Symptoms s=default;
            s.Add(type,id,30);
            Check(s.Pose()==pose,id);
            Disable(effect);
            Check(s.Pose()==EyePose.Open,"disabled "+id);
            FaceSettings.All[(int)effect].ResetToDefault();
        }
        Symptoms removed=default;
        removed.Add("burn","burn",60);
        removed.Add("poison","morbusinepoisoning",60);
        removed.Add("psychosis","psychosis",60);
        removed.Add("debuff","hallucinating",60);
        removed.Add("infection","infection",60);
        removed.Add("alieninfection","huskinfection",60);
        Check(removed.Pose()==EyePose.Open,"removed conditions have no dedicated pose");
        Symptoms injuries=default;
        injuries.Add("alieninfection","husksymbiosis",100);
        injuries.Add("damage","blunttrauma",9);
        Check(injuries.Pose()==EyePose.Open,"no beneficial infection or mild injury");
        injuries.Add("damage","bitewounds",1);
        Check(injuries.Pose()==EyePose.Pain,"pain at 10");
        injuries.Add("damage","bitewounds",25);
        Check(injuries.Pose()==EyePose.Pain,"same pain at 35");
        injuries.Add("bleeding","bleeding",90);
        Check(injuries.Pose()==EyePose.Bleeding,"bleeding priority");
        foreach(var signal in new[]{Effect.Text,Effect.Npc,Effect.Voice}){
            var speech=new Speech();
            speech.Signal(signal,2,10);
            if(signal==Effect.Voice)speech.Signal(signal,2.08);
            Check(speech.Sample(2.1)==SpeechMouth.Wide&&speech.Sample(2.1)==SpeechMouth.Wide,"mouth pause");
            Check(speech.Sample(signal==Effect.Voice?2.32:3.71)==SpeechMouth.None,"speech expiry");
            Disable(signal);
            speech.Signal(signal,4,10);
            Check(speech.Sample(4)==SpeechMouth.None,"disabled "+signal);
            FaceSettings.All[(int)signal].ResetToDefault();
        }
        var face=new Expression();
        EyePose At(double t,bool rest=false,Symptoms s=default,
            float oxygen=100,bool speak=true)=>face.Sample(t,false,rest,1,oxygen,false,false,true,new(s,speak));
        face.Talk.Signal(Effect.Npc,0,50);
        Check(At(0)==EyePose.Open&&face.Mouth==SpeechMouth.Small,"speaking at rest");
        Check(At(.1,s:injuries)==EyePose.Bleeding&&face.Mouth==SpeechMouth.Wide,"speech over illness");
        Check(At(.21)==EyePose.Open,"neutral pose returns when symptoms clear");
        face.Hit(1.22,5);
        Check(At(1.23)==EyePose.Hurt&&face.Mouth==SpeechMouth.None,"hit suppresses speech");
        At(1.6,oxygen:25);
        Check(At(2.11,oxygen:25)==EyePose.Gasp&&face.Mouth==SpeechMouth.None,"breathing suppresses speech");
        Check(At(2.12,rest:true)==EyePose.Closed&&At(2.13)==EyePose.Narrow&&At(2.25)==EyePose.Open
            &&face.Mouth==SpeechMouth.None,"KO clears speech");
        face.Talk.Signal(Effect.Text,2.30,10);
        At(2.31,speak:false);
        Check(face.Mouth==SpeechMouth.None,"unable to speak");
        Console.WriteLine("PASS symptoms, single pain tier, text, NPC, voice and speech priority");
    }

    static void Breathing()
    {
        foreach(bool wet in new[]{false,true})
        foreach(bool suit in new[]{false,true}){
            var face=new Expression();
            // Low vitality provides a deterministic fallback when breathing is blocked.
            EyePose At(double time)=>face.Sample(time,false,false,.25f,20,false,wet,suit);
            bool allowed=!wet&&suit;
            Check(At(0)==EyePose.Weak&&At(.49)==EyePose.Weak,"oxygen delay");
            Check(At(.5)==(allowed?EyePose.Gasp:EyePose.Weak),"dry suit inhale");
            Check(At(1.1)==(allowed?EyePose.Pant:EyePose.Weak),"dry suit exhale");
        }
        foreach(bool enterWater in new[]{true,false}){
            var face=new Expression();
            EyePose At(double time,bool blocked=false,float oxygen=20)=>
                face.Sample(time,false,false,.25f,oxygen,false,blocked&&enterWater,!blocked||enterWater);
            Check(At(0)==EyePose.Weak&&At(.4,true)==EyePose.Weak&&At(.5)==EyePose.Weak&&At(.99)==EyePose.Weak,
                "interruption clears partial delay");
            Check(At(1)==EyePose.Gasp&&At(1.6)==EyePose.Pant&&At(1.61,true)==EyePose.Weak,"stop immediately");
            Check(At(1.7,false,45)==EyePose.Weak&&At(2)==EyePose.Weak&&At(2.5)==EyePose.Gasp,
                "fresh oxygen trigger after resurfacing or equipping");
        }
        Console.WriteLine("PASS dry/wet x equipped/unequipped, inhale, exhale, priority and timer reset");
    }

    static void Frames(string folder)
    {
        var files=Directory.GetFiles(folder,"*.bgra");
        Check(files.Length==17,"all heads present");
        foreach(var file in files){
            var profile=Enum.Parse<HeadProfile>(Path.GetFileName(file).Split('.')[0]);
            var source=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Color>(File.ReadAllBytes(file).AsSpan()).ToArray();
            Check(source.Length==16384,"atlas size");
            for(int i=0;i<source.Length;i++){
                var c=source[i];
                source[i]=new Color(c.B,c.G,c.R,c.A);
            }
            var frames=new List<Color[]>();
            foreach(var pose in Enum.GetValues<EyePose>()){
                var data=(Color[])source.Clone();
                Eyelids.Render(profile,pose,data);
                Check(!frames.Any(f=>f.SequenceEqual(data)),"duplicate "+file+pose);
                if(pose is not (EyePose.Gasp or EyePose.Pant))
                    Check(data.Select((c,i)=>c.A==source[i].A).All(x=>x),"alpha mask");
                frames.Add(data);
                if(Environment.GetEnvironmentVariable("KB_FACE_TEST") is string output)
                    File.WriteAllBytes(Path.Combine(output,Path.GetFileNameWithoutExtension(file)+".rgba."+pose),
                        System.Runtime.InteropServices.MemoryMarshal.AsBytes(data.AsSpan()).ToArray());
            }
            foreach(var pose in new[]{EyePose.Dazed,EyePose.Weak,EyePose.Hurt,EyePose.Pain,EyePose.Bleeding,EyePose.Drunk}){
                var frame=frames[(int)pose];
                int y=profile switch {
                    HeadProfile.Hitori=>81,HeadProfile.Ryo=>96,HeadProfile.RyoLeft=>97,
                    HeadProfile.Kita=>84,HeadProfile.Nijika=>95,HeadProfile.Seika=>102,
                    _=>throw new ArgumentOutOfRangeException()
                };
                int edge=Array.FindLastIndex(source,y*128+127,128,p=>p.A>=128);
                Check(edge>=y*128+4 && Enumerable.Range(0,4).All(d=>
                    Math.Min(frame[edge-d].R,frame[edge-d+128].R)<210),"closed lip seam "+file+pose);
            }
            CheckMouth(profile,source,frames[(int)EyePose.Gasp],frames[(int)EyePose.Pant]);
            foreach(var pose in new[]{EyePose.Open,EyePose.Closed,EyePose.Dazed,EyePose.Pain,EyePose.Drunk}){
                Color[] Speak(SpeechMouth mouth){
                    var data=(Color[])source.Clone();
                    Eyelids.Render(profile,pose,data,mouth);
                    if(Environment.GetEnvironmentVariable("KB_FACE_TEST") is string output)
                        File.WriteAllBytes(Path.Combine(output,Path.GetFileNameWithoutExtension(file)+".rgba."+pose+mouth),
                            System.Runtime.InteropServices.MemoryMarshal.AsBytes(data.AsSpan()).ToArray());
                    return data;
                }
                CheckMouth(profile,frames[(int)pose],Speak(SpeechMouth.Wide),Speak(SpeechMouth.Small));
            }
        }
        Console.WriteLine($"PASS real face frames {files.Length} x {Enum.GetValues<EyePose>().Length}, open lips on both breathing stages");
    }

    static void CheckMouth(HeadProfile profile,Color[] source,Color[] gasp,Color[] pant)
    {
        (int corner,int y)=profile switch {
            HeadProfile.Hitori=>(95,81),HeadProfile.Ryo=>(106,96),HeadProfile.RyoLeft=>(102,97),
            HeadProfile.Kita=>(97,84),HeadProfile.Nijika=>(98,95),HeadProfile.Seika=>(94,102),
            _=>throw new ArgumentOutOfRangeException()
        };
        int Opening(Color[] frame){
            int removed=0;
            for(int i=0;i<frame.Length;i++){
                var pixel=frame[i];
                if(pixel.A==source[i].A)continue;
                int x=i%128,dy=i/128-y;
                Check(pixel.A<source[i].A&&x>=corner&&x<=corner+11&&dy is >=-2 and <=3,"lip mask "+profile);
                removed+=source[i].A-pixel.A;
            }
            for(int row=y-2;row<=y+3;row++){
                bool outside=false;
                for(int x=corner;x<corner+13;x++){
                    if(frame[row*128+x].A<128)outside=true;
                    else Check(!outside,"no enclosed transparent hole "+profile);
                }
            }
            int lip=corner+12;
            while(lip>corner&&frame[y*128+lip].A<128)lip--;
            Check(lip>corner&&frame[y*128+lip].R<180&&frame[y*128+lip-1].R<205,
                "mouth reaches the face contour "+profile);
            return removed;
        }
        int wide=Opening(gasp),small=Opening(pant);
        Check(wide>small&&small>0,"different lip silhouettes "+profile+" "+wide+"/"+small);
    }
}
