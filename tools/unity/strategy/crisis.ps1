#requires -Version 7
param([string]$Output="reports/strategy/crisis/recheck-$(Get-Date -Format 'yyyyMMdd-HHmmss')",[string]$Editor='')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
. "$PSScriptRoot/editor.ps1"
Invoke-FogvaleProbe $root $Editor Crisis $Output
Get-Content (Join-Path $root "$Output/summary.csv")
