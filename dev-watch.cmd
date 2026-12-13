@echo off
rem Startet den Entwickler-Build-Waechter (nur fuer die Entwicklung noetig).
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\dev-watch.ps1"
