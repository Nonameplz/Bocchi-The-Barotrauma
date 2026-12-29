using Barotrauma;
using Barotrauma.Plugins;

namespace KessokuBanndoMotion;

internal static class HairSettings
{
    internal sealed class Option : BooleanSetting
    {
        internal Option(string id,string name,bool helmet,bool initial)
            : base(new Identifier("keephair_"+id),initial,name)
        {
            ShowInUI=true;
            SyncMode=SettingSyncMode.NoSync;
            ToolTip="勾选后保留发型，取消勾选时遵循装备原有规则。"
                +(helmet?"封闭头盔可能穿发。":"")+"\n"+id;
        }
        internal bool Editable=>CanClientEdit;
        internal void Stage(bool? keep)
        {
            if(CanClientEdit)PendingValue=keep??DefaultValue;
        }
    }

    internal sealed record Section(string Name,bool Helmet,Option[] Items);
    static readonly Dictionary<Identifier,Option> Options=new();
    internal static readonly List<Section> Sections=new();

    // Only stage edits. The game's Apply/Revert controls persistence across pages.
    internal static void StageCategory(bool helmet,bool? keep)
    {
        foreach(var section in Sections)
            if(section.Helmet==helmet)
                foreach(var option in section.Items)option.Stage(keep);
    }

    internal static void Register(Action<ISetting> register,HashSet<Identifier> defaults)
    {
        Clear();
        void Add(string title,bool helmet,params (string Id,string Name)[] entries)
        {
            var items=new List<Option>();
            foreach(var (id,name) in entries){
                Identifier key=new(id);
                var option=new Option(id,name,helmet,defaults.Contains(key));
                register(option);
                Options.Add(key,option);
                items.Add(option);
            }
            Sections.Add(new Section(title,helmet,items.ToArray()));
        }
        Add("日常帽",false,("baseballcap","棒球帽"),("devcap","古怪帽"));
        Add("船长帽",false,("captainscap1","老兵帽"),("captainscap2","叛逆者之帽"),("captainscap3","海军上将帽"));
        Add("分离派帽子",false,("captainsseparatistcap1","老兵帽子（分离派）"),
            ("captainsseparatistcap2","军阀帽子"),("piratecaptainhat","分离派舰长帽（带面巾）"),
            ("piratecaptainhat2","分离派舰长帽（无面巾）"));
        Add("防弹系列",true,("ballistichelmet1","防弹头盔"),("ballistichelmet2","炮手头盔"),("ballistichelmet3","防暴头盔"));
        Add("其他头盔",true,("chitinhelmet","几丁质头盔"),("ironhelmet","铁头盔"),("piratehelmet","分离派头盔"));
    }
    internal static bool Allows(Identifier id,HashSet<Identifier> defaults)=>
        Options.TryGetValue(id,out var option)?option.Value:defaults.Contains(id);
    internal static int Count(HashSet<Identifier> defaults)=>
        Options.Values.Count(s=>s.Value)+defaults.Count(id=>!Options.ContainsKey(id));
    internal static void Clear(){Options.Clear();Sections.Clear();}
}
