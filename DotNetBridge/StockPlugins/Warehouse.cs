// Warehouse.NET 0.1: account-owned, geographically isolated commodity storage.
// The original .fl is never edited by this plugin. HkSaveChar is invoked via
// the existing pinned bridge, followed by an independent read of the saved cargo.
// FLS1 decoder: flcodec.c (c) 2003 Jor <flcodec@jors.net>;
// algorithm discovered by Sherlog <sherlog@t-online.de>.
// Free to copy, store and use as long as this copyright note remains intact.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FLHook.NET;

public sealed class Warehouse : Plugin {
    private WarehouseStore store;
    private bool enabled,uiEnabled,autoStorePurchases;
    private int maximum=100000;
    private readonly HashSet<string> excluded=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> busy=new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<uint,string> nicknames=new Dictionary<uint,string>();
    private bool catalogLoaded;
    public override void OnLoad(){
        try{
            foreach(var e in GameFiles.ReadIni(GameFiles.PluginConfig("warehouse.cfg"))){
                if(!StockPorts.Section(e,"General"))continue;
                string value=IndustryData.Clean(e.Value);
                if(StockPorts.Key(e,"enabled"))enabled=IndustryData.Yes(value);
                else if(StockPorts.Key(e,"ui_enabled"))uiEnabled=IndustryData.Yes(value);
                else if(StockPorts.Key(e,"purchase_to_warehouse"))autoStorePurchases=IndustryData.Yes(value);
                else if(StockPorts.Key(e,"max_transfer"))maximum=IndustryData.Int(value,1,WarehouseStore.MaxTransfer);
                else if(StockPorts.Key(e,"deny_base"))excluded.Add(value);
            }
            if(!enabled){Log("Warehouse.NET 0.1 disabled; see warehouse.cfg");return;}
            store=new WarehouseStore();
            Log("Warehouse.NET 0.2.1: SQLite ledger ready; automatic verified commodity purchase storage="+autoStorePurchases);
        }catch(Exception e){store=null;Log("Warehouse startup failed: "+e);}
    }
    private static string Number(long value){return value.ToString(CultureInfo.InvariantCulture);}
    private static uint Id(string s){
        uint n;
        if(s.StartsWith("0x",StringComparison.OrdinalIgnoreCase)){
            if(UInt32.TryParse(s.Substring(2),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out n)&&n!=0)return n;
        }else if(UInt32.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n!=0)return n;
        throw new InvalidDataException("Invalid numeric game ID");
    }
    private static bool Nick(string s){
        if(String.IsNullOrEmpty(s)||s.Length>128)return false;
        foreach(char c in s)if(!((c>='a'&&c<='z')||(c>='A'&&c<='Z')||(c>='0'&&c<='9')||c=='_'||c=='-'||c=='.'))return false;
        return true;
    }
    private void LoadCatalog(){
        if(catalogLoaded)return;catalogLoaded=true;
        var paths=new HashSet<string>(IndustryData.EquipmentFiles(),StringComparer.OrdinalIgnoreCase);
        paths.Add(IndustryData.DataPath(@"equipment\select_equip.ini"));
        foreach(string path in paths){
            try{
                foreach(var s in IndustryData.Sections(path)){
                    if(!StockPorts.Section(s[0],"Commodity"))continue;
                    string n=StockPorts.Value(s,"nickname");if(!Nick(n))continue;
                    uint id=Universe.ResolveEquipment(n);if(id!=0)nicknames[id]=n;
                }
            }catch(Exception e){Log("Warehouse catalog skipped "+Path.GetFileName(path)+": "+e.Message);}
        }
    }
    private string Label(uint arch){string n;return nicknames.TryGetValue(arch,out n)?n:Number(arch);}
    private uint Resolve(string token,out string label){
        uint arch,good;
        if(UInt32.TryParse(token,NumberStyles.None,CultureInfo.InvariantCulture,out arch)||token.StartsWith("0x",StringComparison.OrdinalIgnoreCase)){
            arch=Id(token);good=arch;label=Label(arch);
        }else{
            if(!Nick(token))throw new InvalidOperationException("Use a commodity nickname or numeric ID");
            arch=Universe.ResolveEquipment(token);good=Universe.ResolveGood(token);label=token.ToLowerInvariant();
        }
        if(arch==0||good!=arch||Archetypes.FromGood(good)!=arch||!Market.IsCommodity(arch))
            throw new InvalidOperationException("Only verified stackable commodity goods with matching engine IDs are supported");
        return arch;
    }
    private uint Docked(Player p,out string name,out uint system){
        if(p.InCharacterMenu)throw new InvalidOperationException("Select a character");
        var l=p.Location;system=l.SystemId;
        if(l.BaseId==0||system==0)throw new InvalidOperationException("Dock at a station or planet first");
        name=Server.BaseNickname(l.BaseId);
        if(!Nick(name)||name.EndsWith("_proxy_base",StringComparison.OrdinalIgnoreCase)||excluded.Contains(name))
            throw new InvalidOperationException("Warehouse unavailable at this base");
        return l.BaseId;
    }
    private static int Count(CargoInfo cargo,uint id){
        long total=0;
        foreach(var c in cargo.Items)if(c.ArchetypeId==id){
            if(c.Mounted||c.Mission||c.Count<=0||Single.IsNaN(c.Status)||Single.IsInfinity(c.Status)||Math.Abs(c.Status-1f)>0.00001f)
                throw new InvalidOperationException("Mounted, mission, damaged or invalid items cannot be transferred");
            total=checked(total+c.Count);
        }
        return checked((int)total);
    }
    private static string SavePath(Player p){
        string root=Path.GetFullPath(Accounts.SaveDirectory(p.Name));
        string file=Accounts.CharacterFileName(p.Name);
        if(!Nick(file)||Path.GetFileName(file)!=file||file=="."||file=="..")throw new IOException("Unsafe character file name");
        string path=Path.Combine(root,file+".fl");
        if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Character save reparse point");
        return path;
    }
    private static int SavedCount(string file,uint arch){
        byte[] b;
        // No byte writes. FlushFileBuffers is requested after the game's synchronous save.
        using(var f=new FileStream(file,FileMode.Open,FileAccess.ReadWrite,FileShare.Read)){
            if(f.Length<16||f.Length>16*1024*1024)throw new InvalidDataException("Character save size");
            f.Flush(true);b=new byte[(int)f.Length];
            int offset=0;while(offset<b.Length){int n=f.Read(b,offset,b.Length-offset);if(n==0)throw new EndOfStreamException();offset+=n;}
        }
        if(b.Length>=4&&b[0]==70&&b[1]==76&&b[2]==83&&b[3]==49){
            const string key="Gene";var decoded=new byte[b.Length-4];
            for(int i=0;i<decoded.Length;i++)decoded[i]=(byte)(b[i+4]^(((key[i%4]+i)&255)|128));
            b=decoded;
        }
        bool player=false,seenPlayer=false,seenName=false,seenCash=false,seenShip=false;long total=0;
        using(var r=new StringReader(Encoding.Default.GetString(b))){
            string line;
            while((line=r.ReadLine())!=null){
                line=line.Trim();
                if(line.Length==0||line[0]==';'||line[0]=='#')continue;
                if(line[0]=='['&&line.EndsWith("]")){player=line.Equals("[Player]",StringComparison.OrdinalIgnoreCase);if(player){if(seenPlayer)throw new InvalidDataException("Duplicate Player section");seenPlayer=true;}continue;}
                if(!player)continue;
                int eq=line.IndexOf('=');if(eq<1)continue;
                string k=line.Substring(0,eq).Trim().ToLowerInvariant(),v=IndustryData.Clean(line.Substring(eq+1));
                if(k=="name"){seenName=v.Length>0;continue;}
                if(k=="money"){seenCash=v.Length>0;continue;}
                if(k=="ship_archetype"){seenShip=v.Length>0;continue;}
                if(k!="cargo"&&k!="equip")continue;
                string[] a=IndustryData.Csv(v);
                if(a.Length==0||Id(a[0])!=arch)continue;
                if(k=="equip"||a.Length<2)throw new InvalidDataException("Unexpected equipment in saved commodity stack");
                int n=IndustryData.Int(a[1],1,Int32.MaxValue);
                if(a.Length>=5&&a[4].Length>0&&a[4]!="0")throw new InvalidDataException("Mission commodity in save");
                total=checked(total+n);
            }
        }
        if(!seenPlayer||!seenName||!seenCash||!seenShip)throw new InvalidDataException("Unrecognized or incomplete character save");
        return checked((int)total);
    }
    private void VerifyIdentity(Player p,string owner,string character,uint baseId,string path){
        string name;uint system;
        if(p.Name!=character||WarehouseStore.OwnerKey(p)!=owner||Docked(p,out name,out system)!=baseId||!SavePath(p).Equals(path,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Player identity, save or location changed");
    }
    private void ConfirmSave(Player p,string owner,string character,uint baseId,string path,uint arch,int expected){
        VerifyIdentity(p,owner,character,baseId,path);
        if(Count(p.Cargo,arch)!=expected)throw new InvalidOperationException("Live cargo count mismatch");
        p.Save();
        VerifyIdentity(p,owner,character,baseId,path);
        if(Count(p.Cargo,arch)!=expected||SavedCount(path,arch)!=expected)throw new IOException("Saved cargo count mismatch");
    }
    private void Transfer(Player p,string owner,string token,string countToken,bool deposit,Action<string> reply=null){
        if(reply==null)reply=message=>p.Reply(message);
        AbandonPurchase(p.Id,"other warehouse transfer");
        if(store.Pending(owner).Length!=0){reply("ERR Unresolved warehouse transfer. Contact administrator.");return;}
        if(!Industry.Available){reply("ERR common.dll ABI not approved; cargo transfer disabled.");return;}
        string baseName,label;uint system;
        uint baseId=Docked(p,out baseName,out system),arch=Resolve(token,out label);
        float volume=Industry.Volume(arch);
        if(Single.IsNaN(volume)||Single.IsInfinity(volume)||volume<0)throw new InvalidOperationException("Invalid cargo volume");
        var cargo=p.Cargo;int before=Count(cargo,arch);
        long stock=store.Quantity(owner,baseId,arch);
        int n;
        if(countToken.Equals("all",StringComparison.OrdinalIgnoreCase)){
            if(!deposit)throw new InvalidOperationException("Specify withdrawal amount explicitly");
            n=before;
        }else n=IndustryData.Int(countToken,1,maximum);
        if(n<1||n>maximum)throw new InvalidOperationException("Quantity must be 1-"+maximum);
        if(deposit&&before<n)throw new InvalidOperationException("Not enough cargo");
        if(!deposit&&stock<n)throw new InvalidOperationException("Not enough stock at this base");
        if(!deposit){
            float hold=p.RemainingHold;
            if(Single.IsNaN(hold)||Single.IsInfinity(hold)||hold<0||(double)volume*n>hold+0.000001)
                throw new InvalidOperationException("Insufficient cargo hold");
        }
        int after=checked(before+(deposit?-n:n));
        string character=p.Name,path=SavePath(p),tx=null,result;
        if(!busy.Add(owner))throw new InvalidOperationException("Transfer already active");
        try{
            // Validate the real save format before creating any durable intent or changing cargo.
            ConfirmSave(p,owner,character,baseId,path,arch,before);
            cargo=p.Cargo;
            tx=store.Prepare(new WarehouseTransfer{Owner=owner,Character=character,BaseId=baseId,SystemId=system,ArchetypeId=arch,BaseName=baseName,Nickname=label,Count=n,Deposit=deposit,Before=before,After=after});
            if(deposit){
                int remaining=n;
                foreach(var c in cargo.Items){
                    if(c.ArchetypeId!=arch)continue;
                    int amount=Math.Min(remaining,c.Count);
                    if(amount>0){p.RemoveCargo(c.SlotId,amount);remaining-=amount;}
                    if(remaining==0)break;
                }
                if(remaining!=0)throw new InvalidOperationException("Cargo slots changed");
            }else p.AddCargo(arch,n);
            ConfirmSave(p,owner,character,baseId,path,arch,after);
            store.Complete(owner,tx);
            result="OK "+(deposit?"Stored ":"Retrieved ")+n+" x "+label+" at "+baseName+".";
        }catch(Exception e){
            if(tx==null)throw;
            // No replay or refund on uncertain engine results. A withdrawal is already
            // reserved and a deposit is not yet credited. Only offline reconciliation.
            Log("WAREHOUSE PENDING "+tx+" "+character+" "+e);
            result="ERR Transfer "+tx+" requires administrator reconciliation. Further transfers locked.";
        }finally{busy.Remove(owner);}
        // Transport failure must not relabel a committed transfer as pending.
        reply(result);
    }
    private void List(Player p,string owner,uint baseId,int page){
        var rows=store.List(owner,baseId,page);
        p.Reply((baseId==0?"All account assets":"Local warehouse")+" | Page "+page);
        if(rows.Length==0){p.Reply("No items on this page.");return;}
        foreach(var row in rows)p.Reply(row.BaseName+" | "+row.Nickname+" ["+row.ArchetypeId+"] x "+Number(row.Quantity));
        if(rows.Length==20)p.Reply("Next page: /wh "+(baseId==0?"assets ":"list ")+(page+1));
    }

    // Versioned, bounded private server-to-client frames. No client account/base ID
    // is trusted. The native UI will consume these instead of presenting chat.
    private sealed class UiTicket {
        public string Id,Owner,Character;
        public uint Base;
        public bool Deposit;
        public long Expires;
        public readonly Dictionary<uint,long> Quantities=new Dictionary<uint,long>();
    }
    private readonly Dictionary<uint,UiTicket> uiTickets=new Dictionary<uint,UiTicket>();
    private readonly Dictionary<uint,long> uiLast=new Dictionary<uint,long>();
    private static readonly System.Diagnostics.Stopwatch uiClock=System.Diagnostics.Stopwatch.StartNew();
    private static string Enc(string value){return Convert.ToBase64String(Encoding.UTF8.GetBytes(value??""));}
    private static bool HexId(string value){
        if(value==null||value.Length!=32)return false;
        foreach(char ch in value)if(!((ch>='0'&&ch<='9')||(ch>='a'&&ch<='f')))return false;
        return true;
    }
    private static void Frame(Player p,string request,string type,params string[] fields){
        string text="WH1|"+request+"|"+type+(fields.Length==0?"":"|"+String.Join("|",fields));
        if(text.Length>700||text.IndexOfAny(new[]{'<','>','&','\r','\n','\0'})>=0)
            throw new InvalidOperationException("Invalid warehouse frame");
        p.SendXml("<TEXT>"+text+"</TEXT>");
    }
    private void Snapshot(Player p,string request,string owner,string mode,int page){
        uiTickets.Remove(p.Id);
        LoadCatalog();
        uint b=0,system=0;string name="";
        bool mutable=mode=="cargo"||mode=="local";
        if(mutable)b=Docked(p,out name,out system);
        else if(mode!="assets")throw new InvalidOperationException("Unknown snapshot mode");
        else {var loc=p.Location;b=loc.BaseId;system=loc.SystemId;}
        var result=new List<WarehouseLine>();
        bool more=false;
        if(mode=="cargo"){
            var cargo=p.Cargo;var ids=new SortedSet<uint>();
            foreach(var item in cargo.Items)if(item.Count>0&&!item.Mounted&&!item.Mission)ids.Add(item.ArchetypeId);
            var rows=new List<WarehouseLine>();
            foreach(uint arch in ids){
                try{
                    if(!Market.IsCommodity(arch)||Archetypes.FromGood(arch)!=arch)continue;
                    int n=Count(cargo,arch);if(n>0)rows.Add(new WarehouseLine{BaseId=b,SystemId=system,ArchetypeId=arch,BaseName=name,Nickname=Label(arch),Quantity=n});
                }catch(GameApiException){}catch(InvalidOperationException){}
            }
            int skip=(page-1)*20;
            if(skip<rows.Count)result.AddRange(rows.GetRange(skip,Math.Min(20,rows.Count-skip)));
            more=rows.Count>skip+20;
        }else{
            result.AddRange(store.List(owner,mode=="local"?b:0,page));
            more=result.Count==20;
        }
        bool pending=store.Pending(owner).Length!=0;
        bool allow=mutable&&!pending&&Industry.Available;
        var ticket=new UiTicket{Id=Guid.NewGuid().ToString("N"),Owner=owner,Character=p.Name,Base=b,Deposit=mode=="cargo",Expires=uiClock.ElapsedMilliseconds+30000};
        foreach(var row in result)if(allow)ticket.Quantities[row.ArchetypeId]=row.Quantity;
        if(allow&&ticket.Quantities.Count>0)uiTickets[p.Id]=ticket;
        string token=allow&&ticket.Quantities.Count>0?ticket.Id:"-";
        // BEGIN: mode,page,base,system,ticket,number of rows,more,pending,max transfer
        Frame(p,request,"BEGIN",mode,Number(page),Number(b),Number(system),token,Number(result.Count),more?"1":"0",pending?"1":"0",Number(maximum));
        for(int i=0;i<result.Count;i++){
            var row=result[i];
            Frame(p,request,"ROW",Number(i),Number(row.BaseId),Number(row.SystemId),Number(row.ArchetypeId),Number(row.Quantity),Enc(row.BaseName),Enc(row.Nickname));
        }
        Frame(p,request,"END",Number(result.Count));
    }
    [Command("whui")]
    public void UiRequest(Player p,string args){
        if(!uiEnabled||!enabled||store==null)return;
        if(args==null||args.Length>256)return;
        var a=args.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
        if(a.Length<2||!HexId(a[0]))return;
        string req=a[0];
        try{
            long now=uiClock.ElapsedMilliseconds,last;
            if(uiLast.TryGetValue(p.Id,out last)&&now-last<100){Frame(p,req,"ERROR",Enc("Request rate limit"));return;}
            uiLast[p.Id]=now;
            string owner=WarehouseStore.OwnerKey(p);
            if(a[1]=="snapshot"&&a.Length==4){
                Snapshot(p,req,owner,a[2],IndustryData.Int(a[3],1,100000));return;
            }
            if(a[1]=="move"&&a.Length==5){
                UiTicket t;
                if(!HexId(a[2])||!uiTickets.TryGetValue(p.Id,out t)||t.Id!=a[2])
                    throw new InvalidOperationException("Expired or unknown selection; refresh the warehouse");
                // Consume before any mutation; retransmitted requests cannot repeat it.
                uiTickets.Remove(p.Id);
                string name;uint sys,b=Docked(p,out name,out sys);
                if(now>t.Expires||t.Owner!=owner||t.Character!=p.Name||b!=t.Base)
                    throw new InvalidOperationException("Warehouse selection is stale");
                uint arch=Id(a[3]);int n=IndustryData.Int(a[4],1,maximum);long prior;
                if(!t.Quantities.TryGetValue(arch,out prior)||prior<n)throw new InvalidOperationException("Item or quantity was not in the selected page");
                long current=t.Deposit?Count(p.Cargo,arch):store.Quantity(owner,b,arch);
                if(current!=prior)throw new InvalidOperationException("Quantity changed; refresh the warehouse");
                Transfer(p,owner,Number(arch),Number(n),t.Deposit,
                    msg=>Frame(p,req,msg.StartsWith("OK ",StringComparison.Ordinal)?"OK":"ERROR",Enc(msg)));
                return;
            }
            throw new InvalidOperationException("Invalid warehouse UI request");
        }catch(Exception e){
            Log("Warehouse UI "+req+": "+e.Message);
            try{Frame(p,req,"ERROR",Enc(e is GameApiException?"Game operation unavailable":e.Message.Length>200?"Operation failed; see server log":e.Message));}catch{}
        }
    }

    // Observe completed vanilla trades, never make a purchase merely from a
    // client request. The original engine decides the purchase and debits cash.
    // Exact balance + cargo deltas and matching callbacks are required before
    // the existing durable warehouse transfer is used.
    private sealed class Purchase {
        public string Owner,Character;
        public uint Base,System,Arch,Good;
        public int Count,Before,Cash,Added,Debit;
        public bool BuyAfter,CashAfter;
        public long Expires;
        public readonly HashSet<int> Prices=new HashSet<int>();
    }
    private readonly Dictionary<uint,Purchase> purchases=new Dictionary<uint,Purchase>();
    private void AbandonPurchase(uint client,string reason){
        Purchase t;
        if(purchases.TryGetValue(client,out t)){
            purchases.Remove(client);
            Log("Auto-store skipped client="+client+" good="+t.Good+" count="+t.Count+" reason="+reason);
        }
    }
    private void BeginPurchase(GameEvent e){
        AbandonPurchase(e.ClientId,"overlapping purchase");
        Log("Auto-store request client="+e.ClientId+" good="+e.A+" count="+e.SignedB+" base="+e.Text);
        if(!Industry.Available){Log("Auto-store refused: common.dll not approved");return;}
        if(e.SignedB<=0||e.SignedB>maximum){Log("Auto-store refused: quantity outside configured limit");return;}
        var p=e.Player;
        uint requestedBase;
        if(!UInt32.TryParse(e.Text,NumberStyles.None,CultureInfo.InvariantCulture,out requestedBase)){Log("Auto-store refused: missing purchase base");return;}
        try{
            if(!Market.IsCommodity(e.A)||Archetypes.FromGood(e.A)!=e.A){Log("Auto-store refused: noncommodity or good/archetype mismatch");return;}
            string name;uint system;
            uint b=Docked(p,out name,out system);
            if(b!=requestedBase){Log("Auto-store refused: base mismatch "+b+"/"+requestedBase);return;}
            string owner=WarehouseStore.OwnerKey(p);
            if(store.Pending(owner).Length!=0){Log("Auto-store refused: pending warehouse operation");return;}
            int cash=p.Cash,before=Count(p.Cargo,e.A);
            float price=Market.Price(b,e.A);
            if(Single.IsNaN(price)||Single.IsInfinity(price)||price<=0||cash<=0){Log("Auto-store refused: invalid price or cash");return;}
            double total=(double)price*e.SignedB;
            if(total>Int32.MaxValue||before>Int32.MaxValue-e.SignedB){Log("Auto-store refused: integer range");return;}
            var t=new Purchase{Owner=owner,Character=p.Name,Base=b,System=system,Good=e.A,Arch=e.A,
                Count=e.SignedB,Before=before,Cash=cash,Expires=uiClock.ElapsedMilliseconds+3000};
            // Explicit discrete rounding alternatives. No arbitrary tolerance.
            foreach(double cost in new[]{Math.Floor(total),Math.Ceiling(total),Math.Floor(price)*e.SignedB,Math.Round(price,MidpointRounding.AwayFromZero)*e.SignedB})
                if(cost>=1&&cost<=cash)t.Prices.Add((int)cost);
            if(t.Prices.Count==0){Log("Auto-store refused: no valid debit");return;}
            purchases[p.Id]=t;
            Log("Auto-store begin client="+p.Id+" base="+b+" good="+e.A+" count="+t.Count+" cargo="+before+" cash="+cash+" price="+price.ToString("R",CultureInfo.InvariantCulture));
        }catch(Exception ex){Log("Auto-store begin unavailable: "+ex.Message);}
    }
    private void TrackPurchase(GameEvent e){
        if(e.Type==EventType.BuyBegin){BeginPurchase(e);return;}
        Purchase t;
        if(!purchases.TryGetValue(e.ClientId,out t))return;
        switch(e.Type){
            case EventType.Buy:
                if(t.BuyAfter||e.A!=t.Good||e.SignedB!=t.Count){AbandonPurchase(e.ClientId,"different or duplicate GFGoodBuy_AFTER");return;}
                t.BuyAfter=true;break;
            case EventType.ItemAdded:
                if(e.A!=t.Arch||e.SignedB<=0||e.SignedB>t.Count-t.Added){AbandonPurchase(e.ClientId,"unexpected ReqAddItem_AFTER");return;}
                t.Added+=e.SignedB;break;
            case EventType.CashChange:
            case EventType.CashSet:
                long debit=e.Type==EventType.CashChange?-(long)e.SignedA:(long)t.Cash-e.SignedA;
                if(t.CashAfter||debit<=0||debit>Int32.MaxValue||!t.Prices.Contains((int)debit)){
                    AbandonPurchase(e.ClientId,"unexpected cash callback amount "+debit);return;
                }
                t.CashAfter=true;t.Debit=(int)debit;break;
            case EventType.Sell: case EventType.ItemRemoved: case EventType.TradeAccept: case EventType.Jettison:
            case EventType.Connect: case EventType.Disconnect: case EventType.Login: case EventType.CharacterSelect:
            case EventType.CharacterDestroyed: case EventType.BaseEnter: case EventType.BaseExit:
            case EventType.PlayerLaunch: case EventType.SystemSwitchOut: case EventType.Death:
                AbandonPurchase(e.ClientId,"intervening "+e.Type);break;
        }
    }
    private void SettlePurchases(){
        long now=uiClock.ElapsedMilliseconds;
        foreach(var pair in new List<KeyValuePair<uint,Purchase>>(purchases)){
            var t=pair.Value;uint client=pair.Key;
            if(now>t.Expires){AbandonPurchase(client,"purchase callbacks not fully confirmed: GFGoodBuy_AFTER="+t.BuyAfter+" added="+t.Added+"/"+t.Count+" cash="+t.CashAfter);continue;}
            if(!t.BuyAfter||!t.CashAfter||t.Added!=t.Count)continue;
            // Remove before mutation, so reentrant/duplicate events cannot repeat.
            purchases.Remove(client);
            Player p=null;
            try{
                p=Server.GetPlayer(client);
                string name;uint sys;
                if(Docked(p,out name,out sys)!=t.Base||sys!=t.System||p.Name!=t.Character||
                   WarehouseStore.OwnerKey(p)!=t.Owner||p.Cash!=t.Cash-t.Debit||Count(p.Cargo,t.Arch)!=t.Before+t.Count){
                    Log("Auto-store skipped client="+client+" final cargo, cash or identity mismatch");continue;
                }
                LoadCatalog();
                uiTickets.Remove(client);
                Transfer(p,t.Owner,Number(t.Arch),Number(t.Count),true,msg=>{
                    Log("Auto-store client="+client+" paid="+t.Debit+" "+msg);
                    p.SendMessage("Warehouse: "+msg);
                });
            }catch(Exception ex){
                Log("Auto-store client="+client+" failed: "+ex.Message);
                try{if(p!=null)p.SendMessage("Warehouse: automatic storage unavailable; check cargo and pending transfers.");}catch(GameApiException){}
            }
        }
    }

    public override void OnEvent(GameEvent e){
        if(autoStorePurchases&&enabled&&store!=null){
            if(e.Type==EventType.Tick)SettlePurchases();
            else if(e.ClientId!=0)TrackPurchase(e);
        }
        if(e.Type==EventType.Connect||e.Type==EventType.Disconnect||e.Type==EventType.CharacterSelect||
           e.Type==EventType.CharacterDestroyed||e.Type==EventType.BaseEnter||e.Type==EventType.BaseExit||e.Type==EventType.PlayerLaunch||
           e.Type==EventType.SystemSwitchOut||e.Type==EventType.Death){
            uiTickets.Remove(e.ClientId);uiLast.Remove(e.ClientId);
        }
    }

    public override bool OnCommand(Player p,string command,string arguments){
        if(command!="wh"&&command!="warehouse")return false;
        if(!enabled){p.Reply("Warehouse disabled.");return true;}
        if(store==null){p.Reply("Warehouse database unavailable.");return true;}
        try{
            if(p.InCharacterMenu){p.Reply("Select a character first.");return true;}
            string owner=WarehouseStore.OwnerKey(p);
            string[] a=(arguments??"").Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            string verb=a.Length==0?"help":a[0].ToLowerInvariant();
            if(verb=="help"){
                p.Reply("/wh cargo | list [page] | assets [page] | pending");
                p.Reply("/wh put <commodity nickname or ID> <count|all>");
                p.Reply("/wh get <commodity nickname or ID> <count>");
                p.Reply("Personal account warehouses; transfers only while docked at the item location.");return true;
            }
            if(verb=="pending"&&a.Length==1){
                var rows=store.Pending(owner);if(rows.Length==0)p.Reply("No pending transfers.");
                else foreach(var x in rows)p.Reply("Pending "+x.Id+" at "+x.BaseName+" | "+x.Nickname+" x "+x.Count);return true;
            }
            if((verb=="list"||verb=="assets")&&a.Length<=2){
                int page=a.Length==1?1:IndustryData.Int(a[1],1,100000);
                string name;uint system;uint b=verb=="list"?Docked(p,out name,out system):0;
                List(p,owner,b,page);return true;
            }
            if(verb=="cargo"&&a.Length==1){
                LoadCatalog();var counts=new SortedDictionary<uint,long>();
                foreach(var c in p.Cargo.Items){
                    if(c.Mounted||c.Mission||c.Count<=0)continue;
                    if(!Market.IsCommodity(c.ArchetypeId))continue;
                    long n;counts.TryGetValue(c.ArchetypeId,out n);counts[c.ArchetypeId]=checked(n+c.Count);
                }
                p.Reply("Commodity cargo:");
                int rows=0;foreach(var pair in counts){if(rows++>=50){p.Reply("More cargo not shown; use numeric IDs.");break;}p.Reply(Label(pair.Key)+" ["+pair.Key+"] x "+pair.Value);}
                return true;
            }
            if((verb=="put"||verb=="get")&&a.Length==3){LoadCatalog();Transfer(p,owner,a[1],a[2],verb=="put");return true;}
            p.Reply("Usage: /wh help");
        }catch(Exception e){Log("Warehouse command "+command+": "+e.Message);p.Reply("ERR "+(e.Message.Length>300?"Warehouse operation failed; see log":e.Message));}
        return true;
    }
    public override string OnAdminCommand(string command,string a,string b){
        if(command!="cswarehousepending"||!enabled)return null;
        if(store==null)return "ERR Warehouse unavailable";
        var rows=store.Pending("");
        var text=new StringBuilder("Prepared warehouse transfers: "+rows.Length+" (up to 100)").AppendLine();
        foreach(var x in rows)text.AppendLine(x.Id+" "+x.Character+" "+x.BaseName+" "+x.Nickname+" "+(x.Deposit?"deposit":"withdraw")+" "+x.Count+" cargo "+x.Before+"->"+x.After+" "+x.Created);
        return text.Append("OK").ToString();
    }
}
