using Barotrauma;
using HarmonyLib;
using System.Text.RegularExpressions;

namespace KessokuBanndoMotion;

[HarmonyPatch(typeof(StatusEffect),"PlaySound")]
internal static class NauseaVoice
{
    static readonly Regex voice=new(
        @"^Content[/\\]Sounds[/\\]HUMAN_choke(?:Female|Male)[1-3]\.ogg$",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    static bool Vanilla(RoundSound sound)
    {
        if(sound?.Filename is not string path)return false;
        return voice.IsMatch(Path.IsPathFullyQualified(path)
            ? Path.GetRelativePath(Environment.CurrentDirectory,path) : path);
    }

    // Concussion uses the same clips. Check the active nausea prefab by
    // reference each time so content reloads cannot leave stale effects.
    static bool Prefix(StatusEffect __instance,Entity __0,ref List<RoundSound> ___sounds,
        out List<RoundSound>? __state)
    {
        __state=null;
        if(___sounds.Count==0||__0 is not Character {IsHuman:true} c||
            !Clothing.Owns(c.Info?.Head?.Preset?.TagSet)||!___sounds.TrueForAll(Vanilla)||
            !AfflictionPrefab.Prefabs.TryGet("nausea",out var nausea)||nausea==null)return true;
        foreach(var period in nausea.PeriodicEffects)
            if(period.StatusEffects.Contains(__instance)){
                if(!HitoriVoice.Selected(c))return false;
                var clips=HitoriVoice.Retch();
                if(clips.Count==0)return false;
                __state=___sounds;
                ___sounds=clips;
                return true;
            }
        return true;
    }
    static void Finalizer(ref List<RoundSound> ___sounds,List<RoundSound>? __state)
    {
        if(__state!=null)___sounds=__state;
    }
}
