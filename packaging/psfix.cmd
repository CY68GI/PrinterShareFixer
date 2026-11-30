@echo off
setlocal
set "APP=%~dp0PrinterShareFixer.exe"

if not exist "%APP%" (
    echo PrinterShareFixer.exe was not found next to psfix.cmd.
    exit /b 1
)

if "%~1"=="" (
    call "%APP%" help
) else (
    call "%APP%" %*
)

exit /b %ERRORLEVEL%
