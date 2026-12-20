using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FLTestClient;

public sealed partial class Bot
{
    private MiningDestination? localTarget;
    private LocalAsteroidField? localField;
    private LocalAsteroidSettings? localDefinition;
    private SearchPattern? localPattern;
    private WeaponData? localGuns;
    private readonly Dictionary<int,double> triedRocks=new();
    private double nextRockScan, searchDeadline, onStation, blockedSince, rockLogAt;
    private int localShots, sectorNumber;
    private string localStatus="";
    private bool reachedLocal, relocating;

    /// <summary>Patrols the Detroit field and ranks moving local model targets by lead and approach.</summary>
    public void StartLocalRockSearch(MiningDestination field,WeaponData weapons,string data,float cruise=MiningDestination.Speed)
    {
        if(State is not (BotState.InBase or BotState.InSpace)||SystemId!=FLHash.CreateID(field.System))
        {
            MinerNote(LogLevel.Error,"Пилот находится вне системы поля.");
            return;
        }
        LocalAsteroidSettings settings;
        SearchPattern pattern;
        try {
            settings=LocalAsteroidSettings.ReadField(data,field.System,field.Zone);
            pattern=new SearchPattern(field,settings,Index);
        }
        catch(Exception e) when(e is System.IO.IOException or System.IO.InvalidDataException or System.InvalidOperationException or UnauthorizedAccessException or FormatException){
            MinerNote(LogLevel.Error,"Не удалось прочитать параметры астероидов: "+e.Message);return;
        }
        AbortCombatMotion();
        CancelMiningFlight();
        ResetLocalRocks();
        localTarget=field;
        localField=new LocalAsteroidField(settings,unchecked(Environment.TickCount*397+Index));
        localDefinition=settings;localPattern=pattern;localGuns=weapons;
        localStatus="Поиск: летит в поле";
        if(State==BotState.InSpace&&Vector3.Distance(Position,field.Center)<=pattern.WorkingRadius)
            ArriveSearch(Now,true);
        else
            StartMiningFlight(field,cruise);
        MinerNote(LogLevel.Info,$"FLROCK MODEL {settings.Archetype}: {pattern.Sectors.Count} секторов; до {settings.Count} локальных движущихся целей; радиус появления {settings.Radius:F0} м.");
    }

    /// <summary>Stops the local model and ends this pilot's current search.</summary>
    public void StopLocalRockSearch()
    {
        if(localTarget is null)return;
        FinishLocalSearch("Поиск остановлен");
    }
    private void ResetLocalRocks(){
        localTarget=null;localField=null;localGuns=null;localDefinition=null;localPattern=null;
        localStatus="";reachedLocal=relocating=false;
        nextRockScan=searchDeadline=onStation=rockLogAt=0;blockedSince=-1;
        localShots=sectorNumber=0;triedRocks.Clear();
    }
    private void FinishLocalSearch(string reason){
        if(!reachedLocal||relocating)CancelMiningFlight();
        ResetLocalRocks();localStatus=reason;
        MinerNote(LogLevel.Info,reason);
    }
    private void ArriveSearch(double now,bool first)
    {
        reachedLocal=true;relocating=false;
        if(first)searchDeadline=now+120;
        onStation=now;blockedSince=-1;
        sectorNumber++;
        MinerNote(LogLevel.Info,$"FLROCK SECTOR #{sectorNumber} pos={FormatPoint(Position)}.");
    }

