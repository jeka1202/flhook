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
    [Command("csv03")]
    public void V03(Player player) {
        player.Reply("Rank: "+player.Rank+" | Kills: "+player.Kills+" | Assets: "+player.AssetValue);
        Ship ship=player.Ship;
        if(ship!=null)player.Reply("Ship archetype: "+ship.ArchetypeId+" | System: "+ship.SystemId+" | Mass: "+ship.Mass);
        player.Reply("Current system ID: "+Universe.ResolveSystem(player.System));
    }
    [Event(EventType.PlayerLaunch)]
    public void Launch(GameEvent e){Log("PlayerLaunch: "+e.ClientId+" ship "+e.A);}
}
