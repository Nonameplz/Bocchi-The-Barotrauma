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

internal struct Symptoms
{
    internal bool Bleeding,Drunk;
    internal float Damage;

    internal void Add(string type,string id,float strength)
    {
        switch(type){
            case "damage":Damage+=strength;break;
            case "bleeding":Bleeding=true;break;
        }
        if(id is "drunk" or "drunknodebuffs")Drunk=true;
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
        if(Bleeding&&FaceSettings.On(Effect.Bleed))return EyePose.Bleeding;
        if(Drunk&&FaceSettings.On(Effect.Drunk))return EyePose.Drunk;
        if(Damage>=10&&FaceSettings.On(Effect.Pain))return EyePose.Pain;
        return EyePose.Open;
    }
}

internal readonly record struct Situation(Symptoms Symptoms,bool CanSpeak=true);
