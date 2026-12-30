# Atlas layout for the 1.15 human rig. The source artwork is kept intact.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Set-Location -LiteralPath $PSScriptRoot
$target=Join-Path $PSScriptRoot 'Art\Kita\Atlases'
[void][IO.Directory]::CreateDirectory($target)
$source=[Drawing.Bitmap]::FromFile((Resolve-Path 'Art\Kita\Parts.png').Path)
if ($source.Width -ne 1536 -or $source.Height -ne 1024) {throw "Unexpected atlas dimensions"}
$regions=@{
 Head=@(49,70,355,497); Back=@(430,50,391,507)
 Jacket=@(871,80,230,451); Skirt=@(1136,177,371,355)
 Arm=@(80,641,133,326); Cuff=@(316,687,96,274)
 Hand=@(516,726,117,229); Thigh=@(738,598,140,379)
 Leg=@(984,588,117,400); Shoe=@(1186,820,264,130)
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
  # Lower the collar by 1.6 torso units at the neckline, keeping the waistband fixed.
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
New-Atlas 80 128
Add-Part Skirt 2 7 76 88
Save-Atlas 'Skirt'
New-Atlas 128 128
Add-Part Head 7 1 110 127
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
Add-Part Back 4 31 63 96
Add-Part Head 7 1 110 127
Save-Atlas 'femalekita_heads'
New-Atlas 512 256
& "$PSScriptRoot/PackHands.ps1" $canvas $source $regions.Hand 290 166 19 34
foreach ($offset in 0,64) {
 Add-Part Arm (286+$offset) 5 31 85
 Add-Part Cuff (288+$offset) 97 30 63
 Add-Part Shoe (275+$offset) 216 54 32
}
foreach ($offset in 0,80) {
 Add-Part Thigh (22+$offset) 12 34 89
 Add-Part Leg (24+$offset) 136 29 102
}
# Shirt overlaps the waistband.

Add-Part Jacket 192 28 52 129
# The near pleated panel follows the right thigh. The far one covers the other leg in motion.
Add-Part Skirt 91 8 58 82
Add-Part Skirt 3 7 74 88
Add-Part Skirt 193 209 46 36
Save-Atlas 'femalekita'
foreach($size in @(@(512,256,'femalekita_mask'),@(128,128,'femalekita_heads_mask'))){
 New-Atlas $size[0] $size[1]
 $canvas.Clear([Drawing.Color]::Black)
 Save-Atlas $size[2]
}
New-Atlas 128 128
Save-Atlas 'empty'
# Separate hair, jacket, skirt panels and legs for the client drawing pass.
New-Atlas 512 256
Add-Part Jacket 192 28 52 129

Add-Part Back 402 4 61 165
Add-Part Thigh 22 140 34 89
$canvas.FillRectangle([Drawing.Brushes]::White,486,238,8,8)
Save-Atlas 'Motion'
$source.Dispose()
