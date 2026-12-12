@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -File scripts\release-advance-offline.ps1
if errorlevel 1 goto failed
exit /b 0
:failed
if errorlevel 1 pause
