@echo off
title SleepGuard Installer
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0installer\Setup.ps1"
if %errorlevel% neq 0 (
    echo.
    echo Installer exited with error code %errorlevel%.
    pause
)
