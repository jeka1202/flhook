#pragma once
#include "Abi.h"
#include <cstdint>
#include <cstddef>
#include <cwchar>
#include <cmath>
// Private C++ layouts from the exact SHA256-pinned Discovery binary's SDK.
// No pointers or STL objects cross the managed ABI.
struct HookPlayerInfo {
    unsigned id; std::wstring name,base,system; unsigned systemId,ship;
    DWORD connection[23]; std::wstring ip;
    // The pinned DLL (3.0.0-vc141) has a fifth wstring at offset 0xc8.
    // Confirmed by HkGetPlayerInfo RVA 0x3a546 and destructor RVA 0x17630.
    // Do not expose this internal field: the public archive headers omit it.
    std::wstring internalExtra;
};
struct HookCargo { unsigned slot; int count; unsigned arch; float status; bool mission,mounted; char* hardpoint; };
struct HookGroupMember { unsigned id; std::wstring name; };
struct BridgeVector { float x,y,z; };
struct BridgeMatrix { float data[3][3]; };
struct ApiRecord {
    unsigned a,b,c,d; int number; float x,y,z,w;
    wchar_t name[128],system[128],base[128];
};
static_assert(sizeof(std::wstring)==24,"Unexpected x86 Release wstring layout");
static_assert(offsetof(HookPlayerInfo,connection)==0x54,"Unexpected connection offset");
static_assert(offsetof(HookPlayerInfo,ip)==0xb0,"Unexpected IP offset");
static_assert(offsetof(HookPlayerInfo,internalExtra)==0xc8,"Unexpected extra string offset");
static_assert(sizeof(HookPlayerInfo)==224,"Unexpected pinned binary HKPLAYERINFO layout");
static_assert(sizeof(HookCargo)==24,"Unexpected CARGO_INFO layout");
static_assert(sizeof(HookGroupMember)==28,"Unexpected GROUP_MEMBER layout");
static_assert(sizeof(ApiRecord)==804,"Unexpected managed ABI layout");
enum ApiOp {
    ApiPlayer=1,ApiPlayers,ApiCash,ApiAddCash,ApiSend,ApiBroadcast,
    ApiSystemMessage,ApiCargo,ApiAddCargo,ApiRemoveCargo,ApiRep,ApiSetRep,
    ApiSave,ApiKick,ApiKickReason,ApiBan,ApiKill,ApiBeam,ApiGroup,
    ApiEngineState,ApiReserved,ApiSetReserved,ApiBaseNickname,ApiSystemNickname,
    ApiClientByShip,ApiClientByName,ApiNPCSpawn,ApiStats,ApiBaseHealth,
    ApiPosition,ApiHealth,ApiShield,ApiTarget,ApiMotion,ApiRelativeHealth,
    ApiPlayerIds,ApiRemainingHold,ApiXmlMessage,ApiResetRep,ApiCharacterMenu,ApiConnection,ApiPlayerIP,ApiEquipAvailable,ApiEquipActivate
};
enum BridgeEvent { EvTick=1,EvConnect,EvDisconnect,EvLogin,EvCharacter,
    EvLaunch,EvBaseEnter,EvBaseExit,EvJump,EvSwitchOut,EvLaunchComplete,
    EvDeath,EvBaseDestroyed,EvCashChange,EvCashSet,EvBuy,EvSell,EvJettison,
    EvTradeAccept,EvCharacterCreated,EvCharacterDestroyed,EvItemAdded,
    EvItemRemoved,EvShutdown,EvBuyBegin };
inline void RecordText(wchar_t (&dst)[128],const std::wstring& s) {
    wcsncpy_s(dst,128,s.c_str(),_TRUNCATE);
}
