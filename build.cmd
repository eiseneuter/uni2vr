@echo off
rem build.cmd <Managed folder of a Unity 5.x game> <Managed folder of a Unity 4.6 game> <Managed folder of a Unity 4.3 game>, only used as compile references  ->  build\Uni2VR.exe
setlocal
set ROOT=%~dp0
set REF=%~1
set REF4=%~2
set REF43=%~3
set DEF=
if "%UNI2VR_DEV%"=="1" set DEF=/define:DEV
set VS=C:\Program Files\Microsoft Visual Studio\18\Community
set CSC="%VS%\MSBuild\Current\Bin\Roslyn\csc.exe" /nologo /optimize+ /langversion:7.3 %DEF%
set NET=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
rem UNI2VR_DEV=1: the developer build with switches for single fixes (see src\managed\Fixes.cs)  ->  build\Uni2VR.Dev.exe
set EXE=Uni2VR.exe
if "%UNI2VR_DEV%"=="1" set EXE=Uni2VR.Dev.exe
if "%UNI2VR_PACKAGE_OPENVR%"=="1" (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%ROOT%third_party\openvr\restore.ps1" || exit /b 1
)
call :native x64 || exit /b 1
call :native x86 || exit /b 1
set OUT=%ROOT%build
rem Unity's native functions under their own names, for games that stripped Unity's C# (see src\rescue)
%CSC% /noconfig /nostdlib+ /target:library /r:"%REF%\mscorlib.dll" /out:"%OUT%\GUVR.Rescue.dll" "%ROOT%src\rescue\*.cs" || exit /b 1
%CSC% /noconfig /nostdlib+ /target:library /r:"%REF%\mscorlib.dll" /r:"%REF%\System.dll" /r:"%REF%\System.Core.dll" /r:"%REF%\UnityEngine.dll" /r:rescue="%OUT%\GUVR.Rescue.dll" /out:"%OUT%\GUVR.Managed.dll" "%ROOT%src\managed\*.cs" "%ROOT%src\shared\*.cs" || exit /b 1
%CSC% /noconfig /nostdlib+ /define:UNITY4 /target:library /r:"%REF4%\mscorlib.dll" /r:"%REF4%\System.dll" /r:"%REF4%\System.Core.dll" /r:"%REF4%\UnityEngine.dll" /out:"%OUT%\GUVR.Managed4.dll" "%ROOT%src\managed\*.cs" "%ROOT%src\shared\*.cs" || exit /b 1
%CSC% /noconfig /nostdlib+ /define:UNITY4;UNITY43 /target:library /r:"%REF43%\mscorlib.dll" /r:"%REF43%\System.dll" /r:"%REF43%\System.Core.dll" /r:"%REF43%\UnityEngine.dll" /out:"%OUT%\GUVR.Managed43.dll" "%ROOT%src\managed\*.cs" "%ROOT%src\shared\*.cs" || exit /b 1
for %%A in (x64 x86) do %CSC% /noconfig /nostdlib+ /unsafe /define:IL2CPP /target:library /platform:%%A /r:"%NET%\mscorlib.dll" /r:"%NET%\System.dll" /r:"%NET%\System.Core.dll" /out:"%OUT%\%%A\GUVR.Il2Cpp.dll" "%ROOT%src\managed\*.cs" "%ROOT%src\shared\*.cs" "%ROOT%src\il2cpp\*.cs" || exit /b 1
set RES=/resource:"%OUT%\GUVR.Rescue.dll",bin/GUVR.Rescue.dll /resource:"%OUT%\x64\GUVR.Il2Cpp.dll",bin/x64/GUVR.Il2Cpp.dll /resource:"%OUT%\x86\GUVR.Il2Cpp.dll",bin/x86/GUVR.Il2Cpp.dll /resource:"%OUT%\GUVR.Managed.dll",bin/GUVR.Managed.dll /resource:"%OUT%\GUVR.Managed4.dll",bin/GUVR.Managed4.dll /resource:"%OUT%\GUVR.Managed43.dll",bin/GUVR.Managed43.dll
for %%A in (x64 x86) do for %%F in (guvr_loader.dll guvr_core.dll openxr_loader.dll) do call set RES=%%RES%% /resource:"%OUT%\%%A\%%F",bin/%%A/%%F
if "%UNI2VR_PACKAGE_OPENVR%"=="1" (
    for %%A in (x64 x86) do call set RES=%%RES%% /resource:"%OUT%\%%A\uni2vr_openvr.dll",bin/%%A/uni2vr_openvr.dll
)
set RES=%RES% /resource:"%ROOT%third_party\openvr\LICENSE",licenses/Valve-OpenVR.txt
set RES=%RES% /resource:"%OUT%\x86\Uni2VR.Attach32.exe",bin/x86/Uni2VR.Attach32.exe
set RES=%RES% /resource:"%ROOT%LICENSE",licenses/Uni2VR.txt /resource:"%ROOT%third_party\LICENSES.txt",licenses/Third-party.txt
for %%F in ("%ROOT%rules\*.ini") do call set RES=%%RES%% /resource:"%%F",rules/%%~nxF
%CSC% /target:winexe /platform:x64 /win32manifest:"%ROOT%src\app\app.manifest" /win32icon:"%ROOT%src\app\app.ico" /resource:"%ROOT%src\app\app.ico",app.ico /r:"%NET%\System.Windows.Forms.dll" /r:"%NET%\System.Drawing.dll" /r:"%NET%\System.Management.dll" %RES% /out:"%OUT%\%EXE%" "%ROOT%src\app\*.cs" "%ROOT%src\shared\Options.cs" "%ROOT%src\shared\Diagnosis.cs" "%ROOT%src\shared\Formats.cs" "%ROOT%src\shared\Lang*.cs" "%ROOT%src\managed\Bindings.cs" || exit /b 1
echo BUILD OK
exit /b 0

