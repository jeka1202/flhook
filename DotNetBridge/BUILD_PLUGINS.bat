@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (echo Install .NET Framework 4.8 first.& exit /b 1)
if not exist "FLHook.NET.SDK.dll" (echo SDK missing.& exit /b 1)
if not exist "Compiled" mkdir "Compiled"
for %%F in ("Plugins\*.cs") do (
    "%CSC%" /nologo /target:library /platform:x86 /optimize+ /reference:"FLHook.NET.SDK.dll" /out:"Compiled\%%~nF.dll" "%%F"
    if errorlevel 1 exit /b 1
)
echo Build complete. Restart the test server to load plugins.
exit /b 0
