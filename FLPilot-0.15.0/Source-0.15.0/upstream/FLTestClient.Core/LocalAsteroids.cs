using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;

namespace FLTestClient;

internal sealed record LocalAsteroidSettings(string Archetype,int Count,float Radius,float Offset,float MaxSpeed,float ZoneCore=800)
{
    internal IReadOnlyList<MiningDestination.Section> FieldData {get;init;}=[];
    internal StaticRock[] Templates {get;init;}=[];
    internal bool StaticOnly {get;init;}
    internal OreMap? Ores {get;init;}
    internal float CubeSize {get;init;}
    internal string? CollisionPath {get;init;}

    internal static LocalAsteroidSettings ReadDetroit(string data)=>ReadField(data,"li01",MiningDestination.Detroit);

    internal static LocalAsteroidSettings ReadField(string data,string system,string zone)
    {
        var universe=MiningDestination.ReadIni(MiningDestination.Resolve(data,"UNIVERSE/universe.ini"));
        var sys=universe.Single(x=>x.Name=="system"&&string.Equals(x.Get("nickname"),system,StringComparison.OrdinalIgnoreCase));
        var zones=MiningDestination.ReadIni(MiningDestination.Resolve(data,"UNIVERSE/"+sys.Required("file")));
        var field=zones.Single(x=>x.Name=="asteroids"&&string.Equals(x.Get("zone"),zone,StringComparison.OrdinalIgnoreCase));
        var ast=MiningDestination.ReadIni(MiningDestination.Resolve(data,field.Required("file")));
        var dyn=ast.FirstOrDefault(x=>x.Name=="dynamicasteroids"&&x.Get("asteroid")!=null);
        List<MiningDestination.Section> catalog;
        try{catalog=MiningDestination.ReadIni(MiningDestination.Resolve(data,"SOLAR/asteroidarch.ini"));}
        catch(FileNotFoundException){catalog=[];}
        var ores=new OreMap(ast,zones,zone);
        var templates=StaticRock.Load(data,ast,catalog,out var side);
        if(dyn is null){
            if(templates.Length==0)throw new InvalidDataException($"Нет описания камней в {zone}.");
            return new LocalAsteroidSettings("static",32,Math.Clamp(side*1.5f,150,1000),0,0,1300){
                StaticOnly=true,Templates=templates,CubeSize=side,FieldData=ast,Ores=ores};
        }
        var name=dyn.Required("asteroid");
        var archetype=catalog.FirstOrDefault(d=>d.Name=="dynamicasteroid"&&string.Equals(d.Get("nickname"),name,StringComparison.OrdinalIgnoreCase));
        if(!int.TryParse(dyn.Required("count"),NumberStyles.None,CultureInfo.InvariantCulture,out int count)||count is <1 or >256)
            throw new InvalidDataException("Неподдерживаемое число астероидов в поле.");
        float Number(string key,float min,float max){
            if(!float.TryParse(dyn.Required(key),NumberStyles.Float,CultureInfo.InvariantCulture,out float v)||!float.IsFinite(v)||v<min||v>max)
                throw new InvalidDataException("Неподдерживаемое значение "+key);
            return v;
        }
        var radius=Number("placement_radius",25,1000);
        var shape=zones.Single(s=>s.Name=="zone"&&string.Equals(s.Get("nickname"),zone,StringComparison.OrdinalIgnoreCase));
        var axes=shape.Required("size").Split(',').Select(v=>float.Parse(v,NumberStyles.Float,CultureInfo.InvariantCulture)).ToArray();
        var kind=shape.Required("shape").ToLowerInvariant();
        if(kind=="box")axes=axes.Select(v=>v/2).ToArray();
        if(!(kind switch{"sphere"=>axes.Length==1,"ellipsoid" or "box"=>axes.Length==3,"cylinder"=>axes.Length==2,"ring"=>axes.Length==3,_=>false})||

           axes.Any(a=>!float.IsFinite(a)||a<radius+50))
            throw new InvalidDataException("В зоне нет безопасного объёма для поиска.");
        if(kind=="cylinder")axes[1]/=2;
        if(kind=="ring")axes=[(axes[0]-axes[1])/2,axes[2]/2];
        if(axes.Min()<radius+50)throw new InvalidDataException("Малый объём поля.");
        return new LocalAsteroidSettings(name,count,radius,dyn.Get("placement_offset")==null?0:Number("placement_offset",0,radius),dyn.Get("max_velocity")==null?0:Number("max_velocity",0,150),axes.Min()){FieldData=ast,Ores=ores,Templates=templates,CubeSize=side,CollisionPath=Path.ChangeExtension(archetype?.Get("da_archetype"),".sur")};
    }
}

internal readonly record struct LocalRock(int Id,Vector3 Position,Vector3 Velocity,StaticRock? Fixed=null);

