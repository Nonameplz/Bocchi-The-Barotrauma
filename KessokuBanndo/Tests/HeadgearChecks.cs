using System.Xml.Linq;
using Microsoft.Xna.Framework;
using Barotrauma;
using KessokuBanndoMotion;

static class HeadgearChecks
{
    static void Check(bool pass,string reason){if(!pass)throw new Exception(reason);}

    internal static void Run(string game)
    {
        var manifest=XDocument.Load(Path.Combine(game,"Content/ContentPackages/Vanilla.xml"));
        var ids=new HashSet<string>();
        int checks=0,crowns=0;
        foreach(string path in manifest.Root!.Elements("Item").Select(e=>(string)e.Attribute("file")!).Distinct()){
            var doc=XDocument.Load(Path.Combine(game,path));
            foreach(var item in doc.Root!.DescendantsAndSelf("Item")){
                string? id=(string?)item.Attribute("identifier");
                if(id==null)continue;
                foreach(var sprite in item.Elements("Wearable").Elements("sprite")){
                    if((string?)sprite.Attribute("limb")!="Head" || sprite.Attribute("sourcerect")==null)continue;
                    var rect=((string)sprite.Attribute("sourcerect")!).Split(',').Select(int.Parse).ToArray();
                    var source=new Rectangle(rect[0],rect[1],rect[2],rect[3]);
                    string? texture=(string?)sprite.Attribute("texture");
                    var layer=Headgear.Match(new(id),texture,source);
                    if(layer==null)continue;
                    Check(ids.Add(id),"duplicate head layer "+id);
                    if(layer.Crown)crowns++;
                    Check(layer.Crown==(id is not ("headset" or "electriciansgoggles" or "piratebandana")),"tuft "+id);
                    Check((bool?)sprite.Attribute("inheritscale")==true && (bool?)sprite.Attribute("ignorelimbscale")==true,"scale rules "+id);
                    Check(Headgear.Match(new(id),"other.png",source)==null &&
                          Headgear.Match(new(id),texture,Rectangle.Empty)==null &&
                          Headgear.Match(new("unknown"),texture,source)==null,"fallback "+id);
                    float scale=(float)sprite.Attribute("scale")!;
                    foreach(var head in Enum.GetValues<HeadProfile>())
                    foreach(bool left in new[]{false,true})
                    foreach(float angle in new[]{-.7f,0,.85f})
                    foreach(float size in new[]{.45f,.5f,.7f}){
                        var fit=layer.Fits[(int)head];
                        float rotation=angle-MathHelper.ToRadians((float?)sprite.Attribute("rotation")??0)*(left?-1:1);
                        var result=(Color.Red,Vector2.Zero,rotation,scale*size,.123f);
                        Headgear.Align(layer,head,left,scale,ref result);
                        Check(result.Item1==Color.Red && result.Item3==rotation && result.Item5==.123f,"tint, rotation, depth");
                        var anchor=left?new Vector2(source.Width,0):Vector2.Zero;
                        var actual=Pose.Rotate((anchor-result.Item2)*result.Item4,result.Item3);
                        var expected=Pose.Rotate(new Vector2((fit.X-64)*(left?-1:1),fit.Y-64)*(.5f*size),rotation);
                        Check(Vector2.Distance(actual,expected)<.0001f && Math.Abs(result.Item4-fit.Pixels*.5f*size)<.0001f,"placement "+id);
                        if(id=="baseballcap"){
                            float eye=head switch{HeadProfile.Hitori=>57,HeadProfile.Kita=>58,HeadProfile.Seika=>81,_=>70};
                            float brim=fit.Y+40*fit.Pixels;
                            Check(brim<eye && eye-brim<33 && fit.X+82*fit.Pixels>120,"brim clears eye "+head);
                        }
                        checks++;
                    }
                }
            }
        }
        Check(ids.Count==19 && crowns==16 && ids.Contains("baseballcap") && ids.Contains("headset") &&
              ids.Contains("electriciansgoggles") && ids.Contains("piratecaptainhat2"),"vanilla headgear: "+string.Join(',',ids));
        Console.WriteLine($"PASS {ids.Count} vanilla head layers, {crowns} crown layers, {checks} profile/flip/tilt/scale checks");
    }
}
