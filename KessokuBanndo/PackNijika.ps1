# Atlas layout for the 1.15 human rig. The source artwork is kept intact.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Set-Location -LiteralPath $PSScriptRoot
$target=Join-Path $PSScriptRoot 'Art\Nijika\Atlases'
[void][IO.Directory]::CreateDirectory($target)
$source=[Drawing.Bitmap]::FromFile((Resolve-Path 'Art\Nijika\Parts.png').Path)
if ($source.Width -ne 1536 -or $source.Height -ne 1024) {throw "Unexpected atlas dimensions"}
$regions=@{
 Head=@(125,25,299,440); Back=@(573,34,80,546)
 Jacket=@(835,115,206,378); Skirt=@(1173,136,248,368)
 Arm=@(70,670,114,314); Cuff=@(308,687,83,292)
 Hand=@(529,763,82,161); Thigh=@(757,653,98,327)
 Leg=@(997,632,94,373); Shoe=@(1239,801,215,112)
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
Add-Part Skirt 2 7 76 117
Save-Atlas 'Skirt'
New-Atlas 128 128
Add-Part Head 15 1 101 126
# The detachable ponytail is drawn entirely by the ribbon.
$atlas.Save("$target/HeadShort.png",[Drawing.Imaging.ImageFormat]::Png)
Save-Atlas 'HeadMotion'
New-Atlas 128 128
Add-Part Back 0 30 21 97
Add-Part Head 15 1 101 126
Save-Atlas 'femalenijika_heads'
New-Atlas 512 256
& "$PSScriptRoot/PackHands.ps1" $canvas $source $regions.Hand 290 166 19 34
foreach ($offset in 0,64) {
 Add-Part Arm (287+$offset) 5 31 85
 Add-Part Cuff (288+$offset) 97 30 63
 Add-Part Shoe (275+$offset) 216 54 32
}
foreach ($offset in 0,80) {
 Add-Part Thigh (22+$offset) 12 34 89
 Add-Part Leg (24+$offset) 136 29 102
}
# Shirt overlaps the waistband.

Add-Part Jacket 192 28 55 129
# The near pleated panel follows the right thigh. The far one covers the other leg in motion.
Add-Part Skirt 91 8 58 93
Add-Part Skirt 3 7 74 115
Add-Part Skirt 193 209 46 36
Save-Atlas 'femalenijika'
foreach($size in @(@(512,256,'femalenijika_mask'),@(128,128,'femalenijika_heads_mask'))){
 New-Atlas $size[0] $size[1]
 $canvas.Clear([Drawing.Color]::Black)
 Save-Atlas $size[2]
}
New-Atlas 128 128
Save-Atlas 'empty'
# Separate hair, jacket, skirt panels and legs for the client drawing pass.
New-Atlas 512 256
Add-Part Jacket 192 28 55 129

Add-Part Back 402 4 61 165
Add-Part Thigh 22 140 34 89
$canvas.FillRectangle([Drawing.Brushes]::White,486,238,8,8)
Save-Atlas 'Motion'
$source.Dispose()

