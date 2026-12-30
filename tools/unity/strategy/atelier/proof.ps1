param([Parameter(Mandatory)][string]$Pass,[string]$Editor="",[switch]$RunOnly,[int]$Seed=38)
$ErrorActionPreference="Stop"
$root=(Resolve-Path "$PSScriptRoot/../../../..").Path
. "$PSScriptRoot/../editor.ps1"
$Editor=Resolve-FogvaleEditor $root $Editor
if($Pass -notmatch '^[a-zA-Z0-9_-]+$'){throw 'Bad build name'}
$project="$root/UnityStrategy"
$player="$project/Builds/$Pass/FogvaleStrategy.exe"
$dir="$root/reports/atelier/$Pass-$Seed"
New-Item -ItemType Directory -Path $dir | Out-Null
python -B "$root/tools/governance/local_assets.py" verify
if($LASTEXITCODE){throw 'Restore local inputs'}
if(!$RunOnly){
    if(Test-Path $player){throw 'Preserve player'}
    $p=Start-Process -FilePath "$Editor/Unity.exe" -ArgumentList "-batchmode -nographics -quit -projectPath `"$project`" -executeMethod Fogvale.Editor.Workshop.Build -fvBuildField -fvArtBuild $Pass -logFile `"$dir/build.log`"" -WindowStyle Hidden -PassThru -Wait
    Select-String -Path "$dir/build.log" -Pattern 'WORKSHOP_|FOGVALE_LINKS|Windows build|error CS|Shader error|Exception:|BuildFailed' | Select-Object -Last 13
    if($p.ExitCode -or !(Test-Path $player)){throw "Build failed $dir"}
}
$p=Start-Process -FilePath $player -ArgumentList "-force-d3d11 -screen-fullscreen 0 -screen-width 1500 -screen-height 900 -fvQuality standard -seed $Seed -landscape plains -fvArtProof `"$dir`" -fvRecords `"$dir`" -logFile `"$dir/player.log`"" -WindowStyle Hidden -PassThru
if(!$p.WaitForExit(180000)){throw "Timeout $dir"}
Select-String -Path "$dir/player.log" -Pattern 'ART_COMPLETE|Exception|Error|Failed' | Select-Object -Last 12
if($p.ExitCode -or !(Select-String -Quiet -Path "$dir/player.log" -Pattern 'ART_COMPLETE')){throw "Player failed $dir"}
