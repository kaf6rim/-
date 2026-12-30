# Shared by the player build and the SDK-based simulation harnesses.
function Resolve-FogvaleEditor([string]$ProjectRoot,[string]$Location) {
    $version=(Get-Content "$ProjectRoot/UnityStrategy/ProjectSettings/ProjectVersion.txt" -First 1).Split(' ')[-1]
    if(!$Location){$Location=$env:FOGVALE_EDITOR}
    if(!$Location){$Location=Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor"}
    if(!(Test-Path "$Location/Unity.exe" -PathType Leaf)){throw "Set FOGVALE_EDITOR to the Editor directory for Unity $version"}
    (Resolve-Path $Location).Path
}

# Runs one independent engine-free build or probe. Every report gets a fresh destination.
function Invoke-FogvaleProbe([string]$ProjectRoot,[string]$Location,[string]$Name,[string]$Destination,[string[]]$Options=@()) {
    $homeDir=Resolve-FogvaleEditor $ProjectRoot $Location
    $cli=@('-B',"$ProjectRoot/tools/governance/compile.py",'--editor',$homeDir)
    if ($Name) { $cli+=@('--test',$Name) }
    if ($Destination) { $cli+=@('--output',$Destination) }
    & python @cli @Options
    if ($LASTEXITCODE) { throw "Engine-free assembly or test failed. $Name" }
}
