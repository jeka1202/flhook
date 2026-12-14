#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <cstdio>
int main(){
    HMODULE dll=LoadLibraryW(L"FLClientProbe.dll");
    if(!dll)return 1;
    auto status=reinterpret_cast<LONG(__cdecl*)()>(GetProcAddress(dll,"FLClientProbeStatus"));
    if(!status)status=reinterpret_cast<LONG(__cdecl*)()>(GetProcAddress(dll,"_FLClientProbeStatus"));
    if(!status||status()!=-1){FreeLibrary(dll);return 2;}
    FreeLibrary(dll);
    puts("PASS: unsupported host refused; no UI patches installed");
    return 0;
}
