@echo off
REM Connect the phone to adb. Run from any shell (cmd, PowerShell, git-bash).
REM   adb-connect.bat          normal
REM   adb-connect.bat -Deep    after the phone has rebooted
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0adb-connect.ps1" %*
exit /b %ERRORLEVEL%
