param(
    [Parameter(Mandatory,Position=0)][Alias('Folder','Path','Output')][string]$Directory,
    [switch]$VerifyExisting
)
$ErrorActionPreference='Stop'
if (-not (Test-Path -LiteralPath $Directory -PathType Container)) {
    $Directory=Join-Path (Resolve-Path "$PSScriptRoot/../../..").Path $Directory
}
$dir=(Resolve-Path -LiteralPath $Directory).Path
$done=Join-Path $dir 'result.txt'
if (-not (Test-Path -LiteralPath $done -PathType Leaf)) { throw "Match has not ended in $dir" }
$inputs=@(Get-ChildItem -LiteralPath $dir -Filter '*.fvr' -File)
if ($inputs.Count -ne 1) { throw 'Expected exactly one recording per run directory.' }
$record=$inputs[0]
$frames=Join-Path $dir 'frames.csv'
$report=Join-Path $dir 'audit.json'
$teams=Join-Path $dir 'teams.csv'
$ledger=Join-Path $dir 'ledger.csv'
$decisions=Join-Path $dir 'decisions.csv'
if (-not $VerifyExisting) {
    $cli=@('-B',"$PSScriptRoot/fvr2.py",$record.FullName,'--report',$report,'--frames',$frames,'--metrics',$teams,'--decisions',$decisions,'--ledger',$ledger)
    $probes=Join-Path $dir 'probes.csv'
    if (Test-Path -LiteralPath $probes -PathType Leaf){ $cli+=@('--probes',$probes) }
    & python @cli | Out-Null
    if ($LASTEXITCODE) { throw "FVR2 failed in $dir" }
}
$summary=Get-Content -LiteralPath $report -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
$info=@{}
foreach ($field in ((Get-Content -LiteralPath $done -Raw).Trim() -split '\s+')){
    $pair=$field.Split('=',2)
    if($pair.Count -eq 2){$info[$pair[0]]=$pair[1]}
}
function Assert-RecordedValue($actual, $expected, [string]$label) {
    if ($actual -ne $expected) { throw "$label differs. Expected $expected, received $actual." }
}
Assert-RecordedValue $summary.status 'sealed' 'record footer'
Assert-RecordedValue $summary.header.seed ([long]$info.seed) 'map seed'
Assert-RecordedValue $summary.header.size ([int]$info.size) 'map size'
Assert-RecordedValue $summary.header.sides (1+[int]$info.bots) 'side count'
Assert-RecordedValue $summary.header.mines.Count ([int]$info.mines) 'mine count'
Assert-RecordedValue $summary.storage.bytes $record.Length 'file size'
Assert-RecordedValue $summary.end.result ([int]$info.result) 'winner'
Assert-RecordedValue ([math]::Round($summary.end.time,2)) ([double]$info.sim) 'simulation time'
Assert-RecordedValue $summary.playerFrames.frames ([int]$info.frames) 'sampled frames'
Assert-RecordedValue @(Import-Csv -LiteralPath $teams).Count $summary.header.sides 'team metrics count'
function Get-ExportRowCount([string]$filename) {
    $n=-1
    foreach ($line in [System.IO.File]::ReadLines($filename)){ $n++ }
    return $n
}
Assert-RecordedValue (Get-ExportRowCount $ledger) ([int]$summary.events.ore) 'ore export count'
Assert-RecordedValue (Get-ExportRowCount $decisions) ([int]$summary.events.think) 'decision export count'
$waits=$null
$log=Join-Path $dir 'window.log'
if (Test-Path -LiteralPath $log) {
    $logLine=Select-String -LiteralPath $log -Pattern 'FVR2 tick=(\d+) blocks=(\d+) disk=(\d+) raw=(\d+) queueWaits=(\d+)' | Select-Object -Last 1
    if($logLine) {
        $g=$logLine.Matches[0].Groups
        Assert-RecordedValue $summary.end.tick ([long]$g[1].Value) 'last tick'
        Assert-RecordedValue $summary.storage.blocks ([long]$g[2].Value) 'block count'
        Assert-RecordedValue $summary.storage.bytes ([long]$g[3].Value) 'logged disk bytes'
        Assert-RecordedValue $summary.storage.rawBytes ([long]$g[4].Value) 'uncompressed size'
        $waits=[long]$g[5].Value
    }
}
$stats=[ordered]@{
    file=$record.Name
    sha256=(Get-FileHash -LiteralPath $record.FullName -Algorithm SHA256).Hash
    mode=$summary.header.run
    realtime=[bool]::Parse($info.realtime)
    seed=$summary.header.seed
    sides=$summary.header.sides
    tick=$summary.end.tick
    seconds=[double]$info.sim
    result=$summary.end.result
    frames=$summary.playerFrames.frames
    meanFps=$summary.playerFrames.fps
    p95WallMs=$summary.playerFrames.wallMs.p95
    p95LogicMs=$summary.playerFrames.logicMs.p95
    decisions=[int]$summary.events.think
    depositsAndCharges=[int]$summary.events.ore
    memoryQueueWaits=$waits
}
$counterFile=Join-Path $dir 'counters.csv'
if(Test-Path -LiteralPath $counterFile){
    $readings=@(Import-Csv -LiteralPath $counterFile)
    $stats.counterSamples=$readings.Count
    foreach ($name in 'wsMiB','gpuPct','gpuMiB','watts'){
        $values=@(foreach($sample in $readings){$v=$sample.$name; if($v -match '^\s*\d+([.]\d+)?\s*$'){[double]$v}})
        if($values.Count -gt 0){$stats["peak_$name"]=($values | Measure-Object -Maximum).Maximum}
    }
}
$stats | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $dir 'checks.json') -Encoding utf8
[pscustomobject]$stats
