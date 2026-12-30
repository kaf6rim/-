#requires -Version 7
param([string]$Output="reports/governance/contracts/run-$(Get-Date -Format 'yyyyMMdd-HHmmss-fff')",[string]$Editor='')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
. "$PSScriptRoot/editor.ps1"
Invoke-FogvaleProbe $root $Editor Contracts $Output
Get-Content (Join-Path $root "$Output/summary.csv")
