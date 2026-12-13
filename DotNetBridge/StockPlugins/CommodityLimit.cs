// Port of CommodityLimit by Alley. Purchase denial is paired with the
// native request sequence guard; no cargo/credit edits after the fact.
using System;
using System.Collections.Generic;
using System.IO;
using FLHook.NET;

public sealed class CommodityLimit : Plugin {
    private sealed class Rule {
        public string Good;
        public readonly List<string> Ships=new List<string>();
        public readonly List<string> Tags=new List<string>();
        public readonly HashSet<uint> ShipIds=new HashSet<uint>();
    }
    private readonly List<Rule> rules=new List<Rule>();
    private readonly Dictionary<uint,Rule> resolved=new Dictionary<uint,Rule>();
    private bool enabled,ready,invalid;
    public override void OnLoad() {
        string path=GameFiles.PluginConfig("commodity_restrictions.cfg");
        enabled=File.Exists(path);
        var sections=new Dictionary<int,Rule>();
        foreach(var e in GameFiles.ReadIni(path)) {
            string v=e.Value.Split(';')[0].Trim();
            if(e.Section.Equals("config",StringComparison.OrdinalIgnoreCase)&&e.Key.Equals("enabled",StringComparison.OrdinalIgnoreCase))
                enabled=v=="1"||v.Equals("true",StringComparison.OrdinalIgnoreCase)||v.Equals("yes",StringComparison.OrdinalIgnoreCase);
            if(!e.Section.Equals("commodity",StringComparison.OrdinalIgnoreCase))continue;
            Rule r;
            if(!sections.TryGetValue(e.SectionIndex,out r)){r=new Rule();sections.Add(e.SectionIndex,r);rules.Add(r);}
            switch(e.Key.ToLowerInvariant()) {
                case "commodity":r.Good=v;break;
                case "id":if(v.Length>0)r.Ships.Add(v);break;
                case "tag":if(v.Length>0)r.Tags.Add(v);break;
            }
        }
        Log((enabled?"Enabled":"Disabled")+"; "+rules.Count+" configured restriction(s)");
    }
    private void Resolve() {
        if(ready)return;
        ready=true;
        try{
            foreach(var r in rules) {
                if(String.IsNullOrWhiteSpace(r.Good))throw new InvalidDataException("Missing commodity nickname");
                uint id=Universe.ResolveGood(r.Good);
                if(id==0||resolved.ContainsKey(id))throw new InvalidDataException("Unknown or duplicate commodity "+r.Good);
                foreach(string ship in r.Ships) {
                    uint arch=Universe.ResolveShip(ship);
                    if(arch==0)throw new InvalidDataException("Unknown ship "+ship);
                    r.ShipIds.Add(arch);
                }
                resolved.Add(id,r);
            }
            Log("Active purchase restrictions: "+resolved.Count);
        }catch(Exception e){invalid=true;Log("Invalid configuration; purchases blocked until corrected: "+e.Message);}
    }
    [Event(EventType.Tick)] public void Initialize(GameEvent e){if(enabled&&!ready)Resolve();}
    public override bool DenyPurchase(Player p,uint baseId,uint goodId,int count) {
        if(!enabled)return false;
        Resolve();
        if(invalid){Notify(p,"CommodityLimit configuration invalid; contact administrator.");return true;}
        Rule rule;if(!resolved.TryGetValue(goodId,out rule))return false;
        try{
            uint ship=p.ArchetypeId;
            if(ship!=0) {
                if(rule.ShipIds.Contains(ship))return false;
                string name=p.Name;
                foreach(string tag in rule.Tags)if(name.IndexOf(tag,StringComparison.Ordinal)>=0)return false;
            }
        }catch(Exception e){Log("Permission query failed: "+e.Message);}
        Notify(p,"Sorry, you do not have permission to buy this item.");
        return true;
    }
    private static void Notify(Player p,string message){try{p.SendMessage(message);}catch{}}
}
