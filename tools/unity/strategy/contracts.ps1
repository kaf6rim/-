#requires -Version 7
param([string]$Output="reports/governance/contracts/run-$(Get-Date -Format 'yyyyMMdd-HHmmss-fff')")
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$dest=Join-Path $root $Output
if(Test-Path -LiteralPath $dest){throw 'Choose a fresh output path'}
$files=(Get-ChildItem "$root/UnityStrategy/Assets/Fogvale/World/*.cs","$PSScriptRoot/Contracts.cs").FullName
New-Item -ItemType Directory -Path $dest | Out-Null
Get-FileHash -Path ($files+@($PSCommandPath)) | Select-Object Hash,@{Name='Name';Expression={Split-Path $_.Path -Leaf}} | Export-Csv "$dest/sources.csv" -NoTypeInformation
Add-Type -Path $files -CompilerOptions /optimize+
[Contracts]::Run($dest)
Get-Content "$dest/summary.csv"
