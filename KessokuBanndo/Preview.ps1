$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
Add-Type -AssemblyName System.Drawing
[xml]$data=Get-Content KessokuBanndo_Texture\Ragdolls\HumanDefaultRagdoll.xml -Raw
$rig=$data.Ragdoll
$body=[Drawing.Bitmap]::FromFile((Resolve-Path 'KessokuBanndo_Texture\Textures\femaleryoyamada.png').Path)
$face=[Drawing.Bitmap]::FromFile((Resolve-Path 'KessokuBanndo_Texture\Textures\femaleryoyamada_heads.png').Path)
$view=New-Object Drawing.Bitmap(1100,850)
$g=[Drawing.Graphics]::FromImage($view)
$g.Clear([Drawing.ColorTranslator]::FromHtml('#192535'))
$g.InterpolationMode='HighQualityBicubic'
$g.PixelOffsetMode='HighQuality'
$g.TextRenderingHint='AntiAliasGridFit'
$txt=New-Object Drawing.Font('Segoe UI',15,[Drawing.FontStyle]::Bold)
$label=New-Object Drawing.Font('Segoe UI',11)
$g.DrawString('RYO YAMADA  /  STATIC',$txt,[Drawing.Brushes]::LightSkyBlue,30,22)
$g.DrawString('BAROTRAUMA     +     OFFLINE RIG PREVIEW',$label,[Drawing.Brushes]::LightSteelBlue,735,28)
$g.DrawLine([Drawing.Pens]::SlateGray,31,65,1069,65)
function Rotate-Point($str,$degrees){
 $v=$str.Split(',')
 $x=[double]$v[0]; $y=-[double]$v[1]
 $a=$degrees*[Math]::PI/180
 @(($x*[Math]::Cos($a)-$y*[Math]::Sin($a)),($x*[Math]::Sin($a)+$y*[Math]::Cos($a)))
}
function Draw-Pose($center,[int]$dir,$name,$pose){
 $g.DrawString($name,$label,[Drawing.Brushes]::LightSteelBlue,($center-40),792)
 $angle=@{}; $loc=@{0=@(0,0)}
 foreach ($l in $rig.limb){ $angle[[int]$l.id]=[double]$pose[$l.Type] }
 for($i=0;$i -lt 6;$i++){
  foreach($j in $rig.Joint){
   $a=[int]$j.limb1;$b=[int]$j.limb2
   if(!$loc.ContainsKey($a)){continue}
   $start=Rotate-Point $j.limb1anchor $angle[$a]
   $end=Rotate-Point $j.limb2anchor $angle[$b]
   $loc[$b]=@(($loc[$a][0]+$start[0]-$end[0]),($loc[$a][1]+$start[1]-$end[1]))
  }
 }
 if($loc.Count -ne 15){throw "Missing joints"}
 foreach($l in ($rig.limb | Sort-Object {[double]$_.sprite.Depth} -Descending)){
  $n=[int]$l.id; $scale=[float]$l.scale
  $im=if ($n -eq 1){$face}else{$body}
  $rect=[int[]]$l.sprite.SourceRect.Split(',')
  $o=[double[]]$l.sprite.Origin.Split(',')
  $g.ResetTransform()
  $g.TranslateTransform($center,317)
  $g.ScaleTransform(($dir*1.85),1.85)
  $g.TranslateTransform($loc[$n][0],$loc[$n][1])
  $g.RotateTransform($angle[$n])
  $g.ScaleTransform($scale,$scale)
  $r=[Drawing.RectangleF]::new((-$rect[2]*$o[0]),(-$rect[3]*$o[1]),$rect[2],$rect[3])
  $g.DrawImage($im,$r,[Drawing.RectangleF]::new($rect[0],$rect[1],$rect[2],$rect[3]),[Drawing.GraphicsUnit]::Pixel)
 }
 $g.ResetTransform()
}
Draw-Pose 185 1 '01    IDLE' @{RightArm=-5;RightForearm=-4;LeftArm=-12;LeftForearm=-12;LeftThigh=-6;LeftLeg=1;RightThigh=1;RightLeg=5}
Draw-Pose 525 1 '02    STRIDE' @{Torso=4;Head=3;RightArm=16;RightForearm=-5;LeftArm=-24;LeftForearm=-38;LeftThigh=13;LeftLeg=28;LeftFoot=23;RightThigh=-29;RightLeg=-12}
Draw-Pose 885 -1 '03    REACH' @{Torso=4;Head=6;RightArm=-56;RightForearm=-98;RightHand=-95;LeftArm=-44;LeftForearm=-80;LeftHand=-78;LeftThigh=7;LeftLeg=8;RightThigh=-12;RightLeg=0}
$g.Dispose()
$previewDir=Join-Path $PSScriptRoot '参考图/山田凉/静态参考'
[void][IO.Directory]::CreateDirectory($previewDir)
$view.Save((Join-Path $previewDir 'Preview.png'),[Drawing.Imaging.ImageFormat]::Png)
$view.Dispose(); $body.Dispose(); $face.Dispose()


