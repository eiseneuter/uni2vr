@echo off
setlocal
pushd "%~dp0..\.." || exit /b 1
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
for /f "usebackq delims=" %%V in (`vswhere.exe -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSROOT=%%V"
call "%VSROOT%\VC\Auxiliary\Build\vcvarsall.bat" x64 >nul || goto fail
set "OUT=%CD%\build\d3d12\panels"
if not exist "%OUT%" mkdir "%OUT%" || goto fail
cl /nologo /std:c++17 /O2 /EHsc /MT /W4 /WX /UNDEBUG /utf-8 /Isrc\core /Fo"%OUT%\panels.obj" /Fe"%OUT%\panels.exe" tests\d3d12\panels12.cpp /link d3d12.lib d3dcompiler.lib dxgi.lib || goto fail
"%OUT%\panels.exe" || goto fail
popd
exit /b 0
:fail
popd
exit /b 1
