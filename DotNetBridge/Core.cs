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
            try {
                Root=Path.GetFullPath(directory);Log("Bootstrap v0.2.1 entered: "+Root);
                if(IntPtr.Size!=4)throw new InvalidOperationException("x86 required");
                AppDomain.CurrentDomain.AssemblyResolve+=ResolveSdk;
                Assembly.LoadFrom(Path.Combine(Root,"FLHook.NET.SDK.dll"));
                Log("SDK loaded");
                return StartRunner();
            }catch(Exception e){Log(e.ToString());return 1;}
        }
        private static Assembly ResolveSdk(object sender,ResolveEventArgs args) {
            try{if(new AssemblyName(args.Name).Name=="FLHook.NET.SDK")return Assembly.LoadFrom(Path.Combine(Root,"FLHook.NET.SDK.dll"));}
            catch(Exception e){Log(e.ToString());}
            return null;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int StartRunner(){return Runner.Initialize();}
    }
    internal static class Compiler {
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
                if(!names.Add(g.Key)){Bootstrap.Log("Duplicate plugin name: "+g.Key);continue;}
                try {
                    if(!File.Exists(csc))throw new FileNotFoundException("Windows csc.exe missing",csc);
                    result.Add(Compile(g.Key,g.Value,cache,sdk,csc));
                }catch(Exception e){Bootstrap.Log("Source plugin rejected "+g.Key+": "+e);}
            }
            string[] binaries=Directory.GetFiles(src,"*.dll");Array.Sort(binaries,StringComparer.OrdinalIgnoreCase);
            foreach(string dll in binaries) {
                if(names.Add(Path.GetFileNameWithoutExtension(dll)))result.Add(dll);
                else Bootstrap.Log("Duplicate binary plugin ignored "+dll);
            }
            return result;
        }
    }
    internal static class Runner {
        [UnmanagedFunctionPointer(CallingConvention.StdCall,CharSet=CharSet.Unicode)]
        private delegate int Command(uint client,[MarshalAs(UnmanagedType.LPWStr)]string text);
        [UnmanagedFunctionPointer(CallingConvention.StdCall,CharSet=CharSet.Unicode)]
        private delegate void EventCallback(int kind,uint client,uint a,uint b,[MarshalAs(UnmanagedType.LPWStr)]string text);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_Register",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int Register(Command command);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_RegisterEvents",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int RegisterEvents(EventCallback callback);
        private static Command command;
        private static EventCallback events;
        private static readonly List<Plugin> plugins=new List<Plugin>();
        private sealed class Handler {internal Plugin Plugin;internal MethodInfo Method;}
        private sealed class TimerHandler {internal Handler Handler;internal int Interval;internal long Due;}
        private static readonly Dictionary<string,Handler> commands=new Dictionary<string,Handler>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<EventType,List<Handler>> handlers=new Dictionary<EventType,List<Handler>>();
        private static readonly List<TimerHandler> timers=new List<TimerHandler>();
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
                foreach(EveryAttribute a in m.GetCustomAttributes(typeof(EveryAttribute),true)) {
                    if(p.Length!=0||m.ReturnType!=typeof(void)||a.Milliseconds<100){Bootstrap.Log("Invalid timer "+m.Name);continue;}
                    timers.Add(new TimerHandler{Handler=new Handler{Plugin=plugin,Method=m},Interval=a.Milliseconds,Due=clock.ElapsedMilliseconds+a.Milliseconds});
                }
            }
        }
        internal static int Initialize() {
            Server.PostSink=Post;
            foreach(string file in Compiler.Build()) {
                try {
                    Assembly a=Assembly.LoadFrom(file);
                    foreach(Type t in a.GetTypes()) {
                        if(t.IsAbstract||!t.IsPublic||!typeof(Plugin).IsAssignableFrom(t))continue;
                        try {
                            Plugin p=(Plugin)Activator.CreateInstance(t);
                            p.DataDirectory=Path.Combine(Bootstrap.Root,"Data",Path.GetFileNameWithoutExtension(file),t.Name);
                            Directory.CreateDirectory(p.DataDirectory);
                            p.LogSink=m=>Bootstrap.Log(t.FullName+": "+m);
                            p.OnLoad();Discover(p);plugins.Add(p);Bootstrap.Log("Loaded "+t.FullName);
                        }catch(Exception e){Bootstrap.Log("Plugin initialization rejected "+t.FullName+": "+e);}
                    }
                }catch(Exception e){Bootstrap.Log(file+": "+e);}
            }
            command=Dispatch;events=DispatchEvent;
            if(Register(command)!=1||RegisterEvents(events)!=1)throw new InvalidOperationException("Native registration failed");
            Bootstrap.Log("Ready: "+plugins.Count+" plugin(s), "+commands.Count+" command(s), "+timers.Count+" timer(s)");
            var names=new List<string>(commands.Keys);names.Sort(StringComparer.OrdinalIgnoreCase);
            Bootstrap.Log("Registered commands: "+String.Join(", ",names.ToArray()));
            return 0;
        }
        private static int Dispatch(uint client,string text) {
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
        private static void DispatchEvent(int kind,uint client,uint a,uint b,string text) {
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
                if(ev.Type==EventType.Shutdown) {
                    Bootstrap.Log("Shutdown event received; stopping dispatcher");
                    lock(posts){stopped=true;posts.Clear();}
                    foreach(var p in plugins)try{p.OnUnload();}catch(Exception e){Bootstrap.Log(e.ToString());}
                }
            }catch(Exception e){Bootstrap.Log(e.ToString());}
        }
    }
}
