@echo off
rem Run from a Visual Studio developer prompt, or find an installed C++ toolset.
setlocal
pushd "%~dp0..\.." || exit /b 1
if not exist build\depth mkdir build\depth
set "TEMP=%CD%\build\depth"
set "TMP=%TEMP%"
where cl >nul 2>nul && goto compile
set "FINDVS=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%FINDVS%" goto fail
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
for /f "usebackq delims=" %%V in (`"%FINDVS%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSROOT=%%V"
if not defined VSROOT goto fail
call "%VSROOT%\VC\Auxiliary\Build\vcvarsall.bat" x64 || goto fail
:compile
cl /nologo /std:c++17 /EHsc /W4 /WX /utf-8 /Ithird_party\openxr\include /Fobuild\depth\test.obj /Febuild\depth\test.exe tests\depth\test.cpp d3dcompiler.lib || goto fail
build\depth\test.exe || goto fail
cl /nologo /std:c++17 /EHsc /W4 /WX /utf-8 /Ithird_party\openxr\include /Fobuild\depth\motion.obj /Febuild\depth\motion.exe tests\depth\motion.cpp d3dcompiler.lib d3d11.lib || goto fail
build\depth\motion.exe || goto fail
cl /nologo /std:c++17 /EHsc /W4 /WX /utf-8 /DTEST_D3D12 /Ithird_party\openxr\include /Fobuild\depth\motion12.obj /Febuild\depth\motion12.exe tests\depth\motion.cpp d3dcompiler.lib d3d12.lib dxgi.lib || goto fail
build\depth\motion12.exe || goto fail
build\depth\motion12.exe d24 || goto fail
cl /nologo /std:c++17 /EHsc /W4 /WX /utf-8 /Ithird_party\openxr\include /LD /Fobuild\depth\bridge.obj /Febuild\depth\guvr_core.dll tests\depth\bridge.cpp /link /IMPLIB:build\depth\bridge.lib || goto fail
set "ARCH=%VSCMD_ARG_TGT_ARCH%"
if not defined ARCH set "ARCH=x64"
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /nowarn:0649 /platform:%ARCH% /out:build\depth\camera.exe tests\depth\camera.cs src\managed\EyeDepth.cs || goto fail
build\depth\camera.exe || goto fail
popd
exit /b 0
:fail
popd
exit /b 1
