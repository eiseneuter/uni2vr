@echo off
setlocal
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "OUT=%TEMP%\Uni2VR-contact-%RANDOM%-%RANDOM%.exe"
"%CSC%" /nologo /out:"%OUT%" "%~dp0..\..\src\managed\ContactEdge.cs" "%~dp0ContactChecks.cs"
if errorlevel 1 exit /b 1
"%OUT%"
set "RESULT=%ERRORLEVEL%"
del "%OUT%"
exit /b %RESULT%
