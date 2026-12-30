#requires -Version 7
param([switch]$Check,[string]$Editor='')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../../..").Path
. "$PSScriptRoot/editor.ps1"
$options=@()
if ($Check){ $options+='--check' }
Invoke-FogvaleProbe $root $Editor DesignTables '' $options
