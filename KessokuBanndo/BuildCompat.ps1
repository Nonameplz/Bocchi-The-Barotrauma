#requires -Version 7.0
param([Parameter(Mandatory)][string]$Game,[switch]$RepackArt)
$ErrorActionPreference='Stop'
$Game=(Resolve-Path -LiteralPath $Game).Path
$version=([xml](Get-Content "$PSScriptRoot/Directory.Build.props" -Raw)).Project.PropertyGroup.Version
$output=[IO.Directory]::CreateDirectory("$PSScriptRoot/../ModPackages/Compat").FullName
# Build outside the desktop folder so Windows cannot inject desktop.ini into the package.
$scratch=(Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd([IO.Path]::DirectorySeparatorChar)
$work=[IO.Directory]::CreateDirectory("$scratch/kb-build-$([guid]::NewGuid())").FullName
$pack="$work/KessokuBanndo_Compat"
Push-Location $PSScriptRoot
try{
 $vanilla=([xml](Get-Content "$Game/Content/ContentPackages/Vanilla.xml" -Raw)).contentpackage
 if($vanilla.gameversion -ne '1.15.41.0'){throw 'Expected Barotrauma 1.15.41.0'}
 $dotnet=Join-Path $env:ProgramW6432 'dotnet'
 if($env:DOTNET_ROOT){$dotnet=$env:DOTNET_ROOT}
 $sdk=Get-ChildItem "$dotnet/sdk" -Directory | Where-Object {$_.Name -match '^\d+\.\d+\.\d+$' -and [version]$_.Name -ge [version]'8.0.100'} | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
 if(!$sdk){throw 'Need x64 .NET SDK 8 or later'}
 $csc=Join-Path $sdk.FullName 'Roslyn/bincore/csc.dll'
 foreach($dir in 'Config','Plugins'){[void][IO.Directory]::CreateDirectory("$pack/$dir")}
 & ./BuildArt.ps1 -Package $pack -RepackArt:$RepackArt
 # Decode the exact staged heads for the offline renderer without a graphics device.
 Add-Type -AssemblyName System.Drawing
 $faces=[IO.Directory]::CreateDirectory("$work/FaceTests").FullName
 foreach($name in 'Hitori','RyoYamada','Kita','Nijika','Seika'){
    $paths=@("$pack/$name/HeadMotion.png","$pack/$name/HeadShort.png","$pack/Textures/female$($name.ToLowerInvariant())_heads.png")
    if($name -eq 'RyoYamada'){$paths+=@("$pack/$name/HeadLeft.png","$pack/$name/HeadLeftShort.png")}
    foreach($path in $paths){
       $profile=if($path -like '*HeadLeft*'){'RyoLeft'}elseif($name -eq 'RyoYamada'){'Ryo'}else{$name}
       $image=[Drawing.Bitmap]::FromFile($path)
       try{
          if($image.Width -ne 128 -or $image.Height -ne 128){throw "Unexpected head dimensions $path"}
          $data=$image.LockBits([Drawing.Rectangle]::new(0,0,128,128),'ReadOnly','Format32bppArgb')
          try{
             $bytes=[byte[]]::new(65536)
             if($data.Stride -ne 512){throw "Invalid stride $path"}
             [Runtime.InteropServices.Marshal]::Copy($data.Scan0,$bytes,0,$bytes.Length)
             [IO.File]::WriteAllBytes("$faces/$profile.$([IO.Path]::GetFileNameWithoutExtension($path)).bgra",$bytes)
          }finally{$image.UnlockBits($data)}
       }finally{$image.Dispose()}
    }
 }
 Copy-Item Source/Config/HairWhitelist.txt "$pack/Config"
 $rigPath=Join-Path $Game 'Content/Characters/Human/Ragdolls/HumanDefaultRagdoll.xml'
 [xml]$rig=Get-Content -LiteralPath $rigPath -Raw
 [xml]$profiles='<Profiles/>'
 $names='Hitori','RyoYamada','Kita','Nijika','Seika'
 for($i=0;$i -lt $names.Count;$i++){
    $name=$names[$i]
    $id=$name.ToLowerInvariant()
    # Stable save tags, independent of the live position in the head selector.
    $head=$profiles.CreateElement('Head')
    $head.SetAttribute('tags',"head$($i+17),female,$id")
    $head.SetAttribute('sheetindex','0,0')
    [void]$profiles.DocumentElement.AppendChild($head)
 }
 foreach($limb in $rig.Ragdoll.limb){
    $part=$profiles.CreateElement('Limb')
    $part.SetAttribute('type',$limb.Type)
    $part.SetAttribute('rect',$limb.sprite.SourceRect)
    [void]$profiles.DocumentElement.AppendChild($part)
 }
 $profiles.Save("$pack/Config/Profiles.xml")
 [xml]$list='<contentpackage name="kessoku banndo - Compat" corepackage="false"><PluginInfo file="%ModDir%/Plugins/PluginInfo.xml"/></contentpackage>'
 $list.contentpackage.SetAttribute("gameversion",$vanilla.gameversion)
 $list.contentpackage.SetAttribute("modversion",$version)
 $list.Save("$pack/filelist.xml")
 [xml]$plugin='<PluginInfo notsyncedinmultiplayer="false"/>'
 @"
global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Threading.Tasks;
[assembly:System.Reflection.AssemblyVersion("$version.0")]
[assembly:System.Reflection.AssemblyCompany("KessokuBanndo Motion")]
[assembly:System.Reflection.AssemblyMetadata("GameVersion","1.15.41.0")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("CompatTests")]
"@ | Set-Content "$work/Global.cs"
 Copy-Item "$Game/*.dll" $work
 # The existing motion regression suite reads the reference skeleton from disk.
 [void][IO.Directory]::CreateDirectory("$work/KessokuBanndo_Texture/Ragdolls")
 Copy-Item -LiteralPath $rigPath -Destination "$work/KessokuBanndo_Texture/Ragdolls"
 foreach($target in 'Client','Server'){
    $binary=if($target -eq 'Client'){'Barotrauma'}else{'DedicatedServer'}
    $library="KessokuBanndoCompat$target.dll"
    $assembly=$plugin.CreateElement('MainAssemblyInfo')
    $assembly.SetAttribute('assemblypath',"%ModDir%/Plugins/$library")
    $assembly.SetAttribute('platforms','Windows')
    $assembly.SetAttribute('targets',$target)
    [void]$plugin.DocumentElement.AppendChild($assembly)
    $argsList=@('/nologo','/deterministic','/nostdlib','/nullable:enable','/optimize','/define:KB_COMPAT')
    $files=@("$work/Global.cs","Source/Compat/AppendHeads.cs")
    if($target -eq 'Client'){$files+='Source/Plugins/*.cs'}else{$argsList+='/define:KB_SERVER'}
    $refs=Get-ChildItem $Game -File -Filter *.dll | Where-Object {$_.Name -match '^(System\.|mscorlib|netstandard|BarotraumaCore\.|MonoGame\.Framework|0Harmony|Farseer.NetStandard|XNATypes|Microsoft.CSharp)' -and $_.Name -notmatch 'Native'} | ForEach-Object {"/reference:$($_.FullName)"}
    $refs+="/reference:$Game/$binary.dll"
    & "$dotnet/dotnet.exe" $csc @argsList /target:library "/out:$pack/Plugins/$library" @refs @files
    if($LASTEXITCODE){throw "$target compile failed"}
    $tests=@("$work/Global.cs",'Tests/Compat/Checks.cs')
    if($target -eq 'Client'){$tests+='Tests/*.cs'}
    & "$dotnet/dotnet.exe" $csc @argsList /target:exe /main:TestCompat "/out:$work/CompatTests.dll" @refs "/reference:$pack/Plugins/$library" @tests
    if($LASTEXITCODE){throw "$target tests compile failed"}
    Copy-Item "$Game/$binary.runtimeconfig.json" "$work/CompatTests.runtimeconfig.json" -Force
    Push-Location -LiteralPath $work
    try{
      & "$dotnet/dotnet.exe" "$work/CompatTests.dll" $Game "$pack/Plugins/$library"
      if($LASTEXITCODE){throw "$target tests failed"}
    }finally{Pop-Location}
 }
 $plugin.Save("$pack/Plugins/PluginInfo.xml")
 $temp="$work/verified.zip"
 [IO.Compression.ZipFile]::CreateFromDirectory($pack,$temp,[IO.Compression.CompressionLevel]::Optimal,$true)
 $archive=[IO.Compression.ZipFile]::OpenRead($temp)
 try{
   $files=Get-ChildItem $pack -File -Recurse -Force
   if($archive.Entries.Count -ne $files.Count -or $files.Count -ne 52){throw "Unexpected file count $($files.Count)"}
   foreach($file in $files){
     $entry=$archive.GetEntry([IO.Path]::GetRelativePath($work,$file.FullName).Replace('\','/'))
     $stream=$entry.Open()
     try{if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash){throw "Zip mismatch $entry"}}
     finally{$stream.Dispose()}
   }
 }finally{$archive.Dispose()}
 $zip="$output/KessokuBanndo-Compat-$version-Windows.zip"
 [IO.File]::Move($temp,$zip,$true)
 Get-FileHash $zip | Format-List Path,Hash
}finally{
 Pop-Location
 $check=Get-Item -LiteralPath $work
 if($check.Parent.FullName -ne $scratch -or $check.Name -notmatch '^kb-build-[0-9a-f-]{36}$' -or $check.LinkType -or (Get-ChildItem -LiteralPath $work -Force -Recurse -Attributes ReparsePoint)){throw 'Unexpected staging folder'}
 Remove-Item -LiteralPath $check.FullName -Recurse -Force
}
