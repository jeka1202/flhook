// NPC Control by Alley: original configuration and fleet catalog.
// Spawn and AI orders require the exact ShipInfo/FmtStr and AI personality ABI.
using System;
using System.Collections.Generic;
using System.Text;
using FLHook.NET;
public sealed class NpcControl : Plugin {
    private sealed class Npc {public string Name,Ship,Loadout,Faction;public int Graph;}
    private readonly Dictionary<string,Npc> npcs=new Dictionary<string,Npc>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,Dictionary<string,int>> fleets=new Dictionary<string,Dictionary<string,int>>(StringComparer.OrdinalIgnoreCase);
    private readonly List<uint> names=new List<uint>();
    private bool enabled,ready;
    public override void OnLoad(){
        enabled=StockPorts.Enabled("NpcControl");if(!enabled)return;
        try{
            foreach(var s in IndustryData.Sections(StockPorts.Config("alley_npc.cfg"))){
                if(StockPorts.Section(s[0],"npcs")){
                    foreach(var e in s)if(StockPorts.Key(e,"npc")){
                        var a=IndustryData.Csv(e.Value);if(a.Length<5)throw new FormatException("NPC entry requires five fields");
                        npcs[a[0]]=new Npc{Name=a[0],Ship=a[1],Loadout=a[2],Faction=a[3],Graph=IndustryData.Int(a[4],0,100)};
                    }
                }else if(StockPorts.Section(s[0],"fleet")){
                    string name=StockPorts.Value(s,"fleetname");if(name.Length==0)throw new FormatException("Missing fleet name");
                    var members=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
                    foreach(var e in s)if(StockPorts.Key(e,"fleetmember")){
                        var a=IndustryData.Csv(e.Value);if(a.Length!=2)throw new FormatException("Invalid fleet member");
                        members[a[0]]=IndustryData.Int(a[1],1,10000);
                    }fleets[name]=members;
                }else if(StockPorts.Section(s[0],"names")){
                    foreach(var e in s)if(StockPorts.Key(e,"name"))names.Add((uint)IndustryData.Int(IndustryData.Clean(e.Value),1,Int32.MaxValue));
                }
            }
            ready=true;Log("NPC catalog: "+npcs.Count+" types, "+fleets.Count+" fleets; spawn/AI calls not migrated");
        }catch(Exception e){Log("NPC configuration rejected: "+e.Message);}
    }
    public override string OnAdminCommand(string cmd,string a,string b){
        if(!enabled||!ready)return null;
        if(cmd=="fleetlist"){
            var t=new StringBuilder("Available fleets: "+fleets.Count).AppendLine();
            var keys=new List<string>(fleets.Keys);keys.Sort(StringComparer.OrdinalIgnoreCase);
            foreach(string name in keys)t.Append('|').AppendLine(name);
            return t.Append("OK").ToString();
        }
        if(cmd=="csnpcvalidate"){
            var t=new StringBuilder();
            foreach(var pair in npcs){
                try{
                    var n=pair.Value;
                    uint ship=Universe.ResolveShip(n.Ship),loadout=Universe.ResolveLoadout(n.Loadout),faction=Industry.ReputationGroup(n.Faction);
                    t.AppendLine(n.Name+": "+(ship!=0&&loadout!=0&&faction!=0xffffffff?"OK":"invalid identifier"));
                }catch(Exception e){t.AppendLine(pair.Key+": "+e.Message);}
            }
            foreach(var fleet in fleets)foreach(string member in fleet.Value.Keys)if(!npcs.ContainsKey(member))t.AppendLine("Missing NPC in fleet "+fleet.Key+": "+member);
            return t.ToString();
        }
        return null;
    }
}
