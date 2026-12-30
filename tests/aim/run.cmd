@echo off
setlocal
pushd "%~dp0..\.."
set "aim_output=%TEMP%\Uni2VR-aim-%RANDOM%-%RANDOM%.exe"
set "aim_compiler="
for /f "usebackq delims=" %%I in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -find MSBuild\Current\Bin\Roslyn\csc.exe`) do set "aim_compiler=%%I"
if not defined aim_compiler (
    echo Roslyn csc.exe was not found in Visual Studio.
    popd
    exit /b 1
)
"%aim_compiler%" /nologo /unsafe /define:IL2CPP /nowarn:0169,0649,0414 /main:GUVR.TwoHandAimTests /out:"%aim_output%" src\managed\*.cs src\shared\*.cs src\il2cpp\*.cs tests\aim\TwoHandAimTests.cs
if errorlevel 1 (
    popd
    exit /b 1
)
"%aim_output%"
set "aim_result=%errorlevel%"
del "%aim_output%"
popd
exit /b %aim_result%
