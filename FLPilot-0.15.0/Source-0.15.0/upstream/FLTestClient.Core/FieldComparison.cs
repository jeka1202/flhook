using System.Numerics;

namespace FLTestClient;

/// <summary>Which ordinary gameplay action is being observed in the field.</summary>
public enum ComparisonPhase
{
    /// <summary>Record background cargo with neither client firing.</summary>
    Background,
    /// <summary>Passively observe as a player uses the original client.</summary>
    Original,
    /// <summary>Observer independently watches one manually requested ordinary FLPilot volley.</summary>
    Pilot
}

internal sealed class CargoWindow(ComparisonPhase phase, double started)
{
    private readonly HashSet<uint> ids=[];
    internal ComparisonPhase Phase=>phase;
    internal double Started=>started;
    internal double Closing=>started+10;
    internal int Frames {get;private set;}
    internal int BadFrames {get;private set;}
    internal int Nearby=>ids.Count;
    internal bool CanRecord(double now)=>now>=started&&now<Closing;
    internal IEnumerable<SeenLoot> Receive(SeenLoot[]? objects,Vector3 center,double now)
    {
        if(!CanRecord(now))yield break;
        Frames++;
        if(objects is null){BadFrames++;yield break;}
        foreach(var item in objects)
            if(Vector3.DistanceSquared(center,item.Position)<=600*600&&ids.Count<1024&&ids.Add(item.Id))yield return item;
    }
}

public sealed partial class Bot
{
    private CargoWindow? comparison;
    private uint comparisonShip,comparisonSystem;
    private int comparisonRun;

    /// <summary>Opens a short passive cargo observation, optionally sending a single ordinary volley the operator requested.</summary>
    public void StartFieldComparison(MiningDestination field,ComparisonPhase phase,Vector3? aim,WeaponData? data)
    {
        if(comparison is not null){MinerNote(LogLevel.Info,"Дождись конца предыдущих 10 секунд наблюдения.");return;}
        if(!Enum.IsDefined(phase)||State!=BotState.InSpace||ShipId==0||SystemId!=FLHash.CreateID(field.System)||
           Vector3.DistanceSquared(Position,field.Center)>110*110||
           miningDestination is not null||travelGate is not null||localTarget is not null||
           inspectionSettings is not null||defend||opt.Movement!=MovementPattern.Stationary)
        {
            MinerNote(LogLevel.Error,"FLPARITY: остановись в поле и выключи облёт, модель и ответный огонь.");
            return;
        }
        var now=Now;
        var window=new CargoWindow(phase,now);
        comparison=window;comparisonShip=ShipId;comparisonSystem=SystemId;
        comparisonRun++;
        MinerNote(LogLevel.Event,$"FLPARITY START #{comparisonRun} {phase}: 10 с, позиция {FormatPoint(Position)}.");
        if(phase==ComparisonPhase.Pilot){
            if(data is null||!TryFieldVolley(field,aim,data)){
                FinishComparison("выстрел не отправлен");return;
            }
            MinerNote(LogLevel.Event,$"FLPARITY SHOT_SENT #{comparisonRun}: обычный залп, факт попадания неизвестен.");
        }
    }

    private void FinishComparison(string reason)
    {
        if(comparison is not {} w)return;
        comparison=null;
        MinerNote(LogLevel.Event,$"FLPARITY END #{comparisonRun} {w.Phase}: {reason}; рядом={w.Nearby}, сообщений={w.Frames}, непонятный формат={w.BadFrames}. Источник груза не установлен.");
    }
    private void TickComparison(double now)
    {
        if(comparison is not {} w)return;
        if(State!=BotState.InSpace||ShipId!=comparisonShip||SystemId!=comparisonSystem||DefenceActive(now)||
           miningDestination is not null||localTarget is not null||defend)
            FinishComparison("условия изменились");
        else if(now>=w.Closing)FinishComparison("окно завершено");
    }
    private void CompareCargo(SeenLoot[]? parsed,double now)
    {
        if(comparison is not {} w||State!=BotState.InSpace||ShipId!=comparisonShip||SystemId!=comparisonSystem)return;
        foreach(var item in w.Receive(parsed,Position,now))
            MinerNote(LogLevel.Event,$"FLPARITY CARGO_SEEN #{comparisonRun} +{now-w.Started:F2}с объект={item.Id} ед={item.Units} pos={FormatPoint(item.Position)}; источник неизвестен.");
    }
}
