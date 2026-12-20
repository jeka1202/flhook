using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FLTestClient;

internal static class IncomingFire
{
    internal static (uint Shooter,Vector3 Aim)? Read(PacketReader r)
    {
        uint ship=r.U32();byte flags=r.U8();
        if((flags&0x80)!=0)return null;
        float Axis(int i)=>((flags>>i)&3) switch{
            0=>r.F32(),1=>unchecked((sbyte)r.U8())*(64f/127f),
            2=>unchecked((short)r.U16())*(8192f/32767f),
            _=>float.NaN
        };
        var aim=new Vector3(Axis(0),Axis(2),Axis(4));
        int count=(flags&0x40)!=0?1:r.U8();
        if(!LocalAsteroidField.Finite(aim)||count is <1 or >32)return null;
        r.Skip(2*count);
        return ship==0?null:(ship,aim);
    }
    internal static bool Threatens(Vector3 origin,Vector3 aim,Vector3 pilot)
    {
        var delta=aim-origin;
        float line=delta.Length();
        if(line<10||line>2500||!float.IsFinite(line))return false;
        var unit=delta/line;
        var rel=pilot-origin;
        float along=Vector3.Dot(rel,unit);
        return along>=25&&along<=1250&&along<=line+30&&
            (rel-unit*along).LengthSquared()<=35*35;
    }
}

internal readonly record struct CombatPosition(Vector3 Position,Vector3 Velocity,double SeenAt);
internal sealed class DefensiveTrack
{
    internal uint Attacker {get;private set;}
    private double expires=-1;
    private double contactAt=-1;
    private Vector3 contact, velocity;
    internal bool Active(double now)=>Attacker!=0&&now<=expires;
    internal void Confirm(uint attacker,double now)
    {
        if(attacker==0)return;
        if(Attacker!=attacker||!Active(now)){Clear();Attacker=attacker;}
        expires=now+8;
    }
    internal void Seed(uint id,CombatPosition p,double now)
    {
        if(id!=Attacker||!Active(now)||p.SeenAt<contactAt||!LocalAsteroidField.Finite(p.Position))return;
        contact=p.Position;velocity=p.Velocity;contactAt=p.SeenAt;
    }
    internal void Update(uint id,Vector3 p,double now)
    {
        if(id!=Attacker||!Active(now)||!LocalAsteroidField.Finite(p))return;
        var dt=now-contactAt;
        var v=dt is >0.02 and <=2?(p-contact)/(float)dt:Vector3.Zero;
        velocity=v.LengthSquared()<=1000*1000?v:Vector3.Zero;
        contact=p;contactAt=now;
    }
    internal bool Fresh(double now)=>contactAt>=0&&now>=contactAt&&now-contactAt<=1.2;
    internal bool Lead(Vector3 origin,double now,double projectile,double range,out Vector3 aim)
    {
        aim=default;
        if(!Active(now)||!Fresh(now))return false;
        var at=contact+velocity*(float)(now-contactAt);
        return LocalAsteroidField.Lead(origin,new LocalRock(1,at,velocity),projectile,range,out aim,out _);
    }
    internal void Clear(){Attacker=0;expires=contactAt=-1;velocity=default;}
}

public sealed partial class Bot
{
    private readonly DefensiveTrack defence=new();
    private readonly Dictionary<uint,CombatPosition> combatContacts=new();
    private bool defend;
    private double nextDefensive, nextCombatLog, defensiveHoldUntil;
    private string lastCombatReason="";
    private void ForgetAttacker(uint id){combatContacts.Remove(id);if(id==defence.Attacker)defence.Clear();}
    private bool DefenceActive(double now)=>defend&&defence.Active(now);
    private void ResetCombatContacts(){combatContacts.Clear();AbortCombatMotion();defence.Clear();nextCombatLog=0;defensiveHoldUntil=0;lastCombatReason="";}
    private void NoteCombat(string reason,double now)
    {
        if(reason==lastCombatReason&&now<nextCombatLog)return;
        lastCombatReason=reason;nextCombatLog=now+3;
        MinerNote(LogLevel.Info,$"FLDEF HOLD #{defence.Attacker}: {reason}");
    }
    private void SaveCombatContact(uint id,Vector3 p,double now)
    {
        if(id==0||id==ShipId||!LocalAsteroidField.Finite(p))return;
        if(!combatContacts.ContainsKey(id)&&combatContacts.Count>=1024){
            foreach(var key in combatContacts.Where(x=>now-x.Value.SeenAt>12).Select(x=>x.Key).ToArray())combatContacts.Remove(key);
            if(combatContacts.Count>=1024)return;
        }
        var v=Vector3.Zero;
        if(combatContacts.TryGetValue(id,out var prior)&&now-prior.SeenAt is >.04 and <=2){
            v=(p-prior.Position)/(float)(now-prior.SeenAt);
            if(v.LengthSquared()>1000*1000)v=Vector3.Zero;
        }
        var entry=new CombatPosition(p,v,now);
        combatContacts[id]=entry;
        defence.Seed(id,entry,now);
    }
    /// <summary>Toggles responses to an observed attack on this pilot, without freely selecting targets.</summary>
    public void SetDefensiveFire(bool enabled)
    {
        defend=enabled;
        if(!enabled){combatMotion=false;EndCombatMotion(true,Now);}
        defence.Clear();nextDefensive=0;nextCombatLog=0;lastCombatReason="";
        MinerNote(LogLevel.Info,enabled?"FLDEF READY: урон, наводка на пилота или направленный залп.":"FLDEF OFF: ответный огонь выключен.");
        if(enabled&&opt.Weapons is null)MinerNote(LogLevel.Error,"Для ответного огня выбери DATA до подключения пилотов.");
    }

