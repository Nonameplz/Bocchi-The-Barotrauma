using Barotrauma;
using Barotrauma.Plugins;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Runtime.CompilerServices;
using Sprite = Barotrauma.Sprite;

namespace KessokuBanndoMotion;

public sealed class Plugin : IBarotraumaPlugin
{
    internal static IDebugConsole? Log;
    public void Init()
    {
        Log = PluginServiceProvider.GetService<IDebugConsole>();
        PluginServiceProvider.GetService<IHarmonyProvider>().PatchAll();
        Paint.RegisterSettings(PluginServiceProvider.GetService<ISettingsService>());
    }
    public void OnContentLoaded()
    {
#if KB_COMPAT
        if (!AppendHeads.Load(Log)) return;
#endif
        Paint.Start();
    }
    public void Dispose()
    {
#if KB_COMPAT
        AppendHeads.Unload();
#endif
        Paint.Stop();
        Log=null;
    }
}

internal sealed class Actor
{
    internal readonly Expression Face=new();
    internal readonly Sleeve Sleeve=new();
    internal readonly Knee Knee=new();
    public readonly Skirt Skirt=new();
    public readonly Hair Hair=new();
    public Pose Pose;
    public bool Linked,VoiceReady;
    public bool ShowHair,ShowSkirt,ShortBob,Kita,Nijika,Seika;
    public Texture2D? Cloth;
    internal float TailOffset;
    internal void SetTailDepth(float torso,float arm,float head,float farLeg)
    {
        float target=Pose.NearTail ? arm+(head-arm)*.5f : farLeg+.000001f;
        TailOffset=target-torso;
    }
    internal float SkirtFront,SkirtBack;
    internal void SetSkirtDepths(float torso,float right,float left)
    {
        // The engine remaps XML depths per character. Stay inside the actual
        // torso/thigh gap and below wearables drawn 1e-6 ahead of the thigh.
        float near=Math.Min(right,left),far=Math.Max(right,left);
        float margin=Math.Min(.0000005f,Math.Max(0,(near-torso)*.25f));
        SkirtFront=near-margin;
        SkirtBack=far+.0000005f;
    }
    double retryAfter=double.NegativeInfinity;
    public bool Available(double now)=>now>=retryAfter;
    public void Fail(double now,Exception ex)
    {
        if(Available(now))
            Plugin.Log?.AddWarning("[KessokuBanndo Motion] One character using static appearance for 2s. "+ex.Message);
        retryAfter=now+2;
        Linked=ShowHair=false;
    }
}

