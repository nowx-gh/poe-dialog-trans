@echo off
setlocal
cd /d "%~dp0tools\dialogue" || goto :failed

rem The package pathofexile-dat needs Node.js 22 or later.
rem If the installed Node.js is older or missing, use a portable copy in tools\dialogue\node.
rem get-node.ps1 downloads the copy at the first run.
set "USE_PORTABLE="
where node >nul 2>nul
if errorlevel 1 (
  set "USE_PORTABLE=1"
) else (
  node -e "process.exit(Number(process.versions.node.split('.')[0]) < 22 ? 1 : 0)" || set "USE_PORTABLE=1"
)

if defined USE_PORTABLE (
  if not exist "node\node.exe" (
    echo Node.js 22 or later is not installed. A portable copy of about 30 MB is downloaded once.
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\dialogue\get-node.ps1" -Target "%~dp0tools\dialogue\node" || goto :failed
  )
  set "PATH=%~dp0tools\dialogue\node;%PATH%"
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
