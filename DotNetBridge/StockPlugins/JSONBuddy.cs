// Managed port of JSONBuddy and Condata by Alley and original contributors.
// Samples only on the game thread; atomic local JSON export, no network upload.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using FLHook.NET;

public sealed class JSONBuddy : Plugin {
    private sealed class Sample {
        public string Name;
        public readonly Queue<uint> Ping=new Queue<uint>(),Loss=new Queue<uint>(),Lag=new Queue<uint>();
        public uint Sent,Failed;public bool HasCounters,HasMovement;
        public long NextLoss,LastSuccess,LastLag;
        public MovementSample LastMovement;
    }
    private readonly Dictionary<uint,Sample> samples=new Dictionary<uint,Sample>();
    private readonly Dictionary<uint,string> ships=new Dictionary<uint,string>(),ids=new Dictionary<uint,string>();
    private readonly List<string> shipNames=new List<string>(),idNames=new List<string>();
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private bool enabled,ready,initialized,pingCommand,includeIp,enforceKick;
    private int pingFrame=30,lossFrame=30,lagFrame=50,lagMinimum=200;
    private int pingKick,fluctKick,lossKick,lagKick,kickThreshold,interval=30;
    private string output;
    private long nextExport;
    public override void OnLoad(){
        try{
            foreach(var e in GameFiles.ReadIni(Path.Combine(GameFiles.ExeDirectory,"FLHook.ini"))){
                string key=e.Key.ToLowerInvariant(),section=e.Section.ToLowerInvariant(),v=IndustryData.Clean(e.Value);
                if(section=="usercommands"&&key=="ping")pingCommand=IndustryData.Yes(v);
                if(section!="kick")continue;
                switch(key){
                    case "pingkickframe":pingFrame=IndustryData.Int(v,1,3600);break;
                    case "losskickframe":lossFrame=IndustryData.Int(v,4,3600);break;
                    case "lagdetectionframe":lagFrame=IndustryData.Int(v,0,2000);break;
                    case "lagdetectionminimum":lagMinimum=IndustryData.Int(v,0,100000);break;
                    case "pingkick":pingKick=IndustryData.Int(v,0,100000);break;
                    case "fluctkick":fluctKick=IndustryData.Int(v,0,100000);break;
                    case "losskick":lossKick=IndustryData.Int(v,0,100);break;
                    case "lagkick":lagKick=IndustryData.Int(v,0,100);break;
                    case "kickthreshold":kickThreshold=IndustryData.Int(v,0,1000000);break;
                }
            }
            output=@"C:\stats\player_status.json";
            foreach(var e in GameFiles.ReadIni(GameFiles.PluginConfig("jsonbuddy.cfg"))){
                if(!e.Section.Equals("General",StringComparison.OrdinalIgnoreCase))continue;
                string v=IndustryData.Clean(e.Value);
                switch(e.Key.ToLowerInvariant()){
                    case "managed_enabled":enabled=IndustryData.Yes(v);break;
                    case "ping":pingCommand=IndustryData.Yes(v);break;
                    case "include_ip":includeIp=IndustryData.Yes(v);break;
                    case "managed_enforce_kick":enforceKick=IndustryData.Yes(v);break;
                    case "interval_seconds":interval=IndustryData.Int(v,1,3600);break;
                    case "output":output=v.Trim('"');break;
                }
            }
            if(!enabled){Log("JSONBuddy disabled; set managed_enabled = yes in jsonbuddy.cfg");return;}
            if(String.IsNullOrWhiteSpace(output))throw new InvalidDataException("Missing JSON output path");
            if(!Path.IsPathRooted(output))output=Path.Combine(DataDirectory,output);
            output=Path.GetFullPath(output);
            foreach(var section in IndustryData.Sections(IndustryData.DataPath(@"ships\shiparch.ini"))){
                string name=IndustryData.Value(section,"nickname");
                if(name.Length>0&&section[0].Section.Equals("Ship",StringComparison.OrdinalIgnoreCase))shipNames.Add(name);
            }
            foreach(var section in IndustryData.Sections(IndustryData.DataPath(@"equipment\misc_equip.ini"))){
                string name=IndustryData.Value(section,"nickname");
                if(name.Length>0&&section[0].Section.Equals("Tractor",StringComparison.OrdinalIgnoreCase))idNames.Add(name);
            }
            Log("JSONBuddy enabled; IP export "+(includeIp?"ON":"OFF")+"; automatic kick "+(enforceKick?"ON":"OFF"));
        }catch(Exception e){enabled=false;Log("JSONBuddy config rejected: "+e.Message);}
    }
    private void Initialize(){
        if(initialized||!enabled)return;initialized=true;
        try{
            foreach(string name in shipNames){try{uint id=Universe.ResolveShip(name);if(id!=0)ships[id]=name;}catch(GameApiException){}}
            foreach(string name in idNames){try{uint id=Universe.ResolveEquipment(name);if(id!=0)ids[id]=name;}catch(GameApiException){}}
            Directory.CreateDirectory(Path.GetDirectoryName(output));ready=true;
            Log("JSONBuddy ready: "+ships.Count+" ships, "+ids.Count+" tractors; "+output);
        }catch(Exception e){Log("JSONBuddy unavailable: "+e.Message);}
    }
    private static void Push(Queue<uint> q,uint value,int size){
        if(size<=0){q.Clear();return;}
        while(q.Count>=size)q.Dequeue();q.Enqueue(value);
    }
    private static uint? Average(Queue<uint> q,int size){
        if(q.Count<size||q.Count==0)return null;
        ulong n=0;foreach(uint v in q)n+=v;return (uint)(n/(uint)q.Count);
    }
    private uint? Ping(Sample s){return Average(s.Ping,pingFrame);}
    private uint? Fluct(Sample s){
        if(s.Ping.Count<pingFrame||s.Ping.Count==0)return null;
        uint previous=0;ulong sum=0;bool first=true;
        foreach(uint v in s.Ping){if(!first)sum+=v>previous?v-previous:previous-v;previous=v;first=false;}
        return (uint)(sum/(uint)s.Ping.Count);
    }
    private uint? Loss(Sample s){return Average(s.Loss,Math.Max(1,lossFrame/4));}
    private uint? Lag(Sample s){
        if(lagFrame==0||s.Lag.Count<lagFrame||clock.ElapsedMilliseconds-s.LastLag>4000)return null;
        int count=0;foreach(uint v in s.Lag)if(v>(uint)lagMinimum)count++;return (uint)(count*100/s.Lag.Count);
    }
    private void ReadLag(Player p,Sample s,uint load,long now){
        if(lagFrame==0)return;
        uint dropped;
        MovementSample[] data=PlayerTelemetry.ReadMovement(p,out dropped);
        uint ship=p.ShipId;
        if(dropped!=0||ship==0||p.EngineState==4){s.Lag.Clear();s.HasMovement=false;return;}
        foreach(var v in data){
            if(v.ShipId!=ship||v.State==7||v.ClientTimestampSeconds<0){s.HasMovement=false;continue;}
            if(s.HasMovement){
                double remote=(v.ClientTimestampSeconds-s.LastMovement.ClientTimestampSeconds)*1000.0;
                double elapsed=v.ArrivalMilliseconds>=s.LastMovement.ArrivalMilliseconds?v.ArrivalMilliseconds-s.LastMovement.ArrivalMilliseconds:-1.0;
                if(remote>0&&remote<=10000&&elapsed>=0&&elapsed<=10000&&s.LastMovement.ShipId==ship){
                    double error=Math.Max(0,Math.Abs(elapsed-remote)-load);
                    Push(s.Lag,(uint)Math.Min(1000000,Math.Floor(error*100/remote)),lagFrame);s.LastLag=now;
                }else{s.Lag.Clear();}
            }
            s.LastMovement=v;s.HasMovement=true;
        }
    }
    private Sample Read(Player p,long now,uint load){
        string name=p.Name;Sample s;
        if(!samples.TryGetValue(p.Id,out s)||s.Name!=name||now-s.LastSuccess>5000){
            s=new Sample{Name=name};samples[p.Id]=s;
        }
        var c=p.Connection;Push(s.Ping,c.PingMilliseconds,pingFrame);
        if(!s.HasCounters||now>=s.NextLoss){
            if(s.HasCounters){
                uint sent=unchecked(c.SentPackets-s.Sent),failed=unchecked(c.FailedPackets-s.Failed);
                // Treat implausible deltas as a counter reset rather than 100% loss.
                if(sent<=10000000&&failed<=10000000)Push(s.Loss,sent==0?0u:(uint)Math.Min(100.0,failed*100.0/sent),Math.Max(1,lossFrame/4));
                else s.Loss.Clear();
            }
            s.HasCounters=true;s.Sent=c.SentPackets;s.Failed=c.FailedPackets;s.NextLoss=now+4000;
        }
        try{ReadLag(p,s,load,now);}catch(GameApiException){s.HasMovement=false;s.Lag.Clear();}
        s.LastSuccess=now;return s;
    }
    private static bool Exceeds(uint? x,int max){return max>0&&x.HasValue&&x.Value>(uint)max;}
    private bool Enforce(Player p,Sample s,uint load){
        if(!enforceKick||load<=(uint)kickThreshold)return false;
        string reason=Exceeds(Loss(s),lossKick)?"High loss":Exceeds(Ping(s),pingKick)?"High ping":Exceeds(Fluct(s),fluctKick)?"High ping fluctuation":Exceeds(Lag(s),lagKick)?"High lag":null;
        if(reason==null)return false;
        // A managed TempBan must confirm persistence before disconnecting.
        if(p.Name==s.Name&&Server.TempBan(p,1)){
            Log("Connection policy: "+s.Name+" - "+reason);
            samples.Remove(p.Id);p.Kick(reason);return true;
        }
        return false;
    }
    private static string Num(uint? n){return n.HasValue?n.Value.ToString(CultureInfo.InvariantCulture):"null";}
    private static string Human(uint? n,string unit){return n.HasValue?n.Value.ToString(CultureInfo.InvariantCulture)+unit:"n/a";}
    private static string Q(string value){
        var b=new StringBuilder("\"");
        foreach(char c in value??""){
            if(c=='"'||c=='\\')b.Append('\\').Append(c);
            else if(c<32||Char.IsSurrogate(c))b.Append("\\u").Append(((int)c).ToString("x4",CultureInfo.InvariantCulture));
            else b.Append(c);
        }
        return b.Append('"').ToString();
    }
    private void Export(){
        var b=new StringBuilder("{\"timestamp\":").Append(Q(DateTime.Now.ToString("yyyyMMdd'T'HHmmss",CultureInfo.InvariantCulture))).Append(",\"players\":{");
        bool first=true;var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var info in Server.Players){
            try{
                Player p=Server.GetPlayer(info.Id);if(p.InCharacterMenu)continue;
                string name=p.Name;if(String.IsNullOrWhiteSpace(name)||seen.Contains(name))continue;
                Sample s;if(!samples.TryGetValue(p.Id,out s)||s.Name!=name||clock.ElapsedMilliseconds-s.LastSuccess>5000)continue;
                string ship,iff="";ships.TryGetValue(p.ArchetypeId,out ship);
                foreach(var c in p.Cargo.Items)if(c.Mounted&&ids.ContainsKey(c.ArchetypeId))iff=ids[c.ArchetypeId];
                string ip=includeIp?p.IPAddress:"",system=Server.SystemNickname(p.Location.SystemId);
                if(!first)b.Append(',');first=false;seen.Add(name);
                b.Append(Q(name)).Append(":{\"system\":").Append(Q(system)).Append(",\"ip\":").Append(Q(ip))
                 .Append(",\"ship\":").Append(Q(ship)).Append(",\"id\":").Append(Q(iff))
                 .Append(",\"ping\":").Append(Num(Ping(s))).Append(",\"loss\":").Append(Num(Loss(s))).Append(",\"lag\":").Append(Num(Lag(s)))
                 .Append(",\"pingfluct\":").Append(Num(Fluct(s))).Append('}');
            }catch(Exception e){Log("JSON export skipped client "+info.Id+": "+e.GetType().Name);}
        }
        b.Append("}}");IndustryData.AtomicText(output,b.ToString());
    }
    [Every(1000)] public void Tick(){
        Initialize();if(!ready)return;
        long now=clock.ElapsedMilliseconds;uint load=Server.Info.Load;var online=new HashSet<uint>();
        foreach(var info in Server.Players){
            try{
                var p=Server.GetPlayer(info.Id);if(p.InCharacterMenu)continue;
                online.Add(p.Id);var s=Read(p,now,load);Enforce(p,s,load);
            }catch(Exception ex){samples.Remove(info.Id);Log("Connection sample skipped client "+info.Id+": "+ex.GetType().Name);}
        }
        foreach(uint id in new List<uint>(samples.Keys))if(!online.Contains(id))samples.Remove(id);
        if(now>=nextExport){nextExport=now+interval*1000L;try{Export();}catch(Exception e){Log("JSON export: "+e.Message);}}
    }
    private string Describe(Player p){
        Sample s;if(!samples.TryGetValue(p.Id,out s)||s.Name!=p.Name||clock.ElapsedMilliseconds-s.LastSuccess>5000)
            return "Ping: n/a Fluct: n/a Loss: n/a Lag: n/a";
        return "Ping: "+Human(Ping(s),"ms")+" Fluct: "+Human(Fluct(s),"ms")+" Loss: "+Human(Loss(s),"%")+" Lag: "+Human(Lag(s),"%");
    }
    [Command("ping")] public bool ShowPing(Player p,string args){
        if(!enabled)return false;
        if(!pingCommand){p.Reply("Command disabled.");return true;}
        if(args.Length!=0){p.Reply("Usage: /ping");return true;}
        p.Reply(Describe(p));return true;
    }
    [Command("pingtarget")] public bool ShowTarget(Player p,string args){
        if(!enabled)return false;
        if(!pingCommand){p.Reply("Command disabled.");return true;}
        if(args.Length!=0){p.Reply("Usage: /pingtarget");return true;}
        try{
            if(p.Location.BaseId!=0||p.ShipId==0){p.Reply("Error: You are docked");return true;}
            uint id=p.Ship.TargetId;if(id==0){p.Reply("Error: No target");return true;}
            var target=Server.FindByShip(id);if(target==null){p.Reply("Error: Target is no player");return true;}
            p.Reply(target.Name+" - "+Describe(target));
        }catch(GameApiException){p.Reply("Target unavailable.");}return true;
    }
    public override string OnAdminCommand(string cmd,string a,string b){
        if(cmd!="getstats"||!enabled)return null;
        var text=new StringBuilder();
        foreach(var info in Server.Players){
            try{
                Player p=Server.GetPlayer(info.Id);Sample s;
                if(p.InCharacterMenu||!samples.TryGetValue(p.Id,out s)||s.Name!=p.Name)continue;
                text.Append("charname=").Append(s.Name).Append(" clientid=").Append(p.Id)
                    .Append(" loss=").Append(Num(Loss(s))).Append(" lag=").Append(Num(Lag(s)))
                    .Append(" pingfluct=").Append(Num(Fluct(s))).Append(" saturation=n/a txqueue=n/a").AppendLine();
            }catch(GameApiException){}
        }return text.Append("OK").ToString();
    }
    public override void OnEvent(GameEvent e){
        if(e.Type==EventType.Connect||e.Type==EventType.Disconnect||e.Type==EventType.CharacterSelect||e.Type==EventType.CharacterDestroyed)
            samples.Remove(e.ClientId);
        else if(e.Type==EventType.PlayerLaunch||e.Type==EventType.BaseEnter||e.Type==EventType.SystemSwitchOut||e.Type==EventType.Death){
            Sample s;if(samples.TryGetValue(e.ClientId,out s)){s.Lag.Clear();s.HasMovement=false;}
        }
    }
}
