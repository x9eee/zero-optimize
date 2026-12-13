@echo off
rem ============================================================
rem  ZERO OPTIMIZE - Build
rem  build.cmd        Release: release\ZeroOptimize.exe (eine EXE, self-contained, win-x64)
rem  build.cmd dev    Debug-Build nach build\dev\ (mit Selbsttest)
rem  Installiert bei Bedarf das .NET 10 SDK per winget.
rem  Protokoll: build\build.log
rem ============================================================
setlocal
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\build.ps1" %1
exit /b %errorlevel%
