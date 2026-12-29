param([string]$Destination="$PSScriptRoot/KessokuBanndo_Texture/RyoYamada")
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$body=[Drawing.Bitmap]::new((Resolve-Path "Art/RyoYamada/Atlases/Motion.png").Path)
try{
 for($x=486;$x -lt 494;$x++){for($y=238;$y -lt 246;$y++){$body.SetPixel($x,$y,[Drawing.Color]::White)}}
 for($x=0;$x -lt 160;$x++){for($y=0;$y -lt 128;$y++){$body.SetPixel($x,$y,[Drawing.Color]::Transparent)}}
 $body.Save("$Destination/Motion.png",[Drawing.Imaging.ImageFormat]::Png)
}finally{$body.Dispose()}
Copy-Item "Art/RyoYamada/Skirt.png" $Destination
foreach($side in 'Right','Left'){
 $file=if($side -eq 'Left'){'HeadLeft'}else{'femaleryoyamada_heads'}
 $img=[Drawing.Bitmap]::new((Resolve-Path "Art/RyoYamada/Atlases/$file.png").Path)
 try{
 $name=if($side -eq 'Left'){'HeadLeft'}else{'HeadMotion'}
 $img.Save("$Destination/$name.png",[Drawing.Imaging.ImageFormat]::Png)
 # Pull the flared ends inside the helmet silhouette.
 for($y=64;$y -lt 128;$y++){
  for($x=0;$x -lt [Math]::Min(56,10+($y-64)*.90);$x++){$img.SetPixel($x,$y,[Drawing.Color]::Transparent)}
 }
 $name=if($side -eq 'Left'){'HeadLeftShort'}else{'HeadShort'}
 $img.Save("$Destination/$name.png",[Drawing.Imaging.ImageFormat]::Png)
 }finally{$img.Dispose()}
}
