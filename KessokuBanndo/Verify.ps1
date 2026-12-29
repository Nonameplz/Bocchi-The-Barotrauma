param([Parameter(Mandatory)][string]$Game)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
Add-Type -AssemblyName System.Drawing
$base=Join-Path $Game 'Content\Characters\Human'
[xml]$original=Get-Content (Join-Path $base 'Human.xml') -Raw
[xml]$ch=Get-Content KessokuBanndo_Texture\Characters\Human.xml -Raw
[xml]$rig=Get-Content KessokuBanndo_Texture\Ragdolls\HumanDefaultRagdoll.xml -Raw
[xml]$ref=Get-Content (Join-Path $base 'Ragdolls\HumanDefaultRagdoll.xml') -Raw
[xml]$filelist=Get-Content KessokuBanndo_Texture\filelist.xml -Raw
$c=$ch.Override.Character
if($c.Heads.Head.Count -ne 37 -or $filelist.contentpackage.name -cne 'kessoku banndo' -or $filelist.contentpackage.Character.file -ne '%ModDir%/Characters/Human.xml'){ throw 'Preset error' }
function Get-Choices($character,$tags) {
 foreach ($item in $character.HeadAttachments.Wearable){
  $valid=$true
  if($item.tags){foreach($key in $item.tags.Split(',')){ if($tags -notcontains $key){$valid=$false;break} }}
  if($valid){ "$($item.type) $($item.replacewhenwearinghat) $($item.commonness) $($item.sprite.OuterXml)" }
 }
}
foreach($i in 0..31) {
 $h=$c.Heads.Head[$i]; $keys=$h.tags.Split(',')
 if($h.OuterXml -ne $original.Character.Heads.Head[$i].OuterXml){throw "Changed head $i"}
 $old=Get-Choices $original.Character $keys
 $new=Get-Choices $c $keys
 if (($old -join '|') -ne ($new -join '|')){throw "Changed attachments $i"}
}
$names='Hitori','RyoYamada','Kita','Nijika','Seika'
$ids=$names.ToLowerInvariant()
if(($c.Vars.Var | Where-Object var -eq 'HG').tags -cne ($ids -join ',')){throw 'Texture variable order'}
for($i=0;$i -lt $ids.Count;$i++){
 $id=$ids[$i]
 $tags="head$($i+17),female,$id"
 if($c.Heads.Head[32+$i].tags -cne $tags){throw "Wrong preset $tags"}
 $hgChoices=@(Get-Choices $c $tags.Split(',') | Where-Object {$_ -match '^(Hair|FaceAttachment) '})
 if(@($hgChoices -match 'empty.png').Count -ne 31 -or $hgChoices.Count -ne 31){throw "Wrong hair or accessory layers $id"}
 foreach($suffix in '','_heads','_mask','_heads_mask'){
  $file="female$id$suffix.png"
  if((Get-FileHash "KessokuBanndo_Texture/Textures/$file").Hash -ne (Get-FileHash "Art/$($names[$i])/Atlases/$file").Hash){throw "Changed texture $file"}
 }
}
foreach ($g in 'female','male') {
 foreach($s in '','_mask','_heads','_heads_mask') {
  $f="$g$s.png"
  if((Get-FileHash "KessokuBanndo_Texture\Textures\$f").Hash -ne (Get-FileHash (Join-Path $base "Human_$f")).Hash){throw "Stock art mismatch $f"}
 }
}
if(($rig.Ragdoll.joint.OuterXml -join '|') -ne ($ref.Ragdoll.joint.OuterXml -join '|')){throw 'Joint mismatch'}
foreach($id in $ids){
foreach ($limb in $rig.Ragdoll.limb){
 $n=[int]$limb.id
 $r=[int[]]$limb.sprite.SourceRect.Split(',')
 $name=if($n -eq 1){"female$id"+"_heads"}else{"female$id"}
 $img=[Drawing.Bitmap]::FromFile((Resolve-Path "KessokuBanndo_Texture\Textures\$name.png").Path)
 if($limb.sprite.SourceRect -ne $ref.Ragdoll.limb[$n].sprite.SourceRect -or $r[0]+$r[2] -gt $img.Width -or $r[1]+$r[3] -gt $img.Height){throw "Invalid rect $n"}
 $visible=0
 for($x=$r[0];$x -lt ($r[0]+$r[2]);$x+=3){
  for($y=$r[1];$y -lt ($r[1]+$r[3]);$y+=3){
   if($img.GetPixel($x,$y).A -gt 128){$visible++}
  }
 }
 $img.Dispose()
 if($visible -lt 15){throw "Empty limb $n"}
}
}
Write-Output "PASS | 32 stock presets, stock choices in order, 8 stock textures, 5 new presets each with 31 hidden layers, $($rig.Ragdoll.limb.Count) nonempty limb regions, $($rig.Ragdoll.joint.Count) unchanged joints. Static checks only."

