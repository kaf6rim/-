#requires -Version 7
param([string]$Editor='')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
. "$root/tools/unity/strategy/editor.ps1"
$homeDir=Resolve-FogvaleEditor $root $Editor
$dest=Join-Path $root "reports/parallel/ai-$(Get-Date -Format yyyyMMdd-HHmmss-fff)-$PID"
python -B "$root/tools/governance/compile.py" --editor $homeDir --test Isolation --output $dest
if($LASTEXITCODE){throw "Faction isolation failed"}
"PASS isolation $dest" | Tee-Object "$dest/passed.txt"