    private void ConfirmAttacker(uint id,string reason)
    {
        if(!defend||State!=BotState.InSpace||id==0||id==ShipId)return;
        // While holding a fresh attacker, a weaker indication from another ship cannot steal the lock.
        if(reason=="DIRECTED_FIRE"&&DefenceActive(Now)&&defence.Attacker!=id&&defence.Fresh(Now))return;
        if(!DefenceActive(Now)||defence.Attacker!=id)
            MinerNote(LogLevel.Event,$"FLDEF {reason} #{id}");
        defence.Confirm(id,Now);
        if(reason is "DAMAGE_FROM" or "GUIDED_AT_US")dodgeUntil=Now+1.1;
        if(combatContacts.TryGetValue(id,out var p))defence.Seed(id,p,Now);
    }

    private void OnEnemyVolley(uint id,Vector3 aim)
    {
        if(!defend||State!=BotState.InSpace||!combatContacts.TryGetValue(id,out var p)||Now-p.SeenAt>1.2)return;
        var origin=p.Position+p.Velocity*(float)Math.Clamp(Now-p.SeenAt,0,1.2);
        if(IncomingFire.Threatens(origin,aim,Position))ConfirmAttacker(id,"DIRECTED_FIRE");
    }

    private void TickDefensiveFire(double now)
    {
        if(State!=BotState.InSpace||ShipId==0||!DefenceActive(now)||now<nextDefensive)return;
        nextDefensive=now+.25;
        if(travelGate is not null){NoteCombat("переход через ворота или трассу",now);return;}
        if(routeSpeed>80.1f){NoteCombat("снижает скорость перед ответом",now);return;}
        if(power is null||guns.Count==0){NoteCombat("нет распознанного реактора или пушек: проверьте DATA и оснащение",now);return;}
        if(!defence.Fresh(now)){NoteCombat("нет свежих координат атакующего",now);return;}
        if(now<fieldShotAt){NoteCombat("перезарядка",now);return;}
        var reason="атакующий вне дальности или решение по упреждению отсутствует";
        foreach(var gun in guns)
        {
            if(gun.Gun.PowerUsage<0||gun.Gun.RefireDelay<=0||gun.Gun.MuzzleVelocity<50||gun.Gun.Range<20||
               !defence.Lead(Position,now,gun.Gun.MuzzleVelocity,Math.Min(gun.Gun.Range,2000),out var aim))continue;
            if(gun.Gun.PowerUsage>energy){reason="реактор набирает энергию";continue;}
            var d=aim-Position;
            if(d.LengthSquared()<20*20)continue;
            var dir=Vector3.Normalize(d);
            if(combatContacts.Any(o=>{
                if(o.Key==defence.Attacker||now-o.Value.SeenAt>2)return false;
                var rel=o.Value.Position-Position;var along=Vector3.Dot(rel,dir);
                return along>0&&along<=Math.Min(gun.Gun.Range,2000)&&(rel-dir*along).LengthSquared()<50*50;
            })){reason="на линии огня другой корабль";continue;}
            if(maneuvering)
            {
                if(Vector3.Dot(dir,Vector3.Transform(-Vector3.UnitZ,orientation))<.90f)
                {reason="разворачивается к цели";continue;}
            }
            else orientation=Facing(dir);
            SendObjUpdate(now-spaceStart);
            if(net is null||!net.Send(FieldVolley.Encode(ShipId,aim,new[]{gun.Id}))){
                NoteCombat("соединение не приняло залп",now);return;
            }
            defensiveHoldUntil=now+.55;
            energy-=gun.Gun.PowerUsage;
            fieldShotAt=now+Math.Max(1,gun.Gun.RefireDelay*1.05);
            MinerNote(LogLevel.Event,$"FLDEF SHOT #{defence.Attacker}; попадание не подтверждено.");
            return;
        }
        NoteCombat(reason,now);
    }
}
