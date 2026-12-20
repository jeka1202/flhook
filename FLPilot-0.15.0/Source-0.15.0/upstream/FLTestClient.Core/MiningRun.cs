using System.Globalization;
using System.Numerics;

namespace FLTestClient;

// Derived from the field selected in DATA. No count, object or position comes from the UI or a recorded shot.
internal sealed record FieldLoot(uint Container,uint Commodity,ushort Min,ushort Max,string? Difficulty)
{
    internal bool AimOnly {get;init;}
    internal string Name {get;init;}="—";
    internal static FieldLoot Read(IReadOnlyList<MiningDestination.Section> sections,string? zone=null,bool fixedRock=false)
    {
        var rows=sections.Where(s=>s.Name=="lootablezone");
        var spec=zone==null?null:rows.FirstOrDefault(s=>string.Equals(s.Get("zone"),zone,StringComparison.OrdinalIgnoreCase));
        spec??=rows.FirstOrDefault(s=>string.IsNullOrWhiteSpace(s.Get("zone")));
        string prefix=fixedRock?"asteroid_loot_":"dynamic_loot_";
        if(spec?.Get(prefix+"commodity") is null)return new(0,0,0,0,null);
        var crate=spec.Required(prefix+"container");
        var good=spec.Required(prefix+"commodity");
        var pair=spec.Required(prefix+"count").Split(',',StringSplitOptions.TrimEntries);
        if(string.IsNullOrWhiteSpace(crate)||
           string.IsNullOrWhiteSpace(good)||
           pair.Length!=2||!ushort.TryParse(pair[0],NumberStyles.None,CultureInfo.InvariantCulture,out ushort min)||
           !ushort.TryParse(pair[1],NumberStyles.None,CultureInfo.InvariantCulture,out ushort max)||min==0||min>max)
            throw new InvalidDataException("Проверьте тип контейнера, товар и диапазон количества в LootableZone.");
        return new(FLHash.CreateID(crate),FLHash.CreateID(good),min,max,spec.Get(prefix+"difficulty")){Name=good};
    }

    internal ushort Roll(Random random)=>(ushort)random.Next(Min,Max+1);
}

internal static class MiningWire
{
    // The destruction origin is the asteroid's center. The shell contact is a distinct point.
    internal static byte[] Mined(uint system,Vector3 center,FieldLoot loot,ushort units)
    {
        if(system==0||loot.Max==0||units<loot.Min||units>loot.Max||!LocalAsteroidField.Finite(center))
            throw new ArgumentException("Неверные данные добычи.");
        return new PacketWriter(Ch.Client,ClientOp.MineAsteroid).U32(system).Vec(center)
            .U32(loot.Container).U32(loot.Commodity).U32(units).ToArray();
    }
    internal static byte[] Collision(uint munition,uint ship,Vector3 point)
    {
        if(ship==0||munition==0||!LocalAsteroidField.Finite(point))throw new ArgumentException("Неверные данные столкновения.");
        // Dynamic rocks have no server object ID. Never send the local marker ID as a ship target.
        return new PacketWriter(Ch.Client,ClientOp.MunCollision).U32(munition).U32(ship).U32(0).U16(1).Vec(point).ToArray();
    }
}

/// <summary>Per-pilot evidence of mining. Matched counts server-created objects in space, never inventory.</summary>
public sealed record MiningProgress(int Shots,int Reports,int Matched,long Units,uint LastObject,bool Waiting,string Status);

