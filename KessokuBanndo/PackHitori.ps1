# Atlas layout for the 1.15 human rig. The source artwork is kept intact.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
Set-Location -LiteralPath $PSScriptRoot
$target=Join-Path $PSScriptRoot 'Art\Hitori\Atlases'
[void][IO.Directory]::CreateDirectory($target)
$source=[Drawing.Bitmap]::FromFile((Resolve-Path 'Art\Hitori\Parts.png').Path)
if ($source.Width -ne 1254 -or $source.Height -ne 1254) {throw "Unexpected atlas dimensions"}
$regions=@{
 Head=@(39,110,282,398); Back=@(317,14,290,706)
 Jacket=@(670,129,217,532); Skirt=@(915,202,301,448)
 Arm=@(49,793,133,414); Cuff=@(248,902,108,286)
 Hand=@(440,964,94,128); Thigh=@(616,883,96,310)
 Leg=@(798,789,104,417); Shoe=@(987,994,222,164)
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
 $canvas.DrawImage($source,[Drawing.Rectangle]::new($x,$y,$w,$h),$r[0],$r[1],$r[2],$r[3],[Drawing.GraphicsUnit]::Pixel)
}
function Save-Atlas($name){
 $canvas.Dispose()
 $atlas.Save((Join-Path $target ($name+'.png')),[Drawing.Imaging.ImageFormat]::Png)
 $atlas.Dispose()
}
New-Atlas 128 128
Add-Part Head 7 1 109 126
Save-Atlas 'femalehitori_heads'
New-Atlas 512 256
& "$PSScriptRoot/PackHands.ps1" $canvas $source $regions.Hand 288 167 23 32
foreach ($offset in 0,64) {
 Add-Part Arm (287+$offset) 5 32 85
 Add-Part Cuff (290+$offset) 97 28 62
 Add-Part Shoe (275+$offset) 213 54 38
}
foreach ($offset in 0,80) {
 Add-Part Thigh (22+$offset) 12 34 89
 Add-Part Leg (24+$offset) 136 29 110
}
# Place back hair underneath the torso. The jacket overlaps the skirt at the waist.
Add-Part Back 163 5 61 165
Add-Part Jacket 187 26 56 133
# The near pleated panel follows the right thigh. The far one covers the other leg in motion.
Add-Part Skirt 91 8 58 102
Add-Part Skirt 3 7 74 105
Add-Part Skirt 193 209 46 36
Save-Atlas 'femalehitori'
foreach($size in @(@(512,256,'femalehitori_mask'),@(128,128,'femalehitori_heads_mask'))){
 New-Atlas $size[0] $size[1]
 $canvas.Clear([Drawing.Color]::Black)
 Save-Atlas $size[2]
}
New-Atlas 128 128
Save-Atlas 'empty'
# Separate hair, jacket, skirt panels and legs for the client drawing pass.
New-Atlas 512 256
Add-Part Jacket 187 26 56 133
Add-Part Back 402 4 61 165
Add-Part Skirt 3 7 74 105
Add-Part Skirt 91 8 58 102
Add-Part Thigh 22 140 34 89

Save-Atlas 'Motion'
$source.Dispose()



