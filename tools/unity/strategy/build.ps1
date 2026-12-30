param([string]$Editor="")
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
. "$PSScriptRoot/editor.ps1"
$Editor=Resolve-FogvaleEditor $root $Editor
$project=Join-Path $root 'UnityStrategy'
if(Test-Path "$project/Builds/Strategy"){throw 'Preserve the current player. Build from a fresh checkout.'}
python -B "$root/tools/governance/local_assets.py" verify
if($LASTEXITCODE){throw 'Check local inputs'}
$log=Join-Path $root 'reports/strategy/build.log'
New-Item -ItemType Directory -Force (Split-Path $log)|Out-Null
$p=Start-Process -FilePath "$Editor\Unity.exe" -ArgumentList "-batchmode -nographics -quit -projectPath `"$project`" -executeMethod Fogvale.Editor.ProjectSetup.Build -fvBuildField -logFile `"$log`"" -PassThru -WindowStyle Hidden
if(!$p.WaitForExit(450000)){throw 'Editor did not complete'}
if($p.ExitCode -or !(Select-String -Path $log -Pattern 'FOGVALE_LINKS_OK' -Quiet) -or (Select-String -Path $log -Pattern 'Shader error|error CS|BuildFailedException' -Quiet)){throw "Build failed. See $log"}
Get-Item "$project/Builds/Strategy/FogvaleStrategy.exe"
