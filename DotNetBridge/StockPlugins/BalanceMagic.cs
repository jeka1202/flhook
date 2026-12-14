// BalanceMagic original game-specific conversion and rule model.
// DamageList interception and burst-refill engine hooks are intentionally not enabled.
using System;
using System.Collections.Generic;
using System.IO;
using FLHook.NET;
public sealed class BalanceMagic : Plugin {
    private sealed class Burst {public string Ammo;public int Count,Delay;}
    private readonly Dictionary<string,float[]> damage=new Dictionary<string,float[]>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,float> armor=new Dictionary<string,float>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,Burst> bursts=new Dictionary<string,Burst>(StringComparer.OrdinalIgnoreCase);
    private bool enabled,ready;
    public override void OnLoad(){
        enabled=StockPorts.Enabled("BalanceMagic");if(!enabled)return;
        try{
            foreach(var e in GameFiles.ReadIni(StockPorts.Config("balancemagic.cfg"))){
                string[] x=IndustryData.Csv(e.Value);
                if(StockPorts.Section(e,"DamageAdjust")){
                    var a=new float[7];
                    for(int i=0;i<a.Length;i++){
                        float n=i<x.Length&&x[i].Length>0?IndustryData.Float(x[i],0,100000000):0;
                        a[i]=i>0&&n==0?a[i-1]:n;
                    }damage[e.Key]=a;
                }else if(StockPorts.Section(e,"ArmorScale"))armor[e.Key]=IndustryData.Float(x[0],0.00001f,100000);
                else if(StockPorts.Section(e,"BurstFire")&&x.Length>=3)bursts[e.Key]=new Burst{Ammo=x[0],Count=IndustryData.Int(x[1],1,100000),Delay=IndustryData.Int(x[2],0,3600000)};
            }
            ready=true;Log("Loaded "+damage.Count+" damage rules, "+armor.Count+" armor rules, "+bursts.Count+" burst rules; native damage/burst hooks pending");
        }catch(Exception e){Log("Config rejected: "+e.Message);}
    }
    // Original classes and shield divisor, isolated for later damage callback integration.
    public static float CalculateDamage(float current,float fallback,int shipClass,float[] values,float armorScale,bool shield){
        int i=shipClass==0||shipClass==1||shipClass==3?0:
              shipClass==2||shipClass==4||shipClass==5||shipClass==19?1:
              shipClass>=6&&shipClass<11?2:shipClass>=11&&shipClass<13?3:
              shipClass>=13&&shipClass<15?4:shipClass==15?5:shipClass>=16&&shipClass<19?6:-1;
        if(i<0||values==null||values.Length!=7||armorScale<=0)return fallback;
        return current-values[i]/(shield?2f:armorScale);
    }
    [Command("snacclassic")] public bool ConvertSnac(Player p){
        if(!enabled||!ready)return false;
        if(p.Location.BaseId==0){p.Reply("ERR cannot engage time machine while undocked");return true;}
        try{
            uint modern=Universe.ResolveEquipment("dsy_snova_civ"),classic=Universe.ResolveEquipment("dsy_snova_classic");
            if(modern==0||classic==0||modern==classic||!Industry.Available){p.Reply("SNAC conversion unavailable: equipment/ABI not verified.");return true;}
            var cargo=p.Cargo;int total=0;
            foreach(var c in cargo.Items)if(c.ArchetypeId==modern&&!c.Mounted&&!c.Mission&&c.Count>0)total=checked(total+c.Count);
            if(total==0){p.Reply("The time machine was disappointed to find you had no unmounted SNACs.");return true;}
            if(total>100000||!IndustryData.SafeStack(cargo,classic)){p.Reply("SNAC conversion refused: incompatible cargo.");return true;}
            int oldClassic=IndustryData.Count(cargo,classic),oldModern=IndustryData.Count(cargo,modern);
            if(total*(double)(Industry.Volume(classic)-Industry.Volume(modern))>p.RemainingHold){p.Reply("ERR Insufficient cargo space");return true;}
            string journal=Path.Combine(DataDirectory,IndustryData.CharacterKey(p)+".snac.pending");
            if(File.Exists(journal)){p.Reply("Previous conversion requires administrator reconciliation.");return true;}
            IndustryData.AtomicText(journal,DateTime.UtcNow.ToString("O")+" "+total+" "+oldModern+" "+oldClassic);
            foreach(var c in cargo.Items)if(c.ArchetypeId==modern&&!c.Mounted&&!c.Mission&&c.Count>0)p.RemoveCargo(c.SlotId,c.Count);
            if(IndustryData.Count(p.Cargo,modern)!=oldModern-total)throw new InvalidOperationException("Removal not confirmed");
            p.AddCargo(classic,total);
            if(IndustryData.Count(p.Cargo,classic)!=oldClassic+total)throw new InvalidOperationException("Conversion grant not confirmed");
            File.Delete(journal);p.Reply("The time machine converted "+total+" modern SNACs.");
        }catch(Exception e){Log("SNAC conversion halted: "+e.Message);p.Reply("Conversion unavailable; contact administrator if cargo changed.");}
        return true;
    }
}
