// Player Control by Cannon et al. Managed migration of commands, RepFixer and
// purchase restrictions. Save mutation, offline cash and rename are not enabled.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using FLHook.NET;
public sealed class PlayerControl : Plugin {
    private sealed class RepRule {public string Faction;public float Rep;public int Mode;}
    private readonly Dictionary<uint,List<RepRule>> reps=new Dictionary<uint,List<RepRule>>();
    private readonly Dictionary<string,List<RepRule>> tags=new Dictionary<string,List<RepRule>>(StringComparer.Ordinal);
    private readonly Dictionary<uint,HashSet<uint>> noBuy=new Dictionary<uint,HashSet<uint>>(),goodItems=new Dictionary<uint,HashSet<uint>>(),shipItems=new Dictionary<uint,HashSet<uint>>();
    private readonly Dictionary<uint,string> watch=new Dictionary<uint,string>();
    private readonly Dictionary<uint,string> lastPm=new Dictionary<uint,string>();
    private readonly Random rng=new Random();
    private bool enabled,initialized,ready,repEnabled,mountedOnly=true,repLog,checkId,enforceId,localTime;
    private float range=6000;
    private string coinMsg="%player tossed %result",diceMsg="%player rolled %number of %max",goodDenied="ERR You cannot buy this item because you do not have the correct ID.";
    private string shipDenied="ERR You cannot buy this ship because you do not have the correct ID.";
    private string config;
    public override void OnLoad(){enabled=StockPorts.Enabled("PlayerControl");config=StockPorts.Config("playercntl.cfg");Log(enabled?"Managed commands and policies enabled":"Managed PlayerControl disabled");}
    private static void Add(Dictionary<uint,HashSet<uint>> m,uint a,uint b){HashSet<uint> list;if(!m.TryGetValue(a,out list))m[a]=list=new HashSet<uint>();list.Add(b);}
    private void Initialize(){
        if(initialized||!enabled)return;initialized=true;
        try{
            var entries=GameFiles.ReadIni(config);
            var licenses=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var e in entries){
                string v=IndustryData.Clean(e.Value),k=e.Key.ToLowerInvariant(),s=e.Section.ToLowerInvariant();
                if(s=="general"){
                    if(k=="localchatrange")range=IndustryData.Float(v,0,1000000);
                    else if(k=="coinmsg")coinMsg=v;
                    else if(k=="dicemsg")diceMsg=v;
                    else if(k=="localtime")localTime=IndustryData.Yes(v);
                }else if(s=="repfixer"){
                    if(k=="enablerepfixupdates")repEnabled=IndustryData.Yes(v);
                    else if(k=="itemmustbemounted")mountedOnly=IndustryData.Yes(v);
                    else if(k=="logrepfixupdates")repLog=IndustryData.Yes(v);
                }else if(s=="purchaserestrictions"){
                    if(k=="checkidrestrictions")checkId=IndustryData.Yes(v);
                    else if(k=="enforceidrestrictions")enforceId=IndustryData.Yes(v);
                    else if(k=="goodpurchasedeniedmsg")goodDenied=v;
                    else if(k=="shippurchasedeniedmsg")shipDenied=v;
                }else if(s=="repfixeritems")licenses.Add(e.Key);
                else if(s=="nobuy")Add(noBuy,StockPorts.Hash(e.Key),StockPorts.Hash(v));
                else if(s=="gooditemrestrictions")Add(goodItems,StockPorts.Hash(e.Key),StockPorts.Hash(v));
                else if(s=="shipitemrestrictions")Add(shipItems,StockPorts.Hash(e.Key),StockPorts.Hash(v));
                else if(s=="logitems")watch[StockPorts.Hash(e.Key)]=v;
            }
            foreach(var e in entries)if(licenses.Contains(e.Section)){
                string[] x=IndustryData.Csv(e.Value);if(x.Length<2)continue;
                int mode=IndustryData.Int(x[1],0,3);if(mode==2)continue;
                uint id=StockPorts.Hash(e.Section);List<RepRule> list;
                if(!reps.TryGetValue(id,out list))reps[id]=list=new List<RepRule>();
                list.Add(new RepRule{Faction=e.Key,Rep=IndustryData.Float(x[0],-1,1),Mode=mode});
            }
            foreach(var s in IndustryData.Sections(StockPorts.Config("playercntl_tagrephacks.cfg"))){
                if(!StockPorts.Section(s[0],"tag"))continue;
                string name=StockPorts.Value(s,"name");if(name.Length==0)continue;
                var list=new List<RepRule>();
                foreach(var e in s)if(StockPorts.Key(e,"rep")){
                    var x=IndustryData.Csv(e.Value);if(x.Length==2)list.Add(new RepRule{Faction=x[0],Rep=IndustryData.Float(x[1],-1,1),Mode=3});
                }tags[name]=list;
            }
            if(checkId)StockGoods.Load();
            ready=true;Log("Loaded "+reps.Count+" RepFixer IDs, "+noBuy.Count+" no-buy bases, "+goodItems.Count+" good ID rules and "+shipItems.Count+" ship ID rules");
        }catch(Exception e){Log("PlayerControl config rejected: "+e.Message);}
    }
    private void Apply(Player p,List<RepRule> list){
        foreach(var rule in list){
            try{
                float previous=p.GetReputation(rule.Faction);
                if((rule.Mode==0&&previous>rule.Rep)||(rule.Mode==1&&previous<rule.Rep)||(rule.Mode==3&&Math.Abs(previous-rule.Rep)>0.00001f)){
                    p.SetReputation(rule.Faction,rule.Rep);
                    if(repLog)Log("RepFixer "+p.Name+" "+rule.Faction+" "+previous+" -> "+rule.Rep);
                }
            }catch(GameApiException e){Log("RepFixer "+rule.Faction+": "+e.Message);}
        }
    }
    private void Fix(Player p){
        if(!repEnabled||p.InCharacterMenu)return;
        foreach(var item in p.Cargo.Items){
            List<RepRule> list;if(item.Count>0&&(!mountedOnly||item.Mounted)&&reps.TryGetValue(item.ArchetypeId,out list)){Apply(p,list);break;}
        }
        var names=new List<string>(tags.Keys);names.Sort(StringComparer.Ordinal);
        foreach(string tag in names)if(p.Name.IndexOf(tag,StringComparison.Ordinal)>=0){Apply(p,tags[tag]);break;}
    }
    private static bool HasAny(Player p,HashSet<uint> allowed){
        foreach(var c in p.Cargo.Items)if(c.Mounted&&c.Count>0&&allowed.Contains(c.ArchetypeId))return true;return false;
    }
    public override bool DenyPurchase(Player p,uint b,uint good,int n){
        if(!enabled)return false;Initialize();if(!ready)return false;
        string item;if(watch.TryGetValue(good,out item))Log("Item of interest: "+p.Name+" "+item+" purchase");
        HashSet<uint> ids;
        if(noBuy.TryGetValue(b,out ids)&&ids.Contains(good)){p.SendMessage("ERR Temporarily out of stock");return true;}
        if(!checkId)return false;
        if(goodItems.TryGetValue(good,out ids)&&!HasAny(p,ids)){
            Log("Incorrect equipment ID: "+p.Name+" "+good);
            if(enforceId){p.SendMessage(goodDenied);return true;}
        }
        uint ship=StockGoods.ShipForPackage(good);
        if(ship!=0&&shipItems.TryGetValue(ship,out ids)&&!HasAny(p,ids)){
            Log(shipDenied+" "+p.Name+" "+ship+" (audit only; ship transaction guard pending)");
        }
        return false;
    }
    private bool Guard(Player p){if(!enabled)return false;Initialize();return ready;}
    private void Say(Player p,string msg){StockPorts.Local(p,msg,range);}
    private string Expand(Player p,string msg){
        if(p.Ship!=null){
            var v=p.Ship.Position;msg=msg.Replace("#c",String.Format(CultureInfo.InvariantCulture,"{0:0},{1:0},{2:0}",v.X,v.Y,v.Z));
            var t=Server.FindByShip(p.Ship.TargetId);if(t!=null)msg=msg.Replace("#t",t.Name);
        }return msg;
    }
    private Player Target(Player p){return p.Ship==null?null:Server.FindByShip(p.Ship.TargetId);}
    private void Private(Player p,Player q,string text){
        if(q==null||q.InCharacterMenu){p.Reply("Target not online.");return;}
        if(text.Length==0||text.Length>512){p.Reply("Message must contain 1-512 characters.");return;}
        q.SendMessage("[PM] "+p.Name+": "+text);p.Reply("[PM to "+q.Name+"] "+text);
        lastPm[q.Id]=p.Name;
    }
    private void Preset(Player p,string cmd,string args){
        if(cmd=="setmsg"){
            int space=args.IndexOf(' '),slot;string num=space<0?args:args.Substring(0,space);
            if(!Int32.TryParse(num,out slot)||slot<0||slot>9){p.Reply("Usage: /setmsg <0-9> <message>");return;}
            string text=space<0?"":args.Substring(space+1);
            if(text.Length>512){p.Reply("Message too long.");return;}
            HookExt.IniSetWS(p.Id,"managed.preset."+slot,text);p.Reply("OK");return;
        }
        if(cmd=="showmsgs"){
            for(int i=0;i<=9;i++)p.Reply(i+": "+HookExt.IniGetWS(p.Id,"managed.preset."+i));return;
        }
        string msg=Expand(p,HookExt.IniGetWS(p.Id,"managed.preset."+cmd[cmd.Length-1]));
        if(msg.Length==0){p.Reply("Message slot empty.");return;}
        char channel=cmd.Length==1?'s':cmd[0];
        if(channel=='l')Say(p,p.Name+": "+msg);
        else if(channel=='t')Private(p,Target(p),msg);
        else if(channel=='g'){foreach(var q in p.Group)Server.GetPlayer(q.Id).SendMessage("[Group] "+p.Name+": "+msg);}
        else p.SendSystemMessage(p.Name+": "+msg);
    }
    public override bool OnCommand(Player p,string cmd,string args){
        if(!Guard(p))return false;
        try{
            if(cmd=="coin"){Say(p,coinMsg.Replace("%player",p.Name).Replace("%result",rng.Next(2)==0?"tails":"heads"));return true;}
            if(cmd=="roll"||cmd=="dice"){
                Match m=Regex.Match(args,@"^(\d{1,2})[dD](\d{1,3})([+-]\d{1,5})?$");
                if(!m.Success){p.Reply("Usage: /dice 1d20 [or 2d6+3]");return true;}
                int count=Int32.Parse(m.Groups[1].Value),sides=Int32.Parse(m.Groups[2].Value),modifier=m.Groups[3].Success?Int32.Parse(m.Groups[3].Value):0;
                if(count<1||sides<1){p.Reply("Invalid dice.");return true;}
                int total=0;var rolls=new List<string>();
                for(int i=0;i<count;i++){int n=rng.Next(1,sides+1)+modifier;total+=n;rolls.Add(n.ToString());}
                Say(p,diceMsg.Replace("%player",p.Name).Replace("%number",total.ToString()).Replace("%max",(count*(sides+modifier)).ToString())+" ("+args+")");
                if(count<10)Say(p,String.Join(" + ",rolls.ToArray()));return true;
            }
            if(cmd=="pos"){if(p.Ship==null)p.Reply("ERR Not in space");else{var v=p.Ship.Position;p.Reply(String.Format(CultureInfo.InvariantCulture,"Position {0:0} {1:0} {2:0}",v.X,v.Y,v.Z));}return true;}
            if(cmd=="time"||cmd=="time*"){p.Reply((localTime?DateTime.Now:DateTime.UtcNow).ToString("yyyy-MM-dd HH:mm:ss")+" SMT");return true;}
            if(cmd=="setmsg"||cmd=="showmsgs"||Regex.IsMatch(cmd,@"^[slgt]?[0-9]$")){Preset(p,cmd,args);return true;}
            if(cmd=="t"||cmd=="target"){Private(p,Target(p),Expand(p,args));return true;}
            if(cmd=="r"||cmd=="reply"||cmd=="lastpm"){
                string name;if(!lastPm.TryGetValue(p.Id,out name)){p.Reply("No recent PM.");return true;}
                if(cmd=="lastpm"){p.Reply(name);return true;}Private(p,Server.FindPlayer(name),Expand(p,args));return true;
            }
            if(cmd=="pm"||cmd=="privatemsg"||cmd=="pm$"||cmd=="privatemsg$"){
                int space=args.IndexOf(' ');if(space<=0){p.Reply("Usage: /pm <character> <message>");return true;}
                string name=args.Substring(0,space);Player target=null;
                if(cmd.EndsWith("$")){uint id;if(UInt32.TryParse(name,out id)&&id>0&&id<250)target=Server.GetPlayer(id);}
                else target=Server.FindPlayer(name);
                Private(p,target,Expand(p,args.Substring(space+1)));return true;
            }
            if(cmd=="local"||cmd=="l"){if(args.Length>0)Say(p,p.Name+": "+Expand(p,args));return true;}
            if(cmd=="system"||cmd=="s"){if(args.Length>0)p.SendSystemMessage(p.Name+": "+Expand(p,args));return true;}
            if(cmd=="group"||cmd=="g"){if(args.Length>0)foreach(var q in p.Group)Server.GetPlayer(q.Id).SendMessage("[Group] "+p.Name+": "+Expand(p,args));return true;}
            if(cmd=="fm"||cmd=="factionmsg"){
                int space=args.IndexOf(' ');if(space<=0){p.Reply("Usage: /fm <tag> <message>");return true;}
                string tag=args.Substring(0,space),msg=Expand(p,args.Substring(space+1));
                foreach(var info in Server.Players)if(info.Name.IndexOf(tag,StringComparison.Ordinal)>=0)Server.GetPlayer(info.Id).SendMessage("[Faction] "+p.Name+": "+msg);
                return true;
            }
        }catch(Exception e){Log("Command "+cmd+": "+e.Message);p.Reply("Command failed; see server log.");return true;}
        return false;
    }
    public override void OnEvent(GameEvent e){
        if(!enabled)return;if(e.Type==EventType.Tick){Initialize();return;}if(!ready||e.ClientId==0)return;
        if(e.Type==EventType.Connect||e.Type==EventType.Disconnect||e.Type==EventType.CharacterSelect){lastPm.Remove(e.ClientId);return;}
        if(e.Type==EventType.PlayerLaunch||e.Type==EventType.BaseEnter)Fix(e.Player);
    }
}
