@echo off
REM ========================================
REM RaceQuest Build 010 - Downforce Fix
REM ========================================

setlocal enabledelayedexpansion

REM Set file path
set "FILE_PATH=C:\Users\Boaz\cars project\Assets\_Project\Scripts\Vehicle\DrivingFeelProfile.cs"

REM Check if file exists
if not exist "%FILE_PATH%" (
    echo ERROR: File not found!
    echo Expected: %FILE_PATH%
    pause
    exit /b 1
)

echo.
echo ========================================
echo RaceQuest Downforce Fix
echo ========================================
echo.
echo File: %FILE_PATH%
echo.
echo Finding: public float downforce = 14f;
echo Replacing with: public float downforce = 55f;
echo.

REM Use PowerShell to replace the value
powershell -Command "(Get-Content '%FILE_PATH%') -replace 'public float downforce = 14f;', 'public float downforce = 55f;' | Set-Content '%FILE_PATH%'"

if %ERRORLEVEL% equ 0 (
    echo.
    echo ========================================
    echo SUCCESS! Downforce fixed.
    echo ========================================
    echo.
    echo Next steps:
    echo 1. Go back to Unity
    echo 2. Wait for file to reload (should auto-detect change)
    echo 3. Tools ^> Racing Project ^> 00 · Quick Play Setup
    echo 4. Press Play and test!
    echo.
) else (
    echo.
    echo ERROR: Failed to modify file.
    echo.
)

pause
