using Barotrauma;
using Barotrauma.Plugins;
using HarmonyLib;
using System.Xml.Linq;
using Tags = System.Collections.Immutable.ImmutableHashSet<Barotrauma.Identifier>;

namespace KessokuBanndoMotion;

internal static class Clothing
{
    internal sealed class Switch : BooleanSetting
    {
        internal Switch():base(new Identifier("clothing_whitelist_enabled"),false,"启用服装白名单")
        {
            ShowInUI=true;
            SyncMode=SettingSyncMode.NoSync;
            ToolTip="关闭时服装正常显示。启用后，仅显示勾选的服装。只影响本机看到的五人外观。";
        }
        internal void Stage(bool value){if(CanClientEdit)PendingValue=value;}
    }

    // The game restores settings before all external item prefabs are available.
    // Store stable IDs together, retaining selections for temporarily disabled mods.
    internal sealed class Selection : StringSetting
    {
        public Selection():base(new Identifier("clothing_whitelist"),"","显示的服装")
        {
            ShowInUI=false;
            SyncMode=SettingSyncMode.NoSync;
        }
        string? committedText,pendingText;
        HashSet<Identifier> committed=new(),pending=new();
        static HashSet<Identifier> Read(string value)=>value.Split(',',StringSplitOptions.TrimEntries|
            StringSplitOptions.RemoveEmptyEntries).Select(s=>new Identifier(s)).ToHashSet();
        internal bool Shows(Identifier id)
        {
            if(committedText!=Value){committed=Read(Value);committedText=Value;}
            return committed.Contains(id);
        }
        internal bool Checked(Identifier id)
        {
            if(pendingText!=PendingValue){pending=Read(PendingValue);pendingText=PendingValue;}
            return pending.Contains(id);
        }
        internal void Stage(IEnumerable<Identifier> ids,bool show)
        {
            if(!CanClientEdit)return;
            var next=Read(PendingValue);
            if(show)next.UnionWith(ids);else next.ExceptWith(ids);
            PendingValue=string.Join(",",next.Select(i=>i.Value).OrderBy(i=>i,StringComparer.OrdinalIgnoreCase));
        }
    }

    internal sealed record Entry(Identifier Id,string Label,string Group);
    static readonly Dictionary<Identifier,Entry> catalogue=new();
    internal static IEnumerable<Entry> Items=>catalogue.Values;
    internal static Switch Enabled {get;private set;}=new();
    internal static Selection List {get;private set;}=new();

    internal static void Register(Action<ISetting> register)
    {
        Enabled=new(); List=new();
        register(Enabled);
        register(List);
    }

    internal static string? Category(XElement config,Identifier id,IEnumerable<Identifier> tags)
    {
        bool inner=false,outer=false;
        foreach(var e in config.Elements()){
            if(!e.Name.LocalName.Equals("Wearable",StringComparison.OrdinalIgnoreCase))continue;
            // Some third-party pressure suits omit the vanilla diving tags.
            if(e.DescendantsAndSelf().Attributes().Any(a=>
                a.Name.LocalName.Equals("pressureprotection",StringComparison.OrdinalIgnoreCase)))return null;
            string slots=e.GetAttributeString("slots","");
            foreach(string s in slots.Split(new[]{',','+'},StringSplitOptions.TrimEntries)){
                if(s.Equals("InnerClothes",StringComparison.OrdinalIgnoreCase))inner=true;
                if(s.Equals("OuterClothes",StringComparison.OrdinalIgnoreCase))outer=true;
            }
        }
        if(!inner&&!outer)return null;
        if(tags.Any(t=>t.Value.ToLowerInvariant() is "diving" or "deepdiving" or "deepdivinglarge" or "divingsuit"
            or "divinggear_wearableindoors")||id.Value.Contains("divingsuit",StringComparison.OrdinalIgnoreCase))return null;
        if(outer)return "外套与护甲";
        string key=id.Value.ToLowerInvariant();
        if(key.StartsWith("captain"))return "船长";
        if(key.StartsWith("orangejumpsuit")||key.StartsWith("engineer"))return "工程师";
        if(key.StartsWith("bluejumpsuit")||key.StartsWith("mechanic"))return "机械维修工";
        if(key.StartsWith("doctorsuniform")||key.StartsWith("medic"))return "医疗";
        if(key.StartsWith("security"))return "安全官";
        if(key.StartsWith("commoner")||key.StartsWith("separatistcommoner"))return "平民";
        return "其他服装";
    }

    internal static void Add(XElement config,Identifier id,IEnumerable<Identifier> tags,Func<string> displayName)
    {
        var group=Category(config,id,tags);
        if(group==null)return;
        var label=displayName();
        catalogue[id]=new(id,string.IsNullOrWhiteSpace(label)?id.Value:label,group);
    }

    internal static void Discover()
    {
        Clear();
        foreach(var p in ItemPrefab.Prefabs){
            try{
                Add(p.ConfigElement,p.Identifier,p.Tags,()=>p.Name.Value);
            }catch(Exception ex){
                Plugin.Log?.AddWarning($"[KB] Leaving {p.Identifier} visible. {ex.Message}");
            }
        }
    }
    internal static void Clear(){catalogue.Clear();drawing=null;}
    internal static bool Allows(Identifier id)=>!Enabled.Value||!catalogue.ContainsKey(id)||List.Shows(id);
    static bool Visible(WearableSprite sprite)
    {
        var w=sprite.WearableComponent;
        if(w?.Item?.Prefab is not { } prefab||Allows(prefab.Identifier))return true;
        // A multi-component item may also have a separate hand or head sprite.
        var slots=w.AllowedSlots;
        for(int i=0;i<slots.Count;i++)
            if((slots[i]&(InvSlotType.InnerClothes|InvSlotType.OuterClothes))!=0)return false;
        return true;
    }

    internal static bool Owns(Tags? tags)
    {
#if KB_COMPAT
        return AppendHeads.Owns(tags);
#else
        return tags?.Contains(new Identifier("female"))==true &&
            tags.Any(t=>t.Value is "hitori" or "ryoyamada" or "kita" or "nijika" or "seika");
#endif
    }

    // Filter only during a band member's draw. Related limbs are consulted for
    // inherited visibility, sleeve seams, knees, skirts and head occlusion.
    [ThreadStatic] static Character? drawing;
    [HarmonyPatch(typeof(Limb),nameof(Limb.Draw))]
    internal static class DrawScope
    {
        [HarmonyPriority(Priority.First)]
        internal static void Prefix(Limb __instance,out Character? __state)
        {
            __state=drawing;
            var actor=__instance.character;
            drawing=Enabled.Value&&actor?.IsHuman==true&&Owns(actor.Info?.Head?.Preset?.TagSet)?actor:null;
        }
        internal static void Finalizer(Character? __state)=>drawing=__state;
    }
    [HarmonyPatch(typeof(Limb),nameof(Limb.ActiveWearingItems),MethodType.Getter)]
    internal static class Filter
    {
        static void Postfix(Limb __instance,ref IEnumerable<WearableSprite> __result)
        {
            if(drawing!=null && ReferenceEquals(drawing,__instance.character) && __instance.WearingItems.Count>0)
                __result=__result.Where(Visible);
        }
    }
}
