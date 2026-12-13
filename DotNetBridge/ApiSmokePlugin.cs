using System;
using FLHook.NET;
public sealed class ApiSmokePlugin : Plugin {
    private bool posted,timer,launched,death,cashEvent;
    private static void Check(bool value,string name){if(!value)throw new InvalidOperationException("SMOKE FAILED: "+name);}
    public override void OnLoad(){Server.Post(()=>posted=true);}
    [Every(100)] public void Timer(){timer=true;}
    [Event(EventType.PlayerLaunch)] public void Launch(GameEvent e){launched=e.ClientId==42&&e.A==900;}
    [Event(EventType.Death)] public void Death(GameEvent e){death=e.ClientId==42&&e.A==43&&e.B==77&&e.Text=="test death";}
    [Event(EventType.CashChange)] public void CashEvent(GameEvent e){cashEvent=e.ClientId==42&&e.SignedA==-10;}
    [Command("csapitest")] public void Test(Player p) {
        Check(posted&&timer&&launched&&death&&cashEvent,"event/timer/post dispatch");
        Check(p.Id==42&&p.Name=="CI Pilot"&&p.System=="li01"&&p.Base=="li01_01_base"&&p.ShipId==900,"player info");
        Check(Server.Players.Length==1&&Server.Players[0].Name=="CI Pilot","player enumeration");
        Check(Server.FindPlayer("CI Pilot").Id==42&&Server.FindByShip(900).Id==42,"player search");
        Check(p.Cash==123456,"cash");p.AddCash(100);Check(p.Cash==123556,"add cash");p.SetCash(123456);Check(p.Cash==123456,"set cash");
        p.SendMessage("test");p.SendSystemMessage("test");p.SendXml("<TEXT>test</TEXT>");Server.Broadcast("test");
        CargoInfo c=p.Cargo;Check(c.RemainingHold==50&&c.Items.Length==1&&c.Items[0].Mounted&&c.Items[0].Count==8&&c.Items[0].ArchetypeId==999&&c.Items[0].SlotId==12,"cargo snapshot");
        p.AddCargo(999,2);Check(p.Cargo.Items[0].Count==10,"add cargo");p.RemoveCargo(12,2);Check(p.Cargo.Items[0].Count==8,"remove cargo");
        Check(p.GetReputation("faction")==0.25f,"rep");p.SetReputation("faction",0.5f);Check(p.GetReputation("faction")==0.5f,"set rep");p.ResetReputation();Check(p.GetReputation("faction")==0,"reset rep");
        Check(p.Group.Length==1&&p.Group[0].Name=="CI Pilot","group");Check(p.EngineState==2&&!p.InCharacterMenu,"engine and menu state");
        p.ReservedSlot=true;Check(p.ReservedSlot,"reserve");p.ReservedSlot=false;Check(!p.ReservedSlot,"unreserve");
        Check(Server.BaseNickname(12)=="li01_01_base"&&Server.SystemNickname(77)=="li01","nicknames");
        Check(Server.Info.PlayerCount==1&&Server.Info.Load==17,"stats");Server.DisableNpcSpawn(true);Check(Server.Info.NpcDisabled,"NPC control");Server.DisableNpcSpawn(false);
        Check(Server.BaseHealth("base").Current==100&&Server.BaseHealth("base").Maximum==200,"base health");
        Check(p.Location.BaseId==12&&p.Location.SystemId==77&&p.Location.ShipId==900&&p.RemainingHold==50,"engine player APIs");
        Ship ship=p.Ship;Check(ship.Position.Z==3&&ship.Velocity.Y==5&&ship.TargetId==901,"ship position/motion/target");
        Check(ship.Hull.Current==50&&ship.Hull.Maximum==100&&ship.Shield.Current==40&&ship.Shield.Active,"hull/shield");
        ship.SetRelativeHealth(0.75f);Check(ship.Hull.Current==75,"set hull");
        p.Save();p.Kick();p.Kick("test");p.Ban();p.Ban(false);p.Kill();p.Beam("base");
        bool invalid=false;try{Server.GetPlayer(43).Cash.ToString();}catch(GameApiException e){invalid=e.Code==3;}
        Check(invalid,"invalid player error");
        p.Reply("API tests passed");
    }
}
