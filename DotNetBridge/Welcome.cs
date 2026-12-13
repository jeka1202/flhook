using FLHook.NET;
using System;
public sealed class WelcomePlugin : Plugin {
    [Command("cstest")]
    public void Test(Player player) {player.Reply("C# plugin works! Client ID: "+player.Id);}
    [Command("csinfo")]
    public void Info(Player player) {
        PlayerInfo p=player.Info;
        player.Reply(p.Name+" | System: "+p.System+" | Base: "+p.Base+" | Ship: "+p.ShipId+" | Cash: "+player.Cash);
    }
    [Command("cscargo")]
    public void Cargo(Player player) {
        CargoInfo c=player.Cargo;
        player.Reply("Remaining hold: "+c.RemainingHold+" | Cargo slots: "+c.Items.Length);
        foreach(CargoItem item in c.Items)player.Reply("Slot "+item.SlotId+": "+item.ArchetypeId+" x"+item.Count+(item.Mounted?" (mounted)":""));
    }
    [Command("csplayers")]
    public void Players(Player player) {
        foreach(PlayerInfo p in Server.Players)player.Reply(p.Id+": "+p.Name+" | "+p.System);
    }
    [Command("csstats")]
    public void Stats(Player player) {
        ServerInfo s=Server.Info;
        player.Reply("Players: "+s.PlayerCount+" | Load: "+s.Load+" | NPC disabled: "+s.NpcDisabled);
    }
    [Command("cspos")]
    public void Position(Player player) {
        Ship s=player.Ship;
        if(s==null){player.Reply("Launch into space first.");return;}
        player.Reply("Position: "+s.Position+" | Hull: "+s.Hull.Current+"/"+s.Hull.Maximum+" | Shield: "+s.Shield.Current+"/"+s.Shield.Maximum);
    }
    [Command("csgroup")]
    public void Group(Player player) {
        foreach(GroupMember g in player.Group)player.Reply(g.Id+": "+g.Name);
    }
    [Command("csrep")]
    public void Rep(Player player,string faction) {
        if(String.IsNullOrWhiteSpace(faction)){player.Reply("Usage: /csrep faction_nickname");return;}
        player.Reply(faction+": "+player.GetReputation(faction));
    }
    private void Probe(Player p,string label,Func<object> read) {
        try {
            object result=read();
            p.Reply(label+": "+result);
            Log("PROBE PASS "+label+": "+result);
        }catch(GameApiException e) {
            p.Reply(label+": error "+e.Code);
            Log("PROBE FAIL "+label+": "+e);
        }catch(Exception e) {
            p.Reply(label+": unavailable");
            Log("PROBE FAIL "+label+": "+e);
        }
    }
    [Command("csv03")]
    public void V03(Player player) {
        Probe(player,"Rank",()=>player.Rank);
        Probe(player,"Kills",()=>player.Kills);
        Probe(player,"Assets",()=>player.AssetValue);
        Probe(player,"Player ship archetype",()=>player.ArchetypeId);
        Probe(player,"System ID",()=>player.Info.SystemId);
        Probe(player,"System nickname",()=>player.System);
        Probe(player,"Resolved system ID",()=>Universe.ResolveSystem(player.System));
        Ship ship=null;
        Probe(player,"Ship object ID",()=>{ship=player.Ship;return ship==null?0u:ship.Id;});
        if(ship!=null) {
            Probe(player,"Ship archetype",()=>ship.ArchetypeId);
            Probe(player,"Ship system ID",()=>ship.SystemId);
            Probe(player,"Ship mass",()=>ship.Mass);
        }else player.Reply("Launch into space for object tests.");
    }
    [Event(EventType.PlayerLaunch)]
    public void Launch(GameEvent e){Log("PlayerLaunch: "+e.ClientId+" ship "+e.A);}
}
