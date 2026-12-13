#include "GameApi.h"
#include <cstdio>
#include <cstring>
int main(int argc,char** argv) {
    HMODULE hook=LoadLibraryW(L"FLHook.dll");
    HMODULE engine=LoadLibraryW(L"server.dll");
    HMODULE bridge=LoadLibraryW(L"flhook_plugins\\FLBridge.dll");
    if(!hook||!engine||!bridge){printf("Load failed %lu\n",GetLastError());return 1;}
    typedef PLUGIN_INFO* (__cdecl *InfoFn)();
    auto infoFn=reinterpret_cast<InfoFn>(GetProcAddress(bridge,"?Get_PluginInfo@@YAPAUPLUGIN_INFO@@XZ"));
    if(!infoFn)return 2;
    PLUGIN_INFO* p=infoFn();
    if(argc>1&&strcmp(argv[1],"reject")==0){if(p)return 3;puts("Unsupported FLHook rejected");return 0;}
    if(!p||p->lstHooks.size()!=29||p->bMayUnload||p->bMayPause)return 4;
    typedef int (__stdcall *UpdateFn)();
    typedef bool (__cdecl *UserFn)(unsigned,const std::wstring&);
    typedef void (__stdcall *LaunchFn)(unsigned,unsigned);
    typedef void (__stdcall *CashFn)(int,unsigned);
    typedef void (__cdecl *DeathFn)(const std::wstring&,unsigned,unsigned,unsigned);
    UpdateFn update=nullptr;UserFn user=nullptr;LaunchFn launch=nullptr;CashFn cash=nullptr;DeathFn death=nullptr;
    CashFn cashBefore=nullptr;
    typedef bool (__cdecl *DamageFn)(unsigned,unsigned);
    typedef void (__cdecl *TimeFn)(double);
    typedef bool (__cdecl *ControlFn)(void*,const std::wstring&);
    DamageFn damage=nullptr;TimeFn time=nullptr;ControlFn control=nullptr;
    for(auto& h:p->lstHooks) {
        if(h.eCallbackID==PLUGIN_HkIServerImpl_Update)update=reinterpret_cast<UpdateFn>(h.pFunc);
        if(h.eCallbackID==PLUGIN_UserCmd_Process)user=reinterpret_cast<UserFn>(h.pFunc);
        if((int)h.eCallbackID==4)launch=reinterpret_cast<LaunchFn>(h.pFunc);
        if((int)h.eCallbackID==89)cash=reinterpret_cast<CashFn>(h.pFunc);
        if((int)h.eCallbackID==155)death=reinterpret_cast<DeathFn>(h.pFunc);
        if((int)h.eCallbackID==88)cashBefore=reinterpret_cast<CashFn>(h.pFunc);
        if((int)h.eCallbackID==154)damage=reinterpret_cast<DamageFn>(h.pFunc);
        if((int)h.eCallbackID==177)time=reinterpret_cast<TimeFn>(h.pFunc);
        if((int)h.eCallbackID==189)control=reinterpret_cast<ControlFn>(h.pFunc);
    }
    if(!update||!user||!launch||!cash||!death||!cashBefore||!damage||!time||!control)return 5;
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
    // Opt-in pre-hooks: preserve callback IDs, stack conventions and return code semantics.
    cashBefore(-123,42);if(*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 13;
    cashBefore(7,42);if(*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 14;
    cashBefore(-123,42);
    if(damage(42,43)||*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 15;
    time(0.125);
    auto ext=reinterpret_cast<CheckFn>(GetProcAddress(hook,"BridgeSmokeExtendedPassed"));
    if(!user(42,L"/csexttest")||!ext||!ext())return 16;
    if(!user(42,L"/csv03"))return 26;
    auto one=reinterpret_cast<CheckFn>(GetProcAddress(hook,"BridgeSmokeReloadOne"));
    auto two=reinterpret_cast<CheckFn>(GetProcAddress(hook,"BridgeSmokeReloadTwo"));
    typedef void (__cdecl *ResetFn)();
    auto reset=reinterpret_cast<ResetFn>(GetProcAddress(hook,"BridgeSmokeResetReload"));
    if(!one||!two||!reset||!user(42,L"/csreloadprobe")||!one())return 17;
    if(argc==1) {
        const char* file="FLHook.NET\\Plugins\\ReloadSmoke.cs";
        const char* version2="using FLHook.NET; public sealed class ReloadSmoke : Plugin { [Command(\"csreloadprobe\")] public void Probe(Player p){p.Reply(\"reload v2\");} }";
        const char* version1="using FLHook.NET; public sealed class ReloadSmoke : Plugin { [Command(\"csreloadprobe\")] public void Probe(Player p){p.Reply(\"reload v1\");} }";
        FILE* fp=nullptr;
        if(fopen_s(&fp,file,"wb")||!fp)return 18;
        fputs(version2,fp);fclose(fp);
        // Only the mock local console pointer may request reload.
        if(control(reinterpret_cast<void*>(2),L"csreload"))return 19;
        if(!control(reinterpret_cast<void*>(1),L"csreload"))return 20;
        Sleep(150);update();reset();
        if(!user(42,L"/csreloadprobe")||!two())return 21;
        if(fopen_s(&fp,file,"wb")||!fp)return 22;
        fputs("invalid C# source",fp);fclose(fp);
        if(!control(reinterpret_cast<void*>(1),L"csreload"))return 23;
        Sleep(150);update();reset();
        if(!user(42,L"/csreloadprobe")||!two())return 24;
        if(fopen_s(&fp,file,"wb")||!fp)return 25;
        fputs(version1,fp);fclose(fp);
        puts("PASS: new AppDomain activated, invalid reload rejected, old generation retained");
    }
    puts("PASS: CLR, source compiler, commands, 100 API operations, event and cancellation tests, timers, server-thread queue");
    return 0;
}
