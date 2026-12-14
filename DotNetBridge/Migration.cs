// Common infrastructure for the remaining stock plugin ports.
// Never write the original configuration files. All game API calls are on the server thread.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FLHook.NET {
    public static class StockPorts {
        public static bool Enabled(string name){
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PORTS_ENABLED.txt");
            if(!File.Exists(path))return false;
            foreach(string line in File.ReadLines(path)){
                string value=IndustryData.Clean(line);
                if(value.Equals(name,StringComparison.OrdinalIgnoreCase))return true;
            }
            return false;
        }
        public static string Config(string name){
            if(Path.GetFileName(name)!=name)throw new ArgumentException("Invalid config name");
            return Path.Combine(GameFiles.ExeDirectory,"flhook_plugins",name);
        }
        public static bool Key(IniEntry e,string key){return e.Key.Equals(key,StringComparison.OrdinalIgnoreCase);}
        public static bool Section(IniEntry e,string section){return e.Section.Equals(section,StringComparison.OrdinalIgnoreCase);}
        public static string Value(List<IniEntry> s,string key,string fallback=""){
            string v=IndustryData.Value(s,key);return v.Length==0?fallback:v;
        }
        public static uint Hash(string name){
            if(String.IsNullOrWhiteSpace(name))throw new InvalidDataException("Missing nickname");
            uint id=Universe.ResolveNickname(name.Trim());if(id==0)throw new InvalidDataException("Invalid nickname: "+name);return id;
        }
        public static bool HasMounted(Player p,uint id){
            foreach(var item in p.Cargo.Items)if(item.Mounted&&item.Count>0&&item.ArchetypeId==id)return true;
            return false;
        }
        public static HashSet<uint> Mounted(Player p){
            var result=new HashSet<uint>();foreach(var c in p.Cargo.Items)if(c.Mounted&&c.Count>0)result.Add(c.ArchetypeId);return result;
        }
        public static double Distance(Vector3 a,Vector3 b){
            double x=a.X-b.X,y=a.Y-b.Y,z=a.Z-b.Z;return Math.Sqrt(x*x+y*y+z*z);
        }
        public static string SafeLine(string s){return (s??"").Replace('\r',' ').Replace('\n',' ').Replace('\0',' ');}
        public static string Json(string s){
            var b=new StringBuilder("\"");
            foreach(char c in s??""){
                if(c=='"'||c=='\\')b.Append('\\').Append(c);
                else if(c<32||Char.IsSurrogate(c))b.Append("\\u").Append(((int)c).ToString("x4",CultureInfo.InvariantCulture));
                else b.Append(c);
            }return b.Append('"').ToString();
        }
        public static void Local(Player p,string message,double range){
            if(p.Ship==null){p.Reply(message);return;}
            var pos=p.Ship.Position;uint system=p.Location.SystemId;
            foreach(var info in Server.Players){
                try{
                    Player q=Server.GetPlayer(info.Id);
                    if(!q.InCharacterMenu&&q.Ship!=null&&q.Location.SystemId==system&&Distance(pos,q.Ship.Position)<=range)q.SendMessage(message);
                }catch(GameApiException){}
            }
        }
    }
    public static class StockEngine {
        public static bool EquipmentActivationAvailable {get{return Native.One(Op.EquipAvailable).A!=0;}}
        public static void ActivateEquipment(Player player,uint slot,bool active){Native.One(Op.EquipActivate,player.Id,value:active?1:0,item:slot);}
    }
    public sealed class StockGood {
        public uint Id {get;internal set;}
        public string Nickname {get;internal set;}
        public string Category {get;internal set;}
        public uint Hull {get;internal set;}
        public uint Ship {get;internal set;}
    }
    public static class StockGoods {
        private static Dictionary<uint,StockGood> data;
        private static IEnumerable<string> Files(){
            var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            paths.Add(IndustryData.DataPath(@"equipment\goods.ini"));
            paths.Add(IndustryData.DataPath(@"equipment\goods_ships.ini"));
            foreach(var e in GameFiles.ReadIni(Path.Combine(GameFiles.ExeDirectory,"freelancer.ini")))
                if(StockPorts.Section(e,"Data")&&StockPorts.Key(e,"goods"))paths.Add(IndustryData.DataPath(IndustryData.Clean(e.Value).Trim('"')));
            return paths;
        }
        public static void Load(){
            if(data!=null)return;
            var result=new Dictionary<uint,StockGood>();
            foreach(string file in Files())foreach(var s in IndustryData.Sections(file)){
                if(!StockPorts.Section(s[0],"Good"))continue;
                string n=StockPorts.Value(s,"nickname"),cat=StockPorts.Value(s,"category").ToLowerInvariant();
                if(n.Length==0||cat.Length==0)continue;
                uint id=StockPorts.Hash(n);
                if(result.ContainsKey(id))throw new InvalidDataException("Duplicate good "+n);
                var g=new StockGood{Id=id,Nickname=n,Category=cat};
                string hull=StockPorts.Value(s,"hull"),ship=StockPorts.Value(s,"ship");
                if(hull.Length>0)g.Hull=StockPorts.Hash(hull);
                if(ship.Length>0)g.Ship=StockPorts.Hash(ship);
                result[id]=g;
            }
            data=result;
        }
        public static StockGood Find(uint id){Load();StockGood g;return data.TryGetValue(id,out g)?g:null;}
        public static uint ShipForPackage(uint good){
            var g=Find(good);if(g==null||g.Category!="ship"||g.Hull==0)return 0;
            var hull=Find(g.Hull);return hull!=null&&hull.Category=="shiphull"?hull.Ship:0;
        }
    }
}
