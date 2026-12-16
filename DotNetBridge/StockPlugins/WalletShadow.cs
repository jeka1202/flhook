// Wallet.NET v0.2: durable, observational UInt64 shadow wallet.
// This file NEVER writes game cash, changes ranks, cancels hooks or edits saves.
// The journal is NOT an authoritative financial ledger.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using FLHook.NET;

public sealed class WalletShadowLedger : IDisposable {
    public sealed class State {
        public int Native;
        public ulong Balance;
        public bool Frozen;
    }
    private const long MaxFile=64L*1024*1024;
    private const string Header="WALLET-SHADOW-2";
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private readonly Dictionary<string,State> states=new Dictionary<string,State>(StringComparer.Ordinal);
    private FileStream file;
    private long seq;
    private string chain=new string('0',64);
    public static bool TryDelta(ulong amount,long delta,out ulong result){
        result=amount;
        if(delta>=0){
            ulong add=(ulong)delta;
            if(UInt64.MaxValue-amount<add)return false;
            result=amount+add;
        }else{
            ulong sub=(ulong)(-(delta+1))+1UL;
            if(amount<sub)return false;
            result=amount-sub;
        }
        return true;
    }
    public static string Hash(string text){
        using(var sha=SHA256.Create()){
            var bytes=sha.ComputeHash(Encoding.UTF8.GetBytes(text));
            return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
        }
    }
    private static bool Hex(string s){
        if(s==null||s.Length!=64)return false;
        foreach(char c in s)if(!((c>='0'&&c<='9')||(c>='a'&&c<='f')))return false;
        return true;
    }
    private static string N(long n){return n.ToString(Inv);}
    private static string U(ulong n){return n.ToString(Inv);}
    public WalletShadowLedger(string path){
        file=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read);
        try{
            if(file.Length==0){
                byte[] header=Encoding.ASCII.GetBytes(Header+"\n");
                file.Write(header,0,header.Length);file.Flush(true);
            }
            if(file.Length>MaxFile)throw new InvalidDataException("Shadow journal exceeds 64 MiB limit");
            file.Seek(-1,SeekOrigin.End);
            if(file.ReadByte()!=10)throw new InvalidDataException("Incomplete shadow journal tail; preserve journal for investigation");
            file.Position=0;
            using(var reader=new StreamReader(file,new UTF8Encoding(false,true),false,4096,true)){
                if(reader.ReadLine()!=Header)throw new InvalidDataException("Shadow journal header");
                string line;
                while((line=reader.ReadLine())!=null){
                    if(line.Length>512)throw new InvalidDataException("Oversized shadow record");
                    ApplyRecord(line,true);
                }
            }
            file.Seek(0,SeekOrigin.End);
        }catch{file.Dispose();file=null;throw;}
    }
    public State Get(string key){
        State value;
        if(!states.TryGetValue(key,out value))return null;
        return new State{Native=value.Native,Balance=value.Balance,Frozen=value.Frozen};
    }
    private void ApplyRecord(string line,bool commit){
        // seq|utc_ticks|identity_hash|kind|native_before|native_after|
        // shadow_before|shadow_after|previous_hash|record_hash
        string[] a=line.Split('|');long n,t;int before,after;ulong old,next;
        if(a.Length!=10||!Int64.TryParse(a[0],NumberStyles.None,Inv,out n)||n!=seq+1||
            !Int64.TryParse(a[1],NumberStyles.None,Inv,out t)||t<1||t>DateTime.MaxValue.Ticks||
            !Hex(a[2])||!Int32.TryParse(a[4],NumberStyles.AllowLeadingSign,Inv,out before)||
            !Int32.TryParse(a[5],NumberStyles.AllowLeadingSign,Inv,out after)||
            !UInt64.TryParse(a[6],NumberStyles.None,Inv,out old)||
            !UInt64.TryParse(a[7],NumberStyles.None,Inv,out next)||
            a[8]!=chain||!Hex(a[9])||Hash(String.Join("|",a,0,9))!=a[9])
            throw new InvalidDataException("Invalid shadow record sequence/checksum");
        State state;states.TryGetValue(a[2],out state);
        string kind=a[3];bool freeze=kind=="quarantine";ulong expected;
        if(kind=="init"){
            if(state!=null||before!=0||old!=0||after<0||next<(ulong)after)
                throw new InvalidDataException("Invalid opening shadow balance");
        }else{
            if(state==null||state.Frozen||state.Native!=before||state.Balance!=old)
                throw new InvalidDataException("Shadow record continuity");
            if(freeze){
                if(next!=old||(after>=0&&TryDelta(old,(long)after-before,out expected)))
                    throw new InvalidDataException("Invalid shadow quarantine");
            }else if((kind!="live"&&kind!="gap")||after<0||after==before||
                !TryDelta(old,(long)after-before,out expected)||expected!=next)
                throw new InvalidDataException("Invalid shadow delta");
        }
        if(!commit)return;
        states[a[2]]=new State{Native=freeze?before:after,Balance=next,Frozen=freeze};
        seq=n;chain=a[9];
    }
    private void Append(string key,string kind,int before,int after,ulong old,ulong next){
        if(file==null)throw new ObjectDisposedException("WalletShadowLedger");
        string payload=String.Join("|",new[]{N(checked(seq+1)),N(DateTime.UtcNow.Ticks),key,kind,
            N(before),N(after),U(old),U(next),chain});
        string line=payload+"|"+Hash(payload);
        ApplyRecord(line,false);
        byte[] bytes=Encoding.ASCII.GetBytes(line+"\n");
        if(file.Length+bytes.Length>MaxFile)throw new IOException("Shadow journal limit");
        try{
            file.Write(bytes,0,bytes.Length);file.Flush(true);
            ApplyRecord(line,true);
        }catch{
            // Do not allow further writes on an uncertain IO outcome.
            Dispose();throw;
        }
    }
    public string Observe(string key,int actual,ulong testExtra,bool gap){
        if(!Hex(key))throw new ArgumentException("Invalid identity hash");
        State state;
        if(!states.TryGetValue(key,out state)){
            if(actual<0||testExtra>UInt64.MaxValue-(ulong)actual)return "invalid_opening";
            Append(key,"init",0,actual,0,(ulong)actual+testExtra);
            return "init";
        }
        if(state.Frozen)return "frozen";
        if(actual==state.Native)return "unchanged";
        ulong next;
        if(actual<0||!TryDelta(state.Balance,(long)actual-state.Native,out next)){
            Append(key,"quarantine",state.Native,actual,state.Balance,state.Balance);
            return "quarantine";
        }
        string kind=gap?"gap":"live";
        Append(key,kind,state.Native,actual,state.Balance,next);
        return kind;
    }
    public void Dispose(){if(file!=null){file.Dispose();file=null;}}
}

