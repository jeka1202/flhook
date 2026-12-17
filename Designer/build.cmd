@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x86 /optimize+ /r:System.Web.Extensions.dll /out:FLNativeUI.Designer.exe Designer.cs Storage.cs Bindings.cs Live.cs Frames.cs Gallery.cs /r:System.IO.Compression.dll /resource:Models.txt,Models.txt
if errorlevel 1 exit /b 1
start "" /wait FLNativeUI.Designer.exe --test
if errorlevel 1 (
 if exist error.txt type error.txt
 exit /b 1
)
