#requires -Version 7
param([string]$Editor='', [switch]$Full)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$pw=(Get-Process -Id $PID).Path
. "$root/tools/unity/strategy/editor.ps1"
$editorHome=Resolve-FogvaleEditor $root $Editor
$dest="reports/checks/$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
function Invoke-FogvaleCheck([string]$label,[string]$program,[string[]]$paramsList){
    & $program @paramsList *> "$dest/$label.log"
    if($LASTEXITCODE){ Get-Content "$dest/$label.log" -Tail 10;throw "Failed $label" }
    "PASS $label" | Tee-Object "$dest/result.txt" -Append
}
Push-Location $root
try{
    New-Item -ItemType Directory -Path $dest|Out-Null
    git rev-parse HEAD | Set-Content "$dest/revision.txt"
    Invoke-FogvaleCheck inputs python @('-B','tools/governance/local_assets.py','verify')
    Invoke-FogvaleCheck boundaries python @('-B','tools/governance/check.py','--docs')
    Invoke-FogvaleCheck layering python @('-B','tools/governance/assembly_test.py')
    Invoke-FogvaleCheck scope python @('-B','tools/parallel/scope_test.py')
    Invoke-FogvaleCheck interface $pw @('-NoProfile','-File','tools/parallel/api/verify.ps1','-Editor',$editorHome)
    Invoke-FogvaleCheck isolation python @('-B','tools/governance/compile.py','--editor',$editorHome,'--test','Isolation','--output',"$dest/isolation")
    Invoke-FogvaleCheck records python @('-B','tools/unity/strategy/fvr2_test.py')
    Invoke-FogvaleCheck assemblies python @('-B','tools/governance/compile.py','--editor',$editorHome,'--output',"$dest/assemblies")
    Invoke-FogvaleCheck types python @('-B','tools/governance/compile.py','--editor',$editorHome,'--test','IdTests','--output',"$dest/types")
    Invoke-FogvaleCheck graph $pw @('-NoProfile','-File','tools/governance/graph.ps1','-Editor',$editorHome,'-Check')
    Invoke-FogvaleCheck rules $pw @('-NoProfile','-File','tools/unity/strategy/tables.ps1','-Editor',$editorHome,'-Check')
    foreach($case in 'contracts','crisis','MapChecks','duels'){
        $opts=@('-NoProfile','-File',"tools/unity/strategy/$case.ps1",'-Editor',$editorHome,'-Output',"$dest/$case")
        if($case -eq 'duels'){ $opts+=@('-Profile','strategy') }
        if($Full -and $case -eq 'MapChecks'){ $opts+='-Sweep' }
        Invoke-FogvaleCheck $case $pw $opts
    }
    if($Full){
        Invoke-FogvaleCheck valley $pw @('-NoProfile','-File','tools/unity/strategy/atelier/valleyCheck.ps1','-Editor',$editorHome,'-Assemblies',"$dest/contracts",'-Output',"$dest/valley")
        $cases=@{terrain='Generation';navigation='Movement';combat='Combat';economy='Economy';construction='Construction';ai='AI';presentation='Meshing'}
        foreach($domain in $cases.Keys|Sort-Object){
            Invoke-FogvaleCheck "unit-$domain" python @('-B','tools/governance/compile.py','--editor',$editorHome,'--module',$cases[$domain],'--domain',$domain,'--output',"$dest/unit-$domain")
        }
        Invoke-FogvaleCheck travel $pw @('-NoProfile','-File','tools/unity/strategy/travel.ps1','-Editor',$editorHome,'-Output',"$dest/travel")
        Invoke-FogvaleCheck league $pw @('-NoProfile','-File','tools/unity/strategy/league.ps1','-Editor',$editorHome,'-Output',"$dest/league",'-Limit','2850')
    }
    "Results in $dest"
}finally{ Pop-Location }
