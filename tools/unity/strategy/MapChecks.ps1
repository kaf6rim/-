param([string]$Output='reports/strategy/maps',[switch]$Sweep)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$dest=Join-Path $root $Output
if(Test-Path -LiteralPath $dest){ throw 'Choose a fresh output path' }
$files=(Get-ChildItem "$root/UnityStrategy/Assets/Fogvale/World/*.cs","$PSScriptRoot/MapChecks.cs").FullName
Add-Type -Path $files -CompilerOptions /optimize+
New-Item -ItemType Directory -Path $dest | Out-Null
Get-FileHash -Path $files | Select-Object Hash,@{Name='Name';Expression={Split-Path $_.Path -Leaf}} | Export-Csv "$dest/sources.csv" -NoTypeInformation
[MapChecks]::Run($dest,$Sweep.IsPresent)
