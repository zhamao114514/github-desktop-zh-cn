@echo off
setlocal
chcp 65001 >nul
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0restore.ps1" %*
set "RC=%ERRORLEVEL%"
echo.
if not "%RC%"=="0" (
  echo [FAILED] Restore did not complete. See the message above.
) else (
  echo [DONE] You can start GitHub Desktop now.
)
echo.
pause
exit /b %RC%
