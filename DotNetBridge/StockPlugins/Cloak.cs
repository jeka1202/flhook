// Original cloak plugin state machine, configured mounted cloak devices only.
// Requires a reviewed, SHA-pinned engine and explicit test opt-in.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using FLHook.NET;
public sealed class Cloak : Plugin {
    private sealed class Device {public uint Arch;public int Warmup,Cooldown,HoldLimit;public bool Drain,Single;public readonly Dictionary<uint,int> Fuel=new Dictionary<uint,int>();}
    private sealed class Disruptor {public uint Arch,Ammo,Sound;public int Amount,Cooldown;public float Range;}
    private sealed class State {public string Name;public uint Ship,Slot;public Device Device;public int Mode;public long Due,NextFuel,Blocked,NextSync;public bool Consumed;}
    private readonly Dictionary<uint,Device> devices=new Dictionary<uint,Device>();
    private readonly Dictionary<uint,Disruptor> disruptors=new Dictionary<uint,Disruptor>();
    private readonly Dictionary<uint,State> clients=new Dictionary<uint,State>();
    private readonly Dictionary<uint,long> disruptionCooldown=new Dictionary<uint,long>();
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private bool enabled,initialized,ready;
    public override void OnLoad(){enabled=StockPorts.Enabled("Cloak");Log(enabled?"Cloak test candidate enabled":"Cloak disabled");}
    private void Initialize(){
        if(initialized||!enabled)return;initialized=true;
        try{
            if(!StockEngine.EquipmentActivationAvailable)throw new InvalidOperationException("Engine activation export unavailable");
            foreach(var s in IndustryData.Sections(StockPorts.Config("cloak.cfg"))){
                string n=StockPorts.Value(s,"nickname");if(n.Length==0)continue;
                if(StockPorts.Section(s[0],"Cloak")){
                    var d=new Device{Arch=StockPorts.Hash(n),Warmup=IndustryData.Int(StockPorts.Value(s,"warmup_time","0"),0,3600000),
                        Cooldown=IndustryData.Int(StockPorts.Value(s,"cooldown_time","0"),0,3600000),HoldLimit=IndustryData.Int(StockPorts.Value(s,"hold_size_limit","0"),0,100000000),
                        Drain=IndustryData.Yes(StockPorts.Value(s,"drop_shields_on_uncloak","no"))};
                    foreach(var e in s)if(StockPorts.Key(e,"fuel")){
                        var a=IndustryData.Csv(e.Value);if(a.Length<2)throw new FormatException("Invalid cloak fuel");
                        d.Fuel[StockPorts.Hash(a[0])]=IndustryData.Int(a[1],0,100000);
                        if(a.Length>2&&IndustryData.Yes(a[2]))d.Single=true;
                    }devices.Add(d.Arch,d);
                }else if(StockPorts.Section(s[0],"Disruptor")){
                    var a=IndustryData.Csv(StockPorts.Value(s,"ammo"));
                    if(a.Length!=2)throw new FormatException("Invalid disruptor ammo");
                    var d=new Disruptor{Arch=StockPorts.Hash(n),Ammo=StockPorts.Hash(a[0]),Amount=IndustryData.Int(a[1],1,100000),
                        Cooldown=IndustryData.Int(StockPorts.Value(s,"cooldown_time","0"),0,3600)*1000,
                        Range=IndustryData.Float(StockPorts.Value(s,"range","0"),0,1000000),Sound=StockPorts.Hash("cloak_osiris")};
                    disruptors.Add(d.Arch,d);
                }
            }
            ready=true;Log("Cloak: "+devices.Count+" devices and "+disruptors.Count+" disruptors");
        }catch(Exception e){Log("Cloak unavailable: "+e.Message);}
    }
    private bool Valid(Player p,State s){return !p.InCharacterMenu&&p.Name==s.Name&&p.ShipId==s.Ship&&p.Location.BaseId==0;}
    private State Find(Player p){
        if(p.ShipId==0||p.Location.BaseId!=0)return null;
        State s;if(clients.TryGetValue(p.Id,out s)&&Valid(p,s))return s;
        foreach(var c in p.Cargo.Items){
            Device d;if(c.Mounted&&c.Count>0&&devices.TryGetValue(c.ArchetypeId,out d)){
                s=new State{Name=p.Name,Ship=p.ShipId,Slot=c.SlotId,Device=d};clients[p.Id]=s;
                StockEngine.ActivateEquipment(p,s.Slot,false);return s;
            }
        }return null;
    }
    private static bool Consume(Player p,uint arch,int amount){
        foreach(var c in p.Cargo.Items)if(c.ArchetypeId==arch&&c.Count>0&&!c.Mission&&c.Count>=amount){
            if(amount==0)return true;
            if(c.Mounted)continue;
            int before=IndustryData.Count(p.Cargo,arch);p.RemoveCargo(c.SlotId,amount);
            return IndustryData.Count(p.Cargo,arch)==before-amount;
        }return false;
    }
    private bool Fuel(Player p,State s){
        if(s.Device.Fuel.Count==0||s.Device.Single&&s.Consumed)return true;
        foreach(var f in s.Device.Fuel)if(Consume(p,f.Key,f.Value)){s.Consumed=true;return true;}
        return false;
    }
    private void Off(Player p,State s,string message){
        if(Valid(p,s))StockEngine.ActivateEquipment(p,s.Slot,false);
        s.Mode=0;s.Consumed=false;s.Blocked=Math.Max(s.Blocked,clock.ElapsedMilliseconds+s.Device.Cooldown);
        if(message.Length>0)p.SendMessage(message);
    }
    [Command("cloak"),Command("cloak*")] public bool Toggle(Player p){
        if(!enabled)return false;Initialize();if(!ready){p.Reply("Cloak engine API unavailable.");return true;}
        try{
            State s=Find(p);
            if(s==null){p.Reply("Cloaking device not available");return true;}
            if(s.Mode!=0){Off(p,s,"Cloaking device off");return true;}
            long now=clock.ElapsedMilliseconds;
            if(now<s.Blocked){p.Reply("Cloaking device recharging: "+((s.Blocked-now+999)/1000)+" seconds");return true;}
            if(s.Device.HoldLimit!=0&&Archetypes.CargoHoldSize(p.ArchetypeId)>s.Device.HoldLimit){p.Reply("Cloaking device will not function on this ship type");return true;}
            s.Mode=1;s.Due=now+s.Device.Warmup;s.NextFuel=now;s.Consumed=false;p.Reply("Preparing to cloak...");
        }catch(Exception e){Log("Cloak toggle: "+e.Message);p.Reply("Cloak request failed.");}
        return true;
    }
    [Command("disruptor"),Command("disruptor*")] public bool Disrupt(Player p){
        if(!enabled)return false;Initialize();if(!ready){p.Reply("Cloak engine API unavailable.");return true;}
        try{
            if(p.Ship==null){p.Reply("Not in space");return true;}
            Disruptor d=null;
            foreach(var c in p.Cargo.Items)if(c.Mounted&&disruptors.TryGetValue(c.ArchetypeId,out d))break;
            if(d==null){p.Reply("Cloak Disruptor not found.");return true;}
            long now=clock.ElapsedMilliseconds,until;
            if(disruptionCooldown.TryGetValue(p.Id,out until)&&until>now){p.Reply("Cloak Disruptor recharging.");return true;}
            if(!Consume(p,d.Ammo,d.Amount)){p.Reply("ERR Not enough batteries.");return true;}
            disruptionCooldown[p.Id]=now+d.Cooldown;
            uint system=p.Location.SystemId;var position=p.Ship.Position;
            foreach(var pair in new List<KeyValuePair<uint,State>>(clients)){
                try{
                    var q=Server.GetPlayer(pair.Key);var s=pair.Value;
                    if(s.Mode!=0&&Valid(q,s)&&q.Location.SystemId==system&&StockPorts.Distance(position,q.Ship.Position)<=d.Range){
                        Off(q,s,"Alert: Cloaking device disruption field detected.");s.Blocked=Math.Max(s.Blocked,now+d.Cooldown);
                        q.PlaySound(d.Sound);
                    }
                }catch(GameApiException){}
            }
            p.PlaySound(d.Sound);p.Reply("Cloak Disruptor engaged.");
        }catch(Exception e){Log("Disruptor: "+e.Message);p.Reply("Disruptor request failed.");}
        return true;
    }
    [Every(250)] public void Tick(){
        Initialize();if(!ready)return;long now=clock.ElapsedMilliseconds;
        foreach(var pair in new List<KeyValuePair<uint,State>>(clients)){
            try{
                Player p=Server.GetPlayer(pair.Key);State s=pair.Value;
                if(!Valid(p,s)){clients.Remove(pair.Key);continue;}
                bool mounted=false;foreach(var c in p.Cargo.Items)if(c.Mounted&&c.ArchetypeId==s.Device.Arch&&c.SlotId==s.Slot)mounted=true;
                if(!mounted){Off(p,s,"Cloak removed.");clients.Remove(pair.Key);continue;}
                if(s.Mode==0){
                    if(now>=s.NextSync){StockEngine.ActivateEquipment(p,s.Slot,false);s.NextSync=now+1000;}
                    continue;
                }
                if(now>=s.NextFuel){
                    if(!Fuel(p,s)){Off(p,s,"Cloaking device shutdown, no fuel");continue;}
                    s.NextFuel=now+1000;
                    if(s.Device.Drain)p.Ship.DrainShields();
                }
                if(s.Mode==1&&now>=s.Due){StockEngine.ActivateEquipment(p,s.Slot,true);s.Mode=2;p.SendMessage("Cloaking device on");}
            }catch(Exception e){Log("Cloak tick "+pair.Key+": "+e.Message);try{Off(Server.GetPlayer(pair.Key),pair.Value,"Cloak stopped.");}catch{}clients.Remove(pair.Key);}
        }
    }
    public override void OnEvent(GameEvent e){
        if(!enabled||!ready)return;
        if(e.Type==EventType.PlayerLaunch){try{Find(e.Player);}catch(GameApiException){}}
        if(e.Type==EventType.SystemSwitchOut){State s;if(clients.TryGetValue(e.ClientId,out s))try{Off(e.Player,s,"Cloaking device shutdown, jumping");}catch(GameApiException){}}
        if(e.Type==EventType.Connect||e.Type==EventType.Disconnect||e.Type==EventType.CharacterSelect||e.Type==EventType.BaseEnter||e.Type==EventType.Death){
            clients.Remove(e.ClientId);disruptionCooldown.Remove(e.ClientId);
        }
    }
    public override void OnUnload(){
        foreach(var pair in clients)try{Off(Server.GetPlayer(pair.Key),pair.Value,"");}catch{}
        clients.Clear();
    }
}
