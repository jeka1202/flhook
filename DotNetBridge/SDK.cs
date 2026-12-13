using System;
using System.Runtime.InteropServices;
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("FLHook.NET")]
namespace FLHook.NET {
    public abstract class Plugin {
        public virtual void OnLoad() {}
        public abstract bool OnCommand(Player player, string command, string arguments);
    }
    public sealed class Player {
        public uint Id { get; private set; }
        internal Player(uint id) { Id=id; }
        public bool Reply(string message) {
            if(message==null || message.Length>1024 || message.IndexOf('\0')>=0) return false;
            return Native.Reply(Id,message)!=0;
        }
    }
    internal static class Native {
        [DllImport("FLBridge.dll", EntryPoint="FLBridge_Reply", CharSet=CharSet.Unicode,
            ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        internal static extern int Reply(uint client,string text);
    }
}
