using System.Numerics;

namespace FLTestClient;

/// <summary>A locally generated rock marker. Radius is a visual and safety proxy, not stock collision data.</summary>
public readonly record struct RockMarker(int Id,Vector3 Position,Vector3 Velocity,float Radius){internal StaticRock? Fixed {get;init;}}

/// <summary>Read-only view of a single pilot's diagnostic field.</summary>
public sealed record RockInspectionSnapshot(Vector3 Center,float Radius,Vector3 Ship,Vector3 Velocity,
    IReadOnlyList<RockMarker> Rocks,int TargetId,float? Gap,string Status)
{
    /// <summary>Current ship orientation used by the optional first-person camera.</summary>
    public Quaternion Orientation {get;init;}=Quaternion.Identity;
    /// <summary>Active simulated shot, if any.</summary>
    public ModelTracer? Tracer {get;init;}
    /// <summary>Recent simulated impact, if any.</summary>
    public ModelImpact? Impact {get;init;}
    /// <summary>Whether this inspection runs the local range.</summary>
    public bool LocalFire {get;init;}
    /// <summary>Simulated shots taken.</summary>
    public int LocalShots {get;init;}
    /// <summary>Simulated impacts recorded.</summary>
    public int LocalHits {get;init;}
    /// <summary>Present only when the operator started the network mode.</summary>
    public MiningProgress? Mining {get;init;}
    /// <summary>Server positions to overlay on the inspection view.</summary>
    public IReadOnlyList<ServerCargo> Cargo {get;init;}=Array.Empty<ServerCargo>();
}

internal static class RockApproach
{
    internal const float RockRadius=8, Goal=50, Speed=25, Acceleration=24;
    internal static float Gap(Vector3 ship,RockMarker target)=>Vector3.Distance(ship,target.Position)-target.Radius;
    internal static Vector3 Velocity(Vector3 ship,Vector3 old,RockMarker target,float dt)
    {
        var delta=target.Position-ship;
        float distance=delta.Length();
        var direction=distance>.001f?delta/distance:Vector3.UnitX;
        float error=distance-target.Radius-Goal;
        float closure=Math.Clamp(error*1.35f,-18,18);
        var desired=Limit(target.Velocity+direction*closure,Speed);
        return Limit(old+Limit(desired-old,Acceleration*dt),Speed);
    }
    private static Vector3 Limit(Vector3 v,float max)
    {
        float n=v.Length();
        return n>max?v*(max/n):v;
    }

    internal static bool Clear(Vector3 from,Vector3 to,IReadOnlyList<RockMarker> rocks,float dt)
    {
        foreach(var rock in rocks){
            var start=from-rock.Position;
            var end=to-(rock.Position+rock.Velocity*dt);
            var sweep=end-start;
            float t=sweep.LengthSquared()<.00001f?0:Math.Clamp(-Vector3.Dot(start,sweep)/sweep.LengthSquared(),0,1);
            if((start+t*sweep).LengthSquared()<=MathF.Pow(rock.Radius+6,2))return false;
        }
        return true;
    }
}

public sealed partial class Bot
{
    private LocalAsteroidSettings? inspectionSettings;
    private LocalAsteroidField? inspectionField;
    private RockInspectionSnapshot? inspectionView;
    private Vector3 inspectionVelocity;
    private int inspectionTarget,inspectionBlocked;
    private static Quaternion AimAt(Vector3 direction)=>Quaternion.CreateFromYawPitchRoll(
        MathF.Atan2(-direction.X,-direction.Z),MathF.Asin(Math.Clamp(direction.Y,-1f,1f)),0);
    private double inspectionNextPick,inspectionRetryAt;
    private bool inspectionHolding;
    private ModelRange? modelRange;
    private AsteroidHull? inspectionHull;

    /// <summary>Uses ordinary navigation to reach Detroit, then approaches one model rock, with optional simulation-only fire.</summary>
    public void StartRockInspection(MiningDestination field,string data,float cruise,bool localFire=false)
        =>StartInspection(field,data,cruise,localFire,null);

