namespace FLTestClient;
public sealed partial class FlightCatalog
{
    internal static FlightCatalog MapFixture(){
        var c=new FlightCatalog();
        foreach(string s in new[]{"li01","li02","li03"})c.systems[FLHash.CreateID(s)]=s;
        c.stops[FLHash.CreateID("li02")]=[new FlightStop("li02","gate1","",default,default,"li03")];
        c.stops[FLHash.CreateID("li03")]=[new FlightStop("li03","gate2","",default,default,"li01")];
        return c;
    }
}
public sealed partial class Bot
{
    internal static void RunMapTests(){
        var c=FlightCatalog.MapFixture();
        uint a=FLHash.CreateID("li02"),b=FLHash.CreateID("li01");
        var path=c.GatePath(a,b)!;
        Require(path.Count==2&&path[0].JumpTo=="li03"&&path[1].JumpTo=="li01","two jumps");
        Require(c.GatePath(a,a)?.Count==0&&c.GatePath(b,a)==null&&c.GatePath(a,0)==null,"directed routes");
        using var p=new Bot(1,new BotOptions());
        p.mapItinerary=new(c,new MiningDestination("li01","test","ore",default,Array.Empty<FlightSphere>()),new(path));
        p.State=BotState.Jumping;p.mapExpected=FLHash.CreateID("li03");p.mapLegDeadline=100;
        p.TickMapTravel(1);Require(p.mapItinerary!=null,"wait for jump");
        p.CancelMiningFlight();p.TickMapTravel(2);
        Require(p.mapItinerary==null&&p.mapExpected==0,"stop during jump");
        Console.WriteLine("Map: two directed jumps, same/unknown/unreachable systems, wait and cancellation passed.");
    }
}
