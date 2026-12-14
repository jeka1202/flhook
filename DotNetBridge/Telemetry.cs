using System;
using System.Runtime.InteropServices;
namespace FLHook.NET {
    public sealed class ConnectionInfo {
        public uint PingMilliseconds {get;private set;}
        public uint GuaranteedPackets {get;private set;}
        public uint NonGuaranteedPackets {get;private set;}
        public uint RetriedPackets {get;private set;}
        public uint DroppedPackets {get;private set;}
        public uint SentPackets {get{return unchecked(GuaranteedPackets+NonGuaranteedPackets);}}
        public uint FailedPackets {get{return unchecked(RetriedPackets+DroppedPackets);}}
        internal ConnectionInfo(Record r){PingMilliseconds=r.A;GuaranteedPackets=r.B;NonGuaranteedPackets=r.C;RetriedPackets=r.D;DroppedPackets=unchecked((uint)r.Number);}
    }
    [StructLayout(LayoutKind.Sequential,Pack=8)]
    public struct MovementSample {
        public ulong ArrivalMilliseconds;
        public double ClientTimestampSeconds;
        public uint ShipId,State;
    }
    public static class PlayerTelemetry {
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_ReadMovement",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int Read(uint client,[Out] MovementSample[] data,uint capacity,out uint used,out uint dropped);
        public static MovementSample[] ReadMovement(Player p,out uint dropped) {
            if(Marshal.SizeOf(typeof(MovementSample))!=24)throw new InvalidOperationException("Movement ABI mismatch");
            var data=new MovementSample[256];uint used;
            int code=Read(p.Id,data,(uint)data.Length,out used,out dropped);
            if(code!=0)throw new GameApiException(code,"ReadMovement");
            if(used>data.Length)throw new InvalidOperationException("Movement count invalid");
            Array.Resize(ref data,(int)used);return data;
        }
    }
}