    private void TickLocalRocks(double now)
    {
        if(localTarget is not MiningDestination field||localField is not LocalAsteroidField model||localGuns is not WeaponData data||
           localDefinition is not LocalAsteroidSettings settings||localPattern is not SearchPattern pattern)return;
        if(!reachedLocal)
        {
            if(State==BotState.InSpace&&miningFlight is null&&Vector3.Distance(Position,field.Center)<=pattern.WorkingRadius)ArriveSearch(now,true);
            else if(miningDestination is null){FinishLocalSearch("Поиск не начался: маршрут прерван.");return;}
            else return;
        }
        if(State!=BotState.InSpace||SystemId!=FLHash.CreateID(field.System)||Vector3.Distance(Position,field.Center)>pattern.WorkingRadius+5)
        {
            FinishLocalSearch("Поиск прекращён: пилот покинул рабочую зону.");
            return;
        }
        if(now>=searchDeadline||localShots>=60){
            FinishLocalSearch($"Облёт закончен: секторов {sectorNumber}, залпов {localShots}. Попадания не подтверждены.");
            return;
        }
        if(relocating)
        {
            if(miningFlight is not null)return;
            ArriveSearch(now,false);
        }
        if(now<nextRockScan)return;
        nextRockScan=now+.2;
        foreach(int id in triedRocks.Where(x=>x.Value<=now).Select(x=>x.Key).ToArray())triedRocks.Remove(id);
        var candidates=model.Update(Position,now);

        if(!ReferenceEquals(preparedFieldWeapons,data)){fieldWeaponOverride=data;PrepareGuns();}
        if(power is null){FinishLocalSearch("Не найден установленный реактор.");return;}
        var eligibleGuns=guns.Where(g=>double.IsFinite(g.Gun.RefireDelay)&&g.Gun.RefireDelay>0&&
            g.Gun.Range>=30&&g.Gun.Range<=2000&&g.Gun.PowerUsage>=0&&g.Gun.MuzzleVelocity>50).ToArray();
        if(eligibleGuns.Length==0){FinishLocalSearch("Не найдена подходящая установленная пушка.");return;}
        var readyGuns=eligibleGuns.Where(g=>g.Gun.PowerUsage<=energy).Select(g=>(g.Id,g.Gun)).ToArray();
        localStatus=$"Сектор {sectorNumber} · модель: {candidates.Length} · залпы: {localShots}";
        if(now<fieldShotAt||readyGuns.Length==0){
            blockedSince=-1;return;
        }
        var target=RockSearch.Select(Position,Vector3.Transform(-Vector3.UnitZ,orientation),field.Center,
            settings.ZoneCore-20,candidates,readyGuns,knownObjects.Values.ToArray(),field.Hazards,triedRocks.ContainsKey);
        if(target is null){
            if(blockedSince<0)blockedSince=now;
            if(now>=rockLogAt){
                rockLogAt=now+4;
                MinerNote(LogLevel.Info,$"FLROCK NO_LINE sector={sectorNumber} candidates={candidates.Length} optics=local; цель вне сектора, уже обстреляна или линия закрыта.");
            }
        }else blockedSince=-1;
        if((now-onStation>=12||(blockedSince>=0&&now-blockedSince>=2.5))&&pattern.Next(Position,field) is Vector3 waypoint)
        {
            StartMiningFlight(field with { Zone=$"{field.Zone}: сектор {sectorNumber+1}", Center=waypoint });
            if(miningFlight is null){FinishLocalSearch("Не удалось сменить сектор.");return;}
            relocating=true;
            localStatus=$"Облёт: к сектору {sectorNumber+1}";
            return;
        }
        if(target is not RockSolution shot)return;
        var f=Vector3.Normalize(shot.Aim-Position);
        orientation=Facing(f);
        SendObjUpdate(now-spaceStart);
        if(net is null||!net.Send(FieldVolley.Encode(ShipId,shot.Aim,new[]{shot.GunId}))){
            FinishLocalSearch("Серверное соединение не приняло залп.");return;
        }
        energy-=shot.Gun.PowerUsage;
        fieldShotAt=now+Math.Max(1.5,shot.Gun.RefireDelay*1.05);
        // Never remove a track based on a predicted hit. Observe it as it continues to move.
        triedRocks[shot.Rock.Id]=now+Math.Max(9,shot.Eta+shot.Gun.RefireDelay);
        ++localShots;
        MinerNote(LogLevel.Event,$"FLROCK SHOT_LOCAL #{localShots} sector={sectorNumber} rock={shot.Rock.Id} v={shot.Rock.Velocity.Length():F1} м/с aim={FormatPoint(shot.Aim)} eta={shot.Eta:F2} с; подтверждения попадания нет.");
    }
}
