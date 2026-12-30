param([Parameter(Mandatory)][string]$Package,[switch]$RepackArt)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
 [void][IO.Directory]::CreateDirectory("$Package/Textures")
 $voice=[IO.Directory]::CreateDirectory("$Package/Audio/Hitori").FullName
 foreach($clip in @((1..10 | ForEach-Object {"Hurt$_"})) + @("Retch1","Retch2")){
  Copy-Item -LiteralPath "Audio/Hitori/$clip.ogg" -Destination $voice
 }
 foreach($name in 'Hitori','RyoYamada','Kita','Nijika','Seika'){
  if($RepackArt){ & "./Pack$name.ps1" }
  $art="Art/$name/Atlases"
  $id=$name.ToLowerInvariant()
  foreach($suffix in '','_heads','_mask','_heads_mask'){
   Copy-Item -LiteralPath "$art/female$id$suffix.png" -Destination "$Package/Textures"
  }
  $dest=[IO.Directory]::CreateDirectory("$Package/$name").FullName
  if($name -in 'Hitori','RyoYamada'){
   & "./PackLayers$name.ps1" -Destination $dest
  }else{
   foreach($layer in 'HeadMotion','HeadShort','Motion','Skirt'){
    if($name -eq 'Seika' -and $layer -eq 'Skirt'){continue}
    Copy-Item -LiteralPath "$art/$layer.png" -Destination $dest
   }
  }
 }
}finally{Pop-Location}
