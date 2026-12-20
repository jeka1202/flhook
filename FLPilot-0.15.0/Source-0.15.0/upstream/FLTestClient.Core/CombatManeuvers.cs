using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FLTestClient;

internal enum CombatMoveMode { Chase, Strafe, BreakAway, Avoid }
internal readonly record struct CombatStep(Vector3 Position,Vector3 Facing,float Speed,CombatMoveMode Mode);

internal static class CombatSteering
{
    internal const float MaxSpeed=80, Leash=1250;
    private static Vector3 Unit(Vector3 p,Vector3 otherwise)
        => LocalAsteroidField.Finite(p)&&p.LengthSquared()>.00001f?Vector3.Normalize(p):otherwise;
    internal static Vector3 Turn(Vector3 from,Vector3 to,float cap)
    {
        from=Unit(from,-Vector3.UnitZ);to=Unit(to,from);
        float dot=Math.Clamp(Vector3.Dot(from,to),-1,1),angle=MathF.Acos(dot);
        if(angle<=cap)return to;
        var tangent=Unit(to-from*dot,Unit(Vector3.Cross(from,Vector3.UnitY),Vector3.UnitX));
        return Unit(from*MathF.Cos(cap)+tangent*MathF.Sin(cap),from);
    }
    internal static CombatStep Plan(Vector3 position,Vector3 forward,Vector3 velocity,Vector3 anchor,
        Vector3 target,Vector3 targetVelocity,float gunRange,double elapsed,float dt,bool evade,int side,
        IReadOnlyList<FlightSphere> obstacles)
    {
        dt=Math.Clamp(dt,0,.5f);
        var line=target-position;
        float distance=line.Length();
        var toward=Unit(line,forward);
        var sideway=Unit(Vector3.Cross(Vector3.UnitY,toward),Vector3.UnitX)*(side<0?-1:1);
        var vertical=Unit(Vector3.Cross(toward,sideway),Vector3.UnitY);
        var attitudeTarget=toward;
        float near=Math.Clamp(gunRange*.27f,95,210), far=Math.Clamp(gunRange*.72f,190,550);
        Vector3 desired;
        CombatMoveMode mode;
        if(distance<near||evade)
        {
            mode=CombatMoveMode.BreakAway;
            desired=Unit(-toward*.72f+sideway*.60f+vertical*.28f,-toward)*MaxSpeed;
        }
        else if(distance>far)
        {
            mode=CombatMoveMode.Chase;
            var targetLead=target+targetVelocity*Math.Clamp(distance/600,.2f,1.25f);
            attitudeTarget=Unit(targetLead-position,toward);
            desired=attitudeTarget*MaxSpeed;
        }
        else
        {
            mode=CombatMoveMode.Strafe;
            float wiggle=.26f*(float)Math.Sin(1.8*elapsed);
            float hold=Math.Clamp((distance-(near+far)*.5f)/Math.Max(far-near,1),-.30f,.30f);
            desired=(sideway*.68f+vertical*wiggle+toward*hold)*MaxSpeed;
        }
        if(Vector3.DistanceSquared(anchor,position)>1100*1100)
        {
            desired=Unit(anchor-position,-toward)*MaxSpeed*.8f;
            mode=CombatMoveMode.Avoid;
        }
        var want=velocity+(desired-velocity)*Math.Min(1f,dt*2.3f);
        if(want.LengthSquared()>MaxSpeed*MaxSpeed)want=Vector3.Normalize(want)*MaxSpeed;
        var next=position+want*dt;
        bool Clear(Vector3 end)=>Vector3.DistanceSquared(end,anchor)<=Leash*Leash&&MiningFlight.Clear(position,end,obstacles);
        if(!Clear(position+want*1.5f)||!Clear(next))
        {
            mode=CombatMoveMode.Avoid;
            var directions=new[]{sideway,-sideway,vertical,-vertical,Unit(anchor-position,-toward),-toward};
            var alternative=directions.Select(v=>v*45f).FirstOrDefault(v=>Clear(position+v*1.5f)&&Clear(position+v*dt));
            next=position+alternative*dt;
            want=alternative;
        }
        // Nose slews independently of lateral velocity, as it does under in-game strafe input.
        var facing=Turn(forward,attitudeTarget,MathF.PI/1.8f*dt);
        return new(next,facing,want.Length(),mode);
    }
}

public sealed partial class Bot
{
    private FlightCatalog? combatMap;
    private bool combatMotion;
    private bool maneuvering;
    private uint engagedObject, expiredObject;
    private double engagementStart,dodgeUntil,combatResumeAt;
    private int combatSide=1;
    private Vector3 combatAnchor,combatVelocity;
    private CombatMoveMode? lastMoveMode;
    private float combatBank;
    private MiningDestination? resumeDestination;
    private float resumeSpeed;

    /// <summary>Enables bounded client-side movement when an attack on this pilot is recognized.</summary>
    public void SetCombatManeuvers(bool enabled,FlightCatalog? map)
    {
        if(!enabled){combatMotion=false;EndCombatMotion(true,Now);MinerNote(LogLevel.Info,"FLMAN OFF");return;}
        if(map is null){MinerNote(LogLevel.Error,"Для манёвров сначала загрузите DATA с картой опасных зон.");return;}
        combatMap=map;combatMotion=true;
        SetDefensiveFire(true);
        MinerNote(LogLevel.Info,"FLMAN READY: манёвры и ответный огонь включены.");
    }

