@echo off
cd /d "%~dp0"
cl /nologo /std:c++17 /utf-8 /LD /O2 /MT /W4 /EHsc /D_WIN32_WINNT=0x0601 NativeLive.cpp /link /MACHINE:X86 /SUBSYSTEM:WINDOWS,6.01 /OUT:FLNativeUILive.dll || exit /b 1
cl /nologo /std:c++17 /utf-8 /O2 /MT /W4 /EHsc LiveTest.cpp || exit /b 1
LiveTest.exe || exit /b 1
cl /nologo /std:c++17 /utf-8 /O2 /MT /W4 /EHsc CargoTest.cpp || exit /b 1
CargoTest.exe || exit /b 1
del CargoTest.obj CargoTest.exe
del NativeLive.obj LiveTest.obj LiveTest.exe FLNativeUILive.lib FLNativeUILive.exp
