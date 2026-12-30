#requires -Version 7.0
param([string]$Editor='', [switch]$Check)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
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
$temp=[IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())))
$app=Join-Path $temp.FullName 'WorldGraph.dll'
try {
    $manifest=Join-Path $temp.FullName 'assemblies.json'
    & python -B "$PSScriptRoot/assemblies.py" | Set-Content -LiteralPath $manifest -Encoding utf8
    if ($LASTEXITCODE) { throw 'Assembly discovery failed' }
    # Run against the SDK's own Roslyn binaries. No NuGet or project restore.
    $refs=Get-ChildItem -LiteralPath $pack -File -Filter '*.dll' | ForEach-Object { "/reference:$($_.FullName)" }
    foreach ($lib in 'Microsoft.CodeAnalysis.dll','Microsoft.CodeAnalysis.CSharp.dll') {
        Copy-Item -LiteralPath (Join-Path $bin $lib) -Destination $temp.FullName
        $refs+="/reference:$(Join-Path $bin $lib)"
    }
    & $dotnet $compiler /nologo /noconfig /nostdlib+ /optimize+ /target:exe "/out:$app" $refs "$PSScriptRoot/WorldGraph.cs"
    if ($LASTEXITCODE) { throw 'WorldGraph compilation failed' }
    $mode=if ($Check) { '--check' } else { '--write' }
    & $dotnet exec --runtimeconfig $config $app $root $pack $mode $manifest
    if ($LASTEXITCODE) { throw 'World dependency check failed' }
} finally {
    foreach ($name in 'assemblies.json','WorldGraph.dll','Microsoft.CodeAnalysis.dll','Microsoft.CodeAnalysis.CSharp.dll') {
        $path=Join-Path $temp.FullName $name
        if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path }
    }
    [IO.Directory]::Delete($temp.FullName)
}
