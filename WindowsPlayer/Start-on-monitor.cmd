@echo off
cd /d "%~dp0"
start "" "%~dp0PolarRun.exe" --xr-mode off --rendering-method gl_compatibility -- --flat