:native
setlocal
set OUT=%ROOT%build\%1
set MH=%ROOT%third_party\minhook\src
if not exist "%OUT%\obj" mkdir "%OUT%\obj"
call "%VS%\VC\Auxiliary\Build\vcvarsall.bat" %1 >nul 2>nul || exit /b 1
rem the version stands in one place, src\shared\Options.cs, and goes into every file we make
set VER=
for /f "tokens=5 delims==; " %%V in ('findstr /c:"const string Version" "%ROOT%src\shared\Options.cs"') do set VER=%%~V
set CL=/nologo /O2 /MT /utf-8 /DGUVR_VERSION=\"%VER%\"
for %%N in (loader core attach) do rc /nologo /dGUVR_%%N /dGUVR_COMMA=%VER:.=,% /dGUVR_VERSION=%VER% /fo"%OUT%\obj\%%N_ver.res" "%ROOT%src\shared\version.rc" || exit /b 1
cl /std:c++17 /EHsc /LD /Fo"%OUT%\obj\\" "%ROOT%src\loader\loader.cpp" /link user32.lib version.lib "%OUT%\obj\loader_ver.res" /OUT:"%OUT%\guvr_loader.dll" /IMPLIB:"%OUT%\obj\l.lib" || exit /b 1
if "%1"=="x86" cl /std:c++17 /EHsc /Fo"%OUT%\obj\\" "%ROOT%src\inject\inject.cpp" /link /SUBSYSTEM:WINDOWS /ENTRY:wmainCRTStartup "%OUT%\obj\attach_ver.res" /OUT:"%OUT%\Uni2VR.Attach32.exe" || exit /b 1
rc /nologo /fo"%OUT%\obj\core.res" "%ROOT%src\core\core.rc" || exit /b 1
cl /std:c++17 /EHsc /LD /I"%ROOT%third_party\openxr\include" /Fo"%OUT%\obj\\" "%ROOT%src\core\core.cpp" "%ROOT%src\core\d3d12_graphics.cpp" "%ROOT%src\core\pad.cpp" "%ROOT%src\core\cull.cpp" "%ROOT%src\core\keep.cpp" "%ROOT%src\core\il2cpp.cpp" "%ROOT%src\core\cursor.cpp" "%MH%\buffer.c" "%MH%\hook.c" "%MH%\trampoline.c" "%MH%\hde\hde32.c" "%MH%\hde\hde64.c" "%OUT%\obj\core.res" "%OUT%\obj\core_ver.res" /link "%ROOT%third_party\openxr\%1\openxr_loader.lib" d3d11.lib dxgi.lib d3dcompiler.lib dxguid.lib user32.lib /OUT:"%OUT%\guvr_core.dll" /IMPLIB:"%OUT%\obj\c.lib" || exit /b 1
copy /y "%ROOT%third_party\openxr\%1\openxr_loader.dll" "%OUT%\" >nul || exit /b 1
exit /b 0
