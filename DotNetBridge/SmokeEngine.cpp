// Fake server.dll confined to smoke/ (never part of distribution).
#include <windows.h>
#include <cstring>
class Vector {public:float x,y,z;};
class Matrix {public:float data[3][3];};
static float fraction=0.5f;
static unsigned fixtureBase=12,fixtureSystem=77;
static float fixtureHold=50;
static bool fixtureCommodity=false;
static unsigned fixtureOre=0;
extern "C" __declspec(dllexport) unsigned __cdecl BridgeFixtureOreCount(){return fixtureOre;}
extern "C" __declspec(dllexport) void __cdecl BridgeFixtureLocation(unsigned base,unsigned system){fixtureBase=base;fixtureSystem=system;}
extern "C" __declspec(dllexport) void __cdecl BridgeFixtureCommodity(bool enabled){fixtureCommodity=enabled;}
static Vector location={1,2,3};
static int rank=5,kills=7,successes=8,failures=1;
namespace pub {
namespace Player {
    __declspec(dllexport) int GetBase(const unsigned& id,unsigned& out){out=fixtureBase;return id==42?0:3;}
    __declspec(dllexport) int GetSystem(const unsigned& id,unsigned& out){out=fixtureSystem;return id==42?0:3;}
    __declspec(dllexport) int GetShip(const unsigned& id,unsigned& out){out=900;return id==42?0:3;}
    __declspec(dllexport) int GetRemainingHoldSize(const unsigned& id,float& out){out=fixtureHold;return id==42?0:3;}
}
namespace SpaceObj {
    __declspec(dllexport) int GetLocation(unsigned id,Vector& pos,Matrix& rot){pos=location;rot={};rot.data[0][0]=rot.data[1][1]=rot.data[2][2]=1;return id==900?0:3;}
    __declspec(dllexport) int GetHealth(const unsigned& id,float& a,float& b){a=100*fraction;b=100;return id==900?0:3;}
    __declspec(dllexport) int GetShieldHealth(const unsigned& id,float& a,float& b,bool& up){a=40;b=80;up=true;return id==900?0:3;}
    __declspec(dllexport) int GetTarget(const unsigned& id,unsigned& target){target=901;return id==900?0:3;}
    __declspec(dllexport) int GetMotion(unsigned id,Vector& speed,Vector& spin){speed={4,5,6};spin={};return id==900?0:3;}
    __declspec(dllexport) int SetRelativeHealth(const unsigned& id,float value){fraction=value;return id==900?0:3;}
}
}
extern "C" __declspec(dllexport) int __cdecl BridgeEngineMarker(){return 1;}

