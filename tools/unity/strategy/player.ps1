param([Parameter(Mandatory)][string]$Output,[int]$Opponents=1,[int64]$Seed=7,[string]$Land="mountains",[int]$Size=512,[string]$Plan='Engineering',[int]$Limit=3000,[switch]$Window,[switch]$Autoplay,[switch]$Realtime,[switch]$GPU,[switch]$NoRecord,[ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$Build="Strategy")
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$dir=Join-Path $root $Output
if(Test-Path $dir){throw 'Use a new folder'}
New-Item -ItemType Directory -Path $dir -Force|Out-Null
$exe=Join-Path $root "UnityStrategy/Builds/$Build/FogvaleStrategy.exe"
$opts="-force-d3d11 -screen-width 1440 -screen-height 900 -screen-fullscreen 0 -fvQuality standard -seed $Seed -landscape $Land -size $Size -fvOpponents $Opponents -fvAI $Plan -fvLimit $Limit -fvStrategyTest `"$dir`" -logFile `"$dir/window.log`""
if(!$Window){$opts+=" -fvOffscreen"}
if($Autoplay){$opts+=" -fvAutoplay"}
if($Realtime){$opts+=" -fvRealtime"}
if($NoRecord){$opts+=" -fvMeasureWithoutRecord"}
$opts | Set-Content "$dir/args.txt"
if($Window){$p=Start-Process -FilePath $exe -ArgumentList $opts -WindowStyle Normal -PassThru}
else{$p=Start-Process -FilePath $exe -ArgumentList $opts -WindowStyle Hidden -PassThru}
$timer=[Diagnostics.Stopwatch]::StartNew()
$deadline=if($Realtime){$Limit+180}else{620}
if($GPU){'sec,CPUms,wsMiB,gpuPct,gpuMiB,watts'|Set-Content "$dir/counters.csv"}
while(!$p.WaitForExit(1200)){
    if($timer.Elapsed.TotalSeconds -gt $deadline){$p.Kill();throw "Timeout $dir"}
    if($GPU){
        $v=nvidia-smi --query-gpu=utilization.gpu,memory.used,power.draw --format=csv,noheader,nounits
        $p.Refresh()
        if(!$p.HasExited){"$([Math]::Round($timer.Elapsed.TotalSeconds,3)),$([int]$p.TotalProcessorTime.TotalMilliseconds),$([int]($p.WorkingSet64/1MB)),$v"|Add-Content "$dir/counters.csv"}
    }
    if((Test-Path "$dir/window.log") -and (Select-String -Path "$dir/window.log" -Pattern 'Exception:|Shader error|Invalid AABB|infinite or NaN|Recording failed:' -Quiet)){
        if(!$p.WaitForExit(3000)){$p.Kill()};throw "Player error $dir"
    }
}
if($p.ExitCode -or !(Test-Path "$dir/result.txt")){throw "Player failed $dir"}
Get-Content "$dir/result.txt"
