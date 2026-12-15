// Wallet.NET v0.1 -- observation only. No cash mutation, hook cancellation,
// save edits or economy replacement. All game API reads run on the game thread.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using FLHook.NET;

public sealed class WalletProbe : Plugin {
    private const int MaxBuffer=4096, MaxPending=12, SampleBudget=16;
    private const long MaxBytes=64L*1024*1024, PendingMs=3000;
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private readonly Dictionary<uint,Seen> seen=new Dictionary<uint,Seen>();
    private readonly Dictionary<uint,List<Pending>> pending=new Dictionary<uint,List<Pending>>();
    private readonly Dictionary<uint,long> marks=new Dictionary<uint,long>();
    private readonly List<string> buffer=new List<string>();
    private StreamWriter writer;
    private string session="",path="";
    private long seq,bytes,rows,dropped,readFailures,unpairedBefore,unpairedAfter,matched,changed;
    private long lastFlush,lastRoster,nextHeartbeat,lastRosterError=-5000;
    private int cursor;
    private PlayerInfo[] roster=new PlayerInfo[0];
    private bool enabled,stopped;
    private sealed class Seen {
        public string Name;
        public int Cash;
        public long Time;
    }
    private sealed class Pending {
        public long Seq,Time;
        public bool Set;
        public int Amount,Before;
        public string Name;
    }
    private static string N(long value){return value.ToString(Inv);}
    private static string U(ulong value){return value.ToString(Inv);}
    private static string Q(string value){
        value=(value??"").Replace("\r"," ").Replace("\n"," ").Replace("\0","");
        // Spreadsheet formula injection guard for arbitrary player names/marks.
        if(value.Length>0&&"=+-@\t".IndexOf(value[0])>=0)value="'"+value;
        return "\""+value.Replace("\"","\"\"")+"\"";
    }
    public override void OnLoad(){
        try{
            foreach(var entry in GameFiles.ReadIni(GameFiles.PluginConfig("walletprobe.cfg")))
                if(StockPorts.Section(entry,"General")&&StockPorts.Key(entry,"enabled"))
                    enabled=IndustryData.Yes(IndustryData.Clean(entry.Value));
            if(!enabled){Log("Wallet probe disabled; set enabled=yes in walletprobe.cfg.");return;}
            session=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",Inv)+"-"+Guid.NewGuid().ToString("N").Substring(0,12);
            Directory.CreateDirectory(DataDirectory);
            path=Path.Combine(DataDirectory,"wallet-server-"+session+".csv");
            writer=new StreamWriter(new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read),new UTF8Encoding(false));
            string header="utc,ms,seq,kind,source,client,character,base_id,arg0,arg1,balance,previous,delta,paired_seq,expected,detail";
            writer.WriteLine(header);writer.Flush();bytes=Encoding.UTF8.GetByteCount(header)+2;
            Emit("session","start",0,"",0,"","","","","","","","read_only; wallet balance unchanged");
            Log("Wallet.NET v0.1 read-only probe started: "+path);
        }catch(Exception e){Disable("startup "+e.GetType().Name);}
    }
    private void Disable(string reason){
        enabled=false;stopped=true;
        if(writer!=null){try{writer.Dispose();}catch{}writer=null;}
        Log("Wallet probe stopped: "+reason);
    }
    private long Emit(string kind,string source,uint client,string name,uint baseId,
                      string arg0,string arg1,string balance,string previous,string delta,
                      string paired,string expected,string detail){
        if(!enabled||stopped)return 0;
        long id=++seq;
        if(buffer.Count>=MaxBuffer){dropped++;return id;}
        string[] values={DateTime.UtcNow.ToString("O",Inv),N(clock.ElapsedMilliseconds),N(id),
            Q(kind),Q(source),N(client),Q(name),N(baseId),arg0,arg1,balance,previous,delta,paired,expected,Q(detail)};
        buffer.Add(String.Join(",",values));rows++;
        return id;
    }
    private void Flush(){
        if(writer==null||stopped)return;
        try{
            foreach(string row in buffer){
                bytes+=Encoding.UTF8.GetByteCount(row)+2;
                if(bytes>MaxBytes){buffer.Clear();Disable("64 MiB limit reached; archive this session and restart probe");return;}
                writer.WriteLine(row);
            }
            buffer.Clear();writer.Flush();
        }catch(Exception e){Disable("log IO "+e.GetType().Name);}
    }
    private bool Read(uint id,out string name,out int balance,out uint baseId){
        name="";balance=0;baseId=0;
        if(id==0||id>249)return false;
        try{
            Player player=Server.GetPlayer(id);
            name=player.Name;
            if(String.IsNullOrWhiteSpace(name))return false;
            balance=player.Cash;
            try{baseId=player.Location.BaseId;}catch(GameApiException){}
            return true;
        }catch(Exception){readFailures++;return false;}
    }
    private void Forget(uint id,string why){
        List<Pending> p;
        if(pending.TryGetValue(id,out p)){
            foreach(Pending x in p){
                unpairedBefore++;
                Emit("unpaired_before",x.Set?"set":"change",id,x.Name,0,N(x.Amount),"","",N(x.Before),"",N(x.Seq),"",why);
            }
            pending.Remove(id);
        }
        seen.Remove(id);marks.Remove(id);
    }
    private void Observe(uint id,string name,int balance,uint baseId,string source){
        Seen old;
        if(!seen.TryGetValue(id,out old)||!String.Equals(name,old.Name,StringComparison.Ordinal)){
            if(old!=null)Forget(id,"identity changed");
            seen[id]=new Seen{Name=name,Cash=balance,Time=clock.ElapsedMilliseconds};
            Emit("baseline",source,id,name,baseId,"","",N(balance),"","","","",balance<0?"negative native balance":"");
            return;
        }
        if(balance!=old.Cash){
            long delta=(long)balance-old.Cash;
            changed++;
            Emit("balance_change",source,id,name,baseId,"","",N(balance),N(old.Cash),N(delta),"","",
                balance<0?"negative native balance":"observed delta; not a transaction ledger");
        }
        old.Cash=balance;old.Time=clock.ElapsedMilliseconds;
    }
    private void Before(uint id,bool set,int amount){
        string name;int cash;uint baseId;
        if(!Read(id,out name,out cash,out baseId)){
            Emit("before_unreadable",set?"set":"change",id,"",0,N(amount),"","","","","","","native read unavailable");
            return;
        }
        Observe(id,name,cash,baseId,"before_hook");
        List<Pending> q;
        if(!pending.TryGetValue(id,out q))pending[id]=q=new List<Pending>();
        if(q.Count>=MaxPending){
            Pending oldest=q[0];q.RemoveAt(0);unpairedBefore++;
            Emit("unpaired_before",oldest.Set?"set":"change",id,oldest.Name,baseId,N(oldest.Amount),"","",N(oldest.Before),"",N(oldest.Seq),"","pending queue full");
        }
        long expected=set?(long)amount:(long)cash+amount;
        long seqId=Emit("before",set?"set":"change",id,name,baseId,N(amount),"",N(cash),"","","",N(expected),
            expected<0||expected>Int32.MaxValue?"outside signed nonnegative Int32":"request only");
        q.Add(new Pending{Seq=seqId,Time=clock.ElapsedMilliseconds,Set=set,Amount=amount,Before=cash,Name=name});
    }
    private void After(uint id,bool set,int amount){
        string name;int cash;uint baseId;
        if(!Read(id,out name,out cash,out baseId)){
            Emit("after_unreadable",set?"set":"change",id,"",0,N(amount),"","","","","","","native read unavailable");
            return;
        }
        Observe(id,name,cash,baseId,"after_hook");
        List<Pending> q;Pending match=null;
        int index=-1,matches=0;
        if(pending.TryGetValue(id,out q)){
            for(int i=0;i<q.Count;i++){
                Pending x=q[i];
                if(x.Set==set&&x.Amount==amount&&x.Name==name&&clock.ElapsedMilliseconds-x.Time<=PendingMs){
                    match=x;index=i;matches++;
                }
            }
            if(matches==1){q.RemoveAt(index);if(q.Count==0)pending.Remove(id);}
        }
        if(matches!=1){
            unpairedAfter++;
            Emit("after_unpaired",set?"set":"change",id,name,baseId,N(amount),"",N(cash),"","","","",
                matches>1?"ambiguous matching requests":"no observed matching request");
            return;
        }
        matched++;
        long expected=set?(long)amount:(long)match.Before+amount;
        Emit("paired_after",set?"set":"change",id,name,baseId,N(amount),"",N(cash),N(match.Before),
            N((long)cash-match.Before),N(match.Seq),N(expected),
            expected==cash?"matches arithmetic":"mismatch: request may be rejected, changed, nested or overflowed");
    }
    [Hook(HookId.HkIServerImpl_ReqChangeCash)]
    [Hook(HookId.HkIServerImpl_ReqSetCash)]
    public void CashRequest(HookEvent e){
        if(!enabled||stopped||!e.Has(0)||!e.Has(1))return;
        Before(e.UInt32(1),e.Id==HookId.HkIServerImpl_ReqSetCash,e.Int32(0));
    }
    [Hook(HookId.HkIServerImpl_GFGoodBuy)]
    [Hook(HookId.HkIServerImpl_GFGoodSell)]
    [Hook(HookId.HkIServerImpl_TerminateTrade)]
    [Hook(HookId.HkIServerImpl_TerminateTrade_AFTER)]
    [Hook(HookId.HkIServerImpl_InitiateTrade)]
    [Hook(HookId.HkIServerImpl_InitiateTrade_AFTER)]
    [Hook(HookId.HkIServerImpl_AcceptTrade)]
    [Hook(HookId.HkIServerImpl_MissionResponse)]
    [Hook(HookId.HkIServerImpl_MissionResponse_AFTER)]
    [Hook(HookId.HkIServerImpl_SetTradeMoney)]
    [Hook(HookId.HkIServerImpl_SetTradeMoney_AFTER)]
    public void Context(HookEvent e){
        if(!enabled||stopped)return;
        // Do not interpret opaque pointers or guess unknown argument roles.
        var args=new StringBuilder();
        for(int i=0;i<(int)e.Count&&i<8;i++){
            if(i>0)args.Append(';');
            args.Append(i).Append('=').Append(e.Has(i)?U(e.UInt64(i)):"opaque");
        }
        uint id=0;
        if(e.Id==HookId.HkIServerImpl_GFGoodBuy||e.Id==HookId.HkIServerImpl_GFGoodSell){
            if(e.Has(1))id=e.UInt32(1);
        }
        string name="";int cash=0;uint baseId=0;
        bool read=id>0&&Read(id,out name,out cash,out baseId);
        if(read)Observe(id,name,cash,baseId,e.Id.ToString());
        Emit("raw_context",e.Id.ToString(),id,name,baseId,"","",read?N(cash):"","","","","",args.ToString());
    }
    public override void OnEvent(GameEvent e){
        if(!enabled||stopped)return;
        switch(e.Type){
            case EventType.CashChange:After(e.ClientId,false,e.SignedA);return;
            case EventType.CashSet:After(e.ClientId,true,e.SignedA);return;
            case EventType.Disconnect:case EventType.Connect:
            case EventType.Login:case EventType.CharacterSelect:
                Forget(e.ClientId,e.Type.ToString());break;
            case EventType.BuyBegin:case EventType.Buy:case EventType.Sell:
            case EventType.TradeAccept:case EventType.BaseEnter:case EventType.BaseExit:
            case EventType.PlayerLaunch:case EventType.Death:
            case EventType.CharacterCreated:case EventType.CharacterDestroyed:
                break;
            default:return;
        }
        string name="";int cash=0;uint b=0;
        bool read=e.Type!=EventType.Disconnect&&e.Type!=EventType.Connect&&
            e.Type!=EventType.Login&&e.Type!=EventType.CharacterDestroyed&&Read(e.ClientId,out name,out cash,out b);
        if(read)Observe(e.ClientId,name,cash,b,e.Type.ToString());
        Emit("event",e.Type.ToString(),e.ClientId,name,b,U(e.A),U(e.B),read?N(cash):"","","","","","");
    }
    [Every(250)]
    public void Poll(){
        if(!enabled||stopped)return;
        long now=clock.ElapsedMilliseconds;
        bool refreshed=false;
        if(now-lastRoster>=1000||roster.Length==0){
            lastRoster=now;
            try{roster=Server.Players;refreshed=true;if(cursor>=roster.Length)cursor=0;}
            catch(Exception e){
                if(now-lastRosterError>=5000){
                    lastRosterError=now;
                    Emit("read_error","roster",0,"",0,"","","","","","","",e.GetType().Name);
                }
            }
        }
        var ids=new HashSet<uint>();
        foreach(PlayerInfo p in roster)if(p.Id>0&&p.Id<=249&&!String.IsNullOrWhiteSpace(p.Name))ids.Add(p.Id);
        // Forget only on successful roster refresh or explicit identity events;
        // a temporary read error must not invent a change of character.
        if(refreshed){
            var gone=new List<uint>();
            foreach(uint id in seen.Keys)if(!ids.Contains(id))gone.Add(id);
            foreach(uint id in gone)Forget(id,"not in roster");
        }
        int count=Math.Min(SampleBudget,roster.Length);
        for(int i=0;i<count;i++){
            if(cursor>=roster.Length)cursor=0;
            PlayerInfo p=roster[cursor++];
            if(!ids.Contains(p.Id))continue;
            string name;int cash;uint b;
            if(Read(p.Id,out name,out cash,out b))Observe(p.Id,name,cash,b,"poll");
        }
        var empty=new List<uint>();
        foreach(var pair in pending){
            List<Pending> q=pair.Value;
            for(int i=q.Count-1;i>=0;i--)if(now-q[i].Time>PendingMs){
                Pending x=q[i];q.RemoveAt(i);unpairedBefore++;
                Emit("unpaired_before",x.Set?"set":"change",pair.Key,x.Name,0,N(x.Amount),"","",N(x.Before),"",N(x.Seq),"","after hook not observed within 3 s");
            }
            if(q.Count==0)empty.Add(pair.Key);
        }
        foreach(uint id in empty)pending.Remove(id);
        if(now>=nextHeartbeat){
            nextHeartbeat=now+5000;
            Emit("heartbeat","poll",0,"",0,N(roster.Length),N(seen.Count),"","","","","",
                "matched="+matched+";unpaired_before="+unpairedBefore+";unpaired_after="+unpairedAfter+
                ";changes="+changed+";read_failures="+readFailures+";dropped="+dropped);
        }
        if(now-lastFlush>=1000||buffer.Count>=512){lastFlush=now;Flush();}
    }
    [Command("walletprobe")]
    public void Command(Player player,string args){
        if(!enabled||stopped){player.Reply("Wallet diagnostic probe is disabled.");return;}
        args=(args??"").Trim();
        if(args.StartsWith("mark ",StringComparison.OrdinalIgnoreCase)){
            string mark=args.Substring(5).Trim();
            if(mark.Length==0||mark.Length>80){player.Reply("Use /walletprobe mark TEST_NAME (1-80 characters).");return;}
            long last,now=clock.ElapsedMilliseconds;
            if(marks.TryGetValue(player.Id,out last)&&now-last<1000){player.Reply("Wait before adding another mark.");return;}
            marks[player.Id]=now;
            string name;int cash;uint b;
            bool read=Read(player.Id,out name,out cash,out b);
            if(read)Observe(player.Id,name,cash,b,"mark");
            Emit("marker","player",player.Id,name,b,"","",read?N(cash):"","","","","",mark);
            player.Reply("Wallet probe mark recorded.");return;
        }
        player.Reply("Wallet probe: read-only. Changes="+changed+" paired="+matched+" unmatched="+(unpairedBefore+unpairedAfter)+". /walletprobe mark TEST_NAME");
    }
    public override void OnUnload(){
        if(writer==null)return;
        var ids=new List<uint>(pending.Keys);
        foreach(uint id in ids)Forget(id,"probe shutdown");
        Emit("session","stop",0,"",0,N(rows),N(dropped),"","","","","","read_only");
        Flush();
        if(writer!=null){try{writer.Dispose();}catch{}writer=null;}
        stopped=true;enabled=false;
    }
}
