@echo off
call "%~dp0scripts\run.cmd" build %*
exit /b %errorlevel%
