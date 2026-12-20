using System;
using System.Collections.Generic;
using System.Numerics;

namespace FLTestClient;

internal readonly record struct SeenLoot(uint Id,ushort FirstIndex,ushort Units,Vector3 Position,ushort SecondIndex=0);
/// <summary>Last creation position and quantity of cargo reported by FLServer.</summary>
public readonly record struct ServerCargo(uint Id,ushort Units,Vector3 Position);
internal static class ObservationWire
{
    internal static (uint Id,Vector3 Position)? Spawn(PacketReader r)
    {
        int original=r.Pos;
        try {
            if(r.Remaining<40)return null;
            var id=r.U32();
            var archetype=r.U16();
            r.Skip(16);
            int accessories=r.U8();
            if(accessories>24||r.Remaining<4*accessories+21)return null;
            r.Skip(4*accessories+4);
            var position=r.Vec();
            return id!=0&&archetype!=0&&LocalAsteroidField.Finite(position)&&position.LengthSquared()<1e12f?(id,position):null;
        }
        finally {r.Pos=original;}
    }
    internal static SeenLoot[]? Loot(PacketReader r)
    {
        // Supported legacy CREATELOOT shape; unknown format is not read as a mining award.
        if(r.Remaining<6)return null;
        r.U32();int layout=r.U8(), count=r.U8();
        if(layout!=5||count is <1 or >32||r.Remaining<36*count)return null;
        var result=new SeenLoot[count];
        for(int i=0;i<count;i++)
        {
            uint id=r.U32();ushort good=r.U16();r.F32();ushort units=r.U16();
            ushort second=r.U16();r.F32();r.F32();var p=r.Vec();r.Skip(2);
            if(id==0||good==0||units==0||!LocalAsteroidField.Finite(p))return null;
            result[i]=new(id,good,units,p,second);
        }
        return result;
    }
}

public sealed partial class Bot
{
    private readonly HashSet<uint> nearbyLoot=new();
    private readonly Dictionary<uint,(ServerCargo Item,double At)> cargoHistory=new();

    private void ResetWorldContacts(){
        ResetCombatContacts();
        cargoHistory.Clear();nearbyLoot.Clear();
    }

    private IReadOnlyList<ServerCargo> RecentCargo()
    {
        if(State!=BotState.InSpace||cargoHistory.Count==0)return Array.Empty<ServerCargo>();
        double now=Now;
        return Array.AsReadOnly(cargoHistory.Values.Where(x=>now-x.At<60&&
            Vector3.DistanceSquared(x.Item.Position,Position)<=2000*2000).OrderByDescending(x=>x.At)
            .Select(x=>x.Item).ToArray());
    }

    private bool RememberCargo(SeenLoot item,double now)
    {
        if(cargoHistory.ContainsKey(item.Id))return false;
        if(cargoHistory.Count>=256)cargoHistory.Remove(cargoHistory.MinBy(x=>x.Value.At).Key);
        cargoHistory[item.Id]=(new ServerCargo(item.Id,item.Units,item.Position),now);
        return true;
    }
    private bool observeField;
    private int lootFrames, lootDecoded;
    /// <summary>Observes server-reported cargo objects without sending a mining or pickup command.</summary>
    public void ToggleFieldObservation()
    {
        if(observeField)
        {
            MinerNote(LogLevel.Info,$"FLROCK OBS_END frames={lootFrames} decoded={lootDecoded} nearby={nearbyLoot.Count}; трюм не проверялся.");
            observeField=false;return;
        }
        observeField=true;lootFrames=lootDecoded=0;nearbyLoot.Clear();
        MinerNote(LogLevel.Info,"FLROCK OBS_START: слушаем серверные события появления груза рядом; это не приписывает его вам.");
    }
    private bool ObserveLoot(PacketReader r)
    {
        var parsed=ObservationWire.Loot(r);
        var now=Now;
        CompareCargo(parsed,now);
        if(parsed is not null&&State==BotState.InSpace){
            foreach(var item in parsed){
                if(!RememberCargo(item,now))continue;
                if(miningRun is {} run&&run.SamePilot(ShipId,SystemId))run.Receive(item,now);
            }
        }
        if(!observeField)return parsed is not null;
        lootFrames++;
        if(parsed is null)
        {
            MinerNote(LogLevel.Info,"FLROCK LOOT_FRAME: формат отличается от поддерживаемого.");
            return false;
        }
        lootDecoded++;
        foreach(var loot in parsed)
        {
            if(State!=BotState.InSpace||Vector3.DistanceSquared(Position,loot.Position)>2000*2000||
               nearbyLoot.Count>=2048||!nearbyLoot.Add(loot.Id))continue;
            MinerNote(LogLevel.Event,$"FLROCK LOOT_SEEN #{loot.Id} indices={loot.FirstIndex:X4}/{loot.SecondIndex:X4} units={loot.Units} pos={FormatPoint(loot.Position)}; источник и подбор не подтверждены.");
        }
        return true;
    }
}
