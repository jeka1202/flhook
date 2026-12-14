// Event plugin by Alley: compatible event definition/status import and combat matching.
// Observation only. Never credits a player or edits the native event status/tracker files.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FLHook.NET;
public sealed class Events : Plugin {
    private sealed class Definition {
        public string Id,Name,Type,Url;
        public int Maximum,Current,PlayerPoints,PlayerCash;
        public bool CommodityReward;
        public readonly List<string> Systems=new List<string>(),Allowed=new List<string>(),Targets=new List<string>();
        public readonly HashSet<uint> SystemIds=new HashSet<uint>(),AllowedIds=new HashSet<uint>(),TargetIds=new HashSet<uint>();
    }
    private readonly Dictionary<string,Definition> data=new Dictionary<string,Definition>(StringComparer.OrdinalIgnoreCase);
    private bool enabled,ready,initialized;
    public override void OnLoad(){
        enabled=StockPorts.Enabled("Events");if(!enabled)return;
        try{
            foreach(var s in IndustryData.Sections(StockPorts.Config("events.cfg"))){
                if(StockPorts.Section(s[0],"config")){
                    if(!IndustryData.Yes(StockPorts.Value(s,"enabled","yes")))enabled=false;
                    continue;
                }
                string type=s[0].Section;
                if(!type.Equals("TradeEvent",StringComparison.OrdinalIgnoreCase)&&!type.Equals("CombatEvent",StringComparison.OrdinalIgnoreCase)&&!type.Equals("MiningEvent",StringComparison.OrdinalIgnoreCase))continue;
                var d=new Definition{Id=StockPorts.Value(s,"id"),Name=StockPorts.Value(s,"name"),Type=type,Url=StockPorts.Value(s,"url"),Maximum=IndustryData.Int(StockPorts.Value(s,"objectivemax","0"),0,Int32.MaxValue),CommodityReward=IndustryData.Yes(StockPorts.Value(s,"commodityreward","no"))};
                if(d.Id.Length==0)throw new FormatException("Missing event ID");
                foreach(var e in s){
                    if(StockPorts.Key(e,"system"))d.Systems.Add(IndustryData.Clean(e.Value));
                    else if(StockPorts.Key(e,"allowedid"))d.Allowed.Add(IndustryData.Clean(e.Value));
                    else if(StockPorts.Key(e,"targetid"))d.Targets.Add(IndustryData.Clean(e.Value));
                    else if(StockPorts.Key(e,"bonusplayer")){
                        var a=IndustryData.Csv(e.Value);
                        if(a.Length>=2){d.PlayerCash=IndustryData.Int(a[0],0,Int32.MaxValue);d.PlayerPoints=IndustryData.Int(a[1],0,Int32.MaxValue);}
                    }
                }
                data.Add(d.Id,d);
            }
            foreach(var s in IndustryData.Sections(StockPorts.Config("events_status.cfg"))){
                Definition d;
                if(data.TryGetValue(StockPorts.Value(s,"id"),out d))d.Current=Math.Min(d.Maximum,IndustryData.Int(StockPorts.Value(s,"currentcount","0"),0,Int32.MaxValue));
            }
            Log("Event catalog: "+data.Count+" events; status imported, combat eligibility audit only");
        }catch(Exception e){enabled=false;Log("Event config: "+e.Message);}
    }
    private void Initialize(){
        if(initialized||!enabled)return;initialized=true;
        try{
            foreach(var d in data.Values){
                foreach(string n in d.Systems)d.SystemIds.Add(StockPorts.Hash(n));
                foreach(string n in d.Allowed)d.AllowedIds.Add(StockPorts.Hash(n));
                foreach(string n in d.Targets)d.TargetIds.Add(StockPorts.Hash(n));
            }ready=true;
        }catch(Exception e){Log(e.Message);}
    }
    private static bool Has(HashSet<uint> mounted,HashSet<uint> rules){foreach(uint n in mounted)if(rules.Contains(n))return true;return false;}
    public override void OnEvent(GameEvent e){
        if(!enabled)return;if(e.Type==EventType.Tick){Initialize();return;}
        if(!ready||e.Type!=EventType.Death||e.ClientId==0||e.A==0||e.ClientId==e.A)return;
        try{
            Player killer=Server.GetPlayer(e.A),victim=e.Player;
            var k=StockPorts.Mounted(killer);var v=StockPorts.Mounted(victim);
            foreach(var d in data.Values){
                if(!d.Type.Equals("CombatEvent",StringComparison.OrdinalIgnoreCase)||d.Current>=d.Maximum||!d.SystemIds.Contains(e.B)||!Has(k,d.AllowedIds)||!Has(v,d.TargetIds))continue;
                int points=Math.Min(d.Maximum-d.Current,d.PlayerPoints);
                Log("Combat candidate "+d.Id+" "+killer.Name+" -> "+victim.Name+" points="+points+" reward="+d.PlayerCash+" (no payout)");
                File.AppendAllText(Path.Combine(DataDirectory,"combat-audit.log"),DateTime.UtcNow.ToString("O")+" "+StockPorts.SafeLine(d.Id)+" "+StockPorts.SafeLine(killer.Name)+" "+StockPorts.SafeLine(victim.Name)+" "+points+Environment.NewLine);
                break;
            }
        }catch(Exception ex){Log("Event audit: "+ex.Message);}
    }
    public override string OnAdminCommand(string cmd,string a,string b){
        if(!enabled||cmd!="csevents")return null;
        var t=new StringBuilder("Imported event status (read-only)").AppendLine();
        foreach(var d in data.Values)t.AppendLine(d.Type+" "+d.Id+" "+d.Current+"/"+d.Maximum+" "+d.Name);
        return t.ToString();
    }
}
