@echo off
title AuraDesk Desktop
cd /d "%~dp0"

echo [1/2] Don dep tien trinh cu neu co...
taskkill /F /IM auradesk-backend.exe >nul 2>&1

echo [2/2] Dang khoi chay AuraDesk Desktop...
npm run tauri dev
