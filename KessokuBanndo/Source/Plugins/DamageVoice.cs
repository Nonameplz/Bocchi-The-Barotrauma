using Barotrauma;
using HarmonyLib;
using System.Text.RegularExpressions;

namespace KessokuBanndoMotion;

// Filter only the vanilla human voice bank. Let PlaySound handle tags, cooldown,
// distance and muffling for custom damage voices added to the same character.
[HarmonyPatch(typeof(Character),nameof(Character.PlaySound))]
internal static class DamageVoice
{
    static readonly Regex vanilla=new(
        @"^Content[/\\]Characters[/\\]Human[/\\](?:female|male)_damage[0-9]+\.ogg$",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    static bool IsVanilla(CharacterSound sound)=>sound.Type==CharacterSound.SoundType.Damage
        &&sound.Params.File is string path&&vanilla.IsMatch(path);

    static void Prefix(Character __instance,CharacterSound.SoundType __0,
        ref List<CharacterSound> ___sounds,out List<CharacterSound>? __state)
    {
        __state=null;
        if(__0!=CharacterSound.SoundType.Damage||___sounds==null||!__instance.IsHuman||
            !Clothing.Owns(__instance.Info?.Head?.Preset?.TagSet))return;
        bool hitori=HitoriVoice.Selected(__instance);
        if(!hitori&&!___sounds.Exists(IsVanilla))return;
        // Never edit a shared list. The original is restored even if playback throws.
        __state=___sounds;
        ___sounds=___sounds.FindAll(s=>!IsVanilla(s));
        if(hitori)___sounds.AddRange(HitoriVoice.Hurt(__instance));
    }

    static void Finalizer(ref List<CharacterSound> ___sounds,List<CharacterSound>? __state)
    {
        if(__state!=null)___sounds=__state;
    }
}
