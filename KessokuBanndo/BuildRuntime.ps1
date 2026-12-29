param([Parameter(Mandatory)][string]$Game,[Parameter(Mandatory)][version]$Version,[Parameter(Mandatory)][string]$Dotnet)
$ErrorActionPreference='Stop'
$obj=[IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'Tests/obj')).FullName
$dir=Join-Path $obj ("runtime-"+[guid]::NewGuid())
[void][IO.Directory]::CreateDirectory($dir)
try {
$compiler=Get-ChildItem (Join-Path (Split-Path $Dotnet) 'sdk') -Directory | Where-Object {$_.Name -match '^\d+\.\d+\.\d+$' -and [version]$_.Name -ge [version]'8.0.100'} | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
if(!$compiler){throw 'Need a .NET SDK with Roslyn 8 or later'}
$csc=Join-Path $compiler.FullName 'Roslyn/bincore/csc.dll'
$refs=Get-ChildItem $game -File -Filter *.dll | Where-Object {$_.Name -match '^(System\.|mscorlib|netstandard|Barotrauma(Core)?\.|MonoGame\.Framework|0Harmony|Farseer.NetStandard|XNATypes|Microsoft.CSharp)' -and $_.Name -notmatch 'Native'} | ForEach-Object {"/reference:$($_.FullName)"}
@"
global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Threading.Tasks;
[assembly:System.Reflection.AssemblyVersion("$Version.0")]
[assembly:System.Reflection.AssemblyCompany("KessokuBanndo Motion")]
[assembly:System.Reflection.AssemblyMetadata("GameVersion","1.15.41.0")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("Tests")]
"@ | Set-Content "$dir\Global.cs"
& $Dotnet $csc /nologo /deterministic /nostdlib /nullable:enable /optimize /target:library /out:KessokuBanndo_Texture/Plugins/KessokuBanndoMotion.dll @refs "$dir\Global.cs" Source/Plugins/*.cs
if($LASTEXITCODE){throw 'dll'}
& $Dotnet $csc /nologo /deterministic /nostdlib /nullable:enable /optimize /target:exe "/out:$dir\Tests.dll" @refs /reference:KessokuBanndo_Texture/Plugins/KessokuBanndoMotion.dll "$dir\Global.cs" Tests/*.cs
if($LASTEXITCODE){throw 'tests'}
Copy-Item "$game\*.dll" $dir
Copy-Item "$game\Barotrauma.runtimeconfig.json" "$dir\Tests.runtimeconfig.json"
& .\Verify.ps1 -Game $Game
& $Dotnet "$dir\Tests.dll" $game
if($LASTEXITCODE){throw 'Tests failed'}
} finally {
 $scratch=Get-Item -LiteralPath $dir
 if($scratch.FullName -ne $dir -or $scratch.Parent.FullName -ne $obj -or $scratch.LinkType){throw 'Unexpected scratch path'}
 Remove-Item -LiteralPath $scratch.FullName -Recurse -Force
}
