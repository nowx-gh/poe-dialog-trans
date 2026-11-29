@echo off
setlocal
cd /d "%~dp0" || exit /b 1

dotnet publish src\PoeDialogTrans\PoeDialogTrans.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist || exit /b 1

echo.
echo Created dist\poe-dialog-trans.exe
