param([Parameter(Mandatory)][string]$Game,[Parameter(Mandatory)][string]$ModVersion)
$ErrorActionPreference='Stop'
$source=Join-Path $Game 'Content\Characters\Human'
$root=Join-Path $PSScriptRoot 'KessokuBanndo_Texture'
$xmlPath=Join-Path $source 'Human.xml'
[xml]$content=Get-Content -LiteralPath (Join-Path $Game 'Content\ContentPackages\Vanilla.xml') -Encoding UTF8 -Raw
$version=$content.contentpackage.gameversion
if($version -ne '1.15.41.0'){throw "Unverified game version $version. Check the layout before installing."}
[xml]$human=Get-Content -LiteralPath $xmlPath -Encoding UTF8 -Raw
[xml]$rag=Get-Content -LiteralPath (Join-Path $source 'Ragdolls\HumanDefaultRagdoll.xml') -Encoding UTF8 -Raw
$c=$human.DocumentElement
if ($c.Heads.Head.Count -ne 32 -or $rag.Ragdoll.limb.Count -ne 15) {throw 'Unexpected vanilla rig'}
$c.animations.SetAttribute('folder','Content/Characters/Human/Animations')
$c.ragdolls.SetAttribute('folder','%ModDir%/Ragdolls')
$characters='Hitori','RyoYamada','Kita','Nijika','Seika'
$ids=$characters.ToLowerInvariant()
for($i=0;$i -lt $ids.Count;$i++){
 $head=$human.CreateElement('Head')
 $head.SetAttribute('tags',"head$($i+17),female,$($ids[$i])")
 $head.SetAttribute('sheetindex','0,0')
 [void]$c.Heads.AppendChild($head)
}
$v=$human.CreateElement('Var')
$v.SetAttribute('var','HG')
$v.SetAttribute('tags',($ids -join ','))
[void]$c.Vars.AppendChild($v)
# Limit the existing layers to their original presets so switching from a
# populated hair/accessory slot never paints a second hairstyle over a custom head.
$slots=$c.HeadAttachments
# Preserve v0.4.2 attachment ordering, including the three append-only presets.
$extraSlots=$human.CreateDocumentFragment()
foreach($w in @($slots.Wearable)){
 if(($w.type -eq 'Hair' -and $w.tags -eq 'female') -or ($w.type -eq 'FaceAttachment' -and !$w.tags)){
  foreach($index in 1..16){
   $clone=$w.CloneNode($true)
   $tags=if($w.type -eq 'Hair'){"head$index,female"}else{"head$index"}
   $clone.SetAttribute('tags',$tags)
   [void]$slots.InsertBefore($clone,$w)
  }
  foreach($character in $characters){
  $placeholder=$human.CreateElement('Wearable')
  $placeholder.SetAttribute('type',$w.type)
  $placeholder.SetAttribute('tags',$character.ToLowerInvariant())
  $placeholder.SetAttribute('commonness','0')
  $sprite=$human.CreateElement('sprite')
  $sprite.SetAttribute('name',($character+' '+$w.sprite.name))
  $sprite.SetAttribute('texture','%ModDir%/Textures/empty.png')
  $sprite.SetAttribute('sheetindex','0,0')
  [void]$placeholder.AppendChild($sprite)
  if($character -in 'Hitori','RyoYamada'){[void]$slots.InsertBefore($placeholder,$w)}
  else{[void]$extraSlots.AppendChild($placeholder)}
  }
  [void]$slots.RemoveChild($w)
 }
}
[void]$slots.AppendChild($extraSlots)
$wrap=$human.CreateElement('Override')
[void]$human.ReplaceChild($wrap,$c)
[void]$wrap.AppendChild($c)
$stem='%ModDir%/Textures/[GENDER][HG]'
$rag.Ragdoll.SetAttribute('Texture',"$stem.png")
foreach($limb in $rag.Ragdoll.limb) {
 $suffix=''
 if ($limb.Type -eq 'Head') {
  $suffix='_heads'
  $limb.sprite.SetAttribute('Texture',"$stem$suffix.png")
 }
 if($limb.tintmask){ $limb.tintmask.SetAttribute('texture',"$stem$suffix"+'_mask.png') }
}
[void][IO.Directory]::CreateDirectory((Join-Path $root 'Ragdolls'))
[void][IO.Directory]::CreateDirectory((Join-Path $root 'Textures'))
[void][IO.Directory]::CreateDirectory((Join-Path $root 'Characters'))
[void][IO.Directory]::CreateDirectory((Join-Path $root 'Plugins'))
$human.Save((Join-Path $root 'Characters/Human.xml'))
$rag.Save((Join-Path $root 'Ragdolls\HumanDefaultRagdoll.xml'))
[xml]$manifest='<contentpackage name="kessoku banndo" corepackage="false"><Character file="%ModDir%/Characters/Human.xml"/><PluginInfo file="%ModDir%/Plugins/PluginInfo.xml"/></contentpackage>'
$manifest.DocumentElement.SetAttribute('gameversion',$version)
$manifest.DocumentElement.SetAttribute('modversion',$ModVersion)
$manifest.Save((Join-Path $root 'filelist.xml'))
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Source\Plugins\PluginInfo.xml') -Destination "$root/Plugins"
# Resolve the stock branches locally using this player's own installation.
foreach ($g in 'female','male') {
 foreach($s in '','_mask','_heads','_heads_mask') {
  $filename="$g$s.png"
  Copy-Item -LiteralPath (Join-Path $source "Human_$filename") -Destination (Join-Path $root "Textures\$filename")
 }
}
foreach ($h in $c.Heads.Head) {
 $tags=$h.tags.Split(',')
 $gender=if ($tags -contains 'female') {'female'} else {'male'}
 $hg=($tags | Where-Object {$_ -in $ids}) -join ''
 foreach($val in @($rag.Ragdoll.Texture,$rag.Ragdoll.limb[1].sprite.Texture)+@($rag.Ragdoll.limb.tintmask.texture)) {
  $path=$val.Replace('%ModDir%',$root).Replace('[GENDER]',$gender).Replace('[HG]',$hg)
  if(!(Test-Path -LiteralPath $path -PathType Leaf)){ throw "Missing $path" }
 }
}
Write-Host "Built $root ($version) with $($c.Heads.Head.Count) presets"
