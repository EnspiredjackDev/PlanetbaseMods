@echo off
where py >nul 2>nul
if errorlevel 1 (
    python "%~dp0manage.py" %*
) else (
    py -3 "%~dp0manage.py" %*
)
set "vr_result=%errorlevel%"
if not "%PLANETBASE_NO_PAUSE%"=="1" pause
exit /b %vr_result%
