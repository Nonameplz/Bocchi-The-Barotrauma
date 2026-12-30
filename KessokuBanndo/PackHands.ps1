# Pack directly from Parts.png, keeping the vanilla hand pivot in place.
param($Canvas,$Source,$Region,[float]$X,[float]$Y,[float]$Width,[float]$Height)
$scale=1.125
# HumanDefaultRagdoll: right cell (272,160), left cell +64, origin (0.44,0.4).
$pivotX=272+64*0.44
$pivotY=160+48*0.4
# Snap the left edge to half a texel to limit horizontal drift in GDI+.
$left=[Math]::Round(2*($pivotX+($X-$pivotX)*$scale))/2
$top=$pivotY+($Y-$pivotY)*$scale
$crop=[Drawing.RectangleF]::new($Region[0],$Region[1],$Region[2],$Region[3])
foreach($offset in 0,64){
 $dest=[Drawing.RectangleF]::new(($left+$offset),$top,($Width*$scale),($Height*$scale))
 $Canvas.DrawImage($Source,$dest,$crop,[Drawing.GraphicsUnit]::Pixel)
}
