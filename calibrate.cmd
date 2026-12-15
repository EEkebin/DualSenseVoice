@echo off
setlocal
if not exist "%~dp0dist\dualsense-voice-win-x64.exe" (
    echo Build the local Windows version with build.ps1 first.
    pause
    exit /b 1
)
"%~dp0dist\dualsense-voice-win-x64.exe" --calibrate
pause
