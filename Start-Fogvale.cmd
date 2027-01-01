@echo off
setlocal
cd /d "%~dp0" || exit /b 1
if exist "UnityStrategy\ProjectSettings\ProjectVersion.txt" (
    cd /d "UnityStrategy\Builds\Strategy" || goto missing
)
for %%F in (FogvaleStrategy.exe UnityPlayer.dll FogvaleStrategy_Data\globalgamemanagers MonoBleedingEdge\EmbedRuntime\mono-2.0-bdwgc.dll) do if not exist "%%F" goto missing
if /i "%~1"=="--check" (
    echo Fogvale player files OK
    exit /b 0
)
start "" ".\FogvaleStrategy.exe" -force-d3d11 -screen-fullscreen 0 -screen-width 1440 -screen-height 900 -fvQuality standard %*
exit /b %errorlevel%

:missing
echo Missing Windows player files. Extract the complete ZIP or build with tools\unity\strategy\build.ps1. 1>&2
if /i not "%~1"=="--check" pause
exit /b 1
