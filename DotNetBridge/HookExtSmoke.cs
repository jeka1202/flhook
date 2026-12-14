// CI-only assertions. Never copied to the distribution.
using System;
using System.IO;
using FLHook.NET;
public sealed class HookExtSmoke : Plugin {
    private static void Check(bool b,string name){if(!b)throw new Exception(name);}
    [Command("cshookextprobe")] public void Probe(Player p,string args){
        string folder=Accounts.SaveDirectory(p.Name);
        string save=Path.Combine(folder,Accounts.CharacterFileName(p.Name)+".fl");
        string second=Path.Combine(folder,"pilot2.fl");
        byte[] a=File.ReadAllBytes(save),b=File.ReadAllBytes(second);
        Check(HookExt.IniGetI(p.Id,"old_count")==17,"legacy text import");
        Check(HookExt.IniGetWS(p.Id,"old_wide")=="H\u0416","legacy Unicode");
        Check(HookExt.IniGetI("CI Pilot 2","old_count")==99,"legacy FLS1 import");
        if(args=="write"){
            HookExt.IniSetWS(p.Id,"wide","\u041F\u0440\u0438\u0432\u0435\u0442");
            HookExt.IniSetI(p.Id,"number",123456);
            HookExt.IniSetB(p.Id,"bool",true);
            HookExt.IniSetF(p.Id,"factor",1.25f);
            HookExt.IniSetS("CI Pilot 2","offline","test");
            HookExt.AddPOBEventData(p.Id,"event",7);
            var events=HookExt.RequestPOBEventData();
            Check(events[p.Id].Count==7&&events[p.Id].EventId=="event"&&HookExt.RequestPOBEventData().Count==0,"transfer queue");
            HookExt.AddMiningObj(123,"base");
            Check(HookExt.GetMiningEventObjs()[123]=="base"&&HookExt.GetMiningEventObjs().Count==1,"mining registry");
            HookExt.ClearMiningObjData();Check(HookExt.GetMiningEventObjs().Count==0,"registry clear");
        }
        Check(HookExt.IniGetWS(p.Id,"wide")=="\u041F\u0440\u0438\u0432\u0435\u0442","wide round trip");
        Check(HookExt.IniGetI(p.Id,"number")==123456&&HookExt.IniGetB(p.Id,"bool")&&HookExt.IniGetF(p.Id,"factor")==1.25f,"typed values");
        Check(HookExt.IniGetS("CI Pilot 2","offline")=="test","offline persistence");
        Check(Convert.ToBase64String(a)==Convert.ToBase64String(File.ReadAllBytes(save))&&Convert.ToBase64String(b)==Convert.ToBase64String(File.ReadAllBytes(second)),"save changed");
        p.Reply("HookExt tests passed");
    }
}
