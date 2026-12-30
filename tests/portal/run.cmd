@echo off
setlocal
pushd "%~dp0..\.." || exit /b 1
set "VS="
for /f "usebackq delims=" %%I in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.Component.MSBuild -property installationPath`) do set "VS=%%I"
set "CSC=%VS%\MSBuild\Current\Bin\Roslyn\csc.exe"
if not exist "%CSC%" (
    echo Visual Studio with the Roslyn C# compiler is required.
    popd
    exit /b 1
)
if not exist build mkdir build
rem Use the real managed policy and the existing C# Unity math implementation.
rem No Unity player, native core, runtime initialization or headset.
"%CSC%" /nologo /unsafe /optimize+ /langversion:7.3 /platform:x64 /define:IL2CPP /nowarn:0169,0649,0414 /main:GUVR.PortalTests /out:build\PortalTests.exe src\managed\*.cs src\shared\*.cs src\il2cpp\*.cs tests\portal\PortalTests.cs
if errorlevel 1 (
    popd
    exit /b 1
)
build\PortalTests.exe
set "RESULT=%ERRORLEVEL%"
popd
exit /b %RESULT%
