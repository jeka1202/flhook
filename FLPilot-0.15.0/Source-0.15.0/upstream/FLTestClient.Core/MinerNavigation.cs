using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;

namespace FLTestClient;

/// <summary>A spherical region to avoid.</summary>
public sealed record FlightSphere(string Name, Vector3 Center, float Radius);
/// <summary>Same-system navigation target read from game data.</summary>
public sealed record MiningDestination(string System, string Zone, string Commodity, Vector3 Center, IReadOnlyList<FlightSphere> Hazards)
{
    internal float WorkingRadius {get;init;}=float.PositiveInfinity;
    /// <summary>Stock Detroit high-density debris zone nickname.</summary>
    public const string Detroit = "Zone_Li01_Detroit_high_density_debris";
    /// <summary>Prototype normal flight speed in metres per second.</summary>
    public const float Speed = 80f;

    // Keep this prototype in one system and one known stock field.
    /// <summary>Loads the stock Detroit target and known hazards from the installation.</summary>
    public static MiningDestination ReadNewYork(string data)
    {
        var universe = ReadIni(Resolve(data, "UNIVERSE/universe.ini"));
        var entry = universe.Single(s => s.Name == "system" && Eq(s.Get("nickname"), "li01"));
        var system = ReadIni(Resolve(data, "UNIVERSE/" + entry.Required("file")));
        var zones = system.Where(s => s.Name == "zone").ToDictionary(s => s.Required("nickname"), StringComparer.OrdinalIgnoreCase);
        var field = system.Single(s => s.Name == "asteroids" && Eq(s.Get("zone"), Detroit));
        var zone = zones[Detroit];
        var center = Point(zone.Required("pos"));
        var asteroids = ReadIni(Resolve(data, field.Required("file")));
        var loot = asteroids.Single(s => s.Name == "lootablezone" && string.IsNullOrEmpty(s.Get("zone")));
        var commodity = loot.Required("dynamic_loot_commodity");
        if (!Eq(commodity,"commodity_scrap_metal") || loot.Required("dynamic_loot_count").Split(',').Length != 2 ||
            !loot.Required("dynamic_loot_count").Split(',').All(n => int.TryParse(n, out var amount) && amount > 0))
            throw new InvalidDataException("Детройтское поле на этой установке не соответствует штатной зоне добычи металлолома.");
        if (!asteroids.Any(s=>s.Name=="dynamicasteroids" && !string.IsNullOrWhiteSpace(s.Get("asteroid"))))
            throw new InvalidDataException("Нет конфигурации динамических астероидов.");
        if (asteroids.Where(s=>s.Name=="exclusion zones").Any(s=>s.Entries.Any(e=>e.Key=="exclusion")))
            throw new InvalidDataException("У детройтской зоны другие исключения. Автоматический маршрут пока не поддерживает такую конфигурацию.");
        if (!Eq(zone.Get("shape"),"ellipsoid") || !ValidSize(zone.Required("size")))
            throw new InvalidDataException("Неверный размер зоны.");
        var hazards = new List<FlightSphere>();
        foreach (var row in system)
        {
            string? radius = row.Name == "object" ? row.Get("atmosphere_range") :
                row.Name == "zone" && (row.Get("damage") is string damage && Num(damage) > 0) ? row.Get("size") : null;
            if (radius is null) continue;
            var biggest = radius.Split(',').Select(Num).Max();
            if (biggest > 0) hazards.Add(new FlightSphere(row.Required("nickname"), Point(row.Required("pos")), biggest));
        }
        if (hazards.Count == 0 || !hazards.Any(x=>Eq(x.Name,"Li01_01")))
            throw new InvalidDataException("Не найдена геометрия планеты Манхэттен.");
        if (hazards.Any(x=>Vector3.Distance(center,x.Center)<=x.Radius+200))
            throw new InvalidDataException("Центр поля слишком близко к опасной зоне.");
        return new MiningDestination("li01", Detroit, commodity, center, hazards.AsReadOnly());
    }

