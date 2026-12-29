using KessokuBanndoMotion;
using Microsoft.Xna.Framework;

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
                Check(!frame.SequenceEqual(previous),"distinct eye stages");
                for(int i=0;i<frame.Length;i++){
                    if(source[i]==frame[i])continue;
                    Check(frame[i].A==source[i].A&&i%128 is >=76 and <=104 && i/128 is >=50 and <=87,"alpha and eye bounds");
                    if(profile==HeadProfile.RyoLeft)Check(i/128<81,"mole");
                }
                previous=frame;
            }
            var empty=new Color[128*128];
            Eyelids.Render(profile,EyePose.Closed,empty);
            Check(empty.All(c=>c==Color.Transparent),"transparent area");
        }
        Console.WriteLine("PASS blink timing, paused redraw, actor isolation, unconsciousness, death, recovery, 6 profiles x 4 poses");
    }
}
