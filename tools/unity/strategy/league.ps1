param([string]$Output='reports/strategy/sim',[string]$Editor="",[string[]]$Cases=@('2:512:7:mountains','3:512:38:plains','4:512:101:mixed','5:1024:3521958119:canyon','6:1024:3932389379:plains'),[int]$Limit=2400,[int]$Parallel=3,[string]$Plans='Armor,Engineering,Air,Recon,Rush,Economy')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
. "$PSScriptRoot/editor.ps1"
$Editor=Resolve-FogvaleEditor $root $Editor
$dest=Join-Path $root $Output
if(Test-Path $dest){throw 'Provide a fresh path'}
New-Item -ItemType Directory -Path $dest -Force|Out-Null
$sdk="$Editor/Data/DotNetSdk"
$compiler=(Get-ChildItem "$sdk/sdk/*/Roslyn/bincore/csc.dll" | Select-Object -Last 1).FullName
$refs=(Get-ChildItem "$sdk/packs/Microsoft.NETCore.App.Ref/*/ref/net10.0/*.dll").FullName | ForEach-Object { "/reference:$_" }
$src=(Get-ChildItem "$root/UnityStrategy/Assets/Fogvale/World/*.cs").FullName
$dotnet="$sdk/dotnet.exe"
$program="$dest/League.dll"
& $dotnet $compiler /nologo /noconfig /nostdlib+ /langversion:latest /optimize+ /target:exe "/out:$program" $refs $src "$PSScriptRoot/League.cs"
if($LASTEXITCODE){throw "Compile failed"}
'{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}' | Set-Content "$dest/League.runtimeconfig.json"
Get-FileHash -Path ($src+@("$PSScriptRoot/League.cs"))|Select-Object Hash,@{Name='File';Expression={Split-Path $_.Path -Leaf}}|Export-Csv "$dest/sources.csv" -NoTypeInformation
$Cases | ForEach-Object -Parallel {
    $p=$_.Split(':')
    & $using:dotnet $using:program "$using:dest/$($_.Replace(':','-'))" $p[0] $p[1] $p[2] $p[3] $using:Limit $using:Plans
    if($LASTEXITCODE){throw "Failed $_"}
} -ThrottleLimit $Parallel
