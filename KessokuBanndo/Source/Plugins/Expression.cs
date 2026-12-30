using Barotrauma;
using Barotrauma.Plugins;

namespace KessokuBanndoMotion;

internal enum Effect { Blink, Hurt, Weak, Oxygen, Stun, Rest, Text, Voice, Npc, Winded,
    Pain, Bleed, Burn, Poison, Fear, Drunk, Infection, Aim, Treatment }

internal static class FaceSettings
{
    internal sealed class Toggle : BooleanSetting
    {
        internal Toggle(string id,string label,string hint):base(new Identifier("kb_face_"+id),true,label)
        {
            ShowInUI=true;
            SyncMode=SettingSyncMode.NoSync;
            ToolTip=hint;
        }
        internal void Stage(bool value){if(CanClientEdit)PendingValue=value;}
    }
    internal static Toggle[] All {get;private set;}=[];
    internal static void Register(Action<ISetting> add)
    {
        All=[
            new("blink","自然眨眼","正常状态下独立眨眼。"),
            new("hurt","受击","受到有效伤害时短暂皱眉闭眼。"),
            new("weak","虚弱","生命值低于 35% 时半睁眼，恢复至 45% 后解除。"),
            new("oxygen","缺氧","仅在水外穿着潜水服时，氧气低于 40 持续 0.5 秒后喘气。入水、脱下潜水服或氧气恢复至 55 时停止。"),
            new("stun","眩晕","连续眩晕 0.5 秒后眼神涣散。"),
            new("rest","昏迷与死亡闭眼","失去意识时闭眼，复苏时逐渐睁开。"),
            new("text","文字聊天","玩家发言时按气泡时长做说话口型。"),
            new("voice","语音聊天","收到语音活动信号时做说话口型。"),
            new("npc","NPC 对话","机器人角色发言时做说话口型。"),
            new("winded","跑后疲劳","连续在地面快跑 3 秒后，停跑时短暂眯眼，保持闭嘴。"),
            new("pain","疼痛","普通损伤累计达到 10 和 35 时分别显示两档疼痛。"),
            new("bleed","流血","出血时眼下泛白。"),
            new("burn","烧伤","烧伤时皱眉紧闭眼。"),
            new("poison","中毒","中毒时脸色发青。"),
            new("fear","精神病与幻觉","出现精神病或幻觉症状时抬眉警觉。"),
            new("drunk","醉酒","醉酒时脸红、眼皮下垂。"),
            new("infection","感染","感染症状显现时眼下泛红。"),
            new("aim","瞄准","瞄准时压眉凝视。"),
            new("treatment","治疗","游戏记录治疗成功后短暂放松。")
        ];
        foreach(var item in All)add(item);
    }
    internal static bool On(Effect effect)=>All.Length==0||All[(int)effect].Value;
}

internal sealed class Expression
{
    readonly Blink blink=new();
    internal readonly Speech Talk=new();
    internal SpeechMouth Mouth {get;private set;}
    Symptoms symptoms;
    double treated=double.NegativeInfinity;
    internal void Treated(double now)=>treated=now;
    double nextCheck=double.NegativeInfinity,runSince=double.NaN,tiredUntil=double.NegativeInfinity;
    bool weak,breathless,attached;
    double last=double.NaN,lowSince=double.NaN,stunSince=double.NaN,hit=double.NegativeInfinity;
    internal void Attach(Character c)
    {
        if(attached)return;
        c.OnAttacked+=Attacked;
        attached=true;
    }
    internal void Detach(Character c)
    {
        if(attached)c.OnAttacked-=Attacked;
        attached=false;
    }
    void Attacked(Character attacker,AttackResult result)=>Hit(Timing.TotalTimeUnpaused,result.Damage);
    internal void Hit(double now,float damage)
    {
        if(damage>0&&FaceSettings.On(Effect.Hurt))hit=now;
    }
    internal EyePose Sample(double now,Character c)
    {
        if(now>=nextCheck||now<last){
            symptoms=Symptoms.Read(c);
            nextCheck=now+.1;
        }
        bool running=c.AnimController is {OnGround:true}&&!c.InWater&&!c.IsClimbing&&
            c.IsMovingFast&&c.CurrentMovementSpeed>.1f;
        return Sample(now,c.IsDead,c.IsUnconscious,c.MaxVitality>0?c.Vitality/c.MaxVitality:1,
            c.Oxygen,c.CharacterHealth.Stun>0,c.InWater,Clothing.WearingDivingSuit(c),
            new Situation(symptoms,running,c.AnimController?.IsAiming==true,c.CanSpeak&&c.SpeechImpediment<100));
    }

