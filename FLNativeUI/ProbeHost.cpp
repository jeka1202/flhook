#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdio.h>
int main(){
    HMODULE h=LoadLibraryW(L"FLNativeUI.dll");if(!h)return 1;
    auto status=reinterpret_cast<LONG(__cdecl*)()>(GetProcAddress(h,"FLNativeUIStatus"));
    if(!status||status()!=-1)return 2;
    FreeLibrary(h);puts("PASS: non-Freelancer host refused patch and unloaded safely.");return 0;
}
