using Barotrauma;
using Microsoft.Xna.Framework;
using Section = KessokuBanndoMotion.HairSettings.Section;
using Option = KessokuBanndoMotion.HairSettings.Option;

namespace KessokuBanndoMotion;

// One instance per settings page. No references to old game windows are cached.
internal sealed partial class HairMenu
{
    internal sealed class Navigation
    {
        readonly HashSet<Section> expanded=new();
        internal bool Helmets { get; private set; }
        internal Navigation()
        {
            foreach(var tab in HairSettings.Sections.GroupBy(s=>s.Helmet))
                expanded.Add(tab.First());
        }
        internal bool Visible(Section section)=>section.Helmet==Helmets;
        internal bool Open(Section section)=>Visible(section)&&expanded.Contains(section);
        internal void Select(bool helmets)=>Helmets=helmets;
        internal void Toggle(Section section)
        {
            if(Visible(section)&&!expanded.Add(section))expanded.Remove(section);
        }
    }

    readonly Navigation nav=new();
    readonly GUIFrame content;
    readonly GUIButton hats,helmets,clothes,expressions;
    readonly List<GUIFrame> faceRows=new();
    bool facePage;
    readonly GUITextBlock hint;
    readonly GUIFrame hairActions;
    readonly List<(Section Section,GUIButton Header,GUIFrame[] Rows)> groups=new();

    internal static void Build(GUIFrame content)
    {
        try { _=new HairMenu(content); }
        catch(Exception e){
            // The stock list remains usable if a UI overhaul changes a widget.
            Plugin.Log?.AddWarning("[KessokuBanndo] Using basic settings. "+e.Message);
            content.ClearChildren();
            foreach(var item in FaceSettings.All)item.AddUI(content);
            Clothing.Enabled.AddUI(content);
            foreach(var section in HairSettings.Sections)
                foreach(var item in section.Items)item.AddUI(content);
        }
    }

    HairMenu(GUIFrame content)
    {
        this.content=content;
        new GUITextBlock(new RectTransform(new Vector2(1f,.075f),content.RectTransform),
            "发型、服装与表情",null,GUIStyle.SubHeadingFont,Alignment.Center){CanBeFocused=false};
        hint=new GUITextBlock(new RectTransform(new Vector2(1f,.055f),content.RectTransform),
            HairHint,null,GUIStyle.SmallFont,Alignment.Center)
            {CanBeFocused=false,AutoScaleHorizontal=true};

        var tabs=Row(.085f);
        GUIButton Tab(int index,string name,Action select){
            var button=Button(tabs,.24f,Anchor.CenterLeft,name,select);
            button.RectTransform.RelativeOffset=new Vector2(index*.253f,0);
            return button;
        }
        hats=Tab(0,"帽子",()=>Select(false));
        helmets=Tab(1,"头盔",()=>Select(true));
        clothes=Tab(2,"服装",()=>Select(null));
        expressions=Tab(3,"动态表情",()=>Select(null,true));
        BindCount(hats,TabCount(false));
        BindCount(helmets,TabCount(true));

        hairActions=Row(.075f);
        Batch(hairActions,Anchor.CenterLeft,"本页全选",true);
        Batch(hairActions,Anchor.Center,"本页清空",false);
        Batch(hairActions,Anchor.CenterRight,"本页默认",null);

        // Direct children of the game's GUIListBox reflow on Visible changes.
        // Never detach controls during a click or discard a pending checkbox.
        foreach(var section in HairSettings.Sections){
            var header=new GUIButton(new RectTransform(new Vector2(1f,.076f),content.RectTransform),
                section.Name,Alignment.CenterLeft,"GUIButtonSmall");
            header.OnClicked=(_,_)=>{nav.Toggle(section);Refresh();return true;};
            header.ToolTip="点击展开或收起。数字表示已勾选数和装备总数。";
            BindCount(header,HairCount(section.Name,section.Items,()=>nav.Open(section)));
            groups.Add((section,header,section.Items.Select(Checkbox).ToArray()));
        }
        BuildClothing();
        foreach(var option in FaceSettings.All){
            var row=Row(.082f);
            faceRows.Add(row);
            var box=new GUITickBox(new RectTransform(new Vector2(.95f,.92f),row.RectTransform,Anchor.CenterRight),option.Label){
                Selected=option.PendingValue,ToolTip=option.ToolTip!,
                OnSelected=t=>{option.Stage(t.Selected);return true;}
            };
            box.OnAddedToGUIUpdateList+=_=>box.SetSelected(option.PendingValue,false);
        }
        Refresh();
    }

