param(
    [string]$Output = "reports/strategy/crisis/recheck-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$dest=Join-Path $root $Output
if(Test-Path -LiteralPath $dest){throw "Choose a fresh directory. Existing measurements in $dest are preserved."}
$sources=(Get-ChildItem "$root/UnityStrategy/Assets/Fogvale/World/*.cs","$PSScriptRoot/Crisis.cs").FullName
Add-Type -Path $sources -CompilerOptions '/optimize+'
[Crisis]::Run($dest)
Get-Content (Join-Path $dest 'summary.csv')
