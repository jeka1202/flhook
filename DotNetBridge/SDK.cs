using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("FLHook.NET")]
namespace FLHook.NET {
    public abstract class Plugin {
        public virtual void OnLoad() {}
        public virtual void OnUnload() {}
        public virtual string OnAdminCommand(string command,string argument,string value) {return null;}
        public virtual bool OnAccountLogin(uint clientId,string accountId) {return false;}
        public virtual bool OnMiningRequest(Player player) {return false;}
        public virtual bool OnMiningCollision(Player player,uint projectile) {return false;}
        public virtual bool DenyPurchase(Player player,uint baseId,uint goodId,int count) {return false;}
        public virtual bool OnCommand(Player player,string command,string arguments) {return false;}
        public virtual void OnEvent(GameEvent e) {}
        public string DataDirectory {get; internal set;}
        internal Action<string> LogSink;
        protected void Log(string message) {if(LogSink!=null)LogSink(message);}
    }
    [AttributeUsage(AttributeTargets.Method,AllowMultiple=true)]
    public sealed class CommandAttribute : Attribute {
        public string Name {get;private set;}
        public CommandAttribute(string name){Name=name;}
    }
    [AttributeUsage(AttributeTargets.Method,AllowMultiple=true)]
    public sealed class EventAttribute : Attribute {
        public EventType Type {get;private set;}
        public EventAttribute(EventType type){Type=type;}
    }
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class EveryAttribute : Attribute {
        public int Milliseconds {get;private set;}
        public EveryAttribute(int milliseconds){Milliseconds=milliseconds;}
    }
    public enum EventType {
        Tick=1,Connect,Disconnect,Login,CharacterSelect,PlayerLaunch,BaseEnter,BaseExit,
        JumpIn,SystemSwitchOut,LaunchComplete,Death,BaseDestroyed,CashChange,CashSet,
        Buy,Sell,Jettison,TradeAccept,CharacterCreated,CharacterDestroyed,ItemAdded,ItemRemoved,Shutdown,BuyBegin
    }
    public sealed class GameEvent {
        public EventType Type {get;private set;}
        public uint ClientId {get;private set;}
        public uint A {get;private set;}
        public uint B {get;private set;}
        public int SignedA {get{return unchecked((int)A);}}
        public int SignedB {get{return unchecked((int)B);}}
        public string Text {get;private set;}
        public Player Player {get{return ClientId==0?null:new Player(ClientId);}}
        internal GameEvent(int kind,uint client,uint a,uint b,string text) {
            Type=(EventType)kind;ClientId=client;A=a;B=b;Text=text??"";
        }
    }
    public sealed class GameApiException : Exception {
        public int Code {get;private set;}
        internal GameApiException(int code,string operation):base(operation+" failed (code "+code+")"){Code=code;}
    }
    internal enum Op {
        Player=1,Players,Cash,AddCash,Send,Broadcast,SystemMessage,Cargo,AddCargo,RemoveCargo,
        Rep,SetRep,Save,Kick,KickReason,Ban,Kill,Beam,Group,EngineState,Reserved,SetReserved,
        BaseNickname,SystemNickname,ClientByShip,ClientByName,NPCSpawn,Stats,BaseHealth,
        Position,Health,Shield,Target,Motion,RelativeHealth,PlayerIds,RemainingHold,XmlMessage,ResetRep,CharacterMenu,Connection,PlayerIP,EquipAvailable,EquipActivate
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    internal struct Record {
        public uint A,B,C,D; public int Number;public float X,Y,Z,W;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string System;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Base;
    }
    internal static class Native {
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_Reply",CharSet=CharSet.Unicode,ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        internal static extern int Reply(uint client,string text);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_Api",CharSet=CharSet.Unicode,ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int Api(int op,uint id,string arg,int value,uint item,float factor,IntPtr output,uint capacity,out uint used);
        internal static Record[] Call(Op op,uint id=0,string arg="",int value=0,uint item=0,float factor=0,int capacity=1) {
            if(arg==null || arg.Length>4096 || arg.IndexOf('\0')>=0)throw new ArgumentException("Invalid text");
            int size=Marshal.SizeOf(typeof(Record));if(size!=804)throw new InvalidOperationException("ABI size mismatch");
            IntPtr ptr=Marshal.AllocHGlobal(checked(size*capacity));
            try {
                uint count;int code=Api((int)op,id,arg,value,item,factor,ptr,(uint)capacity,out count);
                if(code!=0)throw new GameApiException(code,op.ToString());
                if(count>(uint)capacity)throw new InvalidOperationException("Invalid native count");
                Record[] result=new Record[(int)count];
                for(int i=0;i<result.Length;i++)result[i]=(Record)Marshal.PtrToStructure(IntPtr.Add(ptr,i*size),typeof(Record));
                return result;
            }finally{Marshal.FreeHGlobal(ptr);}
        }
        internal static Record One(Op op,uint id=0,string arg="",int value=0,uint item=0,float factor=0) {
            Record[] r=Call(op,id,arg,value,item,factor);
            if(r.Length!=1)throw new InvalidOperationException("Expected native record");return r[0];
        }
    }
    public struct Vector3 {
        public float X,Y,Z;
        public Vector3(float x,float y,float z){X=x;Y=y;Z=z;}
        internal Vector3(Record r){X=r.X;Y=r.Y;Z=r.Z;}
        public override string ToString(){return String.Format("{0:F1}, {1:F1}, {2:F1}",X,Y,Z);}
    }
    public sealed class HealthInfo {
        public float Current {get;private set;}
        public float Maximum {get;private set;}
        public bool Active {get;private set;}
        internal HealthInfo(Record r,bool shield=false){Current=r.X;Maximum=r.Y;Active=!shield||r.A!=0;}
    }
    public sealed class PlayerInfo {
        public uint Id {get;private set;}
        public uint SystemId {get;private set;}
        public uint ShipId {get;private set;}
        public string Name {get;private set;}
        public string System {get;private set;}
        public string Base {get;private set;}
        internal PlayerInfo(Record r){Id=r.A;SystemId=r.B;ShipId=r.C;Name=r.Name;System=r.System;Base=r.Base;}
    }
    public sealed class PlayerLocation {
        public uint BaseId {get;private set;}
        public uint SystemId {get;private set;}
        public uint ShipId {get;private set;}
        internal PlayerLocation(Record r){BaseId=r.A;SystemId=r.B;ShipId=r.C;}
    }
    public sealed class CargoItem {
        public uint SlotId {get;private set;}
        public uint ArchetypeId {get;private set;}
        public int Count {get;private set;}
        public float Status {get;private set;}
        public bool Mission {get;private set;}
        public bool Mounted {get;private set;}
        internal CargoItem(Record r){SlotId=r.A;ArchetypeId=r.B;Count=r.Number;Status=r.X;Mission=(r.C&1)!=0;Mounted=(r.C&2)!=0;}
    }
    public sealed class CargoInfo {
        public int RemainingHold {get;private set;}
        public CargoItem[] Items {get;private set;}
        internal CargoInfo(Record[] r) {
            if(r.Length<1)throw new InvalidOperationException("Cargo header missing");
            RemainingHold=r[0].Number;Items=new CargoItem[r.Length-1];
            for(int i=0;i<Items.Length;i++)Items[i]=new CargoItem(r[i+1]);
        }
    }
    public sealed class GroupMember {
        public uint Id {get;private set;}
        public string Name {get;private set;}
        internal GroupMember(Record r){Id=r.A;Name=r.Name;}
    }
    public sealed partial class Player {
        public uint Id {get;private set;}
        internal Player(uint id){Id=id;}
        public PlayerInfo Info {get{return new PlayerInfo(Native.One(Op.Player,Id));}}
        public string Name {get{return Info.Name;}}
        public string System {get{return Info.System;}}
        public string Base {get{return Info.Base;}}
        public uint ShipId {get{return Info.ShipId;}}
        public PlayerLocation Location {get{return new PlayerLocation(Native.One(Op.PlayerIds,Id));}}
        public Ship Ship {get{uint id=ShipId;return id==0?null:new Ship(id);}}
        public int Cash {get{return Native.One(Op.Cash,Id).Number;}}
        public void AddCash(int delta){Native.One(Op.AddCash,Id,value:delta);}
        public void SetCash(int amount){if(amount<0)throw new ArgumentOutOfRangeException("amount");AddCash(checked(amount-Cash));}
        public bool Reply(string message) {
            if(message==null||message.Length>1024||message.IndexOf('\0')>=0)return false;
            return Native.Reply(Id,message)!=0;
        }
        public void SendMessage(string message){Native.One(Op.Send,Id,message);}
        public void SendSystemMessage(string message){Native.One(Op.SystemMessage,Id,message);}
        public void SendXml(string xml){Native.One(Op.XmlMessage,Id,xml);}
        public CargoInfo Cargo {get{return new CargoInfo(Native.Call(Op.Cargo,Id,capacity:4096));}}
        public float RemainingHold {get{return Native.One(Op.RemainingHold,Id).X;}}
        public void AddCargo(uint archetype,int count,bool mission=false){Native.One(Op.AddCargo,Id,value:count,item:archetype,factor:mission?1:0);}
        public void RemoveCargo(uint slot,int count){Native.One(Op.RemoveCargo,Id,value:count,item:slot);}
        public float GetReputation(string faction){return Native.One(Op.Rep,Id,faction).X;}
        public void SetReputation(string faction,float value){Native.One(Op.SetRep,Id,faction,factor:value);}
        public void ResetReputation(){Native.One(Op.ResetRep,Id);}
        public void Save(){Native.One(Op.Save,Id);}
        public void Kick(){Native.One(Op.Kick,Id);}
        public void Kick(string reason){Native.One(Op.KickReason,Id,reason);}
        public void Ban(bool enabled=true){Native.One(Op.Ban,Id,value:enabled?1:0);}
        public void Kill(){Native.One(Op.Kill,Id);}
        public void Beam(string baseNickname){Native.One(Op.Beam,Id,baseNickname);}
        public GroupMember[] Group {get {
            Record[] r=Native.Call(Op.Group,Id,capacity:250);GroupMember[] g=new GroupMember[r.Length];
            for(int i=0;i<g.Length;i++)g[i]=new GroupMember(r[i]);return g;
        }}
        public ConnectionInfo Connection {get{return new ConnectionInfo(Native.One(Op.Connection,Id));}}
        public string IPAddress {get{return Native.One(Op.PlayerIP,Id).Name;}}
        public int EngineState {get{return Native.One(Op.EngineState,Id).Number;}}
        public bool ReservedSlot {get{return Native.One(Op.Reserved,Id).Number!=0;}set{Native.One(Op.SetReserved,Id,value:value?1:0);}}
        public bool InCharacterMenu {get{return Native.One(Op.CharacterMenu,Id).Number!=0;}}
    }
    public sealed partial class Ship {
        public uint Id {get;private set;}
        public Ship(uint id){if(id==0)throw new ArgumentException("Object ID must be nonzero");Id=id;}
        public Vector3 Position {get{return new Vector3(Native.One(Op.Position,Id));}}
        public Vector3 Velocity {get{return new Vector3(Native.One(Op.Motion,Id));}}
        public HealthInfo Hull {get{return new HealthInfo(Native.One(Op.Health,Id));}}
        public HealthInfo Shield {get{return new HealthInfo(Native.One(Op.Shield,Id),true);}}
        public uint TargetId {get{return Native.One(Op.Target,Id).A;}}
        public void SetRelativeHealth(float fraction){Native.One(Op.RelativeHealth,Id,factor:fraction);}
    }
    public sealed class ServerInfo {
        public uint PlayerCount {get;private set;}
        public uint Load {get;private set;}
        public bool NpcDisabled {get;private set;}
        internal ServerInfo(Record r){PlayerCount=r.A;Load=r.B;NpcDisabled=r.C!=0;}
    }
    public static class Server {
        internal static Action<Action> PostSink;
        internal static Func<uint,uint,uint,int,bool> PurchasePolicy;
        internal static Func<string,string,string,string> AdminSink;
        public static bool TempBan(Player player,int minutes){if(minutes<1||minutes>525600)throw new ArgumentOutOfRangeException("minutes");return AdminSink!=null&&AdminSink("tempbanextend",player.Name,minutes.ToString(System.Globalization.CultureInfo.InvariantCulture))=="OK";}
        public static bool PurchaseAllowed(Player p,uint baseId,uint goodId,int count){return PurchasePolicy!=null&&!PurchasePolicy(p.Id,baseId,goodId,count);}
        public static Player GetPlayer(uint id){if(id<1||id>249)throw new ArgumentOutOfRangeException("id");return new Player(id);}
        public static Player FindPlayer(string name) {
            uint id=Native.One(Op.ClientByName,arg:name).A;
            return id>=1&&id<=249?new Player(id):null;
        }
        public static Player FindByShip(uint ship) {
            uint id=Native.One(Op.ClientByShip,ship).A;
            return id>=1&&id<=249?new Player(id):null;
        }
        public static PlayerInfo[] Players {
            get {Record[] r=Native.Call(Op.Players,capacity:250);PlayerInfo[] p=new PlayerInfo[r.Length];for(int i=0;i<p.Length;i++)p[i]=new PlayerInfo(r[i]);return p;}
        }
        public static ServerInfo Info {get{return new ServerInfo(Native.One(Op.Stats));}}
        public static void Broadcast(string message){Native.One(Op.Broadcast,arg:message);}
        public static void DisableNpcSpawn(bool disabled){Native.One(Op.NPCSpawn,value:disabled?1:0);}
        public static string BaseNickname(uint id){return Native.One(Op.BaseNickname,id).Name;}
        public static string SystemNickname(uint id){return Native.One(Op.SystemNickname,id).Name;}
        public static HealthInfo BaseHealth(string nickname){return new HealthInfo(Native.One(Op.BaseHealth,arg:nickname));}
        // Marshal independent background work back to the server thread.
        public static void Post(Action action){if(action==null)throw new ArgumentNullException("action");if(PostSink==null)throw new InvalidOperationException("Server dispatcher is not ready");PostSink(action);}
    }
}
