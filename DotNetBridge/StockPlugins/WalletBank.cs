// Wallet.NET v0.5: keep v1 ledger compatibility and cap new deposits at Int64.MaxValue.
// The stock wallet remains authoritative for ordinary game operations.
// FLS1 decoder: flcodec.c (c) 2003 Jor <flcodec@jors.net>;
// algorithm discovered by Sherlog <sherlog@t-online.de>.
// Free to copy, store and use as long as this copyright note remains intact.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using FLHook.NET;

public sealed class WalletBankLedger : IDisposable {
    public sealed class Transfer {
        public readonly string Id,Key,Name;
        public readonly bool Deposit;
        public readonly int Amount,NativeBefore,NativeAfter;
        public readonly ulong BankBefore,BankAfter;
        internal Transfer(string id,string key,string name,bool deposit,int amount,int before,int after,ulong old,ulong next){
            Id=id;Key=key;Name=name;Deposit=deposit;Amount=amount;NativeBefore=before;NativeAfter=after;BankBefore=old;BankAfter=next;
        }
    }
    public const string FileName="bank-v1.journal";
    private const string Header="WALLET-BANK-1";
    private const long MaxSize=64L*1024*1024;
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private readonly Dictionary<string,List<string>> recent=new Dictionary<string,List<string>>(StringComparer.Ordinal);
    private void Record(string key,long ticks,string route,ulong amount){
        List<string> rows;
        if(!recent.TryGetValue(key,out rows))recent[key]=rows=new List<string>();
        rows.Insert(0,new DateTime(ticks,DateTimeKind.Utc).ToString("dd MMM HH:mm",Inv)+"     "+route+"     "+amount.ToString("N0",Inv)+" CR");
        if(rows.Count>4)rows.RemoveAt(4);
    }
    public string[] Recent(string key){
        List<string> rows;
        return recent.TryGetValue(key,out rows)?rows.ToArray():new string[0];
    }
    internal static bool CanCredit(ulong bank,ulong amount){
        return bank<=(ulong)Int64.MaxValue&&amount<=(ulong)Int64.MaxValue-bank;
    }
    private readonly Dictionary<string,ulong> balances=new Dictionary<string,ulong>(StringComparer.Ordinal);
    private readonly Dictionary<string,Transfer> pending=new Dictionary<string,Transfer>(StringComparer.Ordinal);
    private readonly Dictionary<string,Transfer> byId=new Dictionary<string,Transfer>(StringComparer.Ordinal);
    private readonly HashSet<string> used=new HashSet<string>(StringComparer.Ordinal);
    private FileStream file;
    private long sequence;
    private string chain=new string('0',64);
    public static string Hash(string text){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();
    }
    private static bool Hex(string value,int length){
        if(value==null||value.Length!=length)return false;
        foreach(char c in value)if(!((c>='0'&&c<='9')||(c>='a'&&c<='f')))return false;
        return true;
    }
    private static string N(long value){return value.ToString(Inv);}
    private static string U(ulong value){return value.ToString(Inv);}
    private static string Enc(string text){return Convert.ToBase64String(Encoding.UTF8.GetBytes(text));}
    private static string Dec(string text,int max){
        string value=new UTF8Encoding(false,true).GetString(Convert.FromBase64String(text));
        if(value.Length>max||value.IndexOf('\0')>=0||value.IndexOf('\r')>=0||value.IndexOf('\n')>=0)
            throw new InvalidDataException("Invalid journal text");
        return value;
    }
    public static void Initialize(string path){
        // Explicit offline initialization only. Never silently replace a lost ledger.
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            byte[] b=Encoding.ASCII.GetBytes(Header+"\n");f.Write(b,0,b.Length);f.Flush(true);
        }
    }
    public WalletBankLedger(string path){
        file=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.Read);
        try{
            if(file.Length<Header.Length+1||file.Length>MaxSize)throw new InvalidDataException("Invalid bank journal size");
            file.Seek(-1,SeekOrigin.End);
            if(file.ReadByte()!=10)throw new InvalidDataException("Incomplete journal tail; preserve file and investigate");
            file.Position=0;
            using(var r=new StreamReader(file,new UTF8Encoding(false,true),false,4096,true)){
                if(r.ReadLine()!=Header)throw new InvalidDataException("Invalid bank journal header");
                string line;
                while((line=r.ReadLine())!=null){
                    if(line.Length>4096)throw new InvalidDataException("Bank journal record too long");
                    Apply(line,true);
                }
            }
            file.Seek(0,SeekOrigin.End);
        }catch{Dispose();throw;}
    }
    public ulong Balance(string key){ulong n;return balances.TryGetValue(key,out n)?n:0UL;}
    public Transfer Pending(string key){Transfer t;return pending.TryGetValue(key,out t)?t:null;}
    public Transfer[] PendingAll(){var a=new List<Transfer>(pending.Values);a.Sort((x,y)=>String.CompareOrdinal(x.Id,y.Id));return a.ToArray();}
    public static bool Plan(bool deposit,int native,ulong bank,ulong requested,out int nextNative,out ulong nextBank){
        nextNative=native;nextBank=bank;
        if(native<0||requested==0||requested>Int32.MaxValue)return false;
        if(deposit){
            if(requested>(ulong)native||requested>UInt64.MaxValue-bank)return false;
            nextNative=native-(int)requested;nextBank=bank+requested;
        }else{
            if(requested>bank||requested>(ulong)(Int32.MaxValue-native))return false;
            nextNative=native+(int)requested;nextBank=bank-requested;
        }
        return true;
    }
    public sealed class Peer {
        public string Id,A,B,NameA,NameB;
        public bool FromBank,ToBank;
        public ulong Amount,OldA,NewA,OldB,NewB;
        public int NativeA,AfterA,NativeB,AfterB;
    }
    private readonly Dictionary<string,Peer> peerById=new Dictionary<string,Peer>(StringComparer.Ordinal);
    private readonly HashSet<string> peerLocks=new HashSet<string>(StringComparer.Ordinal);
    public bool Locked(string key){return pending.ContainsKey(key)||peerLocks.Contains(key);}
    public Peer[] PeerPending(){return new List<Peer>(peerById.Values).ToArray();}
    public bool Used(string id){return used.Contains(id);}
    public static bool PeerPlan(Peer p){
        if(p.Amount==0||p.NativeA<0||p.NativeB<0||p.A==p.B)return false;
        p.NewA=p.OldA;p.NewB=p.OldB;p.AfterA=p.NativeA;p.AfterB=p.NativeB;
        if(p.FromBank){if(p.Amount>p.OldA)return false;p.NewA-=p.Amount;}
        else{if(p.Amount>(ulong)p.NativeA)return false;p.AfterA-=(int)p.Amount;}
        if(p.ToBank){if(p.Amount>UInt64.MaxValue-p.OldB)return false;p.NewB+=p.Amount;}
        else{if(p.Amount>(ulong)(Int32.MaxValue-p.NativeB))return false;p.AfterB+=(int)p.Amount;}
        return true;
    }
    private string PeerPayload(Peer p,string kind,string reason,long seq,long ticks,string previous){
        return String.Join("|",new[]{N(seq),N(ticks),kind,p.Id,p.A,p.B,Enc(p.NameA),Enc(p.NameB),
            p.FromBank?"E":"L",p.ToBank?"E":"L",U(p.Amount),N(p.NativeA),N(p.AfterA),N(p.NativeB),N(p.AfterB),
            U(p.OldA),U(p.NewA),U(p.OldB),U(p.NewB),Enc(reason),previous});
    }
    private void ApplyPeer(string[] a,bool apply){
        long seq,ticks; ulong amount,oa,na,ob,nb; int ca,aa,cb,ab;
        if(a.Length!=22||!Int64.TryParse(a[0],NumberStyles.None,Inv,out seq)||seq!=sequence+1||
            !Int64.TryParse(a[1],NumberStyles.None,Inv,out ticks)||ticks<1||ticks>DateTime.MaxValue.Ticks||
            !Hex(a[3],32)||!Hex(a[4],64)||!Hex(a[5],64)||a[4]==a[5]||
            (a[8]!="E"&&a[8]!="L")||(a[9]!="E"&&a[9]!="L")||
            !UInt64.TryParse(a[10],NumberStyles.None,Inv,out amount)||
            !Int32.TryParse(a[11],NumberStyles.None,Inv,out ca)||!Int32.TryParse(a[12],NumberStyles.None,Inv,out aa)||
            !Int32.TryParse(a[13],NumberStyles.None,Inv,out cb)||!Int32.TryParse(a[14],NumberStyles.None,Inv,out ab)||
            !UInt64.TryParse(a[15],NumberStyles.None,Inv,out oa)||!UInt64.TryParse(a[16],NumberStyles.None,Inv,out na)||
            !UInt64.TryParse(a[17],NumberStyles.None,Inv,out ob)||!UInt64.TryParse(a[18],NumberStyles.None,Inv,out nb)||
            a[20]!=chain||Hash(String.Join("|",a,0,21))!=a[21])throw new InvalidDataException("Invalid peer journal record");
        string reason=Dec(a[19],512);
        var p=new Peer{Id=a[3],A=a[4],B=a[5],NameA=Dec(a[6],128),NameB=Dec(a[7],128),FromBank=a[8]=="E",ToBank=a[9]=="E",Amount=amount,NativeA=ca,NativeB=cb,OldA=oa,OldB=ob};
        if(String.IsNullOrWhiteSpace(p.NameA)||String.IsNullOrWhiteSpace(p.NameB)||!PeerPlan(p)||p.AfterA!=aa||p.AfterB!=ab||p.NewA!=na||p.NewB!=nb||Balance(p.A)!=oa||Balance(p.B)!=ob)
            throw new InvalidDataException("Invalid peer arithmetic");
        string kind=a[2];Peer old;
        if(kind=="peer-prepare"){
            if(reason!=""||used.Contains(p.Id)||Locked(p.A)||Locked(p.B))throw new InvalidDataException("Peer prepare conflict");
        }else if((kind!="peer-commit"&&kind!="peer-abort")||String.IsNullOrWhiteSpace(reason)||!peerById.TryGetValue(p.Id,out old)||
            PeerPayload(old,kind,reason,seq,ticks,chain)!=String.Join("|",a,0,21))throw new InvalidDataException("Invalid peer completion");
        if(!apply)return;
        if(kind=="peer-prepare"){used.Add(p.Id);peerById.Add(p.Id,p);peerLocks.Add(p.A);peerLocks.Add(p.B);}
        else{if(kind=="peer-commit"){balances[p.A]=na;balances[p.B]=nb;
            Record(p.A,ticks,(p.FromBank?"Extended":"Local")+" -> "+p.NameB,amount);
            Record(p.B,ticks,p.NameA+" -> "+(p.ToBank?"Extended":"Local"),amount);}peerById.Remove(p.Id);peerLocks.Remove(p.A);peerLocks.Remove(p.B);}
        sequence=seq;chain=a[21];
    }
    private void AppendPeer(Peer p,string kind,string reason){
        if(file==null)throw new ObjectDisposedException("WalletBankLedger");
        string payload=PeerPayload(p,kind,reason,checked(sequence+1),DateTime.UtcNow.Ticks,chain);
        string line=payload+"|"+Hash(payload);Apply(line,false);
        byte[] bytes=Encoding.ASCII.GetBytes(line+"\n");
        if(file.Length+bytes.Length+(kind=="peer-prepare"?(long)(pending.Count+peerById.Count+1)*4096:0)>MaxSize)
            throw new IOException("Bank journal size limit");
        try{file.Write(bytes,0,bytes.Length);file.Flush(true);Apply(line,true);}catch{Dispose();throw;}
    }
    public Peer PreparePeer(string id,string a,string b,string nameA,string nameB,bool fromBank,bool toBank,int cashA,int cashB,ulong amount){
        var p=new Peer{Id=id,A=a,B=b,NameA=nameA,NameB=nameB,FromBank=fromBank,ToBank=toBank,NativeA=cashA,NativeB=cashB,OldA=Balance(a),OldB=Balance(b),Amount=amount};
        if(!Hex(id,32)||!Hex(a,64)||!Hex(b,64)||Used(id)||Locked(a)||Locked(b)||!PeerPlan(p))throw new InvalidOperationException("Invalid amount, balance, or locked wallet");
        AppendPeer(p,"peer-prepare","");return p;
    }
    public void FinishPeer(string id,bool commit,string reason){
        Peer p;if(!peerById.TryGetValue(id,out p)||String.IsNullOrWhiteSpace(reason)||reason.Length>512)throw new InvalidOperationException("Pending peer transaction required");
        AppendPeer(p,commit?"peer-commit":"peer-abort",reason);
    }
    public static void EnsureInitialized(string path,bool allowNew){
        // A durable marker prevents automatic recreation after a journal is lost.
        string marker=path+".initialized";
        if(File.Exists(path)){
            using(var check=new WalletBankLedger(path)){}
            if(!File.Exists(marker))WriteMarker(marker);
            return;
        }
        if(File.Exists(marker)||!allowNew)throw new IOException("Journal missing; restore backup, never reinitialize");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        WriteMarker(marker);Initialize(path);
    }
    private static void WriteMarker(string marker){
        using(var f=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
            byte[] b=Encoding.ASCII.GetBytes("Wallet.NET initialized\n");f.Write(b,0,b.Length);f.Flush(true);
        }
    }
    private static bool Same(Transfer a,Transfer b){
        return a.Id==b.Id&&a.Key==b.Key&&a.Name==b.Name&&a.Deposit==b.Deposit&&a.Amount==b.Amount&&
            a.NativeBefore==b.NativeBefore&&a.NativeAfter==b.NativeAfter&&a.BankBefore==b.BankBefore&&a.BankAfter==b.BankAfter;
    }
    private void Apply(string line,bool apply){
        string[] a=line.Split('|');if(a.Length>2&&a[2].StartsWith("peer-",StringComparison.Ordinal)){ApplyPeer(a,apply);return;}long n,ticks;int amount,before,after;ulong old,next;
        if(a.Length!=15||!Int64.TryParse(a[0],NumberStyles.None,Inv,out n)||n!=sequence+1||
           !Int64.TryParse(a[1],NumberStyles.None,Inv,out ticks)||ticks<1||ticks>DateTime.MaxValue.Ticks||
           !Hex(a[3],32)||!Hex(a[4],64)||(a[6]!="deposit"&&a[6]!="withdraw")||
           !Int32.TryParse(a[7],NumberStyles.None,Inv,out amount)||amount<1||
           !Int32.TryParse(a[8],NumberStyles.None,Inv,out before)||!Int32.TryParse(a[9],NumberStyles.None,Inv,out after)||
           !UInt64.TryParse(a[10],NumberStyles.None,Inv,out old)||!UInt64.TryParse(a[11],NumberStyles.None,Inv,out next)||
           a[13]!=chain||!Hex(a[14],64)||Hash(String.Join("|",a,0,14))!=a[14])
            throw new InvalidDataException("Bank journal checksum, sequence or field error");
        string name=Dec(a[5],128),reason=Dec(a[12],512),kind=a[2];
        if(String.IsNullOrWhiteSpace(name))throw new InvalidDataException("Missing character name");
        var x=new Transfer(a[3],a[4],name,a[6]=="deposit",amount,before,after,old,next);
        int expectedNative;ulong expectedBank;
        if(!Plan(x.Deposit,before,old,(ulong)amount,out expectedNative,out expectedBank)||expectedNative!=after||expectedBank!=next)
            throw new InvalidDataException("Invalid bank arithmetic");
        Transfer previous;
        if(kind=="prepare"){
            if(reason!=""||used.Contains(x.Id)||Locked(x.Key)||Balance(x.Key)!=old)
                throw new InvalidDataException("Invalid prepare or duplicate transaction");
        }else{
            if((kind!="commit"&&kind!="abort")||String.IsNullOrWhiteSpace(reason)||
                !byId.TryGetValue(x.Id,out previous)||!Same(x,previous)||Balance(x.Key)!=old)
                throw new InvalidDataException("Invalid bank completion");
        }
        if(!apply)return;
        if(kind=="prepare"){
            used.Add(x.Id);pending.Add(x.Key,x);byId.Add(x.Id,x);
        }else{
            if(kind=="commit"){
                balances[x.Key]=next;
                Record(x.Key,ticks,x.Deposit?"Local -> Extended":"Extended -> Local",(ulong)x.Amount);
            }
            pending.Remove(x.Key);byId.Remove(x.Id);
        }
        sequence=n;chain=a[14];
    }
    private void Append(string kind,Transfer x,string reason){
        if(file==null)throw new ObjectDisposedException("WalletBankLedger");
        string payload=String.Join("|",new[]{N(checked(sequence+1)),N(DateTime.UtcNow.Ticks),kind,x.Id,x.Key,Enc(x.Name),
            x.Deposit?"deposit":"withdraw",N(x.Amount),N(x.NativeBefore),N(x.NativeAfter),U(x.BankBefore),U(x.BankAfter),Enc(reason),chain});
        string line=payload+"|"+Hash(payload);
        Apply(line,false);
        byte[] bytes=Encoding.ASCII.GetBytes(line+"\n");
        // Reserve ample room for the resolution of every existing pending
        // operation before allowing another prepare.
        long reserve=kind=="prepare"?checked((long)(pending.Count+peerById.Count+1)*4096):0;
        if(file.Length+bytes.Length+reserve>MaxSize)throw new IOException("Bank journal size limit; archive/migrate under administrator control");
        try{
            file.Write(bytes,0,bytes.Length);file.Flush(true);
            Apply(line,true);
        }catch{Dispose();throw;}
    }
    public Transfer Prepare(string id,string key,string name,bool deposit,int native,ulong bank,ulong amount){
        if(!Hex(id,32)||!Hex(key,64)||String.IsNullOrWhiteSpace(name)||name.Length>128||Locked(key)||
           used.Contains(id)||Balance(key)!=bank)throw new InvalidOperationException("Account or quote changed");
        int after;ulong next;
        if(!Plan(deposit,native,bank,amount,out after,out next))throw new InvalidOperationException("Invalid amount or insufficient funds");
        var tx=new Transfer(id,key,name,deposit,(int)amount,native,after,bank,next);
        Append("prepare",tx,"");return tx;
    }
    public void Finish(string id,bool commit,string reason){
        Transfer tx;
        if(!byId.TryGetValue(id,out tx)||String.IsNullOrWhiteSpace(reason)||reason.Length>512)
            throw new InvalidOperationException("Pending transaction or reason required");
        Append(commit?"commit":"abort",tx,reason);
    }
    public void Dispose(){if(file!=null){file.Dispose();file=null;}}
}

