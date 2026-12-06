@echo off
setlocal

set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] Built-in Windows C# compiler not found at: %CSC%
    exit /b 1
)

if not exist "dist" mkdir "dist"

set "ICON_FLAG="
if exist "assets\icon.ico" (
    set "ICON_FLAG=/win32icon:assets\icon.ico"
)

echo Building TaskbarSnow.exe ...
"%CSC%" ^
    /nologo ^
    /target:winexe ^
    /platform:anycpu ^
    /optimize+ ^
    /unsafe ^
    /debug- ^
    /codepage:65001 ^
    /win32manifest:src\app.manifest ^
    %ICON_FLAG% ^
    /out:dist\TaskbarSnow.exe ^
    src\AssemblyInfo.cs ^
    src\NativeMethods.cs ^
    src\AppIcon.cs ^
    src\Localization.cs ^
    src\Config.cs ^
    src\SnowEngine.cs ^
    src\FrostRenderer.cs ^
    src\LightsEngine.cs ^
    src\TaskbarOverlay.cs ^
    src\SettingsWindow.cs ^
    src\TrayManager.cs ^
    src\Program.cs

if errorlevel 1 (
    echo [ERROR] Build failed.
    exit /b 1
)

echo [OK] Built successfully: dist\TaskbarSnow.exe
endlocal
