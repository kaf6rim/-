#requires -Version 7.0
param([switch]$Check)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$world = Join-Path $root 'UnityStrategy/Assets/Fogvale/World'
$target = Join-Path $root 'docs/design/PARAMETERS.md'
$sources = @((Get-ChildItem -LiteralPath $world -Filter '*.cs' -File | Sort-Object Name).FullName)
$sources += Join-Path $PSScriptRoot 'DesignTables.cs'
$utf8 = [Text.UTF8Encoding]::new($false)
$temp = [IO.Directory]::CreateDirectory((Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())))
$output = Join-Path $temp.FullName 'DesignTables.dll'
try {
    # Read the assembly as bytes so the temporary DLL can be removed on Windows.
    Add-Type -Path $sources -CompilerOptions '/optimize+' -OutputAssembly $output
    $assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($output))
    $generator = $assembly.GetType('DesignTables', $true).GetMethod('Generate')
    $rendered = $generator.Invoke($null, $null)
} finally {
    if (Test-Path -LiteralPath $output -PathType Leaf) { Remove-Item -LiteralPath $output }
    [IO.Directory]::Delete($temp.FullName)
}
if ($Check) {
    if (-not (Test-Path -LiteralPath $target -PathType Leaf)) { throw 'Missing docs/design/PARAMETERS.md' }
    $actual = [IO.File]::ReadAllText($target, $utf8).Replace("`r`n", "`n")
    if ($actual -cne $rendered) {
        $before = $actual.Split("`n")
        $after = $rendered.Split("`n")
        $i = 0
        while ($i -lt [Math]::Min($before.Count, $after.Count) -and $before[$i] -ceq $after[$i]) { $i++ }
        throw "PARAMETERS.md differs from World rules at line $($i+1). Run ./tools/unity/strategy/tables.ps1 to refresh."
    }
    Write-Output 'OK docs/design/PARAMETERS.md'
} else {
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
    [IO.File]::WriteAllText($target, $rendered, $utf8)
    Write-Output 'Wrote docs/design/PARAMETERS.md'
}
