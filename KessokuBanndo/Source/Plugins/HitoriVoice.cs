using Barotrauma;
using System.Xml.Linq;

namespace KessokuBanndoMotion;

internal static class HitoriVoice
{
    static readonly string root=Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location)!,"..","Audio","Hitori");
    static readonly Identifier tag=new("hitori");
    static List<CharacterSound> hurt=[];
    static List<RoundSound> retch=[];
    static bool warned;

    internal static bool Selected(Character c)=>c.Info?.Head?.Preset?.TagSet?.Contains(tag)==true
        &&Clothing.Owns(c.Info.Head.Preset.TagSet);

    static ContentXElement Clip(string name,int range)
    {
        var path=Path.GetFullPath(Path.Combine(root,name+".ogg"));
        if(!File.Exists(path))throw new FileNotFoundException("Missing voice clip: "+name);
        return new ContentXElement(null,new XElement("sound",new XAttribute("file",path),
            new XAttribute("state","Damage"),new XAttribute("range",range),new XAttribute("volume",1)));
    }

    // RoundSound owns the audio buffers. Refresh after the game's content reload.
    internal static List<CharacterSound> Hurt(Character c)
    {
        if(hurt.Count==3&&hurt.TrueForAll(s=>s.Sound is {Disposed:false}))return hurt;
        hurt=[];
        try{
            foreach(var name in new[]{"Hurt1","Hurt2","Hurt3"}){
                var sound=new CharacterSound(new CharacterParams.SoundParams(Clip(name,500),c.Params));
                if(sound.Sound!=null)hurt.Add(sound);
            }
        }catch(Exception ex){Warn(ex);}
        return hurt;
    }

    internal static List<RoundSound> Retch()
    {
        if(retch.Count==2&&retch.TrueForAll(s=>s.Sound is {Disposed:false}))return retch;
        retch=[];
        try{
            foreach(var name in new[]{"Retch1","Retch2"}){
                var sound=RoundSound.Load(Clip(name,1000));
                if(sound?.Sound!=null)retch.Add(sound);
            }
        }catch(Exception ex){Warn(ex);}
        return retch;
    }

    static void Warn(Exception ex)
    {
        if(!warned)Plugin.Log?.AddWarning("[KessokuBanndo] Hitori voice: "+ex.Message);
        warned=true;
    }

    internal static void Clear(){hurt=[];retch=[];warned=false;}
}
