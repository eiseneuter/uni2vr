@echo off
setlocal
pushd "%~dp0..\.." || exit /b 1
if not exist build\d3d12 mkdir build\d3d12
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /warnaserror /optimize+ /out:build\d3d12\screen.exe src\managed\Screen12.cs tests\d3d12\Screen12Tests.cs || goto fail
build\d3d12\screen.exe || goto fail
popd
exit /b 0
:fail
popd
exit /b 1
