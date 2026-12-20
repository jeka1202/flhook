using System.Numerics;

namespace FLTestClient;

/// <summary>A projectile drawn only in the local diagnostic model.</summary>
public readonly record struct ModelTracer(Vector3 Position,Vector3 Velocity);
/// <summary>A local visual marker. Never evidence of a server hit.</summary>
public readonly record struct ModelImpact(int Id,Vector3 Point)
{
    /// <summary>Moving asteroid's origin at the first contact, interpolated to the impact time.</summary>
    public Vector3 Center {get;init;}
    internal FieldLoot? Resource {get;init;}
    internal StaticRock? Fixed {get;init;}
}

/// <summary>Right-handed pinhole projection for the diagnostic view; the pilot looks along negative Z.</summary>
public static class FieldCamera
{
    /// <summary>Returns perspective coordinates and forward depth; rejects points behind the near plane.</summary>
    public static bool Project(Vector3 camera,Quaternion orientation,Vector3 world,out Vector3 view)
    {
        var p=Vector3.Transform(world-camera,Quaternion.Conjugate(orientation));
        float depth=-p.Z;
        view=depth>2?new Vector3(p.X/depth,p.Y/depth,depth):default;
        return depth>2;
    }
}

// Local geometry only: no transport, hit reports or loot operations.
internal sealed class ModelRange
{
    private readonly AsteroidHull? hull;
    private readonly float speed=180, reach=150;
    private readonly double lifetime=.9, cooldown=1;
    internal string GunName {get;}="";
    // Legacy reference retained exclusively by existing synthetic regression fixtures.
    internal ModelRange() {}
    internal ModelRange(AsteroidHull hull,GunInfo gun)
    {
        this.hull=hull;
        speed=(float)gun.MuzzleVelocity;
        reach=(float)gun.Range;
        lifetime=gun.Range/gun.MuzzleVelocity;
        cooldown=Math.Max(gun.RefireDelay,.05);
        GunName=gun.Nickname;
    }
    private ModelTracer? tracer;
    private double expires, nextShot, effectUntil, lastStep;
    private ModelImpact? effect;
    private RockMarker[] previous=[];
    internal int Shots {get;private set;}
    internal int Hits {get;private set;}
    internal ModelTracer? Tracer=>tracer;
    internal ModelImpact? Effect(double now)=>now<effectUntil?effect:null;

    internal void Fire(Vector3 origin,RockMarker target,double now,Func<Vector3,bool>? accept=null)
    {
        var model=target.Fixed?.Hull??hull;
        var aimPoint=target.Position+Vector3.Transform(model?.AimPoint??Vector3.Zero,target.Fixed?.Rotation??Quaternion.Identity);
        if(tracer.HasValue||now<nextShot||(accept is null&&Shots>=40)||
           !LocalAsteroidField.Lead(origin,new LocalRock(target.Id,aimPoint,target.Velocity),speed,reach,out var aim,out var eta)||eta>lifetime)return;
        if(accept is not null&&!accept(aim))return;
        tracer=new ModelTracer(origin,Vector3.Normalize(aim-origin)*speed);
        expires=now+lifetime;nextShot=now+cooldown;lastStep=now;Shots++;
    }

    internal ModelImpact? Advance(double now,RockMarker[] current)
    {
        ModelImpact? hit=null;
        if(tracer is {} projectile&&now>lastStep){
            float whole=(float)(now-lastStep);
            float elapsed=(float)(Math.Min(now,expires)-lastStep);
            if(elapsed>0){
                var end=projectile.Position+projectile.Velocity*elapsed;
                float first=float.PositiveInfinity;
                foreach(var rock in current){
                    var before=Array.Find(previous,r=>r.Id==rock.Id);
                    if(before.Id==0)continue;
                    var rockEnd=Vector3.Lerp(before.Position,rock.Position,Math.Clamp(elapsed/whole,0,1));
                    var from=projectile.Position-before.Position;
                    var to=end-rockEnd;
                    if(rock.Fixed is {} fixedRock){
                        var inverse=Quaternion.Conjugate(fixedRock.Rotation);
                        from=Vector3.Transform(from,inverse);to=Vector3.Transform(to,inverse);
                    }
                    var fraction=(rock.Fixed?.Hull??hull)?.Intersect(from,to)??Intersection(from,to,rock.Radius);
                    if(fraction<first){
                        first=fraction;hit=new ModelImpact(rock.Id,Vector3.Lerp(projectile.Position,end,fraction)){
                            Fixed=rock.Fixed,Center=Vector3.Lerp(before.Position,rockEnd,fraction)
                        };
                    }
                }
                if(hit.HasValue){Hits++;effect=hit;effectUntil=now+.6;}
                tracer=hit.HasValue||now>=expires?null:projectile with {Position=end};
            }else tracer=null;
            lastStep=now;
        }
        previous=current;
        return hit;
    }

    internal static float Intersection(Vector3 start,Vector3 end,float radius)
    {
        var d=end-start;
        float c=start.LengthSquared()-radius*radius;
        if(c<=0)return 0;
        float a=d.LengthSquared(),b=Vector3.Dot(start,d),disc=b*b-a*c;
        if(a<1e-8f||disc<0||b>=0)return float.PositiveInfinity;
        float t=(-b-MathF.Sqrt(disc))/a;
        return t>=0&&t<=1?t:float.PositiveInfinity;
    }
}