public sealed class WalletShadow : Plugin {
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private sealed class Pilot {
        public string Name,Key;
        public long NextRank,NextIdentity;
    }
    private readonly Dictionary<uint,Pilot> pilots=new Dictionary<uint,Pilot>();
    private WalletShadowLedger ledger;
    private StreamWriter ranks;
    private PlayerInfo[] roster=new PlayerInfo[0];
    private int cursor;
    private long nextRoster,errors,changes,gaps,quarantines,nextErrorLog;
    private ulong testExtra;
    private bool enabled,started;
    private static string N(long value){return value.ToString(Inv);}
    private static string U(ulong value){return value.ToString(Inv);}
    private static string Csv(string text){
        text=(text??"").Replace("\r"," ").Replace("\n"," ").Replace("\0","");
        if(text.Length>0&&"=+-@\t".IndexOf(text[0])>=0)text="'"+text;
        return "\""+text.Replace("\"","\"\"")+"\"";
    }
    public override void OnLoad(){
        try{
            foreach(var e in GameFiles.ReadIni(GameFiles.PluginConfig("walletshadow.cfg"))){
                if(!String.Equals(e.Section,"General",StringComparison.OrdinalIgnoreCase))continue;
                string value=e.Value.Split(';')[0].Trim();
                if(String.Equals(e.Key,"enabled",StringComparison.OrdinalIgnoreCase))enabled=value.Equals("yes",StringComparison.OrdinalIgnoreCase);
                if(String.Equals(e.Key,"simulation_extra",StringComparison.OrdinalIgnoreCase)&&
                    !UInt64.TryParse(value,NumberStyles.None,Inv,out testExtra))throw new InvalidDataException("Invalid simulation_extra");
            }
            if(!enabled){Log("Wallet shadow disabled.");return;}
            // The runtime activates a candidate generation before unloading
            // the previous one. Open the exclusive writer on the first game
            // callback, after the old generation has released its journal.
            Log("Wallet shadow configured; journal opens on first game callback.");
        }catch(Exception e){Stop("configuration: "+e.Message);}
    }
    private bool EnsureStarted(){
        if(!enabled)return false;
        if(started)return ledger!=null;
        started=true;
        try{
            Directory.CreateDirectory(DataDirectory);
            ledger=new WalletShadowLedger(Path.Combine(DataDirectory,"shadow-v02.journal"));
            string suffix=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",Inv)+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
            ranks=new StreamWriter(Path.Combine(DataDirectory,"rank-"+suffix+".csv"),false,new UTF8Encoding(false));
            ranks.WriteLine("utc,ms,client,identity_hash,character,source,native_cash,shadow_test_balance,state,native_rank,native_money_to_next_rank,native_asset_value,estimated_total_if_assets_include_cash,estimated_total_if_assets_exclude_cash,detail");
            ranks.Flush();
            DumpRankConfiguration(suffix);
            Log("Wallet.NET v0.2 SHADOW ONLY; simulation_extra="+U(testExtra)+" for new identities only. Native cash/rank unchanged.");
            return true;
        }catch(Exception e){Stop("startup: "+e.Message);return false;}
    }
    private void Stop(string reason){
        enabled=false;
        if(ranks!=null){try{ranks.Dispose();}catch{}ranks=null;}
        if(ledger!=null){try{ledger.Dispose();}catch{}ledger=null;}
        Log("Wallet shadow stopped: "+reason);
    }
    private void ReadError(string kind,Exception e){
        errors++;
        if(clock.ElapsedMilliseconds>=nextErrorLog){
            nextErrorLog=clock.ElapsedMilliseconds+5000;
            Log("Wallet shadow read unavailable ("+kind+"): "+e.GetType().Name);
        }
    }
    private void DumpRankConfiguration(string suffix){
        // Preserve raw rows from plausible rank table locations and explicit
        // ptough-related INI references. No assumptions about mod thresholds.
        try{
            string root=Path.GetFullPath(Path.Combine(GameFiles.ExeDirectory,"..","DATA")).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            var candidates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            candidates.Add(@"MISSIONS\ptough.ini");candidates.Add(@"CHARACTERS\ptough.ini");candidates.Add("ptough.ini");
            foreach(var e in GameFiles.ReadIni(Path.Combine(GameFiles.ExeDirectory,"freelancer.ini")))
                if(e.Key.IndexOf("ptough",StringComparison.OrdinalIgnoreCase)>=0||e.Value.IndexOf("ptough.ini",StringComparison.OrdinalIgnoreCase)>=0){
                    string val=e.Value.Split(';')[0].Trim().Trim('"');
                    if(val.EndsWith(".ini",StringComparison.OrdinalIgnoreCase)&&!Path.IsPathRooted(val)){
                        if(val.StartsWith(@"..\DATA\",StringComparison.OrdinalIgnoreCase))val=val.Substring(8);
                        candidates.Add(val);
                    }
                }
            using(var w=new StreamWriter(Path.Combine(DataDirectory,"rank-config-"+suffix+".csv"),false,new UTF8Encoding(false))){
                w.WriteLine("relative_path,section,section_index,key,value");
                foreach(string candidate in candidates){
                    string path=Path.GetFullPath(Path.Combine(root,candidate));
                    if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!File.Exists(path))continue;
                    foreach(var e in GameFiles.ReadIni(path))
                        w.WriteLine(String.Join(",",new[]{Csv(candidate),Csv(e.Section),N(e.SectionIndex),Csv(e.Key),Csv(e.Value)}));
                }
            }
        }catch(Exception e){ReadError("rank configuration",e);}
    }
    private static string Identity(string name){
        string account=Accounts.Id(name),character=Accounts.CharacterFileName(name);
        if(String.IsNullOrWhiteSpace(account)||String.IsNullOrWhiteSpace(character)||character.Length>128||
            Path.GetFileName(character)!=character||character=="."||character=="..")
            throw new InvalidDataException("Character identity unavailable");
        // Never place raw account IDs in the journal or rank CSV.
        return WalletShadowLedger.Hash(account.Length.ToString(Inv)+":"+account+":"+character.ToLowerInvariant());
    }
    private void RankRow(uint id,Pilot pilot,Player p,int cash,WalletShadowLedger.State state,string source,string outcome){
        string rank="",next="",asset="",inc="",exc="",detail=outcome;
        try{rank=N(p.Rank);}catch(Exception e){detail+=";rank unavailable";ReadError("rank",e);}
        try{next=N(p.MoneyToNextRank);}catch(Exception e){detail+=";next rank unavailable";ReadError("next rank",e);}
        try{
            float value=p.AssetValue;
            if(!Single.IsNaN(value)&&!Single.IsInfinity(value)){
                asset=value.ToString("R",Inv);
                // Both models are hypotheses until live observations prove
                // whether GetAssetValue includes cash. No rank writes.
                if(value>=0&&(double)value<=1e25&&state!=null&&!state.Frozen){
                    decimal raw=(decimal)value,shadow=(decimal)state.Balance;
                    if(raw>=cash)inc=(raw-cash+shadow).ToString(Inv);
                    exc=(raw+shadow).ToString(Inv);
                }
            }else detail+=";non-finite asset value";
        }catch(Exception e){detail+=";asset unavailable";ReadError("asset",e);}
        if(ranks.BaseStream.Length>=32L*1024*1024)throw new IOException("Rank CSV limit");
        ranks.WriteLine(String.Join(",",new[]{DateTime.UtcNow.ToString("O",Inv),N(clock.ElapsedMilliseconds),N(id),
            pilot.Key,Csv(pilot.Name),Csv(source),N(cash),state==null?"":U(state.Balance),Csv(state==null?"unavailable":state.Frozen?"frozen":"shadow_only"),
            rank,next,asset,inc,exc,Csv(detail)}));
        ranks.Flush();
    }
    private void Sample(uint id,string source,bool forceRank){
        if(id==0||id>249||!EnsureStarted())return;
        Player player;string name;int cash;
        try{
            player=Server.GetPlayer(id);name=player.Name;
            if(String.IsNullOrWhiteSpace(name)){pilots.Remove(id);return;}
            cash=player.Cash;
        }catch(Exception e){ReadError("native balance",e);return;}
        long now=clock.ElapsedMilliseconds;Pilot pilot;
        bool fresh=!pilots.TryGetValue(id,out pilot)||pilot.Name!=name;
        if(fresh||now>=pilot.NextIdentity){
            string key;
            try{key=Identity(name);}catch(Exception e){pilots.Remove(id);ReadError("character identity",e);return;}
            if(fresh||pilot.Key!=key){
                pilot=new Pilot{Name=name,Key=key};pilots[id]=pilot;fresh=true;
            }
            pilot.NextIdentity=now+5000;
        }
        try{
            string outcome=ledger.Observe(pilot.Key,cash,testExtra,fresh);
            if(outcome=="live")changes++;
            else if(outcome=="gap"){gaps++;Log("Observed offline/reconnect net difference for "+name+"; shadow only.");}
            else if(outcome=="quarantine"){quarantines++;Log("Shadow account quarantined: "+name+"; native money unchanged.");}
            bool report=forceRank||fresh||now>=pilot.NextRank||
                (outcome!="unchanged"&&outcome!="frozen"&&outcome!="invalid_opening");
            if(report){
                pilot.NextRank=now+5000;
                RankRow(id,pilot,player,cash,ledger.Get(pilot.Key),source,outcome);
            }
        }catch(Exception e){Stop("journal/rank IO or validation failure: "+e.Message);}
    }
    [Every(250)]
    public void Poll(){
        if(!EnsureStarted())return;
        long now=clock.ElapsedMilliseconds;
        if(now>=nextRoster){
            nextRoster=now+1000;
            try{
                roster=Server.Players;if(cursor>=roster.Length)cursor=0;
                var online=new HashSet<uint>();
                foreach(PlayerInfo p in roster)if(p.Id>0&&p.Id<=249&&!String.IsNullOrWhiteSpace(p.Name))online.Add(p.Id);
                var gone=new List<uint>();foreach(uint id in pilots.Keys)if(!online.Contains(id))gone.Add(id);
                foreach(uint id in gone)pilots.Remove(id);
            }catch(Exception e){ReadError("roster",e);return;}
        }
        int count=Math.Min(16,roster.Length);
        for(int i=0;i<count&&enabled;i++){
            if(cursor>=roster.Length)cursor=0;
            PlayerInfo p=roster[cursor++];
            if(!String.IsNullOrWhiteSpace(p.Name))Sample(p.Id,"poll",false);
        }
    }
    public override void OnEvent(GameEvent e){
        if(!enabled)return;
        switch(e.Type){
            case EventType.Connect:case EventType.Disconnect:case EventType.Login:
            case EventType.CharacterSelect:case EventType.CharacterCreated:case EventType.CharacterDestroyed:
                pilots.Remove(e.ClientId);return;
            case EventType.CashChange:case EventType.CashSet:case EventType.Buy:case EventType.Sell:
            case EventType.TradeAccept:case EventType.BaseEnter:case EventType.PlayerLaunch:
                Sample(e.ClientId,e.Type.ToString(),true);return;
        }
    }
    [Command("walletshadow")]
    public void Command(Player p,string args){
        if(!EnsureStarted()){p.Reply("Wallet shadow diagnostics disabled.");return;}
        Sample(p.Id,"manual",true);
        Pilot pilot;
        if(!enabled||!pilots.TryGetValue(p.Id,out pilot)){p.Reply("Wallet shadow identity unavailable.");return;}
        var s=ledger.Get(pilot.Key);
        if(s==null){p.Reply("Wallet shadow unavailable; invalid opening balance.");return;}
        p.Reply("SHADOW TEST ONLY (not spendable): "+s.Balance.ToString("N0",Inv)+" CR; last valid native: "+s.Native.ToString("N0",Inv)+(s.Frozen?"; QUARANTINED.":"; observing."));
    }
    public override void OnUnload(){
        if(enabled)Stop("unload; observed changes="+changes+" gaps="+gaps+" quarantines="+quarantines+" read_errors="+errors);
        else {if(ranks!=null){ranks.Dispose();ranks=null;}if(ledger!=null){ledger.Dispose();ledger=null;}}
    }
}
