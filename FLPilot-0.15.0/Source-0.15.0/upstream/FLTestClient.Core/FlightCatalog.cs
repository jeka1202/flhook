using System;
using System.Linq;
using System.IO;
using System.Numerics;
using System.Collections.Generic;
using System.Globalization;

namespace FLTestClient;

/// <summary>A fly-to position at a safe offset from a mapped object; not a docking command.</summary>
public sealed record FlightStop(string System,string Nickname,string Label,Vector3 ObjectPosition,Vector3 Parking, string? JumpTo)
{
    /// <summary>The display label in the destination list.</summary>
    public override string ToString()=>Label;
}

/// <summary>Static navigation points from stock-format INI and BINI files.</summary>
public sealed partial class FlightCatalog
{
    private readonly Dictionary<uint,string> systems=new();
    private readonly Dictionary<uint,FlightStop[]> stops=new();
    private readonly Dictionary<uint,FlightSphere[]> hazards=new();
    private readonly Dictionary<uint,FlightSphere[]> combatSpheres=new();
    private readonly Dictionary<uint,Dictionary<string,(string? Prev,string? Next)>> rings=new();
    /// <summary>The configured cruise speed in metres per second.</summary>
    public float CruiseSpeed {get;private set;}=300;
    /// <summary>The configured trade-lane speed in metres per second.</summary>
    public float LaneSpeed {get;private set;}=2500;
    /// <summary>Stop candidates in the given system.</summary>
    public IReadOnlyList<FlightStop> Stops(uint system)=>stops.TryGetValue(system,out var result)?result:Array.Empty<FlightStop>();
    /// <summary>The stock system nickname for this hash.</summary>
    public string SystemName(uint id)=>systems.TryGetValue(id,out var s)?s:"—";
    /// <summary>Optional docking ring for installations without stock New York.</summary>
    public FlightStop? HomeRing=>Stops(FLHash.CreateID("li01")).FirstOrDefault(s=>Eq(s.Nickname,"dock_ring_li01_01"));
    /// <summary>Manhattan’s space-side docking ring.</summary>
    public FlightStop Manhattan=>Stops(FLHash.CreateID("li01")).First(s=>Eq(s.Nickname,"dock_ring_li01_01"));
    static bool Eq(string? a,string? b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    static float Parse(string? raw)=>float.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out var val)&&float.IsFinite(val)?val:float.NaN;
    static bool Point(string? raw,out Vector3 pos){
        var v=(raw??"").Split(',').Select(Parse).ToArray();
        pos=v.Length==3?new(v[0],v[1],v[2]):new(float.NaN);
        return v.Length==3&&v.All(n=>float.IsFinite(n)&&Math.Abs(n)<=1_000_000);
    }
    /// <summary>Reads the navigation catalog from the selected DATA folder.</summary>
    public static FlightCatalog Load(string data)
    {
        var result=new FlightCatalog();
        var universe=MiningDestination.ReadIni(MiningDestination.Resolve(data,"UNIVERSE/universe.ini"));
        using var strings=new GameStrings(data);
        strings.Read(result,universe);
        var cfg=MiningDestination.ReadIni(MiningDestination.Resolve(data,"constants.ini"));
        var cr=Parse(cfg.FirstOrDefault(s=>s.Name=="engineequipconsts")?.Get("cruising_speed"));
        if(float.IsFinite(cr)&&cr>=MiningDestination.Speed&&cr<=1000)result.CruiseSpeed=cr;
        var laneSpeed=Parse(cfg.FirstOrDefault(s=>s.Name=="engineequipconsts")?.Get("tradelane_speed"));
        if(float.IsFinite(laneSpeed)&&laneSpeed>=500&&laneSpeed<=3000)result.LaneSpeed=laneSpeed;
        foreach(var entry in universe.Where(s=>s.Name=="system")){
            string name=entry.Required("nickname"), file=entry.Required("file");
            var id=FLHash.CreateID(name);
            List<MiningDestination.Section> rows;
            try{rows=MiningDestination.ReadIni(MiningDestination.Resolve(data,"UNIVERSE/"+file));}
            catch(FileNotFoundException){continue;}
            strings.Read(result,rows);
            result.systems.Add(id,name);
            var spheres=new List<FlightSphere>();
            foreach(var row in rows){
                if(row.Name=="object"&&Point(row.Get("pos"),out var pc)&&Parse(row.Get("atmosphere_range")) is >0 and var rp)
                    spheres.Add(new(row.Required("nickname"),pc,rp+35));
                if(row.Name!="zone"||Parse(row.Get("damage"))<=0||!float.IsFinite(Parse(row.Get("damage")))||!Point(row.Get("pos"),out var pz))
                    continue;
                var dims=(row.Get("size")??"").Split(',').Select(Parse).ToArray();
                if(dims.Any(n=>!float.IsFinite(n)||n<=0))continue;
                float radius=dims.Length switch{
                    1=>dims[0],
                    2=>MathF.Sqrt(dims[0]*dims[0]+dims[1]*dims[1]/4),
                    3 when Eq(row.Get("shape"),"box")=>new Vector3(dims[0],dims[1],dims[2]).Length(),
                    _=>dims.Max()
                };
                spheres.Add(new(row.Required("nickname"),pz,radius+35));
            }
            // Ignore hidden/non-dockable scenery. Prefer the actual space-side ring for dockable planets.
            var objects=rows.Where(s=>s.Name=="object").ToArray();
            var entries=new List<FlightStop>();
            var chain=new Dictionary<string,(string? Prev,string? Next)>(StringComparer.OrdinalIgnoreCase);
            foreach(var row in objects){
                var nick=row.Get("nickname");
                if(nick is null||!Point(row.Get("pos"),out var pos))continue;
                string? gate=row.Get("goto")?.Split(',')[0].Trim();
                var archetype=row.Get("archetype")??"";
                var isLane=row.Get("prev_ring") is not null||row.Get("next_ring") is not null||archetype.Contains("trade_lane",StringComparison.OrdinalIgnoreCase);
                if(isLane)chain[nick]=(row.Get("prev_ring"),row.Get("next_ring"));
                var isPlanet=archetype.StartsWith("planet",StringComparison.OrdinalIgnoreCase);
                var room=row.Get("dock_with")??row.Get("base");
                if(room!=null&&!result.titles.ContainsKey(nick)&&result.titles.TryGetValue(room,out var baseName))result.titles[nick]=baseName;
                if(isPlanet&&room!=null&&objects.Any(o=>o!=row&&Eq(room,o.Get("dock_with"))))continue;
                if(gate is null&&!isLane&&room is null)continue;
                string label=nick.ToLowerInvariant() switch{
                    "dock_ring_li01_01"=>"Манхэттен · док-кольцо",
                    "li01_02_dock_ring"=>"Питтсбург · док-кольцо",
                    _ when gate!=null=>$"Ворота → {gate.ToUpperInvariant()} · {nick}",
                    _ when isLane=>$"Торговое кольцо · {nick}",
                    _=>nick
                };
                float offset=isPlanet?Math.Max(550,spheres.Where(s=>Eq(s.Name,nick)).Select(s=>s.Radius+450).DefaultIfEmpty(550).Max()):500;
                var park=ParkingPoint(pos,offset,spheres);
                if(park is Vector3 point)entries.Add(new(name,nick,label,pos,point,gate));
            }
            if(Eq(name,"li01")){
                var detroit=rows.FirstOrDefault(s=>s.Name=="zone"&&Eq(s.Get("nickname"),MiningDestination.Detroit));
                if(Point(detroit?.Get("pos"),out var pt))entries.Add(new(name,MiningDestination.Detroit,"Детройт · астероидное поле",pt,pt,null));
            }
            result.hazards[id]=spheres.ToArray();
            result.combatSpheres[id]=spheres.Concat(entries
                .Where(s=>s.JumpTo is not null||(!s.Label.StartsWith("Торговое кольцо")&&
                    !Eq(s.Nickname,MiningDestination.Detroit)))
                .Select(s=>new FlightSphere(s.Nickname,s.ObjectPosition,200))).ToArray();
            result.rings[id]=chain;
            result.stops[id]=entries.OrderBy(e=>Eq(e.Nickname,"dock_ring_li01_01")?0:1).ThenBy(e=>e.Label).ToArray();
            result.IndexSystemFields(data,id,name,rows);
        }

        return result;
    }

