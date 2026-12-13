// Native read-only adapters for original AutoBuy/MineControl SDK structures.
// No engine patches. Production use requires an explicitly reviewed common.dll hash.
static bool commonVerified=false;
static HMODULE commonModule=nullptr;
static void InitCommon() {
    commonModule=GetModuleHandleW(L"common.dll");
#ifdef BRIDGE_SMOKE_TEST
    commonVerified=engineVerified&&commonModule&&GetProcAddress(commonModule,"BridgeCommonMarker");
#else
    char hash[80]={};
    std::wstring path=Directory(moduleHandle)+L"..\\FLHook.NET\\COMMON_SHA256.txt";
    FILE* f=nullptr;
    if(!_wfopen_s(&f,path.c_str(),L"rt")&&f){
        if(fgets(hash,sizeof(hash),f)){
            size_t n=strcspn(hash,"\r\n \t");hash[n]=0;
            bool valid=n==64;
            for(size_t i=0;i<n;i++){if(hash[i]>='A'&&hash[i]<='F')hash[i]+=32;if(!strchr("0123456789abcdef",hash[i]))valid=false;}
            commonVerified=valid&&engineVerified&&HashMatches(commonModule,hash);
        }
        fclose(f);
    }
#endif
    Log(commonVerified?"Industry common.dll hash accepted (ABI probe required before production)":"Industry disabled: common.dll not approved");
}
template<class T> static T Common(const char* name) {
    if(!commonVerified||!commonModule)throw -2;
    FARPROC p=GetProcAddress(commonModule,name);if(!p)throw -2;
    return reinterpret_cast<T>(p);
}
template<class T> static T ReadIndustry(const void* p,unsigned offset) {
    T value={};SIZE_T got=0;
    if(!p||!ReadProcessMemory(GetCurrentProcess(),static_cast<const char*>(p)+offset,&value,sizeof(value),&got)||got!=sizeof(value))throw -2;
    return value;
}
static void* Equipment(unsigned id){return Common<void*(__cdecl*)(unsigned)>("?GetEquipment@Archetype@@YAPAUEquipment@1@I@Z")(id);}
static unsigned CurrentShip(unsigned client) {
    unsigned ship=0;
    if(!Valid(client)||Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetShip@Player@pub@@YAHABIAAI@Z")(client,ship)||!ship)throw 3;
    return ship;
}
extern "C" int __stdcall FLBridge_Industry(int op,unsigned id,unsigned other,ApiRecord* out) {
    if(!out)return -3;
    if(state!=2||GetCurrentThreadId()!=gameThread)return -1;
    ApiRecord r={};
    if(op==0){r.a=commonVerified?1u:0u;*out=r;return 0;}
    if(!commonVerified||!engineVerified)return -2;
    try{
        int code=0;
        switch(op){
        case 1:{ // ship limits; SDK Ship slots 80 and 81
            const void* p=Common<void*(__cdecl*)(unsigned)>("?GetShip@Archetype@@YAPAUShip@1@I@Z")(id);
            r.a=ReadIndustry<unsigned>(p,320);r.b=ReadIndustry<unsigned>(p,324);
            if(r.a>100000||r.b>100000)return -2;
            break;
        }
        case 2:{ // equipment volume (slot 23) and type from original FLHook
            void* p=Equipment(id);if(!p)return -2;
            r.x=ReadIndustry<float>(p,92);
            if(!std::isfinite(r.x)||r.x<0||r.x>100000)return -2;
            // Only known launchers are passed to the classifier. Gun classification
            // dereferences the projectile; reject missing projectile before calling it.
            if(other){
                unsigned projectile=ReadIndustry<unsigned>(p,152);
                if(!projectile||!Equipment(projectile))return -2;
                r.a=projectile;
#ifdef BRIDGE_SMOKE_TEST
                r.b=3; // mock missile launcher
#else
                int kind=Hook<int(__cdecl*)(void*)>(70)(p);
                if(kind<0||kind>5)return -2;r.b=(unsigned)kind;
#endif
            }
            break;
        }
        case 3:{ // actual faction and player reputation at a standard base
            if(!Valid(id)||!other)return 3;
            void* base=Common<void*(__cdecl*)(unsigned)>("?get_base@Universe@@YAPAUIBase@1@I@Z")(other);
            if(ReadIndustry<unsigned>(base,4)!=other)return -2;
            unsigned solar=ReadIndustry<unsigned>(base,40),faction=0;
            int solarRep=0,playerRep=0;if(!solar)return -2;
            code=Engine<int(__cdecl*)(unsigned,int&)>("?GetSolarRep@SpaceObj@pub@@YAHIAAH@Z")(solar,solarRep);
            if(!code)code=Engine<int(__cdecl*)(const int&,unsigned&)>("?GetAffiliation@Reputation@pub@@YAHABHAAI@Z")(solarRep,faction);
            if(!code&&faction==0xffffffffu)return -2;
            if(!code)code=Engine<int(__cdecl*)(const unsigned&,int&)>("?GetRep@Player@pub@@YAHABIAAH@Z")(id,playerRep);
            if(!code)code=Engine<int(__cdecl*)(const int&,const unsigned&,float&)>("?GetGroupFeelingsTowards@Reputation@pub@@YAHABHABIAAM@Z")(playerRep,faction,r.x);
            if(!code&&(!std::isfinite(r.x)||r.x<-1||r.x>1))return -2;
            break;
        }
        case 4:{ // server-owned position and lootable zone, never client loot/count/position
            unsigned ship=CurrentShip(id),sys=0;
            BridgeVector pos={};BridgeMatrix rot={};
            code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetSystem@Player@pub@@YAHABIAAI@Z")(id,sys);
            if(!code)code=Engine<int(__cdecl*)(unsigned,BridgeVector&,BridgeMatrix&)>("?GetLocation@SpaceObj@pub@@YAHIAAVVector@@AAVMatrix@@@Z")(ship,pos,rot);
            if(code)break;
            if(!sys||!std::isfinite(pos.x)||!std::isfinite(pos.y)||!std::isfinite(pos.z))return -2;
            void* system=Common<void*(__cdecl*)(unsigned)>("?Find@CmnAsteroid@@YAPAVCAsteroidSystem@1@I@Z")(sys);
            if(!system)break;
            auto first=Common<void*(__thiscall*)(void*)>("?FindFirst@CAsteroidSystem@CmnAsteroid@@QAEPAVCAsteroidField@2@XZ");
            auto next=Common<void*(__thiscall*)(void*)>("?FindNext@CAsteroidSystem@CmnAsteroid@@QAEPAVCAsteroidField@2@XZ");
            auto nearField=Common<bool(__thiscall*)(void*,const BridgeVector&)>("?near_field@CAsteroidField@CmnAsteroid@@QAE_NABVVector@@@Z");
            auto zoneAt=Common<const void*(__thiscall*)(void*,const BridgeVector&)>("?get_lootable_zone@CAsteroidField@CmnAsteroid@@QBEPBUIZone@Universe@@ABVVector@@@Z");
            unsigned visited=0;
            for(void* field=first(system);field&&visited++<4096;field=next(system)){
                if(!nearField(field,pos))continue;
                const void* zone=zoneAt(field,pos);if(!zone)continue;
                // IZone: 3 uints + matrix + position + 2 uints + size + 13 uints.
                // LootableZone: dynamic commodity slot 3, max count slot 7.
                unsigned zoneId=ReadIndustry<unsigned>(zone,4),zoneSystem=ReadIndustry<unsigned>(zone,8);
                const void* loot=ReadIndustry<const void*>(zone,132);
                if(!zoneId||zoneSystem!=sys||!loot)continue;
                unsigned good=ReadIndustry<unsigned>(loot,12),count=ReadIndustry<unsigned>(loot,28);
                if(!good||!count||count>100000||!Equipment(good))continue;
                bool commodity=false;
                if(Engine<int(__cdecl*)(const unsigned&,bool&)>("?IsCommodity@pub@@YAHABIAA_N@Z")(good,commodity)||!commodity)continue;
                r.a=zoneId;r.b=good;r.c=count;r.d=sys;break;
            }
            break;
        }
        case 5:{
            if(!Valid(id))return 3;int rep=0;
            code=Engine<int(__cdecl*)(const unsigned&,int&)>("?GetRep@Player@pub@@YAHABIAAH@Z")(id,rep);
            if(!code)code=Engine<int(__cdecl*)(const int&,unsigned&)>("?GetAffiliation@Reputation@pub@@YAHABHAAI@Z")(rep,r.a);
            break;
        }
        default:return -2;
        }
        if(code)return code;*out=r;return 0;
    }catch(int code){return code;}catch(...){Log("Industry native exception");return -5;}
}

extern "C" int __stdcall FLBridge_MineAward(unsigned client,unsigned good,unsigned count){
    if(state!=2||!commonVerified||GetCurrentThreadId()!=gameThread||!inEvent||!count||count>100000)return -3;
    try{
        CurrentShip(client);
        unsigned base=0;bool commodity=false;float hold=0;
        int code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetBase@Player@pub@@YAHABIAAI@Z")(client,base);
        if(code||base)return -3;
        code=Engine<int(__cdecl*)(const unsigned&,bool&)>("?IsCommodity@pub@@YAHABIAA_N@Z")(good,commodity);
        if(code||!commodity)return -3;
        float volume=ReadIndustry<float>(Equipment(good),92);
        code=Engine<int(__cdecl*)(const unsigned&,float&)>("?GetRemainingHoldSize@Player@pub@@YAHABIAAM@Z")(client,hold);
        if(code||!std::isfinite(volume)||volume<0||!std::isfinite(hold)||hold<0||double(volume)*count>hold+0.00001)return -3;
        return Engine<int(__cdecl*)(const unsigned&,const unsigned&,unsigned,float,bool)>("?AddCargo@Player@pub@@YAHABI0IM_N@Z")(client,good,count,1.0f,false);
    }catch(int code){return code;}catch(...){return -5;}
}
