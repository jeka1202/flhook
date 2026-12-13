@echo off
setlocal
set "FLNET_ROOT=%~dp0"
echo Unblock only the trusted FLHook.NET files in this folder.
powershell.exe -NoProfile -Command "Get-ChildItem -LiteralPath $env:FLNET_ROOT -Recurse -File | Unblock-File -ErrorAction Stop"
if errorlevel 1 exit /b 1
echo Done.
exit /b 0
