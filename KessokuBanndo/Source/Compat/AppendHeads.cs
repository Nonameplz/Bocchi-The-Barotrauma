#if KB_COMPAT
using Barotrauma;
using Barotrauma.Plugins;
using HarmonyLib;
using System.Collections.Immutable;
using System.Xml.Linq;
using System.Reflection;
using Tags = System.Collections.Immutable.ImmutableHashSet<Barotrauma.Identifier>;
using Head = Barotrauma.CharacterInfo.HeadPreset;

namespace KessokuBanndoMotion;

#if KB_SERVER
public sealed class ServerPlugin : IBarotraumaPlugin
{
    public void Init() => PluginServiceProvider.GetService<IHarmonyProvider>().PatchAll();
    public void OnContentLoaded() => AppendHeads.Load(PluginServiceProvider.GetService<IDebugConsole>());
    public void Dispose() => AppendHeads.Unload();
}
#endif

// This variant registers no Character content file. Only extend the active
// human prefab, after content selection and before character creation.
internal sealed class AppendHeads
{
    static readonly FieldInfo Field = typeof(CharacterInfoPrefab).GetField(nameof(CharacterInfoPrefab.Heads))!;
    static AppendHeads? current;
    readonly CharacterInfoPrefab prefab;
    readonly Dictionary<Tags,Dictionary<string,string>> routes = new(ReferenceEqualityComparer.Instance);
    readonly ImmutableArray<Head> added;

    internal static bool Owns(Tags? tags) => tags != null && current?.routes.ContainsKey(tags)==true;

    internal static bool Load(IDebugConsole? log)
    {
        try {
            var human = CharacterPrefab.HumanPrefab ?? throw new InvalidDataException("No active Human.");
            var config = human.ConfigElement;
            var rig = RagdollParams.GetDefaultRagdollParams<HumanRagdollParams>(
                CharacterPrefab.HumanSpeciesName,(XElement)config,config.ContentPackage);
            Install(human.CharacterInfoPrefab,rig.MainElement);
            log?.NewMessage($"[KB Compat] Added 5 presets. Human now has {human.CharacterInfoPrefab.Heads.Length} presets.");
            return true;
        } catch(Exception e) {
            log?.AddWarning("[KB Compat] Cannot append presets. "+e.Message);
            return false;
        }
    }

    internal static void Install(CharacterInfoPrefab target,ContentXElement rig)
    {
        if (current?.prefab==target && current.added.All(target.Heads.Contains)) return;
        Unload();
        var patch = new AppendHeads(target,rig);
        Field.SetValue(target,target.Heads.AddRange(patch.added));
        current=patch;
    }

    internal static void Unload()
    {
        if (current is not { } patch) return;
        // Leave additions from later plugins intact, including equal-looking tags.
        var heads=patch.prefab.Heads.Where(h=>!patch.added.Contains(h)).ToImmutableArray();
        Field.SetValue(patch.prefab,heads);
        current=null;
    }

    AppendHeads(CharacterInfoPrefab target,ContentXElement rig)
    {
        prefab=target;
        if(!target.VarTags.TryGetValue(target.MenuCategoryVar,out var categories)
            || !categories.Contains(new Identifier("female")))
            throw new InvalidDataException("Expected a female menu category.");
        var root=Directory.GetParent(typeof(AppendHeads).Assembly.Location)!.Parent!.FullName;
        var spec=XElement.Load(Path.Combine(root,"Config","Profiles.xml"));
        var patterns=ReadPatterns(rig,spec);
        added=spec.Elements("Head").Select(e=>new Head(target,e)).ToImmutableArray();
        if(added.Length!=5) throw new InvalidDataException("Invalid band profiles.");
        foreach(var h in added){
            if(target.Heads.Any(other=>other.TagSet.SetEquals(h.TagSet)))
                throw new InvalidDataException("Matching preset already exists. Disable the standalone pack.");
            var id=h.TagSet.Single(t=>t.Value is "hitori" or "ryoyamada" or "kita" or "nijika" or "seika");
            var map=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var (path,suffix) in patterns){
                string file=Path.Combine(root,"Textures","female"+id.Value+suffix+".png");
                if(!File.Exists(file))throw new FileNotFoundException("Missing "+file);
                map.Add(path,file);
            }
            routes.Add(h.TagSet,map);
        }
    }

    static Dictionary<string,string> ReadPatterns(ContentXElement rig,XElement spec)
    {
        var patterns=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        void Add(ContentXElement element,string suffix){
            // Package-less XML (including offline fixtures) has no mod directory to resolve.
            string? path=element.ContentPackage==null ? element.GetAttributeString("texture","")
                : element.GetAttributeContentPath("texture")?.Value;
            if(string.IsNullOrWhiteSpace(path))throw new InvalidDataException("Missing sprite path for "+suffix);
            if(patterns.TryGetValue(path,out var previous)&&previous!=suffix)
                throw new InvalidDataException("Shared head and body atlas is unsupported.");
            patterns[path]=suffix;
        }
        var limbs=rig.GetChildElements("limb").ToDictionary(e=>e.GetAttributeString("type",""),StringComparer.OrdinalIgnoreCase);
        if(limbs.Count!=15||spec.Elements("Limb").Count()!=15)
            throw new InvalidDataException("Expected the standard 15-limb human layout.");
        foreach(var part in spec.Elements("Limb")){
            var type=(string)part.Attribute("type")!;
            var limb=limbs[type];
            var sprite=limb.GetChildElement("sprite") ?? throw new InvalidDataException("Missing sprite for "+type);
            if(sprite.GetAttributeString("sourcerect","").Replace(" ","")!=(string?)part.Attribute("rect"))
                throw new InvalidDataException("Incompatible sprite rectangle for "+type);
            var suffix=type=="Head"?"_heads":"";
            Add(string.IsNullOrWhiteSpace(sprite.GetAttributeString("texture",""))?rig:sprite,suffix);
            var mask=limb.GetChildElement("tintmask");
            if(mask!=null&&!string.IsNullOrWhiteSpace(mask.GetAttributeString("texture","")))Add(mask,suffix+"_mask");
        }
        return patterns;
    }

    [HarmonyPatch(typeof(CharacterInfoPrefab),nameof(CharacterInfoPrefab.ReplaceVars),typeof(string),typeof(Tags))]
    static class Textures
    {
        static bool Prefix(CharacterInfoPrefab __instance,string __0,Tags __1,ref string __result)
        {
            if(current is { } patch && patch.prefab==__instance && __0!=null &&
                patch.routes.TryGetValue(__1,out var map) && map.TryGetValue(__0,out var file)){
                __result=file;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(CharacterInfo),nameof(CharacterInfo.FilterElements))]
    static class Attachments
    {
        static void Postfix(Tags __1,ref IEnumerable<ContentXElement> __result)
        {
            // Keep the indices and the game's EmptyWearable for random selection.
            // Limb.GetWearableSprite requires real sprites for Herpes and Husk.
            if(__result!=null && Owns(__1))__result=__result.Select(w=>
                w.Name.LocalName.Equals("Wearable",StringComparison.OrdinalIgnoreCase)
                    && Enum.TryParse<WearableType>(w.GetAttributeString("type",""),true,out var type)
                    && type is WearableType.Hair or WearableType.Beard or WearableType.Moustache or WearableType.FaceAttachment
                    ? new ContentXElement(null,new XElement("EmptyWearable",w.GetAttributeString("type",""),
                        new XAttribute("commonness",0))) : w);
        }
    }
}
#endif
