using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FLTestClient;

internal sealed class SearchPattern
{
    private readonly Vector3[] sector;
    private int next;
    internal float WorkingRadius {get;}
    internal IReadOnlyList<Vector3> Sectors=>sector;
    internal SearchPattern(MiningDestination field,LocalAsteroidSettings settings,int slot)
    {
        WorkingRadius=Math.Min(950,settings.ZoneCore-settings.Radius-35);
        if(WorkingRadius<40)throw new InvalidOperationException("Слишком мало места для обхода поля.");
        var points=new List<Vector3>();
        for(var i=0;i<8;i++)
        {
            float a=2*MathF.PI*(i+(slot%8)*.125f)/8;
            points.Add(field.Center+Math.Min(WorkingRadius*.83f,330)*new Vector3(MathF.Cos(a),i%2==0?.15f:-.15f,MathF.Sin(a)));
        }
        sector=points.Where(p=>Vector3.Distance(p,field.Center)<=WorkingRadius&&
            field.Hazards.All(h=>Vector3.Distance(h.Center,p)>h.Radius+settings.Radius+35)).ToArray();
        if(sector.Length==0)throw new InvalidOperationException("В поле не нашлось безопасных точек облёта.");
        next=(slot%sector.Length+sector.Length)%sector.Length;
    }
    internal Vector3? Next(Vector3 from,MiningDestination field)
    {
        for(int tries=0;tries<sector.Length;tries++)
        {
            var p=sector[next];next=(next+1)%sector.Length;
            if(Vector3.Distance(from,p)>65&&MiningFlight.Clear(from,p,field.Hazards))return p;
        }
        return null;
    }
}

internal readonly record struct RockSolution(LocalRock Rock, ushort GunId, GunInfo Gun, Vector3 Aim, double Eta, double Score);
internal static class RockSearch
{
    internal static RockSolution? Select(Vector3 from,Vector3 forward,Vector3 fieldCenter,float safeRadius,
        IReadOnlyList<LocalRock> candidates,IEnumerable<(ushort Id,GunInfo Gun)> guns,
        IReadOnlyList<Vector3> contacts,IReadOnlyList<FlightSphere> hazards, Func<int,bool> alreadyTried)
    {
        RockSolution? best=null;
        foreach(var g in guns)
        {
            if(!double.IsFinite(g.Gun.Range)||!double.IsFinite(g.Gun.MuzzleVelocity))continue;
            double reach=Math.Min(g.Gun.Range,2000);
            foreach(var rock in candidates)
            {
                if(alreadyTried(rock.Id)||!LocalAsteroidField.Lead(from,rock,g.Gun.MuzzleVelocity,reach,out var aim,out var eta)||
                   Vector3.DistanceSquared(aim,fieldCenter)>safeRadius*safeRadius)continue;
                var dir=Vector3.Normalize(aim-from);
                var end=from+dir*(float)reach;
                if(!MiningFlight.Clear(from,end,hazards))continue;
                if(contacts.Any(pos=>{
                    var rel=pos-from;
                    float along=Vector3.Dot(rel,dir);
                    return along>=-25&&along<=reach+25&&(rel-dir*Math.Max(0,along)).LengthSquared()<55*55;
                }))continue;
                double score=eta + .18*(1-Math.Clamp(Vector3.Dot(dir,forward),-1,1))+.00005*g.Gun.PowerUsage;
                if(best is null||score<best.Value.Score)best=new(rock,g.Id,g.Gun,aim,eta,score);
            }
        }
        return best;
    }
}
