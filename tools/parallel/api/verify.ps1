#requires -Version 7
# Default is read-only. Only the integration owner refreshes the reviewed lock with -Write.
[CmdletBinding(DefaultParameterSetName='Check')]
param([string]$Editor='',
      [Parameter(ParameterSetName='Update')][switch]$Write,
      [Parameter(ParameterSetName='SelfTest')][switch]$Test)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
. "$root/tools/unity/strategy/editor.ps1"
$Editor=Resolve-FogvaleEditor $root $Editor
$sdk=Join-Path $Editor 'Data/DotNetSdk'
$compiler=(Get-ChildItem "$sdk/sdk/*/Roslyn/bincore/csc.dll" -File | Sort-Object FullName | Select-Object -Last 1).FullName
if (!$compiler) { throw 'Missing Unity SDK Roslyn compiler' }
$bin=Split-Path $compiler
$config=Join-Path $bin 'csc.runtimeconfig.json'
$tfm=(Get-Content -LiteralPath $config -Raw | ConvertFrom-Json).runtimeOptions.tfm
$pack=(Get-ChildItem "$sdk/packs/Microsoft.NETCore.App.Ref/*/ref/*" -Directory | Where-Object Name -eq $tfm | Sort-Object FullName | Select-Object -Last 1).FullName
if (!$pack) { throw "Missing Unity SDK reference pack $tfm" }
$dotnet=Join-Path $sdk 'dotnet.exe'
$dest=Join-Path $root "reports/parallel/api-$(Get-Date -Format yyyyMMdd-HHmmss-fff)-$PID"
New-Item -ItemType Directory -Path $dest | Out-Null
$app=Join-Path $dest 'ApiLock.dll'
$source=Join-Path $root 'UnityStrategy/Assets/Fogvale'
$managed=Join-Path $Editor 'Data/Managed/UnityEngine'
$lock=Join-Path $PSScriptRoot 'public.lock'
function Invoke-ApiLock([string]$Tree,[string]$File,[string]$Mode,[int]$Expected=0) {
    $result=& $dotnet exec --runtimeconfig $config $app $Tree $pack $managed $File $Mode
    $code=$LASTEXITCODE
    $result | Add-Content -LiteralPath "$dest/check.log"
    if ($code -ne $Expected) {
        $result | ForEach-Object { Write-Host $_ }
        throw "API lock exit $code, expected $Expected. Details in $dest/check.log"
    }
    $result
}
try {
    $refs=Get-ChildItem -LiteralPath $pack -File -Filter '*.dll' | ForEach-Object { "/reference:$($_.FullName)" }
    foreach ($lib in 'Microsoft.CodeAnalysis.dll','Microsoft.CodeAnalysis.CSharp.dll') {
        Copy-Item -LiteralPath (Join-Path $bin $lib) -Destination $dest
        $refs+="/reference:$(Join-Path $bin $lib)"
    }
    & $dotnet $compiler /nologo /noconfig /nostdlib+ /optimize+ /target:exe "/out:$app" $refs "$PSScriptRoot/ApiLock.cs"
    if ($LASTEXITCODE) { throw 'API lock compilation failed' }
    if ($Test) {
        . "$PSScriptRoot/changes.ps1"
    } elseif ($Write) {
        Invoke-ApiLock $source $lock '--write'
    } else {
        Invoke-ApiLock $source $lock '--check'
    }
} finally {
    foreach ($name in 'ApiLock.dll','Microsoft.CodeAnalysis.dll','Microsoft.CodeAnalysis.CSharp.dll') {
        $path=Join-Path $dest $name
        if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path }
    }
}
