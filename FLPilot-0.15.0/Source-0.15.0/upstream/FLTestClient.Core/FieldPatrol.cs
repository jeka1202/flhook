using System.Numerics;

namespace FLTestClient;

/// <summary>One finite navigation pass through the Detroit field.</summary>
public enum FieldPatrol
{
    /// <summary>Horizontal loop through the middle layer.</summary>
    Ring,
    /// <summary>Four passes each on the lower and upper layers.</summary>
    Zigzag
}

internal static class FieldPatrolPath
{
    internal static string Label(FieldPatrol mode) => mode==FieldPatrol.Ring?"Кольцо":"Змейка";
    internal static Vector3[] Create(MiningDestination field,LocalAsteroidSettings settings,FieldPatrol mode,int slot)
    {
        // Uniform scaling of the offline lab geometry inside a conservative sphere in the field.
        float radius=Math.Min(450,Math.Min(settings.Radius*3,settings.ZoneCore-settings.Radius-35));
        if(!float.IsFinite(radius)||radius<40)throw new InvalidOperationException("В поле мало места для облёта.");
        var local=new List<Vector3>();
        if(mode==FieldPatrol.Ring)
            for(int i=0;i<=16;i++){
                float a=(i%16)*MathF.Tau/16;
                local.Add(new(104*MathF.Cos(a),0,104*MathF.Sin(a)));
            }
        else if(mode==FieldPatrol.Zigzag){
            int lane=0;
            foreach(int y in new[]{-54,54})
            foreach(int z in y<0?new[]{-82,-27,27,82}:new[]{82,27,-27,-82}){
                float x=MathF.Sqrt(127*127-y*y-z*z)*(lane++%2==0?-1:1);
                local.Add(new(x,y,z));local.Add(new(-x,y,z));
            }
        }else throw new ArgumentOutOfRangeException(nameof(mode));
        var yaw=Quaternion.CreateFromAxisAngle(Vector3.UnitY,(slot%16)*MathF.Tau/16);
        var world=local.Select(p=>field.Center+Vector3.Transform(p*(radius/150),yaw)).Append(field.Center).ToArray();
        var from=field.Center;
        foreach(var to in world){
            if(!MiningFlight.Clear(from,to,field.Hazards))
                throw new InvalidOperationException("Траектория пересекает препятствие на карте. Облёт не начат.");
            from=to;
        }
        return world;
    }
}

public sealed partial class Bot
{
    private Vector3[]? patrolPoints;
    private FieldPatrol patrolMode;
    private bool patrolRunning;
    private string PatrolLabel => FieldPatrolPath.Label(patrolMode);

    /// <summary>Stops a Detroit approach or patrol without cancelling unrelated routes.</summary>
    public void StopFieldPatrol(){if(patrolPoints is not null)CancelMiningFlight();}

    /// <summary>Uses normal navigation to reach Detroit and fly one patrol without automatic shots.</summary>
    public void StartFieldPatrol(MiningDestination field,FieldPatrol mode,string data,float cruise)
    {
        if(State is not (BotState.InBase or BotState.InSpace)||SystemId!=FLHash.CreateID(field.System)){
            MinerNote(LogLevel.Error,"Пилот должен находиться в системе поля.");
            return;
        }
        if(DefenceActive(Now)||maneuvering){
            MinerNote(LogLevel.Error,"Облёт не начат: пилот сейчас в бою.");
            return;
        }
        Vector3[] points;
        try{
            points=FieldPatrolPath.Create(field,LocalAsteroidSettings.ReadField(data,field.System,field.Zone),mode,Index-1);
        }catch(Exception ex) when(ex is System.IO.IOException or InvalidOperationException or UnauthorizedAccessException or FormatException or ArgumentException){
            MinerNote(LogLevel.Error,"Облёт не начат: "+ex.Message);return;
        }
        StartFastFlight(field,cruise);
        if(miningDestination is null)return;
        patrolMode=mode;patrolPoints=points;
        routeState=$"{PatrolLabel}: к полю";
        MinerNote(LogLevel.Info,$"FLPATROL APPROACH {PatrolLabel}: {points.Length} точек, без автострельбы.");
    }
}
