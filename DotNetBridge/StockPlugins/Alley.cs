// Alley plugin by Alley: player commands and loadout restriction diagnostics.
// Full docking, NPC, healing, locked-ship and event hooks remain native until verified.
using System;
using System.Collections.Generic;
using FLHook.NET;
public sealed class Alley : Plugin {
    private sealed class Rule {public string Name;public readonly HashSet<int> Classes=new HashSet<int>();public readonly HashSet<uint> Incompatible=new HashSet<uint>();}
    private readonly Dictionary<uint,Rule> items=new Dictionary<uint,Rule>();
    private readonly Dictionary<uint,int> classes=new Dictionary<uint,int>();
    private readonly HashSet<uint> ids=new HashSet<uint>();
    private bool enabled,ready,initialized;
    public override void OnLoad(){enabled=StockPorts.Enabled("Alley");if(enabled)Log("Alley command and loadout audit candidate");}
    private void Initialize(){
        if(initialized||!enabled)return;initialized=true;
        try{
            foreach(var s in IndustryData.Sections(StockPorts.Config("alley_shipclassitems.cfg"))){
                if(!StockPorts.Section(s[0],"itemrestrict"))continue;
                string n=StockPorts.Value(s,"item");if(n.Length==0)continue;var r=new Rule{Name=n};
                foreach(var e in s){
                    if(StockPorts.Key(e,"canmount"))r.Classes.Add(IndustryData.Int(IndustryData.Csv(e.Value)[0],0,10000));
                    else if(StockPorts.Key(e,"nomount"))r.Incompatible.Add(StockPorts.Hash(IndustryData.Csv(e.Value)[0]));
                }items[StockPorts.Hash(n)]=r;
            }
            foreach(var s in IndustryData.Sections(IndustryData.DataPath(@"ships\shiparch.ini"))){
                if(!StockPorts.Section(s[0],"Ship"))continue;
                string n=StockPorts.Value(s,"nickname"),v=StockPorts.Value(s,"ship_class");
                if(n.Length>0&&v.Length>0)classes[StockPorts.Hash(n)]=IndustryData.Int(v,0,10000);
            }
            foreach(var s in IndustryData.Sections(IndustryData.DataPath(@"equipment\misc_equip.ini"))){
                if(!StockPorts.Section(s[0],"Tractor"))continue;
                string n=StockPorts.Value(s,"nickname");if(n.Length>0)ids.Add(StockPorts.Hash(n));
            }
            ready=true;Log("Alley: "+items.Count+" equipment-class rules, "+ids.Count+" licenses");
        }catch(Exception e){Log("Alley config: "+e.Message);}
    }
    private void Check(Player p){
        int cls;var mounted=StockPorts.Mounted(p);bool hasId=false;
        foreach(uint id in mounted)if(ids.Contains(id))hasId=true;
        if(ids.Count>0&&!hasId)Log(p.Name+" has no mounted ID (audit only)");
        if(!classes.TryGetValue(p.ArchetypeId,out cls))return;
        foreach(uint id in mounted){
            Rule r;if(!items.TryGetValue(id,out r))continue;
            if(!r.Classes.Contains(cls))Log(p.Name+" cannot mount "+r.Name+" on class "+cls+" (audit only)");
            foreach(uint other in r.Incompatible)if(mounted.Contains(other))Log(p.Name+" incompatible mounted equipment "+r.Name+"/"+other+" (audit only)");
        }
    }
    [Command("pirate"),Command("pirate*")] public bool Pirate(Player p){
        if(!enabled)return false;Initialize();if(!ready)return false;
        if(p.Location.BaseId==0){p.Reply("ERR Not in base");return true;}
        p.SetReputation("fc_pirate",1f);p.Reply("Do what you want cause a pirate is free, you are a pirate!");
        try{p.PlaySound(StockPorts.Hash("ui_gain_level"));p.PlaySound(StockPorts.Hash("dx_s070x_0801_Jacobi"));}catch(GameApiException){}
        return true;
    }
    [Command("marktarget"),Command("marktarget*")] public bool Mark(Player p){
        if(!enabled)return false;
        if(p.Ship==null||p.Ship.TargetId==0){p.Reply("ERR No target");return true;}
        uint target=p.Ship.TargetId;
        foreach(var member in p.Group)try{var q=Server.GetPlayer(member.Id);if(q.Location.SystemId==p.Location.SystemId)q.MarkObject(target);}catch(GameApiException){}
        p.MarkObject(target);p.Reply("Target marked for group.");return true;
    }
    public override void OnEvent(GameEvent e){
        if(!enabled)return;if(e.Type==EventType.Tick){Initialize();return;}
        if(ready&&(e.Type==EventType.PlayerLaunch||e.Type==EventType.BaseEnter))try{Check(e.Player);}catch(GameApiException){}
    }
}