internal sealed class MiningRun(uint ship,uint system,FieldLoot loot,GunInfo gun,int? limit,
    Func<byte[],bool> send,Action<LogLevel,string> log)
{
    private sealed record Pending(Vector3 Center,ushort Units,double Time);
    private readonly HashSet<uint> seen=[];
    private readonly Queue<uint> recentIds=new();
    private Pending? pending;
    private FieldLoot activeLoot=new(0,0,0,0,null);
    private int rounds;
    private int shots,reports,matched;
    private long units;
    private uint lastId;
    private bool failed;
    private string status="Поиск цели";
    private const double ReplySeconds=3;
    internal GunInfo Gun=>gun;
    internal bool Ready=>!failed&&rounds==0&&pending is null&&(limit is null||shots<limit.Value);
    internal bool Done=>rounds==0&&pending is null&&(failed||(limit.HasValue&&shots>=limit.Value));
    internal bool SamePilot(uint current,uint location)=>ship!=0&&current==ship&&location==system;
    internal MiningProgress Progress=>new(shots,reports,matched,units,lastId,pending is not null,status);
    internal void Hold(string text){if(Ready)status=text;}
    internal void Fail(string text){failed=true;status=text;log(LogLevel.Error,"FLMINE ERROR · "+text);}

    // Only called once the model has a valid intercept, a clear shot and energy for the selected mounts.
    internal bool Launch(Vector3 aim,ushort[] mounts)
    {
        if(!Ready||!LocalAsteroidField.Finite(aim)||mounts.Length is <1 or >16||
           mounts.Any(id=>id==0)||mounts.Distinct().Count()!=mounts.Length)return false;
        if(!send(FieldVolley.Encode(ship,aim,mounts))){
            failed=true;status="Ошибка отправки залпа";
            log(LogLevel.Error,"FLMINE FIRE_FAILED. Серверный отчёт отменён.");return false;
        }
        rounds=mounts.Length;shots++;
        status="Снаряд в полёте";
        log(LogLevel.Event,$"FLMINE FIRE #{shots} ship={ship} guns={rounds} aim={At(aim)}");
        return true;
    }

    // Consumes each accepted volley once. Calling Resolve again, even after a timeout, cannot repeat it.
    internal void Resolve(ModelImpact? impact,double now,Random random)
    {
        int fired=rounds;
        rounds=0;
        if(fired==0)return;
        if(impact is not {} hit){
            status="Промах";log(LogLevel.Info,$"FLMINE MISS #{shots}");return;
        }
        activeLoot=hit.Resource??loot;
        if(activeLoot.AimOnly){
            status="Залп по расчётной цели";
            log(LogLevel.Info,$"FLMINE AIM_ONLY #{shots} · без отчёта о попадании и руде.");return;
        }
        ushort count=activeLoot.Roll(random);
        bool requested=activeLoot.Max!=0&&send(MiningWire.Mined(system,hit.Center,activeLoot,count));
        if(requested){
            reports++;pending=new(hit.Center,count,now);
            status="Ожидание CREATELOOT";
        }
        int delivered=0;
        // The same mounted gun type uses one shared center-line trajectory in the current model.
        for(int i=0;i<fired;i++){
            if(!send(MiningWire.Collision(gun.MunitionId,ship,hit.Point)))break;
            delivered++;
        }
        if(activeLoot.Max==0&&delivered==fired){
            status="Попадание без добычи";log(LogLevel.Event,$"FLMINE FIRE_ONLY #{shots} · без руды");return;
        }
        if(!requested||delivered!=fired){
            failed=true;status="Ошибка передачи";
            log(LogLevel.Error,$"FLMINE SEND_FAILED #{shots} mine={requested} collision={delivered}/{fired}. Повтора нет.");
        }else{
            log(LogLevel.Event,$"FLMINE REPORT #{shots} rock={hit.Id} center={At(hit.Center)} contact={At(hit.Point)} commodity={activeLoot.Name} units={count} collisions={delivered}");
        }
    }
    internal void Expire(double now)
    {
        if(pending is not {} p||now-p.Time<ReplySeconds)return;
        pending=null;status="Нет подходящего CREATELOOT";
        log(LogLevel.Info,$"FLMINE TIMEOUT #{shots} за {ReplySeconds} с. Повторного запроса нет.");
    }
    internal void Receive(SeenLoot item,double now)
    {
        if(!seen.Add(item.Id))return;
        recentIds.Enqueue(item.Id);
        if(recentIds.Count>4096)seen.Remove(recentIds.Dequeue());
        if(pending is not {} p||now<p.Time||now-p.Time>=ReplySeconds)return;
        float distance=Vector3.Distance(p.Center,item.Position);
        if(item.Units!=p.Units||!(distance<=2f))return;
        // These are short indices from the two supplied Detroit captures, not nickname hashes.
        bool known=system==FLHash.CreateID("li01")&&activeLoot.Commodity==FLHash.CreateID("commodity_scrap_metal")&&activeLoot.Container==FLHash.CreateID("lootcrate_ast_loot_metal");
        if(known&&(item.FirstIndex!=0x038b||item.SecondIndex!=0x0319)){
            log(LogLevel.Info,$"FLMINE OTHER #{item.Id} индексы {item.FirstIndex:X4}/{item.SecondIndex:X4}. Сверьте DATA.");
            return;
        }
        if(!known){
            pending=null;status=$"Груз #{item.Id} · тип не проверен";
            log(LogLevel.Info,$"FLMINE LOOT_NEAR #{item.Id} {item.Units} ед. Совпали позиция и количество, тип не подтверждён.");
            return;
        }
        pending=null;matched++;units+=item.Units;lastId=item.Id;status=$"Груз #{lastId} · {item.Units} ед.";
        log(LogLevel.Success,$"FLMINE LOOT_MATCH #{shots} id={item.Id} units={item.Units} pos={At(item.Position)} delta={distance:F2} м dt={(now-p.Time)*1000:F0} мс");
    }
    internal void End()=>log(LogLevel.Info,$"FLMINE END залпов={shots} отчётов={reports} совпадений={matched} в космосе={units} ед. ожидается={(pending is null?0:1)}");
    private static string At(Vector3 p)=>FormattableString.Invariant($"({p.X:F2}, {p.Y:F2}, {p.Z:F2})");
}
