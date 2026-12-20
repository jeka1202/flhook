using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Globalization;

namespace FLTestClient;

/// <summary>Checks a manually requested, local test volley without asserting any hit or loot.</summary>
public static class FieldVolley
{
    /// <summary>Parses invariant X Y Z coordinates; spaces separate the axes.</summary>
    public static Vector3? ReadPoint(string raw)
    {
        if(string.IsNullOrWhiteSpace(raw))return null;
        var parts=raw.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length!=3)throw new ArgumentException("Введите три координаты через пробел, дроби с точкой.");
        var coords=parts.Select(p=>float.TryParse(p,NumberStyles.Float,CultureInfo.InvariantCulture,out var x)&&float.IsFinite(x)
            ?x:throw new ArgumentException("Неверная координата.")).ToArray();
        return new Vector3(coords[0],coords[1],coords[2]);
    }

    /// <summary>Requires a short shot inside the stock field center corridor and a clear known line.</summary>
    public static bool Allowed(Vector3 from,Vector3 to,Vector3 center,IEnumerable<Vector3> contacts,out string reason)
    {
        bool local(Vector3 a,float radius)=>float.IsFinite(a.X)&&float.IsFinite(a.Y)&&float.IsFinite(a.Z)&&Vector3.DistanceSquared(a,center)<=radius*radius;
        if(!local(from,110)||!local(to,190)){reason="Встаньте у центра поля. Точка выстрела должна оставаться в центральной зоне.";return false;}
        var d=to-from;
        float dist=d.Length();
        if(dist<10||dist>160){reason="Тестовую точку ставьте в 10–160 м от корабля.";return false;}
        if(!ClearLine(from,to,contacts,2000)){
            reason="В направлении выстрела есть известный корабль. Залп отменён.";return false;
        }
        reason="";return true;
    }

    internal static bool ClearLine(Vector3 from,Vector3 to,IEnumerable<Vector3> contacts,float range)
    {
        float distance=Vector3.Distance(from,to);
        if(!float.IsFinite(distance)||distance<10||distance>range)return false;
        var dir=(to-from)/distance;
        // Include flight beyond the aim point to the actual weapon range.
        foreach(var c in contacts)
        {
            var rel=c-from;
            if(!float.IsFinite(rel.LengthSquared()))continue;
            float along=Vector3.Dot(rel,dir);
            if(along< -25 || along>range+25)continue;
            if((rel-dir*Math.Max(0,along)).LengthSquared()<55*55)return false;
        }
        return true;
    }

    internal static byte[] Encode(uint ship,Vector3 point,IReadOnlyList<ushort> equipment)
    {
        if(ship==0||equipment.Count is <1 or >16)throw new ArgumentOutOfRangeException(nameof(equipment));
        var w = new PacketWriter(Ch.Common,CommonOp.FireWeapon).U32(ship)
            .U8((byte)(equipment.Count==1?0x40:0)).Vec(point);
        if(equipment.Count!=1)w.U8((byte)equipment.Count);
        foreach(var id in equipment)w.U16(id);
        return w.ToArray();
    }
}

public sealed partial class Bot
{
    private double fieldShotAt;
    private WeaponData? fieldWeaponOverride, preparedFieldWeapons;

    /// <summary>Sends exactly one normal dumbfire volley from within the configured Detroit field.</summary>
    public void FireFieldVolley(MiningDestination target,Vector3? aim,WeaponData data) => TryFieldVolley(target,aim,data);

    private bool TryFieldVolley(MiningDestination target,Vector3? aim,WeaponData data)
    {
        if(State!=BotState.InSpace||ShipId==0||SystemId!=FLHash.CreateID(target.System)||miningFlight is not null||inspectionSettings is not null||localTarget is not null)
        {
            MinerNote(LogLevel.Error,"Для залпа пилот должен закончить полёт и остановиться в выбранном поле.");
            return false;
        }
        Vector3 forward=Vector3.Transform(-Vector3.UnitZ,orientation);
        var dst=aim??(Position+forward*100);
        if(!FieldVolley.Allowed(Position,dst,target.Center,knownObjects.Values,out string reason))
        {
            MinerNote(LogLevel.Error,reason);return false;
        }
        if (!ReferenceEquals(preparedFieldWeapons,data))
        {
            fieldWeaponOverride=data;
            PrepareGuns();
        }
        var now=Now;
        if(now<fieldShotAt){MinerNote(LogLevel.Info,"Пушки ещё перезаряжаются.");return false;}
        if(power is null){MinerNote(LogLevel.Error,"FLPilot не распознал установленный реактор. Проверьте DATA и конфиг корабля.");return false;}
        var distance=Vector3.Distance(Position,dst);
        var use=guns.Where(x=>x.Gun.Range>=distance&&x.Gun.Range<=2000&&x.Gun.PowerUsage>=0&&x.Gun.RefireDelay>0)
            .Take(16).ToArray();
        if(use.Length==0){MinerNote(LogLevel.Error,"Нет установленных пушек прямого огня с подходящей дальностью.");return false;}
        var cost=use.Sum(x=>x.Gun.PowerUsage);
        if(energy<cost){MinerNote(LogLevel.Info,"Реактор ещё набирает энергию.");return false;}
        var dir=Vector3.Normalize(dst-Position);
        orientation=Quaternion.CreateFromYawPitchRoll(MathF.Atan2(-dir.X,-dir.Z),MathF.Asin(Math.Clamp(dir.Y,-1f,1f)),0);
        SendObjUpdate(now-spaceStart);
        var frame=FieldVolley.Encode(ShipId,dst,use.Select(x=>x.Id).ToArray());
        if(net is null||!net.Send(frame)){MinerNote(LogLevel.Error,"Не удалось отправить залп.");return false;}
        energy-=cost;
        fieldShotAt=now+Math.Max(1,use.Max(x=>x.Gun.RefireDelay)*1.05);
        MinerNote(LogLevel.Event,$"FLFIRE SENT guns={use.Length} aim={FormatPoint(dst)}. Попадание и добыча не подтверждены.");
        return true;
    }
}
