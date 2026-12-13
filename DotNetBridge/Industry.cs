using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace FLHook.NET {
    public sealed class MiningZone {
        public uint Id {get;private set;}
        public uint Commodity {get;private set;}
        public uint MaximumDrop {get;private set;}
        public uint SystemId {get;private set;}
        internal MiningZone(Record r){Id=r.A;Commodity=r.B;MaximumDrop=r.C;SystemId=r.D;}
    }
    public sealed class LauncherInfo {
        public uint Projectile {get;private set;}
        // FLHook EQ_TYPE: gun, torpedo, cruise disruptor, missile, mine, countermeasure.
        public int Kind {get;private set;}
        internal LauncherInfo(Record r){Projectile=r.A;Kind=(int)r.B;}
    }
    public static class Industry {
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_Industry",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int Query(int op,uint id,uint other,IntPtr output);
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_MineAward",ExactSpelling=true,CallingConvention=CallingConvention.StdCall)]
        private static extern int Award(uint client,uint good,uint count);
        private static Record Read(int op,uint id=0,uint other=0) {
            IntPtr p=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Record)));
            try {
                int code=Query(op,id,other,p);
                if(code!=0)throw new GameApiException(code,"Industry query "+op);
                return (Record)Marshal.PtrToStructure(p,typeof(Record));
            }finally{Marshal.FreeHGlobal(p);}
        }
        public static bool Available {get{return Read(0).A!=0;}}
        public static int MaxNanobots(uint ship){return checked((int)Read(1,ship).A);}
        public static int MaxBatteries(uint ship){return checked((int)Read(1,ship).B);}
        public static float Volume(uint equipment){return Read(2,equipment).X;}
        // Call only for launchers identified in server-side equipment INI files.
        public static LauncherInfo Launcher(uint equipment){return new LauncherInfo(Read(2,equipment,1));}
        public static float BaseReputation(Player p,uint baseId){return Read(3,p.Id,baseId).X;}
        public static MiningZone Zone(Player p){Record r=Read(4,p.Id);return r.A==0?null:new MiningZone(r);}
        public static uint Affiliation(Player p){return Read(5,p.Id).A;}
        public static uint ReputationGroup(string name){return Extended.Call(Ext.ReputationGroup,0,text:name).A;}
        public static void AwardOre(Player p,uint good,uint count) {
            int code=Award(p.Id,good,count);
            if(code!=0)throw new GameApiException(code,"Mining award");
        }
    }
    // Shared, read-only configuration helpers. No engine object pointers in managed code.
    public static class IndustryData {
        public static bool Yes(string v){return v=="1"||v.Equals("yes",StringComparison.OrdinalIgnoreCase)||v.Equals("true",StringComparison.OrdinalIgnoreCase);}
        public static string Clean(string v){return v.Split(';')[0].Trim();}
        public static string[] Csv(string v){return Array.ConvertAll(Clean(v).Split(','),x=>x.Trim());}
        public static int Int(string v,int min,int max) {
            int n;if(!Int32.TryParse(v,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)||n<min||n>max)throw new InvalidDataException("Invalid integer: "+v);return n;
        }
        public static float Float(string v,float min,float max) {
            float n;if(!Single.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out n)||Single.IsNaN(n)||Single.IsInfinity(n)||n<min||n>max)throw new InvalidDataException("Invalid number: "+v);return n;
        }
        public static string DataPath(string name){
            string root=Path.GetFullPath(Path.Combine(GameFiles.ExeDirectory,"..","DATA")).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            string path=Path.GetFullPath(Path.Combine(root,name));
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Outside game DATA directory");
            return path;
        }
        public static IEnumerable<List<IniEntry>> Sections(string path) {
            List<IniEntry> group=null;int last=-1;
            foreach(var e in GameFiles.ReadIni(path)){
                if(e.SectionIndex!=last){if(group!=null)yield return group;group=new List<IniEntry>();last=e.SectionIndex;}
                if(group==null)group=new List<IniEntry>();group.Add(e);
            }
            if(group!=null)yield return group;
        }
        public static string Value(List<IniEntry> group,string key){
            foreach(var e in group)if(e.Key.Equals(key,StringComparison.OrdinalIgnoreCase))return Clean(e.Value);
            return "";
        }
        public static string[] EquipmentFiles(){
            var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            files.Add(DataPath(@"equipment\weapon_equip.ini"));files.Add(DataPath(@"equipment\misc_equip.ini"));
            foreach(var e in GameFiles.ReadIni(Path.Combine(GameFiles.ExeDirectory,"freelancer.ini"))){
                if(!e.Section.Equals("Data",StringComparison.OrdinalIgnoreCase)||!e.Key.Equals("equipment",StringComparison.OrdinalIgnoreCase))continue;
                string path=Clean(e.Value).Trim('"');
                if(path.Length!=0)files.Add(DataPath(path));
            }
            var result=new List<string>(files);result.Sort(StringComparer.OrdinalIgnoreCase);return result.ToArray();
        }
        public static string CharacterKey(Player p) {
            string name=p.Name,account=Accounts.Id(name);
            if(String.IsNullOrWhiteSpace(name)||String.IsNullOrWhiteSpace(account))throw new InvalidOperationException("Character/account not selected");
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(account+"\n"+name.ToLowerInvariant()))).Replace("-","");
        }
        public static void AtomicText(string file,string content){
            string temp=file+".tmp";File.WriteAllText(temp,content,new UTF8Encoding(false));
            if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
        }
        public static int Count(CargoInfo cargo,uint arch) {
            long n=0;foreach(var c in cargo.Items)if(c.ArchetypeId==arch&&c.Count>0)n+=c.Count;
            return checked((int)n);
        }
        public static bool SafeStack(CargoInfo cargo,uint arch){
            foreach(var c in cargo.Items)if(c.ArchetypeId==arch&&(c.Mounted||c.Mission||c.Count<0))return false;
            return true;
        }
    }
}