enum DestroyType {VANISH=0,FUSE=1};
namespace pub {
namespace Player {
#define PINT(name,v) __declspec(dllexport) int name(const unsigned& id,int& out){out=v;return id==42?0:3;}
#define PFLT(name,v) __declspec(dllexport) int name(const unsigned& id,float& out){out=v;return id==42?0:3;}
#define PUINT(name,v) __declspec(dllexport) int name(const unsigned& id,unsigned& out){out=v;return id==42?0:3;}
    PINT(GetRank,rank) PINT(GetNumKills,kills) PINT(GetNumMissionSuccesses,successes) PINT(GetNumMissionFailures,failures)
    PINT(GetMoneyNeededToNextRank,12345) PINT(GetRep,12)
    PFLT(GetAssetValue,3456.5f) PFLT(GetRelativeHealth,fraction)
    PUINT(GetLocation,19) PUINT(GetShipID,999)
#undef PINT
#undef PFLT
#undef PUINT
    __declspec(dllexport) int GetGroupSize(unsigned id,unsigned& out){out=2;return id==42?0:3;}
    __declspec(dllexport) int SetRank(unsigned id,int n){if(id!=42)return 3;rank=n;return 0;}
    __declspec(dllexport) int SetNumKills(const unsigned& id,int n){if(id!=42)return 3;kills=n;return 0;}
    __declspec(dllexport) int SetNumMissionSuccesses(const unsigned& id,int n){if(id!=42)return 3;successes=n;return 0;}
    __declspec(dllexport) int SetNumMissionFailures(const unsigned& id,int n){if(id!=42)return 3;failures=n;return 0;}
    __declspec(dllexport) int ForceLand(unsigned id,unsigned base){return id==42&&base==12?0:3;}
    __declspec(dllexport) int MarkObj(unsigned id,unsigned object,int){return id==42&&object==900?0:3;}
    __declspec(dllexport) int SendNNMessage(unsigned id,unsigned){return id==42?0:3;}
    __declspec(dllexport) int RemoveFromGroup(unsigned id){return id==42?0:3;}
    __declspec(dllexport) int RewardGroup(unsigned id,int){return id==42?0:3;}
}
namespace Audio {
    __declspec(dllexport) int PlaySoundEffect(unsigned id,unsigned){return id==42?0:3;}
    __declspec(dllexport) int CancelMusic(unsigned id){return id==42?0:3;}
}
namespace SpaceObj {
#define SUINT(name,v) __declspec(dllexport) int name(const unsigned& id,unsigned& out){out=v;return id==900?0:3;}
#define SFLOAT(name,v) __declspec(dllexport) int name(const unsigned& id,float& out){out=v;return id==900?0:3;}
    SUINT(GetCargoSpaceOccupied,15) SUINT(GetDockingTarget,901) SUINT(GetVoiceID,222)
    // Match the real binary: GetArchetypeID consumes a Good ID (not a live object ID).
    __declspec(dllexport) int GetArchetypeID(const unsigned& good,unsigned& out){out=good==555?999:good==556?1001:good==557?1002:good>=1005&&good<=1009?good:0;return out?0:-2;}
    __declspec(dllexport) int GetGoodID(const unsigned& object,unsigned& out){out=object==900?555:object==901?556:0;return out?0:-2;}
    SFLOAT(GetMass,250.5f) SFLOAT(GetRelativeHealth,fraction)
#undef SUINT
#undef SFLOAT
    __declspec(dllexport) int GetType(unsigned id,unsigned& out){out=32;return id==900?0:3;}
    __declspec(dllexport) int GetSystem(unsigned id,unsigned& out){out=77;return id==900?0:3;}
    __declspec(dllexport) int GetRep(unsigned id,int& out){out=12;return id==900?0:3;}
    __declspec(dllexport) int DrainShields(unsigned id){return id==900?0:3;}
    __declspec(dllexport) int Relocate(const unsigned& id,const unsigned& sys,const Vector& pos,const Matrix& rot){if(id!=900||sys!=77||rot.data[0][0]!=1)return 3;location=pos;return 0;}
    __declspec(dllexport) int SetInvincible(unsigned id,bool,bool,float){return id==900?0:3;}
    __declspec(dllexport) int DockRequest(const unsigned& id,const unsigned& target){return id==900&&target==901?0:3;}
    __declspec(dllexport) int Destroy(unsigned id,DestroyType){return id==901?0:3;}
}
namespace AI {
    __declspec(dllexport) int get_behavior_id(unsigned){return 4;}
    __declspec(dllexport) int get_state_graph_id(unsigned){return 6;}
    __declspec(dllexport) int submit_forced_target(unsigned id,unsigned t){return id==900&&t==901?0:3;}
    __declspec(dllexport) int remove_forced_target(unsigned id,unsigned t){return id==900&&t==901?0:3;}
    __declspec(dllexport) bool enable_maneuver(unsigned id,int,bool){return id==900;}
    __declspec(dllexport) bool enable_all_maneuvers(unsigned id){return id==900;}
    __declspec(dllexport) bool lock_maneuvers(unsigned id,bool){return id==900;}
}
namespace System {
    __declspec(dllexport) int GetName(unsigned id,unsigned& out){out=1234;return id==77?0:3;}
    __declspec(dllexport) int Find(const unsigned& id,const char*,unsigned& out){out=901;return id==77?0:3;}
}
#define LOOKUP(name,v) __declspec(dllexport) int name(unsigned& out,const char* nick){if(!nick||!*nick)return 3;out=v;return 0;}
    LOOKUP(GetShipID,999) LOOKUP(GetLoadoutID,666)
    __declspec(dllexport) int GetEquipmentID(unsigned& out,const char* nick){
        if(!strcmp(nick,"fixture_gun"))out=999;
        else if(!strcmp(nick,"fixture_ammo"))out=1002;
        else if(!strcmp(nick,"ge_s_repair_01"))out=1003;
        else if(!strcmp(nick,"ge_s_battery_01"))out=1004;
        else if(!strcmp(nick,"fixture_ore"))out=1005;
        else if(!strcmp(nick,"wh_internal"))out=1006;
        else if(!strcmp(nick,"wh_external"))out=1007;
        else if(!strcmp(nick,"wh_weapon"))out=1008;
        else if(!strcmp(nick,"wh_ammo"))out=1009;
        else out=888;
        return 0;
    }
    __declspec(dllexport) int GetSystemID(unsigned& out,const char* nick){out=!strcmp(nick,"li06")?78:!strcmp(nick,"iw09")?79:77;return 0;}
    __declspec(dllexport) int GetBaseID(unsigned& out,const char* nick){out=!strcmp(nick,"li06_05_base")?13:12;return 0;}
    __declspec(dllexport) int GetGoodID(unsigned& out,const char* nick){out=!strcmp(nick,"fixture_allowed")?556:!strcmp(nick,"fixture_ammo")?557:!strcmp(nick,"fixture_ore")?1005:!strcmp(nick,"wh_internal")?1006:!strcmp(nick,"wh_external")?1007:!strcmp(nick,"wh_weapon")?1008:!strcmp(nick,"wh_ammo")?1009:555;return 0;}
    __declspec(dllexport) int IsCommodity(const unsigned& id,bool& out){out=fixtureCommodity||id==1005;return 0;}
    namespace Market {__declspec(dllexport) int GetPrice(unsigned base,unsigned good,float& out){out=25.0f;return base&&good?0:-2;}}

#undef LOOKUP
    __declspec(dllexport) unsigned GetNicknameId(const char* n){
        if(!strcmp(n,"fixture_gun")||!strcmp(n,"fixture_ship"))return 999;
        if(!strcmp(n,"fixture_ammo"))return 557;
        if(!strcmp(n,"fixture_watched"))return 558;
        if(!strcmp(n,"fixture_nobuy"))return 559;
        if(!strcmp(n,"li01_01_base"))return 12;
        return 123;
    }
    __declspec(dllexport) bool NextBaseID(unsigned& id){if(!id){id=12;return true;}return false;}
    __declspec(dllexport) bool NextSystemID(unsigned& id){if(!id){id=77;return true;}return false;}
    __declspec(dllexport) int GetFullHealth(const unsigned&,unsigned& out){out=1000;return 0;}
    __declspec(dllexport) int GetCargoHoldSize(const unsigned&,unsigned& out){out=50;return 0;}
    __declspec(dllexport) int GetMaxHitPoints(const unsigned&,int& out){out=1000;return 0;}
    __declspec(dllexport) int GetShipArchSTRID(const unsigned&,unsigned& out){out=321;return 0;}
    __declspec(dllexport) int GetNavMapScale(unsigned,float& out){out=0.5f;return 0;}
}

