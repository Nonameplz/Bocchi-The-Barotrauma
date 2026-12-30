#if KB_COMPAT
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Reflection;
using System.Runtime.Loader;
using System.Xml.Linq;
using Barotrauma;
using HarmonyLib;
using KessokuBanndoMotion;

static class TestCompat
{
    static void Check(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static void Main(string[] args)
    {
        var dll=AssemblyLoadContext.Default.LoadFromAssemblyPath(args[1]);
        Test(args[0],dll);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Test(string game,Assembly dll)
    {
        var root=Path.Combine(game,"Content","Characters","Human");
        var human=XElement.Load(Path.Combine(root,"Human.xml"));
        var rig=XElement.Load(Path.Combine(root,"Ragdolls","HumanDefaultRagdoll.xml"));
        var heads=human.Element("Heads")!;
        CharacterInfoPrefab Make()=>new(null!,new ContentXElement(null,heads),human.Element("Vars")!,
            human.Element("MenuCategory")!,human.Element("Pronouns")!);
        var harmony=new Harmony("kb.compat.offline");
        try{
            harmony.PatchAll(dll);
            Check(harmony.GetPatchedMethods().Any(m=>m.Name=="FilterElements") &&
                  harmony.GetPatchedMethods().Any(m=>m.Name=="ReplaceVars"),"compat hooks");
            var vanilla=Make();
            AppendHeads.Install(vanilla,new ContentXElement(null,rig));
            Check(vanilla.Heads.Length==37,"vanilla count");
#if !KB_SERVER
            foreach(string hook in new[]{"ShowSpeechBubble","SetClientSpeaking"})
                Check(harmony.GetPatchedMethods().Any(m=>m.Name==hook),"expression hook "+hook);
            Check(!harmony.GetPatchedMethods().Any(m=>m.Name=="ReduceMatchingAfflictions"),"no treatment hook");
            ClothingChecks.Run(game,vanilla);
#endif
            Check(vanilla.ReplaceVars("Content/Characters/Human/Human_[GENDER].png",vanilla.Heads[32])
                .EndsWith("femalehitori.png"),"vanilla texture");
            AppendHeads.Unload();
            Check(vanilla.Heads.Length==32,"vanilla restore");

            heads.Add(new XElement("Head",new XAttribute("tags","head17,female,guest")),
                      new XElement("Head",new XAttribute("tags","head18,female,kita,guest")));
            human.Element("Vars")!.Add(new XElement("Var",new XAttribute("var","HG"),new XAttribute("tags","guest")));
            foreach(var a in rig.DescendantsAndSelf().Attributes().Where(a=>a.Name.LocalName.Equals("texture",StringComparison.OrdinalIgnoreCase)))
                a.Value=a.Value.Replace("Content/Characters/Human/Human_[GENDER]","Other/[GENDER][HG]");
            var other=Make();
            var original=other.Heads;
            var wrapper=new ContentXElement(null,rig);
            AppendHeads.Install(other,wrapper);
            AppendHeads.Install(other,wrapper);
            Check(other.Heads.Length==39 && other.Heads.Take(34).SequenceEqual(original),"order + idempotence");
#if !KB_SERVER
            DamageVoiceChecks.Run(harmony,human,other);
            NauseaVoiceChecks.Run(harmony,game,other);
#endif
            string[] ids={"hitori","ryoyamada","kita","nijika","seika"};
            var info=(CharacterInfo)RuntimeHelpers.GetUninitializedObject(typeof(CharacterInfo));
            var hair=new ContentXElement(null,XElement.Parse("<Wearable type='Hair' tags='female'><sprite name='foreign'/></Wearable>"));
            var exclusive=new ContentXElement(null,XElement.Parse("<Wearable type='Hair' tags='female,guest'><sprite name='guest'/></Wearable>"));
            var face=new ContentXElement(null,XElement.Parse("<Wearable type='FaceAttachment'><sprite name='face'/></Wearable>"));
            var empty=new ContentXElement(null,XElement.Parse("<EmptyWearable commonness='1'/>"));
            var choices=new[]{hair,exclusive,face,empty};
            var foreignHair=info.FilterElements(choices,original[33].TagSet,WearableType.Hair).ToArray();
            Check(foreignHair.SequenceEqual(new[]{hair,exclusive,empty}),"guest hair order");
            Check(info.FilterElements(choices,original[16].TagSet,WearableType.Hair)
                .SequenceEqual(new[]{hair,empty}),"vanilla hair order");
            // Limb.GetWearableSprite takes the first status overlay and requires its sprite.
            foreach(var type in new[]{WearableType.Herpes,WearableType.Husk}){
                var status=new ContentXElement(null,human.Descendants("Wearable")
                    .First(e=>string.Equals((string?)e.Attribute("type"),type.ToString(),StringComparison.OrdinalIgnoreCase)));
                foreach(var preset in other.Heads.Skip(34)){
                    var layer=info.FilterElements(new[]{status},preset.TagSet,type).First();
                    var sprite=layer.GetChildElement("sprite");
                    Check(ReferenceEquals(layer,status)&&sprite!=null,"missing status sprite "+type);
                    Check(info.FilterElements(new[]{status},preset.TagSet).Single()==status,"mixed status "+type);
                }
            }
            Console.WriteLine("PASS 5 presets x Herpes/Husk status sprites");
            foreach(string suffix in new[]{"","_heads","_mask","_heads_mask"}){
                string template="Other/[GENDER][HG]"+suffix+".png";
                Check(other.ReplaceVars(template,original[33])=="Other/femaleguest"+suffix+".png","other mod paths");
                for(int i=0;i<5;i++){
                    var head=other.Heads[34+i];
                    Check(head.MenuCategory==new Identifier("female"),"menu");
                    var file=other.ReplaceVars(template,head);
                    Check(File.Exists(file)&&Path.GetFileName(file)=="female"+ids[i]+suffix+".png","atlas "+file);
                    Check(other.ReplaceVars("Names/[GENDER].txt",head)=="Names/female.txt","names");
                    var hidden=info.FilterElements(choices,head.TagSet).ToArray();
                    Check(hidden.Length==3 && hidden.Last()==empty && hidden.All(x=>x.Name.LocalName=="EmptyWearable"),"foreign overlay");
                }
            }
            Check(info.FilterElements(choices,original[33].TagSet).First()==hair&&!AppendHeads.Owns(original[33].TagSet),"guest hair");
            var later=new CharacterInfo.HeadPreset(other,XElement.Parse("<Head tags='female,later'/>"));
            typeof(CharacterInfoPrefab).GetField("Heads")!.SetValue(other,other.Heads.Add(later));
            AppendHeads.Unload();
            Check(other.Heads.SequenceEqual(original.Add(later)),"preserve subsequent plugin");
            heads.Add(new XElement("Head",new XAttribute("tags","hitori,female,head17")));
            var duplicate=Make();
            try{AppendHeads.Install(duplicate,wrapper);throw new Exception("duplicate allowed");}
            catch(InvalidDataException){Check(duplicate.Heads.Length==35,"duplicate rollback");}
            rig.Descendants("sprite").First().SetAttributeValue("SourceRect","0,0,2,2");
            try{AppendHeads.Install(other,new ContentXElement(null,rig));throw new Exception("invalid rig accepted");}
            catch(InvalidDataException){Check(other.Heads.Length==35,"rig rollback");}
            Console.WriteLine("PASS "+dll.GetName().Name+" | 32+5, 34+5, 20 textures, attachments, duplicate/reload/unload, incompatible layout");
        }finally{AppendHeads.Unload();harmony.UnpatchSelf();}
        Check(!harmony.GetPatchedMethods().Any(),"cleanup");
#if !KB_SERVER
        Checks.ValidateMotion(game,dll,Path.GetFullPath("KessokuBanndo_Compat/Config/HairWhitelist.txt"));
#endif
    }
}
#endif