    private static bool ValidSize(string s) => s.Split(',').Length==3 && s.Split(',').Select(Num).All(n=>n>=200);
    private static bool Eq(string? x,string y) => string.Equals(x,y,StringComparison.OrdinalIgnoreCase);
    private static float Num(string v) => float.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var f) && float.IsFinite(f)
        ? f : throw new InvalidDataException("Некорректное число INI.");
    private static Vector3 Point(string raw)
    {
        var n = raw.Split(',').Select(Num).ToArray();
        if (n.Length!=3 || n.Any(x=>Math.Abs(x)>1_000_000)) throw new InvalidDataException("Некорректные координаты INI.");
        return new Vector3(n[0],n[1],n[2]);
    }

    internal static string Resolve(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(root)) throw new DirectoryNotFoundException("Выберите папку DATA игры.");
        var cur=Path.GetFullPath(root);
        foreach (var part in relative.Split(new[]{'/','\\'},StringSplitOptions.RemoveEmptyEntries))
        {
            if (part=="." || part==".." || part.Contains(':')) throw new InvalidDataException("Недопустимый путь в INI.");
            var normal=Path.Combine(cur,part);
            cur=File.Exists(normal)||Directory.Exists(normal)?normal:
                Directory.EnumerateFileSystemEntries(cur).SingleOrDefault(p=>Eq(Path.GetFileName(p),part))
                ?? throw new FileNotFoundException("Не найден файл игровых данных.",normal);
        }
        return cur;
    }

    internal sealed record Section(string Name, List<KeyValuePair<string,string>> Entries)
    {
        public string? Get(string key) => Entries.FirstOrDefault(e=>e.Key==key).Value;
        public string Required(string key) => Get(key) ?? throw new InvalidDataException($"В [{Name}] нет {key}.");
    }

    internal static List<Section> ReadIni(string path)
    {
        if (new FileInfo(path).Length>16*1024*1024) throw new InvalidDataException("Слишком большой INI.");
        var bytes=File.ReadAllBytes(path);
        var sections=new List<Section>();
        if (!bytes.AsSpan().StartsWith("BINI"u8))
        {
            using var rd=new StreamReader(new MemoryStream(bytes));
            Section? current=null;
            while (rd.ReadLine() is string raw)
            {
                var line=raw.Split(';',2)[0].Trim();
                if(line.StartsWith('[')&&line.EndsWith(']'))
                    sections.Add(current=new Section(line[1..^1].Trim().ToLowerInvariant(),new()));
                else if(current is not null && line.IndexOf('=') is int p && p>0)
                    current.Entries.Add(new(line[..p].Trim().ToLowerInvariant(),line[(p+1)..].Trim().Trim('"')));
            }
            return sections;
        }

        using var b=new BinaryReader(new MemoryStream(bytes));
        b.ReadUInt32();
        int version=b.ReadInt32(),table=b.ReadInt32();
        if(version!=1||table<12||table>bytes.Length)throw new InvalidDataException("Заголовок BINI.");
        void Need(int size){if(b.BaseStream.Position+size>table)throw new InvalidDataException("Обрезан блок BINI.");}
        string Str(int off){
            if(off<0||off>=bytes.Length-table)throw new InvalidDataException("Строка BINI вне таблицы.");
            int start=table+off,end=Array.IndexOf(bytes,(byte)0,start);
            if(end<0||end-start>8192)throw new InvalidDataException("Обрезана строка BINI.");
            return Encoding.Latin1.GetString(bytes,start,end-start);
        }
        while(b.BaseStream.Position<table)
        {
            Need(4);
            var sec=new Section(Str(b.ReadUInt16()).ToLowerInvariant(),new());
            var count=b.ReadUInt16();sections.Add(sec);
            for(int j=0;j<count;j++)
            {
                Need(3);string k=Str(b.ReadUInt16()).ToLowerInvariant();int n=b.ReadByte();
                var vals=new string[n];
                for(int i=0;i<n;i++){
                    Need(1);int type=b.ReadByte();Need(type==0?1:4);
                    vals[i]=type switch{
                        0=>b.ReadByte().ToString(CultureInfo.InvariantCulture),
                        1=>b.ReadInt32().ToString(CultureInfo.InvariantCulture),
                        2=>b.ReadSingle().ToString("R",CultureInfo.InvariantCulture),
                        3=>Str(b.ReadInt32()),
                        _=>throw new InvalidDataException("Неизвестный тип BINI.")
                    };
                }
                sec.Entries.Add(new(k,string.Join(", ",vals)));
            }
        }
        return sections;
    }
}

/// <summary>Bounded flight along checked same-system waypoints.</summary>
public sealed class MiningFlight
{
    private readonly Queue<Vector3> route;
    /// <summary>Full route length in metres.</summary>
    public float Length {get;}
    /// <summary>Number of planned route legs.</summary>
    public int Waypoints {get;}
    internal float LegRemaining(Vector3 position) => route.TryPeek(out var next) ? Vector3.Distance(position,next) : 0;
    /// <summary>Whether the local position reached the final waypoint.</summary>
    public bool Arrived => route.Count == 0;

