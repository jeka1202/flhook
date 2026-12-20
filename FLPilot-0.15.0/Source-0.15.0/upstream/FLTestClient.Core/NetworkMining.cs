using System.Numerics;

namespace FLTestClient;

public sealed partial class Bot
{
    private sealed record MiningOrder(WeaponData Weapons,int? Limit,Func<byte[],bool> Send);
    private MiningOrder? miningOrder;
    private FieldLoot? miningLoot;
    private MiningRun? miningRun;
    private double lastMiningUpdate=-1;

    /// <summary>Approach Detroit and send real volleys and asteroid events over the existing DirectPlay session.</summary>
    public void StartNetworkMining(string data,WeaponData weapons,float cruise,bool single,MiningDestination field)
    {
        if(net is not {Connected:true}){MinerNote(LogLevel.Error,"FLMINE · нет соединения с FLServer.");return;}
        var connection=net;
        BeginNetworkMining(data,weapons,cruise,single,packet=>ReferenceEquals(connection,net)&&connection.Send(packet),field);
    }

    private void BeginNetworkMining(string data,WeaponData weapons,float cruise,bool single,Func<byte[],bool> transmit,MiningDestination? destination=null)
    {
        try{
            var field=destination??MiningDestination.ReadNewYork(data);
            StartInspection(field,data,cruise,true,new MiningOrder(weapons,single?1:null,transmit));
        }catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or FormatException or ArgumentException){
            MinerNote(LogLevel.Error,"FLMINE · "+e.Message);
        }
    }

    private bool CanMineWith(GunInfo g)=>!g.RequiresAmmo&&g.MunitionId!=0&&g.Range is >=65 and <=2000&&
        g.MuzzleVelocity>65&&double.IsFinite(g.PowerUsage)&&g.PowerUsage>=0&&g.RefireDelay>0&&
        power is {Capacity:>0} p&&p.Capacity>=g.PowerUsage&&double.IsFinite(energy);

    private void TryMiningShot(MiningRun run,ModelRange range,RockMarker rock,MiningDestination field,double now)
    {
        if(!run.Ready||miningOrder is not {} order||now<fieldShotAt||now<nextVolleyAt||volleysLeft>0)return;
        var gun=run.Gun;
        if(!CanMineWith(gun)||energy<gun.PowerUsage){run.Hold("Зарядка реактора");return;}
        var ids=guns.Where(x=>x.Id!=0&&x.Gun==gun).Select(x=>x.Id).Distinct().Take(16)
            .TakeWhile((_,i)=>(i+1)*gun.PowerUsage<=energy).ToArray();
        if(ids.Length==0){run.Fail("Состав вооружения изменился.");return;}
        range.Fire(Position,rock,now,aim=>{
            var direction=Vector3.Normalize(aim-Position);
            var end=Position+direction*(float)gun.Range;
            var contacts=MiningContacts(now);
            if(!FieldVolley.ClearLine(Position,aim,contacts,(float)gun.Range)||!MiningFlight.Clear(Position,end,field.Hazards)){
                run.Hold("Линия огня закрыта, меняю цель");
                inspectionBlocked=rock.Id;inspectionRetryAt=now+4;inspectionNextPick=now+.5;
                StartSweep(now,"закрыта линия огня");
                return false;
            }
            orientation=AimAt(direction);
            if(!order.Send(BuildObjUpdate(now-spaceStart).ToArray())){
                run.Fail("Не передана позиция корабля. Залп отменён.");
                return false;
            }
            lastMiningUpdate=now;
            if(!run.Launch(aim,ids))return false;
            energy-=gun.PowerUsage*ids.Length;
            nextVolleyAt=fieldShotAt=now+Math.Max(1,gun.RefireDelay*1.05);
            return true;
        });
    }

    private void CompleteMining(MiningRun run)
    {
        var p=run.Progress;
        ResetMiningFlight();
        routeState=$"Поле · груз {p.Matched}/{p.Reports} · {p.Units} ед.";
        MinerNote(LogLevel.Info,$"FLMINE DONE · {p.Status}. {routeState}");
    }
}
