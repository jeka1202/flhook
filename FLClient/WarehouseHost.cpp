#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <cstdio>
int main(){
    HMODULE h=LoadLibraryW(L"FLClientWarehouse.dll");
    if(!h)return 1;
    auto status=reinterpret_cast<LONG(__cdecl*)()>(GetProcAddress(h,"FLClientWarehouseStatus"));
    if(!status)status=reinterpret_cast<LONG(__cdecl*)()>(GetProcAddress(h,"_FLClientWarehouseStatus"));
    auto test=reinterpret_cast<int(__cdecl*)()>(GetProcAddress(h,"FLClientWarehouseProtocolTest"));
    if(!test)test=reinterpret_cast<int(__cdecl*)()>(GetProcAddress(h,"_FLClientWarehouseProtocolTest"));
    if(!status||status()!=-1||!test||test()!=1){FreeLibrary(h);return 2;}
    puts("PASS: unsupported process refused; WH2 complete-page and incomplete-frame validation");
    FreeLibrary(h);return 0;
}
