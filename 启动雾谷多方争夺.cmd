@echo off
cd /d "%~dp0UnityStrategy\Builds\Strategy"
start "" "FogvaleStrategy.exe" -force-d3d11 -screen-fullscreen 0 -screen-width 1440 -screen-height 900 -fvQuality standard %*
