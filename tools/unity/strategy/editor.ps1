# Shared by the player build and the SDK-based simulation harnesses.
function Resolve-FogvaleEditor([string]$ProjectRoot,[string]$Location) {
    $version=(Get-Content "$ProjectRoot/UnityStrategy/ProjectSettings/ProjectVersion.txt" -First 1).Split(' ')[-1]
    if(!$Location){$Location=$env:FOGVALE_EDITOR}
    if(!$Location){$Location=Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor"}
    if(!(Test-Path "$Location/Unity.exe" -PathType Leaf)){throw "Set FOGVALE_EDITOR to the Editor directory for Unity $version"}
    (Resolve-Path $Location).Path
}