    internal EyePose Sample(double now,bool dead,bool unconscious,float health,float oxygen,bool stunned,
        bool inWater,bool wearingDivingSuit,Situation situation=default)
    {
        Mouth=SpeechMouth.None;
        if(now<last||dead||unconscious||stunned||!situation.CanSpeak)Talk.Clear();
        if(now<last||dead||unconscious)treated=double.NegativeInfinity;
        bool canRun=!dead&&!unconscious&&!stunned&&!inWater;
        if(now<last||!canRun||now-last>.5){
            runSince=double.NaN;
            tiredUntil=double.NegativeInfinity;
        }
        if(canRun&&situation.Running){
            if(double.IsNaN(runSince))runSince=now;
            tiredUntil=double.NegativeInfinity;
        }else if(!double.IsNaN(runSince)){
            if(now-runSince>=3)tiredUntil=now+2;
            runSince=double.NaN;
        }
        if(now<last){
            hit=double.NegativeInfinity;
            lowSince=stunSince=double.NaN;
            weak=breathless=false;
        }
        last=now;
        bool rest=dead||unconscious;
        var normal=blink.Sample(now,dead,unconscious);
        if(rest){
            hit=double.NegativeInfinity;
            lowSince=stunSince=double.NaN;
            weak=breathless=false;
            return FaceSettings.On(Effect.Rest)?EyePose.Closed:EyePose.Open;
        }
        weak=health<(weak ? .45f : .35f);
        // Stop both breathing frames and discard any partial low-oxygen delay.
        if(inWater||!wearingDivingSuit||oxygen>=55){breathless=false;lowSince=double.NaN;}
        else if(!breathless){
            if(oxygen>=40)lowSince=double.NaN;
            else if(double.IsNaN(lowSince))lowSince=now;
            else if(now-lowSince>=.5)breathless=true;
        }
        if(!stunned)stunSince=double.NaN;
        else if(double.IsNaN(stunSince))stunSince=now;
        double elapsed=now-hit;
        if(FaceSettings.On(Effect.Hurt)&&elapsed>=0&&elapsed<.35)
            return elapsed<.22?EyePose.Hurt:elapsed<.29?EyePose.Narrow:EyePose.Half;
        if(FaceSettings.On(Effect.Stun)&&now-stunSince>=.5)return EyePose.Dazed;
        if(FaceSettings.On(Effect.Oxygen)&&breathless)return (now-lowSince-.5)%1.15<.55?EyePose.Gasp:EyePose.Pant;
        if(!blink.Waking)Mouth=Talk.Sample(now);
        if(FaceSettings.On(Effect.Weak)&&weak)return EyePose.Weak;
        if(blink.Waking&&FaceSettings.On(Effect.Rest))return normal;
        if(now-treated is >=0 and <1&&FaceSettings.On(Effect.Treatment))return EyePose.Relief;
        var illness=situation.Symptoms.Pose();
        if(illness!=EyePose.Open)return illness;
        // Don't reopen tightly closed eyes or flash the cheek tint off during a blink.
        if(!blink.Waking&&FaceSettings.On(Effect.Blink)&&normal!=EyePose.Open)return normal;
        if(situation.Aiming&&FaceSettings.On(Effect.Aim))return EyePose.Focus;
        if(now<tiredUntil&&FaceSettings.On(Effect.Winded))return EyePose.Winded;
        return EyePose.Open;
    }
}
