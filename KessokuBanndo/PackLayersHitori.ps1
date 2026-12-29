# Pack the approved preview's separation masks into game-only layers.
param([string]$Destination="$PSScriptRoot/KessokuBanndo_Texture/Hitori")
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$src=Join-Path $PSScriptRoot 'Art\Hitori\Atlases'
$mod=$Destination
function Get-Blend([double]$u){
 $u=[Math]::Clamp($u,0.0,1.0)
 $u*$u*(3-2*$u)
}
$head=[Drawing.Bitmap]::new((Join-Path $src 'femalehitori_heads.png'))
$body=[Drawing.Bitmap]::new((Join-Path $src 'Motion.png'))
try {
 $short=$head.Clone()
 if($head.Width -ne 128 -or $head.Height -ne 128 -or $body.Width -ne 512 -or $body.Height -ne 256){throw 'Unexpected atlas dimensions'}
 $nape=@(54,54,54,53,52,52,52,50,50,49,48,48,47,47,46,45,45,44,43,42,41,40,40,40)
 for($y=60;$y -lt 111;$y++){
  $edge=43-[Math]::Clamp(($y-76)*.37,0.0,9.0)
  $left=if($y -ge 79 -and $y -le 102){$nape[$y-79]}else{40}
  $right=if($y -lt 90){59}elseif($y -lt 98){60}elseif($y -lt 104){60.6}else{61}
  for($x=0;$x -lt 62;$x++){
   $pixel=$head.GetPixel($x,$y)
   $alpha=$pixel.A
   if($y -ge 79 -and $y -le 107 -and $x -ge $left -and $x -lt $right){
    $alpha*=[Math]::Max(0.0,($x+1-$right))
   }
   $short.SetPixel($x,$y,[Drawing.Color]::FromArgb([int]$alpha,$pixel))
   if($x -lt 50){
    $fade=Get-Blend (($y-63-4*(Get-Blend (($x-15)/5)))/17)
    $alpha*=1-$fade*(1-(Get-Blend (($x-$edge+3)/4)))
   }
   $head.SetPixel($x,$y,[Drawing.Color]::FromArgb([int]$alpha,$pixel))
  }
 }
 # White texel island for the skin, shadow and collar rim under the same tint effect.
 for($x=486;$x -lt 494;$x++){for($y=238;$y -lt 246;$y++){$body.SetPixel($x,$y,[Drawing.Color]::White)}}
 $short.Save((Join-Path $mod 'HeadShort.png'),[Drawing.Imaging.ImageFormat]::Png)
 $head.Save((Join-Path $mod 'HeadMotion.png'),[Drawing.Imaging.ImageFormat]::Png)
 # The standalone art survives future atlas repacks.
 Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Art\Hitori\Skirt.png') -Destination $mod
 for($x=0;$x -lt 160;$x++){for($y=0;$y -lt 128;$y++){$body.SetPixel($x,$y,[Drawing.Color]::Transparent)}}
 $body.Save((Join-Path $mod 'Motion.png'),[Drawing.Imaging.ImageFormat]::Png)
}finally{if($short){$short.Dispose()};$head.Dispose();$body.Dispose()}
