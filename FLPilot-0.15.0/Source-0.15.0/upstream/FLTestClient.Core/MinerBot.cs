using System;
using System.Numerics;

namespace FLTestClient;

public sealed partial class Bot
{
    private MiningDestination? miningDestination;
    private MiningFlight? miningFlight;
    private string routeState = "";
    private double routeDeadline, routeLogAt;
    private uint routeShip;
    private bool minerLaunchPending;
    private float routeCruise=MiningDestination.Speed, routeSpeed;
    private double cruiseReady;
    private string parkedAt="";

    /// <summary>Starts fast local flight towards a mapped object; stops outside without docking.</summary>
    public void StartFastFlight(MiningDestination target,float speed)
    {
        AbortCombatMotion();
        ResetLocalRocks();
        StartMiningFlight(target,speed);
    }

    /// <summary>Current client-side navigation status.</summary>
    public string MiningStatus => routeState;

    /// <summary>Starts navigation to the configured field after the normal launch sequence.</summary>
    public void StartMiningFlight(MiningDestination target,float cruiseSpeed=MiningDestination.Speed)
    {
        CancelMapTravel();
        if (State is not (BotState.InSpace or BotState.InBase))
        {
            MinerNote(LogLevel.Error,"Пилот ещё не на базе или в космосе.");
            return;
        }
        if (SystemId != FLHash.CreateID(target.System))
        {
            MinerNote(LogLevel.Error,"Пилот находится в другой системе. Маршрут не начат.");
            return;
        }
        ClearTravel(true);
        ResetMiningFlight();
        miningDestination=target;
        parkedAt="";
        routeCruise=float.IsFinite(cruiseSpeed)?Math.Clamp(cruiseSpeed,80f,1000f):80f;
        minerLaunchPending=State==BotState.InBase;
        routeDeadline=Now+(minerLaunchPending?30:1200);
        routeState=minerLaunchPending?"Ожидает вылета":"Прокладывает маршрут";
        if(minerLaunchPending)Launch();
        else PlanMiningFlight(mapDeparture);
    }

    /// <summary>Cancels the route without teleporting, docking or starting another action.</summary>
    public void CancelMiningFlight()
    {
        CancelMapTravel();
        if (miningDestination is null && miningFlight is null && travelGate is null) return;
        ClearTravel(true);
        ResetMiningFlight();
        routeState="Отменён";
        MinerNote(LogLevel.Info,"Маршрут отменён. Пилот прекращает движение; если вылет уже подтверждён, остаётся в космосе.");
    }

    private void ResetMiningFlight()
    {
        ResetRockInspection();
        miningDestination=null; miningFlight=null; minerLaunchPending=false;
        patrolPoints=null;patrolRunning=false;
        routeShip=0;routeState="";routeSpeed=0;parkedAt="";
        SetCruise(false);
    }

    private void PlanMiningFlight(Vector3? departure)
    {
        if (miningDestination is not MiningDestination target) return;
        if(State!=BotState.InSpace||SystemId!=FLHash.CreateID(target.System)||ShipId==0)
        {
            ClearTravel(true);ResetMiningFlight();routeState="Прерван";
            MinerNote(LogLevel.Error,"Маршрут не начат: сервер не подтвердил корабль в нужной системе.");
            return;
        }
        try
        {
            miningFlight=new MiningFlight(Position,departure,target, routeCruise>80?360000:95000);
            routeShip=ShipId;minerLaunchPending=false;
            routeDeadline=Now+Math.Max(120,2.5*miningFlight.Length/Math.Max(80,routeCruise)+90);routeLogAt=Now+6;
            cruiseReady=Now+3;routeSpeed=80;
            routeState=patrolPoints is null?$"Летит: {target.Zone}":$"{PatrolLabel}: к полю";
            MinerNote(LogLevel.Info,$"Маршрут: {target.Zone}; корабль #{ShipId}; старт {FormatPoint(Position)}; цель {FormatPoint(target.Center)}; {miningFlight.Length/1000:F1} км, {miningFlight.Waypoints} участков.");
        }
        catch(InvalidOperationException e)
        {
            ResetMiningFlight();routeState="Нет маршрута";
            MinerNote(LogLevel.Error,e.Message);
        }
    }

