@echo off
rem build.cmd <Managed folder of a Unity 5.x game> <Managed folder of a Unity 4.6 game> <Managed folder of a Unity 4.3 game>, only used as compile references  ->  build\Uni2VR.exe
setlocal
set ROOT=%~dp0
set REF=%~1
set REF4=%~2
set REF43=%~3
set VS=C:\Program Files\Microsoft Visual Studio\18\Community
set CSC="%VS%\MSBuild\Current\Bin\Roslyn\csc.exe" /nologo /optimize+ /langversion:7.3
set NET=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
call :native x64 || exit /b 1
call :native x86 || exit /b 1
set OUT=%ROOT%build
rem Unity's native functions under their own names, for games that stripped Unity's C# (see src\rescue)
%CSC% /noconfig /nostdlib+ /target:library /r:"%REF%\mscorlib.dll" /out:"%OUT%\GUVR.Rescue.dll" "%ROOT%src\rescue\*.cs" || exit /b 1
%CSC% /noconfig /nostdlib+ /target:library /r:"%REF%\mscorlib.dll" /r:"%REF%\System.dll" /r:"%REF%\System.Core.dll" /r:"%REF%\UnityEngine.dll" /r:rescue="%OUT%\GUVR.Rescue.dll" /out:"%OUT%\GUVR.Managed.dll" "%ROOT%src\managed\*.cs" "%ROOT%src\shared\*.cs" || exit /b 1
%CSC% /noconfig /nostdlib+ /define:UNITY4 /target:library /r:"%REF4%\mscorlib.dll" /r:"%REF4%\System.dll" /r:"%REF4%\System.Core.dll" /r:"%REF4%\UnityEngine.dll" /out:"%OUT%\GUVR.Managed4.dll" "%ROOT%src\managed\*.cs" "%ROOT%src\shared\*.cs" || exit /b 1
%CSC% /noconfig /nostdlib+ /define:UNITY4;UNITY43 /target:library /r:"%REF43%\mscorlib.dll" /r:"%REF43%\System.dll" /r:"%REF43%\System.Core.dll" /r:"%REF43%\UnityEngine.dll" /out:"%OUT%\GUVR.Managed43.dll" "%ROOT%src\managed\*.cs" "%ROOT%src\shared\*.cs" || exit /b 1
%CSC% /noconfig /nostdlib+ /unsafe /define:IL2CPP /target:library /platform:x64 /r:"%NET%\mscorlib.dll" /r:"%NET%\System.dll" /r:"%NET%\System.Core.dll" /out:"%OUT%\GUVR.Il2Cpp.dll" "%ROOT%src\managed\*.cs" "%ROOT%src\shared\*.cs" "%ROOT%src\il2cpp\*.cs" || exit /b 1
set RES=/resource:"%OUT%\GUVR.Rescue.dll",bin/GUVR.Rescue.dll /resource:"%OUT%\GUVR.Il2Cpp.dll",bin/GUVR.Il2Cpp.dll /resource:"%OUT%\GUVR.Managed.dll",bin/GUVR.Managed.dll /resource:"%OUT%\GUVR.Managed4.dll",bin/GUVR.Managed4.dll /resource:"%OUT%\GUVR.Managed43.dll",bin/GUVR.Managed43.dll
for %%A in (x64 x86) do for %%F in (guvr_loader.dll guvr_core.dll openxr_loader.dll inject.exe) do call set RES=%%RES%% /resource:"%OUT%\%%A\%%F",bin/%%A/%%F
for %%F in ("%ROOT%rules\*.ini") do call set RES=%%RES%% /resource:"%%F",rules/%%~nxF
%CSC% /target:winexe /platform:x64 /win32manifest:"%ROOT%src\app\app.manifest" /r:"%NET%\System.Windows.Forms.dll" /r:"%NET%\System.Drawing.dll" /r:"%NET%\System.Management.dll" %RES% /out:"%OUT%\Uni2VR.exe" "%ROOT%src\app\*.cs" "%ROOT%src\shared\Options.cs" "%ROOT%src\shared\Lang*.cs" "%ROOT%src\managed\Bindings.cs" || exit /b 1
echo BUILD OK
exit /b 0

:native
setlocal
set OUT=%ROOT%build\%1
set MH=%ROOT%third_party\minhook\src
if not exist "%OUT%\obj" mkdir "%OUT%\obj"
call "%VS%\VC\Auxiliary\Build\vcvarsall.bat" %1 >nul 2>nul || exit /b 1
set CL=/nologo /O2 /MT /utf-8
cl /std:c++17 /EHsc /LD /Fo"%OUT%\obj\\" "%ROOT%src\loader\loader.cpp" /link user32.lib version.lib /OUT:"%OUT%\guvr_loader.dll" /IMPLIB:"%OUT%\obj\l.lib" || exit /b 1
cl /std:c++17 /EHsc /Fo"%OUT%\obj\\" "%ROOT%src\inject\inject.cpp" /link /SUBSYSTEM:WINDOWS /ENTRY:wmainCRTStartup /OUT:"%OUT%\inject.exe" || exit /b 1
rc /nologo /fo"%OUT%\obj\core.res" "%ROOT%src\core\core.rc" || exit /b 1
cl /std:c++17 /EHsc /LD /I"%ROOT%third_party\openxr\include" /Fo"%OUT%\obj\\" "%ROOT%src\core\core.cpp" "%ROOT%src\core\pad.cpp" "%ROOT%src\core\cull.cpp" "%ROOT%src\core\il2cpp.cpp" "%ROOT%src\core\cursor.cpp" "%MH%\buffer.c" "%MH%\hook.c" "%MH%\trampoline.c" "%MH%\hde\hde32.c" "%MH%\hde\hde64.c" "%OUT%\obj\core.res" /link "%ROOT%third_party\openxr\%1\openxr_loader.lib" d3d11.lib dxgi.lib d3dcompiler.lib dxguid.lib user32.lib /OUT:"%OUT%\guvr_core.dll" /IMPLIB:"%OUT%\obj\c.lib" || exit /b 1
copy /y "%ROOT%third_party\openxr\%1\openxr_loader.dll" "%OUT%\" >nul || exit /b 1
exit /b 0
