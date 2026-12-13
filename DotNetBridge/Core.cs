using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
namespace FLHook.NET {
    // CLR enters this type before any type from the SDK is referenced.
    public static class Bootstrap {
        internal static string Root;
        internal static void Log(string message) {
            try { File.AppendAllText(Path.Combine(Root,"FLHook.NET.log"),DateTime.UtcNow.ToString("o")+" "+message+Environment.NewLine); } catch {}
        }
        public static int Initialize(string directory) {
            try {
                Root=Path.GetFullPath(directory);
                Log("Bootstrap entered: "+Root);
                if(IntPtr.Size!=4) throw new InvalidOperationException("x86 required");
                AppDomain.CurrentDomain.AssemblyResolve += ResolveSdk;
                Assembly.LoadFrom(Path.Combine(Root,"FLHook.NET.SDK.dll"));
                Log("SDK loaded");
                return StartRunner();
            } catch(Exception e) {Log(e.ToString());return 1;}
        }
        private static Assembly ResolveSdk(object sender,ResolveEventArgs args) {
            try {
                if(new AssemblyName(args.Name).Name=="FLHook.NET.SDK")
                    return Assembly.LoadFrom(Path.Combine(Root,"FLHook.NET.SDK.dll"));
            } catch(Exception e) {Log(e.ToString());}
            return null;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int StartRunner() {return Runner.Initialize();}
    }
    internal static class Runner {
        [UnmanagedFunctionPointer(CallingConvention.StdCall,CharSet=CharSet.Unicode)]
        private delegate int Command(uint client,[MarshalAs(UnmanagedType.LPWStr)] string text);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_Register",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int Register(Command command);
        private static Command callback;
        private static readonly List<Plugin> plugins=new List<Plugin>();
        internal static int Initialize() {
            string dir=Path.Combine(Bootstrap.Root,"Compiled");
            Directory.CreateDirectory(dir);
            string[] files=Directory.GetFiles(dir,"*.dll"); Array.Sort(files,StringComparer.OrdinalIgnoreCase);
            foreach(string file in files) {
                try {
                    Assembly a=Assembly.LoadFrom(file);
                    foreach(Type t in a.GetTypes()) {
                        if(t.IsAbstract || !t.IsPublic || !typeof(Plugin).IsAssignableFrom(t)) continue;
                        Plugin p=(Plugin)Activator.CreateInstance(t);p.OnLoad();plugins.Add(p);
                        Bootstrap.Log("Loaded "+t.FullName);
                    }
                } catch(Exception e) {Bootstrap.Log(file+": "+e);}
            }
            callback=Dispatch;
            if(Register(callback)!=1) throw new InvalidOperationException("Native registration failed");
            Bootstrap.Log("Ready: "+plugins.Count+" plugin(s)");return 0;
        }
        private static int Dispatch(uint client,string text) {
            try {
                if(String.IsNullOrEmpty(text)||text[0]!='/') return 0;
                int space=text.IndexOf(' ');
                string cmd=(space<0?text.Substring(1):text.Substring(1,space-1)).ToLowerInvariant();
                string args=space<0?"":text.Substring(space+1).Trim();
                Player p=new Player(client);
                foreach(Plugin plugin in plugins) {
                    try {if(plugin.OnCommand(p,cmd,args)) return 1;}
                    catch(Exception e) {Bootstrap.Log(plugin.GetType().FullName+": "+e);}
                }
            } catch(Exception e) {Bootstrap.Log(e.ToString());}
            return 0;
        }
    }
}
