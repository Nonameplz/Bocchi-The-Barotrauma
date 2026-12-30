#if KB_COMPAT && !KB_SERVER
using Barotrauma;
using Barotrauma.Items.Components;
using Barotrauma.Plugins;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using KessokuBanndoMotion;
using Clothing=KessokuBanndoMotion.Clothing;

static class ClothingChecks
{
    static void Check(bool pass,string name){if(!pass)throw new Exception(name);}
    static T Blank<T>() where T:class=>(T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    static void Field(object instance,string field,object value)
    {
        for(Type? type=instance.GetType();type!=null;type=type.BaseType){
            var info=type.GetField(field,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly);
            if(info!=null){info.SetValue(instance,value);return;}
        }
        throw new MissingFieldException(field);
    }

    static WearableSprite Layer(string id,InvSlotType slot,bool hide)
    {
        var prefab=Blank<ItemPrefab>(); Field(prefab,"Identifier",new Identifier(id));
        var item=Blank<Item>();Field(item,"Prefab",prefab);
        var wearable=Blank<Wearable>();Field(wearable,"item",item);
        Field(wearable,"allowedSlots",new List<InvSlotType>{InvSlotType.Any,slot});
        var sprite=Blank<WearableSprite>();Field(sprite,"_wearableComponent",wearable);
        Field(sprite,"<IsActive>k__BackingField",true);
        Field(sprite,"<HideLimb>k__BackingField",hide);
        return sprite;
    }
    internal static Character MockHuman(CharacterInfo.HeadPreset head)
    {
        var actor=Blank<Character>();
        var p=Blank<CharacterParams>();
        Field(p,"<SpeciesName>k__BackingField",new Identifier("human"));
        Field(actor,"Params",p);
        var info=Blank<CharacterInfo>();
        Field(info,"head",new CharacterInfo.HeadInfo(info,head));
        Field(actor,"info",info);
        return actor;
    }
    static Limb Mock(CharacterInfo.HeadPreset head,WearableSprite[] sprites)
    {
        var limb=Blank<Limb>();
        Field(limb,"character",MockHuman(head));
        Field(limb,"WearingItems",sprites.ToList());
        return limb;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WearableSprite[] Read(Limb limb)=>limb.ActiveWearingItems.ToArray();

    internal static void Run(string game,CharacterInfoPrefab humans)
    {
        var settings=new List<ISetting>();
        Clothing.Register(settings.Add);
        var toggle=Clothing.Enabled;
        var list=Clothing.List;
        Check(settings.Count==2&&!toggle.Value&&settings.All(s=>s.SyncMode==SettingSyncMode.NoSync),"client defaults");
        var doc=XDocument.Load(Path.Combine(game,"Content/ContentPackages/Vanilla.xml"));
        foreach(var path in doc.Root!.Elements("Item").Select(e=>(string)e.Attribute("file")!).Distinct()){
            var items=XDocument.Load(Path.Combine(game,path));
            foreach(var item in items.Root!.DescendantsAndSelf().Where(e=>e.Name.LocalName.Equals("Item",StringComparison.OrdinalIgnoreCase))){
                string id=item.GetAttributeString("identifier","");
                var tags=item.GetAttributeString("tags","").Split(',').Select(s=>new Identifier(s));
                Clothing.Add(item,new Identifier(id),tags,()=>id);
            }
        }
        var ids=Clothing.Items.Select(i=>i.Id).ToHashSet();
        var label=HairMenu.CountLabel("服装",ids.ToArray(),list.Checked);
        Check(label().Value=="服装  0/57","initial clothing total");
        list.Stage(ids,true);
        Check(label().Value=="服装  57/57","all clothing");
        list.Stage(new[]{ids.First()},false);
        Check(label().Value=="服装  56/57","one unchecked");
        list.Revert();
        Check(label().Value=="服装  0/57","cancel clothing");
        Console.WriteLine("PASS live clothing totals, bulk, single and revert");
        Check(ids.Count==57&&Clothing.Items.Count(i=>i.Group=="外套与护甲")==5,"52 inner and 5 outer garments");
        foreach(string id in new[]{"divingsuit","abyssdivingsuit","combatdivingsuit","respawndivingsuit",
            "brokendivingsuit","clownexosuit","pucs","exosuit"})
            Check(!ids.Contains(new(id))&&Clothing.IsDivingSuit(new(id)),"protected suit "+id);
        Clothing.Add(XElement.Parse("<Item><Wearable slots='OuterClothes'><StatusEffect PressureProtection='4000'/></Wearable></Item>"),
            new("external_suit"),Array.Empty<Identifier>(),()=>"suit");
        Check(Clothing.IsDivingSuit(new("external_suit"))&&!Clothing.Items.Any(e=>e.Id==new Identifier("external_suit")),
            "untagged pressure suit");
        Check(!Clothing.IsDivingSuit(new("divingmask"))&&!Clothing.IsDivingSuit(new("bodyarmor")),"mask and armor");
        Clothing.Add(XElement.Parse("<Item><Wearable slots='OuterClothes' PressureProtection='0'/></Item>"),
            new("dive_vest"),new[]{new Identifier("diving")},()=>"vest");
        Check(!Clothing.IsDivingSuit(new("dive_vest")),"generic diving tag without pressure protection");
        Check(ids.Contains(new("orangejumpsuit1"))&&ids.Contains(new("bodyarmor"))&&!ids.Contains(new("baseballcap"))&&!ids.Contains(new("divingsuit")),"vanilla slot detection");
        var custom=new Identifier("external_coat");
        Clothing.Add(XElement.Parse("<Item><wearable slots='Any, OuterClothes+RightHand'/></Item>"),custom,Array.Empty<Identifier>(),()=>"coat");
        var uniform=Layer("orangejumpsuit1",InvSlotType.InnerClothes,true);
        var armor=Layer("bodyarmor",InvSlotType.OuterClothes,false);
        var cap=Layer("baseballcap",InvSlotType.Head,false);
        var suit=Layer("divingsuit",InvSlotType.OuterClothes,true);
        var wearer=Blank<Character>();
        Check(!Clothing.WearingDivingSuit(wearer),"no inventory");
        var inventory=Blank<CharacterInventory>();
        Field(wearer,"<Inventory>k__BackingField",inventory);
        var slots=new Dictionary<InvSlotType,List<Inventory.ItemSlot>>();
        Field(inventory,"slotsByType",slots);
        var pocket=Blank<Inventory.ItemSlot>();
        Field(pocket,"items",new List<Item>{suit.WearableComponent!.Item});
        slots[InvSlotType.Any]=new(){pocket};
        Check(!Clothing.WearingDivingSuit(wearer),"carried suit");
        slots[InvSlotType.OuterClothes]=new(){pocket};
        Check(Clothing.WearingDivingSuit(wearer),"equipped suit");
        Field(pocket,"items",new List<Item>{armor.WearableComponent!.Item});
        Check(!Clothing.WearingDivingSuit(wearer),"replaced by armor");
        Console.WriteLine("PASS 8 diving suits, mod pressure suit, mask, armor, carried vs worn");
        var coat=Layer("external_coat",InvSlotType.OuterClothes,true);
        var all=new[]{uniform,armor,cap,coat};
        var guest=Mock(humans.Heads[0],all);
        var band=Mock(humans.Heads[32],all);
        toggle.Stage(true);list.Stage(new[]{new Identifier("bodyarmor")},true);
        Check(Clothing.Allows(custom)&&toggle.HasPendingChanges&&list.HasPendingChanges,"staging");
        toggle.Revert();list.Revert();
        Check(!toggle.PendingValue&&!list.Checked(new("bodyarmor")),"cancel");
        toggle.Stage(true);toggle.Apply();
        list.Stage(new[]{new Identifier("bodyarmor"),new Identifier("absent_mod")},true);
        list.Apply();
        Check(!Clothing.Allows(custom)&&Clothing.Allows(new("unknown")),"mod discovery");
        foreach(var head in humans.Heads.Skip(32)){
            var limb=Mock(head,all);
            Clothing.DrawScope.Prefix(limb,out var prev);
            try{
                var visible=Read(limb);
                Check(visible.SequenceEqual(new[]{armor,cap})&&!visible.Any(w=>w.HideLimb),"no missing body or cap");
                Check(Read(guest).SequenceEqual(all),"other character");
                Clothing.DrawScope.Prefix(guest,out var nested);
                try{Check(Read(guest).SequenceEqual(all),"nested guest");}
                finally{Clothing.DrawScope.Finalizer(nested);}
                Check(Read(limb).Length==2,"nested restore");
                limb.WearingItems.Add(suit);
                Check(Read(limb).Last()==suit&&Read(limb).Last().HideLimb,"visible suit still hides body");
                limb.WearingItems.Remove(suit);
            }finally{Clothing.DrawScope.Finalizer(prev);}
            Check(Read(limb).SequenceEqual(all)&&limb.WearingItems.SequenceEqual(all),"actual equipment preserved");
        }
        list.Stage(ids,false);list.Apply();
        Check(list.Shows(new("absent_mod"))&&!list.Shows(new("bodyarmor")),"preserve disabled mod");
        Clothing.DrawScope.Prefix(band,out var previous);
        try{Check(Read(band).SequenceEqual(new[]{cap}),"hide both layers, preserve headgear");}
        finally{Clothing.DrawScope.Finalizer(previous);}
        list.Stage(ids,true);list.Apply();
        var xml=new XElement("Setting");list.Save(xml);list.ResetToDefault();list.Load(xml);
        Check(ids.All(list.Shows)&&list.Shows(new("absent_mod")),"whitelist save/load");
        toggle.ResetToDefault();list.ResetToDefault();
        Clothing.DrawScope.Prefix(band,out var saved);
        try{Check(Read(band).SequenceEqual(all),"disabled whitelist");}
        finally{Clothing.DrawScope.Finalizer(saved);}
        Clothing.Clear();
        Console.WriteLine($"PASS {ids.Count} vanilla clothing IDs, mod coat, filtered layers on five heads, nesting, vanilla isolation, XML and reset");
    }
}
#endif