# The same package supplies both the character override and the Windows client plugin.
$pkg=$filelist.contentpackage
[xml]$plugin=Get-Content KessokuBanndo_Texture\Plugins\PluginInfo.xml -Raw
$main=$plugin.PluginInfo.MainAssemblyInfo
$version=([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
$assembly=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path KessokuBanndo_Texture\Plugins\KessokuBanndoMotion.dll).Path)
if($assembly.Name -cne 'KessokuBanndoMotion' -or $pkg.modversion -ne $version -or $assembly.Version.ToString(3) -ne $version -or
 $pkg.gameversion -ne '1.15.41.0' -or $pkg.ChildNodes.Count -ne 2 -or
 $pkg.PluginInfo.file -cne '%ModDir%/Plugins/PluginInfo.xml' -or
 $main.assemblypath -cne '%ModDir%/Plugins/KessokuBanndoMotion.dll' -or
 $main.platforms -ne 'Windows' -or $main.targets -ne 'Client'){throw 'Merged manifest mismatch'}
$skirt=[Drawing.Bitmap]::FromFile((Resolve-Path KessokuBanndo_Texture/RyoYamada/Skirt.png).Path)
try{
 if($skirt.Width -ne 80 -or $skirt.Height -ne 128 -or $skirt.GetPixel(40,65).A -lt 128){throw 'Invalid skirt'}
}finally{$skirt.Dispose()}
$atlas=[Drawing.Bitmap]::FromFile((Resolve-Path KessokuBanndo_Texture/RyoYamada/Motion.png).Path)
try{
 if($atlas.Width -ne 512 -or $atlas.Height -ne 256){throw 'Invalid dynamic atlas'}
 foreach($point in @(@(490,242),@(215,85),@(39,180))){
  if($atlas.GetPixel($point[0],$point[1]).A -lt 128){throw "Missing dynamic layer at $point"}
 }
}finally{$atlas.Dispose()}
$expected=@('RyoYamada/HeadLeft.png','RyoYamada/HeadLeftShort.png','Config/HairWhitelist.txt','filelist.xml','Plugins/PluginInfo.xml','Plugins/KessokuBanndoMotion.dll','Characters/Human.xml','Ragdolls/HumanDefaultRagdoll.xml','Textures/empty.png')
foreach($name in $names){
 $prefix="$name/"
 foreach($layer in 'HeadMotion','HeadShort','Motion','Skirt'){
  if($layer -eq 'Skirt' -and $name -eq 'Seika'){continue}
  $rel="$prefix$layer.png"
  $expected+=$rel
  $img=[Drawing.Bitmap]::new((Resolve-Path "KessokuBanndo_Texture/$rel").Path)
  try{
   $size=switch($layer){'Motion'{'512x256'} 'Skirt'{'80x128'} default{'128x128'}}
   if("$($img.Width)x$($img.Height)" -ne $size){throw "Wrong size $rel"}
  }finally{$img.Dispose()}
 }
}
if((Get-FileHash Source/Config/HairWhitelist.txt).Hash -ne (Get-FileHash KessokuBanndo_Texture/Config/HairWhitelist.txt).Hash){throw 'Hair list mismatch'}
foreach($stem in @('male','female')+@($ids | ForEach-Object {"female$_"})){
 foreach($suffix in '','_mask','_heads','_heads_mask'){$expected+="Textures/$stem$suffix.png"}
}
$actual=Get-ChildItem -LiteralPath KessokuBanndo_Texture -Recurse -Force -File | Where-Object Name -ne 'desktop.ini' | ForEach-Object {
 [IO.Path]::GetRelativePath((Resolve-Path KessokuBanndo_Texture).Path,$_.FullName).Replace('\','/')
}
if($actual.Count -ne 56){throw "Expected 56 files, got $($actual.Count)"}
$diff=Compare-Object $expected $actual -CaseSensitive
if($diff){throw "Unexpected mod contents: $($diff.InputObject)"}
Write-Output "PASS | v$version, one manifest, character and Windows client plugin, separate head, hair, neck and skirt layers."
$full=[Drawing.Bitmap]::new((Resolve-Path 'KessokuBanndo_Texture/RyoYamada/HeadMotion.png').Path)
$short=[Drawing.Bitmap]::new((Resolve-Path 'KessokuBanndo_Texture/RyoYamada/HeadShort.png').Path)
$static=[Drawing.Bitmap]::new((Resolve-Path 'KessokuBanndo_Texture\Textures\femaleryoyamada_heads.png').Path)
try{
 foreach($img in @($full,$short)){
  if($img.Width -ne 128 -or $img.Height -ne 128 -or $img.GetPixel(74,75).A -lt 200){throw 'Missing side lock'}
  foreach($point in @(@(28,39),@(30,58),@(69,89),@(84,59))){
   $x,$y=$point
   if($img.GetPixel($x,$y).ToArgb() -ne $static.GetPixel($x,$y).ToArgb()){throw "Changed face detail $x/$y"}
  }
 }
 if($short.GetPixel(25,86).A -ne 0 -or $full.GetPixel(25,86).A -lt 200){throw 'Incorrect hat mask'}
 if((Get-FileHash KessokuBanndo_Texture/RyoYamada/HeadLeft.png).Hash -eq (Get-FileHash KessokuBanndo_Texture/RyoYamada/HeadMotion.png).Hash){throw 'Missing asymmetric face'}
 Write-Host 'PASS | two head profiles, hair occlusion and face details'
}finally{$full.Dispose();$short.Dispose();$static.Dispose()}
