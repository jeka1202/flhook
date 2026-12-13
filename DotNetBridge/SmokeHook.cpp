#include "GameApi.h"
#include <cwchar>
#include <cstdarg>
static bool extPassed=false, reloadOne=false,reloadTwo=false,apiPassed=false,replied=false, banned=false,reserved=false,npcDisabled=false;
static unsigned playerCount=1,serverLoad=17;
static int cash=123456,cargoCount=8;
static float rep=0.25f;
typedef const std::wstring& WS;
__declspec(dllexport) void PrintUserCmdText(unsigned client,std::wstring format,...) {
    va_list args;va_start(args,format);
    const wchar_t* value=va_arg(args,const wchar_t*);va_end(args);
    replied=replied||(client==42&&format==L"%ls"&&value&&wcscmp(value,L"C# plugin works! Client ID: 42")==0);
    extPassed=extPassed||(value&&wcscmp(value,L"Extended tests passed")==0);
    reloadOne=reloadOne||(value&&wcscmp(value,L"reload v1")==0);
    reloadTwo=reloadTwo||(value&&wcscmp(value,L"reload v2")==0);
    apiPassed=apiPassed||(client==42&&format==L"%ls"&&value&&wcscmp(value,L"API tests passed")==0);
}
static bool Valid(unsigned id){return id==42;}
static int PlayerInfo(WS name,HookPlayerInfo& p,bool) {
    if(name!=L"id 42")return 3;p={};p.id=42;p.name=L"CI Pilot";p.base=L"li01_01_base";p.system=L"li01";p.systemId=77;p.ship=900;p.internalExtra=L"fixture extra string at offset 0xc8";return 0;
}
static std::list<HookPlayerInfo> Players(){HookPlayerInfo p={};PlayerInfo(L"id 42",p,false);return {p};}
static int Cash(WS name,int& n){if(name!=L"id 42")return 3;n=cash;return 0;}
static int AddCash(WS name,int n){if(name!=L"id 42")return 3;cash+=n;return 0;}
static int Send(unsigned id,WS){return id==42?0:3;}
static int One(WS){return 0;}
static int Two(WS,WS){return 0;}
static std::wstring System(unsigned){return L"li01";}
static std::wstring Base(unsigned){return L"li01_01_base";}
static int Cargo(WS,std::list<HookCargo>& items,int& hold){HookCargo c={};c.slot=12;c.count=cargoCount;c.arch=999;c.status=0.75f;c.mounted=true;items.push_back(c);hold=50;return 0;}
static int AddCargo(WS,unsigned arch,int n,bool){if(arch!=999)return 12;cargoCount+=n;return 0;}
static int RemoveCargo(WS,unsigned slot,int n){if(slot!=12)return 12;cargoCount-=n;return 0;}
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
extern "C" __declspec(dllexport) FARPROC __cdecl BridgeSmokeResolve(unsigned ordinal) {
#define F(n,f) case n:return reinterpret_cast<FARPROC>(&f)
    switch(ordinal) {
      F(86,Valid);F(76,PlayerInfo);F(78,Players);F(62,Cash);F(33,AddCash);
      F(94,Send);F(97,One);F(96,Two);F(77,System);F(46,Cargo);F(32,AddCargo);F(99,RemoveCargo);
      F(79,Rep);F(107,SetRep);F(105,One);F(87,One);F(89,Two);F(42,Ban);F(90,One);F(43,Two);
      F(72,Group);F(69,State);F(80,GetReserved);F(108,SetReserved);F(60,Base);F(81,System);
      F(64,ByShip);F(66,ByName);F(44,NPC);F(178,playerCount);F(179,serverLoad);F(174,npcDisabled);
      F(61,BaseHealth);F(50,Send);F(102,ResetRep);F(85,CharMenu);
      default:return nullptr;
    }
#undef F
}