    private static Vector3? ParkingPoint(Vector3 center,float distance,IReadOnlyList<FlightSphere> danger)
    {
        // Prefer the open side away from a nearby planet, and always require room for all parking slots.
        var nearest=danger.OrderBy(h=>Vector3.Distance(h.Center,center)-h.Radius).FirstOrDefault();
        var away=nearest is not null?center-nearest.Center:Vector3.Zero;
        var axes=new[]{Vector3.UnitY,-Vector3.UnitZ,Vector3.UnitX,-Vector3.UnitY,Vector3.UnitZ,-Vector3.UnitX};
        if(away.LengthSquared()>=1)axes=new[]{Vector3.Normalize(away)}.Concat(axes).ToArray();
        foreach(var extra in new[]{0,250,600,1400})
            foreach(var axis in axes){
                var p=center+axis*(distance+extra);
                if(danger.All(h=>Vector3.Distance(p,h.Center)>h.Radius+190))return p;
            }
        return null;
    }
    internal IReadOnlyList<FlightSphere>? CombatObstacles(uint system)=>
        combatSpheres.TryGetValue(system,out var found)?found:null;

    internal (FlightStop[] Stops, FlightSphere[] Hazards)? Lane(FlightStop start)
    {
        var system=FLHash.CreateID(start.System);
        var chain=rings[system];
        if(!chain.TryGetValue(start.Nickname,out var first))return null;
        bool forward=string.IsNullOrWhiteSpace(first.Prev);
        var current=forward?first.Next:first.Prev;
        if(!forward&&!string.IsNullOrWhiteSpace(first.Next))return null;
        var ordered=new List<FlightStop>{start};
        var choices=Stops(system).ToDictionary(x=>x.Nickname,StringComparer.OrdinalIgnoreCase);
        while(!string.IsNullOrWhiteSpace(current)&&ordered.Count<50){
            if(!choices.TryGetValue(current,out var point)||!chain.TryGetValue(current,out var adjacent)||
                !Eq(forward?adjacent.Prev:adjacent.Next,ordered[^1].Nickname)||
                ordered.Any(p=>Eq(p.Nickname,current))||
                !MiningFlight.Clear(ordered[^1].ObjectPosition,point.ObjectPosition,hazards[system]))return null;
            ordered.Add(point);
            current=forward?adjacent.Next:adjacent.Prev;
        }
        return ordered.Count>=2 && string.IsNullOrWhiteSpace(current) ? (ordered.ToArray(),hazards[system]) : null;
    }

    /// <summary>Selects a separate parking position for each assigned pilot.</summary>
    public MiningDestination Target(FlightStop stop,int slot=0,int group=1)
    {
        var shell=hazards[FLHash.CreateID(stop.System)];
        if(slot<0||group<1||slot>=group||group>8)throw new ArgumentOutOfRangeException(nameof(slot));
        float a=2*MathF.PI*slot/group;
        var position=stop.Parking+(group==1?Vector3.Zero:75*new Vector3(MathF.Cos(a),0,MathF.Sin(a)));
        if(!MiningFlight.Clear(position,position,shell))throw new InvalidOperationException("Для этой точки нет безопасной позиции ожидания.");
        return new(stop.System,Describe(stop),"",position,shell);
    }
}
