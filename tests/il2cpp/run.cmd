@echo off
setlocal
for %%I in ("%~dp0..\..") do set "ROOT=%%~fI"
set "VS=%VSINSTALLDIR%"
set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"
if not defined VS for /f "usebackq tokens=*" %%I in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VS=%%I"
if not exist "%VS%\VC\Auxiliary\Build\vcvarsall.bat" exit /b 1
set "CSC=%VS%\MSBuild\Current\Bin\Roslyn\csc.exe"
set "NET=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
set "OUT=%ROOT%\build\abi"
if not exist "%OUT%" mkdir "%OUT%"
set "TEMP=%OUT%"
set "TMP=%OUT%"
call :test x86 4 || exit /b 1
call :test x64 8 || exit /b 1
call :launcher || exit /b 1
exit /b 0

:launcher
setlocal
pushd "%OUT%" || exit /b 1
findstr /l /c:",bin/x64/GUVR.Il2Cpp.dll" "%ROOT%\build.cmd" >nul || goto fail
findstr /l /c:",bin/x86/GUVR.Il2Cpp.dll" "%ROOT%\build.cmd" >nul || goto fail
findstr /l /c:",bin/GUVR.Il2Cpp.dll" "%ROOT%\build.cmd" >nul && goto fail
for %%A in (x86 x64) do "%CSC%" /nologo /optimize+ /langversion:7.3 /noconfig /nostdlib+ /unsafe /define:IL2CPP /target:library /platform:%%A /nowarn:0162,0169,0414,0649 /r:"%NET%\mscorlib.dll" /r:"%NET%\System.dll" /r:"%NET%\System.Core.dll" /out:%%A\GUVR.Il2Cpp.dll "%ROOT%\src\managed\*.cs" "%ROOT%\src\shared\*.cs" "%ROOT%\src\il2cpp\*.cs" || goto fail
rem Use a marker resource for the shared Mono assembly.
"%CSC%" /nologo /optimize+ /langversion:7.3 /target:exe /platform:x64 /main:LauncherTests /r:"%NET%\System.Windows.Forms.dll" /r:"%NET%\System.Drawing.dll" /r:"%NET%\System.Management.dll" /resource:x64\GUVR.Il2Cpp.dll,bin/x64/GUVR.Il2Cpp.dll /resource:x86\GUVR.Il2Cpp.dll,bin/x86/GUVR.Il2Cpp.dll /resource:"%~dp0LauncherTests.cs",bin/GUVR.Managed.dll /out:LauncherTests.exe "%~dp0LauncherTests.cs" "%ROOT%\src\app\*.cs" "%ROOT%\src\shared\Options.cs" "%ROOT%\src\shared\Diagnosis.cs" "%ROOT%\src\shared\Formats.cs" "%ROOT%\src\shared\Lang*.cs" "%ROOT%\src\managed\Bindings.cs" || goto fail
.\LauncherTests.exe || goto fail
popd
exit /b 0

:test
setlocal
call "%VS%\VC\Auxiliary\Build\vcvarsall.bat" %1 >nul || exit /b 1
if not exist "%OUT%\%1" mkdir "%OUT%\%1"
pushd "%OUT%\%1" || exit /b 1
cl /nologo /O2 /MT /std:c++17 /EHsc /W4 /WX /LD "%~dp0Fixture.cpp" /link /OUT:GameAssembly.dll || goto fail
set "MH=%ROOT%\third_party\minhook\src"
if "%1"=="x86" (
    cl /nologo /O2 /MT /std:c++17 /EHsc /LD "%ROOT%\src\core\il2cpp.cpp" "%~dp0TestCore.cpp" "%MH%\buffer.c" "%MH%\hook.c" "%MH%\trampoline.c" "%MH%\hde\hde32.c" /link /OUT:guvr_core.dll || goto fail
) else (
    cl /nologo /O2 /MT /std:c++17 /EHsc /c "%ROOT%\src\core\il2cpp.cpp" || goto fail
)
"%CSC%" /nologo /optimize+ /langversion:7.3 /noconfig /nostdlib+ /unsafe /define:IL2CPP /target:exe /platform:%1 /nowarn:0162,0169,0414,0649 /r:"%NET%\mscorlib.dll" /r:"%NET%\System.dll" /r:"%NET%\System.Core.dll" /out:AbiTests.exe "%ROOT%\src\managed\*.cs" "%ROOT%\src\shared\*.cs" "%ROOT%\src\il2cpp\*.cs" "%~dp0AbiTests.cs" || goto fail
.\AbiTests.exe %2 || goto fail
popd
exit /b 0
:fail
popd
exit /b 1