    internal static GUITextBlock.TextGetterHandler TabCount(bool helmets)
        =>HairCount(helmets?"头盔":"帽子",HairSettings.Sections.Where(s=>s.Helmet==helmets).SelectMany(s=>s.Items).ToArray());
    GUIFrame Row(float height)=>new(new RectTransform(new Vector2(1f,height),content.RectTransform),null);

    static GUIButton Button(GUIFrame row,float width,Anchor anchor,string title,Action click)
    {
        var button=new GUIButton(new RectTransform(new Vector2(width,.9f),row.RectTransform,anchor),
            title,Alignment.Center,"GUIButtonSmall");
        button.TextBlock.AutoScaleHorizontal=true;
        button.OnClicked=(_,_)=>{click();return true;};
        return button;
    }

    void Batch(GUIFrame row,Anchor anchor,string title,bool? keep)
    {
        var b=Button(row,.32f,anchor,title,()=>HairSettings.StageCategory(nav.Helmets,keep));
        b.ToolTip=keep==null?"按发型白名单恢复本页默认值，包括收起的分组。":"对本页所有装备生效，包括收起的分组。";
    }

    // Nested tab buttons may be drawn without their own AddToGUIUpdateList callback.
    // Read pending values when the game draws the label, including after Revert.
    static void BindCount(GUIButton button,GUITextBlock.TextGetterHandler getter)
    {
        button.TextBlock.AutoScaleHorizontal=true;
        button.TextBlock.TextGetter=getter;
        button.Text=getter();
    }

    internal static GUITextBlock.TextGetterHandler HairCount(string title,Option[] items,Func<bool>? open=null)
        =>CountLabel(title,items,item=>item.PendingValue,open);

    internal static GUITextBlock.TextGetterHandler CountLabel<T>(string title,T[] items,Func<T,bool> selected,Func<bool>? expanded=null)
    {
        int previous=-1;
        bool? wasOpen=null;
        LocalizedString label=title;
        return ()=>{
            int count=0;
            foreach(var item in items)if(selected(item))count++;
            bool? open=expanded?.Invoke();
            if(previous==count&&open==wasOpen)return label;
            previous=count;
            wasOpen=open;
            string marker=open switch { true=>"  −  ",false=>"  +  ",null=>"" };
            label=$"{marker}{title}  {count}/{items.Length}";
            return label;
        };
    }

    GUIFrame Checkbox(Option option)
    {
        var row=Row(.068f);
        var box=new GUITickBox(new RectTransform(new Vector2(.92f,.92f),row.RectTransform,Anchor.CenterRight),option.Label){
            ToolTip=option.ToolTip!,
            Selected=option.PendingValue,
            OnSelected=tick=>{option.Stage(tick.Selected);return true;}
        };
        box.OnAddedToGUIUpdateList+=_=>{
            box.SetSelected(option.PendingValue,callOnSelected:false);
            box.Enabled=option.Editable;
        };
        return row;
    }

    const string HairHint="勾选后保留发型，取消则遵循装备规则。更改后请点击「应用」。";
    void Select(bool? showHelmets,bool showFace=false)
    {
        facePage=showFace;
        clothingPage=!showHelmets.HasValue&&!showFace;
        if(showHelmets.HasValue)nav.Select(showHelmets.Value);
        hint.Text=facePage?"仅影响本机看到的五人。悬停查看触发条件，更改后请点击「应用」。":
            clothingPage?"启用后仅显示勾选的服装。潜水服始终显示。请点击「应用」。":HairHint;
        Refresh();
    }
    void Refresh()
    {
        bool hairPage=!clothingPage&&!facePage;
        expressions.Selected=facePage;
        foreach(var row in faceRows)row.Visible=facePage;
        hats.Selected=hairPage&&!nav.Helmets;
        helmets.Selected=hairPage&&nav.Helmets;
        hairActions.Visible=hairPage;
        clothes.Selected=clothingPage;
        RefreshClothing();
        foreach(var (section,header,rows) in groups){
            header.Visible=hairPage&&nav.Visible(section);
            foreach(var row in rows)row.Visible=hairPage&&nav.Open(section);
        }
    }
}