namespace pub {
namespace SpaceObj {
    __declspec(dllexport) int GetSolarRep(unsigned id,int& out){out=10;return id==901?0:3;}
}
namespace Reputation {
    __declspec(dllexport) int GetAffiliation(const int&,unsigned& out){out=321;return 0;}
    __declspec(dllexport) int GetGroupFeelingsTowards(const int&,const unsigned&,float& out){out=.5f;return 0;}
    __declspec(dllexport) int GetReputationGroup(unsigned& out,const char*){out=321;return 0;}
}
namespace Player {
    __declspec(dllexport) int AddCargo(const unsigned& client,const unsigned& good,unsigned count,float,bool){
        if(client!=42||good!=1005||fixtureBase!=0||!count||count>50)return 3;
        fixtureOre+=count;return 0;
    }
}
}

struct XActivateEquip {unsigned ship;unsigned short slot;bool on;};
static bool fixtureActive=false;
struct IServerImpl {
    __declspec(dllexport) virtual void ActivateEquip(unsigned client,const XActivateEquip& a){
        if(client==42&&a.ship==900&&a.slot==12&&fixtureBase==0)fixtureActive=a.on;
    }
};
extern "C" { __declspec(dllexport) IServerImpl Server; }
extern "C" __declspec(dllexport) int __cdecl BridgeFixtureActivated(){return fixtureActive?1:0;}

extern "C" __declspec(dllexport) void __cdecl BridgeFixtureHold(float amount){fixtureHold=amount;}
