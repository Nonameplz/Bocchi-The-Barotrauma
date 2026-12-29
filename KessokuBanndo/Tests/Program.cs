using System.Runtime.Loader;
using System.Runtime.CompilerServices;
using System.Reflection;
using System.Xml.Linq;
using System.Collections.Immutable;
using KessokuBanndoMotion;
using HarmonyLib;
using Barotrauma;
using Barotrauma.Plugins;
using Microsoft.Xna.Framework;

class Checks
{
    static void Must(bool ok,string description)
    {
        if(!ok) throw new Exception(description);
    }
    static void Main(string[] args)
    {
        string game=args[0], mod=Path.GetFullPath("KessokuBanndo_Texture/Plugins");
        AssemblyLoadContext.Default.Resolving += (alc,n) => {
            string file=Path.Combine(n.Name=="KessokuBanndoMotion"?mod:game,n.Name+".dll");
            return File.Exists(file) ? alc.LoadFromAssemblyPath(file) : null;
        };
        var dll=Path.Combine(mod,"KessokuBanndoMotion.dll");
        _=new AssemblyDependencyResolver(dll);
        var assembly=AssemblyLoadContext.Default.LoadFromAssemblyPath(dll);
        Must(assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Any(a=>a.Key=="GameVersion" && a.Value=="1.15.41.0"),"GameVersion");
        Must(assembly.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company=="KessokuBanndo Motion","author");
        Console.WriteLine("PASS package metadata and dependency resolver");
        Engine(assembly);
        ValidateMotion(game,assembly,"KessokuBanndo_Texture/Config/HairWhitelist.txt");
    }

