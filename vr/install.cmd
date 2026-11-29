@echo off
call "%~dp0scripts\run.cmd" install %*
exit /b %errorlevel%
