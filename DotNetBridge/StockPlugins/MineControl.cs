// Mining Control port (original by Cannon). Server-side loot zone, no client-supplied
// positions, loot IDs, or counts. No engine memory patches.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using FLHook.NET;

public sealed class MineControl : Plugin {
    private sealed class Rule {
        public string Name,Replacement;
        public double Factor,Reserve,Maximum,Recharge,Mined;
        public uint Loot;
    }
    private sealed class Bonus {
        public string[] Fields;
        public uint Loot,Faction;
        public bool Any;
        public float Factor;
        public readonly HashSet<uint> Ships=new HashSet<uint>(),Items=new HashSet<uint>(),Guns=new HashSet<uint>();
    }
    private sealed class Pending {public uint Ship,Zone,System;public int Count;public long Until,Window;public int Hits;}
    private readonly Dictionary<uint,Rule> zones=new Dictionary<uint,Rule>();
    private readonly List<Rule> configured=new List<Rule>();
    private readonly List<Bonus> bonuses=new List<Bonus>();
    private readonly HashSet<string> shipNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase),gunNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<uint> guns=new HashSet<uint>();
    private readonly Dictionary<uint,Pending> pending=new Dictionary<uint,Pending>();
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private readonly Random random=new Random();
    private bool enabled,initialized,ready,dirty;
    private float generic=1;
    private long lastRecharge,lastSave;
    private int maxHits=8;
    private string stats;
    public override void OnLoad(){
        string path=GameFiles.PluginConfig("minecontrol.cfg");
        stats=Path.Combine(DataDirectory,"mining_stats.txt");
        if(!File.Exists(path))return;
        string section="";
        try{
            foreach(string raw in File.ReadLines(path)){
                string line=IndustryData.Clean(raw);if(line.Length==0||line[0]=='#')continue;
                if(line[0]=='['&&line.EndsWith("]")){section=line.Substring(1,line.Length-2).ToLowerInvariant();continue;}
                if(section=="mininggeneral"){
                    int eq=line.IndexOf('=');if(eq<1)continue;
                    string key=line.Substring(0,eq).Trim().ToLowerInvariant(),v=line.Substring(eq+1).Trim();
                    if(key=="managed_enabled")enabled=IndustryData.Yes(v);
                    else if(key=="genericfactor")generic=IndustryData.Float(v,0,100);
                    else if(key=="maxhitspersecond")maxHits=IndustryData.Int(v,1,100);
                    continue;
                }
                var a=IndustryData.Csv(line);
                if(section=="playerbonus"&&a.Length>=4)bonuses.Add(new Bonus{Fields=a,Factor=IndustryData.Float(a[1],0,100)});
                if(section=="zonebonus"&&a.Length>=2){
                    double recharge=1000,maximum=100000;
                    if(a.Length>3&&a[3].Length>0)recharge=IndustryData.Float(a[3],0,100000000);
                    if(a.Length>4&&a[4].Length>0)maximum=IndustryData.Float(a[4],1,100000000);
                    configured.Add(new Rule{Name=a[0],Factor=IndustryData.Float(a[1],0,100),Replacement=a.Length>2?a[2]:"",Maximum=maximum,Reserve=maximum,Recharge=recharge});
                }
            }
            if(!enabled){Log("MineControl disabled; set managed_enabled = yes for testing");return;}
            foreach(string f in IndustryData.EquipmentFiles())foreach(var s in IndustryData.Sections(f)){
                string name=IndustryData.Value(s,"nickname");
                if(name.Length>0&&s[0].Section.Equals("Gun",StringComparison.OrdinalIgnoreCase))gunNames.Add(name);
            }
            var ships=new HashSet<string>(StringComparer.OrdinalIgnoreCase){IndustryData.DataPath(@"ships\shiparch.ini")};
            foreach(var e in GameFiles.ReadIni(Path.Combine(GameFiles.ExeDirectory,"freelancer.ini")))
                if(e.Section.Equals("Data",StringComparison.OrdinalIgnoreCase)&&e.Key.Equals("ships",StringComparison.OrdinalIgnoreCase))ships.Add(IndustryData.DataPath(IndustryData.Clean(e.Value).Trim('"')));
            foreach(string f in ships)foreach(var s in IndustryData.Sections(f)){
                string n=IndustryData.Value(s,"nickname");if(n.Length>0&&s[0].Section.Equals("Ship",StringComparison.OrdinalIgnoreCase))shipNames.Add(n);
            }
            Log("Loaded "+bonuses.Count+" player bonuses and "+configured.Count+" configured zones");
        }catch(Exception e){enabled=false;Log("Mining config rejected: "+e.Message);}
    }
    private uint Equip(string name){try{return Universe.ResolveEquipment(name);}catch(GameApiException){return 0;}}
    private void Initialize(){
        if(initialized||!enabled)return;initialized=true;
        try{
            if(!Industry.Available){Log("MineControl unavailable: common.dll ABI not approved");return;}
            foreach(string name in gunNames){uint id=Equip(name);if(id!=0)guns.Add(id);}
            foreach(var r in configured){
                uint id=Universe.ResolveNickname(r.Name);
                if(id==0||zones.ContainsKey(id))throw new InvalidDataException("Unknown or duplicate zone: "+r.Name);
                if(r.Replacement.Length>0){r.Loot=Equip(r.Replacement);if(r.Loot==0||!Market.IsCommodity(r.Loot))throw new InvalidDataException("Invalid replacement loot");}
                zones[id]=r;
            }
            foreach(var b in bonuses){
                var a=b.Fields;
                b.Loot=Equip(a[0]);b.Any=a[2]=="*"||a[2].Length==0;
                if(!b.Any){try{b.Faction=Industry.ReputationGroup(a[2]);}catch(GameApiException){b.Loot=0;continue;}}
                if(b.Loot==0)continue;
                for(int i=3;i<a.Length;i++){
                    if(a[i].Length==0)continue;
                    if(shipNames.Contains(a[i])){
                        try{uint id=Universe.ResolveShip(a[i]);if(id!=0)b.Ships.Add(id);else b.Loot=0;}catch(GameApiException){b.Loot=0;}
                    }else{
                        uint id=Equip(a[i]);if(id==0){b.Loot=0;continue;}
                        if(gunNames.Contains(a[i])){
                            try{b.Guns.Add(Industry.Launcher(id).Projectile);}catch(GameApiException){b.Loot=0;}
                        }else b.Items.Add(id);
                    }
                }
                if(b.Ships.Count==0||b.Guns.Count==0)b.Loot=0;
            }
            if(File.Exists(stats))foreach(string line in File.ReadLines(stats)){
                var x=IndustryData.Csv(line);uint id;
                if(x.Length!=3||!UInt32.TryParse(x[0],out id)||id==0)continue;
                Rule r;if(!zones.TryGetValue(id,out r)){
                    r=new Rule{Name=id.ToString(),Factor=.25,Maximum=100000,Reserve=100000,Recharge=1000};zones[id]=r;
                }
                r.Reserve=Math.Min(r.Maximum,IndustryData.Float(x[1],0,100000000));
                r.Mined=IndustryData.Float(x[2],0,Single.MaxValue);
            }
            ready=true;lastRecharge=lastSave=clock.ElapsedMilliseconds;Log("MineControl ready");
        }catch(Exception e){Log("Mining unavailable: "+e.Message);}
    }
    private Rule Zone(MiningZone z){
        Rule r;if(zones.TryGetValue(z.Id,out r))return r;
        // Original generic factor is 0.25 for nonconfigured zones. Give them bounded reserves too.
        r=new Rule{Name=z.Id.ToString(),Factor=.25,Maximum=100000,Reserve=100000,Recharge=1000};zones[z.Id]=r;return r;
    }
    private void Save(){
        if(!dirty)return;
        var b=new StringBuilder("[Zones]\n");
        foreach(var z in zones)b.Append(z.Key).Append(", ").Append(z.Value.Reserve.ToString("R",CultureInfo.InvariantCulture)).Append(", ").Append(z.Value.Mined.ToString("R",CultureInfo.InvariantCulture)).AppendLine();
        IndustryData.AtomicText(stats,b.ToString());dirty=false;
    }
    [Every(1000)] public void Tick(){
        if(!enabled)return;Initialize();if(!ready)return;
        long now=clock.ElapsedMilliseconds;
        double elapsed=(now-lastRecharge)/60000.0;lastRecharge=now;
        if(elapsed>0)foreach(var z in zones.Values){
            double n=Math.Min(z.Maximum,z.Reserve+z.Recharge*elapsed);
            if(n!=z.Reserve){z.Reserve=n;dirty=true;}
        }
        if(now-lastSave>=60000){lastSave=now;try{Save();}catch(Exception e){Log("Mining stats: "+e.Message);}}
    }
    [Command("miningstatus")] public void Status(Player p){
        Initialize();
        if(!ready){p.Reply("MineControl "+(enabled?"unavailable: common.dll ABI/config":"disabled"));return;}
        try{var z=Industry.Zone(p);if(z==null){p.Reply("No lootable asteroid zone here.");return;}
            var r=Zone(z);p.Reply("Mining zone "+r.Name+": "+(long)r.Reserve+" / "+(long)r.Maximum+" reserve, "+(long)r.Mined+" mined.");
        }catch(Exception e){Log("Zone query: "+e.Message);p.Reply("Mining zone unavailable.");}
    }
    public override bool OnMiningRequest(Player p){
        if(!ready)return false;
        try{
            if(p.InCharacterMenu||p.Location.BaseId!=0||p.ShipId==0)return true;
            MiningZone z=Industry.Zone(p);if(z==null)return true;
            long now=clock.ElapsedMilliseconds;Pending a;
            if(!pending.TryGetValue(p.Id,out a)||a.Ship!=p.ShipId||a.Zone!=z.Id||a.System!=z.SystemId){
                a=new Pending{Ship=p.ShipId,Zone=z.Id,System=z.SystemId};pending[p.Id]=a;
            }
            if(now>a.Until)a.Count=0;
            a.Count=Math.Min(8,a.Count+4);a.Until=now+2000;
        }catch(Exception e){Log("Mining request rejected: "+e.Message);}
        return true;
    }
    private bool MountedProjectile(CargoInfo cargo,uint projectile,HashSet<uint> mounted){
        bool valid=false;
        foreach(var c in cargo.Items)if(c.Mounted&&c.Count>0){
            mounted.Add(c.ArchetypeId);
            if(guns.Contains(c.ArchetypeId)){
                try{if(Industry.Launcher(c.ArchetypeId).Projectile==projectile)valid=true;}catch(GameApiException){}
            }
        }
        return valid;
    }
    private float PlayerBonus(Player p,uint loot,uint projectile,HashSet<uint> mounted,out bool matched){
        matched=false;uint ship=p.ArchetypeId;uint faction=Industry.Affiliation(p);
        foreach(var b in bonuses){
            if(b.Loot!=loot||(!b.Any&&b.Faction!=faction)||!b.Ships.Contains(ship)||!b.Guns.Contains(projectile))continue;
            bool valid=true;foreach(uint item in b.Items)if(!mounted.Contains(item)){valid=false;break;}
            if(valid){matched=true;return b.Factor;}
        }return .5f;
    }
    public override bool OnMiningCollision(Player p,uint projectile){
        if(!ready)return false;
        try{
            Pending a;long now=clock.ElapsedMilliseconds;
            if(!pending.TryGetValue(p.Id,out a)||a.Count<=0||now>a.Until||p.ShipId!=a.Ship||p.Location.BaseId!=0)return true;
            a.Count--;if(now-a.Window>=1000){a.Window=now;a.Hits=0;}
            if(++a.Hits>maxHits)return true;
            MiningZone z=Industry.Zone(p);if(z==null||z.Id!=a.Zone||z.SystemId!=a.System)return true;
            var mounted=new HashSet<uint>();if(!MountedProjectile(p.Cargo,projectile,mounted))return true;
            Rule r=Zone(z);uint loot=r.Loot==0?z.Commodity:r.Loot;
            if(r.Reserve<1||!Market.IsCommodity(loot))return true;
            bool matched;float bonus=PlayerBonus(p,loot,projectile,mounted,out matched);
            int count=(int)Math.Min(Math.Min(100000,r.Reserve),Math.Floor(random.NextDouble()*generic*r.Factor*(r.Reserve/r.Maximum)*bonus*z.MaximumDrop));
            if(count<=0)return true;
            Player receiver=p;
            if(matched&&p.Ship!=null){
                Player target=Server.FindByShip(p.Ship.TargetId);
                if(target!=null&&target.Id!=p.Id&&target.Location.BaseId==0&&target.Location.SystemId==z.SystemId&&target.Ship!=null){
                    Vector3 x=p.Ship.Position,y=target.Ship.Position;
                    double dx=x.X-y.X,dy=x.Y-y.Y,dz=x.Z-y.Z;
                    if(dx*dx+dy*dy+dz*dz<1000000)receiver=target;
                }
            }
            float volume=Industry.Volume(loot),hold=receiver.RemainingHold;
            if(float.IsNaN(hold)||float.IsInfinity(hold)||hold<0)return true;
            if(volume>0)count=Math.Min(count,(int)Math.Min(100000,Math.Floor(hold/volume)));
            if(count<=0||!IndustryData.SafeStack(receiver.Cargo,loot))return true;
            // Reserve is charged only after successful server-side grant.
            Industry.AwardOre(receiver,loot,(uint)count);
            r.Reserve-=count;r.Mined+=count;dirty=true;
        }catch(Exception e){Log("Mining collision rejected: "+e.Message);}
        return true;
    }
    public override void OnEvent(GameEvent e){
        if(e.Type==EventType.Connect||e.Type==EventType.Disconnect||e.Type==EventType.CharacterSelect||e.Type==EventType.PlayerLaunch||e.Type==EventType.BaseEnter||e.Type==EventType.Death||e.Type==EventType.SystemSwitchOut)pending.Remove(e.ClientId);
        if(e.Type==EventType.Shutdown){try{Save();}catch(Exception ex){Log(ex.Message);}}
    }
    public override void OnUnload(){pending.Clear();try{Save();}catch(Exception e){Log("Mining stats: "+e.Message);}}
}
