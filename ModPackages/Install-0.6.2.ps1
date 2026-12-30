param([string]$Game='D:\steam_here\steamapps\common\Barotrauma')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=Join-Path $PSScriptRoot 'Compat\KessokuBanndo-Compat-0.6.2-Windows.zip'
if((Get-FileHash -LiteralPath $zip).Hash -ne '0A5BEAFD9DBEE6AF59A0F912001C94EE8A08974EF08D1BD20554FA37C2A41633'){throw 'Unexpected package checksum.'}
if(Get-Process -Name Barotrauma,DedicatedServer -ErrorAction SilentlyContinue){throw 'Close Barotrauma and DedicatedServer first.'}
$gameRoot=(Get-Item -LiteralPath $Game).FullName
if(!(Test-Path -LiteralPath "$gameRoot\Barotrauma.dll")){throw 'Check game directory.'}
$local=Get-Item -LiteralPath "$gameRoot\LocalMods"
$target=Join-Path $local.FullName 'KessokuBanndo_Compat'
if($local.LinkType){throw 'Unexpected LocalMods link.'}
$backup=Join-Path $gameRoot ('ModBackups\KB-before-0.6.2-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$previous=Join-Path $backup 'Previous'
$old=Test-Path -LiteralPath $target
if($old){
    if((Get-Item -LiteralPath $target).LinkType -or (Get-ChildItem -LiteralPath $target -Recurse -Force -Attributes ReparsePoint)){throw 'Unexpected link in old package.'}
    if(([xml](Get-Content -LiteralPath "$target\filelist.xml" -Raw)).contentpackage.name -ne 'kessoku banndo - Compat'){throw 'Unexpected local package.'}
    if(Test-Path -LiteralPath $backup){throw 'Backup already exists.'}
    [void][IO.Directory]::CreateDirectory($backup)
    Copy-Item -LiteralPath $target -Destination $previous -Recurse -Force
    Write-Host "Backup saved to $previous"
}
$scratch=(Get-Item -LiteralPath ([IO.Path]::GetTempPath())).FullName.TrimEnd([IO.Path]::DirectorySeparatorChar)
$temp=Join-Path $scratch ('kb-install-'+[guid]::NewGuid())
$pack=Join-Path $temp 'KessokuBanndo_Compat'
try {
    [IO.Compression.ZipFile]::ExtractToDirectory($zip,$temp)
    foreach($pic in 'preview.png','preview-2.png'){
        $source=Join-Path (Split-Path -Parent $PSScriptRoot) 'KessokuBanndo\preview.png'
        if($old -and (Test-Path -LiteralPath "$previous\$pic")){$source="$previous\$pic"}
        if(Test-Path -LiteralPath $source){Copy-Item -LiteralPath $source -Destination "$pack\$pic"}
    }
    if($old -and (Test-Path -LiteralPath "$previous\Config\HairWhitelist.txt")){
        Copy-Item -LiteralPath "$previous\Config\HairWhitelist.txt" -Destination "$pack\Config\HairWhitelist.txt" -Force
    }
    if(Get-Process -Name Barotrauma,DedicatedServer -ErrorAction SilentlyContinue){throw 'Game started during preparation. Install cancelled.'}
    $files=Get-ChildItem -LiteralPath $pack -File -Recurse | Where-Object Name -ne 'desktop.ini'
    foreach($file in $files){
        $dest=Join-Path $target $file.FullName.Substring($pack.Length+1)
        [void][IO.Directory]::CreateDirectory((Split-Path -Parent $dest))
        Copy-Item -LiteralPath $file.FullName -Destination $dest -Force
        if((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $dest).Hash){throw "Mismatch at $dest"}
    }
    Write-Host "Verified $($files.Count) files at $target"
    $config=Join-Path $gameRoot 'config_player.xml'
    if(Test-Path -LiteralPath $config){
        $xml=[xml](Get-Content -LiteralPath $config -Raw)
        $active=$xml.SelectNodes('//@path') | Where-Object { $_.Value -match 'LocalMods[\\/]KessokuBanndo_Compat[\\/]filelist\.xml$' -and $_.SelectSingleNode('ancestor::regularpackages') }
        if($active){Write-Host 'Local compatible pack enabled in config_player.xml.'}
        else{Write-Host 'Check that kessoku banndo - Compat is enabled in the game.'}
    }else{Write-Host 'No player config found. Enable kessoku banndo - Compat in the game.'}
} finally {
    if(Test-Path -LiteralPath $temp){
        $dir=Get-Item -LiteralPath $temp
        if($dir.Parent.FullName -ne $scratch -or $dir.Name -notmatch '^kb-install-[0-9a-f-]{36}$' -or $dir.FullName -ne $temp -or $dir.LinkType -or (Get-ChildItem -LiteralPath $temp -Force -Recurse -Attributes ReparsePoint)){throw 'Unexpected staging folder.'}
        Remove-Item -LiteralPath $dir.FullName -Recurse -Force
    }
}