    private void StartInspection(MiningDestination field,string data,float cruise,bool localFire,MiningOrder? order)
    {
        if(State is not (BotState.InBase or BotState.InSpace)||SystemId!=FLHash.CreateID(field.System)){
            MinerNote(LogLevel.Error,"Пилот должен находиться в системе выбранного поля.");return;
        }
        if(DefenceActive(Now)||maneuvering){
            MinerNote(LogLevel.Error,"Подлёт не начат: пилот в бою.");return;
        }
        LocalAsteroidSettings settings;
        AsteroidHull? hull=null;
        FieldLoot? loot=null;
        try {
            settings=LocalAsteroidSettings.ReadField(data,field.System,field.Zone);
            if(float.IsFinite(field.WorkingRadius)){
                float radius=Math.Min(settings.Radius,field.WorkingRadius-60);
                if(radius<25)throw new InvalidDataException("Пилот у границы поля. Перелетите ближе к центру.");
                settings=settings with{ZoneCore=field.WorkingRadius,Radius=radius,Offset=Math.Min(settings.Offset,radius)};
            }
            if(order is not null){
                if(comparison is not null)
                    throw new InvalidOperationException("Сначала завершите сверку.");
                loot=settings.Ores?.At(field.Center,settings.StaticOnly)??new FieldLoot(0,0,0,0,null);
                MinerNote(LogLevel.Info,$"FLMINE FIELD · статических целей в Cube с SUR {settings.Templates.Count(t=>!t.Hull.Approximate)}/{settings.Templates.Length}, подзоны по координатам цели.");
            }
            if(localFire){
                if(settings.CollisionPath is string path){
                    try{hull=AsteroidHull.Load(MiningDestination.Resolve(data,path));}
                    catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException){
                        MinerNote(LogLevel.Info,"FLMINE SUR · "+e.Message);
                    }
                }
                if(settings.StaticOnly)hull=settings.Templates.FirstOrDefault(t=>!t.Hull.Approximate)?.Hull;
                if(hull==null){
                    hull=AsteroidHull.AimMarker();
                    if(order!=null)loot=new FieldLoot(0,0,0,0,null){AimOnly=true};
                    MinerNote(LogLevel.Info,"FLMINE AIM_ONLY · по целям без SUR возможны только залпы.");
                }
            }
        } catch (Exception ex) when(ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException or InvalidOperationException or FormatException or ArgumentException) {
            MinerNote(LogLevel.Error,"Подлёт не начат: "+ex.Message);return;
        }
        StartFastFlight(field,cruise);
        if(miningDestination is null)return;
        inspectionSettings=settings;
        inspectionHull=hull;
        miningOrder=order;miningLoot=loot;
        if(order is not null && !ReferenceEquals(order.Weapons,preparedFieldWeapons)){
            fieldWeaponOverride=order.Weapons;
            if(State==BotState.InSpace)PrepareGuns();
        }
        routeState=$"Поле: {field.Zone}";
        MinerNote(LogLevel.Info,order is null ? "FLVISOR APPROACH · подлёт без сетевой стрельбы."
            : $"FLMINE APPROACH · {field.System} / {field.Zone}, {(order.Limit is null?"непрерывная добыча":"один залп")}. {loot!.Name} по DATA {loot!.Min}–{loot.Max} ед., difficulty={loot.Difficulty??"—"}.");
    }

    /// <summary>Stops only the diagnostic approach or holding mode.</summary>
    public void StopRockInspection()
    {
        if(inspectionSettings is null)return;
        CancelMiningFlight();
        MinerNote(LogLevel.Info,"FLVISOR STOP");
    }

    private void ResetRockInspection()
    {
        sweeping=false;sweepLeg=0;nextSweepLog=searchSince=sweepUntil=0;
        miningRun?.End();miningRun=null;miningOrder=null;miningLoot=null;
        inspectionSettings=null;inspectionField=null;inspectionView=null;modelRange=null;inspectionHull=null;
        inspectionVelocity=default;inspectionTarget=inspectionBlocked=0;inspectionNextPick=inspectionRetryAt=0;inspectionHolding=false;
    }
    private void BeginRockInspection(double now)
    {
        if(inspectionSettings is not {} settings)return;
        miningFlight=null;routeSpeed=0;SetCruise(false);
        if(inspectionHull is {} hull){
            var gun=guns.Where(m=>miningOrder is null||m.Id!=0&&CanMineWith(m.Gun)).Select(g=>g.Gun)
                .FirstOrDefault(g=>double.IsFinite(g.MuzzleVelocity)&&g.MuzzleVelocity is >1 and <50_000&&
                double.IsFinite(g.Range)&&g.Range is >10 and <500_000&&double.IsFinite(g.RefireDelay)&&g.RefireDelay>=0);
            if(gun is null){
                MinerNote(LogLevel.Error,"FLVISOR · проверьте DATA, реактор и наличие установленной энергетической пушки прямого огня.");
                StopRockInspection();return;
            }
            modelRange=new ModelRange(hull,gun);
            if(miningOrder is {} order&&miningLoot is {} loot)
                miningRun=new MiningRun(ShipId,SystemId,loot,gun,order.Limit,order.Send,MinerNote);
            MinerNote(LogLevel.Event,$"FLVISOR BALLISTICS {gun.Nickname}: {gun.MuzzleVelocity:F0} м/с, {gun.Range/gun.MuzzleVelocity:F2} с; SUR: {hull.Faces} граней. {(miningRun is null?"Локально":"Сетевая добыча")}.");
        }
        inspectionField=new LocalAsteroidField(settings,unchecked(Environment.TickCount*397+Index));
        routeDeadline=miningOrder is {Limit:null}?double.PositiveInfinity:now+120;searchSince=now;
        if(miningRun is not null)MinerNote(LogLevel.Info,$"FLMINE RANGE · поиск в сфере {SearchBound(settings):F0} м, обзор {settings.Radius:F0} м");
        routeState="Поле: поиск камня";
        MinerNote(LogLevel.Info,"FLVISOR START: камни локальной модели, цель 50 м до поверхности.");
    }

    private bool MoveRockInspection(double now,double dt)
    {
        if(inspectionField is not {} model||inspectionSettings is not {} settings||miningDestination is not {} field)return false;
        if(State!=BotState.InSpace||ShipId!=routeShip||SystemId!=FLHash.CreateID(field.System)||DefenceActive(now)){
            StopRockInspection();return true;
        }
        if(miningRun is {} session){
            session.Expire(now);
            if(!session.SamePilot(ShipId,SystemId)||session.Done){
                CompleteMining(session);return true;
            }
        }
        float seconds=(float)Math.Clamp(dt,0,.25);
        var scanCenter=miningRun is null?field.Center:Position;
        float bound=miningRun is null?Math.Min(settings.ZoneCore-20,settings.Radius+20):SearchBound(settings);
        var rocks=model.Update(scanCenter,now).Select(r=>new RockMarker(r.Id,r.Position,r.Velocity,r.Fixed?.Hull.Extent??inspectionHull?.Extent??RockApproach.RockRadius){Fixed=r.Fixed}).ToArray();
        bool flying=modelRange?.Tracer is not null;
        var impact=modelRange?.Advance(now,rocks);
        if(impact is ModelImpact contact){
            var precise=(contact.Fixed?.Hull??inspectionHull) is {Approximate:false};
            var item=precise?settings.Ores?.At(contact.Center,contact.Fixed!=null):new FieldLoot(0,0,0,0,null){AimOnly=true};
            impact=contact with{Resource=item};
            if(miningRun!=null)MinerNote(LogLevel.Info,$"FLMINE TARGET {contact.Fixed?.Name??settings.Archetype} {(precise?"SUR":"AIM_ONLY")} товар={item?.Name??"—"}");
            if(!model.Remove(contact.Id)){StopRockInspection();return true;}
            rocks=rocks.Where(r=>r.Id!=contact.Id).ToArray();
            if(miningRun is null)MinerNote(LogLevel.Info,$"FLVISOR HIT_LOCAL #{contact.Id} · попадание только в модели.");
            else if(Vector3.Distance(contact.Center,field.Center)>settings.ZoneCore||
                    Vector3.Distance(contact.Point,field.Center)>settings.ZoneCore){
                MinerNote(LogLevel.Error,"FLMINE · контакт вне рабочей зоны. Добыча прервана.");
                StopRockInspection();return true;
            }
        }
        if(flying&&modelRange?.Tracer is null&&miningRun is {} run)
            run.Resolve(impact,now,random);
        if(miningRun is {} current){
            if(!current.Ready||flying)searchSince=now;
            else if(!sweeping&&now-searchSince>=8)StartSweep(now,"нет залпа 8 с");
        }
        var pick=Array.Find(rocks,r=>r.Id==inspectionTarget);
        if(pick.Id==0&&inspectionTarget!=0){
            MinerNote(LogLevel.Info,$"FLVISOR LOST #{inspectionTarget}; поиск новой цели.");
            inspectionTarget=0;inspectionVelocity=default;inspectionHolding=false;inspectionNextPick=now+.5;
        }
        if(pick.Id==0&&now>=inspectionNextPick&&(!sweeping||now>=sweepUntil)){
            pick=rocks.Where(r=>(r.Id!=inspectionBlocked||now>=inspectionRetryAt)&&RockApproach.Gap(Position,r)>16 && ViableTarget(r,field,bound,now)&&
                    MiningFlight.Clear(Position,Vector3.Lerp(Position,r.Position,.65f),field.Hazards))
                .OrderBy(r=>(r.Fixed?.Hull??inspectionHull)?.Approximate==true?2:settings.Ores?.At(r.Position,r.Fixed!=null).Max>0?0:1)
                .ThenBy(r=>RockApproach.Gap(Position,r)<RockApproach.Goal?1:0)
                .ThenBy(r=>Vector3.DistanceSquared(Position,r.Position)).FirstOrDefault();
            inspectionTarget=pick.Id;
            inspectionNextPick=now+.5;
            if(pick.Id==0&&miningRun is {Ready:true})StartSweep(now,"нет доступной цели");
            if(pick.Id!=0&&sweeping){
                sweeping=false;searchSince=now;
                miningRun?.Hold("Подлёт к цели");
                MinerNote(LogLevel.Info,$"FLMINE REACQUIRE #{pick.Id} · {FormatPoint(Position)}");
            }
            if(pick.Id!=0)MinerNote(LogLevel.Info,$"FLVISOR TARGET #{pick.Id}: {RockApproach.Gap(Position,pick):F0} м до поверхности.");
        }

        float? gap=null;
        string status="Поиск цели";
        if(sweeping){
            Sweep(now,seconds,field,bound,rocks);
            status="Поиск в сфере";
        }else if(pick.Id!=0){
            var velocity=RockApproach.Velocity(Position,inspectionVelocity,pick,seconds);
            var step=Position+velocity*seconds;

            if(Vector3.DistanceSquared(step,field.Center)>bound*bound||
               !MiningFlight.Clear(Position,step,field.Hazards)||!RockApproach.Clear(Position,step,rocks,seconds)){
                status="Препятствие: поиск";
                inspectionBlocked=pick.Id;inspectionRetryAt=now+5;
                inspectionTarget=0;inspectionVelocity=default;inspectionNextPick=now+1.0;inspectionHolding=false;
                routeState=status;
                StartSweep(now,"путь перекрыт");
                MinerNote(LogLevel.Info,$"FLVISOR HOLD #{pick.Id}: путь перекрыт.");
            }else{
                Position=step;inspectionVelocity=velocity;
                var direction=pick.Position-Position;
                if(direction.LengthSquared()>.001f)orientation=AimAt(Vector3.Normalize(direction));
                gap=RockApproach.Gap(Position,pick);
                bool holding=gap is >=45 and <=55;
                status=holding?"Держит дистанцию":"Сближение";
                if(holding&&!inspectionHolding)MinerNote(LogLevel.Info,$"FLVISOR TRACK #{pick.Id}: {gap:F1} м (модель).");
                inspectionHolding=holding;
                if(holding&&modelRange is {} range){
                    if(miningRun is {} active)TryMiningShot(active,range,pick,field,now);
                    else range.Fire(Position,pick,now);
                }
            }
        }
        routeState=gap.HasValue?$"{status} · #{inspectionTarget} · {gap.Value:F0} м":status;
        inspectionView=new RockInspectionSnapshot(scanCenter,settings.Radius,Position,inspectionVelocity,
            Array.AsReadOnly(rocks),inspectionTarget,gap,status){
            Orientation=orientation,Tracer=modelRange?.Tracer,Impact=modelRange?.Effect(now),
            Mining=miningRun?.Progress,LocalFire=modelRange is not null&&miningRun is null,LocalShots=modelRange?.Shots??0,LocalHits=modelRange?.Hits??0
        };
        return true;
    }
}
