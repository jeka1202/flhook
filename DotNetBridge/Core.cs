using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
namespace FLHook.NET {
    public static class Bootstrap {
        internal static string Root;
        private static readonly object logLock=new object();
        internal static void Log(string message) {
            try {lock(logLock)File.AppendAllText(Path.Combine(Root,"FLHook.NET.log"),DateTime.UtcNow.ToString("o")+" "+message+Environment.NewLine);}catch{}
        }
        public static int Initialize(string directory) {
            try {Setup(directory);return StartRunner();}
            catch(Exception e){Log(e.ToString());return 1;}
        }
        internal static void Setup(string directory) {
            Root=Path.GetFullPath(directory);Log("Bootstrap v0.4.2 entered: "+Root);
            if(IntPtr.Size!=4)throw new InvalidOperationException("x86 required");
            AppDomain.CurrentDomain.AssemblyResolve+=ResolveSdk;
            Assembly.LoadFrom(Path.Combine(Root,"FLHook.NET.SDK.dll"));
            Log("SDK loaded");
        }
        private static Assembly ResolveSdk(object sender,ResolveEventArgs args) {
            try{if(new AssemblyName(args.Name).Name=="FLHook.NET.SDK")return Assembly.LoadFrom(Path.Combine(Root,"FLHook.NET.SDK.dll"));}
            catch(Exception e){Log(e.ToString());}
            return null;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int StartRunner(){return Host.Initialize();}
    }
    internal static class Compiler {
        internal static int Failures;
        private static string Quote(string s){return "\""+s+"\"";}
        private static string Fingerprint(string[] sources,string sdk,string csc) {
            using(SHA256 sha=SHA256.Create()) {
                StringBuilder b=new StringBuilder();
                foreach(string file in sources) {
                    b.Append(file).Append(':').Append(Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(file)))).AppendLine();
                }
                b.Append(Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(sdk)))).Append(File.GetLastWriteTimeUtc(csc).Ticks).Append("v02-x86-cs5");
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(b.ToString())));
            }
        }
        private static string Compile(string name,string[] sources,string cache,string sdk,string csc) {
            string output=Path.Combine(cache,name+".dll"),stamp=output+".sha256";
            Array.Sort(sources,StringComparer.OrdinalIgnoreCase);
            string hash=Fingerprint(sources,sdk,csc);
            if(File.Exists(output)&&File.Exists(stamp)&&File.ReadAllText(stamp)==hash) {
                Bootstrap.Log("Cache hit "+name);return output;
            }
            // Compile into a separate directory with the final assembly name. Never load stale DLL on error.
            string temp=Path.Combine(cache,".build-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            string tempDll=Path.Combine(temp,name+".dll");
            try {
                StringBuilder args=new StringBuilder("/nologo /target:library /platform:x86 /langversion:5 /optimize+ /utf8output ");
                args.Append("/reference:").Append(Quote(sdk)).Append(" /out:").Append(Quote(tempDll));
                foreach(string src in sources)args.Append(' ').Append(Quote(src));
                var psi=new ProcessStartInfo(csc,args.ToString());
                psi.WorkingDirectory=Bootstrap.Root;psi.UseShellExecute=false;psi.CreateNoWindow=true;
                psi.RedirectStandardOutput=true;psi.RedirectStandardError=true;
                using(Process p=new Process()) {
                    p.StartInfo=psi;
                    p.OutputDataReceived+=(o,e)=>{if(e.Data!=null)Bootstrap.Log(name+": "+e.Data);};
                    p.ErrorDataReceived+=(o,e)=>{if(e.Data!=null)Bootstrap.Log(name+": "+e.Data);};
                    p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();
                    if(!p.WaitForExit(60000)){p.Kill();p.WaitForExit();throw new TimeoutException("csc exceeded 60 seconds");}
                    p.WaitForExit();
                    if(p.ExitCode!=0||!File.Exists(tempDll))throw new InvalidOperationException("csc exit "+p.ExitCode);
                }
                if(File.Exists(output))File.Delete(output);
                File.Move(tempDll,output);File.WriteAllText(stamp,hash);Bootstrap.Log("Compiled "+name);return output;
            }finally{try{Directory.Delete(temp,true);}catch{}}
        }
        internal static List<string> Build() {
            Failures=0;
            string src=Path.Combine(Bootstrap.Root,"Plugins"),cache=Path.Combine(Bootstrap.Root,"Compiled");
            string sdk=Path.Combine(Bootstrap.Root,"FLHook.NET.SDK.dll");
            string csc=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Microsoft.NET","Framework","v4.0.30319","csc.exe");
            Directory.CreateDirectory(src);Directory.CreateDirectory(cache);
            var result=new List<string>();var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var groups=new List<KeyValuePair<string,string[]>>();
            foreach(string file in Directory.GetFiles(src,"*.cs"))groups.Add(new KeyValuePair<string,string[]>(Path.GetFileNameWithoutExtension(file),new[]{file}));
            foreach(string dir in Directory.GetDirectories(src)) {
                string[] files=Directory.GetFiles(dir,"*.cs",SearchOption.AllDirectories);
                if(files.Length!=0)groups.Add(new KeyValuePair<string,string[]>(Path.GetFileName(dir),files));
            }
            groups.Sort((a,b)=>StringComparer.OrdinalIgnoreCase.Compare(a.Key,b.Key));
            foreach(var g in groups) {
                if(!names.Add(g.Key)){Failures++;Bootstrap.Log("Duplicate plugin name: "+g.Key);continue;}
                try {
                    if(!File.Exists(csc))throw new FileNotFoundException("Windows csc.exe missing",csc);
                    result.Add(Compile(g.Key,g.Value,cache,sdk,csc));
                }catch(Exception e){Failures++;Bootstrap.Log("Source plugin rejected "+g.Key+": "+e);}
            }
            string[] binaries=Directory.GetFiles(src,"*.dll");Array.Sort(binaries,StringComparer.OrdinalIgnoreCase);
            foreach(string dll in binaries) {
                if(names.Add(Path.GetFileNameWithoutExtension(dll)))result.Add(dll);
                else {Failures++;Bootstrap.Log("Duplicate binary plugin ignored "+dll);}
            }
            return result;
        }
    }
    internal static class Runner {
        private static readonly List<Plugin> plugins=new List<Plugin>();
        private static readonly List<Plugin> activated=new List<Plugin>();
        private sealed class Handler {internal Plugin Plugin;internal MethodInfo Method;}
        private sealed class TimerHandler {internal Handler Handler;internal int Interval;internal long Due;}
        private static readonly Dictionary<string,Handler> commands=new Dictionary<string,Handler>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<EventType,List<Handler>> handlers=new Dictionary<EventType,List<Handler>>();
        private static readonly List<TimerHandler> timers=new List<TimerHandler>();
        private static readonly Dictionary<HookId,List<Handler>> rawHandlers=new Dictionary<HookId,List<Handler>>();
        private static readonly Stopwatch clock=Stopwatch.StartNew();
        private static readonly Queue<Action> posts=new Queue<Action>();
        private static bool stopped;
        private static void Post(Action a) {
            lock(posts){if(stopped||posts.Count>=1024)throw new InvalidOperationException("Server queue closed/full");posts.Enqueue(a);}
        }
        private static void Invoke(Handler h,object[] args) {
            try{h.Method.Invoke(h.Plugin,args);}catch(Exception e){Bootstrap.Log(h.Plugin.GetType().FullName+"."+h.Method.Name+": "+e);}
        }
        private static void Discover(Plugin plugin) {
            foreach(MethodInfo m in plugin.GetType().GetMethods(BindingFlags.Instance|BindingFlags.Public)) {
                if(m.ContainsGenericParameters)continue;
                var p=m.GetParameters();
                foreach(CommandAttribute a in m.GetCustomAttributes(typeof(CommandAttribute),true)) {
                    if(String.IsNullOrWhiteSpace(a.Name)||a.Name.IndexOfAny(new[]{' ','/'})>=0||
                       !((p.Length==1&&p[0].ParameterType==typeof(Player))||(p.Length==2&&p[0].ParameterType==typeof(Player)&&p[1].ParameterType==typeof(string)))||
                       (m.ReturnType!=typeof(void)&&m.ReturnType!=typeof(bool))) {Bootstrap.Log("Invalid command "+m.Name);continue;}
                    if(commands.ContainsKey(a.Name)){Bootstrap.Log("Duplicate command "+a.Name);continue;}
                    commands.Add(a.Name,new Handler{Plugin=plugin,Method=m});
                }
                foreach(EventAttribute a in m.GetCustomAttributes(typeof(EventAttribute),true)) {
                    if(p.Length!=1||p[0].ParameterType!=typeof(GameEvent)||m.ReturnType!=typeof(void)){Bootstrap.Log("Invalid event "+m.Name);continue;}
                    List<Handler> list;
                    if(!handlers.TryGetValue(a.Type,out list)){list=new List<Handler>();handlers.Add(a.Type,list);}
                    list.Add(new Handler{Plugin=plugin,Method=m});
                }
                foreach(HookAttribute a in m.GetCustomAttributes(typeof(HookAttribute),true)) {
                    if((uint)a.Id>=193||p.Length!=1||p[0].ParameterType!=typeof(HookEvent)||m.ReturnType!=typeof(void)) {Bootstrap.Log("Invalid hook "+m.Name);continue;}
                    List<Handler> list;
                    if(!rawHandlers.TryGetValue(a.Id,out list)){list=new List<Handler>();rawHandlers.Add(a.Id,list);}
                    list.Add(new Handler{Plugin=plugin,Method=m});
                }
                foreach(EveryAttribute a in m.GetCustomAttributes(typeof(EveryAttribute),true)) {
                    if(p.Length!=0||m.ReturnType!=typeof(void)||a.Milliseconds<100){Bootstrap.Log("Invalid timer "+m.Name);continue;}
                    timers.Add(new TimerHandler{Handler=new Handler{Plugin=plugin,Method=m},Interval=a.Milliseconds,Due=clock.ElapsedMilliseconds+a.Milliseconds});
                }
            }
        }
        internal static bool Prepare() {
            Server.PostSink=Post;
            Server.PurchasePolicy=DenyPurchase;
            Server.AdminSink=Admin;
            List<string> files=Compiler.Build();
            int failures=Compiler.Failures;
            foreach(string file in files) {
                try {
                    Assembly a=Assembly.LoadFrom(file);
                    foreach(Type t in a.GetTypes()) {
                        if(t.IsAbstract||!t.IsPublic||!typeof(Plugin).IsAssignableFrom(t))continue;
                        try {
                            Plugin p=(Plugin)Activator.CreateInstance(t);
                            p.DataDirectory=Path.Combine(Bootstrap.Root,"Data",Path.GetFileNameWithoutExtension(file),t.Name);
                            Directory.CreateDirectory(p.DataDirectory);
                            string typeName=t.FullName;
                            p.LogSink=m=>Bootstrap.Log(typeName+": "+m);
                            Discover(p);plugins.Add(p);Bootstrap.Log("Prepared "+typeName);
                        }catch(Exception ex){failures++;Bootstrap.Log("Plugin preparation rejected "+t.FullName+": "+ex);}
                    }
                }catch(Exception ex){failures++;Bootstrap.Log(file+": "+ex);}
            }
            return failures==0;
        }
        internal static void Activate() {
            foreach(Plugin p in plugins) {
                activated.Add(p);
                p.OnLoad();
                Bootstrap.Log("Loaded "+p.GetType().FullName);
            }
            Bootstrap.Log("Ready: "+Status());
        }
        internal static string Status() {
            var names=new List<string>(commands.Keys);names.Sort(StringComparer.OrdinalIgnoreCase);
            var types=new List<string>();foreach(var p in plugins)types.Add(p.GetType().FullName);
            return plugins.Count+" plugin(s), "+commands.Count+" command(s), "+timers.Count+" timer(s); plugins: "+String.Join(", ",types.ToArray())+"; commands: "+String.Join(", ",names.ToArray());
        }
        private static List<Plugin> SortedPlugins() {
            var list=new List<Plugin>(activated);
            list.Sort((a,b)=>StringComparer.OrdinalIgnoreCase.Compare(a.GetType().FullName,b.GetType().FullName));
            return list;
        }
        private static List<string> PluginCommands(Plugin plugin) {
            var names=new List<string>();
            foreach(var item in commands)if(Object.ReferenceEquals(item.Value.Plugin,plugin))names.Add(item.Key);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }
        internal static string PluginList() {
            var b=new StringBuilder();
            b.AppendLine("  #  Plugin                          Chat cmds  Timers  Status");
            b.AppendLine("--------------------------------------------------------------");
            int n=0;
            foreach(Plugin plugin in SortedPlugins()) {
                string name=plugin.GetType().FullName;
                int count=PluginCommands(plugin).Count,timerCount=0;
                foreach(var t in timers)if(Object.ReferenceEquals(t.Handler.Plugin,plugin))timerCount++;
                b.AppendLine(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0,3}  {1,-30}  {2,9}  {3,6}  {4}",++n,name.Length>30?name.Substring(0,30):name,count,timerCount,"OK"));
                for(int i=30;i<name.Length;i+=30)b.AppendLine("     "+name.Substring(i,Math.Min(30,name.Length-i)));
            }
            b.AppendLine("--------------------------------------------------------------");
            b.AppendLine("  Total: "+activated.Count+" plugin(s), "+commands.Count+" chat command(s), "+timers.Count+" timer(s)");
            return b.ToString();
        }
        internal static string CommandList() {
            var b=new StringBuilder();
            b.AppendLine("Registered C# chat commands:");
            foreach(Plugin plugin in SortedPlugins()) {
                var names=PluginCommands(plugin);
                if(names.Count==0)continue;
                b.AppendLine("  "+plugin.GetType().FullName+":");
                foreach(string name in names)b.AppendLine("    /"+name);
            }
            b.AppendLine("  Total: "+commands.Count+" registered chat command(s)");
            return b.ToString();
        }
        internal static string Admin(string cmd,string a,string b) {
            if(stopped)return null;
            foreach(Plugin p in plugins) {
                try{string reply=p.OnAdminCommand(cmd,a,b);if(reply!=null)return reply;}
                catch(Exception e){Bootstrap.Log("Admin plugin "+p.GetType().Name+": "+e.GetType().Name);return "ERR plugin command failed";}
            }
            return null;
        }
        internal static bool Mining(int kind,uint client,uint projectile) {
            if(stopped||client==0)return false;
            foreach(Plugin p in activated) {
                try{if(kind==1?p.OnMiningRequest(new Player(client)):p.OnMiningCollision(new Player(client),projectile))return true;}
                catch(Exception e){Bootstrap.Log("Mining policy "+p.GetType().Name+": "+e.Message);}
            }
            return false;
        }
        internal static bool DenyPurchase(uint client,uint baseId,uint goodId,int count) {
            if(stopped||client==0)return false;
            foreach(Plugin p in activated) {
                try{if(p.DenyPurchase(new Player(client),baseId,goodId,count))return true;}
                catch(Exception e){Bootstrap.Log("Purchase policy "+p.GetType().Name+": "+e.Message);}
            }
            return false;
        }
        internal static bool DenyLogin(uint client,string account) {
            if(stopped||String.IsNullOrEmpty(account))return false;
            foreach(Plugin p in plugins) {
                try{if(p.OnAccountLogin(client,account))return true;}
                catch(Exception e){Bootstrap.Log("Login policy "+p.GetType().Name+": "+e.GetType().Name);}
            }
            return false;
        }
        internal static uint[] RawSubscriptions() {
            var ids=new List<uint>();foreach(HookId id in rawHandlers.Keys)ids.Add((uint)id);return ids.ToArray();
        }
        internal static int DispatchRaw(uint id,uint count,uint mask,uint flags,ulong[] args) {
            if(stopped)return 0;
            List<Handler> list;
            if(!rawHandlers.TryGetValue((HookId)id,out list))return 0;
            var ev=new HookEvent(id,count,mask,flags,args);
            foreach(Handler h in list)Invoke(h,new object[]{ev});
            return ev.Cancelled?1:0;
        }
        internal static void Stop() {
            if(stopped)return;
            lock(posts){stopped=true;posts.Clear();}
            foreach(Plugin p in activated)try{p.OnUnload();}catch(Exception e){Bootstrap.Log(e.ToString());}
            activated.Clear();
        }
        internal static int Dispatch(uint client,string text) {
            try {
                if(String.IsNullOrEmpty(text))return 0;
                text=text.TrimEnd();
                if(text.Length==0||text[0]!='/')return 0;
                int space=1;
                while(space<text.Length&&!Char.IsWhiteSpace(text[space]))space++;
                string cmd=text.Substring(1,space-1).ToLowerInvariant();
                string args=space==text.Length?"":text.Substring(space).Trim();
                Bootstrap.Log("CMD enter client="+client+" name="+cmd+" stopped="+stopped);
                if(stopped)return 0;
                Player p=new Player(client);Handler h;
                if(commands.TryGetValue(cmd,out h)) {
                    Bootstrap.Log("CMD handler "+cmd+" -> "+h.Plugin.GetType().FullName+"."+h.Method.Name);
                    try {
                        object r=h.Method.Invoke(h.Plugin,h.Method.GetParameters().Length==1?new object[]{p}:new object[]{p,args});
                        if(h.Method.ReturnType==typeof(void)||(bool)r){Bootstrap.Log("CMD handled "+cmd);return 1;}
                    }catch(Exception e){Bootstrap.Log("Command "+cmd+": "+e);p.Reply("Plugin command failed; see server log.");return 1;}
                }
                foreach(Plugin plugin in plugins) {
                    try{if(plugin.OnCommand(p,cmd,args)){Bootstrap.Log("CMD handled by OnCommand "+cmd);return 1;}}catch(Exception e){Bootstrap.Log(plugin.GetType().FullName+": "+e);}
                }
                Bootstrap.Log("CMD unhandled "+cmd);
            }catch(Exception e){Bootstrap.Log("CMD dispatcher: "+e);}
            return 0;
        }
        internal static void DispatchEvent(int kind,uint client,uint a,uint b,string text) {
            try {
                if(stopped)return;
                var ev=new GameEvent(kind,client,a,b,text);
                if(ev.Type==EventType.Tick) {
                    for(int i=0;i<64;i++) {
                        Action work;
                        lock(posts){if(posts.Count==0)break;work=posts.Dequeue();}
                        try{work();}catch(Exception e){Bootstrap.Log("Posted action: "+e);}
                    }
                    long now=clock.ElapsedMilliseconds;
                    foreach(var timer in timers)if(now>=timer.Due){timer.Due=now+timer.Interval;Invoke(timer.Handler,new object[0]);}
                }
                foreach(Plugin plugin in plugins) {
                    try{plugin.OnEvent(ev);}catch(Exception e){Bootstrap.Log(plugin.GetType().FullName+": "+e);}
                }
                List<Handler> list;
                if(handlers.TryGetValue(ev.Type,out list))foreach(var h in list)Invoke(h,new object[]{ev});
                if(ev.Type==EventType.Shutdown)Stop();
            }catch(Exception e){Bootstrap.Log(e.ToString());}
        }
    }
}
