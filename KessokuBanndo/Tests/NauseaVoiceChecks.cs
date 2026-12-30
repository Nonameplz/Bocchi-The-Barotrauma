#if KB_COMPAT && !KB_SERVER
using Barotrauma;
using HarmonyLib;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Microsoft.Xna.Framework;

static class NauseaVoiceChecks
{
    static T Blank<T>() where T:class=>(T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    static bool played;
    static List<RoundSound>? seen;
    static bool Probe(bool __runOriginal,List<RoundSound> ___sounds){seen=___sounds;played=__runOriginal;return false;}

    internal static void Run(Harmony harmony,string game,CharacterInfoPrefab heads)
    {
        var method=AccessTools.Method(typeof(StatusEffect),"PlaySound");
        if(!harmony.GetPatchedMethods().Contains(method))throw new Exception("Missing nausea sound hook");
        harmony.Patch(method,prefix:new HarmonyMethod(typeof(NauseaVoiceChecks),nameof(Probe)){priority=Priority.Last});
        var xml=XElement.Load(Path.Combine(game,"Content","Afflictions.xml"));
        var files=xml.Elements().Single(e=>(string?)e.Attribute("identifier")=="nausea")
            .Elements("PeriodicEffect").Elements("StatusEffect").Elements("Sound")
            .Select(e=>(string)e.Attribute("file")!).ToArray();
        if(files.Length!=6)throw new Exception("Check nausea sound bank");
        var nausea=Blank<AfflictionPrefab>();
        var period=Blank<AfflictionPrefab.PeriodicEffect>();
        var effect=Blank<StatusEffect>();
        var other=Blank<StatusEffect>();
        AccessTools.Field(typeof(Prefab),"Identifier").SetValue(nausea,new Identifier("nausea"));
        AccessTools.Field(typeof(AfflictionPrefab),"periodicEffects").SetValue(nausea,new List<AfflictionPrefab.PeriodicEffect>{period});
        AccessTools.Field(period.GetType(),"StatusEffects").SetValue(period,new List<StatusEffect>{effect});
        void Play(StatusEffect target,int i,bool expected,params string[] paths){
            var sounds=paths.Select(path=>{
                var sound=Blank<RoundSound>();
                AccessTools.Field(typeof(RoundSound),"Filename").SetValue(sound,path);
                return sound;
            }).ToList();
            AccessTools.Field(typeof(StatusEffect),"sounds").SetValue(target,sounds);
            played=false;
            method.Invoke(target,new object?[]{ClothingChecks.MockHuman(heads.Heads[i]),null,Vector2.Zero});
            if(!ReferenceEquals(sounds,AccessTools.Field(typeof(StatusEffect),"sounds").GetValue(target)))
                throw new Exception("Shared status sounds changed");
            if(played&&seen!=sounds){
                if(i!=34||target!=effect||!seen!.Select(s=>Path.GetFileName(s.Filename))
                    .SequenceEqual(new[]{"Retch1.ogg","Retch2.ogg"}))throw new Exception("Incorrect nausea clips");
            }else if(i==34&&target==effect&&paths.Length==6&&AfflictionPrefab.Prefabs.TryGet("nausea",out _))
                throw new Exception("Missing Hitori nausea clips");
            if(played!=expected)throw new Exception($"Nausea sound mismatch for head {i}, expected playback {expected}");
        }
        AfflictionPrefab.Prefabs.Add(nausea,false);
        try{
            for(int i=0;i<34;i++)Play(effect,i,true,files);
            for(int i=34;i<39;i++){
                Play(effect,i,i==34,files);
                Play(effect,i,i==34,files.Select(p=>Path.GetFullPath(p)).ToArray());
                Play(other,i,true,files);
                Play(effect,i,true,"Mods/Guest/Content/Sounds/HUMAN_chokeFemale1.ogg");
                Play(effect,i,true,"Content/Sounds/other.ogg");
            }
        }finally{AfflictionPrefab.Prefabs.Remove(nausea);}
        Play(effect,34,true,files);
        Console.WriteLine("PASS nausea voices: 5 presets, 6 clips, vanilla and guest crew, other effects, custom files, unload");
    }
}
#endif
