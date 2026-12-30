using Barotrauma;
using Barotrauma.Networking;
using HarmonyLib;

namespace KessokuBanndoMotion;

internal enum SpeechMouth { None, Small, Wide }

// Only retain activity deadlines. Never cache the message or the audio stream.
internal sealed class Speech
{
    double start,textUntil,botUntil,voiceUntil;

    internal void Signal(Effect source,double now,int length=0)
    {
        if(!FaceSettings.On(source))return;
        if(now<start||now>=Math.Max(voiceUntil,Math.Max(textUntil,botUntil))){
            Clear();
            start=now;
        }
        double until=now+Math.Min(8,1+.07*length);
        if(source==Effect.Voice)voiceUntil=now+.22;
        else if(source==Effect.Npc)botUntil=until;
        else textUntil=until;
    }
    internal void Clear()=>start=textUntil=botUntil=voiceUntil=0;
    internal SpeechMouth Sample(double now)
    {
        if(now<start||!(now<voiceUntil&&FaceSettings.On(Effect.Voice)||
            now<textUntil&&FaceSettings.On(Effect.Text)||now<botUntil&&FaceSettings.On(Effect.Npc)))
            return SpeechMouth.None;
        return ((int)((now-start)/.085)%7) switch {
            1 or 4=>SpeechMouth.Wide, 3 or 6=>SpeechMouth.None, _=>SpeechMouth.Small
        };
    }
}

[HarmonyPatch(typeof(Character),nameof(Character.ShowSpeechBubble))]
internal static class ChatFace
{
    static void Postfix(Character __instance,string __1)
    {
        if(string.IsNullOrWhiteSpace(__1))return;
        Paint.FaceFor(__instance)?.Talk.Signal(__instance.IsBot?Effect.Npc:Effect.Text,
            Timing.TotalTimeUnpaused,__1.Length);
    }
}

[HarmonyPatch(typeof(CrewManager),nameof(CrewManager.SetClientSpeaking))]
internal static class VoiceFace
{
    static void Postfix(Client __0)
    {
        if(__0?.Character is not {} c||__0.Muted||__0.MutedLocally)return;
        Paint.FaceFor(c)?.Talk.Signal(Effect.Voice,Timing.TotalTimeUnpaused);
    }
}

// The game skips its successful-treatment timestamp when a dose removes
// an affliction completely. Observe the actual reduction in the matched set.
[HarmonyPatch(typeof(CharacterHealth),"ReduceMatchingAfflictions")]
internal static class TreatmentFace
{
    static float Total(List<Affliction> matches)
    {
        float total=0;
        foreach(var a in matches)if(!a.Prefab.IsBuff&&a.Strength>0)total+=a.Strength;
        return total;
    }

    static void Prefix(CharacterHealth __instance,float __0,ActionType? __1,
        List<Affliction> ___matchingAfflictions,out (Expression? face,float before) __state)
    {
        __state=default;
        if(__0>0&&(__1 is ActionType.OnUse or ActionType.OnSuccess)&&FaceSettings.On(Effect.Treatment)
            &&Paint.FaceFor(__instance.Character) is {} face)
            __state=(face,Total(___matchingAfflictions));
    }
    static void Postfix(List<Affliction> ___matchingAfflictions,(Expression? face,float before) __state)
    {
        if(__state.face!=null&&Total(___matchingAfflictions)<__state.before)
            __state.face.Treated(Timing.TotalTimeUnpaused);
    }
}

internal struct Symptoms
{
    internal bool Bleeding,Burn,Poison,Fear,Drunk,Infection;
    internal float Damage;

    internal void Add(string type,string id,float strength)
    {
        switch(type){
            case "damage":Damage+=strength;break;
            case "bleeding":Bleeding=true;break;
            case "burn":Burn=true;break;
            case "poison":Poison=true;break;
            case "psychosis":Fear=true;break;
            case "infection":Infection=true;break;
        }
        if(id is "hallucinating" or "hallucinatingshortduration" or "hallucinating_mindsunraveled")Fear=true;
        if(id is "drunk" or "drunknodebuffs")Drunk=true;
        if(id=="huskinfection")Infection=true;
    }

    internal static Symptoms Read(Character c)
    {
        Symptoms result=default;
        foreach(var a in c.CharacterHealth.GetAllAfflictions()){
            var p=a.Prefab;
            if(p.IsBuff)continue;
            float threshold=c.IsLocalPlayer?p.ShowIconThreshold:Math.Max(p.ShowIconThreshold,p.ShowIconToOthersThreshold);
            if(a.Strength<=0||a.Strength<Math.Max(p.ActivationThreshold,threshold))continue;
            result.Add(p.AfflictionType.Value,a.Identifier.Value,a.Strength);
        }
        return result;
    }

    internal EyePose Pose()
    {
        if(Poison&&FaceSettings.On(Effect.Poison))return EyePose.Poison;
        if(Burn&&FaceSettings.On(Effect.Burn))return EyePose.Burn;
        if(Bleeding&&FaceSettings.On(Effect.Bleed))return EyePose.Bleeding;
        if(Infection&&FaceSettings.On(Effect.Infection))return EyePose.Infection;
        if(Fear&&FaceSettings.On(Effect.Fear))return EyePose.Fear;
        if(Drunk&&FaceSettings.On(Effect.Drunk))return EyePose.Drunk;
        if(Damage>=10&&FaceSettings.On(Effect.Pain))return Damage>=35?EyePose.SeverePain:EyePose.Pain;
        return EyePose.Open;
    }
}

internal readonly record struct Situation(Symptoms Symptoms,bool Running=false,bool Aiming=false,bool CanSpeak=true);
