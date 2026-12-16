@echo off
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File "%~dp0Install-Preview.ps1" -Product JohnLook -Restore
set "result=%errorlevel%"
pause
exit /b %result%
