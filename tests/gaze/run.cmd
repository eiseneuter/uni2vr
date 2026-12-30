@echo off
setlocal
pushd "%~dp0..\.." || exit /b 1
if not exist build\gaze mkdir build\gaze
set "TEMP=%CD%\build\gaze"
set "TMP=%TEMP%"
set "FINDVS=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%FINDVS%" goto fail
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
for /f "usebackq delims=" %%V in (`"%FINDVS%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSROOT=%%V"
if not defined VSROOT goto fail
for %%A in (x86 x64) do call :check %%A || goto fail
popd
exit /b 0
:fail
popd
exit /b 1

:check
setlocal
call "%VSROOT%\VC\Auxiliary\Build\vcvarsall.bat" %1 || exit /b 1
set "CL=/nologo /std:c++17 /O2 /MT /EHsc /utf-8 /Ithird_party\openxr\include"
cl /c /Fobuild\gaze\core-%1.obj src\core\core.cpp || exit /b 1
cl /W4 /WX /Fobuild\gaze\test-%1.obj /Febuild\gaze\test-%1.exe tests\gaze\test.cpp || exit /b 1
build\gaze\test-%1.exe || exit /b 1
if not exist build\gaze\%1 mkdir build\gaze\%1
cl /W4 /WX /LD /Fobuild\gaze\%1\api.obj tests\gaze\api.cpp /link /implib:build\gaze\%1\api.lib /out:build\gaze\%1\guvr_core.dll || exit /b 1
"%VSROOT%\MSBuild\Current\Bin\Roslyn\csc.exe" /nologo /langversion:7.3 /platform:%1 /out:build\gaze\%1\scope.exe tests\gaze\Scope.cs src\managed\Ty.cs src\managed\SceneRates12.cs || exit /b 1
build\gaze\%1\scope.exe || exit /b 1
exit /b 0