public sealed class WalletBank : Plugin {
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private readonly Stopwatch clock=Stopwatch.StartNew();
    private readonly Dictionary<uint,Quote> quotes=new Dictionary<uint,Quote>();
    private readonly Dictionary<uint,long> lastRequest=new Dictionary<uint,long>();
    private readonly HashSet<string> busy=new HashSet<string>(StringComparer.Ordinal);
    private WalletBankLedger ledger;
    private bool enabled,started,autoInitialize=false;
    private sealed class Identity {
        public string Key,Name,Path;
        public uint Base,Ship,SystemId;
    }
    private sealed class Quote {
        public Identity Pilot;
        public string Token;
        public bool Deposit;
        public ulong Amount,Bank;
        public int Native;
        public long Until;
    }
    public override void OnLoad(){
        try{
            foreach(var e in GameFiles.ReadIni(GameFiles.PluginConfig("walletbank.cfg"))){
                if(e.Section.Equals("General",StringComparison.OrdinalIgnoreCase)&&e.Key.Equals("enabled",StringComparison.OrdinalIgnoreCase))
                    enabled=e.Value.Split(';')[0].Trim().Equals("yes",StringComparison.OrdinalIgnoreCase);
                if(e.Section.Equals("General",StringComparison.OrdinalIgnoreCase)&&e.Key.Equals("auto_initialize",StringComparison.OrdinalIgnoreCase))
                    autoInitialize=e.Value.Split(';')[0].Trim().Equals("yes",StringComparison.OrdinalIgnoreCase);
            }
            Log(enabled?"WalletBank 0.7 configured; opening journal on first ready callback.":"Wallet bank disabled.");
        }catch(Exception e){Disable("configuration "+e.Message);}
    }
    private bool Ready(){
        if(!enabled)return false;
        if(started)return ledger!=null;
        started=true;
        try{
            // Open only after any previous plugin generation has released its lock.
            string path=Path.Combine(DataDirectory,WalletBankLedger.FileName);
            WalletBankLedger.EnsureInitialized(path,autoInitialize);
            ledger=new WalletBankLedger(path);
            RecoverOnStartup();
            foreach(var t in ledger.PeerPending())Log("Pending peer "+t.Id+" "+t.NameA+" -> "+t.NameB+" amount="+t.Amount+" native A "+t.NativeA+" -> "+t.AfterA+" native B "+t.NativeB+" -> "+t.AfterB);
            Log("Wallet.NET v0.7 bank ready. Pending operations: "+ledger.PendingAll().Length+"; peer: "+ledger.PeerPending().Length);
            return true;
        }catch(Exception e){Disable("journal open failed; restore existing journal or enable auto_initialize only on a verified first install: "+e.Message);return false;}
    }
    // Local administrator recovery, deliberately never a player command.
    // The operator must first verify/repair native saves offline. This only
    // records the bank-side decision, never repeats native AddCash.
    private void RecoverOnStartup(){
        string path=Path.Combine(DataDirectory,"recovery.request");
        if(!File.Exists(path))return;
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||new FileInfo(path).Length>2048)
            throw new IOException("Invalid recovery request file");
        string[] lines=File.ReadAllLines(path,new UTF8Encoding(false,true));
        if(lines.Length!=3||!RequestId(lines[0])||(lines[1]!="commit"&&lines[1]!="abort")||
            lines[2].Trim().Length<8||lines[2].Length>480)throw new IOException("Invalid recovery request format");
        string id=lines[0],decision=lines[1],reason="administrator offline review: "+lines[2].Trim();
        string receipt=Path.Combine(DataDirectory,"recovery-"+id+".applied");
        if(File.Exists(receipt))throw new IOException("Recovery receipt already exists; examine journal");
        bool found=false;
        foreach(var peer in ledger.PeerPending())if(peer.Id==id){ledger.FinishPeer(id,decision=="commit",reason);found=true;break;}
        if(!found)foreach(var tx in ledger.PendingAll())if(tx.Id==id){ledger.Finish(id,decision=="commit",reason);found=true;break;}
        if(!found)throw new IOException("Recovery transaction not pending; examine journal");
        File.Move(path,receipt);
        Log("Wallet administrator resolution recorded "+id+" "+decision);
    }
    private void Disable(string reason){
        enabled=false;quotes.Clear();
        if(ledger!=null){try{ledger.Dispose();}catch{}ledger=null;}
        Log("Wallet bank STOPPED: "+reason);
    }
    private static string Num(ulong n){return n.ToString("N0",Inv);}
    private static string Num(int n){return n.ToString("N0",Inv);}
    private static bool SafeFile(string n){
        if(String.IsNullOrWhiteSpace(n)||n.Length>128||n=="."||n==".."||Path.GetFileName(n)!=n)return false;
        foreach(char c in n)if(!((c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9')||c=='_'||c=='-'||c=='.'))return false;
        return true;
    }
    private static Identity GetIdentity(Player p,bool requireSave){
        if(p.InCharacterMenu)throw new InvalidOperationException("Select a character first.");
        string name=p.Name,account=Accounts.Id(name),character=Accounts.CharacterFileName(name);
        if(String.IsNullOrWhiteSpace(name)||String.IsNullOrWhiteSpace(account)||!SafeFile(character))
            throw new InvalidOperationException("Character identity unavailable.");
        var id=new Identity{Name=name,Key=WalletBankLedger.Hash(account.Length.ToString(Inv)+":"+account+":"+character.ToLowerInvariant())};
        if(!requireSave)return id;
        var loc=p.Location;
        if(loc.SystemId==0)throw new InvalidOperationException("Wait until launch or docking completes.");
        if(loc.BaseId==0){
            if(loc.ShipId==0||p.ShipId!=loc.ShipId)throw new InvalidOperationException("No active ship.");
            id.Ship=loc.ShipId;
        }else{
            string baseName=Server.BaseNickname(loc.BaseId);
            if(String.IsNullOrWhiteSpace(baseName)||baseName.EndsWith("_proxy_base",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Wallet transfer unavailable at this base.");
        }
        id.SystemId=loc.SystemId;
        string root=Path.GetFullPath(Accounts.SaveDirectory(name));
        string path=Path.Combine(root,character+".fl");
        if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Character save reparse point");
        id.Path=path;id.Base=loc.BaseId;return id;
    }
    private static bool Same(Identity a,Identity b){
        return a.Name==b.Name&&a.Key==b.Key&&a.Base==b.Base&&a.Ship==b.Ship&&a.SystemId==b.SystemId&&String.Equals(a.Path,b.Path,StringComparison.OrdinalIgnoreCase);
    }
    public static int ReadSavedCash(string path){
        byte[] b;
        // No character save bytes are changed. Flush the engine-written file,
        // then independently read the exact saved cash, like Warehouse.NET.
        using(var f=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.Read)){
            if(f.Length<16||f.Length>16L*1024*1024)throw new InvalidDataException("Character save size");
            f.Flush(true);b=new byte[(int)f.Length];
            int offset=0;while(offset<b.Length){int n=f.Read(b,offset,b.Length-offset);if(n==0)throw new EndOfStreamException();offset+=n;}
        }
        if(b.Length>=4&&b[0]==70&&b[1]==76&&b[2]==83&&b[3]==49){
            const string key="Gene";var decoded=new byte[b.Length-4];
            for(int i=0;i<decoded.Length;i++)decoded[i]=(byte)(b[i+4]^(((key[i%4]+i)&255)|128));
            b=decoded;
        }
        bool player=false,seenPlayer=false,seenName=false,seenCash=false,seenShip=false;int cash=-1;
        using(var r=new StringReader(Encoding.Default.GetString(b))){
            string line;
            while((line=r.ReadLine())!=null){
                line=line.Trim();
                if(line.Length==0||line[0]==';'||line[0]=='#')continue;
                if(line[0]=='['&&line.EndsWith("]")){
                    player=line.Equals("[Player]",StringComparison.OrdinalIgnoreCase);
                    if(player){if(seenPlayer)throw new InvalidDataException("Duplicate Player section");seenPlayer=true;}
                    continue;
                }
                if(!player)continue;
                int eq=line.IndexOf('=');if(eq<1)continue;
                string k=line.Substring(0,eq).Trim().ToLowerInvariant(),v=IndustryData.Clean(line.Substring(eq+1));
                if(k=="name"){if(seenName||v.Length==0)throw new InvalidDataException("Invalid save name");seenName=true;}
                if(k=="ship_archetype"){if(seenShip||v.Length==0)throw new InvalidDataException("Invalid save ship");seenShip=true;}
                if(k=="money"){
                    if(seenCash||!Int32.TryParse(v,NumberStyles.Integer,Inv,out cash)||cash<0)
                        throw new InvalidDataException("Invalid saved cash");
                    seenCash=true;
                }
            }
        }
        if(!seenPlayer||!seenName||!seenCash||!seenShip)throw new InvalidDataException("Unrecognized character save");
        return cash;
    }
    private static void ConfirmSave(Player p,Identity id,int expected){
        if(!Same(id,GetIdentity(p,true))||p.Cash!=expected)throw new InvalidOperationException("Live character, location or cash changed.");
        p.Save();
        if(!Same(id,GetIdentity(p,true))||p.Cash!=expected||ReadSavedCash(id.Path)!=expected)
            throw new IOException("Live/saved cash mismatch");
    }
    private void Status(Player p){
        var id=GetIdentity(p,false);
        int native=p.Cash;
        ulong bank=ledger.Balance(id.Key);
        var pending=ledger.Pending(id.Key);
        p.Reply("Game: "+Num(native)+" CR | Extended: "+Num(bank)+" CR"+(pending==null?"":" (LOCKED; pending "+pending.Id+")"));
        if(ledger.Locked(id.Key)){p.Reply("Wallet locked by pending operation.");return;}
        ulong deposit=native<0?0:Math.Min((ulong)native,UInt64.MaxValue-bank);
        ulong withdraw=native<0?0:Math.Min(bank,(ulong)(Int32.MaxValue-native));
        p.Reply("Deposit max: "+Num(deposit)+" | Withdraw max: "+Num(withdraw)+" CR");
        p.Reply("/wallet deposit AMOUNT|all; /wallet withdraw AMOUNT|max; /wallet confirm TOKEN; /wallet cancel");
    }
    private void QuoteTransfer(Player p,bool deposit,string input){
        quotes.Remove(p.Id);
        var id=GetIdentity(p,true);
        if(ledger.Locked(id.Key))throw new InvalidOperationException("Extended wallet locked; contact administrator.");
        int native=p.Cash;ulong bank=ledger.Balance(id.Key),amount;
        if(native<0)throw new InvalidOperationException("Invalid native cash; contact administrator.");
        if((deposit&&input.Equals("all",StringComparison.OrdinalIgnoreCase))||(!deposit&&input.Equals("max",StringComparison.OrdinalIgnoreCase)))
            amount=deposit?Math.Min((ulong)native,UInt64.MaxValue-bank):Math.Min(bank,(ulong)(Int32.MaxValue-native));
        else if(input.Length>20||!UInt64.TryParse(input,NumberStyles.None,Inv,out amount))
            throw new InvalidOperationException("Use a positive whole number of credits.");
        int after;ulong next;
        if(!WalletBankLedger.Plan(deposit,native,bank,amount,out after,out next))
            throw new InvalidOperationException("Insufficient funds, zero amount, or wallet limit exceeded. Use /wallet for limits.");
        var q=new Quote{Pilot=id,Token=Guid.NewGuid().ToString("N"),Deposit=deposit,Amount=amount,Bank=bank,Native=native,Until=clock.ElapsedMilliseconds+30000};
        quotes[p.Id]=q;
        p.Reply((deposit?"Deposit ":"Withdraw ")+Num(amount)+" CR. After: game "+Num(after)+"; extended "+Num(next)+".");
        p.Reply("Confirm within 30 seconds: /wallet confirm "+q.Token);
    }
    private void Execute(Player p,string token){
        Quote q;
        if(!quotes.TryGetValue(p.Id,out q)){p.Reply("No active wallet quote.");return;}
        // Consume on any attempt; never replay an uncertain operation.
        quotes.Remove(p.Id);
        if(q.Token!=token||clock.ElapsedMilliseconds>q.Until)throw new InvalidOperationException("Invalid or expired confirmation.");
        if(!Same(q.Pilot,GetIdentity(p,true))||p.Cash!=q.Native||ledger.Balance(q.Pilot.Key)!=q.Bank||ledger.Locked(q.Pilot.Key))
            throw new InvalidOperationException("Character or balance changed. Request a new quote.");
        if(q.Deposit&&!WalletBankLedger.CanCredit(q.Bank,q.Amount))throw new InvalidOperationException("Extended wallet limit");
        if(!busy.Add(q.Pilot.Key))throw new InvalidOperationException("Wallet operation active.");
        bool prepareAttempted=false,prepared=false,committed=false;
        try{
            ConfirmSave(p,q.Pilot,q.Native);
            prepareAttempted=true;
            var tx=ledger.Prepare(q.Token,q.Pilot.Key,q.Pilot.Name,q.Deposit,q.Native,q.Bank,q.Amount);
            prepared=true;
            // Only a server-derived, checked signed Int32 delta is sent to the engine.
            p.AddCash(checked(tx.NativeAfter-tx.NativeBefore));
            ConfirmSave(p,q.Pilot,tx.NativeAfter);
            ledger.Finish(tx.Id,true,"verified live and saved native cash");
            committed=true;
            Log("Wallet transfer committed "+tx.Id+" "+(tx.Deposit?"deposit ":"withdraw ")+tx.Amount.ToString(Inv)+" character="+tx.Name);
            p.Reply("OK "+(tx.Deposit?"Deposited ":"Withdrew ")+Num(tx.Amount)+" CR. Game: "+Num(tx.NativeAfter)+"; extended: "+Num(tx.BankAfter)+".");
        }catch(Exception e){
            if(committed){Log("Wallet committed; reply failed "+q.Token);return;}
            if(prepareAttempted){
                Log("WALLET UNCERTAIN "+q.Token+" "+e);
                // Even a failed Prepare/Finish may have reached durable storage.
                // Close writer globally; reopening/replay never repeats AddCash.
                if(!prepared||e is IOException||e is ObjectDisposedException)Disable("uncertain operation "+q.Token);
                p.Reply("Wallet transaction uncertain. Do NOT retry. Contact administrator: "+q.Token);
            }else{Log("Wallet preflight rejected: "+e.GetType().Name+" "+e.Message);p.Reply("Wallet transfer not started. Check docking, balance and save.");}
        }finally{busy.Remove(q.Pilot.Key);}
    }
    private static string B64(string s){return Convert.ToBase64String(Encoding.UTF8.GetBytes(s));}
    private static bool RequestId(string s){Guid v;return s.Length==32&&Guid.TryParseExact(s,"N",out v)&&s==s.ToLowerInvariant();}
    private static void Frame(Player p,string req,string type,params string[] fields){
        p.SendXml("<TEXT>WB4|"+req+"|"+type+(fields.Length==0?"":"|"+String.Join("|",fields))+"</TEXT>");
    }
    // Only cache slot numbers. Re-resolve names and account keys on every page.
    private readonly HashSet<uint> onlineSlots=new HashSet<uint>();
    private long nextDiscovery;
    private void UiPage(Player p,string req,int page){
        var id=GetIdentity(p,false);
        var pilots=new List<KeyValuePair<uint,Identity>>();
        int listed=0;
        try{
            foreach(var info in Server.Players){
                if(info.Id>=1&&info.Id<=249){onlineSlots.Add(info.Id);listed++;}
            }
        }catch(Exception ex){Log("WB07 Players: "+ex.GetType().Name);}
        long now=clock.ElapsedMilliseconds;
        if(now>=nextDiscovery){
            nextDiscovery=now+15000;
            for(uint slot=1;slot<=249;slot++){
                try{
                    if(!Server.GetPlayer(slot).InCharacterMenu)onlineSlots.Add(slot);
                    else onlineSlots.Remove(slot);
                }catch(GameApiException){onlineSlots.Remove(slot);}
            }
        }
        var seen=new HashSet<string>(StringComparer.Ordinal);
        seen.Add(id.Key);
        int rejected=0;
        foreach(uint slot in new List<uint>(onlineSlots)){
            if(slot==p.Id)continue;
            try{
                var other=GetIdentity(Server.GetPlayer(slot),false);
                if(seen.Add(other.Key))pilots.Add(new KeyValuePair<uint,Identity>(slot,other));
                else {rejected++;Log("WB07 duplicate identity slot="+slot);}
            }catch(Exception ex){
                rejected++;
                Log("WB07 recipient slot="+slot+" skipped: "+ex.GetType().Name+" "+(ex is InvalidOperationException||ex is GameApiException?ex.Message:""));
            }
        }
        Log("WB07 requester="+p.Id+" listed="+listed+" active="+onlineSlots.Count+" recipients="+pilots.Count+" rejected="+rejected+" page="+page);
        pilots.Sort((a,b)=>StringComparer.OrdinalIgnoreCase.Compare(a.Value.Name,b.Value.Name));
        int from=page*5,count=Math.Max(0,Math.Min(5,pilots.Count-from));
        int local=p.Cash;
        ulong extended=ledger.Balance(id.Key);
        Frame(p,req,"V7",rejected.ToString(Inv));
        Frame(p,req,"BAL",local.ToString(Inv),extended.ToString(Inv),id.Key,ledger.Locked(id.Key)?"1":"0",page.ToString(Inv),pilots.Count>from+count?"1":"0",count.ToString(Inv));
        for(int i=0;i<count;i++){
            var row=pilots[from+i];
            Frame(p,req,"ROW",row.Key.ToString(Inv),row.Value.Key,B64(row.Value.Name));
        }
        foreach(string line in ledger.Recent(id.Key))Frame(p,req,"HIST",B64(line));
        Frame(p,req,"END",count.ToString(Inv));
    }
    private void UiOwn(Player p,string req,Identity id,bool deposit,ulong amount){
        if(ledger.Used(req)||ledger.Locked(id.Key))throw new InvalidOperationException("Duplicate request or locked wallet");
        int native=p.Cash,after;ulong bank=ledger.Balance(id.Key),next;
        if(!WalletBankLedger.Plan(deposit,native,bank,amount,out after,out next))throw new InvalidOperationException("Insufficient funds or wallet limit");
        quotes[p.Id]=new Quote{Pilot=id,Token=req,Deposit=deposit,Amount=amount,Bank=bank,Native=native,Until=clock.ElapsedMilliseconds+30000};
        Execute(p,req);
        if(ledger==null||ledger.Locked(id.Key)){Frame(p,req,"UNCERTAIN",B64("Do not retry; contact administrator"));return;}
        if(!ledger.Used(req)||ledger.Balance(id.Key)!=next)throw new InvalidOperationException("Transfer not committed");
        try{Frame(p,req,"OK",B64("Transfer completed"));}catch{Log("Own transfer committed; UI delivery failed "+req);}
    }
    private void UiPeer(Player p,string req,Identity a,Player target,Identity b,bool fromBank,bool toBank,ulong amount){
        if(p.Id==target.Id||a.Key==b.Key||ledger.Used(req)||ledger.Locked(a.Key)||ledger.Locked(b.Key))throw new InvalidOperationException("Duplicate, self-transfer or locked wallet");
        int ca=p.Cash,cb=target.Cash;
        var plan=new WalletBankLedger.Peer{A=a.Key,B=b.Key,FromBank=fromBank,ToBank=toBank,Amount=amount,NativeA=ca,NativeB=cb,OldA=ledger.Balance(a.Key),OldB=ledger.Balance(b.Key)};
        if(toBank&&!WalletBankLedger.CanCredit(plan.OldB,amount))throw new InvalidOperationException("Extended wallet limit");
        if(!WalletBankLedger.PeerPlan(plan))throw new InvalidOperationException("Insufficient funds or destination limit");
        // Preflight both accounts before any journal or engine mutation.
        if(!fromBank)ConfirmSave(p,a,ca);
        if(!toBank)ConfirmSave(target,b,cb);
        if(!Same(a,GetIdentity(p,!fromBank))||!Same(b,GetIdentity(target,!toBank))||p.Cash!=ca||target.Cash!=cb)throw new InvalidOperationException("Pilot or balance changed");
        try{
            var tx=ledger.PreparePeer(req,a.Key,b.Key,a.Name,b.Name,fromBank,toBank,ca,cb,amount);
            if(!fromBank){p.AddCash(checked(tx.AfterA-tx.NativeA));ConfirmSave(p,a,tx.AfterA);}
            if(!toBank){target.AddCash(checked(tx.AfterB-tx.NativeB));ConfirmSave(target,b,tx.AfterB);}
            ledger.FinishPeer(req,true,"verified native saves and extended arithmetic");
        }catch(Exception e){
            Log("WALLET PEER UNCERTAIN "+req+" "+e);
            Disable("peer operation uncertain "+req);
            Frame(p,req,"UNCERTAIN",B64("Transaction uncertain; do not retry. Contact administrator"));
            return;
        }
        Log("Wallet peer committed "+req);
        try{Frame(p,req,"OK",B64("Transfer completed"));}catch{Log("Peer transfer committed; UI delivery failed "+req);}
        try{target.Reply("Wallet: received "+Num(amount)+" CR from "+a.Name);}catch{}
    }
    private readonly Dictionary<uint,long> uiLast=new Dictionary<uint,long>();
    [Command("walletversion")]
    public void VersionCommand(Player p,string args){p.Reply("WalletBank 0.7 / independent F9");}
    [Command("walletui4")]
    public void UiCommand(Player p,string args){
        var parts=(args??"").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        if(parts.Length<2||!RequestId(parts[0]))return;
        string req=parts[0];
        try{
            if(!Ready())throw new InvalidOperationException("Wallet unavailable");
            long now=clock.ElapsedMilliseconds,last;
            if(uiLast.TryGetValue(p.Id,out last)&&now-last<150)throw new InvalidOperationException("Wait before sending another request");
            uiLast[p.Id]=now;
            int page;
            if(parts.Length==3&&parts[1]=="page"&&Int32.TryParse(parts[2],NumberStyles.None,Inv,out page)&&page>=0&&page<50){UiPage(p,req,page);return;}
            var id=GetIdentity(p,!(parts.Length==8&&parts[1]=="peer"&&parts[5]=="E"));
            if(parts.Length<5||parts[2]!=id.Key)throw new InvalidOperationException("Character changed; refresh");
            ulong amount;
            if(parts[1]=="own"&&parts.Length==5&&(parts[3]=="L"||parts[3]=="E")&&UInt64.TryParse(parts[4],NumberStyles.None,Inv,out amount)){
                UiOwn(p,req,id,parts[3]=="E",amount);return;
            }
            uint recipient;
            if(parts[1]=="peer"&&parts.Length==8&&UInt32.TryParse(parts[3],NumberStyles.None,Inv,out recipient)&&recipient>=1&&recipient<=249&&
                (parts[5]=="L"||parts[5]=="E")&&(parts[6]=="L"||parts[6]=="E")&&UInt64.TryParse(parts[7],NumberStyles.None,Inv,out amount)){
                var other=Server.GetPlayer(recipient);var b=GetIdentity(other,parts[6]=="L");
                if(parts[4]!=b.Key)throw new InvalidOperationException("Recipient changed; refresh");
                UiPeer(p,req,id,other,b,parts[5]=="E",parts[6]=="E",amount);return;
            }
            throw new InvalidOperationException("Invalid request");
        }catch(Exception e){
            Log("Wallet UI request rejected: "+e.GetType().Name+" "+e.Message);
            try{Frame(p,req,"ERROR",B64(e is InvalidOperationException&&e.Message.Length<200?e.Message:"Operation rejected; see server log"));}catch{}
        }
    }
    [Command("wallet")]
    public void Command(Player p,string args){
        if(!Ready()){p.Reply("Wallet bank unavailable; contact administrator.");return;}
        try{
            var parts=(args??"").Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length==0||parts.Length==1&&parts[0].Equals("balance",StringComparison.OrdinalIgnoreCase)){Status(p);return;}
            string cmd=parts[0].ToLowerInvariant();
            if(cmd=="cancel"&&parts.Length==1){quotes.Remove(p.Id);p.Reply("Wallet quote cancelled.");return;}
            if(parts.Length!=2){p.Reply("Use /wallet for commands.");return;}
            if(cmd=="confirm"){Execute(p,parts[1]);return;}
            if(cmd=="deposit"||cmd=="withdraw"){
                long last,now=clock.ElapsedMilliseconds;
                if(lastRequest.TryGetValue(p.Id,out last)&&now-last<500){p.Reply("Wait before requesting another quote.");return;}
                lastRequest[p.Id]=now;QuoteTransfer(p,cmd=="deposit",parts[1]);return;
            }
            p.Reply("Use /wallet for commands.");
        }catch(Exception e){
            // User-input failures are reported without exposing paths or internals.
            if(e is InvalidOperationException&&!(e is ObjectDisposedException))p.Reply("Wallet: "+e.Message);
            else{Log("Wallet command rejected: "+e.GetType().Name+" "+e.Message);p.Reply("Wallet operation rejected; see server log.");}
        }
    }
    [Every(1000)]
    public void Tick(){
        if(!Ready())return;
        long now=clock.ElapsedMilliseconds;
        var expired=new List<uint>();foreach(var x in quotes)if(now>x.Value.Until)expired.Add(x.Key);
        foreach(uint id in expired)quotes.Remove(id);
    }
    public override void OnEvent(GameEvent e){
        if(e.ClientId>0&&e.ClientId<=249){
            if(e.Type==EventType.Disconnect||e.Type==EventType.Connect)onlineSlots.Remove(e.ClientId);
            if(e.Type==EventType.CharacterSelect||e.Type==EventType.BaseEnter||e.Type==EventType.PlayerLaunch)onlineSlots.Add(e.ClientId);
        }
        switch(e.Type){
            case EventType.Connect:case EventType.Disconnect:case EventType.Login:case EventType.CharacterSelect:
            case EventType.CharacterCreated:case EventType.CharacterDestroyed:case EventType.BaseExit:case EventType.PlayerLaunch:
                quotes.Remove(e.ClientId);lastRequest.Remove(e.ClientId);uiLast.Remove(e.ClientId);break;
        }
    }
    public override void OnUnload(){enabled=false;quotes.Clear();if(ledger!=null){ledger.Dispose();ledger=null;}}
}

