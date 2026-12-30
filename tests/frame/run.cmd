@echo off
rem Run from a Visual Studio developer prompt, or find an installed C++ toolset.
setlocal
pushd "%~dp0..\.." || exit /b 1
if not exist build\frame mkdir build\frame
set "TEMP=%CD%\build\frame"
set "TMP=%TEMP%"
where cl >nul 2>nul && goto compile
set "FINDVS=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%FINDVS%" goto fail
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
for /f "usebackq delims=" %%V in (`"%FINDVS%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSROOT=%%V"
if not defined VSROOT goto fail
call "%VSROOT%\VC\Auxiliary\Build\vcvarsall.bat" x64 || goto fail
:compile
cl /nologo /std:c++17 /EHsc /W4 /WX /utf-8 /Ithird_party\openxr\include /Fobuild\frame\test.obj /Febuild\frame\test.exe tests\frame\test.cpp || goto fail
build\frame\test.exe || goto fail
cl /nologo /std:c++17 /EHsc /W4 /WX /utf-8 /Fobuild\frame\lifecycle.obj /Febuild\frame\lifecycle.exe tests\frame\lifecycle.cpp || goto fail
build\frame\lifecycle.exe || goto fail
popd
exit /b 0
:fail
popd
exit /b 1
