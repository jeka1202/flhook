@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "zip=FLPilot-0.15.0-SUR-Full-win-x86.zip"
if exist "%zip%" goto verify
copy /b "FLPilot-0.15.0-SUR-Full-win-x86.zip.001"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.002"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.003"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.004"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.005"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.006"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.007"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.008"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.009"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.010"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.011"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.012"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.013"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.014"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.015"+"FLPilot-0.15.0-SUR-Full-win-x86.zip.016" "%zip%.tmp" >nul || goto failed
powershell.exe -NoProfile -Command "if ((Get-FileHash -LiteralPath '%zip%.tmp' -Algorithm SHA256).Hash -ne '35224d9672f20b5584d8230f967ea2fd52168c29934b32ee8103b6438bcaec24') {exit 1}" || goto failed
ren "%zip%.tmp" "%zip%" || goto failed
:verify
powershell.exe -NoProfile -Command "if ((Get-FileHash -LiteralPath '%zip%' -Algorithm SHA256).Hash -ne '35224d9672f20b5584d8230f967ea2fd52168c29934b32ee8103b6438bcaec24') {exit 1}" || goto failed
echo Verified %zip%
popd
pause
exit /b 0
:failed
echo Assembly or SHA256 verification failed. Check all 16 parts.
popd
pause
exit /b 1