internal sealed class LocalAsteroidField
{
    private sealed record Body(int Id,Vector3 Initial,Vector3 Velocity,double Spawned,StaticRock? Fixed=null);
    private readonly List<Body> bodies=new();
    private readonly LocalAsteroidSettings definition;
    private readonly Random random;
    private int next=1;
    private readonly Dictionary<Vector3,double> cooldown=new();
    private KeyValuePair<Vector3,StaticRock>[] fixedTargets=[];
    private Vector3? gridOrigin;
    private void ScanStatic(Vector3 center,double now){
        float side=definition.CubeSize;
        if(gridOrigin==null||Vector3.Distance(center,gridOrigin.Value)>Math.Min(75,side*.4f)){
            gridOrigin=center;
            var candidates=new Dictionary<Vector3,StaticRock>();
            foreach(var template in definition.Templates){
                var offset=template.Offset;
                var u=(center-offset)/side;
                var cell=new Vector3(MathF.Round(u.X),MathF.Round(u.Y),MathF.Round(u.Z));
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++)
                    candidates.TryAdd((cell+new Vector3(x,y,z))*side+offset,template);
            }
            fixedTargets=candidates.OrderBy(p=>Vector3.DistanceSquared(p.Key,center)).Take(96).ToArray();
        }
        foreach(var key in cooldown.Where(p=>p.Value<=now).Select(p=>p.Key).ToArray())cooldown.Remove(key);
        int remaining=32-bodies.Count(b=>b.Fixed!=null);
        foreach(var (p,template) in fixedTargets){
            if(remaining<=0)break;
            if(Vector3.Distance(center,p)>definition.Radius||cooldown.ContainsKey(p)||bodies.Any(b=>b.Initial==p))continue;
            bodies.Add(new Body(next++,p,Vector3.Zero,now,template));remaining--;
        }
    }
    private double lastTime;
    private Vector3? lastCenter;

    internal LocalAsteroidField(LocalAsteroidSettings definition,int seed)
    {
        this.definition=definition;
        random=new Random(seed);
    }

    internal LocalRock[] Update(Vector3 center,double now)
    {
        if(!Finite(center)||!double.IsFinite(now)||now<0)return Array.Empty<LocalRock>();
        if(now<lastTime||lastCenter.HasValue&&Vector3.Distance(lastCenter.Value,center)>definition.Radius*2)bodies.Clear();
        lastTime=now;lastCenter=center;
        foreach(var b in bodies.ToArray()){
            var step=Read(b,now);
            if(Vector3.Distance(step.Position,center)>definition.Radius)bodies.Remove(b);
        }
        if(definition.CubeSize>0)ScanStatic(center,now);
        int dynamicCount=definition.StaticOnly?0:definition.Count-bodies.Count(b=>b.Fixed==null);
        while(dynamicCount-->0){
            // Client-side recreation from the field's local radius, offset and speed cap;
            // not a claim that FL's original RNG or sampled starting positions are identical.
            float minimum=Math.Clamp(definition.Offset*.55f,10,definition.Radius*.7f);
            float range=minimum+(definition.Radius*.94f-minimum)*(float)random.NextDouble();
            var pos=center+Direction()*range;
            var speed=definition.MaxSpeed*(.2f+.8f*(float)random.NextDouble());
            bodies.Add(new Body(next++,pos,Direction()*speed,now));
        }
        return bodies.Select(b=>Read(b,now)).ToArray();
    }

    internal bool Remove(int id){
        if(definition.CubeSize>0&&bodies.FirstOrDefault(b=>b.Id==id) is {Fixed:not null} body)cooldown[body.Initial]=lastTime+8;
        return bodies.RemoveAll(a=>a.Id==id)==1;
    }
    private static LocalRock Read(Body b,double now)=>new(b.Id,b.Initial+b.Velocity*(float)(now-b.Spawned),b.Velocity,b.Fixed);
    private Vector3 Direction(){
        float y=(float)random.NextDouble()*2-1,a=(float)(random.NextDouble()*2*Math.PI),s=MathF.Sqrt(1-y*y);
        return new Vector3(MathF.Cos(a)*s,y,MathF.Sin(a)*s);
    }
    internal static bool Finite(Vector3 v)=>float.IsFinite(v.X)&&float.IsFinite(v.Y)&&float.IsFinite(v.Z);
    internal static bool Lead(Vector3 origin,LocalRock rock,double speed,double maxRange,out Vector3 point,out double time)
    {
        point=default;time=0;
        if(!Finite(origin)||!Finite(rock.Position)||!Finite(rock.Velocity)||!double.IsFinite(speed)||speed<=0||!double.IsFinite(maxRange)||maxRange<10)return false;
        var relative=rock.Position-origin;
        double a=rock.Velocity.LengthSquared()-speed*speed;
        double b=2*Vector3.Dot(relative,rock.Velocity);
        double c=relative.LengthSquared(),d=b*b-4*a*c;
        if(d<0)return false;
        if(Math.Abs(a)<1e-6)
            time=b<0?-c/b:double.PositiveInfinity;
        else
        {
            // Stable roots; retain the earliest positive intercept even if a fast target is approaching.
            double q=-.5*(b+Math.CopySign(Math.Sqrt(d),b));
            double t0=q/a,t1=Math.Abs(q)>1e-10?c/q:double.NaN;
            time=Math.Min(t0>0?t0:double.PositiveInfinity,t1>0?t1:double.PositiveInfinity);
        }
        if(!double.IsFinite(time)||time<=0||time>1||speed*time>maxRange||speed*time<10)return false;
        point=rock.Position+rock.Velocity*(float)time;
        return Finite(point);
    }
}
