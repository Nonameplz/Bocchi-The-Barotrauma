using Barotrauma;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Sprite = Barotrauma.Sprite;

namespace KessokuBanndoMotion;

internal enum HeadProfile { Hitori, Ryo, RyoLeft, Kita, Nijika, Seika }

// Only used as the replacement sprite inside Paint's existing Limb.Draw scope.
internal sealed class BandHead : Sprite
{
    internal readonly HeadProfile Profile;
    internal int Trim;
    internal BandHead(string file,HeadProfile profile):base(file,new Rectangle(0,0,128,128)) => Profile=profile;
    BandHead(Texture2D texture,HeadProfile profile):base(texture,new Rectangle(0,0,128,128),Vector2.Zero) => Profile=profile;
    BandHead?[]? frames;
    Color[]? original;
    bool failed;

    static readonly int poseCount=Enum.GetValues<EyePose>().Length;
    internal BandHead WithEyes(EyePose pose,SpeechMouth mouth=SpeechMouth.None)
    {
        int index=(int)pose+(int)mouth*poseCount-1;
        if(index<0||failed)return this;
        frames??=new BandHead?[poseCount*Enum.GetValues<SpeechMouth>().Length-1];
        if(frames[index] is {} cached)return cached;
        try{
            var source=Texture;
            if(original==null){
                if(source.Width!=128||source.Height!=128)throw new InvalidDataException("Expected a 128px head.");
                original=new Color[128*128];
                // Static heads may already be cached by the engine in compressed form.
                if(source.Format==SurfaceFormat.Color)source.GetData(original);
                else{
                    using var stream=File.OpenRead(FilePath.Value);
                    using var decoded=Texture2D.FromStream(source.GraphicsDevice,stream);
                    decoded.GetData(original);
                }
            }
            var data=(Color[])original.Clone();
            Eyelids.Render(Profile,pose,data,mouth);
            var texture=new Texture2D(source.GraphicsDevice,128,128);
            try{
                texture.SetData(data);
                return frames[index]=new BandHead(texture,Profile);
            }
            catch{texture.Dispose();throw;}
        }
        catch(Exception ex){
            failed=true;
            ClearFrames();
            Plugin.Log?.AddWarning($"[KessokuBanndo] {Profile} blink disabled. {ex.Message}");
            return this;
        }
    }

    void ClearFrames()
    {
        if(frames==null)return;
        foreach(var frame in frames)frame?.Remove();
        frames=null;
        original=null;
    }

    internal void Release()
    {
        ClearFrames();
        Remove();
    }

    internal void Prepare(Sprite source,Limb head)
    {
        MotionSprite.CopyGeometry(source,this);
        int tuft=Profile switch {HeadProfile.Nijika=>22,HeadProfile.Seika=>26,_=>0};
        Trim=tuft>0 && head.ActiveWearingItems.Any(Headgear.CoversCrown) ? tuft : 0;
    }

    public override void Draw(ISpriteBatch batch,Vector2 pos,Color color,Vector2 origin,
                              float rotate,Vector2 scale,SpriteEffects effect,float? depth)
    {
        if(Trim==0){
            base.Draw(batch,pos,color,origin,rotate,scale,effect,depth);
            return;
        }
        // Clip only the top strand. Leave the shared sprite and its full source
        // rectangle intact for other layers and the next character.
        var rect=SourceRect;
        rect.Y+=Trim;rect.Height-=Trim;
        origin.Y-=Trim;
        batch.Draw(Texture,pos,rect,color,rotate+rotation,origin,scale,effect,depth??Depth);
    }
}

// Adjust the same transform used by the wearable draw and its alpha clip.
// Do not move the item's shared Sprite or change its inventory icon.
[HarmonyPatch(typeof(Limb),"CalculateDrawParameters")]
internal static class Headgear
{
    internal readonly record struct Fit(float Pixels,float X,float Y);
    internal sealed record Layer(Rectangle Rect,bool Crown,params Fit[] Fits);

