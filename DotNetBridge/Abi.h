#pragma once
// Minimal ABI extracted from supplied FLHook Discovery 3.1.0 SDK plugin.h.
// Release MSVC x86 only; do not use with an unverified FLHook build.
#include <windows.h>
#include <string>
#include <list>
enum PLUGIN_RETURNCODE { DEFAULT_RETURNCODE=0, SKIPPLUGINS=1, SKIPPLUGINS_NOFUNCTIONCALL=2, NOFUNCTIONCALL=3 };
enum PLUGIN_CALLBACKS { PLUGIN_HkIServerImpl_Update=0, PLUGIN_UserCmd_Process=187 };
struct PLUGIN_HOOKINFO {
    FARPROC* pFunc;
    PLUGIN_CALLBACKS eCallbackID;
    int iPriority;
    PLUGIN_HOOKINFO(FARPROC* f, PLUGIN_CALLBACKS id, int p):pFunc(f),eCallbackID(id),iPriority(p){}
};
struct PLUGIN_INFO {
    std::string sName,sShortName;
    bool bMayPause,bMayUnload;
    PLUGIN_RETURNCODE* ePluginReturnCode;
    std::list<PLUGIN_HOOKINFO> lstHooks;
};
static_assert(sizeof(void*)==4,"Win32 only");
static_assert(_ITERATOR_DEBUG_LEVEL==0,"Release STL ABI only");
#define BRIDGE_PRINT_EXPORT "?PrintUserCmdText@@YAXIV?$basic_string@_WU?$char_traits@_W@std@@V?$allocator@_W@2@@std@@ZZ"
