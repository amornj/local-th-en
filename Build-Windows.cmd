@echo off
cd /d "%~dp0"
python -B scripts\setup-advance.py
if errorlevel 1 goto failed
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\build-windows.ps1 -Test -OutputDirectory dist\LocalThEn-Advance-v2.1.1-Windows-x64
if errorlevel 1 goto failed
.build\advance\venv\Scripts\python.exe -B scripts\package-advance.py dist\LocalThEn-Advance-v2.1.1-Windows-x64
if errorlevel 1 goto failed
dist\LocalThEn-Advance-v2.1.1-Windows-x64\VerifyLocalThEn.exe
if errorlevel 1 goto failed
exit /b 0
:failed
if errorlevel 1 pause
