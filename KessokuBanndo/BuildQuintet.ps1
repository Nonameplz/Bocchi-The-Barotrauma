# Former entry point for the five-character package.
param([Parameter(Mandatory)][string]$Game,[switch]$RepackArt,[switch]$Standard)
& "$PSScriptRoot/Build.ps1" @PSBoundParameters
