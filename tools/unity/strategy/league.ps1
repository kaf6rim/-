param([string]$Output='reports/strategy/sim',[string]$Editor="",[string[]]$Cases=@('2:512:7:mountains','3:512:38:plains','4:512:101:mixed','5:1024:3521958119:canyon','6:1024:3932389379:plains'),[int]$Limit=2400,[int]$Parallel=3,[string]$Plans='Armor,Engineering,Air,Recon,Rush,Economy')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
. "$PSScriptRoot/editor.ps1"
$Editor=Resolve-FogvaleEditor $root $Editor
$dest=Join-Path $root $Output
Invoke-FogvaleProbe $root $Editor League $Output
$dotnet=Join-Path $Editor 'Data/DotNetSdk/dotnet.exe'
$program=Join-Path $dest 'League.dll'
$Cases | ForEach-Object -Parallel {
    $p=$_.Split(':')
    & $using:dotnet $using:program "$using:dest/$($_.Replace(':','-'))" $p[0] $p[1] $p[2] $p[3] $using:Limit $using:Plans
    if($LASTEXITCODE){throw "Failed $_"}
} -ThrottleLimit $Parallel
