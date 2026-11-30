@echo off
setlocal
title OmniWidget - Release Launcher
set "app=%~dp0src\OmniWidget.App\bin\x64\Release\net10.0-windows10.0.19041.0\win-x64\OmniWidget.App.exe"
if not exist "%app%" (
    echo Release executable not found. Build with: dotnet build OmniWidget.sln -c Release
    exit /b 1
)
tasklist /FI "IMAGENAME eq OmniWidget.App.exe" /FI "USERNAME eq %USERDOMAIN%\%USERNAME%" /NH | find /I "OmniWidget.App.exe" >nul
if not errorlevel 1 (
    echo OmniWidget is already running.
    exit /b 0
)
start "" "%app%"
exit /b %errorlevel%