// The original Limb.Draw still handles equipment, tint, lighting and damage.
// Sprite replacement is scoped to this limb and undone even on exceptions.
[HarmonyPatch(typeof(Limb),nameof(Limb.Draw))]
internal static class Paint
{
    static readonly Identifier Tag=new("ryoyamada");
    static readonly Action<Limb,Sprite> SetSprite=
        typeof(Limb).GetProperty(nameof(Limb.Sprite))!.GetSetMethod(true)!.CreateDelegate<Action<Limb,Sprite>>();
    static readonly ConditionalWeakTable<Character,Actor> states=new();
    static readonly Atlas ryo=new(HeadProfile.Ryo), hitori=new(HeadProfile.Hitori),
        kita=new(HeadProfile.Kita), nijika=new(HeadProfile.Nijika), seika=new(HeadProfile.Seika);
    static bool duo,hasKita,hasNijika,hasSeika;
    static readonly Identifier NijikaTag=new("nijika");
    static readonly Identifier SeikaTag=new("seika");
    static readonly Identifier KitaTag=new("kita");
    static bool running,busy;
    internal static Expression? FaceFor(Character? c)=>running&&c?.IsHuman==true&&Clothing.Owns(c.Info?.Head?.Preset?.TagSet)
        ?states.GetOrCreateValue(c).Face:null;
    static readonly string folder= new FileInfo(typeof(Plugin).Assembly.Location).Directory!.Parent!.FullName;
    internal static string HairListPath => Path.Combine(folder,"Config","HairWhitelist.txt");
    static HashSet<Identifier> keepHair=new();
    internal static HashSet<Identifier> ReadHairList(IEnumerable<string> lines)
    {
        var ids=new HashSet<Identifier>();
        foreach(string line in lines){
            int comment=line.IndexOf('#');
            string id=(comment<0?line:line[..comment]).Trim();
            if(id.Length>0)ids.Add(new Identifier(id));
        }
        return ids;
    }
    internal static void LoadHairList(string path)
    {
        try{keepHair=ReadHairList(File.ReadLines(path));}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
            keepHair=new();
            Plugin.Log?.AddWarning("[KessokuBanndo Motion] Using normal hair rules. "+ex.Message);
        }
    }
    internal static void RegisterSettings(ISettingsService service)
    {

        LoadHairList(HairListPath);
        HairSettings.Register(service.RegisterSetting,keepHair);
        Clothing.Register(service.RegisterSetting);
        FaceSettings.Register(service.RegisterSetting);
        service.OverrideUI=HairMenu.Build;
    }
    internal static void Start()
    {
        Clothing.Discover();
        hasNijika=File.Exists(Path.Combine(folder,"Nijika","Motion.png"));
        hasSeika=File.Exists(Path.Combine(folder,"Seika","Motion.png"));
        hasKita=File.Exists(Path.Combine(folder,"Kita","Motion.png"));
        duo=File.Exists(Path.Combine(folder,"Hitori","Motion.png"));
        running=new[]{"Skirt","Motion","HeadMotion","HeadShort","HeadLeft","HeadLeftShort"}.All(layer=>File.Exists(Path.Combine(folder,"RyoYamada",layer+".png")));
        if(running) Plugin.Log?.NewMessage($"[KessokuBanndo Motion {typeof(Plugin).Assembly.GetName().Version?.ToString(3)}] Client ready. Default hair whitelist: "+HairSettings.Count(keepHair)+". Waiting for a band preset.");
        else Plugin.Log?.AddWarning("[KessokuBanndo Motion] Missing motion atlas. Static appearance retained.");
    }
    internal static void Stop()
    {
        running=busy=false;
        HitoriVoice.Clear();
        foreach(var pair in states)pair.Value.Face.Detach(pair.Key);
        states.Clear();keepHair.Clear();HairSettings.Clear();Clothing.Clear();
        ryo.Release();hitori.Release();kita.Release();nijika.Release();seika.Release();
    }
    sealed class Atlas
    {
    public MotionSprite? proxy;
    readonly HeadProfile profile;
    public Atlas(HeadProfile profile)=>this.profile=profile;
    public BandHead? face,shortFace,left,leftShort;
    BandHead? solo;
    public BandHead Solo(string path)=>solo??=new BandHead(path,profile);
    public Sprite? skirt;
    public void Release()
    {
        left?.Release();left=null;leftShort?.Release();leftShort=null;
        solo?.Release();solo=null;
        skirt?.Remove();skirt=null;
        proxy?.Remove();proxy=null;
        face?.Release();face=null;
        shortFace?.Release();shortFace=null;
    }
    public void Load(string folder,bool bob,bool pants)
    {
        if(proxy!=null&&face!=null&&shortFace!=null)return;
        var body=new MotionSprite(Path.Combine(folder,"Motion.png"));
        BandHead? head=null,hat=null;
        Sprite? cloth=null;
        try
        {
            head=new BandHead(Path.Combine(folder,"HeadMotion.png"),profile);
            hat=new BandHead(Path.Combine(folder,"HeadShort.png"),profile);
            if(hat.Texture is not {Width:128,Height:128}||body.Texture is not {Width:512,Height:256}||head.Texture is not {Width:128,Height:128})
                throw new InvalidDataException("Motion atlas size mismatch.");
            if(!pants){
            cloth=new Sprite(Path.Combine(folder,"Skirt.png"),new Rectangle(0,0,80,128));
            if(cloth.Texture is not {Width:80,Height:128})throw new InvalidDataException("Expected 80x128 skirt.");
            }
            if(bob){
                left=new BandHead(Path.Combine(folder,"HeadLeft.png"),HeadProfile.RyoLeft);
                leftShort=new BandHead(Path.Combine(folder,"HeadLeftShort.png"),HeadProfile.RyoLeft);
            }
            proxy=body;face=head;shortFace=hat;skirt=cloth;
        }
        catch {Release();cloth?.Remove();body.Remove();head?.Remove();hat?.Remove();throw;}
        Plugin.Log?.NewMessage($"[KessokuBanndo Motion {typeof(Plugin).Assembly.GetName().Version?.ToString(3)}] "+(bob?"Ryo":Path.GetFileName(folder))+" preset matched. Motion active.");
    }
    }
    internal static bool ValidRect(LimbType part,Rectangle r)=>part switch {
        LimbType.Head=>r==new Rectangle(0,0,128,128),
        LimbType.Torso=>r==new Rectangle(160,0,112,192),
        LimbType.RightArm=>r==new Rectangle(272,0,64,96),
        LimbType.LeftArm=>r==new Rectangle(336,0,64,96),
        LimbType.RightForearm=>r==new Rectangle(272,96,64,64),
        LimbType.LeftForearm=>r==new Rectangle(336,96,64,64),
        LimbType.Waist=>r==new Rectangle(160,192,112,64),
        LimbType.RightThigh=>r==new Rectangle(0,0,80,128),
        LimbType.LeftThigh=>r==new Rectangle(80,0,80,128),
        _=>false
    };
    internal static bool Selected(System.Collections.Immutable.ImmutableHashSet<Identifier>? tags)=>tags?.Contains(Tag)==true;
    internal static bool FileMatches(LimbType part,string file)=>string.Equals(Path.GetFileName(file),
        part==LimbType.Head?"femaleryoyamada_heads.png":"femaleryoyamada.png",StringComparison.OrdinalIgnoreCase);
    internal static bool HitoriFile(LimbType part,string file)=>string.Equals(Path.GetFileName(file),
        part==LimbType.Head?"femalehitori_heads.png":"femalehitori.png",StringComparison.OrdinalIgnoreCase);
    internal static bool KitaFile(LimbType part,string file)=>string.Equals(Path.GetFileName(file),
        part==LimbType.Head?"femalekita_heads.png":"femalekita.png",StringComparison.OrdinalIgnoreCase);
    internal static bool NijikaFile(LimbType part,string file)=>string.Equals(Path.GetFileName(file),
        part==LimbType.Head?"femalenijika_heads.png":"femalenijika.png",StringComparison.OrdinalIgnoreCase);
    internal static bool SeikaFile(LimbType part,string file)=>string.Equals(Path.GetFileName(file),
        part==LimbType.Head?"femaleseika_heads.png":"femaleseika.png",StringComparison.OrdinalIgnoreCase);
    internal static bool Shin(LimbType t)=>t is LimbType.RightLeg or LimbType.LeftLeg;
    internal static bool Pants(LimbType t)=>Shin(t)||t is LimbType.RightThigh or LimbType.LeftThigh;
    static bool Matches(Limb l,bool bob,bool isKita,bool isNijika,bool isSeika)=>l.Sprite is Sprite s && l.ActiveSprite==s && (isSeika&&Shin(l.type)?s.SourceRect==new Rectangle(l.type==LimbType.RightLeg?0:80,128,80,128):ValidRect(l.type,s.SourceRect))
        && (bob?FileMatches(l.type,s.FilePath.Value):isSeika?SeikaFile(l.type,s.FilePath.Value):isNijika?NijikaFile(l.type,s.FilePath.Value):isKita?KitaFile(l.type,s.FilePath.Value):HitoriFile(l.type,s.FilePath.Value));
    static bool Visible(Limb l)=>!l.IsSevered&&l.body!=null&&l.body.Enabled&&l.Alpha>0&&!l.HideSprite&&
        !l.OtherWearables.Any(w=>w.HideLimb)&&!l.ActiveWearingItems.Any(w=>w.HideLimb);
    internal static bool HairAllowed(bool linked,bool blocked)=>linked&&!blocked;
    // Apply exceptions per item. Another blocking item still wins; Visible handles HideLimb.
    internal static bool HairBlockedBy(Identifier? id,bool hideAll,bool hideHair)=>
        (hideAll||hideHair)&&(!id.HasValue||!HairSettings.Allows(id.Value,keepHair));
    static bool BlocksHair(WearableSprite w)=>HairBlockedBy(w.WearableComponent?.Item?.Prefab?.Identifier,
        w.HideOtherWearables,w.HideWearablesOfType.Contains(WearableType.Hair));

    internal static bool IsSleeve(LimbType type)=>type is LimbType.RightArm or LimbType.LeftArm or LimbType.RightForearm or LimbType.LeftForearm;
    static void Prefix(Limb __instance,out Sprite? __state)
    {
        __state=null;
        Limb limb=__instance;
        if(!running||busy||!IsSleeve(limb.type)&&!Shin(limb.type)&&limb.type is not (LimbType.Torso or LimbType.Head or LimbType.Waist or LimbType.LeftThigh or LimbType.RightThigh))return;
        var c=limb.character;
        if(c==null||!c.IsHuman)return;
        var tags=c.Info?.Head?.Preset?.TagSet;
#if KB_COMPAT
        if(!AppendHeads.Owns(tags))return;
#endif
        bool bob=Selected(tags);
        bool isKita=!bob&&hasKita&&tags?.Contains(KitaTag)==true;
        bool isNijika=!bob&&!isKita&&hasNijika&&tags?.Contains(NijikaTag)==true;
        bool isSeika=!bob&&!isKita&&!isNijika&&hasSeika&&tags?.Contains(SeikaTag)==true;
        if(isSeika ? limb.type==LimbType.Waist : Shin(limb.type))return;
        if(!bob&&!isKita&&!isNijika&&!isSeika&&(!duo||tags?.Contains(new Identifier("hitori"))!=true))return;
        bool Original(Limb item)=>Matches(item,bob,isKita,isNijika,isSeika);
        var atlas=bob?ryo:isSeika?seika:isNijika?nijika:isKita?kita:hitori;
        var actor=states.GetOrCreateValue(c);
        actor.Face.Attach(c);
        if(atlas==hitori&&!actor.VoiceReady){
            actor.VoiceReady=true;
            HitoriVoice.Hurt(c);
            HitoriVoice.Retch();
        }
        actor.ShortBob=bob;
        actor.Kita=isKita;
        actor.Nijika=isNijika;
        actor.Seika=isSeika;
        double now=Timing.TotalTimeUnpaused;
        if(!actor.Available(now))return;
        try
        {
            if(!Original(limb)||!Visible(limb))return;
            var rig=limb.ragdoll;
            var torso=rig.GetLimb(LimbType.Torso);
            if(torso?.body==null||rig.Collider==null)return;
            var src=limb.Sprite;
            int dir=torso.Dir<0?-1:1;
            var v=rig.Collider.LinearVelocity;
            bool upper=limb.type is LimbType.Head or LimbType.Torso;
            if(isSeika&&Pants(limb.type)){
                bool right=limb.type is LimbType.RightLeg or LimbType.RightThigh;
                var thigh=rig.GetLimb(right?LimbType.RightThigh:LimbType.LeftThigh);
                var shin=rig.GetLimb(right?LimbType.RightLeg:LimbType.LeftLeg);
                if(thigh==null||shin==null||!Visible(thigh)||!Visible(shin)||!Original(thigh)||!Original(shin)
                    ||thigh.Dir!=shin.Dir||thigh.Scale!=shin.Scale||thigh.TextureScale!=shin.TextureScale)return;
                thigh.body.UpdateDrawPosition();shin.body.UpdateDrawPosition();
                var diff=thigh.body.DrawPosition-shin.body.DrawPosition;
                var local=Pose.Rotate(new Vector2(diff.X,-diff.Y)/(shin.Scale*shin.TextureScale),shin.body.DrawRotation);
                int facing=shin.Dir<0?-1:1;
                actor.Knee.Upper=new(local.X*facing,local.Y);
                actor.Knee.Angle=Pose.Wrap((shin.body.DrawRotation-thigh.body.DrawRotation)*facing);
                if(!actor.Knee.Connected)return;
            }
            else if(IsSleeve(limb.type)){
                bool rightSide=limb.type is LimbType.RightArm or LimbType.RightForearm;
                var arm=rig.GetLimb(rightSide?LimbType.RightArm:LimbType.LeftArm);
                var fore=rig.GetLimb(rightSide?LimbType.RightForearm:LimbType.LeftForearm);
                if(arm==null||fore==null||!Visible(arm)||!Visible(fore)||!Original(arm)||!Original(fore)
                   ||arm.Dir!=fore.Dir||arm.Scale!=fore.Scale||arm.TextureScale!=fore.TextureScale)return;
                arm.body.UpdateDrawPosition();fore.body.UpdateDrawPosition();
                float unit=fore.Scale*fore.TextureScale;
                var diff=arm.body.DrawPosition-fore.body.DrawPosition;
                var p=Pose.Rotate(new Vector2(diff.X,-diff.Y)/unit,fore.body.DrawRotation);
                int facing=fore.Dir<0?-1:1;
                actor.Sleeve.Upper=new(p.X*facing,p.Y);
                actor.Sleeve.Angle=Pose.Wrap((fore.body.DrawRotation-arm.body.DrawRotation)*facing);
                if(!(actor.Sleeve.Upper.Length() is >10 and <65) || !(MathF.Abs(actor.Sleeve.Angle)<2.5f))return;
            }
            else if(upper)
            {
                var head=rig.GetLimb(LimbType.Head);
                actor.ShowHair=actor.Linked=false;
                if(head!=null&&Visible(head)&&Visible(torso)&&Original(head)&&Original(torso)&&
                   torso.Dir==head.Dir)
                {
                    torso.body.UpdateDrawPosition();
                    head.body.UpdateDrawPosition();
                    actor.Pose=Pose.FromDraw(torso.body.DrawPosition,head.body.DrawPosition,
                        torso.body.DrawRotation,head.body.DrawRotation,torso.Scale*torso.TextureScale,
                        head.Scale*head.TextureScale,dir) with { Ponytail=isNijika, NearTail=isNijika&&dir<0 };
                    actor.Linked=actor.Pose.Valid;
                    if(!actor.Linked&&limb.type==LimbType.Torso)return;
                    if(actor.Linked&&(isNijika||isSeika)){
                        float z=torso.ActiveSprite.Depth;
                        float Layer(LimbType type,float fallback)=>rig.GetLimb(type)?.ActiveSprite?.Depth??fallback;
                        float arm=Math.Min(Layer(LimbType.RightArm,z),Layer(LimbType.LeftArm,z));
                        float headDepth=head.ActiveSprite.Depth;
                        float leg=Math.Max(Layer(LimbType.RightLeg,z),Layer(LimbType.LeftLeg,z));
                        actor.SetTailDepth(z,arm,headDepth,leg);
                    }
                    actor.ShowHair=HairAllowed(actor.Linked,head.ActiveWearingItems.Any(BlocksHair));
                }
                if(!bob&&limb.type==LimbType.Torso&&actor.ShowHair)
                    actor.Hair.Advance(now,dir,c.InWater,v.X*dir,-v.Y,actor.Pose);
            }
            else
            {
                var waist=rig.GetLimb(LimbType.Waist);
                var right=rig.GetLimb(LimbType.RightThigh);
                var left=rig.GetLimb(LimbType.LeftThigh);
                if(waist==null||right==null||left==null||!Original(waist)||!Original(right)||!Original(left))return;
                if(limb.type==LimbType.Waist){
                    actor.ShowSkirt=Visible(left)&&Visible(right);
                    if(actor.ShowSkirt){
                        actor.SetSkirtDepths(torso.ActiveSprite.Depth,right.ActiveSprite.Depth,left.ActiveSprite.Depth);
                        waist.body.UpdateDrawPosition();
                        float w=-waist.body.DrawRotation;
                        float unit=waist.Scale*waist.TextureScale;
                        var hip=Pose.Rotate(new(-1.8f*dir,6.7f),w);
                        float KneeAngle(Limb thigh){
                            thigh.body.UpdateDrawPosition();
                            float a=-thigh.body.DrawRotation;
                            var d=thigh.body.DrawPosition-waist.body.DrawPosition;
                            var knee=new Vector2(d.X,-d.Y)+Pose.Rotate(new(-2.1f*dir,39.2f),a)*(thigh.Scale*thigh.TextureScale)-hip*unit;
                            float length=knee.Length()/unit;
                            return length is >45 and <115 ? MathF.Atan2(-knee.X,knee.Y) : a;
                        }
                        actor.Skirt.Advance(now,dir,c.InWater,v.X,v.Y,w,KneeAngle(right),KneeAngle(left));
                    }
                }
            }
            atlas.Load(Path.Combine(folder,bob?"RyoYamada":isSeika?"Seika":isNijika?"Nijika":isKita?"Kita":"Hitori"),bob,isSeika);
            actor.Cloth=atlas.skirt?.Texture;
            Sprite replacement;
            if(limb.type==LimbType.Head)
            {
                // A visible head can blink independently of torso visibility/pose.
                // When the dynamic hair is unavailable, retain the static silhouette.
                bool full=actor.Linked?actor.ShowHair:!limb.ActiveWearingItems.Any(BlocksHair);
                var face=bob&&limb.Dir<0 ? (full?atlas.left!:atlas.leftShort!)
                    : !full?atlas.shortFace! : actor.Linked?atlas.face!:atlas.Solo(src.FilePath.Value);
                var pose=actor.Face.Sample(now,c);
                face=face.WithEyes(pose,actor.Face.Mouth);
                face.Prepare(src,limb);
                replacement=face;
            }
            else
            {
                atlas.proxy!.Prepare(src,limb.type,actor);
                replacement=atlas.proxy;
            }
            SetSprite(limb,replacement);
            __state=src;busy=true;
        }
        catch(Exception ex){actor.Fail(now,ex);}
    }

    static void Finalizer(Limb __instance,Sprite? __state)
    {
        if(__state==null)return;
        try{SetSprite(__instance,__state);}
        finally{busy=false;}
    }
}

