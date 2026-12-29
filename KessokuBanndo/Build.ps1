#requires -Version 7.0
param([Parameter(Mandatory)][string]$Game,[switch]$RepackArt,[switch]$Standard)
$ErrorActionPreference='Stop'
if(!$Standard){
 & "$PSScriptRoot/BuildCompat.ps1" -Game $Game -RepackArt:$RepackArt
 return
}
$Game=(Resolve-Path -LiteralPath $Game).Path
Push-Location $PSScriptRoot
try {
 $version=([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
 $gameVersion=([xml](Get-Content "$Game/Content/ContentPackages/Vanilla.xml" -Raw)).contentpackage.gameversion
 if($gameVersion -ne '1.15.41.0'){throw "Unsupported game version $gameVersion"}
 $dotnet=Join-Path $env:ProgramW6432 'dotnet/dotnet.exe'
 if($env:DOTNET_ROOT){$dotnet=Join-Path $env:DOTNET_ROOT 'dotnet.exe'}
 if(!(Test-Path -LiteralPath $dotnet)){$dotnet=(Get-Command dotnet).Source}
 $package=Join-Path $PSScriptRoot 'KessokuBanndo_Texture'
 $out=[IO.Path]::GetFullPath("$PSScriptRoot/../ModPackages")
 foreach($dir in $out,"$package/Config"){
  [void][IO.Directory]::CreateDirectory($dir)
 }
 & ./BuildArt.ps1 -Package $package -RepackArt:$RepackArt
 Copy-Item Source/Config/HairWhitelist.txt "$package/Config"
 Copy-Item Art/RyoYamada/Atlases/empty.png "$package/Textures"
 & ./BuildCharacter.ps1 -Game $Game -ModVersion $version
 & ./BuildRuntime.ps1 -Game $Game -Version $version -Dotnet $dotnet
 & ./Preview.ps1
 $zipPath=Join-Path $out "KessokuBanndo-$version-Windows.zip"
 $temp=Join-Path $out ("." + [guid]::NewGuid() + ".zip")
 try{
  # Windows can add hidden folder metadata to every directory in the workspace.
  $files=Get-ChildItem $package -File -Recurse -Force | Where-Object Name -ne 'desktop.ini'
  $writer=[IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create)
  try{
   foreach($file in $files){
    $name=[IO.Path]::GetRelativePath($PSScriptRoot,$file.FullName).Replace('\','/')
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($writer,$file.FullName,$name)
   }
  }finally{$writer.Dispose()}
  $archive=[IO.Compression.ZipFile]::OpenRead($temp)
  try{
   if($archive.Entries.Count -ne $files.Count){throw 'Unexpected archive size'}
   foreach($file in $files){
    $name=[IO.Path]::GetRelativePath($PSScriptRoot,$file.FullName).Replace('\','/')
    $entry=$archive.GetEntry($name)
    if(!$entry){throw "Missing $name"}
    $stream=$entry.Open()
    try{
     if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash){throw "Hash mismatch: $name"}
    }finally{$stream.Dispose()}
   }
  }finally{$archive.Dispose()}
  [IO.File]::Move($temp,$zipPath,$true)
 }finally{if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp}}
 Write-Host "PASS | $($files.Count) verified files, one package: $zipPath"
}finally{Pop-Location}
