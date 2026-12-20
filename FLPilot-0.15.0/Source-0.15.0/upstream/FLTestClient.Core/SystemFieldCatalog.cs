using System.Numerics;

namespace FLTestClient;

/// <summary>A static asteroid field listed by the selected system's DATA.</summary>
public sealed record SystemField(string Nickname, string Commodity, Vector3 Center, FlightStop? Destination)
{
    /// <summary>Display text with the configured commodity, when available.</summary>
    public override string ToString() => string.IsNullOrEmpty(Commodity) ? Nickname : $"{Nickname} · {Commodity}";
}

/// <summary>Navigation data only; does not start mining, send shots or count loot.</summary>
public sealed partial class FlightCatalog
{
    /// <summary>Resolve a pilot near the field centre, or use an explicit same-system map selection.</summary>
    public MiningDestination? MiningField(uint system,Vector3? position,FlightStop? selected){
        var fields=Fields(system);
        var chosen=selected!=null&&FLHash.CreateID(selected.System)==system?
            fields.FirstOrDefault(f=>Eq(f.Nickname,selected.Nickname)):null;
        var nearby=position is Vector3 pos?fields.Where(f=>volumes.TryGetValue((system,f.Nickname),out var v)&&v.Margin(pos)>0)
            .OrderByDescending(f=>f==chosen).ThenBy(f=>Vector3.Distance(pos,f.Center)).FirstOrDefault():null;
        var field=nearby??chosen;
        if(field==null&&selected==null&&system==FLHash.CreateID("li01"))field=fields.FirstOrDefault(f=>Eq(f.Nickname,MiningDestination.Detroit));
        if(field==null||!volumes.TryGetValue((system,field.Nickname),out var volume))return null;
        var anchor=field.Destination?.Parking;
        if(nearby!=null&&position is Vector3 current&&volume.Margin(current)>=250&&
           hazards[system].All(h=>Vector3.Distance(current,h.Center)>h.Radius+150))anchor=current;
        if(anchor is not Vector3 start)return null;
        return new MiningDestination(SystemName(system),field.Nickname,field.Commodity,start,hazards[system]){WorkingRadius=volume.Margin(start)};
    }
    private readonly Dictionary<uint,SystemField[]> systemFields=new();
    private readonly Dictionary<uint,FlightStop> systemRallies=new();
    /// <summary>Loaded system nicknames in display order.</summary>
    public IReadOnlyList<string> SystemNicknames => systems.Values.OrderBy(s=>s,StringComparer.OrdinalIgnoreCase).ToArray();
    /// <summary>Asteroid field entries for one loaded system.</summary>
    public IReadOnlyList<SystemField> Fields(uint id) => systemFields.TryGetValue(id,out var items)?items:Array.Empty<SystemField>();
    /// <summary>Preferred space-side rendezvous or null when none is mapped.</summary>
    public FlightStop? MainRally(uint id)=>systemRallies.GetValueOrDefault(id);

    private void IndexSystemFields(string data,uint id,string system,List<MiningDestination.Section> rows)
    {
        var mapped=Stops(id).ToDictionary(s=>s.Nickname,StringComparer.OrdinalIgnoreCase);
        var stations=new List<(int Rank,FlightStop Stop)>();
        foreach(var row in rows.Where(r=>r.Name=="object")){
            if(row.Get("nickname") is not string name || !mapped.TryGetValue(name,out var stop) || stop.JumpTo is not null) continue;
            string? dock=row.Get("dock_with"), room=row.Get("base");
            if(dock is null&&room is null)continue;
            var chief=system+"_01";
            var rank=Eq(dock,chief+"_base")?0:Eq(room,chief+"_base")?1:Eq(name,chief)?2:3;
            stations.Add((rank,stop));
        }
        var main=stations.OrderBy(s=>s.Rank).ThenBy(s=>s.Stop.Nickname,StringComparer.OrdinalIgnoreCase).FirstOrDefault().Stop;
        if(main is not null)systemRallies[id]=main;
        var zones=rows.Where(s=>s.Name=="zone"&&s.Get("nickname") is not null)
            .GroupBy(s=>s.Required("nickname"),StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g=>g.Key,g=>g.First(),StringComparer.OrdinalIgnoreCase);
        var fields=new List<SystemField>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in rows.Where(s=>s.Name=="asteroids"))
        {
            var name=entry.Get("zone");
            if(name is null || !seen.Add(name) || !zones.TryGetValue(name,out var zone) || !Point(zone.Get("pos"),out var center))continue;
            var volume=Volume.Read(zone);
            string commodity="";
            if(entry.Get("file") is string path){
                try{
                    var field=MiningDestination.ReadIni(MiningDestination.Resolve(data,path));
                    if(volume!=null){
                        foreach(var x in field.Where(z=>z.Name=="exclusion zones").SelectMany(z=>z.Entries).Where(k=>k.Key=="exclusion"))
                            if(zones.TryGetValue(x.Value.Split(',')[0].Trim(),out var hole)&&Volume.Read(hole) is {} cut)volume.Holes.Add(cut);
                    }
                    var loot=field.FirstOrDefault(r=>r.Name=="lootablezone"&&string.IsNullOrWhiteSpace(r.Get("zone")));
                    commodity=loot?.Get("dynamic_loot_commodity")??loot?.Get("asteroid_loot_commodity")??"";
                }
                catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException or FormatException or ArgumentException) {
                    // A missing/unsupported field config should not disable the whole navigation chart.
                }
            }
            FlightStop? destination=null;
            // Never route to the center of a hazard. A 75m reserve allows every group slot.
            if(volume!=null){
                volumes[(id,name)]=volume;
                if(volume.Anchor(hazards[id]) is Vector3 anchor)destination=new(system,name,name,center,anchor,null);
            }
            fields.Add(new(name,commodity,center,destination));
        }
        systemFields[id]=fields.OrderBy(s=>s.Nickname,StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
