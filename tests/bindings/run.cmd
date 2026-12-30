@echo off
setlocal
set "compiler=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" (
    echo The .NET Framework 4.x C# compiler is required.>&2
    exit /b 1
)

set "scratch=%TEMP%\Uni2VR-bindings-%RANDOM%-%RANDOM%"
mkdir "%scratch%" || exit /b 1
"%compiler%" /nologo /out:"%scratch%\BindingsTests.exe" "%~dp0..\..\src\managed\Bindings.cs" "%~dp0BindingsTests.cs"
set "result=%errorlevel%"
if not "%result%"=="0" goto cleanup
"%scratch%\BindingsTests.exe"
set "result=%errorlevel%"

:cleanup
if exist "%scratch%\BindingsTests.exe" del "%scratch%\BindingsTests.exe"
rmdir "%scratch%"
exit /b %result%
