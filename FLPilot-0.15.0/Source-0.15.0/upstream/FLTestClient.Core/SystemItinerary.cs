using System.Numerics;
namespace FLTestClient;

public sealed partial class FlightCatalog
{
    // Each node is a complete directed lane. Its outgoing edges include the cruise to the next entrance.
    internal FlightStop? BestLane(uint system,Vector3 origin,Vector3 goal)
    {
        if(!rings.TryGetValue(system,out var chain)||LaneSpeed<=CruiseSpeed)return null;
        var lines=new List<(FlightStop Entry,Vector3 Exit,float Seconds)>();
        foreach(var s in Stops(system)){
            if(!chain.TryGetValue(s.Nickname,out var ends)||
               (!string.IsNullOrEmpty(ends.Prev)&&!string.IsNullOrEmpty(ends.Next))||
               Lane(s) is not {} lane||!MiningFlight.Clear(s.Parking,s.ObjectPosition,lane.Hazards))continue;
            var points=lane.Stops;
            float seconds=9+Vector3.Distance(s.Parking,s.ObjectPosition)/55;
            for(int j=1;j<points.Length;j++)seconds+=Vector3.Distance(points[j-1].ObjectPosition,points[j].ObjectPosition)/LaneSpeed;
            lines.Add((s,points[^1].ObjectPosition,seconds));
        }
        float Cruise(Vector3 a,Vector3 b)=>Vector3.Distance(a,b)/CruiseSpeed;
        float best=Cruise(origin,goal);
        FlightStop? choice=null;
        var times=Enumerable.Repeat(float.PositiveInfinity,lines.Count).ToArray();
        var queue=new PriorityQueue<(int Index,FlightStop? First),float>();
        queue.Enqueue((-1,null),0);
        while(queue.TryDequeue(out var node,out var time)){
            if(time>=best)break;
            if(node.Index>=0&&time>times[node.Index])continue;
            var pos=node.Index<0?origin:lines[node.Index].Exit;
            float total=time+Cruise(pos,goal);
            if(total<best){choice=node.First;best=total;}
            for(int i=0;i<lines.Count;i++){
                var line=lines[i];
                float cost=time+Cruise(pos,line.Entry.Parking)+line.Seconds;
                if(cost>=best||cost>=times[i])continue;
                times[i]=cost;
                queue.Enqueue((i,node.First??line.Entry),cost);
            }
        }
        return choice;
    }
}

public sealed partial class FlightCatalog
{
    /// <summary>Finds the fewest configured directed jumps; returns null if there is no route.</summary>
    public IReadOnlyList<FlightStop>? GatePath(uint from,uint to)
    {
        if(!systems.ContainsKey(from)||!systems.ContainsKey(to))return null;
        if(from==to)return Array.Empty<FlightStop>();
        var seen=new HashSet<uint>{from};
        var queue=new Queue<uint>();
        var previous=new Dictionary<uint,(uint System,FlightStop Gate)>();
        queue.Enqueue(from);
        while(queue.TryDequeue(out uint current)){
            foreach(var gate in Stops(current).Where(s=>!string.IsNullOrWhiteSpace(s.JumpTo)).OrderBy(s=>s.Nickname,StringComparer.OrdinalIgnoreCase)){
                var next=FLHash.CreateID(gate.JumpTo!);
                if(!systems.ContainsKey(next)||!seen.Add(next))continue;
                previous[next]=(current,gate);
                if(next==to){
                    var path=new List<FlightStop>();
                    for(var at=to;at!=from;){var edge=previous[at];path.Add(edge.Gate);at=edge.System;}
                    path.Reverse();
                    return path;
                }
                queue.Enqueue(next);
            }
        }
        return null;
    }
}

public sealed partial class Bot
{
    private sealed record MapItinerary(FlightCatalog Chart,MiningDestination Goal,Queue<FlightStop> Legs);
    private MapItinerary? mapItinerary;
    private uint mapFrom,mapExpected;
    private bool mapStarting,mapLaunching,mapLane,mapExited;
    private Vector3? mapDeparture;
    private double mapLegDeadline;

