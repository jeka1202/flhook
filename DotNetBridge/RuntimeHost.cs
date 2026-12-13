using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace FLHook.NET {
    // Only this proxy crosses the AppDomain boundary. Native delegates stay
    // rooted in the default domain for the lifetime of FLServer.
    public sealed class PluginGeneration:MarshalByRefObject {
        public override object InitializeLifetimeService(){return null;}
        public bool Prepare(string root) {
            Bootstrap.Setup(root);
            return PrepareRunner();
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool PrepareRunner(){return Runner.Prepare();}
        public void Activate(){Runner.Activate();}
        public int Command(uint client,string text){return Runner.Dispatch(client,text);}
        public void Event(int kind,uint client,uint a,uint b,string text){Runner.DispatchEvent(kind,client,a,b,text);}
        public int Raw(uint id,uint count,uint mask,uint flags,ulong[] args){return Runner.DispatchRaw(id,count,mask,flags,args);}
        public string Admin(string cmd,string a,string b){return Runner.Admin(cmd,a,b);}
        public bool DenyLogin(uint client,string account){return Runner.DenyLogin(client,account);}
        public bool Mining(int kind,uint client,uint projectile){return Runner.Mining(kind,client,projectile);}
        public bool DenyPurchase(uint client,uint baseId,uint goodId,int count){return Runner.DenyPurchase(client,baseId,goodId,count);}
        public uint[] Subscriptions(){return Runner.RawSubscriptions();}
        public string Status(){return Runner.Status();}
        public string PluginList(){return Runner.PluginList();}
        public string CommandList(){return Runner.CommandList();}
        public void Stop(){Runner.Stop();}
    }

    internal static class Host {
        [UnmanagedFunctionPointer(CallingConvention.StdCall,CharSet=CharSet.Unicode)]
        private delegate int CommandCallback(uint client,[MarshalAs(UnmanagedType.LPWStr)]string text);
        [UnmanagedFunctionPointer(CallingConvention.StdCall,CharSet=CharSet.Unicode)]
        private delegate void EventCallback(int kind,uint client,uint a,uint b,[MarshalAs(UnmanagedType.LPWStr)]string text);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int RawCallback(IntPtr payload);
        [UnmanagedFunctionPointer(CallingConvention.StdCall,CharSet=CharSet.Unicode)]
        private delegate int StockAdminCallback([MarshalAs(UnmanagedType.LPWStr)]string command,[MarshalAs(UnmanagedType.LPWStr)]string a,[MarshalAs(UnmanagedType.LPWStr)]string b);
        [UnmanagedFunctionPointer(CallingConvention.StdCall,CharSet=CharSet.Unicode)]
        private delegate int StockLoginCallback(uint client,[MarshalAs(UnmanagedType.LPWStr)]string account);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_RegisterStock",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int RegisterStock(StockAdminCallback admin,StockLoginCallback login);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int PurchaseCallback(uint client,uint baseId,uint goodId,int count);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_RegisterPurchase",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int RegisterPurchase(PurchaseCallback callback);
        private static readonly PurchaseCallback purchase=DispatchPurchase;
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int MiningCallback(int kind,uint client,uint projectile);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_RegisterMining",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int RegisterMining(MiningCallback callback);
        private static readonly MiningCallback mining=DispatchMining;
        private static readonly StockAdminCallback stockAdmin=DispatchAdmin;
        private static readonly StockLoginCallback stockLogin=DispatchLogin;
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_Register",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int Register(CommandCallback cb);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_RegisterEvents",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int RegisterEvents(EventCallback cb);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_RegisterRaw",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int RegisterRaw(RawCallback cb);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_SubscribeRaw",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int SubscribeRaw(uint id,int enabled);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_TakeControl",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int TakeControl();
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_ConsolePrint",ExactSpelling=true,CharSet=CharSet.Unicode,CallingConvention=CallingConvention.StdCall)]
        private static extern int ConsolePrint(string text);
        private static readonly CommandCallback command=Dispatch;
        private static readonly EventCallback events=DispatchEvent;
        private static readonly RawCallback raw=DispatchRaw;
        private static AppDomain activeDomain;
        private static PluginGeneration active;
        private static uint[] subscriptions=new uint[0];
        private static readonly Stopwatch clock=Stopwatch.StartNew();
        private static long nextScan;
        private static string observed="",stable="";
        private static bool closing,autoReload,busy;
        private static int generation,attempt;
        private static string pendingReport;
        private static string PathAt(string name){return Path.Combine(Bootstrap.Root,name);}
        internal static int Initialize() {
            if(Marshal.SizeOf(typeof(RawPayload))!=80)throw new InvalidOperationException("raw ABI size mismatch");
            if(Register(command)!=1||RegisterEvents(events)!=1||RegisterRaw(raw)!=1||RegisterStock(stockAdmin,stockLogin)!=1||RegisterPurchase(purchase)!=1||RegisterMining(mining)!=1)throw new InvalidOperationException("Native registration failed");
            autoReload=File.Exists(PathAt("AUTO_RELOAD.txt"));
            if(!Reload())return 1;
            return 0;
        }
        private static string Snapshot() {
            var files=new List<string>();
            string root=PathAt("Plugins");
            if(Directory.Exists(root))foreach(string f in Directory.GetFiles(root,"*",SearchOption.AllDirectories))
                if(f.EndsWith(".cs",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))files.Add(f);
            files.Sort(StringComparer.OrdinalIgnoreCase);
            var b=new StringBuilder();
            foreach(string f in files){var info=new FileInfo(f);b.Append(f).Append('|').Append(info.Length).Append('|').Append(info.LastWriteTimeUtc.Ticks).AppendLine();}
            return b.ToString();
        }
        private static void Release(AppDomain domain,PluginGeneration proxy) {
            if(proxy!=null)try{proxy.Stop();}catch(Exception e){Bootstrap.Log("Generation stop: "+e);}
            if(domain!=null)try{AppDomain.Unload(domain);}catch(Exception e){Bootstrap.Log("Generation unload failed; restart required: "+e);}
        }
        private static bool Reload() {
            if(busy||closing)return false;
            busy=true;AppDomain candidate=null;PluginGeneration next=null;
            try {
                var setup=new AppDomainSetup();
                setup.ApplicationBase=Bootstrap.Root;
                setup.PrivateBinPath="Plugins;Compiled";
                setup.ShadowCopyFiles="true";
                setup.CachePath=PathAt("ShadowCache");
                setup.ApplicationName="FLHook.NET";
                Directory.CreateDirectory(setup.CachePath);
                candidate=AppDomain.CreateDomain("FLHook.NET plugins "+(++attempt),null,setup);
                next=(PluginGeneration)candidate.CreateInstanceFromAndUnwrap(typeof(PluginGeneration).Assembly.Location,typeof(PluginGeneration).FullName);
                if(!next.Prepare(Bootstrap.Root))throw new InvalidOperationException("Candidate compilation/validation failed; previous generation retained");
                next.Activate();
                uint[] ids=next.Subscriptions();
                string candidateStatus=next.Status();
                string snapshot=Snapshot();
                var old=active;var oldDomain=activeDomain;
                foreach(uint id in subscriptions)SubscribeRaw(id,0);
                var enabled=new List<uint>();
                foreach(uint id in ids)if(SubscribeRaw(id,1)==1)enabled.Add(id);else Bootstrap.Log("Hook "+id+" not registered (see HOOKS.txt)");
                subscriptions=enabled.ToArray();
                active=next;activeDomain=candidate;generation=attempt;next=null;candidate=null;
                Release(oldDomain,old);
                stable=observed=snapshot;
                Bootstrap.Log("Activated plugin generation "+generation+": "+candidateStatus);
                WriteStatus();
                return true;
            }catch(Exception e){Bootstrap.Log("Reload rejected: "+e);Release(candidate,next);return false;}
            finally{busy=false;}
        }
        private static bool PrintReport(string report) {
            // The native bridge is not ready during initial CLR bootstrap. Retry
            // on its first ready tick, and never silently truncate a long list.
            using(var reader=new StringReader(report)) {
                string line;
                while((line=reader.ReadLine())!=null) {
                    if(line.Length==0){if(ConsolePrint(Environment.NewLine)!=1)return false;continue;}
                    for(int i=0;i<line.Length;i+=1000)
                        if(ConsolePrint(line.Substring(i,Math.Min(1000,line.Length-i))+Environment.NewLine)!=1)return false;
                }
            }
            return true;
        }
        private static void ShowReport(string report) {
            pendingReport=PrintReport(report)?null:report;
        }
        private static void WriteStatus() {
            try {
                string nl=Environment.NewLine;
                string status=nl+"FLHook.NET v0.4.1 | Generation "+generation+" | Auto reload: "+(autoReload?"ON":"OFF")+nl+
                    (active==null?"No active generation"+nl:active.PluginList())+
                    "  Experimental hooks: "+(subscriptions.Length==0?"none":String.Join(",",Array.ConvertAll(subscriptions,x=>x.ToString())))+nl+
                    "  cscommands - list commands | csreload - reload plugins"+nl+nl;
                string details=active==null?"":active.CommandList();
                File.WriteAllText(PathAt("PLUGINS_STATUS.txt"),status+details);
                Bootstrap.Log(status);
                ShowReport(status);
            }catch(Exception e){Bootstrap.Log("Status: "+e);}
        }
        private static void Controls() {
            if(pendingReport!=null&&PrintReport(pendingReport))pendingReport=null;
            int action=TakeControl();
            if(action==6&&active!=null)ShowReport(Environment.NewLine+active.CommandList()+Environment.NewLine+"Local console: csplugins, cscommands, csreload, csautoon, csautooff, tempban, tempunban, tempbans"+Environment.NewLine);
            if(action==3||action==4) {
                autoReload=action==3;
                if(autoReload)File.WriteAllText(PathAt("AUTO_RELOAD.txt"),"enabled");
                else if(File.Exists(PathAt("AUTO_RELOAD.txt")))File.Delete(PathAt("AUTO_RELOAD.txt"));
                WriteStatus();
            }
            if(action==2)WriteStatus();
            bool reload=action==1;
            string request=PathAt("RELOAD.request");
            if(File.Exists(request)){File.Delete(request);reload=true;}
            if(reload){Reload();return;}
            if(autoReload&&clock.ElapsedMilliseconds>=nextScan) {
                nextScan=clock.ElapsedMilliseconds+2000;
                string snapshot=Snapshot();
                if(snapshot==observed&&snapshot!=stable){stable=snapshot;Reload();}
                else observed=snapshot;
            }
        }
        private static int Dispatch(uint client,string text){
            try{return !closing&&!busy&&active!=null?active.Command(client,text):0;}
            catch(Exception e){Bootstrap.Log("Domain command: "+e);return 0;}
        }
        private static void DispatchEvent(int kind,uint client,uint a,uint b,string text) {
            if(closing||busy)return;
            try {
                if(active!=null)active.Event(kind,client,a,b,text);
                if(kind==(int)EventType.Tick)Controls();
                if(kind==(int)EventType.Shutdown) {
                    closing=true;
                    foreach(uint id in subscriptions)SubscribeRaw(id,0);
                    Release(activeDomain,active);activeDomain=null;active=null;
                }
            }catch(Exception e){Bootstrap.Log("Domain event: "+e);}
        }
        private static int DispatchAdmin(string cmd,string a,string b) {
            if(closing||busy||active==null)return 0;
            try {
                string reply=active.Admin(cmd,a,b);
                if(reply==null)return 0;
                ConsolePrint((reply.Length>2000?reply.Substring(0,2000):reply)+Environment.NewLine);
                return 1;
            }catch(Exception e){Bootstrap.Log("Admin command failed: "+e);ConsolePrint("ERR plugin command failed\n");return 1;}
        }
        private static int DispatchMining(int kind,uint client,uint projectile) {
            try{return !closing&&!busy&&active!=null&&active.Mining(kind,client,projectile)?1:0;}
            catch(Exception e){Bootstrap.Log("Mining callback: "+e.Message);return 0;}
        }
        private static int DispatchPurchase(uint client,uint baseId,uint goodId,int count) {
            try{return !closing&&!busy&&active!=null&&active.DenyPurchase(client,baseId,goodId,count)?1:0;}
            catch(Exception e){Bootstrap.Log("Purchase policy failed: "+e.GetType().Name);return 0;}
        }
        private static int DispatchLogin(uint client,string account) {
            try{return !closing&&!busy&&active!=null&&active.DenyLogin(client,account)?1:0;}
            catch(Exception e){Bootstrap.Log("Login policy failed: "+e.GetType().Name);return 0;}
        }
        private static int DispatchRaw(IntPtr ptr) {
            if(ptr==IntPtr.Zero||closing||busy||active==null)return 0;
            try{
                RawPayload p=(RawPayload)Marshal.PtrToStructure(ptr,typeof(RawPayload));
                if(p.Id>=193||p.Count>8)return 0;
                return active.Raw(p.Id,p.Count,p.Mask,p.Flags,p.Args);
            }catch(Exception e){Bootstrap.Log("Domain raw hook: "+e);return 0;}
        }
    }
}
