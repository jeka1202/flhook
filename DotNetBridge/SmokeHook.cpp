#include "Abi.h"
#include <cwchar>
static bool replied=false;
__declspec(dllexport) void PrintUserCmdText(unsigned int client,std::wstring format,...) {
    va_list args; va_start(args,format);
    const wchar_t* value=va_arg(args,const wchar_t*); va_end(args);
    replied=(client==42 && format==L"%ls" && value && wcscmp(value,L"C# plugin works! Client ID: 42")==0);
}
extern "C" __declspec(dllexport) int __cdecl BridgeSmokeMarker(){return 1;}
extern "C" __declspec(dllexport) int __cdecl BridgeSmokeReplied(){return replied?1:0;}