    /// <summary>Runs ordinary gate travel between the current system and a selected static destination.</summary>
    public void StartMapTravel(FlightCatalog chart,FlightStop target,int slot,int group)
    {
        if(State is not (BotState.InBase or BotState.InSpace)){
            MinerNote(LogLevel.Error,"FLMAP: пилот ещё не в игре.");return;
        }
        uint to=FLHash.CreateID(target.System);
        var path=chart.GatePath(SystemId,to);
        if(path is null){
            MinerNote(LogLevel.Error,$"FLMAP: в DATA нет маршрута из {chart.SystemName(SystemId)} в {target.System}.");return;
        }
        var goal=chart.Target(target,slot,group);
        CancelMapTravel();
        mapItinerary=new MapItinerary(chart,goal,new Queue<FlightStop>(path));
        mapExpected=0;
        if(State==BotState.InBase){
            mapStarting=true;
            try{
                mapLaunching=true;
                mapLegDeadline=Now+35;
                StartFastFlight(path.Count>0?chart.Target(path[0]):goal,chart.CruiseSpeed);
            }finally{mapStarting=false;}
        }else BeginMapLeg(Now);
    }
    private void CancelMapTravel()
    {
        if(mapStarting)return;
        mapItinerary=null;mapExpected=0;
        mapLaunching=mapLane=mapExited=false;mapDeparture=null;
    }
    private void StopMapTravel(string reason)
    {
        CancelMapTravel();
        CancelMiningFlight();
        routeState="Межсистемный маршрут остановлен";
        MinerNote(LogLevel.Error,"FLMAP: "+reason);
    }
    private void BeginMapLeg(double now)
    {
        if(mapItinerary is not {} route)return;
        mapStarting=true;
        try{
            var end=route.Legs.TryPeek(out var next)?next.Parking:route.Goal.Center;
            mapFrom=SystemId;
            mapExpected=0;
            if(route.Chart.BestLane(SystemId,mapDeparture??Position,end) is {} entry){
                mapLane=true;mapExited=false;
                mapLegDeadline=now+2400;
                StartTravelEvent(route.Chart,entry);
                if(travelLane is null)throw new InvalidOperationException("Не удалось начать вход на трассу.");
                MinerNote(LogLevel.Event,$"FLMAP LANE {entry.Nickname} → {travelLane[^1].Nickname}");
                return;
            }
            if(route.Legs.TryDequeue(out var gate)){
                mapFrom=SystemId;
                mapExpected=FLHash.CreateID(gate.JumpTo!);
                StartTravelEvent(route.Chart,gate);
                if(travelGate is null)throw new InvalidOperationException("Подход к воротам не начался.");
                mapLegDeadline=now+2400;
                MinerNote(LogLevel.Event,$"FLMAP: {gate.System} → {gate.JumpTo}; {gate.Nickname}.");
            }else{
                mapItinerary=null;mapExpected=0;
                StartFastFlight(route.Goal,route.Chart.CruiseSpeed);
                if(miningDestination is null)throw new InvalidOperationException("Подход к конечной точке не начался.");
                MinerNote(LogLevel.Event,$"FLMAP: конечная точка — {route.Goal.Zone}.");
            }
        }catch(InvalidOperationException ex){
            mapStarting=false;
            StopMapTravel(ex.Message);
        }finally{mapStarting=false;}
    }
    private void TickMapTravel(double now)
    {
        if(mapItinerary is null||mapStarting)return;
        if(mapLaunching){
            if(now>mapLegDeadline||!minerLaunchPending)StopMapTravel("Вылет не подтверждён.");
            return;
        }
        if(mapLane){
            if(State!=BotState.InSpace||SystemId!=mapFrom||now>mapLegDeadline){
                StopMapTravel("Прерван участок по трассе.");return;
            }
            if(mapExited){
                mapLane=mapExited=false;
                BeginMapLeg(now);
            }else if(travelLane is null)StopMapTravel("Вход на трассу не подтверждён.");
            return;
        }
        if(mapExpected==0)return;
        if(now>mapLegDeadline){StopMapTravel("Истёк срок участка маршрута.");return;}
        if(State==BotState.Jumping)return;
        if(State==BotState.InSpace&&SystemId==mapExpected){BeginMapLeg(now);return;}
        if(SystemId!=mapFrom||State is not (BotState.Launching or BotState.InSpace or BotState.InBase)||
           travelGate is null)
            StopMapTravel("Переход не подтверждён или пилот покинул начальную систему вне маршрута.");
    }
}
