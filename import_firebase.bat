@echo off
setlocal

set UNITY="C:\Program Files\Unity\Hub\Editor\6000.3.3f1\Editor\Unity.exe"
set PROJECT="C:\Users\Boaz\cars project"
set LOG="%~dp0firebase_import_log.txt"

:: ── Set this to where you extracted firebase_unity_sdk.zip ──────────────────
set SDK=%~1
if "%SDK%"=="" (
    echo.
    echo  Usage: drag the extracted firebase_unity_sdk folder onto this BAT file
    echo  OR:    import_firebase.bat "C:\path\to\firebase_unity_sdk"
    echo.
    pause
    exit /b 1
)
:: ────────────────────────────────────────────────────────────────────────────

echo.
echo [1/4] Importing FirebaseAuth...
%UNITY% -projectPath %PROJECT% -importPackage "%SDK%\dotnet\FirebaseAuth.unitypackage" -batchmode -quit -logFile %LOG%
if errorlevel 1 goto :err

echo [2/4] Importing FirebaseFirestore...
%UNITY% -projectPath %PROJECT% -importPackage "%SDK%\dotnet\FirebaseFirestore.unitypackage" -batchmode -quit -logFile %LOG%
if errorlevel 1 goto :err

echo [3/4] Importing FirebaseAnalytics...
%UNITY% -projectPath %PROJECT% -importPackage "%SDK%\dotnet\FirebaseAnalytics.unitypackage" -batchmode -quit -logFile %LOG%
if errorlevel 1 goto :err

echo [4/4] Importing FirebaseFunctions...
%UNITY% -projectPath %PROJECT% -importPackage "%SDK%\dotnet\FirebaseFunctions.unitypackage" -batchmode -quit -logFile %LOG%
if errorlevel 1 goto :err

echo.
echo  Done! Open Unity — BACKEND_FIREBASE will be added automatically.
echo  Check firebase_import_log.txt if anything looks wrong.
echo.
pause
exit /b 0

:err
echo.
echo  ERROR during import. Check firebase_import_log.txt for details.
echo.
pause
exit /b 1
