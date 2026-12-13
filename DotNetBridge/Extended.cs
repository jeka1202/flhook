using System;
using System.Runtime.InteropServices;
namespace FLHook.NET {
    internal enum Ext {PlayerRank=1,
PlayerKills=2,
PlayerMissionSuccesses=3,
PlayerMissionFailures=4,
PlayerMoneyToNextRank=5,
PlayerAssetValue=6,
PlayerCharacterLocation=7,
PlayerArchetypeId=8,
PlayerRelativeHealth=9,
PlayerReputationId=10,
PlayerGroupSize=11,
ShipArchetypeId=12,
ShipType=13,
ShipSystemId=14,
ShipMass=15,
ShipRelativeHealth=16,
ShipReputationId=17,
ShipCargoSpaceOccupied=18,
ShipDockingTarget=19,
ShipGoodId=20,
ShipVoiceId=21,
ShipBehaviorId=22,
ShipStateGraphId=23,
ArchetypesFullHealth=24,
ArchetypesCargoHoldSize=25,
ArchetypesMaxHitPoints=26,
ArchetypesShipNameIds=27,
UniverseNavMapScale=28,
UniverseSystemNameIds=29,
PlayerSetRank=30,
PlayerSetKills=31,
PlayerSetMissionSuccesses=32,
PlayerSetMissionFailures=33,
PlayerForceLand=34,
PlayerMarkObject=35,
PlayerSendNNMessage=36,
PlayerPlaySound=37,
PlayerCancelMusic=38,
PlayerLeaveGroup=39,
PlayerRewardGroup=40,
ShipDrainShields=41,
ShipMoveTo=42,
ShipSetInvincible=43,
ShipRequestDock=44,
ShipDestroy=45,
ShipForceTarget=46,
ShipRemoveForcedTarget=47,
ShipEnableManeuver=48,
ShipEnableAllManeuvers=49,
ShipLockManeuvers=50,
ResolveNickname=51,
ResolveSystem=52,
ResolveBase=53,
ResolveShip=54,
ResolveEquipment=55,
ResolveGood=56,
ResolveLoadout=57,
FindObject=58,
NextSystem=59,
NextBase=60,
FromGood=61,IsCommodity=62,MarketPrice=63,ReputationGroup=64}
    internal static class Extended {
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_Extended",CharSet=CharSet.Unicode,ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int Invoke(int op,uint id,uint other,int value,float x,float y,float z,string text,IntPtr output);
        internal static Record Call(Ext op,uint id=0,uint other=0,int value=0,float x=0,float y=0,float z=0,string text="") {
            if(text==null||text.Length>=256||text.IndexOf('\0')>=0)throw new ArgumentException("Invalid text");
            IntPtr ptr=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Record)));
            try{int code=Invoke((int)op,id,other,value,x,y,z,text,ptr);
                if(code!=0)throw new GameApiException(code,op.ToString());
                return (Record)Marshal.PtrToStructure(ptr,typeof(Record));
            }finally{Marshal.FreeHGlobal(ptr);}
        }
    }
    public sealed partial class Player {
        public int Rank {get{return Extended.Call(Ext.PlayerRank,Id).Number;}}
        public int Kills {get{return Extended.Call(Ext.PlayerKills,Id).Number;}}
        public int MissionSuccesses {get{return Extended.Call(Ext.PlayerMissionSuccesses,Id).Number;}}
        public int MissionFailures {get{return Extended.Call(Ext.PlayerMissionFailures,Id).Number;}}
        public int MoneyToNextRank {get{return Extended.Call(Ext.PlayerMoneyToNextRank,Id).Number;}}
        public float AssetValue {get{return Extended.Call(Ext.PlayerAssetValue,Id).X;}}
        public uint CharacterLocation {get{return Extended.Call(Ext.PlayerCharacterLocation,Id).A;}}
        public uint ArchetypeId {get{return Extended.Call(Ext.PlayerArchetypeId,Id).A;}}
        public float RelativeHealth {get{return Extended.Call(Ext.PlayerRelativeHealth,Id).X;}}
        public int ReputationId {get{return Extended.Call(Ext.PlayerReputationId,Id).Number;}}
        public uint GroupSize {get{return Extended.Call(Ext.PlayerGroupSize,Id).A;}}
        public void SetRank(int rank){Extended.Call(Ext.PlayerSetRank,Id,value:rank);}
        public void SetKills(int count){Extended.Call(Ext.PlayerSetKills,Id,value:count);}
        public void SetMissionSuccesses(int count){Extended.Call(Ext.PlayerSetMissionSuccesses,Id,value:count);}
        public void SetMissionFailures(int count){Extended.Call(Ext.PlayerSetMissionFailures,Id,value:count);}
        public void ForceLand(uint baseId){Extended.Call(Ext.PlayerForceLand,Id,other:baseId);}
        public void MarkObject(uint objectId,bool marked=true){Extended.Call(Ext.PlayerMarkObject,Id,other:objectId,value:marked?1:0);}
        public void SendNNMessage(uint messageId){Extended.Call(Ext.PlayerSendNNMessage,Id,other:messageId);}
        public void PlaySound(uint soundId){Extended.Call(Ext.PlayerPlaySound,Id,other:soundId);}
        public void CancelMusic(){Extended.Call(Ext.PlayerCancelMusic,Id);}
        public void LeaveGroup(){Extended.Call(Ext.PlayerLeaveGroup,Id);}
        public void RewardGroup(int amount){Extended.Call(Ext.PlayerRewardGroup,Id,value:amount);}
    }
    public sealed partial class Ship {
        public uint ArchetypeId {get{return Extended.Call(Ext.ShipArchetypeId,Id).A;}}
        public uint Type {get{return Extended.Call(Ext.ShipType,Id).A;}}
        public uint SystemId {get{return Extended.Call(Ext.ShipSystemId,Id).A;}}
        public float Mass {get{return Extended.Call(Ext.ShipMass,Id).X;}}
        public float RelativeHealth {get{return Extended.Call(Ext.ShipRelativeHealth,Id).X;}}
        public int ReputationId {get{return Extended.Call(Ext.ShipReputationId,Id).Number;}}
        public uint CargoSpaceOccupied {get{return Extended.Call(Ext.ShipCargoSpaceOccupied,Id).A;}}
        public uint DockingTarget {get{return Extended.Call(Ext.ShipDockingTarget,Id).A;}}
        public uint GoodId {get{return Extended.Call(Ext.ShipGoodId,Id).A;}}
        public uint VoiceId {get{return Extended.Call(Ext.ShipVoiceId,Id).A;}}
        public int BehaviorId {get{return Extended.Call(Ext.ShipBehaviorId,Id).Number;}}
        public int StateGraphId {get{return Extended.Call(Ext.ShipStateGraphId,Id).Number;}}
        public void DrainShields(){Extended.Call(Ext.ShipDrainShields,Id);}
        public void MoveTo(Vector3 position){Extended.Call(Ext.ShipMoveTo,Id,x:position.X,y:position.Y,z:position.Z);}
        public void SetInvincible(bool hull,bool shield,float threshold=0){Extended.Call(Ext.ShipSetInvincible,Id,value:hull?1:0,other:shield?1u:0u,x:threshold);}
        public void RequestDock(uint objectId){Extended.Call(Ext.ShipRequestDock,Id,other:objectId);}
        public void Destroy(bool explode=false){Extended.Call(Ext.ShipDestroy,Id,value:explode?1:0);}
        public void ForceTarget(uint targetId){Extended.Call(Ext.ShipForceTarget,Id,other:targetId);}
        public void RemoveForcedTarget(uint targetId){Extended.Call(Ext.ShipRemoveForcedTarget,Id,other:targetId);}
        public void EnableManeuver(int maneuver,bool enabled){Extended.Call(Ext.ShipEnableManeuver,Id,value:maneuver,other:enabled?1u:0u);}
        public void EnableAllManeuvers(){Extended.Call(Ext.ShipEnableAllManeuvers,Id);}
        public void LockManeuvers(bool locked){Extended.Call(Ext.ShipLockManeuvers,Id,value:locked?1:0);}
    }
    public static class Market {
        public static bool IsCommodity(uint archetype){return Extended.Call(Ext.IsCommodity,archetype).A!=0;}
        public static float Price(uint baseId,uint goodId){return Extended.Call(Ext.MarketPrice,baseId,other:goodId).X;}
    }
    public static class Archetypes {
        public static uint FromGood(uint goodId){return Extended.Call(Ext.FromGood,goodId).A;}
        public static uint FullHealth(uint id){return Extended.Call(Ext.ArchetypesFullHealth,id).A;}
        public static uint CargoHoldSize(uint id){return Extended.Call(Ext.ArchetypesCargoHoldSize,id).A;}
        public static int MaxHitPoints(uint id){return Extended.Call(Ext.ArchetypesMaxHitPoints,id).Number;}
        public static uint ShipNameIds(uint id){return Extended.Call(Ext.ArchetypesShipNameIds,id).A;}
    }
    public static class Universe {
        public static float NavMapScale(uint id){return Extended.Call(Ext.UniverseNavMapScale,id).X;}
        public static uint SystemNameIds(uint id){return Extended.Call(Ext.UniverseSystemNameIds,id).A;}
        public static uint ResolveNickname(string nickname){return Extended.Call(Ext.ResolveNickname,0,text:nickname).A;}
        public static uint ResolveSystem(string nickname){return Extended.Call(Ext.ResolveSystem,0,text:nickname).A;}
        public static uint ResolveBase(string nickname){return Extended.Call(Ext.ResolveBase,0,text:nickname).A;}
        public static uint ResolveShip(string nickname){return Extended.Call(Ext.ResolveShip,0,text:nickname).A;}
        public static uint ResolveEquipment(string nickname){return Extended.Call(Ext.ResolveEquipment,0,text:nickname).A;}
        public static uint ResolveGood(string nickname){return Extended.Call(Ext.ResolveGood,0,text:nickname).A;}
        public static uint ResolveLoadout(string nickname){return Extended.Call(Ext.ResolveLoadout,0,text:nickname).A;}
        public static uint FindObject(uint systemId,string nickname){return Extended.Call(Ext.FindObject,systemId,text:nickname).A;}
        public static uint NextSystem(uint previous=0){return Extended.Call(Ext.NextSystem,previous).A;}
        public static uint NextBase(uint previous=0){return Extended.Call(Ext.NextBase,previous).A;}
    }
}
