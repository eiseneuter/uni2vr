@echo off
setlocal
pushd "%~dp0..\.." || exit /b 1
call :test %1
set "RESULT=%ERRORLEVEL%"
popd
exit /b %RESULT%

:test
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
set "VSROOT="
for /f "usebackq delims=" %%V in (`vswhere.exe -latest -products * -requires Microsoft.Component.MSBuild Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSROOT=%%V"
if not defined VSROOT (
    echo Install Visual Studio with MSBuild, C# and the C++ x64 toolset.
    exit /b 1
)
set "OUT=build\roomscale"
if not "%~1"=="" set "OUT=%~1"
if not exist "%OUT%" mkdir "%OUT%" || exit /b 1
rem Production policy with Unity math from the x64 wrapper, then the scripted native bridge.
"%VSROOT%\MSBuild\Current\Bin\Roslyn\csc.exe" /nologo /optimize+ /unsafe /langversion:7.3 /nowarn:0169,0649,0414 /define:IL2CPP /platform:x64 /target:exe /main:RoomscaleTests /out:"%OUT%\tests.exe" src\managed\*.cs src\shared\*.cs src\il2cpp\*.cs tests\roomscale\RoomscaleTests.cs || exit /b 1
"%OUT%\tests.exe" || exit /b 1
call "%VSROOT%\VC\Auxiliary\Build\vcvarsall.bat" x64 >nul || exit /b 1
set "MH=third_party\minhook\src"
cl /nologo /std:c++17 /EHsc /utf-8 /Fo"%OUT%\\" /Fe"%OUT%\adapter.exe" tests\roomscale\adapter.cpp "%MH%\buffer.c" "%MH%\hook.c" "%MH%\trampoline.c" "%MH%\hde\hde64.c" || exit /b 1
"%OUT%\adapter.exe"
exit /b %ERRORLEVEL%
