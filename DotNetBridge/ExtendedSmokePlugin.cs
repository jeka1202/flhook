using System;
using FLHook.NET;
public sealed class ExtendedSmokePlugin:Plugin {
    private bool rawCash,rawDamage,rawTime;
    private static void Check(bool ok,string name){if(!ok)throw new InvalidOperationException("EXT SMOKE FAILED "+name);}
    [Hook(HookId.HkIServerImpl_ReqChangeCash)]
    public void CashBefore(HookEvent e){rawCash=e.Int32(0)==-123&&e.UInt32(1)==42;if(rawCash)e.Cancel();}
    [Hook(HookId.AllowPlayerDamage)]
    public void Damage(HookEvent e){rawDamage=e.UInt32(0)==42&&e.UInt32(1)==43;if(rawDamage)e.Cancel();}
    [Hook(HookId.HkCb_Update_Time)]
    public void Time(HookEvent e){rawTime=e.Float64(0)==0.125;}
    [Command("csexttest")]
    public void Test(Player p) {
        Check(rawCash&&rawDamage&&rawTime,"hook payloads");
        Check(p.Rank==5&&p.Kills==7&&p.MissionSuccesses==8&&p.MissionFailures==1,"stats");
        Check(p.MoneyToNextRank==12345&&p.AssetValue==3456.5f&&p.CharacterLocation==19&&p.ArchetypeId==999&&p.ReputationId==12&&p.GroupSize==2,"player metadata");
        p.SetRank(6);p.SetKills(10);p.SetMissionSuccesses(11);p.SetMissionFailures(2);
        Check(p.Rank==6&&p.Kills==10&&p.MissionSuccesses==11&&p.MissionFailures==2,"set stats");
        p.ForceLand(12);p.MarkObject(900);p.SendNNMessage(1);p.PlaySound(2);p.CancelMusic();p.LeaveGroup();p.RewardGroup(10);
        Ship s=p.Ship;Check(s.ArchetypeId==999&&s.Type==32&&s.SystemId==77&&s.Mass==250.5f&&s.ReputationId==12&&s.CargoSpaceOccupied==15&&s.DockingTarget==901&&s.GoodId==555&&s.VoiceId==222,"ship metadata");
        Check(s.RelativeHealth==0.75f&&p.RelativeHealth==0.75f&&s.BehaviorId==4&&s.StateGraphId==6,"ship state");
        s.DrainShields();s.MoveTo(new Vector3(9,8,7));Check(s.Position.X==9&&s.Position.Y==8&&s.Position.Z==7,"relocate");
        s.SetInvincible(true,true);s.RequestDock(901);s.ForceTarget(901);s.RemoveForcedTarget(901);s.EnableManeuver(1,true);s.EnableAllManeuvers();s.LockManeuvers(false);
        bool protectedPlayer=false;try{s.Destroy();}catch(GameApiException e){protectedPlayer=e.Code==-3;}
        Check(protectedPlayer,"reject player destruction");new Ship(901).Destroy();
        Check(Archetypes.FromGood(555)==999&&new Ship(901).ArchetypeId==1001,"good-to-archetype conversion");
        Check(Archetypes.FullHealth(999)==1000&&Archetypes.CargoHoldSize(999)==50&&Archetypes.MaxHitPoints(999)==1000&&Archetypes.ShipNameIds(999)==321,"archetypes");
        Check(Universe.NavMapScale(77)==0.5f&&Universe.SystemNameIds(77)==1234,"system metadata");
        Check(Universe.ResolveNickname("x")==123&&Universe.ResolveSystem("li01")==77&&Universe.ResolveBase("x")==12&&Universe.ResolveShip("x")==999&&Universe.ResolveEquipment("x")==888&&Universe.ResolveGood("x")==555&&Universe.ResolveLoadout("x")==666,"lookups");
        Check(Universe.FindObject(77,"x")==901&&Universe.NextSystem()==77&&Universe.NextSystem(77)==0&&Universe.NextBase()==12&&Universe.NextBase(12)==0,"enumeration");
        Check(p.Reply("Extended tests passed"),"reply");
    }
}
