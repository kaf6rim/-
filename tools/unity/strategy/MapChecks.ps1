#requires -Version 7
param([string]$Output='reports/strategy/maps',[switch]$Sweep,[string]$Editor='')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
. "$PSScriptRoot/editor.ps1"
$options=@()
if ($Sweep){ $options+='--sweep' }
Invoke-FogvaleProbe $root $Editor MapChecks $Output $options
