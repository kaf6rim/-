#requires -Version 7
param([ValidateSet("contracts","crisis","rules","map","types")][string]$Case="contracts")
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$test=@{contracts='Contracts';crisis='Crisis';map='MapChecks';types='IdTests';rules='DesignTables'}[$Case]
$file=if($Case -eq 'types'){"$PSScriptRoot/IdTests.cs"}else{"$root/tools/unity/strategy/$test.cs"}
$files=(Get-ChildItem "$root/UnityStrategy/Assets/Fogvale/World" -Recurse -Filter '*.cs').FullName
$dest=Join-Path $root "reports/parallel/$Case-$(Get-Date -Format yyyyMMdd-HHmmss-fff)-$PID"
New-Item -ItemType Directory -Path $dest |Out-Null
Add-Type -Path ($files+@($file)) -CompilerOptions '/optimize+'
switch($Case) {
    'contracts' {[Contracts]::Run($dest)}
    'types' {[IdTests]::Run()}
    'crisis' {[Crisis]::Run($dest)}
    'map' {[MapChecks]::Run($dest,$false)}
    'rules' {[DesignTables].FullName}
}
"PASS $Case $dest"|Tee-Object "$dest/passed.txt"
