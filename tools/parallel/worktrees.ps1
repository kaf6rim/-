#requires -Version 7
param([string]$Base='HEAD',[string[]]$Domains=@('terrain','navigation','combat','construction','economy','ai','presentation','ui','tools'),[switch]$Advance)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$ref=git -C $root rev-parse --verify "$Base^{commit}"
if($LASTEXITCODE){throw "Unknown base"}
$locked="$root/local-archive/Strategy-1.0-required.zip"
if(!(Test-Path $locked)){throw "Missing local input package."}
foreach($domain in $Domains){
    if($domain -notin 'terrain','navigation','combat','construction','economy','ai','presentation','ui','tools'){throw 'Unknown domain'}
    $branch="local/$domain-agent"
    $path=Join-Path $root ".parallel/$domain"
    if(!(Test-Path $path)){
        git -C $root worktree add --quiet -b $branch $path $ref
        if($LASTEXITCODE){throw "Worktree $domain failed, existing branches are preserved"}
    }
    if(!(Test-Path "$path/.git") -or (git -C $path branch --show-current) -ne $branch){throw "Unexpected tree $path"}
    if($Advance){
        if(git -C $path status --porcelain){throw "Pending changes in $domain"}
        git -C $path merge --quiet --ff-only $ref
        if($LASTEXITCODE){throw "Reconcile $branch before advancing"}
    }
    python -B "$path/tools/governance/local_assets.py" restore $locked
    if($LASTEXITCODE){throw "Local inputs $domain"}
    foreach($part in 'UnityStrategy/Library','UnityStrategy/Temp','UnityStrategy/Builds','reports'){
        $dir=New-Item -ItemType Directory -Path "$path/$part" -Force
        if($dir.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Shared directory not allowed"}
    }
    "$branch $(git -C $path rev-parse --short HEAD) $path"
}
