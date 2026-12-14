// DroneBays: original drone/bay definitions and mounted-bay availability commands.
// Does not create a ship until the shared NPC spawn/AI ownership adapter is ready.
using System;
using System.Collections.Generic;
using FLHook.NET;
public sealed class DroneBays : Plugin {
    private sealed class Drone {public string Alias,Ship,Loadout;}
    private sealed class Bay {public string Name;public int Launch;public float Range;public readonly List<string> Drones=new List<string>();public readonly HashSet<int> Targets=new HashSet<int>();}
    private readonly Dictionary<string,Drone> drones=new Dictionary<string,Drone>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,Bay> configured=new Dictionary<string,Bay>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<uint,Bay> bays=new Dictionary<uint,Bay>();
    private bool enabled,ready,initialized;
    public override void OnLoad(){
        enabled=StockPorts.Enabled("DroneBays");if(!enabled)return;
        try{
            foreach(var s in IndustryData.Sections(StockPorts.Config("dronebays.cfg"))){
                if(StockPorts.Section(s[0],"DroneArch")){
                    string n=StockPorts.Value(s,"aliasName");
                    if(n.Length==0)throw new FormatException("Missing drone alias");
                    drones[n]=new Drone{Alias=n,Ship=StockPorts.Value(s,"archetype"),Loadout=StockPorts.Value(s,"loadout")};
                }else if(StockPorts.Section(s[0],"BayArch")){
                    string n=StockPorts.Value(s,"equipmentId");if(n.Length==0)throw new FormatException("Missing bay equipmentId");
                    var bay=new Bay{Name=n,Launch=IndustryData.Int(StockPorts.Value(s,"launchtime","0"),0,3600),Range=IndustryData.Float(StockPorts.Value(s,"operationrange","0"),0,1000000)};
                    foreach(var e in s){
                        if(StockPorts.Key(e,"availabledrone"))bay.Drones.Add(IndustryData.Clean(e.Value));
                        else if(StockPorts.Key(e,"validtarget"))bay.Targets.Add(IndustryData.Int(IndustryData.Clean(e.Value),0,10000));
                    }configured[n]=bay;
                }
            }
            Log("DroneBays parsed "+configured.Count+" bays and "+drones.Count+" drones");
        }catch(Exception e){enabled=false;Log("DroneBays config rejected: "+e.Message);}
    }
    private void Initialize(){
        if(initialized||!enabled)return;initialized=true;
        try{
            foreach(var pair in configured){
                foreach(string name in pair.Value.Drones)if(!drones.ContainsKey(name))throw new FormatException("Unknown drone alias "+name);
                bays[StockPorts.Hash(pair.Key)]=pair.Value;
            }ready=true;
        }catch(Exception e){Log("DroneBays unavailable: "+e.Message);}
    }
    private Bay Mounted(Player p){
        foreach(var c in p.Cargo.Items){Bay b;if(c.Mounted&&c.Count>0&&bays.TryGetValue(c.ArchetypeId,out b))return b;}return null;
    }
    [Command("dronetypes")] public bool Types(Player p){
        if(!enabled)return false;Initialize();if(!ready){p.Reply("Drone bay configuration unavailable.");return true;}
        Bay b=Mounted(p);if(b==null){p.Reply("No valid mounted drone bay found");return true;}
        p.Reply("---Valid drones---");foreach(string n in b.Drones)p.Reply(n);
        p.Reply("------------------");return true;
    }
    [Command("dronehelp")] public bool Help(Player p){
        if(!enabled)return false;
        p.Reply("Drone Usage: /dronetypes - Lists all available drone types for your bay.");
        p.Reply("Deploy, recall and AI orders still require the native drone plugin.");return true;
    }
    public override string OnAdminCommand(string cmd,string a,string b){
        if(!enabled||cmd!="csdronevalidate")return null;Initialize();if(!ready)return "ERR Drone definitions unavailable";
        var text=new System.Text.StringBuilder();
        foreach(var d in drones.Values){
            try{text.AppendLine(d.Alias+": "+(Universe.ResolveShip(d.Ship)!=0&&Universe.ResolveLoadout(d.Loadout)!=0?"OK":"invalid archetype/loadout"));}
            catch(GameApiException e){text.AppendLine(d.Alias+": "+e.Message);}
        }return text.ToString();
    }
}
