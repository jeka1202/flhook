// Managed counterpart of HookExtension Plugin by Cannon.
// FLS1 decoder from flcodec.c (c) 2003 Jor <flcodec@jors.net>;
// algorithm discovered by Sherlog <sherlog@t-online.de>.
// Free to copy, store and use as long as this copyright note remains intact.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FLHook.NET {
    public sealed class POBEventData {
        public string EventId {get;private set;}
        public int Count {get;private set;}
        internal POBEventData(string id,int count){EventId=id;Count=count;}
    }
    // Native HookExt's [flhook] data is imported read-only. All subsequent writes
    // go to a separate, versioned file, never to an active FL character save.
    public static class HookExt {
        private const string Header="FLHOOK.NET HOOKEXT 1";
        private const long MaximumFile=16*1024*1024;
        private static readonly Encoding Utf8=new UTF8Encoding(false,true);
        private static readonly object busLock=new object();
        private static readonly Dictionary<uint,POBEventData> transfers=new Dictionary<uint,POBEventData>();
        private static readonly Dictionary<uint,string> miningObjects=new Dictionary<uint,string>();
        private static void CheckKey(string key) {
            if(String.IsNullOrWhiteSpace(key)||key.Length>256||key.IndexOfAny(new[]{'\0','\r','\n'})>=0)
                throw new ArgumentException("Invalid HookExt key");
        }
        private static void CheckValue(string value) {
            if(value==null||value.Length>65536)throw new ArgumentException("Invalid HookExt value");
        }
        private static void CheckPath(string path){
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("HookExt reparse point rejected");
        }
        private static string CharacterPath(string name) {
            string folder=Path.GetFullPath(Accounts.SaveDirectory(name));
            CheckPath(folder);
            string file=Accounts.CharacterFileName(name);
            if(String.IsNullOrEmpty(file)||Path.GetFileName(file)!=file||file=="."||file==".."||
               file.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                throw new IOException("Invalid character filename");
            string path=Path.Combine(folder,file+".fl");
            if(!File.Exists(path))throw new FileNotFoundException("Character save missing");
            CheckPath(path);return path;
        }
        private static string ReadSave(string path) {
            CheckPath(path);
            if(new FileInfo(path).Length>MaximumFile)throw new InvalidDataException("Character save too large");
            byte[] b=File.ReadAllBytes(path);
            if(b.Length>=4&&b[0]==70&&b[1]==76&&b[2]==83&&b[3]==49){
                string key="Gene";var result=new byte[b.Length-4];
                for(int i=0;i<result.Length;i++)result[i]=(byte)(b[i+4]^(((key[i%4]+i)&255)|128));
                b=result;
            }
            return Encoding.Default.GetString(b);
        }
        private static string Encode(string v){return Convert.ToBase64String(Utf8.GetBytes(v));}
        private static string Decode(string v){return Utf8.GetString(Convert.FromBase64String(v));}
        private static Dictionary<string,string> Import(string path){
            var result=new Dictionary<string,string>(StringComparer.Ordinal);
            bool hook=false;
            using(var r=new StringReader(ReadSave(path))){
                string line;
                while((line=r.ReadLine())!=null){
                    line=line.Trim();
                    if(line.Length==0||line[0]==';'||line[0]=='#')continue;
                    if(line[0]=='['&&line.EndsWith("]")){hook=line.Equals("[flhook]",StringComparison.OrdinalIgnoreCase);continue;}
                    if(!hook)continue;
                    int eq=line.IndexOf('=');if(eq<1)continue;
                    string key=line.Substring(0,eq).Trim(),value=line.Substring(eq+1).Trim();
                    CheckKey(key);CheckValue(value);result[key]=value;
                    if(result.Count>4096)throw new InvalidDataException("Too many HookExt keys");
                }
            }
            return result;
        }
        private static void Persist(string file,Dictionary<string,string> data){
            var b=new StringBuilder(Header).AppendLine();
            foreach(var pair in data)b.Append(Encode(pair.Key)).Append('\t').Append(Encode(pair.Value)).AppendLine();
            if(Utf8.GetByteCount(b.ToString())>MaximumFile)throw new InvalidDataException("HookExt store too large");
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var writer=new StreamWriter(stream,Utf8)){writer.Write(b.ToString());writer.Flush();stream.Flush(true);}
                if(File.Exists(file)){CheckPath(file);File.Replace(temp,file,null);}
                else File.Move(temp,file);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        private static Dictionary<string,string> ReadStore(string file){
            CheckPath(file);
            if(new FileInfo(file).Length>MaximumFile)throw new InvalidDataException("HookExt store too large");
            var result=new Dictionary<string,string>(StringComparer.Ordinal);
            using(var r=new StreamReader(file,Utf8,false)){
                if(r.ReadLine()!=Header)throw new InvalidDataException("Unrecognized HookExt store");
                string line;
                while((line=r.ReadLine())!=null){
                    var p=line.Split('\t');if(p.Length!=2)throw new InvalidDataException("Damaged HookExt record");
                    string key=Decode(p[0]),value=Decode(p[1]);CheckKey(key);CheckValue(value);
                    result.Add(key,value);if(result.Count>4096)throw new InvalidDataException("Too many HookExt keys");
                }
            }return result;
        }
        private static Dictionary<string,string> Open(string name,out string file){
            string save=CharacterPath(name);file=save+".hookextnet";
            if(File.Exists(file))return ReadStore(file);
            var data=Import(save);Persist(file,data);return data;
        }
        private static string Name(uint client){
            var p=Server.GetPlayer(client);
            if(p.InCharacterMenu||String.IsNullOrWhiteSpace(p.Name))throw new InvalidOperationException("Character not selected");
            return p.Name;
        }
        public static void ImportCharacter(string name){string file;Open(name,out file);}
        public static string IniGetS(string name,string key){
            CheckKey(key);string file,value;
            return Open(name,out file).TryGetValue(key,out value)?value:"";
        }
        public static string IniGetS(uint client,string key){return IniGetS(Name(client),key);}
        public static void IniSetS(string name,string key,string value){
            CheckKey(key);CheckValue(value);string file;
            var d=Open(name,out file);if(d.Count>=4096&&!d.ContainsKey(key))throw new InvalidDataException("Too many HookExt keys");
            d[key]=value;Persist(file,d);
        }
        public static void IniSetS(uint client,string key,string value){IniSetS(Name(client),key,value);}
        private static string ToWideHex(string s){
            CheckValue(s);if(s.Length>16384)throw new ArgumentException("Wide value too large");
            var b=new StringBuilder(s.Length*4);
            foreach(char c in s)b.Append(((uint)c).ToString("X4",CultureInfo.InvariantCulture));
            return b.ToString();
        }
        private static string FromWideHex(string s){
            if(s.Length%4!=0)throw new InvalidDataException("Invalid HookExt UTF16 hex");
            var b=new StringBuilder(s.Length/4);
            for(int i=0;i<s.Length;i+=4)b.Append((char)UInt16.Parse(s.Substring(i,4),NumberStyles.HexNumber,CultureInfo.InvariantCulture));
            return b.ToString();
        }
        public static string IniGetWS(string name,string key){return FromWideHex(IniGetS(name,key));}
        public static string IniGetWS(uint client,string key){return IniGetWS(Name(client),key);}
        public static uint IniGetI(string name,string key){uint n;return UInt32.TryParse(IniGetS(name,key),NumberStyles.Integer,CultureInfo.InvariantCulture,out n)?n:0;}
        public static uint IniGetI(uint client,string key){return IniGetI(Name(client),key);}
        public static bool IniGetB(string name,string key){return IniGetS(name,key)=="yes";}
        public static bool IniGetB(uint client,string key){return IniGetB(Name(client),key);}
        public static float IniGetF(string name,string key){float n;return Single.TryParse(IniGetS(name,key),NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&!Single.IsNaN(n)&&!Single.IsInfinity(n)?n:0;}
        public static float IniGetF(uint client,string key){return IniGetF(Name(client),key);}
        public static void IniSetWS(string name,string key,string v){IniSetS(name,key,ToWideHex(v));}
        public static void IniSetWS(uint client,string key,string v){IniSetWS(Name(client),key,v);}
        public static void IniSetI(string name,string key,uint v){IniSetS(name,key,v.ToString(CultureInfo.InvariantCulture));}
        public static void IniSetI(uint client,string key,uint v){IniSetI(Name(client),key,v);}
        public static void IniSetB(string name,string key,bool v){IniSetS(name,key,v?"yes":"no");}
        public static void IniSetB(uint client,string key,bool v){IniSetB(Name(client),key,v);}
        public static void IniSetF(string name,string key,float v){if(Single.IsNaN(v)||Single.IsInfinity(v))throw new ArgumentException("Invalid float");IniSetS(name,key,v.ToString("F2",CultureInfo.InvariantCulture));}
        public static void IniSetF(uint client,string key,float v){IniSetF(Name(client),key,v);}
        public static void AddPOBEventData(uint client,string id,int count){
            if(client<1||client>249||String.IsNullOrWhiteSpace(id)||id.Length>256||count<0)throw new ArgumentException("Invalid POB event");
            lock(busLock)transfers[client]=new POBEventData(id,count);
        }
        public static void ClearPOBEventData(){lock(busLock)transfers.Clear();}
        public static Dictionary<uint,POBEventData> RequestPOBEventData(){
            lock(busLock){var copy=new Dictionary<uint,POBEventData>(transfers);transfers.Clear();return copy;}
        }
        public static void AddMiningObj(uint obj,string basename){
            if(obj==0||String.IsNullOrWhiteSpace(basename)||basename.Length>256)throw new ArgumentException("Invalid mining object");
            lock(busLock){if(miningObjects.Count>=10000&&!miningObjects.ContainsKey(obj))throw new InvalidOperationException("Mining object registry full");miningObjects[obj]=basename;}
        }
        public static void ClearMiningObjData(){lock(busLock)miningObjects.Clear();}
        public static Dictionary<uint,string> GetMiningEventObjs(){lock(busLock)return new Dictionary<uint,string>(miningObjects);}
        public static void ClearClient(uint client){lock(busLock)transfers.Remove(client);}
    }
}
