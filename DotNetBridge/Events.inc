// Exact callback IDs from Discovery plugin.h; reference arguments are opaque
// x86 pointer-sized values and are never dereferenced by these notifications.
typedef void (__stdcall *EventCallback)(int,unsigned,unsigned,unsigned,const wchar_t*);
static EventCallback eventCallback=nullptr;
static bool inEvent=false;
static ULONGLONG lastTick=0;
extern "C" int __stdcall FLBridge_RegisterEvents(EventCallback fn) {
    if(state!=1 || GetCurrentThreadId()!=gameThread || eventCallback || !fn) return 0;
    eventCallback=fn;return 1;
}
static void Emit(int kind,unsigned client,unsigned a,unsigned b,const wchar_t* text=L"") {
    if(state!=2 || !eventCallback || inEvent || inCommand || GetCurrentThreadId()!=gameThread) return;
    inEvent=true;
    try {eventCallback(kind,client,a,b,text?text:L"");}catch(...){Log("Event dispatch exception");}
    inEvent=false;
}
static void TickEvents() {
    ULONGLONG now=GetTickCount64();
    if(now-lastTick>=100) {lastTick=now;Emit(EvTick,0,0,0);}
}
static void __stdcall OnConnectAfter(unsigned client) {returncode=DEFAULT_RETURNCODE;ResetMovement(client);ResetPurchase(client);Emit(EvConnect,client,0,0);}
static void __stdcall OnDisconnectAfter(unsigned client,int reason) {returncode=DEFAULT_RETURNCODE;ResetMovement(client);ResetPurchase(client);Emit(EvDisconnect,client,(unsigned)reason,0);}
static void __stdcall OnLoginAfter(const void*,unsigned client) {returncode=DEFAULT_RETURNCODE;Emit(EvLogin,client,0,0);}
static void __stdcall OnCharAfter(const void*,unsigned client) {returncode=DEFAULT_RETURNCODE;ResetMovement(client);ResetPurchase(client);Emit(EvCharacter,client,0,0);}
static void __stdcall OnLaunchAfter(unsigned ship,unsigned client) {returncode=DEFAULT_RETURNCODE;ResetMovement(client);ResetPurchase(client);Emit(EvLaunch,client,ship,0);}
static void __stdcall OnEnterAfter(unsigned base,unsigned client) {returncode=DEFAULT_RETURNCODE;ResetMovement(client);Emit(EvBaseEnter,client,base,0);}
static void __stdcall OnExitAfter(unsigned base,unsigned client) {returncode=DEFAULT_RETURNCODE;ResetPurchase(client);Emit(EvBaseExit,client,base,0);}
static void __stdcall OnJumpAfter(unsigned system,unsigned ship) {returncode=DEFAULT_RETURNCODE;Emit(EvJump,0,system,ship);}
static void __stdcall OnSwitchAfter(unsigned ship,unsigned client) {returncode=DEFAULT_RETURNCODE;ResetMovement(client);Emit(EvSwitchOut,client,ship,0);}
static void __stdcall OnLaunchCompleteAfter(unsigned base,unsigned ship) {returncode=DEFAULT_RETURNCODE;Emit(EvLaunchComplete,0,base,ship);}
static void __cdecl OnDeath(const std::wstring& message,unsigned system,unsigned victim,unsigned killer) {returncode=DEFAULT_RETURNCODE;ResetMovement(victim);Emit(EvDeath,victim,killer,system,message.c_str());}
static void __cdecl OnBaseDestroyed(unsigned object,unsigned killer) {returncode=DEFAULT_RETURNCODE;Emit(EvBaseDestroyed,killer,object,0);}
static void __stdcall OnCashChangeAfter(int amount,unsigned client) {returncode=DEFAULT_RETURNCODE;Emit(EvCashChange,client,(unsigned)amount,0);}
static void __stdcall OnCashSetAfter(int amount,unsigned client) {returncode=DEFAULT_RETURNCODE;Emit(EvCashSet,client,(unsigned)amount,0);}
static void __stdcall OnBuyAfter(const void* ptr,unsigned client) {
    returncode=DEFAULT_RETURNCODE;unsigned fields[4]={};SIZE_T got=0;
    if(ptr&&ReadProcessMemory(GetCurrentProcess(),ptr,fields,sizeof(fields),&got)&&got==sizeof(fields))Emit(EvBuy,client,fields[2],fields[3]);
    else Emit(EvBuy,client,0,0);
}
static void __stdcall OnSellAfter(const void* ptr,unsigned client) {
    returncode=DEFAULT_RETURNCODE;ResetPurchase(client);unsigned fields[3]={};SIZE_T got=0;
    if(ptr&&ReadProcessMemory(GetCurrentProcess(),ptr,fields,sizeof(fields),&got)&&got==sizeof(fields))Emit(EvSell,client,fields[1],fields[2]);
    else Emit(EvSell,client,0,0);
}
static void __stdcall OnJettisonAfter(unsigned client,const void*) {returncode=DEFAULT_RETURNCODE;Emit(EvJettison,client,0,0);}
static void __stdcall OnTradeAfter(unsigned client,bool accepted) {returncode=DEFAULT_RETURNCODE;Emit(EvTradeAccept,client,accepted?1u:0u,0);}
static void __stdcall OnCharCreateAfter(const void*,unsigned client) {returncode=DEFAULT_RETURNCODE;Emit(EvCharacterCreated,client,0,0);}
static void __stdcall OnCharDestroyAfter(const void*,unsigned client) {returncode=DEFAULT_RETURNCODE;Emit(EvCharacterDestroyed,client,0,0);}
static void __stdcall OnAddAfter(unsigned arch,const char*,int count,float,bool,unsigned client) {returncode=DEFAULT_RETURNCODE;Emit(EvItemAdded,client,arch,(unsigned)count);}
static void __stdcall OnRemoveAfter(unsigned short slot,int count,unsigned client) {returncode=DEFAULT_RETURNCODE;Emit(EvItemRemoved,client,slot,(unsigned)count);}
static void __stdcall OnShutdown() {returncode=DEFAULT_RETURNCODE;Emit(EvShutdown,0,0,0);}
static void AddEventHooks(PLUGIN_INFO* p) {
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnConnectAfter,(PLUGIN_CALLBACKS)22,0)); // PLUGIN_HkIServerImpl_OnConnect_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnDisconnectAfter,(PLUGIN_CALLBACKS)24,0)); // PLUGIN_HkIServerImpl_DisConnect_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnLoginAfter,(PLUGIN_CALLBACKS)45,0)); // PLUGIN_HkIServerImpl_Login_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnCharAfter,(PLUGIN_CALLBACKS)16,0)); // PLUGIN_HkIServerImpl_CharacterSelect_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnLaunchAfter,(PLUGIN_CALLBACKS)4,0)); // PLUGIN_HkIServerImpl_PlayerLaunch_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnEnterAfter,(PLUGIN_CALLBACKS)18,0)); // PLUGIN_HkIServerImpl_BaseEnter_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnExitAfter,(PLUGIN_CALLBACKS)20,0)); // PLUGIN_HkIServerImpl_BaseExit_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnJumpAfter,(PLUGIN_CALLBACKS)40,0)); // PLUGIN_HkIServerImpl_JumpInComplete_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnSwitchAfter,(PLUGIN_CALLBACKS)42,0)); // PLUGIN_HkIServerImpl_SystemSwitchOutComplete_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnLaunchCompleteAfter,(PLUGIN_CALLBACKS)14,0)); // PLUGIN_HkIServerImpl_LaunchComplete_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnDeath,(PLUGIN_CALLBACKS)155,0)); // PLUGIN_SendDeathMsg
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnBaseDestroyed,(PLUGIN_CALLBACKS)157,0)); // PLUGIN_BaseDestroyed
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnCashChangeAfter,(PLUGIN_CALLBACKS)89,0)); // PLUGIN_HkIServerImpl_ReqChangeCash_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnCashSetAfter,(PLUGIN_CALLBACKS)101,0)); // PLUGIN_HkIServerImpl_ReqSetCash_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnBuyAfter,(PLUGIN_CALLBACKS)67,0)); // PLUGIN_HkIServerImpl_GFGoodBuy_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnSellAfter,(PLUGIN_CALLBACKS)36,0)); // PLUGIN_HkIServerImpl_GFGoodSell_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnJettisonAfter,(PLUGIN_CALLBACKS)77,0)); // PLUGIN_HkIServerImpl_JettisonCargo_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnTradeAfter,(PLUGIN_CALLBACKS)55,0)); // PLUGIN_HkIServerImpl_AcceptTrade_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnCharCreateAfter,(PLUGIN_CALLBACKS)61,0)); // PLUGIN_HkIServerImpl_CreateNewCharacter_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnCharDestroyAfter,(PLUGIN_CALLBACKS)65,0)); // PLUGIN_HkIServerImpl_DestroyCharacter_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnAddAfter,(PLUGIN_CALLBACKS)87,0)); // PLUGIN_HkIServerImpl_ReqAddItem_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnRemoveAfter,(PLUGIN_CALLBACKS)99,0)); // PLUGIN_HkIServerImpl_ReqRemoveItem_AFTER
    p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&OnShutdown,(PLUGIN_CALLBACKS)138,0)); // PLUGIN_HkIServerImpl_Shutdown
}