    internal static void ValidateMotion(string game,Assembly assembly,string whitelist)
    {
        TestHairList(whitelist);
        HeadgearChecks.Run(game);
        BlinkChecks.Run();
        RecordingBatch.Validate(assembly);
        Simulate();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void TestHairList(string path)
    {
        Must(Paint.HairListPath==Path.GetFullPath(path)&&File.Exists(Paint.HairListPath),"plugin config location");
        Paint.LoadHairList(Paint.HairListPath);
        var caps=Paint.ReadHairList(File.ReadLines(path)).ToArray();
        Must(caps.All(id=>!Paint.HairBlockedBy(id,false,true)),"whitelist");
        Must(Paint.ReadHairList(new[]{" # empty"," CaptainsCap1 # note","captainscap1",""}).Count==1,"comments/case");
        Identifier suit=new("unlisted_test_blocker");
        Must(Paint.HairBlockedBy(suit,true,false)&&Paint.HairBlockedBy(null,false,true)
            &&!Paint.HairBlockedBy(suit,false,false),"normal equipment");
        if(caps.Length>0)Must(new[]{caps[0],suit}.Any(id=>Paint.HairBlockedBy(id,false,true)),"combined equipment");
        Paint.LoadHairList(path+".missing");
        Must(Paint.HairBlockedBy(new Identifier("captainscap1"),false,true),"missing config fallback");
        Must(Paint.HairListPath==Path.GetFullPath(path)&&File.Exists(Paint.HairListPath),"plugin config location");
        Paint.LoadHairList(Paint.HairListPath);
        var defaults=Paint.ReadHairList(File.ReadLines(path));
        defaults.Add(new Identifier("customcap"));
        var entries=new List<ISetting>();
        HairSettings.Register(entries.Add,defaults);
        var options=entries.Cast<BooleanSetting>().ToDictionary(x=>x.Identifier);
        Must(options.Count==15 && options.Values.All(x=>x.ShowInUI&&x.SyncMode==SettingSyncMode.NoSync),"local settings");
        Must(HairSettings.Count(defaults)==defaults.Count&&options.Values.All(x=>x.Value==defaults.Contains(new Identifier(x.Identifier.Value["keephair_".Length..]))),"defaults and custom ID");
        var hat=options[new Identifier("keephair_baseballcap")];
        var helmet=options[new Identifier("keephair_ballistichelmet1")];
        CheckHairMenu(entries);
        void Pending(BooleanSetting setting,bool value)=>typeof(BooleanSetting).GetProperty("PendingValue")!.SetValue(setting,value);
        Pending(hat,!hat.DefaultValue);
        Must(hat.HasPendingChanges&&hat.DefaultValue!=Paint.HairBlockedBy(new("baseballcap"),false,true),"pending ignored");
        hat.Revert();
        Must(!hat.HasPendingChanges&&hat.Value==hat.DefaultValue,"cancel");
        Pending(hat,!hat.DefaultValue);hat.Apply();Pending(helmet,!helmet.DefaultValue);helmet.Apply();
        Must(Paint.HairBlockedBy(new("baseballcap"),false,true)==hat.DefaultValue&&Paint.HairBlockedBy(new("ballistichelmet1"),true,false)==helmet.DefaultValue,"apply");
        Must(HairSettings.Allows(new("customcap"),defaults)&&Paint.HairBlockedBy(new("ironhelmet"),false,true)!=defaults.Contains(new("ironhelmet")),"independent options");
        foreach(var setting in new[]{hat,helmet}){
            var xml=new XElement("Setting");
            Must(setting.ShouldSave(),"changed preference");setting.Save(xml);
            setting.ResetToDefault();Must(!setting.ShouldSave(),"default reset");
            setting.Load(xml);Must(setting.Value!=setting.DefaultValue,"restore");
        }
        HairSettings.Clear();
        Console.WriteLine("PASS 15 native hair settings, apply/cancel, XML persistence, reset and custom IDs");
        Console.WriteLine("PASS configured hats, mixed equipment, config parsing and fallback");
    }
    static void CheckHairMenu(List<ISetting> entries)
    {
        var page=new HairMenu.Navigation();
        var groups=HairSettings.Sections;
        Must(groups.Select(g=>g.Items.Length).SequenceEqual(new[]{2,3,4,3,3}) &&
            groups.SelectMany(g=>g.Items).SequenceEqual(entries),"all settings grouped once");
        var hats=groups.Where(g=>!g.Helmet).SelectMany(g=>g.Items).ToArray();
        var helmets=groups.Where(g=>g.Helmet).SelectMany(g=>g.Items).ToArray();
        var hatLabel=HairMenu.TabCount(false);
        var helmetLabel=HairMenu.TabCount(true);
        var groupLabel=HairMenu.HairCount("分组",groups[0].Items,()=>page.Open(groups[0]));
        var initial=hatLabel().Value;
        HairSettings.StageCategory(false,true);
        HairSettings.StageCategory(true,false);
        Must(hatLabel().Value=="帽子  9/9"&&helmetLabel().Value=="头盔  0/6","all hats, no helmets");
        hats[0].Stage(false);
        Must(hatLabel().Value=="帽子  8/9"&&helmetLabel().Value=="头盔  0/6","hat-only edit");
        foreach(var entry in entries)entry.Revert();
        Must(groupLabel().Value.Contains("−"),"expanded count");
        Must(hats.Length==9 && helmets.Length==6 && groups.Count(page.Visible)==3 &&
             groups.Single(page.Open).Items[0].Identifier==new Identifier("keephair_baseballcap"),"initial page");
        page.Toggle(groups[0]);page.Toggle(groups[2]);
        HairSettings.StageCategory(false,false);
        Must(hatLabel().Value=="帽子  0/9"&&groupLabel().Value=="  +  分组  0/2","collapsed cleared count");
        Must(hats.All(s=>!s.PendingValue && s.Value==s.DefaultValue) &&
            helmets.All(s=>!s.HasPendingChanges),"stage hats including collapsed sections");
        hats[0].Stage(true);
        page.Select(true);
        Must(groups.Count(page.Visible)==2 && groups.Single(page.Open)==groups[3],"helmet page");
        HairSettings.StageCategory(true,true);
        Must(hatLabel().Value=="帽子  1/9"&&helmetLabel().Value=="头盔  6/6","live tab counts");
        Must(helmets.All(s=>s.PendingValue && s.Value==s.DefaultValue) && hats.Count(s=>s.PendingValue)==1,
            "helmet selection does not alter hats");
        page.Toggle(groups[4]);page.Select(false);
        Must(groups.Single(page.Open)==groups[2] && hats[0].PendingValue,"restore expansion and edits");
        HairSettings.StageCategory(false,null);
        Must(hats.All(s=>!s.HasPendingChanges)&&helmets.All(s=>s.PendingValue),"defaults limited to current page");
        foreach(var entry in entries)entry.Revert();
        Must(entries.All(s=>!s.HasPendingChanges),"cancel across tabs");
        Must(hatLabel().Value==initial,"reverted tab count");
        HairSettings.StageCategory(true,true);
        foreach(var entry in entries)entry.Apply();
        Must(helmets.All(s=>s.Value)&&hats.All(s=>s.Value==s.DefaultValue),"apply all on one page");
        Must(helmetLabel().Value=="头盔  6/6","applied tab count");
        Console.WriteLine("PASS live hat and helmet totals, collapsed groups, revert and apply");
        HairSettings.StageCategory(true,null);
        Must(helmets.All(s=>s.Value&&s.PendingValue==s.DefaultValue),"page defaults remain pending");
        foreach(var entry in entries)entry.Apply();
        Must(entries.All(s=>!s.HasPendingChanges&&!s.ShouldSave()),"apply defaults");
        Console.WriteLine("PASS two tabs, five sections, staged edits, category actions, apply, cancel and defaults");
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Engine(Assembly dll)
    {
        Must(dll.GetTypes().Count(t=>typeof(IBarotraumaPlugin).IsAssignableFrom(t))==1,"entry");
        var paint=dll.GetType("KessokuBanndoMotion.Paint",true)!;
        var match=paint.GetMethod("Selected",BindingFlags.Static|BindingFlags.NonPublic)!;
        var heads=XDocument.Load("KessokuBanndo_Texture/Characters/Human.xml").Descendants("Head").ToArray();
        int hit=0;
        foreach(var head in heads) {
            var tags=head.Attribute("tags")!.Value.Split(',').Select(t=>new Identifier(t)).ToImmutableHashSet();
            if((bool)match.Invoke(null,new object[]{tags})!) hit++;
        }
        Must(hit==1 && heads.Length==37 && (string?)heads[33].Attribute("tags")=="head18,female,ryoyamada","Ryo selection");
        string[] ids={"hitori","ryoyamada","kita","nijika","seika"};
        Func<LimbType,string,bool>[] filters={Paint.HitoriFile,Paint.FileMatches,Paint.KitaFile,Paint.NijikaFile,Paint.SeikaFile};
        for(int i=0;i<ids.Length;i++){
            Must((string?)heads[32+i].Attribute("tags")==$"head{17+i},female,{ids[i]}","preset slot "+ids[i]);
            foreach(string id in ids.Append("")){
                Must(filters[i](LimbType.Head,$"female{id}_heads.png")==(id==ids[i]),"head atlas "+id);
                Must(filters[i](LimbType.Torso,$"female{id}.png")==(id==ids[i]),"body atlas "+id);
            }
        }
        var matchRect=paint.GetMethod("ValidRect",BindingFlags.Static|BindingFlags.NonPublic)!;
        var parts=XDocument.Load("KessokuBanndo_Texture/Ragdolls/HumanDefaultRagdoll.xml").Descendants("limb").ToArray();
        int chosen=0;
        foreach(var part in parts) {
            var v=part.Element("sprite")!.Attribute("SourceRect")!.Value.Split(',').Select(int.Parse).ToArray();
            var type=Enum.Parse<LimbType>(part.Attribute("Type")!.Value);
            if((bool)matchRect.Invoke(null,new object[]{type,new Rectangle(v[0],v[1],v[2],v[3])})!) chosen++;
        }
        Must(chosen==9 && parts.Length==15,"limb selection");
        Console.WriteLine("PASS 5 custom presets / 37, isolated atlas filters, 9/15 base limb rectangles");
        foreach(var t in dll.GetTypes())
        foreach(var method in t.GetMethods(BindingFlags.DeclaredOnly|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance))
            if(!method.ContainsGenericParameters) RuntimeHelpers.PrepareMethod(method.MethodHandle);
        var harmony=new Harmony("KessokuBanndoMotion.OfflineTest");
        try {
            harmony.PatchAll(dll);
            var targets=harmony.GetPatchedMethods().ToArray();
            Must(targets.Length==3 && targets.All(m=>m.DeclaringType==typeof(Limb)) &&
                targets.Any(m=>m.Name=="get_ActiveWearingItems") &&
                targets.Any(m=>m.Name=="Draw") && targets.Any(m=>m.Name=="CalculateDrawParameters"),"limb hooks");
            Console.WriteLine("PASS JIT and patch Limb.Draw and Limb.CalculateDrawParameters");
        } finally { harmony.UnpatchSelf(); }
        Must(!harmony.GetPatchedMethods().Any(),"unload");
        Console.WriteLine("PASS hook cleanup");
    }

    // Test the solid part of the pleated texture, excluding transparent margins.
    static bool Covers(Skirt cloth,Vector2 p,bool kita){
        var m=cloth.FrontMesh;
        for(int k=0;k<m.Length;k+=4){
            Vector2 At(int i)=>new(m[k+i].Position.X,m[k+i].Position.Y);
            static float Cross(Vector2 a,Vector2 b)=>a.X*b.Y-a.Y*b.X;
            for(int i=0;i<2;i++){
                Vector2 v=At(i==0?1:3)-At(0),w=At(i==0?3:2)-At(0),d=p-At(0);
                float area=Cross(v,w),b=Cross(d,w)/area,c=Cross(v,d)/area;
                if(b<-.0001f||c<-.0001f||b+c>1.0001f)continue;
                float x=i==0?b+c:b,y=8*(k/4+(i==0?c:b+c));
                if(y>=10&&y<=(kita?87:106)&&Math.Abs(x-.5f)<Math.Min(.40f,.212f+y*.0022f))return true;
            }
        }
        return false;
    }
    static void Simulate()
    {
        var neck=XDocument.Load("KessokuBanndo_Texture/Ragdolls/HumanDefaultRagdoll.xml").Descendants("joint")
            .Single(j=>j.Attribute("Limb1")?.Value=="0"&&j.Attribute("Limb2")?.Value=="1");
        Vector2 Anchor(string name){
            var v=neck.Attribute(name)!.Value.Split(',').Select(x=>float.Parse(x,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            return new(v[0],-v[1]);
        }
        var anchor1=Anchor("Limb1Anchor");var anchor2=Anchor("Limb2Anchor");
        foreach(int style in new[]{0,1,2,3,4,5}){
        bool kita=style==1,seika=style==4,nijika=style is 2 or 3,nearTail=style==3;
        var mesh=new Surface();
        foreach(int scenario in new[]{0,1,2,3,4}){
            var hair=new Hair();var skirt=new Skirt();
            var frames=new (Vector2 Root,float TipX,float Offset,float Flare)[300];
            for(int i=-90;i<300;i++){
                int n=i<0?(scenario==0?300+i:0):i;
                float time=n/60f;
                bool water=scenario==3;
                float run=scenario is 0 or 4?0:scenario==1?.54f:scenario==2?Math.Clamp((time-.5f)*4,0,1)*Math.Clamp((3-time)*10,0,1):.6f;
                float swing=run*MathF.Sin(time*(scenario==1?7:water?4:11));
                float t=water?1.18f:run*.12f,r=t+swing*.54f,l=t-swing*.54f;
                if(scenario==4){
                    float depth=Pose.Ease((time-.25f)/1.15f)*Pose.Ease((4.75f-time)/1.15f);
                    t=.38f*depth;
                    r=depth*(-1.51f+.29f*MathF.Sin(4*time));
                    l=depth*(-1.22f-.29f*MathF.Sin(4*time));
                }
                float h=scenario==0?.18f-.52f*MathF.Cos(2*MathF.PI*n/300):water?.58f+.09f*MathF.Sin(n/20f):
                    t*.72f+.055f*MathF.Sin(n/6f)*run;
                Vector2 head=Pose.Rotate(anchor1,t)-Pose.Rotate(anchor2,h);
                var p=Pose.FromDraw(Vector2.Zero,new(head.X*.5f,-head.Y*.5f),-t,-h,.5f,.25f,1);
                var flipped=Pose.FromDraw(Vector2.Zero,new(-head.X*.5f,-head.Y*.5f),t,h,.5f,.25f,-1);
                Must(flipped==p&&p.Valid,"mirrored head input");
                p=p with { Ponytail=nijika, NearTail=nearTail };
                double now=(i+90)/60.0;
                hair.Advance(now,1,water,run*5.7f,0,p);
                skirt.Advance(now,1,water,run*5.7f,0,t,r,l);
                var tip=hair.Nodes[8];
                hair.Advance(now,1,water,run*5.7f,0,p);
                Must(Vector2.Distance(tip,hair.Nodes[8])<.0001f,"repeated frame");
                if(i<0) continue;
                Must(Vector2.Distance(hair.Nodes[0],p.Root)<.001f,"head anchor");
                for(int j=1;j<=8;j++)Must(Math.Abs(Vector2.Distance(hair.Nodes[j-1],hair.Nodes[j])-p.Segment)<.001f,"segment length");
                skirt.Build(Pose.Rotate(new(-.7484f,53.3105f),t),1,t,1,Color.White,.1199f,.1301f);
                Vector2 hip=Pose.Rotate(new(-2.5484f,60.0105f),t);
                foreach(float angle in new[]{r,l})
                    for(int along=12;along<=(kita?44:64);along+=4)
                        for(int side=-11;side<=11;side+=11)
                            Must(Covers(skirt,hip+Pose.Rotate(new(side,along),angle),kita),
                                $"thigh coverage {scenario}/{n} at {along},{side}");
                Must(Math.Abs(skirt.Offset)<32&&Math.Abs(skirt.Flare)<16,"skirt bounds");
                mesh.Build(p,hair,Vector2.Zero,1,1,Color.White,.1f);
                for(int j=0;j<mesh.Ribbon.Length;j++){
                    var v=mesh.Ribbon[j];
                    Must(float.IsFinite(v.Position.X+v.Position.Y)&&v.TextureCoordinate.X is >=0 and <=1&&
                        v.TextureCoordinate.Y is >=0 and <=1,"vertices");
                    if(j>=4 && j%4<2) Must(mesh.Ribbon[j-2].Equals(v),"ribbon seam");
                }
                Vector2 XY(Vector3 v)=>new(v.X,v.Y);
                Must(Vector2.Distance(XY(mesh.Collar[0].Position),p.Skull(-7.1f,4.5f))<.0002f,"jaw");
                var rim=mesh.Collar[^1].Position;
                Must(Vector2.Distance(XY(rim),Pose.Rotate(new(2.8f,-62.33f),t))<.001f,"collar");
                mesh.Build(p,hair,Vector2.Zero,1,1,Color.White,.1f,true,true,kita,seika:seika);
                if(seika){
                    Must(Vector2.Distance(XY(mesh.Ribbon[0].Position),p.Root)<18,"Seika root inside cap");
                    for(int j=4;j<mesh.Ribbon.Length;j+=4)
                        Must(mesh.Ribbon[j].Equals(mesh.Ribbon[j-2])&&mesh.Ribbon[j+1].Equals(mesh.Ribbon[j-1]),"Seika hair seam");
                }
                Must(Vector2.Distance(XY(mesh.Collar[0].Position),p.Skull(-7.1f,4.5f))<.0002f,"Ryo jaw fixed");
                Must(Vector2.Distance(XY(mesh.Collar[^1].Position)-XY(rim),Pose.Rotate(new(0,kita||nijika||seika?5.6f:1.6f),t))<.001f,"Ryo collar drop");
                if(nijika){
                    var anchor=(XY(mesh.Ribbon[0].Position)+XY(mesh.Ribbon[1].Position))*.5f;
                    Must(Vector2.Distance(anchor,p.Skull(nearTail?-14:-24,-20))<.001f,"Nijika braid");
                    Must(mesh.Ribbon[0].TextureCoordinate.Y==4f/256 && mesh.Ribbon[^1].TextureCoordinate.Y==169f/256,"full ponytail");
                }
                if(kita){
                    Must(Vector2.Distance(XY(mesh.Ribbon[0].Position),p.Skull(-27.5f,-6))<.001f,"Kita scalp lock");
                    for(int j=4;j<mesh.Ribbon.Length;j+=4){
                        Must(mesh.Ribbon[j].Equals(mesh.Ribbon[j-2])&&mesh.Ribbon[j+1].Equals(mesh.Ribbon[j-1]),"Kita ribbon seam");
                        Must(Vector2.Distance(XY(mesh.Ribbon[j].Position),XY(mesh.Ribbon[j+1].Position))>18,"Kita hair width");
                    }
                    var end=(XY(mesh.Ribbon[^1].Position)+XY(mesh.Ribbon[^2].Position))*.5f;
                    Must(Vector2.Distance(end,p.Root) is >43 and <70,"Kita shoulder length");
                }
                if(style==5){
                    mesh.Build(p,hair,Vector2.Zero,1,1,Color.White,.1f);
                    Must(mesh.Collar[^1].Position==rim,"Hitori collar restored");
                }
                foreach(var layer in new[]{skirt.FrontMesh,skirt.Lining}){
                    for(int j=0;j<=Skirt.Rows;j++){
                        int k=j==0?0:j*4-2;
                        if(j>0&&j<Skirt.Rows)Must(layer[k].Equals(layer[k+2])&&layer[k+1].Equals(layer[k+3]),"skirt seam");
                        var a=XY(layer[k].Position);var b=XY(layer[k+1].Position);
                        Must(Vector2.Distance(a,b)>=(layer==skirt.FrontMesh?79.99f:75.99f),"skirt width");
                    }
                }
                frames[i]=(hair.Nodes[0],tip.X,skirt.Offset,skirt.Flare);
            }
            if(scenario==0){
                float displacement=Vector2.Distance(frames[0].Root,frames[150].Root);
                Must(nijika?displacement>20:displacement>16.8f&&displacement<17,"nod");
                Console.WriteLine($"PASS head tilt moves root {displacement:0.000} atlas units");
            }
            if(scenario==2){
                Console.WriteLine($"Sprint tip X: {frames[150].TipX:0.0}, brake {frames[195].TipX:0.0}, settled {frames[299].TipX:0.0}");
                Must(frames[150].TipX<-45&&frames[195].TipX>frames[150].TipX+15&&Math.Abs(frames[299].TipX+(nearTail?24:nijika?27:21))<10,"brake");
                Must(frames[150].Offset<-4 && frames[195].Offset>0 && Math.Abs(frames[299].Offset)<.01f,"skirt braking");
                Must(frames[150].Flare>3 && Math.Abs(frames[299].Flare)<.01f,"skirt flare recovery");
            }
        }
        foreach(var hz in new[]{24,30,60,120,144}){
            var cloth=new Skirt();
            for(int j=0;j<hz*3;j++)cloth.Advance((double)j/hz,1,false,5,0,0,.6f,-.6f);
            Must(cloth.Offset<-4&&cloth.Flare>4,"skirt drag");
            cloth.Advance(3,-1,false,-5,0,0,-.6f,.6f);
            Must(cloth.Offset==0&&cloth.Flare==0,"skirt turn reset");
            Hair h=new();Pose pose=new(new(0,-80),0,0,1);
            for(int j=0;j<hz*3;j++){
                h.Advance((double)j/hz,1,false,5,0,pose);
                Must(Vector2.Distance(h.Nodes[0],pose.Root)<.0001f,"high refresh root");
            }
            Must(h.Nodes[8].X<-45,"high refresh drag");
            h.Advance(3,-1,false,5,0,pose);
            Must(Math.Abs(h.Nodes[8].X-pose.Root.X)<.001,"turn reset");
            h.Advance(5,-1,false,0,0,pose);
            Must(Math.Abs(h.Nodes[8].X-pose.Root.X)<.001,"resume reset");
        }
        Console.WriteLine("PASS 1500 frames, crouch, tilt/run/stop/walk/swim, 24-144 Hz, fixed joints and UV seams");
        }
    }
}
