@echo off
call "%~dp0scripts\run.cmd" uninstall %*
exit /b %errorlevel%
