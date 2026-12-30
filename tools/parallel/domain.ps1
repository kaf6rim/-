#requires -Version 7
param([Parameter(Mandatory)][string]$Domain,[string]$Editor='',[switch]$CompileOnly)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
. "$root/tools/unity/strategy/editor.ps1"
$editorHome=Resolve-FogvaleEditor $root $Editor
$map=@{terrain='Generation';navigation='Movement';combat='Combat';construction='Construction';economy='Economy';ai='AI';presentation='Meshing';ui='Client';tools='Tools'}
if(!$map.ContainsKey($Domain)){throw "Unknown domain"}
$Domain=$Domain.ToLowerInvariant()
$branch=git -C $root branch --show-current
if($LASTEXITCODE){throw 'Cannot identify working tree'}
if($branch -match '^local/.+-agent$'){
    python -B "$root/tools/parallel/scope.py" --domain $Domain
    if($LASTEXITCODE){throw 'Branch or changed paths outside this domain'}
    & "$PSScriptRoot/api/verify.ps1" -Editor $editorHome
}
$dest=Join-Path $root "reports/parallel/$Domain-$(Get-Date -Format yyyyMMdd-HHmmss-fff)-$PID"
if($Domain -eq 'tools'){
    foreach($suite in 'governance/assembly_test','parallel/scope_test'){
        python -B "$root/tools/$suite.py"
        if($LASTEXITCODE){throw "Failed $suite"}
    }
    return
}
if($Domain -eq 'ui' -or $Domain -eq 'presentation'){
    New-Item -ItemType Directory -Path $dest | Out-Null
    $log="$dest/editor.log"
    $project="$root/UnityStrategy"
    $flags="-batchmode -nographics -quit -projectPath ""$project"" -executeMethod Fogvale.Editor.ProjectChecks.Verify -logFile ""$log"""
    $p=Start-Process -FilePath "$editorHome/Unity.exe" -ArgumentList $flags -WindowStyle Hidden -PassThru -Wait
    if($p.ExitCode -or !(Select-String -Quiet -Path $log -Pattern 'FOGVALE_LINKS_OK')){throw "Editor check failed. See $log"}
    if($Domain -eq 'ui'){"PASS $log";return}
    $dest=Join-Path $dest 'meshing'
}
$opts=@('--editor',$editorHome,'--output',$dest,'--module',$map[$Domain])
if(!$CompileOnly){$opts+=@('--domain',$Domain)}
python -B "$root/tools/governance/compile.py" @opts
if($LASTEXITCODE){throw "Domain check failed. $dest"}
"PASS $Domain $dest" | Tee-Object "$dest/passed.txt"