internal sealed class MotionSprite:Sprite
{
    LimbType part;
    Actor actor=null!;
    Surface? surface;
    Texture2D? fabric;
    public MotionSprite(string file):base(file,new Rectangle(0,0,512,256)){}
    internal static void CopyGeometry(Sprite src,Sprite dest)
    {
        dest.SourceRect=src.SourceRect;dest.Origin=src.Origin;dest.Depth=src.Depth;dest.size=src.size;
        dest.effects=src.effects;dest.rotation=src.rotation;
    }
    public void Prepare(Sprite src,LimbType kind,Actor state)
    {
        part=kind;actor=state;
        fabric=Paint.IsSleeve(kind)||state.Seika&&Paint.Pants(kind)?src.Texture:null;
        CopyGeometry(src,this);
    }
    public override void Draw(ISpriteBatch batch,Vector2 pos,Color color,Vector2 origin,
                              float rotate,Vector2 scale,SpriteEffects effect,float? depth)
    {
        float z=depth??Depth;
        int dir=(effect&SpriteEffects.FlipHorizontally)==0?1:-1;
        if(fabric!=null){
            var rect=SourceRect;
            if(actor.Seika&&Paint.Pants(part)){
                if(Paint.Shin(part)){
                    actor.Knee.Build(pos,rotate,scale.X,dir,color,z,part==LimbType.LeftLeg);
                    batch.Draw(fabric,actor.Knee.Mesh,z);
                    return;
                }
                rect.Height=Knee.Cut;
            }else if(part is LimbType.RightArm or LimbType.LeftArm){
                rect.Height=Sleeve.TopEnd;
            }else{
                int trim=Sleeve.BottomStart-rect.Y;
                rect.Y+=trim;rect.Height-=trim;origin.Y-=trim;
                actor.Sleeve.Build(pos,rotate,scale.X,dir,color,z,part==LimbType.LeftForearm,actor.ShortBob,actor.Kita||actor.Nijika||actor.Seika);
                batch.Draw(fabric,actor.Sleeve.Mesh,z);
            }
            batch.Draw(fabric,pos,rect,color,rotate,origin,scale,effect,z);
        }
        else if(part==LimbType.Torso)
        {
            base.Draw(batch,pos,color,origin,rotate,scale,effect,depth);
            if(!actor.Linked)return;
            try
            {
                surface??=new Surface();
                float hairDepth=z+(actor.Nijika||actor.Seika?actor.TailOffset:-.000012f);
                surface.Build(actor.Pose,actor.Hair,pos,scale.X,dir,color,z,!actor.ShortBob&&actor.ShowHair,actor.ShortBob||actor.Kita||actor.Nijika||actor.Seika,actor.Kita,hairDepth,actor.Seika);
                if(!actor.ShortBob&&actor.ShowHair)batch.Draw(Texture,surface.Ribbon,hairDepth);
                batch.Draw(Texture,surface.Collar,z-.000017f);
            }
            catch(Exception ex){actor.Fail(Timing.TotalTimeUnpaused,ex);}
        }
        else if(part==LimbType.Waist)
        {
            if(!actor.ShowSkirt)return;
            try{
                float front=actor.SkirtFront,back=actor.SkirtBack;
                actor.Skirt.Build(pos,scale.X,rotate,dir,color,front,back);
                batch.Draw(actor.Cloth!,actor.Skirt.Lining,back);
                batch.Draw(actor.Cloth!,actor.Skirt.FrontMesh,front);
            }catch(Exception ex){actor.Fail(Timing.TotalTimeUnpaused,ex);}
        }
        else batch.Draw(Texture,pos,new Rectangle(0,128,80,128),color,rotate,origin,scale,effect,z);
    }
}

