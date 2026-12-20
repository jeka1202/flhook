using System.Numerics;
using System.Globalization;
using Row=FLTestClient.MiningDestination.Section;
namespace FLTestClient;

internal sealed class OreMap
{
    private readonly List<(FlightCatalog.Volume? Area,FieldLoot Dynamic,FieldLoot Fixed)> rules=new();
    private static readonly FieldLoot None=new(0,0,0,0,null);
    internal OreMap(List<Row> field,List<Row> system,string name){
        foreach(var row in field.Where(r=>r.Name=="lootablezone").OrderBy(r=>string.IsNullOrWhiteSpace(r.Get("zone"))?2:
            string.Equals(r.Get("zone"),name,StringComparison.OrdinalIgnoreCase)?1:0)){
            var zone=row.Get("zone");
            FlightCatalog.Volume? area=null;
            if(!string.IsNullOrWhiteSpace(zone)){
                var source=system.FirstOrDefault(x=>x.Name=="zone"&&string.Equals(x.Get("nickname"),zone,StringComparison.OrdinalIgnoreCase));
                if(source==null||(area=FlightCatalog.Volume.Read(source))==null)continue;
            }
            FieldLoot Read(bool fixedRock){
                try{return FieldLoot.Read([row],zone,fixedRock);}
                catch(InvalidDataException){return None;}
            }
            rules.Add((area,Read(false),Read(true)));
        }
    }
    internal FieldLoot At(Vector3 position,bool fixedRock){
        foreach(var r in rules)
            if(r.Area==null||r.Area.Margin(position)>=0)return fixedRock?r.Fixed:r.Dynamic;
        return None;
    }
}

internal sealed record StaticRock(string Name,Vector3 Offset,Quaternion Rotation,AsteroidHull Hull)
{
    internal static StaticRock[] Load(string data,List<Row> field,List<Row> catalog,out float side){
        var cube=field.FirstOrDefault(x=>x.Name=="field")?.Get("cube_size");
        if(!float.TryParse(cube,NumberStyles.Float,CultureInfo.InvariantCulture,out side)||!float.IsFinite(side)||side<20||side>5000){
            side=0;return [];
        }
        var cache=new Dictionary<string,AsteroidHull>(StringComparer.OrdinalIgnoreCase);
        var rocks=new List<StaticRock>();
        foreach(var row in field.Where(s=>s.Name=="cube").SelectMany(s=>s.Entries).Where(x=>x.Key=="asteroid").Take(256)){
            var v=row.Value.Split(',',StringSplitOptions.TrimEntries);
            if(v.Length<4||v[0].Length==0)continue;
            var a=v.Skip(1).Take(6).Select(x=>float.TryParse(x,NumberStyles.Float,CultureInfo.InvariantCulture,out float n)?n:float.NaN).ToArray();
            if(a.Any(n=>!float.IsFinite(n))||a.Take(3).Any(n=>Math.Abs(n)>1))continue;
            if(!cache.TryGetValue(v[0],out var hull)){
                var arch=catalog.FirstOrDefault(x=>x.Name=="asteroid"&&string.Equals(x.Get("nickname"),v[0],StringComparison.OrdinalIgnoreCase));
                hull=AsteroidHull.AimMarker();
                if(arch?.Get("da_archetype") is string path){
                    try{hull=AsteroidHull.Load(MiningDestination.Resolve(data,Path.ChangeExtension(path,".sur")));}
                    catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or ArgumentException){}
                }
                cache[v[0]]=hull;
            }
            var ang=a.Length==6?new Vector3(a[3],a[4],a[5])*MathF.PI/180:Vector3.Zero;
            var rotation=Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateRotationX(ang.X)*Matrix4x4.CreateRotationY(ang.Y)*Matrix4x4.CreateRotationZ(ang.Z));
            rocks.Add(new(v[0],new Vector3(a[0],a[1],a[2])*side,rotation,hull));
        }
        if(rocks.Count==0)side=0;
        return rocks.ToArray();
    }
}
