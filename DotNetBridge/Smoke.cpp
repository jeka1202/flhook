#include "GameApi.h"
#include <cstdio>
int main(int argc,char** argv) {
    HMODULE hook=LoadLibraryW(L"FLHook.dll");
    HMODULE engine=LoadLibraryW(L"server.dll");
    HMODULE bridge=LoadLibraryW(L"flhook_plugins\\FLBridge.dll");
    if(!hook||!engine||!bridge){printf("Load failed %lu\n",GetLastError());return 1;}
    typedef PLUGIN_INFO* (__cdecl *InfoFn)();
    auto infoFn=reinterpret_cast<InfoFn>(GetProcAddress(bridge,"?Get_PluginInfo@@YAPAUPLUGIN_INFO@@XZ"));
    if(!infoFn)return 2;
    PLUGIN_INFO* p=infoFn();
    if(argc>1){if(p)return 3;puts("Unsupported FLHook rejected");return 0;}
    if(!p||p->lstHooks.size()!=25||p->bMayUnload||p->bMayPause)return 4;
    typedef int (__stdcall *UpdateFn)();
    typedef bool (__cdecl *UserFn)(unsigned,const std::wstring&);
    typedef void (__stdcall *LaunchFn)(unsigned,unsigned);
    typedef void (__stdcall *CashFn)(int,unsigned);
    typedef void (__cdecl *DeathFn)(const std::wstring&,unsigned,unsigned,unsigned);
    UpdateFn update=nullptr;UserFn user=nullptr;LaunchFn launch=nullptr;CashFn cash=nullptr;DeathFn death=nullptr;
    for(auto& h:p->lstHooks) {
        if(h.eCallbackID==PLUGIN_HkIServerImpl_Update)update=reinterpret_cast<UpdateFn>(h.pFunc);
        if(h.eCallbackID==PLUGIN_UserCmd_Process)user=reinterpret_cast<UserFn>(h.pFunc);
        if((int)h.eCallbackID==4)launch=reinterpret_cast<LaunchFn>(h.pFunc);
        if((int)h.eCallbackID==89)cash=reinterpret_cast<CashFn>(h.pFunc);
        if((int)h.eCallbackID==155)death=reinterpret_cast<DeathFn>(h.pFunc);
    }
    if(!update||!user||!launch||!cash||!death)return 5;
    update();Sleep(160);update();
    launch(900,42);cash(-10,42);death(L"test death",77,42,43);
    if(user(42,L"/unhandled")||*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 6;
    if(!user(42,L"/cstest")||*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 7;
    typedef int (__cdecl *CheckFn)();
    auto replied=reinterpret_cast<CheckFn>(GetProcAddress(hook,"BridgeSmokeReplied"));
    if(!replied||!replied())return 8;
    if(!user(42,L"/csapitest"))return 9;
    auto api=reinterpret_cast<CheckFn>(GetProcAddress(hook,"BridgeSmokeApiPassed"));
    if(!api||!api())return 10;
    // Live regression: multiple different commands after launch must still be intercepted,
    // including a second /cstest and commands with trailing whitespace.
    const wchar_t* commands[]={L"/csinfo",L"/cscargo",L"/csplayers",L"/csstats",
        L"/cspos",L"/csgroup",L"/csrep",L"/csrep\tli_n_grp",L"/cstest  "};
    for(const auto* cmd:commands) {
        update();
        if(!user(42,cmd)||*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL) {
            wprintf(L"Command regression failed: %ls\n",cmd);return 11;
        }
    }
    if(user(42,L"/unhandled")||*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 12;
    puts("PASS: CLR, source compiler, commands, 40 API operations, events, timers, server-thread queue, repeated live command routing");
    return 0;
}
