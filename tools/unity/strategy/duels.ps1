param(
    [string]$Output='reports/strategy/duels/run',
    [ValidateSet('both','legacy','strategy')] [string]$Profile='both'
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$dest=Join-Path $root $Output
if ($Profile -eq 'both') {
    if (Test-Path -LiteralPath $dest) { throw 'Pick a new directory to preserve past measurements.' }
    $pwsh=(Get-Process -Id $PID).Path
    foreach ($mode in 'legacy','strategy') {
        & $pwsh -NoProfile -File $PSCommandPath -Profile $mode -Output $Output
        if ($LASTEXITCODE -ne 0) { throw "Failed $mode" }
    }
    return
}
$result=Join-Path $dest $Profile
if (Test-Path -LiteralPath $result) { throw 'Output already exists.' }
$project=if($Profile -eq 'legacy'){'Unity'}else{'UnityStrategy'}
$sources=(Get-ChildItem "$root/$project/Assets/Fogvale/World/*.cs","$PSScriptRoot/Duels.cs").FullName
$tracked=$sources | Where-Object { [System.IO.Path]::GetFileName($_) -match '^(Duels|TrialCommander|TrialRules|Command\w+|FireControl|Engagement|Foundations|Logistics|Recon)\.cs$' }
$inputs=Get-FileHash -LiteralPath $tracked -Algorithm SHA256
$flags=@('/optimize+')
if ($Profile -eq 'strategy') { $flags += '/define:STRATEGY' }
Add-Type -Path $sources -CompilerOptions $flags
[Duels]::Run($result)
$inputs | Select-Object @{Name='Name';Expression={[System.IO.Path]::GetFileName($_.Path)}},Hash | Export-Csv -Path (Join-Path $result 'inputs.csv') -NoTypeInformation
if (Compare-Object ($inputs.Hash) ((Get-FileHash -LiteralPath $tracked -Algorithm SHA256).Hash)) {
    throw 'A combat or economic source changed during the test. Repeat in a new output directory.'
}
Get-Content (Join-Path $result 'economy.csv')
