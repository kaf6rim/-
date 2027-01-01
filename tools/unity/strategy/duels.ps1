param(
    [string]$Output='reports/strategy/duels/run',
    [ValidateSet('both','legacy','strategy')] [string]$Profile='both',
    [string]$Editor='',
    [string]$LegacyProject=''
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$dest=Join-Path $root $Output
if ($Profile -eq 'both') {
    if (Test-Path -LiteralPath $dest) { throw 'Pick a new directory to preserve past measurements.' }
    $pwsh=(Get-Process -Id $PID).Path
    foreach ($mode in 'legacy','strategy') {
        & $pwsh -NoProfile -File $PSCommandPath -Profile $mode -Output $Output -Editor $Editor -LegacyProject $LegacyProject
        if ($LASTEXITCODE -ne 0) { throw "Failed $mode" }
    }
    return
}
$result=Join-Path $dest $Profile
if (Test-Path -LiteralPath $result) { throw 'Output already exists.' }
if ($Profile -eq 'strategy') {
    . "$PSScriptRoot/editor.ps1"
    Invoke-FogvaleProbe $root $Editor Duels (Join-Path $Output 'strategy')
    Get-Content (Join-Path $result 'economy.csv')
    return
}
# Historical local-only Balance-1.2 comparisons have no independent assemblies.
if (!$LegacyProject) {
    $LegacyProject=Join-Path $root 'local-archive/history/20270101/Unity'
    if (!(Test-Path -LiteralPath $LegacyProject)) { $LegacyProject=Join-Path $root 'Unity' }
}
$world=Join-Path $LegacyProject 'Assets/Fogvale/World'
if (!(Test-Path -LiteralPath $world -PathType Container)) { throw 'Pass -LegacyProject with the local Balance-1.2 Unity project.' }
$sources=(Get-ChildItem "$world/*.cs","$PSScriptRoot/Arena.cs","$PSScriptRoot/Duels.cs").FullName
$tracked=$sources | Where-Object { [System.IO.Path]::GetFileName($_) -match '^(Arena|Duels|TrialCommander|TrialRules|Command\w+|FireControl|Engagement|Foundations|Logistics|Recon)\.cs$' }
$inputs=Get-FileHash -LiteralPath $tracked -Algorithm SHA256
$flags=@('/optimize+')
Add-Type -Path $sources -CompilerOptions $flags
[Duels]::Run($result)
$inputs | Select-Object @{Name='Name';Expression={[System.IO.Path]::GetFileName($_.Path)}},Hash | Export-Csv -Path (Join-Path $result 'inputs.csv') -NoTypeInformation
if (Compare-Object ($inputs.Hash) ((Get-FileHash -LiteralPath $tracked -Algorithm SHA256).Hash)) {
    throw 'A combat or economic source changed during the test. Repeat in a new output directory.'
}
Get-Content (Join-Path $result 'economy.csv')
