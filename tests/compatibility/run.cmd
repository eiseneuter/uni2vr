@echo off
setlocal
set "compiler="
set "vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if exist "%vswhere%" for /f "usebackq delims=" %%C in (`"%vswhere%" -latest -products * -requires Microsoft.Component.MSBuild -find MSBuild\Current\Bin\Roslyn\csc.exe`) do set "compiler=%%C"
if not defined compiler (
    echo SKIP: Compatibility tests require Visual Studio Roslyn csc discoverable through vswhere.
    exit /b 0
)

set "scratch=%TEMP%\Uni2VR-compatibility-%RANDOM%-%RANDOM%"
mkdir "%scratch%" || exit /b 1
"%compiler%" /nologo /langversion:7.3 /r:System.Management.dll /out:"%scratch%\CompatibilityTests.exe" "%~dp0..\..\src\app\Games.cs" "%~dp0CompatibilityTests.cs"
set "result=%errorlevel%"
if not "%result%"=="0" goto cleanup
"%scratch%\CompatibilityTests.exe" "%scratch%"
set "result=%errorlevel%"

:cleanup
if exist "%scratch%\CompatibilityTests.exe" del "%scratch%\CompatibilityTests.exe"
rmdir "%scratch%"
exit /b %result%
