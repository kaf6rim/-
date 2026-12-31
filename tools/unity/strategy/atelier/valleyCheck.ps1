#requires -Version 7
param([Parameter(Mandatory)][string]$Editor,[Parameter(Mandatory)][string]$Assemblies,[Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
# Input from tools/parallel/smoke.ps1 -Case contracts. Use a freshly compiled directory.
$dir=(New-Item -ItemType Directory $Output).FullName
$sdk="$Editor/Data/DotNetSdk"
$csc=(Get-ChildItem -Path "$sdk/sdk/*/Roslyn/bincore/csc.dll" | Sort-Object FullName |Select-Object -Last 1).FullName
$tfm=(Get-Content (Join-Path (Split-Path $csc) csc.runtimeconfig.json) -Raw|ConvertFrom-Json).runtimeOptions.tfm
$pack=Get-ChildItem "$sdk/packs/Microsoft.NETCore.App.Ref/*/ref/$tfm"|Sort-Object FullName|Select-Object -Last 1
$libs=Get-ChildItem -Path "$Assemblies/Fogvale.*.dll"
$libs|Copy-Item -Destination $dir
Copy-Item -LiteralPath "$Assemblies/Contracts.runtimeconfig.json" -Destination "$dir/Survey.runtimeconfig.json"
$refs=@($libs)+@(Get-ChildItem -Path "$($pack.FullName)/*.dll")|ForEach-Object {"/reference:$($_.FullName)"}
& "$sdk/dotnet.exe" $csc /nologo /noconfig /nostdlib+ /target:exe "/out:$dir/Survey.dll" $refs "$PSScriptRoot/valleyCheck.cs"
if($LASTEXITCODE){throw 'Compile survey'}
& "$sdk/dotnet.exe" "$dir/Survey.dll" |Tee-Object -FilePath "$dir/towns.csv"
if($LASTEXITCODE){throw 'Survey failed'}
