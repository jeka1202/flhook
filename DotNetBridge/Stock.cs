using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
namespace FLHook.NET {
    public static class Accounts {
        [DllImport("FLBridge.dll",EntryPoint="FLBridge_StockAccount",ExactSpelling=true,CharSet=CharSet.Unicode,CallingConvention=CallingConvention.StdCall)]
        private static extern int Query(int op,string character,StringBuilder output,uint capacity,out uint number);
        private static string Call(int op,string character,out uint number) {
            if(String.IsNullOrWhiteSpace(character)||character.Length>23||character.IndexOf('\0')>=0)
                throw new ArgumentException("Invalid character name");
            var b=new StringBuilder(32768);
            int code=Query(op,character,b,(uint)b.Capacity,out number);
            if(code!=0)throw new GameApiException(code,"Account query");
            return b.ToString();
        }
        public static string Id(string character){uint unused;return Call(1,character,out unused);}
        public static uint OnlineClient(string character){uint id;Call(2,character,out id);return id;}
        public static string CharacterFileName(string character){uint unused;return Call(4,character,out unused);}
        public static string SaveDirectory(string character){uint unused;return Call(3,character,out unused);}
    }
    public sealed class IniEntry {
        public string Section {get;internal set;}
        public int SectionIndex {get;internal set;}
        public string Key {get;internal set;}
        public string Value {get;internal set;}
    }
    public static class GameFiles {
        public static string ExeDirectory {get{return Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));}}
        public static string PluginConfig(string file){
            if(String.IsNullOrEmpty(file)||Path.GetFileName(file)!=file)throw new ArgumentException("Invalid config name");
            string current=Path.Combine(ExeDirectory,"flhook_plugins",file);
            return File.Exists(current)?current:Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Defaults",file);
        }
        private static string CString(byte[] data,int start) {
            if(start<0||start>=data.Length)throw new InvalidDataException("BINI string offset");
            int end=start;while(end<data.Length&&data[end]!=0)end++;
            if(end==data.Length)throw new InvalidDataException("BINI unterminated string");
            return Encoding.Default.GetString(data,start,end-start);
        }
        private static List<IniEntry> BinaryIni(byte[] data) {
            var result=new List<IniEntry>();
            using(var r=new BinaryReader(new MemoryStream(data,false))) {
                r.ReadBytes(4);if(r.ReadInt32()!=1)throw new InvalidDataException("Unsupported BINI version");
                int table=r.ReadInt32(),index=0;
                if(table<12||table>data.Length)throw new InvalidDataException("Invalid BINI table");
                while(r.BaseStream.Position<table) {
                    string section=CString(data,checked(table+r.ReadUInt16()));
                    int entries=r.ReadUInt16();index++;
                    for(int j=0;j<entries;j++) {
                        string key=CString(data,checked(table+r.ReadUInt16()));
                        int count=r.ReadByte();var values=new List<string>();
                        for(int k=0;k<count;k++) {
                            byte type=r.ReadByte();int bits=r.ReadInt32();
                            if(type==1)values.Add(bits.ToString(CultureInfo.InvariantCulture));
                            else if(type==2)values.Add(BitConverter.ToSingle(BitConverter.GetBytes(bits),0).ToString(CultureInfo.InvariantCulture));
                            else if(type==3)values.Add(CString(data,checked(table+bits)));
                            else throw new InvalidDataException("Unknown BINI value type");
                        }
                        if(r.BaseStream.Position>table)throw new InvalidDataException("BINI entry overlaps table");
                        result.Add(new IniEntry{Section=section,SectionIndex=index,Key=key,Value=String.Join(", ",values.ToArray())});
                        if(result.Count>1000000)throw new InvalidDataException("Too many INI entries");
                    }
                }
            }
            return result;
        }
        public static List<IniEntry> ReadIni(string path) {
            if(!File.Exists(path))return new List<IniEntry>();
            if(new FileInfo(path).Length>64L*1024*1024)throw new InvalidDataException("INI too large");
            byte[] bytes=File.ReadAllBytes(path);
            if(bytes.Length>=4&&Encoding.ASCII.GetString(bytes,0,4)=="BINI")return BinaryIni(bytes);
            var result=new List<IniEntry>();string section="";int index=0;
            using(var r=new StreamReader(new MemoryStream(bytes,false),Encoding.Default,true)){
                string line;
                while((line=r.ReadLine())!=null) {
                    line=line.Trim();if(line.Length==0||line[0]==';'||line[0]=='#')continue;
                    if(line[0]=='['&&line.IndexOf(']')>0){section=line.Substring(1,line.IndexOf(']')-1).Trim();index++;continue;}
                    int eq=line.IndexOf('=');if(eq<1)continue;
                    result.Add(new IniEntry{Section=section,SectionIndex=index,Key=line.Substring(0,eq).Trim(),Value=line.Substring(eq+1).Trim()});
                }
            }
            return result;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        private static extern IntPtr LoadLibraryExW(string file,IntPtr reserved,uint flags);
        [DllImport("kernel32.dll")]private static extern bool FreeLibrary(IntPtr module);
        [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        private static extern int LoadStringW(IntPtr module,uint id,StringBuilder buffer,int size);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        private static extern IntPtr FindResourceW(IntPtr module,IntPtr name,IntPtr type);
        [DllImport("kernel32.dll")]private static extern IntPtr LoadResource(IntPtr module,IntPtr resource);
        [DllImport("kernel32.dll")]private static extern IntPtr LockResource(IntPtr handle);
        [DllImport("kernel32.dll")]private static extern uint SizeofResource(IntPtr module,IntPtr resource);
        private static string[] resources;
        private static string[] ResourceFiles(){
            if(resources!=null)return resources;
            var files=new List<string>{"resources.dll"};
            foreach(var e in ReadIni(Path.Combine(ExeDirectory,"freelancer.ini")))
                if(e.Section.Equals("Resources",StringComparison.OrdinalIgnoreCase)&&e.Key.Equals("DLL",StringComparison.OrdinalIgnoreCase))
                    files.Add(e.Value.Split(';')[0].Trim().Trim('"'));
            resources=files.ToArray();return resources;
        }
        private static IntPtr ResourceModule(uint ids) {
            string[] files=ResourceFiles();uint slot=ids>>16;
            if(slot>=files.Length)return IntPtr.Zero;
            string file=files[slot];
            if(Path.GetFileName(file)!=file||!file.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))return IntPtr.Zero;
            string path=Path.Combine(ExeDirectory,file);
            return File.Exists(path)?LoadLibraryExW(path,IntPtr.Zero,2u):IntPtr.Zero;
        }
        private static readonly Dictionary<uint,string> strings=new Dictionary<uint,string>();
        public static string ResourceString(uint ids) {
            string result;if(strings.TryGetValue(ids,out result))return result;
            IntPtr h=ResourceModule(ids);if(h==IntPtr.Zero)return "";
            try {
                var b=new StringBuilder(2048);
                result=LoadStringW(h,ids&65535,b,b.Capacity)>0?b.ToString():"";
                strings[ids]=result;return result;
            }finally{FreeLibrary(h);}
        }
        public static string Infocard(uint ids) {
            IntPtr h=ResourceModule(ids);if(h==IntPtr.Zero)return "";
            try {
                // Freelancer infocards use resource type 23 (HTML); accept RCDATA too.
                IntPtr r=FindResourceW(h,new IntPtr((int)(ids&65535)),new IntPtr(23));
                if(r==IntPtr.Zero)r=FindResourceW(h,new IntPtr((int)(ids&65535)),new IntPtr(10));
                if(r==IntPtr.Zero)return "";
                uint len=SizeofResource(h,r);if(len==0||len>262144)return "";
                IntPtr data=LockResource(LoadResource(h,r));if(data==IntPtr.Zero)return "";
                byte[] b=new byte[(int)len];Marshal.Copy(data,b,0,b.Length);
                bool unicode=b.Length>3&&((b[0]==255&&b[1]==254)||(b[1]==0&&b[3]==0));
                using(var reader=new StreamReader(new MemoryStream(b,false),unicode?Encoding.Unicode:Encoding.UTF8,true))
                    return reader.ReadToEnd().TrimEnd('\0');
            }finally{FreeLibrary(h);}
        }
    }
}
