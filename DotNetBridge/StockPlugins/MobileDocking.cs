// MobileDocking: configured carrier modules and candidate checks.
// No ForceLand: the original proxy-base launch-position and cross-system
// state restoration must be available before docking is safe.
using System;
using System.Collections.Generic;
using System.Text;
using FLHook.NET;
public sealed class MobileDocking : Plugin {
    private readonly List<string> names=new List<string>();
    private readonly HashSet<uint> modules=new HashSet<uint>();
    private int maxHold;
    private bool enabled,ready,initialized;
    public override void OnLoad(){
        enabled=StockPorts.Enabled("MobileDocking");if(!enabled)return;
        try{
            foreach(var e in GameFiles.ReadIni(StockPorts.Config("dockingmodules.cfg"))){
                if(!StockPorts.Section(e,"Config"))continue;
                if(StockPorts.Key(e,"allowedmodule"))names.Add(IndustryData.Clean(e.Value));
                else if(StockPorts.Key(e,"cargo_capacity_limit"))maxHold=IndustryData.Int(IndustryData.Clean(e.Value),0,100000000);
            }
            Log("MobileDocking candidate: "+names.Count+" module types; capacity limit "+maxHold);
        }catch(Exception e){enabled=false;Log(e.Message);}
    }
    private void Initialize(){
        if(initialized||!enabled)return;initialized=true;
        try{foreach(string n in names)modules.Add(StockPorts.Hash(n));ready=true;}catch(Exception e){Log(e.Message);}
    }
    private int Installed(Player p){
        int n=0;foreach(var c in p.Cargo.Items)if(c.Mounted&&c.Count>0&&modules.Contains(c.ArchetypeId))n++;return n;
    }
    [Command("dockcheck")] public bool Check(Player p){
        if(!enabled)return false;Initialize();if(!ready){p.Reply("Docking configuration unavailable.");return true;}
        int n=Installed(p);p.Reply("Docking modules installed: "+n);
        if(p.Ship==null){p.Reply("Not in space.");return true;}
        Player target=Server.FindByShip(p.Ship.TargetId);
        if(target==null||target.Ship==null){p.Reply("Select a player ship.");return true;}
        uint hold=Archetypes.CargoHoldSize(target.ArchetypeId);
        bool near=target.Location.SystemId==p.Location.SystemId&&StockPorts.Distance(p.Ship.Position,target.Ship.Position)<=1000;
        p.Reply("Target cargo capacity: "+hold+" / "+maxHold+"; within docking range: "+(near?"yes":"no"));
        p.Reply(n>0&&near&&hold<maxHold?"Basic eligibility passed; docking still native.":"Basic eligibility failed.");
        return true;
    }
    public override string OnAdminCommand(string cmd,string a,string b){
        if(!enabled||cmd!="csdockmodules")return null;Initialize();if(!ready)return "ERR Docking config unavailable";
        var t=new StringBuilder();
        foreach(var p in Server.Players)try{int n=Installed(Server.GetPlayer(p.Id));if(n>0)t.AppendLine(p.Name+" installed="+n);}catch(GameApiException){}
        return t.Append("OK").ToString();
    }
}
