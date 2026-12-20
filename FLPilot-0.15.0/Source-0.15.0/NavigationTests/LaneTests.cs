using System.Numerics;
namespace FLTestClient;
public sealed partial class FlightCatalog
{
    internal static FlightCatalog LaneFixture(){
        var c=MapFixture();var id=FLHash.CreateID("li01");
        FlightStop Ring(string n,float x)=>new("li01",n,"Торговое кольцо",new(x,0,0),new(x,0,500),null);
        c.stops[id]=[Ring("a",1000),Ring("b",24000),Ring("c",25000),Ring("d",50000)];
        c.hazards[id]=[];
        c.rings[id]=new(){["a"]=(null,"b"),["b"]=("a",null),["c"]=(null,"d"),["d"]=("c",null)};
        return c;
    }
}
public sealed partial class Bot
{
    internal static void TestLanes(){
        var chart=FlightCatalog.LaneFixture();
        uint id=FLHash.CreateID("li01");
        var end=new Vector3(54000,0,0);
        Require(chart.Display("Li01")=="Нью-Йорк (Li01)","system label");
        Require(chart.BestLane(id,default,end)?.Nickname=="a","forward");
        Require(chart.BestLane(id,end,default)?.Nickname=="d","reverse");
        Require(chart.BestLane(id,default,new(5000,0,0))==null,"direct");
        var goal=new FlightStop("li01","dest","dest",end,end,null);
        using var p=new Bot(1,new BotOptions()){State=BotState.InSpace,SystemId=id,ShipId=7};
        void Response(byte status)=>p.OnTravelReturned(new PacketReader(new byte[]{7,0,0,0,2,status,0}));
        void Approach(string ring){
            Require(p.travelGate?.Nickname==ring,"gate "+ring);
            for(int i=0;i<1500&&p.miningFlight!=null;i++)p.MoveMining(p.Now+i*.2,.2);
            Require(p.actionUntil>0&&!p.laneActive&&!p.permission,"request");
        }
        p.StartMapTravel(chart,goal,0,1);Approach("a");Response(2);p.TickMapTravel(p.Now);
        Require(p.mapItinerary==null&&!p.laneActive,"refusal");
        p.Position=default;p.StartMapTravel(chart,goal,0,1);
        foreach(var ring in new[]{"a","c"}){
            Approach(ring);Response(3);Require(!p.permission,"waiting");
            Response(4);Require(p.permission,"granted");
            for(int i=0;i<250&&p.travelGate!=null;i++)p.MoveTravel(p.Now+i*.2,.2);
            Require(p.mapExited,"exit");p.TickMapTravel(p.Now);
        }
        Require(p.travelGate==null&&p.miningDestination?.Center==end,"final approach");
        Console.WriteLine("Autopilot passed: names, direct, reverse, refusal, queued, granted, two lanes, final approach.");
    }
}
