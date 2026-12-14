// Generated from source CALL_PLUGINS signatures, x86 only.
// Experimental opt-in, NEVER register unknown hooks automatically.
struct RawChatId {unsigned id;};
struct RawPayload {unsigned id,count,mask,flags;uint64_t args[8];};
static_assert(sizeof(RawPayload)==80,"Raw ABI");
typedef int (__stdcall *RawCallback)(const RawPayload*);
static RawCallback rawCallback=nullptr;
static bool rawBusy=false;
static bool rawEnabled[193]={};
static unsigned char rawSubscribed[193]={};
extern "C" int __stdcall FLBridge_RegisterRaw(RawCallback fn) {
    if(state!=1||GetCurrentThreadId()!=gameThread||rawCallback||!fn)return 0;
    rawCallback=fn;return 1;
}
extern "C" int __stdcall FLBridge_SubscribeRaw(unsigned id,int enabled) {
    if(id>=193||!rawEnabled[id]||GetCurrentThreadId()!=gameThread||(state!=1&&state!=2))return 0;
    rawSubscribed[id]=enabled?1:0;return 1;
}
static uint64_t RawBits(float v){uint32_t n;memcpy(&n,&v,4);return n;}
static uint64_t RawBits(double v){uint64_t n;memcpy(&n,&v,8);return n;}
static bool RawInterested(unsigned id) {
    return state==2&&rawCallback&&rawSubscribed[id]&&!rawBusy&&!inEvent&&!inCommand&&GetCurrentThreadId()==gameThread;
}
static int DispatchRaw(const RawPayload& p) {
    rawBusy=true;int result=0;
    try{result=rawCallback(&p);}catch(...){Log("Raw callback exception");}
    rawBusy=false;
    return (p.flags&1)?result:0;
}
static void __stdcall Raw1(RawChatId p0,unsigned p1,const void* p2,RawChatId p3,int p4) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(1)) {
        RawPayload p={1,5,27,0,{p0.id,(uint64_t)p1,0,p3.id,(uint64_t)(int64_t)p4}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw2(RawChatId p0,unsigned p1,const void* p2,RawChatId p3,int p4) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(2)) {
        RawPayload p={2,5,27,0,{p0.id,(uint64_t)p1,0,p3.id,(uint64_t)(int64_t)p4}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw3(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(3)) {
        RawPayload p={3,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw5(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(5)) {
        RawPayload p={5,2,1,1,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw6(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(6)) {
        RawPayload p={6,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
// Dedicated bounded mining hooks, using the original MineAsteroid / collision pair.
typedef int (__stdcall *MiningCallback)(int,unsigned,unsigned);
static MiningCallback miningCallback=nullptr;
extern "C" int __stdcall FLBridge_RegisterMining(MiningCallback cb) {
    if(state!=1||GetCurrentThreadId()!=gameThread||miningCallback||!cb)return 0;
    miningCallback=cb;return 1;
}
static bool HandleMining(int kind,unsigned client,unsigned projectile) {
    if(state!=2||!commonVerified||!miningCallback||client<1||client>249||GetCurrentThreadId()!=gameThread||inEvent||inCommand||rawBusy)return false;
    bool handled=false;inEvent=true;
    try{handled=miningCallback(kind,client,projectile)==1;}catch(...){Log("Mining callback exception");}
    inEvent=false;return handled;
}
static void __stdcall Raw7(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    // SSPMunitionCollisionInfo: projectile at 0, target at 8.
    if(p0&&commonVerified&&state==2&&GetCurrentThreadId()==gameThread){
        unsigned fields[3]={};SIZE_T got=0;
        if(ReadProcessMemory(GetCurrentProcess(),p0,fields,sizeof(fields),&got)&&got==sizeof(fields)&&fields[2]==0)
            if(HandleMining(2,p1,fields[0])){returncode=SKIPPLUGINS_NOFUNCTIONCALL;return;}
    }
    if(RawInterested(7)) {
        RawPayload p={7,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw8(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(8)) {
        RawPayload p={8,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw9(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    CaptureMovement(p0,p1);
    if(RawInterested(9)) {
        RawPayload p={9,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw10(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(10)) {
        RawPayload p={10,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw11(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(11)) {
        RawPayload p={11,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw12(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(12)) {
        RawPayload p={12,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw13(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(13)) {
        RawPayload p={13,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw15(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(15)) {
        RawPayload p={15,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw17(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(17)) {
        RawPayload p={17,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw19(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(19)) {
        RawPayload p={19,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw21(unsigned p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(21)) {
        RawPayload p={21,1,1,0,{(uint64_t)p0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw23(unsigned p0,int p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(23)) {
        RawPayload p={23,2,3,0,{(uint64_t)p0,(uint64_t)(int64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw25(unsigned p0,int p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(25)) {
        RawPayload p={25,2,3,0,{(uint64_t)p0,(uint64_t)(int64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw26(unsigned p0,int p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(26)) {
        RawPayload p={26,2,3,0,{(uint64_t)p0,(uint64_t)(int64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw27(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(27)) {
        RawPayload p={27,2,3,1,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw28(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(28)) {
        RawPayload p={28,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw29(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(29)) {
        RawPayload p={29,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw30(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(30)) {
        RawPayload p={30,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw31(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(31)) {
        RawPayload p={31,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw32(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(32)) {
        RawPayload p={32,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw33(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(33)) {
        RawPayload p={33,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw34(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(34)) {
        RawPayload p={34,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw35(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(35)) {
        RawPayload p={35,2,2,1,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw37(unsigned p0,bool p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(37)) {
        RawPayload p={37,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw38(unsigned p0,bool p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(38)) {
        RawPayload p={38,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw39(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(39)) {
        RawPayload p={39,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw41(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(41)) {
        RawPayload p={41,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw43(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(43)) {
        RawPayload p={43,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw44(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(44)) {
        RawPayload p={44,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw46(unsigned p0,const void* p1,unsigned p2,unsigned p3,unsigned p4,unsigned p5) {
    returncode=DEFAULT_RETURNCODE;
    if(HandleMining(1,p5,0)){returncode=SKIPPLUGINS_NOFUNCTIONCALL;return;}
    if(RawInterested(46)) {
        RawPayload p={46,6,61,1,{(uint64_t)p0,0,(uint64_t)p2,(uint64_t)p3,(uint64_t)p4,(uint64_t)p5}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw47(unsigned p0,const void* p1,unsigned p2,unsigned p3,unsigned p4,unsigned p5) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(47)) {
        RawPayload p={47,6,61,0,{(uint64_t)p0,0,(uint64_t)p2,(uint64_t)p3,(uint64_t)p4,(uint64_t)p5}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw48(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(48)) {
        RawPayload p={48,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw49(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(49)) {
        RawPayload p={49,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw50(unsigned p0,unsigned p1,unsigned p2,unsigned p3) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(50)) {
        RawPayload p={50,4,15,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2,(uint64_t)p3}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw51(unsigned p0,unsigned p1,unsigned p2,unsigned p3) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(51)) {
        RawPayload p={51,4,15,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2,(uint64_t)p3}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw52(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(52)) {
        RawPayload p={52,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw53(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(53)) {
        RawPayload p={53,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw54(unsigned p0,bool p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(54)) {
        RawPayload p={54,2,3,1,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw56(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(56)) {
        RawPayload p={56,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw57(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(57)) {
        RawPayload p={57,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw58(unsigned p0,unsigned p1,bool p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(58)) {
        RawPayload p={58,3,7,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw59(unsigned p0,unsigned p1,bool p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(59)) {
        RawPayload p={59,3,7,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw60(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(60)) {
        RawPayload p={60,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw62(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(62)) {
        RawPayload p={62,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw63(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(63)) {
        RawPayload p={63,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw64(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(64)) {
        RawPayload p={64,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
// Original SGFGoodBuyInfo: base, reserved, good ID, signed count; no pointers.
struct PurchaseInfo {unsigned base,reserved,good;int count;};
static_assert(sizeof(PurchaseInfo)==16,"purchase ABI");
typedef int (__stdcall *PurchaseCallback)(unsigned,unsigned,unsigned,int);
static PurchaseCallback purchaseCallback=nullptr;
struct DeniedPurchase {unsigned good,arch;ULONGLONG expires;};
static DeniedPurchase deniedPurchases[250]={};
static void ResetPurchase(unsigned client){if(client>0&&client<250)deniedPurchases[client]={};}
static DeniedPurchase* PendingPurchase(unsigned client){
    if(client<1||client>249)return nullptr;
    auto& entry=deniedPurchases[client];
    if(!entry.good||GetTickCount64()>entry.expires){entry={};return nullptr;}
    return &entry;
}
extern "C" int __stdcall FLBridge_RegisterPurchase(PurchaseCallback cb){
    if(state!=1||GetCurrentThreadId()!=gameThread||purchaseCallback||!cb)return 0;
    purchaseCallback=cb;return 1;
}
static bool DenyPurchase(const void* ptr,unsigned client){
    if(state!=2||!engineVerified||!purchaseCallback||!ptr||client<1||client>249||GetCurrentThreadId()!=gameThread||inEvent||inCommand||rawBusy)return false;
    ResetPurchase(client);
    PurchaseInfo p={};memcpy(&p,ptr,sizeof(p));
    if(!p.good||!p.base||p.count<=0)return false;
    bool blocked=false;
    inEvent=true;
    try{blocked=purchaseCallback(client,p.base,p.good,p.count)==1;}catch(...){Log("Purchase policy exception");}
    inEvent=false;
    if(!blocked)return false;
    unsigned arch=0;
    try{if(Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetArchetypeID@SpaceObj@pub@@YAHABIAAI@Z")(p.good,arch))arch=0;}catch(...){arch=0;}
    deniedPurchases[client]={p.good,arch,GetTickCount64()+5000};
    return true;
}
static void __stdcall Raw66(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(DenyPurchase(p0,p1)){returncode=SKIPPLUGINS_NOFUNCTIONCALL;return;}
    if(RawInterested(66)) {
        RawPayload p={66,2,2,1,{0,(uint64_t)p1}};
        if(DispatchRaw(p)){returncode=SKIPPLUGINS_NOFUNCTIONCALL;return;}
    }
    // This is an actual GFGoodBuy callback, NOT a synthetic PurchaseAllowed
    // policy query by a managed plugin. Observation does not authorize a trade.
    if(state==2&&engineVerified&&p0&&p1>=1&&p1<=249&&GetCurrentThreadId()==gameThread&&!inEvent&&!inCommand){
        PurchaseInfo info={};SIZE_T got=0;
        if(ReadProcessMemory(GetCurrentProcess(),p0,&info,sizeof(info),&got)&&got==sizeof(info)&&info.base&&info.good&&info.count>0)
            Emit(EvBuyBegin,p1,info.good,(unsigned)info.count,std::to_wstring(info.base).c_str());
    }
}
static void __stdcall Raw68(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(68)) {
        RawPayload p={68,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw69(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(69)) {
        RawPayload p={69,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw70(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(70)) {
        RawPayload p={70,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw71(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(71)) {
        RawPayload p={71,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw72(unsigned p0,unsigned p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(72)) {
        RawPayload p={72,3,7,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw73(unsigned p0,unsigned p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(73)) {
        RawPayload p={73,3,7,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw74(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(74)) {
        RawPayload p={74,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw75(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(75)) {
        RawPayload p={75,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw76(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(76)) {
        RawPayload p={76,2,1,1,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw78(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(78)) {
        RawPayload p={78,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw79(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(79)) {
        RawPayload p={79,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw80(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(80)) {
        RawPayload p={80,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw81(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(81)) {
        RawPayload p={81,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw82(unsigned p0,unsigned p1,bool p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(82)) {
        RawPayload p={82,3,7,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw83(unsigned p0,unsigned p1,bool p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(83)) {
        RawPayload p={83,3,7,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw84(unsigned p0,unsigned p1,bool p2,unsigned p3) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(84)) {
        RawPayload p={84,4,15,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2,(uint64_t)p3}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw85(unsigned p0,unsigned p1,bool p2,unsigned p3) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(85)) {
        RawPayload p={85,4,15,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2,(uint64_t)p3}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw86(unsigned p0,const void* p1,int p2,float p3,bool p4,unsigned p5) {
    returncode=DEFAULT_RETURNCODE;
    if(GetCurrentThreadId()==gameThread&&state==2&&!inEvent&&!inCommand)if(auto* pending=PendingPurchase(p5)){
        if(p0==pending->good||p0==pending->arch){returncode=SKIPPLUGINS_NOFUNCTIONCALL;return;}
        ResetPurchase(p5);
    }
    if(RawInterested(86)) {
        RawPayload p={86,6,61,1,{(uint64_t)p0,0,(uint64_t)(int64_t)p2,RawBits(p3),(uint64_t)p4,(uint64_t)p5}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw88(int p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(GetCurrentThreadId()==gameThread&&state==2&&!inEvent&&!inCommand&&PendingPurchase(p1)){
        ResetPurchase(p1);
        if(p0<=0){returncode=SKIPPLUGINS_NOFUNCTIONCALL;return;}
    }
    if(RawInterested(88)) {
        RawPayload p={88,2,3,1,{(uint64_t)(int64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw90(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(90)) {
        RawPayload p={90,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw91(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(91)) {
        RawPayload p={91,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw92(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(92)) {
        RawPayload p={92,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw93(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(93)) {
        RawPayload p={93,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw94(float p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(94)) {
        RawPayload p={94,2,3,0,{RawBits(p0),(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw95(float p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(95)) {
        RawPayload p={95,2,3,0,{RawBits(p0),(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw96(unsigned short p0,const void* p1,int p2,float p3,bool p4,unsigned p5) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(96)) {
        RawPayload p={96,6,61,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2,RawBits(p3),(uint64_t)p4,(uint64_t)p5}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw97(unsigned short p0,const void* p1,int p2,float p3,bool p4,unsigned p5) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(97)) {
        RawPayload p={97,6,61,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2,RawBits(p3),(uint64_t)p4,(uint64_t)p5}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw98(unsigned short p0,int p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(98)) {
        RawPayload p={98,3,7,1,{(uint64_t)p0,(uint64_t)(int64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw100(int p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(100)) {
        RawPayload p={100,2,3,1,{(uint64_t)(int64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw102(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(102)) {
        RawPayload p={102,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw103(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(103)) {
        RawPayload p={103,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw104(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(104)) {
        RawPayload p={104,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw105(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(105)) {
        RawPayload p={105,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw106(int p0,unsigned p1,unsigned p2,unsigned p3,unsigned p4) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(106)) {
        RawPayload p={106,5,31,0,{(uint64_t)(int64_t)p0,(uint64_t)p1,(uint64_t)p2,(uint64_t)p3,(uint64_t)p4}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw107(int p0,unsigned p1,unsigned p2,unsigned p3,unsigned p4) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(107)) {
        RawPayload p={107,5,31,0,{(uint64_t)(int64_t)p0,(uint64_t)p1,(uint64_t)p2,(uint64_t)p3,(uint64_t)p4}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw108(unsigned p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(108)) {
        RawPayload p={108,1,1,0,{(uint64_t)p0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw109(unsigned p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(109)) {
        RawPayload p={109,1,1,0,{(uint64_t)p0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw110(int p0,unsigned p1,unsigned p2,unsigned p3,unsigned p4,unsigned p5) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(110)) {
        RawPayload p={110,6,63,0,{(uint64_t)(int64_t)p0,(uint64_t)p1,(uint64_t)p2,(uint64_t)p3,(uint64_t)p4,(uint64_t)p5}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw111(int p0,unsigned p1,unsigned p2,unsigned p3,unsigned p4,unsigned p5) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(111)) {
        RawPayload p={111,6,63,0,{(uint64_t)(int64_t)p0,(uint64_t)p1,(uint64_t)p2,(uint64_t)p3,(uint64_t)p4,(uint64_t)p5}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw112(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(112)) {
        RawPayload p={112,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw113(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(113)) {
        RawPayload p={113,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw114(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(114)) {
        RawPayload p={114,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw115(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(115)) {
        RawPayload p={115,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw116(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(116)) {
        RawPayload p={116,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw117(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(117)) {
        RawPayload p={117,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw118(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(118)) {
        RawPayload p={118,2,3,1,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw119(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(119)) {
        RawPayload p={119,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw120(unsigned p0,bool p1,int p2,unsigned p3) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(120)) {
        RawPayload p={120,4,15,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)(int64_t)p2,(uint64_t)p3}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw121(unsigned p0,bool p1,int p2,unsigned p3) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(121)) {
        RawPayload p={121,4,15,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)(int64_t)p2,(uint64_t)p3}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw122(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(122)) {
        RawPayload p={122,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw123(const void* p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(123)) {
        RawPayload p={123,2,2,0,{0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw124(const void* p0,const void* p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(124)) {
        RawPayload p={124,3,4,0,{0,0,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw125(const void* p0,const void* p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(125)) {
        RawPayload p={125,3,4,0,{0,0,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw126(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(126)) {
        RawPayload p={126,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw127(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(127)) {
        RawPayload p={127,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw128(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(128)) {
        RawPayload p={128,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw129(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(129)) {
        RawPayload p={129,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw130(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(130)) {
        RawPayload p={130,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw131(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(131)) {
        RawPayload p={131,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw132(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(132)) {
        RawPayload p={132,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw133(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(133)) {
        RawPayload p={133,2,3,0,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw134(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(134)) {
        RawPayload p={134,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw135(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(135)) {
        RawPayload p={135,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw136(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(136)) {
        RawPayload p={136,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw137(unsigned p0,const void* p1,int p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(137)) {
        RawPayload p={137,3,5,0,{(uint64_t)p0,0,(uint64_t)(int64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw139(const void* p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(139)) {
        RawPayload p={139,1,0,0,{0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw140(const void* p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(140)) {
        RawPayload p={140,1,0,0,{0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw141(unsigned p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(141)) {
        RawPayload p={141,1,1,0,{(uint64_t)p0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw142(unsigned p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(142)) {
        RawPayload p={142,1,1,0,{(uint64_t)p0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw143(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(143)) {
        RawPayload p={143,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw144(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(144)) {
        RawPayload p={144,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw145(const void* p0,int p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(145)) {
        RawPayload p={145,3,6,0,{0,(uint64_t)(int64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw146(const void* p0,int p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(146)) {
        RawPayload p={146,3,6,0,{0,(uint64_t)(int64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __cdecl Raw147(unsigned p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(147)) {
        RawPayload p={147,1,1,0,{(uint64_t)p0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __cdecl Raw148(unsigned p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(148)) {
        RawPayload p={148,1,1,0,{(uint64_t)p0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw149(unsigned p0,unsigned p1,unsigned p2,const void* p3) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(149)) {
        RawPayload p={149,4,7,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static int __stdcall Raw150(const void* p0,const void* p1,const void* p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(150)) {
        RawPayload p={150,3,0,0,{0,0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return 0;
}
static void __stdcall Raw151(const void* p0,unsigned short p1,float p2,int p3) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(151)) {
        RawPayload p={151,4,14,1,{0,(uint64_t)p1,RawBits(p2),(uint64_t)(int64_t)p3}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw152(const void* p0,unsigned short p1,float p2,int p3) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(152)) {
        RawPayload p={152,4,14,0,{0,(uint64_t)p1,RawBits(p2),(uint64_t)(int64_t)p3}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw153(const void* p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(153)) {
        RawPayload p={153,1,0,0,{0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static bool __cdecl Raw154(unsigned p0,unsigned p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(154)) {
        RawPayload p={154,2,3,1,{(uint64_t)p0,(uint64_t)p1}};
        if(DispatchRaw(p) && true)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static void __stdcall Raw156(const void* p0,const void* p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(156)) {
        RawPayload p={156,3,4,0,{0,0,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static bool __stdcall Raw158(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(158)) {
        RawPayload p={158,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __cdecl Raw159(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(159)) {
        RawPayload p={159,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw160(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(160)) {
        RawPayload p={160,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw161(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(161)) {
        RawPayload p={161,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw162(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(162)) {
        RawPayload p={162,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw163(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(163)) {
        RawPayload p={163,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw164(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(164)) {
        RawPayload p={164,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw165(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(165)) {
        RawPayload p={165,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw166(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(166)) {
        RawPayload p={166,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw167(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(167)) {
        RawPayload p={167,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw168(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(168)) {
        RawPayload p={168,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw169(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(169)) {
        RawPayload p={169,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw170(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(170)) {
        RawPayload p={170,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw171(unsigned p0,unsigned p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(171)) {
        RawPayload p={171,3,7,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __cdecl Raw172(unsigned p0,unsigned p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(172)) {
        RawPayload p={172,3,7,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw173(unsigned p0,unsigned p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(173)) {
        RawPayload p={173,3,7,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static bool __stdcall Raw174(unsigned p0,bool p1,unsigned p2) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(174)) {
        RawPayload p={174,3,7,0,{(uint64_t)p0,(uint64_t)p1,(uint64_t)p2}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static void __stdcall Raw175(const void* p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(175)) {
        RawPayload p={175,1,0,0,{0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw176(const void* p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(176)) {
        RawPayload p={176,1,0,0,{0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __cdecl Raw177(double p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(177)) {
        RawPayload p={177,1,1,0,{RawBits(p0)}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __cdecl Raw178(double p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(178)) {
        RawPayload p={178,1,1,0,{RawBits(p0)}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static int __cdecl Raw179(const void* p0,const void* p1,int p2,int p3) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(179)) {
        RawPayload p={179,4,12,0,{0,0,(uint64_t)(int64_t)p2,(uint64_t)(int64_t)p3}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return 0;
}
static int __cdecl Raw180(const void* p0,const void* p1,int p2,int p3) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(180)) {
        RawPayload p={180,4,12,0,{0,0,(uint64_t)(int64_t)p2,(uint64_t)(int64_t)p3}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return 0;
}
static void __stdcall Raw181(float p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(181)) {
        RawPayload p={181,1,1,0,{RawBits(p0)}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __stdcall Raw182(float p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(182)) {
        RawPayload p={182,1,1,0,{RawBits(p0)}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static bool __stdcall Raw183(unsigned p0,const void* p1,const void* p2,const void* p3,int p4) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(183)) {
        RawPayload p={183,5,17,0,{(uint64_t)p0,0,0,0,(uint64_t)(int64_t)p4}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    return false;
}
static void __cdecl Raw184() {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(184)) {
        RawPayload p={184,0,0,0,{}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __cdecl Raw185() {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(185)) {
        RawPayload p={185,0,0,0,{}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __cdecl Raw186(unsigned p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(186)) {
        RawPayload p={186,2,1,0,{(uint64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __cdecl Raw188(const void* p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(188)) {
        RawPayload p={188,1,0,0,{0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __cdecl Raw190(const void* p0) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(190)) {
        RawPayload p={190,1,0,0,{0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __cdecl Raw191() {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(191)) {
        RawPayload p={191,0,0,0,{}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void __cdecl Raw192(int p0,const void* p1) {
    returncode=DEFAULT_RETURNCODE;
    if(RawInterested(192)) {
        RawPayload p={192,2,1,0,{(uint64_t)(int64_t)p0,0}};
        if(DispatchRaw(p) && false)returncode=SKIPPLUGINS_NOFUNCTIONCALL;
    }
    
}
static void AddRawHooks(PLUGIN_INFO* p) {
    // Numeric IDs, one per line; missing file = none. Only registered wrappers are usable.
    std::wstring path=Directory(moduleHandle)+L"..\\FLHook.NET\\HOOKS.txt";
    // Bounded purchase policy hooks are part of the normal bridge.
    rawEnabled[9]=rawEnabled[7]=rawEnabled[46]=rawEnabled[66]=rawEnabled[86]=rawEnabled[88]=true;
    FILE* f=nullptr;if(!_wfopen_s(&f,path.c_str(),L"rt")&&f){
        char line[128];while(fgets(line,sizeof(line),f)){
            char* end=nullptr;long id=strtol(line,&end,10);
            if(end!=line&&id>=0&&id<193&&id!=43)rawEnabled[id]=true;
        }
        fclose(f);
    }
    const bool* enabled=rawEnabled;
    if(enabled[1])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw1,(PLUGIN_CALLBACKS)1,0));
    if(enabled[2])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw2,(PLUGIN_CALLBACKS)2,0));
    if(enabled[3])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw3,(PLUGIN_CALLBACKS)3,0));
    if(enabled[5])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw5,(PLUGIN_CALLBACKS)5,0));
    if(enabled[6])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw6,(PLUGIN_CALLBACKS)6,0));
    if(enabled[7])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw7,(PLUGIN_CALLBACKS)7,0));
    if(enabled[8])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw8,(PLUGIN_CALLBACKS)8,0));
    if(enabled[9])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw9,(PLUGIN_CALLBACKS)9,0));
    if(enabled[10])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw10,(PLUGIN_CALLBACKS)10,0));
    if(enabled[11])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw11,(PLUGIN_CALLBACKS)11,0));
    if(enabled[12])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw12,(PLUGIN_CALLBACKS)12,0));
    if(enabled[13])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw13,(PLUGIN_CALLBACKS)13,0));
    if(enabled[15])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw15,(PLUGIN_CALLBACKS)15,0));
    if(enabled[17])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw17,(PLUGIN_CALLBACKS)17,0));
    if(enabled[19])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw19,(PLUGIN_CALLBACKS)19,0));
    if(enabled[21])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw21,(PLUGIN_CALLBACKS)21,0));
    if(enabled[23])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw23,(PLUGIN_CALLBACKS)23,0));
    if(enabled[25])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw25,(PLUGIN_CALLBACKS)25,0));
    if(enabled[26])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw26,(PLUGIN_CALLBACKS)26,0));
    if(enabled[27])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw27,(PLUGIN_CALLBACKS)27,0));
    if(enabled[28])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw28,(PLUGIN_CALLBACKS)28,0));
    if(enabled[29])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw29,(PLUGIN_CALLBACKS)29,0));
    if(enabled[30])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw30,(PLUGIN_CALLBACKS)30,0));
    if(enabled[31])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw31,(PLUGIN_CALLBACKS)31,0));
    if(enabled[32])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw32,(PLUGIN_CALLBACKS)32,0));
    if(enabled[33])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw33,(PLUGIN_CALLBACKS)33,0));
    if(enabled[34])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw34,(PLUGIN_CALLBACKS)34,0));
    if(enabled[35])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw35,(PLUGIN_CALLBACKS)35,0));
    if(enabled[37])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw37,(PLUGIN_CALLBACKS)37,0));
    if(enabled[38])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw38,(PLUGIN_CALLBACKS)38,0));
    if(enabled[39])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw39,(PLUGIN_CALLBACKS)39,0));
    if(enabled[41])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw41,(PLUGIN_CALLBACKS)41,0));
    // ID 43 is reserved for the bounded stock login policy.
    if(enabled[44])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw44,(PLUGIN_CALLBACKS)44,0));
    if(enabled[46])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw46,(PLUGIN_CALLBACKS)46,0));
    if(enabled[47])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw47,(PLUGIN_CALLBACKS)47,0));
    if(enabled[48])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw48,(PLUGIN_CALLBACKS)48,0));
    if(enabled[49])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw49,(PLUGIN_CALLBACKS)49,0));
    if(enabled[50])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw50,(PLUGIN_CALLBACKS)50,0));
    if(enabled[51])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw51,(PLUGIN_CALLBACKS)51,0));
    if(enabled[52])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw52,(PLUGIN_CALLBACKS)52,0));
    if(enabled[53])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw53,(PLUGIN_CALLBACKS)53,0));
    if(enabled[54])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw54,(PLUGIN_CALLBACKS)54,0));
    if(enabled[56])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw56,(PLUGIN_CALLBACKS)56,0));
    if(enabled[57])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw57,(PLUGIN_CALLBACKS)57,0));
    if(enabled[58])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw58,(PLUGIN_CALLBACKS)58,0));
    if(enabled[59])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw59,(PLUGIN_CALLBACKS)59,0));
    if(enabled[60])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw60,(PLUGIN_CALLBACKS)60,0));
    if(enabled[62])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw62,(PLUGIN_CALLBACKS)62,0));
    if(enabled[63])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw63,(PLUGIN_CALLBACKS)63,0));
    if(enabled[64])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw64,(PLUGIN_CALLBACKS)64,0));
    if(enabled[66])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw66,(PLUGIN_CALLBACKS)66,0));
    if(enabled[68])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw68,(PLUGIN_CALLBACKS)68,0));
    if(enabled[69])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw69,(PLUGIN_CALLBACKS)69,0));
    if(enabled[70])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw70,(PLUGIN_CALLBACKS)70,0));
    if(enabled[71])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw71,(PLUGIN_CALLBACKS)71,0));
    if(enabled[72])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw72,(PLUGIN_CALLBACKS)72,0));
    if(enabled[73])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw73,(PLUGIN_CALLBACKS)73,0));
    if(enabled[74])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw74,(PLUGIN_CALLBACKS)74,0));
    if(enabled[75])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw75,(PLUGIN_CALLBACKS)75,0));
    if(enabled[76])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw76,(PLUGIN_CALLBACKS)76,0));
    if(enabled[78])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw78,(PLUGIN_CALLBACKS)78,0));
    if(enabled[79])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw79,(PLUGIN_CALLBACKS)79,0));
    if(enabled[80])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw80,(PLUGIN_CALLBACKS)80,0));
    if(enabled[81])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw81,(PLUGIN_CALLBACKS)81,0));
    if(enabled[82])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw82,(PLUGIN_CALLBACKS)82,0));
    if(enabled[83])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw83,(PLUGIN_CALLBACKS)83,0));
    if(enabled[84])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw84,(PLUGIN_CALLBACKS)84,0));
    if(enabled[85])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw85,(PLUGIN_CALLBACKS)85,0));
    if(enabled[86])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw86,(PLUGIN_CALLBACKS)86,0));
    if(enabled[88])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw88,(PLUGIN_CALLBACKS)88,0));
    if(enabled[90])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw90,(PLUGIN_CALLBACKS)90,0));
    if(enabled[91])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw91,(PLUGIN_CALLBACKS)91,0));
    if(enabled[92])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw92,(PLUGIN_CALLBACKS)92,0));
    if(enabled[93])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw93,(PLUGIN_CALLBACKS)93,0));
    if(enabled[94])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw94,(PLUGIN_CALLBACKS)94,0));
    if(enabled[95])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw95,(PLUGIN_CALLBACKS)95,0));
    if(enabled[96])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw96,(PLUGIN_CALLBACKS)96,0));
    if(enabled[97])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw97,(PLUGIN_CALLBACKS)97,0));
    if(enabled[98])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw98,(PLUGIN_CALLBACKS)98,0));
    if(enabled[100])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw100,(PLUGIN_CALLBACKS)100,0));
    if(enabled[102])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw102,(PLUGIN_CALLBACKS)102,0));
    if(enabled[103])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw103,(PLUGIN_CALLBACKS)103,0));
    if(enabled[104])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw104,(PLUGIN_CALLBACKS)104,0));
    if(enabled[105])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw105,(PLUGIN_CALLBACKS)105,0));
    if(enabled[106])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw106,(PLUGIN_CALLBACKS)106,0));
    if(enabled[107])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw107,(PLUGIN_CALLBACKS)107,0));
    if(enabled[108])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw108,(PLUGIN_CALLBACKS)108,0));
    if(enabled[109])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw109,(PLUGIN_CALLBACKS)109,0));
    if(enabled[110])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw110,(PLUGIN_CALLBACKS)110,0));
    if(enabled[111])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw111,(PLUGIN_CALLBACKS)111,0));
    if(enabled[112])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw112,(PLUGIN_CALLBACKS)112,0));
    if(enabled[113])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw113,(PLUGIN_CALLBACKS)113,0));
    if(enabled[114])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw114,(PLUGIN_CALLBACKS)114,0));
    if(enabled[115])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw115,(PLUGIN_CALLBACKS)115,0));
    if(enabled[116])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw116,(PLUGIN_CALLBACKS)116,0));
    if(enabled[117])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw117,(PLUGIN_CALLBACKS)117,0));
    if(enabled[118])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw118,(PLUGIN_CALLBACKS)118,0));
    if(enabled[119])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw119,(PLUGIN_CALLBACKS)119,0));
    if(enabled[120])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw120,(PLUGIN_CALLBACKS)120,0));
    if(enabled[121])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw121,(PLUGIN_CALLBACKS)121,0));
    if(enabled[122])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw122,(PLUGIN_CALLBACKS)122,0));
    if(enabled[123])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw123,(PLUGIN_CALLBACKS)123,0));
    if(enabled[124])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw124,(PLUGIN_CALLBACKS)124,0));
    if(enabled[125])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw125,(PLUGIN_CALLBACKS)125,0));
    if(enabled[126])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw126,(PLUGIN_CALLBACKS)126,0));
    if(enabled[127])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw127,(PLUGIN_CALLBACKS)127,0));
    if(enabled[128])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw128,(PLUGIN_CALLBACKS)128,0));
    if(enabled[129])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw129,(PLUGIN_CALLBACKS)129,0));
    if(enabled[130])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw130,(PLUGIN_CALLBACKS)130,0));
    if(enabled[131])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw131,(PLUGIN_CALLBACKS)131,0));
    if(enabled[132])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw132,(PLUGIN_CALLBACKS)132,0));
    if(enabled[133])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw133,(PLUGIN_CALLBACKS)133,0));
    if(enabled[134])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw134,(PLUGIN_CALLBACKS)134,0));
    if(enabled[135])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw135,(PLUGIN_CALLBACKS)135,0));
    if(enabled[136])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw136,(PLUGIN_CALLBACKS)136,0));
    if(enabled[137])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw137,(PLUGIN_CALLBACKS)137,0));
    if(enabled[139])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw139,(PLUGIN_CALLBACKS)139,0));
    if(enabled[140])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw140,(PLUGIN_CALLBACKS)140,0));
    if(enabled[141])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw141,(PLUGIN_CALLBACKS)141,0));
    if(enabled[142])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw142,(PLUGIN_CALLBACKS)142,0));
    if(enabled[143])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw143,(PLUGIN_CALLBACKS)143,0));
    if(enabled[144])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw144,(PLUGIN_CALLBACKS)144,0));
    if(enabled[145])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw145,(PLUGIN_CALLBACKS)145,0));
    if(enabled[146])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw146,(PLUGIN_CALLBACKS)146,0));
    if(enabled[147])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw147,(PLUGIN_CALLBACKS)147,0));
    if(enabled[148])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw148,(PLUGIN_CALLBACKS)148,0));
    if(enabled[149])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw149,(PLUGIN_CALLBACKS)149,0));
    if(enabled[150])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw150,(PLUGIN_CALLBACKS)150,0));
    if(enabled[151])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw151,(PLUGIN_CALLBACKS)151,0));
    if(enabled[152])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw152,(PLUGIN_CALLBACKS)152,0));
    if(enabled[153])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw153,(PLUGIN_CALLBACKS)153,0));
    if(enabled[154])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw154,(PLUGIN_CALLBACKS)154,0));
    if(enabled[156])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw156,(PLUGIN_CALLBACKS)156,0));
    if(enabled[158])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw158,(PLUGIN_CALLBACKS)158,0));
    if(enabled[159])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw159,(PLUGIN_CALLBACKS)159,0));
    if(enabled[160])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw160,(PLUGIN_CALLBACKS)160,0));
    if(enabled[161])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw161,(PLUGIN_CALLBACKS)161,0));
    if(enabled[162])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw162,(PLUGIN_CALLBACKS)162,0));
    if(enabled[163])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw163,(PLUGIN_CALLBACKS)163,0));
    if(enabled[164])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw164,(PLUGIN_CALLBACKS)164,0));
    if(enabled[165])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw165,(PLUGIN_CALLBACKS)165,0));
    if(enabled[166])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw166,(PLUGIN_CALLBACKS)166,0));
    if(enabled[167])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw167,(PLUGIN_CALLBACKS)167,0));
    if(enabled[168])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw168,(PLUGIN_CALLBACKS)168,0));
    if(enabled[169])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw169,(PLUGIN_CALLBACKS)169,0));
    if(enabled[170])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw170,(PLUGIN_CALLBACKS)170,0));
    if(enabled[171])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw171,(PLUGIN_CALLBACKS)171,0));
    if(enabled[172])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw172,(PLUGIN_CALLBACKS)172,0));
    if(enabled[173])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw173,(PLUGIN_CALLBACKS)173,0));
    if(enabled[174])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw174,(PLUGIN_CALLBACKS)174,0));
    if(enabled[175])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw175,(PLUGIN_CALLBACKS)175,0));
    if(enabled[176])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw176,(PLUGIN_CALLBACKS)176,0));
    if(enabled[177])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw177,(PLUGIN_CALLBACKS)177,0));
    if(enabled[178])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw178,(PLUGIN_CALLBACKS)178,0));
    if(enabled[179])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw179,(PLUGIN_CALLBACKS)179,0));
    if(enabled[180])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw180,(PLUGIN_CALLBACKS)180,0));
    if(enabled[181])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw181,(PLUGIN_CALLBACKS)181,0));
    if(enabled[182])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw182,(PLUGIN_CALLBACKS)182,0));
    if(enabled[183])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw183,(PLUGIN_CALLBACKS)183,0));
    if(enabled[184])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw184,(PLUGIN_CALLBACKS)184,0));
    if(enabled[185])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw185,(PLUGIN_CALLBACKS)185,0));
    if(enabled[186])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw186,(PLUGIN_CALLBACKS)186,0));
    if(enabled[188])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw188,(PLUGIN_CALLBACKS)188,0));
    if(enabled[190])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw190,(PLUGIN_CALLBACKS)190,0));
    if(enabled[191])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw191,(PLUGIN_CALLBACKS)191,0));
    if(enabled[192])p->lstHooks.push_back(PLUGIN_HOOKINFO((FARPROC*)&Raw192,(PLUGIN_CALLBACKS)192,0));
    Log("Experimental hook registration completed; see HOOKS.txt");
}
