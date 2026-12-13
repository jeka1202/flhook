#include "GameApi.h"
#include <cstdio>
#include <cstring>
#include <fstream>
#include <iterator>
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
    if(!p||p->lstHooks.size()!=32||p->bMayUnload||p->bMayPause)return 4;
    typedef int (__stdcall *UpdateFn)();
    typedef bool (__cdecl *UserFn)(unsigned,const std::wstring&);
    typedef void (__stdcall *LaunchFn)(unsigned,unsigned);
    typedef void (__stdcall *CashFn)(int,unsigned);
    typedef void (__cdecl *DeathFn)(const std::wstring&,unsigned,unsigned,unsigned);
    UpdateFn update=nullptr;UserFn user=nullptr;LaunchFn launch=nullptr;CashFn cash=nullptr;DeathFn death=nullptr;
    CashFn cashBefore=nullptr;
    typedef void (__stdcall *BuyFn)(const void*,unsigned);
    typedef void (__stdcall *AddFn)(unsigned,const void*,int,float,bool,unsigned);
    BuyFn buy=nullptr;AddFn add=nullptr;
    struct BuyInfo {unsigned base,reserved,good;int count;};
    typedef bool (__cdecl *DamageFn)(unsigned,unsigned);
    typedef void (__cdecl *TimeFn)(double);
    typedef bool (__cdecl *ControlFn)(void*,const std::wstring&);
    typedef void (__stdcall *LoginFn)(const void*,unsigned);
    LoginFn login=nullptr;
    DamageFn damage=nullptr;TimeFn time=nullptr;ControlFn control=nullptr;
    for(auto& h:p->lstHooks) {
        if(h.eCallbackID==PLUGIN_HkIServerImpl_Update)update=reinterpret_cast<UpdateFn>(h.pFunc);
        if(h.eCallbackID==PLUGIN_UserCmd_Process)user=reinterpret_cast<UserFn>(h.pFunc);
        if((int)h.eCallbackID==4)launch=reinterpret_cast<LaunchFn>(h.pFunc);
        if((int)h.eCallbackID==89)cash=reinterpret_cast<CashFn>(h.pFunc);
        if((int)h.eCallbackID==155)death=reinterpret_cast<DeathFn>(h.pFunc);
        if((int)h.eCallbackID==66)buy=reinterpret_cast<BuyFn>(h.pFunc);
        if((int)h.eCallbackID==86)add=reinterpret_cast<AddFn>(h.pFunc);
        if((int)h.eCallbackID==88)cashBefore=reinterpret_cast<CashFn>(h.pFunc);
        if((int)h.eCallbackID==154)damage=reinterpret_cast<DamageFn>(h.pFunc);
        if((int)h.eCallbackID==177)time=reinterpret_cast<TimeFn>(h.pFunc);
        if((int)h.eCallbackID==43)login=reinterpret_cast<LoginFn>(h.pFunc);
        if((int)h.eCallbackID==189)control=reinterpret_cast<ControlFn>(h.pFunc);
    }
    if(!update||!user||!launch||!cash||!death||!cashBefore||!damage||!time||!control||!login||!buy||!add)return 5;
    // The status table must appear automatically, without a console command.
    DeleteFileA("console-output.txt");
    update();Sleep(160);update();
    auto readText=[](const char* file)->std::string {
        std::ifstream input(file,std::ios::binary);
        return std::string(std::istreambuf_iterator<char>(input),std::istreambuf_iterator<char>());
    };
    std::string report=readText("console-output.txt");
    if(report.find("FLHook.NET v0.4.0 | Generation 1")==std::string::npos||
       report.find("Chat cmds  Timers  Status")==std::string::npos||
       report.find("GetRep")==std::string::npos||
       report.find("HelpExpanded")==std::string::npos||
       report.find("MiscellaneousCommands")==std::string::npos||
       report.find("TempBan")==std::string::npos||
       report.find("WelcomePlugin")==std::string::npos||
       report.find("  Total: ")==std::string::npos)return 38;
    if(control(reinterpret_cast<void*>(2),L"cscommands"))return 39;
    if(!control(reinterpret_cast<void*>(1),L"csplugins"))return 40;
    Sleep(150);update();
    std::string after=readText("console-output.txt");
    if(after.size()<=report.size()||after.find("Chat cmds  Timers  Status",report.size())==std::string::npos)return 41;
    if(!control(reinterpret_cast<void*>(1),L"cscommands"))return 42;
    Sleep(150);update();
    report=readText("console-output.txt");
    if(report.find("Registered C# chat commands:",after.size())==std::string::npos||
       report.find("    /rep",after.size())==std::string::npos||
       report.find("    /refresh",after.size())==std::string::npos)return 43;
    std::string status=readText("FLHook.NET\\PLUGINS_STATUS.txt");
    if(status.find("Chat cmds  Timers  Status")==std::string::npos||
       status.find("Registered C# chat commands:")==std::string::npos)return 44;
    puts("PASS: automatic startup plugin table, csplugins and grouped cscommands output");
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
    // Actual source-plugin purchase policy, including follow-up item and cash requests.
    BuyInfo denied={12,0,555,2},allowed={12,0,556,2},unrelated={12,0,777,2};
    buy(&denied,42);if(*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 45;
    add(555,nullptr,2,1,false,42);if(*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 46;
    cashBefore(-50,42);if(*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 47;
    cashBefore(-50,42);if(*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 48;
    buy(&allowed,42);if(*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 49;
    buy(&unrelated,42);if(*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 50;
    buy(&denied,42);buy(&allowed,42);add(556,nullptr,2,1,false,42);
    if(*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 51;
    cashBefore(-50,42);if(*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 52;
    puts("PASS: restricted purchase denied; corresponding item/cash requests suppressed; allowed and unrelated purchases pass");
    auto beams=reinterpret_cast<unsigned(__cdecl*)()>(GetProcAddress(hook,"BridgeFixtureBeams"));
    auto commodity=reinterpret_cast<void(__cdecl*)(bool)>(GetProcAddress(engine,"BridgeFixtureCommodity"));
    auto location=reinterpret_cast<void(__cdecl*)(unsigned,unsigned)>(GetProcAddress(engine,"BridgeFixtureLocation"));
    if(!beams||!commodity||!location)return 53;
    commodity(true);if(!user(42,L"/conn"))return 54;
    unsigned beamsBefore=beams();launch(900,42);if(beams()!=beamsBefore)return 55;
    commodity(false);location(12,77);
    if(!user(42,L"/conn"))return 56;launch(900,42);
    if(beams()!=beamsBefore+1)return 57;
    if(!user(42,L"/return"))return 58;launch(900,42);
    if(beams()!=beamsBefore+2)return 59;
    if(!user(42,L"/return"))return 60;launch(900,42);
    if(beams()!=beamsBefore+2)return 61;
    puts("PASS: Connecticut round trip, commodity prohibition and one-shot return");
    if(!user(42,L"/rep")||!user(42,L"/rep*")||!user(42,L"/helpmenu fixture")||
       !user(42,L"/rules")||!user(42,L"/start")||!user(42,L"/freelancer")||!user(42,L"/refresh"))return 27;
    auto stock=reinterpret_cast<CheckFn>(GetProcAddress(hook,"BridgeSmokeStockPassed"));
    if(!stock||!stock())return 28;
    Sleep(1200);update();Sleep(1100);update();
    // Verify an actual on-disk timestamp changed while unrelated content survived.
    FILE* save=nullptr;char buffer[1024]={};
    if(fopen_s(&save,"accounts\\fixture\\pilot.fl","rb")||!save)return 29;
    fread(buffer,1,sizeof(buffer)-1,save);fclose(save);
    if(strstr(buffer,"tstamp = 0,0")||!strstr(buffer,"name = CI Pilot")||!strstr(buffer,"money = 12345"))return 30;
    wchar_t account[36]=L"fixture-account";
    if(control(reinterpret_cast<void*>(2),L"tempban"))return 31;
    if(user(42,L"/tempban CI Pilot 5"))return 32;
    if(!control(reinterpret_cast<void*>(1),L"tempban"))return 33;
    auto kicks=reinterpret_cast<unsigned (__cdecl*)()>(GetProcAddress(hook,"BridgeSmokeStockKicks"));
    if(!kicks)return 34;
    unsigned before=kicks();login(account,42);
    if(kicks()!=before+1||*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 35;
    if(!control(reinterpret_cast<void*>(1),L"tempbans")||!control(reinterpret_cast<void*>(1),L"tempunban"))return 36;
    before=kicks();login(account,42);
    if(kicks()!=before||*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 37;
    puts("PASS: four stock C# plugins, account login enforcement, local-only admin and offline save refresh");
    puts("PASS: CLR, source compiler, commands, 100 API operations, event and cancellation tests, timers, server-thread queue");
    return 0;
}
