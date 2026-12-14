// C# port of the original AutoBuy plugin. Original configuration and command syntax.
// The unfinished native AutoRepair experiment is intentionally not executed.
using System;
using System.Collections.Generic;
using System.IO;
using FLHook.NET;

public sealed class AutoBuy : Plugin {
    private static readonly string[] Categories={"missiles","mines","torps","cd","cm","bb","munition","cloak"};
    private sealed class Offer {public string Good;public int Rank;public float Rep;}
    private readonly Dictionary<string,int> limits=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> launchers=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,string> extras=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,int> stacks=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,List<Offer>> market=new Dictionary<string,List<Offer>>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<uint,int> ammo=new Dictionary<uint,int>(),stackIds=new Dictionary<uint,int>();
    private readonly Dictionary<uint,uint> extraIds=new Dictionary<uint,uint>();
    private readonly HashSet<uint> launcherIds=new HashSet<uint>();
    private readonly Dictionary<uint,Dictionary<uint,Offer>> offers=new Dictionary<uint,Dictionary<uint,Offer>>();
    private readonly HashSet<string> halted=new HashSet<string>();
    private bool enabled,initialized,ready,enforceStackable;
    private uint bots,batteries;
    public override void OnLoad(){
        string cfg=GameFiles.PluginConfig("autobuy.cfg");
        bool optIn=false,original=true;
        foreach(var e in GameFiles.ReadIni(cfg)){
            string key=e.Key.ToLowerInvariant(),section=e.Section.ToLowerInvariant(),v=IndustryData.Clean(e.Value);
            if(section=="config"){
                if(key=="enabled")original=IndustryData.Yes(v);
                if(key=="managed_enabled")optIn=IndustryData.Yes(v);
                if(key=="enforce_stackable")enforceStackable=IndustryData.Yes(v);
            }else if(section=="extra"&&key=="item"){
                var x=IndustryData.Csv(v);if(x.Length==2)extras[x[0]]=x[1];
            }else if(section=="stackable"&&key=="weapon"){
                var x=IndustryData.Csv(v);if(x.Length==2)stacks[x[0]]=IndustryData.Int(x[1],1,1000);
            }
        }
        enabled=optIn&&original;
        if(!enabled){Log("AutoBuy disabled; set managed_enabled = yes in autobuy.cfg for testing");return;}
        try{
            foreach(string file in IndustryData.EquipmentFiles())foreach(var s in IndustryData.Sections(file)){
                string type=s[0].Section.ToLowerInvariant(),name=IndustryData.Value(s,"nickname");
                if(name.Length==0)continue;
                if(type=="gun"||type=="minedropper"||type=="countermeasuredropper")launchers.Add(name);
                string limit=IndustryData.Value(s,"ammo_limit");
                if((type=="munition"||type=="mine"||type=="countermeasure")&&limit.Length>0)
                    limits[name]=IndustryData.Int(limit,0,100000);
            }
            foreach(var s in IndustryData.Sections(IndustryData.DataPath(@"equipment\market_misc.ini"))){
                if(!s[0].Section.Equals("BaseGood",StringComparison.OrdinalIgnoreCase))continue;
                string b=IndustryData.Value(s,"base");if(b.Length==0)continue;
                List<Offer> list;
                if(!market.TryGetValue(b,out list)){list=new List<Offer>();market[b]=list;}
                foreach(var e in s){
                    if(!e.Key.Equals("MarketGood",StringComparison.OrdinalIgnoreCase))continue;
                    var x=IndustryData.Csv(e.Value);
                    // Require a selling entry, not a buy-only listing. Fail closed on malformed lines.
                    if(x.Length<7)continue;
                    try{
                        int min=IndustryData.Int(x[3],0,1000000),max=IndustryData.Int(x[4],0,1000000);
                        int sell=IndustryData.Int(x[5],0,1);
                        if(max<=0||min>max||sell!=0)continue;
                        list.Add(new Offer{Good=x[0],Rank=IndustryData.Int(x[1],0,1000),Rep=IndustryData.Float(x[2],-1,1)});
                    }catch(InvalidDataException){}
                }
            }
            Log("Loaded "+limits.Count+" ammo limits, "+launchers.Count+" launcher nicknames and "+market.Count+" base market sections");
        }catch(Exception e){enabled=false;Log("Configuration disabled: "+e.Message);}
    }
    private uint Equip(string name){try{return Universe.ResolveEquipment(name);}catch(GameApiException){return 0;}}
    private void Initialize(){
        if(initialized||!enabled)return;initialized=true;
        try{
            if(!Industry.Available){Log("AutoBuy unavailable: common.dll ABI not approved");return;}
            foreach(var x in limits){uint id=Equip(x.Key);if(id!=0)ammo[id]=x.Value;}
            foreach(string name in launchers){uint id=Equip(name);if(id!=0)launcherIds.Add(id);}
            foreach(var x in stacks){uint id=Equip(x.Key);if(id!=0&&launcherIds.Contains(id))stackIds[id]=x.Value;}
            foreach(var x in extras){uint a=Equip(x.Key),b=Equip(x.Value);if(a!=0&&b!=0&&ammo.ContainsKey(b))extraIds[a]=b;}
            bots=Equip("ge_s_repair_01");batteries=Equip("ge_s_battery_01");
            foreach(var b in market){
                uint baseId;try{baseId=Universe.ResolveBase(b.Key);}catch(GameApiException){continue;}
                if(baseId==0)continue;
                var list=new Dictionary<uint,Offer>();
                var duplicate=new HashSet<uint>();
                foreach(var x in b.Value){
                    uint arch=0;try{uint good=Universe.ResolveGood(x.Good);if(good!=0)arch=Archetypes.FromGood(good);}catch(GameApiException){}
                    if(arch==0)continue;
                    if(list.ContainsKey(arch)){duplicate.Add(arch);continue;}
                    list[arch]=x;
                }
                foreach(uint id in duplicate)list.Remove(id);
                offers[baseId]=list;
            }
            ready=true;Log("AutoBuy ready: "+ammo.Count+" ammo types; "+offers.Count+" base markets");
        }catch(Exception e){Log("AutoBuy unavailable: "+e.Message);}
    }
    private string Settings(Player p){return Path.Combine(DataDirectory,IndustryData.CharacterKey(p)+".flags");}
    private string HaltFile(string identity){return Path.Combine(DataDirectory,identity+".halt");}
    private bool Halted(string identity){return halted.Contains(identity)||File.Exists(HaltFile(identity));}
    private int Flags(Player p){
        string file=Settings(p);if(!File.Exists(file))return 0;
        return IndustryData.Int(File.ReadAllText(file).Trim(),0,255);
    }
    private static bool On(int flags,string cat){int i=Array.IndexOf(Categories,cat);return i>=0&&(flags&(1<<i))!=0;}
    [Command("autobuy"),Command("autobuy*")] public void Command(Player p,string args){
        if(!enabled){p.Reply("AutoBuy is disabled (managed_enabled).");return;}
        Initialize();
        if(!ready){p.Reply("AutoBuy unavailable: common.dll or game data not verified.");return;}
        try{
            string[] a=args.ToLowerInvariant().Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            int flags=Flags(p);
            if(a.Length==0||a[0]=="info"){
                foreach(string cat in Categories)p.Reply(cat+": "+(On(flags,cat)?"On":"Off"));
                if(Halted(IndustryData.CharacterKey(p)))p.Reply("AutoBuy stopped after a transaction error; contact administrator.");
                return;
            }
            if(a.Length!=2||(a[1]!="on"&&a[1]!="off")){p.Reply("Usage: /autobuy <info|all|missiles|mines|torps|cd|cm|bb|munition|cloak> [on/off]");return;}
            string catName=a[0]=="reload"?"bb":a[0];int i=Array.IndexOf(Categories,catName);
            if(catName!="all"&&i<0){p.Reply("Unknown AutoBuy category.");return;}
            int mask=catName=="all"?255:1<<i;
            flags=a[1]=="on"?flags|mask:flags&~mask;
            IndustryData.AtomicText(Settings(p),flags.ToString(System.Globalization.CultureInfo.InvariantCulture));
            p.Reply("OK");
        }catch(Exception e){Log("Settings: "+e.Message);p.Reply("AutoBuy settings unavailable.");}
    }
    private static string Category(int kind){return new[]{"munition","torps","cd","missiles","mines","cm"}[kind];}
    private static void Target(Dictionary<uint,int> cart,uint id,int count){
        if(id==0||count<=0||count>100000)return;
        int previous;if(!cart.TryGetValue(id,out previous)||previous<count)cart[id]=count;
    }
    private Dictionary<uint,int> Mounted(CargoInfo cargo){
        var result=new Dictionary<uint,int>();
        foreach(var c in cargo.Items)if(c.Mounted&&c.Count>0){
            int n;result.TryGetValue(c.ArchetypeId,out n);result[c.ArchetypeId]=checked(n+1);
        }return result;
    }
    private Dictionary<uint,int> Cart(Player p,CargoInfo cargo,int flags,bool onlyStacked){
        var cart=new Dictionary<uint,int>();
        if(!onlyStacked&&On(flags,"bb")){
            uint ship=p.ArchetypeId;Target(cart,bots,Industry.MaxNanobots(ship));Target(cart,batteries,Industry.MaxBatteries(ship));
        }
        foreach(var c in Mounted(cargo)){
            int stackLimit;bool stack=stackIds.TryGetValue(c.Key,out stackLimit);
            if(launcherIds.Contains(c.Key)&&(!onlyStacked||stack)){
                try{
                    var l=Industry.Launcher(c.Key);int limit;
                    if(ammo.TryGetValue(l.Projectile,out limit)&&(onlyStacked||On(flags,Category(l.Kind))))
                        Target(cart,l.Projectile,checked(limit*(stack?Math.Min(c.Value,stackLimit):1)));
                }catch(GameApiException){}
            }
            uint extra;int max;
            if(!onlyStacked&&On(flags,"cloak")&&extraIds.TryGetValue(c.Key,out extra)&&ammo.TryGetValue(extra,out max))Target(cart,extra,max);
        }
        return cart;
    }
    private void Buy(Player p,uint expectedBase,string identity){
        if(!ready||!enabled||Halted(identity))return;
        try{
            if(p.InCharacterMenu||IndustryData.CharacterKey(p)!=identity||p.Location.BaseId!=expectedBase)return;
            int flags=Flags(p);if(flags==0)return;
            Dictionary<uint,Offer> stock;if(!offers.TryGetValue(expectedBase,out stock))return;
            float reputation=Industry.BaseReputation(p,expectedBase);
            var cart=Cart(p,p.Cargo,flags,false);
            foreach(var x in cart){
                if(p.InCharacterMenu||IndustryData.CharacterKey(p)!=identity||p.Location.BaseId!=expectedBase)break;
                Offer offer;if(!stock.TryGetValue(x.Key,out offer)||p.Rank<offer.Rank||reputation<offer.Rep)continue;
                var cargo=p.Cargo;if(!IndustryData.SafeStack(cargo,x.Key))continue;
                int before=IndustryData.Count(cargo,x.Key),n=x.Value-before;if(n<=0)continue;
                float volume=Industry.Volume(x.Key),hold=p.RemainingHold;
                if(float.IsNaN(hold)||float.IsInfinity(hold)||hold<0)continue;
                if(volume>0)n=Math.Min(n,(int)Math.Min(100000,Math.Floor(hold/volume)));
                if(n<=0)continue;
                uint good=Universe.ResolveGood(offer.Good);
                if(good==0||!Server.PurchaseAllowed(p,expectedBase,good,n))continue;
                // Original AutoBuy uses archetype ID with Market::GetPrice.
                float price=Market.Price(expectedBase,x.Key);if(price<0||price>Int32.MaxValue)continue;
                long total=(long)(int)price*n;int money=p.Cash;
                if(total>money||total>Int32.MaxValue){p.SendMessage("AutoBuy: insufficient credits.");continue;}
                int cost=(int)total;
                try{
                    p.AddCash(-cost);
                    if(p.Cash!=money-cost)throw new InvalidOperationException("Debit not confirmed");
                    p.AddCargo(x.Key,n);
                    if(IndustryData.Count(p.Cargo,x.Key)!=before+n||p.Cash!=money-cost)throw new InvalidOperationException("Purchase not confirmed");
                    p.SendMessage("AutoBuy: bought "+n+" x "+offer.Good+" for "+cost+" credits.");
                }catch(Exception e){
                    // Never blindly refund an uncertain grant or retry. Refund only a proven
                    // exact debit with zero cargo change and the same active character.
                    try{
                        if(!p.InCharacterMenu&&IndustryData.CharacterKey(p)==identity&&p.Location.BaseId==expectedBase&&
                           p.Cash==money-cost&&IndustryData.Count(p.Cargo,x.Key)==before)p.AddCash(cost);
                    }catch{}
                    halted.Add(identity);try{IndustryData.AtomicText(HaltFile(identity),DateTime.UtcNow.ToString("O")+" "+e.Message);}catch(Exception logError){Log("Halt marker write failed: "+logError.Message);}
                    Log("Transaction halted for "+identity+": "+e.Message);
                    try{p.SendMessage("AutoBuy paused after a transaction error; contact administrator.");}catch{}
                    break;
                }
            }
        }catch(Exception e){Log("AutoBuy skipped: "+e.Message);}
    }
    public override void OnEvent(GameEvent e){
        if(!enabled)return;
        if(e.Type==EventType.Tick){Initialize();return;}
        if(!ready||e.ClientId==0)return;
        if(e.Type==EventType.BaseEnter){
            try{Player p=e.Player;string identity=IndustryData.CharacterKey(p);uint b=e.A;
                Server.Post(()=>Buy(p,b,identity));
            }catch(Exception ex){Log("Base entry: "+ex.Message);}
        }else if(e.Type==EventType.PlayerLaunch&&enforceStackable){
            try{
                Player p=e.Player;var cargo=p.Cargo;
                foreach(var x in Cart(p,cargo,0,true)){
                    if(!IndustryData.SafeStack(cargo,x.Key))continue;
                    int extra=IndustryData.Count(cargo,x.Key)-x.Value;
                    if(extra<=0)continue;
                    foreach(var item in cargo.Items){
                        if(extra<=0)break;if(item.ArchetypeId!=x.Key||item.Count<=0)continue;
                        int n=Math.Min(extra,item.Count);p.RemoveCargo(item.SlotId,n);extra-=n;
                    }
                    p.SendMessage("Excess stackable ammunition removed.");
                }
            }catch(Exception ex){Log("Stackable check: "+ex.Message);}
        }
    }
}
