# Atlas layout for the 1.15 human rig. The source artwork is kept intact.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Set-Location -LiteralPath $PSScriptRoot
$target=Join-Path $PSScriptRoot 'Art\Seika\Atlases'
[void][IO.Directory]::CreateDirectory($target)
$source=[Drawing.Bitmap]::FromFile((Resolve-Path 'Art\Seika\Parts.png').Path)
if ($source.Width -ne 1536 -or $source.Height -ne 1024) {throw "Unexpected atlas dimensions"}
$regions=@{
 Head=@(122,62,249,332); Back=@(464,25,293,537)
 Jacket=@(895,113,161,408); Hip=@(1200,318,144,206)
 Arm=@(92,679,81,276); Cuff=@(315,733,65,217)
 Hand=@(519,769,67,186); Thigh=@(760,630,110,344)
 Leg=@(1025,634,81,343); Shoe=@(1269,824,155,146)
}
function New-Atlas([int]$w,[int]$h){
 $script:atlas=New-Object Drawing.Bitmap($w,$h)
 $script:canvas=[Drawing.Graphics]::FromImage($atlas)
 $canvas.InterpolationMode='HighQualityBicubic'
 $canvas.PixelOffsetMode='HighQuality'
 $canvas.CompositingQuality='HighQuality'
}
function Add-Part($name,$x,$y,$w,$h){
 $r=$regions[$name]
 if($name -eq 'Jacket'){
  $canvas.DrawImage($source,[Drawing.RectangleF]::new($x,$y,$w,$h),[Drawing.RectangleF]::new($r[0],$r[1],$r[2],$r[3]),[Drawing.GraphicsUnit]::Pixel)
  return
 }
 $canvas.DrawImage($source,[Drawing.Rectangle]::new($x,$y,$w,$h),$r[0],$r[1],$r[2],$r[3],[Drawing.GraphicsUnit]::Pixel)
}
function Save-Atlas($name){
 $canvas.Dispose()
 $atlas.Save((Join-Path $target ($name+'.png')),[Drawing.Imaging.ImageFormat]::Png)
 $atlas.Dispose()
}

New-Atlas 128 128
Add-Part Head 15 1 94 115
# Keep the complete silhouette for helmets. Feather only where the ribbon overlaps the nape.
$atlas.Save("$target/HeadShort.png",[Drawing.Imaging.ImageFormat]::Png)
for($y=62;$y -lt 100;$y++){
 for($x=16;$x -lt 47;$x++){
  $mix=[Math]::Clamp(($y-62)/14.0,0.0,1.0)*[Math]::Clamp(($x-16)/8.0,0.0,1.0)*[Math]::Clamp((47-$x)/9.0,0.0,1.0)
  $c=$atlas.GetPixel($x,$y)
  $atlas.SetPixel($x,$y,[Drawing.Color]::FromArgb([int]($c.A*(1-$mix)),$c))
 }
}
Save-Atlas 'HeadMotion'
New-Atlas 128 128
Add-Part Back 10 39 60 89
Add-Part Head 15 1 94 115
Save-Atlas 'femaleseika_heads'
New-Atlas 512 256
& "$PSScriptRoot/PackHands.ps1" $canvas $source $regions.Hand 290 166 19 34
foreach ($offset in 0,64) {
 Add-Part Arm (286+$offset) 5 31 85
 Add-Part Cuff (288+$offset) 97 30 63
 Add-Part Shoe (281+$offset) 222 46 29
}
foreach ($offset in 0,80) {
 Add-Part Thigh (19+$offset) 7 42 106
 Add-Part Leg (22+$offset) 141 31 94
}
# Shirt overlaps the waistband.

Add-Part Jacket 191 24 48 134
Add-Part Hip 194 208 41 38
# Clip joint overlap to capsules centred at the vanilla pivots.
function Limit-Joint($cx,$cy,$rx,$ry,[int]$direction){
 for($y=0;$y -le $ry;$y++){
  for($x=-22;$x -le 22;$x++){
   $a=[Math]::Clamp((1-[Math]::Sqrt(($x/$rx)*($x/$rx)+($y/$ry)*($y/$ry)))*$rx+.5,0,1)
   $c=$atlas.GetPixel(($cx+$x),($cy+$direction*$y))
   $atlas.SetPixel(($cx+$x),($cy+$direction*$y),[Drawing.Color]::FromArgb([int]($a*$c.A),$c))
  }
 }
}
foreach($offset in 0,80){
 Limit-Joint (39+$offset) 26 22 20 -1
 Limit-Joint (38+$offset) 103 14 11 1
 Limit-Joint (39+$offset) 151 13 11 -1
}
Limit-Joint 214 226 22 21 1
Limit-Joint 214 226 22 19 -1
Save-Atlas 'femaleseika'
foreach($size in @(@(512,256,'femaleseika_mask'),@(128,128,'femaleseika_heads_mask'))){
 New-Atlas $size[0] $size[1]
 $canvas.Clear([Drawing.Color]::Black)
 Save-Atlas $size[2]
}
New-Atlas 128 128
Save-Atlas 'empty'
# Separate hair, jacket for the client drawing pass.
New-Atlas 512 256
Add-Part Jacket 191 24 48 134

Add-Part Back 402 4 61 165
$canvas.FillRectangle([Drawing.Brushes]::White,486,238,8,8)
Save-Atlas 'Motion'
$source.Dispose()

