# Original callback catalog (193 identifiers)
Built-in callbacks retain v0.2.1 behavior. 167 additional source-derived wrappers are **experimental** and not registered unless their numeric IDs are listed in FLHook.NET/HOOKS.txt before server startup. A plugin subscribes using [Hook(HookId.Name)] on public void Handler(HookEvent e). Only subscribed callbacks cross into CLR. Do not enable all IDs on a live server. High frequency callbacks may cause server latency. Pointer/reference arguments are intentionally unavailable (Has(index)==false); scalar argument indices are preserved. Float and double values use Float32/Float64. Cancel() is accepted only for explicitly listed pre-hooks and AllowPlayerDamage; cancelling a transaction or movement-related request can affect client state. Source signatures are not proof of binary ABI. Test individually on a disposable server. No changes to hook return value other than selected suppression; no mutable damage-list pointers.
| ID | SDK name | Status | Original argument types |
|---:|---|---|---|
| 0 | PLUGIN_HkIServerImpl_Update | Built-in typed/console/command | |
| 1 | PLUGIN_HkIServerImpl_SubmitChat | Opt-in, observation | struct CHAT_ID cId; unsigned long lP1; void const *rdlReader; struct CHAT_ID cIdTo; int iP2 |
| 2 | PLUGIN_HkIServerImpl_SubmitChat_AFTER | Opt-in, observation | struct CHAT_ID cId; unsigned long lP1; void const *rdlReader; struct CHAT_ID cIdTo; int iP2 |
| 3 | PLUGIN_HkIServerImpl_PlayerLaunch | Opt-in, observation | unsigned int iShip; unsigned int iClientID |
| 4 | PLUGIN_HkIServerImpl_PlayerLaunch_AFTER | Built-in typed/console/command | |
| 5 | PLUGIN_HkIServerImpl_FireWeapon | Opt-in, cancellable | unsigned int iClientID; struct XFireWeaponInfo const &wpn |
| 6 | PLUGIN_HkIServerImpl_FireWeapon_AFTER | Opt-in, observation | unsigned int iClientID; struct XFireWeaponInfo const &wpn |
| 7 | PLUGIN_HkIServerImpl_SPMunitionCollision | Opt-in, observation | struct SSPMunitionCollisionInfo const & ci; unsigned int iClientID |
| 8 | PLUGIN_HkIServerImpl_SPMunitionCollision_AFTER | Opt-in, observation | struct SSPMunitionCollisionInfo const & ci; unsigned int iClientID |
| 9 | PLUGIN_HkIServerImpl_SPObjUpdate | Opt-in, observation | struct SSPObjUpdateInfo const &ui; unsigned int iClientID |
| 10 | PLUGIN_HkIServerImpl_SPObjUpdate_AFTER | Opt-in, observation | struct SSPObjUpdateInfo const &ui; unsigned int iClientID |
| 11 | PLUGIN_HkIServerImpl_SPObjCollision | Opt-in, observation | struct SSPObjCollisionInfo const &ci; unsigned int iClientID |
| 12 | PLUGIN_HkIServerImpl_SPObjCollision_AFTER | Opt-in, observation | struct SSPObjCollisionInfo const &ci; unsigned int iClientID |
| 13 | PLUGIN_HkIServerImpl_LaunchComplete | Opt-in, observation | unsigned int iBaseID; unsigned int iShip |
| 14 | PLUGIN_HkIServerImpl_LaunchComplete_AFTER | Built-in typed/console/command | |
| 15 | PLUGIN_HkIServerImpl_CharacterSelect | Opt-in, observation | struct CHARACTER_ID const & cId; unsigned int iClientID |
| 16 | PLUGIN_HkIServerImpl_CharacterSelect_AFTER | Built-in typed/console/command | |
| 17 | PLUGIN_HkIServerImpl_BaseEnter | Opt-in, observation | unsigned int iBaseID; unsigned int iClientID |
| 18 | PLUGIN_HkIServerImpl_BaseEnter_AFTER | Built-in typed/console/command | |
| 19 | PLUGIN_HkIServerImpl_BaseExit | Opt-in, observation | unsigned int iBaseID; unsigned int iClientID |
| 20 | PLUGIN_HkIServerImpl_BaseExit_AFTER | Built-in typed/console/command | |
| 21 | PLUGIN_HkIServerImpl_OnConnect | Opt-in, observation | unsigned int iClientID |
| 22 | PLUGIN_HkIServerImpl_OnConnect_AFTER | Built-in typed/console/command | |
| 23 | PLUGIN_HkIServerImpl_DisConnect | Opt-in, observation | unsigned int iClientID; enum EFLConnection p2 |
| 24 | PLUGIN_HkIServerImpl_DisConnect_AFTER | Built-in typed/console/command | |
| 25 | PLUGIN_HkIServerImpl_TerminateTrade | Opt-in, observation | unsigned int iClientID; int iAccepted |
| 26 | PLUGIN_HkIServerImpl_TerminateTrade_AFTER | Opt-in, observation | unsigned int iClientID; int iAccepted |
| 27 | PLUGIN_HkIServerImpl_InitiateTrade | Opt-in, cancellable | unsigned int iClientID1; unsigned int iClientID2 |
| 28 | PLUGIN_HkIServerImpl_InitiateTrade_AFTER | Opt-in, observation | unsigned int iClientID1; unsigned int iClientID2 |
| 29 | PLUGIN_HkIServerImpl_ActivateEquip | Opt-in, observation | unsigned int iClientID; struct XActivateEquip const &aq |
| 30 | PLUGIN_HkIServerImpl_ActivateEquip_AFTER | Opt-in, observation | unsigned int iClientID; struct XActivateEquip const &aq |
| 31 | PLUGIN_HkIServerImpl_ActivateCruise | Opt-in, observation | unsigned int iClientID; struct XActivateCruise const &ac |
| 32 | PLUGIN_HkIServerImpl_ActivateCruise_AFTER | Opt-in, observation | unsigned int iClientID; struct XActivateCruise const &ac |
| 33 | PLUGIN_HkIServerImpl_ActivateThrusters | Opt-in, observation | unsigned int iClientID; struct XActivateThrusters const &at |
| 34 | PLUGIN_HkIServerImpl_ActivateThrusters_AFTER | Opt-in, observation | unsigned int iClientID; struct XActivateThrusters const &at |
| 35 | PLUGIN_HkIServerImpl_GFGoodSell | Opt-in, cancellable | struct SGFGoodSellInfo const &gsi; unsigned int iClientID |
| 36 | PLUGIN_HkIServerImpl_GFGoodSell_AFTER | Built-in typed/console/command | |
| 37 | PLUGIN_HkIServerImpl_CharacterInfoReq | Opt-in, observation | unsigned int iClientID; bool p2 |
| 38 | PLUGIN_HkIServerImpl_CharacterInfoReq_AFTER | Opt-in, observation | unsigned int iClientID; bool p2 |
| 39 | PLUGIN_HkIServerImpl_JumpInComplete | Opt-in, observation | unsigned int iSystemID; unsigned int iShip |
| 40 | PLUGIN_HkIServerImpl_JumpInComplete_AFTER | Built-in typed/console/command | |
| 41 | PLUGIN_HkIServerImpl_SystemSwitchOutComplete | Opt-in, observation | unsigned int iShip; unsigned int iClientID |
| 42 | PLUGIN_HkIServerImpl_SystemSwitchOutComplete_AFTER | Built-in typed/console/command | |
| 43 | PLUGIN_HkIServerImpl_Login | Built-in account login policy (stock plugins) | Account ID copied; not raw pointer |
| 44 | PLUGIN_HkIServerImpl_Login_BEFORE | Opt-in, observation | struct SLoginInfo const &li; unsigned int iClientID |
| 45 | PLUGIN_HkIServerImpl_Login_AFTER | Built-in typed/console/command | |
| 46 | PLUGIN_HkIServerImpl_MineAsteroid | Opt-in, cancellable | unsigned int p1; class Vector const &vPos; unsigned int iLookID; unsigned int iGoodID; unsigned int iCount; unsigned int iClientID |
| 47 | PLUGIN_HkIServerImpl_MineAsteroid_AFTER | Opt-in, observation | unsigned int p1; class Vector const &vPos; unsigned int iLookID; unsigned int iGoodID; unsigned int iCount; unsigned int iClientID |
| 48 | PLUGIN_HkIServerImpl_GoTradelane | Opt-in, observation | unsigned int iClientID; struct XGoTradelane const &gtl |
| 49 | PLUGIN_HkIServerImpl_GoTradelane_AFTER | Opt-in, observation | unsigned int iClientID; struct XGoTradelane const &gtl |
| 50 | PLUGIN_HkIServerImpl_StopTradelane | Opt-in, observation | unsigned int iClientID; unsigned int p2; unsigned int p3; unsigned int p4 |
| 51 | PLUGIN_HkIServerImpl_StopTradelane_AFTER | Opt-in, observation | unsigned int iClientID; unsigned int p2; unsigned int p3; unsigned int p4 |
| 52 | PLUGIN_HkIServerImpl_AbortMission | Opt-in, observation | unsigned int iClientID; unsigned int p2 |
| 53 | PLUGIN_HkIServerImpl_AbortMission_AFTER | Opt-in, observation | unsigned int iClientID; unsigned int p2 |
| 54 | PLUGIN_HkIServerImpl_AcceptTrade | Opt-in, cancellable | unsigned int iClientID; bool p2 |
| 55 | PLUGIN_HkIServerImpl_AcceptTrade_AFTER | Built-in typed/console/command | |
| 56 | PLUGIN_HkIServerImpl_AddTradeEquip | Opt-in, observation | unsigned int iClientID; struct EquipDesc const &ed |
| 57 | PLUGIN_HkIServerImpl_AddTradeEquip_AFTER | Opt-in, observation | unsigned int iClientID; struct EquipDesc const &ed |
| 58 | PLUGIN_HkIServerImpl_BaseInfoRequest | Opt-in, observation | unsigned int p1; unsigned int p2; bool p3 |
| 59 | PLUGIN_HkIServerImpl_BaseInfoRequest_AFTER | Opt-in, observation | unsigned int p1; unsigned int p2; bool p3 |
| 60 | PLUGIN_HkIServerImpl_CreateNewCharacter | Opt-in, observation | struct SCreateCharacterInfo const & scci; unsigned int iClientID |
| 61 | PLUGIN_HkIServerImpl_CreateNewCharacter_AFTER | Built-in typed/console/command | |
| 62 | PLUGIN_HkIServerImpl_DelTradeEquip | Opt-in, observation | unsigned int iClientID; struct EquipDesc const &ed |
| 63 | PLUGIN_HkIServerImpl_DelTradeEquip_AFTER | Opt-in, observation | unsigned int iClientID; struct EquipDesc const &ed |
| 64 | PLUGIN_HkIServerImpl_DestroyCharacter | Opt-in, observation | struct CHARACTER_ID const &cId; unsigned int iClientID |
| 65 | PLUGIN_HkIServerImpl_DestroyCharacter_AFTER | Built-in typed/console/command | |
| 66 | PLUGIN_HkIServerImpl_GFGoodBuy | Opt-in, cancellable | struct SGFGoodBuyInfo const &gbi; unsigned int iClientID |
| 67 | PLUGIN_HkIServerImpl_GFGoodBuy_AFTER | Built-in typed/console/command | |
| 68 | PLUGIN_HkIServerImpl_GFGoodVaporized | Opt-in, observation | struct SGFGoodVaporizedInfo const &gvi; unsigned int iClientID |
| 69 | PLUGIN_HkIServerImpl_GFGoodVaporized_AFTER | Opt-in, observation | struct SGFGoodVaporizedInfo const &gvi; unsigned int iClientID |
| 70 | PLUGIN_HkIServerImpl_GFObjSelect | Opt-in, observation | unsigned int p1; unsigned int p2 |
| 71 | PLUGIN_HkIServerImpl_GFObjSelect_AFTER | Opt-in, observation | unsigned int p1; unsigned int p2 |
| 72 | PLUGIN_HkIServerImpl_Hail | Opt-in, observation | unsigned int p1; unsigned int p2; unsigned int p3 |
| 73 | PLUGIN_HkIServerImpl_Hail_AFTER | Opt-in, observation | unsigned int p1; unsigned int p2; unsigned int p3 |
| 74 | PLUGIN_HkIServerImpl_InterfaceItemUsed | Opt-in, observation | unsigned int p1; unsigned int p2 |
| 75 | PLUGIN_HkIServerImpl_InterfaceItemUsed_AFTER | Opt-in, observation | unsigned int p1; unsigned int p2 |
| 76 | PLUGIN_HkIServerImpl_JettisonCargo | Opt-in, cancellable | unsigned int iClientID; struct XJettisonCargo const &jc |
| 77 | PLUGIN_HkIServerImpl_JettisonCargo_AFTER | Built-in typed/console/command | |
| 78 | PLUGIN_HkIServerImpl_LocationEnter | Opt-in, observation | unsigned int p1; unsigned int iClientID |
| 79 | PLUGIN_HkIServerImpl_LocationEnter_AFTER | Opt-in, observation | unsigned int p1; unsigned int iClientID |
| 80 | PLUGIN_HkIServerImpl_LocationExit | Opt-in, observation | unsigned int p1; unsigned int iClientID |
| 81 | PLUGIN_HkIServerImpl_LocationExit_AFTER | Opt-in, observation | unsigned int p1; unsigned int iClientID |
| 82 | PLUGIN_HkIServerImpl_LocationInfoRequest | Opt-in, observation | unsigned int p1; unsigned int p2; bool p3 |
| 83 | PLUGIN_HkIServerImpl_LocationInfoRequest_AFTER | Opt-in, observation | unsigned int p1; unsigned int p2; bool p3 |
| 84 | PLUGIN_HkIServerImpl_MissionResponse | Opt-in, observation | unsigned int p1; unsigned long p2; bool p3; unsigned int iClientID |
| 85 | PLUGIN_HkIServerImpl_MissionResponse_AFTER | Opt-in, observation | unsigned int p1; unsigned long p2; bool p3; unsigned int iClientID |
| 86 | PLUGIN_HkIServerImpl_ReqAddItem | Opt-in, cancellable | unsigned int p1; char const *p2; int p3; float p4; bool p5; unsigned int p6 |
| 87 | PLUGIN_HkIServerImpl_ReqAddItem_AFTER | Built-in typed/console/command | |
| 88 | PLUGIN_HkIServerImpl_ReqChangeCash | Opt-in, cancellable | int p1; unsigned int iClientID |
| 89 | PLUGIN_HkIServerImpl_ReqChangeCash_AFTER | Built-in typed/console/command | |
| 90 | PLUGIN_HkIServerImpl_ReqCollisionGroups | Opt-in, observation | class std::list<struct CollisionGroupDesc,class std::allocator<struct CollisionGroupDesc> > const &p1; unsigned int iClientID |
| 91 | PLUGIN_HkIServerImpl_ReqCollisionGroups_AFTER | Opt-in, observation | class std::list<struct CollisionGroupDesc,class std::allocator<struct CollisionGroupDesc> > const &p1; unsigned int iClientID |
| 92 | PLUGIN_HkIServerImpl_ReqEquipment | Opt-in, observation | class EquipDescList const &edl; unsigned int iClientID |
| 93 | PLUGIN_HkIServerImpl_ReqEquipment_AFTER | Opt-in, observation | class EquipDescList const &edl; unsigned int iClientID |
| 94 | PLUGIN_HkIServerImpl_ReqHullStatus | Opt-in, observation | float p1; unsigned int iClientID |
| 95 | PLUGIN_HkIServerImpl_ReqHullStatus_AFTER | Opt-in, observation | float p1; unsigned int iClientID |
| 96 | PLUGIN_HkIServerImpl_ReqModifyItem | Opt-in, observation | unsigned short p1; char const *p2; int p3; float p4; bool p5; unsigned int iClientID |
| 97 | PLUGIN_HkIServerImpl_ReqModifyItem_AFTER | Opt-in, observation | unsigned short p1; char const *p2; int p3; float p4; bool p5; unsigned int iClientID |
| 98 | PLUGIN_HkIServerImpl_ReqRemoveItem | Opt-in, cancellable | unsigned short p1; int p2; unsigned int iClientID |
| 99 | PLUGIN_HkIServerImpl_ReqRemoveItem_AFTER | Built-in typed/console/command | |
| 100 | PLUGIN_HkIServerImpl_ReqSetCash | Opt-in, cancellable | int p1; unsigned int iClientID |
| 101 | PLUGIN_HkIServerImpl_ReqSetCash_AFTER | Built-in typed/console/command | |
| 102 | PLUGIN_HkIServerImpl_ReqShipArch | Opt-in, observation | unsigned int p1; unsigned int p2 |
| 103 | PLUGIN_HkIServerImpl_ReqShipArch_AFTER | Opt-in, observation | unsigned int p1; unsigned int p2 |
| 104 | PLUGIN_HkIServerImpl_RequestBestPath | Opt-in, observation | unsigned int p1; unsigned char *p2; int p3 |
| 105 | PLUGIN_HkIServerImpl_RequestBestPath_AFTER | Opt-in, observation | unsigned int p1; unsigned char *p2; int p3 |
| 106 | PLUGIN_HkIServerImpl_RequestCancel | Opt-in, observation | int iType; unsigned int iShip; unsigned int p3; unsigned long p4; unsigned int iClientID |
| 107 | PLUGIN_HkIServerImpl_RequestCancel_AFTER | Opt-in, observation | int iType; unsigned int iShip; unsigned int p3; unsigned long p4; unsigned int iClientID |
| 108 | PLUGIN_HkIServerImpl_RequestCreateShip | Opt-in, observation | unsigned int iClientID |
| 109 | PLUGIN_HkIServerImpl_RequestCreateShip_AFTER | Opt-in, observation | unsigned int iClientID |
| 110 | PLUGIN_HkIServerImpl_RequestEvent | Opt-in, observation | int iType; unsigned int iShip; unsigned int iShipTarget; unsigned int p4; unsigned long p5; unsigned int iClientID |
| 111 | PLUGIN_HkIServerImpl_RequestEvent_AFTER | Opt-in, observation | int iType; unsigned int iShip; unsigned int iShipTarget; unsigned int p4; unsigned long p5; unsigned int iClientID |
| 112 | PLUGIN_HkIServerImpl_RequestGroupPositions | Opt-in, observation | unsigned int p1; unsigned char *p2; int p3 |
| 113 | PLUGIN_HkIServerImpl_RequestGroupPositions_AFTER | Opt-in, observation | unsigned int p1; unsigned char *p2; int p3 |
| 114 | PLUGIN_HkIServerImpl_RequestPlayerStats | Opt-in, observation | unsigned int p1; unsigned char *p2; int p3 |
| 115 | PLUGIN_HkIServerImpl_RequestPlayerStats_AFTER | Opt-in, observation | unsigned int p1; unsigned char *p2; int p3 |
| 116 | PLUGIN_HkIServerImpl_RequestRankLevel | Opt-in, observation | unsigned int p1; unsigned char *p2; int p3 |
| 117 | PLUGIN_HkIServerImpl_RequestRankLevel_AFTER | Opt-in, observation | unsigned int p1; unsigned char *p2; int p3 |
| 118 | PLUGIN_HkIServerImpl_RequestTrade | Opt-in, cancellable | unsigned int p1; unsigned int p2 |
| 119 | PLUGIN_HkIServerImpl_RequestTrade_AFTER | Opt-in, observation | unsigned int p1; unsigned int p2 |
| 120 | PLUGIN_HkIServerImpl_SPRequestInvincibility | Opt-in, observation | unsigned int iShip; bool p2; enum InvincibilityReason p3; unsigned int iClientID |
| 121 | PLUGIN_HkIServerImpl_SPRequestInvincibility_AFTER | Opt-in, observation | unsigned int iShip; bool p2; enum InvincibilityReason p3; unsigned int iClientID |
| 122 | PLUGIN_HkIServerImpl_SPRequestUseItem | Opt-in, observation | struct SSPUseItem const &p1; unsigned int iClientID |
| 123 | PLUGIN_HkIServerImpl_SPRequestUseItem_AFTER | Opt-in, observation | struct SSPUseItem const &p1; unsigned int iClientID |
| 124 | PLUGIN_HkIServerImpl_SPScanCargo | Opt-in, observation | unsigned int const &iScanInstigator; unsigned int const &iScanTarget; unsigned int iClientID |
| 125 | PLUGIN_HkIServerImpl_SPScanCargo_AFTER | Opt-in, observation | unsigned int const &iScanInstigator; unsigned int const &iScanTarget; unsigned int iClientID |
| 126 | PLUGIN_HkIServerImpl_SetInterfaceState | Opt-in, observation | unsigned int p1; unsigned char *p2; int p3 |
| 127 | PLUGIN_HkIServerImpl_SetInterfaceState_AFTER | Opt-in, observation | unsigned int p1; unsigned char *p2; int p3 |
| 128 | PLUGIN_HkIServerImpl_SetManeuver | Opt-in, observation | unsigned int iClientID; struct XSetManeuver const &p2 |
| 129 | PLUGIN_HkIServerImpl_SetManeuver_AFTER | Opt-in, observation | unsigned int iClientID; struct XSetManeuver const &p2 |
| 130 | PLUGIN_HkIServerImpl_SetTarget | Opt-in, observation | unsigned int iClientID; struct XSetTarget const &p2 |
| 131 | PLUGIN_HkIServerImpl_SetTarget_AFTER | Opt-in, observation | unsigned int iClientID; struct XSetTarget const &p2 |
| 132 | PLUGIN_HkIServerImpl_SetTradeMoney | Opt-in, observation | unsigned int iClientID; unsigned long p2 |
| 133 | PLUGIN_HkIServerImpl_SetTradeMoney_AFTER | Opt-in, observation | unsigned int iClientID; unsigned long p2 |
| 134 | PLUGIN_HkIServerImpl_SetVisitedState | Opt-in, observation | unsigned int iClientID; unsigned char *p2; int p3 |
| 135 | PLUGIN_HkIServerImpl_SetVisitedState_AFTER | Opt-in, observation | unsigned int iClientID; unsigned char *p2; int p3 |
| 136 | PLUGIN_HkIServerImpl_SetWeaponGroup | Opt-in, observation | unsigned int iClientID; unsigned char *p2; int p3 |
| 137 | PLUGIN_HkIServerImpl_SetWeaponGroup_AFTER | Opt-in, observation | unsigned int iClientID; unsigned char *p2; int p3 |
| 138 | PLUGIN_HkIServerImpl_Shutdown | Built-in typed/console/command | |
| 139 | PLUGIN_HkIServerImpl_Startup | Opt-in, observation | struct SStartupInfo const &p1 |
| 140 | PLUGIN_HkIServerImpl_Startup_AFTER | Opt-in, observation | struct SStartupInfo const &p1 |
| 141 | PLUGIN_HkIServerImpl_StopTradeRequest | Opt-in, observation | unsigned int iClientID |
| 142 | PLUGIN_HkIServerImpl_StopTradeRequest_AFTER | Opt-in, observation | unsigned int iClientID |
| 143 | PLUGIN_HkIServerImpl_TractorObjects | Opt-in, observation | unsigned int iClientID; struct XTractorObjects const &p2 |
| 144 | PLUGIN_HkIServerImpl_TractorObjects_AFTER | Opt-in, observation | unsigned int iClientID; struct XTractorObjects const &p2 |
| 145 | PLUGIN_HkIServerImpl_TradeResponse | Opt-in, observation | unsigned char const *p1; int p2; unsigned int iClientID |
| 146 | PLUGIN_HkIServerImpl_TradeResponse_AFTER | Opt-in, observation | unsigned char const *p1; int p2; unsigned int iClientID |
| 147 | PLUGIN_ClearClientInfo | Opt-in, observation | uint |
| 148 | PLUGIN_LoadUserCharSettings | Opt-in, observation | uint |
| 149 | PLUGIN_HkCb_SendChat | Opt-in, observation | uint; uint; uint; void* |
| 150 | PLUGIN_HkCB_MissileTorpHit | Opt-in, observation | char*; char*; DamageList* |
| 151 | PLUGIN_HkCb_AddDmgEntry | Opt-in, cancellable | DamageList *; unsigned short; float; DamageEntry::SubObjFate |
| 152 | PLUGIN_HkCb_AddDmgEntry_AFTER | Opt-in, observation | DamageList *; unsigned short; float; DamageEntry::SubObjFate |
| 153 | PLUGIN_HkCb_GeneralDmg | Opt-in, observation | char* |
| 154 | PLUGIN_AllowPlayerDamage | Opt-in, cancellable | uint; uint |
| 155 | PLUGIN_SendDeathMsg | Built-in typed/console/command | |
| 156 | PLUGIN_ShipDestroyed | Opt-in, observation | DamageList *_dmg; DWORD *ecx; uint iKill |
| 157 | PLUGIN_BaseDestroyed | Built-in typed/console/command | |
| 158 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_CREATESHIP | Opt-in, observation | uint; FLPACKET_CREATESHIP& |
| 159 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_CREATESHIP_AFTER | Opt-in, observation | uint; FLPACKET_CREATESHIP& |
| 160 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_CREATELOOT | Opt-in, observation | uint; FLPACKET_UNKNOWN& |
| 161 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_CREATELOOT_AFTER | Opt-in, observation | uint; FLPACKET_UNKNOWN& |
| 162 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_CREATESOLAR | Opt-in, observation | uint; FLPACKET_CREATESOLAR& |
| 163 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_LAUNCH | Opt-in, observation | uint; FLPACKET_LAUNCH& |
| 164 | PLUGIN_HkIClientImpl_Send_FLPACKET_COMMON_UPDATEOBJECT | Opt-in, observation | uint; SSPObjUpdateInfo& |
| 165 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_ACTIVATEOBJECT | Opt-in, observation | uint; XActivateEquip& |
| 166 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_DESTROYOBJECT | Opt-in, observation | uint; FLPACKET_DESTROYOBJECT& |
| 167 | PLUGIN_HkIClientImpl_Send_FLPACKET_COMMON_FIREWEAPON | Opt-in, observation | uint; FLPACKET_UNKNOWN& |
| 168 | PLUGIN_HkIClientImpl_Send_FLPACKET_COMMON_ACTIVATEEQUIP | Opt-in, observation | uint; XActivateEquip& |
| 169 | PLUGIN_HkIClientImpl_Send_FLPACKET_COMMON_ACTIVATECRUISE | Opt-in, observation | uint; XActivateCruise& |
| 170 | PLUGIN_HkIClientImpl_Send_FLPACKET_COMMON_ACTIVATETHRUSTERS | Opt-in, observation | uint; XActivateThrusters& |
| 171 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_MISCOBJUPDATE_3 | Opt-in, observation | uint; uint; uint |
| 172 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_MISCOBJUPDATE_3_AFTER | Opt-in, observation | uint; uint; uint |
| 173 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_MISCOBJUPDATE_5 | Opt-in, observation | uint; uint; uint |
| 174 | PLUGIN_HkIClientImpl_Send_FLPACKET_SERVER_REQUESTCREATESHIPRESP | Opt-in, observation | uint; bool; uint |
| 175 | PLUGIN_HkIEngine_CShip_init | Opt-in, observation | CShip* |
| 176 | PLUGIN_HkIEngine_CShip_destroy | Opt-in, observation | CShip* |
| 177 | PLUGIN_HkCb_Update_Time | Opt-in, observation | double |
| 178 | PLUGIN_HkCb_Update_Time_AFTER | Opt-in, observation | double |
| 179 | PLUGIN_HkCb_Dock_Call | Opt-in, observation | unsigned int const &; unsigned int const &; int; DOCK_HOST_RESPONSE |
| 180 | PLUGIN_HkCb_Dock_Call_AFTER | Opt-in, observation | unsigned int const &; unsigned int const &; int; DOCK_HOST_RESPONSE |
| 181 | PLUGIN_HkCb_Elapse_Time | Opt-in, observation | float |
| 182 | PLUGIN_HkCb_Elapse_Time_AFTER | Opt-in, observation | float |
| 183 | PLUGIN_LaunchPosHook | Opt-in, observation | uint; CEqObj &; Vector &; Matrix &; int |
| 184 | PLUGIN_HkTimerCheckKick | Opt-in, observation | - |
| 185 | PLUGIN_HkTimerNPCAndF1Check | Opt-in, observation | - |
| 186 | PLUGIN_UserCmd_Help | Opt-in, observation | uint iClientID; const wstring &wscParam |
| 187 | PLUGIN_UserCmd_Process | Built-in typed/console/command | |
| 188 | PLUGIN_CmdHelp_Callback | Opt-in, observation | CCmds* classptr |
| 189 | PLUGIN_ExecuteCommandString_Callback | Built-in typed/console/command | |
| 190 | PLUGIN_ProcessEvent_BEFORE | Opt-in, observation | wstring &wscText |
| 191 | PLUGIN_LoadSettings | Opt-in, observation | - |
| 192 | PLUGIN_Plugin_Communication | Opt-in, observation | PLUGIN_MESSAGE msg; void* data |
