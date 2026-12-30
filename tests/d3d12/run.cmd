@echo off
setlocal
pushd "%~dp0..\.." || exit /b 1
if not defined UNI2VR_CORE set "UNI2VR_CORE=%CD%\src\core"
if not exist "%UNI2VR_CORE%\lifecycle.h" (
    echo Point UNI2VR_CORE at the shared coordinator headers.
    goto fail
)
call "%~dp0screen.cmd" || goto fail
if /i "%~1"=="warp" goto warp
if not defined UNITY_PLUGIN_API for /d %%D in ("%ProgramFiles%\Unity\Hub\Editor\6000.*") do if exist "%%~D\Editor\Data\PluginAPI\IUnityGraphicsD3D12.h" set "UNITY_PLUGIN_API=%%~D\Editor\Data\PluginAPI"
if not defined UNITY_PLUGIN_API (
    echo SKIP D3D12 provider tests. Set UNITY_PLUGIN_API to Unity 6 Editor\Data\PluginAPI to enable.
    popd
    exit /b 0
)
if not exist "%UNITY_PLUGIN_API%\IUnityGraphicsD3D12.h" (
    echo Point UNITY_PLUGIN_API at Unity Editor\Data\PluginAPI.
    goto fail
)
:warp
set "FINDVS=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%FINDVS%" goto fail
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
for /f "usebackq delims=" %%V in (`"%FINDVS%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VSROOT=%%V"
if not defined VSROOT goto fail
if /i "%~1"=="warp" (
    call :test x64 warp || goto fail
    call "%~dp0eyes12.cmd" || goto fail
    call "%~dp0panels12.cmd" || goto fail
    popd
    exit /b 0
)
call :test x64 || goto fail
call :test x86 || goto fail
popd
exit /b 0
:fail
popd
exit /b 1

:test
setlocal
set "OUT=%CD%\build\d3d12\%1"
if not exist "%OUT%" mkdir "%OUT%" || exit /b 1
set "TEMP=%OUT%"
set "TMP=%OUT%"
call "%VSROOT%\VC\Auxiliary\Build\vcvarsall.bat" %1 || exit /b 1
if "%2"=="warp" (
    cl /nologo /O2 /MT /UNDEBUG /std:c++17 /EHsc /W4 /WX /utf-8 /Isrc\core /Fo"%OUT%\\" /Fe"%OUT%\warp.exe" src\core\d3d12_graphics.cpp tests\d3d12\warp.cpp /link d3d12.lib dxgi.lib || exit /b 1
    "%OUT%\warp.exe" || exit /b 1
    exit /b 0
)
cl /nologo /O2 /MT /UNDEBUG /DUNI2VR_UNITY_PLUGIN /std:c++17 /EHsc /W4 /WX /utf-8 /I"%UNITY_PLUGIN_API%" /I"%UNI2VR_CORE%" /Isrc\core /Fo"%OUT%\\" /Fe"%OUT%\test.exe" src\core\d3d12_graphics.cpp tests\d3d12\mock.cpp tests\d3d12\test.cpp || exit /b 1
"%OUT%\test.exe" || exit /b 1
exit /b 0
