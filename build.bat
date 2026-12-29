@echo off
setlocal
set DOTNET_CLI_TELEMETRY_OPTOUT=1
cd /d "%~dp0"
echo ============================================================
echo   Bay9 - MW5 Mod Scanner and Native Save Editor Builder
echo   Author: Batboy Supreme
echo ============================================================
echo.
rem Issue/bug is: forced shutdown could interrupt an active save.
rem Solution is: require a clean exit before building.
echo [1/3] Checking running applications...
tasklist /NH /FI "IMAGENAME eq Bay9.exe" | findstr /I /B /L "Bay9.exe" >nul
if not errorlevel 1 (
    echo Close Bay9 before building.
    exit /b 1
)
echo.
echo [2/3] Building single-file Windows x64 release (Bay9.exe)...
dotnet publish MW5ModScanner.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o nexus_release
if errorlevel 1 goto :fail
echo.
echo [3/3] Generating SHA-256 hash for Nexus Mods and VirusTotal...
certutil -hashfile nexus_release\Bay9.exe SHA256
if errorlevel 1 goto :fail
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
