# Atlas layout for the 1.15 human rig. The source artwork is kept intact.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Set-Location -LiteralPath $PSScriptRoot
$target=Join-Path $PSScriptRoot 'Art\RyoYamada\Atlases'
[void][IO.Directory]::CreateDirectory($target)
$source=[Drawing.Bitmap]::FromFile((Resolve-Path 'Art\RyoYamada\Parts.png').Path)
if ($source.Width -ne 1254 -or $source.Height -ne 1254) {throw "Unexpected atlas dimensions"}
$regions=@{
 Head=@(7,161,332,369); Left=@(369,161,335,353)
 Jacket=@(722,159,203,420); Skirt=@(940,176,307,405)
 Arm=@(49,742,132,346); Cuff=@(249,760,108,330)
 Hand=@(422,864,104,190); Thigh=@(596,731,133,349)
 Leg=@(806,711,109,401); Shoe=@(974,888,242,155)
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
New-Atlas 128 128
Add-Part Left 4 2 120 120
$atlas.RotateFlip([Drawing.RotateFlipType]::RotateNoneFlipX)
Save-Atlas 'HeadLeft'
New-Atlas 80 128
Add-Part Skirt 2 6 76 111
Save-Atlas 'Skirt'
Copy-Item "$target/Skirt.png" "Art/RyoYamada/Skirt.png" -Force
New-Atlas 128 128
Add-Part Head 3 2 120 125
Save-Atlas 'femaleryoyamada_heads'
New-Atlas 512 256
& "$PSScriptRoot/PackHands.ps1" $canvas $source $regions.Hand 290 166 19 34
foreach ($offset in 0,64) {
 Add-Part Arm (287+$offset) 5 30 85
 Add-Part Cuff (288+$offset) 97 30 63
 Add-Part Shoe (275+$offset) 213 54 38
}
foreach ($offset in 0,80) {
 Add-Part Thigh (22+$offset) 12 34 89
 Add-Part Leg (24+$offset) 136 29 110
}
# Shirt overlaps the waistband.

Add-Part Jacket 190.75 22.75 54 134.25
# The near pleated panel follows the right thigh. The far one covers the other leg in motion.
Add-Part Skirt 91 8 58 102
Add-Part Skirt 3 7 74 105
Add-Part Skirt 193 209 46 36
Save-Atlas 'femaleryoyamada'
foreach($size in @(@(512,256,'femaleryoyamada_mask'),@(128,128,'femaleryoyamada_heads_mask'))){
 New-Atlas $size[0] $size[1]
 $canvas.Clear([Drawing.Color]::Black)
 Save-Atlas $size[2]
}
New-Atlas 128 128
Save-Atlas 'empty'
# Separate hair, jacket, skirt panels and legs for the client drawing pass.
New-Atlas 512 256
Add-Part Jacket 190.75 22.75 54 134.25

Add-Part Skirt 3 7 74 105
Add-Part Skirt 91 8 58 102
Add-Part Thigh 22 140 34 89

Save-Atlas 'Motion'
$source.Dispose()



