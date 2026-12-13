// Direct calls only into SHA256-pinned server.dll; exports verified against the binary.
// No engine-owned memory or STL objects cross this new C ABI.
enum ExtendedOp {ExtPlayerRank=1,
ExtPlayerKills=2,
ExtPlayerMissionSuccesses=3,
ExtPlayerMissionFailures=4,
ExtPlayerMoneyToNextRank=5,
ExtPlayerAssetValue=6,
ExtPlayerCharacterLocation=7,
ExtPlayerArchetypeId=8,
ExtPlayerRelativeHealth=9,
ExtPlayerReputationId=10,
ExtPlayerGroupSize=11,
ExtShipArchetypeId=12,
ExtShipType=13,
ExtShipSystemId=14,
ExtShipMass=15,
ExtShipRelativeHealth=16,
ExtShipReputationId=17,
ExtShipCargoSpaceOccupied=18,
ExtShipDockingTarget=19,
ExtShipGoodId=20,
ExtShipVoiceId=21,
ExtShipBehaviorId=22,
ExtShipStateGraphId=23,
ExtArchetypesFullHealth=24,
ExtArchetypesCargoHoldSize=25,
ExtArchetypesMaxHitPoints=26,
ExtArchetypesShipNameIds=27,
ExtUniverseNavMapScale=28,
ExtUniverseSystemNameIds=29,
ExtPlayerSetRank=30,
ExtPlayerSetKills=31,
ExtPlayerSetMissionSuccesses=32,
ExtPlayerSetMissionFailures=33,
ExtPlayerForceLand=34,
ExtPlayerMarkObject=35,
ExtPlayerSendNNMessage=36,
ExtPlayerPlaySound=37,
ExtPlayerCancelMusic=38,
ExtPlayerLeaveGroup=39,
ExtPlayerRewardGroup=40,
ExtShipDrainShields=41,
ExtShipMoveTo=42,
ExtShipSetInvincible=43,
ExtShipRequestDock=44,
ExtShipDestroy=45,
ExtShipForceTarget=46,
ExtShipRemoveForcedTarget=47,
ExtShipEnableManeuver=48,
ExtShipEnableAllManeuvers=49,
ExtShipLockManeuvers=50,
ExtResolveNickname=51,
ExtResolveSystem=52,
ExtResolveBase=53,
ExtResolveShip=54,
ExtResolveEquipment=55,
ExtResolveGood=56,
ExtResolveLoadout=57,
ExtFindObject=58,
ExtNextSystem=59,
ExtNextBase=60,
ExtFromGood=61,ExtIsCommodity=62,ExtMarketPrice=63,ExtReputationGroup=64};
extern "C" int __stdcall FLBridge_Extended(int op,unsigned id,unsigned other,int value,
    float x,float y,float z,const wchar_t* text,ApiRecord* out) {
    if(!out)return -3;
    if(state!=2||GetCurrentThreadId()!=gameThread)return -1;
    if(!engineVerified)return -2;
    if(!text||wcsnlen_s(text,256)>=256)return -3;
    std::string nick;
    for(const wchar_t* p=text;*p;++p){if(*p>127)return -3;nick.push_back((char)*p);}
    try {
        ApiRecord r={};int code=0;
        switch(op){
        case ExtPlayerRank: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(const unsigned&,int&)>("?GetRank@Player@pub@@YAHABIAAH@Z")(id,r.number);break;}
        case ExtPlayerKills: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(const unsigned&,int&)>("?GetNumKills@Player@pub@@YAHABIAAH@Z")(id,r.number);break;}
        case ExtPlayerMissionSuccesses: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(const unsigned&,int&)>("?GetNumMissionSuccesses@Player@pub@@YAHABIAAH@Z")(id,r.number);break;}
        case ExtPlayerMissionFailures: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(const unsigned&,int&)>("?GetNumMissionFailures@Player@pub@@YAHABIAAH@Z")(id,r.number);break;}
        case ExtPlayerMoneyToNextRank: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(const unsigned&,int&)>("?GetMoneyNeededToNextRank@Player@pub@@YAHABIAAH@Z")(id,r.number);break;}
        case ExtPlayerAssetValue: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(const unsigned&,float&)>("?GetAssetValue@Player@pub@@YAHABIAAM@Z")(id,r.x);break;}
        case ExtPlayerCharacterLocation: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetLocation@Player@pub@@YAHABIAAI@Z")(id,r.a);break;}
        case ExtPlayerArchetypeId: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetShipID@Player@pub@@YAHABIAAI@Z")(id,r.a);break;}
        case ExtPlayerRelativeHealth: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(const unsigned&,float&)>("?GetRelativeHealth@Player@pub@@YAHABIAAM@Z")(id,r.x);break;}
        case ExtPlayerReputationId: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(const unsigned&,int&)>("?GetRep@Player@pub@@YAHABIAAH@Z")(id,r.number);break;}
        case ExtPlayerGroupSize: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(unsigned,unsigned&)>("?GetGroupSize@Player@pub@@YAHIAAI@Z")(id,r.a);break;}
        case ExtShipArchetypeId: {
            if(!id)return -3;
            unsigned client=Hook<unsigned(__cdecl*)(unsigned)>(64)(id);
            if(client>=1&&client<=249&&Valid(client)) {
                unsigned current=0;
                int status=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetShip@Player@pub@@YAHABIAAI@Z")(client,current);
                // HkGetClientIDByShip may also match iShipOld. Require current ship.
                if(!status&&current==id) {
                    code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetShipID@Player@pub@@YAHABIAAI@Z")(client,r.a);
                    if(!code&&!r.a)code=-2;
                    break;
                }
            }
            // On the pinned server.dll, GetArchetypeID is Good2Arch, not an object query.
            unsigned good=0;
            code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetGoodID@SpaceObj@pub@@YAHABIAAI@Z")(id,good);
            if(!code&&good)code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetArchetypeID@SpaceObj@pub@@YAHABIAAI@Z")(good,r.a);
            else if(!code)code=-2;
            if(!code&&!r.a)code=-2;
            break;
        }
        case ExtIsCommodity: {
            if(!id)return -3;
            bool value=false;
            code=Engine<int(__cdecl*)(const unsigned&,bool&)>("?IsCommodity@pub@@YAHABIAA_N@Z")(id,value);
            r.a=value?1u:0u;break;
        }
        case ExtMarketPrice: {
            if(!id||!other)return -3;
            code=Engine<int(__cdecl*)(unsigned,unsigned,float&)>("?GetPrice@Market@pub@@YAHIIAAM@Z")(id,other,r.x);
            if(!code&&(!std::isfinite(r.x)||r.x<0))return -2;
            break;
        }
        case ExtFromGood: {
            if(!id)return -3;
            code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetArchetypeID@SpaceObj@pub@@YAHABIAAI@Z")(id,r.a);
            if(!code&&!r.a)code=-2;
            break;
        }
        case ExtShipType: {if(!id)return -3;code=Engine<int(__cdecl*)(unsigned,unsigned&)>("?GetType@SpaceObj@pub@@YAHIAAI@Z")(id,r.a);break;}
        case ExtShipSystemId: {if(!id)return -3;code=Engine<int(__cdecl*)(unsigned,unsigned&)>("?GetSystem@SpaceObj@pub@@YAHIAAI@Z")(id,r.a);break;}
        case ExtShipMass: {if(!id)return -3;code=Engine<int(__cdecl*)(const unsigned&,float&)>("?GetMass@SpaceObj@pub@@YAHABIAAM@Z")(id,r.x);break;}
        case ExtShipRelativeHealth: {if(!id)return -3;code=Engine<int(__cdecl*)(const unsigned&,float&)>("?GetRelativeHealth@SpaceObj@pub@@YAHABIAAM@Z")(id,r.x);break;}
        case ExtShipReputationId: {if(!id)return -3;code=Engine<int(__cdecl*)(unsigned,int&)>("?GetRep@SpaceObj@pub@@YAHIAAH@Z")(id,r.number);break;}
        case ExtShipCargoSpaceOccupied: {if(!id)return -3;code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetCargoSpaceOccupied@SpaceObj@pub@@YAHABIAAI@Z")(id,r.a);break;}
        case ExtShipDockingTarget: {if(!id)return -3;code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetDockingTarget@SpaceObj@pub@@YAHABIAAI@Z")(id,r.a);break;}
        case ExtShipGoodId: {if(!id)return -3;code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetGoodID@SpaceObj@pub@@YAHABIAAI@Z")(id,r.a);break;}
        case ExtShipVoiceId: {if(!id)return -3;code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetVoiceID@SpaceObj@pub@@YAHABIAAI@Z")(id,r.a);break;}
        case ExtShipBehaviorId: {if(!id)return -3;r.number=Engine<int(__cdecl*)(unsigned)>("?get_behavior_id@AI@pub@@YAHI@Z")(id);break;}
        case ExtShipStateGraphId: {if(!id)return -3;r.number=Engine<int(__cdecl*)(unsigned)>("?get_state_graph_id@AI@pub@@YAHI@Z")(id);break;}
        case ExtArchetypesFullHealth: {code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetFullHealth@pub@@YAHABIAAI@Z")(id,r.a);break;}
        case ExtArchetypesCargoHoldSize: {code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetCargoHoldSize@pub@@YAHABIAAI@Z")(id,r.a);break;}
        case ExtArchetypesMaxHitPoints: {code=Engine<int(__cdecl*)(const unsigned&,int&)>("?GetMaxHitPoints@pub@@YAHABIAAH@Z")(id,r.number);break;}
        case ExtArchetypesShipNameIds: {code=Engine<int(__cdecl*)(const unsigned&,unsigned&)>("?GetShipArchSTRID@pub@@YAHABIAAI@Z")(id,r.a);break;}
        case ExtUniverseNavMapScale: {code=Engine<int(__cdecl*)(unsigned,float&)>("?GetNavMapScale@pub@@YAHIAAM@Z")(id,r.x);break;}
        case ExtUniverseSystemNameIds: {code=Engine<int(__cdecl*)(unsigned,unsigned&)>("?GetName@System@pub@@YAHIAAI@Z")(id,r.a);break;}
        case ExtPlayerSetRank: {if(!Valid(id))return 3;if(value<0)return -3;code=Engine<int(__cdecl*)(unsigned,int)>("?SetRank@Player@pub@@YAHIH@Z")(id,value);break;}
        case ExtPlayerSetKills: {if(!Valid(id))return 3;if(value<0)return -3;code=Engine<int(__cdecl*)(const unsigned&,int)>("?SetNumKills@Player@pub@@YAHABIH@Z")(id,value);break;}
        case ExtPlayerSetMissionSuccesses: {if(!Valid(id))return 3;if(value<0)return -3;code=Engine<int(__cdecl*)(const unsigned&,int)>("?SetNumMissionSuccesses@Player@pub@@YAHABIH@Z")(id,value);break;}
        case ExtPlayerSetMissionFailures: {if(!Valid(id))return 3;if(value<0)return -3;code=Engine<int(__cdecl*)(const unsigned&,int)>("?SetNumMissionFailures@Player@pub@@YAHABIH@Z")(id,value);break;}
        case ExtPlayerForceLand: {if(!Valid(id))return 3;if(!other)return -3;code=Engine<int(__cdecl*)(unsigned,unsigned)>("?ForceLand@Player@pub@@YAHII@Z")(id,other);break;}
        case ExtPlayerMarkObject: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(unsigned,unsigned,int)>("?MarkObj@Player@pub@@YAHIIH@Z")(id,other,value);break;}
        case ExtPlayerSendNNMessage: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(unsigned,unsigned)>("?SendNNMessage@Player@pub@@YAHII@Z")(id,other);break;}
        case ExtPlayerPlaySound: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(unsigned,unsigned)>("?PlaySoundEffect@Audio@pub@@YAHII@Z")(id,other);break;}
        case ExtPlayerCancelMusic: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(unsigned)>("?CancelMusic@Audio@pub@@YAHI@Z")(id);break;}
        case ExtPlayerLeaveGroup: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(unsigned)>("?RemoveFromGroup@Player@pub@@YAHI@Z")(id);break;}
        case ExtPlayerRewardGroup: {if(!Valid(id))return 3;code=Engine<int(__cdecl*)(unsigned,int)>("?RewardGroup@Player@pub@@YAHIH@Z")(id,value);break;}
        case ExtShipDrainShields: {if(!id)return -3;code=Engine<int(__cdecl*)(unsigned)>("?DrainShields@SpaceObj@pub@@YAHI@Z")(id);break;}
        case ExtShipMoveTo: {if(!id)return -3;if(!std::isfinite(x)||!std::isfinite(y)||!std::isfinite(z))return -3;
         unsigned sys=0;BridgeVector pos={x,y,z},old={};BridgeMatrix rot={};
         code=Engine<int(__cdecl*)(unsigned,unsigned&)>("?GetSystem@SpaceObj@pub@@YAHIAAI@Z")(id,sys);
         if(!code)code=Engine<int(__cdecl*)(unsigned,BridgeVector&,BridgeMatrix&)>("?GetLocation@SpaceObj@pub@@YAHIAAVVector@@AAVMatrix@@@Z")(id,old,rot);
         if(!code&&sys)code=Engine<int(__cdecl*)(const unsigned&,const unsigned&,const BridgeVector&,const BridgeMatrix&)>("?Relocate@SpaceObj@pub@@YAHABI0ABVVector@@ABVMatrix@@@Z")(id,sys,pos,rot);
         else if(!code)code=-3;break;}
        case ExtShipSetInvincible: {if(!id)return -3;if(!std::isfinite(x)||x<0||x>1)return -3;code=Engine<int(__cdecl*)(unsigned,bool,bool,float)>("?SetInvincible@SpaceObj@pub@@YAHI_N0M@Z")(id,value!=0,other!=0,x);break;}
        case ExtShipRequestDock: {if(!id)return -3;if(!other)return -3;code=Engine<int(__cdecl*)(const unsigned&,const unsigned&)>("?DockRequest@SpaceObj@pub@@YAHABI0@Z")(id,other);break;}
        case ExtShipDestroy: {if(!id)return -3;// Never destroy a player-owned ship via this method. Player.Kill is explicit.
         if(Hook<unsigned(__cdecl*)(unsigned)>(64)(id)!=0)return -3;
         code=Engine<int(__cdecl*)(unsigned,int)>("?Destroy@SpaceObj@pub@@YAHIW4DestroyType@@@Z")(id,value?1:0);break;}
        case ExtShipForceTarget: {if(!id)return -3;if(!other)return -3;code=Engine<int(__cdecl*)(unsigned,unsigned)>("?submit_forced_target@AI@pub@@YAHII@Z")(id,other);break;}
        case ExtShipRemoveForcedTarget: {if(!id)return -3;code=Engine<int(__cdecl*)(unsigned,unsigned)>("?remove_forced_target@AI@pub@@YAHII@Z")(id,other);break;}
        case ExtShipEnableManeuver: {if(!id)return -3;if(!Engine<bool(__cdecl*)(unsigned,int,bool)>("?enable_maneuver@AI@pub@@YA_NIH_N@Z")(id,value,other!=0))return -6;break;}
        case ExtShipEnableAllManeuvers: {if(!id)return -3;if(!Engine<bool(__cdecl*)(unsigned)>("?enable_all_maneuvers@AI@pub@@YA_NI@Z")(id))return -6;break;}
        case ExtShipLockManeuvers: {if(!id)return -3;if(!Engine<bool(__cdecl*)(unsigned,bool)>("?lock_maneuvers@AI@pub@@YA_NI_N@Z")(id,value!=0))return -6;break;}
        case ExtResolveNickname:{r.a=Engine<unsigned(__cdecl*)(const char*)>("?GetNicknameId@pub@@YAIPBD@Z")(nick.c_str());break;}
        case ExtResolveSystem:{code=Engine<int(__cdecl*)(unsigned&,const char*)>("?GetSystemID@pub@@YAHAAIPBD@Z")(r.a,nick.c_str());break;}
        case ExtResolveBase:{code=Engine<int(__cdecl*)(unsigned&,const char*)>("?GetBaseID@pub@@YAHAAIPBD@Z")(r.a,nick.c_str());break;}
        case ExtResolveShip:{code=Engine<int(__cdecl*)(unsigned&,const char*)>("?GetShipID@pub@@YAHAAIPBD@Z")(r.a,nick.c_str());break;}
        case ExtResolveEquipment:{code=Engine<int(__cdecl*)(unsigned&,const char*)>("?GetEquipmentID@pub@@YAHAAIPBD@Z")(r.a,nick.c_str());break;}
        case ExtReputationGroup:{code=Engine<int(__cdecl*)(unsigned&,const char*)>("?GetReputationGroup@Reputation@pub@@YAHAAIPBD@Z")(r.a,nick.c_str());break;}
        case ExtResolveGood:{code=Engine<int(__cdecl*)(unsigned&,const char*)>("?GetGoodID@pub@@YAHAAIPBD@Z")(r.a,nick.c_str());break;}
        case ExtResolveLoadout:{code=Engine<int(__cdecl*)(unsigned&,const char*)>("?GetLoadoutID@pub@@YAHAAIPBD@Z")(r.a,nick.c_str());break;}
        case ExtFindObject:{code=Engine<int(__cdecl*)(const unsigned&,const char*,unsigned&)>("?Find@System@pub@@YAHABIPBDAAI@Z")(id,nick.c_str(),r.a);break;}
        case ExtNextSystem:{r.a=id;if(!Engine<bool(__cdecl*)(unsigned&)>("?NextSystemID@pub@@YA_NAAI@Z")(r.a))r.a=0;break;}
        case ExtNextBase:{r.a=id;if(!Engine<bool(__cdecl*)(unsigned&)>("?NextBaseID@pub@@YA_NAAI@Z")(r.a))r.a=0;break;}
        default:return -2;
        }
        if(code)return code;
        *out=r;return 0;
    }catch(int e){return e;}catch(...){Log("Extended API C++ exception");return -5;}
}
