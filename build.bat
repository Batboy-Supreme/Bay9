@echo off
setlocal
set DOTNET_CLI_TELEMETRY_OPTOUT=1
cd /d "%~dp0"
echo ============================================================
echo   Bay9 - MW5 Mod Scanner and Native Save Editor Builder
echo   Author: Batboy Supreme
echo ============================================================
echo.
echo [1/3] Closing any running Bay9.exe...
taskkill /F /IM Bay9.exe >nul 2>&1
taskkill /F /IM MW5ModScanner.exe >nul 2>&1
echo.
echo [2/3] Building single-file Windows x64 release (Bay9.exe)...
dotnet publish MW5ModScanner.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o nexus_release
if errorlevel 1 goto :fail
echo.
echo [3/3] Generating SHA-256 hash for Nexus Mods and VirusTotal...
certutil -hashfile nexus_release\Bay9.exe SHA256
echo.
echo Build complete! Release file: nexus_release\Bay9.exe
echo.
pause
exit /b 0
:fail
echo.
echo [ERROR] Build failed. Check the compiler output above.
echo.
pause
exit /b 1
