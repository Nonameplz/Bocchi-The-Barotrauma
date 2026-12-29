using Barotrauma;
using Microsoft.Xna.Framework;

namespace KessokuBanndoMotion;

internal sealed partial class HairMenu
{
    bool clothingPage;
    readonly List<GUIFrame> clothingControls=new();
    readonly List<(GUIButton Header,GUIFrame[] Rows)> clothingGroups=new();
    readonly HashSet<GUIButton> expandedClothing=new();

    void BuildClothing()
    {
        var toggle=Row(.075f);
        clothingControls.Add(toggle);
        var active=Clothing.Enabled;
        var selected=Clothing.List;
        var enabled=new GUITickBox(new RectTransform(new Vector2(.98f,.9f),toggle.RectTransform,Anchor.CenterRight),active.Label){
            Selected=active.PendingValue,ToolTip=active.ToolTip!,
            OnSelected=t=>{active.Stage(t.Selected);return true;}
        };
        enabled.OnAddedToGUIUpdateList+=_=>enabled.SetSelected(active.PendingValue,false);
        var actions=Row(.075f);
        clothingControls.Add(actions);
        var all=Clothing.Items.Select(item=>item.Id).ToArray();
        int lastCount=-1;
        clothes.OnAddedToGUIUpdateList+=_=>{
            int count=0;
            foreach(var id in all)if(selected.Checked(id))count++;
            if(count==lastCount)return;
            lastCount=count;
            clothes.Text=$"服装    {count}/{all.Length}";
        };
        Button(actions,.32f,Anchor.CenterLeft,"全选",()=>selected.Stage(all,true)).ToolTip="勾选所有已加载的服装。";
        Button(actions,.32f,Anchor.Center,"清空",()=>selected.Stage(all,false)).ToolTip="取消勾选所有已加载的服装。";
        Button(actions,.32f,Anchor.CenterRight,"本页默认",()=>{
            active.Stage(false);
            selected.Stage(all,false);
        }).ToolTip="关闭白名单，清空当前服装的勾选。应用后恢复正常显示。";

        var catalogue=Clothing.Items.GroupBy(item=>item.Group).OrderBy(g=>g.Key=="工程师"?0:1).ThenBy(g=>g.Key);
        foreach(var group in catalogue){
            var entries=group.OrderBy(item=>item.Label).ThenBy(item=>item.Id.Value).ToArray();
            var header=new GUIButton(new RectTransform(new Vector2(1f,.076f),content.RectTransform),
                group.Key,Alignment.CenterLeft,"GUIButtonSmall");
            header.OnClicked=(_,_)=>{
                if(!expandedClothing.Add(header))expandedClothing.Remove(header);
                RefreshClothing();
                return true;
            };
            int last=-1;
            bool wasOpen=false;
            header.OnAddedToGUIUpdateList+=_=>{
                int count=0;
                foreach(var item in entries)if(selected.Checked(item.Id))count++;
                bool open=expandedClothing.Contains(header);
                if(last==count&&wasOpen==open)return;
                last=count;
                wasOpen=open;
                header.Text=$"  {(open?"−":"+")}  {group.Key}    {count}/{entries.Length}";
            };
            if(clothingGroups.Count==0)expandedClothing.Add(header);
            var rows=new List<GUIFrame>();
            foreach(var item in entries){
                var row=Row(.068f);
                rows.Add(row);
                var box=new GUITickBox(new RectTransform(new Vector2(.92f,.92f),row.RectTransform,Anchor.CenterRight),item.Label){
                    ToolTip=item.Label+"\n"+item.Id.Value+"\n勾选后允许显示这件服装。",
                    Selected=selected.Checked(item.Id),
                    OnSelected=t=>{selected.Stage(new[]{item.Id},t.Selected);return true;}
                };
                box.OnAddedToGUIUpdateList+=_=>box.SetSelected(selected.Checked(item.Id),false);
            }
            clothingGroups.Add((header,rows.ToArray()));
        }
    }

    void RefreshClothing()
    {
        foreach(var row in clothingControls)row.Visible=clothingPage;
        foreach(var (header,rows) in clothingGroups){
            header.Visible=clothingPage;
            bool open=clothingPage&&expandedClothing.Contains(header);
            foreach(var row in rows)row.Visible=open;
        }
    }
}
