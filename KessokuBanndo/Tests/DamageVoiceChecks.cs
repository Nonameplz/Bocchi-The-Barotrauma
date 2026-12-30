#if KB_COMPAT && !KB_SERVER
using Barotrauma;
using HarmonyLib;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Kind=Barotrauma.CharacterSound.SoundType;

static class DamageVoiceChecks
{
    static List<CharacterSound>? seen;
    static bool fail;
    // Run after the mod prefix and before the audio engine. No device is needed.
    static bool Probe(List<CharacterSound> ___sounds)
    {
        seen=___sounds;
        if(fail)throw new InvalidOperationException("simulated playback error");
        return false;
    }
    static CharacterSound Clip(string path,Kind type)
    {
        var sound=(CharacterSound)RuntimeHelpers.GetUninitializedObject(typeof(CharacterSound));
        var p=(CharacterParams.SoundParams)RuntimeHelpers.GetUninitializedObject(typeof(CharacterParams.SoundParams));
        AccessTools.Property(p.GetType(),"File").SetValue(p,path);
        AccessTools.Property(p.GetType(),"State").SetValue(p,type);
        AccessTools.Field(typeof(CharacterSound),"Params").SetValue(sound,p);
        return sound;
    }
    // Load the packaged elements without opening a physical sound device.
    static bool Load(ContentXElement __0,ref RoundSound __result)
    {
        var path=__0.GetAttributeContentPath("file")!.FullPath;
        using var file=File.OpenRead(path);
        if(new BinaryReader(file).ReadUInt32()!=0x5367674f)throw new Exception("Not Ogg: "+path);
        __result=(RoundSound)RuntimeHelpers.GetUninitializedObject(typeof(RoundSound));
        AccessTools.Field(typeof(RoundSound),"Filename").SetValue(__result,path);
        var type=typeof(RoundSound).Assembly.GetType("Barotrauma.Sounds.OggSound",true)!;
        var audio=RuntimeHelpers.GetUninitializedObject(type);
        GC.SuppressFinalize(audio);
        AccessTools.Field(typeof(RoundSound),"Sound").SetValue(__result,audio);
        return false;
    }

    internal static void Run(Harmony harmony,XElement human,CharacterInfoPrefab prefab)
    {
        var method=AccessTools.Method(typeof(Character),nameof(Character.PlaySound));
        if(!harmony.GetPatchedMethods().Contains(method))throw new Exception("Missing damage voice patch");
        harmony.Patch(method,prefix:new HarmonyMethod(typeof(DamageVoiceChecks),nameof(Probe)){priority=Priority.Last});
        var field=AccessTools.Field(typeof(Character),"sounds");
        var vanilla=human.Elements("sound").Where(x=>(string?)x.Attribute("State")=="Damage")
            .Select(x=>Clip((string)x.Attribute("File")!,Kind.Damage)).ToList();
        if(vanilla.Count!=21)throw new Exception("Check vanilla damage bank");
        var keep=new[]{Clip("Mods/Guest/female_damage1.ogg",Kind.Damage),
            Clip("Mods/Kessoku/Hitori.ogg",Kind.Damage),Clip("Content/Characters/Human/female_damage1.ogg",Kind.Die)};
        var bank=vanilla.Concat(keep).ToList();
        void Play(int index,Kind kind,List<CharacterSound> sounds,IEnumerable<CharacterSound> expected){
            var c=ClothingChecks.MockHuman(prefab.Heads[index]);
            field.SetValue(c,sounds);
            seen=null;
            try{c.PlaySound(kind);}
            catch(InvalidOperationException ex) when(fail&&ex.Message=="simulated playback error"){}
            if(seen==null||!seen.SequenceEqual(expected)||!ReferenceEquals(field.GetValue(c),sounds))
                throw new Exception($"Damage bank mismatch for head {index}, {kind}");
        }
        for(int i=0;i<34;i++)Play(i,Kind.Damage,bank,bank);
        for(int i=34;i<39;i++){
            Play(i,Kind.Damage,vanilla,Array.Empty<CharacterSound>());
            foreach(var kind in Enum.GetValues<Kind>())
                Play(i,kind,bank,kind==Kind.Damage?keep:bank);
        }
        fail=true;
        try{Play(34,Kind.Damage,bank,keep);}finally{fail=false;}
        if(bank.Count!=24||vanilla.Count!=21)throw new Exception("Shared sounds changed");
        harmony.Patch(AccessTools.Method(typeof(RoundSound),"Load"),
            prefix:new HarmonyMethod(typeof(DamageVoiceChecks),nameof(Load)));
        var hitori=ClothingChecks.MockHuman(prefab.Heads[34]);
        var clips=KessokuBanndoMotion.HitoriVoice.Hurt(hitori);
        if(clips.Count!=10||clips.Any(s=>s.Type!=Kind.Damage||s.TagSet.Count!=0||s.Params.Range!=500)||
            !clips.Select(s=>Path.GetFileName(s.Params.File)).SequenceEqual(Enumerable.Range(1,10).Select(i=>$"Hurt{i}.ogg")))
            throw new Exception("Hitori damage clips missing");
        Play(34,Kind.Damage,bank,keep.Concat(clips));
        Play(34,Kind.Damage,vanilla,clips);
        Play(34,Kind.Die,bank,bank);
        for(int i=35;i<39;i++)Play(i,Kind.Damage,bank,keep);
        Console.WriteLine("PASS Hitori ten damage clips, tag isolation, custom voices and restore");
        Console.WriteLine("PASS 5 band heads x 21 vanilla damage voices, 32 vanilla + 2 guest heads, custom sounds, other states and exception restoration");
    }
}
#endif
