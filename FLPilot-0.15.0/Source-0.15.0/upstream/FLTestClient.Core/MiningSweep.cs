using System.Numerics;

namespace FLTestClient;

public sealed partial class Bot
{
    private bool sweeping;
    private double sweepUntil, searchSince, nextSweepLog;
    private int sweepLeg;

    private static float SearchBound(LocalAsteroidSettings settings)=>
        Math.Min(500,settings.ZoneCore-settings.Radius-20);

    private void StartSweep(double now,string reason)
    {
        if(miningRun is null||sweeping)return;
        sweeping=true;sweepLeg++;sweepUntil=now+3;
        inspectionTarget=0;inspectionHolding=false;
        inspectionNextPick=sweepUntil;
        MinerNote(LogLevel.Info,$"FLMINE SEARCH #{sweepLeg} · {reason} · {FormatPoint(Position)}");
    }

    private IEnumerable<Vector3> MiningContacts(double now)=>knownObjects.Values.Concat(
        combatContacts.Values.Where(x=>now-x.SeenAt<2).Select(x=>x.Position));

    private bool ViableTarget(RockMarker rock,MiningDestination field,float bound,double now)
    {
        if(miningRun is not {} session)return true;
        var direction=Vector3.Normalize(rock.Position-Position);
        var stand=rock.Position-direction*(rock.Radius+RockApproach.Goal);
        if(Vector3.Distance(stand,field.Center)>bound-2)return false;
        var gun=session.Gun;
        return FieldVolley.ClearLine(Position,rock.Position,MiningContacts(now),Math.Max((float)gun.Range,Vector3.Distance(Position,rock.Position)))&&
            MiningFlight.Clear(Position,Position+direction*(float)gun.Range,field.Hazards);
    }

    // Follow a rising and falling loop. On the outer edge bias inward before the next step.
    private void Sweep(double now,float dt,MiningDestination field,float bound,RockMarker[] rocks)
    {
        var offset=Position-field.Center;
        var flat=new Vector3(offset.X,0,offset.Z);
        float angle=Index*2.399963f+sweepLeg*.63f;
        var radial=flat.LengthSquared()>25?Vector3.Normalize(flat):new Vector3(MathF.Cos(angle),0,MathF.Sin(angle));
        var tangent=new Vector3(-radial.Z,0,radial.X)*(Index%2==0?1:-1);
        float phase=MathF.Atan2(radial.Z,radial.X);
        var desired=tangent*12+radial*Math.Clamp((bound*.81f-flat.Length())*.35f,-16,12)
            +Vector3.UnitY*Math.Clamp((bound*.18f*MathF.Sin(2*phase+Index)-offset.Y)*.25f,-6,6);
        if(offset.Length()>bound-10)desired=-Vector3.Normalize(offset)*15+tangent*6;
        Vector3[] choices=[desired,desired+Vector3.UnitY*14,desired-Vector3.UnitY*14,
            tangent*12,-tangent*12,-radial*12,Vector3.UnitY*12,-Vector3.UnitY*12];
        bool advanced=false;
        foreach(var wish in choices){
            var delta=wish-inspectionVelocity;
            var v=inspectionVelocity+delta*Math.Min(1,RockApproach.Acceleration*dt/Math.Max(.001f,delta.Length()));
            if(v.Length()>18)v=Vector3.Normalize(v)*18;
            var step=Position+v*dt;
            if(Vector3.DistanceSquared(step,field.Center)>bound*bound||!MiningFlight.Clear(Position,step,field.Hazards))continue;
            bool clear=true;
            foreach(var rock in rocks){
                var rel=Position-rock.Position;
                var move=(v-rock.Velocity)*dt;
                float t=Math.Clamp(-Vector3.Dot(rel,move)/Math.Max(.000001f,move.LengthSquared()),0,1);
                float min=rock.Radius+6;
                if(rel.LengthSquared()<min*min ? Vector3.Dot(rel,move)<=0 : (rel+move*t).LengthSquared()<min*min){
                    clear=false;break;
                }
            }
            if(!clear||MiningContacts(now).Any(p=>Vector3.DistanceSquared(p,step)<25*25&&
                Vector3.DistanceSquared(p,step)<=Vector3.DistanceSquared(p,Position)))continue;
            Position=step;inspectionVelocity=v;advanced=true;
            if(v.LengthSquared()>.01f)orientation=AimAt(Vector3.Normalize(v));
            break;
        }
        if(!advanced)inspectionVelocity=default;
        var distance=Vector3.Distance(Position,field.Center);
        miningRun?.Hold($"Поиск · {distance:F0} м от центра");
        if(now>=nextSweepLog){
            nextSweepLog=now+5;
            MinerNote(LogLevel.Info,$"FLMINE SWEEP r={distance:F0}/{bound:F0} м pos={FormatPoint(Position)}");
        }
    }
}
