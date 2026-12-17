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
    private bool enabled,uiEnabled,autoStorePurchases,directBuy,directSell;
    private readonly double[] sellFactors={1,0,0,0,0};
    private readonly Dictionary<uint,HashSet<uint>> buybacks=new Dictionary<uint,HashSet<uint>>();
    private int maximum=100000;
    private readonly HashSet<string> excluded=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> busy=new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<uint,string> nicknames=new Dictionary<uint,string>();
    private bool catalogLoaded;
    private readonly Dictionary<uint,int> categories=new Dictionary<uint,int>();
    private readonly Dictionary<uint,uint> names=new Dictionary<uint,uint>();
    private readonly Dictionary<uint,int> ammoLimits=new Dictionary<uint,int>();
    private readonly Dictionary<string,int> categoryOverrides=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    private sealed class Offer {public uint Arch,Good;public int Rank,Category;public float Rep;public string Nick;}
    private readonly Dictionary<uint,Dictionary<uint,Offer>> markets=new Dictionary<uint,Dictionary<uint,Offer>>();
    public override void OnLoad(){
        try{
            foreach(var e in GameFiles.ReadIni(GameFiles.PluginConfig("warehouse.cfg"))){
                if(!StockPorts.Section(e,"General"))continue;
                string value=IndustryData.Clean(e.Value);
                if(StockPorts.Key(e,"enabled"))enabled=IndustryData.Yes(value);
                else if(StockPorts.Key(e,"ui_enabled"))uiEnabled=IndustryData.Yes(value);
                else if(StockPorts.Key(e,"purchase_to_warehouse"))autoStorePurchases=IndustryData.Yes(value);
                else if(StockPorts.Key(e,"direct_buy"))directBuy=IndustryData.Yes(value);
                else if(StockPorts.Key(e,"direct_sell"))directSell=IndustryData.Yes(value);
                else if(StockPorts.Key(e,"sell_factor")){
                    var v=IndustryData.Csv(value);if(v.Length!=2)throw new InvalidDataException("sell_factor requires category,factor");
                    sellFactors[IndustryData.Int(v[0],0,4)]=IndustryData.Float(v[1],0,1);
                }
                else if(StockPorts.Key(e,"category_override")){var v=IndustryData.Csv(value);if(v.Length==2&&Nick(v[0]))categoryOverrides[v[0]]=IndustryData.Int(v[1],0,4); }
                else if(StockPorts.Key(e,"max_transfer"))maximum=IndustryData.Int(value,1,WarehouseStore.MaxTransfer);
                else if(StockPorts.Key(e,"deny_base"))excluded.Add(value);
            }
            if(!enabled){Log("Warehouse.NET 0.1 disabled; see warehouse.cfg");return;}
            store=new WarehouseStore();
            Log("Warehouse.NET 0.4: SQLite ledger ready; automatic verified commodity purchase storage="+autoStorePurchases);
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
    private static int TypeCategory(string section){
        switch(section.ToLowerInvariant()){
            case "commodity":return 0;
            case "engine":case "power":case "armor":case "scanner":case "tractor":case "repairkit":case "shieldbattery":case "cloakingdevice":case "cargopod":return 1;
            case "shieldgenerator":case "thruster":return 2;
            case "gun":case "minedropper":case "countermeasuredropper":return 3;
            case "munition":case "mine":case "countermeasure":return 4;
            default:return -1;
        }
    }
    private int Category(uint arch){
        int n;if(categories.TryGetValue(arch,out n))return n;
        if(Market.IsCommodity(arch)&&Archetypes.FromGood(arch)==arch)return 0;
        return -1;
    }
    private void LoadCatalog(){
        if(catalogLoaded)return;catalogLoaded=true;
        var paths=new HashSet<string>(IndustryData.EquipmentFiles(),StringComparer.OrdinalIgnoreCase);
        paths.Add(IndustryData.DataPath(@"equipment\select_equip.ini"));
        foreach(string path in paths){
            try{
                foreach(var s in IndustryData.Sections(path)){
                    string n=StockPorts.Value(s,"nickname");if(!Nick(n))continue;
                    int cat=TypeCategory(s[0].Section),custom;
                    if(categoryOverrides.TryGetValue(n,out custom))cat=custom;
                    if(cat<0)continue;
                    try{
                    uint id=Universe.ResolveEquipment(n);if(id==0)continue;
                    if((cat==0)!=Market.IsCommodity(id))continue;
                    // Only goods that native HkAddCargo can recreate by archetype ID.
                    if(Archetypes.FromGood(id)!=id)continue;
                    nicknames[id]=n;categories[id]=cat;
                    uint ids;if(UInt32.TryParse(StockPorts.Value(s,"ids_name"),out ids))names[id]=ids;
                    int limit;if(cat==4&&Int32.TryParse(StockPorts.Value(s,"ammo_limit"),out limit)&&limit>=0)ammoLimits[id]=limit;
                    }catch(GameApiException){} // not every archetype is a tradable good
                }
            }catch(Exception e){Log("Warehouse catalog skipped "+Path.GetFileName(path)+": "+e.Message);}
        }
        if(!directBuy&&!directSell)return;
        var marketPaths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        marketPaths.Add(IndustryData.DataPath(@"equipment\market_commodities.ini"));
        marketPaths.Add(IndustryData.DataPath(@"equipment\market_misc.ini"));
        foreach(var e in GameFiles.ReadIni(Path.Combine(GameFiles.ExeDirectory,"freelancer.ini")))
            if(e.Section.Equals("Data",StringComparison.OrdinalIgnoreCase)&&e.Key.Equals("markets",StringComparison.OrdinalIgnoreCase))
                marketPaths.Add(IndustryData.DataPath(IndustryData.Clean(e.Value).Trim('"')));
        var ambiguous=new HashSet<string>();
        foreach(string path in marketPaths){
            try{
                foreach(var s in IndustryData.Sections(path)){
                    if(!StockPorts.Section(s[0],"BaseGood"))continue;
                    string bname=StockPorts.Value(s,"base");if(!Nick(bname))continue;
                    uint b=Universe.ResolveBase(bname);if(b==0)continue;
                    Dictionary<uint,Offer> list;if(!markets.TryGetValue(b,out list))markets[b]=list=new Dictionary<uint,Offer>();
                    HashSet<uint> buys;if(!buybacks.TryGetValue(b,out buys))buybacks[b]=buys=new HashSet<uint>();
                    foreach(var e in s){
                        if(!StockPorts.Key(e,"MarketGood"))continue;
                        var a=IndustryData.Csv(e.Value);if(a.Length<7||!Nick(a[0]))continue;
                        try{
                            int min=IndustryData.Int(a[3],0,100000000),max=IndustryData.Int(a[4],0,100000000);
                            int flag=IndustryData.Int(a[5],0,1);
                            if(min>max)continue;
                            uint good=Universe.ResolveGood(a[0]),arch=Archetypes.FromGood(good);
                            if(good==0||arch!=good)continue;
                            int cat=Category(arch);if(cat<0)continue;
                            // Buy-back is only available for explicit, recognized base market goods.
                            buys.Add(arch);
                            // Sell-to-player offers only (not buy-only or ship packages).
                            if(max<=0||flag!=0)continue;
                            var item=new Offer{Arch=arch,Good=good,Rank=IndustryData.Int(a[1],0,1000),Rep=IndustryData.Float(a[2],-1,1),Category=cat,Nick=a[0]};
                            string key=Number(b)+":"+Number(arch);
                            if(ambiguous.Contains(key))continue;
                            if(list.ContainsKey(arch)){list.Remove(arch);ambiguous.Add(key);continue;}
                            list[arch]=item;
                        }catch(Exception ex){if(!(ex is GameApiException)&&!(ex is InvalidDataException))throw;}
                    }
                }
            }catch(Exception e){Log("Warehouse market skipped "+Path.GetFileName(path)+": "+e.Message);}
        }
        Log("Warehouse catalog: "+categories.Count+" typed goods; "+markets.Count+" base markets");
    }
    private string Label(uint arch){string n;return nicknames.TryGetValue(arch,out n)?n:Number(arch);}
    private string DisplayName(uint arch,string fallback){
        uint ids;string s="";
        if(names.TryGetValue(arch,out ids))s=GameFiles.ResourceString(ids);
        if(String.IsNullOrWhiteSpace(s))s=fallback;
        s=s.Replace('\r',' ').Replace('\n',' ').Replace('\0',' ');
        return s.Length>100?s.Substring(0,100):s;
    }
    private uint Resolve(string token,out string label){
        uint arch,good;
        if(UInt32.TryParse(token,NumberStyles.None,CultureInfo.InvariantCulture,out arch)||token.StartsWith("0x",StringComparison.OrdinalIgnoreCase)){
            arch=Id(token);good=arch;label=Label(arch);
        }else{
            if(!Nick(token))throw new InvalidOperationException("Use a good nickname or numeric ID");
            arch=Universe.ResolveEquipment(token);good=Universe.ResolveGood(token);label=token.ToLowerInvariant();
        }
        if(arch==0||good!=arch||Archetypes.FromGood(good)!=arch||Category(arch)<0)
            throw new InvalidOperationException("Unsupported equipment or good ID");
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
            if(c.Mission)throw new InvalidOperationException("Mission items cannot be transferred");
            if(c.Mounted)continue;
            if(c.Count<=0||Single.IsNaN(c.Status)||Single.IsInfinity(c.Status)||Math.Abs(c.Status-1f)>0.00001f)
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
    private static int SavedCount(string file,uint arch){int cash;return SavedCount(file,arch,out cash);}
    private static int SavedCount(string file,uint arch,out int cash){
        cash=-1;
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
                if(k=="money"){if(seenCash||!Int32.TryParse(v,NumberStyles.Integer,CultureInfo.InvariantCulture,out cash)||cash<0)throw new InvalidDataException("Invalid saved cash");seenCash=true;continue;}
                if(k=="ship_archetype"){seenShip=v.Length>0;continue;}
                if(arch==0||k!="cargo")continue;
                string[] a=IndustryData.Csv(v);
                if(a.Length==0||Id(a[0])!=arch)continue;
                if(a.Length<2)throw new InvalidDataException("Unexpected saved cargo entry");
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
    // Keep the normal SHA256 account key for compartment zero. Suffixes
    // cannot overlap a real account hash. Never accept an owner from the wire.
    private static readonly object binLock=new object();
    private static string BinFile(string owner){
        if(owner.Length!=64||!Array.TrueForAll(owner.ToCharArray(),c=>Uri.IsHexDigit(c)))throw new ArgumentException("Invalid account");
        return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data","Economy","Containers",owner+".txt");
    }
    internal static string[] BinNames(string owner){
        string file=BinFile(owner);
        if(!File.Exists(file))return new[]{"STORAGE","CONTAINER 1","CONTAINER 2","CONTAINER 3"};
        var names=File.ReadAllLines(file,Encoding.UTF8);
        if(names.Length<4||names.Length>12||names[0]!="STORAGE")throw new InvalidOperationException("Check container metadata");
        return names;
    }
    internal static int EditBin(string owner,int index,string name){
        lock(binLock){
            var names=BinNames(owner);
            name=name.Trim();
            if(name.Length<1||name.Length>16||!Array.TrueForAll(name.ToCharArray(),c=>Char.IsLetterOrDigit(c)||" _-".IndexOf(c)>=0))
                throw new ArgumentException("Use 1-16 letters, numbers, spaces, _ or -");
            if(index==-1){
                index=names.Length;
                if(index>=12)throw new InvalidOperationException("Maximum 11 containers");
                Array.Resize(ref names,index+1);
            }
            if(index<1||index>=names.Length)throw new ArgumentException("Unknown container");
            for(int j=0;j<names.Length;j++)if(j!=index&&String.Equals(names[j],name,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Name already used");
            names[index]=name;
            string file=BinFile(owner),temp=file+"."+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            try{
                File.WriteAllLines(temp,names,Encoding.UTF8);
                if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
            }finally{if(File.Exists(temp))File.Delete(temp);}
            return index;
        }
    }
    internal static string Compartment(string owner,int bin){
        if(bin<0||bin>11)throw new ArgumentOutOfRangeException("bin");
        return bin==0?owner:owner+":C"+Number(bin);
    }
    private bool AnyPending(string owner){
        int length=BinNames(owner).Length;for(int j=0;j<length;++j)if(store.HasPending(Compartment(owner,j)))return true;
        return false;
    }
    private static string Milli(double v){
        return Double.IsNaN(v)||Double.IsInfinity(v)||v<0||v>1000000000?"-":Number((long)Math.Round(v*1000.0));
    }
    private static void SendSpace(Player p,string req,int bin,uint arch){
        double used=0,free=p.RemainingHold;
        try{
            foreach(var item in p.Cargo.Items)if(!item.Mounted&&item.Count>0){
                float v=Industry.Volume(item.ArchetypeId);
                if(v<0||Single.IsNaN(v)||Single.IsInfinity(v)){used=-1;break;}
                used+=(double)v*item.Count;
            }
        }catch(GameApiException){used=-1;}
        Frame2(p,req,"SPACE",Number(bin),Number(arch),Milli(used),Milli(free),arch==0?"-":Milli(Industry.Volume(arch)),Enc(p.Name));
    }
    private void Transfer(Player p,string owner,string token,string countToken,bool deposit,Action<string> reply=null,int bin=0){
        string stockOwner=Compartment(owner,bin);
        if(reply==null)reply=message=>p.Reply(message);
        AbandonPurchase(p.Id,"other warehouse transfer");
        pages.Remove(p.Id);
        if(AnyPending(owner)){reply("ERR Unresolved warehouse transfer. Contact administrator.");return;}
        if(!Industry.Available){reply("ERR common.dll ABI not approved; cargo transfer disabled.");return;}
        string baseName,label;uint system;
        uint baseId=Docked(p,out baseName,out system),arch=Resolve(token,out label);
        int category=Category(arch);
        float volume=Industry.Volume(arch);
        if(Single.IsNaN(volume)||Single.IsInfinity(volume)||volume<0)throw new InvalidOperationException("Invalid cargo volume");
        var cargo=p.Cargo;int before=Count(cargo,arch);
        long stock=store.Quantity(stockOwner,baseId,arch);
        int n;
        if(countToken.Equals("all",StringComparison.OrdinalIgnoreCase)){
            if(!deposit)throw new InvalidOperationException("Specify withdrawal amount explicitly");
            n=before;
        }else n=IndustryData.Int(countToken,1,maximum);
        if(n<1||n>maximum)throw new InvalidOperationException("Quantity must be 1-"+maximum);
        if(deposit&&before<n)throw new InvalidOperationException("Not enough cargo");
        if(!deposit&&stock<n)throw new InvalidOperationException("Not enough stock at this base");
        if(!deposit){
            // Non-stackable grants may invoke a native call per unit; keep bounded.
            if(category>=1&&category<=3&&n>100)throw new InvalidOperationException("Maximum 100 equipment units per load");
            int limit;if(category==4&&(!ammoLimits.TryGetValue(arch,out limit)||before+n>(long)limit))throw new InvalidOperationException("Ship ammunition limit or unknown ammo limit");
            if(label.Equals("ge_s_repair_01",StringComparison.OrdinalIgnoreCase)&&before+n>(long)Industry.MaxNanobots(p.ArchetypeId))throw new InvalidOperationException("Ship repair kit limit");
            if(label.Equals("ge_s_battery_01",StringComparison.OrdinalIgnoreCase)&&before+n>(long)Industry.MaxBatteries(p.ArchetypeId))throw new InvalidOperationException("Ship shield battery limit");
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
            tx=store.Prepare(new WarehouseTransfer{Owner=stockOwner,Character=character,BaseId=baseId,SystemId=system,ArchetypeId=arch,BaseName=baseName+(bin==0?"":" / Container "+Number(bin)),Nickname=label,Count=n,Deposit=deposit,Before=before,After=after,Category=category});
            if(deposit){
                int remaining=n;
                foreach(var c in cargo.Items){
                    if(c.ArchetypeId!=arch||c.Mounted)continue;
                    int amount=Math.Min(remaining,c.Count);
                    if(amount>0){p.RemoveCargo(c.SlotId,amount);remaining-=amount;}
                    if(remaining==0)break;
                }
                if(remaining!=0)throw new InvalidOperationException("Cargo slots changed");
            }else p.AddCargo(arch,n);
            ConfirmSave(p,owner,character,baseId,path,arch,after);
            store.Complete(stockOwner,tx);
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
                    if(Category(arch)<0||Archetypes.FromGood(arch)!=arch)continue;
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
        bool pending=AnyPending(owner);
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


    // WH2: bounded native UI pages. Old WH1 remains usable by earlier clients.
    private sealed class UiPage {
        public string Ticket,Owner,Character,Mode;
        public uint Base;
        public long Expires;
        public int Bin;public int MaxAction; // zero means legacy page/select ticket
        public readonly Dictionary<uint,WarehouseLine> Rows=new Dictionary<uint,WarehouseLine>();
        public readonly Dictionary<uint,int> Prices=new Dictionary<uint,int>();
    }
    private readonly Dictionary<uint,List<UiPage>> pages=new Dictionary<uint,List<UiPage>>();
    private void AddPage(uint client,UiPage p){List<UiPage> list;if(!pages.TryGetValue(client,out list))pages[client]=list=new List<UiPage>();list.Add(p);}
    private static void Frame2(Player p,string req,string type,params string[] fields){
        string s="WH2|"+req+"|"+type+(fields.Length==0?"":"|"+String.Join("|",fields));
        if(s.Length>900||s.IndexOfAny(new[]{'<','>','&','\r','\n','\0'})>=0)throw new InvalidOperationException("Invalid warehouse frame");
        p.SendXml("<TEXT>"+s+"</TEXT>");
    }
    private int Price(Player p,uint b,Offer offer){
        if(!directBuy||!Industry.Available||p.Rank<offer.Rank||Industry.BaseReputation(p,b)<offer.Rep)return 0;
        float price=Market.Price(b,offer.Arch);
        if(Single.IsInfinity(price)||Single.IsNaN(price)||price<1||(double)price>Int32.MaxValue)return 0;
        return (int)price;
    }
    private void ConfirmMoney(Player p,string owner,string character,uint b,string path,int expected){
        VerifyIdentity(p,owner,character,b,path);
        if(p.Cash!=expected)throw new InvalidOperationException("Live cash mismatch");
        p.Save();
        VerifyIdentity(p,owner,character,b,path);
        int saved;SavedCount(path,0,out saved);
        if(p.Cash!=expected||saved!=expected)throw new IOException("Saved cash mismatch");
    }
    private string DirectPurchase(Player p,string owner,Offer offer,int n,int quoted,int bin){
        string destination=Compartment(owner,bin);
        if(!directBuy||!Industry.Available||AnyPending(owner))throw new InvalidOperationException("Direct purchase unavailable or pending operation");
        AbandonPurchase(p.Id,"direct purchase");
        string baseName;uint sys,b=Docked(p,out baseName,out sys);
        Dictionary<uint,Offer> list;Offer current;
        if(!markets.TryGetValue(b,out list)||!list.TryGetValue(offer.Arch,out current)||current.Good!=offer.Good)throw new InvalidOperationException("Not sold here");
        if(n<1||n>maximum)throw new InvalidOperationException("Quantity outside limit");
        int price=Price(p,b,current);
        if(price<=0||price!=quoted||!Server.PurchaseAllowed(p,b,current.Good,n))throw new InvalidOperationException("Price, rank, reputation or purchase policy changed");
        long cost=(long)price*n;int before=p.Cash;
        if(cost>before||cost<=0)throw new InvalidOperationException("Insufficient credits");
        int after=checked(before-(int)cost);string character=p.Name,path=SavePath(p),tx=null;
        if(!busy.Add(owner))throw new InvalidOperationException("Operation active");
        try{
            ConfirmMoney(p,owner,character,b,path,before);
            tx=store.PreparePurchase(new WarehousePurchase{Owner=destination,Character=character,BaseName=baseName,BaseId=b,SystemId=sys,ArchetypeId=offer.Arch,Nickname=Label(offer.Arch),Count=n,Category=offer.Category,BeforeCash=before,AfterCash=after});
            // No AddCargo, hold check, or client-supplied money in this path.
            p.AddCash(-(int)cost);
            ConfirmMoney(p,owner,character,b,path,after);
            store.CompletePurchase(destination,tx);
            Log("Direct purchase committed bin="+Number(bin)+" "+tx+" "+n+" x "+offer.Arch+" paid "+cost);
            return "OK Stored "+n+" x "+DisplayName(offer.Arch,offer.Nick)+" for "+cost+" credits";
        }catch(Exception e){
            if(tx==null)throw;
            Log("WAREHOUSE PURCHASE PENDING "+tx+" "+e);
            return "ERR Purchase pending; contact administrator. "+tx;
        }finally{busy.Remove(owner);}
    }
    private int SellPrice(uint b,uint arch){
        if(!directSell||!Industry.Available)return 0;
        int cat=Category(arch);HashSet<uint> buys;
        if(cat<0||sellFactors[cat]<=0||!buybacks.TryGetValue(b,out buys)||!buys.Contains(arch))return 0;
        float raw=Market.Price(b,arch);
        if(Single.IsNaN(raw)||Single.IsInfinity(raw)||raw<=0)return 0;
        double price=Math.Floor(raw*sellFactors[cat]);
        return price>=1&&price<=Int32.MaxValue?(int)price:0;
    }
    private string DirectSale(Player p,string owner,uint arch,int n,int quote,int bin){
        string source=Compartment(owner,bin);
        if(!directSell||!Industry.Available||AnyPending(owner))throw new InvalidOperationException("Direct sale unavailable or pending operation");
        AbandonPurchase(p.Id,"direct sale");
        string name;uint sys,b=Docked(p,out name,out sys);
        int cat=Category(arch),price=SellPrice(b,arch);
        if(cat<0||price<=0||price!=quote||n<1||n>maximum)throw new InvalidOperationException("Sale price or policy changed");
        if(store.Quantity(source,b,arch)<n)throw new InvalidOperationException("Not enough warehouse stock");
        long proceeds=(long)price*n;int before=p.Cash;
        if(before<0||proceeds<=0||proceeds>Int32.MaxValue-(long)before)throw new InvalidOperationException("Character cash limit");
        int after=checked(before+(int)proceeds);string character=p.Name,path=SavePath(p),tx=null;
        if(!busy.Add(owner))throw new InvalidOperationException("Operation active");
        try{
            ConfirmMoney(p,owner,character,b,path,before);
            tx=store.PrepareSale(new WarehouseSale{Owner=source,Character=character,BaseName=name,BaseId=b,SystemId=sys,ArchetypeId=arch,Nickname=Label(arch),Count=n,Category=cat,BeforeCash=before,AfterCash=after});
            p.AddCash((int)proceeds);
            ConfirmMoney(p,owner,character,b,path,after);
            store.CompleteSale(source,tx);
            Log("Warehouse sale committed "+tx+" "+n+" x "+arch+" credited "+proceeds);
            return "OK Sold "+n+" x "+DisplayName(arch,Label(arch))+" for "+proceeds+" credits";
        }catch(Exception e){
            if(tx==null)throw;
            Log("WAREHOUSE SALE PENDING "+tx+" "+e);
            return "ERR Sale pending; contact administrator. "+tx;
        }finally{busy.Remove(owner);}
    }
    private void Snapshot2(Player p,string req,string owner,string mode,int cat,int page,int pageSize=3,bool append=false,int bin=0){
        if(!append)pages.Remove(p.Id);
        uiTickets.Remove(p.Id);LoadCatalog();
        string baseName;uint sys,b=Docked(p,out baseName,out sys);
        var rows=new List<WarehouseLine>();bool more=false;
        var prices=new Dictionary<uint,int>();
        if(mode=="local"||mode=="sell"){
            rows.AddRange(store.List(Compartment(owner,bin),b,page,cat,pageSize));
            more=page<100000&&rows.Count==pageSize&&store.List(Compartment(owner,bin),b,page+1,cat,pageSize).Length>0;
            if(mode=="sell")foreach(var r in rows)prices[r.ArchetypeId]=SellPrice(b,r.ArchetypeId);
        }else if(mode=="cargo"||mode=="shop"){
            var all=new List<WarehouseLine>();
            if(mode=="cargo"){
                var cargo=p.Cargo;var seen=new HashSet<uint>();
                foreach(var item in cargo.Items){
                    if(item.Mounted||item.Mission||!seen.Add(item.ArchetypeId))continue;
                    uint arch=item.ArchetypeId;
                    try{
                        if(Category(arch)!=cat||Archetypes.FromGood(arch)!=arch)continue;
                        int n=Count(cargo,arch);if(n>0)all.Add(new WarehouseLine{BaseId=b,SystemId=sys,ArchetypeId=arch,Nickname=Label(arch),BaseName=baseName,Quantity=n,Category=cat});
                    }catch(GameApiException){}catch(InvalidOperationException){}
                }
            }else{
                Dictionary<uint,Offer> offers;
                if(directBuy&&markets.TryGetValue(b,out offers))foreach(var o in offers.Values){
                    if(o.Category!=cat)continue;
                    try{
                        int price=Price(p,b,o);if(price<=0)continue;
                        prices[o.Arch]=price;
                        all.Add(new WarehouseLine{BaseId=b,SystemId=sys,ArchetypeId=o.Arch,Nickname=o.Nick,BaseName=baseName,Category=cat,Quantity=Math.Min(maximum,p.Cash/price)});
                    }catch(GameApiException){}
                }
            }
            all.Sort((x,y)=>{int n=StringComparer.OrdinalIgnoreCase.Compare(DisplayName(x.ArchetypeId,x.Nickname),DisplayName(y.ArchetypeId,y.Nickname));return n!=0?n:x.ArchetypeId.CompareTo(y.ArchetypeId);});
            int skip=(page-1)*pageSize;
            if(skip<all.Count)rows.AddRange(all.GetRange(skip,Math.Min(pageSize,all.Count-skip)));
            more=all.Count>skip+pageSize;
        }else throw new InvalidOperationException("Unknown warehouse view");
        bool pending=AnyPending(owner),allow=!pending&&Industry.Available&&(mode!="shop"||directBuy)&&(mode!="sell"||directSell);
        var ticket=new UiPage{Bin=bin,Ticket=Guid.NewGuid().ToString("N"),Owner=owner,Character=p.Name,Base=b,Mode=mode,Expires=uiClock.ElapsedMilliseconds+120000};
        foreach(var r in rows)if(allow&&r.Quantity>0){
            int price;
            if(mode=="shop"||mode=="sell"){
                if(!prices.TryGetValue(r.ArchetypeId,out price)||price<=0)continue;
                ticket.Prices[r.ArchetypeId]=price;
            }
            ticket.Rows[r.ArchetypeId]=r;
        }
        if(ticket.Rows.Count>0)AddPage(p.Id,ticket);
        Frame2(p,req,"BEGIN",mode,Number(cat),Number(page),Number(b),ticket.Rows.Count>0?ticket.Ticket:"-",Number(rows.Count),more?"1":"0",pending?"1":"0",Number(maximum),Number(p.Cash));
        for(int i=0;i<rows.Count;i++){
            var r=rows[i];int price=0;prices.TryGetValue(r.ArchetypeId,out price);
            Frame2(p,req,"ROW",Number(i),Number(r.ArchetypeId),Number(r.Quantity),Number(price),Enc(DisplayName(r.ArchetypeId,r.Nickname)));
        }
        Frame2(p,req,"END",Number(rows.Count));
    }
    // One coherent, two-sided snapshot. Each side owns a separate one-use ticket.
    // A mutation invalidates BOTH tickets, not just the selected side.
    private void Pair2(Player p,string req,string owner,string context,int cat,int left,int right){
        if(context!="trade"&&context!="inventory")throw new InvalidOperationException("Unknown pane context");
        pages.Remove(p.Id);uiTickets.Remove(p.Id);LoadCatalog();
        string name;uint sys,b=Docked(p,out name,out sys);
        float hold=p.RemainingHold;
        string free=Single.IsNaN(hold)||Single.IsInfinity(hold)||hold<0||hold>1000000000?"-":Number((long)Math.Floor(hold*1000.0));
        Frame2(p,req,"PAIR",context,Number(cat),Number(left),Number(right),Number(b),Enc(name),free,Number(p.Cash));
        try{
            Snapshot2(p,req,owner,context=="trade"?"sell":"cargo",cat,left,5,true);
            Snapshot2(p,req,owner,context=="trade"?"shop":"local",cat,right,5,true);
            Frame2(p,req,"PAIR_END");
        }catch{pages.Remove(p.Id);throw;}
    }
    // Exact selection from the vanilla item list, not a replacement merchant.
    // The request carries only an archetype ID; the server determines the
    // current base, available quantity, offer, price and category independently.
    // Server-authoritative commodity load quote. Use the same volume and
    // RemainingHold sources and tolerance as Transfer; no client ABI guess.
    private int CommodityLoadLimit(Player p,uint arch,long qty){
        float volume=Industry.Volume(arch),hold=p.RemainingHold;
        if(Single.IsNaN(volume)||Single.IsInfinity(volume)||volume<0||
           Single.IsNaN(hold)||Single.IsInfinity(hold)||hold<0)
            throw new InvalidOperationException("Invalid cargo hold or item volume");
        int cap=(int)Math.Min((long)maximum,qty);
        if(volume>0){
            double fit=Math.Floor(((double)hold+0.000001)/volume);
            cap=(int)Math.Min((double)cap,fit);
        }
        if(cap<1)throw new InvalidOperationException("Insufficient cargo hold");
        return cap;
    }
    private void Select2(Player p,string req,string owner,string mode,uint arch,bool loadQuote=false,int bin=0,bool report=false){
        pages.Remove(p.Id);uiTickets.Remove(p.Id);LoadCatalog();
        string name;uint sys,b=Docked(p,out name,out sys);
        int cat=Category(arch);
        if(cat<0||Archetypes.FromGood(arch)!=arch)throw new InvalidOperationException("Unsupported selected item");
        if(AnyPending(owner)||!Industry.Available)throw new InvalidOperationException("Warehouse unavailable or pending operation");
        long qty;int price=0;
        if(mode=="shop"){
            Dictionary<uint,Offer> offers;Offer o;
            if(!markets.TryGetValue(b,out offers)||!offers.TryGetValue(arch,out o)||o.Category!=cat)
                throw new InvalidOperationException("Item is not sold at this base");
            price=Price(p,b,o);
            if(price<=0)throw new InvalidOperationException("Offer unavailable");
            qty=Math.Min(maximum,p.Cash/price);
        }else if(mode=="cargo"){
            qty=Count(p.Cargo,arch);
        }else if(mode=="local"||mode=="sell"){
            qty=store.Quantity(Compartment(owner,bin),b,arch);
            if(mode=="sell"){price=SellPrice(b,arch);if(price<=0)throw new InvalidOperationException("Sale unavailable at this base");}
        }else throw new InvalidOperationException("Unknown selection source");
        if(qty<=0)throw new InvalidOperationException("No available quantity");
        if(loadQuote&&(mode!="local"||cat!=0))throw new InvalidOperationException("Commodity load quote only");
        int quoteLimit=loadQuote?CommodityLoadLimit(p,arch,qty):maximum;
        var row=new WarehouseLine{BaseId=b,SystemId=sys,ArchetypeId=arch,Nickname=Label(arch),BaseName=name,Category=cat,Quantity=qty};
        var t=new UiPage{Bin=bin,Ticket=Guid.NewGuid().ToString("N"),Owner=owner,Character=p.Name,Base=b,Mode=mode,Expires=uiClock.ElapsedMilliseconds+120000};
        t.Rows[arch]=row;if(mode=="shop"||mode=="sell")t.Prices[arch]=price;
        if(loadQuote)t.MaxAction=quoteLimit;
        if(report)SendSpace(p,req,bin,arch);
        AddPage(p.Id,t);
        Frame2(p,req,"BEGIN",mode,Number(cat),"1",Number(b),t.Ticket,"1","0","0",Number(quoteLimit),Number(p.Cash));
        Frame2(p,req,"ROW","0",Number(arch),Number(qty),Number(price),Enc(DisplayName(arch,row.Nickname)));
        Frame2(p,req,"END","1");
    }
    private bool UiCommodity(uint arch){LoadCatalog();return Category(arch)==0;}
    [Command("whui2")]
    public void Ui2(Player p,string args){
        if(!uiEnabled||!enabled||store==null)return;
        if(args==null||args.Length>256)return;
        var a=args.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
        if(a.Length<2||!HexId(a[0]))return;
        string req=a[0];
        try{
            long now=uiClock.ElapsedMilliseconds,last;
            if(uiLast.TryGetValue(p.Id,out last)&&now-last<100){Frame2(p,req,"ERROR",Enc("Request rate limit"));return;}
            uiLast[p.Id]=now;string owner=WarehouseStore.OwnerKey(p);
            if(a[1]=="buyquote"&&a.Length==4){
                int destination=IndustryData.Int(a[2],0,BinNames(owner).Length-1);
                Select2(p,req,owner,"shop",Id(a[3]),false,destination,false);return;
            }
            if((a[1]=="sellpage"||a[1]=="sellquote")&&a.Length==4){
                var bins=BinNames(owner);int index=IndustryData.Int(a[2],0,bins.Length-1);
                if(a[1]=="sellpage"){
                    int page=IndustryData.Int(a[3],1,128);
                    if(page==1)Frame2(p,req,"BINS",Array.ConvertAll(bins,n=>Enc(n)));
                    Snapshot2(p,req,owner,"sell",0,page,3,false,index);
                }else Select2(p,req,owner,"sell",Id(a[3]),false,index,false);
                return;
            }
            if((a[1]=="storage8"||a[1]=="storage9")&&a.Length==5){
                var names=BinNames(owner);int bin=IndustryData.Int(a[2],0,names.Length-1);
                string side=a[3];
                if(side!="cargo"&&side!="local")throw new InvalidOperationException("Invalid storage side");
                int page=IndustryData.Int(a[4],1,128);
                if(page==1&&side=="local"&&a[1]=="storage9")Frame2(p,req,"BINS",Array.ConvertAll(names,n=>Enc(n)));
                if(page==1)SendSpace(p,req,bin,0);
                Snapshot2(p,req,owner,side,0,page,3,false,bin);return;
            }
            if(a[1]=="quote8"&&a.Length==5){
                var names=BinNames(owner);int bin=IndustryData.Int(a[2],0,names.Length-1);
                string side=a[3];uint arch=Id(a[4]);
                if((side!="cargo"&&side!="local")||!UiCommodity(arch))throw new InvalidOperationException("Commodity only");
                Select2(p,req,owner,side,arch,side=="local",bin,true);return;
            }
            if(a[1]=="page"&&a.Length==5){
                Snapshot2(p,req,owner,a[2],IndustryData.Int(a[3],0,4),IndustryData.Int(a[4],1,100000));return;
            }
            if(a[1]=="pair"&&a.Length==6){
                Pair2(p,req,owner,a[2],IndustryData.Int(a[3],0,4),IndustryData.Int(a[4],1,100000),IndustryData.Int(a[5],1,100000));return;
            }
            if(a[1]=="loadquote"&&a.Length==3){
                Select2(p,req,owner,"local",Id(a[2]),true);return;
            }
            if(a[1]=="select"&&a.Length==4){
                Select2(p,req,owner,a[2],Id(a[3]));return;
            }
            if((a[1]=="act"&&a.Length==5)||(a[1]=="binact"&&a.Length==6)){
                List<UiPage> candidates;WarehouseLine r;
                if(!HexId(a[2])||!pages.TryGetValue(p.Id,out candidates))throw new InvalidOperationException("Refresh expired selection");
                UiPage t=candidates.Find(x=>x.Ticket==a[2]);
                if(t==null)throw new InvalidOperationException("Refresh expired selection");
                pages.Remove(p.Id);uiTickets.Remove(p.Id);
                if(a[1]=="binact"&&IndustryData.Int(a[5],0,BinNames(owner).Length-1)!=t.Bin)
                    throw new InvalidOperationException("Container changed; refresh selection");
                string bname;uint sys,b=Docked(p,out bname,out sys);
                if(now>t.Expires||t.Owner!=owner||t.Character!=p.Name||t.Base!=b||AnyPending(owner))throw new InvalidOperationException("Stale or locked selection");
                uint arch=Id(a[3]);int n=IndustryData.Int(a[4],1,maximum);
                if(!t.Rows.TryGetValue(arch,out r)||r.Quantity<n||(t.MaxAction>0&&n>t.MaxAction))throw new InvalidOperationException("Invalid selected amount");
                if(t.Mode=="shop"){
                    Dictionary<uint,Offer> list;Offer o;
                    if(!markets.TryGetValue(b,out list)||!list.TryGetValue(arch,out o))throw new InvalidOperationException("Offer no longer available");
                    string result=DirectPurchase(p,owner,o,n,t.Prices[arch],t.Bin);
                    Frame2(p,req,result.StartsWith("OK ")?"OK":"ERROR",Enc(result));
                }else if(t.Mode=="sell"){
                    if(store.Quantity(Compartment(owner,t.Bin),b,arch)!=r.Quantity)throw new InvalidOperationException("Quantity changed; refresh");
                    string result=DirectSale(p,owner,arch,n,t.Prices[arch],t.Bin);
                    Frame2(p,req,result.StartsWith("OK ")?"OK":"ERROR",Enc(result));
                }else{
                    long count=t.Mode=="cargo"?Count(p.Cargo,arch):store.Quantity(Compartment(owner,t.Bin),b,arch);
                    if(count!=r.Quantity)throw new InvalidOperationException("Quantity changed; refresh");
                    Transfer(p,owner,Number(arch),Number(n),t.Mode=="cargo",s=>Frame2(p,req,s.StartsWith("OK ")?"OK":"ERROR",Enc(s)),t.Bin);
                }
                return;
            }
            throw new InvalidOperationException("Invalid warehouse UI request");
        }catch(Exception e){
            Log("Warehouse WH2 "+req+": "+e.Message);
            try{Frame2(p,req,"ERROR",Enc(e is GameApiException?"Game operation unavailable":e.Message.Length>200?"Operation failed; see server log":e.Message));}catch{}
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
            if(AnyPending(owner)){Log("Auto-store refused: pending warehouse operation");return;}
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
            uiTickets.Remove(e.ClientId);pages.Remove(e.ClientId);uiLast.Remove(e.ClientId);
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
            if(verb=="bins"){
                var names=BinNames(owner);
                for(int i=0;i<names.Length;i++)p.Reply(Number(i)+" - "+names[i]);
                return true;
            }
            if(verb=="add"||verb=="rename"){
                int start=verb=="add"?1:2;
                if(a.Length<=start)throw new ArgumentException("/wh add NAME | /wh rename ID NAME");
                string name=String.Join(" ",a,start,a.Length-start);
                int id=EditBin(owner,start==1?-1:IndustryData.Int(a[1],1,11),name);
                p.Reply("Container "+Number(id)+" - "+name+". Reopen F8 to refresh.");
                return true;
            }
            if(verb=="help"){
                p.Reply("/wh bins | /wh add NAME | /wh rename ID NAME");
                p.Reply("/wh cargo | list [page] | assets [page] | pending");
                p.Reply("/wh put <commodity nickname or ID> <count|all>");
                p.Reply("/wh get <commodity nickname or ID> <count>");
                p.Reply("Personal account warehouses; transfers only while docked at the item location.");return true;
            }
            if(verb=="pending"&&a.Length==1){
                var rows=store.Pending(owner);if(rows.Length==0&&!AnyPending(owner))p.Reply("No pending operations.");
                else foreach(var x in rows)p.Reply("Pending "+x.Id+" at "+x.BaseName+" | "+x.Nickname+" x "+x.Count);
                for(int j=1,lastBin=BinNames(owner).Length;j<lastBin;j++)foreach(var x in store.Pending(Compartment(owner,j)))p.Reply("Pending "+x.Id+" at "+x.BaseName+" | "+x.Nickname+" x "+x.Count);
                foreach(string x in store.PendingPurchases(owner))p.Reply("Pending purchase "+x);
                foreach(string x in store.PendingSales(owner))p.Reply("Pending sale "+x);return true;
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
                    if(Category(c.ArchetypeId)<0)continue;
                    long n;counts.TryGetValue(c.ArchetypeId,out n);counts[c.ArchetypeId]=checked(n+c.Count);
                }
                p.Reply("Warehouse-compatible cargo:");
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
        foreach(string x in store.PendingPurchases(""))text.AppendLine("Pending purchase "+x);
        foreach(string x in store.PendingSales(""))text.AppendLine("Pending sale "+x);
        return text.Append("OK").ToString();
    }
}
