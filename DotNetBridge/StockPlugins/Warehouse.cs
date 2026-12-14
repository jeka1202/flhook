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
    private bool enabled;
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
                else if(StockPorts.Key(e,"max_transfer"))maximum=IndustryData.Int(value,1,WarehouseStore.MaxTransfer);
                else if(StockPorts.Key(e,"deny_base"))excluded.Add(value);
            }
            if(!enabled){Log("Warehouse.NET 0.1 disabled; see warehouse.cfg");return;}
            store=new WarehouseStore();
            Log("Warehouse.NET 0.1: SQLite ledger ready; account ownership; commodity transfers");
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
    private void Transfer(Player p,string owner,string token,string countToken,bool deposit){
        if(store.Pending(owner).Length!=0){p.Reply("ERR Unresolved warehouse transfer. Contact administrator.");return;}
        if(!Industry.Available){p.Reply("ERR common.dll ABI not approved; cargo transfer disabled.");return;}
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
        string character=p.Name,path=SavePath(p),tx=null;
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
            p.Reply("OK "+(deposit?"Stored ":"Retrieved ")+n+" x "+label+" at "+baseName+".");
        }catch(Exception e){
            if(tx==null)throw;
            // No replay or refund on uncertain engine results. A withdrawal is already
            // reserved and a deposit is not yet credited. Only offline reconciliation.
            Log("WAREHOUSE PENDING "+tx+" "+character+" "+e);
            p.Reply("ERR Transfer "+tx+" requires administrator reconciliation. Further transfers locked.");
        }finally{busy.Remove(owner);}
    }
    private void List(Player p,string owner,uint baseId,int page){
        var rows=store.List(owner,baseId,page);
        p.Reply((baseId==0?"All account assets":"Local warehouse")+" | Page "+page);
        if(rows.Length==0){p.Reply("No items on this page.");return;}
        foreach(var row in rows)p.Reply(row.BaseName+" | "+row.Nickname+" ["+row.ArchetypeId+"] x "+Number(row.Quantity));
        if(rows.Length==20)p.Reply("Next page: /wh "+(baseId==0?"assets ":"list ")+(page+1));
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
