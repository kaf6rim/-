#requires -Version 7
param([ValidateSet("contracts","crisis","rules","map","types")][string]$Case="contracts",[string]$Editor="")
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
. "$root/tools/unity/strategy/editor.ps1"
$homeDir=Resolve-FogvaleEditor $root $Editor
if($Case -eq 'rules'){
    & "$root/tools/unity/strategy/tables.ps1" -Editor $homeDir -Check
    return
}
$test=@{contracts='Contracts';crisis='Crisis';map='MapChecks';types='IdTests'}[$Case]
$dest=Join-Path $root "reports/parallel/$Case-$(Get-Date -Format yyyyMMdd-HHmmss-fff)-$PID"
Invoke-FogvaleProbe $root $homeDir $test $dest
"PASS $Case $dest" | Tee-Object "$dest/passed.txt"
