#requires -Version 7
# Compile separately so a new internal dependency fails even outside Unity.
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
$dest=Join-Path $root "reports/parallel/ai-$(Get-Date -Format yyyyMMdd-HHmmss-fff)-$PID"
New-Item -ItemType Directory -Path $dest | Out-Null
$src="$root/UnityStrategy/Assets/Fogvale/World"
$ai=(Get-ChildItem "$src/AI" -Recurse -Filter '*.cs').FullName
$world=(Get-ChildItem $src -Recurse -Filter '*.cs' | Where-Object { $_.FullName -notin $ai }).FullName
$refs=(Get-ChildItem "$PSHOME/ref" -Filter '*.dll').FullName
$worldDll="$dest/Fogvale.World.dll"
$aiDll="$dest/Fogvale.AI.dll"
Add-Type -Path $world -OutputAssembly $worldDll -CompilerOptions '/optimize+'
[Reflection.Assembly]::LoadFrom($worldDll) | Out-Null
Add-Type -Path $ai -OutputAssembly $aiDll -ReferencedAssemblies ($refs+@($worldDll)) -CompilerOptions '/optimize+'
[Reflection.Assembly]::LoadFrom($aiDll) | Out-Null
Add-Type -Path "$PSScriptRoot/Isolation.cs" -ReferencedAssemblies ($refs+@($worldDll,$aiDll)) -CompilerOptions '/optimize+'
[Isolation]::Run() | Tee-Object "$dest/passed.txt"
"PASS isolation $dest"