    private void CheckMiningState(double now)
    {
        if(miningDestination is null)return;
        if(now>routeDeadline ||
           (minerLaunchPending ? State!=BotState.Launching : State!=BotState.InSpace||ShipId!=routeShip))
        {
            ClearTravel(true);ResetMiningFlight();routeState="Прерван";
            MinerNote(LogLevel.Error,"Маршрут остановлен: состояние корабля изменилось или истекло время ожидания.");
        }
    }

    private bool MoveMining(double now,double dt)
    {
        if (miningFlight is not MiningFlight flight || miningDestination is not MiningDestination target) return false;
        if(patrolPoints is not null&&DefenceActive(now)){CancelMiningFlight();return true;}
        float before=flight.LegRemaining(Position);
        // Hold normal speed until charged; drop back on approach and before each turn.
        routeSpeed=patrolRunning?MiningDestination.Speed:MiningFlight.CruiseStep(routeSpeed,routeCruise,before,Math.Min(dt,1),now>=cruiseReady && !DefenceActive(now));
        SetCruise(routeSpeed>80.1f);
        Position=flight.Step(Position,dt,out var direction,routeSpeed);
        if(direction.LengthSquared()>0.001f)
        {
            var yaw=MathF.Atan2(-direction.X,-direction.Z);
            var pitch=MathF.Asin(Math.Clamp(direction.Y,-1f,1f));
            orientation=Quaternion.CreateFromYawPitchRoll(yaw,pitch,0);
        }
        var distance=Vector3.Distance(Position,target.Center);
        if(flight.Arrived && inspectionSettings is not null){BeginRockInspection(now);return true;}
        if(flight.Arrived&&patrolPoints is {} path)
        {
            var label=PatrolLabel;
            if(!patrolRunning){
                try{
                    miningFlight=new MiningFlight(Position,path,target.Hazards);
                    patrolRunning=true;SetCruise(false);
                    routeLogAt=now+6;routeDeadline=now+miningFlight.Length/MiningDestination.Speed*2+30;
                    routeState=$"{label}: 0/{path.Length}";
                    MinerNote(LogLevel.Info,$"FLPATROL START {label}: {miningFlight.Length:F0} м, до 80 м/с.");
                }catch(InvalidOperationException ex){
                    CancelMiningFlight();MinerNote(LogLevel.Error,ex.Message);
                }
            }else{
                ResetMiningFlight();routeState=$"{label}: завершён";
                MinerNote(LogLevel.Success,$"FLPATROL DONE {label}: {path.Length} точек пройдено локально.");
            }
            return true;
        }
        if(patrolRunning&&patrolPoints is {} active){
            routeState=$"{PatrolLabel}: {active.Length-flight.RemainingWaypoints}/{active.Length}";
            return true;
        }
        if(flight.Arrived)
        {
            ResetMiningFlight();parkedAt=target.Zone;routeState=$"Стоит: {parkedAt}";
            if(travelGate is not null){SendObjUpdate(now-spaceStart);BeginTravel(now);return true;}
            MinerNote(LogLevel.Success,$"FLNAV ARRIVED_LOCAL ship={ShipId} zone={target.Zone} pos={FormatPoint(Position)}. Отдельное серверное подтверждение не получено.");
        }
        else if(now>=routeLogAt)
        {
            routeLogAt=now+6;routeState=(patrolPoints is null?"":PatrolLabel+": ")+$"{distance/1000:F1} км · {routeSpeed:F0} м/с";
            MinerNote(LogLevel.Info,$"FLNAV ENROUTE ship={ShipId} pos={FormatPoint(Position)} до цели {distance/1000:F1} км, {routeSpeed:F0} м/с.");
        }
        return true;
    }

    private static string FormatPoint(Vector3 p)=>FormattableString.Invariant($"({p.X:F0}, {p.Y:F0}, {p.Z:F0})");
    private void MinerNote(LogLevel level,string line)=>Logged?.Invoke(this,level,line);
}