    private void AbortCombatMotion()
    {
        maneuvering=false;resumeDestination=null;combatVelocity=default;lastMoveMode=null;combatBank=0;
        engagedObject=expiredObject=0;dodgeUntil=combatResumeAt=0;
    }

    private void EndCombatMotion(bool resume,double now)
    {
        if(!maneuvering)return;
        var back=resumeDestination;
        var speed=resumeSpeed;
        var anchor=combatAnchor;
        expiredObject=engagedObject;
        combatResumeAt=now+4;
        maneuvering=false;engagedObject=0;resumeDestination=null;combatVelocity=default;lastMoveMode=null;combatBank=0;
        if(resume&&State==BotState.InSpace&&travelGate is null&&miningDestination is null)
        {
            MinerNote(LogLevel.Info,"FLMAN RESUME: бой закончен, возвращается к маршруту.");
            if(back is not null)StartMiningFlight(back,speed);
            else if(Vector3.Distance(Position,anchor)>40&&combatMap?.CombatObstacles(SystemId) is {} obstacles)
                StartMiningFlight(new(combatMap.SystemName(SystemId),"Точка до боя","",anchor,obstacles));
        }
    }

    private bool MoveCombat(double now,double dt)
    {
        if(!combatMotion||!defend||travelGate is not null)
        {
            EndCombatMotion(false,now);
            return false;
        }
        if(!DefenceActive(now))
        {
            EndCombatMotion(true,now);
            if(!defence.Active(now))expiredObject=0;
            return false;
        }
        var attacker=defence.Attacker;
        if(!defence.Fresh(now)||!combatContacts.TryGetValue(attacker,out var contact)||now-contact.SeenAt>1.2)
        {
            EndCombatMotion(true,now);
            return false;
        }
        if(combatMap?.CombatObstacles(SystemId) is not {} hazards)return false;
        var projected=contact.Position+contact.Velocity*(float)Math.Clamp(now-contact.SeenAt,0,1.2);
        if(maneuvering&&(attacker!=engagedObject||now-engagementStart>=20||
            Vector3.DistanceSquared(projected,combatAnchor)>1750*1750))
        {
            EndCombatMotion(true,now);
            return false;
        }
        if(!maneuvering)
        {
            if(attacker==expiredObject||now<combatResumeAt||routeSpeed>80.1f||Vector3.DistanceSquared(projected,Position)>1500*1500)
                return false;
            combatAnchor=Position;combatVelocity=default;engagedObject=attacker;engagementStart=now;
            combatSide=(Index%2==0)?1:-1;lastMoveMode=null;
            // A mining route belongs to its scan; park it explicitly rather than accidentally restarting a stale sector.
            if(localTarget is not null){StopLocalRockSearch();localStatus="";}
            resumeDestination=patrolPoints is null&&inspectionSettings is null?miningDestination:null;resumeSpeed=routeCruise;
            ResetMiningFlight();
            maneuvering=true;
            MinerNote(LogLevel.Event,$"FLMAN START #{attacker}.");
        }
        if((int)((now-engagementStart)/3)!=(int)((now-engagementStart-dt)/3))combatSide=-combatSide;
        float range=(float)guns.Select(g=>g.Gun.Range).Where(r=>double.IsFinite(r)&&r>20).DefaultIfEmpty(430).Max();
        var before=Position;
        var direction=Vector3.Transform(-Vector3.UnitZ,orientation);
        var hulls=combatContacts.Where(x=>now-x.Value.SeenAt<=1.2&&Vector3.DistanceSquared(before,x.Value.Position) is >2025 and <360000)
            .Select(x=>new FlightSphere("ship",x.Value.Position,45)).ToArray();
        var step=CombatSteering.Plan(before,direction,combatVelocity,combatAnchor,projected,contact.Velocity,
            range,now-engagementStart,(float)dt,now<dodgeUntil,combatSide,
            hulls.Length==0?hazards:hazards.Concat(hulls).ToArray());
        Position=step.Position;
        if(dt>.001)combatVelocity=(Position-before)/Math.Min((float)dt,.5f);
        float bank=step.Mode switch{CombatMoveMode.Strafe=>.32f*combatSide,CombatMoveMode.BreakAway=>.48f*combatSide,_=>0};
        combatBank+=(bank-combatBank)*Math.Min(1,2.6f*(float)dt);
        orientation=Quaternion.Normalize(Quaternion.Multiply(Facing(step.Facing),Quaternion.CreateFromAxisAngle(-Vector3.UnitZ,combatBank)));
        if(lastMoveMode!=step.Mode)
        {
            lastMoveMode=step.Mode;
            routeState=step.Mode switch{
                CombatMoveMode.Chase=>"Бой: сближение",CombatMoveMode.Strafe=>"Бой: боковой манёвр",
                CombatMoveMode.BreakAway=>"Бой: разрыв дистанции",_=>"Бой: обход препятствия"};
            MinerNote(LogLevel.Info,$"FLMAN {step.Mode} #{attacker} distance={Vector3.Distance(Position,projected):F0} м");
        }
        return true;
    }
}
