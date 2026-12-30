param([string]$Output='reports/strategy/travel',[string]$Editor="")
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
. "$PSScriptRoot/editor.ps1"
$Editor=Resolve-FogvaleEditor $root $Editor
$dest=Join-Path $root $Output
if(Test-Path -LiteralPath $dest){throw 'Use a fresh directory.'}
New-Item -ItemType Directory -Path $dest -Force | Out-Null
$sdk="$Editor/Data/DotNetSdk"
$compiler=(Get-ChildItem "$sdk/sdk/*/Roslyn/bincore/csc.dll" | Select-Object -Last 1).FullName
$refs=(Get-ChildItem "$sdk/packs/Microsoft.NETCore.App.Ref/*/ref/net10.0/*.dll").FullName | ForEach-Object { "/reference:$_" }
$src=(Get-ChildItem "$root/UnityStrategy/Assets/Fogvale/World/*.cs","$PSScriptRoot/../BalanceWorks.cs","$PSScriptRoot/Travel.cs").FullName
$dotnet="$sdk/dotnet.exe"
$prior=$env:DOTNET_PROCESSOR_COUNT
try{
    $env:DOTNET_PROCESSOR_COUNT='1'
    & $dotnet $compiler /nologo /noconfig /nostdlib+ /langversion:latest /optimize+ /target:exe /main:Travel "/out:$dest/Travel.dll" $refs $src
    if($LASTEXITCODE){throw 'Compile failed'}
    '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}' | Set-Content "$dest/Travel.runtimeconfig.json"
    Get-FileHash -Path $src | Select-Object Hash,@{Name='File';Expression={Split-Path $_.Path -Leaf}} | Export-Csv "$dest/sources.csv" -NoTypeInformation
    & $dotnet "$dest/Travel.dll" $dest
    if($LASTEXITCODE){throw 'Trial failed'}
}finally{$env:DOTNET_PROCESSOR_COUNT=$prior}
