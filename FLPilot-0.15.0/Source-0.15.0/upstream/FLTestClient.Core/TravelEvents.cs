using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FLTestClient;

internal static class TravelWire
{
    internal const int RequestOp=0x31, CancelOp=0x32, ReturnedOp=0x44, CruiseOp=0x0e, LaneEnter=0x0f, LaneExit=0x10;
    internal static PacketWriter Cruise(uint ship,bool on)=>new PacketWriter(Ch.Common,CruiseOp).U32(ship).U8(on?(byte)1:(byte)0).U8(0);
    internal static PacketWriter Request(uint ship,uint target,uint next=0)=>new PacketWriter(Ch.Client,RequestOp).U8(next==0?(byte)0:(byte)2).U32(ship).U32(target).U32(next).U8(0);
    internal static PacketWriter Cancel(uint ship,uint target,bool lane)=>new PacketWriter(Ch.Client,CancelOp).U8(lane?(byte)2:(byte)0).U32(ship).U32(target).U8(0);
    internal static PacketWriter Lane(uint ship,uint first,uint next,bool start)
    {
        var writer=new PacketWriter(Ch.Common,start?LaneEnter:LaneExit).U32(ship).U32(first).U32(next);
        return start?writer.U8(0):writer;
    }
    internal static bool Allowed(byte mode,byte status,byte dock,bool lane)=>mode==(lane?2:0)&&dock!=255&&status is 4 or 5;
}

public sealed partial class Bot
{
    private FlightStop? travelGate;
    private FlightStop[]? travelLane;
    private FlightSphere[]? travelHazards;
    private int laneIndex;
    private float laneSpeed;
    private double actionUntil=-1;
    private bool permission, laneActive, cruiseOn;
    private uint travelShip;
    private uint FirstTravelId=>travelGate is null?0:FLHash.CreateID(travelGate.Nickname);
    private uint NextTravelId=>travelLane is {Length:>1}?FLHash.CreateID(travelLane[Math.Clamp(laneIndex,1,travelLane.Length-1)].Nickname):0;

    /// <summary>Approaches a selected gate or a configured endpoint, then uses the normal travel request.</summary>
    public void StartTravelEvent(FlightCatalog catalog,FlightStop stop)
    {
        if(State is not (BotState.InSpace or BotState.InBase)||SystemId!=FLHash.CreateID(stop.System)){
            MinerNote(LogLevel.Error,"Прыжок доступен только от ворот или кольца в текущей системе.");
            return;
        }
        var lane=stop.JumpTo is null ? catalog.Lane(stop) : null;
        if(stop.JumpTo is null&&lane is null){
            MinerNote(LogLevel.Error,"Для трассы выберите первое или последнее кольцо целой линии.");
            return;
        }
        StartFastFlight(catalog.Target(stop),catalog.CruiseSpeed);
        if(miningDestination is null)return;
        travelGate=stop;
        travelLane=lane?.Stops;
        travelHazards=lane?.Hazards??miningDestination.Hazards.ToArray();
        laneSpeed=catalog.LaneSpeed;
        laneIndex=1;
        actionUntil=-1;
    }

    private void SetCruise(bool on)
    {
        if(on==cruiseOn)return;
        if(ShipId!=0&&State==BotState.InSpace)Send(TravelWire.Cruise(ShipId,on));
        cruiseOn=on;
    }

    private void ClearTravel(bool cancel)
    {
        if(cancel&&travelGate is not null&&travelShip==ShipId&&ShipId!=0&&State==BotState.InSpace&&actionUntil>=0){
            if(laneActive)Send(TravelWire.Lane(ShipId,FLHash.CreateID(travelLane![laneIndex-1].Nickname),NextTravelId,false));
            else Send(TravelWire.Cancel(ShipId,FirstTravelId,travelLane is not null));
        }
        travelGate=null;travelLane=null;travelHazards=null;travelShip=0;actionUntil=-1;
        permission=laneActive=false;laneIndex=0;
    }

    private void BeginTravel(double now)
    {
        if(travelGate is null||ShipId==0||Vector3.Distance(Position,travelGate.ObjectPosition)>1250||
           !MiningFlight.Clear(Position,travelGate.ObjectPosition,travelHazards!)){
            ClearTravel(false);routeState="Нет безопасного подхода";
            MinerNote(LogLevel.Error,"До входа нет проверенного прямого участка. Запрос не отправлен.");
            return;
        }
        travelShip=ShipId;
        Send(TravelWire.Request(ShipId,FirstTravelId,NextTravelId));
        actionUntil=now+20;
        routeState="Ждёт разрешения сервера";
        MinerNote(LogLevel.Info,$"FLTRAVEL REQUEST {travelGate.Nickname}; ждём ответа FLServer.");
    }

    private void OnTravelReturned(PacketReader r)
    {
        uint ship=r.U32();byte mode=r.U8(),status=r.U8(),dock=r.U8();
        if(travelGate is null||actionUntil<0||permission||State!=BotState.InSpace||ship!=travelShip||ship!=ShipId||
           mode!=(travelLane is null?0:2))return;
        if(status==3){routeState="В очереди на вход";return;}
        if(!TravelWire.Allowed(mode,status,dock,travelLane is not null)){
            ClearTravel(false);routeState="Сервер не разрешил вход";
            MinerNote(LogLevel.Error,$"FLTRAVEL DENIED status={status}.");
            return;
        }
        permission=true;actionUntil=Now+32;
        routeState="Вход разрешён";
        MinerNote(LogLevel.Info,$"FLTRAVEL GRANTED {travelGate.Nickname}.");
    }

    private bool MoveTravel(double now,double dt)
    {
        if(travelGate is not FlightStop gate||actionUntil<0)return false;
        if(now>actionUntil||travelShip!=ShipId||SystemId!=FLHash.CreateID(gate.System)){
            ClearTravel(true);routeState="Переход не подтверждён";
            MinerNote(LogLevel.Error,"FLTRAVEL TIMEOUT. Дальше по маршруту не летим.");
            return true;
        }
        if(!permission)return true;
        Vector3 point=laneActive?travelLane![laneIndex].ObjectPosition:gate.ObjectPosition;
        float v=laneActive?laneSpeed:55;
        var delta=point-Position;
        float distance=delta.Length();
        if(distance>0.1f){
            orientation=Facing(delta/distance);
            Position+=delta*Math.Min(1,v*(float)Math.Min(dt,1)/distance);
        }
        if(Vector3.DistanceSquared(point,Position)>.1f)return true;
        if(travelLane is null){
            routeState="В воротах · ждёт перехода";
            return true;
        }
        if(!laneActive){
            SendObjUpdate(now-spaceStart);
            Send(TravelWire.Lane(ShipId,FirstTravelId,NextTravelId,true));
            laneActive=true;
            actionUntil=now+travelLane.Zip(travelLane.Skip(1),(a,b)=>Vector3.Distance(a.ObjectPosition,b.ObjectPosition)).Sum()/laneSpeed+45;
            routeState="Летит по торговой трассе";
            return true;
        }
        if(laneIndex+1<travelLane.Length){laneIndex++;return true;}
        SendObjUpdate(now-spaceStart);
        Send(TravelWire.Lane(ShipId,FLHash.CreateID(travelLane[laneIndex-1].Nickname),NextTravelId,false));
        if(mapLane)mapExited=true;
        routeState="У последнего кольца (клиент)";
        MinerNote(LogLevel.Info,"FLTRAVEL LANE_EXIT_LOCAL. Это клиентское завершение торговой трассы.");
        ClearTravel(false);
        return true;
    }
}
