@echo off
setlocal
set "found="
set "failed="
for /d %%D in ("%~dp0*") do if exist "%%~fD\run.cmd" (
    set "found=1"
    echo [%%~nxD]
    call "%%~fD\run.cmd" || set "failed=1"
)
if not defined found (
    echo No offline tests found.>&2
    exit /b 1
)
if defined failed exit /b 1
exit /b 0
