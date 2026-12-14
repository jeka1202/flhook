// Included after the native host globals. Export ordinals were checked against
// the exact archived FLHook.dll (SHA256 gate runs before any calls).
static HMODULE hookModule=nullptr;
static bool engineVerified=false;
template<class T> static T Hook(unsigned ordinal) {
    FARPROC f=nullptr;
#ifdef BRIDGE_SMOKE_TEST
    typedef FARPROC (__cdecl *Resolver)(unsigned);
    auto resolve=reinterpret_cast<Resolver>(GetProcAddress(hookModule,"BridgeSmokeResolve"));
    if(resolve) f=resolve(ordinal);
#else
    if(hookModule) f=GetProcAddress(hookModule,MAKEINTRESOURCEA(ordinal));
#endif
    if(!f) throw -2;
    return reinterpret_cast<T>(f);
}
template<class T> static T Engine(const char* name) {
    HMODULE h=GetModuleHandleW(L"server.dll");
    if(!engineVerified || !h) throw -2;
    FARPROC f=GetProcAddress(h,name);
    if(!f) throw -2;
    return reinterpret_cast<T>(f);
}
typedef const std::wstring& WS;
typedef int (__cdecl *OneText)(WS);
typedef int (__cdecl *TextInt)(WS,int);
typedef int (__cdecl *TwoText)(WS,WS);
typedef int (__cdecl *TextBool)(WS,bool);
static bool Valid(unsigned id) {
    return id>=1 && id<=249 && Hook<bool(__cdecl*)(unsigned)>(86)(id);
}
static std::wstring IdText(unsigned id) {
    if(!Valid(id)) throw 3;
    return L"id "+std::to_wstring(id);
}
static void PlayerRecord(ApiRecord& r,const HookPlayerInfo& p) {
    r.a=p.id;r.b=p.systemId;r.c=p.ship;
    RecordText(r.name,p.name);RecordText(r.system,p.system);RecordText(r.base,p.base);
}
extern "C" int __stdcall FLBridge_Api(int op,unsigned id,const wchar_t* argument,int value,
        unsigned item,float factor,ApiRecord* out,unsigned capacity,unsigned* used) {
    if(!used || !out || capacity<1 || capacity>4096) return -3;
    *used=0;
    if(state!=2 || GetCurrentThreadId()!=gameThread) return -1;
    if(argument && wcsnlen_s(argument,4097)>4096) return -3;
    try {
        std::wstring arg=argument?argument:L"";
        ApiRecord r={};int code=0;
        switch(op) {
        case ApiEquipAvailable: {
            HMODULE module=GetModuleHandleW(L"server.dll");
            r.a=engineVerified&&module&&GetProcAddress(module,"Server")&&GetProcAddress(module,"?ActivateEquip@IServerImpl@@UAEXIABUXActivateEquip@@@Z")?1:0;break;
        }
        case ApiEquipActivate: {
            if(!Valid(id)||item<1||item>65535||value<0||value>1||!engineVerified)return -3;
            unsigned ship=0,base=0;
            code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetShip@Player@pub@@YAHABIAAI@Z")(id,ship);
            if(code||!ship)return -3;
            code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetBase@Player@pub@@YAHABIAAI@Z")(id,base);
            if(code||base)return -3;
            std::list<HookCargo> cargo;int hold=0;
            code=Hook<int(__cdecl*)(WS,std::list<HookCargo>&,int&)>(46)(IdText(id),cargo,hold);
            if(code)return code;
            bool mounted=false;for(const auto& c:cargo)if(c.slot==item&&c.mounted&&c.count>0&&!c.mission)mounted=true;
            if(!mounted)return -3;
            struct Activate {unsigned ship;unsigned short slot;bool on;};
            static_assert(sizeof(Activate)==8&&offsetof(Activate,on)==6,"XActivateEquip layout");
            Activate a={ship,(unsigned short)item,value!=0};
            void* server=reinterpret_cast<void*>(GetProcAddress(GetModuleHandleW(L"server.dll"),"Server"));
            if(!server)return -2;
            Engine<void(__thiscall*)(void*,unsigned,const Activate&)>("?ActivateEquip@IServerImpl@@UAEXIABUXActivateEquip@@@Z")(server,id,a);
            break;
        }
        case ApiConnection: {
            if(!Valid(id))return 3;
            // DPN_CONNECTION_INFO, 23 DWORDs: size, latency, throughput, peak,
            // bytes/packets guaranteed, bytes/packets non-guaranteed,
            // bytes/packets retried, bytes/packets dropped, etc.
            DWORD ci[23]={};ci[0]=sizeof(ci);
            code=Hook<int(__cdecl*)(unsigned,DWORD*)>(68)(id,ci);
            if(!code){
                r.a=ci[1];r.b=ci[5];r.c=ci[7];r.d=ci[9];memcpy(&r.number,&ci[11],4);
            }
            break;
        }
        case ApiPlayerIP: {
            if(!Valid(id))return 3;
            std::wstring ip;Hook<void(__cdecl*)(unsigned,std::wstring&)>(75)(id,ip);
            RecordText(r.name,ip);break;
        }
        case ApiPlayer: {
            HookPlayerInfo p={};
            code=Hook<int(__cdecl*)(WS,HookPlayerInfo&,bool)>(76)(IdText(id),p,false);
            if(!code) PlayerRecord(r,p);break;
        }
        case ApiPlayers: {
            auto players=Hook<std::list<HookPlayerInfo>(__cdecl*)()>(78)();
            if(players.size()>capacity) return -4;
            for(const auto& p:players) {ApiRecord v={};PlayerRecord(v,p);out[(*used)++]=v;}
            return 0;
        }
        case ApiCash: code=Hook<int(__cdecl*)(WS,int&)>(62)(IdText(id),r.number);break;
        case ApiAddCash: code=Hook<TextInt>(33)(IdText(id),value);break;
        case ApiSend:
            if(!Valid(id)) return 3;
            code=Hook<int(__cdecl*)(unsigned,WS)>(94)(id,arg);break;
        case ApiBroadcast: code=Hook<OneText>(97)(arg);break;
        case ApiSystemMessage: {
            if(!Valid(id)) return 3;
            auto system=Hook<std::wstring(__cdecl*)(unsigned)>(77)(id);
            code=Hook<TwoText>(96)(system,arg);break;
        }
        case ApiCargo: {
            std::list<HookCargo> cargo;int hold=0;
            code=Hook<int(__cdecl*)(WS,std::list<HookCargo>&,int&)>(46)(IdText(id),cargo,hold);
            if(code) return code;
            if(cargo.size()+1>capacity) return -4;
            r.number=hold;out[(*used)++]=r;
            for(const auto& c:cargo) {
                ApiRecord v={};v.a=c.slot;v.b=c.arch;v.c=(c.mission?1u:0u)|(c.mounted?2u:0u);
                v.number=c.count;v.x=c.status;out[(*used)++]=v;
            }
            return 0;
        }
        case ApiAddCargo:
            if(value<=0) return -3;
            code=Hook<int(__cdecl*)(WS,unsigned,int,bool)>(32)(IdText(id),item,value,factor!=0);break;
        case ApiRemoveCargo:
            if(value<=0) return -3;
            code=Hook<int(__cdecl*)(WS,unsigned,int)>(99)(IdText(id),item,value);break;
        case ApiRep: code=Hook<int(__cdecl*)(WS,WS,float&)>(79)(IdText(id),arg,r.x);break;
        case ApiSetRep:
            if(!std::isfinite(factor)||factor<-1||factor>1) return -3;
            code=Hook<int(__cdecl*)(WS,WS,float)>(107)(IdText(id),arg,factor);break;
        case ApiSave: code=Hook<OneText>(105)(IdText(id));break;
        case ApiKick: code=Hook<OneText>(87)(IdText(id));break;
        case ApiKickReason: code=Hook<TwoText>(89)(IdText(id),arg);break;
        case ApiBan: code=Hook<TextBool>(42)(IdText(id),value!=0);break;
        case ApiKill: code=Hook<OneText>(90)(IdText(id));break;
        case ApiBeam: code=Hook<TwoText>(43)(IdText(id),arg);break;
        case ApiGroup: {
            std::list<HookGroupMember> members;
            code=Hook<int(__cdecl*)(WS,std::list<HookGroupMember>&)>(72)(IdText(id),members);
            if(code) return code;
            if(members.size()>capacity) return -4;
            for(const auto& m:members){ApiRecord v={};v.a=m.id;RecordText(v.name,m.name);out[(*used)++]=v;}
            return 0;
        }
        case ApiEngineState: if(!Valid(id)) return 3;r.number=Hook<int(__cdecl*)(unsigned)>(69)(id);break;
        case ApiReserved: {
            bool b=false;code=Hook<int(__cdecl*)(WS,bool&)>(80)(IdText(id),b);r.number=b?1:0;break;
        }
        case ApiSetReserved: code=Hook<TextBool>(108)(IdText(id),value!=0);break;
        case ApiBaseNickname: RecordText(r.name,Hook<std::wstring(__cdecl*)(unsigned)>(60)(id));break;
        case ApiSystemNickname: RecordText(r.name,Hook<std::wstring(__cdecl*)(unsigned)>(81)(id));break;
        case ApiClientByShip: r.a=Hook<unsigned(__cdecl*)(unsigned)>(64)(id);break;
        case ApiClientByName: r.a=Hook<unsigned(__cdecl*)(WS)>(66)(arg);break;
        case ApiNPCSpawn: code=Hook<int(__cdecl*)(bool)>(44)(value!=0);break;
        case ApiStats:
            r.a=*Hook<const unsigned*>(178);r.b=*Hook<const unsigned*>(179);r.c=*Hook<const bool*>(174)?1:0;break;
        case ApiBaseHealth: code=Hook<int(__cdecl*)(WS,float&,float&)>(61)(arg,r.x,r.y);break;
        case ApiPosition: {
            BridgeVector pos={};BridgeMatrix rot={};
            code=Engine<int(__cdecl*)(unsigned,BridgeVector&,BridgeMatrix&)>("?GetLocation@SpaceObj@pub@@YAHIAAVVector@@AAVMatrix@@@Z")(id,pos,rot);
            r.x=pos.x;r.y=pos.y;r.z=pos.z;break;
        }
        case ApiHealth: code=Engine<int(__cdecl*)(const unsigned&,float&,float&)>("?GetHealth@SpaceObj@pub@@YAHABIAAM1@Z")(id,r.x,r.y);break;
        case ApiShield: {
            bool up=false;code=Engine<int(__cdecl*)(const unsigned&,float&,float&,bool&)>("?GetShieldHealth@SpaceObj@pub@@YAHABIAAM1AA_N@Z")(id,r.x,r.y,up);r.a=up?1:0;break;
        }
        case ApiTarget: code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetTarget@SpaceObj@pub@@YAHABIAAI@Z")(id,r.a);break;
        case ApiMotion: {
            BridgeVector a={},b={};
            code=Engine<int(__cdecl*)(unsigned,BridgeVector&,BridgeVector&)>("?GetMotion@SpaceObj@pub@@YAHIAAVVector@@0@Z")(id,a,b);
            r.x=a.x;r.y=a.y;r.z=a.z;break;
        }
        case ApiRelativeHealth:
            if(!std::isfinite(factor)||factor<0||factor>1||!id) return -3;
            code=Engine<int(__cdecl*)(const unsigned&,float)>("?SetRelativeHealth@SpaceObj@pub@@YAHABIM@Z")(id,factor);break;
        case ApiPlayerIds:
            if(!Valid(id)) return 3;
            code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetBase@Player@pub@@YAHABIAAI@Z")(id,r.a);
            if(!code) code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetSystem@Player@pub@@YAHABIAAI@Z")(id,r.b);
            if(!code) code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetShip@Player@pub@@YAHABIAAI@Z")(id,r.c);
            break;
        case ApiRemainingHold:
            if(!Valid(id)) return 3;
            code=Engine<int(__cdecl*)(const unsigned&,float&)>("?GetRemainingHoldSize@Player@pub@@YAHABIAAM@Z")(id,r.x);break;
        case ApiXmlMessage:
            if(!Valid(id)) return 3;
            code=Hook<int(__cdecl*)(unsigned,WS)>(50)(id,arg);break;
        case ApiResetRep: code=Hook<OneText>(102)(IdText(id));break;
        case ApiCharacterMenu: if(!Valid(id))return 3;r.number=Hook<bool(__cdecl*)(unsigned)>(85)(id);break;
        default:return -2;
        }
        if(code) return code;
        out[0]=r;*used=1;return 0;
    } catch(int error) {return error;} catch(...) {Log("Native API C++ exception");return -5;}
}
