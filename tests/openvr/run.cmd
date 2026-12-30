@echo off
setlocal
pushd "%~dp0..\.." || exit /b 1
if not exist build\openvr mkdir build\openvr
set "TMP=%CD%\build\openvr"
set "TEMP=%TMP%"
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
for /f "delims=" %%V in ('vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath') do set "VSROOT=%%V"
if not defined VSROOT goto fail
call :test x64 || goto fail
call :test x86 || goto fail
popd
exit /b 0
:test
setlocal
call "%VSROOT%\VC\Auxiliary\Build\vcvarsall.bat" %1 >nul || exit /b 1
cl /nologo /std:c++17 /EHsc /W4 /WX /O2 /MT /utf-8 /Fobuild\openvr\%1.obj /Febuild\openvr\%1.exe tests\openvr\test.cpp || exit /b 1
build\openvr\%1.exe || exit /b 1
exit /b 0
:fail
popd
exit /b 1
