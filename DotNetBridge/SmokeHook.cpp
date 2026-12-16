#include "GameApi.h"
#include <cwchar>
#include <cstdarg>
#include <cstring>
#include <cstdio>
static bool extPassed=false, reloadOne=false,reloadTwo=false,apiPassed=false,replied=false, banned=false,reserved=false,npcDisabled=false;
static unsigned playerCount=1,serverLoad=17;
static bool stockRep=false,stockHelp=false,stockIFF=false,stockRefresh=false,stockOffline=false;
static unsigned stockKicks=0,fixtureBeams=0;
static bool connArmed=false,hookExtPassed=false,pingPassed=false,dronePassed=false,presetPassed=false;
static unsigned fixtureSent=100,fixtureFailed=10;
static int fakeAccount=1;
static std::string acctRoot="accounts\\\\";
static int cash=123456,cargoCount=8,ammoCount=0;
static int warehouseMode=0,warehouseCount=20;static bool warehouseFail=false;
extern "C" __declspec(dllexport) int __cdecl BridgeFixtureAmmoCount(){return ammoCount;}
extern "C" __declspec(dllexport) int __cdecl BridgeFixtureCash(){return cash;}
// Smoke engine only: simulate native money changes, without managed callbacks.
extern "C" __declspec(dllexport) void __cdecl BridgeFixtureSetCash(int value){cash=value;}
static float rep=0.25f;
static int bankSaveCountdown=0;
static std::wstring walletReply;
extern "C" __declspec(dllexport) void __cdecl BridgeWalletFailSave(int n){bankSaveCountdown=n;}
extern "C" __declspec(dllexport) const wchar_t* __cdecl BridgeWalletReply(){return walletReply.c_str();}
extern "C" __declspec(dllexport) void __cdecl BridgeWalletClearReply(){walletReply.clear();}
typedef const std::wstring& WS;
__declspec(dllexport) void PrintUserCmdText(unsigned client,std::wstring format,...) {
    va_list args;va_start(args,format);
    const wchar_t* value=va_arg(args,const wchar_t*);va_end(args);
    if(value){walletReply+=value;walletReply+=L"\n";}
    replied=replied||(client==42&&format==L"%ls"&&value&&wcscmp(value,L"C# plugin works! Client ID: 42")==0);
    extPassed=extPassed||(value&&wcscmp(value,L"Extended tests passed")==0);
    reloadOne=reloadOne||(value&&wcscmp(value,L"reload v1")==0);
    reloadTwo=reloadTwo||(value&&wcscmp(value,L"reload v2")==0);
    stockRep=stockRep||(value&&wcsstr(value,L"Faction: ci_faction"));
    stockHelp=stockHelp||(value&&wcsstr(value,L"Fixture help body"));
    stockIFF=stockIFF||(value&&wcsstr(value,L"Freelancer IFF granted"));
    stockRefresh=stockRefresh||(value&&wcsstr(value,L"Refreshing all characters"));
    connArmed=connArmed||(value&&wcsstr(value,L"Redirecting undock"));
    hookExtPassed=hookExtPassed||(value&&wcscmp(value,L"HookExt tests passed")==0);
    pingPassed=pingPassed||(value&&wcsstr(value,L"Ping: 42ms"));
    dronePassed=dronePassed||(value&&wcscmp(value,L"fixture_drone")==0);
    presetPassed=presetPassed||(value&&wcscmp(value,L"1: fixture message")==0);
    apiPassed=apiPassed||(client==42&&format==L"%ls"&&value&&wcscmp(value,L"API tests passed")==0);
}
static bool Valid(unsigned id){return id==42;}
static int PlayerInfo(WS name,HookPlayerInfo& p,bool) {
    if(name!=L"id 42")return 3;p={};p.id=42;p.name=L"CI Pilot";p.base=L"li01_01_base";p.system=L"li01";p.systemId=77;p.ship=900;p.internalExtra=L"fixture extra string at offset 0xc8";return 0;
}
static std::list<HookPlayerInfo> Players(){HookPlayerInfo p={};PlayerInfo(L"id 42",p,false);return {p};}
static int Cash(WS name,int& n){if(name!=L"id 42")return 3;n=cash;return 0;}
static int AddCash(WS name,int n){if(name!=L"id 42")return 3;cash+=n;return 0;}
static std::wstring warehouseFrames;
static int Send(unsigned id,WS text){
    if(id!=42)return 3;
    if((text.find(L"<TEXT>WH1|")==0||text.find(L"<TEXT>WH2|")==0)){warehouseFrames+=text;warehouseFrames+=L"\n";}
    return 0;
}
extern "C" __declspec(dllexport) const wchar_t* __cdecl BridgeWarehouseFrames(){return warehouseFrames.c_str();}
extern "C" __declspec(dllexport) void __cdecl BridgeWarehouseClearFrames(){warehouseFrames.clear();}
static int One(WS){return 0;}
static int WarehouseSave(WS){
    if(bankSaveCountdown>0&&--bankSaveCountdown==0)return 3;
    if(!warehouseMode)return 0;
    char text[512];sprintf_s(text,"[Player]\r\nname = CI Pilot\r\nmoney = %d\r\nship_archetype = 999\r\ntstamp = 0,0\r\n",cash);
    if(warehouseCount>0){char cargo[100];sprintf_s(cargo,"cargo = 1005, %d, , , 0\r\n",warehouseCount);strcat_s(text,cargo);}
    FILE* file=nullptr;if(fopen_s(&file,"accounts\\fixture\\warehousepilot.fl","wb")||!file)return 3;
    if(warehouseMode==2){
        fwrite("FLS1",1,4,file);const char* key="Gene";
        for(size_t i=0;i<strlen(text);i++)fputc((unsigned char)text[i]^(((key[i%4]+i)&255)|128),file);
    }else fwrite(text,1,strlen(text),file);
    return fclose(file)==0?0:3;
}
extern "C" __declspec(dllexport) void __cdecl BridgeWarehouseMode(int mode){warehouseMode=mode;WarehouseSave(L"id 42");}
extern "C" __declspec(dllexport) int __cdecl BridgeWarehouseCount(){return warehouseCount;}
extern "C" __declspec(dllexport) void __cdecl BridgeWarehouseFail(){warehouseFail=true;}
extern "C" __declspec(dllexport) void __cdecl BridgeWarehousePurchase(int count,int debit){warehouseCount+=count;cash-=debit;}
static int Kick(WS){stockKicks++;return 0;}
static int KickReason(WS,WS){stockOffline=true;stockKicks++;return 0;}
static void* Account(WS name){return (name==L"CI Pilot"||name==L"CI Pilot 2")?&fakeAccount:nullptr;}
static std::wstring AccountId(void*){return L"fixture-account";}
static unsigned Online(void*){return stockOffline?0xffffffff:42;}
static int AccountDir(void*,std::wstring& dir){dir=L"fixture";return 0;}
static int CharFile(WS name,std::wstring& file){if(name==L"CI Pilot")file=warehouseMode?L"warehousepilot":L"pilot";else if(name==L"CI Pilot 2")file=L"pilot2";else return 3;return 0;}
static int Connection(unsigned id,DWORD* ci){if(id!=42||!ci||ci[0]!=92)return 3;memset(ci,0,92);ci[0]=92;ci[1]=42;ci[5]=fixtureSent;ci[9]=fixtureFailed;return 0;}
static void PlayerIP(unsigned id,std::wstring& ip){if(id==42)ip=L"192.0.2.42";}
extern "C" __declspec(dllexport) void __cdecl BridgeFixtureNetworkCounters(unsigned sent,unsigned failed){fixtureSent=sent;fixtureFailed=failed;}
extern "C" __declspec(dllexport) int __cdecl BridgeHookExtPassed(){return hookExtPassed?1:0;}
extern "C" __declspec(dllexport) void __cdecl BridgeHookExtReset(){hookExtPassed=false;}
extern "C" __declspec(dllexport) int __cdecl BridgePingPassed(){return pingPassed?1:0;}
extern "C" __declspec(dllexport) int __cdecl BridgeDronePassed(){return dronePassed?1:0;}
extern "C" __declspec(dllexport) int __cdecl BridgePresetPassed(){return presetPassed?1:0;}
static int Two(WS,WS){return 0;}
static int Beam(WS,WS base){
    if(base==L"li06_05_base"||base==L"li01_01_base"){
        auto move=reinterpret_cast<void(__cdecl*)(unsigned,unsigned)>(GetProcAddress(GetModuleHandleW(L"server.dll"),"BridgeFixtureLocation"));
        if(!move)return 3;
        bool target=base==L"li06_05_base";move(target?13:12,target?78:77);fixtureBeams++;
    }
    return 0;
}
static std::wstring System(unsigned){return L"li01";}
static std::wstring Base(unsigned id){return id==13?L"li06_05_base":L"li01_01_base";}
static int Cargo(WS,std::list<HookCargo>& items,int& hold){HookCargo c={};c.slot=12;c.count=cargoCount;c.arch=999;c.status=0.75f;c.mounted=true;items.push_back(c);if(ammoCount){HookCargo a={};a.slot=13;a.arch=1002;a.count=ammoCount;a.status=1;items.push_back(a);}if(warehouseMode&&warehouseCount>0){HookCargo a={};a.slot=14;a.arch=1005;a.count=warehouseCount;a.status=1;items.push_back(a);}hold=50;return 0;}
static int AddCargo(WS,unsigned arch,int n,bool){if(warehouseMode&&arch==1005){warehouseCount+=n;return 0;}if(arch==1002){ammoCount+=n;return 0;}if(arch!=999)return 12;cargoCount+=n;return 0;}
static int RemoveCargo(WS,unsigned slot,int n){if(warehouseMode&&slot==14){if(n<1||n>warehouseCount)return 12;warehouseCount-=n;if(warehouseFail){warehouseFail=false;return 12;}return 0;}if(slot!=12)return 12;cargoCount-=n;return 0;}
static int Rep(WS,WS,float& out){out=rep;return 0;}
static int SetRep(WS,WS,float v){rep=v;return 0;}
static int ResetRep(WS){rep=0;return 0;}
static int Ban(WS,bool b){banned=b;return 0;}
static int Group(WS,std::list<HookGroupMember>& g){g.push_back({42,L"CI Pilot"});return 0;}
static int State(unsigned){return 2;}
static int GetReserved(WS,bool& b){b=reserved;return 0;}
static int SetReserved(WS,bool b){reserved=b;return 0;}
static unsigned ByShip(unsigned ship){return ship==900?42:0;}
static unsigned ByName(WS n){return n==L"CI Pilot"?42:0;}
static int NPC(bool b){npcDisabled=b;return 0;}
static int BaseHealth(WS,float& a,float& b){a=100;b=200;return 0;}
static bool CharMenu(unsigned){return false;}
extern "C" __declspec(dllexport) int __cdecl BridgeSmokeMarker(){return 1;}
extern "C" __declspec(dllexport) int __cdecl BridgeSmokeReplied(){return replied?1:0;}
extern "C" __declspec(dllexport) int __cdecl BridgeSmokeApiPassed(){return apiPassed?1:0;}
extern "C" __declspec(dllexport) int __cdecl BridgeSmokeExtendedPassed(){return extPassed?1:0;}
extern "C" __declspec(dllexport) int __cdecl BridgeSmokeReloadOne(){return reloadOne?1:0;}
extern "C" __declspec(dllexport) int __cdecl BridgeSmokeReloadTwo(){return reloadTwo?1:0;}
extern "C" __declspec(dllexport) void __cdecl BridgeSmokeResetReload(){reloadOne=reloadTwo=false;}
extern "C" __declspec(dllexport) int __cdecl BridgeSmokeStockPassed(){return stockRep&&stockHelp&&stockIFF&&stockRefresh;}
extern "C" __declspec(dllexport) unsigned __cdecl BridgeSmokeStockKicks(){return stockKicks;}
extern "C" __declspec(dllexport) unsigned __cdecl BridgeFixtureBeams(){return fixtureBeams;}
extern "C" __declspec(dllexport) int __cdecl BridgeFixtureConnArmed(){return connArmed?1:0;}
extern "C" __declspec(dllexport) FARPROC __cdecl BridgeSmokeResolve(unsigned ordinal) {
#define F(n,f) case n:return reinterpret_cast<FARPROC>(&f)
    switch(ordinal) {
      F(86,Valid);F(76,PlayerInfo);F(78,Players);F(62,Cash);F(33,AddCash);
      F(94,Send);F(97,One);F(96,Two);F(77,System);F(46,Cargo);F(32,AddCargo);F(99,RemoveCargo);
      F(79,Rep);F(107,SetRep);F(105,WarehouseSave);F(87,Kick);F(89,KickReason);F(42,Ban);F(90,One);F(43,Beam);
      F(72,Group);F(69,State);F(80,GetReserved);F(108,SetReserved);F(60,Base);F(81,System);
      F(64,ByShip);F(66,ByName);F(44,NPC);F(178,playerCount);F(179,serverLoad);F(174,npcDisabled);
      F(61,BaseHealth);F(50,Send);F(102,ResetRep);F(85,CharMenu);
      F(55,Account);F(63,CharFile);F(68,Connection);F(75,PlayerIP);F(58,AccountId);F(65,Online);F(57,AccountDir);F(196,acctRoot);
      default:return nullptr;
    }
#undef F
}
