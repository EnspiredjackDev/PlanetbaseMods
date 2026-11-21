@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\uninstall.ps1" %*
set "script_result=%errorlevel%"
if not defined PLANETBASE_NO_PAUSE pause
exit /b %script_result%
