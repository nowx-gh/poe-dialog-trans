@echo off
setlocal
cd /d "%~dp0tools\dialogue" || goto :failed

where node >nul 2>nul
if errorlevel 1 (
  echo Node.js is required. Install it from https://nodejs.org and run this again.
  goto :failed
)

call npm install --no-fund --no-audit || goto :failed
node build.mjs all --install || goto :failed

echo.
echo Done. Restart poe-dialog-trans to use the new texts.
pause
exit /b 0

:failed
echo.
echo The dialogue texts were NOT updated.
pause
exit /b 1
