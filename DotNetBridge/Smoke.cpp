#include "Abi.h"
#include <cstdio>
int main(int argc,char** argv) {
    HMODULE hook=LoadLibraryW(L"FLHook.dll");
    HMODULE bridge=LoadLibraryW(L"flhook_plugins\\FLBridge.dll");
    if(!hook||!bridge) {printf("Load failed %lu\n",GetLastError());return 1;}
    typedef PLUGIN_INFO* (__cdecl *InfoFn)();
    auto infoFn=reinterpret_cast<InfoFn>(GetProcAddress(bridge,"?Get_PluginInfo@@YAPAUPLUGIN_INFO@@XZ"));
    if(!infoFn) return 2;
    PLUGIN_INFO* p=infoFn();
    if(argc>1) {if(p) return 3;puts("Unsupported FLHook rejected");return 0;}
    if(!p||p->lstHooks.size()!=2||p->bMayUnload||p->bMayPause) return 4;
    typedef int (__stdcall *UpdateFn)();
    typedef bool (__cdecl *UserFn)(unsigned int,const std::wstring&);
    UpdateFn update=nullptr; UserFn user=nullptr;
    for(auto& h:p->lstHooks) {
        if(h.eCallbackID==PLUGIN_HkIServerImpl_Update) update=reinterpret_cast<UpdateFn>(h.pFunc);
        if(h.eCallbackID==PLUGIN_UserCmd_Process) user=reinterpret_cast<UserFn>(h.pFunc);
    }
    if(!update||!user) return 5;
    update();
    if(user(42,L"/unhandled")||*p->ePluginReturnCode!=DEFAULT_RETURNCODE) return 6;
    if(!user(42,L"/cstest")||*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL) return 7;
    typedef int (__cdecl *RepliedFn)();
    auto replied=reinterpret_cast<RepliedFn>(GetProcAddress(hook,"BridgeSmokeReplied"));
    if(!replied||!replied()) return 8;
    puts("PASS: native plugin ABI, CLR startup, managed assembly, command dispatch, reply and return code");
    return 0;
}
