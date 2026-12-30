#requires -Version 7
param([string]$Output='reports/strategy/travel',[string]$Editor='')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
. "$PSScriptRoot/editor.ps1"
$prior=$env:DOTNET_PROCESSOR_COUNT
try {
    $env:DOTNET_PROCESSOR_COUNT='1'
    Invoke-FogvaleProbe $root $Editor Travel $Output
} finally { $env:DOTNET_PROCESSOR_COUNT=$prior }