    // Layer coordinates on a 128x128 head before wearable rotation: scale, left, top.
    // Columns: Hitori, Ryo right, Ryo left (pre-flipped), Kita, Nijika, Seika.
    static readonly Dictionary<Identifier,Layer> Layers=new(){
        [new("baseballcap")]=new(new(320,327,88,51),true,
            new(1.85f,-6,-32), new(1.94f,-1,-31), new(1.92f,-5,-32), new(1.90f,-7,-34), new(1.68f,5,-8), new(1.62f,4,-5)),
        [new("devcap")]=new(new(256,692,88,52),true,
            new(1.75f,1,-20), new(1.86f,4,-15), new(1.82f,0,-16), new(1.81f,-1,-21), new(1.59f,11,2), new(1.55f,8,6)),
        [new("captainscap1")]=new(new(12,130,89,50),true,
            new(1.78f,-15,-20), new(1.85f,-12,-15), new(1.84f,-15,-16), new(1.85f,-18,-22), new(1.59f,-1,1), new(1.55f,-3,5)),
        [new("captainscap2")]=new(new(114,129,83,48),true,
            new(1.83f,-5,-23), new(1.94f,-1,-24), new(1.93f,-4,-24), new(1.90f,-7,-24), new(1.69f,5,-3), new(1.62f,3,-1)),
        [new("captainscap3")]=new(new(212,119,90,53),true,
            new(1.71f,-8,-38), new(1.79f,-5,-38), new(1.77f,-9,-38), new(1.77f,-12,-40), new(1.58f,2,-20), new(1.55f,-2,-14)),
        [new("captainsseparatistcap1")]=new(new(314,115,89,59),true,
            new(1.34f,1,-27), new(1.43f,3,-21), new(1.43f,0,-23), new(1.38f,-1,-28), new(1.23f,10,-5), new(1.20f,8,1)),
        [new("captainsseparatistcap2")]=new(new(424,125,79,38),true,
            new(1.86f,-3,-21), new(1.95f,1,-14), new(1.94f,-2,-16), new(1.94f,-5,-24), new(1.71f,6,2), new(1.65f,5,6)),
        [new("piratecaptainhat")]=new(new(203,418,89,90),true,
            new(1.46f,-2,-12), new(1.56f,0,-8), new(1.56f,-4,-8), new(1.53f,-6,-14), new(1.34f,8,9), new(1.31f,4,14)),
        [new("ballistichelmet1")]=new(new(7,215,85,68),true,
            new(1.43f,1,-8), new(1.52f,4,-4), new(1.50f,1,-4), new(1.51f,-3,-10), new(1.33f,11,9), new(1.26f,11,17)),
        [new("ballistichelmet2")]=new(new(112,213,82,94),true,
            new(1.42f,2,-7), new(1.48f,7,-3), new(1.48f,2,-3), new(1.49f,-1,-8), new(1.30f,13,9), new(1.28f,10,15)),
        [new("ballistichelmet3")]=new(new(207,201,104,101),true,
            new(1.37f,-12,-28), new(1.45f,-8,-19), new(1.44f,-12,-20), new(1.43f,-16,-29), new(1.27f,1,-3), new(1.24f,-4,4)),
        [new("chitinhelmet")]=new(new(207,8,100,95),true,
            new(1.43f,-11,-16), new(1.49f,-7,-9), new(1.49f,-11,-10), new(1.48f,-14,-18), new(1.31f,0,4), new(1.26f,-2,10)),
        [new("ironhelmet")]=new(new(249,529,90,102),true,
            new(1.46f,0,-15), new(1.56f,1,-15), new(1.55f,-4,-14), new(1.53f,-3,-18), new(1.34f,8,3), new(1.31f,5,8)),
        [new("piratehelmet")]=new(new(322,207,93,99),true,
            new(1.52f,-19,-15), new(1.64f,-17,-11), new(1.64f,-21,-12), new(1.57f,-22,-16), new(1.47f,-10,2), new(1.38f,-11,9)),
        [new("electriciansgoggles")]=new(new(16,677,73,22),false,
            new(1.41f,8,39), new(1.52f,11,52), new(1.50f,9,50), new(1.46f,7,39), new(1.33f,17,57), new(1.28f,15,63)),
        [new("headset")]=new(new(26,317,51,64),false,
            new(1.23f,38,13), new(1.24f,44,24), new(1.24f,40,22), new(1.30f,31,10), new(1.11f,47,31), new(1.20f,36,32)),
        [new("turban")]=new(new(313,407,100,95),true,
            new(1.98f,-29,-120), new(2.07f,-25,-122), new(2.07f,-29,-124), new(2.04f,-34,-125), new(1.78f,-29,-90), new(1.74f,-34,-89)),
        [new("piratebandana")]=new(new(313,407,100,95),false,
            new(1.31f,-1,-8), new(1.34f,3,4), new(1.34f,0,1), new(1.39f,-5,-12), new(1.18f,12,18), new(1.20f,6,20)),
        [new("piratecaptainhat2")]=new(new(203,418,89,46),true,
            new(1.46f,-2,-12), new(1.56f,0,-8), new(1.56f,-4,-8), new(1.53f,-6,-14), new(1.34f,8,9), new(1.31f,4,14)),
    };

    internal static Layer? Match(Identifier id,string? path,Rectangle rect)
    {
        if(!Layers.TryGetValue(id,out var layer)||layer.Rect!=rect||path==null)return null;
        return path.EndsWith("Content/Items/Jobgear/headgears.png",StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(@"Content\Items\Jobgear\headgears.png",StringComparison.OrdinalIgnoreCase)
            ? layer : null;
    }

    static Layer? Match(WearableSprite w)
    {
        if(w.WearableComponent?.Item?.Prefab is not { } prefab || w.Sprite is not { } sprite ||
            !w.InheritScale || !w.IgnoreLimbScale || w.IgnoreTextureScale || w.IgnoreRagdollScale ||
            w.InheritOrigin || w.InheritSourceRect || !(w.Scale>0))return null;
        float rotation=prefab.Identifier.Value=="turban" ? MathHelper.PiOver4 : 0;
        if(MathF.Abs(w.Rotation-rotation)>.0001f)return null;
        return Match(prefab.Identifier,w.SpritePath,sprite.SourceRect);
    }

    internal static bool CoversCrown(WearableSprite w)=>Match(w)?.Crown==true;

    internal static void Align(Layer layer,HeadProfile profile,bool left,float wearableScale,
        ref (Color FinalColor,Vector2 Origin,float Rotation,float Scale,float Depth) draw)
    {
        var fit=layer.Fits[(int)profile];
        // Vanilla retained texture and ragdoll scaling but skipped the head's
        // 0.5 limb scale. Convert the fitted coordinates back to sprite texels.
        float x=(64-fit.X)/fit.Pixels;
        draw.Origin=new(left?layer.Rect.Width-x:x,(64-fit.Y)/fit.Pixels);
        draw.Scale*=.5f*fit.Pixels/wearableScale;
    }

    static void Postfix(Limb __instance,WearableSprite __0,
        ref (Color FinalColor,Vector2 Origin,float Rotation,float Scale,float Depth) __result)
    {
        if(__instance.type!=LimbType.Head || __instance.Sprite is not BandHead head ||
           Match(__0) is not { } layer)return;
        Align(layer,head.Profile,__instance.Dir<0,__0.Scale,ref __result);
    }
}