    /// <summary>Finds a route from the live origin, with an optional departure leg.</summary>
    public MiningFlight(Vector3 start, Vector3? departure, MiningDestination target, float maxLength = 95000)
    {
        if (!Finite(start) || !Finite(target.Center) || target.Hazards.Any(h => !Finite(h.Center) || !float.IsFinite(h.Radius) || h.Radius<=0))
            throw new InvalidOperationException("Координаты маршрута недействительны.");
        var points = new List<Vector3>();
        var cursor = start;
        if (departure is Vector3 leg && Finite(leg) && Vector3.Distance(leg,start)>=10 && Clear(cursor,leg,target.Hazards))
        {
            points.Add(leg);cursor=leg;
        }
        points.AddRange(FindRoute(cursor,target.Center,target.Hazards));
        foreach (var p in points){ Length+=Vector3.Distance(start,p);start=p; }
        if(Length>maxLength) throw new InvalidOperationException($"Маршрут длиннее {maxLength/1000:F0} км.");
        Waypoints=points.Count;
        route=new Queue<Vector3>(points);
    }

    internal MiningFlight(Vector3 start, IReadOnlyList<Vector3> points, IReadOnlyList<FlightSphere> hazards)
    {
        if(!Finite(start)||points.Count==0)throw new InvalidOperationException("Неверные точки облёта.");
        route=new Queue<Vector3>();
        foreach(var point in points){
            if(!Finite(point)||!Clear(start,point,hazards))
                throw new InvalidOperationException("Участок облёта перекрыт.");
            Length+=Vector3.Distance(start,point);
            route.Enqueue(point);start=point;
        }
        Waypoints=route.Count;
    }

    internal int RemainingWaypoints => route.Count;

    internal static float CruiseStep(float old,float maximum,float remaining,double dt,bool ready)
    {
        float allowed=ready ? Math.Min(maximum,MathF.Sqrt(80*80+2*85*Math.Max(0,remaining-400))) : 80;
        return Math.Clamp(allowed,Math.Max(80,old-85*(float)dt),old+70*(float)dt);
    }

    /// <summary>Advances towards the next waypoint, preserving the speed limit.</summary>
    public Vector3 Step(Vector3 pos, double seconds, out Vector3 direction,float speed=MiningDestination.Speed)
    {
        direction=Vector3.Zero;
        if(!double.IsFinite(seconds)||seconds<=0||route.Count==0)return pos;
        var leg=route.Peek()-pos;
        float distance=leg.Length();
        float step=speed*(float)Math.Min(seconds,1);
        if (distance < 0.001f) { route.Dequeue();return pos; }
        direction=leg/distance;
        if(step>=distance)return route.Dequeue();
        return pos+direction*step;
    }

    /// <summary>Checks the entire segment against all modeled hazards.</summary>
    public static bool Clear(Vector3 from,Vector3 to,IReadOnlyList<FlightSphere> hazards)
    {
        var d=to-from;
        foreach(var h in hazards){
            var t=d.LengthSquared()<0.001f?0f:Math.Clamp(Vector3.Dot(h.Center-from,d)/d.LengthSquared(),0,1);
            if(Vector3.DistanceSquared(h.Center,from+t*d)<=h.Radius*h.Radius)return false;
        }
        return true;
    }

    private static bool Finite(Vector3 p) => float.IsFinite(p.X)&&float.IsFinite(p.Y)&&float.IsFinite(p.Z);

    private static IEnumerable<Vector3> FindRoute(Vector3 from,Vector3 to,IReadOnlyList<FlightSphere> hazards)
    {
        if(Clear(from,to,hazards))return new[]{to};
        var nodes=new List<Vector3>{from,to};
        foreach(var h in hazards)
        {
            // Candidate waypoints outside an enclosing cube. Every edge is checked against all spheres.
            float d=h.Radius+500;
            for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++)
            {
                if(x==0&&y==0&&z==0)continue;
                nodes.Add(h.Center + new Vector3(x,y,z)*d);
            }
        }
        if(nodes.Count>1500)throw new InvalidOperationException("Слишком много препятствий для этого маршрута.");
        var visited=new bool[nodes.Count];
        var dist=Enumerable.Repeat(float.PositiveInfinity,nodes.Count).ToArray();
        var prev=Enumerable.Repeat(-1,nodes.Count).ToArray();
        dist[0]=0;
        for(int it=0;it<nodes.Count;it++)
        {
            int k=-1;
            for(int j=0;j<nodes.Count;j++)if(!visited[j]&&(k<0||dist[j]<dist[k]))k=j;
            if(k<0||!float.IsFinite(dist[k]))break;
            if(k==1)break;
            visited[k]=true;
            for(int j=0;j<nodes.Count;j++)
            {
                if(visited[j]||j==k)continue;
                float via=dist[k]+Vector3.Distance(nodes[k],nodes[j]);
                if(via<dist[j] && Clear(nodes[k],nodes[j],hazards)){dist[j]=via;prev[j]=k;}
            }
        }
        if(prev[1]<0)throw new InvalidOperationException("Безопасный выход не найден. Проверьте координаты вылета в журнале.");
        var path=new List<Vector3>();
        for(int j=1;j!=0;j=prev[j])path.Add(nodes[j]);
        path.Reverse();
        return path;
    }
}
