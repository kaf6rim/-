#requires -Version 7
param(
    [Parameter(Mandatory)][ValidatePattern('^[a-zA-Z0-9_,]+$')][string]$Models,
    [string]$Blockbench=$env:FOGVALE_BLOCKBENCH,
    [switch]$Rebuild
)
$ErrorActionPreference='Stop'
if(!$Blockbench){throw 'Set FOGVALE_BLOCKBENCH to the installed Blockbench.exe'}
$exe=(Resolve-Path -LiteralPath $Blockbench).Path
if((Split-Path $exe -Leaf) -ne 'Blockbench.exe'){throw 'Expected Blockbench.exe'}
$root=(Resolve-Path "$PSScriptRoot/../../../..").Path
$dir=Join-Path $root "reports/atelier/blockbench-$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
$mode=if($Rebuild){'rebuild'}else{'export'}
New-Item -ItemType Directory -Path "$dir/profile" | Out-Null
Push-Location $root
try{
    Write-Output "$dir ($mode)"
    $arg='--userData "'+"$dir\profile"+'" --remote-debugging-address=127.0.0.1 --remote-debugging-port=0 --disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows'
    $app=Start-Process -FilePath $exe -ArgumentList $arg -WindowStyle Hidden -PassThru
    node "$PSScriptRoot/drive.mjs" $dir $Models $exe $mode | Tee-Object -FilePath "$dir/export.txt"
    if($LASTEXITCODE){throw "Blockbench export failed in $dir"}
}finally{
    if($app -and !$app.WaitForExit(4000)){[void]$app.CloseMainWindow()}
    Pop-Location
}
