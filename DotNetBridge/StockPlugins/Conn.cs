// Port of the original Connecticut plugin by MadHunter.
// Uses the pinned FLHook HkBeam API, not raw ForceLand for inter-system moves.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using FLHook.NET;

public sealed class Conn : Plugin {
    private sealed class Transfer {public string Character, Key, Destination, Origin;public uint OriginSystem;public bool Return;}
    private readonly Dictionary<uint,Transfer> pending=new Dictionary<uint,Transfer>();
    private bool enabled;
    private string targetBase="li06_05_base",targetSystem="li06",restrictedSystem="iw09";
    public override void OnLoad() {
        string path=GameFiles.PluginConfig("conn.cfg");
        enabled=File.Exists(path);
        foreach(var e in GameFiles.ReadIni(path)) {
            if(!e.Section.Equals("General",StringComparison.OrdinalIgnoreCase))continue;
            string v=e.Value.Split(';')[0].Trim();
            switch(e.Key.ToLowerInvariant()) {
                case "enabled": enabled=v=="1"||v.Equals("true",StringComparison.OrdinalIgnoreCase)||v.Equals("yes",StringComparison.OrdinalIgnoreCase);break;
                case "targetbase":targetBase=v;break;
                case "targetsystem":targetSystem=v;break;
                case "restrictedsystem":restrictedSystem=v;break;
            }
        }
        Log("Connecticut transfers: "+(enabled?"configured":"disabled (see conn.cfg)"));
    }
    private static bool EmptyCargo(Player p) {
        foreach(var c in p.Cargo.Items)
            if(c.Count>0&&Market.IsCommodity(c.ArchetypeId))return false;
        return true;
    }
    private string ReturnFile(Player p) {
        string character=p.Name;
        if(String.IsNullOrWhiteSpace(character))throw new InvalidOperationException("Character not selected");
        string id=Accounts.Id(character);
        if(String.IsNullOrEmpty(id))throw new InvalidOperationException("No account");
        using(var sha=SHA256.Create()) {
            string key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(id+"\n"+character.ToLowerInvariant()))).Replace("-","");
            return Path.Combine(DataDirectory,key+".return");
        }
    }
    private static void Store(string file,string origin) {
        string temp=file+".tmp";
        File.WriteAllText(temp,origin);
        if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
    }
    private static string ValidBase(string nickname) {
        if(String.IsNullOrWhiteSpace(nickname)||Universe.ResolveBase(nickname)==0)throw new InvalidOperationException("Invalid base configuration");
        return nickname;
    }
    private void Request(Player p,bool back) {
        pending.Remove(p.Id);
        if(!enabled){p.Reply("Connecticut transfers are disabled.");return;}
        try {
            if(p.InCharacterMenu){p.Reply("Select a character first.");return;}
            var loc=p.Location;
            uint targetId=Universe.ResolveBase(ValidBase(targetBase));
            uint targetSys=Universe.ResolveSystem(targetSystem), restricted=Universe.ResolveSystem(restrictedSystem);
            if(targetSys==0||restricted==0)throw new InvalidOperationException("Invalid system configuration");
            if(!back&&(loc.SystemId==targetSys||loc.SystemId==restricted)){p.Reply("ERR Cannot use command in this system or base");return;}
            if(loc.BaseId==0){p.Reply("Please dock at nearest base");return;}
            if(back&&loc.BaseId!=targetId){p.Reply("Not in correct base");return;}
            if(!EmptyCargo(p)){p.Reply("Cargo hold is not empty");return;}
            string file=ReturnFile(p),origin=ValidBase(Server.BaseNickname(loc.BaseId));
            string dest=targetBase;
            if(back){
                if(!File.Exists(file)){p.Reply("No return possible");return;}
                dest=ValidBase(File.ReadAllText(file).Trim());
            }else Store(file,origin);
            pending[p.Id]=new Transfer{Character=p.Name,Key=file,Destination=dest,Origin=origin,OriginSystem=loc.SystemId,Return=back};
            p.Reply(back?"Redirecting undock to previous base":"Redirecting undock to Connecticut.");
        }catch(Exception e){Log("Transfer not armed: "+e.Message);p.Reply("Transfer unavailable; see server log.");}
    }
    [Command("conn")] public void ToConnecticut(Player p,string args){if(args.Length!=0){p.Reply("Usage: /conn");return;}Request(p,false);}
    [Command("return")] public void ToOrigin(Player p,string args){if(args.Length!=0){p.Reply("Usage: /return");return;}Request(p,true);}
    public override void OnEvent(GameEvent e) {
        if(e.Type==EventType.Connect||e.Type==EventType.Disconnect||e.Type==EventType.CharacterSelect||e.Type==EventType.Death){pending.Remove(e.ClientId);return;}
        if(e.Type==EventType.BaseEnter){
            Transfer armed;
            if(pending.TryGetValue(e.ClientId,out armed)){
                try{if(e.A!=Universe.ResolveBase(armed.Origin))pending.Remove(e.ClientId);}
                catch{pending.Remove(e.ClientId);}
            }
            return;
        }
        if(e.Type!=EventType.PlayerLaunch||e.ClientId==0)return;
        Transfer t;if(!pending.TryGetValue(e.ClientId,out t))return;
        pending.Remove(e.ClientId);
        Player p=e.Player;
        try{
            if(!enabled||p.InCharacterMenu||p.Name!=t.Character||ReturnFile(p)!=t.Key||p.ShipId==0||p.ShipId!=e.A||p.Location.SystemId!=t.OriginSystem)return;
            if(!EmptyCargo(p)){p.SendMessage("Cargo hold is not empty; transfer cancelled.");return;}
            if(Universe.ResolveBase(t.Destination)==0)return;
            p.Beam(t.Destination);
            // Retain the return point if the cross-system move cannot be confirmed.
            if(t.Return&&p.Location.BaseId==Universe.ResolveBase(t.Destination)&&File.Exists(t.Key))File.Delete(t.Key);
            Log("Transfer requested for "+t.Character+" to "+t.Destination);
        }catch(Exception ex){Log("Transfer failed: "+ex.Message);try{p.SendMessage("Transfer failed; return point retained.");}catch{}}
    }
    public override void OnUnload(){pending.Clear();}
}
