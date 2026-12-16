#include "GameApi.h"
#include <cstdio>
#include <cstring>
#include <fstream>
#include <iterator>
int main(int argc,char** argv) {
    HMODULE hook=LoadLibraryW(L"FLHook.dll");
    HMODULE engine=LoadLibraryW(L"server.dll");
    HMODULE common=LoadLibraryW(L"common.dll");
    HMODULE bridge=LoadLibraryW(L"flhook_plugins\\FLBridge.dll");
    if(!hook||!engine||!common||!bridge){printf("Load failed %lu\n",GetLastError());return 1;}
    typedef PLUGIN_INFO* (__cdecl *InfoFn)();
    auto infoFn=reinterpret_cast<InfoFn>(GetProcAddress(bridge,"?Get_PluginInfo@@YAPAUPLUGIN_INFO@@XZ"));
    if(!infoFn)return 2;
    PLUGIN_INFO* p=infoFn();
    if(argc>1&&strcmp(argv[1],"reject")==0){if(p)return 3;puts("Unsupported FLHook rejected");return 0;}
    if(!p||p->lstHooks.size()!=46||p->bMayUnload||p->bMayPause)return 4;
    typedef int (__stdcall *UpdateFn)();
    typedef bool (__cdecl *UserFn)(unsigned,const std::wstring&);
    typedef void (__stdcall *LaunchFn)(unsigned,unsigned);
    typedef void (__stdcall *CashFn)(int,unsigned);
    typedef void (__cdecl *DeathFn)(const std::wstring&,unsigned,unsigned,unsigned);
    UpdateFn update=nullptr;UserFn user=nullptr;LaunchFn launch=nullptr;CashFn cash=nullptr;DeathFn death=nullptr;
    CashFn cashBefore=nullptr,cashSetBefore=nullptr,cashSetAfter=nullptr;
    typedef void (__stdcall *MineFn)(unsigned,const void*,unsigned,unsigned,unsigned,unsigned);
    typedef void (__stdcall *CollisionFn)(const void*,unsigned);
    MineFn mine=nullptr;CollisionFn collision=nullptr,movementUpdate=nullptr;LaunchFn baseEnter=nullptr;
    typedef void (__stdcall *BuyFn)(const void*,unsigned);
    typedef void (__stdcall *AddFn)(unsigned,const void*,int,float,bool,unsigned);
    BuyFn buy=nullptr,buyAfter=nullptr,sellAfter=nullptr;AddFn add=nullptr,addAfter=nullptr;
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
        if((int)h.eCallbackID==9)movementUpdate=reinterpret_cast<CollisionFn>(h.pFunc);
        if((int)h.eCallbackID==7)collision=reinterpret_cast<CollisionFn>(h.pFunc);
        if((int)h.eCallbackID==46)mine=reinterpret_cast<MineFn>(h.pFunc);
        if((int)h.eCallbackID==18)baseEnter=reinterpret_cast<LaunchFn>(h.pFunc);
        if((int)h.eCallbackID==4)launch=reinterpret_cast<LaunchFn>(h.pFunc);
        if((int)h.eCallbackID==89)cash=reinterpret_cast<CashFn>(h.pFunc);
        if((int)h.eCallbackID==155)death=reinterpret_cast<DeathFn>(h.pFunc);
        if((int)h.eCallbackID==67)buyAfter=reinterpret_cast<BuyFn>(h.pFunc);
        if((int)h.eCallbackID==36)sellAfter=reinterpret_cast<BuyFn>(h.pFunc);
        if((int)h.eCallbackID==66)buy=reinterpret_cast<BuyFn>(h.pFunc);
        if((int)h.eCallbackID==86)add=reinterpret_cast<AddFn>(h.pFunc);
        if((int)h.eCallbackID==87)addAfter=reinterpret_cast<AddFn>(h.pFunc);
        if((int)h.eCallbackID==88)cashBefore=reinterpret_cast<CashFn>(h.pFunc);
        if((int)h.eCallbackID==100)cashSetBefore=reinterpret_cast<CashFn>(h.pFunc);
        if((int)h.eCallbackID==101)cashSetAfter=reinterpret_cast<CashFn>(h.pFunc);
        if((int)h.eCallbackID==154)damage=reinterpret_cast<DamageFn>(h.pFunc);
        if((int)h.eCallbackID==177)time=reinterpret_cast<TimeFn>(h.pFunc);
        if((int)h.eCallbackID==43)login=reinterpret_cast<LoginFn>(h.pFunc);
        if((int)h.eCallbackID==189)control=reinterpret_cast<ControlFn>(h.pFunc);
    }
    if(!update||!user||!launch||!cash||!death||!cashBefore||!damage||!time||!control||!login||!buy||!add||!mine||!collision||!baseEnter||!movementUpdate)return 5;
    // The status table must appear automatically, without a console command.
    DeleteFileA("console-output.txt");
    update();Sleep(160);update();
    auto readText=[](const char* file)->std::string {
        std::ifstream input(file,std::ios::binary);
        return std::string(std::istreambuf_iterator<char>(input),std::istreambuf_iterator<char>());
    };
    std::string report=readText("console-output.txt");
    if(report.find("FLHook.NET v0.5.0 | Generation 1")==std::string::npos||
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
    auto hookExtPassed=reinterpret_cast<CheckFn>(GetProcAddress(hook,"BridgeHookExtPassed"));
    auto hookExtReset=reinterpret_cast<ResetFn>(GetProcAddress(hook,"BridgeHookExtReset"));
    if(!hookExtPassed||!hookExtReset)return 73;
    hookExtReset();
    if(!user(42,argc==1?L"/cshookextprobe write":L"/cshookextprobe read")||!hookExtPassed())return 74;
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
        hookExtReset();
        if(!user(42,L"/cshookextprobe read")||!hookExtPassed())return 75;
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
    // AutoBuy: one real plugin docking event, exact debit, no repeat purchase.
    auto ammoCount=reinterpret_cast<int(__cdecl*)()>(GetProcAddress(hook,"BridgeFixtureAmmoCount"));
    auto cashCount=reinterpret_cast<int(__cdecl*)()>(GetProcAddress(hook,"BridgeFixtureCash"));
    auto oreCount=reinterpret_cast<unsigned(__cdecl*)()>(GetProcAddress(engine,"BridgeFixtureOreCount"));
    if(!ammoCount||!cashCount||!oreCount)return 62;
    // WalletProbe integration. Change only the mock engine and restore
    // balance before the unchanged Warehouse and AutoBuy regression tests.
    auto fixtureSetCash=reinterpret_cast<void(__cdecl*)(int)>(GetProcAddress(hook,"BridgeFixtureSetCash"));
    if(!fixtureSetCash||!cashSetBefore||!cashSetAfter)return 171;
    int probeCash=cashCount();
    if(!user(42,L"/walletprobe mark CI_WALLET_TEST")||cashCount()!=probeCash)return 172;
    cashBefore(37,42);if(*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 173;
    fixtureSetCash(probeCash+37);cash(37,42);
    cashSetBefore(probeCash,42);if(*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 174;
    fixtureSetCash(probeCash);cashSetAfter(probeCash,42);
    // No corresponding hook: must be observed by periodic polling.
    fixtureSetCash(probeCash+13);
    Sleep(350);update();
    fixtureSetCash(probeCash);
    Sleep(350);update();Sleep(1100);update();
    if(cashCount()!=probeCash)return 175;
    puts("PASS: wallet probe passively observes cash change, set and direct native writes");
    if(!user(42,L"/autobuy all off")||!user(42,L"/autobuy missiles on"))return 63;
    int initialCash=cashCount();
    baseEnter(12,42);Sleep(150);update();
    if(ammoCount()!=10||cashCount()!=initialCash-250){printf("AutoBuy fixture: ammo=%d cash=%d expected=%d\n",ammoCount(),cashCount(),initialCash-250);return 64;}
    baseEnter(12,42);Sleep(150);update();
    if(ammoCount()!=10||cashCount()!=initialCash-250)return 65;
    if(!user(42,L"/autobuy all off"))return 66;
    puts("PASS: AutoBuy mounted launcher ammo limit, server market price, exact debit and no duplicate purchase");
    // MineControl ignores the client-provided loot count and position. No reward
    // for a non-rock target, an unpaired event, or a projectile not mounted.
    location(0,77);
    if(!user(42,L"/miningstatus"))return 67;
    unsigned fakePosition[3]={0,0,0},hit[3]={1002,0,0};
    unsigned oldOre=oreCount();
    collision(hit,42);if(oreCount()!=oldOre||*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 68;
    mine(999,fakePosition,888,777,0xffffffffu,42);
    if(*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 69;
    hit[2]=901;collision(hit,42);
    if(oreCount()!=oldOre||*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 70;
    hit[2]=0;hit[0]=12345;collision(hit,42);if(oreCount()!=oldOre)return 71;
    hit[0]=1002;
    for(int i=0;i<4&&oreCount()==oldOre;i++){mine(999,fakePosition,888,777,0xffffffffu,42);collision(hit,42);}
    if(oreCount()<=oldOre||oreCount()>oldOre+50)return 72;
    location(12,77);
    puts("PASS: MineControl authoritative zone and paired event checks, invalid hit rejected, bounded ore award");
    puts("PASS: HookExt plain/FLS1 import, typed values, offline access, persistent sidecars, transfer queue; original saves unchanged");
    // Real JSONBuddy plugin uses the mocked exported DirectPlay counters and
    // typed movement queue, not fabricated JSON values.
    auto netCounters=reinterpret_cast<void(__cdecl*)(unsigned,unsigned)>(GetProcAddress(hook,"BridgeFixtureNetworkCounters"));
    auto pingPassed=reinterpret_cast<CheckFn>(GetProcAddress(hook,"BridgePingPassed"));
    if(!netCounters||!pingPassed)return 76;
    location(0,77);
    update();Sleep(1100);update();Sleep(1100);update();
    if(!user(42,L"/ping")||!pingPassed())return 77;
    netCounters(200,20);
    Sleep(4100);update();
    struct MoveWire{unsigned ship;float q[4],pos[3];double timestamp;float unused,throttle;unsigned char mode;};
    static_assert(offsetof(MoveWire,timestamp)==32&&offsetof(MoveWire,mode)==48,"fixture movement ABI");
    MoveWire move={};move.ship=900;
    for(int i=1;i<=3;i++){move.timestamp=(double)i;movementUpdate(&move,42);}
    Sleep(1100);update();
    std::string json=readText("FLHook.NET\\Data\\JSONBuddy\\JSONBuddy\\player_status.json");
    if(json.find("\"CI Pilot\"")==std::string::npos||json.find("\"ping\":42")==std::string::npos||
       json.find("\"loss\":10")==std::string::npos||json.find("\"lag\":100")==std::string::npos||
       json.find("\"ship\":\"fixture_ship\"")==std::string::npos||
       json.find("\"ip\":\"\"")==std::string::npos||json.find("192.0.2.42")!=std::string::npos){
        printf("JSON fixture: %s\n",json.c_str());return 78;
    }
    if(control(reinterpret_cast<void*>(2),L"getstats"))return 79;
    if(!control(reinterpret_cast<void*>(1),L"getstats"))return 80;
    if(readText("console-output.txt").find("charname=CI Pilot clientid=42 loss=10 lag=100")==std::string::npos)return 81;
    if(!user(42,L"/pingtarget"))return 82;
    location(12,77);
    puts("PASS: JSONBuddy ping, loss and movement lag, JSON export without IP, local-only getstats");
    // Exercise actual new candidates with their original configuration syntax.
    if(!buyAfter||!sellAfter)return 83;
    BuyInfo watched={12,0,558,1},noBuy={12,0,559,1};
    buy(&watched,42);if(*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 84;
    unsigned sell[3]={0,558,1};sellAfter(sell,42);
    buy(&watched,42);if(*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 85;
    buyAfter(&watched,42);
    buy(&watched,42);if(*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 86;
    buy(&noBuy,42);if(*p->ePluginReturnCode!=SKIPPLUGINS_NOFUNCTIONCALL)return 87;
    auto drones=reinterpret_cast<CheckFn>(GetProcAddress(hook,"BridgeDronePassed"));
    auto preset=reinterpret_cast<CheckFn>(GetProcAddress(hook,"BridgePresetPassed"));
    if(!drones||!preset||!user(42,L"/dronetypes")||!drones())return 88;
    if(!user(42,L"/setmsg 1 fixture message")||!user(42,L"/showmsgs")||!preset())return 89;
    if(control(reinterpret_cast<void*>(2),L"fleetlist"))return 90;
    if(!control(reinterpret_cast<void*>(1),L"fleetlist")||!control(reinterpret_cast<void*>(1),L"csrecipe")||
       !control(reinterpret_cast<void*>(1),L"csevents"))return 91;
    std::string stockReport=readText("console-output.txt");
    if(stockReport.find("|fixture_fleet")==std::string::npos||stockReport.find("fixture_recipe")==std::string::npos||
       stockReport.find("fixture_event")==std::string::npos)return 92;
    auto activated=reinterpret_cast<CheckFn>(GetProcAddress(engine,"BridgeFixtureActivated"));
    if(!activated)return 93;
    location(0,77);
    if(!user(42,L"/cloak"))return 94;
    Sleep(350);update();if(!activated())return 95;
    if(!user(42,L"/cloak")||activated())return 96;
    location(12,77);
    puts("PASS: candidate watched-market buyback, NoBuy, drone catalog, player presets, fleet/recipe/event queries, cloak activation");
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
    auto whMode=reinterpret_cast<void(__cdecl*)(int)>(GetProcAddress(hook,"BridgeWarehouseMode"));
    auto whCount=reinterpret_cast<CheckFn>(GetProcAddress(hook,"BridgeWarehouseCount"));
    auto whFail=reinterpret_cast<void(__cdecl*)()>(GetProcAddress(hook,"BridgeWarehouseFail"));
    auto whHold=reinterpret_cast<void(__cdecl*)(float)>(GetProcAddress(engine,"BridgeFixtureHold"));
    if(!whMode||!whCount||!whFail||!whHold)return 100;
    whMode(1);location(12,77);
    if(argc==1){
        auto frames=reinterpret_cast<const wchar_t*(__cdecl*)()>(GetProcAddress(hook,"BridgeWarehouseFrames"));
        auto clearFrames=reinterpret_cast<void(__cdecl*)()>(GetProcAddress(hook,"BridgeWarehouseClearFrames"));
        if(!frames||!clearFrames)return 114;
        const std::wstring request=L"0123456789abcdef0123456789abcdef";
        auto snapshot=[&](const wchar_t* mode)->std::wstring{
            Sleep(110);clearFrames();std::wstring cmd=L"/whui "+request+L" snapshot "+mode+L" 1";
            if(!user(42,cmd.c_str()))return L"";
            return frames();
        };
        auto ticket=[](const std::wstring& data)->std::wstring{
            auto start=data.find(L"|BEGIN|");if(start==std::wstring::npos)return L"";
            start+=7;
            for(int i=0;i<4;i++){start=data.find(L'|',start);if(start==std::wstring::npos)return L"";++start;}
            return data.substr(start,data.find(L'|',start)-start);
        };
        auto move=[&](const std::wstring& token,int count,const wchar_t* expected)->bool{
            Sleep(110);clearFrames();
            std::wstring cmd=L"/whui "+request+L" move "+token+L" 1005 "+std::to_wstring(count);
            return user(42,cmd.c_str())&&std::wstring(frames()).find(expected)!=std::wstring::npos;
        };
        std::wstring cargo=snapshot(L"cargo"),token=ticket(cargo);
        if(token.size()!=32||cargo.find(L"|ROW|0|12|77|1005|20|")==std::wstring::npos||
           cargo.find(L"|END|1</TEXT>")==std::wstring::npos)return 115;
        if(!move(token,12,L"|OK|")||whCount()!=8)return 116;
        if(!move(token,12,L"|ERROR|")||whCount()!=8)return 117;
        std::wstring local=snapshot(L"local");token=ticket(local);
        if(token.size()!=32||local.find(L"|ROW|0|12|77|1005|12|")==std::wstring::npos)return 118;
        location(13,78);
        if(!move(token,1,L"|ERROR|")||whCount()!=8)return 119;
        location(12,77);
        std::wstring assets=snapshot(L"assets");
        if(ticket(assets)!=L"-"||assets.find(L"|ROW|0|12|77|1005|12|")==std::wstring::npos)return 120;
        puts("PASS: Warehouse UI private snapshot frames, one-use transfer ticket, replay refusal, stale base refusal, read-only assets");
        whHold(0);
        if(!user(42,L"/wh get fixture_ore 5")||whCount()!=8)return 102;
        whHold(50);whMode(2);
        if(!user(42,L"/wh get fixture_ore 5")||whCount()!=13)return 103;
        location(13,78);
        if(!user(42,L"/wh get fixture_ore 1")||whCount()!=13)return 104;
        if(!user(42,L"/wh put fixture_ore 3")||whCount()!=10)return 105;
        auto purchased=reinterpret_cast<void(__cdecl*)(int,int)>(GetProcAddress(hook,"BridgeWarehousePurchase"));
        if(!purchased||!addAfter)return 121;
        BuyInfo paid={13,0,1005,4};
        int cashPrior=cashCount();
        // GFGoodBuy alone must never create inventory.
        buy(&paid,42);
        if(*p->ePluginReturnCode!=DEFAULT_RETURNCODE)return 122;
        buyAfter(&paid,42);
        Sleep(150);update();
        if(whCount()!=10||cashCount()!=cashPrior)return 123;
        // Same commodity already aboard. Only the four newly paid units are stored.
        buy(&paid,42);buyAfter(&paid,42);
        purchased(4,100);
        cash(-100,42);addAfter(1005,nullptr,4,1.0f,false,42);
        Sleep(150);update();
        if(whCount()!=10||cashCount()!=cashPrior-100)return 124;
        // Replayed completion callbacks cannot repeat the warehouse deposit.
        buyAfter(&paid,42);addAfter(1005,nullptr,4,1.0f,false,42);cash(-100,42);
        Sleep(150);update();
        if(whCount()!=10||cashCount()!=cashPrior-100)return 125;
        // A mismatched debit must leave the acquired goods alone.
        BuyInfo invalid={13,0,1005,2};
        buy(&invalid,42);buyAfter(&invalid,42);
        purchased(2,1);
        addAfter(1005,nullptr,2,1.0f,false,42);cash(-1,42);
        Sleep(150);update();
        if(whCount()!=12||cashCount()!=cashPrior-101)return 126;
        purchased(-2,-1); // fixture reset only
        puts("PASS: paid NPC commodity auto-store; prior cargo preserved; incomplete, replayed and wrong-price callbacks do not credit stock");
        location(0,77);
        if(!user(42,L"/wh assets")||!user(42,L"/wh put fixture_ore 1")||whCount()!=10)return 106;
        location(12,77);
        if(!user(42,L"/wh get fixture_ore 8")||whCount()!=10)return 107;
        if(!user(42,L"/wh put fixture_ore 0")||whCount()!=10)return 108;
        // Buy from the real server-side WH2 protocol with no free hold.
        whHold(0);
        int beforeDirect=cashCount();
        for(int category=0;category<5;category++){
            auto page2=[&](const wchar_t* mode){
                Sleep(110);clearFrames();
                std::wstring cmd=L"/whui2 "+request+L" page "+mode+L" "+std::to_wstring(category)+L" 1";
                if(!user(42,cmd.c_str()))return std::wstring();
                return std::wstring(frames());
            };
            auto ticket2=[](const std::wstring& data){
                auto i=data.find(L"|BEGIN|");if(i==std::wstring::npos)return std::wstring();
                i+=7;
                for(int j=0;j<4;j++){i=data.find(L'|',i);if(i==std::wstring::npos)return std::wstring();++i;}
                return data.substr(i,data.find(L'|',i)-i);
            };
            int amount=category==0?500:2;
            unsigned arch=1005+category;
            auto catalog=page2(L"shop");
            if(catalog.find(L"|ROW|0|"+std::to_wstring(arch)+L"|")==std::wstring::npos)return 148;
            // The native dealer sends the selected item's ID, not a page number.
            Sleep(110);clearFrames();
            std::wstring select=L"/whui2 "+request+L" select shop "+std::to_wstring(arch);
            if(!user(42,select.c_str()))return 149;
            std::wstring shop=frames();
            auto token2=ticket2(shop);
            if(token2.size()!=32||shop.find(L"|ROW|0|"+std::to_wstring(arch)+L"|")==std::wstring::npos)return 127+category;
            std::wstring act=L"/whui2 "+request+L" act "+token2+L" "+std::to_wstring(arch)+L" "+std::to_wstring(amount);
            int oldCash=cashCount();
            Sleep(110);clearFrames();
            if(!user(42,act.c_str())||std::wstring(frames()).find(L"|OK|")==std::wstring::npos||cashCount()!=oldCash-25*amount||whCount()!=10)return 132+category;
            Sleep(110);clearFrames();
            if(!user(42,act.c_str())||std::wstring(frames()).find(L"|ERROR|")==std::wstring::npos||cashCount()!=oldCash-25*amount)return 137+category;
            auto stock2=page2(L"local");
            if(stock2.find(L"|ROW|0|"+std::to_wstring(arch)+L"|"+std::to_wstring(category==0?507:2)+L"|0|")==std::wstring::npos)return 142+category;
        }
        if(cashCount()!=beforeDirect-12700||whCount()!=10)return 147;
        Sleep(110);clearFrames();
        if(!user(42,(L"/whui2 "+request+L" select shop 999").c_str())||std::wstring(frames()).find(L"|ERROR|")==std::wstring::npos)return 150;
        Sleep(110);clearFrames();
        if(!user(42,(L"/whui2 "+request+L" select local 1005").c_str())||std::wstring(frames()).find(L"|ROW|0|1005|507|0|")==std::wstring::npos)return 151;
        Sleep(110);clearFrames();
        if(!user(42,(L"/whui2 "+request+L" select cargo 1005").c_str())||std::wstring(frames()).find(L"|ROW|0|1005|10|0|")==std::wstring::npos)return 152;
        puts("PASS: exact selection from native merchant, warehouse and ship lists; unknown goods rejected");
        // Sell one unit from each category using the LEFT ticket of a paired
        // trade page. The unused RIGHT ticket must also become invalid.
        for(int cat=0;cat<5;cat++){
            unsigned arch=1005+cat;
            Sleep(110);clearFrames();
            std::wstring pair=L"/whui2 "+request+L" pair trade "+std::to_wstring(cat)+L" 1 1";
            if(!user(42,pair.c_str()))return 153;
            std::wstring reply=frames();
            auto first=reply.find(L"|BEGIN|sell|");
            auto second=reply.find(L"|BEGIN|shop|");
            if(reply.find(L"|PAIR|trade|")==std::wstring::npos||first==std::wstring::npos||second==std::wstring::npos||second<=first||
                reply.find(L"|PAIR_END")==std::wstring::npos)return 154;
            auto getTicket=[](const std::wstring& data,size_t pos){
                pos+=7;for(int j=0;j<4;j++){pos=data.find(L'|',pos);if(pos==std::wstring::npos)return std::wstring();++pos;}
                return data.substr(pos,data.find(L'|',pos)-pos);
            };
            auto sell=getTicket(reply,first),buyToken=getTicket(reply,second);
            if(sell.size()!=32||buyToken.size()!=32||sell==buyToken)return 155;
            // Commodity trader's native warehouse row uses the exact
            // select sell endpoint; other categories exercise paired tickets.
            if(cat==0){
                Sleep(110);clearFrames();
                if(!user(42,(L"/whui2 "+request+L" select sell "+std::to_wstring(arch)).c_str()))return 168;
                std::wstring quote=frames();
                auto pos=quote.find(L"|BEGIN|sell|");
                if(pos==std::wstring::npos||quote.find(L"|ROW|0|1005|507|25|")==std::wstring::npos)return 169;
                sell=getTicket(quote,pos);
                if(sell.size()!=32)return 170;
            }
            auto act=L"/whui2 "+request+L" act "+sell+L" "+std::to_wstring(arch)+L" 1";
            int old=cashCount(),delta=cat==0?25:12;
            Sleep(110);clearFrames();
            if(!user(42,act.c_str())||std::wstring(frames()).find(L"|OK|")==std::wstring::npos||cashCount()!=old+delta||whCount()!=10)return 156;
            Sleep(110);clearFrames();
            if(!user(42,act.c_str())||std::wstring(frames()).find(L"|ERROR|")==std::wstring::npos||cashCount()!=old+delta)return 157;
            auto stale=L"/whui2 "+request+L" act "+buyToken+L" "+std::to_wstring(arch)+L" 1";
            Sleep(110);clearFrames();
            if(!user(42,stale.c_str())||std::wstring(frames()).find(L"|ERROR|")==std::wstring::npos||cashCount()!=old+delta)return 158;
        }
        Sleep(110);clearFrames();
        if(!user(42,(L"/whui2 "+request+L" pair inventory 0 1 1").c_str()))return 159;
        {
            std::wstring reply=frames();
            if(reply.find(L"|PAIR|inventory|")==std::wstring::npos||reply.find(L"|BEGIN|cargo|")==std::wstring::npos||
               reply.find(L"|BEGIN|local|")==std::wstring::npos||reply.find(L"|ROW|0|1005|506|0|")==std::wstring::npos||
               reply.find(L"|PAIR_END")==std::wstring::npos)return 160;
        }
        puts("PASS: paired trade/inventory pages, five sale categories, stock-only sales, exact cash, replay and sibling-ticket rejection");
        // Authoritative loadquote: zero hold must reject, one free unit
        // must authorize exactly one, independent of credits and stock count.
        int transferCash=cashCount();
        auto whRequest=[&](const std::wstring& command){
            Sleep(110);clearFrames();
            if(!user(42,(L"/whui2 "+request+L" "+command).c_str()))return std::wstring();
            return std::wstring(frames());
        };
        auto getLoadTicket=[](const std::wstring& data){
            auto i=data.find(L"|BEGIN|");if(i==std::wstring::npos)return std::wstring();
            i+=7;for(int j=0;j<4;j++){i=data.find(L'|',i);if(i==std::wstring::npos)return std::wstring();++i;}
            return data.substr(i,data.find(L'|',i)-i);
        };
        if(whRequest(L"loadquote 1005").find(L"|ERROR|")==std::wstring::npos)return 161;
        whHold(1);
        std::wstring load=whRequest(L"loadquote 1005");
        auto loadToken=getLoadTicket(load);
        if(loadToken.size()!=32||load.find(L"|BEGIN|local|0|1|12|"+loadToken+L"|1|0|0|1|")==std::wstring::npos||
           load.find(L"|ROW|0|1005|506|0|")==std::wstring::npos)return 162;
        if(whRequest(L"act "+loadToken+L" 1005 2").find(L"|ERROR|")==std::wstring::npos||whCount()!=10||cashCount()!=transferCash)return 163;
        loadToken=getLoadTicket(whRequest(L"loadquote 1005"));
        if(loadToken.size()!=32)return 164;
        auto take=L"act "+loadToken+L" 1005 1";
        if(whRequest(take).find(L"|OK|")==std::wstring::npos||whCount()!=11||cashCount()!=transferCash)return 165;
        if(whRequest(take).find(L"|ERROR|")==std::wstring::npos||whCount()!=11)return 166;
        // Deposit does not depend on hold, even when there is zero free space.
        whHold(0);
        auto depositToken=getLoadTicket(whRequest(L"select cargo 1005"));
        if(depositToken.size()!=32||whRequest(L"act "+depositToken+L" 1005 1").find(L"|OK|")==std::wstring::npos||
           whCount()!=10||cashCount()!=transferCash)return 167;
        puts("PASS: loadquote real hold limit, one-unit withdrawal, oversize rejection, replay rejection, zero-hold deposit, unchanged cash");
        whHold(50);
        puts("PASS: WH2 five categories, purchase 500 units with zero hold, no cargo grant, exact persisted debit, one-use tickets");
        whFail();
        if(!user(42,L"/wh put fixture_ore 1")||whCount()!=9)return 109;
        if(!user(42,L"/wh get fixture_ore 1")||whCount()!=9)return 110;
        puts("PASS: Warehouse deposits/withdrawals, local base isolation, cargo capacity, plain/FLS1 verification, durable failure lock");
    }else{
        if(!user(42,L"/wh get fixture_ore 1")||whCount()!=20)return 111;
        puts("PASS: Warehouse unresolved transfer persists across process restart");
    }
    if(!user(42,L"/wh pending")||control(reinterpret_cast<void*>(2),L"cswarehousepending")||
       !control(reinterpret_cast<void*>(1),L"cswarehousepending"))return 112;
    if(readText("console-output.txt").find("Prepared warehouse transfers: 1")==std::string::npos)return 113;
    // Wallet.NET independent bank: real plugin callbacks, mock native save.
    auto walletReply=reinterpret_cast<const wchar_t*(__cdecl*)()>(GetProcAddress(hook,"BridgeWalletReply"));
    auto walletClear=reinterpret_cast<void(__cdecl*)()>(GetProcAddress(hook,"BridgeWalletClearReply"));
    auto walletFail=reinterpret_cast<void(__cdecl*)(int)>(GetProcAddress(hook,"BridgeWalletFailSave"));
    if(!walletReply||!walletClear||!walletFail)return 176;
    whMode(1);location(12,77);
    auto askWallet=[&](const std::wstring& command)->std::wstring{
        walletClear();
        if(!user(42,command.c_str()))return L"";
        return walletReply();
    };
    auto getWalletQuote=[&](const std::wstring& command)->std::wstring{
        Sleep(550);
        auto text=askWallet(command);
        auto i=text.find(L"/wallet confirm ");
        if(i==std::wstring::npos)return L"";
        return text.substr(i+16,32);
    };
    auto confirmWallet=[&](const std::wstring& token)->std::wstring{
        if(token.size()!=32)return L"";
        return askWallet(L"/wallet confirm "+token);
    };
    if(argc==1){
        fixtureSetCash(1000);whMode(1);
        if(getWalletQuote(L"/wallet deposit 1001").size()||cashCount()!=1000)return 177;
        if(getWalletQuote(L"/wallet withdraw 1").size()||cashCount()!=1000)return 178;
        auto t=getWalletQuote(L"/wallet deposit 100");
        if(confirmWallet(t).find(L"OK Deposited")==std::wstring::npos||cashCount()!=900)return 179;
        if(confirmWallet(t).find(L"OK Deposited")!=std::wstring::npos||cashCount()!=900)return 180;
        t=getWalletQuote(L"/wallet withdraw 25");
        if(confirmWallet(t).find(L"OK Withdrew")==std::wstring::npos||cashCount()!=925)return 181;
        t=getWalletQuote(L"/wallet deposit 1");fixtureSetCash(926);
        if(confirmWallet(t).find(L"OK Deposited")!=std::wstring::npos||cashCount()!=926)return 182;
        location(0,77);
        if(getWalletQuote(L"/wallet deposit 1").size())return 183;
        location(12,77);whMode(2);
        for(int i=0;i<3;i++){
            fixtureSetCash(2147483647);
            t=getWalletQuote(L"/wallet deposit all");
            if(confirmWallet(t).find(L"OK Deposited")==std::wstring::npos||cashCount()!=0)return 184;
        }
        if(askWallet(L"/wallet").find(L"6,442,451,016")==std::wstring::npos)return 185;
        fixtureSetCash(2147483637);
        if(getWalletQuote(L"/wallet withdraw 11").size()||cashCount()!=2147483637)return 186;
        t=getWalletQuote(L"/wallet withdraw max");
        if(confirmWallet(t).find(L"OK Withdrew")==std::wstring::npos||cashCount()!=2147483647)return 187;
        if(getWalletQuote(L"/wallet withdraw 2147483648").size())return 188;
        fixtureSetCash(1000);
        t=getWalletQuote(L"/wallet deposit 20");
        walletFail(2);
        if(confirmWallet(t).find(L"uncertain")==std::wstring::npos||cashCount()!=980)return 189;
        if(getWalletQuote(L"/wallet deposit 1").size()||cashCount()!=980)return 190;
        puts("PASS: Wallet bank deposits, withdrawals, stale/duplicate quotes, dock restriction, >UInt32 balance, native headroom, FLS1 and unresolved save failure");
    }else{
        int beforeBank=cashCount();
        auto text=askWallet(L"/wallet");
        if(text.find(L"LOCKED; pending")==std::wstring::npos||text.find(L"6,442,451,006")==std::wstring::npos)return 191;
        if(getWalletQuote(L"/wallet withdraw 1").size()||cashCount()!=beforeBank)return 192;
        puts("PASS: Wallet bank durable pending lock across process restart; no automatic native mutation");
    }
    puts("PASS: CLR, source compiler, commands, 100 API operations, event and cancellation tests, timers, server-thread queue");
    return 0;
}
